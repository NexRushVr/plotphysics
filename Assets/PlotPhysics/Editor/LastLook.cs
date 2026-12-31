using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase.Editor.BuildPipeline;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// The last step of an upload. Other tools rebuild the avatar after us, and one of them may bring breast physics of its own. Nothing of that can be seen before, so it is checked on the finished
    /// copy: the skin must still follow our bones, and nothing new may move the same skin. No tool is known by name here, only by what it did. Play mode has no such last step.
    /// </summary>
    internal class LastLook : IVRCSDKPreprocessAvatarCallback
    {
        public int callbackOrder { get { return int.MaxValue - 100; } }
        public bool OnPreprocessAvatar(GameObject avatar) { return Builder.TryLook(avatar); }

        static GameObject hipAvatar;
        static Transform hipSpring, hipForeSpring;
        static float expectedForeAngle;
        static VRCLookAtConstraint[] hipAims;
        static VRCPositionConstraint[] hipSums;
        static PresetBone expectedHipSpring;
        static bool pairedButt;

        public static void RememberButt(GameObject avatar, RigBuilder rig, PresetChoice choice)
        {
            hipAvatar = avatar;
            hipSpring = rig.Spring.transform;
            expectedHipSpring = choice.bone;
            hipForeSpring = rig.ForeSpring ? rig.ForeSpring.transform : null;
            expectedForeAngle = rig.ForeSpring ? choice.normal.fore_deg : 0;
            hipAims = rig.hidden.GetComponentsInChildren<VRCLookAtConstraint>(true);
            hipSums = rig.HipShapedSums.ToArray();
            pairedButt = choice.independentButt;
        }

        public static string ButtTrouble(GameObject avatar)
        {
            if (!avatar || hipAvatar != avatar) return null;
            var spring = hipSpring && hipSpring.IsChildOf(avatar.transform) ? hipSpring.GetComponent<VRCPhysBone>() : null;
            if (!spring || !spring.enabled) return "the " + SetupText.ButtEnglish + " spring component is missing or disabled";
            if (hipSpring.childCount != (pairedButt ? 2 : 1) ||
                pairedButt && (spring.multiChildType != VRCPhysBoneBase.MultiChildType.Ignore ||
                    !hipSpring.Find("Left spring/BoneEnd") || !hipSpring.Find("Right spring/BoneEnd")))
                return "the " + SetupText.ButtEnglish + " spring branches changed";
            var expected = expectedHipSpring;
            bool polar = pairedButt && expected.yaw_deg > 0;
            var limit = polar ? VRCPhysBoneBase.LimitType.Polar : VRCPhysBoneBase.LimitType.Angle;
            if (!SpringIsNative(spring) || spring.immobile != 0 || expectedForeAngle > 0 && !spring.isAnimated ||
                spring.limitType != limit ||
                polar && (!Mathf.Approximately(spring.maxAngleZ, expected.angle) || (spring.limitRotation - new Vector3(0, 90, 0)).sqrMagnitude > 1e-6f) ||
                !Mathf.Approximately(spring.pull, expected.pull) || !Mathf.Approximately(spring.spring, expected.spring) ||
                !Mathf.Approximately(spring.maxAngleX, polar ? expected.yaw_deg : expected.angle) || !Mathf.Approximately(spring.maxStretch, expected.stretch) ||
                !Mathf.Approximately(spring.maxSquish, expected.squish))
                return "the " + SetupText.ButtEnglish + " spring settings changed";
            if (expectedForeAngle > 0)
            {
                var fore = hipForeSpring && hipForeSpring.IsChildOf(avatar.transform) ? hipForeSpring.GetComponent<VRCPhysBone>() : null;
                if (!fore || !fore.enabled || !hipForeSpring.Find("ZEnd"))
                    return "the front-back " + SetupText.ButtEnglish + " spring is missing or disabled";
                if (!SpringIsNative(fore) || fore.limitType != VRCPhysBoneBase.LimitType.Angle ||
                    !Mathf.Approximately(fore.maxAngleX, expectedForeAngle) || fore.limitRotation.sqrMagnitude > 1e-6f ||
                    fore.maxStretch != 0 || fore.maxSquish != 0 ||
                    !Mathf.Approximately(fore.pull, expected.pull) || !Mathf.Approximately(fore.spring, expected.spring) ||
                    fore.immobileType != VRCPhysBoneBase.ImmobileType.World || !Mathf.Approximately(fore.immobile, 1))
                    return "the front-back " + SetupText.ButtEnglish + " spring settings changed";
            }
            if (hipSums.Length > 0)
            {
                if (hipAims.Length != 4 || hipAims.Any(aim => !ValidHipAim(aim)))
                    return "the " + SetupText.ButtEnglish + " vertical readers lost a look-at or its spring source";
                if (hipSums.Any(sum => !sum || !sum.enabled || !sum.IsActive || !sum.gameObject.activeInHierarchy ||
                    sum.Sources.Count != 4 || !ValidVerticalSource(sum.Sources[2].SourceTransform, "MainY") ||
                    !ValidVerticalSource(sum.Sources[3].SourceTransform, "QuietY")))
                    return "a " + SetupText.ButtEnglish + " sum lost a vertical reader";
            }
            return null;
        }

        static bool ValidHipAim(VRCLookAtConstraint aim)
        {
            if (!aim || !aim.enabled || !aim.IsActive || !aim.gameObject.activeInHierarchy || !aim.TargetTransform || !aim.WorldUpTransform ||
                !aim.UseUpTransform || aim.TargetTransform.IsChildOf(hipSpring) ||
                hipForeSpring && aim.TargetTransform.IsChildOf(hipForeSpring) || aim.Sources.Count != 1)
                return false;
            string side = aim.name.StartsWith("Left") ? "Left" : "Right";
            return aim.Sources[0].SourceTransform == hipSpring.Find(side + " spring/BoneEnd") &&
                aim.WorldUpTransform.parent == aim.TargetTransform.parent;
        }

        static bool ValidVerticalSource(Transform reader, string suffix)
        {
            if (!reader || !reader.name.EndsWith(suffix)) return false;
            var source = reader.GetComponent<VRCPositionConstraint>();
            return source && source.enabled && source.IsActive && source.Sources.Count == 1 &&
                hipAims.Any(aim => aim && aim.TargetTransform && source.Sources[0].SourceTransform &&
                    source.Sources[0].SourceTransform.parent == aim.TargetTransform);
        }

        static bool SpringIsNative(VRCPhysBone spring) =>
            spring.version == VRCPhysBoneBase.Version.Version_1_1 &&
            spring.integrationType == VRCPhysBoneBase.IntegrationType.Advanced &&
            spring.gravity == 0 && spring.stiffness == 0 &&
            spring.allowCollision == VRCPhysBoneBase.AdvancedBool.False &&
            spring.allowGrabbing == VRCPhysBoneBase.AdvancedBool.False &&
            spring.allowPosing == VRCPhysBoneBase.AdvancedBool.False;

        static Transform chestDepthSpring;
        static bool expectChestDepth;

        public static string ChestDepthTrouble(GameObject avatar)
        {
            if (seen != avatar || !expectChestDepth) return null;
            var spring = chestDepthSpring && chestDepthSpring.IsChildOf(avatar.transform) ? chestDepthSpring.GetComponent<VRCPhysBone>() : null;
            if (!spring || !spring.enabled || !spring.gameObject.activeInHierarchy)
                return "the chest front-back spring is missing or disabled";
            if (spring.multiChildType != VRCPhysBoneBase.MultiChildType.Ignore || chestDepthSpring.childCount != 2 ||
                !chestDepthSpring.Find("DepthLeft/DepthEnd") || !chestDepthSpring.Find("DepthRight/DepthEnd"))
                return "the chest front-back spring branches changed";
            return null;
        }

        static GameObject seen; static Transform[] bones; static Transform chest; static SkinnedMeshRenderer body; static float carried; static HashSet<Component> known; static HashSet<Transform> held;      // held: bones that had a constraint already

        /// <summary>Notes which bones have constraints before our own step adds some.</summary>
        public static void Before(GameObject avatar) { held = new HashSet<Transform>(Movers(avatar).Select(Target).Where(t => t)); }
        /// <summary>Notes how our own step left the avatar.</summary>
        public static void Remember(GameObject avatar, Skeleton k, RigBuilder rig)
        {
            chestDepthSpring = rig.DepthSpring ? rig.DepthSpring.transform : null;
            expectChestDepth = chestDepthSpring != null;
            seen = avatar; bones = k.Driven().ToArray(); chest = k.chest; body = k.Skin; carried = Weight(Meshes(avatar), Below).Sum(); known = new HashSet<Component>(Movers(avatar));
        }
        /// <summary>Another tool may send a second copy through all steps in the middle of a build. That one must not end the watch over the first.</summary>
        public static void Forget(GameObject avatar)
        {
            if (hipAvatar == avatar) { hipAvatar = null; hipSpring = hipForeSpring = null; expectedHipSpring = null; expectedForeAngle = 0; hipAims = null; hipSums = null; }
            if (seen && seen != avatar) return;
            chestDepthSpring = null; expectChestDepth = false;
            seen = null; bones = null; chest = null; body = null; known = null; held = null;
        }

        /// <summary>What another tool did to the breast after us, in words for the build log. Null when all is well.</summary>
        public static string Trouble(GameObject avatar)
        {
            if (!avatar || seen != avatar || carried < 5) return null; if (bones.Any(b => !b)) return "a bone that is moved is gone";
            var all = Meshes(avatar); float left = Weight(all, Below).Sum(); if (left < 0.1f * carried) return "the skin no longer follows the bones that are moved (" + (100 * left / carried).ToString("0") + "% of it is left)";
            // The body's own skin, because a new outfit may well bring PhysBones for its ribbons. Only when the body was merged with other meshes, all of them count.
            var fresh = Movers(avatar).Where(c => !known.Contains(c)).ToArray(); var skin = body && body.sharedMesh && body.transform.IsChildOf(avatar.transform) ? new[] { body } : all; var moved = new HashSet<Transform>();
            foreach (var p in fresh.OfType<VRCPhysBone>()) { var root = Skeleton.RootOf(p); foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (!p.ignoreTransforms.Any(i => i && t.IsChildOf(i))) moved.Add(t); }
            float ours = 0, both = 0; foreach (var r in skin) foreach (var w in OnBreast(r)) { ours += w.Value; if (moved.Contains(w.Key)) both += w.Value; } if (ours > 0 && both > 0.3f * ours) return "other PhysBones that were added later move " + (100 * both / ours).ToString("0") + "% of the same skin";
            // A constraint that was there before and only got another form, for example Unity's turned into VRChat's, is not new
            foreach (var c in fresh) { var t = Target(c); if (t && !held.Contains(t) && t != chest && t.IsChildOf(chest) && bones.Any(b => b.IsChildOf(t))) return "a constraint that was added later moves the same bones"; } return null;
        }

        static bool Below(Transform t) { return t && bones.Any(b => b && t.IsChildOf(b)); }
        static SkinnedMeshRenderer[] Meshes(GameObject g) { return g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh && r.sharedMesh.isReadable).ToArray(); }
        static IEnumerable<Component> Movers(GameObject g) { return g.GetComponentsInChildren<Component>(true).Where(c => c is VRCPhysBone || c is VRCConstraintBase || c is UnityEngine.Animations.IConstraint); }
        static Transform Target(Component c) { var v = c as VRCConstraintBase; return v ? v.TargetTransform ? v.TargetTransform : v.transform : c is UnityEngine.Animations.IConstraint ? c.transform : null; }
        static IEnumerable<float> Weight(SkinnedMeshRenderer[] all, System.Func<Transform, bool> on) { return all.Select(r => { var b = r.bones.Select(on).ToArray(); return r.sharedMesh.boneWeights.Sum(w => Skeleton.Of(w, b)); }); }
        /// <summary>For the skin that follows our bones by more than 30%: which bone carries how much of it, those of other tools included.</summary>
        static Dictionary<Transform, float> OnBreast(SkinnedMeshRenderer r)
        {
            var b = r.bones; var on = b.Select(Below).ToArray(); var o = new Dictionary<Transform, float>(); System.Action<int, float> add = (i, w) => { if (w <= 0 || i >= b.Length || !b[i]) return; float x; o.TryGetValue(b[i], out x); o[b[i]] = x + w; };
            foreach (var w in r.sharedMesh.boneWeights) if (Skeleton.Of(w, on) > 0.3f) { add(w.boneIndex0, w.weight0); add(w.boneIndex1, w.weight1); add(w.boneIndex2, w.weight2); add(w.boneIndex3, w.weight3); } return o;
        }
    }
}
