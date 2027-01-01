using System;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

namespace InfantryCompat;

/// <summary>
/// In the game only weapons have a blast. An aircraft that crashes hurts itself, and its burning tanks scorch what touches
/// them, which a tank shrugs off. So soldiers stood unharmed in the middle of a wreck. Here every part that strikes something
/// hard takes the soldiers around it along, the further the heavier and faster it is, and so does a tank that goes up.
/// </summary>
internal static class Crashes
{
    /// <summary>Slower contacts are landings, taxiing and men who bump into a parked aircraft.</summary>
    internal const float HarmlessSpeed = 8f;

    private const float FarthestStrike = 10f, FarthestFire = 15f, SmallestFire = 3f;

    /// <summary>A soldier has 100. At the rim he is wounded.</summary>
    private const float AtCentre = 250f, AtRim = 50f;

    private static readonly Collider[] Near = new Collider[256];

    internal static void Hurt(Harmony harmony)
    {
        harmony.Patch(Patching.Method(typeof(AeroPart), "OnCollisionEnter"), postfix: Patching.Own(typeof(Crashes), nameof(Struck)));
        harmony.Patch(Patching.Method(typeof(FuelTank), "Fireball"),
            Patching.Own(typeof(Crashes), nameof(BeforeFire)), Patching.Own(typeof(Crashes), nameof(AfterFire)));
    }

    /// <summary>Half the cube root of the energy in kilojoules: 1 m for a wheel, 5 m for a tail at 50 m/s.</summary>
    internal static float StrikeRadius(float mass, float speed) =>
        speed < HarmlessSpeed ? 0f : Mathf.Min(0.5f * Mathf.Pow(0.0005f * mass * speed * speed, 1f / 3f), FarthestStrike);

    /// <summary>The cube root of the fuel in kilograms: 10 m for a ton.</summary>
    internal static float FireRadius(float fuel) => Mathf.Clamp(Mathf.Pow(Mathf.Max(fuel, 0f), 1f / 3f), SmallestFire, FarthestFire);

    private static bool Decides => NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active;

    private static void Struck(AeroPart __instance, Collision collision)
    {
        float speed = collision.relativeVelocity.magnitude;
        if (speed < HarmlessSpeed || __instance.rb == null || !Decides) return;
        if (collision.collider != null && Soldier(collision.collider, out UnitPart hit)) Wound(hit, AtCentre);
        if (collision.contactCount > 0) Around(collision.GetContact(0).point, StrikeRadius(__instance.rb.mass, speed));
    }

    private static void BeforeFire(GameObject ___fireballSpawn, out bool __state) => __state = ___fireballSpawn != null;

    private static void AfterFire(FuelTank __instance, GameObject ___fireballSpawn, bool __state)
    {
        if (!__state && ___fireballSpawn != null && Decides) Around(__instance.transform.position, FireRadius(__instance.fuelMass));
    }

    private static void Around(Vector3 centre, float radius)
    {
        int count = Physics.OverlapSphereNonAlloc(centre, radius, Near, PhysicsLayers.DefaultMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (Soldier(Near[i], out UnitPart part))
                Wound(part, Mathf.Lerp(AtCentre, AtRim, Vector3.Distance(Near[i].ClosestPoint(centre), centre) / radius));
        Array.Clear(Near, 0, count);
    }

    private static bool Soldier(Collider collider, out UnitPart part) =>
        collider.TryGetComponent(out part) && part.hitPoints > 0f && part.parentUnit != null && Roster.IsSquad(part.parentUnit.definition);

    /// <summary>Nobody is credited, as with everything else that a crash breaks.</summary>
    private static void Wound(UnitPart soldier, float damage) => soldier.TakeDamage(0f, 0f, 1f, 0f, damage, PersistentID.None);
}
