using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace AngelFlares;

/// <summary>Parts of Better Flares by name. A missing one is an error that names it, before anything has been changed.</summary>
internal static class Found
{
    internal static T Need<T>(T found, string name) where T : class => found ?? throw new MissingMemberException(name);

    internal static Type Type(Assembly betterFlares, string name) => Need(betterFlares.GetType("BetterFlares." + name), name);

    internal static MethodInfo Method(Type type, string name, params Type[] parameters) =>
        Need(AccessTools.DeclaredMethod(type, name, parameters), name);

    internal static ConfigEntryBase Setting(ConfigFile settings, string section, string name)
    {
        var wanted = new ConfigDefinition(section, name);
        return settings.ContainsKey(wanted) ? settings[wanted] : throw new MissingMemberException($"the setting {section}, {name}");
    }
}
