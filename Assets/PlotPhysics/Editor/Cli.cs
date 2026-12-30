using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// The same commands from a command line, one per start:
    /// Unity -batchmode -projectPath P -executeMethod NexRush.PlotPhysics.Cli.Run -pp apply -ppScene Assets/My.unity -ppAvatar "My Avatar" -ppIn in.json -ppOut out.json -ppSave
    /// Exit code 0 = ok, 1 = the avatar or project has a problem, 2 = the call is wrong. Leave out -quit.
    /// </summary>
    public static class Cli
    {
        public static void Run()
        {
            int code = 1;
            try { code = Run(Environment.GetCommandLineArgs()); }
            catch (Exception e) { Debug.LogException(e); }
            finally { if (Application.isBatchMode) EditorApplication.Exit(code); }
        }

        /// <summary>Runs one command and returns the exit code. The answer goes to the -ppOut file and to the log.</summary>
        internal static int Run(string[] args)
        {
            var o = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); Answer a = null; string command = "";
            try
            {
                Read(args, o); o.TryGetValue("-pp", out command); if (command == null || !Api.Commands.Contains(command)) throw Problem.With("wrong_use", command == null ? "-pp and a command are missing." : "unknown command \"" + command + "\".");
                string file, json = null, avatar; if (o.TryGetValue("-ppIn", out file)) try { json = File.ReadAllText(file); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { throw new Problem("input_not_found", file); }
                Request.Read(json); Open(o); o.TryGetValue("-ppAvatar", out avatar); a = Api.Do(command, json, null, avatar, o.ContainsKey("-ppSave"));   // the input is checked first, because opening a scene takes long
            }
            catch (Problem p) { a = new Answer(command ?? ""); a.problems.Add(p); }
            string target; if (o.TryGetValue("-ppOut", out target)) try { var dir = Path.GetDirectoryName(Path.GetFullPath(target)); Directory.CreateDirectory(dir); File.WriteAllText(target, a + "\n", new UTF8Encoding(false)); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { a.problems.Add(new Problem("output_not_writable", new[] { target }, e.Message)); }
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "[" + ToolInfo.Name + "] exit code " + a.Exit + "\n" + a); return a.Exit;
        }

        static void Read(string[] args, Dictionary<string, string> o)
        {
            var known = new[] { "-pp", "-ppScene", "-ppAvatar", "-ppIn", "-ppOut" }; var bad = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (!args[i].StartsWith("-pp", StringComparison.OrdinalIgnoreCase)) continue; string k = args[i];
                if (k.Equals("-ppSave", StringComparison.OrdinalIgnoreCase)) o[k] = "1";
                else if (!known.Contains(k, StringComparer.OrdinalIgnoreCase)) bad.Add("unknown argument " + k + ".");
                else if (i + 1 >= args.Length || args[i + 1].StartsWith("-pp", StringComparison.OrdinalIgnoreCase)) bad.Add(k + " needs a value.");
                else if (o.ContainsKey(k)) bad.Add(k + " is there twice."); else o[k] = args[++i];
            }
            if (bad.Count > 0) throw Problem.With("wrong_use", string.Join(" ", bad));
        }

        static void Open(Dictionary<string, string> o)
        {
            string path; if (!o.TryGetValue("-ppScene", out path)) throw new Problem("scene_not_given");
            path = path.Replace('\\', '/'); string project = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/') + "/"; if (path.StartsWith(project, StringComparison.OrdinalIgnoreCase)) path = path.Substring(project.Length);
            if (!path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || !File.Exists(path) || string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))
            {
                var p = new Problem("scene_not_found", path); p.more.Add("choices", AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Take(50).ToArray()); throw p;
            }
            if (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().path != path || SceneManager.GetActiveScene().isDirty) EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
    }
}
