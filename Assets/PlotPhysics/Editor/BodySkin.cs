using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Finds the person's own skin among the meshes of an avatar. Clothes can cover more of the chest than the body does, above all where the body was cut away
    /// below them, so size says nothing. The body is the mesh that also reaches the hands or the feet and other parts of the person.
    /// </summary>
    internal class BodySkin
    {
        /// <summary>One mesh. breast: how much of each point hangs on breast bones; at: right, up, forward on a body 1.70 m tall, asked for only when needed.</summary>
        public class Piece
        {
            public SkinnedMeshRenderer r; public int[] triangles; public Transform[] bones; public Func<int, int> main; public float[] breast; public Func<Vector3[]> place; public float size = 1; public Vector3[] points;       // points and size: enough for areas, without placing the mesh
            internal bool[] drawn; internal float area; internal int kinds, human; internal bool ends; public int used; Vector3[] at; public Vector3[] At { get { return at ?? (at = place()); } }
        }
        /// <summary>Below this part of the chest with skin on it, nothing can be said about the skin. 24 whole bodies have 0.86 to 1.</summary>
        public const float Enough = 0.7f; const float Radius = 0.05f, Step = 0.005f;
        public readonly List<Piece> pieces = new List<Piece>(); public readonly float covered = 1; public bool Cut { get { return covered < Enough; } }

        /// <summary>all: every readable mesh. behind: how far forward the chest bone lies; only skin in front of it counts.</summary>
        public BodySkin(List<Piece> all, Transform root, float behind)
        {
            var person = new Dictionary<string, HumanBodyBones>(); var exact = new Dictionary<Transform, HumanBodyBones>(); foreach (var h in WeightRig.Human(root)) { exact[h.Value] = h.Key; person[h.Value.name] = h.Key; }
            foreach (var p in all) Look(p, root, exact, person); float most = all.Count == 0 ? 0 : all.Max(p => p.area);
            var body = all.Where(p => p.ends && p.kinds >= 3).OrderByDescending(p => p.human).ThenByDescending(p => p.r.enabled && p.r.gameObject.activeInHierarchy).ThenByDescending(p => p.area).FirstOrDefault();
            if (body == null) body = all.Where(p => p.area > 0.3f * most).OrderByDescending(p => p.used).FirstOrDefault();       // not a humanoid, or a body in pieces: of those that cover a good part of the breast the one that follows most bones
            if (body == null || most == 0) return; pieces.Add(body);
            Func<Vector3, Vector3Int> key = p => Vector3Int.RoundToInt(p * 5000); var edge = new HashSet<Vector3Int>(body.At.Select(key)); foreach (var p in all) if (p != body && p.area > 0.05f * most && p.At.Count(q => edge.Contains(key(q))) >= 8) pieces.Add(p);       // pieces of one body share the points where they meet, 0.2 mm
            for (int s = 0; s < 2; s++) covered = Mathf.Min(covered, Covered(all, s == 0 ? -1 : 1, behind));
        }

        static void Look(Piece p, Transform root, Dictionary<Transform, HumanBodyBones> exact, Dictionary<string, HumanBodyBones> person)
        {
            var t = p.triangles; p.drawn = new bool[p.breast.Length]; foreach (int i in t) p.drawn[i] = true; var v = p.points; for (int i = 0; i < t.Length; i += 3) if (p.breast[t[i]] > 0.3f) p.area += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude * p.size * p.size;
            var points = new int[p.bones.Length]; for (int i = 0; i < p.drawn.Length; i++) if (p.drawn[i]) { int b = p.main(i); if (b >= 0 && b < points.Length) points[b]++; } p.used = points.Count(n => n > 0); var per = new Dictionary<HumanBodyBones, int>();
            for (int b = 0; b < points.Length; b++) if (points[b] > 0) for (var x = p.bones[b]; x && x != root; x = x.parent) { HumanBodyBones h; if (!exact.TryGetValue(x, out h) && !person.TryGetValue(x.name, out h)) continue; int n; per.TryGetValue(h, out n); per[h] = n + points[b]; break; }      // an outfit's own armature is matched by name
            var on = per.Where(x => x.Value >= 3).Select(x => x.Key).ToArray(); p.human = on.Length; var kind = new HashSet<string>(on.Select(Kind)); kind.Remove(""); p.kinds = kind.Count; p.ends = kind.Contains("hand") || kind.Contains("foot");
        }
        static string Kind(HumanBodyBones h)
        {
            if (h == HumanBodyBones.Hips) return "butt"; if (h == HumanBodyBones.Neck || h == HumanBodyBones.Head) return "head"; if (h >= HumanBodyBones.LeftThumbProximal && h <= HumanBodyBones.RightLittleDistal || h == HumanBodyBones.LeftHand || h == HumanBodyBones.RightHand) return "hand";
            if (h == HumanBodyBones.LeftShoulder || h == HumanBodyBones.RightShoulder || h == HumanBodyBones.LeftUpperArm || h == HumanBodyBones.RightUpperArm || h == HumanBodyBones.LeftLowerArm || h == HumanBodyBones.RightLowerArm) return "arm";
            if (h == HumanBodyBones.LeftFoot || h == HumanBodyBones.RightFoot || h == HumanBodyBones.LeftToes || h == HumanBodyBones.RightToes) return "foot"; if (h == HumanBodyBones.LeftUpperLeg || h == HumanBodyBones.RightUpperLeg || h == HumanBodyBones.LeftLowerLeg || h == HumanBodyBones.RightLowerLeg) return "leg"; return "";
        }

        /// <summary>Seen from the front: how much of a disc of 5 cm around the middle of the breast has skin. Where the breast is, everything that hangs on its bones tells, clothes too.</summary>
        float Covered(List<Piece> all, int side, float behind)
        {
            Vector2 middle = Vector2.zero; float sum = 0; foreach (var p in all) if (p.area > 0) { var v = p.At; var t = p.triangles; for (int i = 0; i < t.Length; i += 3) if (p.breast[t[i]] > 0.3f) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], m = (a + b + c) / 3; if (m.x * side <= 0) continue; float f = Vector3.Cross(b - a, c - a).magnitude; sum += f; middle += f * new Vector2(m.x, m.y); } }
            if (sum == 0) return 1; middle /= sum; int n = Mathf.RoundToInt(Radius / Step), w = 2 * n + 1; var hit = new bool[w * w];
            foreach (var p in pieces)
            {
                var v = p.At; var t = p.triangles; for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; if (Mathf.Min(a.z, Mathf.Min(b.z, c.z)) < behind) continue; Vector2 A = (new Vector2(a.x, a.y) - middle) / Step, B = (new Vector2(b.x, b.y) - middle) / Step, C = (new Vector2(c.x, c.y) - middle) / Step; float d = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x); if (Mathf.Abs(d) < 1e-9f) continue;
                    int x0 = Mathf.Max(-n, Mathf.CeilToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)) - .001f)), x1 = Mathf.Min(n, Mathf.FloorToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x)) + .001f)), y0 = Mathf.Max(-n, Mathf.CeilToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)) - .001f)), y1 = Mathf.Min(n, Mathf.FloorToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y)) + .001f));
                    for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { float u = ((x - A.x) * (C.y - A.y) - (y - A.y) * (C.x - A.x)) / d, q = ((B.x - A.x) * (y - A.y) - (B.y - A.y) * (x - A.x)) / d; if (u >= -.001f && q >= -.001f && u + q <= 1.001f) hit[(y + n) * w + x + n] = true; }
                }
            }
            int on = 0, of = 0; for (int x = -n; x <= n; x++) for (int y = -n; y <= n; y++) if (x * x + y * y <= n * n) { of++; if (hit[(y + n) * w + x + n]) on++; } return on / (float)of;
        }
    }
}
