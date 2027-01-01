using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PackCheck;

/// <summary>
/// Patches made in code: harmony.Patch(AccessTools.Method(typeof(Gun), "Fire"), prefix: new HarmonyMethod(typeof(Own), "Before")).
/// It follows the values on the stack from top to bottom. A target that is worked out in another method stays unknown and is left out,
/// so this finds most patches, not all.
/// </summary>
internal static class PatchCalls
{
    private static readonly string[] Slots = { "", "", "prefix", "postfix", "transpiler", "finalizer" };

    private sealed record Named(string Type, string Method, MethodDefinition? Found);

    internal static void Find(MethodDefinition method, Facts facts)
    {
        if (!method.Body.Instructions.Any(i => i.Operand is MethodReference { DeclaringType.Name: "Harmony" or "AccessTools" or "HarmonyMethod" })) return;
        var stack = new Stack<object?>();
        var locals = new Dictionary<int, object?>();
        var lookups = new HashSet<string>();
        var onlyAsked = new HashSet<string>();
        foreach (Instruction step in method.Body.Instructions)
        {
            object?[] Take(int count)
            {
                var taken = new object?[count];
                for (int i = count - 1; i >= 0; i--) taken[i] = stack.Count > 0 ? stack.Pop() : null;
                return taken;
            }

            switch (step.OpCode.Code)
            {
                case Code.Ldtoken or Code.Ldstr:
                    stack.Push(step.Operand);
                    continue;
                case Code.Dup:
                    stack.Push(stack.Count > 0 ? stack.Peek() : null);
                    continue;
                case Code.Ldftn:
                    stack.Push(step.Operand);
                    continue;
            }
            if (Local(step, "stloc") is int into)
            {
                locals[into] = Take(1)[0];
                continue;
            }
            if (Local(step, "ldloc") is int from)
            {
                stack.Push(locals.GetValueOrDefault(from));
                continue;
            }
            if (step.OpCode.FlowControl == FlowControl.Call && step.Operand is MethodReference called)
            {
                bool makes = step.OpCode.Code == Code.Newobj;
                object?[] given = Take(called.Parameters.Count + (called.HasThis && !makes ? 1 : 0));
                object? result = Result(called, given);
                if (result is Named { Found: null } found && called.DeclaringType.Name == "AccessTools") lookups.Add($"{found.Type}.{found.Method}");
                // Who else patched it: looking that up changes nothing.
                if (called.Name == "GetPatchInfo" && called.DeclaringType.FullName == "HarmonyLib.Harmony" && given[0] is Named asked) onlyAsked.Add($"{asked.Type}.{asked.Method}");
                if (called.Name == "Patch" && called.DeclaringType.FullName == "HarmonyLib.Harmony" && given[1] is Named target)
                    for (int i = 2; i < given.Length && i < Slots.Length; i++)
                        if (given[i] is Named by) facts.Patches.Add(new PatchFact($"{target.Type}.{target.Method}", Kind(Slots[i], by.Found), $"{by.Type}.{by.Method}"));
                if (makes || called.ReturnType.FullName != "System.Void") stack.Push(result);
                continue;
            }
            Take(Pops(step.OpCode.StackBehaviourPop, stack.Count));
            for (int i = Pushes(step.OpCode.StackBehaviourPush); i > 0; i--) stack.Push(null);
        }
        facts.Lookups.UnionWith(lookups);
        facts.MayPatch.UnionWith(lookups.Except(onlyAsked));
    }

    /// <summary>A prefix that returns a bool can leave out the original, and with it the changes that others made inside it.</summary>
    internal static string Kind(string kind, MethodDefinition? by) =>
        kind == "prefix" && by != null && by.ReturnType.FullName == "System.Boolean" ? "skip" : kind;

    private static object? Result(MethodReference called, object?[] given)
    {
        string name = $"{called.DeclaringType.Name}.{called.Name}";
        if (name == "Type.GetTypeFromHandle") return given[0];
        if (name is "AccessTools.TypeByName" or "Type.GetType") return given[0];
        if (name == "HarmonyMethod..ctor" && given.Length > 0 && given[0] is Named already) return already;
        string prefix = name switch
        {
            "AccessTools.Method" or "AccessTools.DeclaredMethod" or "HarmonyMethod..ctor" or "Type.GetMethod" => "",
            "AccessTools.PropertyGetter" or "AccessTools.DeclaredPropertyGetter" => "get_",
            "AccessTools.PropertySetter" or "AccessTools.DeclaredPropertySetter" => "set_",
            _ => "-",
        };
        if (prefix == "-" || given.Length == 0) return null;
        if (given[0] is string whole && whole.Split(':') is [var typeName, var methodName]) return new Named(typeName, prefix + methodName, null);
        if (given.Length < 2 || given[1] is not string method) return null;
        return given[0] switch
        {
            TypeReference type => new Named(type.FullName, prefix + method, (type as TypeDefinition)?.Methods.FirstOrDefault(m => m.Name == method)),
            string type => new Named(type, prefix + method, null),
            _ => null,
        };
    }

    private static int? Local(Instruction step, string what)
    {
        string name = step.OpCode.Name;
        if (!name.StartsWith(what, StringComparison.Ordinal)) return null;
        return step.Operand is VariableDefinition variable ? variable.Index : name.Length == what.Length + 2 ? name[^1] - '0' : null;
    }

    private static int Pops(StackBehaviour behaviour, int all) => behaviour switch
    {
        StackBehaviour.Pop0 or StackBehaviour.Varpop => 0,
        StackBehaviour.Pop1 or StackBehaviour.Popi or StackBehaviour.Popref => 1,
        StackBehaviour.PopAll => all,
        StackBehaviour.Popref_popi_popi or StackBehaviour.Popref_popi_popi8 or StackBehaviour.Popref_popi_popr4 or StackBehaviour.Popref_popi_popr8
            or StackBehaviour.Popref_popi_popref or StackBehaviour.Popi_popi_popi => 3,
        _ => 2,
    };

    private static int Pushes(StackBehaviour behaviour) => behaviour switch
    {
        StackBehaviour.Push0 or StackBehaviour.Varpush => 0,
        StackBehaviour.Push1_push1 => 2,
        _ => 1,
    };
}
