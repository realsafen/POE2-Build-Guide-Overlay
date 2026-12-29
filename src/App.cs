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
            set = new Settings(Program.Folder); set.Version = Program.Version; if (!Program.Quiet) set.Up = true; set.Save(); rings = set.PopSound; if (set.WithWindows) Autostart(); overlay = new Overlay(this); pops = new PopWindow(this); IntPtr h = overlay.Handle; h = pops.Handle; ui = SynchronizationContext.Current; Journal.Diary = Program.Say;
            updates = new Updater(Program.Folder, OnWindow); updates.SetSource(set.UpdateFrom); updates.Changed += overlay.Redraw; updates.CloseWanted += Quit;
            string screens = ""; foreach (Screen x in Screen.AllScreens) screens += " " + x.Bounds.Width + "x" + x.Bounds.Height + "@" + x.Bounds.X + "," + x.Bounds.Y + (x.Primary ? "*" : ""); Program.Say("start " + Program.Version + " on " + DateTime.Now.ToString("yyyy-MM-dd") + ", administrator " + (Native.WeAreAdmin() ? "yes" : "no") + ", screens" + screens);
            if (!Program.Quiet) { fresh = true; Open(true); } tray = new NotifyIcon(); tray.Icon = Picture(SystemInformation.SmallIconSize); tray.Text = "Build Guide"; tray.ContextMenuStrip = Menu(); tray.DoubleClick += delegate { Open(true); }; tray.Visible = true; MenuTexts();
            keys = new KeyWatch(set); keys.Pressed += delegate(string which) { OnWindow(delegate { Key(which); }); }; keys.Copied += delegate { Behind("clipboard", ReadItem); }; keys.Taken += delegate(int key) { OnWindow(delegate { NewKey(key); }); }; keys.Opened += delegate(string which, bool closes) { OnWindow(delegate { Glance(which, closes); }); }; keys.Start();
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
            Pob.Documents = Program.Documents; Shelf s = new Shelf(Path.Combine(Program.Folder, "builds")); Roster r = new Roster(Path.Combine(Program.Folder, "characters")); Game.NodeOf(0); Game.AreaOf("");
            OnWindow(delegate { shelf = s; roster = r; roster.CurrentChanged += delegate { if (looking) Nobody.Marks.Clear(); looking = false; Choose(true); }; Program.Say("loaded: " + s.All.Count + " builds, " + r.All.Count + " characters"); FindLog(); }); Game.Gem(""); Game.Base(""); if (set.Look) using (Bitmap b = new Bitmap(800, 600)) Look.Read(b, null);      // loads what it compares with, so that the first real look is quick
        }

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

        sealed class Batch { public List<LogLine> Lines; public bool Live; public int At; }           // Lines null: the old part is done
        readonly Queue<Batch> batches = new Queue<Batch>(); bool pumping;
        /// <summary>On the log's thread.</summary>
        void Enqueue(List<LogLine> x, bool live) { Batch b = new Batch(); b.Lines = x; b.Live = live; lock (batches) { batches.Enqueue(b); if (pumping) return; pumping = true; } OnWindow(Pump); }
        /// <summary>Takes the lines in small portions, so that F5 and the pop-ups never wait for a long log.</summary>
        void Pump()
        {
            Stopwatch w = Stopwatch.StartNew();
            while (true)
            {
                Batch b; lock (batches) { if (batches.Count == 0) { pumping = false; return; } b = batches.Peek(); }
                if (b.Lines != null) while (b.At < b.Lines.Count) { LogLine l = b.Lines[b.At++]; Program.Try(delegate { Take(l, b.Live); }); if (w.ElapsedMilliseconds >= 12) { OnWindow(Pump); return; } }
                lock (batches) batches.Dequeue(); if (b.Lines == null) Program.Try(Caught); else { dirty = true; if (caught && guide != null) Program.Try(guide.Beat); }
            }
        }
        void Take(LogLine l, bool live)
        {
            if (l.What == What.Planner && set.Picked != Path.GetFileName(l.Id)) { set.Picked = Path.GetFileName(l.Id); if (caught) set.Save(); } bool noClass = guide != null && guide.Me.Class.Length == 0; Character c = roster.Take(l, live); if (c == null && guide != null && guide.Me != nobody && (l.What == What.Login || l.What == What.Open)) c = guide.Me; if (c == null || !caught || guide == null || guide.Me != c) return;      // a logout belongs to whoever is played: a fight in the middle of it isn't won
            if (noClass && !guide.Fits) { c.Build = ""; Choose(true); if (guide == null) return; }                   // a new character's class stands in the log with his second level
            if (l.What == What.Level) Program.Say("character " + Name(c)); if (l.What == What.Area) { Program.Say("area " + l.Id); keys.AllClosed(); } if (l.What == What.Level || l.What == What.Take || l.What == What.Refund || l.What == What.RefundAll) fileDue = true; guide.Happened(l, live);
        }
        /// <summary>For the diary. Somebody who may be another player stays without a name there.</summary>
        static string Name(Character c) { return (c.Mine ? c.Name : "?") + " " + c.Class + " level " + c.Level; }
        void Caught()
        {
            caught = true; set.Save(); if (log != null) Program.Say(log.Report()); OnlineOrNot(); if (updates.JustUpdated && !welcomed) { welcomed = true; overlay.Say(updates.State, Tone.Good, 8); } if (log != null) SayLog(log.State); foreach (Character c in roster.All) if (c != roster.Current && c.Mine && roster.LinesOf(c).Count > 0) { Build b = BuildOf(c); if (b != null && Game.BaseClass(c.Class) == b.Class) Make(b, c); }      // the others too: at the next start the old lines aren't read again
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
            if (!caught) return; Character c = looking || roster.Current == null ? set.Build.Length > 0 ? Nobody : null : roster.Current; Build b = c == null ? null : BuildOf(c); if (!anew && guide != null && guide.Me == c && guide.Build == b) return;
            Guide g = null; if (b != null) { if (c == nobody) c.Class = b.Class; g = Make(b, c); if (c.Build != b.Id && g.Fits) { c.Build = b.Id; dirty = true; } g.Changed += delegate { if (guide == g) Changed(); }; if (c != nobody) g.Say += delegate(Popup x) { if (guide == g) PopUp(x); }; }      // the stand-in says nothing: the first real character would hear it all again
            bool other = guide == null || g == null || guide.Me != g.Me || guide.Build != g.Build; guide = g; offer = null; fileDue = true; if (other) { waiting.Clear(); pops.Clear(); } if (c != null && c.Mine && c.Name.Length > 0 && set.Character != c.Name) { set.Character = c.Name; set.Save(); }
            if (other && c != null) { Program.Say("character " + Name(c)); if (b != null) Program.Say("build " + b.Id); } foreach (KeyValuePair<string, KeyValuePair<DateTime, PobFile>> s in new List<KeyValuePair<string, KeyValuePair<DateTime, PobFile>>>(strangers)) FromPob(s.Key, s.Value.Key, s.Value.Value, false); Changed();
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
            pops.Tick(); Popup p = pops.Showing; if (p == showing) return; showing = p; if (p == null || !told.Add(p)) return; List<string> l = new List<string>(); foreach (PopLine x in p.Lines) l.Add(x.Text); Program.Say("popup " + p.Id + " | " + p.Title + " | " + string.Join(" ; ", l.ToArray())); if (set.PopSound && !p.Now) Program.Try(Ding.Play);
        }
        static Popup Short(string id, string title, Tone tone, params string[] lines) { Popup p = new Popup(); p.Id = id; p.Title = title; p.Tone = tone; p.Now = true; foreach (string s in lines) if (s.Length > 0) p.Lines.Add(new PopLine(Kind.Item, s, "", null)); return p; }
        /// <summary>A short answer to a key or a click: in the overlay, or as a pop-up while that is closed.</summary>
        void Answer(string text, Tone tone) { if (overlay.Up) overlay.Say(text, tone, 4); else { Popup p = Short("answer", text, tone); p.Seconds = 3; PopUp(p); } }

        // ---- ten times a second ----------------------------------------------------------------------------------
        double topAt, gameAt, savedAt, drawnAt, unseenAt; bool dirty, fresh, called, hides; IntPtr game, calledAt;
        void Beat()
        {
            double now = Clock; IntPtr f = Native.Front(); if (f != game && Native.IsGame(f)) GameIs(f); else if (now - gameAt > 1) { gameAt = now; if (!Native.IsGame(game)) GameIs(Native.FindGame()); }
            Program.Try(Compare); if (guide != null) Program.Try(guide.Beat); Visible(f, now); if (asking.Length > 0 && (now - askedAt > 12 || !overlay.Up)) AskKey("");      // he went on playing instead
            Release(); Shown(); if (now - topAt > 2) { topAt = now; if (overlay.Up && !Native.IsOurs(f)) overlay.KeepOnTop(); } if (now - drawnAt > 30) { drawnAt = now; overlay.Redraw(); }      // "3 minutes ago" gets older too
            if (caught && log == null && now - searchedAt > 3) FindLog(); if (log != null && (caught || log.State.Length > 0)) { SayLog(log.State); if (!caught && now - followedAt > 5) Caught(); } if (dirty && now - savedAt > 1) { dirty = false; savedAt = now; Save(); } if (fileDue && now - wroteAt > 3) WriteFile(false);
        }
        void Save() { if (roster != null) roster.SaveAll(); if (nobody != null && !looking && nobody.Marks.Count > 0) Settings.Write(Path.Combine(Program.Folder, "by hand.json"), nobody.Write()); }
        void GameIs(IntPtr g)
        {
            if (g == game) return; game = g; if (g == IntPtr.Zero) { hides = false; if (log != null) log.GameRuns = false; waiting.Clear(); pops.Clear(); Program.Say("the game is gone"); overlay.Redraw(); return; }
            if (log != null) log.GameRuns = true; hides = Native.HidesItsKeys(g); Rectangle a = Native.AreaOf(g); Program.Say("game found: " + a.Width + "x" + a.Height + "@" + a.X + "," + a.Y + ", window class " + Native.ClassOf(g) + ", hides its keys " + (hides ? "yes" : "no")); if (hides) Open(true); if (caught && set.LogFile.Length == 0) FindLog(); overlay.Redraw();      // with two installations the one that has just started has the newest log
        }

        // ---- when the overlay is on the screen -------------------------------------------------------------------
        // It belongs to the game: while the game is closed, minimised or behind another window it goes away, and comes back by itself.
        // Called by hand (F5, tray, second start), it comes anyway and stays until he goes to another window. Right after the start (fresh) he
        // wants to see it whatever is in front, until he is in the game for the first time.
        void Open(bool on) { set.Up = on; called = on; calledAt = Native.Front(); unseenAt = Clock; if (on != overlay.Up) Appear(on); if (openItem != null) openItem.Checked = on; }
        void Appear(bool on) { overlay.Appear(on); Program.Say(on ? "overlay up" : "overlay away"); }
        void Visible(IntPtr front, double now)
        {
            if (called && front != calledAt) called = false; if (front == game && game != IntPtr.Zero) fresh = false; if (fresh || called || Belongs(front)) unseenAt = now; bool on = set.Up && now - unseenAt < 0.4; if (on != overlay.Up) Appear(on);
        }
        bool Belongs(IntPtr front)
        {
            if (game == IntPtr.Zero) return false; if (front == game || Native.IsOurs(front)) return true; if (Native.IsIconic(game)) return false; if (Native.IsDesktop(front)) return true; Rectangle r = Native.RectOf(front); r.Inflate(-12, -12); return !r.IntersectsWith(overlay.Bounds);       // a maximised window reaches a few pixels into the next screen
        }

        // ---- keys -----------------------------------------------------------------------------------------------
        void Key(string which)
        {
            Program.Say("key " + which); if (which == "open") { Open(!overlay.Up); return; } if (which == "done") { Done(); return; } if (!overlay.Up) Open(true);
            if (which == "big") { set.Big = !set.Big; SettingsChanged(); } else { set.Locked = !set.Locked; SettingsChanged(); if (!set.Locked) overlay.Say("Unlocked. Drag it anywhere", Tone.Info, 4); }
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
            if (w == "bag") set.KeyBag = key; if (w == "skills") set.KeySkills = key; if (w == "sheet") set.KeySheet = key; if (w == "open") set.KeyOpen = key; if (w == "lock") set.KeyLock = key; if (w == "done") set.KeyDone = key; if (w == "big") set.KeyBig = key; AskKey(""); MenuTexts(); SettingsChanged(); overlay.Say(Settings.KeyName(key) + " it is", Tone.Good, 3);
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
        /// <summary>In the background, after the game has put something on the clipboard. Chat text and the like is dropped here.</summary>
        void ReadItem()
        {
            string t = TextCopied(); if (string.IsNullOrEmpty(t) || t.Length > 20000) return; Item item = ItemText.Parse(t); bool foreign = item == null && ItemText.Foreign(t); if (item != null || foreign) OnWindow(delegate { Judge(item); });
        }
        void Judge(Item item)
        {
            if (item == null) { PopUp(Short("language", "Set the game to English", Tone.Info, "The item check only reads English item texts.")); return; } if (guide == null || !guide.Me.Mine) { PopUp(Short("no build", guide == null ? "Choose a build first" : "Is this you?", Tone.Info, guide == null ? "" : "Answer the question in the overlay first.")); return; }
            Verdict v = ItemCheck.Judge(item, guide); if (v == null) return; Program.Say("item " + v.Word + " | " + (item.Name.Length > 0 ? item.Name : item.Base)); Popup p = v.AsPopup(); p.Now = true; offer = null; if (v.Mine && v.Slot.Length > 0) { Wear(v.Slot, item); guide.Refresh(); }      // the item he wears, perhaps with new runes
            if ((v.WearIt || v.Unsure) && v.Slot.Length > 0) { offer = new Offer(); offer.Item = item; offer.Verdict = v; offer.Popup = p; if (p.Lines.Count > 2) p.Lines.RemoveRange(2, p.Lines.Count - 2); p.Lines.Add(new PopLine(Kind.Item, (v.WearIt ? "Put it on? Press " : "Do you wear it? Press ") + Settings.KeyName(set.KeyDone), "Then it counts as worn", null)); if (p.Seconds <= 0) p.Seconds = Math.Max(15, set.PopSeconds); } PopUp(p);
        }
        void Wear(string slot, Item i) { Worn w = new Worn(); w.Slot = slot; w.Text = i.Raw; w.From = Sources.Copy; w.At = DateTime.Now; guide.Me.Gear[slot] = w; dirty = true; }
        /// <summary>He wears it: from now on other items are compared with this one.</summary>
        void Wears(Offer o)
        {
            offer = null; Wear(o.Verdict.Slot, o.Item); Step s = o.Verdict.Step; if (s != null && guide.StateOf(s) != State.Done) guide.Tick(s, Sources.Copy); guide.Refresh(); if (showing == o.Popup) pops.Clear(); Answer("You wear " + (o.Item.Name.Length > 0 ? o.Item.Name : o.Item.Base), Tone.Good);
        }

        // ---- one picture when he opens a window of the game --------------------------------------------------------
        // GGG allows one picture for each key he presses. So the only thing that ever takes one is his own key for the inventory, the skills or the character window: one press, one picture. The press that
        // opens the window gets it a moment later, when everything is drawn. The press that closes it gets it at once, as long as the window is still there: by then he has put on what he wanted to put on.
        // The picture is read at once and thrown away. Nothing here runs by itself or by a clock.
        bool glancing, twice; DateTime sawAt; string sawWhat = ""; int missed;      // missed: how often the key was pressed and no window seen, since the last time it was
        void Glance(string which, bool closes)
        {
            if (glancing) { twice = true; return; } if (guide == null || guide.Me == nobody || !guide.Me.Mine || !guide.Fits) return; glancing = true; twice = false; Character me = guide.Me; Dictionary<string, List<string>> wanted = Wanted(); IntPtr g = game; bool keep = set.LookKeep; IntPtr[] own = { overlay.Handle, pops.Handle };
            Behind("look", delegate
            {
                Seen s = null; Stopwatch w = null; bool aside = false;
                try
                {
                    if (!closes) Thread.Sleep(300); w = Stopwatch.StartNew(); if (Native.Front() != g) return; Bitmap b; if (!closes) ui.Send(delegate { aside = Aside(which, g); }, null); if (aside) Native.NextPictures(2);
                    try { b = Native.Picture(g, own); } finally { if (aside) OnWindow(delegate { if (overlay.Up) Native.ShowQuietly(overlay.Handle, true); if (pops.Up) Native.ShowQuietly(pops.Handle, true); }); }
                    if (b != null) using (b) { s = Look.Read(b, wanted); if (keep) Look.Study(b, Path.Combine(Program.Folder, "pictures")); }
                }
                finally { long ms = w == null ? 0 : w.ElapsedMilliseconds; OnWindow(delegate { glancing = false; if (s != null && guide != null && guide.Me == me) Saw(which, closes, s, ms); }); }
            });
        }
        /// <summary>When one of our windows lies over the window of the game that is to be read, it steps aside while the picture is taken: about a twentieth of a second.</summary>
        bool Aside(string which, IntPtr g)
        {
            Rectangle a = Native.AreaOf(g); int wide = (int)(a.Height * 0.62); a = new Rectangle(which == "bag" ? a.Right - wide : a.X, a.Y, wide, (int)(a.Height * 0.84)); bool any = false;
            foreach (Glass w in new Glass[] { overlay, pops }) if (w.Up && w.Bounds.IntersectsWith(a)) { any = true; Native.ShowQuietly(w.Handle, false); } return any;
        }
        /// <summary>The uniques the build wears around this level, and those he is known to wear: slot, then names.</summary>
        Dictionary<string, List<string>> Wanted()
        {
            Dictionary<string, List<string>> d = new Dictionary<string, List<string>>(); int l = guide.Me.Level; Action<string, string> add = delegate(string slot, string name) { List<string> n; if (!d.TryGetValue(slot, out n)) d[slot] = n = new List<string>(); if (!n.Contains(name)) n.Add(name); };
            foreach (Wear w in guide.Build.Gear) if (w.Unique && !w.RuneOnly && w.Level <= l + 2 && (w.Until == 0 || w.Until >= l - 5)) add(w.Slot, w.Name); foreach (Worn w in guide.Me.Gear.Values) { Item i = ItemText.Parse(w.Text); if (i != null && i.Rarity == "Unique" && i.Name.Length > 0) add(w.Slot, i.Name); } return d;
        }
        /// <summary>Only what is certain comes here. What he wears is known by its name then; an older text of the same item says more and stays.</summary>
        void Saw(string which, bool closes, Seen s, long ms)
        {
            Character me = guide.Me; List<string> news = new List<string>(); if (s.Window.Length == 0) { if (!closes && which == "bag") missed++; Program.Say("look - " + ms + " ms | " + which + (closes ? " closing" : "") + " | " + s.Why); return; } sawAt = DateTime.Now; sawWhat = s.Window; missed = 0; if (!closes && !twice) keys.IsOpen(which);
            foreach (KeyValuePair<string, string> p in s.Worn)
            {
                Worn old; Item i = me.Gear.TryGetValue(p.Key, out old) ? ItemText.Parse(old.Text) : null; if (i != null && i.Name.Replace('’', '\'') == p.Value.Replace('’', '\'')) continue; string kind = null; foreach (Wear w in guide.Build.Gear) if (w.Unique && w.Name == p.Value) kind = kind == null || kind == w.Base ? w.Base : "";      // the same unique can come on two bases: then nobody knows which
                Worn n = new Worn(); n.Slot = p.Key; n.Text = "Rarity: Unique\n" + p.Value + "\n" + kind; n.From = Sources.Screen; n.At = sawAt; me.Gear[p.Key] = n; news.Add(p.Key + ": " + p.Value);
            }
            foreach (GemHave g in s.Gems) { GemHave old = me.Gems.Find(delegate(GemHave x) { return x.Name == g.Name; }); if (old == null || old.Level != g.Level || g.Supports.Count > 0 && string.Join("|", old.Supports.ToArray()) != string.Join("|", g.Supports.ToArray())) news.Add(g.Name + (g.Level > 0 ? " level " + g.Level : "")); if (old != null) { if (g.Supports.Count == 0) g.Supports = old.Supports; if (g.Level == 0) g.Level = old.Level; me.Gems.Remove(old); } g.From = Sources.Screen; g.At = sawAt; me.Gems.Add(g); }
            foreach (KeyValuePair<string, double> p in s.Stats) { Known old; if (!me.Stats.TryGetValue(p.Key, out old) || old.Value != p.Value) news.Add(Sheet.Name(p.Key) + " " + p.Value); me.Stats[p.Key] = new Known(p.Value, sawAt, Sources.Screen); }
            string all = string.Join(", ", news.ToArray()); List<string> found = new List<string>(); foreach (KeyValuePair<string, string> p in s.Worn) found.Add(p.Key + "=" + p.Value); if (s.Empty.Count > 0) found.Add("empty: " + string.Join(", ", s.Empty.ToArray())); Program.Say("look " + s.Window + " " + ms + " ms | " + string.Join("; ", found.ToArray()) + " | " + (all.Length > 0 ? "new: " + all : "nothing new") + " | " + s.Why); if (all.Length > 0) { Journal.Write(me, "seen: " + all, Sources.Screen); fileDue = dirty = true; } if (news.Count > 0 || s.Stats.Count > 0) guide.Refresh(); overlay.Redraw();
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
        public void LoadFromClipboard() { LoadBuild(delegate { string t = TextCopied(); if (t == null) throw new FormatException("Another program holds the clipboard. Try again"); return new string[] { t }; }, ""); }
        public void LoadFromFile()
        {
            string[] f = Pick("A build: .build of the game (several parts at once are fine), or .xml from Path of Building", "Builds|*.build;*.xml;*.txt|All files|*.*", true, null); if (f == null) return; string[] n = new string[f.Length];
            for (int i = 0; i < f.Length; i++) { n[i] = Path.GetFileNameWithoutExtension(f[i]); if (f[i].EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && !Pob.IsBuildName(f[i])) { overlay.Say("That file holds your Path of Building login, not a build", Tone.Warning, 6); return; } }
            LoadBuild(delegate { string[] t = new string[f.Length]; for (int i = 0; i < f.Length; i++) t[i] = File.ReadAllText(f[i]); return t; }, n);
        }
        /// <summary>Reads and works it out in the background: big codes take a moment.</summary>
        void LoadBuild(Func<string[]> read, params string[] names)
        {
            Behind("build", delegate
            {
                Build b = null; string wrong = ""; try { b = Shelf.From(read(), names); } catch (FormatException e) { wrong = e.Message; } catch (IOException e) { wrong = "The file can't be read right now"; Program.Log(e); } catch (Exception e) { wrong = "This build can't be read"; Program.Log(e); }
                OnWindow(delegate { if (b == null) { Program.Say("build not loaded: " + wrong); overlay.Say(wrong, Tone.Warning, 7); return; } shelf.Keep(b); UseBuild(b.Id); Choose(true); overlay.Say("Loaded: " + b.Name, Tone.Good, 5); });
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
            fileDue = false; wroteAt = Clock; if (guide == null || !guide.Fits || !set.GameFile && !asked || !guide.Me.Mine || guide.Me.Name == Roster.NewName || guide.Me == nobody && (looking || log != null)) return; string dir = BuildFile.Folder(); if (dir == null) { fileState = "PoE2's folder for builds isn't there"; return; }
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

        // ---- small orders ---------------------------------------------------------------------------------------
        public void Copy(string text, string said)
        {
            IntPtr h = overlay.Handle; Behind("copy", delegate { bool ok = false; for (int i = 0; i < 25 && !ok; i++) { ok = Native.WriteClipboard(h, text); if (!ok) Thread.Sleep(20); } OnWindow(delegate { overlay.Say(ok ? said : "Another program holds the clipboard. Try again", ok ? Tone.Good : Tone.Warning, 5); }); });
        }
        bool inRun, rings;
        public void SettingsChanged()
        {
            if (set.PopSound != rings) { rings = set.PopSound; if (rings) Program.Try(Ding.Play); } set.Save(); if (log != null) log.TalkSince = set.TalkAt; OnlineOrNot(); overlay.ApplyLock(); MenuTexts(); if (set.Up != overlay.Up && set.Up) Open(true); if (set.LogFile != logWanted) { logWanted = set.LogFile; searchedAt = -10; FindLog(); } pob.Use(PobFolder()); if (set.WithWindows != inRun) Autostart(); if (set.GameFile && written.Length == 0) fileDue = true; if (!set.Pops) waiting.Clear(); overlay.Redraw();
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
            m.Items.Add("Folder with progress and diary", null, delegate { Program.Try(delegate { using (Process.Start("explorer.exe", "\"" + Program.Folder + "\"")) { } }); }); m.Items.Add("Quit", null, delegate { Quit(); }); return m;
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
                add("log", "The game's log", LogState.Length == 0 && plays, LogState == Reading ? Reading : plays ? last : "The game isn't open. " + last, LogState == Reading ? "" : LogState);
                if (caught && log != null) add("check", "Double check", roster.CheckedAt != DateTime.MinValue && roster.Doubt.Length == 0, roster.CheckedAt == DateTime.MinValue ? "Not yet" : roster.CheckSaid + ", " + Ago(roster.CheckedAt), roster.Doubt);
                const string Where = "“Output Dialogue To Chat” in the game: Options, UI, near the bottom."; if (log != null) add("talk", "What people say", log.TalkOn, log.TalkOn ? "On" : log.TalkOff ? "Off: nobody’s words reach the log" : set.TalkDone ? "You switched it on. Nobody has spoken yet" : "Nobody has spoken yet", log.TalkOff && set.TalkDone ? "Look again, was it saved? " + Where : log.TalkOff ? "Switch on " + Where + " Then most quests tick themselves." : set.TalkDone ? "" : "Is this on? " + Where + " Then most quests tick themselves.");
                DateTime saw = sawAt; string what = sawWhat; if (me != null && saw == DateTime.MinValue) foreach (Worn w in me.Gear.Values) if (w.From == Sources.Screen && w.At > saw) { saw = w.At; what = "inventory"; }      // from an earlier evening
                add("look", "Your inventory", set.Look && saw != DateTime.MinValue, !set.Look ? "Off" : saw != DateTime.MinValue ? (what == "sheet" ? "Character window" : what == "skills" ? "Skills" : "Inventory") + " seen " + Ago(saw) : "Not seen yet", !set.Look ? "Switch it on, then opening your inventory shows what you wear." : missed > 1 ? "You pressed " + Settings.KeyName(set.KeyBag) + ", but no inventory was seen. Choose your own key for it in Settings." : "Press " + Settings.KeyName(set.KeyBag) + " in the game once, then gear ticks itself.");
                add("pob", "Path of Building", me != null && me.PobFile.Length > 0, PobState, "Press Import there once: gear, runes, gems, points, quests and resistances are right at once. Nothing to save.");
                bool there = fileState.StartsWith("written", StringComparison.Ordinal), picked = there && string.Equals(written, set.Picked, StringComparison.OrdinalIgnoreCase); add("file", "Points on the game's tree", set.GameFile && picked, GameFileState, !set.GameFile ? "" : there ? "Pick “" + Path.GetFileNameWithoutExtension(written) + "” once in the game's passive tree, then it marks your next points." : "");
                if (Disk.Failed) add("save", "Your progress", false, "Can't be saved", "Windows doesn't let the program write into its folder. Is the disk full?"); return l;
            }
        }
        public string LogState { get { return hides ? "PoE2 runs as administrator, so Windows hides its keys from this program. Start PoE2 the normal way." : logState; } }
        /// <summary>"": nobody yet, only to look at a build.</summary>
        public void UseCharacter(string name) { if (!caught) return; looking = name.Length == 0; if (!looking) roster.Use(name); Choose(false); }
        public void ForgetCharacter(string name) { if (!caught) return; roster.Forget(name); Choose(false); }
        public void Hide() { Open(false); }
        bool leaving;
        public void Quit()
        {
            if (leaving) return; leaving = true; Program.Say("quit"); beat.Stop(); set.Save(); Program.Try(Save); keys.Stop(); pob.Stop(); if (log != null) { Program.Say(log.Report()); log.Dispose(); } if (roster != null) Program.Try(roster.Finish); tray.Visible = false; tray.Dispose(); ExitThread();
        }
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
                AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e) { Exception x = e.ExceptionObject as Exception; if (x != null) Log(x); };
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
        /// <summary>The border between the parts: what goes wrong inside is written down, and the program goes on.</summary>
        public static void Try(Action a) { try { a(); } catch (Exception e) { Log(e); } }
    }
}
