using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks;

/// <summary>Finds parts of a mod or the game, or throws an error that names what is missing.</summary>
internal static class Find
{
    internal static Type Type(Assembly mod, string name) => mod.GetType(name) ?? throw new TypeLoadException("no " + name);

    internal static MethodInfo Method(Type type, string name, Type[] parameters = null) =>
        AccessTools.DeclaredMethod(type, name, parameters) ?? throw new MissingMethodException(type.FullName, name);

    internal static MethodInfo Method(Assembly mod, string type, string name, Type[] parameters = null) => Method(Type(mod, type), name, parameters);

    internal static FieldInfo Field(Type type, string name) =>
        AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.FullName, name);

    /// <summary>One of our own methods, for a patch.</summary>
    internal static HarmonyMethod Own(Type owner, string name) => new HarmonyMethod(Method(owner, name));

    /// <summary>What every aircraft of a kind is copied from, or null if it isn't installed. Blueprinter adds the mods' aircraft, so they aren't there when the plugin starts.</summary>
    internal static GameObject Aircraft(string key) =>
        Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition unit) ? unit.unitPrefab : null;
}
