using System;
using System.Collections.Generic;
using System.Drawing;

namespace BuildGuide
{
    /// <summary>The tab "Now", and the questions that have to be answered before anything else.</summary>
    sealed partial class Overlay
    {
        const string Legal = "This product isn’t affiliated with or endorsed by Grinding Gear Games in any way.";
        /// <summary>What the program looks at, and when it goes online. The first page and the settings say it, so it has to stay true.</summary>
        string Reads()
        {
            string keys = "inventory, skills" + (set.KeySheet > 0 ? ", character" : "") + (set.KeyTree > 0 ? " or passive tree" : ""); if (keys.IndexOf(" or ", StringComparison.Ordinal) < 0) keys = keys.Substring(0, keys.LastIndexOf(", ", StringComparison.Ordinal)) + " or" + keys.Substring(keys.LastIndexOf(", ", StringComparison.Ordinal) + 1);
            return "It reads the game’s log, your keys and the dialogue option in the game’s settings, an item when you press Ctrl+C, and your Path of Building files. " + (!set.Look ? "" : "It takes one picture of the game when you press the key of your " + keys + " window, or Ctrl, Alt, Shift or Esc while one is open. " + (set.LookKeep ? "The last 30 stay on your PC, as you chose. " : "No picture is saved, only the last one stays in memory for a report. ")) + "After you load a Maxroll link it looks for new .build files in your Downloads folder, for " + Fetch.Minutes + " minutes at most. It goes online only to its page on GitHub: for a new version, build fixes, prices and parts to switch off. By itself it sends nothing about you. Only “Report a problem” sends something, when you press Submit, and you can read it before.";
        }
        const float Most = 770;                     // the big view is never higher than this, longer lists scroll
        float scroll, scrollAt = -1; string scrollTab = "";

        /// <summary>A list that may be longer than its place. The wheel moves it, and the bar can be dragged.</summary>
        float Rolling(float y, Func<float, float> list)
        {
            if (scrollTab != Tab + slot) { scrollTab = Tab + slot; scroll = 0; } float room = Tallest(Home) - y - 10 * u, w = Broad * u; view = new RectangleF(0, y, w, room); int from = zones.Count; Region old = null; if (paint) { old = g.Clip; g.SetClip(view); }
            float tall = list(y - scroll * u) - y + scroll * u, most = Math.Max(0, (tall - room) / u); if (!paint && scroll > most) { scroll = most; zones.RemoveRange(from, zones.Count - from); list(y - scroll * u); } if (scroll > 0.5f) Shade(y, 14 * u, false); if (scroll < most - 0.5f) Shade(y + room - 26 * u, 26 * u, true); if (paint) { g.Clip = old; old.Dispose(); } view = RectangleF.Empty; if (most < 0.5f) return y + tall;
            Zone z = new Zone(); z.Name = "list"; z.At = new RectangleF(0, y, w, room); z.Wheel = delegate(int d, Point p) { scroll = Settings.Between(scroll - d * 0.6f, 0, most); Redraw(); }; zones.Insert(from, z);
            float bar = Math.Max(30 * u, room * room / tall), at = y + (room - bar) * scroll / most, bx = w - 7 * u; Fill(hover == "bar" ? Ink3 : Line, bx, at, 4 * u, bar, 2 * u);
            Zone b = Add("bar", new RectangleF(bx - 5 * u, at, 12 * u, bar), null); b.Drag = delegate(Point way, bool end) { if (scrollAt < 0) scrollAt = scroll; scroll = Settings.Between(scrollAt + way.Y * most / (room - bar), 0, most); if (end) scrollAt = -1; Redraw(); }; return y + room;
        }

        /// <summary>A list that goes on fades out at that end.</summary>
        void Shade(float y, float h, bool down)
        {
            Mix(y); if (!paint) return; RectangleF r = new RectangleF(1, y, Broad * u - 2, h); Color none = Color.FromArgb(0, Surface); using (Brush b = new System.Drawing.Drawing2D.LinearGradientBrush(new RectangleF(0, y - 1, 10, h + 2), down ? none : Surface, down ? Surface : none, 90f)) g.FillRectangle(b, r);
        }

