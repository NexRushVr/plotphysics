using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    internal sealed class ButtSettings
    {
        public bool chest = true, dial = true, thighs, belly;
        public BellyShape bellyShape = BellyShape.Normal;
        public ButtSize size = ButtSize.Medium;
        public ButtSupport support;
        public float sizeMl, depthMm;
        public bool sizeRough;
        public float softness = 1, strength = 1, bounce;
        internal static string[] FeelNames => ButtGrid.Feels.Visible.Select(f => f.key).ToArray();
        internal static float AnimeStrength => ButtGrid.Feels.Visible.Single(f => f.profile == "anime").strength;
        public Problem FeelNote { get; private set; }

        public static ButtSettings Default()
        {
            var settings = new ButtSettings();
            settings.Start(ButtGrid.Feels.default_feel);
            return settings;
        }

        public void Start(string feel)
        {
            var table = ButtGrid.Feels;
            var previous = table.aliases.SingleOrDefault(f => f.key == feel);
            string key = previous?.replacement ?? feel;
            var selected = table.Visible.SingleOrDefault(f => f.key == key) ?? table.Visible.Single(f => f.key == table.default_feel);
            softness = selected.softness;
            bounce = selected.bounce;
            strength = selected.strength;
            FeelNote = previous == null ? null : Replacement(previous, selected);
        }

        static Problem Replacement(ButtGrid.Feel old, ButtGrid.Feel now) => new Problem("butt_feel_replaced",
            new[] { SetupText.Get("butt_feel_" + old.key, false) }, now.Label(false))
        {
            aboutJapanese = new[] { SetupText.Get("butt_feel_" + old.key, true) },
            detailJapanese = now.Label(true)
        };

        bool Matches(ButtGrid.Feel f) => Mathf.Approximately(softness, f.softness) &&
            Mathf.Approximately(bounce, f.bounce) && Mathf.Approximately(strength, f.strength);

        public ButtSettings ResolveFeel()
        {
            var table = ButtGrid.Feels;
            var old = table.aliases.SingleOrDefault(Matches);
            if (old != null) Start(old.key);
            else if (Matches(table.previous_dance)) Start(table.previous_dance.replacement);
            return this;
        }

        public int FeelIndex() => Array.FindIndex(ButtGrid.Feels.Visible, Matches);

        public static ButtSettings From(PlotPhysicsButt c) => !c ? null : new ButtSettings
            { chest = c.chest, dial = c.dial, thighs = c.thighs, belly = c.belly, bellyShape = c.bellyShape, size = c.size, sizeMl = c.sizeMl, depthMm = c.depthMm, sizeRough = c.sizeRough, support = c.support, softness = c.softness, bounce = c.bounce, strength = c.strength };

        internal static ButtSettings Effective(PlotPhysicsButt c)
        {
            var settings = From(c);
            return c && c.buttRigRevision < ButtRig.CurrentRevision ? settings.ResolveFeel() : settings;
        }

        public JsonObject Json() => new JsonObject { { "chest", chest }, { "size", Word(size) }, { "support", Supports[(int)support] },
            { "size_ml", sizeMl }, { "depth_mm", depthMm }, { "size_rough", sizeRough }, { "softness", softness }, { "bounce", bounce }, { "strength", strength }, { "dial", dial }, { "thighs", thighs }, { "belly", belly }, { "belly_shape", bellyShape.ToString().ToLowerInvariant() } };

        public string Draft()
        {
            var values = Json();
            values.Add("feel", ButtGrid.Feels.default_feel); // The explicit numbers describe the draft, including custom values.
            return values.ToString();
        }

        static readonly float[] Depths = { 44, 62, 74 };
        internal const float MaxDimension = 300;
        internal const float MaxVolume = 10000;
        internal static float Depth(ButtSize size, float ml, float measured) => measured > 0 ? measured
            : ml > 0 ? ButtGrid.Reference(ml, true) : Depths[(int)size];
        internal static float Volume(ButtSize size, float ml) => ml > 0 ? ml : ButtGrid.Reference(Depths[(int)size], false);
        static readonly string[] Supports = { "none", "leggings", "jeans" };
        static string Word(ButtSize size) => size.ToString().ToLowerInvariant();
        public static ButtSettings Read(JsonObject o)
        {
            if (o == null) return null;
            var other = o.Keys.Except(new[] { "chest", "size", "support", "softness", "strength", "dial", "size_ml", "depth_mm", "size_rough", "thighs", "belly", "belly_shape", "bounce", "feel" }).ToArray();
            if (other.Length != 0) throw new Problem("unknown_key", other, "chest, size, size_ml, depth_mm, size_rough, support, softness, strength, dial, thighs, belly, belly_shape, bounce, feel");
            T Value<T>(string key, T fallback, string type)
            {
                if (!o.Has(key)) return fallback;
                if (o[key] is T value) return value;
                throw new Problem("wrong_type", new[] { "butt." + key }, type);
            }
            var size = Array.FindIndex((ButtSize[])Enum.GetValues(typeof(ButtSize)), v => Word(v) == Value("size", "medium", "a size"));
            string bellyWord = Value("belly_shape", "normal", "flat, normal or round");
            if (!Enum.TryParse(bellyWord, true, out BellyShape bellyShape) ||
                !string.Equals(bellyShape.ToString(), bellyWord, StringComparison.OrdinalIgnoreCase))
                throw Problem.With("value_out_of_range", "Belly shape");
            var support = Array.IndexOf(Supports, Value("support", "none", "a support"));
            float Number(string key, float fallback = 1)
            {
                if (!o.Has(key)) return fallback;
                if (o[key] is float saved) return saved;
                return (float)Value(key, 1.0, "a number");
            }
            string feel = Value("feel", ButtGrid.Feels.default_feel, string.Join(", ", FeelNames));
            if (!FeelNames.Contains(feel) && !ButtGrid.Feels.aliases.Any(f => f.key == feel)) throw Problem.With("value_out_of_range", "Feel");
            var starting = new ButtSettings();
            starting.Start(feel);
            float softness = Number("softness", starting.softness);
            float strength = Number("strength", starting.strength);
            float bounce = Number("bounce", starting.bounce);
            float depth = Number("depth_mm", 0), ml = Number("size_ml", 0);
            if (size < 0 || support < 0 || !(ml >= 0 && ml <= MaxVolume) || !(depth >= 0 && depth <= MaxDimension) || !(softness >= .2f && softness <= 5) || !(strength >= 0 && strength <= 5) || !(bounce >= 0 && bounce <= 1))
                throw new Problem("value_out_of_range", new[] { "butt" }, "small to large, none to jeans, softness 0.2 to 5, strength 0 to 5");
            var next = new ButtSettings { chest = Value("chest", true, "true or false"), dial = Value("dial", true, "true or false"), thighs = Value("thighs", false, "true or false"),
                belly = Value("belly", false, "true or false"), bellyShape = bellyShape,
                size = (ButtSize)size, sizeMl = ml, depthMm = depth, sizeRough = Value("size_rough", false, "true or false"), support = (ButtSupport)support, softness = softness, bounce = bounce, strength = strength, FeelNote = starting.FeelNote };
            return o.Has("feel") ? next : next.ResolveFeel();
        }

        public static void Write(GameObject target, ButtSettings next, bool undo)
        {
            var current = target.GetComponent<PlotPhysicsButt>();
            if (next == null)
            {
                if (current && undo) Undo.DestroyObjectImmediate(current);
                else if (current) UnityEngine.Object.DestroyImmediate(current);
                return;
            }
            if (!current) current = undo ? Undo.AddComponent<PlotPhysicsButt>(target) : target.AddComponent<PlotPhysicsButt>();
            else if (undo) Undo.RecordObject(current, "Set up butt");
            current.levelRig = true;
            current.buttRigRevision = ButtRig.CurrentRevision;
            current.chest = next.chest;
            current.size = next.size;
            current.sizeMl = next.sizeMl;
            current.depthMm = next.depthMm;
            current.sizeRough = next.sizeRough;
            current.support = ButtSupport.NothingTight;
            current.softness = next.softness;
            current.bounce = next.bounce;
            current.strength = next.strength;
            current.dial = next.dial;
            current.thighs = next.thighs;
            current.belly = next.belly;
            current.bellyShape = next.bellyShape;
            if (undo) { EditorUtility.SetDirty(current); PrefabUtility.RecordPrefabInstancePropertyModifications(current); }
        }
    }
}
