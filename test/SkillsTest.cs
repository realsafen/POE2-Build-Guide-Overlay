using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;

namespace BuildGuide
{
    /// <summary>
    /// SkillsTest FOLDER [all]: reads the made-up skills windows of test/skillspics.py and compares them with list.txt.
    /// SkillsTest --real SAMPLES [PUBLIC]: his real windows (read off by eye), at their own size and made smaller. Said wrong is an error, "?" and not said are only counted.
    /// </summary>
    static class Program
    {
        public static string Folder = "", Documents = "", PobFolder = ""; public static void Say(string t) { } public static void Log(Exception e) { Console.WriteLine(e); } public static void Try(Action a) { try { a(); } catch (Exception e) { Log(e); } }
        static double Cpu { get { return Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds; } }      // not the clock: other programs run here too
        static int wrong, rows, rowsSeen, levels, levelsRight, levelsQuiet, sets, setsRight, setsQuiet, filled, named, quiet, places, placesRight, placesQuiet; static bool all;
        static void Bad(string f, string t) { wrong++; Console.WriteLine("WRONG " + f + ": " + t); }

        /// <summary>want: name;level;set;five places (o empty, - not open, # covered or cut off, ! a gem that isn't in the program's pictures, otherwise the gem in it). A name "#" means that it can't be read. Set 9: can't be read.</summary>
        static void Row(string f, string want, Seen s, bool folded)
        {
            string[] w = want.Split(';'); if (w[0] == "#") return; rows++; GemHave g = s.Gems.Find(delegate(GemHave x) { return x.Name.Replace('\u2019', '\'') == w[0].Replace('\u2019', '\''); }); if (g == null) { if (all) Console.WriteLine("  not seen " + f + ": " + w[0]); return; } rowsSeen++;
            int level = int.Parse(w[1]), set = int.Parse(w[2]); if (!folded) { levels++; if (g.Level == level) levelsRight++; else if (g.Level == 0) { levelsQuiet++; if (all) Console.WriteLine("  no level " + f + ": " + w[0] + " " + level); } else Bad(f, w[0] + " level " + g.Level + ", should be " + level); } else if (g.Level != 0) Bad(f, "a level in a folded row");
            if (set != 9) { sets++; if (g.Set == set) setsRight++; else if (g.Set == 0) setsQuiet++; else Bad(f, w[0] + " set " + g.Set + ", should be " + set); }
            List<string> gems = new List<string>(); int open = 0, free = 0, covered = 0; for (int i = 3; i < 8; i++) { if (w[i] == "#") covered++; else if (w[i] != "-") { open++; if (w[i] == "o") free++; else gems.Add(w[i]); } }
            places++; if (g.Sockets == open && g.Free == free && g.Whole == (covered == 0)) placesRight++; else if (!g.Whole && g.Sockets <= open && g.Free <= free) { placesQuiet++; if (all) Console.WriteLine("  not whole " + f + ": " + w[0] + " " + g.Sockets + " sockets " + g.Free + " free, should be " + open + " " + free); } else { Bad(f, w[0] + ": " + g.Sockets + " sockets, " + g.Free + " free" + (g.Whole ? ", whole" : "") + ", should be " + open + ", " + free + (covered > 0 ? ", " + covered + " covered" : "")); return; }
            filled += gems.Count; if (g.Supports.Count != gems.Count) { quiet += gems.Count; return; }
            for (int i = 0; i < gems.Count; i++) if (g.Supports[i] == "?") { quiet++; if (all && gems[i] != "!") Console.WriteLine("  ? " + f + ": " + gems[i]); } else if (Array.IndexOf(g.Supports[i].Split('|'), gems[i]) >= 0) named++; else Bad(f, w[0] + ": " + g.Supports[i] + ", should be " + gems[i]);
        }
        static void Sum(string title, List<double> ms) { ms.Sort(); Console.WriteLine(title + ": rows seen " + rowsSeen + " of " + rows + "; levels " + levelsRight + " right, " + levelsQuiet + " not sure of " + levels + "; sets " + setsRight + " right, " + setsQuiet + " not sure of " + sets + "; rows with right sockets " + placesRight + ", not everything seen " + placesQuiet + " of " + places + "; gems " + named + " right, " + quiet + " ? of " + filled + "; " + (ms.Count > 0 ? "time middle " + ms[ms.Count / 2].ToString("0") + " ms, longest " + ms[ms.Count - 1].ToString("0") : "")); rows = rowsSeen = levels = levelsRight = levelsQuiet = sets = setsRight = setsQuiet = filled = named = quiet = places = placesRight = placesQuiet = 0; }