        // ---- now ------------------------------------------------------------------------------------------------
        float NowTab(float y) { return Rolling(y, slot == "past" && guide.Bygone().Count > 0 ? (Func<float, float>)Bygone : slot == "ticked" ? (Func<float, float>)Ticked : slot == "quests" ? (Func<float, float>)Quests : NowList); }
        float NowList(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; bool can = !Fixed;
            if (wrong.Length > 0) y = NoLog(x, y, w) + 8 * u; for (int i = 0; i < Math.Min(wrong.Length > 0 ? 1 : 2, warnings.Count); i++) y = Careful(warnings[i], x, y, w, true) + 8 * u; if (warnings.Count > 0 || wrong.Length > 0) y += 3 * u;
            bool full = false; if (now.Count > 1) { int lines = 3 + now[0].How.Count + 3 * (now.Count - 1); for (int i = 0; i < Math.Min(2, warnings.Count); i++) lines += warnings[i].Why.Length > 0 ? 2 : 1; full = lines + 2 * Math.Min(3, here.Count) > 9; }      // much to say: the second and third step get one line each
            if (now.Count == 0) y = Idle(x, y, w); else for (int i = 0; i < now.Count; i++) y = i == 0 ? First(now[0], x, y, w, can) : full ? Brief(now[i], x, y, w, can) : Second(now[i], x, y, w, can);
            if (here.Count > 0) y = InArea(x, y, w, can); if (unsure.Count > 0) y = NotChecked(x, y, w, can);
            Play p = guide.PlayNow; if (p != null && p.Do.Count > 0) { y = Head("How to play", x, y, w); for (int i = 0; i < p.Do.Count; i++) { Put((i + 1).ToString(), 14, true, Ink3, x, y); y = Words(p.Do[i], 14, false, Ink, x + 17 * u, y, w - 17 * u, 3) + 2 * u; } if (p.Boss.Length > 0) y = Words((p.Boss.StartsWith("Boss", StringComparison.Ordinal) ? "" : "Boss: ") + p.Boss, 13.5f, false, Ink2, x + 17 * u, y, w - 17 * u, 3); }
            if (next.Count > (now.Count == 0 ? 1 : 0) && Room(y, 60 * u)) { y = Head("Next", x, y, w); for (int i = now.Count == 0 ? 1 : 0; i < next.Count; i++) if (Room(y, 38 * u)) y = Entry(next[i], When(next[i]), Before(next[i]), x, y, w); }
            if (near.Count > 0 && Room(y, 90 * u))
            {
                if (can) ButtonRight("quests", "All quests", x + w, y + 15 * u, delegate { slot = "quests"; Redraw(); }); y = Head("Still open near you", x, y + (can ? 4 : 0) * u, w, y + 9 * u) + (can ? 7 : 0) * u;
                y = Words(Hint("talk"), 13, false, Ink3, x, y - (can ? 4 : 0) * u, w, 2) + 3 * u; foreach (Step q in near) { Step s = q; if (!Room(y, Tall(14.5f) + Tall(13.5f))) break; float end = can ? ButtonRight("done " + s.Id, "Done", x + w, y + 3 * u, delegate { guide.Tick(s, Sources.You); Redraw(); }) : x + w; Face(s, x, y + 1 * u, 34 * u); float k = x + 45 * u; Put(Fit(s.Do, 14.5f, true, end - k), 14.5f, true, Ink, k, y); Put(Fit(Gives(s), 13.5f, false, end - k), 13.5f, false, Ink3, k, y + Tall(14.5f)); y += Tall(14.5f) + Tall(13.5f) + 5 * u; }
            }
            if (last != null && Room(y, (10 + ButtonTall) * u))
            {
                y += 10 * u; float end = x + w; if (can) { end = ButtonRight("ticked", "All", end, y, delegate { slot = "ticked"; Redraw(); }); if (guide.CanUndo) end = ButtonRight("undo", "Undo", end, y, delegate { guide.Undo(); Redraw(); }); }
                float k = Past(last, x, y + 4 * u); Put(Fit(last.Do, 14, false, end - k), 14, false, Ink2, k, y + 4 * u); y += ButtonTall * u;
            }
            return y;
        }
        /// <summary>Locked, he can’t scroll: then something that doesn’t fit as a whole is left out.</summary>
        bool Room(float y, float h) { return !Fixed || view.IsEmpty || y + h + 8 * u <= view.Bottom; }
        /// <summary>What he can switch on, so that something ticks itself from now on. Shown where he would have to tick it by hand. Empty when it works already.</summary>
        string Hint(string id) { foreach (Sight s in host.Sights) if (s.Id == id) return s.Good ? "" : s.Hint; return ""; }
        /// <summary>What nothing can prove, so it steps aside by itself. He can say that he has it: all that stand here with the button, or one with a click on its name.</summary>
        float NotChecked(float x, float y, float w, bool can)
        {
            List<Step> some = new List<Step>(); float k = 0; int line = 0; foreach (Step s in unsure)
            {
                float n = Measure(Called(s) + ",", 14.5f, true) + 7 * u; if (k > 0 && k + n > w) { k = 0; line++; } k += n; if (line > 1 || some.Count == 3) break; some.Add(s);
            }
            if (can) ButtonRight("i have", some.Count == 1 ? "I have it" : "I have them", x + w, y + 15 * u, delegate { guide.TickAll(some); Redraw(); }); string head = "Not checked"; y = Head(head, x, y + (can ? 4 : 0) * u, w, y + 9 * u); Put("I can’t see these by myself", 13.5f, false, Ink3, x + Measure(head, 13.5f, true) + 9 * u, y - Tall(13.5f) - 4 * u); y += (can ? 5 : 0) * u; k = x;
            for (int i = 0; i < some.Count; i++)
            {
                Step s = some[i]; string id = "have " + s.Id, t = Fit(Called(s), 14.5f, true, w - 10 * u); float n = Measure(t, 14.5f, true); if (k > x && k + Measure(t + ",", 14.5f, true) + 7 * u > x + w) { k = x; y += Tall(14.5f) + 3 * u; } bool on = can && hover == id; Put(t, 14.5f, true, on ? Ink : Ink2, k, y);
                if (on) Fill(Ink, k, y + Tall(14.5f) - 1 * u, n, Math.Max(1, u), 0); if (can) Add(id, new RectangleF(k - 3 * u, y - 2 * u, n + 6 * u, Tall(14.5f) + 4 * u), delegate { guide.Tick(s, Sources.You); Redraw(); }); if (i < some.Count - 1) Put(",", 14.5f, true, Ink3, k + n, y); k += Measure(t + ",", 14.5f, true) + 7 * u;
            }
            int more = unsure.Count - some.Count; y += Tall(14.5f); if (more > 0) y = Words("And " + more + " more after these", 13, false, Ink3, x, y + 1 * u, w, 1); string hint = set.Look ? Hint("look") : "Switch on “" + LookName + "” in Settings, then gear and gems tick themselves."; return Words(hint, 13, false, Ink3, x, y + 2 * u, w, 2) + 2 * u;
        }
        /// <summary>What not to miss where he is right now: a bonus for good, a quest item to pick up. Gone when it is done.</summary>
        float InArea(float x, float y, float w, bool can)
        {
            y = Head("In this area", x, y, w); for (int i = 0; i < Math.Min(3, here.Count); i++)
            {
                AreaNote n = here[i]; float end = x + w, top = y, k = x + 45 * u; Tile("", "quest", Violet, Rim, x, y + 1 * u, 34 * u, 34 * u); if (can) end = ButtonRight("away " + n.Id, "Done", end, y + 1 * u, delegate { guide.Away(n); Redraw(); }); y = Words(n.Text, 14.5f, true, Ink, k, y, end - k, 2); y = Words(n.Why, 13.5f, false, Ink3, k, y, end - k, 2); y = Math.Max(y, top + 36 * u) + 6 * u;
            }
            return y;
        }
        /// <summary>The thing itself, without the verb: "Jarngreipr", "Freezing Mark".</summary>
        string Called(Step s) { return s.Wear != null ? Short(s.Wear) : s.Gem != null ? s.Gem.Name.Replace('\'', '’') : s.Do; }
        /// <summary>A green tick and "Done", or "Skipped". Returns the x behind it.</summary>
        float Past(Step s, float x, float y) { bool done = guide.StateOf(s) != State.Skipped; if (done) { Tick(Green, x, y + 3 * u, 13 * u); x += 18 * u; } string word = done ? "Done" : "Skipped"; Put(word, 14, true, done ? Green : Ink3, x, y); return x + Measure(word, 14, true) + 8 * u; }
        /// <summary>How the program knows it: "You ticked it, 5 minutes ago".</summary>
        string Knows(Mark m)
        {
            if (m == null) return "Follows from what came later"; return m.From == Sources.You ? (m.Skipped ? "You skipped it, " : "You ticked it, ") + Ago(m.At) : m.From == Sources.Copy ? "You pressed Ctrl+C on it, " + Ago(m.At) : Source(m.From, m.At);
        }
        /// <summary>Everything that is ticked, the newest first. Here a wrong tick can be taken back, whoever made it.</summary>
        float Ticked(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; if (!Fixed) { Button("back", "Back", x, y, delegate { slot = ""; Redraw(); }); y += (ButtonTall + 8) * u; } y = Words("Something wrong here? Click “Not done”.", 13, false, Ink3, x, y, w, 1) + 4 * u;
            foreach (KeyValuePair<DateTime, Step> p in done)
            {
                Step s = p.Value; if (y > view.Bottom || y + 60 * u < view.Top) { y += Tall(15) + Tall(13) + 15 * u; continue; } float top = y; Rule(x, y, w); y += 7 * u; float end = Fixed ? x + w : ButtonRight("open " + s.Id, "Not done", x + w, y + 4 * u, delegate { guide.Reopen(s); Redraw(); });
                float k = Past(s, x, y + 0.5f * u); Put(Fit(s.Do, 15, true, end - k), 15, true, Ink, k, y); y += Tall(15); Put(Fit(Knows(guide.MarkOf(s)), 13, false, end - x), 13, false, Ink3, x, y); y = top + Tall(15) + Tall(13) + 15 * u;
            }
            return y;
        }
        /// <summary>After a late start: he ticks once what he has done already. A line that is ticked goes away, and when none is left the page does too.</summary>
        float Bygone(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; int act = -1; List<Step> l = guide.Bygone(); y = Words("Which of these have you done?", 21, true, Ink, x, y, w, 2); y = Words("They give a bonus for good. I can’t see them, so tick them once.", 14, false, Ink2, x, y + 1 * u, w, 2) + 8 * u;
            if (Fixed) y = Unlock(x, y, w) + 4 * u; else { float b = Button("all past", "I did all of them", x, y, delegate { guide.TickAll(l); slot = ""; Redraw(); }); Button("ready past", "The rest is still open", b, y, delegate { guide.StillOpen(); slot = ""; Redraw(); }); y += (ButtonTall + 4) * u; }
            foreach (Step q in l)
            {
                Step s = q; if (s.Act != act) { act = s.Act; y = Head(act > 0 ? "Act " + act : "Later", x, y, w); } float end = Fixed ? x + w : ButtonRight("done " + s.Id, "Done", x + w, y + 3 * u, delegate { guide.Tick(s, Sources.You); Redraw(); });
                Put(Fit(s.Do, 15, true, end - x), 15, true, Ink, x, y); Put(Fit(Gives(s), 13.5f, false, end - x), 13.5f, false, Ink3, x, y + Tall(15)); y += Tall(15) + Tall(13.5f) + 9 * u;
            }
            return y;
        }
        /// <summary>Every quest and trial that gives something for good, act by act. The log doesn’t show most of them, so here he can set each one right.</summary>
        float Quests(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; int act = -1; if (!Fixed) { Button("back", "Back", x, y, delegate { slot = ""; Redraw(); }); y += (ButtonTall + 4) * u; }
            foreach (Step q in guide.Steps)
            {
                Step s = q; if (s.Kind != Kind.Quest && s.Kind != Kind.Trial) continue; if (s.Act != act) { act = s.Act; y = Head(act > 0 ? "Act " + act : "Later", x, y, w); } if (y > view.Bottom || y + 60 * u < view.Top) { y += Tall(15) + Tall(13.5f) + 9 * u; continue; }
                State st = guide.StateOf(s); bool over = st == State.Done || st == State.Skipped || st == State.Replaced; float top = y, end = x + w, k; if (!Fixed) end = over ? ButtonRight("open " + s.Id, "Not done", end, y + 3 * u, delegate { guide.Reopen(s); Redraw(); }) : ButtonRight("done " + s.Id, "Done", end, y + 3 * u, delegate { guide.Tick(s, Sources.You); Redraw(); });
                if (over) k = Past(s, x, y + 0.5f * u); else { string t = st == State.Now ? "Open" : "Later"; Put(t, 14, true, st == State.Now ? Gold : Ink3, x, y + 0.5f * u); k = x + Measure(t, 14, true) + 8 * u; } Put(Fit(s.Do, 15, true, end - k), 15, true, over ? Ink2 : Ink, k, y); 
                Put(Fit(Gives(s), 13.5f, false, end - x), 13.5f, false, Ink3, x, y + Tall(15)); y = top + Tall(15) + Tall(13.5f) + 9 * u;
            }
            return y;
        }
        /// <summary>Where the build comes from, how old its prices are, and what isn't sure about it.</summary>
        float About(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u; Build b = guide.Build; if (!Fixed) { Button("back", "Back", x, y, delegate { slot = ""; Redraw(); }); y += (ButtonTall + 8) * u; } y = Words(b.Name, 22, true, Ink, x, y, w, 2); y = Words(b.Line, 14.5f, false, Ink2, x, y, w, 4) + 6 * u;
            if (b.Source.Length > 0) y = Fact("From", b.Source, x, y, w); if (b.Patch.Length > 0) y = Fact("Patch", b.Patch, x, y, w); if (b.Prices.Length > 0) y = Fact("Prices", "Of " + b.Prices, x, y, w); if (b.SourceUrl.Length > 0 && !Fixed) { Button("source", "Copy the link", x, y + 4 * u, delegate { host.Copy(b.SourceUrl, "Copied. Paste it into your browser."); }); y += (ButtonTall + 8) * u; }
            if (b.Notes.Count > 0) { y = Head("Good to know", x, y, w); foreach (string t in b.Notes) y = Words(t, 14, false, Ink2, x, y, w, 4) + 6 * u; } return y;
        }
        float Head(string t, float x, float y, float w) { return Head(t, x, y, w, y + 9 * u); }
        float Head(string t, float x, float y, float w, float rule) { Rule(x, rule, w); y += 17 * u; Put(t, 13.5f, true, Ink2, x, y); return y + Tall(13.5f) + 4 * u; }
        /// <summary>What a quest gives, and where it is.</summary>
        static string Gives(Step s) { string at = Named(s.Area.Split(' ')[0]); return s.Why + (at.Length > 0 ? (s.Why.Length > 0 ? ". " : "") + at : ""); }

