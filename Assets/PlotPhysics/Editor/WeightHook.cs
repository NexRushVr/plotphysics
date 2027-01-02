using System;
using System.Collections.Generic;
using System.IO;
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
    /// <summary>Runs on the copy of the avatar that VRChat packs, one step before the main tool (-12000), which then reads the new weights like any others.</summary>
    internal class WeightHook : IVRCSDKPreprocessAvatarCallback, IVRCSDKPostprocessAvatarCallback
    {
        public int callbackOrder { get { return -12001; } }
        public bool OnPreprocessAvatar(GameObject avatar) { if (!Application.isPlaying && (avatar.GetComponentInChildren<BetterWeights>(true) || avatar.GetComponentInChildren<ClothesWeights>(true))) { WeightBuilder.DeleteAll(); BuildLog.Start("upload or test build"); } return WeightBuilder.TryBuild(avatar); }
        public void OnPostprocessAvatar() { if (!Application.isPlaying) WeightBuilder.DeleteAll(); }
    }

    internal class WeightPlayHook : IProcessSceneWithReport
    {
        public int callbackOrder { get { return int.MinValue + 49; } }
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!Application.isPlaying) return; foreach (var d in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<VRCAvatarDescriptor>())) WeightBuilder.TryBuild(d.gameObject);
        }
    }

    internal static class WeightBuilder
    {
        public const string Temp = "Assets/_" + ToolInfo.Id + "TempWeights";
        public static void DeleteAll() { TempClean.Delete(Temp); }

        /// <summary>What this step did on a copy, for the build log. The main step starts a new log after this one.</summary>
        public static string Said(GameObject avatar) { string t; return said.TryGetValue(avatar.GetInstanceID(), out t) ? t : "off"; }
        static readonly Dictionary<int, string> said = new Dictionary<int, string>();
        /// <summary>Whether this step makes what the main tool misses on this avatar: chest bones, or skin that follows them.</summary>
        internal static bool Makes(PlotPhysics s, BuildError e) { var b = s.GetComponent<BetterWeights>(); return b && (e.code == "bones_not_found" && b.addBones || e.code == "bones_without_skin" && (b.amount > 0 || b.paint && b.paint.Any)); }

        public static bool TryBuild(GameObject avatar, string destination = null) { return BuildWeights(avatar, destination) && ClothesBuilder.TryBuild(avatar, destination); }
        static bool BuildWeights(GameObject avatar, string destination)
        {
            var b = avatar.GetComponentInChildren<BetterWeights>(true); if (!b) return true; var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var s = avatar.GetComponent<PlotPhysics>(); if (s && FinishedCopy.IsMarked(avatar)) throw new BuildError(new Problem("finished_copy").Message, "finished_copy");
                if (b.Active && s) { var m = Read(s, b); Change(s, m, mesh => Keep(mesh, destination)); string text = said[avatar.GetInstanceID()] = "new weights on " + string.Join(", ", m.parts.Where(p => p.changed > 0).Select(p => p.Name)) + ", amount " + Mathf.RoundToInt(100 * b.amount) + "%" + (m.bones == null ? ", chest bones added" : "") + (b.paint && b.paint.Any ? ", with brush strokes" : "") + ", " + clock.ElapsedMilliseconds + " ms"; Debug.Log("[" + ToolInfo.Name + "] " + avatar.name + ": " + text + ".", avatar); foreach (var x in m.paintLost) Debug.LogWarning("[" + ToolInfo.Name + "] " + Lost(x), avatar); }
                UnityEngine.Object.DestroyImmediate(b); return true;
            }
            catch (BuildError e)
            {
                if (e.code != WeightMaker.CutAway) Builder.Failed(avatar, Problems.From(e)); else { said[avatar.GetInstanceID()] = "nothing changed, the body is cut away under the clothes"; Debug.LogWarning("[" + ToolInfo.Name + "] " + avatar.name + ": " + e.Message, avatar); UnityEngine.Object.DestroyImmediate(b); return true; }
            }
            catch (Exception e) { Debug.LogException(e, avatar); Builder.Failed(avatar, Problem.With("weights_failed", e.GetType().Name + ": " + e.Message)); }
            if (!Application.isPlaying && destination == null) DeleteAll(); return false;
        }
        public static string Lost(string mesh) { return WeightText.In(false, "lost", mesh); }

        /// <summary>Works everything out for an avatar and changes nothing.</summary>
        public static WeightMaker Read(PlotPhysics s, BetterWeights b) { return Read(s, b, ClothesBuilder.Leave(s, b.leave)); }
        public static WeightMaker Read(PlotPhysics s, BetterWeights b, ICollection<SkinnedMeshRenderer> leave)
        {
            if (!s.adultConfirmed) throw new BuildError(Builder.Adult, "adult_not_confirmed"); Skeleton k = null;
            try { k = Skeleton.Read(s); } catch (BuildError e) { if (e.code != "bones_not_found" || !b.addBones) throw; }
            return k != null ? new WeightMaker(WeightRig.From(k, s), b.amount, b.clothes, b.paint, leave) { bones = k } : new WeightMaker(WeightRig.Bare(s), 1, b.clothes, b.paint, leave);
        }
        /// <summary>
        /// Puts the new meshes on this avatar, which must be the uploaded copy. The main tool shares the movement between bones by looking at the skin weights,
        /// so the sharing it found before the change is written down for it: the new weights are made for exactly that.
        /// </summary>
        public static void Change(PlotPhysics s, WeightMaker m, Action<Mesh> keep)
        {
            if (!m.rig.target[0]) m.AddBones(); m.Apply(keep); if (m.bones == null) return; Skeleton.Remember(m.bones); if (s.extraBones.Count > 0) return;
            s.leftBone = m.bones.main[0]; s.rightBone = m.bones.main[1]; foreach (var side in m.bones.outputs) foreach (var o in side) s.extraBones.Add(new OutputBone { bone = o.bone, follow = o.Part(s.support) });
        }
        internal static void Keep(Mesh m, string destination)
        {
            if (Application.isPlaying) return;
            if (destination != null) { AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath(destination + "/Mesh.asset")); return; }
            if (!AssetDatabase.IsValidFolder(Temp)) AssetDatabase.CreateFolder("Assets", Path.GetFileName(Temp)); AssetDatabase.CreateAsset(m, Temp + "/" + Guid.NewGuid().ToString("N") + ".asset");
        }
    }

    /// <summary>The answer to a dry run, for windows, scripts and the command line.</summary>
    [Serializable]
    public class WeightReport
    {
        [Serializable] public class MeshLine { public string mesh, note; public bool body; public int vertices, changed; public float hardEdgeBefore, hardEdgeAfter, slideBeforeMm, slideAfterMm; }
        public bool ok; public string code = "", message = "", advice = "", adviceCode = ""; public bool recommended; public float amount, gainNoSupportMm, gainBraMm; public bool addsBones; public float[] tipBefore = new float[2], tipAfter = new float[2]; public MeshLine[] meshes = new MeshLine[0]; public string[] notReadable = new string[0], paintLost = new string[0];
    }

    /// <summary>For the window and for scripts. Never throws, opens no dialogs.</summary>
    public static class Weights
    {
        [Serializable] class Input { public string avatar = ""; public float amount = 1; public bool clothes = true, addBones; }

        /// <summary>What new weights would do on this avatar. Changes nothing.</summary>
        public static WeightReport Plan(GameObject avatar, float amount, bool clothes, bool addBones, WeightPaint paint = null, IEnumerable<SkinnedMeshRenderer> leave = null)
        {
            var o = new WeightReport { amount = amount }; GameObject tmp = null;
            try
            {
                var s = avatar ? avatar.GetComponent<PlotPhysics>() : null; if (!s) throw new BuildError("Put the " + ToolInfo.Name + " component on the avatar first.", "component_missing"); if (!(amount >= 0 && amount <= 1)) throw new BuildError("The amount goes from 0 to 1.", "value_out_of_range");
                tmp = EditorUtility.CreateGameObjectWithHideFlags("weights", HideFlags.HideAndDontSave, typeof(BetterWeights)); var b = tmp.GetComponent<BetterWeights>(); b.amount = amount; b.clothes = clothes; b.addBones = addBones; b.paint = paint; if (leave != null) b.leave.AddRange(leave);
                var m = WeightBuilder.Read(s, b); o.addsBones = !m.rig.target[0]; o.amount = o.addsBones ? 1 : amount; o.tipBefore = m.tipBefore; o.tipAfter = m.tipAfter; o.notReadable = m.skipped.ToArray(); o.paintLost = m.paintLost.Select(WeightBuilder.Lost).ToArray();
                o.meshes = m.parts.Select(p => new WeightReport.MeshLine { mesh = p.Name, note = p.note == "" ? "" : WeightText.In(false, p.note, p.Name), body = p.body, vertices = p.at.Length, changed = p.changed, hardEdgeBefore = p.hardBefore, hardEdgeAfter = p.hardAfter, slideBeforeMm = p.gapBefore, slideAfterMm = p.gapAfter }).ToArray();
                if (m.bare) { o.recommended = true; o.adviceCode = o.addsBones ? "adds_bones" : "makes_weights"; o.advice = WeightText.In(false, o.addsBones ? "adds" : "makes"); }
                else
                {
                    var look = WeightCheck.Run(m.bones, s.sizeMl); o.gainNoSupportMm = (float)look.gainNoSupportMm; o.gainBraMm = (float)look.gainBraMm; bool sports = m.rig.support == "sports";          // in a sports bra no body gained much
                    o.recommended = look.verdict == WeightCheck.Better && !sports; o.adviceCode = look.verdict != WeightCheck.Better ? "leave_them" : sports ? "small_gain" : "worth_it"; o.advice = look.Why(false) + " " + WeightText.In(false, look.verdict != WeightCheck.Better ? "leave" : sports ? "sports" : "help");
                }
                o.ok = true;
            }
            catch (BuildError e) { if (e.code == WeightMaker.CutAway) { o.ok = true; o.adviceCode = "cut_away"; o.advice = e.Message; } else { o.code = e.code; o.message = e.Message; } }
            catch (Exception e) { o.code = "internal_error"; o.message = e.GetType().Name + ": " + e.Message; Debug.LogException(e); }
            finally { if (tmp) UnityEngine.Object.DestroyImmediate(tmp); }
            return o;
        }
        /// <summary>The words for the person at the inspector.</summary>
        internal static string Say(BuildError e)
        {
            switch (e.code) { case "bones_not_found": return WeightText.Get("e_no_bones", ToolInfo.Name); case "adult_not_confirmed": return WeightText.Get("e_adult", ToolInfo.Name); case "weights_not_readable": return WeightText.Get("e_shut", e.about[0]); case "weights_no_shape": return WeightText.Get("e_no_shape"); case WeightMaker.CutAway: return WeightText.Get("e_cut"); default: return e.Message; }
        }

        /// <summary>The same, then puts the settings on the avatar (undoable). Meshes are only changed on the uploaded copy.</summary>
        public static WeightReport Apply(GameObject avatar, float amount, bool clothes, bool addBones)
        {
            var old = avatar ? avatar.GetComponent<BetterWeights>() : null; var r = Plan(avatar, amount, clothes, addBones, old ? old.paint : null, old ? old.leave : null); if (!r.ok) return r;
            var b = old ? old : Undo.AddComponent<BetterWeights>(avatar); Undo.RecordObject(b, "Smooth body weight painting"); b.amount = amount; b.clothes = clothes; b.addBones = addBones; EditorUtility.SetDirty(b); PrefabUtility.RecordPrefabInstancePropertyModifications(b); return r;
        }
        /// <summary>JSON in, JSON out: {"avatar":"name","amount":1,"clothes":true,"addBones":false}. For the commands weights_plan and weights_apply.</summary>
        public static string PlanJson(string json) { Input i; var g = Find(json, out i); var b = g ? g.GetComponent<BetterWeights>() : null; return JsonUtility.ToJson(Plan(g, i.amount, i.clothes, i.addBones, b ? b.paint : null, b ? b.leave : null), true); }
        public static string ApplyJson(string json) { Input i; var g = Find(json, out i); return JsonUtility.ToJson(Apply(g, i.amount, i.clothes, i.addBones), true); }
        static GameObject Find(string json, out Input i)
        {
            i = new Input(); try { JsonUtility.FromJsonOverwrite(string.IsNullOrEmpty(json) ? "{}" : json, i); } catch (ArgumentException) { return null; } string n = i.avatar;
            var all = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded).SelectMany(s => s.GetRootGameObjects()).SelectMany(g => g.GetComponentsInChildren<PlotPhysics>(true)).Where(c => string.IsNullOrEmpty(n) || c.name == n).ToArray(); return all.Length == 1 ? all[0].gameObject : null;
        }
    }
}
