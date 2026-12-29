using System; using System.Collections.Generic; using System.IO; using System.Reflection; using System.Text;
namespace BuildGuide
{
    // Settings, saved builds and the text of the diary, without any window.   mcs ... test/AppTest.cs $(ls src/*.cs) and run it with: AppTest <empty folder> <folder with samples/pob> <folder with .build files>
    static class AppTest
    {
        static int bad, all; static void Is(string what, object have, object want) { all++; if (Equals(have, want)) return; bad++; Console.WriteLine("WRONG " + what + ": have " + have + ", want " + want); }
        static string Wrong(string[] t, string[] n) { try { Shelf.From(t, n); return "no complaint"; } catch (FormatException e) { return e.Message; } }
        public static int Run(string[] a)
        {
            Program.Folder = Path.Combine(a[0], "diary"); string dir = Path.Combine(a[0], "set"); Settings s = new Settings(dir); Is("first start, nothing on the disk", File.Exists(Path.Combine(dir, "settings.txt")), false); int fields = 0; Random r = new Random(5);
            // every setting survives
            foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance)) { if (f.IsInitOnly) continue; fields++; if (f.FieldType == typeof(bool)) f.SetValue(s, !(bool)f.GetValue(s)); else if (f.FieldType == typeof(string)) f.SetValue(s, f.Name + "=Zoë C:\\x y;#"); else if (f.FieldType == typeof(float)) f.SetValue(s, 0.85f); else f.SetValue(s, f.Name.StartsWith("Key") ? 0x70 + r.Next(12) | (fields % 8) << 16 : 7 + fields); }
            s.Save(); Settings t = new Settings(dir); foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance)) if (!f.IsInitOnly) Is("setting " + f.Name, f.GetValue(t), f.GetValue(s)); Is("many settings", fields > 20, true);
            // reset: all but build, character and version
            t.Reset(); Settings n = new Settings(Path.Combine(a[0], "new")), u = new Settings(dir); foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance)) if (!f.IsInitOnly) Is("reset " + f.Name, f.GetValue(u), f.GetValue(Array.IndexOf(new string[] { "Build", "Character", "Version", "Picked", "UpdateFrom" }, f.Name) >= 0 ? s : n));
            // nonsense in the file changes nothing
            File.WriteAllText(Path.Combine(dir, "settings.txt"), "Size=huge\r\nSolid=7\r\nPopSeconds=-4\r\nKeyOpen=Ctrl+\r\nKeyLock=9999\r\nKeyDone=Shift+Alt+118\r\nLocked=maybe\r\nX=12.5\r\nNoSuch=1\r\n=\r\nTab=\r\n\0\0\r\nFolder=C:\\\r\nBuild=a=b"); u = new Settings(dir);
            Is("size", u.Size, 1f); Is("solid", u.Solid, 1f); Is("seconds", u.PopSeconds, 3); Is("key without a key", u.KeyOpen, 0x74); Is("key that isn't one", u.KeyLock, 0x74 | Settings.Ctrl); Is("key", u.KeyDone, 0x76 | Settings.Shift | Settings.Alt); Is("locked", u.Locked, false); Is("x", u.X, int.MinValue); Is("tab", u.Tab, "Now"); Is("folder can't be changed", u.Folder, dir); Is("equals sign in the text", u.Build, "a=b");
            Is("name of a key", Settings.KeyName(0x74 | Settings.Ctrl | Settings.Shift), "Ctrl+Shift+F5"); Is("name of a mouse button", Settings.KeyName(5), "Mouse 4");

            // builds from texts
            string code = File.ReadAllText(Path.Combine(a[1], "AI build.xml")); Build b = Shelf.From(new string[] { code }, new string[] { "AI build" }); Is("id", System.Text.RegularExpressions.Regex.IsMatch(b.Id, "^[a-z0-9-]+-[0-9a-f]{6}$"), true); Is("same text, same id", Shelf.From(new string[] { "\uFEFF" + code + "\r\n" }, new string[] { "AI build" }).Id, b.Id); Is("name", b.Name.Length > 0, true);
            Is("link", Wrong(new string[] { "https://pobb.in/abc" }, new string[] { "" }), "That's a link. Open it in your browser and copy the code there"); Is("nothing", Wrong(new string[] { " \r\n" }, new string[] { "" }), "There is no text on the clipboard. Copy the code first"); Is("nonsense", Wrong(new string[] { "hello" }, new string[] { "" }).Length > 10, true); Is("two codes", Wrong(new string[] { code, code }, new string[] { "a", "b" }), "Only .build files can be loaded together. Take one file");
            string[] files = Directory.GetFiles(a[2], "*.build"), texts = new string[files.Length], names = new string[files.Length]; for (int i = 0; i < files.Length; i++) { texts[i] = File.ReadAllText(files[i]); names[i] = Path.GetFileNameWithoutExtension(files[i]); } Build g = Shelf.From(texts, names); Is("one build from " + files.Length + " files", g.Points.Count > 60, true); Console.WriteLine("   " + g.Name + " | " + g.Id + " | " + g.Points.Count + " points, " + g.Gear.Count + " items, " + g.Gems.Count + " gems"); int big = 0; for (int i = 0; i < texts.Length; i++) if (texts[i].Length > texts[big].Length) big = i; Build one = Shelf.From(new string[] { texts[big] }, new string[] { names[big] }); Is("one .build file", one.Points.Count > 0, true);

            // kept, found again, replaced, removed
            string shelf = Path.Combine(a[0], "builds"); Shelf h = new Shelf(shelf); int own = h.All.Count; h.Keep(b); h.Keep(g); Is("kept", h.All.Count, own + 2); h = new Shelf(shelf); Is("still there", h.Find(b.Id) != null && h.Find(b.Id).Points.Count == b.Points.Count && h.Find(g.Id) != null, true); h.Keep(b); Is("the same one again", h.All.Count, own + 2);
            File.WriteAllText(Path.Combine(shelf, "broken.json"), "{ \"format\": 1, "); File.WriteAllText(Path.Combine(shelf, "old.json"), "{ \"format\": 7 }"); h = new Shelf(shelf); Is("broken files don't hurt", h.All.Count, own + 2); Is("removed", h.Remove(b.Id), true); Is("gone", new Shelf(shelf).Find(b.Id) == null, true); if (own > 0) Is("a built-in one stays", h.Remove(h.All[0].Id), false); Is("unknown", h.Remove("nobody"), false);

            Program.Say("two\r\nlines"); Program.Log(new InvalidOperationException("test")); string[] d; using (StreamReader x = new StreamReader(new FileStream(Path.Combine(Program.Folder, "log.txt"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) d = x.ReadToEnd().Split('\n'); Is("one line each: 2 broken files, looked at twice, and these 2", d.Length, 7); Is("time first", System.Text.RegularExpressions.Regex.IsMatch(d[4], @"^\d\d:\d\d:\d\d\.\d\d\d two / lines"), true); Is("error", d[5].Contains(" ERROR "), true);
            Console.WriteLine(all + " checks, " + bad + " wrong"); return bad;
        }
    }
    static class Start { static int Main(string[] a) { return AppTest.Run(a); } }
}
