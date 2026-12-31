using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;

namespace BuildGuide
{
    /// <summary>
    /// The part of Look that reads the points of the passive tree. First it finds where the tree lies in the picture and how far he has zoomed: many round things in the picture have to lie where the game has its points.
    /// Then it looks at the ring around each point. The game draws the ring over everything that glows, so it can always be read: gold is taken, orange can be taken next, grey is neither.
    /// What is covered, half outside or not clear stays out: nobody knows about it then.
    /// </summary>
    static partial class Look
    {
        const double Far = 0.1;      // zoomed out all the way: pixels for one unit of the tree, on a screen of 1440 lines 0.144
        sealed class Dot0 { public double X, Y; }
        static Game.Node[] main;      // the points everybody can see
        static Game.Node[] Main()
        {
            if (main != null) return main; List<Game.Node> l = new List<Game.Node>(); foreach (Game.Node n in Game.Nodes) if (n.Asc.Length == 0 && !n.Quest && n.Type != 5 && !n.Id.StartsWith("oracle_", StringComparison.Ordinal) && !n.Id.StartsWith("voices_", StringComparison.Ordinal)) l.Add(n); return main = l.ToArray();
        }
        /// <summary>Sums of all values up and left of a place, so that the average of any box costs four looks.</summary>
        sealed class Sums
        {
            public readonly int W, H; readonly int[] a; public Sums(int w, int h) { W = w; H = h; a = new int[(w + 1) * (h + 1)]; }
            public void Row(int y, int[] v) { int s = 0, i = (y + 1) * (W + 1) + 1, up = i - W - 1; for (int x = 0; x < W; x++) { s += v[x]; a[i + x] = a[up + x] + s; } }
            /// <summary>The sum of the square around a place, r to each side. The square has to lie inside.</summary>
            public int Box(int x, int y, int r) { int o = (y - r) * (W + 1) + x, p = o + (2 * r + 1) * (W + 1); return a[p + r + 1] - a[o + r + 1] - a[p - r] + a[o - r]; }
            public double Mean(int x0, int y0, int x1, int y1) { if (x0 < 0) x0 = 0; if (y0 < 0) y0 = 0; if (x1 > W) x1 = W; if (y1 > H) y1 = H; int n = (x1 - x0) * (y1 - y0); return n <= 0 ? 0 : (double)(a[y1 * (W + 1) + x1] - a[y0 * (W + 1) + x1] - a[y1 * (W + 1) + x0] + a[y0 * (W + 1) + x0]) / n; }
        }

