// The part of Unity that the KR-44's model needs, so that the mod builds it outside the game. Redirect.cs sends Unity's own methods
// here: Type_Method, with the object first.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using UnityEngine;
using UObject = UnityEngine.Object;

public sealed class Node
{
    public GameObject Object;
    public Transform Transform;
    public string Name;
    public Vector3 Position;
    public Node Parent;
    public List<Node> Children = new List<Node>();
    public List<Component> Components = new List<Component>();
}

public sealed class MeshData
{
    public Vector3[] Vertices = new Vector3[0], Normals = new Vector3[0];
    public Vector2[] Uv = new Vector2[0];
    public Vector4[] Tangents = new Vector4[0];
    public int[] Triangles = new int[0];
    public bool Readable = true;
}

public static class Fake
{
    private sealed class ByReference : IEqualityComparer<object>
    {
        bool IEqualityComparer<object>.Equals(object a, object b) { return ReferenceEquals(a, b); }
        public int GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
    }

    private static readonly Dictionary<object, Node> nodes = new Dictionary<object, Node>(new ByReference());
    private static readonly Dictionary<object, Dictionary<string, object>> values = new Dictionary<object, Dictionary<string, object>>(new ByReference());
    public static readonly HashSet<object> Destroyed = new HashSet<object>(new ByReference());

    public static T Get<T>(object o, string key)
    {
        Dictionary<string, object> of;
        object value;
        return values.TryGetValue(o, out of) && of.TryGetValue(key, out value) ? (T)value : default(T);
    }

    private static void Set(object o, string key, object value)
    {
        Dictionary<string, object> of;
        if (!values.TryGetValue(o, out of)) values[o] = of = new Dictionary<string, object>();
        of[key] = value;
    }