        float First(Step s, float x, float y, float w, bool can)
        {
            float size = 66 * u, k = x + size + 14 * u, top = y; Face(s, x, y + 3 * u, size); y = Label(s, true, k, y, x + w - k); y = Words(s.Do, 23, true, Ink, k, y, x + w - k, 3); y = Words(s.Why, 14.5f, false, Ink2, k, y + 1 * u, x + w - k, 3); y = Math.Max(y, top + size + 6 * u) + 4 * u; y = CanUse(guide.Can(s), x, y + 1 * u, w, false); if (s.Gem != null) y = Cutting(s, x, y, w); else foreach (string h in s.How) y = Words(h, 14, false, Ink2, x, y + 3 * u, w, s.Take != null ? 6 : 3);
            Price cost = s.Wear == null ? null : Live0(s.Wear); if (cost != null) y = Money(cost, s.Wear.Price, x, y + 4 * u, w); else if (s.Wear != null && s.Wear.Price.Length > 0) y = Words("Pay " + s.Wear.Price, 14, false, Ink2, x, y + 3 * u, w, 1); if (can) y = Buttons(s, x, y + 9 * u, w) + 4 * u; return y + (can ? 7 : 10) * u;
        }
        /// <summary>How he gets a skill and its supports: which uncut gem, and of which level.</summary>
        float Cutting(Step s, float x, float y, float w)
        {
            bool swap = Plan.Before(s.Gem, guide.Build.Gems); string made = GemCheck.CutOf(s.Gem, guide).Line; if (!swap && !s.How.Exists(delegate(string h) { return h.StartsWith(made, StringComparison.Ordinal); })) { Cut c = GemCheck.CutOf(s.Gem, guide); y = c.Level > 0 ? UseBox(s.Id, c, x, y + 5 * u, w) + 3 * u : Words(made, 14, false, Ink, x, y + 3 * u, w, 2); }
            foreach (string h in s.How) { string t = Levels(h, swap); y = Words(t, 14, false, Ink2, x, y + 3 * u, w, 3); if (t.IndexOf("(uncut ", StringComparison.Ordinal) > 0 && Array.Exists(new string[] { "Supports: ", "In: ", "Out: " }, delegate(string q) { return t.StartsWith(q, StringComparison.Ordinal); })) y = Words("Uncut 4 means: make it from an Uncut Support Gem (Level 4) or higher.", 13, false, Ink3, x, y, w, 2); } return y;
        }
        float Buttons(Step s, float x, float y, float w)
        {
            const float Tall0 = 34; float b = Main("done " + s.Id, "Done", x, y, 150 * u, Tall0 * u, delegate { guide.Tick(s, Sources.You); Redraw(); }); y += (Tall0 - ButtonTall) / 2 * u; b = Button("skip " + s.Id, "Skip", b, y, delegate { guide.Skip(s); Redraw(); });
            if (s.Take != null) Button("see " + s.Id, "Show on the tree", b, y, delegate { Open("Tree"); }); else if (s.Gem != null) Button("see " + s.Id, "Show the gems", b, y, delegate { Open("Gems"); });
            else if (s.Wear != null) { b = Button("see " + s.Id, "What to look for", b, y, delegate { Open("Gear"); slot = s.Wear.Slot; Redraw(); }); if (s.Wear.Search.Length > 0) Button("search " + s.Id, "Open trade site", b, y, delegate { host.Browse(s.Wear.Search); }); }
            return y + (Tall0 + ButtonTall) / 2 * u;
        }
        /// <summary>The second and third thing to do now: smaller, buttons at the right.</summary>
        float Second(Step s, float x, float y, float w, bool can)
        {
            Rule(x, y, w); y += 9 * u; float end = x + w, top = y, size = 46 * u, k = x + size + 12 * u; Face(s, x, y, size); if (can) { end = ButtonRight("skip " + s.Id, "Skip", end, y + 9 * u, delegate { guide.Skip(s); Redraw(); }); end = ButtonRight("done " + s.Id, "Done", end, y + 9 * u, delegate { guide.Tick(s, Sources.You); Redraw(); }); }
            string at = At(s); y = Words(s.Do, 16, true, Ink, k, y, end - k, 2); y = Words(at.Length > 0 && s.Why.Length == 0 ? Big(at) : s.Why, 13.5f, false, Ink2, k, y, end - k, 2); if (s.Gem != null && !Plan.Before(s.Gem, guide.Build.Gems)) { Cut c = GemCheck.CutOf(s.Gem, guide); if (c.Level > 0) { Cutter("row " + s.Id, c, 13.5f, false, Ink2, k, y); y += Tall(13.5f); } } Price cost = s.Wear == null ? null : Live0(s.Wear); if (cost != null) { Coins(cost.Div, 13.5f, false, Ink, k, y); y += Tall(13.5f); } y = CanUse(guide.Can(s), k, y, end - k, true); return Math.Max(y, top + size) + 8 * u;
        }
        float Brief(Step s, float x, float y, float w, bool can)
        {
            Rule(x, y, w); y += 6 * u; float end = x + w, size = 32 * u, k = x + size + 11 * u; Face(s, x, y, size); if (can) { end = ButtonRight("skip " + s.Id, "Skip", end, y + 2 * u, delegate { guide.Skip(s); Redraw(); }); end = ButtonRight("done " + s.Id, "Done", end, y + 2 * u, delegate { guide.Tick(s, Sources.You); Redraw(); }); }
            Put(Fit(s.Do, 15.5f, true, end - k), 15.5f, true, Ink, k, y + 5 * u); y += size + 6 * u; Use c = guide.Can(s); return c == null || c.Yes ? y : CanUse(c, k, y - 4 * u, x + w - k, true) + 6 * u;
        }
        /// <summary>One step of a list: its picture, what to do, and under it when.</summary>
        float Entry(Step s, string when, string first, float x, float y, float w) { float size = 34 * u, k = x + size + 11 * u, top = y; Face(s, x, y + 1 * u, size, 0.75f); Put(Fit(s.Do, 14.5f, true, x + w - k), 14.5f, true, Ink, k, y); y += Tall(14.5f); y = Words(when + (first.Length > 0 ? ". " + first : ""), 13, false, Ink3, k, y, x + w - k, 2); return Math.Max(y, top + size) + 7 * u; }
        float Idle(float x, float y, float w)
        {
            if (next.Count == 0) { y = Words("Nothing to do", 24, true, Ink2, x, y, w, 1); return Words("You have done everything in this build.", 15, false, Ink2, x, y, w, 2); }
            Step s = next[0]; y = Label(s, false, x, y, w); float size = 58 * u, k = x + size + 13 * u, top = y; Face(s, x, y + 2 * u, size, 0.7f); y = Words(s.Do, 22, true, Ink2, k, y, x + w - k, 3); y = Words(s.Why, 14.5f, false, Ink2, k, y + 1 * u, x + w - k, 3); y = Math.Max(y, top + size + 5 * u); y = Words(Before(s), 14, false, Ink2, x, y, w, 2); if (!Fixed) Button("done " + s.Id, "Done already", x, y + 9 * u, delegate { guide.Tick(s, Sources.You); Redraw(); }); return y + (Fixed ? 6 : 9 + ButtonTall + 8) * u;
        }
        /// <summary>One line of a list: when in grey, then what, and what has to be done before it.</summary>
        float Entry(string left, string what, float x, float y, float w, string first = "") { float k = Measure("After the trial", 14, false) + 12 * u; Put(left, 14, false, Ink3, x, y); y = Words(what, 14, true, Ink2, x + k, y, w - k, 2); return Words(first, 13, false, Ink3, x + k, y, w - k, 2) + 2 * u; }
        /// <summary>"First: wear a rare Ancestral Tiara", for a step that has its level but has to wait for another one. Otherwise empty.</summary>
        string Before(Step s) { string spirit = guide.SpiritFor(s); if (spirit.Length > 0) return "First: " + spirit; Step first = guide.WaitsFor(s); if (first != null) return "First: " + Lower(first.Do); Use c = guide.Can(s); return c == null || c.Lacks.Count == 0 || s.Level > me.Level + 5 ? "" : (s.Level <= me.Level ? "First: " : "You still need ") + Plan.And(c.Lacks); }
        /// <summary>"Can I use it yet?" in one line: yes, what is missing, or what it asks for when nobody knows his numbers. brief: a yes isn't worth a line there.</summary>
        float CanUse(Use c, float x, float y, float w, bool brief)
        {
            if (c == null || brief && c.Yes) return y; if (c.Yes) { Tick(Green, x, y + 4 * u, 12 * u); return Words("You can use it now", 13.5f, false, Green, x + 17 * u, y, w - 17 * u, 1); }
            List<string> l = new List<string>(); if (c.Level > 0) l.Add("level " + c.Level); l.AddRange(c.Lacks); if (l.Count > 0) { Dot(Orange, x, y + 5.5f * u, 8 * u); return Words("Not yet: you need " + Plan.And(l) + (c.Unseen.Count > 0 ? ". It also asks for " + Plan.And(c.Unseen) : ""), 13.5f, false, Orange, x + 13 * u, y, w - 13 * u, 2); }
            return Words("Asks for " + Plan.And(c.Unseen) + (brief || !set.Look || set.KeySheet <= 0 ? "" : ". Press " + Settings.KeyName(set.KeySheet) + " in the game once, then I know if you have it"), 13.5f, false, Ink3, x, y, w, 2);
        }
        /// <summary>His level, or the one of the big change when he has done that a little too early: up to here the build counts already.</summary>
        int Far { get { return Math.Max(me.Level, guide.BuildLevel); } }