        static int Main(string[] a)
        {
            using (Bitmap b = new Bitmap(800, 600)) Look.Read(b, null); if (a.Length > 1 && a[0] == "--real") return Real(a[1], a.Length > 2 ? a[2] : null); all = a.Length > 1; Dictionary<string, List<double>> ms = new Dictionary<string, List<double>>(); string[] l = File.ReadAllLines(Path.Combine(a[0], "list.txt")); string was = null; bool first = true;
            foreach (string line in l)
            {
                string[] c = line.Split('\t'); if (c.Length < 3) continue; string group = c[0].Substring(0, c[0].LastIndexOf('-')); if (was != null && group != was) Sum(was, ms[was]); was = group; if (!ms.ContainsKey(group)) ms[group] = new List<double>(); Seen s;
                using (Bitmap b = new Bitmap(Path.Combine(a[0], c[0]))) { if (first) Look.Read(b, null); first = false; double w = Cpu; s = Look.Read(b, null); ms[group].Add(Cpu - w); }
                if (s.Window != "skills") { Bad(c[0], "window " + s.Window); continue; } List<string> names = new List<string>(); for (int i = 2; i < c.Length; i++) { Row(c[0], c[i], s, c[1] == "folded"); names.Add(c[i].Split(';')[0].Replace('\u2019', '\'')); }
                foreach (GemHave g in s.Gems) if (!names.Contains(g.Name.Replace('\u2019', '\'')) && !names.Contains("#")) Bad(c[0], g.Name + " isn't there");
            }
            if (was != null) Sum(was, ms[was]); Console.WriteLine(wrong + " wrong"); return wrong == 0 ? 0 : 1;
        }

        static readonly string[] real = {
            "windows2/skills-low.png|Bloodied Blade;2;1;Cadence;Elemental Armament II;Rapid Attacks II;o;-|Charged Slash;2;1;o;o;-;-;-",
            "windows/skills1.png|Raise Shield;20;1;o;o;o;o;o|Summon Squire;20;1;Sunder;Feeding Frenzy I;Elemental Armament II;Aftershock I;o|Kalguuran Standard;20;1;o;o;o;o;o|Transience;18;1;o;o;o;o;-|Cast on Block;18;1;#;#;#;#;#",
            "windows/skills2.png|Cast on Block;18;1;Frost Bomb;Elemental Weakness;Potent Exposure;Magnified Area II;-|Holyflame Link;0;1;Fire Mastery;Efficiency II;Rapid Casting II;o;-|War Banner;18;1;Prolonged Duration II;Magnified Area II;Daresso's Passion;-;-|Overwhelming Presence;18;1;o;o;-;-;-|Magma Barrier;0;1;#;#;#;#;#",
            "windows/skills3.png|Whispers of the Damned;18;1;Raging Cry;o;-;-;-|Blasphemy;19;1;Elemental Weakness;o;-;-;-",
            "windows2/skills-low-collapsed.png|Bloodied Blade;0;1;Cadence;Elemental Armament II;Rapid Attacks II;o;-|Charged Slash;0;1;o;o;-;-;-" };
        const string open = "|Virtuous Barrier;17;1;o;o;o;o;-|Spellslinger;0;1;Frost Bomb;Spell Cascade;Cooldown Recovery II;Short Fuse I;Powered by Verisium|Spark;0;1;Vilenta's Propulsion;Mobility;Zenith I;Efficiency II;Considered Casting|Mana Remnants;0;1;Harmonic Remnants II;Remnant Potency;-;-;-|Orb of Storms;0;1;#;#;#;#;#";
        static int Real(string folder, string other)
        {
            all = true; foreach (int h in new int[] { 1440, 1080, 1200, 1600, 2160, 768 })
            {
                List<double> ms = new List<double>(); List<string> l = new List<string>(real); if (other != null) l.Add(other + open); foreach (string x in l)
                {
                    string[] c = x.Split('|'); using (Bitmap b = new Bitmap(Path.IsPathRooted(c[0]) ? c[0] : Path.Combine(folder, c[0]))) using (Bitmap d = h == b.Height ? (Bitmap)b.Clone() : new Bitmap(b, new Size(b.Width * h / b.Height, h))) { double w = Cpu; Seen s = Look.Read(d, null); ms.Add(Cpu - w); if (s.Window != "skills") { Bad(c[0], "window " + s.Window + " " + s.Why); continue; } for (int i = 1; i < c.Length; i++) Row(Path.GetFileName(c[0]), c[i], s, c[0].Contains("collapsed")); }
                }
                Sum("real, " + h + " high", ms);
            }
            Console.WriteLine(wrong + " wrong"); return wrong == 0 ? 0 : 1;
        }
    }
}
