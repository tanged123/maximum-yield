// Puts the Courier mod's cargo patches on the game's real code, then checks that the plugin takes them off again.
// run.sh stubs Unity's native calls first.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;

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
        Run();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        That(CourierFixes.Gear.Install(new Harmony("check.gear")) == null, "the game's landing gear takes the patch");
        That(CourierFixes.Engines.Install(new Harmony("check.engines"), null) == null, "the game's aircraft have the sounds and haze that are copied");
        That(CourierFixes.Cargo.Install(new Harmony("check.none")) == null, "without the Courier mod, nothing is reported");

        Assembly flight = Assembly.LoadFrom(Path.GetFullPath("SuperheavyGroundPhysics.dll"));
        MethodInfo panel = AccessTools.DeclaredMethod(typeof(CargoManagerUI), "Initialize"), load = AccessTools.DeclaredMethod(typeof(UnitCargo), "SpawnFromLoadout"),
            fits = AccessTools.DeclaredMethod(typeof(CargoManagerUI), "AllowedAndFits");
        var mod = new Harmony("the.mod");
        mod.CreateClassProcessor(flight.GetType("Japensou.NuclearOption.Superheavy.SuperheavySpatialCargoRuntime+DeliveryPanel", true)).Patch();
        mod.CreateClassProcessor(flight.GetType("Japensou.NuclearOption.Superheavy.CourierManifest+Restore", true)).Patch();
        new Harmony("another.mod").Patch(panel, postfix: new HarmonyMethod(typeof(Check), nameof(Other)));
        That(Count(panel, "the.mod") == 1 && Count(load, "the.mod") == 2, "the mod puts its organizer on");

        string problem = CourierFixes.Cargo.Install(new Harmony("check.cargo"));
        That(problem == null, "the plugin finds all of it " + problem);
        That(Count(panel, "the.mod") + Count(load, "the.mod") == 0, "and takes it off");
        That(Count(panel, "another.mod") == 1, "another mod's patch on the cargo screen stays");
        That(CourierFixes.Cargo.Install(new Harmony("check.again")) != null, "a Courier version without these patches is reported");

        MethodInfo stations = AccessTools.DeclaredMethod(flight.GetType("Japensou.NuclearOption.Superheavy.SuperheavySpatialWeaponsRuntime", true), "UsesNativeBaySelectors");
        That(!(bool)stations.Invoke(null, new object[] { null }), "the mod prefers its own armament organizer");
        That(CourierFixes.BombBay.Install(new Harmony("check.bay")) == null, "the plugin finds that choice");
        That((bool)stations.Invoke(null, new object[] { null }), "and has it show the weapon stations");

        That(CourierFixes.GearView.LegName("SHGT_GearLeg_Port_03_Motion") == "Port_03" && CourierFixes.GearView.LegName("SHGT_GearLeg_Port_03_Mesh") == null, "the legs of an aircraft in the hangar are found by name");

        Assembly.LoadFrom(Path.GetFullPath("CurrentAirframeDamage.dll"));
        var gear = new Harmony("check.gearlooks");
        problem = CourierFixes.NewGear.Install(gear, null);
        That(problem == null && gear.GetPatchedMethods().Count() == 4, "the mod's landing gear is built as the new one expects " + problem);
        Skin();
        Detail();
        Engines();

        Func<float, float, CargoLimits> Bay = (width, length) => new CargoLimits(new UnityEngine.Vector3(width, 4.1f, length), 200000f);
        Func<CargoLimits, float, bool> Fits = (bay, width) =>
        {
            var unit = (VehicleDefinition)FormatterServices.GetUninitializedObject(typeof(VehicleDefinition));
            unit.width = width; unit.length = 9f; unit.height = 3f; unit.mass = 30000f;
            return (bool)fits.Invoke(null, new object[] { bay, 0f, unit });
        };
        CargoLimits courier = Bay(6.1f, 31.98f), other = Bay(6.1f, 20f);
        That(Fits(courier, 4.9f), "a 4.9 m wide vehicle fits the Courier");
        That(!Fits(courier, 5.5f), "a 5.5 m wide one doesn't clear its ramp");
        That(Fits(other, 5.5f), "other transports are left alone");
    }

    /// <summary>With the doors shut, their livery must run on from the pod beside them.</summary>
    private static void Skin()
    {
        var layout = new System.Collections.Generic.Dictionary<string, float>();
        CourierFixes.PartModel.ReadHead(new BinaryReader(new MemoryStream(CourierFixes.PartModel.Unpack("gear.bin"))), layout);
        var pose = new CourierFixes.GearPose(layout);
        var frames = new System.Collections.Generic.List<CourierFixes.Frame>();
        float worst = 0f;
        foreach (int side in new[] { 1, -1 })
            foreach (bool outer in new[] { true, false })
                for (int leaf = 0; leaf < 2; leaf++)
                {
                    pose.Doors(1f, outer, frames);
                    UnityEngine.Vector4 place = CourierFixes.SkinPlace.Of(leaf == 0 ? "DoorUpper" : "DoorLower", side, outer ? -1 : 1, 1.65f, layout);
                    foreach (float across in new[] { 0f, .5f })
                        foreach (float along in new[] { -2f, 2f })
                        {
                            System.Numerics.Vector3 at = frames[leaf].Point(new System.Numerics.Vector3(across, along, 0f));
                            float u = (along + 32f) / 64f * place.x + place.z, v = across / 16f * place.y + place.w;
                            float podU = .25f - .00727f * (at.Y + 1.65f), podV = (side > 0 ? .9535f : .6764f) - side * .0051f * (at.X + 1.196f * (at.Z - 3.17f));
                            worst = Math.Max(worst, Math.Max(Math.Abs(u - podU), Math.Abs(v - podV)));
                        }
                }
        That(worst < .0005f, "the livery runs across the shut gear doors (" + worst + " off)");
    }

    /// <summary>A 2 x 1 m plate that covers 1/68 and 1/90 of the sheet: 136 and 90 m to the whole sheet.</summary>
    private static void Detail()
    {
        That(CourierFixes.SkinDetail.Install(new Harmony("check.skin"), null) == null, "the mod's paint takes the skin detail");
        That(CourierFixes.PartModel.Unpack("skin.bin").Length == 7 * 2 + 2796216 + 5592432, "its two textures are whole");
        var measure = new CourierFixes.SheetMeasure();
        measure.Add(new UnityEngine.Vector3(2f, 0f, 0f), new UnityEngine.Vector3(0f, 0f, 1f), new UnityEngine.Vector2(2f / 136f, 0f), new UnityEngine.Vector2(0f, 1f / 90f));
        float u, v;
        That(measure.Result(out u, out v) && Math.Abs(u - 136f) < .1f && Math.Abs(v - 90.67f) < .1f, "panels get their true size (" + u + " and " + v + " m)");
        That(!new CourierFixes.SheetMeasure().Result(out u, out v), "a part without paint places is left alone");
    }

    /// <summary>Compares the new cowls with the places measured on the mod's: u = .2829 on the starboard side of a cowl, falling by .0825 a turn towards the top.</summary>
    private static void Engines()
    {
        var engines = new Harmony("check.enginelooks");
        string problem = CourierFixes.NewEngines.Install(engines, null);
        That(problem == null && engines.GetPatchedMethods().Count() == 4, "the mod's engines are built as the new ones expect " + problem);
        bool all = true;
        foreach (float x in new[] { 10.175f, 13.825f, 23.17f, 26.83f })
            foreach (int side in new[] { 1, -1 })
            {
                bool mirrored = CourierFixes.EnginePlace.Mirrored(x * side);
                UnityEngine.Vector4 place = CourierFixes.EnginePlace.Of(x * side, mirrored);
                // A quarter round the model from its top lies towards growing x, or towards shrinking x when mirrored.
                float u = .25f * place.x + place.z, v = (-2f + 32f) / 64f * place.y + place.w;
                float expectedU = .2829f - .01313f * (mirrored ? -(float)Math.PI : 0f), expectedV = (x < 18f ? .42885f : .4007f) - 2f * .01587f;
                all &= Math.Abs(u - expectedU) < .001f && Math.Abs(v - expectedV) < .001f;
                all &= mirrored == ((x == 13.825f || x == 26.83f) != side > 0);
            }
        var hull = new Harmony("check.fittings");
        That(CourierFixes.Fittings.Install(hull, null) == null && hull.GetPatchedMethods().Count() == 4, "the fittings go on when the mod's looks do");
        That(all, "the livery lies on the new cowls as on the mod's");
        bool runsOn = true;
        foreach (bool mirrored in new[] { false, true })
        {
            // The hull's own place for a spot 5 m forward and 6 m up, measured on the mod's mesh.
            UnityEngine.Vector4 place = CourierFixes.HullPlace.Of(mirrored);
            float u = (5f + 32f) / 64f * place.x + place.z, v = (6f + 8f) / 32f * place.y + place.w;
            runsOn &= Math.Abs(u - (mirrored ? .21365f : .28635f)) < .001f && Math.Abs(v - (mirrored ? .70283f : .88788f)) < .001f;
        }
        That(runsOn, "the livery runs on from the hull over the fairings");
    }

    private static void Other() { }

    private static int Count(MethodBase target, string owner)
    {
        Patches info = Harmony.GetPatchInfo(target);
        return info == null ? 0 : info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers).Count(patch => patch.owner == owner);
    }
}
