using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace InfantryCompat;

internal static class Patching
{
    /// <summary>Finds a type that is internal to NO Infantry, or throws an error that names it.</summary>
    internal static Type Type(Assembly mod, string name) =>
        mod.GetType("NOInfantry.Squads." + name) ?? throw new TypeLoadException("no " + name);

    /// <summary>Finds a method, or throws an error that names it.</summary>
    internal static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);

    internal static HarmonyMethod Own(Type owner, string name) => new(Method(owner, name));

    /// <summary>Takes back every patch that a class of NO Infantry has made. Throws if it has made none.</summary>
    internal static void Remove(Harmony harmony, Type patchClass)
    {
        bool found = false;
        foreach (MethodBase target in Harmony.GetAllPatchedMethods().ToList())
        {
            Patches patches = Harmony.GetPatchInfo(target);
            foreach (Patch patch in patches.Prefixes.Concat(patches.Postfixes).Concat(patches.Transpilers).Concat(patches.Finalizers))
            {
                if (patch.PatchMethod.DeclaringType != patchClass) continue;
                harmony.Unpatch(target, patch.PatchMethod);
                found = true;
            }
        }
        if (!found) throw new InvalidOperationException(patchClass.Name + " patches nothing");
    }

    /// <summary>For methods that shouldn't run at all.</summary>
    internal static bool Skip() => false;
}
