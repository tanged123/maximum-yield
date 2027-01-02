using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mirage;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LightCarrier;

/// <summary>Makes the ship out of the game's Cursor.</summary>
internal static class Build
{
    internal const string Key = "MY_VectorCVL", Cursor = "SmallCarrier1", Name = "Vector Class Light Carrier";

    private const int NetworkId = 1530531420;
    private const string Glass = "glass";

    /// <summary>What Primeva flies from it beside what the Cursor offers: each fits on the lift and needs no more deck than there is.</summary>
    private static readonly string[] guests = { "UtilityHelo1", "SolFaith_TankHelo1", "P_MiniDrone1" };

    private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> offers = AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");
    private static readonly AccessTools.FieldRef<Airbase, SavedAirbase> settings = AccessTools.FieldRefAccess<Airbase, SavedAirbase>("airbaseSettings");
    private static readonly AccessTools.FieldRef<Airbase, Transform[]> service = AccessTools.FieldRefAccess<Airbase, Transform[]>("servicePoints");
    private static readonly AccessTools.FieldRef<Airbase.Runway, float> width = AccessTools.FieldRefAccess<Airbase.Runway, float>("width");
    private static readonly AccessTools.FieldRef<TargetDetector, Transform> scanner = AccessTools.FieldRefAccess<TargetDetector, Transform>("scanner");