        static void Nodes(Bitmap game, double u, Seen s, StringBuilder log)
        {
            View v = new View(game, 0, 0, game.Width, (int)(1116 * u)); int w = v.X1, h = v.Y1; if (h < 1100 * u || v.Unseen(0, 600 * u, 60, 40) && v.Unseen(w / 2, 600 * u, 60, 40) && v.Unseen(w - 60, 900 * u, 60, 40)) return; Sums light = new Sums(w, h); int[] row = new int[w];
            for (int y = 0; y < h; y++) { for (int x = 0; x < w; x++) { int c = v.At(x, y); int b = c & 255, g = c >> 8 & 255, r = c >> 16; row[x] = r == 255 && g == 0 && b == 255 ? 0 : Math.Min(150, Math.Max(r, Math.Max(g, b))); } light.Row(y, row); }
            double[] at = Place(light, v, u, w, log); if (at == null) { s.Why += " points not found"; return; } double k = at[0], tx = at[1], ty = at[2]; s.Zoom = k / (Far * u * 1.44);

            // how bright the screen is: most points are grey, and those have the same grey everywhere
            List<Hoop> rings = new List<Hoop>(); List<double> grey = new List<double>(); foreach (Game.Node n in Main())
            {
                double x = n.X * k + tx, y = n.Y * k + ty, z = 112 * k + 2; if (x < z || x > w - z || y < 84 * u + z || y > h - z || x > w - 330 * u - z && y < 362 * u + z || Math.Abs(x - w / 2.0) < 440 * u && y < 100 * u + z) continue; Hoop r = Around(v, n, x, y, k); if (r == null) continue; rings.Add(r); if ((n.Type == 0 || n.Type == 6) && r.G > r.R * 0.86 && r.R < 90) grey.Add(r.G);
            }
            grey.Sort(); double gain = grey.Count < 12 ? 1 : grey[grey.Count / 2] / 45; if (gain < 0.7 || gain > 1.5) { s.Why += " points too " + (gain < 1 ? "dark" : "bright"); return; }
            int yes = 0, no = 0, open = 0; foreach (Hoop r in rings)
            {
                double red = r.R / gain, green = r.G / gain, hue = green / Math.Max(1, red), gold = r.N.Type == 1 ? 104 : r.N.Type == 2 ? 84 : r.N.Type == 3 ? 95 : 91, dull = r.N.Type == 1 ? 60 : r.N.Type == 2 ? 55 : r.N.Type == 3 ? 47 : 45, half = (gold + dull) / 2, room = (gold - dull) * 0.14; int state = -1, set = 0;
                if (r.Even < 0.66) { open++; continue; }
                if (hue >= 0.75 && hue <= 0.98 && green > half + room && red > green) state = 1; else if (hue >= 0.80 && green < half - room) state = 0; else if (hue >= 0.52 && hue <= 0.725 && red > dull * 1.1) state = 0;
                else if (hue > 1.12 && green > gold * 0.8) { state = 1; set = 2; } else if (hue < 0.46 && red > gold) { state = 1; set = 1; }      // points for one weapon set only: nobody has had a picture of them yet, so Guide believes it only when the game's own counters say the same
                if (state < 0) { open++; continue; } s.Nodes[r.N.Num] = state == 1; if (state == 0) { no++; continue; } yes++; if (set > 0) s.Sets[r.N.Num] = set; if (r.N.Type == 6) { string p = Pick(v, r.X, r.Y, k); if (p.Length > 0) s.Picks[r.N.Num] = p; }
            }
            if (yes > 160 || yes > no) { s.Nodes.Clear(); s.Sets.Clear(); s.Picks.Clear(); s.Why += " points make no sense: " + yes + " of " + (yes + no); return; } s.NodesSeen = true; Lines(v, k, tx, ty, gain, s);
            s.Why += " points " + yes + " taken, " + no + " not, " + open + " unclear, zoom " + s.Zoom.ToString("0.00", CultureInfo.InvariantCulture); if (log != null) log.AppendLine("points of the tree: scale " + k.ToString("0.00000", CultureInfo.InvariantCulture) + " at " + tx.ToString("0.0", CultureInfo.InvariantCulture) + ", " + ty.ToString("0.0", CultureInfo.InvariantCulture) + ", light " + gain.ToString("0.00", CultureInfo.InvariantCulture) + ", taken " + yes + ", not " + no + ", unclear " + open);
        }

