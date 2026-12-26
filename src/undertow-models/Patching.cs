using System;
using System.Reflection;
using HarmonyLib;

namespace UndertowModels;

/// <summary>Finds parts of Undertow, or throws an error that names what is missing.</summary>
internal static class Patching
{
    internal static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);

    internal static FieldInfo Field(Type type, string name) =>
        AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.FullName, name);

    internal static Type Type(Assembly mod, string name) => mod.GetType(name) ?? throw new TypeLoadException("no " + name);

    internal static HarmonyMethod Own(Type owner, string name) => new HarmonyMethod(Method(owner, name));
}
