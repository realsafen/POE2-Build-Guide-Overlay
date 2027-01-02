using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>The tab "Settings": plain rows, a word on the left and a switch, two small buttons or a word on the right.</summary>
    sealed partial class Overlay
    {
        // wanted: the size he is choosing. The window follows only after a pause, otherwise the button would slide away under the mouse
        readonly System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer(); float wanted; const float RowTall = 34; string sureAbout = "";      // the button that was clicked once and wants a second click

        float Setup(float y) { return Rolling(y, slot == "about" && guide != null ? (Func<float, float>)About : slot == "speed" ? (Func<float, float>)Fast : Rows); }
        float Rows(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u, r = x + w; if (hover != sureAbout) sureAbout = "";
            Updater up = host.Updater; if (up != null && up.New.Length > 0) y = Ready(up, x, y, w); foreach (Live.Stop s in Live.Stops) { Dot(Orange, x + 2 * u, y + 7 * u, 8 * u); y = Words(Live.Said(s) + ". It comes back by itself.", 14.5f, false, Ink, x + 18 * u, y, w - 18 * u, 4) + 8 * u; } Put("Build", 13.5f, true, Ink2, x, y); y += Tall(13.5f) + 3 * u;
            foreach (Build b in host.Builds)
            {
                string id = b.Id; bool used = guide != null ? guide.Build.Id == id : set.Build == id; float e = r; if (used) { if (guide != null) e = ButtonRight("about", "About it", e, y + 2 * u, delegate { slot = "about"; Redraw(); }); e = InUse("In use", e, y); } else e = ButtonRight("use " + id, "Use", r, y + 2 * u, delegate { host.UseBuild(id); Redraw(); }); if (!b.BuiltIn) e = Twice("remove " + id, "Remove", e, y + 2 * u, delegate { host.RemoveBuild(id); }); y = Row(b.Name, b.Guessed ? b.Class + ", levels worked out by the program" : b.Class, x, y, e);
            }
            float a = Button("load code", "Load copied link or code", x, y + 2 * u, delegate { host.LoadFromClipboard(); }); Button("load file", "Load a file", a, y + 2 * u, delegate { host.LoadFromFile(); }); y += (ButtonTall + 4) * u; y = Words("Copy a Maxroll link, a Path of Building code or the text of a .build file first. Several stages: one after the other.", 13, false, Ink3, x, y + 2 * u, w, 2);

            y = Head("Character", x, y, w); if (host.Characters.Count == 0) y = Words("None seen yet. It comes by itself when you play.", 14, false, Ink2, x, y, w, 2);
            foreach (Character c in host.Characters)
            {
                if (c.Name.Length == 0) continue; string name = c.Name; float e = r; if (c.Mine) e = Twice("forget " + name, "Not me", e, y + 2 * u, delegate { host.ForgetCharacter(name); }); else e = ButtonRight("forget " + name, "Not me", e, y + 2 * u, delegate { host.ForgetCharacter(name); Redraw(); }); if (me == c && c.Mine) e = InUse(host.MeSure ? "Playing" : "Playing, I think", e, y); else e = ButtonRight("me " + name, "This is me", e, y + 2 * u, delegate { host.UseCharacter(name); Redraw(); });
                y = Row(name, "Level " + c.Level + " " + c.Class + (!c.Mine ? ", maybe somebody else" : c.Seen != DateTime.MinValue ? ", " + Ago(c.Seen) : ""), x, y, e);
            }

            y = Head("Colors", x, y, w); y = Themes(x, y, w); y = Row("The game’s pictures", Live.Off("art") ? "Switched off for now" : set.Pictures ? "Real skills and items" : "Off: the program’s own signs", x, y, Switch("pictures", set.Pictures, r, y, delegate { set.Pictures = !set.Pictures; }));

            y = Head("What I see", x, y, w); foreach (Sight q in Eyes()) y = Eye(q, x, y, w); List<KeyValuePair<DateTime, string>> news = Noticed();
            if (news.Count > 0) { y = Head("What I noticed", x, y, w); foreach (KeyValuePair<DateTime, string> n in news) { Put(n.Key.Date == host.Now.Date ? n.Key.ToString("H:mm") : n.Key.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture), 14, false, Ink3, x, y); y = Words(n.Value, 14, false, Ink2, x + 58 * u, y, w - 58 * u, 2) + 2 * u; } }

            y = Head("Keys", x, y, w); y = KeyRow("Open and close", "open", set.KeyOpen, x, y, r); y = KeyRow("Lock and unlock", "lock", set.KeyLock, x, y, r); y = KeyRow("Small or big view", "big", set.KeyBig, x, y, r); y = KeyRow("Tick the step", "done", set.KeyDone, x, y, r); y = Words(host.AskingKey.Length > 0 ? "Press the new key now. Esc keeps the old one." : "Click a key, then press the new one.", 13, false, Ink3, x, y, w, 1);


            y = Head("Window", x, y, w);
            y = Row("Size", "", x, y, Steps("size", (int)Math.Round((wanted > 0 ? wanted : set.Size) * 100) + "%", r, y, delegate(int d) { wanted = (float)Math.Round(Settings.Between((wanted > 0 ? wanted : set.Size) + d * 0.05f, 0.7f, 2f), 2); settle.Stop(); settle.Start(); }));
            y = Row("Transparency", "", x, y, Steps("solid", (int)Math.Round(100 - set.Solid * 100) + "%", r, y, delegate(int d) { set.Solid = (float)Math.Round(Settings.Between(set.Solid - d * 0.06f, 0.4f, 1f), 2); }));
            y = Row("Lock: clicks go to the game", "", x, y, Switch("lock it", set.Locked, r, y, delegate { set.Locked = !set.Locked; host.SettingsChanged(); ApplyLock(); }));

            y = Row("Click while it is locked", set.HoldBit == 0 ? "Off: unlock it first" : "Hold this key with the mouse on the overlay", x, y, ButtonRight("hold key", set.HoldKey, r, y + 2 * u, delegate { string[] k = { "Ctrl", "Alt", "Shift", "Off" }; set.HoldKey = k[(Array.IndexOf(k, set.HoldKey) + 1) % 4]; host.SettingsChanged(); Redraw(); }));

            y = Head("Pop-ups", x, y, w); y = Row("Show pop-ups", "", x, y, Switch("pops", set.Pops, r, y, delegate { set.Pops = !set.Pops; }));
            y = Row("How long", "", x, y, Steps("seconds", set.PopSeconds + " seconds", r, y, delegate(int d) { set.PopSeconds = Math.Max(3, Math.Min(30, set.PopSeconds + d)); }));
            y = Row("Sound", "", x, y, Switch("sound", set.PopSound, r, y, delegate { set.PopSound = !set.PopSound; })); y = Row("Only in town", "They wait and come as one", x, y, Switch("town", set.PopTown, r, y, delegate { set.PopTown = !set.PopTown; }));
            y = Row("Tips for quest items and areas", "What an item is for, and what not to miss where you are", x, y, Switch("tips", set.Tips, r, y, delegate { set.Tips = !set.Tips; }));
            if (guide != null) { Button("try pop", "Show one", x, y + 2 * u, delegate { guide.Tell(Example()); }); y += (ButtonTall + 4) * u; } y = Words("Drag the pop-up to move it.", 13, false, Ink3, x, y + 2 * u, w, 1);

            y = Head("Your numbers", x, y, w); y = Row("Resistances, attributes, gold", Numbers(), x, y, ButtonRight("type", "Type in", r, y + 2 * u, delegate { host.TypeStats(); }));
            y = Row("Check items with Ctrl+C", "Hover an item in the game and press it", x, y, Switch("check", set.ItemCheck, r, y, delegate { set.ItemCheck = !set.ItemCheck; }));

            if (up != null)
            {
                y = Head("Updates", x, y, w); y = Row("Version " + up.Current, up.State, x, y, up.Busy ? r : ButtonRight("check now", "Check now", r, y + 2 * u, delegate { up.Check(); Redraw(); })); if (up.JustUpdated && up.New.Length == 0) y = News(up, x, y, w) + 5 * u;
                y = Row("Look for updates by itself", Live.LookedAt == DateTime.MinValue ? "New versions and build fixes, on GitHub" : "On GitHub, last look at " + Live.LookedAt.ToString("HH:mm"), x, y, Switch("look for updates", set.UpdateCheck, r, y, delegate { set.UpdateCheck = !set.UpdateCheck; }));
                y = Row("Live prices", Prices.Any ? Prices.League + ", from poe.ninja, of " + Prices.At.ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture) : "From poe.ninja, every two hours", x, y, Switch("prices", set.LivePrices, r, y, delegate { set.LivePrices = !set.LivePrices; }));
                y = Row("Where from", up.Source.Length > 0 ? "github.com/" + up.Source : "Copy the address of the project on GitHub first", x, y, ButtonRight("source", "Paste", r, y + 2 * u, delegate { host.PasteSource(); Redraw(); }));
            }

            y = Head("Program", x, y, w); if (!Live.Off("report")) y = Row("Something wrong?", "Type what it is and press Submit", x, y, ButtonRight("problem", "Report a problem", r, y + 2 * u, delegate { host.Problem(); })); y = Row("Speed", "How fast the overlay is on your PC", x, y, ButtonRight("speed", "Show", r, y + 2 * u, delegate { slot = "speed"; Redraw(); }));
            y = Row("Start with Windows", "", x, y, Switch("start", set.WithWindows, r, y, delegate { set.WithWindows = !set.WithWindows; }));
            y += 4 * u; ButtonRight("quit", "Quit", r, y, delegate { host.Quit(); }); Twice2("reset", "Reset the settings", x, y, delegate { set.Reset(); host.SettingsChanged(); Redraw(); }); y += (ButtonTall + 5) * u; y = Words("A reset keeps the progress of your characters.", 13, false, Ink3, x, y, w, 1) + 8 * u; Rule(x, y, w); y += 8 * u;
            y = Words(Reads(), 13, false, Ink2, x, y, w, 7) + 4 * u; return Words(Legal, 12, false, Ink3, x, y, w, 2) + 5 * u;
        }
        /// <summary>The eight colour sets, each as a small sample of itself. A click changes everything at once.</summary>
        float Themes(float x, float y, float w)
        {
            float gap = 8 * u, tw = (w - 3 * gap) / 4, h = 40 * u; for (int i = 0; i < Theme.All.Length; i++)
            {
                Theme t = Theme.All[i]; float tx = x + i % 4 * (tw + gap), ty = y + i / 4 * (h + gap); string id = "theme " + t.Name; bool on = Theme.Of(set.Theme) == t; Fill(t.Surface, tx, ty, tw, h, 9 * u); Frame(on ? Ink : hover == id ? Ink2 : t.Line, tx, ty, tw, h, 9 * u, on ? 2 : 1.2f); Fill(t.Raised, tx + 8 * u, ty + 9 * u, 22 * u, 22 * u, 6 * u); Frame(t.Rim, tx + 8 * u, ty + 9 * u, 22 * u, 22 * u, 6 * u, 1.2f); Dot(t.Gold, tx + 14.5f * u, ty + 15.5f * u, 9 * u);
                Put(Fit(t.Name, 13.5f, true, tw - 42 * u), 13.5f, true, Color.White, tx + 37 * u, ty + 10.5f * u); Add(id, new RectangleF(tx, ty, tw, h), delegate { set.Theme = t.Name; host.SettingsChanged(); Redraw(); });
            }
            return y + 2 * (h + gap) + 2 * u;
        }
        /// <summary>The page "Speed": what was measured since the start, and whether it is fast enough.</summary>
        float Fast(float y)
        {
            float x = Pad * u, w = (Broad - 2 * Pad) * u, r = x + w; live = true; if (!Fixed) { float b = Button("back", "Back", x, y, delegate { slot = ""; Redraw(); }); Button("copy speed", "Copy the list", b, y, delegate { host.Copy("Build Guide " + Made.Version + "\r\n" + Speed.Text("\r\n"), "Copied"); }); y += (ButtonTall + 8) * u; }
            y = Words("Speed", 22, true, Ink, x, y, w, 1); y = Words("Measured on your PC since the program started.", 14, false, Ink2, x, y, w, 1) + 8 * u;
            foreach (Speed.Line l in Speed.All())
            {
                float top = y, end = r; if (l.Count > 0) { end = PutRight(Speed.Show(l.Typical, l.Unit), 16, true, l.Good ? Ink : Orange, r, y + 1 * u) - 12 * u; if (l.Good) Tick(Green, x, y + 5.5f * u, 13 * u); else Dot(Orange, x + 2 * u, y + 8 * u, 8 * u); } else { end = PutRight("Not yet", 14, false, Ink3, r, y + 2 * u) - 12 * u; Dot(Ink3, x + 2 * u, y + 8 * u, 8 * u); }
                Put(Fit(l.Name, 15, false, end - x - 21 * u), 15, false, Ink, x + 21 * u, y + 1 * u); y += Tall(15) + 1 * u; Put("Good up to " + Speed.Show(l.Goal, l.Unit) + (l.Count > 1 ? ". Worst " + Speed.Show(l.Worst, l.Unit) : ""), 13, false, Ink3, x + 21 * u, y); y = Math.Max(y + Tall(13) + 6 * u, top + RowTall * u);
            }
            Rule(x, y + 2 * u, w); y += 10 * u; return Words("The big number is the usual one. How to see if the game gets slower: switch on its FPS display, then open and close the overlay with " + Settings.KeyName(set.KeyOpen) + ".", 13, false, Ink3, x, y, w, 4) + 4 * u;
        }
        /// <summary>A newer version is there: what is new in it, and the one button.</summary>
        float Ready(Updater up, float x, float y, float w)
        {
            float end = x + w; if (!up.Busy) end = ButtonRight("install", "Update now", end, y + 1 * u, delegate { up.Install(); Redraw(); }); y = Words("Version " + up.New + " is ready", 19, true, Ink, x, y, end - x, 2) + 3 * u; y = News(up, x, y, w); bool bad = !up.Busy && up.Wrong.Length > 0; if (bad) y = Words(up.Wrong.Replace('\'', '’'), 14, true, Orange, x, y + 2 * u, w, 3) + 9 * u; else y = Words(up.Busy ? up.State : "It closes for a moment and starts again. Your progress stays.", 13, false, up.Busy ? Ink : Ink3, x, y + 2 * u, w, 2) + 9 * u; Rule(x, y, w); return y + 8 * u;
        }
        // How the journal begins its lines, and how that is said to him. "" = nothing for him: where he went and who spoke he knows himself, and what can't be checked has its own place in the tab Now
        static readonly string[] Plainly = { "area ", "", "heard ", "", "message of the game: ", "", "stepped aside", "", "+2 weapon set points", "", "done ", "Done: ", "probably done ", "Probably done: ", "not beaten yet ", "Not beaten yet: ", "tick ", "You ticked: ", "skip ", "You skipped: ", "not done after all: ", "Not done after all: ", "not worn yet: ", "Not worn yet: ", "has the point ", "You have the point ", "doesn't have the point ", "You don’t have the point ", "points came, not clear for which quest: ", "Points came, but for which quest? ", "undo", "You took the last one back" };
        static readonly Regex Moved = new Regex(@"^(took|gave back) .+ \(([^()]+)\)(, had it already|, didn't have it)?$"), Quest = new Regex(@"^\+(\d+) points from a quest$"), Code = new Regex(@"_|[a-z][A-Z0-9]|[A-Z][A-Z0-9]");      // Code: the game's own names, like "KingInTheMists_PlayerDies"
        /// <summary>The last five things that changed. The journal is there for finding mistakes and holds ids, he gets names.</summary>
        List<KeyValuePair<DateTime, string>> Noticed()
        {
            List<KeyValuePair<DateTime, string>> r = new List<KeyValuePair<DateTime, string>>(); string last = ""; int times = 1; foreach (Journal.Entry e in Journal.Last(me, 150))
            {
                string t = Plain(e.Text); if (t.Length == 0) continue; if (t == last) { times++; r[r.Count - 1] = new KeyValuePair<DateTime, string>(r[r.Count - 1].Key, t + ", " + times + " times"); continue; } if (r.Count == 5) break; r.Add(new KeyValuePair<DateTime, string>(e.At, t)); last = t; times = 1;
            }
            return r;
        }
        string Plain(string t)
        {
            Match m = Moved.Match(t); if (m.Success) { if (m.Groups[3].Length > 0) return ""; Game.Node n = Game.NodeOf(m.Groups[2].Value); return "You " + m.Groups[1].Value + " " + (n != null && n.Type == 6 ? "an attribute point" : NameOf(m.Groups[2].Value)); }
            m = Quest.Match(t); if (m.Success) return m.Groups[1].Value + " points came from a quest"; if (t.StartsWith("points and tree don't fit", StringComparison.Ordinal)) return "Your points and the tree don’t fit any more"; if (t == "gave back all points") return "You " + t; if (t.StartsWith("is called ", StringComparison.Ordinal)) return "This character " + t;
            for (int i = 0; i < Plainly.Length; i += 2)
            {
                if (!t.StartsWith(Plainly[i], StringComparison.Ordinal)) continue; if (Plainly[i + 1].Length == 0) return ""; string id = t.Substring(Plainly[i].Length), why = ""; int e = id.IndexOf(": ", StringComparison.Ordinal); if (e > 0) { why = id.Substring(e + 2); id = id.Substring(0, e); } if (Code.IsMatch(why)) why = "";
                List<string> names = new List<string>(); foreach (string x in id.Split(new string[] { ", " }, StringSplitOptions.None)) names.Add(NameOf(x)); return (Plainly[i + 1] + string.Join(" or ", names.ToArray())).TrimEnd() + (why.Length > 0 ? " (" + why.Replace('\'', '’') + ")" : "");
            }
            return Big(t).Replace('\'', '’');
        }
        string NameOf(string id) { Step s = guide == null ? null : guide.StepOf(id); if (s != null) return Called(s); Game.Node n = guide == null ? null : Game.NodeOf(id); return n == null ? id : n.NameFor(guide.Build.Class).Replace('\'', '’'); }
        float News(Updater up, float x, float y, float w) { foreach (string line in up.Notes.Split('\n')) if (line.Length > 0) y = Words(line, 14, false, Ink2, x, y, w, 2) + 1 * u; return y; }
        /// <summary>What App says it sees. The four with a button or a switch are always there, whatever App knows about them.</summary>
        List<Sight> Eyes()
        {
            List<Sight> l = new List<Sight>(host.Sights); int at = 0; foreach (string id in new string[] { "log", "look", "pob", "file" })
            {
                int i = l.FindIndex(delegate(Sight q) { return q.Id == id; }); if (i >= 0) { at = i + 1; continue; } Sight s = new Sight(); s.Id = id;
                if (id == "log") { s.Name = "The game’s log"; s.State = host.LogState.Length > 0 ? host.LogState : set.LogFile.Length > 0 ? set.LogFile : "Found by itself"; s.Good = host.LogState.Length == 0; } else if (id == "look") { s.State = "One picture, only when you open one"; }
                else if (id == "pob") { s.Name = "Path of Building"; s.State = Big(host.PobState); } else { s.Name = "Mark my points in the game"; s.State = Big(host.GameFileState); } l.Insert(at++, s);
            }
            foreach (Sight q in l) if (q.Id == "look") q.Name = LookName; return l;
        }
        /// <summary>One thing the program looks at: works, needs something from him, or is switched off.</summary>
        float Eye(Sight s, float x, float y, float w)
        {
            float r = x + w, e = r, k = x + 21 * u, top = y; if (!view.IsEmpty && y < view.Bottom && y > view.Top - 60 * u) live = true;
            if (s.Id == "log") e = ButtonRight("log", "Choose", r, y + 2 * u, delegate { host.ChooseLog(); }); else if (s.Id == "pob") e = ButtonRight("pob", "Choose", r, y + 2 * u, delegate { host.ChoosePobFolder(); });
            else if (s.Id == "talk" && !s.Good && !Fixed) e = ButtonRight("talk where", "Show me where", r, y + 2 * u, delegate { set.Talk = ""; Open("Now"); });
            else if (s.Id == "look") e = Switch("look", set.Look, r, y, delegate { set.Look = !set.Look; }); else if (s.Id == "file") e = Switch("game file", set.GameFile, r, y, delegate { set.GameFile = !set.GameFile; if (set.GameFile) host.WriteGameFile(); });
            if (s.Good) Tick(Green, x, y + 5.5f * u, 13 * u); else Dot(s.Hint.Length == 0 ? Ink3 : s.Id == "log" || s.Id == "check" || s.Id == "save" ? Orange : Gold, x + 2 * u, y + 8 * u, 8 * u);      // orange: something is wrong. Gold: something he can do once, then more ticks itself
            Put(Fit(s.Name, 15, false, e - k), 15, false, Ink, k, y + 2 * u); y = Words(Big(s.State), 13, false, Ink3, k, y + 2 * u + Tall(15), e - k, 2); if (!s.Good) y = Words(s.Hint, 13, false, Ink2, k, y, w - 21 * u, 3); y = Math.Max(y + 4 * u, top + RowTall * u); if (s.Id != "look" || !set.Look) return y;
            bool ask = false; float left = k; foreach (string[] q in new string[][] { new string[] { "Inventory", "bag" }, new string[] { "Skills", "skills" }, new string[] { "Character", "sheet" }, new string[] { "Tree", "tree" } })
            {
                string which = q[1]; int key = which == "bag" ? set.KeyBag : which == "skills" ? set.KeySkills : which == "sheet" ? set.KeySheet : set.KeyTree; if (which == "sheet" && key <= 0 && GameOptions.Last == null) continue; bool now = host.AskingKey == which; ask |= now; string t = now ? "Press it" : Settings.KeyName(key);
                float label = Measure(q[0], 13.5f, false) + 6 * u; if (k > left && k + label + Measure(t, 13.5f, true) + 26 * u > r) { k = left; y += (ButtonTall + 4) * u; } Put(q[0], 13.5f, false, Ink2, k, y + 5 * u); k += label; k = Button("key " + which, t, k, y, delegate { host.AskKey(now ? "" : which); Redraw(); }) + 7 * u;
            }
            y = Words(ask ? "Press the key now that you use for it in the game. Esc keeps the old one." : GameOptions.Last != null && GameOptions.Last.Same(set) ? "Read from the game’s settings." : "The keys you use for these windows in the game.", 13, false, Ink3, left, y + (ButtonTall + 3) * u, w - 21 * u, 1) + 5 * u;
            y = Row("Open the Tree page with the game’s tree", "Only when you have points to spend. It goes away again by itself.", left, y, Switch("tree open", set.TreeOpen, r, y, delegate { set.TreeOpen = !set.TreeOpen; }));
            return Row("Keep these pictures, to find mistakes", "At most 30, in the folder “pictures”. They stay on your PC.", left, y, Switch("keep pictures", set.LookKeep, r, y, delegate { set.LookKeep = !set.LookKeep; })) + 3 * u;
        }
        static Popup Example() { Popup p = new Popup(); p.Id = "example"; p.Now = true; p.Title = "This is a pop-up"; p.Lines.Add(new PopLine(Kind.Point, "Take the next point", "One at a time, in the order of your build", null)); return p; }
        string Numbers()
        {
            List<string> l = new List<string>(); Known old = null; if (me != null) foreach (string k in new string[] { "fire", "cold", "lightning", "chaos", "gold" }) { Known v; if (!me.Stats.TryGetValue(k, out v)) continue; l.Add((k == "gold" ? "gold " : k + " ") + Num(v.Value) + (Sheet.Percent(k) ? "%" : "")); if (old == null || v.At < old.At) old = v; }
            return l.Count == 0 ? "Not known yet" : char.ToUpperInvariant(l[0][0]) + string.Join(", ", l.ToArray()).Substring(1) + ". " + Source(old.From, old.At);
        }

        // ---- parts of a row -------------------------------------------------------------------------------------
        /// <summary>The words on the left. end: where the things on the right begin. Returns the y below the row.</summary>
        float Row(string name, string more, float x, float y, float end)
        {
            float top = y; Put(Fit(name, 15, false, end - x), 15, false, Ink, x, y + (more.Length > 0 ? 2 : 6) * u); if (more.Length > 0) y = Words(more, 13, false, Ink3, x, y + 2 * u + Tall(15), end - x, 2) + 4 * u; return Math.Max(y, top + RowTall * u);
        }
        float InUse(string t, float right, float y) { float a = PutRight(t, 14, true, Green, right, y + 7 * u); Tick(Green, a - 17 * u, y + 11 * u, 12 * u); return a - 27 * u; }
        float Switch(string name, bool on, float right, float y, Action flip)
        {
            float w = 38 * u, h = 20 * u, px = right - w, py = y + 6 * u; Fill(on ? Gold : Raised, px, py, w, h, h / 2); Dot(on ? Surface : Ink3, on ? px + w - h + 3 * u : px + 3 * u, py + 3 * u, h - 6 * u); float a = PutRight(on ? "On" : "Off", 14, true, on ? Ink : Ink3, px - 8 * u, y + 6.5f * u);
            Add(name, new RectangleF(px - 40 * u, y + 1 * u, w + 44 * u, 30 * u), delegate { flip(); host.SettingsChanged(); Redraw(); }); if (hover == name) Fill(Color.FromArgb(40, Ink), px, py, w, h, h / 2); return a - 10 * u;
        }
        float Steps(string name, string value, float right, float y, Action<int> step)
        {
            float b = 28 * u; Button(name + " more", "+", right - b, y + 2 * u, b, delegate { step(1); host.SettingsChanged(); Redraw(); }); float wide = 96 * u; PutMid(value, 14, true, Ink, right - b - wide / 2, y + 6.5f * u); Button(name + " less", "–", right - 2 * b - wide, y + 2 * u, b, delegate { step(-1); host.SettingsChanged(); Redraw(); }); return right - 2 * b - wide - 10 * u;
        }
        float KeyRow(string what, string which, int key, float x, float y, float right)
        {
            bool ask = host.AskingKey == which; string t = ask ? "Press a key" : Settings.KeyName(key); float w = Math.Max(96 * u, Measure(t, 13.5f, true) + 26 * u); Button("key " + which, t, right - w, y + 2 * u, w, delegate { host.AskKey(ask ? "" : which); Redraw(); }); if (ask) PutRight("Now", 14, true, Gold, right - w - 10 * u, y + 6.5f * u); return Row(what, "", x, y, right - w - 50 * u);
        }
        /// <summary>A button that asks once more before it does something that can't be undone.</summary>
        float Twice(string name, string t, float right, float y, Action act) { bool sure = sureAbout == name; return ButtonRight(name, sure ? "Sure?" : t, right, y, delegate { if (sure) { sureAbout = ""; act(); } else sureAbout = name; Redraw(); }); }
        void Twice2(string name, string t, float x, float y, Action act) { bool sure = sureAbout == name; Button(name, sure ? "Sure? Click again" : t, x, y, Measure(t, 13.5f, true) + 26 * u, delegate { if (sure) { sureAbout = ""; act(); } else sureAbout = name; Redraw(); }); }
    }
}
