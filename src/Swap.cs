using System;
using System.Collections.Generic;

namespace BuildGuide
{
    /// <summary>One point to give back or to take. Entry: its place in the build, null for a point the build doesn't have.</summary>
    sealed class Move { public Game.Node Node; public bool Out; public Take Entry; }
    /// <summary>
    /// Points he has that the build doesn't, and the way back. Wrong: those of the normal tree. Crown: ascendancy points. Moves: give back, take, give back ... in an order in which the tree never falls apart; empty when nobody knows his whole tree. Back: how many refunds that takes.
    /// CrownMoves, CrownBack: the same for ascendancy points.
    /// About: some points count for one weapon set only and nobody knows which, so the number can be a little off. Turns: attribute points with another attribute than the build wants, and the one it wants.
    /// Wait: the big change is so close that it isn't worth it. Known: his whole tree is known.
    /// </summary>
    sealed class Swaps { public List<Game.Node> Wrong = new List<Game.Node>(), Crown = new List<Game.Node>(); public List<Move> Moves = new List<Move>(); public int Back; public bool Wait, Known; public List<Move> CrownMoves = new List<Move>(); public int CrownBack; public bool About; public List<KeyValuePair<Game.Node, string>> Turns = new List<KeyValuePair<Game.Node, string>>(); public string Text(int n) { return (About && n > 0 ? "about " : "") + Guide.Refunds(n); } }

