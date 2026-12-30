using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BuildGuide
{
    /// <summary>The Windows calls the overlay needs. Nothing here reads another program's memory or sends input to it.</summary>
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLENDFUNCTION { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref SIZE size, IntPtr src, ref POINT srcPos, int key, ref BLENDFUNCTION blend, int flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

        public const int WS_EX_TOPMOST = 0x8, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000;
        const int GWL_EXSTYLE = -20;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        /// <summary>Work in real pixels on every monitor, so nothing is blurred or put in the wrong place.</summary>
        public static void UseRealPixels()
        {
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch (EntryPointNotFoundException) { }
            try { SetProcessDPIAware(); } catch (EntryPointNotFoundException) { }
        }

        public static bool KeyDown(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }
        /// <summary>Is the key down, and was it tapped since the last look? The second catches taps shorter than the pause between looks.</summary>
        public static bool KeyDown(int vk, out bool tapped) { short s = GetAsyncKeyState(vk); tapped = (s & 1) != 0; return (s & 0x8000) != 0; }

        // ---- windows ---------------------------------------------------------------------------------------------
        public const string GameTitle = "Path of Exile 2";
        /// <summary>By its title. A folder in the Explorer with the same name doesn't count.</summary>
        public static bool IsGame(IntPtr h) { return h != IntPtr.Zero && TitleOf(h) == GameTitle && ClassOf(h) != "CabinetWClass"; }
        /// <summary>The game's window, or zero when the game isn't open.</summary>
        public static IntPtr FindGame()
        {
            IntPtr f = GetForegroundWindow(), found = IntPtr.Zero; if (IsGame(f)) return f; EnumWindows(delegate(IntPtr w, IntPtr x) { if (!IsWindowVisible(w) || !IsGame(w)) return true; found = w; return false; }, IntPtr.Zero); return found;
        }
        public static IntPtr GameWindow(string title, out bool inFront) { IntPtr h = FindGame(); inFront = h != IntPtr.Zero && h == GetForegroundWindow(); return h; }
        delegate bool EachWindow(IntPtr w, IntPtr x);
        [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow each, IntPtr x);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        public static string TitleOf(IntPtr h) { StringBuilder t = new StringBuilder(64); GetWindowText(h, t, 64); return t.ToString(); }
        public static string ClassOf(IntPtr h) { StringBuilder t = new StringBuilder(64); GetClassName(h, t, 64); return t.ToString(); }
        public static IntPtr Front() { return GetForegroundWindow(); }
        public static Rectangle RectOf(IntPtr h) { RECT r; return h != IntPtr.Zero && GetWindowRect(h, out r) ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty; }
        static readonly uint OwnId = GetCurrentProcessId();
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        public static bool IsOurs(IntPtr h) { uint p; if (h == IntPtr.Zero) return false; GetWindowThreadProcessId(h, out p); return p == OwnId; }
        /// <summary>The desktop or the taskbar: nothing special is in front.</summary>
        public static bool IsDesktop(IntPtr h) { string c = ClassOf(h); return h == IntPtr.Zero || c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd"; }
        public static Point Mouse() { POINT p; return GetCursorPos(out p) ? new Point(p.X, p.Y) : new Point(int.MinValue / 2, int.MinValue / 2); }
        public static bool MouseOnOurs() { POINT p; return GetCursorPos(out p) && IsOurs(WindowFromPoint(p)); }

        // ---- clipboard -------------------------------------------------------------------------------------------
        /// <summary>Windows counts how often something was put on the clipboard. Asking for that number doesn't look at what is on it.</summary>
        [DllImport("user32.dll", EntryPoint = "GetClipboardSequenceNumber")] public static extern uint ClipboardNumber();
        [DllImport("user32.dll", SetLastError = true)] static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern bool EmptyClipboard();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetClipboardData(uint format, IntPtr data);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags, UIntPtr size);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr m);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr m);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr m);
        [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr m);
        const uint UnicodeText = 13;

        /// <summary>The text on the clipboard: "" when there is none, null when another program holds the clipboard right now.</summary>
        public static string ReadClipboard()
        {
            if (!OpenClipboard(IntPtr.Zero)) return null;
            try
            {
                IntPtr m = GetClipboardData(UnicodeText); if (m == IntPtr.Zero) return ""; IntPtr p = GlobalLock(m); if (p == IntPtr.Zero) return "";
                try { string s = Marshal.PtrToStringUni(p, (int)(Math.Min((ulong)GlobalSize(m), 8000000) / 2)); int end = s.IndexOf('\0'); return end < 0 ? s : s.Substring(0, end); } finally { GlobalUnlock(m); }
            }
            finally { CloseClipboard(); }
        }
        public static bool WriteClipboard(IntPtr owner, string text)
        {
            if (!OpenClipboard(owner)) return false;
            try
            {
                EmptyClipboard(); byte[] b = Encoding.Unicode.GetBytes(text + "\0"); IntPtr m = GlobalAlloc(2, new UIntPtr((uint)b.Length)); if (m == IntPtr.Zero) return false; Marshal.Copy(b, 0, GlobalLock(m), b.Length); GlobalUnlock(m);
                if (SetClipboardData(UnicodeText, m) != IntPtr.Zero) return true; GlobalFree(m); return false;      // from here on the text belongs to Windows
            }
            finally { CloseClipboard(); }
        }

        /// <summary>The game's picture area on the desktop, or Empty when the window is gone, minimized or far too small.</summary>
        public static Rectangle AreaOf(IntPtr h)
        {
            RECT r; if (h == IntPtr.Zero || !GetClientRect(h, out r)) return Rectangle.Empty; POINT p = new POINT(0, 0); ClientToScreen(h, ref p); int w = r.Right - r.Left, hh = r.Bottom - r.Top;
            return w < 640 || hh < 400 ? Rectangle.Empty : new Rectangle(p.X, p.Y, w, hh);
        }

        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        /// <summary>Waits until the screen has been drawn anew so many times.</summary>
        public static void NextPictures(int n) { for (int i = 0; i < n; i++) { Stopwatch w = Stopwatch.StartNew(); int no; try { no = DwmFlush(); } catch (EntryPointNotFoundException) { no = 1; } if (no != 0 || w.ElapsedMilliseconds < 2) Thread.Sleep(17); } }
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
        [StructLayout(LayoutKind.Sequential)] struct THROTTLE { public uint Version, Which, On; }
        [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr process, int what, ref THROTTLE t, int size);
        static bool asked;
        /// <summary>A pause of 1 ms takes 15 on Windows, unless a program asks for the fine clock. Only on for as long as one of the game's windows is open. Windows 11 forgets the wish of a program without a visible window, so it is told not to.</summary>
        public static void FineTimer(bool on)
        {
            if (!asked) { asked = true; try { THROTTLE t = new THROTTLE(); t.Version = 1; t.Which = 4; SetProcessInformation(GetCurrentProcess(), 4, ref t, Marshal.SizeOf(typeof(THROTTLE))); } catch (EntryPointNotFoundException) { } }
            if (on) timeBeginPeriod(1); else timeEndPeriod(1);
        }

        // ---- does Windows hide the game's keys from us? ----------------------------------------------------------
        // A program that runs as administrator keeps its key presses to itself: a normal program sees none of them while that one is in
        // front. So we ask Windows whether the game was started that way. That's a question about the program, not a look into it.
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr token, int what, out int value, int size, out int needed);
        const int AccessDenied = 5;

        /// <summary>1 yes, 0 no, -1 unknown.</summary>
        static int Admin(IntPtr process)
        {
            IntPtr t; if (!OpenProcessToken(process, 8, out t)) return Marshal.GetLastWin32Error() == AccessDenied ? 1 : -1;
            try { int v, n; return GetTokenInformation(t, 20, out v, 4, out n) ? (v != 0 ? 1 : 0) : -1; } finally { CloseHandle(t); }
        }
        public static bool WeAreAdmin() { return Admin(GetCurrentProcess()) == 1; }
        public static bool HidesItsKeys(IntPtr window)
        {
            if (WeAreAdmin()) return false; uint pid; GetWindowThreadProcessId(window, out pid); if (pid == 0) return false;
            IntPtr p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return Marshal.GetLastWin32Error() == AccessDenied; try { return Admin(p) == 1; } finally { CloseHandle(p); }
        }

        public static void SetClickThrough(IntPtr h, bool on)
        {
            int s = GetWindowLong(h, GWL_EXSTYLE);
            SetWindowLong(h, GWL_EXSTYLE, on ? s | WS_EX_TRANSPARENT : s & ~WS_EX_TRANSPARENT);
        }

        /// <summary>Games in windowed fullscreen like to jump in front. Then the overlay goes back on top, without taking focus. Only then: two overlays that both want to be the first would blink.</summary>
        public static void KeepOnTop(IntPtr h)
        {
            bool under = (GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0; IntPtr w = h; for (int i = 0; i < 300 && !under && (w = GetWindow(w, 3)) != IntPtr.Zero; i++) if (IsWindowVisible(w) && IsGame(w)) under = true;
            if (under) SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
        }
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint which);

        /// <summary>Shows or hides a window without ever giving it the keyboard. The overlay comes up in the middle of a fight, and the game must keep the keys.</summary>
        public static void ShowQuietly(IntPtr h, bool on) { SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | (on ? 0x40u : 0x80u)); }

        /// <summary>Show a picture with see-through pixels as the window's contents.</summary>
        public static void Present(IntPtr h, Bitmap bmp, Point at, byte alpha)
        {
            IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen), hb = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hb = bmp.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(mem, hb);
                SIZE size = new SIZE(bmp.Width, bmp.Height);
                POINT src = new POINT(0, 0), pos = new POINT(at.X, at.Y);
                BLENDFUNCTION b = new BLENDFUNCTION();
                b.Alpha = alpha; b.Format = 1;
                UpdateLayeredWindow(h, screen, ref pos, ref size, mem, ref src, 0, ref b, 2);
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(mem, old);
                if (hb != IntPtr.Zero) DeleteObject(hb);
                DeleteDC(mem);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }

    /// <summary>
    /// Memory for one picture as large as the game. Made with the plainest call there is: the way through System.Drawing copies everything two times more, and the game takes a closed window away in its
    /// next frame. Magenta, a colour the game never has, means that nobody has seen what is there: outside the part that was taken, and where one of our own windows lay over it. A pop-up must not look like an empty slot.
    /// </summary>
    sealed class Film : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct INFO { public int Size, W, H; public short Planes, Bits; public int Packed, Bytes, X, Y, Used, Important, None; }
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref INFO info, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr CreateSolidBrush(int colour);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int how);
        [DllImport("gdi32.dll")] static extern int ExcludeClipRect(IntPtr dc, int l, int t, int r, int b);
        [DllImport("gdi32.dll")] static extern int SelectClipRgn(IntPtr dc, IntPtr region);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("user32.dll")] static extern int FillRect(IntPtr dc, ref Native.RECT r, IntPtr brush);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);

        public readonly int W, H; IntPtr dc, map, old, bits; Rectangle game, got; Rectangle[] over;      // got: the part that was taken last. over: where our own windows were just then
        public Film(int w, int h)
        {
            W = w; H = h; INFO i = new INFO(); i.Size = 40; i.W = w; i.H = -h; i.Planes = 1; i.Bits = 32; dc = CreateCompatibleDC(IntPtr.Zero); map = CreateDIBSection(dc, ref i, 0, out bits, IntPtr.Zero, 0); if (map == IntPtr.Zero) { Dispose(); throw new OutOfMemoryException("no memory for a picture of " + w + "x" + h); } old = SelectObject(dc, map);
        }
        /// <summary>Copies a part of the game from the screen, once. at: where the game is. own: our own windows. False when Windows doesn't give it. Here only the copy counts, Ready does the rest.</summary>
        public bool Take(Rectangle at, Rectangle part, params IntPtr[] own)
        {
            game = at; got = part; over = new Rectangle[own.Length * 2]; Where(own, 0); IntPtr screen = GetDC(IntPtr.Zero); try { return BitBlt(dc, part.X, part.Y, part.Width, part.Height, screen, at.X + part.X, at.Y + part.Y, 0xCC0020); } finally { ReleaseDC(IntPtr.Zero, screen); GdiFlush(); Where(own, own.Length); }      // asked before and after: one may have moved meanwhile
        }
        void Where(IntPtr[] own, int from) { for (int i = 0; i < own.Length; i++) if (IsWindowVisible(own[i])) over[from + i] = Native.RectOf(own[i]); }
        /// <summary>Later, in the background: paints over what nobody has seen, in all places that are ever read. An older picture may still stand there. Returns the same memory as a picture, good until the next Take or Dispose.</summary>
        public Bitmap Ready(params Rectangle[] read)
        {
            IntPtr unseen = CreateSolidBrush(0xFF00FF); try { ExcludeClipRect(dc, got.Left, got.Top, got.Right, got.Bottom); foreach (Rectangle r in read) Hide(r, unseen); SelectClipRgn(dc, IntPtr.Zero); foreach (Rectangle r in over) if (!r.IsEmpty) Hide(new Rectangle(r.X - game.X, r.Y - game.Y, r.Width, r.Height), unseen); } finally { DeleteObject(unseen); }
            GdiFlush(); return new Bitmap(W, H, W * 4, PixelFormat.Format32bppRgb, bits);
        }
        void Hide(Rectangle r, IntPtr unseen) { Native.RECT q = new Native.RECT(); q.Left = r.Left; q.Top = r.Top; q.Right = r.Right; q.Bottom = r.Bottom; FillRect(dc, ref q, unseen); }
        public void Dispose() { if (old != IntPtr.Zero) SelectObject(dc, old); if (map != IntPtr.Zero) DeleteObject(map); if (dc != IntPtr.Zero) DeleteDC(dc); old = map = dc = bits = IntPtr.Zero; }
    }
}
