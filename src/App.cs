using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Build Guide for Path of Exile 2")]
[assembly: AssemblyProduct("Build Guide")]
[assembly: AssemblyDescription("Shows the next step of your build while you level. Reads the game's log file.")]
[assembly: AssemblyCopyright("This product isn't affiliated with or endorsed by Grinding Gear Games in any way.")]

namespace BuildGuide
{
    /// <summary>Puts the parts together. Everything here runs on the window thread, unless a comment says otherwise.</summary>
    sealed class App : ApplicationContext, IHost
    {
        readonly Settings set; readonly Overlay overlay; readonly PopWindow pops; readonly NotifyIcon tray; readonly SynchronizationContext ui; readonly KeyWatch keys; readonly PobWatch pob = new PobWatch(); readonly Stopwatch clock = Stopwatch.StartNew(); readonly System.Windows.Forms.Timer beat = new System.Windows.Forms.Timer();
        Shelf shelf; Roster roster; GameLog log; Guide guide; Updater updates; ToolStripMenuItem openItem, lockItem;

        public App(WaitHandle show, WaitHandle leave)
        {
            set = new Settings(Program.Folder); set.Version = Program.Version; if (!Program.Quiet) set.Up = true; set.Save(); rings = set.PopSound; Guide.Tips = set.Tips; if (set.WithWindows) Autostart(); overlay = new Overlay(this); pops = new PopWindow(this); IntPtr h = overlay.Handle; h = pops.Handle; ui = SynchronizationContext.Current; Journal.Diary = Program.Say;
            updates = new Updater(Program.Folder, OnWindow); updates.SetSource(set.UpdateFrom); updates.Changed += overlay.Redraw; updates.CloseWanted += Quit;
            string screens = ""; foreach (Screen x in Screen.AllScreens) screens += " " + x.Bounds.Width + "x" + x.Bounds.Height + "@" + x.Bounds.X + "," + x.Bounds.Y + (x.Primary ? "*" : ""); Program.Say("start " + Program.Version + " on " + DateTime.Now.ToString("yyyy-MM-dd") + ", administrator " + (Native.WeAreAdmin() ? "yes" : "no") + ", screens" + screens);
            if (!Program.Quiet) { fresh = true; Open(true); Speed.Add(Speed.Start, Speed.Age()); } tray = new NotifyIcon(); tray.Icon = Picture(SystemInformation.SmallIconSize); tray.Text = "Build Guide"; tray.ContextMenuStrip = Menu(); tray.DoubleClick += delegate { Open(true); }; tray.Visible = true; MenuTexts();
            keys = new KeyWatch(set); keys.Pressed += delegate(string which) { OnWindow(delegate { Key(which); }); }; keys.Copied += delegate { Point p = keys.CopiedAt; bool bag = keys.Open(KeyWatch.Bag); Behind("clipboard", delegate { ReadItem(p, bag); }); }; keys.Taken += delegate(int key) { OnWindow(delegate { NewKey(key); }); }; keys.Due += Due; keys.TreeShut += delegate { OnWindow(TreeGone); }; keys.Moved += delegate { OnWindow(delegate { hurry = Clock + 0.35; Beat(); }); }; keys.Holds += delegate { OnWindow(delegate { overlay.Hold(keys.Holding); }); }; own = new IntPtr[] { overlay.Handle, pops.Handle, IntPtr.Zero, overlay.Tips.Handle }; keys.Start();
            pob.Found += delegate(string file, DateTime at, PobFile f, bool fresh) { OnWindow(delegate { FromPob(file, at, f, fresh); }); }; beat.Interval = 100; beat.Tick += delegate { Program.Try(Beat); }; beat.Start();
            Behind("signals", delegate { WaitHandle[] w = { show, leave }; while (WaitHandle.WaitAny(w) == 0) OnWindow(delegate { Open(true); }); OnWindow(Quit); }); Behind("load", Load);
        }
        double Clock { get { return clock.Elapsed.TotalSeconds; } }
        /// <summary>For other threads: does it on the window thread, soon.</summary>
        void OnWindow(Action a) { ui.Post(delegate { Program.Try(a); }, null); }
        static void Behind(string name, Action a) { Thread t = new Thread(delegate() { Program.Try(a); }); t.IsBackground = true; t.Name = name; t.Start(); }
        /// <summary>In the background: builds, characters and what the program knows about the game. The overlay is already on the screen.</summary>
        void Load()
        {
            Pob.Documents = Program.Documents; Program.Try(delegate { Live.Open(Path.Combine(Program.Folder, "live")); }); Program.Try(delegate { Prices.Open(Path.Combine(Program.Folder, "prices")); }); Report.Open(Path.Combine(Program.Folder, "reports")); Program.Try(Options); Shelf s = new Shelf(Path.Combine(Program.Folder, "builds")); Roster r = new Roster(Path.Combine(Program.Folder, "characters")); Game.NodeOf(0); Game.AreaOf(""); Program.Try(Pics.Load);
            OnWindow(delegate { shelf = s; roster = r; roster.CurrentChanged += delegate { if (looking) Nobody.Marks.Clear(); looking = false; Choose(true); }; Program.Say("loaded: " + s.All.Count + " builds, " + r.All.Count + " characters"); FindLog(); }); Game.Gem(""); Game.Base(""); if (set.Look) { Look.Load(); using (Bitmap b = new Bitmap(800, 600)) Look.Read(b, null); } Clean();      // so that the first real look is quick. What was only needed for unpacking goes at once
        }

        // ---- the game's settings ----------------------------------------------------------------------------------
        string optionsFile; DateTime optionsAt;      // the file and its time when it was read last
        /// <summary>In the background. Reads the file when it is new or has changed: his keys for the four windows, and the dialogue option.</summary>
        void Options()
        {
            if (Live.Off("options")) return; string f = optionsFile ?? GameOptions.Find(); if (f == null || !File.Exists(f)) { optionsFile = null; return; } DateTime t = File.GetLastWriteTimeUtc(f); if (f == optionsFile && t == optionsAt) return; GameOptions o; try { o = GameOptions.Read(f); } catch (IOException) { return; }      // the game writes it right now: next time
            optionsFile = f; optionsAt = t; OnWindow(delegate { GameOptions.Last = o; Program.Say("game settings | " + o); Adopt(); });
        }
        void Adopt() { GameOptions o = GameOptions.Last; string was = set.GameKeys; if (o == null) return; bool news = o.Into(set); if (was != set.GameKeys) set.Save(); if (news && was.Length > 0) overlay.Say("I took over your new keys from the game", Tone.Good, 5); overlay.Redraw(); }

        // ---- the game's log -------------------------------------------------------------------------------------
        const string Reading = "Reading the log"; string logState = Reading, logWanted = ""; bool searching, caught; double searchedAt, followedAt;      // caught: the old part is read, from here on everything happens now
        /// <summary>The log he chose, or the one of the game Windows knows about. Looks in the background, and again every few seconds as long as there is none.</summary>
        void FindLog()
        {
            if (searching) return; searching = true; searchedAt = Clock; logWanted = set.LogFile; string own = Program.LogFile.Length > 0 ? Program.LogFile : set.LogFile;
            Behind("find", delegate { string f = null; try { f = own.Length > 0 && File.Exists(own) ? own : Program.LogFile.Length > 0 ? null : GameLog.Find(); } finally { OnWindow(delegate { searching = false; if (f != null) Follow(f); else if (log == null) { SayLog("Can't find the game's log. Start PoE2 once, or choose the file Client.txt."); if (!caught) Caught(); } }); } });
        }
        void Follow(string file)
        {
            if (log != null) { if (log.Path == file) return; log.Dispose(); } Program.Say("game log " + file); SayLog(Reading); lock (batches) batches.Clear(); caught = false; guide = null; followedAt = Clock; GameLog l = new GameLog(file, roster.LogAt(file)); l.Folder = Program.Folder; l.TalkSince = set.TalkAt; l.GameRuns = game != IntPtr.Zero; log = l;
            l.Lines += delegate(List<LogLine> x, bool live) { if (log == l) Enqueue(x, live); }; l.CaughtUp += delegate { if (log == l) Enqueue(null, false); }; l.Start();
        }
        bool checking;
        /// <summary>Has anything been missed? The log is compared with what is known about him, in the background, and a log that has gone silent is left for the one that is written now.</summary>
        void Compare()
        {
            if (!caught || log == null || checking) return; if (log.Newer != null && set.LogFile.Length == 0 && Program.LogFile.Length == 0) { Program.Say("another log is written now"); Follow(log.Newer); return; }
            Roster.LookBack k = roster.Due(log, false); if (k == null) return; checking = true; Behind("check", delegate { try { k.Read(); } finally { OnWindow(delegate { checking = false; Compared(k); }); } });
        }
        void Compared(Roster.LookBack k)
        {
            List<LogLine> lines = roster.Compare(k); if (lines.Count == 0 && !k.Repaired) return; dirty = fileDue = true; if (guide == null || guide.Me != k.Who) return; foreach (LogLine l in lines) guide.Happened(l, true); guide.Refresh(); guide.Beat();
        }
        void SayLog(string s) { if (logState == s) return; logState = s; if (s.Length > 0 && s != Reading) Program.Say("log: " + s); overlay.Redraw(); }

