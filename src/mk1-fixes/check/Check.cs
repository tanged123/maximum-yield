// Runs the plugin on the real Mk.1 mod and the game's real code outside the game. run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using Mk1Fixes;
using NuclearOption.Networking;
using UnityEngine;
using Plugin = Mk1Fixes.Plugin;

internal static class Check
{
    private static int failures;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        if (folders.Length > 3) CheckModel(folders[3]);
        Run(CheckPatcher(Path.GetFullPath(Path.Combine(folders[0], "PWMk1.dll"))));
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static object New(Type type) => FormatterServices.GetUninitializedObject(type);

    private static T New<T>() => (T)New(typeof(T));

    private static bool Near(float a, float b, float within = 1e-3f) => Math.Abs(a - b) < within;

    private static int Patches(MethodBase method, string owner)
    {
        Patches found = Harmony.GetPatchInfo(method);
        return found == null ? 0 : found.Prefixes.Concat(found.Postfixes).Count(patch => patch.owner == owner);
    }

    /// <summary>Loads the mod the way BepInEx does, with the patcher in place.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Assembly CheckPatcher(string file)
    {
        string cache = Path.Combine(Path.GetDirectoryName(file), "cache");
        AccessTools.Property(typeof(BepInEx.Paths), "CachePath").SetValue(null, cache);
        AccessTools.Property(typeof(BepInEx.Paths), "ManagedPath").SetValue(null, Path.GetFullPath("lib"));
        AccessTools.Property(typeof(BepInEx.Paths), "BepInExAssemblyDirectory").SetValue(null, Path.GetFullPath("."));
        byte[] before = File.ReadAllBytes(file);
        Mk1Patcher.Patcher.Finish();
        Assembly mod = Assembly.LoadFile(file);
        That(File.ReadAllBytes(file).SequenceEqual(before), "the author's file is untouched");
        string copy = Directory.GetFiles(cache, "*", SearchOption.AllDirectories).Single();
        That(copy.EndsWith("PWMk1.dll") && mod.Location == copy, "a completed copy is loaded instead");
        That(Mk1Patcher.Patcher.Complete(file, Path.Combine(cache, "Mk1Fixes")) == copy, "the next start uses it again");
        That(Mk1Patcher.Patcher.Complete(copy, cache) == null, "a mod with the method is left alone");
        foreach (string name in new[] { "PWMk1.PWTurbojet", "PWMk1.MFD.Apps.IntegratedStatusApp" })
            That(FormatterServices.GetUninitializedObject(mod.GetType(name)) != null, name + " loads");
        That(typeof(IEngine).IsAssignableFrom(mod.GetType("PWMk1.PWTurbojet")), "the game sees an engine in it");
        That(mod.GetTypes().Length > 100, "all other classes load too");
        return mod;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(Assembly mod)
    {
        const string owner = "aircraft.assassin1076.PWMk1";
        new Harmony(owner).PatchAll(mod);
        MethodInfo blackout = AccessTools.DeclaredMethod(typeof(GLOC), "SimulateGLOC"), injury = AccessTools.DeclaredMethod(typeof(Pilot), "TakeGForceDamage");
        That(Patches(blackout, owner) == 1 && Patches(injury, owner) == 1, "the mod makes its pilot immune to G forces");

        string problem = Plugin.Install(new Harmony("check"), mod);
        That(problem == null, "the plugin knows this version of the mod" + (problem == null ? "" : ": " + problem));
        That(Patches(blackout, owner) == 0 && Patches(injury, owner) == 0, "it no longer does");
        That(Patches(AccessTools.DeclaredMethod(typeof(AircraftSelectionMenu), "SpawnPreview"), owner) == 1, "its other patches stay");
        That(Plugin.Install(new Harmony("check2"), typeof(string).Assembly) != null, "a mod that has changed is left alone");
        That(Tuning.Find(mod) == null, "its numbers are found again");

        CheckNumbers(mod);
        CheckRailgun(mod);
        CheckBurst(mod);
        CheckDefence();
        CheckJets(mod);
        CheckFlight(mod);
        CheckLaunch();
        CheckSkids();
        CheckLooks(mod);
        CheckUndercarriage(mod);
        CheckWaiting();
        That(HarmonyLib.AccessTools.Field(typeof(Turbojet), "exteriorSpoolSound")?.FieldType == typeof(AudioClip), "the game's engine has a turbine sound to lend");
    }

    private static void CheckNumbers(Assembly mod)
    {
        foreach (Tuning.Number number in Tuning.Aircraft.Concat(Tuning.RailgunNumbers).Concat(Tuning.BurstNumbers).Concat(Tuning.BurstMissileNumbers).Concat(Tuning.BombNumbers))
        {
            Type type = mod.GetType(number.Component) ?? typeof(Aircraft).Assembly.GetType(number.Component);
            if (type.IsAbstract) continue;
            var component = (Component)New(type);
            Tuning.Set(new[] { component }, number);
            object now = AccessTools.Field(type, number.Field).GetValue(component);
            That(number.Value is int[] list ? list.SequenceEqual((int[])now) && !ReferenceEquals(list, now) : Equals(now, number.Value), $"{number.Component}.{number.Field} = {(now is int[] cells ? string.Join("+", cells) : now)}");
        }
        int[] banks = (int[])Tuning.BurstNumbers.Single(number => number.Field == "groupSizes").Value;
        That(banks.Sum() == (int)Tuning.BurstNumbers.Single(number => number.Field == "roundsPerGroup").Value, "the banks hold a whole salvo, or the launcher refuses to fire");

        WeaponMount railgun = Mount(gun: true), burst = Mount(gun: false), bomb = Mount(gun: false), missile = Mount(gun: false);
        Weapons.Describe(railgun, burst, bomb, missile);
        That(railgun.info.gun && railgun.info.massPerRound > 0f && burst.info.massPerRound > 0f, "both get spare rounds: the game and Ace Combat Reloads skip what weighs nothing");
        That(burst.info.fireInterval == 0f, "the game fires the launcher as one weapon");
        That(railgun.mountName == "Cordium Railgun (1.5kt), 6 rounds" && burst.mountName == "BML-U (4 x 32 missiles)", "names: " + railgun.mountName + ", " + burst.mountName);
        That(new[] { railgun, burst, bomb, missile }.All(mount => mount.info.description.Length > 0), "all have a description");
        Weapons.Describe(null, null, null, null);
    }

    private static WeaponMount Mount(bool gun)
    {
        var mount = New<WeaponMount>();
        mount.info = New<WeaponInfo>();
        mount.info.gun = gun;
        mount.info.massPerRound = gun ? 80f : 0f;
        mount.info.targetRequirements = new TargetRequirements();
        return mount;
    }

    private static void CheckRailgun(Assembly mod)
    {
        That(Patches(AccessTools.DeclaredMethod(mod.GetType("PWMk1.Weapons.RailgunWeapon"), "ApplyMovingDamage"), "check") == 1, "the shots' way is patched");
        MethodInfo step = AccessTools.Method(typeof(Railgun), "BeforeStep");
        var shot = new HashSet<IDamageable>();
        var gun = (Weapon)New(mod.GetType("PWMk1.Weapons.RailgunWeapon"));
        object[] move = { gun, new Vector3(0f, 100f, 0f), new Vector3(0f, 100f, 50f), shot };
        That((bool)step.Invoke(null, move) && ((Vector3)move[2]).z == 50f, "a shot in the open flies on");
        const float none = float.MaxValue;
        That(Railgun.Meet(none, none, none, none).Equals((Railgun.Surface.None, 0f)), "nothing in the way, no burst");
        That(Railgun.Meet(20f, none, none, none).Equals((Railgun.Surface.Ground, 20f)), "it bursts on the ground");
        That(Railgun.Meet(30f, none, 20f, none).Equals((Railgun.Surface.Sea, 20f)), "on the sea, not on its floor");
        That(Railgun.Meet(none, 10f, none, none).Equals((Railgun.Surface.Unit, 10f)), "on a ship");
        That(Railgun.Meet(20f, 20f, none, none).Equals((Railgun.Surface.Unit, 20f)), "a building is hit as a unit");
        That(Railgun.Meet(20f, 25f, none, none).Equals((Railgun.Surface.Ground, 20f)), "what stands behind the hill isn't");
        That(Railgun.Meet(20f, none, none, 10f).Equals((Railgun.Surface.Air, 10f)) && Railgun.Meet(20f, none, none, 30f).Equals((Railgun.Surface.Ground, 20f)), "it bursts in the air where it passes a target, unless it hits something before");
        Vector3 far = new Vector3(0f, 0f, 50f);
        That(Near(Railgun.Pass(Vector3.zero, far, new Vector3(60f, 0f, 20f)), 20f), "it passes a target 60 m beside its way");
        That(Railgun.Pass(Vector3.zero, far, new Vector3(90f, 0f, 20f)) == none && Railgun.Pass(Vector3.zero, far, new Vector3(0f, 0f, 70f)) == none && Railgun.Pass(Vector3.zero, far, new Vector3(0f, 0f, -1f)) == none, "not one too far off, still ahead or behind it");
        That(Railgun.ArmedFrom >= 1480f, "the fuse is off within the reach of its own blast");
        That(Near(Railgun.ToSea(new Vector3(0f, 10f, 0f), new Vector3(0f, -10f, 0f), 0f), 10f) && Railgun.ToSea(Vector3.up, Vector3.up * 9f, 0f) == none, "the way to the sea is measured");
        That(Near(Railgun.End(Vector3.zero, new Vector3(0f, 0f, 50f), 10f).z, 13f), "it reaches just into what it hit");
        That(Near(Railgun.End(Vector3.zero, new Vector3(0f, 0f, 50f), 49f).z, 50f) && Railgun.End(Vector3.one, Vector3.one, 5f) == Vector3.one, "and never further than its step");
    }

    private static void CheckBurst(Assembly mod)
    {
        var launcher = (Weapon)New(mod.GetType("PWMk1.Weapons.BMLWeapon"));
        That(Patches(AccessTools.DeclaredMethod(launcher.GetType(), "Fire"), "check") == 2, "the launcher is patched");
        That(BurstMissiles.Left(0f, 3f) == 0f, "the first salvo can go at once");
        That(Near(BurstMissiles.Left(100f, 105f), 15f) && BurstMissiles.Left(100f, 121f) == 0f, "the next one after 20 seconds");
        AccessTools.Field(typeof(Weapon), "lastFired").SetValue(launcher, 0.001f); // the stubs' clock stands at 0
        That(launcher.GetReloadProgress() > 0.99f, "the station sees it reload");
        object[] fire = { launcher, 0 };
        That(!(bool)AccessTools.Method(typeof(BurstMissiles), "BeforeFire").Invoke(null, fire), "and it doesn't fire meanwhile");
        launcher.ammo = 3;
        var station = New<WeaponStation>();
        station.Weapons = new List<Weapon> { launcher };
        AccessTools.Method(typeof(BurstMissiles), "AfterFire").Invoke(null, new object[] { launcher, station, 3 });
        That(!station.Reloading, "a refused shot starts no reload");
        AccessTools.Method(typeof(BurstMissiles), "AfterFire").Invoke(null, new object[] { launcher, station, 4 });
        That(station.Reloading, "a salvo does");
    }

    private static void CheckDefence()
    {
        That(Defence.Arrives(new Vector3(0f, 0f, 3000f), new Vector3(0f, 0f, -1000f)) == 3f, "a missile 3 km off at 1000 m/s arrives in 3 seconds");
        That(Defence.Arrives(new Vector3(0f, 0f, 3000f), new Vector3(0f, 0f, 1000f)) == float.MaxValue && Defence.Arrives(new Vector3(0f, 0f, 9000f), new Vector3(0f, 0f, -2000f)) == float.MaxValue, "one that flies away or is too far off doesn't");
        That(Near(Defence.Passing(new Vector3(5f, 0f, 20f), new Vector3(0f, 0f, -2000f), 0.02f), 5f), "a pass between two steps is noticed");
        That(Near(Vector3.Angle(Vector3.forward * 100f, Defence.Turn(Vector3.forward * 100f, Vector3.right, 0.02f)), 4f), "they turn 4 degrees in a fiftieth of a second");
        int met = 0, tried = 0;
        foreach (float seconds in new[] { 4f, 6f })
            foreach (float speed in new[] { 700f, 1000f, 1400f })
                foreach (float side in new[] { 0f, 45f, 90f, 135f, 180f })
                    foreach (float up in new[] { -25f, 0f, 25f })
                    {
                        tried++;
                        if (Meets(seconds, speed, side * Mathf.Deg2Rad, up * Mathf.Deg2Rad)) met++;
                    }
        That(met > tried * 0.6f, $"in a plain simulation one small missile meets {met} of {tried} that come straight in");
    }

    /// <summary>One interceptor fired upwards against a missile that aims at the aircraft, which flies straight on.</summary>
    private static bool Meets(float seconds, float speed, float side, float up)
    {
        const float step = 0.02f;
        Vector3 own = Vector3.zero, flying = Vector3.forward * 250f, self = Vector3.up * 2f, moving = flying + Vector3.up * 12f;
        Vector3 threat = new Vector3(Mathf.Cos(up) * Mathf.Sin(side), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Cos(side)) * (speed * seconds);
        for (float time = 0f; time < 12f; time += step)
        {
            own += flying * step;
            Vector3 coming = (own + flying * ((own - threat).magnitude / speed) - threat).normalized * speed;
            if (time > 0.3f)
            {
                if (Defence.Passing(threat - self, coming - moving, step) < Defence.Fuse) return true;
                moving = Defence.Turn(moving, Defence.Meeting(threat - self, coming, moving.magnitude + 40f), step);
            }
            // 129 m/s2 of thrust against the drag.
            moving += moving.normalized * ((129f - 0.0000337f * moving.sqrMagnitude) * step);
            self += moving * step;
            threat += coming * step;
            if ((threat - own).magnitude < 15f) return false;
        }
        return false;
    }

    private static void CheckJets(Assembly mod)
    {
        That(Patches(AccessTools.DeclaredMethod(mod.GetType("PWMk1.PWTurbojet"), "SetInteriorSounds"), "check") == 1, "the engines hear of the cockpit");
        That(Jets.Lift(true, 0f, 0.5f) < 0.2f && Jets.Lift(false, 0f, 0.5f) > 0.5f, "the lift jets idle on the ground and carry it in the air");
        That(Jets.Lift(false, 0f, 1f) == 1f && Jets.Lift(false, 0f, 0f) < Jets.Lift(false, 0f, 0.5f), "they burn hardest in a climb and less as it sinks");
        That(Jets.Main(0f, 0f).Light < Jets.Main(1f, 0f).Light && Jets.Main(1f, 1f).Equals((1f, 1f)), "the main flames grow with the throttle and most with the afterburner");
        That(Jets.Fade(600f, 700f) == 1f && Near(Jets.Fade(770f, 700f), 0.5f) && Jets.Fade(900f, 700f) == 0f, "the afterburner fades above the engines' top speed");
        That(Jets.Limit(0f) == Jets.FullAtSea && Jets.Limit(12000f) == Jets.FullUpTo && Jets.Limit(-50f) == Jets.FullAtSea, "the limit is lower near the sea");
        That(Near(LevelSpeed(0f, 1.225f), 1800f, 40f) && Near(LevelSpeed(12000f, 0.31f), 2750f, 40f), "about 1800 km/h above the sea and 2750 at 12 km");
        That(Jets.Side(1.78f) == 1f && Jets.Side(-1.78f) == -1f, "each engine has its own side");
        bool refused = false;
        try { Jets.Side(0f); }
        catch (InvalidOperationException) { refused = true; }
        That(refused, "a flame in the middle is an error");
        That(Undercarriage.KindOf("Mk1 door_K_OutL") == Undercarriage.Kind.LiftDoor && Undercarriage.KindOf("Mk1 door_J_InR") == Undercarriage.Kind.LiftDoor
             && Undercarriage.KindOf("Mk1 door_R_OutL") == Undercarriage.Kind.Door && Undercarriage.KindOf("Mk1 wheel_F") == Undercarriage.Kind.Wheel, "each piece is moved by the right one");
    }

    /// <summary>
    /// The fastest level flight in km/h with the afterburners on, from the game's drag: a part's drag area counts half, its wing area
    /// with the airfoil's drag (0.02, an estimate). Areas as in the author's prefab, without loads.
    /// </summary>
    private static float LevelSpeed(float altitude, float air)
    {
        const float DragArea = 5.36f, WingArea = 35f;
        float speed = 300f;
        // The game weakens afterburners in thin air, down to 40 %. The author's engines push the same everywhere.
        float thrust = 440000f + 220000f * Mathf.Clamp(air, 0.4f, 1f);
        while (thrust * Jets.Fade(speed, Jets.Limit(altitude)) > 0.5f * air * speed * speed * (0.5f * DragArea + 0.02f * WingArea)) speed += 0.5f;
        return speed * 3.6f;
    }

    private static void CheckFlight(Assembly mod)
    {
        That(Patches(AccessTools.DeclaredMethod(mod.GetType("PWMk1.PWControlsFilter"), "Filter"), "check") == 1, "the flight controls are patched");
        That(Hover.PitchLimit(0f) == Hover.PitchRate && Hover.PitchLimit(60f) == Hover.PitchRate, "slow, it turns as fast as before");
        foreach (float speed in new[] { 150f, 300f, 800f })
            That(Near(Hover.PitchLimit(speed) * speed / 9.81f, Hover.LoadLimit), $"at {speed * 3.6f:0} km/h it pulls {Hover.LoadLimit} g");
        That(Hover.LiftShare(0f, 1.225f) == 0f && Hover.LiftShare(30f, 1.225f) < 0.11f, "standing or crawling, it has next to no extra lift");
        That(Hover.LiftShare(Hover.FullLiftSpeed, 1.225f) == 1f && Hover.LiftShare(400f, 1.225f) == 1f, "at flying speed it has all of it");
        That(Hover.LiftShare(Hover.FullLiftSpeed, 0.6f) < 0.5f, "and needs more speed in thin air");
        That(Hover.Ease(-1f, 0f, 200f) == 1f && Hover.Ease(-1f, 9f, 200f) == 1f && Hover.Ease(1f, 0f, 200f) == 1f, "the stick has its full effect at small angles");
        That(Near(Hover.Ease(-1f, Hover.SteepestAngle, 200f), 0f) && Near(Hover.Ease(1f, -Hover.SteepestAngle, 200f), 0f), "none at the steepest one, up or down");
        That(Hover.Ease(-1f, 60f, 200f) < 0f && Hover.Ease(1f, -60f, 200f) < 0f, "beyond it, a held stick brings the nose back");
        That(Hover.Ease(1f, 60f, 200f) == 1f && Hover.Ease(-1f, -60f, 200f) == 1f, "and the way back is free");
        That(Hover.Ease(-1f, 90f, 5f) == 1f, "hardly moving, the angle means nothing");
        That(Hover.Lever(0.8f, 1f, 0.1f) == 0.8f && Hover.Lever(0.2f, -1f, 0.1f) == 0.2f, "a held climb key moves the lever as before");
        That(Near(Hover.Lever(0.8f, 0f, 0.1f), 0.65f) && Hover.Lever(0.55f, 0f, 0.1f) == 0.5f && Near(Hover.Lever(0.2f, 0f, 0.1f), 0.35f), "let go, it returns to the middle and stays there");
        That(Patches(AccessTools.DeclaredMethod(typeof(PilotPlayerState), "PlayerThrottleAxis1Controls"), "check") == 1, "the player's levers are patched");
        CheckDrive(mod);
    }

    private static void CheckDrive(Assembly mod)
    {
        That(Hover.Drive(1f, 0f, 0f, 0.5f, 50f).Equals((1f, 0.5f)) && Hover.Drive(-1f, 0f, 0f, 0.5f, 50f).Equals((-1f, 0.5f)), "without throttle the pitch keys drive it as before");
        That(Hover.Drive(0f, 1f, 0f, 0.5f, 0f).Equals((Hover.FullThrottle, 0.5f)), "full throttle alone drives it off");
        That(Near(Hover.Drive(0f, 0.5f, 0f, 0.5f, 0f).Pitch, Hover.FullThrottle / 2f), "half throttle half as fast");
        That(Hover.Drive(0f, 1f, 1f, 0.5f, 50f).Pitch == 0f, "the brake stops it");
        That(Hover.Drive(-1f, 1f, 0f, 0.5f, 60f).Equals((Hover.FullThrottle, 1f)), "pulling back at speed climbs and doesn't brake");
        That(Near(Hover.Drive(-1f, 1f, 0f, 0.5f, 10f).Pitch, 0.5f) && Hover.Drive(-1f, 1f, 0f, 0.5f, 10f).Lever == 0.5f, "slow, it still brakes");
        Type controls = mod.GetType("PWMk1.PWControlsFilter");
        ParameterInfo[] asked = AccessTools.DeclaredMethod(controls, "Filter").GetParameters();
        That(asked[0].ParameterType == typeof(ControlInputs) && asked[2].ParameterType == typeof(Rigidbody), "the mod's filter takes what the patch changes");
    }

    private static void CheckWaiting()
    {
        var book = New<Encyclopedia>();
        AircraftDefinition mk1 = New<AircraftDefinition>();
        mk1.jsonKey = Plugin.Key;
        MissileDefinition missile = New<MissileDefinition>();
        (missile.jsonKey, missile.value) = ("pwmk1_BML_Submissile", 1f);
        (book.aircraft, book.missiles, book.weaponMounts) = (new List<AircraftDefinition> { mk1 }, new List<MissileDefinition> { missile }, new List<WeaponMount>());
        Tuning.ListLoaded(book);
        That(missile.value == 1f, "nothing is set before Blueprinter's packs are in");
        Tuning.PacksLoaded(null);
        That(missile.value == 1f, "Blueprinter may be ready before the game has its list");
        Tuning.PacksLoaded(book);
        That(Near(missile.value, 0.05f), "then the numbers are set at once, though the game doesn't load its list again");
        book.aircraft = null;
        Tuning.ListLoaded(book);
        That(true, "an error doesn't reach the game's own loading");
    }

    private static void CheckLooks(Assembly mod)
    {
        Type type = mod.GetType("PWMk1.VFX.AircraftTrailFX");
        FieldInfo balls = AccessTools.Field(type, "enableCordiumEmbers"), glow = AccessTools.Field(type, "afterburnerScale");
        object effect = New(type);
        balls.SetValue(effect, true);
        glow.SetValue(effect, 1f);
        Looks.Calm(effect, true);
        That(!(bool)balls.GetValue(effect), "the engines throw no glowing balls");
        That(Near((float)glow.GetValue(effect), Looks.Glow), "the glow in the nozzles is restrained");
        That(Patches(AccessTools.DeclaredMethod(mod.GetType("PWMk1.PWLandingGearAnimator"), "SnapExtended"), "check") == 1, "the legs are out before the feet are solid");
    }

    /// <summary>The files of the new model, as the plugin reads them.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckModel(string folder)
    {
        List<Model.Part> parts;
        using (var file = new System.IO.Compression.GZipStream(File.OpenRead(Path.Combine(folder, "shapes.bin")), System.IO.Compression.CompressionMode.Decompress))
        using (var unpacked = new MemoryStream())
        {
            file.CopyTo(unpacked);
            parts = Model.Read(unpacked.ToArray());
        }
        That(parts.Count(part => part.Parent == "") == 35 && parts.Count(part => part.Name.Contains("door")) == 14 && parts.Count(part => part.Name.Contains("wheel")) == 3, "35 parts of the mod, 14 doors, 3 wheels");
        That(parts.Select(part => part.Name).Distinct().Count() == parts.Count, "no name twice");
        foreach (Model.Part part in parts)
        {
            That(part.Pieces.All(piece => piece.Corners.Length % 3 == 0 && piece.Corners.All(corner => corner < part.Points.Length)), part.Name + ": all corners exist");
            float right = 0f, all = 0f;
            foreach (var piece in part.Pieces)
                for (int i = 0; i < piece.Corners.Length; i += 3)
                {
                    Vector3 a = part.Points[piece.Corners[i]], b = part.Points[piece.Corners[i + 1]], c = part.Points[piece.Corners[i + 2]];
                    Vector3 face = Vector3.Cross(b - a, c - a);
                    all += face.magnitude;
                    if (Vector3.Dot(face, part.Normals[piece.Corners[i]] + part.Normals[piece.Corners[i + 1]] + part.Normals[piece.Corners[i + 2]]) > 0f) right += face.magnitude;
                }
            That(right > 0.995f * all, $"{part.Name}: {right / all:P1} of its faces look outwards");
            // The normals were made from the faces, so they can't tell a part that is inside out. The wheels and struts were.
            if (part.Name.Contains("wheel") || part.Name.StartsWith("VTOL_")) That(Volume(part) > 0f, $"{part.Name} isn't inside out");
            That(part.Normals.All(normal => Mathf.Abs(normal.magnitude - 1f) < 0.01f), part.Name + ": unit normals");
            That(Mathf.Abs(new Vector4(part.Turn.x, part.Turn.y, part.Turn.z, part.Turn.w).magnitude - 1f) < 0.001f, part.Name + ": a proper rotation");
            var pieces = Model.Pieces(part);
            if (part.Name.StartsWith("PWMk1_") && part.Name != "PWMk1_canopyGlass") That(pieces[0].Stuff == Model.Stuff.Skin, part.Name + ": the livery goes on its skin");
            That(pieces.Select(piece => piece.Stuff).Distinct().Count() == pieces.Count, part.Name + ": one piece for each material");
        }
        foreach (string name in new[] { "relief", "gloss", "shade", "finish_colour", "finish_gloss", "rail_colour", "rail_gloss", "rail_shade", "rail_relief", "flame", "flame-sheets" }.Concat(Model.Liveries.Values)) That(File.Exists(Path.Combine(folder, name + ".bin")), name + ".bin is there");
    }

    /// <summary>What the faces of a part enclose. Below zero when they look inwards.</summary>
    private static float Volume(Model.Part part)
    {
        float volume = 0f;
        foreach (var piece in part.Pieces)
            for (int i = 0; i < piece.Corners.Length; i += 3)
                volume += Vector3.Dot(part.Points[piece.Corners[i]], Vector3.Cross(part.Points[piece.Corners[i + 1]], part.Points[piece.Corners[i + 2]])) / 6f;
        return volume;
    }

    private static void CheckUndercarriage(Assembly mod)
    {
        That(Undercarriage.Angle(1f, 0f) == 0f && Undercarriage.Angle(-1f, 0f) == 0f, "the doors are shut with the legs folded");
        That(Near(Undercarriage.Angle(1f, 1f), -Undercarriage.Open) && Near(Undercarriage.Angle(-1f, Undercarriage.Early), Undercarriage.Open), "and open downwards before the legs are far out");
        That(Undercarriage.Roll(3f, 20f, true, 0.1f) == 20f && Undercarriage.Roll(20f, 60f, false, 0.1f) < 20f, "the wheels follow the ground and run down in the air");
        var legs = New(mod.GetType("PWMk1.PWLandingGearAnimator"));
        AccessTools.Field(legs.GetType(), "progress").SetValue(legs, 0.5f);
        That(Undercarriage.Progress(legs) == 0.5f, "the way of the legs can be read");
        That(Patches(AccessTools.DeclaredMethod(typeof(LiveryBehaviour), "SetLivery"), "check") == 1, "liveries are exchanged");
        That(Patches(AccessTools.DeclaredMethod(typeof(AeroPart), "CreateJoints"), "check") == 1, "the hull's joints are stiffened");
        That(Patches(AccessTools.DeclaredMethod(typeof(AeroPart), "CreateRB"), "check") == 2, "the hull's middle is kept with the aircraft");
        AircraftDefinition mk1 = New<AircraftDefinition>();
        mk1.jsonKey = Plugin.Key;
        Aircraft aircraft = New<Aircraft>(), other = New<Aircraft>();
        AccessTools.Field(typeof(Unit), "definition").SetValue(aircraft, mk1);
        That(Joints.Belongs(aircraft) && !Joints.Belongs(other) && !Joints.Belongs(null), "only the Mk.1's");
    }

    private static void CheckSkids()
    {
        int parts = 0;
        foreach (string leg in new[] { "F", "L", "R" })
        {
            foreach (string part in new[] { "VTOL_Cylinder_", "VTOL_Piston_", "VTOL_PadAxle_", "VTOL_PadCarrier_" })
            {
                Shape shape = Skids.For(part + leg).Value.Shape;
                parts++;
                That(Whole(shape), part + leg + " has unit normals and faces that look outwards");
                That(shape.Points.Count < 1500, part + leg + " is light");
            }
            foreach (string part in new[] { "VTOL_SkinArm_", "VTOL_SkinFoot_" })
            {
                That(Skids.For(part + leg + "_Inner").Value.Shape == null, part + leg + " keeps the shape of its cover");
                That(Skids.For(part + leg) == null, "and its paint outside");
                parts++;
            }
            // The covers' inner side is 17 cm below the bracket's middle in front and 43 cm behind.
            float lowest = Skids.For("VTOL_PadCarrier_" + leg).Value.Shape.Points.Min(point => point.z);
            That(Near(lowest, leg == "F" ? -0.17f : -0.43f), "foot " + leg + " stands on its cover");
        }
        That(parts == Skids.Parts, "all parts are known");
        Shape rod = new Shape().Rod(Vector3.zero, new Vector3(0f, 0f, 2f), 0.5f);
        That(Near(rod.Points.Min(point => point.z), 0f) && Near(rod.Points.Max(point => point.z), 2f) && Near(rod.Points.Max(point => new Vector2(point.x, point.y).magnitude), 0.5f), "a rod has its length and radius");
    }

    /// <summary>Each triangle's own direction, as Unity sees it, agrees with the normals of its corners.</summary>
    private static bool Whole(Shape shape)
    {
        for (int i = 0; i < shape.Triangles.Count; i += 3)
        {
            Vector3 a = shape.Points[shape.Triangles[i]], b = shape.Points[shape.Triangles[i + 1]], c = shape.Points[shape.Triangles[i + 2]];
            for (int corner = 0; corner < 3; corner++)
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), shape.Normals[shape.Triangles[i + corner]]) <= 0f) return false;
        }
        return shape.Points.Count == shape.Normals.Count && shape.Triangles.Count > 0 && shape.Normals.All(normal => Mathf.Abs(normal.magnitude - 1f) < 0.001f);
    }

    private static void CheckLaunch()
    {
        AircraftDefinition mk1 = New<AircraftDefinition>(), other = New<AircraftDefinition>();
        (mk1.jsonKey, other.jsonKey) = ("PWMK1", "Multirole1");
        That(Refused(null, mk1), "the computer can't launch it");
        That(!Refused(null, other), "it can launch others");
        That(!Refused(New<NuclearOption.Networking.Player>(), mk1), "a player can launch it");
    }

    private static bool Refused(NuclearOption.Networking.Player player, AircraftDefinition aircraft) =>
        !(bool)AccessTools.Method(typeof(Mk1Fixes.Plugin).Assembly.GetType("Mk1Fixes.Pack"), "BeforeTrySpawnAircraft").Invoke(null, new object[] { player, aircraft, default(Airbase.TrySpawnResult) });
}
