using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace BuildGuide
{
    /// <summary>"Report a problem": he types what is wrong and presses Submit, nothing else is needed. Takes the keyboard, so it only ever opens by his click.</summary>
    sealed class ReportWindow : Form
    {
        static readonly Color Field = Color.FromArgb(0x2A, 0x2E, 0x3A); const int W = 520, L = 22;
        readonly float k; readonly TextBox text; readonly CheckBox with; readonly Label wrong, drag; readonly PictureBox view; readonly Button send, no; readonly LinkLabel see; readonly Bitmap game; readonly Report.Draft draft; Point from; Rectangle pull; bool covered; Form all;
        /// <summary>The draft is complete now.</summary>
        public event Action<Report.Draft> Submitted;

        /// <summary>age: how old the last picture of the game is, in words. It is only offered, never ticked from the start.</summary>
        public ReportWindow(Report.Draft d, byte[] picture, string age, float size)
        {
            draft = d; Text = "Build Guide"; BackColor = Glass.Surface; ForeColor = Glass.Ink; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; TopMost = true; k = size; Font = new Font("Segoe UI", 15 * k, FontStyle.Regular, GraphicsUnit.Pixel);
            Words(d.Crash ? "It crashed last time" : "Report a problem", 19, true, Glass.Ink, L, 16, W - 2 * L, 28); Words(d.Crash ? "What were you doing? The error goes along by itself." : "What is wrong? The rest we need goes along by itself.", 13.5f, false, Glass.Ink2, L, 46, W - 2 * L, 22);
            text = new TextBox(); text.Multiline = true; text.AcceptsReturn = true; text.ScrollBars = ScrollBars.Vertical; text.BorderStyle = BorderStyle.FixedSingle; text.BackColor = Field; text.ForeColor = Glass.Ink; text.MaxLength = 3000; text.AccessibleName = "What is wrong"; text.SetBounds(P(L), P(76), P(W - 2 * L), P(118)); Controls.Add(text); int y = 204;
            if (picture != null) using (MemoryStream m = new MemoryStream(picture)) using (Image i = Image.FromStream(m)) game = new Bitmap(i);
            with = new CheckBox(); with.Text = "Add the last picture of the game (" + age + ")"; with.UseMnemonic = false; with.SetBounds(P(L), P(y), P(W - 2 * L), P(26)); with.Visible = game != null; Controls.Add(with); with.CheckedChanged += delegate { Arrange(); };
            drag = Words("Chat or names may be on it. Drag over them to cover them.", 13, false, Glass.Ink2, L, y + 28, W - 2 * L, 20); view = new PictureBox(); view.BackColor = Field; view.Cursor = Cursors.Cross; view.SizeMode = PictureBoxSizeMode.StretchImage; Controls.Add(view); if (game != null) { int w = W - 2 * L, h = Math.Min(300, w * game.Height / game.Width); w = h * game.Width / game.Height; view.SetBounds(P(L), P(y + 52), P(w), P(h)); view.Image = game; }
            view.MouseDown += delegate(object o, MouseEventArgs e) { from = e.Location; pull = Rectangle.Empty; }; view.MouseMove += delegate(object o, MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; pull = Rectangle.FromLTRB(Math.Min(from.X, e.X), Math.Min(from.Y, e.Y), Math.Max(from.X, e.X), Math.Max(from.Y, e.Y)); view.Invalidate(); };
            view.Paint += delegate(object o, PaintEventArgs e) { if (!pull.IsEmpty) e.Graphics.FillRectangle(Brushes.Black, pull); }; view.MouseUp += delegate { if (pull.IsEmpty) return; float s = (float)game.Width / view.Width; using (Graphics g = Graphics.FromImage(game)) g.FillRectangle(Brushes.Black, pull.X * s - 1, pull.Y * s - 1, pull.Width * s + 2, pull.Height * s + 2); covered = true; pull = Rectangle.Empty; view.Invalidate(); };
            see = new LinkLabel(); see.Text = "See what is sent"; see.LinkColor = see.ActiveLinkColor = Glass.Ink2; see.Font = new Font("Segoe UI", 13.5f * k, FontStyle.Regular, GraphicsUnit.Pixel); see.AutoSize = true; Controls.Add(see); see.LinkClicked += delegate { Everything(); };
            wrong = Words("", 13.5f, false, Glass.Orange, L, 0, 250, 20); send = Butt("Submit", true); no = Butt("Cancel", false); send.Click += delegate { Take(); }; no.Click += delegate { Close(); }; CancelButton = no; Arrange(); original = picture; Shown += delegate { Activate(); text.Focus(); };
        }
        readonly byte[] original;
        int P(float v) { return (int)Math.Round(v * k); }
        Label Words(string t, float size, bool strong, Color c, int x, int y, int w, int h) { Label l = new Label(); l.Text = t; l.UseMnemonic = false; l.Font = new Font(strong ? "Segoe UI Semibold" : "Segoe UI", size * k, FontStyle.Regular, GraphicsUnit.Pixel); l.ForeColor = c; l.SetBounds(P(x) - 3, P(y), P(w) + 6, P(h)); Controls.Add(l); return l; }
        Button Butt(string t, bool main) { Button b = new Button(); b.Text = t; b.FlatStyle = FlatStyle.Flat; b.BackColor = main ? Glass.Gold : Glass.Raised; b.ForeColor = main ? Glass.OnGold : Glass.Ink; b.FlatAppearance.BorderColor = main ? Glass.Gold : Glass.Line; b.UseVisualStyleBackColor = false; Controls.Add(b); return b; }
        void Arrange()
        {
            bool on = with.Checked && game != null; drag.Visible = view.Visible = on; int y = on ? view.Bottom + P(12) : game != null ? P(238) : P(206); see.Location = new Point(P(L) - 3, y + P(8)); wrong.Location = new Point(P(L) - 3, y + P(30)); send.SetBounds(P(W - L - 104), y, P(104), P(36)); no.SetBounds(P(W - L - 218), y, P(104), P(36)); ClientSize = new Size(P(W), y + P(56)); if (Visible) { Rectangle r = Screen.FromControl(this).WorkingArea; if (Bottom > r.Bottom) Top = Math.Max(r.Top, r.Bottom - Height); }
        }
        void Take()
        {
            string t = text.Text.Trim(); if (t.Length < 3) { if (!draft.Crash) { wrong.Text = "Write in a few words what is wrong"; text.Focus(); return; } t = "It crashed."; }
            draft.Text = t; draft.Game = !with.Checked ? null : covered ? Report.Jpeg(game, 1600) : original; Action<Report.Draft> a = Submitted; Close(); if (a != null) a(draft);
        }
        /// <summary>Everything that goes along, to read before.</summary>
        void Everything()
        {
            if (all != null) { all.Activate(); return; } all = new Form(); all.Text = "What is sent"; all.TopMost = true; all.StartPosition = FormStartPosition.CenterScreen; all.BackColor = Glass.Surface; all.ClientSize = new Size(P(900), P(640)); all.Icon = Icon; TextBox b = new TextBox(); b.Multiline = true; b.ReadOnly = true; b.ScrollBars = ScrollBars.Both; b.WordWrap = false; b.Font = Font; b.BackColor = Field; b.ForeColor = Glass.Ink; b.Dock = DockStyle.Fill; b.MaxLength = 0;
            b.Text = draft.Words().Replace("\r", "").Replace("\n", "\r\n"); all.Controls.Add(b); if (draft.Shot != null) { PictureBox p = new PictureBox(); p.Dock = DockStyle.Left; p.Width = P(360); p.SizeMode = PictureBoxSizeMode.Zoom; using (MemoryStream m = new MemoryStream(draft.Shot)) using (Image i = Image.FromStream(m)) p.Image = new Bitmap(i); all.Controls.Add(p); } all.FormClosed += delegate { all = null; }; all.Show(this); b.Select(0, 0);
        }
        protected override void Dispose(bool d) { if (d && game != null) { view.Image = null; game.Dispose(); } base.Dispose(d); }
    }
}
