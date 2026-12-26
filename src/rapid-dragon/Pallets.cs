using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RapidDragon
{
    /// <summary>A pallet of missiles as a piece of cargo.</summary>
    internal sealed class Pallet
    {
        /// <summary>What the game's cargo hold loads. It has size, weight and price, and stands in the encyclopedia under its key.</summary>
        internal UnitDefinition Unit;

        /// <summary>The same pallet as a weapon, with the name and price that rules for weapons go by. No station offers it.</summary>
        internal WeaponMount Rack;

        /// <summary>What stands in the hold and later falls. A template that is switched off.</summary>
        internal Transform Cassette;

        internal GameObject Missile;
        internal Parachute Chute;
        internal string Label;
        internal int Missiles;
        internal Func<float> Price;
    }

    /// <summary>
    /// Every kind of pallet: our Rapid Dragon boxes, and Eroge Weapon Pack's Rapid Loong ones, taken from the pack's own racks in the
    /// running game. They are plain units to the game, so its cargo screen lists, packs and weighs them like containers.
    /// </summary>
    internal static class Pallets
    {
        /// <summary>All keys start with this. NOWT's cargo panel shows the price of what does.</summary>
        internal const string KeyStart = "MissilePallet_";

        /// <summary>What an empty box with its platform and parachute weighs. The real pallets' weight isn't published.</summary>
        private const float BoxMass = 900f;

        /// <summary>A Rapid Loong pallet that is made for the C-75: its size in metres, and where its straps are tied for a missile of usual length.</summary>
        private const float LoongWidth = 3.04f, LoongHeight = 2.38f, LoongLength = 4.43f, LoongTie = 2.112f;

        private static readonly Dictionary<string, Pallet> ByKey = new Dictionary<string, Pallet>();
        private static Transform storage;
        private static bool told;

        internal static bool TryGet(UnitDefinition unit, out Pallet pallet)
        {
            pallet = null;
            return !(unit is null) && unit.jsonKey != null && ByKey.TryGetValue(unit.jsonKey, out pallet) && ReferenceEquals(pallet.Unit, unit);
        }

        internal static bool TryGet(string key, out Pallet pallet) => ByKey.TryGetValue(key ?? "", out pallet);

        internal static IEnumerable<string> Keys => ByKey.Keys;

        /// <summary>Makes every pallet known, and takes Rapid Loong off the planes' weapon lists. Does nothing for what is already done.</summary>
        internal static void Register(Encyclopedia enc)
        {
            if (enc == null || enc.aircraft == null || Encyclopedia.WeaponLookup == null || Encyclopedia.Lookup == null) return;
            if (!Encyclopedia.WeaponLookup.TryGetValue(DropSystem.Pattern, out WeaponMount pattern) || pattern == null) return;
            MountedMissile like = DropSystem.RoundOf(pattern);
            if (like == null) return;

            foreach (Load load in Load.All)
            {
                if (!Encyclopedia.WeaponLookup.TryGetValue(load.Rack, out WeaponMount source) || source.prefab == null || !Fits(source.info, load)) continue;
                Missiles.Turn(source.info.weaponPrefab);
                if (!Known(load.PalletKey)) ByKey[load.PalletKey] = Dragon(load, source, pattern, like);
            }
            foreach (WeaponMount rack in Encyclopedia.WeaponLookup.Values.Where(IsLoong).ToArray())
            {
                string key = KeyStart + "RapidLoong_" + rack.jsonKey.Substring(DropSystem.RackStart.Length, rack.jsonKey.Length - DropSystem.RackStart.Length - DropSystem.RackEnd.Length);
                if (!Known(key) && DropSystem.RoundOf(rack) is MountedMissile round) ByKey[key] = Loong(key, rack, round);
            }
            foreach (Pallet pallet in ByKey.Values) Encyclopedia.Lookup[pallet.Unit.jsonKey] = pallet.Unit;
            SetPrices();
            foreach (AircraftDefinition plane in enc.aircraft) TakeOffRacks(plane);

            if (told || ByKey.Count == 0) return;
            told = true;
            Plugin.Log?.LogInfo($"{ByKey.Count} missile pallets for the cargo hold: " + string.Join("; ", ByKey.Values.Select(p => $"{p.Unit.unitName}, {p.Unit.value:0.0}M, {p.Unit.mass / 1000f:0.0} t, {p.Unit.width:0.0} x {p.Unit.length:0.0} x {p.Unit.height:0.0} m")));
        }

        private static bool Known(string key) => ByKey.TryGetValue(key, out Pallet pallet) && pallet.Unit != null;

        private static bool IsLoong(WeaponMount rack) => rack != null && rack.jsonKey != null && rack.info != null
            && rack.jsonKey.StartsWith(DropSystem.RackStart, StringComparison.Ordinal) && rack.jsonKey.EndsWith(DropSystem.RackEnd, StringComparison.Ordinal);

        private static bool Fits(WeaponInfo info, Load load) =>
            info != null && info.weaponPrefab != null && info.weaponPrefab.TryGetComponent(out Missile missile) && missile.definition != null && missile.definition.jsonKey == load.Missile;

        /// <summary>Other mods change prices after the pallets are made, so they are read again whenever the game has sorted its lists.</summary>
        internal static void SetPrices()
        {
            foreach (Pallet pallet in ByKey.Values) pallet.Unit.value = pallet.Rack.info.costPerRound = pallet.Price();
        }

        /// <summary>One way to load pallets is enough: the hold. The pack puts its racks back after every scene.</summary>
        private static void TakeOffRacks(AircraftDefinition plane)
        {
            if (plane == null || plane.jsonKey == null || !Carriers.Planes.Contains(plane.jsonKey) || plane.unitPrefab == null || !plane.unitPrefab.TryGetComponent(out Aircraft aircraft)) return;
            foreach (HardpointSet station in aircraft.weaponManager?.hardpointSets ?? new HardpointSet[0])
                if (station?.weaponOptions != null && station.weaponOptions.Any(rack => rack != null && rack.Cargo))
                    station.weaponOptions.RemoveAll(rack => rack != null && rack.jsonKey != null && rack.jsonKey.StartsWith(DropSystem.RackStart, StringComparison.Ordinal));
        }

        private static Pallet Dragon(Load load, WeaponMount source, WeaponMount pattern, MountedMissile like)
        {
            var crate = new Crate(3, 3);
            Transform template = Child(Storage(), load.PalletKey);
            Transform cassette = Build(template, crate, like, source);
            source.info.weaponPrefab.TryGetComponent(out Missile missile);
            WeaponMount rack = Object.Instantiate(pattern);
            rack.name = rack.jsonKey = load.PalletKey;
            rack.info = Object.Instantiate(source.info);
            rack.info.name = load.PalletKey;
            rack.info.weaponName = load.Title;
            rack.mountName = $"Rapid Dragon \u00b7 1 x {crate.Missiles} {load.Name}";
            return new Pallet
            {
                Rack = rack, Cassette = cassette, Missiles = crate.Missiles, Missile = source.info.weaponPrefab, Chute = DropSystem.ChuteOf(like), Label = load.Title,
                Price = () => crate.Missiles * source.info.costPerRound,
                Unit = Unit(load.PalletKey, template, load.Title, load.Id, crate.Missiles, new Vector3(crate.Width + .22f, crate.Height, Crate.Front - Crate.Rear + .06f),
                    crate.Missiles * missile.definition.mass + BoxMass,
                    $"The US Air Force's way to launch cruise missiles from a cargo plane: a box of {crate.Missiles} {load.Name}. ")
            };
        }

        private static Pallet Loong(string key, WeaponMount rack, MountedMissile round)
        {
            Transform template = Child(Storage(), key), cassette = Object.Instantiate(round.transform.Find("Cassette"), template, false);
            cassette.name = "Cassette";
            int missiles = cassette.Find("Cells").childCount;
            // Pallets for longer missiles are the same pallet, stretched.
            float stretch = -cassette.Find("Bridle").localPosition.z / LoongTie;
            string name = rack.info.weaponName;
            return new Pallet
            {
                Rack = rack, Cassette = cassette, Missiles = missiles, Missile = DropSystem.MissileOf(round), Chute = DropSystem.ChuteOf(round), Label = name,
                Price = () => rack.info.costPerRound,
                Unit = Unit(key, template, name, name.Replace("Rapid Loong ", ""), missiles, new Vector3(LoongWidth, LoongHeight, LoongLength * stretch), rack.info.massPerRound,
                    $"A pallet of {missiles} {name.Replace("Rapid Loong ", "")} missiles. ")
            };
        }

        private static UnitDefinition Unit(string key, Transform template, string name, string code, int missiles, Vector3 size, float mass, string what)
        {
            UnitDefinition unit = ScriptableObject.CreateInstance<UnitDefinition>();
            unit.name = unit.jsonKey = key;
            unit.unitName = unit.bogeyName = $"{name} x{missiles}";
            unit.code = code;
            unit.description = what + "It leaves by the ramp, hangs under a parachute and drops its missiles one after another, shared out among the selected targets. " +
                "Drop from at least 1,500 m, because pallet and missiles fall a long way before they fly.";
            unit.width = size.x;
            unit.height = size.y;
            unit.length = size.z;
            unit.mass = mass;
            unit.spawnOffset = new Vector3(0f, size.y * .5f, 0f);
            unit.ShowInEncyclopedia = false;
            unit.dontAutomaticallyAddToEncyclopedia = true;
            // The game copies what it finds there into the hold. It finds nothing on a template, and Drop hangs the pallet in instead.
            unit.unitPrefab = template.gameObject;
            return unit;
        }

        /// <summary>One box with the names below it that the drop looks for.</summary>
        private static Transform Build(Transform template, Crate crate, MountedMissile like, WeaponMount source)
        {
            Transform cassette = Child(template, "Cassette");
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
                if (!Missiles.Copy(stored, Child(cells, "Cell " + (i + 1)), crate.Seat(i))) throw new InvalidOperationException("nothing to see on " + source.jsonKey);
            return cassette;
        }

        /// <summary>Makes the names of falling boxes known, so that the map can show them, on the other players' machines too.</summary>
        internal static void Name(Encyclopedia enc)
        {
            if (enc == null || enc.IndexLookup == null || Encyclopedia.Lookup == null || !Encyclopedia.Lookup.Keys.Any(key => key.StartsWith("EWP_LoongContact_"))) return;
            foreach (Load load in Load.All)
            {
                if (!Known(load.PalletKey)) continue;
                UnitDefinition label = DropSystem.Label(load.Title);
                label.jsonKey = load.LabelKey;
                Encyclopedia.Lookup[load.LabelKey] = label;
                INetworkDefinition entry = label;
                int place = enc.IndexLookup.IndexOf(entry);
                if (place < 0)
                {
                    place = enc.IndexLookup.Count;
                    enc.IndexLookup.Add(entry);
                }
                entry.LookupIndex = place;
            }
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
