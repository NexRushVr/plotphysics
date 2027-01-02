using System;
using System.Collections.Generic;
using System.Linq;

namespace NexRush.PlotPhysics
{
    /// <summary>What "Look for skin" found for one garment in one list. No Unity types, so the rules are checked outside Unity.</summary>
    internal class ClothSeen
    {
        public object mesh; public bool butt, loose, alone; public string note = "", key = "", beside = ""; public int asked;      // loose: or on bones of its own. alone: switched off, so counted on its own      // note: as ClothLook's. key, asked: the choices when it was measured
        public double before, after, innerBefore, innerAfter;      // square centimetres of skin showing and of inner layers coming through, as the window prints them
        public List<object> near = new List<object>(), with = new List<object>();      // the other clothes drawn around it, and those among them that "after" takes to follow too
    }

    internal static class ClothCount
    {
        /// <summary>From half a square centimetre a piece counts as showing skin.</summary>
        public static bool Seen(double cm2) { return cm2 >= .5; }
        /// <summary>Worse by .2 cm² or more, before any rounding.</summary>
        public static bool Worse(double before, double after) { return after - before >= .2 - 1e-9; }
        /// <summary>Loose, or on bones of its own. A quarter on its own bones swings by itself, anywhere. A quarter standing off the skin counts on the Butt only: a loose skirt
        /// swings by itself, while a loose top is carried by the breast.</summary>
        public static bool Loose(double all, double off, double held, bool butt) { return all > 0 && (held >= .25 * all || butt && off >= .25 * all); }
        /// <summary>Square centimetres as printed: one digit under 10.</summary>
        public static string Number(double cm2) { return cm2.ToString(cm2 < 9.95 ? "0.#" : "0"); }
        /// <summary>A garment with a cut body under it, none to show or no readable mesh is not a problem.</summary>
        static bool Counts(ClothSeen e) { return e.note == "" || e.note == "inside" || e.note == "keys" || e.note == "unsound"; }
        /// <summary>Skin showing with the choice as it is now (0 = left as it is).</summary>
        public static double Now(ClothSeen e, int way) { return way == 0 ? e.before : e.after; }
        /// <summary>What "Fix these" touches: left as it is, shows skin, shows at most half of it afterwards, and nothing gets worse. Never loose clothes or clothes
        /// with bones of their own: copying glues them to the body, whatever the numbers say.</summary>
        public static bool Fixable(ClothSeen e, int way) { return way == 0 && !e.loose && e.note == "" && Seen(e.before) && e.after <= e.before / 2 && !Worse(e.innerBefore, e.innerAfter); }
        /// <summary>Whether a row has to be measured again. way: the choice now. key: all choices now. beside: those of the pieces near it (Beside).</summary>
        public static bool Stale(ClothSeen e, int way, string key, string beside = "") { return way != e.asked || way == 0 && beside != e.beside || key != e.key && (way != 0 || Fixable(e, 0)); }
        /// <summary>
        /// A piece the button may set was measured with certain others taken to follow too. The button sets exactly its own list, so each on it is measured again with that
        /// list, until the list stays the same. It only ever gets shorter.
        /// </summary>
        public static void Settle(IList<ClothSeen> all, Func<ClothSeen, int> way, Func<ClothSeen, List<object>, ClothSeen> measure)
        {
            for (bool again = true; again;)
            {
                again = false; var set = all.Where(e => Fixable(e, way(e))).ToList();
                for (int i = 0; i < all.Count; i++)
                {
                    var e = all[i]; if (!set.Contains(e)) continue;
                    var with = set.Where(x => x.butt == e.butt && !Equals(x.mesh, e.mesh) && e.near.Contains(x.mesh)).Select(x => x.mesh).ToList();
                    if (with.Count == e.with.Count && with.All(e.with.Contains)) continue;
                    var n = measure(e, with); n.with = with; all[i] = n; again = true;
                }
            }
        }
        /// <summary>Skipped: the mesh cannot be read. Failed: looking at it went wrong. Neither says anything about its skin.</summary>
        static bool Skipped(ClothSeen e) { return e.note == "shut"; } static bool Failed(ClothSeen e) { return e.note == "failed"; }
        public static int Unchecked(IEnumerable<ClothSeen> all) { return all.Where(e => Skipped(e) || Failed(e)).Select(e => e.mesh).Distinct().Count(); }
        /// <summary>A row's word where it has no number, as a key of ClothText: skipped, failed or clear. "" where the numbers are printed.</summary>
        public static string Word(ClothSeen e, int way) { return Skipped(e) ? "row_skipped" : Failed(e) ? "row_failed" : e.note == "cut" || e.note == "bare" || way == 0 && Counts(e) && !Seen(e.before) ? "row_clear" : ""; }
        /// <summary>In the folded list, where no number is printed, what was not checked still says so.</summary>
        public static string Folded(ClothSeen e) { return Skipped(e) || Failed(e) ? Word(e, 0) : ""; }
        /// <summary>The choices of the pieces near this one.</summary>
        public static string Beside(ClothSeen e, Func<object, int> way) { return string.Join(",", e.near.Select(way)); }
        /// <summary>The ones shown first: those with skin, and those with a choice, so that it can be seen and taken back.</summary>
        public static List<ClothSeen> First(IEnumerable<ClothSeen> all, Func<ClothSeen, int> way) { return all.Where(e => way(e) != 0 || Counts(e) && Seen(e.before)).OrderByDescending(e => e.before).ToList(); }
        /// <summary>Counted in garments, not in list entries: one that is on both lists is one piece. cannot: shows skin, is left as it is, and the button does not help it.</summary>
        public static void Total(IList<ClothSeen> all, Func<ClothSeen, int> way, out int pieces, out int showing, out List<ClothSeen> fix, out List<object> swing, out List<object> cannot)
        {
            pieces = all.Select(e => e.mesh).Distinct().Count(); showing = all.Where(e => Counts(e) && Seen(Now(e, way(e)))).Select(e => e.mesh).Distinct().Count(); fix = all.Where(e => Fixable(e, way(e))).ToList();
            var helped = new HashSet<object>(fix.Select(e => e.mesh)); var left = all.Where(e => way(e) == 0 && Counts(e) && Seen(e.before) && !helped.Contains(e.mesh)).ToList();
            swing = left.Where(e => e.loose).Select(e => e.mesh).Distinct().ToList(); var named = new HashSet<object>(swing); cannot = left.Select(e => e.mesh).Where(m => !named.Contains(m)).Distinct().ToList();
        }
        /// <summary>A word for a moment of the chest's movement, from where the two sides are. x to the body's left, y up, z forward.</summary>
        public static string Direction(double lx, double ly, double lz, double rx, double ry, double rz)
        {
            double x = (lx + rx) / 2, y = (ly + ry) / 2, z = (lz + rz) / 2, apart = (lx - rx) / 2;
            double most = Math.Max(Math.Max(Math.Abs(x), Math.Abs(y)), Math.Max(Math.Abs(z), Math.Abs(apart)));
            if (most <= 0) return "still"; if (most == Math.Abs(y)) return y > 0 ? "up" : "down"; if (most == Math.Abs(z)) return z > 0 ? "fwd" : "bwd"; if (most == Math.Abs(x)) return x > 0 ? "to_left" : "to_right"; return apart > 0 ? "apart" : "together";
        }
    }
}
