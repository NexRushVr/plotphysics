using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>One setting: its JSON key, its normal value, its range, and where it lives in the component. Reading, writing and comparing all use this one table.</summary>
    internal class Setting
    {
        public string group, key; public object normal; public float min, max; public bool required, keep; public Func<PlotPhysics, object> get; public Action<PlotPhysics, object> set;

        static Setting Number(string group, string key, float normal, float min, float max, Func<PlotPhysics, float> get, Action<PlotPhysics, float> set) { return new Setting { group = group, key = key, normal = normal, min = min, max = max, get = c => get(c), set = (c, v) => set(c, (float)v) }; }
        static Setting Switch(string key, bool normal, Func<PlotPhysics, bool> get, Action<PlotPhysics, bool> set) { return new Setting { group = "options", key = key, normal = normal, get = c => get(c), set = (c, v) => set(c, (bool)v) }; }
        static Setting Bone(string key, Func<PlotPhysics, Transform> get, Action<PlotPhysics, Transform> set) { return new Setting { group = "options", key = key, normal = "", get = c => Names.Path(get(c), c.transform), set = (c, v) => set(c, Names.Bone((string)v, c.transform)) }; }

        public static readonly Setting[] All =
        {
            Number("recipe", "size_ml", ToolInfo.DefaultSize, 20, 5000, c => c.sizeMl, (c, v) => c.sizeMl = v),
            new Setting { group = "recipe", key = "support", normal = "bra", get = c => Presets.Keys[(int)c.support], set = (c, v) => c.support = (Support)Array.IndexOf(Presets.Keys, (string)v) },
            Number("recipe", "softness", 1, 0.2f, 5, c => c.softness, (c, v) => c.softness = v),
            Number("recipe", "damping", 1, 0.1f, 10, c => c.damping, (c, v) => c.damping = v),
            Number("recipe", "strength", 1, 0, 5, c => c.strength, (c, v) => c.strength = v),
            Number("recipe", "side_scale", 1, 0, 5, c => c.sideScale, (c, v) => c.sideScale = v),
            Number("recipe", "forward_scale", 1, 0, 5, c => c.forwardScale, (c, v) => c.forwardScale = v),
            new Setting { group = "options", key = "light", normal = false, keep = true, get = c => c.light, set = (c, v) => c.light = (bool)v },
            Switch("in_game_dial", true, c => c.slider, (c, v) => c.slider = v),
            Switch("softness_dial", false, c => c.softnessDial, (c, v) => c.softnessDial = v),
            Switch("touch", true, c => c.touch, (c, v) => c.touch = v),
            Switch("arm_levers", true, c => c.armSwing, (c, v) => c.armSwing = v),
            new Setting { group = "options", key = "clothes", normal = new JsonObject[0], keep = true, get = c => ApiClothes.Read(c), set = ApiClothes.Write },   // keep: a list that is left out does not undo somebody's work
            new Setting { group = "options", key = "mobile_loss_accepted", normal = false, keep = true, get = c => c.mobileLossAccepted, set = (c, v) => c.mobileLossAccepted = (bool)v },   // a yes is asked for once
            Bone("left_bone", c => c.leftBone, (c, v) => c.leftBone = v),
            Bone("right_bone", c => c.rightBone, (c, v) => c.rightBone = v),
            Number("options", "body_height_m", 0, 0, 100, c => c.bodyHeight, (c, v) => c.bodyHeight = v),
        };
        static Setting() { foreach (var s in All) s.required = s.key == "size_ml" || s.key == "support"; }

        public static bool Same(object a, object b) { return Equals(a, b) || a is JsonObject[] && b is JsonObject[] && string.Join("", ((JsonObject[])a).Select(x => x.ToString())) == string.Join("", ((JsonObject[])b).Select(x => x.ToString())); }

        /// <summary>Checks one JSON value. Null when the key is missing.</summary>
        public object Parse(object v)
        {
            if (v == null) return null;
            if (normal is JsonObject[]) return ApiClothes.Parse(v);
            if (normal is bool) { if (v is bool) return v; throw new Problem("wrong_type", new[] { key }, "true or false"); }
            if (normal is string)
            {
                if (!(v is string)) throw new Problem("wrong_type", new[] { key }, "text in quotes");
                if (key == "support" && Array.IndexOf(Presets.Keys, (string)v) < 0) throw new Problem("support_unknown", (string)v); return v;
            }
            if (!(v is double)) throw new Problem("wrong_type", new[] { key }, "a number, without quotes"); var f = (float)(double)v;
            if (!(f >= min && f <= max)) throw new Problem("value_out_of_range", new[] { key }, new JsonNumber(min) + " to " + new JsonNumber(max)); return f;
        }
        struct JsonNumber { readonly float v; public JsonNumber(float f) { v = f; } public override string ToString() { return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); } }
    }

    /// <summary>The input of a command after checking. Anything unknown is refused, so a typing error cannot pass unnoticed.</summary>
    internal class Request
    {
        public ButtSettings butt; public bool hasButt;
        public ShareLink share; public string avatar, finishedFolder; public bool adult, save, saveAnyway, hasRecipe, hasOptions; public readonly Dictionary<string, object> values = new Dictionary<string, object>();   // every setting, missing ones at their normal value. Null = leave it as it is
        static readonly string[] Top = { "schema", "avatar", "adult_confirmed", "recipe", "options", "save_scene", "save_with_missing_parts", "finished_folder", "share_link", "butt", "hips" };

        public static Request Read(string json)
        {
            var r = new Request(); foreach (var s in Setting.All) r.values[s.key] = s.keep ? null : s.normal; if (string.IsNullOrWhiteSpace(json)) return r;
            JsonObject o; try { o = Json.Read(json) as JsonObject; } catch (FormatException e) { throw Problem.With("json_invalid", "Mistake in " + e.Message + "."); }
            if (o == null) throw Problem.With("json_invalid", "It must start with { and end with }.");
            Keys(o, Top); if (!(o["schema"] is double) || (double)o["schema"] != Api.Schema) throw new Problem("schema_not_supported");
            r.avatar = (string)Typed<string>(o, "avatar", "text in quotes"); r.adult = Equals(Typed<bool>(o, "adult_confirmed", "true or false, without quotes"), true); r.save = Equals(Typed<bool>(o, "save_scene", "true or false"), true); r.saveAnyway = Equals(Typed<bool>(o, "save_with_missing_parts", "true or false"), true);
            r.finishedFolder = (string)Typed<string>(o, "finished_folder", "text in quotes");
            var recipe = (JsonObject)Typed<JsonObject>(o, "recipe", "an object in { }"); var options = (JsonObject)Typed<JsonObject>(o, "options", "an object in { }"); r.hasRecipe = recipe != null; r.hasOptions = options != null;
            var link = (string)Typed<string>(o, "share_link", "text in quotes");
            if (link != null)
            {
                if (recipe != null) throw new Problem("share_conflict");
                r.share = ShareLink.Read(link);
                r.hasRecipe = true;
                foreach (var s in Setting.All)
                    r.values[s.key] = s.group == "recipe" ? r.share.Value(s) : null;
            }
            if (recipe != null)
            {
                Keys(recipe, new[] { "recipe" }.Concat(Setting.All.Where(s => s.group == "recipe").Select(s => s.key)).ToArray()); var v = Typed<double>(recipe, "recipe", "the number 1"); if (v != null && (double)v != 1) throw new Problem("recipe_newer");
                r.Take(recipe, "recipe"); var missing = Setting.All.Where(s => s.required && recipe[s.key] == null).Select(s => s.key).ToArray(); if (missing.Length > 0) throw new Problem("recipe_incomplete", missing);
            }
            string buttKey = o.Has("butt") ? "butt" : "hips";
            r.hasButt = o.Has(buttKey);
            r.butt = ButtSettings.Read((JsonObject)Typed<JsonObject>(o, buttKey, "an object in { } or null"));
            if (r.hasButt) foreach (var s in Setting.All) if (s.group == "recipe" ? !r.hasRecipe : !r.hasOptions) r.values[s.key] = null;
            if (options != null) { Keys(options, Setting.All.Where(s => s.group == "options").Select(s => s.key).ToArray()); r.Take(options, "options"); }
            return r;
        }

        void Take(JsonObject o, string group) { foreach (var s in Setting.All.Where(x => x.group == group)) { var v = s.Parse(o[s.key]); if (v != null) values[s.key] = v; } }
        static object Typed<T>(JsonObject o, string key, string expected) { var v = o[key]; if (v == null || v is T) return v; throw new Problem("wrong_type", new[] { key }, expected); }
        static void Keys(JsonObject o, string[] known) { var bad = o.Keys.Where(k => !known.Contains(k)).ToArray(); if (bad.Length > 0) throw new Problem("unknown_key", bad, string.Join(", ", known)); }

        /// <summary>The settings in the same shape as the input, so an answer can be sent back as the next question.</summary>
        public static JsonObject Group(string group, Func<Setting, object> value) { var o = new JsonObject(); if (group == "recipe") o.Add("recipe", 1); foreach (var s in Setting.All.Where(x => x.group == group)) o.Add(s.key, value(s)); return o; }
        public static JsonObject Settings(Func<Setting, object> value) { return new JsonObject { { "recipe", Group("recipe", value) }, { "options", Group("options", value) } }; }
    }

    /// <summary>Names objects by their path. Objects with the same name next to each other get [2], [3] and so on, so every path fits exactly one object.</summary>
    internal static class Names
    {
        public static string Path(Transform t, Transform root)
        {
            if (!t) return ""; if (root && t != root && !t.IsChildOf(root)) return "(outside) " + t.name;
            var parts = new List<string>(); for (; t && t != root; t = t.parent) parts.Insert(0, t.name + Number(t)); return string.Join("/", parts);
        }
        static string Number(Transform t)
        {
            int n = 0; if (t.parent) { foreach (Transform x in t.parent) { if (x.name == t.name) n++; if (x == t) break; } }
            else if (t.gameObject.scene.IsValid()) foreach (var x in t.gameObject.scene.GetRootGameObjects()) { if (x.name == t.name) n++; if (x == t.gameObject) break; }
            return n > 1 ? "[" + n + "]" : "";
        }

        /// <summary>A bone by path or by a name that occurs once. Empty = none, which means automatic.</summary>
        public static Transform Bone(string text, Transform root, string missing = "bone_path_not_found", string several = "bone_path_ambiguous")
        {
            if (string.IsNullOrEmpty(text)) return null; var all = root.GetComponentsInChildren<Transform>(true).Where(t => t != root).ToArray();
            var hit = all.FirstOrDefault(t => Path(t, root) == text); if (hit) return hit;
            var same = all.Where(t => t.name == text).ToArray(); if (same.Length == 1) return same[0];
            if (same.Length > 1) throw new Problem(several, new[] { text }, string.Join(", ", same.Take(6).Select(t => Path(t, root)))); throw new Problem(missing, text);
        }
    }
}