        // ---- where the tree lies ----------------------------------------------------------------------------------
        static double lastZoom = 1;
        /// <summary>Scale and place of the tree, or null.</summary>
        static double[] Place(Sums light, View v, double u, int w, StringBuilder log)
        {
            double all = Far * u * 1.44; List<Dot0> far = Spots0(light, u, w, 1); double[] c0 = Rough(far, all, 4 * u, 420, w, u), r = c0 == null ? null : Fine(light, u, w, c0, 1, far, 0.55); if (r != null) { lastZoom = 1; return r; }
            List<double> z = new List<double>(); if (lastZoom > 1.02) z.Add(lastZoom); for (double q = 1; q < 9; q *= 1.1) z.Add(q); double[] best = null; double most = 0;
            foreach (double q in z)
            {
                List<Dot0> d = q == 1 ? far : Spots0(light, u, w, q); if (d.Count < 12) continue; for (int i = -5; i <= 5; i++) { double[] c = Rough(d, all * q * (1 + i * 0.01), 6 * q * u, 45, w, u); if (c == null || c[3] < 7 || c[3] < most * 0.8) continue; if (Fine(light, u, w, c, q, d, 0.35) == null) continue; double[] f = Fine(light, u, w, c, c[0] / all); if (f == null) continue; if (f[3] > 0.72) { lastZoom = f[0] / all; return f; } if (c[3] > most) most = c[3]; if (best == null || f[3] > best[3]) best = f; }
            }
            if (best != null) lastZoom = best[0] / all; return best;
        }
        /// <summary>Round things of the size of a small point: brighter in the middle than around it. zoom: the picture is made smaller by so much first, so a point always has the same size.</summary>
        static List<Dot0> Spots0(Sums light, double u, int w, double zoom)
        {
            double f = zoom * u; int nx = (int)(w / f), ny = (int)(light.H / f); Sums small = new Sums(nx, ny); int[] row = new int[nx]; for (int y = 0; y < ny; y++) { int a = (int)(y * f), b = Math.Max(a + 1, (int)((y + 1) * f)); for (int x = 0; x < nx; x++) { int c = (int)(x * f); row[x] = (int)(light.Mean(c, a, Math.Max(c + 1, (int)((x + 1) * f)), b) * 8); } small.Row(y, row); }
            float[] d = new float[nx * ny]; for (int y = 0; y < ny; y++) 
            {
                bool inside = y >= 10 && y < ny - 10; for (int x = 0; x < nx; x++) d[y * nx + x] = inside && x >= 10 && x < nx - 10 ? (small.Box(x, y, 5) / 121f - small.Box(x, y, 10) / 441f) / 8 : (float)((small.Mean(x - 5, y - 5, x + 6, y + 6) - small.Mean(x - 10, y - 10, x + 11, y + 11)) / 8);
            }
            List<Dot0> l = new List<Dot0>();
            for (int y = 4; y < ny - 4; y++) for (int x = 4; x < nx - 4; x++)
            {
                float m = d[y * nx + x]; if (m <= 7) continue; double px = (x + 0.5) * f, py = (y + 0.5) * f; if (py < 90 * u || px > w - 330 * u && py < 370 * u) continue; bool top = true; for (int j = -4; j <= 4 && top; j++) for (int i = -4; i <= 4; i++) { float o = d[(y + j) * nx + x + i]; if (o > m || o == m && (j < 0 || j == 0 && i < 0)) { top = false; break; } }
                if (top) l.Add(new Dot0 { X = px, Y = py });
            }
            return l;
        }
        static int[] votes = new int[0]; static float[] nearX = new float[0], nearY = new float[0];
        /// <summary>Each round thing can be any point of the tree: each pair gives one place for the tree, and the place most of them agree on is the right one. Returns scale, x, y and how many agree.</summary>
        static double[] Rough(List<Dot0> dots, double k, double bin, int max, int w, double u)
        {
            List<Dot0> d = new List<Dot0>(dots); double mx = w / 2.0, my = 610 * u; if (d.Count > max) { d.Sort(delegate(Dot0 a, Dot0 b) { return ((a.X - mx) * (a.X - mx) + (a.Y - my) * (a.Y - my)).CompareTo((b.X - mx) * (b.X - mx) + (b.Y - my) * (b.Y - my)); }); d.RemoveRange(max, d.Count - max); }
            const double Edge = 13200; int nx = (int)((2 * Edge * k + w) / bin) + 3, ny = (int)((2 * Edge * k + 1120 * u) / bin) + 3; if (votes.Length < nx * ny) votes = new int[nx * ny]; else Array.Clear(votes, 0, nx * ny); int most = 0, at = 0; double ox = Edge * k, oy = Edge * k; Game.Node[] nodes = Main(); int count = nodes.Length;
            if (nearX.Length < count) { nearX = new float[count]; nearY = new float[count]; } float[] ax = nearX, ay = nearY; int[] all = votes; for (int j = 0; j < count; j++) { ax[j] = (float)((ox - nodes[j].X * k) / bin); ay[j] = (float)((oy - nodes[j].Y * k) / bin); }      // this runs up to a hundred million times, so everything that stays the same is worked out before
            foreach (Dot0 p in d) { float px = (float)(p.X / bin), py = (float)(p.Y / bin); for (int j = 0; j < count; j++) { int i = (int)(ay[j] + py) * nx + (int)(ax[j] + px), c = ++all[i]; if (c > most) { most = c; at = i; } } }
            return most < 5 ? null : new double[] { k, (at % nx + 0.5) * bin - ox, (at / nx + 0.5) * bin - oy, most };
        }
        /// <summary>The exact place: the straight line through all pairs of a round thing and the point it lies on. The last value says how many of the points that should be in the picture are there; null when it is hardly more than half: by chance it is one in fifty.</summary>
        static double[] Fine(Sums light, double u, int w, double[] c, double zoom) { return c == null ? null : Fine(light, u, w, c, zoom, Spots0(light, u, w, zoom), 0.55); }
        /// <summary>The same with round things that are known already. Finding them takes most of the time, so a place is first tried with those of a zoom close by.</summary>
        static double[] Fine(Sums light, double u, int w, double[] c, double zoom, List<Dot0> d, double enough)
        {
            double f = zoom * u, k = c[0], tx = c[1], ty = c[2], part = 0; int side = (int)Math.Max(8, 12 * f); Dictionary<long, List<Dot0>> grid = new Dictionary<long, List<Dot0>>(); foreach (Dot0 p in d) { long q = (long)(p.Y / side) * 100000 + (long)(p.X / side); List<Dot0> l; if (!grid.TryGetValue(q, out l)) grid[q] = l = new List<Dot0>(); l.Add(p); }
            foreach (double near in new double[] { 6, 4, 2.5, 2 })
            {
                double sx = 0, sy = 0, su = 0, sv = 0, uu = 0, ux = 0; int n = 0, all = 0; foreach (Game.Node g in Main())
                {
                    double x = g.X * k + tx, y = g.Y * k + ty; if (x < 14 * f || x > w - 14 * f || y < 100 * u + 14 * f || y > light.H - 14 * f || x > w - 350 * u && y < 390 * u || Math.Abs(x - w / 2.0) < 440 * u && y < 330 * u) continue; all++; double best = near * f * near * f; Dot0 hit = null; long gx = (long)(x / side), gy = (long)(y / side);
                    for (long j = gy - 1; j <= gy + 1; j++) for (long i = gx - 1; i <= gx + 1; i++) { List<Dot0> l; if (!grid.TryGetValue(j * 100000 + i, out l)) continue; foreach (Dot0 p in l) { double e = (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y); if (e < best) { best = e; hit = p; } } }
                    if (hit == null) continue; n++; sx += hit.X; sy += hit.Y; su += g.X; sv += g.Y; uu += (double)g.X * g.X + (double)g.Y * g.Y; ux += g.X * hit.X + g.Y * hit.Y;
                }
                if (n < 10) return null; double under = uu - su * su / n - sv * sv / n; if (under < 1) return null; k = (ux - su * sx / n - sv * sy / n) / under; tx = (sx - k * su) / n; ty = (sy - k * sv) / n; part = (double)n / Math.Max(1, all); if (k < c[0] * 0.95 || k > c[0] * 1.05) return null;
            }
            return part < enough ? null : new double[] { k, tx, ty, part };
        }

