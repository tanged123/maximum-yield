using System;
using System.Linq;
using UnityEngine;

namespace Looks.Models;

/// <summary>The new models of one mod, as model/looks.py writes them.</summary>
internal sealed class LooksFile
{
    internal sealed class Model
    {
        /// <summary>What it stands for: the old mesh's name, number of points and size.</summary>
        internal string Name;
        internal int OldPoints;
        internal Vector3 OldSize;

        /// <summary>The number of its sheet of paint. Below 0 it keeps the old material.</summary>
        internal int Sheet;
        internal Shape Shape;

        internal bool Fits(Vector3 size) => Near(size.x, OldSize.x) && Near(size.y, OldSize.y) && Near(size.z, OldSize.z);

        private static bool Near(float a, float b) => Math.Abs(a - b) <= .01f * Math.Max(Math.Abs(b), 1e-4f);

        /// <summary>No triangles: another model of this file shows this piece as well.</summary>
        internal bool Hidden => Shape.Corners.All(list => list.Length == 0);

        /// <summary>
        /// Some mods read a part's points in flight, such as the Dark Eagle's when its stages come apart, so ours stay readable where the old ones were.
        /// </summary>
        internal Mesh Build(bool readable)
        {
            Mesh mesh = Shape.Fill(new Mesh { name = Name, hideFlags = HideFlags.DontUnloadUnusedAsset });
            mesh.RecalculateUVDistributionMetrics();        // lets texture streaming judge how sharp the paint has to be
            mesh.UploadMeshData(!readable);
            return mesh;
        }
    }

    /// <summary>The pictures by their numbers.</summary>
    internal struct Paint
    {
        internal int Colour, Mask, Relief;

        /// <summary>The colour again, but white where the paint takes the aircraft's colour. Below 0 there is none.</summary>
        internal int Tinted;
    }

    internal string Name;
    internal Sheet[] Pictures;
    internal Paint[] Sheets;
    internal Model[] Models;

    internal static LooksFile Read(Reader file)
    {
        bool tinted = file.Kind("LOOK1", "LOOK2") == 1;     // the second kind has a fourth picture for each sheet
        var looks = new LooksFile { Name = file.Text(), Pictures = new Sheet[file.Byte()] };
        for (int i = 0; i < looks.Pictures.Length; i++)
        {
            bool opaque = file.Byte() != 0, linear = file.Byte() != 0;
            int width = file.Short(), height = file.Short();
            looks.Pictures[i] = new Sheet(opaque ? TextureFormat.DXT1 : TextureFormat.DXT5, linear, width, height, file.Stretch(file.Int()));
        }
        looks.Sheets = new Paint[file.Byte()];
        for (int i = 0; i < looks.Sheets.Length; i++) looks.Sheets[i] = new Paint { Colour = file.Byte(), Mask = file.Byte(), Relief = file.Byte(), Tinted = tinted ? file.Byte() : -1 };
        looks.Models = new Model[file.Short()];
        for (int i = 0; i < looks.Models.Length; i++) looks.Models[i] = ReadModel(file);
        file.End();
        return looks;
    }

    private static Model ReadModel(Reader file)
    {
        var model = new Model { Name = file.Text(), OldPoints = file.Int(), OldSize = file.One<Vector3>(), Sheet = (sbyte)file.Byte() };
        model.Shape = Shape.Read(file, file.Short());
        model.Shape.Corners = new ushort[file.Byte()][];
        for (int i = 0; i < model.Shape.Corners.Length; i++) model.Shape.Corners[i] = file.Corners();
        return model;
    }
}
