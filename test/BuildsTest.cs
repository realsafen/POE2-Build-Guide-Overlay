using System;
using System.Collections.Generic;
using System.IO;

namespace BuildGuide
{
    /// <summary>All builds from the guide through the program's own reader: every name must be known to the program, and writing and reading again must give the same.</summary>
    static class BuildsTest
    {
        static int bad;
        static void Say(string s) { bad++; Console.WriteLine("  WRONG " + s); }
        static int Main()
        {
            List<Build> l = Game.Builds(); int files = Directory.GetFiles(Path.Combine(Environment.GetEnvironmentVariable("BUILDGUIDE_DATA") ?? "data", "../builds"), "*.json").Length; if (l.Count != files || files < 3) Say("builds in the program: " + l.Count + ", files: " + files);
            foreach (Build b in l)
            {
                string file = Path.Combine(Path.Combine(Environment.GetEnvironmentVariable("BUILDGUIDE_DATA") ?? "data", "../builds"), b.Id + ".json");
                if (Build.Read(File.ReadAllText(file)).Write() != b.Write()) Say("the packed copy differs from " + file); if (Build.Read(b.Write()).Write() != b.Write()) Say("write and read gives something else");
                if (Game.ClassOf(b.Class) == null || Game.AscendancyName(b.Ascendancy) == b.Ascendancy) Say("class " + b.Class + " " + b.Ascendancy);
                foreach (Take t in b.Points) { Game.Node n = Game.NodeOf(t.Node); if (n == null || Game.NodeOf(t.Id) != n) Say("point " + t.Node + " " + t.Id); else if (n.Type == 6 && !t.Out && t.Pick.Length == 0) Say("no pick " + t.Node); }
                foreach (Wear w in b.Gear) { if (Array.IndexOf(Slots.All, w.Slot) < 0) Say("slot " + w.Slot); if (w.Base.Length > 0 && Game.Base(w.Base) == null) Say("base " + w.Base); if (w.Unique && !Game.IsUnique(w.Name)) Say("unique " + w.Name); foreach (string r in w.Runes) if (Game.Rune(r) == null) Say("rune " + r); }
                foreach (GemPlan g in b.Gems) { if (Game.Gem(g.Name) == null || Game.Gem(g.Gem) == null || Game.Gem(g.Gem).Name != Game.Gem(g.Name).Name) Say("gem " + g.Name); foreach (string s in g.Supports) if (Game.Gem(s) == null || Game.Gem(s).Type != "support") Say("support " + s); }
                foreach (Step s in b.Steps) foreach (string a in s.Area.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (Game.AreaOf(a) == null) Say("area " + a);
                foreach (Target t in b.Targets) foreach (string k in t.Min.Keys) if (Array.IndexOf(Sheet.All, k) < 0) Say("target " + k);
                if (b.Respec == null || b.Respec.Needs.Count == 0) Say("no respec");
                foreach (FilterTip f in b.Filters) if (f.Name.Length == 0 || f.By.Length == 0 || !f.Link.StartsWith("https://", StringComparison.Ordinal) || f.Note.Length > 90 || f.From < 1 || f.From > 100) Say("loot filter " + f.Name + " " + f.Link);
                Console.WriteLine("{0}: {1} points, {2} items, {3} gems, {4} steps, {5} targets, {6} plays, {7} needs, {8} notes, {9} loot filters", b.Name, b.Points.Count, b.Gear.Count, b.Gems.Count, b.Steps.Count, b.Targets.Count, b.Plays.Count, b.Respec.Needs.Count, b.Notes.Count, b.Filters.Count);
            }
            Console.WriteLine(bad == 0 ? "OK" : bad + " wrong"); return bad == 0 ? 0 : 1;
        }
    }
}
