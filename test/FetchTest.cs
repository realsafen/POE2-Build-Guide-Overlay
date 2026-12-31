using System;
using System.Collections.Generic;
using System.IO;

namespace BuildGuide
{
    /// <summary>Builds from pages that programs may not read: which links count, which files are found, and stages that are pasted one by one. Made-up files in the way Maxroll writes them (its colours for attributes, one file for each stage).</summary>
    static class FetchTest
    {
        static int checks, wrong; static void Is(object have, object want, string what) { checks++; if (!Equals(have, want)) { wrong++; Console.WriteLine("WRONG " + what + ": " + have + " instead of " + want); } }
        static string Page(string s) { string w, p = Fetch.Page(s, out w); return p.Length > 0 ? p : w.Length > 0 ? "no: " + w : "-"; }
        /// <summary>One stage: the points a built-in build has at that level, its skills and a helmet.</summary>
        static string Stage(Build b, int level, string name, string link)
        {
            Dictionary<int, Take> have = new Dictionary<int, Take>(); List<int> order = new List<int>(); foreach (Take t in b.Points) { if (t.Level > level) continue; if (t.Out) { have.Remove(t.Node); order.Remove(t.Node); } else if (!have.ContainsKey(t.Node)) { have[t.Node] = t; order.Add(t.Node); } }
            System.Text.StringBuilder j = new System.Text.StringBuilder("{\"name\":\"" + name + "\",\"author\":\"Maxroll\"," + (link.Length > 0 ? "\"link\":\"" + link + "\"," : "") + "\"ascendancy\":\"" + b.Ascendancy + "\",\"passives\":["); bool first = true;
            foreach (int n in order) { Take t = have[n]; string c = t.Pick == "Strength" ? "<rgb(200, 103, 110)>{+5 to an attribute}" : t.Pick == "Dexterity" ? "<rgb(134, 189, 163)>{+5}" : t.Pick == "Intelligence" ? "<rgb(162, 207, 251)>{+5}" : ""; j.Append(first ? "" : ",").Append("{\"id\":\"" + t.Id + "\"" + (t.Set == 1 || t.Set == 2 ? ",\"weapon_set\":" + t.Set : "") + (c.Length > 0 ? ",\"additional_text\":\"" + c + "\"" : "") + "}"); first = false; }
            j.Append("],\"skills\":["); first = true; foreach (GemPlan g in b.Gems) { if (g.Gem.Length == 0 || g.Level > level || g.Until > 0 && g.Until < level) continue; j.Append(first ? "" : ",").Append("{\"id\":\"" + g.Gem + "\"}"); first = false; } return j.Append("],\"inventory_slots\":[]}").ToString();
        }
        static int Main()
        {
            const string Guide = "https://maxroll.gg/poe2/build-guides/permafrost-bolt-witchhunter-build-guide"; Is(Page(Guide + "#equipment-header"), Guide, "with a place on the page"); Is(Page(" " + Guide + "?a=b \r\n"), Guide, "with a question"); Is(Page("www.maxroll.gg/poe2/pob/abc123"), "https://maxroll.gg/poe2/pob/abc123", "without https"); Is(Page("http://maxroll.gg/poe2/planner/x1y2"), "https://maxroll.gg/poe2/planner/x1y2", "planner");
            Is(Page("https://maxroll.gg/poe/build-guides/x"), "no: That build is for the first Path of Exile", "PoE1"); Is(Page("https://maxroll.gg/d4/build-guides/x"), "no: That page isn’t about Path of Exile 2", "another game"); Is(Page("https://maxroll.gg"), "no: That page isn’t about Path of Exile 2", "front page"); Is(Page("https://maxroll.gg/poe2/tierlists/x"), "no: There is no build on that page. Copy the link of a build guide", "tier list"); Is(Page("https://maxroll.gg/poe2/build-guides"), "no: There is no build on that page. Copy the link of a build guide", "list of guides");
            foreach (string s in new string[] { "", null, "https://evil.example/maxroll.gg/poe2/a/b", "https://maxroll.gg.evil.example/poe2/a/b", "https://a@maxroll.gg/poe2/a/b", "https://maxroll.gg:8080/poe2/a/b", "file:///maxroll.gg/poe2/a/b", "https://maxroll.gg/poe2/a/b\" --x", "eNrtVVtv2jAU", "{\"name\":\"x\"}", "https://pobb.in/abc" }) Is(Page(s), "-", "not a link to it: " + s);

            string dir = Path.Combine(Path.GetTempPath(), "fetch-test"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); Action<string, string> put = delegate(string n, string s) { File.WriteAllText(Path.Combine(dir, n), s); };
            put("old.build", "{}"); File.SetLastWriteTimeUtc(Path.Combine(dir, "old.build"), DateTime.UtcNow.AddDays(-1)); System.Threading.Thread.Sleep(2500); Fetch f = new Fetch(Guide, DateTime.UtcNow, new List<string> { dir, Path.Combine(dir, "nothing") }); Is(f.Look().Count, 0, "nothing new");
            foreach (Build b in Game.Builds())
            {
                foreach (string x in Directory.GetFiles(dir)) File.Delete(x); string[] title = { "Lvl 1-30", "Lvl 31-55", "Endgame" }; int[] at = { 30, 55, 92 }; List<string> all = new List<string>(); for (int i = 2; i >= 0; i--) { string s = Stage(b, at[i], title[i] + " - Test " + b.Class, i == 0 ? "" : ""); all.Insert(0, s); put("stage" + i + ".build", s); if (i == 1) put("stage1 (1).build", s); }
                put("Build Guide Zara.build", all[0]); put("x.build.crdownload", "{"); put("readme.txt", "{"); put("empty.build", ""); List<string> l = f.Look(); Is(l.Count, 4, b.Name + ": files"); string[] names, texts = Fetch.Read(l, out names); Is(texts.Length, 3, b.Name + ": the double one counts once");
                Build r = Shelf.From(texts, names); Is(r.Class, b.Class, b.Name + ": class"); Is(r.Name, "Test " + b.Class, b.Name + ": name"); HashSet<int> have = new HashSet<int>(), want = new HashSet<int>(); int bad = 0; foreach (Take t in r.Points) if (t.Out ? !have.Remove(t.Node) : !have.Add(t.Node)) bad++; foreach (Take t in b.Points) if (t.Level <= 92) { if (t.Out) want.Remove(t.Node); else want.Add(t.Node); } Is(bad, 0, b.Name + ": order of the points"); Is(have.SetEquals(want), true, b.Name + ": the points at the end"); Is(r.Gems.Count > 5, true, b.Name + ": skills");
                int picks = 0, same = 0; Dictionary<int, string> mine = new Dictionary<int, string>(); foreach (Take t in b.Points) if (!t.Out && t.Pick.Length > 0) mine[t.Node] = t.Pick; foreach (Take t in r.Points) { string p; if (t.Out || !mine.TryGetValue(t.Node, out p)) continue; picks++; if (p == t.Pick) same++; } Is(picks > 5 && same >= picks * 0.9, true, b.Name + ": attributes " + same + " of " + picks);
                Is(Shelf.Belong(all[0], all[2]), true, b.Name + ": stages belong together"); Is(Shelf.Belong(all[0], all[0]), false, "the same one twice"); Is(Shelf.Belong(all[0], Stage(b, 40, "Lvl 1-40 - Something else", "")), false, "another build"); Is(Shelf.Belong(Stage(b, 30, "A", Guide), Stage(b, 60, "B", Guide)), true, "same page"); Is(Shelf.Belong(Stage(b, 30, "A - x", Guide), Stage(b, 60, "B - x", Guide + "2")), false, "another page"); Is(Shelf.Belong("eNrt", all[0]), false, "a code"); Is(Shelf.Belong("{", all[0]), false, "half a text");
                Console.WriteLine("  " + r.Name + ": " + r.Points.Count + " points, " + r.Gems.Count + " skills, " + same + " of " + picks + " attributes, notes: " + string.Join(" / ", r.Notes.ToArray()));
            }
            Console.WriteLine(wrong == 0 ? "OK, " + checks + " checks" : wrong + " wrong"); return wrong == 0 ? 0 : 1;
        }
    }
}
