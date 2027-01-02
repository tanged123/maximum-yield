using System;
using System.Reflection;
using HarmonyLib;

namespace PlaneVariants;

/// <summary>Members of the game, with an error that names the one that an update has changed.</summary>
internal static class Methods
{
    /// <param name="parameters">Needed only where the game has several methods of the name.</param>
    internal static MethodInfo Of(Type type, string name, Type[] parameters = null) =>
        AccessTools.DeclaredMethod(type, name, parameters) ?? throw new MissingMethodException(type.Name, name);

    internal static FieldInfo Field(Type type, string name) =>
        AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);

    internal static void Set(object owner, string field, object value) => Field(owner.GetType(), field).SetValue(owner, value);

    internal static T Get<T>(object owner, string field) => (T)Field(owner.GetType(), field).GetValue(owner);
}
