using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>The temporary folder of an upload. It may have been there before, or hold something of someone's: only what the tool writes is deleted.</summary>
    internal static class TempClean
    {
        public static void Delete(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder) || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) return;      // a link leads into someone else's folder
            foreach (var name in Directory.GetFiles(folder, "*.asset").Select(Path.GetFileName)) if (Ours(name) && AssetDatabase.GetMainAssetTypeAtPath(folder + "/" + name) == typeof(Mesh)) AssetDatabase.DeleteAsset(folder + "/" + name);
            if (!Directory.EnumerateFileSystemEntries(folder).Any()) AssetDatabase.DeleteAsset(folder);
        }
        /// <summary>The name WeightBuilder.Keep gives a mesh: 32 hex digits.</summary>
        static bool Ours(string name) { Guid g; return Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out g); }
    }
}
