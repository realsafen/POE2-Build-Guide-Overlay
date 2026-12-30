using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace BuildGuide
{
    /// <summary>The part of Look that reads the bag below the worn things: quest items and uncut gems.</summary>
    static partial class Look
    {
        const double BagX = 864.7, BagY = 787.05; const int Across = 12, Down = 5;      // the upper left corner of the first cell, on a screen 1440 high, x from the right edge

        /// <summary>
        /// First which cells are empty: they all have the same ornament. Behind a thing the cell is dark blue, dark red when he can't use it. A cell with neither lies under a tooltip, under the mouse or under one of our own windows:
        /// then nobody knows what is there, and BagSeen stays false. Only cells with a thing are compared with the pictures.
        /// </summary>
        static void Bag(View v, double u, double dx, double dy, Seen s, StringBuilder log)
        {
            const int S = Store.Size; double k = Cell * u, x0 = v.Right - BagX * u + dx, y0 = BagY * u + dy; if (x0 < v.X0 - 1 || y0 + Down * k > v.Y1 + 1) return;
            float[] all = v.Cut(x0, y0, Across * k, Down * k, Across * S, Down * S); bool[] thing = new bool[Across * Down]; int free = 0, hidden = 0, full = 0; string map = "";
            for (int c = 0; c < thing.Length; c++) { char is_ = v.Unseen(x0 + c % Across * k, y0 + c / Across * k, k, k) ? '?' : CellOf(all, c % Across, c / Across); if (is_ == '?' && v.Tinted(x0 + c % Across * k, y0 + c / Across * k, k, k)) is_ = 'o'; if (is_ == '.') free++; else if (is_ == 'o') { thing[c] = true; full++; } else hidden++; if (log != null) map += (c > 0 && c % Across == 0 ? " " : "") + is_; }
            bool seen = hidden == 0 && free + full == thing.Length; if (log != null) log.AppendLine("bag " + map + (hidden > 0 ? " " + hidden + " cells can't be seen" : ""));
            if (full == 0) { s.BagSeen = seen; return; } List<Find> finds = new List<Find>(); foreach (Things.Kind g in Things.Kinds) for (int y = 0; y + g.H <= Down; y++) for (int x = 0; x + g.W <= Across; x++) { bool here = true; for (int j = 0; j < g.H && here; j++) for (int i = 0; i < g.W && here; i++) here = thing[(y + j) * Across + x + i]; if (here) Search(v, all, g, x, y, x0, y0, k, u, finds, log); }
            finds.Sort(delegate(Find a, Find b) { return b.Score.CompareTo(a.Score); });
            foreach (Find f in finds)
            {
                bool twice = false; for (int j = 0; j < f.Kind.H; j++) for (int i = 0; i < f.Kind.W; i++) twice |= !thing[(f.Y + j) * Across + f.X + i]; if (twice) continue; for (int j = 0; j < f.Kind.H; j++) for (int i = 0; i < f.Kind.W; i++) thing[(f.Y + j) * Across + f.X + i] = false;
                BagThing b = new BagThing(); b.Id = f.Id; b.Name = f.Name; b.Count = 1; b.X = f.X; b.Y = f.Y; string how = ""; if (f.Gem) b.Level = Roman(v, x0 + f.X * k, y0 + f.Y * k, k, u, out how); s.Bag.Add(b); if (log != null) log.AppendLine("in the bag at " + b.X + ", " + b.Y + ": " + b.Name + (f.Gem ? " level " + b.Level + " (" + how + ")" : "") + " [" + b.Id + "] " + f.Score.ToString("0.000", CultureInfo.InvariantCulture));
            }
            s.Bag.Sort(delegate(BagThing a, BagThing b) { return a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X); }); s.BagSeen = seen;
        }
        /// <summary>The colour behind a thing in the bag: dark blue, or dark red when he can't use it. Green is under the mouse, and then a tooltip is there too.</summary>
        static bool Tint(float blue, float green, float red) { float low = Math.Max(green, Math.Min(blue, red)), high = Math.Max(blue, red); return low < 26 && high < 90 && high > low * 1.6f + 8; }
        /// <summary>'.' empty, 'o' something lies there, '?' covered.</summary>
        static char CellOf(float[] all, int cx, int cy)
        {
            const int S = Store.Size; float[] e = Things.Empty; double a = 0, b = 0, aa = 0, bb = 0, ab = 0; int tint = 0;
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                int i = ((cy * S + y) * Across * S + cx * S + x) * 3; double p = (all[i] + all[i + 1] + all[i + 2]) / 3, q = e[y * S + x]; a += p; b += q; aa += p * p; bb += q * q; ab += p * q;
                if (Tint(all[i], all[i + 1], all[i + 2])) tint++;
            }
            const double n = S * S; double pp = aa - a * a / n, qq = bb - b * b / n, pq = ab - a * b / n, fit = pp < n * 0.2 ? 0 : pq / Math.Sqrt(pp * qq), gain = pq / qq; return tint >= n * 0.05 ? 'o' : fit >= 0.55 && gain >= 0.3 && gain <= 2.4 ? '.' : '?';      // the colour first: the ornament also shows faintly behind a thing
        }

        sealed class Find { public Things.Kind Kind; public string Id, Name; public int X, Y; public float Score; public bool Gem; }
        /// <summary>Compares the cells from x, y on with all pictures of one size. A picture counts when it fits as well as it must and clearly better than every other one, as with the worn things.</summary>
        static void Search(View v, float[] all, Things.Kind g, int cx, int cy, double x0, double y0, double k, double u, List<Find> finds, StringBuilder log)
        {
            const int S = Store.Size; int w = g.W * S, h = g.H * S, n = g.Names.Length; float[] p = new float[w * h * 3]; for (int y = 0; y < h; y++) Array.Copy(all, ((cy * S + y) * Across * S + cx * S) * 3, p, y * w * 3, w * 3);
            float[] rough = new float[n]; Best(Store.Half(p, w, h), g.HalfSkip, g.Small, g, w * h / 4, null, rough); int[] few = new int[n]; for (int i = 0; i < n; i++) few[i] = i; float[] order = (float[])rough.Clone(); Array.Sort(order, few); Array.Reverse(few); Array.Resize(ref few, Math.Min(16, n)); if (rough[few[0]] < 0.6f) return;
            float[] score = new float[n]; Match m = Best(p, g.Skip, g.Pixels, g, w * h, few, score); if (m.Score < 0.72f) return;
            if (m.Score < 0.955f && (g.Flags[m.At] & 2) == 0) for (int i = 0; i < 9; i++) if (i != 4) { float[] more = new float[n]; Match o = Best(v.Cut(x0 + cx * k + (i % 3 - 1) * 0.8 * u, y0 + cy * k + (i / 3 - 1) * 0.8 * u, g.W * k, g.H * k, w, h), g.Skip, g.Pixels, g, w * h, few, more); if (o.Score > m.Score) { m = o; score = more; } }
            if ((g.Flags[m.At] & 2) != 0 || m.Gain < 0.45f || m.Gain > 2) return;
            float next = -1, far = -1; string like = "", fam = g.Family[m.At]; foreach (int i in few) if (g.Ids[i] != g.Ids[m.At] || g.Ids[i].Length == 0) { if (score[i] > next) { next = score[i]; like = g.Names[i]; } if ((fam.Length == 0 || g.Family[i] != fam) && score[i] > far) far = score[i]; }
            bool gem = (g.Flags[m.At] & 4) != 0, sure = Clear(m.Score, next), kin = !sure && fam.Length > 0 && Clear(m.Score, far); if (log != null && m.Score > 0.75f) log.AppendLine("  " + cx + ", " + cy + ": " + m.Name + " " + m.Score.ToString("0.000", CultureInfo.InvariantCulture) + ", next " + like + " " + next.ToString("0.000", CultureInfo.InvariantCulture) + ", gain " + m.Gain.ToString("0.00", CultureInfo.InvariantCulture) + (sure ? " ok" : kin ? " kind" : " ?")); if (!sure && !kin) return;
            Find f = new Find(); f.Kind = g; f.X = cx; f.Y = cy; f.Score = m.Score; f.Gem = gem; f.Id = sure ? g.Ids[m.At] : fam; f.Name = sure ? g.Names[m.At] : g.FamilyName[m.At]; finds.Add(f);
        }
        static bool Clear(float score, float next) { return score >= 0.89f && score - next >= 0.05f || score >= 0.84f && score - next >= 0.12f; }

        /// <summary>The level of an uncut gem stands in its lower right corner as a roman number, white with a dark edge: XVII. 0 when not sure.</summary>
        static int Roman(View v, double x, double y, double k, double u, out string how)
        {
            Print f = Store.Caps; Plane p = new Plane(v, x, y + k * 0.45, x + k + 1, y + k + 1, true); List<KeyValuePair<float, double[]>> l = new List<KeyValuePair<float, double[]>>(); how = "nothing there";
            // the last letter alone tells size and place, then the others stand to the left of it
            for (int em = (int)(17 * u); em <= Math.Ceiling(29 * u); em++) for (int line = (int)(y + k - 14 * u); line <= Math.Ceiling(y + k - 5 * u); line++) for (int i = (int)(x + k - 11 * u); i <= Math.Ceiling(x + k - 3 * u); i++) { float best = 0; foreach (char c in "IVX") best = Math.Max(best, f.Fit(p, c, em, Math.Round(i - f.Step(c, em)), line, 40)); if (best > 0.6f) l.Add(new KeyValuePair<float, double[]>(best, new double[] { em, line, i })); }
            l.Sort(delegate(KeyValuePair<float, double[]> a, KeyValuePair<float, double[]> b) { return b.Key.CompareTo(a.Key); }); double most = 0; string text = ""; float sure = 0, ahead = 0, mean = 0, over = 0; int size = 0;
            for (int i = 0; i < l.Count && i < 40; i++)
            {
                int em = (int)l[i].Value[0], line = (int)l[i].Value[1]; double pen = l[i].Value[2], sum = 0; string t = ""; float worst = 1, lead = 1, left = 0;
                for (int n = 0; n < 6; n++) { float one = 0, two = 0; char which = ' '; double at = pen; foreach (char c in "IVX") { double a; float q = f.Near(p, c, em, pen - f.Step(c, em), line, out a, 40); if (q > one) { two = one; one = q; which = c; at = a; } else if (q > two) two = q; } if (one < 0.6f) { left = one; break; } t = which + t; sum += one; worst = Math.Min(worst, one); lead = Math.Min(lead, one - two); pen = at; }
                double w = t.Length == 0 ? 0 : sum / t.Length * Math.Pow(t.Length, 0.4); if (w > most) { most = w; text = t; sure = worst; ahead = lead; mean = (float)(sum / t.Length); over = left; size = em; }
            }
            int level = Array.IndexOf(romans, text); how = text + " worst " + sure.ToString("0.00", CultureInfo.InvariantCulture) + " lead " + ahead.ToString("0.00", CultureInfo.InvariantCulture) + " mean " + mean.ToString("0.00", CultureInfo.InvariantCulture) + " left " + over.ToString("0.00", CultureInfo.InvariantCulture) + " size " + size;
            return level > 0 && sure >= 0.7f && mean >= 0.78f && ahead >= 0.1f && over < 0.5f ? level : 0;
        }
        static readonly string[] romans = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII", "XIII", "XIV", "XV", "XVI", "XVII", "XVIII", "XIX", "XX" };

        /// <summary>The items that have this picture, as the ends of their paths in the game. For an Id of its own that is the item itself.</summary>
        public static string[] Items(string id)
        {
            List<string> l = new List<string>(); foreach (Things.Kind g in Things.Kinds) for (int i = 0; i < g.Ids.Length; i++) if (g.Could[i].Length > 0 && (g.Ids[i] == id || g.Family[i] == id)) foreach (string x in g.Could[i].Split('|')) if (!l.Contains(x)) l.Add(x); if (l.Count == 0) l.Add(id); return l.ToArray();
        }

        /// <summary>The packed pictures of the things in the bag, made by tools/make-bag.py. Unpacked when first needed.</summary>
        static class Things
        {
            /// <summary>Flags: 1 a quest item, 2 something else that looks like one, only there to win against it, 4 an uncut gem.</summary>
            public sealed class Kind : Store.Group { public byte[] Flags; public string[] Ids, Family, FamilyName, Could; public bool[] Skip, HalfSkip; }
            static readonly object gate = new object(); static List<Kind> kinds; static float[] empty; static byte[] bare, seen; static readonly List<byte[]> frames = new List<byte[]>();
            public static List<Kind> Kinds { get { Load(); return kinds; } }
            public static float[] Empty { get { Load(); return empty; } }
            /// <summary>
            /// Nothing lies over this place: the frame around it is there on every side, as bright as it should be. at: number of the place, sides: which ones count (t, b, l, r), beside some there is another place.
            /// A tooltip is larger than any place, so it can't lie on one without hiding a part of its frame.
            /// </summary>
            public static bool Free(View v, double u, double x, double y, double w, double h, int at, string sides)
            {
                Load(); byte[] f = frames[at]; int nx = f[0], ny = (f.Length - 1) / nx; const int B = 3; float[] p = v.Cut(x - 12 * u, y - 12 * u, w + 24 * u, h + 24 * u, nx, ny);
                foreach (char side in sides)
                {
                    int x0 = side == 'r' ? nx - B : 0, x1 = side == 'l' ? B : nx, y0 = side == 'b' ? ny - B : side == 't' ? 0 : B, y1 = side == 't' ? B : side == 'b' ? ny : ny - B, n = 0; double a = 0, b = 0, aa = 0, bb = 0, ab = 0;
                    for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) { int q = j * nx + i; double c = (p[q * 3] + p[q * 3 + 1] + p[q * 3 + 2]) / 3, d = f[q + 1]; n++; a += c; b += d; aa += c * c; bb += d * d; ab += c * d; }
                    double pp = aa - a * a / n, qq = bb - b * b / n, pq = ab - a * b / n; if (pp < n || pq / Math.Sqrt(pp * qq) < 0.7 || pq / qq < 0.55 || pq / qq > 1.9) return false;
                }
                return true;
            }
            /// <summary>Behind every weapon there is a faint figure of a sword and a shield. When nothing else is to be seen, the place is empty.</summary>
            public static bool NoWeapon(float[] p)
            {
                Load(); double a = 0, b = 0, aa = 0, bb = 0, ab = 0; int n = 0; for (int i = 0; i < bare.Length; i++) { if (seen[i] == 0) continue; double x = (p[i * 3] + p[i * 3 + 1] + p[i * 3 + 2]) / 3, y = bare[i] / 4.0; n++; a += x; b += y; aa += x * x; bb += y * y; ab += x * y; }
                double pp = aa - a * a / n, qq = bb - b * b / n, pq = ab - a * b / n; return pp > 0 && pq / Math.Sqrt(pp * qq) >= 0.75 && pq / qq > 0.5 && pq / qq < 2.2;
            }
            public static void Load()
            {
                lock (gate)
                {
                    if (kinds != null) return; List<Kind> l = new List<Kind>(); const int S = Store.Size;
                    using (Stream s = Store.Packed("bag.gz")) using (GZipStream z = new GZipStream(s, CompressionMode.Decompress)) using (BinaryReader r = new BinaryReader(z, Encoding.UTF8))
                    {
                        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "BAGS" || r.ReadByte() != 1 || r.ReadByte() != S) throw new InvalidDataException("bag.gz"); byte[] q = r.ReadBytes(S * S * 3); empty = new float[S * S]; for (int i = 0; i < empty.Length; i++) empty[i] = (q[i * 3] + q[i * 3 + 1] + q[i * 3 + 2]) / 3f; bare = r.ReadBytes(S * 2 * S * 4); seen = r.ReadBytes(S * 2 * S * 4); for (int n = r.ReadByte(); n > 0; n--) { int w = r.ReadByte(), h = r.ReadByte(); byte[] f = new byte[w * h + 1]; f[0] = (byte)w; r.ReadBytes(w * h).CopyTo(f, 1); frames.Add(f); }
                        for (int n = r.ReadByte(); n > 0; n--)
                        {
                            Kind g = new Kind(); g.W = r.ReadByte(); g.H = r.ReadByte(); int count = r.ReadUInt16(), across = r.ReadByte(); g.Flags = new byte[count]; g.Ids = new string[count]; g.Names = new string[count]; g.Family = new string[count]; g.FamilyName = new string[count]; g.Could = new string[count]; g.Unique = new bool[count];
                            for (int i = 0; i < count; i++) { g.Flags[i] = r.ReadByte(); g.Ids[i] = r.ReadString(); g.Names[i] = r.ReadString(); g.Family[i] = r.ReadString(); g.FamilyName[i] = r.ReadString(); g.Could[i] = r.ReadString(); }
                            using (MemoryStream m = new MemoryStream(r.ReadBytes(r.ReadInt32()))) using (Bitmap b = new Bitmap(m)) g.Pixels = Store.Tiles(b, g.W * S, g.H * S, across, count); g.Small = Store.Halves(g.Pixels, g.W * S, g.H * S, count); l.Add(g); if (g.W * g.H > 1) continue;
                            // the uncut gems apart: on them a number and the level are written, those places don't count
                            Kind t = Part(g, 4), rest = Part(g, 1); t.Skip = new bool[S * S]; t.HalfSkip = new bool[S * S / 4]; for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { double a = (x + 0.5) / S, b = (y + 0.5) / S; if (a < 0.45 && b < 0.36 || a > 0.1 && b > 0.58) { t.Skip[y * S + x] = true; t.HalfSkip[y / 2 * (S / 2) + x / 2] = true; } } l.Remove(g); l.Add(rest); l.Add(t);
                        }
                    }
                    kinds = l;
                }
            }
            /// <summary>Only the pictures with this flag and those that look like one of them.</summary>
            static Kind Part(Kind g, int flag)
            {
                List<int> take = new List<int>(); for (int i = 0; i < g.Names.Length; i++) if ((g.Flags[i] & (flag | 2)) != 0) take.Add(i); int n = take.Count, a = g.Pixels.Length / g.Names.Length, b = a / 4; Kind o = new Kind(); o.W = g.W; o.H = g.H; o.Flags = new byte[n]; o.Ids = new string[n]; o.Names = new string[n]; o.Family = new string[n]; o.FamilyName = new string[n]; o.Could = new string[n]; o.Unique = new bool[n]; o.Pixels = new byte[n * a]; o.Small = new byte[n * b];
                for (int i = 0; i < n; i++) { int f = take[i]; o.Flags[i] = g.Flags[f]; o.Ids[i] = g.Ids[f]; o.Names[i] = g.Names[f]; o.Family[i] = g.Family[f]; o.FamilyName[i] = g.FamilyName[f]; o.Could[i] = g.Could[f]; Array.Copy(g.Pixels, f * a, o.Pixels, i * a, a); Array.Copy(g.Small, f * b, o.Small, i * b, b); } return o;
            }
        }
    }
}
