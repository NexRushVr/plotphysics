using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase.Editor.BuildPipeline;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Runs on the copy of the avatar that VRChat packs. -12000 is before the tools that rebuild an avatar (Modular Avatar and other NDMF tools at -11000,
    /// VRCFury at -10000, NDMF optimisers at about -1025), so they see the finished rig as if it had always been there.
    /// </summary>
    internal class BuildHook : IVRCSDKPreprocessAvatarCallback, IVRCSDKPostprocessAvatarCallback
    {
        public int callbackOrder { get { return -12000; } }
        public bool OnPreprocessAvatar(GameObject avatar)
        {
            // Files of an interrupted build go first. Only when there is something to build: other tools may send a finished copy through here again.
            if (avatar.GetComponentInChildren<PlotPhysics>(true)) { if (Application.isPlaying) BuildLog.StartPlay(); else { TempFolder.DeleteAll(); BuildLog.Start("upload or test build"); } }
            return Builder.TryBuild(avatar);
        }
        public void OnPostprocessAvatar() { if (!Application.isPlaying) TempFolder.DeleteAll(); }
    }

    /// <summary>
    /// Play mode. Unity hands over a throwaway copy of the scene. This runs before the play mode steps of VRCFury and Modular Avatar, and also without them.
    /// </summary>
    internal class PlayHook : IProcessSceneWithReport
    {
        public int callbackOrder { get { return int.MinValue + 50; } }
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!Application.isPlaying) return;
            var avatars = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<VRCAvatarDescriptor>()).Where(d => d.GetComponentInChildren<PlotPhysics>(true)).ToArray(); if (avatars.Length > 0) BuildLog.StartPlay();
            foreach (var d in avatars) Builder.TryBuild(d.gameObject);
        }
    }

    [InitializeOnLoad]
    internal static class Cleanup
    {
        static Cleanup()
        {
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) { TempFolder.DeleteAll(); WeightBuilder.DeleteAll(); BuildLog.PlayEnded(); } };
            EditorApplication.delayCall += () => { if (EditorApplication.isPlayingOrWillChangePlaymode) return; TempFolder.DeleteAll(); WeightBuilder.DeleteAll(); };
        }
    }

    internal static class Builder
    {
        /// <summary>Told when a build was stopped, with the copy and the reason. Whoever listens must return at once.</summary>
        internal static Action<GameObject, Problem> Stopped = (avatar, problem) => { };

        /// <summary>False stops the upload. The reason is in the console and, before that, in the inspector.</summary>
        public static bool TryBuild(GameObject avatar, string destination = null)
        {
            var all = avatar.GetComponentsInChildren<PlotPhysics>(true); if (all.Length == 0) return true; BuildLog.Avatar(); var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (all.Length > 1) throw new BuildError("There are " + all.Length + " " + ToolInfo.Name + " components on this avatar. Keep one, on the root object.", "several_components");
                Build(avatar, all[0], destination); BuildLog.Line("Result", "done in " + clock.ElapsedMilliseconds + " ms. Other build tools work on this copy after this step."); return true;
            }
            catch (BuildError e) { BuildLog.Error(e.code, e.Message); Debug.LogError("[" + ToolInfo.Name + "] " + avatar.name + ": " + e.Message + " " + BuildLog.Hint, avatar); Tell(avatar, Problems.From(e)); }
            catch (Problem p) { Failed(avatar, p); }
            catch (Exception e) { BuildLog.Error("internal_error", e.ToString()); Debug.LogException(e, avatar); Debug.LogError("[" + ToolInfo.Name + "] " + avatar.name + ": something went wrong while building (" + e.GetType().Name + "). " + BuildLog.Hint, avatar); Tell(avatar, Problem.With("internal_error", e.GetType().Name + ": " + e.Message)); }
            return false;
        }
        internal static void Failed(GameObject avatar, Problem p) { BuildLog.Say(p); Debug.LogError("[" + ToolInfo.Name + "] " + avatar.name + ": " + p.Message + " " + p.Fix(false) + " " + BuildLog.Hint, avatar); Tell(avatar, p); }
        /// <summary>At the very end of an upload: false when another tool moves the same skin.</summary>
        public static bool TryLook(GameObject avatar)
        {
            string why; try { why = LastLook.Trouble(avatar); } catch (Exception e) { BuildLog.Line("Last look", "failed, " + e.GetType().Name + ": " + e.Message); return true; } finally { LastLook.Forget(avatar); }   // a check that fails is no reason to stop somebody's upload
            if (why == null) return true; var p = new Problem("other_breast_physics"); BuildLog.Line("Last look", why); BuildLog.Say(p); Debug.LogError("[" + ToolInfo.Name + "] " + avatar.name + ": " + p.Message + " " + p.Fix(false) + " (" + why + ") " + BuildLog.Hint, avatar); Tell(avatar, p); if (!Application.isPlaying) { TempFolder.DeleteAll(); WeightBuilder.DeleteAll(); } return false;
        }
        static void Tell(GameObject avatar, Problem why) { try { Stopped(avatar, why); } catch (Exception e) { Debug.LogException(e); } }

        /// <summary>All reasons not to build, in the order a user should fix them. Reads only. Null if chest bones, or skin on them, are only made during the upload.</summary>
        public static Skeleton Check(PlotPhysics s)
        {
            if (FinishedCopy.IsMarked(s.gameObject)) throw new Problem("finished_copy");
            if (!s.adultConfirmed) throw new BuildError(Adult, "adult_not_confirmed");
            if (!(s.sizeMl > 0) || !(s.strength >= 0) || !(s.sideScale >= 0) || !(s.forwardScale >= 0) || !(s.softness > 0) || !(s.damping > 0)) throw new BuildError("Size, softness and damping must be above zero, and the strengths cannot be negative.", "value_out_of_range");
            CheckSdk(); Skeleton k = null; try { k = Skeleton.Read(s); k.NeedSkin(); } catch (BuildError e) { if (!WeightBuilder.Makes(s, e)) throw; k = null; } Clothes.Check(s); return k;
        }
        /// <summary>With SDKs before 3.9.0 everything builds, but the chest does not move. The .unitypackage and the plain folder can end up in such a project.</summary>
        public static void CheckSdk() { if (sdk == null) { var p = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().FirstOrDefault(x => x.name == "com.vrchat.avatars"); sdk = p != null ? p.version : ""; } if (TooOld(sdk)) throw new BuildError("The VRChat SDK in this project (" + sdk + ") is too old: the chest would not move. Update it in VCC or ALCOM to 3.9.0 or newer. If you use VRCFury, update that too.", "sdk_too_old", sdk); }
        static string sdk; internal static bool TooOld(string version) { Version v; return Version.TryParse(version.Split('-')[0], out v) && v < new Version(3, 9, 0); }
        /// <summary>The platform that Unity builds for. A test can set another one.</summary>
        internal static Func<BuildTarget> Target = () => EditorUserBuildSettings.activeBuildTarget;
        public const string Adult = "Tick the box that confirms this character is an adult. The motion data describes adult bodies and may only be used on adult characters.";

        static void Build(GameObject avatar, PlotPhysics s, string destination)
        {
            var d = avatar.GetComponent<VRCAvatarDescriptor>(); BuildLog.Settings(s); BuildLog.Line("Better weights", WeightBuilder.Said(avatar)); var k = BuildLog.Step("find the bones", () => Check(s) ?? Skeleton.Read(s)); BuildLog.Found(s, k);
            var choice = BuildLog.Step("pick the motion", () => Presets.Pick(s.sizeMl, s.support, s.softness, s.damping)); BuildLog.Line("Motion", choice.text);
            foreach (var p in Api.SizeNotes(s, choice).Concat(Api.AvatarNotes(s, k, d, t => Names.Path(t, avatar.transform)))) BuildLog.Say(p);
            string full = s.slider ? Expressions.Full(s, d) : null; if (full != null && !Expressions.CanCompress) throw new BuildError(full, "parameters_full");
            if (k.Rivals != null) Debug.LogWarning("[" + ToolInfo.Name + "] " + avatar.name + ": " + k.Rivals, avatar);
            int bits = Expressions.Used(d), dials = Expressions.Bits(s); var before = BuildLog.Step("count and rank before", () => new Cost(avatar, bits));
            LastLook.Before(avatar); var rig = new RigBuilder(k, s, choice); BuildLog.Step("build the rig", rig.Build);
            if (rig.drives.Count > 0) { BuildLog.Step("dial and clothes", () => Expressions.Add(s, choice.SoftnessDial, d, rig.drives, new TempFolder(destination))); BuildLog.Line("Write Defaults", Expressions.Counted); }
            string line = "[" + ToolInfo.Name + "] " + avatar.name + ": " + (rig.live == null ? choice.text : choice.text.Replace(", " + Presets.Label(s.support), ", " + Presets.Label(s.support) + " when nothing linked is worn")) + " Moves " + k.main[0].name + " and " + k.main[1].name + ". Body height " + k.height.ToString("0.00") + " m. " + rig.constraints + " constraints.";
            if (rig.live != null) line += " Support changes with " + Clothes.Used(s).Count + " garment(s).";
            if (s.touch && k.ShortTouch != null) line += " " + k.ShortTouch;
            if (s.armSwing && !k.Arms) line += " " + k.NoArms;
            if (k.remove.Count > 0) line += " Took over from " + k.remove.Count + " PhysBone(s) on this copy.";
            bool touch = s.touch, accepted = s.mobileLossAccepted; UnityEngine.Object.DestroyImmediate(s); var after = BuildLog.Step("count and rank after", () => new Cost(avatar, bits + dials));
            BuildLog.Line("Added", rig.constraints + " constraints, " + (after.physbones - before.physbones + k.remove.Count) + " PhysBones, " + (after.contacts - before.contacts) + " contacts, " + dials + " synced bits"); BuildLog.Line("Before > after", Cost.Text(before, after));
            var limits = Cost.MobileLimits(before, after, touch, accepted, true); if (limits != null && limits.code == "mobile_limits_build") throw limits;
            if (limits != null) BuildLog.Line("Note", "[" + limits.code + "] " + limits.Message);   // for PC nothing is lost, so this upload goes on
            LastLook.Remember(avatar, k); if (choice.clamped) Debug.LogWarning(line, avatar); else Debug.Log(line, avatar);
        }
    }
}
