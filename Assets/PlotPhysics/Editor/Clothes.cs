using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Support that changes with the clothes that are worn. Each linked garment gets a small contact sender, the avatar gets one receiver per support. A sender only
    /// exists while its garment is switched on, so the receivers know what is worn, whatever switches it: a menu, VRCFury, Modular Avatar or another animation.
    /// Every player's game works this out for itself, so it needs no synced parameters.
    /// </summary>
    internal static class Clothes
    {
        public static string Parameter(Support s) { return ToolInfo.Id + "/Worn/" + s; }

        /// <summary>The links that can make a difference. The firmest garment that is on counts, whether it is firmer or softer than the normal setting. One with the same support as the normal setting only matters when it can cover a softer one.</summary>
        public static List<Garment> Used(PlotPhysics s) { var all = s.clothes.Where(c => c != null && c.item).ToList(); return all.Where(c => c.support != s.support || all.Any(x => x.support < s.support)).ToList(); }
        public static Support[] Levels(PlotPhysics s) { return Used(s).Select(c => c.support).Distinct().OrderBy(x => x).ToArray(); }

        public static void Check(PlotPhysics s)
        {
            if (s.light) return;
            foreach (var c in s.clothes) if (c != null && c.item && (!c.item.transform.IsChildOf(s.transform) || c.item == s.gameObject)) throw new BuildError("\"" + c.item.name + "\" in the clothes list is not a garment of this avatar. Pick an object from inside \"" + s.name + "\".", "garment_outside_avatar", c.item.name);
        }

        public static void Wire(PlotPhysics s, Transform hidden, Transform place)
        {
            foreach (var level in Levels(s))
            {
                var g = new GameObject("Worn " + level); g.transform.SetParent(hidden, false); var r = g.AddComponent<VRCContactReceiver>(); Set(r, level, place);
                r.allowSelf = true; r.allowOthers = false; r.localOnly = false; r.receiverType = ContactReceiver.ReceiverType.Constant; r.parameter = Parameter(level);
            }
            foreach (var c in Used(s)) { var g = new GameObject(ToolInfo.Id + " worn"); g.transform.SetParent(c.item.transform, false); Set(g.AddComponent<VRCContactSender>(), c.support, place); }
        }
        // All of them sit at the same hidden place, whatever the garment hangs on.
        static void Set(ContactBase c, Support level, Transform place) { c.rootTransform = place; c.shapeType = ContactBase.ShapeType.Sphere; c.radius = 0.05f; c.collisionTags = new List<string> { Parameter(level) }; }

        static readonly Regex Loose = new Regex("jacket|coat|hoodie|sweater|cardigan|blazer|パーカー|ジャケット|コート|セーター|カーディガン", RegexOptions.IgnoreCase), Sports = new Regex("sport|gym|athlet|compression|binder|shape[ _-]?wear|コンプレッション|補正下着|ナベシャツ", RegexOptions.IgnoreCase),
            // Closed swimsuits hold like a bra. "One-piece" alone is not enough: in Japanese names that is a dress. "Swim" alone can be a bikini.
            Closed = new Regex("swim[ _-]?suit|leotard|one[ _-]?piece.*swim|swim.*one[ _-]?piece|レオタード|競泳|ワンピース.*水着|水着.*ワンピース", RegexOptions.IgnoreCase), Named = new Regex("bikini|ビキニ", RegexOptions.IgnoreCase),
            Bikini = new Regex("swim|水着|body[ _-]?suit|unitard|cat[ _-]?suit|tank|crop|tube[ _-]?top|ボディスーツ|タンクトップ", RegexOptions.IgnoreCase), Bra = new Regex("(^|[^a-z])bra([^a-z]|$)|Bra(?![a-z])|(?i:bralette|corset|bustier|lingerie)|ブラ", RegexOptions.None);
        /// <summary>Garments that cover the breast, with a support guessed from the name. Only ever a guess: the user corrects it. None means that the name says nothing, or that it hangs loose.</summary>
        public static List<Garment> Suggest(Skeleton k) { return k.Covering().Select(r => new Garment { item = r.gameObject, support = Guess(r.name) }).ToList(); }
        public static Support Guess(string name) { return Loose.IsMatch(name) ? Support.None : Sports.IsMatch(name) ? Support.Sports : Named.IsMatch(name) ? Support.Bikini : Closed.IsMatch(name) ? Support.Bra : Bikini.IsMatch(name) ? Support.Bikini : Bra.IsMatch(name) ? Support.Bra : Support.None; }
    }
}
