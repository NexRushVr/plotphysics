using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;
using Package = UnityEditor.PackageManager.PackageInfo;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Everything that a build did, for when something goes wrong. It is started again with every upload, every start of Play mode and every verify. Each line is written at once, so a build that stops halfway
    /// still leaves all that happened before. People may paste it in public: every line goes through Clean, and the avatar's own name is left out.
    /// </summary>
    internal static class BuildLog
    {
        public const string File = "Logs/" + ToolInfo.Id + "/last-build.txt";
        /// <summary>The end of every error message.</summary>
        public const string Hint = "Details: " + File + " in your project folder.";
        static int avatars; static bool playing, started;

        public static void Start(string why)
        {
            avatars = 0; started = true;
            try { Directory.CreateDirectory(Path.GetDirectoryName(File)); System.IO.File.WriteAllText(File, ToolInfo.Name + " build log.\nIt names bones, clothes and settings. It holds no account, no avatar ID, no avatar name and no disk path.\n\n"); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return; }
            try
            {
                Line("Time", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)); Line("Started by", why); Line(ToolInfo.Name, ToolInfo.Version + (Package.FindForAssembly(typeof(BuildLog).Assembly) != null ? " (in Packages)" : " (in Assets)"));
                Line("Unity", Application.unityVersion + ", building for " + Builder.Target()); var sdk = Package.GetAllRegisteredPackages().FirstOrDefault(p => p.name == "com.vrchat.avatars"); Line("VRChat SDK", sdk != null ? sdk.version : "unknown"); Line("Other build tools", Tools());
            }
            catch (Exception e) { Line("Header", "incomplete, " + e.GetType().Name); }                                               // the log must never be the reason that a build fails
        }
        /// <summary>One file for one start of Play mode, however many scenes and avatars it has.</summary>
        public static void StartPlay() { if (!playing) Start("Play mode"); playing = true; }
        public static void PlayEnded() { playing = false; }

        /// <summary>The whole file as text, ready to be copied, or null if there was no build yet.</summary>
        public static string Read() { try { return System.IO.File.Exists(File) ? System.IO.File.ReadAllText(File) : null; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; } }
        public static void Avatar() { if (!started) Start("another tool"); avatars++; Write("\n---- avatar " + avatars + " ----\n"); }
        public static void Line(string name, string text) { Write(name.PadRight(18) + "  " + text + "\n"); }
        public static void Say(Problem p) { Line(p.Stops ? "ERROR" : "Note", "[" + p.code + "] " + p.Message); }
        public static void Error(string code, string text) { Line("ERROR", "[" + (code ?? "build_failed") + "] " + text); }

        /// <summary>Does one part of the work and writes how long it took. The name is in the file before the work starts.</summary>
        public static T Step<T>(string name, Func<T> work) { Write(("  " + name + " ").PadRight(44, '.')); var clock = System.Diagnostics.Stopwatch.StartNew(); bool done = false; try { var x = work(); done = true; return x; } finally { Write(" " + (done ? "" : "stopped after ") + clock.ElapsedMilliseconds + " ms\n"); } }
        public static void Step(string name, Action work) { Step(name, () => { work(); return 0; }); }

        static void Write(string text) { try { System.IO.File.AppendAllText(File, Clean(text)); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }

        static readonly Regex Folders = new Regex(@"(?:(?<![A-Za-z])[A-Za-z]:[\\/]|\\\\|/(?:Users|home|Volumes|mnt)/)(?:[^\\/:*?""<>|\r\n]+[\\/])*"), Ids = new Regex(@"\b(?:avtr|usr|wrld|prefab|file|auth\w*)_[0-9a-fA-F]{8}-[0-9a-fA-F-]+"), Mail = new Regex(@"[\w.+-]+@[\w-]+\.[\w.-]+");
        /// <summary>Takes out what does not belong in public: folders (the file name stays), IDs of VRChat, e-mail addresses and the name of the Windows account.</summary>
        internal static string Clean(string text)
        {
            text = Mail.Replace(Ids.Replace(Folders.Replace(text, ""), "(id)"), "(mail)"); string user = Environment.UserName;
            return user != null && user.Length > 1 ? Regex.Replace(text, @"(?<![A-Za-z0-9])" + Regex.Escape(user) + @"(?![A-Za-z0-9])", "(user)", RegexOptions.IgnoreCase) : text;
        }

        static string tools;
        /// <summary>Whether anything else changes avatars during a build in this project.</summary>
        public static bool OtherTools { get { return Tools() != "none"; } }
        /// <summary>Everything that takes part in an avatar build, with its version: what VRChat calls for each avatar, and the plugins of NDMF (Modular Avatar, Avatar Optimizer and others).</summary>
        static string Tools()
        {
            if (tools != null) return tools; var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var calls = TypeCache.GetTypesDerivedFrom<IVRCSDKPreprocessAvatarCallback>().Where(t => !t.IsAbstract).GroupBy(t => t.Assembly).ToDictionary(g => g.Key, g => g.Select(t => t.Name).ToArray());
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies().Where(a => calls.ContainsKey(a) || !a.IsDynamic && a.GetCustomAttributesData().Any(x => x.AttributeType.FullName == "nadena.dev.ndmf.ExportsPlugin")))
            {
                if (a == typeof(BuildLog).Assembly) continue; var p = Package.FindForAssembly(a); if (p != null && p.name.StartsWith("com.vrchat.")) continue; string name = a.GetName().Name;
                if (p != null) found[p.displayName] = p.displayName + " " + p.version; else if (!name.StartsWith("VRC")) found[name] = (name.StartsWith("Assembly-CSharp") ? "loose scripts" : name) + " in Assets" + (calls.ContainsKey(a) ? " (" + string.Join(", ", calls[a].Take(3)) + (calls[a].Length > 3 ? " and more" : "") + ")" : "");
            }
            return tools = found.Count == 0 ? "none" : string.Join(", ", found.Values);
        }

        // ---- what a build is about ----
        static string N(object v) { return v is float ? ((float)v).ToString("0.###", CultureInfo.InvariantCulture) : v is bool ? (bool)v ? "on" : "off" : Convert.ToString(v, CultureInfo.InvariantCulture); }
        static string List(IEnumerable<string> x) { var a = x.ToArray(); return a.Length == 0 ? "none" : string.Join(", ", a); }

        public static void Spring(string region, string settings, VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBone spring)
        {
            bool polar = spring.limitType == VRC.Dynamics.VRCPhysBoneBase.LimitType.Polar;
            Line(region + " rig", settings + ", pull " + N(spring.pull) + ", spring " + N(spring.spring) +
                ", angle limit " + N(polar ? spring.maxAngleZ : spring.maxAngleX) + " deg, " + spring.transform.childCount + " branches" +
                (polar ? ", yaw limit " + N(spring.maxAngleX) + " deg" : ""));
        }

        public static void ChestRig(PlotPhysics chest, PresetChoice choice, RigBuilder rig)
        {
            Spring("Chest", "softness " + N(choice.softness) + ", size " + N(chest.sizeMl) + " mL, strength " + N(chest.strength), rig.Spring);
            if (rig.DepthSpring) Spring("Chest front-back", "World Immobile 1", rig.DepthSpring);
        }

        public static void LogButtRig(PlotPhysicsButt butt, PresetChoice choice, ButtRig.SkinTransfer transfer, RigBuilder rig)
        {
            string Share(float? measured) => N(measured ?? .60f) + (measured.HasValue ? " (measured)" : " (fallback)");
            var settings = ButtSettings.Effective(butt);
            int feel = settings.FeelIndex();
            Spring(SetupText.ButtEnglish, (feel < 0 ? "your own" : ButtSettings.FeelNames[feel]) +
                ", softness " + N(choice.softness) + ", bounce " + N(settings.bounce) +
                ", size " + N(choice.usedHipDepth) + " mm, strength " + N(settings.strength) +
                ", skin share left " + Share(transfer.left) + ", right " + Share(transfer.right), rig.Spring);
            if (rig.ForeSpring) Spring(SetupText.ButtEnglish + " front-back", "World Immobile 1", rig.ForeSpring);
        }

        public static void Settings(PlotPhysics s)
        {
            Line("Settings", string.Join(", ", Setting.All.Where(x => !x.keep && !x.key.EndsWith("_bone")).Select(x => x.key + " " + N(x.get(s))))); Line("Extra bones", s.extraBones.Count.ToString());
            Line("Linked clothes", List(s.clothes.Where(c => c != null && c.item).Select(c => c.item.name + " = " + Presets.Keys[(int)c.support] + (c.item.activeInHierarchy ? " (on at the start)" : ""))));
        }
        public static void Found(PlotPhysics s, Skeleton k)
        {
            Func<Transform, string> at = t => Names.Path(t, k.root); Func<IEnumerable<Component>, string> all = x => List(x.Select(c => at(c.transform)));
            Line("Bones", k.layoutCode + ", " + (s.leftBone && s.rightBone ? "chosen by hand" : "found by name") + ". " + k.layout + " " + k.sharing); for (int i = 0; i < 2; i++) Line(i == 0 ? "  left" : "  right", at(k.main[i]) + (k.outputs[i].Count > 1 ? "; also moved: " + List(k.outputs[i].Where(o => o.bone != k.main[i]).Select(o => o.bone.name)) : "")); Line("  chest", at(k.chest)); Line("  upper arms", k.armL && k.armR ? "found" : "not found");
            Line("Body height", k.height.ToString("0.000", CultureInfo.InvariantCulture) + " m, " + (k.heightGuessed ? "from the view position" : "typed in")); Line("Size", N(s.sizeMl) + " mL per side for a body of 1.70 m, " + (s.sizeMl * Mathf.Pow(k.height / 1.7f, 3)).ToString("0", CultureInfo.InvariantCulture) + " mL on this body, " + (s.sizeMl == ToolInfo.DefaultSize ? "the size a new component starts with" : "set on the component"));
            Line("PhysBones", "replaced: " + all(k.remove) + "; told to skip the chest: " + all(k.exclude) + "; kept: " + all(k.keep) + "; outfit, stay: " + all(k.stay));
        }
    }
}
