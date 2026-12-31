using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BuildGuide
{
    /// <summary>
    /// A see-through window that draws itself and never takes the keyboard from the game. The overlay and the pop-ups are both of this kind,
    /// so colours, fonts, buttons and mouse work the same in both.
    /// </summary>
    abstract class Glass : Form
    {
        // ---- look -----------------------------------------------------------------------------------------------
        public static readonly Color Surface = Hex(0x15120F), Raised = Hex(0x2A241E), Bright = Hex(0x3F372E), Line = Hex(0x3D352C), Ink = Hex(0xF1EBE0), Ink2 = Hex(0xB9AE9D), Ink3 = Hex(0x93887A);
        public static readonly Color Gold = Hex(0xF3BF57), Green = Hex(0x8FC47C), Orange = Hex(0xF58A3C), Red = Hex(0xE5484D);      // do now, done, careful. Always together with the word
        public static Color Hex(int v) { return Color.FromArgb(255, v >> 16 & 255, v >> 8 & 255, v & 255); }
        public static Color ToneColor(Tone t) { return t == Tone.Step ? Gold : t == Tone.Warning ? Orange : t == Tone.Good ? Green : Ink; }

        protected sealed class Zone { public RectangleF At; public string Name = "", Tip; public Action Do; public Action<Point, bool> Drag; public Action<int, Point> Wheel; }      // Drag: way of the mouse since the press, and whether it was let go
        sealed class Face { public Font Font; public readonly Dictionary<string, float> Wide = new Dictionary<string, float>(); public readonly Dictionary<string, string[]> Broken = new Dictionary<string, string[]>(); }

        protected readonly IHost host; protected readonly Settings set;
        protected readonly List<Zone> zones = new List<Zone>(); protected string hover = ""; protected Point mouse;
        protected Graphics g; protected bool paint; protected float u = 1;             // u: pixels per unit. One unit is one pixel on a screen 1080 high at size 1
        readonly Dictionary<int, Face> faces = new Dictionary<int, Face>(); readonly Dictionary<int, SolidBrush> brushes = new Dictionary<int, SolidBrush>(); readonly Graphics ruler;
        Canvas canvas; int[] blank; string blankFor; ulong sum, shown; protected RectangleF view = RectangleF.Empty; bool failed;      // view: the part a scrolling list may draw into

        protected Glass(IHost host, string title)
        {
            this.host = host; set = host.Set; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Text = title; AutoScaleMode = AutoScaleMode.None;
            ruler = Graphics.FromImage(new Bitmap(4, 4, PixelFormat.Format32bppPArgb)); ruler.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }
        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST; return c; } }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } base.WndProc(ref m); }   // a click never takes the keyboard from the game
        protected override void OnPaint(PaintEventArgs e) { }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        /// <summary>On screen or not. Not done with the form's own Show(): for a window that stays on top, that one also moves the keyboard to it.</summary>
        public bool Up { get; protected set; }

        // ---- one picture ----------------------------------------------------------------------------------------
        /// <summary>Lays everything out from top to bottom and returns the height in pixels. Runs twice: once to measure, once to paint.</summary>
        protected abstract float Compose();
        protected virtual void Gather() { }                          // looks up what is to be shown, once per picture, so both runs draw the same
        protected abstract float Broad { get; }                      // width in units
        protected abstract Point Spot(int w, int h);                 // where the window belongs
        protected abstract Rectangle Home { get; }                   // the screen it is on
        protected virtual bool Fixed { get { return set.Locked; } }  // clicks go to the game
        protected virtual bool Quiet { get { return Fixed; } }  // thinner frame

        protected bool Draw()
        {
            if (!IsHandleCreated || !Up) return false;
            try { return Picture(); } catch (Exception e) { if (!failed) Program.Log(e); failed = true; return false; } finally { g = null; }      // one picture that can't be drawn must not stop the program
        }
        bool Picture()
        {
            float n = Settings.Between(Home.Height / 1080f, 0.8f, 3f) * set.Size; if (Math.Abs(n - u) > 0.0005f || faces.Count == 0) { u = n; foreach (Face f in faces.Values) f.Font.Dispose(); faces.Clear(); }
            long began = System.Diagnostics.Stopwatch.GetTimestamp(); Gather(); int w = (int)Math.Ceiling(Broad * u); g = ruler; paint = false; zones.Clear(); sum = 17; int h = (int)Math.Ceiling(Compose());
            Mix(w); Mix(h); Mix(set.Solid); Mix(Quiet ? 1 : 2); Point at = Spot(w, h);
            if (sum == shown && canvas != null) { if (at != Location) Location = at; return false; }
            if (canvas == null || canvas.Width != w || canvas.Height != h) { if (canvas != null) canvas.Dispose(); canvas = new Canvas(w, h); blank = null; }
            using (Graphics q = Graphics.FromImage(canvas.Picture))
            {
                g = q; q.SmoothingMode = SmoothingMode.AntiAlias; q.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.PixelOffsetMode = PixelOffsetMode.HighQuality;
                Ground(w, h); paint = true; zones.Clear(); Compose();
            }
            shown = sum; Rectangle to = new Rectangle(at, new Size(w, h)); if (Bounds != to) Bounds = to; canvas.Show(Handle, at, 255); Speed.Add(Speed.Draw, Speed.Since(began)); return true;
        }
        /// <summary>The empty window. Painted once for each size, then only copied.</summary>
        void Ground(int w, int h)
        {
            string k = set.Solid + " " + Quiet; if (blank != null && blankFor == k) { Marshal.Copy(blank, 0, canvas.Bits, blank.Length); return; } g.Clear(Color.Transparent);
            using (GraphicsPath p = Rounded(0.5f, 0.5f, w - 1, h - 1, 6 * u)) { g.FillPath(Brush(Color.FromArgb((int)(255 * set.Solid), Surface)), p); using (Pen l = new Pen(Color.FromArgb(Quiet ? 60 : 255, Line), 1)) g.DrawPath(l, p); }
            g.Flush(FlushIntention.Sync); blankFor = k; blank = new int[w * h]; Marshal.Copy(canvas.Bits, blank, 0, blank.Length);
        }
        /// <summary>The same picture again, only fainter.</summary>
        protected void Fade(byte alpha) { if (canvas != null && IsHandleCreated) canvas.Show(Handle, Location, alpha); }
        protected void Forget() { shown = 0; }

        /// <summary>Moved back onto the nearest screen as a whole, so the window can't get lost.</summary>
        protected static Point Inside(Rectangle s, int x, int y, int w, int h) { return new Point(Math.Max(s.Left, Math.Min(x, s.Right - w)), Math.Max(s.Top, Math.Min(y, s.Bottom - h))); }

        // what is drawn, added up to one number. Only while measuring
        protected void Mix(double v) { Mix(BitConverter.DoubleToInt64Bits(v)); }
        protected void Mix(long v) { if (!paint) sum = (sum ^ (ulong)v) * 1099511628211UL + 0x9E3779B97F4A7C15UL; }
        protected void Mix(string s) { if (paint || s == null) return; for (int i = 0; i < s.Length; i++) sum = (sum ^ s[i]) * 1099511628211UL; Mix(s.Length); }
        void Mix(Color c, float a, float b, float w, float h) { if (paint) return; Mix((long)c.ToArgb()); Mix((long)(a * 8)); Mix((long)(b * 8)); Mix((long)(w * 8)); Mix((long)(h * 8)); }

        // ---- mouse ----------------------------------------------------------------------------------------------
        Zone pressed; Point pressAt, formAt; bool moving; protected bool Pulling { get { return moving; } }
        protected Zone At(Point p) { for (int i = zones.Count - 1; i >= 0; i--) if (zones[i].At.Contains(p)) return zones[i]; return null; }
        protected abstract void Look();                              // the mouse is somewhere else now
        protected abstract void Dropped();                           // the window was dragged to a new place
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; pressed = At(e.Location); pressAt = Cursor.Position; formAt = Location; moving = false; Capture = true; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point c = Cursor.Position, way = new Point(c.X - pressAt.X, c.Y - pressAt.Y);
            if ((e.Button & MouseButtons.Left) != 0 && Capture)
            {
                if (!moving && Math.Abs(way.X) + Math.Abs(way.Y) > 5 && (!set.Locked || pressed != null && pressed.Drag != null)) moving = true; if (!moving) return;
                if (pressed != null && pressed.Drag != null) pressed.Drag(way, false); else Location = new Point(formAt.X + way.X, formAt.Y + way.Y); return;
            }
            mouse = e.Location; Zone z = At(e.Location); string n = z == null ? " " : z.Name; Cursor = z == null ? Cursors.SizeAll : z.Name == "grip" ? Cursors.SizeNWSE : z.Do != null ? Cursors.Hand : z.Drag != null ? Cursors.Default : Cursors.SizeAll;
            if (n != hover || z != null && z.Tip == "follow") { hover = n; Look(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            Capture = false; if (e.Button != MouseButtons.Left) return; Zone was = pressed; pressed = null;
            if (moving) { moving = false; Point c = Cursor.Position; if (was != null && was.Drag != null) was.Drag(new Point(c.X - pressAt.X, c.Y - pressAt.Y), true); else Dropped(); return; }
            Zone z = At(e.Location); if (z != null && was != null && z.Name == was.Name && z.Do != null) { long began = System.Diagnostics.Stopwatch.GetTimestamp(); z.Do(); Speed.Add(Speed.Click, Speed.Since(began)); }
        }
        protected override void OnMouseLeave(EventArgs e) { if (hover != "" && !Capture) { hover = ""; Look(); } }
        protected override void OnMouseWheel(MouseEventArgs e) { for (int i = zones.Count - 1; i >= 0; i--) if (zones[i].Wheel != null && zones[i].At.Contains(e.Location)) { zones[i].Wheel(e.Delta, e.Location); return; } }

        protected Zone Add(string name, RectangleF at, Action act)
        {
            Zone z = new Zone(); z.Name = name; z.At = view.IsEmpty ? at : RectangleF.Intersect(at, view); z.Do = act; if (z.At.Width > 0 && z.At.Height > 0) zones.Add(z); return z;
        }

        // ---- a picture that is part of the program -----------------------------------------------------------------
        Bitmap still; string stillFor = "";
        /// <summary>data/NAME.gz holds a picture (jpg). It is drawn w pixels wide with a thin frame. Returns the y below it.</summary>
        protected float Photo(string name, float x, float y, float w)
        {
            int wide = (int)Math.Round(w); string k = name + wide;
            if (stillFor != k) using (System.IO.Stream s = Game.Raw(name)) using (Bitmap b = new Bitmap(s))
            {
                if (still != null) still.Dispose(); still = new Bitmap(wide, (int)Math.Round((double)wide * b.Height / b.Width), PixelFormat.Format32bppPArgb); stillFor = k;
                using (Graphics q = Graphics.FromImage(still)) using (ImageAttributes edge = new ImageAttributes()) { edge.SetWrapMode(WrapMode.TileFlipXY); q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.PixelOffsetMode = PixelOffsetMode.HighQuality; q.DrawImage(b, new Rectangle(0, 0, still.Width, still.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, edge); }
            }
            int px = (int)Math.Round(x), py = (int)Math.Round(y); Mix(k); Mix(px); Mix(py); if (paint) { g.DrawImageUnscaled(still, px, py); using (Pen l = new Pen(Line, Math.Max(1, u))) g.DrawRectangle(l, px, py, still.Width, still.Height); } return y + still.Height;
        }

        // ---- text -----------------------------------------------------------------------------------------------
        Face F(float size, bool strong)
        {
            int k = (int)(size * 20) * 2 + (strong ? 1 : 0); Face f; if (faces.TryGetValue(k, out f)) return f;
            f = new Face(); f.Font = new Font(strong ? "Segoe UI Semibold" : "Segoe UI", size * u, FontStyle.Regular, GraphicsUnit.Pixel); faces[k] = f; return f;
        }
        protected SolidBrush Brush(Color c) { SolidBrush b; if (!brushes.TryGetValue(c.ToArgb(), out b)) brushes[c.ToArgb()] = b = new SolidBrush(c); return b; }
        protected float Measure(string s, float size, bool strong)
        {
            if (s.Length == 0) return 0; Face f = F(size, strong); float w; if (f.Wide.TryGetValue(s, out w)) return w;
            if (f.Wide.Count > 3000) f.Wide.Clear(); return f.Wide[s] = ruler.MeasureString(s, f.Font, 100000, StringFormat.GenericTypographic).Width;
        }
        bool Hidden(float y, float h) { return !view.IsEmpty && (y > view.Bottom || y + h < view.Top); }
        protected void Put(string s, float size, bool strong, Color c, float x, float y)
        {
            if (s.Length == 0 || Hidden(y, size * 1.4f * u)) return; if (!paint) { Mix(s); Mix(c, x, y, size, strong ? 1 : 0); return; }
            g.DrawString(s, F(size, strong).Font, Brush(c), x, y, StringFormat.GenericTypographic);
        }
        protected float PutRight(string s, float size, bool strong, Color c, float right, float y) { float x = right - Measure(s, size, strong); Put(s, size, strong, c, x, y); return x; }
        protected void PutMid(string s, float size, bool strong, Color c, float mid, float y) { Put(s, size, strong, c, mid - Measure(s, size, strong) / 2, y); }
        /// <summary>Shortened with "…" when there is no room.</summary>
        protected string Fit(string s, float size, bool strong, float room) { return Break(s, size, strong, room, 1)[0]; }
        /// <summary>The text in lines that fit, at most max of them. What doesn't fit any more ends with "…".</summary>
        protected string[] Break(string s, float size, bool strong, float room, int max)
        {
            Face f = F(size, strong); string k = (int)room + " " + max + " " + s; string[] r; if (f.Broken.TryGetValue(k, out r)) return r;
            List<List<string>> rows = new List<List<string>>(); List<string> row = new List<string>(), l = new List<string>(); bool cut = false;
            foreach (string p in Pieces(s)) { if (row.Count == 0 || Span(f, string.Join(" ", row.ToArray()) + " " + p) <= room) { row.Add(p); continue; } if (rows.Count == max - 1) { row.Add(p); cut = true; break; } rows.Add(row); row = new List<string>(); row.Add(p); }
            if (!cut && rows.Count > 0 && row.Count == 1) { List<string> up = rows[rows.Count - 1]; string w = up[up.Count - 1]; if (up.Count > 2 && Span(f, w + " " + row[0]) <= room) { up.RemoveAt(up.Count - 1); row.Insert(0, w); } }      // no lone last word
            rows.Add(row); foreach (List<string> x in rows) l.Add(string.Join(" ", x.ToArray()));
            for (int i = 0; i < l.Count; i++) { bool end = cut && i == l.Count - 1; string t = l[i]; if (Span(f, t + (end ? "…" : "")) <= room) { l[i] = end ? t + "…" : t; continue; } while (t.Length > 1 && Span(f, t + "…") > room) t = t.Substring(0, t.Length - 1); l[i] = t.TrimEnd(' ', ',', '.', ':') + "…"; }
            if (f.Broken.Count > 2000) f.Broken.Clear(); return f.Broken[k] = l.ToArray();
        }
        /// <summary>The words of a sentence. A short number stays with the word before it: "level 7" and "Rage III" are never torn apart.</summary>
        protected static List<string> Pieces(string s)
        {
            List<string> l = new List<string>(); foreach (string w in s.Split(' ')) if (l.Count > 0 && l[l.Count - 1].Length < 12 && (w.Length > 0 && w.Length < 5 && char.IsDigit(w[0]) || w.Trim(',', '.', ')') == "II" || w.Trim(',', '.', ')') == "III")) l[l.Count - 1] += " " + w; else l.Add(w); return l;
        }
        float Span(Face f, string s) { return ruler.MeasureString(s, f.Font, 100000, StringFormat.GenericTypographic).Width; }
        /// <summary>Text over several lines. Returns the y below it.</summary>
        protected float Words(string s, float size, bool strong, Color c, float x, float y, float room, int max)
        {
            if (string.IsNullOrEmpty(s)) return y; foreach (string line in Break(s, size, strong, room, max)) { Put(line, size, strong, c, x, y); y += Tall(size); } return y;
        }
        protected float Tall(float size) { return (float)Math.Round(size * 1.34f * u); }

        // ---- shapes ---------------------------------------------------------------------------------------------
        protected void Rule(float x, float y, float w) { if (Hidden(y, 2)) return; Mix(Line, x, y, w, 1); if (paint) using (Pen p = new Pen(Line, 1)) g.DrawLine(p, x, (float)Math.Round(y) + 0.5f, x + w, (float)Math.Round(y) + 0.5f); }
        protected void Fill(Color c, float x, float y, float w, float h, float r) { if (w <= 0 || Hidden(y, h)) return; Mix(c, x, y, w, h); if (paint) using (GraphicsPath p = Rounded(x, y, w, h, r)) g.FillPath(Brush(c), p); }
        protected void Dot(Color c, float x, float y, float d) { if (Hidden(y, d)) return; if (d < 16) { d = (float)Math.Round(d); x = (float)Math.Round(x); y = (float)Math.Round(y); } Mix(c, x, y, d, -1); if (paint) g.FillEllipse(Brush(c), x, y, d, d); }
        protected void Tick(Color c, float x, float y, float s)
        {
            if (Hidden(y, s)) return; Mix(c, x, y, s, -2); if (!paint) return;
            using (Pen p = new Pen(c, s * 0.17f)) { p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; g.DrawLines(p, new PointF[] { new PointF(x + s * 0.12f, y + s * 0.55f), new PointF(x + s * 0.4f, y + s * 0.82f), new PointF(x + s * 0.9f, y + s * 0.2f) }); }
        }
        protected static GraphicsPath Rounded(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath(); r = Math.Min(r, Math.Min(w, h) / 2); float d = r * 2; if (d < 0.5f) { p.AddRectangle(new RectangleF(x, y, Math.Max(w, 0.1f), Math.Max(h, 0.1f))); return p; }
            p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure(); return p;
        }

        // ---- buttons --------------------------------------------------------------------------------------------
        public const float ButtonTall = 28;
        /// <summary>A word on a raised plate. Returns the x right of it, with the usual gap.</summary>
        protected float Button(string name, string text, float x, float y, Action act) { return Button(name, text, x, y, Measure(text, 13.5f, true) + 26 * u, act); }
        protected float Button(string name, string text, float x, float y, float w, Action act)
        {
            float h = ButtonTall * u; Add(name, new RectangleF(x, y, w, h), act); Fill(hover == name ? Bright : Raised, x, y, w, h, 4 * u); PutMid(text, 13.5f, true, Ink, x + w / 2, y + 4.6f * u); return x + w + 7 * u;
        }
        /// <summary>The same, but its right edge is given. Returns the x left of it.</summary>
        protected float ButtonRight(string name, string text, float right, float y, Action act) { float w = Measure(text, 13.5f, true) + 26 * u; Button(name, text, right - w, y, w, act); return right - w - 7 * u; }
    }

    /// <summary>A picture in memory that Windows can show as a window without copying it first.</summary>
    sealed class Canvas : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Head { public int Size, Wide, Tall; public short Planes, Bits; public int Packed, Bytes, X, Y, Used, Key; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Head head, uint use, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr screen, ref Point at, ref Size size, IntPtr from, ref Point fromAt, int key, ref Blend blend, int flags);
        public readonly int Width, Height; public readonly IntPtr Bits; public readonly Bitmap Picture; readonly IntPtr dc, dib, old;

        public Canvas(int w, int h)
        {
            Width = w; Height = h; Head d = new Head(); d.Size = 40; d.Wide = w; d.Tall = -h; d.Planes = 1; d.Bits = 32; dc = CreateCompatibleDC(IntPtr.Zero); dib = CreateDIBSection(dc, ref d, 0, out Bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) { DeleteDC(dc); throw new OutOfMemoryException("No room for a picture of " + w + " x " + h); } old = SelectObject(dc, dib); Picture = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, Bits);
        }
        public void Show(IntPtr window, Point at, byte alpha) { Size size = new Size(Width, Height); Point from = Point.Empty; Blend b = new Blend(); b.Alpha = alpha; b.Format = 1; UpdateLayeredWindow(window, IntPtr.Zero, ref at, ref size, dc, ref from, 0, ref b, 2); }
        public void Dispose() { Picture.Dispose(); SelectObject(dc, old); DeleteObject(dib); DeleteDC(dc); }
    }
}
