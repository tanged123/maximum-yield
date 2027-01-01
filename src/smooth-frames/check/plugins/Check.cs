using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using SmoothFrames;

/// <summary>
/// Lists the changes that plugins make to the methods that FlightSums goes around, and fails if one isn't in KnownChanges.
/// It reads the files without running them.   dotnet run --project src/smooth-frames/check/plugins -- folder...
/// </summary>
internal static class Check
{
    private static readonly string[] Methods = { "UpdateJobFields", "ApplyJobFields" }, Types = { "AeroPart", "ControlSurface" };
    private static readonly string[] Kinds = { "Prefix", "Postfix", "Finalizer", "Transpiler" };

    /// <summary>A Harmony attribute may name one of Harmony's own types, which are then looked up beside the plugins or not at all.</summary>
    private sealed class Nowhere : DefaultAssemblyResolver
    {
        public override AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
        {
            try { return base.Resolve(name, parameters); }
            catch (AssemblyResolutionException) { return null; }
        }
    }

    private static int files, known, missing;

    private static int Main(string[] folders)
    {
        foreach (string file in folders.SelectMany(f => Directory.EnumerateFiles(f, "*.dll", SearchOption.AllDirectories)).Order()) Read(Path.GetFileName(file), File.ReadAllBytes(file));
        Console.WriteLine($"{files} plugins, {known} known changes, {missing} that nobody has read yet");
        return files > 0 && missing == 0 ? 0 : 1;
    }

    private static void Read(string file, byte[] bytes)
    {
        // Most plugins never name these methods, neither in an attribute nor in code.
        if (!Methods.Any(m => Has(bytes, System.Text.Encoding.ASCII.GetBytes(m)) || Has(bytes, System.Text.Encoding.Unicode.GetBytes(m))))
        {
            files++;
            return;
        }
        ModuleDefinition module;
        try { module = ModuleDefinition.ReadModule(new MemoryStream(bytes), new ReaderParameters { AssemblyResolver = new Nowhere() }); }
        catch (BadImageFormatException) { return; } // not .NET
        files++;
        foreach (TypeDefinition type in module.GetTypes())
        {
            bool all = Attributes(type);
            foreach (MethodDefinition method in type.Methods)
            {
                if (Attributes(method) || all && (Kinds.Contains(method.Name) || method.CustomAttributes.Any(a => a.AttributeType.Name.StartsWith("Harmony") && Kinds.Any(a.AttributeType.Name.EndsWith))))
                    Found(file, Name(type, method.Name));
                if (method.HasBody) Code(file, type, method.Body.Instructions);
            }
        }
        // The J-20 carries plugins inside its own file.
        foreach (EmbeddedResource inside in module.Resources.OfType<EmbeddedResource>())
        {
            byte[] data = inside.GetResourceData();
            if (data.Length > 2 && data[0] == 'M' && data[1] == 'Z') Read($"{file}, {inside.Name}", data);
        }
    }

    private static bool Attributes(ICustomAttributeProvider of)
    {
        foreach (CustomAttribute attribute in of.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch"))
        {
            // Read without the attribute's enums, whose type may not be there.
            string text = System.Text.Encoding.UTF8.GetString(attribute.GetBlob());
            if (Methods.Any(m => text.Contains(m)) && Types.Any(t => text.Contains(t))) return true;
        }
        return false;
    }

    /// <summary>harmony.Patch(AccessTools.Method(typeof(AeroPart), "UpdateJobFields"), new HarmonyMethod(typeof(Ours), "Ours"))</summary>
    private static void Code(string file, TypeDefinition type, IList<Instruction> code)
    {
        for (int i = 0; i < code.Count; i++)
        {
            if (!(code[i].Operand is string method) || !Methods.Contains(method)) continue;
            string target = code.Take(i).Reverse().Take(6).Where(c => c.OpCode == OpCodes.Ldtoken).Select(c => (c.Operand as TypeReference)?.Name).FirstOrDefault();
            bool ours = target != null ? Types.Contains(target) : code.Any(c => c.OpCode == OpCodes.Ldtoken && Types.Contains((c.Operand as TypeReference)?.Name));
            if (!ours) continue;
            // The change may be named further on, after those to other methods, but before the next of these.
            TypeDefinition owner = null;
            var changes = new List<string>();
            for (int j = i + 1; j < code.Count && !(code[j].Operand is string next && Methods.Contains(next)); j++)
            {
                if (code[j].OpCode == OpCodes.Ldtoken) owner = code[j].Operand as TypeDefinition;
                else if (code[j].Operand is string name && owner != null && owner.Methods.Any(m => m.Name == name)) changes.Add(Name(owner, name));
            }
            Found(file, changes.Find(KnownChanges.Names.Contains) ?? changes.FirstOrDefault() ?? Name(type, "?"));
        }
    }

    private static string Name(TypeDefinition type, string method) => $"{type.FullName.Replace('/', '+')}.{method}";

    private static void Found(string file, string change)
    {
        bool read = KnownChanges.Names.Contains(change);
        if (read) known++;
        else missing++;
        if (!read) Console.WriteLine($"NOT READ: {change} in {file}");
    }

    private static bool Has(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> text) => bytes.IndexOf(text) >= 0;
}
