using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace MissionPictures;

/// <summary>
/// Takes the pictures of a mission's <see cref="ShotList"/> with a camera of its own, so the player's view doesn't change
/// and the HUD isn't in them. Each unit is photographed twice: soon after it appears, wherever the player is, and once
/// the player's view comes near it, when the game draws the sea and the ground around it in full.
/// </summary>
internal sealed class Photographer
{
    private const int Width = 1200, Height = 670; // twice the size of the game's own mission pictures
    private const float Fov = 35f;
    private const float SettleSeconds = 20f;      // from a unit appearing to its first picture
    private const float NearMetres = 6000f;
    private const float Clearance = 3f;           // camera at least this far above the sea or the ground

    private static readonly AccessTools.FieldRef<TargetCam, Camera> TargetCamera = AccessTools.FieldRefAccess<TargetCam, Camera>("cam");

    private readonly string folder;
    private readonly Func<bool> wanted;
    private readonly Dictionary<string, float> seenSince = new();
    private readonly HashSet<string> tried = new();
    private List<ShotList.Shot> shots = new();
    private string album;
    private Mission mission;

    internal Photographer(string folder, Func<bool> wanted)
    {
        this.folder = folder;
        this.wanted = wanted;
    }

    internal IEnumerator Run()
    {
        var pause = new WaitForSeconds(2f);
        while (true)
        {
            yield return pause;
            if (!MissionManager.IsRunning || !wanted())
            {
                mission = null;
                continue;
            }
            if (!ReferenceEquals(mission, MissionManager.CurrentMission)) Open(MissionManager.CurrentMission);
            if (shots.Count == 0 || !Next(out Unit unit, out ShotList.Shot shot, out string file)) continue;
            tried.Add(file); // once per mission, also when it fails
            yield return Take(unit, shot, file);
        }
    }

    /// <summary>Reads the shot list of a mission that has just started; a mission without one gets an empty list.</summary>
    private void Open(Mission started)
    {
        mission = started;
        shots = new List<ShotList.Shot>();
        seenSince.Clear();
        tried.Clear();
        try
        {
            if (string.IsNullOrEmpty(started?.Name)) return;
            string list = Path.Combine(MissionGroup.UserGroup.GetFolder(started.Name), ShotList.FileName);
            if (!File.Exists(list)) return;
            shots = ShotList.Parse(File.ReadAllLines(list), line => Plugin.Log.LogWarning($"{started.Name}: can't read the shot \"{line}\""));
            album = Path.Combine(folder, started.Name);
            Directory.CreateDirectory(album);
            Plugin.Log.LogInfo($"{started.Name}: {shots.Count} units to photograph");
        }
        catch (Exception e)
        {
            shots.Clear();
            Plugin.Log.LogWarning($"No photos of this mission: {e.Message}");
        }
    }

    /// <summary>The first picture that is still missing and can be taken now.</summary>
    private bool Next(out Unit unit, out ShotList.Shot shot, out string file)
    {
        Camera view = View();
        for (int i = 0; view != null && i < shots.Count; i++)
        {
            shot = shots[i];
            if (!UnitRegistry.TryGetUnit(shot.Unit, out unit) || unit.disabled) continue;
            if (!seenSince.TryGetValue(shot.Unit, out float since)) seenSince[shot.Unit] = since = Time.timeSinceLevelLoad;
            if (Time.timeSinceLevelLoad - since < SettleSeconds) continue;
            bool near = (unit.transform.position - view.transform.position).sqrMagnitude < NearMetres * NearMetres;
            file = Path.Combine(album, FileName(i, shot.Unit, near));
            if (!tried.Contains(file) && !File.Exists(file)) return true;
        }
        unit = null;
        shot = default;
        file = null;
        return false;
    }

    internal static string FileName(int index, string unit, bool near)
    {
        foreach (char bad in Path.GetInvalidFileNameChars()) unit = unit.Replace(bad, '_');
        return $"{index + 1:00} {unit} {(near ? "near" : "far")}.jpg";
    }

    private static Camera View()
    {
        CameraStateManager cameras = SceneSingleton<CameraStateManager>.i;
        return cameras != null ? cameras.mainCamera : null;
    }

