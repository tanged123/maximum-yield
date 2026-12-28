using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace AceTiers
{
    /// <summary>The intros for squadrons without one of their own, from the folder intros. They are built into the plugin.</summary>
    internal static class IntroShelf
    {
        private const string Folder = "intros/", Ending = ".json";

        /// <summary>All of them, read afresh, because each is changed for the pilots who fly it.</summary>
        internal static List<IntroScript> Read()
        {
            Assembly plugin = typeof(IntroShelf).Assembly;
            return plugin.GetManifestResourceNames().Where(name => name.StartsWith(Folder)).OrderBy(name => name).Select(name =>
            {
                using (var reader = new StreamReader(plugin.GetManifestResourceStream(name)))
                {
                    IntroScript script = IntroScript.Read(reader.ReadToEnd());
                    script.Name = name.Substring(Folder.Length, name.Length - Folder.Length - Ending.Length);
                    return script;
                }
            }).ToList();
        }
    }
}
