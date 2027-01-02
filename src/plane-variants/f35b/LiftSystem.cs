using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace PlaneVariants.F35b;

/// <summary>
/// A fan behind the cockpit and a nozzle that turns down, run by the game's own code for the FS-20 Vortex. That code balances the fan against
/// the nozzle, opens the doors, holds a hover and lets computer pilots land on a small deck. Here it gets the parts of another aircraft.
/// What they look like is the business of our plugin Looks, which finds them by their names.
/// </summary>
internal static class LiftSystem
{
    internal const string Donor = "SmallFighter1", Last = "Lift nozzle 3";

    /// <summary>The nozzle's first joint, and the middle of the fan, from the aircraft's middle.</summary>
    internal static readonly Vector3 Joint = new Vector3(0f, -0.08f, -4.2f), Fan = new Vector3(0f, 0.25f, 2.94f);

    /// <summary>How far apart the joints are while the nozzle looks back, and while it looks down.</summary>
    internal const float Short = 0.15f, Long = 0.45f;

    internal static void Fit(Aircraft aircraft, Aircraft vortex)
    {
        AeroPart front = Equipment.Part(aircraft, "fuselage"), tail = Equipment.Part(aircraft, "tail");
        var engine = Equipment.Only<Turbojet>(aircraft);
        var system = aircraft.gameObject.AddComponent<SwivelDuctSystem>();

        // Yaw swings the whole nozzle around the aircraft's long axis, which does nothing until it looks down.
        Transform swing = Place(aircraft, "Lift nozzle swing", Joint, tail), one = Under(swing, "Lift nozzle 1", 0f), two = Under(one, "Lift nozzle 2", Short), three = Under(two, Last, Short);
        Transform nozzle = Equipment.Only<JetNozzle>(aircraft).transform;
        nozzle.SetParent(three, true);
        aircraft.GetComponentsInChildren<Transform>(true).FirstOrDefault(other => other.name == "heat_haze")?.SetParent(three, true);

        Transform blades = Place(aircraft, "Lift fan", Fan, front), thrust = Place(aircraft, "Lift fan thrust", Fan, front);
        thrust.localEulerAngles = new Vector3(-93.5f, 0f, 0f); // leans back a little, because the nozzle still pushes ahead a little in a hover
        Transform door = Place(aircraft, "Lift fan door", new Vector3(0f, 1.112f, 2.126f), front);
        Transform left = Place(aircraft, "Lift intake door L", new Vector3(-0.45f, 0.911f, 1.44f), front), right = Place(aircraft, "Lift intake door R", new Vector3(0.45f, 0.911f, 1.44f), front);
        foreach (string still in new[] { "Lift frame", "Lift vanes" }) Place(aircraft, still, Vector3.zero, front); // what doesn't move: the openings' insides, and the vanes in the belly
        AudioSource[] sounds = Sounds(vortex, blades.gameObject);

        Methods.Set(system, "aircraft", aircraft);
        Fill(system, "bearings", new Dictionary<string, object>
        {
            ["transform"] = swing, ["minAngles"] = Vector3.zero, ["maxAngles"] = Vector3.zero, ["yawFactor"] = new Vector3(0f, 0f, 15f), ["adjustmentCurve"] = AnimationCurve.Linear(0f, 0f, 1f, 1f), ["useCurve"] = false,
        });
        Fill(system, "movingPanels", Bend(one, 0f, 0f, 10f, tail), Bend(two, Short, Long, 0f, tail), Bend(three, Short, Long, 0f, tail));
        Fill(system, "thrustDoors", Door(door, new Vector3(-62f, 0f, 0f)), Door(left, new Vector3(0f, 0f, 106f)), Door(right, new Vector3(0f, 0f, -106f)));
        Fill(system, "liftFans", new Dictionary<string, object>
        {
            ["part"] = front, ["thrustTransform"] = thrust, ["nozzleThrustTransform"] = Methods.Get<Transform>(nozzle.GetComponent<JetNozzle>(), "thrustTransform"), ["bladeTransform"] = blades, ["jet"] = engine,
            ["intakeAudioSource"] = sounds[0], ["exhaustAudioSource"] = sounds[1], ["thrustProportion"] = 0.83f,
            ["pitchFactor"] = -44000f,     // turns this aircraft as fast as the Vortex's fan turns that one
            ["parasiticLoss"] = 42000f,    // the fan is far ahead of the balance point, so it lifts more for each part of thrust
            ["rotateSpeed"] = 4000f,
        });
        Fill(system, "thrusters", Thruster(aircraft, engine, "wing1b_L", -1f), Thruster(aircraft, engine, "wing1b_R", 1f));
        foreach ((string field, float value) in new[] { ("maxSwivelAirspeed", 139f), ("swivelSpeed", 0.25f), ("thrustDoorSpeed", 0.25f), ("shortLandingSpeed", 45f), ("shortTakeoffSpeed", 40f) }) Methods.Set(system, field, value);

        // What holds the hover. Nothing writes to these numbers, but a copy keeps the two aircraft apart all the same.
        FieldInfo hover = Methods.Field(typeof(ControlsFilter), "autoHover");
        object theirs = hover.GetValue(Equipment.Only<ControlsFilter>(vortex)), ours = Activator.CreateInstance(hover.FieldType, true);
        foreach (FieldInfo field in hover.FieldType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) field.SetValue(ours, field.GetValue(theirs));
        hover.SetValue(Equipment.Only<ControlsFilter>(aircraft), ours);
    }

