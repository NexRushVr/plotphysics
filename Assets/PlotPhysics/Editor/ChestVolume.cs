using System;
using System.Collections.Generic;

namespace NexRush.PlotPhysics
{
    /// <summary>A body as plain numbers. x = the body's left (0 = middle), y = up, z = forward, metres on a body scaled to 1.70 m, in the rest pose.</summary>
    internal class ChestBody
    {
        public double[] p;                                                           // x y z per point
        public double[] still;                                                       // the same points with every slider at 0. Null when no slider is set
        public int[] t;                                                              // three points per triangle
        public float[] left, right, torso;                                           // per point: how much it follows the left and right breast bones, and the trunk (breasts included)
        public byte[] limbs;                                                         // per point: which part of the body it follows, one bit each
        public const byte Hand = 1, Arm = 2, Leg = 4, Foot = 8, Neck = 16, Hips = 32;
    }

    /// <summary>One side, millilitres on a body scaled to 1.70 m.</summary>
    internal class ChestSide
    {
        public double ml, low, high;                                                 // low and high: the wall 8 mm further out and further in
        public double covered;                                                       // share of the breast area where there is skin
        public double hidden, clothedMl;                                             // share of it where something else lies on top, and the volume measured on the outside of that
        public double[] tip;                                                         // the point furthest forward
    }

    /// <summary>What the mesh says, before any words are made of it.</summary>
    internal class ChestReading
    {
        public string refused;                                                       // a code, or null
        public ChestSide left, right;
        public double sliders;                                                       // how much of the size (mean of both sides) comes from the body's sliders
        public double trunk;                                                         // width of the trunk, 1 = the reference torso
        public double tipY, axis;                                                    // first place of the wall: height of the tips (y), axis of the torso a fixed distance in front of the back (z)
        public double shift, tilt;                                                   // how far (m) and how much (m per m) it was then moved and tilted to meet the skin around the breasts
        public double ring, met;                                                     // how well they meet: distance (rms, m), and the share of that skin that lies on the wall
        public bool Unclear { get { return met < 0.6; } }                            // the skin does not show where the chest is
        public bool[] skin;                                                          // which points are skin
        public bool unsureSkin;                                                      // nothing shows that this is the body and not a garment
    }

    /// <summary>
    /// Volume between the skin and the chest wall behind it, seen from the front on a 2 mm grid. The wall has one common shape, is made as wide as the trunk and
    /// is moved and tilted until it meets the skin above, below and between the breasts. The result is corrected with the same measurement on nine shapes of
    /// known volume.
    /// </summary>
    internal static class ChestVolume
    {
        const double G = 0.002, X0 = 0.004, Y0 = -0.10; const int NX = 83, NY = 110;  // the grid: x outward from the middle, y from the tip
        const double Doubt = 0.008;                                                  // how well the place of the wall is known. Gives the low and the high value
        const double Edge = 0.16;                                                    // nothing beyond this distance from the middle counts (times the trunk's width)

        // What the nine known shapes measure before the correction.
        static readonly double[] Raw = { 115.2, 238.3, 380.9, 504.6, 665.1, 792.1, 939.5, 1096.1, 1269.7 };
        static readonly double[] RawGhost = { 135.6, 232.6, 333.4, 436.2, 577.2, 697.3, 830.0, 975.3, 1133.7 };   // the same for the ghost, which stands on the wall itself

        /// <summary>The other way round: what a breast of this size measures before the correction.</summary>
        static double Uncorrect(double ml, double[] table)
        {
            var s = ChestShape.Sizes; int n = s.Length, i = 0; if (ml <= s[0]) return ml * table[0] / s[0]; if (ml >= s[n - 1]) return ml * table[n - 1] / s[n - 1];
            while (ml > s[i + 1]) i++; return table[i] + (table[i + 1] - table[i]) * (ml - s[i]) / (s[i + 1] - s[i]);
        }
        static double Correct(double raw, double[] table)
        {
            var s = ChestShape.Sizes; int n = s.Length, i = 0; if (raw <= table[0]) return Math.Max(0, raw) * s[0] / table[0]; if (raw >= table[n - 1]) return raw * s[n - 1] / table[n - 1];
            while (raw > table[i + 1]) i++; return s[i] + (s[i + 1] - s[i]) * (raw - table[i]) / (table[i + 1] - table[i]);
        }

