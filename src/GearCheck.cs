using System;
using System.Collections.Generic;

namespace BuildGuide
{
    /// <summary>Right: he wears what the build wants. Fine: something else, but no mistake: already the next one, or he can't use the wanted one yet. Wrong: something else. Empty: nothing. Lacks: the right kind, but a stat or a rune it needs is missing or too low. Unread: something is there, but nobody has read its stats. Unknown: never seen. Free: the build wants nothing there now.</summary>
    enum GearState { Unknown, Right, Fine, Wrong, Empty, Lacks, Unread, Free }
    /// <summary>One slot: what the build wants there now, what he wears, and what that means. Word: "Done", "Wrong item", "Empty", "Fire resistance too low", "Not read yet". Line: one short sentence more. Rows: the stats the build asks for, with his.</summary>
    sealed class GearReport
    {
        public string Slot = "", Word = "", Line = "", From = ""; public Wear Want; public Item Have; public GearState State; public bool Has; public Tone Tone; public List<VerdictRow> Rows = new List<VerdictRow>();      // Want: rings, charms and jewels can lie in any order, so this is the wish that belongs to the thing in this place. When State is Right he has fulfilled exactly this one
        public DateTime At, Seen;                      // At, From: how old his item's text (or his tick) is, and where it came from. Seen: when a picture last showed the slot, MinValue: never
        public string Id = "", Do = "", Why = ""; public int Rank;      // only for notices. Id: stays the same as long as the thing does. Rank: 0 is the most important
    }

    /// <summary>Compares what he wears with what the build wants now.</summary>
    static class GearCheck
    {
        // ---- a picture of the inventory ------------------------------------------------------------------------------------
        /// <summary>What a picture shows in one place: a unique by its name, another thing by the names of all bases that look like it, or nothing.</summary>
        sealed class Sight { public string Unique = ""; public string[] Bases = { }; public bool Nothing { get { return Unique.Length == 0 && Bases.Length == 0; } } }
        static readonly string[][] Groups = { new string[] { "Ring 1", "Ring 2", "Ring 3" }, new string[] { "Charm 1", "Charm 2", "Charm 3" }, new string[] { "Coin 1", "Coin 2" }, new string[] { "Weapon", "Offhand", "Weapon set 2", "Offhand set 2" } };      // things that can change places

