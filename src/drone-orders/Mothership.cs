using System;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>Finds the parts of the C-75 Mothership mod that this plugin uses. They are internal to it, so they are looked up by name.</summary>
internal static class Mothership
{
    internal const string Guid = "c75.mothership";
    private const string Space = "MercatorStealthPods.";

    internal static bool Installed => Chainloader.PluginInfos.ContainsKey(Guid);

    internal static ConfigEntry<KeyCode> WheelKey() => (ConfigEntry<KeyCode>)Field("Plugin", "WheelKey").GetValue(null);

    /// <summary>The player's switch for the mod's own list, which counts for ours too.</summary>
    internal static ConfigEntry<bool> ListSwitch() => (ConfigEntry<bool>)Field("Plugin", "Status").GetValue(null);

    internal static Type Type(string name) =>
        AccessTools.TypeByName(Space + name) ?? throw new MissingMemberException("C-75 Mothership", name);

    internal static FieldInfo Field(string type, string name) =>
        AccessTools.DeclaredField(Type(type), name) ?? throw new MissingFieldException(type, name);

    internal static PropertyInfo Property(string type, string name) =>
        AccessTools.DeclaredProperty(Type(type), name) ?? throw new MissingMemberException(type, name);

    internal static MethodInfo Method(string type, string name) =>
        AccessTools.DeclaredMethod(Type(type), name) ?? throw new MissingMethodException(type, name);
}