        sealed class Batch { public List<LogLine> Lines; public bool Live; public int At; public long Came; public double Older; }           // Lines null: the old part is done
        readonly Queue<Batch> batches = new Queue<Batch>(); bool pumping;
        /// <summary>On the log's thread.</summary>
        void Enqueue(List<LogLine> x, bool live) { Batch b = new Batch(); b.Lines = x; b.Live = live; b.Came = Stopwatch.GetTimestamp(); b.Older = log == null ? 0 : log.Gap; lock (batches) { batches.Enqueue(b); if (pumping) return; pumping = true; } OnWindow(Pump); }
        Batch newest;                                              // the lines that are being worked on right now, when the game has just written them
        /// <summary>Takes the lines in small portions, so that F5 and the pop-ups never wait for a long log.</summary>
        void Pump()
        {
            Stopwatch w = Stopwatch.StartNew();
            while (true)
            {
                Batch b; lock (batches) { if (batches.Count == 0) { pumping = false; return; } b = batches.Peek(); }
                newest = b.Live && caught ? b : null; if (b.Lines != null) while (b.At < b.Lines.Count) { LogLine l = b.Lines[b.At++]; Program.Try(delegate { Take(l, b.Live); }); if (w.ElapsedMilliseconds >= 12) { newest = null; OnWindow(Pump); return; } }
                lock (batches) batches.Dequeue(); if (b.Lines == null) Program.Try(Caught); else { dirty = true; if (caught && guide != null) Program.Try(guide.Beat); } newest = null;
            }
        }
        void Take(LogLine l, bool live)
        {
            if (l.What == What.Planner && set.Picked != Path.GetFileName(l.Id)) { set.Picked = Path.GetFileName(l.Id); if (caught) set.Save(); } bool noClass = guide != null && guide.Me.Class.Length == 0; Character c = roster.Take(l, live); if (c == null && guide != null && guide.Me != nobody && (l.What == What.Login || l.What == What.Open)) c = guide.Me; if (c == null || !caught || guide == null || guide.Me != c) return;      // a logout belongs to whoever is played: a fight in the middle of it isn't won
            if (noClass && !guide.Fits) { c.Build = ""; Choose(true); if (guide == null) return; }                   // a new character's class stands in the log with his second level
            if (l.What == What.Level) Program.Say("character " + Name(c)); if (l.What == What.Area) { Program.Say("area " + l.Id); if (live) { keys.AllClosed(); TreeGone(); } } if (l.What == What.Level || l.What == What.Take || l.What == What.Refund || l.What == What.RefundAll) fileDue = true; guide.Happened(l, live);
        }
        /// <summary>For the diary. Somebody who may be another player stays without a name there.</summary>
        static string Name(Character c) { return (c.Mine ? c.Name : "?") + " " + c.Class + " level " + c.Level; }
        void Caught()
        {
            if (!caught && !Program.Quiet && Clock < 60) Speed.Add(Speed.Ready, Speed.Age()); caught = true; set.Save(); if (log != null) Program.Say(log.Report()); OnlineOrNot(); if (updates.JustUpdated && !welcomed) { welcomed = true; overlay.Say(updates.State, Tone.Good, 8); } if (log != null) SayLog(log.State); foreach (Character c in roster.All) if (c != roster.Current && c.Mine && roster.LinesOf(c).Count > 0) { Build b = BuildOf(c); if (b != null && Game.BaseClass(c.Class) == b.Class) Make(b, c); }      // the others too: at the next start the old lines aren't read again
            Choose(false); if (!watching) { watching = true; pob.Use(PobFolder()); pob.Start(); } overlay.Redraw();
        }
        bool watching, welcomed;
        string PobFolder() { return Program.PobFolder.Length > 0 ? Program.PobFolder : set.PobFolder; }

        // ---- who is played, with which build ---------------------------------------------------------------------
        Character nobody; bool looking;                         // nobody: stands in as long as no log names a character. looking: he wants to see a build before he has the character for it
        Character Nobody { get { if (nobody == null) { nobody = new Character(); string f = Path.Combine(Program.Folder, "by hand.json"); Program.Try(delegate { if (File.Exists(f)) nobody = Character.Read(File.ReadAllText(f)); }); nobody.Name = ""; nobody.Mine = true; } return nobody; } }
        /// <summary>The guide for whoever is played now. A new one first gets the old lines about that character. anew: the facts about him may have changed.</summary>
        void Choose(bool anew)
        {
            if (!caught) return; Character c = looking || roster.Current == null ? set.Build.Length > 0 ? Nobody : null : roster.Current; Build b = c == null ? null : BuildOf(c); if (!anew && guide != null && guide.Me == c && guide.Build == b) { Kept(); return; }
            Guide g = null; if (b != null) { if (c == nobody) c.Class = b.Class; g = Make(b, c); if (c.Build != b.Id && g.Fits) { c.Build = b.Id; dirty = true; } g.Changed += delegate { if (guide == g) Changed(); }; if (c != nobody) g.Say += delegate(Popup x) { if (guide == g) PopUp(x); }; }      // the stand-in says nothing: the first real character would hear it all again
            bool other = guide == null || g == null || guide.Me != g.Me || guide.Build != g.Build; guide = g; Ready(); offer = null; fileDue = true; if (other) { waiting.Clear(); pops.Clear(); } if (c != null && c.Mine && c.Name.Length > 0 && set.Character != c.Name) { set.Character = c.Name; set.Save(); }
            if (other && c != null) { Program.Say("character " + Name(c)); if (b != null) Program.Say("build " + b.Id); } foreach (KeyValuePair<string, KeyValuePair<DateTime, PobFile>> s in new List<KeyValuePair<string, KeyValuePair<DateTime, PobFile>>>(strangers)) FromPob(s.Key, s.Value.Key, s.Value.Value, false); Changed(); Kept();
        }
        Guide Make(Build b, Character c) { Guide g = new Guide(b, c, delegate { return DateTime.Now; }); foreach (LogLine l in roster.LinesOf(c)) g.Happened(l, false); g.Beat(); return g; }
        /// <summary>His choice for this character. Without one: the build for that class, then the one he chose last. Nothing before he has chosen once: the first page tells him what the program reads.</summary>
        Build BuildOf(Character c)
        {
            Build b = shelf.Find(c.Build), last = shelf.Find(set.Build); if (b != null) return b; if (last == null) return null; string cls = Game.BaseClass(c.Class); if (last.Class == cls) return last; foreach (Build x in shelf.All) if (x.Class == cls) return x; return last;
        }
        string nowId = "";
        void Changed()
        {
            dirty = true; if (guide != null && guide.BuildLevel != fileLevel) fileDue = true; Step s = guide == null ? null : guide.Current; string id = s == null ? "-" : s.Id; if (id != nowId) { nowId = id; Program.Say("now " + id); }
            if (offer != null && offer.Verdict.Step != null && guide != null && guide.StateOf(offer.Verdict.Step) == State.Done) Wears(offer); overlay.Redraw();
        }

        // ---- pop-ups --------------------------------------------------------------------------------------------
        Popup showing; readonly List<Popup> waiting = new List<Popup>(); readonly HashSet<Popup> told = new HashSet<Popup>(); bool held;
        void PopUp(Popup p) { if (p == null || !set.Pops && !p.Now) return; if (!p.Now) { waiting.Add(p); Release(); return; } pops.Add(p); Shown(); }
        /// <summary>They wait while the game is behind another window, in a fight if he wants them only in town, and as long as it isn't clear that he is the one the log talks about. What had to wait comes as one summary, without what he has done by then. That there is only one at a time is up to the window.</summary>
        void Release()
        {
            if (waiting.Count == 0) return; IntPtr f = Native.Front(); Character me = Me; if (game != IntPtr.Zero && f != game && !Native.IsOurs(f) || me != null && (!me.Mine || set.PopTown && !Game.Safe(me.Area))) { held = true; return; }
            List<Popup> l = new List<Popup>(waiting); waiting.Clear(); if (held) { Popup one = Guide.Merge(l); l.Clear(); if (one != null) l.Add(one); } held = false; foreach (Popup p in l) pops.Add(p); Shown();
        }
        /// <summary>Has another one come on the screen? The diary and the sound go with it, once: one that made room for an answer comes back later.</summary>
        void Shown()
        {
            pops.Tick(); Popup p = pops.Showing; if (p == showing) return; showing = p; if (p == null || !told.Add(p)) return; if (newest != null && !p.Now) Speed.Add(Speed.Pop, newest.Older + Speed.Since(newest.Came)); List<string> l = new List<string>(); foreach (PopLine x in p.Lines) l.Add(x.Text); Program.Say("popup " + p.Id + " | " + p.Title + " | " + string.Join(" ; ", l.ToArray())); if (set.PopSound && !p.Now) Program.Try(Ding.Play);
        }
        static Popup Short(string id, string title, Tone tone, params string[] lines) { Popup p = new Popup(); p.Id = id; p.Title = title; p.Tone = tone; p.Now = true; foreach (string s in lines) if (s.Length > 0) p.Lines.Add(new PopLine(Kind.Item, s, "", null)); return p; }
        /// <summary>A short answer to a key or a click: in the overlay, or as a pop-up while that is closed.</summary>
        void Answer(string text, Tone tone) { if (overlay.Up) overlay.Say(text, tone, 4); else { Popup p = Short("answer", text, tone); p.Seconds = 3; PopUp(p); } }

        // ---- ten times a second ----------------------------------------------------------------------------------
        double topAt, gameAt, savedAt, drawnAt, unseenAt, hurry, optionsLook, sampleAt = 20, sayAt = 600; bool dirty, fresh, called, hides; IntPtr game, calledAt;
        void Beat()
        {
            double now = Clock; IntPtr f = Native.Front(); if (f != game && Native.IsGame(f)) GameIs(f); else if (now - gameAt > 1) { gameAt = now; if (!Native.IsGame(game)) GameIs(Native.FindGame()); }
            Program.Try(Compare); if (guide != null) Program.Try(guide.Beat); Ready(); Tidy(now); Visible(f, now); if (asking.Length > 0 && (now - askedAt > 12 || !overlay.Up)) AskKey("");      // he went on playing instead
            Release(); Shown(); if (now - topAt > 2) { topAt = now; if (overlay.Up && !Native.IsOurs(f)) overlay.KeepOnTop(); } if (now - drawnAt > 30) { drawnAt = now; overlay.Redraw(); }      // "3 minutes ago" gets older too
            if (caught && log == null && now - searchedAt > 3) FindLog(); if (log != null && (caught || log.State.Length > 0)) { SayLog(log.State); if (!caught && now - followedAt > 5) Caught(); } if (dirty && now - savedAt > 1) { dirty = false; savedAt = now; Save(); } if (fileDue && now - wroteAt > 3) WriteFile(false);
            Fetched(now); Online(now); Reports(now); overlay.Hold(keys.Holding); if (now - optionsLook > 20) { optionsLook = now; if (shelf != null) eye.Do(Options); } if (now > sampleAt) { sampleAt = now + 10; Speed.Sample(); } if (now > sayAt) { sayAt = now + 1800; Program.Say("speed | " + Speed.Text(" | ")); }
            bool plays = f == game && game != IntPtr.Zero; if (log != null) log.Poll = plays || !caught ? 50 : game != IntPtr.Zero ? 200 : 500; int pause = now < hurry ? 40 : plays || overlay.Up || pops.Up ? 100 : 250; if (beat.Interval != pause) beat.Interval = pause;      // a window that comes to the front wakes it at once
        }
        void Save() { if (roster != null) roster.SaveAll(); if (nobody != null && !looking && nobody.Marks.Count > 0) Settings.Write(Path.Combine(Program.Folder, "by hand.json"), nobody.Write()); }
        void GameIs(IntPtr g)
        {
            if (g == game) return; game = g; if (g == IntPtr.Zero) { hides = false; if (log != null) log.GameRuns = false; waiting.Clear(); pops.Clear(); keys.AllClosed(); TreeGone(); Program.Say("the game is gone"); overlay.Redraw(); return; }
            if (log != null) log.GameRuns = true; hides = Native.HidesItsKeys(g); Rectangle a = Native.AreaOf(g); Program.Say("game found: " + a.Width + "x" + a.Height + "@" + a.X + "," + a.Y + ", window class " + Native.ClassOf(g) + ", hides its keys " + (hides ? "yes" : "no")); if (hides) Open(true); if (caught && set.LogFile.Length == 0) FindLog(); overlay.Redraw();      // with two installations the one that has just started has the newest log
        }

