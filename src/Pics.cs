using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace BuildGuide
{
    /// <summary>
    /// The game's own pictures of skills, supports, uncut gems and items, made by tools/make-art.py. They belong to Grinding Gear Games, so he can switch them off, and they can be switched off for everybody (Live, "art"). Then, and for everything without a picture, the program's own signs are drawn.
    /// The file stays in the exe: only its list is read, in the background, and then each picture when a page shows it. The ones shown last are kept in the size they are drawn in. Names: "gem:engage", "item:foxshade", "cut:support".
    /// </summary>
    static class Pics
    {
        struct Place { public long At; public int W, H, Colours, Shape; }
        static volatile Dictionary<string, Place> list; static Stream file; static volatile Dictionary<string, string> says; static readonly Dictionary<string, Bitmap> kept = new Dictionary<string, Bitmap>(); static int room;
        /// <summary>In the background, once.</summary>
        public static void Load()
        {
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("art.bin"); Dictionary<string, Place> l = new Dictionary<string, Place>(); if (s != null)
            {
                BinaryReader r = new BinaryReader(s); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "ART1") throw new InvalidDataException("art.bin"); int n = r.ReadInt32(); long begin = 12 + r.ReadInt32(); byte[] head = r.ReadBytes((int)begin - 12); BinaryReader h = new BinaryReader(new MemoryStream(head));
                for (int i = 0; i < n; i++) { string k = Encoding.UTF8.GetString(h.ReadBytes(h.ReadByte())); Place p = new Place(); p.W = h.ReadUInt16(); p.H = h.ReadUInt16(); p.At = begin + h.ReadUInt32(); p.Colours = h.ReadInt32(); p.Shape = h.ReadInt32(); l[k] = p; } file = s;
            }
            Dictionary<string, string> t = new Dictionary<string, string>(); string all = Game.Text("says"); if (all != null) foreach (string line in all.Split('\n')) { int e = line.IndexOf('\t'); if (e > 0) t[line.Substring(0, e)] = line.Substring(e + 1); } says = t; list = l;
        }
        public static int Count { get { return list == null ? 0 : list.Count; } }
        static string Key(string name) { return name.Replace('’', '\'').ToLowerInvariant(); }
        /// <summary>What a skill or support does, in one or two sentences. "" when that isn't known.</summary>
        public static string Says(string gem) { string s; return says != null && says.TryGetValue(Key(gem), out s) ? s.Replace('\'', '’') : ""; }
        /// <summary>The key of a skill or support that has a picture, or "".</summary>
        public static string Gem(string name) { return There("gem:" + Key(name)); }
        /// <summary>The same for an item: by its own name when it is a unique, otherwise by its base.</summary>
        public static string Item(string name, string bas)
        {
            string k = There("item:" + Key(name)); if (k.Length > 0) return k; string b = Key(bas); foreach (string f in new string[] { "superior ", "runeforged ", "runemastered " }) { k = There("item:" + b); if (k.Length > 0) return k; if (b.StartsWith(f, StringComparison.Ordinal)) b = b.Substring(f.Length); } return There("item:" + b);
        }
        static string There(string k) { return list != null && list.ContainsKey(k) ? k : ""; }
        /// <summary>The picture, made to fit into w x h pixels. On the window thread. Null when it can't be read.</summary>
        public static Bitmap Get(string key, int w, int h)
        {
            Place p; if (list == null || w < 1 || h < 1 || !list.TryGetValue(key, out p)) return null; string k = key + "|" + w + "|" + h; Bitmap b; if (kept.TryGetValue(k, out b)) return b;
            if (room > 6000000) { foreach (Bitmap x in kept.Values) if (x != null) x.Dispose(); kept.Clear(); room = 0; }      // more than any page shows at once
            try { using (Bitmap raw = Read(p)) { double f = Math.Min((double)w / raw.Width, (double)h / raw.Height); b = new Bitmap(Math.Max(1, (int)Math.Round(raw.Width * f)), Math.Max(1, (int)Math.Round(raw.Height * f)), PixelFormat.Format32bppPArgb); using (Graphics q = Graphics.FromImage(b)) using (ImageAttributes edge = new ImageAttributes()) { edge.SetWrapMode(WrapMode.TileFlipXY); q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.PixelOffsetMode = PixelOffsetMode.HighQuality; q.DrawImage(raw, new Rectangle(0, 0, b.Width, b.Height), 0, 0, raw.Width, raw.Height, GraphicsUnit.Pixel, edge); } } }
            catch (Exception e) { if (!(e is ArgumentException || e is IOException || e is ExternalException)) throw; Program.Say("picture " + key + ": " + e.Message); b = null; }
            kept[k] = b; if (b != null) room += b.Width * b.Height; return b;
        }
        static Bitmap Read(Place p)
        {
            byte[] d = new byte[p.Colours + p.Shape]; lock (file) { file.Position = p.At; int at = 0, n; while (at < d.Length && (n = file.Read(d, at, d.Length - at)) > 0) at += n; } Bitmap r = new Bitmap(p.W, p.H, PixelFormat.Format32bppArgb);
            using (MemoryStream m = new MemoryStream(d, 0, p.Colours)) using (Bitmap c = new Bitmap(m)) using (Graphics q = Graphics.FromImage(r)) q.DrawImage(c, new Rectangle(0, 0, p.W, p.H), 0, 0, p.W, p.H, GraphicsUnit.Pixel); if (p.Shape == 0) return r;
            using (MemoryStream m = new MemoryStream(d, p.Colours, p.Shape)) using (Bitmap g = new Bitmap(m)) using (Bitmap a = new Bitmap(p.W, p.H, PixelFormat.Format32bppArgb))
            {
                using (Graphics q = Graphics.FromImage(a)) q.DrawImage(g, new Rectangle(0, 0, p.W, p.H), 0, 0, p.W, p.H, GraphicsUnit.Pixel); int[] x = Pixels(r, null), y = Pixels(a, null); for (int i = 0; i < x.Length; i++) x[i] = x[i] & 0xFFFFFF | (y[i] & 255) << 24; Pixels(r, x); return r;
            }
        }
        static int[] Pixels(Bitmap b, int[] put) { BitmapData l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), put == null ? ImageLockMode.ReadOnly : ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); int[] r = put ?? new int[b.Width * b.Height]; if (put == null) Marshal.Copy(l.Scan0, r, 0, r.Length); else Marshal.Copy(r, 0, l.Scan0, r.Length); b.UnlockBits(l); return r; }

        // ---- the program's own signs ----------------------------------------------------------------------------------
        /// <summary>Lines on a field of 24 x 24: "x y x y ...;x y ...".</summary>
        static readonly string[,] Lines = {
            { "skill", "7 4 17 4 21 10 12 21 3 10 7 4;3 10 21 10;9 10 12 21 15 10;7 4 9 10 12 4 15 10 17 4" },
            { "sup", "12 3 8.1 3.9 5 6.4 3.2 10 3.2 14 5 17.6 8.1 20.1 12 21 15.9 20.1 19 17.6 20.8 14 20.8 10 19 6.4 15.9 3.9 12 3 12 3;12 7 17 12 12 17 7 12 12 7" },
            { "spirit", "12 2 13.6 4 14.9 5.9 16 7.6 16.9 9.2 17.5 10.7 17.9 12.3 18 14 17.4 16.6 15.7 18.7 13.3 19.8 10.7 19.8 8.3 18.7 6.6 16.6 6 14 6.1 12.3 6.5 10.7 7.1 9.2 8 7.6 9.1 5.9 10.4 4 12 2 12 2;12 11 12.6 11.8 13.1 12.5 13.4 13.1 13.7 13.7 13.9 14.2 14 14.7 14 15.2 13.8 16.1 13.2 16.8 12.4 17.1 11.6 17.1 10.8 16.8 10.2 16.1 10 15.2 10 14.7 10.1 14.2 10.3 13.7 10.6 13.1 10.9 12.5 11.4 11.8 12 11 12 11" },
            { "sword", "20 3 21 4 20 8 11 16 8 13 16 4 20 3;5 12 12 19;8.5 15.5 4 20;3 19 5 21" },
            { "shield", "12 3 20 6 20 12 19.8 14 19.1 15.8 18.1 17.3 16.8 18.6 15.3 19.7 13.7 20.4 12 21 10.3 20.4 8.7 19.7 7.2 18.6 5.9 17.3 4.9 15.8 4.2 14 4 12 4 6 12 3;12 3 12 21" },
            { "helm", "4 20 4 12 4.8 8.5 7 5.7 10.2 4.2 13.8 4.2 17 5.7 19.2 8.5 20 12 20 20 14 18 14 13 17 13 17 11 7 11 7 13 10 13 10 18 4 20" },
            { "chest", "8 3 3 6 5 12 7 11 7 21 17 21 17 11 19 12 21 6 16 3 14 6 10 6 8 3;12 6 12 21" },
            { "glove", "7 21 7 15 5 11 5 7 7 7 7 10 7 4 9.5 4 9.5 10 9.5 3 12 3 12 10 12 4 14.5 4 14.5 11 16 9 18 9 17 15 15 18 15 21 7 21;7 18 15 18" },
            { "boot", "7 3 13 3 13 13 19 16 19.6 16.3 20.1 16.7 20.4 17.2 20.7 17.8 20.9 18.5 21 19.2 21 20 7 20 7 3;7 17 13 17;7 7 13 7" },
            { "belt", "2 9 22 9 22 15 2 15 2 9;9 7 15 7 15 17 9 17 9 7;12 10 12 14" },
            { "amulet", "5 3 5.2 5.4 5.7 7.4 6.5 9.1 7.6 10.5 8.9 11.6 10.4 12.4 12 13 13.6 12.4 15.1 11.6 16.4 10.5 17.5 9.1 18.3 7.4 18.8 5.4 19 3;12 13 15 17 12 21 9 17 12 13" },
            { "ring", "12 9 9.4 9.6 7.3 11.3 6.2 13.7 6.2 16.3 7.3 18.7 9.4 20.4 12 21 14.6 20.4 16.7 18.7 17.8 16.3 17.8 13.7 16.7 11.3 14.6 9.6 12 9 12 9;9 3 15 3 17 6 12 9.5 7 6 9 3" },
            { "charm", "12 3 18 7 18 13 12 21 6 13 6 7 12 3;12 8 14.5 11 12 15 9.5 11 12 8" },
            { "flask", "10 3 14 3 14 8 18 14 18.4 15.3 18.4 16.6 18.1 17.9 17.4 19.1 16.5 20 15.3 20.7 14 21 10 21 8.7 20.7 7.5 20 6.6 19.1 5.9 17.9 5.6 16.6 5.6 15.3 6 14 10 8 10 3;9 3 15 3;7 14 17 14" },
            { "point", "12 4 8.5 4.8 5.7 7 4.2 10.2 4.2 13.8 5.7 17 8.5 19.2 12 20 15.5 19.2 18.3 17 19.8 13.8 19.8 10.2 18.3 7 15.5 4.8 12 4 12 4;12 8 12 16;8 12 16 12" },
            { "quest", "6 3 18 3 18 18 17.9 18.7 17.7 19.3 17.3 19.9 16.9 20.3 16.3 20.7 15.7 20.9 15 21 6 21 6.7 20.9 7.3 20.7 7.9 20.3 8.3 19.9 8.7 19.3 8.9 18.7 9 18 9 3;12 8 15 8;12 12 15 12" },
            { "now", "6 4 19 12 6 20 6 4" },
            { "tree", "12 21 12 13;12 13 6 8 6 4;12 13 18 8 18 4;12 13 12 4;4 21 20 21" },
            { "set", "4 7 13 7;18 7 20 7;4 17 6 17;11 17 20 17;15.5 4.5 15.5 9.5;8.5 14.5 8.5 19.5" },
            { "coin", "12 4 8.5 4.8 5.7 7 4.2 10.2 4.2 13.8 5.7 17 8.5 19.2 12 20 15.5 19.2 18.3 17 19.8 13.8 19.8 10.2 18.3 7 15.5 4.8 12 4 12 4;12 8 15 12 12 16 9 12 12 8" }
        };
        static readonly Dictionary<string, PointF[][]> signs = new Dictionary<string, PointF[][]>();
        public static PointF[][] Sign(string name)
        {
            PointF[][] r; if (signs.TryGetValue(name, out r)) return r; r = new PointF[0][]; for (int i = 0; i < Lines.GetLength(0); i++) if (Lines[i, 0] == name) r = Array.ConvertAll<string, PointF[]>(Lines[i, 1].Split(';'), delegate(string s) { string[] v = s.Split(' '); PointF[] p = new PointF[v.Length / 2]; for (int k = 0; k < p.Length; k++) p[k] = new PointF(float.Parse(v[2 * k], System.Globalization.CultureInfo.InvariantCulture), float.Parse(v[2 * k + 1], System.Globalization.CultureInfo.InvariantCulture)); return p; }); return signs[name] = r;
        }
        /// <summary>The sign for a place on the body: "Ring 2" is a ring.</summary>
        public static string SlotSign(string slot) { return slot.StartsWith("Weapon", StringComparison.Ordinal) ? "sword" : slot.StartsWith("Offhand", StringComparison.Ordinal) ? "shield" : slot.StartsWith("Ring", StringComparison.Ordinal) ? "ring" : slot.StartsWith("Charm", StringComparison.Ordinal) ? "charm" : slot.EndsWith("flask", StringComparison.Ordinal) ? "flask" : slot.StartsWith("Jewel", StringComparison.Ordinal) ? "skill" : slot.StartsWith("Coin", StringComparison.Ordinal) ? "coin" : slot == "Helmet" ? "helm" : slot == "Gloves" ? "glove" : slot == "Boots" ? "boot" : slot.ToLowerInvariant(); }
    }

    /// <summary>The colours of the overlay. He picks one in the settings.</summary>
    sealed class Theme
    {
        public string Name; public Color Surface, Raised, Box, Line, Rim, Soft, Faint, Gold, OnGold, Green, Orange; public float Solid = 1;
        static Color C(int v) { return Color.FromArgb(255, v >> 16 & 255, v >> 8 & 255, v & 255); }
        static Theme Make(string name, int surface, int raised, int box, int line, int rim, int soft, int faint, int gold, int onGold, int green = 0x9ED98A, int orange = 0xFF9F55, float solid = 1) { Theme t = new Theme(); t.Name = name; t.Surface = C(surface); t.Raised = C(raised); t.Box = C(box); t.Line = C(line); t.Rim = C(rim); t.Soft = C(soft); t.Faint = C(faint); t.Gold = C(gold); t.OnGold = C(onGold); t.Green = C(green); t.Orange = C(orange); t.Solid = solid; return t; }
        public static readonly Theme[] All = {
            Make("Midnight", 0x111A2C, 0x22304C, 0x1A2540, 0x3A4D74, 0x6480B4, 0xAFBDD8, 0x8C9CBC, 0xFFC95C, 0x1A1606),
            Make("Graphite", 0x212326, 0x303338, 0x2A2D31, 0x454A51, 0x6B727C, 0xB4B8BE, 0x959AA2, 0xFFD34D, 0x1C1A10),
            Make("Exile", 0x1A1410, 0x30251B, 0x261D15, 0x5B4630, 0x86694A, 0xC9B99F, 0x9F907A, 0xE9B65C, 0x1D1409),
            Make("Dark glass", 0x090A0C, 0x24262A, 0x17191C, 0x44474D, 0x7D828A, 0xC3C7CC, 0x9A9EA5, 0xFFFFFF, 0x111214, 0x9ED98A, 0xFF9F55, 0.86f),
            Make("Deep sea", 0x0D2325, 0x1B3A3D, 0x143033, 0x2F5B5F, 0x4F8D92, 0xA5C4C5, 0x84A5A6, 0xFFB866, 0x20130A),
            Make("Blood", 0x240F10, 0x411F1F, 0x341717, 0x6E3634, 0xA35A55, 0xD9B3AE, 0xB18D88, 0xFFD08A, 0x23120A, 0xA6E08F, 0xFFA02E),
            Make("Royal", 0x1A1328, 0x312547, 0x261C39, 0x51407A, 0x8068B5, 0xC0B3D8, 0x9C8FB8, 0xFFCF5E, 0x1D1508),
            Make("Forest", 0x131F15, 0x26382A, 0x1C2C1F, 0x3F5C44, 0x688F6E, 0xB2C5B3, 0x8FA592, 0xF1D765, 0x1A1A0A, 0xB4F08C, 0xFF9F55) };
        public static Theme Of(string name) { return Array.Find(All, delegate(Theme t) { return t.Name == name; }) ?? All[0]; }
    }
}
