using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// Turns what happens in any mission into the general pack's events. Losses, captures, launches and the end of
    /// the mission arrive from the game's own calls; only the player's own state and the ace squadrons are looked
    /// at, once a second.
    /// </summary>
    internal static class BattleWatch
    {
        /// <summary>Blast yield in kg above which a missile is something everybody talks about: about 20 kt.</summary>
        private const float HeavyYield = 20e6f;
        private const float SavedRange = 6000f;

        private static readonly Battle battle = new Battle();
        private static readonly HashSet<PersistentID> heavy = new HashSet<PersistentID>();
        /// <summary>Behind an enemy pilot, and no farther away than this, the player worries them. In metres, and seconds.</summary>
        private const float ChaseRange = 2500f, ChaseTime = 4f;

        private static float nextLook, quietSince, startedAt, chasedFor;
        private static bool flying, lost, fuelTold, ended;

        public static void Reset()
        {
            battle.Reset();
            heavy.Clear();
            nextLook = 0f;
            quietSince = startedAt = Speech.Clock;
            chasedFor = 0f;
            flying = lost = fuelTold = ended = false;
            Listener.Reset();
            AceWatch.Reset();
            RtsWatch.Reset();
            SquadWatch.Reset();
            DroneWatch.Reset();
            ShipCalls.NewMission();
        }

        private static bool Playing(out FactionHQ ours)
        {
            ours = null;
            return Speech.On && Listener.Side(out ours);
        }

        // ---------- once a frame, does something once a second ----------

        public static void Update()
        {
            float now = Speech.Clock;
            if (now < nextLook) return;
            nextLook = now + 1f;
            if (!Playing(out FactionHQ ours) || ended) return;
            AceWatch.Look(ours);
            RtsWatch.Look(battle.Verdict);
            SquadWatch.Look(ours);
            Me(now);
            if (now - quietSince > (Plugin.Reactions.Value == Amount.Low ? 600f : 300f))
            {
                quietSince = now;
                Quiet();
            }
        }

        private static void Me(float now)
        {
            if (!GameManager.GetLocalAircraft(out Aircraft me) || me == null || me.disabled)
            {
                flying = false;
                return;
            }
            if (!flying && me.radarAlt > 30f)
            {
                flying = true;
                fuelTold = false;
                if (lost) Tell.About("player.back");
                lost = false;
            }
            if (flying && !fuelTold && me.fuelLevel < 0.15f && me.radarAlt > 100f)
            {
                fuelTold = true;
                Tell.About("player.fuel");
            }
            Aircraft prey = flying && Listener.Side(out FactionHQ ours) ? Chased(me, ours) : null;
            chasedFor = prey == null ? 0f : chasedFor + 1f;
            if (chasedFor == ChaseTime) Tell.From("enemy.chased", prey);
        }

        /// <summary>The enemy whose tail the player is on, or null.</summary>
        private static Aircraft Chased(Aircraft me, FactionHQ ours)
        {
            foreach (Aircraft other in UnitRegistry.allAircraft)
            {
                if (other == null || other.disabled || other.NetworkHQ == null || other.NetworkHQ == ours || other.Player != null || other.radarAlt < 30f || AceWatch.IsAce(other)) continue;
                Vector3 to = other.transform.position - me.transform.position;
                if (to.sqrMagnitude < ChaseRange * ChaseRange && Vector3.Angle(to, me.transform.forward) < 30f && Vector3.Angle(to, other.transform.forward) < 50f) return other;
            }
            return null;
        }

        /// <summary>Small talk, when nothing has happened for a while. Which of them speaks changes each time.</summary>
        private static void Quiet()
        {
            Tell.About(Night && UnityEngine.Random.Range(0, 3) == 0 ? "quiet.night" : "quiet");
        }

        private static bool Night
        {
            get
            {
                LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
                return level != null && (level.timeOfDay < 5f || level.timeOfDay > 20.5f);
            }
        }

        // ---------- losses ----------

        private static void OnLoss(PersistentID killerId, PersistentID lostId, KillType type)
        {
            if (!Playing(out FactionHQ ours) || !UnitRegistry.TryGetPersistentUnit(lostId, out PersistentUnit lostUnit)) return;
            FactionHQ side = lostUnit.GetHQ();
            if (side == null || lostUnit.definition == null) return;
            quietSince = Speech.Clock;
            if (type == KillType.Missile)
            {
                if (heavy.Remove(lostId) && side != ours) Tell.Report("super.down", lostUnit.definition.unitName, lostUnit.unit);
                return;
            }
            UnitRegistry.TryGetPersistentUnit(killerId, out PersistentUnit killer);
            FactionHQ killerSide = killer?.GetHQ();
            if (killerSide == side) killer = null; // an accident is nobody's achievement
            var loss = new Loss
            {
                Time = Speech.Clock,
                Value = lostUnit.definition.value,
                Kind = KindOf(type),
                Ours = side == ours,
                ByPlayer = killer != null && killer.player != null && GameManager.IsLocalPlayer(killer.player),
                WasPlayer = lostUnit.player != null && GameManager.IsLocalPlayer(lostUnit.player),
                WasAce = AceWatch.IsAce(lostUnit.unit),
                WasDrone = Uncrewed.Is(lostUnit.definition)
            };
            if (loss.WasPlayer) lost = true;
            if (loss.Ours) SquadWatch.Lost(lostUnit.unit);
            if (loss.ByPlayer && !loss.Ours) Saved(lostUnit.unit, ours);
            if (loss.Ours && !loss.WasPlayer && loss.Kind == Kind.Aircraft && !loss.WasDrone && killer != null && AceWatch.IsAce(killer.unit))
                Tell.About("aces.kill", lostUnit.unit);
            foreach (string name in battle.Add(loss))
                if (name == "ship.lost") Tell.Report(name, lostUnit.unitName, lostUnit.unit);
                else Tell.About(name, lostUnit.unit);
        }

        private static Kind KindOf(KillType type)
        {
            switch (type)
            {
                case KillType.Aircraft: return Kind.Aircraft;
                case KillType.Ship: return Kind.Ship;
                case KillType.Building: return Kind.Building;
                default: return Kind.Vehicle;
            }
        }

        /// <summary>The player shot down something that was after one of ours: that one says thank you.</summary>
        private static void Saved(Unit threat, FactionHQ ours)
        {
            Unit saved = null;
            if (threat is Aircraft aircraft && aircraft.weaponManager != null)
            {
                foreach (Unit target in aircraft.weaponManager.GetTargetList())
                    if (target != null && !target.disabled && target.NetworkHQ == ours && !target.IsLocalPlayer) { saved = target; break; }
            }
            else if (threat != null)
            {
                foreach (WeaponStation station in threat.weaponStations)
                {
                    Unit target = station?.GetStationTarget();
                    if (target != null && !target.disabled && target.NetworkHQ == ours && !target.IsLocalPlayer) { saved = target; break; }
                }
            }
            if (saved == null || (saved.transform.position - threat.transform.position).sqrMagnitude > SavedRange * SavedRange) return;
            Tell.From("player.saved", saved);
        }

        // ---------- the game's calls ----------

        public static void Install(Harmony harmony)
        {
            Events.Patch(harmony, typeof(MessageManager), Events.Body(typeof(MessageManager), "RpcKillMessage"), prefix: nameof(Killed), ours: typeof(BattleWatch));
            Events.Patch(harmony, typeof(Airbase), "CaptureFaction", prefix: nameof(BeforeCapture), postfix: nameof(Captured), ours: typeof(BattleWatch));
            Events.Patch(harmony, typeof(FactionHQ), Events.Body(typeof(FactionHQ), "RpcExclusionZone"), prefix: nameof(Launched), ours: typeof(BattleWatch));
            Events.Patch(harmony, typeof(Missile), Events.Body(typeof(Missile), "RpcDetonate"), prefix: nameof(Detonated), ours: typeof(BattleWatch));
            Events.Patch(harmony, typeof(FactionHQ), Events.Body(typeof(FactionHQ), "RpcDeclareEndGame"), prefix: nameof(Finished), ours: typeof(BattleWatch));
        }

        private static void Killed(PersistentID killerID, PersistentID killedID, KillType killedType) =>
            Tell.Guard(() => OnLoss(killerID, killedID, killedType));

        private static void BeforeCapture(Airbase __instance, out FactionHQ __state) => __state = __instance.CurrentHQ;

        private static void Captured(Airbase __instance, FactionHQ newHQ, FactionHQ __state) => Tell.Guard(() =>
        {
            // The first seconds of a mission hand every base to its owner; a ship's deck goes down with the ship.
            if (__state == newHQ || __instance.AttachedAirbase || Speech.Clock < startedAt + 20f || !Playing(out FactionHQ ours)) return;
            Vector3 at = __instance.center != null ? __instance.center.position : __instance.transform.position;
            if (newHQ == ours && SquadWatch.Took(at)) Radio.Report("base.taken", __instance.SavedAirbase?.DisplayName, null, at);
            else if (newHQ == ours) Tell.Report("base.taken", __instance.SavedAirbase?.DisplayName, null, at);
            else if (__state == ours) Tell.Report("base.lost", __instance.SavedAirbase?.DisplayName, null, at);
        });

        /// <summary>A missile this heavy warns its own side to keep away; the game tells every player's computer.</summary>
        private static void Launched(FactionHQ __instance, NuclearOption.ExclusionZone exclusionZone) => Tell.Guard(() =>
        {
            if (!Playing(out FactionHQ ours) || !UnitRegistry.TryGetUnit(exclusionZone.sourceId, out Missile missile)
                || missile.GetYield() < HeavyYield || !heavy.Add(exclusionZone.sourceId)) return;
            quietSince = Speech.Clock;
            Tell.Report(__instance == ours ? "super.ours" : "super.theirs", missile.definition != null ? missile.definition.unitName : null, missile);
            if (__instance == ours) Tell.About("enemy.super");
        });

        private static void Detonated(Missile __instance, bool armed)
        {
            if (heavy.Count > 0 && heavy.Remove(__instance.persistentID) && armed) Tell.Guard(() => Tell.About("super.hit"));
        }

        private static void Finished(FactionHQ __instance, NuclearOption.SavedMission.Outcomes.EndType endType) => Tell.Guard(() =>
        {
            if (ended || GameManager.gameResolution != GameResolution.Ongoing || !Playing(out FactionHQ ours)) return;
            ended = true;
            bool won = __instance == ours == (endType == NuclearOption.SavedMission.Outcomes.EndType.Victory);
            Tell.About(won ? "win" : "lose");
        });
    }
}
