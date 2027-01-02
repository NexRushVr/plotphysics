using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.Core;

namespace NexRush.PlotPhysics
{
    /// <summary>Saves the output of our two upload steps in a new folder. Other tools still run at upload.</summary>
    internal static class FinishedCopy
    {
        public const string MinimumSdk = "3.10.6";
        const string Marker = "__PlotPhysicsFinished";
        public static bool IsMarked(GameObject avatar) { return avatar.transform.Find(Marker) != null; }
        const string DefaultName = "Avatar finished";

        public static string Suggest(GameObject avatar, string parent = "Assets")
        {
            string name = string.Concat(avatar.name.Select(c => c < 32 || "<>:\"/\\|?*".Contains(c) ? '_' : c)).Trim(' ', '.');
            if (name.Length > 80) name = name.Substring(0, 80);
            string path = parent.TrimEnd('/', '\\') + "/" + (name.Length == 0 ? DefaultName : name + " finished");
            string free = path;
            for (int i = 2; Occupied(free); i++) free = path + " " + i;
            return free;
        }

        static bool Occupied(string path)
        {
            return File.Exists(path) || Directory.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.IsValidFolder(path);
        }

        public static string Destination(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new Problem("finished_folder_invalid");
            string assets = Path.GetFullPath(Application.dataPath).Replace('\\', '/') + "/";
            string full;
            try { full = Path.GetFullPath(path).Replace('\\', '/').TrimEnd('/'); }
            catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is IOException) { throw new Problem("finished_folder_invalid"); }
            if (!full.StartsWith(assets, StringComparison.OrdinalIgnoreCase)) throw new Problem("finished_folder_invalid");
            string local = "Assets/" + full.Substring(assets.Length);
            if (local.StartsWith(TempFolder.Root + "/", StringComparison.OrdinalIgnoreCase)
                || local.StartsWith(WeightBuilder.Temp + "/", StringComparison.OrdinalIgnoreCase))
                throw new Problem("finished_folder_invalid");
            var parent = Path.GetDirectoryName(local).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent) || Path.GetFileName(local).StartsWith(".") || Path.GetFileName(local).EndsWith("~"))
                throw new Problem("finished_folder_invalid");
            for (var part = parent; part != null && part != ""; part = Path.GetDirectoryName(part))
                if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0) throw new Problem("finished_folder_invalid");
            if (Occupied(local)) throw new Problem("finished_folder_exists", local);
            return local;
        }

        public static string Save(GameObject avatar, string folder, bool adult, out string[] outside)
        {
            outside = new string[0];
            if (IsMarked(avatar)) throw new Problem("finished_copy");
            if (!adult) throw new Problem("adult_not_confirmed");
            if (!RigBuilder.CanSmooth) throw new Problem("finished_sdk_old", MinimumSdk);
            var settings = avatar.GetComponentsInChildren<PlotPhysics>(true);
            if (settings.Length == 0) throw new Problem("not_installed", avatar.name);
            if (settings.Length > 1) throw new Problem("several_components");
            if (settings[0].gameObject != avatar) throw new Problem("component_not_on_root");
            var dest = Destination(folder ?? Suggest(avatar));
            var stage = EditorSceneManager.NewPreviewScene();
            string working = null;
            GameObject copy = null;
            try
            {
                var holder = EditorUtility.CreateGameObjectWithHideFlags("Finished copy", HideFlags.DontSave);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(holder, stage);
                // The upload clone keeps the avatar's own root scale, independent of any scene parent.
                copy = UnityEngine.Object.Instantiate(avatar, avatar.transform.position, avatar.transform.rotation, holder.transform);
                copy.transform.localScale = avatar.transform.localScale;
                copy.transform.SetParent(null, false);
                copy.name = avatar.name;
                copy.SetActive(true);
                foreach (var manager in copy.GetComponentsInChildren<PipelineManager>(true)) manager.blueprintId = "";
                copy.GetComponent<PlotPhysics>().adultConfirmed = true;
                CheckReferences(copy);

                var parent = Path.GetDirectoryName(dest).Replace('\\', '/');
                working = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(parent, "_PlotPhysicsSaving_" + Guid.NewGuid().ToString("N")));
                if (string.IsNullOrEmpty(working)) throw new Problem("finished_save_failed");
                BuildLog.Start("save a finished copy");
                Problem why = null;
                var stopped = Builder.Stopped;
                Builder.Stopped = (obj, problem) => { if (obj == copy) why = problem; else stopped(obj, problem); };
                try
                {
                    if (!WeightBuilder.TryBuild(copy, working) || !Builder.TryBuild(copy, working))
                        throw why ?? new Problem("finished_save_failed");
                }
                finally { Builder.Stopped = stopped; }

                if (copy.GetComponentInChildren<ClothesWeights>(true) || copy.GetComponentInChildren<BetterWeights>(true) || copy.GetComponentInChildren<PlotPhysics>(true) || copy.GetComponentInChildren<PlotPhysicsButt>(true))
                    throw Problem.With("finished_save_failed", "A setup component is still on the copy.");
                if (LastLook.ChestDepthTrouble(copy) is string depthProblem) throw Problem.With("finished_save_failed", depthProblem);
                CheckReferences(copy);
                new GameObject(Marker).transform.SetParent(copy.transform, false);
                WriteNotices(working);
                WriteBuyerText(working);
                const string prefabName = "/Avatar.prefab";
                var saved = PrefabUtility.SaveAsPrefabAsset(copy, working + prefabName);
                if (!saved) throw new Problem("finished_save_failed");

                var toolFolder = ToolFolder + "/";
                outside = AssetDatabase.GetDependencies(working + prefabName)
                    .Where(path => !path.StartsWith(working + "/", StringComparison.Ordinal)).OrderBy(path => path, StringComparer.Ordinal).ToArray();
                if (outside.Any(path => path.StartsWith(toolFolder, StringComparison.Ordinal)
                    || path.StartsWith(TempFolder.Root + "/", StringComparison.Ordinal)
                    || path.StartsWith(WeightBuilder.Temp + "/", StringComparison.Ordinal)))
                    throw Problem.With("finished_save_failed", "The copy still depends on PlotPhysics or a temporary build file.");
                File.WriteAllLines(working + "/Dependencies.txt", outside);
                AssetDatabase.ImportAsset(working + "/Dependencies.txt", ImportAssetOptions.ForceSynchronousImport);

                Destination(dest);
                string error = AssetDatabase.MoveAsset(working, dest);
                if (error != "") throw Problem.With("finished_save_failed", error);
                working = null;
                return dest + prefabName;
            }
            finally
            {
                if (copy) LastLook.Forget(copy);
                EditorSceneManager.ClosePreviewScene(stage);
                if (!string.IsNullOrEmpty(working) && !AssetDatabase.DeleteAsset(working))
                    Debug.LogError("Could not remove the temporary finished-copy folder " + working);
            }
        }

        static void CheckReferences(GameObject copy)
        {
            foreach (var c in copy.GetComponentsInChildren<Component>(true))
            {
                if (!c) throw Problem.With("finished_save_failed", "A script is missing on this avatar.");
                if (c is PlotPhysics || c is BetterWeights || c is Transform) continue;
                using (var serialized = new SerializedObject(c))
                {
                    var p = serialized.GetIterator();
                    while (p.Next(true))
                    {
                        if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                        var o = p.objectReferenceValue;
                        if (!o || EditorUtility.IsPersistent(o)) continue;
                        var t = o is Component part ? part.transform : o is GameObject g ? g.transform : null;
                        if (!t || !t.IsChildOf(copy.transform))
                            throw Problem.With("finished_save_failed", c.GetType().Name + " on " + c.name + " refers to an unsaved object outside the avatar (" + p.propertyPath + ").");
                    }
                }
            }
        }

        static void WriteBuyerText(string folder)
        {
            var path = folder + "/Read me.txt";
            File.WriteAllLines(path, new[]
            {
                "This prefab contains finished " + ToolInfo.Name + " motion for an adult character. Use it on adult characters only.",
                "Use VRChat SDK " + MinimumSdk + " or newer. If included, the " + ToolInfo.Name + " dial is in the avatar's Expressions menu.",
                "Outfits added later with their own chest PhysBones will swing on their own.",
                "Creators: save a new copy after every change to the body, bones, FX, menu or parameters. Save a separate copy per platform.",
                "Every save creates a new prefab. Changes you made to an older copy stay there and must be made again on the new copy.",
                "Keep LICENSE.txt and NOTICE.txt with the prefab, and include the avatar files listed in Dependencies.txt.",
                "",
                "このプレハブには成人キャラクター用の " + ToolInfo.Name + " の動きが組み込まれています。成人キャラクターにのみ使用してください。",
                "VRChat SDK " + MinimumSdk + " 以降が必要です。ダイヤルがある場合は Expressions メニューの " + ToolInfo.Name + " から調整できます。",
                "あとから追加した衣装に胸用の PhysBone がある場合、その衣装は別に揺れます。",
                "制作者へ：体、ボーン、FX、メニュー、パラメーターを変更したら、完成コピーを作り直してください。プラットフォームごとに別々に保存してください。",
                "保存するたびに新しいプレハブが作られます。以前のコピーに加えた変更はそのまま残るため、新しいコピーでも同じ変更を行ってください。",
                "LICENSE.txt と NOTICE.txt を同梱し、Dependencies.txt に記載されたアバターのファイルも含めてください。"
            });
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        static string ToolFolder
        {
            get
            {
                var script = AssetDatabase.GUIDToAssetPath("231d6425a4edd4affbe757b6637b056d"); // Expressions.cs
                if (string.IsNullOrEmpty(script)) throw new Problem("install_broken");
                return Path.GetDirectoryName(Path.GetDirectoryName(script)).Replace('\\', '/');
            }
        }

        static void WriteNotices(string folder)
        {
            var root = ToolFolder;
            foreach (string file in new[] { "LICENSE", "NOTICE" })
            {
                var input = AssetDatabase.LoadAssetAtPath<TextAsset>(root + "/" + file + ".txt");
                if (!input) throw new Problem("install_broken");
                File.WriteAllText(folder + "/" + file + ".txt", input.text);
                AssetDatabase.ImportAsset(folder + "/" + file + ".txt", ImportAssetOptions.ForceSynchronousImport);
            }
        }
    }
}
