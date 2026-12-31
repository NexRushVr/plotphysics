using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace NexRush.PlotPhysics
{
    /// <summary>Format 1 settings only. This class never loads a page or changes an avatar.</summary>
    internal sealed class ShareLink
    {
        const string Page = "https://nexrushvr.github.io/plotphysics/";
        const string Prefix = Page + "#";
        const int Limit = 500;
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        static readonly Regex Link = new Regex(@"https?://[^\s<>""']+", RegexOptions.IgnoreCase);
        static readonly Regex Format = new Regex(@"\App=([0-9]+)", RegexOptions.IgnoreCase);
        static readonly Regex Key = new Regex(@"\A[a-z0-9_]{1,30}\z");
        static readonly Regex Number = new Regex(@"\A(?:0|[1-9][0-9]*)(?:\.[0-9]{1,3})?\z");
        static readonly Regex Version = new Regex(@"\A[A-Za-z0-9.+-]{1,40}\z");
        static readonly char[] Punctuation = ".,;:!?)]}>\"'*_".ToCharArray();
        static readonly string[] Required = { "support", "softness", "strength" };
        static IEnumerable<Setting> Recipe => Setting.All.Where(s => s.group == "recipe");

        public readonly JsonObject Values = new JsonObject();
        readonly JsonObject butt = new JsonObject();
        public bool HasButt => butt.Keys.Any();
        public bool HasLegacyButtSupport => butt["support"] is string support && support != "none";

        public ButtSettings Butt(ButtSettings current)
        {
            var settings = (current ?? ButtSettings.Default()).Json();
            if (butt.Has("size") || butt.Has("size_ml"))
            {
                settings["depth_mm"] = 0f;
                settings["size_rough"] = false;
                if (!butt.Has("size_ml")) settings["size_ml"] = 0f;
            }
            foreach (string key in butt.Keys) settings[key] = butt[key];
            return ButtSettings.Read(settings);
        }

        bool ReadButt(string key, string value)
        {
            switch (key)
            {
                case "butt_belly":
                    if (value != "1") throw new Problem("share_value", key);
                    butt.Add("belly", true);
                    return true;
                case "butt_belly_shape":
                    if (value != "flat" && value != "normal" && value != "round")
                        throw new Problem("share_value", key);
                    butt.Add("belly_shape", value);
                    return true;
                case "butt_thighs":
                    if (value != "1") throw new Problem("share_value", key);
                    butt.Add("thighs", true);
                    return true;
                case "butt_size":
                case "butt_support":
                    string word = value.ToLowerInvariant();
                    var names = key == "butt_size" ? new[] { "small", "medium", "large" } : new[] { "none", "leggings", "jeans" };
                    if (!names.Contains(word)) throw new Problem("share_value", key);
                    butt.Add(key.Substring(5), word);
                    return true;
                case "butt_size_ml":
                case "butt_bounce":
                case "butt_softness":
                case "butt_strength":
                    bool dimension = key == "butt_size_ml";
                    if (!Number.IsMatch(value) || !double.TryParse(value, NumberStyles.AllowDecimalPoint, Invariant, out double n)
                        || n < (key == "butt_softness" ? .2 : dimension ? .001 : 0) || n > (dimension ? ButtSettings.MaxVolume : key == "butt_bounce" ? 1 : 5)) throw new Problem("share_value", key);
                    butt.Add(key.Substring(5), n);
                    return true;
                default: return false;
            }
        }
        public string By { get; private set; }
        public Problem Warning { get; private set; }

        public static ShareLink Read(string text)
        {
            var link = TryRead(text);
            if (link == null) throw new Problem("share_invalid");
            return link;
        }

        // Null means the paste may be a recipe in the older JSON format.
        public static ShareLink TryRead(string text)
        {
            text = (text ?? "").Trim();
            if (text.StartsWith("{", StringComparison.Ordinal)) return null;
            string code = text;
            if (!text.StartsWith("pp=", StringComparison.OrdinalIgnoreCase))
            {
                var urls = Link.Matches(text).Cast<Match>().Select(m => m.Value).ToArray();
                var links = urls.Select(Clean).Where(u => u.IndexOf('#') >= 0 &&
                    u.Substring(u.IndexOf('#') + 1).StartsWith("pp=", StringComparison.OrdinalIgnoreCase)).Distinct().ToArray();
                if (links.Length == 0)
                {
                    if (urls.Length != 0) throw new Problem("share_open_first");
                    return null;
                }
                if (links.Length > 1) throw new Problem("share_multiple");
                code = links[0].Substring(links[0].IndexOf('#') + 1);
            }
            code = Clean(code);
            var version = Format.Match(code);
            if (!version.Success) throw new Problem("share_invalid");
            var digits = version.Groups[1].Value.TrimStart('0');
            if (digits.Length == 0) throw new Problem("share_invalid");
            if (digits != "1") throw new Problem("share_newer");
            if (version.Length < code.Length && code[version.Length] != '&' || code.Length > Limit)
                throw new Problem("share_invalid");
            var parts = code.Split('&');

            var answer = new ShareLink();
            var seen = new HashSet<string>(StringComparer.Ordinal) { "pp" };
            var other = new List<string>(); bool hasOther = false;
            foreach (string part in parts.Skip(1))
            {
                int at = part.IndexOf('=');
                if (at < 1) throw new Problem("share_invalid");
                string key = Decode(part.Substring(0, at)).ToLowerInvariant(), value = Decode(part.Substring(at + 1));
                if (key.Any(char.IsWhiteSpace) || key == "") throw new Problem("share_invalid");
                if (key.StartsWith("hips_", StringComparison.Ordinal))
                {
                    string setting = key.Substring(5);
                    switch (setting)
                    {
                        case "belly": case "belly_shape": case "thighs": case "size": case "support":
                        case "size_ml": case "bounce": case "softness": case "strength":
                            key = "butt_" + setting; break;
                    }
                }
                if (!seen.Add(key)) throw new Problem("share_twice", key);
                if (key == "by")
                {
                    if (Version.IsMatch(value)) answer.By = value;
                    continue;
                }
                if (key.StartsWith("utm_", StringComparison.Ordinal) || key == "fbclid" || key == "gclid") continue;
                if (answer.ReadButt(key, value)) continue;
                var s = Recipe.FirstOrDefault(item => item.key == key);
                if (s == null)
                {
                    if (string.IsNullOrEmpty(value) || value.Any(char.IsWhiteSpace)) throw new Problem("share_invalid");
                    hasOther = true;
                    if (Key.IsMatch(key)) other.Add(key);
                    continue;
                }
                if (s.normal is string)
                {
                    value = value.ToLowerInvariant();
                    if (!Presets.Keys.Contains(value)) throw new Problem("share_support", Key.IsMatch(value) ? value : "");
                    answer.Values.Add(key, s.Parse(value));
                }
                else
                {
                    if (!Number.IsMatch(value) || !double.TryParse(value, NumberStyles.AllowDecimalPoint, Invariant, out var number))
                        throw new Problem("share_value", key);
                    try { answer.Values.Add(key, s.Parse(number)); }
                    catch (Problem) { throw new Problem("share_value", key); }
                }
            }
            var missing = Required.Where(k => !seen.Contains(k)).ToArray();
            if (missing.Length > 0) throw new Problem("share_incomplete", missing);
            if (hasOther) answer.Warning = other.Count == 0 ? new Problem("share_unknown_hidden") : new Problem("share_unknown", other.Take(5).ToArray());
            return answer;
        }

        static string Clean(string value) => value.Trim().Replace("&amp;", "&").TrimEnd(Punctuation);
        static string Decode(string value)
        {
            if (Regex.IsMatch(value, @"%(?![0-9a-fA-F]{2})")) throw new Problem("share_invalid");
            return Uri.UnescapeDataString(value);
        }

        public object Value(Setting s)
        {
            if (Values.Has(s.key)) return Values[s.key];
            return s.key == "size_ml" ? null : s.normal;
        }

        public static string Write(Func<Setting, object> value, bool includeSize, ButtSettings butt = null)
        {
            var fields = new List<string> { "pp=1" };
            foreach (var s in Recipe.OrderBy(s => Required.Contains(s.key) ? Array.IndexOf(Required, s.key) : Required.Length))
            {
                if (s.key == "size_ml" && !includeSize) continue;
                var v = value(s);
                if (s.key != "size_ml" && !Required.Contains(s.key) && Equals(v, s.normal)) continue;
                string written;
                if (s.normal is string)
                {
                    written = v is string support && Presets.Keys.Contains(support) ? support : (string)s.normal;
                }
                else
                {
                    var number = Convert.ToDouble(v, Invariant);
                    if (double.IsNaN(number)) number = Convert.ToDouble(s.normal, Invariant);
                    number = Math.Round(Math.Max(s.min, Math.Min(s.max, number)), 3, MidpointRounding.AwayFromZero);
                    written = number.ToString("0.###", Invariant);
                }
                fields.Add(s.key + "=" + written);
            }
            if (butt != null)
            {
                fields.Add("butt_size_ml=" + Math.Max(.001, ButtSettings.Volume(butt.size, butt.sizeMl)).ToString("0.###", Invariant));
                if (butt.thighs) fields.Add("butt_thighs=1");
                if (butt.belly) fields.Add("butt_belly=1");
                if (butt.bellyShape != BellyShape.Normal)
                    fields.Add("butt_belly_shape=" + butt.bellyShape.ToString().ToLowerInvariant());
                fields.Add("butt_softness=" + Math.Round(Math.Max(.2, Math.Min(5, butt.softness)), 3, MidpointRounding.AwayFromZero).ToString("0.###", Invariant));
                fields.Add("butt_bounce=" + butt.bounce.ToString("0.###", Invariant));
                fields.Add("butt_strength=" + Math.Round(Math.Max(0, Math.Min(5, butt.strength)), 3, MidpointRounding.AwayFromZero).ToString("0.###", Invariant));
            }
            fields.Add("by=" + ToolInfo.Version);
            return Prefix + string.Join("&", fields);
        }

        public static string Write(PlotPhysics component, bool includeSize) => Write(s => s.get(component), includeSize, ButtSettings.Effective(component.GetComponent<PlotPhysicsButt>()));
    }
}
