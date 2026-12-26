using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipDamage;

/// <summary>
/// Blows guns and launchers off the ship. They are the only things on the naval mod's hulls that are models of their own.
/// A mount goes when the game has already put it out of action and the hull under it is destroyed.
/// </summary>
internal static class WeaponMounts
{
    /// <summary>Launch cells sunk into the deck are dozens of hatches and stay in the hull.</summary>
    private const int MostPieces = 12;

    /// <summary>A mount on the centreline stands on the compartments of both sides.</summary>
    private const float SameDistance = 2f;

    /// <summary>Mounts wider than this go up in a fireball and leave a bigger fire.</summary>
    private const float LargeMount = 3.5f;

    internal static void Watch(Ship ship, List<Compartment> compartments, ShipFires fires)
    {
        var mounts = new List<Mount>();
        foreach (Transform root in ship.GetComponentsInChildren<Turret>(true).Select(RootOf).Where(root => root != null).Distinct())
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            if (renderers.Length > 0 && renderers.Length <= MostPieces)
                mounts.Add(new Mount(ship, root, renderers, Under(root, compartments), fires));
        }
        foreach (IGrouping<UnitPart, Mount> onPart in mounts.GroupBy(mount => mount.Section))
        {
            Action check = CheckAll(onPart.ToArray());
            onPart.Key.onApplyDamage += _ => check();
        }
        foreach (Mount mount in mounts.Where(mount => mount.Armour != null))
        {
            Action check = CheckAll(mount);
            mount.Armour.onApplyDamage += _ => check();
        }
        Action checkShip = CheckAll(mounts.ToArray());
        ship.onDisableUnit += _ => checkShip();
    }

    private static Action CheckAll(params Mount[] mounts) => BattleDamage.Safely(() =>
    {
        foreach (Mount mount in mounts) mount.Check();
    });

    /// <summary>The object that holds a whole mount: the turret's ancestor directly below a part of the hull.</summary>
    private static Transform RootOf(Turret turret)
    {
        Transform root = turret.transform.parent;
        if (root == null || root.GetComponent<UnitPart>() != null) return null;
        while (root.parent != null && root.parent.GetComponent<UnitPart>() == null) root = root.parent;
        return root.parent == null ? null : root;
    }

    private static Compartment[] Under(Transform mount, List<Compartment> compartments)
    {
        float[] distances = compartments
            .Select(compartment => compartment.Distance(compartment.Part.transform.InverseTransformPoint(mount.position))).ToArray();
        float nearest = distances.Min();
        return compartments.Where((_, index) => distances[index] <= nearest + SameDistance).ToArray();
    }

    internal static bool IsLost(bool shipLost, float sectionHitPoints, float armourHitPoints, bool hullUnderneathDestroyed) =>
        armourHitPoints < 0f || (hullUnderneathDestroyed && (shipLost || sectionHitPoints < 0f));

    private sealed class Mount
    {
        /// <summary>The part of the hull it stands on. The mount stops working when this is at zero.</summary>
        internal readonly UnitPart Section;

        /// <summary>The mount's own hit points. Only Teton's and Huaqing's have any.</summary>
        internal readonly UnitPart Armour;

        private readonly Ship ship;
        private readonly Transform root;
        private readonly MeshRenderer[] renderers;
        private readonly Compartment[] under;
        private readonly ShipFires fires;
        private bool gone;

        internal Mount(Ship ship, Transform root, MeshRenderer[] renderers, Compartment[] under, ShipFires fires)
        {
            this.ship = ship;
            this.root = root;
            this.renderers = renderers;
            this.under = under;
            this.fires = fires;
            Section = root.parent.GetComponent<UnitPart>();
            Armour = root.GetComponentInChildren<UnitPart>(true);
        }

        internal void Check()
        {
            if (gone || !Settings.WeaponsBlownOff || root == null || root.position.y <= Datum.LocalSeaY
                || !IsLost(ship.disabled, Section.hitPoints, Armour != null ? Armour.hitPoints : 0f, under.Any(c => c.Destroyed))) return;
            gone = true;
            BlowOff();
        }

        private void BlowOff()
        {
            MeshRenderer[] shown = renderers.Where(r => r != null && r.enabled).ToArray();
            if (shown.Length == 0) return;
            Bounds bounds = shown[0].bounds;
            foreach (MeshRenderer renderer in shown) bounds.Encapsulate(renderer.bounds);
            bool large = Mathf.Max(bounds.size.x, bounds.size.z) > LargeMount;

            fires.Burst(large ? Effect.Fireball : Effect.Debris, bounds.center, Section);
            fires.TryStart(large ? Effect.Fire : Effect.SmallFire, root.position, Section);
            FlyingPiece.Launch(ship, Section, root, shown, bounds);
            foreach (MeshRenderer renderer in shown) renderer.enabled = false;
        }
    }
}
