// The part of Unity that only this check needs, on top of the Looks check's stand-in (run.sh makes that one partial).
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public static partial class Engine
{
    public static void MaterialPropertyBlock__ctor(MaterialPropertyBlock b) { }
    public static bool MaterialPropertyBlock_get_isEmpty(MaterialPropertyBlock b) { return !All(b).Any(kv => kv.Value != null); }
    public static Texture MaterialPropertyBlock_GetTexture(MaterialPropertyBlock b, string name) { return Get<Texture>(b, name); }
    public static void MaterialPropertyBlock_SetTexture(MaterialPropertyBlock b, string name, Texture value) { Set(b, name, value); }
    public static void MaterialPropertyBlock_SetFloat(MaterialPropertyBlock b, string name, float value) { Set(b, name, value); }
    public static bool Renderer_HasPropertyBlock(Renderer r) { return All(r).Any(kv => kv.Key.StartsWith("block") && ((KeyValuePair<string, object>[])kv.Value).Length > 0); }
    public static void Renderer_GetPropertyBlock(Renderer r, MaterialPropertyBlock b) { Read(r, "block", b); }
    public static void Renderer_SetPropertyBlock(Renderer r, MaterialPropertyBlock b) { Write(r, "block", b); }
    public static void Renderer_GetPropertyBlock(Renderer r, MaterialPropertyBlock b, int slot) { Read(r, "block" + slot, b); }
    public static void Renderer_SetPropertyBlock(Renderer r, MaterialPropertyBlock b, int slot) { Write(r, "block" + slot, b); }
    public static bool Renderer_get_forceRenderingOff(Renderer r) { return Get<bool>(r, "forceRenderingOff"); }
    public static bool GameObject_get_activeInHierarchy(GameObject g) { for (Node n = Of(g); n != null; n = n.Parent) if (!n.Active) return false; return true; }
    public static Vector3 Transform_get_lossyScale(Transform t) { return Vector3.one; }
    public static Component Component_GetComponent(Component c, string type) { return null; }

    private static void Read(Renderer r, string key, MaterialPropertyBlock b)
    {
        foreach (var kv in All(b)) Set(b, kv.Key, null);
        foreach (var kv in Get<KeyValuePair<string, object>[]>(r, key) ?? new KeyValuePair<string, object>[0]) Set(b, kv.Key, kv.Value);
    }

    private static void Write(Renderer r, string key, MaterialPropertyBlock b) { Set(r, key, b == null ? new KeyValuePair<string, object>[0] : All(b).Where(kv => kv.Value != null).ToArray()); }
}
