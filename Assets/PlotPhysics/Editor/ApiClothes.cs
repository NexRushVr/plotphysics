using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>The clothes that change the support, as JSON: [{"item": "Outfit/Sports Top", "support": "sports"}]. How they work is in Clothes.cs.</summary>
    internal static class ApiClothes
    {
        public static JsonObject One(string item, string support, string key = "support") { return new JsonObject { { "item", item }, { key, support } }; }

        public static JsonObject[] Read(PlotPhysics c) { return c.clothes.Where(x => x != null && x.item).Select(x => One(Names.Path(x.item.transform, c.transform), Presets.Keys[(int)x.support])).ToArray(); }

        public static void Write(PlotPhysics c, object v)
        {
            var list = new List<Garment>();
            foreach (var o in (JsonObject[])v)
            {
                var item = Names.Bone((string)o["item"], c.transform, "garment_not_found", "garment_ambiguous").gameObject; if (list.Any(x => x.item == item)) throw new Problem("garment_twice", item.name);
                list.Add(new Garment { item = item, support = (Support)System.Array.IndexOf(Presets.Keys, (string)o["support"]) });
            }
            c.clothes = list;
        }

        public static JsonObject[] Parse(object v)
        {
            var list = v as List<object>; if (list == null) throw new Problem("wrong_type", new[] { "clothes" }, "a list in [ ]");
            return list.Select((x, i) =>
            {
                string at = "clothes[" + i + "]"; var o = x as JsonObject; if (o == null) throw new Problem("wrong_type", new[] { at }, "an object in { } with item and support"); var bad = o.Keys.Where(k => k != "item" && k != "support").ToArray(); if (bad.Length > 0) throw new Problem("unknown_key", bad, "item, support");
                if (!(o["item"] is string) || (string)o["item"] == "") throw new Problem("wrong_type", new[] { at + ".item" }, "the path of an object on the avatar, as text in quotes"); if (!(o["support"] is string)) throw new Problem("wrong_type", new[] { at + ".support" }, "none, bikini, bra or sports, as text in quotes");
                if (System.Array.IndexOf(Presets.Keys, (string)o["support"]) < 0) throw new Problem("support_unknown", (string)o["support"]); return One((string)o["item"], (string)o["support"]);
            }).ToArray();
        }

        /// <summary>Clothes that cover the chest, with a support guessed from their names. A proposal for the person, never applied by itself.</summary>
        public static JsonObject[] OnChest(Trial t) { return Clothes.Suggest(Skeleton.Read(t.component)).Select(x => One(t.Path(x.item.transform), Presets.Keys[(int)x.support], "support_guess")).ToArray(); }
    }
}