    internal static ShipDefinition Make(Encyclopedia book, CarrierFile file)
    {
        ShipDefinition original = book.ships.FirstOrDefault(ship => ship != null && ship.jsonKey == Cursor) ?? throw new InvalidOperationException("the game has no Cursor");
        if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == NetworkId)) throw new InvalidOperationException("another mod uses its network number");
        // The copy waits under an object that is switched off, so none of its scripts run.
        var shelf = new GameObject(Key + "_Template");
        shelf.SetActive(false);
        Object.DontDestroyOnLoad(shelf);
        try
        {
            ShipDefinition definition = Object.Instantiate(original);
            GameObject prefab = Object.Instantiate(original.unitPrefab, shelf.transform, false);
            prefab.name = definition.name = definition.jsonKey = Key;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prefab.SetActive(true);
            prefab.GetComponent<NetworkIdentity>().PrefabHash = NetworkId;
            prefab.GetComponent<Ship>().definition = definition;
            definition.unitPrefab = prefab;
            Describe(definition);
            Dress(prefab.transform, file, Paints(book));
            LayDeck(prefab);
            return definition;
        }
        catch
        {
            Object.Destroy(shelf);
            throw;
        }
    }

    /// <summary>The game fills its list anew at times, and then needs the ship again.</summary>
    internal static void Enter(Encyclopedia book, ShipDefinition definition)
    {
        definition.CacheMass();
        ((INetworkDefinition)definition).LookupIndex = book.IndexLookup.Count;
        book.IndexLookup.Add(definition);
        book.ships.Add(definition);
        Encyclopedia.Lookup.Add(Key, definition);
    }

    internal static void Describe(ShipDefinition definition)
    {
        definition.unitName = Name;
        definition.description = "Primeva's smallest carrier shares its twin hull with the Cursor class. A ski-jump over the starboard bow sends light jets and drones off a deck of "
            + "90 meters, and a lift and three spots serve helicopters. It defends itself with short-range missiles, two guns and a laser, and has no answer to a strike from further away, so it needs escorts.";
        definition.height = 32f;
    }

    /// <summary>The paints that the file names, out of the game's ships, and dark glass of our own.</summary>
    private static Dictionary<string, Material> Paints(Encyclopedia book)
    {
        var paints = new Dictionary<string, Material>();
        // The Cursor comes first: two of its paints share their names with others.
        foreach (Material paint in book.ships.Where(ship => ship != null && ship.unitPrefab != null).OrderBy(ship => ship.jsonKey == Cursor ? 0 : 1).SelectMany(ship => ship.unitPrefab.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(look => look.sharedMaterials))
            if (paint != null && !paints.ContainsKey(paint.name)) paints.Add(paint.name, paint);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game has no Lit shader");
        var glass = new Material(shader) { name = "Light Carrier glass", hideFlags = HideFlags.DontUnloadUnusedAsset };
        glass.SetColor("_BaseColor", new Color(.07f, .1f, .12f));
        glass.SetFloat("_Smoothness", .85f);
        paints[Glass] = glass;
        return paints;
    }

    internal static void Dress(Transform ship, CarrierFile file, Dictionary<string, Material> paints)
    {
        foreach (CarrierFile.Shape shape in file.Shapes)
        {
            Transform part = Part(ship, shape.Part);
            part.GetComponent<MeshFilter>().sharedMesh = shape.Upload();
            part.GetComponent<MeshRenderer>().sharedMaterials = shape.Faces.Select(faces =>
                paints.TryGetValue(faces.Paint, out Material paint) ? paint : throw new InvalidOperationException($"the game's ships have no paint {faces.Paint}")).ToArray();
        }
        foreach (IGrouping<string, CarrierFile.Block> blocks in file.Blocks.GroupBy(block => block.Part))
        {
            Transform part = Part(ship, blocks.Key);
            MeshCollider first = part.GetComponent<MeshCollider>();
            // The island's own block goes where the Cursor's was. On the hull the ski-jump's come on top; the game measures a part by its first one.
            bool replace = part.name.EndsWith("_bridge", StringComparison.Ordinal) || part.name.EndsWith("_radar", StringComparison.Ordinal);
            foreach (CarrierFile.Block block in blocks)
            {
                MeshCollider solid = replace ? first : part.gameObject.AddComponent<MeshCollider>();
                solid.sharedMaterial = first.sharedMaterial;
                solid.convex = true;
                solid.sharedMesh = block.Upload();
            }
        }
    }

    internal static void LayDeck(GameObject ship)
    {
        Airbase deck = ship.GetComponent<Airbase>();
        SavedAirbase saved = settings(deck);
        saved.UniqueName = "CVL";
        saved.DisplayName = Name;

        Airbase.Runway takeoff = deck.runways.Single(runway => runway.Takeoff), landing = deck.runways.Single(runway => runway.Landing);
        takeoff.Start.localPosition = new Vector3(Layout.Lane, Layout.Deck, Layout.Start);
        takeoff.End.localPosition = new Vector3(Layout.Lane, Layout.Deck + Layout.Climb, Layout.RampEnd);
        takeoff.SkiJump = true;
        landing.Start.localPosition = new Vector3(Layout.Lane, Layout.Deck, Layout.LandingStart);
        landing.End.localPosition = new Vector3(Layout.Lane, Layout.Deck, Layout.LandingEnd);
        width(takeoff) = width(landing) = Layout.LaneWidth;
        foreach (Transform point in service(deck)) point.position = new Vector3(Layout.ServiceX, Layout.Deck, Layout.ServiceZ);

        foreach (TargetDetector eyes in ship.GetComponentsInChildren<TargetDetector>(true))
        {
            Transform from = scanner(eyes);
            if (from == null) continue;
            from.position = new Vector3(from.position.x, eyes is Radar ? Layout.RadarHeight : Layout.BridgeEyes, from.position.z);
        }
    }

    private static Transform Part(Transform ship, string name) =>
        name == Cursor ? ship : ship.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == name) ?? throw new InvalidOperationException($"the Cursor has no {name}");

    /// <summary>Offers Primeva's light aircraft too. The list belongs to each ship, so the template keeps the Cursor's.</summary>
    internal static void BeforeAddHangar(Hangar hangar)
    {
        Ship ship = hangar == null ? null : hangar.GetComponentInParent<Ship>();
        if (ship == null || ship.definition == null || ship.definition.jsonKey != Key) return;
        AircraftDefinition[] offered = offers(hangar) ?? Array.Empty<AircraftDefinition>();
        offers(hangar) = offered.Concat(guests.Select(key => Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition unit) ? unit as AircraftDefinition : null).Where(one => one != null && !offered.Contains(one))).ToArray();
    }
}
