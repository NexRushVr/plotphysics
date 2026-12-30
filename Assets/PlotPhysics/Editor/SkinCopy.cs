using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Unity.Collections;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>One skinned mesh as it is worn right now: where its vertices are, which bones carry them, and a changed copy of it on request.</summary>
    internal class SkinCopy
    {
        public readonly SkinnedMeshRenderer r; public readonly Mesh mesh; public readonly Transform[] bones; public readonly Vector3[] world; public readonly int[] triangles;
        readonly Vector3[] own, worn; readonly int[] start; readonly BoneWeight1[] w; readonly Matrix4x4[] bind, skin;

        public SkinCopy(SkinnedMeshRenderer r)
        {
            this.r = r; mesh = r.sharedMesh; own = mesh.vertices; worn = Shaped(r, own); triangles = mesh.triangles; bind = mesh.bindposes; var b = r.bones; bones = new Transform[bind.Length]; Array.Copy(b, bones, Math.Min(b.Length, bones.Length));
            skin = bones.Select((t, i) => (t ? t : r.transform).localToWorldMatrix * bind[i]).ToArray(); var per = mesh.GetBonesPerVertex(); w = mesh.GetAllBoneWeights().ToArray(); start = new int[own.Length + 1]; for (int i = 0; i < own.Length; i++) start[i + 1] = start[i] + (i < per.Length ? per[i] : 0);
            world = new Vector3[own.Length]; var loose = r.transform.localToWorldMatrix; Work.Each(world.Length, i => { if (start[i + 1] == start[i]) { world[i] = loose.MultiplyPoint3x4(worn[i]); return; } float x = 0, y = 0, z = 0; for (int k = start[i]; k < start[i + 1]; k++) { var p = skin[w[k].boneIndex].MultiplyPoint3x4(worn[i]); float f = w[k].weight; x += p.x * f; y += p.y * f; z += p.z * f; } world[i] = new Vector3(x, y, z); });
        }
        /// <summary>A mesh this tool can work with, or null.</summary>
        public static SkinCopy Read(SkinnedMeshRenderer r) { return r && r.sharedMesh && r.sharedMesh.isReadable && r.sharedMesh.bindposes.Length > 0 && r.sharedMesh.GetBonesPerVertex().Length == r.sharedMesh.vertexCount ? new SkinCopy(r) : null; }

        public IEnumerable<BoneWeight1> Of(int vertex) { for (int i = start[vertex]; i < start[vertex + 1]; i++) yield return w[i]; }
        /// <summary>The bone with the greatest weight on a vertex, or -1.</summary>
        public int Main(int vertex) { int b = -1; float most = 0; for (int i = start[vertex]; i < start[vertex + 1]; i++) if (w[i].weight > most) { most = w[i].weight; b = w[i].boneIndex; } return b; }
        /// <summary>For each vertex the sum of its weights times a value per bone.</summary>
        public float[] Sum(float[] perBone) { var s = new float[own.Length]; for (int i = 0; i < s.Length; i++) { float x = 0; for (int k = start[i]; k < start[i + 1]; k++) x += w[k].weight * perBone[w[k].boneIndex]; s[i] = x; } return s; }
        public float[] Sum(Func<Transform, float> f) { return Sum(bones.Select(b => b ? f(b) : 0).ToArray()); }
        /// <summary>Does any vertex follow one of these bones? Quick, without working out where the vertices are.</summary>
        public static bool Uses(SkinnedMeshRenderer r, Func<Transform, bool> f)
        {
            if (!r.sharedMesh.isReadable) return false; var on = r.bones.Select(b => b && f(b)).ToArray(); if (!on.Contains(true)) return false; var w = r.sharedMesh.GetAllBoneWeights(); for (int i = 0; i < w.Length; i++) if (w[i].weight > 0.05f && w[i].boneIndex < on.Length && on[w[i].boneIndex]) return true; return false;
        }

        // blend shapes as they are set on the avatar
        static Vector3[] Shaped(SkinnedMeshRenderer r, Vector3[] v)
        {
            var m = r.sharedMesh; var o = (Vector3[])v.Clone(); var d = new Vector3[v.Length]; var e = new Vector3[v.Length];
            for (int s = 0; s < m.blendShapeCount; s++)
            {
                float x = r.GetBlendShapeWeight(s); if (x == 0) continue; int n = m.GetBlendShapeFrameCount(s), f = 0; while (f < n - 1 && m.GetBlendShapeFrameWeight(s, f) < x) f++;
                float hi = m.GetBlendShapeFrameWeight(s, f), lo = f > 0 ? m.GetBlendShapeFrameWeight(s, f - 1) : 0, t = Mathf.Approximately(hi, lo) ? 1 : (x - lo) / (hi - lo); m.GetBlendShapeFrameVertices(s, f, d, null, null); if (f > 0) m.GetBlendShapeFrameVertices(s, f - 1, e, null, null);
                for (int i = 0; i < o.Length; i++) o[i] += f > 0 ? Vector3.LerpUnclamped(e[i], d[i], t) : d[i] * t;
            }
            return o;
        }

        /// <summary>The same model gives the same text, any change of its shape or order of vertices another one. The model cannot be made from it.</summary>
        public static string Fingerprint(Mesh m)
        {
            var v = m.vertices; var t = m.triangles; var b = new byte[v.Length * 12 + t.Length * 4]; int k = 0; Action<int> put = x => { b[k++] = (byte)x; b[k++] = (byte)(x >> 8); b[k++] = (byte)(x >> 16); b[k++] = (byte)(x >> 24); };
            foreach (var p in v) { put(Mathf.RoundToInt(p.x * 1e5f)); put(Mathf.RoundToInt(p.y * 1e5f)); put(Mathf.RoundToInt(p.z * 1e5f)); } foreach (int i in t) put(i);
            using (var h = SHA256.Create()) return v.Length + "-" + BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").Substring(0, 24);
        }

        public class Changed { public Mesh mesh; public Transform[] bones; public int vertices, reshaped; }

        /// <summary>
        /// A copy of the mesh in which vertex i follows the breast by want[i] (negative = leave this vertex alone). all: bones that belong to a breast,
        /// target: the bone that gets the whole movement, rest: the bone the breast hangs on. Only these exchange weight, so every pose without breast movement stays the same.
        /// </summary>
        public Changed Make(float[] want, int[] side, Transform[] target, Transform[] rest, Func<Transform, bool> all, Func<int, Transform, bool> below, Func<Transform, Transform> twin)
        {
            var bone = bones.ToList(); var bp = bind.ToList(); var sk = skin.ToList(); int near = 0; int[] to = { -1, -1 }, back = { -1, -1 };
            Func<Transform, int, int> index = (t, like) =>
            {
                int i = bone.IndexOf(t); if (i < 0) i = bone.FindIndex(b => b && twin(b) == t); if (i >= 0) return i;
                bone.Add(t); sk.Add(sk[like]); bp.Add(t.worldToLocalMatrix * sk[like]); return bone.Count - 1;                                      // rests exactly where the bone it replaces holds the skin
            };
            var mine = bones.Select(b => b && all(b)).ToArray(); bool[][] sub = { bones.Select(b => b && below(0, b)).ToArray(), bones.Select(b => b && below(1, b)).ToArray() };
            var per = new byte[own.Length]; var o = new List<BoneWeight1>(w.Length); var v = (Vector3[])own.Clone(); int n = 0, moved = 0; var a = new List<BoneWeight1>();
            for (int i = 0; i < own.Length; i++)
            {
                a.Clear(); a.AddRange(Of(i));
                if (want[i] >= 0 && a.Count > 0)
                {
                    int s = side[i]; near = a[0].boneIndex; if (back[s] < 0) { int h = a.FindIndex(x => bones[x.boneIndex] && (bones[x.boneIndex] == rest[s] || twin(bones[x.boneIndex]) == rest[s])); back[s] = h >= 0 ? a[h].boneIndex : index(rest[s], near); } if (to[s] < 0) to[s] = index(target[s], back[s]);
                    float held = 0, under = 0, chest = 0; foreach (var x in a) { if (mine[x.boneIndex]) { held += x.weight; if (sub[s][x.boneIndex]) under += x.weight; } else if (x.boneIndex == back[s]) chest += x.weight; }
                    float g = Mathf.Min(want[i], held + chest), keep = under > 0 ? Mathf.Min(1, g / under) : 0; var now = new Dictionary<int, float>(); Action<int, float> add = (b, x) => { float q; now.TryGetValue(b, out q); now[b] = q + x; };
                    foreach (var x in a) if (sub[s][x.boneIndex]) add(x.boneIndex, x.weight * keep); else if (!mine[x.boneIndex] && x.boneIndex != back[s]) add(x.boneIndex, x.weight);
                    add(to[s], g - under * keep); add(back[s], held + chest - g);
                    var top = now.Where(x => x.Value > 1e-5f).OrderByDescending(x => x.Value).ThenBy(x => x.Key).Take(4).ToArray(); float sum = top.Sum(x => x.Value); a.Clear(); foreach (var x in top) a.Add(new BoneWeight1 { boneIndex = x.Key, weight = x.Value / sum }); n++;
                    // where a breast bone was scaled or moved by hand, the exchange would change the shape at rest: put the vertex back where it was
                    var m = Matrix4x4.zero; foreach (var x in a) { var q = sk[x.boneIndex]; for (int k = 0; k < 16; k++) m[k] += q[k] * x.weight; }
                    if ((m.MultiplyPoint3x4(worn[i]) - world[i]).magnitude > 2e-5f) { v[i] = m.inverse.MultiplyPoint3x4(world[i]) - (worn[i] - own[i]); moved++; }
                }
                per[i] = (byte)a.Count; o.AddRange(a);
            }
            var copy = UnityEngine.Object.Instantiate(mesh); copy.name = mesh.name; if (moved > 0) copy.vertices = v; copy.bindposes = bp.ToArray();
            using (var x = new NativeArray<byte>(per, Allocator.Temp)) using (var z = new NativeArray<BoneWeight1>(o.ToArray(), Allocator.Temp)) copy.SetBoneWeights(x, z);
            return new Changed { mesh = copy, bones = bone.ToArray(), vertices = n, reshaped = moved };
        }
    }

    /// <summary>Plain arithmetic on up to four threads. Nothing of Unity's objects may be touched inside.</summary>
    internal static class Work
    {
        static readonly System.Threading.Tasks.ParallelOptions Four = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 };
        public static void Each(int n, Action<int> job)
        {
            if (n < 500) { for (int i = 0; i < n; i++) job(i); return; } const int block = 250;
            Run((n + block - 1) / block, b => { int end = Math.Min(n, (b + 1) * block); for (int i = b * block; i < end; i++) job(i); });
        }
        public static void Run(int n, Action<int> job) { try { System.Threading.Tasks.Parallel.For(0, n, Four, job); } catch (AggregateException e) { throw e.InnerException; } }
    }
}
