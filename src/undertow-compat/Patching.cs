using System;
using System.Reflection;
using HarmonyLib;

namespace UndertowCompat;

internal static class Patching
{
    /// <summary>Finds a method, or throws an error that names it.</summary>
    internal static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);

    /// <summary>Finds a type that is internal to a mod, or throws an error that names it.</summary>
    internal static Type Type(Assembly mod, string name) => mod.GetType(name) ?? throw new TypeLoadException("no " + name);

    internal static HarmonyMethod Own(Type owner, string name) => new(Method(owner, name));
}
