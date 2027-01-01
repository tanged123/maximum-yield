using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json.Linq;

namespace AceTiers
{
    /// <summary>
    /// Everything this plugin uses of NO Aces High, looked up by name because none of it is public. If an update
    /// renames something, the constructor throws and Ace Tiers stays off, so Aces High works as its author made it.
    /// </summary>
    internal sealed class AcesHigh
    {
        internal readonly Assembly Mod;
        internal readonly MethodInfo SpawnInner, PickAirframe, PickLoadout, PickSquadron, BoostFlares, RetreatMember, Despawn;

        private readonly Type squadron;
        private readonly FieldInfo title, encounterTitle;
        private readonly FieldInfo tier, aircraft, loadout, folder, handmade, returning, lead, callsign, memberLoadout, pilots, launched, maxTier;
        private readonly FieldInfo members, mission, memberAircraft, memberCallsign, alive, role, vital;
        private readonly MethodInfo setRole, isAttacker;
        private readonly object hunt, fighter;
        private readonly Func<AircraftDefinition, bool> jetAllowed;
        private readonly Func<AircraftDefinition, WeaponMount, bool> weaponAllowed;
        private readonly Func<WeaponInfo, bool> airMissile, radarMissile;
        private readonly Func<Aircraft, object> encounterOf;
        private readonly Func<Aircraft, bool> attacks, leaving;
        private readonly Func<AircraftDefinition, bool> cannotHunt;

        internal AcesHigh(Assembly mod)
        {
            Mod = mod;
            Type spawner = Find(mod, "AceSpawner"), encounters = Find(mod, "Encounters"), checklist = Find(mod, "AirframeChecklist");
            Type member = Find(mod, "MemberDef");
            squadron = Find(mod, "SquadronDef");
            SpawnInner = Method(spawner, "SpawnInner", "def", "encounterIndex");
            PickAirframe = Method(spawner, "PickAirframe", "def");
            PickLoadout = Method(spawner, "PickLoadout", "def", "airframe", "enemy", "fuel", "member", "role");
            PickSquadron = Method(encounters, "PickSquadron");
            BoostFlares = Method(Find(mod, "AceFlight"), "BoostFlares", "aircraft", "multiplier");
            RetreatMember = Method(encounters, "RetreatMember", "aircraft", "lineKey");
            Despawn = Method(encounters, "Despawn", "aircraft");
            tier = Field(squadron, "Tier");
            title = Field(squadron, "Title");
            aircraft = Field(squadron, "Aircraft");
            loadout = Field(squadron, "Loadout");
            folder = Field(squadron, "Folder");
            handmade = Field(squadron, "Handmade");
            returning = Field(squadron, "Returning");
            pilots = Field(squadron, "Members");
            lead = Field(member, "Lead");
            callsign = Field(member, "Callsign");
            memberLoadout = Field(member, "Loadout");
            launched = Field(encounters, "_count");
            maxTier = Field(Find(mod, "Plugin"), "MaxTier");

            Type encounter = Find(mod, "ActiveEncounter"), ace = Find(mod, "AceMember"), roles = Find(mod, "Roles"), aceRole = Find(mod, "AceRole");
            encounterTitle = Field(encounter, "Title");
            members = Field(encounter, "Members");
            mission = Field(encounter, "Mission");
            memberAircraft = Field(ace, "Aircraft");
            memberCallsign = Field(ace, "Callsign");
            alive = Field(ace, "Alive");
            role = Field(ace, "Role");
            vital = Field(ace, "Vital");
            hunt = Enum.Parse(Find(mod, "AceMission"), "Hunt");
            fighter = Enum.Parse(aceRole, "Fighter");
            setRole = Method(roles, "Set");
            isAttacker = AccessTools.DeclaredMethod(roles, "IsAttacker", new[] { aceRole }) ?? throw new MissingMethodException(roles.Name, "IsAttacker");
            encounterOf = Call<Func<Aircraft, object>>(encounters, "EncounterOf", typeof(Aircraft));
            leaving = Call<Func<Aircraft, bool>>(encounters, "IsEgressing", typeof(Aircraft));
            attacks = Call<Func<Aircraft, bool>>(roles, "IsAttacker", typeof(Aircraft));
            cannotHunt = Call<Func<AircraftDefinition, bool>>(roles, "CannotHunt", typeof(AircraftDefinition));

            jetAllowed = Call<Func<AircraftDefinition, bool>>(checklist, "IsAirframeAllowed", typeof(AircraftDefinition));
            weaponAllowed = Call<Func<AircraftDefinition, WeaponMount, bool>>(checklist, "IsWeaponAllowed", typeof(AircraftDefinition), typeof(WeaponMount));
            airMissile = Call<Func<WeaponInfo, bool>>(spawner, "IsAirToAirMissile", typeof(WeaponInfo));
            radarMissile = Call<Func<WeaponInfo, bool>>(spawner, "IsRadarMissile", typeof(WeaponInfo));
        }

