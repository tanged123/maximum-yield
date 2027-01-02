using System;
using System.Reflection;
using HarmonyLib;

namespace Mantis;

/// <summary>Members of the game, with an error that names the one that an update has changed.</summary>
internal static class Methods
{
    /// <param name="parameters">Needed only where the game has several methods of the name.</param>
    internal static MethodInfo Of(Type type, string name, Type[] parameters = null) =>
        AccessTools.DeclaredMethod(type, name, parameters) ?? throw new MissingMethodException(type.Name, name);

    internal static FieldInfo Field(Type type, string name) =>
        AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
}