        // ---- one point ----------------------------------------------------------------------------------------------
        /// <summary>The colour of the ring. Even: how much of the ring has that brightness. Lines that end at it, and things that lie over it, have another one.</summary>
        sealed class Hoop { public Game.Node N; public double X, Y, R, G, B, Even; }
        static Hoop Around(View v, Game.Node n, double x, double y, double k)
        {
            double from = n.Type == 1 ? 61 : n.Type == 2 ? 84 : n.Type == 3 ? 52 : 36, to = n.Type == 1 ? 69 : n.Type == 2 ? 100 : n.Type == 3 ? 59 : 44; const int Ways = 40; double[] r = new double[Ways], g = new double[Ways], b = new double[Ways]; double step = Math.Min(4, Math.Max(1, (to - from) / 3 * 1));
            for (int i = 0; i < Ways; i++)
            {
                double c = Math.Cos(i * 2 * Math.PI / Ways), s = Math.Sin(i * 2 * Math.PI / Ways); int m = 0; for (double q = from; q <= to + 0.01; q += step) { double e, f, h; if (!v.Soft(x + c * q * k - 0.5, y + s * q * k - 0.5, out e, out f, out h)) return null; r[i] += e; g[i] += f; b[i] += h; m++; } r[i] /= m; g[i] /= m; b[i] /= m;
            }
            double[] one = (double[])g.Clone(); Array.Sort(r); Array.Sort(g); Array.Sort(b); Hoop o = new Hoop { N = n, X = x, Y = y, R = (r[Ways / 2 - 1] + r[Ways / 2]) / 2, G = (g[Ways / 2 - 1] + g[Ways / 2]) / 2, B = (b[Ways / 2 - 1] + b[Ways / 2]) / 2 }; int like = 0; foreach (double q in one) if (Math.Abs(q - o.G) < 0.3 * o.G + 5) like++; o.Even = (double)like / Ways; return o;
        }
        /// <summary>The cross in an attribute point: red, green or blue. "" when it isn't clear.</summary>
        static string Pick(View v, double x, double y, double k)
        {
            double r = 0, g = 0, b = 0; for (double j = -22; j <= 22; j += 2) for (double i = -22; i <= 22; i += 2) { double e, f, h; if (i * i + j * j > 484 || !v.Soft(x + i * k - 0.5, y + j * k - 0.5, out e, out f, out h)) continue; double low = Math.Min(e, Math.Min(f, h)); r += e - low; g += f - low; b += h - low; }
            double most = Math.Max(r, Math.Max(g, b)), next = r + g + b - most - Math.Min(r, Math.Min(g, b)); return most < 9000 * 0.6 || next > most * 0.62 ? "" : most == r ? "Strength" : most == g ? "Dexterity" : "Intelligence";
        }
        /// <summary>The lines between taken points: nearly white for normal ones, red or green when they count for one weapon set only.</summary>
        static void Lines(View v, double k, double tx, double ty, double gain, Seen s)
        {
            foreach (KeyValuePair<int, bool> p in new List<KeyValuePair<int, bool>>(s.Nodes))
            {
                if (!p.Value || s.Sets.ContainsKey(p.Key)) continue; Game.Node a = Game.NodeOf(p.Key); int red = 0, green = 0, plain = 0; foreach (Game.Node o in a.Links)
                {
                    bool on; if (!s.Nodes.TryGetValue(o.Num, out on) || !on) continue; int i = Edge(a, o); if (i != 0) continue; double dx = o.X - a.X, dy = o.Y - a.Y, d = Math.Sqrt(dx * dx + dy * dy); int r0 = 0, g0 = 0, n = 0; for (double q = 0.35; q <= 0.66; q += 0.05)      // straight ones are enough
                    {
                        double br = 0, bg = 0, bb = 0; for (int side = -2; side <= 2; side++) { double e, f, h, off = side * 4; if (!v.Soft((a.X + dx * q - dy / d * off) * k + tx - 0.5, (a.Y + dy * q + dx / d * off) * k + ty - 0.5, out e, out f, out h)) continue; if (e + f + h > br + bg + bb) { br = e; bg = f; bb = h; } } n++; if (br > 130 * gain && bg < br * 0.5) r0++; if (bg > 110 * gain && bg > br * 1.15) g0++;
                    }
                    if (r0 * 3 > n * 2) red++; else if (g0 * 3 > n * 2) green++; else plain++;
                }
                if (red > 0 && green == 0 && plain == 0) s.Sets[p.Key] = 1; else if (green > 0 && red == 0 && plain == 0) s.Sets[p.Key] = 2;
            }
        }
        static Dictionary<long, int> bends;
        static int Edge(Game.Node a, Game.Node b)
        {
            if (bends == null) { Dictionary<long, int> d = new Dictionary<long, int>(); for (int i = 0; i < Game.Edges.Count; i++) { Game.Node[] e = Game.Edges[i]; d[Math.Min(e[0].Num, e[1].Num) * 100000L + Math.Max(e[0].Num, e[1].Num)] = Game.Bends[i]; } bends = d; } int v; return bends.TryGetValue(Math.Min(a.Num, b.Num) * 100000L + Math.Max(a.Num, b.Num), out v) ? v : 0;
        }
    }
}
