using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>The tabs "Gear" and "Gems": what the build wears and uses now, what comes next, and what he really has if that is known.</summary>
    sealed partial class Overlay
    {
        string slot = "";      // the one that is open

        static string NameOf(Item i) { return i == null ? "" : i.Name.Length > 0 ? i.Name : i.Base; }
        static bool Same(string a, string b) { return a.Replace('’', '\'').Equals(b.Replace('’', '\''), StringComparison.OrdinalIgnoreCase); }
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

        /// <summary>What a look at the game says about a slot or a skill, at the right end of its line. Green only when nothing is left to do, orange for what he can put right, grey for what nobody has seen.</summary>
        float Found(string word, Tone tone, float right, float y, float size) { bool good = tone == Tone.Good; float a = PutRight(word, size, true, good ? Green : tone == Tone.Warning ? Orange : tone == Tone.Step ? Gold : Ink3, right, y); if (good) { a -= 17 * u; Tick(Green, a, y + 4 * u, 12 * u); } return a - 10 * u; }
        const string LookName = "Look at my game windows";      // the switch in the settings that all of this needs
        /// <summary>How he gets a look: the key of that window, or first the switch.</summary>
        string Once(int key, string then) { string hint = Hint("look"); if (key <= 0 && set.Look) return "The game has no key for this window. Give it one in the game’s options, then " + then; return !set.Look ? "Switch on “" + LookName + "” in Settings, then " + then : hint.StartsWith("You pressed " + Settings.KeyName(key) + ",", StringComparison.Ordinal) ? hint : "Press " + Settings.KeyName(key) + " in the game once, then " + then; }

        // ---- gear -----------------------------------------------------------------------------------------------
        float GearTab(float y) { return Rolling(y, slot.Length > 0 ? (Func<float, float>)Slot : GearList); }
        float GearList(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; DateTime at = me.WornAt; string from = Sources.Screen; foreach (Worn g in me.Gear.Values) if (g.At > at) { at = g.At; from = g.From; }
            y = Words(at == DateTime.MinValue ? Once(set.KeyBag, "I see what you wear.") : "What you wear: " + Lower(Source(from, at)), 13, false, Ink3, x, y, w, 2) + 5 * u;
            // like the inventory in the game: weapons at the sides, the body in the middle
            float gap = 7 * u, cw = (w - 5 * gap) / 6, ch = 57 * u; string[] at0 = { "Weapon", "0 0 1 3", "Offhand", "1 0 1 3", "Helmet", "2 0 2 1", "Chest", "2 1 2 2", "Weapon set 2", "4 0 1 3", "Offhand set 2", "5 0 1 3", "Ring 1", "0 3 1 1", "Gloves", "1 3 1 1", "Belt", "2 3 2 1", "Boots", "4 3 1 1", "Ring 2", "5 3 1 1", "Life flask", "0 4 1 1", "Charm 1", "1 4 1 1", "Charm 2", "2 4 1 1", "Charm 3", "3 4 1 1", "Amulet", "4 4 1 1", "Mana flask", "5 4 1 1" };
            List<string> more = new List<string>(); foreach (string s in new string[] { "Ring 3", "Coin 1", "Coin 2", "Jewel 1", "Jewel 2", "Jewel 3", "Jewel 4", "Jewel 5", "Jewel 6" }) { GearReport q = Report(s); if (q != null && (q.Want != null || q.Have != null)) more.Add(s); } chosen = Report(clicked) != null && (more.Contains(clicked) || Array.IndexOf(at0, clicked) >= 0) ? clicked : "";
            if (chosen.Length == 0) { GearReport q = gear.Find(delegate(GearReport z) { return Off(z); }); chosen = q != null && (more.Contains(q.Slot) || Array.IndexOf(at0, q.Slot) >= 0) ? q.Slot : "Weapon"; }
            for (int i = 0; i < at0.Length; i += 2) { string[] p = at0[i + 1].Split(' '); int cx = int.Parse(p[0]), cy = int.Parse(p[1]), a = int.Parse(p[2]), b = int.Parse(p[3]); Cell(at0[i], x + cx * (cw + gap), y + cy * (ch + gap), a * cw + (a - 1) * gap, b * ch + (b - 1) * gap); } y += 5 * (ch + gap);
            for (int i = 0; i < more.Count; i++) { Cell(more[i], x + i % 6 * (cw + gap), y, cw, ch); if (i % 6 == 5 || i == more.Count - 1) y += ch + gap; }
            y = Card(Report(chosen), x, y + 3 * u, w) + 8 * u; y = Missing0(x, y, w);
            return Filter(x, y, w);
        }
        string chosen = "", clicked = "";      // chosen: the slot whose card stands under the picture of the inventory. clicked: the one he picked himself, otherwise it is the first with something to do
        /// <summary>There is something to do about it.</summary>
        bool Off(GearReport r) { return r != null && r.Want != null && (r.State == GearState.Wrong || r.State == GearState.Empty || r.State == GearState.Lacks) && r.Tone != Tone.Good && (r.Tone != Tone.Info || r.State == GearState.Wrong) && !(StepOf(r.Want) != null && guide.StateOf(StepOf(r.Want)) == State.Skipped); }
        bool Fine(GearReport r) { Step s = r.Want == null ? null : StepOf(r.Want); return r.Tone == Tone.Good && r.Word.Length > 0 || r.State == GearState.Unknown && s != null && guide.StateOf(s) == State.Done; }
        /// <summary>One place of the inventory: what belongs there or what he wears there. Green frame: right. Orange: change it. Grey: not needed or not seen yet.</summary>
        void Cell(string slot, float x, float y, float w, float h)
        {
            GearReport r = Report(slot) ?? new GearReport { Slot = slot }; bool fine = Fine(r), off = Off(r), need = r.Want != null || r.Have != null; string pic = fine && r.Have != null ? PicOf(r.Have) : ""; if (pic.Length == 0 && r.Want != null) pic = PicOf(r.Want); if (pic.Length == 0) pic = PicOf(r.Have);
            string id = "slot " + slot; bool on = chosen == slot; if (on || hover == id) Frame(on ? Ink : Ink3, x - 2.5f * u, y - 2.5f * u, w + 5 * u, h + 5 * u, 12 * u, 1.6f); Tile(pic, Pics.SlotSign(slot), need ? Ink2 : Ink3, off ? Orange : fine ? Green : need ? Rim : Line, x, y, w, h, !need ? 0.4f : off && r.State == GearState.Empty ? 0.5f : 1);
            if (off || fine) { float d = 15 * u, mx = x + w - d - 4 * u, my = y + h - d - 4 * u; Dot(Surface, mx, my, d); if (fine) Tick(Green, mx + 3 * u, my + 3 * u, 9 * u); else { Fill(Orange, mx + d / 2 - 1 * u, my + 3 * u, 2 * u, 5.5f * u, 1 * u); Dot(Orange, mx + d / 2 - 1.2f * u, my + 10 * u, 2.4f * u); } }
            Add(id, new RectangleF(x, y, w, h), delegate { clicked = slot; Redraw(); }).Info = delegate { return Facts(r.Want, r); };
        }
        /// <summary>What it costs, in one line. Our limit for now; when live prices come, they take this place and the limit stands behind them.</summary>
        static string PriceLine(Wear w) { return w == null || w.Price.Length == 0 ? "" : "Pay " + w.Price; }
        /// <summary>An item of the build, and how his own compares.</summary>
        Info Facts(Wear w, GearReport r)
        {
            Info i = new Info(w == null ? r == null || r.Have == null ? r == null ? "" : r.Slot : Big(Titled(r.Have)) : Short(w)); if (w == null) { i.Lines.Add(r != null && r.Have != null ? "The build wants nothing here now" : "Nothing needed here now"); i.Pic = r == null ? "" : PicOf(r.Have); i.Sign = Pics.SlotSign(r == null ? "Ring" : r.Slot); return i; }
            i.Pic = PicOf(w); i.Sign = Pics.SlotSign(w.Slot); i.Lines.Add(w.Slot + (w.Base.Length > 0 && w.Base != w.Name && !w.Loose ? ", " + w.Base : "")); int n = 0; foreach (Stat s in w.Stats) { if (w.RuneOnly || ++n > 5) break; string name, val; Plain(s, out name, out val); i.Lines.Add(s.Wish ? s.Words : (val.Length > 0 ? val + " " : "") + name + (s.Must ? "" : " (nice to have)")); }
            if (r != null && r.Have != null && !Same(Titled(r.Have), w.Name)) i.Lines.Add("You wear " + Titled(r.Have)); i.Cost = Live0(w); i.Limit = w.Price; string p = i.Cost != null ? "" : PriceLine(w); if (p.Length > 0) i.Lines.Add(p); if (r != null && r.Word.Length > 0 && r.State != GearState.Unknown) { i.Foot = r.Word + (r.Line.Length > 0 && !r.Line.StartsWith("The build wants", StringComparison.Ordinal) ? ". " + r.Line : ""); i.Tone = r.Tone; } else Foot(i, guide.Can(w)); return i;
        }
        /// <summary>The chosen slot in short: what belongs there, what he wears, what comes next. The button opens all of it.</summary>
        float Card(GearReport r, float x, float y, float w)
        {
            Wear now = r.Want, then = After(now == null ? r.Slot : now.Slot, now); string wears = Titled(r.Have), name = now == null ? then == null ? wears.Length > 0 ? Big(wears) : "Not needed" : "Nothing yet" : AlsoRight(r, now) ? wears : Short(now); float p = 14 * u, room = w - 2 * p, top = y; List<string> l = new List<string>(); List<Color> c = new List<Color>();
            if (r.Line.Length > 0 && !r.Line.StartsWith("The build wants", StringComparison.Ordinal)) { l.Add(r.Line); c.Add(r.Tone == Tone.Warning ? Orange : Ink2); } if (wears.Length > 0 && r.State != GearState.Right && !(now != null && Same(wears, now.Name))) { l.Add("You wear " + wears); c.Add(Ink2); } Price cost = Fine(r) || now == null ? null : Live0(now); string price = Fine(r) || cost != null ? "" : PriceLine(now); if (price.Length > 0) { l.Add(price); c.Add(Ink); } if (then != null && !Same(wears, then.Name)) { l.Add(Turn(then) + ": " + Short(then)); c.Add(ForChange(then) ? Ink : Ink3); }
            string slotName = r.Slot; float h = 10 * u + Tall(13.5f) + Break(name, 18, true, room - 96 * u, 2).Length * Tall(18) + 11 * u; foreach (string t in l) h += Break(t, 13.5f, false, room, 2).Length * Tall(13.5f); if (cost != null) h += MoneyTall(now.Price) + 4 * u; Field(x, y, w, h); y += 10 * u; Put(r.Slot, 13.5f, false, Ink2, x + p, y); GearWord(r, now, x + w - p, y, 13.5f); y += Tall(13.5f); if (!Fixed && (now != null || r.Have != null || then != null)) ButtonRight("open slot", "Details", x + w - p, y + 1 * u, delegate { slot = slotName; Redraw(); });
            y = Words(name, 18, true, now == null ? Ink2 : Ink, x + p, y, room - 96 * u, 2); if (cost != null) y = Money(cost, now.Price, x + p, y + 2 * u, room) + 2 * u; for (int i = 0; i < l.Count; i++) y = Words(l[i], 13.5f, false, c[i], x + p, y, room, 2); return top + h;
        }
        /// <summary>What a look at him says about a slot, or null.</summary>
        GearReport Report(string s) { foreach (GearReport r in gear) if (r.Slot == s) return r; return null; }
        /// <summary>The word for the thing he should wear now. What he skipped stays skipped, and what nobody has seen keeps the word of its step.</summary>
        float GearWord(GearReport r, Wear now, float right, float y, float size)
        {
            Step s = now == null ? null : StepOf(now); if (r.Word.Length == 0 || r.State == GearState.Unknown || r.State == GearState.Free || s != null && r.Tone != Tone.Good && guide.StateOf(s) == State.Skipped) return StateWord(s, right, y, size); return Found(r.Word, r.Tone, right, y, size);
        }
        /// <summary>What he wears, by its name. A picture can show that there is something without saying what.</summary>
        static string Titled(Item i) { return i == null ? "" : i.Title.Length == 0 ? "something not read yet" : i.Title; }
        /// <summary>He wears another one that is just as right: Foxshade, although The Wanderer is better.</summary>
        static bool AlsoRight(GearReport r, Wear now) { return r != null && r.State == GearState.Right && now != null && now.Unique && r.Have != null && r.Have.Title.Length > 0 && !Same(r.Have.Title, now.Name); }
        /// <summary>The loot filter for his level, and the next one in grey. Only a link: he follows it on the website himself.</summary>
        float Filter(float x, float y, float w)
        {
            FilterTip use = null, next = null; foreach (FilterTip f in guide.Build.Filters) if (f.From <= me.Level) { if (use == null || f.From >= use.From) use = f; } else if (next == null || f.From < next.From) next = f; if (use == null) use = next; if (use == null) return y; if (next == use) next = null;
            y = Head("Loot filter", x, y, w, y); float end = x + w, top = y; string link = use.Link; if (!Fixed && link.Length > 0) end = ButtonRight("filter", "Open page", end, y, delegate { host.Browse(link); });
            y = Words(use.Name + (use.By.Length > 0 && use.Name.IndexOf(use.By, StringComparison.OrdinalIgnoreCase) < 0 ? " by " + use.By : "") + (use.From > me.Level ? ", from level " + use.From : ""), 15.5f, true, Ink, x, y, end - x, 2); y = Words(use.Note, 13.5f, false, Ink2, x, y, end - x, 3); y = Math.Max(y, end < x + w ? top + ButtonTall * u : y) + 1 * u;
            y = Words((link.IndexOf("pathofexile.com/item-filter", StringComparison.Ordinal) > 0 ? "Click Follow on that page, then pick" : "Then pick") + " it in the game: Options, Game, Item Filter.", 13, false, Ink3, x, y, w, 2) + 3 * u; if (next != null) y = Words("Level " + next.From + ": " + next.Name, 13.5f, false, Ink3, x, y, w, 1); return y + 7 * u;
        }
        static string Lower(string s) { return s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s.Substring(1); }

        /// <summary>One slot, opened: what the item must have, what it asks for, and how to get it. What he has to buy for the big change comes first.</summary>
        float Slot(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; GearReport r = Report(slot) ?? new GearReport { Slot = slot }; Wear now = r.Want, then = After(now == null ? slot : now.Slot, now); Item item = r.Have; bool change = ForChange(then), has = change && item != null && Same(NameOf(item), then.Name); if (!Fixed) { Button("back", "All slots", x, y, delegate { slot = ""; Redraw(); }); y += (ButtonTall + 9) * u; }
            if (change) y = Piece(then, has ? item : null, x, y, w, ", for the change at level " + guide.Build.Respec.Level); else if (now != null) y = Piece(now, item, x, y, w, "", "", r); else { Put(slot, 14, false, Ink3, x, y); y = Words(then == null ? "Not needed" : "Nothing yet", 22, true, Ink2, x, y + Tall(14), w, 1); }
            if (item != null || r.State == GearState.Empty)
            {
                y = Head("What you wear", x, y, w); y = Words(item == null ? "Nothing" : Big(Titled(item)) + (item.Name.Length > 0 && item.Base.Length > 0 ? ", " + item.Base : ""), 14.5f, true, Ink2, x, y, w, 2); bool twice = item != null && r.Seen > r.At && r.From != Sources.Screen;      // read at one time, seen on him at another
                if (r.At != DateTime.MinValue || r.Seen != DateTime.MinValue) y = Words((item == null ? "Seen on the screen, " + Ago(r.Seen > r.At ? r.Seen : r.At) : Source(r.From, r.At)) + (twice ? ". Still on " + Ago(r.Seen) : ""), 13, false, Ink3, x, y, w, 2);
            }
            if (!change && !r.Line.StartsWith("The build wants ", StringComparison.Ordinal)) y = Words(r.Line, 13.5f, false, r.Tone == Tone.Warning ? Orange : Ink2, x, y + 1 * u, w, 2);
            if (change && now != null) { y = Head("Until then", x, y, w); y = Piece(now, has ? null : item, x, y, w); } else if (!change && then != null) { string first = Before(StepOf(then)); y = Head(first.Length > 0 ? "Next" : "Next, at level " + then.Level, x, y, w); y = Piece(then, null, x, y, w, "", first); } return y;
        }
        float Piece(Wear g, Item mine, float x, float y, float w, string when = "", string first = "", GearReport r = null)
        {
            Step s = guide.StepOf("gear:" + g.Id); bool open = s != null && (guide.StateOf(s) == State.Now || guide.StateOf(s) == State.Later), off = r != null && r.State != GearState.Unknown && r.Tone != Tone.Good; Put(slot + when, 14, false, Ink3, x, y); if (r != null && !AlsoRight(r, g)) GearWord(r, g, x + w, y, 14); else StateWord(s, x + w, y, 14); y += Tall(14);
            float x0 = x, w0 = w, top0 = y, big = 62 * u; Tile(PicOf(g), Pics.SlotSign(g.Slot), Ink2, r != null && Off(r) ? Orange : r != null && Fine(r) ? Green : Rim, x, y + 3 * u, big, big); x += big + 13 * u; w -= big + 13 * u; y = Words(Short(g), 21, true, Ink, x, y, w, 2); if (g.Base.Length > 0 && !g.RuneOnly) y = Words(g.Loose ? "Only a suggestion. The stats count, not the base" : g.Base + (g.Unique ? ", unique" : ""), 14, false, Ink3, x, y, w, 1); x = x0; w = w0; y = Math.Max(y, top0 + big + 8 * u); y = Words(first, 14.5f, false, Ink, x, y, w, 2); if (!g.Why.StartsWith("Look for: ", StringComparison.Ordinal)) y = Words(g.Why, 14.5f, false, Ink2, x, y, w, 3); foreach (string h in g.How) y = Words(h, 14, false, Ink2, x, y + 2 * u, w, 3); y += 7 * u;
            if (g.Stats.Count > 0 && !g.RuneOnly && g.Stats.TrueForAll(delegate(Stat z) { return !z.Must; }) && g.Stats.Exists(delegate(Stat z) { return z.Wish; }))
            {
                bool yours = mine != null && !mine.NameOnly && NameOf(mine).Length > 0; Put(g.Unique ? "Good to have on it, best first" : "Look for these stats, best first", 13, false, Ink3, x, y); if (yours) PutRight("Yours", 13, false, Ink3, x + w, y); y += Tall(13) + 2 * u; int n = 0;
                foreach (Stat st in g.Stats)
                {
                    float end = x + w; if (yours) { double v = mine.Value(st.Text); end = PutRight(v == 0 ? "no" : Num(v) + (st.Text.IndexOf("#%", StringComparison.Ordinal) >= 0 ? "%" : ""), 14.5f, true, v == 0 ? Ink3 : Green, x + w, y) - 10 * u; }
                    Put((++n).ToString(), 14.5f, true, Gold, x, y); y = Words(st.Wish ? st.Words : st.Text.Replace("#", Num(st.Min)) + " or more", 14.5f, false, Ink, x + 18 * u, y, end - x - 18 * u, 2) + 3 * u;
                }
                y += 5 * u;
            }
            else if (g.Stats.Count > 0 && !g.RuneOnly)
            {
                bool yours = mine != null && !mine.NameOnly && NameOf(mine).Length > 0; float right = x + w, c = yours ? right - 74 * u : right; if (yours) PutRight("Yours", 13, false, Ink3, right, y); PutRight("At least", 13, false, Ink3, c, y); Put("It needs", 13, false, Ink3, x, y); y += Tall(13) + 2 * u;
                foreach (Stat st in g.Stats)
                {
                    string name, val; Plain(st, out name, out val); float left = PutRight(val, 14.5f, true, Ink, c, y); if (yours) { double v = mine.Value(st.Text); if (!g.Unique || st.Sure || mine.Has(st.Text)) PutRight((val.StartsWith("+") && v > 0 ? "+" : "") + Num(v) + (st.Text.IndexOf("#%", StringComparison.Ordinal) >= 0 || st.Text.EndsWith("resistance", StringComparison.Ordinal) ? "%" : ""), 14.5f, true, v >= st.Min ? Green : st.Must ? Orange : Ink3, right, y); }
                    float end = Words(name + (st.Must ? "" : " (nice to have)"), 14.5f, false, st.Must ? Ink : Ink2, x, y, left - x - 10 * u, 2); if (st.Good > st.Min) end = Words("More than " + Num(st.Good) + " doesn’t help any more", 13, false, Ink3, x, end, w, 1); y = end + 3 * u;
                }
                y += 5 * u;
            }
            string needs = Needs(g); if (needs.Length > 0) y = Fact("Asks for", needs, x, y, w); string low = Missing(g); if (low.Length > 0) y = Words(low, 13.5f, true, Orange, x + 84 * u, y - 2 * u, w - 84 * u, 2) + 3 * u; else if (needs.Length > 0 && !g.RuneOnly) { Use c = guide.Can(g); if (c.Yes || c.Level == 0) y = CanUse(c, x + 84 * u, y - 2 * u, w - 84 * u, false) + 3 * u; } if (g.Runes.Count > 0 && !g.RuneOnly) y = Fact("Runes", Runes(g.Runes), x, y, w); else if (g.Sockets > 0 && !g.RuneOnly) y = Fact("Sockets", g.Sockets + " or more", x, y, w);
            Price cost = Live0(g); if (cost != null) { Put("Price", 14, false, Ink3, x, y + 0.5f * u); y = Money(cost, g.Price, x + 84 * u, y, w - 84 * u) + 4 * u; } else if (g.Price.Length > 0) y = Fact("Price", Big(g.Price) + (guide.Build.Prices.Length > 0 && !g.Price.EndsWith(Guess, StringComparison.Ordinal) ? " (" + Day(guide.Build.Prices) + ")" : ""), x, y, w);
            if (Fixed) return y + 4 * u; float b = x; y += 6 * u; if (g.Search.Length > 0) y = Searches(g, x, y, w); if (open) { b = Button("done " + s.Id, "Done", b, y, delegate { guide.Tick(s, Sources.You); Redraw(); }); b = Button("skip " + s.Id, "Skip", b, y, delegate { guide.Skip(s); Redraw(); }); } else if (s != null && off && guide.StateOf(s) == State.Done) b = Button("skip " + s.Id, "Skip", b, y, delegate { guide.Skip(s); Redraw(); }); else if (s != null && guide.StateOf(s) != State.Replaced) b = Button("open " + s.Id, "Not done", b, y, delegate { guide.Reopen(s); Redraw(); }); return b > x ? y + (ButtonTall + 4) * u : y;
        }
        string copying = "";      // the item whose next click copies the link instead of opening it
        /// <summary>Links for the trade site. A rare thing has up to three: one that is good enough for now, what the build really wants there, and the one for the end.</summary>
        float Searches(Wear g, float x, float y, float w)
        {
            const string Copied = "Copied. Paste it into your browser."; string link = g.Search; float b = x; if (g.Unique) { b = Button("search " + g.Id, "Open trade site", b, y, delegate { host.Browse(link); }); Button("copy " + g.Id, "Copy link", b, y, delegate { host.Copy(link, Copied); }); return y + (ButtonTall + 7) * u; }
            bool copy = copying == g.Id; Action<string> go = delegate(string s) { if (copy) { copying = ""; host.Copy(s, Copied); } else host.Browse(s); }; ButtonRight("copy " + g.Id, copy ? "Open instead" : "Copy instead", x + w, y, delegate { copying = copy ? "" : g.Id; Redraw(); }); Put(copy ? "Click one to copy its link" : "Open the trade site, cheapest first", 13, false, copy ? Gold : Ink3, x, y + (ButtonTall * u - Tall(13)) / 2); y += (ButtonTall + 5) * u; int lvl = Math.Max(me.Level, g.NeedLevel); if (g.Stats.Count > 1) b = Button("easy " + g.Id, "Good enough now", b, y, delegate { string easy = Prices.Easy(link, lvl); go(easy.Length > 0 ? easy : link); }); b = Button("search " + g.Id, "What the build wants", b, y, delegate { go(link); });
            Wear end = null; bool hand = g.Slot.StartsWith("Weapon", StringComparison.Ordinal) || g.Slot.StartsWith("Offhand", StringComparison.Ordinal); string at = hand ? g.Slot : GearCheck.Mates(g.Slot)[0]; foreach (Wear z in guide.Build.Gear) if (!z.Unique && !z.RuneOnly && z.Search.Length > 0 && z.Level > g.Level && (hand ? z.Slot : GearCheck.Mates(z.Slot)[0]) == at && (end == null || z.Level >= end.Level)) end = z; if (end != null && end.Search != link) { string last = end.Search; Button("end " + g.Id, "For the end", b, y, delegate { go(last); }); } return y + (ButtonTall + 7) * u;
        }
        /// <summary>What he still has to buy for now, at the prices of this moment. Rare things have no price, they are only counted.</summary>
        float Missing0(float x, float y, float w)
        {
            if (!Priced) return y; double sum = 0; int n = 0, rare = 0; foreach (GearReport q in gear) { if (q.Want == null || Fine(q) || q.State == GearState.Right || q.State == GearState.Fine || q.State == GearState.Free || q.Has || q.State == GearState.Lacks && q.Want.Unique || q.Want.Slot.EndsWith("flask", StringComparison.Ordinal)) continue; Step s = StepOf(q.Want); if (s != null && (guide.StateOf(s) == State.Skipped || guide.StateOf(s) == State.Done)) continue; Price p = Prices.Of(q.Want); if (p == null) { if (!q.Want.RuneOnly) rare++; } else { sum += p.Div; n++; } }
            if (n + rare == 0) return y; Field(x, y, w, 36 * u); float k = x + 14 * u; y += 8 * u; Put("Still to buy", 14.5f, false, Ink2, k, y); k += Measure("Still to buy", 14.5f, false) + 9 * u; if (n > 0) k = Coins(sum, 14.5f, true, Ink, k, y) + 9 * u; string more = (n > 0 ? n + (n == 1 ? " unique" : " uniques") : "") + (rare > 0 ? (n > 0 ? " and " : "") + rare + (rare == 1 ? " item" : " items") + " without a market price" : ""); Put(Fit(more, 13, false, x + w - 12 * u - k), 13, false, Ink3, k, y + 1 * u); return y + 28 * u + 7 * u;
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
            float x = Pad * u, w = (Broad - 2 * Pad) * u; DateTime at = me.SkillsAt; string from = Sources.Screen; foreach (GemHave h in me.Gems) if (h.At > at) { at = h.At; from = h.From; } bool blind = at == DateTime.MinValue;
            List<string> say = new List<string>(); if (gems.Exists(delegate(GemReport r) { return r.Plan.Supports.Count > 0; })) say.Add("The number is the level of the uncut support gem you need, or higher."); if (gems.Exists(delegate(GemReport r) { return r.States.Contains("wait") || r.States.Contains("room"); })) say.Add("Grey supports can’t go in yet."); if (gems.Exists(delegate(GemReport r) { return r.States.Contains("maybe"); })) say.Add("Grey tick: right support, but I and II look the same in a picture.");
            y = Words(blind ? Once(set.KeySkills, "I see your skills.") : "Your skills: " + Lower(Source(from, at)), 13, false, Ink3, x, y, w, 2); y = Words(string.Join(" ", say.ToArray()), 13, false, Ink3, x, y, w, 3) + 8 * u;
            if (fix.Count > 0)
            {
                Put("Fix this first", 13.5f, true, Ink2, x, y); y += Tall(13.5f) + 4 * u; foreach (GemNote n in fix) { Dot(Orange, x, y + 6 * u, 8 * u); y = Words(n.Do, 15, true, Ink, x + 14 * u, y, w - 14 * u, 2); y = Words(n.Why + (n.Get.Length > 0 && n.Get != n.Why ? (n.Why.Length > 0 ? ". " : "") + n.Get : ""), 13, false, Ink3, x + 14 * u, y, w - 14 * u, 2) + 4 * u; }
                y += 3 * u; Rule(x, y, w);
            }
            else if (gems.Count > 0 && gems.TrueForAll(delegate(GemReport r) { return r.Good; })) { Tick(Green, x, y + 3 * u, 13 * u); y = Words("All your skills are right", 15, true, Green, x + 19 * u, y, w - 19 * u, 1) + 6 * u; Rule(x, y, w); }
            if (gems.Count == 0) y = Words("No gems yet", 20, true, Ink2, x, y, w, 1); for (int i = 0; i < gems.Count; i++) { y = Skill(gems[i], blind, x, y, w); if (i < gems.Count - 1) Rule(x, y, w); }
            List<GemPlan> change = ForChange(); if (change.Count > 0) { y = Head("For the change at level " + guide.Build.Respec.Level, x, y, w) - 4 * u; for (int i = 0; i < change.Count; i++) { y = Skill(GemCheck.Of(change[i], guide), blind, x, y, w, true); if (i < change.Count - 1) Rule(x, y, w); } }
            int shown = 0; foreach (Step s in guide.Steps) { string wait = s.Gem == null ? "" : Before(s); if (s.Gem == null || s.Level <= Far && wait.Length == 0 || shown >= 3 || change.Contains(s.Gem)) continue; if (shown++ == 0) y = Head("Next", x, y, w); y = Entry(s, wait.Length > 0 ? "Later" : "Level " + s.Level, wait.Length > 0 || Plan.Before(s.Gem, guide.Build.Gems) ? wait : GemCheck.CutOf(s.Gem, guide).Line, x, y, w); } return y;
        }
        /// <summary>The gems he needs for the big change, with all supports. Three levels before it he is told to buy them, so from then on they stand here until he has begun it.</summary>
        List<GemPlan> ForChange()
        {
            List<GemPlan> l = new List<GemPlan>(); Respec r = guide.Build.Respec; if (r == null || me.Level < r.Level - 3 || guide.BuildLevel >= r.Level) return l; int lvl = Math.Max(me.Level, r.Level);
            foreach (GemPlan g in guide.Build.Gems) { if (g.Level < r.Level || g.Level > lvl || g.Until > 0 && g.Until < lvl) continue; l.RemoveAll(delegate(GemPlan x) { return x.Name == g.Name; }); l.Add(g); } return l;
        }
        /// <summary>
        /// One skill: his level and weapon set behind the name, the word at the right, then the supports, each with the level of its uncut gem. Green tick: it is in. Grey tick: it fits, but a picture doesn’t show whether it is the I or the II. Orange number: missing, or something else is in its place. Grey: it can’t go in yet, there is no socket or not enough Strength for it. White: nobody has looked.
        /// What already stands at the top of the page isn’t said again. soon: only for the big change, so nothing is wrong yet.
        /// </summary>
        float Skill(GemReport r, bool blind, float x, float y, float w, bool soon = false)
        {
            GemPlan g = r.Plan; GemHave have = r.Have; Step s = guide.StepOf("gem:" + g.Id); State st = s == null ? State.Done : guide.StateOf(s); y += 8 * u; float x9 = x, w9 = w, tile = 55 * u, top9 = y; Color rim = r.Good && have != null ? Green : r.Known && have != null && !r.Good && r.Tone != Tone.Info ? Orange : Rim; Tile(Pics.Gem(g.Name), "skill", Ink2, rim, x, y + 2 * u, tile, tile); Tell("gem " + g.Id, x, y, tile, tile, delegate { return Facts(g.Name, r.Cut ?? GemCheck.CutOf(g, guide), guide.Can(s)); }); x += tile + 11 * u; w -= tile + 11 * u;
            float right = r.Word.Length == 0 || blind && (st == State.Now || soon) || !r.Known && st == State.Skipped ? StateWord(s, x + w, y + 2 * u, 14) : Found(r.Word, r.Good ? Tone.Good : r.Tone, x + w, y + 2 * u, 14);
            string level = have != null && have.Level > 0 && r.Word.IndexOf("Level " + have.Level, StringComparison.Ordinal) < 0 ? "Level " + have.Level : ""; float more = (level.Length > 0 ? Measure(level, 13.5f, false) + 9 * u : 0) + (have != null && have.Set > 0 ? (have.Set == 3 ? 50 : 27) * u : 0);
            string name = Fit(g.Name, 18, true, right - x - more); Put(name, 18, true, Ink, x, y); float k = x + Measure(name, 18, true) + 9 * u; if (level.Length > 0) { Put(level, 13.5f, false, Ink2, k, y + 4.5f * u); k += Measure(level, 13.5f, false) + 9 * u; }
            if (have != null) { bool off = r.Notes.Exists(delegate(GemNote n) { return n.Kind == "set"; }); if ((have.Set & 1) != 0) k = SetSign("I", off, k, y + 5 * u); if ((have.Set & 2) != 0) k = SetSign("II", off, k, y + 5 * u); } y += Tall(18);
            y = Words(g.Why + (g.Set > 0 ? (g.Why.Length > 0 ? ". " : "") + "Only in weapon set " + g.Set : ""), 13.5f, false, Ink2, x, y, w, 2); string made = (r.Cut ?? GemCheck.CutOf(g, guide)).Line; if (g.Note.IndexOf("Comes with", StringComparison.Ordinal) < 0 && !(have != null && r.Notes.Exists(delegate(GemNote n) { return n.Kind == "level"; }))) { Cut mc = r.Cut ?? GemCheck.CutOf(g, guide); if (mc.Level > 0) { if (have == null) { Cutter("make " + g.Id, mc, 14, have == null, have == null ? Ink : Ink2, x, y + 2 * u); y += Tall(14) + 5 * u; } } else y = Words(made, 13.5f, false, have == null ? Ink : Ink3, x, y, w, 2); } if (have == null && !soon && r.Notes.TrueForAll(delegate(GemNote n) { return n.Kind != "wait"; })) y = CanUse(guide.Can(s), x, y, w, false); y += 4 * u; float col = (w + 9 * u) / 2; int half = (g.Supports.Count + 1) / 2;
            for (int row = 0; row < half; row++)
            {
                float low = y; for (int i0 = row; i0 < g.Supports.Count; i0 += half)
                {
                    int i = i0; string want = g.Supports[i], state = i < r.States.Count ? r.States[i] : ""; float cx = x + (i < half ? 0 : col), cy = y; bool has = state == "in" || state == "maybe", off = state == "missing" && !soon, later = state == "wait" || state == "room"; GemNote n = off ? r.Notes.Find(delegate(GemNote q) { return q.In.Length > 0 && Same(q.In, want); }) : null;
Cut cut = GemCheck.CutOf(want); float d = 27 * u, tx = cx + d + 8 * u, line = cy + (d - Tall(14)) / 2; Tile(Pics.Gem(want), "sup", Ink2, has ? state == "in" ? Green : Ink3 : off ? Orange : Rim, cx, cy, d, d, later ? 0.45f : 1); if (has) { Dot(Surface, cx + d - 10 * u, cy + d - 10 * u, 12 * u); Tick(state == "in" ? Green : Ink2, cx + d - 8 * u, cy + d - 8 * u, 8 * u); }
                    float room = (cut.Level > 0 ? Measure(cut.Level.ToString(), 13.5f, false) + UncutWide(13.5f) * u : cut.Text.Length > 0 ? Measure("Buy it", 12.5f, false) : 0) + 6 * u; string sup = Fit(want, 13.8f, false, col - d - 16 * u - room); Put(sup, 13.8f, false, later ? Ink3 : Ink, tx, line); float cend = cx + col - 9 * u; if (cut.Level > 0) Cutter(g.Id + i, cut, 13.5f, false, has || later ? Ink3 : Ink2, cend - room + 6 * u, line, true); else if (cut.Text.Length > 0) Put("Buy it", 12.5f, false, Ink2, cend - room + 6 * u, line + 1 * u);
                    Tell("sup " + g.Id + i, cx, cy, tx - cx + Measure(sup, 14, false), d, delegate { Info f = Facts(want, cut, null); f.Cost = Priced ? Prices.Thing(want) : null; f.Foot = has ? "It is in" : off ? "Missing" + (n != null && n.Out.Length > 0 ? ". Now there: " + n.Out : "") : later ? "It can’t go in yet" : ""; f.Tone = has ? Tone.Good : off ? Tone.Warning : Tone.Info; return f; }); cy += d + 3 * u;
                    if (n != null && n.Out.Length > 0) { Put(Fit("instead of " + n.Out, 13, false, col - 26 * u), 13, false, Ink3, tx, cy - 5 * u); cy += Tall(13) - 3 * u; } low = Math.Max(low, cy);
                }
                y = low + 3 * u;
            }
            y = Math.Max(y, top9 + tile + 4 * u); foreach (GemNote n in r.Notes)
            {
                if (n.Do.Length == 0 || n.In.Length > 0 && g.Supports.Exists(delegate(string q) { return Same(q, n.In); }) || fix.Exists(delegate(GemNote q) { return q.Id == n.Id; })) continue; string t = n.Short.Length > 0 ? Big(n.Short) : n.Do, why = n.Why;
                if (n.Kind == "level" && r.Word.IndexOf("could be", StringComparison.Ordinal) > 0 && why.Length > 0) { t = why; why = ""; }      // the word at the right says it already
                if (t == made) { t = why; why = ""; } if (t.Length == 0) continue; Dot(n.Must ? Orange : Ink3, x + 1 * u, y + 7 * u, 7 * u); y = Words(t + (why.Length > 0 && t.Length + why.Length < 90 ? ". " + why : ""), 13.5f, false, Ink2, x + 19 * u, y, w - 19 * u, 2) + 2 * u;
            }
            return Words(g.Note, 13, false, Ink3, x, y + 1 * u, w, 2) + 9 * u;
        }
        /// <summary>The supports of a step with the level of the uncut support gem behind each one that has to be made for it: "Supports: Cold Mastery (uncut 5), Embitter (uncut 2)".</summary>
        static string Levels(string how, bool swap)
        {
            int at = how.StartsWith("Supports: ", StringComparison.Ordinal) ? swap ? -1 : 10 : how.StartsWith("In: ", StringComparison.Ordinal) ? 4 : how.StartsWith("Out: ", StringComparison.Ordinal) && how.IndexOf(" In: ", StringComparison.Ordinal) > 0 ? how.IndexOf(" In: ", StringComparison.Ordinal) + 5 : -1; if (at < 0) return how;
            string[] p = how.Substring(at).TrimEnd('.').Split(new string[] { ", " }, StringSplitOptions.None); for (int i = 0; i < p.Length; i++) { int l = GemCheck.CutOf(p[i]).Level; if (l > 0) p[i] += " (uncut " + l + ")"; } return how.Substring(0, at) + string.Join(", ", p) + (how.EndsWith(".") ? "." : "");
        }
        /// <summary>I or II as in the game: the weapon set a skill is ticked for.</summary>
        float SetSign(string t, bool off, float x, float y) { float w = 18 * u, h = 16 * u; Color c = off ? Orange : Ink2; Mix(c.ToArgb()); if (paint && !(y > view.Bottom || y + h < view.Top)) using (System.Drawing.Drawing2D.GraphicsPath p = Rounded(x, y, w, h, 3 * u)) using (Pen l = new Pen(off ? Orange : Ink3, Math.Max(1, u))) g.DrawPath(l, p); PutMid(t, 11.5f, true, c, x + w / 2, y + 0.4f * u); return x + w + 5 * u; }
    }
}
