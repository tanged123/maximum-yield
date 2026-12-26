using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Mk1Patcher;

/// <summary>
/// Makes the engines of the Mk.1 load on Nuclear Option 0.35. That version gave every engine a new duty,
/// <c>SetCockpitSounds</c>. The mod's own engine was written for 0.34 and lacks it, so .NET refuses the whole class and the
/// aircraft has no thrust. A class is refused when its mod is loaded, which is too early for a plugin to help, so this is a
/// BepInEx patcher. The author's file stays as it is: a copy with the missing, empty method goes to BepInEx/cache and is
/// loaded in its place.
/// </summary>
public static class Patcher
{
    internal const string File = "PWMk1.dll", Engine = "PWMk1.PWTurbojet", Duty = "SetCockpitSounds";

    private static readonly ManualLogSource Log = Logger.CreateLogSource("Mk.1 Fixes");

    // The shape BepInEx looks for in a patcher. No assembly of the game is rewritten.
    public static IEnumerable<string> TargetDLLs { get; } = new string[0];
    public static void Patch(AssemblyDefinition _) { }

    /// <summary>Called by BepInEx once the patchers are done, just before the plugins load.</summary>
    public static void Finish()
    {
        try { Install(new Harmony("tanged123.mk1fixes.patcher")); }
        catch (Exception e) { Log.LogError($"The Mk.1's engines won't work: {e}"); }
    }

    /// <summary>The longer LoadFile, because the short one only calls it and may be built into its callers.</summary>
    internal static void Install(Harmony harmony) =>
        harmony.Patch(typeof(Assembly).GetMethods().Single(method => method.Name == nameof(Assembly.LoadFile) && method.GetParameters().Length == 2),
            prefix: new HarmonyMethod(typeof(Patcher), nameof(BeforeLoadFile)));

    private static void BeforeLoadFile(ref string __0)
    {
        if (!string.Equals(Path.GetFileName(__0), File, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            string copy = Complete(__0, Path.Combine(Paths.CachePath, "Mk1Fixes"));
            if (copy == null) return;
            Log.LogInfo("Gave the Mk.1's engines the method that game version 0.35 asks for");
            __0 = copy;
        }
        catch (Exception e) { Log.LogError($"The Mk.1's engines won't work: {e}"); }
    }

    /// <summary>
    /// The path of a copy with the missing method, or null when the file needs none. The copy is kept in a folder named after
    /// the file's hash, so an update of the mod gets its own.
    /// </summary>
    internal static string Complete(string path, string cache)
    {
        byte[] bytes = System.IO.File.ReadAllBytes(path);
        // Cecil looks into the game's assemblies while it writes.
        using var assemblies = new DefaultAssemblyResolver();
        foreach (string place in new[] { Paths.ManagedPath, Paths.BepInExAssemblyDirectory, Path.GetDirectoryName(path) }) assemblies.AddSearchDirectory(place);
        using var module = ModuleDefinition.ReadModule(new MemoryStream(bytes), new ReaderParameters { AssemblyResolver = assemblies });
        TypeDefinition engine = module.GetType(Engine);
        if (engine == null || engine.Methods.Any(method => method.Name == Duty)) return null;

        using SHA256 sha = SHA256.Create();
        string folder = Path.Combine(cache, BitConverter.ToString(sha.ComputeHash(bytes), 0, 8).Replace("-", "")), copy = Path.Combine(folder, File);
        if (System.IO.File.Exists(copy)) return copy;

        var duty = new MethodDefinition(Duty, Mono.Cecil.MethodAttributes.Public | Mono.Cecil.MethodAttributes.HideBySig | Mono.Cecil.MethodAttributes.NewSlot
            | Mono.Cecil.MethodAttributes.Virtual | Mono.Cecil.MethodAttributes.Final, module.TypeSystem.Void);
        duty.Parameters.Add(new ParameterDefinition("useCockpitSounds", Mono.Cecil.ParameterAttributes.None, module.TypeSystem.Boolean));
        duty.Body.GetILProcessor().Emit(OpCodes.Ret);
        engine.Methods.Add(duty);

        // Under another name first, so a start that is cut off can't leave half a file behind.
        Directory.CreateDirectory(folder);
        string unfinished = copy + ".new";
        module.Write(unfinished);
        System.IO.File.Move(unfinished, copy);
        return copy;
    }
}
