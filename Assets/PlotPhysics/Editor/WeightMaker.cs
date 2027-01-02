using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>What the weight step needs to know about the avatar's bones. Made from the main tool's own reading, or by hand in tests.</summary>
    internal class WeightRig
    {
        public Transform root; public float scale = 1;                               // body height / 1.70
        public Transform[] target = new Transform[2], rest = new Transform[2];       // left, right: the bone with the whole movement, and the chest bone it hangs on. No target = the avatar has no breast bones
        public Dictionary<Transform, float> part = new Dictionary<Transform, float>();   // bones the rig moves -> part of the movement
        public HashSet<Transform>[] breast = { new HashSet<Transform>(), new HashSet<Transform>() };
        public HashSet<Transform> arms = new HashSet<Transform>(), torso = new HashSet<Transform>(); public Transform neck, chest; public string support = "bra"; public float ml = 534.21f;
        Dictionary<string, Transform> byName;

        /// <summary>Everything the weight step asks about a bone, worked out once per bone.</summary>
        public struct Facts { public bool torso, arm, mine0, mine1, rest; public float follow; public bool Mine { get { return mine0 || mine1; } } }
        readonly Dictionary<Transform, Facts> facts = new Dictionary<Transform, Facts>();
        public Facts Of(Transform b) { Facts f; if (!facts.TryGetValue(b, out f)) { var t = Twin(b); facts[b] = f = new Facts { torso = torso.Contains(t), arm = arms.Contains(t), mine0 = breast[0].Contains(t), mine1 = breast[1].Contains(t), rest = t == rest[0] || t == rest[1], follow = Follow(b) }; } return f; }
        public void Forget() { facts.Clear(); }

        public static WeightRig From(Skeleton k, PlotPhysics s)
        {
            var g = new WeightRig { root = k.root, scale = k.Scale, support = Made(s), ml = s.sizeMl }; g.Body(k.root, k.chest);
            for (int i = 0; i < 2; i++)
            {
                foreach (var o in k.outputs[i]) g.part[o.bone] = o.Part(s.support); g.target[i] = k.outputs[i].Where(o => o.bone == k.main[i] || o.bone.IsChildOf(k.main[i])).OrderByDescending(o => o.Part(s.support)).ThenBy(o => o.bone == k.main[i] ? 1 : 0).First().bone;
                g.rest[i] = k.main[i].parent; while (g.rest[i] != k.root && !g.torso.Contains(g.rest[i])) g.rest[i] = g.rest[i].parent; if (g.rest[i] == k.root) g.rest[i] = k.chest;
                for (var t = k.main[i]; t && t != g.rest[i]; t = t.parent) g.breast[i].Add(t); foreach (var o in k.outputs[i]) foreach (var t in o.bone.GetComponentsInChildren<Transform>(true)) g.breast[i].Add(t);
            }
            return g;
        }
        /// <summary>The support the weights are made for. If clothes switch it in game, one set has to serve all: those for a bikini are within 0.1 mm of the best for every support.</summary>
        internal static string Made(PlotPhysics s) { return (Clothes.Used(s).Count > 0 ? Support.Bikini : s.support == Support.Max ? Support.Sports : s.support).ToString().ToLowerInvariant(); }      // "Max support" is a sports bra that moves less, so the shape of the movement is the same

        /// <summary>An avatar without breast bones: only the humanoid chest is known.</summary>
        public static WeightRig Bare(PlotPhysics s)
        {
            var d = s.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>(); float h = s.bodyHeight > 0 ? s.bodyHeight : d.ViewPosition.y / 0.93f; var a = s.GetComponent<Animator>(); if (h < 0.05f) throw new BuildError("The body height cannot be worked out. Set the view position in the VRC Avatar Descriptor, or type the height under Fine tuning.", "height_unknown");
            var g = new WeightRig { root = s.transform, scale = h / 1.70f, support = Made(s), ml = s.sizeMl }; g.Body(s.transform, null);
            if (!g.chest) throw new BuildError("Adding breast bones needs a Humanoid rig with a chest bone.", "weights_need_humanoid"); g.rest[0] = g.rest[1] = g.chest; return g;
        }
        void Body(Transform root, Transform fallback)
        {
            var human = Human(root); Func<HumanBodyBones, Transform> get = h => { Transform t; return human.TryGetValue(h, out t) ? t : null; };
            foreach (var h in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }) if (get(h)) { torso.Add(get(h)); if (h != HumanBodyBones.Spine) chest = get(h); } if (!chest) chest = fallback; if (chest) torso.Add(chest);
            foreach (var h in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm }) if (get(h)) foreach (var t in get(h).GetComponentsInChildren<Transform>(true)) arms.Add(t); neck = get(HumanBodyBones.Neck) ? get(HumanBodyBones.Neck) : get(HumanBodyBones.Head);
        }

        /// <summary>Humanoid bones by role, from the model's own list, so that it also works while the Animator is asleep.</summary>
        internal static Dictionary<HumanBodyBones, Transform> Human(Transform root)
        {
            var r = new Dictionary<HumanBodyBones, Transform>(); var a = root.GetComponent<Animator>(); if (!a || !a.avatar || !a.avatar.isHuman) return r;
            var byName = root.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var h in a.avatar.humanDescription.human) { Transform t; HumanBodyBones b; if (Enum.TryParse(h.humanName.Replace(" ", ""), out b) && byName.TryGetValue(h.boneName, out t)) r[b] = t; } return r;
        }

        /// <summary>The avatar's own bone that a bone of a garment stands for: itself, or the one with the same name. Outfits are often merged later in the build.</summary>
        public Transform Twin(Transform b)
        {
            if (!b || chest && b.IsChildOf(chest)) return b; if (byName == null) { byName = new Dictionary<string, Transform>(); foreach (var t in torso.Concat(torso.SelectMany(x => x.GetComponentsInChildren<Transform>(true)))) if (!byName.ContainsKey(t.name)) byName[t.name] = t; }
            Transform r; return torso.Contains(b) ? b : byName.TryGetValue(b.name, out r) ? r : b;
        }
        /// <summary>The part of the breast's movement a bone makes.</summary>
        public float Follow(Transform b) { for (var t = Twin(b); t && t != root; t = t.parent) { float p; if (part.TryGetValue(t, out p)) return p; } return 0; }
        public bool Mine(int side, Transform b) { return breast[side].Contains(Twin(b)); }
        public bool Below(int side, Transform b) { return target[side] && Twin(b).IsChildOf(target[side]); }
        /// <summary>World to (outward right, up, forward) on a body 1.70 m tall.</summary>
        public Vector3 Local(Vector3 world) { return Quaternion.Inverse(root.rotation) * (world - root.position) / scale; }
    }

    /// <summary>Works out the new weights for the body and the clothes on it. Reads only; Apply gives the meshes to an avatar copy.</summary>
    internal class WeightMaker
    {
        public class Part
        {
            public SkinCopy skin; public Vector3[] at, world; public int[] triangles; public float[] mine0, mine1, torso, pool; public int used; public int[] a, b, c; public Vector3[] q; public float[] far; public int[] side; public float[] old, made, now; public bool body, stiff; public string note = ""; public int changed; public float hardBefore, hardAfter, gapBefore, gapAfter;
            public string Name { get { return skin.r.name; } }
        }
        public readonly WeightRig rig; public readonly List<Part> parts = new List<Part>(); public readonly List<string> skipped = new List<string>(), paintLost = new List<string>(); public readonly Vector3[] tip = new Vector3[2]; public readonly float[] tipBefore = new float[2], tipAfter = new float[2];
        public Skeleton bones;                                                       // what the main tool read before the change; null for an avatar without breast bones
        public Part Body { get { return parts[0]; } }
        public const string CutAway = "weights_cut_away";                             // thrown when hardly any skin is left on the chest: nothing is changed then, and an upload goes on
        const float Swing = 0.03f;                                                   // a 3 cm movement of the tip, to put creases and gaps in plain numbers

        public WeightMaker(WeightRig rig, float amount, bool clothes, WeightPaint paint, ICollection<SkinnedMeshRenderer> leave = null)
        {
            this.rig = rig; if (!WeightField.Loaded) WeightField.Load(Data()); var c = WeightField.For(rig.support, rig.ml); var all = new List<SkinCopy>(); var shut = new List<SkinnedMeshRenderer>();
            foreach (var r in rig.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (!r.sharedMesh || Skeleton.InClone(r.transform, rig.root)) continue; if (r.sharedMesh.isReadable && !SkinCopy.Uses(r, b => { var f = rig.Of(b); return f.torso || f.Mine; })) continue; var s = SkinCopy.Read(r); if (s != null) all.Add(s); else if (!r.sharedMesh.isReadable && r.bones.Any(b => b && (rig.Of(b).Mine || !rig.target[0] && rig.Of(b).torso))) { shut.Add(r); skipped.Add(r.name); } }
            bare = !rig.target[0]; var free = all.Where(s => !ClothesBuilder.Chosen(s.r)).ToList(); var pieces = FindBody(free); if (!cut && !bare && shut.Count == 0 && !pieces.Any(p => Drawn(p).Where((on, i) => on && p.mine0[i] + p.mine1[i] > 0.3f).Any())) { bare = true; pieces = FindBody(free); }      // bones that carry no skin yet: weights are made from nothing
            var big = shut.FirstOrDefault(r => r.sharedMesh.bounds.size.magnitude * r.transform.lossyScale.x > 0.6f * rig.scale || pieces.Count == 0 || pieces[0].used < 15); if (big) throw new BuildError("The mesh \"" + big.name + "\" cannot be read, so the new weights would not reach all of the chest. Turn on Read/Write in the import settings of its model.", "weights_not_readable", big.name);
            if (cut) throw new BuildError(WeightText.In(false, "e_cut"), CutAway); if (pieces.Count == 0) throw new BuildError("No body mesh was found on this avatar.", "weights_no_body"); var body = Union(pieces); whole = body;
            var arm = pieces.SelectMany(p => p.skin.Sum(b => rig.Of(b).arm ? 1 : 0)).Select(x => x > 0.5f).ToArray(); body.made = new float[body.at.Length]; 
            var sides = new Vector3[2][]; var tips = new int[2]; for (int s = 0; s < 2; s++) { sides[s] = body.at.Select(p => new Vector3(s == 0 ? -p.x : p.x, p.y, p.z)).ToArray(); tips[s] = bare ? BareTip(body, sides[s]) : Tip(body, sides[s], s); tip[s] = body.world[tips[s]]; tipBefore[s] = body.old[tips[s]]; }
            Work.Run(2, s => { Vector3[] hit; var g = WeightField.Side(sides[s], body.triangles, arm, tips[s], c, out hit); for (int i = 0; i < g.Length; i++) if (body.side[i] == s) body.made[i] = g[i]; });
            int o = 0; foreach (var p in pieces) { p.made = body.made.Skip(o).Take(p.at.Length).ToArray(); o += p.at.Length; parts.Add(p); }
            grid = new Grid(body.at, body.triangles, i => body.made[i] > 0 || body.old[i] > 0.01f);
            if (clothes) foreach (var s in all) if (!pieces.Any(p => p.skin == s) && (leave == null || !leave.Contains(s.r))) { var q = Cloth(s, body); if (q != null) parts.Add(q); }
            Set(amount, paint);
        }

        /// <summary>Another amount or other brush strokes. Quick: the weights themselves are not worked out again.</summary>
        public void Set(float amount, WeightPaint paint)
        {
            var body = whole; var pieces = parts.Where(p => p.body).ToList(); paintLost.Clear(); foreach (var p in parts) Blend(p, amount, paint); Work.Run(parts.Count, i => Judge(parts[i])); if (paint) foreach (var l in paint.layers) if (l.index.Count > 0 && !parts.Any(p => Fits(l, p))) paintLost.Add(l.mesh);
            body.now = pieces.SelectMany(p => p.now).ToArray(); for (int s = 0; s < 2; s++) { int t = Nearest(body.world, tip[s]); tipAfter[s] = body.now[t] < 0 ? body.old[t] : body.now[t]; }
            foreach (var p in parts.Where(p => !p.body)) Gap(p, body);
        }
        static string Data() { var g = AssetDatabase.FindAssets("weights t:TextAsset").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.EndsWith("PlotPhysics/Presets/weights.json") || p.EndsWith("plotphysics/Presets/weights.json")); if (g == null) throw new BuildError("The file Presets/weights.json is missing. Install the tool again.", "weights_failed"); return AssetDatabase.LoadAssetAtPath<TextAsset>(g).text; }

        Vector3[] Local(Vector3[] w) { var turn = Quaternion.Inverse(rig.root.rotation); var o = rig.root.position; float k = 1 / rig.scale; var a = new Vector3[w.Length]; for (int i = 0; i < a.Length; i++) a[i] = turn * (w[i] - o) * k; return a; }
        Part New(SkinCopy s) { var p = new Part { skin = s, world = s.world, triangles = s.triangles, at = Local(s.world), mine0 = s.Sum(b => rig.Of(b).mine0 ? 1 : 0), mine1 = s.Sum(b => rig.Of(b).mine1 ? 1 : 0), torso = s.Sum(b => rig.Of(b).torso ? 1 : 0), pool = s.Sum(b => rig.Of(b).rest || rig.Of(b).Mine ? 1 : 0) }; p.side = p.at.Select(x => x.x <= 0 ? 0 : 1).ToArray(); p.old = s.Sum(b => rig.Of(b).follow); return p; }

        /// <summary>The body and further pieces of the same skin. "cut" if the body was cut away below the clothes: a garment says nothing about the skin.</summary>
        List<Part> FindBody(List<SkinCopy> all)
        {
            var from = all.ToDictionary(s => s.r); var found = new BodySkin(all.Select(s => new BodySkin.Piece { r = s.r, triangles = s.triangles, bones = s.bones, main = s.Main, points = s.world, breast = s.Sum(b => (bare ? rig.Of(b).torso : rig.Of(b).Mine) ? 1 : 0), place = () => Local(s.world) }).ToList(), rig.root, rig.Local(rig.chest.position).z - 0.02f); covered = found.covered;
            cut = !bare && found.Cut; return found.pieces.Select(p => { var q = New(from[p.r]); q.body = true; q.used = p.used; return q; }).ToList();
        }
        public float covered = 1; bool cut;                                                              // how much of the chest has skin, seen from the front
        /// <summary>Points that belong to a triangle. Where a body was cut, the others often stay behind.</summary>
        static bool[] Drawn(Part p) { var on = new bool[p.at.Length]; foreach (int i in p.triangles) on[i] = true; return on; }
        readonly Grid grid; readonly Part whole; public readonly bool bare;                              // no skin follows a breast bone yet
        static Part Union(List<Part> l)
        {
            if (l.Count == 1) return l[0]; var t = new List<int>(); int o = 0; foreach (var p in l) { int n = o; t.AddRange(p.triangles.Select(i => i + n)); o += p.at.Length; } Func<Func<Part, float[]>, float[]> all = f => l.SelectMany(f).ToArray();
            return new Part { body = true, at = l.SelectMany(p => p.at).ToArray(), world = l.SelectMany(p => p.world).ToArray(), triangles = t.ToArray(), side = l.SelectMany(p => p.side).ToArray(), old = all(p => p.old), mine0 = all(p => p.mine0), mine1 = all(p => p.mine1), torso = all(p => p.torso) };
        }
        int Tip(Part b, Vector3[] x, int s) { var w = s == 0 ? b.mine0 : b.mine1; var on = Drawn(b); int r = -1; for (int i = 0; i < x.Length; i++) if (on[i] && w[i] > 0.3f && x[i].x > 0 && (r < 0 || x[i].z > x[r].z)) r = i; if (r < 0) throw new BuildError("No skin follows \"" + rig.target[s].name + "\". Pick the bone that carries the breast.", "weights_no_skin", rig.target[s].name); return r; }
        /// <summary>No breast bones: the frontmost skin of the ribcage, and only if there is a breast shape at all.</summary>
        int BareTip(Part b, Vector3[] x)
        {
            var w = b.torso.ToArray(); var on = Drawn(b); for (int i = 0; i < w.Length; i++) if (!on[i]) w[i] = 0; float lo = rig.Local(rig.chest.position).y - 0.03f, hi = rig.neck ? rig.Local(rig.neck.position).y - 0.03f : lo + 0.3f; int r = -1;
            for (int i = 0; i < x.Length; i++) if (w[i] > 0.9f && x[i].x > 0.025f && x[i].x < 0.13f && x[i].y > lo && x[i].y < hi && (r < 0 || x[i].z > x[r].z)) r = i;
            // it stands out from the breastbone, or a little less if it is pressed together but clearly in front of the ribs below
            Func<float, float, float> front = (px, py) => { float z = float.MinValue; for (int i = 0; i < x.Length; i++) if (w[i] > 0.9f && Mathf.Abs(x[i].x - px) < 0.012f && Mathf.Abs(x[i].y - py) < 0.012f && x[i].z > z) z = x[i].z; return z; };
            float mid = r < 0 ? 0 : front(0, x[r].y), ribs = r < 0 ? 0 : front(x[r].x, x[r].y - 0.10f), a = r < 0 || mid == float.MinValue ? 0 : x[r].z - mid, b2 = r < 0 || ribs == float.MinValue ? 0 : x[r].z - ribs;
            if (!(a >= 0.015f || a >= 0.008f && b2 >= 0.040f)) throw new BuildError("This body has no breast shape to work with, so no bones are added.", "weights_no_shape"); return r;
        }
        static int Nearest(Vector3[] v, Vector3 p) { int r = 0; float m = float.MaxValue; for (int i = 0; i < v.Length; i++) { float d = (v[i] - p).sqrMagnitude; if (d < m) { m = d; r = i; } } return r; }

        /// <summary>A garment that moves with the skin gets the new weights of the skin right below it, less the further away it hangs. One that hangs on the chest bone alone, such as armour, is left as it is. Null if it does not touch the breast.</summary>
        Part Cloth(SkinCopy s, Part body)
        {
            const float close = 0.02f, far = 0.05f; var p = New(s); p.made = new float[p.at.Length]; var box = new Bounds(grid.low, Vector3.zero); box.Encapsulate(grid.high); box.Expand(2 * far); int n = 0; float held = 0, off = 0; var chest = s.Sum(b => rig.Of(b).torso || rig.Of(b).Mine ? 1 : 0); int m = p.at.Length; p.a = new int[m]; p.b = new int[m]; p.c = new int[m]; p.q = new Vector3[m]; p.far = new float[m];
            Work.Each(m, i => { p.far[i] = far; if (chest[i] < 0.05f || !box.Contains(p.at[i])) return; p.far[i] = grid.Closest(p.at[i], far, out p.a[i], out p.b[i], out p.c[i], out p.q[i]); });
            for (int i = 0; i < p.at.Length; i++)
            {
                p.made[i] = p.old[i]; float d = p.far[i]; if (d >= far) continue; int a = p.a[i], b = p.b[i], c = p.c[i]; var q = p.q[i];
                float was = body.old[a] * q.x + body.old[b] * q.y + body.old[c] * q.z, gets = body.made[a] * q.x + body.made[b] * q.y + body.made[c] * q.z, f = Mathf.Clamp01((far - d) / (far - close)), own = p.old[i] - was; if (d < close) { held += was; off += Mathf.Abs(own); }
                p.made[i] = Mathf.Clamp01(Mathf.Lerp(p.old[i], gets + own * Mathf.Clamp01((Mathf.Abs(own) - 0.4f) / 0.4f), f)); if (Mathf.Abs(p.made[i] - p.old[i]) > 0.002f) n++;     // small differences to the skin are accidents, large ones are meant
            }
            if (n == 0 || held < 0.5f && body.old.Any(x => x > 0)) return null;      // nothing to change, or it lies on no skin that moved so far: its maker's weights stay
            if (held > 0 && off > 0.9f * held)      // armour on the chest bone alone has 1.0; of 18 badly weighted garments none had more than 0.83
                { p.stiff = true; p.made = (float[])p.old.Clone(); p.note = "stiff"; } return p;
        }

        internal static bool Fits(WeightPaint.Layer l, Part p) { return l.vertices == p.at.Length && l.fingerprint == SkinCopy.Fingerprint(p.skin.mesh); }
        void Blend(Part p, float amount, WeightPaint paint)
        {
            p.changed = 0; p.now = new float[p.at.Length]; for (int i = 0; i < p.now.Length; i++) { float g = Mathf.Lerp(p.old[i], p.made[i], amount); p.now[i] = amount > 0 && !p.stiff && (p.old[i] > 0 || p.made[i] > 0) && (p.body || Mathf.Abs(g - p.old[i]) > 0.002f) ? g : -1; }
            if (paint) foreach (var l in paint.layers) if (l.index.Count > 0 && Fits(l, p)) for (int k = 0; k < l.index.Count; k++) { int i = l.index[k]; p.now[i] = Mathf.Clamp01((p.now[i] < 0 ? p.old[i] : p.now[i]) + l.change[k]); }
            var pool = p.pool; for (int i = 0; i < p.now.Length; i++) if (p.now[i] >= 0) { p.now[i] = Mathf.Min(p.now[i], pool[i]); if (Mathf.Abs(p.now[i] - p.old[i]) > 0.002f) p.changed++; }
        }
        /// <summary>Hard edges: how much the skin between neighbours is pulled apart in a 3 cm swing, the worst 1% of the area, in percent.</summary>
        void Judge(Part p)
        {
            var t = p.triangles; var a = new List<Vector3>(); for (int i = 0; i < t.Length; i += 3)
            {
                int x = t[i], y = t[i + 1], z = t[i + 2]; if (p.old[x] <= 0 && p.old[y] <= 0 && p.old[z] <= 0 && p.now[x] <= 0 && p.now[y] <= 0 && p.now[z] <= 0) continue; Vector3 e = p.at[y] - p.at[x], f = p.at[z] - p.at[x], n = Vector3.Cross(e, f); float area = n.magnitude; if (area < 1e-9f) continue;
                Vector3 cf = Vector3.Cross(f, n) / (area * area), ce = Vector3.Cross(e, n) / (area * area); float n0 = Now(p, p.now, x); a.Add(new Vector3(area, ((p.old[y] - p.old[x]) * cf - (p.old[z] - p.old[x]) * ce).magnitude * Swing * 100, ((Now(p, p.now, y) - n0) * cf - (Now(p, p.now, z) - n0) * ce).magnitude * Swing * 100));
            }
            if (a.Count == 0) return; float sum = a.Sum(x => x.x); Func<int, float> worst = k => { float s = 0; foreach (var x in a.OrderByDescending(x => x[k])) { s += x.x; if (s >= 0.01f * sum) return x[k]; } return 0; }; p.hardBefore = worst(1); p.hardAfter = worst(2);
        }
        static float Now(Part p, float[] q, int i) { return q[i] < 0 ? p.old[i] : q[i]; }
        /// <summary>Cloth against the skin below it: how far they slide apart in a 3 cm swing, the worst 1% of the cloth, in mm.</summary>
        void Gap(Part p, Part body)
        {
            var a = new List<float>(); var b = new List<float>();
            for (int i = 0; i < p.at.Length; i++)
            {
                if (p.far[i] >= 0.02f) continue; int x = p.a[i], y = p.b[i], z = p.c[i]; var q = p.q[i]; a.Add(Mathf.Abs(p.old[i] - (body.old[x] * q.x + body.old[y] * q.y + body.old[z] * q.z))); b.Add(Mathf.Abs(Now(p, p.now, i) - (Now(body, body.now, x) * q.x + Now(body, body.now, y) * q.y + Now(body, body.now, z) * q.z)));
            }
            if (a.Count == 0) return; Func<List<float>, float> worst = l => l.OrderBy(v => v).ElementAt((int)(0.99f * (l.Count - 1))) * Swing * 1000; p.gapBefore = worst(a); p.gapAfter = worst(b); if (!p.stiff && p.gapAfter > Mathf.Max(4, p.gapBefore + 1)) p.note = "loose"; else if (p.note == "loose") p.note = "";
        }

        /// <summary>Gives the changed copies to the avatar this maker was made for. Call it on the copy that is uploaded, never on the avatar in the scene.</summary>
        public void Apply(Action<Mesh> keep)
        {
            foreach (var p in parts) { if (!p.now.Any(x => x >= 0)) continue; var m = p.skin.Make(p.now, p.side, rig.target, rig.rest, b => rig.Mine(0, b) || rig.Mine(1, b), rig.Below, rig.Twin); keep(m.mesh); p.skin.r.sharedMesh = m.mesh; p.skin.r.bones = m.bones; }
        }
        /// <summary>Adds one bone per side for an avatar that has none, 7 cm behind the tip. The main tool then finds them by name.</summary>
        public void AddBones() { for (int s = 0; s < 2; s++) { var t = new GameObject("Breast" + (s == 0 ? "_L" : "_R")).transform; t.SetParent(rig.chest, false); t.position = tip[s] - rig.root.rotation * new Vector3(0, 0, 0.07f * rig.scale); t.rotation = rig.root.rotation; rig.target[s] = t; rig.part[t] = 1; rig.breast[s].Add(t); } rig.Forget(); }
    }

    /// <summary>Finds the closest triangle quickly.</summary>
    internal class Grid
    {
        const float Cell = 0.015f; readonly Dictionary<Vector3Int, List<int>> cells = new Dictionary<Vector3Int, List<int>>(); readonly Vector3[] x; readonly int[] t; public Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
        public Grid(Vector3[] x, int[] triangles, Func<int, bool> use)
        {
            this.x = x; t = triangles; for (int i = 0; i < t.Length; i += 3)
            {
                if (!use(t[i]) && !use(t[i + 1]) && !use(t[i + 2])) continue; var lo = Vector3.Min(x[t[i]], Vector3.Min(x[t[i + 1]], x[t[i + 2]])); var hi = Vector3.Max(x[t[i]], Vector3.Max(x[t[i + 1]], x[t[i + 2]])); if ((hi - lo).magnitude > 0.2f) continue; low = Vector3.Min(low, lo); high = Vector3.Max(high, hi); Vector3Int a = Key(lo), b = Key(hi);
                for (int u = a.x; u <= b.x; u++) for (int v = a.y; v <= b.y; v++) for (int w = a.z; w <= b.z; w++) { var k = new Vector3Int(u, v, w); List<int> l; if (!cells.TryGetValue(k, out l)) cells[k] = l = new List<int>(); l.Add(i); }
            }
        }
        static Vector3Int Key(Vector3 p) { return new Vector3Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell), Mathf.FloorToInt(p.z / Cell)); }
        /// <summary>Distance to the closest triangle, or far if there is none that close; its corners and the shares of the closest point.</summary>
        public float Closest(Vector3 p, float far, out int a, out int b, out int c, out Vector3 q)
        {
            a = b = c = 0; q = Vector3.zero; var k = Key(p); float m = far; int rings = Mathf.CeilToInt(far / Cell);
            for (int r = 0; r <= rings && (r - 1) * Cell < m; r++) for (int u = -r; u <= r; u++) for (int v = -r; v <= r; v++) for (int w = -r; w <= r; w++)
            {
                if (u != r && u != -r && v != r && v != -r && w != r && w != -r) continue; List<int> l; if (!cells.TryGetValue(new Vector3Int(k.x + u, k.y + v, k.z + w), out l)) continue;
                foreach (int i in l) { var s = WeightField.OnTriangle(p, x[t[i]], x[t[i + 1]], x[t[i + 2]]); float d = (x[t[i]] * s.x + x[t[i + 1]] * s.y + x[t[i + 2]] * s.z - p).magnitude; if (d < m) { m = d; a = t[i]; b = t[i + 1]; c = t[i + 2]; q = s; } }
            }
            return m;
        }
    }
}