        /// <summary>Takes over what a picture of the inventory shows: put on, taken off, something else now. Only slots the reader is certain about change anything. Returns what is new, for the diary.</summary>
        public static List<string> Merge(Character me, Seen s, Build build, DateTime at)
        {
            List<string> news = new List<string>(); Dictionary<string, Sight> seen = new Dictionary<string, Sight>(); if (s == null) return news;
            foreach (KeyValuePair<string, string> p in s.Worn) seen[p.Key] = new Sight { Unique = p.Value }; foreach (KeyValuePair<string, string> p in s.Bases) if (!seen.ContainsKey(p.Key) && p.Value.Length > 0) seen[p.Key] = new Sight { Bases = p.Value.Split('|') };
            foreach (string x in s.Empty) if (!seen.Remove(x)) seen[x] = new Sight(); foreach (string x in s.Unsure) seen.Remove(x);      // two answers for one place are none
            foreach (string set in new string[] { "", " set 2" }) BothHands(me, seen, build, "Weapon" + set, "Offhand" + set, news);
            foreach (string x in s.Unsure)      // something is there: that ends "empty", but it is no reason to forget what was known
            {
                if (me.Gear.ContainsKey(x) || me.Bases.ContainsKey(x) || x.StartsWith("Offhand", StringComparison.Ordinal) && TwoHander(me, seen, x.Replace("Offhand", "Weapon"), build)) continue; if (me.Empty.Remove(x)) news.Add(x + ": something on"); me.Bases[x] = ""; me.LookedAt[x] = me.WornAt = at;
            }
            if (seen.Count == 0) return news; me.WornAt = at; Dictionary<string, string> before = new Dictionary<string, string>(); foreach (string slot in seen.Keys) before[slot] = Name(me, slot); Dictionary<string, string> bases = new Dictionary<string, string>(me.Bases);
            HashSet<string> done = new HashSet<string>(); foreach (string slot in new List<string>(seen.Keys)) { if (done.Contains(slot)) continue; string first = slot; string[] g = Array.Find(Groups, delegate(string[] x) { return Array.IndexOf(x, first) >= 0; }) ?? new string[] { slot }; foreach (string x in g) done.Add(x); Sort(me, seen, g, build, at); }
            foreach (string slot in Slots.All)
            {
                if (!seen.ContainsKey(slot)) continue; me.LookedAt[slot] = at; string was = before[slot], now = Name(me, slot), a, b; bases.TryGetValue(slot, out a); me.Bases.TryGetValue(slot, out b); if (was == now && (a == b || a == null || b == null) || was == null && now.Length == 0) continue;
                news.Add(slot + ": " + (string.IsNullOrEmpty(was) ? now + (was == null ? "" : " on") : now.Length == 0 ? was + " off" : was + " off, " + now + " on"));
            }
            return news;
        }
        /// <summary>He says that he wears it, or pressed Ctrl+C on it while it was on him.</summary>
        public static void Wear(Character me, string slot, Item i, string from, DateTime at)
        {
            Worn w = new Worn(), old; w.Slot = slot; w.Text = i.Raw; w.From = from; w.At = at; if (me.Gear.TryGetValue(slot, out old) && !Alike(ItemText.Parse(old.Text), i)) Away(me, old); me.Off.RemoveAll(delegate(Worn x) { Item o = ItemText.Parse(x.Text); return Alike(o, i) && (x.Text == i.Raw || o.NameOnly || i.Rarity != "Unique"); });
            foreach (string x in Mates(slot)) if (x != slot && i.Rarity == "Rare" && me.Gear.TryGetValue(x, out old) && old.Text == i.Raw) me.Gear.Remove(x); me.Gear[slot] = w; me.Empty.Remove(slot); me.Bases.Remove(slot);      // the same rare thing can't be in two places: he has moved it
        }
        /// <summary>The same thing, as far as its name tells. A rare one keeps its name also when a Monk puts it on and its base changes.</summary>
        static bool Alike(Item a, Item b) { return a != null && b != null && a.Slot == b.Slot && (a.Rarity == "Unique") == (b.Rarity == "Unique") && (a.Name.Length > 0 ? Same(a.Name, b.Name) : b.Name.Length == 0 && a.Base == b.Base); }
        /// <summary>What he took off. A name alone is worth remembering once.</summary>
        static void Away(Character me, Worn w)
        {
            Item i = ItemText.Parse(w.Text); if (i == null) return; me.Off.RemoveAll(delegate(Worn x) { Item o = ItemText.Parse(x.Text); return o == null || o.NameOnly && Alike(o, i); }); if (i.NameOnly && me.Off.Exists(delegate(Worn x) { return Alike(ItemText.Parse(x.Text), i); })) return; me.Off.Insert(0, w); if (me.Off.Count > 24) me.Off.RemoveRange(24, me.Off.Count - 24);
        }

        /// <summary>A weapon for two hands leaves no room in the other one. The game draws its shadow there, and that is no item.</summary>
        static void BothHands(Character me, Dictionary<string, Sight> seen, Build build, string main, string off, List<string> news)
        {
            if (!TwoHander(me, seen, main, build)) return; Sight m, o; Worn w; seen.TryGetValue(main, out m); seen.TryGetValue(off, out o); me.Gear.TryGetValue(main, out w); Item known = w == null ? null : ItemText.Parse(w.Text);
            if (m == null) { if (o != null && (o.Nothing || Fits(known, o, main, me))) seen.Remove(off); return; }      // only the shadow of the weapon he is known to hold
            seen.Remove(off); string was = Name(me, off); if (!string.IsNullOrEmpty(was)) news.Add(off + ": " + was + " off"); if (me.Gear.TryGetValue(off, out w)) { Away(me, w); me.Gear.Remove(off); } me.Bases.Remove(off); me.Empty.Remove(off);
        }
        static bool TwoHander(Character me, Dictionary<string, Sight> seen, string main, Build build)
        {
            Sight m; Worn w; Item i = me.Gear.TryGetValue(main, out w) ? ItemText.Parse(w.Text) : null; string cls = seen.TryGetValue(main, out m) ? Kind(me, m, build) : i == null ? "" : i.Class; return Item.TwoHands(cls) && cls != "Bow";
        }
        static string Kind(Character me, Sight s, Build build)
        {
            if (s.Bases.Length > 0) { Game.BaseInfo b = Game.Base(s.Bases[0]); return b == null ? "" : b.Class; } if (build != null) foreach (Wear w in build.Gear) if (w.Unique && Same(w.Name, s.Unique) && Game.Base(w.Base) != null) return Game.Base(w.Base).Class;
            foreach (Worn w in new List<Worn>(me.Gear.Values)) { Item i = ItemText.Parse(w.Text); if (i != null && i.Rarity == "Unique" && Same(i.Name, s.Unique)) return i.Class; } return "";
        }

