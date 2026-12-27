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
        Plugin.HookUpOnDeck = config.Bind("a", "b", true);
        Plugin.WholeF35Outside = config.Bind("a", "f", true);
        Plugin.StrongerJ36Gear = config.Bind("a", "d", true);
        Plugin.SturdyGear = config.Bind("a", "k", true);
        Plugin.HoldJointsWhenFar = config.Bind("a", "e", true);
        Plugin.RestStowedHook = config.Bind("a", "g", true);
        Plugin.LightsOnHull = config.Bind("a", "h", true);
        Plugin.LogGearBreaks = config.Bind("a", "c", true);
        Plugin.WeighPartsInPlace = config.Bind("a", "i", true);
        Plugin.LogBalance = config.Bind("a", "j", true);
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

        CheckJoints();
        CheckJ20();
        CheckLights();
        CheckWeights();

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
        var front = new[] { new Vector3(-5f, 0f, 3f), new Vector3(5f, 0f, 3f) };
        That(Math.Abs(WheelBalance.RearEdge(front.Concat(new[] { nose, left, right }).ToArray()) + 0.75f) < 1e-4f, "two rows of main wheels: only the rear row counts");
        That(WheelBalance.RearEdge(front.Concat(new[] { new Vector3(0.02f, 0f, -6f) }).ToArray()) == -6f, "a tail wheel: the aircraft can't tip back over the main wheels");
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
        float main = WheelBalance.RearEdge(new[] { new Vector3(0.03f, 0f, 4.37f), new Vector3(1.37f, 0f, -0.70f), new Vector3(-1.41f, 0f, -0.80f) });
        Func<bool, float, float> ahead = (moved, fuel) => WheelBalance.Centre(others.Concat(
            parts.Select(p => At(p.Value[0] + p.Value[1] * fuel, moved ? PartWeights.Mig21Centres[p.Key].z : 0f)))) - main;
        That(ahead(false, 0f) < -0.1f, "MiG-21K as its author made it: empty, it sits on its tail");
        That(ahead(true, 0f) > 0.15f && ahead(true, 1f) > 0.4f, "MiG-21K with its weights in place: the nose wheel stays down, empty or full");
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
        Fake(AccessTools.Method(typeof(Aircraft), "IsLanded"), nameof(GetLanded));
    }

    private static bool GetEnabled(object __instance, ref bool __result) { __result = Enabled.Contains(__instance); return false; }
    private static bool SetEnabled(object __instance, bool value) { if (value) Enabled.Add(__instance); else Enabled.Remove(__instance); return false; }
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
