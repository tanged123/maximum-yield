using System;
using UnityEngine;

namespace Sparrowhawk;

/// <summary>
/// Tilts the engines of one Sparrowhawk with the VT-7's jets, and turns its rotors with the VT-7's engine. Only looks and sound: the
/// forces are the VT-7's. The game copies this from the template, which only works for plain lists of Unity's own types.
/// </summary>
public sealed class Rotors : MonoBehaviour
{
    private const float LoudestSound = .55f, LowestPitch = .35f, PitchRange = .6f;

    /// <summary>A rotor whose engine is lost runs down in this time (s).</summary>
    private const float RunDown = 6f;

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private DuctedThrustSystem jets;
    [SerializeField] private Turbofan engine;

    /// <summary>The left side, then the right one.</summary>
    [SerializeField] private UnitPart[] tips = Array.Empty<UnitPart>();
    [SerializeField] private Transform[] engines = Array.Empty<Transform>(), hubs = Array.Empty<Transform>();
    [SerializeField] private Renderer[] blades = Array.Empty<Renderer>(), discs = Array.Empty<Renderer>();
    [SerializeField] private AudioSource sound;

    private readonly float[] speed = new float[2], turned = new float[2];
    private float tilt = 90f;

    internal void Set(Aircraft on, UnitPart[] wingtips, Transform[] nacelles, Transform[] rotors, Renderer[] still, Renderer[] blurred, AudioSource rotorSound)
    {
        aircraft = on;
        jets = on.GetComponentInChildren<DuctedThrustSystem>(true);
        engine = on.GetComponentInChildren<Turbofan>(true);
        if (jets == null || engine == null) throw new InvalidOperationException("the VT-7 has no swivelling jets any more");
        tips = wingtips;
        engines = nacelles;
        hubs = rotors;
        blades = still;
        discs = blurred;
        sound = rotorSound;
    }

    private void LateUpdate()
    {
        float ratio = engine != null ? Mathf.Clamp01(engine.GetRPMRatio()) : 0f;
        float height = aircraft.radarAlt - aircraft.definition.spawnOffset.y;
        tilt = TiltRules.Step(tilt, TiltRules.Wanted(jets != null ? jets.angle : 0f, height, aircraft.speed), Time.deltaTime);
        for (int i = 0; i < 2; i++)
        {
            bool lost = tips[i] == null || tips[i].IsDetached();
            speed[i] = lost || aircraft.disabled ? Mathf.MoveTowards(speed[i], 0f, Time.deltaTime / RunDown) : ratio;
            if (engines[i] == null || hubs[i] == null) continue;
            // The engine that has come off keeps the angle it had.
            if (!lost) engines[i].localRotation = Quaternion.AngleAxis(-tilt, Vector3.right);
            // The two rotors turn against each other.
            turned[i] = Mathf.Repeat(turned[i] + (i == 0 ? 360f : -360f) * TiltRules.TurnsPerSecond * speed[i] * Time.deltaTime, 360f);
            hubs[i].localRotation = Quaternion.AngleAxis(turned[i], Vector3.forward);
            bool blurred = speed[i] > TiltRules.Blurred;
            if (discs[i] != null && discs[i].enabled != blurred) discs[i].enabled = blurred;
            if (blades[i] != null && blades[i].enabled == blurred) blades[i].enabled = !blurred;
        }
        Hear(Mathf.Max(speed[0], speed[1]));
    }

    private void Hear(float ratio)
    {
        if (sound == null) return;
        bool heard = ratio > .02f && Time.timeScale > 0f;
        if (heard)
        {
            sound.volume = LoudestSound * ratio;
            sound.pitch = LowestPitch + PitchRange * ratio;
            if (!sound.isPlaying) sound.Play();
        }
        else if (sound.isPlaying)
        {
            sound.Stop();
        }
    }
}