        /// <summary>One group of places that can change places. The text of an item stays with it: first where it was, then where it went, then things he had on before.</summary>
        static void Sort(Character me, Dictionary<string, Sight> seen, string[] group, Build build, DateTime at)
        {
            Dictionary<string, Worn> had = new Dictionary<string, Worn>(), now = new Dictionary<string, Worn>(); Dictionary<string, Item> items = new Dictionary<string, Item>(); foreach (string p in group) { Worn w; if (seen.ContainsKey(p) && me.Gear.TryGetValue(p, out w)) { had[p] = w; items[p] = ItemText.Parse(w.Text); } }
            foreach (string p in group) if (had.ContainsKey(p) && Fits(items[p], seen[p], p, me)) { Worn full = items[p].NameOnly ? Before(me, group, seen, now, p) : null; now[p] = full ?? had[p]; had.Remove(p); }
            foreach (string p in group)
            {
                Sight s; if (!seen.TryGetValue(p, out s) || now.ContainsKey(p) || s.Nothing) continue; string from = Array.Find(group, delegate(string q) { return had.ContainsKey(q) && Fits(items[q], s, p, me); }); if (from != null) { now[p] = had[from]; had.Remove(from); continue; }
                Worn old = Before(me, group, seen, now, p); if (old != null) { now[p] = old; continue; }
                if (s.Unique.Length > 0) { string kind = null; foreach (Wear w in build.Gear) if (w.Unique && Same(w.Name, s.Unique)) kind = kind == null || kind == w.Base ? w.Base : ""; now[p] = new Worn { Text = "Rarity: Unique\n" + s.Unique + "\n" + kind, From = Sources.Screen, At = at }; }      // the same unique can come on two bases: then nobody knows which
            }
            foreach (Worn w in had.Values) Away(me, w);
            foreach (string p in group)
            {
                Sight s; Worn w; if (!seen.TryGetValue(p, out s)) continue; me.Gear.Remove(p); me.Empty.Remove(p); me.Bases.Remove(p); if (now.TryGetValue(p, out w)) { w.Slot = p; me.Gear[p] = w; } if (s.Nothing) me.Empty.Add(p); else if (s.Bases.Length > 0) me.Bases[p] = string.Join("|", s.Bases);
            }
        }
        /// <summary>The text of something he had on before and that is there again. Two that look the same, and only one of them is on: then nobody knows which one it is.</summary>
        static Worn Before(Character me, string[] group, Dictionary<string, Sight> seen, Dictionary<string, Worn> now, string slot)
        {
            Sight s = seen[slot]; List<Worn> l = me.Off.FindAll(delegate(Worn w) { if (Array.IndexOf(group, w.Slot) < 0) return false; Item i = ItemText.Parse(w.Text); return i != null && !i.NameOnly && Fits(i, s, slot, me); }); if (l.Count == 0) return null;
            int on = 0; foreach (string p in group) if (!now.ContainsKey(p) && seen.ContainsKey(p) && seen[p].Unique == s.Unique && string.Join("|", seen[p].Bases) == string.Join("|", s.Bases)) on++; if (l.Count > on && !l.TrueForAll(delegate(Worn w) { return w.Text == l[0].Text; })) return null; Worn best = l.Find(delegate(Worn w) { return w.Slot == slot; }) ?? l[0]; me.Off.Remove(best); return best;
        }
        /// <summary>This item can be what the picture shows.</summary>
        static bool Fits(Item i, Sight s, string slot, Character me)
        {
            if (i == null || s.Nothing) return false; bool unique = i.Rarity == "Unique"; if (s.Unique.Length > 0) return unique && Same(i.Name, s.Unique); if (slot == "Gloves" && Game.BaseClass(me.Class) == "Monk" && Array.Exists(s.Bases, delegate(string b) { return b == "Fists of Stone" || b == "Gauze Wraps"; })) return true;      // a Monk's gloves all look like this once he has Way of the Stonefist
            string mine = Core(i.Base); return !unique && mine.Length > 0 && Array.Exists(s.Bases, delegate(string b) { return Core(b) == mine; });
        }
        static string Core(string b) { return b.Replace("Runeforged ", "").Replace("Runemastered ", "").Replace("Superior ", ""); }
        static bool Same(string a, string b) { return a.Replace('’', '\'').Equals(b.Replace('’', '\''), StringComparison.OrdinalIgnoreCase); }
        /// <summary>For the diary: what is in this place. "": nothing, null: nobody knows.</summary>
        static string Name(Character me, string slot)
        {
            Worn w; string b; if (me.Gear.TryGetValue(slot, out w)) { Item i = ItemText.Parse(w.Text); if (i != null) return i.Title; } if (me.Bases.TryGetValue(slot, out b)) { List<string> l = ItemCheck.Bases(b, me.Level); return b.Length == 0 ? "something" : l.Count == 1 ? l[0] : "something else"; } return me.Empty.Contains(slot) ? "" : null;
        }

