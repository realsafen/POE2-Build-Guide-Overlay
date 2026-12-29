using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BuildGuide
{
    /// <summary>A small reader and writer for JSON, so the program needs no extra files. Objects are Dictionary, lists are List, numbers are double.</summary>
    static class Json
    {
        static readonly CultureInfo En = CultureInfo.InvariantCulture;

        // ---- read ----
        /// <summary>Throws FormatException when the text isn't JSON.</summary>
        public static object Parse(string s)
        {
            int i = 0; if (s.Length > 0 && s[0] == '\uFEFF') i = 1; object o = Value(s, ref i, 0); Space(s, ref i); if (i < s.Length) throw Bad(i); return o;
        }
        static FormatException Bad(int i) { return new FormatException("Not valid JSON at position " + i); }
        static void Space(string s, ref int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++; }
        static object Value(string s, ref int i, int deep)
        {
            Space(s, ref i); if (i >= s.Length || deep > 200) throw Bad(i); char c = s[i];
            if (c == '{')
            {
                Dictionary<string, object> d = new Dictionary<string, object>(); i++; Space(s, ref i); if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true) { Space(s, ref i); if (i >= s.Length || s[i] != '"') throw Bad(i); string k = Text(s, ref i); Space(s, ref i); if (i >= s.Length || s[i] != ':') throw Bad(i); i++; d[k] = Value(s, ref i, deep + 1); Space(s, ref i); if (i >= s.Length) throw Bad(i); if (s[i] == ',') { i++; continue; } if (s[i] == '}') { i++; return d; } throw Bad(i); }
            }
            if (c == '[')
            {
                List<object> l = new List<object>(); i++; Space(s, ref i); if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true) { l.Add(Value(s, ref i, deep + 1)); Space(s, ref i); if (i >= s.Length) throw Bad(i); if (s[i] == ',') { i++; continue; } if (s[i] == ']') { i++; return l; } throw Bad(i); }
            }
            if (c == '"') return Text(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; } if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; } if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int a = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++; double v; if (i == a || !double.TryParse(s.Substring(a, i - a), NumberStyles.Float, En, out v)) throw Bad(a); return v;
        }
        static string Text(string s, ref int i)
        {
            StringBuilder b = new StringBuilder(); i++;
            while (i < s.Length)
            {
                char c = s[i++]; if (c == '"') return b.ToString(); if (c != '\\') { b.Append(c); continue; } if (i >= s.Length) break; c = s[i++];
                switch (c)
                {
                    case 'n': b.Append('\n'); break; case 't': b.Append('\t'); break; case 'r': b.Append('\r'); break; case 'b': b.Append('\b'); break; case 'f': b.Append('\f'); break;
                    case 'u': int u; if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, En, out u)) throw Bad(i); b.Append((char)u); i += 4; break;
                    default: b.Append(c); break;
                }
            }
            throw Bad(i);
        }

        // ---- write ----
        public static string Write(object o) { StringBuilder b = new StringBuilder(); Put(b, o, 0); return b.ToString(); }
        static void Put(StringBuilder b, object o, int deep)
        {
            if (o == null) { b.Append("null"); return; } string s = o as string; if (s != null) { Quote(b, s); return; } if (o is bool) { b.Append((bool)o ? "true" : "false"); return; }
            IDictionary<string, object> d = o as IDictionary<string, object>;
            if (d != null) { if (d.Count == 0) { b.Append("{}"); return; } b.Append('{'); bool first = true; foreach (KeyValuePair<string, object> p in d) { if (!first) b.Append(','); first = false; Line(b, deep + 1); Quote(b, p.Key); b.Append(": "); Put(b, p.Value, deep + 1); } Line(b, deep); b.Append('}'); return; }
            System.Collections.IEnumerable l = o as System.Collections.IEnumerable;
            if (l != null) { b.Append('['); bool first = true, big = false; foreach (object x in l) { if (!first) b.Append(big ? "," : ", "); if (x is IDictionary<string, object>) { big = true; Line(b, deep + 1); } first = false; Put(b, x, deep + 1); } if (big) Line(b, deep); b.Append(']'); return; }
            b.Append(Convert.ToDouble(o, En).ToString("0.######", En));
        }
        static void Line(StringBuilder b, int deep) { b.Append('\n'); b.Append(' ', deep); }
        static void Quote(StringBuilder b, string s)
        {
            b.Append('"'); foreach (char c in s) { if (c == '"' || c == '\\') { b.Append('\\'); b.Append(c); } else if (c == '\n') b.Append("\\n"); else if (c == '\r') b.Append("\\r"); else if (c == '\t') b.Append("\\t"); else if (c < 32) b.Append("\\u" + ((int)c).ToString("x4")); else b.Append(c); } b.Append('"');
        }

        // ---- take things out without surprises: a missing or wrong entry gives the empty value, never an error ----
        static readonly List<object> None = new List<object>();
        public static Dictionary<string, object> Map(object o) { return o as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        public static List<object> List(object o) { return o as List<object> ?? None; }
        static object At(object map, string key) { Dictionary<string, object> d = map as Dictionary<string, object>; object v; return d != null && d.TryGetValue(key, out v) ? v : null; }
        public static bool Has(object map, string key) { return At(map, key) != null; }
        public static Dictionary<string, object> Map(object map, string key) { return Map(At(map, key)); }
        public static List<object> List(object map, string key) { return List(At(map, key)); }
        public static string Str(object map, string key) { object v = At(map, key); return v as string ?? (v is double ? ((double)v).ToString("0.######", En) : ""); }
        public static double Num(object map, string key) { object v = At(map, key); return v is double ? (double)v : 0; }
        public static int Int(object map, string key) { return ToInt(At(map, key)); }
        public static int ToInt(object v) { if (!(v is double)) return 0; double d = (double)v; return d > int.MaxValue || d < int.MinValue || double.IsNaN(d) ? 0 : (int)Math.Round(d); }
        public static bool Yes(object map, string key) { object v = At(map, key); return v is bool && (bool)v; }
        public static DateTime Time(object map, string key) { DateTime t; return DateTime.TryParseExact(Str(map, key), "yyyy-MM-dd HH:mm:ss", En, DateTimeStyles.None, out t) ? t : DateTime.MinValue; }
        public static string Time(DateTime t) { return t == DateTime.MinValue ? "" : t.ToString("yyyy-MM-dd HH:mm:ss", En); }
        public static List<string> Strings(object map, string key) { List<string> r = new List<string>(); foreach (object x in List(map, key)) if (x is string) r.Add((string)x); return r; }
    }

    /// <summary>For writing: entries that are empty are left out, so the files stay short and readable.</summary>
    sealed class Out : Dictionary<string, object>
    {
        public Out Put(string key, string v) { if (!string.IsNullOrEmpty(v)) this[key] = v; return this; }
        public Out Put(string key, double v) { if (v != 0) this[key] = v; return this; }
        public Out Put(string key, bool v) { if (v) this[key] = true; return this; }
        public Out Put(string key, DateTime v) { if (v != DateTime.MinValue) this[key] = Json.Time(v); return this; }
        public Out Put(string key, List<string> v) { if (v != null && v.Count > 0) { List<object> l = new List<object>(); foreach (string s in v) l.Add(s); this[key] = l; } return this; }
        public Out Put(string key, List<object> v) { if (v != null && v.Count > 0) this[key] = v; return this; }
        public Out Put(string key, Out v) { if (v != null && v.Count > 0) this[key] = v; return this; }
    }
}
