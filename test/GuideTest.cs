using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace BuildGuide
{
    /// <summary>Plays builds with made-up log lines and looks at what the guide says. Arguments: build files (without: the two built-in ones), "show" prints every pop-up, "steps" every step.
    /// Needs src/Json, Model, Game, Plan, Guide, ItemText, Pob, PobLive, Talk, Journal, Roster, GameLog and a class Program with Say and Log.</summary>
    static class GuideTest
    {
        static int bad, good; static bool show, steps; static double slowest; static int calls, over; static string where = "", slow = "";
        static void Check(bool ok, string what) { if (ok) good++; else { bad++; if (bad < 80) Console.WriteLine("  WRONG (" + where + "): " + what); } }

        /// <summary>The game and Roster in one: makes the lines and keeps the facts about the character.</summary>
        sealed class Sim
        {
            public Build B; public Character Me; public Guide G; public DateTime Clock = new DateTime(2026, 12, 29, 12, 0, 0); public List<Popup> Pops = new List<Popup>(); public int Changes; public List<LogLine> Log = new List<LogLine>(); public bool Beats = true, Live = true; readonly Stopwatch w = new Stopwatch(); public Predicate<Step> Ignore; public List<string> Last = new List<string>();
            public Sim(Build b, int level, string cls = null) { B = b; Me = new Character(); Me.Name = "Zara"; Me.Class = cls ?? b.Class; Me.Mine = true; Me.Level = level; Me.PointsWhole = level == 1; Me.PointsFrom = Sources.Log; }
            public void Start() { G = new Guide(B, Me, delegate { return Clock; }); G.Say += delegate(Popup p) { Pops.Add(p); if (show) Console.WriteLine(Text(p)); }; G.Changed += delegate { Changes++; }; }
            /// <summary>Close the program and open it again: only the file of the character stays.</summary>
            public void Restart() { Me = Character.Read(Me.Write()); Start(); }
            public void Wait(double s) { Clock = Clock.AddSeconds(s); Beat(); }
            void Beat() { if (!Beats || G == null) return; w.Restart(); G.Beat(); Time("Beat"); }
            void Time(string what) { double t = w.Elapsed.TotalMilliseconds; if (++calls < 3000) return; if (t > slowest) { slowest = t; slow = what + ", " + where; } if (t > 5) over++; }
            public void Line(LogLine l)
            {
                l.At = Clock; Log.Add(l);
                switch (l.What)
                {
                    case What.Level: if (l.Name == Me.Name) { Me.Level = l.Level; Me.Class = l.Class; Me.LevelAt = l.At; } break;
                    case What.Area: Me.Area = l.Id; Me.AreaLevel = l.Level; Me.AreaAt = l.At; break;
                    case What.Take: Me.Points[l.Id] = l.At; Me.Refunds.Remove(l.Id); break;
                    case What.Refund: Me.Points.Remove(l.Id); Me.Refunds[l.Id] = l.At; break;
                    case What.Points: if (l.WeaponSet) Me.SetPoints += l.Count; else Me.QuestPoints += l.Count; break;
                }
                Last.Add(l.What + ":" + (l.What == What.Level ? l.Level.ToString() : l.Id)); if (Last.Count > 6) Last.RemoveAt(0); if (G == null) return; w.Restart(); G.Happened(l, Live); Time("Happened");
            }
            public LogLine LevelLine(int n, string name = null) { LogLine l = new LogLine(); l.What = What.Level; l.Name = name ?? Me.Name; l.Class = Me.Class; l.Level = n; return l; }
            public void Up(int by = 1) { Wait(120); Line(LevelLine(Me.Level + by)); Beat(); }
            public void Go(string area) { Wait(60); LogLine l = new LogLine(); l.What = What.Area; l.Id = area; Game.Area a = Game.AreaOf(area); l.Level = a == null ? 1 : a.Level; Line(l); Beat(); }
            public void Reward() { Wait(30); foreach (bool set in new bool[] { false, true }) { LogLine l = new LogLine(); l.What = What.Points; l.Count = 2; l.WeaponSet = set; Line(l); } Beat(); }
            public void Point(string id, bool take) { Wait(2); PointLine(id, take); Beat(); }
            public void PointLine(string id, bool take) { LogLine l = new LogLine(); l.What = take ? What.Take : What.Refund; l.Id = id; l.Name = "x"; Line(l); }
            public static string Key(Step s) { Game.Node n = Plan.NodeOf(s.Take); return n == null ? s.Take.Id : n.Id; }
            public void Talk(string id) { LogLine l = new LogLine(); l.What = What.Talk; l.Id = id; l.Name = "x"; Line(l); }
            public void Tick(Step s) { Wait(1); w.Restart(); G.Tick(s, Sources.You); Time("Tick"); }

            /// <summary>Is the next point one that he can really take? It must touch the tree he has.</summary>
            public void Possible(Step s)
            {
                if (s.Take.Trial > 0) return; Game.Node n = Plan.NodeOf(s.Take); if (s.Take.Out) { Check(Me.Points.ContainsKey(n.Id), "gives back a point he has: " + s.Id); return; } bool ok = false; int start = Game.ClassOf(B.Class).Start; foreach (Game.Node x in n.Links) ok |= x.Num == start || Me.Points.ContainsKey(x.Id); foreach (int x in n.Needs) ok &= Me.Points.ContainsKey(Game.NodeOf(x).Id); Check(ok, "hangs together with the tree: " + s.Id + " at level " + Me.Level);
            }
            /// <summary>The next point as the guide says it. When many are said together: the first of them.</summary>
            public Step NextPoint() { Step s = G.Now(400).Find(delegate(Step x) { return x.Take != null; }); if (s == null) return null; foreach (Step x in G.Steps) if (x.Take == s.Take) return x; return null; }
            /// <summary>Does every point the guide asks for, one after the other. Returns how many.</summary>
            public int Points(int max = 400, bool strict = true)
            {
                int n = 0; while (n < max)
                {
                    Step s = NextPoint(); if (s == null) return n; if (strict) Possible(s); else Near(this, s); Point(Key(s), !s.Take.Out); if (G.StateOf(s) != State.Done) { string k = Key(s), d = ""; foreach (Step x in G.Steps) if (x.Take != null && x.Take.Node == s.Take.Node) { Mark m; d += " | " + x.Id + " " + G.StateOf(x) + " level " + x.Level + (Me.Marks.TryGetValue(x.Id, out m) ? " " + m.From + " " + m.At.ToString("HH:mm:ss") + (m.Skipped ? " skipped" : "") : ""); } if (where.Contains("random")) d += " || last: " + string.Join(" ", Last.ToArray()); if (Environment.GetEnvironmentVariable("DEBUG") != null) { foreach (Step x in G.Now(400)) Console.WriteLine("     now " + x.Id + " " + x.Do); foreach (string x in Me.Shown) if (x.StartsWith("up:")) Console.WriteLine("     " + x); Console.WriteLine("     whole " + Me.PointsWhole + ", quest points " + Me.QuestPoints + ", points " + Me.Points.Count); } Check(false, "done after the log line: " + s.Id + " at level " + Me.Level + ", has it " + Me.Points.ContainsKey(k) + d); return n; } good++; n++;
                }
                Check(max < 400, "points never end"); return n;
            }
            /// <summary>Ticks everything that is possible and isn't a point, a quest or a trial.</summary>
            public void Things() { for (int i = 0; i < 200; i++) { Step s = G.Now(400).Find(delegate(Step x) { return x.Take == null && x.Kind != Kind.Quest && x.Kind != Kind.Trial && (Ignore == null || !Ignore(x)); }); if (s == null) return; Tick(s); Check(G.StateOf(s) == State.Done, "done after the tick: " + s.Id); } Check(false, "things never end"); }
        }
        public static string Text(Popup p) { string s = p.Id + " | " + p.Title; foreach (PopLine l in p.Lines) s += " | " + l.Text + (l.Why.Length > 0 ? " (" + l.Why + ")" : ""); return s + (p.More > 0 ? " | and " + p.More + " more" : ""); }

        static int Main(string[] args)
        {
            List<Build> builds = new List<Build>(); foreach (string a in args) if (a == "show") show = true; else if (a == "steps") steps = true; else builds.Add(Build.Read(File.ReadAllText(a))); if (builds.Count == 0) builds = Game.Builds(); if (builds.Count == 0) { Console.WriteLine("no builds"); return 2; }
            foreach (Build b in builds)
            {
                Console.WriteLine("== " + b.Id); if (steps) { foreach (Step s in Plan.Steps(b)) Console.WriteLine(s.Order + " | " + s.Level + " | " + s.Id + " | " + s.Do + " | " + s.Why + " | " + string.Join(" / ", s.How.ToArray())); continue; }
                Whole(b); if (show) continue; Restarts(b); NeverTicks(b); Jumps(b); OtherOrder(b); Late(b); Skipped(b); Respec(b); Hand(b); Undos(b); Wrong(b); Import(b); Numbers(b); Merges(b); Talks(b); Sees(b); Weak(b); Strange(b); Small(b); Missed(b); NoAnswer(b); Bonuses(b); for (int i = 0; i < 12; i++) NoClicks(b, i); for (int i = 0; i < 25; i++) Random_(b, i);
            }
            Console.WriteLine(good + " checks right, " + bad + " wrong, " + calls + " calls, slowest " + slowest.ToString("0.0") + " ms (" + slow + "), over 5 ms: " + over); return bad == 0 ? 0 : 1;
        }

        // the way through the campaign: area, and what he does there. "R": the reward for the quest before it arrives here. "+3": levels
        const string Way = "G1_1 +1 G1_2 +1 G1_4 +2 G1_5 +1 G1_6 +1 G1_7 +2 G1_town G1_11 +1 R G1_12 +1 G1_13_1 +1 G1_town R G1_13_2 +1 G1_14 +1 G1_15 +1 G2_1 +1 G2_town G2_10_1 +1 G2_10_2 +1 G2_2 +1 G2_3 +1 G2_town G2_4_1 +1 G2_4_2 G2_town R G2_5_1 +1 G2_5_2 +1 G2_6 +1 G2_town G2_13 +1 G2_town G2_8 +2 G2_9_1 +1 G2_9_2 +1 G2_town R G2_12 +1 "
            + "G3_1 +1 G3_town G3_3 +1 R G3_4 +1 G3_2_1 +1 G3_5 +1 G3_6_1 +1 G3_6_2 +1 G3_town G3_2_2 +1 G3_7 +1 G3_10_Airlock G3_10 +1 G3_town G3_8 +1 G3_11 G3_14 +1 G3_16 +1 R G3_17 +1 G4_town G4_3_1 +1 G4_town G4_5_1 +1 G4_4_1 +1 G4_4_2 +1 G4_4_3 R G4_town G4_2_1 +1 G4_2_2 +1 G4_town R G4_11_1a +2 G5_1 +1 G5_2 +1 G5_3_1 +1 G5_5 G5_6 +1 G5_town R "
            + "G5_7 +1 G5_8_2 +1 G5_9 G5_4 +1 G5_3_1 G5_town R G5_13 +1 G6_1 +1 G6_5 +1 G6_6_1 R G6_6_2 +1 G_Endgame_Town R";
        /// <summary>A normal game with every quest, everything ticked at once, up to level 96.</summary>
        static void Whole(Build b)
        {
            where = b.Id + ", whole game"; Sim g = new Sim(b, 1); g.Start(); Check(g.G.Late == null, "a new character is never asked"); int rewards = 0; string trial = "";
            foreach (string s in Way.Split(' '))
            {
                if (s[0] == '+') for (int i = int.Parse(s.Substring(1)); i > 0; i--) { g.Up(); g.Points(); g.Things(); }
                else if (s == "R") { int was = Proven(g); g.Reward(); rewards++; Check(Proven(g) == was + 1, "reward " + rewards + " in " + g.Me.Area + " is matched"); g.Points(); }
                else { g.Go(s); if (s == "G2_13" || s == "G3_10") trial = s; else if (trial.Length > 0) { Step t = g.G.StepOf(trial == "G2_13" ? "trial-1" : "trial-2"); if (g.G.StateOf(t) == State.Now) g.Tick(t); trial = ""; g.Points(); } }
                foreach (Step q in g.G.Now(400)) if (q.Kind == Kind.Quest && q.Points == 0 && (" " + q.Area + " ").Contains(" " + g.Me.Area + " ")) g.Tick(q);
            }
            Check(rewards == 12, "12 rewards"); Console.WriteLine("  level " + g.Me.Level + " at the end of the campaign, quests proven " + Proven(g) + ", current " + (g.G.Current == null ? "-" : g.G.Current.Do)); foreach (Warning w in g.G.Warnings()) if (show) Console.WriteLine("  ! " + w.Level + " " + w.Text + " (" + w.Why + ")");
            while (g.Me.Level < 96) { g.Up(); g.Points(); g.Things(); foreach (Step t in g.G.Now(400)) if (t.Kind == Kind.Trial || t.Kind == Kind.Quest) g.Tick(t); g.Points(); g.Things(); g.Points(); }
            HashSet<string> seen = new HashSet<string>(); foreach (Popup p in g.Pops) Check(seen.Add(p.Id), "twice: " + p.Id); Console.WriteLine("  pop-ups " + g.Pops.Count + ", steps " + g.G.Steps.Count + ", done " + g.G.Done + ", to spend " + g.G.PointsToSpend);
            foreach (Step s in g.G.Steps) { State t = g.G.StateOf(s); if (t == State.Now || t == State.Later && s.Level <= 96) Console.WriteLine("  still open: " + s.Id + " " + t + " level " + s.Level); }
        }
        /// <summary>A life without a single click. The player does what he likes: some quests, some items, his points sooner or later. Nothing may get stuck, what comes first can really be done, and only what the log proves is ticked.</summary>
        static void NoClicks(Build b, int seed)
        {
            where = b.Id + ", no clicks " + seed; Random r = new Random(seed); Sim g = new Sim(b, 1); g.Start(); HashSet<string> did = new HashSet<string>(); double play = 0; string cur = ""; double curAt = 0; int curLevel = 1, longest = 0; bool moved = false; string trial = "", quest = ""; bool lazy = seed % 3 == 1; List<string> says = new List<string>();
            Action look = delegate
            {
                Step c = g.G.Current; string id = c == null ? "" : c.Id; if (id != cur) { cur = id; curAt = play; curLevel = g.Me.Level; if (c != null && says.Count < 400) says.Add(g.Me.Level + " " + c.Do); } if (c == null) return; Check(g.G.StateOf(c) == State.Now, "current is possible: " + id); Check(c.Level <= g.Me.Level || c.Take != null || c.Kind == Kind.Quest, "not above his level: " + id);
                if (c.Take != null) { Step n = g.NextPoint(); if (n != null) g.Possible(n); } bool shown = c.Take != null || c.Kind == Kind.Trial || c.Kind == Kind.Quest && (c.Points > 0 || c.Area.Length == 0 || (" " + c.Area + " ").Contains(" " + g.Me.Area + " ") || !g.Me.Shown.Contains("been:" + c.Area.Split(' ')[0])) || c.Id == "respec"; if (!shown) { longest = Math.Max(longest, g.Me.Level - curLevel); Check(!(g.Me.Level > curLevel + 1 && play - curAt > 700), "stuck since level " + curLevel + ", now " + g.Me.Level + ": " + c.Do); }
                foreach (Step u in g.G.Unchecked()) Check(g.G.StateOf(u) == State.Now, "put aside, but still open: " + u.Id); 
            };
            Action<double> pass = delegate(double sec) { g.Wait(sec); play += Math.Min(sec, 180); }; Action points = delegate { if (lazy && r.Next(3) > 0) return; while (true) { Step s = g.NextPoint(); if (s == null || s.Take.Trial > 0 && !did.Contains("trial")) break; if (s.Take.Trial > 0) did.Add("asc" + s.Id); g.Possible(s); pass(2); g.PointLine(Sim.Key(s), !s.Take.Out); g.Wait(0.1); look(); if (g.Me.Points.Count > 400) break; } };
            foreach (string s in (Way + " HideoutShoreline MapCenotes +1 HideoutShoreline MapCenotes +1 HideoutShoreline MapCenotes +2 HideoutShoreline MapCenotes +2 HideoutShoreline +2 MapCenotes +1").Split(' '))
            {
                if (s[0] == '+') for (int i = int.Parse(s.Substring(1)); i > 0 && g.Me.Level < 70; i--) { pass(r.Next(120, 420)); g.Line(g.LevelLine(g.Me.Level + 1)); g.Wait(0.1); look(); points(); look(); }
                else if (s == "R") { if (quest.Length > 0) { int was = Proven(g); pass(20); g.Reward(); look(); Check(Proven(g) == was + 1, "reward for " + quest + " is matched: " + (g.G.Warnings().Find(delegate(Warning w) { return w.Id == "ask"; }) == null ? "wrong" : "asks")); points(); } quest = ""; }
                else
                {
                    pass(r.Next(60, 400)); g.Go(s); look(); if (s == "G2_13" || s == "G3_10") trial = s; else if (trial.Length > 0) { did.Add("trial"); for (int i = 0; i < 2; i++) { Step a = null; foreach (Step x in g.G.Steps) if (x.Take != null && x.Take.Trial > 0 && g.G.StateOf(x) != State.Done && a == null) a = x; pass(4); g.PointLine(Sim.Key(a), true); g.Wait(0.1); look(); } trial = ""; }
                    foreach (Step q in g.G.Steps) if (q.Kind == Kind.Quest && q.Points > 0 && (" " + q.Area + " ").Contains(" " + s + " ") && g.G.StateOf(q) != State.Done) quest = q.Id;
                }
                if (g.Me.Level >= 65 && !moved && s == "HideoutShoreline")
                {
                    // the third trial, then the change as soon as the guide says so
                    List<Step> third = new List<Step>(); foreach (Step x in g.G.Steps) if (x.Take != null && x.Take.Trial == 3 && g.G.StateOf(x) != State.Done) third.Add(x); foreach (Step x in third) { pass(4); g.PointLine(Sim.Key(x), true); g.Wait(0.1); look(); }
                    if (g.G.Now(3).Exists(delegate(Step x) { return x.Kind == Kind.Change && x.Level == 65; })) { moved = true; for (int i = 0; i < 400; i++) { Step n = g.NextPoint(); if (n == null || n.Take.Trial > 0) break; g.Possible(n); pass(2); g.PointLine(Sim.Key(n), !n.Take.Out); g.Wait(0.1); look(); } }
                }
            }
            Check(g.G.BuildLevel == g.Me.Level && g.G.StateOf(Plan.BigChange(b, g.G.Steps)) == State.Done, "the big change came by itself: level " + g.Me.Level + ", now " + (g.G.Current == null ? "-" : g.G.Current.Do) + ", 65 pop-up " + (g.Pops.Find(delegate(Popup p) { return p.Title.Contains(": move"); }) != null)); foreach (KeyValuePair<string, Mark> m in g.Me.Marks) Check(m.Value.From == Sources.Log, "ticked without a proof: " + m.Key + " from " + m.Value.From); foreach (Step x in g.G.Steps) if (g.G.StateOf(x) == State.Done && (x.Wear != null || x.Gem != null || x.Kind == Kind.Buy)) Check(false, "nobody has seen this: " + x.Id); Twice(g);
            foreach (Popup p in g.Pops) if (p.Title.Contains(": move")) Check(p.Tone == (p.Lines[0].Text == "Everything is ready" ? Tone.Good : Tone.Warning), "the colour fits: " + Text(p));
            foreach (Popup p in g.Pops) Check(!p.Id.StartsWith("did:") && !p.Id.StartsWith("left:"), "no reproach: " + Text(p)); List<Step> all = g.G.Unchecked(); int done = g.G.Done; if (all.Count > 0) { Check(all[0].Level >= all[all.Count - 1].Level, "newest first"); g.G.TickAll(all); Check(g.G.Unchecked().Count == 0 && g.G.Done >= done + all.Count, "all with one click: " + all.Count + ", left " + g.G.Unchecked().Count); g.G.Undo(); Check(g.G.Done == done && g.G.Unchecked().Count == all.Count, "and one undo"); }

            if (seed == 0 || steps) { Console.WriteLine("  no clicks: " + all.Count + " put aside at level " + g.Me.Level + ", " + Proven(g) + " quests proven, small view changed " + says.Count + " times, longest " + longest + " levels on one thing"); if (Environment.GetEnvironmentVariable("SAYS") != null) foreach (string x in says) Console.WriteLine("     " + x); }
        }
        /// <summary>What NPCs and bosses say.</summary>
        static void Talks(Build b)
        {
            where = b.Id + ", talk"; Sim g = new Sim(b, 1); g.Start(); Action<string> say = delegate(string id) { g.Wait(5); g.Talk(id); g.Wait(0.1); }; Func<string, State> of = delegate(string id) { return g.G.StateOf(g.G.StepOf(id)); }; Func<string, bool> aside = delegate(string id) { return g.G.Unchecked().Contains(g.G.StepOf(id)); }; Func<string, bool> warns = delegate(string id) { return g.G.Warnings().Exists(delegate(Warning w) { return w.Id == id; }); };
            Action die = delegate { g.Wait(5); LogLine l = new LogLine(); l.What = What.Slain; l.Name = g.Me.Name; g.Line(l); g.Wait(0.1); }; Func<string> now = delegate { return g.G.Current == null ? "-" : g.G.Current.Id; };
            g.Go("G1_1"); g.Up(); g.Points(); g.Go("G1_2"); say("CarrionCroneAggroRandom"); Check(g.G.Fighting != null && g.G.Fighting.Id == "q0" && now() == "q0", "fighting Beira"); die(); Check(g.G.Fighting == null, "he died, the fight is over"); g.Go("G1_town"); Check(!aside("q0"), "she isn't beaten"); g.Go("G1_2"); say("CarrionCroneAggroRandom"); g.Go("G1_4");
            Check(of("q0") == State.Now && aside("q0") && now() != "q0", "he walked on alive: put aside, not ticked. Now " + now()); g.Go("G1_2"); Check(now() != "q0" && aside("q0"), "also when he comes back"); say("CarrionCroneAggroRandom"); Check(g.G.Fighting != null && now() == "q0" && !aside("q0"), "she is alive after all"); g.Go("G1_town"); Check(aside("q0") && g.G.Fighting == null, "and dead again");
            while (g.Me.Level < 11) { g.Up(); g.Points(); } g.Go("G1_11"); g.Go("G1_12"); say("KingInTheMists_CanopyEmerge"); Check(now() == "q2", "fighting the King"); say("KingInTheMists_PlayerDies"); Check(of("q2") != State.Done && aside("q2"), "his last words, or a taunt"); g.Go("G1_13_1"); Check(of("q2") == State.Done && g.G.MarkOf(g.G.StepOf("q2")).From == Sources.Log, "nobody died: done, says the log"); g.Go("G1_town"); g.Reward(); Check(of("q3") == State.Done || warns("ask"), "Una's points, or a question"); if (of("q3") != State.Done) g.Tick(g.G.StepOf("q3"));
            while (g.Me.Level < 47) { g.Up(); g.Points(); } g.Go("G4_town"); g.Go("G4_4_2"); foreach (string x in new string[] { "Tawhoa", "Tasalio" }) { say("Hinekora_" + x + "TestStart"); say("Hinekora_" + x + "TestEnd"); } Check(of("q21") != State.Done, "two of three tests"); say("Hinekora_NgamahuTestEnd"); Check(of("q21") == State.Done, "all three tests");
            say("YamaBoss_CombatDefeat_1"); Check(of("q20") == State.Done && !warns("book"), "Yama is beaten"); g.Go("G4_2_2"); g.Go("G4_town"); g.Go("G4_1_1"); g.Wait(100); g.Go("G4_town"); g.Go("G4_1_1"); g.Go("G4_town"); Check(warns("book"), "his coin is still in the bag"); g.Reward(); Check(of("q19") == State.Done && warns("book") && !warns("ask"), "the points in town are from Tujen, not for the coin: q19 " + of("q19")); g.Go("G4_4_2"); g.Go("G4_4_3"); g.Reward(); Check(!warns("book") && !warns("ask"), "Navali has paid"); 
            g.Go("G2_town"); g.Go("G2_13"); g.Go("Sanctum_1_Foyer_1"); say("BalbalaAfterRattlecageFight"); Check(of("trial-1") == State.Done && of("trial-2") != State.Done, "the first trial"); Check(g.G.Now(50).Exists(delegate(Step x) { return x.Take != null && x.Take.Trial == 1; }), "its points can be taken"); List<Step> crown = g.G.Steps.FindAll(delegate(Step x) { return x.Take != null && x.Take.Trial > 0; }); for (int i = 0; i < 2; i++) g.Point(Sim.Key(crown[i]), true); g.Go("G2_town"); g.Go("G3_10"); say("TrialmasterG3_ApproachInRewardRoomGainMoreAscensionPoints_6"); Check(of("trial-2") == State.Done && of("trial-3") != State.Done, "the next one"); for (int i = 2; i < 4; i++) g.Point(Sim.Key(crown[i]), true); g.Go("G3_town"); Check(of("trial-3") != State.Done, "only two trials");
            int proven = Proven(g); string marks = Sorted(g.Me); List<LogLine> log = new List<LogLine>(g.Log); foreach (LogLine l in log) g.G.Happened(l, false); Same(marks, Sorted(g.Me), "old lines twice change nothing");
            Character c = Character.Read(g.Me.Write()); c.Marks.Clear(); c.Shown.Clear(); c.ToldLevel = 0; c.Build = ""; Sim h = new Sim(b, 1); h.Clock = g.Clock; h.Me = c; h.Start(); foreach (LogLine l in log) h.G.Happened(l, false); Check(Proven(h) >= proven - 1 && h.G.StateOf(h.G.StepOf("trial-2")) == State.Done && h.G.StateOf(h.G.StepOf("trial-3")) != State.Done && h.G.StateOf(h.G.StepOf("q21")) == State.Done && h.G.StateOf(h.G.StepOf("q2")) == State.Done, "the same from the old log: " + Proven(h) + " of " + proven); marks = Sorted(h.Me); foreach (LogLine l in log) h.G.Happened(l, false); Check(marks == Sorted(h.Me), "and twice");
            g.G.Reopen(g.G.StepOf("q21")); Check(of("q21") != State.Done, "he says it isn't done"); foreach (LogLine l in log) g.G.Happened(l, false); Check(of("q21") != State.Done, "old sentences don't count any more"); g.Go("G4_4_2"); foreach (string x in new string[] { "Tawhoa", "Tasalio", "Ngamahu" }) say("Hinekora_" + x + "TestEnd"); Check(of("q21") == State.Done, "new ones do");
        }
        /// <summary>He takes other points than the build says, and spends the quests' points for one weapon set each. The log doesn't say for which set. Still the guide never says more than he has.</summary>
        static void Strange(Build b)
        {
            where = b.Id + ", strange points"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); HashSet<int> own = new HashSet<int>(), have = new HashSet<int>(); foreach (Step s in g.G.Steps) if (s.Take != null) { Game.Node n = Plan.NodeOf(s.Take); if (n != null) own.Add(n.Num); } have.Add(Game.ClassOf(b.Class).Start); int free = 0, sets = 0, pairs = 0;
            Func<Game.Node> other = delegate { foreach (int x in have) { Game.Node n = Game.NodeOf(x); foreach (Game.Node y in n.Links) if (!have.Contains(y.Num) && !own.Contains(y.Num) && y.Asc.Length == 0 && !y.Free && y.Type != 5 && y.Type != 4 && y.Needs.Length == 0) return y; } return null; };
            Action spend = delegate { while (free > 0) { Game.Node n = null; if (sets > 0) { Game.Node one = other(); if (one != null) { have.Add(one.Num); Game.Node two = other(); if (two != null) { have.Add(two.Num); g.Point(one.Id, true); g.Point(two.Id, true); sets--; free--; pairs++; continue; } have.Remove(one.Num); } } Step s = g.NextPoint(); if (s != null) { n = Plan.NodeOf(s.Take); g.Possible(s); } else n = other(); if (n == null) return; have.Add(n.Num); g.Point(n.Id, true); free--; } };
            foreach (string s in Way.Split(' ')) { if (s[0] == '+') for (int i = int.Parse(s.Substring(1)); i > 0; i--) { g.Up(); free++; Count(g, free, pairs); spend(); Count(g, free, pairs); } else if (s == "R") { g.Reward(); free += 2; sets += 2; Count(g, free, pairs); spend(); Count(g, free, pairs); } else g.Go(s); if (g.Me.Level >= 40) break; } Check(pairs > 2, "he had pairs: " + pairs);
        }
        static void Count(Sim g, int free, int pairs) { int n = g.G.Now(400).FindAll(delegate(Step x) { return x.Take != null && x.Take.Trial == 0; }).Count; Check(n <= free && (free == 0 || n > 0) && (pairs > 0 || g.G.PointsToSpend == free), "says " + n + " of " + free + " free points at level " + g.Me.Level + ", " + pairs + " pairs, to spend " + g.G.PointsToSpend); }
        /// <summary>Path of Building's import holds the game's own list of quest rewards.</summary>
        static void Bonuses(Build b)
        {
            where = b.Id + ", quest rewards"; Sim g = null; Action<string> import = delegate(string names) { g.Me.PobFile = PobLive.Name; g.Me.PobAt = g.Clock; foreach (string n in names.Split(' ')) if (n.Length > 0) g.Me.Rewards["QuestFlagRewardPassive" + n] = g.Clock; g.G.Refresh(); }; Func<string, State> of = delegate(string id) { return g.G.StateOf(g.G.StepOf(id)); }; Func<string, Warning> warns = delegate(string id) { return g.G.Warnings().Find(delegate(Warning w) { return w.Id == id; }); }; Func<string, bool> aside = delegate(string id) { return g.G.Unchecked().Exists(delegate(Step x) { return x.Id == id; }); };
            Action<int> play = delegate(int minutes) { for (int i = 0; i < minutes; i += 2) { g.Go("HideoutShoreline"); g.Go("G2_town"); } }; Action<int> to = delegate(int level) { while (g.Me.Level < level) { g.Up(); g.Points(); } }; Action walk = delegate { g = new Sim(b, 1); g.Start(); g.Go("G1_1"); g.Go("G1_2"); g.Go("G1_4"); to(11); g.Go("G1_11"); g.Reward(); g.Points(); g.Go("G1_12"); g.Go("G1_13_1"); g.Go("G1_town"); g.Reward(); g.Points(); to(15); g.Go("G1_15"); g.Go("G2_1"); to(20); };
            walk(); play(20); Check(aside("q0") && aside("q4"), "the log can't show them"); import("CroneDropUsed SpiritDraught1Used"); Check(of("q0") == State.Done && of("q2") == State.Done && g.G.MarkOf(g.G.StepOf("q0")).From == Sources.Pob && g.G.MarkOf(g.G.StepOf("q0")).At == g.Clock, "the import proves them"); Warning w0 = warns("left"); Check(w0 != null && w0.Text == "You missed: kill Candlemass" && w0.Why.StartsWith("+20 life") && w0.From == Sources.Pob && w0.At == g.Clock, "and what is missing: " + (w0 == null ? "-" : w0.Text + " / " + w0.Why)); Check(of("q4") == State.Now && !aside("q4") && g.G.Now(400).Exists(delegate(Step x) { return x.Id == "q4"; }), "it can be done now"); if (b.Id == "shadow" && w0 != null) Console.WriteLine("  import: " + w0.Text + ". " + w0.Why);
            string marks = Sorted(g.Me); g.G.Refresh(); g.Restart(); g.G.Refresh(); Check(marks == Sorted(g.Me), "the same import again changes nothing"); g.Go("G1_15"); Check(warns("left") == null, "he is there"); g.Go("G2_town"); Check(warns("left") == null, "he was there since: nobody knows"); play(20); import("CroneDropUsed SpiritDraught1Used ManorGargoyleUsed"); Check(of("q4") == State.Done && warns("left") == null, "now it is there");
            walk(); g.Go("G1_15"); g.Go("G2_town"); play(4); import("CroneDropUsed SpiritDraught1Used"); Check(warns("left") == null, "the game's answer can be some minutes old, so nothing is claimed about Candlemass"); play(20); import("CroneDropUsed SpiritDraught1Used"); Check(warns("left") != null, "the next one is sure"); g.Up(); g.Points(); Check(warns("left") != null, "still true"); play(8); Check(warns("left") == null && aside("q4"), "a level and some minutes later nobody knows any more: it steps aside");
            walk(); g.Tick(g.G.StepOf("q4")); play(20); import("CroneDropUsed SpiritDraught1Used"); Check(of("q4") != State.Done && warns("left") != null, "he ticked it, but the game doesn't know of it"); walk(); play(20); g.Tick(g.G.StepOf("q4")); g.Wait(60); import("CroneDropUsed SpiritDraught1Used"); Check(of("q4") == State.Done, "ticked a minute ago: his word counts"); g.G.Skip(g.G.StepOf("q6")); play(20); import("CroneDropUsed SpiritDraught1Used"); Check(of("q4") != State.Done && of("q6") == State.Skipped, "half an hour later the import knows better, but skipped stays skipped");
            walk(); g.Go("G1_2"); g.Wait(5); g.Talk("CarrionCroneAggroRandom"); g.Wait(9); g.Go("G2_town"); play(20); import("SpiritDraught1Used ManorGargoyleUsed"); Warning bag = warns("bag"); Check(bag != null && bag.Text == "Use what is in your bag: +10% cold resistance" && aside("q0") && warns("left") == null, "Beira is dead, but her reward isn't used: " + (bag == null ? "-" : bag.Text + " / " + bag.Why)); play(20); import("SpiritDraught1Used ManorGargoyleUsed CroneDropUsed"); Check(warns("bag") == null && of("q0") == State.Done, "used");
            g = new Sim(b, 30, b.Class); g.Me.Area = "G2_town"; g.Start(); Check(g.G.Late != null, "late"); g.G.Agree(true); Check(of("q4") == State.Done, "that's right, he says"); g.Wait(60); import("CroneDropUsed SpiritDraught1Used"); Check(of("q4") != State.Done && of("q0") == State.Done, "a minute later the import knows better"); g = new Sim(b, 30, b.Class); g.Me.Area = "G3_town"; g.Start(); import("CroneDropUsed"); g.G.Agree(true); Check(of("q4") != State.Done && of("q0") == State.Done, "what the import lacks isn't ticked");
            g = new Sim(b, 50, b.Class); g.Me.Area = "G5_1"; g.Start(); g.G.Agree(false); import("Tattoo1_ Tattoo2"); Check(of("q21") != State.Done, "two of three tests"); import("Tattoo3"); Check(of("q21") == State.Done, "all three"); Twice(g);
        }
        /// <summary>He starts late, the log knows nothing about before, and he doesn't answer the question.</summary>
        static void NoAnswer(Build b)
        {
            where = b.Id + ", no answer"; Sim g = new Sim(b, 36, b.Class == "Huntress" ? "Ritualist" : "Assassin"); g.Start(); Check(g.G.Late != null, "it asks"); Check(!g.G.Now(400).Exists(delegate(Step x) { return x.Take != null && x.Take.Trial == 0; }), "nobody knows his points, and he has none to spend"); g.Go("G3_town"); g.Go("G3_6_1"); Check(g.G.StateOf(g.G.StepOf("trial-1")) == State.Done, "his class proves the first trial: " + g.G.StateOf(g.G.StepOf("trial-1"))); Check(g.G.Late != null, "still asks"); g.Up(); Check(g.G.Late != null, "a level later, but only minutes: still asks"); g.Go("G3_town"); g.Go("G3_6_1"); g.Wait(170); g.Go("G3_town"); g.Go("G3_6_1"); g.Up(); Check(g.G.Late == null && !g.G.CanUndo, "then it is quiet, and there is nothing to undo");
            int free = 0; foreach (Step x in g.G.Now(400)) if (x.Take != null && x.Take.Trial == 0) free++; Check(free == 2 && g.G.PointsToSpend == -1, "two levels, two points: " + free);
            foreach (string id in new string[] { "q0", "q1", "q3", "q4", "q8" }) Check(!g.G.Now(400).Exists(delegate(Step x) { return x.Id == id; }) && g.G.Unchecked().Exists(delegate(Step x) { return x.Id == id; }), "nobody knows whether he did " + id + ": " + g.G.StateOf(g.G.StepOf(id))); Check(!g.G.Warnings().Exists(delegate(Warning w) { return w.Id == "left" || w.Id == "ask"; }), "and nobody says that he left it behind"); Check(g.G.Now(400).Exists(delegate(Step x) { return x.Id == "q12"; }), "what lies here is open"); foreach (KeyValuePair<string, Mark> m in g.Me.Marks) Check(m.Value.From == Sources.Log, "nothing is ticked that isn't proven: " + m.Key); Twice(g);
            Character old = Character.Read(g.Me.Write()); old.Shown.RemoveAll(delegate(string x) { return x.StartsWith("up:") || x.StartsWith("came:") || x.StartsWith("play:"); }); old.Shown.Add("level:2"); g.Me = old; g.Start(); g.Up(); Check(g.G.Late == null, "a file of the first version: nothing to ask"); Check(g.G.Now(400).Exists(delegate(Step x) { return x.Id == "q1"; }), "that one had seen everything since level 2, so The Crowbell is open");
        }
        /// <summary>Lines that the log reader had missed come minutes later, after newer ones.</summary>
        static void Missed(Build b)
        {
            where = b.Id + ", missed lines"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); while (g.Me.Level < 11) { g.Up(); g.Points(); } g.Go("G1_4"); g.Go("G1_town"); DateTime there = g.Clock.AddSeconds(30), paid = g.Clock.AddSeconds(90), took = g.Clock.AddSeconds(95), up = g.Clock.AddSeconds(100); g.Wait(120); g.Go("G1_4"); g.Go("G1_town"); g.Pops.Clear(); string trip = g.Me.Shown.Find(delegate(string x) { return x.StartsWith("trip:"); });
            Action<LogLine, DateTime> late = delegate(LogLine l, DateTime at) { l.At = at; g.G.Happened(l, true); g.Wait(0.1); }; LogLine a = new LogLine(); a.What = What.Area; a.Id = "G1_11"; a.Level = 10; late(a, there); Check(g.Pops.Count == 0 && g.Me.Shown.Contains("been:G1_11") && g.Me.Shown.Contains(trip), "an area from before: remembered, but he isn't there now: " + Titles(g));
            g.Me.QuestPoints += 2; g.Me.SetPoints += 2; foreach (bool set in new bool[] { false, true }) { LogLine r = new LogLine(); r.What = What.Points; r.Count = 2; r.WeaponSet = set; late(r, paid); } Check(g.G.StateOf(g.G.StepOf("q1")) == State.Done, "points from before belong to the place where he was then: " + g.G.StateOf(g.G.StepOf("q1"))); Step n = g.NextPoint(); g.Me.Points[Sim.Key(n)] = took; LogLine t = new LogLine(); t.What = What.Take; t.Id = Sim.Key(n); late(t, took); Check(g.G.StateOf(n) == State.Done, "a point from before");
            LogLine v = g.LevelLine(12); g.Me.Level = 12; late(v, up); Check(g.Pops.Exists(delegate(Popup p) { return p.Id == "level:12"; }), "a level from before is told when it is known: " + Titles(g)); LogLine k = new LogLine(); k.What = What.Talk; k.Id = "CarrionCroneAggroRandom"; k.Name = "x"; late(k, there); Check(g.G.Fighting == null, "no fight from before"); g.Go("G1_4"); Check(!g.G.Unchecked().Exists(delegate(Step x) { return x.Id == "q0"; }), "and it proves nothing"); Twice(g);
        }
        /// <summary>Small things from the tester.</summary>
        static void Small(Build b)
        {
            where = b.Id + ", two seconds"; Sim t = new Sim(b, 1); t.Start(); t.Go("G1_1"); while (t.Me.Level < 11) { t.Up(); t.Points(); } t.Go("G1_11"); t.Go("G1_13_1"); t.Go("G1_town"); foreach (bool set in new bool[] { false, true }) { LogLine p = new LogLine(); p.What = What.Points; p.Count = 2; p.WeaponSet = set; t.Line(p); t.Wait(1); } Check(t.Me.Shown.FindAll(delegate(string x) { return x.StartsWith("paid:"); }).Count == 1, "one reward in two lines, a second apart");
            where = b.Id + ", came in unseen"; t = new Sim(b, 1); t.Start(); t.Go("G1_1"); while (t.Me.Level < 36) { t.Up(); t.Points(); } t.Me.Area = "G3_6_1"; t.Restart(); t.Up(); t.Points(); Check(!t.G.Unchecked().Exists(delegate(Step x) { return x.Id == "q12"; }), "he is where Blackjaw is"); t.Go("G3_town"); t.Go("G3_7"); t.Up(); t.Points(); t.Go("G3_town"); t.Go("G3_7"); t.Go("G3_town"); t.Go("G3_7"); t.Go("G3_town"); Check(t.G.Unchecked().Exists(delegate(Step x) { return x.Id == "q12"; }) && (t.G.Current == null || t.G.Current.Id != "q12"), "he was there although no line told the guide, so it steps aside too: " + t.G.StateOf(t.G.StepOf("q12")));
            where = b.Id + ", small things"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); while (g.Me.Level < 15) { g.Up(); g.Points(); } g.Pops.Clear(); g.Go("G1_15"); Check(g.Pops.Count > 0 && g.Pops[0].Lines[0].Text.StartsWith("Here: "), "told in the area"); Check(Guide.Merge(g.Pops) != null, "still there"); g.Go("G1_town"); Popup m = Guide.Merge(g.Pops.FindAll(delegate(Popup p) { return p.Id.StartsWith("here:"); })); Check(m == null, "not here any more: " + (m == null ? "" : Text(m)));
            g = new Sim(b, 21); g.Start(); foreach (string s in new string[] { "G2_1", "G2_town", "G2_10_1", "G2_2", "G2_3", "G2_town", "G2_4_1" }) { g.Live = false; g.Go(s); } g.Live = true; Check(g.G.Late != null, "it asks"); g.G.Agree(true); Check(g.G.StateOf(g.G.StepOf("q6")) != State.Done && g.G.StateOf(g.G.StepOf("q4")) == State.Done, "Keth says nothing about the Valley of the Titans, but act 1 is over: " + g.G.StateOf(g.G.StepOf("q6")) + ", " + g.G.StateOf(g.G.StepOf("q4")));
        }
        static void Same(string a, string b, string what) { Check(a == b, what); if (a == b) return; List<string> x = new List<string>(a.Split('\n')), y = new List<string>(b.Split('\n')); foreach (string s in x) if (!y.Contains(s)) Console.WriteLine("     gone " + s); foreach (string s in y) if (!x.Contains(s)) Console.WriteLine("     new  " + s); }
        static string Sorted(Character c) { string[] l = c.Write().Replace("[", "\n").Replace("]", "\n").Replace(", ", "\n").Split('\n'); Array.Sort(l, string.CompareOrdinal); return string.Join("\n", l); }
        /// <summary>What a picture, an import or Ctrl+C shows.</summary>
        static void Sees(Build b)
        {
            where = b.Id + ", sees"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); Action<string, string, string> wear = delegate(string slot, string text, string from) { Worn w = new Worn(); w.Slot = slot; w.Text = text; w.From = from; w.At = g.Clock; g.Me.Gear[slot] = w; g.G.Refresh(); }; for (int i = 2; i <= 9; i++) { g.Up(); g.Points(); g.Go(i % 2 == 0 ? "G1_4" : "G1_5"); }
            Step agnar = g.G.StepOf("gear:weapon-agnar"); wear("Weapon", "Redbeak", Sources.Screen); Check(g.G.StateOf(agnar) != State.Done, "Redbeak isn't Agnar"); for (int i = 0; i < 3; i++) { g.Up(); g.Points(); g.Go("G1_4"); g.Go("G1_5"); } Check(g.G.Unchecked().Contains(agnar), "nobody sees it: put aside"); g.Wait(5); wear("Weapon", "Redbeak", Sources.Screen); Check(!g.G.Unchecked().Contains(agnar) && g.G.Now(400).Contains(agnar), "seen with something else: once more"); for (int i = 0; i < 2; i++) { g.Up(); g.Points(); g.Go("G1_4"); g.Go("G1_5"); } g.Wait(5); wear("Weapon", "Redbeak", Sources.Screen); Check(g.G.Unchecked().Contains(agnar), "but only once");
            g.Wait(5); wear("Weapon", "Agnar", Sources.Screen); Mark m = g.G.MarkOf(agnar); Check(g.G.StateOf(agnar) == State.Done && m.From == Sources.Screen && m.At == g.Clock, "the picture shows it"); g.Wait(600); wear("Weapon", "Agnar", Sources.Screen); Check(g.G.MarkOf(agnar).At == g.Clock, "seen again: only the age is new"); g.Wait(60); wear("Weapon", "Redbeak", Sources.Screen); Check(g.G.StateOf(agnar) == State.Done, "something else later opens nothing"); int undo = 0; while (g.G.CanUndo && undo++ < 5) g.G.Undo(); Check(g.G.StateOf(agnar) == State.Done, "undo doesn't touch what was seen");
            Sim h = new Sim(b, 1); h.Start(); h.Go("G1_1"); while (h.Me.Level < 31) { h.Up(); h.Points(); } Worn r = new Worn(); r.Slot = "Weapon"; r.From = Sources.Pob; r.At = h.Clock; r.Text = "Rarity: UNIQUE\nAgnar\nVampiric Longsword\nRune: Greater Glacial Rune\nRune: Greater Glacial Rune\nRune: Greater Glacial Rune\nImplicits: 0"; h.Me.Gear["Weapon"] = r; foreach (string n in new string[] { "Bloodied Blade", "Charged Slash" }) { GemHave x = new GemHave(); x.Name = n; x.Level = n[0] == 'B' ? 9 : 8; x.At = h.Clock; x.From = Sources.Pob; h.Me.Gems.Add(x); } h.G.Refresh(); Check(h.G.StateOf(h.G.StepOf("gear:weapon-agnar-runes")) == State.Done && h.G.StateOf(h.G.StepOf("gear:weapon-agnar")) == State.Done, "runes seen, so the sword too");
            Check(h.G.StateOf(h.G.StepOf("gems-8")) == State.Done && h.G.StateOf(h.G.StepOf("gems-9")) != State.Done, "both main gems have level 8, not yet 9: " + h.G.StateOf(h.G.StepOf("gems-8")) + ", " + h.G.StateOf(h.G.StepOf("gems-9")));
            Func<Sim, string, string, string, State> see = delegate(Sim x, string slot, string text, string id) { x.Wait(5); Worn w = new Worn(); w.Slot = slot; w.Text = text; w.From = Sources.Screen; w.At = x.Clock; x.Me.Gear[slot] = w; x.G.Refresh(); return x.G.StateOf(x.G.StepOf("gear:" + id)); }; Sim z = At65(b, true); if (b.Id == "gloomswarm") { Check(see(z, "Helmet", "Rarity: Unique\nMind of the Council\nDeath Mask", "helmet-council") == State.Done && see(z, "Helmet", "Rarity: Unique\nMind of the Council\nDeath Mask", "helmet-council-9") != State.Done, "only the name is known: that proves the first one, not the better one for level 94"); Check(see(z, "Helmet", "Rarity: UNIQUE\nMind of the Council\nDeath Mask\nSockets: S\nImplicits: 0\nAttacks have Added maximum Lightning Damage equal to 8% of maximum Mana", "helmet-council-9") != State.Done, "8% isn't enough"); Check(see(z, "Helmet", "Rarity: UNIQUE\nMind of the Council\nDeath Mask\nSockets: S S\nImplicits: 0\nAttacks have Added maximum Lightning Damage equal to 10% of maximum Mana", "helmet-council-9") == State.Done, "10% and two sockets are"); Check(see(z, "Chest", "Rarity: Unique\nGloomform\n", "chest-gloomform") == State.Done && see(z, "Chest", "Rarity: Unique\nGloomform\n", "chest-gloomform-19") != State.Done, "Gloomform too"); }
            else { Sim y = new Sim(b, 5); y.Start(); see(y, "Weapon", "Rarity: Unique\nRedbeak\n", "weapon-redbeak"); Check(see(y, "Offhand", "Rarity: Unique\nRedbeak\n", "offhand-redbeak") == State.Done && see(y, "Offhand", "Rarity: Unique\nRedbeak\n", "offhand-redbeak-65") != State.Done, "Redbeak at level 5 isn't the one for level 65"); Check(see(z, "Offhand", "Rarity: Unique\nRedbeak\n", "offhand-redbeak-65") == State.Done, "at 65 it is"); }
            if (b.Id == "gloomswarm") { Sim q = At65(b, false); Check(q.G.StateOf(q.G.StepOf("queen")) != State.Done, "the queen isn't proven yet"); foreach (Step x in q.G.Steps) if (x.Take != null && x.Take.Trial == 3) q.Point(Sim.Key(x), true); q.G.Refresh(); Check(q.G.StateOf(q.G.StepOf("queen")) == State.Done, "Devotion to the King needs the queen, so she is done"); }
        }
        /// <summary>Too little Strength: he can't put it on, so it isn't what comes now.</summary>
        static void Weak(Build b)
        {
            where = b.Id + ", too weak"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); while (g.Me.Level < 6) { g.Up(); g.Points(); } g.Me.Stats["str"] = new Known(7, g.Clock, Sources.You); g.Me.Stats["dex"] = new Known(40, g.Clock, Sources.You); g.G.Refresh(); g.Up(); g.Up(); g.Up(); Step agnar = g.G.StepOf("gear:weapon-agnar"); Check(g.G.StateOf(agnar) == State.Later, "7 Strength: not yet, " + g.G.StateOf(agnar)); Popup p = g.Pops[g.Pops.Count - 1]; PopLine line = p.Lines.Find(delegate(PopLine x) { return x.Text == "Wear Agnar"; }); Check(line != null && line.Why == "First 7 Strength more", "the pop-up says why: " + Text(p)); Check(g.G.Warnings().Exists(delegate(Warning w) { return w.Id == "attr:gear:weapon-agnar"; }), "and there is a warning");
            int had = 7; foreach (Step s in g.G.Steps) if (s.Take != null && s.Take.Pick == "Strength" && had < 14 && !g.Me.Points.ContainsKey(Sim.Key(s))) { g.Point(Sim.Key(s), true); had += 5; } Check(g.G.StateOf(agnar) == State.Now, "two Strength points later it goes: " + g.G.StateOf(agnar));
        }

        /// <summary>The same game again, closed and opened again after every level and every area: the same pop-ups, word for word.</summary>
        static void Restarts(Build b)
        {
            where = b.Id + ", restarts"; List<string> one = Run(b, false), two = Run(b, true); Check(one.Count == two.Count, "as many pop-ups with restarts: " + one.Count + " and " + two.Count); for (int i = 0; i < Math.Min(one.Count, two.Count); i++) if (one[i] != two[i]) { Check(false, "the same pop-up: " + one[i] + "  <>  " + two[i]); break; } else good++;
        }
        static List<string> Run(Build b, bool restart)
        {
            Sim g = new Sim(b, 1); g.Start(); List<string> l = new List<string>(); int rewards = 0; foreach (string s in (Way + " +33").Split(' '))
            {
                if (s[0] == '+') for (int i = int.Parse(s.Substring(1)); i > 0; i--) { g.Up(); if (restart) g.Restart(); g.Points(); g.Things(); if (restart) g.Restart(); }
                else if (s == "R") { g.Reward(); rewards++; if (restart) g.Restart(); Check(Proven(g) == rewards, "reward " + rewards + " is matched"); g.Points(); }
                else { g.Go(s); if (restart) g.Restart(); }
                if (g.Me.Level >= 60) foreach (Step t in g.G.Now(400)) if (t.Kind == Kind.Trial) g.Tick(t);
            }
            foreach (Popup p in g.Pops) l.Add(Text(p)); return l;
        }
        /// <summary>Several levels at once, in one line, in one batch or a few seconds apart.</summary>
        static void Jumps(Build b)
        {
            where = b.Id + ", jumps"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); g.Up(); g.Pops.Clear(); g.Wait(60); g.Up(4); Check(g.Pops.Count == 1 && g.Pops[0].Title == "Levels 3 to 6", "one line, four levels: " + Titles(g)); g.Pops.Clear();
            g.Wait(60); for (int i = 0; i < 3; i++) g.Line(g.LevelLine(g.Me.Level + 1)); g.Wait(0.1); Check(g.Pops.Count == 1 && g.Pops[0].Title == "Levels 7 to 9", "three lines in one batch: " + Titles(g)); g.Pops.Clear();
            g.Wait(60); for (int i = 0; i < 4; i++) { g.Line(g.LevelLine(g.Me.Level + 1)); for (int k = 0; k < 10; k++) g.Wait(0.1); } for (int k = 0; k < 40; k++) g.Wait(0.1); Popup wait = Guide.Merge(g.Pops.GetRange(1, g.Pops.Count - 1)); Check(g.Pops.Count == 4 && g.Pops[0].Title == "Level 10" && wait != null && wait.Title == "Levels 11 to 13", "four levels, a second between them, the last three wait: " + Titles(g)); g.Pops.Clear();
            g.Live = false; g.Up(); g.Up(); g.Up(); Check(g.Pops.Count == 0, "old lines never pop up"); g.Live = true; g.Restart(); g.Pops.Clear(); g.Go("G1_4"); Check(g.Pops.Exists(delegate(Popup p) { return p.Title == "Levels 14 to 16"; }), "after a pause one summary: " + Titles(g));
            Sim n = new Sim(b, 1); n.Beats = false; n.Start(); n.Go("G1_1"); n.Up(); n.Up(3); Check(n.Pops.Count == 3 && n.Pops[2].Title == "Levels 3 to 5", "without Beat it works too: " + Titles(n));
        }
        /// <summary>He never ticks anything: the small view still moves on with his level.</summary>
        static void NeverTicks(Build b)
        {
            where = b.Id + ", never ticks"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); Check(g.G.Current != null && g.G.Current.Id == "buy-start", "first of all he buys: " + (g.G.Current == null ? "-" : g.G.Current.Do)); int stuck = 0; string last = ""; foreach (string s in Way.Split(' ')) if (s[0] == '+') for (int i = int.Parse(s.Substring(1)); i > 0; i--)
                    {
                        g.Up(); g.Points(); Step c = g.G.Current; if (c == null) continue; if (c.Id == last) stuck++; else stuck = 0; last = c.Id; Check(c.Id != "buy-start", "not what comes before the start"); if (c.Wear != null || c.Gem != null || c.Kind == Kind.Change || c.Kind == Kind.Buy) foreach (Step x in g.G.Steps) if ((x.Wear != null || x.Gem != null || x.Kind == Kind.Change) && g.G.StateOf(x) == State.Now && x.Level > c.Level) { Check(false, "the newest first: " + c.Id + " before " + x.Id); break; } Check(stuck < 11, "stuck at level " + g.Me.Level + ": " + c.Do);
                    }
                else if (s == "R") g.Reward(); else g.Go(s);
        }
        static string Titles(Sim g) { string s = ""; foreach (Popup p in g.Pops) s += "[" + p.Title + "] "; return s; }
        /// <summary>He takes the points in another order, and some that aren't in the build at all.</summary>
        static void OtherOrder(Build b)
        {
            for (int seed = 0; seed < 6; seed++)
            {
                where = b.Id + ", other order " + seed; Random r = new Random(seed); Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); int strange = 0;
                for (int l = 2; l <= 62; l++)
                {
                    g.Up(); g.Things(); for (int guard = 0; g.G.PointsToSpend > 0 && guard < 30; guard++)
                    {
                        List<Step> can = new List<Step>(); foreach (Step s in g.G.Steps) if (s.Take != null && s.Take.Trial == 0 && !s.Take.Out && s.Level < 65 && !g.Me.Points.ContainsKey(Sim.Key(s)) && g.G.StateOf(s) != State.Done && g.G.StateOf(s) != State.Replaced) { bool ok = false; foreach (Game.Node x in Plan.NodeOf(s.Take).Links) ok |= g.Me.Points.ContainsKey(x.Id) || x.Num == Game.ClassOf(b.Class).Start; foreach (int x in Plan.NodeOf(s.Take).Needs) ok &= g.Me.Points.ContainsKey(Game.NodeOf(x).Id); if (ok && !can.Exists(delegate(Step y) { return y.Take.Node == s.Take.Node; })) can.Add(s); }
                        if (g.G.Current != null && g.G.Current.Take != null) g.Possible(g.G.StepOf(g.G.Current.Id)); if (seed % 2 == 1 && strange < 4 && r.Next(12) == 0) { foreach (Game.Node x in Game.Nodes) if (x.Asc.Length == 0 && x.Type < 2 && !x.Free && !g.Me.Points.ContainsKey(x.Id) && !b.Points.Exists(delegate(Take t) { return t.Node == x.Num; }) && x.Links.Exists(delegate(Game.Node y) { return g.Me.Points.ContainsKey(y.Id); })) { g.Point(x.Id, true); strange++; break; } continue; }
                        if (can.Count == 0) break; Step pick = can[r.Next(can.Count)]; int had = g.G.PointsToSpend; g.Point(Sim.Key(pick), true); Check(g.G.StateOf(pick) == State.Done, "out of order is simply done: " + pick.Id + " " + g.G.StateOf(pick)); Check(g.G.PointsToSpend == had - 1, "one point less to spend");
                    }
                }
                foreach (Step s in g.G.Now(400)) if (s.Take != null && !s.Take.Out) g.Possible(g.G.StepOf(s.Id)); Twice(g);
            }
        }
        static void Twice(Sim g) { HashSet<string> seen = new HashSet<string>(); foreach (Popup p in g.Pops) Check(seen.Add(p.Id), "twice: " + p.Id); }

        /// <summary>The overlay starts with a character that is already further. With the whole log, with the last part of it, and with nothing.</summary>
        static void Late(Build b)
        {
            foreach (int level in new int[] { 5, 34, 64, 70 }) foreach (string log in new string[] { "whole", "part", "none" }) foreach (bool right in new bool[] { true, false })
                    {
                        where = b.Id + ", late at " + level + ", " + log + (right ? ", right" : ", not right"); Sim g = Played(b, level); if (log == "part") { Dictionary<string, DateTime> p = new Dictionary<string, DateTime>(); DateTime from = g.Log[g.Log.Count * 2 / 3].At; foreach (KeyValuePair<string, DateTime> x in g.Me.Points) if (x.Value >= from) p[x.Key] = x.Value; g.Me.Points = p; g.Log.RemoveRange(0, g.Log.Count * 2 / 3); } if (log == "none") { g.Me.Points.Clear(); g.Me.Refunds.Clear(); g.Log.Clear(); g.Me.QuestPoints = g.Me.SetPoints = 0; }
                        g.Me.PointsWhole = log == "whole"; g.Start(); List<LogLine> old = new List<LogLine>(g.Log); foreach (LogLine l in old) g.G.Happened(l, false); g.Wait(1); Check(g.Pops.Count == 0, "old lines never pop up: " + Titles(g)); LateStart late = g.G.Late; Check(late != null && late.Level == level, "it asks"); if (late == null) continue; if (right && b.Id == "gloomswarm") Console.WriteLine("  late " + level + " " + log + ": " + string.Join(". ", late.Lines.ToArray()) + ". Would tick " + late.Steps + ". " + late.Where);
                        g.Tick(g.G.Steps[0]); g.G.Undo(); int done = g.G.Done; g.Restart(); Check(g.G.Late != null, "it asks again after a restart"); g.G.Agree(right);  Check(g.G.Late == null, "asked once"); Check(right ? g.G.Done >= done : g.G.Done == done, "ticks only when it's right"); if (right) Check(g.G.Done >= done + late.Steps && g.G.Done <= done + late.Steps + 24, "ticks what it said: " + (g.G.Done - done) + " and " + late.Steps);
                        foreach (Step s in g.G.Steps) { Mark m; if (!right && g.Me.Marks.TryGetValue(s.Id, out m)) Check(m.From == Sources.Log, "only what is proven: " + s.Id); if (right && log != "whole" && s.Take != null && s.Take.Trial == 0 && s.Level <= Math.Min(level, 64)) Check(g.G.StateOf(s) == State.Done || g.G.StateOf(s) == State.Replaced, "his points up to here are done: " + s.Id + " " + g.G.StateOf(s)); if (s.Level > level && s.Kind != Kind.Quest) Check(g.G.StateOf(s) == State.Later || log == "whole" || s.Take != null, "nothing ahead of him is done: " + s.Id + " " + g.G.StateOf(s)); }
                        g.Restart(); Check(g.G.Late == null, "not again after a restart"); g.Go("G3_town"); Check(!g.Pops.Exists(delegate(Popup p) { return p.Id.StartsWith("level"); }), "nothing about old levels: " + Titles(g)); g.Pops.Clear(); g.Up(); Check(g.Pops.Exists(delegate(Popup p) { return p.Id == "level:" + (level + 1); }) || level >= 64, "then the next level: " + Titles(g)); if (log == "whole") { g.Points(); } Twice(g);
                        g.G.Undo(); if (right) { Check(g.G.Late != null, "undo takes the answer back"); }
                    }
        }
        /// <summary>A character that was played up to a level without the overlay: every quest on the way done, points in build order.</summary>
        static Sim Played(Build b, int level)
        {
            Sim g = new Sim(b, 1); g.Start(); foreach (string s in (Way + " +40").Split(' ')) { if (s[0] == '+') for (int i = int.Parse(s.Substring(1)); i > 0 && g.Me.Level < level; i--) { g.Up(); g.Points(); } else if (g.Me.Level >= level) break; else if (s == "R") { g.Reward(); g.Points(); } else g.Go(s); }
            string file = g.Me.Write(); Character c = Character.Read(file); c.Marks.Clear(); c.Shown.Clear(); c.ToldLevel = 0; c.Agreed = false; c.Build = ""; g.Me = c; g.G = null; g.Pops.Clear(); return g;
        }
        /// <summary>Quests left out: no tick, one reminder at the next act, a warning, and the points in the build wait.</summary>
        static void Skipped(Build b)
        {
            where = b.Id + ", skipped quests"; Sim g = new Sim(b, 1); g.Start(); int here = 0; foreach (string s in Way.Substring(0, Way.IndexOf("G2_town G2_4_1")).Trim().Split(' ')) if (s[0] == '+') { g.Up(int.Parse(s.Substring(1))); g.Points(); g.Things(); } else if (s != "R") g.Go(s);
            Check(Proven(g) == 0, "nothing ticked without a reward"); Check(g.Me.Points.Count == g.Me.Level - 1, "only the points he has: " + g.Me.Points.Count); Popup left = g.Pops.Find(delegate(Popup p) { return p.Id == "left:2"; }); Check(left != null && left.Lines.Exists(delegate(PopLine x) { return x.Text == "Kill The Crowbell"; }), "reminder at the next act: " + (left == null ? "none" : Text(left))); List<Warning> w = g.G.Warnings(); Check(w.Count > 0 && w[0].Id == "left", "first warning: " + (w.Count > 0 ? w[0].Text : "none"));
            g.Go("G1_11"); foreach (Popup p in g.Pops) if (p.Id == "here:q1") here++; Check(here == 1, "told once when he gets there"); Check(g.G.Now(9).Exists(delegate(Step s) { return s.Id == "q1"; }) && g.G.Current.Id == "q1", "now the quest is what counts: " + g.G.Current.Do); g.Reward(); Check(Proven(g) == 1 && g.G.StateOf(g.G.StepOf("q1")) == State.Done, "done when the points come"); Check(g.Points() == 2, "two more points");
            // two quests on the same way and only one reward: ask, don't guess
            Sim h = new Sim(b, 9); h.Me.PointsWhole = true; h.Start(); h.G.Agree(false); h.Go("G1_town"); h.Go("G1_11"); h.Go("G1_13_1"); h.Go("G1_town"); h.Reward(); Check(Proven(h) == 0, "not clear: nothing ticked"); Warning ask = h.G.Warnings().Find(delegate(Warning x) { return x.Id == "ask"; }); Check(ask != null, "it asks which quest it was"); if (ask != null && b.Id == "gloomswarm") Console.WriteLine("  asks: " + ask.Text + " " + ask.Why);
            h.Restart(); Check(h.G.Warnings().Exists(delegate(Warning x) { return x.Id == "ask"; }), "it still asks after a restart"); foreach (LogLine l in h.Log.ToArray()) h.G.Happened(l, false); h.Tick(h.G.StepOf("q3")); Check(!h.G.Warnings().Exists(delegate(Warning x) { return x.Id == "ask"; }), "answered"); foreach (LogLine l in h.Log.ToArray()) h.G.Happened(l, false); Check(!h.G.Warnings().Exists(delegate(Warning x) { return x.Id == "ask"; }), "old lines don't ask again"); h.G.Undo(); Check(h.G.Warnings().Exists(delegate(Warning x) { return x.Id == "ask"; }), "undo asks again");
            h.Reward(); Check(!h.G.Warnings().Exists(delegate(Warning x) { return x.Id == "ask"; }) && Proven(h) == 2, "two rewards, two quests: then both are proven");
        }
        /// <summary>Ready for the respec: everything it needs is ticked.</summary>
        static Sim At65(Build b, bool ready)
        {
            Sim g = Played(b, 65); g.Me = Character.Read(g.Me.Write()); g.Start(); foreach (LogLine l in g.Log.ToArray()) g.G.Happened(l, false); g.G.Agree(true); g.Wait(5); if (ready) Ready(g, b); return g;
        }
        static void Ready(Sim g, Build b)
        {
            foreach (Step t in g.G.Steps) if (t.Kind == Kind.Trial && t.Level <= 65) { g.Tick(t); for (Step a; (a = g.G.Now(400).Find(delegate(Step x) { return x.Take != null && x.Take.Trial > 0; })) != null; ) g.Point(Game.NodeOf(a.Take.Node).Id, true); }
            foreach (Need n in b.Respec.Needs) { Step s = g.G.StepOf(n.Step) ?? g.G.StepOf("need:" + n.Id); if (g.G.StateOf(s) != State.Done) g.Tick(g.G.Now(400).Find(delegate(Step x) { return x.Id == s.Id; }) ?? s); }
        }
        static void Respec(Build b)
        {
            where = b.Id + ", respec, not ready"; Sim g = At65(b, false); g.Points(); Check(!g.G.Now(400).Exists(delegate(Step s) { return s.Kind == Kind.Change || s.Kind == Kind.Refund; }), "no big change as long as something is missing"); int points = g.Me.Points.Count; g.Up(); Check(!g.G.Now(400).Exists(delegate(Step s) { return s.Kind == Kind.Refund; }), "also not at 66"); Check(g.G.PlayNow != null && g.G.PlayNow.To <= 65, "still the old buttons"); Check(g.G.Warnings().Exists(delegate(Warning w) { return w.Id == "needs" && w.Level == 2; }), "it says what is missing");
            where = b.Id + ", respec, not ready"; g = At65(b, false); g.Points(); List<Step> can = g.G.Now(400); Check(can.Count > 0 && can[0].Do == Plan.Nice(FirstOpen(g, b).Do), "first what the change needs, in the words of its list: " + (can.Count > 0 ? can[0].Do + " <> " + FirstOpen(g, b).Do : "-")); Check(!can.Exists(delegate(Step s) { return s.Gem != null && s.Level >= 65; }) && !g.G.GemsNow().Exists(delegate(GemPlan x) { return x.Level >= 65; }), "no gems of the new build yet"); Check(g.G.BuildLevel == 64, "level 64 counts for the build: " + g.G.BuildLevel); Check(g.G.GemsNow().Count >= 3, "the old gems: " + g.G.GemsNow().Count); if (b.Id == "gloomswarm") { Console.Write("  now at 65:"); foreach (Step s in can) Console.Write(" [" + s.Do + "]"); Console.WriteLine(); Step rings = can.Find(delegate(Step s) { return s.Do.Contains("three mana rings"); }); g.Tick(rings); foreach (string id in new string[] { "gear:ring1-mana", "gear:ring2-mana", "gear:ring3-mana" }) Check(g.G.StateOf(g.G.StepOf(id)) == State.Done, "all three rings with one tick: " + id); g.G.Undo(); Check(g.G.StateOf(g.G.StepOf("gear:ring3-mana")) != State.Done, "and one undo"); Check(g.G.WearNow("Chest").Name != "Gloomform" && g.G.WearNow("Amulet").Id == "amulet-mana", "wears the old coat, but the new amulet: " + g.G.WearNow("Chest").Name + ", " + g.G.WearNow("Amulet").Name); }
            where = b.Id + ", respec, old points"; foreach (bool ready in new bool[] { false, true })
            {
                g = At65(b, false); List<Step> old = new List<Step>(); foreach (Step s in g.G.Steps) if (s.Take != null && !s.Take.Out && s.Level < 65 && s.Take.Trial == 0 && g.G.StateOf(g.G.StepOf("r:" + s.Take.Node) ?? s) == State.Later && g.G.StateOf(s) == State.Done) old.Add(s); old.RemoveRange(0, old.Count - 3); for (int i = 2; i >= 0; i--) g.Me.Points.Remove(Sim.Key(old[i])); g.G.Refresh();      // three points of the old tree he never took
                Check(g.G.StateOf(old[0]) == State.Now && g.G.StateOf(old[2]) == State.Now, "as long as something is missing they are still wanted: " + old[0].Id + " " + g.G.StateOf(old[0])); if (!ready) continue; Ready(g, b); Check(g.G.Current != null && g.G.Current.Kind == Kind.Change, "then the change: " + (g.G.Current == null ? "-" : g.G.Current.Do));
                foreach (Step s in old) { Check(g.G.StateOf(s) == State.Replaced || g.G.StateOf(s) == State.Done && g.Me.Refunds.ContainsKey(Sim.Key(s)), "not asked for any more: " + s.Id + " " + g.G.StateOf(s)); Check(g.G.StateOf(g.G.StepOf("r:" + s.Take.Node)) != State.Now, "and not given back"); } Check(!g.G.Now(400).Exists(delegate(Step s) { return s.Kind == Kind.Point && s.Level < 65; }), "no old points beside the change"); Step away = g.G.Now(400).Find(delegate(Step s) { return s.Kind == Kind.Refund; }); Check(away != null && !(away.Why + string.Join(" ", away.How.ToArray())).Contains(Plan.NameOf(old[2].Take, b.Class)), "and not in the refunds: " + (away == null ? "-" : away.Do + ", " + away.Why));
            }
            where = b.Id + ", respec, one by one"; g = At65(b, true); Step now = g.G.Current; Check(now != null && now.Kind == Kind.Change, "the change is what comes now: " + (now == null ? "-" : now.Id + " " + now.Do)); if (now == null) return; g.Tick(now); int lines = 0, words = 0; string last = ""; int pops = g.Pops.Count; List<string> said = new List<string>();
            while (lines < 400) { Step s = g.G.Current; if (s == null || s.Take == null) break; if (s.Do != last) { words++; last = s.Do; said.Add(s.Do); } Step first = g.NextPoint(); g.Possible(first); g.Point(Sim.Key(first), !first.Take.Out); lines++; }
            Check(lines > 130 && lines < 200, "all points changed: " + lines); Check(g.Pops.Count == pops, "no pop-up while he does it: " + Titles(g)); Check(g.G.PointsToSpend >= 0 && g.G.PointsToSpend <= 6, "to spend at the end: " + g.G.PointsToSpend); Final(g, b); Check(g.G.PlayNow != null && g.G.PlayNow.From == 65 && g.G.BuildLevel == 65, "the new buttons, level " + g.G.BuildLevel); Check(g.G.GemsNow().Exists(delegate(GemPlan x) { return x.Level == 65; }) && !g.G.GemsNow().Exists(delegate(GemPlan x) { return x.Name == "Herald of Ice"; }) && g.G.Now(400).Exists(delegate(Step s) { return s.Gem != null && s.Level == 65; }), "now the new gems"); if (b.Id == "gloomswarm") Console.WriteLine("  respec: " + lines + " lines, says for example: " + said[0] + " | " + said[1] + " | " + said[said.Count / 2] + " | " + said[said.Count - 1]);
            where = b.Id + ", respec, all in one second"; g = At65(b, true); int changes = g.Changes, had = g.G.PointsToSpend; pops = g.Pops.Count; List<string> all = new List<string>(); foreach (string id in g.Me.Points.Keys) if (Game.NodeOf(id).Asc.Length == 0) all.Add(id); foreach (string id in all) g.PointLine(id, false); g.Wait(0.1); Check(g.Pops.Count == pops, "no pop-up storm"); Check(g.Changes <= changes + 1, "one change, not " + (g.Changes - changes)); Check(g.G.PointsToSpend == all.Count + had, "all points free: " + g.G.PointsToSpend + " of " + all.Count);
            int n = g.Points(); Final(g, b); g.G.Undo(); Check(g.Me.Points.Count > 60, "undo doesn't touch what the log said"); g.Restart(); Final(g, b); g.Up(); Check(g.Points() >= 1, "the next level goes on");
            where = b.Id + ", respec, Done pressed"; g = At65(b, true); g.Tick(g.G.Current); int presses = 0; while (g.G.Current != null && g.G.Current.Take != null && presses < 60) { g.Tick(g.G.Current); presses++; } Final(g, b); Check(presses < 60, "a few presses: " + presses); for (int i = 0; i <= presses; i++) g.G.Undo(); Check(g.G.Current != null && g.G.Current.Kind == Kind.Change, "undo all the way back: " + (g.G.Current == null ? "-" : g.G.Current.Do));
        }
        static Need FirstOpen(Sim g, Build b) { foreach (Need n in b.Respec.Needs) { Step s = g.G.StepOf(n.Step) ?? g.G.StepOf("need:" + n.Id); if (g.G.StateOf(s) != State.Done && !g.G.Unchecked().Exists(delegate(Step x) { return x.Id == s.Id; })) return s.Wear != null ? n : new Need { Do = s.Do }; } return new Need(); }
        /// <summary>He has the points of the new tree and none that only the old one has.</summary>
        static void Final(Sim g, Build b)
        {
            Dictionary<int, bool> want = new Dictionary<int, bool>(); foreach (Take t in b.Points) if (t.Trial == 0) { if (t.Out) want.Remove(t.Node); else if (t.Level <= 65) want[t.Node] = true; } int miss = 0, extra = 0; foreach (int n in want.Keys) if (!g.Me.Points.ContainsKey(Game.NodeOf(n).Id)) miss++; foreach (string id in g.Me.Points.Keys) if (Game.NodeOf(id).Asc.Length == 0 && !want.ContainsKey(Game.NodeOf(id).Num) && !b.Points.Exists(delegate(Take t) { return t.Node == Game.NodeOf(id).Num && t.Level > 65; })) extra++;
            if (miss > 4) { string d = ""; foreach (int n in want.Keys) if (!g.Me.Points.ContainsKey(Game.NodeOf(n).Id)) foreach (Step x in g.G.Steps) if (x.Take != null && x.Take.Node == n) d += " " + x.Id + " " + g.G.StateOf(x); Console.WriteLine("   spend " + g.G.PointsToSpend + " now " + (g.G.Current == null ? "-" : g.G.Current.Do) + d); } Check(miss <= 4 && extra == 0, "the new tree: " + miss + " missing, " + extra + " too many");
        }
        /// <summary>The player corrects the tree by hand.</summary>
        static void Hand(Build b)
        {
            where = b.Id + ", by hand"; Sim g = new Sim(b, 1); g.Start(); for (int i = 0; i < 20; i++) { g.Up(); g.Points(); } Step third = null; int k = 0; foreach (Step s in g.G.Steps) if (s.Take != null && ++k == 3) { third = s; break; } int spend = g.G.PointsToSpend; g.Wait(5); g.G.HavePoint(third.Take.Node, false); Check(g.G.StateOf(third) == State.Now && g.G.PointsToSpend == spend + 1, "he doesn't have it: open again"); Check(g.G.Current.Id == third.Id, "and first in line"); g.G.Undo(); Check(g.G.StateOf(third) == State.Done && g.G.PointsToSpend == spend, "undo"); g.G.HavePoint(third.Take.Node, false); g.Wait(5); g.Point(Sim.Key(third), true); g.G.Undo(); Check(g.G.StateOf(third) == State.Done, "a later line of the log wins over the undo");
            g.G.Reopen(third); Check(g.G.StateOf(third) == State.Now, "not done after all"); g.G.HavePoint(third.Take.Node, true); Mark m; Check(g.G.StateOf(third) == State.Done && g.Me.Marks.TryGetValue(third.Id, out m) && m.From == Sources.You, "he has it, and it says who said so"); g.Wait(5); g.Point(Sim.Key(third), false); Check(g.G.StateOf(third) == State.Now, "a later line of the log wins"); Step later = null; foreach (Step s in g.G.Steps) if (s.Take != null && g.G.StateOf(s) == State.Later) { later = s; break; } g.G.HavePoint(later.Take.Node, true); Check(g.G.StateOf(later) == State.Done, "a point ahead of time"); g.Restart(); Check(g.G.StateOf(later) == State.Done && g.G.StateOf(third) != State.Done, "the same after a restart");
            int other = 0; foreach (Game.Node n in Game.Nodes) if (n.Asc.Length == 0 && n.Type == 0 && !b.Points.Exists(delegate(Take t) { return t.Node == n.Num; })) { other = n.Num; break; } g.G.HavePoint(other, true); Check(g.Me.Points.ContainsKey(Game.NodeOf(other).Id), "a point that isn't in the build"); g.G.Undo(); Check(!g.Me.Points.ContainsKey(Game.NodeOf(other).Id), "and back"); g.G.HavePoint(999999, true);
        }
        static string Picture(Sim g) { string s = ""; foreach (Step x in g.G.Steps) s += (int)g.G.StateOf(x); return s + g.G.PointsToSpend; }
        static void Undos(Build b)
        {
            where = b.Id + ", undo"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); for (int i = 0; i < 12; i++) { g.Up(); if (i < 9) g.Points(); } Random r = new Random(5); List<string> was = new List<string>(); while (g.G.CanUndo) g.G.Undo();
            for (int i = 0; i < 40; i++) { was.Add(Picture(g)); List<Step> can = g.G.Now(400); can.AddRange(g.G.Next(5)); Step s = can[r.Next(can.Count)]; g.Wait(3); if (r.Next(3) == 0) g.G.Skip(s); else g.G.Tick(s, Sources.You); Check(g.G.StateOf(s) == State.Skipped || g.G.StateOf(s) == State.Done, "ticked or skipped: " + s.Id); }
            for (int i = 39; i >= 0; i--) { Check(g.G.CanUndo, "can undo"); g.G.Undo(); if (Picture(g) != was[i]) { Check(false, "undo " + i + " brings back what was before"); break; } good++; } Check(!g.G.CanUndo, "nothing left to undo"); g.G.Undo();
            Step a = g.G.StepOf("gear:weapon-agnar"), c = g.G.StepOf("gear:weapon-redbeak"); g.Wait(5); g.G.Tick(c, Sources.You); g.Wait(5); g.G.Tick(a, Sources.Copy); g.Restart(); Check(g.G.CanUndo, "undo after a restart"); g.G.Undo(); Check(g.G.StateOf(a) != State.Done && g.G.StateOf(c) == State.Done, "the last one first"); g.G.Undo(); Check(g.G.StateOf(c) != State.Done, "then the one before"); Check(!g.G.CanUndo, "that was all");
            g.G.Skip(a); Check(g.G.StateOf(a) == State.Skipped, "skipped"); g.G.Tick(a, Sources.You); Check(g.G.StateOf(a) == State.Done, "skipped, then done"); g.G.Reopen(a); Check(g.G.StateOf(a) == State.Now, "open again"); g.G.Undo(); g.G.Undo(); g.G.Undo(); Check(g.G.StateOf(a) == State.Now && !g.G.CanUndo, "all back: " + g.G.StateOf(a));
        }
        static void Wrong(Build b)
        {
            where = b.Id + ", wrong class"; Sim g = new Sim(b, 20, "Knight"); g.Start(); Check(!g.G.Fits && g.G.Late == null && g.G.Current == null && g.G.Now(5).Count == 0, "nothing to do for a Knight"); for (int i = 0; i < 5; i++) g.Up(); g.Go("G1_11"); g.Reward(); Check(g.Pops.Count == 0, "no steps pop up: " + Titles(g)); List<Warning> w = g.G.Warnings(); Check(w.Count == 1 && w[0].Text.StartsWith("This is a Knight."), "it says why: " + (w.Count > 0 ? w[0].Text : "-")); if (b.Id == "gloomswarm") Console.WriteLine("  " + w[0].Text);
            g = new Sim(b, 1, ""); g.Start(); Check(g.G.Fits, "a class that isn't known yet is no reason to complain"); g = new Sim(b, 30, b.Class == "Huntress" ? "Amazon" : "Infiltrator"); g.Start(); Check(g.G.Fits && g.G.Warnings().Exists(delegate(Warning x) { return x.Id == "ascendancy"; }), "another ascendancy: a warning");
        }
        static void Import(Build b)
        {
            where = b.Id + ", import"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); for (int i = 0; i < 11; i++) g.Up(); DateTime at = g.Clock; Action<string, string> wear = delegate(string slot, string text) { Worn w = new Worn(); w.Slot = slot; w.Text = text; w.From = Sources.Pob; w.At = at; g.Me.Gear[slot] = w; };
            wear("Weapon", "Rarity: UNIQUE\nAgnar\nVampiric Longsword\nItem Level: 20\nImplicits: 0\n+7% to Critical Hit Chance"); wear("Ring 1", "Rarity: UNIQUE\nBlackheart\nIron Ring\nImplicits: 0"); wear("Boots", "Rarity: UNIQUE\nSeven-League Step\nFeatherweight Boots\nImplicits: 0"); GemHave gem = new GemHave(); gem.Name = "Herald of Ice"; gem.From = Sources.Pob; gem.At = at; g.Me.Gems.Add(gem); int c = g.Changes; g.G.Refresh(); Check(g.Changes == c + 1, "one change");
            foreach (string id in new string[] { "gear:weapon-agnar", "gear:boots-seven", "gem:herald-of-ice" }) Check(g.G.StateOf(g.G.StepOf(id)) == State.Done, "proven by the import: " + id); Check(g.G.StateOf(g.G.StepOf("gear:ring2-blackheart")) != State.Done || g.G.StateOf(g.G.StepOf("gear:ring1-blackheart")) != State.Done, "one Blackheart isn't two"); Check(g.G.StateOf(g.G.StepOf("gear:helmet-caelyn")) == State.Now, "the helmet is still open"); g.G.Refresh(); Check(g.Changes == c + 1, "no change, no call");
            Step a = g.G.StepOf("gear:weapon-agnar"); g.Wait(10); g.G.Reopen(a); g.G.Refresh(); Check(g.G.StateOf(a) == State.Now, "his word counts more than the old import"); g.Restart(); Check(g.G.StateOf(a) == State.Now, "after a restart too"); g.Wait(10); at = g.Clock; wear("Weapon", "Rarity: UNIQUE\nAgnar\nVampiric Longsword\nItem Level: 20\nImplicits: 0"); g.G.Refresh(); Check(g.G.StateOf(a) == State.Done, "a new import wins again");
        }
        static void Numbers(Build b)
        {
            where = b.Id + ", numbers"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); while (g.Me.Level < 24) { g.Up(); g.Points(); } Check(g.G.Warnings().Exists(delegate(Warning w) { return w.Id == "unknown"; }), "unknown resistances: a hint"); foreach (string k in new string[] { "fire", "cold", "lightning" }) g.Me.Stats[k] = new Known(k == "cold" ? -20 : 40, g.Clock, Sources.Pob); g.Me.Stats["str"] = new Known(25, g.Clock, Sources.You); g.G.Refresh(); Warning r = g.G.Warnings().Find(delegate(Warning w) { return w.Id == "resist"; }); Check(r != null && r.Text == "Low resistance: cold -20 of 15" && r.At == g.Clock && r.From == Sources.Pob && r.Level == 2, "low resistance with age and source: " + (r == null ? "none" : r.Text));
            Warning s = g.G.Warnings().Find(delegate(Warning w) { return w.Id == "attr:gear:helmet-thrillsteel"; }); Check(s != null && s.Text == "15 Strength missing for Thrillsteel" && s.From == Sources.You, "Strength for the next helmet: " + (s == null ? "none" : s.Text + " / " + s.Why)); while (g.Me.Level < 36) { g.Up(); g.Points(); } Check(!g.G.Warnings().Exists(delegate(Warning w) { return w.Id == "resist"; }) && g.G.Warnings().Exists(delegate(Warning w) { return w.Id == "unknown" && w.From == Sources.Pob; }), "old numbers are only a hint"); if (b.Id == "gloomswarm") foreach (Warning w in g.G.Warnings()) Console.WriteLine("  ! " + w.Level + " " + w.Text + " (" + w.Why + ")");
            foreach (Step x in g.G.Steps) { Check(x.Do.Length > 0 && x.Do.Length <= 75 && x.Do.IndexOf('\'') < 0, "words: " + x.Do); Check(x.How.Count <= 5, "not too many lines: " + x.Id + " " + x.How.Count); foreach (string h in x.How) Check(h != x.Why, "nothing said twice: " + x.Id + " " + h); }
        }
        static void Merges(Build b)
        {
            where = b.Id + ", merge"; Sim g = new Sim(b, 1); g.Start(); g.Go("G1_1"); g.Up(); g.Points(); g.Things(); g.Pops.Clear(); g.Up(); g.Up(); g.Up(); Popup m = Guide.Merge(g.Pops); Check(m != null && m.Title == "Levels 3 to 5" && m.Lines[0].Text.StartsWith("3 points"), "three waiting ones become one: " + (m == null ? "null" : Text(m))); if (b.Id == "gloomswarm" && m != null) Console.WriteLine("  merged: " + Text(m)); g.Points(1); m = Guide.Merge(g.Pops); Check(m != null && m.Lines[0].Text.StartsWith("2 points"), "one is done by now: " + (m == null ? "null" : Text(m)));
            g.Points(); g.Things(); Check(Guide.Merge(g.Pops) == null, "all done: nothing to say"); Check(Guide.Merge(new List<Popup>()) == null, "nothing waiting"); Popup other = new Popup(); other.Id = "item"; other.Title = "Wear it"; other.Lines.Add(new PopLine(Kind.Item, "Agnar", "", null)); List<Popup> l = new List<Popup>(); l.Add(other); Check(Guide.Merge(l) != null && Guide.Merge(l).Title == "Wear it", "somebody else's pop-up stays"); g.Up(); l.Add(g.Pops[g.Pops.Count - 1]); m = Guide.Merge(l); Check(m != null && m.Lines.Count >= 2, "mixed"); List<Popup> again = new List<Popup>(); again.Add(m); g.Up(); again.Add(g.Pops[g.Pops.Count - 1]); Check(Guide.Merge(again) != null, "a merged one can be merged again");
        }
        /// <summary>Ten thousand things that can happen, in any order: never an error, never the same pop-up twice, never a point he can't take.</summary>
        static void Random_(Build b, int seed)
        {
            where = b.Id + ", random " + seed; Random r = new Random(seed); Sim g = new Sim(b, r.Next(3) == 0 ? r.Next(2, 90) : 1); g.Beats = r.Next(5) > 0; g.Start(); List<Popup> all = new List<Popup>(); List<string> areas = new List<string>(Way.Split(' ')); areas.RemoveAll(delegate(string s) { return s[0] == '+' || s == "R"; }); areas.Add("HideoutShoreline"); areas.Add("MapCenotes"); areas.Add("NeverHeardOf"); List<Game.Node> nodes = new List<Game.Node>(Game.Nodes); int restarts = 0;
            for (int i = 0; i < 400; i++)
            {
                try
                {
                    g.Wait(r.Next(4) == 0 ? 0.1 : r.Next(1, 90)); Step s = g.G.Steps[r.Next(g.G.Steps.Count)]; switch (r.Next(16))
                    {
                        case 0: case 1: case 2: g.Go(areas[r.Next(areas.Count)]); break;
                        case 3: case 4: if (g.Me.Level < 100) g.Up(r.Next(6) == 0 ? Math.Min(100 - g.Me.Level, r.Next(1, 9)) : 1); break;
                        case 5: g.Reward(); break;
                        case 6: g.Points(r.Next(1, 9), false); break;
                        case 7: Step c = g.G.Current; if (c != null) if (r.Next(3) == 0) g.G.Skip(c); else g.Tick(c); break;
                        case 8: if (r.Next(2) == 0) g.Tick(s); else g.G.Skip(s); break;
                        case 9: g.G.Undo(); break;
                        case 10: g.Point(nodes[r.Next(nodes.Count)].Id, r.Next(2) == 0); break;
                        case 11: g.G.HavePoint(b.Points[r.Next(b.Points.Count)].Node, r.Next(2) == 0); break;
                        case 12: if (r.Next(4) == 0) foreach (string id in new List<string>(g.Me.Points.Keys)) g.PointLine(id, false); break;
                        case 13: if (r.Next(3) == 0) { g.Restart(); restarts++; if (r.Next(2) == 0) foreach (LogLine l in g.Log.GetRange(Math.Max(0, g.Log.Count - 40), Math.Min(40, g.Log.Count))) g.G.Happened(l, false); } break;
                        case 14: g.G.Reopen(s); break;
                        case 15: if (g.G.Late != null) g.G.Agree(r.Next(2) == 0); g.Line(g.LevelLine(r.Next(1, 90), "Somebody")); g.Me.Stats[Sheet.All[r.Next(Sheet.All.Length)]] = new Known(r.Next(-60, 200), g.Clock, Sources.You); g.G.Refresh(); break;
                    }
                    Step now = g.G.Current; if (now != null) Check(g.G.StateOf(now) == State.Now, "current is possible: " + now.Id); foreach (Step x in g.G.Now(3)) g.G.StateOf(x); g.G.Next(3); g.G.Warnings(); g.G.GemsNow(); g.G.WearNow("Weapon"); if (g.Me.PointsWhole && g.G.PointsToSpend > 0 && now != null && now.Take != null) { Step first = g.NextPoint(); if (first != null && first.Take.Trial == 0) Near(g, first); }
                }
                catch (Exception e) { Check(false, "error: " + e); return; }
            }
            Twice(g); if (g.Pops.Count > 0) Guide.Merge(g.Pops);
        }
        /// <summary>Hangs together with what he has, or with what he says he has.</summary>
        static void Near(Sim g, Step s)
        {
            if (s.Take.Out || s.Take.Trial > 0) return; bool ok = false; List<Step> maybe = g.G.Unchecked(); foreach (Game.Node x in Plan.NodeOf(s.Take).Links) { ok |= x.Num == Game.ClassOf(g.B.Class).Start || g.Me.Points.ContainsKey(x.Id); foreach (Step t in g.G.Steps) if (t.Take != null && t.Take.Node == x.Num && !t.Take.Out && (g.G.StateOf(t) == State.Done || maybe.Contains(t))) ok = true; } bool hole = false; foreach (Step t in g.G.Steps) if (t.Take != null && t.Order < s.Order && g.G.StateOf(t) == State.Skipped) hole = true; if (!ok) Check(hole, "random: hangs together: " + s.Id);
        }
        static int Proven(Sim g) { int n = 0; foreach (Step s in g.G.Steps) { Mark m; if (s.Kind == Kind.Quest && g.Me.Marks.TryGetValue(s.Id, out m) && m.From == Sources.Log) n++; } return n; }
    }
}
