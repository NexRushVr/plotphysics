using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Looks at the avatar's own skin weights and says whether they are good for realistic motion. Reads only, changes nothing. Start here: WeightCheck.Run(component).
    ///
    /// How: 19 places from the simulation are laid on the breast. From the weights there and the way the rig shares its movement between the bones follows how far each place
    /// moves, and from that how far the motion is from the simulation, today and with ideal weights. The verdict is about a chest without support, where weights matter most.
    /// Limit: the middle of the widest gap between 18 common bodies. Right on 24 of 24 bodies (6 of them not used for the limit) and on 189 of 192 when their weights were damaged or repaired on purpose; the 3 wrong ones were within 0.09 mm of the limit.
    /// "Right" means: the same answer as the full simulation score. It says nothing about taste.
    /// </summary>
    internal static class WeightCheck
    {
        public const string Fine = "fine", Better = "could_be_better", None = "no_breast_weights", Unknown = "unknown";
        const double Limit = 0.75;                                                   // mm, expected gain without support

        public class Result
        {
            public string verdict, reason; public double gainNoSupportMm, gainBraMm; public float tipFollows; public bool uneven; public string mesh = "";      // reason: see Why
            /// <summary>One short line for the list of findings.</summary>
            public string Title(bool japanese) { return Pick(Titles[verdict], japanese); }
            /// <summary>One sentence that says why.</summary>
            public string Why(bool japanese) { return string.Format(Pick(Reasons[reason], japanese), Mathf.RoundToInt(100 * tipFollows)); }
            /// <summary>What ideal weights would bring, or an empty text if that says nothing here.</summary>
            public string Gain(bool japanese) { if (verdict != Better && verdict != Fine) return ""; string a = Mm(gainNoSupportMm), b = Mm(gainBraMm); return a == "0.0" && b == "0.0" ? Pick(NoGain, japanese) : string.Format(Pick(GainText, japanese), a, b); }
            /// <summary>Left and right are weighted differently, or an empty text.</summary>
            public string Note(bool japanese) { return uneven ? Pick(Uneven, japanese) : ""; }
            static string Mm(double x) { return Math.Max(0, x).ToString("0.0", CultureInfo.InvariantCulture); }
        }
        static string Pick(string[] t, bool japanese) { return t[japanese ? 1 : 0]; }

        internal static readonly Dictionary<string, string[]> Titles = new Dictionary<string, string[]> {
            { Fine, new[] { "Skin weights: fine", "スキンウェイト: 良好" } },
            { Better, new[] { "Skin weights: could be better", "スキンウェイト: 改善の余地あり" } },
            { None, new[] { "Skin weights: no breast weights", "スキンウェイト: 胸のウェイトなし" } },
            { Unknown, new[] { "Skin weights: not checked", "スキンウェイト: 未確認" } } };
        internal static readonly Dictionary<string, string[]> Reasons = new Dictionary<string, string[]> {
            { "natural", new[] { "The skin follows the chest bones much like it does in the simulation.", "肌の動き方がシミュレーションとほぼ同じです。" } },
            { "small", new[] { "The skin does not follow quite like in the simulation, but the difference is small.", "シミュレーションとの違いはありますが、わずかです。" } },
            { "block", new[] { "The skin around the breast moves almost as far as the tip, so the chest moves like one block.", "胸の周りの肌が先端とほぼ同じだけ動くため、胸全体がひとかたまりで動きます。" } },
            { "narrow", new[] { "Only a small area around the tip moves with the chest bones, so the edge looks hard.", "先端の周りの狭い範囲しか動かないため、境目が硬く見えます。" } },
            { "tip", new[] { "The tip follows only {0}% of the movement, so the motion looks weaker than it should.", "先端が動きの {0}% しか追わないため、本来より動きが弱く見えます。" } },
            { "no_bones", new[] { "This avatar has no chest bones, so nothing can move its chest.", "このアバターには胸のボーンがないため、胸を動かせません。" } },
            { "no_skin", new[] { "The chest bones are there, but no skin follows them.", "胸のボーンはありますが、肌が追従していません。" } },
            { "cut_away", new[] { "Your avatar's body is cut away under the clothes, so its chest weights can't be checked.", "アバターの体が服の下で切り取られているため、胸のウェイトを確認できません。" } },
            { "not_readable", new[] { "The body mesh cannot be read. Turn on Read/Write in the import settings of its model, then look again.", "体のメッシュを読み取れません。モデルのインポート設定で Read/Write を有効にしてから、もう一度確認してください。" } } };
        static readonly string[] GainText = { "Ideal weights would bring the motion about {0} mm closer to the simulation without support, and {1} mm with a bra.", "理想的なウェイトなら、支えなしで約 {0} mm、ブラありで約 {1} mm シミュレーションに近づきます。" };
        static readonly string[] NoGain = { "Other weights would gain next to nothing.", "ウェイトを変えてもほとんど変わりません。" };
        static readonly string[] Uneven = { "Left and right are weighted differently.", "左右でウェイトが異なります。" };

        /// <summary>The result for the "inspect" answer.</summary>
        public static JsonObject Json(Result r)
        {
            bool known = r.verdict == Better || r.verdict == Fine; return new JsonObject { { "verdict", r.verdict }, { "reason", r.reason }, { "gain_mm_no_support", known ? (object)Math.Round(Math.Max(0, r.gainNoSupportMm), 1) : null }, { "gain_mm_bra", known ? (object)Math.Round(Math.Max(0, r.gainBraMm), 1) : null }, { "tip_follows", known ? (object)Math.Round((double)r.tipFollows, 2) : null }, { "left_right_differ", r.uneven }, { "mesh", r.mesh }, { "text", Text(r, false) } };
        }
        /// <summary>Everything in a few sentences, for the window: title, why, what Smooth body weight painting would bring.</summary>
        public static string Text(Result r, bool japanese) { return string.Join(japanese ? "" : " ", new[] { r.Title(japanese) + (japanese ? "。" : "."), r.Why(japanese), r.Gain(japanese), r.Note(japanese) }.Where(x => x != "").ToArray()); }

        /// <summary>For an avatar with the component on it. Problems other than missing breast bones are thrown as BuildError, as everywhere in the tool.</summary>
        public static Result Run(PlotPhysics s)
        {
            Skeleton k; try { k = Skeleton.Read(s); } catch (BuildError e) { if (e.code != "bones_not_found" || e.left) throw; return new Result { verdict = None, reason = "no_bones" }; }     // e.left: bones without a usable name were found, the user has to confirm them first
            return Run(k, s.sizeMl);
        }

        /// <summary>The same when the bones are known already. ml: the size that is set or was measured.</summary>
        public static Result Run(Skeleton k, float ml)
        {
            var breast = new HashSet<Transform>(k.Driven().SelectMany(b => b.GetComponentsInChildren<Transform>(true))); var arms = new HashSet<Transform>(); if (k.armL && k.armR) foreach (var a in new[] { k.armL, k.armR }) arms.UnionWith(a.GetComponentsInChildren<Transform>(true)); else arms.UnionWith(k.root.GetComponentsInChildren<Transform>(true).Where(t => ArmName.IsMatch(t.name)));
            bool shut, cut; var skin = Body(k, breast, arms, out shut, out cut); if (skin == null) return new Result { verdict = shut || cut ? Unknown : None, reason = shut ? "not_readable" : cut ? "cut_away" : "no_skin" }; var drawn = new bool[skin.at.Length]; foreach (int i in skin.triangles) drawn[i] = true;
            var r = new Result { mesh = skin.name }; var gain = new double[2]; float[][] seen = new float[2][]; var off = new float[Points]; float[] target = null; int sides = 0;
            for (int side = 0; side < 2; side++)
            {
                int tip = -1; for (int i = 0; i < skin.at.Length; i++) if (drawn[i] && skin.breast[i] > 0.3f && (side == 0 ? -skin.at[i].x : skin.at[i].x) > 0 && (tip < 0 || skin.at[i].z > skin.at[tip].z)) tip = i; if (tip < 0) continue; sides++;
                for (int u = 0; u < 2; u++)                                           // 0 = without support, 1 = with a bra
                {
                    var c = Case.Of(u, ml); var follow = skin.Follow(k, u == 0 ? Support.None : Support.Bra); var x = Places(skin, follow, side, tip, c, true); var y = Places(skin, follow, side, tip, c, false); gain[u] += (c.Error(x) - c.newOne + c.Error(y) - c.newOther) / 2;
                    if (u == 0) { seen[side] = x; target = c.target; for (int p = 0; p < Points; p++) off[p] += x[p] - c.target[p]; r.tipFollows += x[TipPoint]; }
                }
            }
            if (sides == 0) return new Result { verdict = None, reason = "no_skin", mesh = skin.name };
            r.gainNoSupportMm = gain[0] / sides; r.gainBraMm = gain[1] / sides; r.tipFollows /= sides; for (int p = 0; p < Points; p++) off[p] /= sides; r.uneven = sides == 1 || Enumerable.Range(0, Points).Average(p => Mathf.Abs(seen[0][p] - seen[1][p])) > 0.1f;
            r.verdict = r.gainNoSupportMm >= Limit ? Better : Fine; float more = off.Where((o, p) => p != TipPoint && o > 0).Sum(o => o * o), less = off.Where((o, p) => p != TipPoint && o < 0).Sum(o => o * o);
            r.reason = r.verdict == Fine ? r.gainNoSupportMm < 0.25 ? "natural" : "small" : r.tipFollows < 0.85f && more < 4 * less ? "tip" : more >= less ? "block" : "narrow"; return r;
        }

        // ---- reading the skin
        static readonly Regex ArmName = new Regex("arm(?!ature)|elbow|hand|wrist|finger|thumb", RegexOptions.IgnoreCase);

        class Skin
        {
            public string name; public SkinnedMeshRenderer renderer; public Vector3[] at; public int[] triangles; public float[] breast; public bool[] arm; public BoneWeight[] w; public Transform[] bones;   // at: right, up, forward on a body 1.70 m tall
            public float[] Follow(Skeleton k, Support s)
            {
                var part = new Dictionary<Transform, float>(); foreach (var o in k.outputs[0].Concat(k.outputs[1])) part[o.bone] = o.Part(s);
                return Sum(w, bones.Select(b => { for (var t = b; t && t != k.root; t = t.parent) { float f; if (part.TryGetValue(t, out f)) return f; } return 0; }).ToArray());
            }
        }
        static float[] Sum(BoneWeight[] w, float[] f) { return w.Select(x => (x.weight0 > 0 ? x.weight0 * f[x.boneIndex0] : 0) + (x.weight1 > 0 ? x.weight1 * f[x.boneIndex1] : 0) + (x.weight2 > 0 ? x.weight2 * f[x.boneIndex2] : 0) + (x.weight3 > 0 ? x.weight3 * f[x.boneIndex3] : 0)).ToArray(); }

        /// <summary>The body with further pieces of the same skin, by the same rule as for new weights. shut: it cannot be read; cut: hardly any skin is left on the chest.</summary>
        static Skin Body(Skeleton k, HashSet<Transform> breast, HashSet<Transform> arms, out bool shut, out bool cut)
        {
            shut = cut = false; bool large = false; var all = new List<Skin>(); foreach (var r in k.root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.sharedMesh || Skeleton.InClone(r.transform, k.root)) continue; if (!r.sharedMesh.isReadable) { if (!r.bones.Any(b => b && breast.Contains(b))) continue; if (r.sharedMesh.bounds.size.magnitude * r.transform.lossyScale.x > 0.6f * k.Scale) large = true; shut = true; continue; } var m = r.sharedMesh; var bind = m.bindposes; var b = new Transform[bind.Length]; Array.Copy(r.bones, b, Math.Min(b.Length, r.bones.Length)); var w = m.boneWeights; if (w.Length == 0 || b.Length == 0) continue;
                all.Add(new Skin { name = r.name, renderer = r, w = w, bones = b, triangles = m.triangles, breast = Sum(w, b.Select(t => t && breast.Contains(t) ? 1f : 0).ToArray()) });
            }
            var found = new BodySkin(all.Select(s => new BodySkin.Piece { r = s.renderer, triangles = s.triangles, bones = s.bones, main = i => s.w[i].boneIndex0, points = s.renderer.sharedMesh.vertices, size = s.renderer.transform.lossyScale.x, breast = s.breast, place = () => Placed(k, s).at }).ToList(), k.root, (Quaternion.Inverse(k.root.rotation) * (k.chest.position - k.root.position)).z / k.Scale - 0.02f);
            if (large || shut && (found.pieces.Count == 0 || found.pieces[0].used < 15)) return null; shut = false; if (found.pieces.Count == 0) return null; cut = found.Cut; if (cut) return null;      // the body itself may be the one that cannot be read
            Skin body = null; foreach (var p in found.pieces) { var s = Placed(k, all.First(x => x.renderer == p.r)); s.arm = Sum(s.w, s.bones.Select(t => t && arms.Contains(t) ? 1f : 0).ToArray()).Select(x => x > 0.5f).ToArray(); body = body == null ? s : Join(body, s); } return body;
        }
        /// <summary>Where the points are, worn as they are now, in body axes.</summary>
        static Skin Placed(Skeleton k, Skin s)
        {
            if (s.at != null) return s; var r = s.renderer; var bind = r.sharedMesh.bindposes; var v = Worn(r, r.sharedMesh); var turn = Quaternion.Inverse(k.root.rotation); var now = s.bones.Select((t, i) => (t ? t : r.transform).localToWorldMatrix * bind[i]).ToArray(); var o = k.root.position; float scale = 1 / k.Scale; var w = s.w; s.at = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) { var x = w[i]; var p = v[i]; Vector3 q = Vector3.zero; if (x.weight0 > 0) q += x.weight0 * now[x.boneIndex0].MultiplyPoint3x4(p); if (x.weight1 > 0) q += x.weight1 * now[x.boneIndex1].MultiplyPoint3x4(p); if (x.weight2 > 0) q += x.weight2 * now[x.boneIndex2].MultiplyPoint3x4(p); if (x.weight3 > 0) q += x.weight3 * now[x.boneIndex3].MultiplyPoint3x4(p); s.at[i] = turn * (q - o) * scale; }
            return s;
        }
        static Skin Join(Skin a, Skin b)
        {
            int n = a.at.Length, o = a.bones.Length; return new Skin { name = a.name + " + " + b.name, at = a.at.Concat(b.at).ToArray(), triangles = a.triangles.Concat(b.triangles.Select(i => i + n)).ToArray(), breast = a.breast.Concat(b.breast).ToArray(), arm = a.arm.Concat(b.arm).ToArray(), bones = a.bones.Concat(b.bones).ToArray(),
                w = a.w.Concat(b.w.Select(x => { x.boneIndex0 += o; x.boneIndex1 += o; x.boneIndex2 += o; x.boneIndex3 += o; return x; })).ToArray() };
        }
        /// <summary>The points with the blendshapes as they are set now.</summary>
        static Vector3[] Worn(SkinnedMeshRenderer r, Mesh m)
        {
            var v = m.vertices; Vector3[] d = null, e = null; for (int s = 0; s < m.blendShapeCount; s++)
            {
                float x = r.GetBlendShapeWeight(s); if (x == 0) continue; if (d == null) { d = new Vector3[v.Length]; e = new Vector3[v.Length]; } int n = m.GetBlendShapeFrameCount(s), f = 0; while (f < n - 1 && m.GetBlendShapeFrameWeight(s, f) < x) f++;
                float hi = m.GetBlendShapeFrameWeight(s, f), lo = f > 0 ? m.GetBlendShapeFrameWeight(s, f - 1) : 0, t = Mathf.Approximately(hi, lo) ? 1 : (x - lo) / (hi - lo); m.GetBlendShapeFrameVertices(s, f, d, null, null); if (f > 0) m.GetBlendShapeFrameVertices(s, f - 1, e, null, null); for (int i = 0; i < v.Length; i++) v[i] += f > 0 ? Vector3.LerpUnclamped(e[i], d[i], t) : d[i] * t;
            }
            return v;
        }

        // ---- the 19 places
        const int Points = 19, TipPoint = 14;
        /// <summary>How far each place follows. fit: widths are stretched so that the tips meet; otherwise the places are only moved there.</summary>
        static float[] Places(Skin s, float[] follow, int side, int tip, Case c, bool fit)
        {
            float high = s.at[tip].y; var close = s.at.Select(p => Mathf.Abs(p.y - high) <= 0.22f).ToArray();
            float sign = side == 0 ? -1 : 1; Func<int, Vector3> at = i => new Vector3(sign * s.at[i].x, s.at[i].y, s.at[i].z); var top = at(tip); float wide = fit ? top.x / c.place[TipPoint].x : 1, move = fit ? 0 : top.x - c.place[TipPoint].x;
            var want = c.place.Select(p => new Vector3(p.x * wide + move, top.y + p.y, top.z + p.z)).ToArray(); var best = Enumerable.Repeat(9f, Points).ToArray(); var r = new float[Points]; var t = s.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                if (!close[t[i]]) continue; Vector3 a = at(t[i]); if (a.x < -0.002f || s.arm[t[i]] || s.arm[t[i + 1]] || s.arm[t[i + 2]]) continue; Vector3 b = at(t[i + 1]), d = at(t[i + 2]); if (b.x < -0.002f || d.x < -0.002f || Mathf.Abs(b.y - top.y) > 0.22f || Mathf.Abs(d.y - top.y) > 0.22f) continue;
                var mid = (a + b + d) / 3; float round = Mathf.Sqrt(Mathf.Max((a - mid).sqrMagnitude, Mathf.Max((b - mid).sqrMagnitude, (d - mid).sqrMagnitude)));
                for (int p = 0; p < Points; p++) { float near = (want[p] - mid).magnitude - round; if (near > 0 && near * near >= best[p]) continue; var q = Closest(want[p], a, b, d); float l = (a * q.x + b * q.y + d * q.z - want[p]).sqrMagnitude; if (l < best[p]) { best[p] = l; r[p] = follow[t[i]] * q.x + follow[t[i + 1]] * q.y + follow[t[i + 2]] * q.z; } }
            }
            return r;
        }
        /// <summary>The closest point of a triangle, as shares of its corners.</summary>
        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap); if (d1 <= 0 && d2 <= 0) return new Vector3(1, 0, 0);
            var bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0 && d4 <= d3) return new Vector3(0, 1, 0);
            float vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) { float v = d1 / Mathf.Max(d1 - d3, 1e-20f); return new Vector3(1 - v, v, 0); }
            var cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0 && d5 <= d6) return new Vector3(0, 0, 1);
            float vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) { float w = d2 / Mathf.Max(d2 - d6, 1e-20f); return new Vector3(1 - w, 0, w); }
            float va = d3 * d6 - d5 * d4; if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { float w = (d4 - d3) / Mathf.Max(d4 - d3 + d5 - d6, 1e-20f); return new Vector3(0, 1 - w, w); }
            float s = va + vb + vc; return s <= 0 ? new Vector3(1, 0, 0) : new Vector3(va / s, vb / s, vc / s);
        }

        // ---- the simulation in numbers
        /// <summary>Error in mm if place p moves f[p] times the tip: sqrt(A mean(f f) - 2 mean(B f) + D). Our own simulation results, body 1.70 m tall.</summary>
        class Case
        {
            public double newOne, newOther, a, d; public double[] b; public float[] target; public Vector3[] place;      // place: metres; outward from the middle line, up and forward from the tip
            Case low, high; double t;
            public double Error(float[] f) { return low != null ? low.Error(f) * (1 - t) + high.Error(f) * t : Math.Sqrt(Math.Max(0, a * f.Average(x => (double)x * x) - 2 * f.Select((x, i) => x * b[i]).Average() + d)); }
            static Case[] all;
            /// <summary>support: 0 none, 1 bra. Sizes in between are blended.</summary>
            public static Case Of(int support, float ml)
            {
                if (all == null) all = Numbers.Select(l => { var x = l.Split(' ').Select(q => double.Parse(q, CultureInfo.InvariantCulture)).ToArray(); return new Case { t = x[0], newOne = x[1], newOther = x[2], a = x[3], d = x[4], b = x.Skip(5).Take(Points).ToArray(), target = x.Skip(5 + Points).Take(Points).Select(q => (float)q).ToArray(), place = Enumerable.Range(0, Points).Select(i => new Vector3((float)x[5 + 2 * Points + 3 * i], (float)x[6 + 2 * Points + 3 * i], (float)x[7 + 2 * Points + 3 * i]) / 1000).ToArray() }; }).ToArray();
                int n = all.Length / 2, o = support * n, i0 = 0; ml = Mathf.Clamp(ml, (float)all[o].t, (float)all[o + n - 1].t); while (i0 < n - 2 && all[o + i0 + 1].t < ml) i0++; Case p = all[o + i0], q2 = all[o + i0 + 1]; double k = (ml - p.t) / (q2.t - p.t); float kf = (float)k;
                return new Case { low = p, high = q2, t = k, newOne = p.newOne * (1 - k) + q2.newOne * k, newOther = p.newOther * (1 - k) + q2.newOther * k, target = p.target.Select((x, i) => Mathf.Lerp(x, q2.target[i], kf)).ToArray(), place = p.place.Select((x, i) => Vector3.Lerp(x, q2.place[i], kf)).ToArray() };
            }
        }
        static readonly string[] Numbers = {
            // numbers begin: size; error of new weights, two ways to lay the points; A; D; B; target; places (mm). First without support, then with a bra.
            "200 1.786 1.83 15.51 9.469 4.858 7.02 4.825 8.009 10.84 10.56 7.394 6.358 11.52 14.7 12.18 6.536 5.814 11.8 15.57 13.08 7.362 8.332 12.74 0.215 0.317 0.223 0.394 0.551 0.533 0.336 0.385 0.703 0.896 0.697 0.286 0.355 0.74 1 0.813 0.365 0.431 0.753 38.59 73.79 -16.32 62.72 72.4 -17.94 32.4 62.31 -10.45 60.03 61.81 -12.63 91.13 57.24 -17.57 115 53.12 -29.78 132.6 54.33 -49.9 35.54 22.23 2.547 61.07 24.42 2.612 95.38 24.88 -6.727 125.3 24.99 -33.43 136 20.61 -66.12 35.59 -0.05202 6.973 64.58 0.018 8.903 97.49 0 0 126.4 -0.509 -30.48 133.8 -1.232 -64.02 68.13 -35.63 7.406 96.73 -30.1 -1.653",
            "400 3.083 3.25 101.6 36.69 16.05 27.62 16.68 35.38 51.02 44.77 21.84 30.76 65.24 85.8 58.57 16.43 27.73 70.97 99.61 71.17 21.34 44.3 77.27 0.101 0.18 0.114 0.255 0.403 0.378 0.184 0.286 0.613 0.828 0.586 0.146 0.277 0.712 1 0.752 0.2 0.367 0.712 30.04 82.49 -36.6 57.57 81.82 -36.44 23.46 69.11 -30.48 54.63 70.36 -29 91.07 66.51 -31.99 118.9 61.47 -46.22 137.7 61.53 -71.07 26.26 25.26 -10.46 55.75 29.13 -4.562 98.05 30.42 -12.29 132.8 29.4 -47.09 138.8 21.84 -89.39 26.15 -0.5225 -4.655 59.84 -0.07932 6.377 101.8 0 0 135.9 -0.8174 -41.01 136.7 -1.968 -86.34 64.05 -42.53 -1.405 99.55 -37.1 -6.629",
            "534.21 4.038 4.24 193.2 62.83 23.75 45.72 25.12 59.83 87.8 71.23 28.94 50.26 118.9 158.8 95.02 18.8 45.88 136.4 189.5 123 28.11 80.32 149.1 0.075 0.146 0.089 0.22 0.353 0.315 0.134 0.255 0.591 0.786 0.509 0.1 0.255 0.72 1 0.696 0.157 0.36 0.724 25.93 86.7 -47.11 55.09 86.3 -46.07 19.27 72.29 -40.86 52.07 74.34 -37.73 91.01 71.08 -39.58 120.8 65.66 -54.74 139.9 64.97 -81.98 22.19 26.59 -18.38 53.11 31.54 -8.431 99.45 33.34 -15.24 136.6 31.78 -54.15 139.2 22.2 -101.4 22.06 -0.6817 -11.98 57.49 -0.1489 4.951 104 0 0 140.9 -0.8382 -46.44 138.1 -2.174 -97.36 62.1 -45.86 -6.464 101.1 -40.84 -9.397",
            "743.54 6.796 7.069 558.5 164.4 64.43 117.2 64.61 146.7 221.5 191.3 83.48 125.1 306.2 418.5 262.4 40.67 129 382.6 514.8 342.8 61.75 234.7 410.7 0.102 0.17 0.114 0.235 0.353 0.318 0.138 0.264 0.596 0.763 0.496 0.08 0.275 0.757 1 0.693 0.135 0.416 0.772 25.92 86.08 -64.05 55.04 86.42 -62.18 19.27 71.66 -57.8 51.89 75.01 -52.73 91.82 72.82 -53.08 122.2 66.83 -69.19 140.2 64.59 -98.66 21.33 26.65 -32.44 52.38 33.21 -16.69 102.4 35.92 -20.9 141.3 33.51 -64.83 139.5 21.67 -118.1 20.96 -1.197 -24.78 56.96 -0.3103 1.062 108.5 0 0 148.1 -1.011 -53.68 139.1 -2.749 -113.5 62.01 -48.22 -17.79 104.2 -44.39 -14.73",
            "984.55 9.762 10.25 736.1 263.4 82.02 125.5 88.89 177.4 252.2 210.2 93.37 196.5 440 537.5 327.8 48.83 208.2 548 714 481.6 91.64 335.4 587.5 0.085 0.137 0.098 0.205 0.305 0.268 0.112 0.272 0.581 0.728 0.451 0.059 0.301 0.764 1 0.659 0.115 0.427 0.793 25.94 85.42 -80.96 55.06 86.46 -78.23 19.28 71 -74.72 51.77 75.66 -67.67 92.68 74.55 -66.49 123.7 67.97 -83.58 140.5 64.18 -115.3 20.52 26.68 -46.45 51.71 34.85 -24.92 105.4 38.53 -26.54 146 35.11 -75.47 139.7 21.14 -134.8 19.92 -1.667 -37.56 56.56 -0.4594 -2.815 113.1 0 0 155.3 -1.37 -60.86 140.1 -3.318 -129.7 62 -50.43 -28.78 107.2 -47.9 -20.07",
            "200 1.391 1.425 7.854 5.879 3.441 4.795 3.393 5.118 6.717 6.839 5.364 4.013 6.203 7.817 7.361 4.686 3.632 5.772 7.489 7.2 4.906 3.699 4.754 0.338 0.487 0.344 0.557 0.768 0.766 0.524 0.507 0.813 1 0.926 0.427 0.411 0.734 1 0.929 0.503 0.291 0.436 38.23 66.14 -16.86 62.43 65 -18.97 32 54.69 -10.95 59.76 54.62 -14.16 91.92 51.36 -17.68 116 46.82 -30.49 133.2 47 -50.79 35.01 15.43 0.9741 61.14 20.51 2.891 96.71 22.21 -6.994 127.5 20.31 -34.84 137 13.35 -67.52 34.42 -6.114 5.84 64.31 -1.696 9.272 99.05 0 0 128.9 -3.209 -32.99 135.5 -7.765 -66.18 65.31 -38.2 3.178 94.38 -29.41 -4.63",
            "400 2.256 2.343 39.11 17.63 8.886 14.7 8.254 17.93 24.59 24.23 14.81 11.7 26.45 35.68 29.23 11.14 10.63 25.11 38.18 30.47 13 16.5 25.98 0.162 0.297 0.173 0.398 0.596 0.551 0.289 0.332 0.698 1 0.792 0.24 0.251 0.654 1 0.886 0.337 0.283 0.544 29.67 69.15 -32.59 57.11 69.62 -32.64 22.84 55.91 -26.31 53.9 59.04 -25.54 91.43 57.7 -28.29 120.3 51.78 -42.67 138.6 48.95 -67.47 23.51 13.86 -7.665 53.88 24.09 0.3247 99.28 28.26 -8.087 136.6 22.46 -44.8 139.8 8.816 -86.39 24.71 -11.35 -1.718 57.74 -3.576 8.17 100.8 0 0 138.4 -5.576 -40.68 138.7 -14.47 -84.44 62.76 -49.69 -1.152 96.73 -38.73 -6.758",
            "534.21 2.519 2.621 52.14 24.37 9.954 19.73 10.1 25.69 37.89 31.86 14.98 18.91 39.6 55.45 39.65 10.38 15.59 35.6 48.04 44.25 14.54 21.4 32.01 0.137 0.276 0.154 0.403 0.621 0.541 0.245 0.39 0.78 1 0.818 0.193 0.287 0.704 1 0.989 0.305 0.325 0.553 25.48 70.96 -40.96 54.47 72.06 -40.15 18.67 56.8 -34.72 51.03 61.5 -32.06 91.16 61.13 -34.05 122.3 54.47 -49.31 141.1 50.15 -76.34 19.69 13.96 -12.59 50.28 25.85 -2.082 100.3 31.05 -9.664 140.5 23.18 -50.42 140.3 6.533 -96.36 18.89 -13.91 -6.486 54.37 -4.489 7.159 101.5 0 0 143.5 -7.177 -44.77 140.2 -17.43 -93.42 61.11 -54.87 -3.58 98.12 -44.46 -8.448",
            "743.54 4.239 4.446 178.4 64.28 25.31 50.66 26.66 69 102.5 82.58 32.54 57.63 119.7 160.9 104 19.82 48.02 119.1 160.4 126.4 28.42 65.62 115.3 0.129 0.229 0.147 0.331 0.487 0.419 0.184 0.364 0.7 0.92 0.634 0.135 0.282 0.731 1 0.832 0.211 0.371 0.689 24.99 67.66 -57.16 54.15 69.47 -56.01 18.3 53.44 -50.91 51.07 59.15 -46.21 92.25 59.55 -46.11 123.9 52.82 -62.67 141.6 46.78 -92.09 18.98 10.77 -25.84 50.17 24.59 -9.604 103.9 32.17 -14.84 145.7 22.45 -61.02 140.7 1.865 -111.9 18.36 -17.85 -18.3 55.86 -6.212 3.279 107.2 0 0 150.7 -9.1 -51.89 141.1 -22.04 -108.2 62.89 -58.75 -12.61 103.2 -47.88 -12.3",
            "984.55 6.299 6.377 387.2 126.7 55.88 109.7 53.14 138.6 214.5 192 73.09 114.2 239.9 334.8 248.8 36.23 91.8 232 303 265.6 46.84 130.9 219.1 0.141 0.261 0.145 0.355 0.558 0.501 0.198 0.389 0.757 1 0.758 0.112 0.302 0.765 1 0.88 0.163 0.383 0.692 25.6 69.17 -74.54 55.26 69.68 -71.28 18.77 55.27 -68.54 51.83 60.03 -60.36 94.4 60.03 -57.52 125.8 52.56 -75.52 141.3 47.36 -108.6 19.2 12.19 -40.1 50.95 25.25 -16.09 109.4 33.76 -17.72 151.7 22.65 -71.04 140.9 2.845 -128.8 18.32 -16.3 -31.68 58.15 -6.892 -0.8449 113.2 0 0 158.8 -9.925 -59.93 141.9 -21.23 -124.7 64.52 -59.87 -23.43 108.9 -50.67 -18.32",
            // numbers end
        };
    }
}
