using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    // The file format: see tools/make_presets.py in the repository. Matrices are row by row, in body axes: x = left, y = up, z = forward.
    [Serializable] internal class PresetFile { public int version; public float body_height_m, lever_m, arm_slow_s, arm_smooth_s; public string source; public PresetCase[] cases; }
    [Serializable] internal class PresetCase { public float size_ml, upper_leg_weight; public string support, basis; public float[] tip; public PresetBone bone; public PresetReadout[] readouts; }
    [Serializable] internal class PresetBone { public float[] root, direction, limit_rotation; public float length, pull, spring, angle, stretch, squish, yaw_deg, side_smoothing_s; }
    [Serializable] internal class PresetReadout { public float softness, smoothing_s, right_delay_s, fore, fore_deg, fold_y, fold_z, aim_m, quiet_m, aim_gain, quiet_gain, right_gain; public float[] bone, upright, arm; }      // smoothing_s: the softer the chest, the later it follows. A time constant in seconds, 0 = none

    // live-smooth.json and live.json: one hidden bone per size that serves every support. A support is a set of weights for the same readers. Flat arrays, see tools/make_live.py in the repository.
    [Serializable] internal class LiveFile { public int version; public float[] softness; public LiveSize[] sizes; }
    [Serializable] internal class LiveSize { public float size_ml; public PresetBone bone; public float[] shapes_bone, shapes_upright, shapes_arm, weights, smoothing_s; }      // smoothing_s: one number per softness step

    /// <summary>Settings for an avatar whose support changes while it is worn.</summary>
    internal class LiveChoice
    {
        public PresetBone bone; public float[] steps; public float[][] boneShapes, uprightShapes; public float[] armShape, weights, smoothing;
        /// <summary>Weight of each reader (2 bone, 2 upright, 1 arm swing) for one support and softness, 0 to 1.</summary>
        public float[] Weights(Support s, float softness)
        {
            float t; int i = Step(softness, out t), at = (int)s * steps.Length;
            return Enumerable.Range(0, 5).Select(n => Mathf.Lerp(weights[(at + i) * 5 + n], weights[(at + i + 1) * 5 + n], t)).ToArray();
        }
        /// <summary>Time constant of the smoothing for one softness, in seconds.</summary>
        public float Smoothing(float softness) { float t; int i = Step(softness, out t); return smoothing == null || smoothing.Length == 0 ? 0 : Mathf.Lerp(smoothing[i], smoothing[i + 1], t); }
        int Step(float softness, out float t) { int i = 0; while (i < steps.Length - 2 && softness >= steps[i + 1]) i++; t = Mathf.Clamp01((softness - steps[i]) / (steps[i + 1] - steps[i])); return i; }
    }

    /// <summary>How a breast with a root bone and a main bone shares the movement. The main bone gets all of it, the root bone 1 - a * c.</summary>
    [Serializable] internal class BoneRule
    {
        [Serializable] public class PerSupport { public float none, bikini, bra, sports, max; }
        public int version; public PerSupport a; public float smallest, ignore_c_below, typical_c;       // typical_c: for avatars whose skin is cut away there
        public float Root(Support s, float c) { return Mathf.Clamp(1 - new[] { a.none, a.bikini, a.bra, a.sports, a.max }[(int)s] * c, smallest, 1); }
    }

    /// <summary>The settings that will really be used, and in words how they relate to what was asked for.</summary>
    internal class PresetChoice
    {
        public PresetFile file; public float[] tip; public PresetBone bone;
        public PresetReadout normal, soft, firm;                                     // as asked, softest and firmest in the file; all three read the same hidden bone
        public float softness, firmest, softest, upperLegWeight, hipBranchOffset;
        public bool clamped, independentButt; public string text;
        public float requestedHipDepth, usedHipDepth, hipMotionScale = 1;
        /// <summary>Where the chosen softness sits between firmest (0) and softest (1).</summary>
        public float SoftnessDial { get { return softest > firmest ? (softness - firmest) / (softest - firmest) : 0; } }
    }

    [Serializable] internal class ChestDepth
    {
        [Serializable] internal class Row { public float size_ml; public float[] fixed_gain, live_gain; }
        public int version;
        public float length, angle, pull, spring, tilt, smoothing_s;
        public Row[] sizes;
        [NonSerialized] public float[] gain;
        public float At(Support support, float soft)
        {
            int i = 3 * (int)support + (soft < 1.5f ? 0 : 1);
            return Mathf.Lerp(gain[i], gain[i+1], (soft - 1) * 2 - i % 3);
        }
    }


    internal static class Presets
    {
        // Found by GUID, so the folder may sit in Assets or in Packages. Since VRChat SDK 3.10.6 constraints can smooth, and the softer half of the dial is made for that. Its settings would be wrong
        // without the smoothing, so a project with an older SDK gets the complete files of 0.1.0-beta.3, which do without.
        static string FileGuid { get { return RigBuilder.CanSmooth ? "5b1f0d7c92e64a3f8c60e7a94d25b318" : "c4e57a0170c84f0ab1d5b6f0c3a7e201"; } }
        static string LiveGuid { get { return RigBuilder.CanSmooth ? "c86a3e41d5f7429b9a1c7f02be5d6043" : "3f6c9b2e8d174a5cb0e1a7d4c52f8b96"; } }
        static int Version { get { return RigBuilder.CanSmooth ? 2 : 1; } }
        const string BonesGuid = "7a2d5f1f4c1e4b7a9d0c3e8b6f2a9c14";
        public static readonly string[] Keys = { "none", "bikini", "bra", "sports", "max" };
        static PresetFile cached; static Hash128 cachedHash;

        static T Read<T>(string guid) where T : class
        {
            string path = AssetDatabase.GUIDToAssetPath(guid); var text = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (!text) throw new BuildError("A settings file of " + ToolInfo.Name + " is missing. Reinstall it.", "install_broken");
            try { return JsonUtility.FromJson<T>(text.text); } catch (ArgumentException) { return null; }
        }

        public static ChestDepth Depth(float ml, bool live)
        {
            var d = Read<ChestDepth>("f18067584d564af5a9588f3910deec8f");
            bool Bad(float[] a) => a == null || a.Length != 15 || a.Any(v => !(v > 0 && v < 20));
            if (d == null || d.version != 1 || d.sizes == null || d.sizes.Length == 0 ||
                !(d.length > 0 && d.angle > 0 && d.tilt > 0 && d.tilt < 1 && d.pull > 0 && d.spring > 0) ||
                d.sizes.Any(r => r == null || !(r.size_ml > 0) || Bad(r.fixed_gain) || Bad(r.live_gain)))
                throw new BuildError("The chest depth settings cannot be read. Reinstall " + ToolInfo.Name + ".", "install_broken");
            var rows = d.sizes.OrderBy(r => r.size_ml).ToArray();
            float v = Mathf.Clamp(ml, rows.First().size_ml, rows.Last().size_ml);
            var a = rows.Last(r => r.size_ml <= v);
            var b = rows.First(r => r.size_ml >= v);
            if (v / a.size_ml < 1.001f) b = a;
            else if (b.size_ml / v < 1.001f) a = b;
            double t = a == b ? 0 : Math.Log((double)v / a.size_ml) / Math.Log((double)b.size_ml / a.size_ml);
            d.gain = live ? Mix(a.live_gain, b.live_gain, t) : Mix(a.fixed_gain, b.fixed_gain, t);
            return d;
        }


        public static BoneRule Bones()
        {
            var f = Read<BoneRule>(BonesGuid); if (f == null || f.version != 1 || f.a == null) throw new BuildError("The bone file cannot be read by this version of " + ToolInfo.Name + ".", "install_broken"); return f;
        }

        public static PresetFile Load()
        {
            var hash = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GUIDToAssetPath(FileGuid));
            if (cached != null && hash == cachedHash) return cached;
            var f = Read<PresetFile>(FileGuid);
            if (f == null || f.version != Version || f.cases == null || f.cases.Length == 0 || RigBuilder.CanSmooth && !f.cases.Any(c => c.readouts.Any(r => r.smoothing_s > 0))) throw new BuildError("The preset file cannot be read by this version of " + ToolInfo.Name + ".", "install_broken");
            cachedHash = hash; return cached = f;
        }

        /// <summary>All sizes in the file, mL per side, small to big. The one list for the window, the measurement and its texts.</summary>
        public static double[] Sizes() { return Load().cases.Select(c => Math.Round((double)c.size_ml, 2)).Distinct().OrderBy(v => v).ToArray(); }
        /// <summary>What stands behind a size: "" = fitted to the simulation, "between" = scaled up, between two checked sizes, "extended" = scaled up and compared with a second simulation, "guess" = scaled up only. For a size in between, the weaker of its two neighbours.</summary>
        public static string Basis(float sizeMl)
        {
            var all = Load().cases; float v = Mathf.Clamp(sizeMl, all.Min(c => c.size_ml), all.Max(c => c.size_ml)); string above = Of(all.Where(c => c.size_ml >= v / 1.001f).OrderBy(c => c.size_ml).First()), below = Of(all.Where(c => c.size_ml <= v * 1.001f).OrderBy(c => c.size_ml).Last());
            return Array.IndexOf(Trust, above) > Array.IndexOf(Trust, below) ? above : below;
        }
        static string Of(PresetCase c) { return c.basis ?? ""; }
        /// <summary>From sure to unsure.</summary>
        static readonly string[] Trust = { "", "between", "extended", "guess" };
        /// <summary>The biggest size that is fitted to the simulation itself.</summary>
        public static double Fitted() { return Math.Round((double)Load().cases.Where(c => Of(c) == "").Max(c => c.size_ml), 2); }
        public static string Label(Support s) { return new[] { "no bra", "bikini", "bra", "sports bra", "max support (estimate)" }[(int)s]; }
        static string Ml(float v) { return v.ToString("0") + " mL"; }

        /// <summary>
        /// Support: always the one that was asked for. Size: every number runs in a straight line over log(size) between the two nearest sizes in the file.
        /// Softness: a straight line between the two nearest softness steps of the same hidden bone. Both were checked in Unity against separate fits.
        /// Outside the range of the file the nearest end is used, and the text says so.
        /// </summary>
        public static PresetChoice Pick(float sizeMl, Support support, float softness, float damping = 1)
        {
            return Pick(Load(), sizeMl, support, softness, damping);
        }

        internal static PresetChoice Pick(PresetFile f, float sizeMl, Support support, float softness, float damping = 1, string supportKey = null)
        {
            var row = f.cases.Where(c => c.support == (supportKey ?? Keys[(int)support])).OrderBy(c => c.size_ml).ToArray();
            if (row.Length == 0) throw new BuildError("The preset file has nothing for \"" + Label(support) + "\". Choose another support.", "support_not_available", Label(support));
            float v = Mathf.Clamp(sizeMl, row[0].size_ml, row[row.Length - 1].size_ml); var a = row.Last(c => c.size_ml <= v); var b = row.First(c => c.size_ml >= v);
            if (v / a.size_ml < 1.001f) b = a; else if (b.size_ml / v < 1.001f) a = b;                                             // 635 means the 635.07 entry
            double t = a == b ? 0 : Math.Log((double)v / a.size_ml) / Math.Log((double)b.size_ml / a.size_ml);
            var r = new PresetChoice { file = f, tip = Mix(a.tip, b.tip, t), upperLegWeight = Mix(a.upper_leg_weight, b.upper_leg_weight, t), firmest = a.readouts.Min(x => x.softness), softest = a.readouts.Max(x => x.softness) };
            r.bone = Mix(a.bone, b.bone, t);
            r.softness = Mathf.Clamp(softness, r.firmest, r.softest);
            Func<float, PresetReadout> at = s => Mix(At(a, s), At(b, s), t); r.normal = at(r.softness); r.soft = at(r.softest); r.firm = at(r.firmest);
            // in words
            r.text = "Using " + (a == b ? Ml(a.size_ml) + ", " + Label(support) + "." : Ml(v) + ", " + Label(support) + " (between the " + Ml(a.size_ml) + " and " + Ml(b.size_ml) + " settings).");
            if (Mathf.Abs(sizeMl / v - 1) > 0.001f) { r.clamped = true; r.text += " You asked for " + Ml(sizeMl) + ", but the settings only cover " + Ml(row[0].size_ml) + " to " + Ml(row[row.Length - 1].size_ml) + "."; }
            if (r.softness != softness) { r.clamped = true; r.text += " Softness " + softness.ToString("0.##") + " is outside the measured range, so " + r.softness.ToString("0.##") + " is used."; }
            if (damping != 1) { r.clamped = true; r.text += " Damping cannot be changed yet, so 1 is used."; }
            return r;
        }

        /// <summary>The same for an avatar whose support changes while it is worn: size blended in the same way, every support included.</summary>
        public static LiveChoice PickLive(float sizeMl)
        {
            var f = Read<LiveFile>(LiveGuid); if (f == null || f.version != Version || f.sizes == null || f.sizes.Length == 0 || RigBuilder.CanSmooth && f.sizes.Any(c => c.smoothing_s == null || c.smoothing_s.Length != f.softness.Length)) throw new BuildError("The clothing file cannot be read by this version of " + ToolInfo.Name + ".", "install_broken");
            var row = f.sizes.OrderBy(c => c.size_ml).ToArray(); float v = Mathf.Clamp(sizeMl, row[0].size_ml, row[row.Length - 1].size_ml); var a = row.Last(c => c.size_ml <= v); var b = row.First(c => c.size_ml >= v);
            if (v / a.size_ml < 1.001f) b = a; else if (b.size_ml / v < 1.001f) a = b; double t = a == b ? 0 : Math.Log((double)v / a.size_ml) / Math.Log((double)b.size_ml / a.size_ml);
            Func<float[], int, float[][]> cut = (x, n) => Enumerable.Range(0, x.Length / n).Select(i => x.Skip(i * n).Take(n).ToArray()).ToArray();
            return new LiveChoice { bone = Mix(a.bone, b.bone, t), steps = f.softness, boneShapes = cut(Mix(a.shapes_bone, b.shapes_bone, t), 9), uprightShapes = cut(Mix(a.shapes_upright, b.shapes_upright, t), 9), armShape = Mix(a.shapes_arm, b.shapes_arm, t), weights = Mix(a.weights, b.weights, t), smoothing = RigBuilder.CanSmooth ? Mix(a.smoothing_s, b.smoothing_s, t) : null };
        }

        internal static PresetBone Mix(PresetBone a, PresetBone b, double t)
        {
            var d = Mix(a.direction, b.direction, t); float n = Mathf.Sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]); for (int i = 0; i < 3; i++) d[i] /= n;
            return new PresetBone { root = Mix(a.root, b.root, t), direction = d, limit_rotation = Mix(a.limit_rotation, b.limit_rotation, t), length = Mix(a.length, b.length, t), pull = Mix(a.pull, b.pull, t), spring = Mix(a.spring, b.spring, t), angle = Mix(a.angle, b.angle, t), yaw_deg = Mix(a.yaw_deg, b.yaw_deg, t), side_smoothing_s = Mix(a.side_smoothing_s, b.side_smoothing_s, t), stretch = Mix(a.stretch, b.stretch, t), squish = Mix(a.squish, b.squish, t) };
        }

        static PresetReadout At(PresetCase c, float softness)
        {
            var s = c.readouts.OrderBy(x => x.softness).ToArray(); var lo = s.LastOrDefault(x => x.softness <= softness) ?? s[0]; var hi = s.FirstOrDefault(x => x.softness >= softness) ?? s[s.Length - 1];
            return Mix(lo, hi, hi.softness > lo.softness ? ((double)softness - lo.softness) / ((double)hi.softness - lo.softness) : 0);
        }
        internal static PresetReadout Mix(PresetReadout a, PresetReadout b, double t) { return new PresetReadout { softness = Mix(a.softness, b.softness, t), smoothing_s = Mix(a.smoothing_s, b.smoothing_s, t), right_delay_s = Mix(a.right_delay_s, b.right_delay_s, t), fore = Mix(a.fore, b.fore, t), fore_deg = Mix(a.fore_deg, b.fore_deg, t), fold_y = Mix(a.fold_y, b.fold_y, t), fold_z = Mix(a.fold_z, b.fold_z, t), aim_m = Mix(a.aim_m, b.aim_m, t), quiet_m = Mix(a.quiet_m, b.quiet_m, t), aim_gain = Mix(a.aim_gain, b.aim_gain, t), quiet_gain = Mix(a.quiet_gain, b.quiet_gain, t), right_gain = Mix(a.right_gain, b.right_gain, t), bone = Mix(a.bone, b.bone, t), upright = Mix(a.upright, b.upright, t), arm = Mix(a.arm, b.arm, t) }; }
        internal static float Mix(float a, float b, double t) { return (float)(a + (b - (double)a) * t); }
        internal static float[] Mix(float[] a, float[] b, double t) { return a.Select((v, i) => Mix(v, b[i], t)).ToArray(); }
    }
}
