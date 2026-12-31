using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace BuildGuide
{
    /// <summary>Live prices: what is read, what is thrown away, how a price is said, and the easier search. With a made-up page.</summary>
    static class PricesTest
    {
        static int checks, wrong; static void Is(object have, object want, string what) { checks++; if (!Equals(have, want)) { wrong++; Console.WriteLine("WRONG " + what + ": " + have + " instead of " + want); } }
        static byte[] page; static int version; static bool down;
        static byte[] Get(string address, int most, ref string tag) { if (down) throw new System.Net.WebException("no internet"); Is(address, "https://raw.githubusercontent.com/me/mine/prices/prices.gz", "address"); string t = "\"" + version + "\""; if (tag == t) return null; tag = t; return page; }
        static byte[] Zip(string s) { MemoryStream m = new MemoryStream(); using (GZipStream z = new GZipStream(m, CompressionMode.Compress)) { byte[] t = Encoding.UTF8.GetBytes(s); z.Write(t, 0, t.Length); } return m.ToArray(); }
        static void Put(string at, string more) { version++; StringBuilder b = new StringBuilder("{\"format\":1,\"at\":\"" + at + "\",\"league\":\"Test\",\"rates\":{\"exalted\":300,\"chaos\":20},\"uniques\":{" + more); for (int i = 0; i < 120; i++) b.Append("\"x" + i + "|y\":[1,5],"); b.Append("\"last|y\":[1,5]},\"things\":{\"boar idol\":0.1,\"stag idol\":0.05}}"); page = Zip(b.ToString()); }
        static Wear Unique(string name, string bas) { Wear w = new Wear(); w.Unique = true; w.Name = name; w.Base = bas; return w; }
        static string Show(double d) { string m, n = Prices.Show(d, out m); return n + " " + m; }
        static string Say(double d, string limit, DateTime clock) { Price p = new Price(); p.Div = d; Tone t; string s = Prices.Verdict(p, limit, clock, out t); return t + "|" + s; }
        static int Main()
        {
            string dir = Path.Combine(Path.GetTempPath(), "prices-test"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Prices.Open(dir); Is(Prices.Any, true, "some are inside the program"); Is(Prices.Of(Unique("Foxshade", "Quilted Vest")) != null, true, "a unique of the build"); Is(Prices.Thing("Uncut Skill Gem (Level 12)") != null, true, "an uncut gem");
            foreach (Build b in Game.Builds()) foreach (Wear w in b.Gear) { if (w.Unique) Is(Prices.Of(w) != null, true, b.Name + ": price of " + w.Name); if (!w.Unique && !w.RuneOnly) Is(Prices.Of(w), null, "a rare thing has no price"); }
            Func<bool> look = delegate { return Prices.Look("me/mine", Get); }; DateTime clock = new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc).ToLocalTime(); down = true; DateTime was = Prices.At; Is(look(), false, "no internet"); Is(Prices.At, was, "the old ones stay"); down = false;
            Put("2030-01-01 10:00:00", "\"coward's legacy|mail belt\":[0.5,900],\"agnar|a\":[2,3],\"agnar|b\":[3,30],\"broken|y\":[0,1],\"broken2|y\":\"a\","); Is(look(), true, "newer ones"); Is(look(), false, "nothing new"); Is((clock - Prices.At).TotalHours, 2.0, "their age"); Is(Prices.Of(Unique("Coward’s Legacy", "Mail Belt")).Div, 0.5, "other apostrophe"); Is(Prices.Of(Unique("Agnar", "B")).Div, 3.0, "by its base"); Is(Prices.Of(Unique("Agnar", "")).Div, 2.0, "without a base: the cheapest"); Is(Prices.Of(Unique("Agnar", "A")).Few, true, "few for sale"); Is(Prices.Of(Unique("Broken", "Y")), null, "no price"); Is(Prices.Of(Unique("Nobody", "Y")), null, "unknown");
            Wear r = new Wear(); r.RuneOnly = true; r.Runes.Add("Boar Idol"); r.Runes.Add("Stag Idol"); Is(Math.Round(Prices.Of(r).Div, 3), 0.15, "two runes"); r.Runes.Add("Nothing"); Is(Prices.Of(r), null, "one without a price"); Prices.Open(dir); Is(Prices.League, "Test", "there after a restart");
            foreach (byte[] b in new byte[][] { new byte[0], new byte[] { 1, 2, 3 }, Zip("{}"), Zip("[]"), Zip("{\"format\":2}"), Zip("{\"format\":1,\"at\":\"2031-01-01 10:00:00\",\"rates\":{\"exalted\":0,\"chaos\":1}}") }) { version++; page = b; Is(look(), false, "broken"); Is(Prices.League, "Test", "stays"); } Put("2029-12-31 10:00:00", ""); Is(look(), false, "an older copy");
            Is(Show(2.71), "2.7 divine", "divine"); Is(Show(1234.5), "1,235 divine", "a lot"); Is(Show(0.5), "10 chaos", "chaos"); Is(Show(0.08), "1.6 chaos", "little chaos"); Is(Show(0.01), "3 exalted", "exalted"); Is(Show(0.0001), "under 1 exalted", "nearly nothing");
            Is(Math.Round(Prices.Pays("up to 10 chaos"), 3), 0.5, "limit in chaos"); Is(Prices.Pays("about 5 div"), 5.0, "limit in divine"); Is(Math.Round(Prices.Pays("up to 3 exalted each"), 3), 0.01, "limit in exalted"); Is(Prices.Pays("a few exalted"), 0.0, "no number"); Is(Prices.Pays(""), 0.0, "no limit");
            Is(Say(0.5, "up to 10 chaos", clock), "Good|Good price. Our limit is 10 chaos", "at the limit"); Is(Say(0.2, "up to 10 chaos", clock), "Good|Cheap right now. Our limit is 10 chaos", "cheap"); Is(Say(1, "up to 10 chaos", clock), "Warning|Expensive right now. We said 10 chaos", "expensive"); Is(Say(0.6, "up to 10 chaos", clock), "Info|A bit more than we said: 10 chaos", "a bit more"); Is(Say(1, "up to 10 chaos", clock.AddDays(9)), "Info|Our limit is 10 chaos", "old prices judge nothing"); Is(Say(1, "a few exalted", clock), "Info|", "no limit");
            int n = 0; foreach (Build b in Game.Builds()) foreach (Wear w in b.Gear)
            {
                if (w.Unique || w.Search.Length == 0) continue; string easy = Prices.Easy(w.Search, 50); if (w.Stats.Count == 0) continue; if (easy.Length == 0) { Is(w.Stats.Count < 2, true, "no easier one: " + w.Name); continue; } n++; object q = Open(easy), old = Open(w.Search); int f = 0, g = 0; foreach (object s in Json.List(q, "stats")) f += Json.Str(s, "type") == "count" ? 1 : Json.List(s, "filters").Count; foreach (object s in Json.List(old, "stats")) g += Json.Str(s, "type") == "count" ? 1 : Json.List(s, "filters").Count;
                Is(f <= 2 && f >= 1 && f <= g, true, "one or two stats: " + w.Name); Is(Json.Num(Json.Map(Json.Map(Json.Map(Json.Map(q, "filters"), "req_filters"), "filters"), "lvl"), "max"), 50.0, "wearable: " + w.Name); Is(Json.Write(q).Contains("\"price\""), false, "no price limit"); Is(easy.Substring(0, easy.LastIndexOf('/')), w.Search.Substring(0, w.Search.LastIndexOf('/')), "same league"); Is(Json.Str(q, "status"), Json.Str(old, "status"), "same status"); if (n == 1) Console.WriteLine(Json.Write(old).Replace("\n", "").Replace("  ", "") + "\n -> " + Json.Write(q).Replace("\n", "").Replace("  ", ""));
            }
            Is(n > 30, true, "easier searches: " + n); Is(Prices.Easy("https://x/abc", 5), "", "a link that can't be read"); Is(Prices.Easy("", 5), "", "no link"); Console.WriteLine(wrong == 0 ? "OK, " + checks + " checks" : wrong + " wrong of " + checks); Directory.Delete(dir, true); return wrong == 0 ? 0 : 1;
        }
        static object Open(string link) { string s = link.Substring(link.LastIndexOf('/') + 1).Replace('-', '+').Replace('_', '/'); s += new string('=', (4 - s.Length % 4) % 4); using (GZipStream z = new GZipStream(new MemoryStream(Convert.FromBase64String(s)), CompressionMode.Decompress)) using (StreamReader r = new StreamReader(z)) return Json.Parse(r.ReadToEnd()); }
    }
}
