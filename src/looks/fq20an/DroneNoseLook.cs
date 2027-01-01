using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace Looks.Fq20an;

/// <summary>
/// Nobody sits in the FQ-20AN, but it has the canopy, the seat and the glass of the FS-20 that it is made from. This closes its
/// nose: one smooth piece of hull over the whole opening. Every FQ-20AN is a copy of one template, so the template is changed once.
/// The new shape takes the place of the canopy's frame, which every list of the game already has: what wears the livery, what
/// gets scorched, what is drawn from how far away. From the operator's seat the instruments stay, without glass in front of them.
/// </summary>
internal sealed class DroneNoseLook : Look
{
    internal const string ModId = "fs20vortexfamily";
    private const string Key = "JP_FQ20_AN", Relief = "relief.bin", Gloss = "gloss.bin", Shapes = "nose.bin";
    private const string Cockpit = "liftFan/cockpit/", Frame = Cockpit + "canopyHinge/canopyFrame";

    /// <summary>How many points the game's shapes have. With others the aircraft isn't the one that the nose was made for.</summary>
    private const int FramePoints = 868, FarPoints = 106;

    /// <summary>What nobody should see any more, with all that hangs on it: glass, the black tub that is only for outside, and the seat with the mod's camera.</summary>
    private static readonly string[] Gone = { Frame + "/canopy", Frame + "/canopy_int", Cockpit + "cockpit_int_simple", Cockpit + "pilot/EjectionSeat" };

    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> insides = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> outsides = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");

    private static Part part;
    private static NoseSheet sheet;
    private FieldInfo hinges, farOriginal;
    private Type farPaint;

    internal DroneNoseLook() => part = new Part(this, "nose");

