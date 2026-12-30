using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>Something to know about a measurement. If it stops, there is no number.</summary>
    [Serializable] public class MeasureProblem { public string code, message, fix; public bool stops; }

    /// <summary>The answer of Measure. Volumes are millilitres per side on a body scaled to 1.70 m, like the size setting.</summary>
    [Serializable]
    public class MeasureResult
    {
        public int schema = 1; public string command = "measure"; public bool ok;
        public float likely_ml, low_ml, high_ml; public double nearest_tested_ml;
        public float left_ml, right_ml; public double left_right_difference_percent; // above 0 = the avatar's left is bigger
        public string confidence;                                                    // "good" or "rough"
        public string method;
        public float own_chest_ml;                                                   // the same as likely_ml, kept for callers of the first version
        public float outside_of_clothes_ml;                                          // the same measured on top of the clothes, 0 = nothing lies over the skin
        public double body_height_m; public bool body_height_guessed;
        public string[] meshes;                                                      // where the skin was found
        public MeasureProblem[] problems;
        [NonSerialized] internal GhostPlace place;                                   // where the ghost belongs, also there when the measurement was refused, null if unknown
    }
    [Serializable] class MeasureRefusal { public int schema = 1; public string command = "measure"; public bool ok; public float outside_of_clothes_ml; public MeasureProblem[] problems; }

    /// <summary>The body's own directions, tied to the chest bone, so that the ghost follows the pose.</summary>
    internal class GhostPlace
    {
        public Transform bone; public Matrix4x4 toBone;                              // from body axes (x = left, y = up, z = forward, metres at 1.70 m) to the bone
        public float width = 0.72f, tipY, axisZ, tilt;                               // width of the trunk (1 = test torso), height of the tips, axis and lean of the chest wall
        public Matrix4x4 ToWorld { get { return bone.localToWorldMatrix * toBone; } }

        /// <summary>A first guess when the mesh says nothing: chest walls lie about 54 mm in front of the breast bones and tips 16 mm above them (middle of the common bodies we measured, at 1.70 m).</summary>
        public static GhostPlace FromBones(Skeleton k)
        {
            Vector3 l = k.main[0].position, r = k.main[1].position, up = k.root.up, right = Vector3.ProjectOnPlane(r - l, up).normalized, forward = Vector3.Cross(right, up); float s = k.Scale;
            var body = new Matrix4x4(-right * s, up * s, forward * s, new Vector4(0, 0, 0, 1)); body.SetColumn(3, (Vector4)((l + r) / 2) + new Vector4(0, 0, 0, 1)); return new GhostPlace { bone = k.chest, toBone = k.chest.worldToLocalMatrix * body, tipY = 0.016f, axisZ = 0.054f - 0.0946f };
        }
    }

    /// <summary>
    /// Works out the size of the breasts from the avatar's own mesh as it looks now: visible meshes, current blendshapes, current bone sizes, rest pose.
    /// Only reads. Creates no objects, changes no scene, no asset and no undo history.
    /// </summary>
    public static class Measure
    {
        /// <summary>For scripts and agents: the answer as JSON text.</summary>
        public static string RunJson(PlotPhysics settings) { return ToJson(Run(settings)); }

        public static string ToJson(MeasureResult r)
        {
            return JsonUtility.ToJson(r.ok ? (object)r : new MeasureRefusal { outside_of_clothes_ml = r.outside_of_clothes_ml, problems = r.problems }, true);
        }

        public static MeasureResult Run(PlotPhysics settings)
        {
            try { return Run(Skeleton.Read(settings)); }
            catch (BuildError e) { return Refuse(new MeasureResult(), "bones_not_found", e.Message, "Fix this first, then measure again."); }
        }

        internal static MeasureResult Run(Skeleton k)
        {
            var o = new MeasureResult { body_height_m = Math.Round(k.height, 3), body_height_guessed = k.heightGuessed }; var body = new BodyReader(k);
            if (!body.Read()) return Refuse(o, "no_mesh", "No visible mesh on this avatar is moved by its breast bones.", "Turn on the avatar's body in the scene, or pick other breast bones, then measure again.");
            o.place = body.place;
            var r = ChestVolume.Read(body.body); double tall = body.HeightByEyes(r.skin), off = tall > 0 ? tall / 1.70 : 1; string heightText = "The body height in use is " + k.height.ToString("0.00") + " m, but by the eyes of the model it is about " + (off * k.height).ToString("0.00") + " m. The size depends strongly on it.", heightFix = k.heightGuessed ? "Correct the view position in the VRC Avatar Descriptor, or type the body height under Fine tuning, then measure again." : "Correct the body height under Fine tuning, then measure again.";
            if (Math.Abs(off - 1) > 0.25) { o.place = null; return Refuse(o, "height_wrong", heightText, heightFix); }
            if (r.left == null) o.place = null;
            if (r.left != null)
            {
                o.place.width = (float)r.trunk; o.place.tipY = (float)r.tipY; o.place.axisZ = (float)(r.axis + r.shift); o.place.tilt = (float)r.tilt;
                double c = (r.left.clothedMl + r.right.clothedMl) / 2; if (Math.Max(r.left.hidden, r.right.hidden) > 0.02) o.outside_of_clothes_ml = Whole(c);
            }
            if (r.refused == "bones_move_nothing") return Refuse(o, r.refused, "The breast bones hardly move the visible mesh, so it is not clear where the breasts are.", "Check the left and right bone, or match the size by eye.");
            if (r.refused != null) return Refuse(o, r.refused, "Part of the chest is missing from the avatar's skin. It was probably cut away under the clothes, or an outfit was taken for the skin." + (o.outside_of_clothes_ml > 0 ? " The outside of the clothes would be about " + Ml(o.outside_of_clothes_ml) + "." : ""), "Hide the clothes, turn on the full body mesh and measure again, or match the size by eye.");

            double l = r.left.ml, q = r.right.ml, ml = (l + q) / 2, low = (r.left.low + r.right.low) / 2, high = (r.left.high + r.right.high) / 2;
            if (ml < 15) return Refuse(o, "nearly_flat", "There is hardly any breast volume in front of this chest.", "If that looks wrong, match the size by eye.");
            var p = new List<MeasureProblem>(); Action<string, string, string> say = (code, text, fix) => p.Add(new MeasureProblem { code = code, message = text, fix = fix });
            if (r.Unclear) say("chest_unlike_test_body", "The skin around the breasts does not show clearly where the chest is, so this number is rough.", "Compare by eye with the ghost shape.");
            if (r.unsureSkin) say("skin_unsure", "This body is made of separate parts, so clothing may have been taken for skin.", "Hide the clothes and measure again, or compare by eye.");
            if (Math.Abs(l - q) > 0.15 * ml) say("sides_differ", "Left and right differ by " + (100 * Math.Abs(l - q) / ml).ToString("0") + "%. The tool uses one size for both sides.", "Check that both breast bones are right and that no slider changes only one side.");
            if (Math.Max(r.left.hidden, r.right.hidden) > 0.3 && o.outside_of_clothes_ml > 1.6 * ml) say("clothes_much_bigger", "The skin was measured under the clothes. The outside of the clothes would be about " + Ml(o.outside_of_clothes_ml) + ".", "If the body was shrunk to fit under these clothes, reset that slider and measure again.");
            if (ml - r.sliders > 900) say("may_read_small", "Big chests can read too small.", "If the outline sits inside the skin, drag it out by hand.");   // big in the mesh itself; what sliders add is counted in full
            var sizes = Presets.Sizes(); string basis = Presets.Basis((float)ml); if (ml < sizes[0] * 0.9 || ml > sizes.Last() * 1.1) say("outside_tested_sizes", "The settings go from " + Ml(sizes[0]) + " to " + Ml(sizes.Last()) + ". Outside of that the nearest one is used.", "Nothing to do."); else if (basis != "") say("outside_tested_sizes", "Only sizes up to " + Ml(Presets.Fitted()) + " are fitted to the simulation. " + SetupText.Get("basis_" + basis, false), "Nothing to do.");
            if (Math.Abs(off - 1) > 0.08) say("height_doubtful", heightText, heightFix);

            o.ok = true; o.likely_ml = Whole(ml); o.low_ml = Whole(low); o.high_ml = Whole(high); o.left_ml = Whole(l); o.right_ml = Whole(q); o.own_chest_ml = o.likely_ml; o.left_right_difference_percent = Math.Round(100 * (l - q) / ml, 1);
            o.nearest_tested_ml = sizes.OrderBy(x => Math.Abs(Math.Log(ml / x))).First(); o.confidence = p.Count(x => x.code != "outside_tested_sizes") > 0 ? "rough" : "good";
            o.method = "Volume between the skin and a common chest wall fitted to this body, rest pose, current sliders, scaled to 1.70 m."; o.problems = p.ToArray();
            var used = new HashSet<int>(); for (int i = 0; i < r.skin.Length; i++) if (r.skin[i] && body.body.left[i] + body.body.right[i] > 0.3f) used.Add(body.part[i]); o.meshes = used.Select(i => body.names[i]).ToArray(); return o;
        }

        static float Whole(double v) { return (float)Math.Round(v); }
        static string Ml(double v) { return (Math.Round(v / 10) * 10).ToString("0") + " mL"; }
        static MeasureResult Refuse(MeasureResult o, string code, string message, string fix) { o.ok = false; o.problems = new[] { new MeasureProblem { code = code, message = message, fix = fix, stops = true } }; return o; }
    }
}
