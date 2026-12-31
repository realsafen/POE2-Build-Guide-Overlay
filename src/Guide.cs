using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace BuildGuide
{
    /// <summary>What to do now, what comes next, what to warn about, and when something pops up. No windows, no files, no clock of its own.
    /// Everything it shows follows from the build and the character. What it must remember stands in the character's file, so a restart changes nothing.</summary>
    sealed partial class Guide
    {
        /// <summary>One step about a point of the normal tree. The same point can come up again: taken, given back, taken once more.</summary>
        sealed class Spot { public Step S; public string Key = ""; public Game.Node Node; public Spot After; public int Place; public bool Big, Again; }      // Big: part of the big respec. Again: not the first step about this point

        readonly Func<DateTime> now; readonly Dictionary<string, Step> ids = new Dictionary<string, Step>(); readonly Dictionary<string, Spot> spots = new Dictionary<string, Spot>();      // spots: the first step about a point, by the log's name
        readonly List<Spot> tree = new List<Spot>(); readonly List<Step> crown = new List<Step>(), trials = new List<Step>(), quests = new List<Step>(); readonly List<KeyValuePair<Need, Step>> wants = new List<KeyValuePair<Need, Step>>(); readonly Dictionary<Step, Step> words = new Dictionary<Step, Step>(), mates = new Dictionary<Step, Step>();      // crown: ascendancy points. wants: what must be ready for the big respec, with the step that settles it. words: how such an item is called before the change: "Buy Gloomform", not "Wear Gloomform". mates: the second and third ring, with the first one
        readonly Step change; readonly int start, big = int.MaxValue; readonly State[] state; readonly List<Step> later = new List<Step>(), way = new List<Step>(); List<Step> open = new List<Step>(); int done, spend, idle, act, deep; bool stale = true, begun, gate; long stamp; DateTime began;      // change: the step for the big respec, big: its level. begun: he has started it. gate: everything for it is there. idle: free points the build has no use for yet. way: points of the normal tree that are possible now, in the order in which they hang together
        readonly List<Step> bound = new List<Step>(); readonly HashSet<Step> anew = new HashSet<Step>();      // bound: steps that need another one first. anew: things to do and to buy that belong to the new build only
        readonly List<Step> unseen = new List<Step>(); readonly HashSet<Step> blind = new HashSet<Step>(); readonly Dictionary<int, double> ups = new Dictionary<int, double>(); readonly Dictionary<string, KeyValuePair<int, double>> came = new Dictionary<string, KeyValuePair<int, double>>(); double lived; DateTime heard, looked, ready;      // unseen: possible now, but nothing can show whether they are done, so they stepped aside. blind: points he probably took before the log follows him. ups: seconds of play when he reached a level. came: level and seconds when a step came up another way ("*": the big change). lived: seconds of play until `heard`, the last line that was counted. looked: the newest thing he was seen wearing. ready: when the big change became possible, from then on he takes points for the new tree
        readonly HashSet<string> been = new HashSet<string>(); readonly List<Action> back = new List<Action>(); readonly ConditionalWeakTable<Step, List<Step>> bundles = new ConditionalWeakTable<Step, List<Step>>();

        public Guide(Build build, Character me, Func<DateTime> now)
        {
            Build = build; Me = me; this.now = now; Steps = Plan.Steps(build); state = new State[Steps.Count]; Game.Cls c = Game.ClassOf(build.Class); start = c == null ? 0 : c.Start; change = Plan.BigChange(build, Steps); if (build.Respec != null && build.Respec.Level > 1) big = build.Respec.Level; bool on = false;
            foreach (Step s in Steps)
            {
                ids[s.Id] = s; if (s.Kind == Kind.Trial) trials.Add(s); else if (s.Kind == Kind.Quest) quests.Add(s); if (s.Take == null) continue; if (s.Take.Trial > 0) { crown.Add(s); continue; }
                Spot p = new Spot(), q; p.S = s; p.Node = Plan.NodeOf(s.Take); p.Key = Key(s.Take); p.Place = tree.Count; on |= s.Take.Out && s.Level >= big; p.Big = on; tree.Add(p); if (!spots.TryGetValue(p.Key, out q)) { spots[p.Key] = p; continue; } while (q.After != null) q = q.After; q.After = p; p.Again = true;
            }
            if (build.Respec != null) foreach (Need n in build.Respec.Needs) { Step s; if (ids.TryGetValue(n.Step, out s) || ids.TryGetValue("need:" + n.Id, out s)) { wants.Add(new KeyValuePair<Need, Step>(n, s)); if (s.Wear == null || s.Level < big) continue; Step w = new Step(); w.Id = s.Id; w.Kind = s.Kind; w.Level = s.Level; w.Order = s.Order; w.Must = true; w.Wear = s.Wear; w.How = s.How; w.Do = Plan.Nice(n.Do); w.Why = Plan.Nice(n.Why); words[s] = w; } }
            foreach (Step s in new List<Step>(words.Keys)) { List<Step> l = new List<Step>(); l.Add(s); if (Family(s.Wear.Slot) == "Ring") foreach (Step x in Steps) if (x.Wear != null && x.Level == s.Level && !words.ContainsKey(x) && Family(x.Wear.Slot) == "Ring") { l.Add(x); mates[x] = s; } if (l.Count > 1) bundles.Add(words[s], l); }      // "the three rings" are one thing on the list
            foreach (Step s in Steps)
            {
                if (s.After.Length > 0 && ids.ContainsKey(s.After)) bound.Add(s); if ((s.Kind == Kind.Change || s.Kind == Kind.Buy) && s.Level >= big && s != change && !wants.Exists(delegate(KeyValuePair<Need, Step> p) { return p.Value == s; }) && !build.Gems.Exists(delegate(GemPlan g) { return g.Level < big && (g.Until == 0 || g.Until >= big - 1) && s.Do.IndexOf(Plan.Nice(g.Name), StringComparison.Ordinal) >= 0; })) anew.Add(s);      // "Raise Engage and Eviscerate to 16" is right for the old build too
            }
            Springs(); if (!Fits) return; me.Build = build.Id; if (me.Area.Length > 0) Remember(Been + me.Area); bool first = Remember(With + build.Id);
            if (first ? me.Level > Young : me.Level - me.ToldLevel > Gap) { me.ToldLevel = me.Level; me.Agreed = false; Remember(Unsure + build.Id); } else if (first) { me.ToldLevel = 0; me.Agreed = true; } if (Note(Up) == null) { if (first ? me.Level <= Young : me.Shown.Contains("level:2")) me.Shown.Add(Up + "1=0"); if (!first) Before(me.ToldLevel); } string trip = Note(Trip); if (trip != null) { string[] w = trip.Substring(Trip.Length).Split(' '); place = w[w.Length - 1] == "+" && w.Length > 1 ? w[w.Length - 2] : w[w.Length - 1]; } looked = Newest(); Proofs(); Work(); if (begun && !came.ContainsKey("*")) { me.Shown.Add(Came + "*=" + big + "|-999999"); stale = true; }
        }
        public readonly Build Build; public readonly Character Me; public readonly List<Step> Steps;
        // the guide's own notes among the pop-ups in Me.Shown: areas he has been to, areas since the last town, rewards that were counted, rewards nobody knows the quest of, "not done after all", seconds of play when a level or a step came up ...
        const string Been = "been:", Trip = "trip:", Paid = "paid:", Ask = "ask:", Not = "not:", With = "with:", Unsure = "late:", Yes = "yes:", Played = "play:", Up = "up:", Came = "came:", Given = "given:", Thanks = "thanks:", Likely = "likely:", Ready = "ready:", There = "was:", Seen = "import:", Wait = "wait:", Free = "free:", Told = "told:", Had = "had:", Held = "held:", Fought = "fought:", Sheeted = "sheet:", Tip = "tip:", Put_ = "away:", Noted = "note:"; const int Young = 3, Gap = 5, Grown = 65; const double Enough = 300, Pause = 180;      // up to level 3 there is nothing to ask. A gap of more than 5 levels is asked about, a smaller one gives a summary. Enough: seconds of play after which a step that nobody can check steps aside. Pause: so much counts at most between two lines
        string Note(string kind) { foreach (string x in Me.Shown) if (x.StartsWith(kind, StringComparison.Ordinal)) return x; return null; }
        bool Remember(string note) { if (Me.Shown.Contains(note)) return false; Me.Shown.Add(note); return true; }
        /// <summary>false: this character has another class than the build needs. A class that isn't known yet is no reason to complain.</summary>
        public bool Fits { get { return Me.Class.Length == 0 || Build.Class.Length == 0 || Game.BaseClass(Me.Class) == Build.Class; } }

        // ---- what to show ---------------------------------------------------------------------------------------------
        public State StateOf(Step s) { Step x; Work(); return s != null && ids.TryGetValue(s.Id, out x) ? state[x.Order] : State.Later; }
        public Step StepOf(string id) { Step s; return id != null && ids.TryGetValue(id, out s) ? s : null; }
        /// <summary>The one thing for the small view, or null when nothing can be done now. Many points at once are said together: "Give back 67 points".</summary>
        public Step Current { get { Work(); return open.Count > 0 ? open[0] : null; } }
        /// <summary>Possible now, best first: points, then what lies in this area, then things to use, wear and buy, then quests elsewhere. The newest level comes first, within a level build order.</summary>
        public List<Step> Now(int max) { Work(); return open.GetRange(0, Math.Min(Math.Max(0, max), open.Count)); }
        /// <summary>Comes later, in build order.</summary>
        public List<Step> Next(int max) { Work(); return later.GetRange(0, Math.Min(Math.Max(0, max), later.Count)); }
        /// <summary>Possible now, but nothing can show whether he has done it (gear, gems, things to buy, some quests). They step aside by themselves, so nothing gets stuck. Newest first, within a level what the build needs most.</summary>
        public List<Step> Unchecked() { Work(); return new List<Step>(unseen); }
        /// <summary>The boss of this step is being fought right now, or null.</summary>
        public Step Fighting { get { return fight != null && Me.Area == fightIn && Math.Abs((now() - fightAt).TotalMinutes) < 5 && !Over(StateOf(fight)) ? fight : null; } }
        /// <summary>When a step was done or skipped, and how the program knows. Null when it is open.</summary>
        public Mark MarkOf(Step s)
        {
            Mark m; DateTime t; State x = StateOf(s); if (s == null || !ids.TryGetValue(s.Id, out s)) return null; if (Me.Marks.TryGetValue(s.Id, out m)) return m; if (x != State.Done) return null;
            if (s.Take != null) { string k = Key(s.Take); if (!s.Take.Out && Me.Points.TryGetValue(k, out t) || Me.Refunds.TryGetValue(k, out t)) return new Mark(false, t, t == Me.PointsAt && Me.PointsFrom.Length > 0 ? Me.PointsFrom : Sources.Log); return null; }
            if (s == change) return new Mark(false, began, Sources.Log); if (s.Kind != Kind.Trial) return null; List<DateTime> l = new List<DateTime>(); foreach (KeyValuePair<string, DateTime> p in Me.Points) if (Crowned(p.Key)) l.Add(p.Value); l.Sort(); int i = 0; foreach (Step y in trials) { if (y == s) break; i += y.Ascendancy > 0 ? y.Ascendancy : 2; } return i < l.Count ? new Mark(false, l[i], Sources.Log) : null;
        }
        public int Done { get { Work(); return done; } }
        /// <summary>The level that counts for the build: his own, but the one before the big change (64) as long as he hasn't begun it, and the one of the big change when he has done it a little too early.</summary>
        public int BuildLevel { get { Work(); return OldWay(); } }
        /// <summary>Does this item, rune or skill of the build count now? Its time has come and isn't over, his level is high enough for it, and what has to be done before it is settled. As long as it doesn't, the older one counts.</summary>
        public bool Counts(Step s) { Work(); return s != null && ids.TryGetValue(s.Id, out s) && (s.Wear != null ? Timely(s) : s.Gem != null && s.Level <= OldWay() && !Gone(s) && !Waits(s)); }
        /// <summary>Its level is there, but this has to be done first: Way of the Stonefist before the gloves with three lines. Null when nothing is in the way.</summary>
        public Step WaitsFor(Step s) { Work(); return s != null && ids.TryGetValue(s.Id, out s) && !Over(state[s.Order]) && s.Level <= OldWay() && Waits(s) ? StepOf(Behind(s)) : null; }
        /// <summary>Unspent passive points, -1 when it isn't known for sure.</summary>
        public int PointsToSpend { get { Work(); return spend; } }

        // ---- how far everything is ------------------------------------------------------------------------------------
        void Work()
        {
            long s = Me.Level * 31L + Me.Points.Count * 1009L + Me.Refunds.Count * 100003L + Me.Marks.Count * 10000019L + Me.QuestPoints * 7919L + Me.Shown.Count * 65537L + Me.PointsAt.Ticks + Me.LevelAt.Ticks * 3 + Me.AreaAt.Ticks * 5 + Me.TreeAt.Ticks * 7 + Me.TreeFull.Ticks * 11 + Me.Picks.Count * 17L + (Me.PointsWhole ? 1 : 0) + Me.Class.Length * 13L; if (!stale && s == stamp) return;      // another guide may have been in charge of the same character meanwhile
            stale = false; stamp = s; swaps = null; later.Clear(); unseen.Clear(); otherwise.Clear(); done = 0; spend = -1; Places(); bool fits = Fits, again; int rounds = 0; State[] was = new State[bound.Count];
            do
            {
                bool had = begun; for (int i = 0; i < was.Length; i++) was[i] = state[ids[bound[i].After].Order]; Crown(); foreach (Step x in Steps) if (x.Take == null && x.Kind != Kind.Trial && x.Gem == null && x.Kind != Kind.Change) state[x.Order] = Plain(x);
                gate = Missing().Count == 0; Points(); foreach (Step x in Steps) if (x.Gem != null || x.Kind == Kind.Change) state[x.Order] = Plain(x); again = had != begun; for (int i = 0; i < was.Length; i++) again |= was[i] != state[ids[bound[i].After].Order];
            }
            while (again && ++rounds < 5);      // once more when something moved that others wait for: the helmet waits for a point, a point for the chest. Or when the points have just shown that the big change has begun, as after every start of the program: his gear has to know that too
            carries.Clear(); foreach (BagThing b in Me.Bag) { QuestItem q = Quests.Now(b, Me, Waiting); if (q != null) carries.Add(new KeyValuePair<BagThing, QuestItem>(b, q)); } List<Step> l = new List<Step>();
            foreach (Step x in Steps) { State t = state[x.Order]; Step main; if (t == State.Done) done++; if (!begun && mates.TryGetValue(x, out main) && !Over(state[main.Order])) continue; if (fits && t == State.Now) { if (Carried(x)) continue; if (!Aside(x)) l.Add(x); else (Otherwise(x) ? otherwise : unseen).Add(x); } else if (fits && t == State.Later) later.Add(x); }
            l.Sort(delegate(Step x, Step y) { int a = Group(x), b = Group(y), c = a != b ? a.CompareTo(b) : a > 2 ? CameAt(y).CompareTo(CameAt(x)) : 0; return c != 0 ? c : Place(x, a).CompareTo(Place(y, b)); }); int k = 0; for (int i = 0; i < l.Count; i++) { Step w; if (l[i].Take != null && l[i].Take.Trial == 0) l[i] = way[k++]; else if (!begun && words.TryGetValue(l[i], out w)) l[i] = w; else if (l[i] == change) l[i] = Reminded(); } open = Bundle(l);
            unseen.Sort(delegate(Step x, Step y) { int c = y.Level.CompareTo(x.Level); if (c == 0) c = y.Must.CompareTo(x.Must); return c != 0 ? c : x.Order.CompareTo(y.Order); }); Queue(later); Queue(unseen); for (int i = 0; i < unseen.Count; i++) { Step w; if (!begun && words.TryGetValue(unseen[i], out w)) unseen[i] = w; else if (likely.Contains(unseen[i].Id)) unseen[i] = Unused(unseen[i]); }
            reports = open.Exists(delegate(Step x) { return x.Gem != null; }) ? GemCheck.All(this) : null; for (int i = 0; i < open.Count; i++) if (open[i].Gem != null) open[i] = Plan.Before(open[i].Gem, Build.Gems) ? Swapped(open[i]) : Made(open[i]); else if (Me.Bag.Count > 0 && open[i].Id.StartsWith("gems-", StringComparison.Ordinal)) open[i] = Handy(open[i]); reports = null;
        }
        /// <summary>A picture has shown that it isn’t done: another thing is in this place, or his gems are lower. Then it isn’t "not checked", the notices say it.</summary>
        readonly List<Step> otherwise = new List<Step>();
        bool Otherwise(Step s)
        {
            if (s.Wear != null) { if (s.Wear.RuneOnly || !s.Wear.Unique || Me.LookedAt.Count == 0) return false; string family = Family(s.Wear.Slot); bool any = false; foreach (string slot in Slots.All) if (Family(slot) == family) { if (!Me.LookedAt.ContainsKey(slot) && (slot == s.Wear.Slot || Me.Gear.ContainsKey(slot))) return false; any |= slot == s.Wear.Slot; } return any; }
            int want; return s.Id.StartsWith("gems-", StringComparison.Ordinal) && int.TryParse(s.Do.Substring(Bare(s.Do).Length), out want) && Lower(s, want).Count > 0;
        }
        /// <summary>The attacks of the build that were seen with a lower level.</summary>
        List<GemHave> Lower(Step s, int want) { List<GemHave> l = new List<GemHave>(); if (Me.Gems.Count > 0) foreach (GemPlan g in Build.Gems) if (g.Level <= s.Level && (g.Until == 0 || g.Until >= s.Level) && Attack(g.Name)) foreach (GemHave h in Me.Gems) if (h.Level > 0 && h.Level < want && Same(h.Name) == Same(g.Name)) l.Add(h); return l; }
        /// <summary>The boss is dead, but his thing counts only when it was used: then that is what the step says.</summary>
        Step Unused(Step s) { if (Array.IndexOf(InBag, s.Id) < 0) return s; QuestItem q = Quests.ForStep(s.Id); if (q == null || q.Text.Length == 0) return s; Step n = Copy(s); n.Do = Plan.Nice(q.Text); n.How = new List<string>(); n.How.Add("Killing the boss isn’t enough. Only then it counts."); return n; }
        /// <summary>"Raise both main gems to level 4", and the gem for it is in his bag.</summary>
        Step Handy(Step s) { int want; if (!int.TryParse(s.Do.Substring(Bare(s.Do).Length), out want)) return s; BagThing b = Me.Bag.Find(delegate(BagThing x) { return x.Id == "uncut skill" && x.Level >= want; }); if (b == null) return s; Step n = Copy(s); n.How.Insert(0, "An Uncut Skill Gem (Level " + b.Level + ") is in your bag."); return n; }
        List<GemReport> reports;      // only while the list is made
        GemReport Report(GemPlan p) { return (reports == null ? null : reports.Find(delegate(GemReport r) { return r.Plan == p; })) ?? GemCheck.Of(p, this); }
        /// <summary>"Add Herald of Ice": the uncut gem with the level the build wants now, and whether there is one in his bag.</summary>
        Step Made(Step s)
        {
            Cut c = Report(s.Gem).Cut; if (c == null || c.Level == 0 || s.How.Count == 0 || !s.How[0].StartsWith("Make it from ", StringComparison.Ordinal)) return s; string id = c.Kind == "Uncut Spirit Gem" ? "uncut spirit" : "uncut skill"; int want = Math.Max(c.Level, c.Want); BagThing best = null;
            foreach (BagThing b in Me.Bag) if (b.Id == id && b.Level >= c.Level && b.Level <= 20 && Game.GemLevels[b.Level] <= Me.Level && (best == null || Math.Abs(b.Level - want) < Math.Abs(best.Level - want))) best = b;
            string line = c.Line + "." + (best == null ? "" : best.Level == want ? " There is one in your bag." : " One of level " + best.Level + " is in your bag."); if (line == s.How[0]) return s; Step n = Copy(s); n.How[0] = line; return n;
        }
        static Step Copy(Step s) { Step n = new Step(); n.Id = s.Id; n.Kind = s.Kind; n.Level = s.Level; n.Order = s.Order; n.Do = s.Do; n.Why = s.Why; n.How = new List<string>(s.How); n.Must = s.Must; n.Area = s.Area; n.AreaLevel = s.AreaLevel; n.Act = s.Act; n.Points = s.Points; n.Spirit = s.Spirit; n.Ascendancy = s.Ascendancy; n.Bonus = s.Bonus; n.After = s.After; n.Take = s.Take; n.Wear = s.Wear; n.Gem = s.Gem; return n; }
        /// <summary>The supports as he really has them, when they were seen: what goes out and what comes in.</summary>
        Step Swapped(Step s) { string plan = Plan.Swap(s.Gem, Build.Gems), real = Change(s); if (real == plan || real.Length == 0) return s; Step n = Copy(s); if (plan.Length > 0 && n.How.Count > 0 && n.How[0] == plan) n.How[0] = real; else n.How.Insert(0, real); return n; }
        string Change(Step s)
        {
            GemReport r = Report(s.Gem); if (r != null && r.Known) { List<string> a = new List<string>(), b = new List<string>(); foreach (GemNote n in r.Notes) if (n.Kind == "swap" || n.Kind == "add" || n.Kind == "out") { if (n.Out.Length > 0 && !a.Contains(n.Out)) a.Add(n.Out); if (n.In.Length > 0 && !b.Contains(n.In)) b.Add(n.In); } if (a.Count + b.Count > 0) return Plan.Swap(a, b); } return Plan.Swap(s.Gem, Build.Gems);
        }
        /// <summary>What has to wait for another step stands behind it: first the helmet, then the point that needs it.</summary>
        void Queue(List<Step> l) { foreach (Step s in tied) { int i = l.IndexOf(s); string first = i < 0 ? "" : Behind(s); int k = first.Length == 0 ? -1 : l.FindIndex(delegate(Step x) { return x.Id == first; }); if (k > i) { l.Insert(k + 1, s); l.RemoveAt(i); } } }
        /// <summary>The big change, with what he should look at first because nothing could show it.</summary>
        Step Reminded()
        {
            List<string> l = new List<string>(); foreach (KeyValuePair<Need, Step> p in wants) if (state[p.Value.Order] == State.Now && Aside(p.Value)) l.Add(Small(Plan.Nice(p.Key.Do))); if (l.Count == 0) return change; if (reminded != null && reminded.How.Count > 0 && reminded.How[0].Length > 0 && remindedFor == l.Count) return reminded;
            Step s = new Step(); s.Id = change.Id; s.Kind = change.Kind; s.Level = change.Level; s.Order = change.Order; s.Do = change.Do; s.Why = change.Why; s.Must = true; s.How.Add("I couldn’t see if you did this: " + (l.Count > 5 ? string.Join(", ", l.ToArray(), 0, 4) + " and " + (l.Count - 4) + " more." : string.Join(", ", l.ToArray()) + ".")); s.How.AddRange(change.How); remindedFor = l.Count; return reminded = s;
        }
        Step reminded; int remindedFor;
        /// <summary>Points settle themselves as soon as the log shows them, so they never hide behind something he forgot to tick. Among the things only he can tick the newest level comes first: the small view moves on also when he never ticks anything.</summary>
        int CameAt(Step s) { KeyValuePair<int, double> c; return (s.After.Length > 0 || costs.ContainsKey(s)) && came.TryGetValue(s.Id, out c) ? Math.Max(s.Level, c.Key) : s.Level; }
        int Group(Step s) { if (s == fight && Fighting != null) return -1; if (s.Take != null || s == change) return 0; if (Me.Level >= big && !begun && wants.Exists(delegate(KeyValuePair<Need, Step> p) { return p.Value == s; })) return 1; if (s.Kind == Kind.Quest || s.Kind == Kind.Trial) return In(s, Me.Area) ? 2 : s.Area.Length == 0 ? 3 : given.Contains(s.Id) ? 4 : 5; return 3; }
        int Place(Step s, int group) { return group == 1 ? wants.FindIndex(delegate(KeyValuePair<Need, Step> p) { return p.Value == s; }) : s.Order; }
        static string Bare(string s) { return s.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'); }
        bool Marked(Step s, bool skipped) { Mark m; return Me.Marks.TryGetValue(s.Id, out m) && m.Skipped == skipped; }
        static bool Over(State x) { return x == State.Done || x == State.Skipped || x == State.Replaced; }
        State Plain(Step s)
        {
            if (Marked(s, false)) return State.Done; if (Marked(s, true)) return State.Skipped; int lvl = Me.Level; if (s == change) return begun ? State.Done : lvl >= big && gate ? State.Now : State.Later;
            if (s.Wear != null) { if (s.Wear.Until > 0 && OldWay() > s.Wear.Until && !Kept(s)) return State.Replaced; foreach (Step x in Steps) if (x.Wear != null && x.Wear.Slot == s.Wear.Slot && x.Level > s.Level && Reached(x) && !Waits(x) && (!x.Wear.RuneOnly || s.Wear.RuneOnly) && !Marked(x, true)) return State.Replaced; return Reached(s) && !Weak(s) && !Waits(s) ? State.Now : State.Later; } if (s.Kind == Kind.Buy && s.Level == 1 && lvl > 1) return State.Replaced;      // "Buy before you start"
            if (s.Gem != null) { lvl = OldWay(); if (Gone(s)) return State.Replaced; } if (s.Kind == Kind.Change) { if (begun && s.Level < big && !s.After.StartsWith("p:", StringComparison.Ordinal)) return State.Replaced; string same = Bare(s.Do); foreach (Step x in Steps) if (x.Kind == Kind.Change && x.Level > s.Level && x.Level <= lvl && x != change && Bare(x.Do) == same) return State.Replaced; }      // "Raise both main gems to level 4" takes the place of "... level 3"
            if (s.Kind == Kind.Quest) return act > 0 && s.Act > act ? State.Later : lvl >= s.Level || s.Act > 0 && act > s.Act || Visited(s) ? State.Now : State.Later; return (anew.Contains(s) ? OldWay() : lvl) >= s.Level && !Waits(s) && !Thin(s) ? State.Now : State.Later;
        }
        /// <summary>What has to be done before it isn't settled yet: not done, not skipped, and nothing newer has taken its place.</summary>
        bool Unsettled(string after, out Step first) { first = null; return after.Length > 0 && ids.TryGetValue(after, out first) && !Over(state[first.Order]); }
        /// <summary>It has to wait for another step, but never for ever: what nobody can check counts as done once it has stepped aside, unless a picture has shown that it isn’t. The point of a trial doesn't come any more when he skipped the trial or has spent its points on something else, and when nobody can check the trial he probably has it.</summary>
        bool Waits(Step s) { Step from; double more; return Waits(s.After) || Dry(s, out from, out more); }
        bool Waits(string after)
        {
            Step x; if (!Unsettled(after, out x)) return false; if (state[x.Order] == State.Later && x.Take != null && x.Take.Trial > 0 && x.Take.Trial <= trials.Count) { x = trials[x.Take.Trial - 1]; if (Over(state[x.Order])) return state[x.Order] != State.Skipped && crown.Exists(delegate(Step c) { return state[c.Order] == State.Now; }); } return state[x.Order] != State.Now || !Aside(x) || Otherwise(x);
        }
        /// <summary>The time of this skill is over.</summary>
        bool Gone(Step s) { return s.Gem.Until > 0 && (s.Gem.Until < OldWay() || begun && s.Level < big && s.Gem.Until <= big) && !Kept(s); }
        /// <summary>Its time is over, but what follows it can't be used yet: it waits for something, or needs a higher level (he has made the big change too early). An item also stays as long as he doesn't have a point that ends its time: the life flask until Chaos Inoculation.</summary>
        bool Kept(Step s)
        {
            int next = (s.Wear != null ? s.Wear.Until : s.Gem.Until) + 1; return Steps.Exists(delegate(Step x) { return x.Level == next && x.Level <= OldWay() && (x.Take != null ? s.Wear != null && x.After.Length > 0 && state[x.Order] != State.Done : s.Wear != null ? x.Wear != null && x.Wear.Slot == s.Wear.Slot && (x.Wear.NeedLevel > Me.Level || Waits(x)) : x.Gem != null && x.Gem.Name == s.Gem.Name && Waits(x)); });
        }
        /// <summary>He can't put it on: his Strength, Dexterity or Intelligence is known and too low.</summary>
        bool Weak(Step s) { Known k; return s.Wear != null && !s.Wear.RuneOnly && Short(s.Wear.Str, s.Wear.Dex, s.Wear.Int, out k).Length > 0; }
        /// <summary>The log shows it when he does this: points, trials, quests that give points, and the quest that opens an ascendancy point of the build.</summary>
        bool Shows(Step s) { return s.Take != null && !blind.Contains(s) || s == change || s.Kind == Kind.Trial && (Me.PointsWhole || Follows(s)) || s.Kind == Kind.Quest && (s.Points > 0 && (came.ContainsKey(s.Id) || Follows(s)) || s.Area.Length == 0 && crown.Exists(delegate(Step x) { Game.Node n = Plan.NodeOf(x.Take); return n != null && n.Quest; })); }
        /// <summary>The log follows him since before this step: what it doesn’t show hasn’t happened.</summary>
        bool Follows(Step s) { foreach (KeyValuePair<int, double> l in ups) if (l.Key <= s.Level && l.Value >= 0) return true; return false; }
        /// <summary>Nothing can show whether he has done it, he is a level further and has played for some minutes since it came up: it steps aside. A quest comes up when he gets there, and stays as long as he is there.</summary>
        bool Aside(Step s)
        {
            if (Shows(s) || s == fight && Fighting != null) return false; if (likely.Contains(s.Id) || blind.Contains(s)) return true; if (s.Kind == Kind.Quest && In(s, Me.Area)) return false; if (s.Kind == Kind.Quest && s.Area.Length > 0 && !Visited(s)) { if (Follows(s)) return false; if (!came.ContainsKey(s.Id)) return Passed(s, 2) || act == 0 && Me.Level > s.Level + 3; } KeyValuePair<int, double> c; int level = s.Level; double at; if (came.TryGetValue(s.Id, out c)) { level = c.Key; at = c.Value; } else if (!ups.TryGetValue(level, out at)) at = double.MinValue;
            if (s.Level >= big && !words.ContainsKey(s) && !mates.ContainsKey(s) && came.TryGetValue("*", out c)) { level = Math.Max(level, c.Key); at = Math.Max(at, c.Value); } return Me.Level > level && lived - at >= Enough;
        }
        /// <summary>It comes up (again) now.</summary>
        void ComesUp(string id, int level) { string old = Me.Shown.Find(delegate(string x) { return x.StartsWith(Came + id + "=", StringComparison.Ordinal); }); if (old != null) Me.Shown.Remove(old); Me.Shown.Add(Came + id + "=" + level + "|" + lived.ToString("0", CultureInfo.InvariantCulture)); stale = true; }

        /// <summary>His level, but until he begins the big change only the old build counts: skills, buttons, gear. Has he begun it too early, the new one counts from level 65 on: that is what nearly all of its things need.</summary>
        int OldWay() { return Me.Level >= big && !begun ? big - 1 : begun && Me.Level < big && Me.Level >= Grown ? big : Me.Level; }
        /// <summary>Things on the list for the big change are wanted before it, everything else of the new build after it.</summary>
        bool Reached(Step s) { return s.Level <= (words.ContainsKey(s) || mates.ContainsKey(s) ? Math.Max(Me.Level, OldWay()) : OldWay()) && (s.Wear == null || s.Wear.NeedLevel <= Me.Level); }

        /// <summary>Trials and ascendancy points. The log shows no trial, but it shows the points: two for each.</summary>
        void Crown()
        {
            int got = 0, sum = 0; foreach (string id in Me.Points.Keys) if (Crowned(id)) got++; int left = -got;
            foreach (Step s in trials) { int give = s.Ascendancy > 0 ? s.Ascendancy : 2; bool yes = got > sum || Marked(s, false); sum += give; if (yes) left += give; state[s.Order] = yes ? State.Done : Marked(s, true) ? State.Skipped : Me.Level >= s.Level && (s.Act == 0 || act == 0 || act >= s.Act) ? State.Now : State.Later; }
            foreach (Step s in crown) if (!Me.Points.ContainsKey(Key(s.Take)) && Marked(s, false)) left--;
            foreach (Step s in crown) { if (Me.Points.ContainsKey(Key(s.Take)) || Marked(s, false)) state[s.Order] = State.Done; else if (Marked(s, true)) state[s.Order] = State.Skipped; else if (trials.Count == 0 ? Me.Level >= s.Level : left > 0) { state[s.Order] = State.Now; left--; } else state[s.Order] = State.Later; }
        }
        static string Key(Take t) { Game.Node n = Plan.NodeOf(t); return n != null ? n.Id : t.Id; }

        /// <summary>The normal tree. With the whole list from the log the number of free points is exact: the next ones in build order that hang together with the tree are "now". Otherwise the levels in the build decide.</summary>
        void Points()
        {
            // has he begun the big respec? A few points of the old tree given back, or a few that only the new one has. One or two can be a correction
            int gone = 0, fresh = 0; began = DateTime.MaxValue; foreach (Spot p in tree) { DateTime t; if (!p.Big) continue; bool has = Me.Points.ContainsKey(p.Key); if (p.S.Take.Out) { if (Marked(p.S, false)) gone++; else if (!has && Me.Level >= big - 5 && Me.Refunds.TryGetValue(p.Key, out t)) { gone++; if (t < began) began = t; } } else if (!p.Again && has) fresh++; }
            begun = gone > 4 && (Me.Level >= big || gone > 20) || fresh > 4 && Me.Level >= big - 5; Mark tick; if (change != null && Me.Marks.TryGetValue(change.Id, out tick) && !tick.Skipped) { begun = true; if (tick.At < began) began = tick.At; } if (began == DateTime.MaxValue) began = DateTime.MinValue;
            HashSet<int> have = new HashSet<int>(); have.Add(start); way.Clear(); int by = 0, one = 0, two = 0, ticked = 0, strange = 0, before = 0; bool known2 = TreeCheck.SetsSure(Me); blind.Clear(); if (!Me.PointsWhole) { before = Me.Level + 2; foreach (KeyValuePair<int, double> l in ups) if (l.Value >= 0) before = l.Key == 1 ? 0 : Math.Min(before, l.Key + 1); }      // before: up to this level of the build his points can be from a time the log doesn’t show. He may have been a little ahead
            foreach (string id in Me.Points.Keys) { if (!Normal(id)) continue; have.Add(Game.NodeOf(id).Num); Spot p; int set = 0; if (known2) Me.Sets.TryGetValue(id, out set); else if (spots.TryGetValue(id, out p)) set = SetOf(p); else strange++; if (set == 1) one++; else if (set == 2) two++; else by++; }
            foreach (Spot p in spots.Values)
            {
                int n = Count(p), i = 0; bool has = Me.Points.ContainsKey(p.Key), said = !has && n % 2 == 1, known = has || said || Me.Refunds.ContainsKey(p.Key); Spot probably = null; int past = n;
                if (!known) for (Spot q = Nth(p, n); q != null && q.S.Level <= before - (q.S.Take.Out || q.S.After.Length > 0 ? 2 : 0) && !Marked(q.S, true) && (!q.Big || begun || Me.Level >= big && !q.S.Take.Out); q = q.After) { probably = q; past++; }      // nobody has seen it, but it lies behind him: he has taken it, given it back and taken it again as the build says. A refund only when he was that far for sure
                if (probably != null && probably.S.Take.Out) probably = null; if (probably != null) { blind.Add(probably.S); said = true; } if (said) { ticked++; if (p.Node != null) have.Add(p.Node.Num); }
                for (Spot q = p; q != null; q = q.After, i++) state[q.S.Order] = i < n ? known || Marked(q.S, false) ? State.Done : State.Replaced : i < past ? State.Replaced : Marked(q.S, true) ? State.Skipped : State.Later; Step first; if (probably != null) state[probably.S.Order] = Unsettled(probably.S.After, out first) ? State.Later : State.Now;      // Chaos Inoculation without the right helmet kills: he isn't even asked about it before that is settled
            }
            int pairs = Pairs(strange, Me.SetPoints - Math.Max(one, two)), k = Me.Level - 1 + Me.QuestPoints - by - Math.Max(one, two) - ticked + pairs; bool exact = Me.PointsWhole && k + ticked >= 0; bool counted = Me.TreePoints >= 0 && Me.TreeAt > Me.LevelAt && Me.TreeAt > Me.PointsAt && !Gains().Exists(delegate(DateTime t) { return t >= Me.TreeAt; }); int sure = exact ? 0 : counted ? Me.TreePoints : Fresh(); k = Math.Max(k, sure); if (exact) { k = Math.Max(0, k); if (pairs == 0) spend = k; } else if (counted) spend = sure;      // more points than he can have, or not all of them known: something is missing in the log. Then what he got and spent since it began must do
            List<Spot> held = new List<Spot>(), spare = new List<Spot>(); HashSet<string> soon = new HashSet<string>();
            foreach (Spot p in tree)
            {
                State s = state[p.S.Order]; bool out_ = p.S.Take.Out; int num = p.Node == null ? 0 : p.Node.Num; if (blind.Contains(p.S)) have.Add(num); if (s == State.Skipped || blind.Contains(p.S) || s == State.Later && !out_ && Waits(p.S)) continue; if (s != State.Later) { if (!exact && !out_ && s == State.Done) have.Add(num); if (!exact && out_) have.Remove(num); continue; }
                if (p.Big && !begun && (Me.Level < big || !gate) || !exact && p.S.Level > Me.Level && way.Count >= sure) break; if (out_) { if (soon.Contains(p.Key) || p.S.Level > Me.Level) break; if (!have.Remove(num)) continue; if (p.S.Take.Set == 0) k++; state[p.S.Order] = State.Now; way.Add(p.S); continue; }
                if (!p.Big && p.After != null && !p.After.Big && Me.Level >= p.After.S.Level) { spare.Add(p); continue; } bool none = false; if (!Touches(p, have)) foreach (Spot b in Bridge(p, have, spare)) { spare.Remove(b); soon.Add(b.Key); if (!Give(b, have, ref k, ref one, ref two)) { none = true; break; } }      // points that would be given back by now: only when there is no other way
                if (none) break; soon.Add(p.Key); if (!Touches(p, have)) { held.Add(p); continue; } if (!Give(p, have, ref k, ref one, ref two)) break;
                for (int i = 0; i < held.Count; i++) if (Touches(held[i], have) && Give(held[i], have, ref k, ref one, ref two)) { held.RemoveAt(i); i = -1; }
            }
            foreach (Step s in crown) if (state[s.Order] == State.Later && s.Take.Trial <= trials.Count) { Step t = trials[s.Take.Trial - 1]; if (state[t.Order] == State.Now && Aside(t)) { blind.Add(s); state[s.Order] = State.Now; } }      // nobody can check this trial, so nobody knows about its points either
            foreach (Spot p in spare) { state[p.S.Order] = State.Replaced; if (state[p.After.S.Order] == State.Later) state[p.After.S.Order] = State.Replaced; } idle = Math.Max(0, exact ? k : sure - way.Count);      // a bridge nobody needs
        }
        /// <summary>The log begins in the middle of his life: only what he got and spent since then is known. So many points are free at least.</summary>
        int Fresh()
        {
            List<KeyValuePair<DateTime, int>> l = new List<KeyValuePair<DateTime, int>>(); foreach (DateTime t in Gains()) l.Add(new KeyValuePair<DateTime, int>(t, 1)); foreach (KeyValuePair<string, DateTime> p in Me.Points) if (Normal(p.Key)) l.Add(new KeyValuePair<DateTime, int>(p.Value, -1));
            l.Sort(delegate(KeyValuePair<DateTime, int> x, KeyValuePair<DateTime, int> y) { int c = x.Key.CompareTo(y.Key); return c != 0 ? c : y.Value.CompareTo(x.Value); }); int free = 0; foreach (KeyValuePair<DateTime, int> p in l) free = Math.Max(0, free + p.Value); return free;
        }
        /// <summary>When he got each point, as far as the log has shown it: one for a level, two for a quest.</summary>
        List<DateTime> Gains() { List<DateTime> l = new List<DateTime>(); DateTime t; foreach (string x in Me.Shown) if (x.StartsWith(Up, StringComparison.Ordinal) && Date(x.Substring(x.IndexOf('@') + 1), out t)) l.Add(t); else if (x.StartsWith(Paid, StringComparison.Ordinal) && Date(x.Substring(Paid.Length).Split('=')[0], out t)) { l.Add(t); l.Add(t); } return l; }
        /// <summary>A point of the normal tree that costs one.</summary>
        static bool Normal(string id) { Game.Node n = Game.NodeOf(id); return n != null && n.Asc.Length == 0 && !n.Free && n.Type != 5; }
        /// <summary>Points outside the build can be for one weapon set only: two of them cost one, and the log doesn’t say so. But he never had more than he could have, so there must be at least this many pairs.</summary>
        int Pairs(int strange, int sets)
        {
            int most = Math.Min(strange / 2, sets), pairs = 0, by = 0, one = 0, two = 0; if (most <= 0 || !Me.PointsWhole) return 0; List<DateTime> got = Gains(); List<KeyValuePair<DateTime, int>> took = new List<KeyValuePair<DateTime, int>>();
            foreach (KeyValuePair<string, DateTime> p in Me.Points) { Spot q; if (Normal(p.Key)) took.Add(new KeyValuePair<DateTime, int>(p.Value, spots.TryGetValue(p.Key, out q) ? SetOf(q) : 0)); }
            took.Sort(delegate(KeyValuePair<DateTime, int> x, KeyValuePair<DateTime, int> y) { return x.Key.CompareTo(y.Key); }); int first = Me.Level - 1 + Me.QuestPoints - got.Count; foreach (KeyValuePair<DateTime, int> p in took) { if (p.Value == 1) one++; else if (p.Value == 2) two++; else by++; pairs = Math.Max(pairs, by + Math.Max(one, two) - first - got.FindAll(delegate(DateTime x) { return x <= p.Key; }).Count); } return Math.Min(pairs, most);
        }
        /// <summary>The shortest way from the tree he has to a point, over points that are only there as a bridge. Empty when there is none.</summary>
        static List<Spot> Bridge(Spot to, HashSet<int> have, List<Spot> over)
        {
            List<Spot> way = new List<Spot>(), queue = new List<Spot>(); if (over.Count == 0 || to.Node == null) return way; Dictionary<Spot, Spot> from = new Dictionary<Spot, Spot>(); foreach (Spot p in over) if (Touches(p, have)) { queue.Add(p); from[p] = null; }
            for (int i = 0; i < queue.Count; i++) { Spot p = queue[i]; if (p.Node == null) continue; if (p.Node.Links.Contains(to.Node)) { for (Spot q = p; q != null; q = from[q]) way.Insert(0, q); return way; } foreach (Spot q in over) if (!from.ContainsKey(q) && q.Node != null && p.Node.Links.Contains(q.Node)) { from[q] = p; queue.Add(q); } } return way;
        }
        /// <summary>A point for one weapon set costs nothing as long as the other set has more of them.</summary>
        bool Give(Spot p, HashSet<int> have, ref int k, ref int one, ref int two)
        {
            int set = p.S.Take.Set, a = one + (set == 1 ? 1 : 0), b = two + (set == 2 ? 1 : 0), cost = set == 0 ? 1 : Math.Max(a, b) - Math.Max(one, two); if (cost > k) return false; k -= cost; one = a; two = b; if (p.Node != null) have.Add(p.Node.Num); state[p.S.Order] = State.Now; way.Add(p.S); return true;
        }
        /// <summary>It hangs together with the tree, and what it needs is taken: Aspect of the Sisters opens only with all three sisters.</summary>
        static bool Touches(Spot p, HashSet<int> have) { if (p.Node == null) return true; foreach (int n in p.Node.Needs) if (!have.Contains(n)) return false; foreach (Game.Node n in p.Node.Links) if (have.Contains(n.Num)) return true; return false; }
        /// <summary>How many of the steps about one point are behind him: taken, given back, taken again ...</summary>
        int Count(Spot first)
        {
            int c = 0, i = 0; DateTime when = DateTime.MinValue, took, gone, past; bool has = Me.Points.TryGetValue(first.Key, out took), given = Me.Refunds.TryGetValue(first.Key, out gone); for (Spot q = first; q != null; q = q.After) { i++; Mark m; if (Me.Marks.TryGetValue(q.S.Id, out m) && !m.Skipped) { c = i; when = m.At; } }
            if (has)
            {
                if (c % 2 == 0) { if (c == i) return c - 1; c++; }      // a refund he ticked didn't happen after all when there is nothing to take again
                for (Spot again = Nth(first, c + 1); again != null && (again.Big ? begun && took > began || ready != DateTime.MinValue && took > ready : Me.Level >= again.S.Level || Beyond(Nth(first, c), out past) && took > past); again = Nth(first, c + 1)) c += 2; return c;      // taken after the refund was due, or it is time to have it again: then nothing has to be given back first
            }
            if (c % 2 == 1) { if (!given || gone < when) return c; c--; }                    // he said so, and the log has said nothing since
            Spot r = Nth(first, c + 1); return r != null && (Me.Level >= r.S.Level && (given || !r.Big && r.After != null) || begun || (r.Big ? gate && Me.Level >= big : Beyond(r, out past))) ? c + 2 : c;      // r: the refund that would come next. Is it time for it (or can the big change begin) and he never had the point, taking it first makes no sense any more
        }
        static Spot Nth(Spot first, int n) { while (first != null && n-- > 0) first = first.After; return first; }
        /// <summary>He is past a small refund: he has the point that stands in front of it in the build, since when.</summary>
        bool Beyond(Spot refund, out DateTime since) { since = DateTime.MinValue; for (int i = refund.Place - 1; i >= 0; i--) if (!tree[i].S.Take.Out) return tree[i].Key != refund.Key && Me.Points.TryGetValue(tree[i].Key, out since); return false; }
        int SetOf(Spot first) { int c = Count(first), set = 0; for (Spot q = first; q != null && c > 0; q = q.After, c--) if (!q.S.Take.Out) set = q.S.Take.Set; return set; }

        /// <summary>More than five points at once, as in the big respec: refunds are said together, new points up to the next big one.</summary>
        List<Step> Bundle(List<Step> l)
        {
            int n = 0; foreach (Step s in l) if (s.Take != null) n++; if (n <= 5) return l; List<Step> r = new List<Step>(), run = new List<Step>();
            foreach (Step s in l) { if (run.Count > 0 && (s.Take == null || s.Kind != run[0].Kind || s.Take.Trial > 0 != run[0].Take.Trial > 0 || !s.Take.Out && Large(run[run.Count - 1]))) { r.Add(Bundled(run)); run = new List<Step>(); } if (s.Take == null) r.Add(s); else run.Add(s); } if (run.Count > 0) r.Add(Bundled(run)); return r;
        }
        static bool Large(Step s) { Game.Node n = Plan.NodeOf(s.Take); return n != null && n.Type >= 1 && n.Type <= 3; }
        Step Bundled(List<Step> run)
        {
            Step last = run[run.Count - 1], s = new Step(); if (run.Count == 1) return last; List<string> names = new List<string>(), large = new List<string>(); foreach (Step x in run) { string n = Plan.NameOf(x.Take, Build.Class); names.Add(n + (x.Take.Set > 0 && !x.Take.Out ? " (set " + x.Take.Set + ")" : "")); if (Large(x)) large.Add(n); }
            s.Id = last.Id; s.Kind = last.Kind; s.Level = last.Level; s.Order = last.Order; s.Take = run[0].Take; bundles.Add(s, run); if (!last.Take.Out) { s.Do = "Take " + run.Count + (last.Take.Trial > 0 ? " ascendancy" : "") + " points, up to " + Plan.NameOf(last.Take, Build.Class); s.Why = last.Why; s.How.Add(Plan.And(names)); return s; }
            s.Do = "Give back " + run.Count + " points"; if (run.Count > 4) { int some = Math.Min(3, large.Count); names = large.GetRange(0, some); names.Add((run.Count - some) + (some > 0 ? " more" : " small ones")); } s.Why = Plan.And(names); return s;
        }

        // ---- what the player says ------------------------------------------------------------------------------------
        /// <summary>Done. When many points were said together, all of them.</summary>
        public void Tick(Step s, string from) { List<Step> l = new List<Step>(); l.Add(s); Tick(l, from); }
        /// <summary>All of them with one click, and one Undo.</summary>
        public void TickAll(List<Step> steps) { Tick(steps, Sources.You); }
        void Tick(List<Step> steps, string from)
        {
            Work(); before = back.Count; List<Step> l = new List<Step>(); foreach (Step s in steps) foreach (Step x in Behind(s, State.Done)) if (!l.Contains(x)) l.Add(x); foreach (Step x in l) Diary("tick " + x.Id, from);
            foreach (Step x in l) if (x.Take != null) Have(x.Take, !x.Take.Out, x, from); else
            {
                Put(x, new Mark(false, now(), from)); string ask = x.Kind == Kind.Quest && x.Points > 0 ? Note(Ask) : null; if (ask == null) continue; string paid = Paid + ask.Substring(Ask.Length), id = x.Id; Me.Shown.Remove(ask); if (Me.Shown.Remove(paid + "=?")) Me.Shown.Add(paid + "=" + id); back.Add(delegate { Me.Shown.Add(ask); if (Me.Shown.Remove(paid + "=" + id)) Me.Shown.Add(paid + "=?"); });      // that was the answer to "which quest was it?"
            }
            Said();
        }
        public void Skip(Step s) { Work(); before = back.Count; foreach (Step x in Behind(s, State.Skipped)) { Diary("skip " + x.Id, Sources.You); Put(x, new Mark(true, now(), Sources.You)); } Said(); }
        /// <summary>Not done after all, whoever ticked or skipped it: the log, an import or he himself.</summary>
        public void Reopen(Step s)
        {
            if (s == null || !ids.TryGetValue(s.Id, out s) || !Over(StateOf(s))) return; before = back.Count; Diary("not done after all: " + s.Id, Sources.You); if (s.Take != null && !Marked(s, true)) { Have(s.Take, s.Take.Out, null, Sources.You); Said(); return; }
            Mark old; Me.Marks.TryGetValue(s.Id, out old); Me.Marks.Remove(s.Id); string note = Not + s.Id + "@" + Json.Time(now()); Me.Shown.Add(note); Me.Shown.Remove(Likely + s.Id); if (ears != null) ears.Forget(s.Id); ComesUp(s.Id, Me.Level); back.Add(delegate { Me.Shown.Remove(note); if (old != null) Me.Marks[s.Id] = old; }); Said();
        }
        /// <summary>The steps he means that aren't in this state yet.</summary>
        List<Step> Behind(Step s, State not) { List<Step> l; if (s == null || !ids.ContainsKey(s.Id)) return new List<Step>(); if (!bundles.TryGetValue(s, out l)) { l = new List<Step>(); l.Add(ids[s.Id]); } return l.FindAll(delegate(Step x) { return state[x.Order] != not; }); }
        int before;
        /// <summary>Whatever he said with one click is taken back with one click.</summary>
        void Said() { if (back.Count > before + 1) { List<Action> l = back.GetRange(before, back.Count - before); back.RemoveRange(before, l.Count); back.Add(delegate { for (int i = l.Count - 1; i >= 0; i--) l[i](); }); } before = back.Count; Changes(); }
        /// <summary>A proof that came later survives the undo.</summary>
        void Put(Step s, Mark m) { Mark old; Me.Marks.TryGetValue(s.Id, out old); Me.Marks[s.Id] = m; back.Add(delegate { Mark x; if (!Me.Marks.TryGetValue(s.Id, out x) || x != m) return; if (old == null) Me.Marks.Remove(s.Id); else Me.Marks[s.Id] = old; }); }
        public void Undo()
        {
            if (CanUndo) Diary("undo", Sources.You); if (back.Count > 0) { Action a = back[back.Count - 1]; back.RemoveAt(back.Count - 1); before = back.Count; a(); Changes(); return; }
            DateTime last = DateTime.MinValue; foreach (Mark m in Me.Marks.Values) if (His(m) && m.At > last) last = m.At; if (last == DateTime.MinValue) return; List<string> gone = new List<string>(); foreach (KeyValuePair<string, Mark> p in Me.Marks) if (His(p.Value) && p.Value.At == last) gone.Add(p.Key);      // after a restart: whatever he said last
            foreach (string id in gone)
            {
                Mark m = Me.Marks[id]; Me.Marks.Remove(id); Step s = StepOf(id); if (s == null || s.Take == null || m.Skipped) continue; string k = Key(s.Take); DateTime at;
                if (!s.Take.Out && Me.Points.TryGetValue(k, out at) && at == Whole(last)) Me.Points.Remove(k); else if (s.Take.Out && Me.Refunds.TryGetValue(k, out at) && at == Whole(last)) { Me.Refunds.Remove(k); Me.Points[k] = at; }
            }
            if (Me.Shown.Remove(Yes + Build.Id + "@" + Json.Time(last))) { Remember(Unsure + Build.Id); Me.Agreed = false; } Changes();      // it was "that's right": ask again
        }
        public bool CanUndo { get { if (back.Count > 0) return true; foreach (Mark m in Me.Marks.Values) if (His(m)) return true; return false; } }
        static bool His(Mark m) { return m.From == Sources.You || m.From == Sources.Copy; }

        /// <summary>The player corrects the tree by hand: he has this point, or he doesn't. The log doesn't show points that were undone before they were confirmed. A later line of the log about the same point wins again.</summary>
        public void HavePoint(int node, bool have)
        {
            Game.Node n = Game.NodeOf(node); if (n == null) return; Work(); before = back.Count; Spot p; Step s = null; bool has = Me.Points.ContainsKey(n.Id), thought = has;
            if (spots.TryGetValue(n.Id, out p)) { int c = Count(p); thought = c % 2 == 1; for (int i = thought ? 1 : 0; p != null && i < c; i++) p = p.After; if (p != null && !p.S.Take.Out) s = p.S; } else foreach (Step x in crown) if (Key(x.Take) == n.Id) { s = x; thought |= Marked(x, false); }
            if (has == have && thought == have) return; Diary((have ? "has the point " : "doesn't have the point ") + n.Id, Sources.You); Take t = new Take(); t.Node = n.Num; t.Id = n.Id; Have(t, have, have ? s : null, Sources.You); Said();
        }
        void Have(Take t, bool have, Step s, string from)
        {
            string k = Key(t); DateTime at = Whole(now()), was, gone, listAt = Me.PointsAt; string listFrom = Me.PointsFrom; bool had = Me.Points.TryGetValue(k, out was), given = Me.Refunds.TryGetValue(k, out gone); Dictionary<string, Mark> marks = new Dictionary<string, Mark>();
            List<Step> same = new List<Step>(); Spot p; if (spots.TryGetValue(k, out p)) for (Spot q = p; q != null; q = q.After) same.Add(q.S); foreach (Step x in crown) if (Key(x.Take) == k) same.Add(x); int here = s == null ? 0 : same.IndexOf(s);
            for (int i = 0; i < same.Count; i++) { Mark m; if (!Me.Marks.TryGetValue(same[i].Id, out m)) continue; marks[same[i].Id] = m; if (i >= here) Me.Marks.Remove(same[i].Id); }
            if (have) { Me.Points[k] = at; Me.Refunds.Remove(k); } else { Me.Points.Remove(k); Me.Refunds[k] = at; } Me.PointsAt = at; Me.PointsFrom = from; if (s != null) Me.Marks[s.Id] = new Mark(false, at, from);
            back.Add(delegate
            {
                DateTime x; if (!(have ? Me.Points : Me.Refunds).TryGetValue(k, out x) || x != at) return;      // the log has said something newer about this point
                if (had) Me.Points[k] = was; else Me.Points.Remove(k); if (given) Me.Refunds[k] = gone; else Me.Refunds.Remove(k); foreach (Step q in same) { Mark m; if (marks.TryGetValue(q.Id, out m)) Me.Marks[q.Id] = m; else Me.Marks.Remove(q.Id); } Me.PointsAt = listAt; Me.PointsFrom = listFrom;
            });
        }
        static DateTime Whole(DateTime t) { return t.AddTicks(-(t.Ticks % TimeSpan.TicksPerSecond)); }      // the file keeps whole seconds

        // ---- what happens --------------------------------------------------------------------------------------------
        bool awake, due, beats, touched; ulong seen; string place = "";      // place: the area whose quests he was told about
        public event Action<Popup> Say; public event Action Changed;
        /// <summary>His level at that time, for old lines. Levels without a date were there before the log follows him.</summary>
        int LevelAt(DateTime t) { int most = 1; foreach (string x in Me.Shown) { int i, n; DateTime d; if (x.StartsWith(Up, StringComparison.Ordinal) && (i = x.IndexOf('=')) > 0 && int.TryParse(x.Substring(Up.Length, i - Up.Length), out n) && n > most && n <= Me.Level && (x.IndexOf('@') < 0 || Date(x.Substring(x.IndexOf('@') + 1), out d) && d <= t)) most = n; } return most; }
        DateTime last; readonly List<KeyValuePair<DateTime, string>> walk = new List<KeyValuePair<DateTime, string>>();      // last: the newest line so far. A line that the log reader had missed comes after newer ones: then it says nothing about now. walk: where he was since when
        string SpotAt(DateTime t) { for (int i = walk.Count - 1; i >= 0; i--) if (walk[i].Key <= t) return walk[i].Value; return walk.Count > 0 ? "" : Me.Area; }
        /// <summary>After Roster has put the line into the character. live: just now, so it may pop up. Old lines never pop up, and may come again: nothing is counted twice.</summary>
        public void Happened(LogLine l, bool live)
        {
            if (l == null) return; bool news = l.At >= heard, late = l.At < last; Clock(l); if (!late) last = l.At; if (ears == null) ears = new Ears(live ? Me.Area : ""); foreach (TalkFact f in (late ? new Ears(SpotAt(l.At)) : ears).Take(l, Me.Name)) Heard(f, l, live, news); if (l.What == What.Slain && l.Name == Me.Name) fight = null;
            if (l.What == What.Level && l.Name != Me.Name) return; if (l.What == What.Refund || l.What == What.Take) Again(l, live && !late); stale = touched = true;
            if (live && (l.What == What.Level || !awake && Me.ToldLevel < Me.Level)) due = true; awake |= live; if (l.What == What.Level) Opened(); if (l.What == What.Area) Enter(l, live, late); if (l.What == What.Points) Reward(l, live);
            if (l.What == What.Take || l.What == What.Refund) { Spot p; if (spots.TryGetValue(l.Id, out p)) for (Spot q = p; q != null; q = q.After) Forget(q.S, l.At); else foreach (Step s in crown) if (Key(s.Take) == l.Id) { Forget(s, l.At); Opened(); } }
            if (live) Unanswered(); if (!live || beats) return; Speak(); Settle();
        }
        /// <summary>Play time, from line to line. A pause counts for three minutes at most. Old lines may come again: only what is newer counts.</summary>
        void Clock(LogLine l)
        {
            Places(); if (l.At == DateTime.MinValue) return; if (l.At >= heard) { if (heard != DateTime.MinValue) lived += Math.Min(Pause, (l.At - heard).TotalSeconds); heard = l.At; string n = Note(Played); if (n != null) Me.Shown.Remove(n); Me.Shown.Add(Played + lived.ToString("0", CultureInfo.InvariantCulture) + "@" + Json.Time(heard)); }
            if (l.What != What.Level || l.Name != Me.Name) return; int from = 1; for (int i = l.Level - 1; i > 0 && from == 1; i--) if (ups.ContainsKey(i)) from = i + 1; if (from == 1) { Before(l.Level - 1); from = l.Level; } for (int i = from; i <= l.Level; i++) if (!ups.ContainsKey(i)) Me.Shown.Add(Up + i + "=" + lived.ToString("0", CultureInfo.InvariantCulture) + "@" + Json.Time(l.At));
        }
        /// <summary>Levels he had before the log follows him: long ago, nobody knows when.</summary>
        void Before(int level) { for (int i = 1; i <= level; i++) if (i > 1 || !Me.Shown.Contains(Up + "1=0")) Me.Shown.Add(Up + i + "=-999999"); }
        /// <summary>What was said out loud proves something. news: this line hasn’t been counted before.</summary>
        void Heard(TalkFact f, LogLine l, bool live, bool news)
        {
            Step s = f.Step == "trial" ? NextTrial(l.At) : StepOf(f.Step); if (s == null || !Fits) return; bool over = Over(StateOf(s)); string note = Likely + s.Id;
            switch (f.Proof)
            {
                case Proof.Given: if (news) Remember(Given + s.Id); return;
                case Proof.Fight: if (!news) return; if (Me.Shown.Remove(note)) Journal.Write(Me, "not beaten yet " + s.Id + ": " + f.Why, Sources.Log, l.At); if (Array.IndexOf(InBag, s.Id) >= 0 && Note(Fought + s.Id + "@") == null) Me.Shown.Add(Fought + s.Id + "@" + Json.Time(l.At)); if (live && !over) { fight = s; fightIn = Me.Area; fightAt = now(); } return;
                case Proof.Likely: if (fight == s) fight = null; if (!news || over || Denied(s, l.At) || !Remember(note)) return; Journal.Write(Me, "probably done " + s.Id + ": " + f.Why, Sources.Log, l.At); return;
                default: if (fight == s) fight = null; if (!Proves(s, l.At, Sources.Log, f.Why)) { ears.Forget(s.Id); return; } Me.Shown.Remove(note); if (s.Points > 0 && !Rewarded(s) && news) Remember(Thanks + s.Id + "=" + lived.ToString("0", CultureInfo.InvariantCulture)); return;
            }
        }
        /// <summary>The first trial that wasn’t done yet at that time. Old lines come again, so what he has now doesn’t count.</summary>
        Step NextTrial(DateTime at)
        {
            int got = 0, sum = 0; foreach (KeyValuePair<string, DateTime> p in Me.Points) if (p.Value < at && Crowned(p.Key)) got++;
            foreach (Step s in trials) { Mark m; bool before = got > sum || Me.Marks.TryGetValue(s.Id, out m) && !m.Skipped && m.At < at; sum += s.Ascendancy > 0 ? s.Ascendancy : 2; if (!before) return s; } return null;
        }
        /// <summary>An ascendancy point that a trial has given.</summary>
        static bool Crowned(string id) { Game.Node n = Game.NodeOf(id); return n != null && n.Asc.Length > 0 && !n.Free && n.Type != 4; }
        Ears ears; Step fight; string fightIn = ""; DateTime fightAt;
        /// <summary>Done, and something else than his word shows it. Seen again, only the age is new. False when he said later that it isn't done.</summary>
        bool Proves(Step s, DateTime at, string from, string why)
        {
            if (Denied(s, at)) return false; Mark m; if (Me.Marks.TryGetValue(s.Id, out m) && !m.Skipped && m.From != Sources.You) { if (at > m.At && from != Sources.Log) { m.At = at; m.From = from; } return true; } Me.Marks[s.Id] = new Mark(false, at, from); stale = true; Journal.Write(Me, "done " + s.Id + ": " + why, from, at); return true;
        }
        /// <summary>He has said since that it isn’t done.</summary>
        bool Denied(Step s, DateTime at) { string not = Not + s.Id + "@"; return Me.Shown.Exists(delegate(string x) { return x.StartsWith(not, StringComparison.Ordinal) && string.CompareOrdinal(x.Substring(not.Length), Json.Time(at)) >= 0; }); }
        /// <summary>One line in the journal of this character. Levels, areas, points and sentences are written by Roster.</summary>
        void Diary(string text, string from) { Journal.Write(Me, text, from, now()); }

        /// <summary>What has to be told now: first the levels, then the quest where he stands, if he wasn't told when he came (it can take a while until it is known who plays).</summary>
        void Speak() { if (due) { Work(); Freed(); TellLevels(); } if (awake && Me.Area.Length > 0 && Me.Area != place && Fits) { Work(); Here(Me.Area); } }
        /// <summary>Points that the build gives back early and takes again later: once he has such a point again, nothing would show that it was ever away. So the refund is written down, and also when he takes the point only after the refund was due.</summary>
        void Again(LogLine l, bool live)
        {
            Spot p, r; Mark m; DateTime past; if (!spots.TryGetValue(l.Id, out p) || (r = p.After) == null || r.After == null || r.Big || Me.Marks.TryGetValue(r.S.Id, out m) && !m.Skipped && !His(m)) return;
            if ((live ? Me.Level : LevelAt(l.At)) >= r.S.Level || l.What == What.Refund && (state[r.S.Order] == State.Now || Beyond(r, out past))) Me.Marks[r.S.Id] = new Mark(false, l.At, Sources.Log);
        }
        /// <summary>What he said about a point counts only until the log says something newer about it.</summary>
        void Forget(Step s, DateTime at) { Mark m; if (Me.Marks.TryGetValue(s.Id, out m) && !m.Skipped && His(m) && m.At <= at) Me.Marks.Remove(s.Id); }
        /// <summary>App calls it after each batch of log lines and on its timer. It says that a batch is over: levels that come together become one summary. Those a few seconds apart are put together by the window, with Merge.</summary>
        public void Beat()
        {
            beats = true; Speak(); if (touched) Settle();
        }
        /// <summary>Gear, gems, numbers or the tree were changed from outside (Path of Building, Ctrl+C, typed in).</summary>
        public void Refresh()
        {
            sights = null; Carries(); Doubt(); Proofs(); Rest(); Places(); Sheets(); stale = true; Work(); DateTime newest = Newest(); foreach (Step s in new List<Step>(otherwise)) if (Remember("other:" + s.Id)) { Journal.Write(Me, "not done yet: " + s.Id, Sources.Screen, now()); ComesUp(s.Id, Me.Level); } if (newest > looked) foreach (Step s in new List<Step>(unseen)) { Worn w; if (s.Wear != null && !s.Wear.RuneOnly && Me.Gear.TryGetValue(s.Wear.Slot, out w) && w.At > looked && Remember("other:" + s.Id)) { Journal.Write(Me, "not worn yet: " + s.Id, w.From, w.At); ComesUp(s.Id, Me.Level); } } looked = newest; Changes(); Notify();      // he was seen wearing something else: then it is worth saying once more
        }
        DateTime Newest() { DateTime t = DateTime.MinValue; foreach (Worn w in Me.Gear.Values) if (w.At > t) t = w.At; return t; }
        void Changes() { stale = true; Settle(); }
        void Settle()
        {
            touched = false; Work(); Freed(); if (awake) { List<Step> l = Freshly(); if (l.Count > 0) Pop("now:" + l[0].Id, "Now possible", Tone.Step, Lines(this, l)); } if (change != null && gate && !begun && Me.Level >= big && ready == DateTime.MinValue) { Me.Shown.Add(Ready + Json.Time(now())); stale = true; } if (begun != came.ContainsKey("*")) { if (begun) ComesUp("*", Me.Level); else { Me.Shown.RemoveAll(delegate(string x) { return x.StartsWith(Came + "*=", StringComparison.Ordinal); }); stale = true; } Journal.Write(Me, begun ? "the big change has begun" : "the big change was undone", Sources.Log, now()); Work(); } foreach (Step s in unseen) if (aside.Add(s.Id) && noted) Journal.Write(Me, "stepped aside, can't be checked: " + s.Id, "guide", now()); noted = true;
            ulong h = 14695981039346656037UL; foreach (State s in state) h = (h ^ (ulong)s) * 1099511628211UL; DateTime newest = DateTime.MinValue; foreach (Mark m in Me.Marks.Values) if (m.At > newest) newest = m.At; h = Hash(h, Me.Level + "|" + Me.Class + "|" + Me.Area + "|" + spend + "|" + (Late != null) + "|" + CanUndo + "|" + unseen.Count + "|" + newest.Ticks + "|" + (Fighting == null ? "" : fight.Id)); foreach (Warning w in Warnings()) h = Hash(h, w.Id + w.Text + w.Why + w.At.Ticks);
            if (h == seen) return; seen = h; if (Changed != null) Changed();
        }
        /// <summary>A step that had to wait comes up when the other one is settled, not at its own level: from then on it has its time in front, like any other, and a pop-up tells it. A point only when he has one to spend: otherwise the pop-up of the next level has it.</summary>
        void Freed()
        {
            foreach (Step s in tied) { State t = state[s.Order]; if (t == State.Later && s.Level <= OldWay() && Waits(s)) Remember(Wait + s.Id); else if (Me.Shown.Remove(Wait + s.Id) && t == State.Now) { if (s.Take == null) ComesUp(s.Id, Me.Level); Remember(Free + s.Id); } } if (tied.Count > 0) Work();
        }
        /// <summary>Those that came up and weren't told yet. They are now.</summary>
        List<Step> Freshly() { return tied.FindAll(delegate(Step s) { return Me.Shown.Remove(Free + s.Id) && state[s.Order] == State.Now && Fits; }); }
        readonly HashSet<string> aside = new HashSet<string>(); bool noted;
        static ulong Hash(ulong h, string s) { foreach (char c in s) h = (h ^ c) * 1099511628211UL; return h; }

        // ---- where he is ---------------------------------------------------------------------------------------------
        static bool In(Step s, string area) { return area.Length > 0 && s.Area.Length > 0 && (" " + s.Area + " ").IndexOf(" " + area + " ", StringComparison.Ordinal) >= 0; }
        /// <summary>All areas he has been to, and how far that is: act 1 to 6, 10 for maps, and the highest area level in it.</summary>
        void Places()
        {
            been.Clear(); ups.Clear(); came.Clear(); given.Clear(); likely.Clear(); act = deep = 0; lived = 0; heard = ready = DateTime.MinValue; foreach (string x in Me.Shown)
            {
                if (x.StartsWith(Been, StringComparison.Ordinal)) { been.Add(x.Substring(Been.Length)); continue; } if (x.StartsWith(Given, StringComparison.Ordinal)) { given.Add(x.Substring(Given.Length)); continue; } if (x.StartsWith(Likely, StringComparison.Ordinal)) { likely.Add(x.Substring(Likely.Length)); continue; } if (x.StartsWith(Ready, StringComparison.Ordinal)) { Date(x.Substring(Ready.Length), out ready); continue; } int i, n;
                if (x.StartsWith(Played, StringComparison.Ordinal) && (i = x.IndexOf('@')) > 0) { lived = Number(x.Substring(Played.Length, i - Played.Length)); Date(x.Substring(i + 1), out heard); }
                else if (x.StartsWith(Up, StringComparison.Ordinal) && (i = x.IndexOf('=')) > 0) { if (int.TryParse(x.Substring(Up.Length, i - Up.Length), out n)) ups[n] = Number(x.Substring(i + 1).Split('@')[0]); }
                else if (x.StartsWith(Came, StringComparison.Ordinal) && (i = x.LastIndexOf('=')) > 0) { string[] w = x.Substring(i + 1).Split('|'); if (w.Length == 2) came[x.Substring(Came.Length, i - Came.Length)] = new KeyValuePair<int, double>((int)Number(w[0]), Number(w[1])); }
            }
            foreach (string id in been) { Game.Area a = Game.AreaOf(id); if (a == null || a.Act > 10 || a.Kind != "campaign" && a.Kind != "town" && a.Kind != "map") continue; if (a.Act > act) { act = a.Act; deep = 0; } if (a.Act == act && a.Kind == "campaign") deep = Math.Max(deep, a.Level); }
        }
        static bool Date(string s, out DateTime t) { return DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t); }
        static double Number(string s) { double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0; }
        readonly HashSet<string> given = new HashSet<string>(), likely = new HashSet<string>();      // given: quests an NPC has given him. likely: he heard the boss, didn’t die and walked on. Right in all cases that were looked at, but no proof
        /// <summary>He has been where it happens. A town where he only gets the reward doesn't count.</summary>
        bool Visited(Step s) { foreach (string a in s.Area.Split(' ')) if (a.Length > 0 && been.Contains(a) && !Game.Safe(a)) return true; return false; }
        bool Passed(Step s, int by) { return s.Act > 0 && act > s.Act || s.AreaLevel > 0 && act == s.Act && deep >= s.AreaLevel + by; }
        /// <summary>He should have it by now. The islands of act 4 can be done in any order: there nothing is left behind before the act is over.</summary>
        bool Due(Step s) { return Passed(s, 3) && (s.Act != 4 || act > 4); }
        void Enter(LogLine l, bool live, bool late)
        {
            string id = l.Id; Remember(Been + id); foreach (Step s in quests) if (In(s, id) && !Game.Safe(id) && !came.ContainsKey(s.Id)) ComesUp(s.Id, live ? Me.Level : LevelAt(l.At)); string before = walk.Count > 0 ? walk[walk.Count - 1].Value : place; foreach (Step s in quests) if (In(s, id) || !late && In(s, before)) Was(s, l.At); if (late) return; walk.Add(new KeyValuePair<DateTime, string>(l.At, id)); if (walk.Count > 200) walk.RemoveAt(0); int was = act; Places(); string trip = Note(Trip); if (trip != null) Me.Shown.Remove(trip); trip = trip == null ? "" : trip.Substring(Trip.Length); bool home = trip.EndsWith("+");
            Me.Shown.Add(Trip + (Game.Safe(id) ? home ? trip : trip + " +" : home ? id : trip + " " + id).Trim()); if (!live || !Fits) return;      // "+": he has been in town since, the next area starts a new trip
            stale = true; Work(); Here(id); if (was > 0 && act > was) LeftBehind(id); foreach (Step s in trials) if (state[s.Order] == State.Now && !In(s, id)) TellTrial(s);
        }

        // ---- quests that give points ----------------------------------------------------------------------------------
        /// <summary>Rewards that somebody hands out: the area of the quest, and where he gets them. All others are books or skulls, he can use them anywhere.</summary>
        static readonly string[] Handed = { "G1_13_1", "G1_town", "G2_8", "G2_town", "G4_2_2", "G4_town", "G4_4_2", "G4_4_3", "G5_6", "G5_town", "G6_6_2", "G_Endgame_Town" };
        static string Place(Step s) { for (int i = 0; i < Handed.Length; i += 2) if (In(s, Handed[i])) return Handed[i + 1]; return ""; }
        bool Rewarded(Step s) { return Me.Shown.Exists(delegate(string x) { return x.StartsWith(Paid, StringComparison.Ordinal) && x.EndsWith("=" + s.Id, StringComparison.Ordinal); }); }
        bool Proven(Step s) { Mark m; return Me.Marks.TryGetValue(s.Id, out m) && !m.Skipped && m.From == Sources.Log; }
        /// <summary>"You have received 2 Passive Skill Points" and "2 Weapon Set Passive Skill Points" come together and are one reward. It comes in the quest's area, one or two areas later, or in town. Ticked only when it can be no other quest.</summary>
        void Reward(LogLine l, bool live)
        {
            if (l.WeaponSet) return; string at = Json.Time(l.At); if (!Me.Shown.Exists(delegate(string x) { return x.StartsWith(Paid + at, StringComparison.Ordinal); }))
            {
                Places(); string trip = (Note(Trip) ?? Trip).Substring(Trip.Length); bool home = trip.EndsWith("+"); string here = SpotAt(l.At); List<Step> all = quests.FindAll(delegate(Step s) { return s.Points > 0 && !Rewarded(s) && (Proven(s) || Visited(s)); }), could = all.FindAll(delegate(Step s) { string p = Place(s); return p.Length == 0 || p == here; }); if (could.Count == 0) could = all;
                List<Step> thanked = could.FindAll(Proven), given = could.FindAll(delegate(Step s) { return Place(s) == here; }), near = could.FindAll(delegate(Step s) { return In(s, here); }), last = could.FindAll(delegate(Step s) { return Array.Exists(trip.Split(' '), delegate(string a) { return a.Length > 1 && In(s, a); }); }); all.RemoveAll(Proven);
                thanked.Sort(delegate(Step x, Step y) { int c = (Place(y) == here).CompareTo(Place(x) == here); return c != 0 ? c : Me.Marks[x.Id].At.CompareTo(Me.Marks[y.Id].At); }); Step which = thanked.Count > 0 ? thanked[0] : near.Count == 1 ? near[0] : last.Count == 1 ? last[0] : last.Count > 0 ? null : given.Count == 1 ? given[0] : could.Count == 1 ? could[0] : null;      // thanked: somebody has said that it is done, so its points are the ones that come. given: the one who hands it out is here
                Me.Shown.Add(Paid + at + "=" + (which == null ? "?" : which.Id)); if (which != null) { Proves(which, l.At, Sources.Log, "points came"); all.Remove(which); } else { Me.Shown.Add(Ask + at); Journal.Write(Me, "points came, not clear for which quest: " + string.Join(", ", (last.Count > 0 ? last : could).ConvertAll(delegate(Step x) { return x.Id; }).ToArray()), Sources.Log, l.At); }
                List<string> asks = Me.Shown.FindAll(delegate(string x) { return x.StartsWith(Ask, StringComparison.Ordinal); }); if (home && asks.Count > 0 && asks.Count == all.Count) for (int i = 0; i < asks.Count; i++) { Proves(all[i], l.At, Sources.Log, "as many rewards as quests"); Me.Shown.Remove(asks[i]); string paid = Paid + asks[i].Substring(Ask.Length); Me.Shown.Remove(paid + "=?"); Me.Shown.Add(paid + "=" + all[i].Id); }      // as many unclear rewards as quests that can have given them: then it was all of them
            }
            if (live && Fits) { stale = true; Work(); Pop("points:" + at, l.Count + " points arrived", Tone.Good, Lines(this, NewPoints(l.Count))); }
        }

        // ---- what an import proves ------------------------------------------------------------------------------------
        /// <summary>Something he wears, made ready for comparing.</summary>
        sealed class Have1 { public string Slot, Family; public Worn W; public Item Item; public HashSet<string> Lines = new HashSet<string>(); }
        static string Same(string s) { return s.Replace('’', '\'').Trim().ToLowerInvariant(); }
        void Proofs()
        {
            if (Me.Gear.Count > 0 || Me.Gems.Count > 0)
            {
                List<Have1> wears = new List<Have1>(); foreach (KeyValuePair<string, Worn> p in Me.Gear) { Have1 h = new Have1(); h.Slot = p.Key; h.Family = Family(p.Key); h.W = p.Value; h.Item = ItemText.Parse(p.Value.Text); foreach (string x in p.Value.Text.Split('\n')) h.Lines.Add(Same(x)); wears.Add(h); }
                foreach (Step s in Steps)
                {
                    DateTime at = DateTime.MinValue; string from = ""; if (s.Wear != null) Wears(wears, s.Wear, ref at, ref from); else if (s.Gem != null) { string name = Same(s.Gem.Name); foreach (GemHave g in Me.Gems) if (Same(g.Name) == name && (!Plan.Before(s.Gem, Build.Gems) || GemCheck.Right(s.Gem, g))) { at = g.At; from = g.From; } } else if (s.Kind == Kind.Change) Buttons(s, ref at, ref from);
                    if (from.Length > 0) Proves(s, at, from, s.Wear != null ? "worn" : "in the skills");
                }
                foreach (Step s in Steps) if (s.Wear != null && s.Wear.RuneOnly && Marked(s, false) && Me.Marks[s.Id].From != Sources.You) foreach (Step x in Steps) if (x.Wear != null && !x.Wear.RuneOnly && x.Wear.Slot == s.Wear.Slot && Same(x.Wear.Name) == Same(s.Wear.Name) && x.Level <= s.Level && !Marked(x, false)) Proves(x, Me.Marks[s.Id].At, Me.Marks[s.Id].From, "its runes were seen");
            }
            Opened(); Bonuses();
        }
        /// <summary>Flasks, charms and other things that are no uniques, in any order: what fits the build in the eyes of the gear page is worn, also when it is a better one.</summary>
        void Rest()
        {
            if (Me.Gear.Count + Me.Bases.Count == 0 || !Fits) return; List<GearReport> right = GearCheck.All(this).FindAll(delegate(GearReport r) { return r.State == GearState.Right && r.Want != null && r.From.Length > 0 && r.From != Sources.You; });
            foreach (GearReport r in right)
            {
                Wear w = r.Want; Predicate<Wear> alike = delegate(Wear x) { return x != null && !x.RuneOnly && x.Name == w.Name && x.Level == w.Level && Family(x.Slot) == Family(w.Slot); }; List<Step> all = Steps.FindAll(delegate(Step x) { return alike(x.Wear); }); if (all.FindAll(delegate(Step x) { return Marked(x, false); }).Count >= right.FindAll(delegate(GearReport x) { return alike(x.Want); }).Count) continue;      // two of a kind: one that is worn proves one
                Step s = all.Find(delegate(Step x) { return x.Wear == w && !Marked(x, false); }) ?? all.Find(delegate(Step x) { return !Marked(x, false); }); if (s != null) Proves(s, r.At, r.From, "worn");
            }
        }
        // ---- permanent bonuses: the log shows most of them only in part, but Path of Building's import holds the game's own list ----
        /// <summary>Quests whose reward is a thing in his bag, and it counts only when he has used it.</summary>
        static readonly string[] InBag = { "q0", "q2", "q4", "q12", "q14", "q22", "q24" };
        /// <summary>When the game's own answer was imported last.</summary>
        DateTime Import { get { DateTime t = Me.PobFile == PobLive.Name ? Me.PobAt : DateTime.MinValue; foreach (DateTime x in Me.Rewards.Values) if (x > t) t = x; return t; } }
        /// <summary>He was in the area of this quest, at that time or later.</summary>
        void Was(Step s, DateTime at) { if (!Rewards.Knows(s.Id) || at <= Last(s)) return; string note = There + s.Id + "@"; Me.Shown.RemoveAll(delegate(string x) { return x.StartsWith(note, StringComparison.Ordinal); }); Me.Shown.Add(note + Json.Time(at)); }
        DateTime Last(Step s) { string note = Note(There + s.Id + "@"); DateTime t; return note != null && Date(note.Substring(note.IndexOf('@') + 1), out t) ? t : DateTime.MinValue; }
        /// <summary>The import doesn’t show the reward of this quest, and he hasn’t been there since. The game's answer can be some minutes old.</summary>
        bool Lacks(Step s) { DateTime at; if (s.Kind != Kind.Quest || !Rewards.Knows(s.Id) || In(s, Me.Area)) return false; DateTime t = Import; return t != DateTime.MinValue && !Rewards.Proves(s.Id, Me, out at) && Last(s) < t.AddMinutes(-15); }
        /// <summary>... and he should have it by now. Said for a level: after that nobody knows whether he has made up for it.</summary>
        bool Missed(Step s) { KeyValuePair<int, double> c; return Lacks(s) && (Visited(s) || Due(s)) && came.TryGetValue(s.Id, out c) && !(Me.Level > c.Key && lived - c.Value >= Enough); }
        void Bonuses()
        {
            Places(); foreach (Step s in quests) { DateTime at; if (Rewards.Proves(s.Id, Me, out at)) Proves(s, at, Sources.Pob, "its reward is in the import"); else if (Visited(s) && Last(s) == DateTime.MinValue) Was(s, Me.AreaAt); }
            DateTime t = Import; string old = Note(Seen); if (t == DateTime.MinValue || old == Seen + Json.Time(t)) return; if (old != null) Me.Shown.Remove(old); Me.Shown.Add(Seen + Json.Time(t));
            foreach (Step s in quests)
            {
                if (!Lacks(s) || !Visited(s) && !Due(s)) continue; Mark m; bool done = Me.Marks.TryGetValue(s.Id, out m) && !m.Skipped; if (done && m.From == Sources.You && (m.At < t.AddMinutes(-15) || Me.Shown.Contains(Yes + Build.Id + "@" + Json.Time(m.At)))) { Me.Marks.Remove(s.Id); done = false; }      // he said so, but the game doesn’t know of it
                ComesUp(s.Id, Me.Level); if (!done) Journal.Write(Me, "not done after all: " + s.Id + ": its reward isn’t in the import", Sources.Pob, t);
            }
        }
        /// <summary>An ascendancy point proves its trial, also when he gives it back later. Some open only after a quest: has he such a point, the quest is done (Devotion to the King needs the queen).</summary>
        void Opened() { foreach (Step t in trials) { Mark m = Marked(t, false) ? null : MarkOf(t); if (m != null && !m.Skipped) Proves(t, m.At, m.From, "its points were taken"); } if (trials.Count > 0 && Game.AscendancyId(Me.Class).Length > 0 && !Marked(trials[0], false)) Proves(trials[0], Me.LevelAt, Sources.Log, "his class is " + Me.Class); foreach (Step c in crown) { Game.Node n = Plan.NodeOf(c.Take); DateTime at; if (n != null && n.Quest && Me.Points.TryGetValue(n.Id, out at)) foreach (Step q in quests) if (q.Area.Length == 0 && !Marked(q, false)) Proves(q, at, Sources.Log, n.Id + " needs it"); } }
        /// <summary>"Change to Engage and Eviscerate": he has both. "Raise both main gems to level 9": both attacks of that level are there.</summary>
        void Buttons(Step s, ref DateTime at, ref string from)
        {
            string text = Same(s.Do), source = ""; int want = 0, need = 0, have = 0; bool raise = s.Id.StartsWith("gems-", StringComparison.Ordinal) && int.TryParse(s.Do.Substring(Bare(s.Do).Length), out want); DateTime oldest = DateTime.MaxValue;
            foreach (GemPlan g in Build.Gems)
            {
                if (raise ? g.Level > s.Level || g.Until > 0 && g.Until < s.Level || !Attack(g.Name) : text.IndexOf(Same(g.Name), StringComparison.Ordinal) < 0 || g.Level != s.Level) continue; need++; foreach (GemHave h in Me.Gems) if (Same(h.Name) == Same(g.Name) && h.Level >= want) { have++; if (h.At < oldest) { oldest = h.At; source = h.From; } break; }
            }
            if (need > 0 && have == need) { at = oldest; from = source; }
        }
        static bool Attack(string gem) { Game.GemInfo g = Game.Gem(gem); return g != null && Array.IndexOf(g.Tags, "attack") >= 0 && Array.IndexOf(g.Tags, "persistent") < 0; }
        void Wears(List<Have1> wears, Wear w, ref DateTime at, ref string from)
        {
            string family = Family(w.Slot), name = Same(w.Name); bool again = w.Unique && !w.RuneOnly && Build.Gear.Exists(delegate(Wear x) { return !x.RuneOnly && x.Slot == w.Slot && x.Name == w.Name && x.Level < w.Level; }); List<Have1> fit = wears.FindAll(delegate(Have1 h) { return (w.RuneOnly ? h.Slot == w.Slot : h.Family == family) && Is(h, w, name) && (!again || Again(h.Item, w)); }); if (fit.Count == 0) return;
            int same = 0; if (!w.RuneOnly) foreach (Wear x in Build.Gear) { if (x == w) break; if (!x.RuneOnly && x.Level == w.Level && x.Name == w.Name && Family(x.Slot) == family) same++; } if (same < fit.Count) { at = fit[same].W.At; from = fit[same].W.From; }      // two of a kind: the second one needs a second one
        }
        /// <summary>The build wants the same unique in the same place once more: a better one, then its numbers must be known and good enough, or simply the same one again, then only when it is time.</summary>
        bool Again(Item i, Wear w) { bool any = false; foreach (Stat t in w.Stats) if (t.Must) { any = true; if (i == null || i.NameOnly || i.Value(t.Text) < t.Min) return false; } return any || w.Level <= Me.Level; }
        static string Family(string slot) { foreach (string f in new string[] { "Ring", "Charm", "Jewel", "Coin" }) if (slot.StartsWith(f, StringComparison.Ordinal)) return f; return slot.EndsWith("set 2", StringComparison.Ordinal) ? "Set 2" : slot == "Weapon" || slot == "Offhand" ? "Set 1" : slot; }
        static bool Is(Have1 h, Wear want, string name)
        {
            Item i = h.Item; if (want.Unique && !h.Lines.Contains(name)) return false; if (i == null) return want.Unique && !want.RuneOnly;
            if (want.RuneOnly) { foreach (string r in want.Runes) if (i.Holds(r) < want.Runes.FindAll(delegate(string x) { return x == r; }).Count) return false; return want.Runes.Count > 0; } if (want.Unique) return (want.Base.Length == 0 || i.Base.Length == 0 || i.Now != null || Same(i.Base) == Same(want.Base)) && (i.NameOnly || !want.Stats.Exists(delegate(Stat x) { return x.Sure && x.Must && i.Value(x.Text) <= 0; }));
            if (want.Loose) return want.Enough(i);
            bool any = false; foreach (Stat t in want.Stats) if (t.Must) { any = true; if (i.Value(t.Text) < t.Min) return false; } return any || want.Base.Length > 0 && Same(i.Base) == Same(want.Base);
        }

        // ---- pop-ups --------------------------------------------------------------------------------------------------
        /// <summary>The steps behind a line, and all lines of a pop-up: so several can be put together later without what is done by then.</summary>
        sealed class Origin { public Guide G; public List<Step> Steps = new List<Step>(); public List<PopLine> All; public string Sight = "", Where = ""; public AreaNote Note; }      // Sight: the notice behind the line. Note, Where: what not to miss in an area
        static readonly ConditionalWeakTable<object, Origin> origin = new ConditionalWeakTable<object, Origin>();
        public void Tell(Popup p) { if (Say != null) Say(p); }
        void Pop(string id, string title, Tone tone, List<PopLine> lines)
        {
            if (lines.Count == 0 || !Remember(id)) return; Popup p = new Popup(); p.Id = id; p.Title = title; p.Tone = tone; Origin o = new Origin(); o.G = this; o.All = lines; origin.Add(p, o); Fill(p, lines); Tell(p);
        }
        static void Fill(Popup p, List<PopLine> l) { for (int i = 0; i < l.Count; i++) if (i < 3) p.Lines.Add(l[i]); else p.More++; }
        static PopLine Line(Guide g, Kind kind, string text, string why, params Step[] steps) { PopLine l = new PopLine(kind, text, why, steps[steps.Length - 1]); Origin o = new Origin(); o.G = g; o.Steps.AddRange(steps); origin.Add(l, o); return l; }
        /// <summary>One line for each step. Points that follow each other share one and stay in the order given.</summary>
        static List<PopLine> Lines(Guide g, List<Step> steps)
        {
            List<PopLine> r = new List<PopLine>(); List<Step> rest = steps.FindAll(delegate(Step s) { return s.Take == null; }); rest.Sort(delegate(Step x, Step y) { return x.Order.CompareTo(y.Order); }); List<List<Step>> runs = new List<List<Step>>(); int at = 0, first = int.MaxValue;
            foreach (Step s in steps) { if (s.Take == null) continue; first = Math.Min(first, s.Order); List<Step> last = runs.Count > 0 ? runs[runs.Count - 1] : null; if (last == null || last[0].Kind != s.Kind || last[0].Take.Trial > 0 != s.Take.Trial > 0) runs.Add(last = new List<Step>()); last.Add(s); }
            foreach (Step s in rest) { if (s.Order < first) at++; Known k; string weak = g.Weak(s) ? g.Short(s.Wear.Str, s.Wear.Dex, s.Wear.Int, out k) : ""; string swap = s.Gem != null && Plan.Before(s.Gem, g.Build.Gems) ? g.Change(s) : ""; r.Add(Line(g, s.Kind, s.Do, weak.Length > 0 ? "First " + weak + " more" : swap.Length > 0 ? swap.TrimEnd('.') : From(g, s), s)); }
            if (runs.Count > 3) { List<Step> all = new List<Step>(); int away = 0; foreach (List<Step> x in runs) foreach (Step s in x) { all.Add(s); if (s.Take.Out) away++; } r.Insert(at, Line(g, Kind.Refund, "Give back " + away + " points, take " + (all.Count - away) + " new ones", "The overlay shows what comes first", all.ToArray())); return r; }
            for (int i = runs.Count - 1; i >= 0; i--) r.Insert(at, Together(g, runs[i])); return r;
        }
        /// <summary>The reason, and in front of it the uncut gem a new skill is made from, as long as both fit into two lines.</summary>
        static string From(Guide g, Step s) { string why = s.Why.Length > 0 ? s.Why : Gives(s); Cut c = s.Gem == null ? null : g.Report(s.Gem).Cut; return c == null || c.Level == 0 || c.Text.Length + why.Length > 88 ? why : "From an " + c.Text + (why.Length > 0 ? ". " + why : ""); }
        static PopLine Together(Guide g, List<Step> s)
        {
            Step last = s[s.Count - 1]; if (s.Count == 1) return Line(g, last.Kind, last.Do, last.Why, last); string what = last.Take.Trial > 0 ? " ascendancy points" : " points"; List<string> n = new List<string>(); List<string>[] sets = { new List<string>(), new List<string>(), new List<string>() }; foreach (Step x in s) { string name = Plan.NameOf(x.Take, g.Build.Class); n.Add(name); sets[Math.Min(2, x.Take.Set)].Add(name); }
            if (last.Take.Out) return Line(g, last.Kind, "Give back " + s.Count + what, s.Count > 4 ? last.Why : Plan.And(n), s.ToArray());
            int both = sets[1].Count; if (sets[0].Count == 0 && both == sets[2].Count) return both == 1 ? Line(g, last.Kind, "1 point for each weapon set", "Set 1: " + sets[1][0] + ". Set 2: " + sets[2][0], s.ToArray()) : Line(g, last.Kind, both + " points for each weapon set, up to " + n[n.Count - 1], "The overlay says which", s.ToArray());
            string text = s.Count + what + ": " + string.Join(", ", n.ToArray(), 0, n.Count - 1) + ", then " + n[n.Count - 1]; return Line(g, last.Kind, text.Length > 62 ? s.Count + what + ", up to " + n[n.Count - 1] : text, sets[1].Count + sets[2].Count > 0 ? "Some only for one weapon set: the overlay says which" : last.Why, s.ToArray());
        }
        /// <summary>What it gives for good.</summary>
        static string Gives(Step s) { List<string> p = new List<string>(); if (s.Points > 0) p.Add(s.Points + " weapon set points"); if (s.Ascendancy > 0) p.Add(s.Ascendancy + " ascendancy points"); if (s.Spirit > 0) p.Add(s.Spirit + " Spirit"); if (s.Bonus.Length > 0) p.Add(s.Bonus); return p.Count > 0 ? string.Join(", ", p.ToArray()) : s.Why; }
        static string Where(Step s) { return s.Area.Length == 0 ? "" : ", " + Plan.Nice(Game.AreaName(s.Area.Split(' ')[0])); }
        static string Range(int a, int b) { return a == b ? "Level " + b : "Levels " + a + " to " + b; }
        static string Small(string s) { return s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s.Substring(1); }
        /// <summary>What isn't there yet for the big change.</summary>
        List<KeyValuePair<Need, Step>> Missing() { return wants.FindAll(delegate(KeyValuePair<Need, Step> p) { if (!Over(state[p.Value.Order]) && Aside(p.Value)) return false; return !Over(state[p.Value.Order]) || words.ContainsKey(p.Value) && Steps.Exists(delegate(Step x) { Step main; return mates.TryGetValue(x, out main) && main == p.Value && !Over(state[x.Order]); }); }); }
        PopLine NeedLine(KeyValuePair<Need, Step> p) { return Line(this, p.Value.Kind, Plan.Nice(p.Key.Do), Plan.Nice(p.Key.Why), p.Value); }
        List<Step> Way() { return begun ? new List<Step>(way) : way.FindAll(delegate(Step s) { return s.Level < big || !tree.Exists(delegate(Spot p) { return p.S == s && p.Big; }); }); }
        /// <summary>All points he can spend now, if the ones he has just got (`fresh`) are of use for anything among them. The big respec isn't told point by point.</summary>
        List<Step> NewPoints(int fresh) { return idle >= fresh ? new List<Step>() : Way(); }

        /// <summary>One pop-up for the levels since the last one: what became possible with them, in build order.</summary>
        void TellLevels()
        {
            due = false; int from = Me.ToldLevel + 1, to = Me.Level; if (to < from) return; Me.ToldLevel = to; if (!Fits) return; stale = true; Work(); string id = (from == to ? "level:" : "levels:" + from + "-") + to; List<PopLine> lines = new List<PopLine>();
            if (change != null && from <= big && to >= big && !Over(state[change.Order]))      // the big change gets the pop-up for itself: what is missing, or that he can begin
            {
                foreach (KeyValuePair<Need, Step> p in Missing()) lines.Add(NeedLine(p)); bool ready = lines.Count == 0; if (ready) lines.Add(Line(this, Kind.Change, "Everything is ready", change.Why, change)); else lines[0].Text = "Still missing: " + Small(lines[0].Text); foreach (Step s in trials) if (state[s.Order] == State.Now) Remember("trial:" + s.Id);
                Pop(id, Range(from, to) + ": " + Small(change.Do), ready ? Tone.Good : Tone.Warning, lines); return;
            }
            List<Step> l = NewPoints(to - from + 1), free = Freshly();
            foreach (Step s in Steps)
            {
                if (s.Take != null || state[s.Order] != State.Now && !(state[s.Order] == State.Later && Reached(s) && Weak(s) && !Waits(s)) || s.Id.StartsWith("need:", StringComparison.Ordinal)) continue; bool here = s.Level >= from && s.Level <= to || free.Contains(s);
                if (s.Kind == Kind.Trial ? Remember("trial:" + s.Id) : here && (s.Kind != Kind.Quest || s.Area.Length == 0)) l.Add(s);      // quests with a place are told when he gets there
            }
            if (to <= Young) l.RemoveAll(delegate(Step s) { return !Remember(Told + s.Id); });      // a new character of another class: the first build has said some of it already
            Pop(id, Range(from, to), Tone.Step, Lines(this, l)); foreach (KeyValuePair<Need, Step> p in Missing()) if (p.Key.From >= from && p.Key.From <= to && !l.Contains(p.Value)) lines.Add(NeedLine(p)); Pop("soon:" + to, to >= big ? "Before you change the tree" : "Get ready for level " + big, Tone.Warning, lines);
        }
        void TellTrial(Step s) { List<Step> l = new List<Step>(); l.Add(s); Pop("trial:" + s.Id, "You can do a trial now", Tone.Info, Lines(this, l)); }
        const string Local = "Here: ";
        void Here(string id)
        {
            place = id; List<PopLine> l = new List<PopLine>(); foreach (Step s in Steps)
            {
                if (s.Kind != Kind.Quest && s.Kind != Kind.Trial || state[s.Order] != State.Now || !In(s, id) || Game.Safe(id) && Array.Exists(s.Area.Split(' '), delegate(string a) { return !Game.Safe(a); }) || Me.Shown.Contains("here:" + s.Id)) continue;      // in town only what is nowhere else
                l.Add(Line(this, s.Kind, Local + Small(s.Do), Gives(s), s)); if (l.Count > 1) Remember("here:" + s.Id); if (s.Kind == Kind.Trial) Remember("trial:" + s.Id);
            }
            string pop = l.Count > 0 ? "here:" + l[0].Step.Id : ""; if (Tips) foreach (BagThing b in Me.Bag) { if (l.Count >= 3) break; QuestItem q = Quests.Now(b, Me, Waiting); if (q == null || q.Do != "give" && q.Do != "place" || Array.IndexOf(q.Areas, id) < 0 || !Remember(Tip + "bag:" + q.Id)) continue; if (pop.Length == 0) pop = "area:bag:" + q.Id; PopLine p = new PopLine(Kind.Quest, Plan.Nice(q.Text), Plan.Nice(q.Why), StepOf(q.Step)); Origin o = new Origin(); o.G = this; o.Sight = "bag:" + q.Id; origin.Add(p, o); l.Add(p); }      // he has something in his bag that belongs here
            if (Tips) foreach (AreaNote n in Quests.In(id)) { Step s = StepOf(n.Step); if (s != null && (In(s, id) && Me.Shown.Contains("here:" + s.Id) || l.Exists(delegate(PopLine x) { return x.Step != null && x.Step.Id == s.Id; }))) Remember(Tip + n.Id); }      // the step itself has said it in this place
            if (Tips) foreach (AreaNote n in Quests.In(id)) { if (l.Count >= 3) break; if (!Wanted(n) || !Remember(Tip + n.Id)) continue; if (pop.Length == 0) pop = "area:" + n.Id; PopLine p = new PopLine(Kind.Quest, Plan.Nice(n.Text), Plan.Nice(n.Why), StepOf(n.Step)); Origin o = new Origin(); o.G = this; o.Note = n; o.Where = id; origin.Add(p, o); l.Add(p); }
            if (l.Count > 0) Pop(pop, Plan.Nice(Game.AreaName(id)), Tone.Info, l);
        }
        /// <summary>He has just reached the next act: what he must not leave behind. Only what is certain, and each thing once.</summary>
        void LeftBehind(string id)
        {
            List<PopLine> l = new List<PopLine>(); foreach (Step s in Steps) if ((s.Kind == Kind.Quest || s.Kind == Kind.Trial) && s.Must && s.Act > 0 && s.Act < act && !In(s, id) && Open(s) && Remember("left:" + s.Id)) l.Add(Line(this, s.Kind, s.Do, Gives(s) + Where(s), s)); Pop("left:" + act, "You left something behind", Tone.Warning, l);
        }
        /// <summary>Certainly not done: the log would show it, or he has never been there since the log follows him.</summary>
        bool Open(Step s) { if (state[s.Order] != State.Now) return false; return Shows(s) || !Visited(s) && Follows(s) || Missed(s) && !likely.Contains(s.Id); }

        /// <summary>Pop-ups whose turn has come: one summary, without what is done by now. Null when nothing is left to say.</summary>
        public static Popup Merge(List<Popup> waiting)
        {
            if (waiting == null || waiting.Count == 0) return null; Guide g = null; int lo = int.MaxValue, hi = 0; bool levels = true; List<Step> points = new List<Step>(), told = new List<Step>(); List<PopLine> l = new List<PopLine>(); Popup r = new Popup(), one = waiting[0]; r.Tone = Tone.Info;
            foreach (Popup p in waiting)
            {
                int a, b; if (Levels(p.Id, out a, out b)) { lo = Math.Min(lo, a); hi = Math.Max(hi, b); if (r.Tone == Tone.Info) r.Tone = Tone.Step; } else levels = false; if (p.Tone == Tone.Warning || p.Tone == Tone.Bad) r.Tone = p.Tone; r.Now |= p.Now; r.Seconds = Math.Max(r.Seconds, p.Seconds); Origin o; bool mine = origin.TryGetValue(p, out o); if (!mine) r.More += p.More;
                foreach (PopLine x in mine ? o.All : p.Lines) { Origin w; if (!origin.TryGetValue(x, out w)) { l.Add(x); continue; } g = w.G; if (w.Sight.Length > 0) { if (g.Sights().Exists(delegate(Sight y) { return y.W.Id == w.Sight; })) l.Add(x); continue; } if (w.Note != null) { if (g.Me.Area == w.Where && g.Wanted(w.Note)) l.Add(x); continue; } foreach (Step s in w.Steps) { State t = g.StateOf(s); if (Over(t)) continue; if (s.Take != null) { if (t == State.Now && !points.Contains(s)) points.Add(s); } else if (!told.Contains(s) && (!x.Text.StartsWith(Local, StringComparison.Ordinal) || In(s, g.Me.Area))) { told.Add(s); l.Add(x); } } }
            }
            if (points.Count > 0) { points.Sort(delegate(Step x, Step y) { return g.way.IndexOf(x).CompareTo(g.way.IndexOf(y)); }); l.InsertRange(0, Lines(g, points)); } if (l.Count == 0) return null; Fill(r, l); Origin c = new Origin(); c.G = g; c.All = l; origin.Add(r, c); if (waiting.Count == 1) { r.Id = one.Id; r.Title = one.Title; r.Tone = one.Tone; return r; }
            r.Id = levels ? "levels:" + lo + "-" + hi : "sum:" + waiting[waiting.Count - 1].Id; r.Title = hi > 0 ? Range(lo, hi) + (levels ? "" : ", and more") : "What came up"; return r;
        }
        static bool Levels(string id, out int a, out int b)
        {
            a = b = 0; string[] p = id.Split(':', '-'); if (p.Length == 2 && p[0] == "level" && int.TryParse(p[1], out a)) { b = a; return true; } return p.Length == 3 && p[0] == "levels" && int.TryParse(p[1], out a) && int.TryParse(p[2], out b);
        }

        // ---- what the build wears and presses at his level -------------------------------------------------------------
        /// <summary>The item, not the entry that only changes its runes.</summary>
        public Wear WearNow(string slot) { Step s = Slot(slot, false); return s == null ? null : s.Wear; }
        /// <summary>The runes that belong into it at his level.</summary>
        public List<string> RunesNow(string slot) { Step s = Slot(slot, true); return s == null ? new List<string>() : new List<string>(s.Wear.Runes); }
        Step Slot(string slot, bool runes) { Work(); Step r = null; foreach (Step s in Steps) if (s.Wear != null && s.Wear.Slot == slot && (runes || !s.Wear.RuneOnly) && Timely(s) && state[s.Order] != State.Skipped) r = s; return r; }
        bool Timely(Step s) { Step w; return (s.Level <= OldWay() || words.TryGetValue(mates.TryGetValue(s, out w) ? w : s, out w) && s.Level <= Me.Level && w.Do.StartsWith("Wear ", StringComparison.Ordinal)) && s.Wear.NeedLevel <= Me.Level && (s.Wear.Until == 0 || s.Wear.Until >= OldWay() || Kept(s)) && !Waits(s); }
        public List<GemPlan> GemsNow()
        {
            Work(); List<GemPlan> l = new List<GemPlan>(); foreach (Step s in Steps) { if (s.Gem == null || !Counts(s)) continue; l.RemoveAll(delegate(GemPlan x) { return x.Name == s.Gem.Name; }); l.Add(s.Gem); } return l;
        }
        /// <summary>The keys for his level. The ones for the new tree only after he has changed it, and those that live from a point only when he has it: one Whirling Assault is enough from the fourth trial on, not from level 75 on.</summary>
        public Play PlayNow
        {
            get { Work(); int l = OldWay(); Play r = null; for (int i = 0; i < Build.Plays.Count; i++) { Play p = Build.Plays[i], next = i + 1 < Build.Plays.Count ? Build.Plays[i + 1] : null; if (l >= p.From && !Waits(p.After) && (l <= p.To || p.To == 0 || next != null && l >= next.From && Waits(next.After))) r = p; } return r; }
        }

        // ---- what the pictures show -----------------------------------------------------------------------------------
        /// <summary>The switch in the settings: pop-ups say what not to miss in an area.</summary>
        public static bool Tips = true;
        /// <summary>One thing that isn't as the build wants it, or a chance. Keys: what was told once isn't told again, also when there is more of it later. Pops: new, and he can do it now.</summary>
        sealed class Sight { public Warning W; public List<string> Keys = new List<string>(); public bool Pops, Listed; }      // Listed: the list of steps says it already, only the pop-up is new
        List<Sight> sights; long sightsAt;
        /// <summary>What a picture, an import or Ctrl+C has shown: things in his bag, skills, gear. Without what stands in the list of steps anyway, that would be said twice.</summary>
        List<Sight> Sights()
        {
            Work(); if (sights != null && sightsAt == stamp) return sights; sightsAt = stamp; List<Sight> l = sights = new List<Sight>(); if (!Fits) return l;
            foreach (KeyValuePair<BagThing, QuestItem> p in carries)
            {
                BagThing b = p.Key; QuestItem q = p.Value; if (q.Text.Length == 0 || q.Do == "keep" || l.Exists(delegate(Sight x) { return x.W.Id == "bag:" + q.Id; })) continue; Step s = StepOf(q.Step); Mark m; if (s != null && Me.Marks.TryGetValue(s.Id, out m) && (m.At > b.At || m.Skipped)) continue; bool use = q.Do == "use", here = Array.IndexOf(q.Areas, Me.Area) >= 0;
                if (!use && s != null && open.Exists(delegate(Step x) { return x.Id == s.Id; })) continue; Sight n = Add(l, use && s != null ? 2 : use || here ? 1 : 0, "bag:" + q.Id, q.Text, q.Why.Length > 0 ? q.Why : s != null ? Gives(s) : "It is in your bag", "", b.At == DateTime.MinValue ? Me.BagAt : b.At, Sources.Screen); n.Pops = true; n.W.Step = s; n.W.Ask = s != null && use && s.Points == 0;
            }
            foreach (Step s in otherwise) if (s.Wear != null)
                {
                    DateTime at; Me.LookedAt.TryGetValue(s.Wear.Slot, out at); Worn w; Item i = Me.Gear.TryGetValue(s.Wear.Slot, out w) ? ItemText.Parse(w.Text) : null; Sight n = Add(l, s.Must ? 1 : 0, "step:" + s.Id, s.Do, i != null && i.Title.Length > 0 ? "You wear " + i.Title : Me.Empty.Contains(s.Wear.Slot) ? "Nothing is there" : "Something else is there", "Gear", at, Sources.Screen); n.W.Slot = s.Wear.Slot; n.W.Step = s;
                }
            if (Me.Gems.Count > 0) foreach (GemReport r in GemCheck.All(this))
            {
                if (r == null || r.Plan == null || !r.Known) continue; Step s = Steps.Find(delegate(Step x) { return x.Gem == r.Plan; }); bool seen = r.From == Sources.Screen, listed = s != null && open.Exists(delegate(Step x) { return x.Id == s.Id; }), raise = Attack(r.Plan.Name) && open.Exists(delegate(Step x) { return x.Id.StartsWith("gems-", StringComparison.Ordinal); }); string name = Plan.Nice(r.Plan.Name);
                List<GemNote> bad = r.Notes.FindAll(delegate(GemNote n) { return n.Must && n.Kind != "level" && n.Kind != "skill" && n.Kind != "unread" && !(listed && (n.Kind == "swap" || n.Kind == "add" || n.Kind == "out")); });
                if (bad.Count > 0)
                {
                    List<string> a = new List<string>(), b = new List<string>(); foreach (GemNote n in bad) { if (n.Out.Length > 0) a.Add(n.Out); if (n.In.Length > 0) b.Add(n.In); } bool one = bad.Count == 1, all = bad.TrueForAll(delegate(GemNote n) { return n.Out.Length + n.In.Length > 0; }); GemNote first = bad.Find(delegate(GemNote n) { return n.Kind == "wait" || n.Why.StartsWith("First ", StringComparison.Ordinal); });
                    Sight x = Add(l, 1, "gem:" + r.Plan.Id, one ? bad[0].Do : name + ": " + bad.Count + (bad.TrueForAll(delegate(GemNote n) { return n.Kind == "add"; }) ? " sockets are empty" : all ? " supports to put right" : " things to put right"), one ? bad[0].Why : first != null ? first.Why : a.Count + b.Count > 0 ? Plan.Swap(a, b).TrimEnd('.') : bad[0].Do, "Gems", r.At, r.From); foreach (GemNote n in bad) x.Keys.Add(n.Id); x.Pops = seen && s != null && state[s.Order] == State.Done;
                }
                foreach (GemNote n in r.Notes)      // calm ones: could be better, or he can go up a level
                {
                    if (n.Kind == "skill" || n.Kind == "unread" || n.Kind == "wait" || n.Must && n.Kind != "level" || listed && (n.Kind == "swap" || n.Kind == "add" || n.Kind == "out")) continue; Sight y = Add(l, 0, n.Id.Length > 0 ? n.Id : "tip:" + r.Plan.Id + ":" + n.Kind, n.Do, n.Why, "Gems", r.At, r.From); y.Pops = seen && n.Must; y.Listed = raise && n.Kind == "level";
                }
            }
            if (Me.Gear.Count + Me.Empty.Count + Me.Bases.Count > 0) foreach (GearReport r in GearCheck.Notices(this))
            {
                if (r == null || r.Do.Length == 0) continue; Step s = r.Want == null ? null : Steps.Find(delegate(Step x) { return x.Wear == r.Want; }); if (s != null && open.Exists(delegate(Step x) { return x.Id == s.Id; })) continue; bool seen = r.Seen > r.At || r.From == Sources.Screen; Sight n = Add(l, r.Tone == Tone.Warning || r.Tone == Tone.Bad ? 1 : 0, r.Id.Length > 0 ? r.Id : "gear:" + r.Slot, r.Do, r.Why.Length > 0 ? r.Why : r.Line, "Gear", r.Seen > r.At ? r.Seen : r.At, seen ? Sources.Screen : r.From); n.W.Slot = r.Slot; n.W.Step = s; n.Pops = seen;
            }
            return l;
        }
        /// <summary>This quest isn’t done yet, and he has been where it happens: so a book in his bag can be from it.</summary>
        bool Waiting(string step) { Step s = StepOf(step); return s != null && !Over(state[s.Order]) && Visited(s); }
        static Sight Add(List<Sight> l, int level, string id, string text, string why, string tab, DateTime at, string from)
        {
            Sight s = new Sight(); Warning w = s.W = new Warning(); w.Level = level; w.Id = id; w.Text = Plan.Nice(text); w.Why = Plan.Nice(why); w.Tab = tab; w.At = at; w.From = from; l.Add(s); return s;
        }
        /// <summary>For the page: things of the same kind share one line when there are more of them.</summary>
        List<Warning> Shortly()
        {
            List<Warning> l = new List<Warning>(); foreach (string tab in new string[] { "", "Gear", "Gems" }) for (int level = 2; level >= 0; level--)
                {
                    List<Sight> some = Sights().FindAll(delegate(Sight x) { return x.W.Tab == tab && x.W.Level == level && !x.Listed; }); if (tab.Length == 0 && level > 0 || some.Count < 2) { foreach (Sight x in some) l.Add(x.W); continue; }
                    List<string> names = some.ConvertAll(delegate(Sight x) { return x.W.Text; }); Warning w = new Warning(); w.Id = (tab.Length == 0 ? "bag" : tab) + ":" + level; w.Level = level; w.Tab = tab; w.At = some[0].W.At; w.From = some[0].W.From; w.Text = tab.Length == 0 ? some.Count + " quest items in your bag" : tab == "Gems" ? some.Count + (level > 0 ? " skills to put right" : " tips for your skills") : some.Count + (level > 0 ? " things to put right in your gear" : " tips for your gear"); w.Why = Few(names); l.Add(w);
                } return l;
        }
        /// <summary>A picture has just been read: what is new and can be done now, each thing once, all in one pop-up.</summary>
        void Notify()
        {
            if (!Fits) return; List<Sight> l = Sights().FindAll(delegate(Sight x) { return x.Pops && Math.Abs((now() - x.W.At).TotalMinutes) < 2 && Fresh(x); }); if (l.Count == 0) return; List<Sight> sorted = new List<Sight>(); for (int level = 2; level >= 0; level--) sorted.AddRange(l.FindAll(delegate(Sight x) { return x.W.Level == level; })); l = sorted; List<PopLine> lines = new List<PopLine>(); bool bag = true, gems = true, gear = true, bad = false;
            foreach (Sight x in l) { foreach (string k in x.Keys.Count > 0 ? x.Keys : new List<string> { x.W.Id }) Remember(Noted + k); PopLine p = new PopLine(x.W.Tab == "Gems" ? Kind.Gem : x.W.Tab == "Gear" ? Kind.Item : Kind.Quest, x.W.Text, x.W.Why, x.W.Step); Origin o = new Origin(); o.G = this; o.Sight = x.W.Id; origin.Add(p, o); lines.Add(p); bag &= x.W.Tab.Length == 0; gems &= x.W.Tab == "Gems"; gear &= x.W.Tab == "Gear"; bad |= x.W.Tab.Length > 0 && x.W.Level > 0; }
            Pop("saw:" + l[0].W.Id + "@" + Json.Time(now()), bag ? "In your bag" : gems ? "Your skills" : gear ? "Your gear" : "Seen just now", bad ? Tone.Warning : Tone.Info, lines);
        }
        bool Fresh(Sight x) { if (x.Keys.Count == 0) return !Me.Shown.Contains(Noted + x.W.Id); foreach (string k in x.Keys) if (!Me.Shown.Contains(Noted + k)) return true; return false; }

        // ---- permanent bonuses that lie in the bag ----
        /// <summary>The thing was seen in his bag, and he hasn’t said since that it is used: the notice stands for the step.</summary>
        bool Carried(Step s) { return s.Kind == Kind.Quest && carries.Exists(delegate(KeyValuePair<BagThing, QuestItem> p) { Mark m; return p.Value.Do == "use" && p.Value.Step == s.Id && !(Me.Marks.TryGetValue(s.Id, out m) && m.At > p.Key.At); }); }
        readonly List<KeyValuePair<BagThing, QuestItem>> carries = new List<KeyValuePair<BagThing, QuestItem>>();      // what lies in his bag, and what is to be done with it now
        /// <summary>What the bag shows. Seen with the thing: it isn’t used yet. Seen without it later: used.</summary>
        void Carries()
        {
            foreach (BagThing b in Me.Bag)
            {
                if (b.At == DateTime.MinValue) b.At = Whole(now()); QuestItem q = Quests.Now(b, Me, Waiting); Remember(Had + b.Id); if (q != null) Remember(Had + q.Id); Step s = q == null || q.Do != "use" ? null : StepOf(q.Step); if (s == null) continue; string note = Held + s.Id + "@"; Me.Shown.RemoveAll(delegate(string x) { return x.StartsWith(note, StringComparison.Ordinal); }); Me.Shown.Add(note + Json.Time(b.At)); Mark m;
                if (s.Points == 0 && Me.Marks.TryGetValue(s.Id, out m) && !m.Skipped && m.At < b.At) { Me.Marks.Remove(s.Id); Journal.Write(Me, "not used yet: " + s.Id + ": " + q.Name + " is in the bag", Sources.Screen, b.At); }
            }
            foreach (string x in Me.Shown.FindAll(delegate(string y) { return y.StartsWith(Held, StringComparison.Ordinal); }))
            {
                int i = x.IndexOf('@'); DateTime t; Step s = StepOf(x.Substring(Held.Length, i - Held.Length)); if (s == null || !Date(x.Substring(i + 1), out t) || Me.BagAt <= t) continue; if (Me.Bag.Exists(delegate(BagThing b) { QuestItem q = Quests.Now(b, Me, Waiting); return q != null && q.Step == s.Id && q.Do == "use"; })) continue; Me.Shown.Remove(x); if (s.Points > 0) continue; QuestItem thing = Quests.ForStep(s.Id); if (thing != null) Me.Shown.Remove(Noted + "bag:" + thing.Id); Proves(s, Me.BagAt, Sources.Screen, "it was in the bag and is gone");      // should it turn up again, the picture was wrong, and he hears it once more
            }
        }
        /// <summary>The character sheet before the boss and after him: is exactly this resistance higher by the bonus, or his Spirit, then he has used the thing.</summary>
        void Sheets()
        {
            foreach (string id in InBag)
            {
                Step s = StepOf(id); if (s == null || Marked(s, false)) continue; System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(s.Bonus, @"^\+(\d+)% (fire|cold|lightning) resistance$"); List<string> keys = new List<string>(); double by = s.Spirit; if (m.Success) { by = Number(m.Groups[1].Value); keys.Add(m.Groups[2].Value); foreach (string x in new string[] { "fire", "cold", "lightning" }) if (x != keys[0]) keys.Add(x); } else if (by > 0) keys.Add("spirit"); else continue;
                List<double> v = new List<double>(); DateTime at = DateTime.MinValue; string from = ""; foreach (string k in keys) { Known n; if (!Me.Stats.TryGetValue(k, out n) || v.Count > 0 && Math.Abs((n.At - at).TotalSeconds) > 2) break; v.Add(n.Value); at = n.At; from = n.From; } if (v.Count < keys.Count) continue;
                string old = Note(Sheeted + id + "="), now_ = Sheeted + id + "=" + string.Join("/", v.ConvertAll(delegate(double d) { return d.ToString("0.#", CultureInfo.InvariantCulture); }).ToArray()) + "@" + Json.Time(at); string fight = Note(Fought + id + "@"); DateTime t; if (fight == null && !likely.Contains(id)) { if (old == now_) continue; if (old != null) Me.Shown.Remove(old); Me.Shown.Add(now_); continue; }
                if (old == null || fight != null && (!Date(fight.Substring(fight.IndexOf('@') + 1), out t) || at <= t)) continue; string[] was = old.Substring(old.IndexOf('=') + 1).Split('@')[0].Split('/'); if (was.Length != v.Count) continue; double more = v.Count > 1 ? v[1] - Number(was[1]) : 0; bool same = true; for (int i = 1; i < v.Count; i++) same &= v[i] - Number(was[i]) == more; if (same && v[0] - Number(was[0]) == by + more) Proves(s, at, from, "the character sheet shows it: " + keys[0] + " " + was[0] + " before, " + v[0].ToString("0.#", CultureInfo.InvariantCulture) + " now");
            }
        }

        // ---- what not to miss where he is ----
        /// <summary>What he must not miss in this area, the permanent things first. Without what is done, picked up or put away, and without what stands on the page already.</summary>
        public List<AreaNote> Here()
        {
            Work(); List<AreaNote> l = new List<AreaNote>(); if (!Fits || Me.Area.Length == 0) return l; List<Warning> w = Warnings(); foreach (AreaNote n in Quests.In(Me.Area)) if (Wanted(n) && !open.GetRange(0, Math.Min(3, open.Count)).Exists(delegate(Step s) { return s.Id == n.Step; }) && !w.Exists(delegate(Warning x) { return x.Step != null && x.Step.Id == n.Step; })) l.Add(n); return l;
        }
        bool Wanted(AreaNote n) { Step s = StepOf(n.Step); return !Me.Shown.Contains(Put_ + n.Id) && (s == null || !Over(state[s.Order]) && !likely.Contains(s.Id) && !Carried(s)) && (n.Kind == "bonus" || !Below(n.Area)) && !Quests.Behind(n, Me); }
        /// <summary>He is far above this area: what lies around there isn’t worth his time any more.</summary>
        bool Below(string area) { Game.Area a = Game.AreaOf(area); return a != null && a.Level > 0 && a.Level + 12 < Me.Level; }
        /// <summary>He says that it is done.</summary>
        public void Away(AreaNote n) { if (n == null) return; if (StepOf(n.Step) != null) { Tick(StepOf(n.Step), Sources.You); return; } before = back.Count; string note = Put_ + n.Id; if (!Remember(note)) return; Diary("done: " + n.Text, Sources.You); back.Add(delegate { Me.Shown.Remove(note); }); Said(); }

        // ---- warnings -------------------------------------------------------------------------------------------------
        static readonly string[] Resist = { "fire", "cold", "lightning", "chaos" }, Attribute = { "str", "dex", "int" };
        /// <summary>At most five, worst first: what hurts, then what the pictures show in his bag, his skills and his gear, then tips.</summary>
        public List<Warning> Warnings()
        {
            List<Warning> l = new List<Warning>(); Work(); string name = Plan.Nice(Build.Name); if (!Fits) { Add(l, 2, "class", "This is " + A(Me.Class) + ". " + name + " needs " + A(Build.Class) + ".", "Choose another build or another character in Settings", null, null); return l; } string odd = Me.Shown.Find(delegate(string x) { return x.StartsWith(Character.Odd, StringComparison.Ordinal); }); DateTime when; if (odd != null) Add(l, 2, "who", "Do you play " + Me.Name + "?", "Your things look different. Another one? Click the name at the top", null, new Known(0, Date(odd.Substring(Character.Odd.Length), out when) ? when : Me.AreaAt, Sources.Screen)); l.AddRange(Shortly()); int lvl = Me.Level;
            string asc = Game.AscendancyId(Me.Class); if (asc.Length > 0 && Build.Ascendancy.Length > 0 && asc != Build.Ascendancy) Add(l, 2, "ascendancy", "This is " + A(Me.Class) + ". " + name + " needs " + A(Game.AscendancyName(Build.Ascendancy)) + ".", "The ascendancy points don’t fit", null, null);
            List<Step> left = Steps.FindAll(delegate(Step s) { return (s.Kind == Kind.Quest || s.Kind == Kind.Trial) && s.Must && Open(s) && !In(s, Me.Area) && (Due(s) || Missed(s)); }); Known import = left.TrueForAll(Missed) ? new Known(0, Import, Sources.Pob) : null;
            if (left.Count == 1) Add(l, 2, "left", (import != null ? "You missed: " : "Left behind: ") + Small(left[0].Do), Gives(left[0]) + Where(left[0]), left[0], import); else if (left.Count > 1) Add(l, 2, "left", (import != null ? "You missed " + left.Count + " permanent bonuses" : left.Count + " permanent bonuses left behind"), Few(left.ConvertAll(delegate(Step s) { return s.Do; })), left[0], import);
            Step bag = quests.Find(delegate(Step s) { return Array.IndexOf(InBag, s.Id) >= 0 && (likely.Contains(s.Id) || Proven(s)) && Missed(s); }); if (bag != null && !l.Exists(delegate(Warning x) { return x.Step == bag; })) Add(l, 2, "bag", "Use what is in your bag: " + Gives(bag), "You got it for this: " + bag.Do, bag, new Known(0, Import, Sources.Pob));
            Strangers(l); Numbers(l); Attributes(l, lvl); List<KeyValuePair<Need, Step>> miss = begun ? new List<KeyValuePair<Need, Step>>() : Missing().FindAll(delegate(KeyValuePair<Need, Step> p) { return p.Key.From <= lvl && !left.Contains(p.Value); });
            if (miss.Count > 0) { bool late = lvl >= big; string first = Small(Plan.Nice(miss[0].Key.Do)); if (miss.Count == 1) Add(l, late ? 2 : 1, "needs", (late ? "Still missing: " : "Before level " + big + ": ") + first, Plan.Nice(miss[0].Key.Why), miss[0].Value, null); else Add(l, late ? 2 : 1, "needs", miss.Count + (late ? " things missing for the big change" : " things to do before level " + big), Few(miss.ConvertAll(delegate(KeyValuePair<Need, Step> p) { return Plan.Nice(p.Key.Do); })), miss[0].Value, null); }
            foreach (Step s in trials) if (state[s.Order] == State.Now && !left.Contains(s) && !(miss.Count == 1 && miss[0].Value == s)) { Add(l, 1, "trial:" + s.Id, "You can do a trial: " + Small(s.Do), Gives(s), s, null); break; }
            int asks = 0; foreach (string x in Me.Shown) if (x.StartsWith(Ask, StringComparison.Ordinal)) asks++; if (asks > 0) { List<string> could = new List<string>(); foreach (Step s in quests) if (s.Points > 0 && !Over(state[s.Order]) && Visited(s) && could.Count < 3) could.Add(s.Do); Add(l, 1, "ask", asks * 2 + " points arrived. Which quest was it?", could.Count > 0 ? "Tick it: " + string.Join(" / ", could.ToArray()) : "Tick it in the list", null, null); }
            foreach (Step q in quests) if (q.Points > 0 && Proven(q) && !Rewarded(q) && !l.Exists(delegate(Warning x) { return x.Step == q || x.Step == null && x.Level > 0 && x.Id.StartsWith("bag:", StringComparison.Ordinal); })) { string note = Note(Thanks + q.Id + "="); if (note == null || lived - Number(note.Substring(note.LastIndexOf('=') + 1)) < 120) continue; Add(l, 2, "book", q.Points + " points are waiting for you", q.How.Count > 0 ? q.How[0] : q.Do, q, null); break; }
            Unseen(l, lvl);
            for (int i = 1; i < l.Count; i++) for (int k = i; k > 0 && l[k].Level > l[k - 1].Level; k--) { Warning w = l[k]; l[k] = l[k - 1]; l[k - 1] = w; } if (l.Count > 5) l.RemoveRange(5, l.Count - 5); return l;
        }
        /// <summary>One mild word about something nobody can see that would really hurt: his weapon, Spirit, a skill the build lives from. Only for a few levels.</summary>
        void Unseen(List<Warning> l, int lvl)
        {
            Step best = null; int rank = 0; foreach (Step s in unseen)
            {
                Step x; if (!ids.TryGetValue(s.Id, out x) || lvl > x.Level + 5 || x.Level >= big || likely.Contains(x.Id)) continue; int r = x.Wear != null && x.Must && !x.Wear.RuneOnly && x.Wear.Slot.StartsWith("Weapon") ? 3 : x.Kind == Kind.Quest && x.Spirit > 0 ? 2 : x.Gem != null && x.Must ? 1 : 0; if (r > rank) { rank = r; best = x; }
            }
            if (rank == 3 && l.Exists(delegate(Warning w) { return w.Tab == "Gear" && (w.Slot == best.Wear.Slot || w.Slot.Length == 0); })) return; if (rank == 3) Add(l, 1, "unseen", "Do you wear " + Plan.Nice(best.Wear.Name) + "? I can’t see it", "Open your inventory once, or tick it", best, null); else if (rank == 2) Add(l, 1, "unseen", "Did you " + Small(best.Do) + "? I can’t see it", best.Spirit + " Spirit" + Where(best) + ". Tick it if you did", best, null); else if (rank == 1) Add(l, 1, "unseen", "Do you use " + Plan.Nice(best.Gem.Name) + "? I can’t see it", "Open your skills once, or tick it", best, null);
        }
        static string Few(List<string> l) { return l[0] + ". " + l[1] + (l.Count > 2 ? ", and " + (l.Count - 2) + " more" : ""); }
        static void Add(List<Warning> l, int level, string id, string text, string why, Step s, Known k) { Warning w = new Warning(); w.Id = id; w.Level = level; w.Text = text; w.Why = why; w.Step = s; if (k != null) { w.At = k.At; w.From = k.From; } l.Add(w); }
        static string A(string s) { return (s.Length > 0 && "AEIOU".IndexOf(s[0]) >= 0 ? "an " : "a ") + s; }
        static string N(double v) { return Math.Floor(v).ToString("#,0", CultureInfo.InvariantCulture); }
        /// <summary>The last goal of the build for a level, or null.</summary>
        Target Goal(int level) { Target t = null; foreach (Target x in Build.Targets) if (x.Level <= level && (t == null || x.Level >= t.Level)) t = x; return t; }
        /// <summary>A number is old when he has taken ten points since: then his gear is probably another one.</summary>
        bool Old(Known k) { int n = 0; foreach (DateTime t in Me.Points.Values) if (t > k.At) n++; return n >= 10; }
        /// <summary>The character sheet against the goals of the build. Only numbers that are known, always with their age. Unknown ones get one mild hint how to give them.</summary>
        void Numbers(List<Warning> l)
        {
            Target t = Goal(OldWay()); if (t == null) return; List<string> low = new List<string>(); Known oldest = null; bool wanted = false; double worst = 0, bad = 0; string other = null;
            foreach (KeyValuePair<string, double> p in t.Min)
            {
                Known v; bool known = Me.Stats.TryGetValue(p.Key, out v); if (Array.IndexOf(Attribute, p.Key) >= 0) continue; if (Array.IndexOf(Resist, p.Key) < 0) { if (known && !Old(v) && 1 - v.Value / p.Value > bad) { bad = 1 - v.Value / p.Value; other = p.Key; } continue; }
                wanted |= p.Key != "chaos"; if (!known) continue; if (oldest == null || v.At < oldest.At) oldest = v; if (v.Value < p.Value) { low.Add(p.Key + " " + N(v.Value) + " of " + N(p.Value)); worst = Math.Max(worst, p.Value - v.Value); }
            }
            if (oldest == null) { if (wanted) Add(l, 1, "unknown", "I don’t know your resistances", "Open your character window in the game once, or type them in", null, null); } else if (Old(oldest)) Add(l, 1, "unknown", "Your resistances are from a while ago", "Open your character window in the game once more", null, oldest); else if (low.Count > 0) Add(l, worst >= 15 ? 2 : 1, "resist", "Low resistance: " + string.Join(", ", low.ToArray()), Plan.Nice(t.Why), null, oldest);
            if (bad > 0.05) Add(l, bad > 0.3 ? 2 : 1, "stat:" + other, "Low: " + Sheet.Name(other).ToLowerInvariant() + " " + N(Me.Stats[other].Value) + " of " + N(t.Min[other]), Plan.Nice(t.Why), null, Me.Stats[other]);
        }
        /// <summary>Strength, Dexterity, Intelligence for what comes within the next three levels: first the items, then what the build asks for (gems too).</summary>
        void Attributes(List<Warning> l, int lvl)
        {
            Known k; foreach (Step s in Steps)
            {
                if (s.Wear == null || s.Wear.RuneOnly || s.Level > lvl + 3 || s.Level >= big && !begun || Over(state[s.Order])) continue; string t = Short(s.Wear.Str, s.Wear.Dex, s.Wear.Int, out k); if (t.Length == 0) continue;
                Add(l, s.Level <= lvl ? 2 : 1, "attr:" + s.Id, t + " missing for " + Plan.Nice(s.Wear.Name.Length > 0 ? s.Wear.Name : s.Wear.Base), Plan.Needs(s.Wear) + (s.Level > lvl ? ", from level " + s.Level : ""), s, k); return;
            }
            Target g = Goal(begun ? lvl + 3 : Math.Min(lvl + 3, big - 1)); if (g == null) return; double a, b, c; g.Min.TryGetValue("str", out a); g.Min.TryGetValue("dex", out b); g.Min.TryGetValue("int", out c); string m = Short(a, b, c, out k); if (m.Length > 0) Add(l, 1, "attr", m + " missing", Plan.Nice(g.Why) + (g.Level > lvl ? ", from level " + g.Level : ""), null, k);
        }
        string Short(double str, double dex, double int_, out Known from)
        {
            from = null; List<string> p = new List<string>(); double[] want = { str, dex, int_ }; for (int i = 0; i < 3; i++) { Known v; if (want[i] <= 0 || !Me.Stats.TryGetValue(Attribute[i], out v) || v.Value >= want[i] || Old(v)) continue; double has = v.Value + Since(Sheet.Name(Attribute[i]), v.At); if (has >= want[i]) continue; p.Add(N(want[i] - has) + " " + Sheet.Name(Attribute[i])); from = v; } return Plan.And(p);
        }
        /// <summary>What the points he took after that moment give of an attribute.</summary>
        double Since(string name, DateTime at)
        {
            double sum = 0; foreach (KeyValuePair<string, DateTime> p in Me.Points) { if (p.Value <= at) continue; Spot q; if (spots.TryGetValue(p.Key, out q) && q.S.Take.Pick.Length > 0) { if (q.S.Take.Pick == name) sum += 5; continue; } Game.Node n = Game.NodeOf(p.Key); if (n != null) foreach (string x in n.StatsFor(Build.Class)) if (x.StartsWith("+") && (x.Contains(name) || x.EndsWith("all Attributes")) && x.IndexOf(" to ", StringComparison.Ordinal) > 0) sum += Number(x.Substring(1, x.IndexOf(" to ", StringComparison.Ordinal) - 1)); } return sum;
        }

        // ---- starting late --------------------------------------------------------------------------------------------
        LateStart late; long lateAt;
        /// <summary>Not null when the character is already further than the overlay has seen: what it worked out from the old log. The window asks the player whether it is right.</summary>
        public LateStart Late
        {
            get
            {
                if (!Me.Shown.Contains(Unsure + Build.Id) || !Fits) return null; Work(); if (late != null && lateAt == stamp) return late; LateStart s = new LateStart(); s.Level = Me.Level; s.Where = Plan.Nice(Game.AreaName(Me.Area)); s.Steps = Sure().Count; int all = 0, fit = 0, proven = 0; string from = "";
                foreach (string id in Me.Points.Keys) { Game.Node n = Game.NodeOf(id); if (n == null || n.Asc.Length > 0 || n.Free) continue; all++; if (spots.ContainsKey(id)) fit++; } foreach (Step q in quests) if (Proven(q)) proven++; foreach (Worn w in Me.Gear.Values) from = w.From; foreach (GemHave h in Me.Gems) if (from.Length == 0) from = h.From; if (from.Length == 0 && Me.LookedAt.Count > 0) from = Sources.Screen; int off = SeenWrong().Count;
                s.Lines.Add(all == 0 ? "The log doesn’t show your points" : fit + " of " + all + (Me.PointsWhole ? "" : " known") + " points match the build" + (Swap.Wrong.Count == 0 ? "" : ". The Tree page shows the other " + (Swap.Wrong.Count == 1 ? "one" : Swap.Wrong.Count.ToString()) + " in red")); s.Lines.Add(proven == 0 ? "The log doesn’t show which quests you did" : proven == 1 ? "1 quest is proven by the log" : proven + " quests are proven by the log"); s.Lines.Add(from.Length > 0 ? "Gear and gems come from " + (from == Sources.Screen ? "pictures of the game" : from) + (off == 0 ? "" : off == 1 ? ". One thing isn’t right yet and stays on your list" : ". " + off + " things aren’t right yet and stay on your list") : "Gear and gems aren’t known"); lateAt = stamp; return late = s;
            }
        }
        /// <summary>He starts late: bonuses for good up to his level that nothing has proved. Only he knows them.</summary>
        public List<Step> Bygone() { Work(); return Steps.FindAll(delegate(Step s) { return (s.Kind == Kind.Quest || s.Kind == Kind.Trial) && s.Level <= Me.Level && state[s.Order] == State.Now && !Carried(s); }); }
        /// <summary>He says that what is left in that list isn’t done. So it comes up again, and doesn’t step aside at once.</summary>
        public void StillOpen() { foreach (Step s in Bygone()) { Me.Shown.Remove(Likely + s.Id); ComesUp(s.Id, Me.Level); } Diary("the other quests are still open", Sources.You); Changes(); }
        double asked = -1; int askedAt;
        /// <summary>He plays on without an answer: a level and some minutes later the question steps aside too. What nobody knows is in the list of unchecked things then.</summary>
        void Unanswered()
        {
            if (!Me.Shown.Contains(Unsure + Build.Id)) return; if (asked < 0) { asked = lived; askedAt = Me.Level; return; } if (Me.Level <= askedAt || lived - asked < Enough) return; Me.Shown.Remove(Unsure + Build.Id); Me.Agreed = true; stale = true; Journal.Write(Me, "no answer about the late start, so only what is proven counts", "guide", now());
        }
        /// <summary>right: tick everything up to here. Otherwise only what the log or an import proves.</summary>
        public void Agree(bool right)
        {
            string note = Unsure + Build.Id; if (!Me.Shown.Contains(note)) return; List<Step> l = right ? Sure() : new List<Step>(); DateTime at = Whole(now()); foreach (Step s in l) Me.Marks[s.Id] = new Mark(false, at, Sources.You); Me.Shown.Remove(note); string yes = Yes + Build.Id + "@" + Json.Time(at); if (l.Count > 0) Remember(yes); Me.Agreed = true; Me.ToldLevel = Math.Max(Me.ToldLevel, Me.Level); due = false;
            back.Add(delegate { foreach (Step s in l) { Mark m; if (Me.Marks.TryGetValue(s.Id, out m) && m.At == at && m.From == Sources.You) Me.Marks.Remove(s.Id); } Me.Shown.Remove(yes); Remember(note); Me.Agreed = false; }); before = back.Count; Changes();
        }
        /// <summary>What "that's right" ticks: everything up to here that isn't proven, but nothing the log speaks against, nothing that was seen to be otherwise (see SeenWrong), and nothing of what must be ready for the big change.</summary>
        List<Step> Sure()
        {
            Work(); List<Step> l = new List<Step>(); bool whole = Me.PointsWhole, log = whole && Me.PointsFrom != Sources.Pob && Me.PointsFrom != Sources.Screen, old = false; foreach (Spot p in tree) old |= p.Big && p.S.Take.Out && Me.Points.ContainsKey(p.Key); bool past = begun || !whole && !old && Me.Level > big;      // old: he still has points that only the first tree has
            foreach (Step s in Steps)
            {
                if (Over(state[s.Order]) || s.Level > Me.Level || s.Level >= big && !past && s.Kind != Kind.Quest && s.Kind != Kind.Trial || !begun && (s.Kind == Kind.Buy || s.Level >= big) && (mates.ContainsKey(s) || wants.Exists(delegate(KeyValuePair<Need, Step> p) { return p.Value == s; }))) continue;
                if (s.Take != null) { if (!whole) l.Add(s); continue; } if (s.Kind == Kind.Trial) { if (!whole && Passed(s, 2)) l.Add(s); continue; } if (s.Kind != Kind.Quest) { l.Add(s); continue; } if (Lacks(s)) continue;
                bool there = Visited(s); if (s.Area.Length > 0 && !there && (!Passed(s, 2) || s.Level + 1 >= Me.Level) || s.Points > 0 && (log || there) || log && !there) continue; l.Add(s);      // been there and no points came, or never been there: the log says no
            }
            HashSet<Step> wrong = SeenWrong(); l.RemoveAll(wrong.Contains); foreach (Step s in tied) if (l.Contains(s) && Waits(s) && !l.Contains(StepOf(Behind(s)))) l.Remove(s); return l;      // the log shows that he hasn’t the point for it
        }
    }
    sealed class LateStart { public int Level; public string Where = ""; public int Steps; public List<string> Lines = new List<string>(); }       // Lines: up to 3 short sentences
}
