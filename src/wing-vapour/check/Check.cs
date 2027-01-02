// Runs the plugin against the real code of the game and of the mods whose vapour it replaces. run.sh stubs Unity's native calls first.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using WingVapour;

internal static class Check
{
    private static int failures;
    private static readonly List<string> Lines = new List<string>();

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault()
                ?? AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "DawnVisualPack").Select(a => Packed(a, name + ".dll")).FirstOrDefault();
        };
        Run(folders[0]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static object New(Type type) => FormatterServices.GetUninitializedObject(type);

    private static Assembly Mod(string folder, string name) =>
        Assembly.LoadFrom(Path.GetFullPath(Directory.GetFiles(folder, name + ".dll").Single()));

    /// <summary>A plugin that a mod carries inside its own file.</summary>
    private static Assembly Packed(Assembly mod, string name)
    {
        using (Stream packed = mod.GetManifestResourceStream(name))
        {
            if (packed == null) return null;
            var bytes = new byte[packed.Length];
            packed.Read(bytes, 0, bytes.Length);
            return Assembly.Load(bytes);
        }
    }

    private static object Call(string method, params object[] with) => AccessTools.Method(typeof(Others), method).Invoke(null, with);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string mods)
    {
        var log = new ManualLogSource("Wing Vapour");
        log.LogEvent += (_, line) => Lines.Add(line.Level + " " + line.Data);
        AccessTools.Field(typeof(Plugin), "Log").SetValue(null, log);

        var others = new Others(new Harmony("check"));
        others.Look();
        That(Lines.Count == 0, "without the mods nothing is replaced and nothing is said");

        Assembly dawn = Mod(mods, "DawnVisualPack"), kr67 = Mod(mods, "Kr67Ngad");
        Mod(mods, "Fs42");
        Mod(mods, "VortexConventional");
        Packed(Mod(mods, "Eroge_J20A_Weilong_*"), "J20.Runtime.Reasonix.J20.WingVapor.dll");
        others.Look();
        foreach (string line in Lines) Console.WriteLine("      " + line);
        That(Lines.Count == 7 && Lines.All(l => l.StartsWith("Info Replaced: ")), "every piece of the five mods that draw on their own is replaced");
        others.Look();
        That(Lines.Count == 7, "only once");

        // Dawn goes on telling how damp the air is.
        object cones = New(dawn.GetType("DawnVisualPack.VapourCones"));
        AccessTools.Field(cones.GetType(), "_hidden").SetValue(cones, new HashSet<ParticleSystemRenderer>());
        AccessTools.Field(cones.GetType(), "_driver").SetValue(cones, Activator.CreateInstance(AccessTools.Field(cones.GetType(), "_driver").FieldType, true));
        That(others.Humidity == null, "no humidity before Dawn has told one");
        AccessTools.Method(cones.GetType(), "Tick").Invoke(cones, new object[] { default(Vector3), true, .7f, 1f });
        That(others.Humidity == .7f, "Dawn's humidity is used, and its cone stays off");

        AccessTools.Method(kr67.GetType("JpT.NuclearOption.Kr67Family.Kr67Vapor"), "Activate").Invoke(null, new object[] { null });
        That(true, "the KR-67's vapour never starts"); // without the patch this throws: there is no aircraft

        // Mods without a case of their own are known by the names of their components and by what those hold.
        var draws = (System.Text.RegularExpressions.Regex)AccessTools.Field(typeof(Others), "DrawsVapour").GetValue(null);
        var more = (System.Text.RegularExpressions.Regex)AccessTools.Field(typeof(Others), "DoesMore").GetValue(null);
        foreach (string[] one in new[] { new[] { "JF17_Compat035", "JF17Compat035.JF17AceCombatAirflowFX" }, new[] { "J16_Compat035", "J16Compat035.J16AirflowVortexController" } })
        {
            Type type = Mod(mods, one[0]).GetType(one[1]);
            That(draws.IsMatch(type.Name) && !more.IsMatch(type.Name), type.Name + " is seen as drawing vapour");
            object made = New(type);
            int filled = 0;
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (field.FieldType == typeof(MeshRenderer[])) field.SetValue(made, new[] { (MeshRenderer)New(typeof(MeshRenderer)) });
                else if (typeof(Renderer).IsAssignableFrom(field.FieldType) || field.FieldType == typeof(ParticleSystem)) field.SetValue(made, New(field.FieldType));
                else continue;
                filled++;
            }
            That(filled > 0 && ((IEnumerable)Call("Owned", made, null)).Cast<object>().Count() == filled, "all " + filled + " things it draws with are found");
        }
        Type lights = Mod(mods, "Mirage4000").GetType("Mirage4000.Mirage4000VaporAndLights");
        That(lights != null && more.IsMatch(lights.Name), "the Mirage 4000's lights go on working");

        Type yulong = Mod(mods, "Eroge.J36.Runtime").GetType("Eroge.J36.J36Presentation");
        object presentation = New(yulong);
        AccessTools.Field(yulong, "dorsal").SetValue(presentation, new[] { (ParticleSystem)New(typeof(ParticleSystem)), (ParticleSystem)New(typeof(ParticleSystem)) });
        That(((IEnumerable)Call("Owned", presentation, "dorsal")).Cast<object>().Count() == 2, "the J-36's vapour over its back is found");
    }
}