    private static Transform Place(Aircraft aircraft, string name, Vector3 at, AeroPart carrier)
    {
        Transform place = new GameObject(name).transform;
        place.SetParent(aircraft.transform, false);
        place.localPosition = at;
        place.SetParent(carrier.transform, true);
        return place;
    }

    private static Transform Under(Transform parent, string name, float behind)
    {
        Transform place = new GameObject(name).transform;
        place.SetParent(parent, false);
        place.localPosition = new Vector3(0f, 0f, -behind);
        return place;
    }

    private static Dictionary<string, object> Bend(Transform joint, float from, float to, float drag, AeroPart part) => new Dictionary<string, object>
    {
        ["transform"] = joint, ["minPosition"] = new Vector3(0f, 0f, -from), ["maxPosition"] = new Vector3(0f, 0f, -to), ["minRotation"] = Vector3.zero, ["maxRotation"] = new Vector3(-30f, 0f, 0f), ["extraDrag"] = drag, ["unitPart"] = part,
    };

    private static Dictionary<string, object> Door(Transform hinge, Vector3 open) => new Dictionary<string, object> { ["transform"] = hinge, ["minAngle"] = Vector3.zero, ["maxAngle"] = open };

    private static Dictionary<string, object> Thruster(Aircraft aircraft, Turbojet engine, string wing, float side)
    {
        AeroPart part = Equipment.Part(aircraft, wing);
        Transform post = Place(aircraft, "Lift roll post " + (side < 0f ? "L" : "R"), new Vector3(3f * side, -0.2f, -0.6f), part);
        post.localEulerAngles = new Vector3(-90f, 0f, 0f);
        return new Dictionary<string, object> { ["jet"] = engine, ["part"] = part, ["thrustTransform"] = post, ["maxThrust"] = 17000f, ["rollFactor"] = side, ["minSwivel"] = 0.1f, ["minAlt"] = -1f, ["maxSpeed"] = 120f };
    }

    private static AudioSource[] Sounds(Aircraft vortex, GameObject carrier)
    {
        AudioSource[] theirs = Equipment.Part(vortex, "liftFan").GetComponents<AudioSource>();
        if (theirs.Length != 2) throw new InvalidOperationException("the Vortex's fan has other sounds now");
        return theirs.Select(source =>
        {
            AudioSource sound = carrier.AddComponent<AudioSource>();
            sound.clip = source.clip;
            sound.outputAudioMixerGroup = source.outputAudioMixerGroup;
            sound.loop = source.loop;
            sound.playOnAwake = source.playOnAwake;
            sound.pitch = source.pitch;
            sound.volume = 0f;
            sound.spatialBlend = source.spatialBlend;
            sound.dopplerLevel = source.dopplerLevel;
            sound.rolloffMode = source.rolloffMode;
            sound.minDistance = source.minDistance;
            sound.maxDistance = source.maxDistance;
            return sound;
        }).ToArray();
    }

    /// <summary>The game keeps these in private classes of its own, so they are filled by name.</summary>
    private static void Fill(SwivelDuctSystem system, string field, params Dictionary<string, object>[] entries)
    {
        FieldInfo list = Methods.Field(typeof(SwivelDuctSystem), field);
        Type kind = list.FieldType.GetElementType();
        Array all = Array.CreateInstance(kind, entries.Length);
        for (int i = 0; i < entries.Length; i++)
        {
            object entry = Activator.CreateInstance(kind, true);
            foreach (KeyValuePair<string, object> value in entries[i]) Methods.Set(entry, value.Key, value.Value);
            all.SetValue(entry, i);
        }
        list.SetValue(system, all);
    }
}