        // ---- when the overlay is on the screen -------------------------------------------------------------------
        // It belongs to the game: while the game is closed, minimised or behind another window it goes away, and comes back by itself.
        // Called by hand (F5, tray, second start), it comes anyway and stays until he goes to another window. Right after the start (fresh) he
        // wants to see it whatever is in front, until he is in the game for the first time.
        void Open(bool on) { overlay.Stay(); set.Up = on; called = on; calledAt = Native.Front(); unseenAt = Clock; if (on != overlay.Up) Appear(on); if (openItem != null) openItem.Checked = on; }
        void Appear(bool on) { overlay.Appear(on); Program.Say(on ? "overlay up" : "overlay away"); }
        void Visible(IntPtr front, double now)
        {
            if (called && front != calledAt) called = false; if (front == game && game != IntPtr.Zero) fresh = false; if (fresh || called || fetch != null || Belongs(front)) unseenAt = now; bool on = (set.Up || overlay.Visiting) && now - unseenAt < 0.2; if (on != overlay.Up) Appear(on);
        }
        bool Belongs(IntPtr front)
        {
            if (game == IntPtr.Zero) return false; if (front == game || Native.IsOurs(front)) return true; if (Native.IsIconic(game)) return false; if (Native.IsDesktop(front)) return true; Rectangle r = Native.RectOf(front); r.Inflate(-12, -12); return !r.IntersectsWith(overlay.Bounds);       // a maximised window reaches a few pixels into the next screen
        }

        // ---- keys -----------------------------------------------------------------------------------------------
        void Key(string which)
        {
            Program.Say("key " + which); if (which == "open") { Open(!overlay.Up); return; } if (which == "done") { Done(); return; } if (!overlay.Up) Open(true);
            if (which == "big") overlay.Flip(); else { set.Locked = !set.Locked; SettingsChanged(); if (!set.Locked) overlay.Say("Unlocked. Drag it anywhere", Tone.Info, 4); }
        }
        void Done()
        {
            if (offer != null && offer.Popup == pops.Showing) { Wears(offer); return; } if (guide == null) return; if (guide.Late != null || !guide.Me.Mine) { Open(true); return; }
            Step s = guide.Current; if (s == null) { Answer("Nothing to tick right now", Tone.Info); return; } guide.Tick(s, Sources.You); Answer("Done: " + s.Do, Tone.Good);
        }
        string asking = ""; double askedAt;
        public string AskingKey { get { return asking; } }
        public void AskKey(string which) { asking = which; askedAt = Clock; keys.Ask(which.Length > 0); overlay.Redraw(); }
        void NewKey(int key)
        {
            string w = asking; if (w.Length == 0) return; if (key == 0) { AskKey(""); return; } string no = Refused(key, w); if (no.Length > 0) { overlay.Say(no, Tone.Warning, 6); AskKey(w); return; }
            if (w == "bag") set.KeyBag = key; if (w == "skills") set.KeySkills = key; if (w == "sheet") set.KeySheet = key; if (w == "tree") set.KeyTree = key; if (w == "open") set.KeyOpen = key; if (w == "lock") set.KeyLock = key; if (w == "done") set.KeyDone = key; if (w == "big") set.KeyBig = key; AskKey(""); MenuTexts(); SettingsChanged(); overlay.Say(Settings.KeyName(key) + " it is", Tone.Good, 3);
        }
        /// <summary>Why this key can't be one of ours, or "".</summary>
        string Refused(int key, string which)
        {
            if (Array.IndexOf(KeyWatch.Windows, which) >= 0) return ""; int vk = key & 0xFFFF; bool alone = (key & (Settings.Ctrl | Settings.Alt)) == 0; if (vk == (int)Keys.F6) return "F6 belongs to your DPS meter. Take another key"; if ((key & Settings.Ctrl) != 0 && (vk == 'C' || vk == 'V')) return Settings.KeyName(key) + " is for copying. Take another key"; if ((key & Settings.Alt) != 0 && (vk == (int)Keys.F4 || vk == (int)Keys.Tab)) return "Windows needs that one. Take another key";
            if (alone && (vk >= 0x30 && vk <= 0x5A || vk == (int)Keys.Space || vk == (int)Keys.Return || vk == (int)Keys.Tab || vk == (int)Keys.Back)) return "You type and play with that key. Add Ctrl, or take an F key";
            int[] have = { set.KeyOpen, set.KeyLock, set.KeyDone, set.KeyBig }; for (int i = 0; i < 4; i++) if (have[i] == key && KeyWatch.Names[i] != which) return Settings.KeyName(key) + " is already in use here. Take another key"; return "";
        }

        // ---- Ctrl+C on an item ------------------------------------------------------------------------------------
        sealed class Offer { public Item Item; public Verdict Verdict; public Popup Popup; } Offer offer;      // the last item that is worth wearing
        /// <summary>In the background, after the game has put something on the clipboard. Chat text and the like is dropped here. mouse: where it was, bag: the inventory was open.</summary>
        void ReadItem(Point mouse, bool bag)
        {
            if (Live.Off("items")) return;
            string t = TextCopied(); if (string.IsNullOrEmpty(t) || t.Length > 20000) return; Item item = ItemText.Parse(t); bool foreign = item == null && ItemText.Foreign(t); if (item != null || foreign) OnWindow(delegate { Judge(item, bag ? SlotAt(mouse) : null); });
        }
        /// <summary>The slot of the open inventory that lies there, or null. What he copies there he wears.</summary>
        string SlotAt(Point p) { Rectangle a = Native.AreaOf(game); if (a.IsEmpty) return null; string s = Look.SlotAt(p.X - a.X, p.Y - a.Y, a.Width, a.Height); return string.IsNullOrEmpty(s) ? null : s; }
        void Judge(Item item, string at)
        {
            if (item == null) { PopUp(Short("language", "Set the game to English", Tone.Info, "The item check only reads English item texts.")); return; } if (guide == null || !guide.Me.Mine) { PopUp(Short("no build", guide == null ? "Choose a build first" : "Is this you?", Tone.Info, guide == null ? "" : "Answer the question in the overlay first.")); return; }
            Verdict v = ItemCheck.Judge(item, guide, at); if (v == null) return; Program.Say("item " + v.Word + " | " + (item.Name.Length > 0 ? item.Name : item.Base)); Popup p = v.AsPopup(); p.Now = true; offer = null; if (v.Mine && v.Slot.Length > 0) { Wear(v.Slot, item); guide.Refresh(); }      // the item he wears, perhaps with new runes
            if ((v.WearIt || v.Unsure) && v.Slot.Length > 0) { offer = new Offer(); offer.Item = item; offer.Verdict = v; offer.Popup = p; if (p.Lines.Count > 2) p.Lines.RemoveRange(2, p.Lines.Count - 2); p.Lines.Add(new PopLine(Kind.Item, (v.WearIt ? "Put it on? Press " : "Do you wear it? Press ") + Settings.KeyName(set.KeyDone), "Then it counts as worn", null)); if (p.Seconds <= 0) p.Seconds = Math.Max(15, set.PopSeconds); } PopUp(p);
        }
        void Wear(string slot, Item i) { GearCheck.Wear(guide.Me, slot, i, Sources.Copy, DateTime.Now); dirty = true; }
        /// <summary>He wears it: from now on other items are compared with this one.</summary>
        void Wears(Offer o)
        {
            offer = null; Wear(o.Verdict.Slot, o.Item); Step s = o.Verdict.Step; if (s != null && guide.StateOf(s) != State.Done) guide.Tick(s, Sources.Copy); guide.Refresh(); if (showing == o.Popup) pops.Clear(); Answer("You wear " + (o.Item.Name.Length > 0 ? o.Item.Name : o.Item.Base), Tone.Good);
        }

