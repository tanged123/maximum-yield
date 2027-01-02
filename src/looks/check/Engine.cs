// The part of Unity that the looks and their mods need, so that they run outside the game. Redirect.cs sends Unity's own methods here:
// Type_Method, with the object first. Everything that a look can change is kept, so that Scenes.cs can write it down.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using UnityEngine;
using UnityEngine.Rendering;
using UObject = UnityEngine.Object;

public sealed class Node
{
    public GameObject Object;
    public Transform Transform;
    public string Name;
    public Vector3 Position, Scale = Vector3.one;
    public Quaternion Turn = new Quaternion(0f, 0f, 0f, 1f);
    public Node Parent;
    public int Layer;
    public bool Active = true;
    public List<Node> Children = new List<Node>();
    public List<Component> Components = new List<Component>();

    public Matrix4x4 Place
    {
        get
        {
            Matrix4x4 own = Matrix4x4.identity;
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 along = Turn * new Vector3(axis == 0 ? Scale.x : 0f, axis == 1 ? Scale.y : 0f, axis == 2 ? Scale.z : 0f);
                own.SetColumn(axis, new Vector4(along.x, along.y, along.z, 0f));
            }
            own.SetColumn(3, new Vector4(Position.x, Position.y, Position.z, 1f));
            return Parent == null ? own : Parent.Place * own;
        }
    }
}

public sealed class MeshData
{
    public Vector3[] Vertices = new Vector3[0], Normals = new Vector3[0];
    public Vector2[] Uv = new Vector2[0];
    public Vector4[] Tangents = new Vector4[0];
    public List<int[]> Triangles = new List<int[]> { new int[0] };
    public List<KeyValuePair<string, Vector3[]>> Bends = new List<KeyValuePair<string, Vector3[]>>();
    public int Bones;
    public bool Readable = true, Wide, Bounded;
    /// <summary>A size that a scene gives a mesh without points.</summary>
    public Bounds? Box;
}

public static class Engine
{
    private sealed class ByReference : IEqualityComparer<object>
    {
        bool IEqualityComparer<object>.Equals(object a, object b) { return ReferenceEquals(a, b); }
        public int GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
    }

    private static readonly Dictionary<object, Node> nodes = new Dictionary<object, Node>(new ByReference());
    private static readonly Dictionary<object, SortedDictionary<string, object>> values = new Dictionary<object, SortedDictionary<string, object>>(new ByReference());
    public static readonly HashSet<object> Destroyed = new HashSet<object>(new ByReference());
    private static readonly List<MonoBehaviour> running = new List<MonoBehaviour>();

    /// <summary>What a scene wants the game to find in its memory, and in the bundle that is loading.</summary>
    public static readonly List<UObject> Everything = new List<UObject>();
    public static readonly Dictionary<string, GameObject> Bundle = new Dictionary<string, GameObject>();

    public static T Get<T>(object o, string key)
    {
        SortedDictionary<string, object> of;
        object value;
        return values.TryGetValue(o, out of) && of.TryGetValue(key, out value) ? (T)value : default(T);
    }

    public static IEnumerable<KeyValuePair<string, object>> All(object o)
    {
        SortedDictionary<string, object> of;
        return values.TryGetValue(o, out of) ? of.ToArray() : new KeyValuePair<string, object>[0];
    }

    public static void Set(object o, string key, object value)
    {
        SortedDictionary<string, object> of;
        if (!values.TryGetValue(o, out of)) values[o] = of = new SortedDictionary<string, object>(StringComparer.Ordinal);
        of[key] = value;
    }

    public static T New<T>() { return (T)New(typeof(T)); }
    private static object New(Type type) { return FormatterServices.GetUninitializedObject(type); }

    public static MeshData Data(Mesh m)
    {
        var data = Get<MeshData>(m, "data");
        if (data == null) Set(m, "data", data = new MeshData());
        return data;
    }

    public static Node Of(object o) { Node n; return nodes.TryGetValue(o, out n) ? n : null; }
    public static IEnumerable<Node> Below(Node n) { return new[] { n }.Concat(n.Children.SelectMany(Below)); }

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>What has an Update goes away once it is done. The rest belongs to an aircraft, and a scene calls it itself.</summary>
    private static bool Works(MonoBehaviour one) { return one.GetType().GetMethod("Update", Any) != null; }

