using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace BuildGuide
{
    /// <summary>Watches the hotkeys by asking Windows about every 10 ms which keys are down. Nothing is taken from the game: it gets every key as well.</summary>
    sealed class KeyWatch
    {
        readonly Settings set; volatile string asking = ""; volatile bool stop;
        /// <summary>"open", "lock", "done" or "big". All events come on the key thread.</summary>
        public event Action<string> Pressed;
        /// <summary>The player pressed Ctrl+C in the game, and the game has put something on the clipboard.</summary>
        public event Action Copied;
        /// <summary>The key that was pressed after Ask(true), with Ctrl, Shift and Alt as in Settings. 0: Esc.</summary>
        public event Action<int> Taken;

        public KeyWatch(Settings s) { set = s; for (int i = 0; i < was.Length; i++) was[i] = true; }      // keys that are already down at the start don't count
        public void Start() { Thread t = new Thread(Watch); t.IsBackground = true; t.Name = "keys"; t.Priority = ThreadPriority.AboveNormal; t.Start(); }
        public void Stop() { stop = true; }
        public void Ask(bool on) { asking = on ? "new" : ""; }

        void Watch() { while (!stop) { Thread.Sleep(10); try { Look(); before = Mods(); } catch (Exception e) { Program.Log(e); Thread.Sleep(1000); } } }

        readonly bool[] was = new bool[256], first = new bool[256]; readonly int[] at = new int[256]; int look = 1;
        /// <summary>True once per press, also for a tap that is shorter than the pause between two looks. Whoever asks for the same key in the same look gets the same answer.</summary>
        bool Press(int vk) { if (at[vk] == look) return first[vk]; bool tapped, down = Native.KeyDown(vk, out tapped); at[vk] = look; first[vk] = !was[vk] && (down || tapped); was[vk] = down; return first[vk]; }

        void Look()
        {
            look++; IntPtr f = Native.Front(); bool change = f != front; if (change) { front = f; usedLast = looked = false; looks = open = chat = 0; } if (looks++ % (inGame ? 100 : 20) == 0) inGame = Native.IsGame(f); if (!inGame && (Press(1) | Press(2))) usedLast = Native.MouseOnOurs();
            if (asking.Length > 0) { Take(); return; } int[] keys = { set.KeyOpen, set.KeyLock, set.KeyDone, set.KeyBig };
            for (int i = 0; i < 4; i++)
            {
                int vk = keys[i] & 0xFF; bool seen = false; for (int j = 0; j < i; j++) if ((keys[j] & 0xFF) == vk) seen = true; if (vk == 0 || seen || !Press(vk)) continue;      // several actions can share one key
                int mods = Held(), n = Array.IndexOf(keys, vk | mods); if (n < 0) n = Array.IndexOf(keys, vk | mods & ~Settings.Alt);           // Alt is held to see item names, so it only counts where it was asked for. Ctrl and Shift always do: Ctrl+F5 never opens and closes
                if (n >= 0 && ForUs() && Pressed != null) Pressed(Names[n]);
            }
            if (inGame && set.ItemCheck) Copy(Press('C') && !change, (Held() & Settings.Ctrl) != 0); if (inGame && set.Look) Window(change);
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
        IntPtr front; bool inGame, usedLast; int looks;
        bool ForUs() { return inGame || usedLast || Native.IsGame(front) || Native.IsOurs(front) || Native.IsDesktop(front) || Native.ClassOf(front) == "CabinetWClass"; }

        // ---- Ctrl+C in the game ----------------------------------------------------------------------------------
        // Windows counts how often something was copied. That number is only asked for while Ctrl is held, and nothing looks at the clipboard itself. Each press may be answered once, by the
        // next copy: as soon as the number has gone up and rests for one look, the text is read. A press without a copy (nothing under the mouse) ends unanswered.
        uint count; int calm = 99, open, patience; bool news, looked;      // calm: looks since the last copy. news: that copy has not answered a press yet. open: presses that wait for an answer
        void Copy(bool c, bool ctrl)
        {
            bool first = !looked; looked = ctrl || open > 0; if (!looked) return; uint n = Native.ClipboardNumber();
            if (n != count) { count = n; calm = 0; news = c || !first; } else calm = first ? 99 : calm + 1;                  // what was copied while Ctrl was up is nobody's answer
            if (c && ctrl) { open++; patience = 60; if (calm > 5) news = false; }                                           // a copy just before the press was seen is this one's: the game was faster than this look at the keys
            if (open == 0) return; if (news && calm > 0) { news = false; open--; if (Copied != null) Copied(); } else if (--patience <= 0) open = 0;
        }

        // ---- he opens or closes a window of the game ---------------------------------------------------------------
        /// <summary>"bag", "skills" or "sheet": he pressed the game's key for that window. For the one picture that may be taken for this press. True: the press closes it, because it was seen open.</summary>
        public event Action<string, bool> Opened;
        /// <summary>This window was seen open: the next press of its key closes it.</summary>
        public void IsOpen(string which) { lock (Windows) { up |= 1 << Array.IndexOf(Windows, which); if (which == "skills") up &= ~4; if (which == "sheet") up &= ~2; } }      // skills and character share one place: the one just opened has taken it
        /// <summary>Esc closes them all, and so does another area.</summary>
        public void AllClosed() { lock (Windows) up = 0; }
        /// <summary>He clicked: was it on the X of an open window? It stands at the same place in all windows of one side, measured on real pictures of a screen 1440 high.</summary>
        void Cross()
        {
            Rectangle a = Native.AreaOf(front); Point p = Native.Mouse(); double u = a.Height / 1440.0, near = 26 * u; if (a.IsEmpty || Math.Abs(p.Y - a.Y - 91 * u) > near) return;
            lock (Windows) { if (Math.Abs(p.X - a.X - 838 * u) < near) up &= ~6; if (Math.Abs(a.Right - p.X - 37 * u) < near) up &= ~1; }
        }
        int up;                                                  // one bit for each of these windows that was seen open
        int chat;                                                // looks for which he is probably writing: Enter opens and sends, Esc closes. Those letters open nothing
        void Window(bool change)
        {
            int[] own = { set.KeyBag, set.KeySkills, set.KeySheet }; int hit = -1; for (int i = 0; i < 3; i++) if ((own[i] & 0xFF) != 0 && Press(own[i] & 0xFF) && ((Held() ^ own[i]) & (Settings.Ctrl | Settings.Alt)) == 0) hit = i;      // asked for each time: Windows remembers a tap until then, also one from the chat or from another program
            bool enter = Press(0x0D), esc = Press(0x1B); if (change) return; if (up != 0 && Press(1)) Cross(); if (enter) chat = chat > 0 ? 0 : 2000; if (esc) { chat = 0; AllClosed(); } if (chat > 0) { chat--; return; } if (hit < 0) return;
            bool closes; lock (Windows) { closes = (up & 1 << hit) != 0; up &= ~(1 << hit); } if (Opened != null) Opened(Windows[hit], closes);
        }
        public static readonly string[] Windows = { "bag", "skills", "sheet" };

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