        // ---- questions ------------------------------------------------------------------------------------------
        float Ask(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u;
            if (host.Fetch != null) return Downloads(host.Fetch, x, y, w);
            if (guide == null && me == null && host.LogState == Reading) return Words("Reading the game’s log", 16, true, Ink2, x, y, w, 1); if (talkFirst) return TalkPage(x, y, w); if (set.Build.Length == 0 || guide == null && me != null) return Which(x, y, w); if (stranger) return Who(x, y, w); if (guide != null && guide.Late != null) return Late(guide.Late, x, y, w);
            if (guide != null)
            {
                string cls = guide.Build.Class; y = Words("Waiting for your " + cls, 21, true, Ink, x, y, w, 2); y = Words(me.Name + " is a " + Game.BaseClass(me.Class) + ". Make a new " + cls + " and the guide starts by itself.", 14.5f, false, Ink2, x, y + 2 * u, w, 3) + 9 * u; if (Fixed) return Unlock(x, y, w);
                float b = Button("look", "Look at the build", x, y, delegate { host.UseCharacter(""); Redraw(); }); b = Button("other build", "Another build", b, y, delegate { Open("Settings"); }); if (b + Measure("Another character", 13.5f, true) + 26 * u > x + w) { b = x; y += (ButtonTall + 7) * u; } Button("other me", "Another character", b, y, delegate { Open("Settings"); }); return y + ButtonTall * u + 2 * u;
            }
            if (wrong.Length > 0) return NoLog(x, y, w); y = Words("Start the game", 21, true, Ink, x, y, w, 2); return Words("I know your level as soon as you play a character.", 14.5f, false, Ink2, x, y + 2 * u, w, 3) + 2 * u;
        }
        /// <summary>He has opened a build page in his browser: what to click there, and the files that have come so far.</summary>
        float Downloads(Fetch f, float x, float y, float w)
        {
            live = true; int n = f.Files.Count; y = Words("Get the build from Maxroll", 21, true, Ink, x, y, w, 1) + 4 * u; string[] steps = { "On the page in your browser, open the planner and click “Export Build Planner (GGG)”. It may also say “Export Build File (GGG)”.", "Download every stage of the build.", "Come back here. I find the files in your Downloads folder." };
            for (int i = 0; i < steps.Length; i++) { Put((i + 1).ToString(), 14.5f, true, Gold, x, y); y = Words(steps[i], 14.5f, false, Ink, x + 18 * u, y, w - 18 * u, 4) + 4 * u; } y += 5 * u; Rule(x, y, w); y += 8 * u;
            if (n == 0) y = Words("No file yet. I’m looking.", 14.5f, false, Ink2, x, y, w, 1); else for (int i = Math.Max(0, n - 8); i < n; i++) { Tick(Green, x, y + 4 * u, 12 * u); Put(Fit(System.IO.Path.GetFileNameWithoutExtension(f.Files[i]).Replace('_', ' '), 14, false, w - 18 * u), 14, false, Ink, x + 18 * u, y); y += Tall(14) + 1 * u; } y += 9 * u; if (Fixed) return Unlock(x, y, w);
            float b = x; if (n > 0) b = Button("load fetched", n == 1 ? "Load this file" : "Load these " + n + " files", b, y, delegate { host.LoadFetched(); }); b = Button("open page", "Open the page again", b, y, delegate { host.OpenPage(); }); Button("stop fetch", "Cancel", b, y, delegate { host.StopFetch(); }); y += (ButtonTall + 8) * u;
            return Words("Maxroll doesn’t let programs read its pages, so you have to click download yourself.", 13, false, Ink3, x, y, w, 2) + 2 * u;
        }
        /// <summary>The game already writes into its log what people say.</summary>
        bool Talks() { foreach (Sight s in host.Sights) if (s.Id == "talk") return s.Good; return false; }
        /// <summary>The first page of all: the one option in the game that saves him most of the ticking, with a picture of where it is. Gone for good after either button, and never there when the log shows that it is on.</summary>
        float TalkPage(float x, float y, float w)
        {
            GameOptions o = GameOptions.Last; y = Words(o != null && o.Talk == 0 ? "One switch in the game is off" : "One switch in the game", 21, true, Ink, x, y, w, 1); y = Words("Options, tab UI, near the bottom: switch on “Output Dialogue To Chat”, then Save.", 14.5f, false, Ink, x, y + 2 * u, w, 3);
            y = Words("Then the guide sees what people say to you, and most quests tick themselves.", 14.5f, false, Ink2, x, y + 2 * u, w, 3) + 9 * u; y = Photo("switch", x, y, Math.Min(w, 426 * u)) + 11 * u; if (Fixed) return Unlock(x, y, w);
            float b = Button("talk done", "Done", x, y, delegate { Talked("done " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)); }); Button("talk later", "Not now", b, y, delegate { Talked("later"); }); y += (ButtonTall + 7) * u; return Words("Does the game stutter with it? Switch it off again, the guide works without it too.", 13, false, Ink3, x, y, w, 2) + 2 * u;
        }
        void Talked(string answer) { set.Talk = answer; Program.Say("dialogue option: " + answer); host.SettingsChanged(); Redraw(); }
        /// <summary>Locked, every click goes to the game: how he can answer all the same.</summary>
        float Unlock(float x, float y, float w) { return Words(set.HoldBit != 0 ? "Hold " + set.HoldKey + " with the mouse here, then click" : Settings.KeyName(set.KeyLock) + " unlocks, then answer", 13.5f, false, Ink3, x, y, w, 1); }
        /// <summary>What is the matter with the log, and the button that helps.</summary>
        float NoLog(float x, float y, float w)
        {
            Dot(Orange, x, y + 5.5f * u, 8 * u); y = Words(wrong, 14, false, Ink, x + 13 * u, y, w - 13 * u, 4) + 3 * u; if (wrong.IndexOf("log", StringComparison.OrdinalIgnoreCase) < 0 || Fixed) return y; Button("log", "Choose the log file", x + 13 * u, y + 3 * u, delegate { host.ChooseLog(); }); return y + (ButtonTall + 5) * u;
        }
        /// <summary>The log names somebody, but nothing proves that it is him. Until he says so, nothing is shown as his.</summary>
        float Who(float x, float y, float w)
        {
            string name = me.Name; y = Words("Is this you?", 21, true, Ink, x, y, w, 1); y = Words(name + (me.Class.Length > 0 ? ", " + me.Class : "") + ", level " + me.Level + ". The log hasn’t said it for sure.", 14.5f, false, Ink2, x, y + 2 * u, w, 3) + 9 * u; if (Fixed) return Unlock(x, y, w);
            float b = Button("yes", "Yes", x, y, delegate { host.UseCharacter(name); Redraw(); }); Button("no", "No", b, y, delegate { host.ForgetCharacter(name); Redraw(); }); return y + ButtonTall * u + 2 * u;
        }
        float Which(float x, float y, float w)
        {
            y = Words("Which build?", 23, true, Ink, x, y, w, 1) + 7 * u;
            foreach (Build b in host.Builds)
            {
                string id = b.Id, name = "build " + b.Id; float h = 0, top = y; string[] l = Break(b.Line, 14, false, w - 28 * u, 3); h = 12 * u + Tall(17.5f) + l.Length * Tall(14) + 10 * u; Fill(hover == name ? Bright : Raised, x, top, w, h, 5 * u); Add(name, new RectangleF(x, top, w, h), delegate { host.UseBuild(id); Redraw(); });
                Put(Fit(b.Name, 17.5f, true, w - 28 * u), 17.5f, true, Ink, x + 14 * u, top + 9 * u); float t = top + 10 * u + Tall(17.5f); foreach (string s in l) { Put(s, 14, false, Ink2, x + 14 * u, t); t += Tall(14); } y = top + h + 8 * u;
            }
            if (Fixed) return Unlock(x, y + 2 * u, w); y += 4 * u; Put("Load another", 14, true, Ink2, x, y); y += Tall(14) + 5 * u; float c = Button("load code", "Copied link or code", x, y, delegate { host.LoadFromClipboard(); }); Button("load file", "A file", c, y, delegate { host.LoadFromFile(); }); y += (ButtonTall + 6) * u;
            y = Words("Copy a Maxroll link, a Path of Building code or the text of a .build file first, then click the button.", 13, false, Ink3, x, y, w, 2) + 9 * u; Rule(x, y, w); y += 8 * u;
            string found = Found(); if (found.Length > 0) { Tick(Green, x, y + 3 * u, 12 * u); y = Words(found, 13.5f, false, Ink, x + 18 * u, y, w - 18 * u, 3) + 7 * u; }
            y = Words(Reads(), 13, false, Ink2, x, y, w, 9) + 6 * u; return Words(Legal, 12, false, Ink3, x, y, w, 3);
        }
        /// <summary>What the game's settings file has told: "Your keys, from the game: inventory I, skills G, character C, tree P."</summary>
        string Found()
        {
            GameOptions o = GameOptions.Last; if (o == null || !o.Any) return ""; List<string> l = new List<string>(); int[] k = { set.KeyBag, set.KeySkills, set.KeySheet, set.KeyTree }; for (int i = 0; i < 4; i++) if (o.Keys[i] > 0 && o.Keys[i] == k[i]) l.Add(new string[] { "inventory ", "skills ", "character ", "tree " }[i] + Settings.KeyName(k[i]));
            return ((l.Count > 0 ? "Your keys, from the game: " + string.Join(", ", l.ToArray()) + ". " : "") + (o.Talk == 1 ? "“Output Dialogue To Chat” is on." : o.Talk == 0 ? "“Output Dialogue To Chat” is off." : "")).Trim();
        }
        float Late(LateStart l, float x, float y, float w)
        {
            y = Words("You are already level " + l.Level, 21, true, Ink, x, y, w, 2) + 2 * u; foreach (string s in l.Lines) y = Words(s, 14.5f, false, Ink2, x, y, w, 3) + 2 * u; y = Words("Is that right?", 14.5f, true, Ink, x, y + 4 * u, w, 1) + 7 * u; if (Fixed) return Unlock(x, y - 3 * u, w);
            float b = Button("right", "That’s right", x, y, delegate { guide.Agree(true); Redraw(); }); Button("wrong", "Not right", b, y, delegate { guide.Agree(false); if (guide.Bygone().Count > 0) { Open("Now"); slot = "past"; } Redraw(); }); return y + ButtonTall * u + 2 * u;
        }
    }
}