        internal int Launched => (int)launched.GetValue(null);
        internal int MaxTier => ((BepInEx.Configuration.ConfigEntry<int>)maxTier.GetValue(null)).Value;

        internal object NewSquadron() => Activator.CreateInstance(squadron, true);
        internal int? Tier(object def) => (int?)tier.GetValue(def);
        internal void SetTier(object def, int value) => tier.SetValue(def, (int?)value);
        internal List<string> Aircraft(object def) => (List<string>)aircraft.GetValue(def);
        internal bool Handmade(object def) => (bool)handmade.GetValue(def);
        /// <summary>Pilots named in a squadron file. 0 when the mod makes them up.</summary>
        internal int Pilots(object def) => (pilots.GetValue(def) as System.Collections.ICollection)?.Count ?? 0;
        internal bool Returning(object def) => returning.GetValue(def) != null;
        internal string Folder(object def) => (string)folder.GetValue(def) ?? "";
        internal JToken Loadout(object def) => (JToken)loadout.GetValue(def);
        internal JToken MemberLoadout(object member) => (JToken)memberLoadout.GetValue(member);
        internal bool Lead(object member) => (bool)lead.GetValue(member);
        internal string Callsign(object member) => (string)callsign.GetValue(member);

        /// <summary>The squadron's flight in the air, and this aircraft's pilot in it. Null when it is in none.</summary>
        internal object Encounter(Aircraft aircraft) => encounterOf(aircraft);
        internal object Member(object encounter, Aircraft aircraft) =>
            encounter == null ? null : Members(encounter).FirstOrDefault(member => ReferenceEquals(memberAircraft.GetValue(member), aircraft));
        internal string CallsignInFlight(object member) => (string)memberCallsign.GetValue(member);
        /// <summary>Out of the fight without being shot down.</summary>
        internal void NotLost(object member) => alive.SetValue(member, false);
        /// <summary>On its way off the map, or already out of its squadron.</summary>
        internal bool Leaving(Aircraft aircraft) => leaving(aircraft);
        internal bool Attacks(Aircraft aircraft) => attacks(aircraft);
        internal bool CanFight(AircraftDefinition jet) => !cannotHunt(jet);
        /// <summary>A flight that is only there to guard one aircraft.</summary>
        internal bool Convoy(object encounter) => Members(encounter).Any(member => (bool)vital.GetValue(member));

        /// <summary>This pilot goes after the player from now on. So does the whole flight once nobody in it attacks the ground.</summary>
        internal void MakeFighter(object encounter, object member, Aircraft aircraft)
        {
            role.SetValue(member, fighter);
            setRole.Invoke(null, new[] { aircraft, fighter });
            if (!Members(encounter).Any(StillAttacks)) mission.SetValue(encounter, hunt);
        }

        /// <summary>This flight's aircraft that are still up, the leader first unless it was lost.</summary>
        internal IEnumerable<Aircraft> Flying(object encounter) =>
            Members(encounter).Where(member => (bool)alive.GetValue(member)).Select(member => (Aircraft)memberAircraft.GetValue(member)).Where(jet => jet != null && !jet.disabled);

        private bool StillAttacks(object member) =>
            (bool)alive.GetValue(member) && memberAircraft.GetValue(member) is Aircraft aircraft && aircraft != null && !aircraft.disabled &&
            !leaving(aircraft) && (bool)isAttacker.Invoke(null, new[] { role.GetValue(member) });

        private IEnumerable<object> Members(object encounter) => ((System.Collections.IEnumerable)members.GetValue(encounter)).Cast<object>();

        internal bool Allowed(AircraftDefinition jet) => jetAllowed(jet);
        internal bool Allowed(AircraftDefinition jet, WeaponMount mount) => weaponAllowed(jet, mount);
        internal bool IsAirMissile(WeaponInfo info) => airMissile(info);
        internal bool IsRadarMissile(WeaponInfo info) => radarMissile(info);

        private static Type Find(Assembly mod, string name) => mod.GetType("NOAcesHigh." + name, true);

        private static FieldInfo Field(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.Name, name);

        /// <summary>The mod invents a tagline for a hand-made squadron that has none. This takes it away again.</summary>
        internal void KeepUntitled(object def, object encounter)
        {
            bool written = (bool)handmade.GetValue(def) || returning.GetValue(def) != null;
            if (encounter != null && written && string.IsNullOrWhiteSpace((string)title.GetValue(def))) encounterTitle.SetValue(encounter, "");
        }

        private static MethodInfo Method(Type type, string name, params string[] parameters)
        {
            MethodInfo method = AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);
            string missing = parameters.FirstOrDefault(wanted => method.GetParameters().All(parameter => parameter.Name != wanted));
            return missing == null ? method : throw new MissingMethodException(type.Name, $"{name}({missing})");
        }

        private static T Call<T>(Type type, string name, params Type[] parameters) where T : Delegate
        {
            MethodInfo method = AccessTools.DeclaredMethod(type, name, parameters) ?? throw new MissingMethodException(type.Name, name);
            return (T)Delegate.CreateDelegate(typeof(T), method);
        }
    }
}
