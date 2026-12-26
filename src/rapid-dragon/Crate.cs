using UnityEngine;

namespace RapidDragon
{
    /// <summary>
    /// The box of a Rapid Dragon pallet, drawn by us from its description: missiles lie in closed cells on an airdrop platform, and
    /// the parachute is packed on the back wall. Metres. z points out of the open end, which looks at the cockpit in the bay
    /// and at the ground under the parachute. (0, 0, 0) is the middle of the box and, along z, the middle of the missiles.
    /// </summary>
    internal sealed class Crate
    {
        internal const float CellWidth = .84f, CellHeight = .68f;

        /// <summary>Where the walls of the box end. A missile reaches from -2.14 to 2.14.</summary>
        internal const float Back = -2.17f, Mouth = 2.28f;

        /// <summary>The platform and the packed parachute stick out behind the back wall.</summary>
        internal const float Rear = -2.42f, Front = 2.32f;

        /// <summary>Where the straps to the parachute are tied, and their length.</summary>
        internal const float Tie = -2.2f, Riser = 2.78f;

        private const float Wall = .04f, Platform = .1f;

        /// <summary>The lid is a hollow deck for the control units. A missile's tail fin in the top cell reaches into it.</summary>
        private const float Lid = .18f;

        internal readonly int Columns, Rows;

        internal Crate(int columns, int rows)
        {
            Columns = columns;
            Rows = rows;
        }

        internal int Missiles => Columns * Rows;
        internal float Width => Columns * CellWidth + 2f * Wall;
        internal float Height => Rows * CellHeight + Platform + Lid;

        /// <summary>The middle of a missile's body in its cell. The bottom row leaves first, from left to right.</summary>
        internal Vector3 Seat(int missile) => new Vector3(
            (missile % Columns - (Columns - 1) * .5f) * CellWidth,
            Shelf(missile / Columns) + CellHeight * .5f - .06f, 0f);

        private float Shelf(int row) => -Height * .5f + Platform + row * CellHeight;

