using System;
using System.Collections.Generic;

namespace BuildGuide
{
    /// <summary>
    /// Puts together what pictures of the passive tree have shown, a bit more at each visit. A point nobody has seen is unknown, never missing.
    /// The whole tree is known when each point next to a taken one was seen too: then nothing can go on anywhere. So he needn't show the far ends of the tree.
    /// </summary>
    static class TreeCheck
    {
        static bool Normal(Game.Node n) { return n != null && n.Asc.Length == 0 && !n.Free && !n.Quest && n.Type != 5; }
        static int Start(Character me) { Game.Cls c = Game.ClassOf(me.Class); return c == null ? 0 : c.Start; }
        /// <summary>Can be on the tree of this character: some points only another ascendancy sees.</summary>
        static bool Shown(Game.Node n) { return Normal(n) && !n.Id.StartsWith("oracle_", StringComparison.Ordinal) && !n.Id.StartsWith("voices_", StringComparison.Ordinal); }

        /// <summary>Takes over what one picture shows. Returns what is new, for the diary.</summary>
        public static List<string> Merge(Character me, Seen s, DateTime at)
        {
            List<string> news = new List<string>(); int start = Start(me); if (me == null || s == null || !s.NodesSeen || start == 0) return news; DateTime old = at.AddSeconds(-2); foreach (Known k in me.Stats.Values) if (k.At < old && k.At > DateTime.MinValue) old = k.At.AddSeconds(-1);      // old: he had them before the oldest number of his character sheet, so nothing is counted twice
            // a line of the log that is younger than the picture knows better
            Dictionary<string, bool> seen = new Dictionary<string, bool>(); foreach (KeyValuePair<int, bool> p in s.Nodes) { Game.Node n = Game.NodeOf(p.Key); DateTime t; if (!Shown(n) || me.Points.TryGetValue(n.Id, out t) && t >= at || me.Refunds.TryGetValue(n.Id, out t) && t >= at) continue; seen[n.Id] = p.Value; }
            // is this his tree at all? Most of what is known has to be there
            int same = 0, other = 0; foreach (KeyValuePair<string, bool> p in seen) if (me.Points.ContainsKey(p.Key)) { if (p.Value) same++; else other++; } if (other > 5 && other > same) { me.Strange++; if (me.Strange < 2) { news.Add("a tree that doesn't fit: " + same + " points as known, " + other + " not"); return news; } } else me.Strange = 0;      // after a reset the log knows it. Seen a second time it is his

            HashSet<string> doubt = Doubt(me, s, seen, at, start, news);
            int plus = 0, minus = 0; foreach (KeyValuePair<string, bool> p in seen)
            {
                string id = p.Key; if (doubt.Contains(id)) continue; if (p.Value)
                {
                    me.TreeMaybe.Remove(id); me.TreeNo.Remove(id); me.TreeGone.Remove(id); me.TreeYes[id] = at; if (me.Points.ContainsKey(id)) continue; Game.Node n = Game.NodeOf(id); if (!n.Links.Exists(delegate(Game.Node x) { bool on; return x.Num == start || me.Points.ContainsKey(x.Id) || seen.TryGetValue(x.Id, out on) && on || !Shown(x) || !seen.ContainsKey(x.Id); })) { me.TreeYes.Remove(id); continue; }      // all around it is empty: a jewel can do that, but more likely something is wrong
                    me.Points[id] = old; me.Refunds.Remove(id); plus++;
                }
                else if (me.Points.ContainsKey(id))
                {
                    DateTime first; if (!me.TreeGone.TryGetValue(id, out first)) { me.TreeGone[id] = at; continue; } if ((at - first).TotalSeconds < 0.5) continue;      // something may have covered it: the second picture decides
                    me.TreeGone.Remove(id); me.TreeYes.Remove(id); me.Points.Remove(id); me.Picks.Remove(id); me.Sets.Remove(id); me.TreeNo[id] = at; minus++;
                }
                else { me.TreeNo[id] = at; me.TreeYes.Remove(id); me.TreeMaybe.Remove(id); }
            }
            int picks = 0; foreach (KeyValuePair<int, string> p in s.Picks) { Game.Node n = Game.NodeOf(p.Key); string was; if (n == null || !me.Points.ContainsKey(n.Id) || !seen.ContainsKey(n.Id)) continue; if (!me.Picks.TryGetValue(n.Id, out was) || was != p.Value) picks++; me.Picks[n.Id] = p.Value; }
            if (s.SetUsed != null) me.SetUsed = s.SetUsed[0] + "/" + s.SetUsed[1]; foreach (string id in seen.Keys) { int set; if (!me.Points.ContainsKey(id)) continue; if (s.Sets.TryGetValue(Game.NodeOf(id).Num, out set)) me.Sets[id] = set; else me.Sets.Remove(id); }
            foreach (string id in new List<string>(me.Picks.Keys)) if (!me.Points.ContainsKey(id)) me.Picks.Remove(id); foreach (string id in new List<string>(me.Sets.Keys)) if (!me.Points.ContainsKey(id)) me.Sets.Remove(id);
            if (plus > 0) news.Add(plus + " points more"); if (minus > 0) news.Add(minus + " points less"); if (picks > 0) news.Add(picks + " attributes"); if (plus + minus + picks > 0) { me.PointsAt = at; me.PointsFrom = Sources.Screen; }

            HashSet<string> edge; bool whole = Whole(me, out edge); foreach (string id in new List<string>(me.TreeNo.Keys)) if (!Game.NodeOf(id).Links.Exists(delegate(Game.Node x) { return x.Num == start || me.Points.ContainsKey(x.Id); })) me.TreeNo.Remove(id);      // only what lies next to a taken point is worth keeping
            if (!whole) return news; int count = Count(me);
            if (s.Points >= 0 && doubt.Count == 0) { int quest = count + s.Points - (me.Level - 1); if (quest < 0 || quest > 26) { news.Add("the number of points doesn't fit: " + count + " and " + s.Points + " at level " + me.Level); return news; } if (quest != me.QuestPoints && me.TreeGone.Count == 0) me.QuestPoints = quest; }      // what he has and what is left: the rest came from quests
            if (!me.PointsWhole) { me.PointsWhole = true; me.PointsAt = at; me.PointsFrom = Sources.Screen; news.Add("the whole tree is known: " + count + " points"); } return news;
        }
        /// <summary>
        /// New points that are not to be believed yet: the game draws the one under the mouse brighter, and its window covers the neighbours. They are left out until another visit shows them again (a jewel can allow a point that stands alone).
        /// When the whole tree is known and the game's counter was read, the sum decides: taken and free points can't be more than level and quests give. Only ten minutes without ever seeing it empty say that the sum is out of date.
        /// </summary>
        static HashSet<string> Doubt(Character me, Seen s, Dictionary<string, bool> seen, DateTime at, int start, List<string> news)
        {
            HashSet<string> doubt = new HashSet<string>(), done = new HashSet<string>(); List<string> fresh = new List<string>(); foreach (KeyValuePair<string, bool> p in seen) if (p.Value && !me.Points.ContainsKey(p.Key)) fresh.Add(p.Key); if (fresh.Count == 0) return doubt;
            bool whole = me.PointsWhole, tooMany = whole && s.Points >= 0 && Count(me) + fresh.Count + s.Points - (me.Level - 1) > me.QuestPoints;
            foreach (string id in fresh)
            {
                if (!done.Add(id)) continue; List<string> part = new List<string>(); part.Add(id); bool hangs = false;      // what hangs together with it
                for (int i = 0; i < part.Count; i++) foreach (Game.Node x in Game.NodeOf(part[i]).Links) { bool on; if (x.Num == start || me.Points.ContainsKey(x.Id)) hangs = true; else if (Shown(x) && seen.TryGetValue(x.Id, out on) && on && done.Add(x.Id)) part.Add(x.Id); }
                bool good = !tooMany && (whole ? hangs && s.Points >= 0 : hangs || part.Count > 1); if (good) continue;
                foreach (string x in part) { DateTime first; if (!me.TreeMaybe.TryGetValue(x, out first)) me.TreeMaybe[x] = first = at; if ((at - first).TotalSeconds < (tooMany ? 600 : 60)) doubt.Add(x); }
            }
            if (doubt.Count > 0) news.Add(doubt.Count + " not believed yet (mouse on it?)"); return doubt;
        }
        /// <summary>Normal points, what counts for one weapon set only as the game counts it.</summary>
        static int Count(Character me) { int by = 0, one = 0, two = 0; bool sure = SetsSure(me); foreach (string id in me.Points.Keys) { if (!Normal(Game.NodeOf(id))) continue; int set = 0; if (sure) me.Sets.TryGetValue(id, out set); if (set == 1) one++; else if (set == 2) two++; else by++; } return by + Math.Max(one, two); }
        /// <summary>The colours in the picture and the game's own counters say the same about the points for one weapon set.</summary>
        public static bool SetsSure(Character me) { if (me.SetUsed.Length == 0) return false; int one = 0, two = 0; foreach (int s in me.Sets.Values) if (s == 1) one++; else two++; return me.SetUsed == one + "/" + two; }
        /// <summary>Every taken point hangs on the start, and everything next to them was seen. edge: what is still open there.</summary>
        static bool Whole(Character me, out HashSet<string> edge)
        {
            edge = new HashSet<string>(); int start = Start(me); Game.Node first = Game.NodeOf(start); if (first == null) return false; HashSet<string> on = new HashSet<string>(); List<Game.Node> q = new List<Game.Node>(); q.Add(first); int all = 0; foreach (string id in me.Points.Keys) if (Normal(Game.NodeOf(id))) all++;
            for (int i = 0; i < q.Count; i++) foreach (Game.Node n in q[i].Links) if (Shown(n) && me.Points.ContainsKey(n.Id) && on.Add(n.Id)) q.Add(n); foreach (string id in me.Points.Keys) { Game.Node p = Game.NodeOf(id); if (Shown(p) && !on.Contains(id)) q.Add(p); }
            foreach (Game.Node p in q) foreach (Game.Node n in p.Links) if (Shown(n) && !me.Points.ContainsKey(n.Id) && !me.TreeNo.ContainsKey(n.Id)) edge.Add(n.Id); return edge.Count == 0 && on.Count == all && on.Count > 0 && me.TreeGone.Count == 0;
        }
        /// <summary>He has taken it, given it back or changed it: what the pictures said about it is out of date.</summary>
        public static void Forget(Character c, string id) { c.TreeYes.Remove(id); c.TreeNo.Remove(id); c.TreeGone.Remove(id); c.TreeMaybe.Remove(id); c.Picks.Remove(id); c.Sets.Remove(id); }
        /// <summary>Does another picture of the whole tree tell anything new? Not when everything is known, and nothing has changed since it was seen.</summary>
        public static bool Needed(Character me) { if (!me.PointsWhole || me.TreeGone.Count > 0) return true; foreach (string id in me.Points.Keys) { Game.Node n = Game.NodeOf(id); if (!Shown(n)) continue; if (!me.TreeYes.ContainsKey(id) || n.Type == 6 && !me.Picks.ContainsKey(id)) return true; } return me.TreeFull < me.PointsAt; }
        /// <summary>How many points were seen, and where he should look next: "I’ve seen 52 points. Now show me the lower right part of the tree." "" when nothing was ever seen.</summary>
        public static string Hint(Character me)
        {
            int n = 0; foreach (string id in me.TreeYes.Keys) if (me.Points.ContainsKey(id)) n++; if (n == 0) return ""; HashSet<string> edge; Whole(me, out edge); string s = "I’ve seen " + n + (n == 1 ? " point" : " points") + " so far. "; if (edge.Count == 0) return s; List<Game.Node> l = new List<Game.Node>(); foreach (string id in edge) l.Add(Game.NodeOf(id));
            Game.Node best = null; int most = 0; foreach (Game.Node a in l) { int c = l.FindAll(delegate(Game.Node b) { return Math.Abs(a.X - b.X) < 3000 && Math.Abs(a.Y - b.Y) < 2000; }).Count; if (c > most || c == most && a.Num < best.Num) { most = c; best = a; } }      // where most of the open ones lie together
            string up = best.Y < -4000 ? "upper" : best.Y > 4000 ? "lower" : "", side = best.X < -4000 ? "left" : best.X > 4000 ? "right" : ""; return s + "Now show me the " + (up.Length + side.Length == 0 ? "middle" : up.Length == 0 ? side + " side" : up + (side.Length == 0 ? "" : " " + side) + " part") + " of the tree. ";
        }
    }
}
