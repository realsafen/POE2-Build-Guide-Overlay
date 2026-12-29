using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
// Stand-in for the game: a picture with the game's title, one pixel lower than the screen (Linux puts a real full-screen window above everything, Windows doesn't). Writes down when it gets or loses the keyboard, and every key, click and wheel turn.
//   standgame.exe <picture.png> <width> <height> <notes.txt>
sealed class StandGame : Form
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    readonly Bitmap back; readonly string notes;
    void Note(string t) { File.AppendAllText(notes, DateTime.Now.ToString("HH:mm:ss.fff ") + t + "\n"); }
    StandGame(string pic, int w, int h, string file)
    {
        notes = file; Text = "Path of Exile 2"; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Location = Point.Empty; ClientSize = new Size(w, h - 1); KeyPreview = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true); back = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        using (Bitmap b = new Bitmap(pic)) using (Graphics g = Graphics.FromImage(back)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; float k = Math.Max(w / (float)b.Width, h / (float)b.Height); g.DrawImage(b, (w - b.Width * k) / 2, (h - b.Height * k) / 2, b.Width * k, b.Height * k); }
        Activated += delegate { Note("has the keyboard"); }; Deactivate += delegate { Note("LOST the keyboard"); }; KeyDown += delegate(object o, KeyEventArgs e) { Note("key " + e.KeyCode); if (e.KeyCode == Keys.F12) Close(); }; MouseDown += delegate(object o, MouseEventArgs e) { Note("click " + e.X + "," + e.Y); }; MouseWheel += delegate(object o, MouseEventArgs e) { Note("wheel " + e.Delta); };
    }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.DrawImageUnscaled(back, 0, 0); }
    [STAThread] static void Main(string[] a) { SetProcessDPIAware(); Application.Run(new StandGame(a[0], int.Parse(a[1]), int.Parse(a[2]), a[3])); }
}