        internal Shape Box()
        {
            var s = new Shape();
            float w = Width, h = Height, side = w * .5f, floor = Shelf(0), lid = Shelf(Rows), top = h * .5f;
            float middle = (Back + Mouth) * .5f, length = Mouth - Back, high = top - floor, centre = (top + floor) * .5f;

            // The airdrop platform: a slab with rails, lashing rings and cross beams.
            s.Block(Paint.Metal, 0f, -top + .05f, (Rear + Front) * .5f, w + .1f, .07f, Front - Rear);
            foreach (float sign in new[] { -1f, 1f })
            {
                s.Block(Paint.Frame, sign * (side + .06f), -top + Platform * .5f, (Rear + Front) * .5f, .06f, Platform, Front - Rear);
                for (int i = 0; i < 9; i++) s.Block(Paint.Yellow, sign * (side + .095f), -top + .055f, -2.1f + i * .525f, .015f, .05f, .09f);
            }
            for (int i = 0; i < 7; i++) s.Block(Paint.Frame, 0f, -top + .01f, -2.2f + i * .72f, w, .02f, .12f);

            // Walls, shelves and dividers.
            foreach (float sign in new[] { -1f, 1f })
            {
                s.Block(Paint.Panel, sign * (side - .01f), centre, middle, .02f, high, length);
                s.Block(Paint.Inside, sign * (side - .03f), centre, middle, .02f, high - .02f, length - .02f);
            }
            s.Block(Paint.Panel, 0f, top - .01f, middle, w - .04f, .02f, length);
            s.Block(Paint.Panel, 0f, centre, Back + .01f, w - .04f, high - .02f, .02f);
            for (int row = 0; row <= Rows; row++) s.Block(Paint.Inside, 0f, Shelf(row), middle, w - .08f, .025f, length - .04f);
            for (int column = 1; column < Columns; column++)
                s.Block(Paint.Inside, (column - Columns * .5f) * CellWidth, (floor + lid) * .5f, middle, .03f, lid - floor, length - .04f);

            // The open end: a frame round every cell, and the front of the deck with its hatches.
            for (int row = 0; row <= Rows; row++) s.Block(Paint.Frame, 0f, Shelf(row), Mouth - .02f, w, .06f, .06f);
            for (int column = 0; column <= Columns; column++)
                s.Block(Paint.Frame, (column - Columns * .5f) * CellWidth, (floor + lid) * .5f, Mouth - .02f, .07f, lid - floor, .062f);
            s.Block(Paint.Panel, 0f, (lid + top) * .5f, Mouth - .02f, w - .04f, Lid, .04f);
            for (int column = 0; column < Columns; column++)
                s.Block(Paint.Control, (column - (Columns - 1) * .5f) * CellWidth, (lid + top) * .5f + .01f, Mouth + .005f, .5f, .09f, .02f);
            foreach (float sign in new[] { -1f, 1f })
                for (int i = 0; i < 6; i++)
                    s.Block(i % 2 == 0 ? Paint.Yellow : Paint.Black, sign * (side - .02f), floor + .09f + i * .12f, Mouth + .013f, .05f, .12f, .008f);

            // Posts, girders and diagonal braces on the outside.
            float[] posts = { Back + .05f, -1.17f, 1.17f, Mouth - .06f };
            foreach (float sign in new[] { -1f, 1f })
            {
                Vector3 outward = new Vector3(sign, 0f, 0f);
                float face = sign * (side + .02f);
                foreach (float z in posts) s.Block(Paint.Frame, face, centre, z, .05f, high, .09f);
                for (int row = 0; row <= Rows; row++) s.Block(Paint.Frame, sign * (side + .012f), Shelf(row) + (row == 0 ? .04f : 0f), middle, .036f, .06f, length);
                s.Block(Paint.Frame, sign * (side - .02f), top + .005f, middle, .09f, .05f, length);
                for (int row = 0; row < Rows; row++)
                {
                    float low = Shelf(row) + .07f, up = Shelf(row + 1) - .04f;
                    s.Bar(Paint.Frame, new Vector3(sign * (side + .008f), low, posts[0] + .05f), new Vector3(sign * (side + .008f), up, posts[1] - .05f), outward, .02f, .045f);
                    s.Bar(Paint.Frame, new Vector3(sign * (side + .008f), up, posts[2] + .05f), new Vector3(sign * (side + .008f), low, posts[3] - .05f), outward, .02f, .045f);
                }
                Letters.Write(s, "RAPID DRAGON", new Vector3(sign * (side + .004f), Shelf(Rows - 1) + CellHeight * .5f, 0f), new Vector3(0f, 0f, sign), outward, .17f);
            }
            foreach (float z in posts) s.Block(Paint.Frame, 0f, top + .012f, z, w, .045f, .08f);

            // On the deck: a control unit over each column, with its cable to the back wall.
            for (int column = 0; column < Columns; column++)
            {
                float x = (column - (Columns - 1) * .5f) * CellWidth;
                s.Block(Paint.Control, x, top + .035f, .55f, .42f, .07f, .5f);
                s.Block(Paint.Black, x, top + .072f, .55f, .3f, .012f, .06f);
                s.Block(Paint.Black, x, top + .014f, (Back - .3f + .6f) * .5f, .035f, .028f, .3f - Back);
            }

            // Webbing round the whole load, with a ratchet on each side.
            foreach (float z in new[] { -1.62f, -1.02f, 1.02f, 1.65f })
            {
                s.Block(Paint.Strap, 0f, top + .037f, z, w + .1f, .012f, .07f);
                foreach (float sign in new[] { -1f, 1f })
                {
                    s.Block(Paint.Strap, sign * (side + .05f), .03f, z, .012f, h - .02f, .07f);
                    s.Block(Paint.Metal, sign * (side + .062f), floor + .3f, z, .03f, .14f, .085f);
                }
            }

            // The back wall: the packed parachute in its harness, a frame and the tie plates of the straps.
            float pack = Mathf.Min(1.15f, high - .36f);
            foreach (float x in new[] { -.46f, .46f })
            {
                s.Block(Paint.Chute, x, centre, Back - .1f, .84f, pack, .2f);
                s.Block(Paint.Chute, x, centre, Back - .115f, .7f, pack - .14f, .23f);
                foreach (float y in new[] { -.3f, 0f, .3f }) s.Block(Paint.Strap, x, centre + y * pack, Back - .12f, .86f, .06f, .236f);
                s.Block(Paint.Black, x, centre, Back - .12f, .06f, pack + .02f, .24f);
            }
            foreach (float sign in new[] { -1f, 1f })
            {
                s.Block(Paint.Frame, sign * (side - .05f), centre, Back - .015f, .1f, high, .05f);
                s.Block(Paint.Frame, 0f, centre + sign * (high * .5f - .05f), Back - .015f, w, .1f, .05f);
                foreach (float y in new[] { -1f, 1f }) s.Block(Paint.Yellow, sign * (side - .09f), centre + y * (high * .5f - .09f), Back - .04f, .14f, .14f, .02f);
            }
            return s;
        }

        /// <summary>The four straps to the parachute, from the tie plates to one point. (0, 0, 0) is where they are tied.</summary>
        internal Shape Straps()
        {
            var s = new Shape();
            float high = Height - Platform, centre = Platform * .5f;
            foreach (float x in new[] { -1f, 1f })
                foreach (float y in new[] { -1f, 1f })
                    s.Bar(Paint.Strap, new Vector3(x * (Width * .5f - .09f), centre + y * (high * .5f - .09f), 0f), new Vector3(x * .04f, y * .04f, -Riser), Vector3.up, .05f, .02f);
            s.Block(Paint.Metal, 0f, 0f, -Riser, .16f, .16f, .05f);
            return s;
        }

        /// <summary>The plate that joins the straps to the parachute's lines.</summary>
        internal static Shape Yoke()
        {
            var s = new Shape();
            s.Block(Paint.Metal, 0f, 0f, 0f, .4f, .05f, .02f);
            s.Block(Paint.Metal, 0f, 0f, 0f, .05f, .4f, .02f);
            return s;
        }
    }
}
