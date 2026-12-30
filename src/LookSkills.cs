using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BuildGuide
{
    /// <summary>The part of Look that reads the skills window: names, levels, weapon sets, support gems and empty sockets.</summary>
    static partial class Look
    {
        // ---- the skills window -----------------------------------------------------------------------------------------

        /// <summary>
        /// Every skill has a line with its name and "Level: 17". Only the lines on the screen are read, the list may go on below. The names are compared with all skills of the game.
        /// A level in blue is raised by gear, then the gem's own level isn't known.
        /// </summary>
        static void Skills(View v, double u, Seen s, StringBuilder log)
        {
            int[] shift = null; List<int> open = new List<int>(); Print f = Store.Caps; Plane p = new Plane(v, 200 * u, 215 * u, 600 * u, 1140 * u); int size = 0, pen = 0, found = 0; int[] like = null;      // size, pen: once a line is found, the others look the same. like: size, base line and pen of the name before
            for (int y = (int)(236 * u); y <= 1128 * u; y++)
            {
                float best = 0; int[] row = null; for (int em = size > 0 ? size : (int)(18 * u); em <= (size > 0 ? size : Math.Ceiling(28 * u)); em++) for (int x = size > 0 ? pen - 1 : (int)(464 * u); x <= (size > 0 ? pen + 1 : 492 * u); x++) if (f.Fit(p, 'L', em, x, y) > 0.65f) { double q = x; float w = f.Word(p, "Level:", em, ref q, y, 0.4f); if (w > best) { best = w; row = new int[] { em, y, x, (int)Math.Round(q) }; } }
                if (best < 0.7f) continue; for (int i = 0; i < 45; i++) { int em = row[0] + i / 15 - 1, x = pen > 0 ? pen + i / 3 % 5 - 2 : row[2] + i / 3 % 5 - 2; int z = y + i % 3; if (f.Fit(p, 'L', em, x, z) < 0.6f) continue; double q = x; float w = f.Word(p, "Level:", em, ref q, z, 0.4f); if (w > best) { best = w; row = new int[] { em, z, x, (int)Math.Round(q) }; } }
                if (best < 0.76f) continue; if (best > 0.82f) { size = row[0]; pen = row[2]; } found++; open.Add(row[1]); y = row[1] + (int)(30 * u);
                float mean, worst, lead, doubt; string name = Name(f, p, u, row[0], row[1], row[2], ref like, out mean, out worst, out lead, out doubt); bool blue; int level = Level(f, p, v, u, row, out blue); bool sure = name.Length > 0 && mean >= 0.78f && worst >= 0.45f && lead >= 0.3f && doubt <= 0.25f;      // doubt: right names have at most 0.17, words that only look like a name 0.37 and more
                if (log != null) log.AppendLine("skill: " + (name.Length > 0 ? name : "?") + " mean " + mean.ToString("0.00", CultureInfo.InvariantCulture) + " worst " + worst.ToString("0.00", CultureInfo.InvariantCulture) + " lead " + lead.ToString("0.00", CultureInfo.InvariantCulture) + " doubt " + doubt.ToString("0.00", CultureInfo.InvariantCulture) + ", level " + level + (blue ? " raised by gear" : "") + ", line " + row[1] + " size " + row[0] + (sure ? " ok" : " ?"));
                bool read = sure; if (!sure) { name = Art.Which(v, row[1] - 10.9 * u, shift, u, log); sure = name.Length > 0; } if (!sure || s.Gems.Exists(delegate(GemHave g) { return g.Name == name; })) continue; GemHave h = new GemHave(); h.Name = name; h.Level = blue ? 0 : level; h.From = Sources.Screen; h.At = DateTime.Now; s.Gems.Add(h); if (read) Art.Learn(name, Icon(v, row[1] - 10.9 * u, shift, u)); Sockets(v, u, row[1], ref shift, h, log);
            }
            Folded(v, u, open, shift, s, log); if (log != null) log.AppendLine(found + " skills on the screen");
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

        /// <summary>
        /// The one to three digits behind "Level:", 0 when not sure. They all end at the same place, so a single one stands further away from the word. What stands behind that place doesn't belong to them, and nothing may stand before them: a 2 is only a 2 when it isn't the end of 12.
        /// blue: raised by gear.
        /// </summary>
        static int Level(Print f, Plane p, View v, double u, int[] row, out bool blue)
        {
            blue = false; List<KeyValuePair<float, int[]>> l = new List<KeyValuePair<float, int[]>>(); int near = (int)Math.Round(row[3] + f.Step(' ', row[0])); string best = ""; double most = 0; float sure = 0, ahead = 0; int x0 = 0, x1 = 0, line = 0, size = 0; bool whole = false; double end = 564.6 * u;      // end: where every number stops
            for (int e = row[0] - 1; e <= row[0] + 2; e++) for (int y = row[1] - 2; y <= row[1] + 2; y++) for (int x = near - 6; x <= near + 6 + (int)Math.Ceiling(f.Step('0', e)); x++) { float q = 0; for (char c = '0'; c <= '9'; c++) q = Math.Max(q, f.Fit(p, c, e, x, y)); if (q > 0.65f) l.Add(new KeyValuePair<float, int[]>(q, new int[] { e, y, x })); }
            l.Sort(delegate(KeyValuePair<float, int[]> a, KeyValuePair<float, int[]> b) { return b.Key.CompareTo(a.Key); });
            for (int i = 0; i < l.Count && i < 40; i++)
            {
                int[] q = l[i].Value; double pen = q[2], sum = 0; string text = ""; float worst = 1, lead = 1;
                for (int k = 0; k < 3 && pen < end - 4 * u; k++) { float one = 0, two = 0; char which = ' '; double at = pen; for (char c = '0'; c <= '9'; c++) { double a; float z = f.Near(p, c, q[0], pen, q[1], out a); if (z > one) { two = one; one = z; which = c; at = a; } else if (z > two) two = z; } if (one < 0.55f) break; text += which; sum += one; worst = Math.Min(worst, one); lead = Math.Min(lead, one - two); pen = at + f.Step(which, q[0]); }
                if (Math.Abs(pen - end) > 5 * u) continue; double w = text.Length == 0 ? 0 : sum / text.Length * Math.Pow(text.Length, 0.4); if (w > most) { most = w; best = text; sure = worst; ahead = lead; x0 = q[2]; x1 = (int)pen; line = q[1]; size = q[0]; whole = !Before(p, size, row[3] + 1, x0, pen, line); }
            }
            double wide = f.Step('0', size); int word = Top(p, row[2], row[3], line, size), n; for (int i = 0; i < best.Length; i++) { double a = x1 - (best.Length - i) * wide; float[] ink = v.Ink((int)a, line - (int)(size * 0.45), (int)(a + wide), line); if (ink[0] > ink[2] * 1.25f) blue = true; if (Top(p, a + 0.1 * size, a + wide - 0.05 * size, line, size) < word * 0.9) whole = false; }      // digits are always brighter than the word before them, the edge of an item text isn't
            return whole && sure >= 0.66f && ahead >= (size < 19 && sure < 0.86f ? 0.24f : 0.16f) && int.TryParse(best, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= 1 && n <= 60 ? n : 0;
        }
        /// <summary>How bright the signs from x0 to x1 are.</summary>
        static int Top(Plane p, double x0, double x1, int y, int em) { List<int> l = new List<int>(); for (int b = y - (int)(em * 0.45); b < y; b++) for (int a = (int)x0; a < x1; a++) l.Add(p.At(a, b)); if (l.Count == 0) return 0; l.Sort(); return l[l.Count * 9 / 10]; }
        /// <summary>Is there something between start and the number from x0 to x1, as bright as the number itself?</summary>
        static bool Before(Plane p, int em, double start, double x0, double x1, int y)
        {
            List<int> l = new List<int>(); int top = y - (int)(em * 0.45), n = 0; for (int b = top; b < y; b++) for (int a = (int)x0; a < x1; a++) l.Add(p.At(a, b)); if (l.Count < 10) return true; l.Sort(); int back = l[l.Count / 4], limit = back + (l[l.Count * 19 / 20] - back) * 6 / 10;
            for (int b = top; b < y; b++) for (int a = (int)Math.Ceiling(start); a < x0; a++) if (p.At(a, b) > limit) n++; return n > em * em / 80;
        }

        // ---- weapon set and sockets ------------------------------------------------------------------------------------

        static readonly double[] openAt = { 285.5, 392.5, 499.4, 606, 711.2 }, foldedAt = { 293.5, 346, 399, 451.8, 504.6 };      // the middle of each socket: in an open row 73.6 below the line of the level, in a folded one at 0.69 of the size in the row itself

        /// <summary>
        /// The box beside a name starts with I or II: the weapon set the game shows for this skill. Then the five places for supports below it: not open yet (only a faint dark ring), empty (a bright ring with nothing in it), or with a gem.
        /// shift: how far the window lies beside its normal place, found at the first row. The frame between the sockets is always the same: where it can be seen, nothing lies over the row.
        /// </summary>
        static void Sockets(View v, double u, int line, ref int[] shift, GemHave h, StringBuilder log)
        {
            float how; h.Set = Sign(v, 604 * u + (shift == null ? 0 : shift[0]), line - 12.5 * u, u, 1, out how); if (log != null) log.AppendLine("  weapon set " + h.Set + " " + how.ToString("0.00", CultureInfo.InvariantCulture)); 
            double y = line + 73.6 * u; if (y + 34 * u > 1128 * u) { if (log != null) log.AppendLine("  its sockets are below the edge"); return; }
            float[] gaps = new float[6]; float most = -1; int[] at = { 0, 0 }; int far = (int)Math.Ceiling(2 * u);
            for (int b = -far; b <= far; b++) for (int a = shift == null ? -far : shift[0]; a <= (shift == null ? far : shift[0]); a++)
            {
                float[] g = new float[6]; for (int i = 0; i < 6; i++) g[i] = Art.Gaps[i].Like(Mark.Grey(v, (i < 5 ? openAt[i] - 53.3 : 764.3) * u + a, y + b, u, 4, 20, 4)); float[] o = (float[])g.Clone(); Array.Sort(o); float all = o[5] + o[4] + o[3]; if (all > most) { most = all; at = new int[] { a, b }; gaps = g; }
            }
            double light = 0; for (int i = 0; i < 6; i++) if (gaps[i] > 0.85f) light = Math.Max(light, Mark.Spread(Mark.Grey(v, (i < 5 ? openAt[i] - 53.3 : 764.3) * u + at[0], y + at[1], u, 4, 20, 4), null) / strong[i]);      // how bright the screen is: 1 is normal
            for (int i = 0; i < 6; i++) if (light < 0.35 || Mark.Spread(Mark.Grey(v, (i < 5 ? openAt[i] - 53.3 : 764.3) * u + at[0], y + at[1], u, 4, 20, 4), null) < 0.5 * light * strong[i]) gaps[i] = 0;      // an item text of the game lets a little through, so what lies under it still looks right, only much weaker
            if (most > 2.7f) shift = at; if (log != null) log.AppendLine("  light " + light.ToString("0.00", CultureInfo.InvariantCulture) + ", frame " + (most / 3).ToString("0.00", CultureInfo.InvariantCulture) + " moved " + at[0] + " " + at[1]);
            Places(v, u, openAt, at[0], y + at[1], 1, Math.Max(0.35, light), gaps, h, log); if (most < 2.4f) h.Whole = false;
        }

        /// <summary>
        /// A gem in a socket looks exactly like the middle of its picture in the bag, so it is compared with the pictures of all gems. Many look the same in all their tiers, then all names are given: "Rage I|Rage II|Rage III". "?": something is in it, but the program doesn't know the picture.
        /// gaps: how well the frame can be seen between the sockets, null in a folded row, where there is only the wall behind them. size: of a socket. light: how bright the screen is.
        /// </summary>
        static void Places(View v, double u, double[] at, double dx, double y, double size, double light, float[] gaps, GemHave h, StringBuilder log)
        {
            bool whole = true, shut = false; double k = size * u; for (int i = 0; i < 5; i++)
            {
                double x = at[i] * u + dx; string what; float[] c = Mark.Grey(v, x, y, u, 20, 20, gaps == null ? 2.75 : 4); float empty = gaps == null ? Art.Small.Like(c) : Math.Max(Art.Empty.Like(c), Art.Points.Like(c)), closed = gaps == null ? Wall(c) : Art.Closed.Like(c), ring = Clear(c, light, gaps == null) ? Ring(c, gaps == null) : 0;
                if (Covered(v, x - 36 * k, y - 36 * k, 72 * k, u)) { whole = false; what = "covered"; }
                else if (Hollow(c) && ring > (gaps == null ? 0.7f : 0.88f)) { h.Sockets++; h.Free++; what = "empty " + empty.ToString("0.00", CultureInfo.InvariantCulture) + " ring " + ring.ToString("0.00", CultureInfo.InvariantCulture); if (shut) whole = false; }
                else if (closed > 0.8f && (gaps == null || Mark.Spread(c, null) > 2.4 * light)) { shut = true; what = "not open " + closed.ToString("0.00", CultureInfo.InvariantCulture); }
                else
                {
                    Match m = Gem(v, x, y, 44 * k); string[] names = Art.Names[m.At]; bool sure = Same(m) && names.Length > 0; what = m + ", ring " + ring.ToString("0.00", CultureInfo.InvariantCulture);
                    if (sure || ring > (gaps == null ? 0.7f : 0.88f) || gaps != null && gaps[i] > 0.93f && gaps[i + 1] > 0.93f && closed < 0.4f && Mark.Spread(c, null) > 14 * light) { h.Sockets++; h.Supports.Add(sure ? string.Join("|", names) : "?"); what = h.Supports[h.Supports.Count - 1] + " = " + what; if (shut) whole = false; } else { whole = false; what = "not in sight, " + what; }
                }
                if (log != null) log.AppendLine("    " + (i + 1) + ": " + what);
            }
            h.Whole = whole && h.Sockets > 0; if (log != null) log.AppendLine("    " + h.Sockets + " sockets, " + h.Free + " free" + (whole ? "" : ", not everything was seen"));
        }
        /// <summary>The same picture? Right ones have 0.94 and more on large screens, 0.90 on small ones, the nearest wrong one is most of the time below 0.85.</summary>
        static bool Same(Match m) { float ahead = m.Score - m.Next; return (m.Score >= 0.95f && ahead >= 0.025f || m.Score >= 0.92f && ahead >= 0.08f) && m.Gain > 0.5f && m.Gain < 2; }
        /// <summary>Is there a picture of this support, so that it could be named in a socket? If not, it always comes as "?".</summary>
        public static bool Knows(string support) { string n = (support ?? "").Replace('\u2019', '\''); foreach (string[] l in Art.Names) foreach (string x in l) if (string.Equals(x, n, StringComparison.OrdinalIgnoreCase)) return true; return false; }
        /// <summary>Is the middle of a socket dark? c: 20 x 20 squares around it.</summary>
        static bool Hollow(float[] c) { float most = 0, ring = 0; int n = 0; for (int y = 0; y < 20; y++) for (int x = 0; x < 20; x++) { double d = (x - 9.5) * (x - 9.5) + (y - 9.5) * (y - 9.5); if (d < 18) most = Math.Max(most, c[y * 20 + x]); else if (d > 39 && d < 64) { ring += c[y * 20 + x]; n++; } } return most < ring / n * 0.5f; }
        /// <summary>Is the ring as bright as it should be on all sides?</summary>
        static bool Clear(float[] c, double light, bool folded) { for (int i = 0; i < 4; i++) if (Mark.Spread(c, Art.Metal[i]) < 0.5 * light * (folded ? rims[1] : rims[0])[i]) return false; return true; }
        static readonly float[] strong = { 7.4f, 8.5f, 6.8f, 7.9f, 6.6f, 10.9f }; static readonly float[][] rims = { new float[] { 51, 22, 48, 36 }, new float[] { 39, 20, 40, 30 } };      // measured on his windows: how strong the pattern of the frame is at the six places beside the sockets, and that of the upper, lower, left and right half of a ring
        /// <summary>How well the metal ring fits, whatever lies in it.</summary>
        static float Ring(float[] c, bool folded) { return folded ? Art.Small.Ring(c) : Math.Max(Art.Empty.Ring(c), Art.Points.Ring(c)); }
        /// <summary>1 when there is only the grey wall of a row, which has hardly any pattern. A tooltip is darker.</summary>
        static float Wall(float[] c) { double sum = 0, all = 0; foreach (float a in c) sum += a; sum /= c.Length; foreach (float a in c) all += (a - sum) * (a - sum); return sum > 25 && Math.Sqrt(all / c.Length) < 0.2 * sum ? 1 : 0; }
        /// <summary>Pure magenta means that nobody has seen what is there, because our own window lay over it.</summary>
        static bool Covered(View v, double x, double y, double size, double u) { int n = Math.Max(1, (int)(size / Math.Max(1.5, 2 * u))); float[] c = v.Cut(x, y, size, size, n, n); for (int i = 0; i < c.Length; i += 3) if (c[i] > 250 && c[i + 1] < 5 && c[i + 2] > 250) return true; return false; }
        /// <summary>1 or 2: the number of the weapon set at the start of the box, 0 when not certain. far: how many pixels it may lie higher or lower. how: how well it fits.</summary>
        static int Sign(View v, double x, double y, double u, int far, out float how)
        {
            float one = 0, two = 0; for (int b = -far; b <= far; b++) for (int a = -1; a < 2; a++) { float[] c = Mark.Grey(v, x + a, y + b, u, 12, 14, 2); one = Math.Max(one, Art.One.Like(c)); two = Math.Max(two, Art.Two.Like(c)); }
            how = Math.Max(one, two); return how < 0.82f || Math.Abs(one - two) < 0.12f ? 0 : one > two ? 1 : 2;
        }

        /// <summary>Compares the middle of a socket with the pictures of all gems. k: how much of a picture is seen, in pixels of the screen.</summary>
        static Match Gem(View v, double x, double y, double k) { return Nearest(v, x, y, k, Art.Gems); }
        static Match Nearest(View v, double x, double y, double k, Store.Group g)
        {
            const int S = Art.S; float[] all = new float[g.Names.Length]; Best(v.Cut(x - k / 2, y - k / 2, k, k, S, S), Art.Out, g.Pixels, g, S * S, null, all); int[] few = new int[all.Length]; for (int i = 0; i < few.Length; i++) few[i] = i; Array.Sort(all, few); Array.Reverse(few); Array.Resize(ref few, Math.Min(16, few.Length));
            Match m = new Match(); m.Score = -1; for (int i = 0; i < 9; i++) { Match n = Best(v.Cut(x - k / 2 + (i % 3 - 1) * 0.8, y - k / 2 + (i / 3 - 1) * 0.8, k, k, S, S), Art.Out, g.Pixels, g, S * S, few, null); if (n.Score > m.Score) m = n; } return m;      // perhaps half a pixel beside it
        }

        // ---- folded rows -----------------------------------------------------------------------------------------------

        /// <summary>
        /// A folded row has no name and no level, but the picture of the skill, small sockets and the box with the weapon set. The box also tells where the rows are, and the arrow at the left whether they are folded. lines: the rows with a level.
        /// The skill is known by its picture: from the game's files, or because its name could be read once since the program runs. An open row whose level is too small to be read is found here too.
        /// </summary>
        static void Folded(View v, double u, List<int> lines, int[] shift, Seen s, StringBuilder log)
        {
            int dx = shift == null ? 0 : shift[0], rows = 0, known = 0, n = 435; float how; float[] c = Mark.Grey(v, 604 * u + dx, (238 + n) * u, u, 12, n, 2), part = new float[12 * 14];
            for (int j = 0; j < n - 14; j++)
            {
                Array.Copy(c, j * 12, part, 0, part.Length); if (Art.One.Like(part) < 0.7f && Art.Two.Like(part) < 0.7f) continue;      // one strip with all the signs in it, 2 pixels to a square
                double y = (238 + j * 2 + 14) * u, best = y; int set = 0; float most = 0; for (double z = y - 2; z < y + 5 * u + 2; z += 0.5) { int k = Sign(v, 604 * u + dx, z, u, 0, out how); if (k > 0 && how > most) { most = how; best = z; set = k; } }
                if (set == 0) continue; j += 20; if (lines.Exists(delegate(int l) { return Math.Abs(l - 12.5 * u - best) < 12 * u; })) continue;
                float up = 0, down = 0; for (int i = 0; i < 9; i++) { float[] a = Mark.Grey(v, 94 * u + dx + i % 3 - 1, best + 0.5 * u + i / 3 - 1, u, 8, 11, 2); up = Math.Max(up, Art.Up.Like(a)); down = Math.Max(down, Art.Down.Like(a)); }
                bool folded = down > 0.8f && down > up + 0.1f; if (!folded && (up < 0.8f || up < down + 0.1f)) { if (log != null) log.AppendLine("a row at " + best.ToString("0.0", CultureInfo.InvariantCulture) + ", its arrow can't be seen: up " + up.ToString("0.00", CultureInfo.InvariantCulture) + " down " + down.ToString("0.00", CultureInfo.InvariantCulture)); continue; }
                if (folded) rows++; string name = Art.Which(v, best + 1.5 * u, shift, u, log); if (log != null) log.AppendLine((folded ? "folded row at " : "open row without a level at ") + best.ToString("0.0", CultureInfo.InvariantCulture) + ": " + (name.Length > 0 ? name : "?") + ", weapon set " + set);
                if (name.Length == 0 || s.Gems.Exists(delegate(GemHave g) { return g.Name == name; })) continue; GemHave h = new GemHave(); h.Name = name; h.From = Sources.Screen; h.At = DateTime.Now; s.Gems.Add(h);
                if (folded) { known++; h.Set = set; Places(v, u, foldedAt, dx, best, 0.69, 0.8, null, h, log); } else Sockets(v, u, (int)Math.Round(best + 12.5 * u), ref shift, h, log);
            }
            if (rows > 0) s.Why += " folded rows " + rows + (known < rows ? ", " + (rows - known) + " unknown" : "");
        }
        /// <summary>The picture at the left of a row in 16 x 16 pixels. y: its middle.</summary>
        static float[] Icon(View v, double y, int[] shift, double u) { double k = 46 * u; return v.Cut(163.8 * u + (shift == null ? 0 : shift[0]) - k / 2, y - k / 2, k, k, Art.S, Art.S); }

        /// <summary>A part of the window that always looks the same, in small squares. 1 = the same, 0 = nothing alike, no matter how bright the screen is.</summary>
        sealed class Mark
        {
            readonly float[] p; float[][] halves; public Mark(BinaryReader r) { byte[] b = r.ReadBytes(r.ReadByte() * r.ReadByte()); float[] a = new float[b.Length]; for (int i = 0; i < a.Length; i++) a[i] = b[i]; p = Even(a, null); }
            static float[] Even(float[] a, bool[] only) { double mean = 0, all = 0; int n = 0; for (int i = 0; i < a.Length; i++) if (only == null || only[i]) { mean += a[i]; n++; } mean /= n; for (int i = 0; i < a.Length; i++) if (only == null || only[i]) all += (a[i] - mean) * (a[i] - mean); all = Math.Sqrt(all + 1e-6); float[] o = new float[a.Length]; for (int i = 0; i < a.Length; i++) if (only == null || only[i]) o[i] = (float)((a[i] - mean) / all); return o; }
            static float Sum(float[] a, float[] b) { float s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * b[i]; return s; }
            /// <summary>Brightness of the area around x, y in nx times ny squares, each cell pixels wide on a screen 1440 pixels high.</summary>
            public static float[] Grey(View v, double x, double y, double u, int nx, int ny, double cell) { double k = cell * u; float[] c = v.Cut(x - nx * k / 2, y - ny * k / 2, nx * k, ny * k, nx, ny), o = new float[nx * ny]; for (int i = 0; i < o.Length; i++) o[i] = (c[i * 3] + c[i * 3 + 1] + c[i * 3 + 2]) / 3; return o; }
            public float Like(float[] c) { return Sum(Even(c, null), p); }
            /// <summary>Only the metal ring, whatever lies in it: the worst of its four halves, because it must be in sight all around.</summary>
            public float Ring(float[] c)
            {
                if (halves == null) { float[][] h = new float[4][]; for (int i = 0; i < 4; i++) h[i] = Even(p, Art.Metal[i]); halves = h; } float worst = 1; for (int i = 0; i < 4; i++) worst = Math.Min(worst, Sum(Even(c, Art.Metal[i]), halves[i]));
                return worst;
            }
            /// <summary>How strong the pattern is, in steps of brightness.</summary>
            public static double Spread(float[] c, bool[] only) { double sum = 0, all = 0; int n = 0; for (int i = 0; i < c.Length; i++) if (only == null || only[i]) { sum += c[i]; all += c[i] * c[i]; n++; } return Math.Sqrt(Math.Max(0, all / n - sum / n * sum / n)); }
        }

        /// <summary>The pictures of all gems as they lie in a socket, those of the skills, and the places without a gem. Made by tools/make-sockets.py, unpacked when first needed.</summary>
        static class Art
        {
            public const int S = 16; public static readonly bool[] Out = new bool[S * S]; public static readonly Store.Group Gems, Skills; public static readonly string[][] Names, Called; public static readonly Mark Empty, Points, Closed, One, Two, Small, Up, Down; public static readonly Mark[] Gaps = new Mark[6]; public static readonly bool[][] Metal = new bool[4][];      // Out: what the ring hides. Metal: upper, lower, left and right half of the ring. Names: of each gem's picture, Called: of each skill's picture
            static readonly Dictionary<string, float[]> learned = new Dictionary<string, float[]>();
            static Art()
            {
                for (int i = 0; i < S * S; i++) Out[i] = Far(i, S) * 44 / S > 19.5; for (int h = 0; h < 4; h++) { Metal[h] = new bool[400]; for (int i = 0; i < 400; i++) { double d = Far(i, 20) * 4; Metal[h][i] = d > 23 && d < 36 && (h == 0 ? i / 20 < 10 : h == 1 ? i / 20 > 9 : h == 2 ? i % 20 < 10 : i % 20 > 9); } }
                using (MemoryStream m = Game.Raw("sockets")) using (BinaryReader r = new BinaryReader(m, Encoding.UTF8))
                {
                    if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "SOCK" || r.ReadByte() != 1 || r.ReadByte() != S) throw new InvalidDataException("sockets.gz"); Gems = Sheet(r, out Names); Skills = Sheet(r, out Called);
                    Empty = new Mark(r); Points = new Mark(r); Closed = new Mark(r); for (int i = 0; i < 6; i++) Gaps[i] = new Mark(r); One = new Mark(r); Two = new Mark(r); Small = new Mark(r); Up = new Mark(r); Down = new Mark(r);
                }
            }
            static double Far(int i, int n) { double a = i % n - (n - 1) / 2.0, b = i / n - (n - 1) / 2.0; return Math.Sqrt(a * a + b * b); }
            static Store.Group Sheet(BinaryReader r, out string[][] names)
            {
                Store.Group g = new Store.Group(); int n = r.ReadUInt16(), across = r.ReadByte(); g.W = g.H = 1; g.Names = new string[n]; names = new string[n][]; g.Pixels = new byte[n * S * S * 3];
                for (int i = 0; i < n; i++) { names[i] = new string[r.ReadByte()]; for (int k = 0; k < names[i].Length; k++) names[i][k] = Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte())); g.Names[i] = names[i].Length > 0 ? names[i][0] : "no name " + i; }
                using (MemoryStream m = new MemoryStream(r.ReadBytes(r.ReadInt32()))) using (Bitmap b = new Bitmap(m))
                {
                    BitmapData l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                    try { for (int i = 0; i < n; i++) for (int y = 0; y < S; y++) Marshal.Copy(new IntPtr(l.Scan0.ToInt64() + (long)(i / across * S + y) * l.Stride + i % across * S * 3), g.Pixels, (i * S + y) * S * 3, S * 3); } finally { b.UnlockBits(l); }
                }
                return g;
            }

            /// <summary>Remembers the small picture of a skill whose name could be read, only as long as the program runs.</summary>
            public static void Learn(string name, float[] icon) { lock (learned) learned[name] = icon; }
            /// <summary>The skill whose picture stands at the left of a row, "" when not certain.</summary>
            public static string Which(View v, double y, int[] shift, double u, StringBuilder log)
            {
                Match m = Nearest(v, 163.8 * u + (shift == null ? 0 : shift[0]), y, 46 * u, Skills); string name = Same(m) && Called[m.At].Length == 1 ? Called[m.At][0] : "", mine = ""; float first = 0, second = 0;
                float[][] now = new float[9][]; for (int i = 0; i < 9; i++) now[i] = Icon(v, y + i / 3 - 1, new int[] { (shift == null ? 0 : shift[0]) + i % 3 - 1 }, u);
                lock (learned) foreach (KeyValuePair<string, float[]> p in learned) { float best = 0; for (int i = 0; i < 9; i++) best = Math.Max(best, Like(now[i], p.Value)); if (best > first) { second = first; first = best; mine = p.Key; } else if (best > second) second = best; }
                if (log != null) log.AppendLine("skill picture " + m + (mine.Length > 0 ? ", seen before: " + mine + " " + first.ToString("0.000", CultureInfo.InvariantCulture) : "")); return first >= 0.96f && first - second >= 0.03f && (first >= m.Score || name == mine) ? mine : name;
            }
            static float Like(float[] a, float[] b) { double x = 0, y = 0, xx = 0, yy = 0, xy = 0; int n = 0; for (int i = 0; i < a.Length; i++) if (!Out[i / 3]) { x += a[i]; y += b[i]; xx += a[i] * a[i]; yy += b[i] * b[i]; xy += a[i] * b[i]; n++; } return (float)((xy - x * y / n) / Math.Sqrt((xx - x * x / n) * (yy - y * y / n) + 1e-6)); }
        }
    }
}