        // ---- one picture when he opens or closes a window of the game -----------------------------------------------
        // GGG allows one picture for each key he presses. Which presses get one is decided in Keys.cs. Nothing here runs by itself or by a clock, and a picture is read at once and thrown away.
        // The game takes a closed window away in its next frame, so the picture for the closing press is taken right on the key thread, into memory that lies ready, and only of the part where the window is.
        volatile bool ready; Film spare; IntPtr[] own; int taken; readonly Worker eye = new Worker("picture"), brain = new Worker("look");      // ready: it is known who plays, with which build. taken: pictures since the start
        /// <summary>So many milliseconds after the press the window is drawn, also at 30 frames a second. The tree is a whole new screen, so it gets twice the time.</summary>
        static int Drawn(Tap t) { return t.What == "opens" && (t.Windows & KeyWatch.Tree) != 0 ? 600 : 300; }
        void Ready() { wholeTree = guide == null || TreeCheck.Needed(guide.Me); keys.TreeAtOnce = wholeTree && guide != null; ready = set.Look && !Live.Off("look") && caught && guide != null && guide.Me != nobody && guide.Me.Mine && guide.Fits; }
        /// <summary>Every window of this press is switched off from the page.</summary>
        static Live.Stop Off(Tap t) { Live.Stop s = Live.Find("look"); if (s != null) return s; for (int i = 0; i < KeyWatch.Windows.Length; i++) if ((t.Windows & 1 << i) != 0) { s = Live.Find(KeyWatch.Windows[i]); if (s == null) return null; } return s; }
        double offAt = -9999, whyAt = -9999; string whyFor = "";
        /// <summary>He opened a window of the game and nothing is read, because the build is for another class. Without a word it looks as if the program were broken. Once in ten minutes for each character.</summary>
        void WhyNot()
        {
            Live.Stop off = Live.Find("look", "bag", "skills", "sheet", "tree"); if (off != null) { if (set.Look && Clock - offAt > 600) { offAt = Clock; overlay.Say(Live.Said(off), Tone.Info, 9); } return; }
            Character c = roster == null || !caught ? null : roster.Current; if (!set.Look || guide == null || c == null || c == nobody || c.Class.Length == 0 || Game.BaseClass(c.Class) == guide.Build.Class) return; if (whyFor == c.Name && Clock - whyAt < 600) return; whyFor = c.Name; whyAt = Clock; overlay.Say("This build is for a " + guide.Build.Class + ", so I don’t read the windows of " + c.Name + ", your " + c.Class, Tone.Info, 9);
        }
        /// <summary>On the key thread.</summary>
        void Due(Tap t)
        {
            if (Off(t) != null) { if (t.What == "opens") OnWindow(WhyNot); return; } if (!ready) { if (t.What == "opens") OnWindow(WhyNot); return; } if (!t.Later) { Shoot(t); OnWindow(delegate { Develop(t); }); return; }
            eye.Do(delegate
            {
                for (int left; !t.Off && (left = Drawn(t) - (int)t.Age) > 0; ) Thread.Sleep(Math.Min(left, 25)); bool aside = false; if (!t.Off && Native.Front() == t.Game) ui.Send(delegate { aside = Aside(t); }, null);
                try { if (aside) Native.NextPictures(2); if (t.Off) t.Lost = "he pressed another key first"; else if (Native.Front() != t.Game) t.Lost = "the game isn't in front any more"; else Shoot(t); }
                finally { if (aside) OnWindow(delegate { if (overlay.Up) Native.ShowQuietly(overlay.Handle, true); if (pops.Up) Native.ShowQuietly(pops.Handle, true); }); }
                OnWindow(delegate { Develop(t); });
            });
        }
        /// <summary>The one picture for this press. For a closing window only its part of the screen, and what our own windows cover there isn't known then. The window of his DPS meter counts like one of ours.</summary>
        void Shoot(Tap t)
        {
            Rectangle a = Native.AreaOf(t.Game); if (a.IsEmpty) { t.Lost = "the game's window is gone"; return; } if (t.Later) own[2] = Native.FindWindow(null, "Party DPS"); Film f = Interlocked.Exchange(ref spare, null); if (f != null && (f.W != a.Width || f.H != a.Height)) { f.Dispose(); f = null; } if (f == null) f = new Film(a.Width, a.Height);
            t.After = t.Age; bool ok = f.Take(a, t.Later ? new Rectangle(0, 0, a.Width, a.Height) : Part(t.Windows, a.Size), own); t.Took = t.Age - t.After; if (ok) Speed.Add(Speed.Shot, t.Took); t.Taken = DateTime.Now; t.No = Interlocked.Increment(ref taken); Program.Say("picture " + t.No + " " + t.Key + " " + t.What); if (ok) t.Film = f; else { f.Dispose(); t.Lost = "Windows didn't give it"; }
        }
        /// <summary>Where these windows stand: the inventory on the right, skills and character on the left, and of the tree the strip at the top with its title and the points.</summary>
        static volatile bool wholeTree = true;      // his points are to be read too. Not when all of them are known and nothing has changed since: then the strip with the points to spend is enough
        static Rectangle Part(int windows, Size s)
        {
            if ((windows & KeyWatch.Tree) != 0) return new Rectangle(0, 0, s.Width, (int)(s.Height * (wholeTree ? 0.778 : 0.153))); int wide = Math.Min(s.Width / 2, (int)Math.Ceiling(s.Height * 0.62)); bool right = (windows & KeyWatch.Bag) != 0, left = (windows & ~KeyWatch.Bag) != 0; int x = left ? 0 : s.Width - wide; return new Rectangle(x, 0, (right ? s.Width : wide) - x, (int)(s.Height * 0.845));
        }
        /// <summary>When one of our windows lies over what is to be read, it steps aside while the picture is taken: about a twentieth of a second. Of the tree that is only the title and the points to spend, or the whole of it when it isn't known yet.</summary>
        bool Aside(Tap t)
        {
            Rectangle a = Native.AreaOf(t.Game), p = Part(t.Windows, a.Size), q = Rectangle.Empty; if ((t.Windows & KeyWatch.Tree) != 0) { double u = a.Height / 1440.0; p = new Rectangle((int)(a.Width / 2 - 190 * u), 0, (int)(380 * u), (int)(70 * u)); q = new Rectangle((int)(a.Width - 290 * u), 0, (int)(290 * u), (int)(166 * u)); q.Offset(a.Location); if (wholeTree) p = Part(t.Windows, a.Size); } p.Offset(a.Location);
            bool any = overlay.Tips.Up; overlay.Tips.Away(); foreach (Glass w in new Glass[] { overlay, pops }) if (w.Up && (w.Bounds.IntersectsWith(p) || w.Bounds.IntersectsWith(q))) { any = true; Native.ShowQuietly(w.Handle, false); } return any;
        }
        /// <summary>Reads the picture in the background, one after the other, and throws it away.</summary>
        void Develop(Tap t)
        {
            if (t.Film == null) { Program.Say("no picture for " + t.Key + " " + t.What + ": " + t.Lost); return; } if (guide == null || !ready) { Keep(t.Film); return; } Character me = guide.Me; Dictionary<string, List<string>> wanted = Wanted(); bool keep = set.LookKeep;
            brain.Do(delegate
            {
                Seen s = null; double ms = 0; StringBuilder log = new StringBuilder(); Size z = new Size(t.Film.W, t.Film.H);
                try { using (Bitmap b = t.Film.Ready(Part(KeyWatch.Bag, z), Part(KeyWatch.Skills, z), new Rectangle(0, 0, z.Width, (int)(z.Height * 0.778)))) { Stopwatch w = Stopwatch.StartNew(); s = Look.Read(b, wanted, log); ms = w.Elapsed.TotalMilliseconds; if (s.Window.Length > 0) Speed.Add(s.Window == "tree" ? Speed.Tree : Speed.Read, ms); if (s.Window.Length > 0 && !Live.Off("report")) { gameShot = Report.Jpeg(b, 1600); gameShotAt = t.Taken; } if (keep && (s.Window.Length > 0 || t.What == "opens")) Look.Study(b, Path.Combine(Program.Folder, "pictures")); } }
                finally { Keep(t.Film); t.Film = null; if (s != null) { seenLast = s; seenLastAt = t.Taken; } string doubt = s == null ? "" : Doubt(t, s, log); OnWindow(delegate { if (s != null && guide != null && guide.Me == me) Saw(t, s, ms, doubt); }); }
            });
        }
        /// <summary>The memory lies ready for the next picture as long as a window is open.</summary>
        void Keep(Film f) { if (f != null && keys.Open(0)) f = Interlocked.Exchange(ref spare, f); if (f != null) f.Dispose(); }
        double openAt; int cleaned; long tidy = 1L << 40;      // openAt: when a window was last open. cleaned: pictures up to the last cleaning. tidy: bytes in use after it
        /// <summary>When no window has been open for some seconds, everything that was only there for the pictures goes. Once, in the background, and only when there were some: he plays, and this program has to stay small.</summary>
        void Tidy(double now)
        {
            if (keys.Open(0) || brain.Busy) { openAt = now; return; } if (spare != null) Keep(Interlocked.Exchange(ref spare, null)); if (now - openAt < 8 || taken == cleaned || taken - cleaned < 12 && GC.GetTotalMemory(false) < tidy + (24 << 20)) return;
            cleaned = taken; brain.Do(Clean);
        }
        void Clean() { Look.Rest(); GC.Collect(); tidy = GC.GetTotalMemory(false); using (Process p = Process.GetCurrentProcess()) Program.Say("memory " + (tidy >> 20) + " MB for what I know, " + (p.PrivateMemorySize64 >> 20) + " MB in all, " + (p.WorkingSet64 >> 20) + " MB of them in use, after " + taken + " pictures"); }
        /// <summary>The uniques the build wears around this level, and those he is known to wear: slot, then names.</summary>
        Dictionary<string, List<string>> Wanted()
        {
            Dictionary<string, List<string>> d = new Dictionary<string, List<string>>(); int l = guide.Me.Level; Action<string, string> add = delegate(string slot, string name) { List<string> n; if (!d.TryGetValue(slot, out n)) d[slot] = n = new List<string>(); if (!n.Contains(name)) n.Add(name); };
            foreach (Wear w in guide.Build.Gear) if (w.Unique && !w.RuneOnly && w.Level <= l + 2 && (w.Until == 0 || w.Until >= l - 5)) add(w.Slot, w.Name); foreach (Worn w in guide.Me.Gear.Values) { Item i = ItemText.Parse(w.Text); if (i != null && i.Rarity == "Unique" && i.Name.Length > 0) add(w.Slot, i.Name); } return d;
        }