    private static IEnumerator Take(Unit unit, ShotList.Shot shot, string file)
    {
        RenderTexture picture = null;
        Camera camera = null;
        try
        {
            picture = new RenderTexture(Width, Height, 24) { name = "MissionPictures" };
            camera = MakeCamera(View(), picture);
            Aim(camera.transform, unit, shot);
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"No photo of {shot.Unit}: {e.Message}");
            Release(camera, picture);
            yield break;
        }

        // One frame to set the camera up, one that counts.
        yield return new WaitForEndOfFrame();
        if (unit != null && camera != null) Aim(camera.transform, unit, shot);
        yield return new WaitForEndOfFrame();
        if (camera == null) // the mission ended
        {
            Release(null, picture);
            yield break;
        }
        camera.enabled = false;

        AsyncGPUReadbackRequest copy = AsyncGPUReadback.Request(picture, 0, TextureFormat.RGB24);
        while (!copy.done) yield return null;
        if (copy.hasError) Plugin.Log.LogWarning($"The photo of {shot.Unit} got lost on the graphics card");
        else Save(copy.GetData<byte>().ToArray(), file);
        Release(camera, picture);
    }

    private static Camera MakeCamera(Camera view, RenderTexture picture)
    {
        Camera camera = new GameObject("MissionPictures").AddComponent<Camera>();
        camera.CopyFrom(view);
        // The aircraft's target camera leaves out the cockpit and HUD layers.
        if (GameManager.GetLocalAircraft(out Aircraft own) && own.targetCam != null && TargetCamera(own.targetCam) != null)
            camera.cullingMask = TargetCamera(own.targetCam).cullingMask;
        camera.targetTexture = picture;
        camera.nearClipPlane = 0.5f;
        camera.fieldOfView = Fov;
        camera.enabled = true;

        // Post-processing and shadows as in the player's view.
        Type settings = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        Component from = settings == null ? null : view.GetComponent(settings);
        if (from != null)
        {
            Component to = camera.GetComponent(settings) ?? camera.gameObject.AddComponent(settings);
            foreach (string name in new[] { "renderPostProcessing", "volumeLayerMask", "antialiasing", "renderShadows" })
            {
                var property = AccessTools.Property(settings, name);
                property?.SetValue(to, property.GetValue(from));
            }
        }
        return camera;
    }

    private static void Aim(Transform camera, Unit unit, ShotList.Shot shot)
    {
        Vector3 centre = unit.transform.position;
        float length = Mathf.Max(unit.definition.length, unit.definition.width, 5f);
        Vector3 nose = Vector3.ProjectOnPlane(unit.transform.forward, Vector3.up).normalized;
        Vector3 position = centre + Offset(nose, shot, length);

        float floor = Datum.LocalSeaY;
        if (Physics.Raycast(new Vector3(position.x, centre.y + 2000f, position.z), Vector3.down, out RaycastHit ground, 4000f)) floor = Mathf.Max(floor, ground.point.y);
        bool submerged = centre.y < Datum.LocalSeaY - unit.definition.height;
        if (!submerged) position.y = Mathf.Max(position.y, floor + Clearance);
        camera.SetPositionAndRotation(position, Quaternion.LookRotation(centre - position));
    }

    /// <summary>From the unit to the camera.</summary>
    internal static Vector3 Offset(Vector3 nose, ShotList.Shot shot, float length)
    {
        float bearing = shot.Bearing * Mathf.Deg2Rad, height = shot.Height * Mathf.Deg2Rad;
        var right = new Vector3(nose.z, 0f, -nose.x);
        Vector3 level = nose * Mathf.Cos(bearing) + right * Mathf.Sin(bearing);
        return (level * Mathf.Cos(height) + Vector3.up * Mathf.Sin(height)) * (length * shot.Distance);
    }

    /// <summary>Packs and writes the picture on another thread, so the flight doesn't hitch.</summary>
    private static void Save(byte[] pixels, string file) => Task.Run(() =>
    {
        try
        {
            File.WriteAllBytes(file, ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8_SRGB, Width, Height, 0, 92));
            Plugin.Log.LogInfo("Photo saved: " + Path.GetFileName(file));
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"A photo could not be saved: {e.Message}");
        }
    });

    private static void Release(Camera camera, RenderTexture picture)
    {
        if (camera != null) UnityEngine.Object.Destroy(camera.gameObject);
        if (picture == null) return;
        picture.Release();
        UnityEngine.Object.Destroy(picture);
    }
}