    /// <summary>One frame: every component that is still there gets its Update.</summary>
    public static void Frame()
    {
        foreach (MonoBehaviour one in running.ToArray())
        {
            if (Destroyed.Contains(one) || Destroyed.Contains(Of(one).Object)) { running.Remove(one); continue; }
            if (Works(one)) one.GetType().GetMethod("Update", Any).Invoke(one, null);
        }
    }

    /// <summary>How long a frame takes in the scenes.</summary>
    public const float Seconds = .1f;
    public static float Time_get_deltaTime() { return Seconds; }
    /// <summary>A scene that needs a clock moves it on itself.</summary>
    public static float Now;
    public static float Time_get_unscaledTime() { return Now; }

    public static bool Busy { get { return running.Any(one => Works(one) && !Destroyed.Contains(one) && !Destroyed.Contains(Of(one).Object)); } }

    /// <summary>A component on a node of its own or an existing one, for the scenes.</summary>
    public static Component Add(Node node, Type type)
    {
        Component added;
        // Only our own and the mods' components have fields that need their constructors.
        if (typeof(MonoBehaviour).IsAssignableFrom(type) && type.Assembly.GetName().Name != "Assembly-CSharp")
        {
            added = (Component)Activator.CreateInstance(type, true);
            running.Add((MonoBehaviour)added);
        }
        else added = (Component)New(type);
        nodes[added] = node;
        node.Components.Add(added);
        return added;
    }

    public static T Add<T>(Node node) where T : Component { return (T)Add(node, typeof(T)); }

