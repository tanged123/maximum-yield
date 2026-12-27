using System;

namespace Peregrine;

/// <summary>
/// Enlarges the Huntsman's own inlets and exhausts in place. Its surfaces are pulled a little apart around both, and nothing is laid
/// over them, so every edge and seam stays the author's. The exhausts grow by about a fifth in width and a quarter in height, the
/// inlets by a fifth in width. Away from them nothing moves.
/// </summary>
internal static class Warp
{
    // The exhaust is slanted. These are the middle of its rear edge, seen from above, the direction along that edge and the one inwards.
    private const double MiddleX = 2.2, MiddleZ = -7.86, AlongX = .850, AlongZ = .527, InX = -.527, InZ = .850;
    private const double ExhaustWider = .20, ExhaustDeeper = .30, ExhaustHigher = .26, InletWider = .20, InletLower = .07;
    private const double Step = 1e-3;

    /// <summary>Whether any of it can move there.</summary>
    internal static bool Near(double x, double z) => Math.Abs(x) < 4.6 && (z < -4.4 || (z > -1 && z < 4.4));

    /// <summary>Moves a point, given in the aircraft's axes.</summary>
    internal static void Move(ref double x, ref double y, ref double z)
    {
        double side = x < 0 ? -1 : 1, px = x * side, py = y, pz = z;
        double along = (px - MiddleX) * AlongX + (pz - MiddleZ) * AlongZ, inwards = (px - MiddleX) * InX + (pz - MiddleZ) * InZ;
        double exhaust = Smooth((px + .02) / 1.20) * Smooth((1.78 - along) / .58) * Smooth((along + 2.15) / .80)
            * Smooth((2.9 - inwards) / 1.5) * Smooth((inwards + .42) / .40) * Smooth((py + .50) / .42);
        double wider = (along - .62) * ExhaustWider * exhaust, deeper = Math.Max(inwards, 0) * ExhaustDeeper * exhaust;
        double inlet = Smooth((pz + .85) / 1.9) * Smooth((4.3 - pz) / 1.3) * Smooth((px - .35) / .65) * Smooth((.22 - py) / .42) * Smooth((4.6 - px) / .9);
        x = side * (px + wider * AlongX + deeper * InX + (px - 1.62) * InletWider * inlet);
        y = py + Math.Max(py - .21, 0) * ExhaustHigher * exhaust + Math.Min(py + .22, 0) * InletLower * inlet;
        z = pz + wider * AlongZ + deeper * InZ;
    }

    /// <summary>Turns a normal the way the surface at that point (before it moved) turns.</summary>
    internal static void Turn(double x, double y, double z, ref double nx, ref double ny, ref double nz)
    {
        // How the moved point changes with x, y and z: one row for each.
        Slope(x + Step, y, z, x - Step, y, z, out double xx, out double xy, out double xz);
        Slope(x, y + Step, z, x, y - Step, z, out double yx, out double yy, out double yz);
        Slope(x, y, z + Step, x, y, z - Step, out double zx, out double zy, out double zz);
        // Normals turn with the cofactors of that matrix.
        double ax = yy * zz - yz * zy, ay = yz * zx - yx * zz, az = yx * zy - yy * zx;
        if (Math.Abs(xx * ax + xy * ay + xz * az) < .05) return;
        double bx = zy * xz - zz * xy, by = zz * xx - zx * xz, bz = zx * xy - zy * xx;
        double cx = xy * yz - xz * yy, cy = xz * yx - xx * yz, cz = xx * yy - xy * yx;
        double tx = ax * nx + bx * ny + cx * nz, ty = ay * nx + by * ny + cy * nz, tz = az * nx + bz * ny + cz * nz;
        double length = Math.Sqrt(tx * tx + ty * ty + tz * tz);
        if (length < 1e-9) return;
        nx = tx / length;
        ny = ty / length;
        nz = tz / length;
    }

    private static void Slope(double x, double y, double z, double fromX, double fromY, double fromZ, out double dx, out double dy, out double dz)
    {
        Move(ref x, ref y, ref z);
        Move(ref fromX, ref fromY, ref fromZ);
        dx = (x - fromX) / (2 * Step);
        dy = (y - fromY) / (2 * Step);
        dz = (z - fromZ) / (2 * Step);
    }

    private static double Smooth(double t)
    {
        t = t < 0 ? 0 : t > 1 ? 1 : t;
        return t * t * (3 - 2 * t);
    }
}
