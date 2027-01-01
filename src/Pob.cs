using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace BuildGuide
{
    /// <summary>What a Path of Building file holds.</summary>
    sealed class PobFile
    {
        public string Class = "", Ascendancy = "", Title = "", Notes = ""; public int Level;      // Ascendancy: the game's id ("Huntress3")
        public List<PobTree> Trees = new List<PobTree>(); public int ActiveTree; public List<Worn> Gear = new List<Worn>(); public List<GemHave> Gems = new List<GemHave>(); public Dictionary<string, double> Stats = new Dictionary<string, double>();      // Stats: names of Sheet.All
        public string Name = ""; public bool Real; public List<string> Rewards = new List<string>(); public Dictionary<string, string[]> Choices = new Dictionary<string, string[]>();      // only from PobLive. Name: of the character. Real: it is the game's own answer, never a plan. Rewards: quest rewards by the game's name. Choices: what he chose where a reward had several
        public bool Imported; public string CharacterHash = "";                                  // Imported: it came from "Import" of a real character, not a planned build
        public List<PobSet> GearSets = new List<PobSet>(), GemSets = new List<PobSet>();         // every set of the file, Gear and Gems are the active ones
        public int Penalty = -60; public Dictionary<string, double> Over = new Dictionary<string, double>(), Asks = new Dictionary<string, double>();      // Penalty: what the file takes off fire, cold and lightning resistance (by act). Over: resistance above the maximum. Asks: Strength, Dexterity and Intelligence that gear and gems need
        public PobTree Tree { get { return Trees.Count > 0 ? Trees[ActiveTree] : new PobTree(); } }
    }
    sealed class PobTree
    {
        public string Title = ""; public List<int> Nodes = new List<int>(), Set1 = new List<int>(), Set2 = new List<int>(), Set3 = new List<int>(); public Dictionary<int, string> Picks = new Dictionary<int, string>();      // Set3: only the Master at Arms has a third weapon set
        public Dictionary<int, string> Notes = new Dictionary<int, string>(); public List<int> Jewels = new List<int>(), Sockets = new List<int>();      // Notes: what the author wrote on a point. Jewels: item numbers, Sockets: the points they sit in
        public int SetOf(int node) { return Set1.Contains(node) ? 1 : Set2.Contains(node) ? 2 : Set3.Contains(node) ? 3 : 0; }
    }
    /// <summary>One item set or one skill set.</summary>
    sealed class PobSet { public string Title = ""; public bool Active; public List<Worn> Gear = new List<Worn>(); public List<PobGem> Gems = new List<PobGem>(); public Dictionary<string, int> Sockets = new Dictionary<string, int>(); }      // Sockets: "Jewel 1" and the point of the tree it sits in
    sealed class PobGem { public GemHave Have = new GemHave(); public string Id = "", Source = "", Slot = "", Note = ""; public bool Main; }      // Source: "Item:3:Gloomform, Waxed Jacket", "Tree:38813" or "Default Attack" when it isn't a gem of his own

    /// <summary>One element of an XML file, read without DTD and without other files, and never deeper or bigger than a build can be.</summary>
    sealed class Tag
    {
        public string Name = "", Text = ""; public readonly Dictionary<string, string> Has = new Dictionary<string, string>(); public readonly List<Tag> Kids = new List<Tag>();
        public string this[string key] { get { string v; return Has.TryGetValue(key, out v) ? v : ""; } }
        public Tag Kid(string name) { foreach (Tag t in Kids) if (t.Name == name) return t; return new Tag(); }
        public int Int(string key, int otherwise) { int v; return int.TryParse(this[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : otherwise; }

        /// <summary>Throws FormatException, whatever is wrong.</summary>
        public static Tag Read(string xml)
        {
            if (string.IsNullOrEmpty(xml) || xml.IndexOf('<') < 0) throw new FormatException("This isn’t a Path of Building file."); if (xml.Length > Pob.MaxText) throw new FormatException("This file is too big for a build.");
            StringBuilder clean = new StringBuilder(xml.Length); foreach (char c in xml) if (c >= ' ' || c == '\t' || c == '\n' || c == '\r') clean.Append(c);
            XmlReaderSettings set = new XmlReaderSettings(); set.DtdProcessing = DtdProcessing.Prohibit; set.XmlResolver = null; set.MaxCharactersFromEntities = 1024; set.MaxCharactersInDocument = Pob.MaxText + 1; set.CheckCharacters = false; set.IgnoreComments = true; set.IgnoreProcessingInstructions = true;
            try
            {
                Tag root = null; Stack<Tag> open = new Stack<Tag>(); Stack<StringBuilder> texts = new Stack<StringBuilder>(); int count = 0;
                using (XmlReader r = XmlReader.Create(new StringReader(clean.ToString().TrimStart('\uFEFF', ' ', '\t', '\r', '\n')), set))
                    while (r.Read())
                    {
                        if (r.NodeType == XmlNodeType.Element)
                        {
                            Tag t = new Tag(); t.Name = r.LocalName; bool empty = r.IsEmptyElement; if (++count > 300000 || open.Count > 40) throw new FormatException("This file is too big for a build.");
                            if (r.HasAttributes) { while (r.MoveToNextAttribute()) t.Has[r.LocalName] = r.Value; r.MoveToElement(); }
                            if (open.Count > 0) open.Peek().Kids.Add(t); else if (root == null) root = t; if (!empty) { open.Push(t); texts.Push(new StringBuilder()); }
                        }
                        else if (r.NodeType == XmlNodeType.EndElement) open.Pop().Text = texts.Pop().ToString();
                        else if (open.Count > 0 && (r.NodeType == XmlNodeType.Text || r.NodeType == XmlNodeType.CDATA || r.NodeType == XmlNodeType.SignificantWhitespace)) texts.Peek().Append(r.Value);
                    }
                if (root == null) throw new FormatException("This isn’t a Path of Building file."); return root;
            }
            catch (FormatException) { throw; }
            catch (Exception e) { throw new FormatException("This Path of Building file is damaged. Save it again in Path of Building.", e); }
        }
    }

    static class Pob
    {
        public const int MaxText = 8000000;                // characters. Real builds have 20,000 to 200,000
        /// <summary>Another place for the user's Documents ("--documents"), empty = ask Windows.</summary>
        public static string Documents = "";
        static readonly CultureInfo En = CultureInfo.InvariantCulture;
        static FormatException Bad(string s) { return new FormatException(s); }

        // ---- codes ------------------------------------------------------------------------------------------------------
        static readonly Regex Link = new Regex(@"^(www\.|pob2?:|[a-z0-9-]+(\.[a-z0-9-]+)+(/|$))", RegexOptions.IgnoreCase), Inside = new Regex(@"eN[A-Za-z0-9+/_-]{200,}={0,2}");
        /// <summary>A code as Path of Building and poe.ninja make it. Throws FormatException with a sentence for the player.</summary>
        public static string Decode(string code)
        {
            string s = (code ?? "").Trim().Trim('\uFEFF', '\u200B').Trim(); if (s.Length == 0) throw Bad("Nothing was copied. Copy a Path of Building code first."); if (s.Length > MaxText) throw Bad("This is too long for a Path of Building code.");
            if (s.StartsWith("<?xml", StringComparison.Ordinal) || s.StartsWith("<PathOfBuilding", StringComparison.Ordinal)) return s;
            s = s.Trim('`', '"', '\'', '<', '>', ' ', '\r', '\n'); if (s.IndexOf("://", StringComparison.Ordinal) >= 0 || Link.IsMatch(s)) throw Bad("This is a link. Open it, press Copy, then try again.");
            StringBuilder b = new StringBuilder(s.Length); bool fits = true; foreach (char c in s) { if (char.IsWhiteSpace(c) || c == '\u200B' || c == '\u00AD' || c == '=') continue; if (c < 128 && (char.IsLetterOrDigit(c) || c == '+' || c == '/' || c == '-' || c == '_')) b.Append(c == '-' ? '+' : c == '_' ? '/' : c); else { fits = false; break; } }
            if (!fits) { Match m = Inside.Match(s); if (!m.Success) throw Bad("This isn’t a Path of Building code."); return Decode(m.Value); }      // the code stands in the middle of a message
            if (b.Length < 40) throw Bad("This isn’t a Path of Building code."); if (b.Length % 4 == 1) throw Bad("This code isn’t complete. Copy all of it, then try again.");
            byte[] z; try { z = Convert.FromBase64String(b.ToString().PadRight((b.Length + 3) / 4 * 4, '=')); } catch (FormatException) { throw Bad("This isn’t a Path of Building code."); }
            if ((z[0] & 15) != 8 || ((z[0] << 8) + z[1]) % 31 != 0 || (z[1] & 32) != 0) throw Bad("This isn’t a Path of Building code.");
            MemoryStream text = new MemoryStream(); uint lo = 1, hi = 0;
            try
            {
                using (DeflateStream d = new DeflateStream(new MemoryStream(z, 2, z.Length - 2), CompressionMode.Decompress))
                {
                    byte[] part = new byte[16384]; int n; while ((n = d.Read(part, 0, part.Length)) > 0) { if (text.Length + n > MaxText) throw Bad("This code is too big for a build."); text.Write(part, 0, n); for (int i = 0; i < n; i++) { lo = (lo + part[i]) % 65521; hi = (hi + lo) % 65521; } }
                }
            }
            catch (FormatException) { throw; }
            catch (Exception) { throw Bad("This code is damaged or not complete. Copy all of it, then try again."); }
            string xml = Encoding.UTF8.GetString(text.GetBuffer(), 0, (int)text.Length); uint sum = ((uint)z[z.Length - 4] << 24) + ((uint)z[z.Length - 3] << 16) + ((uint)z[z.Length - 2] << 8) + z[z.Length - 1];
            if (xml.IndexOf("<PathOfBuilding", StringComparison.Ordinal) < 0 && sum == (hi << 16) + lo) throw Bad("This isn’t a Path of Building code.");
            if (sum != (hi << 16) + lo && !xml.TrimEnd().EndsWith("</PathOfBuilding2>", StringComparison.Ordinal)) throw Bad("This code is damaged or not complete. Copy all of it, then try again."); return xml;
        }

        // ---- files ------------------------------------------------------------------------------------------------------
        static readonly Dictionary<string, string> StatNames = new Dictionary<string, string> { { "FireResist", "fire" }, { "ColdResist", "cold" }, { "LightningResist", "lightning" }, { "ChaosResist", "chaos" }, { "Str", "str" }, { "Dex", "dex" }, { "Int", "int" }, { "Life", "life" }, { "Mana", "mana" }, { "EnergyShield", "shield" }, { "Armour", "armour" }, { "Evasion", "evasion" }, { "Spirit", "spirit" }, { "EffectiveMovementSpeedMod", "speed" } };
        /// <summary>Throws FormatException with a sentence for the player.</summary>
        public static PobFile Read(string xml)
        {
            Tag root = Tag.Read(xml); if (root.Name == "PathOfBuilding") throw Bad("This build is for Path of Exile 1."); if (root.Name != "PathOfBuilding2") throw Bad("This isn’t a Path of Building file."); if (root.Kid("Build").Name.Length == 0) throw Bad("This Path of Building file is empty.");
            Tag build = root.Kid("Build"), items = root.Kid("Items"), skills = root.Kid("Skills"), tree = root.Kid("Tree"); PobFile f = new PobFile(); f.Level = Math.Max(1, Math.Min(100, build.Int("level", 1))); f.Class = build["className"]; f.Notes = Plain(root.Kid("Notes").Text);

            string inside = ""; int active = tree.Int("activeSpec", 1), n = 0;
            foreach (Tag s in tree.Kids) if (s.Name == "Spec") { PobTree t = ReadTree(s); f.Trees.Add(t); if (++n == active || f.Trees.Count == 1) { f.ActiveTree = f.Trees.Count - 1; inside = s["ascendancyInternalId"]; } }
            f.Title = f.Tree.Title; f.Ascendancy = Game.AscendancyName(inside) != inside ? inside : Game.AscendancyId(build["ascendClassName"]); if (Game.ClassOf(f.Class) == null) { f.Class = ""; if (Game.ClassOf(f.Ascendancy) != null) f.Class = Game.BaseClass(f.Ascendancy); else foreach (Game.Cls c in Game.Classes) if (f.Class.Length == 0 && f.Tree.Nodes.Contains(c.Start)) f.Class = c.Name; } else f.Class = Game.BaseClass(f.Class);

            foreach (Tag s in build.Kids)
            {
                double v; string name; if (s.Name != "PlayerStat" || !double.TryParse(s["value"], NumberStyles.Float, En, out v) || double.IsNaN(v) || double.IsInfinity(v)) continue;
                if (StatNames.TryGetValue(s["stat"], out name)) f.Stats[name] = name == "speed" ? Math.Round((v - 1) * 100, 1) : Math.Round(v); else if (s["stat"].StartsWith("Req", StringComparison.Ordinal) && StatNames.TryGetValue(s["stat"].Substring(3), out name)) f.Asks[name] = Math.Round(v); else if (s["stat"].EndsWith("ResistOverCap", StringComparison.Ordinal) && StatNames.TryGetValue(s["stat"].Replace("OverCap", ""), out name)) f.Over[name] = Math.Round(v);
            }
            Tag config = root.Kid("Config"); List<Tag> inputs = new List<Tag>(config.Kids); foreach (Tag c in config.Kids) if (c.Name == "ConfigSet" && c["id"] == config["activeConfigSet"]) inputs.AddRange(c.Kids); foreach (Tag c in inputs) if (c.Name == "Input" && c["name"] == "resistancePenalty") f.Penalty = c.Int("number", -60);

            // items: every set of the file. Old files have the slots without a set around them
            Dictionary<int, string> texts = new Dictionary<int, string>(); foreach (Tag i in items.Kids) if (i.Name == "Item") texts[i.Int("id", 0)] = Lines(i.Text); List<Tag> sets = new List<Tag>(); foreach (Tag s in items.Kids) if (s.Name == "ItemSet") sets.Add(s); if (sets.Count == 0) sets.Add(items);
            foreach (Tag s in sets)
            {
                PobSet g = new PobSet(); g.Title = s["title"]; g.Active = sets.Count == 1 || s["id"] == items["activeItemSet"]; f.GearSets.Add(g); string text;
                foreach (Tag slot in s.Kids) { string where = slot.Name == "Slot" ? Slots.FromPob(slot["name"]) : ""; if (where.Length > 0 && texts.TryGetValue(slot.Int("itemId", 0), out text) && text.Length > 0) { Worn w = new Worn(); w.Slot = where; w.Text = text; w.From = Sources.Pob; g.Gear.Add(w); } }
            }
            PobSet mine = Active(f.GearSets); foreach (PobSet g in f.GearSets) Jewels(g, g != mine && f.Trees.Count == f.GearSets.Count ? f.Trees[f.GearSets.IndexOf(g)] : f.Tree, texts); f.Gear = mine.Gear;

            List<Tag> groups = new List<Tag>(); foreach (Tag s in skills.Kids) if (s.Name == "SkillSet") groups.Add(s); if (groups.Count == 0) groups.Add(skills); int main = build.Int("mainSocketGroup", 1);
            foreach (Tag s in groups) { PobSet g = new PobSet(); g.Title = s["title"]; g.Active = groups.Count == 1 || s["id"] == skills["activeSkillSet"]; f.GemSets.Add(g); int at = 0; foreach (Tag k in s.Kids) if (k.Name == "Skill") { PobGem x = ReadGem(k); at++; if (x == null) continue; x.Main = g.Active && at == main; g.Gems.Add(x); } }
            foreach (PobGem g in Active(f.GemSets).Gems) f.Gems.Add(g.Have);

            // a real character: Path of Building noted whose it is, took his level, and every item has the number the game gave it. An item that was made up in Path of Building has none
            f.CharacterHash = Regex.IsMatch(root.Kid("Import")["lastCharacterHash"], "^[0-9a-fA-F]{40}$") ? root.Kid("Import")["lastCharacterHash"].ToLowerInvariant() : ""; f.Imported = f.CharacterHash.Length > 0 && build["characterLevelAutoMode"] != "true"; foreach (Worn w in f.Gear) if (w.Text.IndexOf("\nUnique ID: ", StringComparison.Ordinal) < 0) f.Imported = false; return f;
        }
        static PobSet Active(List<PobSet> sets) { foreach (PobSet s in sets) if (s.Active) return s; return sets.Count > 0 ? sets[0] : new PobSet(); }
        static List<int> Numbers(string s) { List<int> r = new List<int>(); int v; HashSet<int> seen = new HashSet<int>(); foreach (string x in s.Split(',')) if (int.TryParse(x, NumberStyles.Integer, En, out v) && seen.Add(v)) r.Add(v); return r; }
        static string Lines(string s) { StringBuilder b = new StringBuilder(); foreach (string x in s.Split('\n')) { string t = x.Trim(); if (t.Length == 0) continue; if (b.Length > 0) b.Append('\n'); b.Append(t); } return b.ToString(); }
        /// <summary>Without the colour marks of Path of Building ("^7", "^xE05030").</summary>
        static string Plain(string s) { return Regex.Replace(s, @"\^(x[0-9A-Fa-f]{6}|[0-9])", "").Trim(); }

        static PobTree ReadTree(Tag s)
        {
            PobTree t = new PobTree(); t.Title = Plain(s["title"]); t.Nodes = Numbers(s["nodes"]);
            foreach (Tag k in s.Kids)
            {
                if (k.Name == "WeaponSet1") t.Set1 = Numbers(k["nodes"]); else if (k.Name == "WeaponSet2") t.Set2 = Numbers(k["nodes"]); else if (k.Name == "WeaponSet3") t.Set3 = Numbers(k["nodes"]);
                else if (k.Name == "Sockets") { foreach (Tag j in k.Kids) if (j.Name == "Socket" && j.Int("itemId", 0) > 0) { t.Jewels.Add(j.Int("itemId", 0)); t.Sockets.Add(j.Int("nodeId", 0)); } }
                else if (k.Name == "Notes") { foreach (Tag j in k.Kids) if (j.Int("nodeId", 0) > 0) t.Notes[j.Int("nodeId", 0)] = Plain(j.Text.Length > 0 ? j.Text : j["text"]); }
                else if (k.Name == "Overrides") foreach (Tag a in k.Kids) if (a.Name == "AttributeOverride") { foreach (int x in Numbers(a["strNodes"])) t.Picks[x] = "Strength"; foreach (int x in Numbers(a["dexNodes"])) t.Picks[x] = "Dexterity"; foreach (int x in Numbers(a["intNodes"])) t.Picks[x] = "Intelligence"; }
            }
            return t;
        }
        static void Jewels(PobSet set, PobTree t, Dictionary<int, string> texts)
        {
            int n = 0; string text; for (int i = 0; i < t.Jewels.Count; i++) if (texts.TryGetValue(t.Jewels[i], out text) && text.Length > 0 && Array.IndexOf(Slots.All, "Jewel " + (n + 1)) >= 0) { Worn w = new Worn(); w.Slot = "Jewel " + ++n; w.Text = text; w.From = Sources.Pob; set.Gear.Add(w); set.Sockets[w.Slot] = t.Sockets[i]; }
        }
        /// <summary>One skill with everything that sits in it. Null when it is switched off or was taken out.</summary>
        static PobGem ReadGem(Tag s)
        {
            if (s["removed"] == "true" || (s["enabled"] == "false" && s["active"] != "true")) return null; PobGem g = new PobGem(); g.Source = s["source"]; g.Slot = s["slot"]; List<Tag> all = new List<Tag>(); foreach (Tag k in s.Kids) if (k.Name == "Gem" && k["enabled"] != "false" && k["nameSpec"].Length > 0) all.Add(k);
            Tag own = null; int skip = s.Int("mainActiveSkill", 1) - 1; foreach (Tag k in all) if (!Supports(k) && (own == null || skip-- > 0)) own = k; if (own == null) return null;
            g.Id = own["gemId"]; g.Note = Plain(own["note"]); GemHave h = g.Have; h.Name = own["nameSpec"]; h.Level = own.Int("level", 0); h.Quality = own.Int("quality", 0); h.From = Sources.Pob; foreach (Tag k in all) if (k != own) h.Supports.Add(k["nameSpec"]);
            bool one = s["set1"] != "false", two = s["set2"] != "false"; h.Set = one && !two ? 1 : two && !one ? 2 : !one && s["set3"] != "false" ? 3 : 0; return g;
        }
        static bool Supports(Tag gem) { Game.GemInfo g = Game.Gem(gem["gemId"]); return g != null ? g.Type == "support" : gem["gemId"].IndexOf("/SupportGem", StringComparison.Ordinal) >= 0; }

        // ---- folder -----------------------------------------------------------------------------------------------------
        /// <summary>The user's Documents: where Windows says they are, and the two usual places when they were moved to OneDrive or back.</summary>
        public static List<string> DocumentFolders()
        {
            List<string> r = new List<string>(); if (Documents.Length > 0) { r.Add(Documents); return r; } string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), drive = Environment.GetEnvironmentVariable("OneDrive") ?? "";
            foreach (string d in new string[] { Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), home.Length > 0 ? Path.Combine(home, "Documents") : "", drive.Length > 0 ? Path.Combine(drive, "Documents") : "", home.Length > 0 ? Path.Combine(home, "OneDrive", "Documents") : "" }) if (d.Length > 0 && !r.Contains(d)) r.Add(d); return r;
        }
        static int looked; static string beside;
        /// <summary>The folder with saved builds, or null. Files may lie in folders below it. Never opens Path of Building's Settings.xml: that file holds the login.</summary>
        public static string FindFolder()
        {
            foreach (string d in DocumentFolders()) { string p = Path.Combine(d, "Path of Building (PoE2)", "Builds"); if (Directory.Exists(p)) return p; } if (Documents.Length > 0) return null;
            // without an installation the builds lie next to the program. It can be found while it runs. This costs a few milliseconds, so not every time
            int now = Environment.TickCount; if (looked != 0 && now - looked < 30000 && now - looked >= 0) return beside; looked = now | 1; beside = null; foreach (string name in new string[] { "Path of Building-PoE2", "Path of Building" }) foreach (Process x in Process.GetProcessesByName(name)) using (x) { try { string p = Path.Combine(Path.GetDirectoryName(x.MainModule.FileName) ?? "", "Builds"); if (Directory.Exists(p)) beside = p; } catch (Exception) { } }      // it may belong to an administrator, then it stays unknown
            return beside;
        }
        /// <summary>False for files that never hold a build, above all Settings.xml with the login.</summary>
        public static bool IsBuildName(string file) { string n = Path.GetFileName(file ?? ""); return n.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && !n.StartsWith("Settings", StringComparison.OrdinalIgnoreCase); }

        // ---- a real character -------------------------------------------------------------------------------------------
        /// <summary>How Path of Building notes whose character it is: SHA-1 of the name.</summary>
        public static string HashOf(string name) { using (SHA1 s = SHA1.Create()) { StringBuilder b = new StringBuilder(); foreach (byte x in s.ComputeHash(Encoding.UTF8.GetBytes(name ?? ""))) b.Append(x.ToString("x2")); return b.ToString(); } }
        public static bool Belongs(PobFile f, string name) { return f.CharacterHash.Length > 0 && !string.IsNullOrEmpty(name) && f.CharacterHash == HashOf(name); }
        /// <summary>A real point of the tree: not the start of a class, not a quest reward, not one that comes for free.</summary>
        public static bool Counts(Game.Node n) { return n != null && n.Type != 4 && n.Type != 5 && !n.Free; }

        /// <summary>Puts gear, gems, tree and numbers of an imported character into ours. Newer facts always stay. Returns "" when it was taken over, otherwise one sentence why not: then nothing was changed.</summary>
        public static string Into(PobFile f, Character c, DateTime at, string fileName)
        {
            if (!f.Imported) return "This file is a planned build, not an imported character."; if (!Belongs(f, c.Name)) return "This file belongs to another character."; bool logged = c.LevelAt != DateTime.MinValue;
            if (f.Real)
            {
                if (f.Level < c.Level - 2) return "Path of Building still got level " + f.Level + " from the game. Go through a door, then press Import again."; if (logged && f.Level > c.Level && at < c.LevelAt) return "That import is from an older character with the same name.";
            }
            else if (f.Level < c.Level - 2) return "This file is from level " + f.Level + ". Press Import again in Path of Building."; else if (logged && f.Level > c.Level + 2) return "The file says level " + f.Level + ", the game’s log says " + c.Level + ". It looks like a plan, so nothing was taken over.";
            Dictionary<string, DateTime> pts = new Dictionary<string, DateTime>(); int normal = 0; PobTree t = f.Tree; DateTime when = f.Level < c.Level && logged && c.LevelAt < at ? c.LevelAt.AddSeconds(-1) : at;      // a lower level: it was imported before the last level-up, whenever it was saved
            foreach (int k in t.Nodes) { Game.Node n = Game.NodeOf(k); if (!Counts(n)) continue; pts[n.Id] = when; if (n.Asc.Length == 0) normal++; } normal -= t.Set1.Count + t.Set2.Count + t.Set3.Count - Math.Max(t.Set1.Count, Math.Max(t.Set2.Count, t.Set3.Count));
            // the tree of the file can be a plan although the character is real. The log knows most of the real points
            int known = 0, same = 0, mine = 0; foreach (string id in c.Points.Keys) { Game.Node n = Game.NodeOf(id); if (!Counts(n)) continue; known++; if (n.Asc.Length == 0) mine++; if (pts.ContainsKey(id)) same++; }
            int most = f.Level - 1 + Route.QuestPoints; if (c.PointsWhole && mine <= c.Level + 1 + c.QuestPoints) most = Math.Min(most, Math.Max(f.Level, c.Level) + 1 + c.QuestPoints);      // the log has counted the points from quests, it may be off by one quest
            if (!f.Real) if (normal > most + Route.Granted(t.Nodes) || (Math.Min(known, pts.Count) >= 8 && same < 0.6 * Math.Min(known, pts.Count))) return "The tree in this file is a plan, not the one you have. Press Import again in Path of Building.";

            if (f.Level > c.Level && at > c.LevelAt) { c.Level = f.Level; c.LevelAt = at; } if (f.Ascendancy.Length > 0 && (c.Class.Length == 0 || c.Class == f.Class)) c.Class = Game.AscendancyName(f.Ascendancy); else if (c.Class.Length == 0) c.Class = f.Class;
            if (f.Gear.Count > 0) { foreach (string slot in Slots.All) { Worn old; if (c.Gear.TryGetValue(slot, out old) && old.At <= when) c.Gear.Remove(slot); } foreach (Worn w in f.Gear) if (!c.Gear.ContainsKey(w.Slot)) { Worn x = new Worn(); x.Slot = w.Slot; x.Text = w.Text; x.From = Sources.Pob; x.At = when; c.Gear[w.Slot] = x; } }
            if (f.Gems.Count > 0) c.Gems = GemCheck.Import(c.Gems, f.Gems, when);
            // only gear was imported: without the tree the numbers are wrong
            if (pts.Count > 0 || f.Level < 3) foreach (KeyValuePair<string, double> s in f.Stats) { Known old; if (!c.Stats.TryGetValue(s.Key, out old) || old.At <= when) c.Stats[s.Key] = new Known(s.Key == "fire" || s.Key == "cold" || s.Key == "lightning" ? Resistance(f, s.Key, c) : s.Value, when, Sources.Pob); }

            foreach (string id in f.Rewards) c.Rewards[id] = when;
            // the log wins where it is younger than the file. The game's own answer can be some minutes behind the game, and it also shows what was undone and never logged
            if (pts.Count > 0 && (f.Real || !(c.PointsWhole && c.PointsFrom == Sources.Log && c.PointsAt > when)))
            {
                DateTime since = f.Real ? when.AddMinutes(-15) : when; foreach (KeyValuePair<string, DateTime> p in c.Points) if (p.Value > since || pts.ContainsKey(p.Key)) pts[p.Key] = p.Value; foreach (KeyValuePair<string, DateTime> p in c.Refunds) if (p.Value > since) pts.Remove(p.Key);
                c.Points = pts; if (c.PointsAt <= when) c.PointsAt = when; c.PointsFrom = Sources.Pob; c.PointsWhole = true; c.TreeYes.Clear(); c.TreeNo.Clear(); c.TreeGone.Clear(); c.TreeMaybe.Clear(); if (f.Real) { c.Picks.Clear(); c.Sets.Clear(); foreach (KeyValuePair<int, string> p in t.Picks) { Game.Node n = Game.NodeOf(p.Key); if (n != null && pts.ContainsKey(n.Id)) c.Picks[n.Id] = p.Value; } int one = 0, two = 0; foreach (int k in t.Set1) { c.Sets[Game.NodeOf(k).Id] = 1; one++; } foreach (int k in t.Set2) { c.Sets[Game.NodeOf(k).Id] = 2; two++; } c.SetUsed = one + "/" + two; }
            }
            c.PobFile = fileName ?? ""; c.PobAt = at.Ticks % TimeSpan.TicksPerSecond == 0 ? at : at.AddTicks(TimeSpan.TicksPerSecond - at.Ticks % TimeSpan.TicksPerSecond); return "";      // characters are saved with whole seconds: rounded up, so the same file isn't new again after a restart
        }
        /// <summary>The same character at the same moment as in his last import: then the file only adds numbers that the game's answer doesn't hold (mana, armour, speed). With anything changed it is a plan.</summary>
        public static bool Adds(PobFile f, Character c)
        {
            if (!f.Imported || !Belongs(f, c.Name) || f.Level != c.Level) return false; int same = 0; foreach (Worn w in f.Gear) { Worn o; if (!c.Gear.TryGetValue(w.Slot, out o)) return false; Item a = ItemText.Parse(w.Text), b = ItemText.Parse(o.Text); if (a == null || b == null || a.Base != b.Base || a.Name != b.Name) return false; same++; }
            if (same == 0 || same != c.Gear.Count) return false; foreach (KeyValuePair<string, double> s in f.Stats) if (!c.Stats.ContainsKey(s.Key) || c.Stats[s.Key].From == Sources.Pob && s.Key != "fire" && s.Key != "cold" && s.Key != "lightning") c.Stats[s.Key] = new Known(s.Value, c.PobAt, Sources.Pob); return true;
        }
        /// <summary>The game takes off 10% fire, cold and lightning resistance for every act that is done. Path of Building often counts as if all six were done.</summary>
        static double Resistance(PobFile f, string name, Character c)
        {
            int now = -10 * (ActOf(c) - 1); double v = f.Stats[name], over; f.Over.TryGetValue(name, out over); return over > 0 ? Math.Min(v, v + over - f.Penalty + now) : Math.Min(Math.Max(75, v), v - f.Penalty + now);
        }
        static int ActOf(Character c)
        {
            int level = c.Level >= 65 ? 7 : c.Level >= 61 ? 6 : c.Level >= 53 ? 5 : c.Level >= 45 ? 4 : c.Level >= 31 ? 3 : c.Level >= 16 ? 2 : 1; Game.Area a = Game.AreaOf(c.Area); int here = a == null ? 0 : a.Kind == "map" ? 7 : a.Kind == "campaign" || a.Kind == "town" ? a.Act : 0; return here < 1 || here > 7 || here < level - 1 ? level : here;
        }

        // ---- a planned build --------------------------------------------------------------------------------------------
        /// <summary>Makes a build with steps from any Path of Building file. Levels are worked out: Guessed = true. Throws FormatException when there is no tree in it.</summary>
        public static Build ToBuild(PobFile f, string name)
        {
            Game.Cls cls = Game.ClassOf(f.Class); if (cls == null) throw Bad("This build has a class this program doesn’t know."); List<string> left = new List<string>(); List<Stage> stages = Route.Stages(f, left); if (stages.Count == 0) throw Bad("There is no passive tree in this build.");
            Build b = new Build(); b.Guessed = true; b.Class = cls.Name; b.Ascendancy = f.Ascendancy; b.Name = Short((name ?? "").Trim().Length > 0 ? name : f.Title.Length > 0 && f.Title != "Default" ? f.Title : (f.Ascendancy.Length > 0 ? Game.AscendancyName(f.Ascendancy) : cls.Name) + ", level " + f.Level, 40); b.Source = Sources.Pob; b.Patch = Route.Patch;
            if (left.Count > 0) b.Notes.Add("Not used from the file, other versions of the tree: " + string.Join(", ", left.ToArray())); foreach (Stage s in stages) foreach (Worn w in f.Gear) if (w.Text.IndexOf("without being connected", StringComparison.OrdinalIgnoreCase) >= 0) s.Jumps = true; bool order = Route.Fill(b, stages); PlanGear.Fill(b, f, stages); PlanGems.Fill(b, f, stages); Target t = new Target(); t.Level = f.Level; t.Why = "Gear and gems of the build need it"; foreach (KeyValuePair<string, double> a in f.Asks) if (a.Value > 0) t.Min[a.Key] = a.Value; if (t.Min.Count > 0) b.Targets.Add(t); Route.Finish(b, order ? Route.FileOrder : Route.OwnOrder); return b;
        }
        public static string Short(string s, int most) { s = Regex.Replace(s, @"\s+", " ").Trim(); if (s.Length <= most) return s; int cut = s.LastIndexOf(' ', most - 1); return s.Substring(0, cut > most / 2 ? cut : most).TrimEnd(' ', ',', '-', '/', '('); }
        public static string Slug(string s) { return Regex.Replace(Regex.Replace(s.ToLowerInvariant().Replace("'", "").Replace("’", ""), "[^a-z0-9]+", "-"), "^-+|-+$", ""); }
    }

    /// <summary>One tree of a build, and the levels it is meant for.</summary>
    sealed class Stage
    {
        public string Title = ""; public int From = 1, To = 100, Points; public bool Marked, Titled, Active, Jumps; public PobTree Tree = new PobTree();      // Marked: the title says for which part of the game it is, Titled: with a level. Jumps: a jewel allows points that hang on nothing
        public readonly Dictionary<int, int> Want = new Dictionary<int, int>(); public readonly List<int> Asc = new List<int>();      // Want: node, and the weapon set it belongs to (0 = all)
    }

    /// <summary>Works out in which order and at which level the points of one tree, or of several trees one after the other, are taken.</summary>
    static class Route
    {
        public const string Patch = "1.0"; public const int QuestPoints = 24;
        // passive points a character has at each level (index = level - 1) when the quests are done on the way, from the levelling guide. After 65 it is one per level
        static readonly int[] Pts = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 11, 12, 15, 16, 17, 18, 19, 20, 21, 22, 23, 26, 27, 28, 29, 30, 31, 32, 35, 36, 37, 38, 39, 40, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 55, 56, 57, 62, 63, 64, 65, 66, 67, 68, 69, 70, 73, 74, 75, 78, 79, 80, 81, 84, 85, 88 };
        static readonly int[] ActEnd = { 15, 30, 44, 52, 60, 65 }, Trials = { 22, 38, 65, 75 };
        static readonly HashSet<int> Choices = new HashSet<int> { 37, 1718, 49874, 12795, 57253 };      // ascendancy points that come with the one before them (Artefacts of the Master at Arms, paths of the Pathfinder)
        public static int PointsAt(int level) { return level < 1 ? 0 : level <= 65 ? Pts[level - 1] : Pts[64] + level - 65; }
        static readonly Regex Grants = new Regex(@"^Grants (\d+) Passive Skill Point"), Turns = new Regex(@"^(\d+) Passive Skill Points become Weapon Set");
        /// <summary>Some ascendancies give extra points, or let more points be used for one weapon set only. They count from the level after the trial.</summary>
        static int Extra(List<Take> asc, int level, Regex what) { List<int> n = new List<int>(); foreach (Take t in asc) if (t.Level < level) n.Add(t.Node); return Sum(n, what); }
        static int Sum(List<int> nodes, Regex what) { int n = 0; foreach (int k in nodes) { Game.Node x = Game.NodeOf(k); if (x != null && x.Asc.Length > 0) foreach (string s in x.Stats) { Match m = what.Match(s); if (m.Success) n += int.Parse(m.Groups[1].Value); } } return n; }
        /// <summary>Extra points from the ascendancy points in a tree.</summary>
        public static int Granted(List<int> nodes) { return Sum(nodes, Grants); }
        public static int LevelFor(int points) { for (int l = 1; l < 100; l++) if (PointsAt(l) >= points) return l; return 100; }

        // ---- which trees, for which levels ------------------------------------------------------------------------------
        /// <summary>"Lvl 23-46" gives 23 and 46, "about level 70" gives 0 and 70, "65+" gives 65 and 0, "Act 3" the end of the act. False when the title names no level.</summary>
        public static bool Levels(string title, out int from, out int to)
        {
            from = to = 0; string s = Pob.Short(title ?? "", 200); s = Regex.Replace(s, @"(?i)\[?\bv?\d+\.\d+\w*\]?|\b\d+\s*(points?|pts|passives?|nodes?|div\w*|ex\w*)\b|\b20\d\d\b", " "); const string L = @"(?:levels?|lvls?|lv|l)\.?\s*", To = @"\s*(?:-|–|—|to|until)\s*"; int a, b;
            Match m = Regex.Match(s, @"(?i)\b(?:" + L + @")?(\d{1,3})" + To + "(?:" + L + @")?(\d{1,3})\b"); if (m.Success) { a = int.Parse(m.Groups[1].Value); b = int.Parse(m.Groups[2].Value); if (a < b && b <= 100 && !Regex.IsMatch(s.Substring(0, m.Index), @"(?i)\bacts?\s*$")) { from = a; to = b; return true; } }
            m = Regex.Match(s, @"(?i)\bacts?\s*(\d)(?:" + @"\s*(?:-|–|—|to|&|\+)\s*" + @"(\d))?"); if (m.Success) { a = int.Parse(m.Groups[2].Success ? m.Groups[2].Value : m.Groups[1].Value); if (a >= 1 && a <= 6) { to = ActEnd[a - 1]; return true; } }
            m = Regex.Match(s, @"(?i)\b" + L + @"(\d{1,3})(\s*\+)?(?!\d)"); if (!m.Success) m = Regex.Match(s, @"^\s*(\d{1,3})(\s*\+)?\s*$"); if (!m.Success) return false; a = int.Parse(m.Groups[1].Value); if (a < 1 || a > 100) return false; if (m.Groups[2].Success) from = a; else to = a; return true;
        }
        static readonly Regex End = new Regex(@"(?i)\b(end\s*-?game|final|finished|maps?|mapping)\b"), Late = new Regex(@"(?i)\b(late|final|finished|min\W?max)\b"), Early = new Regex(@"(?i)\b(early|start|starter|begin\w*|level?ling|campaign|story)\b"), Mid = new Regex(@"(?i)\b(mid|middle|transition)\b");
        /// <summary>Place of a title that names no level in the life of a character: 1 on the way up, 2 middle, 3 early endgame, 4 endgame, 5 the very end. 0: it says nothing.</summary>
        static int Rank(string title) { string s = Pob.Short(title ?? "", 200); bool end = End.IsMatch(s), late = Late.IsMatch(s), early = Early.IsMatch(s); return end || late ? (early ? 3 : late ? 5 : 4) : early ? 1 : Mid.IsMatch(s) ? 2 : 0; }

        public static Stage Make(PobTree t)
        {
            Stage s = new Stage(); s.Tree = t; s.Title = t.Title; int from, to; HashSet<int> a = new HashSet<int>(t.Set1), b = new HashSet<int>(t.Set2), c = new HashSet<int>(t.Set3); int[] n = new int[4];
            foreach (int k in t.Nodes) { Game.Node x = Game.NodeOf(k); if (!Pob.Counts(x)) continue; if (x.Asc.Length > 0) { s.Asc.Add(k); continue; } int set = a.Contains(k) ? 1 : b.Contains(k) ? 2 : c.Contains(k) ? 3 : 0; s.Want[k] = set; n[set]++; } if (s.Want.Count > 300) throw new FormatException("This tree has far more points than the game gives.");
            s.Points = n[0] + Math.Max(n[1], Math.Max(n[2], n[3])); s.To = LevelFor(s.Points); if (Levels(t.Title, out from, out to)) { s.Marked = s.Titled = true; s.To = Math.Max(s.To, Math.Max(from, to)); } else s.Marked = Rank(t.Title) > 0; return s;
        }
        /// <summary>The trees that follow each other, first to last. Trees whose titles say nothing about it are other versions of the build: then only the active one counts.</summary>
        public static List<Stage> Stages(PobFile f, List<string> left)
        {
            List<Stage> way = new List<Stage>(); for (int i = 0; i < f.Trees.Count; i++) { Stage s = Make(f.Trees[i]); s.Active = i == f.ActiveTree; if (s.Points > 0 && (s.Active || s.Marked)) way.Add(s); }
            return InOrder(way, left);
        }
        /// <summary>"Endgame - [1.0] Cyclone / Charged Slash" gives "Endgame".</summary>
        public static string StageName(string title) { string stage, rest; Parts(title, out stage, out rest); return stage; }
        /// <summary>Which part of a title names the stage and which one the build. The stage stands in front ("Lvl 1-23 - Cyclone") or at the end ("Someone's Permafrost Bolt Witchhunter - Mapping", as Maxroll writes it).</summary>
        public static void Parts(string title, out string stage, out string rest)
        {
            string t = (title ?? "").Trim(); string[] p = t.Split(new string[] { " - " }, StringSplitOptions.None); stage = t; rest = ""; if (p.Length < 2) return; int from, to, last = p.Length - 1, at = Levels(p[0], out from, out to) ? 0 : Levels(p[last], out from, out to) ? last : Rank(p[0]) == 0 && Rank(p[last]) > 0 ? last : Rank(p[0]) > 0 && Rank(p[last]) > 0 && p[last].Length < p[0].Length ? last : 0;
            stage = p[at].Trim(); rest = (at == 0 ? string.Join(" - ", p, 1, last) : string.Join(" - ", p, 0, last)).Trim();
        }
        /// <summary>Puts the trees behind each other. Of trees with nearly the same number of points only one can count: the active one, or the one that comes first in the game. The names of the others go to `left`.</summary>
        public static List<Stage> InOrder(List<Stage> way, List<string> left)
        {
            List<Stage> r = new List<Stage>(way); r.Sort(delegate(Stage x, Stage y) { return x.To != y.To ? x.To.CompareTo(y.To) : x.Points.CompareTo(y.Points); });
            for (int i = 0; i + 1 < r.Count; ) { Stage x = r[i], y = r[i + 1]; if (y.To - x.To >= 3 && (y.Points - x.Points >= 5 || (x.Titled && y.Titled))) { i++; continue; } Stage gone = x.Active ? y : y.Active || Rank(y.Title) < Rank(x.Title) ? x : y; r.Remove(gone); if (gone.Title.Length > 0) left.Add(StageName(gone.Title)); i = 0; }
            for (int i = 0; i < r.Count; i++) r[i].From = i == 0 ? 1 : r[i - 1].To + 1; return r;
        }

        // ---- the way through the tree -----------------------------------------------------------------------------------
        sealed class Piece { public int Goal; public List<int> Nodes = new List<int>(); }
        static double Worth(Game.Node n) { return n.Type == 1 ? 4 : n.Type == 2 ? 5 : n.Type == 3 ? 2.5 : n.Type == 6 ? 0.6 : 1; }
        /// <summary>Cuts a tree into pieces that belong together, each from what is there already to the next good point, the ones that give much for few points first. had: points he has but that hang on something that goes away.</summary>
        static List<Piece> Pieces(IEnumerable<int> from, ICollection<int> want, ICollection<int> had)
        {
            List<Piece> r = new List<Piece>(); HashSet<int> tree = new HashSet<int>(want), got = new HashSet<int>(from), all = new HashSet<int>(want), own = new HashSet<int>(had); int last = 0; all.ExceptWith(got);
            while (all.Count > 0)
            {
                Dictionary<int, int> cost = new Dictionary<int, int>(), back = new Dictionary<int, int>(); LinkedList<int> open = new LinkedList<int>(); foreach (int g in got) { cost[g] = 0; open.AddLast(g); }
                while (open.Count > 0) { int x = open.First.Value; open.RemoveFirst(); foreach (Game.Node l in Game.NodeOf(x).Links) { if (!all.Contains(l.Num)) continue; bool locked = false; foreach (int k in l.Needs) if (tree.Contains(k) && !got.Contains(k)) locked = true; if (locked) continue; int c = cost[x] + (own.Contains(l.Num) ? 0 : 1), old; if (cost.TryGetValue(l.Num, out old) && old <= c) continue; cost[l.Num] = c; back[l.Num] = x; if (c == cost[x]) open.AddFirst(l.Num); else open.AddLast(l.Num); } }
                int best = 0, kind = 0; double most = -1; foreach (int n in all)
                {
                    int c; if (!cost.TryGetValue(n, out c)) continue; Game.Node x = Game.NodeOf(n); int k = own.Contains(n) ? 3 : x.Type == 1 || x.Type == 2 || x.Type == 3 ? 2 : 1; double v = 0; for (int y = n; !got.Contains(y); y = back[y]) if (!own.Contains(y)) v += Worth(Game.NodeOf(y));
                    v = k == 3 ? 1000 - c : v / Math.Pow(Math.Max(1, c), 1.3); if (k == 1 && last != 0) foreach (Game.Node l in x.Links) if (l.Num == last) v += 1; if (k > kind || (k == kind && (v > most + 1e-9 || (v > most - 1e-9 && n < best)))) { best = n; kind = k; most = v; }
                }
                Piece p = new Piece(); if (best == 0) { p.Nodes.AddRange(all); p.Nodes.Sort(); p.Nodes.RemoveAll(delegate(int n) { return own.Contains(n); }); if (p.Nodes.Count > 0) r.Add(p); break; }      // hangs on nothing at all
                for (int y = best; !got.Contains(y); y = back[y]) p.Nodes.Insert(0, y); foreach (int y in p.Nodes) { got.Add(y); all.Remove(y); } p.Nodes.RemoveAll(delegate(int n) { return own.Contains(n); }); if (p.Nodes.Count > 0) r.Add(p); last = best;
            }
            return r;
        }

        /// <summary>Some files list the points in the order in which their author takes them, others by number. True when nearly every point touches one before it.</summary>
        static bool Ordered(List<int> nodes, Dictionary<int, int> want, int start)
        {
            int all = 0, fits = 0, before = 0; bool rising = true; HashSet<int> seen = new HashSet<int> { start }; foreach (int n in nodes) { if (!want.ContainsKey(n)) continue; all++; if (n < before) rising = false; before = n; bool near = false; foreach (Game.Node l in Game.NodeOf(n).Links) if (seen.Contains(l.Num)) near = true; if (near) fits++; seen.Add(n); } return all >= 10 && !rising && fits >= 0.85 * all;
        }

        /// <summary>What is still to take for one stage: one list for all weapon sets, one for each set.</summary>
        sealed class Todo
        {
            readonly List<Piece>[] lists = new List<Piece>[4]; readonly Piece[] now = new Piece[4];
            public Todo(Dictionary<int, int> have, Stage s, int start)
            {
                Dictionary<int, int> want = s.Want; if (Ordered(s.Tree.Nodes, want, start))
                {
                    for (int k = 0; k < 4; k++) lists[k] = new List<Piece>(); int goal = 0; for (int i = s.Tree.Nodes.Count - 1; i >= 0; i--) { int n = s.Tree.Nodes[i], k; if (!want.TryGetValue(n, out k)) continue; int type = Game.NodeOf(n).Type; if (type >= 1 && type <= 3) goal = n; if (Is(have, n, k)) continue; Piece p = new Piece(); p.Goal = goal; p.Nodes.Add(n); lists[k].Insert(0, p); } return;
                }
                List<int>[] w = new List<int>[4]; for (int k = 0; k < 4; k++) w[k] = new List<int>(); foreach (KeyValuePair<int, int> p in want) w[p.Value].Add(p.Key); HashSet<int> both = new HashSet<int>(); foreach (int n in w[0]) if (Is(have, n, 0)) both.Add(n);
                HashSet<int> safe = new HashSet<int> { start }; Stack<int> open = new Stack<int>(); open.Push(start); while (open.Count > 0) foreach (Game.Node l in Game.NodeOf(open.Pop()).Links) if (both.Contains(l.Num) && safe.Add(l.Num)) open.Push(l.Num); both.ExceptWith(safe); lists[0] = Pieces(safe, w[0], both);
                for (int k = 1; k < 4; k++) { List<int> from = new List<int>(w[0]); from.Add(start); foreach (int n in w[k]) if (Is(have, n, k)) from.Add(n); lists[k] = Pieces(from, w[k], new int[0]); }
            }
            public bool Done { get { foreach (List<Piece> l in lists) if (l.Count > 0) return false; return true; } }
            /// <summary>The next point that can be taken in a list, or null. jump: it may hang on nothing (some jewels allow it).</summary>
            public Piece Next(Dictionary<int, int> have, HashSet<int> gained, int set, bool jump, out int node)
            {
                node = 0; List<Piece> l = lists[set]; if (now[set] != null && l.Remove(now[set])) l.Insert(0, now[set]); foreach (Piece p in l) if (!have.ContainsKey(p.Nodes[0]) && (jump || (Hangs(have, p.Nodes[0], set) && Open(have, gained, p.Nodes[0])))) { node = p.Nodes[0]; return now[set] = p; } return null;
            }
            public void Took(Piece p, int set) { p.Nodes.RemoveAt(0); if (p.Nodes.Count == 0) { lists[set].Remove(p); now[set] = null; } }
        }
        /// <summary>Some points can only be taken when others are taken. gained: ascendancy points he has by now.</summary>
        static bool Open(Dictionary<int, int> have, HashSet<int> gained, int node) { foreach (int k in Game.NodeOf(node).Needs) if (!have.ContainsKey(k) && !gained.Contains(k)) return false; return true; }
        static bool Is(Dictionary<int, int> have, int n, int set) { int k; return have.TryGetValue(n, out k) && k == set; }
        static bool Hangs(Dictionary<int, int> have, int n, int set) { int k; foreach (Game.Node l in Game.NodeOf(n).Links) if (have.TryGetValue(l.Num, out k) && (k == 0 || k == set)) return true; return false; }
        /// <summary>How many points hang together with the start: all of them, or something is cut off. Points for all weapon sets need a way of such points, those for one set may also hang on each other.</summary>
        public static int Connected(Dictionary<int, int> have, int start) { return Reached(have, start).Count - 1; }
        static HashSet<int> Reached(Dictionary<int, int> have, int start)
        {
            HashSet<int> seen = new HashSet<int> { start }; for (int set = 0; set < 4; set++) { Stack<int> open = new Stack<int>(seen); while (open.Count > 0) { int x = open.Pop(), k; if (set > 0 && x != start && have[x] != 0 && have[x] != set) continue; foreach (Game.Node l in Game.NodeOf(x).Links) if (have.TryGetValue(l.Num, out k) && k == set && seen.Add(l.Num)) open.Push(l.Num); } } return seen;
        }
        public static int Used(Dictionary<int, int> have, int start, int[] sets) { Array.Clear(sets, 0, 4); foreach (KeyValuePair<int, int> p in have) if (p.Key != start) sets[p.Value]++; return sets[0] + Math.Max(sets[1], Math.Max(sets[2], sets[3])); }

        /// <summary>Puts the points of all stages into the build: order, level, refunds between the stages, ascendancy points. After every single point the tree hangs together. True when the order is the one of the file.</summary>
        public static bool Fill(Build b, List<Stage> stages)
        {
            int start = Game.ClassOf(b.Class).Start, level = 1, most = 0; Dictionary<int, int> have = new Dictionary<int, int>(); have[start] = 0; int[] sets = new int[4], points = new int[101], caps = new int[101]; HashSet<int> gained = new HashSet<int>();
            List<Take> asc = Ascendancy(b, stages); for (int l = 1; l <= 100; l++) { points[l] = PointsAt(l) + Extra(asc, l, Grants); caps[l] = l >= 65 ? 999 : PointsAt(l) - l + 1 + Extra(asc, l, Turns); }
            for (int i = 0; i < stages.Count; i++)
            {
                Stage s = stages[i], after = i + 1 < stages.Count ? stages[i + 1] : null; List<int> away = new List<int>(); foreach (KeyValuePair<int, int> p in have) if (p.Key != start && !Is(s.Want, p.Key, p.Value)) away.Add(p.Key); away.Reverse(); int before = have.Count - 1, gone = 0, change = level; Todo todo = new Todo(have, s, start), later = null;
                for (; level <= 100; level++)
                {
                    if (away.Count == 0 && level > s.To && (todo.Done || (points[level - 1] > Used(have, start, sets) && (after != null || level > 65)))) break; bool jump = false, more = true; foreach (Take t in asc) if (t.Level < level) gained.Add(t.Node);      // when points are left over but none can be taken, the rest hangs on nothing
                    while (more)
                    {
                        more = Back(b, have, gained, away, start, level, ref gone); while (true)
                        {
                            int free = points[level] - Used(have, start, sets), top = Math.Max(sets[1], Math.Max(sets[2], sets[3])), node = 0, set = 0; Piece p = null; Todo from = todo;
                            for (int k = 1; k < 4 && p == null; k++) if (sets[k] < caps[level] && (sets[k] < top || free > 0)) { p = todo.Next(have, gained, k, jump, out node); set = k; } if (p == null && free > 0) { p = todo.Next(have, gained, 0, jump, out node); set = 0; }      // a point for the second weapon set costs nothing extra
                            if (p == null && free > 0 && after != null && todo.Done && away.Count == 0) { if (later == null) later = new Todo(have, after, start); from = later; p = later.Next(have, gained, 0, false, out node); }      // points left over: start with the next tree
                            if (p == null) break; have[node] = set; b.Points.Add(Point(b, node, set, level, p, stages, i)); from.Took(p, set); more = true;
                        }
                        if (more) continue; bool stuck = true; int any; for (int k = 0; k < 4; k++) if (todo.Next(have, gained, k, jump, out any) != null) stuck = false;
                        if (away.Count > 0 && (stuck || level >= change + 4)) { List<int> part = Hanging(have, gained, away, start); foreach (int n in part) away.Remove(n); while (part.Count > 0 && Back(b, have, gained, part, start, level, ref gone)) { } todo = new Todo(have, s, start); more = true; }      // points that stay hang on one that goes: they go too and are taken again
                        else if (s.Jumps && !jump && level >= s.To && !todo.Done && points[level] > Used(have, start, sets)) jump = more = true;
                    }
                }
                if (gone > most && gone >= 15) { most = gone; Respec r = new Respec(); r.Level = change; r.PointsOut = gone; r.PointsStay = before - gone; r.Do = "Change the tree"; r.Why = "From here on the build uses another tree"; r.How.Add("Talk to the Hooded One in town to give points back"); r.How.Add("Give back from the outside in, then take the new points"); b.Respec = r; }
                if (after == null && !todo.Done) { int rest = 0; foreach (int n in s.Want.Keys) if (!have.ContainsKey(n)) rest++; if (rest > 0) b.Notes.Add(rest + (rest == 1 ? " point of the tree is" : " points of the tree are") + " left out: " + (points[Math.Min(100, level)] > Used(have, start, sets) ? "nothing leads to them." : "a level 100 character doesn’t have that many.")); }
            }
            foreach (Take t in asc) { int i = 0; while (i < b.Points.Count && b.Points[i].Level <= t.Level) i++; b.Points.Insert(i, t); }
            foreach (Stage s in stages) if (!Ordered(s.Tree.Nodes, s.Want, start)) return false; return stages.Count > 0;
        }
        /// <summary>Gives back what can go without cutting anything off, from the outside in. True when something went.</summary>
        static bool Back(Build b, Dictionary<int, int> have, HashSet<int> gained, List<int> away, int start, int level, ref int gone)
        {
            bool any = false; int off = have.Count - 1 - Connected(have, start); for (int j = 0; j < away.Count; j++)
            {
                int n = away[j], set = have[n]; have.Remove(n); bool needed = false; foreach (int m in have.Keys) if (m != start && !Open(have, gained, m)) needed = true; if (needed || have.Count - 1 - Connected(have, start) > off) { have[n] = set; continue; }
                away.RemoveAt(j); j = -1; gone++; any = true; Take t = new Take(); t.Node = n; t.Id = Game.NodeOf(n).Id; t.Level = level; t.Out = true; t.Set = set; b.Points.Add(t);
            }
            return any;
        }
        /// <summary>The point of `away` that the fewest others hang on, and all of those.</summary>
        static List<int> Hanging(Dictionary<int, int> have, HashSet<int> gained, List<int> away, int start)
        {
            List<int> best = null; foreach (int first in away)
            {
                Dictionary<int, int> rest = new Dictionary<int, int>(have); List<int> part = new List<int>(); rest.Remove(first); part.Add(first); while (true) { HashSet<int> seen = Reached(rest, start); List<int> off = new List<int>(); foreach (int n in rest.Keys) if (n != start && (!seen.Contains(n) || !Open(rest, gained, n))) off.Add(n); if (off.Count == 0) break; foreach (int n in off) { rest.Remove(n); part.Add(n); } } if (best == null || part.Count < best.Count) best = part;
            }
            return best;
        }
        static Take Point(Build b, int node, int set, int level, Piece p, List<Stage> stages, int stage)
        {
            Game.Node n = Game.NodeOf(node), goal = p.Goal > 0 ? Game.NodeOf(p.Goal) : null; foreach (int k in p.Nodes) { Game.Node x = Game.NodeOf(k); if (goal == null && x.Type >= 1 && x.Type <= 3) goal = x; } Take t = new Take(); t.Node = node; t.Id = n.Id; t.Level = level; t.Set = set; string v;
            for (int i = stage; i < stages.Count && t.Pick.Length == 0; i++) if (stages[i].Tree.Picks.TryGetValue(node, out v)) t.Pick = v; if (stages[stage].Tree.Notes.TryGetValue(node, out v) && v.Length > 0) t.Why = Pob.Short(v, 60); else t.Why = goal != null && goal != n ? "On the way to " + goal.NameFor(b.Class).Replace('\'', '’') : t.Pick.Length > 0 ? "+5 " + t.Pick.ToLowerInvariant() : Gives(n, b.Class); return t;
        }
        /// <summary>What a point does, in few words: "8% attack speed, 10% area of effect".</summary>
        public static string Gives(Game.Node n, string cls)
        {
            string r = ""; List<string> all = new List<string>(); foreach (string s in n.StatsFor(cls)) if (all.Count > 0 && s.Length > 0 && char.IsLower(s[0])) all[all.Count - 1] += " " + s; else all.Add(s);      // a long stat is written in several lines
            foreach (string s in all) { string x = Regex.Replace(s, @"\b(increased|additional) ", ""); x = x.ToLowerInvariant().Replace('\'', '’'); if (r.Length + x.Length > 58 && r.Length > 0) break; r += (r.Length > 0 ? ", " : "") + x; } if (r.Length > 0) r = char.ToUpperInvariant(r[0]) + r.Substring(1); return r.Length > 68 ? Pob.Short(r, 64) + " …" : r.Length > 0 ? r : n.Type == 3 ? "Room for a jewel" : "Pick one of its choices";
        }
        /// <summary>Two points for each of the four trials. The choice of the last tree counts.</summary>
        static List<Take> Ascendancy(Build b, List<Stage> stages)
        {
            List<Take> list = new List<Take>(); Stage end = null; foreach (Stage s in stages) if (s.Asc.Count > 0) end = s; if (end == null) return list; string name = Game.NodeOf(end.Asc[0]).Asc; int start = 0; foreach (Game.Node n in Game.Nodes) if (n.Type == 4 && n.Asc == name) start = n.Num; if (start == 0) return list; if (b.Ascendancy.Length == 0) b.Ascendancy = Game.AscendancyId(name);
            List<int> got = new List<int> { start }; int points = 0;
            foreach (Stage s in stages)
            {
                List<int> want = new List<int>(); foreach (int n in s.Asc) if (end.Asc.Contains(n) && !got.Contains(n)) want.Add(n);
                foreach (Piece p in Pieces(got, want, new int[0])) foreach (int n in p.Nodes) { if (!Choices.Contains(n)) points++; int trial = Math.Max(1, Math.Min(4, (points + 1) / 2)); Take t = Point(b, n, 0, TrialLevel(trial), p, stages, stages.IndexOf(s)); t.Trial = trial; list.Add(t); got.Add(n); }
            }
            return list;
        }
        public static int TrialLevel(int trial) { foreach (Step s in Quests()) if (s.Kind == Kind.Trial && --trial == 0) return s.Level; return Trials[Math.Max(0, Math.Min(3, trial - 1))]; }

        // ---- the same for every build -----------------------------------------------------------------------------------
        static List<Build> own; static List<Step> quests;
        /// <summary>The builds of the guide: they know levels, quests and trials.</summary>
        public static List<Build> Own() { return own ?? (own = Game.Builds()); }
        /// <summary>Everything in the campaign that gives something for good, from the builds of the guide, without what is said for one of them only.</summary>
        static List<Step> Quests()
        {
            if (quests != null) return quests; List<Step> r = new List<Step>(); List<Build> own = Own(); foreach (Step s in own.Count > 0 ? own[0].Steps : new List<Step>())
            {
                if ((s.Kind != Kind.Quest && s.Kind != Kind.Trial) || (s.Points == 0 && s.Spirit == 0 && s.Ascendancy == 0 && s.Bonus.Length == 0)) continue; Step x = Step.From(s.Write()); bool all = own.Count > 1; for (int i = 1; i < own.Count; i++) { Step o = null; foreach (Step k in own[i].Steps) if (k.Id == s.Id) o = k; if (o == null) { all = false; continue; } x.Level = Math.Min(x.Level, o.Level); x.How.RemoveAll(delegate(string l) { return !o.How.Contains(l); }); }
                if (!all) continue; if (x.Ascendancy > 0) x.Why = x.Ascendancy + " ascendancy points"; else if (x.Spirit > 0) x.Why = x.Spirit + " Spirit, for good"; r.Add(x);
            }
            r.Sort(delegate(Step x, Step y) { return x.Level != y.Level ? x.Level.CompareTo(y.Level) : string.CompareOrdinal(x.Id, y.Id); }); return quests = r;
        }
        public const string OwnOrder = "The file doesn’t say in which order to take the points. The program worked it out: near and strong points first.", FileOrder = "The order of the points is the one of the file. The levels were worked out by the program.", FileLevels = "The levels of the points are from the file.";
        /// <summary>Quests with a permanent bonus, resistances by level, the sentence below the name and the note about the levels.</summary>
        public static void Finish(Build b, string note)
        {
            foreach (Step s in Quests()) b.Steps.Add(Step.From(s.Write())); int[] res = { 16, 15, 31, 30, 46, 40, 53, 50, 61, 60, 75, 75 }; for (int i = 0; i < res.Length; i += 2) { Target t = new Target(); t.Level = res[i]; t.Why = "Fire, cold and lightning hurt more from here on"; t.Min["fire"] = t.Min["cold"] = t.Min["lightning"] = res[i + 1]; b.Targets.Add(t); } b.Targets.Sort(delegate(Target x, Target y) { return x.Level.CompareTo(y.Level); });
            b.Line = (b.Ascendancy.Length > 0 ? Game.AscendancyName(b.Ascendancy) : b.Class) + ". The levels are worked out by the program."; if (b.Points.Count > 0) b.Notes.Insert(0, note);
        }
    }

    /// <summary>What a planned build says about one item: name, base, level, runes and the stats that matter.</summary>
    sealed class PlanItem
    {
        public string Rarity = "", Name = "", Base = ""; public int Level = 1, Sockets; public bool Told;      // Told: the file says which level it needs
        public List<string> Runes = new List<string>(); public List<Stat> Stats = new List<Stat>(); public Game.BaseInfo Info;
        static readonly CultureInfo En = CultureInfo.InvariantCulture; static readonly Regex Number = new Regex(@"\d+(?:\.\d+)?"), Range = new Regex(@"\((-?\d+(?:\.\d+)?)-(-?\d+(?:\.\d+)?)\)"), Marks = new Regex(@"^\{([a-zA-Z]+)(?::([^}]*))?\}");
        public static PlanItem Read(string text)
        {
            PlanItem p = new PlanItem(); string[] l = text.Split('\n'); int i = 0; while (i < l.Length && !l[i].StartsWith("Rarity: ", StringComparison.Ordinal)) i++; if (i >= l.Length) return null; p.Rarity = l[i++].Substring(8).Trim().ToUpperInvariant(); if (i >= l.Length) return null; bool two = p.Rarity == "RARE" || p.Rarity == "UNIQUE" || p.Rarity == "RELIC";
            if (two) p.Name = l[i++]; string line = i < l.Length ? l[i++] : p.Name; p.Info = Game.BaseIn(line); p.Base = p.Info != null ? p.Info.Name : line; if (p.Info != null) p.Level = Math.Max(1, p.Info.Level > 0 ? p.Info.Level : p.Info.DropLevel); string chosen = ""; bool mods = false;
            for (; i < l.Length; i++)
            {
                string s = l[i]; int n; if (!mods) { if (s.StartsWith("LevelReq: ", StringComparison.Ordinal) && int.TryParse(s.Substring(10), out n)) { p.Level = Math.Max(1, Math.Min(100, n)); p.Told = true; } else if (s.StartsWith("Sockets: ", StringComparison.Ordinal)) p.Sockets = s.Substring(9).Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length; else if (s.StartsWith("Rune: ", StringComparison.Ordinal)) { if (s.Substring(6) != "None") p.Runes.Add(s.Substring(6)); } else if (s.StartsWith("Selected Variant: ", StringComparison.Ordinal)) chosen = s.Substring(18).Trim(); else if (s.StartsWith("Implicits: ", StringComparison.Ordinal)) mods = true; continue; }
                double at = 0.5; bool skip = false; Match m; while ((m = Marks.Match(s)).Success) { string k = m.Groups[1].Value, v = m.Groups[2].Value; if (k == "range") double.TryParse(v, NumberStyles.Float, En, out at); if (k == "enchant" || k == "rune" || k == "disabled") skip = true; if (k == "variant" && chosen.Length > 0 && Array.IndexOf(v.Split(','), chosen) < 0) skip = true; s = s.Substring(m.Length); } if (skip || p.Rarity != "RARE" && p.Rarity != "MAGIC") continue;
                s = Range.Replace(s, delegate(Match r) { double a = double.Parse(r.Groups[1].Value, En), b = double.Parse(r.Groups[2].Value, En), v = a + (b - a) * at; return (r.Value.IndexOf('.') < 0 ? Math.Round(v) : Math.Round(v, 1)).ToString(En); }); double sum = 0; int count = 0; string pattern = Number.Replace(s, delegate(Match r) { sum += double.Parse(r.Value, En); count++; return "#"; }); if (count == 0) continue;
                Stat t = null; foreach (Stat x in p.Stats) if (x.Text == pattern) t = x; if (t == null) { t = new Stat(); t.Text = pattern; p.Stats.Add(t); } t.Good = Math.Round(t.Good + sum / count, 1);      // the game adds equal lines up
            }
            foreach (Stat t in p.Stats) t.Min = t.Good <= 5 ? t.Good : Math.Floor(t.Good * 0.7);
            // at most five, the ones that matter most first
            List<Stat> all = new List<Stat>(p.Stats); all.Sort(delegate(Stat a, Stat b) { int c = Weight(b.Text).CompareTo(Weight(a.Text)); return c != 0 ? c : p.Stats.IndexOf(a).CompareTo(p.Stats.IndexOf(b)); }); if (all.Count > 5) all.RemoveRange(5, all.Count - 5); for (int k = 0; k < all.Count; k++) all[k].Must = k < 3 && Weight(all[k].Text) >= 5; p.Stats = all; return p;
        }
        static int Weight(string s)
        {
            if (s.IndexOf("to Level of", StringComparison.Ordinal) >= 0) return 9; if (s.IndexOf("Movement Speed", StringComparison.Ordinal) >= 0 && s.IndexOf("Penalty", StringComparison.Ordinal) < 0) return 8; if (s.IndexOf("to maximum Life", StringComparison.Ordinal) >= 0 || s.IndexOf("to Spirit", StringComparison.Ordinal) >= 0) return 8; if (s.IndexOf("Resistance", StringComparison.Ordinal) >= 0) return 7;
            if (s.StartsWith("Adds #", StringComparison.Ordinal) || s.IndexOf("maximum Energy Shield", StringComparison.Ordinal) >= 0 || s.IndexOf("increased Physical Damage", StringComparison.Ordinal) >= 0 || s.IndexOf("Spell Damage", StringComparison.Ordinal) >= 0) return 6; if (s.IndexOf("Attack Speed", StringComparison.Ordinal) >= 0 || s.IndexOf("Cast Speed", StringComparison.Ordinal) >= 0 || s.IndexOf("Critical", StringComparison.Ordinal) >= 0) return 5; if (s.IndexOf("Strength", StringComparison.Ordinal) >= 0 || s.IndexOf("Dexterity", StringComparison.Ordinal) >= 0 || s.IndexOf("Intelligence", StringComparison.Ordinal) >= 0 || s.IndexOf("Attributes", StringComparison.Ordinal) >= 0) return 4; return 2;
        }
    }

    /// <summary>Gear of a planned build: what to wear in each slot, from which level to which.</summary>
    sealed class PlanGear
    {
        readonly Build b; readonly Dictionary<string, Wear> now = new Dictionary<string, Wear>(); readonly HashSet<string> ids = new HashSet<string>(); public PlanGear(Build build) { b = build; }
        /// <summary>The next thing for its slot. What was there before ends one level earlier.</summary>
        public void Add(Wear w)
        {
            Wear old; if (now.TryGetValue(w.Slot, out old)) { if (old.Name == w.Name && old.Base == w.Base && (old.Unique || Wishes(old) == Wishes(w))) { old.Until = w.Until; return; } if (old.Level >= w.Level) b.Gear.Remove(old); else if (old.Until == 0 || old.Until >= w.Level) old.Until = w.Level - 1; }
            string id = Pob.Slug(w.Slot + " " + (w.Name.Length > 0 ? w.Name : w.Base)), one = id; for (int i = 2; !ids.Add(one); i++) one = id + "-" + i; w.Id = one; now[w.Slot] = w; b.Gear.Add(w);
        }
        static string Wishes(Wear w) { StringBuilder b = new StringBuilder(string.Join("|", w.Runes.ToArray())); foreach (Stat s in w.Stats) b.Append('|').Append(s.Text).Append(s.Min); return b.ToString(); }
        public void Sort() { Dictionary<Wear, int> order = new Dictionary<Wear, int>(); foreach (Wear w in b.Gear) order[w] = order.Count; b.Gear.Sort(delegate(Wear x, Wear y) { int c = x.Level.CompareTo(y.Level); if (c == 0) c = Array.IndexOf(Slots.All, x.Slot).CompareTo(Array.IndexOf(Slots.All, y.Slot)); return c != 0 ? c : order[x].CompareTo(order[y]); }); }

        /// <summary>The sets of a file and the levels they are meant for: by their own title, or by the tree with the same title. Sets that say nothing are other versions, only the active one counts.</summary>
        public static List<KeyValuePair<Stage, PobSet>> InOrder(List<PobSet> sets, List<Stage> stages, PobFile f)
        {
            List<KeyValuePair<Stage, PobSet>> r = new List<KeyValuePair<Stage, PobSet>>(); int a, b; foreach (PobSet x in sets)
            {
                Stage s = new Stage(), like = null; s.Title = x.Title; foreach (Stage t in stages) if (t.Title.Length > 0 && string.Equals(t.Title.Trim(), x.Title.Trim(), StringComparison.OrdinalIgnoreCase)) like = t; if (like == null && sets.Count == f.Trees.Count && sets.Count == stages.Count) foreach (Stage t in stages) if (t.Tree == f.Trees[sets.IndexOf(x)]) like = t;
                if (like != null) s.To = like.To; else if (Route.Levels(x.Title, out a, out b)) s.To = b > 0 ? b : 100; else if (!x.Active) continue; else s.To = 101; r.Add(new KeyValuePair<Stage, PobSet>(s, x));
            }
            r.Sort(delegate(KeyValuePair<Stage, PobSet> x, KeyValuePair<Stage, PobSet> y) { return x.Key.To.CompareTo(y.Key.To); }); for (int i = 0; i + 1 < r.Count; ) if (r[i].Key.To == r[i + 1].Key.To) r.RemoveAt(r[i].Value.Active ? i + 1 : i); else i++;
            for (int i = 0; i < r.Count; i++) r[i].Key.From = i == 0 ? 1 : r[i - 1].Key.To + 1; return r;
        }
        public static void Fill(Build b, PobFile f, List<Stage> stages)
        {
            PlanGear g = new PlanGear(b); List<KeyValuePair<Stage, PobSet>> sets = InOrder(f.GearSets, stages, f); foreach (KeyValuePair<Stage, PobSet> k in sets) foreach (Worn x in k.Value.Gear)
            {
                PlanItem p = PlanItem.Read(x.Text); if (p == null) continue; Stage s = k.Key; bool last = s == sets[sets.Count - 1].Key; Wear w = new Wear(); w.Slot = x.Slot; w.Unique = p.Rarity == "UNIQUE" || p.Rarity == "RELIC"; w.Base = p.Base; w.Name = w.Unique ? p.Name.Replace('\'', '’') : (p.Rarity == "RARE" ? "Rare " : "") + p.Base; if (p.Info != null) { w.Str = p.Info.Str; w.Dex = p.Info.Dex; w.Int = p.Info.Int; }
                if (w.Unique && !p.Told) foreach (Build o in Route.Own()) foreach (Wear y in o.Gear) if (y.Unique && y.Name == w.Name) p.Level = Math.Max(p.Level, y.NeedLevel); w.NeedLevel = p.Level; int from = p.Level, node; if (x.Slot.StartsWith("Coin", StringComparison.Ordinal)) from = Math.Max(from, Route.TrialLevel(1)); if (k.Value.Sockets.TryGetValue(x.Slot, out node)) foreach (Take t in b.Points) if (t.Node == node && !t.Out) from = Math.Max(from, t.Level);
                if (last && !p.Told && p.Rarity == "RARE") from = Math.Max(from, Math.Min(65, f.Level));      // rare items of a finished build are nothing for the first levels, and their real need isn't in the file
                w.Level = Math.Max(s.From, from); w.Must = w.Unique; w.Stats = p.Stats; w.Runes = p.Runes; w.Sockets = p.Sockets; w.Why = last ? "Part of the finished build" : "For level " + s.From + " to " + s.To; g.Add(w);
            }
            g.Sort();
        }
    }

    /// <summary>Skills of a planned build, with the level from which each can be cut.</summary>
    sealed class PlanGems
    {
        // character level at which a gem of this level can be used first (index = gem level)
        static readonly int[] Needs = { 1, 1, 3, 6, 10, 14, 18, 22, 26, 31, 36, 41, 46, 52, 58, 64, 66, 72, 78, 84, 90 };
        public static int LevelOf(string gem) { Game.GemInfo g = Game.Gem(gem); return g == null || g.Type == "support" ? 1 : Needs[Math.Max(0, Math.Min(20, g.Tier))]; }
        readonly Build b; readonly Dictionary<string, GemPlan> now = new Dictionary<string, GemPlan>(); readonly HashSet<string> ids = new HashSet<string>(), here = new HashSet<string>(); public PlanGems(Build build) { b = build; }
        static string Key(GemPlan g) { return g.Name + "|" + g.Set; }
        public void Start() { here.Clear(); }
        public void Add(GemPlan g)
        {
            string key = Key(g); if (!here.Add(key)) return; GemPlan old; if (now.TryGetValue(key, out old)) { if (string.Join("|", old.Supports.ToArray()) == string.Join("|", g.Supports.ToArray())) { old.Until = g.Until; return; } if (old.Level >= g.Level) b.Gems.Remove(old); else old.Until = g.Level - 1; }
            string id = Pob.Slug(g.Name) + (g.Set > 0 ? "-set" + g.Set : ""), one = id; for (int i = 2; !ids.Add(one); i++) one = id + "-" + i; g.Id = one; now[key] = g; b.Gems.Add(g);
        }
        /// <summary>The end of a stage that began at this level: what it doesn't use any more ends before it.</summary>
        public void End(int from) { foreach (KeyValuePair<string, GemPlan> p in new List<KeyValuePair<string, GemPlan>>(now)) if (!here.Contains(p.Key)) { if (p.Value.Until == 0 || p.Value.Until >= from) p.Value.Until = Math.Max(p.Value.Level, from - 1); now.Remove(p.Key); } }
        public void Sort() { Dictionary<GemPlan, int> order = new Dictionary<GemPlan, int>(); foreach (GemPlan g in b.Gems) order[g] = order.Count; b.Gems.Sort(delegate(GemPlan x, GemPlan y) { return x.Level != y.Level ? x.Level.CompareTo(y.Level) : order[x].CompareTo(order[y]); }); }

        public static void Fill(Build b, PobFile f, List<Stage> stages)
        {
            PlanGems all = new PlanGems(b); foreach (KeyValuePair<Stage, PobSet> k in PlanGear.InOrder(f.GemSets, stages, f))
            {
                Stage s = k.Key; all.Start(); foreach (PobGem x in k.Value.Gems)
                {
                    bool attack = x.Source == "Default Attack"; if (attack && x.Have.Supports.Count == 0) continue; GemPlan g = new GemPlan(); Game.GemInfo info = Game.Gem(x.Id) ?? Game.Gem(x.Have.Name); g.Name = x.Have.Name; g.Gem = info != null ? info.Id : x.Id; g.Set = x.Have.Set; g.Supports = new List<string>(x.Have.Supports); g.Must = x.Main; g.Note = Pob.Short(x.Note, 60); int need = x.Source.Length > 0 ? 1 : LevelOf(x.Id.Length > 0 ? x.Id : x.Have.Name);
                    g.Why = x.Main ? "Main skill" : attack ? "Your normal attack" : info != null && (info.Type == "spirit" || Array.IndexOf(info.Tags, "persistent") >= 0) ? "Always on" : "Part of the build"; if (x.Source.StartsWith("Item:", StringComparison.Ordinal)) { string[] a = x.Source.Split(':'); string item = a[a.Length - 1].Split(',')[0].Trim().Replace('\'', '’'); foreach (Wear w in b.Gear) if (w.Slot == Slots.FromPob(x.Slot) || (w.Name.Length > 0 && w.Name == item)) need = Math.Max(need, w.Level); g.Why = "Comes with " + item; }
                    int node; if (x.Source.StartsWith("Tree:", StringComparison.Ordinal) && int.TryParse(x.Source.Substring(5), out node) && Game.NodeOf(node) != null) { foreach (Take t in b.Points) if (t.Node == node && !t.Out) need = Math.Max(need, t.Level); g.Why = "Comes with " + Game.NodeOf(node).NameFor(b.Class).Replace('\'', '’'); }
                    g.Level = Math.Max(s.From, need); all.Add(g);
                }
                all.End(s.From);
            }
            all.Sort();
        }
    }
}
