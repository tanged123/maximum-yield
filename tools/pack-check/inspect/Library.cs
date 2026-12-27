using Mono.Cecil;

namespace PackCheck;

/// <summary>Finds DLLs by name in the given folders and everything below them.</summary>
internal sealed class Library : IAssemblyResolver
{
    private const string Game = "Assembly-CSharp";

    private readonly Dictionary<string, string> files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AssemblyDefinition> open = new(StringComparer.OrdinalIgnoreCase);

    internal Library(IEnumerable<string> folders)
    {
        foreach (string file in folders.SelectMany(FilesIn))
        {
            try
            {
                using ModuleDefinition module = ModuleDefinition.ReadModule(file);
                files.TryAdd(module.Assembly.Name.Name, file);
            }
            catch (BadImageFormatException)
            {
                // native code
            }
        }
    }

    /// <summary>Every DLL below the folder, except the backups of earlier installs in _downloads, which the game never loads.</summary>
    internal IEnumerable<string> FilesIn(string folder)
    {
        string backups = Path.Combine(folder, "_downloads") + Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(folder, "*.dll", SearchOption.AllDirectories)
            .Where(file => !file.StartsWith(backups, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
    }

    internal ModuleDefinition Read(string file) => ModuleDefinition.ReadModule(file, new ReaderParameters { AssemblyResolver = this });

    internal bool Has(string assembly) => files.ContainsKey(assembly);

    public AssemblyDefinition Resolve(AssemblyNameReference name) => Resolve(name, new ReaderParameters());

    public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
    {
        if (open.TryGetValue(name.Name, out AssemblyDefinition? found)) return found;
        if (!files.TryGetValue(name.Name, out string? file)) throw new AssemblyResolutionException(name);
        return open[name.Name] = AssemblyDefinition.ReadAssembly(file, new ReaderParameters { AssemblyResolver = this });
    }

    /// <summary>Whether a class of the game, or one that it extends, has the method. Unknown (null) without the game or the class.</summary>
    internal bool? GameHas(string typeName, string method)
    {
        if (!Has(Game)) return null;
        TypeDefinition? type = Resolve(new AssemblyNameReference(Game, null)).MainModule.GetType(typeName.Replace('+', '/'));
        if (type == null) return null;
        try
        {
            for (; type != null; type = type.BaseType?.Resolve())
                if (type.Methods.Any(m => m.Name == method)) return true;
        }
        catch (AssemblyResolutionException)
        {
            return null;
        }
        return false;
    }

    public void Dispose()
    {
        foreach (AssemblyDefinition assembly in open.Values) assembly.Dispose();
    }
}