        // ---- what a picture has shown ------------------------------------------------------------------------------
        readonly int[] missed = new int[KeyWatch.Windows.Length]; bool invited; readonly HashSet<string> doubts = new HashSet<string>();      // missed: how often the key was pressed and this window not seen, since the last time it was. invited: the Tree page came up by itself since the game's tree is open
        /// <summary>Which windows are open, as bits of KeyWatch.</summary>
        static int Windows(Seen s) { int n = 0; foreach (string w in s.Open) n |= w == "inventory" ? KeyWatch.Bag : w == "skills" ? KeyWatch.Skills : w == "sheet" ? KeyWatch.Sheet : w == "tree" ? KeyWatch.Tree : 0; return n; }
        /// <summary>Only what is certain comes here. Whose windows they are, Roster has to say first: the log may not have named anybody yet, and he has more than one character.</summary>
        void Saw(Tap t, Seen s, double ms, string doubt)
        {
            DateTime at = t.Taken; int seen = Windows(s), covers = t.Later ? KeyWatch.Every : (t.Windows & KeyWatch.Tree) != 0 ? KeyWatch.Tree : t.Windows; keys.Shown(t, seen, covers); List<string> news = new List<string>();
            for (int i = 0; i < missed.Length; i++) if ((seen & 1 << i) != 0) missed[i] = 0; else if (t.What == "opens" && seen == 0 && (t.Windows & 1 << i) != 0) missed[i]++;
            bool his = seen == 0 || roster.Shown(s, at) && guide != null && guide.Me == roster.Current; if (his && seen != 0) news = Over(s, at, t.What == "holds");      // here it can turn out that he plays the other one
            string all = string.Join(", ", news.ToArray()); Program.Say("look " + (s.Window.Length > 0 ? s.Window : "-") + " " + ms.ToString("0") + " ms | " + KeyWatch.Called(t.Windows) + (t.What == "opens" ? " opening" : t.What == "closes" ? " closing" : " held") + " | " + Found(s) + " | " + (!his ? "kept: it doesn't fit, the log hasn't said yet who plays" : all.Length > 0 ? "new: " + all : "nothing new") + " | " + s.Why + " | picture " + t.No + ", " + (t.Later ? "" : "at most ") + (t.After + t.Gap).ToString("0") + " ms after the key, taken in " + t.Took.ToString("0") + " ms" + (doubt.Length > 0 ? " | " + doubt : ""));
            if (his && seen != 0) Taken(all); if (t.What == "closes" && !t.Later && (t.Windows & KeyWatch.Tree) != 0) TreeGone(); else if ((seen & KeyWatch.Tree) == 0) { if (seen != 0 || (covers & KeyWatch.Tree) != 0) TreeGone(); } else if (guide != null && set.TreeOpen && !invited && keys.Sure(KeyWatch.Tree) && ToSpend(s)) { overlay.Visit("Tree"); if (overlay.Visiting) { invited = true; Program.Say("tree page up by itself"); } }
            overlay.Redraw();
        }
        /// <summary>Takes over what a picture has shown into the character who is played: GearCheck, GemCheck and Quests do that and say what is new. held: a picture for Ctrl, Alt or Shift, points it couldn't read don't take away those that are known.</summary>
        List<string> Over(Seen s, DateTime at, bool held)
        {
            Character me = guide.Me; int seen = Windows(s); List<string> news = new List<string>(); Action<Func<List<string>>> take = delegate(Func<List<string>> f) { Program.Try(delegate { news.AddRange(f()); }); };
            if ((seen & KeyWatch.Bag) != 0) { take(delegate { return GearCheck.Merge(me, s, guide.Build, at); }); take(delegate { return Quests.Merge(me, s, at); }); me.WornAt = at; if (s.BagSeen) me.BagAt = at; } if ((seen & KeyWatch.Skills) != 0) { take(delegate { return GemCheck.Merge(me, s, at); }); me.SkillsAt = at; } if ((seen & KeyWatch.Tree) != 0 && (s.Points >= 0 || !held)) { me.TreeAt = at; me.TreePoints = s.Points; }
            if ((seen & KeyWatch.Tree) != 0 && s.NodesSeen) { bool knew = me.PointsWhole; take(delegate { return TreeCheck.Merge(me, s, at); }); me.TreeFull = at; string hint = TreeCheck.Hint(me); if (!me.PointsWhole && hint.Length > 0) overlay.Say(hint + "Then press Ctrl", Tone.Info, 9); else if (!knew && me.PointsWhole) overlay.Say("I know your whole tree now", Tone.Good, 5); }
            foreach (KeyValuePair<string, double> p in s.Stats) { Known old; if (!me.Stats.TryGetValue(p.Key, out old) || old.Value != p.Value) news.Add(Sheet.Name(p.Key) + " " + p.Value); me.Stats[p.Key] = new Known(p.Value, at, Sources.Screen); } return news;
        }
        /// <summary>After one or more pictures were taken over. Also without news: that something is still as it was says something too.</summary>
        void Taken(string news) { dirty = true; if (news.Length > 0) { Journal.Write(guide.Me, "seen: " + news, Sources.Screen); fileDue = true; } Program.Try(guide.Refresh); }
        /// <summary>Pictures from before the log had named him: now it is clear whose windows they were.</summary>
        void Kept()
        {
            if (guide == null || guide.Me != roster.Current) return; List<string> news = new List<string>(); int n = 0; foreach (KeyValuePair<DateTime, Seen> w in roster.Waiting()) { n++; news.AddRange(Over(w.Value, w.Key, false)); } if (n == 0) return;
            string all = string.Join(", ", news.ToArray()); Program.Say("taken over now: " + n + " pictures | " + (all.Length > 0 ? "new: " + all : "nothing new")); Taken(all); overlay.Redraw();
        }
        /// <summary>Points for one weapon set only count when the build has a point for him now: many keep some of those for good, and the page mustn't come up every time because of them.</summary>
        bool ToSpend(Seen s) { return s.Points > 0 || s.Points < 0 && guide.PointsToSpend > 0 || s.SetPoints > 0 && guide.Now(9).Exists(delegate(Step x) { return x.Take != null && !x.Take.Out; }); }
        /// <summary>The game's passive tree is closed: the page that came up with it goes again.</summary>
        void TreeGone() { invited = false; if (!overlay.Visiting) return; overlay.Leave(); Program.Say("tree page away again"); }
        /// <summary>For the diary: what stood in the picture.</summary>
        static string Found(Seen s)
        {
            List<string> l = new List<string>(); foreach (KeyValuePair<string, string> p in s.Worn) l.Add(p.Key + "=" + p.Value); foreach (KeyValuePair<string, string> p in s.Bases) l.Add(p.Key + ": " + p.Value); if (s.Empty.Count > 0) l.Add("empty: " + string.Join(", ", s.Empty.ToArray())); if (s.Unsure.Count > 0) l.Add("not known: " + string.Join(", ", s.Unsure.ToArray()));
            foreach (GemHave g in s.Gems) l.Add(g.Name + " " + (g.Level > 0 ? "level " + g.Level : "level ?") + (g.Set > 0 ? " set " + (g.Set == 3 ? "1+2" : g.Set.ToString()) : "") + (g.Whole ? " (" + string.Join(", ", g.Supports.ConvertAll<string>(GemCheck.Show).ToArray()) + (g.Free > 0 ? (g.Supports.Count > 0 ? ", " : "") + g.Free + " free" : "") + ")" : "")); foreach (BagThing b in s.Bag) l.Add("bag: " + b.Name + (b.Level > 0 ? " level " + b.Level : "") + (b.Count > 1 ? " x" + b.Count : ""));
            if (s.Window == "tree") l.Add("points " + (s.Points < 0 ? "?" : s.Points.ToString()) + (s.SetPoints < 0 ? "" : ", for weapon sets " + s.SetPoints)); return string.Join("; ", l.ToArray());
        }
        /// <summary>When something in the picture couldn't be made out: how close it was, once for each kind of trouble. He sends the diary when something is wrong, and then it has to show why.</summary>
        string Doubt(Tap t, Seen s, StringBuilder log)
        {
            string k = s.Window.Length == 0 ? t.What == "opens" ? "none " + KeyWatch.Called(t.Windows) : "" : s.Window == "tree" ? s.Points < 0 ? "points" : "" : string.Join(",", s.Unsure.ToArray()); foreach (GemHave g in s.Gems) if (g.Level == 0 || !g.Whole || g.Supports.Contains("?")) k += "|" + g.Name + g.Level + g.Whole + string.Join(",", g.Supports.ToArray());
            if (k.Length == 0 || doubts.Count > 40 || !doubts.Add(k)) return ""; List<string> l = new List<string>(); foreach (string x in log.ToString().Split('\n')) { string y = x.Trim(); if ((y.Contains(" ?") || s.Window.Length == 0 && y.Length > 0) && l.Count < 9) l.Add(y.Length > 170 ? y.Substring(0, 170) : y); } return l.Count == 0 ? "" : "why: " + string.Join(" / ", l.ToArray());
        }

