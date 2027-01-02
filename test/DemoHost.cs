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
        public void UseCharacter(string name) { Said("use character " + name); sure = true; if (name.Length == 0) { me = new Character(); me.Class = guide == null ? "Huntress" : guide.Build.Class; } foreach (Character c in all) if (c.Name == name) { me = c; c.Mine = true; } Make(); } public void ForgetCharacter(string name) { Said("forget " + name); all.RemoveAll(delegate(Character c) { return c.Name == name; }); if (me != null && me.Name == name) me = null; Make(); }
        public void LoadFromClipboard() { Said("load from clipboard"); Overlay.Say("There is no Path of Building code on the clipboard", Tone.Warning, 5); } public void LoadFromFile() { Said("load from file"); } public Fetch Fetch { get; set; } public void LoadFetched() { Said("load fetched"); } public void StopFetch() { Said("stop fetch"); Fetch = null; Overlay.Redraw(); } public void OpenPage() { Said("open page"); } public void TypeStats() { Said("type stats"); } public void ChooseLog() { Said("choose log"); } public void ChoosePobFolder() { Said("choose pob folder"); }
        public void AskKey(string which) { Said("ask key " + which); asking = which; Overlay.Redraw(); } public string AskingKey { get { return asking; } } public string GameFileState { get { return "written 14:05. Pick it once in the game’s passive tree"; } } public string PobState { get { return "Zara.xml, 2 days ago"; } } public void WriteGameFile() { Said("write game file"); }
        public void Browse(string link) { Said("browse " + link); Overlay.Say("Opened in your browser", Tone.Good, 4); } public void Copy(string text, string said) { Said("copy " + text.Substring(0, Math.Min(60, text.Length)) + " | " + said); Overlay.Say(said, Tone.Good, 4); } public void SettingsChanged() { Said("settings: size " + set.Size.ToString(CultureInfo.InvariantCulture) + " at " + set.X + "," + set.Y + " pop " + set.PopX + "," + set.PopY + " big " + set.Big + " tab " + set.Tab + " locked " + set.Locked + " solid " + set.Solid.ToString(CultureInfo.InvariantCulture) + " pops " + set.Pops + " " + set.PopSeconds + "s sound " + set.PopSound + " town " + set.PopTown); Overlay.Redraw(); }
        // Without an address the updater never goes online. What it found "last time" stands in update.txt, so a new version can be shown without a net (order "update").
        Updater updater; public Updater Updater { get { return updater; } } public void PasteSource() { Said("paste source"); updater.SetSource("zara/build-guide"); Overlay.Say("I look for updates on github.com/zara/build-guide now", Tone.Good, 5); }
        void Found(string version, string[] news) { List<string> l = new List<string>(new string[] { "version=" + version, "sha256=" + new string('0', 64), "size=700000", "from=zara/build-guide", "looked=" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) }); foreach (string n in news) l.Add("new=" + n); File.WriteAllLines(Path.Combine(folder, "update.txt"), l.ToArray()); updater = new Updater(folder, delegate(Action a) { Overlay.BeginInvoke(a); }); updater.SetSource("zara/build-guide"); }
        readonly List<Sight> sights = new List<Sight>(); public IList<Sight> Sights { get { return sights; } }
        public void Problem() { Said("problem"); } public void Hide() { Said("hide"); Overlay.Appear(false); } public void Quit() { Said("quit"); Application.Exit(); }
        public void Said(string t) { File.AppendAllText(Path.Combine(folder, "said.txt"), DateTime.Now.ToString("HH:mm:ss.fff ") + t + "\n"); }

        void Make()
        {
            Build b = null; foreach (Build x in builds) if (x.Id == set.Build) b = x; guide = b == null || me == null ? null : new Guide(b, me, delegate { return Now; }); if (guide != null) { guide.Changed += delegate { Overlay.Redraw(); }; guide.Say += Pops.Add; } Overlay.Redraw();
        }
        /// <summary>A character of this level who has done everything up to a few things of the last level.</summary>
        void Level(int level, string area)
        {
            if (me == null) { me = new Character(); me.Name = "Zara"; me.Class = "Huntress"; foreach (Build b in builds) if (b.Id == set.Build) me.Class = level < 22 ? b.Class : Game.AscendancyName(b.Ascendancy); me.Mine = true; all.Add(me); Character c = new Character(); c.Name = "Rosalia"; c.Class = "Ritualist"; c.Level = 71; c.Seen = DateTime.Now.AddDays(-4); c.Mine = true; all.Add(c); }
            me.Level = level; me.Area = area; me.Seen = Now; me.PointsWhole = true; me.Marks.Clear(); me.Points.Clear(); me.Refunds.Clear(); me.PointsAt = Now.AddMinutes(-3); me.PointsFrom = Sources.Log; Make(); if (guide == null) return; guide.Agree(false); foreach (Step s in guide.Steps) if (s.Level < level) { if (s.Take != null) { if (s.Take.Out) { me.Points.Remove(s.Take.Id); me.Refunds[s.Take.Id] = Now.AddMinutes(-3); } else me.Points[s.Take.Id] = Now.AddMinutes(-3); } else me.Marks[s.Id] = new Mark(false, Now.AddHours(-1), s.Kind == Kind.Quest ? Sources.You : Sources.Pob); } me.QuestPoints = Math.Max(0, me.Points.Count - (level - 1)); guide.Refresh(); Overlay.Redraw();
        }
        void Do(string line)
        {
            string[] a = line.Split(new char[] { ' ' }, 2); string v = a.Length > 1 ? a[1] : "";
            switch (a[0])
            {
                case "level": { string[] p = v.Split(' '); Level(int.Parse(p[0]), p.Length > 1 ? p[1] : "G3_7"); break; }
                case "astray": Wrong(v); break; case "click": Click(v); break;
                case "tab": set.Tab = v; set.Big = true; Overlay.Redraw(); break; case "big": set.Big = v == "1"; Overlay.Redraw(); break; case "lock": set.Locked = v == "1"; Overlay.ApplyLock(); break; case "size": set.Size = float.Parse(v, CultureInfo.InvariantCulture); Overlay.Redraw(); break; case "solid": set.Solid = float.Parse(v, CultureInfo.InvariantCulture); Overlay.Redraw(); break;
                case "at": { string[] p = v.Split(','); set.X = int.Parse(p[0]); set.Y = int.Parse(p[1]); Overlay.Redraw(); break; } case "up": Overlay.Appear(v == "1"); break; case "build": set.Build = v; Make(); break; case "log": log = v; Overlay.Redraw(); break; case "sure": sure = v == "1"; Overlay.Redraw(); break; case "class": me.Class = v; Make(); if (guide != null) guide.Agree(false); break; case "name": me.Name = v; Overlay.Redraw(); break; case "stranger": { string[] p = v.Split(' '); me.Name = p[0]; me.Class = p[1]; me.Mine = false; sure = false; Make(); break; }
                case "spend": me.PointsWhole = true; me.QuestPoints = int.Parse(v) - guide.PointsToSpend; me.QuestPoints = Math.Max(0, me.QuestPoints); guide.Refresh(); break; case "say": Overlay.Say(v, Tone.Info, 4); break; case "good": Overlay.Say(v, Tone.Good, 4); break; case "bad": Overlay.Say(v, Tone.Warning, 4); break; case "mark": guide.Tick(guide.Current, Sources.You); break; case "undo": guide.Undo(); break; case "nothing": while (guide.Current != null) guide.Tick(guide.Current, Sources.You); break;
                case "fetch": Fetch = v == "0" ? null : new Fetch("https://maxroll.gg/poe2/build-guides/x", Now, new List<string>()); if (v.Length > 1) Fetch.Files.AddRange(v.Split('|')); Overlay.Redraw(); break; case "hold": Overlay.Hold(v == "1"); break; case "options": GameOptions.Last = v.Length == 0 ? null : GameOptions.Read(new StringReader(v.Replace("\\n", "\n"))); if (GameOptions.Last != null) GameOptions.Last.Into(set); Overlay.Redraw(); break; case "measured": foreach (string q in v.Split(' ')) { string[] p = q.Split('='); global::BuildGuide.Speed.Add(p[0], double.Parse(p[1], CultureInfo.InvariantCulture)); } Overlay.Redraw(); break;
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
                // what a look at the game would have brought
                case "me": { me = Character.Read(File.ReadAllText(v)); me.Mine = true; all.Clear(); all.Add(me); Make(); break; }
                case "skills": { Seen x = new Seen(); me.Gems.Clear(); me.SkillsAt = DateTime.MinValue; foreach (string q in v.Split(';')) { string[] p = q.Split('/'); if (p.Length < 5) continue; GemHave h = new GemHave(); h.Name = p[0]; h.Level = int.Parse(p[1]); h.Set = int.Parse(p[2]); h.Free = int.Parse(p[3]); foreach (string t in p[4].Split(',')) if (t.Length > 0) h.Supports.Add(t); h.Sockets = h.Free + h.Supports.Count; h.Whole = true; x.Gems.Add(h); } foreach (string t in GemCheck.Merge(me, x, Now.AddMinutes(-2))) Said("NEWS " + t); guide.Refresh(); Overlay.Redraw(); break; }      // NAME/level/weapon set/empty sockets/support,support|or this one
                case "bag": { Seen x = new Seen(); x.BagSeen = true; foreach (string q in v.Split(';')) { string[] p = q.Split('|'); if (p.Length < 3) continue; BagThing b = new BagThing(); b.Id = p[0]; b.Level = int.Parse(p[1]); b.Count = int.Parse(p[2]); QuestItem k = Quests.Item(b.Id); b.Name = k == null ? "" : k.Name; x.Bag.Add(b); } foreach (string t in Quests.Merge(me, x, Now.AddMinutes(-2))) Said("NEWS " + t); guide.Refresh(); Overlay.Redraw(); break; }
                case "stats": foreach (string q in v.Split(' ')) { string[] p = q.Split('='); me.Stats[p[0]] = new Known(double.Parse(p[1], CultureInfo.InvariantCulture), Now.AddMinutes(-2), Sources.Screen); } guide.Refresh(); Overlay.Redraw(); break;
case "worn": { Seen x = new Seen(); foreach (string q in v.Split(';')) { string[] p = q.Split(new char[] { '=' }, 2); if (p.Length < 2) continue; if (p[1].Length == 0) x.Empty.Add(p[0]); else if (p[1][0] == '~') x.Bases[p[0]] = p[1].Substring(1); else x.Worn[p[0]] = p[1]; } foreach (string t in GearCheck.Merge(me, x, guide.Build, Now.AddMinutes(-2))) Said("NEWS " + t); guide.Refresh(); Overlay.Redraw(); break; }      // SLOT=unique, SLOT=~base|base, SLOT= for nothing
                case "copied": { string[] p = v.Split('|'); GearCheck.Wear(me, p[0], ItemText.Parse(p[1].Replace("\\n", "\n")), Sources.Copy, Now.AddDays(-int.Parse(p[2]))); guide.Refresh(); Overlay.Redraw(); break; }
                case "filter": guide.Build.Filters.Clear(); foreach (string q in v.Split(';')) { string[] p = q.Split('|'); if (p.Length < 5) continue; FilterTip f = new FilterTip(); f.Name = p[0]; f.By = p[1]; f.Link = p[2]; f.Note = p[3]; f.From = int.Parse(p[4]); guide.Build.Filters.Add(f); } Overlay.Redraw(); break;
                case "warn": { Type t = Type.GetType("BuildGuide.Fake"); if (t == null) break; List<Warning> l = (List<Warning>)t.GetField("Warnings").GetValue(null); l.Clear(); foreach (string q in v.Split(';')) { string[] p = q.Split('|'); if (p.Length < 6) continue; Warning w = new Warning(); w.Id = "x" + l.Count; w.Level = int.Parse(p[0]); w.Tab = p[1]; w.Slot = p[2]; w.Ask = p[3] == "1"; w.Text = p[4]; w.Why = p[5]; if (w.Ask) w.Step = guide.Steps.Find(delegate(Step x) { return x.Kind == Kind.Quest; }); if (p.Length > 6) { w.From = p[6]; w.At = Now.AddMinutes(-3); } l.Add(w); } Overlay.Redraw(); break; }
                case "area": me.Area = v; guide.Refresh(); Overlay.Redraw(); break; case "tips": set.Tips = v == "1"; Overlay.Redraw(); break; case "look": set.Look = v == "1"; Overlay.Redraw(); break; case "theme": set.Theme = v; Overlay.Redraw(); break; case "speeds": Said("SPEED " + BuildGuide.Speed.Text(" ; ")); break; case "ask": AskKey(v); break;
                // the page that comes by itself. "is" says how the overlay stands now, and what would be saved
                case "visit": Overlay.Visit(v); break; case "leave": Overlay.Leave(); break; case "stay": Overlay.Stay(); break; case "flip": Overlay.Flip(); break; case "seen": set.Up = v == "1"; Overlay.Appear(set.Up); break;
                case "is": Said("IS " + v + "\t" + (Overlay.Up ? "up" : "away") + " " + Overlay.Width + "x" + Overlay.Height + "@" + Overlay.Left + "," + Overlay.Top + " visiting " + Overlay.Visiting + " | saved: up " + set.Up + ", big " + set.Big + ", tab " + set.Tab + " | slot \"" + typeof(Overlay).GetField("slot", Hidden).GetValue(Overlay) + "\" scroll " + ((float)typeof(Overlay).GetField("scroll", Hidden).GetValue(Overlay)).ToString("0", CultureInfo.InvariantCulture)); break;
                case "open": foreach (string q in v.Split(' ')) guide.Reopen(guide.StepOf(q)); break; case "report": foreach (GearReport r in GearCheck.All(guide)) if (v.Length == 0 || r.Slot == v) Said("REPORT " + r.Slot + ": " + r.State + " [" + r.Tone + "] " + r.Word + " | " + r.Line + " | want " + (r.Want == null ? "" : r.Want.Name) + " | have " + (r.Have == null ? "" : r.Have.Title)); break;
                case "quit": Application.Exit(); break; case "begin": guide.Tick(Plan.BigChange(guide.Build, guide.Steps), Sources.You); break; case "clock": now = DateTime.Parse(v, CultureInfo.InvariantCulture); break; case "hash": Said("HASH " + v + "\t" + Hash(Overlay)); break; case "save": Bits(Overlay).Save(v); break; case "savepop": Bits(Pops).Save(v); break; case "pops": { Popup p = Pops.Showing; List<string> t = new List<string>(); if (p != null) { t.Add("[" + p.Tone + "] " + p.Title); foreach (PopLine x in p.Lines) t.Add(x.Text + " / " + x.Why); if (p.More > 0) t.Add("+" + p.More); } Said("POP " + v + "\t" + string.Join("\t", t.ToArray())); break; }
                case "fit": { string[] p = v.Split('|'); float u = (float)typeof(Glass).GetField("u", Hidden).GetValue(Overlay); Said("FIT " + v + " = " + ((float)typeof(Glass).GetMethod("Measure", Hidden).Invoke(Overlay, new object[] { p[2], float.Parse(p[0], CultureInfo.InvariantCulture), p[1] == "1" }) / u).ToString("0", CultureInfo.InvariantCulture)); break; }      // how wide a text is, in units: fit SIZE|1 for bold|TEXT
                case "item": { Item i = ItemText.Parse(File.ReadAllText(v)); Verdict r = ItemCheck.Judge(i, guide); Pops.Clear(); Popup x = r.AsPopup(); x.Now = true; Pops.Add(x); break; }
                case "cuts": Cuts(v); break; case "steps": Try(); break; case "slot": typeof(Overlay).GetField("slot", Hidden).SetValue(Overlay, v); Overlay.Redraw(); break;
                case "tell": { guide.Agree(false); foreach (string part in v.Split(' ')) { Pops.Clear(); LogLine l = new LogLine(); l.What = What.Level; l.At = Now; l.Name = me.Name; l.Class = me.Class; l.Level = int.Parse(part); me.Level = l.Level; me.LevelAt = Now; guide.Happened(l, true); guide.Beat(); } Overlay.Redraw(); break; }
                case "gems": { GemHave h = new GemHave(); h.Name = "Bloodied Blade"; h.Level = 7; h.Supports.Add("Rapid Attacks II"); h.Supports.Add("Cadence"); h.From = Sources.Pob; h.At = Now.AddDays(-2); me.Gems.Add(h); h = new GemHave(); h.Name = "Charged Slash"; h.Level = 7; h.Supports.Add("Elemental Armament II"); h.Supports.Add("Concentrated Area"); h.Supports.Add("Rapid Attacks II"); h.Supports.Add("Cadence"); h.From = Sources.Pob; h.At = Now.AddDays(-2); me.Gems.Add(h); Overlay.Redraw(); break; }
            }
        }
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        static Bitmap Bits(Glass w) { object c = typeof(Glass).GetField("canvas", Hidden).GetValue(w); return (Bitmap)c.GetType().GetField("Picture").GetValue(c); }
        /// <summary>One number for the picture in the window: two versions of the program can be compared without looking.</summary>
        static string Hash(Glass w)
        {
            Bitmap b = Bits(w); System.Drawing.Imaging.BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, b.PixelFormat); byte[] x = new byte[d.Stride * d.Height]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, x, 0, x.Length); b.UnlockBits(d);
            using (System.Security.Cryptography.MD5 m = System.Security.Cryptography.MD5.Create()) return b.Width + "x" + b.Height + " " + BitConverter.ToString(m.ComputeHash(x)).Replace("-", "");
        }
        /// <summary>Which texts didn't fit since the last time and end with "…". Read out of the windows' own memory, so nothing in them has to be changed for it.</summary>
        void Cuts(string where)
        {
            foreach (Glass w in new Glass[] { Overlay, Pops })
            {
                System.Collections.IDictionary faces = (System.Collections.IDictionary)typeof(Glass).GetField("faces", Hidden).GetValue(w); float u = (float)typeof(Glass).GetField("u", Hidden).GetValue(w);
                foreach (object f in faces.Values)
                {
                    Dictionary<string, string[]> broken = (Dictionary<string, string[]>)f.GetType().GetField("Broken").GetValue(f); Font font = (Font)f.GetType().GetField("Font").GetValue(f);
                    foreach (KeyValuePair<string, string[]> e in broken) { string[] k = e.Key.Split(new char[] { ' ' }, 3); foreach (string line in e.Value) if (line.EndsWith("…") && !k[2].EndsWith("…")) { Said("CUT " + where + "\t" + (w == Overlay ? "overlay" : "popup") + "\t" + (font.Size / u).ToString("0.#", CultureInfo.InvariantCulture) + "\t" + (int)(int.Parse(k[0]) / u) + "x" + k[1] + "\t" + k[2] + "\t" + string.Join(" | ", e.Value)); break; } }
                    broken.Clear();
                }
            }
        }
        /// <summary>Lays out every step of the build in all the ways the windows know, without painting. "cuts" says afterwards what didn't fit.</summary>
        void Try()
        {
            Type t = typeof(Overlay); float u = (float)typeof(Glass).GetField("u", Hidden).GetValue(Overlay); typeof(Glass).GetField("paint", Hidden).SetValue(Overlay, false); float w = 510 * u; object ruler = typeof(Glass).GetField("ruler", Hidden).GetValue(Overlay); typeof(Glass).GetField("g", Hidden).SetValue(Overlay, ruler);
            System.Reflection.MethodInfo first = t.GetMethod("First", Hidden), second = t.GetMethod("Second", Hidden), brief = t.GetMethod("Brief", Hidden), entry = t.GetMethod("Entry", Hidden), brk = typeof(Glass).GetMethod("Break", Hidden);
            foreach (Step s in guide.Steps)
            {
                foreach (System.Reflection.MethodInfo m in new System.Reflection.MethodInfo[] { first, second, brief }) { m.Invoke(Overlay, new object[] { s, 15 * u, 0f, w, true }); Cuts(m.Name + " " + s.Level + " " + s.Id); }
                entry.Invoke(Overlay, new object[] { "Level " + s.Level, s.Do, 15 * u, 0f, w, t.GetMethod("Before", Hidden).Invoke(Overlay, new object[] { s }) }); Cuts("Entry " + s.Level + " " + s.Id);
                brk.Invoke(Overlay, new object[] { s.Do, 21f, true, 300 * u, 3 }); brk.Invoke(Overlay, new object[] { s.Why, 14.5f, false, 300 * u, 2 }); Cuts("small " + s.Level + " " + s.Id);
                if (s.Take != null) for (int can = 0; can < 2; can++)
                {
                    Type st = t.GetNestedType("Stop", System.Reflection.BindingFlags.NonPublic); object stop = Activator.CreateInstance(st); st.GetField("Step").SetValue(stop, s); st.GetField("Node").SetValue(stop, Game.NodeOf(s.Take.Node)); st.GetField("Can").SetValue(stop, can == 1); string says = (string)t.GetMethod("Gives", Hidden, null, new Type[] { st }, null).Invoke(Overlay, new object[] { stop });
                    brk.Invoke(Overlay, new object[] { says, 14.5f, false, 484 * u, 3 }); Cuts("tree, first row " + s.Level + " " + s.Id); brk.Invoke(Overlay, new object[] { says, 13.5f, false, 484 * u, 1 }); Cuts("tree, small row " + s.Level + " " + s.Id + (can == 1 ? " now" : ""));
                }
                brk.Invoke(Overlay, new object[] { s.Do, 17.5f, true, 364 * u, 2 }); brk.Invoke(Overlay, new object[] { s.Why, 14.5f, false, 364 * u, 2 }); Cuts("pop-up " + s.Level + " " + s.Id);
            }
        }
        /// <summary>"wrong 35 34 late": 35 points of the build, 34 it doesn't have, wrong things on, 0 Spirit. "late": the question of a late start comes. "half": the log shows only a part of the tree.</summary>
        void Wrong(string v)
        {
            string[] p = v.Split(' '); int right = int.Parse(p[0]), wrong = int.Parse(p[1]); bool late = v.Contains("late"); Random r = new Random(4); HashSet<string> build = new HashSet<string>(); HashSet<int> have = new HashSet<int>(); have.Add(Game.ClassOf(guide.Build.Class).Start); foreach (Take t in guide.Build.Points) build.Add(Game.NodeOf(t.Node).Id); List<string> old = new List<string>(me.Points.Keys); me.Points.Clear(); me.Refunds.Clear();
            for (int k = 0; k < 40; k++) foreach (string id in old) { Game.Node n = Game.NodeOf(id); if (n.Asc.Length > 0) { me.Points[id] = Now; continue; } if (right > 0 && !have.Contains(n.Num) && n.Links.Exists(delegate(Game.Node x) { return have.Contains(x.Num); })) { have.Add(n.Num); me.Points[id] = Now; right--; } }
            for (int i = 0; i < wrong; i++) { List<Game.Node> could = new List<Game.Node>(); foreach (Game.Node n in Game.Nodes) if (!have.Contains(n.Num) && n.Asc.Length == 0 && !n.Quest && !n.Free && n.Type != 5 && n.Needs.Length == 0 && !build.Contains(n.Id) && !n.Id.StartsWith("oracle_") && !n.Id.StartsWith("voices_") && n.Links.Exists(delegate(Game.Node x) { return have.Contains(x.Num); })) could.Add(n); Game.Node y = could[r.Next(could.Count)]; have.Add(y.Num); me.Points[y.Id] = Now; }
            if (v.Contains("crown")) { foreach (string id in new List<string>(me.Points.Keys)) if (Game.NodeOf(id).Asc.Length > 0) me.Points.Remove(id); string asc = Game.AscendancyName(guide.Build.Ascendancy); HashSet<int> on = new HashSet<int>(); foreach (Game.Node n in Game.Nodes) if (n.Asc == asc && n.Type == 4) on.Add(n.Num); for (int i = 0; i < 4; i++) foreach (Game.Node n in Game.Nodes) if (n.Asc == asc && n.Type != 4 && !n.Free && !on.Contains(n.Num) && !build.Contains(n.Id) && n.Links.Exists(delegate(Game.Node q) { return on.Contains(q.Num); })) { on.Add(n.Num); me.Points[n.Id] = Now; break; } }
            me.PointsWhole = !v.Contains("half"); me.PointsAt = Now; me.PointsFrom = Sources.Pob; int count = 0; foreach (string id in me.Points.Keys) if (Game.NodeOf(id).Asc.Length == 0) count++; me.QuestPoints = Math.Max(0, count - me.Level + 1);
            if (v.Contains("half")) { int k = 0; foreach (string id in new List<string>(me.Points.Keys)) if (k++ < 30) me.TreeYes[id] = Now; } if (v.Contains("turn")) foreach (Step s in guide.Steps) if (s.Take != null && s.Take.Pick.Length > 0 && me.Points.ContainsKey(s.Take.Id)) me.Picks[s.Take.Id] = s.Level % 3 == 0 ? "Intelligence" : s.Take.Pick; if (v.Contains("sets")) me.SetUsed = "3/2";
            if (late) { me.Marks.Clear(); me.Shown.Clear(); me.Agreed = false; me.ToldLevel = 0; Seen s = new Seen(); s.Window = "inventory"; s.Empty.Add("Helmet"); s.Empty.Add("Belt"); s.Bases["Weapon"] = "Wooden Club"; s.Bases["Boots"] = "Rough Greaves"; GearCheck.Merge(me, s, guide.Build, Now); GemHave g = new GemHave(); g.Name = "Shield Charge"; g.Level = 5; g.Whole = true; g.From = Sources.Screen; g.At = Now; me.Gems.Add(g); me.Stats["spirit"] = new Known(0, Now, Sources.Screen); }
            Make();
        }
        /// <summary>Clicks the zone with this name.</summary>
        void Click(string name) { System.Collections.IList l = (System.Collections.IList)typeof(Glass).GetField("zones", Hidden).GetValue(Overlay); foreach (object z in l) if (((string)z.GetType().GetField("Name").GetValue(z)).StartsWith(name)) { ((Action)z.GetType().GetField("Do").GetValue(z))(); Said("clicked " + name); return; } string all = ""; foreach (object z in l) all += z.GetType().GetField("Name").GetValue(z) + ", "; Said("no zone " + name + ": " + all); }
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
        { Pics.Load(); Prices.Open(a[0] + "\\prices");
            Native.UseRealPixels(); Application.EnableVisualStyles(); List<string> files = new List<string>(a); files.RemoveAt(0); DemoHost h = new DemoHost(a[0], files.ToArray()); h.Overlay = new Overlay(h); h.updater = new Updater(a[0], delegate(Action x) { h.Overlay.BeginInvoke(x); }); h.Pops = new PopWindow(h); IntPtr make = h.Overlay.Handle, pop = h.Pops.Handle; h.Overlay.Appear(true); string orders = Path.Combine(a[0], "do.txt"); int slow = 0;
            Timer t = new Timer(); t.Interval = 50; t.Tick += delegate
            {
                if (++slow % 2 == 0) h.Pops.Tick(); if (slow % 40 == 0) { if (h.Overlay.Up) h.Overlay.KeepOnTop(); if (h.Pops.Up) Native.KeepOnTop(h.Pops.Handle); } if (!File.Exists(orders)) return; string[] l; try { l = File.ReadAllLines(orders); File.Delete(orders); } catch (IOException) { return; }
                foreach (string s in l) try { if (s.Length > 0) h.Do(s); } catch (Exception e) { h.Said("ERROR " + s + ": " + e); } h.Said("done");
            }; t.Start(); h.Said("ready"); Application.Run();
        }
    }
    static class Program { public static string PobFolder = "", Folder = "", Documents = "", LogFile = ""; public static void Say(string t) { File.AppendAllText(Path.Combine(Path.GetTempPath(), "demo-errors.txt"), t + "\n"); Console.WriteLine(t); } public static void Log(Exception e) { Say("ERROR " + e); } public static void Try(Action a) { try { a(); } catch (Exception e) { Log(e); } } }
}
