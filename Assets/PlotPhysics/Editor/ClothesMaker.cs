using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>One skinned mesh as it is worn right now. With another mesh and bones: the same garment with other weights.</summary>
    internal class WornMesh
    {
        public readonly SkinnedMeshRenderer r; public readonly Mesh mesh; public readonly Transform[] bones; public readonly Matrix4x4[] skin; public readonly Vector3[] own, shaped, world; public readonly int[] start, triangles; public readonly BoneWeight1[] w;
        public WornMesh(SkinnedMeshRenderer r, Mesh other = null, Transform[] otherBones = null)
        {
            this.r = r; mesh = other ? other : r.sharedMesh; own = mesh.vertices; triangles = mesh.triangles; var bind = mesh.bindposes; var b = otherBones ?? r.bones; bones = new Transform[bind.Length]; Array.Copy(b, bones, Math.Min(b.Length, bones.Length)); skin = bind.Select((x, i) => (bones[i] ? bones[i] : r.transform).localToWorldMatrix * x).ToArray();
            var per = mesh.GetBonesPerVertex(); w = mesh.GetAllBoneWeights().ToArray(); start = new int[own.Length + 1]; for (int i = 0; i < own.Length; i++) start[i + 1] = start[i] + (i < per.Length ? per[i] : 0);
            shaped = (Vector3[])own.Clone(); var lo = new Vector3[own.Length]; var hi = new Vector3[own.Length];
            for (int s = 0; s < mesh.blendShapeCount; s++)
            {
                float x = r.GetBlendShapeWeight(s); if (x == 0) continue; int frames = mesh.GetBlendShapeFrameCount(s), f = 0; while (f < frames - 1 && mesh.GetBlendShapeFrameWeight(s, f) < x) f++; float h = mesh.GetBlendShapeFrameWeight(s, f), l = f > 0 ? mesh.GetBlendShapeFrameWeight(s, f - 1) : 0, t = h == l ? 1 : (x - l) / (h - l);
                mesh.GetBlendShapeFrameVertices(s, f, hi, null, null); if (f > 0) mesh.GetBlendShapeFrameVertices(s, f - 1, lo, null, null); for (int i = 0; i < own.Length; i++) shaped[i] += f > 0 ? Vector3.LerpUnclamped(lo[i], hi[i], t) : hi[i] * t;
            }
            world = new Vector3[own.Length]; var loose = r.transform.localToWorldMatrix; Work.Each(own.Length, i => world[i] = (start[i + 1] == start[i] ? loose : Blend(Of(i), skin)).MultiplyPoint3x4(shaped[i]));
        }
        public static bool Readable(SkinnedMeshRenderer r) { return r && r.sharedMesh && r.sharedMesh.isReadable && r.sharedMesh.bindposes.Length > 0 && r.sharedMesh.GetBonesPerVertex().Length == r.sharedMesh.vertexCount; }
        public IEnumerable<BoneWeight1> Of(int i) { for (int k = start[i]; k < start[i + 1]; k++) yield return w[k]; }
        public static Matrix4x4 Blend(IEnumerable<BoneWeight1> l, IList<Matrix4x4> m) { var s = Matrix4x4.zero; foreach (var x in l) { var q = m[x.boneIndex]; for (int k = 0; k < 16; k++) s[k] += q[k] * x.weight; } return s; }
    }

    /// <summary>What the preview shows of one garment: before and after, over the whole movement. Plain numbers, no advice.</summary>
    internal class ClothLook
    {
        public SkinnedMeshRenderer mesh; public Support support; public ClothWay way; public string note = ""; public bool off;      // way: what "after" shows. note: why it can't help, as a key of ClothText
        public bool hardly, loose;      // loose, or on bones of its own. hardly: the same on the Butt, where the window says so
        public double[] before, after; public double showsBefore, showsAfter, stretchBefore, stretchAfter, covered, inFront; public int worst;      // square centimetres on a body 1.70 m tall, percent. before, after: showing skin at each position of the movement
        public ClothMoves moves; public Vec[] cloth, skin; public int[] tris, near, skinTris, watch, outside;      // watch: skin points the garment covers at rest. outside: those that already lie in front of it
         public double[] area, bl, br, al, ar, sl, sr, on;      // on: how far each cloth point follows as it is or with "Follow the skin", whichever is more
        internal const double Ahead = 0.06, Behind = 0.04, Deep = 0.0005; static readonly ParallelOptions Four = new ParallelOptions { MaxDegreeOfParallelism = 4 };

        /// <summary>Another garment that is worn now: only drawn, never counted. Before: as it is. After: with what is chosen for it.</summary>
        public class Layer { public string name; public Vec[] cloth; public int[] near; public double[] bl, br, al, ar; public SkinnedMeshRenderer mesh; } public readonly List<Layer> layers = new List<Layer>();
        /// <summary>One garment that lies under another: the inner points the outer covers at rest. -1 = the picked garment, else a place in layers.</summary>
        public class Pair { public int inner, outer; public Layered points; public int[] watch; } public readonly List<Pair> pairs = new List<Pair>(); public readonly List<SkinnedMeshRenderer> partners = new List<SkinnedMeshRenderer>(), assumed = new List<SkinnedMeshRenderer>();      // assumed: not chosen, but "after" takes them to follow too
        public double wornBefore, wornAfter, innerBefore, innerAfter;      // skin through all worn layers, and inner layers through outer ones: most over the movement, cm2
        public Vec[] At(double t, bool later, Layer x) { Vec l, r; moves.At(t, out l, out r); return Go(x.cloth, later ? x.al : x.bl, later ? x.ar : x.br, l, r); }
        static Vec[] Go(Vec[] p, double[] a, double[] b, Vec l, Vec r) { var q = new Vec[p.Length]; for (int i = 0; i < q.Length; i++) q[i] = p[i] + l * a[i] + r * b[i]; return q; }
        /// <summary>Which points have cloth in front of them, and for the others how far behind them it lies (0 = nowhere).</summary>
        internal static bool[] Hidden(Vec[] cloth, int[] near, Vec[] skin, int[] skinTris, int[] points, out double[] depth, Vec[] normals = null) { if (points.Length == 0) { depth = new double[0]; return new bool[0]; } var tree = new Tree(new Surface(cloth, near)); var n = normals ?? new Surface(skin, skinTris).Normals(); var hid = new bool[points.Length]; var d = new double[points.Length]; Parallel.For(0, points.Length, Four, k => { hid[k] = tree.Covered(skin[points[k]], n[points[k]], Ahead, Behind, out d[k]); }); depth = d; return hid; }

        /// <summary>One moment of the movement: where cloth and skin are, and which of the covered skin points show.</summary>
        public class Moment { public Vec[] cloth, skin; public bool[] shows; public double area, inner; public bool[][] through; }      // through: 0 = the picked garment, 1.. = layers
        public Moment At(double t, bool later) { bool[] hid; double[] d; Vec[] n; return At(t, later, out hid, out d, out n); }
        /// <summary>The same, and what it worked out on the way, so that Worn does not do it a second time.</summary>
        Moment At(double t, bool later, out bool[] hid, out double[] d, out Vec[] normals)
        {
            Vec l, r; moves.At(t, out l, out r); var m = new Moment { cloth = Go(cloth, later ? al : bl, later ? ar : br, l, r), skin = Go(skin, sl, sr, l, r), shows = new bool[skin.Length] }; normals = watch.Length == 0 && layers.Count == 0 ? null : new Surface(m.skin, skinTris).Normals(); hid = Hidden(m.cloth, near, m.skin, skinTris, watch, out d, normals); for (int k = 0; k < watch.Length; k++) if (!hid[k] && d[k] > Deep) { m.shows[watch[k]] = true; m.area += area[watch[k]]; } return m;
        }
        Vec[] Cloth(int i, bool later, Vec l, Vec r) { return i < 0 ? Go(cloth, later ? al : bl, later ? ar : br, l, r) : Go(layers[i].cloth, later ? layers[i].al : layers[i].bl, later ? layers[i].ar : layers[i].br, l, r); }
        int[] Near(int i) { return i < 0 ? near : layers[i].near; }
        /// <summary>The same moment with everything that is worn: skin under the picked garment shows when none of the garments covers it, and an inner garment can come through an outer one.</summary>
        public Moment Worn(double t, bool later) { double alone; return Worn(t, later, out alone); }
        /// <summary>alone: the picked garment's own area at this moment, which At works out on the way.</summary>
        Moment Worn(double t, bool later, out double alone)
        {
            bool[] mine; double[] deep; Vec[] normals; var m = At(t, later, out mine, out deep, out normals); alone = m.area; if (layers.Count == 0) return m; Vec l, r; moves.At(t, out l, out r);
            var covers = new bool[skin.Length]; var hidden = new bool[skin.Length]; var front = new bool[skin.Length];
            for (int g = -1; g < layers.Count; g++)
            {
                double[] d; bool[] hid; if (g < 0 && ReferenceEquals(watchAll[0], watch)) { hid = mine; d = deep; } else hid = Hidden(Cloth(g, later, l, r), Near(g), m.skin, skinTris, watchAll[g + 1], out d, normals); for (int k = 0; k < hid.Length; k++) { int i = watchAll[g + 1][k]; covers[i] = true; if (hid[k]) hidden[i] = true; else if (d[k] > ClothLayers.Deep) front[i] = true; }
            }
            var under = new bool[skin.Length]; foreach (int i in watch) under[i] = true;      // only skin under the picked garment is its own; the others may hide it
            m.area = 0; for (int i = 0; i < skin.Length; i++) { m.shows[i] = under[i] && covers[i] && !hidden[i] && front[i]; if (m.shows[i]) m.area += area[i]; }
            m.through = new bool[layers.Count + 1][]; var counted = new HashSet<(int, int)>();
            foreach (var p in pairs)
            {
                var inner = Cloth(p.inner, later, l, r); if (m.through[p.inner + 1] == null) m.through[p.inner + 1] = new bool[inner.Length];
                foreach (int i in ClothLayers.Through(inner, p.points.dir, p.watch, Cloth(p.outer, later, l, r), Near(p.outer))) { m.through[p.inner + 1][i] = true; if (counted.Add((p.inner, i))) m.inner += p.points.area[i]; }
            }
            return m;
        }
        public int[][] watchAll;      // per garment (picked first, then layers): the skin points it covers at rest
        public void Count()
        {
            int n = moves.Count; before = new double[n]; after = new double[n]; var was = new Moment[n]; var made = new Moment[n];      // the positions do not depend on one another
            Parallel.For(1, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, Environment.ProcessorCount) }, i => { was[i] = Worn(i, false, out before[i]); made[i] = Worn(i, true, out after[i]); });
            showsBefore = before.Max(); showsAfter = after.Max(); worst = showsBefore > 0 ? Array.IndexOf(before, showsBefore) : 1; wornBefore = showsBefore; wornAfter = showsAfter; innerBefore = innerAfter = 0;
            if (layers.Count > 0) { var w = new double[n]; wornBefore = wornAfter = 0; for (int i = 1; i < n; i++) { var a = was[i]; var b = made[i]; w[i] = a.area * 1e6 + a.inner; wornBefore = Math.Max(wornBefore, a.area); wornAfter = Math.Max(wornAfter, b.area); innerBefore = Math.Max(innerBefore, a.inner); innerAfter = Math.Max(innerAfter, b.inner); } if (w.Max() > 0) worst = Array.IndexOf(w, w.Max()); }      // nothing shows: the biggest movement
            var e = new HashSet<(int, int)>(); for (int i = 0; i < tris.Length; i += 3) for (int k = 0; k < 3; k++) { int a = tris[i + k], b = tris[i + (k + 1) % 3]; if (Moves(a) || Moves(b)) e.Add(a < b ? (a, b) : (b, a)); } var edges = e.Where(x => (cloth[x.Item1] - cloth[x.Item2]).Length > 1e-6).ToArray(); stretchBefore = Stretch(edges, bl, br); stretchAfter = Stretch(edges, al, ar);
        }
        bool Moves(int i) { return on[i] > .03; }      // the same threads for every choice, so "before" stays the same number
        /// <summary>How much longer or shorter the threads get: the worst 1% on the chest, in percent.</summary>
        double Stretch((int, int)[] edges, double[] a, double[] b)
        {
            if (edges.Length == 0) return 0; var all = new double[edges.Length * (moves.Count - 1)]; for (int k = 1; k < moves.Count; k++) { var p = Go(cloth, a, b, moves.left[k], moves.right[k]); for (int i = 0; i < edges.Length; i++) { var x = edges[i]; all[(k - 1) * edges.Length + i] = Math.Abs((p[x.Item1] - p[x.Item2]).Length / (cloth[x.Item1] - cloth[x.Item2]).Length - 1); } }
            Array.Sort(all); double at = .99 * (all.Length - 1); int q = (int)at; return 100 * (all[q] + (all[Math.Min(q + 1, all.Length - 1)] - all[q]) * (at - q));
        }
    }

    /// <summary>No mesh can be taken for the body, or more than one. key: the sentence in ClothText.</summary>
    internal class NoBody : BuildError
    {
        public readonly string key; public readonly object[] with; public SkinnedMeshRenderer[] ask;
        public NoBody(string key, params object[] with) : base(ClothText.In(false, key, with), "weights_no_body") { this.key = key; this.with = with; }
    }

    /// <summary>Reads the skin of the chest (or of the Butt, when made with its component) and the garments on it, and works out new weights for the garments that are chosen. Changes nothing itself.</summary>
    internal class ClothesMaker
    {
        public readonly PlotPhysics s; public readonly Skeleton k; public readonly List<SkinnedMeshRenderer> garments = new List<SkinnedMeshRenderer>(), shut = new List<SkinnedMeshRenderer>(), skins = new List<SkinnedMeshRenderer>();      // shut: Unity may not read them
        readonly Transform root; readonly SkinnedMeshRenderer torso; HashSet<Transform> body; readonly HashSet<Transform> moving = new HashSet<Transform>(); readonly Dictionary<string, Transform> names = new Dictionary<string, Transform>(); readonly List<Transform> bone = new List<Transform>(); readonly Dictionary<Transform, int> index = new Dictionary<Transform, int>();
        readonly Dictionary<SkinnedMeshRenderer, SkinCopy.Changed> others = new Dictionary<SkinnedMeshRenderer, SkinCopy.Changed>();      // what the Smooth body weight painting will make of a mesh. Only for the preview: during a build it is already done
        Surface skin; Table skinWeights; bool[] drawn, carries; Tree skinTree; HashSet<(int, int)> rim; Func<Material, bool> isSkin;

        public readonly PlotPhysicsButt butt; public bool OnButt { get { return butt; } }      // null: the chest part
        readonly bool swapped; readonly float left = 1, right = 1;      // Butt: how far the bones go for the skin to go as far as the table says
        /// <summary>b: the Smooth body weight painting, if they still have to be applied (preview; they change the chest only). butt: the part for the Butt instead of the chest.</summary>
        public ClothesMaker(PlotPhysics s, BetterWeights b, PlotPhysicsButt butt = null)
        {
            if (!s.adultConfirmed) throw new BuildError(Builder.Adult, "adult_not_confirmed"); this.s = s; this.butt = butt; root = s.transform; if (butt) { b = null; k = ButtRig.Read(s, s.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>(), butt); var share = ButtRig.SkinTransfer.Measure(k); left = share.Factor(0); right = share.Factor(1); swapped = share.PhysicalSide(0) == 1; }      /* swapped: the build leads the bones of each side by where they are, not by name (RigBuilder) */ else k = Skeleton.Read(s); torso = Body();
            if (b && b.Active) { Take(WeightBuilder.Read(s, b), r => true); var c = s.GetComponentInChildren<ClothesWeights>(true); if (b.clothes && c && c.Chosen.Any()) { var chosen = new HashSet<SkinnedMeshRenderer>(c.Chosen); Take(WeightBuilder.Read(s, b, b.leave), chosen.Contains); } }      // for a chosen garment "before" is what the Smooth body weight painting would do with it
            try { ReadAll(); } finally { foreach (var o in others.Values) UnityEngine.Object.DestroyImmediate(o.mesh); }
        }
        void Take(WeightMaker m, Func<SkinnedMeshRenderer, bool> which)
        {
            foreach (var p in m.parts) if (which(p.skin.r) && p.now.Any(x => x >= 0)) others[p.skin.r] = p.skin.Make(p.now, p.side, m.rig.target, m.rig.rest, t => m.rig.Mine(0, t) || m.rig.Mine(1, t), m.rig.Below, m.rig.Twin);
        }
        /// <summary>
        /// The person's own skin, found as the new weights for the body find it (BodySkin): the mesh that also reaches hands or feet and other parts of the person.
        /// If no mesh does, or two could be it, nothing is done: weights copied from a garment would go the wrong way round.
        /// </summary>
        SkinnedMeshRenderer Body()
        {
            var move = new HashSet<Transform>(k.Driven().SelectMany(b => b.GetComponentsInChildren<Transform>(true))); var called = new HashSet<string>(move.Select(b => b.name));      // an outfit's own armature goes by name
            var choice = s.GetComponentInChildren<ClothesWeights>(true); var chosen = new HashSet<SkinnedMeshRenderer>(choice ? choice.ChosenOn(false).Concat(choice.ChosenOn(true)) : Enumerable.Empty<SkinnedMeshRenderer>());      // declared to be garments
            var all = new List<BodySkin.Piece>(); foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (Skeleton.InClone(r.transform, root) || chosen.Contains(r)) continue; var c = SkinCopy.Read(r); if (c == null) continue;
                all.Add(new BodySkin.Piece { r = r, triangles = c.triangles, bones = c.bones, main = c.Main, points = c.world, breast = c.Sum(b => move.Contains(b) || called.Contains(b.name) ? 1f : 0), place = () => Local(c.world).Select(v => new Vector3(-(float)v.x, (float)v.y, (float)v.z)).ToArray() });
            }
            var said = choice ? all.FirstOrDefault(p => p.r == choice.body) : null; if (said != null) return said.r;      // the answer to "which one is the body?"; anything that cannot be the body is not in the list
            var found = new BodySkin(all, root, (float)Local(new[] { k.chest.position })[0].z - 0.02f);
            if (found.pieces.Count == 0 || !Whole(found.pieces[0]))
            {
                // a body in pieces, or not a humanoid: offer what BodySkin's own fallback looks at, the one that lies under the others first
                float most = all.Count == 0 ? 0 : all.Max(p => p.area); throw new NoBody("no_body") { ask = UnderFirst(all.Where(p => p.area > 0.3f * most).ToArray()) };
            }
            var best = found.pieces[0];
            var rival = all.FirstOrDefault(p => p != best && Whole(p) && Rival(best, p)); if (rival != null) { var two = new[] { best.r, rival.r }; throw new NoBody("two_bodies", Label(best.r, two), Label(rival.r, two)) { ask = two }; }
            return best.r;
        }
        /// <summary>The body lies under its clothes: first the mesh with more of itself under the others than of them under it (moving part, up to 200 points). Four at most.</summary>
        SkinnedMeshRenderer[] UnderFirst(BodySkin.Piece[] may)
        {
            var s = may.Select(p => { var t = (int[])p.triangles.Clone(); for (int i = 0; i < t.Length; i += 3) { t[i + 1] = p.triangles[i + 2]; t[i + 2] = p.triangles[i + 1]; } return new Surface(Local(p.points), t); }).ToArray();
            var normals = s.Select(x => x.Normals()).ToArray(); var trees = s.Select(x => new Tree(x)).ToArray(); var pick = may.Select(p => { var l = p.triangles.Where(v => p.breast[v] > 0.3f).Distinct().ToArray(); return l.Where((v, i) => i % Math.Max(1, l.Length / 200) == 0).ToArray(); }).ToArray();
            Func<int, int, double> under = (i, j) => pick[i].Length == 0 ? 0 : pick[i].Count(v => { double d; return trees[j].Covered(s[i].p[v], normals[i][v], 0.05, 0.002, out d); }) / (double)pick[i].Length;
            var all = Enumerable.Range(0, may.Length).ToArray(); return all.OrderByDescending(i => all.Where(j => j != i).Sum(j => under(i, j) - under(j, i))).ThenByDescending(i => may[i].used).Take(4).Select(i => may[i].r).ToArray();
        }
        /// <summary>Reaches the hands or the feet and at least two more parts of the person.</summary>
        static bool Whole(BodySkin.Piece p) { return p.ends && p.kinds >= 3; }
        /// <summary>As many kinds of parts as the body, at most two of the person's bones fewer, and a fair part of the moving area: it could be the body as well.</summary>
        static bool Rival(BodySkin.Piece best, BodySkin.Piece other) { return other.kinds >= best.kinds && other.human >= best.human - 2 && other.area > 0.3f * best.area; }
        readonly Dictionary<SkinnedMeshRenderer, WornMesh> later = new Dictionary<SkinnedMeshRenderer, WornMesh>();
        void ReadAll()
        {
            foreach (var o in others) later[o.Key] = new WornMesh(o.Key, o.Value.mesh, o.Value.bones); var trunk = Now(torso); body = new HashSet<Transform>(trunk.bones.Where(t => t)); foreach (var b in trunk.bones.Where(t => t).Concat(k.chest.GetComponentsInChildren<Transform>(true))) for (var t = b; t && t != root; t = t.parent) if (!names.ContainsKey(t.name)) names[t.name] = t;
            foreach (var m in k.Driven()) { Index(m); for (var t = m; t && t != k.chest && t != root; t = t.parent) moving.Add(t); } Index(k.chest);      // also a middle bone that both sides hang on

            // the skin: the chest part of the body, and every other mesh that is painted with the same material, such as the pieces of skin an outfit brings
            var follow = Sum(trunk, Shares(s.support, 0, 1)); var paint = new List<Material>(); var mats = torso.sharedMaterials; int biggest = 0; long most = -1; for (int i = 0; i < trunk.mesh.subMeshCount; i++) { var t = trunk.mesh.GetTriangles(i); if (t.LongLength > most) { most = t.LongLength; biggest = i; } if (i < mats.Length && mats[i] && t.Any(x => follow[x] > .01f)) paint.Add(mats[i]); } if (paint.Count == 0 && biggest < mats.Length && mats[biggest]) paint.Add(mats[biggest]);
            var pictures = new HashSet<Texture>(paint.Select(Picture).Where(t => t)); isSkin = m => m && (paint.Contains(m) || Picture(m) && pictures.Contains(Picture(m)));
            var P = new List<Vec>(); var T = new List<int>(); var from = new List<(WornMesh, int)>(); var seen = new List<bool>(); var rest = new List<SkinnedMeshRenderer>();
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.sharedMesh || Skeleton.InClone(r.transform, root)) continue; if (!WornMesh.Readable(r)) { if (r.bones.Any(b => b && moving.Contains(Twin(b)))) shut.Add(r); continue; } if (r != torso && !SkinCopy.Uses(r, OnChest)) continue;
                var m = r == torso ? trunk : null; var t = new List<int>(); int all = 0; for (int i = 0; i < r.sharedMesh.subMeshCount; i++) { int n = (int)r.sharedMesh.GetIndexCount(i); all += n; if (i < r.sharedMaterials.Length && isSkin(r.sharedMaterials[i])) t.AddRange(r.sharedMesh.GetTriangles(i)); }
                if (r != torso && 2 * t.Count < all) { rest.Add(r); continue; } if (t.Count == 0) continue; m = m ?? Now(r); if (r != torso && !Sum(m, Shares(s.support, 0, 1)).Any(x => x > .01f)) continue; skins.Add(r); bool on = Shown(r); int o = P.Count; P.AddRange(Local(m.world)); for (int i = 0; i < m.world.Length; i++) { from.Add((m, i)); seen.Add(on); } for (int i = 0; i < t.Count; i += 3) { T.Add(o + t[i]); T.Add(o + t[i + 2]); T.Add(o + t[i + 1]); }
            }
            int[] map, first; skin = Surface.Weld(P.ToArray(), T.ToArray(), 1e-5, out map, out first); drawn = new bool[first.Length]; foreach (int i in T) if (seen[i]) drawn[map[i]] = true; foreach (var m in from.Select(x => x.Item1).Distinct()) foreach (var b in m.bones) Index(b);
            var w = new Table(first.Length, bone.Count); for (int i = 0; i < first.Length; i++) { var x = from[first[i]]; foreach (var y in x.Item1.Of(x.Item2)) w[i, Index(x.Item1.bones[y.boneIndex])] += y.weight; } skinWeights = w.Strongest(); carries = new bool[bone.Count]; for (int i = 0; i < w.rows; i++) for (int c = 0; c < carries.Length; c++) if (skinWeights[i, c] > 0) carries[c] = true;
            skinTree = new Tree(skin); rim = Edge(skin.t);

            var hot = butt ? Hot(.2) : Zone(s.support, false); var inHot = new HashSet<int>(hot); var chest = new Tree(skin, i => inHot.Contains(skin.t[3 * i]) || inHot.Contains(skin.t[3 * i + 1]) || inHot.Contains(skin.t[3 * i + 2])); var cover = new HashSet<SkinnedMeshRenderer>(butt ? Enumerable.Empty<SkinnedMeshRenderer>() : k.Covering());
            foreach (var r in rest) if (cover.Contains(r) || hot.Length > 0 && On(r, chest) && !(butt && HairOrTail(r))) garments.Add(r);
        }
        static Texture Picture(Material m) { return m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null; }
        bool Shown(SkinnedMeshRenderer r) { return r.enabled && Shown(r.transform); }
        bool Shown(Transform t) { for (; t && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false; return true; }
        bool OnChest(Transform b) { b = Twin(b); return b && (k.chest.IsChildOf(b) && b != root || moving.Contains(b) || k.Driven().Any(b.IsChildOf)); }
        /// <summary>At least twenty points (Butt: forty) lie within 3 cm of skin that moves.</summary>
        bool On(SkinnedMeshRenderer r, Tree chest) { var p = Local(Now(r).world); int step = Math.Max(1, p.Length / 4000), n = 0, need = butt ? 40 : 20; for (int i = 0; i < p.Length; i += step) { int t; Vec q; if (chest.Closest(p[i], out t, out q) < .03 && (n += step) >= need) return true; } return false; }
        /// <summary>Skin that takes more than this of the movement.</summary>
        int[] Hot(double over) { var f = Follow(skinWeights, Shares(Support.None, 0, 1)); return Enumerable.Range(0, f.Length).Where(i => f[i] > over).ToArray(); }
        static readonly System.Text.RegularExpressions.Regex Hanging = new System.Text.RegularExpressions.Regex("tail|hair|wing|(^|[^a-z])ears?([^a-z]|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        /// <summary>Hair, a tail, wings or ears, by the mesh's name or by the bones that carry it.</summary>
        bool HairOrTail(SkinnedMeshRenderer r) { if (Hanging.IsMatch(r.name)) return true; var m = Now(r); var named = m.bones.Select(b => b && Hanging.IsMatch(b.name)).ToArray(); if (!named.Contains(true)) return false; int n = 0; for (int i = 0; i < m.own.Length; i++) { float w = 0; foreach (var x in m.Of(i)) if (named[x.boneIndex]) w += x.weight; if (w > .5f) n++; } return n > .5 * m.own.Length; }      /* most of it: a garment that only has a tail or ears on it stays */
        WornMesh Now(SkinnedMeshRenderer r) { WornMesh m; return later.TryGetValue(r, out m) ? m : new WornMesh(r); }

        /// <summary>The avatar's own bone a garment's bone stands for: itself or the one with the same name. Outfits are often merged later in the build.</summary>
        Transform Twin(Transform b) { Transform t; return !b || body.Contains(b) || b.IsChildOf(k.chest) ? b : names.TryGetValue(b.name, out t) ? t : b; }
        int Index(Transform b) { b = Twin(b); if (!b) b = root; int i; if (!index.TryGetValue(b, out i)) { index[b] = i = bone.Count; bone.Add(b); } return i; }
        /// <summary>The part of a side's movement each bone makes (0 = left, 1 = right; both sides given: the sum).</summary>
        Func<Transform, double> Shares(Support p, params int[] sides) { var l = sides.SelectMany(i => k.outputs[i]).Where(o => !butt || !k.hipThigh.Contains(o)).GroupBy(o => o.bone).ToDictionary(g => g.Key, g => butt ? 1.0 : g.First().Part(p)); /* Butt: the helpers at the thigh are not the Butt */ return b =>
            {
                bool swapped = false;      // the step to the avatar's own bone is made once, from there on only real parents: a parent named like its child would lead back down for ever
                for (var t = b; t && t != root; t = t.parent) { if (!swapped) { var u = Twin(t); swapped = u != t; t = u; if (!t || t == root) break; } double f; if (l.TryGetValue(t, out f)) return f; }
                return 0;
            }; }
        static float[] Sum(WornMesh m, Func<Transform, double> f) { var per = m.bones.Select(b => b ? (float)f(b) : 0).ToArray(); var o = new float[m.own.Length]; for (int i = 0; i < o.Length; i++) foreach (var x in m.Of(i)) o[i] += x.weight * per[x.boneIndex]; return o; }
        double[] Follow(Table w, Func<Transform, double> f) { var per = Enumerable.Range(0, w.columns).Select(i => f(bone[i])).ToArray(); var o = new double[w.rows]; for (int i = 0; i < o.Length; i++) for (int c = 0; c < per.Length; c++) o[i] += w[i, c] * per[c]; return o; }
        /// <summary>To the maths' axes: x to the body's left, y up, z forward, on a body 1.70 m tall. That mirrors, so triangles are turned round.</summary>
        Vec[] Local(Vector3[] w) { var q = Quaternion.Inverse(root.rotation); var o = root.position; float f = 1 / k.Scale; return w.Select(p => { var v = q * (p - o) * f; return new Vec(-v.x, v.y, v.z); }).ToArray(); }
        public Vector3 World(Vec v) { return root.position + root.rotation * new Vector3((float)-v.x, (float)v.y, (float)v.z) * k.Scale; }
        static HashSet<(int, int)> Edge(int[] t) { var n = new Dictionary<(int, int), int>(); for (int i = 0; i < t.Length; i += 3) for (int j = 0; j < 3; j++) { int a = t[i + j], b = t[i + (j + 1) % 3]; var e = a < b ? (a, b) : (b, a); int c; n.TryGetValue(e, out c); n[e] = c + 1; } return new HashSet<(int, int)>(n.Where(e => e.Value == 1).Select(e => e.Key)); }
        int[] Zone(Support p, bool onlyDrawn) { var f = Follow(skinWeights, Shares(p, 0, 1)); return Enumerable.Range(0, f.Length).Where(i => f[i] > .01 && (!onlyDrawn || drawn[i])).ToArray(); }

        /// <summary>The support this garment is linked to in the main component. Without a link: the firmest of the linked garments that are worn in the scene now, as in the game, else the normal one.</summary>
        /// <summary>With the parent's name behind it where another garment is called the same.</summary>
        public static string Label(SkinnedMeshRenderer r, IEnumerable<SkinnedMeshRenderer> all) { return r.transform.parent && all.Any(x => x && x != r && x.name == r.name) ? r.name + " (" + r.transform.parent.name + ")" : r.name; }
        public Support SupportOf(SkinnedMeshRenderer r) { if (butt) return Support.None; if (s.light) return s.support; var c = s.clothes.Where(x => x != null && x.item && r.transform.IsChildOf(x.item.transform)).OrderByDescending(x => { int n = 0; for (var t = x.item.transform; t; t = t.parent) n++; return n; }).FirstOrDefault(); var worn = s.clothes.Where(x => x != null && x.item && Shown(x.item.transform)).Select(x => x.support).ToList(); if (c != null) worn.Add(c.support); return worn.Count > 0 ? worn.Max() : s.support; }      // the firmest worn with it, as in the build

        /// <summary>New weights for one garment, before they are put on a mesh.</summary>
        class Work2 { public WornMesh m; public int[] map; public Surface cloth; public Table was, made, like; public string note = ""; public bool hardly, loose; }
        SkinnedMeshRenderer keptFor; Work2 kept;      // from Cut to the Look that follows it, so the weights are not worked out twice
        Work2 Weigh(SkinnedMeshRenderer r, ClothWay way)
        {
            if (kept != null && keptFor == r && way == ClothWay.Follow) { var k2 = kept; kept = null; return k2; }
            var o = new Work2 { m = new WornMesh(r) }; var t = new int[o.m.triangles.Length]; for (int i = 0; i < t.Length; i += 3) { t[i] = o.m.triangles[i]; t[i + 1] = o.m.triangles[i + 2]; t[i + 2] = o.m.triangles[i + 1]; } int[] first; o.cloth = Surface.Weld(Local(o.m.world), t, 1e-5, out o.map, out first); o.was = Rows(o.m, first); if (!(Area(o.cloth.p, o.cloth.t).Sum() > 0)) { o.note = "failed"; return o; } if (way == ClothWay.Leave) return o;
            Func<Transform, double> l = Shares(s.support, 0), rr = Shares(s.support, 1); int n = bone.Count; var sw = Wide(skinWeights, n); var driven = new HashSet<Transform>(k.Driven()); Func<int, bool> has = c => c < carries.Length && carries[c]; var breast = Enumerable.Range(0, n).Where(c => (has(c) || driven.Contains(bone[c])) && (l(bone[c]) > 0 || rr(bone[c]) > 0)).ToArray(); int chest = Index(k.chest); var own = Enumerable.Range(0, n).Select(c => !has(c) && (butt ? !breast.Contains(c) : !moving.Contains(bone[c])) && c != chest).ToArray();

            // nothing below it: most of its chest part is closest to an open edge of the skin
            var f = Follow(o.was, Shares(s.support, 0, 1)); Vec[] tips = butt ? new Vec[0] : Local(new[] { k.Tip(0), k.Tip(1) }); var size = Area(o.cloth.p, o.cloth.t); double on = 0, off = 0; for (int i = 0; i < size.Length; i++) if (f[i] > .1 || tips.Any(q => (q - o.cloth.p[i]).Length < .06)) { int x; Vec q; skinTree.Closest(o.cloth.p[i], out x, out q); if (x < 0 || AtRim(x, q)) off += size[i]; else on += size[i]; } if (on == 0 && off == 0)      // none of the moving part's weight on it: go by where it lies
            {
                var share = Follow(skinWeights, Shares(Support.None, 0, 1)); for (int i = 0; i < size.Length; i++) { int x; Vec q; double d = skinTree.Closest(o.cloth.p[i], out x, out q); if (x < 0 || d >= .1 || share[skin.t[3 * x]] * q.x + share[skin.t[3 * x + 1]] * q.y + share[skin.t[3 * x + 2]] * q.z <= .1) continue; if (AtRim(x, q)) off += size[i]; else on += size[i]; }
                if (on == 0 && off == 0) { o.note = "bare"; return o; }
            }
            if (off >= on) { o.note = "cut"; return o; }
            o.loose = Hardly(o, own); o.hardly = butt && o.loose;
            try
            {
                var a = ClothWeights.Transfer(o.cloth, skin, sw); o.made = ClothWeights.BreastOnly(o.was, a.weights.Strongest(), breast, chest, own); o.like = o.made; if (way == ClothWay.Stiff) o.made = ClothWeights.Stiff(o.made, o.cloth, a.distance, breast); o.made = o.made.Strongest(); Guard(o);
            }
            catch (InvalidOperationException) { o.note = "failed"; }      // no point of the garment has skin that belongs to it
            return o;
        }
        /// <summary>The body under it is cut away, so there is nothing to copy from. Much quicker to find out than the whole look.</summary>
        public bool Cut(SkinnedMeshRenderer r) { kept = null; var g = Weigh(r, ClothWay.Follow); keptFor = r; kept = g; return g.note == "cut"; }
        /// <summary>Over the skin that moves: the cloth, how much of it stands more than 1.5 cm off, and how much its own bones carry. See ClothCount.Loose.</summary>
        bool Hardly(Work2 g, bool[] own)
        {
            var share = Follow(skinWeights, Shares(Support.None, 0, 1)); var size = Area(g.cloth.p, g.cloth.t); double all = 0, off = 0, held = 0;
            for (int i = 0; i < size.Length; i++)
            {
                int t; Vec q; double d = skinTree.Closest(g.cloth.p[i], out t, out q); if (t < 0 || d >= .1 || share[skin.t[3 * t]] * q.x + share[skin.t[3 * t + 1]] * q.y + share[skin.t[3 * t + 2]] * q.z <= .1) continue;
                all += size[i]; if (d > .015) off += size[i]; for (int c = 0; c < g.was.columns && c < own.Length; c++) if (own[c]) held += size[i] * g.was[i, c];
            }
            return ClothCount.Loose(all, off, held, butt);
        }
        /// <summary>The weights without a choice: the garment's own, or what the Smooth body weight painting make of them.</summary>
        Table Before(SkinnedMeshRenderer r, Work2 g) { WornMesh x; if (!later.TryGetValue(r, out x)) return g.was; var first = new int[g.cloth.p.Length]; for (int i = g.map.Length - 1; i >= 0; i--) first[g.map[i]] = i; return Rows(x, first); }
        bool AtRim(int triangle, Vec q) { var v = new[] { q.x, q.y, q.z }; for (int i = 0; i < 3; i++) if (v[i] < 1e-9) { int a = skin.t[3 * triangle + (i + 1) % 3], b = skin.t[3 * triangle + (i + 2) % 3]; if (rim.Contains(a < b ? (a, b) : (b, a))) return true; } return false; }
        Table Rows(WornMesh m, int[] first) { var ix = m.bones.Select(Index).ToArray(); var t = new Table(first.Length, bone.Count); for (int i = 0; i < first.Length; i++) foreach (var x in m.Of(first[i])) t[i, ix[x.boneIndex]] += x.weight; return t.Strongest(); }
        static Table Wide(Table t, int columns) { if (t.columns == columns) return t; var o = new Table(t.rows, columns); for (int i = 0; i < t.rows; i++) for (int c = 0; c < t.columns; c++) o[i, c] = t[i, c]; return o; }
        /// <summary>The surface that belongs to each point, in square centimetres.</summary>
        static double[] Area(Vec[] p, int[] t) { var a = new double[p.Length]; for (int i = 0; i < t.Length; i += 3) { double x = Vec.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]).Length / 6 * 1e4; a[t[i]] += x; a[t[i + 1]] += x; a[t[i + 2]] += x; } return a; }

        readonly Dictionary<SkinnedMeshRenderer, Layered> points = new Dictionary<SkinnedMeshRenderer, Layered>(); readonly Dictionary<long, int> order = new Dictionary<long, int>();
        Layered Points(SkinnedMeshRenderer r)
        {
            Layered o; if (points.TryGetValue(r, out o)) return o; var g = Weigh(r, ClothWay.Leave); var chestSkin = Follow(skinWeights, Shares(s.support, 0, 1)); return points[r] = Layered.Of(g.cloth, skin, skin.Normals(), skinTree, chestSkin);
        }
        /// <summary>1: a lies under b. -1: b lies under a. 0: neither.</summary>
        int Order(SkinnedMeshRenderer a, SkinnedMeshRenderer b) { long key = ((long)a.GetInstanceID() << 32) ^ (uint)b.GetInstanceID(); int o; if (!order.TryGetValue(key, out o)) order[key] = o = ClothLayers.Order(Points(a), Points(b)); return o; }
        /// <summary>The worn garments that lie over or under this one on the chest, directly or through a third.</summary>
        public List<SkinnedMeshRenderer> Partners(SkinnedMeshRenderer r)
        {
            var all = garments.Where(x => x && x != r && Shown(x) && WornMesh.Readable(x)).ToList(); if (!garments.Contains(r) || !Shown(r)) return new List<SkinnedMeshRenderer>(); all.Insert(0, r);
            return ClothLayers.Reach(0, all.Count, (a, b) => Order(all[a], all[b]) != 0).Select(i => all[i]).ToList();
        }
        readonly Dictionary<SkinnedMeshRenderer, bool> hangs = new Dictionary<SkinnedMeshRenderer, bool>(); double[] skinOwn;
        /// <summary>Hangs on the chest bone alone, going by its own weights.</summary>
        public bool Hangs(SkinnedMeshRenderer r)
        {
            bool o; if (hangs.TryGetValue(r, out o)) return o; var g = Weigh(r, ClothWay.Leave); if (skinOwn == null) { skinOwn = Follow(skinWeights, Shares(s.support, 0, 1)); }
            var first = new int[g.cloth.p.Length]; for (int i = g.map.Length - 1; i >= 0; i--) first[g.map[i]] = i; var own = Sum(g.m, Shares(s.support, 0, 1)); var on = Sum(g.m, b => OnChest(b) ? 1 : 0);
            return hangs[r] = ClothLayers.Hangs(g.cloth.p, first.Select(i => (double)own[i]).ToArray(), first.Select(i => on[i] >= 0.05f).ToArray(), skin, skinOwn, skinTree);
        }
        List<SkinnedMeshRenderer> Listed() { return garments.Where(x => x && Shown(x) && WornMesh.Readable(x) && !skins.Contains(x)).ToList(); }
        /// <summary>The garments the window asks about: "follow too, or stay stiff?"</summary>
        public List<SkinnedMeshRenderer> Asked(ClothesWeights c) { var all = Listed(); return ClothLayers.Asked(all.Count, (a, b) => Order(all[a], all[b]) != 0, i => Hangs(all[i]), i => (int)c.Of(all[i], OnButt)).Select(i => all[i]).ToList(); }

        /// <summary>
        /// The partners that are set too when a garment goes from "Leave as it is" to "Follow the skin": those still left as they are, except those that hang on the chest
        /// bone alone and loose ones or ones with bones of their own, which are never changed by themselves.
        /// </summary>
        List<SkinnedMeshRenderer> Also(ClothesWeights c, SkinnedMeshRenderer r)
        {
            var all = Listed(); int at = all.IndexOf(r); if (at < 0 || c && c.Of(r, OnButt) != ClothWay.Leave) return new List<SkinnedMeshRenderer>();
            return ClothLayers.AlsoSet(at, all.Count, (a, b) => Order(all[a], all[b]) != 0, i => Hangs(all[i]), i => c ? (int)c.Of(all[i], OnButt) : 0).Select(i => all[i]).Where(p => !Loose(p)).ToList();
        }
        readonly Dictionary<SkinnedMeshRenderer, bool> looseOf = new Dictionary<SkinnedMeshRenderer, bool>();
        bool Loose(SkinnedMeshRenderer r) { bool o; if (!looseOf.TryGetValue(r, out o)) looseOf[r] = o = Weigh(r, ClothWay.Follow).loose; return o; }

        /// <summary>Sets the choice and returns the partners set with it (Also). Any other change than from "Leave as it is" to "Follow the skin" touches only this garment.</summary>
        public List<SkinnedMeshRenderer> Choose(ClothesWeights c, SkinnedMeshRenderer r, ClothWay way)
        {
            var also = way == ClothWay.Follow ? Also(c, r) : new List<SkinnedMeshRenderer>();
            c.Set(r, way, OnButt); foreach (var p in also) c.Set(p, ClothWay.Follow, OnButt); return also;
        }

        /// <summary>Before and after for one garment. Before is what "Leave as it is" gives, which includes the Smooth body weight painting if they are on. For "Leave as it is", after shows what "Follow the skin" would do.</summary>
        public ClothLook Look(SkinnedMeshRenderer r, ClothWay way, ICollection<SkinnedMeshRenderer> with = null)
        {
            var o = new ClothLook { mesh = r, way = way == ClothWay.Leave ? ClothWay.Follow : way, support = SupportOf(r), off = !Shown(r) }; if (!WornMesh.Readable(r)) { o.note = "shut"; return o; } var g = Weigh(r, o.way); o.note = g.note; o.hardly = g.hardly; o.loose = g.loose; var was = Before(r, g); var made = g.made ?? (g.note == "keys" || g.note == "unsound" ? was : g.was);
            Func<Transform, double> l = Shares(o.support, 0), rr = Shares(o.support, 1); o.moves = butt ? ClothMoves.ForButt(butt, left, right, swapped) : ClothMoves.For(s, o.support); o.cloth = g.cloth.p; o.tris = g.cloth.t; o.skin = skin.p; o.bl = Follow(was, l); o.br = Follow(was, rr); o.al = Follow(made, l); o.ar = Follow(made, rr); var like = g.like ?? was; double[] kl = Follow(like, l), kr = Follow(like, rr); o.on = Enumerable.Range(0, kl.Length).Select(i => Math.Max(Math.Max(o.bl[i], o.br[i]), Math.Max(kl[i], kr[i]))).ToArray(); o.sl = Follow(skinWeights, l); o.sr = Follow(skinWeights, rr);
            var zone = Zone(o.support, true); var inZone = new HashSet<int>(zone); var st = new List<int>(); for (int i = 0; i < skin.t.Length; i += 3) { int a = skin.t[i], b = skin.t[i + 1], c = skin.t[i + 2]; if (drawn[a] && drawn[b] && drawn[c] && (inZone.Contains(a) || inZone.Contains(b) || inZone.Contains(c))) { st.Add(a); st.Add(b); st.Add(c); } } o.skinTris = st.ToArray(); o.area = Area(skin.p, o.skinTris); zone = zone.Where(i => o.area[i] > 0).ToArray();
            var all = Zone(o.support, false); Vec lo = new Vec(1e9, 1e9, 1e9), hi = lo * -1; foreach (var q in all.Select(i => skin.p[i]).Concat(butt ? new Vec[0] : Local(new[] { k.Tip(0), k.Tip(1) }))) { lo = new Vec(Math.Min(lo.x, q.x), Math.Min(lo.y, q.y), Math.Min(lo.z, q.z)); hi = new Vec(Math.Max(hi.x, q.x), Math.Max(hi.y, q.y), Math.Max(hi.z, q.z)); }
            const double wide = .08; Func<Vec, bool> close = q => q.x > lo.x - wide && q.x < hi.x + wide && q.y > lo.y - wide && q.y < hi.y + wide && q.z > lo.z - wide && q.z < hi.z + wide; var near = new List<int>(); for (int i = 0; i < o.tris.Length; i += 3) if (close(o.cloth[o.tris[i]]) || close(o.cloth[o.tris[i + 1]]) || close(o.cloth[o.tris[i + 2]])) { near.Add(o.tris[i]); near.Add(o.tris[i + 1]); near.Add(o.tris[i + 2]); } o.near = near.ToArray();
            var choice = s.GetComponentInChildren<ClothesWeights>(true); o.partners.AddRange(Partners(r)); bool asked = way != ClothWay.Leave;
            if (!asked) o.assumed.AddRange(with ?? (IEnumerable<SkinnedMeshRenderer>)Also(choice, r));      // not chosen yet: "after" shows what ticking would do, or what the button would set
            Func<SkinnedMeshRenderer, ClothWay> chosen = x => { var c = choice ? choice.Of(x, OnButt) : ClothWay.Leave; return c == ClothWay.Leave && o.assumed.Contains(x) ? ClothWay.Follow : c; };
            foreach (var other in garments.Where(q => q != r && Shown(q)))
            {
                var h = Weigh(other, chosen(other)); var hw = Before(other, h); var hm = chosen(other) != ClothWay.Leave && h.made != null ? h.made : hw; var has = o.assumed.Contains(other) ? hw : hm;      /* left as it is, "before" is today: the others with their choices */ var part = new List<int>(); for (int i = 0; i < h.cloth.t.Length; i += 3) if (close(h.cloth.p[h.cloth.t[i]]) || close(h.cloth.p[h.cloth.t[i + 1]]) || close(h.cloth.p[h.cloth.t[i + 2]])) { part.Add(h.cloth.t[i]); part.Add(h.cloth.t[i + 1]); part.Add(h.cloth.t[i + 2]); }
                if (part.Count > 0) o.layers.Add(new ClothLook.Layer { mesh = other, name = other.name, cloth = h.cloth.p, near = part.ToArray(), bl = Follow(asked ? hw : has, l), br = Follow(asked ? hw : has, rr), al = Follow(hm, l), ar = Follow(hm, rr) });
            }

            // at rest: which skin is covered (only that can come through), and which lies in front of the cloth. Right at an open edge a point is neither
            double[] depth; var hid = ClothLook.Hidden(o.cloth, o.near, skin.p, o.skinTris, zone, out depth); var hem = Edge(o.near).SelectMany(e => new[] { e.Item1, e.Item2 }).Distinct().Select(i => o.cloth[i]).ToArray(); var watch = new List<int>(); var outside = new List<int>(); for (int i = 0; i < zone.Length; i++) { if (!hid[i]) { if (depth[i] > 0) outside.Add(zone[i]); if (depth[i] > .002) o.inFront += o.area[zone[i]]; continue; } var q = skin.p[zone[i]]; if (hem.Any(e => (e - q).Length <= .006)) continue; watch.Add(zone[i]); o.covered += o.area[zone[i]]; } o.watch = watch.ToArray(); o.outside = outside.ToArray();
            o.watchAll = new int[o.layers.Count + 1][]; o.watchAll[0] = o.watch;
            for (int gi = 0; gi < o.layers.Count; gi++)
            {
                var x = o.layers[gi]; double[] d2; var under = ClothLook.Hidden(x.cloth, x.near, skin.p, o.skinTris, zone, out d2); var rim = Edge(x.near).SelectMany(e => new[] { e.Item1, e.Item2 }).Distinct().Select(i => x.cloth[i]).ToArray();
                o.watchAll[gi + 1] = zone.Where((i, k) => under[k] && !rim.Any(e => (e - skin.p[i]).Length <= .006)).ToArray();
            }
            var mine = new List<int> { -1 }; for (int gi = 0; gi < o.layers.Count; gi++) if (o.partners.Contains(o.layers[gi].mesh)) mine.Add(gi);
            Func<int, SkinnedMeshRenderer> of = i => i < 0 ? r : o.layers[i].mesh;
            foreach (int i in mine) foreach (int j in mine) if (i != j && Order(of(i), of(j)) > 0)
            {
                var inner = Points(of(i)); var outer = i == j ? null : j < 0 ? o.cloth : o.layers[j].cloth; var near2 = j < 0 ? o.near : o.layers[j].near;
                var seen = ClothLayers.Covered(inner, outer, near2, new HashSet<int>(Edge(near2).SelectMany(e => new[] { e.Item1, e.Item2 }))); if (seen.Length > 0) o.pairs.Add(new ClothLook.Pair { inner = i, outer = j, points = inner, watch = seen });
            }
            if (o.note == "" && o.inFront > 20 && o.inFront > .1 * (o.inFront + o.covered)) o.note = "inside"; else if (o.note == "" && o.covered < 5) o.note = "bare"; o.Count(); return o;
        }

        /// <summary>The changed copy of a garment, or null with the reason (a key of ClothText) if it stays as it is.</summary>
        /// <summary>The garment's own entry for a bone of the avatar. A bone it does not know yet holds it where its most used bone does.</summary>
        Dictionary<int, int> Slots(WornMesh m, out int most)
        {
            var of = new Dictionary<int, int>(); var use = new double[m.bones.Length]; foreach (var x in m.w) use[x.boneIndex] += x.weight; most = Array.IndexOf(use, use.Max());
            foreach (int i in Enumerable.Range(0, m.bones.Length).OrderByDescending(i => use[i])) if (m.bones[i]) { int c = Index(m.bones[i]); if (!of.ContainsKey(c)) of[c] = i; }
            return of;
        }
        static bool Differs(Table made, Table was, int row) { for (int c = 0; c < made.columns; c++) if (Math.Abs(made[row, c] - (c < was.columns ? was[row, c] : 0)) > .002) return true; return false; }
        static int[] Top(Table made, int row) { return Enumerable.Range(0, made.columns).Where(c => made[row, c] > 1e-5).OrderByDescending(c => made[row, c]).ThenBy(c => c).Take(4).ToArray(); }
        /// <summary>
        /// Whether the upload would break at any point that gets new weights: they do not add up to 1, old or new bones blend to no volume or to no finite matrix,
        /// the new one under a tenth of the old or turned inside out, or a shape key would move the point more than .1% differently (the correction of the rest position
        /// holds only for the sliders as they are now). One such point and the whole garment stays as it is: points that keep their weights beside points that change
        /// would pull the edges between them apart.
        /// </summary>
        void Guard(Work2 g)
        {
            var m = g.m; int most; var of = Slots(m, out most); bool[] keyed = null;
            for (int i = 0; i < m.own.Length; i++)
            {
                int row = g.map[i]; if (m.start[i + 1] == m.start[i] || !Differs(g.made, g.was, row)) continue;
                double sum = 0; for (int c = 0; c < g.made.columns; c++) sum += g.made[row, c]; bool sound = Math.Abs(sum - 1) <= 1e-4;
                if (sound)
                {
                    var top = Top(g.made, row); double four = top.Sum(c => g.made[row, c]); var now = Matrix4x4.zero;
                    foreach (int c in top) { int at; var q = of.TryGetValue(c, out at) ? m.skin[at] : bone[c].localToWorldMatrix * (bone[c].worldToLocalMatrix * m.skin[most]); for (int k = 0; k < 16; k++) now[k] += q[k] * (float)(g.made[row, c] / four); }      // a bone new to the garment: as its bind pose will be written
                    var old = WornMesh.Blend(m.Of(i), m.skin); sound = Sound(old) && Sound(now) && now.determinant / old.determinant >= .1f;
                    if (sound && !Same(old, now)) { if (keyed == null) keyed = Keyed(m.mesh); if (keyed[i]) { g.note = "keys"; g.made = null; return; } }
                }
                if (!sound) { g.note = "unsound"; g.made = null; return; }
            }
        }
        /// <summary>Finite, with some volume, and so its inverse.</summary>
        static bool Sound(Matrix4x4 a) { if (!Finite(a) || !(Math.Abs(a.determinant) > 1e-12f)) return false; var b = a.inverse; return Finite(b) && b.determinant != 0; }
        static bool Finite(Matrix4x4 a) { for (int k = 0; k < 16; k++) if (float.IsNaN(a[k]) || float.IsInfinity(a[k])) return false; return true; }
        static bool Same(Matrix4x4 a, Matrix4x4 b) { foreach (var v in new[] { Vector3.right, Vector3.up, Vector3.forward }) { var x = a.MultiplyVector(v); if ((b.MultiplyVector(v) - x).magnitude > .001f * x.magnitude) return false; } return true; }
        static bool[] Keyed(Mesh mesh)
        {
            var o = new bool[mesh.vertexCount]; var d = new Vector3[o.Length];
            for (int s = 0; s < mesh.blendShapeCount; s++) for (int f = 0; f < mesh.GetBlendShapeFrameCount(s); f++) { mesh.GetBlendShapeFrameVertices(s, f, d, null, null); for (int i = 0; i < o.Length; i++) if (d[i].sqrMagnitude > 1e-12f) o[i] = true; }
            return o;
        }
        public SkinCopy.Changed Make(SkinnedMeshRenderer r, ClothWay way, out string note)
        {
            note = ""; if (way == ClothWay.Leave) return null; if (!WornMesh.Readable(r)) { note = "shut"; return null; } if (skins.Contains(r)) { note = "skin"; return null; } var g = Weigh(r, way); note = g.note; if (note != "") return null; var m = g.m; var made = g.made; var was = g.was;
            var bones = m.bones.ToList(); var bind = m.mesh.bindposes.ToList(); var at = m.skin.ToList(); int most; var of = Slots(m, out most);
            Func<int, int> slot = c => { int i; if (of.TryGetValue(c, out i)) return i; of[c] = i = bones.Count; bones.Add(bone[c]); at.Add(at[most]); bind.Add(bone[c].worldToLocalMatrix * at[most]); return i; };      // a bone the garment did not know yet holds it exactly where it is
            var per = new byte[m.own.Length]; var all = new List<BoneWeight1>(m.w.Length); var v = (Vector3[])m.own.Clone(); int n = 0, moved = 0;
            for (int i = 0; i < m.own.Length; i++)
            {
                int row = g.map[i]; var a = m.Of(i).ToList(); double diff = 0; for (int c = 0; c < made.columns; c++) diff = Math.Max(diff, Math.Abs(made[row, c] - (c < was.columns ? was[row, c] : 0)));
                if (diff > .002 && a.Count > 0)
                {
                    var top = Top(made, row); double sum = top.Sum(c => made[row, c]); a = top.Select(c => new BoneWeight1 { boneIndex = slot(c), weight = (float)(made[row, c] / sum) }).ToList(); n++;
                    var t = WornMesh.Blend(a, at); if ((t.MultiplyPoint3x4(m.shaped[i]) - m.world[i]).magnitude > 2e-5f) { v[i] = t.inverse.MultiplyPoint3x4(m.world[i]) - (m.shaped[i] - m.own[i]); moved++; }      // bones that were moved or scaled by hand
                }
                per[i] = (byte)a.Count; all.AddRange(a);
            }
            if (n == 0) { note = "same"; return null; } var copy = UnityEngine.Object.Instantiate(m.mesh); copy.name = m.mesh.name; if (moved > 0) copy.vertices = v; copy.bindposes = bind.ToArray(); using (var x = new NativeArray<byte>(per, Allocator.Temp)) using (var y = new NativeArray<BoneWeight1>(all.ToArray(), Allocator.Temp)) copy.SetBoneWeights(x, y); return new SkinCopy.Changed { mesh = copy, bones = bones.ToArray(), vertices = n, reshaped = moved };
        }
    }

    /// <summary>
    /// The build step. It runs on the uploaded copy right after the Smooth body weight painting (so a garment follows the skin as it will be) and before the main step,
    /// which takes its settings off the copy. The Smooth body weight painting skip every garment that is chosen here, so none is changed twice.
    /// </summary>
    internal static class ClothesBuilder
    {
        static ClothesWeights On(Component s) { return s.GetComponentInChildren<ClothesWeights>(true); }
        public static List<SkinnedMeshRenderer> Leave(PlotPhysics s, IEnumerable<SkinnedMeshRenderer> leave) { var c = On(s); return c ? leave.Concat(c.Chosen).Distinct().ToList() : leave.ToList(); }
        /// <summary>Whether this garment is set to Follow the skin or Keep stiff.</summary>
        public static bool Chosen(SkinnedMeshRenderer r) { var c = r.GetComponentInParent<ClothesWeights>(true); return c && c.Of(r) != ClothWay.Leave; }
        /// <summary>Changes when a choice changes.</summary>
        public static string Key(Component s) { var c = On(s); return c ? Key(c.garments) + (c.butt.Count > 0 ? ";" + Key(c.butt) : "") : ""; }
        static string Key(List<ClothChoice> l) { return string.Join(",", l.Where(g => g != null && g.mesh).Select(g => g.mesh.GetInstanceID() + ":" + (int)g.way)); }
        public static string Said(GameObject avatar) { string t; return said.TryGetValue(avatar.GetInstanceID(), out t) ? t : "all left as they are"; }
        static readonly Dictionary<int, string> said = new Dictionary<int, string>();

        public static bool TryBuild(GameObject avatar, string destination = null)
        {
            var c = avatar.GetComponentInChildren<ClothesWeights>(true); if (!c) return true; var butt = avatar.GetComponent<PlotPhysicsButt>(); bool chest = !butt || butt.chest, onButt = butt && c.ChosenOn(true).Any(); if (!chest && !onButt) { said[avatar.GetInstanceID()] = "the chest does not move, nothing changed"; UnityEngine.Object.DestroyImmediate(c); return true; } var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var s = avatar.GetComponent<PlotPhysics>(); if (s && FinishedCopy.IsMarked(avatar)) throw new BuildError(new Problem("finished_copy").Message, "finished_copy"); var text = new List<string>();
                if (s && chest && c.Chosen.Any()) Part(avatar, c, s, null, destination, text);
                if (s && onButt) Part(avatar, c, s, butt, destination, text);      // after the chest, on the meshes as that left them
                if (text.Count > 0)
                {
                    said[avatar.GetInstanceID()] = string.Join("; ", text) + ", " + clock.ElapsedMilliseconds + " ms"; Debug.Log("[" + ToolInfo.Name + "] " + avatar.name + ": Fix outfit weight painting: " + said[avatar.GetInstanceID()] + ".", avatar);
                }
                UnityEngine.Object.DestroyImmediate(c); return true;
            }
            catch (NoBody e) { Builder.Failed(avatar, Problem.With("clothes_failed", ClothText.In(false, e.key, e.with))); }
            catch (BuildError e) { Builder.Failed(avatar, Problems.From(e)); }
            catch (Problem e) { Builder.Failed(avatar, e); }
            catch (Exception e) { Debug.LogException(e, avatar); Builder.Failed(avatar, Problem.With("clothes_failed", e.GetType().Name + ": " + e.Message)); }
            if (!Application.isPlaying && destination == null) WeightBuilder.DeleteAll(); return false;
        }
        /// <summary>One part of the body: all its garments are worked out first, then put on, so none depends on another.</summary>
        static void Part(GameObject avatar, ClothesWeights c, PlotPhysics s, PlotPhysicsButt butt, string destination, List<string> text)
        {
            bool onButt = butt; var chosen = c.ChosenOn(onButt).ToArray();
            var stranger = chosen.FirstOrDefault(r => !r.transform.IsChildOf(avatar.transform)); if (stranger) throw new BuildError("\"" + stranger.name + "\" in the list of Fix outfit weight painting (" + (onButt ? "Butt" : "chest") + ") is not part of this avatar. Take it out of the list.", "garment_outside_avatar", stranger.name);
            var m = new ClothesMaker(s, null, butt); var ready = new List<(SkinnedMeshRenderer, SkinCopy.Changed)>();
            foreach (var r in chosen) { string note; var o = m.Make(r, c.Of(r, onButt), out note); if (o != null) ready.Add((r, o)); else if (note != "same") Debug.LogWarning("[" + ToolInfo.Name + "] " + avatar.name + ": " + r.name + ": left as it is. " + ClothText.In(false, note), avatar); text.Add(r.name + (onButt ? " (Butt) " : " ") + (o == null ? "left as it is (" + note + ")" : (c.Of(r, onButt) == ClothWay.Stiff ? "kept stiff, " : "copied from the body, ") + o.vertices + " points changed")); }
            foreach (var x in ready) { WeightBuilder.Keep(x.Item2.mesh, destination); x.Item1.sharedMesh = x.Item2.mesh; x.Item1.bones = x.Item2.bones; }
        }
    }
}
