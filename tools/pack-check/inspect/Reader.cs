using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PackCheck;

/// <summary>Collects the facts of one DLL.</summary>
internal static class Reader
{
    private static readonly HashSet<string> EveryFrame = new() { "Update", "LateUpdate", "FixedUpdate", "OnGUI" };

    /// <summary>Text that some rule in ../plugin_rules.py asks about.</summary>
    private static readonly string[] Wanted = { "com.nikkorap.blueprinter", "Blueprinter.", "AssignFromBundles", "ApplyingOps", "Arial", "Barlow", "Consolas", "Courier New", "LiberationSans" };

    internal static Facts Read(ModuleDefinition module, Library library)
    {
        var facts = new Facts { Assembly = module.Assembly.Name.Name };
        foreach (AssemblyNameReference reference in module.AssemblyReferences) facts.References.Add(reference.Name);
        foreach (TypeDefinition type in module.GetTypes())
        {
            Plugin(type, facts);
            PatchClass(type, facts);
            if (type.Methods.Any(m => m.Name == "OnGUI" && !m.HasParameters)) facts.Windows.Add(type.FullName);
            foreach (MethodDefinition method in type.Methods.Where(m => m.HasBody))
            {
                Constants(method, facts);
                PatchCalls.Find(method, facts);
                if (EveryFrame.Contains(method.Name) && !method.HasParameters && !method.IsStatic) Searches(method, facts);
            }
        }
        RunTwice(module, facts);
        Unresolved(module, library, facts);
        foreach (string target in facts.Patches.Select(p => p.Target).Concat(facts.Lookups))
        {
            int dot = target.EndsWith("..ctor", StringComparison.Ordinal) ? target.Length - 6 : target.LastIndexOf('.');
            if (dot > 0 && library.GameHas(target[..dot], target[(dot + 1)..]) == false) facts.Gone.Add(target);
        }
        return facts;
    }

