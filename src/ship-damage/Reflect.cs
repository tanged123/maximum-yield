using System;
using System.Reflection;
using HarmonyLib;

namespace ShipDamage;

internal static class Reflect
{
    /// <summary>A field of the naval mod. Fails clearly when an update has renamed it, so that the change is left out.</summary>
    internal static FieldInfo Field(Type type, string name) =>
        AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.Name, name);
}
