// Takes the four asset bundles out of the Ka-50 mod's DLL, shrinks the pictures from them, and puts smaller bundles back in.
// slim.sh runs it. The plugin's own Pictures.cs does the shrinking, so the result is what players already see.
using System;
using System.IO;
using System.Linq;
using Ka50Fixes;
using Mono.Cecil;

internal static class Slim
{
    private const string Prefix = "Ka50.", Suffix = ".nobp";

    private static int Main(string[] args)
    {
        string action = args.FirstOrDefault();
        if (action == "unpack" && args.Length == 3) Unpack(args[1], args[2]);
        else if (action == "shrink" && args.Length == 2) Shrink(args[1]);
        else if (action == "pack" && args.Length == 4) Pack(args[1], args[2], args[3]);
        else
        {
            Console.Error.WriteLine("unpack <DLL> <folder> | shrink <folder> | pack <DLL> <folder> <new DLL>");
            return 2;
        }
        return 0;
    }

    private static bool IsBundle(Resource resource) =>
        resource is EmbeddedResource && resource.Name.StartsWith(Prefix) && resource.Name.EndsWith(Suffix);

    private static void Unpack(string dll, string folder)
    {
        using (ModuleDefinition module = ModuleDefinition.ReadModule(dll))
            foreach (EmbeddedResource bundle in module.Resources.Where(IsBundle).Cast<EmbeddedResource>())
                File.WriteAllBytes(Path.Combine(folder, bundle.Name), bundle.GetResourceData());
    }

    private static void Shrink(string folder)
    {
        foreach (string path in Directory.GetFiles(folder).Where(Pictures.MayShrink))
        {
            byte[] file = File.ReadAllBytes(path), smaller = Pictures.Shrink(file, Pictures.LongestSideOf(Path.GetFileName(path)));
            if (!ReferenceEquals(file, smaller)) File.WriteAllBytes(path, smaller);
        }
    }

    private static void Pack(string dll, string folder, string target)
    {
        using (ModuleDefinition module = ModuleDefinition.ReadModule(dll))
        {
            for (int i = 0; i < module.Resources.Count; i++)
            {
                Resource old = module.Resources[i];
                if (IsBundle(old))
                    module.Resources[i] = new EmbeddedResource(old.Name, old.Attributes, File.ReadAllBytes(Path.Combine(folder, old.Name)));
            }
            module.Write(target);
        }
    }
}
