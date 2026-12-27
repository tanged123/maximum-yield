using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Sparrowhawk;

/// <summary>How a spinning rotor of the VL-49 looks and sounds. The Sparrowhawk's are drawn and heard the same way.</summary>
internal sealed class RotorLooks
{
    private static readonly AccessTools.FieldRef<ConstantSpeedProp, MeshFilter> DiscOf = AccessTools.FieldRefAccess<ConstantSpeedProp, MeshFilter>("propDisc");
    private static readonly AccessTools.FieldRef<ConstantSpeedProp, List<Mesh>> DiscMeshes = AccessTools.FieldRefAccess<ConstantSpeedProp, List<Mesh>>("propDiscMeshes");
    private static readonly AccessTools.FieldRef<ConstantSpeedProp, AudioSource> SourceOf = AccessTools.FieldRefAccess<ConstantSpeedProp, AudioSource>("propAudio");
    private static readonly AccessTools.FieldRef<ConstantSpeedProp, AudioClip> SoundOf = AccessTools.FieldRefAccess<ConstantSpeedProp, AudioClip>("exteriorSound");

    internal Mesh Disc { get; }
    internal Material DiscMaterial { get; }

    /// <summary>How far the disc reaches from its middle, in metres.</summary>
    internal float DiscRadius { get; }

    private readonly AudioSource like;
    private readonly AudioClip sound;

    internal RotorLooks(Aircraft tarantula)
    {
        ConstantSpeedProp rotor = tarantula.GetComponentsInChildren<ConstantSpeedProp>(true).FirstOrDefault() ?? throw new InvalidOperationException("the VL-49 has no rotors");
        Disc = DiscMeshes(rotor).LastOrDefault(mesh => mesh != null) ?? throw new InvalidOperationException("the VL-49's rotors have no disc");
        DiscMaterial = DiscOf(rotor).GetComponent<Renderer>().sharedMaterial;
        DiscRadius = Disc.bounds.extents.x;
        if (!(DiscRadius > 1f)) throw new InvalidOperationException("the VL-49's rotor disc is too small to be one");
        like = SourceOf(rotor);
        sound = SoundOf(rotor);
    }

    /// <summary>A silent source of the rotor's sound. <see cref="Rotors"/> turns it up.</summary>
    internal AudioSource AddSound(GameObject to)
    {
        AudioSource source = to.AddComponent<AudioSource>();
        source.clip = sound;
        source.outputAudioMixerGroup = like.outputAudioMixerGroup;
        source.minDistance = like.minDistance;
        source.maxDistance = like.maxDistance;
        source.rolloffMode = like.rolloffMode;
        source.dopplerLevel = like.dopplerLevel;
        source.spatialBlend = 1f;
        source.loop = true;
        source.playOnAwake = false;
        source.volume = 0f;
        return source;
    }
}
