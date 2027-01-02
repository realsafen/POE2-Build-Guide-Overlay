using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;

namespace BuildGuide
{
    /// <summary>The report: what goes along, what must never go along, and what happens without a connection. Arguments: an empty folder, and "live" to send one real report.   mcs -main:BuildGuide.ReportTest ... test/ReportTest.cs src/*.cs</summary>
    static class ReportTest
    {
        static int bad, good; static void Is(bool ok, string what) { if (ok) good++; else { bad++; Console.WriteLine("WRONG " + what); } }
        static int Main(string[] a)
        {
            string dir = a[0]; Program.Folder = dir; Func<string, string> c = Report.Cleaner(new string[] { "Zara", "Zara_Two", "Bömbel", "Al" }, "Zara", "Peter Pan");
            Is(c("Zara and zara_two, Bömbel's, Also Al") == "(my character) and (character 2), (character 3)'s, Also (character 4)", "names: " + c("Zara and zara_two, Bömbel's, Also Al"));
            foreach (string s in new string[] { @"game log C:\Program Files (x86)\Steam\steamapps\common\Path of Exile 2\logs\Client.txt", @"file C:\Users\Peter Pan\Documents\x.build | next", "C:\\\\Users\\\\Peter Pan\\\\a.txt", "D:/Users/Peter Pan/a", @"\\server\Peter Pan\a", "mail a.b@c.de" }) { string t = c(s); Is(!t.Contains("Peter") && !t.Contains("Users") && !t.Contains("Steam") && !t.Contains("server") && !t.Contains("@c"), "folder: " + t); } Is(c(@"C:\a\b.build | next").EndsWith("b.build | next"), "the rest stays: " + c(@"C:\a\b.build | next")); Is(c("12:30:01 look tree") == "12:30:01 look tree", "a time is no folder");
            Settings set = new Settings(Path.Combine(dir, "set")); set.Character = "Zara"; set.LogFile = @"C:\Users\Peter Pan\x"; Character me = new Character(); me.Name = "Zara"; me.Class = "Huntress"; me.Level = 46; me.PobFile = "Zara.xml"; me.Points["p1"] = DateTime.Now; Seen seen = new Seen(); seen.NodesSeen = true; seen.Window = "tree"; foreach (Game.Node n in Game.Nodes) seen.Nodes[n.Num] = n.Num % 7 == 0;
            string state = Report.StateOf(me, null, set, seen, DateTime.Now, c); Is(!state.Contains("Zara") && !state.Contains("Peter") && state.Contains("Huntress") && state.Contains("\"taken\""), "state"); Is(Json.Int(Json.Map(Json.Parse(state), "character"), "level") == 46, "the state can be read again"); Character again = Character.Read(Json.Write(Json.Map(Json.Parse(state), "character"))); Is(again.Points.ContainsKey("p1") && again.Name == "", "and loaded as a character");
            string log = Path.Combine(dir, "log.txt"); File.WriteAllText(log, new string('x', 90000) + "\nold\n10:00:00.000 character Gone Monk level 12\n10:00:01.000 character Zara Huntress level 4\nlast\n"); string tail = Report.Tail(log, c); Is(tail.EndsWith("last\n") && !tail.Contains("Zara") && tail.Length < 60001, "the end of the diary"); Is(string.Join(",", Report.Named(log).ToArray()) == "Gone,Zara", "names in the diary");
            string e1 = "System.NullReferenceException: x\r\n  at BuildGuide.Guide.Work () [0x00] in a:12\r\n  at BuildGuide.App.Beat () [0x1]", e2 = e1.Replace(":12", ":99").Replace("0x00", "0x77"); Is(Report.CauseOf(e1).Length == 16 && Report.CauseOf(e1) == Report.CauseOf(e2) && Report.CauseOf(e1) != Report.CauseOf(e1.Replace("Work", "Play")), "the same cause"); Is(Report.CauseOf("nothing") == "", "no cause");

            Report.Draft d = new Report.Draft(); d.Text = "Line one\n\"two\" \\ ü"; d.Facts.Put("version", "1.1.17").Put("level", "46"); d.State = state; d.Diary = tail; using (Bitmap b = new Bitmap(3000, 2000)) { Random r = new Random(1); using (Graphics g = Graphics.FromImage(b)) for (int i = 0; i < 40000; i++) using (SolidBrush q = new SolidBrush(Color.FromArgb(r.Next(256), r.Next(256), r.Next(256)))) g.FillRectangle(q, r.Next(3000), r.Next(2000), 20, 20); d.Shot = Report.Png(b); d.Game = Report.Jpeg(b, 1600); } Is(d.Shot.Length <= 880000 && d.Game.Length <= 880000, "pictures are small enough: " + d.Shot.Length + " " + d.Game.Length);
            string[] rows = d.Pack("0123").Split('\n'); Is(rows.Length == 5 && Json.Str(Json.Parse(rows[0]), "text") == d.Text && rows[1].StartsWith("state.json "), "one line for each part: " + rows.Length); Is(d.Pack("0").Length < 2500000, "not too big");

            string where = Path.Combine(dir, "reports"); Report.Open(where); int n2, code = 0; Report.Poster real = Report.Post; List<string> asked = new List<string>(); string say = "{\"number\":12}"; Report.Post = delegate(string to, byte[] body, out string answer) { asked.Add(to); answer = say; if (code == 0) throw new WebException("no net"); return code; };
            Is(Report.Submit(d, out n2) == Report.Went.Waits && Report.Waiting, "no connection: it waits"); code = 502; Is(Report.Again() == 0 && Report.Waiting, "trouble there: it still waits"); code = 429; Is(Report.Again() == 0 && Report.Waiting, "enough for today"); code = 200; Is(Report.Again() == 1 && !Report.Waiting, "later it goes out"); Is(Report.Submit(d, out n2) == Report.Went.Sent && n2 == 12 && !Report.Waiting, "sent at once"); code = 400; Is(Report.Submit(d, out n2) == Report.Went.Refused && !Report.Waiting, "refused: gone"); say = "<html>"; code = 200; Is(Report.Submit(d, out n2) == Report.Went.Waits, "a strange answer is no number");
            foreach (string f in Directory.GetFiles(where, "*.report")) File.Delete(f); say = "{\"fixed\":[5,7,99]}"; asked.Clear(); File.WriteAllLines(Path.Combine(where, "sent.txt"), new string[] { "5 1.0.1 " + DateTime.Now.ToString("yyyy-MM-dd"), "6 1.0.1 " + DateTime.Now.ToString("yyyy-MM-dd"), "7 9.9.9 " + DateTime.Now.ToString("yyyy-MM-dd"), "8 1.0.1 2020-01-01", "rubbish" }); List<int> done = Report.Repaired(); Is(asked.Count == 1 && asked[0].EndsWith("?n=5,6") && done.Count == 1 && done[0] == 5, "asks only for older ones: " + string.Join(";", asked.ToArray())); Report.Repaired(); Is(asked[1].EndsWith("?n=6"), "told once");
            Is(Report.LastCrash() == "", "no crash"); Report.Crashed(new Exception("boom")); Is(Report.LastCrash().Contains("boom"), "a crash is remembered"); Report.CrashTold(); Is(Report.LastCrash() == "", "and told once");
            if (a.Length > 1 && a[1] == "live") { Report.Post = real; d.Text = "Test from Claude: sent by the overlay's own code"; Report.Went w = Report.Submit(d, out n2); Console.WriteLine("real: " + w + " " + n2); Is(w == Report.Went.Sent, "a real one arrives"); }
            Console.WriteLine(good + " right, " + bad + " wrong"); return bad;
        }
    }
}