        // ---- the slots --------------------------------------------------------------------------------------------------------
        [ThreadStatic] static Guide last; [ThreadStatic] static long stamp; [ThreadStatic] static List<GearReport> all;      // each thread its own: a repaired build is tried out in the background
        /// <summary>All slots in the order of Slots.All. Kept until something changes, so a page may ask as often as it likes.</summary>
        public static List<GearReport> All(Guide guide)
        {
            Character me = guide.Me; long h = 17 + guide.BuildLevel; Action<long> add = delegate(long x) { h = h * 1000003 + x; }; add(me.Level); add(me.Class.Length); add(me.WornAt.Ticks); add(me.PobAt.Ticks); add(me.Points.Count); add(me.Refunds.Count); add(me.Off.Count); foreach (Worn w in me.Gear.Values) { add(w.At.Ticks); add(w.Text.GetHashCode()); add(w.Slot.GetHashCode()); } foreach (string s in me.Empty) add(s.GetHashCode()); foreach (KeyValuePair<string, string> p in me.Bases) add(p.Key.GetHashCode() * 31L + p.Value.GetHashCode()); foreach (KeyValuePair<string, Mark> p in me.Marks) if (p.Key.StartsWith("gear:", StringComparison.Ordinal) || p.Key.StartsWith("p:", StringComparison.Ordinal)) add(p.Key.GetHashCode() + p.Value.At.Ticks + (p.Value.Skipped ? 1 : 0)); foreach (KeyValuePair<string, Known> p in me.Stats) add(p.Key.GetHashCode() + (long)(p.Value.Value * 100));
            if (all != null && last == guide && stamp == h) return all; List<GearReport> l = Judgement.Reports(guide, ItemCheck.Clock()); last = guide; stamp = h; return all = l;
        }
        public static GearReport Of(string slot, Guide guide) { return All(guide).Find(delegate(GearReport r) { return r.Slot == slot; }) ?? new GearReport { Slot = slot }; }

