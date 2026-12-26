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
        internal readonly MethodInfo SpawnInner, PickAirframe, PickLoadout, PickSquadron, BoostFlares;

        private readonly Type squadron;
        private readonly FieldInfo tier, aircraft, loadout, folder, handmade, returning, lead, callsign, memberLoadout, launched, maxTier;
        private readonly Func<AircraftDefinition, bool> jetAllowed;
        private readonly Func<AircraftDefinition, WeaponMount, bool> weaponAllowed;
        private readonly Func<WeaponInfo, bool> airMissile, radarMissile;

        internal AcesHigh(Assembly mod)
        {
            Type spawner = Find(mod, "AceSpawner"), encounters = Find(mod, "Encounters"), checklist = Find(mod, "AirframeChecklist");
            Type member = Find(mod, "MemberDef");
            squadron = Find(mod, "SquadronDef");
            SpawnInner = Method(spawner, "SpawnInner", "def", "encounterIndex");
            PickAirframe = Method(spawner, "PickAirframe", "def");
            PickLoadout = Method(spawner, "PickLoadout", "def", "airframe", "enemy", "fuel", "member", "role");
            PickSquadron = Method(encounters, "PickSquadron");
            BoostFlares = Method(Find(mod, "AceFlight"), "BoostFlares", "aircraft", "multiplier");
            tier = Field(squadron, "Tier");
            aircraft = Field(squadron, "Aircraft");
            loadout = Field(squadron, "Loadout");
            folder = Field(squadron, "Folder");
            handmade = Field(squadron, "Handmade");
            returning = Field(squadron, "Returning");
            lead = Field(member, "Lead");
            callsign = Field(member, "Callsign");
            memberLoadout = Field(member, "Loadout");
            launched = Field(encounters, "_count");
            maxTier = Field(Find(mod, "Plugin"), "MaxTier");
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
        internal bool Returning(object def) => returning.GetValue(def) != null;
        internal string Folder(object def) => (string)folder.GetValue(def) ?? "";
        internal JToken Loadout(object def) => (JToken)loadout.GetValue(def);
        internal JToken MemberLoadout(object member) => (JToken)memberLoadout.GetValue(member);
        internal bool Lead(object member) => (bool)lead.GetValue(member);
        internal string Callsign(object member) => (string)callsign.GetValue(member);

        internal bool Allowed(AircraftDefinition jet) => jetAllowed(jet);
        internal bool Allowed(AircraftDefinition jet, WeaponMount mount) => weaponAllowed(jet, mount);
        internal bool IsAirMissile(WeaponInfo info) => airMissile(info);
        internal bool IsRadarMissile(WeaponInfo info) => radarMissile(info);

        private static Type Find(Assembly mod, string name) => mod.GetType("NOAcesHigh." + name, true);

        private static FieldInfo Field(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.Name, name);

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