        // ---- Path of Building ------------------------------------------------------------------------------------
        readonly Dictionary<string, KeyValuePair<DateTime, PobFile>> strangers = new Dictionary<string, KeyValuePair<DateTime, PobFile>>(); readonly HashSet<string> refused = new HashSet<string>();      // imported characters the log hasn't named yet, and files he was told about once
        /// <summary>Only a character that was imported counts, and only for the one with that name. A planned build is left alone.</summary>
        void FromPob(string file, DateTime at, PobFile f, bool fresh)
        {
            string name = f.Real ? Imported : Path.GetFileName(file); if (!f.Imported) { if (fresh) Program.Say("pob " + name + " | a planned build"); return; } Character c = null; foreach (Character x in roster.All) if (Pob.Belongs(f, x.Name)) c = x;
            if (c == null) { strangers[file] = new KeyValuePair<DateTime, PobFile>(at, f); if (fresh) Program.Say("pob " + name + " | a character the log hasn't named"); return; } strangers.Remove(file); if (at <= c.PobAt) return; if (!f.Real && c.PobFile == Imported) { Program.Say("pob " + name + " | " + (Pob.Adds(f, c) ? "same as the import, a few numbers more" : "changed since the import: a plan")); dirty = true; overlay.Redraw(); return; }
            string why = Pob.Into(f, c, at, name); dirty = true; Program.Say("pob " + name + (why.Length > 0 ? " | " + why : "")); if (guide != null && guide.Me == c) { fileDue = true; guide.Refresh(); } if (why.Length == 0) refused.Remove(file); if (fresh && (why.Length == 0 || refused.Add(file))) PopUp(why.Length > 0 ? Short("pob", "Not taken over from Path of Building", Tone.Info, why) : Short("pob", c.Name + " is up to date", Tone.Good, Brought(f) + " from Path of Building")); overlay.Redraw();
        }
        /// <summary>What was in it: "Gear, runes, gems, points and quests".</summary>
        static string Brought(PobFile f)
        {
            List<string> l = new List<string>(); if (f.Gear.Count > 0) l.Add("gear"); if (f.Real && f.Gear.Count > 0) l.Add("runes"); if (f.Gems.Count > 0) l.Add("gems"); if (f.Tree.Nodes.Count > 0) l.Add("points"); if (f.Rewards.Count > 0) l.Add("quests"); if (l.Count == 0) return "Only your level";
            string s = l.Count == 1 ? l[0] : string.Join(", ", l.ToArray(), 0, l.Count - 1) + " and " + l[l.Count - 1]; return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
        const string Imported = PobLive.Name;      // his last import was the game's own answer, not a saved build
        public string PobState { get { Character c = Me; if (c != null && c.PobFile.Length > 0) return c.PobFile == Imported ? "imported " + Ago(c.PobAt) : c.PobFile + ", " + Ago(c.PobAt); return pob.Folder == null ? "no Path of Building folder found" : "nothing yet"; } }
        static string Ago(DateTime at) { TimeSpan t = DateTime.Now - at; if (t.TotalMinutes < 1) return "just now"; if (t.TotalMinutes < 60) return Many(t.TotalMinutes, "minute"); if (t.TotalHours < 24) return Many(t.TotalHours, "hour"); return Many(t.TotalDays, "day"); }
        static string Many(double n, string what) { return (int)n + " " + what + ((int)n == 1 ? "" : "s") + " ago"; }

        // ---- builds ---------------------------------------------------------------------------------------------
        public void UseBuild(string id)
        {
            Build b = shelf == null ? null : shelf.Find(id); if (b == null) return; set.Build = id; set.Save(); OnlineOrNot(); Character c = Me; if (c != null) c.Build = id; dirty = true; Choose(false); overlay.Redraw();
        }
        public void RemoveBuild(string id) { if (shelf == null || !shelf.Remove(id)) return; if (set.Build == id) { set.Build = shelf.All.Count > 0 ? shelf.All[0].Id : ""; set.Save(); } if (guide != null && guide.Build.Id == id) { guide.Me.Build = ""; Choose(true); } overlay.Redraw(); }
        /// <summary>The button, not the key: this may read the clipboard because he asked for it.</summary>
        public void LoadFromClipboard()
        {
            Behind("clipboard", delegate
            {
                string t = TextCopied(), wrong = "", page = t == null ? "" : Fetch.Page(t, out wrong); OnWindow(delegate
                {
                    if (page.Length > 0 && Live.Off("fetch")) overlay.Say(Live.Said(Live.Find("fetch")), Tone.Warning, 9); else if (page.Length > 0) { fetch = new Fetch(page, DateTime.UtcNow, Fetch.Places()); Program.Say("build page opened"); OpenPage(); } else if (wrong.Length > 0) overlay.Say(wrong, Tone.Warning, 7); else Pasted(t);
                });
            });
        }
        readonly List<string> pasted = new List<string>(); string pastedAs = "";      // .build texts he has pasted one after the other that are stages of one build, and the build made of them
        void Pasted(string t)
        {
            if (t != null && pasted.Contains(t)) { overlay.Say("You have pasted this one already", Tone.Info, 5); return; } List<string> l = new List<string>(); if (t != null && pasted.Count > 0 && pasted.TrueForAll(delegate(string p) { return Shelf.Belong(p, t); })) l.AddRange(pasted); string old = l.Count > 0 ? pastedAs : ""; if (t != null) l.Add(t);
            LoadBuild(delegate { if (t == null) throw new FormatException("Another program holds the clipboard. Try again"); return l.ToArray(); }, "", delegate(Build b) { pasted.Clear(); pasted.AddRange(l); pastedAs = b.Id; fetch = null; if (old.Length > 0 && old != b.Id) shelf.Remove(old); if (l.Count > 1) overlay.Say(l.Count + " stages joined: " + b.Name, Tone.Good, 7); else if (t.TrimStart('\uFEFF', ' ', '\r', '\n', '\t').StartsWith("{", StringComparison.Ordinal)) overlay.Say("Loaded: " + b.Name + ". More stages? Paste them the same way", Tone.Good, 9); }, delegate { string[] n = new string[l.Count]; for (int i = 0; i < n.Length; i++) n[i] = ""; return n; });
        }
        // Maxroll doesn't allow programs to read its pages. So he opens it, he downloads, and this only finds the files
        Fetch fetch; double fetchLook; bool fetching; public Fetch Fetch { get { return fetch; } }
        public void OpenPage() { if (fetch == null) return; try { using (Process.Start(fetch.Url)) { } } catch (Exception e) { Program.Log(e); overlay.Say("Your browser didn't open. Open the link yourself", Tone.Warning, 8); } overlay.Redraw(); }      // only an address that Fetch.Page has checked
        public void StopFetch() { fetch = null; if (overlay.Up) Open(true); overlay.Redraw(); }      // the browser is in front: the overlay stays until he goes to another window
        void Fetched(double now)
        {
            Fetch f = fetch; if (f == null || fetching || now - fetchLook < 1) return; fetchLook = now; if ((DateTime.UtcNow - f.Since).TotalMinutes > Fetch.Minutes) { StopFetch(); return; }
            fetching = true; eye.Do(delegate { List<string> l = null; try { l = f.Look(); } finally { OnWindow(delegate { fetching = false; if (l == null || fetch != f || string.Join("|", l.ToArray()) == string.Join("|", f.Files.ToArray())) return; f.Files = l; Program.Say("build files found: " + l.Count); overlay.Redraw(); }); } });
        }
        public void LoadFetched()
        {
            Fetch f = fetch; if (f == null || f.Files.Count == 0) return; List<string> l = new List<string>(f.Files); string[] names = new string[l.Count]; LoadBuild(delegate { string[] n, t = Fetch.Read(l, out n); Array.Resize(ref names, n.Length); n.CopyTo(names, 0); return t; }, f.Url, delegate(Build b) { if (fetch == f) fetch = null; Open(true); overlay.Say("Loaded: " + b.Name, Tone.Good, 5); }, delegate { return names; });
        }
        public void LoadFromFile()
        {
            string[] f = Pick("A build: .build of the game (several parts at once are fine), or .xml from Path of Building", "Builds|*.build;*.xml;*.txt|All files|*.*", true, null); if (f == null) return; string[] n = new string[f.Length];
            for (int i = 0; i < f.Length; i++) { n[i] = Path.GetFileNameWithoutExtension(f[i]); if (f[i].EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && !Pob.IsBuildName(f[i])) { overlay.Say("That file holds your Path of Building login, not a build", Tone.Warning, 6); return; } }
            LoadBuild(delegate { string[] t = new string[f.Length]; for (int i = 0; i < f.Length; i++) t[i] = File.ReadAllText(f[i]); return t; }, n);
        }
        /// <summary>Reads and works it out in the background: big codes take a moment.</summary>
        void LoadBuild(Func<string[]> read, params string[] names) { LoadBuild(read, "", null, delegate { return names; }); }
        /// <summary>page: where the files come from, for a build that doesn't say it itself. names are asked for after reading.</summary>
        void LoadBuild(Func<string[]> read, string page, Action<Build> good, Func<string[]> names)
        {
            Behind("build", delegate
            {
                Build b = null; string wrong = ""; try { string[] t = read(); b = Shelf.From(t, names()); if (page.Length > 0 && b.SourceUrl.Length == 0) b.SourceUrl = page; } catch (FormatException e) { wrong = e.Message; } catch (IOException e) { wrong = "The file can't be read right now"; Program.Log(e); } catch (Exception e) { wrong = "This build can't be read"; Program.Log(e); }
                OnWindow(delegate { if (b == null) { Program.Say("build not loaded: " + wrong); overlay.Say(wrong, Tone.Warning, 7); return; } shelf.Keep(b); UseBuild(b.Id); Choose(true); if (good != null) good(b); else overlay.Say("Loaded: " + b.Name, Tone.Good, 5); overlay.Redraw(); });
            });
        }
        /// <summary>What is on the clipboard, read once. Only while another program holds it, so that nothing could be read, it tries again for a moment. Null: no luck.</summary>
        static string TextCopied() { for (int i = 0; i < 25; i++) { string t = Native.ReadClipboard(); if (t != null) return t; Thread.Sleep(15); } return null; }

        // ---- the game's own .build file ---------------------------------------------------------------------------
        bool fileDue; int fileLevel; double wroteAt = -10; string fileState = "not written yet", written = "";
        public string GameFileState { get { return !set.GameFile ? "off" : written.Length == 0 || !fileState.StartsWith("written", StringComparison.Ordinal) ? fileState : fileState + (string.Equals(written, set.Picked, StringComparison.OrdinalIgnoreCase) ? ", picked in the game" : ", not picked in the game yet"); } }
        public void WriteGameFile() { WriteFile(true); overlay.Say(fileState.StartsWith("written", StringComparison.Ordinal) ? written + " is " + fileState : fileState, Tone.Info, 6); }
        void WriteFile(bool asked)
        {
            fileDue = false; wroteAt = Clock; if (Live.Off("file")) { fileState = "switched off for now"; return; } if (guide == null || !guide.Fits || !set.GameFile && !asked || !guide.Me.Mine || guide.Me.Name == Roster.NewName || guide.Me == nobody && (looking || log != null)) return; string dir = BuildFile.Folder(); if (dir == null) { fileState = "PoE2's folder for builds isn't there"; return; }
            Character me = new Character(); me.Name = guide.Me.Name; me.Class = guide.Me.Class; me.Level = fileLevel = guide.BuildLevel;      // 64 until he begins the big change: up to then the game's tree has to mark the old points
            try { written = Path.GetFileName(BuildFile.Write(guide.Build, me, dir)); fileState = "written " + DateTime.Now.ToString("H:mm"); } catch (IOException e) { fileState = e.Message; Program.Log(e); } catch (UnauthorizedAccessException e) { fileState = "Windows doesn't allow it"; Program.Log(e); }
        }

        // ---- windows that take the keyboard ------------------------------------------------------------------------
        TypeWindow typing; bool picking;
        public void TypeStats()
        {
            if (typing != null) { typing.Activate(); return; } Character c = Me; if (c == null) return; IntPtr back = Native.Front(); bool hand = c == nobody; Dictionary<string, Known> known = new Dictionary<string, Known>(c.Stats); if (hand) known["level"] = new Known(c.Level, DateTime.Now, Sources.You);
            typing = new TypeWindow(c.Name.Length > 0 ? "The numbers of " + c.Name : "Your numbers", known, delegate(Known k) { return Ago(k.At); }, hand, Settings.Between(Screen.PrimaryScreen.Bounds.Height / 1080f, 0.8f, 3f)); typing.Icon = Picture(SystemInformation.IconSize);
            typing.Typed += delegate(Dictionary<string, double> v) { foreach (KeyValuePair<string, double> p in v) if (p.Key == "level") c.Level = (int)p.Value; else c.Stats[p.Key] = new Known(p.Value, DateTime.Now, Sources.You); dirty = true; Program.Say("typed " + v.Count + " numbers"); if (guide != null) guide.Refresh(); overlay.Redraw(); };
            typing.FormClosed += delegate { typing = null; Back(back); }; typing.Show(); typing.Activate();
        }
        // ---- a report ------------------------------------------------------------------------------------------------
        ReportWindow problem; volatile byte[] gameShot; DateTime gameShotAt, seenLastAt; volatile Seen seenLast; bool sending, askedRepaired; double againAt;      // gameShot: the last picture of the game that a key press has made, small, only in memory. A report never makes a new one
        public void Problem()
        {
            if (problem != null) { problem.Activate(); return; } if (Live.Off("report")) { overlay.Say(Live.Said(Live.Find("report")), Tone.Info, 8); return; }
            IntPtr back = Native.Front(); Character me = Me; List<string> names = new List<string>(); if (roster != null) foreach (Character c in roster.All) names.Add(c.Name); names.Add(set.Character); names.AddRange(Report.Named(Path.Combine(Program.Folder, "log.txt"))); Func<string, string> clean = Report.Cleaner(names, me == null ? "" : me.Name, Environment.UserName); Report.Draft d = new Report.Draft(); string page = ""; Rectangle s = Screen.PrimaryScreen.Bounds;
            Program.Try(delegate { using (Bitmap b = overlay.Photo(clean, out page)) d.Shot = Report.Png(b); }); string crash = Report.LastCrash(); d.Crash = crash.Length > 0; if (d.Crash) { string e = crash.Substring(crash.IndexOf('\n') + 1); d.Cause = Report.CauseOf(e); d.Errors = clean("Crash in version " + crash); } else d.Errors = clean(Program.Errors());
            d.Facts.Put("version", Program.Version).Put("build", guide == null ? "none" : guide.Build.BuiltIn ? guide.Build.Name : "loaded: " + guide.Build.Name).Put("class", me == null ? "" : me.Class).Put("level", me == null ? "" : me.Level.ToString()).Put("page", page).Put("area", me == null ? "" : me.Area).Put("screen", s.Width + "x" + s.Height + (game == IntPtr.Zero ? ", game not open" : "")).Put("size", set.Size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)); foreach (string key in new List<string>(d.Facts.Keys)) d.Facts[key] = clean((string)d.Facts[key]);
            d.Speed = Speed.Text("\n"); Program.Try(delegate { d.State = Report.StateOf(me, guide == null ? null : guide.Build, set, seenLast, seenLastAt, clean); }); d.Diary = Report.Tail(Path.Combine(Program.Folder, "log.txt"), clean);
            problem = new ReportWindow(d, gameShot, Ago(gameShotAt), Settings.Between(s.Height / 1080f, 0.8f, 3f)); problem.Icon = Picture(SystemInformation.IconSize); problem.FormClosed += delegate { problem = null; Back(back); }; problem.Submitted += delegate(Report.Draft x) { x.Text = clean(x.Text); SendReport(x); }; problem.Show(); problem.Activate();
        }
        void SendReport(Report.Draft d)
        {
            overlay.Say("Sending your report", Tone.Info, 30); if (d.Crash) Report.CrashTold(); Behind("report", delegate
            {
                int n; Report.Went w = Report.Submit(d, out n); OnWindow(delegate { againAt = Clock + 300; if (w == Report.Went.Sent) overlay.Say("Thank you. Your report arrived, number " + n, Tone.Good, 8); else if (w == Report.Went.Refused) overlay.Say("The report couldn’t be sent", Tone.Warning, 8); else overlay.Say(w == Report.Went.Full ? "Enough reports for today. This one goes out tomorrow" : "No connection right now. Your report goes out by itself later", Tone.Info, 8); });
            });
        }
        /// <summary>Reports that are still waiting, every ten minutes. And once after the start: is one of his reports repaired in this version?</summary>
        void Reports(double now)
        {
            if (!caught || sending || now < againAt || Live.Off("report")) return; if (againAt == 0) { againAt = now + 20; if (Report.LastCrash().Length > 0) overlay.Say("It crashed last time. A click on the small flag up here reports it", Tone.Warning, 15); return; } againAt = now + 600; bool ask = !askedRepaired; askedRepaired = true; if (!ask && !Report.Waiting) return; sending = true;
            Behind("reports", delegate { int sent = 0; List<int> done = new List<int>(); try { if (Report.Waiting) sent = Report.Again(); if (ask) done = Report.Repaired(); } finally { OnWindow(delegate { sending = false; if (done.Count > 0) overlay.Say("The problem you reported is fixed in this version. Thank you", Tone.Good, 12); else if (sent > 0) overlay.Say("Your report has arrived now", Tone.Good, 6); }); } });
        }
        static void Back(IntPtr window) { if (Native.IsGame(window)) Native.SetForegroundWindow(window); }
        /// <summary>A normal Windows window to choose a file or a folder, above the overlay. Afterwards the game has the keyboard again.</summary>
        string[] Pick(string title, string filter, bool many, string folder)
        {
            if (picking) return null; picking = true; IntPtr back = Native.Front();
            try
            {
                using (Form top = new Form())
                {
                    top.TopMost = true; top.ShowInTaskbar = false; top.StartPosition = FormStartPosition.CenterScreen; top.FormBorderStyle = FormBorderStyle.None; top.Size = new Size(1, 1); IntPtr make = top.Handle;
                    if (filter == null) using (FolderBrowserDialog d = new FolderBrowserDialog()) { d.Description = title; d.ShowNewFolderButton = false; d.SelectedPath = folder ?? ""; return d.ShowDialog(top) == DialogResult.OK ? new string[] { d.SelectedPath } : null; }
                    using (OpenFileDialog d = new OpenFileDialog()) { d.Title = title; d.Filter = filter; d.Multiselect = many; d.InitialDirectory = folder ?? ""; return d.ShowDialog(top) == DialogResult.OK ? d.FileNames : null; }
                }
            }
            finally { picking = false; Back(back); }
        }
        public void ChooseLog() { string[] f = Pick("Client.txt in the logs folder of Path of Exile 2", "The game's log|Client.txt|Text files|*.txt", false, log == null ? null : Path.GetDirectoryName(log.Path)); if (f == null) return; set.LogFile = f[0]; SettingsChanged(); }
        public void ChoosePobFolder() { string[] f = Pick("The folder where Path of Building keeps your builds", null, false, pob.Folder); if (f == null) return; set.PobFolder = f[0]; SettingsChanged(); }