    /// <summary>What isn't as the build has it: wrong points, too little Spirit, and what must not be ticked because it was seen to be otherwise.</summary>
    sealed partial class Guide
    {
        // ---- points that aren't in the build ----------------------------------------------------------------------------
        const int Close = 5;      // so many levels before the big change, swapping points isn't worth the gold any more
        Swaps swaps;
        /// <summary>Kept until something changes.</summary>
        public Swaps Swap { get { Work(); return swaps ?? (swaps = Swapping()); } }
        Swaps Swapping()
        {
            Swaps r = new Swaps(); r.Known = Me.PointsWhole; if (!Fits || tree.Count == 0) return r; Dictionary<int, Game.Node> have = new Dictionary<int, Game.Node>(); HashSet<int> bad = new HashSet<int>(); string asc = Game.AscendancyName(Build.Ascendancy);
            foreach (string id in Me.Points.Keys)
            {
                Game.Node n = Game.NodeOf(id); if (n == null) continue; if (Crowned(id)) { if (crown.Count > 0 && n.Asc == asc && !crown.Exists(delegate(Step s) { return Key(s.Take) == id; })) r.Crown.Add(n); continue; }
                if (!Normal(id) || n.Quest) continue; have[n.Num] = n; if (!spots.ContainsKey(id)) { r.Wrong.Add(n); bad.Add(n.Num); }
            }
            r.Wrong.Sort(delegate(Game.Node x, Game.Node y) { return x.Num.CompareTo(y.Num); }); if (r.Crown.Count > 0 && r.Known) Crowns(r, asc); r.About = !TreeCheck.SetsSure(Me) && (Me.SetUsed.Length > 0 ? Me.SetUsed != "0/0" : Me.SetPoints > 0); Turned(r, have); if (r.Wrong.Count == 0) return r; r.Wait = big != int.MaxValue && !begun && Me.Level >= big - Close; if (!r.Known || r.Wait && Me.Level >= big) return r;      // at the big change he gives them back together with the old tree

            // what the build wants now and he doesn't have, and what it wants back by now
            List<Spot> want = new List<Spot>(); Dictionary<int, Spot> mine = new Dictionary<int, Spot>(); Dictionary<int, int> sets = new Dictionary<int, int>(); bool sure = TreeCheck.SetsSure(Me); int one = 0, two = 0, free = Math.Max(0, spend); foreach (Game.Node n in have.Values) { int set = 0; Spot p; if (sure) Me.Sets.TryGetValue(n.Id, out set); else if (spots.TryGetValue(n.Id, out p)) set = SetOf(p); sets[n.Num] = set; if (set == 1) one++; else if (set == 2) two++; } foreach (Spot p in spots.Values)
            {
                if (p.Node == null) continue; int c = Count(p); Spot next = Nth(p, c); bool due = next != null && next.S.Level <= Me.Level && (!next.Big || begun) && !Marked(next.S, true) && !Waits(next.S.After);
                if (have.ContainsKey(p.Node.Num)) { if (due && next.S.Take.Out) { bad.Add(p.Node.Num); continue; } for (Spot q = p; q != null && c > 0; q = q.After, c--) if (!q.S.Take.Out) mine[p.Node.Num] = q; }
                else if (due && !next.S.Take.Out && (next.After == null || next.After.S.Level > Me.Level || next.After.Big && !begun)) want.Add(next);
            }
            r.Back = Order(r.Moves, start, have, bad, want, mine, sets, free, one, two); return r;
        }
        /// <summary>The same for ascendancy points: as many as his trials have given, and no weapon sets.</summary>
        void Crowns(Swaps r, string asc)
        {
            Dictionary<int, Game.Node> have = new Dictionary<int, Game.Node>(); HashSet<int> bad = new HashSet<int>(); List<Spot> want = new List<Spot>(); Dictionary<int, Spot> mine = new Dictionary<int, Spot>(); int root = 0, free = 0, open = 0; foreach (Game.Node n in Game.Nodes) if (n.Type == 4 && n.Asc == asc) root = n.Num; if (root == 0) return;
            foreach (string id in Me.Points.Keys) { Game.Node n = Game.NodeOf(id); if (n != null && n.Asc == asc && n.Type != 4) have[n.Num] = n; } foreach (Game.Node n in r.Crown) bad.Add(n.Num); foreach (Step s in trials) if (state[s.Order] == State.Done) open++;
            foreach (Step s in crown) { Spot p = new Spot(); p.S = s; p.Node = Plan.NodeOf(s.Take); p.Place = s.Order; if (p.Node == null) continue; if (have.ContainsKey(p.Node.Num)) mine[p.Node.Num] = p; else if (state[s.Order] == State.Now) { free++; want.Add(p); } else if (state[s.Order] == State.Later && s.Take.Trial <= open && !Waits(s.After)) want.Add(p); }
            r.CrownBack = Order(r.CrownMoves, root, have, bad, want, mine, new Dictionary<int, int>(), free, 0, 0);
        }
        /// <summary>Works out the order. sets: for which weapon set each point counts, 0 for both. have: what he has, bad: what has to go, want: what is still to be taken, mine: points of the build he has, free: points to spend, one and two: points for one weapon set only. Returns the number of refunds.</summary>
        int Order(List<Move> moves, int root, Dictionary<int, Game.Node> have, HashSet<int> bad, List<Spot> want, Dictionary<int, Spot> mine, Dictionary<int, int> sets, int free, int one, int two)
        {
            Comparison<Spot> order = delegate(Spot x, Spot y) { return x.Place.CompareTo(y.Place); }; want.Sort(order); Game.Node last = null; int back = 0;
            for (int round = 0; round < 600; round++)
            {
                HashSet<int> good = new HashSet<int>(); List<Game.Node> q = new List<Game.Node>(); good.Add(root); Game.Node top = Game.NodeOf(root); if (top != null) q.Add(top); for (int i = 0; i < q.Count; i++) foreach (Game.Node n in q[i].Links) if (have.ContainsKey(n.Num) && !bad.Contains(n.Num) && good.Add(n.Num)) q.Add(n);      // good: hangs on the start by points of the build alone, so it stays whatever goes
                int most = Math.Max(one, two); Spot take = free <= 0 && one == two ? null : want.Find(delegate(Spot p) { int set = p.S.Take.Set; return Touches(p, good) && (free > 0 || set == 1 && one < most || set == 2 && two < most); });
                if (take != null) { int set = take.S.Take.Set; if (set == 1) one++; else if (set == 2) two++; free -= set == 0 ? 1 : Math.Max(one, two) - most; have[take.Node.Num] = take.Node; sets[take.Node.Num] = set; mine[take.Node.Num] = take; want.Remove(take); moves.Add(new Move { Node = take.Node, Entry = take.S.Take }); continue; }
                Dictionary<int, int> far; HashSet<int> hold = Holding(root, have, bad, out far); Game.Node go = null; int best = -1;
                foreach (Game.Node n in have.Values) { if (!bad.Contains(n.Num) || hold.Contains(n.Num)) continue; int f = far[n.Num] + (last != null && last.Links.Contains(n) ? 1000 : 0); if (f > best || f == best && n.Num < go.Num) { best = f; go = n; } }      // from the outside to the inside, and one branch after the other
                if (go == null && bad.Count > 0) foreach (Game.Node n in have.Values) if (!good.Contains(n.Num) && !hold.Contains(n.Num) && mine.ContainsKey(n.Num) && (far[n.Num] > best || far[n.Num] == best && n.Num < go.Num)) { best = far[n.Num]; go = n; }      // points of the build that hang on wrong ones only: the outermost goes too, and comes again later
                if (go == null) break; Spot own; bool right = !bad.Remove(go.Num); have.Remove(go.Num); last = go; back++; moves.Add(new Move { Node = go, Out = true, Entry = right ? mine[go.Num].S.Take : null });
                int s; sets.TryGetValue(go.Num, out s); most = Math.Max(one, two); if (s == 1) one--; else if (s == 2) two--; free += s == 0 ? 1 : most - Math.Max(one, two); if (!mine.TryGetValue(go.Num, out own)) continue; mine.Remove(go.Num); want.Add(own); want.Sort(order);
            }
            return back;
        }
        /// <summary>Points that hold others: without them a part of the tree would hang on nothing. far: how many steps each point is away from the start. What isn't connected with the start (some jewels allow that) is a small tree of its own.</summary>
        HashSet<int> Holding(int start, Dictionary<int, Game.Node> have, HashSet<int> bad, out Dictionary<int, int> far)
        {
            HashSet<int> hold = new HashSet<int>(); Dictionary<int, int> dist = far = new Dictionary<int, int>(), at = new Dictionary<int, int>(), low = new Dictionary<int, int>(); List<Game.Node> q = new List<Game.Node>(); List<Game.Node> roots = new List<Game.Node>(); Game.Node first = Game.NodeOf(start); if (first != null) roots.Add(first);
            List<Game.Node> rest = new List<Game.Node>(have.Values); rest.Sort(delegate(Game.Node x, Game.Node y) { int c = bad.Contains(x.Num).CompareTo(bad.Contains(y.Num)); return c != 0 ? c : x.Num.CompareTo(y.Num); }); roots.AddRange(rest);
            Action<Game.Node, Game.Node> walk = null; walk = delegate(Game.Node n, Game.Node from)
            {
                at[n.Num] = low[n.Num] = at.Count; int kids = 0; foreach (Game.Node x in n.Links)
                {
                    if (x == from || !have.ContainsKey(x.Num) && x.Num != start) continue; int seen; if (at.TryGetValue(x.Num, out seen)) { low[n.Num] = Math.Min(low[n.Num], seen); continue; }
                    kids++; walk(x, n); low[n.Num] = Math.Min(low[n.Num], low[x.Num]); if (from != null && low[x.Num] >= at[n.Num]) hold.Add(n.Num);
                }
                if (from == null && kids > 1) hold.Add(n.Num);
            };
            foreach (Game.Node r in roots) { if (at.ContainsKey(r.Num)) continue; walk(r, null); dist[r.Num] = 0; q.Clear(); q.Add(r); for (int i = 0; i < q.Count; i++) { Game.Node n = q[i]; foreach (Game.Node x in n.Links) if (have.ContainsKey(x.Num) && !dist.ContainsKey(x.Num)) { dist[x.Num] = dist[n.Num] + 1; q.Add(x); } } }
            foreach (Game.Node n in have.Values) foreach (int x in n.Needs) hold.Add(x); return hold;
        }
        /// <summary>One line on the first page. The Tree page has the rest.</summary>
        void Strangers(List<Warning> l)
        {
            Swaps s = Swap; int n = s.Wrong.Count; if (s.Turns.Count > 0 && (begun || Me.Level < big - Close))
            {
                Dictionary<string, int> more = new Dictionary<string, int>(); foreach (KeyValuePair<Game.Node, string> t in s.Turns) { int m; more.TryGetValue(t.Value, out m); more[t.Value] = m + 5; } List<string> l2 = new List<string>(); foreach (KeyValuePair<string, int> m in more) l2.Add(m.Value + " " + m.Key);
                Add(l, 1, "attributes", s.Turns.Count + (s.Turns.Count == 1 ? " attribute point is" : " attribute points are") + " set differently", "The build wants " + Plan.And(l2) + " more. The Tree page shows which", null, new Known(0, Me.PointsAt, Me.PointsFrom.Length > 0 ? Me.PointsFrom : Sources.Log)); l[l.Count - 1].Tab = "Tree";
            }
            if (n + s.Crown.Count == 0) return; string what = n > 0 ? n + (n == 1 ? " point isn’t" : " points aren’t") + " in this build" : s.Crown.Count + (s.Crown.Count == 1 ? " ascendancy point isn’t" : " ascendancy points aren’t") + " in this build";
            DateTime at = Me.PointsAt; if (at == DateTime.MinValue) foreach (DateTime t in Me.Points.Values) if (t > at) at = t; Add(l, s.Wait || n + s.Crown.Count < 3 ? 0 : 1, "wrong points", what, s.Wait ? "Better wait: at level " + big + " you change the whole tree anyway" : n == 0 && s.Known ? First(s.Text(s.CrownBack)) + ". The Tree page has the order" : !s.Known ? "Open your passive tree in the game once, zoomed out. Then the Tree page knows how to swap them" : First(s.Text(s.Back)) + ". The Tree page has the order", null, new Known(0, at, Me.PointsFrom.Length > 0 ? Me.PointsFrom : Sources.Log)); l[l.Count - 1].Tab = "Tree";
        }
        static string First(string s) { return char.ToUpperInvariant(s[0]) + s.Substring(1); }
        /// <summary>Attribute points of the build with another attribute than it wants. Only the numbers count, not where they are: when two are just the other way round, nothing has to be changed.</summary>
        void Turned(Swaps r, Dictionary<int, Game.Node> have)
        {
            Dictionary<string, int> lack = new Dictionary<string, int>(); List<KeyValuePair<Spot, string>> odd = new List<KeyValuePair<Spot, string>>(); foreach (Spot first in spots.Values)
            {
                string has; if (first.Node == null || !have.ContainsKey(first.Node.Num) || !Me.Picks.TryGetValue(first.Key, out has)) continue; int c = Count(first); Spot now = null, next = Nth(first, c); if (next != null && next.S.Take.Out && next.S.Level <= Me.Level && (!next.Big || begun)) continue; for (Spot q = first; q != null && c > 0; q = q.After, c--) if (!q.S.Take.Out) now = q; if (now == null || now.S.Take.Pick.Length == 0 || now.S.Take.Pick == has) continue;
                int n; lack.TryGetValue(now.S.Take.Pick, out n); lack[now.S.Take.Pick] = n + 1; lack.TryGetValue(has, out n); lack[has] = n - 1; odd.Add(new KeyValuePair<Spot, string>(now, has));
            }
            odd.Sort(delegate(KeyValuePair<Spot, string> x, KeyValuePair<Spot, string> y) { return x.Key.Place.CompareTo(y.Key.Place); }); foreach (KeyValuePair<Spot, string> p in odd) { string w = p.Key.S.Take.Pick; if (lack[w] <= 0 || lack[p.Value] >= 0) continue; lack[w]--; lack[p.Value]++; r.Turns.Add(new KeyValuePair<Game.Node, string>(p.Key.Node, w)); }
            // points that would have to change in two steps, or whose attribute isn't the one there is too much of
            foreach (KeyValuePair<Spot, string> p in odd) { string w = p.Key.S.Take.Pick; if (lack[w] <= 0 || r.Turns.Exists(delegate(KeyValuePair<Game.Node, string> t) { return t.Key == p.Key.Node; })) continue; lack[w]--; lack[p.Value]++; r.Turns.Add(new KeyValuePair<Game.Node, string>(p.Key.Node, w)); }
        }
        public static string Refunds(int n) { return n == 1 ? "1 refund" : n + " refunds"; }
        /// <summary>The level of the big change, 0 when the build has none.</summary>
        public int ChangeAt { get { return big == int.MaxValue ? 0 : big; } }

