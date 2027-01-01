// Runs the plugin's patches on the real FS-41 and F-35A code outside the game. Unity's native calls must be stubbed
// first with startup-check/Stub.cs. See ../README.md for the commands.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using BepInEx.Logging;
using CarrierFixes;
using HarmonyLib;
using UnityEngine;

internal static class Check
{
    private static readonly HashSet<object> Enabled = new HashSet<object>();
    private static readonly HashSet<object> Lost = new HashSet<object>();
    private static readonly HashSet<object> Triggers = new HashSet<object>();
    private static readonly Dictionary<object, float[]> Limits = new Dictionary<object, float[]>(); // Force, torque.
    private static readonly Dictionary<object, string> Names = new Dictionary<object, string>();
    private static readonly Dictionary<object, Vector3> Positions = new Dictionary<object, Vector3>();
    private static readonly Vector3 HullAt = new Vector3(1f, 2f, 3f);
    private static readonly List<string> Warnings = new List<string>();
    private static float speed;
    private static int failures;

    // args: folders to load DLLs from, then the FS-41, F-35A, J-20 and Eroge Naval Collection DLLs.
    private static int Main(string[] args)
    {
        string[] folders = args.Where(Directory.Exists).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.Combine(f, name + ".dll")).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        foreach (string dll in args.Where(File.Exists))
            LoadParts(Assembly.LoadFrom(dll));
        Run();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>The J-20 mod is one DLL that carries its plugins inside.</summary>
    private static void LoadParts(Assembly mod)
    {
        foreach (string name in mod.GetManifestResourceNames().Where(n => n.StartsWith("J20.Runtime.") && n.EndsWith(".dll")))
            using (Stream stream = mod.GetManifestResourceStream(name))
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                Assembly.Load(bytes.ToArray());
            }
    }

    private static void Run()
    {
        var log = new ManualLogSource("check");
        log.LogEvent += (_, e) =>
        {
            Console.WriteLine("  " + e.Level + ": " + e.Data);
            if (e.Level != LogLevel.Info) Warnings.Add(e.Data.ToString());
        };
        // BepInEx's settings need to know a game folder; nothing is written there that outlives run.sh.
        MethodInfo setPath = AccessTools.Method(typeof(BepInEx.Paths), "SetExecutablePath");
        setPath.Invoke(null, setPath.GetParameters().Select((_, i) => i == 0 ? (object)Path.GetFullPath("NuclearOption.exe") : null).ToArray());
        var config = new ConfigFile(Path.GetFullPath("check.cfg"), false);
        Plugin.SolidCatapultBoxes = config.Bind("a", "a", true);
        Plugin.CalmCatapultPilots = config.Bind("a", "l", true);
        Plugin.HookUpOnDeck = config.Bind("a", "b", true);
        Plugin.WholeF35Outside = config.Bind("a", "f", true);
        Plugin.StrongerJ36Gear = config.Bind("a", "d", true);
        Plugin.SturdyGear = config.Bind("a", "k", true);
        Plugin.HoldJointsWhenFar = config.Bind("a", "e", true);
        Plugin.RestStowedHook = config.Bind("a", "g", true);
        Plugin.LightsOnHull = config.Bind("a", "h", true);
        Plugin.LogGearBreaks = config.Bind("a", "c", true);
        Plugin.WeighPartsInPlace = config.Bind("a", "i", true);
        Plugin.HoldFurtherBack = config.Bind("a", "w", true);
        Plugin.LogBalance = config.Bind("a", "j", true);
        Plugin.LiftPartsInPlace = config.Bind("a", "m", true);
        FakeUnity();
        Plugin.Apply(new Harmony("check.fixes"), log);
        That(Warnings.Count == 0, "every patch finds its method and fields");

        That(HookAfter(1, 0f, 0f) == 0f, "F-35A on deck: hook stays up at spawn");
        Plugin.HookUpOnDeck.Value = false;
        That(HookAfter(1, 0f, 0f) > 0.9f, "setting off: hook starts down, as the mod's author made it");
        Plugin.HookUpOnDeck.Value = true;
        That(HookAfter(200, 100f, 70f) == 1f, "F-35A flying with gear down: hook comes down");

        That(!RestsAfter(false, 0.3f) && !RestsAfter(true, 0f), "a tail hook on its way up or down keeps moving");
        That(RestsAfter(false, -0.08f), "one that the ground pushed past its raised position rests");
        Plugin.RestStowedHook.Value = false;
        That(!RestsAfter(false, -0.08f), "setting off: it never does");
        Plugin.RestStowedHook.Value = true;

        That(LimitAfterAwake("Eroge_J36_Yulong", 0.19f) == 0.4f, "J-36: gear limit raised");
        That(LimitAfterAwake("Eroge_J36_Yulong", 0.6f) == 0.6f, "J-36: a higher limit is kept");
        That(LimitAfterAwake("Fighter1", 0.19f) == 0.19f, "other jets: gear limit unchanged");
        foreach (string key in new[] { "mig29_Fulcrum", "mig29smt_Fulcrum", "A10E_Thunderbolt" })
        {
            Gear strong = GearAfterAwake(key, 0.7f);
            That(Mathf.Abs(strong.Limit - 0.784f) < 0.001f && strong.Spring == 150f && strong.Damper == 15f, key + ": longer limit, stiffer springs and dampers");
        }
        Gear other = GearAfterAwake("Fighter1", 0.7f);
        That(other.Limit == 0.7f && other.Spring == 100f && other.Damper == 10f, "other jets: springs unchanged");
        Plugin.SturdyGear.Value = false;
        That(GearAfterAwake("mig29_Fulcrum", 0.7f).Spring == 100f, "setting off: the MiG-29's gear is the mod's own");
        Plugin.SturdyGear.Value = true;

        That(!OnAfterStart(new BoxCollider(), trigger: true), "enabled trigger box is switched off");
        That(OnAfterStart(new BoxCollider(), trigger: false), "solid box is left alone");
        That(OnAfterStart(new SphereCollider(), trigger: true), "other shapes are left alone");

        CheckCatapultPilots();
        CheckJoints();
        CheckJ20();
        CheckLights();
        CheckWeights();
        CheckLift();

        That(!InteriorOnAfterStart(), "F-35A seen from outside: interior off, so the nose gear and canopy show");
        Plugin.WholeF35Outside.Value = false;
        That(InteriorOnAfterStart(), "setting off: interior left on");
    }

    private static bool InteriorOnAfterStart()
    {
        var glass = new MeshRenderer();
        glass.enabled = true;
        CockpitView.AfterStart((Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft)), new Renderer[] { null, glass });
        return glass.enabled;
    }

    private static void CheckCatapultPilots()
    {
        Type taxi = AccessTools.TypeByName("Aryx_NavalInterceptor1.AryxAIPilotCatapultTaxiState");
        Type takeoff = AccessTools.TypeByName("Aryx_NavalInterceptor1.AryxAIPilotCatapultTakeoffState");
        foreach (Type state in new[] { taxi, takeoff })
        {
            string[] asks = CatapultPilot.AskOnlyWhatMatters(PatchProcessor.GetOriginalInstructions(AccessTools.Method(state, "FixedUpdateState")), AccessTools.Method(state, "FixedUpdateState"))
                .Where(c => c.operand is MethodInfo m && m.DeclaringType == typeof(CatapultPilot)).Select(c => ((MethodInfo)c.operand).Name).ToArray();
            That(asks.SequenceEqual(state == taxi ? new[] { "NeededCockpit", "LostShare" } : new[] { "LostShare" }), state.Name + ": its questions about damage go through the plugin");
        }

        var bump = new UnitPart.OnApplyDamage { impactDamage = 20f, hitPoints = 80f };
        That(!GivesUpAfter(taxi, bump), "catapult pilot: a bump on deck doesn't matter");
        That(GivesUpAfter(taxi, new UnitPart.OnApplyDamage { impactDamage = 60f, hitPoints = 40f }), "catapult pilot: a badly damaged cockpit does");
        That(GivesUpAfter(taxi, new UnitPart.OnApplyDamage { pierceDamage = 20f, hitPoints = 80f }), "catapult pilot: a hit by a weapon does");
        That(!GivesUpAfter(taxi, new UnitPart.OnApplyDamage { blastDamage = 0.2f, hitPoints = 99.8f }), "catapult pilot: a shell that fell far away doesn't");
        That(GivesUpAfter(taxi, new UnitPart.OnApplyDamage { impactDamage = 1f, hitPoints = 99f, detached = true }), "catapult pilot: a cockpit that came off does");

        That(LostShareWith(1f, 0f) == 0f, "catapult pilot: a lost cover of 1 kg doesn't matter");
        That(LostShareWith(900f, 0f) > 0f && LostShareWith(20f, 5f) > 0f, "catapult pilot: a lost engine or wing does");
        That(CatapultPilot.NeededCockpit() == 50f, "catapult pilot: a scratched cockpit is good enough");

        Plugin.CalmCatapultPilots.Value = false;
        That(GivesUpAfter(taxi, bump) && LostShareWith(1f, 0f) > 0f && CatapultPilot.NeededCockpit() == 100f, "setting off: they are the mod's own pilots again");
        Plugin.CalmCatapultPilots.Value = true;
    }

    /// <summary>Whether the mod's own taxiing pilot wants to leave after this damage.</summary>
    private static bool GivesUpAfter(Type type, UnitPart.OnApplyDamage damage)
    {
        object state = FormatterServices.GetUninitializedObject(type);
        AccessTools.Field(type, "aircraft").SetValue(state, NewJet());
        AccessTools.Method(type, "Taxi_OnTakeDamage").Invoke(state, new object[] { damage });
        return (bool)AccessTools.Field(type, "disembarking").GetValue(state);
    }

    /// <summary>What the pilot is told about a jet of 10 t with 50 square metres of wing that lost one part more.</summary>
    private static float LostShareWith(float mass, float wing)
    {
        Aircraft jet = NewJet();
        jet.partLookup = new List<UnitPart> { NewAeroPart(10000f, 50f, false), NewAeroPart(mass, wing, true) };
        var tracker = (PartDamageTracker)FormatterServices.GetUninitializedObject(typeof(PartDamageTracker));
        AccessTools.Field(typeof(PartDamageTracker), "aircraft").SetValue(tracker, jet);
        AccessTools.Field(typeof(PartDamageTracker), "detachedRatio").SetValue(tracker, 0.5f);
        return CatapultPilot.LostShare(tracker);
    }

    private static AeroPart NewAeroPart(float mass, float wing, bool isLost)
    {
        var part = (AeroPart)FormatterServices.GetUninitializedObject(typeof(AeroPart));
        part.mass = mass;
        AccessTools.Field(typeof(AeroPart), "wingArea").SetValue(part, wing);
        if (isLost) Lost.Add(part);
        return part;
    }

    private static Aircraft NewJet()
    {
        var jet = (Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft));
        ((Unit)jet).definition = (AircraftDefinition)FormatterServices.GetUninitializedObject(typeof(AircraftDefinition));
        jet.cockpit = (AeroPart)FormatterServices.GetUninitializedObject(typeof(AeroPart));
        return jet;
    }

    private static void CheckJoints()
    {
        Joint healthy = NewJoint(100f), hit = NewJoint(200f), cut = NewJoint(300f), unbreakable = NewJoint(float.PositiveInfinity);
        var all = new List<Joint> { healthy, hit, cut, unbreakable };
        var joints = new PartJoint[all.Count];
        for (int i = 0; i < joints.Length; i++)
            joints[i] = new PartJoint { joint = all[i] };
        var held = new HeldJoints();
        held.Hold(joints);
        That(all.Cast<object>().All(j => float.IsInfinity(Limits[j][0]) && float.IsInfinity(Limits[j][1])), "camera far: no joint can break");
        Limits[hit] = new[] { 50f, 60f };
        Limits[cut] = new[] { 0f, 0f };
        held.Hold(joints);
        That(float.IsInfinity(Limits[hit][0]), "camera far: a damaged joint is held again");
        That(Limits[cut][0] == 0f, "camera far: a joint the game cuts stays cut");
        held.Release();
        That(Limits[healthy][0] == 100f && Limits[healthy][1] == 100f, "camera back: limits as before");
        That(Limits[hit][0] == 50f && Limits[hit][1] == 60f, "camera back: a joint damaged meanwhile keeps its weaker limits");
        That(Limits[cut][0] == 0f && float.IsInfinity(Limits[unbreakable][0]), "camera back: cut and unbreakable joints unchanged");
    }

    /// <summary>Runs the J-20's own check on an empty object: it throws at once if it runs at all.</summary>
    private static void CheckJ20()
    {
        Type type = AccessTools.TypeByName("Reasonix.J20.AeroControl.NativeAssemblyContacts025");
        object contacts = FormatterServices.GetUninitializedObject(type);
        var jet = (Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft));
        AccessTools.Field(type, "aircraft").SetValue(contacts, jet);
        Func<bool> runs = () =>
        {
            try { AccessTools.Method(type, "Refresh").Invoke(contacts, null); return false; }
            catch (TargetInvocationException) { return true; }
        };
        That(runs(), "J-20 near the camera: it checks its joints itself");
        var held = (System.Collections.IDictionary)AccessTools.Field(typeof(JointHold), "Held").GetValue(null);
        held[jet] = new HeldJoints();
        That(!runs(), "J-20 far from the camera: the check waits, so it keeps its controls");
        held.Remove(jet);
        That(runs(), "J-20 near again: the check goes on");
    }

    private static void CheckLights()
    {
        Transform hull = NewPart("R91Damage"), other = NewPart("mast");
        Transform[] lights = ShipLights.Places.Keys.Select(NewPart).ToArray();
        ShipLights.Place(hull, lights.Skip(1).Append(other));
        That(Positions.Count == 0, "Charles de Gaulle with a light missing: nothing moves");
        ShipLights.Place(null, lights);
        That(Positions.Count == 0, "Charles de Gaulle without the new hull: nothing moves");
        ShipLights.Place(hull, lights.Append(other));
        That(lights.All(l => Positions[l] == ShipLights.Places[l.name] + HullAt) && !Positions.ContainsKey(other),
            "Charles de Gaulle: the four lights, and nothing else, move to their places on the hull");
    }

    private static void CheckWeights()
    {
        Vector3 nose = new Vector3(0f, 0f, 4.4f), left = new Vector3(-2f, 0f, -0.7f), right = new Vector3(2f, 0f, -0.8f);
        That(Math.Abs(WheelBalance.RearEdge(new[] { nose, left, right }) + 0.75f) < 1e-4f, "main wheels: halfway between the pair, without the nose wheel");
        var row = new[] { new Vector3(-5f, 0f, 3f), new Vector3(5f, 0f, 3f) };
        That(Math.Abs(WheelBalance.RearEdge(row.Concat(new[] { nose, left, right }).ToArray()) + 0.75f) < 1e-4f, "two rows of main wheels: only the rear row counts");
        That(WheelBalance.RearEdge(row.Concat(new[] { new Vector3(0.02f, 0f, -6f) }).ToArray()) == -6f, "a tail wheel: the aircraft can't tip back over the main wheels");
        That(Math.Abs(WheelBalance.Centre(new[] { At(1f, 0f), At(3f, 4f) }) - 3f) < 1e-4f, "centre of weight: heavier parts count for more");

        // The MiG-21K's parts with their weights and full tanks in kg, from the mod's own file. The other parts have
        // origins of their own.
        var parts = new Dictionary<string, float[]>
        {
            [PartWeights.Mig21Body] = new[] { 1100f, 800f }, ["cone"] = new[] { 50f, 0f }, ["Fuselage_cover_nose"] = new[] { 300f, 0f }, ["Cockpit"] = new[] { 500f, 500f },
            ["Fuselage_cover_middle"] = new[] { 100f, 0f }, ["Fuselage_cover_tail"] = new[] { 350f, 0f }, ["Tail_panel"] = new[] { 80f, 0f },
            ["Belly_ducts_R"] = new[] { 150f, 0f }, ["Belly_ducts_L"] = new[] { 150f, 0f }, ["Right_wing_panel_inner"] = new[] { 150f, 600f },
            ["Left_wing_panel_inner"] = new[] { 150f, 600f }, ["Right_wing_panel_outer"] = new[] { 100f, 300f }, ["Left_wing_panel_outer"] = new[] { 100f, 300f },
            ["Right_gunpod"] = new[] { 150f, 0f }, ["Left_gunpod"] = new[] { 150f, 0f },
        };
        var others = new[] { At(200f, -2.57f), At(200f, -2.62f), At(150f, -2.88f), At(150f, -2.92f), At(25f, -5.51f), At(120f, -7.08f), At(75f, -7.43f), At(75f, -7.47f) };
        That(parts.Keys.OrderBy(k => k).SequenceEqual(PartWeights.Mig21Centres.Keys.OrderBy(k => k)), "MiG-21K: every misplaced part has a centre");
        // Where the legs reach at full length, and the tops of the struts, where the game pushes. Also from the mod's own file.
        Vector3 leftReach = new Vector3(-1.41f, -1.65f, -0.80f), rightReach = new Vector3(1.37f, -1.69f, -0.70f), front = new Vector3(0.03f, -0.73f, 4.37f);
        float tops = WheelBalance.RearEdge(new[] { front, new Vector3(-1.41f, -1.13f, -0.50f), new Vector3(1.37f, -1.13f, -0.48f) });
        float main = WheelBalance.RearEdge(new[] { front, WheelPlace.Moved(leftReach, 0.6f), WheelPlace.Moved(rightReach, 0.6f) });
        // Weapons weigh on the part that holds them: the outer wing for all four pylons, the tail for the hook.
        Func<bool, float, float, float> at = (moved, fuel, underWings) => WheelBalance.Centre(others.Concat(new[] { At(underWings, -1.6f) }).Concat(
            parts.Select(p => At(p.Value[0] + p.Value[1] * fuel, moved ? PartWeights.Mig21Centres[p.Key].z : 0f))));
        // The game's own 0.7 degrees nose up at rest, and the springs, move the weight back by a few centimetres.
        const float sway = 0.05f;
        That(at(false, 0f, 0f) - tops < 0f, "MiG-21K as its author made it: empty, it sits on its tail");
        That(at(true, 0f, 0f) - tops < 0f && at(true, 0.7f, 960f) - tops < sway, "MiG-21K with only its weights in place: it still falls back, empty or with the 0.96 t of missiles from the hangar");
        That(at(true, 0f, 0f) - main > 0.4f && at(true, 1f, 0f) - main > 0.6f, "MiG-21K held up further back: the nose wheel stays down, empty or full");
        That(at(true, 0.7f, 960f) - main > 0.4f && at(true, 0.1f, 2000f) - main > 2f * sway, "the same with missiles, and with 2 t of bombs and 10% fuel");
        That(at(true, 1f, 0f) - main < 0.2f * (front.z - main), "at most a fifth of the weight is on the nose wheel, so it can still lift its nose");
        That(WheelPlace.Moved(leftReach, 0.6f) == new Vector3(-1.41f, -1.05f, WheelPlace.Mig21Main), "the leg reaches as far down as before");
        That(WheelPlace.Moves(PartWeights.Mig21, false) && !WheelPlace.Moves(PartWeights.Mig21, true) && !WheelPlace.Moves("Fighter1", false),
            "only the MiG-21K's main legs are moved, not its nose leg or other aircraft");
        Plugin.HoldFurtherBack.Value = false;
        That(!WheelPlace.Moves(PartWeights.Mig21, false), "setting off: they stay where they are");
        Plugin.HoldFurtherBack.Value = true;
    }

    private static void CheckLift()
    {
        // One side of the MiG-29SMT, worked out from the mod's own file: area with the high-lift device out in square metres,
        // then how far forward the lift acts near the camera and far from it.
        var wing = new[]
        {
            new PartLift.Share(11.8f, -0.29f, 1.10f), new PartLift.Share(4.2f, -1.25f, -1.50f), new PartLift.Share(1f, -2.87f, -2.43f),
            new PartLift.Share(1.6f, -2.49f, -2.02f), new PartLift.Share(2f, 4.09f, 4.82f), new PartLift.Share(3.5f, -5.55f, -4.81f),
        };
        var weight = new[] { new PartLift.Share(16000f, -0.69f, -0.64f) };
        That(PartLift.LostSteadiness(wing, weight) > 0.3f, "MiG-29SMT as its author made it: steady near the camera, not far from it");
        That(PartLift.LostSteadiness(wing.Select(l => new PartLift.Share(l.Amount, l.Near, l.Near)).ToArray(), weight) == 0f, "lift in place: steady everywhere");
        var forward = new[] { new PartLift.Share(10f, 1f, 1.5f) };
        That(PartLift.LostSteadiness(forward, weight) == 0f, "an aircraft that is unsteady near the camera too is left to its controls");
        // The Su-34: lift, empty weight and full tanks, worked out from the KR-67 and the mod's own changes to it.
        var su34 = new[] { new PartLift.Share(10f, -0.79f, -0.42f) };
        var empty = new[] { new PartLift.Share(23258f, -0.88f, -0.90f) };
        That(PartLift.LostSteadiness(su34, empty) == 0f && PartLift.LostSteadiness(su34, empty.Concat(new[] { new PartLift.Share(12100f, -0.31f, -0.47f) }).ToArray()) > 0.3f,
            "the Su-34 shows its fault only with full tanks");
        That(PartLift.LostSteadiness(new PartLift.Share[0], new[] { new PartLift.Share(1f, 1f, -1f) }) == 1f && PartLift.LostSteadiness(new PartLift.Share[0], new PartLift.Share[0]) == 0f,
            "no wings or no weight: no division by zero");
        That(PartLift.Moved.SetEquals(new[] { "mig29_Fulcrum", "mig29smt_Fulcrum", "Su35S", "Aryx_F22E_StrikeRaptor", "JP_KRB67_A", "F16XL", "ADFX02_Morgan", "Su34_Fullback" }), "eight jets have their lift moved");
    }

    private static WheelBalance.Weight At(float mass, float at) { return new WheelBalance.Weight(mass, at); }

    private static Transform NewPart(string name)
    {
        var part = (Transform)FormatterServices.GetUninitializedObject(typeof(Transform));
        Names[part] = name;
        return part;
    }

    private static Joint NewJoint(float limit)
    {
        var joint = new FixedJoint();
        Limits[joint] = new[] { limit, limit };
        return joint;
    }

    /// <summary>Hook position (0 up, 1 down) after some 0.02 s steps, for a jet with its gear down.</summary>
    private static float HookAfter(int steps, float height, float jetSpeed)
    {
        Type type = AccessTools.TypeByName("Vector2080.Driver");
        object driver = FormatterServices.GetUninitializedObject(type);
        var jet = (Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft));
        jet.gearDeployed = true;
        jet.radarAlt = height;
        jet.speed = speed = jetSpeed;
        AccessTools.Field(type, "ac").SetValue(driver, jet);
        MethodInfo move = AccessTools.Method(type, "MoveHook");
        for (int i = 0; i < steps; i++)
            move.Invoke(driver, new object[] { 0.02f });
        return (float)AccessTools.Field(type, "hookDown").GetValue(driver);
    }

    /// <summary>Whether a tail hook is all the way up and no longer looks for the ground.</summary>
    private static bool RestsAfter(bool deployed, float amount)
    {
        var hook = (TailHook)FormatterServices.GetUninitializedObject(typeof(TailHook));
        Enabled.Add(hook);
        StowedHook.AfterStep(hook, deployed, ref amount);
        return amount == 0f && !hook.enabled;
    }

    private struct Gear
    {
        internal float Limit, Spring, Damper;
    }

    private static float LimitAfterAwake(string key, float limit) => GearAfterAwake(key, limit).Limit;

    /// <summary>A leg with 0.8 m of travel, a spring of 100 and a damper of 10 after the plugin's change.</summary>
    private static Gear GearAfterAwake(string key, float limit)
    {
        var gear = new Gear { Limit = limit, Spring = 100f, Damper = 10f };
        var jet = (Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft));
        var definition = (AircraftDefinition)FormatterServices.GetUninitializedObject(typeof(AircraftDefinition));
        definition.jsonKey = key;
        ((Unit)jet).definition = definition;
        GearLimit.AfterAwake(jet, 0.8f, ref gear.Limit, ref gear.Spring, ref gear.Damper);
        return gear;
    }

    /// <summary>Whether the collider is still on after the catapult's Start fix.</summary>
    private static bool OnAfterStart(Collider box, bool trigger)
    {
        Enabled.Add(box);
        if (trigger) Triggers.Add(box);
        CatapultBox.AfterStart(new MonoBehaviour(), box);
        return box.enabled;
    }

    private static void FakeUnity()
    {
        var harmony = new Harmony("check.fakes");
        Action<MethodInfo, string> Fake = (target, with) => harmony.Patch(target, new HarmonyMethod(typeof(Check), with));
        Fake(AccessTools.PropertyGetter(typeof(Collider), "enabled"), nameof(GetEnabled));
        Fake(AccessTools.PropertySetter(typeof(Collider), "enabled"), nameof(SetEnabled));
        Fake(AccessTools.PropertyGetter(typeof(Behaviour), "enabled"), nameof(GetEnabled));
        Fake(AccessTools.PropertySetter(typeof(Behaviour), "enabled"), nameof(SetEnabled));
        Fake(AccessTools.PropertyGetter(typeof(Renderer), "enabled"), nameof(GetEnabled));
        Fake(AccessTools.PropertySetter(typeof(Renderer), "enabled"), nameof(SetEnabled));
        Fake(AccessTools.PropertyGetter(typeof(Collider), "isTrigger"), nameof(GetTrigger));
        Fake(AccessTools.PropertyGetter(typeof(Rigidbody), "linearVelocity"), nameof(GetVelocity));
        Fake(AccessTools.PropertyGetter(typeof(Component), "transform"), nameof(GetTransform));
        Fake(AccessTools.PropertyGetter(typeof(Transform), "root"), nameof(GetTransform));
        Fake(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), nameof(GetName));
        Fake(AccessTools.Method(typeof(Transform), "TransformPoint", new[] { typeof(Vector3) }), nameof(GetPoint));
        Fake(AccessTools.PropertySetter(typeof(Transform), "position"), nameof(SetPosition));
        Fake(AccessTools.PropertyGetter(typeof(Joint), "breakForce"), nameof(GetForce));
        Fake(AccessTools.PropertySetter(typeof(Joint), "breakForce"), nameof(SetForce));
        Fake(AccessTools.PropertyGetter(typeof(Joint), "breakTorque"), nameof(GetTorque));
        Fake(AccessTools.PropertySetter(typeof(Joint), "breakTorque"), nameof(SetTorque));
        Fake(AccessTools.PropertyGetter(typeof(Joint), "currentForce"), nameof(GetVelocity));
        Fake(AccessTools.Method(typeof(UnityEngine.Object), "op_Equality"), nameof(SameObject));
        Fake(AccessTools.PropertyGetter(typeof(Aircraft), "NetworkspawningHangar"), nameof(GetNothing));
        Fake(AccessTools.Method(typeof(UnitPart), "IsDetached"), nameof(GetLost));
        Fake(AccessTools.PropertyGetter(typeof(Time), "timeSinceLevelLoad"), nameof(GetZero));
        Fake(AccessTools.Method(typeof(Aircraft), "IsLanded"), nameof(GetLanded));
    }

    private static bool GetEnabled(object __instance, ref bool __result) { __result = Enabled.Contains(__instance); return false; }
    private static bool SetEnabled(object __instance, bool value) { if (value) Enabled.Add(__instance); else Enabled.Remove(__instance); return false; }
    private static bool GetLost(object __instance, ref bool __result) { __result = Lost.Contains(__instance); return false; }
    private static bool GetNothing(ref Hangar __result) { __result = null; return false; }
    private static bool GetZero(ref float __result) { __result = 0f; return false; }
    private static bool GetTrigger(object __instance, ref bool __result) { __result = Triggers.Contains(__instance); return false; }
    private static bool GetTransform(ref Transform __result) { __result = (Transform)FormatterServices.GetUninitializedObject(typeof(Transform)); return false; }
    private static bool GetName(object __instance, ref string __result) { __result = Names.TryGetValue(__instance, out string name) ? name : "fake"; return false; }
    private static bool GetPoint(Vector3 position, ref Vector3 __result) { __result = position + HullAt; return false; }
    private static bool SetPosition(object __instance, Vector3 value) { Positions[__instance] = value; return false; }
    private static bool GetVelocity(ref Vector3 __result) { __result = new Vector3(0f, 0f, speed); return false; }
    private static bool GetForce(object __instance, ref float __result) { __result = Limits[__instance][0]; return false; }
    private static bool SetForce(object __instance, float value) { Limits[__instance][0] = value; return false; }
    private static bool GetTorque(object __instance, ref float __result) { __result = Limits[__instance][1]; return false; }
    private static bool SetTorque(object __instance, float value) { Limits[__instance][1] = value; return false; }
    private static bool SameObject(object x, object y, ref bool __result) { __result = ReferenceEquals(x, y); return false; }
    private static bool GetLanded(ref bool __result) { __result = speed < 1f; return false; }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }
}
