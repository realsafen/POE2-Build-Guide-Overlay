using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BuildGuide
{
    /// <summary>
    /// The overlay on top of the game. Small view: only the next step, large. Big view: Now, Tree, Gear, Gems, Settings.
    /// The tabs are in DrawNow.cs, DrawTree.cs, DrawGear.cs and DrawSettings.cs.
    /// </summary>
    sealed partial class Overlay : Glass
    {
        const float SmallWide = 344, AskWide = 456, BigWide = 540, Pad = 15;
        static readonly string[] Tabs = { "Now", "Tree", "Gear", "Gems", "Settings" };
        readonly Stopwatch clock = Stopwatch.StartNew(); readonly Timer later = new Timer(); string said; Tone saidTone; double saidUntil; float sizeAt; Size boundsAt;

        public Overlay(IHost host) : base(host, "Build Guide") { Wear(set.Theme); tips = new TipWindow(host); IntPtr made = tips.Handle; wait.Interval = 250; wait.Tick += delegate { wait.Stop(); Zone z = Fixed || !Up || Pulling ? null : At(PointToClient(Native.Mouse())); Info i = z == null || z.Info == null || z.Name != hover ? null : z.Info(); if (i != null) tips.Show(i, RectangleToScreen(Rectangle.Round(i.At.IsEmpty ? z.At : i.At))); }; later.Tick += delegate { later.Stop(); Redraw(); }; settle.Interval = 700; settle.Tick += delegate { settle.Stop(); set.Size = wanted; wanted = 0; host.SettingsChanged(); Redraw(); }; }

        // ---- what comes up beside the mouse -----------------------------------------------------------------------
        readonly TipWindow tips; public TipWindow Tips { get { return tips; } } readonly Timer wait = new Timer(); string waitsFor = "";
        /// <summary>The mouse is on something else: what stood there goes, and after a moment what belongs to the new thing comes.</summary>
        void Hovering() { string on = hover == "map" && over != null ? "map " + over.Num : hover; if (on == waitsFor) return; waitsFor = on; tips.Away(); wait.Stop(); if (hover.Trim().Length > 0 && !Fixed) wait.Start(); }
        /// <summary>Says something about a part of the page when the mouse stays on it. When a click does something there too, what: comes with it.</summary>
        void Tell(string name, float x, float y, float w, float h, Func<Info> what) { if (!Fixed) Add(name, new RectangleF(x, y, w, h), null).Info = what; }
        /// <summary>On screen or not. Never takes the keyboard.</summary>
        public void Appear(bool on) { Up = on; held = false; hover = ""; Hovering(); if (on) { Forget(); ApplyLock(); } Native.ShowQuietly(Handle, on); }
        /// <summary>Set.Locked changed. Locked means that every click goes to the game.</summary>
        public void ApplyLock()
        {
            hover = ""; if (set.Locked != locked) { locked = set.Locked; said = null; if (locked) { Say((set.HoldBit != 0 ? "Hold " + set.HoldKey + " over it to click. " : "") + Settings.KeyName(set.KeyLock) + " unlocks it", Tone.Info, 6); return; } } Redraw();
        }
        bool held;                                                 // locked, but he holds the key for its buttons with the mouse on it: as long as that lasts it takes clicks
        protected override bool Fixed { get { return set.Locked && !held; } }
        /// <summary>key: the key for it is held. Counts only with the mouse on the overlay, so a fight next to it is never disturbed. A click that has begun is finished first.</summary>
        public void Hold(bool key)
        {
            bool on = key && set.Locked && Up && Bounds.Contains(Native.Mouse()); if (on == held || held && Capture) return; held = on; hover = ""; Redraw(); if (!on) return; mouse = PointToClient(Native.Mouse()); Zone z = At(mouse); hover = z == null ? " " : z.Name; Redraw(); Hovering();
        }
        /// <summary>One short line in the overlay: "Copied. Paste it on the trade site."</summary>
        public void Say(string text, Tone tone, double seconds) { said = text; saidTone = tone; saidUntil = clock.Elapsed.TotalSeconds + seconds; Redraw(); }
        /// <summary>Something changed. Cheap to call often: nothing is painted when the picture would be the same.</summary>
        public void Redraw()
        {
            if (!Up) return; Wear(set.Theme); Draw(); if (Fixed) { if (hover == "") Hovering(); } if (Fixed != through) { through = Fixed; Native.SetClickThrough(Handle, through); }
            double left = saidUntil - clock.Elapsed.TotalSeconds; later.Stop(); if (said != null && left <= 0) said = null; later.Interval = said != null ? (int)(left * 1000) + 20 : live ? 1000 : 20000; later.Start();      // the slow look keeps "5 minutes ago" right
        }
        public void KeepOnTop() { Native.KeepOnTop(Handle); }

        // ---- place and size -------------------------------------------------------------------------------------
        protected override float Broad { get { return Full ? BigWide : asking ? AskWide : SmallWide; } }
        protected override Rectangle Home { get { return set.X == int.MinValue ? Screen.PrimaryScreen.Bounds : Screen.FromPoint(new Point(set.X + 20, set.Y + 10)).Bounds; } }
        /// <summary>The height that every page of the big view fits into, in pixels. Its place leaves room for all of it, so the upper edge and the tabs stay where they are when he changes the page.</summary>
        float Tallest(Rectangle s) { return Math.Min(Most * u, s.Height * 0.94f); }
        int Room(Rectangle s, int h) { return Full ? Math.Max(h, (int)Math.Ceiling(Tallest(s))) : h; }
        protected override Point Spot(int w, int h)
        {
            Rectangle s = Home; int tall = Room(s, h); if (set.X != int.MinValue) return Inside(s, set.X, set.Y, w, tall);
            // The first place, until he drags it. Small: just below the usual place of the DPS meter. Big: right of that column, left of the character, above the life globe and the flasks
            int x = s.X + (int)(s.Width * 0.015), y = s.Y + (int)(s.Height * 0.47); if (Full) { x = Math.Max(x, Math.Min(x + (int)(s.Height * 0.26), s.X + s.Width / 2 - (int)(s.Height * 0.065) - w)); y = Math.Min(y, s.Y + (int)(s.Height * 0.88) - tall); } return Inside(s, x, y, w, tall);
        }
        protected override void Dropped() { Point c = new Point(Left + Width / 2, Top + Height / 2); Rectangle s = Screen.FromPoint(c).Bounds; Point p = Inside(s, Left, Top, Width, Room(s, Height)); set.X = p.X; set.Y = p.Y; host.SettingsChanged(); Redraw(); }
        protected override void Look() { Redraw(); Hovering(); }
        void Stretch(Point way, bool end)
        {
            if (boundsAt.IsEmpty) { boundsAt = Size; sizeAt = set.Size; if (set.X == int.MinValue) { set.X = Left; set.Y = Top; } } double w = boundsAt.Width, h = boundsAt.Height;
            set.Size = (float)Math.Round(Settings.Between((float)(sizeAt * ((w + way.X) * w + (h + way.Y) * h) / (w * w + h * h)), 0.7f, 2f), 2); if (end) { boundsAt = Size.Empty; host.SettingsChanged(); } Redraw();
        }
        void Grow(bool big) { Own(); set.Big = big; hover = ""; host.SettingsChanged(); Redraw(); }
        string before = "Now", slotBefore = "";      // the page he had before he went to Settings: that is the one a report is about
        /// <summary>A picture of the page a report is about, without names, and what it is called.</summary>
        public Bitmap Photo(Func<string, string> clean, out string page)
        {
            string tab = set.Tab, sl = slot; try { if (Tab == "Settings" && Full) { if (visit == null) { set.Tab = before; slot = slotBefore; } } page = (Full ? Tab : "Small view") + (slot.Length > 0 ? ", " + slot : ""); return Photo(clean); } finally { set.Tab = tab; slot = sl; Redraw(); }
        }
        void Open(string tab) { Own(); tips.Away(); set.Tab = tab; set.Big = true; hover = ""; slot = ""; follow = fitted = true; picked = null; host.SettingsChanged(); Redraw(); }

        // ---- a page that comes by itself ------------------------------------------------------------------------
        string visit, slotWas = "", rollWas = ""; float scrollWas, zoomWas; PointF eyeWas; bool followWas, fittedWas; Game.Node pickedWas;      // visit: the page that is up by itself, or null. The settings only ever hold what he chose, so nothing of this is saved
        bool Full { get { return visit != null || set.Big; } }
        string Tab { get { return visit ?? set.Tab; } }
        /// <summary>A page is up by itself. The overlay may be on the screen although he had it hidden.</summary>
        public bool Visiting { get { return visit != null; } }
        /// <summary>Shows a page in the big view as long as something in the game is open, whatever he had on the screen: nothing, the small view or another page. Does nothing while he has a question to answer first.</summary>
        public void Visit(string tab)
        {
            if (visit != null) return; Gather(); if (asking || guide == null || me == null) return; slotWas = slot; rollWas = scrollTab; scrollWas = scroll; eyeWas = eye; zoomWas = zoom; followWas = follow; fittedWas = fitted; pickedWas = picked;
            visit = tab; slot = ""; follow = fitted = true; picked = null; hover = ""; if (Up) Redraw(); else Appear(true);
        }
        /// <summary>Everything as it was before Visit. When he has chosen another view himself meanwhile, it stays as he left it.</summary>
        public new void Leave()
        {
            if (visit == null) return; visit = null; slot = slotWas; scrollTab = rollWas; scroll = scrollWas; eye = eyeWas; zoom = zoomWas; follow = followWas; fitted = fittedWas; picked = pickedWas; hover = ""; if (Up && !set.Up) Appear(false); else Redraw();
        }
        /// <summary>He decides from here on, nothing goes back later.</summary>
        public void Stay() { visit = null; }
        /// <summary>The small view or the big one.</summary>
        public void Flip() { Grow(!Full); }
        void Own() { if (visit != null) set.Up = true; Stay(); }

        // ---- what is known right now ----------------------------------------------------------------------------
        const string Reading = "Reading the log"; string wrong = "";      // wrong: what is the matter with the log, or ""
        bool asking, talkFirst, stranger, through, locked, live; Guide guide;      // live: something on the screen changes with the clock
        Character me; List<Step> now = new List<Step>(), next = new List<Step>(), near = new List<Step>(), unsure = new List<Step>(); List<Warning> warnings = new List<Warning>(); List<AreaNote> here = new List<AreaNote>(); List<GearReport> gear = new List<GearReport>(); List<GemReport> gems = new List<GemReport>(); List<GemNote> fix = new List<GemNote>(); int spend; Step last; readonly List<KeyValuePair<DateTime, Step>> done = new List<KeyValuePair<DateTime, Step>>();
        protected override void Gather()
        {
            if (Full && Tab != "Settings") { before = Tab; slotBefore = slot; } guide = host.Guide; me = host.Me; now.Clear(); next.Clear(); near.Clear(); unsure.Clear(); here = new List<AreaNote>(); gear = new List<GearReport>(); gems = new List<GemReport>(); fix = new List<GemNote>(); live = false; warnings = new List<Warning>(); spend = -1; last = null;
            if (guide != null && me != null) { now = guide.Now(3); next = guide.Next(3); warnings = guide.Warnings(); spend = guide.PointsToSpend; if (Full) { if (set.Tips) here = guide.Here(); Near(); Past(); unsure = guide.Unchecked(); if (Tab == "Gear") gear = GearCheck.All(guide); if (Tab == "Gems") { gems = GemCheck.All(guide); fix = GemCheck.Now(guide); } } }
            stranger = me != null && !me.Mine && me.Name.Length > 0;      // only a name in the log so far, perhaps another player
            talkFirst = set.Talk.Length == 0 && host.LogState != Reading && !Talks();
            asking = host.Fetch != null || talkFirst || stranger || guide == null || set.Build.Length == 0 || guide.Late != null || !guide.Fits; wrong = host.LogState == Reading ? "" : host.LogState;
        }
        /// <summary>Quests with a permanent bonus that are still open around here: this area first, then the ones next door, then the rest of the act.</summary>
        void Near()
        {
            Game.Area here = me == null ? null : Game.AreaOf(me.Area); int act = here == null ? 0 : here.Act; List<KeyValuePair<int, Step>> l = new List<KeyValuePair<int, Step>>();
            foreach (Step s in guide.Steps)
            {
                if (s.Kind != Kind.Quest && s.Kind != Kind.Trial || s.Area.Length == 0 || now.Contains(s) || next.Contains(s) || this.here.Exists(delegate(AreaNote n) { return n.Step == s.Id; }) || warnings.Exists(delegate(Warning a) { return a.Step == s; })) continue; State st = guide.StateOf(s); if (st != State.Now && st != State.Later || me != null && s.Level > me.Level + (s.Kind == Kind.Trial ? 0 : 5)) continue; int far = 9;
                foreach (string a in s.Area.Split(' ')) { if (me != null && a == me.Area) far = 0; else if (here != null && Array.IndexOf(here.Links, a) >= 0) far = Math.Min(far, 1); else { Game.Area b = Game.AreaOf(a); if (b != null && b.Act == act && act > 0) far = Math.Min(far, 2); } }
                if (far < 9) l.Add(new KeyValuePair<int, Step>(far * 1000 + Math.Abs((s.AreaLevel > 0 ? s.AreaLevel : s.Level) - me.Level), s));
            }
            l.Sort(delegate(KeyValuePair<int, Step> a, KeyValuePair<int, Step> b) { return a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.Order.CompareTo(b.Value.Order); }); foreach (KeyValuePair<int, Step> p in l) if (near.Count + Math.Min(3, this.here.Count) < 3) near.Add(p.Value);
        }
        /// <summary>What is ticked, with the time, the newest first.</summary>
        void Past()
        {
            done.Clear(); foreach (Step s in guide.Steps) { State st = guide.StateOf(s); if (st != State.Done && st != State.Skipped) continue; Mark m = guide.MarkOf(s); done.Add(new KeyValuePair<DateTime, Step>(m == null ? DateTime.MinValue : m.At, s)); }
            done.Sort(delegate(KeyValuePair<DateTime, Step> a, KeyValuePair<DateTime, Step> b) { return a.Key != b.Key ? b.Key.CompareTo(a.Key) : b.Value.Order.CompareTo(a.Value.Order); }); last = done.Count > 0 ? done[0].Value : null;
        }

        // ---- the whole picture ----------------------------------------------------------------------------------
        protected override float Compose()
        {
            view = RectangleF.Empty; float y = Header(), h;
            if (!Full || Fixed && asking) h = asking ? Ask(y + 2 * u) : Small(y);
            else
            {
                if (!Fixed) y = TabRow(y);
                if (Tab == "Settings" && !Fixed && host.Fetch == null) h = Setup(y); else if (asking) h = Ask(y + 8 * u); else if (Tab == "Tree") h = TreeTab(y); else if (Tab == "Gear") h = GearTab(y); else if (Tab == "Gems") h = GemTab(y); else h = NowTab(y);
            }
            h += 10 * u; if (!set.Locked) Grip(h); return h;
        }

        /// <summary>One line: where he is, or what a button does, or what has just happened. And the three small buttons.</summary>
        float Header()
        {
            string t = Where(); Color c = Ink2; float right = (Broad - 8) * u, x = Pad * u; bool news = said != null && clock.Elapsed.TotalSeconds < saidUntil;
            if (!Fixed)
            {
                right = Sign(right, "hide", delegate { host.Hide(); }); right = Sign(right, "lock", delegate { set.Locked = !set.Locked; host.SettingsChanged(); ApplyLock(); });
                right = Sign(right, "big", Flip); if (!Live.Off("report")) right = Sign(right, "report", delegate { host.Problem(); }); if (host.Updater != null && host.Updater.New.Length > 0) right = Sign(right, "update", delegate { Open("Settings"); });
                if (hover == "hide") t = "Hide. " + Settings.KeyName(set.KeyOpen) + " brings it back"; if (hover == "lock") t = set.Locked ? "Unlock it for good" : "Lock: clicks go to the game"; if (hover == "big") t = Full ? "Small view" : "Big view"; if (hover == "report") t = "Something wrong? Report it"; if (hover == "update") t = "Version " + host.Updater.New + " is ready"; if (hover == "hide" || hover == "lock" || hover == "big" || hover == "report" || hover == "update") { c = Ink; news = false; } if (hover.StartsWith("have ", StringComparison.Ordinal)) { t = "Click if you have this one"; c = Ink; news = false; }
            }
            else right = (Broad - Pad) * u;
            if (news) { t = said; c = Ink; if (saidTone == Tone.Good) { Tick(Green, x, 9.5f * u, 12 * u); x += 17 * u; } else if (saidTone != Tone.Info) { Dot(saidTone == Tone.Step ? Gold : Orange, x, 13 * u, 7 * u); x += 13 * u; } }
            bool guess = me != null && !stranger && !host.MeSure && me.Name.Length > 0 && wrong.Length == 0 && !news && !Fixed && t == Where(); Character other = guess ? Other() : null; if (guess && hover == "who") { t = other != null ? "Click if you play " + other.Name : "Click if that’s not you"; c = Ink; }
            float y = 6.5f * u; string[] lines = Break(t, 13.5f, true, right - x - 4 * u, news ? 3 : 1); foreach (string line in lines) { Put(line, 13.5f, true, c, x, y); y += Tall(13.5f); }
            if (guess) { float w = Measure(lines[0], 13.5f, true); Fill(Ink3, x, y, w, Math.Max(1, u), 0); Add("who", new RectangleF(x, 2 * u, Math.Max(w, 150 * u), 26 * u), delegate { if (other != null) host.UseCharacter(other.Name); else Open("Settings"); Redraw(); }); } return y + 7 * u;
        }
        /// <summary>The other one, if he has exactly two characters: then one click is enough to change.</summary>
        Character Other() { Character r = null; int n = 0; foreach (Character c in host.Characters) if (c != me && c.Mine && c.Name.Length > 0) { r = c; n++; } return n == 1 ? r : null; }
        string Where()
        {
            if (me == null || stranger || wrong.Length > 0) return "Build Guide"; if (me.Name.Length == 0) return guide == null ? "Build Guide" : "Looking at " + guide.Build.Name; if (!host.MeSure && me.Name.Length > 0) return "Playing: " + me.Name + ", level " + me.Level; string a = Named(me.Area); return "Level " + me.Level + (a.Length > 0 ? ", " + a : "");
        }
        float Sign(float right, string name, Action act)
        {
            float w = 23 * u, x = right - w, cx = x + w / 2, cy = 16 * u, r = 4 * u; Add(name, new RectangleF(x, 3 * u, w, 26 * u), act); Mix(name == hover ? 1 : 2); Mix(Full ? 1 : 2); if (!paint) return x;
            using (Pen p = new Pen(hover == name || name == "update" ? Ink : Ink3, 1.6f * u))
            {
                p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                if (name == "hide") { g.DrawLine(p, cx - r, cy - r, cx + r, cy + r); g.DrawLine(p, cx - r, cy + r, cx + r, cy - r); }
                if (name == "big") { float k = Full ? -1 : 1; g.DrawLines(p, new PointF[] { new PointF(cx - 4.8f * u, cy - 2.2f * u * k), new PointF(cx, cy + 2.6f * u * k), new PointF(cx + 4.8f * u, cy - 2.2f * u * k) }); }
                if (name == "update") { g.DrawLine(p, cx, cy - 5 * u, cx, cy + 1.8f * u); g.DrawLines(p, new PointF[] { new PointF(cx - 3.4f * u, cy - 1.4f * u), new PointF(cx, cy + 2.2f * u), new PointF(cx + 3.4f * u, cy - 1.4f * u) }); g.DrawLine(p, cx - 4.4f * u, cy + 5.4f * u, cx + 4.4f * u, cy + 5.4f * u); }
                if (name == "report") { g.DrawLine(p, cx - 3.6f * u, cy - 5 * u, cx - 3.6f * u, cy + 5.4f * u); g.DrawLines(p, new PointF[] { new PointF(cx - 3.6f * u, cy - 4.8f * u), new PointF(cx + 4.6f * u, cy - 4.8f * u), new PointF(cx + 2.2f * u, cy - 1.8f * u), new PointF(cx + 4.6f * u, cy + 1.2f * u), new PointF(cx - 3.6f * u, cy + 1.2f * u) }); }
                if (name == "lock") { g.DrawRectangle(p, cx - 4.2f * u, cy - 0.8f * u, 8.4f * u, 5.8f * u); g.DrawArc(p, cx - 2.9f * u, cy - 5.6f * u, 5.8f * u, 7.6f * u, 180, 180); }
            }
            return x;
        }
        void Grip(float h)
        {
            float w = Broad * u, s = 16 * u; Zone z = Add("grip", new RectangleF(w - s, h - s, s, s), null); z.Drag = Stretch; Mix(hover == "grip" ? 1 : 2); if (!paint) return;
            using (Pen p = new Pen(hover == "grip" ? Ink : Ink3, 1.3f * u)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, w - 4 * u, h - 10 * u, w - 10 * u, h - 4 * u); g.DrawLine(p, w - 4 * u, h - 5.5f * u, w - 5.5f * u, h - 4 * u); }
        }
        static readonly string[] TabSigns = { "now", "tree", "chest", "skill", "set" };
        float TabRow(float y)
        {
            float x = (Pad - 5) * u, w = (Broad * u - 2 * x) / Tabs.Length, h = 48 * u; for (int i = 0; i < Tabs.Length; i++)
            {
                string tab = Tabs[i]; bool on = Tab == tab, near = hover == "tab " + tab; float at = x + i * w; if (on || near) Fill(on ? Raised : Box, at + 2 * u, y, w - 4 * u, h, 9 * u); Color c = on || near ? Ink : Ink2;
                Sign(TabSigns[i], c, at + w / 2 - 10 * u, y + 5 * u, 20 * u); PutMid(tab, 12.5f, on, c, at + w / 2, y + 26.5f * u); Add("tab " + tab, new RectangleF(at, y - 2 * u, w, h + 4 * u), delegate { Open(tab); });
            }
            return y + h + 9 * u;
        }

        // ---- a step as a picture --------------------------------------------------------------------------------
        static readonly Color Violet = Hex(0xC9A4F5);      // quests
        public static string PicOf(Step s) { return s.Gem != null ? Pics.Gem(s.Gem.Name) : s.Wear != null ? PicOf(s.Wear) : ""; }
        static string PicOf(Wear w) { return Pics.Item(w.Name, w.Base); }
        static string PicOf(Item i) { return i == null ? "" : Pics.Item(i.Rarity == "Unique" ? i.Name : "", i.Base); }
        public static string SignOf(Step s) { return s.Gem != null || s.Id.StartsWith("gem", StringComparison.Ordinal) ? "skill" : s.Wear != null ? Pics.SlotSign(s.Wear.Slot) : s.Take != null ? "point" : s.Kind == Kind.Quest || s.Kind == Kind.Trial ? "quest" : "now"; }
        public static Color InkOf(Step s) { return s.Take != null ? Gold : s.Kind == Kind.Quest || s.Kind == Kind.Trial ? Violet : Ink2; }
        /// <summary>The picture of a step on its plate. With the mouse on it he reads more about it.</summary>
        void Face(Step s, float x, float y, float size, float strong = 1) { Tile(PicOf(s), SignOf(s), InkOf(s), Rim, x, y, size, size, strong); Tell("face " + s.Id, x, y, size, size, delegate { return Facts(s); }); }
        /// <summary>What there is to say about a step.</summary>
        Info Facts(Step s)
        {
            if (s.Gem != null) return Facts(s.Gem.Name, GemCheck.CutOf(s.Gem, guide), guide.Can(s)); if (s.Wear != null) return Facts(s.Wear, null); Info i = new Info(s.Do, s.Why); if (s.Take != null) { Game.Node n = Plan.NodeOf(s.Take); if (n != null) foreach (string l in n.Stats) if (l != s.Why) i.Lines.Add(l); } else foreach (string h in s.How) i.Lines.Add(h); i.Sign = SignOf(s); return i;
        }
        /// <summary>A skill or a support: what it does, which uncut gem makes it, and whether he can use it.</summary>
        Info Facts(string gem, Cut c, Use can)
        {
            Info i = new Info(gem.Replace('\'', '’')); if (c.Level > 0) i.Lines.Add("Level " + c.Level + " " + (c.Kind.IndexOf("Support", StringComparison.Ordinal) >= 0 ? "support" : c.Kind.IndexOf("Spirit", StringComparison.Ordinal) >= 0 ? "spirit" : "skill") + " gem"); string says = Pics.Says(gem); if (says.Length > 0) i.Lines.Add(says); if (c.Line.Length > 0) i.Lines.Add(c.Line + "."); i.Pic = Pics.Gem(gem); i.Sign = c.Kind.IndexOf("Support", StringComparison.Ordinal) >= 0 ? "sup" : "skill"; Foot(i, can); return i;
        }
        void Foot(Info i, Use c) { if (c == null) return; if (c.Yes) { i.Foot = "You can use it now"; i.Tone = Tone.Good; return; } List<string> l = new List<string>(); if (c.Level > 0) l.Add("level " + c.Level); l.AddRange(c.Lacks); if (l.Count > 0) { i.Foot = "Not yet: you need " + Plan.And(l); i.Tone = Tone.Warning; } else if (c.Unseen.Count > 0) i.Foot = "Asks for " + Plan.And(c.Unseen); }
        /// <summary>An uncut gem: what "Level 4 Support" means.</summary>
        Info AboutCut(Cut c) { Info i = new Info("Level " + c.Level + " " + c.Kind.Replace("Uncut ", ""), c.Line + "."); string k = c.Kind.IndexOf("Support", StringComparison.Ordinal) >= 0 ? "support" : c.Kind.IndexOf("Spirit", StringComparison.Ordinal) >= 0 ? "spirit" : "skill"; i.Pic = "cut:" + k; i.Sign = k == "support" ? "sup" : k; i.Cost = Priced ? Prices.Thing(c.Kind + " (Level " + c.Level + ")") : null; return i; }
        /// <summary>"Level 12 Skill" with the picture of the uncut gem, and more about it with the mouse on it. Returns the x right of it.</summary>
        float Cutter(string id, Cut c, float size, bool strong, Color ink, float x, float y, bool brief = false) { float end = Uncut(c, size, strong, ink, x, y, brief); Tell("cut " + id, x, y, end - x, Tall(size), delegate { return AboutCut(c); }); return end; }

        // ---- the small view -------------------------------------------------------------------------------------
        float Small(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; if (wrong.Length > 0) y = NoLog(x, y, w) + 7 * u; Step s = guide.Current; bool can = s != null; if (!can && next.Count > 0) s = next[0];
            if (s == null) { y = Words("Nothing to do", 21, true, Ink2, x, y, w, 1); y = Words("You have done everything in this build.", 14.5f, false, Ink2, x, y, w, 2); }
            else
            {
                float size = 54 * u, k = x + size + 12 * u, top = y; Face(s, x, y + 3 * u, size, can ? 1 : 0.6f); y = Label(s, can, k, y, x + w - k); y = Words(s.Do, 20, true, can ? Ink : Ink2, k, y, x + w - k, 3); y = Words(s.Why, 14, false, Ink2, k, y + 1 * u, x + w - k, 2); y = Math.Max(y, top + size + 6 * u); string first = Before(s); y = Words(first, 13.5f, false, Ink2, x, y, w, 2);
                Cut c = s.Gem == null || Plan.Before(s.Gem, guide.Build.Gems) ? null : GemCheck.CutOf(s.Gem, guide); if (c != null && c.Level > 0) y = UseBox(s.Id, c, x, y + 4 * u, w) + 3 * u; if (can && first.Length == 0) y = CanUse(guide.Can(s), x, y, w, true);
            }
            if (warnings.Count > 0 && wrong.Length == 0) y = Careful(warnings[0], x, y + 7 * u, w, false);
            if (hover != "" && !Fixed && s != null)
            {
                y += 9 * u; float b = Button("done", can ? "Done" : "Done already", x, y, delegate { guide.Tick(s, Sources.You); Redraw(); }); b = Button("skip", "Skip", b, y, delegate { guide.Skip(s); Redraw(); }); if (guide.CanUndo) Button("undo", "Undo", b, y, delegate { guide.Undo(); Redraw(); }); y += ButtonTall * u;
            }
            return y;
        }
        /// <summary>"Use Level 12 Skill" on a field of its own.</summary>
        float UseBox(string id, Cut c, float x, float y, float w) { float h = 34 * u; Field(x, y, w, h); Put("Use", 14.5f, false, Ink2, x + 12 * u, y + 7 * u); Cutter("use " + id, c, 14.5f, true, Ink, x + 12 * u + Measure("Use", 14.5f, false) + 7 * u, y + 7 * u); return y + h; }
        /// <summary>"Do now" in gold, "Level 34" in grey, and where it happens. "Nothing to do" only when no notice asks him for something either.</summary>
        float Label(Step s, bool can, float x, float y, float w)
        {
            bool fight = can && s == guide.Fighting, asked = here.Count > 0 || warnings.Exists(delegate(Warning a) { return a.Ask || a.Tab.Length > 0; }); string t = fight ? "You are fighting now" : can ? "Do now" : (asked ? "" : "Nothing to do. ") + (s.Level > me.Level ? "Next at level " + s.Level : Waits(s) ? "With your next point:" : "Next:"); Put(t, 14, true, can ? Gold : Ink3, x, y); float right = x + w; if (spend > 0) right = PutRight(spend == 1 ? "1 point to spend" : spend + " points to spend", 13.5f, false, Ink2, right, y + 0.4f * u) - 10 * u;
            string at = At(s); if (can && !fight && at.Length > 0) { float from = x + Measure(t, 14, true) + 7 * u; Put(Fit(at, 13.5f, false, right - from), 13.5f, false, Ink2, from, y + 0.4f * u); } return y + Tall(14) + 1 * u;
        }
        /// <summary>When a later step comes: "Level 34", or what it waits for.</summary>
        string When(Step s) { return s.Level > me.Level ? "Level " + s.Level : Waits(s) ? "Next point" : s.Take != null && s.Take.Trial > 0 ? "After the trial" : "Later"; }
        /// <summary>It only waits for a point to spend. Points of the big change wait for more than that.</summary>
        bool Waits(Step s) { return s.Take != null && !s.Take.Out && s.Take.Trial == 0 && (guide.Build.Respec == null || s.Level < guide.Build.Respec.Level); }
        string At(Step s) { if (s.Area.Length == 0) return ""; foreach (string a in s.Area.Split(' ')) if (me != null && a == me.Area) return "here"; string b = Named(s.Area.Split(' ')[0]); return b.Length > 0 ? "in " + b : ""; }
        /// <summary>The name of a place, or nothing: some have one only for the makers of the game ("[DNT] ..."), new ones are not known yet.</summary>
        static string Named(string area) { Game.Area a = Game.AreaOf(area); return a != null ? a.Name.StartsWith("[", StringComparison.Ordinal) ? "" : a.Name : Game.Safe(area) ? "your hideout" : ""; }
        /// <summary>One thing he should know: a dot and a word, then what it is. Orange when something is wrong, gold for a tip and for what he can do at once. On the page it has a button when a click helps: to the page where it stands, or "Done".</summary>
        float Careful(Warning a, float x, float y, float w, bool page)
        {
            bool act = a.Ask && a.Tab.Length == 0; string word = act ? "Do now" : a.Level > 1 ? "Careful" : a.Level > 0 ? "Note" : "Tip"; Color c = act || a.Level < 1 ? Gold : Orange; float right = x + w, end = right, top = y;
            if (page && !Fixed) { if (a.Tab.Length > 0) end = ButtonRight("show " + a.Id, "Show", right, y, delegate { Open(a.Tab); slot = a.Slot; Redraw(); }); else if (a.Ask && a.Step != null) end = ButtonRight("did " + a.Id, "Done", right, y, delegate { guide.Tick(a.Step, Sources.You); Redraw(); }); }
            Dot(c, x, y + 5.5f * u, 8 * u); x += 13 * u; w = end - x; Put(word, 14, true, c, x, y); y = Behind(a.Text, 14, Ink, x, y, w, Measure(word, 14, true) + 7 * u, 3);
            if (page) { y = Words(a.Why, 13, false, Ink2, x, y, w, 2); if (a.From.Length > 0) y = Words(Source(a.From, a.At), 12.5f, false, Ink3, x, y, w, 1); } return end < right ? Math.Max(y, top + ButtonTall * u) : y;
        }
        /// <summary>Text that begins behind a word and goes on below it.</summary>
        float Behind(string s, float size, Color c, float x, float y, float w, float used, int max)
        {
            List<string> p = Pieces(s); int n = 0; string first = ""; while (n < p.Count) { string t = n == 0 ? p[0] : first + " " + p[n]; if (Measure(t, size, false) > w - used) break; first = t; n++; }
            if (n == p.Count - 1 && n > 2) n--; first = string.Join(" ", p.ToArray(), 0, n); string rest = string.Join(" ", p.ToArray(), n, p.Count - n);
            Put(first, size, false, c, x + used, y); y += Tall(size); return rest.Length == 0 ? y : Words(rest, size, false, c, x, y, w, max - 1);
        }

        // ---- words ----------------------------------------------------------------------------------------------
        string Source(string from, DateTime at) { return (from == Sources.You ? "Typed in by you" : from == Sources.Log ? "From the game’s log" : from == Sources.Screen ? "Seen on the screen" : from == Sources.Copy ? "Read with Ctrl+C" : "From " + from) + ", " + Ago(at); }
        string Ago(DateTime at)
        {
            TimeSpan t = host.Now - at; if (at == DateTime.MinValue) return "age unknown"; if (t.TotalMinutes < 1) return "just now"; if (t.TotalMinutes < 60) return Many((int)t.TotalMinutes, "minute"); if (t.TotalHours < 24) return Many((int)t.TotalHours, "hour"); return t.TotalDays < 2 ? "yesterday" : Many((int)t.TotalDays, "day");
        }
        static string Many(int n, string what) { return n + " " + what + (n == 1 ? "" : "s") + " ago"; }
    }
}