        // ---- Spirit -----------------------------------------------------------------------------------------------------
        /// <summary>What skills that are always on take of his Spirit, and the supports that make them dearer. The same list stands in tools/check-build.py.</summary>
        static readonly Dictionary<string, int> Spirit = new Dictionary<string, int> { { "herald of ice", 30 }, { "mana remnants", 30 }, { "withering presence", 30 }, { "ghost dance", 30 }, { "wind dancer", 30 }, { "berserk", 30 }, { "eternal rage", 100 }, { "elemental conflux", 60 }, { "charge regulation", 30 }, { "direstrike i", 20 }, { "direstrike ii", 40 } };
        readonly Dictionary<Step, int> costs = new Dictionary<Step, int>(); readonly List<Step> tied = new List<Step>();      // costs: new skills that need Spirit, with what he must have for them and all others before. tied: these, and the steps that wait for another one
        static int Cost(GemPlan g) { int c, sum = Spirit.TryGetValue(Same(g.Name), out c) ? c : 0; foreach (string x in g.Supports) if (Spirit.TryGetValue(Same(x), out c)) sum += c; return sum; }
        void Springs()
        {
            tied.AddRange(bound); foreach (Step s in Steps)
            {
                if (s.Gem == null || !Spirit.ContainsKey(Same(s.Gem.Name)) || Plan.Before(s.Gem, Build.Gems)) continue; Dictionary<string, int> on = new Dictionary<string, int>(); foreach (Step x in Steps) if (x.Gem != null && x.Order <= s.Order && (x.Gem.Until == 0 || x.Gem.Until >= s.Level)) on[x.Gem.Name] = Cost(x.Gem);
                int sum = 0; foreach (int c in on.Values) sum += c; double goal = 0; foreach (Target t in Build.Targets) if (t.Level <= s.Level && t.Min.ContainsKey("spirit")) goal = t.Min["spirit"]; costs[s] = goal > 0 ? Math.Max(Cost(s.Gem), Math.Min(sum, (int)goal)) : sum; if (!tied.Contains(s)) tied.Add(s);      // the goal knows about points that make auras cheaper
            }
        }
        /// <summary>He hasn't enough Spirit for this skill. from: the quest that gives the next Spirit, null when there is none left. When nobody has seen his Spirit, the quests count.</summary>
        bool Dry(Step s, out Step from, out double more)
        {
            from = null; more = 0; int need; if (!costs.TryGetValue(s, out need)) return false; Known k; bool known = Me.Stats.TryGetValue("spirit", out k) && !Old(k); if (!known && !Build.BuiltIn && !Build.Own) return false; double has = known ? k.Value : 0;      // a build from elsewhere can get its Spirit from anywhere, a sceptre for example
            foreach (Step q in quests)
            {
                if (q.Spirit == 0) continue; State t = state[q.Order]; bool done = t == State.Done, maybe = done || t == State.Now && Aside(q) && !Carried(q); Mark m; if (known ? done && Me.Marks.TryGetValue(q.Id, out m) && m.At > k.At : maybe) has += q.Spirit; if (from == null && t != State.Skipped && (known ? !done : !maybe)) from = q;
            }
            more = need - has; return more > 0 && (known || from != null);
        }
        /// <summary>Id of the step that this one waits for, or "".</summary>
        string Behind(Step s) { Step from; double more; return Waits(s.After) ? s.After : Dry(s, out from, out more) && from != null ? from.Id : ""; }
        /// <summary>Where the Spirit for this skill comes from: "kill the King in the Mists in Freythorn, for 30 Spirit". Empty when it doesn't wait for Spirit.</summary>
        public string SpiritFor(Step s)
        {
            Work(); Step from; double more; if (s == null || !ids.TryGetValue(s.Id, out s) || Over(state[s.Order]) || s.Level > OldWay() || !Dry(s, out from, out more)) return ""; return from == null ? N(Math.Ceiling(more)) + " more Spirit, from an amulet or body armour" : Small(from.Do) + (Where(from).Length > 0 ? " in " + Where(from).Substring(2) : "") + ", for " + from.Spirit + " Spirit";
        }

