// Just enough of BepInEx, Harmony, Unity and the game for Sample.cs to compile. The names must be the real ones.

namespace BepInEx
{
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class BepInPlugin(string guid, string name, string version) : Attribute
    {
        public string Text { get; } = guid + name + version;
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    internal sealed class BepInDependency(string guid, int flags = 1) : Attribute
    {
        public string Text { get; } = guid + flags;
    }
}

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    internal sealed class HarmonyPatch(Type type, string method) : Attribute
    {
        public string Text { get; } = type + method;
    }

    internal static class AccessTools
    {
        internal static object Method(string name) => name;
    }

    internal static class Harmony
    {
        internal static object GetPatchInfo(object method) => method;
    }
}

namespace UnityEngine
{
    internal static class Object
    {
        internal static void FindObjectsOfType() { }
    }
}

internal static class Gun
{
    internal static void Fire() { }
}

internal static class Encyclopedia
{
    internal static readonly Dictionary<string, object> Lookup = new();
}

internal static class MissionLoading
{
    internal static void Prepare(Action work) => work();
}
