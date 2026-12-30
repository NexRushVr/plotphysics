using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// The numbers behind the new weights. A simulation gives 19 places on a breast and the part of the tip's movement each of them follows. They are laid on
    /// the skin and joined by a smooth surface (thin plate) that ends at zero at the breastbone and 5 cm away. Pure arithmetic, nothing of Unity's scene is touched.
    /// The Blender add-on does the same steps in the same order.
    /// </summary>
    internal static class WeightField
    {
        [Serializable] class File { public string[] points; public int tip; public Case[] cases; }
        [Serializable] internal class Case { public string support; public float ml; public float[] place, follow; }
        static File file;
        const float Reach = 0.05f, Stiff = 8, FarCell = 0.012f, MidCell = 0.010f;
        // corners of the patch between the 19 places (T1 T2, U1-5, M1-5, N1-5, B2 B3)
        static readonly int[] Patch = { 0, 1, 2, 1, 3, 2, 12, 13, 17, 13, 14, 17, 14, 18, 17, 14, 15, 18, 2, 3, 7, 3, 8, 7, 3, 4, 8, 4, 9, 8, 4, 5, 9, 5, 10, 9, 5, 6, 10, 6, 11, 10, 7, 8, 12, 8, 13, 12, 8, 9, 13, 9, 14, 13, 9, 10, 14, 10, 15, 14, 10, 11, 15, 11, 16, 15 };

        internal static void Load(string json) { file = JsonUtility.FromJson<File>(json); }
        internal static bool Loaded { get { return file != null; } }
        internal static int Tip { get { return file.tip; } }

        /// <summary>Places (metres; outward, then up and forward from the tip) and follow values for a support and a size, blended between the two nearest sizes.</summary>
        internal static Case For(string support, float ml)
        {
            var c = file.cases.Where(x => x.support == support).OrderBy(x => x.ml).ToArray(); ml = Mathf.Clamp(ml, c[0].ml, c[c.Length - 1].ml); int i = 0; while (i < c.Length - 2 && c[i + 1].ml < ml) i++;
            float t = (ml - c[i].ml) / (c[i + 1].ml - c[i].ml); Func<float[], float[], float, float[]> mix = (a, b, k) => a.Select((x, j) => (x + (b[j] - x) * t) * k).ToArray();
            return new Case { support = support, ml = ml, place = mix(c[i].place, c[i + 1].place, 0.001f), follow = mix(c[i].follow, c[i + 1].follow, 1) };
        }

        /// <summary>
        /// How much each vertex of one side should follow the tip, 0 to 1. x: vertices as (outward, up, forward) on a body 1.70 m tall, triangles: three indices each,
        /// skip: vertices that belong to an arm, tip: the frontmost vertex of the breast. hit gets the 19 places on the skin.
        /// </summary>
        internal static float[] Side(Vector3[] x, int[] triangles, bool[] skip, int tip, Case c, out Vector3[] hit)
        {
            int n = x.Length; var g = new float[n]; var top = x[tip]; var use = new bool[n]; for (int i = 0; i < n; i++) use[i] = x[i].x > -0.002f && Mathf.Abs(x[i].y - top.y) < 0.22f && !skip[i];
            var t = new List<int>(); var on = new bool[n]; for (int i = 0; i < triangles.Length; i += 3) if (use[triangles[i]] && use[triangles[i + 1]] && use[triangles[i + 2]]) for (int j = 0; j < 3; j++) { t.Add(triangles[i + j]); on[triangles[i + j]] = true; }
            int points = c.follow.Length; hit = new Vector3[points]; float wide = top.x / c.place[file.tip * 3];
            var found = new Vector3[points]; var corners = t.ToArray(); Work.Run(points, p => found[p] = Closest(x, corners, new Vector3(c.place[p * 3] * wide, top.y + c.place[p * 3 + 1], top.z + c.place[p * 3 + 2]))); hit = found;
            // distance to the patch between the places
            var patch = new List<Vector3>(); for (int i = 0; i < Patch.Length; i += 3) for (int a = 0; a <= 6; a++) for (int b = 0; b <= 6 - a; b++) patch.Add((hit[Patch[i]] * a + hit[Patch[i + 1]] * b + hit[Patch[i + 2]] * (6 - a - b)) / 6f);
            var near = new float[n]; var pp = patch.ToArray(); Work.Each(n, i => { near[i] = 9; if (!on[i] || (x[i] - top).sqrMagnitude > 0.0625f) return; float m = 81, a = x[i].x, b = x[i].y, e = x[i].z; for (int q = 0; q < pp.Length; q++) { float u = pp[q].x - a, w2 = pp[q].y - b, z = pp[q].z - e, d = u * u + w2 * w2 + z * z; if (d < m) m = d; } near[i] = Mathf.Sqrt(m); });
            // knots: the 19 places, a ring of zeros further out, and zeros on the breastbone
            var at = hit.ToList(); var v = c.follow.Select(q => (double)q).ToList(); v[file.tip] = 1;
            var ring = Thin(x, Enumerable.Range(0, n).Where(i => near[i] > Reach && near[i] < Reach + 0.04f), FarCell); ring.AddRange(Thin(x, Enumerable.Range(0, n).Where(i => on[i] && Mathf.Abs(x[i].x) < 0.003f && near[i] < Reach), MidCell));
            foreach (int i in ring) { at.Add(x[i]); v.Add(0); }
            var w = Solve(at, v); int knots = at.Count; var ka = at.ToArray();
            Work.Each(n, i =>
            {
                if (near[i] >= Reach) return; double s = w[knots] + 100 * (w[knots + 1] * x[i].x + w[knots + 2] * x[i].y + w[knots + 3] * x[i].z); for (int k = 0; k < knots; k++) s += w[k] * Plate(ka[k], x[i]);
                double u = Math.Min(1, Math.Max(0, (near[i] - 0.6 * Reach) / (0.4 * Reach))); s = Math.Min(1, Math.Max(0, s)) * (1 - u * u * u * (10 - 15 * u + 6 * u * u)) * Math.Min(1, Math.Max(0, x[i].x / 0.004));   // both sides meet at exactly zero, or a texture seam in the middle could open
                g[i] = s < 0.01 ? 0 : (float)s;
            });
            return g;
        }

        // r^2 log r, distances in centimetres
        static double Plate(Vector3 a, Vector3 b) { double x = 100 * ((double)a.x - b.x), y = 100 * ((double)a.y - b.y), z = 100 * ((double)a.z - b.z), r = x * x + y * y + z * z; return r < 1e-20 ? 0 : 0.5 * r * Math.Log(r); }

        static double[] Solve(List<Vector3> p, List<double> v)
        {
            int k = p.Count, n = k + 4; var a = new double[n][]; for (int i = 0; i < n; i++) a[i] = new double[n + 1];
            for (int i = 0; i < k; i++) { for (int j = 0; j < k; j++) a[i][j] = Plate(p[i], p[j]); a[i][i] += Stiff; a[i][n] = v[i]; var q = new[] { 1, 100.0 * p[i].x, 100.0 * p[i].y, 100.0 * p[i].z }; for (int j = 0; j < 4; j++) a[i][k + j] = a[k + j][i] = q[j]; }
            for (int c = 0; c < n; c++)
            {
                int best = c; for (int r = c + 1; r < n; r++) if (Math.Abs(a[r][c]) > Math.Abs(a[best][c])) best = r; var h = a[c]; a[c] = a[best]; a[best] = h; var pc = a[c]; if (Math.Abs(pc[c]) < 1e-12) throw new BuildError("The new weights cannot be worked out for this body shape.", "weights_failed");
                int from = c; Action<int> row = r => { var pr = a[r]; double f = pr[from] / pc[from]; if (f == 0) return; for (int j = from; j <= n; j++) pr[j] -= f * pc[j]; }; for (int r = c + 1; r < n; r++) row(r);
            }
            var s = new double[n]; for (int i = n - 1; i >= 0; i--) { double e = a[i][n]; for (int j = i + 1; j < n; j++) e -= a[i][j] * s[j]; s[i] = e / a[i][i]; } return s;
        }

        /// <summary>One vertex per cell, whatever their order: the one closest to the middle of its cell.</summary>
        static List<int> Thin(Vector3[] x, IEnumerable<int> from, float cell)
        {
            var best = new Dictionary<Vector3Int, KeyValuePair<double, int>>();
            foreach (int i in from)
            {
                var k = new Vector3Int(Mathf.FloorToInt(x[i].x / cell), Mathf.FloorToInt(x[i].y / cell), Mathf.FloorToInt(x[i].z / cell)); double a = x[i].x - (k.x + .5) * cell, b = x[i].y - (k.y + .5) * cell, c = x[i].z - (k.z + .5) * cell, d = Math.Round(Math.Sqrt(a * a + b * b + c * c), 7); KeyValuePair<double, int> o;
                if (!best.TryGetValue(k, out o) || d < o.Key || d == o.Key && Before(x[i], x[o.Value])) best[k] = new KeyValuePair<double, int>(d, i);
            }
            return best.OrderBy(b => b.Key.x).ThenBy(b => b.Key.y).ThenBy(b => b.Key.z).Select(b => b.Value.Value).ToList();
        }
        static bool Before(Vector3 a, Vector3 b) { return a.x != b.x ? a.x < b.x : a.y != b.y ? a.y < b.y : a.z < b.z; }

        static Vector3 Closest(Vector3[] x, int[] t, Vector3 q) { float m = float.MaxValue; var r = q; for (int i = 0; i < t.Length; i += 3) { var c = OnTriangle(q, x[t[i]], x[t[i + 1]], x[t[i + 2]]); float d = (x[t[i]] * c.x + x[t[i + 1]] * c.y + x[t[i + 2]] * c.z - q).sqrMagnitude; if (d < m) { m = d; r = x[t[i]] * c.x + x[t[i + 1]] * c.y + x[t[i + 2]] * c.z; } } return r; }

        /// <summary>The closest point of a triangle, as shares of its corners.</summary>
        internal static Vector3 OnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap); if (d1 <= 0 && d2 <= 0) return new Vector3(1, 0, 0);
            var bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0 && d4 <= d3) return new Vector3(0, 1, 0);
            float vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) { float v = d1 / Mathf.Max(d1 - d3, 1e-20f); return new Vector3(1 - v, v, 0); }
            var cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0 && d5 <= d6) return new Vector3(0, 0, 1);
            float vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) { float w = d2 / Mathf.Max(d2 - d6, 1e-20f); return new Vector3(1 - w, 0, w); }
            float va = d3 * d6 - d5 * d4; if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { float w = (d4 - d3) / Mathf.Max(d4 - d3 + d5 - d6, 1e-20f); return new Vector3(0, 1 - w, w); }
            float s = va + vb + vc; return s <= 0 ? new Vector3(1, 0, 0) : new Vector3(va / s, vb / s, vc / s);
        }
    }
}
