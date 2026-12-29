using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    static class LookTest
    {
        /// <summary>
        /// LookTest PICTURE...: what is seen in them (ALL=1: everything that was measured).
        /// LookTest --check LIST [FOLDER]: compares with look-truth.txt, where everything was read off the pictures by eye. The pictures belong to others, so they aren't part of this folder.
        /// LookTest --closed LIST: pictures without an open window, there must be nothing.
        /// </summary>
        static int Main(string[] a)
        {
            if (a.Length > 1 && a[0] == "--closed") return Closed(File.ReadAllLines(a[1])); if (a.Length > 1 && a[0] == "--check") return Check(File.ReadAllLines(a[1]), a.Length > 2 ? a[2] : ".");
            foreach (string f in a) using (Bitmap b = new Bitmap(f)) { Stopwatch w = Stopwatch.StartNew(); Seen s = Look.Read(b, null); double ms = w.Elapsed.TotalMilliseconds; Console.WriteLine("== " + f + " " + b.Width + "x" + b.Height + " " + ms.ToString("0") + " ms: " + s.Window + " " + s.Why); if (Environment.GetEnvironmentVariable("ALL") != null) Console.Write(Look.Explain(b)); Console.WriteLine("   " + Text(s)); }
            return 0;
        }

        /// <summary>Everything that was read, one name for each value: "Belt" = "Ingenuity", "gem Spark" = "14", "gold" = "4311917", "empty Helmet" = "".</summary>
        static SortedDictionary<string, string> All(Seen s)
        {
            SortedDictionary<string, string> d = new SortedDictionary<string, string>(StringComparer.Ordinal); foreach (KeyValuePair<string, string> p in s.Worn) d[p.Key] = p.Value.Replace('\u2019', '\''); foreach (string e in s.Empty) d["empty " + e] = "";
            foreach (GemHave g in s.Gems) d["gem " + g.Name.Replace('\u2019', '\'')] = g.Level.ToString(); foreach (KeyValuePair<string, double> p in s.Stats) d[p.Key] = p.Value.ToString(CultureInfo.InvariantCulture); return d;
        }
        static string Text(Seen s) { List<string> l = new List<string>(); foreach (KeyValuePair<string, string> p in All(s)) l.Add(p.Value.Length == 0 ? p.Key : p.Key + "=" + p.Value); return string.Join(", ", l.ToArray()); }

        /// <summary>LIST: picture, window ("-": none), what is in it as in All, separated by tabs and semicolons. Said wrong or said without being there is an error, not said is only counted.</summary>
        static int Check(string[] list, string folder)
        {
            int n = 0, right = 0, quiet = 0, wrong = 0, gone = 0; double ms = 0, most = 0; foreach (string line in list)
            {
                string[] c = line.Split('\t'); if (c.Length < 3) continue; string f = Path.Combine(folder, c[0]); if (!File.Exists(f)) { gone++; continue; }
                Dictionary<string, string> want = new Dictionary<string, string>(); foreach (string x in c[2].Split(';')) if (x.Length > 0) { int i = x.IndexOf('='); want[i < 0 ? x : x.Substring(0, i)] = i < 0 ? "" : x.Substring(i + 1); }
                Seen s; using (Bitmap b = new Bitmap(f)) { Stopwatch w = Stopwatch.StartNew(); s = Look.Read(b, null); double t = w.Elapsed.TotalMilliseconds; if (n++ > 0) { ms += t; most = Math.Max(most, t); } } string window = s.Window.Length == 0 ? "-" : s.Window;
                if (window != c[1]) { Console.WriteLine("WRONG " + c[0] + ": window " + window + ", should be " + c[1] + " (" + s.Why + ")"); wrong++; } SortedDictionary<string, string> got = All(s);
                foreach (KeyValuePair<string, string> p in got) { string v; if (want.TryGetValue(p.Key, out v) && v == p.Value) right++; else { wrong++; Console.WriteLine("WRONG " + c[0] + ": " + p.Key + " " + p.Value + ", should be " + (v ?? "nothing")); } }
                foreach (string k in want.Keys) if (!got.ContainsKey(k)) { quiet++; Console.WriteLine("not sure " + c[0] + ": " + k + " " + want[k]); }
            }
            Console.WriteLine(n + " pictures" + (gone > 0 ? " (" + gone + " of the list aren't here)" : "") + ": " + right + " right, " + quiet + " not sure, " + wrong + " wrong, " + (ms / Math.Max(1, n - 1)).ToString("0") + " ms each, at most " + most.ToString("0")); return wrong == 0 && n > 0 ? 0 : 1;
        }

        static int Closed(string[] files)
        {
            int n = 0, bad = 0; Stopwatch w = new Stopwatch(); float[] most = new float[3]; string[] which = { "", "", "" }, names = { "inventory", "skills", "character" };
            foreach (string f in files)
            {
                Bitmap b; try { b = new Bitmap(f); } catch (ArgumentException) { continue; } catch (IOException) { continue; }
                using (b)
                {
                    w.Start(); Seen s = Look.Read(b, null); w.Stop(); n++; if (s.Window != "" || All(s).Count > 0) { bad++; Console.WriteLine("FALSE FIND " + f + ": " + s.Window + " " + Text(s)); }
                    for (int i = 0; i < 3; i++) { Match m = Regex.Match(s.Why, names[i] + @" (\d\.\d+)"); float v = m.Success ? float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0; if (v > most[i]) { most[i] = v; which[i] = Path.GetFileName(f); } }
                }
            }
            Console.Write(n + " pictures without a window, " + bad + " false finds, " + (w.Elapsed.TotalMilliseconds / Math.Max(1, n)).ToString("0") + " ms each. Nearest, 0.85 is needed:"); for (int i = 0; i < 3; i++) Console.Write(" " + names[i] + " " + most[i].ToString("0.00", CultureInfo.InvariantCulture) + " " + which[i]); Console.WriteLine(); return bad == 0 && n > 0 ? 0 : 1;
        }
    }
}