        /// <summary>
        /// The size of the body as it stands. If sliders are set, the body is read with all of them at 0 and the volume they add is counted from the skin itself: a chest
        /// that sliders make big reaches past the grid and covers the skin the wall is fitted to, and would read up to a third too small.
        /// </summary>
        public static ChestReading Read(ChestBody b)
        {
            var now = One(b); if (b.still == null || now.refused != null) return now; bool chest = false;
            for (int i = 0; i < b.p.Length && !chest; i++) chest = b.torso[i / 3] > 0 && Math.Abs(b.p[i] - b.still[i]) > 1e-6; if (!chest) return now;   // a face slider changes nothing here
            var r = One(new ChestBody { p = b.still, t = b.t, left = b.left, right = b.right, torso = b.torso, limbs = b.limbs }); if (r.refused != null) return now;
            for (int k = 0; k < 2; k++)
            {
                ChestSide s = k == 0 ? r.left : r.right, seen = k == 0 ? now.left : now.right; double add = Swept(b, r.skin, k == 0 ? b.left : b.right, k == 0 ? 1 : -1); r.sliders += add / 2;
                s.ml += add; s.low += add; s.high += add; s.clothedMl = seen.clothedMl + s.ml - seen.ml; s.hidden = seen.hidden; s.covered = seen.covered; s.tip = seen.tip;   // what lies on top is taken as it looks now
            }
            r.shift += r.tilt * (now.tipY - r.tipY); r.tipY = now.tipY; return r;    // the wall of the body without sliders, given at the height where the tips are now
        }

        const double Near = 0.03;                                                    // sliders count in full up to this far from the breast and fade out over the same distance again
        /// <summary>Millilitres that the sliders add to one side: what the skin around the breast sweeps on its way from slider 0 to now. Below 0 if they make it smaller.</summary>
        internal static double Swept(ChestBody b, bool[] skin, float[] w, int side)
        {
            double[] a = b.still, p = b.p; int n = w.Length; var own = new List<int>(); double oy = 0, oz = 0; double[] lo = { 9, 9, 9 }, hi = { -9, -9, -9 };
            for (int i = 0; i < n; i++) if (skin[i] && w[i] > 0.05f && a[3 * i] * side > -0.01) { own.Add(i); oy += a[3 * i + 1]; oz += a[3 * i + 2]; for (int e = 0; e < 3; e++) { lo[e] = Math.Min(lo[e], a[3 * i + e]); hi[e] = Math.Max(hi[e], a[3 * i + e]); } }
            if (own.Count == 0) return 0; oy /= own.Count; oz /= own.Count;          // seen from the middle plane, so the open edge there adds nothing

            // the breast's own points in boxes, to find the nearest one quickly
            const double Box = 0.02; int[] size = new int[3]; for (int e = 0; e < 3; e++) size[e] = (int)((hi[e] - lo[e]) / Box) + 1; var box = new List<int>[size[0] * size[1] * size[2]];
            Func<int, int, int> at = (i, e) => (int)Math.Floor((a[3 * i + e] - lo[e]) / Box); foreach (int i in own) { int c = (at(i, 2) * size[1] + at(i, 1)) * size[0] + at(i, 0); (box[c] ?? (box[c] = new List<int>())).Add(i); }
            var round = new List<int[]>(); for (int x = -3; x <= 3; x++) for (int y = -3; y <= 3; y++) for (int z = -3; z <= 3; z++) round.Add(new[] { x, y, z }); round.Sort((u, v) => (u[0] * u[0] + u[1] * u[1] + u[2] * u[2]).CompareTo(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]));

