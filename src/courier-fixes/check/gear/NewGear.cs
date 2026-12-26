using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using CourierFixes;

/// <summary>Reads one of the model files the way PartModel does, without Unity.</summary>
internal sealed class ModelFile
{
    internal readonly Dictionary<string, float> Layout = new();
    internal readonly Dictionary<string, int> Triangles = new();
    internal string Problem;

    internal static ModelFile Read(string name)
    {
        var file = new ModelFile();
        using var plain = new MemoryStream();
        using (var gzip = new GZipStream(typeof(ModelFile).Assembly.GetManifestResourceStream(name)!, CompressionMode.Decompress)) gzip.CopyTo(plain);
        plain.Position = 0;
        using var reader = new BinaryReader(plain, Encoding.UTF8);
        if (Encoding.ASCII.GetString(reader.ReadBytes(5)) != "GEAR1") file.Problem = "(wrong kind of file)";
        for (int n = reader.ReadByte(); n > 0; n--) file.Layout.Add(reader.ReadString(), reader.ReadSingle());
        for (int n = reader.ReadByte(); n > 0; n--)
        {
            string mesh = reader.ReadString();
            int vertices = reader.ReadUInt16(), indices = reader.ReadInt32() + reader.ReadInt32();
            reader.ReadBytes(vertices * (12 + 3 + 4));
            for (int i = 0; i < indices; i++)
                if (reader.ReadUInt16() >= vertices) file.Problem = $"({mesh} points past its vertices)";
            file.Triangles.Add(mesh, indices / 3);
        }
        for (int texture = 0; texture < 3; texture++)
        {
            int block = reader.ReadByte() == 1 ? 8 : 16, size = reader.ReadUInt16(), bytes = reader.ReadInt32(), expected = 0;
            for (int w = size; w > 0; w /= 2) expected += Math.Max(1, w / 4) * Math.Max(1, w / 4) * block;
            if (bytes != expected) file.Problem = $"(texture {texture} has {bytes} bytes, not {expected})";
            reader.ReadBytes(bytes);
        }
        if (plain.Position != plain.Length) file.Problem = "(bytes left over)";
        return file;
    }
}

/// <summary>Compares GearPose with poses.txt: moment, group, part, then origin and the three axes.</summary>
internal static class PoseFile
{
    internal static (float Farthest, int Compared) Compare(GearPose pose)
    {
        var expected = new Dictionary<(string, string), List<Frame>>();
        using var reader = new StreamReader(typeof(PoseFile).Assembly.GetManifestResourceStream("poses.txt")!);
        while (reader.ReadLine() is { } line)
        {
            string[] words = line.Split(' ');
            var v = new float[12];
            for (int i = 0; i < 12; i++) v[i] = float.Parse(words[i + 3], CultureInfo.InvariantCulture);
            if (!expected.TryGetValue((words[0], words[1]), out List<Frame> list)) expected[(words[0], words[1])] = list = new List<Frame>();
            list.Add(new Frame { O = new Vector3(v[0], v[1], v[2]), X = new Vector3(v[3], v[4], v[5]), Y = new Vector3(v[6], v[7], v[8]), Z = new Vector3(v[9], v[10], v[11]) });
        }
        float farthest = 0f;
        int compared = 0;
        var frames = new List<Frame>();
        foreach (var ((moment, group), list) in expected)
        {
            float p = float.Parse(moment, CultureInfo.InvariantCulture);
            if (group == "nose") pose.Nose(p, .1f, 20f, frames);
            else if (group == "bogie") pose.Bogie(p, .1f, .05f, -.02f, frames);
            else pose.Doors(p, group == "outer", frames);
            if (frames.Count != list.Count) return (float.MaxValue, 0);
            for (int i = 0; i < list.Count; i++, compared++)
                foreach (float d in new[] { Vector3.Distance(frames[i].O, list[i].O), Vector3.Distance(frames[i].X, list[i].X), Vector3.Distance(frames[i].Y, list[i].Y), Vector3.Distance(frames[i].Z, list[i].Z) })
                    farthest = Math.Max(farthest, d);
        }
        return (farthest, compared);
    }
}
