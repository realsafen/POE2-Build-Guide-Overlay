using System;
using System.Collections.Generic;

namespace BuildGuide
{
    /// <summary>
    /// The second half of Roster: what a picture of the game says about who is being played.
    ///
    /// After a login the log often doesn't say at once who it is. In a town it is a guess until he goes up a level or enters an area only one of them knows, and he can open his inventory long before that.
    /// So as long as it isn't sure, every picture is compared with what was known about his characters before this login. What fits the expected one is taken over, and when it can't be anybody else it is sure from then on.
    /// What speaks against him waits: nothing is taken over and nothing is said. When it fits another one of his instead, that one is shown.
    /// Pictures that wait, and those that went to the wrong one, go to the right one as soon as the log, a picture or the player says who it is. When that never gets clear before the next login, they are thrown away, and what they did to somebody is taken back.
    /// </summary>
    sealed partial class Roster
    {
        /// <summary>One picture since the login. His: who got what it shows, null as long as it waits.</summary>
        sealed class Glance { public DateTime At; public Seen S; public Character His; }
        readonly List<Glance> glances = new List<Glance>();
        /// <summary>How a picture fits a character. Same: things he is known to have. Other: places where he is known to have something else. Gone: levels since he was looked at last, by then he can wear other things. Never: nobody of his level can have this.</summary>
        sealed class Tally
        {
            public int Same, Other, Gone; public bool Never;
            public bool Fits { get { return !Never && Same >= 3 && Same >= Other; } }
            public bool Against { get { return Quite || Gone < 2 && Other >= 3 && Same < Other; } }
            /// <summary>Nearly everything is different.</summary>
            public bool Quite { get { return Never || Gone < 8 && Other >= 5 && Same * 4 < Other; } }
        }

        /// <summary>May what this picture shows be taken over for Current? Ask before each one, and look at Current afterwards: it changes in here when the picture shows that it is another one of his. False: take over nothing and say nothing, the picture waits in here (see Waiting).</summary>
        public bool Shown(Seen s, DateTime at)
        {
            if (s == null || Current == null || !more.ContainsKey(Current)) return true; bool his = now != null && now.Sure ? now.Who == Current : Judge(s, at); if (now != null && now.Firm && his) { Looked(Current); return true; }
            if (glances.Count >= 40) glances.RemoveAt(0); glances.Add(new Glance { At = at, S = s, His = his ? Current : null }); if (his) Looked(Current); else if (now == null || !now.Sure) { Current.Shown.RemoveAll(IsOdd); Current.Shown.Add(Character.Odd + Json.Time(at)); dirty = true; } return his;
        }
        /// <summary>Pictures to take over for Current now, the oldest first, because it has become clear who is played. Each comes once.</summary>
        public List<KeyValuePair<DateTime, Seen>> Waiting()
        {
            List<KeyValuePair<DateTime, Seen>> l = new List<KeyValuePair<DateTime, Seen>>(); if (now == null || !now.Sure || now.Who == null || now.Who != Current) return l; int i = glances.FindIndex(delegate(Glance g) { return g.His != Current; });
            if (i >= 0) { for (; i < glances.Count; i++) { glances[i].His = Current; l.Add(new KeyValuePair<DateTime, Seen>(glances[i].At, glances[i].S)); } Looked(Current); } if (now.Firm) glances.Clear(); return l;      // also those after it that he has already: the newest has to be the last one
        }
        static bool IsOdd(string note) { return note.StartsWith(Character.Odd, StringComparison.Ordinal); }
        void Looked(Character c) { if (more[c].Look == c.Level) return; more[c].Look = c.Level; dirty = true; }
        /// <summary>The log hasn't shown yet who is played. True: it is Current, as far as anybody can tell.</summary>
        bool Judge(Seen s, DateTime at)
        {
            Character w = now == null ? Current : now.Who, best = null; if (w != null && w != Current) return false; LogLine first = now == null ? null : now.Facts.Find(IsArea); bool old = now != null && now.Before != null; Tally mine = w == null ? null : Compare(old ? now.Before : w, old && now.BeforeMore != null ? now.BeforeMore : more[w], s); int fits = 0; bool open = false, others = false;      // what this session has brought is no proof for it
            foreach (Character c in All)
            {
                if (c == w || !c.Mine || c.Name == NewName) continue; Tally t = Compare(c, more[c], s); bool there = w == null || first == null || Possible(c, first.Id); others |= there; if (t.Fits) { fits++; if (there && t.Same >= 4) best = c; } else open |= there && !t.Against;
            }
            bool against = mine != null && (others ? mine.Against : mine.Quite);      // nobody else is known who can be there: then a few other things are his own new ones, but not when it is nearly everything
            if (mine != null && mine.Fits) { if (fits == 0 && now != null && !now.Over && (!open || mine.Same >= 5 && mine.Same >= 4 * mine.Other)) { Journal.Write(w, "it is you: gear and skills are the ones you had", Sources.Screen, at); now.Sure = true; Show(w, true); } return true; }
            if (best != null && fits == 1 && (mine == null || against || mine.Same == 0) && now != null && !now.Over) { Give(best); now.Sure = false; Journal.Write(best, "probably you: gear and skills are the ones you had", Sources.Screen, at); Show(best, false); return true; }      // not sure before the next proof
            if (mine == null || mine.Never) return false; if (glances.Exists(delegate(Glance g) { return g.His == w; }) && Compare(w, more[w], s).Fits) return true;      // the same one as in the picture before, which was his: he only changes his things
            return !against && !glances.Exists(delegate(Glance g) { return g.His == null; });      // little is known: he is still the likeliest, unless something has spoken against him since the login
        }

