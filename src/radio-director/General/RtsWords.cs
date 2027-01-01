using System.Collections.Generic;
using System.Linq;

namespace RadioDirector.Battlefield
{
    /// <summary>What Theater Command reports, in the RTS pack's words. Without the game, so that check/battle can try it.</summary>
    internal static class RtsWords
    {
        // The unit that got the order answers it.
        private static readonly Dictionary<string, string> answers = new Dictionary<string, string>
        {
            { "order.move", "order.move" }, { "order.patrol", "order.move" }, { "order.attack", "order.attack" }, { "order.shell", "order.attack" },
            { "order.capture", "order.capture" }, { "order.hold", "order.hold" }, { "order.guard", "order.hold" },
            { "order.retreat", "order.retreat" }, { "order.done", "order.done" },
            { "order.drones.send", "order.drones.send" }, { "order.drones.keep", "order.drones.keep" }, { "order.drones.recall", "order.drones.recall" }
        };

        // What a carrier's pilot tells the commander about its drones, by the names of Drone Orders. The rest is the pilot's own business.
        private static readonly Dictionary<string, string> drones = new Dictionary<string, string>
        {
            { "away", "drones.away" }, { "lost", "drones.lost" }, { "aboard", "drones.aboard" }, { "last", "drones.last" }
        };

        // The operations room tells the commander. A purchase is announced when it arrives, not when it is paid.
        private static readonly Dictionary<string, string> reports = new Dictionary<string, string>
        {
            { "order.failed", "order.fail" }, { "build.started", "built.start" }, { "build.finished", "built.done" }, { "build.lost", "built.lost" },
            { "unit.ready", "bought" }, { "money.short", "nofunds" }, { "base.attacked", "base.attack" }
        };

        // The enemy commander comments on the battle as well.
        private static readonly Dictionary<string, string> taunts = new Dictionary<string, string>
        {
            { "turn.lose", "taunt.win" }, { "turn.win", "taunt.lose" }, { "super.theirs", "taunt.super" }, { "win", "taunt.end" }
        };

        // What a line may name, by the names that Theater Command and the game use. Whatever is missing gets a general line.
        private static readonly Dictionary<string, string> subjects = new Dictionary<string, string>
        {
            { "weapon", "BallisticMissiles MobileArtillery RocketArtillery FireControlNetworks ArtilleryMagazines AircraftMagazines "
                + "Autoloaders TankAmmoRacks QuickChangeBarrels ApcAmmoRacks RapidReloading BarrelCooling TankHunterRounds "
                + "PrecisionMunitions RapidFireMounts EscortMagazines CarrierMagazines SaturationSalvo LongRangeMissiles "
                + "CooledGunBarrels LongBurnMotors AgileSeekers" },
            { "airdef", "RadarGuidedSams StratolanceProgramme AirDefenceMagazines FlakMagazines IrSamMagazines RapidLaunchRails "
                + "PointDefence ProximityFuzes SeekerUpgrades IadsLink AegisUmbrella IntegratedAirDefence SamBatteryDrills "
                + "CloseInWeapons" },
            { "armour", "CompositeArmour SpacedArmour CompositeAirframes ArmouredGunCarriages ArmouredAaMounts HardenedSamHulls "
                + "ReinforcedAirframes ReactiveArmourKits HardenedShelters SplinterPlating ArmouredCitadels "
                + "ArmouredFlightDecks CivilDefence StressedAirframes" },
            { "economy", "RefineryOptimisation FuelEfficiency LeanUpkeep MunitionsContracts AirframeContracts WarBonds AssemblyLines "
                + "WarEconomy Logistics WarProfiteering SupplyChains WarBondsDrive MunitionEfficiency QuartermasterLedgers "
                + "NightShifts NavalProcurement" },
            { "sensor", "NavalSearchRadar SatelliteReconnaissance SignalsIntelligence RadarCalibration SensorSuites SpotterTeams "
                + "EarlyWarningPickets TrackFusion LongRangeOptics SatelliteTasking SensorFusion" },
            { "builders", "CombatEngineers EngineerVehicles Prefabrication EngineeringCorps ModularDocks Slipways" },
            { "super", "SuperweaponProgramme" },
            { "mine", "Mine" }, { "factory", "Factory FAC" }, { "dock", "NavalDock" }, { "lab", "ResearchLab" }, { "radar", "RDR" }, { "defence", "DEF" }
        }.SelectMany(s => s.Value.Split(' ').Select(word => (word, s.Key))).ToDictionary(s => s.word, s => s.Key);

        private static readonly Dictionary<string, string> vehicles = new Dictionary<string, string>
        {
            { "TRUCK", "truck" }, { "LCV", "truck" }, { "AFV", "tank" }, { "MBT", "tank" }, { "ART", "gun" }, { "IR_SAM", "sam" }, { "R_SAM", "sam" }
        };

        // Of the enemy's research only this is worth a word.
        private static readonly HashSet<string> alarming = new HashSet<string> { "weapon", "airdef", "sensor", "super" };

        internal const string Start = "taunt.start";

        /// <summary>The operations room's word on how the battle goes, now and then: 1 while winning, -1 while losing.</summary>
        public static string Standing(int verdict) => verdict > 0 ? "report.winning" : verdict < 0 ? "report.losing" : "report.even";

        /// <summary>What a line about this research or building may call it, or null.</summary>
        public static string Subject(string name) => name != null && subjects.TryGetValue(name, out string subject) ? subject : null;

        /// <summary>What a line may call a ground vehicle of this type of the game's, or null.</summary>
        public static string Vehicle(string type) => vehicles.TryGetValue(type, out string name) ? name : null;

        /// <summary>The event a carrier's pilot speaks about when this happens to one of its drones, or null.</summary>
        public static string Drones(string what) => drones.TryGetValue(what, out string name) ? name : null;

        /// <summary>The event the unit itself speaks about, or null.</summary>
        public static string Answer(string what) => answers.TryGetValue(what, out string name) ? name : null;

        /// <summary>
        /// The event the operations room speaks about, or null. Only research is reported from both sides; name is what
        /// Theater Command calls it, or null if it doesn't say.
        /// </summary>
        public static string Report(string what, bool ours, string name = null)
        {
            if (what == "research.done")
            {
                string subject = Subject(name);
                if (!ours && name != null && !alarming.Contains(subject ?? "")) return null;
                return (ours ? "research.ours" : "research.theirs") + (subject == "super" ? ".super" : "");
            }
            return ours && reports.TryGetValue(what, out string report) ? report : null;
        }

        /// <summary>What the enemy commander says to one of the battle's events, or null.</summary>
        public static string Taunt(string name) => taunts.TryGetValue(name, out string taunt) ? taunt : null;
    }
}
