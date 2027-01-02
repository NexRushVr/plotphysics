// Which garments lie over one another, and where an inner one comes through an outer one. Plain C#: no Unity types, so it also runs in a console test.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NexRush.PlotPhysics
{
    /// <summary>The points of one garment that lie on the chest, with the skin's outward direction at each.</summary>
    internal class Layered
    {
        public Vec[] p, dir; public int[] t; public double[] area; public bool[] chest; Tree tree;
        public Tree Tree { get { return tree ?? (tree = new Tree(new Surface(p, t))); } }

        /// <summary>chestSkin: per skin point, how much of the chest's movement it takes. A garment point is on the chest when the skin below takes more than 5% and is within 3 cm.</summary>
        public static Layered Of(Surface cloth, Surface skin, Vec[] skinNormals, Tree skinTree, double[] chestSkin)
        {
            int n = cloth.p.Length; var o = new Layered { p = cloth.p, t = cloth.t, dir = new Vec[n], area = new double[n], chest = new bool[n] };
            for (int i = 0; i < cloth.t.Length; i += 3) { double a = Vec.Cross(cloth.p[cloth.t[i + 1]] - cloth.p[cloth.t[i]], cloth.p[cloth.t[i + 2]] - cloth.p[cloth.t[i]]).Length / 6 * 1e4; for (int k = 0; k < 3; k++) o.area[cloth.t[i + k]] += a; }
            Parallel.For(0, n, ClothLayers.Four, i =>
            {
                int tri; Vec s; double d = skinTree.Closest(cloth.p[i], out tri, out s); if (tri < 0) return; int a = skin.t[3 * tri], b = skin.t[3 * tri + 1], c = skin.t[3 * tri + 2];
                int near = s.x >= s.y && s.x >= s.z ? a : s.y >= s.z ? b : c; o.dir[i] = skinNormals[near];      // the direction of the nearest skin point, the same for two garments lying on one another
                o.chest[i] = d < ClothLayers.Gap && chestSkin[a] * s.x + chestSkin[b] * s.y + chestSkin[c] * s.z > .05;
            });
            return o;
        }
    }

    internal static class ClothLayers
    {
        public const double Ahead = 0.06, Behind = 0.04, Deep = 0.0005;
        public const double Gap = 0.03, Share = 0.5, Least = 15, Rim = 0.006;      // metres on a body 1.70 m tall; part of the area; square centimetres
        internal static readonly ParallelOptions Four = new ParallelOptions { MaxDegreeOfParallelism = 4 };

        /// <summary>How much of a's area on the chest has b on the outside of it, in square centimetres and as a part.</summary>
        public static double Under(Layered a, Layered b, out double share)
        {
            var idx = Enumerable.Range(0, a.p.Length).Where(i => a.chest[i]).ToArray(); var hit = new bool[idx.Length]; var tree = b.Tree;
            Parallel.For(0, idx.Length, Four, k => { double back; hit[k] = tree.Covered(a.p[idx[k]], a.dir[idx[k]], Gap, 0.0003, out back); });
            double all = idx.Sum(i => a.area[i]), under = 0; for (int k = 0; k < idx.Length; k++) if (hit[k]) under += a.area[idx[k]];
            share = all > 0 ? under / all : 0; return under;
        }

        /// <summary>1: a lies under b. -1: b lies under a. 0: neither.</summary>
        public static int Order(Layered a, Layered b)
        {
            double sa, sb, ca = Under(a, b, out sa), cb = Under(b, a, out sb);
            if (sa >= sb) return sa > Share && ca >= Least ? 1 : 0;
            return sb > Share && cb >= Least ? -1 : 0;
        }

        /// <summary>Everything reached from one over links that go both ways, without the one itself.</summary>
        public static List<int> Reach(int from, int count, Func<int, int, bool> linked)
        {
            var seen = new HashSet<int> { from }; var todo = new Queue<int>(); todo.Enqueue(from); var o = new List<int>();
            while (todo.Count > 0) { int x = todo.Dequeue(); for (int y = 0; y < count; y++) if (!seen.Contains(y) && linked(x, y)) { seen.Add(y); o.Add(y); todo.Enqueue(y); } }
            return o;
        }

        /// <summary>
        /// Whether a garment hangs on the chest bone alone, such as armour: the Smooth body weight painting' own test for "stiff". Over its points within 2 cm of skin,
        /// nearly all of the breast weight it should follow is missing. own: the garment's breast weight per point; on: points that hang on chest or breast bones.
        /// </summary>
        public static bool Hangs(Vec[] cloth, double[] own, bool[] on, Surface skin, double[] skinOwn, Tree skinTree)
        {
            double held = 0, off = 0;
            for (int i = 0; i < cloth.Length; i++)
            {
                if (!on[i]) continue; int t; Vec s; double d = skinTree.Closest(cloth[i], out t, out s); if (t < 0 || d >= 0.02) continue;
                double was = skinOwn[skin.t[3 * t]] * s.x + skinOwn[skin.t[3 * t + 1]] * s.y + skinOwn[skin.t[3 * t + 2]] * s.z; held += was; off += Math.Abs(own[i] - was);
            }
            return held > 0 && off > 0.9 * held;
        }

        /// <summary>The partners that follow too when "from" is set to follow the skin: those still left as they are that do not hang on the chest bone alone. way: 0 = left as it is, 1 = follows, 2 = stiff.</summary>
        public static List<int> AlsoSet(int from, int count, Func<int, int, bool> linked, Func<int, bool> hangs, Func<int, int> way) { return Reach(from, count, linked).Where(i => way(i) == 0 && !hangs(i)).ToList(); }

        /// <summary>The garments to ask about: they hang on the chest bone alone, are left as they are, and lie over or under one that follows the skin. Read from the choices, so undo takes the question back too.</summary>
        public static List<int> Asked(int count, Func<int, int, bool> linked, Func<int, bool> hangs, Func<int, int> way) { return Enumerable.Range(0, count).Where(i => way(i) == 0 && hangs(i) && Reach(i, count, linked).Any(j => way(j) == 1)).ToList(); }

        /// <summary>The inner points that the outer covers at rest, not counting those right at its open edges.</summary>
        public static int[] Covered(Layered inner, Vec[] outer, int[] near, HashSet<int> edge)
        {
            var tree = new Tree(new Surface(outer, near)); var hem = edge.Select(i => outer[i]).ToArray();
            var idx = Enumerable.Range(0, inner.p.Length).Where(i => inner.chest[i] && inner.area[i] > 0).ToArray(); var hit = new bool[idx.Length];
            Parallel.For(0, idx.Length, Four, k => { double back; var q = inner.p[idx[k]]; hit[k] = tree.Covered(q, inner.dir[idx[k]], Ahead, Behind, out back) && !hem.Any(e => (e - q).Length <= Rim); });
            return idx.Where((i, k) => hit[k]).ToArray();
        }

        /// <summary>Which of the watched inner points now lie in front of the outer.</summary>
        public static int[] Through(Vec[] inner, Vec[] dir, int[] watch, Vec[] outer, int[] near)
        {
            var tree = new Tree(new Surface(outer, near)); var hit = new bool[watch.Length];
            Parallel.For(0, watch.Length, Four, k => { double back; hit[k] = !tree.Covered(inner[watch[k]], dir[watch[k]], Ahead, Behind, out back) && back > Deep; });
            return watch.Where((i, k) => hit[k]).ToArray();
        }
    }
}
