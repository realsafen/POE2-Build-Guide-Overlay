using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace BuildGuide
{
    /// <summary>What was seen in one picture. Window: "inventory", "skills", "sheet" or "" when none of them is open. Only what is certain is in the lists.</summary>
    sealed class Seen
    {
        public string Window = "", Why = ""; public Dictionary<string, string> Worn = new Dictionary<string, string>(); public List<string> Empty = new List<string>(); public List<GemHave> Gems = new List<GemHave>(); public Dictionary<string, double> Stats = new Dictionary<string, double>();      // Worn: slot -> name of the unique. Stats: names of Sheet.All
    }

    /// <summary>
    /// Reads one picture of the game after the player has opened a window with its key. One picture for each key press, nothing is kept.
    /// The game draws its windows at fixed places that only grow with the height of the screen, and always with the same ornaments. So the ornaments
    /// tell whether a window is open and exactly where it is. Then each slot is compared with the game's own pictures of all items that fit there.
    /// An item only counts when it looks nearly the same as one picture and clearly less like every other one. Everything else is left out.
    /// </summary>
    static class Look
    {
        // All places are for a screen 1440 pixels high, x measured from the right edge.
        const double Cell = 70.18;
        sealed class Slot { public string Name, Group; public double X, Y, Size, Edge; public int W, H; public bool Sockets; public Slot(string n, string g, double x, double y, int w, int h, bool s, double size, double edge) { Name = n; Group = g; X = x; Y = y; W = w; H = h; Sockets = s; Size = size; Edge = edge; } }
        static readonly Slot[] slots = {      // X, Y: the middle. Edge: how bright the darkest side of the frame around it is
            new Slot("Helmet", "helmet", 443, 217, 2, 2, true, 1, 50), new Slot("Chest", "chest", 443, 409.5, 2, 3, true, 1, 53), new Slot("Gloves", "gloves", 616, 532, 2, 2, true, 1, 34), new Slot("Boots", "boots", 270.25, 532, 2, 2, true, 1, 35), new Slot("Belt", "belt", 443, 567, 2, 1, false, 1, 45),
            new Slot("Amulet", "amulet", 305.5, 322, 1, 1, false, 1, 45), new Slot("Ring 1", "ring", 581, 409.5, 1, 1, false, 1, 54), new Slot("Ring 2", "ring", 305.5, 409.5, 1, 1, false, 1, 48), new Slot("Life flask", "flask", 616, 688, 1, 2, false, 1, 18), new Slot("Mana flask", "flask", 270.5, 688, 1, 2, false, 1, 28),
            new Slot("Charm 1", "charm", 513, 688, 1, 1, false, 1, 20), new Slot("Charm 2", "charm", 443, 688, 1, 1, false, 1, 17), new Slot("Charm 3", "charm", 373, 688, 1, 1, false, 1, 16) };
        // the weapons of the set in use are large, those of the other set lie beside them at half the size
        static readonly Slot[] weapons = { new Slot("Weapon", "weapon", 718.5, 304, 2, 4, true, 1, 0), new Slot("Offhand", "weapon", 168, 304, 2, 4, true, 1, 0), new Slot("Weapon", "weapon", 832.5, 234.5, 2, 4, true, 0.5, 0), new Slot("Offhand", "weapon", 55.25, 234.5, 2, 4, true, 0.5, 0) };

        /// <summary>wanted: the uniques the build wears around this level (slot -> names). They only decide how a name is written: every slot is compared with all items of the game, so that a similar one is never taken for the wanted one.</summary>
        public static Seen Read(Bitmap game, Dictionary<string, List<string>> wanted)
        {
            Seen s = new Seen(); if (game == null || game.Width < 800 || game.Height < 600) { s.Why = "no picture"; return s; } All(game, wanted, s, null); return s;
        }
        static void All(Bitmap game, Dictionary<string, List<string>> wanted, Seen s, StringBuilder log)
        {
            double u = game.Height / 1440.0, dx, dy, lx, ly; int side = Math.Min(game.Width / 2, (int)(890 * u)); View right = new View(game, game.Width - side, 0, game.Width, (int)(1210 * u)), left = new View(game, 0, 0, side, (int)(1170 * u));
            float least, inv = Store.Fits(right, u, true, "inventory", out dx, out dy, out least), skl = Store.Fits(left, u, false, "skills", out lx, out ly), sheet = skl >= Open ? 0 : Store.Fits(left, u, false, "sheet", out lx, out ly), other = skl >= Open || sheet >= Open ? 0 : Store.Fits(left, u, false, "panel", out lx, out ly); s.Why = "inventory " + inv.ToString("0.00", CultureInfo.InvariantCulture) + " skills " + skl.ToString("0.00", CultureInfo.InvariantCulture) + " character " + sheet.ToString("0.00", CultureInfo.InvariantCulture) + (other >= Open ? " another window on the left" : ""); if (log != null) log.AppendLine(s.Why + " moved " + dx.ToString("0.0", CultureInfo.InvariantCulture) + " " + dy.ToString("0.0", CultureInfo.InvariantCulture));
            if (skl >= Open) { s.Window = "skills"; Skills(left, u, s, log); } if (sheet >= Open) { s.Window = "sheet"; Numbers(left, u, s, log); } if (inv >= Open) { s.Window = "inventory"; Worn(right, u, dx, dy, least < Open, wanted, s, log); Gold(right, u, dx, dy, s, log); }
            if (s.Window.Length > 0 || log != null) { if (skl < Open && sheet < Open && other < Open) Orbs(left, u, true, s, log); if (inv < Open && s.Window != "sheet") Orbs(right, u, false, s, log); }
        }
        const float Open = 0.85f;

        // ---- the inventory ---------------------------------------------------------------------------------------------

        /// <summary>covered: something lies over a part of the window, a tooltip most of the time. Then a dark place says nothing.</summary>
        static void Worn(View v, double u, double dx, double dy, bool covered, Dictionary<string, List<string>> wanted, Seen s, StringBuilder log)
        {
            List<float> gains = new List<float>(); foreach (Slot t in slots) { Match m = One(v, u, dx, dy, t, t.Name, 0, covered, wanted, s, log); if (Sure(m)) gains.Add(m.Gain); }
            gains.Sort(); float light = gains.Count < 3 ? 1 : gains[gains.Count / 2];      // how bright the pictures are on this screen
            int set = Set(v, u, dx, dy); if (log != null) log.AppendLine("weapon set " + set + ", light " + light.ToString("0.00", CultureInfo.InvariantCulture)); if (set == 0) return;
            foreach (Slot t in weapons) { bool first = (set == 1) == (t.Size == 1); One(v, u, dx, dy, t, first ? t.Name : t.Name == "Weapon" ? "Weapon set 2" : "Offhand set 2", light, covered, wanted, s, log); }
        }

        /// <summary>Which weapon set is in use: its number on the small tab above the weapon is lit. 0: not sure.</summary>
        static int Set(View v, double u, double dx, double dy)
        {
            int set = 0; foreach (double x in new double[] { 740, 190 })
            {
                double one = v.Mean(v.Right - x * u + dx - 12 * u, 143 * u + dy, 24 * u, 18 * u), two = v.Mean(v.Right - (x - 42) * u + dx - 12 * u, 143 * u + dy, 24 * u, 18 * u); int is_ = one > two * 1.5 ? 1 : two > one * 1.5 ? 2 : 0;
                if (is_ == 0) continue; if (set != 0 && set != is_) return 0; set = is_;
            }
            return set;
        }

        /// <summary>light: how bright the pictures are, for the weapons. A two-handed weapon also shows in the other hand, but only as a faint shadow (0.43 of the normal brightness).</summary>
        static Match One(View v, double u, double dx, double dy, Slot t, string name, float light, bool covered, Dictionary<string, List<string>> wanted, Seen s, StringBuilder log)
        {
            Store.Group g = Store.Pictures(t.Group); const int S = Store.Size; double k = Cell * u * t.Size, x0 = v.Right - t.X * u + dx - t.W * k / 2, y0 = t.Y * u + dy - t.H * k / 2; int w = t.W * S, h = t.H * S; if (g == null || x0 < v.X0 - 1 || y0 < 0 || y0 + t.H * k > v.Y1) return new Match();
            float[] p = v.Cut(x0, y0, t.W * k, t.H * k, w, h); bool[] skip = null; string rings = "";
            if (t.Sockets) skip = Rings(v.Cut(x0, y0, t.W * k, t.H * k, w * 2, h * 2), t.W, t.H, ref rings);
            // first all pictures at half the size, then the best of them exactly
            float[] all = new float[g.Names.Length]; bool[] half = null; if (skip != null) { half = new bool[w * h / 4]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (skip[y * w + x]) half[y / 2 * (w / 2) + x / 2] = true; } Best(Store.Half(p, w, h), half, g.Small, g, w * h / 4, null, all);
            int[] few = new int[all.Length]; for (int i = 0; i < few.Length; i++) few[i] = i; Array.Sort(all, few); Array.Reverse(few); Array.Resize(ref few, Math.Min(40, few.Length)); all = new float[g.Names.Length]; Match m = Best(p, skip, g.Pixels, g, w * h, few, all);
            if (m.Score > 0.75f && m.Score < 0.94f)      // perhaps half a pixel beside it
            {
                Array.Sort(few, delegate(int a, int b) { return all[b].CompareTo(all[a]); }); Array.Resize(ref few, Math.Min(12, few.Length));
                for (int i = 0; i < 9; i++) if (i != 4) { Match n = Best(v.Cut(x0 + (i % 3 - 1) * 0.8 * u, y0 + (i / 3 - 1) * 0.8 * u, t.W * k, t.H * k, w, h), skip, g.Pixels, g, w * h, few, null); if (n.Score > m.Score) m = n; }
            }
            bool sure = Sure(m) && (light == 0 || m.Gain > 0.7f * light), empty = !sure && !covered && t.Edge > 0 && m.Gain < 0.5f && Dark(p, w, h) && Side(v, u, x0, y0, t.W * k, t.H * k) >= t.Edge * 0.8; if (log != null) log.AppendLine(name + ": " + (empty ? "empty" : m + rings + (sure ? g.Unique[m.At] ? " UNIQUE" : " ok" : " ?"))); if (empty) s.Empty.Add(name); if (sure && g.Unique[m.At]) s.Worn[name] = Written(g.Names[m.At], wanted); return m;
        }
        /// <summary>Measured on real pictures: right ones 0.90 to 0.99 (the small ones from 0.86), the next best at most 0.86, items the program has no picture of at most 0.70.</summary>
        static bool Sure(Match m) { float ahead = m.Score - m.Next; return (m.Score >= 0.89f && ahead >= 0.05f || m.Score >= 0.82f && ahead >= 0.12f) && m.Gain >= 0.5f && m.Gain <= 2; }

        /// <summary>An empty slot is dark all over, with only a faint outline of what belongs there. Every item has brighter parts, and so has the shadow of a two-handed weapon in the other hand.</summary>
        static bool Dark(float[] p, int w, int h) { int bright = 0; double sum = 0; for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) { int i = (y * w + x) * 3; float v = Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])); sum += v; if (v > 48) bright++; } return bright * 200 <= w * h && sum < 34.0 * w * h; }

        /// <summary>The average brightness of the darkest side of the frame around a slot. Under a tooltip at least one side is nearly black.</summary>
        static double Side(View v, double u, double x, double y, double w, double h) { double a = 3 * u, b = 6 * u; return Math.Min(Math.Min(v.High(x, y - a - b, w, b), v.High(x, y + h + a, w, b)), Math.Min(v.High(x - a - b, y, b, h), v.High(x + w + a, y, b, h))); }

        static string Written(string name, Dictionary<string, List<string>> wanted) { string n = name.Replace('\'', '’'); if (wanted != null) foreach (List<string> l in wanted.Values) foreach (string x in l) if (x.Replace('\'', '’') == n) return x; return n; }

        struct Match { public int At; public float Score, Next, Gain; public string Name, Second; public override string ToString() { return Name + " " + Score.ToString("0.000", CultureInfo.InvariantCulture) + ", next " + Second + " " + Next.ToString("0.000", CultureInfo.InvariantCulture) + ", gain " + Gain.ToString("0.00", CultureInfo.InvariantCulture); } }

        /// <summary>Compares a slot with all pictures of its group: 1 = the same, 0 = nothing alike, no matter how bright the screen is. Places with a socket don't count.</summary>
        static unsafe Match Best(float[] p, bool[] skip, byte[] pictures, Store.Group g, int size, int[] only, float[] scores)
        {
            int n = 0; int[] at = new int[size]; for (int i = 0; i < size; i++) if (skip == null || !skip[i]) at[n++] = i * 3; double mean = 0; for (int i = 0; i < n; i++) mean += p[at[i]] + p[at[i] + 1] + p[at[i] + 2]; mean /= n * 3; int[] q = new int[n * 3]; double pp = 0; for (int i = 0; i < n; i++) for (int c = 0; c < 3; c++) { int a = (int)Math.Round(p[at[i] + c] - mean); q[i * 3 + c] = a; pp += (double)a * a; }
            Match m = new Match(); m.Score = m.Next = -1; double all = n * 3;
            fixed (byte* pic = pictures) fixed (int* Q = q, A = at)
                for (int o = 0; o < (only == null ? g.Names.Length : only.Length); o++)
                {
                    int k = only == null ? o : only[o]; byte* t = pic + (long)k * size * 3; int sum = 0, square = 0, both = 0, sq = 0;
                    for (int i = 0; i < n; i++) { byte* b = t + A[i]; int x = b[0], y = b[1], z = b[2]; int* r = Q + i * 3; sum += x + y + z; square += x * x + y * y + z * z; both += r[0] * x + r[1] * y + r[2] * z; sq += r[0] + r[1] + r[2]; }
                    double mt = sum / all, tt = square - sum * mt, pt = both - sq * mt; if (tt < 1) continue; float v = (float)(pt / Math.Sqrt(tt * pp + 1e-6)); if (scores != null) scores[k] = v;
                    if (v > m.Score) { if (m.Score > m.Next && !g.Alike(k, m.At)) { m.Next = m.Score; m.Second = m.Name; } m.Score = v; m.At = k; m.Gain = (float)(pt / tt); m.Name = g.Names[k]; }
                    else if (v > m.Next && !g.Alike(k, m.At)) { m.Next = v; m.Second = g.Names[k]; }
                }
            return m;
        }

        // Where sockets can be, in cells from the middle of the item: they lie in the middle of cells, always in one of these patterns.
        static readonly float[][] narrow = { new float[] { 0, 0 }, new float[] { 0, -0.5f, 0, 0.5f }, new float[] { 0, -1, 0, 0, 0, 1 } };
        static readonly float[][] wide = { new float[] { 0, 0 }, new float[] { -0.5f, 0, 0.5f, 0 }, new float[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f }, new float[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f, -0.5f, 0.5f }, new float[] { -0.5f, -1, 0.5f, -1, 0.5f, 0, -0.5f, 0, -0.5f, 1 }, new float[] { -0.5f, -1, 0.5f, -1, 0.5f, 0, -0.5f, 0, -0.5f, 1, 0.5f, 1 }, new float[] { 0, -0.5f, 0, 0.5f }, new float[] { 0, -1, 0, 0, 0, 1 } };

        /// <summary>Finds the sockets on an item by their metal ring and returns the places they cover. p: the slot at twice the normal size.</summary>
        static bool[] Rings(float[] p, int w, int h, ref string found)
        {
            const int S = Store.Size * 2; float[] best = null; float sure = 0; foreach (float[] c in w == 1 ? narrow : wide)
            {
                float least = 1; for (int i = 0; i < c.Length && least > 0.6f; i += 2) least = Math.Abs(c[i + 1]) + 0.5f > h / 2f + 0.01f ? 0 : Math.Min(least, Store.Ring(p, w * S, h * S, (w / 2f + c[i]) * S, (h / 2f + c[i + 1]) * S));
                if (least > 0.6f && (best == null || least > sure + 0.05f || c.Length > best.Length && least > sure - 0.15f)) { best = c; sure = least; }
            }
            if (best == null) return null; const int s = Store.Size; bool[] skip = new bool[w * s * h * s];
            for (int y = 0; y < h * s; y++) for (int x = 0; x < w * s; x++) for (int i = 0; i < best.Length; i += 2) { double a = (x + 0.5) / s - w / 2.0 - best[i], b = (y + 0.5) / s - h / 2.0 - best[i + 1]; if (a * a + b * b < 0.17) skip[y * w * s + x] = true; }
            found = ", " + best.Length / 2 + " sockets " + sure.ToString("0.00", CultureInfo.InvariantCulture); return skip;
        }

        /// <summary>
        /// Keeps the parts of a picture that Read looks at as png files, so that a wrong or missed find can be looked into later: the window on the right, the window on the left.
        /// Where no window of the game is, there could be the chat or names of other players, so then it's only the upper edge of the screen. The oldest go when there are more than 30.
        /// </summary>
        public static void Study(Bitmap game, string folder)
        {
            Directory.CreateDirectory(folder); double u = game.Height / 1440.0, dx, dy; int side = Math.Min(game.Width / 2, (int)(890 * u)); string time = Path.Combine(folder, DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture)); View left = new View(game, 0, 0, side, (int)(1170 * u));
            bool inventory = Store.Fits(new View(game, game.Width - side, 0, game.Width, (int)(1210 * u)), u, true, "inventory", out dx, out dy) >= Open, skills = Store.Fits(left, u, false, "skills", out dx, out dy) >= Open, window = skills || Store.Fits(left, u, false, "panel", out dx, out dy) >= Open;
            if (inventory) Keep(game, new Rectangle(game.Width - side, 0, side, (int)(1210 * u)), time + " inventory.png"); if (window) Keep(game, new Rectangle(0, 0, side, (int)(1140 * u)), time + (skills ? " skills.png" : " window.png")); if (!inventory && !window) Keep(game, new Rectangle(0, 0, game.Width, (int)(150 * u)), time + " nothing.png");
            string[] old = Directory.GetFiles(folder, "????-??-?? ??.??.?? *.png"); Array.Sort(old, StringComparer.Ordinal); for (int i = 0; i < old.Length - 30; i++) File.Delete(old[i]);
        }
        static void Keep(Bitmap game, Rectangle r, string file) { using (Bitmap b = game.Clone(Rectangle.Intersect(r, new Rectangle(0, 0, game.Width, game.Height)), PixelFormat.Format24bppRgb)) b.Save(file, ImageFormat.Png); }

        /// <summary>For tests: everything that was measured, as text.</summary>
        public static string Explain(Bitmap game)
        {
            StringBuilder b = new StringBuilder(); if (game.Width >= 800 && game.Height >= 600) All(game, null, new Seen(), b); return b.ToString();
        }

        // ---- numbers and words -----------------------------------------------------------------------------------------

        /// <summary>Brightness of a part of the picture, pixel by pixel.</summary>
        sealed class Plane
        {
            public readonly int X0, Y0, W, H; public readonly byte[] P;
            public Plane(View v, double x0, double y0, double x1, double y1) { X0 = Math.Max(v.X0, (int)x0); Y0 = Math.Max(v.Y0, (int)y0); W = Math.Max(0, Math.Min(v.X1, (int)x1) - X0); H = Math.Max(0, Math.Min(v.Y1, (int)y1) - Y0); P = new byte[W * H]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) P[y * W + x] = v.Bright(X0 + x, Y0 + y); }
            public int At(int x, int y) { x -= X0; y -= Y0; return x < 0 || y < 0 || x >= W || y >= H ? 0 : P[y * W + x]; }
        }

        /// <summary>
        /// The game writes everything in one font, bright with a dark edge. So nothing has to be guessed: each sign is drawn at the size and place it must have,
        /// and compared with the screen there. 1 = the same, 0 = nothing alike.
        /// </summary>
        sealed class Print
        {
            public sealed class Sign { public float Step; public int X, Y, W, H; public byte[] Ink; }      // 64 pixels to the em, X and Y from the pen on the base line
            sealed class Shape { public int[] X, Y; public float[] T; public int High, Low; }      // High, Low: a pixel that must be bright and one that must be dark
            readonly Dictionary<char, Sign> signs; readonly Dictionary<long, Shape> shapes = new Dictionary<long, Shape>();
            public Print(Dictionary<char, Sign> s) { signs = s; }
            public double Step(char c, double em) { Sign s; return signs.TryGetValue(c, out s) ? s.Step * em : 0.285 * em; }      // only the space isn't among the signs

            /// <summary>The sign at em pixels, its pen on a full pixel or half a pixel behind it: bright inside, dark at the edge, the rest doesn't count.</summary>
            Shape Of(char c, int em, int half)
            {
                long key = ((long)c << 32) + em * 2 + half; Shape o; if (shapes.TryGetValue(key, out o)) return o; Sign s = signs[c]; double r = em / 64.0; int left = (int)Math.Floor(s.X * r) - 2, top = (int)Math.Floor(s.Y * r) - 2, w = (int)Math.Ceiling(s.W * r) + 6, h = (int)Math.Ceiling(s.H * r) + 6; float[] q = new float[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { double sum = 0; for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) sum += Ink(s, (left + x + (i + 0.5) / 3 - half / 2.0) / r - s.X - 0.5, (top + y + (j + 0.5) / 3) / r - s.Y - 0.5); q[y * w + x] = (float)(sum / 9 / 255); }
                List<int> ax = new List<int>(), ay = new List<int>(); List<float> t = new List<float>(); double mean = 0; int high = 0, low = 0;
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float a = q[y * w + x], m = a; if (x > 0) m = Math.Max(m, q[y * w + x - 1]); if (x < w - 1) m = Math.Max(m, q[y * w + x + 1]); if (y > 0) m = Math.Max(m, q[y * w + x - w]); if (y < h - 1) m = Math.Max(m, q[y * w + x + w]); float edge = Math.Max(0, Math.Min(1, m * 1.2f) - a); if (Math.Min(1, a + edge) <= 0.12f) continue; ax.Add(left + x); ay.Add(top + y); float v = a - 0.55f * edge; if (t.Count > 0 && v > t[high]) high = t.Count; if (t.Count > 0 && v < t[low]) low = t.Count; t.Add(v); mean += v; }
                o = new Shape(); o.X = ax.ToArray(); o.Y = ay.ToArray(); o.T = t.ToArray(); o.High = high; o.Low = low; mean /= Math.Max(1, o.T.Length); double all = 0; for (int i = 0; i < o.T.Length; i++) { o.T[i] -= (float)mean; all += o.T[i] * o.T[i]; } all = Math.Sqrt(all + 1e-9); for (int i = 0; i < o.T.Length; i++) o.T[i] /= (float)all; lock (shapes) shapes[key] = o; return o;
            }
            static double Ink(Sign s, double x, double y) { int a = (int)Math.Floor(x), b = (int)Math.Floor(y); double fx = x - a, fy = y - b; return (At(s, a, b) * (1 - fx) + At(s, a + 1, b) * fx) * (1 - fy) + (At(s, a, b + 1) * (1 - fx) + At(s, a + 1, b + 1) * fx) * fy; }
            static int At(Sign s, int x, int y) { return x < 0 || y < 0 || x >= s.W || y >= s.H ? 0 : s.Ink[y * s.W + x]; }

            /// <summary>How well the sign stands here: pen at x on the base line y, in pixels of the whole picture. The game puts its signs on whole pixels.</summary>
            public float Fit(Plane p, char c, int em, double x, int y, int contrast = 25)
            {
                int twice = (int)Math.Round((x - p.X0) * 2), ix = twice >> 1, iy = y - p.Y0; Shape s = Of(c, em, twice & 1); int n = s.T.Length; if (n == 0 || ix + s.X[s.High] < 0 || ix + s.X[s.High] >= p.W || iy + s.Y[s.High] < 0 || iy + s.Y[s.High] >= p.H || ix + s.X[s.Low] < 0 || ix + s.X[s.Low] >= p.W || iy + s.Y[s.Low] < 0 || iy + s.Y[s.Low] >= p.H) return 0;
                if (p.P[(iy + s.Y[s.High]) * p.W + ix + s.X[s.High]] < p.P[(iy + s.Y[s.Low]) * p.W + ix + s.X[s.Low]] + contrast) return 0; double sum = 0, square = 0, both = 0;      // most places are out of the question at the first glance
                for (int i = 0; i < n; i++) { int a = ix + s.X[i], b = iy + s.Y[i]; if (a < 0 || b < 0 || a >= p.W || b >= p.H) return 0; int v = p.P[b * p.W + a]; sum += v; square += v * v; both += v * s.T[i]; }
                double spread = square - sum * sum / n; return spread < n * contrast ? 0 : (float)(both / Math.Sqrt(spread));
            }
            /// <summary>The same, a little to the left and right too: the game rounds the places of its signs. at: where the pen was best.</summary>
            public float Near(Plane p, char c, int em, double x, int y, out double at, int contrast = 25) { float best = -1; at = x; for (int i = -2; i <= 2; i++) { float f = Fit(p, c, em, x + i * 0.5, y, contrast); if (f > best) { best = f; at = x + i * 0.5; } } return best; }

            /// <summary>How well a word stands here: the average of its signs, 0 as soon as one doesn't fit at all. x: afterwards the pen behind the word.</summary>
            public float Word(Plane p, string word, int em, ref double x, int y, float least) { float w; return Word(p, word, em, ref x, y, least, out w); }
            public float Word(Plane p, string word, int em, ref double x, int y, float least, out float worst)
            {
                double sum = 0; int n = 0; worst = 1; foreach (char c in word) { if (c == ' ' || c == '\'' || !signs.ContainsKey(c)) { x += Step(c, em); continue; } double at; float f = Near(p, c, em, x, y, out at); if (f < least) { worst = 0; return 0; } worst = Math.Min(worst, f); sum += f; n++; x = at + Step(c, em); }
                return n == 0 ? 0 : (float)(sum / n);
            }

            /// <summary>How much better another letter fits somewhere in a word than the one that should stand there: next to nothing or less in the right word, much in one that only looks like it (Pounce where Rounds stands).</summary>
            public float Doubt(Plane p, string word, int em, double x, int y)
            {
                float most = -1; foreach (char c in word) { if (c == ' ' || c == '\'' || !signs.ContainsKey(c)) { x += Step(c, em); continue; } double at, a; float own = Near(p, c, em, x, y, out at); foreach (char o in signs.Keys) if (o != c && char.IsLetter(o) && char.IsUpper(o) == char.IsUpper(c)) most = Math.Max(most, Near(p, o, em, x, y, out a) - own); x = at + Step(c, em); }
                return most;
            }

            /// <summary>How long a word is.</summary>
            public double Long(string word, int em) { double x = 0; foreach (char c in word) x += Step(c, em); return x; }
            /// <summary>Digits, and the comma after every three from the right, from the pen on to the right.</summary>
            public Number ReadOn(Plane p, int em, ref double pen, int y)
            {
                Number r = new Number(); r.Em = em; r.Y = y; for (int k = 0; k < 11; k++) { float best = 0, next = 0; char which = ' '; double at = pen; for (int i = 0; i < 11; i++) { char c = i < 10 ? (char)('0' + i) : ','; double a; float q = Near(p, c, em, pen, y, out a); if (q > best) { next = best; best = q; which = c; at = a; } else if (q > next) next = q; } if (best < 0.55f) break; r.Text += which; r.Sum += best; r.Worst = Math.Min(r.Worst, best); r.Lead = Math.Min(r.Lead, best - next); pen = at + Step(which, em); }
                return r;
            }
            /// <summary>One to three digits with a percent sign, perhaps a minus before them, from the pen to the left.</summary>
            public Number Percent(Plane p, int em, ref double pen, int y, int contrast)
            {
                Number r = new Number(), none = new Number(); r.Em = em; r.Y = y; double at; float q = 0; double from = pen; for (int i = -3; i <= 3; i++) { double a; float z = Near(p, '%', em, from - Step('%', em) + i, y, out a, contrast); if (z > q) { q = z; pen = a; } } if (q < 0.55f) return none; r.Sum = q; r.Worst = q;
                for (int k = 0; k < 4; k++) { float best = 0, next = 0; char which = ' '; double to = pen; for (int i = 0; i < 12; i++) { char c = i < 10 ? (char)('0' + i) : i == 10 ? '-' : '('; if (i > 9 && k == 0) continue; float z = Near(p, c, em, pen - Step(c, em), y, out at, contrast); if (z > best) { next = best; best = z; which = c; to = at; } else if (z > next) next = z; } if (best < 0.6f || which == '(' || k == 3 && which != '-') break; r.Text = which + r.Text; r.Sum += best; r.Worst = Math.Min(r.Worst, best); r.Lead = Math.Min(r.Lead, best - next); pen = to; if (which == '-') break; }
                if (r.Text.Length == 0) return none; r.Sum = r.Sum / (r.Text.Length + 1) * r.Text.Length; return r;
            }

            /// <summary>Is there more text behind x1 (up to end), as bright as that from x0 to x1? Then what was read is only the beginning.</summary>
            public bool GoesOn(Plane p, int em, double x0, double x1, int y, double end)
            {
                List<int> l = new List<int>(); int top = y - (int)(em * 0.45); for (int b = top; b < y; b++) for (int a = (int)x0; a < x1; a++) l.Add(p.At(a, b)); if (l.Count < 10) return true; l.Sort(); int back = l[l.Count / 4], ink = l[l.Count * 19 / 20], n = 0, limit = back + (ink - back) * 6 / 10;
                for (int b = top; b < y; b++) for (int a = (int)Math.Ceiling(x1 + em * 0.06); a < Math.Min(end, x1 + em * 1.6); a++) if (p.At(a, b) > limit) n++; return n > em * em / 80;
            }

            public sealed class Number { public string Text = ""; public float Worst = 1, Lead = 1, Sum; public int Em, Y; public float Mean { get { return Text.Length == 0 ? 0 : Sum / Text.Length; } } public override string ToString() { return Text.Length == 0 ? "nothing" : Text + " worst " + Worst.ToString("0.00", CultureInfo.InvariantCulture) + " lead " + Lead.ToString("0.00", CultureInfo.InvariantCulture) + " mean " + Mean.ToString("0.00", CultureInfo.InvariantCulture) + " size " + Em; } }
            /// <summary>Reads a number from its right end to the left: 1,234,567 or, with a slash, 1,340/1,416. Stops where nothing fits any more.</summary>
            public Number Read(Plane p, int em, double right, int y, bool slash)
            {
                Number r = new Number(); double x = right; int digits = 0; bool past = false;
                for (int k = 0; k < 20; k++)
                {
                    float best = 0, next = 0; char which = '\0'; double at = x;
                    for (int i = 0; i < 12; i++)
                    {
                        char c = i < 10 ? (char)('0' + i) : i == 10 ? ',' : '/'; if (c == ',' ? digits != 3 : c == '/' ? !slash || past || digits == 0 : digits == 3) continue; double a; float f = Near(p, c, em, x - Step(c, em), y, out a); if (f > best) { next = best; best = f; which = c; at = a; } else if (f > next) next = f;
                    }
                    if (best < 0.62f) break; r.Text = which + r.Text; r.Sum += best; r.Worst = Math.Min(r.Worst, best); if (which >= '0' && which <= '9') r.Lead = Math.Min(r.Lead, best - next); x = at; if (which == '/') past = true; digits = which == ',' || which == '/' ? 0 : digits + 1;
                }
                return r;
            }
            /// <summary>Is it a whole, certain number? Then its value, otherwise -1. With a slash the part behind it. bare: the character window writes 2831, not 2,831 as everywhere else.</summary>
            public static double Value(Number n, bool slash, bool bare = false)
            {
                if (n.Text.Length == 0 || n.Worst < 0.68f || n.Lead < 0.14f || n.Mean < 0.76f) return -1; string t = n.Text; if (slash) { int i = t.IndexOf('/'); if (i <= 0) return -1; if (!Whole(t.Substring(0, i))) return -1; t = t.Substring(i + 1); } double v; return Whole(t, bare) && double.TryParse(t.Replace(",", ""), NumberStyles.None, CultureInfo.InvariantCulture, out v) ? v : -1;
            }
            static bool Whole(string t, bool bare = false) { if (t.Length == 0 || t[0] == ',' || t[0] == '0' && t.Length > 1) return false; string d = t.Replace(",", ""); long v; return long.TryParse(d, NumberStyles.None, CultureInfo.InvariantCulture, out v) && (v.ToString("N0", CultureInfo.InvariantCulture) == t || bare && d == t); }
        }

        /// <summary>The gold at the bottom of the inventory. How large it is written depends on the number and on the game's setting for the size of text.</summary>
        static void Gold(View v, double u, double dx, double dy, Seen s, StringBuilder log)
        {
            Print f = Store.Regular; Plane p = new Plane(v, v.Right - 842 * u + dx, 1148 * u + dy, v.Right - 722 * u + dx, 1206 * u + dy); Print.Number n = Best(f, p, (int)(17 * u), (int)Math.Ceiling(26 * u), (int)Math.Round(1177.5 * u + dy), (int)Math.Round(1182 * u + dy), v.Right - 734.5 * u + dx, 3, false);
            double gold = Print.Value(n, false); if (log != null) log.AppendLine("gold: " + n + (gold < 0 ? " ?" : " ok")); if (gold >= 0) s.Stats["gold"] = gold;
        }
        /// <summary>Tries all sizes and base lines for a number that ends near right: first the last digit alone, then the whole number where that one fitted best.</summary>
        static Print.Number Best(Print f, Plane p, int em0, int em1, int y0, int y1, double right, int far, bool slash)
        {
            List<KeyValuePair<float, int[]>> l = new List<KeyValuePair<float, int[]>>(); right = Math.Round(right);
            for (int em = em0; em <= em1; em++) for (int y = y0; y <= y1; y++) for (int x = -far; x <= far; x++) { float best = 0; for (char c = '0'; c <= '9'; c++) best = Math.Max(best, f.Fit(p, c, em, Math.Round(right + x - f.Step(c, em)), y)); if (best > 0.65f) l.Add(new KeyValuePair<float, int[]>(best, new int[] { em, y, x })); }
            l.Sort(delegate(KeyValuePair<float, int[]> a, KeyValuePair<float, int[]> b) { return b.Key.CompareTo(a.Key); }); Print.Number most = new Print.Number(); double sum = 0;
            for (int i = 0; i < l.Count && i < 24; i++) { int[] q = l[i].Value; Print.Number n = f.Read(p, q[0], right + q[2], q[1], slash); double w = n.Mean * Math.Pow(n.Text.Length, 0.25); if (w > sum) { sum = w; most = n; most.Em = q[0]; most.Y = q[1]; } }
            return most;
        }

        /// <summary>The numbers over the orbs: "Life 1,340/1,416". Only there when the game option for it is on, and never where a window covers them. The part behind the slash is the maximum.</summary>
        static void Orbs(View v, double u, bool left, Seen s, StringBuilder log)
        {
            Print f = Store.Regular; string[] words = left ? new string[] { "Life", "Shield" } : new string[] { "Mana", "Spirit" }; string[] keys = left ? new string[] { "life", "shield" } : new string[] { "mana", "spirit" }; double from = left ? 0 : v.Right - 334 * u; Plane p = new Plane(v, from, 1030 * u, from + 334 * u, 1162 * u);
            int em0 = (int)(19 * u), em1 = (int)Math.Ceiling(29 * u), size = 0, line = 0, pen = 0; float best = 0;
            for (int em = em0; em <= em1; em++) for (int y = (int)(1056 * u); y <= 1146 * u; y++) for (int x = (int)(from + 54 * u); x <= from + 96 * u; x++) if (f.Fit(p, words[0][0], em, x, y) > 0.72f) { double q = x; float w = f.Word(p, words[0], em, ref q, y, 0.5f); if (w > best) { best = w; size = em; line = y; pen = x; } }
            if (log != null) log.AppendLine((left ? "life " : "mana ") + best.ToString("0.00", CultureInfo.InvariantCulture) + " size " + size + " at " + pen + ", " + line); if (best < 0.8f) return;
            for (int i = 0; i < 2; i++)
            {
                int y = line; if (i == 1) { float w = 0; for (int k = (int)(24 * u); k <= 36 * u; k++) for (int x = pen - 1; x <= pen + 1; x++) { double q = x; float a = f.Word(p, words[1], size, ref q, line + k, 0.5f); if (a > w) { w = a; y = line + k; } } if (w < 0.8f) { if (log != null) log.AppendLine(words[1] + " isn't there: " + w.ToString("0.00", CultureInfo.InvariantCulture)); return; } }
                Print.Number n = Best(f, p, size, size, y, y, from + 334 * u - (pen - from), (int)Math.Ceiling(4 * u), true); double value = Print.Value(n, true); if (log != null) log.AppendLine(words[i] + " " + n + (value < 0 ? " ?" : " ok")); if (value >= 0) s.Stats[keys[i]] = value;
            }
        }

        // ---- the skills window -----------------------------------------------------------------------------------------

        /// <summary>
        /// Every skill has a line with its name and "Level: 17". Only the lines on the screen are read, the list may go on below. The names are compared with all skills of the game.
        /// A level in blue is raised by gear, then the gem's own level isn't known.
        /// </summary>
        static void Skills(View v, double u, Seen s, StringBuilder log)
        {
            Print f = Store.Caps; Plane p = new Plane(v, 200 * u, 215 * u, 600 * u, 1140 * u); int size = 0, pen = 0, found = 0; int[] like = null;      // size, pen: once a line is found, the others look the same. like: size, base line and pen of the name before
            for (int y = (int)(236 * u); y <= 1128 * u; y++)
            {
                float best = 0; int[] row = null; for (int em = size > 0 ? size : (int)(18 * u); em <= (size > 0 ? size : Math.Ceiling(28 * u)); em++) for (int x = size > 0 ? pen - 1 : (int)(464 * u); x <= (size > 0 ? pen + 1 : 492 * u); x++) if (f.Fit(p, 'L', em, x, y) > 0.65f) { double q = x; float w = f.Word(p, "Level:", em, ref q, y, 0.4f); if (w > best) { best = w; row = new int[] { em, y, x, (int)Math.Round(q) }; } }
                if (best < 0.7f) continue; for (int i = 0; i < 45; i++) { int em = row[0] + i / 15 - 1, x = pen > 0 ? pen + i / 3 % 5 - 2 : row[2] + i / 3 % 5 - 2; int z = y + i % 3; if (f.Fit(p, 'L', em, x, z) < 0.6f) continue; double q = x; float w = f.Word(p, "Level:", em, ref q, z, 0.4f); if (w > best) { best = w; row = new int[] { em, z, x, (int)Math.Round(q) }; } }
                if (best < 0.76f) continue; if (best > 0.82f) { size = row[0]; pen = row[2]; } found++; y = row[1] + (int)(30 * u);
                float mean, worst, lead, doubt; string name = Name(f, p, u, row[0], row[1], row[2], ref like, out mean, out worst, out lead, out doubt); bool blue; int level = Level(f, p, v, u, row, out blue); bool sure = name.Length > 0 && mean >= 0.78f && worst >= 0.45f && lead >= 0.3f && doubt <= 0.25f;      // doubt: right names have at most 0.17, words that only look like a name 0.37 and more
                if (log != null) log.AppendLine("skill: " + (name.Length > 0 ? name : "?") + " mean " + mean.ToString("0.00", CultureInfo.InvariantCulture) + " worst " + worst.ToString("0.00", CultureInfo.InvariantCulture) + " lead " + lead.ToString("0.00", CultureInfo.InvariantCulture) + " doubt " + doubt.ToString("0.00", CultureInfo.InvariantCulture) + ", level " + level + (blue ? " raised by gear" : "") + ", line " + row[1] + " size " + row[0] + (sure ? " ok" : " ?"));
                if (!sure || s.Gems.Exists(delegate(GemHave g) { return g.Name == name; })) continue; GemHave h = new GemHave(); h.Name = name; h.Level = blue ? 0 : level; h.From = Sources.Screen; h.At = DateTime.Now; s.Gems.Add(h);
            }
            if (log != null) log.AppendLine(found + " skills on the screen");
        }

        /// <summary>
        /// The name at the start of a line. A long one is broken at a space: then its first line stands above the usual place and its second one 7/8 of the size below that, and both must fit.
        /// like: where a name on one line stands, from the line of its level, as the names before have shown. lead: how much better it fits than every other name, all signs added up (Charged Slash and Charged Staff: 0.6).
        /// </summary>
        static string Name(Print f, Plane p, double u, int em, int line, int label, ref int[] like, out float mean, out float worst, out float lead, out float doubt)
        {
            for (int again = like == null ? 2 : 0; ; again++)      // 0: like the names before, 1: the same with two lines, 2 and 3: wherever it could be
            {
                // where the first letter stands best tells size and base line
                List<KeyValuePair<float, int[]>> l = new List<KeyValuePair<float, int[]>>(); mean = worst = lead = doubt = 0; bool same = again < 2, two = again % 2 == 1;
                for (int e = same ? like[0] : em - 2; e <= (same ? like[0] : em + 2); e++)
                {
                    int from = same ? like[1] - 1 : -(int)Math.Ceiling(8 * u), to = same ? like[1] + 1 : 2; if (two) { from = (int)Math.Round((same ? like[1] + 1 : -2.5 * u) - e * 0.4375) - (same ? 2 : 3); to = from + (same ? 4 : 6); }
                    for (int y = line + from; y <= line + to; y++) for (int x = same ? like[2] - 1 : (int)(214 * u); x <= (same ? like[2] + 1 : 232 * u); x++) for (char c = 'A'; c <= 'Z'; c++) { float q = f.Fit(p, c, e, x, y); if (q > 0.65f) l.Add(new KeyValuePair<float, int[]>(q, new int[] { e, y, x, c })); }
                }
                l.Sort(delegate(KeyValuePair<float, int[]> a, KeyValuePair<float, int[]> b) { return b.Key.CompareTo(a.Key); }); string best = ""; double most = 0, second = 0, end = label - 0.2 * em; Dictionary<string, double> all = new Dictionary<string, double>(); int[] at = null;
                for (int i = 0; i < l.Count && i < 24; i++) foreach (string name in Store.Skills)
                {
                    int[] q = l[i].Value; if (name[0] != q[3]) continue;
                    for (int cut = two ? name.IndexOf(' ') : name.Length; cut > 0; cut = two ? name.IndexOf(' ', cut + 1) : 0)
                    {
                        // the game breaks a name only when it must, and as late as it can: 235 pixels still fit into one line, 250 never do
                        if (two) { int next = name.IndexOf(' ', cut + 1); if (f.Long(next < 0 ? name : name.Substring(0, next), q[0]) < 234 * u || f.Long(name.Substring(0, cut), q[0]) > 250 * u) continue; }
                        double x = q[2]; float w; float m = f.Word(p, name.Substring(0, cut), q[0], ref x, q[1], 0.35f, out w); if (m < 0.6f) continue; int n = Signs(name, 0, cut), x3 = 0, y3 = 0; double sum = (m - 0.5) * n; bool more = false;
                        if (two)
                        {
                            float m2 = 0, w2 = 0; double x2 = 0; for (int k = -4; k < 5; k++) { int y = q[1] + (int)Math.Round(q[0] * 0.875) + k / 3; double z = q[2] + k % 3; float a, b = f.Word(p, name.Substring(cut + 1), q[0], ref z, y, 0.35f, out a); if (b > m2) { m2 = b; w2 = a; x2 = z; x3 = q[2] + k % 3; y3 = y; } }
                            if (m2 < 0.6f) continue; sum += (m2 - 0.5) * Signs(name, cut, name.Length); m = Math.Min(m, m2); w = Math.Min(w, w2); more = f.GoesOn(p, q[0], q[2], x2, y3, end);
                        }
                        double was; if (!all.TryGetValue(name, out was) || sum > was) all[name] = sum; if (sum > most && !more && !f.GoesOn(p, q[0], q[2], x, q[1], end)) { most = sum; best = name; mean = m; worst = w; at = new int[] { q[0], q[1], q[2], cut, x3, y3 }; }
                    }
                }
                if (again < 3 && (best.Length == 0 || mean < (same ? 0.8f : 0.78f))) continue; if (best.Length > 0 && mean >= 0.8f) like = new int[] { at[0], at[1] - line + (two ? (int)Math.Round(at[0] * 0.4375) - 1 : 0), at[2] };
                foreach (KeyValuePair<string, double> k in all) if (k.Key != best && !best.StartsWith(k.Key, StringComparison.Ordinal)) second = Math.Max(second, k.Value); lead = (float)(most - second);
                if (best.Length > 0) { doubt = f.Doubt(p, best.Substring(0, at[3]), at[0], at[2], at[1]); if (two) doubt = Math.Max(doubt, f.Doubt(p, best.Substring(at[3] + 1), at[0], at[4], at[5])); } return best;
            }
        }
        static int Signs(string s, int from, int to) { int n = 0; for (int i = from; i < to; i++) if (s[i] != ' ' && s[i] != '\'') n++; return n; }

        /// <summary>The one to three digits behind "Level:", 0 when not sure. blue: raised by gear.</summary>
        static int Level(Print f, Plane p, View v, double u, int[] row, out bool blue)
        {
            blue = false; List<KeyValuePair<float, int[]>> l = new List<KeyValuePair<float, int[]>>(); int near = (int)Math.Round(row[3] + f.Step(' ', row[0])); string best = ""; double most = 0; float sure = 0, ahead = 0; int x0 = 0, x1 = 0, line = 0, size = 0; bool whole = false;
            for (int e = row[0] - 1; e <= row[0] + 2; e++) for (int y = row[1] - 2; y <= row[1] + 2; y++) for (int x = near - 6; x <= near + 8; x++) { float q = 0; for (char c = '0'; c <= '9'; c++) q = Math.Max(q, f.Fit(p, c, e, x, y)); if (q > 0.65f) l.Add(new KeyValuePair<float, int[]>(q, new int[] { e, y, x })); }
            l.Sort(delegate(KeyValuePair<float, int[]> a, KeyValuePair<float, int[]> b) { return b.Key.CompareTo(a.Key); });
            for (int i = 0; i < l.Count && i < 24; i++)
            {
                int[] q = l[i].Value; double pen = q[2], sum = 0; string text = ""; float worst = 1, lead = 1;
                for (int k = 0; k < 3; k++) { float one = 0, two = 0; char which = ' '; double at = pen; for (char c = '0'; c <= '9'; c++) { double a; float z = f.Near(p, c, q[0], pen, q[1], out a); if (z > one) { two = one; one = z; which = c; at = a; } else if (z > two) two = z; } if (one < 0.55f) break; text += which; sum += one; worst = Math.Min(worst, one); lead = Math.Min(lead, one - two); pen = at + f.Step(which, q[0]); }
                double w = text.Length == 0 ? 0 : sum / text.Length * Math.Pow(text.Length, 0.4); if (w > most) { most = w; best = text; sure = worst; ahead = lead; x0 = q[2]; x1 = (int)pen; line = q[1]; size = q[0]; whole = !f.GoesOn(p, size, x0, pen, line, 584 * u); }
            }
            float[] ink = v.Ink(x0, line - (int)(size * 0.45), x1, line); blue = ink[0] > ink[2] * 1.25f; int n; return whole && sure >= 0.66f && ahead >= (size < 19 ? 0.24f : 0.16f) && int.TryParse(best, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= 1 && n <= 60 ? n : 0;
        }

        // ---- the character window --------------------------------------------------------------------------------------

        /// <summary>
        /// The overview at the top: attributes, life and so on, resistances. Where exactly it stands isn't taken for granted: the words are searched, and they count only when all words
        /// of a group stand in the pattern the game draws them in. A resistance is written twice, "75% (102%)", and both numbers must agree.
        /// </summary>
        static void Numbers(View v, double u, Seen s, StringBuilder log)
        {
            Print f = Store.Caps; Plane p = new Plane(v, 0, 118 * u, 888 * u, 1140 * u); int em = 0, i = (int)Math.Ceiling(2 * u); float fit = 0; int[] at = null;
            // Strength, Dexterity, Intelligence below each other, the numbers to the right
            foreach (int[] a in Places(f, p, "Strength", (int)(18 * u), (int)Math.Ceiling(28 * u), (int)(510 * u), (int)(600 * u), (int)(150 * u), (int)(270 * u)))
                for (int k = (int)(24 * u); k <= 44 * u; k++) { int[] b = Place(f, p, "Dexterity", a[0], a[1], a[2] + k, 1), c = b == null ? null : Place(f, p, "Intelligence", a[0], a[1], a[2] + 2 * k, i); if (c == null) continue; float all = a[3] + b[3] + c[3]; if (all > fit) { fit = all; at = new int[] { a[0], a[1], a[2], b[2], c[2] }; } }
            if (log != null) log.AppendLine("attributes " + (at == null ? "not found" : "size " + at[0] + " at " + at[1] + ", " + at[2])); string[] keys = { "str", "dex", "int" };
            if (at != null) { Print.Number[] n = null; float most = 0; for (int e = at[0] - 1; e <= at[0] + 1; e++) { Print.Number[] m = new Print.Number[3]; float all = 0; for (int k = 0; k < 3; k++) { m[k] = From(f, p, e, at[1] + 167 * u, (int)Math.Ceiling(9 * u), at[2 + k], 880 * u); all += m[k].Mean; } if (all > most) { most = all; n = m; em = e; } } for (int k = 0; k < 3 && n != null; k++) Put(s, keys[k], Print.Value(n[k], false, true), n[k].ToString(), log); }

            // Life, Energy Shield, Mana, Spirit side by side, the numbers below, both in the middle of their fields
            int e0 = em > 0 ? em : (int)(18 * u), e1 = em > 0 ? em : (int)Math.Ceiling(28 * u);      // the numbers have told the size, everything here is written in the same one
            fit = 0; at = null; string[] row = { "Life", "Energy Shield", "Mana", "Spirit" };
            foreach (int[] a in Places(f, p, row[0], e0, e1, (int)(40 * u), (int)(220 * u), (int)(230 * u), (int)(460 * u)))
            {
                double middle = a[1] + f.Long(row[0], a[0]) / 2; float all = a[3]; for (int k = 1; k < 4 && all > 0; k++) { int[] b = Place(f, p, row[k], a[0], (int)Math.Round(middle + 200 * u * k - f.Long(row[k], a[0]) / 2), a[2], (int)Math.Ceiling(4 * u)); all = b == null ? 0 : all + b[3]; }
                if (all > fit) { fit = all; at = new int[] { a[0], (int)Math.Round(middle), a[2] }; }
            }
            if (log != null) log.AppendLine("life and so on " + (at == null ? "not found" : "size " + at[0] + " at " + at[1] + ", " + at[2])); string[] names = { "life", "shield", "mana", "spirit" };
            if (at != null) for (int k = 0; k < 4; k++) { Print.Number n = Middle(f, p, at[0], at[1] + 200 * u * k, at[2] + (int)Math.Round(34 * u), u); Put(s, names[k], Print.Value(n, false, true), n.ToString(), log); }

            // Fire and Cold, Lightning and Chaos: two lines with two each
            fit = 0; at = null; foreach (int[] a in Places(f, p, "Fire", e0, e1, (int)(90 * u), (int)(220 * u), (int)(280 * u), (int)(1000 * u)))
            {
                int[] b = Place(f, p, "Cold", a[0], a[1] + (int)Math.Round(376 * u), a[2], (int)Math.Ceiling(8 * u)); if (b == null) continue;
                for (int k = (int)(48 * u); k <= 104 * u; k++) { int[] c = Place(f, p, "Lightning", a[0], a[1], a[2] + k, 1), d = c == null ? null : Place(f, p, "Chaos", a[0], b[1], a[2] + k, 1); if (d == null) continue; float all = a[3] + b[3] + c[3] + d[3]; if (all > fit) { fit = all; at = new int[] { a[0], a[1], a[2], b[1], c[2] }; } }
            }
            if (log != null) log.AppendLine("resistances " + (at == null ? "not found" : "size " + at[0] + " at " + at[1] + ", " + at[2])); if (at == null) return; string[] four = { "fire", "cold", "lightning", "chaos" };
            for (int k = 0; k < 4; k++) { string text; double value = Twice(f, p, at[0], (k % 2 == 0 ? at[1] : at[3]) + 258 * u, k < 2 ? at[2] : at[4], u, out text); if (log != null) log.AppendLine(four[k] + " " + text + (double.IsNaN(value) ? " ?" : " ok")); if (!double.IsNaN(value)) s.Stats[four[k]] = value; }
        }
        static void Put(Seen s, string key, double value, string text, StringBuilder log) { if (log != null) log.AppendLine(key + " " + text + (value < 0 ? " ?" : " ok")); if (value >= 0) s.Stats[key] = value; }

        /// <summary>All places where a word stands: size, pen, base line and fit.</summary>
        static List<float[]> Spots(Print f, Plane p, string word, int em0, int em1, int x0, int x1, int y0, int y1)
        {
            List<float[]> l = new List<float[]>(); for (int em = em0; em <= em1; em++) for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (f.Fit(p, word[0], em, x, y) > 0.6f) { double q = x; float w = f.Word(p, word, em, ref q, y, 0.35f); if (w >= 0.7f) l.Add(new float[] { em, x, y, w }); }
            l.Sort(delegate(float[] a, float[] b) { return b[3].CompareTo(a[3]); }); if (l.Count > 12) l.RemoveRange(12, l.Count - 12); return l;
        }
        static List<int[]> Places(Print f, Plane p, string word, int em0, int em1, int x0, int x1, int y0, int y1) { return Spots(f, p, word, em0, em1, x0, x1, y0, y1).ConvertAll(new Converter<float[], int[]>(Whole)); }
        static int[] Whole(float[] a) { return new int[] { (int)a[0], (int)a[1], (int)a[2], (int)(a[3] * 1000) }; }
        /// <summary>The best place of a word near a spot, or null when it isn't there.</summary>
        static int[] Place(Print f, Plane p, string word, int em, int x, int y, int far) { List<float[]> l = Spots(f, p, word, em, em, x - far, x + far, y, y); return l.Count == 0 ? null : Whole(l[0]); }

        /// <summary>A number that starts near x and goes on to the right.</summary>
        static Print.Number From(Print f, Plane p, int em, double x, int far, int y, double end) { return Start(f, p, em, (int)Math.Round(x) - far, (int)Math.Round(x) + far, y - 1, y + 1, end, 0, 0); }
        /// <summary>A number with its middle at x.</summary>
        static Print.Number Middle(Print f, Plane p, int em, double x, int line, double u) { int far = (int)Math.Ceiling(4 * u); return Start(f, p, em, (int)(x - 62 * u), (int)x, line - far, line + far, x + 80 * u, x, 3 * u + 1); }
        /// <summary>Tries the places where a first digit stands well. middle, off: where the middle of the whole number must be, if it's known.</summary>
        static Print.Number Start(Print f, Plane p, int em, int x0, int x1, int y0, int y1, double end, double middle, double off)
        {
            List<KeyValuePair<float, int[]>> l = new List<KeyValuePair<float, int[]>>(); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float first = 0; for (char c = '0'; c <= '9'; c++) first = Math.Max(first, f.Fit(p, c, em, x, y)); if (first > 0.65f) l.Add(new KeyValuePair<float, int[]>(first, new int[] { x, y })); }
            l.Sort(delegate(KeyValuePair<float, int[]> a, KeyValuePair<float, int[]> b) { return b.Key.CompareTo(a.Key); }); Print.Number best = new Print.Number(); double most = 0;
            for (int i = 0; i < l.Count && i < (off > 0 ? 30 : 8); i++) { int[] q = l[i].Value; double pen = q[0]; Print.Number n = f.ReadOn(p, em, ref pen, q[1]); if (n.Text.Length == 0 || off > 0 && Math.Abs((q[0] + pen) / 2 - middle) > off || f.GoesOn(p, em, q[0], pen, q[1], end)) continue; double w = n.Mean * Math.Pow(n.Text.Length, 0.4); if (w > most) { most = w; best = n; } }
            return best;
        }
        /// <summary>A resistance, written twice from the right end: 75% (102%). NaN when not sure. The first number stops at the maximum, the second one doesn't.</summary>
        static double Twice(Print f, Plane p, int em, double right, int line, double u, out string text)
        {
            text = "nothing"; double most = 0, value = double.NaN; int far = (int)Math.Ceiling(9 * u);
            for (int y = line - 1; y <= line + 1; y++) for (int i = -far; i <= far; i++)
            {
                double pen = Math.Round(right) + i - f.Step(')', em); if (f.Fit(p, ')', em, pen, y, 8) < 0.6f) continue; Print.Number b = f.Percent(p, em, ref pen, y, 8);      // the second one is written in dark grey
                if (b.Text.Length == 0) continue; double at; float open = f.Near(p, '(', em, pen - f.Step('(', em), y, out at, 8); if (open < 0.6f) continue; pen = at - f.Step(' ', em); Print.Number a = f.Percent(p, em, ref pen, y, 25); if (a.Text.Length == 0) continue;
                double w = a.Mean + b.Mean; if (w <= most) continue; most = w; text = a.Text + "% (" + b.Text + "%) worst " + Math.Min(a.Worst, b.Worst).ToString("0.00", CultureInfo.InvariantCulture) + " lead " + Math.Min(a.Lead, b.Lead).ToString("0.00", CultureInfo.InvariantCulture); int first, second; value = double.NaN; if (Math.Min(a.Worst, b.Worst) < 0.68f || Math.Min(a.Lead, b.Lead) < 0.14f || !int.TryParse(a.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out first) || !int.TryParse(b.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out second)) continue;
                if (first == second && first <= 90 || second > first && first >= 50 && first <= 90) value = first;
            }
            return value;
        }

        // ---- pixels ----------------------------------------------------------------------------------------------------

        /// <summary>A part of the picture, with quick averages over any area, also between pixels. Places are those of the whole picture.</summary>
        sealed class View
        {
            public readonly int X0, Y0, X1, Y1, Right; readonly int w, h, stride; readonly byte[] d;
            public View(Bitmap b, int x0, int y0, int x1, int y1)
            {
                X0 = Math.Max(0, x0); Y0 = Math.Max(0, y0); X1 = Math.Min(b.Width, x1); Y1 = Math.Min(b.Height, y1); Right = b.Width; w = X1 - X0; h = Y1 - Y0;
                BitmapData l = b.LockBits(new Rectangle(X0, Y0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); try { stride = Math.Abs(l.Stride); d = new byte[stride * h]; for (int y = 0; y < h; y++) Marshal.Copy(new IntPtr(l.Scan0.ToInt64() + (long)y * l.Stride), d, y * stride, w * 3); } finally { b.UnlockBits(l); }
            }
            public byte Bright(int x, int y) { int i = (y - Y0) * stride + (x - X0) * 3; return Math.Max(d[i], Math.Max(d[i + 1], d[i + 2])); }
            /// <summary>Average colour of the brightest third of an area: that of the text in it.</summary>
            public float[] Ink(int x0, int y0, int x1, int y1)
            {
                List<int> l = new List<int>(); for (int y = Math.Max(Y0, y0); y < Math.Min(Y1, y1); y++) for (int x = Math.Max(X0, x0); x < Math.Min(X1, x1); x++) l.Add(Bright(x, y)); float[] o = new float[3]; if (l.Count == 0) return o; l.Sort(); int least = l[l.Count * 2 / 3], n = 0;
                for (int y = Math.Max(Y0, y0); y < Math.Min(Y1, y1); y++) for (int x = Math.Max(X0, x0); x < Math.Min(X1, x1); x++) if (Bright(x, y) >= least) { int i = (y - Y0) * stride + (x - X0) * 3; n++; for (int c = 0; c < 3; c++) o[c] += d[i + c]; } for (int c = 0; c < 3; c++) o[c] /= n; return o;
            }
            /// <summary>Average of the brightest colour of each pixel in an area.</summary>
            public double High(double x, double y, double a, double b) { double sum = 0; int n = 0; for (int j = Math.Max(Y0, (int)Math.Round(y)); j < Math.Min(Y1, (int)Math.Round(y + b)); j++) for (int i = Math.Max(X0, (int)Math.Round(x)); i < Math.Min(X1, (int)Math.Round(x + a)); i++) { sum += Bright(i, j); n++; } return n == 0 ? 0 : sum / n; }
            /// <summary>Average brightness (0 to 255) of an area.</summary>
            public double Mean(double x, double y, double a, double b) { float[] c = Cut(x, y, a, b, 1, 1); return (c[0] + c[1] + c[2]) / 3; }

            /// <summary>An area in nx times ny pixels, each the average of what lies under it: blue, green, red.</summary>
            public float[] Cut(double x, double y, double a, double b, int nx, int ny)
            {
                int[] xa, ya; float[] xf, yf; int xn, yn; Weights(x - X0, a / nx, nx, w, out xa, out xf, out xn); Weights(y - Y0, b / ny, ny, h, out ya, out yf, out yn); float[] o = new float[nx * ny * 3]; float[] row = new float[nx * 3]; int last = -1;
                for (int j = 0; j < ny; j++) for (int i = 0; i < yn; i++)
                {
                    float f = yf[j * yn + i]; if (f == 0) continue; int line = ya[j * yn + i];
                    if (line != last) { last = line; Array.Clear(row, 0, row.Length); int r = line * stride; for (int k = 0; k < nx; k++) for (int m = 0; m < xn; m++) { float q = xf[k * xn + m]; if (q == 0) continue; int s = r + xa[k * xn + m] * 3; row[k * 3] += q * d[s]; row[k * 3 + 1] += q * d[s + 1]; row[k * 3 + 2] += q * d[s + 2]; } }
                    int t = j * nx * 3; for (int k = 0; k < row.Length; k++) o[t + k] += f * row[k];
                }
                return o;
            }
            static void Weights(double from, double f, int n, int size, out int[] at, out float[] part, out int per)
            {
                per = f > 1 ? (int)Math.Ceiling(f) + 1 : 2; at = new int[n * per]; part = new float[n * per];
                for (int i = 0; i < n; i++)
                    if (f > 1) { double a = from + i * f, b = a + f; int s = (int)Math.Floor(a); for (int j = 0; j < per; j++) { double q = Math.Min(b, s + j + 1) - Math.Max(a, s + j); at[i * per + j] = Clamp(s + j, size); part[i * per + j] = q > 0 ? (float)(q / f) : 0; } }
                    else { double c = from + (i + 0.5) * f - 0.5; int s = (int)Math.Floor(c); float q = (float)(c - s); at[i * per] = Clamp(s, size); at[i * per + 1] = Clamp(s + 1, size); part[i * per] = 1 - q; part[i * per + 1] = q; }
            }
            static int Clamp(int v, int n) { return v < 0 ? 0 : v >= n ? n - 1 : v; }
        }

        // ---- what is known: look.gz ------------------------------------------------------------------------------------

        /// <summary>The packed pictures, made by tools/make-look.py. Unpacked when first needed.</summary>
        static class Store
        {
            public const int Size = 16;      // pixels of one inventory cell in the pictures
            public sealed class Group { public string Name; public int W, H; public string[] Names; public bool[] Unique; public byte[] Pixels, Small; public bool Alike(int a, int b) { return Names[a] == Names[b]; } }
            sealed class Mark { public string Name; public bool Right, Must; public int X, Y, Nx, Ny, Cell; public byte[] Light; }
            static readonly object gate = new object(); static Dictionary<string, Group> groups; static readonly List<Mark> marks = new List<Mark>(); static float[] ring; static int[] ringAt; static int ringSize; static Print regular, caps;      // the metal ring around a socket, at twice the size; ringAt: the pixels that belong to it

            static void Load()
            {
                lock (gate)
                {
                    if (groups != null) return; Dictionary<string, Group> all = new Dictionary<string, Group>();
                    using (Stream s = Packed()) using (GZipStream z = new GZipStream(s, CompressionMode.Decompress)) using (BinaryReader r = new BinaryReader(z, Encoding.UTF8))
                    {
                        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "LOOK" || r.ReadByte() != 1 || r.ReadByte() != Size) throw new InvalidDataException("look.gz");
                        for (int n = r.ReadByte(); n > 0; n--)
                        {
                            Group g = new Group(); g.Name = Text(r); g.W = r.ReadByte(); g.H = r.ReadByte(); int count = r.ReadUInt16(), across = r.ReadByte(); g.Names = new string[count]; g.Unique = new bool[count]; for (int i = 0; i < count; i++) { g.Unique[i] = r.ReadByte() == 1; g.Names[i] = Text(r); }
                            using (MemoryStream m = new MemoryStream(r.ReadBytes(r.ReadInt32()))) using (Bitmap b = new Bitmap(m)) g.Pixels = Tiles(b, g.W * Size, g.H * Size, across, count); g.Small = Halves(g.Pixels, g.W * Size, g.H * Size, count); all[g.Name] = g;
                        }
                        for (int n = r.ReadByte(); n > 0; n--) { Mark k = new Mark(); k.Name = Text(r); k.Right = r.ReadByte() == 1; k.Must = r.ReadByte() == 1; k.X = r.ReadInt16(); k.Y = r.ReadInt16(); k.Cell = r.ReadByte(); k.Nx = r.ReadByte(); k.Ny = r.ReadByte(); k.Light = r.ReadBytes(k.Nx * k.Ny); marks.Add(k); }
                        ringSize = r.ReadByte(); byte[] q = r.ReadBytes(ringSize * ringSize * 3); ring = new float[q.Length]; for (int i = 0; i < q.Length; i++) ring[i] = q[i]; List<int> at = new List<int>();
                        for (int y = 0; y < ringSize; y++) for (int x = 0; x < ringSize; x++) { double a = x + 0.5 - ringSize / 2.0, b = y + 0.5 - ringSize / 2.0, d = Math.Sqrt(a * a + b * b) * 70 / (Size * 2); if (d >= 20.5 && d <= 27) { at.Add(x); at.Add(y); } } ringAt = at.ToArray();
                        regular = new Print(Signs(r)); caps = new Print(Signs(r));
                    }
                    groups = all;
                }
            }
            static Dictionary<char, Print.Sign> Signs(BinaryReader r) { Dictionary<char, Print.Sign> d = new Dictionary<char, Print.Sign>(); for (int n = r.ReadByte(); n > 0; n--) { char c = (char)r.ReadUInt16(); Print.Sign s = new Print.Sign(); s.Step = r.ReadSingle(); s.X = r.ReadSByte(); s.Y = r.ReadSByte(); s.W = r.ReadSByte(); s.H = r.ReadSByte(); s.Ink = r.ReadBytes(s.W * s.H); d[c] = s; } return d; }
            static string[] skills;
            /// <summary>The names of all skills in the game, as the program's own data has them.</summary>
            public static string[] Skills { get { if (skills == null) { HashSet<string> d = new HashSet<string>(); foreach (object o in Json.List(Json.Parse(Game.Text("gems")))) { List<object> g = Json.List(o); string n = g[0] as string; if ((string)g[2] != "support" && n != null && n.Length > 0 && n.IndexOf('{') < 0) d.Add(n); } string[] a = new string[d.Count]; d.CopyTo(a); skills = a; } return skills; } }
            public static Print Regular { get { Load(); return regular; } }
            public static Print Caps { get { Load(); return caps; } }
            static Stream Packed() { Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("look.gz"); return s ?? File.OpenRead(Path.Combine(Environment.GetEnvironmentVariable("BUILDGUIDE_DATA") ?? "data", "look.gz")); }
            static string Text(BinaryReader r) { return Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte())); }
            static byte[] Tiles(Bitmap b, int w, int h, int across, int count)
            {
                BitmapData l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); byte[] o = new byte[count * w * h * 3];
                try { for (int i = 0; i < count; i++) for (int y = 0; y < h; y++) Marshal.Copy(new IntPtr(l.Scan0.ToInt64() + (long)(i / across * h + y) * l.Stride + i % across * w * 3), o, (i * h + y) * w * 3, w * 3); } finally { b.UnlockBits(l); } return o;
            }
            static byte[] Halves(byte[] p, int w, int h, int count)
            {
                byte[] o = new byte[p.Length / 4]; int at = 0, line = w * 3; for (int i = 0; i < count; i++) for (int y = 0; y < h; y += 2) for (int x = 0; x < w; x += 2) { int q = ((i * h + y) * w + x) * 3; for (int c = 0; c < 3; c++) o[at++] = (byte)((p[q + c] + p[q + c + 3] + p[q + c + line] + p[q + c + line + 3] + 2) / 4); }
                return o;
            }
            /// <summary>The same area with half as many pixels in both directions.</summary>
            public static float[] Half(float[] p, int w, int h) { float[] o = new float[p.Length / 4]; int at = 0, line = w * 3; for (int y = 0; y < h; y += 2) for (int x = 0; x < w; x += 2) { int q = (y * w + x) * 3; for (int c = 0; c < 3; c++) o[at++] = (p[q + c] + p[q + c + 3] + p[q + c + line] + p[q + c + line + 3]) / 4; } return o; }
            public static Group Pictures(string name) { Load(); Group g; return groups.TryGetValue(name, out g) ? g : null; }

            /// <summary>How well a window's ornaments fit, 1 = the same. Two of them must be there, so a tooltip over one of them does no harm. The word in the title always must be, other windows have the same frame. dx, dy: how far the window lies beside its normal place.</summary>
            public static float Fits(View v, double u, bool right, string window, out double dx, out double dy) { float least; return Fits(v, u, right, window, out dx, out dy, out least); }
            /// <summary>least: how well the worst one fits. Low when something lies over a part of the window.</summary>
            public static float Fits(View v, double u, bool right, string window, out double dx, out double dy, out float least)
            {
                Load(); dx = dy = 0; least = 0; List<float> fit = new List<float>(); List<double> mx = new List<double>(), my = new List<double>();
                foreach (Mark k in marks) if (k.Name == window && k.Right == right)
                {
                    float best = One(v, u, k, 0, 0); double bx = 0, by = 0;
                    if (best > 0.4f && best < 0.985f) for (double step = 2; step > 0.3; step /= 2) for (bool on = best < 0.999f; on; ) { on = false; double cx = bx, cy = by; for (int i = 0; i < 9; i++) { double x = cx + (i % 3 - 1) * step, y = cy + (i / 3 - 1) * step; if (i == 4 || Math.Abs(x) > 12 || Math.Abs(y) > 12) continue; float f = One(v, u, k, x, y); if (f > best + 0.0005f) { best = f; bx = x; by = y; on = true; } } }
                    if (k.Must && best < 0.85f) return 0; fit.Add(best); mx.Add(bx); my.Add(by);
                }
                float[] sorted = fit.ToArray(); Array.Sort(sorted); if (sorted.Length < 2) return 0; least = sorted[0]; int first = fit.IndexOf(sorted[sorted.Length - 1]), second = -1; for (int i = 0; i < fit.Count; i++) if (i != first && fit[i] == sorted[sorted.Length - 2]) { second = i; break; }
                if (second < 0 || Math.Abs(mx[first] - mx[second]) > 2 || Math.Abs(my[first] - my[second]) > 2) return 0; dx = (mx[first] + mx[second]) / 2; dy = (my[first] + my[second]) / 2; return sorted[sorted.Length - 2];
            }
            static float One(View v, double u, Mark k, double dx, double dy)
            {
                float[] c = v.Cut((k.Right ? v.Right - k.X * u : k.X * u) + dx, k.Y * u + dy, k.Nx * k.Cell * u, k.Ny * k.Cell * u, k.Nx, k.Ny); int n = k.Light.Length; double a = 0, b = 0, aa = 0, bb = 0, ab = 0; for (int i = 0; i < n; i++) { double x = (c[i * 3] + c[i * 3 + 1] + c[i * 3 + 2]) / 3, y = k.Light[i]; a += x; b += y; aa += x * x; bb += y * y; ab += x * y; }
                double p = aa - a * a / n, q = bb - b * b / n; return p < n * 4 ? 0 : (float)((ab - a * b / n) / Math.Sqrt(p * q));
            }

            /// <summary>How much the metal ring of a socket is there, with its middle at x, y. A little beside it counts too.</summary>
            public static float Ring(float[] p, int w, int h, float x, float y)
            {
                Load(); float best = 0; int all = ringAt.Length / 2; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                {
                    int left = (int)Math.Round(x - ringSize / 2f) + i, top = (int)Math.Round(y - ringSize / 2f) + j, n = 0; double a = 0, b = 0, aa = 0, bb = 0, ab = 0;
                    for (int k = 0; k < all; k++)
                    {
                        int c = ringAt[k * 2], r = ringAt[k * 2 + 1]; if (left + c < 0 || top + r < 0 || left + c >= w || top + r >= h) continue; n++; int o = ((top + r) * w + left + c) * 3, q = (r * ringSize + c) * 3;
                        for (int z = 0; z < 3; z++) { float e = p[o + z], f = ring[q + z]; a += e; b += f; aa += e * e; bb += f * f; ab += e * f; }
                    }
                    if (n * 4 < all * 3) continue; double m = n * 3, pp = aa - a * a / m, qq = bb - b * b / m; if (pp >= m) best = Math.Max(best, (float)((ab - a * b / m) / Math.Sqrt(pp * qq)));
                }
                return best;
            }
        }
    }
}
