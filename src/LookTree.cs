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
    /// <summary>The part of Look that reads the game's passive tree window: is it open, and how many points are there to spend.</summary>
    static partial class Look
    {
        /// <summary>
        /// True when the passive tree is open. Then Seen.Window is "tree", and Points and SetPoints are filled when they could be read for certain.
        /// The words in the banner over the tree decide: the atlas has the same frame with other words in it. The points stand in a box in the upper right corner, one line below the other:
        /// "Skill Points: 9", then "Weapon Set: 24 (24)" for each set once he has such points, "Ascendancy Points: 0", the search field. The banner lies in the middle of the screen, the box hangs on its right edge.
        /// Everything stands in the upper 220 of 1440 lines, more of the picture isn't needed.
        /// </summary>
        static bool Tree(Bitmap game, double u, Seen s, StringBuilder log)
        {
            double mid = game.Width / 2.0, dx, dy, x, y; Strip top = new Strip(game, mid - 200 * u, mid + 200 * u, 84 * u), box = new Strip(game, game.Width - 400 * u, game.Width, 220 * u); float left = Plate.Fits(top, u, "left", out dx, out dy), right = Plate.Fits(top, u, "right", out x, out y); int seen = 0;
            float word = Math.Max(left, right) < 0.8f && !top.Holes ? 0 : Title(top, u, mid, out seen, log); int[] line = word > 0 || top.Holes ? Label(box, u, log) : null;
            bool open = word >= 0.76f && Math.Max(left, right) >= 0.8f && seen >= 8 || word >= 0.8f && seen >= 4 && line != null; if (log != null || open) s.Why += " tree " + word.ToString("0.00", CultureInfo.InvariantCulture) + (seen < 13 ? " of " + seen + " letters" : "");
            if (log != null) log.AppendLine("tree ends " + left.ToString("0.000", CultureInfo.InvariantCulture) + " moved " + dx.ToString("0.0", CultureInfo.InvariantCulture) + " " + dy.ToString("0.0", CultureInfo.InvariantCulture) + ", " + right.ToString("0.000", CultureInfo.InvariantCulture) + " moved " + x.ToString("0.0", CultureInfo.InvariantCulture) + " " + y.ToString("0.0", CultureInfo.InvariantCulture));
            if (!open) return false; s.Window = "tree"; if (line != null) Points(box, u, line, s, log); try { Nodes(game, u, s, log); } catch (Exception e) { s.Nodes.Clear(); s.NodesSeen = false; s.Why += " ERROR " + e.GetType().Name + ": " + e.Message; } return true;
        }

        /// <summary>
        /// How well the words in the banner are "Passive Skills": the average of its letters, 0 as soon as one isn't there. They are dark on gold, so they are read in the negative.
        /// On a small screen the game rounds the steps between the letters up and doesn't move the a under the P, so each letter is looked for from the one before. seen: how many letters aren't hidden behind something.
        /// </summary>
        static float Title(Strip v, double u, double mid, out int seen, StringBuilder log)
        {
            Print f = Plate.Letters; Plane p = new Plane(v.Area, v.Area.X0, 20 * u, v.Area.X1, 60 * u); for (int i = 0; i < p.P.Length; i++) p.P[i] = (byte)(255 - p.P[i]); float best = 0; string text = ""; seen = 0;
            for (int em = (int)(30 * u); em <= Math.Ceiling(33 * u); em++) for (int y = (int)(50 * u); y <= Math.Ceiling(52 * u) + 1; y++) for (int x = (int)(mid - 92 * u - 9); x <= mid - 92 * u + 4; x++)
            {
                if (!v.Holes && f.Fit(p, 'P', em, x, y) < 0.55f) continue; double pen = x, sum = 0, free = 0; float least = 1; int n = 0; char before = '\0';      // free: how much longer the hidden letters may have been
                foreach (char c in "Passive Skills")
                {
                    if (c == ' ') { pen += f.Step(c, em); before = c; continue; } if (v.Holes) { double[] a = Plate.Around(c, em); if (v.Gone(pen + a[0], y + a[1], a[2] + free, a[3])) { pen += f.Step(c, em); free += before == 'P' ? 0.3 * em : 0.5; before = c; continue; } }
                    float most = 0; double at = pen; int more = before == '\0' ? 0 : 2 * (int)Math.Ceiling((before == 'P' ? 0.3 * em : 1 + 0.03 * em) + free); for (int i = before == '\0' ? 0 : -2; i <= more; i++) { float q = f.Fit(p, c, em, pen + i * 0.5, y); if (q > most) { most = q; at = pen + i * 0.5; } }
                    least = Math.Min(least, most); if (least < 0.55f) break; sum += most; n++; pen = at + f.Step(c, em); before = c; free = 0;
                }
                if (least < 0.55f || n < 4 || n < 13 && !v.Holes || Math.Abs((x + pen + free) / 2 - mid) > 3 * u + 3 || sum / n + n * 0.01 <= best + seen * 0.01) continue; best = (float)(sum / n); seen = n; text = ", " + n + " letters, size " + em + " from " + x + " to " + pen.ToString("0", CultureInfo.InvariantCulture) + " line " + y + " worst " + least.ToString("0.00", CultureInfo.InvariantCulture);
            }
            if (log != null) log.AppendLine("tree words " + best.ToString("0.000", CultureInfo.InvariantCulture) + text); return best;
        }

        /// <summary>Where the words "Skill Points:" stand: size, pen, base line. Null when they aren't there.</summary>
        static int[] Label(Strip v, double u, StringBuilder log)
        {
            Plane p = new Plane(v.Area, v.Area.X0, 30 * u, v.Area.X1, 66 * u); int far = (int)Math.Ceiling(4 * u), x = (int)Math.Round(v.Area.Right - 283 * u), y = (int)Math.Round(49 * u); List<float[]> l = Spots(Store.Caps, p, "Skill Points:", (int)(21 * u), (int)Math.Ceiling(26 * u), x - far, x + far, y - far, y + far);
            if (log != null) log.AppendLine("points: words " + (l.Count == 0 ? "not there" : l[0][3].ToString("0.00", CultureInfo.InvariantCulture) + " size " + l[0][0] + " at " + l[0][1] + ", " + l[0][2])); return l.Count == 0 || l[0][3] < 0.76f ? null : Whole(l[0]);
        }

        /// <summary>
        /// The box in the corner. All places are measured from the words "Skill Points:". A weapon set shows how many of its points are left and, in brackets, how many there are.
        /// One skill point pays for one passive in each set. So what can be taken in a set without a skill point is what one set has left more than the other one: that is SetPoints.
        /// </summary>
        static void Points(Strip v, double u, int[] word, Seen s, StringBuilder log)
        {
            Print f = Store.Caps; Plane p = new Plane(v.Area, v.Area.X0, 0, v.Area.X1, v.Area.Y1); int em = word[0], line = word[2], far = (int)Math.Ceiling(4 * u), end = v.Area.Right - (int)(24 * u); s.Points = Alone(f, v, p, em, (int)(word[1] + f.Long("Skill Points:", em) + 0.6 * em), end, line, 999, log);

            // the lines of the two weapon sets are only there once he has such points
            int found = 0; int[] left = { -1, -1 }, all = { -1, -1 }; for (int i = 0; i < 2; i++)
            {
                int y = line + (int)Math.Round((i == 0 ? 56 : 110) * u), x = (int)Math.Round(v.Area.Right - 244 * u); List<float[]> l = Spots(Store.Regular, p, "Weap", (int)(19 * u), (int)Math.Ceiling(23 * u), x - far, x + far, y - 2, y + 2); if (l.Count == 0 || l[0][3] < 0.72f) { if (log != null) log.AppendLine("points: no line for weapon set " + (i + 1)); continue; }
                found++; string text; Pair(p, (int)l[0][0], (int)l[0][2], v.Area.Right - 30 * u, u, out left[i], out all[i], out text); if (log != null) log.AppendLine("points: weapon set " + (i + 1) + " " + l[0][3].ToString("0.00", CultureInfo.InvariantCulture) + " size " + l[0][0] + " at " + l[0][1] + ", " + l[0][2] + ": " + text);
            }
            if (found == 2) { if (left[0] >= 0 && left[1] >= 0 && all[0] == all[1] && Math.Max(left[0], left[1]) <= all[0]) { s.SetPoints = Math.Abs(left[0] - left[1]); s.SetUsed = new int[] { all[0] - left[0], all[1] - left[1] }; } }
            else if (found == 0) { double a, b; float field = Plate.Fits(v, u, "search", out a, out b), other = field >= 0.8f ? 0 : Plate.Fits(v, u, "search", out a, out b, 58 * u); field = Math.Max(field, other); if (log != null) log.AppendLine("points: search field " + field.ToString("0.00", CultureInfo.InvariantCulture) + " moved " + b.ToString("0.0", CultureInfo.InvariantCulture)); if (field >= 0.8f) { s.SetPoints = 0; s.SetUsed = new int[2]; } }
        }

        /// <summary>"8 (24)" at the right end of a line: 8 are left of 24. The number in brackets is written in grey. Each is -1 when it isn't certain.</summary>
        static void Pair(Plane p, int em, int line, double right, double u, out int left, out int all, out string text)
        {
            left = all = -1; text = "nothing"; Print f = Store.Regular, c = Store.Caps; double most = 0; int far = (int)Math.Ceiling(4 * u);      // the brackets are only among the small capitals, both fonts draw them alike
            for (int e = em - 1; e <= em + 1; e++) for (int y = line - 1; y <= line + 1; y++) for (int i = -2 * far; i <= 2 * far; i++)
            {
                double pen = Math.Round(right) + i * 0.5, at; if (c.Fit(p, ')', e, pen, y, 12) < 0.6f) continue; Print.Number b = Back(f, p, e, ref pen, y, 12); if (b.Text.Length == 0) continue; float open = c.Near(p, '(', e, pen - c.Step('(', e), y, out at, 12); if (open < 0.6f) continue;
                pen = at - f.Step(' ', e); Print.Number a = null; double from = pen; for (int k = -3; k <= 3; k++) { double q = from + k * 0.5; Print.Number n = Back(f, p, e, ref q, y, 25); if (n.Text.Length > 0 && (a == null || n.Mean * Math.Pow(n.Text.Length, 0.4) > a.Mean * Math.Pow(a.Text.Length, 0.4))) a = n; } if (a == null) continue;
                double w = a.Mean + b.Mean; if (w <= most) continue; most = w; left = (int)Print.Value(a, false); all = (int)Print.Value(b, false); text = a + " of " + b;
            }
        }
        /// <summary>One to three digits, from the pen to the left.</summary>
        static Print.Number Back(Print f, Plane p, int em, ref double pen, int y, int contrast)
        {
            Print.Number r = new Print.Number(); r.Em = em; r.Y = y; for (int k = 0; k < 3; k++) { float best = 0, next = 0; char which = ' '; double to = pen, at; for (char c = '0'; c <= '9'; c++) { float z = f.Near(p, c, em, pen - f.Step(c, em), y, out at, contrast); if (z > best) { next = best; best = z; which = c; to = at; } else if (z > next) next = z; } if (best < 0.6f) break; r.Text = which + r.Text; r.Sum += best; r.Worst = Math.Min(r.Worst, best); r.Lead = Math.Min(r.Lead, best - next); pen = to; }
            return r;
        }

        /// <summary>A number that stands alone in its field: everything bright between x0 and x1 must belong to it. -1 when it isn't certain.</summary>
        static int Alone(Print f, Strip v, Plane p, int em, int x0, int x1, int line, int most, StringBuilder log)
        {
            int top = line - (int)Math.Round(em * 0.62); if (v.Holes && v.Gone(x0, top, x1 - x0, line - top + 1)) { if (log != null) log.AppendLine("points: something lies over them"); return -1; }
            List<int> l = new List<int>(); for (int y = top; y < line; y++) for (int x = x0; x < x1; x++) l.Add(p.At(x, y)); l.Sort(); int back = l[l.Count / 2], ink = l[l.Count - 1 - em / 4], limit = (back + ink) / 2, a = -1, b = -1; if (ink < back + 40) { if (log != null) log.AppendLine("points: nothing bright there"); return -1; }
            for (int x = x0; x < x1; x++) for (int y = top; y < line; y++) if (p.At(x, y) > limit) { if (a < 0) a = x; b = x; break; }
            Print.Number best = new Print.Number(), next = new Print.Number(); int near = Math.Max(2, em / 8);
            for (int e = em - 1; e <= em + 2; e++) for (int y = line - 1; y <= line + 1; y++) for (int x = a - near; x <= a + 1; x++)
            {
                double pen = x; Print.Number n = f.ReadOn(p, e, ref pen, y); if (n.Text.Length == 0 || pen < b - 1 || pen > b + 2 + em * 0.2) continue;
                if (n.Mean > best.Mean) { if (best.Text != n.Text) next = best; best = n; } else if (n.Text != best.Text && n.Mean > next.Mean) next = n;
            }
            double value = Print.Value(best, false); if (log != null) log.AppendLine("points: " + best + ", else " + next + ", bright from " + a + " to " + b + " (" + back + " " + ink + ")" + (value < 0 ? " ?" : " ok")); return value >= 0 && value <= most ? (int)value : -1;
        }

        /// <summary>A part of the upper edge of the picture. Holes: there are places in it that nobody has seen, because our own window lay over them or because they weren't taken.</summary>
        sealed class Strip
        {
            public readonly View Area; public readonly bool Holes; readonly bool[] gone; readonly int w, h;
            public Strip(Bitmap b, double x0, double x1, double high)
            {
                Area = new View(b, (int)x0, 0, (int)Math.Ceiling(x1), (int)Math.Ceiling(high)); w = Area.X1 - Area.X0; h = Area.Y1; Holes = Area.Unseen(Area.X0, 0, w, h); if (!Holes) return; gone = new bool[w * h];
                for (int j = 0; j < h; j += 8) for (int i = 0; i < w; i += 8) if (Area.Unseen(Area.X0 + i, j, 8, 8)) for (int y = j; y < Math.Min(h, j + 8); y++) for (int x = i; x < Math.Min(w, i + 8); x++) if (Area.Bright(Area.X0 + x, y) == 255) gone[y * w + x] = true;
            }
            /// <summary>Is any of it hidden?</summary>
            public bool Gone(double x, double y, double a, double b)
            {
                if (!Holes) return false; int x0 = Math.Max(0, (int)Math.Floor(x) - Area.X0), x1 = Math.Min(w, (int)Math.Ceiling(x + a) - Area.X0), y0 = Math.Max(0, (int)Math.Floor(y)), y1 = Math.Min(h, (int)Math.Ceiling(y + b));
                for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) if (gone[j * w + i]) return true; return false;
            }
        }

        /// <summary>What data/looktree.gz knows: the letters of the banner and how bright the fixed parts of the window are. Made by tools/make-looktree.py.</summary>
        static class Plate
        {
            sealed class Part { public bool Right; public int X, Y, Cell, Nx, Ny; public byte[] Light; }
            static readonly object gate = new object(); static Dictionary<string, Part> parts; static Dictionary<char, Print.Sign> signs; static Print letters;
            /// <summary>The letters of the banner's words: P and S are the large ones, the small ones look like capitals too.</summary>
            public static Print Letters { get { Get("left"); return letters; } }
            /// <summary>The place a letter covers, from the pen on the base line: x, y, width, height.</summary>
            public static double[] Around(char c, int em) { Get("left"); Print.Sign s = signs[c]; double r = em / 64.0; return new double[] { s.X * r - 1, s.Y * r - 1, s.W * r + 2, s.H * r + 2 }; }

            static Part Get(string name)
            {
                lock (gate)
                {
                    if (parts != null) return parts[name]; Dictionary<string, Part> d = new Dictionary<string, Part>(); Dictionary<char, Print.Sign> l = new Dictionary<char, Print.Sign>();
                    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("looktree.gz") ?? File.OpenRead(Path.Combine(Environment.GetEnvironmentVariable("BUILDGUIDE_DATA") ?? "data", "looktree.gz"))) using (GZipStream z = new GZipStream(s, CompressionMode.Decompress)) using (BinaryReader r = new BinaryReader(z, Encoding.UTF8))
                    {
                        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "TREE") throw new InvalidDataException("looktree.gz");
                        for (int n = r.ReadByte(); n > 0; n--) { char c = (char)r.ReadUInt16(); Print.Sign k = new Print.Sign(); k.Step = r.ReadSingle(); k.X = r.ReadSByte(); k.Y = r.ReadSByte(); k.W = r.ReadSByte(); k.H = r.ReadSByte(); k.Ink = r.ReadBytes(k.W * k.H); l[c] = k; }
                        for (int n = r.ReadByte(); n > 0; n--) { string t = Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte())); Part k = new Part(); k.Right = r.ReadByte() == 1; k.X = r.ReadInt16(); k.Y = r.ReadInt16(); k.Cell = r.ReadByte(); k.Nx = r.ReadByte(); k.Ny = r.ReadByte(); k.Light = r.ReadBytes(k.Nx * k.Ny); d[t] = k; }
                    }
                    signs = l; letters = new Print(l); parts = d; return d[name];
                }
            }

            /// <summary>How much the picture is like the pattern at its place, moved by dx, dy: 1 = the same, 0 = nothing alike, no matter how bright the screen is. Hidden places don't count, but half of it must be seen.</summary>
            static float Like(Strip s, double u, Part k, double dx, double dy)
            {
                View v = s.Area; double x0 = (k.Right ? v.Right - k.X * u : v.Right / 2.0 + k.X * u) + dx, y0 = k.Y * u + dy, z = k.Cell * u; if (x0 < v.X0 || y0 < v.Y0 || x0 + k.Nx * z > v.X1 || y0 + k.Ny * z > v.Y1) return 0;
                float[] c = v.Cut(x0, y0, k.Nx * z, k.Ny * z, k.Nx, k.Ny); int n = 0; double a = 0, b = 0, aa = 0, bb = 0, ab = 0; bool holes = s.Holes && s.Gone(x0, y0, k.Nx * z, k.Ny * z); for (int i = 0; i < k.Light.Length; i++) { if (holes && s.Gone(x0 + i % k.Nx * z, y0 + i / k.Nx * z, z, z)) continue; n++; double x = (c[i * 3] + c[i * 3 + 1] + c[i * 3 + 2]) / 3, y = k.Light[i]; a += x; b += y; aa += x * x; bb += y * y; ab += x * y; }
                if (n * 2 < k.Light.Length) return 0; double p = aa - a * a / n, q = bb - b * b / n; return p < n * 4 || q < n * 4 ? 0 : (float)((ab - a * b / n) / Math.Sqrt(p * q));
            }

            /// <summary>The same, and where it fits best: up to 4 pixels beside its place. down: how much lower than usual it lies.</summary>
            public static float Fits(Strip v, double u, string name, out double dx, out double dy, double down = 0)
            {
                Part k = Get(name); dx = 0; dy = down; float best = Like(v, u, k, 0, down); if (best < 0.3f) return best;
                for (double step = 1; step > 0.2; step /= 2) for (bool on = true; on; ) { on = false; double cx = dx, cy = dy; for (int i = 0; i < 9; i++) { double x = cx + (i % 3 - 1) * step, y = cy + (i / 3 - 1) * step; if (i == 4 || Math.Abs(x) > 4 || Math.Abs(y - down) > 4) continue; float f = Like(v, u, k, x, y); if (f > best + 0.0005f) { best = f; dx = x; dy = y; on = true; } } }
                return best;
            }
        }
    }
}
