using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NexRush.PlotPhysics
{
    /// <summary>A JSON object that keeps the order of its keys. Unity's own JSON reader cannot tell a missing key from a zero, and ignores typing errors.</summary>
    internal class JsonObject : IEnumerable
    {
        readonly List<string> keys = new List<string>(); readonly Dictionary<string, object> values = new Dictionary<string, object>();
        public void Add(string key, object value) { values.Add(key, value); keys.Add(key); }
        public object this[string key] { get { object v; return values.TryGetValue(key, out v) ? v : null; } set { if (!values.ContainsKey(key)) keys.Add(key); values[key] = value; } }
        public bool Has(string key) { return values.ContainsKey(key); }
        public IEnumerable<string> Keys { get { return keys; } }
        public IEnumerator GetEnumerator() { return keys.GetEnumerator(); }
        public override string ToString() { var sb = new StringBuilder(); Json.Write(sb, this, 0); return sb.ToString(); }
    }

    internal static class Json
    {
        // ---- writing ----
        public static void Write(StringBuilder sb, object v, int depth)
        {
            if (v == null) sb.Append("null");
            else if (v is string) Text(sb, (string)v);
            else if (v is bool) sb.Append((bool)v ? "true" : "false");
            else if (v is float) { var f = (float)v; sb.Append(float.IsNaN(f) || float.IsInfinity(f) ? "null" : f.ToString("R", CultureInfo.InvariantCulture)); }
            else if (v is double) { var f = (double)v; sb.Append(double.IsNaN(f) || double.IsInfinity(f) ? "null" : f.ToString("R", CultureInfo.InvariantCulture)); }
            else if (v is int) sb.Append(((int)v).ToString(CultureInfo.InvariantCulture));
            else if (v is JsonObject) { var o = (JsonObject)v; Block(sb, '{', '}', o.Keys, depth, k => { Text(sb, k); sb.Append(": "); Write(sb, o[k], depth + 1); }); }
            else if (v is IEnumerable) { var items = new List<object>(); foreach (var x in (IEnumerable)v) items.Add(x); Block(sb, '[', ']', items, depth, x => Write(sb, x, depth + 1)); }
            else throw new ArgumentException("cannot write " + v.GetType());
        }

        static void Block<T>(StringBuilder sb, char open, char close, IEnumerable<T> items, int depth, Action<T> one)
        {
            sb.Append(open); bool any = false;
            foreach (var x in items) { sb.Append(any ? ",\n" : "\n").Append(' ', 2 * depth + 2); one(x); any = true; }
            if (any) sb.Append('\n').Append(' ', 2 * depth); sb.Append(close);
        }

        static void Text(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
                if (c == '"' || c == '\\') sb.Append('\\').Append(c); else if (c == '\n') sb.Append("\\n"); else if (c == '\r') sb.Append("\\r"); else if (c == '\t') sb.Append("\\t"); else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
            sb.Append('"');
        }

        // ---- reading ----
        /// <summary>Text to JsonObject, List of object, string, double, bool or null. Throws FormatException with the line of the mistake.</summary>
        public static object Read(string text) { var r = new Reader { s = text }; var v = r.Value(0); r.Space(); if (r.i < text.Length) throw r.Bad("there is more text after the end"); return v; }

        class Reader
        {
            public string s; public int i;
            public FormatException Bad(string what) { int line = 1; for (int n = 0; n < i && n < s.Length; n++) if (s[n] == '\n') line++; return new FormatException("line " + line + ": " + what); }
            public void Space() { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r' || s[i] == '\uFEFF')) i++; }
            char Next() { Space(); if (i >= s.Length) throw Bad("the text ends too early"); return s[i]; }

            public object Value(int depth)
            {
                if (depth > 20) throw Bad("too many levels"); char c = Next();
                if (c == '{')
                {
                    i++; var o = new JsonObject(); if (Next() == '}') { i++; return o; }
                    while (true)
                    {
                        if (Next() != '"') throw Bad("a key in quotes is expected"); string k = String(); if (Next() != ':') throw Bad("a colon is expected after \"" + k + "\""); i++;
                        if (o.Has(k)) throw Bad("\"" + k + "\" is there twice"); o.Add(k, Value(depth + 1)); c = Next(); i++; if (c == '}') return o; if (c != ',') { i--; throw Bad("a comma or } is expected"); }
                    }
                }
                if (c == '[') { i++; var l = new List<object>(); if (Next() == ']') { i++; return l; } while (true) { l.Add(Value(depth + 1)); c = Next(); i++; if (c == ']') return l; if (c != ',') { i--; throw Bad("a comma or ] is expected"); } } }
                if (c == '"') return String();
                int from = i; while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.')) i++;
                string w = s.Substring(from, i - from); if (w == "true") return true; if (w == "false") return false; if (w == "null") return null;
                double d; if (w.Length > 0 && (w[0] == '-' || char.IsDigit(w[0])) && double.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && !double.IsInfinity(d) && !double.IsNaN(d)) return d;
                i = from; throw Bad("\"" + (w.Length > 0 ? w : c.ToString()) + "\" is not a value");
            }

            string String()
            {
                var sb = new StringBuilder(); i++;
                while (true)
                {
                    if (i >= s.Length) throw Bad("a closing quote is missing"); char c = s[i++]; if (c == '"') return sb.ToString(); if (c == '\n') { i--; throw Bad("a closing quote is missing"); } if (c != '\\') { sb.Append(c); continue; }
                    if (i >= s.Length) throw Bad("a closing quote is missing"); c = s[i++]; int n = "\"\\/bfnrt".IndexOf(c);
                    if (n >= 0) sb.Append("\"\\/\b\f\n\r\t"[n]);
                    else { int u; if (c != 'u' || i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out u)) throw Bad("\\" + c + " is not known. Write \\\\ for one backslash"); sb.Append((char)u); i += 4; }
                }
            }
        }
    }
}
