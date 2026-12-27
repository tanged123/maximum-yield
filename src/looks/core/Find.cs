using System;
using System.Reflection;
using HarmonyLib;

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
}
