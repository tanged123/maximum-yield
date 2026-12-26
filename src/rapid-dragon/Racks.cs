using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RapidDragon
{
    /// <summary>The racks as the game knows them: one for each load and plane.</summary>
    internal static class Racks
    {
        private sealed class Rack
        {
            internal WeaponInfo Missile;
            internal Load Load;
            internal int Boxes, Missiles;
        }

        /// <summary>What an empty box with its platform and parachute weighs. The real pallets' weight isn't published.</summary>
        private const float BoxMass = 900f;

        private static readonly Dictionary<WeaponMount, Rack> Ours = new Dictionary<WeaponMount, Rack>();
        private static readonly Dictionary<string, WeaponMount> ByKey = new Dictionary<string, WeaponMount>();
        private static Transform storage;
        private static bool told;

        /// <summary>Puts the racks on every plane that can drop Eroge's pallets. Does nothing for what is already there.</summary>
        internal static void Register(Encyclopedia enc)
        {
            if (enc == null || enc.aircraft == null || Encyclopedia.WeaponLookup == null || enc.IndexLookup == null) return;
            foreach (Load load in Load.All)
            {
                if (!Encyclopedia.WeaponLookup.TryGetValue(load.Rack, out WeaponMount source) || source.prefab == null || !Fits(source.info, load)) continue;
                Missiles.Turn(source.info.weaponPrefab);
                foreach (Bay bay in Bay.All) Register(enc, load, bay, source);
            }
            if (told || Ours.Count == 0) return;
            told = true;
            Plugin.Log?.LogInfo("Rapid Dragon: " + string.Join("; ", Ours.Select(rack => $"{rack.Key.jsonKey} = {rack.Key.mountName}, {rack.Key.info.costPerRound * rack.Key.ammo:0.0}M, {rack.Key.mass / 1000f:0.0} t")));
        }

        private static bool Fits(WeaponInfo info, Load load) =>
            info != null && info.weaponPrefab != null && info.weaponPrefab.TryGetComponent(out Missile missile) && missile.definition != null && missile.definition.jsonKey == load.Missile;

        private static void Register(Encyclopedia enc, Load load, Bay bay, WeaponMount source)
        {
            HardpointSet hold = HoldOf(enc, bay, out Aircraft plane);
            WeaponMount pattern = hold?.weaponOptions.FirstOrDefault(option => option != null && option.jsonKey == bay.Pattern);
            if (pattern == null) return;

            string key = bay.RackKey(load);
            if (!ByKey.TryGetValue(key, out WeaponMount rack) || rack == null)
            {
                Vector3 origin = plane.transform.InverseTransformPoint(hold.hardpoints[0].transform.position);
                rack = Create(key, load, bay, pattern, source, origin);
                ByKey[key] = rack;
            }
            SetNumbers(rack);
            if (hold.massLimit > 0f && rack.mass > hold.massLimit) return;
            if (!enc.weaponMounts.Contains(rack)) enc.weaponMounts.Add(rack);
            Encyclopedia.WeaponLookup[key] = rack;
            Index(enc, rack);
            if (!hold.weaponOptions.Contains(rack)) hold.weaponOptions.Add(rack);
        }

        private static HardpointSet HoldOf(Encyclopedia enc, Bay bay, out Aircraft plane)
        {
            AircraftDefinition definition = enc.aircraft.FirstOrDefault(entry => entry != null && entry.jsonKey == bay.Key);
            plane = definition != null && definition.unitPrefab != null ? definition.unitPrefab.GetComponent<Aircraft>() : null;
            HardpointSet hold = plane != null && plane.weaponManager != null ? plane.weaponManager.hardpointSets?.FirstOrDefault() : null;
            return hold?.weaponOptions != null && hold.hardpoints != null && hold.hardpoints.Count == 1 ? hold : null;
        }

        private static WeaponMount Create(string key, Load load, Bay bay, WeaponMount pattern, WeaponMount source, Vector3 origin)
        {
            var crate = new Crate(Bay.Columns, bay.Rows);
            WeaponMount rack = Object.Instantiate(pattern);
            rack.name = rack.jsonKey = key;
            WeaponInfo info = rack.info = Object.Instantiate(source.info);
            info.name = key;
            // The falling box takes this name on the map.
            info.weaponName = load.Title;
            info.shortName = "RD " + load.Id;
            info.description = rack.description = Describe(load, crate.Missiles);
            info.fireInterval = 2.5f;
            // The box needs no aim, and the missiles gain their speed in the fall.
            info.targetRequirements.minAlignment = 180f;
            info.targetRequirements.minOwnerSpeed = 0f;
            Ours[rack] = new Rack { Missile = source.info, Load = load, Boxes = bay.Boxes, Missiles = crate.Missiles };

            rack.prefab = Child(Storage(), key).gameObject;
            rack.prefab.transform.localScale = Vector3.one * bay.Scale;
            MountedMissile like = DropSystem.RoundOf(pattern), first = null;
            for (int i = 0; i < bay.Boxes; i++)
            {
                MountedMissile box = first == null ? Build(rack, crate, like, source) : Object.Instantiate(first, rack.prefab.transform, false);
                if (first == null) first = box;
                Vector3 place = bay.Place(i);
                box.name = "Dragon " + (i + 1);
                box.priority = i;
                box.transform.localPosition = place - origin;
                DropSystem.SetUp(box, like, bay.C75, place.z + bay.Exit);
            }
            return rack;
        }

        internal static string Describe(Load load, int missiles) =>
            $"The US Air Force's way to launch cruise missiles from a cargo plane. Each box leaves by the ramp, hangs under a parachute and drops {missiles} {load.Name}, one after another. " +
            "Select targets and fire once: the missiles are shared out among them. Drop from at least 1,500 m, because box and missiles fall a long way before they fly.";

        /// <summary>One pallet: a round of the drop system with the names below it that the drop looks for.</summary>
        private static MountedMissile Build(WeaponMount rack, Crate crate, MountedMissile like, WeaponMount source)
        {
            Transform pallet = Child(rack.prefab.transform, "Dragon");
            MountedMissile round = DropSystem.AddRound(pallet.gameObject);
            round.info = rack.info;
            round.ammo = 1;

            Transform cassette = Child(pallet, "Cassette");
            Show(Child(cassette, "Box"), crate.Box(), like);
            Transform bridle = Child(cassette, "Bridle");
            bridle.localPosition = new Vector3(0f, 0f, Crate.Tie);
            bridle.localScale = new Vector3(1f, 1f, .027f);
            Show(Child(bridle, "Straps"), crate.Straps(), like);
            Transform yoke = Child(bridle, "Yoke");
            Show(yoke, Crate.Yoke(), like);
            yoke.gameObject.SetActive(false);

            Transform cells = Child(cassette, "Cells"), stored = source.prefab.GetComponentInChildren<MountedMissile>(true).transform;
            for (int i = 0; i < crate.Missiles; i++)
                if (!Missiles.Copy(stored, Child(cells, "Cell " + (i + 1)), crate.Seat(i))) throw new System.InvalidOperationException("nothing to see on " + source.jsonKey);
            return round;
        }

        /// <summary>A pallet is one round, with the price and mass of all its missiles.</summary>
        internal static void SetNumbers(WeaponMount mount)
        {
            if (mount is null || !Ours.TryGetValue(mount, out Rack rack) || !rack.Missile.weaponPrefab.TryGetComponent(out Missile missile)) return;
            mount.ammo = rack.Boxes;
            mount.info.costPerRound = rack.Missiles * rack.Missile.costPerRound;
            mount.info.massPerRound = rack.Missiles * missile.definition.mass + BoxMass;
            mount.mass = rack.Boxes * mount.info.massPerRound;
            mount.mountName = $"Rapid Dragon \u00b7 {rack.Boxes} x {rack.Missiles} {rack.Load.Name}";
        }

        /// <summary>Makes the names of falling boxes known, so that the map can show them, on the other players' machines too.</summary>
        internal static void Name(Encyclopedia enc)
        {
            if (enc == null || enc.IndexLookup == null || Encyclopedia.Lookup == null || !Encyclopedia.Lookup.Keys.Any(key => key.StartsWith("EWP_LoongContact_"))) return;
            foreach (Load load in Load.All)
            {
                if (!Ours.Values.Any(rack => rack.Load == load)) continue;
                UnitDefinition label = DropSystem.Label(load.Title);
                label.jsonKey = load.LabelKey;
                Encyclopedia.Lookup[load.LabelKey] = label;
                Index(enc, label);
            }
        }

        private static void Index(Encyclopedia enc, INetworkDefinition entry)
        {
            int place = enc.IndexLookup.IndexOf(entry);
            if (place < 0)
            {
                place = enc.IndexLookup.Count;
                enc.IndexLookup.Add(entry);
            }
            entry.LookupIndex = place;
        }

        private static void Show(Transform part, Shape shape, MountedMissile like)
        {
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = Looks.MeshOf(shape);
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Looks.Painted(like);
        }

        private static Transform Storage()
        {
            if (storage != null) return storage;
            // Switched off, so that nothing in the templates runs.
            var templates = new GameObject("RapidDragon_Templates");
            templates.SetActive(false);
            Object.DontDestroyOnLoad(templates);
            return storage = templates.transform;
        }

        internal static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
