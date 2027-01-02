// Runs the built plugin against the game's own code, without Unity. See ../README.md, "Check".
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx;
using HarmonyLib;
using ModpackBalance;
using UnityEngine;

static class Check
{
    static readonly Dictionary<GameObject, object[]> parts = new Dictionary<GameObject, object[]>();
    static readonly List<string> failures = new List<string>();
    static Encyclopedia book;

    static T New<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }

    static void Same(string what, object actual, object expected)
    {
        if (Equals(actual, expected)) return;
        failures.Add($"{what}: {actual}, expected {expected}");
    }

    public static bool Clone(UnityEngine.Object original, ref UnityEngine.Object __result)
    {
        __result = (UnityEngine.Object)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(original, null);
        return false;
    }

    static object Components(object owner, Type type)
    {
        object[] all = parts.TryGetValue((GameObject)owner, out object[] found) ? found : new object[0];
        if (!type.IsArray) return all.FirstOrDefault(type.IsInstanceOfType);
        object[] matching = all.Where(type.GetElementType().IsInstanceOfType).ToArray();
        Array typed = Array.CreateInstance(type.GetElementType(), matching.Length);
        matching.CopyTo(typed, 0);
        return typed;
    }

    static AircraftDefinition Aircraft(string key, float price, int rank, AircraftParameters shared = null)
    {
        var made = New<AircraftDefinition>();
        made.jsonKey = made.unitName = key;
        made.value = price;
        made.radarSize = 0.5f;
        made.aircraftParameters = shared ?? New<AircraftParameters>();
        if (shared == null) made.aircraftParameters.rankRequired = rank;
        book.aircraft.Add(made);
        return made;
    }

    static ShipPart Hull(float armour)
    {
        var part = New<ShipPart>();
        AccessTools.Field(typeof(UnitPart), "armorProperties").SetValue(part,
            new ArmorProperties { pierceArmor = armour, blastArmor = armour, fireArmor = 7f });
        return part;
    }

    static WeaponMount Rack(MissileDefinition missile, float copiedPrice)
    {
        var info = New<WeaponInfo>();
        info.weaponPrefab = New<GameObject>();
        info.costPerRound = copiedPrice;
        var body = New<Missile>();
        AccessTools.Field(typeof(Unit), "definition").SetValue(body, missile);
        parts[info.weaponPrefab] = new object[] { body };
        var mount = New<WeaponMount>();
        mount.jsonKey = "rack" + book.weaponMounts.Count;
        mount.info = info;
        book.weaponMounts.Add(mount);
        return mount;
    }

    /// <summary>Only a mount whose own text and whose weapon's text are both empty gets one of ours.</summary>
    static void CheckDescriptions()
    {
        Encyclopedia small = New<Encyclopedia>();
        small.weaponMounts = new List<WeaponMount>();
        Func<string, string, string, string, WeaponMount> make = (key, name, own, weapons) =>
        {
            var mount = New<WeaponMount>();
            mount.jsonKey = key; mount.mountName = name; mount.description = own;
            if (weapons != null) { mount.info = New<WeaponInfo>(); mount.info.description = weapons; }
            small.weaponMounts.Add(mount);
            return mount;
        };
        WeaponMount bare = make("hook1", "Tail Hook", null, null), told = make("hook2", "Tail Hook", "Author's", null);
        WeaponMount byWeapon = make("hook3", "Tail Hook", "", "Weapon's");
        make("unknown", "Mystery Pod", "", "");
        Same("Descriptions filled", Descriptions.Fill(small), 1);
        Same("Descriptions filled twice", Descriptions.Fill(small), 0);
        Same("An empty hook has a text", string.IsNullOrEmpty(bare.description), false);
        Same("The author's text stays", told.description, "Author's");
        Same("The weapon's text counts", byWeapon.description, "");
        Same("Without a description", Descriptions.Missing(small), "Mystery Pod (unknown)");

        // Of two missiles with the same name, only the Su-35S's gets the corrected text.
        WeaponMount flankers = make("Su35S_R27ER_APU27", "R-27ER (APU-27)", null, "Home-On-Jam"), packs = make("EWP_R27ER", "R-27ER", null, "The pack's");
        flankers.info.weaponName = packs.info.weaponName = "R-27ER";
        var missile = New<MissileDefinition>();
        missile.jsonKey = "Su35S_R27ER"; missile.unitName = "R-27ER"; missile.description = "Home-On-Jam";
        small.missiles = new List<MissileDefinition> { missile };
        Same("A wrong text corrected", Descriptions.Fill(small), 1);
        Same("In the encyclopedia and the hangar", missile.description == flankers.info.description && !missile.description.Contains("Home-On-Jam"), true);
        Same("The pack's text stays", packs.info.description, "The pack's");
        Same("Corrected twice", Descriptions.Fill(small), 0);
    }

    static float Rcs(string key) { return book.aircraft.First(unit => unit.jsonKey == key).radarSize; }
    static AircraftDefinition Get(string key) { return book.aircraft.First(unit => unit.jsonKey == key); }

    // Some mods write their own prices back each time the list is sorted. The plugin must still win.
    public static void PutBack(Encyclopedia __instance)
    {
        foreach (AircraftDefinition aircraft in __instance.aircraft)
            if (aircraft.jsonKey == "MiG31B") { aircraft.value = 72f; aircraft.aircraftParameters.rankRequired = 3; }
    }

    static void Start(string configFolder)
    {
        AccessTools.Property(typeof(Paths), nameof(Paths.ConfigPath)).SetValue(null, configFolder);
        var plugin = (Plugin)Activator.CreateInstance(typeof(Plugin), true);
        AccessTools.Method(typeof(Plugin), "Awake").Invoke(plugin, null);
        AccessTools.Method(typeof(Plugin), "Start").Invoke(plugin, null);
    }

    static int Main(string[] args)
    {
        MethodInfo setPath = AccessTools.Method(typeof(Paths), "SetExecutablePath");
        setPath.Invoke(null, setPath.GetParameters().Select((p, i) => i == 0 ? (object)Path.GetFullPath("game/NuclearOption.exe") : null).ToArray());
        BepInEx.Logging.Logger.Listeners.Add(new Echo());
        AccessTools.Field(typeof(GameObject), "Fake").SetValue(null, (Func<object, Type, object>)Components);

        var test = new Harmony("check");
        MethodInfo instantiate = typeof(UnityEngine.Object).GetMethods()
            .First(m => m.Name == "Instantiate" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1);
        test.Patch(typeof(UnityEngine.Object).GetMethods()
            .First(m => m.Name == "Instantiate" && !m.IsGenericMethod && m.GetParameters().Length == 1), new HarmonyMethod(typeof(Check), nameof(Clone)));
        test.Patch(instantiate.MakeGenericMethod(typeof(UnityEngine.Object)), new HarmonyMethod(typeof(Check), nameof(Clone)));
        test.Patch(AccessTools.Method(typeof(Encyclopedia), "SortByValue"), new HarmonyMethod(typeof(Check), nameof(PutBack)));

        // The two mods whose code is changed, if they were given.
        foreach (string dll in args.Skip(1))
            using (Stream packed = Assembly.LoadFrom(Path.GetFullPath(dll)).GetManifestResourceStream("J35Assembly.Runtime.dll")) // the J-35 brings its code inside
            {
                if (packed == null) continue;
                var code = new byte[packed.Length];
                for (int at = 0; at < code.Length;) at += packed.Read(code, at, code.Length - at);
                Assembly.Load(code);
            }

        string folder = Path.GetFullPath("config");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);

        book = New<Encyclopedia>();
        foreach (FieldInfo list in typeof(Encyclopedia).GetFields().Where(f => !f.IsStatic && f.FieldType.IsGenericType && f.FieldType.GetGenericTypeDefinition() == typeof(List<>)))
            list.SetValue(book, Activator.CreateInstance(list.FieldType));

        // One of every unit in the table, as its author ships it, plus vanilla ones that must stay the same.
        AircraftDefinition ifrit = Aircraft("Multirole1", 126f, 4);
        ifrit.radarSize = 0.0015f;
        foreach (string key in UnitTables.RadarCrossSection.Concat(UnitTables.AircraftPrice).Concat(UnitTables.AircraftRank).Select(c => c.Key).Distinct())
        {
            AircraftDefinition made = key == "Eroge_J36_Yulong" ? Aircraft(key, 126f, 4, ifrit.aircraftParameters) : Aircraft(key, 50f, 0);
            foreach (Change c in UnitTables.RadarCrossSection.Where(c => c.Key == key)) made.radarSize = c.Shipped;
            foreach (Change c in UnitTables.AircraftPrice.Where(c => c.Key == key)) made.value = c.Shipped;
            if (key != "Eroge_J36_Yulong") foreach (Change c in UnitTables.AircraftRank.Where(c => c.Key == key)) made.aircraftParameters.rankRequired = (int)c.Shipped;
        }
        foreach (Change c in BalanceTable.WeaponPrice)
        {
            var missile = New<MissileDefinition>();
            missile.jsonKey = c.Key;
            missile.value = c.Shipped;
            foreach (Change size in BalanceTable.WeaponRadarCrossSection.Where(x => x.Key == c.Key)) missile.radarSize = size.Shipped;
            book.missiles.Add(missile);
            Rack(missile, c.Shipped);
        }
        var scimitar = New<MissileDefinition>();
        scimitar.jsonKey = "AAM4";
        scimitar.value = 2.1f;
        book.missiles.Add(scimitar);
        WeaponMount scimitarRack = Rack(scimitar, 2.1f);
        for (int i = 0; i < int.Parse(args[0]); i++) Rack(scimitar, 2.1f); // as many racks as the full modpack has
        foreach (string key in UnitTables.ShipArmour.Select(s => s.Key).Concat(UnitTables.ShipPrice.Select(s => s.Key)).Append("Destroyer1").Distinct())
        {
            var ship = New<ShipDefinition>();
            ship.jsonKey = key;
            ship.value = 1000f;
            ship.armorTier = 5f;
            ship.damageTolerance = 30f;
            ship.unitPrefab = New<GameObject>();
            parts[ship.unitPrefab] = Enumerable.Range(0, 5).Select(_ => (object)Hull(300f)).ToArray();
            book.ships.Add(ship);
        }

        foreach (Change c in UnitTables.GroundPrice)
        {
            // Half as vehicles and half as buildings, because either is possible.
            bool building = book.vehicles.Count > book.buildings.Count;
            UnitDefinition gun = building ? (UnitDefinition)New<BuildingDefinition>() : New<VehicleDefinition>();
            gun.jsonKey = c.Key;
            gun.value = c.Shipped;
            gun.unitName = "Mod's " + c.Key; // a pallet goes by the name that the mod gave its vehicle
            if (building) book.buildings.Add((BuildingDefinition)gun); else book.vehicles.Add((VehicleDefinition)gun);
        }

        WeaponMount pallet = Option("Radar pallet", 0.44085f, missile: false, weapon: "Mod's jp_lcv25_radar [RK]");
        WeaponMount changedPallet = Option("Repriced pallet", 9f, missile: false, weapon: "Mod's jp_lcv25_radar [Parachute]");
        WeaponMount otherPallet = Option("Other pallet", 0.44104f, missile: false, weapon: "LCV25 AA 23 mm [RK]");
        book.weaponMounts.AddRange(new[] { pallet, changedPallet, otherPallet });

        // A round of the first rack is a pallet with six missiles. The second counts its six missiles one by one.
        MissileDefinition antiship = book.missiles.First(m => m.jsonKey == "YJ20_Missile");
        WeaponMount loong = Rack(antiship, 54f), sixfold = Rack(antiship, 9f);
        loong.mountName = "Rapid Loong · 2 x 6 YJ-20";
        loong.ammo = 2;
        sixfold.mountName = "YJ-20 ASBM x6";
        sixfold.ammo = 6;

        // Copies of one weapon: the author's range, a pallet of the YJ-17 with a stale one, two lasers and the B-52J's JSOW.
        var ranged = new Dictionary<Change, WeaponMount>();
        foreach (Change c in BalanceTable.WeaponRange)
        {
            var missile = New<MissileDefinition>();
            missile.jsonKey = c.Key;
            ranged[c] = Rack(missile, 1f);
            ranged[c].info.targetRequirements.maxRange = c.Shipped * 1000f;
        }
        WeaponMount mercatorLaser = Option("1.1MW Laser", rack: "laser_CargoJet1", missile: false), falconLaser = Option("Z.O.E. Tactical Laser System", rack: "ADF01_TLS", missile: false),
            otherLaser = Option("120kw Laser", rack: "laser_EW1", missile: false);
        mercatorLaser.info.targetRequirements.maxRange = 150000f;
        falconLaser.info.targetRequirements.maxRange = otherLaser.info.targetRequirements.maxRange = 15000f;
        MissileDefinition jsow = book.missiles.First(m => m.jsonKey == "B52_AGM154");
        jsow.unitName = "AGM-154 JSOW";
        WeaponMount ownJsow = Option("AGM-154 JSOW x6 (HSAB)", rack: "B52_AGM154_hsabx6", weapon: "AGM-154 JSOW"), sharedJsow = Option("AGM-154 JSOW x6", rack: "EWP_AGM154_x6", weapon: "AGM-154 JSOW");
        ownJsow.info.targetRequirements.maxRange = 10000f;
        sharedJsow.info.targetRequirements.maxRange = 105000f;
        book.weaponMounts.AddRange(new[] { mercatorLaser, falconLaser, otherLaser, ownJsow, sharedJsow });
        Same("Copies with other numbers are named", UnitStats.Copies(book).Any(line => line.StartsWith("AGM-154 JSOW (B52_AGM154_hsabx6") && line.Contains(" / EWP_AGM154_x6 ")), true);

        Start(folder);
        MethodInfo listLoaded = AccessTools.Method(typeof(Plugin), "ListLoaded");
        listLoaded.Invoke(null, new object[] { book });

        foreach (Change c in UnitTables.RadarCrossSection) Same(c.Name + " RCS", Rcs(c.Key), c.Value);
        foreach (Change c in UnitTables.AircraftPrice) Same(c.Name + " price", Get(c.Key).value, c.Value);
        foreach (Change c in UnitTables.AircraftRank) Same(c.Name + " rank", (float)Get(c.Key).aircraftParameters.rankRequired, c.Value);
        foreach (Change c in BalanceTable.WeaponPrice)
        {
            Same(c.Name + " price", book.missiles.First(m => m.jsonKey == c.Key).value, c.Value);
            Same(c.Name + " rack price", book.weaponMounts[Array.IndexOf(BalanceTable.WeaponPrice, c)].info.costPerRound, c.Value);
        }
        foreach (Change c in BalanceTable.WeaponRadarCrossSection) Same(c.Name + " RCS", book.missiles.First(m => m.jsonKey == c.Key).radarSize, c.Value);
        foreach (Change c in BalanceTable.WeaponPierce)
        {
            WeaponMount rack = book.weaponMounts[Array.FindIndex(BalanceTable.WeaponPrice, x => x.Key == c.Key)];
            Same(c.Name + " damage", AccessTools.Field(typeof(Missile), "pierceDamage").GetValue(parts[rack.info.weaponPrefab][0]), c.Value);
        }
        foreach (Change c in BalanceTable.WeaponBlast)
        {
            WeaponMount rack = book.weaponMounts[Array.FindIndex(BalanceTable.WeaponPrice, x => x.Key == c.Key)];
            Same(c.Name + " blast", AccessTools.Field(typeof(Missile), "blastYield").GetValue(parts[rack.info.weaponPrefab][0]), c.Value);
        }
        foreach (Change c in BalanceTable.WeaponRange) Same(c.Name + " range", ranged[c].info.targetRequirements.maxRange, c.Value * 1000f);
        Same("Superplane laser", falconLaser.info.targetRequirements.maxRange, 150000f);
        Same("Other laser", otherLaser.info.targetRequirements.maxRange, 15000f);
        Same("Two JSOWs", string.Join("|", ownJsow.mountName, ownJsow.info.weaponName, jsow.unitName, sharedJsow.mountName, sharedJsow.info.weaponName),
            "AGM-154A JSOW x6 (HSAB)|AGM-154A JSOW|AGM-154A JSOW|AGM-154 JSOW x6|AGM-154 JSOW");
        Same("JSOW copies told apart", UnitStats.Copies(book).Any(line => line.Contains("JSOW")), false);
        foreach (string[] twins in new[] { new[] { "B52_GBU31", "dani_hugebomb2k_jdam" }, new[] { "B52_GBU38", "dani_largebomb500_jdam" },
            new[] { "r_27er", "Su35S_R27ER" }, new[] { "mig29_R73", "mig29smt_R73" }, new[] { "mig29smt_Kh31P", "Su35S_Kh31PD" } })
            Same("One price: " + twins[0], BalanceTable.WeaponPrice.First(c => c.Key == twins[0]).Value, BalanceTable.WeaponPrice.First(c => c.Key == twins[1]).Value);
        foreach (Change c in UnitTables.GroundPrice)
            Same(c.Name + " price", book.vehicles.Cast<UnitDefinition>().Concat(book.buildings).First(u => u.jsonKey == c.Key).value, c.Value);
        foreach (Change c in UnitTables.ShipPrice) Same(c.Name + " price", book.ships.First(s => s.jsonKey == c.Key).value, c.Value);
        Same("Missile pallet", loong.info.costPerRound, 6f * BalanceTable.WeaponPrice.First(c => c.Key == "YJ20_Missile").Value);
        Same("Rack of six", sixfold.info.costPerRound, BalanceTable.WeaponPrice.First(c => c.Key == "YJ20_Missile").Value);
        Same("Vehicle as cargo", Math.Abs(pallet.info.costPerRound - 12.50085f) < 0.0001f, true);
        Same("Cargo that its author repriced", changedPallet.info.costPerRound, 9f);
        Same("Cargo of an unchanged vehicle", otherPallet.info.costPerRound, 0.44104f);
        Same("Vanilla Ifrit RCS", ifrit.radarSize, 0.0015f);
        Same("Vanilla Ifrit price", ifrit.value, 126f);
        Same("Vanilla Ifrit rank, shared with the J-36", ifrit.aircraftParameters.rankRequired, 4);
        Same("Vanilla Scimitar rack", scimitarRack.info.costPerRound, 2.1f);
        foreach (ShipChange s in UnitTables.ShipArmour)
        {
            ShipDefinition ship = book.ships.First(x => x.jsonKey == s.Key);
            ArmorProperties last = ((ShipPart)parts[ship.unitPrefab][4]).GetArmorProperties();
            Same(s.Name, $"{last.pierceArmor}/{last.blastArmor}/{ship.armorTier}/{ship.damageTolerance}", s.Armour);
            Same(s.Name + " fire armour", last.fireArmor, 7f);
        }
        ShipDefinition dynamo = book.ships.First(x => x.jsonKey == "Destroyer1");
        Same("Vanilla destroyer", ((ShipPart)parts[dynamo.unitPrefab][0]).GetArmorProperties().pierceArmor, 300f);
        Same("Sorted by price", book.aircraft.Zip(book.aircraft.Skip(1), (a, b) => a.value <= b.value).All(x => x), true);

        var balance = (Balance)AccessTools.Field(typeof(Plugin), "balance").GetValue(null);
        Same("Second run changes", balance.Apply(book), 0);
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++) balance.Apply(book);
        Console.WriteLine($"One pass over {book.aircraft.Count} aircraft, {book.weaponMounts.Count} racks: {watch.Elapsed.TotalMilliseconds / 200:0.000} ms, without Unity's own cost");

        // The list for the pack guide: the numbers as they are now, one line per unit and per weapon.
        scimitarRack.info.weaponName = "Rated missile";
        WeaponMount jdam = Rack(scimitar, 2.1f);
        jdam.info.weaponName = "GBU-38/B JDAM (500lb)";
        WeaponMount vikhr = Rack(scimitar, 2.1f);
        vikhr.jsonKey = "ka50iii_APU6";
        vikhr.RCS = 0.05f;
        vikhr.emptyRCS = 0.02f;
        balance.Apply(book);
        Same("Ka-50 rack on radar", vikhr.RCS + "/" + vikhr.emptyRCS, "0.015/0.003");
        Same("Bomb that its mod left unrated", jdam.info.effectiveness.antiSurface, 1f);
        Same("Rated bomb is left alone", balance.Apply(book), 0);
        scimitarRack.info.missile = true;
        scimitarRack.info.effectiveness = new RoleIdentity { antiAir = 1f, antiMissile = 0.5f };
        string[] units = UnitStats.Lines(book).ToArray();
        Same("Rating of a missile in the list", units.Count(line => line.StartsWith("weapon") && line.Contains("\troles=0/1/0.5/0")), 1);
        Same("Units listed", units.Count(line => !line.StartsWith("weapon")), book.aircraft.Count + book.ships.Count + book.vehicles.Count + book.buildings.Count);
        Same("Unreadable units", units.Count(line => line.StartsWith("unreadable")), 0);
        Same("YAL-1 in the list", units.First(line => line.StartsWith("aircraft\tYAL1\t")).Contains("\tprice=340\trank=6\trcs=20\t"), true);
        Same("Destroyer in the list", units.First(line => line.StartsWith("ship\tDestroyer1\t")).Contains("\tprice=1000\tarmour=300/300\t"), true);

        RankChecks();
        LoadoutChecks(test);
        DroneChecks();
        NemesisChecks();
        ReadyChecks();
        GapChecks();
        BastionChecks();
        NuclearDroneChecks();
        SubmarineChecks();
        UnusedChecks();
        NuclearNameChecks();

        FlankerChecks();
        SpeedChecks();
        ArmourChecks();
        GearChecks();
        OpalaMissileChecks();
        Type flares = Loaded("J16_Compat035", "Patches");
        if (flares != null) Same("J-16 flare lights patched", Harmony.GetPatchInfo(AccessTools.Method(flares, "OnIRFlareUpdate"))?.Prefixes.Count, 1);
        Type boramae = Loaded("KF21_Compat035", "Patches"), setup = Loaded("KF21_Compat035", "KF21Compat035Plugin");
        if (boramae != null) Same("KF-21 flare lights patched", Harmony.GetPatchInfo(AccessTools.Method(boramae, "OnIRFlareUpdate"))?.Prefixes.Count, 1);
        if (setup != null) Same("KF-21 signature patched", Harmony.GetPatchInfo(AccessTools.Method(setup, "EnsurePatched"))?.Postfixes.Count, 1);
        LanshaChecks();
        PylonChecks();
        Console.WriteLine(flares != null ? "J-16 mod: checked" : "J-16 mod: not found, skipped");
        Console.WriteLine(boramae != null ? "KF-21 mod: checked" : "KF-21 mod: not found, skipped");

        Type driver = Loaded("F35A.Vector", "Driver");
        if (driver != null) Same("F-35A code patched", Harmony.GetPatchInfo(AccessTools.Method(driver, "Signature"))?.Transpilers.Count, 1);
        if (driver != null) F35(driver);
        if (driver != null) Same("F-35A bays patched", Harmony.GetPatchInfo(AccessTools.Method(driver, "KeepInside"))?.Postfixes.Count, 1);
        Console.WriteLine(driver != null ? "F-35A mod: checked" : "F-35A mod: not found, skipped");

        // Settings: -1 and an empty text keep the author's number, a typo is ignored, and the warning can be restored.
        Harmony.UnpatchID(Plugin.Guid);
        string file = Path.Combine(folder, Plugin.Guid + ".cfg");
        string text = File.ReadAllText(file);
        text = text.Replace("YAL-1 = 20", "YAL-1 = -1").Replace("Cyclone patrol boat = 120/168/2/4", "Cyclone patrol boat =")
            .Replace("USS Missouri = 540/530/5/30", "USS Missouri = 540/530").Replace("Warn At Any Distance = false", "Warn At Any Distance = true")
            .Replace("Settings Version = 11", "Settings Version = 1").Replace("MiG-21K = 18", "MiG-21K = 24").Replace("E-9 Blackout = 180", "E-9 Blackout = 250").Replace("X-02S = 425", "X-02S = 350").Replace("X-02S = 7", "X-02S = 6").Replace("Add Rank 7 = true", "Add Rank 7 = false").Replace("PB-22 Trident = Bomber; Russia", "PB-22 Trident = Bomber; US, NATO")
            .Replace("F-35A = 140", "F-35A = 170").Replace("J-20 = 4", "J-20 = 3").Replace("C-31F = Ace; Any", "C-31F = Elite; Any").Replace("CFA-44 Nosferatu = Ace; Russia", "CFA-44 Nosferatu = Ace; Japan")
            .Replace("Grom-2, K-30M", "Grom-2").Replace("P-270 Moskit, K-30M", "P-270 Moskit, R-73")
            .Replace("AAM-44 Bifrost, R-37M", "AAM-44 Bifrost").Replace("Grom-1 = 0.68", "Grom-1 = 0.8");
        File.WriteAllText(file, text);
        Get("YAL1").radarSize = 0.0025f;
        foreach (string key in new[] { "Cyclone_PB", "Missouri_BB" })
        {
            ShipDefinition ship = book.ships.First(x => x.jsonKey == key);
            parts[ship.unitPrefab] = new object[] { Hull(300f) };
        }
        Start(folder);
        listLoaded.Invoke(null, new object[] { book });
        Same("YAL-1 set to -1", Rcs("YAL1"), 0.0025f);
        var settings = (Settings)AccessTools.Field(typeof(Plugin), "settings").GetValue(null);
        Same("Old E-9 price replaced", settings.AircraftPrice["E9_Blackout"], 180f);
        Same("Old X-02S price replaced", settings.AircraftPrice["X02S_StrikeWyvern"], 425f);
        Same("Old F-35A price replaced", settings.AircraftPrice["F35A_Vector2080"], 140f);
        Same("Changed J-20 rank kept", settings.AircraftRank["J20_NativeMinimum"], 3f);
        Same("C-31F without rank 7", settings.AircraftRank["C31F_Transport"], 6f);
        Same("Superplanes without rank 7", settings.AircraftRank["X02S_StrikeWyvern"], 6f);
        Same("X-02S rank in the settings file", File.ReadAllText(file).Contains("X-02S = 7"), true);
        Same("Old PB-22 default replaced", settings.LoadoutRules["PB22Trident"].Nations, Nation.Russia);
        Same("Old C-31F tier replaced", settings.LoadoutRules["C31F_Transport"].Tier, Tier.Ace);
        Same("Changed CFA-44 rule kept", settings.LoadoutRules["CFA44_Nosferatu"].Nations, Nation.Japan);
        Same("Old Su-57 list replaced", settings.Chosen["Su57_Felon"].Contains("K-30M"), true);
        Same("Earlier MiG-31B list with additions replaced", settings.Chosen["MiG31B"].Contains("R-37M"), true);
        Same("Old Grom-1 price replaced", settings.WeaponPrice["Su35S_Grom1"], 0.68f);
        Same("Changed Su-33 list kept", settings.Chosen["Su33_FlankerD"].Contains("K-30M"), false);
        foreach (string key in new[] { "Cyclone_PB", "Missouri_BB" })
            Same(key + " left alone", ((ShipPart)parts[book.ships.First(x => x.jsonKey == key).unitPrefab][0]).GetArmorProperties().pierceArmor, 300f);
        Type warning = Loaded("ErogeWeaponPack", "PackTerminalWarning");
        if (warning != null)
        {
            var pl17 = New<Missile>();
            AccessTools.Field(typeof(Unit), "definition").SetValue(pl17, book.missiles.First(m => m.jsonKey == "PL17_Missile"));
            MethodInfo hides = AccessTools.Method(warning, "SuppressRadarWarning");
            Same("PL-17E warns at 50 km", hides.Invoke(null, new object[] { pl17, 50000f }), false);
            Harmony.UnpatchID(Plugin.Guid);
            Same("PL-17E unpatched hides at 50 km", hides.Invoke(null, new object[] { pl17, 50000f }), true);
        }
        Console.WriteLine(warning != null ? "Eroge Weapon Pack: checked" : "Eroge Weapon Pack: not found, skipped");

        foreach (string failure in failures) Console.WriteLine("FAIL " + failure);
        Console.WriteLine(failures.Count == 0 ? "All checks passed" : failures.Count + " failed");
        Environment.Exit(failures.Count == 0 ? 0 : 1);
        return 0;
    }

    // ---- loadouts ----

    // The game's own list without what depends on an airbase: every option the station has.
    public static bool Everything(HardpointSet hardpointSet, bool allowEmpty, List<WeaponMount> outAvailable)
    {
        outAvailable.AddRange(hardpointSet.weaponOptions.Where(mount => mount != null || allowEmpty));
        return false;
    }

    static void RankChecks()
    {
        FieldInfo field = AccessTools.Field(typeof(NuclearOption.Networking.Player), "rankThresholds");
        MethodInfo rankOf = AccessTools.Method(typeof(NuclearOption.Networking.Player), "CalculateRank");
        MethodInfo before = AccessTools.Method(typeof(Plugin).Assembly.GetType("ModpackBalance.Ranks"), "BeforeAwake");
        Same("Rank 7 is installed", Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(NuclearOption.Networking.Player), "Awake"))?.Prefixes.Count, 1);
        var player = New<NuclearOption.Networking.Player>();
        field.SetValue(player, new[] { 0f, 5f, 15f, 30f, 60f, 120f, 240f }); // as on the game's player prefab
        before.Invoke(null, new object[] { player });
        before.Invoke(null, new object[] { player });
        Same("Rank scores", string.Join(" ", (float[])field.GetValue(player)), "0 5 15 30 60 120 240 360");
        float[] reached = { 239f, 240f, 359f, 360f, 9999f };
        Same("Ranks reached", string.Join(" ", reached.Select(score => rankOf.Invoke(player, new object[] { score }))), "5 6 6 7 7");
        field.SetValue(player, new[] { 0f, 1f, 2f });
        before.Invoke(null, new object[] { player });
        Same("Another list of ranks", ((float[])field.GetValue(player)).Length, 3);

        Same("Hangar, B-1B", string.Join("/", HangarInfo.Of("B1B_Lancer")), "Bomber/Elite/US");
        Same("Hangar, Rafale", string.Join("/", HangarInfo.Of("RafaleM_AC8")), "Workhorse/Workhorse/Europe");
        Same("Hangar, C-75", string.Join("/", HangarInfo.Of("CargoJet1")), "Elite/Elite/Boscali");
        Same("Hangar, unknown", HangarInfo.Of("NewMod"), null);
        Same("Facts, A-10E", string.Join("/", HangarInfo.FactsOf("A10E_Thunderbolt").Where((text, i) => i < 2 || i == 6)), "A-10E Thunderbolt II/dani/1");
        Same("Facts, vanilla", HangarInfo.FactsOf("CargoJet1")[0], "Vanilla");
        Same("Facts, unknown", HangarInfo.FactsOf("NewMod"), null);
        Same("Facts, ship", string.Join("/", HangarInfo.UnitFactsOf("Missouri_BB").Take(3)), "Eroge Naval Collection/MarineRaider01/Battleship");
        Same("Facts, launcher", HangarInfo.UnitFactsOf("cwsp_Neva")[3], "Needs an SNR-125 within 1 km.");
        Same("Facts, weapon", HangarInfo.WeaponFactsOf("AAM-29 Scythe")[0], "Vanilla");
        Same("Facts, no name", HangarInfo.WeaponFactsOf(null), null);
        Same("Family, its lead", string.Join("/", HangarInfo.FamilyOf("cwsp_PAC2")), "Patriot/PAC-2 Patriot Launcher/0");
        Same("Family, named by the unit", string.Join("/", HangarInfo.FamilyOf("6x6_1_AA")), "AFV6//1");
        Same("Family, none", HangarInfo.FamilyOf("Missouri_BB"), null);
        Same("Family, no name", HangarInfo.FamilyOf(null), null);
        foreach (KeyValuePair<string, string[]> facts in GuideFacts.Aircraft) Same(facts.Key + " facts", facts.Value.Length, 8);
        CheckHomeNations();
    }

    /// <summary>The nation that players see. Weapons go by the nations in Arsenal instead.</summary>
    static void CheckHomeNations()
    {
        Same("Home, KR-67", HangarInfo.Of("Multirole1")[2], "Primeva");
        Same("Home, Centurion", HangarInfo.Of("baanish_centurion")[2], "Boscali");
        Same("Home, Nosferatu", HangarInfo.Of("CFA44_Nosferatu")[2], "Estovakia");
        Same("Home, FS-12, guessed", HangarInfo.Of("Fighter1")[2], "Boscali");
        Same("Home, UFO", HangarInfo.Of("UFO")[2], "");
    }

    static RadarParams Radar(ARHSeeker seeker) => (RadarParams)AccessTools.Field(typeof(ARHSeeker), "radarParameters").GetValue(seeker);

    static WeaponMount Option(string name, float price = 0.5f, string rack = null, int ammo = 1, bool nuclear = false, bool missile = true, string weapon = null)
    {
        var mount = New<WeaponMount>();
        mount.mountName = name;
        mount.jsonKey = rack ?? name;
        mount.ammo = ammo;
        mount.info = New<WeaponInfo>();
        mount.info.weaponName = weapon ?? name;
        mount.info.missile = missile;
        mount.info.nuclear = nuclear;
        mount.info.costPerRound = price;
        return mount;
    }

    static HardpointSet Station(string key, WeaponMount[] own, params WeaponMount[] options)
    {
        var aircraft = New<Aircraft>();
        AircraftDefinition definition = New<AircraftDefinition>();
        definition.jsonKey = key;
        definition.aircraftParameters = New<AircraftParameters>();
        if (own.Length > 0)
        {
            var loadout = new NuclearOption.SavedMission.Loadout();
            foreach (WeaponMount mount in own) loadout.mounts.Add(new NuclearOption.SavedMission.Loadout.Mount(mount));
            definition.aircraftParameters.DefaultPlayerLoadout = loadout;
        }
        AccessTools.Field(typeof(Unit), "definition").SetValue(aircraft, definition);
        var station = new HardpointSet { name = "station", weaponOptions = new List<WeaponMount> { null } };
        station.weaponOptions.AddRange(options);
        aircraft.weaponManager = New<WeaponManager>();
        aircraft.weaponManager.hardpointSets = new[] { station };
        // As in the hangar and in the air: the part has left the aircraft's place in the scene and only remembers it.
        var part = New<UnitPart>();
        part.parentUnit = aircraft;
        station.hardpoints = new List<Hardpoint> { new Hardpoint { part = part } };
        return station;
    }

    static string Offered(HardpointSet station)
    {
        var list = new List<WeaponMount>();
        WeaponChecker.GetAvailableWeaponsNonAlloc(null, station, null, null, true, list);
        return string.Join(" ", list.Select(mount => mount == null ? "-" : mount.jsonKey));
    }

    static void LoadoutChecks(Harmony test)
    {
        test.Patch(AccessTools.Method(typeof(WeaponChecker), "GetAvailableWeaponsNonAlloc"), new HarmonyMethod(typeof(Check), nameof(Everything)));
        var none = new WeaponMount[0];
        WeaponMount[] all =
        {
            Option("Piledriver TBM (20kt)", 40f, "tbm", nuclear: true), Option("AAM-29 Scythe", 0.9f, "scythe"), Option("AAM-29 Scythe", 0.9f, "scythe-copy"),
            Option("AAM-29 Scythe", 0.9f, "scythe-x2", 2), Option("ASN4G", 45f, "asn4g", nuclear: true), Option("MICA-EM", rack: "mica"),
            Option("R-73", rack: "r73"), Option("PL-10", rack: "pl10"), Option("AIM-9X", rack: "aim9x"), Option("AIM-9B", rack: "aim9b"),
            Option("AGM-27 Pyre", 0.2f, "pyre"), Option("AGM-111 Nemesis", 5f, "nemesis"), Option("Modded cannon", 90f, "cannon", missile: false), Option("GTX-690", rack: "gtx")
        };
        Same("Rafale", Offered(Station("RafaleM_AC8", none, all)), "- tbm scythe scythe-x2 mica cannon");
        Same("Su-57", Offered(Station("Su57_Felon", none, all)), "- tbm scythe scythe-x2 r73 cannon");
        Same("F-22E", Offered(Station("Aryx_F22E_StrikeRaptor", none, all)), "- tbm scythe scythe-x2 aim9x pyre cannon");
        Same("F-35A", Offered(Station("F35A_Vector2080", none, all)), "- scythe scythe-x2 aim9x cannon");
        Same("J-20", Offered(Station("J20_NativeMinimum", none, all)), "- tbm scythe scythe-x2 pl10 cannon");
        Same("Cricket", Offered(Station("COIN", none, all)), "- tbm scythe scythe-x2 aim9x aim9b pyre cannon");
        Same("Alkyon", Offered(Station("FastBomber1", none, all)), "- tbm scythe scythe-x2 asn4g mica r73 pl10 aim9x pyre nemesis cannon");
        Same("Superplane", Offered(Station("XFA27_Scarface", none, all)), "- tbm scythe scythe-x2 asn4g mica aim9x pyre nemesis cannon gtx");
        Same("Unknown aircraft", Offered(Station("NewMod", none, all)), "- tbm scythe scythe-x2 asn4g mica r73 pl10 aim9x aim9b pyre nemesis cannon gtx");
        Same("Own weapons", Offered(Station("RafaleM_AC8", new[] { all[2], all[4], all[6] }, all)), "- tbm scythe-copy scythe-x2 mica r73 cannon");
        Same("Never empty", Offered(Station("RafaleM_AC8", none, all[4], all[6], all[7])), "- r73 pl10");
        Same("Renamed", Offered(Station("F35A_Vector2080", none, Option("R-77-1 (Internal) x3", rack: "r77", ammo: 3), all[1])), "- scythe");
        foreach (var pair in new[] { "R-77-1 (Internal) x3|R-77-1", "LEGACY: GPO-500 x2|GPO-500", "GBU-38/B JDAM (500lb) x3|GBU-38/B", "GBU-64 JDAM-ER|GBU-64 JDAM-ER", "PGM 2000|PGM 2000", "AIM-9X|AIM-9X", "|" }.Select(text => text.Split('|')))
            Same("Base name of " + pair[0], Loadouts.BaseName(pair[0]), pair[1]);

        Same("Drone on a transport", Offered(Station("CargoJet1", none, Option("Q-4D (EWAR)", 18f, "drone"), Option("AGM-111 Nemesis", 5f, "nemesis"))), "- drone");

        WeaponMount[] bay = new[] { "UCAV1_internal_A2A", "Aryx_UCAV1_internal_Strike", "P_MiniDrone1_single_A2A" }.Select(key => Option("Q-4D " + key, 18f, key, missile: false)).ToArray();
        Same("Drones without the Mothership", Offered(Station("CargoJet1", none, bay)), "- " + string.Join(" ", bay.Select(mount => mount.jsonKey)));
        Same("Drones the Mothership can't take back", Offered(Station("CargoJet1", none, bay.Append(Option("Q-4D (Strike)", 20f, "Msp_UCAV1_GroundStrike", missile: false)).ToArray())), "- UCAV1_internal_A2A Msp_UCAV1_GroundStrike");

        // Quantities: the smallest and the largest, all of them for vanilla on vanilla, one from the middle in a long list.
        WeaponMount[] racks = new[] { 1, 2, 3, 4, 6 }.Select(n => Option("IRM-S2 x" + n, rack: "irm" + n, ammo: n)).ToArray();
        WeaponMount[] nukes = new[] { 1, 2, 4 }.Select(n => Option("GPO-N (250kt) x" + n, 28f, "nuke" + n, n, true)).ToArray();
        foreach (WeaponMount mount in racks) mount.info.weaponName = "IRM-S2";
        foreach (WeaponMount mount in nukes) mount.info.weaponName = "GPO-N (250kt)";
        WeaponMount[] both = racks.Concat(nukes).ToArray();
        Same("Quantities", Offered(Station("F35A_Vector2080", none, both)), "- irm1 irm6 nuke1");
        Same("Quantities, bomber", Offered(Station("B1B_Lancer", none, both)), "- irm1 irm6 nuke1 nuke4");
        Same("Quantities, vanilla", Offered(Station("Fighter1", none, both)), "- irm1 irm2 irm3 irm4 irm6 nuke1 nuke2 nuke4");
        Same("Quantities, own", Offered(Station("F35A_Vector2080", new[] { racks[2] }, both)), "- irm1 irm3 nuke1");
        WeaponMount[] many = Enumerable.Range(0, 45).Select(i => Option("Weapon " + i + "a", rack: "w" + i)).ToArray();
        WeaponMount copy = Option("IRM-S2 x1", rack: "irm1-copy");
        HardpointSet full = Station("Aryx_F22E_StrikeRaptor", none, both.Concat(many).Append(copy).ToArray());
        Same("Long list", Offered(full).Replace(" " + string.Join(" ", many.Select(m => m.jsonKey)), ""), "- irm3 nuke1");
        object[] small = { full, copy };
        AccessTools.Method(typeof(LoadoutHooks), "UseTwin").Invoke(null, small);
        Same("Copy of a spare quantity", ((WeaponMount)small[1]).jsonKey, "irm3");

        // The Huntsman's full bay stays in a long list, not a part-filled copy of it, also where the mod's own loadouts use that.
        WeaponMount[] mauls = new[] { 1, 2 }.Select(n => Option("AGM-X Maul x" + n, rack: "HS2_HW_maul_x3_bay_qty" + n, ammo: n)).Append(Option("AGM-X Maul x3", rack: "HW_maul_x3_bay", ammo: 3)).ToArray();
        foreach (WeaponMount maul in mauls) maul.info.weaponName = "AGM-X Maul";
        Same("Part-filled racks", Offered(Station("NukeOps_Huntsmen", none, mauls)), "- HS2_HW_maul_x3_bay_qty1 HW_maul_x3_bay");
        HardpointSet longBay = Station("NukeOps_Huntsmen", new[] { mauls[0] }, mauls.Concat(many).ToArray());
        Same("Part-filled racks, long list", Offered(longBay).Replace(" " + string.Join(" ", many.Select(m => m.jsonKey)), ""), "- HW_maul_x3_bay");
        Same("Part-filled racks alone, long list", Offered(Station("NukeOps_Huntsmen", none, mauls.Take(2).Concat(many).ToArray())).Split(' ')[1], "HS2_HW_maul_x3_bay_qty2");

        // Weapons made for one aircraft, a nuclear weapon that does not say so, and a rack without a weapon.
        WeaponMount[] special =
        {
            Option("Darkfire x3", rack: "darkfire"), Option("AIM-X Stratos", rack: "stratos"), Option("AAM-45 Sabre x2", rack: "sabre"),
            Option("Tactical Laser (TLS)", rack: "laser", missile: false), Option("Rapid Loong · 3 x 21 Kh-59MK2", 30f, "kh59-pallet"),
            Option("Rapid Loong · 3 x 15 AGM-158", 30f, "agm158-pallet"), Option("AAM-29 Scythe", rack: "scythe")
        };
        Same("Specials, F-16M", Offered(Station("Aryx_F16M_KingViper", none, special)), "- agm158-pallet scythe");
        Same("Specials, F-35A", Offered(Station("F35A_Vector2080", none, special)), "- scythe");
        Same("Specials, own", Offered(Station("F35A_Vector2080", new[] { special[0] }, special)), "- scythe");
        Same("Specials, EA-36", Offered(Station("EA36_AC8", none, special)), "- darkfire agm158-pallet scythe");
        Same("Specials, Huntsman", Offered(Station("NukeOps_Huntsmen", none, special)), "- stratos agm158-pallet scythe");
        Same("Specials, superplane", Offered(Station("XFA27_Scarface", none, special)), "- darkfire stratos sabre laser agm158-pallet scythe");

        FieldInfo components = AccessTools.Field(typeof(GameObject), "Fake");
        object before = components.GetValue(null);
        var warhead = New<Missile>();
        AccessTools.Field(typeof(Missile), "blastYield").SetValue(warhead, 1500000f);
        WeaponMount tiny = Option("Tiny Instrument of Death", 0.06f, "tiny");
        tiny.info.weaponPrefab = New<GameObject>();
        components.SetValue(null, (Func<object, Type, object>)((asked, type) => ReferenceEquals(asked, tiny.info.weaponPrefab) && type == typeof(Missile) ? warhead : null));
        Same("Unmarked nuclear weapon", Offered(Station("COIN", none, tiny, special[6])), "- scythe");
        Same("Unmarked nuclear weapon, bomber", Offered(Station("B1B_Lancer", none, tiny, special[6])), "- scythe");
        Same("Unmarked nuclear weapon, Darkreach", Offered(Station("Darkreach", none, tiny, special[6])), "- tiny scythe");

        // Only the three PL missiles get the weaker seeker, once.
        var seeker = New<ARHSeeker>();
        warhead.definition = New<MissileDefinition>();
        components.SetValue(null, (Func<object, Type, object>)((asked, type) => !ReferenceEquals(asked, tiny.info.weaponPrefab) ? null
            : type == typeof(Missile) ? warhead : type == typeof(ARHSeeker) ? seeker : (object)null));
        var armed = New<Encyclopedia>();
        armed.weaponMounts = new List<WeaponMount> { tiny };
        foreach (string missile in new[] { "AIM174B_Missile", "PL15_Missile", "PL15_Missile" })
        {
            warhead.definition.jsonKey = missile;
            bool already = Radar(seeker).maxRange == Seekers.Radar.maxRange;
            Same("Seekers changed, " + missile, Seekers.Apply(armed), missile == "PL15_Missile" && !already ? 1 : 0);
        }
        Same("PL-15E seeker", Radar(seeker).dopplerFactor + "/" + AccessTools.Field(typeof(ARHSeeker), "jamTolerance").GetValue(seeker) + "/" + AccessTools.Field(typeof(ARHSeeker), "terminalRange").GetValue(seeker), "0.08/0.85/20000");
        components.SetValue(null, before);

        // Only the hypersonic missiles on ships are limited, and a launcher that is switched on again keeps what it has left.
        FieldInfo interval = AccessTools.Field(typeof(MissileLauncher), "fireInterval");
        var limits = new Harmony("check.shipmissiles");
        ShipMissiles.Install(limits, 0.33f, 30f);
        Same("Launcher patched", limits.GetPatchedMethods().Count(), 1);
        limits.UnpatchSelf();
        var magazines = new[]
        {
            Tuple.Create("YJ20_Missile_ship", 16, 6), Tuple.Create("YJ17_ship", 8, 3), Tuple.Create("YJ20_Missile_ship", 12, 4), Tuple.Create("YJ20_Missile_ship", 10, 4),
            Tuple.Create("YJ17_ship", 24, 8), Tuple.Create("YJ18_Missile_ship", 24, 24), Tuple.Create("ENC_LRHWDarkEagle", 12, 4), Tuple.Create((string)null, 5, 5)
        };
        foreach (Tuple<string, int, int> magazine in magazines)
        {
            string key = magazine.Item1;
            int has = magazine.Item2, keeps = magazine.Item3;
            var launcher = New<MissileLauncher>();
            launcher.missile = key == null ? null : New<MissileDefinition>();
            if (key != null) launcher.missile.jsonKey = key;
            launcher.ammo = has;
            interval.SetValue(launcher, 0.5f);
            MethodInfo enable = AccessTools.Method(typeof(ShipMissiles), "BeforeEnable");
            enable.Invoke(null, new object[] { launcher });
            enable.Invoke(null, new object[] { launcher });
            Same($"{key} x{has}", launcher.ammo + " every " + interval.GetValue(launcher), keeps + " every " + (keeps == has ? 0.5f : 30f));
        }

        // The Dark Eagle takes the YJ-17's numbers and the Piledriver's explosion, once. Without its mod nothing happens.
        var shelf = New<Encyclopedia>();
        shelf.missiles = new List<MissileDefinition>();
        Same("No Dark Eagle", DarkEagle.Apply(shelf), 0);
        FieldInfo warheadField = AccessTools.Field(typeof(Missile), "warhead"), armorEffect = AccessTools.Field(typeof(Missile.Warhead), "armorEffect");
        FieldInfo yield = AccessTools.Field(typeof(Missile), "blastYield"), pierce = AccessTools.Field(typeof(Missile), "pierceDamage");
        var bodies = new List<Missile>();
        foreach (string missile in new[] { DarkEagle.Key, DarkEagle.EffectsFrom })
        {
            var made = New<MissileDefinition>();
            made.jsonKey = missile;
            made.unitPrefab = New<GameObject>();
            var body = New<Missile>();
            warheadField.SetValue(body, new Missile.Warhead());
            armorEffect.SetValue(warheadField.GetValue(body), New<GameObject>());
            yield.SetValue(body, 20f);
            parts[made.unitPrefab] = new object[] { body };
            shelf.missiles.Add(made);
            bodies.Add(body);
        }
        components.SetValue(null, before);
        Same("Dark Eagle changed", DarkEagle.Apply(shelf) + "/" + DarkEagle.Apply(shelf), "1/0");
        Same("Dark Eagle warhead", yield.GetValue(bodies[0]) + "/" + pierce.GetValue(bodies[0]), "500/3000");
        Same("Dark Eagle explosion", ReferenceEquals(armorEffect.GetValue(warheadField.GetValue(bodies[0])), armorEffect.GetValue(warheadField.GetValue(bodies[1]))), true);
        Same("Piledriver untouched", yield.GetValue(bodies[1]), 20f);

        // The Courier and the AC-75 get no nuclear weapon, not even the game's own, in a gun or as a station's only option. The Bastion gets the game's.
        WeaponMount strategic = Option("GPO-N (250kt)", 20f, "gpon", 27, nuclear: true), shell = Option("155 mm Nuclear Artillery", 1f, "shell", nuclear: true, missile: false);
        shell.info.gun = true;
        Same("Courier", Offered(Station("jp_superheavy_ground_test", none, strategic, special[6])), "- scythe");
        Same("Bastion", Offered(Station("jp_bg280_bomber", none, strategic, special[6])), "- gpon scythe");
        Same("Courier, own", Offered(Station("jp_superheavy_ground_test", new[] { strategic }, strategic, special[6])), "- scythe");
        Same("Courier, nuclear only", Offered(Station("jp_superheavy_ground_test", none, strategic)), "-");
        Same("AC-75", Offered(Station("JP_AC75", none, shell, special[6])), "- scythe");
        Same("C-75 keeps the game's nuclear bomb", Offered(Station("CargoJet1", none, strategic, special[6])), "- gpon scythe");

        WeaponMount bare = Option("Rack", rack: "bare");
        bare.info = null;
        Same("Rack without a weapon", Offered(Station("F35A_Vector2080", none, bare, special[6])), "- bare scythe");

        // A station that nothing leads back to its aircraft loses duplicates only, until the hangar names the aircraft.
        HardpointSet lost = Station("F35A_Vector2080", none, all);
        Aircraft jet = (Aircraft)lost.hardpoints[0].part.parentUnit;
        lost.hardpoints.Clear();
        Same("Unknown owner", Offered(lost).Split(' ').Length, all.Length);
        AccessTools.Method(typeof(LoadoutHooks), "NameAircraft").Invoke(null, new object[] { jet, lost });
        Same("Named by the hangar", Offered(lost), "- scythe scythe-x2 aim9x cannon");

        // The overspeed call: modded aircraft go by their own top speed, unless their gauge already warns later.
        Same("Overspeed, XF-72", OverspeedKmh("BS_Nightjar", 5250f, 2520f, 1900f), 5775);
        Same("Overspeed, FR-88 in its burst", OverspeedKmh("MY_FR88_Peregrine", 2400f, 2016f, 1900f), 3300);
        Same("Overspeed, slower than its gauge", OverspeedKmh("JP_KR67_B", 1500f, 1500f, 1900f), 1900);
        Same("Overspeed, Mk.1", OverspeedKmh("PWMK1", 1500f, 0f, 1900f), 3190);
        Same("Overspeed, faster engines than its mod lists", OverspeedKmh("X02S_StrikeWyvern", 1500f, 2800f, 1900f), 3080);
        Same("Overspeed, the game's own", OverspeedKmh("Multirole1", 1900f, 1984f, 1900f), 1900);
        foreach (Type gauge in new[] { typeof(SpeedGauge), typeof(NuclearOption.PhysicalHUD.PhysicalSpeedGauge) })
            Same($"{gauge.Name} patched", Harmony.GetPatchInfo(AccessTools.DeclaredMethod(gauge, "Initialize"))?.Postfixes.Count ?? 0, 1);

        // Weapons of the mods added on 26 December: copies, anti-submarine weapons, Zircon and the answers to StarFront.
        WeaponMount[] late =
        {
            Option("AIM-9X Sidewinder x2", rack: "copy9x"), Option("AIM-9X", rack: "aim9x"), Option("R-27ER", rack: "r_27er"), Option("MBDA METEOR", 1.2f, "meteor"),
            Option("MK 54 MAKO", rack: "mako"), Option("AN/SSQ-53F x4", rack: "buoys", missile: false), Option("APR-3M ORLAN", rack: "orlan"),
            Option("3M22 Zircon", 300f, "zircon"), Option("ASM-9A Mjolnir", 18f, "mjolnir"), Option("AAM-44 Bifrost", 14f, "bifrost")
        };
        Same("New weapons, F-16M", Offered(Station("Aryx_F16M_KingViper", none, late)), "- aim9x");
        Same("New weapons, Rafale", Offered(Station("RafaleM_AC8", none, late)), "- meteor");
        Same("New weapons, F-35A", Offered(Station("F35A_Vector2080", none, late)), "- aim9x meteor bifrost");
        Same("New weapons, P-5", Offered(Station("P5_Mako", none, late)), "- aim9x mako buoys");
        Same("New weapons, Wild Vepr", Offered(Station("SAH24_WildVepr", none, late)), "- buoys orlan");
        Same("New weapons, Ifrit", Offered(Station("Multirole1", none, late)), "- mjolnir bifrost");
        Same("New weapons, PB-22", Offered(Station("PB22Trident", none, late)), "- bifrost");
        Same("New weapons, superplane", Offered(Station("CFA44_Nosferatu", none, late)), "- zircon mjolnir bifrost");

        // Eroge Weapon Pack 0.3.14: by nation and strength. Of the two Meteors only its own stays.
        WeaponMount[] latest =
        {
            Option("AAM-29 Scythe", rack: "scythe"), Option("MBDA METEOR", 1.2f, "METEOR_Single"), Option("MBDA Meteor", 2.5f, "meteor"), Option("AIM-260A JATM", 2.6f, "jatm"), Option("R-37M", 4.5f, "r37"), Option("MICA-IR", 0.83f, "micair"),
            Option("YJ-21", 12f, "yj21"), Option("MPHM-60", 5f, "mphm"), Option("Kh-47M2 Kinzhal", 10.8f, "kinzhal"), Option("LD-8A", 1.35f, "ld8"), Option("JSM", 1.5f, "jsm"), Option("GBU-8", 0.2f, "gbu8"), Option("MPS-90", 1.1f, "mps"), Option("YJ-9E", 0.22f, "yj9")
        };
        foreach (var one in new[] { ("RafaleM_AC8", "meteor micair"), ("F15EX_MTD", "jatm"), ("F35C_LightningII", "jatm jsm"), ("MiG31B", "r37"), ("J16_StrikeFlanker", "ld8 mps"), ("J20_NativeMinimum", "mps"), ("JF17_Thunder", "yj9"), ("Mirage4000", ""), ("Su33_FlankerD", ""),
            ("Aryx_F16M_KingViper", "jatm"), ("Multirole1", "r37"), ("PB22Trident", "r37 kinzhal"), ("trainer", "") })
            Same("Newest weapons, " + one.Item1, Offered(Station(one.Item1, none, latest)), ("- scythe " + one.Item2).TrimEnd());

        // A copy may stand in where the original has no rack, by the original's rules.
        WeaponMount[] copies = { Option("AIM-9X Sidewinder", rack: "copy9x"), Option("AIM-9M Sidewinder", rack: "copy9m"), Option("AIM-120D AMRAAM", rack: "copy120") };
        Same("Copies alone, F-22E", Offered(Station("Aryx_F22E_StrikeRaptor", none, copies)), "- copy9x");
        Same("Copies alone, Cavalier", Offered(Station("Aryx_PropAttacker1", none, copies)), "- copy9x copy9m");
        Same("Copies alone, Ifrit", Offered(Station("JP_KR67_B", none, copies.Append(Option("AAM-29 Scythe", rack: "scythe")).ToArray())), "- scythe");

        WeaponMount[] torpedoes =
        {
            Option("AAM-29 Scythe", rack: "scythe"), Option("SCT-350 'Mako' x2", 2f, "fast"), Option("Type-88 'Lemon' x4", 1.25f, "light"), Option("HT-200 'Hammerhead'", 3f, "big")
        };
        Same("Torpedoes, P-5", Offered(Station("P5_Mako", none, torpedoes)), "- scythe fast light big");
        Same("Torpedoes, Darkreach", Offered(Station("Darkreach", none, torpedoes)), "- scythe fast light big");
        Same("Torpedoes, Ifrit", Offered(Station("Multirole1", none, torpedoes)), "- scythe");
        Same("Torpedoes, superplane", Offered(Station("CFA44_Nosferatu", none, torpedoes)), "- scythe");

        BayChecks(none);

        // A mod that adds an option later, and a remembered loadout that names a hidden copy.
        HardpointSet station = Station("RafaleM_AC8", none, all);
        Offered(station);
        station.weaponOptions.Add(Option("Kh-29T", rack: "kh29"));
        station.weaponOptions.Add(Option("AS-30L", rack: "as30"));
        Same("Added later", Offered(station), "- tbm scythe scythe-x2 mica cannon as30");
        WeaponMount swapped = station.weaponOptions[7];
        station.weaponOptions[7] = Option("AAM-3", rack: "aam3");
        Same("Swapped without a new count", Offered(station), "- tbm scythe scythe-x2 mica cannon as30");
        station.weaponOptions[7] = swapped;
        Same("The station itself", station.weaponOptions.Count, all.Length + 3);
        object[] remembered = { station, all[2] };
        AccessTools.Method(typeof(LoadoutHooks), "UseTwin").Invoke(null, remembered);
        Same("Remembered copy", ((WeaponMount)remembered[1]).jsonKey, "scythe");

        // The Ka-50 keeps its own weapons, even one that is outdated elsewhere, and the game's. Racks that its mod picked up by name go.
        HardpointSet ka50 = Station("ka50_blackshark", none, Option("APU-68 / Kh-25ML x1", rack: "ka50iii_Kh25", weapon: "Kh-25ML"),
            Option("KMGU-2 / AO x1", rack: "ka50iii_KMGU_FR", weapon: "AO"), Option("UPK-23-250", rack: "ka50iii_UPK", missile: false),
            Option("AGM-48 x6", rack: "agm48", ammo: 6), Option("Hydra 70 x7", rack: "hydra70", ammo: 7), Option("AGM-65 Maverick", rack: "maverick"));
        Same("Ka-50", Offered(ka50), "- ka50iii_Kh25 ka50iii_KMGU_FR ka50iii_UPK agm48");

        // The Su-35S's own racks win over the weapon pack's for the same missile, whatever the rack is called and holds.
        HardpointSet flanker = Station("Su35S", none, Option("R-77-1 (AKU-170)", rack: "Su35S_R77_1_AKU170", weapon: "R-77-1"), Option("2x R-77-1 (AKU-170 Paired)", rack: "Su35S_R77_1_Paired", weapon: "R-77-1", ammo: 2),
            Option("R-77-1", rack: "EWP_R771"), Option("R-77-1 x2", rack: "EWP_R771_x2", ammo: 2), Option("R-27ER", rack: "EWP_R27ER"), Option("AIM-120D", rack: "EWP_AIM120D"));
        Same("Su-35S's own racks", Offered(flanker), "- Su35S_R77_1_AKU170 Su35S_R77_1_Paired EWP_R27ER");

        // The F-4E's author puts strong weapons into its loadouts. They don't count there, and each group of pylons keeps its job.
        WeaponMount[] stores =
        {
            Option("AIM-7M", rack: "aim7"), Option("AIM-9M", rack: "aim9"), Option("AAM-36 Scimitar", 2.1f, "scimitar"), Option("AGM-12C Bullpup", rack: "bullpup"), Option("ALM-C450", 1.5f, "cruise"),
            Option("BLU-27/B Napalm x3", 0.08f, "napalm", 3), Option("AGM-84H SLAM-ER", rack: "slam"), Option("PAB-250", 0.015f, "bomb"),
            Option("AN/ASQ-153 Pave Spike", rack: "pod"), Option("SB-3 Pave Spike", rack: "copied-pod", missile: false), Option("GPO-N (250kt)", 1f, "nuke", nuclear: true)
        };
        foreach (var place in new[] { ("Fwd Sparrow Belly Recesses", "aim7 aim9 bullpup napalm bomb pod"), ("Inner Wing Pylons", "bullpup napalm bomb pod"), ("Outer Wing Pylons", "aim7 aim9 napalm bomb pod") })
        {
            HardpointSet pylons = Station("F4E_Phantom", stores, stores);
            pylons.name = place.Item1;
            Same("F-4E " + place.Item1, Offered(pylons), "- " + place.Item2);
        }

        // Pallets count by the single missile: heavy ballistic ones are too strong for a transport, unless the game has them itself.
        HardpointSet cargoBay = Station("CargoJet1", none, Option("Rapid Loong · 2 x 6 YJ-20", 54f, "yj20-pallet"),
            Option("Rapid Loong · 4 x 6 Piledriver TBM", 50f, "tbm-pallet"), Option("Rapid Loong · 8 x 16 AGM-158", 24f, "agm158-pallet"),
            Option("Rapid Dragon · 5 x 9 AGM-158B JASSM-ER", 13.5f, "jassm-box"), Option("Rapid Dragon · 5 x 9 AGM-158C LRASM", 18f, "lrasm-box"));
        Same("Pallets on the C-75", Offered(cargoBay), "- tbm-pallet agm158-pallet jassm-box lrasm-box");
        // The same pallets as cargo: by nation and strength, also on a jet whose weapons are chosen one by one.
        var rules = new Loadouts((Settings)AccessTools.Field(typeof(Plugin), "settings").GetValue(null));
        foreach (var hold in new[] { ("CargoJet1", "tbm agm158 jassm yj18"), ("Aryx_CargoPlane1", "tbm agm158 jassm"), ("jp_superheavy_ground_test", "tbm agm158 jassm yj18"), ("C31F_Transport", "yj20 tbm agm158 jassm yj18") })
        {
            var pallets = new[] { Option("Rapid Loong · 2 x 6 YJ-20", 96f, "yj20"), Option("Rapid Loong · 4 x 6 Piledriver TBM", 50f, "tbm"), Option("Rapid Loong · 8 x 16 AGM-158", 24f, "agm158"),
                Option("Rapid Dragon · 1 x 9 AGM-158B JASSM-ER", 13.5f, "jassm"), Option("Rapid Loong · 4 x 12 YJ-18E", 24f, "yj18") };
            var plane = New<AircraftDefinition>();
            plane.jsonKey = hold.Item1;
            Same("Pallets as cargo, " + hold.Item1, string.Join(" ", pallets.Where(pallet => rules.MayLoad(plane, pallet)).Select(pallet => pallet.jsonKey)), hold.Item2);
        }

        AccessTools.Property(typeof(GameManager), "gameState").SetValue(null, GameState.Editor);
        Same("Mission editor", Offered(station).Split(' ').Length, all.Length + 3);
        AccessTools.Property(typeof(GameManager), "gameState").SetValue(null, GameState.Menu);

        foreach (string name in Arsenal.Origin.Keys.Concat(Arsenal.AceOnly)) Same(name + " is also in the vanilla list", Arsenal.Vanilla.Contains(name), false);
        foreach (string name in UnitTables.Chosen.Where(list => list.Key != "JP_FS42").Select(list => list.Value).Concat(UnitTables.ChosenAdded.Values).SelectMany(list => list.Split(',')).Concat(Arsenal.Outdated)
                     .Concat(Arsenal.SameAs.Values).Select(name => name.Trim()).Except(Arsenal.HighEnd).Except(Arsenal.Vanilla)
                     .Except(new[] { "AGM-111 Nemesis", "PAB-3000LR", "PGM-400LR" })) // fictional, for the fictional bombers; the Opala has only such
            Same(name + " is a known real weapon", Arsenal.Origin.ContainsKey(name), true);
        foreach (string aircraft in UnitTables.Chosen.Keys.Concat(UnitTables.VanillaAircraft).Concat(Arsenal.OnlyOn.Values.SelectMany(keys => keys))) Same(aircraft + " has a rule", UnitTables.Aircraft.Any(rule => rule.Key == aircraft), true);
        foreach (AircraftRule rule in UnitTables.Aircraft) Same(rule.Name + " rule", LoadoutRule.TryParse(rule.Text, out _), true);
        foreach (string bad in new[] { "", "Elite", "Elite; Mars", "99; US", "Elite; None", "Elite; 4096" }) Same("Rule " + bad, LoadoutRule.TryParse(bad, out _), false);

        // The worst station seen: 800 options.
        HardpointSet big = Station("NewMod", none, Enumerable.Range(0, 800).Select(i => Option("Weapon " + i % 80 + "a", rack: "rack" + i)).ToArray());
        var watch = Stopwatch.StartNew();
        Offered(big);
        double first = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        for (int i = 0; i < 1000; i++) Offered(big);
        Same("Big station", Offered(big).Split(' ').Length, 81);
        Console.WriteLine($"A station with 800 options: first time {first:0.00} ms, then {watch.Elapsed.TotalMilliseconds / 1000:0.000} ms, without Unity's own cost");
    }

    static AircraftDefinition Carrier(string key, params HardpointSet[] stations)
    {
        AircraftDefinition definition = book.aircraft.FirstOrDefault(unit => unit.jsonKey == key) ?? Aircraft(key, 100f, 1);
        var aircraft = New<Aircraft>();
        AccessTools.Field(typeof(Unit), "definition").SetValue(aircraft, definition);
        aircraft.weaponManager = New<WeaponManager>();
        aircraft.weaponManager.hardpointSets = stations;
        definition.unitPrefab = New<GameObject>();
        parts[definition.unitPrefab] = new object[] { aircraft };
        return definition;
    }

    static HardpointSet Rail(params string[] keys)
    {
        return new HardpointSet { name = "rail", weaponOptions = keys.Select(key => Encyclopedia.WeaponLookup[key]).ToList() };
    }

    static string Keys(HardpointSet station) { return string.Join(" ", station.weaponOptions.Select(mount => mount.jsonKey)); }

    static void UnusedChecks()
    {
        Encyclopedia pack = book, small = New<Encyclopedia>();
        foreach (FieldInfo list in typeof(Encyclopedia).GetFields().Where(f => !f.IsStatic && f.FieldType.IsGenericType && f.FieldType.GetGenericTypeDefinition() == typeof(List<>)))
            list.SetValue(small, Activator.CreateInstance(list.FieldType));
        book = small;
        Func<string, WeaponMount> make = name =>
        {
            var missile = New<MissileDefinition>();
            missile.jsonKey = missile.unitName = name;
            small.missiles.Add(missile);
            WeaponMount rack = Rack(missile, 1f);
            rack.mountName = rack.info.weaponName = name;
            missile.unitPrefab = rack.info.weaponPrefab;
            return rack;
        };
        WeaponMount offered = make("Offered"), onShip = make("On a ship"), nowhere = make("Nowhere"), renamed = make("Copied rack");
        // A second rack whose missile is a copy that still has the first one's definition.
        WeaponMount copy = Rack(small.missiles[3], 1f);
        var warhead = New<MissileDefinition>();
        warhead.unitName = "Warhead";
        warhead.unitPrefab = New<GameObject>();
        small.missiles.Add(warhead);
        var rocket = New<MissileDefinition>();
        rocket.jsonKey = "SF_Rocket";
        rocket.unitName = "Orbital Rocket";
        rocket.unitPrefab = New<GameObject>();
        small.missiles.Add(rocket);

        AircraftDefinition jet = Aircraft("UnusedCheckJet", 1f, 0);
        var plane = New<Aircraft>();
        plane.weaponManager = New<WeaponManager>();
        plane.weaponManager.hardpointSets = new[] { new HardpointSet { name = "rail", weaponOptions = new List<WeaponMount> { offered, copy, null } } };
        AccessTools.Field(typeof(Unit), "definition").SetValue(plane, jet);
        jet.unitPrefab = New<GameObject>();
        parts[jet.unitPrefab] = new object[] { plane };
        var frigate = New<ShipDefinition>();
        frigate.unitPrefab = New<GameObject>();
        var launcher = New<MissileLauncher>();
        launcher.info = onShip.info;
        parts[frigate.unitPrefab] = new object[] { launcher };
        small.ships.Add(frigate);

        Same("Unused weapons", string.Join(", ", UnusedWeapons.Find(small).Select(missile => missile.unitName)), "Nowhere, Orbital Rocket");
        small.aircraft.Remove(jet);
        Same("Without the jet", string.Join(", ", UnusedWeapons.Find(small).Select(missile => missile.unitName)), "Offered, Nowhere, Copied rack, Orbital Rocket");
        Same("The page's list is changed", Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(EncyclopediaBrowser), "SelectMissiles"))?.Finalizers.Count, 1);
        book = pack;
    }

    static MissileDefinition Weapon(Encyclopedia list, string key, string name, float kilograms, bool nuclear, out WeaponMount rack)
    {
        var missile = New<MissileDefinition>();
        missile.jsonKey = key; missile.unitName = name;
        missile.unitPrefab = New<GameObject>();
        var body = New<Missile>();
        rack = Option(name, nuclear: nuclear);
        rack.info.weaponPrefab = missile.unitPrefab;
        rack.info.shortName = name;
        AccessTools.Field(typeof(Unit), "definition").SetValue(body, missile);
        AccessTools.Field(typeof(Missile), "info").SetValue(body, rack.info);
        AccessTools.Field(typeof(Missile), "blastYield").SetValue(body, kilograms);
        parts[missile.unitPrefab] = new object[] { body };
        list.missiles.Add(missile);
        list.weaponMounts.Add(rack);
        return missile;
    }

    /// <summary>Nuclear weapons show the yield that the game uses, and the weapon tables still know them.</summary>
    static void NuclearNameChecks()
    {
        foreach (var known in new Dictionary<float, string> { { 380000f, "0.38kt" }, { 45000f, "0.045kt" }, { 1.5e6f, "1.5kt" }, { 3.4e8f, "340kt" }, { 999999999f, "1Mt" }, { 1.2e9f, "1.2Mt" }, { 8999999488f, "9Mt" } })
            Same("Yield of " + known.Key, NuclearNames.Text(known.Key), known.Value);
        foreach (string[] known in new[]
        {
            // The game's own spelling comes back as it was.
            new[] { "GPO-N (250kt) x16", "250kt", "GPO-N (250kt) x16" }, new[] { "Piledriver TBM (20kt)", "20kt", "Piledriver TBM (20kt)" },
            new[] { "B61 x8 (rotary)", "340kt", "B61 (340kt) x8 (rotary)" }, new[] { "DCB-N15 ×4 (15 kt)", "15kt", "DCB-N15 (15kt) ×4" }, new[] { "DCB-N15 nuclear depth bomb", "15kt", "DCB-N15 (15kt)" },
            new[] { "B57 NDB (x1)", "0.045kt", "B57 NDB (0.045kt) (x1)" }, new[] { "3N22 Zircon 250kt x2", "250kt", "3N22 Zircon (250kt) x2" }, new[] { "GSB-N Repentance (3.0MT)", "3Mt", "GSB-N Repentance (3Mt)" },
            new[] { "155 mm tactical shell (0.5 kt) (6 rounds)", "0.5kt", "155 mm Tactical Shell (0.5kt) (6 rounds)" }, new[] { "NT-2 'Megalodon' (20kt)", "20kt", "NT-2 'Megalodon' (20kt)" },
            new[] { "[LEVIATHAN] R-30 BULAVA  x16", "3x 0.12kt", "R-30 Bulava (3x 0.12kt) x16" }, new[] { "ORION N / SHIP", "5x 0.12kt", "Orion N, ship version (5x 0.12kt)" }, new[] { "SLB-36 (3x 150kt)", "3x 150kt", "SLB-36 (3x 150kt)" },
        })
        {
            Same("Name of " + known[0], NuclearNames.Named(known[0], known[1]), known[2]);
            Same("Named twice: " + known[0], NuclearNames.Named(known[2], known[1]), known[2]);
        }

        Encyclopedia list = New<Encyclopedia>();
        list.missiles = new List<MissileDefinition>(); list.weaponMounts = new List<WeaponMount>();
        Weapon(list, "test_new", "NEW-1 Nuke", 2e7f, true, out WeaponMount added);
        Weapon(list, "test_burst", "LSWM", 7.5e6f, false, out WeaponMount burst);
        Weapon(list, "test_bomb", "Big Bomb", 11000f, false, out WeaponMount bomb);
        Weapon(list, "test_zircon", "3N22 Zircon 250kt", 2.5e8f, true, out WeaponMount zircon);
        // The mod shortens this one's name in one place, and the rule stands under the longer one.
        Weapon(list, "test_depth", "DCB-N15 nuclear depth bomb", 1.5e7f, true, out WeaponMount depth);
        depth.info.weaponName = "DCB-N15";
        MissileDefinition bus = Weapon(list, "UT_Strat_SLB36", "SLB-36", 4.5e8f, true, out _);
        Weapon(list, "UT_Strat_SLB36_RV", "SLB-36/M", 1.5e8f, true, out _);
        // A nuclear weapon without a yield of its own bursts with the one of its explosion.
        MissileDefinition sabre = Weapon(list, "test_sabre", "AAM-45N Sabre", 80f, true, out _);
        var charge = New<Missile.Warhead>(); var wave = New<Shockwave>(); var effect = New<GameObject>();
        parts[effect] = new object[] { wave };
        AccessTools.Field(typeof(Shockwave), "yieldKilotons").SetValue(wave, 1.5f);
        AccessTools.Field(typeof(Missile.Warhead), "airEffect").SetValue(charge, effect);
        AccessTools.Field(typeof(Missile), "warhead").SetValue(parts[sabre.unitPrefab][0], charge);
        // A gun's shell is nuclear, not the gun's own data.
        MissileDefinition round = Weapon(list, "JP_AC75_Shell155N", "155 mm tactical shell", 1.5e6f, true, out _);
        WeaponMount howitzer = Option("155 mm Nuclear Artillery", rack: "test_howitzer", nuclear: true, missile: false);
        howitzer.info.gun = true;
        howitzer.prefab = New<GameObject>();
        var barrel = New<Gun>();
        barrel.info = howitzer.info;
        AccessTools.Field(typeof(Gun), "guidedProjectile").SetValue(barrel, round);
        parts[howitzer.prefab] = new object[] { barrel };
        list.weaponMounts.Add(howitzer);

        Same("Names with a yield", NuclearNames.Apply(list) > 0, true);
        Same("Named once", NuclearNames.Apply(list), 0);
        Same("A new weapon", string.Join("|", added.mountName, added.info.weaponName, list.missiles[0].unitName, added.info.shortName, added.jsonKey), "NEW-1 Nuke (20kt)|NEW-1 Nuke (20kt)|NEW-1 Nuke (20kt)|NEW-1 Nuke|NEW-1 Nuke");
        Same("Nuclear without the mark", burst.mountName, "LSWM (7.5kt)");
        Same("An ordinary bomb", bomb.mountName, "Big Bomb");
        Same("Three warheads", bus.unitName, "SLB-36 (3x 150kt)");
        Same("Yield of the explosion", sabre.unitName, "AAM-45N Sabre (1.5kt)");
        Same("A nuclear gun", howitzer.mountName + "|" + howitzer.info.weaponName + "|" + round.unitName, "155 mm Nuclear Artillery (1.5kt)|155 mm Nuclear Artillery (1.5kt)|155 mm Nuclear Artillery (1.5kt)");
        Same("The tables' name", Loadouts.BaseName(zircon.mountName + " x2") + "|" + Loadouts.BaseName(burst.info.weaponName), "3N22 Zircon 250kt|LSWM");
        Same("Nuclear depth bomb, superplane", Offered(Station("XFA27_Scarface", new WeaponMount[0], depth, bomb)), "- Big Bomb");
        Same("Nuclear depth bomb, Darkreach", Offered(Station("Darkreach", new WeaponMount[0], depth, bomb)), "- DCB-N15 nuclear depth bomb Big Bomb");
        Same("Still only for aces", Loadouts.IsSuper(zircon) && Loadouts.IsSuper(burst), true);
        Same("Yield in the list", UnitStats.Lines(Only(list)).Count(line => line.EndsWith("\tyield=20kt")), 1);
    }

    static Encyclopedia Only(Encyclopedia weapons)
    {
        weapons.aircraft = new List<AircraftDefinition>(); weapons.ships = new List<ShipDefinition>(); weapons.vehicles = new List<VehicleDefinition>();
        weapons.buildings = new List<BuildingDefinition>();
        return weapons;
    }

    static void SubmarineChecks()
    {
        AircraftDefinition boat = Aircraft("LVT_Ohio", 836f, 0), jet = Get("Fighter1");
        var hangar = New<Hangar>();
        hangar.attachedUnit = New<Building>();
        FieldInfo roster = AccessTools.Field(typeof(Hangar), "availableAircraft");
        roster.SetValue(hangar, new[] { jet, boat });
        AircraftDefinition[] first = Listed(hangar);
        Same("Hangar without its boats", string.Join(" ", first.Select(a => a.jsonKey)), "Fighter1");
        Same("Same list again", ReferenceEquals(first, Listed(hangar)), true);
        var plain = new[] { jet };
        roster.SetValue(hangar, plain);
        Same("Hangar without boats is left alone", ReferenceEquals(Listed(hangar), plain), true);

        Type rules = typeof(AiOnly);
        object[] can = { boat, true };
        AccessTools.Method(rules, "AfterCanSpawnAircraft").Invoke(null, can);
        Same("A boat from a hangar", can[1], false);
        can = new object[] { jet, true };
        AccessTools.Method(rules, "AfterCanSpawnAircraft").Invoke(null, can);
        Same("A jet from a hangar", can[1], true);

        Same("Boat elsewhere", boat.NotAllowed(false), false);
        AccessTools.Method(rules, "BeforeList").Invoke(null, null);
        Same("Boat in the list to buy", boat.NotAllowed(false), true);
        Same("Jet in the list to buy", jet.NotAllowed(false), false);
        AccessTools.Method(rules, "AfterList").Invoke(null, null);
        Same("Boat after the list", boat.NotAllowed(false), false);

        var player = New<NuclearOption.Networking.Player>();
        AccessTools.Method(typeof(NuclearOption.Networking.Player), AiOnly.Purchase).Invoke(player, new object[] { boat }); // would fail on this empty player
        AccessTools.Method(typeof(FactionHQ), "RequestReservedAirframe").Invoke(New<FactionHQ>(), new object[] { player, boat });
        Same("Hangar, Ohio", string.Join("/", HangarInfo.Of("LVT_Ohio")), "Bomber/Elite/US");
        Same("Hangar, Belgorod", HangarInfo.Of("LVT_Belgorod")[2], "Russia");
        Same("Facts, Borei", string.Join("/", HangarInfo.UnitFactsOf("LVT_Borei").Where((text, i) => i == 2 || i == 3)), "Submarine/Computer-controlled only: players can't sail it.");
    }

    static AircraftDefinition[] Listed(Hangar hangar) { return hangar.GetAvailableAircraft(); }

    static void NemesisChecks()
    {
        // No missile inside another, and every rack inside the room that other racks of the same bay already take up.
        var rooms = new Dictionary<string, float[]> // half the width, lowest and highest point
        {
            ["baanish_praetor"] = new[] { 2.33f, -1.70f, 1.17f }, ["baanish_centurion"] = new[] { 1.465f, -1.86f, 0.59f },
            ["Darkreach"] = new[] { 0.88f, -0.83f, 0.56f }, ["FastBomber1"] = new[] { 0.88f, -0.87f, 0.52f }, ["PB22Trident"] = new[] { 0.88f, -0.84f, 0.52f }
        };
        foreach (NemesisRacks.Rack rack in NemesisRacks.All)
        {
            Vector3 size = NemesisRacks.Size;
            float[] room = rooms[rack.Aircraft];
            for (int i = 0; i < rack.Slots.Length; i++)
            {
                Vector3 a = rack.Slots[i].Middle;
                bool inside = Math.Abs(a.x) + size.x / 2 <= room[0] && a.y - size.y / 2 >= room[1] && a.y + size.y / 2 <= room[2];
                Same($"{rack.Key} on {rack.Aircraft}, missile {i} inside", inside, true);
                for (int k = i + 1; k < rack.Slots.Length; k++)
                {
                    Vector3 b = rack.Slots[k].Middle;
                    bool apart = Math.Abs(a.x - b.x) >= size.x || Math.Abs(a.y - b.y) >= size.y || Math.Abs(a.z - b.z) >= size.z;
                    Same($"{rack.Key} on {rack.Aircraft}, missiles {i} and {k} apart", apart, true);
                    Same($"{rack.Key}, {i} leaves before {k}", a.y <= b.y, true);
                }
            }
        }
        // The XF-72's bays, seen from where their racks hang: half the width, floor and roof, back and front end.
        var bays = new[] { new[] { 0.6f, -0.34f, 0.12f, -1.73f, 2.31f }, new[] { 0.6f, -0.35f, 0.1f, -1.93f, 2.18f } };
        for (int bay = 0; bay < bays.Length; bay++)
        {
            SabreRacks.Rack rack = SabreRacks.All[bay];
            float[] room = bays[bay];
            Vector3 half = SabreRacks.Size * (SabreRacks.Scale / 2f);
            Same($"{rack.Key} inside", rack.Places.All(at => Math.Abs(at.x) + half.x <= room[0] && at.y - half.y >= room[1] && at.y + half.y <= room[2] && at.z - half.z >= room[3] && at.z + half.z <= room[4]), true);
            Same($"{rack.Key}, missiles apart", rack.Places[0].x - rack.Places[1].x >= 2f * half.x, true);
        }

        Same("Missiles per rack", string.Join(" ", NemesisRacks.All.Select(rack => rack.Slots.Length)), "16 10 10 4 4 4");

        Encyclopedia.WeaponLookup = new Dictionary<string, WeaponMount>();
        book.IndexLookup = new List<INetworkDefinition>();
        Encyclopedia.WeaponLookup["bomb"] = Option("bomb");
        HardpointSet inner = Rail("bomb"), outer = Rail("bomb"), fighter = Rail("bomb");
        inner.name = "Inner Weapon Bays (Combined)";
        outer.name = "Outer weapon bays";
        fighter.name = "Combined Weapon Bays";
        Carrier("Darkreach", inner, outer);
        Carrier("Fighter1", fighter);
        Same("Without the Nemesis", NemesisRacks.AddOptions(book), 0);
        Encyclopedia.WeaponLookup["mpb_nemesis_x4"] = Option("AGM-111 Nemesis x4", 5f, "mpb_nemesis_x4", 4);
        Same("Racks added", NemesisRacks.AddOptions(book), 1);
        Same("Racks added twice", NemesisRacks.AddOptions(book), 0);
        Same("Racks, Darkreach", Keys(inner) + "|" + Keys(outer) + "|" + Keys(fighter), "bomb mpb_nemesis_x4|bomb|bomb");
    }

    // Building the F-16XL's stores needs Unity, so here they exist already. Only their place is worked out.
    static void GapChecks()
    {
        Vector3 seated = WeaponGaps.Seated(new Vector3(0f, -0.52f, 0.1f), new Vector3(0f, -0.5f, 0f), new Vector3(0.01f, -0.12f, 0f));
        Same("Real missile on a bare wing", $"{seated.x:0.00} {seated.y:0.00} {seated.z:0.00}", "0.01 -0.14 0.10");
        // A longer, thicker missile in a bay: its top stays below the roof, and it sits about the middle of the jet's own one.
        Vector3 hung = WeaponGaps.Hung(new Bounds(new Vector3(0f, -0.5f, 0.3f), new Vector3(0.4f, 0.4f, 4f)), new Vector3(0f, -0.5f, 0f),
            new Bounds(new Vector3(0.2f, -0.1f, 1f), new Vector3(0.2f, 0.2f, 3f)), false);
        Same("Real missile by its shape", $"{hung.x:0.00} {hung.y:0.00} {hung.z:0.00}", "0.20 -0.20 0.70");
        hung = WeaponGaps.Hung(new Bounds(new Vector3(0f, -0.5f, 0.3f), new Vector3(0.4f, 0.4f, 4f)), new Vector3(0f, -0.5f, 0f),
            new Bounds(new Vector3(0.2f, -0.1f, 1f), new Vector3(0.2f, 0.2f, 3f)), true);
        Same("Thick missile in a bay stays above the doors", $"{hung.x:0.00} {hung.y:0.00} {hung.z:0.00}", "0.20 0.00 0.70");
        Bounds[] twoBombs = { new Bounds(new Vector3(-0.2f, 0f, 1f), Vector3.one), new Bounds(new Vector3(0.2f, 0f, 1f), Vector3.one) };
        WeaponGaps.Spread(twoBombs, 0.55f);
        WeaponGaps.Spread(twoBombs, 0.3f);
        Same("Wide twoBombs side by side", string.Join(" ", twoBombs.Select(bomb => bomb.center.x.ToString("0.000"))), "-0.275 0.275");
        BerkutBay();
        Same("New keys", WeaponGaps.Stores.Select(store => store.Key).Distinct().Count(), WeaponGaps.Stores.Length);
        foreach (string aircraft in WeaponGaps.Stores.SelectMany(store => store.Aircraft).Concat(WeaponGaps.Shared.Select(gap => gap.Item1))
                     .Concat(WeaponGaps.Twins.SelectMany(twin => new[] { twin.Item1, twin.Item3 })).Concat(WeaponGaps.Fits.SelectMany(fit => fit.Item3)).Distinct().Concat(WeaponGaps.FirstLoadout.Keys))
            Same("Gap on a known aircraft, " + aircraft, UnitTables.Aircraft.Any(rule => rule.Key == aircraft), true);

        Encyclopedia.WeaponLookup = new Dictionary<string, WeaponMount>();
        book.IndexLookup = new List<INetworkDefinition>();
        const string sidewinder = "mpb_f16xl_aim9x", seat = "F16XL_S_AAM1_single", exocet = "RafaleM_S_AShM1_single";
        foreach (string key in new[] { seat, exocet, "tank" }) Encyclopedia.WeaponLookup[key] = Option(key);
        HardpointSet tip = Rail(seat), belly = Rail("tank"), centre = Rail("tank"), wing = Rail("tank");
        centre.name = "Centerline";
        Carrier("F16XL", tip, belly);
        Carrier("RafaleM_AC8", centre, wing);
        Same("Gaps without the Eroge pack", WeaponGaps.AddOptions(book), 1);
        Encyclopedia.WeaponLookup[sidewinder] = Option("AIM-9X", rack: sidewinder);
        Same("Gaps, F-16XL", WeaponGaps.AddOptions(book), 1);
        Same("Gaps filled twice", WeaponGaps.AddOptions(book), 0);

        // One store for several aircraft, and only on the stations that have the room: the Vortex's inner bays, not its outer ones.
        foreach (string key in new[] { "AAM3_triple_internal_compact", "AAM4_single_internal", "AAM4_double_internal_compact" }) Encyclopedia.WeaponLookup[key] = Option(key);
        Encyclopedia.WeaponLookup["mpb_bay_aam62"] = Option("AAM-62", rack: "mpb_bay_aam62");
        HardpointSet inside = Rail("AAM3_triple_internal_compact", "AAM4_single_internal"), outside = Rail("AAM4_single_internal"), lightning = Rail("AAM4_double_internal_compact");
        Carrier("SmallFighter1", inside, outside);
        Carrier("F35A_Vector2080", lightning);
        Same("AAM-62 for the FS-20 and the F-35A", WeaponGaps.AddOptions(book) + " " + string.Join(" ", new[] { inside, outside, lightning }.Select(one => one.weaponOptions.Count(mount => mount.jsonKey == "mpb_bay_aam62"))), "2 1 0 1");

        // The Mk.1 gets the Sabre, and its RAM-45D makes way for it, but only where the Sabre is there.
        const string ram = "pwmk1_RAM45D", sabre = "Aryx_Missile_AAM45_Single";
        var outer = new HardpointSet { name = "STDM Mount", weaponOptions = new List<WeaponMount> { Option("RAM-45D", rack: ram) } };
        AircraftDefinition wingman = Carrier("PWMK1", outer);
        var judges = (Settings)AccessTools.Field(typeof(Plugin), "settings").GetValue(null);
        Same("Mk.1 without the Sabre", WeaponGaps.AddOptions(book) + " " + new Loadouts(judges).Judge(outer, wingman).Hidden.Count, "0 0");
        Encyclopedia.WeaponLookup[sabre] = Option("AAM-45 Sabre", 5f, sabre);
        Same("Mk.1's Sabre", WeaponGaps.AddOptions(book), 1);
        Loadouts.Verdict stores = new Loadouts(judges).Judge(outer, wingman);
        Same("Mk.1's RAM-45D gives way", string.Join(" ", stores.Twin.Select(pair => pair.Key.jsonKey + ">" + pair.Value.jsonKey)) + " " + stores.Hidden.Count, ram + ">" + sabre + " 1");
        Same("Gaps", string.Join("|", new[] { tip, belly, centre, wing }.Select(Keys)), seat + " " + sidewinder + "|tank|tank " + exocet + "|tank");

        // A jet that the weapon pack doesn't know: its bays follow a twin's, its pylons follow the game's racks.
        foreach (WeaponMount mount in new[] { Option("AIM-120D", rack: "bay120"), Option("PL-15E", rack: "bay15"), Option("Scythe", rack: "scythe") }) Encyclopedia.WeaponLookup[mount.jsonKey] = mount;
        HardpointSet raptor = Rail("bay120", "bay15", "scythe"), widow = Rail("tank"), other = Rail("tank");
        raptor.name = widow.name = "Left Bay";
        other.name = "Internal Cannon";
        Carrier("Aryx_F22E_StrikeRaptor", raptor);
        Carrier("AC7_YF23_BlackWidowII", widow, other);
        Same("Real weapons for the YF-23", WeaponGaps.AddOptions(book) + " " + Keys(widow) + "|" + Keys(other), "1 tank bay120|tank");
        foreach (string key in new[] { "ARM1_single", "EWP_KH31P" }) Encyclopedia.WeaponLookup[key] = Option(key);
        HardpointSet armed = Rail("ARM1_single"), plain = Rail("tank");
        Carrier("PALA_KR44_Revenant", armed, plain);
        Same("Real weapons for the KR-44", WeaponGaps.AddOptions(book) + " " + Keys(armed) + "|" + Keys(plain), "1 ARM1_single EWP_KH31P|tank");
        Same("Real weapons twice", WeaponGaps.AddOptions(book), 0);

        // Names, and an old rack next to a newer one.
        WeaponMount oldBombs = Option("LEGACY: GPO-N (250kt) x60", 28f, "baanish_centurion_gpon250legacy_60", 60, true), bombs = Option("GPO-N (250kt) x16", 28f, "bombs", 16, true),
            oldMissiles = Option("LEGACY: AGM-99 x60", 1f, "baanish_centurion_agm99legacy_60", 60), genie = Option("AIR-2", 1f, "XFA33B_M_AIR2");
        book.weaponMounts.AddRange(new[] { oldBombs, bombs, oldMissiles, genie });
        Same("Racks renamed", WeaponGaps.ClearNames(book), 3);
        Same("Racks renamed twice", WeaponGaps.ClearNames(book), 0);
        CheckDescriptions();
        Same("Names", oldMissiles.mountName + "|" + genie.mountName, "AGM-99 x60|AIR-2 Genie");
        var ningbo = New<ShipDefinition>();
        ningbo.jsonKey = "Project956EM_DD";
        ningbo.unitName = "Type 956E Class Destroyer";
        book.ships.Add(ningbo);
        var blackout = New<AircraftDefinition>();
        blackout.jsonKey = "E9_Blackout";
        blackout.unitName = "E-9 Blackout";
        blackout.code = "E9";
        book.aircraft.Add(blackout);
        var radar = New<VehicleDefinition>();
        radar.jsonKey = "jp_lcv25_radar";
        radar.unitName = "LCV-25 Radar";
        book.vehicles.Add(radar);
        var gun = New<BuildingDefinition>(); // some gun emplacements are in the game's list of buildings
        gun.jsonKey = "Gunmaggedon_L40_AA";
        gun.unitName = "L-40";
        book.buildings.Add(gun);
        Same("Units renamed", UnitNames.Apply(book), 4);
        Same("Units renamed twice", UnitNames.Apply(book), 0);
        Same("Units' names", string.Join("|", ningbo.unitName, blackout.unitName, blackout.code, radar.unitName, gun.unitName), "Type 956EM Destroyer|E-9 Blackout|E-9|LCV25 Radar|L-40 AA Gun");
        book.buildings.Remove(gun);
        book.ships.Remove(ningbo);
        book.aircraft.Remove(blackout);
        book.vehicles.Remove(radar);

        // Skins made for the old name, the new name and another aircraft.
        var skua = New<AircraftDefinition>();
        skua.jsonKey = "UT_Skua";
        skua.unitName = "Skua MR-7";
        book.aircraft.Add(skua);
        UnitNames.Apply(book);
        UnitNames.Apply(book);
        UnitNames.Install(new Harmony("check.names"));
        Same("Skins that fit the Skua", string.Join("|", new[] { "Skua MR-7", "MR-7 Skua", "Rafale M", "" }.Select(made => new LiveryMetaData { Aircraft = made }.CheckAircraft(skua))), "True|True|False|False");
        Same("Skins that fit another aircraft", new LiveryMetaData { Aircraft = "Skua MR-7" }.CheckAircraft(blackout), false);
        book.aircraft.Remove(skua);
        var stratofortress = New<AircraftDefinition>();
        stratofortress.jsonKey = "B52J";
        stratofortress.unitName = "B-52J Stratofortress";
        stratofortress.WorkshopTag = "Alkyon AB-4";
        var dragon = New<AircraftDefinition>();
        dragon.jsonKey = "J20_NativeMinimum";
        dragon.unitName = "J-20A Weilong";
        dragon.WorkshopTag = "J-20A";
        book.aircraft.AddRange(new[] { stratofortress, dragon });
        Same("Borrowed tags", UnitNames.Apply(book) + " " + UnitNames.Apply(book), "1 0");
        Same("Skins that fit the B-52J", string.Join("|", new[] { "Alkyon AB-4", "B-52J Stratofortress" }.Select(made => new LiveryMetaData { Aircraft = made }.CheckAircraft(stratofortress))), "False|True");
        Same("Skins that fit the J-20", string.Join("|", new[] { "J-20A", "J-20B", "J-20B Weilong", "J-10" }.Select(made => new LiveryMetaData { Aircraft = made }.CheckAircraft(dragon))), "True|True|True|False");
        book.aircraft.Remove(stratofortress);
        book.aircraft.Remove(dragon);

        // The game's mission restrictions list aircraft by name, and two with one name break that list.
        Same("Names used twice", string.Join(", ", UnitTables.Names.GroupBy(name => name.Value).Where(same => same.Count() > 1).Select(same => same.Key)), "");
        Same("Names out of style", string.Join(", ", UnitTables.Names.Values.Where(name => name != name.Trim() || name.Contains("  ") || name.Contains("-class") || name.Contains(" class"))), "");
        foreach (var code in UnitTables.Codes)
            if (UnitTables.Names.TryGetValue(code.Key, out string full)) Same("Code starts the name, " + full, (full + " ").StartsWith(code.Value + " "), true);
        Same("Old racks", Offered(Station("baanish_centurion", new WeaponMount[0], oldBombs, bombs, oldMissiles)), "- bombs baanish_centurion_agm99legacy_60");

        WeaponMount darts = Option("M92 Kestrel  /  92× Dart II", rack: "darts");
        Same("Two spaces in a name", Offered(Station("Fighter1", new WeaponMount[0], darts)) + "|" + Offered(Station("NukeOps_Huntsmen", new WeaponMount[0], darts)), "-|- darts");
        WeaponMount depth = Option("B57 NDB (x1)", 2.8f, "b57", nuclear: true, weapon: "B57 NDB"), scythe = Option("AAM-29 Scythe", rack: "scythe");
        Same("Depth bomb, superplane", Offered(Station("XFA27_Scarface", new WeaponMount[0], depth, scythe)), "- scythe");
        Same("Depth bomb, Darkreach", Offered(Station("Darkreach", new WeaponMount[0], depth, scythe)), "- b57 scythe");

        // The J-36 gets its first loadout once its bays are filled, and keeps one that it has.
        WeaponMount far = Option("PL-15E x2", rack: "far", ammo: 2, weapon: "PL-15E"), near = Option("PL-10", rack: "near");
        HardpointSet main = Rail(), side = Rail(), pylon = Rail("tank");
        main.name = "Left main bay"; side.name = "Left side bay"; pylon.name = "Left inner wing";
        AircraftDefinition yulong = Carrier("Eroge_J36_Yulong", main, side, pylon);
        AircraftParameters shared = yulong.aircraftParameters;
        yulong.aircraftParameters = New<AircraftParameters>();
        yulong.aircraftParameters.DefaultPlayerLoadout = new NuclearOption.SavedMission.Loadout();
        Same("J-36 with empty bays", WeaponGaps.FillLoadouts(book).Count, 0);
        main.weaponOptions.Add(far);
        side.weaponOptions.Add(near);
        Same("J-36 armed", WeaponGaps.FillLoadouts(book).Count, 1);
        Same("J-36 first loadout", string.Join(" ", yulong.aircraftParameters.DefaultPlayerLoadout.mounts.Select(mount => mount.WeaponMount != null ? mount.WeaponMount.jsonKey : "-")), "far near -");
        Same("J-36 armed twice", WeaponGaps.FillLoadouts(book).Count, 0);
        yulong.aircraftParameters = shared;
    }

    static LoadoutPlanner.Option Store(string weapon, int rounds, float cost, float mass, LoadoutPlanner.Sort sort = LoadoutPlanner.Sort.Weapon)
    {
        return new LoadoutPlanner.Option { Key = weapon + " x" + rounds, Weapon = weapon, Rack = weapon, Rounds = rounds, Cost = cost, Mass = mass, Sort = sort };
    }

    static LoadoutPlanner.Station Place(string name, int points, int[] blocks, params LoadoutPlanner.Option[] options)
    {
        return new LoadoutPlanner.Station { Name = name, Points = points, Blocks = blocks, Options = options };
    }

    static string Planned(LoadoutPlanner.Craft craft, string wanted)
    {
        return string.Join("; ", LoadoutPlanner.All(craft, wanted).Select(plan => plan.Job + ": " + string.Join(", ", plan.Racks.Select(rack => rack == null ? "-" : rack.Key))));
    }

    static void ReadyChecks()
    {
        // No aircraft without a line, so that a new one can't be forgotten, and no line that asks for an unknown job.
        foreach (AircraftRule rule in UnitTables.Aircraft) Same("Ready-made loadouts of " + rule.Name, UnitTables.Wanted.ContainsKey(rule.Key), true);
        foreach (KeyValuePair<string, string> line in UnitTables.Wanted)
        {
            string[] jobs = line.Value.Split(';').Select(job => job.Split(':')[0].Trim()).ToArray();
            Same("Jobs of " + line.Key, jobs.All(LoadoutPlanner.JobNames.Contains) && jobs.Distinct().Count() == jobs.Length && jobs.Length <= 6, true);
            foreach (string kind in line.Value.Split(';', ':', '|', '/').Select(part => part.Trim()).Where(part => part.StartsWith("@")))
                Same("Weapons of " + line.Key, LoadoutPlanner.Kinds.ContainsKey(kind.Substring(1)), true);
        }

        LoadoutPlanner.Option short1 = Store("MMR-S3", 1, 0.4f, 100f), scythe = Store("AAM-29 Scythe", 1, 0.9f, 160f), scythes = Store("AAM-29 Scythe", 2, 1.8f, 350f),
            many = Store("AAM-29 Scythe", 4, 3.6f, 700f), bombs = Store("PAB-250LR", 2, 0.2f, 500f), real = Store("AIM-120D", 2, 2.6f, 330f), tank = Store("Drop Tank", 1, 0f, 900f, LoadoutPlanner.Sort.Other);
        var jet = new LoadoutPlanner.Craft
        {
            Price = 60f,
            Stations = new[]
            {
                Place("Internal Cannon", 1, new int[0], Store("20mm", 1, 0f, 200f, LoadoutPlanner.Sort.Gun)), Place("Inner Wing Pylons", 2, new int[0], tank, bombs, scythe, scythes, many),
                Place("Middle Wing Pylons", 2, new int[0], tank, bombs, scythe, scythes, real), Place("Wingtips", 2, new int[0], short1)
            }
        };
        Same("Mixed load", Planned(jet, "Multirole"), "Multirole: 20mm x1, PAB-250LR x2, AAM-29 Scythe x2, MMR-S3 x1");
        Same("Same loadout once, and no weapon for the job", Planned(jet, "Air to air; Long range; Anti-ship"), "Air to air: 20mm x1, AAM-29 Scythe x2, AAM-29 Scythe x2, MMR-S3 x1");
        Same("Named weapon", Planned(jet, "Long range: AIM-120D/@Medium"), "Long range: 20mm x1, AAM-29 Scythe x2, AIM-120D x2, MMR-S3 x1");
        LoadoutPlanner.Option sabres = Store("AAM-45 Sabre", 2, 10f, 800f), scimitars = Store("AAM-36 Scimitar", 3, 6.3f, 600f), smart = Store("PAB-250LR", 3, 0.3f, 810f);
        var interceptor = new LoadoutPlanner.Craft
        {
            Price = 450f, Own = LoadoutPlanner.OwnOf(UnitTables.Own["BS_Nightjar"]),
            Stations = new[]
            {
                Place("Forward Weapon Bay", 1, new int[0], sabres, scimitars, smart, Store("PAB-3000LR", 1, 0.7f, 3000f), Store("PGM-400LR", 1, 0.5f, 500f)),
                Place("Rear Weapon Bay", 1, new int[0], sabres, scimitars, smart, Store("PGM-400LR", 1, 0.5f, 500f), Store("ASM-9A Mjolnir", 1, 18f, 2120f)),
                Place("Side Weapon Bays", 2, new int[0], Store("IRM-S2", 1, 0.2f, 90f))
            }
        };
        Same("XF-72", Planned(interceptor, UnitTables.Wanted["BS_Nightjar"]), "Long range: AAM-45 Sabre x2, AAM-45 Sabre x2, IRM-S2 x1; Strike: PAB-250LR x3, PAB-250LR x3, IRM-S2 x1; "
            + "Bombing: PAB-3000LR x1, PGM-400LR x1, IRM-S2 x1; Anti-satellite: AAM-45 Sabre x2, ASM-9A Mjolnir x1, IRM-S2 x1; Air to air: AAM-36 Scimitar x3, AAM-36 Scimitar x3, IRM-S2 x1");
        jet.Real = true;
        Same("Real jet", Planned(jet, "Air to air"), "Air to air: 20mm x1, AAM-29 Scythe x2, AIM-120D x2, MMR-S3 x1");
        jet.Real = false;
        jet.Price = 16f; // 4 million for weapons
        Same("Cheap jet's weapons cost at most a quarter of it", LoadoutPlanner.All(jet, "Air to air")[0].Cost <= 4f, true);
        jet.Price = 60f;
        jet.Payload = 2200f;
        Same("Heavy load lowered", LoadoutPlanner.All(jet, "Strike")[0].Mass <= 2200f, true);

        LoadoutPlanner.Option six = Store("PAB-250", 6, 0.1f, 1500f), twenty = Store("PAB-250", 20, 0.3f, 5000f);
        var bomber = new LoadoutPlanner.Craft
        {
            Price = 200f, Heavy = true,
            Stations = new[] { Place("Forward Bay", 1, new int[0], six), Place("Rear Bay", 1, new int[0], six), Place("Combined Bay", 1, new[] { 0, 1 }, twenty) }
        };
        Same("Bigger bay", Planned(bomber, "Bombing"), "Bombing: -, -, PAB-250 x20");
        bomber.Stations[2].Options = new[] { six };
        Same("Two small bays", Planned(bomber, "Bombing"), "Bombing: PAB-250 x6, PAB-250 x6, -");

        // A stealth load leaves everything outside empty, even a pylon that also takes fuel tanks or jammers.
        var hidden = new LoadoutPlanner.Craft
        {
            Price = 140f,
            Stations = new[]
            {
                Place("Internal Cannon", 1, new int[0], Store("20mm", 1, 0f, 200f, LoadoutPlanner.Sort.Gun)), Place("Internal Weapon Bays", 2, new int[0], scythes), Place("Heater Bays", 2, new int[0], short1),
                Place("Wing Pylons", 2, new int[0], tank, scythes, bombs), Place("Wingtip Pylons", 2, new int[0], short1, Store("Special Flare Pod", 1, 0f, 50f, LoadoutPlanner.Sort.Flares)),
                Place("Centreline Pylon", 1, new int[0], Store("ECM Pod", 1, 0f, 200f, LoadoutPlanner.Sort.Jammer))
            }
        };
        // A slow drone: two inner and two outer pylons, and rockets for a short runway that no loadout needs.
        LoadoutPlanner.Option mantisEyes = Store("Eyeball Mk.II", 2, 0.1f, 100f), mantisHeavy = Store("AGM-68", 1, 0.3f, 300f), mantisLight = Store("AGM-48", 2, 0.2f, 100f),
            mantisSmall = Store("PAB-125", 2, 0.05f, 250f), mantisBig = Store("PAB-250", 2, 0.1f, 500f), mantisSelf = Store("IRM-S1", 2, 0.1f, 40f);
        var mantis = new LoadoutPlanner.Craft { Price = 16f, Payload = 1900f, Stations = new[] { Place("Inner wings", 2, new int[0], mantisLight, mantisHeavy, mantisEyes, mantisBig), Place("Outer wings", 2, new int[0], mantisLight, mantisEyes, mantisSelf, mantisSmall) } };
        Same("MQ-53", Planned(mantis, UnitTables.Wanted["MQ53Mantis"]), "Close support: AGM-68 x1, IRM-S1 x2; Bombing: PAB-250 x2, PAB-125 x2; Recon: Eyeball Mk.II x2, IRM-S1 x2");
        Same("No reconnaissance without an Eyeball", Planned(jet, "Recon"), "");
        Same("Stealth", Planned(hidden, "Stealth"), "Stealth: 20mm x1, AAM-29 Scythe x2, MMR-S3 x1, -, -, -");

        // The C-31F's tanker gear: tanks in the three holds, a boom at the tail and a pod under each wing. Its guns stay at home.
        LoadoutPlanner.Option gun31 = Store("30mm Rotary Cannon", 1200, 1f, 2000f, LoadoutPlanner.Sort.Gun), tank31 = Store("Transfer tank 32 t", 0, 2f, 34000f), pod31 = Store("Refueling pod", 0, 2f, 1200f);
        var tanker = new LoadoutPlanner.Craft
        {
            Price = 500f, Heavy = true, Payload = 200000f,
            Stations = new[]
            {
                Place("Front", 1, new int[0], gun31, tank31), Place("Middle", 1, new int[0], gun31, tank31), Place("Rear", 1, new int[0], gun31, tank31),
                Place("Tailgate", 1, new int[0], gun31, Store("Tanker Dual tail", 0, 2f, 1200f)), Place("Roof", 2, new int[0], gun31), Place("Cargo Bay", 1, new int[0]), Place("Lower Deck", 1, new int[0]),
                Place("Wing L", 1, new int[0], pod31), Place("Wing R", 1, new int[0], pod31)
            }
        };
        string refuel = UnitTables.Wanted["C31F_Transport"].Split(';').Single(job => job.Contains("Refuelling"));
        Same("C-31F as a tanker", Planned(tanker, refuel), "Refuelling: Transfer tank 32 t x0, Transfer tank 32 t x0, Transfer tank 32 t x0, Tanker Dual tail x0, 30mm Rotary Cannon x1200, -, -, Refueling pod x0, Refueling pod x0");

        // The AC-75 takes the guns its line names, not the first of each bay.
        Func<string, int, float, LoadoutPlanner.Option> bayGun = (name, rounds, mass) => Store(name, rounds, 1f, mass, LoadoutPlanner.Sort.Gun);
        var gunship = new LoadoutPlanner.Craft
        {
            Price = 352f, Heavy = true, Payload = 90000f,
            Stations = new[]
            {
                Place("Gun Bay / Fwd", 1, new int[0], bayGun("20 mm Rotary", 4500, 1765f), bayGun("25 mm Autocannon", 3000, 1750f), bayGun("30 mm Rotary", 2700, 1900f)),
                Place("Gun Bay / Aft", 1, new int[0], bayGun("155 mm Railgun", 72, 9900f), bayGun("120 mm Howitzer", 120, 6510f)),
                Place("Dorsal Mount", 1, new int[0], Store("AESA Radar", 1, 45f, 2000f, LoadoutPlanner.Sort.Radar))
            }
        };
        Same("AC-75's guns", Planned(gunship, UnitTables.Wanted["JP_AC75"]).Split(';')[0], "Gunship: 30 mm Rotary x2700, 120 mm Howitzer x120, AESA Radar x1");
        // Since Mercator 0.1.5.3 it also has two retractable guns below, each on a station of its own.
        gunship.Stations = gunship.Stations.Concat(new[] { Place("Lower / Fwd", 1, new int[0], bayGun("30 mm ventral", 9000, 5000f)), Place("Lower / Aft", 1, new int[0], bayGun("57 mm ventral", 720, 5000f)) }).ToArray();
        Same("AC-75's lower guns", Planned(gunship, UnitTables.Wanted["JP_AC75"]).Split(';')[0], "Gunship: 30 mm Rotary x2700, 120 mm Howitzer x120, AESA Radar x1, 30 mm ventral x9000, 57 mm ventral x720");

        // The B-75 fits its load to its weight and price, and never takes the smallest bombs only because most of them fit.
        Func<string, int, float, float, LoadoutPlanner.Option> rack75 = (name, rounds, cost, mass) => Store(name, rounds, rounds * cost, rounds * mass);
        Func<string, bool, LoadoutPlanner.Station> bay75 = (name, front) => Place(name, 1, new int[0],
            rack75("PAB-250", front ? 144 : 180, 0.015f, 250f), rack75("PAB-250LR", front ? 108 : 144, 0.105f, 270f), rack75("GPO-500", front ? 48 : 72, 0.02f, 500f),
            rack75("PAB-125", front ? 360 : 468, 0.01f, 125f), rack75("PAB-250", 36, 0.015f, 250f), rack75("GPO-500", 16, 0.02f, 500f), rack75("PAB-80LR", front ? 288 : 396, 0.06f, 125f),
            rack75("ALM-C450", front ? 18 : 24, 1.5f, 900f), rack75("AGM-68", front ? 60 : 72, 0.12f, 250f), rack75("AShM-300", front ? 16 : 20, 2f, 600f));
        Func<float, string> b75 = payload => Planned(new LoadoutPlanner.Craft { Price = 420f, Heavy = true, Payload = payload, Stations = new[]
        {
            bay75("Fwd Left Bay", true), bay75("Fwd Right Bay", true), bay75("Aft Left Bay", false), bay75("Aft Right Bay", false),
            Place("Dorsal Mount", 1, new int[0], Store("AESA Radar", 1, 45f, 2000f, LoadoutPlanner.Sort.Radar))
        } }, UnitTables.Wanted["JP_B75"]);
        Same("B-75, room for 90 t", b75(90000f), "Bombing: GPO-500 x48, GPO-500 x48, GPO-500 x16, GPO-500 x16, AESA Radar x1; "
            + "Cruise missiles: ALM-C450 x18, ALM-C450 x18, -, -, AESA Radar x1; Strike: AGM-68 x60, AGM-68 x60, AGM-68 x72, AGM-68 x72, AESA Radar x1");
        Same("B-75, room for 200 t", b75(200000f).Split(';')[0], "Bombing: GPO-500 x48, GPO-500 x48, GPO-500 x72, GPO-500 x72, AESA Radar x1");

        // A loadout carries what its name says. Glide bombs are no cruise missiles, even where a bay offers nothing else.
        LoadoutPlanner.Option cruise = Store("ALM-C450", 30, 45f, 27000f), glide = Store("PAB-250LR", 200, 15f, 50000f), radar = Store("Kh-31P", 1, 0.7f, 600f);
        var carrier = new LoadoutPlanner.Craft
        {
            Price = 450f, Heavy = true,
            Stations = new[] { Place("Forward Bay", 1, new int[0], glide), Place("Middle Bay", 1, new int[0], cruise, glide), Place("Rear Bay", 1, new int[0], cruise, glide) }
        };
        Same("Cruise missiles, no glide bombs", Planned(carrier, "Cruise missiles"), "Cruise missiles: -, ALM-C450 x30, ALM-C450 x30");
        var hunterOfRadars = new LoadoutPlanner.Craft
        {
            Price = 90f,
            Stations = new[] { Place("Fuselage Pylons", 2, new int[0], many), Place("Wing Pylons", 2, new int[0], radar), Place("Wingtips", 2, new int[0], short1) }
        };
        Same("SEAD with few air to air missiles", Planned(hunterOfRadars, "SEAD"), "SEAD: -, Kh-31P x1, MMR-S3 x1");
        foreach (var promise in LoadoutPlanner.Promised)
            foreach (string kind in promise.Value.Split('|'))
                Same(promise.Key + " promises " + kind, LoadoutPlanner.Kinds.ContainsKey(kind), true);

        // Weapons of the aircraft's own mod come first, others where a station has none of them.
        LoadoutPlanner.Option special = Store("Darkfire", 1, 5f, 500f), dart = Store("AAM-I", 1, 0.9f, 100f);
        var super = new LoadoutPlanner.Craft
        {
            Price = 425f, Own = LoadoutPlanner.OwnOf("Short: AAM-I; Medium: AAM-I; Long: Darkfire"),
            Stations = new[] { Place("Inner Wing Pylons", 2, new int[0], many, scythes, special, dart), Place("Outer Wing Pylons", 2, new int[0], short1, dart), Place("Side Rails", 2, new int[0], short1) }
        };
        Same("Own weapons", Planned(super, "Long range; Air to air"), "Long range: Darkfire x1, AAM-I x1, MMR-S3 x1; Air to air: AAM-I x1, AAM-I x1, MMR-S3 x1");
        foreach (var line in UnitTables.Own)
        {
            Same("Own weapons of " + line.Key, UnitTables.Wanted.ContainsKey(line.Key) && LoadoutPlanner.OwnOf(line.Value).Keys.All(LoadoutPlanner.Kinds.ContainsKey), true);
            foreach (string name in LoadoutPlanner.OwnOf(line.Value).Values.SelectMany(names => names))
                Same("Ready-made loadouts know " + name, LoadoutPlanner.Knows(name), true);
        }

        // A radar plane's roof radar comes first even beside a gun, troops need troops, and dear guns make room for drones.
        LoadoutPlanner.Option roof = Store("AWACS Radar", 1, 0f, 900f, LoadoutPlanner.Sort.Radar), gun = Store("30mm", 1, 2f, 900f, LoadoutPlanner.Sort.Gun),
            laser = Store("1.1MW Laser", 1, 80f, 900f, LoadoutPlanner.Sort.Laser), drone = Store("Q-4D (Strike)", 1, 18f, 5000f), torpedo = Store("LT-324", 6, 6f, 1800f),
            buoys = Store("SB-Hunt", 25, 0.1f, 400f), rockets = Store("AGR-24 Kingpin", 12, 0.4f, 300f), squad = Store("Troops", 8, 0f, 800f, LoadoutPlanner.Sort.Cargo),
            full = Store("Supplies", 4, 1f, 20000f, LoadoutPlanner.Sort.Cargo), half = Store("Supplies", 2, 0.5f, 9000f, LoadoutPlanner.Sort.Cargo);
        var giant = new LoadoutPlanner.Craft
        {
            Price = 300f, Heavy = true, Payload = 15000f,
            Stations = new[] { Place("Roof", 1, new int[0], gun, roof), Place("Lower Deck", 1, new int[0], laser), Place("Rear", 1, new int[0], drone), Place("Cargo Bay", 1, new int[0], full, half) }
        };
        Same("AWACS", Planned(giant, "AWACS"), "AWACS: AWACS Radar x1, -, -, -");
        Same("Drones without the dear laser", Planned(giant, "Drones"), "Drones: AWACS Radar x1, -, Q-4D (Strike) x1, -");
        // The C-75 with the Mothership mod: its drones come back, so six of them may cost more than bombs would, but the dear radar goes.
        Func<string, float, LoadoutPlanner.Option> hammerhead = (name, cost) => Store("Q-4D (" + name + ")", 1, cost, 5000f);
        LoadoutPlanner.Option[] classes = { hammerhead("Strike", 20f), hammerhead("Guardian", 20f), hammerhead("Interceptor", 23f) };
        var mothership = new LoadoutPlanner.Craft
        {
            Price = 280f, Heavy = true, TakesDronesBack = true,
            Stations = new[]
            {
                Place("Cargo Bay", 1, new int[0], full), Place("Forward Drop Bays", 2, new int[0], classes.Append(Store("GX-5 Power Module", 1, 1f, 1000f)).ToArray()), Place("Rear Drop Bays", 2, new int[0], classes),
                Place("Nose Mount", 1, new int[0], Store("laser_CargoJet1", 1, 2.5f, 1300f, LoadoutPlanner.Sort.Laser)), Place("Dorsal Mount", 1, new int[0], Store("Radar_CJ1", 1, 45f, 18600f, LoadoutPlanner.Sort.Radar)),
                Place("Left Wingtip Stealth Pod", 1, new int[0], classes), Place("Right Wingtip Stealth Pod", 1, new int[0], classes), Place("Left Inner Stealth Pod", 1, new int[0], classes), Place("Right Inner Stealth Pod", 1, new int[0], classes)
            }
        };
        string drones = UnitTables.Wanted["CargoJet1"].Split(';').Single(job => job.Trim().StartsWith("Drones"));
        Same("Mothership", Planned(mothership, drones), "Drones: -, GX-5 Power Module x1, Q-4D (Strike) x1, laser_CargoJet1 x1, -, Q-4D (Interceptor) x1, Q-4D (Interceptor) x1, Q-4D (Guardian) x1, Q-4D (Guardian) x1");
        mothership.TakesDronesBack = false;
        Same("Fewer drones that are lost", LoadoutPlanner.All(mothership, drones).Single().Cost <= LoadoutPlanner.Budget(280f, true), true);
        Same("Cargo that the aircraft can lift", Planned(giant, "Supplies"), "Supplies: AWACS Radar x1, -, -, Supplies x2");
        var hunter = new LoadoutPlanner.Craft { Price = 170f, Stations = new[] { Place("Weapon Bay", 1, new int[0], torpedo, scythe), Place("Sonobuoy chutes", 1, new int[0], buoys) } };
        Same("Submarine hunt", Planned(hunter, "Submarine hunt"), "Submarine hunt: LT-324 x6, SB-Hunt x25");
        var helicopter = new LoadoutPlanner.Craft { Price = 30f, Stations = new[] { Place("Cargo Bay", 1, new int[0], squad), Place("Fuselage Pylon", 2, new int[0], rockets) } };
        Same("Troops", Planned(helicopter, "Troops"), "Troops: Troops x8, AGR-24 Kingpin x12");
        helicopter.Payload = 1000f;
        Same("Rockets make room for troops", Planned(helicopter, "Troops"), "Troops: Troops x8, -");
        helicopter.Payload = 700f;
        Same("No troops too heavy to lift", Planned(helicopter, "Troops"), "");
        helicopter.Payload = 0f;
        helicopter.Stations = helicopter.Stations.Skip(1).ToArray();
        Same("No troops without a cabin", Planned(helicopter, "Troops"), "");

        // The Poacher keeps guided missiles in its front bays only.
        foreach (var bay in new[] { ("Bay Front Left", "agm14 irms1"), ("Bay Rear Left", "irms1") })
        {
            WeaponMount agm = Option("AGM-14 x10", rack: "agm14", weapon: "AGM-14"), infrared = Option("IRM-S1 x8", rack: "irms1", weapon: "IRM-S1");
            HardpointSet side = Station("ms17poacher", new[] { agm }, agm, infrared);
            side.name = bay.Item1;
            Same("Poacher " + bay.Item1, Offered(side), "- " + bay.Item2);
        }

        // The F-4E's mod changes racks of other aircraft. Those go back, its own new ones stay.
        WeaponMount cannon = Option("20mm Cannon", missile: false), six125 = Option("PAB-125 x6", ammo: 6), jammer = Option("Jammer", missile: false);
        six125.emptyCost = 0.02f;
        var before = new[] { cannon, six125 }.ToDictionary(mount => mount, mount => (mount.tailHook, mount.emptyCost));
        cannon.tailHook = jammer.tailHook = true;
        six125.emptyCost = 3.9f;
        Same("Racks put back", Phantom.PutBack(before), 2);
        Same("As they were", (cannon.tailHook, six125.emptyCost, jammer.tailHook), (false, 0.02f, true));
        Same("Nothing left to put back", Phantom.PutBack(before), 0);

        // A Phantom as its mod builds it: the chin gun beside a jammer that counts as a hook, missiles in the belly.

        // Cargo planes load boxes of cruise missiles through the cargo hold, within the same quarter of their price.
        Func<int, LoadoutPlanner.Option> Boxes = count => Store("Rapid Dragon", count, count * 13.5f, count * 10089f, LoadoutPlanner.Sort.Cargo);
        foreach (var plane in new[] { ("CargoJet1", 280f, "Rapid Dragon x5"), ("Aryx_CargoPlane1", 185f, "Rapid Dragon x3"), ("jp_superheavy_ground_test", 380f, "Rapid Dragon x5"), ("C31F_Transport", 500f, "Rapid Dragon x5") })
        {
            var transport = new LoadoutPlanner.Craft { Price = plane.Item2, Heavy = true, Stations = new[] { Place("Cargo Bay", 1, new int[0], full, plane.Item2 < 200f ? Boxes(3) : Boxes(5), Boxes(2)) } };
            Same("Rapid Dragon, " + plane.Item1, string.Join("; ", LoadoutPlanner.All(transport, UnitTables.Wanted[plane.Item1]).Where(plan => plan.Job == "Cruise missiles").Select(plan => string.Join(", ", plan.Racks.Select(rack => rack == null ? "-" : rack.Key)))), plane.Item3);
        }
        // A dear radar makes room for cargo, but stays for other jobs.
        var dish = Store("Radar_CJ1", 1, 45f, 18600f, LoadoutPlanner.Sort.Radar);
        var freighter = new LoadoutPlanner.Craft { Price = 280f, Heavy = true, Stations = new[] { Place("Cargo Bay", 1, new int[0], full, Boxes(5), Boxes(3), Boxes(1)), Place("Nose Mount", 1, new int[0], Store("laser_CargoJet1", 1, 2.5f, 1300f, LoadoutPlanner.Sort.Laser)), Place("Dorsal Mount", 1, new int[0], dish) } };
        Same("No radar beside the pallets", Planned(freighter, "Cruise missiles: Rapid Dragon"), "Cruise missiles: Rapid Dragon x5, laser_CargoJet1 x1, -");
        Same("The radar stays for AWACS", Planned(freighter, "AWACS").Contains("Radar_CJ1"), true);
        var bare = new LoadoutPlanner.Craft { Price = 280f, Heavy = true, Stations = new[] { Place("Cargo Bay", 1, new int[0], full) } };
        Same("No Rapid Dragon, no such loadout", LoadoutPlanner.All(bare, UnitTables.Wanted["CargoJet1"]).Count(plan => plan.Job == "Cruise missiles"), 0);

        LoadoutPlanner.Option sparrow = Store("AIM-7M", 1, 0.395f, 231f), sidewinder = Store("AIM-9M", 1, 0.15f, 84f), napalm3 = Store("BLU-27/B Napalm", 3, 0.49f, 795f), napalm6 = Store("BLU-27/B Napalm", 6, 0.93f, 1620f),
            paveway = Store("GBU-12 Paveway II", 2, 0.21f, 454f), harm = Store("AGM-88C HARM", 1, 1.255f, 363f), iron = Store("PAB-250", 3, 0.045f, 750f), scythe1 = Store("AAM-29 Scythe", 1, 0.89f, 160f);
        var phantom = new LoadoutPlanner.Craft
        {
            Price = 22f, Real = true, Payload = 10000f, Own = LoadoutPlanner.OwnOf(UnitTables.Own[Phantom.Key]),
            Stations = new[]
            {
                Place("Chin Bay (Vulcan / F-4G Jammer)", 1, new int[0], Store("20mm", 750, 0f, 200f, LoadoutPlanner.Sort.Gun), Store("AN/APR-38", 1, 2.5f, 260f, LoadoutPlanner.Sort.Hook)),
                Place("Fwd Sparrow Belly Recesses", 2, new int[0], scythe1, sparrow), Place("Aft Sparrow Belly Recesses", 2, new int[0], scythe1, sparrow),
                Place("Centerline Belly Pylon", 1, new int[0], iron, napalm3, napalm6, paveway), Place("Inner Wing Pylons", 2, new int[0], iron, napalm3, paveway, harm),
                Place("Heater Pylons", 4, new int[0], sidewinder), Place("Outer Wing Pylons", 2, new int[0], iron, napalm3, napalm6, paveway)
            }
        };
        foreach (LoadoutPlanner.Plan plan in LoadoutPlanner.All(phantom, UnitTables.Wanted[Phantom.Key])) Console.WriteLine($"  F-4E {plan.Job}: {string.Join(", ", plan.Racks.Select(rack => rack == null ? "-" : rack.Weapon + " x" + rack.Rounds))}, {plan.Cost:0.0}M, {plan.Mass:0} kg");
        Same("F-4E as in reality", Planned(phantom, "Air to air: AIM-7M"), "Air to air: 20mm x750, AIM-7M x1, AIM-7M x1, -, -, AIM-9M x1, -");
        Same("F-4E loadouts", LoadoutPlanner.All(phantom, UnitTables.Wanted[Phantom.Key]).Count, 4);

        // The Mk.1 has one weapon for each station, and both of its big ones belong in its first loadout. Never the nuclear bomb.
        // The FR-88's micromissiles have a station of their own, which every one of its loadouts fills.
        var peregrine = new LoadoutPlanner.Craft
        {
            Price = 450f, Own = LoadoutPlanner.OwnOf(UnitTables.Own["MY_FR88_Peregrine"]),
            Stations = new[]
            {
                Place("Whole Bay", 1, new int[0], Store("AIM-X Stratos", 8, 8f, 1600f), Store("AGM-X Maul-250", 12, 3f, 3000f), Store("AShM-X Sea Wraith", 6, 12f, 4200f)),
                Place("Micromissiles", 1, new int[0], Store("Micromissile", 32, 3.2f, 384f))
            }
        };
        Same("Micromissiles in every loadout", Planned(peregrine, "Air to air; Strike; Anti-ship"),
            "Air to air: AIM-X Stratos x8, Micromissile x32; Strike: AGM-X Maul-250 x12, Micromissile x32; Anti-ship: AShM-X Sea Wraith x6, Micromissile x32");
        var wingman = new LoadoutPlanner.Craft
        {
            Price = 500f, Stations = new[]
            {
                Place("HGP Mount", 1, new int[0], Store("27mm Cannon", 540, 0f, 278f, LoadoutPlanner.Sort.Gun)), Place("RG Mount", 1, new int[0], Store("Cordium Railgun", 6, 36f, 1860f)),
                Place("BML Mount", 1, new int[0], Store("BML-U Burst Missile Launcher", 4, 10f, 1280f)), Place("STDM Mount", 2, new int[0], Store("EUFB (250kt)", 1, 28f, 400f), Store("AAM-45 Sabre", 1, 5f, 400f))
            }
        };
        Same("Mk.1 loadout", Planned(wingman, UnitTables.Wanted["PWMK1"]), "Multirole: 27mm Cannon x540, Cordium Railgun x6, BML-U Burst Missile Launcher x4, AAM-45 Sabre x1");

        // A fuel tank or tail hook is a rack without any weapon.
        var empty = New<WeaponMount>();
        empty.jsonKey = "tank";
        empty.mountName = "Fuel Tank";
        // In the game's own classes: the first loadout becomes the default, a transport keeps its cargo, nothing nuclear.
        AircraftDefinition revoker = Carrier("Fighter1", Named("Inner Pylons", Option("GPO-N (1.5kt)", 28f, "nuke", nuclear: true), Option("AAM-29 Scythe", 0.9f, "scythe"), empty), Named("Wingtips", Option("MMR-S3", 0.4f, "short")));
        revoker.aircraftParameters = New<AircraftParameters>();
        var theirs = new NuclearOption.SavedMission.Loadout();
        revoker.aircraftParameters.DefaultPlayerLoadout = theirs;
        StandardLoadout[] ready = ReadyLoadouts.For(revoker);
        Same("Ready-made in the game", string.Join("; ", ready.Select(entry => entry.Name + ": " + string.Join(" ", entry.loadout.mounts.Select(mount => mount.WeaponMount.jsonKey)))), "Multirole: scythe short");
        Same("Asked twice", ReferenceEquals(ready, ReadyLoadouts.For(revoker)), true);
        ReadyLoadouts.SetDefaults(book);
        Same("New default", ReferenceEquals(revoker.aircraftParameters.DefaultPlayerLoadout, ready[0].loadout), true);
        // Copying the aircraft, as mods do for theirs, keeps a loadout's saved fields only. The KR-44 needs them filled.
        AccessTools.Field(typeof(NuclearOption.SavedMission.Loadout), "runtimeMounts").SetValue(ready[0].loadout, null);
        Same("Default in a copy", string.Join(" ", ready[0].loadout.mounts.Select(mount => mount.WeaponMount.jsonKey)), "scythe short");
        Same("Their default is remembered", ReferenceEquals(ReadyLoadouts.OwnDefault(revoker.aircraftParameters), theirs), true);
        Same("Unknown aircraft", ReadyLoadouts.For(null).Length, 0);
        // The Bastion's prefab lists a store of weapons as its last station, which the hangar and the aircraft in flight don't have.
        AircraftDefinition bastion = Carrier("jp_bg280_bomber", Named("Forward Bay", Option("PAB-250LR", 0.1f, "bay", 20)), Named("SHGT_ArmamentCatalog", Option("PAB-250LR", 0.1f, "stored", 1)));
        Same("The Bastion has loadouts", ReadyLoadouts.For(bastion).Length > 0, true);

        // Never over the maximum takeoff weight: 10 t empty by its parts, whatever its data say, 16 t at most, 4 t of fuel.
        WeaponMount one = Option("PAB-250LR", 0.1f, "one", 1), two = Option("PAB-250LR", 0.1f, "two", 2), four = Option("PAB-250LR", 0.1f, "four", 4);
        one.mass = 700f; one.info.massPerRound = 700f;
        two.mass = four.mass = 700f; two.info.massPerRound = four.info.massPerRound = 700f; // the rack's own figure forgot the other bombs
        AircraftDefinition heavy = Carrier("SmallFighter1", Named("Left Pylon", one, two, four), Named("Right Pylon", one, two, four));
        heavy.aircraftInfo = new AircraftInfo { emptyWeight = 5000f, maxWeight = 16000f };
        heavy.aircraftParameters = New<AircraftParameters>();
        heavy.aircraftParameters.DefaultFuelLevel = 1f;
        UnitPart body = New<UnitPart>(), wing = New<UnitPart>();
        body.mass = 8000f;
        wing.mass = 2000f;
        var tanks = New<FuelTank>();
        AccessTools.Field(typeof(FuelTank), "fuelCapacity").SetValue(tanks, 4000f);
        parts[heavy.unitPrefab] = parts[heavy.unitPrefab].Concat(new object[] { body, wing, tanks }).ToArray();
        StandardLoadout[] light = ReadyLoadouts.For(heavy);
        Same("Heavy jet has loadouts", light.Length > 0, true);
        foreach (StandardLoadout entry in light)
            Same("Takeoff weight with " + entry.Name, 10000f + 4000f * entry.FuelRatio + entry.loadout.mounts.Sum(mount => mount.WeaponMount == null ? 0f : 700f * mount.WeaponMount.ammo) <= 16000f, true);
        ReadyLoadouts.SetDefaults(book);
        Same("The hangar starts with the fuel of the default", heavy.aircraftParameters.DefaultFuelLevel, light[0].FuelRatio);
        Same("Less than a full tank", light[0].FuelRatio < 1f && light[0].FuelRatio >= 0.5f, true);

        // The Ibis's squad: 20 t by its rack, eight soldiers of 90 kg in flight.
        WeaponMount soldiers = Option("Infantry Squad", missile: false);
        soldiers.Troops = true;
        soldiers.mass = 20000f;
        soldiers.info.massPerRound = 90f;
        soldiers.prefab = New<GameObject>();
        var infantry = New<MountedTroops>();
        AccessTools.Field(typeof(MountedTroops), "captureStrength").SetValue(infantry, 8f);
        parts[soldiers.prefab] = new object[] { infantry };
        Same("A squad weighs what its soldiers do", ReadyLoadouts.MassOf(soldiers), 720f);

        WeaponMount cargo = Option("Crates", missile: false);
        cargo.Cargo = true;
        AircraftDefinition ibis = Carrier("UtilityHelo1", Named("Pylons", Option("AGR-24 Kingpin", 0.4f, "rockets", 4)));
        ibis.aircraftParameters = New<AircraftParameters>();
        var load = new NuclearOption.SavedMission.Loadout();
        load.mounts.Add(new NuclearOption.SavedMission.Loadout.Mount(cargo));
        ibis.aircraftParameters.DefaultPlayerLoadout = load;
        ReadyLoadouts.SetDefaults(book);
        Same("Transport", ReferenceEquals(ibis.aircraftParameters.DefaultPlayerLoadout, load) && ReadyLoadouts.For(ibis).Length > 0, true);

        // The Goliath: real squads in the cargo bay once NO Infantry has made them, the game's own troops until then, and never too heavy.
        Dictionary<string, UnitDefinition> units = Encyclopedia.Lookup;
        WeaponMount unitCargo = Option("Custom Cargo", 0f, ReadyCargo.Mount, missile: false);
        unitCargo.Cargo = true;
        soldiers.mountName = soldiers.info.weaponName = "Infantry x40";
        HardpointSet hold = Named("Cargo Bay", unitCargo, soldiers);
        hold.dimensions = new Vector3(3f, 3f, 12f);
        hold.massLimit = 20000f;
        hold.hardpoints = new List<Hardpoint> { New<Hardpoint>() };
        AircraftDefinition goliath = Carrier("HeavyLiftTandem1", hold);
        goliath.aircraftInfo = new AircraftInfo { emptyWeight = 10000f, maxWeight = 20000f };
        goliath.aircraftParameters = New<AircraftParameters>();
        goliath.aircraftParameters.DefaultFuelLevel = 1f;
        UnitPart frame = New<UnitPart>();
        frame.mass = 10000f;
        var fuelTank = New<FuelTank>();
        AccessTools.Field(typeof(FuelTank), "fuelCapacity").SetValue(fuelTank, 4000f);
        parts[goliath.unitPrefab] = parts[goliath.unitPrefab].Concat(new object[] { frame, fuelTank }).ToArray();
        Encyclopedia.Lookup = new Dictionary<string, UnitDefinition>();
        Same("Without NO Infantry", Troops(goliath), "HeavyLiftTandem1: Infantry x40");
        var riflemen = New<VehicleDefinition>();
        riflemen.jsonKey = "LEO_INF_STANDARD_SQUAD";
        riflemen.width = 1.8f;
        riflemen.length = 3.6f;
        riflemen.height = 1.82f;
        riflemen.mass = 761f;
        riflemen.value = 0.5f;
        Encyclopedia.Lookup[riflemen.jsonKey] = riflemen;
        // As a mod that adds a weapon would, so that the loadouts are made anew.
        hold.weaponOptions.Add(null);
        Same("Squads in the hold", Troops(goliath), "HeavyLiftTandem1: " + string.Join(",", Enumerable.Repeat(riflemen.jsonKey, 3)));
        hold.dimensions = new Vector3(4f, 3f, 30f);
        hold.weaponOptions.Add(null);
        Same("Five at most", Troops(goliath).Split(',').Length, 5);
        StandardLoadout ride = ReadyLoadouts.For(goliath).Single(entry => entry.Name == "Troops");
        Same("Squads count as weight", 10000f + 4000f * ride.FuelRatio + 5 * 761f <= 20000f, true);
        Same("Squads are for players", ride.disabled, true);
        goliath.aircraftInfo.maxWeight = 14500f;
        hold.weaponOptions.Add(null);
        Same("Fewer when the aircraft can't lift them", Troops(goliath).Split(',').Length < 5, true);
        ride = ReadyLoadouts.For(goliath).Single(entry => entry.Name == "Troops");
        Same("Under its limit", 10000f + 4000f * ride.FuelRatio + ride.loadout.mounts[0].CargoLoad.CarriedUnits.Count * 761f <= 14500f, true);
        // The Ibis: two small bays or the whole hold, which takes more squads than it can lift.
        HardpointSet allOfIt = Named("Cargo Bay", unitCargo), fore = Named("Cargo Bay (Front)", unitCargo, soldiers), aft = Named("Cargo Bay (Rear)", unitCargo, soldiers);
        allOfIt.dimensions = new Vector3(2.5f, 2f, 20f);
        fore.dimensions = aft.dimensions = new Vector3(2.5f, 2f, 4f);
        allOfIt.massLimit = fore.massLimit = aft.massLimit = 8000f;
        allOfIt.hardpoints = fore.hardpoints = aft.hardpoints = hold.hardpoints;
        allOfIt.precludingHardpointSets = new List<byte> { 1, 2 };
        fore.precludingHardpointSets = aft.precludingHardpointSets = new List<byte> { 0 };
        AircraftDefinition small = Carrier("UtilityHelo1", allOfIt, fore, aft);
        small.aircraftInfo = new AircraftInfo { emptyWeight = 10000f, maxWeight = 14500f };
        parts[small.unitPrefab] = parts[small.unitPrefab].Concat(new object[] { frame, fuelTank }).ToArray();
        string aboard = Troops(small);
        Same("The Ibis still has troops, none of them the game's own", aboard.Contains(riflemen.jsonKey) && !aboard.Contains("x40"), true);
        Encyclopedia.Lookup = units;

        foreach (AircraftDefinition plane in book.aircraft.Where(plane => plane.unitPrefab != null))
            foreach (StandardLoadout entry in ReadyLoadouts.For(plane))
                Same(plane.jsonKey + " " + entry.Name + " has one entry for each station in the hangar", entry.loadout.mounts.Count,
                    ((Aircraft)parts[plane.unitPrefab][0]).weaponManager.hardpointSets.Count(station => station.name != "SHGT_ArmamentCatalog"));
    }

    /// <summary>What the aircraft's ready-made loadout of troops carries.</summary>
    static string Troops(AircraftDefinition plane)
    {
        StandardLoadout entry = ReadyLoadouts.For(plane).SingleOrDefault(made => made.Name == "Troops");
        if (entry == null) return "";
        return plane.jsonKey + ": " + string.Join(";", entry.loadout.mounts.Select(mount => mount.CargoLoad != null ? string.Join(",", mount.CargoLoad.CarriedUnits) : mount.WeaponMount?.mountName));
    }

    static HardpointSet Named(string name, params WeaponMount[] options)
    {
        return new HardpointSet { name = name, weaponOptions = options.ToList() };
    }

    static void BastionChecks()
    {
        // Every weapon inside the bay, none inside another, and nothing above it that leaves earlier.
        foreach (BastionRacks.Load load in BastionRacks.All)
            for (int bay = 0; bay < 3; bay++)
            {
                List<Vector3> places = BastionRacks.Places(load, bay);
                Vector3 half = load.Size / 2f;
                float halfLength = bay == 1 ? BastionRacks.HalfLengthCentre : BastionRacks.HalfLengthEnds;
                Vector3Int grid = load.Grid(bay);
                Same($"{load.Key(bay)} count", places.Count, grid.x * grid.y * grid.z);
                Same($"{load.Key(bay)} inside", places.All(p => Math.Abs(p.x) + half.x <= BastionRacks.HalfWidth && Math.Abs(p.z) + half.z <= halfLength
                    && p.y - half.y >= BastionRacks.Floor - 0.001f && p.y + half.y <= BastionRacks.Ceiling), true);
                bool apart = true, order = true;
                for (int i = 0; i < places.Count; i++)
                    for (int k = i + 1; k < places.Count; k++)
                    {
                        Vector3 a = places[i], b = places[k];
                        apart &= Math.Abs(a.x - b.x) >= load.Size.x || Math.Abs(a.y - b.y) >= load.Size.y || Math.Abs(a.z - b.z) >= load.Size.z;
                        order &= a.y <= b.y;
                    }
                Same($"{load.Key(bay)} apart", apart, true);
                Same($"{load.Key(bay)} from the bottom up", order, true);
                Same($"{load.Key(bay)} falls clear", places.All(p => p.y + half.y - BastionRacks.Fall(load, p) < -4f), true);
            }
        Same("Bastion bays apart", 12.18f - BastionRacks.HalfLengthEnds >= 1.51f + BastionRacks.HalfLengthCentre && -9.16f + BastionRacks.HalfLengthEnds <= 1.51f - BastionRacks.HalfLengthCentre, true);
        Same("Bastion keys", BastionRacks.All.SelectMany(load => new[] { load.Key(0), load.Key(1) }).Distinct().Count(), BastionRacks.All.Sum(load => load.Grid(0) == load.Grid(1) ? 1 : 2));
        foreach (BastionRacks.Preset preset in BastionRacks.Presets)
            Same(preset.Name + " has known bays", preset.Bays.Length == 3 && preset.Bays.All(bay => bay.StartsWith("jp_bg280g_") || BastionRacks.All.Any(load => load.Name == bay)), true);

        // Doors: three bombs fired while they still open leave one after the other, and an open bay adds no wait.
        float first = BastionRacks.ReleaseTime(10f, 0f, 1f / BastionRacks.DoorSeconds, 0f);
        Same("First bomb waits for the doors", Math.Round(first, 2), 13.6);
        Same("Second bomb waits for the first", Math.Round(BastionRacks.ReleaseTime(10.2f, 0.057f, 1f / BastionRacks.DoorSeconds, first + 0.12f), 2), Math.Round(first + 0.12f, 2));
        Same("Open doors", Math.Round(BastionRacks.ReleaseTime(20f, 1f, 1f, 14f), 2), Math.Round(20f, 2));

        // With its racks already known, so that no Unity objects are needed.
        Encyclopedia.WeaponLookup = new Dictionary<string, WeaponMount>();
        book.IndexLookup = new List<INetworkDefinition>();
        foreach (string key in new[] { "jp_bg280_gbm_magazine1", "jp_bg280_gbm_magazine2", "jp_bg280_gbm_magazine3", "jp_bg280_gbm32", "jp_bg280_gbm_magazine3_32", "jp_bg280g_155n" })
            Encyclopedia.WeaponLookup[key] = Option(key.Contains("155") ? "155 mm tactical shell" : "GBM-500LR x" + key.Length, 2.5f, key, key.Length);
        HardpointSet[] bays = { Rail("jp_bg280_gbm_magazine1", "jp_bg280_gbm32"), Rail("jp_bg280_gbm_magazine2"), Rail("jp_bg280_gbm_magazine3", "jp_bg280_gbm_magazine3_32", "jp_bg280g_155n") };
        for (int i = 0; i < 3; i++) bays[i].name = "Bay " + i;
        AircraftDefinition bastion = Carrier(BastionRacks.Bastion, bays);
        bastion.aircraftParameters = New<AircraftParameters>();
        foreach (BastionRacks.Load load in BastionRacks.All.Where(load => load.Name == "gpo500" || load.Name == "agm68"))
            for (int bay = 0; bay < 3; bay++)
                Encyclopedia.WeaponLookup[load.Key(bay)] = Option(load.Name, 0.02f, load.Key(bay), load.Grid(bay).x);
        Same("Bastion with unknown bays", BastionRacks.AddOptions(book), 0);
        for (int i = 0; i < 3; i++) bays[i].name = BastionRacks.OldNames[i];
        Same("Bastion loads added", BastionRacks.AddOptions(book), 6);
        Same("Bastion loads added twice", BastionRacks.AddOptions(book), 0);
        Same("Bastion bay names", string.Join(" ", bays.Select(bay => bay.name)), string.Join(" ", BastionRacks.NewNames));
        Same("Bastion centre bay", Keys(bays[1]), "jp_bg280_gbm_magazine2 mpb_bastion_gpo500_centre mpb_bastion_agm68_centre");
        Loadouts.Verdict verdict = new Loadouts((Settings)AccessTools.Field(typeof(Plugin), "settings").GetValue(null)).Judge(bays[2], bastion);
        Same("Bastion aft bay leaves out", string.Join(" ", verdict.Hidden.Keys.Select(mount => mount.jsonKey).OrderBy(key => key, StringComparer.Ordinal)), "jp_bg280_gbm_magazine3_32 jp_bg280g_155n");
        Same("The small GBM rack leads to the full one", verdict.Twin[Encyclopedia.WeaponLookup["jp_bg280_gbm_magazine3_32"]].jsonKey, "jp_bg280_gbm_magazine3");

        AircraftParameters parameters = bastion.aircraftParameters;
        Same("Bastion loadouts", string.Join(", ", parameters.StandardLoadouts.Select(standard => standard.Name + (standard.disabled ? " (player)" : ""))),
            "Carpet bombing, Tank hunting, Cruise missile strike, Anti-ship, Gunship (player)");
        Same("Bastion starts with", string.Join(" ", parameters.DefaultPlayerLoadout.mounts.Select(mount => mount.WeaponMount.jsonKey)), "mpb_bastion_gpo500 mpb_bastion_gpo500_centre mpb_bastion_gpo500");
    }

    // Where a drone hangs needs Unity, so that part is only seen in the game.
    static HardpointSet Places(string name, int places, byte[] blocks, params WeaponMount[] options)
    {
        return new HardpointSet
        {
            name = name, weaponOptions = options.ToList(), precludingHardpointSets = blocks.ToList(),
            hardpoints = Enumerable.Range(0, places).Select(place => new Hardpoint { HardpointIndex = 90 }).ToList()
        };
    }

    static void NuclearDroneChecks()
    {
        WeaponMount bomb = Option("GPO-N (1.5kt)", 28f, NuclearDrone.Bomb, nuclear: true), big = Option("GPO-N (250kt)", 60f, "nuclearBomb1_strategic_internal", nuclear: true),
            cannon = Option("20mm Rotary Cannon (500 rounds)", rack: "gun_20mm_internal_500", missile: false), scythe = Option("AAM-29 Scythe", rack: "AAM2_single"), genie = Option("AIR-2 Genie (1.5kt)", rack: "AIR-2_Genie_single", nuclear: true);
        Encyclopedia.WeaponLookup = new Dictionary<string, WeaponMount> { [bomb.jsonKey] = bomb };
        var none = new byte[0];
        Func<HardpointSet[]> theirs = () => new[]
        {
            Places("Internal Cannon", 1, none, cannon), Places("Weapon Bays (inner)", 2, new byte[] { 2 }, null, scythe, big), Places("Weapon Bays (outer)", 2, none, null, scythe),
            Places("Inner wing pylons", 2, new byte[] { 2, 4 }, null, scythe, genie), Places("Wingtip rails", 2, none, null, scythe)
        };
        AircraftDefinition drone = Carrier(NuclearDrone.Key, theirs());
        drone.aircraftParameters = New<AircraftParameters>();
        var aircraft = (Aircraft)parts[drone.unitPrefab][0];

        // Through the mod's own method, which ours takes the place of.
        Type theirBay = Loaded("VortexConventional", "AnBay");
        if (theirBay != null) AccessTools.Method(theirBay, "Configure").Invoke(null, new object[] { book, drone, aircraft, null });
        else NuclearDrone.BeforeConfigure(drone, aircraft);
        HardpointSet[] stations = aircraft.weaponManager.hardpointSets;
        Same("FQ-20AN stations", string.Join(", ", stations.Select(station => station.name)), "Internal Cannon, Strategic bay, Inner wing pylons, Wingtip rails");
        Same("FQ-20AN bay", string.Join(" ", stations[1].weaponOptions.Select(mount => mount == null ? "-" : mount.jsonKey)), "- " + NuclearDrone.Bomb);
        Same("FQ-20AN places", string.Join(" ", stations.SelectMany(station => station.hardpoints).Select(place => place.HardpointIndex)), "0 1 2 3 4 5");
        Same("FQ-20AN wing pylons block", string.Join(" ", stations[2].precludingHardpointSets), "3");
        StandardLoadout loadout = drone.aircraftParameters.StandardLoadouts.Single();
        Same("FQ-20AN loadout", loadout.Name + ": " + string.Join(" ", loadout.loadout.mounts.Select(mount => mount.WeaponMount == null ? "-" : mount.WeaponMount.jsonKey)),
            "Nuclear strike: gun_20mm_internal_500 " + NuclearDrone.Bomb + " - -");
        Same("FQ-20AN is for players", loadout.disabled, true);
        Same("FQ-20AN has our bay", NuclearDrone.IsOrdinary(stations) && !NuclearDrone.IsOrdinary(theirs()), true);

        // Another mod adds its weapons to every bay.
        stations[1].weaponOptions.AddRange(new[] { big, scythe });
        var loadouts = new Loadouts((Settings)AccessTools.Field(typeof(Plugin), "settings").GetValue(null));
        Same("FQ-20AN bay refuses", string.Join(" ", loadouts.Judge(stations[1], drone).Hidden.Keys.Select(mount => mount.jsonKey)), "nuclearBomb1_strategic_internal AAM2_single");
        Same("FQ-20AN wing refuses", string.Join(" ", loadouts.Judge(stations[2], drone).Hidden.Keys.Select(mount => mount.jsonKey)), "AIR-2_Genie_single");

        bool given = true;
        Same("The AI doesn't take the FQ-20AN over", NuclearDrone.BeforeHandOff(aircraft, ref given) || given, false);
        AccessTools.Field(typeof(Unit), "definition").SetValue(aircraft, Get("kestrel"));
        Same("Other drones as their mod wants", NuclearDrone.BeforeHandOff(aircraft, ref given), true);

        aircraft.weaponManager.hardpointSets = theirs().Skip(1).ToArray();
        string wrong = null;
        try { NuclearDrone.Configure(drone, aircraft, bomb); } catch (InvalidOperationException e) { wrong = e.Message; }
        Same("FQ-20AN with other bays", wrong, "The FQ-20AN's weapon bays have changed.");

        if (theirBay != null)
            foreach (var part in new[] { ("AnBay", "Configure"), ("Fq20FlightControl", "TryHandOffToAi"), ("AnBadge", "BindTile"), ("AnBadge", "BindTitle") })
                Same("Vortex mod, " + part.Item2, Harmony.GetPatchInfo(AccessTools.Method(Loaded("VortexConventional", part.Item1), part.Item2))?.Prefixes.Count, 1);
        Console.WriteLine(theirBay != null ? "Vortex mod: checked" : "Vortex mod: not found, skipped");
    }

    // The R-73s in the Su-47's front bay, measured on both models: the inside of the closed door falls from -0.91 m at 3.55 m
    // ahead of the jet's middle to -1.06 m at 6.3 m, the roof is flat, and the missile's fins are widest 1.1 to 1.4 m behind its middle.
    static void BerkutBay()
    {
        WeaponGaps.Store store = WeaponGaps.Stores.First(one => one.Key == "mpb_su47_bay_r73");
        Quaternion tilt = WeaponGaps.Tilt(store.NoseDown);
        var own = new Bounds(new Vector3(0f, -0.8033f, 5.0228f), new Vector3(0.3f, 0.3f, 2.7f));
        Vector3 place = WeaponGaps.Tucked(new Bounds(Vector3.zero, new Vector3(0.38f, 0.38f, 2.9f)), Vector3.zero, own, tilt, store.Moved);
        foreach (var fin in new[] { (-1.45f, 0.08f), (-1.4f, 0.175f), (-1.3f, 0.19f), (-1.1f, 0.184f), (-0.7f, 0.184f), (0.3f, 0.109f), (0.9f, 0.135f), (1.45f, 0.051f) })
            foreach (float side in new[] { -fin.Item2, fin.Item2 })
            {
                Vector3 point = place + tilt * new Vector3(0f, side, fin.Item1);
                Same($"R-73 inside the Su-47's front bay at {fin.Item1}, {side}", point.y > -0.907f - (point.z - 3.55f) * 0.0553f + 0.01f && point.y < -0.48f && point.z > 3.3f && point.z < 6.45f, true);
            }
    }

    static void SpeedChecks()
    {
        // Worked out from each mod's own numbers: thrust in newtons near its limit with full afterburner, and drag area in m2.
        var jets = new[]
        {
            ("Su47_Berkut", 346900f, 217400f, 0.61f), ("JAS39E_Gripen", 120500f, 36100f, 0.285f), ("Mirage4000", 191500f, 60500f, 0.73f),
            ("J16_StrikeFlanker", 369800f, 235300f, 2.37f), ("solar_su30", 249800f, 109400f, 1.75f),
            ("baanish_varun", 150100f, 87400f, 1.22f), ("JP_FS42", 360000f, 128000f, 1.8f),
            ("KR41A_Koshchei", 160000f, 55600f, 1.15f)
        };
        Same("Jets with an engine limit", string.Join(" ", UnitTables.EngineLimit.Keys.OrderBy(key => key)), string.Join(" ", jets.Select(jet => jet.Item1).OrderBy(key => key)));
        foreach (var jet in jets)
        {
            string key = jet.Item1;
            Vector2 limit = UnitTables.EngineLimit[key];
            float sea = LevelSpeed(jet.Item2, jet.Item4, 1.225f, 0f, limit), up = LevelSpeed(jet.Item3, jet.Item4, 0.329f, 12000f, limit);
            Console.WriteLine($"  {key}: {sea:0} km/h at sea level, {up:0} at 12 km");
            Same(key + " at sea level", sea > 1400f && sea < 1500f, true);
            Same(key + " at 12 km", Math.Abs(up - UnitTables.TopSpeed[key]) < 50f, true);
            Same(key + " flies as before below 1280 km/h", SpeedLimits.Share(1280f / 3.6f, 0f, limit), 1f);
            Same(key + " starts to fade after the quick way out", limit.x * SpeedLimits.FadeFrom / 3.6f > SpeedLimits.Slow, true);
        }

        Patches step = Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(Turbojet), "FixedUpdate"));
        Same("Engine step patched, last in line", step?.Prefixes.Count + "/" + step?.Prefixes.Min(patch => patch.priority) + "/" + step?.Finalizers.Count, "1/" + int.MinValue + "/1");

        var engine = New<Turbojet>();
        var nozzle = New<JetNozzle>();
        System.Reflection.FieldInfo burners = AccessTools.Field(typeof(JetNozzle), "afterburners");
        Type kind = burners.FieldType.GetElementType();
        object burner = FormatterServices.GetUninitializedObject(kind);
        Array made = Array.CreateInstance(kind, 1);
        made.SetValue(burner, 0);
        burners.SetValue(nozzle, made);
        AccessTools.Field(typeof(Turbojet), "nozzles").SetValue(engine, new[] { nozzle });
        AccessTools.Field(kind, "thrust").SetValue(burner, 40f);
        engine.maxThrust = 80f;
        object[] found = SpeedLimits.BurnersOf(engine);
        float[] own = SpeedLimits.Weaken(engine, found, 0.25f);
        Same("Engine fading out", engine.maxThrust + "/" + AccessTools.Field(kind, "thrust").GetValue(burner), "20/10");
        SpeedLimits.Restore(engine, found, own);
        Same("Engine after the step", engine.maxThrust + "/" + AccessTools.Field(kind, "thrust").GetValue(burner), "80/40");
    }

    static float LevelSpeed(float thrust, float area, float air, float altitude, Vector2 limit)
    {
        float speed = 250f;
        while (speed < 1200f && thrust * SpeedLimits.Share(speed, altitude, limit) > 0.5f * air * speed * speed * area) speed += 0.5f;
        return speed * 3.6f;
    }

    static WeaponMount Gear(string name, string key, bool weapon)
    {
        var mount = New<WeaponMount>();
        mount.mountName = name;
        mount.jsonKey = key;
        mount.ammo = 1;
        if (!weapon) return mount;
        mount.info = New<WeaponInfo>();
        mount.info.weaponName = name;
        mount.info.energy = true;
        return mount;
    }

    static void GearChecks()
    {
        var judge = new Loadouts((Settings)AccessTools.Field(typeof(Plugin), "settings").GetValue(null));
        var pylon = new HardpointSet { name = "Centerline Tunnel (x2)", weaponOptions = new List<WeaponMount> {
            Option("PL-15E", 1f, "PL15_Mount_x2", 2), Gear("3 MW Airborne Laser", "YAL1_Laser", true), Gear("Pontoons", "BlueThunder_Pontoons", false),
            Gear("KG600 ECM Pod", "jf17_kg600_ecm", true), Gear("1000L Drop Tank", "jf17_droptank_1000l", false) } };
        Same("J-16 refuses", string.Join(" ", judge.Judge(pylon, Carrier("J16_StrikeFlanker", pylon)).Hidden.Select(one => one.Key.jsonKey + ": " + one.Value)),
            "YAL1_Laser: another aircraft's equipment BlueThunder_Pontoons: another aircraft's equipment");
        var wingmen = new HardpointSet { name = "Wingmen", weaponOptions = new List<WeaponMount> { Gear("Q-4D (Strike) x2", "droneorders_wingmen_Msp_UCAV1_GroundStrike", false) } };
        Same("J-16 keeps its drones", judge.Judge(wingmen, Carrier("J16_StrikeFlanker", wingmen)).Hidden.Count, 0);

        // The Opala's mod shortens the names of its own racks and takes over whatever else fits from other mods.
        WeaponMount own = Option("AGM-27 Pyre", 0.1f, "JP_FS42_BAY_AGM-27", 16), pod = Option("AGM-27 Pyre", 0.1f, "JP_FS42_SWP42_Aryx_FastAGM1_x1", 4);
        own.mountName = "AGM-27 x16";
        pod.mountName = "SWP-42 (4 x AGM-27)";
        var bay = new HardpointSet { name = "Left Main Bay", weaponOptions = new List<WeaponMount> {
            own, Option("AGM-27 Pyre", 0.1f, "Aryx_FastAGM1_x4", 4), Option("B-8V20A / S-8KOM", 0.1f, "ka50iii_B8", 20) } };
        Same("Opala's bay", string.Join(" ", judge.Judge(bay, Carrier("JP_FS42", bay)).Hidden.Select(one => one.Key.jsonKey + ": " + one.Value)),
            "ka50iii_B8: not chosen for this jet Aryx_FastAGM1_x4: duplicate");
        var wing = new HardpointSet { name = "Inner Wing Pylons", weaponOptions = new List<WeaponMount> {
            pod, Option("AGM-27 Pyre", 0.1f, "Aryx_FastAGM1_x2", 2), Gear("2000kg Drop Tank", "Aryx_DropTank2000", false), Gear("WD-2 Watch Drone x2", "BlueThunder_WatchDrone", false) } };
        Same("Opala's pylon", string.Join(" ", judge.Judge(wing, Carrier("JP_FS42", wing)).Hidden.Select(one => one.Key.jsonKey + ": " + one.Value)),
            "BlueThunder_WatchDrone: another aircraft's equipment");
        WeaponMount scythes = Option("AAM-29 Scythe", 1f, "JP_FS42_SWP42_AAM2_single", 4);
        var other = new HardpointSet { name = "Inner", weaponOptions = new List<WeaponMount> { scythes, Option("AAM-29 Scythe", 1f, "AAM2_single", 1) } };
        foreach (string key in new[] { "ka50_blackshark", "J16_StrikeFlanker" })
            Same("Opala's pod on " + key, string.Join(" ", judge.Judge(other, Carrier(key, other)).Hidden.Select(one => one.Key.jsonKey + ": " + one.Value)),
                "JP_FS42_SWP42_AAM2_single: made for another aircraft");
    }

    // The Opala's missiles: who may carry them, where they fit, and which loadouts of the other jets use them.
    static void OpalaMissileChecks()
    {
        var judge = new Loadouts((Settings)AccessTools.Field(typeof(Plugin), "settings").GetValue(null));
        var bay = new HardpointSet { name = "Side Weapon Bays", weaponOptions = new List<WeaponMount> {
            Option("AAM-42", 0.75f, "mpb_test_aam42"), Option("AAM-62", 4.8f, "mpb_test_aam62", 2), Option("SRKIM-12", 0.25f, "mpb_test_srkim", 3), Option("IRM-S2", 0.2f, "AAM3_single_internal") } };
        foreach (var jet in new[] { ("JP_FS42", 3), ("JP_KR67_X2", 2), ("Aryx_F22E_StrikeRaptor", 2), ("F35A_Vector2080", 2), ("J20_NativeMinimum", 2), ("SmallFighter1", 2), ("XFA33B_Fenrir", 3) })
            Same("Opala's missiles on " + jet.Item1, 3 - judge.Judge(bay, Carrier(jet.Item1, bay)).Hidden.Count, jet.Item2);
        Same("Computer pilots and the Opala's missiles", string.Join(" ", bay.weaponOptions.Select(mount => Loadouts.IsSuper(mount))), "False False True False");
        string[] pair = WeaponGaps.Stores.Where(store => store.Aircraft.Contains("Reasonix_J35") && store.Key.Contains("_main_")).Select(store => store.Key).ToArray();
        Same("J-35's mod pairs the racks of its bays", pair.Length == 2 && pair[0].StartsWith("Reasonix_J35_main_L_") && pair[0].Replace("_main_L_", "_main_R_") == pair[1], true);
        Same("New racks stay clear of the Opala's rule", WeaponGaps.Stores.Any(store => store.Key.Contains("JP_FS42_")), false);

        // Two AAM-62 on the places of two AAM-36, in metres. In the same bay the game hangs missiles from -0.56 to 0.56 across and -0.38 to 0.22 high.
        Bounds[] places = { new Bounds(new Vector3(-0.2f, -0.1f, 0.217f), new Vector3(0.283f, 0.283f, 3.64f)), new Bounds(new Vector3(0.2f, -0.1f, 0.217f), new Vector3(0.283f, 0.283f, 3.64f)) };
        var lance = new Bounds(Vector3.zero, new Vector3(0.486f, 0.38f, 3.66f));
        WeaponGaps.Spread(places, lance.size.x);
        foreach (Bounds place in places)
        {
            Vector3 at = WeaponGaps.Hung(lance, Vector3.zero, place, true);
            Same("AAM-62 in the KR-67-X2's bay", Math.Abs(at.x) + 0.243f < 0.5f && Math.Abs(at.x) > 0.242f && at.y - 0.19f > -0.25f && at.y + 0.19f < 0.22f, true);
        }

        // The same on the other places, as measured: half the room across, and how high and low the jet's own stores reach there.
        foreach (var bay62 in new[]
        {
            ("large bays", new[] { -0.2f, 0.2f }, -0.1f, 0.56f, -0.38f, 0.22f), ("F-22E and YF-23", new[] { -0.2f, 0.2f }, -0.1f, 0.54f, -0.36f, 0.16f),
            ("FS-41", new[] { -0.2f, 0.2f }, -0.1f, 0.54f, -0.36f, 0.2f), ("FS-20, inner", new[] { 0f }, -0.1f, 0.33f, -0.4f, 0.145f), ("F-35A", new[] { 0f }, -0.1f, 0.52f, -0.6f, 0.28f),
            ("J-20A", new[] { -0.28f, 0.18f }, -0.067f, 0.56f, -0.38f, 0.175f), ("FR-80, FR-88", new[] { -0.62f, 0f, 0.62f }, -0.24f, 0.95f, -0.48f, 0.16f)
        })
        {
            Bounds[] spots = bay62.Item2.Select(x => new Bounds(new Vector3(x, bay62.Item3, 0f), new Vector3(0.283f, 0.283f, 3.64f))).ToArray();
            WeaponGaps.Spread(spots, lance.size.x);
            Vector3[] at = spots.Select(spot => WeaponGaps.Hung(lance, Vector3.zero, spot, true)).OrderBy(spot => spot.x).ToArray();
            Same("AAM-62 inside, " + bay62.Item1, at.All(one => Math.Abs(one.x) + 0.243f <= bay62.Item4 && one.y - 0.19f >= bay62.Item5 && one.y + 0.19f <= bay62.Item6), true);
            Same("AAM-62 apart, " + bay62.Item1, at.Zip(at.Skip(1), (left, right) => right.x - left.x).All(gap => gap > 0.485f), true);
        }

        // Three IRM-S2 in a triangle: the lowest hangs in the gap between the other two, so nothing moves.
        Bounds[] triangle = new[] { new Vector2(0f, -0.15f), new Vector2(0.15f, -0.02f), new Vector2(-0.15f, -0.02f) }.Select(at => new Bounds(new Vector3(at.x, at.y, 0f), new Vector3(0.23f, 0.23f, 2.56f))).ToArray();
        WeaponGaps.Spread(triangle, 0.236f);
        Same("AAM-42 in a triangle", string.Join(" ", triangle.Select(one => one.center.x.ToString("0.00"))), "0.00 0.15 -0.15");

        Func<string, string> carriers = missile => string.Join(" ", WeaponGaps.Stores.Where(store => store.Donor == "JP_FS42_BAY_" + missile).SelectMany(store => store.Aircraft).Distinct().OrderBy(key => key, StringComparer.Ordinal));
        Same("Who gets the AAM-42", carriers("AAM-42"), "AC7_YF23_BlackWidowII ASFX_ShindenII Aryx_F22E_StrikeRaptor Aryx_Interceptor1 BS_Nightjar Eroge_J36_Yulong F35A_Vector2080 F35C_LightningII "
            + "J20_NativeMinimum JP_EF20_G JP_FS20_CTOL JP_FS20_E JP_KR67_B JP_KR67_X2 KR41A_Koshchei MY_FR88_Peregrine Multirole1 NukeOps_Huntsmen PALA_KR44_Revenant P_Trisurface1 Reasonix_J35 SmallFighter1 Su57_Felon XFA33B_Fenrir");
        Same("Who gets the AAM-62", carriers("AAM-62"), "AC7_YF23_BlackWidowII ASFX_ShindenII Aryx_F22E_StrikeRaptor Aryx_Interceptor1 BS_Nightjar Eroge_J36_Yulong F35A_Vector2080 "
            + "J20_NativeMinimum JP_EF20_G JP_FS20_CTOL JP_FS20_E JP_KR67_B JP_KR67_X2 KR41A_Koshchei MY_FR88_Peregrine Multirole1 NukeOps_Huntsmen PALA_KR44_Revenant P_Trisurface1 Reasonix_J35 SmallFighter1 Su57_Felon");

        WeaponGaps.Store heavy = WeaponGaps.Stores.First(store => store.Key == "mpb_kr67x2_bay_aam62");
        Same("AAM-62 goes where the jet has three AAM-36", string.Join(" ", heavy.With) + " " + heavy.Seat, "AAM4_triple_internal AAM4_double_internal_compact");
        var ifrit = new LoadoutPlanner.Craft
        {
            Price = 150f, Own = LoadoutPlanner.OwnOf(UnitTables.Own["JP_KR67_X2"]),
            Stations = new[]
            {
                Place("Forward Weapon Bay", 1, new int[0], Store("AAM-36 Scimitar", 3, 5f, 600f), Store("AAM-62", 2, 9.6f, 860f)),
                Place("Rear Weapon Bay", 1, new int[0], Store("AAM-36 Scimitar", 3, 5f, 600f), Store("AAM-62", 2, 9.6f, 860f)),
                Place("Side Weapon Bays", 2, new int[0], Store("IRM-S2", 1, 0.2f, 90f), Store("AAM-42", 1, 0.75f, 95f)),
                Place("Inner Wing Pylons", 2, new int[0], Store("AAM-29 Scythe", 2, 1.8f, 350f), Store("MMR-S3", 2, 0.8f, 200f))
            }
        };
        Same("KR-67-X2's loadouts", Planned(ifrit, UnitTables.Wanted["JP_KR67_X2"]), "Stealth: AAM-62 x2, AAM-62 x2, AAM-42 x1, -; Long range: AAM-62 x2, AAM-62 x2, AAM-42 x1, AAM-29 Scythe x2; "
            + "Air to air: AAM-36 Scimitar x3, AAM-36 Scimitar x3, AAM-42 x1, AAM-29 Scythe x2");
        LoadoutPlanner.Option side = Store("IRM-S2", 2, 0.4f, 180f), sideOpala = Store("AAM-42", 2, 1.5f, 190f), dark = Store("Darkfire", 2, 12f, 800f), plain = Store("AAM-29 Scythe", 2, 1.8f, 350f);
        var fenrir = new LoadoutPlanner.Craft
        {
            Price = 475f, Own = LoadoutPlanner.OwnOf(UnitTables.Own["XFA33B_Fenrir"]),
            Stations = new[] { Place("Side L", 1, new int[0], side, sideOpala), Place("Side R", 1, new int[0], side, sideOpala), Place("Main L", 1, new int[0], dark, plain), Place("Main R", 1, new int[0], dark, plain) }
        };
        Same("Fenrir's loadouts", Planned(fenrir, UnitTables.Wanted["XFA33B_Fenrir"]), "Long range: AAM-42 x2, AAM-42 x2, Darkfire x2, Darkfire x2; "
            + "Air to air: AAM-42 x2, AAM-42 x2, AAM-29 Scythe x2, AAM-29 Scythe x2");
    }

    static void ArmourChecks()
    {
        Same("Aircraft with other armour", string.Join(" ", UnitTables.PlaneArmour.Select(one => one.Key + " " + one.Value.x + "/" + one.Value.y)), "Mirage4000 20/60");
        var parts = new[] { new ArmorProperties { pierceArmor = 60f, blastArmor = 120f }, new ArmorProperties { pierceArmor = 30f, blastArmor = 60f }, null };
        Same("Armour scaled", PlaneArmour.Scale(parts, new Vector2(20f, 60f)), true);
        Same("Armour of the parts", $"{parts[0].pierceArmor:0.0}/{parts[0].blastArmor:0.0} {parts[1].pierceArmor:0.0}/{parts[1].blastArmor:0.0}", "26.7/80.0 13.3/40.0");
        Same("Armour is scaled once", PlaneArmour.Scale(parts, new Vector2(20f, 60f)), false);
        Same("Weaker armour stays", PlaneArmour.Scale(new[] { new ArmorProperties { pierceArmor = 15f, blastArmor = 50f } }, new Vector2(20f, 60f)), false);
    }

    /// <summary>The Centurion's jamming pods block the station made for them, but not an aircraft that merely offers them.</summary>
    static void PylonChecks()
    {
        const string pods = "baanish_centurion_wing_pods";
        WeaponMount pod = Option("Jamming Pods", 18f, pods), bomb = Option("PAB-250", 18f, "bomb");
        HardpointSet own = Offering(pod), pylon = Offering(pod, bomb), plain = Offering(bomb);
        Type rule = Loaded("Centurion", "BayLoadoutRule");
        if (rule == null) return;
        var blocked = AccessTools.Method(rule, "AfterBlockedByOtherHardpoint");
        Func<HardpointSet, bool> blocks = station =>
        {
            var values = new object[] { station, Activator.CreateInstance(blocked.GetParameters()[1].ParameterType), false };
            blocked.Invoke(null, values);
            return (bool)values[2];
        };
        Same("Jamming pods block their own station, a J-16's pylon, another", blocks(own) + " " + blocks(pylon) + " " + blocks(plain), "True False False");
        Console.WriteLine("Centurion: checked");
    }

    static HardpointSet Offering(params WeaponMount[] mounts)
    {
        return new HardpointSet { name = "station", weaponOptions = mounts.Prepend(null).ToList(), precludingHardpointSets = new List<byte>() };
    }

    static void FlankerChecks()
    {
        var old = book;
        book = New<Encyclopedia>();
        book.aircraft = new List<AircraftDefinition>();
        AircraftDefinition j16 = Aircraft("J16_StrikeFlanker", 114f, 3), su30 = Aircraft(Flankers.Su30, 172f, 5), other = Aircraft("Su35S", 100f, 4);
        var radar = New<Radar>();
        radar.RadarParameters = new RadarParams(120000f, 1f, 0.5f, 0.2f, 0.3f);
        j16.unitPrefab = New<GameObject>();
        parts[j16.unitPrefab] = new object[] { radar };
        su30.aircraftParameters.aircraftGLimit = other.aircraftParameters.aircraftGLimit = 12f;
        Same("Flankers' numbers set", Flankers.Apply(book) + "/" + RadarRange.Apply(book), "1/1");
        Same("J-16 radar", radar.RadarParameters.maxRange + "/" + radar.RadarParameters.clutterFactor, "50000/0.2");
        Same("G limits", su30.aircraftParameters.aircraftGLimit + "/" + other.aircraftParameters.aircraftGLimit, "10.5/12");
        Same("Flankers' numbers are set once", Flankers.Apply(book) + "/" + RadarRange.Apply(book), "0/0");
        radar.RadarParameters = new RadarParams(40000f, 1f, 0.5f, 0.2f, 0.3f);
        Same("A shorter radar stays", RadarRange.Apply(book) + "/" + radar.RadarParameters.maxRange, "0/40000");

        AircraftDefinition kf21 = Aircraft(Boramae.Key, 88f, 3);
        kf21.radarSize = 0.1f;
        Boramae.KeepSignature(book);
        Same("KF-21 signature after its mod wrote its own", kf21.radarSize, 0.06f);
        book = old;
    }

    // The J-35's three keys and its entry in the radial menu, on its mod's own code.
    static void LanshaChecks()
    {
        Type operations = Loaded("J35Assembly.Runtime", "J35AircraftOperations"), menu = Loaded("J35Assembly.Runtime", "J35RefuelRadialMenu");
        Console.WriteLine(operations != null ? "J-35 mod: checked" : "J-35 mod: not found, skipped");
        if (operations == null) return;
        object jet = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(operations);
        foreach (string key in Lansha.Keys) AccessTools.Field(operations, key).SetValue(jet, KeyCode.F10);
        Lansha.FreeKeys(jet);
        Same("J-35 keys", string.Join(" ", operations.GetFields().Where(field => field.FieldType == typeof(KeyCode)).Select(field => field.GetValue(jet))), "None None None");
        Same("J-35 keys patched", Harmony.GetPatchInfo(AccessTools.Method(operations, "Start"))?.Postfixes.Count, 1);
        MethodInfo entry = AccessTools.Method(menu, "Allowed");
        Same("J-35 radial menu patched", Harmony.GetPatchInfo(entry)?.Prefixes.Count, 1);
        Same("J-35 radial menu entry", entry.Invoke(null, new object[] { null }), false);
    }

    static void DroneChecks()
    {
        Encyclopedia.WeaponLookup = new Dictionary<string, WeaponMount>();
        const string q4d = "UCAV1_internal_A2A", bomber = "baanish_centurion_q4d_a2a_forward";
        foreach (string key in DroneBays.Hammerheads.Concat(DroneBays.Hydras).Append(q4d).Append(bomber).Append("bomb"))
            Encyclopedia.WeaponLookup[key] = Option(key.StartsWith("P_") ? "FQ-102 Hydra (A2A)" : "Q-4D (Strike)", 18f, key);
        string hydras = " " + string.Join(" ", DroneBays.Hydras), all = " " + string.Join(" ", DroneBays.Hammerheads) + hydras;
        HardpointSet front = Rail(q4d), middle = Rail("bomb"), chimera = Rail(q4d, DroneBays.Hammerheads[0]), centurion = Rail(bomber), fighter = Rail(q4d);
        Carrier(DroneBays.Transport, front, middle);
        Carrier("Aryx_CargoPlane1", chimera);
        Carrier("baanish_centurion", centurion);
        Carrier("Fighter1", fighter);

        Type payload = Loaded("C31", "Payload");
        Same("C-31F accepts drones", DroneBays.TransportReady, payload != null);
        DroneBays.TransportReady = false;
        DroneBays.AddOptions(book);
        Same("C-31F without its patches", Keys(front), q4d);
        DroneBays.TransportReady = true;
        DroneBays.AddOptions(book);
        Same("Drones added twice", DroneBays.AddOptions(book), 0);
        Same("C-31F", Keys(front), q4d + all);
        Same("C-31F middle", Keys(middle), "bomb");
        Same("MC-260", chimera.weaponOptions.Count, 7);
        Same("Centurion", Keys(centurion), bomber + hydras);
        Same("Fighter", Keys(fighter), q4d);

        // With the C-75 Mothership mod, its classes go where they can come back aboard, and what can't is hidden there.
        foreach (string name in DroneBays.Stock.Concat(DroneBays.Classes.Select(name => "Msp_UCAV1_" + name))) Encyclopedia.WeaponLookup[name] = Option("Q-4D (Strike)", 18f, name);
        string classes = string.Join(" ", DroneBays.Returning());
        HardpointSet praetor = Rail(bomber), raised = Rail("bomb"), tail = Rail("bomb");
        raised.name = "Aft Left Bay";
        foreach (string name in DroneBays.HydraPairs) Encyclopedia.WeaponLookup[name] = Option("FQ-102 Hydra (A2A) x2", 36f, name);
        HardpointSet mercator = Rail(q4d, "Msp_UCAV1_Swarm", DroneBays.HydraPairs[0], DroneBays.HydraPairs[1]), pods = Rail("bomb");
        Func<bool> installed = DroneBays.HydrasReturn;
        DroneBays.HydrasReturn = () => false;
        Carrier(DroneBays.Praetor, praetor);
        Carrier(DroneBays.Mercator, mercator, pods);
        Carrier(DroneBays.Mercator75, raised, tail);
        DroneBays.AddOptions(book);
        Same("Classes", DroneBays.Returning().Count(), 11);
        Same("Praetor, classes", Keys(praetor), bomber + " " + classes + hydras);
        Same("C-31F, classes", Keys(front), q4d + all + " " + classes);
        Same("MC-260, no classes", chimera.weaponOptions.Count, 7);
        Same("B-75", Keys(raised) + "|" + Keys(tail), "bomb " + string.Join(" ", DroneBays.Stock) + " " + classes + "|bomb");
        Same("Drones added twice, with classes", DroneBays.AddOptions(book), 0);
        WeaponMount[] offered = praetor.weaponOptions.Append(Option("Q-4D (Fighter)", 18f, "baanish_centurion_Aryx_UCAV1_internal_Fighter_forward")).ToArray();
        Same("Praetor, left out", string.Join(" ", offered.Where(mount => DroneBays.IsLeftOut(offered, mount)).Select(mount => mount.jsonKey)), hydras.Trim() + " baanish_centurion_Aryx_UCAV1_internal_Fighter_forward");
        offered = praetor.weaponOptions.Concat(new[] { Option("Q-4D (Beacon)", 18f, "baanish_q4l_beacon_internal"), Option("Q-4D (Volley)", 18f, "baanish_q4d_volley_internal") }).ToArray();
        Same("Armory's own aircraft, left out", offered.Count(mount => mount.jsonKey.StartsWith("baanish_q4") && DroneBays.IsLeftOut(offered, mount)), 2);

        // With Drone Orders 1.3.0 the Hydra comes back too, one in each place.
        Same("C-75, no Hydra that is lost", string.Join(" ", mercator.weaponOptions.Where(mount => !DroneBays.IsLeftOut(mercator.weaponOptions.ToArray(), mount)).Select(mount => mount.jsonKey)), q4d + " Msp_UCAV1_Swarm");
        DroneBays.HydrasReturn = () => true;
        DroneBays.AddOptions(book);
        Same("C-75, Hydras", string.Join(" ", mercator.weaponOptions.Where(mount => !DroneBays.IsLeftOut(mercator.weaponOptions.ToArray(), mount)).Select(mount => mount.jsonKey)), q4d + " Msp_UCAV1_Swarm" + hydras);
        Same("C-75, pods", Keys(pods), "bomb");
        Same("B-75, Hydras", Keys(raised).EndsWith(hydras) && Keys(tail) == "bomb", true);
        Same("Praetor, Hydras stay", praetor.weaponOptions.Any(mount => DroneBays.IsLeftOut(praetor.weaponOptions.ToArray(), mount)), false);
        Same("Drones added twice, with Hydras", DroneBays.AddOptions(book), 0);
        // And the small Mantis from 1.3.7 on, only where it comes back.
        Func<bool> mantises = DroneBays.MantisesReturn;
        foreach (string key in DroneBays.Mantises) Encyclopedia.WeaponLookup[key] = Option("MQ-53L Mantis (AGM)", 6f, key);
        DroneBays.MantisesReturn = () => false;
        Same("No Mantis that is lost", DroneBays.AddOptions(book), 0);
        DroneBays.MantisesReturn = () => true;
        Same("Mantises added", DroneBays.AddOptions(book), 8);
        string small = " " + string.Join(" ", DroneBays.Mantises);
        foreach (HardpointSet station in new[] { front, praetor, mercator, raised })
            Same("Mantises on " + Keys(station).Split(' ')[0], Keys(station).EndsWith(small) && !station.weaponOptions.Any(mount => DroneBays.Mantises.Contains(mount.jsonKey) && DroneBays.IsLeftOut(station.weaponOptions.ToArray(), mount)), true);
        Same("MC-260 and Centurion without", chimera.weaponOptions.Concat(centurion.weaponOptions).Any(mount => DroneBays.Mantises.Contains(mount.jsonKey)), false);
        DroneBays.MantisesReturn = mantises;
        DroneBays.HydrasReturn = installed;
        Same("Bastion drones fit side by side", BastionDrones.Side >= BastionDrones.HalfWidth && BastionDrones.Side + BastionDrones.HalfWidth <= 3.04f, true);
        Same("Bastion drones fit in height", BastionDrones.Height + BastionDrones.Bottom >= BastionRacks.Floor && BastionDrones.Height + BastionDrones.Top <= BastionRacks.Ceiling, true);
        Same("Bastion drones fit in length", BastionDrones.HalfLength <= BastionRacks.HalfLengthEnds, true);

        // StarFront's answers go where one AShM-300 fits, on strong aircraft only, and nowhere without StarFront.
        var settings = (Settings)AccessTools.Field(typeof(Plugin), "settings").GetValue(null);
        Encyclopedia.WeaponLookup[Counters.Pylon] = Option("AShM-300", 2f, Counters.Pylon);
        HardpointSet wing = Rail(Counters.Pylon), belly = Rail("bomb"), real = Rail(Counters.Pylon), light = Rail(Counters.Pylon), raptor = Rail(Counters.Pylon);
        Carrier("X02S_StrikeWyvern", wing, belly);
        Carrier("F35A_Vector2080", real);
        Carrier("Aryx_F16M_KingViper", light);
        Carrier("Aryx_F22E_StrikeRaptor", raptor);
        Same("Without StarFront", Counters.AddOptions(book, settings), 0);
        foreach (string key in Counters.Racks) Encyclopedia.WeaponLookup[key] = Option("StarFront", 18f, key);
        Same("Counters added", Counters.AddOptions(book, settings), 2);
        Same("Counters added twice", Counters.AddOptions(book, settings), 0);
        Same("Counters, superplane", Keys(wing) + "|" + Keys(belly), Counters.Pylon + " " + string.Join(" ", Counters.Racks) + "|bomb");
        Same("Counters, F-16M", Keys(light), Counters.Pylon);
        Same("Counters, F-22E", Keys(raptor), Counters.Pylon);
        Same("Display name", DroneBays.ShortName("FQ-102 Hydra (A2A)"), "HYDRA A2A");

        MountedUnit from = New<MountedUnit>(), to = New<MountedUnit>();
        string[] rail = { "railLength", "railSpeed", "railDelay" };
        for (int i = 0; i < rail.Length; i++) AccessTools.Field(typeof(MountedUnit), rail[i]).SetValue(from, i + 1f);
        DroneBays.CopyRelease(from, to);
        Same("Release", string.Join("/", rail.Select(name => AccessTools.Field(typeof(MountedUnit), name).GetValue(to))), "1/2/3");

        if (payload != null)
        {
            foreach (string key in DroneBays.Hammerheads.Concat(DroneBays.Hydras).Append(q4d))
            {
                WeaponMount mount = Encyclopedia.WeaponLookup[key];
                Same(key + " accepted", AccessTools.Method(payload, "IsDropKey").Invoke(null, new object[] { key }), true);
                Same(key + " racks", AccessTools.Method(payload, "Racks").Invoke(null, new object[] { mount }), 4);
            }
            Same("Other weapon refused", AccessTools.Method(payload, "IsDropKey").Invoke(null, new object[] { "bomb" }), false);
            Same("Hydra name", AccessTools.Method(payload, "Caption").Invoke(null, new object[] { Encyclopedia.WeaponLookup[DroneBays.Hydras[0]] }), "FQ-102 Hydra (A2A) x4");
            MethodInfo display = AccessTools.Method(Loaded("C31", "C31Displays"), "RefreshConfiguration");
            Same("Cockpit display patched", PatchProcessor.GetCurrentInstructions(display).Count(line => line.operand is MethodInfo called && called.Name == "Label" && called.DeclaringType == typeof(DroneBays)), 1);
        }
        Console.WriteLine(payload != null ? "C-31F: checked" : "C-31F: not found, skipped");
    }

    // Boxes in metres, as measured from the racks in the game's files. Measuring itself needs Unity.
    static void BayChecks(WeaponMount[] none)
    {
        Same("Four AIM-120D fit", F35Bays.Fits(new Vector3(0.65f, 0.65f, 3.66f)), true);
        Same("Two AGM-68 fit", F35Bays.Fits(new Vector3(1.04f, 0.49f, 2.47f)), true);
        Same("Four AGM-68 are too high", F35Bays.Fits(new Vector3(1.09f, 1.05f, 2.47f)), false);
        Same("Four IRM-S2 are too wide", F35Bays.Fits(new Vector3(1.13f, 0.23f, 2.55f)), false);

        Near("Already inside", F35Bays.IntoBay(new Vector3(0.6f, -0.8f, 0f), new Vector3(1.2f, -0.3f, 2f), 1), 0f, 0f, 0f);
        Near("Up and inwards", F35Bays.IntoBay(new Vector3(0.6f, -0.95f, 0f), new Vector3(1.48f, -0.3f, 3.15f), 1), -0.1f, 0.1f, -0.1f);
        Near("Left bay", F35Bays.IntoBay(new Vector3(-1.48f, -0.95f, 0f), new Vector3(-0.6f, -0.3f, 2f), -1), 0.1f, 0.1f, 0f);
        Near("Too big is centred", F35Bays.IntoBay(new Vector3(0f, -1f, 0f), new Vector3(1.2f, 0f, 2f), 1), 0.255f, 0.1f, 0f);

        WeaponMount small = Option("AGM-68 x2", rack: "agm2", ammo: 2), large = Option("AGM-68 x4", rack: "agm4", ammo: 4);
        var known = (Dictionary<WeaponMount, bool>)AccessTools.Field(typeof(F35Bays), "tooBig").GetValue(null);
        known[small] = false;
        known[large] = true;
        HardpointSet other = Station("Fighter1", none, small, large);
        other.hardpoints[0].bayDoors = new BayDoor[2];
        foreach (string key in new[] { "F35A_Vector2080", "MY_F35B" })
        {
            HardpointSet wing = Station(key, none, small, large), bay = Station(key, none, small, large);
            bay.hardpoints[0].bayDoors = new BayDoor[2];
            Same(key + " bay", Offered(bay), "- agm2");
            Same(key + " wing", Offered(wing), "- agm2 agm4");
        }
        Same("Bay of another aircraft", Offered(other), "- agm2 agm4");
    }

    static void Near(string what, Vector3 actual, float x, float y, float z)
    {
        if (Math.Abs(actual.x - x) + Math.Abs(actual.y - y) + Math.Abs(actual.z - z) > 0.001f) failures.Add($"{what}: {actual.x}, {actual.y}, {actual.z}, expected {x}, {y}, {z}");
    }

    /// <summary>The speed in km/h at which an aircraft with this listed top speed and these engines is warned, if its gauge came with that limit.</summary>
    static int OverspeedKmh(string key, float listed, float engines, float gauge)
    {
        var aircraft = New<AircraftDefinition>();
        aircraft.jsonKey = key;
        aircraft.aircraftInfo = new AircraftInfo { maxSpeed = listed };
        return (int)Math.Round(Overspeed.Limit(aircraft, engines / 3.6f, gauge / 3.6f) * 3.6f);
    }

    static Type Loaded(string assembly, string type)
    {
        return AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith(assembly))
            .SelectMany(AccessTools.GetTypesFromAssembly).FirstOrDefault(t => t.Name == type);
    }

    // The mod's own function, run on an F-35A with no hardpoints: it must still give the clean value.
    static void F35(Type driver)
    {
        var plane = New<Aircraft>();
        var definition = New<AircraftDefinition>();
        definition.jsonKey = "F35A_Vector2080";
        AccessTools.Field(typeof(Unit), "definition").SetValue(plane, definition);
        AccessTools.Method(driver, "Signature").Invoke(null, new object[] { plane });
        Same("F-35A clean RCS", plane.RCS, 0.001f);
        List<CodeInstruction> code = PatchProcessor.GetCurrentInstructions(AccessTools.Method(driver, "Signature"));
        Same("F-35A per rack", code.Count(line => line.operand is MethodInfo called && called.Name == "AtLeastOurs"), 1);
        MethodInfo share = AccessTools.Method(typeof(OtherMods), "AtLeastOurs");
        Same("F-35A, small store", share.Invoke(null, new object[] { 0.0015f }), 0.01f);
        Same("F-35A, big store", share.Invoke(null, new object[] { 0.02f }), 0.02f);
        Same("F-35A cap lifted", code.Count(line => line.operand is float f && f == float.MaxValue), 1);
    }

    sealed class Echo : BepInEx.Logging.ILogListener
    {
        public void LogEvent(object sender, BepInEx.Logging.LogEventArgs line) { Console.WriteLine($"[{line.Level}] {line.Data}"); }
        public void Dispose() { }
    }
}
