using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>Makes the one list of steps from the lists of a build.</summary>
    static class Plan
    {
        /// <summary>All steps in build order, with Order set. Same build, same steps, same ids, always.</summary>
        public static List<Step> Steps(Build b)
        {
            List<Step> l = new List<Step>(); Dictionary<string, int> used = new Dictionary<string, int>(); int level = 1, trial = 1;
            foreach (Take t in b.Points)
            {
                Step s = Point(t, b.Class); s.Id = Free(used, (t.Out ? "r:" : "p:") + t.Node);
                if (t.Trial > 0) s.Level = trial = Math.Max(trial, t.Level); else s.Level = level = Math.Max(level, t.Level);      // the order of the list counts: only so the tree never falls apart
                l.Add(s);
            }
            foreach (GemPlan g in b.Gems) { Step s = Gem(g, b.Gems); s.Id = Free(used, "gem:" + (g.Id.Length > 0 ? g.Id : g.Name)); l.Add(s); }
            foreach (Wear w in b.Gear) { Step s = Gear(w, b.Gear); s.Id = Free(used, "gear:" + (w.Id.Length > 0 ? w.Id : w.Slot + "-" + w.Level)); l.Add(s); }
            foreach (Step s in b.Steps) { s.Id = Free(used, s.Id.Length > 0 ? s.Id : "step"); l.Add(s); }
            if (b.Respec != null)
            {
                Respec r = b.Respec; if (r.Do.Length > 0 && BigChange(b, l) == null) { Step s = new Step(); s.Id = Free(used, "respec"); s.Kind = Kind.Change; s.Level = r.Level; s.Do = r.Do; s.Why = r.Why; s.How = r.How; s.Must = true; l.Add(s); }
                foreach (Need n in r.Needs) if (n.Step.Length == 0 || !used.ContainsKey(n.Step)) { Step s = new Step(); s.Id = Free(used, "need:" + n.Id); s.Kind = Kind.Buy; s.Level = Math.Max(1, n.From); s.Do = Nice(n.Do); s.Why = Nice(n.Why); s.Must = true; if (n.Price.Length > 0) s.How.Add("Price: " + n.Price); l.Add(s); }
            }
            Dictionary<Step, int> place = new Dictionary<Step, int>(); for (int i = 0; i < l.Count; i++) place[l[i]] = i;
            l.Sort(delegate(Step x, Step y) { int c = x.Level.CompareTo(y.Level); if (c == 0) c = Rank(x).CompareTo(Rank(y)); return c != 0 ? c : place[x].CompareTo(place[y]); });
            for (int i = 0; i < l.Count; i++) l[i].Order = i; return l;
        }
        /// <summary>The step that stands for the big change of the tree, if the build has one.</summary>
        public static Step BigChange(Build b, List<Step> steps) { if (b.Respec != null) foreach (Step s in steps) if (s.Kind == Kind.Change && s.Level == b.Respec.Level) return s; return null; }
        /// <summary>The order within a level.</summary>
        static int Rank(Step s)
        {
            switch (s.Kind) { case Kind.Change: return 0; case Kind.Point: case Kind.Refund: return s.Take != null && s.Take.Trial > 0 ? 6 : 1; case Kind.Gem: return 2; case Kind.Item: return 3; case Kind.Rune: return 4; case Kind.Quest: case Kind.Trial: return 5; }
            return s.Level == 1 ? -1 : 7;      // what he buys before he starts comes before he puts it on
        }
        static string Free(Dictionary<string, int> used, string id) { int n; used.TryGetValue(id, out n); used[id] = ++n; return n == 1 ? id : id + ":" + n; }

        // ---- the words ------------------------------------------------------------------------------------------------
        static Step Point(Take t, string cls)
        {
            Step s = new Step(); s.Take = t; s.After = t.After; s.Kind = t.Out ? Kind.Refund : Kind.Point; Game.Node n = NodeOf(t); bool pick = t.Pick.Length > 0;
            s.Do = (t.Out ? "Give back " : "Take ") + (n != null && n.Type == 6 || pick ? "an attribute point" + (pick ? ": " + t.Pick : "") : n != null && n.Type == 3 ? "the jewel socket" : NameOf(t, cls)) + (t.Set > 0 && !t.Out ? " for weapon set " + t.Set : "");
            s.Why = t.Why.Length > 0 ? Nice(t.Why) : t.Out ? "The point is needed elsewhere" : pick ? "+5 " + t.Pick : n == null ? "" : Stats(n.StatsFor(cls)); return s;
        }
        public static Game.Node NodeOf(Take t) { return Game.NodeOf(t.Node) ?? Game.NodeOf(t.Id); }
        /// <summary>The short name of a point: "Primal Instinct", "Strength", "Jewel Socket".</summary>
        public static string NameOf(Take t, string cls) { if (t.Pick.Length > 0) return t.Pick; Game.Node n = NodeOf(t); return n == null ? t.Id : Nice(n.NameFor(cls)); }

        static Step Gem(GemPlan g, List<GemPlan> all)
        {
            Step s = new Step(); s.Gem = g; s.After = g.After; s.Kind = Kind.Gem; s.Level = g.Level; s.Do = (Before(g, all) ? "Change the supports of " : "Add ") + Nice(g.Name); s.Why = Nice(g.Why); s.Must = g.Must;
            bool had = Before(g, all); string first = Swap(g, all); if (!had) { Cut c = CutOf(g, all); if (c.Level > 0) first = c.Line + "."; } if (first.Length > 0) s.How.Add(first); if (g.Supports.Count > 0) s.How.Add("Supports: " + string.Join(", ", (had ? g.Supports.ConvertAll<string>(Nice) : g.Supports.ConvertAll<string>(Leveled)).ToArray())); if (g.Set > 0 && g.Note.IndexOf("weapon set", StringComparison.Ordinal) < 0) s.How.Add("Only in weapon set " + g.Set); if (g.Note.Length > 0) s.How.Add(Nice(g.Note)); return s;
        }
        /// <summary>The build had the same skill before, only with other supports.</summary>
        public static bool Before(GemPlan g, List<GemPlan> all) { foreach (GemPlan x in all) if (x != g && x.Name == g.Name && x.Level < g.Level) return true; return false; }

        /// <summary>What the build changes in a skill: "Out: Shock. In: Amplification, Soul Drain." Empty when the build didn't have it before.</summary>
        public static string Swap(GemPlan g, List<GemPlan> all)
        {
            GemPlan was = null; foreach (GemPlan x in all) if (x != g && x.Name == g.Name && x.Level < g.Level && (was == null || x.Level >= was.Level)) was = x; if (was == null) return ""; List<string> gone = new List<string>(was.Supports), new_ = new List<string>(); foreach (string x in g.Supports) if (!gone.Remove(x)) new_.Add(x); return Swap(gone, new_);
        }
        public static string Swap(List<string> out_, List<string> in_)
        {
            string gone = out_.Count > 0 ? "Out: " + Nice(string.Join(", ", out_.ToArray())) + "." : "", r = Join(gone, in_.ConvertAll<string>(Leveled)); return r.Length <= 100 ? r : Join(gone, in_);      // two lines in a pop-up
        }
        static string Join(string gone, List<string> come) { return gone + (gone.Length > 0 && come.Count > 0 ? " " : "") + (come.Count > 0 ? "In: " + Nice(string.Join(", ", come.ToArray())) + "." : ""); }
        /// <summary>The uncut gem that makes a skill of the build, with the lowest level that can. Level 0 when gear or class brings the skill.</summary>
        public static Cut CutOf(GemPlan g, List<GemPlan> all) { if (all.Exists(delegate(GemPlan x) { return x.Name == g.Name && (x.Note + " " + x.Why).Contains("Comes with "); })) return new Cut(); Game.GemInfo i = Game.Gem(g.Gem) ?? Game.Gem(g.Name); return Game.CutOf(i == null ? g.Name : i.Id); }
        /// <summary>A support with the level of the uncut support gem that makes it: "Magnified Area II (uncut 3)". "Ailith’s Chimes (buy it)": no uncut gem makes that one.</summary>
        public static string Leveled(string support) { Game.GemInfo g = Game.Support(support); return Nice(support) + (g == null ? "" : g.Tier > 0 ? " (uncut " + g.Tier + ")" : " (buy it)"); }

        static readonly Regex Tail = new Regex(@"^(.+), (\d.*)$");      // "a Heavy Bow, 170 average hit": the number gets a line of its own
        static Step Gear(Wear w, List<Wear> all)
        {
            Step s = new Step(); s.Wear = w; s.After = w.After; s.Kind = w.RuneOnly ? Kind.Rune : Kind.Item; s.Level = Math.Max(w.Level, w.NeedLevel); s.Must = w.Must; string slot = w.Slot, name = Nice(w.Name.Length > 0 ? w.Name : w.Base.Length > 0 ? w.Base : slot), a = Regex.Match(name, "^an? ").Value;
            foreach (string h in w.How) s.How.Add(Nice(h)); name = name.Substring(a.Length); if (name.StartsWith("Rare ")) name = "rare " + name.Substring(5); bool plural = slot == "Boots" || slot == "Gloves", jewel = slot.StartsWith("Jewel"), use = slot.EndsWith("flask") || slot.StartsWith("Charm") || slot.StartsWith("Coin");
            if (w.RuneOnly) s.Do = "Put " + Runes(w.Runes) + " into " + (a.Length > 0 || w.Name.Length == 0 || name.StartsWith("rare ") ? "your " + slot.ToLowerInvariant() : name);
            else
            {
                Match m = Tail.Match(name); if (m.Success) { name = m.Groups[1].Value; s.How.Insert(0, m.Groups[2].Value); } int more = 0; foreach (Wear x in all) { if (x == w) break; if (!x.RuneOnly && x.Name == w.Name && x.Level == w.Level && x.Name.Length > 0) more++; }
                if (more > 0) a = "a " + new string[] { "second", "third", "fourth", "fifth" }[Math.Min(more, 4) - 1] + " "; else if (a.Length == 0 && !w.Unique && !plural && !name.StartsWith("Prospero")) a = Regex.IsMatch(name, "^([AEIOaeio]|[Uu](?!ni))") ? "an " : "a ";
                s.Do = (jewel ? "Put " : use ? "Use " : "Wear ") + a + name + (jewel ? more > 0 ? " into a socket" : " into a jewel socket" : slot.EndsWith("set 2") ? " in weapon set 2" : "");
            }
            string need = Needs(w); s.Why = w.Why.Length > 0 ? Nice(w.Why) : need; string said = s.Why + " " + string.Join(" ", s.How.ToArray()); bool known = (w.Str == 0 || said.Contains(w.Str + " Strength")) && (w.Dex == 0 || said.Contains(w.Dex + " Dexterity")) && (w.Int == 0 || said.Contains(w.Int + " Intelligence"));
            if (!known) { s.How.RemoveAll(delegate(string h) { return Regex.IsMatch(h, @"^Needs \d+ (Strength|Dexterity|Intelligence)\.?$"); }); s.How.Insert(0, need); } return s;
        }
        /// <summary>"Needs 14 Strength and 11 Dexterity", or "".</summary>
        public static string Needs(Wear w)
        {
            List<string> p = new List<string>(); if (w.Str > 0) p.Add(w.Str + " Strength"); if (w.Dex > 0) p.Add(w.Dex + " Dexterity"); if (w.Int > 0) p.Add(w.Int + " Intelligence"); return p.Count == 0 ? "" : "Needs " + And(p);
        }
        /// <summary>"3 Greater Glacial Runes" when they are all the same, otherwise "3 runes".</summary>
        static string Runes(List<string> r)
        {
            if (r.Count == 0) return "runes"; foreach (string x in r) if (x != r[0]) return r.Count + " runes"; string n = Nice(r[0]); return r.Count > 1 ? r.Count + " " + n + (n.EndsWith("Rune") ? "s" : "") : (n.StartsWith("The ") || n.Split(' ')[0].EndsWith("’s") ? "" : "a ") + n;
        }
        public static string And(List<string> p) { if (p.Count < 2) return p.Count == 0 ? "" : p[0]; return string.Join(", ", p.ToArray(), 0, p.Count - 1) + " and " + p[p.Count - 1]; }
        public static string Nice(string s) { return s.Replace('\'', '’'); }

        /// <summary>The game's own words, a little shorter: "8% increased Attack Speed" becomes "8% attack speed". Only as many as fit into one line.</summary>
        static string Stats(string[] stats)
        {
            string r = ""; foreach (string x in stats) { string s = Stat(x); if (r.Length == 0) r = s; else if (r.Length + s.Length < 62) r += ", " + s; } if (r.Length <= 78) return r; int cut = r.LastIndexOf(' ', 74); return r.Substring(0, cut < 20 ? 74 : cut) + " …";
        }
        static readonly Regex More = new Regex(@"^(\d+(\.\d+)?%) increased "), Plus = new Regex(@"^(\+\d+%?) to "); static readonly string[] Keep = { "Strength", "Dexterity", "Intelligence", "Spirit", "Rage" };
        static string Stat(string s)
        {
            if (s.StartsWith("Grants Skill: ")) return "Gives you " + Nice(s.Substring(14)); s = Plus.Replace(More.Replace(s, "$1 "), "$1 "); string[] w = s.Split(' ');
            for (int i = 0; i < w.Length; i++) if (i > 0 && w[i].Length > 1 && char.IsUpper(w[i][0]) && Array.IndexOf(Keep, w[i].Trim(',', '.')) < 0) w[i] = char.ToLowerInvariant(w[i][0]) + w[i].Substring(1); return Nice(string.Join(" ", w));
        }
    }
}
