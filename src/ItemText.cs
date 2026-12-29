using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>An item or gem as the game puts it on the clipboard, or as Path of Building keeps it.</summary>
    sealed class Item
    {
        public string Raw = "", Class = "", Rarity = "", Name = "", Base = "";     // Class: the game's "Item Class" without plural trouble, as in Game.Base(...).Class. Name: "Agnar", empty for normal items
        public int ItemLevel, Quality, NeedLevel, Str, Dex, Int, Sockets, GemLevel; public List<string> Runes = new List<string>();     // Runes: names, only Path of Building gives them. The game shows what they do (Mods of type "rune")
        public bool Identified = true, Corrupted, Mirrored, IsGem, Unmet;          // Unmet: the game marks a requirement as not met
        public List<string> Lacks = new List<string>(), Tags = new List<string>(); // Lacks: which ones: "Level", "Strength", "Dexterity", "Intelligence". Tags: of a gem ("Attack", "Persistent") or a rune ("Rune", "Soul Core")
        public bool FromPob, NameOnly; public string Price = "";                   // FromPob: the text has no marks for needs. NameOnly: seen in a picture, so only the name is known: no rolls, runes or sockets, and a 0 means nothing. Price: what the seller asks, "2 divine"
        public List<Mod> Mods = new List<Mod>(), Now; public Dictionary<string, double> Props = new Dictionary<string, double>();      // Now: only for worn gloves of a Monk with Way of the Stonefist, the lines as they are while he wears them. Mods are the ones on the market then. Props: "Armour", "Evasion Rating", "Energy Shield", "Physical Damage", "Attacks per Second", "DPS" ...

        /// <summary>The number behind a Stat.Text: a line with # ("+#% to Fire Resistance"), a property ("prop:Armour"), a sum ("sum:elemental resistance") or a number of lines ("count:added damage lines", the only one: runes and the base don't count). 0 when it isn't there.</summary>
        public double Value(string stat)
        {
            if (string.IsNullOrEmpty(stat)) return 0; string s = stat.Trim();
            if (s.StartsWith("prop:", StringComparison.OrdinalIgnoreCase)) return Prop(s.Substring(5).Trim());
            if (s.StartsWith("sum:", StringComparison.OrdinalIgnoreCase)) return Sum(s.Substring(4).Trim().ToLowerInvariant());
            if (s.StartsWith("count:", StringComparison.OrdinalIgnoreCase)) { int n = 0; List<double> any; foreach (string e in new string[] { "Physical", "Fire", "Cold", "Lightning", "Chaos" }) { string line = Mod.KeyOf("Adds # to # " + e + " Damage to Attacks", out any); if (Mods.Exists(delegate(Mod m) { return m.Key == line && m.Own; })) n++; } return n; }
            List<double> want; string key = Mod.KeyOf(s, out want), other = Other(key); double sum = 0, v;
            foreach (Mod m in Mods) if (m.Key == key && Fits(want, m.Numbers, out v)) sum += v; else if (other != null && m.Key == other && Fits(want, m.Numbers, out v)) sum -= v; else if (Wider(m.Key, key) && m.Numbers.Count == 1) sum += m.Numbers[0];
            return sum;
        }
        /// <summary>"+1 to Level of all Skills" raises melee skills too, and so does one for all attack skills.</summary>
        static bool Wider(string line, string wish)
        {
            const string all = "# to level of all "; return line.StartsWith(all, StringComparison.Ordinal) && wish.StartsWith(all, StringComparison.Ordinal) && line != wish && wish.EndsWith(" skill", StringComparison.Ordinal) && (line == all + "skill" || line == all + "attack skill" && wish == all + "melee skill");
        }
        /// <summary>True when the item has this line at all, whatever the number. Sums, numbers of lines and properties always count as there.</summary>
        public bool Has(string stat) { if (Regex.IsMatch(stat, "^(prop|sum|count):", RegexOptions.IgnoreCase)) return true; List<double> want; string key = Mod.KeyOf(stat, out want), other = Other(key); foreach (Mod m in Mods) if (m.Key == key || m.Key == other) return true; return false; }

        /// <summary>How many runes of this name are in it: by name (Path of Building), or worked out from the lines (Ctrl+C, where three equal runes show up as one line with three times the number).</summary>
        public int Holds(string rune)
        {
            string name = rune.Replace('’', '\''); int n = 0; foreach (string r in Runes) if (string.Equals(r.Replace('’', '\''), name, StringComparison.OrdinalIgnoreCase)) n++; Game.RuneInfo info = Game.Rune(name); if (n > 0 || FromPob || info == null) return n;
            foreach (string[] does in info.On.Values) foreach (string x in does)
                {
                    Mod one = new Mod(x, ""); foreach (Mod m in Mods) if (m.Type == "rune" && m.Key == one.Key) { if (one.Numbers.Count == 0) { n = Math.Max(n, 1); continue; } double k = one.Numbers[0] == 0 ? 0 : m.Numbers[0] / one.Numbers[0]; if (k > 0.9 && Math.Abs(k - Math.Round(k)) < 0.05) n = Math.Max(n, (int)Math.Round(k)); }
                }
            return n;
        }

        double Prop(string name)
        {
            foreach (KeyValuePair<string, double> p in Props) if (string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase)) return p.Value;
            switch (name.ToLowerInvariant()) { case "sockets": return Sockets; case "item level": return ItemLevel; case "quality": return Quality; } return 0;
        }
        // "+17% to Fire and Chaos Resistances", "+8% to all Elemental Resistances", "+5 to all Attributes": who gets it
        double Sum(string name)
        {
            double sum = 0; bool res = name.EndsWith("resistance", StringComparison.Ordinal); string head = res ? "#% to " : "# to ";
            foreach (Mod m in Mods)
            {
                if (m.Numbers.Count != 1 || !m.Key.StartsWith(head, StringComparison.Ordinal)) continue; string k = m.Key.Substring(head.Length);
                if (name == "life" || name == "mana") { if (k == "maximum " + name) sum += m.Numbers[0]; continue; }
                if (res) { if (!k.EndsWith(" resistance", StringComparison.Ordinal)) continue; k = k.Substring(0, k.Length - 11); }
                int hits = 0; bool clean = true;
                foreach (string w in k.Replace(", ", " and ").Split(new string[] { " and " }, StringSplitOptions.RemoveEmptyEntries))
                    switch (w)
                    {
                        case "fire": case "cold": case "lightning": if (!res) clean = false; else if (name == "elemental resistance" || name == "resistance" || name == w + " resistance") hits++; break;
                        case "chaos": if (!res) clean = false; else if (name == "resistance" || name == "chaos resistance") hits++; break;
                        case "all elemental": if (!res) clean = false; else if (name == "elemental resistance" || name == "resistance") hits += 3; else if (name != "chaos resistance") hits++; break;
                        case "strength": case "dexterity": case "intelligence": if (res) clean = false; else if (name == "attributes" || name == w) hits++; break;
                        case "all attribute": if (res) clean = false; else hits += name == "attributes" ? 3 : 1; break;
                        default: clean = false; break;
                    }
                if (clean) sum += hits * m.Numbers[0];
            }
            return sum;
        }
        // the game writes "10% reduced" for a minus: counts against "#% increased", and the other way round
        static string Other(string key) { return key.StartsWith("#% increased ", StringComparison.Ordinal) ? "#% reduced " + key.Substring(13) : key.StartsWith("#% reduced ", StringComparison.Ordinal) ? "#% increased " + key.Substring(11) : null; }
        // want: NaN where the wish has a #, otherwise the number that must be there. "Adds # to #" counts as the average
        static bool Fits(List<double> want, List<double> has, out double v)
        {
            v = 1; if (want.Count != has.Count) return false; int first = -1, open = 0;
            for (int i = 0; i < want.Count; i++) if (double.IsNaN(want[i])) { if (first < 0) first = i; open++; } else if (Math.Abs(want[i] - has[i]) > 0.001) return false;
            if (first >= 0) v = open == 2 && first + 1 < has.Count && double.IsNaN(want[first + 1]) ? (has[first] + has[first + 1]) / 2 : has[first]; return true;
        }

        /// <summary>First fitting name of Slots.All: "Weapon", "Ring 1" ... Empty for things that can't be worn.</summary>
        public string Slot { get { return SlotOf(Class); } }
        public static string SlotOf(string cls)
        {
            switch (cls)
            {
                case "Helmet": case "Gloves": case "Boots": case "Belt": case "Amulet": return cls; case "Body Armour": return "Chest"; case "Ring": return "Ring 1"; case "UtilityFlask": return "Charm 1"; case "LifeFlask": return "Life flask"; case "ManaFlask": return "Mana flask"; case "Coin": return "Coin 1"; case "Jewel": return "Jewel 1";
                case "Buckler": case "Targe": case "TowerShield": case "CrestShield": case "Focus": case "Quiver": return "Offhand";
            }
            return TwoHands(cls) || OneHand(cls) ? "Weapon" : "";
        }
        public static bool TwoHands(string cls) { return cls != null && (cls.StartsWith("Two Hand", StringComparison.Ordinal) || cls == "Bow" || cls == "Crossbow" || cls == "Staff" || cls == "Warstaff" || cls == "Talisman" || cls == "FishingRod"); }
        public static bool OneHand(string cls) { return cls != null && (cls.StartsWith("One Hand", StringComparison.Ordinal) || cls == "Claw" || cls == "Dagger" || cls == "Flail" || cls == "Spear" || cls == "Wand" || cls == "Sceptre" || cls == "TrapTool"); }
        /// <summary>For the player: "Agnar", or the base when it has no name.</summary>
        public string Title { get { return (Name.Length > 0 ? Name : Base).Replace('\'', '’'); } }
    }

    /// <summary>One line of an item. Line: as written. Text: with # for numbers. Type: "", implicit, enchant, rune, crafted, desecrated, fractured.</summary>
    sealed class Mod
    {
        public string Text = "", Line = "", Type = "", Key = ""; public List<double> Numbers = new List<double>(); public bool Own { get { return Type != "rune" && Type != "enchant" && Type != "implicit"; } }      // Own: rolled on this item, not put in and not from its base. Key: Text for comparing: no signs, all small, no s at the end of a word ("Has 1 Charm Slot", "Has 2 Charm Slots")
        const string Digits = @"(?<![\p{L}\d.,])[+-]?\d+(?:[.,]\d+)*";
        public Mod() { }
        public Mod(string line, string type)
        {
            Line = line; Type = type; Text = Regex.Replace(line, Digits, delegate(Match m) { Numbers.Add(ItemText.Num(m.Value)); char c = m.Value[0]; return c == '+' || c == '-' ? c + "#" : "#"; }); Key = Small(Text);
        }
        /// <summary>The same for a wish: "+#% to Fire Resistance". Written out numbers have to be the same on the item, # is anything (NaN in want).</summary>
        public static string KeyOf(string stat, out List<double> want)
        {
            List<double> w = new List<double>(); string s = Regex.Replace(stat, "[+-]?#|" + Digits, delegate(Match m) { w.Add(m.Value.EndsWith("#", StringComparison.Ordinal) ? double.NaN : ItemText.Num(m.Value)); return "#"; }); want = w; return Small(s);
        }
        static string Small(string s) { return Regex.Replace(s.Replace("+#", "#").Replace("-#", "#").Replace('’', '\'').ToLowerInvariant(), @"(?<=\p{L}[\p{L}-[os]])s\b", ""); }
    }

    static class ItemText
    {
        const string Line = "--------"; static readonly CultureInfo En = CultureInfo.InvariantCulture;
        static readonly string[] Help = { "right click", "place into", "place this", "place one or more", "can only be", "can be used", "used automatically", "shift click", "skills can be managed", "use this" };

        /// <summary>Null when the text isn't a PoE2 item. Never throws.</summary>
        public static Item Parse(string text) { try { return Read(text); } catch (Exception) { return null; } }

        /// <summary>The same, but errors come through: the tests want to see that there are none.</summary>
        public static Item Read(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 30000) return null; List<string> l = Lines(text);
            if (l.Count == 0 || !Is(l[0], "Item Class:") && !Is(l[0], "Rarity:")) return null;
            Item it = new Item(); it.Raw = text; if (!(l.Contains(Line) ? FromGame(it, l) : FromBuilding(it, l))) return null; Fists.Back(it); return it;
        }

        /// <summary>True for an item of the game in another language ("Gegenstandsklasse: Ringe"), so the player can be told to switch to English for the item check.</summary>
        public static bool Foreign(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 30000) return false; List<string> l = Lines(text); int cut = l.IndexOf(Line);
            if (cut < 2 || cut > 5 || Is(l[0], "Item Class:") || Is(l[0], "Rarity:")) return false;                       // class, rarity, one or two names, then the first divider
            return Keyed(l[0]) && (Keyed(l[1]) || cut == 2) && !Keyed(l[cut - 1]);
        }
        static bool Keyed(string s) { int c = s.IndexOfAny(new char[] { ':', '：' }); return c > 1 && c < 40 && c < s.Length - 1 && s.Length < 90; }

        // the game puts an invisible sign (U+200B) where it shows an icon. Empty lines mean nothing
        static List<string> Lines(string text)
        {
            StringBuilder b = new StringBuilder(text.Length); foreach (char c in text) if (c != '\u200B' && c != '\uFEFF' && c != '\0') b.Append(c == '\u00A0' || c == '\u202F' || c == '\t' ? ' ' : c);
            List<string> l = new List<string>(); foreach (string s in b.ToString().Split('\n', '\r')) { string t = s.Trim(); if (t.Length > 0) l.Add(t); } return l;
        }
        /// <summary>"1,043", "9,70" and "4.02": three digits behind the sign are thousands, anything else is a fraction. Windows' region decides which sign the game writes.</summary>
        public static double Num(string s)
        {
            s = s.Trim().TrimStart('+'); int p = s.LastIndexOfAny(new char[] { '.', ',' });
            if (p >= 0) { string head = s.Substring(0, p).Replace(".", "").Replace(",", ""), tail = s.Substring(p + 1); s = tail.Length == 3 && head.TrimStart('-').TrimStart('0').Length > 0 ? head + tail : head + "." + tail; }
            double v; return double.TryParse(s, NumberStyles.Float, En, out v) && Math.Abs(v) < 1e9 ? v : 0;
        }
        static int Whole(string s) { double v = First(s); return Math.Abs(v) > 1e6 ? 0 : (int)Math.Round(v); }
        static double First(string s) { Match m = Regex.Match(s, @"-?\d+(?:[.,]\d+)*"); return m.Success ? Num(m.Value) : 0; }
        static bool Is(string s, string head) { return s.StartsWith(head, StringComparison.OrdinalIgnoreCase); }
        static string After(string s) { int c = s.IndexOf(':'); return c < 0 ? "" : s.Substring(c + 1).Trim(); }

        // ---- what the game copies ----------------------------------------------------------------------------------
        static bool FromGame(Item it, List<string> l)
        {
            List<List<string>> parts = new List<List<string>>(); List<string> now = new List<string>(); parts.Add(now); bool advanced = false, hasLevel = false;
            foreach (string s in l) { if (s == Line) { now = new List<string>(); parts.Add(now); } else now.Add(s); if (IsHead(s)) advanced = true; if (Is(s, "Item Level:")) hasLevel = true; }
            string cls = ""; List<string> names = new List<string>(); int at = 1;
            foreach (string s in parts[0]) if (Is(s, "Item Class:")) cls = After(s); else if (Is(s, "Rarity:")) it.Rarity = Rare(After(s)); else if (!Is(s, "You cannot use this item")) names.Add(s);
            if (names.Count == 0 && parts.Count > 1) { names = parts[1]; at = 2; }                                    // "You cannot use this item" stands between the rarity and the name, with a divider of its own
            if (it.Rarity.Length == 0 || names.Count == 0 || names.Count > 3 || names[0].Length > 90) return false; it.IsGem = it.Rarity == "Gem"; Names(it, cls, names);
            bool level = !hasLevel, done = false;
            for (int p = at; p < parts.Count; p++)
            {
                List<string> s = parts[p]; if (s.Count == 0) continue; string h = s[0];
                if (Is(h, "Requirements:")) { foreach (string x in s) Need(it, x); }                                   // the older form: "Level: 58", "Int: 133 (unmet)"
                else if (Is(h, "Requires:") || Is(h, "Support Requirements:")) { foreach (string x in s) foreach (string n in After(x).Split(',')) Need(it, n); }
                else if (Is(h, "Sockets:")) it.Sockets = SocketsIn(After(h));
                else if (Is(h, "Rune:")) { foreach (string x in s) it.Runes.Add(After(x)); }                           // only from PobLive: the game itself doesn't name them
                else if (Is(h, "Item Level:")) { it.ItemLevel = Whole(After(h)); level = true; }
                else if (Is(h, "Unidentified")) it.Identified = false;
                else if (h == "Corrupted" || h == "Twice Corrupted") it.Corrupted = true;
                else if (h == "Mirrored") it.Mirrored = true;
                else if (Is(h, "Note:")) { Match m = Regex.Match(After(h), @"^~(?:b/o|price)\s+([\d.,/]+\s+\S+)"); if (m.Success) it.Price = m.Groups[1].Value; }
                else if (h == "Split" || h == "Sanctified" || h == "Fractured Item" || h == "Unmodifiable") { }
                else if (it.IsGem) { if (p == at) GemHead(it, s); }
                else if (it.Rarity == "Currency") Loose(it, s);
                else if (!level || !hasLevel && it.Mods.Count == 0 && Keyed(h) && !IsHead(h) && !Is(h, "Grants Skill:")) foreach (string x in s) Property(it, x);
                else Mods(it, s, advanced, ref done);
            }
            Damage(it); return true;
        }

        static string Rare(string s)
        {
            switch (s.ToLowerInvariant()) { case "normal": return "Normal"; case "magic": return "Magic"; case "rare": return "Rare"; case "unique": case "relic": return "Unique"; case "gem": return "Gem"; case "currency": return "Currency"; } return s.Length < 20 ? s : "";
        }
        static void Names(Item it, string cls, List<string> n)
        {
            it.Class = Kind(cls); string last = n[n.Count - 1];
            if (it.IsGem || it.Rarity == "Currency")
            {
                it.Name = n[0]; if (!it.IsGem) it.Base = n[0]; else if (it.Class.Length == 0) it.Class = "Active Skill Gem";      // gems that hold other gems have no class line
                Match u = Regex.Match(it.Name, @"^(Uncut \w+ Gem) \(Level (\d+)\)$"); if (u.Success) { it.Name = it.Base = u.Groups[1].Value; it.GemLevel = Whole(u.Groups[2].Value); } return;
            }
            if (it.Class == "Coin") { it.Name = last; it.Base = "Prospero's Coin"; return; }
            if (n.Count == 1 && it.Rarity == "Unique" && Game.Base(last) == null && Game.IsUnique(last)) { it.Name = last; return; }      // the name alone: the base isn't known
            it.Base = BaseIn(last, it.Class); Game.BaseInfo b = Game.Base(it.Base); if (b != null) it.Class = b.Class;
            if (n.Count > 1) it.Name = n[0]; else if (it.Rarity == "Magic") it.Name = last;
        }
        /// <summary>The class as the player reads it to the name the data files use: "Quarterstaves" is "Warstaff", "Rings" is "Ring".</summary>
        static string Kind(string c)
        {
            switch (c)
            {
                case "Quarterstaves": return "Warstaff"; case "Staves": return "Staff"; case "Foci": return "Focus"; case "Charms": return "UtilityFlask"; case "Life Flasks": return "LifeFlask"; case "Mana Flasks": return "ManaFlask"; case "Traps": return "TrapTool"; case "Shields": case "Tower Shields": return "TowerShield"; case "Crest Shields": return "CrestShield";
                case "Skill Gems": return "Active Skill Gem"; case "Support Gems": return "Support Skill Gem"; case "Socketable": return "Augment"; case "Gloves": case "Boots": return c;
            }
            return c.EndsWith("s", StringComparison.Ordinal) ? c.Substring(0, c.Length - 1) : c;
        }
        /// <summary>"Superior Divine Crown", "Hale Wooden Buckler", "Expert Hexer's Robe": the longest run of words that is a base of this class. The line itself when there is none.</summary>
        static string BaseIn(string name, string cls)
        {
            string[] w = name.Split(' '); string slot = Item.SlotOf(cls);
            if (w.Length <= 16) for (int n = w.Length; n > 0; n--) for (int i = 0; i + n <= w.Length; i++) { string s = string.Join(" ", w, i, n); Game.BaseInfo b = Game.Base(s); if (b != null && (cls.Length == 0 || slot.Length > 0 && Item.SlotOf(b.Class) == slot)) return s; }
            return Is(name, "Superior ") ? name.Substring(9) : name;
        }

        // "Level 58" / "68 (unmet) Str" / "113 Intelligence" / "Int: 133 (unmet)" / "+5 Dex"
        static void Need(Item it, string s)
        {
            int n = Whole(s); if (n <= 0) return; string what = "";
            if (Regex.IsMatch(s, @"\bLevel\b")) { what = "Level"; it.NeedLevel = n; } else if (Regex.IsMatch(s, @"\bStr(ength)?\b")) { what = "Strength"; it.Str = n; } else if (Regex.IsMatch(s, @"\bDex(terity)?\b")) { what = "Dexterity"; it.Dex = n; } else if (Regex.IsMatch(s, @"\bInt(elligence)?\b")) { what = "Intelligence"; it.Int = n; } else return;
            if (s.IndexOf("(unmet)", StringComparison.Ordinal) >= 0) { it.Unmet = true; if (!it.Lacks.Contains(what)) it.Lacks.Add(what); }
        }
        static int SocketsIn(string s) { int n = 0; foreach (char c in s) if (c >= 'A' && c <= 'Z') n++; return Math.Min(n, 12); }

        static void GemHead(Item it, List<string> s)
        {
            foreach (string x in s) if (Is(x, "Level:")) it.GemLevel = Whole(After(x)); else if (x.IndexOf(':') >= 0) Property(it, x); else if (it.Tags.Count == 0) foreach (string t in x.Split(',')) if (t.Trim().Length > 0) it.Tags.Add(t.Trim());
            if (it.Tags.Contains("Support")) it.Class = "Support Skill Gem";
        }
        // runes, soul cores and idols say what they do: "Martial Weapons: 16% increased Physical Damage"
        static void Loose(Item it, List<string> s)
        {
            if (Is(s[0], "Stack Size:")) { foreach (string x in s) if (x.IndexOf(':') < 0) it.Tags.Add(x); } else if (it.Class == "Augment" && !IsHelp(s[0])) foreach (string x in s) if (x.IndexOf(": ", StringComparison.Ordinal) > 0) it.Mods.Add(new Mod(x, ""));
        }

        static void Property(Item it, string x)
        {
            int c = x.IndexOf(':'); Match m;
            if (c > 0)
            {
                string k = x.Substring(0, c).Trim(), v = x.Substring(c + 1).Trim(); if (k.Length > 40) return; if (Is(k, "Quality")) { it.Quality = Whole(v); return; } if (k == "Evasion") k = "Evasion Rating";
                if (it.IsGem || !k.EndsWith(" Damage", StringComparison.Ordinal)) { if (Regex.IsMatch(v, @"\d")) it.Props[k] = First(v); return; }
                double all = 0;                                                                                       // "414-1,043 (augmented)" or "27-36 (fire), 9-13 (cold)"
                foreach (Match d in Regex.Matches(v, @"(\d+(?:[.,]\d{3})*)-(\d+(?:[.,]\d{3})*)(?: \((fire|cold|lightning|chaos)\))?")) { double a = (Num(d.Groups[1].Value) + Num(d.Groups[2].Value)) / 2; all += a; if (k == "Elemental Damage" && d.Groups[3].Success) it.Props[char.ToUpperInvariant(d.Groups[3].Value[0]) + d.Groups[3].Value.Substring(1) + " Damage"] = a; }
                it.Props[k] = all; return;
            }
            if ((m = Regex.Match(x, @"^Recovers ([\d.,]+).*? over ([\d.,]+)")).Success) { it.Props["Recovers"] = Num(m.Groups[1].Value); it.Props["Seconds"] = Num(m.Groups[2].Value); }
            else if ((m = Regex.Match(x, @"^Lasts ([\d.,]+)")).Success) it.Props["Seconds"] = Num(m.Groups[1].Value);
            else if ((m = Regex.Match(x, @"^Consumes ([\d.,]+).*? of ([\d.,]+)")).Success) { it.Props["Charges per use"] = Num(m.Groups[1].Value); it.Props["Charges"] = Num(m.Groups[2].Value); }
        }

        // average hit and damage per second: the game shows neither, only the damage of each kind and the speed
        static void Damage(Item it)
        {
            if (it.Slot != "Weapon") return; double hit = 0, elements = 0, speed; bool any = false, mixed = it.Props.ContainsKey("Elemental Damage");
            foreach (KeyValuePair<string, double> p in it.Props) if (p.Key.EndsWith(" Damage", StringComparison.Ordinal) && !(mixed && (p.Key == "Fire Damage" || p.Key == "Cold Damage" || p.Key == "Lightning Damage"))) { hit += p.Value; if (p.Key != "Physical Damage" && p.Key != "Chaos Damage") elements += p.Value; any = true; }
            if (!any) return; it.Props["Average Hit"] = Math.Round(hit, 2); if (it.Props.TryGetValue("Attacks per Second", out speed)) { it.Props["DPS"] = Math.Round(hit * speed, 1); if (elements > 0) it.Props["Elemental DPS"] = Math.Round(elements * speed, 1); }
        }
        /// <summary>The damage of a weapon from its base, quality and lines, as the game works it out. For items without damage lines (Path of Building).</summary>
        public static void WorkOut(Item it, Game.BaseInfo b)
        {
            if (b == null || b.Speed <= 0) return; double more = (1 + it.Value("#% increased Physical Damage") / 100) * (1 + it.Quality / 100.0);
            it.Props["Physical Damage"] = Math.Round(((b.HitMin + b.HitMax) / 2 + it.Value("Adds # to # Physical Damage")) * more, 1);
            foreach (string e in new string[] { "Fire", "Cold", "Lightning", "Chaos" }) { double v = it.Value("Adds # to # " + e + " Damage"); if (v > 0) it.Props[e + " Damage"] = v; }
            it.Props["Attacks per Second"] = Math.Round(b.Speed * (1 + it.Value("#% increased Attack Speed") / 100), 2); it.Props["Critical Hit Chance"] = Math.Round((b.Crit + it.Value("+#% to Critical Hit Chance")) * (1 + it.Value("#% increased Critical Hit Chance") / 100), 2); Damage(it);
        }

        // One part of mod lines. Normal copy: marks at the end of a line. Advanced copy: a "{ Prefix Modifier ... }" line above. In uniques the part after the mods is a story, not a mod
        static void Mods(Item it, List<string> s, bool advanced, ref bool done)
        {
            bool heads = false, marks = false, late = false; foreach (string x in s) { string k = Mark(x); if (IsHead(x)) heads = true; if (k == "implicit" || k == "enchant" || k == "rune") marks = true; else if (k.Length > 0) late = true; }
            bool skills = Is(s[0], "Grants Skill:"); if (!heads && !marks && !skills) { if (done || advanced && !late || IsHelp(s[0]) || it.Rarity == "Normal") return; done = true; }
            string type = skills ? "implicit" : "";
            for (int i = 0; i < s.Count; i++)
            {
                string x = s[i], k = Mark(x);
                if (IsHead(x)) { type = Head(x); if (type != "implicit" && type != "enchant") done = true; continue; } if (x[0] == '(' && x[x.Length - 1] == ')') continue;      // an explanation, not a mod
                if (k.Length > 0) x = x.Substring(0, x.LastIndexOf('(')).Trim(); else if (marks && !heads) for (int j = i + 1; j < s.Count && k.Length == 0; j++) k = Mark(s[j]);          // a mod over two lines has its mark only at the end
                Add(it, x, k.Length > 0 ? k : type);
            }
        }
        static bool IsHead(string s) { return s.StartsWith("{ ", StringComparison.Ordinal); }
        static string Head(string h) { foreach (string k in new string[] { "Implicit", "Enhancement", "Fractured", "Desecrated", "Crafted" }) if (h.IndexOf(k, StringComparison.Ordinal) >= 0) return k == "Enhancement" ? "enchant" : k.ToLowerInvariant(); return ""; }
        static string Mark(string s) { if (s.Length > 6 && s[s.Length - 1] == ')') foreach (string k in new string[] { "implicit", "enchant", "rune", "crafted", "desecrated", "fractured" }) if (s.EndsWith("(" + k + ")", StringComparison.Ordinal)) return k; return ""; }
        static void Add(Item it, string x, string type)
        {
            int u = x.IndexOf(" — Unscalable Value", StringComparison.Ordinal); if (u >= 0) x = x.Substring(0, u); x = Regex.Replace(x, @"(?<=[\d\p{L}])\((?:\.\.\.|-?[\d.,]+(?:--?[\d.,]+)?|)\)", "").Trim();        // "151(135-154)%", "+4(3) to", "Legacy of Gold(...)"
            if (x.Length > 0) it.Mods.Add(new Mod(x, type));
        }
        static bool IsHelp(string s) { foreach (string h in Help) if (Is(s, h)) return true; return false; }

        // ---- what Path of Building keeps ------------------------------------------------------------------------------
        static bool FromBuilding(Item it, List<string> l)
        {
            List<string> names = new List<string>(); int left = 0, variant = 0; bool mods = false; string cls = ""; it.FromPob = it.NameOnly = true;
            foreach (string raw in l)
            {
                string x = raw; if (x[0] == '<') continue; if (Is(x, "Item Class:")) { cls = After(x); continue; } if (Is(x, "Rarity:")) { it.Rarity = Rare(After(x)); continue; }
                int c = x.IndexOf(':'); if (names.Count == 0 || names.Count == 1 && c < 0 && x[0] != '{' && !mods && (it.Rarity == "Rare" || it.Rarity == "Unique")) { names.Add(x); continue; } it.NameOnly = false;
                if (!mods && c > 0 && x[0] != '{')
                {
                    string v = After(x);
                    switch (x.Substring(0, c))
                    {
                        case "Implicits": left = Whole(v); mods = true; break; case "Item Level": it.ItemLevel = Whole(v); break; case "LevelReq": it.NeedLevel = Whole(v); break; case "Selected Variant": variant = Whole(v); break;
                        case "Sockets": it.Sockets += SocketsIn(v); break; case "Rune": if (v.Length > 0 && v != "None") it.Runes.Add(v); break; case "Quality": case "Armour": case "Evasion": case "Energy Shield": case "Runic Ward": case "Spirit": case "Charm Slots": Property(it, x); break;
                    }
                    continue;
                }
                mods = true; switch (x) { case "Corrupted": case "Twice Corrupted": it.Corrupted = true; continue; case "Mirrored": it.Mirrored = true; continue; case "Unidentified": it.Identified = false; continue; case "Sanctified": case "Split": case "Unmodifiable": continue; }
                string type = left-- > 0 ? "implicit" : ""; bool here = true; double range = 0.5;
                while (x.Length > 0 && x[0] == '{')
                {
                    int e = x.IndexOf('}'); if (e < 0) break; string t = x.Substring(1, e - 1); x = x.Substring(e + 1).TrimStart();
                    if (t == "rune" || t == "crafted" || t == "desecrated" || t == "fractured" || t == "enchant" && type != "rune") type = t; else if (t == "disabled") here = false;
                    else if (Is(t, "range:")) range = Math.Max(0, Math.Min(1, Num(t.Substring(6).Split(',')[0]))); else if (Is(t, "variant:") && variant > 0) here &= Array.IndexOf(t.Substring(8).Split(','), variant.ToString(En)) >= 0;
                }
                if (here && x.Length > 0) Add(it, Rolled(x, range), type);
            }
            if (it.Rarity.Length == 0 || names.Count == 0 || names[0].Length > 90) return false; it.IsGem = it.Rarity == "Gem"; Names(it, cls, names);
            Game.BaseInfo b = it.Slot.Length > 0 ? Game.Base(it.Base) : null; if (b == null) return true; if (!it.NameOnly) WorkOut(it, b);
            double part = Math.Max(0, 1 + it.Value("#% increased Attribute Requirements") / 100); it.Str = (int)Math.Round(b.Str * part); it.Dex = (int)Math.Round(b.Dex * part); it.Int = (int)Math.Round(b.Int * part); return true;      // Path of Building leaves these out, they come from the base
        }
        // a planned item can hold "(8-12)% increased": range says where the roll is, 0 to 1
        static string Rolled(string x, double range)
        {
            return Regex.Replace(x, @"\((-?[\d.]+)-(-?[\d.]+)\)", delegate(Match m) { double a = Num(m.Groups[1].Value), b = Num(m.Groups[2].Value), v = a + range * (b - a); return Math.Round(v, m.Value.IndexOf('.') < 0 ? 0 : 2).ToString("0.##", En); });
        }
    }
}
