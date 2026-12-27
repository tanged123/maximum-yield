using System;

namespace Peregrine;

/// <summary>
/// Shows the scramjets' flame as a solid body of light. The body is cut into thin sheets in three directions (see model/flame.py).
/// Seen from any side, the light along a line of sight is the sum over the sheets it passes, times the distance between them. So each
/// stack is shown the more, the more squarely it faces the eye and the closer its sheets lie, as single sheets show as stripes otherwise.
/// The three shares always make up the whole.
/// </summary>
internal sealed class FlameSheets
{
    private const int Sharpness = 4;
    /// <summary>So that a sheet seen on edge doesn't become infinitely bright. Such a sheet has almost no share anyway.</summary>
    private const float LeastFacing = .08f;

    private readonly Shapes.FlameData data;
    private readonly float[] gaps = new float[3];

    /// <summary>Corners: four for each sheet, clockwise.</summary>
    internal int Corners => data.Sheets.Length * 4;

    internal FlameSheets(Shapes.FlameData data)
    {
        this.data = data;
        for (int axis = 0; axis < 3; axis++) gaps[axis] = (data.High[axis] - data.Low[axis]) / data.Counts[axis];
    }

    /// <summary>
    /// The sheets' corners (x, y, z) relative to the middle of the slot, and where they are in the picture's first moment. The others
    /// are 1/<see cref="Shapes.FlameData.Frames"/> of the picture further right each.
    /// </summary>
    internal void Build(float[] places, float[] picture)
    {
        for (int i = 0; i < data.Sheets.Length; i++)
        {
            Shapes.FlameSheet sheet = data.Sheets[i];
            // Across and up in the picture: z and y for sheets along the flow, z and x for lying ones, x and y for those across it.
            int right = sheet.Axis == 2 ? 0 : 2, up = sheet.Axis == 1 ? 0 : 1;
            for (int corner = 0; corner < 4; corner++)
            {
                bool far = corner >= 2, high = corner == 1 || corner == 2;
                int at = (i * 4 + corner) * 3;
                places[at + sheet.Axis] = sheet.Place;
                places[at + right] = far ? data.High[right] : data.Low[right];
                places[at + up] = high ? data.High[up] : data.Low[up];
                picture[(i * 4 + corner) * 2] = (sheet.Column + (far ? sheet.Width : 0)) / (float)data.Side;
                picture[(i * 4 + corner) * 2 + 1] = (sheet.Row + (high ? sheet.Height : 0)) / (float)data.Side;
            }
        }
    }

    /// <summary>
    /// How brightly each corner of <see cref="Build"/> is shown to an eye at this place, relative to the middle of the slot. 1 stands
    /// for the light of one metre of flame.
    /// </summary>
    /// <param name="length">How far the flame is drawn out, 0 to 1.</param>
    internal void Weigh(float[] places, float eyeX, float eyeY, float eyeZ, float length, float[] weights)
    {
        for (int corner = 0; corner < weights.Length; corner++)
        {
            float x = eyeX - places[corner * 3], y = eyeY - places[corner * 3 + 1], z = eyeZ - places[corner * 3 + 2] * length;
            float distance = (float)Math.Sqrt(x * x + y * y + z * z) + 1e-6f;
            int axis = data.Sheets[corner / 4].Axis;
            float fx = Facing(x, distance), fy = Facing(y, distance), fz = Facing(z, distance);
            float facing = axis == 0 ? fx : axis == 1 ? fy : fz;
            float px = Power(fx / gaps[0]), py = Power(fy / gaps[1]), pz = Power(fz / gaps[2]);
            float share = (axis == 0 ? px : axis == 1 ? py : pz) / (px + py + pz);
            weights[corner] = share * gaps[axis] / Math.Max(facing, LeastFacing);
        }
    }

    private static float Facing(float along, float distance) => Math.Abs(along) / distance;

    private static float Power(float of)
    {
        float result = of;
        for (int i = 1; i < Sharpness; i++) result *= of;
        return result;
    }
}
