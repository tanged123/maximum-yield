using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// Lets the FQ-102 Hydra and the air-launched Mantis come back aboard. The C-75 Mothership's arm, approach and bookkeeping are made for the Q-4D, so this
/// tells them where a Hydra hangs, how the wings of both fold, and that a drone only fits into a bay for its own type.
/// </summary>
internal static class Hydras
{
    internal const string Mercator = "CargoJet1";

    /// <summary>
    /// From where a Q-4D's mount is in a bay to where a Hydra's is, in metres. The bar on their backs then hangs at the same
    /// height for the arm, and their noses are in line. Modpack Balance hangs them there (DroneBays.cs has the same number).
    /// </summary>
    internal static readonly Vector3 Shift = new Vector3(0f, 0.55f, -0.45f);

    /// <summary>How far the rudders lean out in flight, in degrees. In the bay they lie flat. The wings are level in flight.</summary>
    private const float RudderLean = 45f;

    private static Type wing;
    private static FieldInfo bays, unitOf, pod, comingFor, armOf, loading, supplies, stowed, grab, wings, skins;
    private static PropertyInfo usable, free, armOut;
    private static MethodInfo own, sparePod, pose, gripAt;

    internal static void Install(Harmony harmony)
    {
        Type deck = Mothership.Type("Deck"), arm = Mothership.Type("RecoveryArm");
        Type bay = AccessTools.Inner(deck, "Bay") ?? throw new MissingMemberException("Deck", "Bay");
        FieldInfo Field(string name) => AccessTools.DeclaredField(bay, name) ?? throw new MissingFieldException("Bay", name);
        PropertyInfo Property(string name) => AccessTools.DeclaredProperty(bay, name) ?? throw new MissingMemberException("Bay", name);
        (unitOf, pod, comingFor, armOf, loading, supplies) = (Field("Unit"), Field("Pod"), Field("Coming"), Field("Arm"), Field("Loading"), Field("Supplies"));
        (usable, free, armOut) = (Property("Usable"), Property("Free"), Mothership.Property("RecoveryArm", "Out"));
        bays = Mothership.Field("Deck", "Bays");
        own = Mothership.Method("Deck", "Own");
        sparePod = Mothership.Method("Deck", "SparePod");
        wing = AccessTools.Inner(arm, "Wing") ?? throw new MissingMemberException("RecoveryArm", "Wing");
        stowed = Mothership.Field("RecoveryArm", "_stowed");
        grab = Mothership.Field("RecoveryArm", "_grab");
        wings = Mothership.Field("RecoveryArm", "_wings");
        pose = Mothership.Method("RecoveryArm", "Pose");
        gripAt = Mothership.Method("RecoveryArm", "GripAt");
        skins = Mothership.Field("GrabPoint", "_skins");
        foreach (string name in new[] { "At", "Axis", "Folded", "Spread", "Parts" })
            if (AccessTools.DeclaredField(wing, name) == null) throw new MissingFieldException("Wing", name);
        // The other Place is the arm's.
        MethodInfo place = AccessTools.DeclaredMethod(deck, "Place", new[] { typeof(Aircraft), typeof(bool) }) ?? throw new MissingMethodException("Deck", "Place");

        HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Hydras), name);
        harmony.Patch(Mothership.Method("RecoveryArm", "Place"), postfix: Ours(nameof(AfterArmPlace)));
        harmony.Patch(Mothership.Method("RecoveryArm", "Attach"), postfix: Ours(nameof(AfterAttach)));
        harmony.Patch(Mothership.Method("RecoveryArm", "Catch"), prefix: Ours(nameof(BeforeCatch)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(MountedUnit), nameof(MountedUnit.Rearm)), postfix: Ours(nameof(AfterRearm)));
        harmony.Patch(Mothership.Method("GrabPoint", "Fit"), postfix: Ours(nameof(AfterGrabPoint)));
        harmony.Patch(Mothership.Method("Deck", "Never"), postfix: Ours(nameof(AfterNever)));
        harmony.Patch(Mothership.Method("Deck", "For_"), postfix: Ours(nameof(AfterFor)));
        harmony.Patch(sparePod, postfix: Ours(nameof(AfterSparePod)));
        harmony.Patch(Mothership.Method("Deck", "Way"), prefix: Ours(nameof(BeforeWay)));
        harmony.Patch(place, prefix: Ours(nameof(BeforePlace)));
        harmony.Patch(Mothership.Method("Deck", "Offered"), postfix: Ours(nameof(AfterOffered)));
    }

    internal static bool Is(UnitDefinition definition) => definition != null && definition.jsonKey == Drones.Hydra;

    /// <summary>Whether its own rack folds its wings, which the Mothership knows only of the Q-4D. The Mantis hangs where a Q-4D does.</summary>
    private static bool Folds(UnitDefinition definition) => Is(definition) || definition != null && definition.jsonKey == Drones.Mantis;

    /// <summary>
    /// Whether this drone gets an arm in this aircraft's bays. The C-75's own code sees to its Q-4D. Its racks of two Hydras
    /// one above the other get none: an arm reaches only one.
    /// </summary>
    internal static bool GetsArm(string carrier, UnitDefinition drone, int onRack) =>
        carrier == Mercator ? Folds(drone) && onRack == 1 : Folds(drone) || drone != null && drone.jsonKey == Drones.Hammerhead;

    // The arm and the drone that hangs on it.

    private static void AfterArmPlace(MountedUnit unit, ref Vector3 __result)
    {
        if (Is(unit.definition)) __result += Shift;
    }

    private static void AfterAttach(Component __instance, MountedUnit unit)
    {
        if (!Folds(unit.definition) || !(Folding(unit) is Behaviour folding)) return;
        var body = (Transform)AccessTools.Field(folding.GetType(), "pose").GetValue(folding);
        // The Hydra's own code soon removes everything else that hangs on the mount.
        ((Component)grab.GetValue(__instance)).transform.SetParent(body, true);
        // The arm stays where it is for a Q-4D, under the roof of the bay.
        Vector3 at = unit.transform.localPosition - (Is(unit.definition) ? Shift : Vector3.zero);
        stowed.SetValue(__instance, at);
        __instance.transform.localPosition = at;
        var list = (IList)wings.GetValue(__instance);
        foreach (Transform part in (Transform[])AccessTools.Field(folding.GetType(), "unfold").GetValue(folding)) list.Add(Wing(part));
        pose.Invoke(__instance, new[] { gripAt.Invoke(__instance, new object[] { 0f }), Quaternion.identity });
    }

    /// <summary>The component that unfolds its wings when it is let go, and folds them when it is rearmed.</summary>
    private static Behaviour Folding(MountedUnit unit) => unit.GetComponents<MonoBehaviour>().FirstOrDefault(part => part != null && part.GetType().Name == "MountedPose");

    /// <summary>A wing or rudder as the arm turns it. They are made level, so their turn in the bay is all that folds them.</summary>
    private static object Wing(Transform part)
    {
        part.localRotation.ToAngleAxis(out float angle, out Vector3 axis);
        object its = Activator.CreateInstance(wing, true);
        void Set(string field, object value) => AccessTools.DeclaredField(wing, field).SetValue(its, value);
        Set("At", part.localPosition);
        Set("Axis", axis);
        Set("Folded", angle);
        Set("Spread", part.name.StartsWith("rudder") ? RudderLean : 0f);
        var parts = (IList)AccessTools.DeclaredField(wing, "Parts").GetValue(its);
        parts.Add(Activator.CreateInstance(parts.GetType().GetGenericArguments()[0], part, part.localPosition, Quaternion.identity));
        return its;
    }

    /// <summary>While the arm has it, the arm folds the wings. Both at once would fight over them.</summary>
    private static void BeforeCatch(MountedUnit ____unit)
    {
        if (Folds(____unit.definition) && Folding(____unit) is Behaviour folding) folding.enabled = false;
    }

    private static void AfterRearm(MountedUnit __instance)
    {
        if (Folds(__instance.definition) && Folding(__instance) is Behaviour folding) folding.enabled = true;
    }

    /// <summary>The fairing is shaped for the Q-4D's back and would stand above the others'. The mast alone lies under its skin.</summary>
    private static void AfterGrabPoint(Transform drone, Component __result)
    {
        UnitDefinition definition = drone.TryGetComponent(out MountedUnit mounted) ? mounted.definition : drone.TryGetComponent(out Aircraft aircraft) ? aircraft.definition : null;
        if (!Folds(definition)) return;
        // Taken out of the scene rather than not drawn: the F-4E mod switches the drawing of every mount's parts back on.
        foreach (MeshRenderer part in (MeshRenderer[])skins.GetValue(__result)) part.gameObject.SetActive(false);
    }

    // Which bay. A carrier can have Hydras in some bays and Q-4Ds in others, and neither fits on the other's place.

    private static IEnumerable<object> Bays(object deck) => ((IList)bays.GetValue(deck)).Cast<object>();
    private static UnitDefinition TypeOf(object bay) => unitOf.GetValue(bay) is MountedUnit unit && unit != null ? unit.definition : null;
    private static bool Usable(object bay) => (bool)usable.GetValue(bay);
    private static bool Free(object bay) => (bool)free.GetValue(bay);

    /// <summary>Whether its bays hold more than one type of drone. The hold behind them then stays empty.</summary>
    private static bool IsMixed(object deck) => Bays(deck).Select(TypeOf).Where(type => type != null).Distinct().Count() > 1;

    /// <summary>Whether a bay for this drone is empty, or has its arm out for it already. Bays of one type leave that to the mod.</summary>
    private static bool HasRoom(object deck, Aircraft drone)
    {
        object[] fitting = Bays(deck).Where(bay => TypeOf(bay) == drone.definition && Usable(bay)).ToArray();
        return fitting.Length > 0 && (!IsMixed(deck) || fitting.Any(bay => Free(bay) || IsExpecting(bay, drone)));
    }

    private static bool IsExpecting(object bay, Aircraft drone) =>
        !(bool)loading.GetValue(bay) && ReferenceEquals(comingFor.GetValue(bay), drone) && (bool)armOut.GetValue(armOf.GetValue(bay));

    /// <summary>True if the C-75 or another carrier has this rack's drone in a bay that takes it back.</summary>
    internal static bool IsAboard(Component deck, MountedUnit from) => deck != null && Bays(deck).Any(bay => ReferenceEquals(unitOf.GetValue(bay), from));

    private static void AfterNever(Aircraft drone, Aircraft mother, ref string __result)
    {
        if (__result != null || mother == null || drone == null) return;
        Component deck = Fleet.Deck(mother);
        if (deck != null && !HasRoom(deck, drone)) __result = "lands at a base" + Homeless.NoRoom;
    }

    private static void AfterFor(Aircraft drone, ref object __result)
    {
        if (__result != null && !HasRoom(__result, drone)) __result = null;
    }

    private static void AfterSparePod(Aircraft drone, ref object __result)
    {
        if (Folds(drone.definition)) __result = null;
    }

    private static bool BeforeWay(object __instance, Aircraft drone, bool pods, ref bool __result)
    {
        if (!IsMixed(__instance)) return true;
        object its = own.Invoke(__instance, new object[] { drone });
        if (its != null)
        {
            __result = (pod.GetValue(its) as Component != null) == pods;
            return false;
        }
        bool spare = sparePod.Invoke(__instance, new object[] { drone }) != null;
        __result = pods ? spare : !spare && Bays(__instance).Any(bay => IsDropBay(bay, drone));
        return false;
    }

    private static bool BeforePlace(object __instance, Aircraft drone, bool pods, ref object __result)
    {
        if (!IsMixed(__instance)) return true;
        object its = own.Invoke(__instance, new object[] { drone });
        if (its != null) __result = (pod.GetValue(its) as Component != null) == pods ? its : null;
        else if (pods) __result = sparePod.Invoke(__instance, new object[] { drone });
        else __result = Bays(__instance).Where(bay => IsDropBay(bay, drone) && Free(bay)).OrderByDescending(bay => (int)supplies.GetValue(bay) > 0).FirstOrDefault();
        return false;
    }

    private static bool IsDropBay(object bay, Aircraft drone) => pod.GetValue(bay) as Component == null && TypeOf(bay) == drone.definition && Usable(bay);

    /// <summary>To come back as another class is a choice of Q-4Ds. The mod would make one of them out of any other.</summary>
    private static void AfterOffered(Aircraft mother, ref IEnumerable<string> __result)
    {
        Component deck = Fleet.Deck(mother);
        if (deck != null && Bays(deck).Any(bay => Folds(TypeOf(bay)))) __result = Enumerable.Empty<string>();
    }
}