        // ---- a newer version -------------------------------------------------------------------------------------
        public Updater Updater { get { return updates; } }
        /// <summary>Goes online by itself only after he has seen the first page, which says so.</summary>
        void OnlineOrNot() { updates.ByItself = set.UpdateCheck && set.Build.Length > 0; }
        public void PasteSource()
        {
            Behind("clipboard", delegate { string t = TextCopied() ?? ""; OnWindow(delegate { string wrong = t.Trim().Length == 0 ? "Copy the address of the GitHub page first" : updates.SetSource(t); if (wrong.Length > 0) { overlay.Say(wrong, Tone.Warning, 7); return; } set.UpdateFrom = updates.Source; set.Save(); updates.Check(); overlay.Say("Updates come from github.com/" + updates.Source + ". Only use a page you trust", Tone.Info, 8); }); });      // the program from there runs on his PC
        }

        // ---- build fixes and the emergency switch ----------------------------------------------------------------
        double liveAt = -1; bool online; readonly List<KeyValuePair<Build, string>> arrived = new List<KeyValuePair<Build, string>>();
        /// <summary>Some seconds after the start and every 15 minutes, in the background and under the same switch as the updates.</summary>
        void Online(double now)
        {
            if (arrived.Count > 0) TakeOver(now); if (!updates.ByItself || !caught || online) return; if (liveAt < 0) liveAt = now + 5; if (now < liveAt) return; liveAt = now + 900; online = true; bool cost = set.LivePrices && !Live.Off("prices"); string from = updates.Source; List<Build> have = new List<Build>(shelf.All);
            Behind("live", delegate { Live.News n = null; bool dearer = false; try { n = Live.Look(from, have); if (cost) dearer = Prices.Look(from); } finally { OnWindow(delegate { online = false; if (n != null) Heard(n); if (dearer) overlay.Redraw(); }); } });
        }
        void Heard(Live.News n)
        {
            for (int i = 0; i < n.Builds.Count; i++) { Build b = n.Builds[i]; arrived.RemoveAll(delegate(KeyValuePair<Build, string> x) { return x.Key.Id == b.Id; }); arrived.Add(new KeyValuePair<Build, string>(b, n.Notes[i])); }
            if (n.On.Count > 0) { overlay.Say(n.On[0].Name + " works again", Tone.Good, 8); offAt = -9999; } if (n.Off.Count > 0) overlay.Say(Live.Said(n.Off[0]), Tone.Info, 12); fileDue = true; Ready(); overlay.Redraw();
        }
        /// <summary>His own build changes only while he is in a town or away from the game, never in a fight. His progress stays: it hangs on the steps, not on the file.</summary>
        void TakeOver(double now)
        {
            bool his = guide != null && arrived.Exists(delegate(KeyValuePair<Build, string> x) { return x.Key.Id == guide.Build.Id; }); if (his && game != IntPtr.Zero && Native.Front() == game && !(guide.Me != nobody && Game.Safe(guide.Me.Area))) return;
            string note = ""; foreach (KeyValuePair<Build, string> x in arrived) { shelf.Swap(x.Key); if (his && x.Key.Id == guide.Build.Id) note = x.Value; Program.Say("live | " + x.Key.Id + " in use"); } arrived.Clear(); if (his) { Choose(true); overlay.Say("Your build got a fix" + (note.Length > 0 ? ": " + note : ""), Tone.Good, 10); } overlay.Redraw();
        }