        /// <summary>What is worth telling him now, most important first: an empty slot that was filled before, a wrong item although he has the right one, a stat that is far too low, a rune that is missing. Never something that only costs a lot of money, and nothing that stands on the list of steps anyway.</summary>
        public static List<GearReport> Notices(Guide guide)
        {
            List<GearReport> l = guide.Fits ? All(guide).FindAll(delegate(GearReport r) { return r.Id.Length > 0; }) : new List<GearReport>(); l.Sort(delegate(GearReport a, GearReport b) { int c = a.Rank.CompareTo(b.Rank); return c != 0 ? c : Array.IndexOf(Slots.All, a.Slot).CompareTo(Array.IndexOf(Slots.All, b.Slot)); }); for (int i = l.Count - 1; i > 0; i--) if (l.FindIndex(delegate(GearReport r) { return r.Do == l[i].Do; }) < i) l.RemoveAt(i); return l;      // both weapon sets, both rings: once is enough
        }
        /// <summary>The places a thing from this one can also be in.</summary>
        public static string[] Mates(string slot) { return Array.Find(Groups, delegate(string[] x) { return Array.IndexOf(x, slot) >= 0; }) ?? new string[] { slot }; }
    }

    /// <summary>The part that looks at what he wears already.</summary>
    sealed partial class Judgement
    {
        static readonly string[][] Together = { new string[] { "Weapon", "Offhand" }, new string[] { "Weapon set 2", "Offhand set 2" }, new string[] { "Helmet" }, new string[] { "Chest" }, new string[] { "Gloves" }, new string[] { "Boots" }, new string[] { "Belt" }, new string[] { "Amulet" }, new string[] { "Ring 1", "Ring 2", "Ring 3" }, new string[] { "Charm 1", "Charm 2", "Charm 3" }, new string[] { "Life flask" }, new string[] { "Mana flask" }, new string[] { "Coin 1", "Coin 2" }, new string[] { "Jewel 1", "Jewel 2", "Jewel 3", "Jewel 4", "Jewel 5", "Jewel 6" } };
        public static List<GearReport> Reports(Guide guide, DateTime now)
        {
            List<GearReport> l = new List<GearReport>(); foreach (string[] g in Together)
            {
                Judgement j = new Judgement(new Item(), guide, now); foreach (string p in g) j.seats.Add(j.Sit(p)); if (g[0].StartsWith("Weapon", StringComparison.Ordinal) ? j.seats.TrueForAll(delegate(Seat x) { return x.Worn != null && Item.OneHand(x.Worn.Class); }) : g.Length > 1) j.Match();      // every wish goes to the place that has it already
                foreach (Seat s in j.seats) l.Add((s.Worn == null ? j : new Judgement(s.Worn, guide, now)).Report(s));
            }
            return l;
        }
        GearReport r;
        GearReport As(GearState state, Tone tone, string word, string line) { r.State = state; r.Tone = tone; r.Word = word; r.Line = line; return r; }
        GearReport Report(Seat s)
        {
            Wear w = s.Want; r = new GearReport(); r.Slot = s.Place; r.Want = w; r.Have = s.Worn; me.LookedAt.TryGetValue(s.Place, out r.Seen); if (s.Ticked != null) { r.At = s.Mark.At; r.From = s.Mark.From; } else if (s.Source != null) { r.At = s.Source.At; r.From = s.Source.From; } else if (s.Empty) { r.At = me.PobAt; r.From = Sources.Pob; }
            bool off = s.Place.StartsWith("Offhand", StringComparison.Ordinal), other = s.Place.EndsWith("set 2", StringComparison.Ordinal); if (off && s.Worn == null && HoldsTwoHander(s.Place) && (w == null || Game.Base(w.Base) == null || Game.Base(w.Base).Class != "Quiver")) return As(GearState.Free, Tone.Info, w == null ? "Not needed now" : "No room", "Both hands are on your " + Noun(other ? "Weapon set 2" : "Weapon", Sit(other ? "Weapon set 2" : "Weapon").Worn));
            if (s.Worn == null) return Bare(s, w); if (!s.Dim && w != null) { Rows(w, item); r.Rows = v.Rows; } Wear next = Next(s);
            if (w != null && w.Loose && next == null && Wrong().Length == 0) return Loosely(s, w);
            string soon = next == null ? "" : "The build wants " + (Pair(next) ? "them" : "it"); Step first = next == null || next.After.Length == 0 || next.Level > stage ? null : guide.StepOf(next.After); if (next != null) soon = first != null && guide.StateOf(first) != State.Done ? After(first, soon) : soon + " " + When(next); if (w == null) return next != null ? As(GearState.Fine, Tone.Good, "Already the next one", soon) : As(GearState.Free, Tone.Info, "Not needed now", ""); Wear fit = s.Wants.Find(delegate(Wear x) { return Is(x, item) && Missing(x, item) == null || !Named(x) && !s.Dim && Good(x, item); });
            if (fit != null) { if (fit != w) { r.Want = fit; r.Rows.Clear(); if (!s.Dim) Rows(fit, item); } return Fitting(s, fit); } if (item.Slot.EndsWith("flask", StringComparison.Ordinal) && !w.Unique && !Musts(w) && Game.Base(w.Base) != null) return Heals(item) >= Game.Base(w.Base).Heals ? As(GearState.Right, Tone.Good, "Done", "") : As(GearState.Wrong, Tone.Step, "Old one", "The build wants " + Nice(w)); if (next != null) return As(GearState.Fine, Tone.Good, "Already the next one", soon); if (s.Dim && item.Rarity.Length == 0 && (item.Raw.Length == 0 || !Named(w) && Wrong().Length == 0)) return As(GearState.Unread, Tone.Info, "Not read yet", Read(s.Place));
            string cant = Cant(w); if (cant.Length > 0) return As(GearState.Fine, Tone.Info, "Fine for now", cant); string set = OtherSet(s); if (set.Length > 0) { As(GearState.Wrong, Tone.Warning, "Wrong weapon set", set); return Tell(1, "set", "Change your two weapon sets", w); }
            if (w.Unique && Is(w, item)) { As(GearState.Lacks, Tone.Warning, "Not the right copy", Lacks(Missing(w, item))); return r; } string wants = "The build wants " + Nice(w); if (Free(w)) return As(GearState.Fine, Tone.Info, "Fine for now", "Any good one works, best is " + Nice(w));
            string wrong = Wrong(); bool past = !Called(w.Base, item.Base) && build.Gear.Exists(delegate(Wear x) { return x.Level < w.Level && Named(x) && Is(x, item) && Array.IndexOf(GearCheck.Mates(s.Place), x.Slot) >= 0; }); if (wrong.Length > 0) { As(GearState.Wrong, Tone.Warning, "Wrong weapon", wrong); return Owned(s, w); }
            if (Named(w) || past) { As(GearState.Wrong, past || item.Rarity == "Rare" || item.Rarity == "Magic" ? Tone.Step : Tone.Warning, past ? "Old one" : "Wrong item", wants); return Owned(s, w); } return TooLow(s, w);
        }
        /// <summary>Nothing there, or nobody has seen it yet.</summary>
        GearReport Bare(Seat s, Wear w)
        {
            if (s.Ticked != null) return As(GearState.Right, Tone.Good, "Done", s.Mark.From == Sources.You ? "You ticked it" : ""); if (w == null) return As(GearState.Free, Tone.Info, "Not needed now", ""); bool hidden = s.Place == "Ring 3" || s.Place.StartsWith("Jewel", StringComparison.Ordinal) || s.Place.StartsWith("Coin", StringComparison.Ordinal);
            if (!s.Empty) return As(GearState.Unknown, Tone.Info, "Not seen yet", hidden ? "Press Ctrl+C on it once" : me.WornAt == DateTime.MinValue ? "Open your inventory once" : "I couldn’t see it in your inventory yet"); string cant = Cant(w); As(GearState.Empty, cant.Length > 0 ? Tone.Info : w.Must ? Tone.Warning : Tone.Step, "Empty", cant.Length > 0 ? cant : "The build wants " + Nice(w));
            Worn had = null, right = null; foreach (Worn x in me.Off) { if (Array.IndexOf(GearCheck.Mates(s.Place), x.Slot) < 0) continue; Item i = ItemText.Parse(x.Text); if (i == null) continue; had = had ?? x; if (right == null && (Is(w, i) || !Named(w) && Good(w, i))) right = x; }
            if (had == null || s.Source == null || s.Source.From != Sources.Screen) return r; string what = ItemText.Parse((right ?? had).Text).Title; r.Line = "Put " + what + " back on, or something better"; r.Tone = Tone.Warning; string noun = Noun(s.Place, null); return Tell(0, "empty", noun == "weapon" ? "You hold no weapon" : "Your " + noun + (Pair(s.Place) ? " are off" : noun == "off hand" ? " is empty" : " slot is empty"), w);
        }
        /// <summary>It is what the build wants there. Is it good enough, and are its runes in?</summary>
        GearReport Fitting(Seat s, Wear w)
        {
            if (s.Dim)      // only its name or its base
            {
                if (item.Rarity == "Unique" && w.Stats.Exists(delegate(Stat x) { return x.Sure && x.Must; })) return As(GearState.Unread, Tone.Info, "Not read yet", "Not every one is right. " + Read(s.Place)); return As(GearState.Right, Tone.Good, "Done", item.Rarity == "Unique" && Musts(w) ? "Right item. Its stats aren’t read yet" : Better(s, w));
            }
            if (!Good(w, item)) return TooLow(s, w); string rune = RuneTip(s); Step t = StepOf(s.RunePlan); Mark m; if (rune.Length > 0 && (t == null || !me.Marks.TryGetValue(t.Id, out m) || m.From != Sources.You || s.Source == null || m.At <= s.Source.At))      // his own word is newer than the text: he has put them in since
            {
                As(GearState.Lacks, Tone.Step, rune.IndexOf("socket", StringComparison.Ordinal) >= 0 ? "No socket for a rune" : "Rune missing", rune); return t != null && guide.StateOf(t) == State.Done ? Tell(3, "rune", "Your " + Noun(s.Place, item) + (Pair(s.Place) ? " lack a rune" : " lacks a rune"), w) : r;
            }
            return As(GearState.Right, Tone.Good, "Done", Better(s, w));
        }
        /// <summary>A guide that only says which stats to look for: how many of them are on it.</summary>
        GearReport Loosely(Seat s, Wear w)
        {
            if (s.Dim) return w.Enough(item) ? As(GearState.Right, Tone.Good, "Done", "The base of the guide. " + Read(s.Place) + " to check the stats") : As(GearState.Unread, Tone.Info, "Not read yet", Read(s.Place) + ". Then I compare the stats, the base isn’t important");
            List<Stat> no = w.Without(item); int all = w.Stats.Count, has = all - no.Count; string count = has + " of " + all + (all == 1 ? " stat" : " stats"), more = no.Count == 0 ? "" : "Look for: " + string.Join(", ", no.ConvertAll<string>(delegate(Stat x) { return x.Words.TrimStart('+', ' '); }).ToArray()); return w.Enough(item) ? As(GearState.Right, Tone.Good, "Done", (Pair(w) ? "They have " : "It has ") + count + (more.Length > 0 ? ". Even better with: " + more.Substring(10) : "")) : As(GearState.Lacks, Tone.Step, count, more);
        }
        /// <summary>He wears an older entry that is still fine, Foxshade next to The Wanderer.</summary>
        static string Better(Seat s, Wear w) { return w == s.Want ? "" : First(Nice(s.Want)) + " is better" + (s.Want.Price.Length > 0 ? ": " + s.Want.Price : ""); }
        /// <summary>The right kind, but not good enough: the stat that is furthest away counts.</summary>
        GearReport TooLow(Seat s, Wear w)
        {
            Stat worst = null; double least = 2; foreach (Stat x in w.Stats) { if (!x.Must || !Short(w, x, item)) continue; double k = item.Value(x.Text) / (x.Min > 0 ? x.Min : 1); if (k < least) { least = k; worst = x; } } if (worst == null) return As(GearState.Right, Tone.Good, "Done", "");
            string name = First(Label(worst.Text)), line = Low(worst, item); double has = item.Value(worst.Text); string word = line.StartsWith("It lacks “", StringComparison.Ordinal) ? "" : Counted(name.ToLowerInvariant()) ? Some(worst.Min - has, name.ToLowerInvariant()).Replace(" skill level", " level") + " missing" : has == 0 ? name + " missing" : name.Length > 20 ? name + " low" : name + " too low"; if (word.Length == 0 || word.Length > 28) word = has > 0 ? "A stat is too low" : "A stat is missing"; As(GearState.Lacks, least < 0.5 ? Tone.Warning : Tone.Step, word, line); Step t = StepOf(w);
            return least < 0.5 && w.Must && !Dear(w) && t != null && guide.StateOf(t) == State.Done ? Tell(2, "low", "Get " + (Pair(w) ? "better " : "a better ") + Noun(s.Place, item), w) : r;
        }
        /// <summary>He wears something else. When he has the right one already, that is worth a word.</summary>
        GearReport Owned(Seat s, Wear w)
        {
            Step t = StepOf(w); bool has = me.Off.Exists(delegate(Worn x) { Item i = ItemText.Parse(x.Text); return i != null && Array.IndexOf(GearCheck.Mates(s.Place), x.Slot) >= 0 && (Is(w, i) || !Named(w) && Good(w, i)); }) || t != null && me.Marks.ContainsKey(t.Id) && !me.Marks[t.Id].Skipped; r.Has = has; if (!has) return r; if (item.Rarity != "Unique") r.Tone = Tone.Info; return Tell(1, "wrong", "Put " + Nice(w) + " on", w, "You have it, but you wear " + (item.Title.Length > 0 ? item.Title : "something else"));      // a rare thing instead of the unique: he will have thought about it
        }
        GearReport Tell(int rank, string kind, string what, Wear w, string line = null) { r.Rank = rank; r.Id = "gear:" + r.Slot + ":" + kind + ":" + w.Id; r.Do = what; r.Why = line ?? r.Line; if (r.Tone == Tone.Step) r.Tone = Tone.Info; return r; }
        /// <summary>The next entry of the build for this place, when he wears it already. A much later one, or one for another place, doesn't count.</summary>
        Wear Next(Seat s)
        {
            string[] places = Array.IndexOf(Hands, s.Place) >= 0 ? new string[] { s.Place } : GearCheck.Mates(s.Place); int at = 999; foreach (Wear x in build.Gear) if (Array.IndexOf(places, x.Slot) >= 0 && !x.RuneOnly && Later(x)) at = Math.Min(at, x.Level);
            return build.Gear.Find(delegate(Wear x) { return x.Level == at && Array.IndexOf(places, x.Slot) >= 0 && !x.RuneOnly && Later(x) && (Is(x, item) && Missing(x, item) == null || !Named(x) && !item.NameOnly && Musts(x) && Good(x, item) && (item.Slot != "Weapon" && item.Slot != "Offhand" || Game.Base(x.Base) != null && Family(Game.Base(x.Base).Class) == Family(item.Class))); });
        }
        /// <summary>"Hover it and press Ctrl+C".</summary>
        static string Read(string slot) { return Pair(slot) ? "Hover them and press Ctrl+C" : "Hover it and press Ctrl+C"; }
        /// <summary>Why he can't put it on yet, as far as his numbers are known.</summary>
        string Cant(Wear w)
        {
            if (w.NeedLevel > level) return First(Nice(w)) + " needs level " + w.NeedLevel; if (w.Slot == "Gloves" && Fists.Has(guide, item.Slot == "Gloves" ? item : null)) return ""; int[] need = { w.Str, w.Dex, w.Int }; for (int i = 0; i < 3; i++) { Known k; if (me.Stats.TryGetValue(Attributes[i].Substring(0, 3).ToLowerInvariant(), out k) && k.Value < need[i]) return First(Nice(w)) + " needs " + need[i] + " " + Attributes[i] + ", you have " + Number(k.Value); } return "";
        }
        /// <summary>The build wants this weapon, but in the other set.</summary>
        string OtherSet(Seat s)
        {
            if (Array.IndexOf(Hands, s.Place) < 0) return ""; bool second = s.Place.EndsWith("set 2", StringComparison.Ordinal); foreach (string p in second ? new string[] { "Weapon", "Offhand" } : new string[] { "Weapon set 2", "Offhand set 2" }) { Wear x = At(p); if (x != null && (Is(Main(x), item) || !Named(Main(x)) && !item.NameOnly && Good(Main(x), item))) return First(item.Title) + " belongs in weapon set " + (second ? 1 : 2); } return "";
        }
        /// <summary>Costs divine orbs: then he knows himself when he wants to buy it.</summary>
        static bool Dear(Wear w) { return w.Price.IndexOf(" div", StringComparison.Ordinal) >= 0; }
    }
}
