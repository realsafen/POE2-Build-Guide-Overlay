using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>A Monk with Way of the Stonefist: while he wears gloves they are "Fists of Stone", and every line on them is another, stronger one. "Adds 27 to 41 Fire damage to Attacks" then reads "Attacks Gain 22% of Damage as Extra Fire Damage".
    /// The market and the builds talk about the first ones, so worn gloves are turned back when their text is read.</summary>
    static class Fists
    {
        const string Base = "Fists of Stone"; const int Point = 39595;
        sealed class Line { public string Text = "", Key = ""; public List<double> Low = new List<double>(), High = new List<double>(); public int Digits; }      // Text: # for every number, Low and High: between what they can be
        static List<Line[][]> pairs; static readonly object gate = new object();         // each: [0] the lines on the market, [1] while he wears them
        static readonly Regex Number = new Regex(@"([+-]?)\((-?[\d.]+)-(-?[\d.]+)\)|([+-]?)(?<![\p{L}\d.,])(\d+(?:\.\d+)?)");

        /// <summary>The build takes the point. Nobody else has to think about any of this.</summary>
        public static bool Fits(Guide g) { return g.StepOf("p:" + Point) != null; }
        /// <summary>He has taken it, or what he wears shows it.</summary>
        public static bool Has(Guide g, Item worn) { Step s = g.StepOf("p:" + Point); return s != null && (worn != null && worn.Now != null || g.StateOf(s) == State.Done); }

        /// <summary>Worn gloves get the lines back that they have on the market. The numbers stand where they stood in their range, so they can be off by a little.</summary>
        public static void Back(Item i) { if (!i.Base.EndsWith(Base, StringComparison.Ordinal)) return; i.Now = i.Mods; i.Mods = Turn(i.Mods, 1); }

        /// <summary>How much extra damage the lines give while he wears them, in percent of his damage.</summary>
        public static double Extra(Item i) { double d = 0; foreach (Mod m in i.Now ?? Turn(i.Mods, 0)) if (m.Key.StartsWith("attack gain #% of damage as extra ", StringComparison.Ordinal)) d += m.Numbers[0]; return d; }

        // from: the side the lines are on now. Two lines that belong together come first: "+1 to Level of all Melee Skills" and "+11% to Quality of all Skills" are one +2
        static List<Mod> Turn(List<Mod> mods, int from)
        {
            Read(); List<Mod> left = new List<Mod>(), done = new List<Mod>(); foreach (Mod m in mods) (m.Own ? left : done).Add(m);
            while (true)
            {
                Line[][] best = null; List<Mod> used = null; double near = 2;      // older items and corrupted ones go beyond the ranges of today
                foreach (Line[][] p in pairs)
                {
                    List<Mod> l = new List<Mod>(); double far = 0; foreach (Line x in p[from]) { Mod m = left.Find(delegate(Mod y) { return y.Key == x.Key && y.Numbers.Count == x.Low.Count && !l.Contains(y); }); if (m == null) { l = null; break; } l.Add(m); far += Far(x, m); }
                    if (l == null) continue; far -= l.Count - 1; if (far < near) { near = far; best = p; used = l; }
                }
                if (best == null) break; double at = 0; int n = 0; for (int i = 0; i < used.Count; i++) for (int k = 0; k < used[i].Numbers.Count; k++) { double a = best[from][i].Low[k], b = best[from][i].High[k]; if (a == b) continue; at += Math.Max(0, Math.Min(1, (used[i].Numbers[k] - a) / (b - a))); n++; }
                foreach (Line x in best[1 - from]) done.Add(new Mod(Filled(x, n > 0 ? at / n : 0.5), used[0].Type)); foreach (Mod m in used) left.Remove(m);
            }
            done.AddRange(left); return done;
        }
        /// <summary>How far the numbers are outside of the range, compared with their size. 0: inside.</summary>
        static double Far(Line x, Mod m) { double d = 0; for (int i = 0; i < x.Low.Count; i++) { double v = m.Numbers[i], off = v < x.Low[i] ? x.Low[i] - v : v > x.High[i] ? v - x.High[i] : 0; d += off / Math.Max(1, Math.Abs(x.High[i])); } return d; }
        static string Filled(Line x, double at)
        {
            int i = 0; return Regex.Replace(x.Text, "#", delegate(Match m) { double v = x.Low[i] + at * (x.High[i] - x.Low[i]); i++; return Math.Round(v, x.Digits).ToString("0.##", CultureInfo.InvariantCulture); });
        }
        static void Read()
        {
            lock (gate)
            {
                if (pairs != null) return; List<Line[][]> l = new List<Line[][]>(); foreach (object x in Json.List(Json.Parse(Game.Text("gloves")))) { List<object> two = Json.List(x); l.Add(new Line[][] { Side(two[0]), Side(two[1]) }); } pairs = l;
            }
        }
        static Line[] Side(object o)
        {
            List<Line> l = new List<Line>(); foreach (object s in Json.List(o))
            {
                Line x = new Line(); List<double> none; x.Text = Number.Replace((string)s, delegate(Match m) { bool two = m.Groups[2].Success; string a = m.Groups[two ? 2 : 5].Value, b = m.Groups[two ? 3 : 5].Value; x.Low.Add(ItemText.Num(a)); x.High.Add(ItemText.Num(b)); foreach (string n in new string[] { a, b }) if (n.IndexOf('.') >= 0) x.Digits = Math.Max(x.Digits, n.Length - n.IndexOf('.') - 1); return m.Groups[two ? 1 : 4].Value + "#"; }); x.Key = Mod.KeyOf(x.Text, out none); l.Add(x);
            }
            return l.ToArray();
        }
    }
}
