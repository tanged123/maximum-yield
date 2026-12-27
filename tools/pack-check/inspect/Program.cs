using System.Text.Json;
using Mono.Cecil;

namespace PackCheck;

/// <summary>
/// Reads plugin DLLs without running them and prints one line of JSON per DLL: its plugins, what it patches, and what it can't find.
///     inspect &lt;folder with DLLs&gt; [&lt;more folders to look in for what they refer to&gt;]
/// The rules are in ../plugin_rules.py. Here are only facts.
/// </summary>
internal static class Program
{
    private static int Main(string[] folders)
    {
        if (folders.Length == 0)
        {
            Console.Error.WriteLine("inspect <folder with DLLs> [<more folders to look in>]");
            return 2;
        }
        var library = new Library(folders);
        foreach (string file in library.FilesIn(folders[0]))
        {
            Facts facts;
            try
            {
                using ModuleDefinition module = library.Read(file);
                facts = Reader.Read(module, library);
            }
            catch (BadImageFormatException)
            {
                continue; // native code, not a .NET DLL
            }
            catch (AssemblyResolutionException missing)
            {
                Console.Error.WriteLine($"{Path.GetFileName(file)} can't be read without {missing.AssemblyReference.Name}.dll. Name the folder that has it too, such as BepInEx/core.");
                return 1;
            }
            facts.File = Path.GetRelativePath(folders[0], file).Replace('\\', '/');
            Console.WriteLine(JsonSerializer.Serialize(facts));
        }
        return 0;
    }
}
