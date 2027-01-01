using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>
/// How an AC-91 ends. Its mod lets it hit the ground in one piece. Here it burns and loses a fin and a wing on the way down, with one
/// blast after another, and breaks into its sections where it hits. Every machine plays the blasts, the host breaks off the parts.
/// </summary>
public sealed class Wreck : MonoBehaviour
{
    /// <summary>Metres a second. Above this any touch is a crash.</summary>
    private const float Hard = 15f;

    /// <summary>Seconds that the wreck stays. The game takes other aircraft away after 30, when this one may still be falling.</summary>
    private const float Stays = 120f;

    /// <summary>In the order in which they come off on the ground. What hangs on them comes off with them.</summary>
    private static readonly string[] sections = { "BOW", "ROOT.P", "ROOT.S", "STERN", "PLENUM.P", "PLENUM.S", "BAY.P", "BAY.S" };

    private Aircraft plane;
    private Dictionary<string, AeroPart> parts;
    private bool falling, down;

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), "WaitRemoveAircraft"), prefix: new HarmonyMethod(typeof(Wreck), nameof(BeforeRemove)));

    private static void BeforeRemove(Aircraft __instance, ref float delay)
    {
        if (Mod.Is(__instance) && delay >= 30f) delay = Stays;
    }

    private void Start()
    {
        plane = GetComponent<Aircraft>();
        parts = Refit.Parts(plane);
        plane.onDisableUnit += Lost;
    }

    private void OnDestroy()
    {
        if (plane != null) plane.onDisableUnit -= Lost;
    }

    private bool Flying => plane != null && plane.networked && plane.rb != null;

    private void Lost(Unit unit)
    {
        if (falling || down || !Flying) return;
        // A menu or a mission takes it away whole.
        if (!parts.Values.Any(part => part == null || part.IsDetached() || part.hitPoints < 50f)) return;
        falling = true;
        StartCoroutine(Fall());
    }

    private void FixedUpdate()
    {
        if (!Flying || down || plane.rb.linearVelocity.sqrMagnitude < Hard * Hard) return;
        Vector3 at = plane.transform.position;
        if (at.y < Datum.LocalSeaY + 3f) Crash(new Vector3(at.x, Datum.LocalSeaY, at.z), true);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (down || !Flying || collision.body != null || collision.relativeVelocity.sqrMagnitude < Hard * Hard) return;
        Crash(collision.GetContact(0).point, false);
    }

    // ---------- on the way down ----------

    private IEnumerator Fall()
    {
        Plugin.Log.LogInfo($"{plane.definition.unitName} goes down from {plane.radarAlt:0} m.");
        ControlInputs inputs = plane.GetInputs();
        string side = Random.value < 0.5f ? "P" : "S";
        string[] coming = { "", "OUT." + side, "", "FIN." + (side == "P" ? "S" : "P"), "", "ROOT." + side, "", "STERN" };
        for (int step = 0; !down && step < 40; step++)
        {
            inputs.throttle = 0f;
            inputs.pitch = -0.25f;
            inputs.roll = side == "P" ? -0.5f : 0.5f;
            string part = step < coming.Length ? coming[step] : "";
            if (part != "" && Attached(part))
            {
                Blasts.Large(Middle(part));
                Break(part, 8f);
            }
            else if (step < 12 || step % 3 == 0) Blasts.Medium(Middle(Any()));
            yield return new WaitForSeconds(Random.Range(0.9f, 2f));
        }
    }

    // ---------- on the ground ----------

    private void Crash(Vector3 at, bool water)
    {
        down = true;
        if (plane.IsServer && !plane.disabled) plane.DisableUnit();
        Plugin.Log.LogInfo($"{plane.definition.unitName} hits the {(water ? "sea" : "ground")} at {plane.rb.linearVelocity.magnitude * 3.6f:0} km/h, {Time.timeSinceLevelLoad:0} s into the mission, and breaks up.");
        Blasts.Huge(at, water);
        StartCoroutine(BreakUp(water));
    }

    /// <summary>One section in each physics step, or the whole ship in one would stutter.</summary>
    private IEnumerator BreakUp(bool water)
    {
        foreach (string section in sections)
        {
            if (Attached(section)) Break(section, 20f);
            yield return new WaitForFixedUpdate();
        }
        for (int i = 0; i < 7; i++)
        {
            yield return new WaitForSeconds(Random.Range(0.3f, 1.1f));
            Vector3 at = Middle(Any());
            if (water && at.y < Datum.LocalSeaY) yield break;
            if (i < 3) Blasts.Large(at);
            else Blasts.Medium(at);
        }
    }

    private bool Attached(string part) => parts.TryGetValue(part, out AeroPart one) && one != null && !one.IsDetached();

    private string Any()
    {
        string[] left = parts.Where(one => one.Value != null && (Refit.Kind(one.Key) == "ENGINE" || sections.Contains(one.Key))).Select(one => one.Key).ToArray();
        return left.Length == 0 ? "KEEL" : left[Random.Range(0, left.Length)];
    }

    private Vector3 Middle(string part) => parts.TryGetValue(part, out AeroPart one) && one != null ? (one.CenterOfMass != null ? one.CenterOfMass.position : one.transform.position) : transform.position;

    /// <summary>Thrown away from the middle of the ship, at so many metres a second. The game tells the other players.</summary>
    private void Break(string part, float thrown)
    {
        if (!plane.IsServer) return;
        AeroPart one = parts[part];
        Vector3 from = one.transform.position - plane.transform.position;
        Vector3 away = (Middle(part) - plane.transform.position).normalized * thrown + Vector3.up * (thrown * 0.4f);
        plane.BreakPart(one.id, plane.rb.GetPointVelocity(one.transform.position) * (down ? 0.6f : 1f) + away, from);
    }
}
