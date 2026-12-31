using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Puts the avatar's visible meshes together in one rest pose, in body axes. Bone turns come from the pose the meshes were made in, so a posed avatar gives the same
    /// answer. Bone sizes, bone positions and blendshapes are taken as they are now, so a chest made bigger in any of those ways is measured as it looks. Reads only.
    /// </summary>
    internal class BodyReader
    {
        class Part { public SkinnedMeshRenderer r; public Mesh mesh; public Transform[] bones; public Matrix4x4[] binds; public BoneWeight[] w; public Dictionary<Transform, int> at = new Dictionary<Transform, int>(); public int trunk; }
        class Role { public int side = -1; public bool trunk; public byte limb; }    // side: 0 left breast, 1 right

        public ChestBody body; public string[] names; public int[] part;             // names of the meshes, and per point which one it came from
        public int[] weightedBones;
        public bool HipSidesSwapped { get; private set; }
        Transform[] hipThighs;
        public GhostPlace place; double eyes, share;                                 // height of the eyes, and at which part of the body height eyes sit. share 0 = unknown

        readonly Skeleton k; readonly bool hips; readonly Dictionary<Transform, HumanBodyBones> human = new Dictionary<Transform, HumanBodyBones>(); readonly Dictionary<HumanBodyBones, Transform> bone = new Dictionary<HumanBodyBones, Transform>();
        readonly Dictionary<Transform, Role> roles = new Dictionary<Transform, Role>(); readonly Dictionary<string, Role> byName = new Dictionary<string, Role>(); readonly Dictionary<Transform, Matrix4x4> rest = new Dictionary<Transform, Matrix4x4>();
        static readonly Role None = new Role();

        public BodyReader(Skeleton skeleton, bool hips = false) { k = skeleton; this.hips = hips; }

        /// <summary>False if no visible mesh follows the breast bones.</summary>
        public bool Read()
        {
            Roles(); var parts = Parts(); if (parts.Count == 0) return false;
            if (hips)
            {
                var bones = k.chest.GetComponentsInChildren<Transform>(true);
                var l = bone.TryGetValue(HumanBodyBones.LeftUpperLeg, out var leftThigh) ? leftThigh : ButtRig.FindUpperLeg(bones, "l|left");
                var r = bone.TryGetValue(HumanBodyBones.RightUpperLeg, out var rightThigh) ? rightThigh : ButtRig.FindUpperLeg(bones, "r|right");
                if (l && r) hipThighs = new[] { l, r };
            }
            var main = parts.OrderByDescending(p => p.trunk).First(); Rest(parts, main);

            // points and weights
            int n = parts.Sum(p => p.w.Length); var b = body = new ChestBody { p = new double[3 * n], left = new float[n], right = new float[n], torso = new float[n], limbs = new byte[n] }; var tri = new List<int>(); part = new int[n]; if (parts.Any(Set)) b.still = new double[3 * n]; names = parts.Select(p => p.r.name).ToArray();
            if (hips) weightedBones = new int[parts.Count];
            int o = 0; for (int q = 0; q < parts.Count; q++)
            {
                var p = parts[q]; var v = Shape(p); var v0 = b.still == null ? null : Set(p) ? p.mesh.vertices : v; var m = new Matrix4x4[p.binds.Length]; var role = new Role[p.binds.Length];
                for (int i = 0; i < m.Length; i++) { bool known = i < p.bones.Length && p.bones[i]; m[i] = known ? rest[p.bones[i]] * p.binds[i] : Matrix4x4.identity; role[i] = known ? RoleOf(p.bones[i]) : None; }
                var used = hips ? new bool[m.Length] : null;
                for (int i = 0; i < v.Length; i++)
                {
                    var w = p.w[i]; float sum = w.weight0 + w.weight1 + w.weight2 + w.weight3; if (sum < 1e-6f) sum = 1; Vector3 at = Vector3.zero, at0 = Vector3.zero; int g = o + i; part[g] = q; float l0 = 0, l1 = 0, l2 = 0, l3 = 0, l4 = 0, l5 = 0;
                    for (int e = 0; e < 4; e++)
                    {
                        float f = (e == 0 ? w.weight0 : e == 1 ? w.weight1 : e == 2 ? w.weight2 : w.weight3) / sum; int j = e == 0 ? w.boneIndex0 : e == 1 ? w.boneIndex1 : e == 2 ? w.boneIndex2 : w.boneIndex3; if (f <= 0 || j >= m.Length) continue;
                        if (used != null && f > .01f) used[j] = true;
                        at += f * m[j].MultiplyPoint3x4(v[i]); if (v0 != null) at0 += f * m[j].MultiplyPoint3x4(v0[i]); var r = role[j]; if (r.side == 0) b.left[g] += f; else if (r.side == 1) b.right[g] += f; if (r.trunk) b.torso[g] += f;
                        if ((r.limb & 1) != 0) l0 += f; if ((r.limb & 2) != 0) l1 += f; if ((r.limb & 4) != 0) l2 += f; if ((r.limb & 8) != 0) l3 += f; if ((r.limb & 16) != 0) l4 += f; if ((r.limb & 32) != 0) l5 += f;
                    }
                    b.limbs[g] = (byte)((l0 > 0.5f ? 1 : 0) | (l1 > 0.5f ? 2 : 0) | (l2 > 0.5f ? 4 : 0) | (l3 > 0.5f ? 8 : 0) | (l4 > 0.5f ? 16 : 0) | (l5 > 0.5f ? 32 : 0));
                    b.p[3 * g] = at.x; b.p[3 * g + 1] = at.y; b.p[3 * g + 2] = at.z; if (v0 != null) { b.still[3 * g] = at0.x; b.still[3 * g + 1] = at0.y; b.still[3 * g + 2] = at0.z; }
                }
                for (int s = 0; s < p.mesh.subMeshCount; s++) if (p.mesh.GetTopology(s) == MeshTopology.Triangles) foreach (int i in p.mesh.GetTriangles(s)) tri.Add(o + i);
                if (used != null) weightedBones[q] = used.Count(on => on);
                o += v.Length;
            }
            b.t = tri.ToArray();
            float minimum = hips ? .08f : .3f;
            bool left = b.left.Any(w => w > minimum), right = b.right.Any(w => w > minimum);
            if (hips ? !left && !right : !left || !right) return false;
            if (hips && left && right && hipThighs != null) CorrectHipSides();
            Turn(main); return true;
        }

        void CorrectHipSides()
        {
            var leftThigh = (Vector3)rest[hipThighs[0]].GetColumn(3);
            var rightThigh = (Vector3)rest[hipThighs[1]].GetColumn(3);
            var across = rightThigh - leftThigh;
            if (across.sqrMagnitude < 1e-10f) return;
            var mid = (leftThigh + rightThigh) * .5f;
            var axis = across.normalized;
            double left = 0, right = 0;
            float leftWeight = 0, rightWeight = 0;
            for (int i = 0; i < body.left.Length; i++)
            {
                var point = new Vector3((float)body.p[3 * i], (float)body.p[3 * i + 1], (float)body.p[3 * i + 2]);
                float x = Vector3.Dot(point - mid, axis);
                left += x * body.left[i];
                right += x * body.right[i];
                leftWeight += body.left[i];
                rightWeight += body.right[i];
            }
            float margin = .08f * across.magnitude;
            HipSidesSwapped = left / leftWeight > margin && right / rightWeight < -margin;
            if (HipSidesSwapped) (body.left, body.right) = (body.right, body.left);
        }

        // ---- which bone is what

        void Roles()
        {
            var a = k.root.GetComponent<Animator>();
            if (a && a.avatar && a.avatar.isHuman)
            {
                var all = k.root.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());   // by name, so it also works while the avatar is switched off
                foreach (var h in a.avatar.humanDescription.human) { Transform t; HumanBodyBones b; if (Enum.TryParse(h.humanName.Replace(" ", ""), out b) && all.TryGetValue(h.boneName, out t)) bone[b] = t; }
                if (a.isActiveAndEnabled) for (int i = 0; i < (int)HumanBodyBones.LastBone; i++) { var t = a.GetBoneTransform((HumanBodyBones)i); if (t) bone[(HumanBodyBones)i] = t; }
            }
            foreach (var h in bone) human[h.Value] = h.Key;
            for (int i = 0; i < 2; i++) foreach (var x in k.outputs[i].Where(q => !hips || q.Part(Support.None) > .99f).Select(q => q.bone).Concat(new[] { k.main[i] })) foreach (var t in x.GetComponentsInChildren<Transform>(true)) roles[t] = new Role { side = i, trunk = true };
            foreach (var h in human) if (!roles.ContainsKey(h.Key)) roles[h.Key] = Of(h.Value);
            if (human.Count == 0) { roles[k.chest] = new Role { trunk = true }; foreach (Transform c in k.chest) if (!roles.ContainsKey(c) && !k.main.Any(m => m.IsChildOf(c))) roles[c] = None; for (var t = k.chest.parent; t && t != k.root; t = t.parent) roles[t] = new Role { trunk = true }; }
            foreach (var r in roles) if (!byName.ContainsKey(r.Key.name)) byName[r.Key.name] = r.Value;
        }
        static Role Of(HumanBodyBones h)
        {
            string s = h.ToString();
            if (h == HumanBodyBones.Hips) return new Role { trunk = true, limb = ChestBody.Hips }; if (h == HumanBodyBones.Neck) return new Role { trunk = true, limb = ChestBody.Neck };
            if (h == HumanBodyBones.Spine || h == HumanBodyBones.Chest || h == HumanBodyBones.UpperChest) return new Role { trunk = true };
            if (s.Contains("Thumb") || s.Contains("Index") || s.Contains("Middle") || s.Contains("Ring") || s.Contains("Little") || s.EndsWith("Hand")) return new Role { limb = ChestBody.Hand };
            if (s.EndsWith("Shoulder") || s.EndsWith("Arm")) return new Role { limb = ChestBody.Arm }; if (s.EndsWith("Foot") || s.EndsWith("Toes")) return new Role { limb = ChestBody.Foot }; if (s.EndsWith("Leg")) return new Role { limb = ChestBody.Leg }; return None;
        }
        /// <summary>A bone counts as the first known bone above it. Clothes with their own copy of the armature are matched by name.</summary>
        Role RoleOf(Transform t)
        {
            Role r; for (var x = t; x && x != k.root; x = x.parent) if (roles.TryGetValue(x, out r) || byName.TryGetValue(x.name, out r)) return roles[t] = r; return roles[t] = None;
        }

        // ---- meshes

        List<Part> Parts()
        {
            var l = new List<Part>();
            foreach (var r in k.root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.enabled || !r.sharedMesh || (hips && !r.sharedMesh.isReadable) || !Visible(r.transform)) continue; var p = new Part { r = r, mesh = r.sharedMesh, bones = r.bones, binds = r.sharedMesh.bindposes, w = r.sharedMesh.boneWeights }; if (p.w.Length != p.mesh.vertexCount || p.binds.Length == 0) continue;
                for (int i = 0; i < p.bones.Length && i < p.binds.Length; i++) if (p.bones[i] && !p.at.ContainsKey(p.bones[i])) p.at[p.bones[i]] = i;
                var use = p.bones.Select(b => b ? RoleOf(b) : None).ToArray(); bool any = false; foreach (var w in p.w) if (w.boneIndex0 < use.Length) { var u = use[w.boneIndex0]; if (u.trunk) p.trunk++; any |= u.trunk || u.limb != 0; } if (any) l.Add(p);
            }
            return l;
        }
        bool Visible(Transform t) { for (; t && t != k.root; t = t.parent) if (!t.gameObject.activeSelf) return false; return true; }

        /// <summary>True if any slider of this mesh is not at 0.</summary>
        static bool Set(Part p) { for (int s = 0; s < p.mesh.blendShapeCount; s++) if (Mathf.Abs(p.r.GetBlendShapeWeight(s)) >= 0.01f) return true; return false; }
        /// <summary>The mesh with the sliders as they are now.</summary>
        static Vector3[] Shape(Part p)
        {
            var v = p.mesh.vertices; Vector3[] a = null, c = null;
            for (int s = 0; s < p.mesh.blendShapeCount; s++)
            {
                float w = p.r.GetBlendShapeWeight(s); if (Mathf.Abs(w) < 0.01f) continue; if (a == null) { a = new Vector3[v.Length]; c = new Vector3[v.Length]; }
                int n = p.mesh.GetBlendShapeFrameCount(s), i = 0; while (i < n - 1 && w > p.mesh.GetBlendShapeFrameWeight(s, i)) i++;   // the frame at or above this weight
                float hi = p.mesh.GetBlendShapeFrameWeight(s, i), lo = i > 0 ? p.mesh.GetBlendShapeFrameWeight(s, i - 1) : 0; if (Mathf.Approximately(hi, lo)) continue; float f = (w - lo) / (hi - lo);
                p.mesh.GetBlendShapeFrameVertices(s, i, a, null, null); for (int q = 0; q < v.Length; q++) v[q] += a[q] * f;
                if (i > 0) { p.mesh.GetBlendShapeFrameVertices(s, i - 1, c, null, null); for (int q = 0; q < v.Length; q++) v[q] += c[q] * (1 - f); }
            }
            return v;
        }

        // ---- the rest pose

        static int Depth(Transform t) { int d = 0; for (; t; t = t.parent) d++; return d; }
        static Matrix4x4 Inverse(Matrix4x4 m) { return m.inverse; }
        static float Size(Matrix4x4 m, int c) { return ((Vector3)m.GetColumn(c)).magnitude; }
        static float Size(Matrix4x4 m) { return (Size(m, 0) + Size(m, 1) + Size(m, 2)) / 3; }

        /// <summary>Where every bone is in the pose the meshes were made in, in the space of the main mesh. Position and size relative to the bone above are the present ones.</summary>
        void Rest(List<Part> parts, Part main)
        {
            var order = parts.OrderBy(p => p == main ? 0 : 1).ToList(); var need = new HashSet<Transform>(parts.SelectMany(p => p.at.Keys)); need.Add(k.chest); foreach (var m in k.main) need.Add(m); foreach (var t in human.Keys) need.Add(t); if (hipThighs != null) need.UnionWith(hipThighs);
            var first = main.at.Keys.OrderBy(Depth).First(); rest[first] = Inverse(main.binds[main.at[first]]);
            foreach (var b in need.OrderBy(Depth))
            {
                if (rest.ContainsKey(b)) continue; var a = b.parent; while (a && !rest.ContainsKey(a)) a = a.parent;
                if (!a) { rest[b] = rest[first] * (first.worldToLocalMatrix * b.localToWorldMatrix); continue; }   // hangs beside the body's own bones: as it stands now
                var now = a.worldToLocalMatrix * b.localToWorldMatrix; var p = order.FirstOrDefault(x => x.at.ContainsKey(a) && x.at.ContainsKey(b)); if (p == null) { rest[b] = rest[a] * now; continue; }
                var made = p.binds[p.at[a]] * Inverse(p.binds[p.at[b]]); bool same = (now.GetColumn(3) - made.GetColumn(3)).magnitude < 0.002f * Mathf.Max(made.GetColumn(3).magnitude, 1e-6f) + 1e-6f;
                for (int c = 0; c < 3; c++) { float s = Size(now, c) / Mathf.Max(Size(made, c), 1e-12f); if (Mathf.Abs(s - 1) > 0.002f) { same = false; made.SetColumn(c, made.GetColumn(c) * s); } }
                if (!same) made.SetColumn(3, now.GetColumn(3)); rest[b] = rest[a] * made;
            }
        }

        /// <summary>From the space of the main mesh to body axes at 1.70 m.</summary>
        void Turn(Part main)
        {
            Func<Transform, Vector3> at = t => rest[t].GetColumn(3); Transform get(HumanBodyBones h) { Transform t; return bone.TryGetValue(h, out t) ? t : null; }
            // right: from the left limbs to the right ones. The breast bones decide the sign
            var pairs = new List<Transform[]>(); foreach (var q in new[] { new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }, new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm }, new[] { HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder } }) if (get(q[0]) && get(q[1])) pairs.Add(new[] { get(q[0]), get(q[1]) });
            var breasts = at(k.main[1]) - at(k.main[0]); if (HipSidesSwapped) { breasts = -breasts; pairs.Clear(); pairs.Add(hipThighs); } else if (pairs.Count == 0) pairs.Add(k.main); var right = Vector3.zero; foreach (var q in pairs) right += (at(q[1]) - at(q[0])).normalized; if (Vector3.Dot(right, breasts) < 0) right = -right; right.Normalize();
            var pelvis = get(HumanBodyBones.Hips); var head = get(HumanBodyBones.Neck) ?? get(HumanBodyBones.Head) ?? k.chest; var first = main.at.Keys.OrderBy(Depth).First();
            var low = pelvis ? pelvis : first; var up = head != low && head.IsChildOf(low) ? at(head) - at(low) : (Vector3)(rest[first] * (first.worldToLocalMatrix * (Vector4)k.root.up)); up = (up - Vector3.Dot(up, right) * right).normalized;
            Vector3 r2 = Axis(right), u2 = Axis(up); if (Vector3.Dot(r2, right) > 0.94f && Vector3.Dot(u2, up) > 0.9f && Mathf.Abs(Vector3.Dot(r2, u2)) < 0.1f) { right = r2; up = u2; }   // spines lean a little; the mesh itself stands straight
            var forward = Vector3.Cross(right, up); var b = body; int n = b.left.Length; Vector3 breast = Vector3.zero, trunk = Vector3.zero; float nb = 0, nt = 0, lo = float.MaxValue, hi = float.MinValue; Func<int, Vector3> P = i => new Vector3((float)b.p[3 * i], (float)b.p[3 * i + 1], (float)b.p[3 * i + 2]);
            for (int i = 0; i < n; i++) if (b.left[i] + b.right[i] > (hips ? .08f : .3f)) { var q = P(i); breast += q; nb++; float h = Vector3.Dot(q, up); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }
            for (int i = 0; i < n; i++) if (b.torso[i] > 0.5f && b.left[i] + b.right[i] < 0.3f) { var q = P(i); float h = Vector3.Dot(q, up); if (h > lo && h < hi) { trunk += q; nt++; } }
            if (hips || nt > 0 && Vector3.Dot(breast / nb - trunk / nt, forward) < 0) forward = -forward;   // a mirrored mesh
            float mid = pairs.Average(q => Vector3.Dot(at(q[0]) + at(q[1]), right) / 2), metres = Size(first.localToWorldMatrix) / Size(rest[first]), s = metres / k.Scale;
            for (int i = 0; i < n; i++) { var q = P(i); float y = Vector3.Dot(q, up); b.p[3 * i] = -(Vector3.Dot(q, right) - mid) * s; b.p[3 * i + 1] = y * s; b.p[3 * i + 2] = Vector3.Dot(q, forward) * s; }
            if (b.still != null) for (int i = 0; i < n; i++) { var q = new Vector3((float)b.still[3 * i], (float)b.still[3 * i + 1], (float)b.still[3 * i + 2]); b.still[3 * i] = -(Vector3.Dot(q, right) - mid) * s; b.still[3 * i + 1] = Vector3.Dot(q, up) * s; b.still[3 * i + 2] = Vector3.Dot(q, forward) * s; }
            var eye = get(HumanBodyBones.LeftEye); var skull = get(HumanBodyBones.Head); if (get(HumanBodyBones.LeftFoot) && (eye || skull)) { eyes = Vector3.Dot(at(eye ? eye : skull), up) * s; share = eye ? 0.93 : 0.89; }
            var turn = new Matrix4x4(-right / s, up / s, forward / s, new Vector4(mid * right.x, mid * right.y, mid * right.z, 1)); place = new GhostPlace { bone = k.chest, toBone = Inverse(rest[k.chest]) * turn };
        }
        /// <summary>
        /// Body height as far as the eyes tell, in body axes (1.70 = fits), 0 = unknown. Counted from the lowest point of the skin, because heels and boots reach below the floor the body stands on.
        /// Only when the skin has no feet, for example because they are cut away inside the shoes, everything counts.
        /// </summary>
        public double HeightByEyes(bool[] skin)
        {
            if (share == 0) return 0; int feet = 0; double low = 9, all = 9; for (int i = 0; i < body.left.Length; i++) { double y = body.p[3 * i + 1]; all = Math.Min(all, y); if (skin == null || !skin[i]) continue; low = Math.Min(low, y); if ((body.limbs[i] & ChestBody.Foot) != 0) feet++; }
            return (eyes - (feet > 20 ? low : all)) / share;
        }
        static Vector3 Axis(Vector3 v) { float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z); return x > y && x > z ? new Vector3(Mathf.Sign(v.x), 0, 0) : y > z ? new Vector3(0, Mathf.Sign(v.y), 0) : new Vector3(0, 0, Mathf.Sign(v.z)); }
    }
}