        // ---- small orders ---------------------------------------------------------------------------------------
        /// <summary>Only pages of the game's own site: a link can come out of a build file somebody made. In the background, a browser can take a second to start. When it doesn't, the link is copied.</summary>
        public void Browse(string link)
        {
            if (!link.StartsWith("https://www.pathofexile.com/", StringComparison.Ordinal)) { Copy(link, "Copied. Paste it into your browser."); return; }
            Behind("browser", delegate { bool ok = true; try { using (Process.Start(link)) { } } catch (Exception e) { Program.Log(e); ok = false; } OnWindow(delegate { if (ok) overlay.Say("Opened in your browser", Tone.Good, 4); else Copy(link, "Your browser didn’t open. The link is copied, paste it there"); }); });
        }
        public void Copy(string text, string said)
        {
            IntPtr h = overlay.Handle; Behind("copy", delegate { bool ok = false; for (int i = 0; i < 25 && !ok; i++) { ok = Native.WriteClipboard(h, text); if (!ok) Thread.Sleep(20); } OnWindow(delegate { overlay.Say(ok ? said : "Another program holds the clipboard. Try again", ok ? Tone.Good : Tone.Warning, 5); }); });
        }
        bool inRun, rings;
        public void SettingsChanged()
        {
            if (set.PopSound != rings) { rings = set.PopSound; if (rings) Program.Try(Ding.Play); } Adopt(); set.Save(); Guide.Tips = set.Tips; Ready(); if (log != null) log.TalkSince = set.TalkAt; OnlineOrNot(); overlay.ApplyLock(); MenuTexts(); if (set.Up != overlay.Up && set.Up) Open(true); if (set.LogFile != logWanted) { logWanted = set.LogFile; searchedAt = -10; FindLog(); } pob.Use(PobFolder()); if (set.WithWindows != inRun) Autostart(); if (set.GameFile && written.Length == 0) fileDue = true; if (!set.Pops) waiting.Clear(); overlay.Redraw();
        }
        /// <summary>One entry for this user, no administrator needed. Started that way the program stays out of sight until the game is open.</summary>
        void Autostart()
        {
            inRun = set.WithWindows; try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) { if (set.WithWindows) k.SetValue("PoE2 Build Guide", "\"" + Application.ExecutablePath + "\" --quiet"); else k.DeleteValue("PoE2 Build Guide", false); } Program.Say("start with Windows " + (inRun ? "on" : "off")); }
            catch (UnauthorizedAccessException e) { Program.Log(e); } catch (IOException e) { Program.Log(e); } catch (System.Security.SecurityException e) { Program.Log(e); }
        }
        static Icon Picture(Size size) { using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico")) return s == null ? Icon.ExtractAssociatedIcon(Application.ExecutablePath) : new Icon(s, size); }
        ContextMenuStrip Menu()
        {
            ContextMenuStrip m = new ContextMenuStrip(); openItem = new ToolStripMenuItem("", null, delegate { Open(!overlay.Up); }); lockItem = new ToolStripMenuItem("", null, delegate { Key("lock"); }); m.Items.Add(openItem); m.Items.Add(lockItem); m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Folder with progress and diary", null, delegate { Program.Try(delegate { using (Process.Start("explorer.exe", "\"" + Program.Folder + "\"")) { } }); }); m.Items.Add("Report a problem", null, delegate { Program.Try(Problem); }); m.Items.Add("Quit", null, delegate { Quit(); }); return m;
        }
        void MenuTexts() { if (openItem == null) return; openItem.Text = "Show the overlay (" + Settings.KeyName(set.KeyOpen) + ")"; openItem.Checked = overlay.Up; lockItem.Text = "Lock it, so clicks go to the game (" + Settings.KeyName(set.KeyLock) + ")"; lockItem.Checked = set.Locked; }

        // ---- what the windows may ask -----------------------------------------------------------------------------
        static readonly Character[] None = new Character[0]; static readonly Build[] NoBuilds = new Build[0];
        public Settings Set { get { return set; } } public Guide Guide { get { return guide; } } public DateTime Now { get { return DateTime.Now; } }
        public Character Me { get { return !caught ? null : guide != null ? guide.Me : roster.Current; } } public bool MeSure { get { return roster != null && (roster.Sure || guide != null && guide.Me == nobody); } }
        public IList<Character> Characters { get { return caught ? (IList<Character>)roster.All : None; } } public IList<Build> Builds { get { return shelf == null ? (IList<Build>)NoBuilds : shelf.All; } }
        /// <summary>Everything the program learns from, how old it is, and what he can do about it. Asked about once a second while that page is open.</summary>
        public IList<Sight> Sights
        {
            get
            {
                List<Sight> l = new List<Sight>(); Character me = Me; bool plays = game != IntPtr.Zero; Action<string, string, bool, string, string> add = delegate(string id, string name, bool good, string state, string hint) { Sight s = new Sight(); s.Id = id; s.Name = name; s.Good = good; s.State = state; s.Hint = good ? "" : hint; l.Add(s); };
                DateTime at = log == null ? DateTime.MinValue : log.LastLineAt; if (log != null && at == DateTime.MinValue && File.Exists(log.Path)) at = File.GetLastWriteTime(log.Path); string last = at == DateTime.MinValue ? "No line yet" : "Last line " + Ago(at);
                add("log", "The game’s log", LogState.Length == 0 && plays, LogState == Reading ? Reading : plays ? last : "The game isn't open. " + last, LogState == Reading ? "" : LogState);
                if (caught && log != null) add("check", "Double check", roster.CheckedAt != DateTime.MinValue && roster.Doubt.Length == 0, roster.CheckedAt == DateTime.MinValue ? "Not yet" : roster.CheckSaid + ", " + Ago(roster.CheckedAt), roster.Doubt);
                const string Where = "“Output Dialogue To Chat” in the game: Options, UI, near the bottom."; bool said = GameOptions.Last != null && GameOptions.Last.Talk == 1, off = GameOptions.Last != null && GameOptions.Last.Talk == 0; if (log != null) add("talk", "What people say", log.TalkOn || said, log.TalkOn || said ? "On" : off ? "Off in the game’s settings" : log.TalkOff ? "Off: nobody’s words reach the log" : set.TalkDone ? "You switched it on. Nobody has spoken yet" : "Nobody has spoken yet", off && !set.TalkDone ? "Switch on " + Where + " Then most quests tick themselves." : set.TalkDone && (log.TalkOff || off && optionsAt.ToLocalTime() > set.TalkAt) ? "Look again, was it saved? " + Where : log.TalkOff ? "Switch on " + Where + " Then most quests tick themselves." : set.TalkDone ? "" : "Is this on? " + Where + " Then most quests tick themselves.");
                if (Live.Off("look") && set.Look) add("look", "Your game windows", false, "Switched off for now", ""); else add("look", "Your game windows", set.Look && me != null && me.WornAt != DateTime.MinValue && me.SkillsAt != DateTime.MinValue, !set.Look ? "Off" : WhatSeen(me), !set.Look ? "Switch on “Look at my game windows”, then gear, gems and points tick themselves." : me == null || me.WornAt == DateTime.MinValue ? Once(0, "inventory", set.KeyBag, "gear ticks itself") : Once(1, "skills window", set.KeySkills, "gems tick themselves"));
                add("pob", "Path of Building", me != null && me.PobFile.Length > 0, PobState, "You don’t need it. If you have it anyway: its Import button brings everything at once.");
                bool there = fileState.StartsWith("written", StringComparison.Ordinal), picked = there && string.Equals(written, set.Picked, StringComparison.OrdinalIgnoreCase); add("file", "Points on the game’s tree", set.GameFile && picked, GameFileState, !set.GameFile ? "" : there ? "Pick “" + Path.GetFileNameWithoutExtension(written) + "” once in the game’s passive tree, then it marks your next points." : "");
                if (Disk.Failed) add("save", "Your progress", false, "Can't be saved", "Windows doesn't let the program write into its folder. Is the disk full?"); return l;
            }
        }
        /// <summary>"Inventory 2 minutes ago, skills 3 hours ago. Not yet: character, tree".</summary>
        static string WhatSeen(Character me)
        {
            if (me == null) return "Nothing seen yet"; DateTime sheet = DateTime.MinValue; Known k; foreach (string x in new string[] { "str", "dex", "int", "fire", "cold", "lightning", "chaos" }) if (me.Stats.TryGetValue(x, out k) && k.From == Sources.Screen && k.At > sheet) sheet = k.At; DateTime[] at = { me.WornAt, me.SkillsAt, sheet, me.TreeAt }; string[] name = { "inventory", "skills", "character", "tree" };
            List<string> yes = new List<string>(), no = new List<string>(); for (int i = 0; i < 4; i++) if (at[i] == DateTime.MinValue) no.Add(name[i]); else yes.Add(name[i] + " " + Ago(at[i])); if (yes.Count == 0) return "Nothing seen yet"; string s = string.Join(", ", yes.ToArray()); return char.ToUpperInvariant(s[0]) + s.Substring(1) + (no.Count > 0 ? ". Not yet: " + string.Join(", ", no.ToArray()) : "");
        }
        string Once(int window, string name, int key, string then) { return key <= 0 ? "The game has no key for your " + name + ". Give it one in the game’s options." : missed[window] > 1 ? "You pressed " + Settings.KeyName(key) + ", but no " + name + " was seen. Choose your own key for it in Settings." : "Press " + Settings.KeyName(key) + " in the game once, then " + then + "."; }
        public string LogState { get { return hides ? "PoE2 runs as administrator, so Windows hides its keys from this program. Start PoE2 the normal way." : logState; } }
        /// <summary>"": nobody yet, only to look at a build.</summary>
        public void UseCharacter(string name) { if (!caught) return; looking = name.Length == 0; if (!looking) roster.Use(name); Choose(false); }
        public void ForgetCharacter(string name) { if (!caught) return; roster.Forget(name); Choose(false); }
        public void Hide() { Open(false); }
        bool leaving;
        public void Quit()
        {
            if (leaving) return; leaving = true; Program.Say("quit"); Program.Say("speed | " + Speed.Text(" | ")); beat.Stop(); set.Save(); Program.Try(Save); keys.Stop(); pob.Stop(); if (log != null) { Program.Say(log.Report()); log.Dispose(); } if (roster != null) Program.Try(roster.Finish); tray.Visible = false; tray.Dispose(); ExitThread();
        }
    }

    /// <summary>One thread for all jobs of one kind, one after the other. A new thread for each picture would take memory that comes back late.</summary>
    sealed class Worker
    {
        readonly Queue<Action> jobs = new Queue<Action>(); volatile bool busy; public bool Busy { get { return busy; } }
        public Worker(string name) { Thread t = new Thread(Run, 512 * 1024); t.IsBackground = true; t.Name = name; t.Start(); }
        public void Do(Action a) { lock (jobs) { jobs.Enqueue(a); busy = true; Monitor.Pulse(jobs); } }
        void Run() { while (true) { Action a; lock (jobs) { while (jobs.Count == 0) { busy = false; Monitor.Wait(jobs); } a = jobs.Dequeue(); } Program.Try(a); } }
    }

    static class Program
    {
        public static string Folder = "", LogFile = "", PobFolder = "", Documents = ""; public static bool Quiet;      // all from the command line. Quiet: started with Windows
        public const string Version = Made.Version;

        [STAThread]
        static int Main(string[] a)
        {
            int code; if (Updater.First(a, out code)) return code;            // only a self test, or an update that was broken off is put right
            Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PoE2BuildGuide"); Quiet = Array.IndexOf(a, "--quiet") >= 0;
            for (int i = 0; i + 1 < a.Length; i++) { if (a[i] == "--folder") Folder = a[i + 1]; if (a[i] == "--logfile") LogFile = a[i + 1]; if (a[i] == "--pobfolder") PobFolder = a[i + 1]; if (a[i] == "--documents") Documents = a[i + 1]; }
            Native.UseRealPixels(); string name = "PoE2BuildGuide-" + Folder.ToLowerInvariant().GetHashCode(); Mutex one = null; bool first = false; try { one = new Mutex(true, name, out first); } catch (UnauthorizedAccessException) { }
            // Another version is still open, from before an update: the one just started is the one he wants, so the other one saves and closes. The same version only shows itself.
            if (!first && one != null && new Settings(Folder).Version != Version) { Signal(name + "-leave"); first = Mine(one, 4000) || KillOther() && Mine(one, 4000); }
            if (!first) { if (!Quiet && !Signal(name + "-show")) MessageBox.Show("Build Guide is already running. Look for its icon next to the clock.", "Build Guide"); return 0; }
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-show"), leave = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-leave"))
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Log(e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e) { Exception x = e.ExceptionObject as Exception; if (x != null) { Log(x); if (e.IsTerminating) Report.Crashed(x); } };
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new App(show, leave)); GC.KeepAlive(one);
            }
            return 0;
        }
        static bool Mine(Mutex m, int wait) { try { return m.WaitOne(wait); } catch (AbandonedMutexException) { return true; } }
        static bool Signal(string name) { try { using (EventWaitHandle w = EventWaitHandle.OpenExisting(name)) return w.Set(); } catch (WaitHandleCannotBeOpenedException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// <summary>It didn't close by itself.</summary>
        static bool KillOther()
        {
            bool closed = false; int me; string file; using (Process p = Process.GetCurrentProcess()) { me = p.Id; file = p.ProcessName; }
            foreach (Process p in Process.GetProcessesByName(file)) using (p)
            {
                if (p.Id == me) continue; try { FileVersionInfo v = p.MainModule.FileVersionInfo; if (v.ProductName != "Build Guide") continue; p.Kill(); p.WaitForExit(3000); closed = true; Say("version " + v.FileVersion + " was still open: closed"); } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
            }
            return closed;
        }

        // ---- the diary ------------------------------------------------------------------------------------------
        static readonly object gate = new object(); static StreamWriter diary; static int written;
        /// <summary>The diary: log.txt next to the settings. Never holds chat or names of other players.</summary>
        public static void Say(string text)
        {
            lock (gate) try
            {
                if (++written > 20000) return;
                if (diary == null) { Directory.CreateDirectory(Folder); string f = Path.Combine(Folder, "log.txt"); if (File.Exists(f) && new FileInfo(f).Length > 300000) File.Delete(f); diary = new StreamWriter(new FileStream(f, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(false)); diary.AutoFlush = true; }
                diary.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff ") + text.Replace("\r", "").Replace("\n", " / "));
            }
            catch (Exception) { }                        // no diary then: everybody writes here, also when something has just gone wrong
        }
        public static void Log(Exception e) { string t = e.ToString(); int n; lock (errors) { errors.TryGetValue(t, out n); errors[t] = n + 1; } if (n < 5) Say("ERROR " + t); }      // one that comes ten times a second must not fill the diary
        static readonly Dictionary<string, int> errors = new Dictionary<string, int>();
        /// <summary>What has gone wrong since the start, for a report.</summary>
        public static string Errors() { lock (errors) { string s = ""; foreach (KeyValuePair<string, int> e in errors) if (s.Length < 5000) s += e.Value + "x " + (e.Key.Length > 1500 ? e.Key.Substring(0, 1500) : e.Key) + "\n"; return s; } }
        /// <summary>The border between the parts: what goes wrong inside is written down, and the program goes on.</summary>
        public static void Try(Action a) { try { a(); } catch (Exception e) { Log(e); } }
    }
}
