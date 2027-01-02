using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>The big movements of both sides for one size and support, for the preview of a garment. moves.json comes from the same simulated clips as the presets.</summary>
    internal class ClothMoves
    {
#pragma warning disable 0649      // filled by JsonUtility
        [Serializable] class File { public int version; public Case[] cases; } [Serializable] class Case { public float size_ml, travel; public string support; public float[] positions; }      // travel: metres on a body 1.70 m tall; positions: six numbers each, parts of the travel, left x y z, right x y z
#pragma warning restore 0649
        const string FileGuid = "5b0f3a7ce1d24f6f8c92d0476ab1e3c5"; static File file; const float MaxPart = 0.81f;                                                                           // "Max support" is a sports bra that moves less

        /// <summary>Metres on a body 1.70 m tall: left and right of each position. x to the body's left, y up, z forward. The first one is "at rest".</summary>
        public Vec[] left, right; public double travel;
        public int Count { get { return left.Length; } }
        static readonly string[] Clips = { "hop", "sway", "circle" }; int[] clips;      // Butt: which made-up movement each position is from
        /// <summary>A word for one position, as a key of ClothText.</summary>
        public string Word(double t) { int i = Math.Max(0, Math.Min(Count - 1, (int)Math.Round(t))); if (i == 0) return "still"; if (clips != null && i - 1 < clips.Length) return Clips[clips[i - 1]]; Vec l = left[i], r = right[i]; return ClothCount.Direction(l.x, l.y, l.z, r.x, r.y, r.z); }

        public static ClothMoves For(PlotPhysics s, Support support)
        {
            if (file == null) { var t = AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(FileGuid)); file = t ? JsonUtility.FromJson<File>(t.text) : null; if (file == null || file.version != 1) { file = null; throw new BuildError("A settings file of " + ToolInfo.Name + " is missing. Reinstall it.", "install_broken"); } }
            string key = Presets.Keys[(int)(support == Support.Max ? Support.Sports : support)]; var row = file.cases.Where(c => c.support == key).OrderBy(c => c.size_ml).ToArray(); float v = Mathf.Clamp(s.sizeMl, row[0].size_ml, row[row.Length - 1].size_ml);
            var a = row.Last(c => c.size_ml <= v * 1.0001f); var b = row.First(c => c.size_ml >= v / 1.0001f); double k = a == b ? 0 : Math.Log(v / a.size_ml) / Math.Log(b.size_ml / a.size_ml); var near = k < .5 ? a : b;                 // how far: between the two sizes. Which way: the nearer one
            var m = new ClothMoves { travel = (a.travel + (b.travel - a.travel) * k) * (support == Support.Max ? MaxPart : 1) * s.strength }; int n = near.positions.Length / 6; Func<int, int, Vec> at = (i, o) => i == 0 ? new Vec() : new Vec(near.positions[6 * i - 6 + o] * m.travel * s.sideScale, near.positions[6 * i - 5 + o] * m.travel, near.positions[6 * i - 4 + o] * m.travel * s.forwardScale);
            m.left = Enumerable.Range(0, n + 1).Select(i => at(i, 0)).ToArray(); m.right = Enumerable.Range(0, n + 1).Select(i => at(i, 3)).ToArray(); return m;
        }
#pragma warning disable 0649
        [Serializable] class ButtFile { public int version; public ButtCase[] cases; } [Serializable] class ButtCase { public string feel; public float depth_mm, travel; public float[] positions; public int[] clips; }      // as above, but how far the skin goes
#pragma warning restore 0649
        const string ButtGuid = "9d3b6a1e4c0f4b7a9a52e6c1d8f70b24"; static ButtFile buttFile;

        /// <summary>The Butt's movements for the avatar's own size and feel. left, right: how far the bones go for the skin to go as far as the table says.</summary>
        public static ClothMoves ForButt(PlotPhysicsButt butt, float left, float right, bool swapped = false)
        {
            if (buttFile == null) { var t = AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(ButtGuid)); buttFile = t ? JsonUtility.FromJson<ButtFile>(t.text) : null; if (buttFile == null || buttFile.version != 1) { buttFile = null; throw new BuildError("A settings file of " + ToolInfo.Name + " is missing. Reinstall it.", "install_broken"); } }
            var set = ButtSettings.Effective(butt); var feel = Feel(butt); var row = buttFile.cases.Where(c => c.feel == feel.key).OrderBy(c => c.depth_mm).ToArray(); if (row.Length == 0) throw new BuildError("A settings file of " + ToolInfo.Name + " is missing. Reinstall it.", "install_broken");
            float d = Mathf.Clamp(ButtSettings.Depth(set.size, set.sizeMl, set.depthMm), row[0].depth_mm, row[row.Length - 1].depth_mm); var a = row.Last(c => c.depth_mm <= d); var b = row.First(c => c.depth_mm >= d); double k = a == b ? 0 : (d - a.depth_mm) / (b.depth_mm - a.depth_mm); var near = k < .5 ? a : b;
            var m = new ClothMoves { clips = near.clips, travel = (a.travel + (b.travel - a.travel) * k) * (feel.strength > 0 ? set.strength / feel.strength : 1) }; int n = near.positions.Length / 6; Func<int, int, float, Vec> at = (i, o, f) => i == 0 ? new Vec() : new Vec(near.positions[6 * i - 6 + o], near.positions[6 * i - 5 + o], near.positions[6 * i - 4 + o]) * (m.travel * f);
            m.left = Enumerable.Range(0, n + 1).Select(i => at(i, swapped ? 3 : 0, left)).ToArray(); m.right = Enumerable.Range(0, n + 1).Select(i => at(i, swapped ? 0 : 3, right)).ToArray(); return m;
        }
        /// <summary>The shown feel of the avatar; for values of its own, the one with the nearest softness.</summary>
        public static ButtGrid.Feel Feel(PlotPhysicsButt butt) { var set = ButtSettings.Effective(butt); int i = set.FeelIndex(); var all = ButtGrid.Feels.Visible; return i >= 0 ? all[i] : all.OrderBy(f => Mathf.Abs(f.softness - set.softness)).First(); }

        /// <summary>Between the positions the way is straight. 0 = at rest, Count - 1 = the last one.</summary>
        public void At(double t, out Vec l, out Vec r) { t = Math.Max(0, Math.Min(Count - 1, t)); int i = Math.Min((int)t, Count - 2); double f = t - i; l = left[i] * (1 - f) + left[i + 1] * f; r = right[i] * (1 - f) + right[i + 1] * f; }
    }
}