    // Objects
    public static string Object_get_name(UObject o) { Node n; return nodes.TryGetValue(o, out n) ? n.Name : Get<string>(o, "name") ?? ""; }
    public static void Object_set_name(UObject o, string value) { Node n; if (nodes.TryGetValue(o, out n)) n.Name = value; else Set(o, "name", value); }
    public static HideFlags Object_get_hideFlags(UObject o) { return Get<HideFlags>(o, "hideFlags"); }
    public static void Object_set_hideFlags(UObject o, HideFlags value) { if (value != HideFlags.None || Get<HideFlags>(o, "hideFlags") != value) Set(o, "hideFlags", value); }
    public static void Object_Destroy(UObject o) { Destroyed.Add(o); }
    public static void Object_Destroy(UObject o, float later) { Destroyed.Add(o); }
    public static void Object_DestroyImmediate(UObject o)
    {
        Destroyed.Add(o);
        Node n = Of(o);
        if (n != null && ReferenceEquals(n.Object, o) && n.Parent != null) n.Parent.Children.Remove(n);
        if (n != null && o is Component) n.Components.Remove((Component)o);
    }
    public static T ScriptableObject_CreateInstance<T>() where T : ScriptableObject { return New<T>(); }
    /// <summary>What a check gives for the copy of an object with children. Looks need none.</summary>
    public static Func<GameObject, GameObject> Copies = o => { throw new NotSupportedException("a copy of " + nodes[o].Name); };
    public static T Object_Instantiate<T>(T o, Transform parent, bool stays) where T : UObject
    {
        GameObject copy = Copies((GameObject)(UObject)o);
        nodes[copy].Parent = nodes[parent];
        nodes[parent].Children.Add(nodes[copy]);
        return (T)(UObject)copy;
    }
    /// <summary>Shapes and the game's lists of numbers.</summary>
    public static T Object_Instantiate<T>(T o) where T : UObject
    {
        if (o is ScriptableObject)
        {
            var twin = (T)New(o.GetType());
            for (Type type = o.GetType(); type != typeof(ScriptableObject); type = type.BaseType)
                foreach (FieldInfo field in type.GetFields(Any | BindingFlags.DeclaredOnly)) field.SetValue(twin, field.GetValue(o));
            return twin;
        }
        if (!(o is Mesh)) throw new NotSupportedException("a copy of " + o.GetType());
        MeshData old = Ready((Mesh)(UObject)o);
        var copy = (T)New(typeof(T));
        Set(copy, "data", new MeshData { Vertices = (Vector3[])old.Vertices.Clone(), Normals = (Vector3[])old.Normals.Clone(), Uv = (Vector2[])old.Uv.Clone(), Tangents = (Vector4[])old.Tangents.Clone(), Triangles = old.Triangles.Select(t => (int[])t.Clone()).ToList() });
        return copy;
    }
    public static void Object_DontDestroyOnLoad(UObject o) { }
    public static void GameObject__ctor(GameObject g) { GameObject__ctor(g, "New Game Object"); }
    public static void GameObject__ctor(GameObject g, string name)
    {
        var node = new Node { Object = g, Name = name, Transform = New<Transform>() };
        nodes[g] = nodes[node.Transform] = node;
    }
    public static Transform GameObject_get_transform(GameObject g) { return nodes[g].Transform; }
    public static GameObject GameObject_get_gameObject(GameObject g) { return g; }
    public static int GameObject_get_layer(GameObject g) { return nodes[g].Layer; }
    public static void GameObject_set_layer(GameObject g, int value) { nodes[g].Layer = value; }
    public static void GameObject_SetActive(GameObject g, bool value) { nodes[g].Active = value; }
    public static T GameObject_AddComponent<T>(GameObject g) where T : Component { return Add<T>(nodes[g]); }
    public static Component GameObject_AddComponent(GameObject g, Type type) { return Add(nodes[g], type); }
    public static T GameObject_GetComponent<T>(GameObject g) { return Component_GetComponent<T>(nodes[g].Transform); }
    public static T[] GameObject_GetComponentsInChildren<T>(GameObject g, bool all) { return Component_GetComponentsInChildren<T>(nodes[g].Transform, all); }
    public static Component[] GameObject_GetComponentsInChildren(GameObject g, Type type, bool all) { return Below(nodes[g]).SelectMany(On).Where(type.IsInstanceOfType).Cast<Component>().ToArray(); }
    public static T GameObject_GetComponentInChildren<T>(GameObject g, bool all) { return GameObject_GetComponentsInChildren<T>(g, all).FirstOrDefault(); }
    public static Transform Component_get_transform(Component c) { return nodes[c].Transform; }
    public static GameObject Component_get_gameObject(Component c) { return nodes[c].Object; }
    private static IEnumerable<object> On(Node n) { return n.Components.Cast<object>().Concat(new object[] { n.Transform }); }
    public static T Component_GetComponent<T>(Component c) { return On(nodes[c]).OfType<T>().FirstOrDefault(); }
    public static Component Component_GetComponent(Component c, Type type) { return (Component)On(nodes[c]).FirstOrDefault(type.IsInstanceOfType); }
    public static T[] Component_GetComponents<T>(Component c) { return On(nodes[c]).OfType<T>().ToArray(); }
    public static bool Component_TryGetComponent<T>(Component c, out T found) { found = Component_GetComponent<T>(c); return found != null; }
    public static bool GameObject_TryGetComponent<T>(GameObject g, out T found) { found = GameObject_GetComponent<T>(g); return found != null; }
    public static T Component_GetComponentInParent<T>(Component c, bool all)
    {
        for (Node n = nodes[c]; n != null; n = n.Parent)
            foreach (T found in On(n).OfType<T>()) return found;
        return default(T);
    }
    public static T[] Component_GetComponentsInChildren<T>(Component c, bool all) { return Below(nodes[c]).SelectMany(On).OfType<T>().ToArray(); }
    public static T[] Component_GetComponentsInChildren<T>(Component c) { return Component_GetComponentsInChildren<T>(c, true); }
    public static T[] Resources_FindObjectsOfTypeAll<T>() { return Everything.OfType<T>().ToArray(); }

