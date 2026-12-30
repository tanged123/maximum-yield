using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace MaximumYield.Shared.Deck;

/// <summary>
/// Moves the needles, levers and second sticks of a cockpit, and gives the targeting camera a screen while it is on. All of it rests
/// unless somebody looks out of this cockpit.
/// </summary>
public sealed class DeckGauges : MonoBehaviour
{
    private const float KnotsPerSpeed = 1.94384f, FeetPerMetre = 3.28084f;
    private static readonly AccessTools.FieldRef<TacScreen, GameObject>
        TargetPage = AccessTools.FieldRefAccess<TacScreen, GameObject>("targetCamDisplay"), LandingPage = AccessTools.FieldRefAccess<TacScreen, GameObject>("landingCamDisplay");

    // Unity copies only arrays of its own and of simple types to a new aircraft, so there is one array for each kind of number.
    [SerializeField] private Aircraft aircraft;
    [SerializeField] private Cockpit cockpit;
    [SerializeField] private Renderer main;
    [SerializeField] private Renderer[] withoutCamera = Array.Empty<Renderer>(), withCamera = Array.Empty<Renderer>();
    [SerializeField] private Transform[] movers = Array.Empty<Transform>();
    [SerializeField] private int[] drives = Array.Empty<int>();
    [SerializeField] private Vector3[] axes = Array.Empty<Vector3>();
    [SerializeField] private Vector4[] scales = Array.Empty<Vector4>();
    [SerializeField] private bool[] endless = Array.Empty<bool>(), slides = Array.Empty<bool>();

    private TacScreen screen;
    private IEngine[] engines;

    internal void Set(Aircraft on, Cockpit script, Renderer mainScreen, Renderer[] plainPages, Renderer[] cameraPages, IReadOnlyList<DeckData.Mover> data, Transform[] things)
    {
        aircraft = on;
        cockpit = script;
        main = mainScreen;
        withoutCamera = plainPages;
        withCamera = cameraPages;
        int[] ours = Enumerable.Range(0, things.Length).Where(i => data[i].Drive != Drive.Stick && data[i].Drive != Drive.Throttle).ToArray();
        movers = ours.Select(i => things[i]).ToArray();
        drives = ours.Select(i => (int)data[i].Drive).ToArray();
        axes = ours.Select(i => DeckFitter.Vector(data[i].Axis).normalized).ToArray();
        scales = ours.Select(i => new Vector4(data[i].Scale.Low, data[i].Scale.High, data[i].Scale.From, data[i].Scale.To)).ToArray();
        endless = ours.Select(i => data[i].Scale.Endless).ToArray();
        slides = ours.Select(i => data[i].Slides).ToArray();
        Show(false);
    }

    private void LateUpdate()
    {
        if (main == null || !main.enabled || aircraft == null) return;
        if (screen == null && cockpit != null) screen = cockpit.GetComponentInChildren<TacScreen>(true);
        Show(screen != null && (On(TargetPage(screen)) || On(LandingPage(screen))));
        for (int i = 0; i < movers.Length; i++)
        {
            if (movers[i] == null) continue;
            Vector4 scale = scales[i];
            float place = new Scale(scale.x, scale.y, scale.z, scale.w, endless[i]).Of(Read((Drive)drives[i]));
            if (slides[i]) movers[i].localPosition = axes[i] * place;
            else movers[i].localRotation = Quaternion.AngleAxis(place, axes[i]);
        }

        static bool On(GameObject page) => page != null && page.activeSelf;
    }

    /// <summary>The game switches all of the cockpit on and off itself, so this uses another switch.</summary>
    private void Show(bool camera)
    {
        foreach (Renderer page in withoutCamera) page.forceRenderingOff = camera;
        foreach (Renderer page in withCamera) page.forceRenderingOff = !camera;
    }

    private float Read(Drive drive)
    {
        Transform body = aircraft.transform;
        ControlInputs inputs = aircraft.GetInputs();
        switch (drive)
        {
            case Drive.Roll: return -Mathf.DeltaAngle(0f, body.eulerAngles.z);
            case Drive.Pitch: return -Mathf.DeltaAngle(0f, body.eulerAngles.x);
            case Drive.Heading: return body.eulerAngles.y;
            case Drive.Height: return aircraft.GlobalPosition().y * FeetPerMetre;
            case Drive.Ground: return aircraft.radarAlt * FeetPerMetre;
            case Drive.Speed: return aircraft.speed * KnotsPerSpeed;
            case Drive.Climb: return aircraft.CockpitRB() is Rigidbody moving && moving != null ? moving.linearVelocity.y * FeetPerMetre * 60f : 0f;
            case Drive.Mach: return aircraft.speed / LevelInfo.GetSpeedOfSound(aircraft.GlobalPosition().y);
            case Drive.Load: return aircraft.gForce;
            case Drive.LeftEngine: return Turning(false);
            case Drive.RightEngine: return Turning(true);
            case Drive.Fuel: return aircraft.GetFuelLevel();
            case Drive.Clock: return NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.timeOfDay : 0f;
            case Drive.StickPitch: return inputs.pitch;
            case Drive.StickRoll: return inputs.roll;
            case Drive.Pedals: return inputs.yaw;
            case Drive.Lever: return inputs.throttle;
            default: return 0f;
        }
    }

    /// <summary>How fast the engine furthest to one side turns. An engine can be shot off.</summary>
    private float Turning(bool right)
    {
        engines ??= cockpit.GetEngineStates().Where(Alive).OrderBy(engine => aircraft.transform.InverseTransformPoint(engine.transform.position).x).ToArray();
        if (engines.Length == 0) return 0f;
        IEngine engine = engines[right ? engines.Length - 1 : 0];
        return Alive(engine) ? engine.GetRPMRatio() : 0f;

        static bool Alive(IEngine engine) => engine is Component thing && thing != null;
    }
}
