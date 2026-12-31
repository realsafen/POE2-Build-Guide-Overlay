using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>Says what an item is worth for this build and this character.</summary>
    static class ItemCheck
    {
        /// <summary>What time it is. Only the tests change it.</summary>
        public static Func<DateTime> Clock = delegate { return DateTime.Now; };
        /// <summary>guide holds build, character and level. Null when there is nothing to say: currency, maps.</summary>
        public static Verdict Judge(Item item, Guide guide) { return Judge(item, guide, null); }
        /// <summary>at: the slot of the inventory the mouse was over when he pressed Ctrl+C, so it is the thing he wears there. "": not over a worn one, null: nobody knows.</summary>
        /// <summary>A picture shows only which bases a thing can be, "Shortsword|Golden Blade". Those he can't wear yet are out.</summary>
        public static List<string> Bases(string names, int level) { List<string> l = new List<string>(names.Split('|')), can = l.FindAll(delegate(string x) { Game.BaseInfo b = Game.Base(x); return b == null || b.Level <= level; }); return can.Count > 0 ? can : l; }
        public static Verdict Judge(Item item, Guide guide, string at) { return item == null || guide == null ? null : new Judgement(item, guide, Clock(), at).Say(); }
    }

    sealed class Verdict
    {
        public string Word = "", Title = "", Slot = "", SaveFor = ""; public Tone Tone; public List<string> Why = new List<string>(); public List<VerdictRow> Rows = new List<VerdictRow>(); public Step Step; public bool WearIt; public int Level;       // Word: "Wear it", "Keep the old one", "Save it for level 30", "Not for this build" ... Why: at most 3 short lines
        public bool Unsure;                            // nobody knows what he wears in Slot, and it may well be this item: worth a question
        public bool Mine;                              // the very item he wears in Slot: its text is newer than the one we keep, so runes and sockets can be brought up to date
        public Kind Kind = Kind.Item; public string Against = ""; static int count;                // Against: the reason that says what it was compared with and how old that is
        /// <summary>Word on top, then the item with the first reason, then what decided it. Two lines at most: the App puts "Put it on?" below.</summary>
        public Popup AsPopup()
        {
            Popup p = new Popup(); p.Id = "item:" + ++count; p.Title = Word; p.Tone = Tone; p.Now = true; List<string> l = Why.FindAll(delegate(string s) { return s != Against; }); p.Lines.Add(new PopLine(Kind, Title, l.Count > 0 ? l[0] : Against, Step));
            if (l.Count > 1 || l.Count == 1 && Against.Length > 0) p.Lines.Add(new PopLine(Kind, l.Count > 1 ? l[1] : "", l.Count > 2 ? l[2] : Against, null)); return p;
        }
    }
    sealed class VerdictRow { public string Name = "", Has = "", Needs = ""; public State Fit; }     // Fit: Done = good enough, Now = too low

    /// <summary>One item, one answer.</summary>
    sealed partial class Judgement
    {
        /// <summary>A place on the character the item could go to: what the build wants there now, and what is worn there. Wish: the place of the build it stands for, another one when he put his rings the other way round. Ticked: he said that he wears this one, its rolls aren't known. Nothing worn, ticked or Empty: nobody knows.</summary>
        sealed class Seat { public string Place = "", Wish = ""; public List<Wear> Wants = new List<Wear>(); public Wear Want, RunePlan, Ticked; public Mark Mark; public Worn Source; public Item Worn; public bool Empty; public bool Dim { get { return Worn != null && Worn.NameOnly; } } }      // Wants: best one first. Want: the one to talk about, not one he skipped. Dim: known by name only, there is nothing to compare with
        sealed class Part { public string Name = ""; public double New, Old, Points; public bool Percent; }
        sealed class Balance { public double Sum; public List<Part> Parts = new List<Part>(); public string Danger = "", Missing = "", Must = ""; }      // Danger: a need that would break, Missing: of which attribute. Must: the worn one can't stay

        const double Margin = 8;                       // in points: 1 point is worth 1 life. Below it two items count as equal
        static readonly CultureInfo En = CultureInfo.InvariantCulture; static readonly string[] Attributes = { "Strength", "Dexterity", "Intelligence" };
        static readonly string[] Hands = { "Weapon", "Offhand", "Weapon set 2", "Offhand set 2" };
        readonly Item item; readonly Guide guide; readonly Build build; readonly Character me; readonly DateTime now; readonly string at; readonly int level, stage; readonly bool before, made; readonly Verdict v = new Verdict(); readonly List<Seat> seats = new List<Seat>();
        // stage: the level whose gear and gems count. Lower than his own (before) as long as the big change of the tree isn't made. made: the Guide doesn't know yet that it is
        public Judgement(Item item, Guide guide, DateTime now, string at = null)
        {
            this.item = item; this.at = at; this.guide = guide; build = guide.Build; me = guide.Me; this.now = now; level = Math.Max(1, me.Level); stage = Math.Max(1, guide.BuildLevel); if (stage < level && Changed()) { made = true; stage = level; } before = stage < level;
        }
        /// <summary>He wears a unique that only the new setup has: then the change is made, whatever the tree says.</summary>
        bool Changed()
        {
            int at = build.Respec == null ? 999 : build.Respec.Level; Worn g; foreach (Wear w in build.Gear) if (w.Unique && w.Level >= at && me.Gear.TryGetValue(w.Slot, out g) && Is(w, ItemText.Parse(g.Text)) && !build.Gear.Exists(delegate(Wear x) { return x.Level < at && x.Name == w.Name; })) return true; return false;
        }

        /// <summary>The answer. Its step is only set when the item would settle it.</summary>
        public Verdict Say() { Verdict r = Answer(); if (r != null && r.WearIt && r.Step != null && guide.StateOf(r.Step) == State.Done) r.Step = null; return r; }
        Verdict Answer()
        {
            v.Title = item.Title + (item.GemLevel > 0 ? ", level " + item.GemLevel : ""); v.Slot = item.Slot; if (me.Class.Length > 0 && !guide.Fits && (item.IsGem || item.Slot.Length > 0)) return Set("Another class", Tone.Info, "You play " + One(me.Class) + ", " + build.Name + " needs " + One(build.Class), "Pick another build in the settings"); if (item.IsGem) return Gem(); if (item.Rarity == "Currency") return Loose(); if (item.Slot.Length == 0) return Mentioned();
            foreach (string p in Places(item)) seats.Add(Sit(p, p)); Seat here = Here(); if (here != null) { own = here.Place; for (int i = 0; i < seats.Count; i++) seats[i] = Sit(seats[i].Place); if (item.Slot != "Weapon" && item.Slot != "Offhand") Match(); return Mine(seats.Find(delegate(Seat x) { return x.Place == own; })); }
            Settle(); if (!item.Identified) return Hidden(); return Gear();
        }
        /// <summary>Three reasons at most, and the one that says what it was compared with is never the one that is left out.</summary>
        Verdict Set(string word, Tone tone, params string[] why)
        {
            v.Word = word; v.Tone = tone; v.Why.Clear(); foreach (string s in why) if (!string.IsNullOrEmpty(s)) v.Why.Add(s); while (v.Why.Count > 3) { int i = v.Why.Count - 1; if (v.Why[i] == v.Against) i--; v.Why.RemoveAt(i); } if (!v.Why.Contains(v.Against)) v.Against = ""; return v;
        }

        /// <summary>"Save it for level 30", or for the big change when he has the level but not the new tree, or for now when something else has to be done first.</summary>
        Verdict Wait(int at, params string[] why) { bool change = before && at <= level && at > stage; v.Level = at; v.SaveFor = change ? "the big change" : at <= level ? "now" : "level " + at; return Set("Save it for " + (change ? "the change" : v.SaveFor), Tone.Info, why); }

        // ---- places ------------------------------------------------------------------------------------------------
        static string[] Places(Item i)
        {
            switch (i.Slot)
            {
                case "Weapon": return Item.TwoHands(i.Class) ? new string[] { "Weapon", "Weapon set 2" } : Hands; case "Offhand": return new string[] { "Offhand", "Offhand set 2" }; case "Ring 1": return new string[] { "Ring 1", "Ring 2", "Ring 3" };
                case "Charm 1": return new string[] { "Charm 1", "Charm 2", "Charm 3" }; case "Coin 1": return new string[] { "Coin 1", "Coin 2" }; case "Jewel 1": return new string[] { "Jewel 1", "Jewel 2", "Jewel 3", "Jewel 4", "Jewel 5", "Jewel 6" };
            }
            return new string[] { i.Slot };
        }
        /// <summary>Rings, charms, jewels and coins fit in any of their places, and he put them where he liked. So each wish goes to the place that has it already.</summary>
        void Settle()
        {
            if (seats.Count < 2 || item.Slot == "Weapon" || item.Slot == "Offhand") return; Match();
            // the places that are still open are all the same too: the wish this item comes closest to goes where the weakest one is
            Seat wish = null, none = new Seat(); none.Place = "none"; none.Empty = true; double most = 0, gain = 0, bare = Weigh(none, null).Sum; List<Seat> open = seats.FindAll(Vacant);
            foreach (Seat x in open) { double d = x.Want == null ? -1000 : Weigh(none, x.Want).Sum - bare + (Fits(x, item) ? 1000 : 0); if (wish == null || d > most + 0.01) { wish = x; most = d; } }
            foreach (Seat x in open) { double d = Weigh(x, wish.Want).Sum + (x.Empty ? 1 : 0); if (aim == null || d > gain + 0.01 || x == wish && d > gain - 0.01) { aim = x; gain = d; } }      // as good: its own place
            if (wish != aim) { int to = seats.IndexOf(aim); Swap(seats.IndexOf(wish), to); aim = seats[to]; }
        }
        void Match()
        {
            for (int i = 0; i < seats.Count; i++)
            {
                if (Fits(seats[i], seats[i].Worn)) continue; int j = seats.FindIndex(delegate(Seat x) { return Fits(seats[i], x.Worn) && !Fits(x, x.Worn); }); if (j >= 0) { Swap(i, j); i = -1; }      // one more is right now, so this comes to an end
            }
        }
        Seat aim;                                      // the best place for one more ring, charm or jewel. Null when all have what they need
        /// <summary>What is worn there is known, and it isn't what the build wants there.</summary>
        bool Vacant(Seat s) { return !Fills(s) && !s.Dim && (s.Worn != null || s.Empty && s.Want != null); }
        void Swap(int i, int j) { Seat a = seats[i], b = seats[j]; seats[i] = Sit(a.Place, b.Wish); seats[j] = Sit(b.Place, a.Wish); }
        Seat Sit(string place) { return Sit(place, place); }
        /// <summary>place: where it is on the character. wish: the place in the build.</summary>
        Seat Sit(string place, string wish)
        {
            Seat s = new Seat(); s.Place = place; s.Wish = wish; Wear w = At(wish);
            if (w != null)
            {
                Wear m = Main(w); s.Wants.Add(m); foreach (Wear x in build.Gear) if (x.Slot == wish && x != m && !x.RuneOnly && Open(x) && (x.Until > 0 || x.Level == m.Level)) s.Wants.Add(x);      // Foxshade next to The Wanderer: an older entry counts until its last level
                s.Wants.Sort(delegate(Wear x, Wear y) { return y.Level != x.Level ? y.Level.CompareTo(x.Level) : build.Gear.IndexOf(x).CompareTo(build.Gear.IndexOf(y)); }); s.Want = m = s.Wants.Find(delegate(Wear x) { Step t = StepOf(x); return t == null || guide.StateOf(t) != State.Skipped; }) ?? m;
                foreach (Wear x in build.Gear) if (x.Slot == wish && x.Runes.Count > 0 && Open(x) && (x == m || x.RuneOnly && x.Level >= m.Level)) s.RunePlan = x;
            }
            Worn have; DateTime looked; if (me.Gear.TryGetValue(place, out have))
            {
                s.Source = have.From != Sources.Screen || !me.LookedAt.TryGetValue(place, out looked) || looked < have.At ? have : new Worn { Slot = place, Text = have.Text, From = have.From, At = looked }; s.Worn = ItemText.Parse(have.Text); s.Empty = have.Text.Length == 0; if (s.Dim && s.Worn.Class.Length == 0) foreach (Wear x in build.Gear) if (Is(x, s.Worn) && Game.Base(x.Base) != null) s.Worn.Class = Game.Base(x.Base).Class;      // sword or staff: that much the build knows
            }
            else if (me.LookedAt.TryGetValue(place, out looked) && looked >= me.PobAt)
            {
                string b; if (me.Bases.TryGetValue(place, out b)) s.Worn = Unread(b); if (s.Worn != null || me.Empty.Contains(place)) { s.Empty = s.Worn == null; s.Source = new Worn { Slot = place, From = Sources.Screen, At = looked }; }
            }
            if (place == own) { if (!Same(s.Worn, item)) s.Source = null; s.Worn = item; s.Empty = false; return s; }
            foreach (Wear x in s.Wants) { Step t = StepOf(x); Mark m; if (Is(x, s.Worn) || !Named(x) && s.Worn != null && Good(x, s.Worn) || t == null || !me.Marks.TryGetValue(t.Id, out m) || m.Skipped || m.From != Sources.You && m.From != Sources.Copy || s.Source != null && m.At <= s.Source.At || me.LookedAt.TryGetValue(place, out looked) && m.At <= looked) continue; s.Ticked = x; s.Mark = m; s.Worn = null; s.Source = null; s.Empty = false; return s; }      // his own word, and newer than what was imported
            int known = 0; foreach (Worn x in me.Gear.Values) if (x.From == Sources.Pob) known++; if (s.Source == null) s.Empty = known >= 3; return s;       // the character was imported, but nothing was in this place
        }
        string own = "";                               // the place he wears this very item in, when the mouse has told it
        /// <summary>The place under the mouse. A weapon place shows the set in use, and nobody knows which one that is: there the thing itself tells it. The shadow of a two-hander stands for its other hand.</summary>
        Seat Here()
        {
            if (string.IsNullOrEmpty(at)) return null; string p = Item.TwoHands(item.Class) ? at.Replace("Offhand", "Weapon") : at, q = p.EndsWith(" set 2", StringComparison.Ordinal) ? p.Substring(0, p.Length - 6) : p + " set 2"; Seat a = seats.Find(delegate(Seat x) { return x.Place == p; }), b = seats.Find(delegate(Seat x) { return x.Place == q; }); return a != null && b != null && !Mostly(a) && Mostly(b) ? b : a;
        }
        /// <summary>As far as anybody knows, this very item is there.</summary>
        bool Mostly(Seat s) { return Same(s.Worn, item) || Could(s, item) || s.Dim && item.Name.Length > 0 && s.Worn.Rarity == item.Rarity && Plain(s.Worn.Name) == Plain(item.Name); }
        /// <summary>A thing that is no unique, of which only a picture is known. Without rarity and name, Raw has all bases it can be, "" when nobody can name it at all.</summary>
        Item Unread(string bases)
        {
            Item i = new Item(); i.NameOnly = true; List<string> l = ItemCheck.Bases(bases, level); if (l.Count == 1) i.Base = l[0]; Game.BaseInfo any = Game.Base(l[0]); if (any != null) i.Class = any.Class; i.Raw = string.Join("|", l.ToArray()); return i;
        }
        /// <summary>He wears something of this kind there, and nobody has read it yet: most likely it is this very item.</summary>
        static bool Could(Seat s, Item i) { return s.Dim && s.Worn.Rarity.Length == 0 && (s.Worn.Raw.Length == 0 || i.Rarity != "Unique" && i.Base.Length > 0 && Array.IndexOf(s.Worn.Raw.Split('|'), i.Base.Replace("Runemastered ", "").Replace("Runeforged ", "")) >= 0); }
        /// <summary>What the build wants there now.</summary>
        Wear At(string place)
        {
            if (!made) return guide.WearNow(place); Wear best = null; foreach (Wear x in build.Gear) if (x.Slot == place && !x.RuneOnly && Open(x) && (best == null || x.Level >= best.Level)) best = x; return best;
        }
        /// <summary>It counts now: its time has come and isn't over, and what has to be done before is done.</summary>
        bool Open(Wear w) { return made ? w.Level <= stage && (w.Until == 0 || w.Until >= stage) : guide.Counts(StepOf(w)); }
        /// <summary>The build wants it later: at another level, or when something else is done.</summary>
        bool Later(Wear w) { return w.Level > stage || !Open(w) && (w.Until == 0 || w.Until >= stage); }
        /// <summary>"Put them on when you have Way of the Stonefist". Empty when its level is all that is missing.</summary>
        string Until(Step s, string put) { Step f = made ? null : guide.WaitsFor(s); return f == null ? "" : After(f, put); }
        string After(Step f, string put) { return f.Take != null ? put + " when you have " + Plan.NameOf(f.Take, build.Class) : "First: " + f.Do; }
        static bool Pair(Wear w) { return Pair(w.Slot); }
        static bool Pair(string slot) { return slot == "Gloves" || slot == "Boots"; }
        /// <summary>For an entry that only changes runes: the entry with the item itself.</summary>
        Wear Main(Wear w) { if (!w.RuneOnly) return w; Wear best = null; foreach (Wear x in build.Gear) if (x.Slot == w.Slot && !x.RuneOnly && x.Level <= w.Level && (best == null || x.Level >= best.Level)) best = x; return best ?? w; }

        // ---- is it the one? ------------------------------------------------------------------------------------------
        static string Plain(string s) { return Regex.Replace(s.Replace('’', '\'').Trim().ToLowerInvariant(), @"^\d+ x? ?", ""); }
        static bool Called(string wish, string name) { string n = Plain(name); if (n.Length == 0) return false; if (Plain(wish) == n) return true; foreach (string x in wish.Split(new string[] { " or ", " + ", ", " }, StringSplitOptions.None)) if (Plain(x) == n) return true; return false; }
        /// <summary>The build names the item (a unique) or its base (a Stone Charm). Otherwise only the stats count.</summary>
        static bool Named(Wear w) { return w.Unique || w.Base.Length > 0 && !Musts(w) && !w.Loose; }
        static bool Musts(Wear w) { foreach (Stat s in w.Stats) if (s.Must) return true; return false; }
        static bool Is(Wear w, Item i) { return i != null && (w.Unique ? i.Rarity == "Unique" && Called(w.Name, i.Name) : Named(w) && i.Rarity != "Unique" && Called(w.Base, i.Base)); }
        static bool Any(List<Wear> l, Item i) { foreach (Wear w in l) if (Named(w) && Is(w, i) && Missing(w, i) == null) return true; return false; }
        /// <summary>A line the build needs that this copy doesn't have, only for uniques with random lines. Null when it is a right one, or known by name only.</summary>
        static Stat Missing(Wear w, Item i) { return w.Unique && !i.NameOnly ? w.Stats.Find(delegate(Stat x) { return x.Sure && x.Must && i.Value(x.Text) <= 0; }) : null; }
        /// <summary>The very same item, as far as the lines tell. Runes and enchants may have changed since.</summary>
        static bool Same(Item a, Item b)
        {
            if (a == null || a.Rarity != b.Rarity || a.ItemLevel != b.ItemLevel) return false; if ((a.Now == null) != (b.Now == null)) return a.Slot == b.Slot && a.Name.Length > 0 && Bare(a) == Bare(b);      // gloves of a Monk have another base and other lines while he wears them, but they keep their name
            if (Plain(a.Name) != Plain(b.Name) || a.Base != b.Base) return false; Dictionary<string, double> d = new Dictionary<string, double>();
            foreach (Mod m in a.Mods) if (Own(m)) Count(d, m, 1); foreach (Mod m in b.Mods) if (Own(m)) Count(d, m, -1); foreach (double x in d.Values) if (Math.Abs(x) > 0.6) return false; return true;
        }
        static string Bare(Item i) { return Plain(i.Rarity == "Magic" ? i.Name.Replace(i.Base, "") : i.Name); }
        static bool Own(Mod m) { return m.Own && m.Numbers.Count > 0; }
        static void Count(Dictionary<string, double> d, Mod m, int sign) { double x = 0; for (int i = 0; i < m.Numbers.Count; i++) { d.TryGetValue(m.Key + i, out x); d[m.Key + i] = x + sign * m.Numbers[i]; } }

        // ---- things to wear --------------------------------------------------------------------------------------------
        Verdict Gear()
        {
            if (item.Now != null && Fists.Fits(guide)) return Mine(seats[0]); bool flask = item.Slot == "Life flask" || item.Slot == "Mana flask"; foreach (Seat x in seats) if (Same(x.Worn, item) && (item.Rarity != "Normal" || Any(x.Wants, item))) return Mine(x);
            Seat s = null; Wear w = null; double low = 0; foreach (Seat x in seats) foreach (Wear e in x.Wants) if (Named(e) && Is(e, item) && !(flask && !e.Unique)) { double r = x.Ticked == e ? 1 : Is(e, x.Worn) ? x.Dim ? 1 : 1 + Score(e, x.Worn) : 0; if (s == null || r < low || r == low && x == aim) { s = x; w = e; low = r; } break; }     // the place that lacks it, or holds the weaker one
            if (s != null) return s.Ticked == w || s.Dim && Is(w, s.Worn) && Allowed ? Mine(s) : Now(s, w); foreach (Seat x in seats) if (x.Dim && Allowed && x.Worn.Rarity == item.Rarity && item.Name.Length > 0 && Plain(x.Worn.Name) == Plain(item.Name)) return Mine(x); w = Coming(true); if (w != null && !(flask && !w.Unique)) { List<Seat> has = seats.FindAll(delegate(Seat x) { return Is(w, x.Worn) && !x.Dim; }); return w.Unique && has.Count > 0 && has.Count >= build.Gear.FindAll(delegate(Wear x) { return x.Level == w.Level && Is(x, item); }).Count ? Now(has[0], w) : Save(w); } if (flask) return Flask(seats[0]);
            foreach (Wear x in build.Gear) if (Named(x) && !Later(x) && Array.IndexOf(Places(item), x.Slot) >= 0 && Is(x, item)) return Past(x); return Other();
        }
        /// <summary>The first later entry this item is for. named: by name or base, otherwise by having all the stats.</summary>
        Wear Coming(bool named)
        {
            Wear best = null; string[] p = Places(item); foreach (Wear x in build.Gear)
            {
                if (Array.IndexOf(p, x.Slot) < 0 || x.RuneOnly || best != null && x.Level >= best.Level || !Later(x) || seats.Exists(delegate(Seat s) { return s.Wants.Contains(x); })) continue;
                if (named) { if (Named(x) && Is(x, item)) best = x; } else if (!Named(x) && Musts(x) && item.Rarity != "Unique" && Good(x, item) && (item.Slot != "Weapon" && item.Slot != "Offhand" || Game.Base(x.Base) != null && Family(Game.Base(x.Base).Class) == Family(item.Class))) best = x;
            }
            return best;
        }

        /// <summary>The item he already wears. Known by name only until now: most likely it is that one, and the App keeps the new text. "Fists of Stone" are always his own, whatever is known.</summary>
        Verdict Mine(Seat s)
        {
            v.Slot = s.Place; v.Mine = true; Wear w = s.Want, later = Coming(item.Rarity == "Unique"); string rune = RuneTip(s), again = own.Length == 0 && item.Now == null && (s.Dim || s.Ticked != null) ? "Is it a second one? Then press Ctrl+C on yours too" : "", seen = item.Now == null || Same(s.Worn, item) ? Seen(s) : "I didn’t know this pair until now"; if (w != null) { v.Level = w.Level; Rows(w, item); }
            if (w != null && (Named(w) ? Any(s.Wants, item) : Good(w, item))) { v.Step = StepOf(w); string low = Low(w, item), first = low.Length > 0 ? low : rune.Length > 0 ? rune : "It is what the build wants now", next = low.Length > 0 && rune.Length > 0 ? rune : again; return Set("You wear this already", Tone.Good, first, next, seen); }
            if (later != null && Low(later, item).Length == 0) return Set("You wear this already", Tone.Good, "Keep it: the build wants it " + When(later), again, seen); if (w == null) return Set("You wear this already", Tone.Good, "The build wants nothing special here yet", again, seen);
            return Set("Fine for now", Tone.Info, Named(w) && Is(w, item) ? Lacks(Missing(w, item)) : "The build wants " + Nice(w) + " here", again.Length > 0 ? again : seen.Length == 0 && !Named(w) ? Low(w, item) : Lookout(w), seen.Length > 0 || Named(w) ? seen : Lookout(w));
        }

        /// <summary>The build wants exactly this one now.</summary>
        Verdict Now(Seat s, Wear w)
        {
            v.Slot = s.Place; v.Level = w.Level; v.Step = StepOf(w); Rows(w, item); string low = Low(w, item), rune = RuneTip(s); if (Heavy(w) || Poor(w) || Blocked(w)) return v;
            if (s.Ticked != null && s.Wants.IndexOf(s.Ticked) < s.Wants.IndexOf(w)) return Set("Keep the old one", Tone.Bad, Nice(s.Ticked) + " is the better one for this build", Against(s));
            if (Is(w, s.Worn) && !s.Dim)
            {
                double a = Score(w, item), b = Score(w, s.Worn); bool plain = !Musts(w) && s.Worn.Rarity == "Normal" && item.Rarity != "Normal"; if (item.Sockets > s.Worn.Sockets && a >= b - 0.05) a += 0.2;
                if (a < b - 0.02 && !plain && s.Source.From == Sources.Copy && (now - s.Source.At).TotalMinutes < 10) return Set("The other one is better", Tone.Bad, RollLine(w, s.Worn).Replace("yours", "the other"), "", Against(s));      // both copied one after the other: perhaps this is the one he wears
                if (a <= b + 0.02 && !plain) return Set("Keep the old one", Tone.Bad, w.Stats.Count > 0 ? "Your " + (w.Unique ? Nice(w) : w.Base) + " is as good or better" : "You already wear " + (w.Unique ? Nice(w) : One(w.Base)), RollLine(w, s.Worn), Against(s));
                v.WearIt = true; return Set("Wear it", Tone.Good, plain ? "The same one with extra bonuses" : item.Sockets > s.Worn.Sockets ? "It has more sockets than yours" : "Better rolls than yours", RollLine(w, s.Worn), Against(s));
            }
            if (Free(w) && s.Worn != null && !s.Dim) { Balance b = Weigh(s, null); if (b.Sum < -3 * Margin) { v.Step = null; return Set("Keep the old one", Tone.Bad, Differences(b, false), "The build is fine with any good one here", Against(s)); } }
            int mine = s.Wants.FindIndex(delegate(Wear x) { return Is(x, s.Worn); }); if (mine >= 0 && mine < s.Wants.IndexOf(w)) return Set("Keep the old one", Tone.Bad, Nice(s.Wants[mine]) + " is the better one for this build", Against(s));
            if (s.Worn != null && !s.Dim) { Balance b = Weigh(s, null); if (b.Danger.Length > 0) return Set("Not yet", Tone.Info, b.Danger, "Take " + b.Missing + " at your next attribute point", Against(s)); }
            string price = Money(w); if (price.StartsWith("Too", StringComparison.Ordinal)) return Set("Too expensive", Tone.Bad, "It asks " + item.Price + ", the build pays " + w.Price, low.Length > 0 ? low : "Apart from that it is the right one", Against(s)); v.WearIt = true;
            if (low.Length > 0) return Set("Wear it for now", Tone.Good, low, price.Length > 0 ? price : rune.Length > 0 ? rune : "A better roll can come later", Against(s));
            if (seats.Exists(delegate(Seat x) { return x != s && x.Dim && Is(w, x.Worn); })) return Set("Wear it", Tone.Good, w.Why, "Only if it is your second one: you wear one already", Against(s));
            return Set("Wear it", Tone.Good, w.Why.Length > 0 ? w.Why : "The build wants it from level " + w.Level, price.Length > 0 ? price : Keep(s).Length > 0 ? Keep(s) : rune.Length > 0 ? rune : RollLine(w, null), Against(s));
        }

        /// <summary>The build wants it later. When nothing is planned for the place until then, it can go on now.</summary>
        Verdict Save(Wear w)
        {
            Seat s = seats.Find(delegate(Seat x) { return x.Wish == w.Slot; }); int at = Math.Max(w.Level, item.NeedLevel); v.Slot = s == null ? w.Slot : s.Place; v.Level = at; v.Step = StepOf(w); Rows(w, item); string low = Low(w, item), price = Money(w), from = "The build wears it from level " + w.Level; if (Heavy(w) || Poor(w)) return v;
            bool wait = before && w.Level <= level && w.Level > stage, room = s != null && s.Wants.Count == 0 && !wait && (Always(s.Place) || s.Worn != null) && !(w.Slot.StartsWith("Offhand", StringComparison.Ordinal) && HoldsTwoHander(w.Slot));
            if (room && Allowed && low.Length == 0 && (s.Empty || s.Worn != null && !s.Dim && Weigh(s, null).Sum > Margin)) { v.WearIt = true; return Set("Wear it", Tone.Good, "The build wants it from level " + w.Level + ", but it helps now", "", Against(s)); }
            if (low.Length > 0 && Score(w, item, true) < 0.9) { v.Step = null; return Set("Look for a better one", Tone.Bad, low, wait ? "You need it for the big change" : from); }
            string first = Until(StepOf(w), Pair(w) ? "Put them on" : "Put it on"); if (first.Length > 0) return Wait(at, first, low.Length > 0 ? low : w.Why, Needs(w)); return wait ? Wait(at, "Wear it when you change your tree, not before", low.Length > 0 ? low : price.Length > 0 ? price : w.Why, Needs(w)) : Wait(at, w.Why.Length > 0 ? w.Why : from, low.Length > 0 ? low : price, Needs(w));
        }

        /// <summary>The same unique on a bigger base ("Runemastered") can need a much higher level: then it comes too late for this build.</summary>
        bool Heavy(Wear w)
        {
            int at = Math.Max(w.Level, w.NeedLevel); if (!w.Unique || item.NeedLevel <= Math.Max(level, at + 5)) return false; v.SaveFor = "";
            Set("Look for another one", Tone.Bad, "This one needs level " + item.NeedLevel + (w.NeedLevel > 0 ? ", the normal one " + w.NeedLevel : ""), w.Base.Length > 0 && item.Base != w.Base ? "Look for the base “" + w.Base + "”" : ""); return true;
        }
        static string Lacks(Stat s) { return "It lacks “" + s.Text.Replace("#", Number(s.Min)) + "”"; }
        /// <summary>No good roll of the other lines makes up for that one.</summary>
        bool Poor(Wear w) { Stat s = Missing(w, item); if (s == null) return false; v.Step = null; Set("Look for another one", Tone.Bad, Lacks(s), "Not every " + Nice(w) + " has this line"); return true; }

        /// <summary>The build is done with it.</summary>
        Verdict Past(Wear w)
        {
            Seat s = aim != null && aim.Want != null ? aim : seats.Find(delegate(Seat x) { return x.Wish == w.Slot; }); v.Slot = s == null ? w.Slot : s.Place; Wear next = s == null ? null : s.Want; if (next == null) return w.Until > 0 ? Set("No longer needed", Tone.Bad, "The build wore it until level " + w.Until, "Check its price before you sell it") : Other(); string from = "The build wears " + Nice(next) + " from level " + next.Level;
            if (s.Dim && !Fills(s))      // no rolls to compare: the order of the build decides
            {
                int his = 0; foreach (Wear x in build.Gear) if (x.Slot == s.Wish && x.Level <= stage && Named(x) && Is(x, s.Worn)) his = Math.Max(his, x.Level); if (his == 0) return Set("Only for now", Tone.Info, from, Unknown(s));
                if (his < w.Level) { if (Blocked(null)) return v; v.WearIt = true; return Set("Wear it for now", Tone.Good, "In the build it comes after " + s.Worn.Title, "Until you have " + Nice(next), Against(s)); }
            }
            else if (s.Worn != null && !Fills(s) || s.Empty) { Balance b = Weigh(s, null); if (s.Empty || b.Sum > Margin && b.Danger.Length == 0) { if (Blocked(null)) return v; v.WearIt = true; return Set("Wear it for now", Tone.Good, "Until you have " + Nice(next), Differences(b, true), Against(s)); } }
            bool unknown = s.Worn == null && s.Ticked == null; v.Unsure = unknown && Allowed; return unknown ? Set("Only for now", Tone.Info, from, "Keep this one until you have it", Against(s)) : Set("No longer needed", Tone.Bad, from, Against(s));
        }
        /// <summary>The build says so itself: "Any other helmet works too". Then a clearly better one may take its place.</summary>
        static bool Free(Wear w) { return w.How.Exists(delegate(string s) { return s.StartsWith("Any other", StringComparison.Ordinal); }); }
        /// <summary>What is worn there is what the build wants there.</summary>
        bool Fills(Seat s) { return s.Ticked != null || Fits(s, s.Worn); }
        /// <summary>This item is what the build wants in that place.</summary>
        bool Fits(Seat s, Item i) { return i != null && s.Want != null && (Any(s.Wants, i) || !Named(s.Want) && Good(s.Want, i)); }

        /// <summary>Any other item: worth something only against what is worn, and never in place of an item the build needs.</summary>
        Verdict Other()
        {
            string wrong = Wrong(), sell = item.Rarity == "Unique" ? "Check its price before you sell it" : ""; Wear later = Coming(false); if (wrong.Length > 0) { if (later != null) return Save(later); Wear soon = Kindred(); return Set("Not for this build", Tone.Bad, wrong, soon != null ? Low(soon, item) : "", sell); }
            if (item.NeedLevel > level + 5 && later == null) { Seat poor = seats.Find(delegate(Seat x) { return x.Want != null && !Named(x.Want) && !Good(x.Want, item); }); return TooHigh(poor != null ? Low(poor.Want, item) : "The build doesn’t ask for it later either", sell); } Seat best = null, locked = null, blind = null; Balance b = null; int fits = -1;
            foreach (Seat s in seats)
            {
                if (s.Wants.Count == 0 && s.Worn == null && !Always(s.Place) || s.Place.StartsWith("Offhand", StringComparison.Ordinal) && item.Class != "Quiver" && HoldsTwoHander(s.Place) || s.Place.EndsWith("set 2", StringComparison.Ordinal) && (s.Want == null || Named(s.Want) && !Fills(s))) continue;      // the second weapon set is only there for the item the build names
                if (Fills(s) && (Named(s.Want) ? !Free(s.Want) || s.Worn == null || !s.Dim && Weigh(s, null).Sum < 3 * Margin : !Good(s.Want, item))) { if (locked == null || Named(locked.Want)) locked = s; continue; } if (s.Worn == null && !s.Empty || Hazy(s) != null) { int fit = (s.Want == null ? 1 : Named(s.Want) ? 0 : !Good(s.Want, item) ? 2 : s.Ticked != null ? 3 : 4) + (Could(s, item) ? 5 : 0); if (fit > fits) { blind = s; fits = fit; } continue; }
                Balance x = Weigh(s, s.Want); if (s.Want != null && !Named(s.Want) && !Fills(s)) { if (Good(s.Want, item)) x.Sum = Math.Max(x.Sum, 0) + 100; else if (Share(s.Want, s.Worn) > Share(s.Want, item) + 0.5) x.Sum = Math.Min(x.Sum, -Margin); }      // it has everything the build asks for, the worn one hasn't. Or the worn one is much closer to it: nothing else makes up for that
                if (b == null || x.Sum > b.Sum + (s == aim ? -0.01 : 0.01)) { best = s; b = x; }
            }
            Wear w = best == null ? null : best.Want; string wants = w == null || Fills(best) ? "" : Named(w) ? "The build wants " + Nice(w) + " here" : Low(w, item); if (item.NeedLevel > level && later != null && later.Level <= item.NeedLevel + 5) return Save(later);
            if (b != null && b.Sum > Margin && b.Danger.Length == 0)
            {
                v.Slot = best.Place; Rows(b, w); if (w != null) v.Level = w.Level; if (w != null && !Named(w) && Good(w, item)) v.Step = StepOf(w); if (Blocked(null, Differences(b, true))) return v;
                string keep = Keep(best); bool less = w != null && !Named(w) && best.Worn != null && w.Stats.Exists(delegate(Stat x) { return x.Must && item.Value(x.Text) < best.Worn.Value(x.Text); });      // less of what the build asks for: he should know
                v.WearIt = true; return Set(wants.Length > 0 ? "Wear it for now" : "Wear it", Tone.Good, b.Must.Length > 0 ? b.Must : Differences(b, true), keep.Length > 0 ? keep : wants.Length > 0 && !less ? wants : Differences(b, false), Against(best));
            }
            if (fits > 3 && item.NeedLevel <= level) return Blind(blind); if (later != null) return Save(later);
            if (b == null && blind != null) return item.NeedLevel > level ? TooHigh(blind.Want == null || Named(blind.Want) || Good(blind.Want, item) ? "" : Low(blind.Want, item), Unknown(blind)) : Blind(blind);
            if (b == null && locked != null) { v.Slot = locked.Place; v.Level = locked.Want.Level; if (Named(locked.Want)) return Set("Keep the old one", Tone.Bad, "The build needs " + Nice(locked.Want) + " here", Against(locked)); Rows(locked.Want, item); return Set("Keep the old one", Tone.Bad, Low(locked.Want, item), "Yours has all the build asks for here", Against(locked)); }
            if (b == null) return Set("Not for this build", Tone.Bad, "The build has no place for it now", sell); v.Slot = best.Place; Rows(b, w); if (w != null) v.Level = w.Level;
            if (b.Danger.Length > 0 && b.Sum > Margin) return Set("Keep the old one", Tone.Bad, b.Danger, wants, Against(best));
            return Set("Keep the old one", Tone.Bad, b.Sum > -Margin ? "Both are about the same" : Differences(b, false), wants.Length > 0 ? wants : Differences(b, true), Against(best));
        }
        /// <summary>He takes something off that the build wants again later, or not until then.</summary>
        string Keep(Seat s)
        {
            string[] p = Places(item); if (s.Worn != null) foreach (Wear x in build.Gear) if (Array.IndexOf(p, x.Slot) >= 0 && !x.RuneOnly && !s.Wants.Contains(x) && Later(x) && (Named(x) ? x.Unique && Is(x, s.Worn) && !Is(x, item) : Musts(x) && Good(x, s.Worn) && !Good(x, item))) return "Don’t sell the old one: the build wants it " + When(x); return "";
        }
        string When(Wear w) { return Math.Max(w.Level, w.NeedLevel) > level ? "from level " + w.Level : before && w.Level > stage ? "after the big change" : "soon"; }
        /// <summary>The build changes to this kind of weapon later on.</summary>
        Wear Kindred() { Wear best = null; foreach (Wear x in build.Gear) if (Array.IndexOf(Places(item), x.Slot) >= 0 && !x.RuneOnly && !Named(x) && Later(x) && Game.Base(x.Base) != null && Family(Game.Base(x.Base).Class) == Family(item.Class) && (best == null || x.Level < best.Level)) best = x; return best; }
        Verdict TooHigh(string more, string last) { v.Level = item.NeedLevel; return Set("You need level " + item.NeedLevel, Tone.Info, "You are level " + level, more, last); }
        /// <summary>The worn item of which only the name is known, so that nothing can be compared. For a two-hander also the one in the other hand.</summary>
        Item Hazy(Seat s)
        {
            if (s.Dim) return s.Worn; if (!Item.TwoHands(item.Class) || !s.Place.StartsWith("Weapon", StringComparison.Ordinal) || s.Worn != null && Item.TwoHands(s.Worn.Class)) return null; Seat o = Sit(s.Place == "Weapon" ? "Offhand" : "Offhand set 2"); return o.Dim ? o.Worn : null;
        }
        string Unknown(Seat s) { Item i = Hazy(s); return v.Against = i != null ? "I don’t know the rolls of your " + (i.Title.Length > 0 ? i.Title : Noun(s.Place, i)) + ". Press Ctrl+C on " + (i.Title.Length == 0 && Pair(s.Place) ? "them" : "it") : "I don’t know your " + Noun(s.Place, null) + ". Import your character once"; }
        bool Allowed { get { return item.NeedLevel <= level && (item.Lacks.Count == 0 || Fisted && !item.Lacks.Contains("Level")); } }
        /// <summary>Gloves for a Monk with Way of the Stonefist: they ask for no attributes and turn into something else.</summary>
        bool Fisted { get { return item.Slot == "Gloves" && Fists.Has(guide, me.Gear.ContainsKey("Gloves") ? ItemText.Parse(me.Gear["Gloves"].Text) : null); } }
        /// <summary>Nobody knows what is worn there, or only its name. Say so, and say only what the item itself shows.</summary>
        Verdict Blind(Seat s)
        {
            v.Slot = s.Place; v.Unsure = Allowed && (s.Worn == null && !s.Empty && (s.Ticked == null || !Named(s.Ticked)) || Could(s, item)); Wear w = s.Want; string who = s.Ticked != null ? Against(s) : Unknown(s); if (w == null) return Set("Can’t compare yet", Tone.Info, "The build wants nothing special here yet", Best(), who); v.Level = w.Level;
            if (Named(w)) return Blocked(null) ? v : Fills(s) ? Set("Can’t compare yet", Tone.Info, Best(), "The build is fine with any good one here", who) : Set("Only for now", Tone.Info, "The build wants " + Nice(w) + " here", Lookout(w), who);
            Rows(w, item); if (!Good(w, item)) return Set("Can’t compare yet", Tone.Info, Low(w, item), Best(), who); if (s.Ticked != null) return Set("Can’t compare yet", Tone.Info, "It has all the build asks for, like yours", "Press Ctrl+C on yours too, then I see both", who); v.Step = StepOf(w); if (Blocked(w)) return v; v.WearIt = true; return Set("Wear it", Tone.Good, "It has all the build asks for here", RollLine(w, null), who);
        }
        Verdict Hidden()
        {
            string could = ""; if (item.Rarity == "Unique") foreach (Wear w in build.Gear) if (w.Unique && w.Base.Length > 0 && Array.IndexOf(Places(item), w.Slot) >= 0 && Called(w.Base, item.Base.Replace("Runemastered ", "").Replace("Runeforged ", ""))) { could = "It could be " + Nice(w) + ", the build wants that from level " + w.Level; v.Step = StepOf(w); break; }
            string wrong = could.Length > 0 ? "" : Wrong(); if (wrong.Length > 0) return Set("Not for this build", Tone.Bad, wrong, item.Rarity == "Unique" ? "Check its price before you sell it" : "");
            return Set("Identify it first", Tone.Info, could.Length > 0 ? could : "Its stats are still hidden", item.Rarity == "Unique" ? "" : "Then press Ctrl+C again");
        }

        // ---- can he wear it at all? -------------------------------------------------------------------------------------
        /// <summary>Sets the answer when level or attributes are missing. The game's own marks count most: they are from right now.</summary>
        bool Blocked(Wear w, string why = "")
        {
            if (w != null) why = w.Why; if (item.NeedLevel > level || item.Lacks.Contains("Level")) { v.Level = Math.Max(item.NeedLevel, level + 1); v.SaveFor = "level " + v.Level; Set("Save it for level " + v.Level, Tone.Info, why.Length > 0 ? why : "You are level " + level, Needs(w)); return true; }
            if (Fisted) return false; int[] need = { item.Str, item.Dex, item.Int }; string[] key = { "str", "dex", "int" };
            for (int i = 0; i < 3; i++)
            {
                Known k; bool known = me.Stats.TryGetValue(key[i], out k); if (!(item.FromPob ? known && k.Value < need[i] : item.Lacks.Contains(Attributes[i]))) continue;
                Set("You need " + need[i] + " " + Attributes[i], Tone.Info, known && k.Value < need[i] ? "You have " + Number(k.Value) + " (" + Where(k.From, k.At, "the character window") + ")" : "The game marks it as not met", "Take " + Attributes[i] + " at your next attribute point", why); return true;
            }
            return false;
        }
        /// <summary>"It needs 40 Strength": what the game marks as missing, apart from the level.</summary>
        string Needs(Wear w)
        {
            if (Fisted || w != null && w.Slot == "Gloves" && !w.Unique && Fists.Fits(guide)) return ""; List<string> l = new List<string>(); int[] need = { item.Str, item.Dex, item.Int }; for (int i = 0; i < 3; i++) if (item.Lacks.Contains(Attributes[i])) l.Add(need[i] + " " + Attributes[i]); return l.Count == 0 ? "" : "It needs " + string.Join(" and ", l.ToArray());
        }
        /// <summary>The kinds of weapon and off-hand item the build uses now: from its gear, else from the tags of its skills. Empty when nobody knows.</summary>
        List<string> Kinds()
        {
            List<string> l = new List<string>(); foreach (string p in Hands) { Wear w = At(p); Game.BaseInfo b = w == null ? null : Game.Base(Main(w).Base); if (b != null && !l.Contains(Family(b.Class))) l.Add(Family(b.Class)); }
            if (l.Count == 0) foreach (GemPlan g in Skills(true)) { Game.GemInfo i = Game.Gem(g.Name); if (i != null) foreach (string t in i.Tags) if (Array.IndexOf(Fighting, t) >= 0 && !l.Contains(t)) l.Add(t); } return l;
        }
        /// <summary>Weapons and off-hand items the skills can't use. Empty when it fits or nobody knows.</summary>
        string Wrong()
        {
            if (item.Slot != "Weapon" && item.Slot != "Offhand") return ""; List<string> k = Kinds(); if (k.Count == 0 || k.Contains(Family(item.Class))) return ""; Wear w = At("Weapon"); Game.BaseInfo b = w == null ? null : Game.Base(Main(w).Base);
            Wear soon = Kindred(); return item.Slot == "Offhand" && b != null && Item.TwoHands(b.Class) ? "Both hands are on your " + Family(b.Class) : "The build fights with " + (k[0].EndsWith("staff", StringComparison.Ordinal) ? k[0].Replace("staff", "staves") : k[0] + "s") + (soon == null ? "" : before && soon.Level <= level ? " until the big change" : " until level " + (soon.Level - 1));
        }
        static readonly string[] Fighting = { "sword", "axe", "mace", "bow", "crossbow", "spear", "quarterstaff", "dagger", "claw", "flail", "talisman", "trap" };
        static string Family(string c) { if (c == "Warstaff") return "quarterstaff"; if (c == "TrapTool") return "trap"; if (c == "TowerShield" || c == "CrestShield") return "shield"; return c.Substring(c.LastIndexOf(' ') + 1).ToLowerInvariant(); }
        static bool Always(string place) { return place != "Offhand" && !place.EndsWith("set 2", StringComparison.Ordinal) && place != "Ring 3" && !place.StartsWith("Charm", StringComparison.Ordinal) && !place.StartsWith("Jewel", StringComparison.Ordinal) && !place.StartsWith("Coin", StringComparison.Ordinal); }
        bool HoldsTwoHander(string offhand) { Seat s = Sit(offhand == "Offhand" ? "Weapon" : "Weapon set 2"); Game.BaseInfo b = s.Ticked == null ? null : Game.Base(s.Ticked.Base); return s.Worn != null ? Item.TwoHands(s.Worn.Class) : b != null && Item.TwoHands(b.Class); }

        // ---- the build's numbers ------------------------------------------------------------------------------------------
        bool Good(Wear w, Item i) { if (w.Loose) return w.Enough(i); foreach (Stat s in w.Stats) if (s.Must && Short(w, s, i)) return false; return true; }
        // a unique always has its lines: when one can't be found the wording differs, and that says nothing about the roll. Some have random ones: those are marked in the build
        static bool Short(Wear w, Stat s, Item i) { return (!w.Unique || s.Sure || i.Has(s.Text)) && i.Value(s.Text) < (s.Min > 0 ? s.Min - 0.001 : 0.001); }
        /// <summary>How well the rolls fit: 1 is exactly what the build asks for. musts: only those it can't do without.</summary>
        static double Score(Wear w, Item i, bool musts = false) { double sum = 0, all = 0; foreach (Stat s in w.Stats) { double k = s.Must ? 1 : 0.4, min = s.Min > 0 ? s.Min : 1; if (w.Unique && !s.Sure && !i.Has(s.Text) || musts && !s.Must) continue; all += k; sum += k * Math.Min(i.Value(s.Text) / min, s.Good > 0 ? s.Good / min : 3); } return all > 0 ? sum / all : 0; }
        /// <summary>How much of what the build can't do without an item has: 1 is all of it.</summary>
        static double Share(Wear w, Item i) { double sum = 0; int n = 0; foreach (Stat s in w.Stats) if (s.Must) { n++; if (i != null) sum += Math.Min(1, i.Value(s.Text) / (s.Min > 0 ? s.Min : 1)); } return n > 0 ? sum / n : 0; }
        static bool YesNo(string stat) { return stat.IndexOf('#') < 0 && stat.IndexOf(':') < 0; }
        /// <summary>The first thing the build can't do without that this item lacks. Empty when it has all.</summary>
        string Low(Wear w, Item i)
        {
            foreach (Stat s in w.Stats) if (s.Must && Short(w, s, i)) return Low(s, i); return "";
        }
        static string Low(Stat s, Item i)
        {
            double has = i.Value(s.Text); string name = Label(s.Text), want = Show(s.Min, s.Text); if (YesNo(s.Text)) return "It lacks “" + s.Text + "”"; if (has == 0 && Regex.IsMatch(name, "^(gain|recover|regenerate|leech|attacks|enemies|hits|you) ") && s.Text.IndexOf('#') == s.Text.LastIndexOf('#')) return Lacks(s); if (has == 0) return "It lacks " + name + (s.Min > 0 ? ", the build asks for " + want : "");
            return Counted(name) ? "Only " + Some(has, name) + ", look for " + want : First(name) + " " + Show(has, s.Text) + " is low, look for " + want;
        }
        /// <summary>Things that come in ones and twos: "Only 1 socket, look for 2".</summary>
        static bool Counted(string name) { return Regex.IsMatch(name, "(lines|levels|slots|sockets)$"); }
        static string Some(double n, string name) { return Number(n) + " " + (n == 1 && Counted(name) ? name.Substring(0, name.Length - 1) : name); }
        // the roll that matters most, in one line. Against a worn one: the first that differs
        string RollLine(Wear w, Item old)
        {
            foreach (bool same in new bool[] { false, true }) foreach (Stat s in w.Stats) if (i(s) != 0 && !YesNo(s.Text) && (old == null ? s.Must : same || Math.Abs(i(s) - old.Value(s.Text)) > 0.001))
                    {
                        if (s.Sure && i(s) == s.Min && (old == null || old.Value(s.Text) == 0)) return "It has “" + s.Text.Replace("#", Number(s.Min)) + "”, " + (old == null ? "not every one does" : "yours doesn’t"); string name = Label(s.Text), has = Show(i(s), s.Text); return (Counted(name) ? Some(i(s), name) : First(name) + " " + has) + (old != null ? ", yours has " + Show(old.Value(s.Text), s.Text) : s.Min > 0 ? ", the build asks for " + Show(s.Min, s.Text) : "");
                    }
            return "";
        }
        double i(Stat s) { return item.Value(s.Text); }
        void Rows(Wear w, Item i) { foreach (Stat s in w.Stats) { if (w.Unique && !s.Sure && !i.Has(s.Text)) continue; VerdictRow r = new VerdictRow(); r.Name = First(Label(s.Text)); r.Has = Show(i.Value(s.Text), s.Text); r.Needs = YesNo(s.Text) ? "yes" : s.Min > 0 ? Show(s.Min, s.Text) : "any"; r.Fit = Short(w, s, i) ? State.Now : State.Done; v.Rows.Add(r); } }
        void Rows(Balance b, Wear w)
        {
            if (w != null && !Named(w)) Rows(w, item); foreach (Part p in b.Parts) { if (v.Rows.Count >= 6) break; string n = First(p.Name); if (v.Rows.Exists(delegate(VerdictRow x) { return x.Name == n; })) continue; VerdictRow r = new VerdictRow(); r.Name = n; r.Has = Number(p.New) + (p.Percent ? "%" : ""); r.Needs = "yours " + Number(p.Old) + (p.Percent ? "%" : ""); r.Fit = p.Points >= 0 ? State.Done : State.Now; v.Rows.Add(r); }
        }

        // ---- new against old ------------------------------------------------------------------------------------------------
        /// <summary>What changes for the character when this item replaces the worn one, in points. Resistances count up to the target, not beyond it.</summary>
        Balance Weigh(Seat s, Wear w)
        {
            Balance b = new Balance(); List<Item> old = new List<Item>(); if (s.Worn != null) old.Add(s.Worn);
            if (Item.TwoHands(item.Class) && s.Place.StartsWith("Weapon", StringComparison.Ordinal) && (s.Worn == null || !Item.TwoHands(s.Worn.Class))) { Worn o; if (me.Gear.TryGetValue(s.Place == "Weapon" ? "Offhand" : "Offhand set 2", out o)) { Item i = ItemText.Parse(o.Text); if (i != null && !i.NameOnly && !(i.Class == "Quiver" && item.Class == "Bow")) old.Add(i); } }      // both hands are needed: the off hand goes too
            bool fists = Fisted, soul = Soul;      // fists: life, mana, attributes and defences on gloves turn into something else then, each line of added damage into 10 to 23% extra damage, attack speed into a chance for Onslaught
            if (!fists && !soul) Add(b, "life", item.Value("sum:life"), Old(old, "sum:life"), false, 1); if (!fists) Add(b, "mana", item.Value("sum:mana"), Old(old, "sum:mana"), false, Goal("mana") > 0 ? 0.8 : 0.4); if (soul && !fists) { double o = 0; foreach (Item i in old) o += Shield(i); Add(b, "energy shield", Shield(item), o, false, 1); }
            foreach (string r in new string[] { "fire", "cold", "lightning", "chaos" }) { if (soul && r == "chaos") continue; string stat = "sum:" + r + " resistance"; Capped(b, r + " resistance", r, item.Value(stat), Old(old, stat), true, r == "chaos" ? 1.5 : 3, 0.3, r == "chaos" ? 1 : 2, r == "chaos" ? 20 : 75); }
            for (int i = 0; i < 3 && !fists; i++) { string a = Attributes[i], key = a.Substring(0, 3).ToLowerInvariant(), stat = "sum:" + a.ToLowerInvariant(); double x = item.Value(stat), y = Old(old, stat); Capped(b, a, key, x, y, false, 3, 0.4, 0.5, Asked(key, false)); double must = Asked(key, true); Known k; if (y > x && me.Stats.TryGetValue(key, out k) && k.Value >= must && k.Value - y + x < must) { b.Missing = a; b.Danger = "You would have " + Number(k.Value - y + x) + " " + a + ", your gear needs " + must; } }
            Add(b, "movement speed", item.Value("#% increased Movement Speed"), Old(old, "#% increased Movement Speed"), true, 6); Add(b, "Spirit", item.Value("+# to Spirit"), Old(old, "+# to Spirit"), false, 2); Add(b, "sockets", item.Sockets, Old(old, "prop:Sockets"), false, 8);
            double hit = 0, hitOld = 0; if (fists) { hit = Fists.Extra(item); foreach (Item i in old) hitOld += Fists.Extra(i); Add(b, "extra damage", Math.Round(hit), Math.Round(hitOld), true, 2); } else { hit = Worth(item, "Adds # to # {0} Damage to Attacks"); foreach (Item i in old) hitOld += Worth(i, "Adds # to # {0} Damage to Attacks"); if (hit != hitOld) Add(b, "added damage", hit, hitOld, false, 65.0 / Math.Max(8, level)); }
            Stat kind = w == null ? null : w.Stats.Find(delegate(Stat x) { return Label(x.Text).EndsWith(" skill levels", StringComparison.Ordinal); }); double up = kind != null ? item.Value(kind.Text) : Levels(item), upOld = kind != null ? Old(old, kind.Text) : 0; if (kind == null) foreach (Item i in old) upOld += Levels(i); Add(b, kind != null ? Label(kind.Text) : "skill levels", up, upOld, false, 25);
            if (item.Slot != "Weapon") { Add(b, "attack speed", item.Value("#% increased Attack Speed"), Old(old, "#% increased Attack Speed"), true, 2.5); if (fists && b.Parts.Count > 0 && b.Parts[b.Parts.Count - 1].Name == "attack speed") { double n = Onslaught(item); foreach (Item i in old) n -= Onslaught(i); b.Parts[b.Parts.Count - 1].Points = n; } }
            if (item.Slot == "Weapon") { double n = item.Value("prop:DPS"), o = Old(old, "prop:DPS") / Math.Max(1, old.FindAll(delegate(Item i) { return i.Slot == "Weapon"; }).Count); if (Math.Max(n, o) > 0) { if (n == o) o = n - 0.1; Add(b, "damage per second", n, o, false, 0); Part p = b.Parts[b.Parts.Count - 1]; p.Points = 250 * (n - o) / Math.Max(n, o); List<string> k = Kinds(); if (k.Count > 0 && s.Worn != null && !k.Contains(Family(s.Worn.Class))) { p.Points = 300; b.Must = "Your skills need " + One(k[0]) + ", you hold " + One(Family(s.Worn.Class)); } } }
            else if (!fists) { double n = Guard(item), o = 0; foreach (Item i in old) o += Guard(i); if (soul) { n -= 1.5 * item.Value("prop:Energy Shield"); o -= 1.5 * Old(old, "prop:Energy Shield"); } if (Math.Max(n, o) > 0 && n != o) { Add(b, "armour and evasion", n, o, false, 0); Part p = b.Parts[b.Parts.Count - 1]; if (!soul && (item.Props.ContainsKey("Energy Shield") || Old(old, "prop:Energy Shield") > 0)) p.Name = "defences"; p.Points = (item.Slot == "Chest" ? 60 : 40) * (n - o) / Math.Max(n, o); } }
            if (w != null) foreach (Stat st in w.Stats) { double x = item.Value(st.Text), y = Old(old, st.Text), min = st.Min > 0 ? st.Min : Math.Max(1, Math.Max(x, y) / 2), cap = st.Good > 0 ? Math.Max(1, st.Good / min) : 1.6; if (x == y) continue; string n = Label(st.Text); Part p = b.Parts.Find(delegate(Part q) { return q.Name.Equals(n, StringComparison.OrdinalIgnoreCase); }); if (p == null) { Add(b, n, x, y, st.Text.IndexOf("#%", StringComparison.Ordinal) >= 0 || n.EndsWith("resistance", StringComparison.Ordinal), 0); p = b.Parts[b.Parts.Count - 1]; } p.Points += (st.Must ? 50 : 20) * (Math.Min(x / min, cap) - Math.Min(y / min, cap)); }
            foreach (Part p in b.Parts) b.Sum += p.Points; b.Parts.Sort(delegate(Part x, Part y) { return Math.Abs(y.Points).CompareTo(Math.Abs(x.Points)); }); return b;
        }
        static double Old(List<Item> l, string stat) { double d = 0; foreach (Item i in l) d += i.Value(stat); return d; }
        static double Worth(Item i, string line) { double d = 0; foreach (string e in new string[] { "Physical", "Fire", "Cold", "Lightning", "Chaos" }) d += i.Value(string.Format(line, e)); return d; }
        /// <summary>"+2 to Level of all Melee Skills" counts when at least half of the skills he hits with now are of that kind.</summary>
        double Levels(Item i)
        {
            double d = 0; foreach (Mod m in i.Mods)
            {
                Match k = Regex.Match(m.Key, @"^# to level of all (?:(\w+) )?skill$"); if (!k.Success || m.Numbers.Count != 1) continue; string kind = k.Groups[1].Value; List<Game.GemInfo> l = Hits();
                if (kind.Length == 0 || l.Count > 0 && 2 * l.FindAll(delegate(Game.GemInfo g) { return Tagged(g, kind); }).Count >= l.Count) d += m.Numbers[0];
            }
            return d;
        }
        /// <summary>Heralds, auras and marks don't count, unless he has nothing else.</summary>
        List<Game.GemInfo> Hits()
        {
            if (hits != null) return hits; List<Game.GemInfo> l = new List<Game.GemInfo>(); foreach (GemPlan g in Skills(true)) { Game.GemInfo f = Game.Gem(g.Name); if (f != null && (Tagged(f, "attack") || Tagged(f, "spell"))) l.Add(f); }
            hits = l.FindAll(delegate(Game.GemInfo f) { return !Tagged(f, "persistent") && !Tagged(f, "trigger"); }); return hits.Count > 0 ? hits : hits = l;
        }
        List<Game.GemInfo> hits;
        static bool Tagged(Game.GemInfo g, string tag) { return Array.IndexOf(g.Tags, tag) >= 0; }
        /// <summary>With Chaos Inoculation he has one life and takes no chaos damage: the energy shield is all there is.</summary>
        bool Soul { get { return guide.StateOf(guide.StepOf("p:56349")) == State.Done; } }
        static double Shield(Item i) { double d = i.Value("prop:Energy Shield"); return d > 0 ? d : i.Value("+# to maximum Energy Shield"); }
        /// <summary>Any attack speed on rare gloves gives a Monk Onslaught again and again: 20% faster. On a unique it stays what it is.</summary>
        static double Onslaught(Item i) { double d = i.Value("#% increased Attack Speed"); return i.Rarity == "Unique" ? 2.5 * d : d > 0 ? 20 + d / 2 : 0; }
        static double Guard(Item i) { return i.Value("prop:Armour") + i.Value("prop:Evasion Rating") + 1.5 * i.Value("prop:Energy Shield"); }
        static void Add(Balance b, string name, double x, double y, bool percent, double each) { if (x == y) return; Part p = new Part(); p.Name = name; p.New = x; p.Old = y; p.Percent = percent; p.Points = each * (x - y); b.Parts.Add(p); }
        // full worth up to the target, half up to the targets of the next levels, a little beyond. blind: worth when the character's own number isn't known
        void Capped(Balance b, string name, string key, double x, double y, bool percent, double full, double beyond, double blind, double normal)
        {
            if (x == y) return; double goal = Goal(key), soon; Known k; Add(b, name, x, y, percent, blind); if (!me.Stats.TryGetValue(key, out k)) return; if (goal <= 0) goal = normal; soon = goal; foreach (Target t in build.Targets) if (t.Level > stage && t.Level <= stage + 15 && t.Min.ContainsKey(key)) soon = Math.Max(soon, t.Min[key]);
            if (percent && k.Value >= 75 && x < y) { b.Parts[b.Parts.Count - 1].Points = full / 2 * (x - y); return; }      // at the cap nobody knows how much is to spare
            double rest = k.Value - y; b.Parts[b.Parts.Count - 1].Points = Use(rest + x, goal, soon, full, beyond) - Use(rest + y, goal, soon, full, beyond);
        }
        static double Use(double have, double goal, double soon, double full, double beyond) { return full * Math.Min(have, goal) + full / 2 * Math.Max(0, Math.Min(have, soon) - goal) + beyond * Math.Max(0, have - soon); }
        double Goal(string key) { double d = 0; int at = 0; foreach (Target t in build.Targets) if (t.Level <= stage && t.Level >= at && t.Min.ContainsKey(key)) { d = t.Min[key]; at = t.Level; } return d; }
        /// <summary>The most Strength (Dexterity, Intelligence) that anything he wears asks for. worn false: also what he should wear now, and the build's target.</summary>
        double Asked(string key, bool worn)
        {
            double d; if (asked.TryGetValue(key + worn, out d)) return d; d = worn ? 0 : Goal(key); foreach (string p in Slots.All)
            {
                Wear w = worn ? null : At(p); if (w != null) { w = Main(w); d = Math.Max(d, key == "str" ? w.Str : key == "dex" ? w.Dex : w.Int); } Worn g; if (!me.Gear.TryGetValue(p, out g) || item.Slot == p) continue;
                Item i = ItemText.Parse(g.Text); if (p == "Gloves" && Fists.Has(guide, i)) continue; if (i != null && i.NeedLevel <= level) d = Math.Max(d, key == "str" ? i.Str : key == "dex" ? i.Dex : i.Int);
            }
            return asked[key + worn] = d;
        }
        readonly Dictionary<string, double> asked = new Dictionary<string, double>();      // the same for every place, and it takes reading everything he wears
        /// <summary>The two biggest changes for the better (up) or the worse.</summary>
        string Differences(Balance b, bool up)
        {
            List<string> l = new List<string>(); string last = null; foreach (Part p in b.Parts)
            {
                if (l.Count > 1 || !(up ? p.Points > 1 : p.Points < -1) || last != null && (last.EndsWith(p.Name, StringComparison.Ordinal) || p.Name.EndsWith(last, StringComparison.Ordinal) || p.Name.EndsWith(" resistance", StringComparison.Ordinal) && last.EndsWith(" resistance", StringComparison.Ordinal) && (p.Name + last).IndexOf("elemental", StringComparison.Ordinal) >= 0)) continue; double d = Math.Abs(p.New - p.Old); if (d > 20) d = Math.Round(d); last = p.Name; l.Add((p.New > p.Old ? "+" : "-") + (p.Percent ? Number(d) + "% " + p.Name : Some(d, p.Name)));      // "damage per second" says enough, "elemental damage per second" is the same once more
            }
            return l.Count == 0 ? "" : (up ? "Better: " : "Worse: ") + string.Join(", ", l.ToArray());
        }
        /// <summary>What the item has to offer, for when it can't be compared.</summary>
        string Best()
        {
            Seat none = new Seat(); none.Empty = true; none.Place = "none"; Balance b = Weigh(none, null); List<string> l = new List<string>(); foreach (Part p in b.Parts) if (l.Count < 2 && p.Points > 1) l.Add(p.Percent ? Number(p.New) + "% " + p.Name : Some(p.New, p.Name)); return l.Count == 0 ? "" : "It has " + string.Join(" and ", l.ToArray());
        }

        // ---- flasks -------------------------------------------------------------------------------------------------------------
        /// <summary>Life and mana flasks: the bigger one, unless the build asks for a certain one.</summary>
        Verdict Flask(Seat s)
        {
            string kind = item.Class == "LifeFlask" ? " Life Flask" : " Mana Flask", what = kind == " Life Flask" ? "life" : "mana"; Wear w = s.Want; v.Slot = s.Place; if (w != null) v.Level = w.Level; if (what == "life" && Soul) return Set("Not for this build", Tone.Bad, "With Chaos Inoculation you have one life: it does nothing"); if (Blocked(null)) return v; Game.BaseInfo newest = null, mine = Game.Base(item.Base);
            foreach (string n in new string[] { "Lesser", "Medium", "Greater", "Grand", "Giant", "Colossal", "Gargantuan", "Transcendent", "Ultimate" }) { Game.BaseInfo b = Game.Base(n + kind); if (b != null && b.DropLevel <= level && (newest == null || b.DropLevel > newest.DropLevel)) newest = b; }
            double x = Heals(item), y = s.Dim ? 0 : s.Worn != null ? Heals(s.Worn) : s.Ticked != null && Game.Base(s.Ticked.Base) != null ? Game.Base(s.Ticked.Base).Heals : 0; bool known = s.Worn != null && !s.Dim || y > 0, top = newest == null || mine == null || mine.Heals >= newest.Heals, asks = w != null && Musts(w); string wants = w != null && w.Unique ? "The build wants " + Nice(w) + " here" : "", better = top ? "" : One(newest.Name) + " is the newest you can use"; better = First(better);
            if (Fills(s) && (w.Unique && !(s.Worn != null && Same(s.Worn, item)) || asks && !Good(w, item))) return Set("Keep the old one", Tone.Bad, w.Unique ? "The build needs " + Nice(w) + " here" : Low(w, item), Against(s));
            if (w != null && (asks ? Good(w, item) : !w.Unique && Game.Base(w.Base) != null && Heals(item) >= Game.Base(w.Base).Heals)) v.Step = StepOf(w); if (asks) Rows(w, item);
            string gives = "It gives " + Number(x) + " " + what + (known ? ", yours " + Number(y) : ""); if (asks && Good(w, item) && !Fills(s)) { v.WearIt = true; return Set("Wear it", Tone.Good, RollLine(w, null), gives, Against(s)); }
            if (known && x <= y * 1.05) return Set("Keep the old one", Tone.Bad, gives, wants.Length > 0 ? wants : better, Against(s)); if (!known && !s.Empty && !top) return Set("Get a newer one", Tone.Info, better, Against(s));
            if (asks && !Good(w, item)) wants = Low(w, item); v.WearIt = true; return Set(wants.Length > 0 ? "Wear it for now" : "Wear it", Tone.Good, gives, wants.Length > 0 ? wants : top ? "The newest " + what + " flask you can use now" : better, Against(s));
        }
        // Path of Building writes no "Recovers 340 Life": base, quality and lines give the same number
        static double Heals(Item i)
        {
            double d = i.Value("prop:Recovers"); if (d > 0) return d; Game.BaseInfo b = Game.Base(i.Base); if (b == null) return 0; return Math.Round(b.Heals * (1 + i.Quality / 100.0) * (1 + (i.Value("#% increased Amount Recovered") + i.Value("#% increased Life Recovered") + i.Value("#% increased Mana Recovered")) / 100));
        }

        // ---- gems --------------------------------------------------------------------------------------------------------------------
        bool Open(GemPlan g) { return made ? g.Level <= stage && (g.Until == 0 || g.Until >= stage) : guide.Counts(StepOf(g)); }
        bool Later(GemPlan g) { return g.Level > stage || !Open(g) && (g.Until == 0 || g.Until >= stage); }
        List<GemPlan> Skills(bool now) { return build.Gems.FindAll(delegate(GemPlan g) { return now ? Open(g) : Later(g); }); }
        GemHave Mine(string skill) { foreach (GemHave h in me.Gems) if (Called(h.Name, skill)) return h; return null; }
        static string Family(string s, out int tier) { string p = Plain(s); Match m = Regex.Match(p, @" (i{1,3}|iv|v)$"); tier = !m.Success ? 1 : m.Value == " iv" ? 4 : m.Value == " v" ? 5 : m.Value.Length - 1; return m.Success ? p.Substring(0, m.Index) : p; }

        Verdict Gem()
        {
            v.Kind = Kind.Gem; v.Slot = ""; if (item.Class == "Support Skill Gem") return Support(); GemPlan open = null, later = null, past = null; int last = 0;
            foreach (GemPlan g in build.Gems) if (Called(g.Name, item.Name)) { last = Math.Max(last, g.Until == 0 ? 999 : g.Until); if (Open(g)) open = g; else if (Later(g)) { if (later == null || g.Level < later.Level) later = g; } else past = g; }
            if ((open != null || later != null) && item.NeedLevel > Math.Max(level, last)) return Set("Not for this build", Tone.Bad, "It needs level " + item.NeedLevel + ", the build uses it until level " + last, "A gem of a lower level is enough");
            if (open != null)
            {
                v.Step = StepOf(open); v.Level = open.Level; if (BlockedGem()) return v; GemHave h = Mine(open.Name); if (h != null && h.Level == 0) return Set("You have it already", Tone.Info, "This one is level " + item.GemLevel + ", I don’t know yours", Supports(open), Gems(h)); if (h != null && h.Level >= item.GemLevel) return Set("Keep the old one", Tone.Bad, "Yours is level " + h.Level + ", this one " + item.GemLevel, Gems(h));
                return Set("Use it", Tone.Good, h != null ? "Level " + item.GemLevel + ", yours is " + h.Level : open.Why, Supports(open), open.Set > 0 ? "Only in weapon set " + open.Set : "");
            }
            if (later != null) { v.Step = StepOf(later); return Wait(Math.Max(later.Level, item.NeedLevel), later.Why, Until(StepOf(later), "Use it"), Supports(later)); }
            if (past != null) return Set("No longer needed", Tone.Bad, "The build stops using it after level " + past.Until); return Mentioned() ?? Set("Not for this build", Tone.Bad, "No skill of the build uses it");
        }
        bool BlockedGem()
        {
            if (item.Lacks.Contains("Level") || item.NeedLevel > level) { v.Level = Math.Max(item.NeedLevel, level + 1); v.SaveFor = "level " + v.Level; Set("Save it for level " + v.Level, Tone.Info, "You are level " + level); return true; }
            int[] need = { item.Str, item.Dex, item.Int }; for (int i = 0; i < 3; i++) if (item.Lacks.Contains(Attributes[i])) { Set("You need " + need[i] + " " + Attributes[i], Tone.Info, "The game marks it as not met", "Take " + Attributes[i] + " at your next attribute point"); return true; } return false;
        }
        static string Supports(GemPlan g) { return g.Supports.Count == 0 ? "" : "Supports: " + string.Join(", then ", g.Supports.GetRange(0, Math.Min(2, g.Supports.Count)).ToArray()); }

        /// <summary>A support goes where it is good enough first, then where it matters most: the lists name the best support first.</summary>
        Verdict Support()
        {
            int tier; string name = Family(item.Name, out tier); foreach (bool open in new bool[] { true, false })
            {
                GemPlan best = null; int place = 0, want = 0; bool used = false; List<string> also = new List<string>(); foreach (GemPlan g in Skills(open))
                {
                    int t = 1, i = g.Supports.FindIndex(delegate(string x) { int q; return Family(x, out q) == name; }); if (i < 0) continue; Family(g.Supports[i], out t); used = true; GemHave h = Mine(g.Name);
                    if (h != null && h.Supports.Exists(delegate(string x) { int q; return Family(x, out q) == name && q >= Math.Min(t, tier); })) continue;
                    if (best != null && (tier >= t == tier >= want ? i >= place : tier < t)) { if (tier >= t) also.Add(Name(g)); continue; } if (best != null && tier >= want) also.Add(Name(best)); best = g; place = i; want = t;
                }
                if (!used) continue; if (best == null) return Set("You have it already", Tone.Info, "Every skill that needs it has it", Gems(me.Gems[0])); v.Step = StepOf(best); v.Level = best.Level;
                string where = "The " + new string[] { "first", "second", "third", "fourth", "fifth", "sixth" }[Math.Min(place, 5)] + " support for " + Name(best), more = also.Count > 0 ? "Also for " + string.Join(" and ", also.GetRange(0, Math.Min(2, also.Count)).ToArray()) : "";
                if (!open) return Wait(best.Level, where, Until(StepOf(best), "Put it in"), more); if (BlockedGem()) return v; if (tier < want) return Set("Use it for now", Tone.Good, where, "The build wants " + best.Supports[place] + " later"); return Set("Use it", Tone.Good, where, more);
            }
            foreach (GemPlan g in build.Gems) if (g.Supports.Exists(delegate(string x) { int q; return Family(x, out q) == name; })) return Set("No longer needed", Tone.Bad, Name(g) + " used it until level " + g.Until); return Set("Not for this build", Tone.Bad, "None of your skills needs it");
        }

        // ---- uncut gems, runes, orbs ---------------------------------------------------------------------------------------------------
        Verdict Loose()
        {
            v.Slot = ""; v.Kind = item.Class == "Augment" ? Kind.Rune : Kind.Gem; if (item.Name.StartsWith("Uncut", StringComparison.Ordinal)) return Uncut(); if (item.Class == "Augment") return Rune(); string n = Plain(item.Name);
            if (n.EndsWith("jeweller's orb", StringComparison.Ordinal))
            {
                int room = n.StartsWith("perfect", StringComparison.Ordinal) ? 5 : n.StartsWith("greater", StringComparison.Ordinal) ? 4 : 3; foreach (GemPlan g in Skills(true)) if (g.Supports.Count >= room) { v.Step = StepOf(g); return Set("Use it", Tone.Good, "On " + g.Name + ": room for " + room + " supports", Supports(g)); }
            }
            Seat sure = null; if (n == "artificer's orb") foreach (string p in Slots.All) { Seat s = Sit(p); if (s.RunePlan == null || !Fills(s) || s.Worn != null && !s.Dim && (s.Worn.Corrupted || s.Worn.Sockets >= Math.Max(s.RunePlan.Sockets, s.RunePlan.Runes.Count))) continue; if (s.Worn == null || s.Dim) { sure = sure ?? s; continue; } v.Step = StepOf(s.RunePlan); return Set("Use it", Tone.Good, "On " + (s.Want.Unique ? Nice(s.Want) : "your " + Noun(p, s.Worn)) + ": room for a rune", p == "Gloves" && Fists.Has(guide, s.Worn) ? "Take them off first: worn gloves can’t be changed" : "", Seen(s)); }
            if (sure != null) return Set("Use it", Tone.Good, "On " + Nice(sure.Want) + ", if it has no free socket for a rune", Against(sure));
            return Mentioned();
        }
        // the character level a gem of this level asks for (place 0 isn't used)
        static readonly int[] GemNeeds = { 1, 1, 3, 6, 10, 14, 18, 22, 26, 31, 36, 41, 46, 52, 58, 64, 66, 72, 78, 84, 90 };
        const string NoGems = "I don’t know your gems. Import your character once";
        Verdict Uncut()
        {
            if (item.Name.IndexOf("Support", StringComparison.Ordinal) >= 0) return UncutSupport(); bool spirit = item.Name.IndexOf("Spirit", StringComparison.Ordinal) >= 0, known = me.Gems.Count > 0; int need = GemNeeds[Math.Max(0, Math.Min(20, item.GemLevel))];
            List<GemPlan> make = new List<GemPlan>(), raise = new List<GemPlan>(), later = new List<GemPlan>();
            foreach (GemPlan g in build.Gems)
            {
                Game.GemInfo d = Game.Gem(g.Name); if (d == null || (d.Type == "spirit" || Array.IndexOf(d.Tags, "persistent") >= 0) != spirit || d.Tier > item.GemLevel || !Open(g) && g.Until > 0 && g.Until < Math.Max(stage, need)) continue; GemHave h = Mine(g.Name);
                if (g.Level > Math.Max(stage, need) || g.Level <= stage && !Open(g)) { if (h == null && item.GemLevel + 2 < GemNeeds.Length && GemNeeds[item.GemLevel + 2] >= g.Level) later.Add(g); } else if (h == null) make.Add(g); else if (h.Level < item.GemLevel) raise.Add(g);
            }
            raise.Sort(delegate(GemPlan x, GemPlan y) { return Level(Mine(x.Name)).CompareTo(Level(Mine(y.Name))); }); List<GemPlan> l = make.Count > 0 ? make : raise.Count > 0 ? raise : later; if (l.Count == 0) return known && Skills(true).Count > 0 ? Set("Not needed now", Tone.Info, "Your gems are as good already", Gems(me.Gems[0])) : Set("Not for this build", Tone.Bad, "No skill of the build gets better with it");
            GemPlan first = l[0]; v.Step = StepOf(first); v.Level = Math.Max(first.Level, need); string what = l == raise ? "Raise " + Name(first) + (Mine(first.Name).Level > 0 ? " from level " + Mine(first.Name).Level + " to " + item.GemLevel : " to level " + item.GemLevel + ", if yours is lower") : known || l == later ? "Make " + Name(first) + " from it" : "For " + Name(first) + (l.Count > 1 ? ", then " + Name(l[1]) : "");
            string wait = Until(StepOf(first), "Use it"); if (v.Level > stage || wait.Length > 0) return Wait(v.Level, what, wait.Length > 0 ? wait : need > level ? "A level " + item.GemLevel + " gem needs level " + need : first.Why, known ? "" : NoGems);
            return Set(l == raise ? "Use it" : known && ("Make " + first.Name).Length <= 26 ? "Make " + Name(first) : "Use it", Tone.Good, what, known ? l == raise ? Gems(Mine(first.Name)) : first.Why : item.GemLevel > 1 ? "Make the gem, or raise yours to level " + item.GemLevel : "", known ? "" : NoGems);
        }
        Verdict UncutSupport()
        {
            List<string> make = new List<string>(), where = new List<string>(); GemPlan first = null; GemHave seen = null;
            for (int i = 0; i < 6; i++) foreach (GemPlan g in Skills(true))
                {
                    if (i >= g.Supports.Count || make.Contains(g.Supports[i])) continue; string name = g.Supports[i]; Game.GemInfo d = Game.Gem(name); if (d != null && (d.Lineage || item.GemLevel > 0 && d.Tier > item.GemLevel)) continue; GemHave h = Mine(g.Name);
                    if (h != null && h.Supports.Exists(delegate(string x) { return Called(x, name); })) continue; if (first == null) { first = g; seen = h; } make.Add(name); where.Add(Name(g));
                }
            if (first == null) return Set("Not needed now", Tone.Info, "It makes none of the supports you lack"); v.Step = StepOf(first); v.Level = first.Level; string word = "Make " + make[0].Replace('\'', '’');
            return Set(word.Length <= 28 ? word : "Make a support gem", Tone.Good, (word.Length <= 28 ? "For " : make[0].Replace('\'', '’') + " for ") + where[0], make.Count > 1 ? "Next: " + make[1].Replace('\'', '’') + " for " + where[1] : "", me.Gems.Count == 0 ? NoGems : seen != null && seen.From == Sources.Screen && seen.Supports.Count == 0 ? "I don’t know which supports " + where[0] + " has already" : "");
        }
        static int Level(GemHave h) { return h.Level > 0 ? h.Level : 99; }
        string Gems(GemHave h) { return "Your gems: " + Where(h.From, h.At, "the skills window"); }
        static string Name(GemPlan g) { return g.Name.Replace('\'', '’'); }
        Verdict Rune()
        {
            Wear best = null; foreach (Wear w in build.Gear) foreach (string r in w.Runes) if (Called(r, item.Name) || Called(r, item.Name + "s")) { if ((Open(w) || Later(w)) && (best == null || Math.Max(stage, w.Level) < Math.Max(stage, best.Level))) best = w; break; }
            if (best != null)
            {
                int n = 0; foreach (string r in best.Runes) if (Called(r, item.Name) || Called(r, item.Name + "s")) { Match m = Regex.Match(r, @"^\d+"); n += m.Success ? int.Parse(m.Value) : 1; } v.Slot = best.Slot; v.Step = StepOf(best); v.Level = best.Level; string line = (n > 1 ? n + " of them go" : "It goes") + " into " + Nice(Main(best));
                if (Later(best)) return Wait(best.Level, line, best.Level > stage ? best.Why : Until(StepOf(best), Pair(best) ? "Put them on" : "Put it on")); Seat s = Sit(best.Slot); if (s.Worn != null && s.Worn.Holds(item.Name) >= n) return Set("You have it already", Tone.Info, Nice(Main(best)) + " holds " + (n > 1 ? "all " + n : "it"), Seen(s)); return Set("Use it", Tone.Good, line, s.Place == "Gloves" && Fists.Has(guide, s.Worn) ? "Take them off first: worn gloves can’t be changed" : best.Why, s.Dim ? "I don’t know the runes in yours. Press Ctrl+C on it" : "");
            }
            // a resistance he is short of goes into any free armour socket
            Game.RuneInfo i = Game.Rune(item.Name); string[] does; if (i != null && i.On.TryGetValue("Armour", out does)) foreach (string x in does) { Mod m = new Mod(x, ""); foreach (string k in new string[] { "fire", "cold", "lightning", "chaos" }) { Known h; if (m.Key == "#% to " + k + " resistance" && me.Stats.TryGetValue(k, out h) && h.Value < Goal(k)) return Set("Use it", Tone.Good, "In a free armour socket: +" + Number(m.Numbers[0]) + "% " + k + " resistance", "You have " + Number(h.Value) + "%, the build wants " + Number(Goal(k)) + "%", "Your numbers: " + Where(h.From, h.At, "the character window")); } }
            return Mentioned() ?? Set("Not for this build", Tone.Bad, "Nothing you wear needs it");
        }
        /// <summary>"Put in 3 Greater Glacial Runes", when the worn or new item lacks them.</summary>
        string RuneTip(Seat s)
        {
            string t = RuneFor(s); return t.StartsWith("Put", StringComparison.Ordinal) && item.Now != null ? "Take them off and p" + t.Substring(1) : t;      // while he wears them the game says "Unmodifiable"
        }
        /// <summary>A rune for a resistance is only an example: he takes the one he misses.</summary>
        static bool Resists(string rune) { Game.RuneInfo i = Game.Rune(rune); string[] does; return i != null && i.On.TryGetValue("Armour", out does) && Array.Exists(does, delegate(string x) { return Regex.IsMatch(x, @"^\+\d+% to \w+ Resistance$"); }); }
        string RuneFor(Seat s)
        {
            List<string> seen = new List<string>(); if (s.RunePlan != null) foreach (string x in s.RunePlan.Runes)
                {
                    Match m = Regex.Match(x, @"^(\d+) (.*?)s?$"); string r = m.Success ? m.Groups[2].Value : x; if (seen.Contains(Plain(r))) continue; seen.Add(Plain(r)); int n = m.Success ? int.Parse(m.Groups[1].Value) : s.RunePlan.Runes.FindAll(delegate(string y) { return Plain(y) == Plain(r); }).Count; bool full = item.Mods.Exists(delegate(Mod y) { return y.Type == "rune"; });
                    if (item.Holds(r) >= n || full && Resists(r)) continue; string a = r.StartsWith("The ", StringComparison.Ordinal) || Regex.IsMatch(r, @"^\S+['’]s? ") ? "" : "a "; if (item.Sockets == 0) return item.Corrupted ? "" : "An Artificer’s Orb adds a socket for " + a + r;
                    if (item.Sockets == 1 && full) return "Put " + a + r + " in place of its rune"; n = Math.Min(n, item.Sockets); return "Put in " + (n > 1 ? n + " " + r + "s" : a + r);
                }
            return "";
        }
        /// <summary>Something the steps or their tips talk about by name: "Buy one Perfect Jeweller’s Orb". Null when nothing does.</summary>
        Verdict Mentioned()
        {
            string n = Plain(item.Name.Length > 0 ? item.Name : item.Base); if (n.Length < 5) return null; Regex word = new Regex(@"\b" + Regex.Escape(n) + @"(?:e?s)?\b");
            foreach (bool tips in new bool[] { false, true }) foreach (Step s in guide.Steps)
                {
                    string line = tips ? s.How.Find(delegate(string x) { return word.IsMatch(Plain(x)); }) : word.IsMatch(Plain(s.Do)) ? s.Do : null; if (line == null) continue; State now = guide.StateOf(s); if (now == State.Done || now == State.Skipped || now == State.Replaced) continue;
                    v.Step = tips ? null : s; if (s.Level > stage) return Wait(s.Level, tips ? "For: " + s.Do : s.Do, tips ? line : s.Why); v.Level = s.Level; return Set("You need it now", Tone.Good, tips ? "For: " + s.Do : s.Do, tips ? line : s.Why);
                }
            return null;
        }

        // ---- words -------------------------------------------------------------------------------------------------------------------------
        Step StepOf(Wear w) { foreach (Step s in guide.Steps) if (s.Wear == w && w != null) return s; string id = w == null ? "" : "gear:" + w.Id; foreach (Step s in guide.Steps) if (s.Id == id) return s; return null; }
        Step StepOf(GemPlan g) { foreach (Step s in guide.Steps) if (s.Gem == g && g != null) return s; string id = g == null ? "" : "gem:" + g.Id; foreach (Step s in guide.Steps) if (s.Id == id) return s; return null; }
        static string Nice(Wear w) { string s = (w.Name.Length > 0 ? w.Name : w.Base.Length > 0 ? w.Base : "better stats").Replace('\'', '’'); return w.Unique ? s : s.StartsWith("Rare ", StringComparison.Ordinal) ? "a rare" + s.Substring(4) : w.Name.Length == 0 && w.Base.Length > 0 ? One(s) : s; }
        static string Lookout(Wear w) { return w.Price.Length == 0 || w.Name.Length == 0 ? w.Why : (w.Unique ? Nice(w) + " costs " : w.Slot == "Gloves" || w.Slot == "Boots" ? "They cost " : "It costs ") + w.Price; }
        static string One(string s) { return ("aeiouAEIOU".IndexOf(s[0]) >= 0 ? "an " : "a ") + s; }
        static string First(string s) { return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }
        static string Number(double d) { return Math.Abs(d) >= 1000 ? Math.Round(d).ToString("#,0", En) : d.ToString("0.##", En); }
        static string Show(double d, string stat) { if (YesNo(stat)) return d > 0 ? "yes" : "no"; string s = stat.ToLowerInvariant(); return Number(d) + (s.IndexOf("#%", StringComparison.Ordinal) >= 0 || s.StartsWith("sum:", StringComparison.Ordinal) && s.EndsWith("resistance", StringComparison.Ordinal) || s == "prop:critical hit chance" ? "%" : ""); }
        /// <summary>A stat in short words: "+#% to Fire Resistance" is "fire resistance", "Grants Skill: Level # Shadow Illusion" is "Shadow Illusion level".</summary>
        static string Label(string stat)
        {
            string s = stat.Trim(), l = s.ToLowerInvariant();
            if (l.StartsWith("prop:", StringComparison.Ordinal)) { l = l.Substring(5); return l == "dps" ? "damage per second" : l == "elemental dps" ? "elemental damage per second" : l == "average hit" ? "damage per hit" : l == "evasion rating" ? "evasion" : l; } if (l.StartsWith("count:", StringComparison.Ordinal)) return l.Substring(6); if (l.StartsWith("sum:", StringComparison.Ordinal)) { l = l.Substring(4); return l == "strength" || l == "dexterity" || l == "intelligence" ? First(l) : l; }
            Match m = Regex.Match(s, @"^Grants Skill: (?:Level # )?(.+)$"); if (m.Success) return m.Groups[1].Value.Replace('\'', '’') + (l.IndexOf('#') >= 0 ? " level" : ""); m = Regex.Match(s, @"^Leech(?:es)? #% of Physical (?:Attack )?Damage as (\w+)$"); if (m.Success) return m.Groups[1].Value.ToLowerInvariant() + " leech";
            m = Regex.Match(s, @"^\+# to Level of all (?:(\w+) )?Skills$"); if (m.Success) return (m.Groups[1].Success ? m.Groups[1].Value.ToLowerInvariant() + " " : "") + "skill levels"; m = Regex.Match(s, @"^Gain #% of Damage as Extra (\w+) Damage$"); if (m.Success) return "extra " + m.Groups[1].Value.ToLowerInvariant() + " damage";
            if (l.StartsWith("benefits from consuming frenzy charges", StringComparison.Ordinal)) return "chance to double frenzy charges"; if (l.StartsWith("has # charm slot", StringComparison.Ordinal)) return "charm slots";
            if (l == "#% increased amount recovered") return "extra recovery"; m = Regex.Match(s, @"^#% increased maximum (Life|Mana|Energy Shield)$"); if (m.Success) return "increased " + m.Groups[1].Value.ToLowerInvariant(); m = Regex.Match(s, @"Added (?:maximum )?(\w+) Damage (?:equal to #% of maximum (\w+)|(per Player Level))$", RegexOptions.IgnoreCase); if (m.Success) return m.Groups[2].Success ? m.Groups[2].Value.ToLowerInvariant() + " as " + m.Groups[1].Value.ToLowerInvariant() + " damage" : m.Groups[1].Value.ToLowerInvariant() + " damage per level";
            s = Regex.Replace(s, @"^(?:[+-]?#%? (?:to |increased |more |chance to )?|Adds # to # |Gain #% of )", ""); s = Regex.Replace(s, @"# to #|[+-]?#%?", "").Replace("  ", " ").Trim(); if (s.StartsWith("maximum ", StringComparison.Ordinal)) s = s.Substring(8); if (s != "Strength" && s != "Dexterity" && s != "Intelligence" && s != "Spirit") s = s.ToLowerInvariant();
            s = s.Replace('\'', '’'); if (s.Length > 40) { int cut = s.LastIndexOf(' ', 38); s = s.Substring(0, cut > 10 ? cut : 38) + "…"; } return s;
        }
        string Noun(string place, Item i)
        {
            switch (place)
            {
                case "Weapon": case "Weapon set 2": return i == null || i.Class.Length == 0 ? "weapon" : Family(i.Class); case "Offhand": case "Offhand set 2": return i == null || i.Class.Length == 0 ? "off hand" : Family(i.Class); case "Chest": return "chest"; case "Life flask": case "Mana flask": return place.ToLowerInvariant();
            }
            return Regex.Replace(place, @" \d$", "").ToLowerInvariant();
        }
        /// <summary>"Compared with your gloves from Path of Building, 2 days ago". For a name without rolls: "You wear Agnar, seen in your inventory, 3 minutes ago".</summary>
        string Against(Seat s)
        {
            if (s.Ticked != null) return v.Against = "You ticked “" + StepOf(s.Ticked).Do + "”, " + Ago(s.Mark.At); if (s.Dim) return v.Against = (s.Worn.Name.Length > 0 ? "You wear " + s.Worn.Title : s.Worn.Base.Length > 0 && !Pair(s.Place) ? "You wear " + One(s.Worn.Title) : "Your " + Noun(s.Place, s.Worn) + (Pair(s.Place) ? " aren’t" : " isn’t") + " read yet") + ", " + Where(s.Source.From, s.Source.At, "your inventory");
            if (s.Worn == null) return v.Against = !s.Empty ? "I don’t know what you wear there yet" : s.Source != null ? "Nothing there yet, " + Where(s.Source.From, s.Source.At, "your inventory") : "You had nothing there (" + Sources.Pob + ", " + Ago(me.PobAt) + ")";
            bool two = !Item.OneHand(item.Class) && item.Slot.EndsWith("1", StringComparison.Ordinal) && seats.FindAll(delegate(Seat x) { return x.Worn != null && !x.Dim && !(Fills(x) && Named(x.Want)); }).Count > 1;
            return v.Against = "Compared with your " + (two ? "weaker " : "") + Noun(s.Place, s.Worn) + " " + Where(s.Source.From, s.Source.At, "your inventory") + (s.Source.At != DateTime.MinValue && (now - s.Source.At).TotalDays >= 7 ? " (old)" : "");
        }
        string Seen(Seat s) { return s.Ticked != null ? Against(s) : v.Against = s.Source == null ? "" : First((s.Source.From == Sources.Screen ? "" : "known ") + Where(s.Source.From, s.Source.At, "your inventory")); }
        /// <summary>"from Path of Building, 2 days ago", "seen in your inventory, 3 minutes ago".</summary>
        string Where(string from, DateTime at, string window) { return (from == Sources.Screen ? "seen in " + window : from == Sources.You ? "typed by you" : from.Length == 0 ? "from an unknown place" : "from " + from) + ", " + Ago(at); }
        string Ago(DateTime t)
        {
            if (t == DateTime.MinValue) return "age unknown"; double m = (now - t).TotalMinutes; if (m < 2) return "just now"; int n = (int)Math.Round(m < 90 ? m : m < 36 * 60 ? m / 60 : m / 1440);
            return (n + (m < 90 ? " minutes" : m < 36 * 60 ? " hours" : " days") + " ago").Replace(' ', '\u00A0');      // stays together at the end of a line
        }
        /// <summary>The seller's price against the most the build would pay. Only when both are in the same money.</summary>
        string Money(Wear w)
        {
            Match a = Regex.Match(item.Price, @"^([\d.,]+)\s+(div|ex|chaos)"), b = Regex.Match(w.Price, @"([\d.]+)\s+(div|ex|chaos)"); if (!a.Success || !b.Success || a.Groups[2].Value != b.Groups[2].Value) return ""; double x = ItemText.Num(a.Groups[1].Value), y = ItemText.Num(b.Groups[1].Value);
            return (x <= y ? "The price is fine" : "Too expensive") + ": the build pays " + w.Price;
        }
    }
}
