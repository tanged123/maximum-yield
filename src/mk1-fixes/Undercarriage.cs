using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// What the mod's leg animation doesn't know: the doors of the wheel bays open before the legs come out and stay open, and the
/// wheels turn while the aircraft rolls. The mod drives itself on the ground, so the wheels only follow. It also makes the doors that
/// <see cref="Jets"/> moves.
/// </summary>
internal sealed class Undercarriage : MonoBehaviour
{
    /// <summary>How far a door opens, and the part of the legs' way after which it is open.</summary>
    internal const float Open = 97f, Early = 0.22f;

    /// <summary>The wheels touch the ground up to this height, in metres, and need about 2 s to run down in the air.</summary>
    private const float Touching = 1f, RunDown = 0.5f;

    private static AccessTools.FieldRef<object, float> progress;

    internal enum Kind { Door, Wheel, LiftDoor }

    /// <summary>A door or a wheel. The mod has no object for them, so every aircraft makes its own.</summary>
    internal sealed class Piece
    {
        internal Mesh Mesh;
        internal Material[] Materials;
        internal Vector3 Place;
        internal Quaternion Turn;

        internal Kind Kind => KindOf(Mesh.name);
    }

    internal static readonly List<Piece> Pieces = new();

    /// <summary>What a piece is, by its name in our files.</summary>
    internal static Kind KindOf(string name) =>
        name.StartsWith(Model.Ours + "wheel") ? Kind.Wheel : name.StartsWith(Model.Ours + "door_J") || name.StartsWith(Model.Ours + "door_K") ? Kind.LiftDoor : Kind.Door;

    // Unity copies these two from the prefab to each aircraft. There is one parent for each piece.
    [SerializeField] internal Component Legs;
    [SerializeField] internal Transform[] Parents;

    private readonly List<(Transform Door, float Side)> doors = new();
    private readonly List<(Transform Wheel, float Radius)> wheels = new();
    private Aircraft aircraft;
    private float shown = -1f, speed;

    /// <summary>The angle of a door that reaches to the given side of its hinge, for how far the legs are out.</summary>
    internal static float Angle(float side, float legs) => -side * Open * Mathf.SmoothStep(0f, 1f, legs / Early);

    /// <summary>The wheels' new speed in m/s.</summary>
    internal static float Roll(float speed, float ground, bool touching, float time) => touching ? ground : Mathf.MoveTowards(speed, 0f, Mathf.Max(Mathf.Abs(speed), 1f) * RunDown * time);

    /// <summary>How far the legs are out, from 0 to 1. Only the mod knows.</summary>
    internal static float Progress(object legs)
    {
        progress ??= AccessTools.FieldRefAccess<object, float>(AccessTools.Field(legs.GetType(), "progress"));
        return progress(legs);
    }

    private void Awake()
    {
        if (Legs == null) return; // the prefab itself, which is only being made
        aircraft = GetComponentInParent<Aircraft>();
        var jets = GetComponent<Jets>();
        for (int i = 0; i < Pieces.Count; i++)
        {
            Piece piece = Pieces[i];
            Bounds size = piece.Mesh.bounds;
            switch (piece.Kind)
            {
                case Kind.Wheel: wheels.Add((Make(piece, Parents[i]), size.extents.y)); break;
                case Kind.Door: doors.Add((Make(piece, Parents[i]), Mathf.Sign(size.center.x))); break;
                case Kind.LiftDoor: jets.Doors.Add((Make(piece, Parents[i]), Mathf.Sign(size.center.x))); break;
            }
        }
    }

    private static Transform Make(Piece piece, Transform parent)
    {
        var made = new GameObject(piece.Mesh.name) { layer = parent.gameObject.layer };
        made.transform.SetParent(parent, false);
        made.transform.localPosition = piece.Place;
        made.transform.localRotation = piece.Turn;
        made.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
        made.AddComponent<MeshRenderer>().sharedMaterials = piece.Materials;
        return made.transform;
    }

    private void LateUpdate()
    {
        float legs = Progress(Legs);
        if (legs != shown)
        {
            shown = legs;
            foreach ((Transform door, float side) in doors)
                if (door != null) door.localRotation = Quaternion.Euler(0f, 0f, Angle(side, legs));
        }
        if (legs <= 0f || aircraft == null || aircraft.rb == null) return;
        speed = Roll(speed, Vector3.Dot(aircraft.rb.velocity, aircraft.transform.forward), aircraft.radarAlt < Touching, Time.deltaTime);
        if (Mathf.Abs(speed) < 0.02f) return;
        foreach ((Transform wheel, float radius) in wheels)
            if (wheel != null) wheel.localRotation *= Quaternion.Euler(speed / radius * Mathf.Rad2Deg * Time.deltaTime, 0f, 0f);
    }
}
