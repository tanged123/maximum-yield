using UnityEngine;

namespace Looks.ErogeWeapons;

/// <summary>One weapon as model/make.py writes it: the points of each part, and three pictures.</summary>
internal sealed class WeaponFile
{
    internal sealed class NewPart
    {
        /// <summary>The part's place under the prefab, such as "TailAxis/Fin/Tail".</summary>
        internal string Path;
        internal Shape Shape;
    }

    internal NewPart[] Shapes;
    internal Sheet Colour, Mask, Relief;

    internal static WeaponFile Read(Reader file)
    {
        file.Kind("EWLK1");
        var weapon = new WeaponFile { Shapes = new NewPart[file.Byte()] };
        for (int i = 0; i < weapon.Shapes.Length; i++)
        {
            NewPart part = weapon.Shapes[i] = new NewPart { Path = file.Text(), Shape = Shape.Read(file, file.Short()) };
            part.Shape.Corners = new[] { file.Corners() };
        }
        weapon.Colour = ReadSheet(file, TextureFormat.DXT1, linear: false);
        weapon.Mask = ReadSheet(file, TextureFormat.DXT5, linear: true);
        weapon.Relief = ReadSheet(file, TextureFormat.DXT5, linear: true);
        file.End();
        return weapon;
    }

    private static Sheet ReadSheet(Reader file, TextureFormat format, bool linear)
    {
        int width = file.Short(), height = file.Short();
        return new Sheet(format, linear, width, height, file.Many<byte>(file.Int()));
    }
}