    public static T New<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }

    public static MeshData Data(Mesh m)
    {
        var data = Get<MeshData>(m, "data");
        if (data == null) Set(m, "data", data = new MeshData());
        return data;
    }

    private static IEnumerable<Node> Below(Node n) { return new[] { n }.Concat(n.Children.SelectMany(Below)); }

    // Objects
    public static string Object_get_name(UObject o) { Node n; return nodes.TryGetValue(o, out n) ? n.Name : Get<string>(o, "name") ?? ""; }
    public static void Object_set_name(UObject o, string value) { Node n; if (nodes.TryGetValue(o, out n)) n.Name = value; else Set(o, "name", value); }
    public static void Object_Destroy(UObject o) { Destroyed.Add(o); }
    public static void GameObject__ctor(GameObject g, string name)
    {
        var node = new Node { Object = g, Name = name, Transform = New<Transform>() };
        nodes[g] = nodes[node.Transform] = node;
    }
    public static Transform GameObject_get_transform(GameObject g) { return nodes[g].Transform; }
    public static T GameObject_AddComponent<T>(GameObject g) where T : Component
    {
        var added = New<T>();
        nodes[added] = nodes[g];
        nodes[g].Components.Add(added);
        return added;
    }
    public static Transform Component_get_transform(Component c) { return nodes[c].Transform; }
    public static GameObject Component_get_gameObject(Component c) { return nodes[c].Object; }
    public static T Component_GetComponent<T>(Component c) { return nodes[c].Components.OfType<T>().FirstOrDefault(); }
    public static T[] Component_GetComponentsInChildren<T>(Component c, bool all) { return Below(nodes[c]).SelectMany(n => n.Components).OfType<T>().ToArray(); }

    // Places. The model has no turned or scaled parts.
    public static Vector3 Transform_get_localPosition(Transform t) { return nodes[t].Position; }
    public static void Transform_set_localPosition(Transform t, Vector3 value) { nodes[t].Position = value; }
    public static void Transform_SetParent(Transform t, Transform parent, bool stay)
    {
        Node n = nodes[t];
        if (stay) n.Position += World(n.Parent) - World(nodes[parent]);
        if (n.Parent != null) n.Parent.Children.Remove(n);
        n.Parent = nodes[parent];
        n.Parent.Children.Add(n);
    }
    private static Vector3 World(Node n) { return n == null ? Vector3.zero : n.Position + World(n.Parent); }
    public static Transform Transform_Find(Transform t, string path)
    {
        Node n = nodes[t];
        foreach (string name in path.Split('/')) n = n == null ? null : n.Children.FirstOrDefault(c => c.Name == name);
        return n == null ? null : n.Transform;
    }

    // Looks
    public static Material Renderer_get_sharedMaterial(Renderer r) { return Get<Material>(r, "material"); }
    public static void Renderer_set_sharedMaterial(Renderer r, Material value) { Set(r, "material", value); }
    public static Mesh MeshFilter_get_sharedMesh(MeshFilter f) { return Get<Mesh>(f, "mesh"); }
    public static void MeshFilter_set_sharedMesh(MeshFilter f, Mesh value) { Set(f, "mesh", value); }
    public static Shader Shader_Find(string name) { return New<Shader>(); }
    public static bool Shader_get_isSupported(Shader s) { return true; }
    public static void Material__ctor(Material m, Shader s) { }
    public static void Material__ctor(Material m, Material like) { foreach (var kv in values[like]) Set(m, kv.Key, kv.Value); }
    public static bool Material_HasProperty(Material m, string name) { return true; }
    public static Texture Material_GetTexture(Material m, string name) { return Get<Texture>(m, name); }
    public static void Material_SetTexture(Material m, string name, Texture value) { Set(m, name, value); }
    public static void Material_SetFloat(Material m, string name, float value) { Set(m, name, value); }
    public static void Texture2D__ctor(Texture2D t, int width, int height, TextureFormat format, bool mips, bool linear)
    {
        Set(t, "size", width);
        Set(t, "format", format);
        Set(t, "linear", linear);
    }
    public static void Texture2D_LoadRawTextureData(Texture2D t, byte[] data) { Set(t, "bytes", data.Length); }
    public static void Texture2D_Apply(Texture2D t, bool mips, bool close) { }
    public static bool ImageConversion_LoadImage(Texture2D t, byte[] data, bool close) { return true; }

    // Shapes
    public static void Mesh_set_vertices(Mesh m, Vector3[] v) { Data(m).Vertices = v; }
    public static void Mesh_set_normals(Mesh m, Vector3[] v) { Data(m).Normals = v; }
    public static void Mesh_set_uv(Mesh m, Vector2[] v) { Data(m).Uv = v; }
    public static void Mesh_set_triangles(Mesh m, int[] v) { Data(m).Triangles = v; }
    public static Vector3[] Mesh_get_vertices(Mesh m) { return Data(m).Vertices; }
    public static Vector3[] Mesh_get_normals(Mesh m) { return Data(m).Normals; }
    public static Vector2[] Mesh_get_uv(Mesh m) { return Data(m).Uv; }
    public static Vector4[] Mesh_get_tangents(Mesh m) { return Data(m).Tangents; }
    public static int[] Mesh_get_triangles(Mesh m) { return Data(m).Triangles; }
    public static int Mesh_get_vertexCount(Mesh m) { return Data(m).Vertices.Length; }
    public static bool Mesh_get_isReadable(Mesh m) { return Data(m).Readable; }
    public static void Mesh_UploadMeshData(Mesh m, bool close) { Data(m).Readable = !close; }
    public static void Mesh_SetVertices(Mesh m, Vector3[] v) { Data(m).Vertices = v; }
    public static void Mesh_SetVertices(Mesh m, List<Vector3> v) { Data(m).Vertices = v.ToArray(); }
    public static void Mesh_SetNormals(Mesh m, Vector3[] v) { Data(m).Normals = v; }
    public static void Mesh_SetNormals(Mesh m, List<Vector3> v) { Data(m).Normals = v.ToArray(); }
    public static void Mesh_SetUVs(Mesh m, int channel, Vector2[] v) { Data(m).Uv = v; }
    public static void Mesh_SetUVs(Mesh m, int channel, List<Vector2> v) { Data(m).Uv = v.ToArray(); }
    public static void Mesh_SetTangents(Mesh m, List<Vector4> v) { Data(m).Tangents = v.ToArray(); }
    public static void Mesh_SetTriangles(Mesh m, ushort[] v, int part, bool bounds, int first) { Data(m).Triangles = v.Select(i => (int)i).ToArray(); }
    public static void Mesh_SetTriangles(Mesh m, List<int> v, int part) { Data(m).Triangles = v.ToArray(); }
    public static void Mesh_RecalculateTangents(Mesh m) { Data(m).Tangents = Data(m).Vertices.Select(_ => new Vector4(1f, 0f, 0f, 1f)).ToArray(); }
    public static Bounds Mesh_get_bounds(Mesh m)
    {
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
}
