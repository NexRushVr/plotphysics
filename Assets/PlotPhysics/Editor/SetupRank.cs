using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using VRC.Dynamics.ManagedTypes;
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
                var c = t.component;
                if (Api.SetChestDepth(r, t.copy.GetComponent<PlotPhysicsButt>())) c.chestDepth = true;
                foreach (var s in Setting.All) if (r.values[s.key] != null) s.set(c, r.values[s.key]);
                var before = Rate(t.copy, mobile);
                if (r.hasButt) ButtSettings.Write(t.copy, r.butt, false);
                var butt = t.copy.GetComponent<PlotPhysicsButt>();
                if (!butt || butt.chest) new RigBuilder(Skeleton.Read(c), c, Presets.Pick(c.sizeMl, c.support, c.softness, c.damping)).Build();
                if (butt) ButtRig.Build(butt, ButtRig.Read(c, t.copy.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>()), ButtRig.Choice(butt));
                UnityEngine.Object.DestroyImmediate(c); var after = Rate(t.copy, mobile);
                PerformanceRating worst = after.Values.Max(); var parts = after.Where(x => x.Value == worst && before.ContainsKey(x.Key) && x.Value > before[x.Key]).Select(x => Part(x.Key.ToString())).Distinct().ToArray(); return parts.Length > 0 ? parts : new[] { "part_other" };
            }
        }

        static Dictionary<AvatarPerformanceCategory, PerformanceRating> Rate(GameObject g, bool mobile) { var s = new AvatarPerformanceStats(mobile); AvatarPerformance.CalculatePerformanceStats(g.name, g, s, mobile); return Rate(g, s, mobile); }
        /// <summary>VRChat's rank for each part of the avatar. The worst one is the rank of the avatar.</summary>
        internal static Dictionary<AvatarPerformanceCategory, PerformanceRating> Rate(GameObject g, AvatarPerformanceStats s, bool mobile)
        {
            var all = new Dictionary<AvatarPerformanceCategory, PerformanceRating>();
            foreach (AvatarPerformanceCategory c in Enum.GetValues(typeof(AvatarPerformanceCategory))) if (c != AvatarPerformanceCategory.Overall) try { all[c] = s.GetPerformanceRatingForCategory(c); } catch (IndexOutOfRangeException) { }   // the list ends with a counter that is no category
            int deep = Depth(g), level = 0; while (level < 4 && deep > Deep[mobile ? 1 : 0][level]) level++; if (all.ContainsKey(AvatarPerformanceCategory.ConstraintDepth)) all[AvatarPerformanceCategory.ConstraintDepth] = PerformanceRating.Excellent + level;
            return all;
        }
        // creators.vrchat.com, "Performance Ranks", constraint depth: the most for Excellent, Good, Medium and Poor on PC and on mobile (December 2026)
        static readonly int[][] Deep = { new[] { 20, 50, 80, 100 }, new[] { 5, 15, 35, 50 } };

        /// <summary>
        /// The longest chain of constraints that wait for each other. The SDK only knows it for constraints that it has sorted. On a copy that was just made it takes all of them for one chain, 20 instead of 5.
        /// A constraint waits for others that move one of its sources, its up object or something above its own target, and for those above it on the same object with the same target. Unity's own constraints count as one chain. What is tagged EditorOnly does not get into VRChat.
        /// </summary>
        internal static int Depth(GameObject g)
        {
            Func<Component, bool> stays = c => { for (var t = c.transform; t; t = t.parent) if (t.CompareTag("EditorOnly")) return false; else if (t == g.transform) break; return true; };
            Func<VRCConstraintBase, Transform> target = c => c.TargetTransform ? c.TargetTransform : c.transform; var all = g.GetComponentsInChildren<VRCConstraintBase>(true).Where(c => stays(c)).ToArray(); var by = all.GroupBy(target).ToDictionary(x => x.Key, x => x.ToArray()); var known = new Dictionary<VRCConstraintBase, int>(); Func<VRCConstraintBase, int> depth = null;
            Func<Transform, VRCConstraintBase, int> above = (t, me) => { int most = 0; for (; t; t = t.parent) { VRCConstraintBase[] x; if (by.TryGetValue(t, out x)) foreach (var c in x) if (c != me) most = Mathf.Max(most, depth(c)); if (t == g.transform) break; } return most; };
            depth = c => { int d; if (known.TryGetValue(c, out d)) return d; known[c] = 0; d = above(target(c).parent, c); for (int i = 0; i < c.Sources.Count; i++) d = Mathf.Max(d, above(c.Sources[i].SourceTransform, c));      // 0 while it is being worked out: two that wait for each other end the chain
                var aim = c as VRCAimConstraintBase; var look = c as VRCLookAtConstraintBase; if (aim && (aim.WorldUp == VRCConstraintBase.WorldUpType.ObjectUp || aim.WorldUp == VRCConstraintBase.WorldUpType.ObjectRotationUp)) d = Mathf.Max(d, above(aim.WorldUpTransform, c)); if (look && look.UseUpTransform) d = Mathf.Max(d, above(look.WorldUpTransform, c));
                foreach (var x in by[target(c)]) if (x == c) break; else if (x.transform == c.transform) d = Mathf.Max(d, depth(x)); return known[c] = d + 1; };
            return all.Select(depth).DefaultIfEmpty(0).Max() + g.GetComponentsInChildren<UnityEngine.Animations.IConstraint>(true).Count(u => stays((Component)u));
        }
        static string Part(string category) { return category.StartsWith("PhysBone") ? "part_physbones" : category.StartsWith("Constraint") ? "part_constraints" : category.StartsWith("Contact") ? "part_contacts" : "part_other"; }
    }
}
