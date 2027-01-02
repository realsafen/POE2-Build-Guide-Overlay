using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace BuildGuide
{
    /// <summary>Build fixes and the emergency switch: what is taken, what is thrown away, and what stays when the page can't be reached. With a made-up page instead of GitHub.</summary>
    static class LiveTest
    {
        static int checks, wrong; static void Is(object have, object want, string what) { checks++; if (!Equals(have, want)) { wrong++; Console.WriteLine("WRONG " + what + ": " + have + " instead of " + want); } }
        static readonly Dictionary<string, byte[]> page = new Dictionary<string, byte[]>(); static int asked, version; static bool down;
        static byte[] Get(string address, int most, ref string tag)
        {
            asked++; if (down) throw new System.Net.WebException("no internet"); const string Root = "https://raw.githubusercontent.com/me/mine/live/"; Is(address.StartsWith(Root, StringComparison.Ordinal), true, "address"); byte[] b; if (!page.TryGetValue(address.Substring(Root.Length), out b)) throw new System.Net.WebException("404"); if (b.Length > most) throw new FormatException("too big");
            string mine = "\"" + version + "\""; if (address.EndsWith("live.json", StringComparison.Ordinal)) { if (tag == mine) return null; tag = mine; } return b;
        }
        static string Put(Build b, string note, string from) { return Put(b.Id, Zip(b.Write()), note, from); }
        static byte[] Zip(string s) { MemoryStream m = new MemoryStream(); using (GZipStream z = new GZipStream(m, CompressionMode.Compress)) { byte[] t = Encoding.UTF8.GetBytes(s); z.Write(t, 0, t.Length); } return m.ToArray(); }
        static string Put(string id, byte[] raw, string note, string from) { string sha; using (SHA256 h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(raw)).Replace("-", "").ToLowerInvariant(); page[id + "-" + sha.Substring(0, 12) + ".gz"] = raw; return "{\"id\":\"" + id + "\",\"sha256\":\"" + sha + "\",\"size\":" + raw.Length + ",\"note\":\"" + note + "\",\"from\":\"" + from + "\"}"; }
        static void List(string at, string builds, string off) { version++; page["live.json"] = Encoding.UTF8.GetBytes("{\"format\":1,\"at\":\"" + at + "\",\"builds\":[" + builds + "],\"off\":[" + off + "]}"); }
        /// <summary>The one inside, and a second one that is only there for this test.</summary>
        static List<Build> Two() { List<Build> l = Game.Builds(); Build o = Build.Read(l[0].Write()); o.Id = "other"; o.Name = "Other"; o.BuiltIn = true; l.Insert(0, o); return l; }
        static Build Changed(string id, string name) { Build b = Two().Find(delegate(Build x) { return x.Id == id; }); b.Name = name; return b; }
        static int Main()
        {
            string dir = Path.Combine(Path.GetTempPath(), "live-test"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Live.Open(dir); List<Build> have = Two(); Func<Live.News> look = delegate { return Live.Look("me/mine", have, Get); }; Func<string> names = delegate { return string.Join("|", Live.Over(Two()).ConvertAll<string>(delegate(Build b) { return b.Name; }).ToArray()); }; string usual = names();
            down = true; Is(look(), null, "no internet"); Is(Live.LookedAt, DateTime.MinValue, "not looked"); down = false; Is(look(), null, "no such page");
            // a repaired build
            string own = Put(have[0], "", ""), fix = Put(Changed("monk", "Monk repaired"), "Better gloves.", "1.0.1"); List("2026-12-31 10:00:00", own + "," + fix, ""); Live.News n = look(); Is(n.Builds.Count, 1, "only the one that changed"); Is(n.Builds[0].Name, "Monk repaired", "the repaired one"); Is(n.Builds[0].BuiltIn, true, "counts as one of ours"); Is(n.Notes[0], "Better gloves", "what changed"); have[1] = n.Builds[0]; asked = 0; Is(look(), null, "nothing new"); Is(asked, 1, "one small question when nothing is new"); Is(names().EndsWith("Monk repaired", StringComparison.Ordinal), true, "there after a restart"); Live.Open(dir); Is(names().EndsWith("Monk repaired", StringComparison.Ordinal), true, "there after a restart, from the folder"); down = true; Is(look(), null, "no internet later"); Is(names().EndsWith("Monk repaired", StringComparison.Ordinal), true, "stays without internet"); down = false;
            // things that must not be taken
            Action<string, string, int> bad = delegate(string what, string entry, int files) { version++; List("2026-12-31 11:00:0" + (checks % 10), fix + "," + entry, ""); have = Two(); have[1] = Live.Over(Two())[1]; Live.News r = look(); Is(r == null || r.Builds.Count == 0, true, what); Is(Directory.GetFiles(dir, "*.gz").Length, files, what + ": files"); };
            string s1 = Put(Changed("other", "X"), "", ""); bad("another checksum", s1.Replace("\"sha256\":\"", "\"sha256\":\"0").Replace("\",\"size", "\",\"size").Remove(s1.IndexOf("\"sha256\":\"") + 11 + 63, 1), 1); bad("for a newer version of the program", Put(Changed("other", "X"), "", "9.0"), 1); bad("no build at all", Put("other", Zip("{\"format\":1}"), "", ""), 1); bad("not packed", Put("other", new byte[] { 1, 2, 3 }, "", ""), 1); Build o = Changed("other", "X"); o.Id = "monk"; bad("another build under this name", Put("other", Zip(o.Write()), "", ""), 1); o = Changed("other", "X"); o.Class = "Monk"; bad("another class", Put(o, "", ""), 1); o = Changed("other", "X"); o.Points[5].Node = 999999; bad("a point that doesn't exist", Put(o, "", ""), 1); o = Changed("other", "X"); o.Points.Clear(); bad("no points", Put(o, "", ""), 1); bad("a build nobody has", Put("own-build", Zip(Changed("other", "X").Write()), "", ""), 1); bad("a name with a way out", "{\"id\":\"../x\",\"sha256\":\"" + new string('a', 64) + "\",\"size\":5}", 1);
            // broken once, whole the next time
            Build sh = Changed("other", "Other repaired"); string e2 = Put(sh, "", ""); string key = null; foreach (string k in page.Keys) if (k.StartsWith("other-", StringComparison.Ordinal) && e2.Contains(k.Substring(6, 12))) key = k; byte[] good = page[key]; page[key] = new byte[good.Length]; List("2026-12-31 12:00:00", fix + "," + e2, ""); n = look(); Is(n == null || n.Builds.Count == 0, true, "damaged on the way"); page[key] = good; n = look(); Is(n != null && n.Builds.Count == 1 && n.Builds[0].Name == "Other repaired", true, "tried again");
            // the switch
            string off = "{\"part\":\"tree\",\"to\":\"1.0.2\",\"why\":\"The game changed\"},{\"part\":\"bag\",\"to\":\"1.0.1\"},{\"part\":\"skills\",\"from\":\"1.0.3\"},{\"part\":\"everything\"},{\"part\":\"items\",\"to\":\"soon\"}"; List("2026-12-31 13:00:00", fix, off); n = look(); Is(n.Off.Count, 1, "one part goes off"); Is(Live.Said(n.Off[0]), "Reading the passive tree is switched off for now: The game changed", "what he reads"); Is(Live.Off("tree"), true, "off"); Is(Live.Off("bag") || Live.Off("skills") || Live.Off("items") || Live.Off("look"), false, "the others stay on"); Live.Open(dir); Is(Live.Off("tree"), true, "off after a restart"); down = true; look(); Is(Live.Off("tree"), true, "off without internet"); down = false;
            foreach (string broken in new string[] { "", "<html>", "[]", "{\"format\":2,\"at\":\"2026-12-31 14:00:00\"}", "{\"format\":1}" }) { version++; page["live.json"] = Encoding.UTF8.GetBytes(broken); Is(look(), null, "broken list: " + broken); Is(Live.Off("tree"), true, "stays as it was"); }
            List("2026-12-31 09:00:00", "", ""); Is(look(), null, "an older copy"); Is(Live.Off("tree"), true, "an older copy changes nothing"); List("2026-12-31 15:00:00", fix, ""); n = look(); Is(n.On.Count, 1, "on again"); Is(Live.Off("tree"), false, "on again");
            // taken back
            List("2026-12-31 16:00:00", Put(Changed("monk", Two()[1].Name), "", ""), ""); have = Live.Over(Two()); n = look(); Is(n.Builds.Count, 1, "taken back"); Is(names(), usual, "as it was"); File.WriteAllText(Path.Combine(dir, "live.json"), "rubbish"); Live.Open(dir); Is(names(), usual, "a broken file in the folder");
            // a build in this program's own format, loaded from a file: only for him, but it counts like the one inside
            Build mine = Two()[0]; mine.Id = "my-own"; string file = mine.Write(); Build own2 = Shelf.From(new string[] { file }, new string[] { "x" }); Is(own2.Id + own2.Own + own2.BuiltIn, "my-ownTrueFalse", "his own build"); Is(Build.Read(own2.Write()).Own, true, "and it stays so"); Shelf shelf = new Shelf(Path.Combine(dir, "shelf")); int before = shelf.All.Count; shelf.Keep(own2); Is(new Shelf(Path.Combine(dir, "shelf")).Find("my-own").Own, true, "there again after a restart"); Is(shelf.All.Count, before + 1, "next to the one inside"); Is(shelf.Remove("my-own"), true, "can be removed");
            Is(Shelf.From(new string[] { Game.Builds()[0].Write() }, new string[] { "x" }).Id, "monk-own", "never takes the place of the one inside"); string no = ""; try { Shelf.From(new string[] { file, file }, new string[] { "x", "y" }); } catch (FormatException e) { no = e.Message; } Is(no.Contains("one file at a time"), true, "one at a time");
            Console.WriteLine(wrong == 0 ? "OK, " + checks + " checks" : wrong + " wrong of " + checks); Directory.Delete(dir, true); return wrong == 0 ? 0 : 1;
        }
    }
}
