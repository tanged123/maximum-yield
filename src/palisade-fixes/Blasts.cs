using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>The game's own explosions, for show only: they hurt nobody.</summary>
internal static class Blasts
{
    /// <summary>A weapon that goes off with each size, and which of its effects.</summary>
    private static readonly Dictionary<string, GameObject> found = new Dictionary<string, GameObject>();

    /// <summary>The blast of a 45 kg warhead at twice its size, for an engine or a launcher.</summary>
    internal static void Medium(Vector3 at) => Play("SAM_Radar2", "airEffect", at, 2f);

    /// <summary>The blast of a heavy missile, for a tank or a wing that goes.</summary>
    internal static void Large(Vector3 at) => Play("AShM1", "airEffect", at, 1.5f);

    /// <summary>The largest blast in the game that isn't nuclear, for the crash.</summary>
    internal static void Huge(Vector3 at, bool water)
    {
        Play("bomb_demolition", "terrainEffect", at, 1f);
        if (water) Play("AShM1", "waterSurfaceEffect", at, 4f);
    }

    private static void Play(string weapon, string effect, Vector3 at, float size)
    {
        GameObject prefab = Find(weapon, effect);
        if (prefab == null) return;
        // Built asleep: the shock wave has to go before it starts, and the size has to be there when the particles do.
        var holder = new GameObject("PalisadeFixes blast");
        holder.SetActive(false);
        holder.transform.SetParent(Datum.origin, false);
        holder.transform.position = at;
        GameObject blast = Object.Instantiate(prefab, holder.transform);
        blast.transform.localPosition = Vector3.zero;
        blast.transform.rotation = Quaternion.LookRotation(Vector3.up);
        foreach (Shockwave wave in blast.GetComponentsInChildren<Shockwave>(true)) Object.DestroyImmediate(wave);
        if (size != 1f)
        {
            foreach (ParticleSystem particles in blast.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = particles.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            holder.transform.localScale = Vector3.one * size;
        }
        holder.SetActive(true);
        Object.Destroy(holder, 30f);
    }

    private static GameObject Find(string weapon, string effect)
    {
        string name = weapon + effect;
        if (found.TryGetValue(name, out GameObject known)) return known;
        GameObject prefab = null;
        if (Encyclopedia.Lookup.TryGetValue(weapon, out UnitDefinition one) && one.unitPrefab != null && one.unitPrefab.TryGetComponent(out Missile missile))
        {
            object warhead = AccessTools.Field(typeof(Missile), "warhead").GetValue(missile);
            prefab = (GameObject)AccessTools.Field(typeof(Missile.Warhead), effect).GetValue(warhead);
        }
        if (prefab == null) Plugin.Log.LogWarning($"The game has no {effect} of {weapon}, so the AC-91 goes without that blast.");
        return found[name] = prefab;
    }
}