    internal override string Name => "FQ-20AN";
    internal override string Folder => "fq20an";
    internal override string Mod => ModId;
    internal override IEnumerable<string> Files => new[] { Shapes, Relief, Gloss };

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "FQ-20AN", "A smooth closed nose instead of a canopy, in the colours of every livery."),
    };

    /// <summary>The nose's paint before an aircraft has put on a livery.</summary>
    internal static Texture2D Standard { get; private set; }

    internal static void Try(Action work) => part.Do(work);

    internal override void Start(Harmony harmony, Assembly mod)
    {
        hinges = Find.Field(typeof(Canopy), "canopyHinges");
        farPaint = Find.Type(mod, "JpT.NuclearOption.VortexConventional.Fs20LodPaintBinding");
        farOriginal = Find.Field(farPaint, "Original");
        // After the mod and the Livery Pack, which have their own say in what a livery covers.
        HarmonyMethod after = Find.Own(typeof(DroneNoseLook), nameof(AfterSetLivery));
        after.priority = Priority.Last;
        harmony.Patch(Find.Method(typeof(LiveryBehaviour), "SetLivery"), postfix: after);
    }

    internal override IEnumerable<bool> Steps()
    {
        GameObject model = Find.Aircraft(Key);
        if (model == null)
        {
            Say("isn't installed");
            yield break;
        }
        global::Looks.Files.Ahead(At(Shapes));
        yield return true;
        Reader file = Reader.Open(At(Shapes));
        file.Kind("FQN1");
        Shape shape = Shape.Read(file, file.Int());
        shape.Corners = new[] { file.Corners() };
        Vector3[] far = file.Many<Vector3>(2 * file.Int());
        sheet = new NoseSheet(file);
        file.End();
        yield return true;

        Material skin = Wearer(model).sharedMaterial;
        Texture worn = skin.GetTexture("_Livery");
        if (worn == null) worn = skin.GetTexture("_Basecolor");
        if (worn == null) throw new InvalidOperationException("its skin has no picture");
        Task<Color32[]> paint = Paint(worn);
        while (!paint.IsCompleted) yield return false;
        Texture2D standard = Empty("FQ-20AN nose");
        Nose.Fill(standard, paint.GetAwaiter().GetResult());
        yield return true;
        Pictures.Want(this, new[] { new Pictures.Source(At(Relief), linear: true), new Pictures.Source(At(Gloss), linear: true) }, () =>
        {
            Close(model, shape, far, skin, standard);
            Standard = standard;
        }, part.Stop);
    }

    /// <summary>Finds everything first, so that an aircraft of another version stays whole.</summary>
    private void Close(GameObject model, Shape shape, Vector3[] far, Material skin, Texture2D paint)
    {
        Aircraft aircraft = model.GetComponent<Aircraft>();
        Renderer wearer = Wearer(model);
        MeshFilter frame = ShapeAt(model, Frame, FramePoints), distant = ShapeAt(model, Cockpit + "cockpit_LOD1", FarPoints);
        Canopy[] canopies = model.GetComponentsInChildren<Canopy>(true);
        MeshFilter[] gone = Gone.SelectMany(path => At(model, path).GetComponentsInChildren<MeshFilter>(true)).ToArray();
        Mesh lowered = Lower(distant, far);

        frame.sharedMesh = shape.Fill(new Mesh { name = "Looks FQ-20AN nose" });
        // The mod cleans stencils out of whatever is named after the game's skin. This has none, and its own pictures.
        var ours = new Material(skin) { name = "Looks FQ-20AN nose" };
        ours.SetTexture("_Livery", paint);
        ours.SetTexture("_Basecolor", paint);
        ours.SetTexture("_Normal", Pictures.Get(At(Relief)));
        ours.SetTexture("_Metallic", Pictures.Get(At(Gloss)));
        ours.SetTexture("_AO", Texture2D.whiteTexture);
        wearer.sharedMaterials = new[] { ours };
        wearer.gameObject.AddComponent<Nose>();

        // The game opens the canopy of a parked aircraft.
        foreach (Canopy canopy in canopies) hinges.SetValue(canopy, Array.CreateInstance(hinges.FieldType.GetElementType(), 0));
        // The parts stay, because the game and the mod have them on their lists.
        var nothing = new Mesh { name = "Looks nothing" };
        foreach (MeshFilter one in gone) one.sharedMesh = nothing;

        outsides(aircraft) = outsides(aircraft).Where(one => one != wearer).Append(wearer).ToArray();
        insides(aircraft) = insides(aircraft).Where(one => one != wearer).ToArray();
        // The inner frame is higher than the nose. It must not show before somebody has looked from the seat.
        foreach (Renderer inside in insides(aircraft))
            if (inside != null) inside.enabled = false;

        distant.sharedMesh = lowered;
        Component painted = distant.GetComponent(farPaint);
        if (painted != null) farOriginal.SetValue(painted, lowered);
        Say($"nose: closed, {gone.Length} pieces of canopy and seat gone");
    }

    /// <summary>The shape for far away includes the canopy. Its points above the nose come down onto it.</summary>
    private Mesh Lower(MeshFilter distant, Vector3[] far)
    {
        Component painted = distant.GetComponent(farPaint);
        var theirs = painted == null ? null : (Mesh)farOriginal.GetValue(painted);
        Mesh lowered = UnityEngine.Object.Instantiate(theirs != null ? theirs : distant.sharedMesh);
        lowered.name = "Looks FQ-20AN far away";
        Vector3[] points = lowered.vertices;
        int moved = 0;
        for (int i = 0; i < points.Length; i++)
            for (int k = 0; k < far.Length; k += 2)
                if ((points[i] - far[k]).sqrMagnitude < 1e-4f)
                {
                    points[i] = far[k + 1];
                    moved++;
                    break;
                }
        if (moved == 0) throw new InvalidOperationException("its shape for far away is another one");
        lowered.vertices = points;
        lowered.RecalculateBounds();
        return lowered;
    }

    private static Transform At(GameObject model, string path) => model.transform.Find(path) ?? throw new InvalidOperationException("no " + path);

    private static Renderer Wearer(GameObject model) => At(model, Frame).GetComponent<Renderer>();

    private static MeshFilter ShapeAt(GameObject model, string path, int points)
    {
        MeshFilter found = At(model, path).GetComponent<MeshFilter>();
        if (found.sharedMesh.vertexCount != points) throw new InvalidOperationException($"{path} has {found.sharedMesh.vertexCount} points instead of {points}");
        return found;
    }

    private static void AfterSetLivery(Aircraft ___aircraft, LiveryData livery)
    {
        if (Standard == null || ___aircraft == null || livery == null || ((Unit)___aircraft).definition?.jsonKey != Key) return;
        part.Do(() => NoseOf(___aircraft)?.Wear(livery.Texture));
    }

    /// <summary>In flight the game takes the aircraft apart, so its own list is searched too.</summary>
    private static Nose NoseOf(Aircraft aircraft)
    {
        IEnumerable<Nose> found = aircraft.GetComponentsInChildren<Nose>(true);
        if (aircraft.partLookup != null) found = found.Concat(aircraft.partLookup.Where(one => one != null).SelectMany(one => one.GetComponentsInChildren<Nose>(true)));
        return found.FirstOrDefault();
    }

    /// <summary>Starts to paint a nose to match a livery.</summary>
    internal static Task<Color32[]> Paint(Texture livery)
    {
        Color32[] pixels = Read(livery);
        return Task.Run(() => sheet.Paint(pixels));
    }

    internal static Texture2D Empty(string name) => new Texture2D(NoseSheet.Size, NoseSheet.Size, TextureFormat.RGBA32, true)
    {
        name = "Looks " + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8,
    };

    /// <summary>A livery's picture is only on the graphics card. It is drawn in our size and fetched from there.</summary>
    private static Color32[] Read(Texture livery)
    {
        const int size = NoseSheet.Size;
        RenderTexture before = RenderTexture.active;
        bool colours = GL.sRGBWrite;
        RenderTexture drawn = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var fetched = new Texture2D(size, size, TextureFormat.RGBA32, false);
        try
        {
            GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Graphics.Blit(livery, drawn);
            RenderTexture.active = drawn;
            fetched.ReadPixels(new Rect(0f, 0f, size, size), 0, 0, false);
            return fetched.GetPixels32();
        }
        finally
        {
            RenderTexture.active = before;
            GL.sRGBWrite = colours;
            RenderTexture.ReleaseTemporary(drawn);
            UnityEngine.Object.Destroy(fetched);
        }
    }
}
