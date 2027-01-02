using System;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEditor.Animations;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace NexRush.PlotPhysics
{
    internal static class ButtRig
    {
        public const string Hidden = "PlotPhysicsButt", Dial = ToolInfo.Id + "/Butt/Dial";
        public const string Label = ToolInfo.Name + " " + SetupText.ButtEnglish;
        const float BorderShare = .15f;
        const string Table = "13a4edc38bb54a2586fb775572f9a629";
        const string LevelTable = "176fb21a3bd945f987106d31bbe84c40";
        const string ShapedLevelTable = "270d93cdfa2c4da59420657d9965a6be";
        internal const int ShapedRevision = 2, CurrentRevision = 3;
        static readonly Regex Left = NamesForSide("l|left"), Right = NamesForSide("r|right");
        static readonly Regex DipSide = new Regex(@"^butt?[._ -]dips?[._ -]?(l|left|r|right)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex ThighLeft = ThighForSide("l|left"), ThighRight = ThighForSide("r|right");
        internal static readonly Regex Centre = new Regex(@"^(?:butt?[._ -]dips?|butt(?:ock)?(?:[._ -]wiggle)?[._ -]root)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static Regex ThighForSide(string side) => new Regex(@"^thigh[._ -]?(?:jiggle|wiggle)[0-9]?[._ -]?(?:" + side + @")(?:[.]00[1-3])?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static Regex NamesForSide(string side)
        {
            const string name = @"(?:butt(?:ock)?|glute)";
            const string extra = @"(?:[._ -](?:wiggle[0-9]*|add|helper|root|main|[0-9]+))*";
            string marker = "(?:" + side + ")";
            return new Regex(@"^(?:(?:root[._ -])?" + name + extra + "[._ -]?" + marker +
                @"(?:[._ -](?:helper|root|main|[0-9]+))*|" + marker + "[._ -]?" + name + extra + ")$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        internal static bool HasDial(PlotPhysicsButt butt) => butt && butt.dial && !(butt.GetComponent<PlotPhysics>()?.light ?? false);

        public static int Bits(PlotPhysicsButt butt) => HasDial(butt)
            ? VRCExpressionParameters.TypeCost(VRCExpressionParameters.ValueType.Float) : 0;

        public static void CheckDial(PlotPhysicsButt butt, VRCAvatarDescriptor avatar)
        {
            if (!HasDial(butt)) return;
            if (avatar.customExpressions && avatar.expressionParameters && avatar.expressionParameters.parameters?.Any(p => p != null && p.name == Dial) == true)
                throw new Problem("butt_dial_exists", Dial);
            if (avatar.customizeAnimationLayers && avatar.baseAnimationLayers != null)
            {
                var fx = avatar.baseAnimationLayers.FirstOrDefault(layer => !layer.isDefault && layer.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController;
                if (fx is AnimatorOverrideController over) fx = over.runtimeAnimatorController;
                if (fx is AnimatorController controller && controller.parameters.Any(parameter => parameter.name == Dial))
                    throw new Problem("butt_dial_exists", Dial);
            }
        }

        public static Skeleton Read(PlotPhysics main, VRCAvatarDescriptor avatar, PlotPhysicsButt butt = null)
        {
            var root = avatar.transform;
            var animator = root.GetComponent<Animator>();
            var all = root.GetComponentsInChildren<Transform>(true);
            var pelvis = animator && animator.avatar && animator.avatar.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (!pelvis) pelvis = all.FirstOrDefault(t => t != root && (t.name.Equals("Hips", StringComparison.OrdinalIgnoreCase) || t.name.Equals("Pelvis", StringComparison.OrdinalIgnoreCase)));
            if (!pelvis) throw new Problem("butt_bones_missing");
            var inside = pelvis.GetComponentsInChildren<Transform>(true).Where(t => !Skeleton.InClone(t, root)).ToArray();
            var named = new[] { Left, Right }.Select(pattern => inside.Where(t => pattern.IsMatch(t.name)).ToArray()).ToArray();
            // Only use the alternate pair on its own. Never add outputs to a recognized rig.
            if (named.All(side => side.Length == 0))
            {
                named = new[] { "l", "r" }.Select(side => inside.Where(t =>
                    Regex.IsMatch(t.name, @"\Aass[._ -]" + side + @"\z",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).ToArray()).ToArray();
                if (named.Any(side => side.Length > 1)) throw new Problem("butt_bones_ambiguous");
            }
            if (named.Any(side => side.Length == 0)) throw new Problem("butt_bones_missing");
            var meshes = root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled && r.sharedMesh && r.sharedMesh.isReadable).ToArray();
            var weights = SkinTotals(meshes);
            if (!butt) butt = root.GetComponent<PlotPhysicsButt>();
            bool thighs = butt && butt.thighs;
            var physBones = root.GetComponentsInChildren<VRCPhysBone>(true);
            bool Adjacent(Transform t) => Weight(t) > .01f && (thighs || !physBones.Any(p =>
            {
                var start = Skeleton.RootOf(p);
                return t.IsChildOf(start) && !p.ignoreTransforms.Any(skip => skip && t.IsChildOf(skip));
            }));
            float Weight(Transform t) => weights.TryGetValue(t, out float value) ? value : 0;
            var pair = named.Select(side => side.Where(t => Weight(t) > .01f).OrderByDescending(Weight).ToArray()).ToArray();
            for (int i = 0; i < 2; i++)
            {
                // An unweighted named root can still carry a weighted unnamed tip.
                if (pair[i].Length == 0 && named[i].Length == 1 && meshes.Any(mesh => Weighted(mesh, named[i][0])))
                    pair[i] = named[i];
                if (pair[i].Length == 0) throw new Problem("butt_bones_no_skin", named[i][0].name);
            }
            float height = main.bodyHeight > 0 ? main.bodyHeight : avatar.ViewPosition.y / .93f;
            if (!(height >= .05f)) throw new Problem("height_unknown");
            var scale = root.lossyScale;
            if (Mathf.Min(scale.x, scale.y, scale.z) <= 0 || Mathf.Max(scale.x, scale.y, scale.z) > 1.01f * Mathf.Min(scale.x, scale.y, scale.z))
                throw new Problem("root_scale_uneven");
            var k = new Skeleton { root = root, chest = pelvis, main = pair.Select(side => side[0]).ToArray(), height = height };
            if (pair[0].Any(left => pair[1].Any(right => left.IsChildOf(right) || right.IsChildOf(left))))
                throw new Problem("butt_bones_ambiguous");
            for (int side = 0; side < 2; side++)
            {
                // Each weighted setup bone gets the same world displacement.
                // RigBuilder subtracts the inherited share along a chain.
                foreach (var bone in pair[side]) k.outputs[side].Add(new Output { bone = bone });
                var thighName = side == 0 ? ThighLeft : ThighRight;
                foreach (var bone in inside.Where(t => thighName.IsMatch(t.name) && Adjacent(t) && !pair.SelectMany(bones => bones).Any(bone => bone.IsChildOf(t))))
                {
                    var output = new Output { bone = bone, gain = Matrix3.One * BorderShare };
                    k.outputs[side].Add(output);
                    k.hipThigh.Add(output);
                }
            }
            k.hipCentre.AddRange(inside.Where(t => (Centre.IsMatch(t.name) || thighs && DipSide.IsMatch(t.name)) && Adjacent(t) && !pair.SelectMany(bones => bones).Any(bone => bone.IsChildOf(t))));
            if (animator && animator.avatar && animator.avatar.isHuman)
                k.upperLegs = new[] { animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), animator.GetBoneTransform(HumanBodyBones.RightUpperLeg) };
            k.tipOverride = side => k.main[side].position;
            var driven = k.Driven().ToArray();
            foreach (var p in physBones)
            {
                var start = Skeleton.RootOf(p);
                bool Included(Transform t) => t.IsChildOf(start) && !p.ignoreTransforms.Any(i => i && t.IsChildOf(i));
                var affected = driven.Where(Included).ToArray();
                if (affected.Length == 0) continue;
                // Dedicated chains are replaced. Shared chains keep their other
                // branches while the drive compensates for inherited hip motion.
                bool shared = start != pelvis && !start.IsChildOf(pelvis) ||
                    start.GetComponentsInChildren<Transform>(true).Any(t => Included(t) &&
                        !affected.Any(b => b.IsChildOf(t) || t.IsChildOf(b)));
                if (!shared) { k.remove.Add(p); continue; }
                k.exclude.Add(p);
                if (!start.IsChildOf(pelvis) || start == pelvis) continue;
                foreach (var bone in affected)
                {
                    var stable = start.parent;
                    if (!k.hipStableParents.TryGetValue(bone, out var other) || other.IsChildOf(stable))
                        k.hipStableParents[bone] = stable;
                }
            }
            return k;
        }

        internal static Transform FindUpperLeg(Transform[] bones, string side) => bones.FirstOrDefault(t =>
            Regex.IsMatch(t.name, @"^(?:upper[._ -]?leg|thigh)[._ -]?(?:" + side + ")$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));

        static System.Collections.Generic.Dictionary<Transform, float> SkinTotals(SkinnedMeshRenderer[] meshes)
        {
            var totals = new System.Collections.Generic.Dictionary<Transform, float>();
            foreach (var mesh in meshes)
            {
                var bones = mesh.bones;
                var sums = new float[bones.Length];
                foreach (var w in mesh.sharedMesh.boneWeights)
                {
                    if (w.boneIndex0 < sums.Length) sums[w.boneIndex0] += w.weight0;
                    if (w.boneIndex1 < sums.Length) sums[w.boneIndex1] += w.weight1;
                    if (w.boneIndex2 < sums.Length) sums[w.boneIndex2] += w.weight2;
                    if (w.boneIndex3 < sums.Length) sums[w.boneIndex3] += w.weight3;
                }
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i]) { totals.TryGetValue(bones[i], out float prior); totals[bones[i]] = prior + sums[i]; }
            }
            return totals;
        }

        static bool Weighted(SkinnedMeshRenderer renderer, Transform target)
        {
            var on = renderer.bones.Select(b => b && b.IsChildOf(target)).ToArray();
            return on.Contains(true) && renderer.sharedMesh.boneWeights.Any(weight => Skeleton.Of(weight, on) > .01f);
        }

        internal static TextAsset TableAsset(bool level = false) => AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(level ? LevelTable : Table));

        internal static TextAsset FeelAsset() => AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(ShapedLevelTable));

        public static PresetChoice Choice(PlotPhysicsButt butt)
        {
            var feel = ButtSettings.Effective(butt);
            bool shaped = butt.levelRig && butt.buttRigRevision >= ShapedRevision &&
                (RigBuilder.CanSmooth || feel.softness < 3 || feel.softness > 4);
            var asset = shaped ? FeelAsset()
                : TableAsset(butt.levelRig);
            if (!asset) throw new Problem("install_broken");
            return ButtGrid.Read(asset.text, feel);
        }

        internal sealed class SkinTransfer
        {
            internal readonly float? left, right;
            readonly bool swapped;
            public SkinTransfer(float? left, float? right, bool swapped = false) { this.left = left; this.right = right; this.swapped = swapped; }
            public static SkinTransfer Measure(Skeleton bones)
            {
                var reading = ButtMeasure.TryRun(bones);
                return new SkinTransfer(reading?.left?.skinShare, reading?.right?.skinShare, reading?.sidesSwapped == true);
            }
            float? Share(int side) => side == 0 ? left : right;
            internal int PhysicalSide(int side) => swapped ? 1 - side : side;
            public float Factor(int side) => Correction(Share(PhysicalSide(side)) ?? .60f);
            public static float Correction(float share) => 1f / Mathf.Clamp(share, 1f / 2.2f, 1f);
            public JsonObject Json()
            {
                JsonObject Side(int i) => new JsonObject { { "share", Math.Round(Share(i) ?? .60f, 3) },
                    { "assumed", !Share(i).HasValue }, { "very_loose", Share(i) < .35f }, { "factor", Math.Round(Correction(Share(i) ?? .60f), 3) } };
                return new JsonObject { { "left", Side(0) }, { "right", Side(1) } };
            }
        }

        // Natural hop targets on the three E bodies. Values are fractions of the
        // cheek drive at the nominal skin shares, before per-avatar correction.
        static Vector4 AdjacentRow(float depth)
        {
            var slim = new Vector4(.403f, 1.04f, .87f, .64f);
            var middle = new Vector4(.260f, .567f, .482f, .362f);
            var soft = new Vector4(.238f, .453f, .390f, .300f);
            return depth <= 74 ? Vector4.Lerp(slim, middle, Mathf.InverseLerp(44, 74, depth))
                : Vector4.Lerp(middle, soft, Mathf.InverseLerp(74, 104, depth));
        }

        static void SetAdjacentShares(Skeleton bones, float depth, bool enabled)
        {
            var row = AdjacentRow(depth);
            var regional = enabled ? AdjacentSkin(bones) : null;
            float Scale(Transform helper, int side, float nominal)
            {
                float share = regional.TryGetValue(helper, out float found) ? found : nominal;
                // Preserve the calibrated skin travel when different weights can deliver it.
                // Replace the source cheek correction with the regional correction.
                float nominalFactor = SkinTransfer.Correction(nominal);
                float wanted = nominal * nominalFactor / Mathf.Max(share, .001f);
                bones.hipAdjacentTransferCapped |= wanted >= 2.2f;
                return Mathf.Min(wanted, 2.2f) / nominalFactor / (.57f * bones.hipSkin.Factor(side));
            }
            foreach (var thigh in bones.hipThigh)
            {
                int side = bones.outputs[0].Contains(thigh) ? 0 : 1;
                var upperLeg = bones.upperLegs?[side];
                if (enabled && !upperLeg)
                    upperLeg = FindUpperLeg(bones.chest.GetComponentsInChildren<Transform>(true), side == 0 ? "l|left" : "r|right");
                var from = enabled && upperLeg ? upperLeg : bones.main[side];
                float below = Vector3.Dot(from.position - thigh.bone.position, bones.root.up) / bones.Scale;
                float gain = BorderShare * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.10f, .30f, below)));
                if (enabled)
                {
                    float fitted = below < .15f ? Mathf.Lerp(row.y, row.z, Mathf.InverseLerp(.06f, .15f, below)) :
                        below < .25f ? Mathf.Lerp(row.z, row.w, Mathf.InverseLerp(.15f, .25f, below)) :
                        Mathf.SmoothStep(row.w, 0, Mathf.InverseLerp(.25f, .40f, below));
                    gain = fitted * Scale(thigh.bone, side, .21f);
                }
                thigh.gain = Matrix3.One * gain;
            }
            foreach (var dip in bones.hipCentre)
            {
                var match = DipSide.Match(dip.name);
                int side = match.Success ? char.ToLowerInvariant(match.Groups[1].Value[0]) == 'l' ? 0 : 1 : -1;
                float left = side == 1 ? 0 : side == -1 ? .5f : 1;
                float right = 1 - left;
                bones.hipDipShares[dip] = new Vector2(
                    left * (enabled ? row.x * Scale(dip, 0, .48f) : BorderShare),
                    right * (enabled ? row.x * Scale(dip, 1, .48f) : BorderShare));
            }
        }

        static System.Collections.Generic.Dictionary<Transform, float> AdjacentSkin(Skeleton bones)
        {
            var helpers = bones.hipThigh.Select(o => o.bone).Concat(bones.hipCentre).ToArray();
            var result = new System.Collections.Generic.Dictionary<Transform, float>();
            var sampled = new System.Collections.Generic.Dictionary<Transform, int>();
            if (helpers.Length == 0) return result;
            var baked = new Mesh();
            try
            {
                float radius = .03f * bones.Scale;
                foreach (var mesh in bones.root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r =>
                    r.enabled && r.sharedMesh && r.sharedMesh.isReadable))
                {
                    var slots = mesh.bones;
                    if (!slots.Any(b => b && helpers.Any(h => b.IsChildOf(h)))) continue;
                    mesh.BakeMesh(baked);
                    var vertices = baked.vertices;
                    var weights = mesh.sharedMesh.boneWeights;
                    if (weights.Length != vertices.Length) continue;
                    var points = Array.ConvertAll(vertices, mesh.transform.TransformPoint);
                    foreach (var helper in helpers)
                    {
                        var mask = slots.Select(b => b && b.IsChildOf(helper)).ToArray();
                        if (!mask.Contains(true)) continue;
                        int closest = -1;
                        float nearest = float.PositiveInfinity;
                        for (int i = 0; i < points.Length; i++)
                        {
                            float distance = (points[i] - helper.position).sqrMagnitude;
                            if (distance < nearest && Skeleton.Of(weights[i], mask) > .01f)
                            { closest = i; nearest = distance; }
                        }
                        if (closest < 0) continue;
                        float sum = 0;
                        int count = 0;
                        for (int i = 0; i < points.Length; i++)
                        {
                            if ((points[i] - points[closest]).sqrMagnitude > radius * radius) continue;
                            sum += Skeleton.Of(weights[i], mask);
                            count++;
                        }
                        if (count < 3 || sampled.TryGetValue(helper, out int prior) && count <= prior) continue;
                        result[helper] = sum / count;
                        sampled[helper] = count;
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
            return result;
        }

        public static RigBuilder Build(PlotPhysicsButt butt, Skeleton hipsBones, PresetChoice choice)
        {
            hipsBones.hipSkin = SkinTransfer.Measure(hipsBones);
            // RigBuilder reads the existing motion settings type. This adapter is never part of the avatar.
            var adapter = new GameObject(Hidden + " settings") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var settings = adapter.AddComponent<PlotPhysics>();
                settings.support = Support.None;
                var feel = ButtSettings.Effective(butt);
                settings.strength = feel.strength;
                settings.softness = feel.softness;
                settings.touch = false;
                settings.armSwing = false;
                settings.slider = HasDial(butt);
                SetAdjacentShares(hipsBones, choice.usedHipDepth, butt.thighs);
                var rig = new RigBuilder(hipsBones, settings, choice, Hidden);
                rig.Build();
                if (butt.belly) rig.bellyResult = rig.BuildBelly(butt);
                return rig;
            }
            finally { UnityEngine.Object.DestroyImmediate(adapter); }
        }
    }
}
