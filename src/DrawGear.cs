using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>The tabs "Gear" and "Gems": what the build wears and uses now, what comes next, and what he really has if that is known.</summary>
    sealed partial class Overlay
    {
        string slot = ""; readonly Dictionary<string, Item> read = new Dictionary<string, Item>();      // slot: the one that is open. read: items he wears, taken apart once

        Item Reads(Worn w) { if (w == null || w.Text.Length == 0) return null; Item i; if (read.TryGetValue(w.Text, out i)) return i; if (read.Count > 100) read.Clear(); return read[w.Text] = ItemText.Parse(w.Text); }
        static string NameOf(Item i) { return i == null ? "" : i.Name.Length > 0 ? i.Name : i.Base; }
        static bool Same(string a, string b) { return a.Replace('’', '\'').Equals(b.Replace('’', '\''), StringComparison.OrdinalIgnoreCase); }
        Worn WornAt(string s) { Worn w; return me.Gear.TryGetValue(s, out w) ? w : null; }
        /// <summary>The next thing for a slot after the one for now: a later one, one that waits for another step, or from the level of the big change until he begins it what he needs for the change.</summary>
        Wear After(string s, Wear now) { Wear b = null; foreach (Wear w in guide.Build.Gear) if (w.Slot == s && (now == null || w.Level > now.Level) && (w.Level > me.Level || ForChange(w) || guide.WaitsFor(StepOf(w)) != null) && (b == null || w.Level < b.Level)) b = w; return b; }
        Step StepOf(Wear w) { return guide.StepOf("gear:" + w.Id); }
        /// <summary>He has the level for it, but it belongs to the big change, and he hasn't begun that yet: to buy now, to wear then.</summary>
        bool ForChange(Wear w) { return w != null && w.Level <= me.Level && w.Level > guide.BuildLevel; }
        /// <summary>What stands in front of the next thing for a slot: when it is its turn.</summary>
        string Turn(Wear w) { Step first = guide.WaitsFor(StepOf(w)); return first != null ? first.Take != null ? "After " + (first.Take.Pick.Length > 0 ? "+5 " : "") + Plan.NameOf(first.Take, guide.Build.Class) : "Later" : ForChange(w) ? "For the change" : "Level " + w.Level; }
        static string Short(Wear w) { return w.RuneOnly && w.Runes.Count > 0 ? Runes(w.Runes) + " into " + w.Name : Title(w.Name.Length > 0 ? w.Name : w.Base); }
        /// <summary>"a Heavy Bow with 170 average hit" reads well behind "Wear". As a title it is "Heavy Bow with 170 average hit".</summary>
        static string Title(string s) { return Big(s.StartsWith("a ", StringComparison.Ordinal) ? s.Substring(2) : s.StartsWith("an ", StringComparison.Ordinal) ? s.Substring(3) : s); }
        static string Runes(List<string> l)
        {
            List<string> names = new List<string>(), r = new List<string>(); foreach (string s in l) if (!names.Contains(s)) names.Add(s); foreach (string s in names) { int n = 0; foreach (string t in l) if (t == s) n++; r.Add(n > 1 ? n + " " + s + (s.EndsWith("Rune") ? "s" : "") : s); } return string.Join(", ", r.ToArray());
        }
        /// <summary>Done, Do now or Skipped at the right end of a line. Returns the x left of it.</summary>
        float StateWord(Step s, float right, float y, float size)
        {
            if (s == null) return right; State st = guide.StateOf(s); string t = st == State.Done ? "Done" : st == State.Now ? "Do now" : st == State.Skipped ? "Skipped" : st == State.Later ? When(s) : ""; if (t.Length == 0) return right;
            float x = PutRight(t, size, true, st == State.Done ? Green : st == State.Now ? Gold : Ink3, right, y); if (st == State.Done) { x -= 17 * u; Tick(Green, x, y + 4 * u, 12 * u); } return x - 10 * u;
        }

        // ---- gear -----------------------------------------------------------------------------------------------
        float GearTab(float y) { return Rolling(y, slot.Length > 0 ? (Func<float, float>)Slot : GearList); }
        float GearList(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; Worn any = null; foreach (Worn g in me.Gear.Values) if (any == null || g.At > any.At) any = g;
            y = Words(any == null ? "I don’t know yet what you wear. Press Import in Path of Building, or Ctrl+C on an item in the game." : "What you wear: " + Lower(Source(any.From, any.At)), 13, false, Ink3, x, y, w, 2) + 5 * u;
            foreach (string s in Slots.All)
            {
                Wear now = guide.WearNow(s), then = After(s, now); Worn worn = WornAt(s); if (now == null && then == null && worn == null) continue; string name = s, id = "slot " + s; float top = y, k = x + 104 * u; int at = zones.Count; float tall = GearRow(s, now, then, worn, x, k, y, w, true);
                Add(id, new RectangleF(x - 8 * u, top, w + 16 * u, tall - top), delegate { slot = name; Redraw(); }); y = tall; Rule(x, y, w);
            }
            return y;
        }
        float GearRow(string s, Wear now, Wear then, Worn worn, float x, float k, float y, float w, bool draw)
        {
            string wears = NameOf(Reads(worn)); bool same = now != null && Same(wears, now.Name), more = then != null, other = wears.Length > 0 && !same; float tall = 7 * u + Tall(15.5f) + (more ? Tall(13.5f) : 0) + (other ? Tall(13.5f) : 0) + 7 * u;
            if (hover == "slot " + s) Fill(Raised, x - 8 * u, y, w + 16 * u, tall, 4 * u); y += 7 * u; Put(s, 14, false, Ink3, x, y + 1 * u); float right = StateWord(now == null ? null : guide.StepOf("gear:" + now.Id), x + w, y + 0.5f * u, 14); Put(Fit(now == null ? then == null ? "Not needed" : "Nothing yet" : Short(now), 15.5f, true, right - k), 15.5f, true, now == null ? Ink3 : Ink, k, y); y += Tall(15.5f);
            if (more) { bool change = ForChange(then); float end = change ? StateWord(StepOf(then), x + w, y, 13.5f) : x + w; Put(Fit(Turn(then) + ": " + Short(then), 13.5f, false, end - k), 13.5f, false, change ? Ink : Ink2, k, y); y += Tall(13.5f); } if (other) { Put(Fit("You wear " + wears, 13.5f, false, x + w - k), 13.5f, false, Ink3, k, y); y += Tall(13.5f); } return y + 7 * u;
        }
        static string Lower(string s) { return s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s.Substring(1); }

        /// <summary>One slot, opened: what the item must have, what it asks for, and how to get it. What he has to buy for the big change comes first.</summary>
        float Slot(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; Wear now = guide.WearNow(slot), then = After(slot, now); Worn worn = WornAt(slot); Item item = Reads(worn); bool change = ForChange(then), has = change && item != null && Same(NameOf(item), then.Name); if (!set.Locked) { Button("back", "All slots", x, y, delegate { slot = ""; Redraw(); }); y += (ButtonTall + 9) * u; }
            if (change) y = Piece(then, has ? item : null, x, y, w, ", for the change at level " + guide.Build.Respec.Level); else if (now != null) y = Piece(now, item, x, y, w); else { Put(slot, 14, false, Ink3, x, y); y = Words(then == null ? "Not needed" : "Nothing yet", 22, true, Ink2, x, y + Tall(14), w, 1); }
            if (item != null) { y = Head("What you wear", x, y, w); y = Words(NameOf(item) + (item.Name.Length > 0 && item.Base.Length > 0 ? ", " + item.Base : ""), 14.5f, true, Ink2, x, y, w, 2); y = Words(Source(worn.From, worn.At), 13, false, Ink3, x, y, w, 1); if (item.NameOnly) y = Words("I don’t know its rolls yet. Press Ctrl+C on it in the game.", 13.5f, false, Ink2, x, y + 1 * u, w, 2); }
            if (change && now != null) { y = Head("Until then", x, y, w); y = Piece(now, has ? null : item, x, y, w); } else if (!change && then != null) { string first = Before(StepOf(then)); y = Head(first.Length > 0 ? "Next" : "Next, at level " + then.Level, x, y, w); y = Piece(then, null, x, y, w, "", first); } return y;
        }
        float Piece(Wear g, Item mine, float x, float y, float w, string when = "", string first = "")
        {
            Step s = guide.StepOf("gear:" + g.Id); bool open = s != null && (guide.StateOf(s) == State.Now || guide.StateOf(s) == State.Later); Put(g.Slot + when, 14, false, Ink3, x, y); StateWord(s, x + w, y, 14); y += Tall(14);
            y = Words(Short(g), 22, true, Ink, x, y, w, 2); if (g.Base.Length > 0 && !g.RuneOnly) y = Words(g.Base + (g.Unique ? ", unique" : ""), 14, false, Ink3, x, y, w, 1); y = Words(first, 14.5f, false, Ink, x, y, w, 2); y = Words(g.Why, 14.5f, false, Ink2, x, y, w, 3); foreach (string h in g.How) y = Words(h, 14, false, Ink2, x, y + 2 * u, w, 3); y += 7 * u;
            if (g.Stats.Count > 0 && !g.RuneOnly)
            {
                bool yours = mine != null && !mine.NameOnly && NameOf(mine).Length > 0; float right = x + w, c = yours ? right - 74 * u : right; if (yours) PutRight("Yours", 13, false, Ink3, right, y); PutRight("At least", 13, false, Ink3, c, y); Put("It needs", 13, false, Ink3, x, y); y += Tall(13) + 2 * u;
                foreach (Stat st in g.Stats)
                {
                    string name, val; Plain(st, out name, out val); float left = PutRight(val, 14.5f, true, Ink, c, y); if (yours) { double v = mine.Value(st.Text); PutRight((val.StartsWith("+") && v > 0 ? "+" : "") + Num(v) + (st.Text.IndexOf("#%", StringComparison.Ordinal) >= 0 || st.Text.EndsWith("resistance", StringComparison.Ordinal) ? "%" : ""), 14.5f, true, v >= st.Min ? Green : st.Must ? Orange : Ink3, right, y); }
                    float end = Words(name + (st.Must ? "" : " (nice to have)"), 14.5f, false, st.Must ? Ink : Ink2, x, y, left - x - 10 * u, 2); if (st.Good > st.Min) end = Words("More than " + Num(st.Good) + " doesn’t help any more", 13, false, Ink3, x, end, w, 1); y = end + 3 * u;
                }
                y += 5 * u;
            }
            string needs = Needs(g); if (needs.Length > 0) y = Fact("Asks for", needs, x, y, w); string low = Missing(g); if (low.Length > 0) y = Words(low, 13.5f, true, Orange, x + 84 * u, y - 2 * u, w - 84 * u, 2) + 3 * u; if (g.Runes.Count > 0 && !g.RuneOnly) y = Fact("Runes", Runes(g.Runes), x, y, w); else if (g.Sockets > 0 && !g.RuneOnly) y = Fact("Sockets", g.Sockets + " or more", x, y, w);
            if (g.Price.Length > 0) y = Fact("Price", Big(g.Price) + (guide.Build.Prices.Length > 0 && !g.Price.EndsWith(Guess, StringComparison.Ordinal) ? " (" + Day(guide.Build.Prices) + ")" : ""), x, y, w);
            if (set.Locked) return y + 4 * u; float b = x; y += 6 * u; if (g.Search.Length > 0) { string link = g.Search; b = Button("search " + g.Id, "Copy search", b, y, delegate { host.Copy(link, "Copied. Paste it into your browser."); }); } if (open) { b = Button("done " + s.Id, "Done", b, y, delegate { guide.Tick(s, Sources.You); Redraw(); }); b = Button("skip " + s.Id, "Skip", b, y, delegate { guide.Skip(s); Redraw(); }); } else if (s != null && guide.StateOf(s) != State.Replaced) b = Button("open " + s.Id, "Not done", b, y, delegate { guide.Reopen(s); Redraw(); }); return b > x ? y + (ButtonTall + 4) * u : y;
        }
        float Fact(string what, string t, float x, float y, float w) { Put(what, 14, false, Ink3, x, y + 0.5f * u); return Words(t, 14.5f, false, Ink, x + 84 * u, y, w - 84 * u, 3) + 3 * u; }
        /// <summary>"You have 9 Strength (Path of Building, 2 days ago)", when that is known and too little.</summary>
        string Missing(Wear g)
        {
            List<string> l = new List<string>(); Known at = null; string[] keys = { "str", "dex", "int" }; int[] need = { g.Str, g.Dex, g.Int }; for (int i = 0; i < 3; i++) { Known v; if (need[i] > 0 && me.Stats.TryGetValue(keys[i], out v) && v.Value < need[i]) { l.Add(Num(v.Value) + " " + Sheet.Name(keys[i])); at = v; } } return l.Count == 0 ? "" : "You have only " + string.Join(", ", l.ToArray()) + ". " + Source(at.From, at.At);
        }
        const string Guess = " (a guess)";      // behind a price that nobody has seen on the market, so it has no date either
        static string Needs(Wear g) { List<string> l = new List<string>(); if (g.NeedLevel > 1) l.Add("Level " + g.NeedLevel); if (g.Str > 0) l.Add(g.Str + " Strength"); if (g.Dex > 0) l.Add(g.Dex + " Dexterity"); if (g.Int > 0) l.Add(g.Int + " Intelligence"); return string.Join(", ", l.ToArray()); }
        static string Day(string s) { DateTime d; return DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? "price of " + d.ToString("d MMMM", System.Globalization.CultureInfo.InvariantCulture) : s; }
        static string Num(double v) { return v.ToString(Math.Abs(v) >= 1000 ? "#,0" : "0.##", System.Globalization.CultureInfo.InvariantCulture); }
        static readonly Regex Simple = new Regex(@"^(\+?)#(%?) (?:to |increased )?(.+)$"), Adds = new Regex("^(?:Adds|Hits with this Weapon have) # to # (?:Added )?(.+)$"), Skills = new Regex("^Grants Skill: Level # (.+)$"), Has = new Regex("^Has # (.+)$");
        /// <summary>A stat in plain words, and its lowest good value: "Fire Resistance", "25%". A sentence that can't be taken apart keeps its number, then the value is empty.</summary>
        static void Plain(Stat s, out string name, out string val)
        {
            string t = s.Text; val = Num(s.Min); if (t.StartsWith("prop:", StringComparison.Ordinal)) { name = t.Substring(5); if (name == "DPS") name = "Damage per second"; else if (name == "Elemental DPS") name = "Elemental damage per second"; else if (name == "Critical Hit Chance") { val += "%"; } else if (name == "Average Hit") name = "Damage of one hit"; else if (name == "Evasion Rating") name = "Evasion"; return; }
            if (t.StartsWith("count:", StringComparison.Ordinal)) { name = Big(t.Substring(6)); return; }
            if (t.StartsWith("sum:", StringComparison.Ordinal))
            {
                name = t.Substring(4); if (name.EndsWith("resistance", StringComparison.Ordinal)) val += "%"; name = name == "elemental resistance" ? "Fire, cold and lightning resistance together" : name == "resistance" ? "All resistances together" : name == "attributes" ? "Strength, Dexterity and Intelligence together" : Big(name); return;
            }
            Match m = Adds.Match(t); if (m.Success) { name = "Added " + m.Groups[1].Value + ", on average"; return; } m = Skills.Match(t); if (m.Success) { name = "Level of the skill " + m.Groups[1].Value; return; } m = Has.Match(t); if (m.Success) { name = m.Groups[1].Value; return; }
            m = Simple.Match(t); if (m.Success && m.Groups[3].Value.IndexOf('#') < 0) { val = (m.Groups[2].Length == 0 ? m.Groups[1].Value : "") + val + m.Groups[2].Value; name = Big(m.Groups[3].Value); return; } name = t.Replace("#", val); val = "";
        }
        static string Big(string s) { return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        // ---- gems -----------------------------------------------------------------------------------------------
        float GemTab(float y) { return Rolling(y, GemList); }
        float GemList(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; List<GemPlan> l = guide.GemsNow(); GemHave any = null; foreach (GemHave h in me.Gems) if (any == null || h.At > any.At) any = h;
            y = Words(any == null ? "Supports are in order of importance. Fewer sockets? Leave out the last ones." : "What you have: " + Lower(Source(any.From, any.At)), 13, false, Ink3, x, y, w, 2) + 5 * u; if (l.Count == 0) y = Words("No gems yet", 20, true, Ink2, x, y, w, 1);
            for (int i = 0; i < l.Count; i++) { y = Skill(l[i], any != null, x, y, w); if (i < l.Count - 1) Rule(x, y, w); }
            List<GemPlan> change = ForChange(); if (change.Count > 0) { y = Head("For the change at level " + guide.Build.Respec.Level, x, y, w) - 4 * u; for (int i = 0; i < change.Count; i++) { y = Skill(change[i], false, x, y, w); if (i < change.Count - 1) Rule(x, y, w); } }
            int n = 0; foreach (Step s in guide.Steps) { string first = s.Gem == null ? "" : Before(s); if (s.Gem == null || s.Level <= Far && first.Length == 0 || n >= 3 || change.Contains(s.Gem)) continue; if (n++ == 0) y = Head("Next", x, y, w); y = Entry(first.Length > 0 ? "Later" : "Level " + s.Level, s.Do, x, y, w, first); } return y;
        }
        /// <summary>The gems he needs for the big change, with all supports. Three levels before it he is told to buy them, so from then on they stand here until he has begun it.</summary>
        List<GemPlan> ForChange()
        {
            List<GemPlan> l = new List<GemPlan>(); Respec r = guide.Build.Respec; if (r == null || me.Level < r.Level - 3 || guide.BuildLevel >= r.Level) return l; int lvl = Math.Max(me.Level, r.Level);
            foreach (GemPlan g in guide.Build.Gems) { if (g.Level < r.Level || g.Level > lvl || g.Until > 0 && g.Until < lvl) continue; l.RemoveAll(delegate(GemPlan x) { return x.Name == g.Name; }); l.Add(g); } return l;
        }
        float Skill(GemPlan g, bool known, float x, float y, float w)
        {
            GemHave have = null; foreach (GemHave h in me.Gems) if (Same(h.Name, g.Name)) have = h; y += 8 * u; float right = StateWord(guide.StepOf("gem:" + g.Id), x + w, y + 2 * u, 14); Put(Fit(g.Name, 18, true, right - x), 18, true, Ink, x, y); y += Tall(18);
            string why = g.Why + (g.Set > 0 ? (g.Why.Length > 0 ? ". " : "") + "Only in weapon set " + g.Set : ""); y = Words(why, 13.5f, false, Ink2, x, y, w, 2) + 4 * u; Step made = guide.StepOf("gem:" + g.Id); if (known && have == null && (made == null || guide.StateOf(made) != State.Done)) y = Words("You don’t have this gem yet", 13.5f, true, Orange, x, y, w, 1) + 2 * u;
            float col = w / 2, top = y; int half = (g.Supports.Count + 1) / 2;
            for (int i = 0; i < g.Supports.Count; i++)
            {
                float cx = x + (i < half ? 0 : col), cy = top + (i < half ? i : i - half) * (Tall(14.5f) + 3 * u); bool has = false, tell = have != null; if (tell) foreach (string s in have.Supports) if (Same(s, g.Supports[i])) has = true;
                if (has) Tick(Green, cx, cy + 4 * u, 12 * u); else Put((i + 1).ToString(), 14, true, tell ? Orange : Ink3, cx + 2 * u, cy); Put(Fit(g.Supports[i], 14.5f, false, col - 26 * u), 14.5f, false, has ? Ink2 : Ink, cx + 19 * u, cy);
            }
            y = top + half * (Tall(14.5f) + 3 * u); return Words(g.Note, 13, false, Ink3, x, y + 1 * u, w, 2) + 8 * u;
        }
    }
}
