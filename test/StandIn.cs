using System; using System.Drawing; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;
// Stand-in for the game's window: has the keyboard, writes down every key and every change of focus it gets, and puts the text of a file on the clipboard after Ctrl+C, as the game does with the item under the mouse.
// One pixel lower than the screen: Linux puts a real full-screen window above everything, Windows does not.
// standin.exe WIDTH HEIGHT NOTES.txt [ITEM.txt] [TITLE] [INVENTORY.png] [SKILLS.png] [CHARACTER.png]      F12 closes it, F11 minimises it, I opens and closes the inventory (the right half of that picture of the game), G the skills and C the character (the left half)
class StandIn : Form
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware(); readonly StreamWriter notes; readonly string item; readonly Bitmap bag, skills, sheet; bool bagOpen, skillsOpen, sheetOpen; int copies;
    void Note(string s) { notes.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff ") + s); }
    StandIn(string[] a)
    {
        notes = new StreamWriter(a[2], true); notes.AutoFlush = true; item = a.Length > 3 ? a[3] : ""; Text = a.Length > 4 ? a[4] : "Path of Exile 2"; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Location = new Point(0, 0); ClientSize = new Size(int.Parse(a[0]), int.Parse(a[1]) - 1); BackColor = Color.FromArgb(38, 44, 36); KeyPreview = true; DoubleBuffered = true;
        bag = Half(a, 5, true); skills = Half(a, 6, false); sheet = Half(a, 7, false);
        Activated += delegate { Note("has the keyboard"); }; Deactivate += delegate { Note("LOST the keyboard"); }; MouseDown += delegate(object o, MouseEventArgs e) { Note("click " + e.X + "," + e.Y); };
        KeyDown += delegate(object o, KeyEventArgs e)
        {
            Note("key " + e.KeyData); if (e.KeyCode == Keys.F12) Close(); if (e.KeyCode == Keys.F11) WindowState = FormWindowState.Minimized; if (e.KeyData == Keys.I && bag != null) { bagOpen = !bagOpen; Refresh(); Note(bagOpen ? "inventory open" : "inventory closed"); } if (e.KeyData == Keys.G && skills != null) { skillsOpen = !skillsOpen; Refresh(); Note(skillsOpen ? "skills open" : "skills closed"); } if (e.KeyData == Keys.C && sheet != null) { sheetOpen = !sheetOpen; Refresh(); Note(sheetOpen ? "character open" : "character closed"); } if (e.KeyCode == Keys.Escape) { bagOpen = skillsOpen = sheetOpen = false; Refresh(); }
            if (e.Control && e.KeyCode == Keys.C && File.Exists(item)) { try { Clipboard.SetDataObject(File.ReadAllText(item, Encoding.UTF8), true, 5, 20); Note("copied " + ++copies); } catch (ExternalException x) { Note("clipboard busy " + x.Message); } }
        };
    }
    /// <summary>One half of a picture of the game, as high as the screen.</summary>
    Bitmap Half(string[] a, int n, bool right)
    {
        if (a.Length <= n || !File.Exists(a[n])) return null; int h = int.Parse(a[1]); using (Bitmap p = new Bitmap(a[n])) { int w = p.Width * h / p.Height; Bitmap b = new Bitmap(w / 2, h); using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(p, right ? w / 2 - w : 0, 0, w, h); } return b; }
    }
    protected override void OnPaint(PaintEventArgs e) { if (skillsOpen) e.Graphics.DrawImageUnscaled(skills, 0, 0); if (sheetOpen) e.Graphics.DrawImageUnscaled(sheet, 0, 0); if (bagOpen) e.Graphics.DrawImageUnscaled(bag, ClientSize.Width - bag.Width, 0); }
    [STAThread] static void Main(string[] a) { SetProcessDPIAware(); Application.Run(new StandIn(a)); }
}
