using System;
using System.Linq;
using UnityEngine;

namespace Nightjar;

/// <summary>
/// Keeps the flight deck's own instruments up to date: two small screens and three dials. It also keeps the camera from leaning
/// through the low roof. All of it rests unless somebody looks out of this cockpit.
/// </summary>
[DefaultExecutionOrder(110)]        // after the game's camera
public sealed class Instruments : MonoBehaviour
{
    /// <summary>The dials, by the pictures on them: climb, height and voltage.</summary>
    internal static readonly string[] Needles = { "vsi", "height", "bus" };

    /// <summary>One of the two screens is drawn anew at each of these (s).</summary>
    private const float Interval = .1f;

    /// <summary>The room for the pilot's eye: an egg around this point, from the eye's own place, with these half widths (m). It stays 9 cm off everything.</summary>
    private static readonly Vector3 RoomAt = new Vector3(0f, -.12f, .05f), Room = new Vector3(.25f, .17f, .22f);

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private HighSpeed speed;
    [SerializeField] private MeshRenderer left, right;
    [SerializeField] private Transform[] needles = Array.Empty<Transform>();
    [SerializeField] private Vector3[] axes = Array.Empty<Vector3>();

    /// <summary>Left, then right.</summary>
    [SerializeField] private Turbojet[] engines = Array.Empty<Turbojet>();

    private readonly float[] heights = new float[Screens.Seconds + 1];
    private int known;
    private float nextHeight, nextDrawing;
    private bool enginesNext;
    private Texture2D flightPicture, enginePicture;
    private Material flightGlass, engineGlass;

    internal void Set(Aircraft on, MeshRenderer leftScreen, MeshRenderer rightScreen, Transform[] turning, Vector3[] about)
    {
        aircraft = on;
        speed = on.GetComponent<HighSpeed>();
        left = leftScreen;
        right = rightScreen;
        needles = turning;
        axes = about;
        engines = on.GetComponentsInChildren<Turbojet>(true).OrderBy(engine => on.transform.InverseTransformPoint(engine.transform.position).x).ToArray();
        if (engines.Length != 2) throw new InvalidOperationException("the KR-67 no longer has two engines");
    }

    private void LateUpdate()
    {
        // The game switches the screens on when somebody looks out of the cockpit.
        if (left == null || !left.enabled || aircraft == null)
        {
            known = 0;
            return;
        }
        KeepInside();
        Reading now = Read();
        for (int i = 0; i < needles.Length; i++)
            if (needles[i] != null) needles[i].localRotation = Quaternion.AngleAxis(Screens.Turn(i, now), axes[i]);
        float time = Time.timeSinceLevelLoad;
        if (known == 0 || time >= nextHeight)
        {
            nextHeight = time + 1f;
            if (known == heights.Length) Array.Copy(heights, 1, heights, 0, --known);
            heights[known++] = now.Height;
        }
        if (flightPicture != null && Time.unscaledTime < nextDrawing) return;
        nextDrawing = Time.unscaledTime + Interval;
        if (flightPicture == null)
        {
            Show(Screens.Flight(now, heights, known), left, ref flightPicture, ref flightGlass);
            Show(Screens.Engines(now), right, ref enginePicture, ref engineGlass);
        }
        else if (enginesNext = !enginesNext) Show(Screens.Engines(now), right, ref enginePicture, ref engineGlass);
        else Show(Screens.Flight(now, heights, known), left, ref flightPicture, ref flightGlass);
    }

    private Reading Read()
    {
        float height = aircraft.GlobalPosition().y;
        Rigidbody body = aircraft.CockpitRB();
        return new Reading
        {
            Mach = aircraft.speed / LevelInfo.GetSpeedOfSound(height), Height = height, Climb = body != null ? body.linearVelocity.y : 0f, Ground = aircraft.radarAlt,
            LeftEngine = Share(engines[0]), RightEngine = Share(engines[1]), Fuel = aircraft.GetFuelLevel(),
            Heat = (SpeedRules.Heat(aircraft.speed) - 1f) / (SpeedRules.Hotter - 1f), Lit = speed != null && speed.Flame > 0f,
            Feet = PlayerSettings.unitSystem != PlayerSettings.UnitSystem.Metric
        };

        // An engine can be shot off.
        float Share(Turbojet engine) => engine != null ? engine.GetRPMRatio() : 0f;
    }

    private static void Show(Screens.Page page, MeshRenderer screen, ref Texture2D picture, ref Material glass)
    {
        if (picture == null)
        {
            picture = new Texture2D(page.Wide, page.High, TextureFormat.RGBA32, true) { name = "XF-72 small screen", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            glass = new Material(screen.sharedMaterial);
            glass.SetTexture("_EmissionMap", picture);
            screen.sharedMaterial = glass;
        }
        picture.SetPixelData(page.Dots, 0);
        picture.Apply(true, false);
    }

    /// <summary>Leaning, turning the head and hard turns move the camera further than this low cabin has room for.</summary>
    private void KeepInside()
    {
        CameraStateManager camera = SceneSingleton<CameraStateManager>.i;
        if (camera == null || camera.followingUnit != aircraft || camera.mainCamera == null) return;
        Vector3 at = transform.InverseTransformPoint(camera.mainCamera.transform.position), inside = Inside(at);
        if (inside != at) camera.transform.position += transform.TransformVector(inside - at);
    }

    /// <summary>The nearest place towards the middle of the room.</summary>
    internal static Vector3 Inside(Vector3 at)
    {
        Vector3 off = at - RoomAt;
        float x = off.x / Room.x, y = off.y / Room.y, z = off.z / Room.z, far = Mathf.Sqrt(x * x + y * y + z * z);
        return far <= 1f ? at : RoomAt + off / far;
    }

    private void OnDestroy()
    {
        Destroy(flightPicture);
        Destroy(enginePicture);
        Destroy(flightGlass);
        Destroy(engineGlass);
    }
}
