using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace BuildGuide
{
    /// <summary>
    /// One press of a key for which one picture of the game may be taken, and never a second one. Key: its name. What: it "opens" or "closes" a window, or it "holds" (Ctrl, Alt or Shift while one is open).
    /// Later: the picture comes a moment after the press, when the game has drawn what the press has changed. Otherwise at once, before the game takes the window away.
    /// </summary>
    sealed class Tap
    {
        public string Key = "", What = ""; public int Windows; public long Pressed; public bool Later; public IntPtr Game; public volatile bool Off;      // Windows: which ones it is about, one bit for each of KeyWatch.Windows. Pressed: when, by the clock of KeyWatch. Off: another press came first, this one gets no picture any more
        public Film Film; public DateTime Taken; public double After, Took, Gap; public int No; public string Lost = "";      // the picture, when it was taken, how many milliseconds after the press was seen, how long that took, and its number since the start. Gap: how long the keys hadn't been looked at before, so the press is at most that much older. Lost: why there is none
        readonly long at = Stopwatch.GetTimestamp(); public double Age { get { return (Stopwatch.GetTimestamp() - at) * 1000.0 / Stopwatch.Frequency; } }
    }

    /// <summary>Watches the hotkeys by asking Windows about every 10 ms which keys are down. Nothing is taken from the game: it gets every key as well.</summary>
    sealed class KeyWatch
    {
        readonly Settings set; volatile string asking = ""; volatile bool stop;
        /// <summary>"open", "lock", "done" or "big". All events come on the key thread.</summary>
        public event Action<string> Pressed;
        /// <summary>The player pressed Ctrl+C in the game, and the game has put something on the clipboard. CopiedAt: where the mouse was.</summary>
        public event Action Copied; public Point CopiedAt;
        /// <summary>The key that was pressed after Ask(true), with Ctrl, Shift and Alt as in Settings. 0: Esc.</summary>
        public event Action<int> Taken;
        /// <summary>Another window is in front now.</summary>
        public event Action Moved;
        /// <summary>The key for the buttons of the locked overlay is held, or not any more. Only after a moment: a quick Ctrl+Q in a fight doesn't count.</summary>
        public event Action Holds; public bool Holding { get { return holding; } } volatile bool holding; long holdAt; const int Quick = 150;
        void Hold(int m) { int bit = set.HoldBit; bool on = bit != 0 && set.Locked && m == bit; if (!on) holdAt = now; bool h = on && now - holdAt >= Quick; if (h == holding) return; holding = h; if (Holds != null) Holds(); }

        public KeyWatch(Settings s) { set = s; for (int i = 0; i < was.Length; i++) was[i] = true; }      // keys that are already down at the start don't count
        public void Start() { Thread t = new Thread(Watch); t.IsBackground = true; t.Name = "keys"; t.Priority = ThreadPriority.Highest; t.Start(); }      // it sleeps nearly all the time, but the game takes a closed window away in its next frame
        public void Stop() { stop = true; }
        public void Ask(bool on) { asking = on ? "new" : ""; }

        // While one of the game's windows is open, it looks every millisecond instead of every ten: the press that closes the window has to be seen before the game has drawn its next frame.
        readonly Stopwatch time = Stopwatch.StartNew(); long now; double lookAt, gap;
        void Watch()
        {
            bool fine = false; while (!stop)
            {
                bool quick = Soon(); if (quick != fine) { fine = quick; Native.FineTimer(fine); } Thread.Sleep(fine ? 1 : inGame || usedLast || asking.Length > 0 ? 10 : 30);      // in another program only the hotkeys count, and Windows remembers a tap until the next look
               
                try { double t = time.Elapsed.TotalMilliseconds; gap = t - lookAt; lookAt = t; now = (long)t; watched = Look(); int m = Mods() | (heldAt == look ? held & ~before : 0), fresh = m & ~before; before = m; if (fresh != 0 && watched) Modifier(fresh); Hold(m); } catch (Exception e) { Program.Log(e); Thread.Sleep(1000); }
            }
            if (fine) Native.FineTimer(false);
        }

        readonly bool[] was = new bool[256], first = new bool[256]; readonly int[] at = new int[256]; int look = 1;
        /// <summary>True once per press, also for a tap that is shorter than the pause between two looks. Whoever asks for the same key in the same look gets the same answer.</summary>
        bool Press(int vk) { if (at[vk] == look) return first[vk]; bool tapped, down = Native.KeyDown(vk, out tapped); at[vk] = look; first[vk] = !was[vk] && (down || tapped); was[vk] = down; return first[vk]; }

        /// <summary>One look at the keys. True when it has looked at those of the game's windows as well.</summary>
        bool Look()
        {
            look++; IntPtr f = Native.Front(); bool change = f != front; if (change) { front = f; usedLast = looked = false; asksAt = chat = open = 0; if (Moved != null) Moved(); } if (now >= asksAt) { inGame = Native.IsGame(f); asksAt = now + (inGame ? 1000 : 200); } if (!inGame && (Press(1) | Press(2))) usedLast = Native.MouseOnOurs();
            if (asking.Length > 0) { Take(); return false; } int[] keys = { set.KeyOpen, set.KeyLock, set.KeyDone, set.KeyBig };
            for (int i = 0; i < 4; i++)
            {
                int vk = keys[i] & 0xFF; bool seen = false; for (int j = 0; j < i; j++) if ((keys[j] & 0xFF) == vk) seen = true; if (vk == 0 || seen || !Press(vk)) continue;      // several actions can share one key
                int mods = Held(), n = Array.IndexOf(keys, vk | mods); if (n < 0) n = Array.IndexOf(keys, vk | mods & ~Settings.Alt);           // Alt is held to see item names, so it only counts where it was asked for. Ctrl and Shift always do: Ctrl+F5 never opens and closes
                if (n >= 0 && ForUs() && Pressed != null) Pressed(Names[n]);
            }
            if (inGame && set.ItemCheck) Copy(Press('C') && !change, (Held() & Settings.Ctrl) != 0); if (!inGame || !set.Look) return false; Window(change || !watched); return true;
        }
        /// <summary>Ctrl, Shift and Alt that go with a key seen at this look. Those of the last look count as well: a quick hand has let go of them by now, and Ctrl+F5 must not close the overlay.</summary>
        int Held() { if (heldAt != look) { heldAt = look; held = before | Mods(); } return held; }
        int before, held, heldAt;
        static int Mods() { return Mod(0x11, Settings.Ctrl) | Mod(0x10, Settings.Shift) | Mod(0x12, Settings.Alt); }
        static int Mod(int vk, int bit) { bool tapped; return Native.KeyDown(vk, out tapped) || tapped ? bit : 0; }
        public static readonly string[] Names = { "open", "lock", "done", "big" };

        // ---- is the key meant for us? ----------------------------------------------------------------------------
        // F5 also reloads a web page, and every program gets its keys as always. So the only question is when the player means the overlay:
        // - the game, a window of our own, the desktop or the taskbar is in front: always.
        // - a folder window: yes, there he has just double-clicked the exe, and F5 does no harm there.
        // - any other program (browser, Path of Building, Discord): only while the last click went to the overlay. The overlay never comes to the front itself, so that click is the only sign that he is using it.
        IntPtr front; bool inGame, usedLast; long asksAt;
        bool ForUs() { return inGame || usedLast || Native.IsGame(front) || Native.IsOurs(front) || Native.IsDesktop(front) || Native.ClassOf(front) == "CabinetWClass"; }

        // ---- Ctrl+C in the game ----------------------------------------------------------------------------------
        // Windows counts how often something was copied. That number is only asked for while Ctrl is held, and nothing looks at the clipboard itself. Each press may be answered once, by the
        // next copy: as soon as the number has gone up and rests for a moment, the text is read. A press without a copy (nothing under the mouse) ends unanswered.
        uint count; long copiedAt = -9999, patience; int open; bool news, looked;      // copiedAt: when the last copy was seen. news: that copy has not answered a press yet. open: presses that wait for an answer, until patience is over
        void Copy(bool c, bool ctrl)
        {
            bool first = !looked; looked = ctrl || open > 0; if (!looked) return; uint n = Native.ClipboardNumber();
            if (n != count) { count = n; copiedAt = now; news = c || !first; } else if (first) copiedAt = now - 9999;         // what was copied while Ctrl was up is nobody's answer
            if (c && ctrl) { open++; patience = now + 800; CopiedAt = Native.Mouse(); if (now - copiedAt > 60) news = false; }                         // a copy just before the press was seen is this one's: the game was faster than this look at the keys
            if (open == 0) return; if (news && now - copiedAt >= 8) { news = false; open--; if (Copied != null) Copied(); } else if (now > patience) open = 0;
        }

        // ---- he opens or closes a window of the game ---------------------------------------------------------------
        // GGG allows one picture of the screen for each key he presses. These are the only presses that get one:
        // - the game's key for the inventory, the skills, the character or the passive tree, when that window isn't open: a moment later, when it is drawn;
        // - the same key, Esc or the game's key "close all windows" (Space) while it is open: at once, as long as the window is still there. That is how changes he has made in between are seen. The tree is different: its points stand in the log, and P may also be a letter in its search field. So there the picture comes a moment later and shows whether it is still open. Only as long as not all of his points are known it is taken at once;
        // - Ctrl, Alt or Shift while one of them is open: at once, and not within a second after another picture.
        // Whether a window is open is only known from the last picture. A click on its X closes it too, that is noted without a picture.
        public static readonly string[] Windows = { "bag", "skills", "sheet", "tree" }; public const int Bag = 1, Skills = 2, Sheet = 4, Tree = 8, Every = 15;
        /// <summary>One picture may be taken for this press. Comes a millisecond or two after it: a picture that isn't for later has to be taken right in here, before the game's next frame.</summary>
        public event Action<Tap> Due;
        /// <summary>He clicked on the X of the passive tree.</summary>
        public event Action TreeShut;
        /// <summary>His tree isn't known yet: then the closing press gets its picture at once too, because he has moved the tree since it opened.</summary>
        public volatile bool TreeAtOnce;
        readonly object gate = new object(); int up, asked; readonly long[] last = new long[Windows.Length]; long askedAt, tapAt = -9999; Tap waits; bool watched;      // up: windows that the last picture showed. asked: he has just opened these, no picture yet. last: when he last pressed or clicked something about each window, so that a picture from before changes nothing. waits: its picture is still to come
        long chat;                                               // until then he is probably writing: Enter opens and sends, Esc closes. Those letters open nothing
        /// <summary>Those that are open, or were asked for so shortly ago that no picture could tell yet.</summary>
        int There { get { lock (gate) return up | (now - askedAt < 1500 ? asked : 0); } }
        /// <summary>One of the windows is open whose closing press has to be seen quickly.</summary>
        bool Soon() { return inGame && now >= chat && (There & ~Tree) != 0; }

        void Window(bool fresh)
        {
            int[] own = { set.KeyBag, set.KeySkills, set.KeySheet, set.KeyTree }; int hit = 0, near = 0; for (int i = 0; i < 4; i++)
            {
                int vk = own[i] & 0xFF, need = own[i] & (Settings.Ctrl | Settings.Alt), held; if (vk == 0 || !Press(vk)) continue;      // asked for each time: Windows remembers a tap until then, also one from the chat or from another program
                held = Held() & (Settings.Ctrl | Settings.Alt); if (held == need) hit |= 1 << i; else if ((held & need) == need && (vk != 'C' || (held & Settings.Ctrl) == 0)) near |= 1 << i;      // many hold Alt all the time to see the names of items, and the keys work for them all the same. But Ctrl+C copies an item
            }
            if (hit == 0) hit = near;
            int k = set.KeyShut & 0xFF; bool shut = k != 0 && k != 0x1B && Press(k) && (Held() & Settings.Ctrl) == (set.KeyShut & Settings.Ctrl) && hit == 0; bool enter = Press(0x0D), esc = Press(0x1B), click = Press(1); if (fresh) return; if (click) { Cross(); chat = 0; } int there = There; bool tree = (there & Tree) != 0;      // a click takes him out of the chat, or it was another field that Enter belonged to. A letter seen together with Enter was still for the chat
            if (enter) { chat = now < chat ? 0 : now + 20000; return; } if (now < chat) { if (esc) chat = 0; else if (hit != 0) chat = Math.Max(chat, now + 8000); if (!esc || !tree) return; }      // Esc closes only the chat then
            if (esc) { if (there != 0) Give("Esc", "closes", there); return; } if (shut && there != 0) { Give(Settings.KeyName(set.KeyShut), "closes", there); return; } if (hit == 0) return; string key = Settings.KeyName(own[Lowest(hit)]);
            if ((hit & there) != 0) Give(key, "closes", hit & there); else Give(key, "opens", hit);      // one of the two: when two windows have the same key, it is still one press
        }
        static int Lowest(int bits) { int i = 0; while ((bits & 1 << i) == 0) i++; return i; }
        /// <summary>"bag", or "bag+skills" for two at once.</summary>
        public static string Called(int windows) { string s = ""; for (int i = 0; i < 4; i++) if ((windows & 1 << i) != 0) s += (s.Length > 0 ? "+" : "") + Windows[i]; return s; }
        /// <summary>He uses them in these windows anyway: Ctrl moves things, Alt shows more about them.</summary>
        void Modifier(int fresh) { int there; lock (gate) there = up; if (there == 0 || now < chat || now - tapAt < 1000) return; Give((fresh & Settings.Ctrl) != 0 ? "Ctrl" : (fresh & Settings.Shift) != 0 ? "Shift" : "Alt", "holds", there); }
        void Give(string key, string what, int windows)
        {
            Tap t = new Tap(); t.Key = key; t.What = what; t.Gap = gap; t.Windows = windows; t.Game = front; t.Later = what == "opens" || what == "closes" && (windows & Tree) != 0 && !TreeAtOnce; tapAt = now;
            lock (gate) { t.Pressed = now; if (what != "holds") Touch(windows); if (what == "opens") { asked = now - askedAt < 1500 ? asked | windows : windows; askedAt = now; t.Windows = asked; } else if (what == "closes" && !t.Later) { up &= ~windows; asked &= ~windows; } }
            if (waits != null && what != "holds" && (t.Later || (waits.Windows & windows) != 0)) waits.Off = true; if (t.Later) waits = t; if (Due != null) Due(t);      // the later picture shows what the earlier one would have shown
        }
        void Touch(int windows) { for (int i = 0; i < last.Length; i++) if ((windows & 1 << i) != 0) last[i] = now; }
        /// <summary>What the picture for this press has shown: which windows are open. looked: the ones it would have shown. It says nothing about a window that he was just opening or closing, the game needs a moment for that.</summary>
        public void Shown(Tap t, int seen, int looked)
        {
            long shot = t.Pressed + (long)t.After; lock (gate) { int sure = 0; for (int i = 0; i < last.Length; i++) if ((looked & 1 << i) != 0 && last[i] <= shot - 250) sure |= 1 << i; asked &= ~sure; up = up & ~sure | seen & sure; if ((seen & ~Tree) != 0) up &= ~Tree; if ((up & Tree) != 0) up = Tree; }      // the tree covers all others
        }
        /// <summary>Was this window open when it was last seen, and has nothing closed it since? 0: any of them.</summary>
        public bool Open(int window) { int there = There; return window == 0 ? there != 0 : (there & window) != 0; }
        /// <summary>The last picture showed it open, and he has pressed nothing about it since.</summary>
        public bool Sure(int window) { lock (gate) return (up & window) != 0; }
        /// <summary>In another area, or without the game, all are closed.</summary>
        public void AllClosed() { lock (gate) { up = asked = 0; Touch(Every); } }
        /// <summary>He clicked: was it on the X of an open window? It stands at the same place in all windows of one side, measured on real pictures of a screen 1440 high. That of the tree is right of its title in the middle.</summary>
        void Cross()
        {
            if (There == 0) return; Rectangle a = Native.AreaOf(front); if (a.IsEmpty) return; Point p = Native.Mouse(); double u = a.Height / 1440.0, near = 26 * u; int hit = 0;
            if (Math.Abs(p.Y - a.Y - 91 * u) < near) { if (Math.Abs(p.X - a.X - 838 * u) < near) hit |= Skills | Sheet; if (Math.Abs(a.Right - p.X - 37 * u) < near) hit |= Bag; } if (Math.Abs(p.Y - a.Y - 41 * u) < near && Math.Abs(p.X - a.X - a.Width / 2.0 - 343 * u) < near) hit |= Tree;
            lock (gate) { hit &= There; if (hit == 0) return; up &= ~hit; asked &= ~hit; Touch(hit); } if ((hit & Tree) != 0 && TreeShut != null) TreeShut();
        }

        // ---- a new key -------------------------------------------------------------------------------------------
        bool listening;
        void Take()
        {
            for (int vk = 5; vk < 255; vk++)
            {
                if (vk == 7 || vk >= 0x10 && vk <= 0x12 || vk >= 0xA0 && vk <= 0xA5 || vk == 0x5B || vk == 0x5C) continue; bool p = Press(vk); if (!p || !listening) continue;      // Ctrl, Shift, Alt and the Windows keys only go with another key
                asking = ""; listening = false; if (Taken != null) Taken(vk == 0x1B ? 0 : vk | Held()); return;
            }
            listening = true;
        }
    }
}
