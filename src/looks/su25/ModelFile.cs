using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Looks.Su25;

/// <summary>One shape: which part it belongs to, and whether it wears the skin or a paint of its own.</summary>
internal sealed class Model
{
    internal string Name, Part;
    internal bool Skin;
    internal Mesh Mesh;
}

/// <summary>The shapes of one file. They are read in the background and made one at a time, or all at once for an aircraft that can't wait.</summary>
internal sealed class ModelFile
{
    private readonly List<Model> made = new List<Model>();
    private readonly Task<Queue<(Model model, Shape shape)>> reading;

    internal ModelFile(string path) => reading = Task.Run(() => Read(Reader.Open(path)));

    internal List<Model> All
    {
        get
        {
            while (MakeNext()) { }
            return made;
        }
    }

    /// <summary>For the time while a mission loads.</summary>
    internal IEnumerable<bool> Steps()
    {
        while (!reading.IsCompleted) yield return false;
        while (MakeNext()) yield return true;
    }

    /// <summary>Makes one mesh. Returns false when all are there.</summary>
    private bool MakeNext()
    {
        Queue<(Model model, Shape shape)> left = reading.GetAwaiter().GetResult();
        if (left.Count == 0) return false;
        (Model model, Shape shape) = left.Dequeue();
        model.Mesh = shape.Fill(new Mesh { name = "Looks Su-25 " + model.Name });
        model.Mesh.UploadMeshData(true);
        made.Add(model);
        return true;
    }

    private static Queue<(Model, Shape)> Read(Reader file)
    {
        var all = new Queue<(Model, Shape)>();
        for (int left = file.Byte(); left > 0; left--)
        {
            var model = new Model { Name = file.Text(), Part = file.Text(), Skin = file.Byte() != 0 };
            Shape shape = Shape.ReadMixed(file, file.Short());
            shape.Corners = new[] { file.Corners() };
            all.Enqueue((model, shape));
        }
        file.End();
        return all;
    }
}