        static readonly string[][] Places_ = { new string[] { "Weapon", "Offhand", "Weapon set 2", "Offhand set 2" }, new string[] { "Ring 1", "Ring 2", "Ring 3" }, new string[] { "Helmet" }, new string[] { "Chest" }, new string[] { "Gloves" }, new string[] { "Boots" }, new string[] { "Belt" }, new string[] { "Amulet" } };      // swords and rings change places. Flasks and charms say nothing, everybody has the same
        /// <summary>c: as he was before the login. m: what else is known about him.</summary>
        static Tally Compare(Character c, More m, Seen s)
        {
            Tally t = new Tally(); t.Gone = m.Look > 0 ? c.Level - m.Look : c.LevelAt > (c.WornAt > c.SkillsAt ? c.WornAt : c.SkillsAt) ? 3 : 0;
            foreach (string[] places in Places_)
            {
                List<string> had = new List<string>(), sees = new List<string>(); foreach (string x in places) { string a = Has(c, x), b = Sees(s, x); if (a != null && b != null) { had.Add(a); sees.Add(b); } else if (a != null && places.Length > 1) had.Add(a); else if (!string.IsNullOrEmpty(b) && places.Length > 1) sees.Add(b); }
                for (int i = sees.Count - 1; i >= 0; i--) { string b = sees[i]; int k = b.Length == 0 ? -1 : had.FindIndex(delegate(string a) { return Alike(a, b); }); if (k < 0) continue; t.Same++; had.RemoveAt(k); sees.RemoveAt(i); } t.Other += Math.Min(had.Count, sees.Count);
            }
            int reach = 1; while (reach < 20 && Game.GemLevels[reach + 1] <= c.Level) reach++;
            foreach (GemHave g in s.Gems) { t.Never |= g.Level >= reach + 8; if (c.Gems.Count == 0) continue; GemHave k = c.Gems.Find(delegate(GemHave x) { return Alike(x.Name, g.Name); }); if (k != null && !(g.Level > 0 && k.Level >= g.Level + 4)) t.Same++; else t.Other++; }      // gear gives a few levels more, never eight. And a gem never goes down
            int even = 0; foreach (string k in new string[] { "str", "dex", "int" }) { double v; Known o; if (!s.Stats.TryGetValue(k, out v) || !c.Stats.TryGetValue(k, out o) || o.Value <= 0) continue; double off = Math.Abs(v - o.Value); if (off < 0.5) even++; else if (off > 30 && off > Math.Min(v, o.Value) / 2) t.Other++; } t.Same += Math.Min(2, even); return t;      // two young ones of the same class have the same numbers: that alone is no proof
        }
        /// <summary>What he is known to wear there: "!Redbeak" for a unique, the base for anything else, null when nobody knows or nothing was there.</summary>
        static string Has(Character c, string slot)
        {
            Worn w; string b; if (c.Gear.TryGetValue(slot, out w)) { Item i = ItemText.Parse(w.Text); if (i != null && i.Rarity == "Unique" && i.Name.Length > 0) return "!" + i.Name; if (i != null && i.Base.Length > 0) return i.Base; } return c.Bases.TryGetValue(slot, out b) && b.Length > 0 ? b : null;
        }
        /// <summary>The same for a picture. "" when nothing is there, null when it can't tell.</summary>
        static string Sees(Seen s, string slot) { string v; if (s.Unsure.Contains(slot)) return null; if (s.Worn.TryGetValue(slot, out v)) return "!" + v; if (s.Bases.TryGetValue(slot, out v)) return v.Length > 0 ? v : null; return s.Empty.Contains(slot) ? "" : null; }
        static bool Alike(string a, string b)
        {
            bool u = a.StartsWith("!", StringComparison.Ordinal); if (u != b.StartsWith("!", StringComparison.Ordinal)) return false; foreach (string x in a.TrimStart('!').Split('|')) foreach (string y in b.TrimStart('!').Split('|')) if (string.Equals(x.Replace('’', '\''), y.Replace('’', '\''), StringComparison.OrdinalIgnoreCase)) return true; return false;
        }

