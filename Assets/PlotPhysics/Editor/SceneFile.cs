using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Care for the scene file. Unity writes a whole scene at once, with every avatar in it. Where a script or a prefab is missing from the project, it cannot write back all it once read,
    /// and that data is lost for good. So the commands look for missing parts first, and copy the file before they save.
    /// </summary>
    internal static class SceneFile
    {
        /// <summary>Next to Assets, not inside it, so Unity never imports the copies.</summary>
        public const string Folder = ToolInfo.Id + "Backups"; const int Keep = 5;

        /// <summary>The objects of a scene whose script or prefab is not in this project, by path.</summary>
        public static string[] Missing(Scene scene)
        {
            var list = new List<string>(); if (!scene.IsValid() || !scene.isLoaded) return new string[0];
            Action<Transform, bool> look = null; look = (t, below) =>
            {
                bool prefab = PrefabUtility.IsPrefabAssetMissing(t.gameObject); if (prefab && !below || Script(t.gameObject)) list.Add(Names.Path(t, null)); foreach (Transform x in t) look(x, prefab);   // a missing prefab counts once, not once per child
            };
            foreach (var g in scene.GetRootGameObjects()) look(g.transform, false); return list.ToArray();
        }
        static bool Script(GameObject g) { return GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g) > 0 || g.GetComponents<MonoBehaviour>().Any(c => c && SerializationUtility.HasManagedReferencesWithMissingTypes(c)); }

        /// <summary>The note about missing parts, or null when nothing is missing.</summary>
        public static Problem Warning(Scene scene) { var missing = Missing(scene); return missing.Length > 0 ? Told("scene_parts_missing", missing) : null; }

        /// <summary>The only way the tool saves a scene: refuses when data could be lost, unless anyway is true; copies the old file; saves. Returns the path of the copy, or throws a Problem and has then saved nothing.</summary>
        public static string Save(Scene scene, bool anyway)
        {
            if (!anyway) { var missing = Missing(scene); if (missing.Length > 0) throw Told("save_would_lose_data", missing); } if (string.IsNullOrEmpty(scene.path)) throw Problem.With("save_failed", "It has no file yet.");
            string copy; try { copy = Backup(scene.path); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw Problem.With("backup_failed", e.Message); }
            bool ok; try { ok = EditorSceneManager.SaveScene(scene); } catch (Exception e) { throw Problem.With("save_failed", e.Message); } if (!ok) throw Problem.With("save_failed", "File: " + scene.path); return copy;
        }

        static Problem Told(string code, string[] missing) { return new Problem(code, missing.Take(3).ToArray(), missing.Length > 3 ? " and " + (missing.Length - 3) + " more" : ""); }

        /// <summary>Copies the file as it is on the disk, keeps the last five copies of this scene, and returns the path of the new one, seen from the project folder.</summary>
        static string Backup(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path), now = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture); Directory.CreateDirectory(Folder);
            var ours = new Regex("^" + Regex.Escape(name) + @"-(\d{8}-\d{6})(-(\d+))?\.unity$");                                      // only files with a name that this method gives; anything else in the folder stays
            var old = Directory.GetFiles(Folder).Select(f => new { f, m = ours.Match(Path.GetFileName(f)) }).Where(x => x.m.Success).Select(x => new { x.f, time = x.m.Groups[1].Value, n = x.m.Groups[3].Success ? int.Parse(x.m.Groups[3].Value) : 1 }).OrderByDescending(x => x.time, StringComparer.Ordinal).ThenByDescending(x => x.n).ToArray();
            int same = old.Where(x => x.time == now).Select(x => x.n).DefaultIfEmpty(0).Max(); string file = Folder + "/" + name + "-" + now + (same > 0 ? "-" + (same + 1) : "") + ".unity";
            File.Copy(path, file); File.SetAttributes(file, FileAttributes.Normal); if (new FileInfo(file).Length != new FileInfo(path).Length) throw new IOException("The copy is not complete.");
            foreach (var x in old.Skip(Keep - 1)) File.Delete(x.f);                                                                  // the new one is the fifth
            return file;
        }
    }
}