    private static void Plugin(TypeDefinition type, Facts facts)
    {
        CustomAttribute? plugin = type.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == "BepInEx.BepInPlugin");
        if (plugin == null || type.IsAbstract) return;
        // The second argument is a flag, 2 for a mod that is only used if it is there, or the lowest version that will do.
        List<string> needs = type.CustomAttributes
            .Where(a => a.AttributeType.FullName == "BepInEx.BepInDependency" && !(a.ConstructorArguments.Count > 1 && a.ConstructorArguments[1].Value is int and 2))
            .Select(a => (string)a.ConstructorArguments[0].Value).ToList();
        string[] text = plugin.ConstructorArguments.Select(a => a.Value as string ?? "").ToArray();
        facts.Plugins.Add(new PluginFact(text[0], text[1], text[2], needs));
    }

    /// <summary>[HarmonyPatch] on a class and its methods. One that names its target in code (TargetMethod) is not read.</summary>
    private static void PatchClass(TypeDefinition type, Facts facts)
    {
        var onClass = new Target();
        onClass.Add(type.CustomAttributes);
        foreach (MethodDefinition method in type.Methods)
        {
            string? kind = method.Name is "Prefix" or "Postfix" or "Transpiler" or "Finalizer" ? method.Name.ToLowerInvariant() : null;
            foreach (CustomAttribute attribute in method.CustomAttributes)
                if (attribute.AttributeType.Name is "HarmonyPrefix" or "HarmonyPostfix" or "HarmonyTranspiler" or "HarmonyFinalizer")
                    kind = attribute.AttributeType.Name["Harmony".Length..].ToLowerInvariant();
            if (kind == null) continue;
            Target target = onClass.Copy();
            target.Add(method.CustomAttributes);
            if (target.Name != null) facts.Patches.Add(new PatchFact(target.Name, PatchCalls.Kind(kind, method), $"{type.FullName}.{method.Name}"));
        }
    }

    private static void Constants(MethodDefinition method, Facts facts)
    {
        foreach (Instruction step in method.Body.Instructions)
        {
            if (step.Operand is string text && text.Length < 200 && Wanted.Any(text.Contains)) facts.Strings.Add(text);
            if (step.Operand is MethodReference called && (called.DeclaringType.Name is "Encyclopedia" or "MissionLoading" or "Api" || $"{called.DeclaringType.Name}.{called.Name}" == "Material..ctor")) facts.Calls.Add($"{called.DeclaringType.Name}.{called.Name}");
            if (step.Operand is FieldReference { DeclaringType.Name: "Encyclopedia" } field) facts.Calls.Add($"Encyclopedia.{field.Name}");
        }
    }

    /// <summary>Only searches that run unconditionally count: before the first branch of the method. Most others wait for a timer.</summary>
    private static void Searches(MethodDefinition method, Facts facts)
    {
        foreach (Instruction step in method.Body.Instructions)
        {
            if (step.OpCode.FlowControl is FlowControl.Cond_Branch or FlowControl.Return) return;
            if (step.Operand is MethodReference called && called.Name.StartsWith("FindObject", StringComparison.Ordinal) && called.DeclaringType.Namespace == "UnityEngine")
                facts.FrameSearches.Add($"{method.DeclaringType.FullName}.{method.Name}: {called.Name}");
        }
    }

    private static void RunTwice(ModuleDefinition module, Facts facts)
    {
        static bool Patches(ICustomAttributeProvider owner) => owner.CustomAttributes.Any(a => a.AttributeType.Namespace == "HarmonyLib");

        HashSet<string> hooks = module.GetTypes().Where(t => Patches(t) || t.Methods.Any(Patches)).SelectMany(t => t.Methods)
            .Where(m => m.Name is "Prepare" or "Cleanup" && m.ReturnType.FullName == "System.Void").Select(m => m.FullName).ToHashSet();
        if (hooks.Count == 0) return;
        foreach (MethodDefinition method in module.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody))
            foreach (Instruction step in method.Body.Instructions)
                if (step.Operand is MethodDefinition called && hooks.Contains(called.FullName)) facts.RunTwice.Add($"{called.DeclaringType.FullName}.{called.Name}");
    }

    /// <summary>What it needs from DLLs that are there but don't have it: a type, method or field that is gone or was renamed.</summary>
    private static void Unresolved(ModuleDefinition module, Library library, Facts facts)
    {
        bool Judged(TypeReference type)
        {
            while (type is TypeSpecification specification) type = specification.ElementType;
            return type is not GenericParameter && type.GetElementType().Scope is AssemblyNameReference scope && library.Has(scope.Name);
        }

        foreach (TypeReference type in module.GetTypeReferences())
            if (Judged(type) && !Exists(() => type.Resolve())) facts.Missing.Add($"{type.Scope.Name}: {type.FullName}");
        foreach (MemberReference member in module.GetMemberReferences())
        {
            if (member.DeclaringType is null or ArrayType || !Judged(member.DeclaringType) || !Exists(() => member.DeclaringType.Resolve())) continue;
            bool there = member is MethodReference method ? Exists(() => method.Resolve()) : member is not FieldReference field || Exists(() => field.Resolve());
            if (!there) facts.Missing.Add($"{member.DeclaringType.GetElementType().Scope.Name}: {member.FullName}");
        }
    }

    /// <summary>True also if a DLL further up isn't there: then nobody can tell.</summary>
    private static bool Exists(Func<object?> find)
    {
        try
        {
            return find() != null;
        }
        catch (AssemblyResolutionException)
        {
            return true;
        }
    }

    /// <summary>A method that Harmony attributes name piece by piece.</summary>
    private sealed class Target
    {
        private string? type, method;
        private int kind;

        internal string? Name => type == null || (method == null && kind < 3) ? null
            : type + "." + (kind switch { 1 => "get_", 2 => "set_", _ => "" }) + (kind is 3 or 4 ? ".ctor" : method);

        internal Target Copy() => new() { type = type, method = method, kind = kind };

        internal void Add(IEnumerable<CustomAttribute> attributes)
        {
            foreach (CustomAttribute attribute in attributes.Where(a => a.AttributeType.Name == "HarmonyPatch"))
                foreach (CustomAttributeArgument argument in attribute.ConstructorArguments)
                    if (argument.Value is TypeReference named) type = named.FullName;
                    else if (argument.Value is string text) method = text;
                    else if (argument.Type.Name == "MethodType") kind = Convert.ToInt32(argument.Value);
        }
    }
}