        // ---- somebody else was played ----------------------------------------------------------------------------------
        partial void NewLogin() { glances.Clear(); foreach (Character c in All) if (c.Shown.RemoveAll(IsOdd) > 0) dirty = true; }
        partial void Proven(Character c) { if (c.Shown.RemoveAll(IsOdd) > 0) dirty = true; }
        /// <summary>Takes back what pictures, Ctrl+C and the guide's own conclusions from them did to c since the login. b: as he was then. An import has his name in it, so what it brought stays, and so does everything he typed in.</summary>
        partial void Unsee(Character b, Character c)
        {
            DateTime t = now.Since; bool file = c.PobAt >= t; foreach (Glance g in glances) if (g.His == c) g.His = null; Predicate<string> pictured = delegate(string from) { return from == Sources.Screen || from == Sources.Copy; };
            if (c.WornAt >= t || new List<Worn>(c.Gear.Values).Exists(delegate(Worn w) { return w.At >= t && pictured(w.From); }))
            {
                foreach (string slot in new List<string>(c.Gear.Keys)) { Worn w = c.Gear[slot]; if (w.At >= t && pictured(w.From)) c.Gear.Remove(slot); } if (!file) foreach (KeyValuePair<string, Worn> p in b.Gear) if (!c.Gear.ContainsKey(p.Key)) c.Gear[p.Key] = p.Value;
                c.Empty = new List<string>(b.Empty); c.Bases = new Dictionary<string, string>(b.Bases); c.LookedAt = new Dictionary<string, DateTime>(b.LookedAt); c.Off = new List<Worn>(b.Off); foreach (string slot in c.Gear.Keys) { c.Empty.Remove(slot); c.Bases.Remove(slot); }
            }
            if (c.WornAt >= t || c.BagAt >= t || c.SkillsAt >= t) c.Bag = new List<BagThing>(b.Bag); if (c.SkillsAt >= t) { c.Gems.RemoveAll(delegate(GemHave g) { return g.At >= t && g.From == Sources.Screen; }); if (!file) foreach (GemHave g in b.Gems) if (!c.Gems.Exists(delegate(GemHave x) { return Alike(x.Name, g.Name); })) c.Gems.Add(g); }
            if (c.TreeAt >= t) { c.TreeAt = b.TreeAt; c.TreePoints = b.TreePoints; } if (c.WornAt >= t) c.WornAt = b.WornAt; if (c.BagAt >= t) c.BagAt = b.BagAt; if (c.SkillsAt >= t) c.SkillsAt = b.SkillsAt;
            foreach (string k in new List<string>(c.Stats.Keys)) if (c.Stats[k].At >= t && c.Stats[k].From == Sources.Screen) { if (b.Stats.ContainsKey(k)) c.Stats[k] = b.Stats[k]; else c.Stats.Remove(k); }
            foreach (string id in new List<string>(c.Marks.Keys)) if (c.Marks[id].At >= t && pictured(c.Marks[id].From)) { if (b.Marks.ContainsKey(id)) c.Marks[id] = b.Marks[id]; else c.Marks.Remove(id); } foreach (KeyValuePair<string, Mark> p in b.Marks) if (pictured(p.Value.From) && !c.Marks.ContainsKey(p.Key)) c.Marks[p.Key] = p.Value;
            c.Shown = new List<string>(b.Shown); c.ToldLevel = b.ToldLevel; if (more.ContainsKey(c)) more[c].Look = now.BeforeMore == null ? 0 : now.BeforeMore.Look; shown = ""; dirty = true;      // shown: his guide has to look at him anew
        }
    }
}
