using System;
using System.Collections.Generic;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// The outline of a breast of any size as lines, in body axes at 1.70 m. Plain numbers, no Unity types. The shape stands on the common chest wall, is as wide as
    /// the trunk, and holds exactly the volume it is named after: measured like an avatar, it gives its own size back.
    /// </summary>
    internal class GhostShape
    {
        const int NA = 45, NY = 53; const double A1 = 1.76, Y0 = -0.13, Y1 = 0.13;   // the grid the lines are cut from: angle from the middle outward, height from the tip
        const double Thin = 0.004;                                                   // the outline runs where the breast is this deep

        readonly double width; readonly double[] wall = new double[NA * NY], skin = new double[NA * NY];   // distances from the body's axis
        public readonly double tip;                                                  // how far the tip stands in front of the axis
        /// <summary>Lines on the left breast: x y z after each other. The right one is the mirror image. First the outline, then slices across, then slices from top to bottom.</summary>
        public readonly List<double[]> lines = new List<double[]>(); public int outline;

        static double Angle(int i) { return A1 * i / (NA - 1); }
        static double Height(int j) { return Y0 + (Y1 - Y0) * j / (NY - 1); }

        public GhostShape(double ml, double trunk)
        {
            double last = ChestShape.Sizes[ChestShape.Sizes.Length - 1], over = Math.Max(1, ml / last), flat = 0, round = 0, known = 0, wide = Math.Pow(over, 1 / 6.0);   // over: how many times bigger than the biggest known shape
            width = trunk; double shape, depth; ChestVolume.ShapeFor(Math.Min(ml, last), trunk, out shape, out depth); var b = new ChestShape.Breast(shape);
            for (int j = 0; j < NY; j++) for (int i = 0; i < NA; i++)
            {
                int c = j * NA + i; double w = ChestShape.WallRadius(Angle(i), Height(j)), d = Deep(b, Angle(i) / wide, Height(j) / wide) * depth; if (over > 1) { double e = Deep(b, Angle(i), Height(j)) * depth; known += w * e + e * e / 2; } wall[c] = w; skin[c] = w + d; flat += w * d; round += d * d / 2;
            }
            // Bigger than all known shapes: the biggest one, somewhat wider and higher. The depth is then set so that the volume fits the number
            double deeper = over > 1 ? (Math.Sqrt(flat * flat + 4 * round * known * over) - flat) / (2 * round) : 1; if (over > 1) for (int c = 0; c < skin.Length; c++) skin[c] = wall[c] + (skin[c] - wall[c]) * deeper;
            for (int c = 0; c < skin.Length; c++) tip = Math.Max(tip, skin[c] * Math.Cos(Angle(c % NA)));
            Outline(); outline = lines.Count; for (int j = 0; j < NY; j += 3) Slice(j, true); for (int i = 0; i < NA; i += 4) Slice(i, false);
        }
        static double Deep(ChestShape.Breast b, double angle, double y) { return Math.Max(0, b.Radius(angle, y) - ChestShape.WallRadius(angle, y)); }
        double Deep(int c) { return skin[c] - wall[c] - Thin; }
        double[] At(double i, double j)                                              // between grid points
        {
            int a = Math.Min(NA - 2, (int)i), h = Math.Min(NY - 2, (int)j); double u = i - a, v = j - h; int c = h * NA + a; double r = (skin[c] * (1 - u) + skin[c + 1] * u) * (1 - v) + (skin[c + NA] * (1 - u) + skin[c + NA + 1] * u) * v, t = A1 * i / (NA - 1);
            return new[] { r * Math.Sin(t) * width, Y0 + (Y1 - Y0) * j / (NY - 1), r * Math.Cos(t) };
        }

        /// <summary>One slice, only where there is breast.</summary>
        void Slice(int k, bool across)
        {
            int n = across ? NA : NY; Func<int, int> c = q => across ? k * NA + q : q * NA + k; Func<double, double[]> p = q => across ? At(q, k) : At(k, q); var l = new List<double>();
            for (int q = 0; q < n; q++)
            {
                double d = Deep(c(q)), e = q > 0 ? Deep(c(q - 1)) : d; if (q > 0 && d > 0 != e > 0) l.AddRange(p(q - 1 + e / (e - d))); if (d > 0) l.AddRange(p(q));
                if (d <= 0 || q == n - 1) { if (l.Count > 6) lines.Add(l.ToArray()); l.Clear(); }
            }
        }

        /// <summary>Follows the edge of the breast through the grid and joins the pieces to lines.</summary>
        void Outline()
        {
            var piece = new List<double[][]>();
            for (int j = 0; j < NY - 1; j++) for (int i = 0; i < NA - 1; i++)
            {
                int c = j * NA + i; double[] d = { Deep(c), Deep(c + 1), Deep(c + NA + 1), Deep(c + NA) }; var x = new List<double[]>();
                for (int e = 0; e < 4; e++) { double a = d[e], b = d[(e + 1) % 4]; if (a > 0 == b > 0) continue; double f = a / (a - b); x.Add(At(e == 0 ? i + f : e == 1 ? i + 1 : e == 2 ? i + 1 - f : i, e == 0 ? j : e == 1 ? j + f : e == 2 ? j + 1 : j + 1 - f)); }
                for (int q = 0; q + 1 < x.Count; q += 2) piece.Add(new[] { x[q], x[q + 1] });
            }
            Func<double[], double[], bool> same = (a, b) => Math.Abs(a[0] - b[0]) + Math.Abs(a[1] - b[1]) + Math.Abs(a[2] - b[2]) < 1e-7;
            while (piece.Count > 0)
            {
                var l = new LinkedList<double[]>(piece[0]); piece.RemoveAt(0); bool more = true;
                while (more) { more = false; for (int q = 0; q < piece.Count; q++) { double[] a = piece[q][0], b = piece[q][1], f = l.First.Value, e = l.Last.Value; if (same(a, e)) l.AddLast(b); else if (same(b, e)) l.AddLast(a); else if (same(a, f)) l.AddFirst(b); else if (same(b, f)) l.AddFirst(a); else continue; piece.RemoveAt(q); more = true; break; } }
                if (l.Count < 8) continue; var o = new List<double>(); foreach (var q in l) o.AddRange(q); lines.Add(o.ToArray());
            }
        }

        /// <summary>The same surface as triangles, for the check.</summary>
        public void Surface(out double[] p, out int[] t)
        {
            var q = new List<double>(); var f = new List<int>(); for (int j = 0; j < NY; j++) for (int i = 0; i < NA; i++) q.AddRange(At(i, j));
            for (int j = 0; j < NY - 1; j++) for (int i = 0; i < NA - 1; i++) { int c = j * NA + i; f.AddRange(new[] { c, c + 1, c + NA, c + 1, c + NA + 1, c + NA }); } p = q.ToArray(); t = f.ToArray();
        }
    }
}
