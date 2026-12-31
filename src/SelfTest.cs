using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace BuildGuide
{
    /// <summary>
    /// "Build Guide.exe --selftest result.txt": loads everything that is packed inside the exe, without a window, and writes down how it went. The last line is "OK 1.1.7" when all is well.
    /// GitHub runs it before a release goes out, and the running program runs it before it makes room for a new version. So the argument and the last line must stay as they are.
    /// </summary>
    static class SelfTest
    {
        public const string Fine = "OK ";
        /// <summary>Returns 0 when all is well. HINT: a build names something the program doesn't know. It works, but he should look at it.</summary>
        public static int Run(string file)
        {
            List<string> l = new List<string>(); int bad = 0;
            Action<string, Action> part = delegate(string what, Action a) { try { a(); } catch (Exception e) { bad++; l.Add("WRONG " + what + ": " + (e is FormatException ? e.Message : e.GetType().Name + ", " + e.Message)); } };
            part("name and version", delegate { if (!Updater.IsThis(Assembly.GetExecutingAssembly().Location, Made.Version)) throw new FormatException("the exe doesn't carry the name Build Guide and version " + Made.Version + ", so no program would take it as an update"); });
            part("icon", delegate { using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico")) if (s == null) throw new FormatException("missing"); });
            part("passive tree", delegate { l.Add("points of the passive tree: " + Game.Nodes.Count); if (Game.Nodes.Count < 1000) throw new FormatException("too few points"); });
            part("areas", delegate { if (Game.AreaOf("G1_town") == null) throw new FormatException("The Riverbank's town is missing"); }); part("gems", delegate { if (Game.Gem("Herald of Ice") == null) throw new FormatException("Herald of Ice is missing"); }); part("items", delegate { if (Game.Base("Ruby Ring") == null) throw new FormatException("Ruby Ring is missing"); });
            part("quest items", delegate { if (Quests.Item("Gallows/Act1/CroneDrop") == null) throw new FormatException("the Head of the Winter Wolf is missing"); if (Quests.In("G1_2").Count == 0) throw new FormatException("nothing to do in Clearfell"); }); part("pictures of the game", delegate { int n = Look.Load(); l.Add("pictures to compare with: " + n); if (n < 1000) throw new FormatException("too few pictures"); });
            part("pictures of skills and items", delegate { Pics.Load(); l.Add("pictures of skills and items: " + Pics.Count); if (Pics.Count < 3000) throw new FormatException("too few"); foreach (string k in new string[] { Pics.Gem("Engage"), Pics.Gem("Ice Bite II"), Pics.Item("Foxshade", ""), Pics.Item("", "Ruby Ring"), "cut:support" }) using (System.Drawing.Bitmap b = Pics.Get(k, 40, 40)) if (b == null || b.Width < 10) throw new FormatException("can’t be drawn: " + k); if (Pics.Says("Engage").Length < 20 || Pics.Sign("quest").Length == 0) throw new FormatException("texts or signs are missing"); });
            part("prices", delegate { Prices.Open(""); l.Add("prices of " + Prices.At.ToString("yyyy-MM-dd HH:mm") + ", " + Prices.League); Wear w = new Wear(); w.Unique = true; w.Name = "Foxshade"; w.Base = "Quilted Vest"; Price p = Prices.Of(w); if (p == null || p.Div <= 0 || Prices.Thing("Chaos Orb") == null) throw new FormatException("no prices inside"); });
            string[] names = Assembly.GetExecutingAssembly().GetManifestResourceNames(); int builds = 0;
            foreach (string n in names) if (n.StartsWith("build-", StringComparison.Ordinal) && n.EndsWith(".gz", StringComparison.Ordinal)) { string name = n.Substring(0, n.Length - 3); builds++; part(name.Substring(6) + ".json", delegate { OneBuild(name, l); }); }
            if (builds == 0) { bad++; l.Add("WRONG no build inside"); } foreach (string n in names) if (n.EndsWith(".gz", StringComparison.Ordinal)) { string name = n; part(name, delegate { using (MemoryStream m = Game.Raw(name.Substring(0, name.Length - 3))) if (m.Length < 100) throw new FormatException("nearly empty"); }); }      // all that is packed can be unpacked to its end
            l.Add(bad == 0 ? Fine + Made.Version : bad + " wrong in " + Made.Version); try { if (file.Length > 0) File.WriteAllLines(file, l.ToArray()); } catch (IOException) { return 2; } catch (UnauthorizedAccessException) { return 2; } return bad == 0 ? 0 : 1;
        }
        static void OneBuild(string name, List<string> l) { OneBuild(Build.Read(Game.Text(name)), name.Substring(6), l); }
        /// <summary>Also for builds from the page, before they are taken.</summary>
        public static void OneBuild(Build b, string id, List<string> l)
        {
            string file = id + ".json"; if (b.Points.Count == 0 || b.Name.Length == 0) throw new FormatException("no points or no name"); if (Game.ClassOf(b.Class) == null) throw new FormatException("no such class: " + b.Class);
            Action<string> hint = delegate(string s) { l.Add("HINT " + file + ": " + s); };
            foreach (Take t in b.Points) if (Game.NodeOf(t.Node) == null) hint("no such point " + t.Node + " " + t.Id); foreach (Wear w in b.Gear) { if (Array.IndexOf(Slots.All, w.Slot) < 0) throw new FormatException(w.Id + " has no such slot: " + w.Slot); if (w.Base.Length > 0 && Game.Base(w.Base) == null) hint(w.Id + ": no such base " + w.Base); if (w.Unique && !Game.IsUnique(w.Name)) hint(w.Id + ": no such unique " + w.Name); foreach (string r in w.Runes) if (Game.Rune(r) == null) hint(w.Id + ": no such rune " + r); }
            foreach (GemPlan g in b.Gems) { if (Game.Gem(g.Name) == null) hint("no such gem " + g.Name); if (Pics.Count > 0 && Pics.Gem(g.Name).Length == 0) l.Add("no picture: " + g.Name); foreach (string s in g.Supports) if (Game.Gem(s) == null) hint(g.Name + ": no such support " + s); }
            List<Step> all = Plan.Steps(b); foreach (int level in new int[] { 1, 30, 65, 90 }) { Character c = new Character(); c.Name = "Test"; c.Class = b.Class; c.Mine = true; c.Level = level; Guide g = new Guide(b, c, delegate { return DateTime.Now; }); g.Refresh(); if (level == 1 && g.Current == null) throw new FormatException("nothing to do at level 1"); g.Now(5); g.Next(5); }
            l.Add(file + ": " + b.Name + ", " + b.Points.Count + " points, " + b.Gear.Count + " items, " + b.Gems.Count + " gems, " + all.Count + " steps");
        }
    }

    static partial class Look
    {
        /// <summary>Unpacks everything the pictures of the game are compared with, and says how many pictures that are.</summary>
        public static int Load() { int n = Store.Skills.Length + Art.Gems.Names.Length + Art.Skills.Names.Length; foreach (Things.Kind k in Things.Kinds) n += k.Names.Length; if (Store.Caps == null || Plate.Letters == null) throw new InvalidDataException("a font is missing"); return n; }
    }
}