        // ---- seen to be otherwise ---------------------------------------------------------------------------------------
        /// <summary>Steps up to his level that a picture, an import or the log speaks against: another item or none is in that place, a skill or a support is missing, a point was given back, the thing for a quest still lies in his bag.</summary>
        HashSet<Step> SeenWrong()
        {
            Work(); HashSet<Step> r = new HashSet<Step>(); double spirit = 0; Known k; foreach (Step s in quests) if (s.Spirit > 0 && s.Level <= Me.Level) spirit += s.Spirit; bool poor = Me.Stats.TryGetValue("spirit", out k) && k.Value < spirit && !Old(k);
            Dictionary<string, GearReport> places = new Dictionary<string, GearReport>(); HashSet<Wear> off = new HashSet<Wear>(); if (Me.Gear.Count + Me.Empty.Count + Me.Bases.Count > 0) foreach (GearReport g in GearCheck.All(this)) { places[g.Slot] = g; if (g.Want != null && Otherwise(g)) off.Add(g.Want); }
            Dictionary<GemPlan, GemReport> gems = new Dictionary<GemPlan, GemReport>(); if (Me.Gems.Count > 0) foreach (GemReport g in GemCheck.All(this)) gems[g.Plan] = g;
            foreach (Step s in Steps)
            {
                if (s.Level > Me.Level || Over(state[s.Order])) continue; GearReport g; GemReport h; bool wrong = Otherwise(s) || Carried(s) || poor && s.Kind == Kind.Quest && s.Spirit > 0;
                if (s.Take != null) wrong |= !Me.Points.ContainsKey(Key(s.Take)) && Me.Refunds.ContainsKey(Key(s.Take)); else if (s.Wear != null) wrong |= off.Contains(s.Wear) || Weak(s) || places.TryGetValue(s.Wear.Slot, out g) && (s.Wear.RuneOnly ? Otherwise(g) : g.Want == s.Wear && Otherwise(g));
                else if (s.Gem != null) wrong |= Me.Gems.Count > 0 && (!gems.TryGetValue(s.Gem, out h) || h.Have == null || h.Notes.Exists(delegate(GemNote n) { return n.Must && n.Kind != "level" && n.Kind != "unread"; }));
                else if (s.Kind == Kind.Change && s != change && Me.Gems.Count > 0) wrong |= Build.Gems.Exists(delegate(GemPlan p) { return p.Level == s.Level && Same(s.Do).Contains(Same(p.Name)) && !Me.Gems.Exists(delegate(GemHave x) { return Same(x.Name) == Same(p.Name); }); });
                if (wrong) r.Add(s);
            }
            return r;
        }
        static bool Otherwise(GearReport g) { return g.State == GearState.Wrong || g.State == GearState.Empty || g.State == GearState.Lacks || g.State == GearState.Fine && g.Word != "Already the next one"; }
        /// <summary>"That's right" has ticked things nobody had seen. Now a picture or an import shows them: what is otherwise is open again. What he has ticked one by one stays.</summary>
        void Doubt()
        {
            string yes = Note(Yes + Build.Id + "@"); DateTime at; if (yes == null || Me.Gear.Count + Me.Empty.Count + Me.Bases.Count + Me.Gems.Count == 0 || !Date(yes.Substring(yes.IndexOf('@') + 1), out at)) return; Dictionary<Step, Mark> all = new Dictionary<Step, Mark>(); Mark m;
            foreach (Step s in Steps) if ((s.Wear != null || s.Gem != null || s.Kind == Kind.Change && s != change) && Me.Marks.TryGetValue(s.Id, out m) && !m.Skipped && m.From == Sources.You && m.At == at) all[s] = m; if (all.Count == 0) return;
            foreach (Step s in all.Keys) Me.Marks.Remove(s.Id); stale = true; HashSet<Step> wrong = SeenWrong(); foreach (KeyValuePair<Step, Mark> p in all) if (!wrong.Contains(p.Key)) Me.Marks[p.Key.Id] = p.Value; stale = true; foreach (Step s in all.Keys) if (wrong.Contains(s)) { Journal.Write(Me, "not done after all: " + s.Id + ": it was seen to be otherwise", Sources.Screen, now()); ComesUp(s.Id, Me.Level); }
        }
    }
}
