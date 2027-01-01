using System;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>Calibrated Butt motion by depth and softness.</summary>
    internal static class ButtGrid
    {
        [Serializable] internal sealed class Table { public int version; public float lever_m, butt_branch_offset_m; public Row[] rows, anime, anime_legacy, p2_anime, dance, round2_natural; public Feel[] feels, aliases; public Feel previous_dance; public string default_feel;
            internal Feel[] Visible => feels.Where(f => !f.hidden).ToArray();
        }
        [Serializable] internal sealed class Feel
        {
            public string key, replacement, profile, label, label_ja, tip, tip_ja;
            public float softness, bounce, strength, top, grid_softness;
            public bool hidden;
            internal string Label(bool japanese) => japanese ? label_ja : label;
            internal string Tip(bool japanese) => japanese ? tip_ja : tip;
        }

        static TextAsset feelAsset;
        static Table feelTable;
        internal static Table Feels
        {
            get
            {
                var asset = ButtRig.FeelAsset();
                if (!asset) throw new Problem("install_broken");
                if (asset != feelAsset)
                {
                    var table = JsonUtility.FromJson<Table>(asset.text);
                    if (table?.feels == null || table.aliases == null || table.previous_dance == null ||
                        table.feels.Any(f => f == null || string.IsNullOrEmpty(f.key) || string.IsNullOrEmpty(f.label) || string.IsNullOrEmpty(f.label_ja)) ||
                        table.feels.Select(f => f.key).Distinct().Count() != table.feels.Length ||
                        table.Visible.Length == 0 || !table.Visible.Any(f => f.key == table.default_feel) ||
                        table.Visible.Select(f => f.softness).Distinct().Count() != table.Visible.Length)
                        throw new Problem("install_broken");
                    feelTable = table;
                    feelAsset = asset;
                }
                return feelTable;
            }
        }

        [Serializable] internal sealed class Row
        {
            public float depth_mm, softness, upper_leg_weight, hop_peak_mm;
            public string support;
            public float[] tip;
            public PresetBone spring;
            public PresetReadout readout;
            public PresetReadout[] live_readouts;
            public float[] bounce_gain, bounce_top_gain;
        }

        public static PresetChoice Read(string json, PlotPhysicsButt butt) => Read(json, ButtSettings.From(butt));

        internal static PresetChoice Read(string json, ButtSettings butt)
        {
            var table = JsonUtility.FromJson<Table>(json);
            if (table?.version != 5 || table.rows == null || !(table.lever_m > 0) || !(table.butt_branch_offset_m >= 0 && table.butt_branch_offset_m <= .30f) ||
                !Enum.IsDefined(typeof(ButtSize), butt.size) ||
                !(butt.softness >= .2f && butt.softness <= 5) || !(butt.strength >= 0 && butt.strength <= 5) || !(butt.bounce >= 0 && butt.bounce <= 1))
                throw new Problem("install_broken");
            var rows = table.rows.Where(row => row.support == "none").ToArray();
            bool Valid(PresetReadout r) => r?.bone?.Length == 9 && r.upright?.Length == 9 && r.arm?.Length == 3;
            if (rows.Length == 0 || rows.Any(row => !(row.depth_mm > 0 && row.depth_mm <= ButtSettings.MaxDimension) ||
                !(row.softness >= .2f && row.softness <= 5) || row.spring == null || row.tip?.Length != 3 ||
                !Valid(row.readout) || row.live_readouts == null || row.live_readouts.Length == 0 ||
                row.live_readouts.Any(r => !Valid(r)))) throw new Problem("install_broken");
            var depths = rows.Select(row => row.depth_mm).Distinct().OrderBy(x => x).ToArray();
            var feel = rows.Select(row => row.softness).Distinct().OrderBy(x => x).ToArray();
            if (rows.Length != depths.Length * feel.Length ||
                rows.GroupBy(row => (row.depth_mm, row.softness)).Any(group => group.Count() != 1))
                throw new Problem("install_broken");
            float requestedDepth = ButtSettings.Depth(butt.size, butt.sizeMl, butt.depthMm);
            float depth = Mathf.Clamp(requestedDepth, depths[0], depths[depths.Length - 1]);
            Row Find(float x, float y) => rows.Single(row => row.depth_mm == x && row.softness == y);
            var selected = table.feels?.FirstOrDefault(f => !f.hidden && Mathf.Approximately(f.softness, butt.softness));
            var round2 = selected?.profile == "round2_natural" ? MotionRows(table.round2_natural) : null;
            T Sample<T>(float softness, Func<Row, T> get, Func<T, T, double, T> mix)
            {
                T At(float x) => round2 == null
                    ? Between(feel, softness, y => get(Find(x, y)), mix)
                    : get(round2.Single(r => r.depth_mm == x));
                return Between(depths, depth, At, mix);
            }
            float sourceSoftness = selected != null && selected.grid_softness > 0 ? selected.grid_softness : butt.softness;
            float soft = Mathf.Clamp(sourceSoftness, feel.First(), feel.Last());
            var choice = new PresetChoice
            {
                file = new PresetFile { lever_m = table.lever_m },
                independentButt = table.butt_branch_offset_m > 0, hipBranchOffset = table.butt_branch_offset_m,
                requestedHipDepth = requestedDepth, usedHipDepth = depth,
                tip = Sample(soft, row => row.tip, Presets.Mix),
                bone = Sample(soft, row => row.spring, Presets.Mix),
                normal = Sample(soft, row => row.readout, MixReadout),
                firm = Sample(soft, row => row.live_readouts.OrderBy(r => r.softness).First(), MixReadout),
                soft = Sample(soft, row => row.live_readouts.OrderBy(r => r.softness).Last(), MixReadout),
                upperLegWeight = Sample(soft, row => row.upper_leg_weight, Presets.Mix),
                softness = soft, firmest = feel.First(), softest = feel.Last()
            };
            float Gain(float[] curve)
            {
                if (curve == null || curve.Length != 11 || curve.Any(x => !(x > 0 && x <= 10)))
                    throw new Problem("install_broken");
                float at = butt.bounce * 10;
                int lower = Mathf.Min(9, Mathf.FloorToInt(at));
                return Mathf.Lerp(curve[lower], curve[lower + 1], at - lower);
            }

            Row[] shaped = selected?.profile == "dance" ? table.dance : selected?.profile == "anime" ? table.p2_anime : null;
            if (shaped != null)
            {
                var measured = MotionRows(shaped);
                Row At(float x) => measured.Single(r => r.depth_mm == x);
                var readout = Between(depths, depth, x => At(x).readout, Presets.Mix);
                float gain = Between(depths, depth, x => Gain(At(x).bounce_gain), Presets.Mix);
                choice.bone = AnimeBounce(Between(depths, depth, x => At(x).spring, Presets.Mix), butt.bounce);
                choice.firm = choice.normal = Scale(readout, gain);
                choice.soft = Scale(readout, gain * selected.top);
                choice.softness = butt.softness;
                return choice;
            }

            Row[] MotionRows(Row[] source)
            {
                if (source == null) throw new Problem("install_broken");
                var selected = source.Where(row => row.support == "none").OrderBy(row => row.depth_mm).ToArray();
                if (!selected.Select(row => row.depth_mm).SequenceEqual(depths) ||
                    selected.Any(row => row.spring == null || !Valid(row.readout)))
                    throw new Problem("install_broken");
                return selected;
            }

            var legacy = table.anime_legacy ?? table.anime;
            if (legacy != null && Mathf.Approximately(butt.softness, 2) && Mathf.Approximately(butt.bounce, .8f))
            {
                var anime = MotionRows(legacy);
                Row At(float x) => anime.Single(row => row.depth_mm == x);
                choice.bone = Between(depths, depth, x => At(x).spring, Presets.Mix);
                choice.normal = Between(depths, depth, x => At(x).readout, Presets.Mix);
                choice.firm = choice.soft = choice.normal;
                LimitDepthMotion(choice, Between(depths, depth, x => At(x).hop_peak_mm, Presets.Mix), 50);
                return choice;
            }
            if (butt.bounce > 0)
            {
                choice.bone = Bounced(choice.bone, butt.bounce);
                choice.normal = Scale(choice.normal, Sample(soft, r => Gain(r.bounce_gain), Presets.Mix));
                choice.soft = Scale(choice.soft, Sample(soft, r => Gain(r.bounce_top_gain), Presets.Mix));
            }
            float cap = Mathf.Approximately(soft, 1) ? 55 : Mathf.Approximately(soft, 2) ? 60 : 50;
            LimitDepthMotion(choice, Sample(soft, row => row.hop_peak_mm, Presets.Mix), cap);
            return choice;
        }

        // A row without the two shaped readers adds nothing through them, so its zero is no right/left gain to blend.
        internal static PresetReadout MixReadout(PresetReadout a, PresetReadout b, double t)
        {
            var mixed = Presets.Mix(a, b, t);
            bool Shaped(PresetReadout r) => r.aim_m > r.quiet_m && r.quiet_m > 0 && r.right_gain > 0;
            bool Without(PresetReadout r) => r.aim_m == 0 && r.quiet_m == 0 && r.aim_gain == 0 && r.quiet_gain == 0 && r.right_gain == 0;
            if (t > 0 && t < 1)
            {
                if (Shaped(a) && Without(b)) mixed.right_gain = a.right_gain;
                else if (Without(a) && Shaped(b)) mixed.right_gain = b.right_gain;
            }
            return mixed;
        }

        static PresetBone AnimeBounce(PresetBone spring, float bounce)
        {
            double start = spring.spring;
            double cosine = Math.Sqrt((1 - spring.pull) / start) * (1 + start) / 2;
            double momentum = bounce <= .8f ? start - .070 * (.8f - bounce) : start + (1 - start) * (bounce - .8f) / .2;
            double root = 2 * Math.Sqrt(momentum) * cosine / (1 + momentum);
            spring.pull = (float)(1 - root * root);
            spring.spring = (float)momentum;
            return spring;
        }

        static void LimitDepthMotion(PresetChoice choice, float referencePeak, float limit)
        {
            if (choice.usedHipDepth <= 80 || !(referencePeak > limit)) return;
            choice.hipMotionScale = limit / referencePeak;
            choice.normal = Scale(choice.normal, choice.hipMotionScale);
            choice.firm = Scale(choice.firm, choice.hipMotionScale);
            choice.soft = Scale(choice.soft, choice.hipMotionScale);
        }

        // The SDK advances this spring at 60 Hz. Interpolate the pole's angle
        // (frequency), then convert back to Pull and Momentum.
        internal static PresetBone Bounced(PresetBone spring, float bounce)
        {
            double retained = 1 - spring.pull;
            double start = Math.Acos(Math.Min(1, Math.Sqrt(retained / spring.spring) * (1 + spring.spring) / 2));
            double angle = Presets.Mix((float)start, 3.5f * 2 * Mathf.PI / 60, bounce);
            double momentum = Mathf.Lerp(spring.spring, 1, bounce);
            double root = 2 * Math.Sqrt(momentum) * Math.Cos(angle) / (1 + momentum);
            var result = Presets.Mix(spring, spring, 0);
            result.pull = (float)(1 - root * root);
            result.spring = (float)momentum;
            return result;
        }

        static PresetReadout Scale(PresetReadout r, float gain) => new PresetReadout
        {
            softness = r.softness, smoothing_s = r.smoothing_s, right_delay_s = r.right_delay_s,
            fore = r.fore * gain, fore_deg = r.fore_deg, fold_y = r.fold_y * gain, fold_z = r.fold_z * gain,
            aim_m = r.aim_m, quiet_m = r.quiet_m, right_gain = r.right_gain,
            aim_gain = r.aim_gain * gain, quiet_gain = r.quiet_gain * gain,
            bone = r.bone.Select(x => x * gain).ToArray(),
            upright = r.upright.Select(x => x * gain).ToArray(),
            arm = r.arm.Select(x => x * gain).ToArray()
        };

        // Monotone calibration from the body-measurement audit. These rounded
        // anchors are independent of the simulated tissue volume in the motion table.
        static readonly float[] BodyVolumes = { 510, 725, 1120, 1240, 1330, 1500, 1630, 1650, 2015, 2050, 2145, 3265, 3765 };
        static readonly float[] BodyDepths = { 60.5f, 70, 71, 78.5f, 82.5f, 83, 83.5f, 85.1f, 87.5f, 90.5f, 92, 118, 161.5f };

        internal static float Reference(float value, bool fromVolume)
        {
            var from = fromVolume ? BodyVolumes : BodyDepths;
            var to = fromVolume ? BodyDepths : BodyVolumes;
            int hi = Array.FindIndex(from, point => point >= value);
            hi = hi < 0 ? from.Length - 1 : Math.Max(1, hi);
            float fraction = (value - from[hi - 1]) / (from[hi] - from[hi - 1]);
            return Mathf.LerpUnclamped(to[hi - 1], to[hi], fraction);
        }

        internal static float UsedDepth(float requested)
        {
            var asset = ButtRig.TableAsset();
            var rows = asset ? JsonUtility.FromJson<Table>(asset.text)?.rows : null;
            if (rows == null || rows.Length == 0) throw new Problem("install_broken");
            return Mathf.Clamp(requested, rows.Min(row => row.depth_mm), rows.Max(row => row.depth_mm));
        }

        static T Between<T>(float[] axis, float value, Func<float, T> read, Func<T, T, double, T> mix)
        {
            value = Mathf.Clamp(value, axis[0], axis[axis.Length - 1]);
            float a = axis.Last(x => x <= value), b = axis.First(x => x >= value);
            return a == b ? read(a) : mix(read(a), read(b), (value - a) / (b - a));
        }
    }
}
