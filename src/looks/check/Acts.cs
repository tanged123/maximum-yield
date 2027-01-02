// The scenes: what the game and the mods do with each aircraft, weapon and ship, as far as a look has a part in it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Looks;
using MaximumYield.Shared;
using NuclearOption.SavedMission;
using UnityEngine;

internal static class Acts
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string Lit = "Universal Render Pipeline/Lit", Skin = "Shader Graphs/AircraftSkin";

    private static string Data(string file) { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Look).Assembly.Location), "data", file); }
    private static Reader Read(string file) { return new Reader(NativeBytes.Unpack(Data(file)), file); }
    private static object Get(object on, string field) { return AccessTools.Field(on.GetType(), field).GetValue(on); }

    private static AircraftDefinition Known(Aircraft aircraft)
    {
        var definition = (AircraftDefinition)((Unit)aircraft).definition;
        definition.unitPrefab = Engine.Of(aircraft).Object;
        Stage.Book.aircraft = new List<AircraftDefinition> { null, definition };
        Encyclopedia.Lookup = new Dictionary<string, UnitDefinition> { { definition.jsonKey, definition } };
        return definition;
    }

    /// <summary>One aircraft wears every livery in turn, a second one the first of them, and a third changes its mind.</summary>
    private static void Liveries(string title, Func<Aircraft> make, params string[] names)
    {
        Aircraft one = make();
        LiveryBehaviour wearer = Stage.Wearer(one);
        foreach (string name in names)
        {
            LiveryData livery = Stage.Livery(name);
            Stage.Put(wearer, livery);
            Stage.Say(title + " " + name + " at once: " + Stage.Of(livery.Texture));
            Stage.Wait();
            Stage.Say(title + " " + name + " then: " + Stage.Of(livery.Texture));
            Stage.Tree(title + " " + name, Engine.Of(one));
        }
        Aircraft two = make();
        Stage.Put(Stage.Wearer(two), Stage.Livery(names[0]));
        Stage.Tree(title + " again " + names[0], Engine.Of(two));
        Visit(make, names);
    }

    /// <summary>
    /// The player looks at every livery in the encyclopedia and leaves. Afterwards nothing may hold on to our pictures, neither the mods'
    /// assets nor we, and the next aircraft must get them again.
    /// </summary>
    private static void Visit(Func<Aircraft> make, string[] names)
    {
        if (Looks.Plugin.Log == null) return; // these looks aren't started in this scene
        EncyclopediaVisit.Arrived(true);
        // So that the pictures count as new, although the scene has shown them before.
        ((HashSet<string>)AccessTools.Field(typeof(Looks.Pictures), "known").GetValue(null)).Clear();
        int before = Looks.Pictures.Count, changed = 0;
        var seen = new List<KeyValuePair<LiveryData, Texture2D>>();
        LiveryBehaviour wearer = Stage.Wearer(make());
        foreach (string name in names)
        {
            LiveryData livery = Stage.Livery(name);
            seen.Add(new KeyValuePair<LiveryData, Texture2D>(livery, livery.Texture));
            Stage.Put(wearer, livery);
            Stage.Wait();
            if (livery.Texture != seen.Last().Value) changed++;
        }
        EncyclopediaVisit.Arrived(false);
        if (seen.Any(one => one.Key.Texture != one.Value)) throw new InvalidOperationException("an asset still has our picture after the encyclopedia");
        if (changed > 0 && Looks.Pictures.Count > before - changed) throw new InvalidOperationException("only " + (before - Looks.Pictures.Count) + " pictures of " + changed + " liveries let go of");
        foreach (KeyValuePair<LiveryData, Texture2D> one in seen)
        {
            Stage.Put(wearer, one.Key);
            Stage.Wait();
            if (one.Key.Texture != one.Value) changed--;
        }
        if (changed != 0) throw new InvalidOperationException("another number of liveries is ours after the encyclopedia");
    }

    private static void b52()
    {
        var models = (Array)AccessTools.Method(typeof(Looks.B52j.Shapes), "Read").Invoke(null, new object[] { Read("b52j/shapes.bin") });
        Func<Aircraft> make = () =>
        {
            Node root = Stage.Node("B52(Clone)");
            Aircraft plane = Stage.Plane(root, "B52");
            foreach (object model in models)
            {
                var shape = (Shape)Get(model, "Shape");
                Vector3 low = shape.Points.Aggregate(Vector3.Min), high = shape.Points.Aggregate(Vector3.Max);
                Node part = Stage.Node("part", root);
                Engine.Add<AeroPart>(part);
                var name = (string)Get(model, "Name");
                Stage.Show(part, Stage.Shape(name, 9, shape.Corners.Length, new Bounds((low + high) / 2f, high - low)), Stage.Paint("B52_Skin (Instance)", Skin, "_Livery", "_Normal", "_Metallic"), Stage.Paint("Glass", Lit, "_BaseMap"));
                // One that has other materials, and one of another size.
                Stage.Show(Stage.Node("other parts", part), Stage.Shape(name, 9, shape.Corners.Length + 1, new Bounds((low + high) / 2f, high - low)), Stage.Paint("B52_B52_Skin", Skin, "_Livery", "_Normal", "_Metallic"));
                Stage.Show(Stage.Node("other size", part), Stage.Shape(name, 9, shape.Corners.Length, new Bounds(low, high - low + Vector3.one)));
            }
            return plane;
        };
        Stage.ModsAreIn();
        Stage.Mission();
        Aircraft one = make();
        Stage.Wake(one);
        Stage.Tree("B-52J", Engine.Of(one));
        foreach (string[] measure in new[] { new[] { "B52Systems.AeroCentres", "Compute" }, new[] { "B52Systems.Structure", "Verts" } })
        {
            MethodInfo method = AccessTools.Method(Stage.Mod("B52Systems", measure[0]), measure[1], new[] { typeof(AeroPart) });
            Stage.Watch(method, typeof(Acts), "Measures");
            foreach (AeroPart part in one.GetComponentsInChildren<AeroPart>(true)) method.Invoke(null, new object[] { part });
        }
        Stage.Tree("B-52J, measured", Engine.Of(one));
        Liveries("B-52J", () => { Aircraft next = make(); Stage.Wake(next); return next; }, "B52_USAF_livery", "B52_USAF_clean_livery", "B52_Boscali_livery", "B52_SIOP_livery", "B52_SEA_livery", "B52_Primeva_livery", "somebody_elses");

        foreach (string key in new[] { "B52_GBU31", "B52_AGM154_x4", "AGM68", null })
        {
            var rack = Engine.New<WeaponMount>();
            rack.jsonKey = key;
            rack.prefab = Weapon();
            rack.info = Engine.New<WeaponInfo>();
            rack.info.weaponPrefab = Weapon();
            if (key == "B52_GBU31") rack.Initialize();
            else AccessTools.Method(typeof(Hardpoint), "SpawnMount").Invoke(Engine.New<Hardpoint>(), new object[] { null, new Loadout.Mount(rack), null });
            Stage.Tree("rack " + key, Engine.Of(rack.prefab));
            Stage.Tree("weapon " + key, Engine.Of(rack.info.weaponPrefab));
        }
    }

    private static bool Measures(AeroPart part)
    {
        Stage.Say("measured: " + string.Join(" ", part.GetComponentsInChildren<MeshFilter>(true).Select(f => Stage.Of(f.sharedMesh))));
        return false;
    }

    private static GameObject Weapon()
    {
        Node root = Stage.Node("weapon");
        foreach (bool backwards in new[] { true, false })
        {
            Node part = Stage.Show(Stage.Node("B52_model", root, new Vector3(1f, 2f, 3f)), Stage.Shape("bomb", 12));
            if (backwards) part.Turn = new Quaternion(0f, 1f, 0f, 0f);
            part.Scale = new Vector3(2f, 2f, 2f);
        }
        return root.Object;
    }

    private static readonly string[] Bombers = { "bdf_matte_gray", "bdf_forest_green", "pala_matte_black", "pala_desert_camo" };

    private static void centurion() { Bomber("centurion", "baanish_centurion", "Centurion_skin", Bombers.Select(n => "centurion_" + n).Concat(new[] { "MY_Centurion_Sea", "MY_Centurion_Arctic" }).ToArray(), false); }

    private static void praetor() { Bomber("praetor", "baanish_praetor", "Praetor_skin", Bombers.Select(n => "Praetor_" + n).Concat(new[] { "MY_Praetor_Sea", "MY_Praetor_Arctic" }).ToArray(), true); }

    private static void trident()
    {
        Stage.ModsAreIn();
        Func<Aircraft> make = () =>
        {
            Node root = Stage.Node("PB22(Clone)");
            Stage.Show(Stage.Node("hull", root), Stage.Shape("hull", 9), Stage.Paint("PB22_skin (Instance)", Skin, "_Livery", "_Normal", "_Metallic"));
            return Stage.Plane(root, "PB22Trident");
        };
        Known(make());
        Stage.Mission();
        Liveries("PB-22", make, new[] { "grey", "maritime", "lowlevel" }.SelectMany(p => new[] { "", "_bdf", "_pala" }, (p, o) => "PB22_livery_" + p + o).ToArray());
    }

    private static void Bomber(string folder, string key, string skin, string[] liveries, bool borrows)
    {
        Looks.Bombers.Addition[] additions = Looks.Bombers.Addition.Read(Read(folder + "/" + folder + "_shapes.bin"));
        // Every aircraft of a kind shares the mod's meshes.
        var shared = new Dictionary<string, Mesh>();
        for (int i = 0; i < additions.Length; i++)
        {
            Mesh mesh = shared[additions[i].Path] = Stage.Shape("mesh " + i, additions[i].Before, additions[i].Material + 2);
            // The faces that move have to be there.
            int most = additions[i].Moves.SelectMany(m => m.faces).Select(f => f * 3 + 3).DefaultIfEmpty(0).Max(), points = additions[i].Before;
            if (most > points) Engine.Data(mesh).Triangles[additions[i].Material] = Enumerable.Range(0, most).Select(c => c % points).ToArray();
        }
        bool leaveOut = false;
        Func<Aircraft> make = () =>
        {
            Node root = Stage.Node(folder + "(Clone)");
            Aircraft plane = Stage.Plane(root, key);
            foreach (KeyValuePair<string, Mesh> part in shared)
                Stage.Show(Stage.Path(root, part.Key), leaveOut ? Stage.Shape("another", 5) : part.Value, Stage.Paint(skin + " (Instance)", Skin, "_Livery", "_Normal", "_Metallic"), Stage.Paint("Glass", Lit, "_BaseMap"));
            if (!borrows) return plane;
            Material pair = Stage.Paint("Praetor_pair_bdf_matte_gray", Skin, "_Basecolor", "_Livery"), other = Stage.Paint("Praetor_pair_pala_matte_black", Skin, "_Basecolor", "_Livery");
            Stage.Show(Stage.Node("livery_pairs", root), Stage.Shape("list", 3), pair, other, Stage.Paint("Praetor_pair_bdf_forest_green", Skin, "_Basecolor", "_Livery"), Stage.Paint("Praetor_pair_pala_desert_camo", Skin, "_Basecolor", "_Livery"));
            Node leg = Stage.Path(root, "fuselage_F/cockpit/gearhinge_F/gear_F/gear_F_mesh"), wheel = Stage.Path(root, "fuselage_F/cockpit/gearhinge_F/gear_F/gear_unsprung_F/wheel_F/wheel_F_mesh");
            Stage.Show(leg, Stage.Shape("leg", 3), Stage.Paint("Praetor_skin", Skin, "_Livery"));
            Stage.Show(wheel, Stage.Shape("wheel", 3), Stage.Paint("Centurion_wheel", Skin, "_Livery"));
            return plane;
        };
        Aircraft known = make();
        Known(known);
        Stage.ModsAreIn();
        Stage.Mission();
        Stage.Tree(folder + " in the encyclopedia", Engine.Of(known));
        Liveries(folder, () => { Aircraft next = make(); Stage.Wake(next); return next; }, liveries);
        leaveOut = true;
        Aircraft strange = make();
        Stage.Wake(strange);
        Stage.Tree(folder + " of another version", Engine.Of(strange));
    }

    private static void phantom()
    {
        Type rig = Stage.Mod("F4PhantomMod", "F4PhantomMod.F4EngineHeatHazeRig");
        object air = Activator.CreateInstance(rig, true);
        foreach (string field in new[] { "coreMatInst", "plumeMatInst" })
        {
            Material paint = Stage.Paint(field, Lit);
            paint.SetTexture("_BumpMap", Stage.Picture("narrow waves"));
            paint.SetFloat("_DistortionStrengthScaled", 1f);
            AccessTools.Field(rig, field).SetValue(air, paint);
        }
        // Without an aircraft the mod's own part returns at once.
        Stage.Call(air, rig, "Resolve", null, null);
        foreach (string field in new[] { "coreMatInst", "plumeMatInst" })
        {
            var paint = (Material)AccessTools.Field(rig, field).GetValue(air);
            Stage.Call(null, rig, "ApplyMaterialDistortion", paint, .05f);
            Stage.Say(field + ": " + Stage.Of(paint.GetTexture("_BumpMap")) + ", strength " + paint.GetFloat("_DistortionStrengthScaled"));
        }
        // Two places a tenth of a particle apart must be fetched from almost the same place, or the picture falls apart into dots.
        float worst = 0f, rim = 0f;
        for (float y = -1f; y <= 1f; y += .05f)
            for (float x = -1f; x <= 1f; x += .05f)
            {
                var here = Looks.F4e.HotAirLook.Slope(x, y);
                var beside = Looks.F4e.HotAirLook.Slope(x + .2f, y);
                worst = Math.Max(worst, Math.Max(Math.Abs(here.Item1 - beside.Item1), Math.Abs(here.Item2 - beside.Item2)));
                if (x * x + y * y >= 1f) rim = Math.Max(rim, Math.Abs(here.Item1) + Math.Abs(here.Item2));
            }
        if (worst > .6f || rim > 0f) Console.WriteLine("THROWN the waves are too steep: " + worst + ", at the rim " + rim);
    }

    private static void yulong()
    {
        string[] pictures = { "J36_Skin_BaseNormal_2K", "J36_Skin_AO_2K", "J36_Skin_MetallicSmoothness_2K", "J36_Skin_BaseColor_2K", "J36_Skin_Mix2_BaseColor_2K", "J36_Glass" };
        Node root = Stage.Node("J36");
        Aircraft plane = Stage.Plane(root, "Eroge_J36_Yulong");
        for (int i = 0; i < 3; i++)
        {
            Material paint = Stage.Paint("skin " + i, i == 2 ? Lit : Skin);
            foreach (string picture in i == 2 ? pictures.Skip(5) : pictures.Take(4 + i)) paint.SetTexture("_" + picture, Stage.Picture(picture));
            Stage.Show(Stage.Node("part " + i, root), Stage.Shape("part " + i, 6), paint);
        }
        // The battle in the menu, before the mods are in.
        Stage.Mission();
        Known(plane);
        Stage.ModsAreIn();
        LiveryBehaviour wearer = Stage.Wearer(plane);
        LiveryData early = Stage.Livery("early", pictures[3]);
        Stage.Put(wearer, early);
        Stage.Say("before the mission: " + Stage.Of(early.Texture));
        Stage.Mission();
        foreach (string picture in pictures.Concat(new[] { "somebody else's" }))
        {
            LiveryData livery = Stage.Livery("a livery", picture);
            Stage.Put(wearer, livery);
            Stage.Say(picture + ": " + Stage.Of(livery.Texture));
        }
        Stage.Tree("J-36", root);
    }

    private static void primrose()
    {
        // Every part with as many materials as ours have, one with another number, and one that we don't know.
        MethodInfo read = AccessTools.Method(typeof(Looks.P220.Shapes), "Read");
        var ours = Looks.P220.Shapes.Files.SelectMany(file => (List<ValueTuple<string, Shape>>)read.Invoke(null, new object[] { Read("p220/" + file) })).ToArray();
        Func<string, Aircraft> make = name =>
        {
            Node root = Stage.Node(name);
            Aircraft plane = Stage.Plane(root, "P220Primrose");
            foreach (ValueTuple<string, Shape> one in ours.Where(one => !one.Item1.StartsWith("wheel_seal")))
                Stage.Show(Stage.Node(one.Item1, root), Stage.Shape(one.Item1, 9, one.Item2.Corners.Length), one.Item2.Corners.Select((_, i) => Stage.Paint(i == 0 ? "P220_skin (Instance)" : "P220_metal " + i, Skin, "_Livery", "_Normal", "_Metallic")).ToArray());
            Stage.Show(Stage.Node("engine_1", Stage.Node("other version", root)), Stage.Shape("engine_1", 9, 2), Stage.Paint("P220_bay", Skin, "_Livery", "_Normal"));
            Stage.Show(Stage.Node("fuselage", root), Stage.Shape("fuselage", 9), Stage.Paint("P220_skin (Instance)", Skin, "_Livery", "_Normal", "_Metallic"));
            // In flight the wing is a part of its own, which only the game's list leads to.
            Node wing = Stage.Show(Stage.Node("wing"), Stage.Shape("wing", 9), Stage.Paint("P220_skin (Instance)", Skin, "_Livery", "_Normal", "_Metallic"));
            AccessTools.Field(typeof(Unit), "partLookup").SetValue(plane, new List<UnitPart> { null, Stage.Part(wing) });
            return plane;
        };
        // One that comes before anything is prepared, in the menu's battle or the hangar.
        Aircraft early = make("P220Primrose(Clone)");
        Stage.Wake(early);
        Stage.Tree("early", Engine.Of(early));
        Stage.ModsAreIn();
        Known(make("P220Primrose"));
        Stage.Mission();
        Liveries("P220", () => { Aircraft next = make("P220Primrose(Clone)"); Stage.Wake(next); return next; }, "P220_livery_plink", "P220_livery_civil", "P220_livery_pala", "P220_livery_royal", "somebody_elses");
        foreach (string name in new[] { "P220Primrose(Clone)", "COIN(Clone)" })
        {
            Node radar = Stage.Show(Stage.Node("Radome"), Stage.Shape("Radome", 9), Stage.Paint("P220_skin", Skin, "_Livery"));
            var loads = Engine.New<WeaponManager>();
            AccessTools.Field(typeof(WeaponManager), "aircraft").SetValue(loads, make(name));
            AccessTools.Field(typeof(WeaponManager), "skinnables").SetValue(loads, new List<Renderer> { null, radar.Transform.GetComponent<Renderer>(), Engine.Add<MeshRenderer>(Stage.Node("no shape")) });
            AccessTools.Method(typeof(WeaponManager), "UpdateColorables").Invoke(loads, new object[AccessTools.Method(typeof(WeaponManager), "UpdateColorables").GetParameters().Length]);
            Stage.Tree("radar on " + name, radar);
        }
    }

    private static void varun()
    {
        // The skin is one of several materials, and the wing is a part of its own in flight.
        Func<Aircraft> make = () =>
        {
            Node root = Stage.Node("baanish_varun(Clone)");
            Aircraft plane = Stage.Plane(root, "baanish_varun");
            Func<string, Material> paint = name => Stage.Paint(name, Skin, "_Livery", "_Basecolor", "_Normal", "_Metallic");
            Stage.Show(Stage.Node("fuselage", root), Stage.Shape("fuselage", 9, 2), paint("varun_Skin (Instance)"), paint("varun_Well (Instance)"));
            Node wing = Stage.Show(Stage.Node("wing1_L"), Stage.Shape("wing1_L", 9), paint("varun_Skin (Instance)"));
            AccessTools.Field(typeof(Unit), "partLookup").SetValue(plane, new List<UnitPart> { null, Stage.Part(wing) });
            Stage.Wake(plane);
            return plane;
        };
        Stage.ModsAreIn();
        Known(make());
        Stage.Mission();
        Liveries("Varun", make, Looks.Varun.VarunLook.Liveries.Select(name => "varun_livery_" + name + "_data").Append("somebody_elses").ToArray());
    }

    private static void drone()
    {
        // The livery's picture is fetched from the graphics card. Here every livery is half one colour and half another.
        var pixels = new Color32[Looks.Fq20an.NoseSheet.Size * Looks.Fq20an.NoseSheet.Size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = i < pixels.Length / 2 ? new Color32(200, 180, 150, 255) : new Color32(90, 80, 60, 255);
        Stage.Answer = pixels;
        Stage.Give<Color32[]>(AccessTools.Method(typeof(Looks.Fq20an.DroneNoseLook), "Read"));
        Reader file = Read("fq20an/nose.bin");
        file.Kind("FQN2");
        Vector3[] shape = Shape.Read(file, file.Int()).Points;
        // In the game both shapes are cut up, so neither how many points they have nor where the cuts are may matter.
        Vector3 low = new Vector3(-.8325f, .0584f, -1.4592f), high = new Vector3(.8325f, .9620f, 1.7195f);
        int framePoints = 3140;
        Func<string, Aircraft> make = name =>
        {
            Node root = Stage.Node(name + "(Clone)"), cockpit = Stage.Path(root, "liftFan/cockpit"), hinge = Stage.Path(cockpit, "canopyHinge");
            Aircraft plane = Stage.Plane(root, name);
            Func<string, Node, int, string, Renderer> show = (part, under, points, paint) =>
                Stage.Show(Stage.Node(part, under), Stage.Shape(part, points), Stage.Paint(paint, Skin, "_Livery", "_Basecolor", "_Normal", "_Metallic", "_AO")).Transform.GetComponent<Renderer>();
            Renderer frame = show("canopyFrame", hinge, framePoints, "FS20 CTOL paint SmallFighter1_skin");
            Mesh frameShape = frame.transform.GetComponent<MeshFilter>().sharedMesh;
            Engine.Data(frameShape).Box = new Bounds((low + high) / 2f, high - low);
            Node on = Engine.Of(frame);
            var inside = new[] { null, show("canopy_int", on, 9, "glass"), show("canopyFrame_int", on, 9, "interior"), show("cockpit_int", cockpit, 9, "interior") };
            var outside = new[] { frame, null, show("canopy", on, 9, "glass"), show("cockpit_int_simple", cockpit, 9, "black") };
            show("FQ-20A seat camera", Engine.Of(show("EjectionSeat", Stage.Path(cockpit, "pilot"), 9, "seat")), 9, "camera");
            Node far = Engine.Of(show("cockpit_LOD1", cockpit, 296, "LOD"));
            Mesh distant = far.Transform.GetComponent<MeshFilter>().sharedMesh;
            // The canopy's top, a cut beside it, a place on the nose itself and one beside the nose.
            Vector3[] tops = { new Vector3(0f, 1.05f, .12f), new Vector3(-.101f, .981f, .096f), shape[shape.Length / 2], new Vector3(1.2f, .9f, .1f) };
            tops.CopyTo(Engine.Data(distant).Vertices, 0);
            Type paints = Stage.Mod("VortexConventional", "JpT.NuclearOption.VortexConventional.Fs20LodPaintBinding");
            AccessTools.Field(paints, "Original").SetValue(Engine.Add(far, paints), distant);
            var canopy = Engine.Add<Canopy>(on);
            FieldInfo hinges = AccessTools.Field(typeof(Canopy), "canopyHinges");
            hinges.SetValue(canopy, Array.CreateInstance(hinges.FieldType.GetElementType(), 1));
            AccessTools.Field(typeof(Aircraft), "cockpitRenderers").SetValue(plane, inside);
            AccessTools.Field(typeof(Aircraft), "exteriorRenderers").SetValue(plane, outside);
            AccessTools.Field(typeof(Unit), "partLookup").SetValue(plane, new List<UnitPart> { null, Stage.Part(cockpit, frame) });
            return plane;
        };
        Action<string, Aircraft> whole = (title, plane) =>
        {
            Stage.Tree(title, Engine.Of(plane));
            Canopy canopy = plane.GetComponentsInChildren<Canopy>(true).Single();
            Stage.Say(title + ": hinges " + ((Array)Get(canopy, "canopyHinges")).Length);
            foreach (string list in new[] { "cockpitRenderers", "exteriorRenderers" })
                Stage.Say(title + ": " + list + " " + string.Join(" ", ((Renderer[])AccessTools.Field(typeof(Aircraft), list).GetValue(plane)).Select(r => r == null ? "-" : r.name + (r.enabled ? "" : " (off)"))));
            foreach (Component far in Engine.Below(Engine.Of(plane)).SelectMany(n => n.Components).Where(c => c.GetType().Name == "Fs20LodPaintBinding"))
            {
                var mesh = (Mesh)Get(far, "Original");
                Stage.Say(title + ": far away " + Stage.Of(mesh) + ", heights " + string.Join(" ", mesh.vertices.Take(4).Select(p => p.y.ToString("F3"))));
            }
        };
        Stage.ModsAreIn();
        // The stand-in engine doesn't copy aircraft, so the template itself puts on the liveries.
        Aircraft template = make("JP_FQ20_AN"), other = make("JP_FQ20_A");
        Known(template);
        Stage.Mission();
        whole("FQ-20AN", template);
        whole("FQ-20A", other);
        foreach (Aircraft plane in new[] { template, other })
        {
            LiveryBehaviour wearer = Stage.Wearer(plane);
            Renderer nose = plane.transform.Find("liftFan/cockpit/canopyHinge/canopyFrame").GetComponent<Renderer>();
            foreach (bool again in new[] { false, true })
            {
                // The game's part, and what the game puts on it.
                LiveryData livery = Stage.Livery("a livery");
                nose.sharedMaterial.SetTexture("_Livery", livery.Texture);
                Stage.Put(wearer, livery);
                if (again) Stage.Put(wearer, livery);
                Stage.Say("at once: " + Stage.Of(nose.sharedMaterial));
                Stage.Wait();
                Stage.Say("then: " + Stage.Of(nose.sharedMaterial));
            }
        }
        // Another version of the mod.
        Action<Aircraft> fits = plane => Looks.Fq20an.DroneNoseLook.Fits(plane.transform.Find("liftFan/cockpit/canopyHinge/canopyFrame").GetComponent<MeshFilter>().sharedMesh);
        fits(other);
        high.y += .1f;
        Aircraft strange = make("JP_FQ20_AN");
        bool refused = false;
        try { fits(strange); }
        catch (InvalidOperationException) { refused = true; }
        if (!refused) throw new Exception("the nose goes onto a canopy frame of another size");
    }

    /// <summary>The game's parts of the Su-25 0.1.0, and what the mod wears on its outside. A star stands for Left and Right.</summary>
    private const string FrogfootParts = "nose cockpit fuselage_F fuselage_R tail vstab_R hstab_L hstab_R wing1_L wing1_R wing2_L wing2_R wing3_L wing3_R wingtip_L wingtip_R engine_L engine_R",
        FrogfootOutside = "Fuselage Tail Cockpit CanopyArch CanopyArchInner CanopyGlass FrontArch FrontArchInner FrontGlass AntennasFuselage AntennasNose AntennasTail Chaffs Gun Optics Ladder LadderExtract Step "
            + "GearBoxNose LightRed LightGreen Wing* Engine* EngineIntakes* EngineNozzle* EngineExhaust* Flares* Intake* Turbine* GearBox* HorizontalStabilizer* Airbrake* AirbrakeUp1* AirbrakeUp2* AirbrakeDown1* AirbrakeDown2* "
            + "LightBoxLanding* LightLanding* Pylon1* Pylon2* Pylon3* Pylon4* Pylon5* Slat1* Slat2* Slat3* Slat4* Slat5*",
        FrogfootDoors = "GearDoorFront* GearDoorUp* GearDoorBack* GearDoorNoseBack* GearDoorNoseFront* LegMain*";

    private static IEnumerable<string> Sides(string names) { return names.Split(' ').SelectMany(n => n.EndsWith("*") ? new[] { n.TrimEnd('*') + "Left", n.TrimEnd('*') + "Right" } : new[] { n }); }

    private static void frogfoot()
    {
        int strange = 0;
        string key = "Su25_Frogfoot";
        Func<Aircraft> make = () =>
        {
            Node root = Stage.Node(key + "(Clone)");
            Aircraft plane = Stage.Plane(root, key);
            Texture camouflage = Stage.Picture("camouflage");
            Func<string, Material> paint = name => { Material m = Stage.Paint(name, Lit, "_BaseMap"); m.SetTexture("_BaseMap", camouflage); return m; };
            Material plain = paint("Su-25_material_0 (Instance)");
            var parts = new Dictionary<string, AeroPart> { { "", Stage.Part(root) } };
            foreach (string name in FrogfootParts.Split(' ').Skip(strange == 1 ? 1 : 0))
            {
                // The hidden parts of the aircraft that it was made from.
                Node part = Stage.Show(Stage.Node(name, root, new Vector3(name.Length * .1f, .2f, -.3f)), Stage.Shape("hidden " + name, 6), Stage.Paint("COIN_skin", Skin, "_Livery", "_Basecolor", "_Normal", "_Metallic", "_AO", "_NormalDmg"));
                parts[name] = Stage.Part(part, part.Transform.GetComponent<Renderer>());
            }
            foreach (string leg in new[] { "gear_F_sprung cockpit", "gear_L_sprung wing1_L", "gear_R_sprung wing1_R" })
                if (parts.ContainsKey(leg.Split(' ')[1]))
                {
                    var gear = Engine.Add<LandingGear>(Stage.Node(leg.Split(' ')[0], Engine.Of(parts[leg.Split(' ')[1]])));
                    AccessTools.Field(typeof(LandingGear), "wheelRadius").SetValue(gear, .4f);
                    AccessTools.Field(typeof(LandingGear), "compressionDistance").SetValue(gear, .1f);
                    AccessTools.Field(typeof(LandingGear), "wheelSpeed").SetValue(gear, 3f);
                }
            Node outside = strange == 2 ? root : Stage.Node("Su25Exterior", root), old = Stage.Node("Su25GearVisuals", root);
            var seen = new List<Renderer> { null };
            foreach (string name in Sides(FrogfootOutside))
            {
                Node shown = Stage.Show(Stage.Node(name, outside, new Vector3(.1f, 0f, .2f)), Stage.Shape(name, 9), name.Contains("Glass") ? paint("Glass") : plain);
                if (name == "Step") shown.Active = false;
                seen.Add(shown.Transform.GetComponent<Renderer>());
            }
            foreach (string name in Sides(FrogfootDoors)) Stage.Show(Stage.Node(name, old), Stage.Shape(name, 9), plain);
            Stage.Show(Stage.Node("LeverUpLeft", root), Stage.Shape("lever", 9), plain);
            // The mod's cockpit, below the game's part, and the game's own levers without a shape. A strange version lacks its panel.
            var inside = new List<Renderer> { null };
            if (parts.ContainsKey("cockpit"))
            {
                Node cockpit = Engine.Of(parts["cockpit"]), cabin = Stage.Node("Su25Cockpit", cockpit, new Vector3(0f, -1.75f, 0f)), body = Stage.Node("Cockpit_root", cabin), levers = Stage.Node("cockpit_int", cockpit);
                foreach (string name in new[] { "Panel", "Hub", "Seat" }.Skip(strange == 2 ? 1 : 0)) inside.Add(Stage.Show(Stage.Node(name, body), Stage.Shape("in " + name, 9), paint("Su25CockpitPanel")).Transform.GetComponent<Renderer>());
                foreach (string name in new[] { "FrontArchInner_Interior", "CanopyArchInner_Interior" }) inside.Add(Stage.Show(Stage.Node(name, cabin), Stage.Shape(name, 9), plain).Transform.GetComponent<Renderer>());
                Stage.Node("joystick", levers, new Vector3(0f, .5f, .2f));
                Stage.Node("throttle", Stage.Node("throttleZero", levers));
                var moves = Engine.Add<Cockpit>(cockpit);
                FieldInfo throttles = AccessTools.Field(typeof(Cockpit), "throttles");
                Array one_ = Array.CreateInstance(throttles.FieldType.GetElementType(), 1);
                one_.SetValue(Activator.CreateInstance(throttles.FieldType.GetElementType(), true), 0);
                throttles.SetValue(moves, one_);
            }
            AccessTools.Field(typeof(Aircraft), "cockpitRenderers").SetValue(plane, inside.ToArray());
            Stage.Show(Stage.Node("PanelInterior", root), Stage.Shape("panel", 9), plain);
            Stage.Show(Stage.Node("RudderUp", Engine.Of(parts["tail"])), Stage.Shape("rudder", 9), plain);
            AccessTools.Field(typeof(Aircraft), "exteriorRenderers").SetValue(plane, seen.ToArray());
            AccessTools.Field(typeof(Aircraft), "gearTransitionDuration").SetValue(plane, 5f);
            AccessTools.Field(typeof(Unit), "partLookup").SetValue(plane, parts.Values.Cast<UnitPart>().ToList());
            return plane;
        };
        // One in the hangar, before anything is prepared: it has to make everything itself.
        Aircraft early = make();
        Stage.Wake(early);
        Whole("early", early);
        Stage.Wait();
        Whole("early, with the pictures", early);
        Stage.ModsAreIn();
        Known(make());
        Stage.Mission();

        Aircraft one = make();
        Stage.Wake(one);
        Whole("Su-25", one);
        // The gear goes up and comes down again.
        Component view = Engine.Of(one).Components.FirstOrDefault(c => c.GetType().Name == "GearView");
        foreach (LandingGear.GearState state in new[] { LandingGear.GearState.LockedExtended, LandingGear.GearState.Retracting, LandingGear.GearState.LockedRetracted, LandingGear.GearState.Extending, LandingGear.GearState.LockedExtended })
        {
            one.gearState = state;
            for (int frame = 0; frame < 55 && view != null; frame++)
            {
                AccessTools.Method(view.GetType(), "LateUpdate").Invoke(view, null);
                if (frame % 9 == 0) Stage.Say(state + " " + frame + ": " + Places(one));
            }
        }
        // A wheel breaks off, and then parts of the aircraft.
        foreach (LandingGear gear in one.GetComponentsInChildren<LandingGear>(true).Take(2)) Raise(typeof(LandingGear), gear, "onGearBreak", gear);
        Whole("after a hard landing", one);
        foreach (AeroPart part in one.GetComponentsInChildren<AeroPart>(true).Where(p => p.name == "wing2_L" || p.name == "tail").ToArray()) Raise(typeof(UnitPart), part, "OnDetach", part);
        Whole("shot down", one);

        Aircraft next = make();
        Stage.Wake(next);
        foreach (string name in new[] { "Su25Camouflage", "somebody_elses", "Su25Camouflage" })
        {
            LiveryData livery = Stage.Livery(name);
            livery.Glossiness = .3f;
            Stage.Put(Stage.Wearer(next), livery);
            Stage.Say(name + ": " + Stage.Of(livery.Texture) + " " + livery.Glossiness);
        }
        // The Su-39 wears the same asset's livery, in its own grey, and the Su-25 beside it stays green.
        key = "MY_Su39";
        Aircraft hunter = make();
        Stage.Wake(hunter);
        Stage.Wait();
        Whole("the Su-39", hunter);
        foreach (Aircraft wearer in new[] { hunter, next })
        {
            LiveryData shared = Stage.Livery("Su25Camouflage");
            Stage.Put(Stage.Wearer(wearer), shared);
            Stage.Wait();
            Stage.Say(wearer.name + " leaves in the shared livery: " + Stage.Of(shared.Texture));
        }
        key = "Su25_Frogfoot";
        for (strange = 1; strange < 3; strange++)
        {
            Aircraft other = make();
            Stage.Wake(other);
            Whole("another version " + strange, other);
        }
    }

    /// <summary>The planes that our plugin Plane Variants makes from others: each with its own paint, while the original beside it keeps its own.</summary>
    private static void variants()
    {
        Stage.Watch(AccessTools.Method(typeof(LiveryBehaviour), "SetLivery"), typeof(Acts), "Arrives");
        Stage.ModsAreIn();
        string parts = "tail fuselage_F fuselage_R wingtip_L wingtip_R";
        Known(Variant("P220PrimroseM", "P220_skin (Instance)", parts));
        Stage.Mission();
        foreach (string key in new[] { "MY_MiG29K", "mig29smt_Fulcrum" }) Coat(Variant(key, "MiG29_skin (Instance)", "fuselage"), "MiG29_livery_bdf_steel");

        foreach (string key in new[] { "P220PrimroseM", "P220Primrose" })
        {
            Aircraft plane = Variant(key, "P220_skin (Instance)", parts);
            Stage.Wake(plane);
            Whole(key, plane);
            Coat(plane, "P220_livery_plink");
        }
        // A later version of the mod without one of the parts.
        Aircraft other = Variant("P220PrimroseM", "P220_skin (Instance)", "tail fuselage_F");
        Stage.Wake(other);
        Whole("another version", other);

        Navy();
    }

    /// <summary>The variants whose originals paint themselves. Their mods' own paint is left out; what comes after it is ours.</summary>
    private static void repainted()
    {
        const string Lancer = "tail rudder_L RudderPivot/rudder_R Slime_tail Slime_rudder_L engines_L engines_R intake_L intake_R nozzle_L_in nozzle_L_out nozzle_R_in nozzle_R_out ElevatorPivot_L/elevator_L ElevatorPivot_R/elevator_R fuselage";
        Stage.ModsAreIn();
        Stage.Mission();
        var hull = new KeyValuePair<string, int>[0];
        foreach (string[] jet in new[]
        {
            new[] { "MY_Su57M", "Su57.Felon", "Su57.Su57Liveries", "engine_L engine_R BN_L/nozzle_L BN_R/nozzle_R fuselage" }, new[] { "Su57_Felon", "Su57.Felon", "Su57.Su57Liveries", "engine_L engine_R BN_L/nozzle_L BN_R/nozzle_R fuselage" },
            new[] { "MY_B1R", "B1B.Lancer", "B1B.B1BLiveries", Lancer, "another version of the mod" }, new[] { "MY_B1R", "B1B.Lancer", "B1B.B1BLiveries", Lancer }, new[] { "B1B_Lancer", "B1B.Lancer", "B1B.B1BLiveries", Lancer },
        })
        {
            Aircraft plane = Variant(jet[0], "their paint", jet[3]);
            bool whole = jet.Length == 4, ours = jet[0].StartsWith("MY_");
            if (whole && jet[3] == Lancer) foreach (KeyValuePair<string, int> piece in hull) Stage.Show(Stage.Node(piece.Key, Engine.Of(plane)), Stage.Shape(piece.Key, piece.Value), Stage.Paint("their paint", "_Livery"));
            Stage.Wake(plane);
            if (!whole) hull = Pieces("FlatNozzleLook", "MY_B1R");
            if (!Stage.Damaged) Renewed(jet[0], plane, whole && ours);
            Type shop = Stage.Mod(jet[1], jet[2]);
            MethodInfo apply = AccessTools.Method(shop, "Apply", new[] { typeof(int) });
            Stage.Skip(apply);
            object painter = Engine.Add(Engine.Of(plane), shop);
            AccessTools.Field(shop, "aircraft").SetValue(painter, plane);
            AccessTools.Field(shop, "paintedSurfaces").SetValue(painter, plane.GetComponentsInChildren<Renderer>(true).Where(one => one.name.IndexOf('|') < 0).ToArray());
            apply.Invoke(painter, new object[] { 0 });
            Stage.Tree(jet[0] + " at once", Engine.Of(plane));
            Stage.Wait();
            Whole(jet[0], plane);
            if (!ours && plane.GetComponentsInChildren<Renderer>(true).Any(one => one.sharedMaterial.name.StartsWith("Looks") || one.forceRenderingOff)) Console.WriteLine("THROWN the original has the variant's look");
        }

        // Ours too, but its paint is part of its skin.
        foreach (string[] plane in new[]
        {
            new[] { "MY_AC48", "fuselage cockpit_F cockpit_R pylon_L pylon_R tailboom_L tailboom_R" }, new[] { "BS_UC48Bustard", "fuselage cockpit_F cockpit_R pylon_L pylon_R tailboom_L tailboom_R" }, new[] { "MY_AC48", "fuselage cockpit_F" },
        })
        {
            Aircraft transport = Variant(plane[0], "UC-48 skin", plane[1]);
            Stage.Wake(transport);
            Stage.Wait();
            Whole(plane[0], transport);
            if (!Stage.Damaged && transport.GetComponentsInChildren<Renderer>(true).Count(one => one.sharedMaterial.name == "Looks AC-48 skin") != (plane[0] == "MY_AC48" ? plane[1].Split(' ').Length : 0)) Console.WriteLine("THROWN the wrong aircraft is dark grey, or not all of it");
        }

        Type asks = Stage.Mod("Su34Fullback_V2.0.0", "Su34.Su34Runtime"), pictures = Stage.Mod("Su34Fullback_V2.0.0", "Su34.Materials");
        Stage.Skip(AccessTools.Method(asks, "SkinIndex"));
        foreach (string key in new[] { "MY_Su34MP", "Su34_Fullback" })
        {
            Aircraft plane = Variant(key, "their paint", "Su34_Part_Forward__c09 Su34_Part_Rear");
            Stage.Wake(plane);
            object asking = Activator.CreateInstance(asks); // not on the plane, where it would never come to rest
            AccessTools.Field(asks, "aircraft").SetValue(asking, plane);
            int first = (int)Stage.Call(asking, asks, "SkinIndex");
            Stage.Wait();
            int then = (int)Stage.Call(asking, asks, "SkinIndex");
            Stage.Say(key + " wears " + first + ", then " + then + (then == first ? "" : ": " + Stage.Of((Texture2D)AccessTools.Method(pictures, "Skin", new[] { typeof(int) }).Invoke(null, new object[] { then }))));
            if (first != 0 || (key == "Su34_Fullback" && then != 0)) Console.WriteLine("THROWN the Su-34's own paint is gone");
            Whole(key, plane);
        }

        Hovering();
        Seats();
    }

    /// <summary>Which of a mod's meshes a look has another shape for: their names and numbers of points.</summary>
    private static KeyValuePair<string, int>[] Pieces(string type, string key)
    {
        Type kind = AppDomain.CurrentDomain.GetAssemblies().Select(one => one.GetType("Looks.Variants." + type)).FirstOrDefault(one => one != null);
        if (kind == null) return new KeyValuePair<string, int>[0];
        object look = key == null ? AccessTools.Field(kind, "look").GetValue(null) : ((System.Collections.IDictionary)AccessTools.Field(kind, "all").GetValue(null))[key];
        object hull = look == null ? null : AccessTools.Field(kind, key == null ? "hull" : "reshaped").GetValue(look);
        return hull == null ? new KeyValuePair<string, int>[0] : ((System.Collections.IDictionary)AccessTools.Field(hull.GetType(), "meshes").GetValue(hull)).Keys.Cast<ValueTuple<string, int>>().Select(one => new KeyValuePair<string, int>(one.Item1, one.Item2)).ToArray();
    }

    /// <summary>The Su-57M and the B-1R: the mod's pieces that ours replace are out of sight, and our joints turn as the mod's do.</summary>
    private static void Renewed(string key, Aircraft plane, bool ours)
    {
        Renderer[] all = plane.GetComponentsInChildren<Renderer>(true);
        Action<bool, string> must = (right, what) => { if (!right) Console.WriteLine("THROWN " + key + ": " + what); };
        if (AppDomain.CurrentDomain.GetAssemblies().All(one => one.GetName().Name != "Looks")) return;
        bool lancer = key.Contains("B1");
        must(all.Count(one => one.forceRenderingOff) == (!ours ? 0 : lancer ? 13 : 2), all.Count(one => one.forceRenderingOff) + " pieces are hidden");
        if (!ours) return;
        must(all.Any(one => one.sharedMaterial != null && one.sharedMaterial.name.EndsWith(" sheet")), "nothing wears its picture");
        Node his = Engine.Of(all.Single(one => one.name == (lancer ? "rudder_R" : "nozzle_L")).transform.parent);
        Node[] joints = Engine.Below(Engine.Of(plane)).Where(node => node.Name.StartsWith(lancer ? "Rudder " : "Nozzle flap L")).ToArray();
        must(joints.Length == 2 && joints.All(joint => joint.Children.Count > 0), "its moving pieces");
        Quaternion[] before = joints.Select(joint => joint.Turn).ToArray();
        his.Transform.localRotation = lancer ? Quaternion.AngleAxis(10f, new Vector3(0f, .848f, -.53f)) : Quaternion.AngleAxis(10f, Vector3.right);
        foreach (Node joint in joints)
        {
            Component turns = joint.Components.Single(one => one.GetType().Name == "TurnsLike");
            Stage.Call(turns, turns.GetType(), "LateUpdate");
        }
        must(joints.Zip(before, (joint, old) => Quaternion.Angle(joint.Turn, old)).All(angle => Math.Abs(angle - 10f) < .1f), "its moving pieces don't turn: " + string.Join(" ", joints.Zip(before, (joint, old) => Quaternion.Angle(joint.Turn, old))));
        if (!lancer) return;
        Node tail = Engine.Below(Engine.Of(plane)).Single(node => node.Name == "ElevatorPivot_R");
        must(Math.Abs(tail.Position.x - 1.25f) < .01f, "half of its tailplane is at " + tail.Position.x);
    }

    /// <summary>The J-20A's pieces by the names and numbers of points that our file has. One of them is missing at first.</summary>
    private static void Seats()
    {
        var names = new List<KeyValuePair<string, int>>();
        foreach (string key in new[] { "MY_J20S", "MY_J20S without a piece", "MY_J20S", "J20_NativeMinimum" })
        {
            Node root = Stage.Node(key + "(Clone)");
            Aircraft plane = Stage.Plane(root, key.Split(' ')[0]);
            List<Node> pieces = names.Skip(key.Contains(" ") ? 1 : 0).Select(one => Stage.Show(Stage.Node(one.Key, root), Stage.Shape(one.Key, one.Value), Stage.Paint("their paint", "_Livery"))).ToList();
            Mesh[] before = pieces.Select(one => one.Transform.GetComponent<MeshFilter>().sharedMesh).ToArray(), after = null;
            Stage.Wake(plane);
            after = pieces.Select(one => one.Transform.GetComponent<MeshFilter>().sharedMesh).ToArray();
            bool whole = key == "MY_J20S";
            if (names.Count > 0 && (whole != before.Zip(after, (a, b) => !ReferenceEquals(a, b)).All(one => one) || (!whole && !before.SequenceEqual(after)))) Console.WriteLine("THROWN " + key + ": its pieces");
            if (before.Zip(after, (a, b) => a.name == b.name && a.vertexCount == b.vertexCount).Any(same => !same)) Console.WriteLine("THROWN the J-20A's mod would miss a piece");
            if (names.Count > 0 && whole) Console.WriteLine("J-20S: " + after.Length + " pieces, " + pieces.Sum(one => one.Children.Count) + " arches, readable " + string.Join(" ", after.Where(one => one.isReadable).Select(one => one.name)));
            if (AppDomain.CurrentDomain.GetAssemblies().All(one => one.GetName().Name != "Looks")) return;
            if (names.Count == 0) names.AddRange(Pieces("TwinSeatLook", null));
            if (names.Count == 0) { if (!Stage.Damaged) Console.WriteLine("THROWN no pieces in the J-20S's file"); return; }
        }
    }

    /// <summary>The F-35A's mod makes its model anew for every aircraft. Here it is a shape on the back and one around the nozzle.</summary>
    private static void Hovering()
    {
        const string File = "F35A.Vector";
        Type mod = Stage.Mod(File, "Vector2080.Plugin"), levels = Stage.Mod(File, "Vector2080.Lod");
        Material his = Stage.Paint("their paint", "_BaseMap");
        AccessTools.Field(Stage.Mod(File, "Vector2080.AggressorLivery"), "Originals").SetValue(null, new[] { his, his, his });
        MethodInfo visual = AccessTools.Method(mod, "Visual");
        Stage.Give<GameObject>(visual);
        Mesh back = Stage.Shape("back", 9), tail = Stage.Shape("tail", 9);
        Engine.Data(back).Vertices[0] = new Vector3(0f, 1f, 3f);
        for (int i = 0; i < 3; i++) Engine.Data(tail).Vertices[i] = new Vector3(i * .1f, 0f, -4.5f);
        string[] joints = { "Lift nozzle 1", "Lift nozzle 2", "Lift nozzle 3", "Lift fan", "Lift frame", "Lift vanes", "Lift fan door", "Lift intake door L", "Lift intake door R" };
        foreach (string key in new[] { "MY_F35B", "F35A_Vector2080", "MY_F35B without joints" })
        {
            Node root = Stage.Node(key + "(Clone)"), model = Stage.Node("model", root);
            Aircraft plane = Stage.Plane(root, key.Split(' ')[0]);
            bool ours = key.StartsWith("MY_"), whole = !key.Contains(" ");
            if (ours && whole) foreach (string joint in joints) Stage.Node(joint, root);
            Node upper = Stage.Show(Stage.Node("back", model), back, his), rear = Stage.Show(Stage.Node("tail", model), tail, his);
            object level = Engine.Add(upper, levels);
            foreach (string field in new[] { "full", "mid", "far" }) AccessTools.Field(levels, field).SetValue(level, back);
            Stage.Answer = model.Object;
            visual.Invoke(null, new object[] { root.Transform });
            Stage.Wait();
            Stage.Tree(key, root);
            Mesh now = upper.Transform.GetComponent<MeshFilter>().sharedMesh;
            Renderer round = rear.Transform.GetComponent<Renderer>();
            Action<bool, string> must = (right, what) => { if (!right && !Stage.Damaged) Console.WriteLine("THROWN " + key + ": " + what); };
            must(Math.Abs(Engine.Data(now).Vertices[0].y - (ours ? 1.15f : 1f)) < .001f && Engine.Data(back).Vertices[0].y == 1f, "the back's height");
            must(ReferenceEquals(AccessTools.Field(levels, "far").GetValue(level), now), "its shape from far away");
            must((round.sharedMaterial.name == "Looks F-35B skin") == ours, "its paint");
            must(round.sharedMaterials.Length == (ours && whole ? 2 : 1), "the round nozzle");
            if (!ours || !whole || Stage.Damaged) continue;

            Component show = root.Components.Last();
            Node door = root.Children.Single(node => node.Name == "Lift fan door"), bend = root.Children.Single(node => node.Name == "Lift nozzle 1");
            Action<float, float> turn = (opened, turned) => { door.Transform.localEulerAngles = new Vector3(opened, 0f, 0f); bend.Transform.localEulerAngles = new Vector3(turned, 0f, 0f); Stage.Call(show, show.GetType(), "LateUpdate"); };
            Node fan = root.Children.Single(node => node.Name == "Lift fan"), frame = root.Children.Single(node => node.Name == "Lift frame");
            Func<Node, bool> seen = node => node.Children.Count > 0 && node.Children.All(shape => shape.Active);
            Func<bool> skin = () => seen(door) && seen(root.Children.Single(node => node.Name == "Lift vanes")) && seen(root.Children.Single(node => node.Name == "Lift intake door L"));
            must(skin() && !seen(fan) && !seen(frame) && !seen(bend), "its fan shows while it is shut");
            turn(-62f, 0f);
            must(skin() && seen(fan) && seen(frame) && !seen(bend) && round.sharedMaterials.Length == 2, "the fan alone");
            turn(-62f, -30f);
            must(seen(bend) && round.sharedMaterials.Length == 1, "the turned nozzle in place of the round one");
            turn(0f, 0f);
            must(skin() && !seen(fan) && !seen(frame) && !seen(bend) && round.sharedMaterials.Length == 2, "shut again");
        }
    }

    private static Aircraft Variant(string key, string paint, string parts)
    {
        Node root = Stage.Node(key + "(Clone)");
        Aircraft plane = Stage.Plane(root, key);
        var all = new List<Renderer>();
        var pieces = new List<UnitPart>();
        foreach (string name in parts.Split(' '))
        {
            int joint = name.IndexOf('/');
            Node part = Stage.Show(joint < 0 ? Stage.Node(name, root, new Vector3(0f, .1f, name.Length)) : Stage.Node(name.Substring(joint + 1), Stage.Node(name.Substring(0, joint), root, new Vector3(0f, .1f, name.Length))), Stage.Shape(name.Substring(joint + 1), 9), Stage.Paint(paint, Skin, "_Livery", "_Normal", "_Metallic"));
            all.Add(part.Transform.GetComponent<Renderer>());
            // The P-220's parts list their own surface only when they wake up, after the aircraft.
            pieces.Add(key.StartsWith("P220") ? Stage.Part(part) : Stage.Part(part, all.Last()));
        }
        AccessTools.Field(typeof(Aircraft), "exteriorRenderers").SetValue(plane, all.ToArray());
        AccessTools.Field(typeof(Unit), "partLookup").SetValue(plane, pieces);
        return plane;
    }

    /// <summary>What the game would put on.</summary>
    private static void Arrives(Aircraft ___aircraft, LiveryData livery) { Stage.Say(___aircraft.name + " gets " + livery.name + ": " + Stage.Of(livery.Texture)); }

    private static void Coat(Aircraft plane, string name)
    {
        LiveryData shared = Stage.Livery(name);
        Texture theirs = shared.Texture;
        Stage.Put(Stage.Wearer(plane), shared);
        Stage.Wait();
        Stage.Tree(plane.name + " in " + name, Engine.Of(plane));
        if (shared.Texture != theirs && plane.name.StartsWith("MY_")) Console.WriteLine("THROWN the original's livery has the variant's picture");
    }

    private static void Navy()
    {
        Type node = Stage.Mod("F4PhantomMod", "F4PhantomMod.F4DamageNode"), set = Stage.Mod("F4PhantomMod", "F4PhantomMod.ZoneBreachVariantSet"), loader = Stage.Mod("F4PhantomMod", "F4PhantomMod.F4Loader");
        var stages = new[] { "IntactMesh", "Stage2Mesh", "Stage2EdgeMesh", "Stage3Mesh", "Stage3EdgeMesh" };
        object broken = FormatterServices.GetUninitializedObject(set);
        foreach (string stage in stages) AccessTools.Field(set, stage).SetValue(broken, Ring("their " + stage));
        Stage.Answer = broken;
        typeof(Stage).GetMethod("Give", Any).MakeGenericMethod(set).Invoke(null, new object[] { AccessTools.Method(Stage.Mod("F4PhantomMod", "F4PhantomMod.F4AirframeBreachCache"), "GetVariants") });
        Stage.Skip(AccessTools.Method(loader, "GetOrCreateBulkheadMaterial"));
        foreach (string key in new[] { "MY_F4J", "F4E_Phantom" })
        {
            Node root = Stage.Node(key + "(Clone)"), shown = Stage.Node("F4E_Phantom_VisualRoot", root);
            Stage.Plane(root, key);
            foreach (string zone in new[] { "F4E_Zone_NoseRadome", "F4E_Zone_VulcanChinPod", "F4E_Zone_CockpitFwd", "F4E_Zone_Tail" })
            {
                Node piece = Stage.Show(Stage.Node(zone, shown), Ring("their " + zone), Stage.Paint("f4e_paint", Lit, "_BaseMap"));
                if (zone == "F4E_Zone_NoseRadome") Stage.Show(Stage.Node("dish", Stage.Node("F4E_APQ120_Dish_Gimbal", piece, new Vector3(0f, 0f, 8f))), Ring("their dish"), Stage.Paint("dish", Lit));
                Engine.Add(piece, node);
            }
            foreach (Node piece in shown.Children.ToArray())
            {
                object part = piece.Components.Single(c => c.GetType() == node);
                Stage.Call(part, node, "BindBreachVisualReferences");
                object got = AccessTools.Field(node, "zoneVariants").GetValue(part);
                Stage.Say(key + " " + piece.Name + " broken: " + string.Join(" ", stages.Select(stage => Stage.Of((Mesh)AccessTools.Field(set, stage).GetValue(got)))));
            }
            Stage.Tree(key, root);
        }
        foreach (string stage in stages)
            if (!((Mesh)AccessTools.Field(set, stage).GetValue(broken)).name.StartsWith("their")) Console.WriteLine("THROWN the F-4E got the F-4J's broken nose");
        for (float z = 5f; z < 10f; z += .05f)
        {
            Vector3 before = Looks.F4j.Nose.Bend(new Vector3(.5f, .1f, z)), after = Looks.F4j.Nose.Bend(new Vector3(.5f, .1f, z + .01f));
            if ((after - before).magnitude > .1f || after.z > 8.63f) Console.WriteLine("THROWN the nose has a step at " + z);
        }
    }

    /// <summary>A tube around the F-4E's nose.</summary>
    private static Mesh Ring(string name)
    {
        Mesh mesh = Stage.Shape(name, 60);
        Engine.Data(mesh).Vertices = Enumerable.Range(0, 60).Select(i => new Vector3(.5f * Mathf.Cos(i), .1f + .5f * Mathf.Sin(i), 5f + i * .07f)).ToArray();
        return mesh;
    }

    private static void Whole(string title, Aircraft aircraft)
    {
        Stage.Tree(title, Engine.Of(aircraft));
        Stage.Say("seen from outside: " + string.Join(" ", ((Renderer[])AccessTools.Field(typeof(Aircraft), "exteriorRenderers").GetValue(aircraft)).Select(r => ReferenceEquals(r, null) ? "nothing" : r.name)));
        foreach (UnitPart part in aircraft.GetComponentsInChildren<UnitPart>(true))
            Stage.Say(part.name + " paints " + string.Join(" ", ((DamageMaterial)AccessTools.Field(typeof(UnitPart), "damageMaterial").GetValue(part)).renderers.Select(r => r.name)));
    }

    private static string Places(Aircraft aircraft)
    {
        Node[] all = Engine.Below(Engine.Of(aircraft)).ToArray();
        return Stage.Sum(all.Select(n => n.Position).ToArray()) + " " + Stage.Sum(all.Select(n => n.Scale).ToArray()) + " " + Stage.Sum(all.Select(n => new Vector4(n.Turn.x, n.Turn.y, n.Turn.z, n.Turn.w)).ToArray());
    }

    private static void Raise(Type type, object on, string happened, object with)
    {
        var listeners = (Delegate)AccessTools.Field(type, happened).GetValue(on);
        if (listeners != null) listeners.DynamicInvoke(with);
    }

    private static void lancer()
    {
        Jet("B1B.Lancer", "B1B.B1BModel", "B1B.B1BLiveries", "b1b", "B1B Airframe 00", "B1B Airframe 01 (x)", "B1B Airframe 02 (x)", "B1B Airframe 03 (x)");
        // The mod builds its cockpit and gives back the pivots. The second one lacks a stick.
        MethodInfo bind = AccessTools.DeclaredMethod(Stage.Mod("B1B.Lancer", "B1B.B1BCockpit"), "Bind");
        Stage.Give<Transform[]>(bind);
        foreach (int count in new[] { 3, 2, 0 })
        {
            Node root = Stage.Node("lancer " + count), deck = Stage.Node("B1B_Cockpit", root);
            Aircraft plane = Stage.Plane(root, "lancer");
            Node[] pivots = new[] { "B1B_Cockpit_Root", "Stick_L_1P", "Stick_R_1P" }.Take(count).Select((name, i) => Stage.Node(name, deck, new Vector3(i * .5f, 0f, 0f))).ToArray();
            Renderer tub = count == 0 ? null : Stage.Show(Stage.Node("Cockpit_1P_Tub", pivots[0]), Stage.Shape("tub", 9), Stage.Paint("B1B_Cockpit_C1", Lit, "_BaseMap")).Transform.GetComponent<Renderer>();
            if (tub != null) tub.enabled = false;
            AccessTools.Field(typeof(Aircraft), "cockpitRenderers").SetValue(plane, new[] { tub });
            Stage.Answer = pivots.Select(pivot => pivot.Transform).ToArray();
            bind.Invoke(null, new object[] { plane, null, null, null, null, null });
            Stage.Tree("cockpit at once " + count, root);
            Stage.Wait();
            Stage.Tree("cockpit " + count, root);
            Stage.Say("seen from inside: " + ((Renderer[])AccessTools.Field(typeof(Aircraft), "cockpitRenderers").GetValue(plane)).Length);
        }
    }

    private static void adler() { Jet("ADA01B.Adler", "ADA01B.ADA01BModel", "ADA01B.ADA01BLiveries", "adler", "ADA01B Airframe", "ADA01B ACI Livery Arctic_Splinter (x)", "ADA01B ACI Livery Woodland_Desert (x)", "ADA01B ACI Livery Vanquish_ZOE (x)"); }

    private static void scarface() { Jet("XFA27.Scarface", null, "XFA27.XFA27Liveries", "scarface", new[] { "XFA27 Airframe" }.Concat(Enumerable.Range(1, 9).Select(i => "XFA27 Livery 0" + i + " (x)")).ToArray()); }

    private static void Jet(string mod, string model, string paintShop, string folder, params string[] liveries)
    {
        Stage.ModsAreIn();
        Stage.Mission();
        MethodInfo palette = AccessTools.DeclaredMethod(Stage.Mod(mod, paintShop), "CreatePalette");
        Stage.Give<Material>(palette);
        for (int i = 0; i < liveries.Length; i++)
        {
            Material skin = Stage.Paint(liveries[i], Skin, "_Basecolor", "_Livery", "_Normal", "_Metallic"), plain = Stage.Paint(liveries[i], "Standard", "_BaseMap", "_BumpMap", "_MetallicGlossMap");
            foreach (Material one in new[] { skin, plain })
            {
                Stage.Answer = one;
                palette.Invoke(null, new object[] { i });
                Stage.Say("livery " + i + " at once: " + Stage.Of(one));
                Stage.Wait();
                Stage.Say("livery " + i + ": " + Stage.Of(one));
            }
        }
        // Without its own pictures the mod hands out the first livery's material for the others.
        Material fallback = Stage.Paint(liveries[0], Skin, "_Basecolor", "_Livery");
        Stage.Answer = fallback;
        palette.Invoke(null, new object[] { 2 });
        Stage.Wait();
        Stage.Say("fallback: " + Stage.Of(fallback));
        if (model == null) return;

        // The mod reads its own model, from inside its DLL.
        Type type = Stage.Mod(mod, model);
        MethodInfo load = AccessTools.DeclaredMethod(type, "Load");
        string nowhere = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "nowhere");
        object read = load.Invoke(null, load.GetParameters().Select(p => p.ParameterType == typeof(string) ? (object)nowhere : null).ToArray());
        Node root = Stage.Node("jet");
        Aircraft plane = Stage.Plane(root, "jet");
        foreach (DictionaryEntry group in (IDictionary)Get(read, "Actors"))
        {
            Node below = Stage.Node((string)group.Key, root);
            foreach (KeyValuePair<string, Mesh> part in (Dictionary<string, Mesh>)AccessTools.Method(group.Value.GetType(), "MeshesByName").Invoke(group.Value, null))
            {
                Stage.Say("== " + group.Key + "/" + part.Key + " " + Stage.Of(part.Value));
                Stage.Show(Stage.Node(part.Key, below, new Vector3(.5f, 0f, 1f)), part.Value);
            }
        }
        // The faces that close a break: which points the mod's list gets for each part.
        Type seams = Stage.Mod(mod, "FleetBalance.FleetSeams"), builder = Stage.Mod(mod, "FleetBalance.FleetSeams+Builder");
        foreach (Node group in root.Children)
            Engine.Add<AeroPart>(group);
        notes = new List<object[]>();
        MethodInfo skinning = AccessTools.DeclaredMethod(builder, "Skin"), panel = AccessTools.DeclaredMethod(builder, "Panel");
        var harmony = new Harmony("notes");
        harmony.Patch(skinning, new HarmonyMethod(AccessTools.Method(typeof(Acts), "Note")) { priority = Priority.First + 1 });
        Stage.Skip(panel);
        Stage.Skip(skinning);
        MethodInfo[] lists = seams.GetMethods(Any).Where(m => m.ReturnType == typeof(void) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == builder).ToArray();
        object blank = FormatterServices.GetUninitializedObject(builder);
        foreach (string field in new[] { "parts", "positions", "surfaces" }) AccessTools.Field(builder, field).SetValue(blank, Activator.CreateInstance(AccessTools.Field(builder, field).FieldType));
        AccessTools.Field(builder, "meshes").SetValue(blank, new Renderer[0]);
        foreach (MethodInfo list in lists) list.Invoke(null, new[] { blank });
        harmony.UnpatchSelf();
        Stage.Say("== breaks: " + notes.Count);
        Renderer[] all = plane.GetComponentsInChildren<Renderer>(true);
        foreach (object[] note in notes.ToArray())
        {
            Renderer[] shown = all.Where(r => r.name == (string)note[2]).ToArray();
            if (shown.Length == 0) continue;
            var parts = new Dictionary<string, AeroPart> { { (string)note[1], shown[0].GetComponentInParent<AeroPart>(true) } };
            var places = new Dictionary<int, Vector3[]>();
            AccessTools.Field(builder, "meshes").SetValue(blank, all);
            AccessTools.Field(builder, "parts").SetValue(blank, parts);
            AccessTools.Field(builder, "positions").SetValue(blank, places);
            skinning.Invoke(blank, new[] { note[0], note[1], note[2], note[3] });
            Stage.Say(string.Join(" ", note) + ": " + string.Join(" ", places.Select(p => p.Key + " " + p.Value.Length + " " + Stage.Sum(p.Value))));
        }
    }

    private static List<object[]> notes;
    private static void Note(int id, string key, string name, int expected) { if (notes != null) notes.Add(new object[] { id, key, name, expected }); }

    private static void revenant()
    {
        Type type = Stage.Mod("Phantasm.KR44", "Pala144.Model"), shop = Stage.Mod("Phantasm.KR44", "Pala144.Paint");
        Stage.ModsAreIn();
        object model = Activator.CreateInstance(type, true);
        var prototype = (GameObject)Get(model, "Prototype");
        Stage.Tree("KR-44", Engine.Of(prototype));
        Stage.Mission();
        object paint = FormatterServices.GetUninitializedObject(shop);
        AccessTools.Field(shop, "cache").SetValue(paint, Get(model, "paintCache"));
        MethodInfo resolve = AccessTools.Method(shop, "Resolve");
        var materials = ((Dictionary<string, Material>)Get(model, "materials")).Values.Where(m => m != null).Distinct().OrderBy(m => m.name, StringComparer.Ordinal).ToArray();
        foreach (int index in new[] { 1, 2 })
            foreach (Material one in materials)
            {
                Material worn;
                try { worn = (Material)resolve.Invoke(paint, new object[] { one, index }); }
                catch (TargetInvocationException e) { Stage.Say("livery " + index + " of " + one.name + " " + e.InnerException.GetType().Name); continue; }
                Stage.Say("livery " + index + " at once: " + Stage.Of(worn));
                Stage.Wait();
                Stage.Say("livery " + index + ": " + Stage.Of(worn));
            }
        // The gun's muzzle. The mod's method needs a whole aircraft, and it is what comes after it that counts.
        MethodInfo install = AccessTools.Method(Stage.Mod("Phantasm.KR44", "Pala144.Stations"), "Install");
        Stage.Skip(install);
        Node root = Stage.Node("aircraft", null, new Vector3(5f, 6f, 7f));
        Aircraft plane = Stage.Plane(root, "kr44");
        Vector3 right = new Vector3(0f, 1.097f, 6.298f) + 0.884f * new Vector3(0.9375f, 3.254f - 3.728f, 6.62f - 5.765f);
        Node muzzle = Stage.Node("muzzle", root, right), elsewhere = Stage.Node("elsewhere", root, right + Vector3.up);
        AccessTools.Field(typeof(Gun), "muzzles").SetValue(Engine.Add<Gun>(root), new[] { muzzle.Transform, null, elsewhere.Transform });
        install.Invoke(null, new object[] { plane, null, null, null });
        Stage.Tree("muzzles", root);
    }

    private static void poeing()
    {
        Type model = Stage.Mod("PoeingPack", "PoeingPack.Model"), damage = Stage.Mod("PoeingPack", "PoeingPack.DamageSkin"), badges = Stage.Mod("PoeingPack", "PoeingPack.BdfInsignia");
        AccessTools.Field(Stage.Mod("PoeingPack", "PoeingPack.Plugin"), "Log").SetValue(null, new ManualLogSource("poeing"));
        ConstructorInfo make = AccessTools.DeclaredConstructor(model, new[] { typeof(string), typeof(string), typeof(Texture2D) });
        MethodInfo show = AccessTools.DeclaredMethod(model, "Show"), state = AccessTools.DeclaredMethod(damage, "State"), picture = AccessTools.DeclaredMethod(model, "Texture");
        foreach (string file in new[] { "eagle.jpg", "neptune.jpg", "neptune-naval.jpg", "paint.png", "cabin.png" }) Stage.Say(file + ": " + Stage.Of((Texture2D)picture.Invoke(null, new object[] { file })));
        var paints = new List<Material>();
        foreach (string[] files in new[] { new[] { "eagle.bin", "eagle.jpg" }, new[] { "neptune.bin", "neptune.jpg" }, new[] { "neptune-gear.bin", "neptune.jpg" }, new[] { "neptune-fittings.bin", "neptune-fittings.png" }, new[] { "shape.bin", "paint.png" } })
        {
            object read = make.Invoke(new object[] { files[0], files[1], null });
            var paint = (Material)Get(read, "paint");
            paints.Add(paint);
            Stage.Say("== " + files[0] + " " + Stage.Of(paint));
            Node root = Stage.Node(files[0]);
            foreach (DictionaryEntry section in (IDictionary)Get(read, "sections"))
            {
                Stage.Say(section.Key + " hull " + Stage.Sum((Vector3[])Get(section.Value, "hull")) + " " + Stage.Sum((int[])Get(section.Value, "hullIndices")));
                show.Invoke(read, new object[] { section.Value, root.Transform, root.Transform, section.Key });
            }
            Stage.Tree(files[0], root);
        }
        Stage.ModsAreIn();
        Stage.Mission();
        // A part gets worse, step by step.
        foreach (Material paint in paints)
        {
            Node root = Stage.Node("damaged");
            object skin = Engine.Add(root, damage);
            Stage.Show(root, Stage.Shape("whole", 9), paint);
            AccessTools.Field(damage, "filters").SetValue(skin, new[] { root.Transform.GetComponent<MeshFilter>(), null });
            Mesh[] variants = Enumerable.Range(0, 14).Select(i => Stage.Shape("variant " + i, 9)).ToArray();
            foreach (Mesh variant in variants) Engine.Data(variant).Tangents = new Vector4[0];
            AccessTools.Field(damage, "variants").SetValue(skin, variants);
            foreach (int stage in new[] { 1, 3 })
            {
                state.Invoke(skin, new object[] { stage });
                Stage.Say("stage " + stage + " " + Stage.Of(root.Transform.GetComponent<MeshFilter>().sharedMesh));
            }
        }
        var worn = (Dictionary<string, Texture2D>)AccessTools.Field(damage, "damagedPaint").GetValue(null);
        foreach (string name in worn.Keys.OrderBy(k => k, StringComparer.Ordinal)) Stage.Say("damaged " + name + ": " + Stage.Of(worn[name]));

        ConstructorInfo badge = AccessTools.GetDeclaredConstructors(badges).Single(c => !c.IsStatic);
        var sign = Engine.New<Sprite>();
        foreach (Material paint in paints)
        {
            Stage.Skip(AccessTools.PropertyGetter(typeof(Sprite), "vertices"), "NoPlaces");
            Stage.Skip(AccessTools.PropertyGetter(typeof(Sprite), "uv"), "NoPlaces");
            Stage.Skip(AccessTools.PropertyGetter(typeof(Sprite), "triangles"), "NoCorners");
            object made = badge.Invoke(new object[] { paint, sign, Enum.ToObject(badges.GetNestedType("Layout", Any), 0), "plane" });
            Stage.Say("badge " + Stage.Of((Material)Get(made, "Paint")));
        }
        MethodInfo project = AccessTools.DeclaredMethod(badges, "YalProjection");
        foreach (object area in Enum.GetValues(badges.GetNestedType("YalArea", Any)))
            if (area.ToString() != "None")
                Stage.Say(area + " " + Stage.Sum(Enumerable.Range(0, 100).Select(i => (Vector2)project.Invoke(null, new[] { area, new Vector2(i / 100f, i * 37 % 100 / 100f) })).ToArray()));
        Loadouts();
    }

    private static void Loadouts()
    {
        Type eagle = Stage.Mod("PoeingPack", "PoeingPack.Eagle");
        MethodInfo fit = AccessTools.Method(eagle, "FitStandardRadar");
        Func<Loadout.Mount[], Loadout> load = mounts => { var l = new Loadout(); l.mounts.AddRange(mounts); return l; };
        Loadout.Mount[] standard = { new Loadout.Mount(Engine.New<WeaponMount>()), new Loadout.Mount(Engine.New<WeaponMount>()) };
        var definition = Engine.New<AircraftDefinition>();
        definition.aircraftParameters = Engine.New<AircraftParameters>();
        var ready = (StandardLoadout)FormatterServices.GetUninitializedObject(typeof(StandardLoadout));
        ready.loadout = load(standard);
        AccessTools.Field(typeof(AircraftParameters), "StandardLoadouts").SetValue(definition.aircraftParameters, new[] { ready });
        AccessTools.Field(eagle, "Plane").SetValue(null, definition);
        foreach (Loadout chosen in new[] { load(new[] { Loadout.Mount.Empty, standard[1] }), load(standard), new Loadout(), null })
        {
            var aircraft = Engine.New<Aircraft>();
            ((Unit)aircraft).definition = definition;
            aircraft.weaponManager = Engine.New<WeaponManager>();
            aircraft.weaponManager.hardpointSets = new HardpointSet[2];
            aircraft.loadout = chosen;
            fit.Invoke(null, new object[] { aircraft });
            Stage.Say("loadout: " + string.Join(" ", aircraft.loadout.mounts.Select(m => m.Equals(standard[0]) ? "first" : m.Equals(standard[1]) ? "second" : "empty")));
        }
    }

    private static void eroge()
    {
        // The bundle as the files expect it: some meshes can be written to, others are on the graphics card only.
        int n = 0;
        foreach (string file in Directory.GetFiles(Data("eroge-weapons"), "*.bin").OrderBy(f => f, StringComparer.Ordinal))
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(file);
            Looks.ErogeWeapons.WeaponFile weapon = Looks.ErogeWeapons.WeaponFile.Read(Read("eroge-weapons/" + name + ".bin"));
            Material paint = Stage.Paint(name + " paint", Lit, "_BaseMap", "_MetallicGlossMap", "_OcclusionMap");
            Node root = Stage.Node(name), rack = Stage.Node(name + " rack");
            foreach (var part in weapon.Shapes)
            {
                Mesh mesh = Stage.Shape(name + " mesh " + part.Path, 12, n % 3 == 1 ? 2 : 1);
                Engine.Data(mesh).Readable = n % 2 == 0;
                Stage.Show(Stage.Path(root, part.Path), mesh, n % 3 == 1 ? new[] { paint, paint } : new[] { paint });
                Stage.Show(Stage.Node("copy", rack), mesh, paint);
                Stage.Show(Stage.Node("copy in other paint", rack), mesh, Stage.Paint("other", Lit, "_BaseMap"));
                n++;
            }
            Engine.Bundle["assets/x/" + name + ".prefab"] = root.Object;
            Engine.Bundle["assets/x/" + name + " rack.prefab"] = rack.Object;
        }
        MethodInfo repair = AccessTools.Method(Stage.Mod("ErogeWeaponPack0.3.14", "ErogeWeaponPack.PackShaderFix"), "FixBundleMaterials", new[] { typeof(AssetBundle) });
        Stage.Skip(repair);
        foreach (string name in new[] { "another_bundle", "eroge_weapon_pack", "eroge_weapon_pack" })
        {
            var bundle = Engine.New<AssetBundle>();
            bundle.name = name;
            repair.Invoke(null, new object[] { bundle });
            foreach (GameObject one in Engine.Bundle.Values) Stage.Tree(name, Engine.Of(one));
        }
        // The pack's own new CM-401 may not go over ours. Left alone, this fails on the missing bundle.
        bool kept = true;
        try { AccessTools.Method(Stage.Mod("ErogeWeaponPack0.3.14", "ErogeWeaponPack.Wt42.WtCatalog"), "ReplaceCm401").Invoke(null, new object[] { null, null, null }); }
        catch (TargetInvocationException) { kept = false; }
        Stage.Say("CM-401: " + (kept ? "ours stays" : "the pack's new one"));
    }

    /// <summary>A weapon in many pieces, which one new model takes in: the others have to disappear with it.</summary>
    private static Node Together(string file, Looks.Models.LooksFile looks)
    {
        Node weapon = Stage.Node(file + " in one");
        foreach (var model in looks.Models)
        {
            Node piece = Stage.Node(model.Hidden ? "piece" : "main", weapon);
            Stage.Show(piece, Stage.Shape(model.Name, model.OldPoints, 1, new Bounds(Vector3.zero, model.OldSize)), new[] { Stage.Paint("paint", Lit, "_BaseMap") });
            Engine.Everything.Add(piece.Transform.GetComponent<MeshFilter>());
        }
        return weapon;
    }

    private static void models()
    {
        var all = new List<Node>();
        foreach (string file in new[] { "gunmageddon", "sl300", "mig29", "mig29smt", "b52j", "ships1509", "aryx", "ibis", "varun/shapes", "multimissile", "naval", "macmillan" })
        {
            Looks.Models.LooksFile looks = Looks.Models.LooksFile.Read(Read((file.Contains("/") ? "" : "models/") + file + ".looks"));
            int n = 0;
            if (looks.Models.Any(m => m.Hidden)) all.Add(Together(file, looks));
            foreach (var model in looks.Models)
                foreach (string kind in new[] { "ship", "aircraft", "attachment", "plain", "grey", "unpainted", "no shader", "other size" })
                {
                    // Every model in every kind of paint would be a lot.
                    if (kind == "attachment" && file != "ibis") continue;     // only guns and racks wear that paint
                    if (kind != "plain" && kind != "attachment" && n++ % 5 != 0) continue;
                    Material paint = kind == "ship" ? Stage.Paint("ship paint", "ShipHull", "_BaseColorDamage", "_BaseColor", "_Normal", "_MetallicRoughness", "_PaintMask")
                        : kind == "aircraft" ? Stage.Paint("aircraft paint", Skin, "_Basecolor", "_Livery", "_Normal", "_Metallic")
                        : kind == "attachment" ? Stage.Paint("gun paint", "Shader Graphs/ColorableAttachment", "_BaseColor", "_Paint", "_Normal", "_Metallic", "_AO") : kind == "no shader" ? Stage.Paint("lost paint", "Hidden/InternalErrorShader") : Stage.Paint("paint", Lit, "_BaseMap");
                    if (kind == "grey") { paint.SetTexture("_BaseMap", null); paint.SetColor("_BaseColor", new Color(.5f, .5f, .5f)); }
                    Node node = Stage.Node(file + " " + kind);
                    Mesh mesh = Stage.Shape(model.Name, model.OldPoints, 1, new Bounds(Vector3.zero, kind == "other size" ? model.OldSize * 1.2f : model.OldSize));
                    Stage.Show(node, mesh, kind == "unpainted" ? new Material[0] : kind == "ship" ? new[] { Stage.Paint("glass", Lit, "_BaseMap"), paint } : new[] { paint });
                    Engine.Everything.Add(node.Transform.GetComponent<MeshFilter>());
                    all.Add(node);
                }
        }
        Stage.ModsAreIn();
        Stage.Mission();
        foreach (Node node in all) Stage.Tree("model", node);
    }

    private static void undertow()
    {
        AccessTools.Property(Stage.Mod("Undertow.Core", "Undertow.UndertowPlugin"), "Log")?.SetValue(null, new ManualLogSource("undertow"));
        Stage.ModsAreIn();
        // Weapons: the mod's own reading, shaping and painting.
        Type builder = Stage.Mod("Undertow.Core", "Undertow.Content.StrategicRuntimeMeshBuilder");
        Func<string, object[], object> build = (name, with) => Stage.Call(null, builder, name, with);
        foreach (string id in (string[])AccessTools.Field(builder, "Ids").GetValue(null))
        {
            var json = (string)build("ReadText", new object[] { "Undertow.StoreMesh." + id + ".json" });
            for (int level = 0; level < 2; level++)
                foreach (object part in (IEnumerable)build("ReadParts", new object[] { json, level })) Stage.Say(id + " " + level + " " + Stage.Of((Mesh)build("MakeMesh", new[] { "mesh", part })));
            Stage.Say(id + " " + Stage.Of((Material)build("MakeMaterial", new object[] { id, null })));
        }
        Type chute = Stage.Mod("Undertow.Core", "Undertow.Content.TorpedoParachute");
        Stage.Call(null, chute, "EnsureShared");
        foreach (string field in new[] { "canopyMesh", "linesMesh" }) Stage.Say(field + " " + Stage.Of((Mesh)AccessTools.Field(chute, field).GetValue(null)));
        Stage.Say("chute " + Stage.Of((Material)AccessTools.Field(chute, "material").GetValue(null)));
        MethodInfo body = AccessTools.DeclaredMethod(Stage.Mod("Undertow.Core", "Undertow.Content.SonobuoyVisual"), "MakeBody");
        Stage.Skip(body);
        foreach (bool preview in new[] { false, true })
        {
            Node parent = Stage.Node("parent"), buoy = Stage.Node("buoy", parent);
            foreach (string part in new[] { "Canister", "SuspensionCable", "Transducer", "Collar", "Cap", "Aerial", "Lamp" }) Stage.Show(Stage.Node(part, buoy, Vector3.up), Stage.Shape("tube", 6), Stage.Paint("hull", Lit));
            if (!preview) foreach (string part in new[] { "Drogue/Canopy", "Drogue/Shroud" }) Stage.Show(Stage.Path(buoy, part), Stage.Shape("tube", 6), Stage.Paint("cloth", Lit));
            body.Invoke(null, new object[] { parent.Transform, "buoy", preview });
            Stage.Tree("buoy", parent);
        }
        Hulls();
        Cockpits();
    }

    private static void Hulls()
    {
        Type refit = Stage.Mod("Undertow.Core", "Undertow.Content.RuntimeMeshRefit");
        MethodInfo load = AccessTools.DeclaredMethod(refit, "Load"), map = AccessTools.DeclaredMethod(refit, "LiveryMap"), applyAircraft = AccessTools.DeclaredMethod(refit, "ApplyAircraft"), apply = AccessTools.DeclaredMethod(refit, "Apply");
        Stage.Give<bool>(applyAircraft);
        Stage.Give<bool>(apply);
        Action<string, bool> read = (key, aircraft) =>
        {
            object shape = load.Invoke(null, new object[] { "/nowhere/models/" + key.Substring(3) + ".utrefit" });
            foreach (object entry in (IEnumerable)Get(shape, "Entries"))
                Stage.Say(key + " " + Get(entry, "Part") + " " + Get(entry, "Lod") + " " + Get(entry, "Pivot") + " " + Stage.Sum((Array)Get(entry, "Positions")) + " " + Stage.Sum((Array)Get(entry, "Normals")) + " " + Stage.Sum((Array)Get(entry, "Uv")) + " " + string.Join(",", ((int[][])Get(entry, "Triangles")).Select(Stage.Sum)));
        };
        foreach (string key in new[] { "UT_Angler", "UT_Skua" })
        {
            read(key, true);
            foreach (string kind in new[] { "albedo", "mask", "relief" })
            {
                var made = new List<UnityEngine.Object>();
                var sheet = (Texture2D)map.Invoke(null, new object[] { key, kind, made });
                Stage.Say(key + " " + kind + " " + sheet.name + " " + made.Count + " " + Stage.Of(sheet));
            }
            Node root = Stage.Node(key);
            foreach (string part in ModelShapes("undertow/aircraft/" + key.Substring(3) + ".bin").Concat(new[] { "UT_Other", "Donor" })) Stage.Show(Stage.Node(part, root), Stage.Shape(part, 6), Stage.Paint("glass", Lit));
            foreach (string part in new[] { "UT_AxleRest_Nose_L", "UT_AxleRest_Nose_R", "UT_AxleRest_Main_L" }) Stage.Node(part, root, Vector3.one);
            Stage.Answer = true;
            applyAircraft.Invoke(null, new object[] { root.Object, key });
            Stage.Tree(key, root);
        }
        Type fittings = Stage.Mod("Undertow.Core", "Undertow.Content.BoatFittings"), panel = Stage.Mod("Undertow.Core", "Undertow.Content.BoatFittings+Panel"), pack = Stage.Mod("Undertow.Core", "Undertow.Boss.K99BGlbLoader+DamagePack");
        MethodInfo bind = AccessTools.DeclaredMethod(fittings, "Bind"), open = AccessTools.DeclaredMethod(pack, "Open"), place = AccessTools.DeclaredMethod(pack, "Place");
        foreach (MethodInfo one in new[] { bind, place }) typeof(Stage).GetMethod("Give", Any).MakeGenericMethod(one.ReturnType).Invoke(null, new object[] { one });
        Stage.Watch(open, typeof(Acts), "Opened");
        foreach (string boat in new[] { "Maelstrom", "Murmur", "Scylla", "Warden" })
        {
            // A boat that isn't ours yet breaks into the mod's own pieces.
            open.Invoke(null, new object[] { "/nowhere/" + boat + "_BattleDamage_v057.glb" });
            read("UT_" + boat, false);
            Node root = Stage.Node(boat), model = Stage.Node("UT_Model", root);
            foreach (string badge in new[] { "Badge_Port", "Badge_Port_Right", "Badge_Port_Up", "Badge_Stbd", "Badge_Stbd_Right", "Badge_Stbd_Up" }) Stage.Node(badge, model);
            Stage.Show(Stage.Node("Hull", model), Stage.Shape("hull", 6), Stage.Paint("Glass", Lit), Stage.Paint(boat + "_Skin", "ShipHull", "_BaseColor", "_Metallic", "_Normal"));
            Stage.Answer = true;
            apply.Invoke(null, new object[] { root.Object, "UT_" + boat, false });
            Stage.Tree(boat, root);

            object bound = FormatterServices.GetUninitializedObject(fittings), list = Activator.CreateInstance(AccessTools.Field(fittings, "panels").FieldType);
            AccessTools.Field(fittings, "panels").SetValue(bound, list);
            string[] lids = ModelShapes("undertow/boats/" + boat + ".bin").Where(s => s.StartsWith("Lid ")).Select(s => s.Substring(4)).ToArray();
            foreach (string lid in lids.Concat(new[] { "Bay" }))
            {
                object one = Activator.CreateInstance(panel, true);
                foreach (string way in new[] { "", "_LOD1" }) ((List<Transform>)Get(one, "parts")).Add(Stage.Node(lid + (lid.Length % 2 == 0 ? "_LOD2" : way)).Transform);
                ((IList)list).Add(one);
            }
            ((IList)list).Add(Activator.CreateInstance(panel, true));
            Stage.Answer = bound;
            bind.Invoke(null, new object[] { root.Transform, model.Transform, "UT_" + boat });
            foreach (object one in (IEnumerable)list)
            {
                var parts = (List<Transform>)Get(one, "parts");
                Stage.Say(boat + " lid " + (parts.Count > 0 ? parts[0].name : "-") + " " + Stage.Sum(new[] { (Vector3)Get(one, "inset"), (Vector3)Get(one, "slide"), (Vector3)Get(one, "aperture") }));
            }
            open.Invoke(null, new object[] { "/nowhere/" + boat + "_BattleDamage_v057.glb" });
            Node piece = Stage.Show(Stage.Node("piece"), Stage.Shape("piece", 6), Stage.Paint(boat + "_Skin", Lit), Stage.Paint("Inside", Lit));
            Stage.Answer = piece.Object;
            place.Invoke(FormatterServices.GetUninitializedObject(pack), new object[] { boat + "_Bow", piece.Transform, 3 });
            Stage.Tree(boat + " piece", piece);
        }
    }

    private static bool Opened(string file)
    {
        // Our own folders have other names.
        Stage.Say("opens " + System.IO.Path.GetFileName(file) + " of " + (file.StartsWith("/nowhere") ? "the mod" : "ours"));
        return false;
    }

    private static string[] ModelShapes(string file) { return Looks.Undertow.ModelFile.Read(Read(file)).Shapes.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(); }

    private static void Cockpits()
    {
        Type skin = Stage.Mod("Undertow.Core", "Undertow.Content.CockpitInteriorSkin"), model = Stage.Mod("Undertow.Core", "Undertow.Content.CockpitInteriorSkin+CockpitModel");
        MethodInfo load = AccessTools.DeclaredMethod(skin, "LoadModel"), look = AccessTools.DeclaredMethod(skin, "Look");
        Stage.Mission();
        foreach (string id in new[] { "ut_angler_cockpit", "ut_skua_cockpit" })
        {
            object asked = Activator.CreateInstance(model, true);
            AccessTools.Field(model, "Id").SetValue(asked, id);
            load.Invoke(null, new[] { asked });
            Stage.Say(id + " " + Stage.Of((Texture2D)Get(asked, "Albedo")) + " " + Stage.Of((Texture2D)Get(asked, "Mask")) + " " + Get(asked, "Triangles"));
            foreach (KeyValuePair<string, Mesh> part in (IEnumerable)Get(asked, "Statics")) Stage.Say(id + " " + part.Key + " " + Stage.Of(part.Value));
            foreach (object control in (IEnumerable)Get(asked, "Controls")) Stage.Say(id + " " + Get(control, "Name") + " " + Stage.Of((Mesh)Get(control, "Mesh")));
        }
        Stage.Watch(look, typeof(Acts), "Looked");
        foreach (bool seen in new[] { false, true })
        {
            Node root = Stage.Node("aircraft");
            Aircraft plane = Stage.Plane(root, "UT_Skua");
            Node inside = Stage.Show(Stage.Node("inside", root), Stage.Shape("inside", 3));
            var renderer = inside.Transform.GetComponent<MeshRenderer>();
            renderer.enabled = seen;
            AccessTools.Field(typeof(Aircraft), "cockpitRenderers").SetValue(plane, new Renderer[] { renderer });
            Component one = Engine.Add(root, skin);
            Engine.Object_Destroy(one);
            AccessTools.Field(skin, "aircraft").SetValue(one, plane);
            AccessTools.Field(skin, "searching").SetValue(one, true);
            looked = false;
            look.Invoke(one, null);
            Stage.Say("seen " + seen + ": searches " + looked + ", next " + Get(one, "nextLook"));
            looked = false;
            renderer.enabled = true;
            AccessTools.Method(typeof(Aircraft), "SetCockpitRenderers").Invoke(plane, new object[] { true });
            Stage.Say("entered: searches " + looked);
        }
    }

    private static bool looked;
    private static bool Looked() { looked = true; return false; }
}
