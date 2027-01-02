// MIT, part of PlotPhysics. Plain C#: no Unity types, so it also runs in a console test.
// Written from the paper only: Abdrashitov, Raichstat, Monsen, Hill, "Robust Skin Weights Transfer via Weight Inpainting",
// SIGGRAPH Asia 2023 Technical Communications, doi 10.1145/3610543.3626180. No code of the authors or of any add-on was used.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NexRush.PlotPhysics
{
    internal struct Vec
    {
        public double x, y, z;
        public Vec(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
        public static Vec operator +(Vec a, Vec b) { return new Vec(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vec operator -(Vec a, Vec b) { return new Vec(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vec operator *(Vec a, double k) { return new Vec(a.x * k, a.y * k, a.z * k); }
        public static double Dot(Vec a, Vec b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static Vec Cross(Vec a, Vec b) { return new Vec(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public double Length { get { return Math.Sqrt(Dot(this, this)); } }
        public Vec Unit { get { return this * (1 / Math.Max(Length, 1e-15)); } }
        public double Axis(int k) { return k == 0 ? x : k == 1 ? y : z; }
    }

    /// <summary>Weights as a full table: one row per point, one column per bone.</summary>
    internal class Table
    {
        public readonly int rows, columns; public readonly double[] v;
        public Table(int rows, int columns) { this.rows = rows; this.columns = columns; v = new double[(long)rows * columns]; }
        public double this[int r, int c] { get { return v[r * columns + c]; } set { v[r * columns + c] = value; } }
        public Table Copy() { var t = new Table(rows, columns); Array.Copy(v, t.v, v.Length); return t; }
        /// <summary>The four strongest bones of every point (more if the fourth is a tie), scaled to a sum of 1.</summary>
        public Table Strongest(int keep = 4)
        {
            var t = Copy();
            Parallel.For(0, rows, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, () => new double[keep], (r, state, top) =>      // each row on its own
            {
                double least = 0; if (columns > keep)
                {
                    for (int k = 0; k < keep; k++) top[k] = double.NegativeInfinity;      // the keep largest so far, smallest first: no need to sort every column
                    for (int c = 0; c < columns; c++) { double x = t.v[r * columns + c]; if (x <= top[0]) continue; int k = 1; for (; k < keep && x > top[k]; k++) top[k - 1] = top[k]; top[k - 1] = x; }
                    least = Math.Max(top[0], 1e-9);
                }
                double sum = 0; for (int c = 0; c < columns; c++) { if (t[r, c] < least) t[r, c] = 0; sum += t[r, c]; } sum = Math.Max(sum, 1e-9); for (int c = 0; c < columns; c++) t[r, c] /= sum; return top;
            }, top => { });
            return t;
        }
    }

    internal class Surface
    {
        public readonly Vec[] p; public readonly int[] t;
        public Surface(Vec[] p, int[] t) { this.p = p; this.t = t; }
        public int Triangles { get { return t.Length / 3; } }
        public Vec[] Normals() { var n = new Vec[p.Length]; for (int i = 0; i < t.Length; i += 3) { var c = Vec.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]); for (int k = 0; k < 3; k++) n[t[i + k]] += c; } for (int i = 0; i < n.Length; i++) n[i] = n[i].Unit; return n; }
        /// <summary>Joins points at the same place. Unity splits a mesh wherever the texture or a hard edge is cut; the cloth itself is one there. map: old point -> new point.</summary>
        public static Surface Weld(Vec[] p, int[] t, double step, out int[] map, out int[] first)
        {
            var seen = new Dictionary<(long, long, long), int>(); map = new int[p.Length]; var f = new List<int>();
            for (int i = 0; i < p.Length; i++) { var k = ((long)Math.Round(p[i].x / step), (long)Math.Round(p[i].y / step), (long)Math.Round(p[i].z / step)); int j; if (!seen.TryGetValue(k, out j)) { seen[k] = j = f.Count; f.Add(i); } map[i] = j; }
            var o = new List<int>(); for (int i = 0; i < t.Length; i += 3) { int a = map[t[i]], b = map[t[i + 1]], c = map[t[i + 2]]; if (a != b && b != c && a != c) { o.Add(a); o.Add(b); o.Add(c); } }
            first = f.ToArray(); var from = first; return new Surface(from.Select(i => p[i]).ToArray(), o.ToArray());
        }
        /// <summary>Which connected piece each point belongs to; links join further pairs of points.</summary>
        public int[] Pieces(IEnumerable<(int, int)> links = null)
        {
            var up = Enumerable.Range(0, p.Length).ToArray(); Func<int, int> top = i => { while (up[i] != i) i = up[i] = up[up[i]]; return i; }; Action<int, int> join = (a, b) => { a = top(a); b = top(b); if (a != b) up[Math.Max(a, b)] = Math.Min(a, b); };
            for (int i = 0; i < t.Length; i += 3) { join(t[i], t[i + 1]); join(t[i + 1], t[i + 2]); } if (links != null) foreach (var l in links) join(l.Item1, l.Item2);
            var name = new Dictionary<int, int>(); return up.Select((_, i) => { int r = top(i), n; if (!name.TryGetValue(r, out n)) name[r] = n = name.Count; return n; }).ToArray();
        }
    }

    /// <summary>A box tree over triangles: closest point and rays.</summary>
    internal class Tree
    {
        readonly Surface s; readonly int[] order; readonly List<Vec> lo = new List<Vec>(), hi = new List<Vec>(); readonly List<int> a = new List<int>(), b = new List<int>(), right = new List<int>();
        public Tree(Surface s, Func<int, bool> use = null) { this.s = s; order = Enumerable.Range(0, s.Triangles).Where(i => use == null || use(i)).ToArray(); if (order.Length > 0) Build(0, order.Length, order.Select(i => (Corner(i, 0) + Corner(i, 1) + Corner(i, 2)) * (1 / 3.0)).ToArray()); }
        Vec Corner(int i, int k) { return s.p[s.t[3 * i + k]]; }
        int Build(int from, int to, Vec[] mid)
        {
            Vec l = new Vec(1e9, 1e9, 1e9), h = l * -1; for (int i = from; i < to; i++) for (int k = 0; k < 3; k++) { var q = Corner(order[i], k); l = new Vec(Math.Min(l.x, q.x), Math.Min(l.y, q.y), Math.Min(l.z, q.z)); h = new Vec(Math.Max(h.x, q.x), Math.Max(h.y, q.y), Math.Max(h.z, q.z)); }
            int me = lo.Count; lo.Add(l); hi.Add(h); a.Add(from); b.Add(to); right.Add(-1); if (to - from <= 4) return me;
            var e = h - l; int ax = e.x >= e.y && e.x >= e.z ? 0 : e.y >= e.z ? 1 : 2; var key = new double[to - from]; for (int i = from; i < to; i++) key[i - from] = mid[i].Axis(ax); var o = new int[to - from]; for (int i = 0; i < o.Length; i++) o[i] = i; Array.Sort(key, o); var x = o.Select(i => order[from + i]).ToArray(); var y = o.Select(i => mid[from + i]).ToArray(); Array.Copy(x, 0, order, from, x.Length); Array.Copy(y, 0, mid, from, y.Length);
            int half = (from + to) / 2; Build(from, half, mid); right[me] = Build(half, to, mid); return me;
        }
        double Away(int n, Vec q) { Func<double, double, double, double> d = (v, l, h) => v < l ? l - v : v > h ? v - h : 0; double x = d(q.x, lo[n].x, hi[n].x), y = d(q.y, lo[n].y, hi[n].y), z = d(q.z, lo[n].z, hi[n].z); return x * x + y * y + z * z; }
        /// <summary>Closest point: its triangle and the shares of the three corners. Returns the distance.</summary>
        public double Closest(Vec q, out int triangle, out Vec share)
        {
            triangle = -1; share = new Vec(); double best = double.MaxValue; if (lo.Count == 0) return best; var st = new Stack<int>(); st.Push(0);
            while (st.Count > 0)
            {
                int n = st.Pop(); if (Away(n, q) >= best) continue;
                if (right[n] < 0) { for (int i = a[n]; i < b[n]; i++) { Vec w; double d = On(q, Corner(order[i], 0), Corner(order[i], 1), Corner(order[i], 2), out w); if (d < best) { best = d; triangle = order[i]; share = w; } } continue; }
                int l = n + 1, r = right[n]; if (Away(l, q) < Away(r, q)) { st.Push(r); st.Push(l); } else { st.Push(l); st.Push(r); }
            }
            return Math.Sqrt(best);
        }
        /// <summary>Squared distance to a triangle and the shares of its corners: the foot of the perpendicular if it lies inside, else the best point of the three edges.</summary>
        static double On(Vec q, Vec A, Vec B, Vec C, out Vec w)
        {
            Vec ab = B - A, ac = C - A, ap = q - A; double aa = Vec.Dot(ab, ab), bb = Vec.Dot(ac, ac), cc = Vec.Dot(ab, ac), d1 = Vec.Dot(ab, ap), d2 = Vec.Dot(ac, ap), den = Math.Max(aa * bb - cc * cc, 1e-20), v = (bb * d1 - cc * d2) / den, u = (aa * d2 - cc * d1) / den;
            if (v >= 0 && u >= 0 && v + u <= 1) { w = new Vec(1 - v - u, v, u); var r = ap - ab * v - ac * u; return Vec.Dot(r, r); }
            var bc = C - B; double e1 = In(d1 / Math.Max(aa, 1e-20)), e2 = In(d2 / Math.Max(bb, 1e-20)), e3 = In(Vec.Dot(q - B, bc) / Math.Max(Vec.Dot(bc, bc), 1e-20)); Vec r1 = ap - ab * e1, r2 = ap - ac * e2, r3 = q - B - bc * e3; double m1 = Vec.Dot(r1, r1), m2 = Vec.Dot(r2, r2), m3 = Vec.Dot(r3, r3);
            if (m1 <= m2 && m1 <= m3) { w = new Vec(1 - e1, e1, 0); return m1; } if (m2 <= m3) { w = new Vec(1 - e2, 0, e2); return m2; } w = new Vec(0, 1 - e3, e3); return m3;
        }
        static double In(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
        /// <summary>Is there a triangle ahead, up to `ahead`? If not: how far behind is the closest one, up to `behind` (0 = none).</summary>
        public bool Covered(Vec o, Vec d, double ahead, double behind, out double back)
        {
            back = double.MaxValue; bool hit = false; if (lo.Count > 0) { var st = new Stack<int>(); st.Push(0); while (st.Count > 0 && !hit) { int n = st.Pop(); if (!Box(n, o, d, -behind, ahead)) continue; if (right[n] >= 0) { st.Push(n + 1); st.Push(right[n]); continue; } for (int i = a[n]; i < b[n]; i++) { double t; if (!Ray(o, d, order[i], out t)) continue; if (t > -0.0003 && t < ahead) { hit = true; break; } if (t <= -0.0003 && t > -behind) back = Math.Min(back, -t); } } }
            if (back == double.MaxValue) back = 0; return hit;
        }
        bool Box(int n, Vec o, Vec d, double t0, double t1) { for (int k = 0; k < 3; k++) { double v = d.Axis(k), l = lo[n].Axis(k) - 1e-6 - o.Axis(k), h = hi[n].Axis(k) + 1e-6 - o.Axis(k); if (Math.Abs(v) < 1e-12) { if (l > 0 || h < 0) return false; continue; } l /= v; h /= v; if (l > h) { double x = l; l = h; h = x; } t0 = Math.Max(t0, l); t1 = Math.Min(t1, h); if (t0 > t1) return false; } return true; }
        bool Ray(Vec o, Vec d, int i, out double t) { Vec A = Corner(i, 0), e1 = Corner(i, 1) - A, e2 = Corner(i, 2) - A, h = Vec.Cross(d, e2), q = o - A; double det = Vec.Dot(e1, h); t = 0; if (Math.Abs(det) < 1e-16) return false; double u = Vec.Dot(q, h) / det; if (u < -1e-4 || u > 1.0001) return false; var g = Vec.Cross(q, e1); double v = Vec.Dot(d, g) / det; if (v < -1e-4 || u + v > 1.0001) return false; t = Vec.Dot(e2, g) / det; return true; }
    }

    /// <summary>A x = b for a symmetric, positive matrix with few entries per row. Cuts the points in halves again and again to keep the factor small, then a row by row Cholesky.</summary>
    internal class Solver
    {
        readonly int n; readonly int[] at, start, row; readonly double[] val;
        public Solver(List<(int c, double v)>[] A, Vec[] where)
        {
            n = A.Length; var order = new List<int>(n); Cut(Enumerable.Range(0, n).ToArray(), A, where, new int[n], order, new int[1]); at = order.ToArray(); var pos = new int[n]; for (int i = 0; i < n; i++) pos[at[i]] = i;
            var up = new (int r, double v)[n][]; for (int k = 0; k < n; k++) up[k] = A[at[k]].Select(e => (pos[e.c], e.v)).Where(e => e.Item1 <= k).ToArray();
            var parent = new int[n]; var old = new int[n]; for (int k = 0; k < n; k++) { parent[k] = old[k] = -1; foreach (var e in up[k]) for (int i = e.r; i != -1 && i < k;) { int next = old[i]; old[i] = k; if (next == -1) parent[i] = k; i = next; } }
            var mark = new int[n]; for (int i = 0; i < n; i++) mark[i] = -1; var stack = new int[n]; var path = new int[n]; Func<int, int> reach = k => { int top = n; mark[k] = k; foreach (var e in up[k]) { int len = 0; for (int i = e.r; mark[i] != k; i = parent[i]) { path[len++] = i; mark[i] = k; } while (len > 0) stack[--top] = path[--len]; } return top; };
            var count = new int[n]; for (int k = 0; k < n; k++) { count[k]++; for (int s = reach(k); s < n; s++) count[stack[s]]++; } start = new int[n + 1]; for (int k = 0; k < n; k++) start[k + 1] = checked(start[k] + count[k]); row = new int[start[n]]; val = new double[start[n]]; for (int i = 0; i < n; i++) mark[i] = -1;
            var fill = new int[n]; Array.Copy(start, fill, n); var x = new double[n];
            for (int k = 0; k < n; k++)
            {
                int top = reach(k); x[k] = 0; foreach (var e in up[k]) x[e.r] += e.v; double d = x[k]; x[k] = 0;
                for (; top < n; top++) { int i = stack[top]; double l = x[i] / val[start[i]]; x[i] = 0; for (int q = start[i] + 1; q < fill[i]; q++) x[row[q]] -= val[q] * l; d -= l * l; int z = fill[i]++; row[z] = k; val[z] = l; }
                if (d <= 0) throw new InvalidOperationException("The weights cannot be worked out: the garment's shape is broken here."); int w = fill[k]++; row[w] = k; val[w] = Math.Sqrt(d);
            }
        }
        static void Cut(int[] set, List<(int c, double v)>[] A, Vec[] where, int[] side, List<int> order, int[] stamp)
        {
            if (set.Length <= 48) { order.AddRange(set); return; } Vec l = where[set[0]], h = l; foreach (int i in set) { var q = where[i]; l = new Vec(Math.Min(l.x, q.x), Math.Min(l.y, q.y), Math.Min(l.z, q.z)); h = new Vec(Math.Max(h.x, q.x), Math.Max(h.y, q.y), Math.Max(h.z, q.z)); }
            var e = h - l; int ax = e.x >= e.y && e.x >= e.z ? 0 : e.y >= e.z ? 1 : 2; var o = set.OrderBy(i => where[i].Axis(ax)).ThenBy(i => i).ToArray(); int half = o.Length / 2, mine = stamp[0] += 2; for (int i = 0; i < o.Length; i++) side[o[i]] = i < half ? mine : mine + 1;
            var between = o.Take(half).Where(i => A[i].Any(q => side[q.c] == mine + 1)).ToArray(); if (between.Length == half) { order.AddRange(set); return; } var isB = new HashSet<int>(between); var left = o.Take(half).Where(i => !isB.Contains(i)).ToArray(); var rest = o.Skip(half).ToArray(); Cut(left, A, where, side, order, stamp); Cut(rest, A, where, side, order, stamp); order.AddRange(between);
        }
        public double[] Solve(double[] b)
        {
            var x = new double[n]; for (int i = 0; i < n; i++) x[i] = b[at[i]]; for (int j = 0; j < n; j++) { x[j] /= val[start[j]]; for (int q = start[j] + 1; q < start[j + 1]; q++) x[row[q]] -= val[q] * x[j]; }
            for (int j = n - 1; j >= 0; j--) { for (int q = start[j] + 1; q < start[j + 1]; q++) x[j] -= val[q] * x[row[q]]; x[j] /= val[start[j]]; } var y = new double[n]; for (int i = 0; i < n; i++) y[at[i]] = x[i]; return y;
        }
        public int Size { get { return start[n]; } }
    }

    /// <summary>Gives a garment the breast weights of the skin under it.</summary>
    internal static class ClothWeights
    {
        public const double Reach = 0.05, Turn = 35, Touch = 0.004;      // of the garment's diagonal; degrees; metres on a body 1.70 m tall
        static readonly ParallelOptions Four = new ParallelOptions { MaxDegreeOfParallelism = 4 };

        public class Result { public Table weights; public bool[] sure; public int[] pieces; public double[] distance; public int filled, lonely; public double lowest; }

        /// <summary>Copy where the match with the skin is sure, fill in the rest smoothly, with pieces that touch linked to each other.</summary>
        public static Result Transfer(Surface cloth, Surface skin, Table skinWeights)
        {
            int n = cloth.p.Length, m = skinWeights.columns; Vec[] N = cloth.Normals(), K = skin.Normals(); var tree = new Tree(skin); var near = new int[n]; var share = new Vec[n]; var r = new Result { weights = new Table(n, m), sure = new bool[n], distance = new double[n] }; var W = r.weights;
            Vec lo = cloth.p[0], hi = lo; foreach (var q in cloth.p) { lo = new Vec(Math.Min(lo.x, q.x), Math.Min(lo.y, q.y), Math.Min(lo.z, q.z)); hi = new Vec(Math.Max(hi.x, q.x), Math.Max(hi.y, q.y), Math.Max(hi.z, q.z)); } double far = Reach * (hi - lo).Length, turn = Math.Cos(Turn * Math.PI / 180);
            Parallel.For(0, n, Four, i =>
            {
                r.distance[i] = tree.Closest(cloth.p[i], out near[i], out share[i]); int a = skin.t[3 * near[i]], b = skin.t[3 * near[i] + 1], c = skin.t[3 * near[i] + 2]; var s = share[i]; for (int k = 0; k < m; k++) W[i, k] = s.x * skinWeights[a, k] + s.y * skinWeights[b, k] + s.z * skinWeights[c, k];
                r.sure[i] = r.distance[i] <= far && Math.Abs(Vec.Dot(N[i], (K[a] * s.x + K[b] * s.y + K[c] * s.z).Unit)) >= turn;      // Abs: the inner layer of a garment looks the other way
            });
            r.pieces = cloth.Pieces(); var links = Links(cloth.p, r.pieces); var group = cloth.Pieces(links); int groups = group.Max() + 1; var has = new bool[groups]; for (int i = 0; i < n; i++) if (r.sure[i]) has[group[i]] = true; var least = Enumerable.Repeat(-1, groups).ToArray();
            for (int i = 0; i < n; i++) if (!has[group[i]] && (least[group[i]] < 0 || r.distance[i] < r.distance[least[group[i]]])) least[group[i]] = i; foreach (int i in least) if (i >= 0) { r.sure[i] = true; r.lonely++; }
            Fill(cloth, links, r); Parallel.For(0, n, Four, i => { double sum = 0; for (int k = 0; k < m; k++) sum += W[i, k]; sum = Math.Max(sum, 1e-12); for (int k = 0; k < m; k++) W[i, k] /= sum; }); return r;
        }

        /// <summary>Each point and its nearest point on another piece, if one is within reach: a bow then follows the top it sits on.</summary>
        static List<(int, int)> Links(Vec[] p, int[] piece)
        {
            Func<Vec, (int, int, int)> key = q => ((int)Math.Floor(q.x / Touch), (int)Math.Floor(q.y / Touch), (int)Math.Floor(q.z / Touch)); var cells = new Dictionary<(int, int, int), List<int>>(); for (int i = 0; i < p.Length; i++) { List<int> l; var k = key(p[i]); if (!cells.TryGetValue(k, out l)) cells[k] = l = new List<int>(); l.Add(i); }
            var to = new int[p.Length]; Parallel.For(0, p.Length, Four, i =>
            {
                to[i] = -1; double best = Touch; var k = key(p[i]); for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) { List<int> l; if (!cells.TryGetValue((k.Item1 + x, k.Item2 + y, k.Item3 + z), out l)) continue; foreach (int j in l) { if (piece[j] == piece[i]) continue; double d = (p[j] - p[i]).Length; if (d < best || d == best && j < to[i]) { best = d; to[i] = j; } } }
            }); return Enumerable.Range(0, p.Length).Where(i => to[i] >= 0).Select(i => (i, to[i])).ToList();
        }

        /// <summary>The paper's second step: the weights of the unsure points minimise trace W'(-L + L M^-1 L)W while the sure ones are held.</summary>
        static void Fill(Surface s, List<(int, int)> links, Result r)
        {
            int n = s.p.Length; var U = new List<int>(); var ix = new int[n]; for (int i = 0; i < n; i++) { ix[i] = -1; if (!r.sure[i]) { ix[i] = U.Count; U.Add(i); } } r.filled = U.Count; if (U.Count == 0) return;
            var L = new Dictionary<int, double>[n]; for (int i = 0; i < n; i++) L[i] = new Dictionary<int, double>(); var M = new double[n]; Action<int, int, double> add = (i, j, v) => { double q; L[i].TryGetValue(j, out q); L[i][j] = q + v; L[i].TryGetValue(i, out q); L[i][i] = q - v; };
            for (int k = 0; k < s.t.Length; k += 3)
            {
                double two = Vec.Cross(s.p[s.t[k + 1]] - s.p[s.t[k]], s.p[s.t[k + 2]] - s.p[s.t[k]]).Length;
                for (int e = 0; e < 3; e++) { int i = s.t[k + e], j = s.t[k + (e + 1) % 3], o = s.t[k + (e + 2) % 3]; double c = Vec.Dot(s.p[i] - s.p[o], s.p[j] - s.p[o]) / Math.Max(two, 1e-12); c = Math.Max(-20, Math.Min(20, c)) / 2; add(i, j, c); add(j, i, c); M[i] += two / 6; }      // cotangent of the angle opposite the edge; a third of the area each
            }
            double mean = 0; int some = 0; foreach (double v in M) if (v > 0) { mean += v; some++; } mean /= Math.Max(1, some); for (int i = 0; i < n; i++) M[i] = Math.Max(M[i], 1e-4 * mean); foreach (var l in links) { add(l.Item1, l.Item2, 0.5); add(l.Item2, l.Item1, 0.5); }
            var row = L.Select(l => l.Select(e => (c: e.Key, v: e.Value)).ToArray()).ToArray(); L = null; var A = new List<(int c, double v)>[U.Count]; int m = r.weights.columns; var used = Enumerable.Range(0, m).Where(k => Enumerable.Range(0, n).Any(i => r.sure[i] && r.weights[i, k] > 0)).ToArray(); var B = used.Select(_ => new double[U.Count]).ToArray();
            Parallel.For(0, U.Count, Four, () => new Dictionary<int, double>(), (u, _, q) =>
            {
                q.Clear(); int i = U[u]; double z; foreach (var a in row[i]) { q.TryGetValue(a.c, out z); q[a.c] = z - a.v; double f = a.v / M[a.c]; foreach (var b in row[a.c]) { q.TryGetValue(b.c, out z); q[b.c] = z + f * b.v; } }
                var l = new List<(int, double)>(q.Count); foreach (var e in q) if (ix[e.Key] >= 0) l.Add((ix[e.Key], e.Value)); else for (int k = 0; k < used.Length; k++) B[k][u] -= e.Value * r.weights[e.Key, used[k]]; A[u] = l; return q;
            }, _ => { });
            double diag = 0; for (int u = 0; u < A.Length; u++) foreach (var e in A[u]) if (e.c == u) diag += e.v; diag = 1e-9 * diag / A.Length; for (int u = 0; u < A.Length; u++) A[u].Add((u, diag));
            var solver = new Solver(A, U.Select(i => s.p[i]).ToArray()); foreach (int i in U) for (int k = 0; k < m; k++) r.weights[i, k] = 0; var low = new double[used.Length]; Parallel.For(0, used.Length, Four, k => { var x = solver.Solve(B[k]); low[k] = x.Min(); for (int u = 0; u < x.Length; u++) r.weights[U[u], used[k]] = Math.Max(0, x[u]); }); r.lowest = low.Length > 0 ? low.Min() : 0;
        }

        /// <summary>
        /// Takes over the breast share only. The chest bone gives or gets the difference; where it has too little, every other bone gives in proportion,
        /// except bones of the garment itself (own), such as those of a hanging bow.
        /// </summary>
        public static Table BreastOnly(Table was, Table made, int[] breast, int chest, bool[] own)
        {
            var o = was.Copy(); int m = was.columns; var isBreast = new bool[m]; foreach (int b in breast) isBreast[b] = true;
            for (int i = 0; i < was.rows; i++)
            {
                double fix = 0, held = 0, g = 0, others = 0; for (int k = 0; k < m; k++) { if (own[k]) fix += was[i, k]; if (isBreast[k]) { held += was[i, k]; g += made[i, k]; } else if (k != chest && !own[k]) others += was[i, k]; }
                double f = Math.Min(1, (1 - fix) / Math.Max(g, 1e-9)); g *= f; foreach (int b in breast) o[i, b] = made[i, b] * f; double c = was[i, chest] + held - g; o[i, chest] = Math.Max(c, 0); double scale = Math.Max(1 - Math.Max(-c, 0) / Math.Max(others, 1e-9), 0); for (int k = 0; k < m; k++) if (!isBreast[k] && k != chest && !own[k]) o[i, k] = was[i, k] * scale;
            }
            return o;
        }

        /// <summary>For armour: every group of pieces that touch moves as one block, by the mean breast share of the quarter that lies closest to the skin.</summary>
        public static Table Stiff(Table w, Surface cloth, double[] distance, int[] breast)
        {
            var o = w.Copy(); var piece = cloth.Pieces(); var group = cloth.Pieces(Links(cloth.p, piece));
            foreach (var g in Enumerable.Range(0, w.rows).GroupBy(i => group[i]))
            {
                var by = g.OrderBy(i => distance[i]).ThenBy(i => i).ToArray(); var near = by.Take((by.Length + 3) / 4).ToArray(); var b = breast.Select(k => near.Average(i => w[i, k])).ToArray(); double sum = b.Sum();
                foreach (int i in by) { double rest = 0; for (int k = 0; k < w.columns; k++) rest += w[i, k]; foreach (int k in breast) rest -= w[i, k]; if (rest < 1e-6) { for (int k = 0; k < breast.Length; k++) o[i, breast[k]] = b[k] / Math.Max(sum, 1e-9); continue; } double f = (1 - sum) / rest; for (int k = 0; k < w.columns; k++) o[i, k] = w[i, k] * f; for (int k = 0; k < breast.Length; k++) o[i, breast[k]] = b[k]; }
            }
            return o;
        }
    }
}