    // Places
    public static Vector3 Transform_get_localPosition(Transform t) { return nodes[t].Position; }
    public static void Transform_set_localPosition(Transform t, Vector3 value) { nodes[t].Position = value; }
    public static Quaternion Quaternion_Inverse(Quaternion q) { return new Quaternion(-q.x, -q.y, -q.z, q.w); }
    public static Quaternion Quaternion_AngleAxis(float angle, Vector3 axis)
    {
        float half = angle * Mathf.Deg2Rad / 2f;
        axis = axis.normalized * Mathf.Sin(half);
        return new Quaternion(axis.x, axis.y, axis.z, Mathf.Cos(half));
    }
    public static Quaternion Quaternion_LookRotation(Vector3 ahead, Vector3 up)
    {
        Vector3 z = ahead.normalized, x = Vector3.Cross(up, z).normalized, y = Vector3.Cross(z, x);
        // The shortest way to lay z there, and then a turn around it.
        Vector3 over = Vector3.Cross(Vector3.forward, z);
        Quaternion first = Plain(new Quaternion(over.x, over.y, over.z, 1f + Vector3.Dot(Vector3.forward, z)));
        float angle = Mathf.Atan2(Vector3.Dot(Vector3.Cross(first * Vector3.up, y), z), Vector3.Dot(first * Vector3.up, y));
        return Quaternion_AngleAxis(angle * Mathf.Rad2Deg, z) * first;
    }
    private static Quaternion Plain(Quaternion q) { float l = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w); return new Quaternion(q.x / l, q.y / l, q.z / l, q.w / l); }
    public static Quaternion Transform_get_rotation(Transform t) { Node n = nodes[t]; return n.Parent == null ? n.Turn : Transform_get_rotation(n.Parent.Transform) * n.Turn; }
    public static Quaternion Transform_get_localRotation(Transform t) { return nodes[t].Turn; }
    public static void Transform_set_localRotation(Transform t, Quaternion value) { nodes[t].Turn = value; }
    /// <summary>As Unity turns things: around z first, then x, then y.</summary>
    public static void Transform_set_localEulerAngles(Transform t, Vector3 value)
    {
        Func<float, Vector3, Quaternion> about = (degrees, axis) =>
        {
            double half = degrees * Math.PI / 360.0;
            return new Quaternion(axis.x * (float)Math.Sin(half), axis.y * (float)Math.Sin(half), axis.z * (float)Math.Sin(half), (float)Math.Cos(half));
        };
        nodes[t].Turn = about(value.y, new Vector3(0f, 1f, 0f)) * about(value.x, new Vector3(1f, 0f, 0f)) * about(value.z, new Vector3(0f, 0f, 1f));
    }
    public static Vector3 Transform_get_localScale(Transform t) { return nodes[t].Scale; }
    public static void Transform_set_localScale(Transform t, Vector3 value) { nodes[t].Scale = value; }
    public static Matrix4x4 Transform_get_localToWorldMatrix(Transform t) { return nodes[t].Place; }
    public static Matrix4x4 Transform_get_worldToLocalMatrix(Transform t) { return Inverse(nodes[t].Place); }
    public static Vector3 Transform_get_position(Transform t) { return nodes[t].Place.GetColumn(3); }
    public static void Transform_set_position(Transform t, Vector3 value) { Node n = nodes[t]; n.Position = n.Parent == null ? value : Inverse(n.Parent.Place).MultiplyPoint3x4(value); }
    public static Vector3 Transform_get_up(Transform t) { return ((Vector3)nodes[t].Place.GetColumn(1)).normalized; }
    public static Vector3 Transform_get_forward(Transform t) { return ((Vector3)nodes[t].Place.GetColumn(2)).normalized; }
    public static Vector3 Transform_TransformPoint(Transform t, Vector3 p) { return nodes[t].Place.MultiplyPoint3x4(p); }
    public static Vector3 Transform_InverseTransformPoint(Transform t, Vector3 p) { return Inverse(nodes[t].Place).MultiplyPoint3x4(p); }
    public static int Transform_get_childCount(Transform t) { return nodes[t].Children.Count; }
    public static Transform Transform_GetChild(Transform t, int i) { return nodes[t].Children[i].Transform; }
    public static Transform Transform_get_parent(Transform t) { return nodes[t].Parent == null ? null : nodes[t].Parent.Transform; }
    public static Transform Transform_get_root(Transform t) { Node n = nodes[t]; while (n.Parent != null) n = n.Parent; return n.Transform; }
    public static void Transform_SetParent(Transform t, Transform parent) { Transform_SetParent(t, parent, true); }
    public static void Transform_SetParent(Transform t, Transform parent, bool stay)
    {
        Node n = nodes[t];
        Vector3 before = Transform_get_position(t);
        if (n.Parent != null) n.Parent.Children.Remove(n);
        n.Parent = parent == null ? null : nodes[parent];
        if (n.Parent != null) n.Parent.Children.Add(n);
        if (stay) Transform_set_position(t, before);
    }
    public static Transform Transform_Find(Transform t, string path)
    {
        Node n = nodes[t];
        foreach (string name in path.Split('/')) n = n == null ? null : n.Children.FirstOrDefault(c => c.Name == name);
        return n == null ? null : n.Transform;
    }

    private static Matrix4x4 Inverse(Matrix4x4 m)
    {
        Vector3 a = m.GetColumn(0), b = m.GetColumn(1), c = m.GetColumn(2), at = m.GetColumn(3);
        Vector3 p = Vector3.Cross(b, c), q = Vector3.Cross(c, a), r = Vector3.Cross(a, b);
        float size = Vector3.Dot(a, p);
        var back = Matrix4x4.identity;
        int row = 0;
        foreach (Vector3 v in new[] { p / size, q / size, r / size }) back.SetRow(row++, new Vector4(v.x, v.y, v.z, -Vector3.Dot(v, at)));
        return back;
    }

    // What is drawn
    public static Material Renderer_get_sharedMaterial(Renderer r) { return Renderer_get_sharedMaterials(r).FirstOrDefault(); }
    public static void Renderer_set_sharedMaterial(Renderer r, Material value)
    {
        Material[] worn = Renderer_get_sharedMaterials(r);
        if (worn.Length == 0) worn = new Material[1];
        worn[0] = value;
        Set(r, "materials", worn);
    }
    public static Material Renderer_get_material(Renderer r) { return Renderer_get_sharedMaterial(r); }
    public static Material[] Renderer_get_sharedMaterials(Renderer r) { return (Material[])(Get<Material[]>(r, "materials") ?? new Material[0]).Clone(); }
    public static void Renderer_set_sharedMaterials(Renderer r, Material[] value) { Set(r, "materials", value.Clone()); }
    public static bool Renderer_get_enabled(Renderer r) { return !Get<bool>(r, "off"); }
    public static void Renderer_set_enabled(Renderer r, bool value) { Set(r, "off", !value); }
    public static bool Renderer_get_forceRenderingOff(Renderer r) { return Get<bool>(r, "forceRenderingOff"); }
    public static void Renderer_set_forceRenderingOff(Renderer r, bool value) { Set(r, "forceRenderingOff", value); }
    public static void Renderer_set_shadowCastingMode(Renderer r, ShadowCastingMode value) { Set(r, "shadowCastingMode", value); }
    public static Mesh MeshFilter_get_sharedMesh(MeshFilter f) { return Get<Mesh>(f, "mesh"); }
    public static void MeshFilter_set_sharedMesh(MeshFilter f, Mesh value) { Set(f, "mesh", value); }
    public static Mesh SkinnedMeshRenderer_get_sharedMesh(SkinnedMeshRenderer r) { return Get<Mesh>(r, "mesh"); }
    public static void SkinnedMeshRenderer_set_sharedMesh(SkinnedMeshRenderer r, Mesh value) { Set(r, "mesh", value); }

    // Paint. A shader has the slots that a material was given; a scene can say so before anything is put in them.
    public static Shader Shader_Find(string name) { var found = New<Shader>(); Set(found, "name", name); return found; }
    public static bool Shader_get_isSupported(Shader s) { return true; }
    public static void Material__ctor(Material m, Shader s) { Set(m, "shader", s); }
    public static void Material__ctor(Material m, Material like) { foreach (var kv in All(like)) Set(m, kv.Key, kv.Value); }
    public static Shader Material_get_shader(Material m) { return Get<Shader>(m, "shader"); }
    public static void Material_set_shader(Material m, Shader value) { Set(m, "shader", value); }
    private static bool Has(Material m, string name) { return All(m).Any(kv => kv.Key == name) || (Get<string>(Get<Shader>(m, "shader") ?? new object(), "name") ?? "").Contains("Universal"); }
    public static bool Material_HasProperty(Material m, string name) { return Has(m, name); }
    public static bool Material_HasTexture(Material m, string name) { return Has(m, name); }
    public static Texture Material_GetTexture(Material m, string name) { return Get<Texture>(m, name); }
    public static void Material_SetTexture(Material m, string name, Texture value) { Set(m, name, value); }
    public static Vector2 Material_GetTextureScale(Material m, string name) { return Has(m, name + " scale") ? Get<Vector2>(m, name + " scale") : Vector2.one; }
    public static void Material_SetTextureScale(Material m, string name, Vector2 value) { Set(m, name + " scale", value); }
    public static Vector2 Material_GetTextureOffset(Material m, string name) { return Has(m, name + " offset") ? Get<Vector2>(m, name + " offset") : Vector2.zero; }
    public static void Material_SetTextureOffset(Material m, string name, Vector2 value) { Set(m, name + " offset", value); }
    public static void Material_set_mainTexture(Material m, Texture value) { Set(m, "_MainTex", value); }
    public static Texture Material_get_mainTexture(Material m) { return Get<Texture>(m, "_MainTex"); }
    public static string[] Material_GetTexturePropertyNames(Material m) { return All(m).Where(kv => kv.Key[0] == '_' && (kv.Value == null || kv.Value is Texture)).Select(kv => kv.Key).ToArray(); }
    public static void Material_SetFloat(Material m, string name, float value) { Set(m, name, value); }
    public static float Material_GetFloat(Material m, string name) { return Get<float>(m, name); }
    public static void Material_SetColor(Material m, string name, Color value) { Set(m, name, value); }
    public static Color Material_GetColor(Material m, string name) { return Get<Color>(m, name); }
    public static void Material_SetVector(Material m, string name, Vector4 value) { Set(m, name, value); }
    public static void Material_EnableKeyword(Material m, string name) { Set(m, "keyword " + name, true); }
    public static void Material_DisableKeyword(Material m, string name) { Set(m, "keyword " + name, false); }
    public static void Material_set_enableInstancing(Material m, bool value) { Set(m, "instancing", value); }

    // Pictures
    public static void Texture2D__ctor(Texture2D t, int width, int height) { Texture2D__ctor(t, width, height, TextureFormat.RGBA32, true, false); }
    public static void Texture2D__ctor(Texture2D t, int width, int height, TextureFormat format, bool mips) { Texture2D__ctor(t, width, height, format, mips, false); }
    public static void Texture2D__ctor(Texture2D t, int width, int height, TextureFormat format, bool mips, bool linear)
    {
        Set(t, "width", width);
        Set(t, "height", height);
        Set(t, "format", format);
        Set(t, "linear", linear);
        Set(t, "mips", mips);
    }
    public static void Texture2D__ctor(Texture2D t, int width, int height, TextureFormat format, int levels, bool linear) { Texture2D__ctor(t, width, height, format, levels > 1, linear); }
    public static int Texture_get_width(Texture t) { return Get<int>(t, "width"); }
    public static int Texture_get_height(Texture t) { return Get<int>(t, "height"); }
    public static void Texture2D_LoadRawTextureData(Texture2D t, byte[] data) { Set(t, "bytes", Hash(data)); }
    public static void Texture2D_LoadRawTextureData(Texture2D t, IntPtr data, int size)
    {
        var bytes = new byte[size];
        System.Runtime.InteropServices.Marshal.Copy(data, bytes, 0, size);
        Set(t, "bytes", Hash(bytes));
    }
    public static void Texture2D_SetPixels32(Texture2D t, Color32[] pixels) { Set(t, "bytes", Hash(pixels.SelectMany(p => new[] { p.r, p.g, p.b, p.a }).ToArray())); }
    public static void Texture2D_Apply(Texture2D t, bool mips, bool close) { Set(t, "apply", mips + " " + close); }
    public static void Texture_set_anisoLevel(Texture t, int value) { Set(t, "aniso", value); }
    public static void Texture_set_filterMode(Texture t, FilterMode value) { Set(t, "filter", value); }
    /// <summary>Repeat is what a new texture has.</summary>
    public static void Texture_set_wrapMode(Texture t, TextureWrapMode value) { if (value != TextureWrapMode.Repeat || Get<TextureWrapMode>(t, "wrap") != value) Set(t, "wrap", value); }
    public static bool ImageConversion_LoadImage(Texture2D t, byte[] data, bool close) { Set(t, "bytes", Hash(data)); Set(t, "width", 64); Set(t, "height", 64); return true; }
    public static bool ImageConversion_LoadImage(Texture2D t, byte[] data) { return ImageConversion_LoadImage(t, data, false); }
    private static readonly Texture2D black = Named("game's black"), white = Named("game's white");
    private static Texture2D Named(string name) { var t = New<Texture2D>(); Set(t, "name", name); return t; }
    public static Texture2D Texture2D_get_blackTexture() { return black; }
    public static Texture2D Texture2D_get_whiteTexture() { return white; }

    public static string Hash(byte[] data)
    {
        using (var md5 = System.Security.Cryptography.MD5.Create()) return BitConverter.ToString(md5.ComputeHash(data)).Replace("-", "").Substring(0, 16);
    }

    // Shapes
    private static MeshData Ready(Mesh m)
    {
        MeshData data = Data(m);
        if (!data.Readable) throw new InvalidOperationException("the mesh " + Object_get_name(m) + " isn't readable");
        return data;
    }
    public static void Mesh__ctor(Mesh m) { }
    public static void Mesh_Clear(Mesh m) { var old = Ready(m); Set(m, "data", new MeshData { Bends = old.Bends }); }
    public static void Mesh_Clear(Mesh m, bool keepLayout) { Mesh_Clear(m); }
    public static Color[] Mesh_get_colors(Mesh m) { return new Color[0]; }
    public static BoneWeight[] Mesh_get_boneWeights(Mesh m) { return new BoneWeight[0]; }
    public static Matrix4x4[] Mesh_get_bindposes(Mesh m) { return new Matrix4x4[0]; }
    public static void Mesh_ClearBlendShapes(Mesh m) { Ready(m).Bends.Clear(); }
    public static int Mesh_get_blendShapeCount(Mesh m) { return Data(m).Bends.Count; }
    public static void Mesh_AddBlendShapeFrame(Mesh m, string name, float weight, Vector3[] moves, Vector3[] normals, Vector3[] tangents) { Ready(m).Bends.Add(new KeyValuePair<string, Vector3[]>(name + " " + weight, moves)); }
    public static void Mesh_set_bindposes(Mesh m, Matrix4x4[] value) { Ready(m).Bones += 1000000 * value.Length; }
    public static void Mesh_set_boneWeights(Mesh m, BoneWeight[] value) { Ready(m).Bones += value.Count(w => w.weight0 == 1f && w.boneIndex0 == 0); }
    public static int Mesh_get_subMeshCount(Mesh m) { return Data(m).Triangles.Count; }
    public static void Mesh_set_subMeshCount(Mesh m, int value)
    {
        List<int[]> t = Ready(m).Triangles;
        while (t.Count < value) t.Add(new int[0]);
        t.RemoveRange(value, t.Count - value);
    }
    public static void Mesh_set_indexFormat(Mesh m, IndexFormat value) { Data(m).Wide = value == IndexFormat.UInt32; }
    public static void Mesh_set_vertices(Mesh m, Vector3[] v) { Ready(m).Vertices = v; }
    public static void Mesh_set_normals(Mesh m, Vector3[] v) { Ready(m).Normals = v; }
    public static void Mesh_set_uv(Mesh m, Vector2[] v) { Ready(m).Uv = v; }
    public static void Mesh_set_triangles(Mesh m, int[] v) { Mesh_set_subMeshCount(m, 1); Ready(m).Triangles[0] = v; }
    public static Vector3[] Mesh_get_vertices(Mesh m) { return (Vector3[])Ready(m).Vertices.Clone(); }
    public static Vector3[] Mesh_get_normals(Mesh m) { return Ready(m).Normals; }
    public static Vector2[] Mesh_get_uv(Mesh m) { return Ready(m).Uv; }
    public static Vector4[] Mesh_get_tangents(Mesh m) { return Ready(m).Tangents; }
    public static int[] Mesh_get_triangles(Mesh m) { return Ready(m).Triangles.SelectMany(t => t).ToArray(); }
    public static int[] Mesh_GetTriangles(Mesh m, int part) { return (int[])Ready(m).Triangles[part].Clone(); }
    public static int Mesh_get_vertexCount(Mesh m) { return Data(m).Vertices.Length; }
    public static bool Mesh_get_isReadable(Mesh m) { return Data(m).Readable; }
    public static bool Mesh_HasVertexAttribute(Mesh m, VertexAttribute what) { return what == VertexAttribute.Tangent && Data(m).Tangents.Length > 0; }
    public static void Mesh_UploadMeshData(Mesh m, bool close) { Data(m).Readable = !close; }
    public static void Mesh_SetVertices(Mesh m, Vector3[] v) { Ready(m).Vertices = v; }
    public static void Mesh_SetVertices(Mesh m, List<Vector3> v) { Ready(m).Vertices = v.ToArray(); }
    public static void Mesh_SetNormals(Mesh m, Vector3[] v) { Ready(m).Normals = v; }
    public static void Mesh_SetNormals(Mesh m, List<Vector3> v) { Ready(m).Normals = v.ToArray(); }
    public static void Mesh_SetUVs(Mesh m, int channel, Vector2[] v) { Ready(m).Uv = v; }
    public static void Mesh_SetUVs(Mesh m, int channel, List<Vector2> v) { Ready(m).Uv = v.ToArray(); }
    public static void Mesh_SetTangents(Mesh m, Vector4[] v) { Ready(m).Tangents = v; }
    public static void Mesh_SetColors(Mesh m, Color32[] v) { Ready(m); }
    public static void Mesh_SetTangents(Mesh m, List<Vector4> v) { Ready(m).Tangents = v.ToArray(); }
    private static void Put(Mesh m, int part, int[] v, bool bounds)
    {
        MeshData data = Ready(m);
        if (part >= data.Triangles.Count) throw new ArgumentException("the mesh has no part " + part);
        if (v.Any(i => i < 0 || i >= data.Vertices.Length)) throw new ArgumentException("a corner without a point");
        data.Triangles[part] = v;
        data.Bounded |= bounds;
    }
    public static void Mesh_SetTriangles(Mesh m, ushort[] v, int part, bool bounds, int first) { Put(m, part, Array.ConvertAll(v, i => (int)i), bounds); }
    public static void Mesh_SetTriangles(Mesh m, int[] v, int part) { Put(m, part, v, true); }
    public static void Mesh_SetTriangles(Mesh m, int[] v, int part, bool bounds) { Put(m, part, v, bounds); }
    public static void Mesh_SetTriangles(Mesh m, List<int> v, int part) { Put(m, part, v.ToArray(), true); }
    public static void Mesh_SetTriangles(Mesh m, int[] v, int first, int count, int part, bool bounds, int start) { Put(m, part, v.Skip(first).Take(count).ToArray(), bounds); }
    public static void Mesh_RecalculateBounds(Mesh m) { Data(m).Bounded = true; }
    public static void Mesh_RecalculateUVDistributionMetrics(Mesh m, float smallest) { Set(m, "metrics", true); }
    /// <summary>Not Unity's numbers, but any change in the points, normals, places or faces changes them.</summary>
    public static void Mesh_RecalculateTangents(Mesh m)
    {
        MeshData data = Ready(m);
        int faces = data.Triangles.Sum(t => t.Length);
        data.Tangents = data.Vertices.Select((p, i) => new Vector4(p.x + (i < data.Uv.Length ? data.Uv[i].x : 0f), p.y + (i < data.Normals.Length ? data.Normals[i].y : 0f), faces, 1f)).ToArray();
    }
    public static Bounds Mesh_get_bounds(Mesh m)
    {
        if (Data(m).Box.HasValue) return Data(m).Box.Value;
        Vector3[] v = Data(m).Vertices;
        if (v.Length == 0) return new Bounds();
        Vector3 low = v[0], high = v[0];
        foreach (Vector3 p in v)
        {
            low = Vector3.Min(low, p);
            high = Vector3.Max(high, p);
        }
        return new Bounds((low + high) / 2f, high - low);
    }

    // The bundle that Eroge Weapon Pack loads
    public static string[] AssetBundle_GetAllAssetNames(AssetBundle b) { return Bundle.Keys.ToArray(); }
    public static T[] AssetBundle_LoadAllAssets<T>(AssetBundle b) where T : UObject { return Bundle.Values.OfType<T>().ToArray(); }
    public static T AssetBundle_LoadAsset<T>(AssetBundle b, string name) where T : UObject { return (T)(UObject)Bundle[name]; }
}