            var q = (double[])a.Clone(); var moved = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (!skin[i] || a[3 * i] * side <= -Near || Math.Abs(p[3 * i] - a[3 * i]) + Math.Abs(p[3 * i + 1] - a[3 * i + 1]) + Math.Abs(p[3 * i + 2] - a[3 * i + 2]) < 1e-9) continue;
                bool far = false; for (int e = 0; e < 3; e++) far |= a[3 * i + e] < lo[e] - 2 * Near || a[3 * i + e] > hi[e] + 2 * Near; if (far) continue; double d = 4 * Near * Near; int cx = at(i, 0), cy = at(i, 1), cz = at(i, 2);
                foreach (var g in round)
                {
                    int x = cx + g[0], y = cy + g[1], z = cz + g[2]; if (x < 0 || y < 0 || z < 0 || x >= size[0] || y >= size[1] || z >= size[2]) continue; var l = box[(z * size[1] + y) * size[0] + x]; if (l == null) continue;
                    foreach (int j in l) { double dx = a[3 * i] - a[3 * j], dy = a[3 * i + 1] - a[3 * j + 1], dz = a[3 * i + 2] - a[3 * j + 2], dd = dx * dx + dy * dy + dz * dz; if (dd < d) d = dd; } if (d <= Near * Near) break;
                }
                double m = Math.Min(1, 2 - Math.Sqrt(d) / Near); if (m <= 0) continue; moved[i] = true; for (int e = 0; e < 3; e++) q[3 * i + e] += (p[3 * i + e] - a[3 * i + e]) * m;
            }
            double sum = 0, all = 0;
            for (int k = 0; k < b.t.Length; k += 3)
            {
                int i = b.t[k], j = b.t[k + 1], h = b.t[k + 2]; if (!skin[i]) continue; double was = Six(a, i, j, h, oy, oz); all += was;
                if ((moved[i] || moved[j] || moved[h]) && (a[3 * i] + a[3 * j] + a[3 * h]) * side > 0) sum += Six(q, i, j, h, oy, oz) - was;
            }
            return 1e6 / 6 * (all < 0 ? -sum : sum);                                 // all: the whole skin, says which way round its triangles are
        }
        /// <summary>Six times the volume between a triangle and a point on the middle plane.</summary>
        static double Six(double[] p, int i, int j, int k, double oy, double oz)
        {
            double ax = p[3 * i], ay = p[3 * i + 1] - oy, az = p[3 * i + 2] - oz, bx = p[3 * j], by = p[3 * j + 1] - oy, bz = p[3 * j + 2] - oz, cx = p[3 * k], cy = p[3 * k + 1] - oy, cz = p[3 * k + 2] - oz;
            return ax * (by * cz - bz * cy) + ay * (bz * cx - bx * cz) + az * (bx * cy - by * cx);
        }

        /// <summary>Reads the points as they are.</summary>
        static ChestReading One(ChestBody b)
        {
            var r = new ChestReading(); int n = b.left.Length; var piece = Pieces(b); var skin = r.skin = Skin(b, piece, r); if (skin == null) return r;
            int[] tip = { Top(b, skin, b.left), Top(b, skin, b.right) };
            double ty = (b.p[3 * tip[0] + 1] + b.p[3 * tip[1] + 1]) / 2, back = 9;
            for (int i = 0; i < n; i++) if (skin[i] && b.torso[i] > 0.9f && Math.Abs(b.p[3 * i + 1] - ty) < 0.02 && Math.Abs(b.p[3 * i]) < 0.2) back = Math.Min(back, b.p[3 * i + 2]);
            r.trunk = Width(b, skin, ty - 0.115) / ChestShape.Trunk; if (back > 8 || r.trunk < 0.3) { r.refused = "skin_missing"; return r; }
            r.axis = back + ChestShape.Back; r.tipY = ty;

            var z = new double[2][]; var top = new double[2][]; var wall = Wall(r.trunk); var s = new ChestSide[2];
            for (int k = 0; k < 2; k++)
            {
                z[k] = Empty(); top[k] = Empty(); s[k] = new ChestSide { tip = new[] { b.p[3 * tip[k]], b.p[3 * tip[k] + 1], b.p[3 * tip[k] + 2] } };
                for (int t = 0; t < b.t.Length; t += 3) if (b.torso[b.t[t]] >= 0.5f && b.torso[b.t[t + 1]] >= 0.5f && b.torso[b.t[t + 2]] >= 0.5f) Draw(skin[b.t[t]] ? z[k] : top[k], b.p, b.t, t, k == 0 ? 1 : -1, s[k].tip[1], r.axis);
                s[k].covered = Covered(z[k], r.trunk); if (Dump != null) Dump(k, z[k]);
            }
            r.left = s[0]; r.right = s[1]; bool whole = Math.Min(s[0].covered, s[1].covered) >= 0.9;
            if (!whole) r.refused = "skin_missing";                                  // still go on: the outside of the clothes is a starting point for matching by eye
            Fit(z, wall, r);
            for (int k = 0; k < 2; k++)
            {
                int over = 0, all = 0; for (int c = 0; c < NX * NY; c++) if (Inside(c, r.trunk)) { bool has = !double.IsNaN(z[k][c]); if (has) all++; if (top[k][c] > z[k][c] + 0.0005) over++; else if (has) top[k][c] = z[k][c]; }
                s[k].hidden = (double)over / Math.Max(1, all); s[k].clothedMl = Correct(Sum(top[k], wall, r.trunk, r.shift, r.tilt), Raw); if (!whole) continue;
                s[k].high = Correct(Sum(z[k], wall, r.trunk, r.shift - Doubt, r.tilt), Raw); s[k].ml = Correct(Sum(z[k], wall, r.trunk, r.shift, r.tilt), Raw); s[k].low = Correct(Sum(z[k], wall, r.trunk, r.shift + Doubt, r.tilt), Raw);
            }
            return r;
        }
        public static Action<int, double[]> Dump;

        /// <summary>Which points hang together. Points at the same place count as one, so seams, split materials and a body cut into several meshes do not matter.</summary>
        static int[] Pieces(ChestBody b)
        {
            int n = b.left.Length; var up = new int[n]; for (int i = 0; i < n; i++) up[i] = i;
            var at = new Dictionary<long, int>(n); const double q = 1e5;             // 0.01 mm
            for (int i = 0; i < n; i++)
            {
                long k = ((long)Math.Round(b.p[3 * i] * q) & 0x1FFFFF) << 42 | ((long)Math.Round(b.p[3 * i + 1] * q) & 0x1FFFFF) << 21 | ((long)Math.Round(b.p[3 * i + 2] * q) & 0x1FFFFF); int o;
                if (at.TryGetValue(k, out o)) up[i] = o; else at[k] = i;
            }
            for (int k = 0; k < b.t.Length; k += 3) { Join(up, b.t[k], b.t[k + 1]); Join(up, b.t[k], b.t[k + 2]); }
            for (int i = 0; i < n; i++) up[i] = Find(up, i); return up;
        }
        static int Find(int[] up, int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
        static void Join(int[] up, int a, int b) { a = Find(up, a); b = Find(up, b); if (a != b) up[Math.Max(a, b)] = Math.Min(a, b); }

        class Piece { public int id, onLeft, onRight, trunk; public double front = -9, low = 9, high = -9; public int[] limb = new int[6]; public bool Has(byte bits) { for (int k = 0; k < 6; k++) if ((bits >> k & 1) != 0 && limb[k] > 20) return true; return false; } public int Limbs { get { int c = 0; foreach (int v in limb) if (v > 20) c++; return c; } } }

        /// <summary>
        /// Tells the skin from clothes. The piece that also has hands or feet is the body. If it has a chest but no breasts, they were cut away under a garment and
        /// nothing here can be measured. If no such piece reaches the chest, the body is in several parts: then the innermost piece on the chest is the skin.
        /// </summary>
        static bool[] Skin(ChestBody b, int[] piece, ChestReading r)
        {
            var all = new Dictionary<int, Piece>(); Piece q;
            for (int i = 0; i < piece.Length; i++)
            {
                if (!all.TryGetValue(piece[i], out q)) all[piece[i]] = q = new Piece { id = piece[i] };
                bool l = b.left[i] > 0.3f, e = b.right[i] > 0.3f; if (l) q.onLeft++; if (e) q.onRight++; if (l || e) { q.front = Math.Max(q.front, b.p[3 * i + 2]); q.low = Math.Min(q.low, b.p[3 * i + 1]); q.high = Math.Max(q.high, b.p[3 * i + 1]); }
                if (b.torso[i] > 0.5f) q.trunk++; for (int k = 0; k < 6; k++) if ((b.limbs[i] >> k & 1) != 0) q.limb[k]++;
            }
            const byte ends = ChestBody.Hand | ChestBody.Foot; Piece chest = null, body = null; int most = 0;
            foreach (var p in all.Values)
            {
                if (p.Has(ends) && p.Limbs >= 3 && p.trunk > 20 && (body == null || p.Limbs > body.Limbs || p.Limbs == body.Limbs && p.trunk > body.trunk)) body = p;   // an outfit with its stockings can have more points, but fewer parts of the body
                if (p.onLeft > 8 && p.onRight > 8) most = Math.Max(most, p.trunk);
            }
            if (most == 0) { r.refused = "bones_move_nothing"; return null; }
            if (body != null && body.onLeft > 8 && body.onRight > 8) chest = body;
            else
            {
                foreach (var p in all.Values) if (p.onLeft > 8 && p.onRight > 8 && p.trunk > 0.3 * most && (chest == null || p.front < chest.front)) chest = p;
                r.unsureSkin = true; int near = 0; if (body != null) for (int i = 0; i < piece.Length; i++) if (piece[i] == body.id && b.torso[i] > 0.5f && b.p[3 * i + 1] > chest.low && b.p[3 * i + 1] < chest.high) near++;
                if (near > 20) { r.refused = "skin_missing"; return null; }          // the body goes round the chest but has no breasts
            }
            var s = new bool[piece.Length]; for (int i = 0; i < s.Length; i++) s[i] = piece[i] == chest.id; return s;
        }

        /// <summary>The point of this breast that lies furthest forward.</summary>
        static int Top(ChestBody b, bool[] skin, float[] w)
        {
            int best = -1; for (int i = 0; i < w.Length; i++) if (skin[i] && w[i] > 0.3f && (best < 0 || b.p[3 * i + 2] > b.p[3 * best + 2])) best = i; return best;
        }

        /// <summary>Half the width of the trunk around a height, arms left out.</summary>
        static double Width(ChestBody b, bool[] skin, double y)
        {
            double l = 0, r = 0;
            for (int s = -1; s <= 1; s++) for (int k = 0; k < b.t.Length; k += 3)
            {
                if (!skin[b.t[k]]) continue;
                for (int e = 0; e < 3; e++)
                {
                    int i = b.t[k + e], j = b.t[k + (e + 1) % 3]; if (b.torso[i] <= 0.9f || b.torso[j] <= 0.9f) continue;
                    double a = b.p[3 * i + 1] - y - s * 0.012, c = b.p[3 * j + 1] - y - s * 0.012; if (a > 0 == c > 0) continue;
                    double x = b.p[3 * i] + (b.p[3 * j] - b.p[3 * i]) * a / (a - c); if (Math.Abs(x) > 0.25) continue; l = Math.Max(l, x); r = Math.Max(r, -x);
                }
            }
            return (l + r) / 2;
        }

        static double[] Empty() { var z = new double[NX * NY]; for (int i = 0; i < z.Length; i++) z[i] = double.NaN; return z; }
        static double X(int c) { return X0 + G * (c % NX); }
        static double Y(int c) { return Y0 + G * (c / NX); }
        static bool Inside(int c, double width) { return X(c) < Edge * width; }

        /// <summary>One triangle, seen from the front: keeps the furthest forward depth per cell.</summary>
        static void Draw(double[] z, double[] p, int[] t, int k, int side, double ty, double axis)
        {
            int a = 3 * t[k], b = 3 * t[k + 1], c = 3 * t[k + 2];
            double ax = p[a] * side, ay = p[a + 1] - ty, az = p[a + 2] - axis, bx = p[b] * side - ax, by = p[b + 1] - ty - ay, bz = p[b + 2] - axis - az, cx = p[c] * side - ax, cy = p[c + 1] - ty - ay, cz = p[c + 2] - axis - az;
            if (az < 0 && az + bz < 0 && az + cz < 0) return; double det = bx * cy - cx * by; if (Math.Abs(det) < 1e-14) return;
            int i0 = Math.Max(0, (int)Math.Ceiling((ax + Math.Min(0, Math.Min(bx, cx)) - X0) / G - 1e-9)), i1 = Math.Min(NX - 1, (int)Math.Floor((ax + Math.Max(0, Math.Max(bx, cx)) - X0) / G + 1e-9));
            int j0 = Math.Max(0, (int)Math.Ceiling((ay + Math.Min(0, Math.Min(by, cy)) - Y0) / G - 1e-9)), j1 = Math.Min(NY - 1, (int)Math.Floor((ay + Math.Max(0, Math.Max(by, cy)) - Y0) / G + 1e-9));
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                double x = X0 + G * i - ax, y = Y0 + G * j - ay, u = (x * cy - cx * y) / det, v = (bx * y - x * by) / det; if (u < -1e-9 || v < -1e-9 || u + v > 1 + 1e-9) continue;
                double d = az + u * bz + v * cz; int q = j * NX + i; if (d > 0 && !(z[q] >= d)) z[q] = d;
            }
        }

        /// <summary>The wall behind every cell, for a trunk of this width.</summary>
        static double[] Wall(double width) { var w = new double[NX * NY]; for (int c = 0; c < w.Length; c++) w[c] = Inside(c, width) ? ChestShape.WallDepth(X(c) / width, Y(c)) : 0; return w; }

        /// <summary>Share of the breast's own area where there is skin: 60 mm up and down, out to the usual outer end of a breast.</summary>
        static double Covered(double[] z, double width)
        {
            int all = 0, has = 0; for (int c = 0; c < z.Length; c++) if (Math.Abs(Y(c)) < 0.06 && X(c) < 0.115 * width) { all++; if (!double.IsNaN(z[c])) has++; } return (double)has / all;
        }

        /// <summary>Moves and tilts the wall until it meets the skin above, below and between the breasts. Both sides together, so a difference between them stays visible.</summary>
        static void Fit(double[][] z, double[] wall, ChestReading r)
        {
            double cut = 1; for (int round = 0; round < 3; round++)
            {
                double n = 0, all = 0, sy = 0, syy = 0, sd = 0, syd = 0, see = 0;
                for (int k = 0; k < 2; k++) for (int c = 0; c < NX * NY; c++)
                {
                    double y = Y(c), x = X(c) / r.trunk; if (x > 0.014 || y > -0.076 && y < 0.06) continue; all++; if (double.IsNaN(z[k][c])) continue;
                    double d = z[k][c] - wall[c], e = d - r.shift - r.tilt * y; if (Math.Abs(e) > cut) continue; n++; sy += y; syy += y * y; sd += d; syd += y * d; see += e * e;
                }
                double det = n * syy - sy * sy; if (n < 50 || det < 1e-9) { r.met = 0; return; } r.met = n / all; r.tilt = (n * syd - sy * sd) / det; r.shift = (sd - r.tilt * sy) / n; r.ring = Math.Sqrt(see / n); cut = round == 0 ? 0.02 : 0.012;
            }
        }

        /// <summary>
        /// For the ghost: which tested shape, and how much deeper, gives this many millilitres on a trunk of this width. A shape squeezed to a narrower trunk loses
        /// volume, so a bigger one is taken; past the ends of the tested sizes the depth is scaled.
        /// </summary>
        public static void ShapeFor(double ml, double width, out double shape, out double depth)
        {
            double raw = Uncorrect(ml, RawGhost) / width; int n = RawGhost.Length; shape = ChestShape.Clamp(Correct(raw, RawGhost), ChestShape.Sizes[0], ChestShape.Sizes[n - 1]); depth = raw / Uncorrect(shape, RawGhost);
        }
        /// <summary>The volume of a surface that stands on the wall itself (one side, x outward). Used to check the ghost.</summary>
        public static double OfSurface(double[] p, int[] t, double width) { return Correct(Sum(Grid(p, t), Wall(width), width, 0, 0), RawGhost); }
        public static double[] Grid(double[] p, int[] t) { var z = Empty(); for (int k = 0; k < t.Length; k += 3) Draw(z, p, t, k, 1, 0, 0); return z; }

        /// <summary>Millilitres in front of the wall.</summary>
        static double Sum(double[] z, double[] wall, double width, double shift, double tilt)
        {
            double v = 0; for (int c = 0; c < z.Length; c++) { double d = z[c] - wall[c] - shift - tilt * Y(c); if (d > 0 && Inside(c, width)) v += d; } return v * G * G * 1e6;
        }
    }
}
