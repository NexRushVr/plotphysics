using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Adds the hidden rig to an avatar copy. It never moves, renames, reparents or adds components to an existing bone:
    /// all parts sit under two hidden objects and only point at the breast bones.
    ///
    ///   Frame      body axes at the chest, 1 unit = 1 metre on a 1.70 m body
    ///   Bone       one PhysBone on the middle line whose end is a mass on a spring in three directions
    ///   Upright    a lever under the avatar root that always points up; seen from the chest it shows how far the body leans
    ///   Slow       a copy of the arm swing that lags behind. The arm readers sit in it, so they only see how the arms move, not where they are held
    ///   Reader     a constraint into a turned and scaled holder, which multiplies a movement by any 3x3 matrix
    ///   Sum        the average of the readers = the displacement of one breast. With a dial there are two per side, as set and softest. The softer one follows a little later: it smooths by up to 0.07 s
    ///   Drive      one constraint per side that blends rest / normal / soft and moves the breast bone
    /// </summary>
    internal partial class RigBuilder
    {
        public const string Hidden = ToolInfo.Id;
        /// <summary>A constraint whose source weights the animator sets, for a dial position (0 = still, 1 = as set or firmest, 2 = softest, 3 = halfway between firmest and softest) and a support.</summary>
        public class Drive { public VRCPositionConstraint constraint; public Func<int, Support, float[]> weights; }
        public readonly List<Drive> drives = new List<Drive>();
        public VRCPhysBone Spring { get; private set; }
        public VRCPhysBone ForeSpring { get; private set; }
        public VRCPhysBone DepthSpring { get; private set; }
        internal readonly List<VRCPositionConstraint> HipShapedSums = new List<VRCPositionConstraint>();
        public Transform frame, hidden; public int constraints; public readonly LiveChoice live;   // live = the support changes while the avatar is worn

        readonly string rigName;
        readonly Skeleton k; readonly PlotPhysics s; readonly PresetChoice c; readonly float scale, lever; readonly Quaternion body;
        readonly List<GameObject> asleep = new List<GameObject>(); readonly List<Transform> added = new List<Transform>();

        public RigBuilder(Skeleton skeleton, PlotPhysics settings, PresetChoice choice, string rigName = Hidden) { this.rigName = rigName; k = skeleton; s = settings; c = choice; scale = k.Scale; lever = c.file.lever_m; body = k.root.rotation; if (Clothes.Used(s).Count > 0) live = Presets.PickLive(s.sizeMl); }

        public void Build()
        {
            var tips = new[] { k.Tip(0), k.Tip(1) }; var touch = new[] { k.TouchBone(0), k.TouchBone(1) }; var onward = new[] { k.TouchChild(0), k.TouchChild(1) };
            Settle();
            // The two hidden objects stay switched off until everything is set: constraints and PhysBones read their targets when they wake up.
            hidden = Child(k.chest, rigName); var under = Child(k.root, rigName + "Root"); Sleep(hidden); Sleep(under); added.Add(hidden); added.Add(under);
            MakeFrame(under, tips);

            // Upright lever: turns with the avatar's root only, so it always points up
            var hold = Point(frame, "UprightPoint", new Vector3(0, 0.05f, 0)); var up = World(under, "Upright", hold.position, body, scale);
            Link(up.gameObject, up, hold); var upTip = Point(up, "UprightTip", new Vector3(0, lever, 0));

            var b = live != null ? live.bone : c.bone;
            var bone = Point(frame, "Bone", Flip(b.root));
            var ends = new Transform[2];
            bool level = c.independentButt && live == null && c.normal.fore_deg > 0;
            var bases = new Transform[2];
            Transform zrest = null, zend = null, projection = null;
            if (level)
            {
                // Project world up onto the pelvis forward axis. Its world height is lever * sin(pitch)^2.
                projection = Point(hold, "PitchProjection", Vector3.zero);
                var axis = Constrain(projection.gameObject, projection);
                axis.AffectsPositionY = false;
                Source(axis, upTip, 1);
                Vector3 link = Flip(b.direction) * b.length;
                var midRest = Point(bone, "CentreRest", link);
                var middle = World(under, "LevelRest", midRest.position, body, scale);
                Link(middle.gameObject, middle, midRest);
                var fork = World(middle, "LevelFork", bone.position, body, scale);
                for (int side = 0; side < 2; side++)
                {
                    float x = c.hipBranchOffset > 0 ? (side == 0 ? -1 : 1) * c.hipBranchOffset
                        : frame.InverseTransformPoint(k.main[side].position).x;
                    var offset = Vector3.right * (x - bone.localPosition.x);
                    string label = side == 0 ? "Left spring" : "Right spring";
                    var start = Point(fork, label, offset);
                    var restTip = Point(bone, label + "Rest", offset + link);
                    var follow = World(under, label + "Level", restTip.position, body, scale);
                    Link(follow.gameObject, follow, restTip);
                    var pivot = Point(follow, label + "Anchor", -link);
                    Link(start.gameObject, start, pivot);
                    bases[side] = follow;
                    ends[side] = Point(start, "BoneEnd", link);
                }
                Spring = PhysBone(fork, b);
                Spring.multiChildType = VRCPhysBoneBase.MultiChildType.Ignore;
                Spring.isAnimated = true;
                zrest = World(under, "ZReference", k.chest.position, body, scale);
                Link(zrest.gameObject, zrest, k.chest);
                var upRoot = Point(zrest, "ZSensor", Vector3.down * .1f);
                zend = Point(upRoot, "ZEnd", Vector3.up * .1f);
                ForeSpring = PhysBone(upRoot, b);
                ForeSpring.limitType = VRCPhysBoneBase.LimitType.Angle;
                ForeSpring.limitRotation = Vector3.zero;
                ForeSpring.maxAngleX = c.normal.fore_deg;
                ForeSpring.maxStretch = ForeSpring.maxSquish = 0;
                ForeSpring.immobileType = VRCPhysBoneBase.ImmobileType.World;
                ForeSpring.immobile = 1;
            }
            else
            {
                if (c.independentButt)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        float branchX = c.hipBranchOffset > 0
                            ? (side == 0 ? -c.hipBranchOffset : c.hipBranchOffset)
                            : frame.InverseTransformPoint(k.main[side].position).x;
                        float lateral = branchX - bone.localPosition.x;
                        var start = Point(bone, side == 0 ? "Left spring" : "Right spring", Vector3.right * lateral);
                        ends[side] = Point(start, "BoneEnd", Flip(b.direction) * b.length);
                    }
                }
                else ends[0] = ends[1] = Point(bone, "BoneEnd", Flip(b.direction) * b.length);
                Spring = PhysBone(bone, b);
                if (c.independentButt)
                    Spring.multiChildType = VRCPhysBoneBase.MultiChildType.Ignore;
            }

            // Arm swing: one point below the left shoulder and one above the right one. Their average moves forward when the left arm swings forward or the right arm back.
            bool arms = s.armSwing && k.Arms; Transform elbowL = null, elbowR = null, slow = null;
            if (arms)
            {
                Vector3 hangL, hangR; elbowL = Elbow(k.armL, k.elbowL, "Left", 1, out hangL); elbowR = Elbow(k.armR, k.elbowR, "Right", -1, out hangR);
                slow = Point(frame, "Slow", (hangL + hangR) / 2); Average(slow, c.file.arm_slow_s, elbowL, elbowR);
            }
            if (live != null && !s.light) Clothes.Wire(s, under, up);

            var depth = rigName == Hidden && !c.independentButt && s.chestDepth && CanSmooth ? Presets.Depth(s.sizeMl, live != null) : null;
            int slots = (live == null ? 2 : 4) + (arms ? 1 : 0);
            float maxDepth = 1;
            Transform normalDepth = null, softDepth = null;
            if (depth != null)
            {
                var signal = DepthSignal(depth, hold, up);
                Transform ReaderForDepth(string tag, float gain)
                {
                    var parent = Point(hold, "DepthScale" + tag, Vector3.zero);
                    parent.localScale = new Vector3(1, 1, .5f / (gain * (slots + 1)));
                    var t = Point(parent, "Depth" + tag, Vector3.zero);
                    var p = Constrain(t.gameObject, t);
                    p.AffectsPositionX = p.AffectsPositionY = false;
                    Source(p, signal, 1);
                    return t;
                }
                if (live != null)
                {
                    maxDepth = depth.gain.Max();
                    normalDepth = ReaderForDepth("", maxDepth);
                }
                else
                {
                    bool dial = Expressions.HasDial(s);
                    float gain = depth.At(s.support, dial && s.softnessDial ? c.firmest : c.softness);
                    normalDepth = ReaderForDepth("", gain);
                    if (dial)
                    {
                        float full = depth.At(s.support, c.softest);
                        softDepth = full == gain ? normalDepth : ReaderForDepth("Soft", full);
                    }
                }
            }

            for (int side = 0; side < 2; side++)
            {
                // Keep named indices for targets and weight correction. Route all
                // readers (including their LastLook labels) by anatomical side.
                int channel = level && k.hipSkin != null ? k.hipSkin.PhysicalSide(side) : side;
                var end = ends[channel];
                string n = channel == 0 ? "Left" : "Right"; var target = k.main[side]; var rest = DriveRest(target, "Rest" + n);
                Matrix3 G(float[] rows) { var m = Matrix3.FromRows(rows); return channel == 0 ? m.FlipX() : m; }         // preset = left side in x-left axes; the right side is its mirror image
                Transform Arm(float[] g, float times, string tag = "")                                               // both breasts go to the same side, so the mirror image also changes sign
                {
                    var m = Matrix3.Zero; for (int i = 0; i < 3; i++) m.m[i, 2] = (i == 0 && side == 0 ? -1 : 1) * (side == 0 ? 1 : -1) * g[i] * times;
                    var t = Holder(slow, n + tag + "Arm", m, Vector3.zero); Average(t, c.file.arm_smooth_s, elbowL, elbowR); return t;
                }
                // Every reader is built "count" times too strong and gets 1/count of the weight. The weights of a sum always add up to 1, or the bone would drift away.
                Transform AimTip(string label, Transform home, float reach)
                {
                    var pivot = Point(home, label + "Pivot", Vector3.back * reach);
                    var look = Child(hidden, label + "Look").gameObject.AddComponent<VRCLookAtConstraint>();
                    Ready(look, pivot);
                    look.UseUpTransform = true;
                    look.WorldUpTransform = Point(home, label + "Up", Vector3.up);
                    Source(look, end, 1);
                    constraints++;
                    return Point(pivot, label + "Tip", Vector3.forward * .1f);
                }
                // All dial sums on a side use the same two distances. Keep these
                // pivots outside the PhysBone tree and share them across the dial.
                bool shape = level && CanSmooth && !arms && c.normal.aim_m > c.normal.quiet_m && c.normal.quiet_m > 0;
                var mainTip = shape ? AimTip(n + "Main", bases[channel], c.normal.aim_m) : null;
                var trimTip = shape ? AimTip(n + "Quiet", bases[channel], c.normal.quiet_m) : null;
                float count = (shape ? 4 : 2 + (arms ? 1 : 0)) + (depth != null ? 1 : 0);
                Transform Sum(PresetReadout r, string tag)
                {
                    // The sum starts exactly on the breast bone. Its scale is the strength, per axis.
                    var at = SumFrame(target, rest, n + tag);
                    Transform bones, lean, main = null, trim = null;
                    if (level)
                    {
                        var gravity = Reader(n + tag + "RestVector", upTip, G(r.upright) * 2);
                        var coeff = new float[9];
                        coeff[4] = r.fold_y;
                        coeff[7] = r.fold_z;
                        var folded = Reader(n + tag + "RestPitch", projection, G(coeff) * 2, Vector3.zero, up);
                        var bias = Point(at, n + tag + "RestShift", Vector3.zero);
                        var shift = Constrain(bias.gameObject, bias);
                        shift.SolveInLocalSpace = true;
                        Source(shift, gravity, .5f);
                        Source(shift, folded, .5f);
                        at = Point(bias, n + tag + "LevelSum", Vector3.zero);
                        var turn = Child(hidden, n + tag + "LevelAxes").gameObject.AddComponent<VRCRotationConstraint>();
                        Ready(turn, at);
                        Source(turn, under, 1);
                        constraints++;
                        var home = bases[channel];
                        if (shape)
                        {
                            Transform Vertical(string label, Transform tip, float gain)
                            {
                                var rows = new float[9];
                                rows[4] = gain * (channel == 1 ? r.right_gain : 1);
                                return Reader(n + tag + label, tip, G(rows) * count, home.InverseTransformPoint(tip.position), home);
                            }
                            main = Vertical("MainY", mainTip, r.aim_gain);
                            trim = Vertical("QuietY", trimTip, -r.quiet_gain);
                        }
                        bones = Reader(n + tag + "Bone", end, G(r.bone) * count, home.InverseTransformPoint(end.position), home);
                        float[] matrix = new float[9];
                        matrix[8] = r.fore;
                        lean = Reader(n + tag + "Z", zend, G(matrix) * count, Vector3.zero, zrest);
                    }
                    else
                    {
                        bones = Reader(n + tag + "Bone", end, G(r.bone) * count);
                        lean = Reader(n + tag + "Upright", upTip, G(r.upright) * (count * (c.independentButt ? .2f : 1f)));
                    }
                    var sum = Point(at, n + tag, Vector3.zero); var p = Constrain(sum.gameObject, sum); p.SolveInLocalSpace = true; Source(p, bones, 1 / count); Source(p, lean, 1 / count);
                    if (shape) { Source(p, main, 1 / count); Source(p, trim, 1 / count); HipShapedSums.Add(p); }
                    if (arms) Source(p, Arm(r.arm, count, tag), 1 / count);
                    if (depth != null) Source(p, tag == "" ? normalDepth : softDepth, 1 / count);
                    Smooth(p, r.smoothing_s + (channel == 1 ? r.right_delay_s : 0));
                    if (b.side_smoothing_s > 0 && CanSmooth && c.independentButt)
                    {
                        p.AffectsPositionX = false;
                        var sideways = Constrain(Child(hidden, n + tag + "Sideways").gameObject, sum);
                        sideways.SolveInLocalSpace = true;
                        sideways.AffectsPositionY = sideways.AffectsPositionZ = false;
                        Source(sideways, bones, 1 / count);
                        Source(sideways, lean, 1 / count);
                        if (shape) { Source(sideways, main, 1 / count); Source(sideways, trim, 1 / count); HipShapedSums.Add(sideways); }
                        Smooth(sideways, b.side_smoothing_s);
                    }
                    return sum;
                }
                // The same with weights that the animator sets: a few fixed readers, and every support and softness is a set of weights. What is missing to 1 is rest.
                // Two sums share the readers. Without smoothing (an older SDK) one is enough, and its weights follow the dial as well.
                List<Transform> LiveSums()
                {
                    var at = SumFrame(target, rest, n); var read = new List<Transform> { Point(at, n + "Zero", Vector3.zero) }; int all = slots + (depth != null ? 1 : 0); var made = new List<Transform>(); float set = Expressions.HasDial(s) && s.softnessDial ? c.firmest : c.softness;
                    for (int i = 0; i < 2; i++) read.Add(Reader(n + "Bone" + i, end, G(live.boneShapes[i]) * all)); for (int i = 0; i < 2; i++) read.Add(Reader(n + "Upright" + i, upTip, G(live.uprightShapes[i]) * all));
                    if (arms) read.Add(Arm(live.armShape, all));
                    if (depth != null) read.Add(normalDepth);
                    void One(string tag, Func<int, float> soft, float seconds)
                    {
                        var sum = Point(at, n + tag, Vector3.zero); var p = Constrain(sum.gameObject, sum); p.SolveInLocalSpace = true;
                        float[] w(int dial, Support support)
                        {
                            bool still = dial == 0 && !TwoLive;
                            var x = live.Weights(support, soft(dial)).Take(slots).Select(v => still ? 0 : v / all).ToList();
                            if (depth != null) x.Add(still ? 0 : depth.At(support, soft(dial)) / maxDepth / all);
                            x.Insert(0, 1 - x.Sum());
                            return x.ToArray();
                        }
                        var now = Start(w); for (int i = 0; i < read.Count; i++) Source(p, read[i], now[i]); if (!s.light) drives.Add(new Drive { constraint = p, weights = w }); Smooth(p, seconds); made.Add(sum);
                    }
                    if (TwoLive) { One("", dial => set, live.Smoothing(set)); One("Soft", dial => c.softest, live.Smoothing(c.softest)); }
                    else One("", dial => dial == 2 ? c.softest : dial == 3 ? (c.firmest + c.softest) / 2 : set, live.Smoothing(set));
                    return made;
                }

                // What the bones are blended from: the resting place first, then the sums. mix = weights of the sums for a dial position.
                var parts = new List<Transform> { rest }; Func<int, float[]> mix = dial => new[] { 1f }; if (live != null) parts.AddRange(LiveSums()); else { parts.Add(Sum(Expressions.HasDial(s) && s.softnessDial ? c.firm : c.normal, "")); if (Expressions.HasDial(s)) parts.Add(Sum(c.soft, "Soft")); }
                if (parts.Count == 3) mix = dial => new[] { dial == 1 ? 1f : dial == 3 ? 0.5f : 0, dial == 2 ? 1f : dial == 3 ? 0.5f : 0 };
                bool animated = live != null && !s.light || Expressions.HasDial(s); var normal = parts[1];
                var list = k.outputs[side].Where(o => (o.gain - Above(o, k.outputs[side])).Size > 1e-4).ToList(); Transform blend = null, hipRest = null;
                VRCPositionConstraint Blend(GameObject holder, Transform goal, List<Transform> from, Func<int, Support, float[]> w)
                {
                    // A weight that never changes and is zero needs no source.
                    var now = Start(w); bool changes = animated && Enumerable.Range(0, 3).Any(dial => ((Support[])Enum.GetValues(typeof(Support))).Any(x => (live != null || x == s.support) && w(dial, x).Where((v, i) => Mathf.Abs(v - now[i]) > 1e-6f).Any()));
                    var d = Constrain(holder, goal, hidden); for (int i = 0; i < from.Count; i++) if (changes || now[i] > 1e-6f) Source(d, from[i], now[i]); if (changes) drives.Add(new Drive { constraint = d, weights = w }); return d;
                }
                foreach (var o in list)
                {
                    var above = Nearest(o, k.outputs[side]);
                    if (k.hipThigh.Contains(o) && o.Even && Even(o.bone.parent) && !k.hipStableParents.ContainsKey(o.bone))
                    {
                        if (!hipRest) hipRest = Nearest(k.outputs[side].First(x => x.bone == target), k.outputs[side]) == null
                            ? rest : Resting(target, k.outputs[side]);
                        FollowHip(o.bone, hipRest, target, o.Part(s.support) - (above == null ? 0 : above.Part(s.support)));
                    }
                    else if (o.Even && above != null && above.Even && !Even(target.parent))
                    {
                        // Something above is scaled unevenly, so the distance between the two bones is sheared when the body bends, and a copy at a fixed distance would be
                        // wrong by up to 5 mm. The bone gets only its own part instead, in the space of its parent.
                        var home = World(normal.parent.parent, n + "Home " + o.bone.name, normal.position, body, scale); var part = Holder(home, n + "Part " + o.bone.name, ToParent(o.bone), Vector3.zero);
                        var stay = new List<Transform>(parts); stay[0] = home;
                        Blend(new GameObject("Drive " + o.bone.name), part, stay, (dial, support) => { var x = mix(dial).Select(v => v * (o.Part(support) - above.Part(support))).ToList(); x.Insert(0, 1 - x.Sum()); return x.ToArray(); });
                        Move(o.bone, part);
                    }
                    else if (o.Even)
                    {
                        // The same part in all directions: one constraint between the bone's resting place and copies of the sums that sit at this bone.
                        var from = parts.Select(p => p == rest ? o.bone == target ? rest : k.hipStableParents.ContainsKey(o.bone)
                            ? DriveRest(o.bone, "Rest " + o.bone.name) : Resting(o.bone, k.outputs[side]) : o.bone == target ? p : World(p, p.name + " " + o.bone.name, o.bone.position, body, 0)).ToList();
                        Blend(new GameObject("Drive " + o.bone.name), o.bone, from, (dial, support) => { var x = mix(dial).Select(v => v * o.Part(support)).ToList(); x.Insert(0, 1 - x.Sum()); return x.ToArray(); });
                    }
                    else
                    {
                        // Any other matrix: blend into a hidden helper once, and read the helper through the matrix.
                        if (!blend) { blend = Point(normal.parent, n + "Blend", Vector3.zero); Blend(new GameObject("Drive" + n), blend, parts, (dial, support) => { var x = mix(dial).ToList(); x.Insert(0, 1 - x.Sum()); return x.ToArray(); }); }
                        Share(o, k.outputs[side], blend, side, n);
                    }
                }
                if (s.touch && !s.light) Touch(touch[side], onward[side], tips[side], n);
            }
            foreach (var centre in k.hipCentre)
            {
                // A central support follows a share of the mean rear movement.
                // Rest markers sit outside the driven branch to avoid feedback.
                if (k.main.Any(bone => bone.IsChildOf(centre))) continue;
                var rest = DriveRest(centre, "Rest " + centre.name);
                var share = k.hipDipShares[centre];
                var drive = Constrain(new GameObject("Drive " + centre.name), centre, hidden);
                Source(drive, rest, 1 - share.x - share.y);
                for (int side = 0; side < 2; side++)
                {
                    if (share[side] <= 0) continue;
                    var anchor = World(k.main[side], rigName + "Centre " + side, centre.position, centre.rotation, 0);
                    added.Add(anchor);
                    Source(drive, anchor, share[side]);
                }
            }
            // A PhysBone that the avatar keeps would also swing the parts we put below its root, so it is told to skip them.
            foreach (var p in k.root.GetComponentsInChildren<VRCPhysBone>(true)) { var r = Skeleton.RootOf(p); if (!r.IsChildOf(hidden) && !r.IsChildOf(under)) foreach (var t in added) if (t != r && t.IsChildOf(r) && !p.ignoreTransforms.Contains(t)) p.ignoreTransforms.Add(t); }
            foreach (var fit in touches) fit();      // last, when it is settled which bones belong to them
            foreach (var g in asleep) g.SetActive(true);
        }

        /// <summary>Clothes that switch the support, with a dial: two sums per side, because each softness has a smoothing of its own.</summary>
        bool TwoLive { get { return live != null && Expressions.HasDial(s) && CanSmooth; } }

        /// <summary>The weights before anyone touches a dial.</summary>
        float[] Start(Func<int, Support, float[]> w)
        {
            if (!Expressions.HasDial(s) || !s.softnessDial) return w(1, s.support); float q = 2 * c.SoftnessDial; var a = w(q < 1 ? 1 : 3, s.support); var b = w(q < 1 ? 3 : 2, s.support); return a.Select((v, i) => Mathf.Lerp(v, b[i], q < 1 ? q : q - 1)).ToArray();
        }

        /// <summary>The place a bone has when nothing moves: below the closest parent that the rig does not move.</summary>
        Transform Resting(Transform bone, List<Output> all)
        {
            var p = bone.parent; while (all.Any(o => p.IsChildOf(o.bone))) p = p.parent; if (p == bone.parent) return Copy(bone, "Rest " + bone.name);
            var t = World(p, rigName + "Rest " + bone.name, bone.position, bone.rotation, 0); added.Add(t); return t;
        }

        /// <summary>What a bone already gets from the closest driven bone above it.</summary>
        static Matrix3 Above(Output o, List<Output> all) { var a = Nearest(o, all); return a != null ? a.gain : Matrix3.Zero; }
        static Output Nearest(Output o, List<Output> all) { return all.Where(x => x != o && o.bone.IsChildOf(x.bone)).OrderBy(x => x.bone.GetComponentsInParent<Transform>(true).Length).LastOrDefault(); }

        /// <summary>
        /// Gives one bone its own part (gain) of the blended movement. A bone below another driven bone already moves along with it, so it only gets the difference.
        /// The matrix also contains the turn and scale of the bone's parent, so the result can be written straight into the bone's local position.
        /// </summary>
        void Share(Output o, List<Output> all, Transform blend, int side, string n)
        {
            var g = o.gain - Above(o, all);
            if (side == 0) g = g.FlipX();
            var m = ToParent(o.bone) * g;
            var home = World(blend.parent.parent, n + "Home " + o.bone.name, blend.position, body, scale); if (home.parent != frame) { Sleep(home); added.Add(home); }
            var read = Reader(n + "Part " + o.bone.name, blend, m, Vector3.zero, home);
            Move(o.bone, read);
        }
        void FollowHip(Transform bone, Transform rest, Transform motion, float share)
        {
            var parent = bone.parent;
            var home = World(rest, "Axes " + bone.name, rest.position, parent.rotation, Mathf.Abs(parent.lossyScale.x / share));
            if (share < 0) home.localScale = -home.localScale;
            var turn = Child(hidden, "Turn " + bone.name).gameObject.AddComponent<VRCRotationConstraint>();
            Ready(turn, home);
            Source(turn, parent, 1);
            constraints++;
            var offset = Point(home, "Offset", Vector3.zero);
            Link(offset.gameObject, offset, motion);
            Move(bone, offset);
        }

        /// <summary>From body axes into the space of the bone's parent, with its turn and scale.</summary>
        Matrix3 ToParent(Transform bone) { var up = bone.parent; Vector3 L(Vector3 axis) { return up.InverseTransformVector(body * axis * scale); } return Matrix3.FromColumns(L(Vector3.right), L(Vector3.up), L(Vector3.forward)); }
        void Move(Transform bone, Transform part) { var p = Constrain(new GameObject("Move " + bone.name), bone, hidden); p.SolveInLocalSpace = true; p.PositionOffset = bone.localPosition; Source(p, part, 1); }

        /// <summary>Removes PhysBones that would fight, on this copy only. Removing beats switching off: an animation could switch it on again.</summary>
        void Settle()
        {
            foreach (var p in k.exclude)
                foreach (var b in k.Driven())
                {
                    if (rigName == ButtRig.Hidden)
                    {
                        var start = Skeleton.RootOf(p);
                        if (b == start || !b.IsChildOf(start) || p.ignoreTransforms.Any(skip => skip && b.IsChildOf(skip))) continue;
                    }
                    p.ignoreTransforms.Add(b);
                }
            old = new[] { k.Leading(0), k.Leading(1) }.Select(b => k.remove.FirstOrDefault(p => { var r = Skeleton.RootOf(p); return r.IsChildOf(b) || b.IsChildOf(r); })).Select(p => p ? Settings(p) : null).ToArray();
            foreach (var p in k.remove) UnityEngine.Object.DestroyImmediate(p);
        }
        class TouchSettings { public List<Part> reach; public List<VRCPhysBoneColliderBase> colliders; public string parameter; public VRCPhysBoneBase.AdvancedBool collide, grab, pose; public VRCPhysBoneBase.PermissionFilter fCollide, fGrab, fPose; public VRCPhysBoneBase.MultiChildType children; public List<Transform> ignore; public Transform root; }
        TouchSettings[] old; readonly List<Action> touches = new List<Action>();
        static TouchSettings Settings(VRCPhysBone p)
        {
            var r = Skeleton.RootOf(p);
            return new TouchSettings { reach = Reach(p), colliders = p.colliders.ToList(), parameter = p.parameter, collide = p.allowCollision, grab = p.allowGrabbing, pose = p.allowPosing, fCollide = p.collisionFilter, fGrab = p.grabFilter, fPose = p.poseFilter, children = p.multiChildType, ignore = p.ignoreTransforms.ToList(), root = r };
        }

        // From one joint of a PhysBone to the next, in the world, with the radius at both ends. In between VRChat goes over in a straight line.
        struct Part { public Vector3 a, b; public float ra, rb; }
        /// <summary>
        /// How far a PhysBone really reaches. Most makers draw a curve over the radius, so the number alone says little: 25 cm can mean 5. VRChat reads the curve by the number
        /// of the bone, not by its distance, and takes the scale of the last bone of a branch for that whole branch (measured in Unity).
        /// </summary>
        static List<Part> Reach(VRCPhysBone p) { return Joints(p).Select(j => new Part { a = j.from, b = j.at, ra = j.fromRadius * j.size, rb = j.radius * j.size }).ToList(); }
        struct Joint { public Vector3 from, at; public float fromRadius, radius, ratio, size; }
        static List<Joint> Joints(VRCPhysBone p)
        {
            p.InitTransforms(true); var l = new List<Joint>(); Func<int, float> ratio = i => { float x = p.CalcTransformRatio(i); return x > 0 ? Mathf.Min(x, 1) : 0; }, radius = i => p.CalcRadius(ratio(i));      // a single bone without an end point has no ratio: 0 / 0
            var size = new float[p.bones.Count]; for (int n = size.Length - 1; n >= 0; n--) { var b = p.bones[n]; if (b.childCount == 0) size[n] = Size(b.transform); if (b.parentIndex >= 0) size[b.parentIndex] = Mathf.Max(size[b.parentIndex], size[n]); }      // parents come before their children
            for (int n = 0; n < size.Length; n++)
            {
                var b = p.bones[n]; int i = b.boneChainIndex; var at = b.transform.position; var from = b.parentIndex >= 0 && b.parentIndex < p.bones.Count ? p.bones[b.parentIndex] : b; l.Add(new Joint { from = from.transform.position, fromRadius = radius(from.boneChainIndex), at = at, radius = radius(i), ratio = ratio(i), size = size[n] });
                if (b.childCount == 0 && p.endpointPosition != Vector3.zero) l.Add(new Joint { from = at, fromRadius = radius(i), at = b.transform.TransformPoint(p.endpointPosition), radius = radius(i + 1), ratio = ratio(i + 1), size = size[n] });
            }
            return l;
        }
        static float Size(Transform t) { for (; t; t = t.parent) { var l = t.lossyScale; float x = Mathf.Max(Mathf.Abs(l.x), Mathf.Abs(l.y), Mathf.Abs(l.z)); if (x > 1e-4f) return x; } return 1; }      // a bone scaled to nothing: the next one above it counts
        static bool Usable(float x) { return x >= 0 && x < 1e6f; }      // false for "not a number" too
        /// <summary>The radius of the old PhysBone at the place of its chain that is closest to this one.</summary>
        static float At(List<Part> reach, Vector3 x)
        {
            float best = float.MaxValue, r = 0; foreach (var q in reach) { var d = q.b - q.a; float t = d.sqrMagnitude > 1e-10f ? Mathf.Clamp01(Vector3.Dot(x - q.a, d) / d.sqrMagnitude) : 1, far = (q.a + d * t - x).magnitude; if (far < best - 1e-5f) { best = far; r = Mathf.Lerp(q.ra, q.rb, t); } } return r;
        }
        /// <summary>Touch reaches as far as the PhysBone it replaces, at every joint of ours. Without one, or if its reach is nothing or not a number: 4 cm, and more on a wide breast.</summary>
        void Fit(VRCPhysBone p, TouchSettings o)
        {
            var look = UnityEngine.Object.Instantiate(p); var mine = Joints(look); UnityEngine.Object.DestroyImmediate(look.gameObject); p.radius = TouchRadius(s.sizeMl) * scale / mine.Max(j => j.size); if (o == null) return;
            var keys = mine.GroupBy(j => j.ratio).OrderBy(g => g.Key).Select(g => new Keyframe(g.Key, g.Max(j => At(o.reach, j.at) / j.size))).ToArray(); float most = keys.Select(q => q.value).DefaultIfEmpty(0).Max(); if (most <= 0 || !keys.All(q => Usable(q.value))) return;
            p.radius = most; if (keys.All(q => q.value > 0.99f * most)) return;
            for (int i = 0; i < keys.Length; i++) { keys[i].value /= most; if (i > 0) keys[i].inTangent = keys[i - 1].outTangent = (keys[i].value - keys[i - 1].value) / (keys[i].time - keys[i - 1].time); } p.radiusCurve = new AnimationCurve(keys);
        }

        /// <summary>
        /// Body axes, true to size, placed so that the preset's standing tip falls on this avatar's breast tips. The chest bone may be rolled any way.
        /// If something above the chest is scaled unevenly, a child of the chest would be skewed; then the frame follows the chest by constraint instead.
        /// </summary>
        void MakeFrame(Transform under, Vector3[] tips)
        {
            var n = c.tip; Vector3 at = (tips[0] + tips[1]) / 2 - body * new Vector3(0, n[1], n[2]) * scale;
            var anchor = World(hidden, "Frame", at, body, scale); frame = anchor; if (Even(k.chest)) return;
            frame = World(under, "FreeFrame", at, body, scale); var p = frame.gameObject.AddComponent<VRCParentConstraint>(); Ready(p, frame); p.PositionAtRest = frame.localPosition; p.RotationAtRest = frame.localEulerAngles; Source(p, anchor, 1); constraints++;
        }

        /// <summary>
        /// Where the readers of one breast are added up: at the resting place of the breast bone, in body axes. Below the bone's own parent it follows animations of
        /// that parent. An unevenly scaled parent would skew it, so then it stays in the frame and a constraint holds it at the resting place.
        /// </summary>
        Transform SumFrame(Transform target, Transform rest, string name)
        {
            var parent = k.hipStableParents.TryGetValue(target, out var stable) ? stable : target.parent;
            bool even = Even(parent); var t = World(even ? parent : frame, even ? rigName + name + "Base" : name + "Base", target.position, frame.rotation, scale);
            if (even) { Sleep(t); added.Add(t); } else { Link(new GameObject("Hold" + name), t, rest); t = Point(t, name + "Strength", Vector3.zero); }
            if (c.upperLegWeight > 0 && k.upperLegs != null)
            {
                var leg = k.upperLegs[Array.IndexOf(k.main, target)];
                if (leg)
                {
                    var follow = World(leg, rigName + name + "LegTurn", t.position, t.rotation, 0);
                    added.Add(follow);
                    var joint = Point(t, name + "LegBlend", Vector3.zero);
                    var rotation = Child(hidden, name + "LegRotation").gameObject.AddComponent<VRCRotationConstraint>();
                    Ready(rotation, joint);
                    Source(rotation, t, 1 - c.upperLegWeight);
                    Source(rotation, follow, c.upperLegWeight);
                    constraints++;
                    t = joint;
                }
            }
            float strength = s.strength;
            if (k.hipSkin != null) strength *= k.hipSkin.Factor(Array.IndexOf(k.main, target));
            t.localScale = Vector3.Scale(t.localScale, new Vector3(strength * s.sideScale, strength, strength * s.forwardScale)); return t;
        }

        Transform DepthSignal(ChestDepth d, Transform hold, Transform up)
        {
            // Two opposite branches cancel the arc's sideways component. Both rest at the centre.
            var fork = Point(up, "DepthSpring", Vector3.zero);
            var z = Point(hold, "DepthLocal", Vector3.zero);
            var p = Constrain(z.gameObject, z);
            p.AffectsPositionX = p.AffectsPositionY = false;
            foreach (int sign in new[] { -1, 1 })
            {
                var x = Vector3.right * (sign * d.length);
                var pivot = Point(fork, sign < 0 ? "DepthLeft" : "DepthRight", x);
                Source(p, Point(pivot, "DepthEnd", -x), .5f);
            }
            DepthSpring = PhysBone(fork, new PresetBone { pull = d.pull, spring = d.spring, angle = d.angle, limit_rotation = new float[3] });
            var pb = DepthSpring;
            pb.multiChildType = VRCPhysBoneBase.MultiChildType.Ignore;
            pb.immobileType = VRCPhysBoneBase.ImmobileType.World;
            pb.immobile = 1;

            // A second view of that same movement. Level Y projected onto chest Z has the sign of pitch.
            var vertical = Point(up, "DepthVertical", Vector3.zero);
            vertical.localRotation = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
            vertical.localScale = new Vector3(1, 1, 1 / d.tilt);
            var y = Point(vertical, "DepthPitch", Vector3.zero);
            var q = Constrain(y.gameObject, y);
            q.AffectsPositionX = q.AffectsPositionY = false;
            Source(q, z, 1);

            var sum = Point(hold, "DepthSignal", Vector3.zero);
            var mix = Constrain(sum.gameObject, sum);
            mix.SolveInLocalSpace = true;
            Source(mix, z, .5f);
            Source(mix, y, .5f);
            Smooth(mix, d.smoothing_s);
            return sum;
        }


        VRCPhysBone PhysBone(Transform root, PresetBone b)
        {
            var p = root.gameObject.AddComponent<VRCPhysBone>(); p.version = VRCPhysBoneBase.Version.Version_1_1; p.integrationType = VRCPhysBoneBase.IntegrationType.Advanced;
            p.pull = b.pull; p.spring = b.spring; p.stiffness = 0; p.gravity = 0; p.immobile = 0; p.stretchMotion = 1; p.maxStretch = b.stretch; p.maxSquish = b.squish;
            if (c.independentButt && b.yaw_deg > 0)
            {
                p.limitType = VRCPhysBoneBase.LimitType.Polar;
                p.limitRotation = new Vector3(0, 90, 0);
                p.maxAngleX = b.yaw_deg;
                p.maxAngleZ = b.angle;
            }
            else
            {
                p.limitType = VRCPhysBoneBase.LimitType.Angle;
                p.maxAngleX = b.angle;
                p.limitRotation = new Vector3(b.limit_rotation[0], b.limit_rotation[1], b.limit_rotation[2]);
            }
            p.allowCollision = p.allowGrabbing = p.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
            return p;
        }

        /// <summary>How close a hand has to come, metres on a body of 1.70 m: 4 cm up to the biggest measured size, then growing as the breast gets wider.</summary>
        internal static float TouchRadius(float sizeMl) { return 0.04f * Mathf.Pow(Mathf.Max(1, sizeMl / 984.55f), 1 / 3f); }

        /// <summary>A normal PhysBone for hands. Immobile 1 keeps body motion out of it, because the rig already does that part.</summary>
        void Touch(Transform target, Transform onward, Vector3 tip, string n)
        {
            var g = new GameObject("Touch" + n); g.transform.SetParent(hidden, false); var p = g.AddComponent<VRCPhysBone>(); p.rootTransform = target;
            p.version = VRCPhysBoneBase.Version.Version_1_1; p.integrationType = VRCPhysBoneBase.IntegrationType.Advanced; p.pull = 0.3f; p.spring = 0.3f; p.stiffness = 0; p.gravity = 0; p.immobile = 1;
            p.limitType = VRCPhysBoneBase.LimitType.Angle; p.maxAngleX = 40;
            p.multiChildType = VRCPhysBoneBase.MultiChildType.First;                                // turn the main bone itself, also when it carries several bones
            // Only the bone that leads to the tip gives the direction. Bones of clothes and jewellery ride along. Without such a bone, the tip itself is the end point.
            foreach (Transform t in target) if (t != onward && !added.Contains(t)) p.ignoreTransforms.Add(t);
            if (!onward) p.endpointPosition = target.InverseTransformPoint(tip);
            foreach (var other in k.keep) { var r = Skeleton.RootOf(other); if (r.IsChildOf(target) && !p.ignoreTransforms.Contains(r)) p.ignoreTransforms.Add(r); }
            var o = old[n == "Left" ? 0 : 1]; touches.Add(() => Fit(p, o)); if (o == null) return;   // keep how touching worked before: reach, colliders, permissions, parameter
            p.colliders = o.colliders; p.parameter = o.parameter; p.allowCollision = o.collide; p.allowGrabbing = o.grab; p.allowPosing = o.pose; p.collisionFilter = o.fCollide; p.grabFilter = o.fGrab; p.poseFilter = o.fPose; if (o.root == target) { p.multiChildType = o.children; p.ignoreTransforms = p.ignoreTransforms.Union(o.ignore).ToList(); }
        }

        /// <summary>A point that hangs straight below the shoulder when the arm hangs (way 1), or stands above it (way -1). Only its forward swing is read.</summary>
        Transform Elbow(Transform arm, Transform lower, string n, float way, out Vector3 hanging)
        {
            var next = lower ? lower.position - arm.position : body * Vector3.down;                 // not the first child: that can be a twist bone or a shoulder pad if (next.sqrMagnitude < 1e-8f) next = body * Vector3.down;
            var t = World(arm, rigName + "Arm" + n, arm.position + next.normalized * way * lever * scale, body, scale); added.Add(t); hanging = frame.InverseTransformPoint(arm.position) + Vector3.down * way * lever; return t;
        }

        Transform Reader(string name, Transform source, Matrix3 gain) { return Reader(name, source, gain, frame.InverseTransformPoint(source.position)); }
        Transform Reader(string name, Transform source, Matrix3 gain, Vector3 rest, Transform home = null)
        {
            var t = Holder(home ? home : frame, name, gain, rest); Link(t.gameObject, t, source); return t;
        }
        /// <summary>A point whose local position is its movement, multiplied by the matrix.</summary>
        static Transform Holder(Transform home, string name, Matrix3 gain, Vector3 rest)
        {
            Quaternion q1, q2; Vector3 z; gain.ToHolder(out q1, out z, out q2);
            var a = Point(home, name + "Turn", rest); a.localRotation = q1; a.localScale = z; var b = Point(a, name + "Hold", Vector3.zero); b.localRotation = q2; return Point(b, name, Vector3.zero);
        }

        // ---- small helpers ----
        static Vector3 Flip(float[] v) { return new Vector3(-v[0], v[1], v[2]); }
        static bool Even(Transform t) { for (; t; t = t.parent) { var q = t.localScale; float a = Mathf.Min(Mathf.Abs(q.x), Mathf.Abs(q.y), Mathf.Abs(q.z)); if (Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y), Mathf.Abs(q.z)) > 1.005f * a || q.x * q.y * q.z <= 0) return false; } return true; }
        static Transform Child(Transform parent, string name) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }
        void Sleep(Transform t) { t.gameObject.SetActive(false); asleep.Add(t.gameObject); }
        static Transform Point(Transform parent, string name, Vector3 local) { var t = Child(parent, name); t.localPosition = local; return t; }
        Transform DriveRest(Transform bone, string name)
        {
            if (!k.hipStableParents.TryGetValue(bone, out var parent)) return Copy(bone, name);
            var rest = World(parent, rigName + name, bone.position, bone.rotation, 0);
            added.Add(rest);
            var turn = Child(hidden, "Keep rotation " + bone.name).gameObject.AddComponent<VRCRotationConstraint>();
            Ready(turn, bone);
            Source(turn, rest, 1);
            constraints++;
            return rest;
        }

        Transform Copy(Transform bone, string name) { var t = Child(bone.parent, rigName + name); t.localPosition = bone.localPosition; added.Add(t); return t; }
        /// <summary>size = wanted world scale; 0 keeps the parent's</summary>
        static Transform World(Transform parent, string name, Vector3 position, Quaternion rotation, float size)
        {
            var t = Child(parent, name); t.rotation = rotation; t.position = position; if (size > 0) { var l = parent.lossyScale; t.localScale = Vector3.one * (size / Mathf.Abs(l.x)); }
            return t;
        }
        VRCPositionConstraint Constrain(GameObject holder, Transform target, Transform parent = null)
        {
            if (parent) holder.transform.SetParent(parent, false);
            var p = holder.AddComponent<VRCPositionConstraint>(); Ready(p, target); p.PositionAtRest = target.localPosition; constraints++; return p;
        }
        static void Ready(VRCConstraintBase p, Transform target) { p.TargetTransform = target; p.Locked = true; p.IsActive = true; p.GlobalWeight = 1; }
        static void Source(VRCConstraintBase p, Transform t, float weight) { p.Sources.Add(new VRCConstraintSource { SourceTransform = t, Weight = weight }); }   // the shorter helpers came after SDK 3.7
        // Smoothing came with VRChat SDK 3.10.6. Looked up by name, so that the tool still compiles with older ones and then leaves the arm swing out and uses other settings (see Presets).
        static readonly System.Reflection.FieldInfo Smoothing = typeof(VRCPositionConstraint).GetField("SmoothingFactor"); public static bool CanSmooth { get { return Smoothing != null; } }
        static void Smooth(VRCPositionConstraint p, float seconds) { if (seconds > 0 && Smoothing != null) Smoothing.SetValue(p, seconds); }
        /// <summary>Follows the middle of two points, with a time constant in seconds. It smooths in play mode only.</summary>
        void Average(Transform target, float seconds, Transform a, Transform b) { var p = Constrain(target.gameObject, target); Smooth(p, seconds); Source(p, a, 0.5f); Source(p, b, 0.5f); }
        void Link(GameObject holder, Transform target, Transform source) { Source(Constrain(holder, target, holder.transform.parent ? null : hidden), source, 1); }
    }
}
