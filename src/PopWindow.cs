using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace BuildGuide
{
    /// <summary>
    /// What comes up by itself: "Level 28", then what to do. In a window of its own, one at a time. Clicks always go through to the game, also while
    /// the overlay is unlocked: he aims with the mouse, and this stands where the enemies are. Only the example from the settings can be dragged.
    /// </summary>
    sealed class PopWindow : Glass
    {
        const double FadeTime = 0.22, Least = 3;            // Least: so long everyone stays, also when the next one is waiting
        readonly List<Popup> waiting = new List<Popup>(); readonly Stopwatch clock = Stopwatch.StartNew(); readonly Timer fade = new Timer(); Popup now, pushed; double since, until, left, looked; bool through = true;      // pushed: went away for an answer to Ctrl+C and comes back for the time it had left
        public PopWindow(IHost host) : base(host, "Build Guide pop-up") { fade.Interval = 25; fade.Tick += delegate { Step(); }; }
        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= Native.WS_EX_TRANSPARENT; return c; } }

        public Popup Showing { get { return now; } }
        double Time { get { return clock.Elapsed.TotalSeconds; } }

        /// <summary>Waits its turn. An answer to something the player just did (Now) comes at once.</summary>
        public void Add(Popup p)
        {
            if (!set.Pops && !p.Now) return; if (now == null) { Show(p, Long(p)); return; } if (!p.Now) { waiting.Add(p); return; }
            if (!now.Now && until - Time > 1.5) { left = until - Time; pushed = now; waiting.Insert(0, now); } Show(p, Long(p));
        }
        double Long(Popup p) { return p.Seconds > 0 ? p.Seconds : Math.Max(2, set.PopSeconds); }
        void Show(Popup p, double seconds) { fade.Stop(); now = p; since = Time; until = Time + seconds; Up = true; hover = ""; Pass(); Forget(); Draw(); Native.ShowQuietly(Handle, true); }
        protected override bool Quiet { get { return now == null || now.Id != "example" || set.Locked; } }
        /// <summary>Lets the mouse through to the game, or not.</summary>
        void Pass() { bool pass = Quiet; if (pass == through || !IsHandleCreated) return; through = pass; hover = ""; Native.SetClickThrough(Handle, pass); }

        /// <summary>About 10 times a second.</summary>
        public void Tick()
        {
            Pass(); if (now == null || fade.Enabled) return; if (hover != "" && !through) { until = Math.Max(until, Time + 1); return; } bool go = Time >= until || waiting.Count > 0 && Time - since >= (now.Now ? Least + 2 : Least);
            if (!go && !now.Now && Time - since > 2 && Time - looked > 0.5) { looked = Time; List<Popup> one = new List<Popup>(); one.Add(now); go = Guide.Merge(one) == null; }      // he has done all of it: no need to stand there any longer
            if (go) { until = Time; fade.Start(); }
        }
        /// <summary>Fades out for a moment, then the next one.</summary>
        void Step()
        {
            if (now == null) { fade.Stop(); return; } if (hover != "" && !through) { fade.Stop(); until = Time + 1; Fade(255); return; } double rest = 1 - (Time - until) / FadeTime; if (rest > 0) { Fade((byte)(255 * rest)); return; }
            fade.Stop(); Next();
        }
        /// <summary>All that wait come together as one, without what is done by now.</summary>
        void Next()
        {
            now = null; Popup p = waiting.Count == 0 ? null : Guide.Merge(waiting); bool again = p != null && waiting.Count == 1 && waiting[0] == pushed; if (again) { pushed.Lines = p.Lines; pushed.More = p.More; p = pushed; } waiting.Clear(); pushed = null;
            if (p != null) { Show(p, again ? left : Long(p)); return; } Up = false; hover = ""; Native.ShowQuietly(Handle, false);
        }
        public void Clear() { waiting.Clear(); pushed = null; fade.Stop(); now = null; Up = false; hover = ""; if (IsHandleCreated) Native.ShowQuietly(Handle, false); }

        // ---- place ----------------------------------------------------------------------------------------------
        // PopX, PopY: the middle of the upper edge, so it stays where it is whatever its size. Usually it stands beside the character, who is in the middle of the
        // screen with the life bar above the head, and below the strip at the top that the DPS meter takes its pictures of
        protected override float Broad { get { return 400; } }
        protected override Rectangle Home { get { if (set.PopX != int.MinValue) return Screen.FromPoint(new Point(set.PopX, set.PopY)).Bounds; bool front; Rectangle a = Native.AreaOf(Native.GameWindow("Path of Exile 2", out front)); return a.IsEmpty ? Screen.PrimaryScreen.Bounds : a; } }
        protected override Point Spot(int w, int h) { Rectangle s = Home; return set.PopX == int.MinValue ? Inside(s, s.X + s.Width / 2 + (int)(s.Height * 0.075), s.Y + (int)(s.Height * 0.12), w, h) : Inside(s, set.PopX - w / 2, set.PopY, w, h); }
        protected override void Dropped() { Point c = new Point(Left + Width / 2, Top + Height / 2), p = Inside(Screen.FromPoint(c).Bounds, Left, Top, Width, Height); set.PopX = p.X + Width / 2; set.PopY = p.Y; host.SettingsChanged(); Draw(); }
        protected override void Look() { Draw(); }

        // ---- picture --------------------------------------------------------------------------------------------
        protected override float Compose()
        {
            const float Pad = 18; float x = Pad * u, y = 11 * u, w = (Broad - 2 * Pad) * u; if (now == null) return y; Add("pop", new RectangleF(0, 0, Broad * u, 2000 * u), delegate { Next(); });
            if (now.Tone == Tone.Good) { Tick(Green, x, y + 9 * u, 19 * u); y = Words(now.Title, 23, true, Green, x + 27 * u, y, w - 27 * u, 2); } else y = Words(now.Title, 23, true, ToneColor(now.Tone), x, y, w, 2);
            for (int i = 0; i < Math.Min(3, now.Lines.Count); i++) { PopLine l = now.Lines[i]; y += (i == 0 ? 6 : 10) * u; float size = 44 * u, k = x + size + 12 * u, top = y; Step s = l.Step; bool face = s != null; if (face) Tile(Overlay.PicOf(s), Overlay.SignOf(s), Overlay.InkOf(s), Rim, x, y + 1 * u, size, size); else k = x; y = Words(l.Text, 17, true, Ink, k, y, x + w - k, 2); y = Words(l.Why, 14, false, Ink2, k, y, x + w - k, 2); if (face) y = Math.Max(y, top + size + 2 * u); }
            int more = now.More + Math.Max(0, now.Lines.Count - 3); if (more > 0) y = Words("And " + more + " more in the overlay", 14, false, Ink3, x, y + 8 * u, w, 1); return y + 13 * u;
        }
    }
}
