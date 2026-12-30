using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>
    /// One thing that isn't right with a skill, or could be better. Kind: "skill" (he doesn't have it), "set" (wrong weapon set), "level" (could be higher), "add" (an empty socket), "swap" (another support belongs there), "out" (this one has to go),
    /// "socket" (one more socket would help), "wait" (not yet: Strength, Dexterity or Intelligence is missing), "unread" (couldn't be read). Id stays the same as long as the thing does, so it is told only once.
    /// Do: one short order with the skill in it. Short: without the skill ("Concentrated Area out, Heightened Charges in"). Why: one short reason. Get: where a support comes from ("Take it out of Bloodied Blade"). In, Out: bare names of one support each, for "level" the gem level it can go up to and the one it has.
    /// Must: matters now, he can do it right away. All others are calm hints for the page. Mild: what sits there helps too, only less (Rage I in the place of Rage III). Weight: the smaller, the more important.
    /// </summary>
    sealed class GemNote { public string Id = "", Kind = "", Skill = "", Do = "", Short = "", Why = "", Get = "", Out = "", In = ""; public bool Must, Mild; public int Weight; }

    /// <summary>
    /// A skill of the build and what is known about it. Word: "Done", "Looks right" (fits as far as a picture can show it: Rapid Attacks I and II look the same, and a skill that is ticked for both weapon sets shows only one), "Done for now" (the rest waits for a socket or for Strength), "Right so far" (both), "2 supports missing", "Level 2, could be 4", "Not seen yet", "From level 41" (asked about before its time).
    /// Good: nothing left to do. Known: he has it, and its supports were really looked at. States: one for each support of the plan: "in", "maybe" (it fits, but its number can't be seen), "missing", "wait" (not enough of its attribute yet), "room" (no socket for it yet), "" (nobody knows). Cut: which uncut gem makes the skill, and of which level now.
    /// </summary>
    sealed class GemReport { public GemPlan Plan; public GemHave Have; public bool Good, Known; public string Word = ""; public Tone Tone; public List<GemNote> Notes = new List<GemNote>(); public List<string> States = new List<string>(); public DateTime At; public string From = ""; public Cut Cut = new Cut(); }

    /// <summary>Compares the skills he has with those the build wants now. Only looks, changes nothing.</summary>
    static class GemCheck
    {
        // ---- names -------------------------------------------------------------------------------------------------------
        // A support he has is written with its name, as "?" when the picture couldn't be named, or as "Rapid Attacks I|Rapid Attacks II" when it fits several: the game draws the same icon for all numbers of a support.
        static bool Same(string a, string b) { return string.Equals(Plain(a), Plain(b), StringComparison.OrdinalIgnoreCase); }
        static string Plain(string s) { return s.Replace('’', '\'').Trim(); }
        static bool Sure(string entry) { return entry != "?" && entry.IndexOf('|') < 0; }
        static bool Could(string entry, string name) { foreach (string x in entry.Split('|')) if (Same(x, name)) return true; return false; }
        /// <summary>Two entries that can be the same support.</summary>
        static bool Meet(string a, string b) { foreach (string x in a.Split('|')) if (Could(b, x)) return true; return false; }
        /// <summary>The same support with a higher number does the same, only better.</summary>
        static bool Better(string entry, string name) { return Sure(entry) && Game.Number(Plain(name)) > 0 && Game.Number(Plain(entry)) > Game.Number(Plain(name)) && Same(Game.Bare(Plain(entry)), Game.Bare(Plain(name))); }
        static string Category(string entry) { string c = null; foreach (string x in entry.Split('|')) { Game.GemInfo i = Game.Support(x); if (i == null || c != null && i.Category != c) return ""; c = i.Category; } return c ?? ""; }
        static int Colour(string entry) { Game.GemInfo i = Game.Support(entry.Split('|')[0]); return i == null ? -1 : i.Str > 0 ? 0 : i.Dex > 0 ? 1 : i.Int > 0 ? 2 : -1; }
        /// <summary>How a support he has is shown: "Rapid Attacks" when its number is open.</summary>
        public static string Show(string entry)
        {
            if (entry == "?") return "an unknown support"; string[] p = entry.Split('|'); string b = Game.Bare(Plain(p[0])); if (p.Length == 1) return Plan.Nice(entry); foreach (string x in p) if (Game.Bare(Plain(x)) == b && x != p[0]) return Plan.Nice(b); return Plan.Nice(string.Join(" or ", p, 0, Math.Min(2, p.Length)));
        }
        static readonly string[] Numbers = { "str", "dex", "int" }, Colours = { "red", "green", "blue" };
        static string Set(int n) { return n == 1 ? "I" : "II"; }

        // ---- taking over a picture ------------------------------------------------------------------------------------------
        /// <summary>
        /// Takes over what a picture of the skills window shows. Returns what is new, for the diary. The list in the game can go on below the picture, so a skill that isn't in it isn't gone, and it keeps its level and its age.
        /// A level of 0 and a set of 0 were not read, the known ones stay. Supports that were all looked at replace the old ones, otherwise only what is certain is added.
        /// </summary>
        public static List<string> Merge(Character me, Seen s, DateTime at)
        {
            List<string> news = new List<string>(); if (me == null || s == null || s.Gems.Count == 0) return news; me.SkillsAt = at;
            foreach (GemHave g in s.Gems)
            {
                int i = me.Gems.FindIndex(delegate(GemHave x) { return Same(x.Name, g.Name); }); GemHave old = i < 0 ? null : me.Gems[i], n = new GemHave(); n.Name = g.Name; n.At = at; n.From = Sources.Screen; n.Level = g.Level > 0 ? g.Level : old == null ? 0 : old.Level; n.Set = g.Set > 0 ? g.Set : old == null ? 0 : old.Set; n.Quality = old == null ? g.Quality : old.Quality; string name = Plan.Nice(n.Name); if (old != null && old.Level > 0 && n.Level > old.Level && me.BagAt < at) Used(me, n);
                bool looked = g.Whole || g.Supports.Exists(Sure), known = old != null && (Looked(old) || old.Supports.Count > 0); List<string> had = old == null ? new List<string>() : old.Supports;
                if (g.Whole) { n.Supports = Filled(g.Supports, old); n.Sockets = Math.Max(g.Sockets, g.Supports.Count + g.Free); n.Free = g.Free; n.Whole = true; }
                else
                {
                    if (known && !looked && g.Level <= 0 && g.Set <= 0) continue;      // only its name: nothing new
                    n.Supports = new List<string>(had); if (old != null) { n.Sockets = old.Sockets; n.Free = old.Free; n.Whole = Looked(old); } int more = 0; foreach (string x in g.Supports) if (Sure(x) && !had.Exists(delegate(string y) { return Could(y, x); })) { n.Supports.Add(x); more++; }
                    if (more > 0) { n.Free = Math.Max(0, n.Free - more); if (n.Supports.Count > (n.Sockets > 0 ? n.Sockets : 5)) { n.Supports = g.Supports.FindAll(Sure); n.Whole = false; n.Free = 0; } }      // more than there are sockets: the old list is out of date
                    else if (known && !looked && n.Level == old.Level) { n.At = old.At; n.From = old.From; }      // the supports weren't looked at, so they keep their age
                }
                if (i < 0) me.Gems.Add(n); else me.Gems[i] = n; if (old == null || old.Level != n.Level) news.Add(name + (n.Level > 0 ? " level " + n.Level : "")); if (old != null && old.Set > 0 && n.Set != old.Set) news.Add(name + ": weapon set " + Set(n.Set)); if (!looked) continue;
                List<string> go = new List<string>(had), come = new List<string>(), what = new List<string>(); int blind = 0; foreach (string x in n.Supports) { if (x == "?") { blind++; continue; } int k = go.FindIndex(delegate(string y) { return y != "?" && Meet(x, y); }); if (k >= 0) go.RemoveAt(k); else come.Add(Show(x)); }
                go.RemoveAll(delegate(string x) { return x == "?"; }); if (go.Count > blind) what.Add(string.Join(", ", go.ConvertAll<string>(Show).ToArray()) + " out"); if (come.Count > 0) what.Add(string.Join(", ", come.ToArray()) + " in"); if (old != null && old.Sockets > 0 && n.Sockets > old.Sockets) what.Add(n.Sockets + " sockets"); if (what.Count > 0) news.Add(name + ": " + string.Join(", ", what.ToArray()));      // what is missing now can be the one that couldn't be read
            }
            return news;
        }
        /// <summary>The gem has gone up a level: the uncut gem for it is used up. The next look into the bag shows the rest.</summary>
        static void Used(Character me, GemHave g) { Game.GemInfo i = Game.Gem(g.Name); if (i == null || !i.Own) return; BagThing b = me.Bag.Find(delegate(BagThing x) { return x.Level == g.Level && x.Id == (i.Spirit ? "uncut spirit" : "uncut skill"); }); if (b == null) return; if (b.Count > 1) b.Count--; else me.Bag.Remove(b); }
        /// <summary>The supports of the picture. Where it leaves open which one it is, the name that was known before stays, as long as nothing speaks against it.</summary>
        static List<string> Filled(List<string> seen, GemHave old)
        {
            List<string> l = new List<string>(seen); if (old == null || old.Supports.Count == 0) return l; List<string> rest = new List<string>(old.Supports); foreach (string x in seen) { int k = Sure(x) ? rest.FindIndex(delegate(string y) { return Same(x, y); }) : -1; if (k >= 0) rest.RemoveAt(k); }
            for (int i = 0; i < l.Count; i++) if (l[i].IndexOf('|') >= 0) { string x = l[i]; int k = rest.FindIndex(delegate(string y) { return Sure(y) && Could(x, y); }), most = 0; if (k < 0) continue; string bare = Game.Bare(Plain(rest[k])); foreach (string y in x.Split('|')) if (Game.Bare(Plain(y)) == bare) most = Math.Max(most, Game.Number(Plain(y))); if (Game.Number(Plain(rest[k])) >= most) l[i] = rest[k]; rest.RemoveAt(k); }      // a I can have become a II in between, the highest number can't
            foreach (string x in l) if (x.IndexOf('|') >= 0) { int k = rest.FindIndex(delegate(string y) { return y != "?" && Meet(x, y); }); if (k >= 0) rest.RemoveAt(k); }
            if (rest.Count > 0 && old.Supports.Count == seen.Count && rest.Count == l.FindAll(delegate(string x) { return x == "?"; }).Count) for (int i = 0; i < l.Count; i++) if (l[i] == "?") { l[i] = rest[0]; rest.RemoveAt(0); } return l;
        }

        /// <summary>
        /// Takes over the skills of an import. It shows all of them, so an older one that isn't in it is gone. What a picture has read after the import stays, then the import only fills in what the picture couldn't read.
        /// An import says nothing about weapon sets, so the one that was seen stays. Sockets never get fewer.
        /// </summary>
        public static List<GemHave> Import(List<GemHave> mine, List<GemHave> file, DateTime when)
        {
            List<GemHave> l = mine.FindAll(delegate(GemHave h) { return h.At > when; }); foreach (GemHave g in file)
            {
                GemHave old = mine.Find(delegate(GemHave h) { return Same(h.Name, g.Name); }), n = new GemHave(); bool later = old != null && old.At > when; if (later && (old.Whole || old.Supports.Count > 0)) { if (old.Level == 0) old.Level = g.Level; if (old.Quality == 0) old.Quality = g.Quality; continue; }
                n.Name = g.Name; n.Level = later && old.Level > 0 ? old.Level : g.Level; n.Quality = g.Quality; n.Set = g.Set > 0 && !later || old == null || old.Set == 0 ? g.Set : old.Set; n.Supports = new List<string>(g.Supports); n.Sockets = g.Sockets; n.Free = g.Free; n.Whole = g.Whole; n.From = Sources.Pob; n.At = when; if (later) l.Remove(old);
                if (n.Sockets == 0 && old != null && old.Sockets > 0) { n.Sockets = Math.Max(old.Sockets, n.Supports.Count); n.Free = n.Sockets - n.Supports.Count; } l.Add(n);
            }
            return l;
        }

        // ---- the answers ------------------------------------------------------------------------------------------------------
        /// <summary>One report for each skill the build uses now, in build order.</summary>
        public static List<GemReport> All(Guide guide) { List<GemReport> l = new List<GemReport>(); foreach (Row r in new Table(guide, null).Rows) l.Add(r.Report); return l; }
        /// <summary>One skill of the build, also one that comes later. All skills are looked at for it, because supports move between them.</summary>
        public static GemReport Of(GemPlan plan, Guide guide) { return new Table(guide, plan).Rows.Find(delegate(Row r) { return r.Plan == plan; }).Report; }
        /// <summary>Which uncut gem makes this skill or support, and the lowest level that can.</summary>
        public static Cut CutOf(string gem) { return Game.CutOf(gem); }
        /// <summary>The same for a skill of the build, with the level it should have now, or when the build begins to use it: "Make it from an Uncut Skill Gem (Level 11)", "Comes with Gloomform".</summary>
        public static Cut CutOf(GemPlan plan, Guide guide) { return Of(plan, guide).Cut; }
        /// <summary>At most three things that matter now, the most important one first.</summary>
        public static List<GemNote> Now(Guide guide)
        {
            List<GemNote> l = new List<GemNote>(); foreach (GemReport r in All(guide)) l.AddRange(r.Notes.FindAll(delegate(GemNote n) { return n.Must; })); Sort(l); return l.GetRange(0, Math.Min(3, l.Count));
        }
        static void Sort(List<GemNote> l) { Dictionary<GemNote, int> at = new Dictionary<GemNote, int>(); foreach (GemNote n in l) at[n] = at.Count; l.Sort(delegate(GemNote a, GemNote b) { int c = a.Weight.CompareTo(b.Weight); return c != 0 ? c : at[a].CompareTo(at[b]); }); }
        static bool Looked(GemHave h) { return h.Whole || h.From != Sources.Screen; }
        /// <summary>All supports of the plan that have a socket are in this skill, in any order. Only what was really looked at counts. An entry that fits several names counts as the one that is wanted, "?" only as one that has no picture and so can't be named by anybody.</summary>
        public static bool Right(GemPlan plan, GemHave have)
        {
            if (have == null || !Same(plan.Name, have.Name) || !Looked(have)) return false; int room = have.Sockets > 0 ? Math.Min(have.Sockets, plan.Supports.Count) : plan.Supports.Count, found = 0; List<string> l = new List<string>(have.Supports);
            foreach (string s in plan.Supports) { int k = l.FindIndex(delegate(string x) { return Same(x, s); }); if (k < 0) k = l.FindIndex(delegate(string x) { return Better(x, s) || Could(x, s); }); if (k < 0) k = Look.Knows(s) ? -1 : l.IndexOf("?"); if (k < 0) continue; l.RemoveAt(k); found++; } return found >= room;
        }

        /// <summary>What goes out and what comes in when the build changes the supports of a skill. The same category first: Rage I goes out for Rage III. before: null when the skill is new.</summary>
        public static List<GemNote> Swaps(GemPlan before, GemPlan after)
        {
            List<string> go = before == null ? new List<string>() : new List<string>(before.Supports), come = new List<string>(); foreach (string s in after.Supports) { int k = go.FindIndex(delegate(string x) { return Same(x, s); }); if (k >= 0) go.RemoveAt(k); else come.Add(s); }
            Dictionary<string, string> pair = new Dictionary<string, string>(); foreach (string s in come) { string c = Category(s); int k = go.FindIndex(delegate(string x) { return c.Length > 0 && Category(x) == c; }); if (k >= 0) { pair[s] = go[k]; go.RemoveAt(k); } } foreach (string s in come) if (!pair.ContainsKey(s) && go.Count > 0) { pair[s] = go[0]; go.RemoveAt(0); }
            List<GemNote> l = new List<GemNote>(); foreach (string s in come) { string x; l.Add(Change(after, pair.TryGetValue(s, out x) ? x : "", s)); } foreach (string x in go) l.Add(Change(after, x, "")); foreach (GemNote n in l) { n.Must = true; n.Weight = 30; if (l.Count == 1 && n.Kind == "out") n.Why = Plan.Nice(after.Why); } return l;
        }
        /// <summary>The words for a support that goes in, out or both.</summary>
        static GemNote Change(GemPlan p, string goes, string comes)
        {
            GemNote n = new GemNote(); string skill = Plan.Nice(p.Name); n.Skill = p.Name; n.Out = goes.Length > 0 ? Show(goes) : ""; n.In = comes.Length > 0 ? Show(comes) : ""; n.Kind = goes.Length == 0 ? "add" : comes.Length == 0 ? "out" : "swap"; n.Id = "gem:" + p.Id + ":" + n.Kind + ":" + Pob.Slug(comes.Length > 0 ? n.In : n.Out);
            n.Do = comes.Length == 0 ? "Take " + n.Out + " out of " + skill : "Put " + n.In + " into " + skill; n.Why = goes.Length > 0 && comes.Length > 0 ? "Take " + n.Out + " out for it" : ""; n.Short = goes.Length == 0 ? n.In + " in" : comes.Length == 0 ? n.Out + " out" : n.Out + " out, " + n.In + " in"; return n;
        }

        // ---- looking at all skills together ---------------------------------------------------------------------------------------
        sealed class Want { public Row Row; public string Name = ""; public int Index, Colour, Need, Level; public bool Sits, Vague, Takes, Waits, In; public Extra From; }      // a support of the plan. Sits: it is in the skill now, Vague: its number can't be seen. Takes: it has a socket and enough of its attribute, In: both. Waits: the attribute is missing, Need: how much all supports of this colour need up to this one. Level: from here on the build has enough of it, as its note says ("Rage III from 8"). From: where he has one that isn't needed
        sealed class Extra { public Row Row; public string Skill = "", Name = ""; public Want Want; public bool Used; }      // a support in a socket that it doesn't belong into now. Want: the plan has it there too, but only when there is room or Strength for it
        sealed class Row { public GemPlan Plan; public GemHave Have; public Game.GemInfo Info; public GemReport Report = new GemReport(); public bool Main, Own, Later; public string Comes = ""; public int Place, Level, Room, Blind, Goal, Step; public readonly List<string> Rest = new List<string>(); public List<Want> Wants = new List<Want>(); public List<Extra> Extras = new List<Extra>(); }      // Main: one of the skills that do the damage. Own: made from an uncut gem, so its level is up to him. Comes: "Comes with Gloomform". Later: the build doesn't use it yet. Level: his level, or the one from which on the build uses it. Room: open sockets. Blind: supports that couldn't be named. Goal: the gem level the build wants, 0 when it says nothing. Step: the level its own steps ask for ("Raise both main gems to level 9"). Rest: supports the plan doesn't have here

        /// <summary>
        /// Everything that hangs together: supports can move from skill to skill, and each takes 5 Strength (red), Dexterity (green) or Intelligence (blue), added up over all skills. When there isn't enough for all, the first support of each skill comes first, then what sits in its place already.
        /// The same support may sit in several skills, only a lineage support can be used once. One skill can't hold two supports of the same category. The order of the sockets means nothing.
        /// </summary>
        sealed class Table
        {
            public readonly List<Row> Rows = new List<Row>(); readonly Guide guide; readonly Character me; readonly List<Want> line = new List<Want>(); readonly List<Extra> loose = new List<Extra>(); readonly int[] has = { -1, -1, -1 }, used = new int[3], busy = new int[3]; readonly List<BagThing> bag = new List<BagThing>();      // has: his Strength, Dexterity and Intelligence, -1 when nobody knows. used: how much of it the build's supports take. busy: how much those in the sockets take now

            public Table(Guide g, GemPlan also)
            {
                guide = g; me = g.Me; List<GemPlan> plans = new List<GemPlan>(g.GemsNow()); if (also != null && plans.Contains(also)) also = null; if (also != null) { plans.RemoveAll(delegate(GemPlan x) { return Same(x.Name, also.Name); }); plans.Add(also); }
                foreach (GemPlan p in plans)
                {
                    Row r = new Row(); r.Plan = r.Report.Plan = p; r.Later = p == also; r.Place = Rows.Count; r.Info = Game.Gem(p.Gem) ?? Game.Gem(p.Name); r.Have = me.Gems.Find(delegate(GemHave h) { return Same(h.Name, p.Name); }); r.Comes = Comes(p); r.Own = r.Info != null && r.Info.Own && r.Comes.Length == 0; r.Level = r.Later ? Math.Max(me.Level, p.Level) : me.Level; r.Step = Asked(r, r.Level); r.Goal = Goal(r, r.Level);
                    r.Main = p.Must && (r.Step > 0 || r.Info != null && !r.Info.Aura && (Array.IndexOf(r.Info.Tags, "attack") >= 0 || Array.IndexOf(r.Info.Tags, "spell") >= 0)); Rows.Add(r);
                }
                foreach (BagThing b in me.Bag) for (int i = 0; i < Math.Max(1, b.Count); i++) bag.Add(b); Attributes(); foreach (Row r in Rows) { Compare(r); r.Report.Cut = Made(r); } Share(); foreach (Row r in Rows) Wrong(r); Origins();
                List<Row> order = new List<Row>(Rows); order.Sort(delegate(Row a, Row b) { int c = b.Main.CompareTo(a.Main); if (c == 0) c = Low(a).CompareTo(Low(b)); if (c == 0) c = Hurts(b).CompareTo(Hurts(a)); return c != 0 ? c : a.Place.CompareTo(b.Place); }); foreach (Row r in order) Judge(r);      // one uncut gem in the bag is for the skill that needs it most
            }
            /// <summary>"Comes with Gloomform", when the build gets this skill from gear or class. An earlier entry of the same skill can say so.</summary>
            string Comes(GemPlan p) { foreach (GemPlan x in guide.Build.Gems) if (Same(x.Name, p.Name)) { Match m = Regex.Match(x.Note + " " + x.Why, @"Comes with [^.]+"); if (m.Success) return Plan.Nice(m.Value).Trim(); } return ""; }
            static int Low(Row r) { return r.Have == null || r.Have.Level == 0 ? 99 : r.Have.Level; }
            static bool Hurts(Row r) { return r.Plan.Why.IndexOf("damage", StringComparison.OrdinalIgnoreCase) >= 0; }

            // ---- supports ----
            /// <summary>
            /// His Strength, Dexterity and Intelligence as last seen. Supports that were in their sockets later than that prove that he has at least enough for them.
            /// A number from five levels ago says nothing any more. A new character that nobody has looked at has at least what its class starts with.
            /// </summary>
            void Attributes()
            {
                Game.Cls start = me.Level <= Young && me.Class.Length > 0 ? Game.ClassOf(me.Class) : null; for (int c = 0; c < 3; c++)
                {
                    Known k; if (me.Stats.TryGetValue(Numbers[c], out k)) { then[c] = k.At >= me.LevelAt ? me.Level : LevelThen(k.At); if (then[c] == 0 || then[c] > me.Level - 5) has[c] = (int)k.Value; } else if (start != null) { has[c] = c == 0 ? start.Str : c == 1 ? start.Dex : start.Int; then[c] = -1; }
                    int n = 0; foreach (GemHave h in me.Gems) if (Looked(h)) foreach (string s in h.Supports) if (s != "?" && Colour(s) == c) { busy[c] += Game.SupportNeeds; if (k == null || h.At > k.At) n += Game.SupportNeeds; } least[c] = has[c] >= 0 && n > has[c]; if (least[c]) has[c] = n;
                }
            }
            const int Young = 12; readonly int[] then = new int[3]; readonly bool[] least = new bool[3];      // then: his level when the number was read, 0 when nobody knows, -1 for what his class starts with. least: the supports in his sockets prove more than that number
            /// <summary>His level at that time, from the guide's notes about level-ups ("up:4=1325@2026-12-29 13:28:32"). 0 when there is none that old.</summary>
            int LevelThen(DateTime t)
            {
                int most = 0; foreach (string x in me.Shown) { int i = x.IndexOf('='), k = x.IndexOf('@'), n; DateTime d; if (x.StartsWith("up:", StringComparison.Ordinal) && i > 3 && k > i && int.TryParse(x.Substring(3, i - 3), out n) && n > most && n <= me.Level && DateTime.TryParseExact(x.Substring(k + 1), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) && d <= t) most = n; } return most;
            }
            /// <summary>His numbers were read before his last level: they can be higher now.</summary>
            bool Stale(int c) { return then[c] != me.Level; }
            string YouHave(int c) { return least[c] ? "you have at least " + has[c] : then[c] == me.Level ? "you have " + has[c] : then[c] < 0 ? "you started with " + has[c] : "you had " + has[c] + (then[c] > 0 ? " at level " + then[c] : " before level " + me.Level); }
            static readonly Regex First = new Regex("Give (.+?) to this one first"), From = new Regex(@"\G from (?:level )?(\d+)");
            /// <summary>What the plan wants, and which of it sits in the skill now.</summary>
            void Compare(Row r)
            {
                GemHave h = r.Have; Match m = First.Match(r.Plan.Note); for (int i = 0; i < r.Plan.Supports.Count; i++) { Want w = new Want(); w.Row = r; w.Name = r.Plan.Supports[i]; w.Index = m.Success && Same(m.Groups[1].Value, w.Name) ? -1 : i; w.Colour = Colour(w.Name); int from = Plain(r.Plan.Note).IndexOf(Plain(w.Name) + " from ", StringComparison.OrdinalIgnoreCase); if (from >= 0) { Match f = From.Match(Plain(r.Plan.Note), from + Plain(w.Name).Length); if (f.Success) w.Level = Int(f, 1); } r.Wants.Add(w); line.Add(w); } r.Room = r.Wants.Count; if (h == null) return;
                if (h.Sockets > 0 || h.Whole) r.Room = Math.Max(h.Sockets, h.Supports.Count + h.Free); r.Report.Have = h; r.Report.At = h.At; r.Report.From = h.From; r.Report.Known = Looked(h); r.Rest.AddRange(h.Supports); bool aura = r.Info != null && r.Info.Aura;
                for (int pass = 0; pass < 3; pass++) foreach (Want w in r.Wants) { if (w.Sits) continue; int k = r.Rest.FindIndex(delegate(string x) { return pass == 0 ? Same(x, w.Name) : pass == 1 ? !aura && Better(x, w.Name) : Could(x, w.Name); }); if (k < 0) continue; w.Sits = true; w.Vague = pass == 2; r.Rest.RemoveAt(k); }      // a higher number of an aura's support can cost more Spirit, so there only the exact one counts
                r.Blind = r.Rest.RemoveAll(delegate(string x) { return x == "?"; });
            }
            /// <summary>Hands out sockets and attributes. Sockets go by the order of the plan. An attribute goes to the first support of every skill, then to what is in its place already, then to the others. Skills he doesn't have yet come last. What is short of its attribute leaves its socket to the next one. When nobody has read his numbers at this level, the build's own note decides, if it has one.</summary>
            void Share()
            {
                int[] need = new int[3]; Dictionary<Row, int> next = new Dictionary<Row, int>(), left = new Dictionary<Row, int>(); foreach (Row r in Rows) { next[r] = 0; left[r] = r.Room; }
                for (bool more = true; more; )
                {
                    List<Want> l = new List<Want>(); foreach (Row r in Rows) for (; left[r] > 0 && next[r] < r.Wants.Count; next[r]++) { l.Add(r.Wants[next[r]]); left[r]--; } l.Sort(Before); more = false;
                    foreach (Want w in l) { int c = w.Colour; if (c >= 0) { w.Need = need[c] += Game.SupportNeeds; if (w.Level > 0 && (has[c] < 0 || Stale(c)) ? me.Level < w.Level : has[c] >= 0 && used[c] + Game.SupportNeeds > has[c]) { w.Waits = more = true; left[w.Row]++; continue; } used[c] += Game.SupportNeeds; } w.Takes = true; w.In = w.Sits; }
                }
                line.Sort(Before); foreach (Row r in Rows) { List<Want> miss = r.Blind == 0 ? new List<Want>() : r.Wants.FindAll(delegate(Want w) { return w.Takes && !w.Sits; }); if (miss.Count > 0 && miss.Count <= r.Blind && miss.TrueForAll(delegate(Want w) { return !Look.Knows(w.Name); })) foreach (Want w in miss) { w.Sits = w.In = w.Vague = true; r.Blind--; } }      // some supports have no picture that could be compared. When only such a one is missing and something nobody knows is in the socket, then it fits
            }
            static int Turn(Want w) { return w.Row.Have == null ? 3 : w.Index <= 0 ? 0 : w.Sits ? 1 : 2; }
            static int Before(Want a, Want b) { int c = Turn(a).CompareTo(Turn(b)); if (c == 0) c = a.Index.CompareTo(b.Index); if (c == 0) c = b.Row.Main.CompareTo(a.Row.Main); if (c == 0) c = a.Row.Place.CompareTo(b.Row.Place); return c != 0 ? c : a.Row.Wants.IndexOf(a).CompareTo(b.Row.Wants.IndexOf(b)); }
            /// <summary>What sits in a socket that it doesn't belong into now.</summary>
            void Wrong(Row r) { foreach (Want w in r.Wants) if (w.Sits && !w.Takes) Wrong(r, w.Name, w); foreach (string x in r.Rest) Wrong(r, x, null); }
            void Wrong(Row r, string name, Want w) { Extra e = new Extra(); e.Row = r; e.Skill = r.Have.Name; e.Name = name; e.Want = w; r.Extras.Add(e); loose.Add(e); }
            /// <summary>Finds for each support that is missing the place where he already has one that isn't needed: in another skill of the build, or in one the build doesn't use.</summary>
            void Origins()
            {
                foreach (GemHave h in me.Gems) if (!Rows.Exists(delegate(Row r) { return r.Have == h; })) foreach (string s in h.Supports) if (s != "?") { Extra e = new Extra(); e.Skill = h.Name; e.Name = s; loose.Add(e); }
                foreach (Want w in line) { if (!w.Takes || w.In || !w.Row.Report.Known || w.Row.Blind > 0) continue; Extra best = null; foreach (Extra e in loose) if (!e.Used && e.Row != w.Row && Could(e.Name, w.Name) && (best == null || best.Want != null && e.Want == null)) best = e; if (best != null) { w.From = best; best.Used = true; } }
            }
            BagThing InBag(string id, int from, int to) { BagThing best = null; foreach (BagThing b in bag) if (b.Id == id && b.Level >= from && b.Level <= to && (best == null || b.Level > best.Level)) best = b; return best; }
            /// <summary>Where the support comes from.</summary>
            string Origin(Want w)
            {
                if (w.From != null) return "Take it out of " + Plan.Nice(w.From.Skill) + (w.From.Want != null && w.From.Want.Waits ? ", it helps more here" : ""); Cut c = Game.CutOf(w.Name); BagThing b = c.Level == 0 ? null : InBag("uncut support", c.Level, 99); if (b == null) return c.Line; bag.Remove(b); return "Make it from the Uncut Support Gem in your bag";
            }

            // ---- gem levels ----
            static readonly Regex Raise = new Regex(@"^Raise .+ to (?:level )?(\d+)$"), AtLevel = new Regex(@"gem level (\d+)"), Enough = new Regex(@"^Gem level (\d+)(?: is enough until level (\d+), then up to level (\d+))?");
            sealed class Ask { public Step Step; public int Level; public List<string> Skills = new List<string>(); }
            static readonly ConditionalWeakTable<Build, List<Ask>> asks = new ConditionalWeakTable<Build, List<Ask>>();
            /// <summary>What the build's own steps say about gem levels: "Raise both main gems to level 9", "Raise Eviscerate to 19", "Make both at gem level 11".</summary>
            static List<Ask> Asks(Build b)
            {
                List<string> names = new List<string>(); foreach (GemPlan p in b.Gems) if (!names.Contains(p.Name)) names.Add(p.Name); Func<string, List<string>> of = delegate(string text) { return names.FindAll(delegate(string n) { return Plain(text).IndexOf(Plain(n), StringComparison.OrdinalIgnoreCase) >= 0; }); }; List<Ask> l = new List<Ask>();
                foreach (Step s in b.Steps)
                {
                    Match m = Raise.Match(s.Do); List<string> told = of(s.Do); if (m.Success) { Ask a = new Ask(); a.Step = s; a.Level = Int(m, 1); if (told.Count > 0) a.Skills = told; else foreach (string h in s.How) if (h.IndexOf(" stay", StringComparison.Ordinal) < 0) a.Skills.AddRange(of(h)); l.Add(a); continue; }
                    foreach (string h in s.How) { m = AtLevel.Match(h); if (!m.Success) continue; Ask a = new Ask(); a.Step = s; a.Level = Int(m, 1); a.Skills = of(h); if (a.Skills.Count == 0) a.Skills = told; l.Add(a); }
                }
                return l;
            }
            /// <summary>The level the build's own steps ask for up to now, 0 when none names this skill.</summary>
            int Asked(Row r, int level) { int best = 0; foreach (Ask a in asks.GetValue(guide.Build, Asks)) if (a.Level > best && a.Step.Level <= level && a.Skills.Contains(r.Plan.Name) && guide.StateOf(guide.StepOf(a.Step.Id)) != State.Skipped) best = a.Level; return best; }
            static int Int(Match m, int group) { return int.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture); }
            static int Reach(int level) { int n = 1; while (n < 20 && Game.GemLevels[n + 1] <= level) n++; return n; }      // the highest gem level a character of this level can use
            /// <summary>The gem level the build wants now. Its steps come first, then its note: "Gem level 5 is enough until level 16, then up to level 8". 0 when it says nothing.</summary>
            static int Goal(Row r, int level)
            {
                if (!r.Own) return 0; if (r.Step > 0) return Math.Max(r.Info.Tier, Math.Min(r.Step, Reach(level))); Match m = Enough.Match(r.Plan.Note); return !m.Success ? 0 : Math.Max(r.Info.Tier, Math.Min(Reach(level), m.Groups[2].Success && level >= Int(m, 2) ? Int(m, 3) : Int(m, 1)));      // no gem is lower than the uncut gem that makes it
            }
            /// <summary>Which uncut gem makes the skill. It gets the level of the uncut one, so that has to be the one the build wants now, as far as his attributes allow it.</summary>
            Cut Made(Row r)
            {
                Cut c = Game.CutOf(r.Info == null ? r.Plan.Name : r.Info.Id); if (r.Comes.Length > 0) { c = new Cut(); c.Text = c.Line = r.Comes; return c; } if (!r.Own || c.Level == 0) return c; int want = r.Goal > 0 ? r.Goal : r.Main ? Reach(r.Level) : 0; 
                if (want > 0) { while (!r.Later && want > c.Level && Lacks(r, want) >= 0) want--; c.Want = Math.Max(want, c.Level); c.Text = c.Kind + " (Level " + c.Want + ")"; c.Line = "Make it from an " + c.Text; }
                if (!r.Later && r.Have != null && r.Have.Level >= Math.Max(c.Want, c.Level)) c.Line = Next(r, r.Have.Level, c.Kind); return c;
            }
            /// <summary>For a gem that is high enough now: the next uncut one and from when, "" when the build names none.</summary>
            string Next(Row r, int have, string kind)
            {
                int at = 0, to = 0; foreach (Ask a in asks.GetValue(guide.Build, Asks)) if (a.Level > have && a.Step.Level > me.Level && (at == 0 || a.Step.Level < at) && (r.Plan.Until == 0 || a.Step.Level <= r.Plan.Until) && a.Skills.Contains(r.Plan.Name) && guide.StateOf(guide.StepOf(a.Step.Id)) != State.Skipped) { at = a.Step.Level; to = a.Level; }
                Match m = Enough.Match(r.Plan.Note); if (m.Success && m.Groups[2].Success && Int(m, 3) > have) { int up = Math.Max(have + 1, Math.Min(Int(m, 3), Reach(Int(m, 2)))), from = Math.Max(Int(m, 2), Game.GemLevels[up]); if (from > me.Level && (at == 0 || from < at) && (r.Plan.Until == 0 || from <= r.Plan.Until)) { at = from; to = up; } } return at == 0 ? "" : "Next: " + kind + " (Level " + to + ") at level " + at;
            }
            static int Need(Game.GemInfo i, int level, int c) { return Game.GemNeeds(level, c == 0 ? i.Str : c == 1 ? i.Dex : i.Int); }
            /// <summary>The attribute of which this gem level needs more than he has, or -1.</summary>
            int Short(Game.GemInfo i, int level) { int worst = -1, most = 0; for (int c = 0; c < 3; c++) { int gap = Need(i, level, c) - has[c]; if (has[c] >= 0 && gap > most) { most = gap; worst = c; } } return worst; }

            /// <summary>The same for a skill of his. The build's own step says when he has enough for it, so an old number doesn't hold it back.</summary>
            int Lacks(Row r, int level) { int c = Short(r.Info, level); return c >= 0 && Stale(c) && r.Step >= level ? -1 : c; }

            // ---- one skill ----
            GemNote Note(Row r, string kind, string key, string say, string shorter, string why, bool must, int weight) { GemNote n = new GemNote(); n.Id = "gem:" + r.Plan.Id + ":" + kind + (key.Length > 0 ? ":" + key : ""); n.Kind = kind; n.Skill = r.Plan.Name; n.Do = say; n.Short = shorter; n.Why = why; return Put(r, n, must, weight); }
            static GemNote Put(Row r, GemNote n, bool must, int weight) { while (r.Report.Notes.Exists(delegate(GemNote x) { return x.Id == n.Id; })) n.Id += ":2"; n.Must = must && !r.Later; n.Weight = weight + (n.Must ? 0 : 100); r.Report.Notes.Add(n); return n; }
            string Soon(GemPlan p) { return p.Level > me.Level ? "From level " + p.Level : "Later"; }
            static void Say(GemReport o, string word, Tone t) { o.Word = word; o.Tone = t; }
            void Judge(Row r)
            {
                GemReport o = r.Report; GemPlan p = r.Plan; GemHave h = r.Have; string name = Plan.Nice(p.Name); if (h == null) { Missing(r, name); return; } bool aside = false, unseen = false;
                if (p.Set == 1 || p.Set == 2)
                {
                    // the sign beside a skill shows one weapon set, also when both are ticked. The wrong one is always wrong, the right one only looks right
                    string good = Set(p.Set), bad = Set(3 - p.Set); unseen = h.Set != 1 && h.Set != 2; aside = h.Set == 3 - p.Set && (p.Set == 1 || me.Gear.ContainsKey("Weapon set 2") || me.Gear.ContainsKey("Offhand set 2") || guide.WearNow("Weapon set 2") != null || guide.WearNow("Offhand set 2") != null);
                    if (aside) { GemNote n = Note(r, "set", good, "Set " + name + " to weapon set " + good, "Weapon set " + good + ", not " + bad, "Arrow beside its damage: tick " + good + ", untick " + bad, true, 10); n.In = good; n.Out = bad; } else if (unseen && h.From == Sources.Screen) Note(r, "unread", "set", name + " belongs into weapon set " + good, "Only for weapon set " + good, "I couldn’t see which set it uses", false, 90).In = good;
                }
                foreach (Want w in r.Wants) o.States.Add(w.In ? w.Vague ? "maybe" : "in" : !w.Takes && r.Extras.Exists(delegate(Extra e) { return e.Want == w && !e.Used; }) ? "in" : !o.Known || r.Blind > 0 && w.Takes ? "" : w.Waits ? "wait" : w.Takes ? "missing" : "room");
                int add = 0, swap = 0, outs = 0, soft = 0; if (o.Known) { Supports(r, name); foreach (GemNote n in o.Notes) if (n.Kind == "add") add++; else if (n.Kind == "out") outs++; else if (n.Kind == "swap") { if (n.Mild) soft++; else swap++; } } int real = add + swap + outs; GemNote up = Levels(r, name); if (o.Known && real + soft == 0) More(r, name);
                bool lost = r.Blind > 0 && r.Wants.Exists(delegate(Want w) { return w.Takes && !w.In; }), level = r.Own && h.Level == 0, vague = p.Set > 0 || r.Wants.Exists(delegate(Want w) { return w.Vague; }), later = o.States.Contains("wait") || o.States.Contains("room") || o.Notes.Exists(delegate(GemNote n) { return n.Kind == "wait"; });
                if (r.Later) Say(o, Soon(p), Tone.Info); else if (up != null && up.Must && up.Kind == "wait") Say(o, "Can’t be used now", Tone.Warning); else if (aside) Say(o, "Wrong weapon set", Tone.Warning);
                else if (real > 0) Say(o, add == real ? add == 1 ? "1 support missing" : add + " supports missing" : swap == real ? swap == 1 ? "1 wrong support" : swap + " wrong supports" : outs == real ? outs == 1 ? "1 support too many" : outs + " supports too many" : real + " supports to change", Tone.Warning);
                else if (up != null && up.Kind == "level") Say(o, "Level " + h.Level + ", could be " + up.In, Tone.Step); else if (soft > 0) Say(o, soft == 1 ? "1 support could be better" : soft + " supports could be better", Tone.Step);
                else if (!o.Known && p.Supports.Count > 0) Say(o, "Supports not read yet", Tone.Info); else if (lost) Say(o, r.Blind == 1 ? "1 support not recognised" : r.Blind + " supports not recognised", Tone.Info); else if (level) Say(o, "Looks right", Tone.Good);      // a level that gear has raised stands there in blue, then the gem's own can't be seen
               
                else { o.Good = true; Say(o, vague ? later ? "Right so far" : "Looks right" : later ? "Done for now" : "Done", Tone.Good); } Sort(o.Notes);
            }
            /// <summary>A skill of the build that he was never seen with. Only an import shows all skills, a picture ends where the window ends.</summary>
            void Missing(Row r, string name)
            {
                GemReport o = r.Report; bool all = me.PobFile == PobLive.Name && me.PobAt >= me.LevelAt && me.PobAt > DateTime.MinValue, looked = me.SkillsAt >= me.LevelAt && me.SkillsAt > DateTime.MinValue; foreach (Want w in r.Wants) o.States.Add(""); if (r.Later) { Say(o, Soon(r.Plan), Tone.Info); return; } if (all) { o.At = me.PobAt; o.From = Sources.Pob; Say(o, "Missing", Tone.Warning); } else Say(o, "Not seen yet", Tone.Info);
                int c = r.Own ? Lacks(r, r.Info.Tier) : -1; if (c >= 0) { Wait(r, r.Info.Tier, c, name + " has to wait", "Has to wait", "It needs " + Need(r.Info, r.Info.Tier, c) + " " + Sheet.Name(Numbers[c]) + ", " + YouHave(c), false, 77); return; }      // also its lowest gem asks for more than he has
                if (!all && !looked) return; Game.GemInfo i = r.Info; string get = o.Cut.Line; if (r.Own) { BagThing b = InBag(i.Spirit ? "uncut spirit" : "uncut skill", i.Tier, Math.Max(i.Tier, Reach(me.Level))); if (b != null) { get = "Make it from the " + o.Cut.Kind + " (Level " + b.Level + ") in your bag"; bag.Remove(b); } }
                Note(r, "skill", "", "Add " + name, get.Length > 0 ? get : "Add it", all ? "" : "Have it? Scroll down to it in your skills once", all && r.Plan.Must, 20).Get = get;
            }

            /// <summary>What goes in and out. Since 1.0 The Hooded One gives back an uncut gem of the same kind and level for a gem that isn't needed, for gold ("Gem Reshaping", in every town from act 1 on).</summary>
            void Supports(Row r, string name)
            {
                GemHave h = r.Have; List<Want> miss = r.Wants.FindAll(delegate(Want w) { return w.Takes && !w.In; }); List<Extra> bad = r.Extras.FindAll(delegate(Extra e) { return true; }); int free = h.Whole ? h.Free : h.Sockets > 0 ? Math.Max(0, h.Sockets - h.Supports.Count) : 99;
                if (r.Blind > 0 && miss.Count > 0)      // it can be any of those that seem to be missing, so nothing is said about them
                {
                    string why = h.Whole && h.Free > 0 ? h.Free == 1 ? "One socket is empty" : h.Free + " sockets are empty" : miss.Count == 1 ? "It should be " + Plan.Nice(miss[0].Name) : "Its icon isn’t known to me"; Note(r, "unread", "support", name + ": " + (r.Blind == 1 ? "1 support" : r.Blind + " supports") + " not recognised", r.Blind == 1 ? "1 support not recognised" : r.Blind + " supports not recognised", why, false, 70); return;
                }
                bad.Sort(delegate(Extra x, Extra y) { int c = (x.Want != null).CompareTo(y.Want != null); return c != 0 ? c : x.Want == null ? r.Extras.IndexOf(x).CompareTo(r.Extras.IndexOf(y)) : y.Want.Index.CompareTo(x.Want.Index); }); Dictionary<Want, Extra> pair = new Dictionary<Want, Extra>();      // first what doesn't belong to this skill at all, then what the build wants least
                foreach (Want w in miss) { string c = Category(w.Name); Extra e = bad.Find(delegate(Extra x) { return c.Length > 0 && Category(x.Name) == c; }); if (e != null) { pair[w] = e; bad.Remove(e); } }      // two of one category never fit into one skill, so this one goes in any case
                foreach (Want w in miss)
                {
                    int place = (r.Main ? 30 : 50) + Math.Max(0, w.Index) * 2; Extra e; bool same = pair.TryGetValue(w, out e); if (!same && free <= 0 && bad.Count > 0) { e = bad[0]; bad.RemoveAt(0); } if (e == null && free <= 0) continue; Cut made = Game.CutOf(w.Name); string get = Origin(w); if (e != null && get == made.Line && made.Level > 0 && me.Level >= 10 && Game.CutOf(e.Name).Level >= made.Level) get = "The Hooded One turns the old one back into an uncut gem: make it from that"; GemNote n = Change(r.Plan, e == null ? "" : e.Name, w.Name); n.Get = get; string first = Clear(w, e);
                    if (first.Length > 0) n.Why = first; else if (e == null) n.Why = get; if (e == null) { free--; Put(r, n, r.Plan.Must && (h.Whole || h.Sockets > 0 || w.Index < 2), place); continue; } n.Mild = same && Better(w.Name, e.Name) || e.Want != null; Put(r, n, r.Plan.Must && !n.Mild, n.Mild ? place + 40 : place + 1);
                }
                if (!h.Supports.Contains("?")) foreach (Extra e in bad)
                {
                    if (e.Used || e.Want != null) continue; int c = Colour(e.Name); Want waits = c < 0 ? null : line.Find(delegate(Want w) { return w.Waits && w.Colour == c && w.Row.Have != null; }); if (!Dropped(r.Plan, e.Name) && waits == null) continue;      // his own choice, in a socket the build doesn't need
                    GemNote n = Change(r.Plan, e.Name, ""); n.Why = waits != null ? "It takes 5 " + Sheet.Name(Numbers[c]) + ", " + Plan.Nice(waits.Name) + " needs them" : r.Plan.Why.IndexOf(" out", StringComparison.Ordinal) > 0 ? Plan.Nice(r.Plan.Why) : "The build doesn’t use it here any more"; Put(r, n, r.Plan.Must, 45);
                }
                for (int c = 0; c < 3; c++)
                {
                    List<Want> l = r.Wants.FindAll(delegate(Want w) { return w.Waits && w.Colour == c && !r.Extras.Exists(delegate(Extra e) { return e.Want == w && !e.Used; }); }); if (l.Count == 0) continue; int need = 0; foreach (Want w in l) need = Math.Max(need, w.Need); string names = Plan.And(l.ConvertAll<string>(delegate(Want w) { return Plan.Nice(w.Name); })), what = l.Count == 1 ? names + (l[0].Level > me.Level ? " from level " + l[0].Level : " comes later") : l.Count + " " + Colours[c] + " supports come later";
                    Note(r, "wait", Numbers[c], name + ": " + what, names + " later", char.ToUpperInvariant(Colours[c][0]) + Colours[c].Substring(1) + " supports need " + need + " " + Sheet.Name(Numbers[c]) + " in all" + (has[c] < 0 ? "" : ", " + YouHave(c)), false, 80);
                }
            }
            /// <summary>Is there enough of the attribute right now? If something else has to go out for it first: which one. "" when it simply fits. An old number can be too low, then it is only a hint.</summary>
            string Clear(Want w, Extra goes)
            {
                int c = w.Colour, was = goes == null ? -1 : Colour(goes.Name), more = w.From == null ? Game.SupportNeeds : 0; string first = ""; if (c < 0) return ""; if (was >= 0) busy[was] -= Game.SupportNeeds;
                if (more > 0 && has[c] >= 0 && busy[c] + more > has[c]) { Extra v = null; foreach (Extra e in loose) if (e != goes && !e.Used && Colour(e.Name) == c && (v == null || Later(e) > Later(v))) v = e; string which = v == null ? "" : Show(v.Name) + " out of " + Plan.Nice(v.Skill); if (v != null && Stale(c)) first = "Not enough " + Sheet.Name(Numbers[c]) + "? Take " + which; else if (v != null) { v.Used = true; busy[c] -= Game.SupportNeeds; first = "First take " + which + ", " + Sheet.Name(Numbers[c]) + " is short"; } } busy[c] += more; return first;
            }
            static int Later(Extra e) { return e.Want == null ? 99 : e.Want.Index; }
            /// <summary>The build had this support in the same skill before, and has taken it out.</summary>
            bool Dropped(GemPlan p, string entry) { return guide.Build.Gems.Exists(delegate(GemPlan x) { return x != p && Same(x.Name, p.Name) && x.Level < p.Level && x.Supports.Exists(delegate(string s) { return Could(entry, s); }); }); }

            /// <summary>Could the gem be higher? Then this note, otherwise null.</summary>
            GemNote Levels(Row r, string name)
            {
                Game.GemInfo i = r.Info; GemHave h = r.Have; if (!r.Own || r.Later) return null; string kind = i.Spirit ? "Uncut Spirit Gem" : "Uncut Skill Gem"; int goal = r.Goal > 0 ? r.Goal : Reach(me.Level), c;
                if (h.Level == 0) { if (goal > 1 && (r.Main || r.Goal > 0)) Note(r, "unread", "level", name + ": gem level not known", "Gem level not known", "The build wants level " + goal + ". A folded row or a blue number hides it", false, 75).In = goal.ToString(CultureInfo.InvariantCulture); return null; }
                Known now; if (h.From == Sources.Screen && h.Level <= 20 && (c = Short(i, h.Level)) >= 0 && !Stale(c) && me.Stats.TryGetValue(Numbers[c], out now) && now.At >= h.At) return Wait(r, h.Level, c, name + " needs " + Need(i, h.Level, c) + " " + Sheet.Name(Numbers[c]), "Needs " + Need(i, h.Level, c) + " " + Sheet.Name(Numbers[c]), "You have " + has[c] + ", so you can’t use it now", true, 5);
                if (h.Level >= goal) return null; int can = goal; while (can > h.Level && Lacks(r, can) >= 0) can--; BagThing b = can > h.Level ? InBag(kind.ToLowerInvariant().Replace(" gem", ""), h.Level + 1, can) : null; if (r.Step == 0 && b == null && goal - h.Level < (r.Main ? 1 : r.Goal > 0 ? 2 : 3)) return null;      // auras and the like only when they are far behind
                if (can == h.Level) { c = Lacks(r, h.Level + 1); return Wait(r, h.Level + 1, c, name + ": level " + (h.Level + 1) + " has to wait", "Level " + (h.Level + 1) + " has to wait", "It needs " + Need(i, h.Level + 1, c) + " " + Sheet.Name(Numbers[c]) + ", " + YouHave(c), false, 78); }
                if (b != null) bag.Remove(b); int to = b != null ? b.Level : can; string number = to.ToString(CultureInfo.InvariantCulture); GemNote n = Note(r, "level", number, b != null ? "Use the " + kind + " (Level " + to + ") on " + name : "Raise " + name + " to level " + to, "Could be level " + to, b != null ? "It lies in your bag. " + name + " is level " + h.Level : "Use an " + kind + " (Level " + to + ") on it", b != null, r.Main ? 40 : 60); n.In = number; n.Out = h.Level.ToString(CultureInfo.InvariantCulture); return n;
            }
            GemNote Wait(Row r, int level, int c, string say, string shorter, string why, bool must, int weight) { GemNote n = Note(r, "wait", "level-" + Numbers[c], say, shorter, why, must, weight); n.In = level.ToString(CultureInfo.InvariantCulture); return n; }

            /// <summary>All sockets are filled as they should be. Then one more can be worth it: the orbs set a skill gem to 3, 4 or 5 sockets.</summary>
            void More(Row r, string name)
            {
                GemHave h = r.Have; if (!r.Main || !h.Whole || h.Free > 0 || r.Blind > 0 || h.Sockets < 2 || h.Sockets > 4) return; List<Want> l = r.Wants.FindAll(delegate(Want w) { return !w.Takes && !w.Waits && (w.Colour < 0 || has[w.Colour] < 0 || used[w.Colour] + Game.SupportNeeds <= has[w.Colour]); }); if (l.Count == 0) return;
                int to = Math.Min(h.Sockets < 4 ? 4 : 5, h.Sockets + l.Count); l = l.GetRange(0, Math.Min(l.Count, to - h.Sockets)); string orb = "A " + (to == 3 ? "Lesser" : to == 4 ? "Greater" : "Perfect") + " Jeweller’s Orb"; Note(r, "socket", to.ToString(CultureInfo.InvariantCulture), orb + " for " + name, orb + " makes " + to + " sockets", "Then there is room for " + Plan.And(l.ConvertAll<string>(delegate(Want w) { return Plan.Nice(w.Name); })), false, 85);
            }
        }
    }
}
