using System;
using System.Reflection;
using HarmonyLib;

namespace MissionWeather;

/// <summary>Finds pieces of another mod by name. Each throws a <see cref="MissingMemberException"/> when the piece isn't there.</summary>
internal static class Lookup
{
    internal static Type Find(string name) => AccessTools.TypeByName(name) ?? throw new MissingMemberException("Not found: " + name);

    internal static MethodInfo Method(Type type, string name, params Type[] parameters) =>
        AccessTools.DeclaredMethod(type, name, parameters.Length == 0 ? null : parameters) ?? throw new MissingMethodException(type.Name, name);

    internal static FieldInfo Field(Type type, string name, Type expected)
    {
        FieldInfo field = AccessTools.DeclaredField(type, name);
        return field != null && field.FieldType == expected ? field : throw new MissingFieldException(type.Name, name);
    }

    internal static MethodInfo Getter(Type type, string name, Type expected)
    {
        MethodInfo get = AccessTools.PropertyGetter(type, name);
        if (get == null || !expected.IsAssignableFrom(get.ReturnType)) throw new MissingMemberException(type.Name, name);
        return get;
    }
}
