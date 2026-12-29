using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace BuildGuide
{
    // Shows every view of the windows with made-up data, without the log, the files and the keys. A script writes orders into a file:
    //   demo.exe <folder> <build.json> [<build.json> ...]      orders: <folder>\do.txt, one per line, answers: <folder>\said.txt
    sealed class DemoHost : IHost
    {
        readonly Settings set; Guide guide; Character me; readonly List<Character> all = new List<Character>(); readonly List<Build> builds = new List<Build>(); public Overlay Overlay; public PopWindow Pops; string log = "", asking = ""; bool sure = true; readonly string folder; DateTime? now;
        public DemoHost(string dir, string[] files) { folder = dir; set = new Settings(dir); foreach (string f in files) { Build b = Build.Read(File.ReadAllText(f)); b.BuiltIn = true; builds.Add(b); } }
        public Settings Set { get { return set; } } public Guide Guide { get { return guide; } } public Character Me { get { return me; } } public bool MeSure { get { return sure; } } public IList<Character> Characters { get { return all; } } public IList<Build> Builds { get { return builds; } } public string LogState { get { return log; } } public DateTime Now { get { return now ?? DateTime.Now; } }
        public void UseBuild(string id) { Said("use build " + id); set.Build = id; Make(); } public void RemoveBuild(string id) { Said("remove build " + id); builds.RemoveAll(delegate(Build b) { return b.Id == id; }); Overlay.Redraw(); }
        public void UseCharacter(string name) { Said("use character " + name); sure = true; if (name.Length == 0) { me = new Character(); me.Class = "Huntress"; } foreach (Character c in all) if (c.Name == name) { me = c; c.Mine = true; } Make(); } public void ForgetCharacter(string name) { Said("forget " + name); all.RemoveAll(delegate(Character c) { return c.Name == name; }); if (me != null && me.Name == name) me = null; Make(); }
        public void LoadFromClipboard() { Said("load from clipboard"); Overlay.Say("There is no Path of Building code on the clipboard", Tone.Warning, 5); } public void LoadFromFile() { Said("load from file"); } public void TypeStats() { Said("type stats"); } public void ChooseLog() { Said("choose log"); } public void ChoosePobFolder() { Said("choose pob folder"); }
        public void AskKey(string which) { Said("ask key " + which); asking = which; Overlay.Redraw(); } public string AskingKey { get { return asking; } } public string GameFileState { get { return "written 14:05. Pick it once in the game’s passive tree"; } } public string PobState { get { return "Zara.xml, 2 days ago"; } } public void WriteGameFile() { Said("write game file"); }
        public void Copy(string text, string said) { Said("copy " + text.Substring(0, Math.Min(60, text.Length)) + " | " + said); Overlay.Say(said, Tone.Good, 4); } public void SettingsChanged() { Said("settings: size " + set.Size.ToString(CultureInfo.InvariantCulture) + " at " + set.X + "," + set.Y + " pop " + set.PopX + "," + set.PopY + " big " + set.Big + " tab " + set.Tab + " locked " + set.Locked + " solid " + set.Solid.ToString(CultureInfo.InvariantCulture) + " pops " + set.Pops + " " + set.PopSeconds + "s sound " + set.PopSound + " town " + set.PopTown); Overlay.Redraw(); }
        // Without an address the updater never goes online. What it found "last time" stands in update.txt, so a new version can be shown without a net (order "update").
        Updater updater; public Updater Updater { get { return updater; } } public void PasteSource() { Said("paste source"); updater.SetSource("zara/build-guide"); Overlay.Say("I look for updates on github.com/zara/build-guide now", Tone.Good, 5); }
        void Found(string version, string[] news) { List<string> l = new List<string>(new string[] { "version=" + version, "sha256=" + new string('0', 64), "size=700000", "from=zara/build-guide", "looked=" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) }); foreach (string n in news) l.Add("new=" + n); File.WriteAllLines(Path.Combine(folder, "update.txt"), l.ToArray()); updater = new Updater(folder, delegate(Action a) { Overlay.BeginInvoke(a); }); updater.SetSource("zara/build-guide"); }
        readonly List<Sight> sights = new List<Sight>(); public IList<Sight> Sights { get { return sights; } }
        public void Hide() { Said("hide"); Overlay.Appear(false); } public void Quit() { Said("quit"); Application.Exit(); }
        public void Said(string t) { File.AppendAllText(Path.Combine(folder, "said.txt"), DateTime.Now.ToString("HH:mm:ss.fff ") + t + "\n"); }

        void Make()
        {
            Build b = null; foreach (Build x in builds) if (x.Id == set.Build) b = x; guide = b == null || me == null ? null : new Guide(b, me, delegate { return Now; }); if (guide != null) { guide.Changed += delegate { Overlay.Redraw(); }; guide.Say += Pops.Add; } Overlay.Redraw();
        }
        /// <summary>A character of this level who has done everything up to a few things of the last level.</summary>
        void Level(int level, string area)
        {
            if (me == null) { me = new Character(); me.Name = "Zara"; me.Class = "Huntress"; me.Mine = true; all.Add(me); Character c = new Character(); c.Name = "Rosalia"; c.Class = "Ritualist"; c.Level = 71; c.Seen = DateTime.Now.AddDays(-4); c.Mine = true; all.Add(c); }
            me.Level = level; me.Area = area; me.Seen = Now; me.PointsWhole = true; me.Marks.Clear(); me.Points.Clear(); me.Refunds.Clear(); me.PointsAt = Now.AddMinutes(-3); me.PointsFrom = Sources.Log; Make(); if (guide == null) return; guide.Agree(false); foreach (Step s in guide.Steps) if (s.Level < level) { if (s.Take != null) { if (s.Take.Out) { me.Points.Remove(s.Take.Id); me.Refunds[s.Take.Id] = Now.AddMinutes(-3); } else me.Points[s.Take.Id] = Now.AddMinutes(-3); } else me.Marks[s.Id] = new Mark(false, Now.AddHours(-1), s.Kind == Kind.Quest ? Sources.You : Sources.Pob); } me.QuestPoints = Math.Max(0, me.Points.Count - (level - 1)); guide.Refresh(); Overlay.Redraw();
        }
        void Do(string line)
        {
            string[] a = line.Split(new char[] { ' ' }, 2); string v = a.Length > 1 ? a[1] : "";
            switch (a[0])
            {
                case "level": { string[] p = v.Split(' '); Level(int.Parse(p[0]), p.Length > 1 ? p[1] : "G3_7"); break; }
                case "tab": set.Tab = v; set.Big = true; Overlay.Redraw(); break; case "big": set.Big = v == "1"; Overlay.Redraw(); break; case "lock": set.Locked = v == "1"; Overlay.ApplyLock(); break; case "size": set.Size = float.Parse(v, CultureInfo.InvariantCulture); Overlay.Redraw(); break; case "solid": set.Solid = float.Parse(v, CultureInfo.InvariantCulture); Overlay.Redraw(); break;
                case "at": { string[] p = v.Split(','); set.X = int.Parse(p[0]); set.Y = int.Parse(p[1]); Overlay.Redraw(); break; } case "up": Overlay.Appear(v == "1"); break; case "build": set.Build = v; Make(); break; case "log": log = v; Overlay.Redraw(); break; case "sure": sure = v == "1"; Overlay.Redraw(); break; case "class": me.Class = v; Make(); if (guide != null) guide.Agree(false); break; case "name": me.Name = v; Overlay.Redraw(); break; case "stranger": { string[] p = v.Split(' '); me.Name = p[0]; me.Class = p[1]; me.Mine = false; sure = false; Make(); break; }
                case "spend": me.PointsWhole = true; me.QuestPoints = int.Parse(v) - guide.PointsToSpend; me.QuestPoints = Math.Max(0, me.QuestPoints); guide.Refresh(); break; case "say": Overlay.Say(v, Tone.Info, 4); break; case "good": Overlay.Say(v, Tone.Good, 4); break; case "bad": Overlay.Say(v, Tone.Warning, 4); break; case "mark": guide.Tick(guide.Current, Sources.You); break; case "undo": guide.Undo(); break; case "nothing": while (guide.Current != null) guide.Tick(guide.Current, Sources.You); break;
                case "late": me.Shown.Clear(); Make(); break;
                case "pop": { string[] p = v.Split('|'); Popup x = new Popup(); x.Tone = (Tone)Enum.Parse(typeof(Tone), p[0]); x.Now = p[1] == "now"; x.Title = p[2]; for (int i = 3; i + 1 < p.Length; i += 2) x.Lines.Add(new PopLine(Kind.Point, p[i], p[i + 1], null)); if (p.Length % 2 == 0) x.More = int.Parse(p[p.Length - 1]); Pops.Add(x); break; }
                case "clear": Pops.Clear(); break; case "do": Fake(v); break; case "long": foreach (Step s in guide.Steps) if (s == guide.Current) { s.Do = "Put three Greater Glacial Runes into the two-handed Vampiric Longsword Agnar"; s.Why = "This line is as long as somebody can possibly write it in a build: 23% more damage, and frozen enemies explode when they die, so packs go down faster"; } Overlay.Redraw(); break;
                case "ready": foreach (Need n in guide.Build.Respec.Needs) guide.Tick(guide.StepOf(n.Step) ?? guide.StepOf("need:" + n.Id), Sources.You); break;
                case "unsure": { int n = int.Parse(v); for (int i = guide.Steps.Count - 1; i >= 0 && n > 0; i--) { Step s = guide.Steps[i]; if ((s.Wear != null || s.Gem != null) && s.Level <= me.Level && me.Marks.Remove(s.Id)) n--; } guide.Refresh(); Overlay.Redraw(); break; }
                case "wrong": typeof(Updater).GetProperty("Wrong").SetValue(updater, v, null); Overlay.Redraw(); break;      // as if the last try had failed
                case "sheet": set.KeySheet = int.Parse(v); Overlay.Redraw(); break;
                case "talk": { LogLine l = new LogLine(); l.What = What.Talk; l.At = Now; l.Id = v; guide.Happened(l, true); guide.Beat(); Overlay.Redraw(); break; }
                case "speed": Speed(); break; case "see": { sights.Clear(); foreach (string q in v.Split(';')) { string[] p = q.Split('|'); Sight x = new Sight(); x.Id = p[0]; x.Good = p[1] == "1"; x.Name = p[2]; x.State = p[3]; x.Hint = p.Length > 4 ? p[4] : ""; sights.Add(x); } Overlay.Redraw(); break; }
                case "update": { string[] p = v.Split('|'), n = new string[p.Length - 1]; Array.Copy(p, 1, n, 0, n.Length); Found(p[0], n); Overlay.Redraw(); break; } case "noticed": foreach (string q in v.Split('|')) Journal.Write(me, q, Sources.Log); Overlay.Redraw(); break;
                case "gems": { GemHave h = new GemHave(); h.Name = "Bloodied Blade"; h.Level = 7; h.Supports.Add("Rapid Attacks II"); h.Supports.Add("Cadence"); h.From = Sources.Pob; h.At = Now.AddDays(-2); me.Gems.Add(h); h = new GemHave(); h.Name = "Charged Slash"; h.Level = 7; h.Supports.Add("Elemental Armament II"); h.Supports.Add("Concentrated Area"); h.Supports.Add("Rapid Attacks II"); h.Supports.Add("Cadence"); h.From = Sources.Pob; h.At = Now.AddDays(-2); me.Gems.Add(h); Overlay.Redraw(); break; }
            }
        }
        void Fake(string v) { switch (v) { case "seen": Wear("Weapon", "Rarity: Unique\nAgnar\nVampiric Longsword"); Wear("Chest", "Rarity: Unique\nGloomform\n"); foreach (Worn q in me.Gear.Values) { q.From = Sources.Screen; q.At = Now.AddMinutes(-5); } break;
            case "worn": Wear("Weapon", "Item Class: Two Hand Swords\nRarity: Unique\nAgnar\nVampiric Longsword\n--------\nTwo Handed Sword\nPhysical Damage: 31-48\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.40\n--------\nRequires: Level 9, 14 Str\n--------\nItem Level: 12\n--------\n9% increased Attack Speed\nLeeches 7% of Physical Damage as Life"); Wear("Boots", "Item Class: Boots\nRarity: Rare\nVictory Hoof\nLeather Boots\n--------\nItem Level: 30\n--------\n20% increased Movement Speed\n+31 to maximum Life"); break; } Overlay.Redraw(); }
        void Wear(string slot, string text) { Worn w = new Worn(); w.Slot = slot; w.Text = text; w.From = Sources.Pob; w.At = Now.AddDays(-2); me.Gear[slot] = w; }
        /// <summary>What one new picture costs, and one look that finds nothing new: processor time of this program, so other programs on the machine don't count, and the fastest one by the clock.</summary>
        void Speed()
        {
            foreach (string t in new string[] { "small", "Now", "Tree", "Gear", "Gems", "Settings" })
            {
                set.Big = t != "small"; if (set.Big) set.Tab = t; Overlay.Redraw(); double best = 1e9; const int N = 60; Process p = Process.GetCurrentProcess(); TimeSpan from = p.TotalProcessorTime;
                for (int i = 0; i < N; i++) { me.Area = i % 2 == 0 ? "G3_7" : "G3_8"; Stopwatch w = Stopwatch.StartNew(); Overlay.Redraw(); best = Math.Min(best, w.Elapsed.TotalMilliseconds); } p.Refresh(); double cost = (p.TotalProcessorTime - from).TotalMilliseconds / N; from = p.TotalProcessorTime; for (int i = 0; i < 300; i++) Overlay.Redraw(); p.Refresh();
                Said("speed " + t + ": new picture " + cost.ToString("0.0") + " ms of processor time, fastest " + best.ToString("0.0") + " ms, nothing new " + ((p.TotalProcessorTime - from).TotalMilliseconds / 300).ToString("0.00") + " ms, window " + Overlay.Width + "x" + Overlay.Height);
            }
        }

        [STAThread] static void Main(string[] a)
        {
            Native.UseRealPixels(); Application.EnableVisualStyles(); List<string> files = new List<string>(a); files.RemoveAt(0); DemoHost h = new DemoHost(a[0], files.ToArray()); h.Overlay = new Overlay(h); h.updater = new Updater(a[0], delegate(Action x) { h.Overlay.BeginInvoke(x); }); h.Pops = new PopWindow(h); IntPtr make = h.Overlay.Handle, pop = h.Pops.Handle; h.Overlay.Appear(true); string orders = Path.Combine(a[0], "do.txt"); int slow = 0;
            Timer t = new Timer(); t.Interval = 50; t.Tick += delegate
            {
                if (++slow % 2 == 0) h.Pops.Tick(); if (slow % 40 == 0) { if (h.Overlay.Up) h.Overlay.KeepOnTop(); if (h.Pops.Up) Native.KeepOnTop(h.Pops.Handle); } if (!File.Exists(orders)) return; string[] l; try { l = File.ReadAllLines(orders); File.Delete(orders); } catch (IOException) { return; }
                foreach (string s in l) try { if (s.Length > 0) h.Do(s); } catch (Exception e) { h.Said("ERROR " + s + ": " + e); } h.Said("done");
            }; t.Start(); h.Said("ready"); Application.Run();
        }
    }
    static class Program { public static void Say(string t) { File.AppendAllText(Path.Combine(Path.GetTempPath(), "demo-errors.txt"), t + "\n"); Console.WriteLine(t); } public static void Log(Exception e) { Say("ERROR " + e); } public static void Try(Action a) { try { a(); } catch (Exception e) { Log(e); } } }
}
