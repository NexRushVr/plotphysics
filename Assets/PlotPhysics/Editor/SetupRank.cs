using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDKBase.Validation.Performance;
using VRC.SDKBase.Validation.Performance.Stats;

namespace NexRush.PlotPhysics
{
    /// <summary>Which part of the avatar makes VRChat's rank drop when the motion is added. Works on a copy, and is only asked when the rank really drops.</summary>
    internal static class SetupRank
    {
        /// <summary>Keys of SetupText, for example "part_physbones".</summary>
        public static string[] Cause(GameObject avatar, string request, bool mobile)
        {
            var r = Request.Read(request); using (var t = new Trial(avatar))
            {
                var c = t.component; foreach (var s in Setting.All) if (r.values[s.key] != null) s.set(c, r.values[s.key]);
                var before = Rate(t.copy, mobile); new RigBuilder(Skeleton.Read(c), c, Presets.Pick(c.sizeMl, c.support, c.softness, c.damping)).Build(); UnityEngine.Object.DestroyImmediate(c); var after = Rate(t.copy, mobile);
                PerformanceRating worst = after.Values.Max(); var parts = after.Where(x => x.Value == worst && before.ContainsKey(x.Key) && x.Value > before[x.Key]).Select(x => Part(x.Key.ToString())).Distinct().ToArray(); return parts.Length > 0 ? parts : new[] { "part_other" };
            }
        }

        static Dictionary<AvatarPerformanceCategory, PerformanceRating> Rate(GameObject g, bool mobile)
        {
            var s = new AvatarPerformanceStats(mobile); AvatarPerformance.CalculatePerformanceStats(g.name, g, s, mobile); var all = new Dictionary<AvatarPerformanceCategory, PerformanceRating>();
            foreach (AvatarPerformanceCategory c in Enum.GetValues(typeof(AvatarPerformanceCategory))) if (c != AvatarPerformanceCategory.Overall) try { all[c] = s.GetPerformanceRatingForCategory(c); } catch (IndexOutOfRangeException) { }   // the list ends with a counter that is no category
            return all;
        }
        static string Part(string category) { return category.StartsWith("PhysBone") ? "part_physbones" : category.StartsWith("Constraint") ? "part_constraints" : category.StartsWith("Contact") ? "part_contacts" : "part_other"; }
    }
}
