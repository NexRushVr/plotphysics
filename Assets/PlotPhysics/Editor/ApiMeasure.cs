using System;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>The one place that talks to the measuring part (Measure.cs). It turns its answer into the shape of all other answers.</summary>
    internal static class ApiMeasure
    {
        /// <summary>Measures the copy, which has the avatar's current sliders. Null when there is no number; the problems say why.</summary>
        public static JsonObject Run(Answer a, Trial t)
        {
            var r = Measure.Run(Skeleton.Read(t.component));
            foreach (var p in r.problems ?? new MeasureProblem[0]) a.problems.Add(Told(p));
            if (!r.ok) return null;
            return new JsonObject {
                { "likely_ml", r.likely_ml }, { "low_ml", r.low_ml }, { "high_ml", r.high_ml }, { "nearest_tested_ml", r.nearest_tested_ml }, { "confidence", r.confidence }, { "left_ml", r.left_ml }, { "right_ml", r.right_ml }, { "left_right_difference_percent", r.left_right_difference_percent },
                { "outside_of_clothes_ml", r.outside_of_clothes_ml }, { "body_height_m", Math.Round((double)r.body_height_m, 4) }, { "body_height_from", r.body_height_guessed ? "view_position" : "you" }, { "meshes", (r.meshes ?? new string[0]).ToArray() }, { "method", r.method } };
        }

        /// <summary>A code this file does not know yet still arrives, as a refusal or as a note.</summary>
        public static Problem Told(MeasureProblem p) { bool known = Problems.All.ContainsKey(p.code) && Problems.All[p.code].exit > 0 == p.stops; return new Problem(known ? p.code : p.stops ? "measure_failed" : "measure_note", new string[0], p.message); }

        /// <summary>Draws the size as lines over the avatar in the Scene view. The place is worked out on a copy, so the avatar needs no component yet. Null when it went well.</summary>
        public static Problem ShowGhost(GameObject avatar, string json, float ml, Action<float> changed)
        {
            try
            {
                var r = Request.Read(json); if (!r.adult) return new Problem("adult_not_confirmed");
                using (var t = new Trial(avatar))
                {
                    Api.Picks(t, r); var k = Skeleton.Read(t.component); var place = Measure.Run(k).place ?? GhostPlace.FromBones(k);
                    place.bone = Names.Bone(t.Path(place.bone), avatar.transform); Ghost.Show(place, ml, changed); return null;
                }
            }
            catch (Problem p) { return p; }
            catch (BuildError e) { return Problems.From(e); }
        }
    }
}
