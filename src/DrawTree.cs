using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BuildGuide
{
    /// <summary>
    /// The tab "Tree": a cut-out of the passive tree around the next point, and the next three points in words. What doesn't move is drawn
    /// once into a picture with a border around it, so dragging only shifts that picture.
    /// </summary>
    sealed partial class Overlay
    {
        const float MapTall = 316, Near0 = 0.17f; static Color Ground, Path, Knot, Taken, Ahead;
        public static void TreeColours() { Ground = Blend(Surface, Color.Black, 0.45f); Path = Blend(Surface, Color.White, 0.17f); Knot = Blend(Surface, Color.White, 0.25f); Taken = Blend(Hex(0xE0A83C), Gold, 0.35f); Ahead = Blend(Surface, Color.White, 0.52f); }
        PointF eye; float zoom = Near0; bool follow = true, fitted = true; PointF eyeAt; Game.Node picked, over;      // eye: what is in the middle, in the game's units. zoom: units per pixel at size 1. follow: stay with the next point. fitted: so far away that the next three are in the picture, until he zooms
        sealed class Stop { public Step Step; public Game.Node Node; public bool Can; }
        readonly List<Stop> coming = new List<Stop>(); readonly HashSet<int> have = new HashSet<int>(), ahead = new HashSet<int>(), strange = new HashSet<int>(); Swaps swap = new Swaps(); long treeSum; RectangleF map;      // strange: points he has that the build doesn’t, in red

        /// <summary>Which points he has, which three come next and which later. Points of the time after the big change are left out until then: they are another tree.</summary>
        void Points()
        {
            coming.Clear(); have.Clear(); ahead.Clear(); int end = guide.Build.Respec != null && Far < guide.Build.Respec.Level ? guide.Build.Respec.Level : int.MaxValue, shown = 0;
            foreach (string id in me.Points.Keys) { Game.Node n = Game.NodeOf(id); if (n != null) have.Add(n.Num); } HashSet<int> seen = new HashSet<int>();      // for points of the build the guide knows better: it also counts ticks and refunds
            for (int pass = 0; pass < 3; pass++) foreach (Step s in guide.Steps)
            {
                if (s.Take == null) continue; Game.Node n = Game.NodeOf(s.Take.Node); if (n == null) continue; State st = guide.StateOf(s); int turn = st == State.Now ? 0 : s.Take.Trial > 0 && s.Level <= me.Level ? 2 : 1;      // what he can take now comes first, also right after a trial. What waits for a trial comes last
                if (pass == 0) { if (seen.Add(n.Num)) have.Remove(n.Num); if (st == State.Done || st == State.Replaced) { if (s.Take.Out) have.Remove(n.Num); else have.Add(n.Num); continue; } } if (st != State.Now && st != State.Later || turn != pass) continue;
                if (shown < 3 || s.Take.Out && st == State.Now) { Stop c = new Stop(); c.Step = s; c.Node = n; c.Can = st == State.Now; coming.Add(c); shown++; } else if (!s.Take.Out && s.Level < end) ahead.Add(n.Num);
            }
            strange.Clear(); swap = guide.Swap; foreach (Game.Node n in swap.Wrong) strange.Add(n.Num); foreach (Game.Node n in swap.Crown) strange.Add(n.Num);
            List<Move> first = swap.Back > 0 && !swap.Wait ? swap.Moves : swap.CrownMoves; if (first.Count > 0 && !coming.Exists(delegate(Stop c) { return c.Can; }))      // no point to spend: then the next thing is to give one back
            {
                foreach (Stop c in coming) if (!c.Step.Take.Out && c.Step.Level < end) ahead.Add(c.Node.Num); coming.Clear();
                foreach (Move m in first) { if (!m.Out || coming.Count == 3) continue; Stop c = new Stop(); c.Node = m.Node; c.Can = true; Step s = c.Step = new Step(); s.Kind = Kind.Refund; s.Take = new Take(); s.Take.Node = m.Node.Num; s.Take.Id = m.Node.Id; s.Take.Out = true; coming.Add(c); }
            }
            treeSum = 7; foreach (int n in strange) treeSum += n * 15485863L; foreach (int n in have) treeSum += n * 7919L; foreach (int n in ahead) treeSum += n * 104729L;
        }
        /// <summary>The next three points in one picture. One that is too far away for that, like an ascendancy point, stays outside.</summary>
        void Frame()
        {
            if (!follow || coming.Count == 0) return; float x0 = 0, x1 = 0, y0 = 0, y1 = 0, z = 0; if (!fitted) { eye = new PointF(coming[0].Node.X, coming[0].Node.Y); return; }
            if (swap.Wrong.Count > 0 && !coming.Exists(delegate(Stop c) { return c.Can; }))      // nothing to do on the tree now: then all the red ones
            {
                x0 = y0 = float.MaxValue; x1 = y1 = float.MinValue; foreach (Game.Node a in swap.Wrong) { x0 = Math.Min(x0, a.X); x1 = Math.Max(x1, a.X); y0 = Math.Min(y0, a.Y); y1 = Math.Max(y1, a.Y); }
                eye = new PointF((x0 + x1) / 2, (y0 + y1) / 2); zoom = Settings.Between(Math.Min((map.Width / u - 60) / Math.Max(1, x1 - x0), (map.Height / u - 60) / Math.Max(1, y1 - y0)), 0.02f, Near0); return;
            }
            for (int n = Math.Min(3, coming.Count); n > 0; n--)
            {
                x0 = y0 = float.MaxValue; x1 = y1 = float.MinValue; for (int i = 0; i < n; i++) { Game.Node a = coming[i].Node; x0 = Math.Min(x0, a.X); x1 = Math.Max(x1, a.X); y0 = Math.Min(y0, a.Y); y1 = Math.Max(y1, a.Y); }
                z = Math.Min((map.Width / u - 128) / Math.Max(1, x1 - x0), (map.Height / u - 92) / Math.Max(1, y1 - y0)); if (z >= 0.065f) break;
            }
            eye = new PointF((x0 + x1) / 2, (y0 + y1) / 2); zoom = Math.Min(Near0, z);
        }

        float TreeTab(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; if (!paint) Points(); y += 2 * u; float tall = Math.Min(MapTall * u, Math.Max(140 * u, Tallest(Home) - y - 240 * u)); map = new RectangleF(x, y, w, tall); if (!paint) Frame(); Map(); y += tall + 7 * u;
            float k = Key("Taken", Taken, x, y); k = Key("Next", Color.White, k, y); k = Key("Later", Ahead, k, y); if (strange.Count > 0) Key("Not in the build", Red, k, y); else if (coming.Exists(delegate(Stop c) { return c.Step.Take.Out; })) Key("Refund", Orange, k, y); string from = me.PointsFrom.Length > 0 ? Source(me.PointsFrom, me.PointsAt) : "No points seen yet"; PutRight(from, 13, false, Ink3, x + w, y); y += Tall(13) + 6 * u;
            if (picked == null && strange.Count + swap.Turns.Count > 0) return Rolling(y, Strangers); float low = y + 160 * u; if (picked != null) y = Chosen(picked, x, y, w); else y = Coming(x, y, w); return Words(InGame(), 13, false, Ink3, x, Math.Max(y, low) + 2 * u, w, 2);
        }
        /// <summary>The game can mark the next points on its own tree. One quiet line about how far that is.</summary>
        string InGame()
        {
            if (!me.PointsWhole && me.Level > 1) return Show(); string f = host.GameFileState; if (f == "off") return "The game can mark these points on its own tree. Switch it on in Settings."; if (f.EndsWith("picked in the game", StringComparison.Ordinal)) return "The game marks these points on its own tree too.";
            return f.IndexOf("Pick it once", StringComparison.Ordinal) >= 0 ? "The game can mark these too: pick “Build Guide " + me.Name + "” once in its tree." : "";
        }
        float Key(string word, Color c, float x, float y) { Dot(c, x, y + 5 * u, 8 * u); Put(word, 13, false, Ink2, x + 13 * u, y); return x + 13 * u + Measure(word, 13, false) + 16 * u; }

        // ---- points that aren't in the build --------------------------------------------------------------------
        /// <summary>What he can take now, if anything. Then all points the build doesn’t have, in the order in which he can swap them.</summary>
        float Strangers(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; int n = swap.Wrong.Count, change = guide.ChangeAt; string cls = guide.Build.Class; if (!coming.Exists(delegate(Stop c) { return c.Step.Id.Length == 0; }) && (n == 0 || coming.Exists(delegate(Stop c) { return c.Can && !c.Step.Take.Out; }))) y = Coming(x, y, w) + 4 * u;
            if (n > 0)
            {
                Dot(Red, x, y + 6 * u, 9 * u); y = Words(n + (n == 1 ? " point isn’t" : " points aren’t") + " in this build", 17, true, Ink, x + 15 * u, y, w - 15 * u, 2); bool near = swap.Wait && me.Level < change;
                y = Words(swap.Wait ? near ? "Better wait: at level " + change + " you change the whole tree anyway. " + (swap.Back > 0 ? "Too weak to go on? Then swap now, " + swap.Text(swap.Back) + ":" : "") : "Give them back together with the big change." : !swap.Known ? Show() + " Then you get a safe order here." : Upper(swap.Text(swap.Back)) + ". In this order your tree never falls apart:", 14, false, Ink2, x, y, w, 4) + 5 * u;
                if (swap.Moves.Count == 0) foreach (Game.Node m in swap.Wrong) y = Row("", m.NameFor(cls), "", m, x, y, w);
                y = Rows(swap.Moves, x, y, w);
            }
            if (swap.Turns.Count > 0)
            {
                n = swap.Turns.Count; Dot(Orange, x, y + 12 * u, 9 * u); y = Words(n + (n == 1 ? " attribute point is" : " attribute points are") + " set differently", 17, true, Ink, x + 15 * u, y + 6 * u, w - 15 * u, 2); y = Words("Only the numbers count, not where they are.", 14, false, Ink2, x, y, w, 2) + 5 * u;
                foreach (KeyValuePair<Game.Node, string> t in swap.Turns) { string has; me.Picks.TryGetValue(t.Key.Id, out has); y = Row("", "This one is " + has + ", the build wants " + t.Value, "", t.Key, x, y, w); }
            }
            if (swap.Crown.Count > 0)
            {
                n = swap.Crown.Count; Dot(Red, x, y + 12 * u, 9 * u); y = Words(n + (n == 1 ? " ascendancy point isn’t" : " ascendancy points aren’t") + " in this build", 17, true, Ink, x + 15 * u, y + 6 * u, w - 15 * u, 2); if (swap.CrownMoves.Count > 0) y = Rows(swap.CrownMoves, x, Words(Upper(swap.Text(swap.CrownBack)) + ", in this order:", 14, false, Ink2, x, y, w, 2) + 5 * u, w); else foreach (Game.Node m in swap.Crown) y = Row("", m.NameFor(cls), "", m, x, y, w);
            }
            return y;
        }
        /// <summary>Give back, take, give back ... with a number for each refund.</summary>
        float Rows(List<Move> moves, float x, float y, float w)
        {
                int no = 0; for (int i = 0; i < moves.Count; i++)
                {
                    Move m = moves[i]; if (!m.Out) { y = Row("", "Take " + Called(m), "", m.Node, x, y, w); continue; } List<string> take = new List<string>(); while (i + 1 < moves.Count && !moves[i + 1].Out) take.Add(Called(moves[++i]));
                    y = Row((++no).ToString(), "Give back " + Called(m), (m.Entry != null ? "You get it back later. " : "") + (take.Count > 0 ? "Then take " + Plan.And(take) : ""), m.Node, x, y, w);
                }
                return y;
        }
        static string Upper(string s) { return char.ToUpperInvariant(s[0]) + s.Substring(1); }
        /// <summary>How the overlay gets to know his whole tree.</summary>
        string Show()
        {
            if (!set.Look) return "I don’t know your whole tree yet. Switch on “" + LookName + "” in Settings, then open your tree in the game."; string s = TreeCheck.Hint(me); return s.Length == 0 ? "I don’t know your whole tree yet. Open it in the game with " + Settings.KeyName(set.KeyTree) + " and zoom out." : s + "Then press Ctrl.";
        }
        string Called(Move m) { return m.Entry != null ? Plan.NameOf(m.Entry, guide.Build.Class) + (m.Entry.Set > 0 && !m.Out ? " (set " + m.Entry.Set + ")" : "") : m.Node.Type == 6 ? "an attribute point" : Plan.Nice(m.Node.NameFor(guide.Build.Class)); }
        /// <summary>One point. A click shows it on the map.</summary>
        float Row(string no, string what, string then, Game.Node n, float x, float y, float w)
        {
            string name = "row " + n.Num + " " + no; float top = y, dx = 26 * u; if (view.IsEmpty || y < view.Bottom && y > view.Top - 60 * u) { if (no.Length > 0) Put(no, 13.5f, true, Ink3, x, y); else Dot(strange.Contains(n.Num) ? Red : swap.Turns.Exists(delegate(KeyValuePair<Game.Node, string> t) { return t.Key == n; }) ? Orange : Ahead, x + 2 * u, y + 6 * u, 7 * u); }
            y = Words(what, 14, true, hover == name ? Color.White : Ink, x + dx, y, w - dx, 2); y = Words(then, 13, false, Ink2, x + dx, y, w - dx, 2) + 4 * u; Add(name, new RectangleF(x, top - 2 * u, w, y - top), delegate { Show(n); }); return y;
        }

        // ---- in words -------------------------------------------------------------------------------------------
        float Coming(float x, float y, float w)
        {
            if (coming.Count == 0) return Words("You have all points of this build.", 16, true, Ink2, x, y, w, 2); int n = Math.Min(3, coming.Count);
            for (int i = 0; i < n; i++)
            {
                Stop c = coming[i]; float top = y, dx = 26 * u; string what = Gives(c); bool big = i == 0; Number(i, x + 9 * u, y + (big ? 13 : 9) * u, 9 * u, c); string when = c.Can ? "Do now" : When(c.Step); float right = PutRight(when, 14, true, c.Can ? Gold : Ink3, x + w, y + (big ? 4 : 0) * u) - 10 * u;
                y = Words(c.Step.Do, big ? 19 : 15, true, big || c.Can ? Ink : Ink2, x + dx, y, right - x - dx, 2); y = Words(what, big ? 14.5f : 13.5f, false, Ink2, x + dx, y, w - dx, big ? 3 : 1) + (big ? 8 : 6) * u; Game.Node node = c.Node; Add("stop " + i, new RectangleF(x, top - 3 * u, w, y - top), delegate { Show(node); });
            }
            return y;
        }
        /// <summary>The game's own words, but right after a trial the build's: ascendancy points have long sentences.</summary>
        string Gives(Stop c) { string first = Before(c.Step); if (first.Length > 0) return first; if (c.Can && c.Step.Take.Trial > 0 && c.Step.Take.Why.Length > 0) return c.Step.Why; return c.Step.Take.Pick.Length > 0 && !c.Step.Take.Out ? "+5 " + c.Step.Take.Pick + (c.Step.Why.Length > 0 && !c.Step.Why.StartsWith("+") ? ". " + c.Step.Why : "") : c.Step.Take.Out ? c.Step.Why : string.Join(", ", c.Node.StatsFor(guide.Build.Class)); }
        void Show(Game.Node n) { picked = n; follow = false; eye = new PointF(n.X, n.Y); if (zoom < 0.11f) zoom = Near0; Redraw(); }

        /// <summary>The point he clicked: what it gives, when the build takes it, and whether he has it. The log doesn't show everything, so he can correct it.</summary>
        float Chosen(Game.Node n, float x, float y, float w)
        {
            string cls = guide.Build.Class; bool has = have.Contains(n.Num); Take t = null, o = null; foreach (Take a in guide.Build.Points) if (a.Node == n.Num) { if (a.Out) o = a; else if (t == null) t = a; }
            string name = t != null && t.Pick.Length > 0 ? t.Pick : n.NameFor(cls), mark = has ? "You have it" : "You don’t have it"; float right = PutRight(mark, 14, true, has ? Green : Ink3, x + w, y + 4 * u) - 6 * u; if (has) { Tick(Green, right - 12 * u, y + 8 * u, 12 * u); right -= 18 * u; }
            y = Words(name, 19, true, Ink, x, y, right - x - 8 * u, 2); foreach (string s in n.StatsFor(cls)) y = Words(s, 14, false, Ink2, x, y, w, 2); string pick; if (has && me.Picks.TryGetValue(n.Id, out pick)) y = Words("You picked " + pick, 14, true, Ink, x, y, w, 1);
            string when = t == null ? "Not in this build" : "In this build from level " + t.Level + (o != null ? " to " + o.Level + ", then refund it" : ""); y = Words(when, 14, false, t == null ? Orange : Ink2, x, y, w, 1); if (t != null) y = Words(Before(guide.Steps.Find(delegate(Step s) { return s.Take == t; })), 14, false, Ink2, x, y, w, 2); y += 9 * u;
            if (n.Type != 5 && n.Type != 4 && !Fixed) { float b = Button("have", has ? "I don’t have it" : "I have it", x, y, delegate { guide.HavePoint(n.Num, !has); Redraw(); }); Button("back", "Back", b, y, delegate { picked = null; Redraw(); }); y += ButtonTall * u; } return y;
        }

        // ---- the map --------------------------------------------------------------------------------------------
        Bitmap ground; string groundKey = ""; PointF groundAt; List<Game.Node> knots; List<Thread> threads; string knotsFor;
        sealed class Thread { public Game.Node A, B; public int Bend; }
        PointF On(Game.Node n) { float k = zoom * u; return new PointF(map.X + map.Width / 2 + (n.X - eye.X) * k, map.Y + map.Height / 2 + (n.Y - eye.Y) * k); }

        void Map()
        {
            Mix((long)(eye.X * 4)); Mix((long)(eye.Y * 4)); Mix(zoom); Mix(treeSum); Zone z = Add("map", map, delegate { Game.Node n = Under(mouse); picked = n; Redraw(); }); z.Tip = "follow"; z.Info = Node0; z.Drag = Shift; z.Wheel = Zoom;
            if (paint)
            {
                Ground0(); GraphicsState s = g.Save(); g.SetClip(map); g.FillRectangle(Brush(Ground), map); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImageUnscaled(ground, (int)Math.Round(map.X + map.Width / 2 - ground.Width / 2f + (groundAt.X - eye.X) * zoom * u), (int)Math.Round(map.Y + map.Height / 2 - ground.Height / 2f + (groundAt.Y - eye.Y) * zoom * u)); Marks(); g.Restore(s);
            }
            else Marks();
            using (Pen p = new Pen(Line, 1)) if (paint) g.DrawRectangle(p, (int)map.X, (int)map.Y, (int)map.Width, (int)map.Height);
            if (Fixed) return; float b = map.Right - 36 * u; Button("nearer", "+", b, map.Y + 7 * u, 28 * u, delegate { Zoom(120, Middle()); }); Button("farther", "–", b, map.Y + 40 * u, 28 * u, delegate { Zoom(-120, Middle()); });
            if (!follow && coming.Count > 0) Button("home", "To the next point", map.X + 8 * u, map.Y + 7 * u, delegate { follow = fitted = true; picked = null; Redraw(); });
        }
        Point Middle() { return new Point((int)(map.X + map.Width / 2), (int)(map.Y + map.Height / 2)); }
        void Shift(Point way, bool end) { if (follow || eyeAt.IsEmpty) { eyeAt = eye; follow = false; } eye = new PointF(Settings.Between(eyeAt.X - way.X / (zoom * u), -17000, 17000), Settings.Between(eyeAt.Y - way.Y / (zoom * u), -17000, 17000)); if (end) eyeAt = PointF.Empty; Redraw(); }
        void Zoom(int delta, Point at)
        {
            float to = Settings.Between(zoom * (float)Math.Pow(1.28, delta / 120.0), 0.0165f, 0.42f); if (to == zoom) return; float dx = at.X - map.X - map.Width / 2, dy = at.Y - map.Y - map.Height / 2; if (follow && Math.Abs(dx) + Math.Abs(dy) < 60 * u) dx = dy = 0; else follow = false;
            eye = new PointF(eye.X + dx / (zoom * u) - dx / (to * u), eye.Y + dy / (zoom * u) - dy / (to * u)); zoom = to; fitted = false; Redraw();
        }
        /// <summary>The point under the mouse, or null.</summary>
        Game.Node Under(Point p)
        {
            if (knots == null) return null; Game.Node best = null; double near = 15 * u; foreach (Game.Node n in knots) { PointF a = On(n); double d = Math.Sqrt((a.X - p.X) * (a.X - p.X) + (a.Y - p.Y) * (a.Y - p.Y)); if (n.Type == 0 && !have.Contains(n.Num) && !ahead.Contains(n.Num)) d += 3; if (d < near) { near = d; best = n; } } return best;
        }
        static readonly float[] Sizes = { 27, 46, 66, 46, 60, 80, 34 };
        float Radius(Game.Node n) { return Math.Max(Sizes[n.Type] * zoom, n.Type == 0 || n.Type == 6 ? 0.9f : 1.6f) * u; }

        /// <summary>Everything that stays the same while he drags: lines and points, taken ones in gold, later ones faint.</summary>
        void Ground0()
        {
            string asc = Game.AscendancyName(guide.Build.Ascendancy);
            if (knotsFor != asc) { knotsFor = asc; knots = new List<Game.Node>(); foreach (Game.Node n in Game.Nodes) if (Visible0(n, asc)) knots.Add(n); threads = new List<Thread>(); for (int i = 0; i < Game.Edges.Count; i++) { Game.Node[] e = Game.Edges[i]; if (e[0].Asc != e[1].Asc || !Visible0(e[0], asc) || !Visible0(e[1], asc)) continue; Thread t = new Thread(); t.A = e[0]; t.B = e[1]; t.Bend = Game.Bends[i]; threads.Add(t); } }
            float k = zoom * u, m = 130 * u; int w = (int)(map.Width + 2 * m), h = (int)(map.Height + 2 * m); string key = asc + " " + k + " " + w + " " + h + " " + treeSum; if (ground != null && groundKey == key && Math.Abs(eye.X - groundAt.X) * k < m - 2 && Math.Abs(eye.Y - groundAt.Y) * k < m - 2) return;
            if (ground == null || ground.Width != w || ground.Height != h) { if (ground != null) ground.Dispose(); ground = new Bitmap(w, h, PixelFormat.Format32bppPArgb); } groundKey = key; groundAt = eye;
            using (Graphics q = Graphics.FromImage(ground)) using (Pen thin = new Pen(Path, Math.Max(1, 2.2f * Math.Min(1, zoom / Near0) * u)), gold = new Pen(Taken, Math.Max(1.6f, 4 * Math.Min(1, zoom / Near0)) * u), dim = new Pen(Color.FromArgb(150, Ahead), Math.Max(1.2f, 2.6f * Math.Min(1, zoom / Near0)) * u))
            {
                bool far = zoom < 0.055f; q.Clear(Ground); q.PixelOffsetMode = PixelOffsetMode.HighQuality; q.SmoothingMode = far ? SmoothingMode.HighSpeed : SmoothingMode.AntiAlias; float x0 = eye.X - w / 2f / k, y0 = eye.Y - h / 2f / k, x1 = eye.X + w / 2f / k, y1 = eye.Y + h / 2f / k; const float Out = 1700;
                for (int pass = 0; pass < 3; pass++)
                {
                    if (pass == 1) q.SmoothingMode = SmoothingMode.AntiAlias;
                    foreach (Thread e in threads)
                    {
                        Game.Node a = e.A, b = e.B; bool ga = have.Contains(a.Num) || a.Type == 5, gb = have.Contains(b.Num) || b.Type == 5; int kind = ga && gb ? 2 : (ga || ahead.Contains(a.Num) || Next0(a)) && (gb || ahead.Contains(b.Num) || Next0(b)) ? 1 : 0; if (kind != pass) continue;
                        if (Math.Min(a.X, b.X) > x1 || Math.Max(a.X, b.X) < x0 || Math.Min(a.Y, b.Y) > y1 || Math.Max(a.Y, b.Y) < y0 || Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) > 2 * Out) continue; Link(q, kind == 2 ? gold : kind == 1 ? dim : thin, (a.X - x0) * k, (a.Y - y0) * k, (b.X - x0) * k, (b.Y - y0) * k, far ? 0 : e.Bend, k);
                    }
                }
                foreach (Game.Node n in knots)
                {
                    if (n.X < x0 - 90 || n.X > x1 + 90 || n.Y < y0 - 90 || n.Y > y1 + 90) continue; bool has = have.Contains(n.Num), later = ahead.Contains(n.Num); if (far && !has && !later && (n.Type == 0 || n.Type == 6)) continue; float r = Radius(n), cx = (n.X - x0) * k, cy = (n.Y - y0) * k; if (has || later) r = Math.Max(r, 2.2f * u);
                    q.FillPath(Brush(Ground), Shape(n, cx, cy, r + Math.Max(1, 2.4f * u * zoom / Near0))); bool odd = strange.Contains(n.Num); if (odd) r = Math.Max(r, 3 * u); q.FillPath(Brush(odd ? Red : has ? Taken : later ? Hex(0x655B4E) : Knot), Shape(n, cx, cy, r)); if (n.Type != 0 && n.Type != 6 && r > 3.4f * u) q.FillPath(Brush(Ground), Shape(n, cx, cy, r * (has ? 0.62f : 0.7f))); if (n.Type != 0 && n.Type != 6 && r > 3.4f * u) q.FillPath(Brush(odd ? Red : has ? Taken : later ? Hex(0x655B4E) : Path), Shape(n, cx, cy, r * 0.46f));
                }
            }
        }
        /// <summary>A straight line, or a part of the circle the game puts the points on.</summary>
        static void Link(Graphics q, Pen p, float ax, float ay, float bx, float by, int bend, float k)
        {
            double dx = bx - ax, dy = by - ay, d = Math.Sqrt(dx * dx + dy * dy), r = Game.Radii[Math.Abs(bend)] * k; if (bend == 0 || d > 2 * r + 1 || d < 1) { q.DrawLine(p, ax, ay, bx, by); return; }
            double off = Math.Sqrt(Math.Max(0, r * r - d * d / 4)) * Math.Sign(bend), cx = ax + dx / 2 + off * dy / d, cy = ay + dy / 2 - off * dx / d, from = Math.Atan2(ay - cy, ax - cx), sweep = Math.Atan2(by - cy, bx - cx) - from; if (sweep > Math.PI) sweep -= 2 * Math.PI; if (sweep < -Math.PI) sweep += 2 * Math.PI;
            q.DrawArc(p, (float)(cx - r), (float)(cy - r), (float)(2 * r), (float)(2 * r), (float)(from * 180 / Math.PI), (float)(sweep * 180 / Math.PI));
        }
        bool Next0(Game.Node n) { foreach (Stop c in coming) if (c.Node == n) return true; return false; }
        /// <summary>Points that only another class or ascendancy sees, and rewards that aren't on the tree, stay out.</summary>
        bool Visible0(Game.Node n, string asc) { return n.Asc.Length > 0 ? n.Asc == asc : !n.Quest && (asc == "Oracle" || !n.Id.StartsWith("oracle_", StringComparison.Ordinal)) && !n.Id.StartsWith("voices_", StringComparison.Ordinal); }
        static GraphicsPath Shape(Game.Node n, float x, float y, float r)
        {
            GraphicsPath p = new GraphicsPath(); if (n.Type == 2) p.AddPolygon(new PointF[] { new PointF(x, y - r), new PointF(x + r, y), new PointF(x, y + r), new PointF(x - r, y) }); else if (n.Type == 3) p.AddRectangle(new RectangleF(x - r * 0.8f, y - r * 0.8f, r * 1.6f, r * 1.6f)); else p.AddEllipse(x - r, y - r, 2 * r, 2 * r); return p;
        }

        // ---- on top of it: next, refunds, what the mouse is on --------------------------------------------------
        void Marks()
        {
            view = map; List<RectangleF> used = new List<RectangleF>(); for (int i = 0; i < Math.Min(3, coming.Count); i++) { PointF p = On(coming[i].Node); float r = (i == 0 ? 17 : 11) * u; used.Add(new RectangleF(p.X - r, p.Y - r, 2 * r, 2 * r)); } over = hover == "map" ? Under(mouse) : null;
            for (int i = coming.Count - 1; i >= 0; i--) if (coming[i].Step.Take.Out && i >= 3) Cross(coming[i].Node); for (int i = Math.Min(3, coming.Count) - 1; i >= 0; i--) { PointF p = On(coming[i].Node); if (coming[i].Step.Take.Out) Cross(coming[i].Node); Number(i, p.X, p.Y, Math.Max((i == 0 ? 12.5f : 10) * u, Radius(coming[i].Node) + (i == 0 ? 3 : 1.5f) * u), coming[i]); }
            foreach (KeyValuePair<Game.Node, string> t in swap.Turns) { PointF p = On(t.Key); float r = Radius(t.Key) + 9 * u; used.Add(new RectangleF(p.X - r, p.Y - r, 2 * r, 2 * r)); }      // no name on top of an orange ring
            for (int i = 0; i < Math.Min(3, coming.Count); i++) if (coming[i].Step.Take.Out) { if (i == 0 || coming[i - 1].Node != coming[i].Node) Label0(coming[i].Node, "Refund", 13, true, Orange, used); } else if (i == 0) Label0(coming[i].Node, Name0(coming[i]), 14.5f, true, Ink, used); else if (zoom > 0.1f) Label0(coming[i].Node, Name0(coming[i]), 13, false, Ink2, used);
            for (int i = 3; i < coming.Count && zoom > 0.1f; i++) if (coming[i].Step.Take.Out) Label0(coming[i].Node, "Refund", 13, false, Orange, used);
            foreach (KeyValuePair<Game.Node, string> t in swap.Turns) Halo(t.Key, Orange); if (picked != null) Halo(picked, Ink); if (over != null && over != picked) { Halo(over, Ink2); used.Clear(); Label0(over, over.NameFor(guide.Build.Class), 14, true, Ink, used); } view = RectangleF.Empty;
        }
        /// <summary>The point under the mouse: what it gives, and what the build says about it.</summary>
        Info Node0()
        {
            Game.Node n = over; if (n == null) return null; Info i = new Info(n.NameFor(guide.Build.Class).Replace('\'', '’'), n.StatsFor(guide.Build.Class)); PointF p = On(n); float r = Radius(n) + 6 * u; i.At = new RectangleF(p.X - r, p.Y - r, 2 * r, 2 * r); int next = coming.FindIndex(delegate(Stop c) { return c.Node == n; });
            if (strange.Contains(n.Num)) { i.Foot = "Not in this build"; i.Tone = Tone.Warning; } else if (next >= 0) { i.Foot = coming[next].Step.Take.Out ? "Give it back" : next == 0 ? "Your next point" : "Coming soon"; i.Tone = Tone.Step; } else if (have.Contains(n.Num)) { i.Foot = "You have it"; i.Tone = Tone.Good; } else if (ahead.Contains(n.Num)) i.Foot = "Later in this build"; return i;
        }
        string Name0(Stop c) { return c.Step.Take.Pick.Length > 0 ? c.Step.Take.Pick : c.Node.NameFor(guide.Build.Class); }
        /// <summary>1, 2, 3: the same numbers as in the list below the map.</summary>
        void Number(int i, float x, float y, float r, Stop c)
        {
            bool list = view != map; if (!list && !map.Contains(x, y)) return; Color f = c.Step.Take.Out ? Orange : i == 0 ? Color.White : Hex(0xC9BFB0); if (!list && i == 0) Dot(Color.FromArgb(70, Color.White), x - r - 4 * u, y - r - 4 * u, 2 * r + 8 * u); Dot(f, x - r, y - r, 2 * r); float s = Math.Min(17, r / u * 1.25f); PutMid((i + 1).ToString(), s, true, Surface, x, y - s * 0.68f * u);
        }
        void Cross(Game.Node n) { PointF p = On(n); float r = Math.Max(Radius(n), 5 * u); if (!map.Contains(p)) return; Mix(p.X); Mix(p.Y); if (!paint) return; using (Pen o = new Pen(Orange, 2 * u)) { g.DrawEllipse(o, p.X - r, p.Y - r, 2 * r, 2 * r); g.DrawLine(o, p.X - r * 0.7f, p.Y + r * 0.7f, p.X + r * 0.7f, p.Y - r * 0.7f); } }
        void Halo(Game.Node n, Color c) { PointF p = On(n); float r = Radius(n) + 6 * u; if (Next0(n)) r += 8 * u; if (!map.Contains(p)) return; Mix(p.X); Mix(p.Y); if (paint) using (Pen o = new Pen(c, 2 * u)) g.DrawEllipse(o, p.X - r, p.Y - r, 2 * r, 2 * r); }
        /// <summary>A name next to a point, on the side where there is room. Names never lie on top of each other.</summary>
        void Label0(Game.Node n, string t, float size, bool strong, Color c, List<RectangleF> used)
        {
            PointF p = On(n); if (!map.Contains(p)) return; float w = Measure(t, size, strong) + 10 * u, h = size * 1.5f * u, gap = Math.Max(Radius(n) + 7 * u, 18 * u); RectangleF inner = new RectangleF(map.X + 2, map.Y + 2, map.Width - 4, map.Height - 4);
            foreach (RectangleF a in new RectangleF[] { new RectangleF(p.X + gap, p.Y - h / 2, w, h), new RectangleF(p.X - gap - w, p.Y - h / 2, w, h), new RectangleF(p.X - w / 2, p.Y + gap, w, h), new RectangleF(p.X - w / 2, p.Y - gap - h, w, h) })
            {
                if (!inner.Contains(a)) continue; bool free = true; foreach (RectangleF o in used) if (o.IntersectsWith(a)) free = false; if (!free) continue; used.Add(a); Fill(Color.FromArgb(215, Surface), a.X, a.Y, a.Width, a.Height, 3 * u); Put(t, size, strong, c, a.X + 5 * u, a.Y + size * 0.08f * u); return;
            }
        }
    }
}
