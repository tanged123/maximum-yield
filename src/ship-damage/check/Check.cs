// Runs the plugin on the naval mod's real compartment and paint code outside the game. run.sh stubs Unity's native
// calls first. Only the last step, taking hit points off the hull section, is replaced, because the game's version
// needs a running ship.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using HarmonyLib;
using ShipDamage;
using UnityEngine;

internal static class Check
{
    private static readonly Harmony Harmony = new Harmony("check");
    private static Type cellType, frameType, zoneType;
    private static float passedOn;
    private static int failures;

    private static int Main(string[] arguments)
    {
        string[] folders = arguments.Skip(1).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run(Assembly.LoadFrom(arguments[0]));
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < 0.01f;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(Assembly naval)
    {
        cellType = naval.GetType("Teton.Runtime.FleetHullCell", true);
        frameType = naval.GetType("Teton.Runtime.HullFrame", true);
        zoneType = naval.GetType("Teton.Runtime.HullLayout+Zone", true);
        Harmony.Patch(AccessTools.Method("Teton.Runtime.WreckFlooding:LocalDamage"),
            prefix: new HarmonyMethod(typeof(Check), nameof(CountDamage)));

        float light = Hit(Compartment("Akizuki_DD"), 40), heavy = Hit(Compartment("Akizuki_DD"), 1000);
        UnitPart cell = Compartment("Akizuki_DD");
        Hit(cell, 1000);
        float again = Hit(cell, 1000);
        That(Near(heavy, 49.5f) && Near(again, 16.5f), "without the plugin, a hit of 1000 takes 49.5 off a section, then 16.5 (the problem)");
        That(Near(Section(Compartment("YamatoAegis_BB")).blastTolerance, 40f), "without the plugin, Yamato keeps its author's armour");

        AccessTools.Property(typeof(BepInEx.Paths), "BepInExConfigPath").SetValue(null, Path.GetFullPath("BepInEx.cfg"));
        var config = new ConfigFile(Path.GetFullPath("check.cfg"), false) { SaveOnConfigSet = false };
        Settings.Bind(config);
        Plugin.Log = new BepInEx.Logging.ManualLogSource("Ship Damage");
        Plugin.Log.LogEvent += (_, line) => Console.WriteLine("      " + line);
        Plugin.Install(Harmony, naval);
        That(Installed("ApplyDamage", cellType) && Installed("Configure", cellType)
            && Installed("ApplySurface", naval.GetType("Teton.Runtime.DamageSurface", true)), "the three damage changes install");
        That(Installed("Bind", naval.GetType("Teton.Runtime.HullIntegrity", true)), "fires and lost weapons install");
        BattleDamageRules();

        That(Near(Hit(Compartment("Akizuki_DD"), 40), light), "a light hit does what it did before");
        That(Near(Hit(Compartment("Akizuki_DD"), 1000), heavy + 450f), "half of what the compartment can't absorb reaches the section");
        cell = Compartment("Akizuki_DD");
        Hit(cell, 1000);
        That(Near(Hit(cell, 1000), again + 470f), "a hit on a destroyed compartment counts too, above the threshold");
        That(Near(Hit(Compartment("AdmiralGorshkov_FFG"), 1000), 49.5f + (1000f * 1.1363636f - 100f) * 0.5f), "the mod's own damage scale for a ship is kept");
        That(Near(Hit(Compartment("Akizuki_DD"), 0), 0), "no damage stays no damage");

        cell = Compartment("YamatoAegis_BB");
        That(Near(Armour(cell).blastTolerance, 16f) && Near(Armour(cell).blastArmor, 300f), "Yamato's compartments get thinner blast protection only");
        That(Near(Section(cell).blastTolerance, 40f), "the hull section's own armour is untouched");
        That(ReferenceEquals(Armour(Compartment("Akizuki_DD")), shared), "other ships keep the author's armour");
        That(VisibleDamage.HiddenShare() == 0f, "no damage is hidden");

        var enabled = (ConfigEntry<bool>)config[new ConfigDefinition("Ship Damage", "Enabled")];
        enabled.Value = false;
        That(Near(Hit(Compartment("Akizuki_DD"), 1000), heavy) && ReferenceEquals(Armour(Compartment("YamatoAegis_BB")), shared)
            && VisibleDamage.HiddenShare() == 0.87f, "switched off, everything is as the author made it");
    }

    private static void BattleDamageRules()
    {
        UnitPart waterline = Compartment("Akizuki_DD", band: 0), deck = Compartment("Akizuki_DD", band: 1), mast = Compartment("Akizuki_DD", band: 2);
        var found = BattleDamage.AboveWater(new[] { waterline, deck, mast });
        That(found.Count == 2 && found[0].Part == deck && found[1].Part == mast && found[0].HalfSize == HalfSize,
            "only compartments above the waterline burn, with the mod's own size");
        That(!found[0].Destroyed, "a new compartment is not destroyed");
        Hit(deck, 1000);
        That(found[0].Destroyed, "a heavy hit destroys it");

        That(Near(found[1].Distance(new Vector3(4f, 1f, -9f)), 0f) && Near(found[1].Distance(new Vector3(8f, 2f, 14f)), 5f),
            "distance to a compartment is measured to its box");
        Vector3 port = DeckEdge(-5f), starboard = DeckEdge(5f), middle = DeckEdge(0f);
        That(port.x < 0f && starboard.x > 0f && middle.x == 0f && port.y == HalfSize.y, "fires burn at deck height on the side that was hit");

        That(ShipFires.HasRoom(new Vector3[0], Vector3.zero) && !ShipFires.HasRoom(new[] { new Vector3(3f, 0f, 0f) }, Vector3.zero)
            && ShipFires.HasRoom(new[] { new Vector3(30f, 0f, 0f) }, Vector3.zero), "fires keep their distance");
        var full = Enumerable.Range(1, ShipFires.Most).Select(i => new Vector3(i * 30f, 0f, 0f)).ToArray();
        That(!ShipFires.HasRoom(full, Vector3.zero) && ShipFires.HasRoom(full.Skip(1), Vector3.zero), "a ship has a limited number of fires");

        That(!WeaponMounts.IsLost(false, 20f, 0f, true), "a weapon that still works stays on");
        That(!WeaponMounts.IsLost(false, -5f, 0f, false) && !WeaponMounts.IsLost(true, 50f, 0f, false), "so does one on whole deck");
        That(WeaponMounts.IsLost(false, -5f, 0f, true) && WeaponMounts.IsLost(true, 50f, 0f, true) && WeaponMounts.IsLost(false, 100f, -1f, false),
            "a dead weapon on destroyed deck goes, and so does one whose own armour is gone");

        bool clear = true;
        foreach (float size in new[] { 1f, 4f, 10f, 25f })
        {
            float up = FlyingPiece.UpwardSpeed(size), outward = FlyingPiece.OutwardSpeed(20f, up, 10f), height = 10f, distance = 0f;
            for (float speed = up; height > 0f; speed -= 9.81f * 0.01f, height += speed * 0.01f) distance += outward * 0.01f;
            clear &= Math.Abs(distance - 20f) < 0.5f;
        }
        That(clear, "a blown-off weapon of any size lands beside the ship, not on it");

        int runs = 0;
        Action faulty = BattleDamage.Safely(() => { runs++; throw new InvalidOperationException("expected in this check"); });
        faulty();
        faulty();
        That(runs == 1, "an error while showing damage is logged once and never reaches the game");
    }

    private static readonly Vector3 HalfSize = new Vector3(5f, 2f, 10f);

    private static Vector3 DeckEdge(float centreX) => ShipDamage.Compartment.DeckEdge(HalfSize, centreX, 0f);

    private static ArmorProperties shared;

    /// <summary>A middle compartment, set up by the mod's own code, on a new ship.</summary>
    private static UnitPart Compartment(string ship, int band = 1)
    {
        var unit = New<Ship>();
        unit.definition = New<ShipDefinition>();
        unit.definition.jsonKey = ship;
        var section = New<ShipPart>();
        section.parentUnit = unit;
        shared = new ArmorProperties { pierceArmor = 300f, blastArmor = 300f, blastTolerance = 40f };
        AccessTools.Field(typeof(UnitPart), "armorProperties").SetValue(section, shared);

        object frame = Activator.CreateInstance(frameType, BindingFlags.Instance | BindingFlags.NonPublic, null,
            new[] { FormatterServices.GetUninitializedObject(AccessTools.Field(frameType, "Ship").FieldType), section }, null);
        object zone = FormatterServices.GetUninitializedObject(zoneType);
        AccessTools.Field(zoneType, "Band").SetValue(zone, band);
        AccessTools.Field(zoneType, "Extent").SetValue(zone, HalfSize);
        var cell = (UnitPart)Activator.CreateInstance(cellType, true);
        cell.hitPoints = 100f;
        AccessTools.DeclaredMethod(cellType, "Configure").Invoke(cell, new[] { frame, zone });
        return cell;
    }

    private static ArmorProperties Armour(UnitPart part) => (ArmorProperties)AccessTools.Field(typeof(UnitPart), "armorProperties").GetValue(part);

    private static ArmorProperties Section(UnitPart cell) =>
        Armour((UnitPart)AccessTools.Field(frameType, "Part").GetValue(AccessTools.Field(cellType, "Frame").GetValue(cell)));

    private static float Hit(UnitPart cell, float blast)
    {
        passedOn = 0f;
        cell.ApplyDamage(0f, blast, 0f, 0f);
        return passedOn;
    }

    private static bool Installed(string method, Type type) =>
        Harmony.GetPatchInfo(AccessTools.DeclaredMethod(type, method))?.Owners.Contains("check") == true;

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static bool CountDamage(float amount)
    {
        passedOn += amount;
        return false;
    }
}
