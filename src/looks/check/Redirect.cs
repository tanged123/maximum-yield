// Sends Unity's methods to the stand-ins in Engine.dll: redirect.exe <folder with the stubbed engine>
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class Redirect
{
    private static int Main(string[] args)
    {
        var found = new DefaultAssemblyResolver();
        found.AddSearchDirectory(args[0]);
        found.AddSearchDirectory(".");
        var reading = new ReaderParameters { AssemblyResolver = found, InMemory = true };
        TypeDefinition fake = ModuleDefinition.ReadModule("Engine.dll", reading).GetType("Engine");
        MethodDefinition[] left = fake.Methods.Where(m => m.IsPublic && m.Name.Contains("_") && !m.IsSpecialName).ToArray();
        foreach (string name in new[] { "UnityEngine.CoreModule.dll", "UnityEngine.ImageConversionModule.dll", "UnityEngine.AssetBundleModule.dll" })
        {
            string file = Path.Combine(args[0], name);
            using (ModuleDefinition module = ModuleDefinition.ReadModule(file, reading))
            {
                left = left.Where(m => !Send(module, m)).ToArray();
                module.Write(file + ".new");
            }
            File.Delete(file);
            File.Move(file + ".new", file);
        }
        foreach (MethodDefinition missing in left) Console.WriteLine("Unity has no " + missing.FullName);
        return left.Length;
    }

    private static bool Send(ModuleDefinition module, MethodDefinition fake)
    {
        int cut = fake.Name.IndexOf('_');
        TypeDefinition type = module.GetType("UnityEngine." + fake.Name.Substring(0, cut));
        string name = fake.Name.Substring(cut + 1) == "_ctor" ? ".ctor" : fake.Name.Substring(cut + 1);
        MethodDefinition real = type == null ? null : type.Methods.FirstOrDefault(m => m.Name == name && m.GenericParameters.Count == fake.GenericParameters.Count
            && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(fake.Parameters.Skip(m.IsStatic ? 0 : 1).Select(p => p.ParameterType.FullName)));
        if (real == null) return false;
        real.ImplAttributes = MethodImplAttributes.IL | MethodImplAttributes.NoInlining;
        real.IsPInvokeImpl = false;
        real.Body = new MethodBody(real);
        ILProcessor code = real.Body.GetILProcessor();
        if (!real.IsStatic) code.Emit(OpCodes.Ldarg_0);
        foreach (ParameterDefinition parameter in real.Parameters) code.Emit(OpCodes.Ldarg, parameter);
        MethodReference call = module.ImportReference(fake);
        if (fake.HasGenericParameters)
        {
            var typed = new GenericInstanceMethod(call);
            foreach (GenericParameter parameter in real.GenericParameters) typed.GenericArguments.Add(parameter);
            call = typed;
        }
        code.Emit(OpCodes.Call, call);
        code.Emit(OpCodes.Ret);
        return true;
    }
}
