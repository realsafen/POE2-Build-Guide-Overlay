using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>The game's own .build files. Described at https://www.pathofexile.com/developer/docs/game</summary>
    static class BuildFile
    {
        const int Ahead = 5;                               // levels: how far the marks in the game run ahead of the character
        static readonly CultureInfo En = CultureInfo.InvariantCulture;

        /// <summary>Documents\My Games\Path of Exile 2\BuildPlanner, or null when the game's folder isn't there. BuildPlanner itself is made by Write.</summary>
        public static string Folder() { foreach (string d in Pob.DocumentFolders()) { string p = Path.Combine(d, "My Games", "Path of Exile 2"); if (Directory.Exists(p)) return Path.Combine(p, "BuildPlanner"); } return null; }
        /// <summary>One file per character, always the same name: the game keeps the build that was picked for a character by its file.</summary>
        public static string FileName(string character)
        {
            StringBuilder b = new StringBuilder(); bool lost = false; foreach (char c in (character ?? "").Normalize(NormalizationForm.FormD)) { if (c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ' ')) b.Append(c); else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) lost = true; }
            string n = Regex.Replace(b.ToString(), " +", " ").Trim(); if (n.Length > 40) n = n.Substring(0, 40).Trim(); if (lost) n = (n + " " + Pob.HashOf(character).Substring(0, 6)).Trim(); return n.Length > 0 ? "Build Guide " + n + ".build" : "Build Guide.build";
        }

        // ---- write ------------------------------------------------------------------------------------------------------
        /// <summary>One point and the levels it is there: from Take to the level before its refund.</summary>
        sealed class Span { public Take Take; public int From, Until = 100; }
        static List<Span> Spans(Build b)
        {
            List<Span> all = new List<Span>(); Dictionary<int, Span> open = new Dictionary<int, Span>(); foreach (Take t in b.Points) { Span s; if (!t.Out) { s = new Span(); s.Take = t; s.From = t.Level; all.Add(s); open[t.Node] = s; } else if (open.TryGetValue(t.Node, out s)) { s.Until = t.Level - 1; open.Remove(t.Node); } }
            all.RemoveAll(delegate(Span s) { return s.Until < s.From; }); return all;
        }
        /// <summary>Levels at which a good part of the tree is given back. One file can only show one side of it.</summary>
        static List<int> Changes(Build b) { Dictionary<int, int> n = new Dictionary<int, int>(); foreach (Take t in b.Points) if (t.Out) { int c; n.TryGetValue(t.Level, out c); n[t.Level] = c + 1; } List<int> r = new List<int>(); foreach (KeyValuePair<int, int> p in n) if (p.Value >= 8) r.Add(p.Key); r.Sort(); return r; }

        /// <summary>The text of the .build file for a build, so the game marks the next points, gems and gear for the character's level.</summary>
        public static string Text(Build b, Character me)
        {
            int level = me == null ? 1 : Math.Max(1, me.Level), since = 1, next = 0; foreach (int c in Changes(b)) if (c <= level) since = c; else if (next == 0) next = c; int last = Math.Min(100, level + Ahead); if (next > 0) last = Math.Min(last, next - 1);
            List<object> passives = new List<object>(), skills = new List<object>(), slots = new List<object>();
            foreach (Span s in Spans(b))
            {
                if (s.From > last || s.Until < level) continue; Take t = s.Take; Out o = new Out(); o["id"] = t.Id; if (t.Set == 1 || t.Set == 2) o["weapon_set"] = t.Set; if (s.Until < 100) o["level_interval"] = new int[] { 1, s.Until };
                string text = (t.Trial > 0 ? "Trial " + t.Trial + ", level " : "Level ") + s.From + (t.Pick.Length > 0 ? ": " + t.Pick : "") + (t.Set == 3 ? ". Only in weapon set 3" : "") + (s.Until < 100 && s.Until + 1 != next ? ". Give it back at level " + (s.Until + 1) : "") + (t.Why.Length > 0 ? "\n" + t.Why : ""); o["additional_text"] = Safe(text); passives.Add(o);
            }
            HashSet<string> there = new HashSet<string>(); foreach (GemPlan g in b.Gems) if (g.Level <= level && (g.Until == 0 || g.Until >= level)) there.Add(g.Gem);
            foreach (GemPlan g in b.Gems)
            {
                if (g.Gem.Length == 0 || g.Level > last || (g.Until > 0 && g.Until < level) || (g.Level > level && !there.Add(g.Gem))) continue; Out o = new Out(); o["id"] = g.Gem; o["level_interval"] = new int[] { g.Level, g.Until > 0 ? g.Until : 100 }; string text = g.Why; if (g.Set > 0) text += (text.Length > 0 ? ". " : "") + "Only in weapon set " + g.Set; if (g.Note.Length > 0) text += (text.Length > 0 ? "\n" : "") + g.Note; if (text.Length > 0) o["additional_text"] = Safe(text);
                List<object> with = new List<object>(); foreach (string n in g.Supports) { Game.GemInfo i = Game.Gem(n); if (i == null || i.Type != "support") continue; Out x = new Out(); x["id"] = i.Id; if (i.Lineage) x["level_interval"] = new int[] { 65, 100 }; with.Add(x); } if (with.Count > 0) o["support_skills"] = with; skills.Add(o);
            }
            for (int i = 0; i < Slots.All.Length; i++)
            {
                string id; int x; if (!ToGame(Slots.All[i], out id, out x)) continue; Wear on = null, item = null, soon = null; foreach (Wear w in b.Gear) if (w.Slot == Slots.All[i] && (w.Until == 0 || w.Until >= level)) { if (w.Level > level) { if (!w.RuneOnly && (soon == null || w.Level < soon.Level)) soon = w; continue; } if (on == null || w.Level >= on.Level) on = w; if (!w.RuneOnly && (item == null || w.Level >= item.Level)) item = w; }
                if (on == null && (soon == null || soon.Level > last)) continue; if (on == null) { on = soon; soon = null; } if (item == null) item = on; if (on.Level < item.Level) on = item; Out o = new Out(); o["inventory_id"] = id; o["level_interval"] = new int[] { item.Level, on.Until > 0 ? on.Until : 100 }; o["slot_x"] = x; o["slot_y"] = 0; bool unique = item.Unique && Game.IsUnique(item.Name); if (unique) o["unique_name"] = Plain(item.Name);
                StringBuilder t = new StringBuilder(); if (!unique) t.Append(item.Name.Length == 0 ? item.Base : item.Base.Length == 0 || item.Name.IndexOf(item.Base, StringComparison.Ordinal) >= 0 ? item.Name : item.Name + " (" + item.Base + ")"); else if (item.Why.Length > 0) t.Append(item.Why); int n = 0; foreach (Stat s in item.Stats) t.Append(t.Length > 0 ? "\n" : "").Append(++n).Append(". ").Append(Wish(s)); if (on.Runes.Count > 0) t.Append(t.Length > 0 ? "\n" : "").Append("Runes: ").Append(string.Join(", ", on.Runes.ToArray())); if (soon != null) t.Append(t.Length > 0 ? "\n" : "").Append("From level ").Append(soon.Level).Append(": ").Append(soon.Name.Length > 0 ? soon.Name : soon.Base); if (t.Length > 0) o["additional_text"] = Safe(t.ToString()); slots.Add(o);
            }
            string part = since == 1 && next == 0 ? "" : next == 0 ? ", level " + since + "+" : ", level " + since + "-" + (next - 1);      // the whole tree changes: the file shows the part he is in
            Out r = new Out(); r["name"] = Plain(Pob.Short(b.Name, 40 - part.Length)) + part; r["author"] = "Build Guide"; if (b.SourceUrl.StartsWith("http", StringComparison.Ordinal)) r["link"] = b.SourceUrl; if (b.Ascendancy.Length > 0) r["ascendancy"] = b.Ascendancy;
            r["description"] = Safe("Points up to level " + last + ". The program Build Guide writes this file again when you level up." + (next > 0 ? " At level " + next + " the tree changes." : "")); r["passives"] = passives; r["skills"] = skills; r["inventory_slots"] = slots; return Ascii(Json.Write(r));
        }
        /// <summary>"+#% to Fire Resistance" with at least 30 becomes "+30% to Fire Resistance or more".</summary>
        static string Wish(Stat s)
        {
            string n = s.Min.ToString("0.#", En), t = s.Text; if (s.Min == 0 && !s.Must && t.IndexOf('#') >= 0) return t.TrimStart('+'); if (Regex.IsMatch(t, "^(prop|sum|count):")) return t.Substring(t.IndexOf(':') + 1) + ": " + n + " or more"; int i = t.IndexOf('#'); if (i < 0) return t; return t.IndexOf('#', i + 1) < 0 ? t.Substring(0, i) + n + t.Substring(i + 1) + (s.Min > 0 ? " or more" : "") : t + ", " + n + " or more on average";
        }
        static string Plain(string s) { return s.Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"').Replace('–', '-').Replace('—', '-').Replace('\u00A0', ' '); }
        /// <summary>For additional_text: { } and &lt; &gt; are marks for colours there.</summary>
        static string Safe(string s) { return Regex.Replace(Plain(s), "[{}<>]", ""); }
        /// <summary>The page about the format says nothing about the encoding, so everything that isn't a plain letter is written as \uXXXX.</summary>
        static string Ascii(string json) { StringBuilder b = new StringBuilder(json.Length); foreach (char c in json) if (c < 127) b.Append(c); else b.Append("\\u").Append(((int)c).ToString("x4")); return b.ToString(); }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string from, string to, int how);
        /// <summary>In one go: whoever looks at the file sees the old text or the new one, never a half. File.Replace can leave strange files behind when somebody reads the old one.</summary>
        static bool Swap(string fresh, string file) { try { return MoveFileEx(fresh, file, 1); } catch (Exception) { return false; } }      // 1: replace
        /// <summary>Writes it (only when something changed) and returns the path. Only this one file is touched. Throws IOException with a sentence for the player.</summary>
        public static string Write(Build b, Character me, string folder)
        {
            string file = Path.Combine(folder, FileName(me == null ? "" : me.Name)), fresh = file + ".new", text = Text(b, me);
            try
            {
                if (File.Exists(file) && File.ReadAllText(file, Encoding.UTF8) == text) return file; Directory.CreateDirectory(folder); File.WriteAllText(fresh, text, new UTF8Encoding(false));
                if (!Swap(fresh, file)) File.Copy(fresh, file, true);
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow); return file;                    // the game watches the folder: a new time is a change, too, not only a new name
            }
            catch (UnauthorizedAccessException e) { throw new IOException("Windows doesn’t let me write the build file for the game.", e); }
            catch (IOException e) { throw new IOException("The build file for the game can’t be written right now.", e); }
            finally { try { if (File.Exists(fresh)) File.Delete(fresh); } catch (Exception) { } }
        }

        // ---- slots ------------------------------------------------------------------------------------------------------
        // Flasks and charms have one name for all and a place: Flask1 0 = life, 1 = mana, Charm1 0 to 2
        static bool ToGame(string slot, out string id, out int x)
        {
            x = 0; id = ""; if (slot == "Life flask" || slot == "Mana flask") { id = "Flask1"; x = slot == "Mana flask" ? 1 : 0; return true; } if (slot.StartsWith("Charm ", StringComparison.Ordinal)) { id = "Charm1"; x = slot[6] - '1'; return x >= 0 && x < 3; } id = Slots.ToGame(slot); return id.Length > 0;
        }
        static string FromGame(string id, int x)
        {
            if (id == "Flask1") return x == 0 ? "Life flask" : x == 1 ? "Mana flask" : x < 5 ? "Charm " + (x - 1) : ""; if (id == "Charm1") return x >= 0 && x < 3 ? "Charm " + (x + 1) : ""; return Slots.FromGame(id);      // Path of Building writes charms as Flask1 2 to 4
        }

        // ---- read -------------------------------------------------------------------------------------------------------
        public static Build Read(string json, string name) { return Read(new string[] { json }, new string[] { name }, name); }
        /// <summary>Several files are stages of one build ("Lvl 1-23", "Lvl 23-46", "Endgame"). Throws FormatException with a sentence for the player.</summary>
        public static Build Read(IList<string> jsons, IList<string> names, string name)
        {
            List<Stage> way = new List<Stage>(); Dictionary<Stage, object> file = new Dictionary<Stage, object>(); Build b = new Build(); b.Guessed = true; b.Source = ".build file"; b.Patch = Route.Patch; int known = 0, strange = 0; string title = "";
            for (int i = 0; i < jsons.Count; i++)
            {
                object o; try { if (string.IsNullOrEmpty(jsons[i]) || jsons[i].Length > Pob.MaxText) throw new FormatException(); o = Json.Parse(jsons[i]); } catch (FormatException) { throw new FormatException("This isn’t a build file of the game."); }
                if (!(o is Dictionary<string, object>) || !(Json.Has(o, "name") || Json.Has(o, "passives") || Json.Has(o, "skills")) || Json.Has(o, "format")) throw new FormatException("This isn’t a build file of the game.");
                if (b.Ascendancy.Length == 0 && Game.AscendancyName(Json.Str(o, "ascendancy")) != Json.Str(o, "ascendancy")) b.Ascendancy = Json.Str(o, "ascendancy"); if (b.SourceUrl.Length == 0 && Json.Str(o, "link").StartsWith("https://", StringComparison.Ordinal)) b.SourceUrl = Json.Str(o, "link");
                PobTree t = new PobTree(); int a, z; t.Title = Json.Str(o, "name"); if (!Route.Levels(t.Title, out a, out z) && i < names.Count && Route.Levels(names[i], out a, out z)) t.Title = names[i]; title = jsons.Count > 1 ? Common(title, t.Title) : t.Title;
                List<object> list = Json.List(o, "passives"); HashSet<int> stale = Stale(list), all = new HashSet<int>();
                foreach (object x in list)
                {
                    Game.Node n = NodeOf(x); if (n == null) { strange++; continue; } known++; if (stale.Contains(n.Num)) continue; if (!all.Add(n.Num)) { if (Json.Int(x, "weapon_set") == 0) { t.Set1.Remove(n.Num); t.Set2.Remove(n.Num); t.Set3.Remove(n.Num); } continue; }
                    t.Nodes.Add(n.Num); switch (Json.Int(x, "weapon_set")) { case 1: t.Set1.Add(n.Num); break; case 2: t.Set2.Add(n.Num); break; case 3: t.Set3.Add(n.Num); break; } string pick = Pick(Json.Str(x, "additional_text")); if (n.Type == 6 && pick.Length > 0) t.Picks[n.Num] = pick;
                }
                Stage s = Route.Make(t); file[s] = o; way.Add(s);
            }
            if (known == 0 && strange > 0) throw new FormatException("This build is for another version of the game."); if (strange > 0) b.Notes.Add(strange + " points of the file don’t exist any more and were left out.");
            b.Class = b.Ascendancy.Length > 0 ? Game.BaseClass(b.Ascendancy) : ClassFrom(way, title + " " + name); b.Name = Pob.Short((name ?? "").Trim().Length > 0 ? name.Trim() : title.Length > 0 ? title : b.Class, 40); List<Stage> trees = new List<Stage>(way), later = new List<Stage>(); trees.RemoveAll(delegate(Stage s) { return s.Points == 0 && s.Asc.Count == 0; }); if (jsons.Count > 1) { List<string> left = new List<string>(); trees = Route.InOrder(trees, left); foreach (Stage s in way) if (!trees.Contains(s) && Begins(file[s]) > 1 && trees.Exists(delegate(Stage t) { return Begins(file[t]) < Begins(file[s]); })) { left.Remove(Route.StageName(s.Title)); later.Add(s); b.Notes.Add(Route.StageName(s.Title) + " has the points of another stage. Its gear and skills come at level " + Begins(file[s]) + "."); } if (left.Count > 0) b.Notes.Add("Not used, other versions of the tree: " + string.Join(", ", left.ToArray())); }
            if (trees.Count > 0 && Game.ClassOf(b.Class) == null) throw new FormatException("This build has a class this program doesn’t know."); string note = Route.FileLevels; if (trees.Count > 1 || (trees.Count == 1 && !Exact(b, file[trees[0]]))) note = Route.Fill(b, trees.Count == 1 ? Split(trees[0], file[trees[0]]) : trees) ? Route.FileOrder : Route.OwnOrder;
            List<Stage> rest = trees.Count > 0 ? trees : way.GetRange(0, Math.Min(1, way.Count)); if (jsons.Count > 1) { rest = new List<Stage>(rest); rest.AddRange(later); foreach (Stage s in rest) { int at = Begins(file[s]); if (at > 1) s.From = at; } List<Stage> all = rest; rest = new List<Stage>(all); rest.Sort(delegate(Stage x, Stage y) { return x.From != y.From ? x.From.CompareTo(y.From) : all.IndexOf(x).CompareTo(all.IndexOf(y)); }); }      // the points go by how many he has, gear and skills by the level the file names
            PlanGear gear = new PlanGear(b); PlanGems gems = new PlanGems(b); foreach (Stage s in rest) { object o = file[s]; gems.Start(); foreach (object x in Json.List(o, "inventory_slots")) { Wear w = Gear(x, s); if (w != null) gear.Add(w); } foreach (object x in Json.List(o, "skills")) { GemPlan g = Gem(x, s); if (g != null) gems.Add(g); } gems.End(s.From); } gear.Sort(); gems.Sort();
            Route.Finish(b, note); return b;
        }
        /// <summary>The level from which a file counts, when all its points and skills name the same one or a higher one. 1: it doesn't say.</summary>
        static int Begins(object o)
        {
            int least = 101; foreach (string part in new string[] { "passives", "skills" }) foreach (object x in Json.List(o, part)) { int from, to; Interval(x, out from, out to); least = Math.Min(least, from); } return least > 100 ? 1 : least;
        }
        /// <summary>What stages of one build have in common: "Lvl 1-23 - [1.0] Cyclone / Charged Slash" and "Endgame - [1.0] Cyclone" give "Cyclone / Charged Slash".</summary>
        static string Common(string before, string title) { string stage, rest; Route.Parts(title, out stage, out rest); string t = Regex.Replace(rest.Length > 0 ? rest : title, @"^\[[^\]]*\]\s*", "").Trim(); return t.Length > before.Length ? t : before; }
        static Game.Node NodeOf(object x) { return Game.NodeOf(x as string ?? Json.Str(x, "id")); }
        /// <summary>Files from Mobalytics end with a list of attribute points behind the ascendancy points. Those that don't stand in the main list as well are left over from other trees: with them the tree has too many points and falls apart.</summary>
        static HashSet<int> Stale(List<object> list)
        {
            int last = -1; HashSet<int> main = new HashSet<int>(), r = new HashSet<int>(); for (int i = 0; i < list.Count; i++) { Game.Node n = NodeOf(list[i]); if (n != null && n.Asc.Length > 0) last = i; } if (last < 0) return r; for (int i = 0; i <= last; i++) { Game.Node n = NodeOf(list[i]); if (n != null) main.Add(n.Num); }
            bool twice = false; for (int i = last + 1; i < list.Count; i++) { Game.Node n = NodeOf(list[i]); if (n == null) continue; if (n.Type != 6) return new HashSet<int>(); if (main.Contains(n.Num)) twice = true; else r.Add(n.Num); } return twice ? r : new HashSet<int>();
        }
        /// <summary>The attribute an attribute point is meant for: by name, or in the colours of Path of Exile (maxroll).</summary>
        static string Pick(string text) { return text.IndexOf("(200, 103, 110)", StringComparison.Ordinal) >= 0 ? "Strength" : text.IndexOf("(134, 189, 163)", StringComparison.Ordinal) >= 0 ? "Dexterity" : text.IndexOf("(162, 207, 251)", StringComparison.Ordinal) >= 0 ? "Intelligence" : text.IndexOf("Strength", StringComparison.OrdinalIgnoreCase) >= 0 ? "Strength" : text.IndexOf("Dexterity", StringComparison.OrdinalIgnoreCase) >= 0 ? "Dexterity" : text.IndexOf("Intelligence", StringComparison.OrdinalIgnoreCase) >= 0 ? "Intelligence" : ""; }
        /// <summary>Without an ascendancy: the class whose start the points touch. Two classes share each start, the title may say which one.</summary>
        static string ClassFrom(List<Stage> way, string title)
        {
            HashSet<int> all = new HashSet<int>(); foreach (Stage s in way) all.UnionWith(s.Want.Keys); string r = ""; foreach (Game.Cls c in Game.Classes) { bool here = false; foreach (Game.Node l in Game.NodeOf(c.Start).Links) if (all.Contains(l.Num)) here = true; if (!here) continue; bool named = title.IndexOf(c.Name, StringComparison.OrdinalIgnoreCase) >= 0; foreach (string a in c.Asc.Values) if (title.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0) named = true; if (named) return c.Name; if (r.Length == 0) r = c.Name; } return r;
        }
        /// <summary>A stat of a list like "Stat Priority" of Maxroll: "# to maximum Life", "(100-150)% increased Evasion Rating (local)". It only says what to look for, the most important first, and seldom how much. Null: the line isn't written like that.</summary>
        static Stat Wish(string line)
        {
            string t = Regex.Replace(line.Trim(), @"\s*\(local\)$", ""); if (t == "Allocates #") return new Stat(); if (t.IndexOf('#') < 0 && !Regex.IsMatch(t, @"\(\d+(?:\.\d+)?-\d+(?:\.\d+)?\)")) return null; Stat s = new Stat(); s.Must = false; bool first = true; t = Regex.Replace(t, @"\((\d+(?:\.\d+)?)-\d+(?:\.\d+)?\)", delegate(Match m) { if (first) s.Min = double.Parse(m.Groups[1].Value, En); first = false; return "#"; }); s.Text = t.StartsWith("# to ", StringComparison.Ordinal) ? "+" + t : t; return s;
        }
        /// <summary>"level_interval": [from, to], or one number: from there on.</summary>
        static void Interval(object x, out int from, out int to) { from = 1; to = 100; List<object> l = Json.List(x, "level_interval"); if (l.Count >= 2) { from = Json.ToInt(l[0]); to = Json.ToInt(l[1]); } else if (l.Count == 1) from = Json.ToInt(l[0]); else if (Json.Has(x, "level_interval")) from = Json.Int(x, "level_interval"); from = Math.Max(1, Math.Min(100, from)); to = to < from ? 100 : Math.Min(100, to); }
        /// <summary>A file of another program with levels for some points: each level where the tree changes begins a new stage.</summary>
        static List<Stage> Split(Stage s, object o)
        {
            Dictionary<int, int[]> when = new Dictionary<int, int[]>(); SortedDictionary<int, bool> cuts = new SortedDictionary<int, bool>(); foreach (object x in Json.List(o, "passives")) { Game.Node n = NodeOf(x); int from, to; if (n == null) continue; Interval(x, out from, out to); when[n.Num] = new int[] { from, to }; if (from > 1) cuts[from] = true; if (to < 100) cuts[to + 1] = true; }
            List<Stage> r = new List<Stage>(); if (cuts.Count == 0) { r.Add(s); return r; } List<int> at = new List<int> { 1 }; at.AddRange(cuts.Keys); for (int i = 0; i < at.Count; i++)
            {
                PobTree t = new PobTree(); t.Picks = s.Tree.Picks; foreach (int n in s.Tree.Nodes) { int[] w = when[n]; if (w[0] > at[i] || w[1] < at[i]) continue; t.Nodes.Add(n); int set = s.Tree.SetOf(n); if (set > 0) (set == 1 ? t.Set1 : set == 2 ? t.Set2 : t.Set3).Add(n); }
                Stage z = Route.Make(t); z.From = at[i]; z.To = i + 1 < at.Count ? at[i + 1] - 1 : Math.Max(z.To, at[i]); if (z.Points > 0) r.Add(z);
            }
            return r.Count > 0 ? r : new List<Stage> { s };
        }
        static readonly Regex Own = new Regex(@"^(?:Trial (\d), l|L)evel (\d{1,3})\b");
        /// <summary>Our own files say the level of each point, so nothing has to be guessed. False for others.</summary>
        static bool Exact(Build b, object o)
        {
            List<Take> list = new List<Take>(); bool any = false; int points = 0; HashSet<string> seen = new HashSet<string>(); foreach (object x in Json.List(o, "passives"))
            {
                Game.Node n = NodeOf(x); if (!Pob.Counts(n) || !seen.Add(n.Id)) continue; int from, to; Interval(x, out from, out to); string text = Json.Str(x, "additional_text"); Match m = Own.Match(text); Take t = new Take(); t.Node = n.Num; t.Id = n.Id; t.Set = text.IndexOf("weapon set 3", StringComparison.Ordinal) >= 0 ? 3 : Json.Int(x, "weapon_set"); t.Pick = n.Type == 6 ? Pick(text) : "";
                if (m.Success) { any = true; from = int.Parse(m.Groups[2].Value); if (m.Groups[1].Success) t.Trial = int.Parse(m.Groups[1].Value); } if (n.Asc.Length > 0 && t.Trial == 0) t.Trial = Math.Min(4, points++ / 2 + 1); t.Level = Math.Max(1, Math.Min(100, from)); int line = text.IndexOf('\n'); t.Why = m.Success && line > 0 ? text.Substring(line + 1) : Route.Gives(n, b.Class); list.Add(t);
                if (to < 100) { Take back = new Take(); back.Node = n.Num; back.Id = n.Id; back.Set = t.Set; back.Out = true; back.Level = to + 1; list.Add(back); }
            }
            if (!any) return false; Dictionary<Take, int> order = new Dictionary<Take, int>(); foreach (Take t in list) order[t] = order.Count; list.Sort(delegate(Take x, Take y) { return x.Level != y.Level ? x.Level.CompareTo(y.Level) : x.Out != y.Out ? (x.Out ? -1 : 1) : order[x].CompareTo(order[y]); }); b.Points.AddRange(list); return true;
        }
        static readonly Regex Numbered = new Regex(@"^\d+\. ");
        static Wear Gear(object x, Stage s)
        {
            Wear w = new Wear(); w.Slot = FromGame(Json.Str(x, "inventory_id"), Json.Int(x, "slot_x")); if (w.Slot.Length == 0) return null; int from, to; Interval(x, out from, out to); w.Name = Json.Str(x, "unique_name").Replace('\'', '’'); w.Unique = w.Must = w.Name.Length > 0; w.NeedLevel = from; w.Until = to < 100 ? to : 0; List<string> lines = new List<string>(Regex.Replace(Json.Str(x, "additional_text"), @"<[^<>{}]*>\{|[{}]", "").Split('\n')); for (int i = lines.Count - 1; i > 0; i--) { string l = lines[i].Trim(); if (l.Length > 0 && char.IsLower(l[0]) && Numbered.IsMatch(lines[i - 1].Trim())) { lines[i - 1] = lines[i - 1].Trim() + " " + l; lines.RemoveAt(i); } }      // one stat can stand on two lines
            lines.RemoveAll(delegate(string l) { return l.Trim().Length == 0; });
            if (!w.Unique)
            {
                if (lines.Count == 0) return null; if (Json.Str(x, "additional_text").StartsWith("<", StringComparison.Ordinal) && lines.Count > 1 && Game.BaseIn(lines[0]) == null) { PlanItem p = PlanItem.Read("Rarity: " + (Game.IsUnique(lines[0].Trim()) ? "UNIQUE" : "RARE") + "\n" + string.Join("\n", lines.ToArray(), 0, 2) + "\nImplicits: 0\n" + string.Join("\n", lines.ToArray(), 2, lines.Count - 2)); if (p.Info != null) { w.Stats = p.Stats; lines = new List<string> { p.Rarity == "UNIQUE" ? p.Name : "Rare " + p.Base }; } }      // Path of Building: name, base, then all stats
                string first = lines[0].Trim(); Game.BaseInfo i = Game.BaseIn(first); w.Base = i != null ? i.Name : ""; w.Name = Regex.Replace(first, @" \([^()]*\)$", "").Replace('\'', '’'); if (Game.IsUnique(first)) { w.Base = ""; w.Unique = w.Must = true; } if (i != null) { w.NeedLevel = Math.Max(from, i.Level > 0 ? i.Level : i.DropLevel); w.Str = i.Str; w.Dex = i.Dex; w.Int = i.Int; }
            }
            else if (lines.Count > 0) { Game.BaseInfo i = Game.BaseIn(lines[0].Trim()); if (i != null) { w.Base = i.Name; w.Str = i.Str; w.Dex = i.Dex; w.Int = i.Int; } }      // Maxroll writes the base of a unique in the first line
            foreach (string l in lines) if (Numbered.IsMatch(l.Trim()) && w.Stats.Count < 5) { Stat wish = Wish(Numbered.Replace(l.Trim(), "")); if (wish != null) { if (wish.Text.Length > 0) w.Stats.Add(wish); continue; } double sum = 0; int count = 0; string t = Numbered.Replace(l.Trim(), "").Replace(" or more on average", "").Replace(" or more", ""); t = Regex.Replace(t, @"\d+(?:\.\d+)?", delegate(Match r) { sum += double.Parse(r.Value, En); count++; return "#"; }); if (count == 0) continue; Stat y = new Stat(); y.Text = t; y.Min = Math.Round(sum / count, 1); y.Must = false; w.Stats.Add(y); }
            if (w.Unique && w.Str + w.Dex + w.Int == 0) foreach (Build o in Route.Own()) foreach (Wear y in o.Gear) if (y.Unique && !y.RuneOnly && y.Name == w.Name) { w.Str = y.Str; w.Dex = y.Dex; w.Int = y.Int; w.NeedLevel = Math.Max(w.NeedLevel, y.NeedLevel); if (w.Base.Length == 0) w.Base = y.Base; }      // the file only has the name
            w.Level = Math.Max(s.From, w.NeedLevel); List<Stat> first3 = w.Stats.FindAll(delegate(Stat z) { return z.Wish; }); if (first3.Count > 3) first3.RemoveRange(3, first3.Count - 3); w.Why = first3.Count > 0 && !w.Unique ? "Look for: " + string.Join(", ", first3.ConvertAll<string>(delegate(Stat z) { return z.Words; }).ToArray()) : "From the build file"; return w;
        }
        static GemPlan Gem(object x, Stage s)
        {
            string id = x as string ?? Json.Str(x, "id"); if (id.Length == 0) return null; Game.GemInfo i = Game.Gem(id); GemPlan g = new GemPlan(); int from, to; Interval(x, out from, out to); g.Gem = id; g.Name = NameOf(id, i); if (g.Name.Length == 0) return null; g.Level = Math.Max(s.From, Math.Max(from, from > 1 ? 1 : id.IndexOf("GemAscendancy", StringComparison.Ordinal) > 0 ? 22 : PlanGems.LevelOf(id)));      // a skill of the ascendancy comes with the first trial g.Until = to < 100 ? Math.Max(to, g.Level) : 0; string text = Regex.Replace(Json.Str(x, "additional_text"), @"<[^<>{}]*>\{|[{}]", ""); Match set = Regex.Match(text, @"weapon set ([123])"); if (set.Success) g.Set = set.Groups[1].Value[0] - '0'; g.Note = Pob.Short(text, 60);
            foreach (object y in Json.List(x, "support_skills")) { string sup = y as string ?? Json.Str(y, "id"); Game.GemInfo k = Game.Gem(sup); string n = NameOf(sup, k); if (n.Length > 0 && !g.Supports.Contains(n)) g.Supports.Add(n); } g.Why = i != null && (i.Type == "spirit" || Array.IndexOf(i.Tags, "persistent") >= 0) ? "Always on" : "Part of the build"; return g;
        }
        /// <summary>"Metadata/Items/Gem/SkillGemParrySword" gives "Parry Sword" when the gem isn't known.</summary>
        static string NameOf(string id, Game.GemInfo known) { if (known != null) return known.Name; string s = id.Substring(id.LastIndexOf('/') + 1).Replace("SkillGem", "").Replace("SupportGem", ""); return Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " ").Trim(); }
    }
}
