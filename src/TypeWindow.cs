using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace BuildGuide
{
    /// <summary>The one window that takes the keyboard: he types what stands on the character sheet. Opened by a click, never by itself.</summary>
    sealed class TypeWindow : Form
    {
        static readonly Color Back = Color.FromArgb(0x15, 0x12, 0x0F), Field = Color.FromArgb(0x2A, 0x24, 0x1E), Bright = Color.FromArgb(0x3F, 0x37, 0x2E), Edge = Color.FromArgb(0x6A, 0x5D, 0x4E), Ink = Color.FromArgb(0xF1, 0xEB, 0xE0), Ink2 = Color.FromArgb(0xB9, 0xAE, 0x9D), Gold = Color.FromArgb(0xF3, 0xBF, 0x57), Orange = Color.FromArgb(0xF5, 0x8A, 0x3C); const int W = 470, L = 24;
        readonly float k; readonly Dictionary<string, TextBox> boxes = new Dictionary<string, TextBox>(); readonly Label wrong;
        /// <summary>Only the numbers he typed or changed.</summary>
        public event Action<Dictionary<string, double>> Typed;

        /// <summary>known: what stands there already, with its age in words. level: ask for it too, when no log tells it.</summary>
        public TypeWindow(string title, Dictionary<string, Known> known, Func<Known, string> age, bool level, float size)
        {
            Text = "Build Guide"; BackColor = Back; ForeColor = Ink; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; TopMost = true; KeyPreview = true; k = size; Font = new Font("Segoe UI", 15 * k, FontStyle.Regular, GraphicsUnit.Pixel);
            int y = 16; Words(title, 19, true, Ink, L, y, W - 2 * L, 28); y += 30; Words("Press C in the game to see your numbers. Leave a field as it is if you don't know it.", 13.5f, false, Ink2, L, y, W - 2 * L, 40); y += 48;
            List<string> keys = new List<string>(new string[] { "fire", "cold", "lightning", "chaos", "str", "dex", "int", "gold" }); if (level) keys.Insert(0, "level");
            foreach (string key in keys)
            {
                Known v; known.TryGetValue(key, out v); Words(key == "level" ? "Level" : Sheet.Name(key), 15, false, Ink, L, y + 5, 170, 24); TextBox b = new TextBox(); b.BorderStyle = BorderStyle.FixedSingle; b.BackColor = Field; b.ForeColor = Ink; b.Font = Font; b.TextAlign = HorizontalAlignment.Right; b.MaxLength = 12; b.AccessibleName = Sheet.Name(key); b.Text = v == null ? "" : v.Value.ToString("0", CultureInfo.InvariantCulture); b.Tag = b.Text; b.SetBounds(P(L + 176), P(y), P(92), P(28)); b.Enter += delegate { b.SelectAll(); }; Controls.Add(b); boxes[key] = b;
                Words((Sheet.Percent(key) ? "%   " : "") + (v == null ? "" : age(v)), 13, false, Ink2, L + 276, y + 6, W - L - 276, 22); y += 35;
            }
            wrong = Words("", 13.5f, false, Orange, L, y + 13, 190, 22); Button save = Butt("Save", W - L - 104, y + 8, true), no = Butt("Cancel", W - L - 214, y + 8, false); save.Click += delegate { Take(); }; no.Click += delegate { Close(); }; AcceptButton = save; CancelButton = no; ClientSize = new Size(P(W), P(y + 56));
        }
        int P(float v) { return (int)Math.Round(v * k); }
        Label Words(string t, float size, bool strong, Color c, int x, int y, int w, int h) { Label l = new Label(); l.Text = t; l.UseMnemonic = false; l.Font = new Font(strong ? "Segoe UI Semibold" : "Segoe UI", size * k, FontStyle.Regular, GraphicsUnit.Pixel); l.ForeColor = c; l.SetBounds(P(x) - 3, P(y), P(w) + 6, P(h)); Controls.Add(l); return l; }
        Button Butt(string t, int x, int y, bool main) { Button b = new Button(); b.Text = t; b.FlatStyle = FlatStyle.Flat; b.BackColor = main ? Gold : Field; b.ForeColor = main ? Back : Ink; b.FlatAppearance.BorderColor = main ? Gold : Edge; b.FlatAppearance.MouseOverBackColor = main ? Color.FromArgb(0xFF, 0xD0, 0x73) : Bright; b.UseVisualStyleBackColor = false; b.SetBounds(P(x), P(y), P(104), P(34)); Controls.Add(b); return b; }

        void Take()
        {
            Dictionary<string, double> r = new Dictionary<string, double>();
            foreach (KeyValuePair<string, TextBox> p in boxes)
            {
                string t = p.Value.Text.Replace("%", "").Replace(" ", "").Replace(",", "").Replace(".", "").Replace("'", ""); if (p.Value.Text == (string)p.Value.Tag || t.Length == 0) continue; double v, top = p.Key == "gold" ? 1e10 : p.Key == "level" ? 100 : 5000;
                string no = !double.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v) ? "That isn't a number" : v > top ? "That is too high" : v < (Sheet.Percent(p.Key) ? -200 : p.Key == "level" ? 1 : 0) ? "That is too low" : "";
                if (no.Length > 0) { wrong.Text = no; p.Value.Focus(); p.Value.SelectAll(); return; } r[p.Key] = v;
            }
            Close(); if (r.Count > 0 && Typed != null) Typed(r);
        }
    }
}
