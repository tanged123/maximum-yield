using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace UndertowModels;

/// <summary>Hands Undertow our own .utrefit file in place of one of its own, and keeps the paint that belongs to it.</summary>
internal static class ShapeFile
{
    /// <summary>True if there is a model of ours for this file. Its paint is then in <paramref name="paint"/>, by the key of the unit.</summary>
    internal static bool Swap(MethodInfo parse, string folder, string path, Dictionary<string, ModelFile> paint, ref object shape)
    {
        string name = Path.GetFileName(path), ours = Path.Combine(folder, name), sheets = Path.ChangeExtension(ours, ".bin");
        if (!File.Exists(ours) || !File.Exists(sheets)) return false;
        string key = "UT_" + Path.GetFileNameWithoutExtension(name);
        try
        {
            using FileStream paintFile = File.OpenRead(sheets), file = File.OpenRead(ours);
            ModelFile read = ModelFile.Read(paintFile);
            shape = parse.Invoke(null, new object[] { file });
            paint[key] = read;                                                  // only with the shape it belongs to
            return true;
        }
        catch (Exception e)
        {
            paint.Remove(key);
            Plugin.Once($"{key} keeps Undertow's model: {e}");
            return false;
        }
    }
}
