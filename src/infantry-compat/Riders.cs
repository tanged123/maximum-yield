using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace InfantryCompat;

/// <summary>
/// The soldiers of a squad that waits in a cargo bay. The game would show the squad as it stands in the field, far wider than
/// the bay, so NO Infantry shows nobody at all there. Here they stand in two files in the room that the squad takes up, facing
/// the ramp, in the mod's own bodies. They are only there while somebody near could see them, and hold still, to cost little.
/// </summary>
internal static class Riders
{
    private const float FromAisle = 0.45f, SeenWithin = 200f, LookSeconds = 0.25f;
    private const int NewEachFrame = 2;

    private static readonly AccessTools.FieldRef<Weapon, Hardpoint> HardpointOf = AccessTools.FieldRefAccess<Weapon, Hardpoint>("hardpoint");

    private static IList definitions, specs;
    private static FieldInfo members;
    private static MethodInfo body, look, special;

    internal static void Show(Harmony harmony, Assembly infantry)
    {
        Type catalog = Patching.Type(infantry, "Catalog"), uniform = Patching.Type(infantry, "FactionUniform");
        definitions = (IList)Value(catalog, "Definitions");
        specs = (IList)Value(catalog, "Specs");
        members = AccessTools.Field(Patching.Type(infantry, "TeamSpec"), "Members") ?? throw new MissingFieldException("TeamSpec", "Members");
        body = Patching.Method(Patching.Type(infantry, "SoldierAppearance"), "SquadVisual");
        if (body.GetParameters().Length != 5) throw new MissingMethodException("SquadVisual takes something else");
        look = Patching.Method(uniform, "For");
        special = Patching.Method(uniform, "Special");
        harmony.Patch(Patching.Method(typeof(CarriedUnit), nameof(CarriedUnit.Initialize)), postfix: Patching.Own(typeof(Riders), nameof(Board)));
        harmony.Patch(Patching.Method(typeof(CarriedUnit), nameof(CarriedUnit.Deploy)), Patching.Own(typeof(Riders), nameof(Leave)));
    }

    private static object Value(Type type, string name) =>
        AccessTools.Field(type, name)?.GetValue(null) ?? throw new MissingFieldException(type.FullName, name);

    private static void Board(CarriedUnit __instance, UnitDefinition definition, UnitPart part, UnitCargo unitCargo)
    {
        int kind = Roster.IsSquad(definition) ? definitions.IndexOf(definition) : -1;
        if (kind >= 0) __instance.gameObject.AddComponent<Squad>().Set(specs[kind], definition, part, unitCargo);
    }

    /// <summary>The squad itself appears behind the ramp a moment later.</summary>
    private static void Leave(CarriedUnit __instance)
    {
        Squad squad = __instance.GetComponent<Squad>();
        if (squad != null) squad.Go();
    }

    /// <summary>Where a soldier stands, seen from the middle of the squad's room in the bay.</summary>
    internal static Vector3 Place(int soldier, int count, float length)
    {
        float row = length / ((count + 1) / 2);
        return new Vector3(soldier % 2 == 0 ? -FromAisle : FromAisle, 0f, (soldier / 2 + 0.5f) * row - length * 0.5f);
    }

    private sealed class Squad : MonoBehaviour
    {
        private object spec;
        private Array roles;
        private UnitDefinition definition;
        private UnitPart part;
        private UnitCargo bay;
        private GameObject[] soldiers;
        private int made;
        private bool shown;
        private float next;

        internal void Set(object team, UnitDefinition unit, UnitPart floor, UnitCargo cargo)
        {
            spec = team;
            roles = (Array)members.GetValue(team);
            definition = unit;
            part = floor;
            bay = cargo;
            soldiers = new GameObject[roles.Length];
        }

        internal void Go()
        {
            Display(false);
            enabled = false;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + LookSeconds;
                bool seen = CanBeSeen();
                if (seen != shown) Display(seen);
            }
            for (int i = 0; shown && i < NewEachFrame && made < soldiers.Length; i++) soldiers[made] = Make(made++);
        }

        private bool CanBeSeen()
        {
            if (part == null || part.parentUnit == null || part.parentUnit.disabled) return false;
            CameraStateManager cameras = SceneSingleton<CameraStateManager>.i;
            if (cameras != null && (cameras.transform.position - transform.position).sqrMagnitude > SeenWithin * SeenWithin) return false;
            // A door switches itself off once it is shut, and one that is torn off is gone.
            BayDoor[] doors = HardpointOf(bay)?.bayDoors;
            return doors == null || doors.Length == 0 || doors.Any(door => door == null || door.enabled);
        }

        private void Display(bool visible)
        {
            shown = visible;
            foreach (GameObject soldier in soldiers)
                if (soldier != null) soldier.SetActive(visible);
        }

        private GameObject Make(int index)
        {
            var soldier = (GameObject)body.Invoke(null, new[]
            {
                spec, roles.GetValue(index), transform, look.Invoke(null, new object[] { part.parentUnit }), special.Invoke(null, new[] { spec }),
            });
            if (soldier == null) return null;
            Vector3 floor = Vector3.down * definition.spawnOffset.y;
            soldier.transform.localPosition = Place(index, roles.Length, definition.length) + floor;
            soldier.transform.localRotation = Quaternion.Euler(0f, 180f + UnityEngine.Random.Range(-15f, 15f), 0f);
            Animation animation = soldier.GetComponentInChildren<Animation>();
            if (animation != null && animation["Idle"] != null)
            {
                animation.Play("Idle");
                animation["Idle"].normalizedTime = UnityEngine.Random.value;
                animation.Sample();
                animation.Stop();
            }
            return soldier;
        }
    }
}
