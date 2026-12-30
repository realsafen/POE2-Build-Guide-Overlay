using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>
    /// The file poe_api_response.json in Path of Building's program folder. At every Import, Path of Building writes the game's whole answer into it: gear, runes, gems, supports, points and quest rewards.
    /// So one click on Import is enough, nothing has to be saved. There is no login in this file. We only read it.
    /// </summary>
    static class PobLive
    {
        public const string Name = "poe_api_response.json"; static readonly CultureInfo En = CultureInfo.InvariantCulture;
        static readonly List<string> dirs = new List<string>(); static DateTime searched;
        /// <summary>Where the file is, or null. builds: the folder with the saved builds, a portable Path of Building keeps both in one place. only: look nowhere else (tests). Asked every two seconds, so it only looks at a handful of names.</summary>
        public static string Find(string builds, bool only)
        {
            if ((DateTime.UtcNow - searched).TotalSeconds > 30)
            {
                searched = DateTime.UtcNow; dirs.Clear(); if (!string.IsNullOrEmpty(builds)) try { dirs.Add(Path.GetDirectoryName(builds.TrimEnd('\\', '/'))); } catch (ArgumentException) { }
                if (!only) foreach (Environment.SpecialFolder f in new Environment.SpecialFolder[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }) { string d = Environment.GetFolderPath(f); if (d.Length > 0) dirs.Add(Path.Combine(d, "Path of Building Community (PoE2)")); }
                if (!only) foreach (Process p in Process.GetProcessesByName("Path of Building-PoE2")) using (p) try { dirs.Add(Path.GetDirectoryName(p.MainModule.FileName)); } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
            }
            string best = null; DateTime when = DateTime.MinValue; foreach (string d in dirs) { if (string.IsNullOrEmpty(d)) continue; string f = Path.Combine(d, Name); if (File.Exists(f) && File.GetLastWriteTimeUtc(f) > when) { best = f; when = File.GetLastWriteTimeUtc(f); } } return best;
        }

        /// <summary>Null when there is no character in it: after "Start" the file holds only the list of characters. Throws FormatException when it is something else.</summary>
        public static PobFile Read(string json)
        {
            object all = Json.Parse(json); if (!Json.Has(all, "character")) { if (Json.Has(all, "characters")) return null; throw new FormatException("This isn't a character"); } object c = Json.Map(all, "character"), tree = Json.Map(c, "passives"); PobFile f = new PobFile(); f.Imported = f.Real = true; f.Name = Json.Str(c, "name");
            if (f.Name.Length == 0 || Json.Int(c, "level") < 1) throw new FormatException("This isn't a character"); string cls = Json.Str(c, "class"); f.Class = Game.BaseClass(cls); f.Ascendancy = Game.AscendancyName(cls) != cls ? cls : ""; f.Level = Json.Int(c, "level"); f.CharacterHash = Pob.HashOf(f.Name); PobTree t = new PobTree(); f.Trees.Add(t);
            foreach (object x in Json.List(tree, "hashes")) Add(f, t, Json.ToInt(x), null); Dictionary<string, object> sets = Json.Map(tree, "specialisations"); foreach (string s in sets.Keys) Add(f, t, Json.List(sets, s), s.EndsWith("1") ? t.Set1 : s.EndsWith("2") ? t.Set2 : t.Set3);
            foreach (KeyValuePair<string, object> p in Json.Map(tree, "skill_overrides")) { int n; string id = Json.Str(p.Value, "id"); if (!int.TryParse(p.Key, NumberStyles.None, En, out n)) continue; foreach (string a in new string[] { "Strength", "Dexterity", "Intelligence" }) if (id.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0 && id.StartsWith("generic_attribute", StringComparison.Ordinal)) t.Picks[n] = a; Game.Node q = Game.NodeOf(n); if (q != null && q.Quest) { List<string> does = new List<string>(); foreach (object x in Json.List(p.Value, "stats")) does.Add(Clean(x as string)); f.Choices[q.Id] = does.ToArray(); } }
            foreach (string part in new string[] { "equipment", "jewels" }) foreach (object x in Json.List(c, part)) { string slot = SlotOf(x); if (slot.Length == 0) continue; Worn w = new Worn(); w.Slot = slot; w.Text = TextOf(x); f.Gear.Add(w); }
            foreach (object x in Json.List(c, "skills")) { GemHave g = Gem(x); if (g != null) f.Gems.Add(g); } Totals(f); return f;
        }

        // ---- the numbers of the character sheet, which the game doesn't send ------------------------------------------------
        static readonly string[] Resist = { "fire", "cold", "lightning", "chaos" }, Attribute = { "str", "dex", "int" }, Long = { "strength", "dexterity", "intelligence" };
        /// <summary>
        /// Adds them up from the class, the level, the points, the quest rewards and what is worn. Only plain lines count ("+10% to Fire Resistance"), nothing with a condition, like the character sheet itself.
        /// The penalty of the acts isn't in it: Pob.Into takes it off.
        /// </summary>
        static void Totals(PobFile f)
        {
            Game.Cls cls = Game.ClassOf(f.Class); if (cls == null || f.Trees[0].Nodes.Count == 0 && f.Level > 3 || f.Gear.Count == 0) return; Item all = new Item(); bool life = true; double rod = 0;      // without points or gear the sums would be wrong
            foreach (Worn w in f.Gear) { if (w.Slot == "Weapon set 2" || w.Slot == "Offhand set 2") continue; Item i = ItemText.Parse(w.Text); if (i == null) return; all.Mods.AddRange(i.Now ?? i.Mods); rod += i.Value("prop:Spirit"); }
            List<string> lines = new List<string>(); PobTree t = f.Trees[0]; foreach (int k in t.Nodes) { if (t.Set2.Contains(k) || t.Set3.Contains(k)) continue; string pick; if (t.Picks.TryGetValue(k, out pick)) { lines.Add("+5 to " + pick); continue; } Game.Node n = Game.NodeOf(k); if (n != null) lines.AddRange(n.StatsFor(f.Class)); }
            foreach (string id in f.Rewards) { string[] chosen; if (f.Choices.TryGetValue(id, out chosen)) { lines.AddRange(chosen); continue; } Game.Node n = Game.NodeOf(id); if (n != null) lines.AddRange(n.Stats); }
            foreach (string s in lines) { all.Mods.Add(new Mod(s, "")); if (Regex.IsMatch(s, "less maximum Life|Maximum Life (is|becomes)|granted by Strength|bonuses gained from Attributes|less Attributes", RegexOptions.IgnoreCase)) life = false; }
            foreach (string r in Resist) { double v = all.Value("sum:" + r + " resistance"), top = 75 + all.Value("+#% to Maximum " + r + " Resistance") + (r == "chaos" ? 0 : all.Value("+#% to all Maximum Elemental Resistances")); f.Stats[r] = Math.Min(v, top); f.Over[r] = Math.Max(0, v - top); } f.Penalty = 0;
            double[] own = { cls.Str, cls.Dex, cls.Int }; for (int i = 0; i < 3; i++) f.Stats[Attribute[i]] = Math.Round((own[i] + all.Value("sum:" + Long[i])) * (1 + (all.Value("#% increased " + Long[i]) + all.Value("#% increased Attributes")) / 100));
            f.Stats["spirit"] = Math.Round((rod + all.Value("+# to Spirit")) * (1 + all.Value("#% increased Spirit") / 100)); if (life) f.Stats["life"] = Math.Round((28 + 12 * (f.Level - 1) + 2 * f.Stats["str"] + all.Value("sum:life")) * (1 + all.Value("#% increased maximum Life") / 100));
        }
        static void Add(PobFile f, PobTree t, List<object> list, List<int> set) { foreach (object x in list) Add(f, t, Json.ToInt(x), set); }
        static void Add(PobFile f, PobTree t, int number, List<int> set)
        {
            Game.Node n = Game.NodeOf(number); if (n != null && n.Quest && n.Asc.Length == 0) { if (!f.Rewards.Contains(n.Id)) f.Rewards.Add(n.Id); return; } if (number <= 0 || t.Nodes.Contains(number)) return; t.Nodes.Add(number); if (set != null) set.Add(number);
        }
        static string SlotOf(object x)
        {
            string id = Json.Str(x, "inventoryId"); int at = Json.Int(x, "x");
            switch (id)
            {
                case "Weapon": return "Weapon"; case "Offhand": return "Offhand"; case "Weapon2": return "Weapon set 2"; case "Offhand2": return "Offhand set 2"; case "Helm": return "Helmet"; case "BodyArmour": return "Chest"; case "Ring": return "Ring 1"; case "Ring2": return "Ring 2"; case "Ring3": return "Ring 3"; case "AssassinCoin1": return "Coin 1"; case "AssassinCoin2": return "Coin 2";
                case "Gloves": case "Boots": case "Belt": case "Amulet": return id; case "Flask": return at == 0 ? "Life flask" : at == 1 ? "Mana flask" : at < 5 ? "Charm " + (at - 1) : ""; case "PassiveJewels": return at >= 0 && at < 6 ? "Jewel " + (at + 1) : "";
            }
            return "";
        }
        static GemHave Gem(object x)
        {
            GemHave g = new GemHave(); g.Name = Clean(Json.Str(x, "typeLine")); if (g.Name.Length == 0) g.Name = Clean(Json.Str(x, "baseType")); if (g.Name.Length == 0 || Json.Yes(x, "support")) return null; g.Level = (int)First(Value(x, "Level")); foreach (object p in Json.List(x, "properties")) foreach (object v in Json.List(p, "values")) { Match m = Regex.Match(Json.List(v).Count > 0 ? Clean(Json.List(v)[0] as string) : "", @"^(\d+) Levels? from Gem"); if (m.Success) g.Level = int.Parse(m.Groups[1].Value, En); }      // the first number counts gear and corruption too, only then the second line is there
            g.Quality = (int)First(Value(x, "Quality"));
            foreach (object s in Json.List(x, "socketedItems")) { string n = Clean(Json.Str(s, "typeLine")); if (n.Length > 0) g.Supports.Add(n); } int holes = Json.List(x, "gemSockets").Count; if (holes > 0) { g.Sockets = Math.Max(holes, g.Supports.Count); g.Free = g.Sockets - g.Supports.Count; g.Whole = true; } return g;
        }
        static string Value(object x, string property) { foreach (object p in Json.List(x, "properties")) if (Clean(Json.Str(p, "name")) == property) foreach (object v in Json.List(p, "values")) return Json.List(v).Count > 0 ? Json.List(v)[0] as string ?? "" : ""; return ""; }
        static double First(string s) { Match m = Regex.Match(s, @"-?\d+(\.\d+)?"); double d; return m.Success && double.TryParse(m.Value, NumberStyles.Float, En, out d) ? d : 0; }

        // ---- an item in the words of the game, as Ctrl+C gives it: ItemText reads it like any other -------------------------
        static readonly string[] Element = { "", "", "", "", "fire", "cold", "lightning", "chaos" };      // the site's numbers for the colour of a value
        /// <summary>"[Critical|Critical Hit] Chance" gives "Critical Hit Chance".</summary>
        public static string Clean(string s) { return Regex.Replace(s ?? "", @"\[(?:[^\]|]*\|)?([^\]]*)\]", "$1").Replace("\r", "").Trim(); }
        public static string TextOf(object x)
        {
            StringBuilder b = new StringBuilder(); string rarity = Json.Str(x, "rarity"), name = Clean(Json.Str(x, "name")), type = Clean(Json.Str(x, "typeLine")); if (rarity.Length == 0) rarity = new string[] { "Normal", "Magic", "Rare", "Unique" }[Math.Max(0, Math.Min(3, Json.Int(x, "frameType")))];
            b.Append("Rarity: ").Append(rarity).Append('\n'); if (name.Length > 0) b.Append(name).Append('\n'); b.Append(type.Length > 0 ? type : Clean(Json.Str(x, "baseType"))).Append('\n'); List<string> l = new List<string>();
            foreach (object p in Json.List(x, "properties"))
            {
                string n = Clean(Json.Str(p, "name")); List<object> v = Json.List(p, "values"); if (v.Count == 0) continue; List<string> part = new List<string>(); foreach (object o in v) { List<object> q = Json.List(o); string t = q.Count > 0 ? Clean(q[0] as string) : ""; int k = q.Count > 1 ? Json.ToInt(q[1]) : 0; part.Add(t + (k == 1 ? " (augmented)" : k > 3 && k < Element.Length ? " (" + Element[k] + ")" : "")); }
                if (n.IndexOf("{0}", StringComparison.Ordinal) >= 0) { for (int i = 0; i < part.Count; i++) n = n.Replace("{" + i + "}", part[i]); l.Add(n); } else l.Add(n + ": " + string.Join(", ", part.ToArray()));
            }
            Part(b, l); l.Clear(); foreach (object r in Json.List(x, "requirements")) { string n = Clean(Json.Str(r, "name")); foreach (object v in Json.List(r, "values")) { string t = Json.List(v).Count > 0 ? Json.List(v)[0] as string ?? "" : ""; l.Add(n == "Level" ? "Level " + t : t + " " + n); break; } } if (l.Count > 0) { string all = "Requires: " + string.Join(", ", l.ToArray()); l.Clear(); l.Add(all); Part(b, l); }
            int holes = Json.List(x, "sockets").Count; if (holes > 0) Part(b, new List<string>(new string[] { "Sockets: " + string.Join(" ", new List<string>(System.Linq.Enumerable.Repeat("S", holes)).ToArray()) })); List<string> runes = new List<string>(); foreach (object r in Json.List(x, "socketedItems")) { string n = Clean(Json.Str(r, "typeLine")); if (n.Length > 0) runes.Add("Rune: " + n); } Part(b, runes);
            if (Json.Int(x, "ilvl") > 0) Part(b, new List<string>(new string[] { "Item Level: " + Json.Int(x, "ilvl") })); Part(b, Mods(x, "enchantMods", " (enchant)")); Part(b, Mods(x, "runeMods", " (rune)")); Part(b, Mods(x, "implicitMods", " (implicit)"));
            l.Clear(); foreach (object g in Json.List(x, "grantedSkills")) foreach (object v in Json.List(g, "values")) if (Json.List(v).Count > 0) l.Add("Grants Skill: " + Clean(Json.List(v)[0] as string)); Part(b, l);
            l = new List<string>(); foreach (string k in new string[] { "fracturedMods", "explicitMods", "craftedMods", "desecratedMods" }) l.AddRange(Mods(x, k, k == "explicitMods" ? "" : " (" + k.Substring(0, k.Length - 4) + ")")); Part(b, l);
            l = new List<string>(); if (Json.Has(x, "identified") && !Json.Yes(x, "identified")) l.Add("Unidentified"); if (Json.Yes(x, "corrupted")) l.Add("Corrupted"); if (Json.Yes(x, "duplicated") || Json.Yes(x, "mirrored")) l.Add("Mirrored"); if (l.Count > 0) Part(b, l); return b.ToString();
        }
        static void Part(StringBuilder b, List<string> l) { if (l.Count == 0) return; b.Append("--------\n"); foreach (string s in l) b.Append(s).Append('\n'); }
        /// <summary>A line is a text, or an object with "description" and "flags" (since 1.0).</summary>
        static List<string> Mods(object x, string key, string mark)
        {
            List<string> l = new List<string>(); foreach (object m in Json.List(x, key))
            {
                string s = m as string ?? Json.Str(m, "description"), k = mark; if (k.Length == 0) foreach (string f in new string[] { "fractured", "desecrated", "crafted" }) if (Json.Yes(Json.Map(m, "flags"), f)) { k = " (" + f + ")"; break; } foreach (string line in Clean(s).Split('\n')) if (line.Trim().Length > 0) l.Add(line.Trim() + k);
            }
            return l;
        }
    }

    /// <summary>Quest rewards stand in the import as hidden points of the tree. So one import proves every quest that the log can't show.</summary>
    static class Rewards
    {
        static readonly string[] All = {
            "q0", "CroneDropUsed", "q2", "SpiritDraught1Used", "q4", "ManorGargoyleUsed", "q6", "Medallion", "q9", "KinarhaShrineActivated", "q11", "SnakeLadyPotion_", "q12", "SoulCoreConsumableUsed", "q14", "SpiritDraught2Used",
            "q16", "Act4Totem", "q17", "JusticeScaleActive", "q18", "NavaliCorpseActivated", "q21", "Tattoo1_", "q21", "Tattoo2", "q21", "Tattoo3", "q22", "WaterWheelVial-TitansHeadUsed", "q24", "GemcrustSkullUsed" };
        const string Head = "QuestFlagRewardPassive";
        /// <summary>Can an import prove this step at all?</summary>
        public static bool Knows(string step) { for (int i = 0; i < All.Length; i += 2) if (All[i] == step) return true; return false; }
        /// <summary>True when the character has every reward of this quest. at: since when we know it.</summary>
        public static bool Proves(string step, Character c, out DateTime at)
        {
            bool any = false; at = DateTime.MinValue; for (int i = 0; i < All.Length; i += 2) { if (All[i] != step) continue; DateTime t; if (!c.Rewards.TryGetValue(Head + All[i + 1], out t)) return false; any = true; if (t > at) at = t; } return any;
        }
    }
}
