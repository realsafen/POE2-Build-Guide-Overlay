using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace BuildGuide
{
    /// <summary>
    /// Which uncut gem makes a skill or a support. Kind: "Uncut Skill Gem", "Uncut Spirit Gem", "Uncut Support Gem", or "" when it can't be cut or nobody knows it. Level: the lowest one that makes it, 0 when there is none.
    /// Want: the level the build wants a skill to have now (see GemCheck), because a new gem gets the level of the uncut one, otherwise 0. Text: "Uncut Support Gem (Level 2) or higher", "Can’t be cut: buy it", "Comes with Gloomform". Line: the same as a whole sentence, "Make it from an Uncut Support Gem (Level 2) or higher".
    /// </summary>
    sealed class Cut { public string Kind = "", Text = "", Line = ""; public int Level, Want; }

    /// <summary>What the program knows about the game itself: passive tree, areas, gems, items and the built-in builds. Packed inside the exe, unpacked when first needed.</summary>
    static class Game
    {
        /// <summary>A packed file inside the exe ("tree", "areas", "gems", "items", "gloves", "build-gloomswarm"), or null.</summary>
        public static string Text(string name) { using (Stream s = Packed(name)) return s == null ? null : Unpack(s); }
        /// <summary>The same for a picture: unpacked, but not read as text.</summary>
        /// <summary>The packed file as it is, or null.</summary>
        public static byte[] Packs(string name) { using (Stream s = Packed(name)) { if (s == null) return null; using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } } }
        public static MemoryStream Raw(string name) { using (Stream s = Packed(name)) using (GZipStream g = new GZipStream(s, CompressionMode.Decompress)) { MemoryStream m = new MemoryStream(); g.CopyTo(m); m.Position = 0; return m; } }
        static Stream Packed(string name)
        {
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".gz"); if (s != null) return s;
            string f = Path.Combine(Environment.GetEnvironmentVariable("BUILDGUIDE_DATA") ?? "data", name + ".gz"); return File.Exists(f) ? File.OpenRead(f) : null;      // tests run without the exe
        }
        static string Unpack(Stream s) { using (GZipStream g = new GZipStream(s, CompressionMode.Decompress)) using (StreamReader r = new StreamReader(g, Encoding.UTF8)) return r.ReadToEnd(); }
        static readonly object gate = new object();

        // ---- passive tree ----
        public sealed class Node
        {
            public int Num, Type; public string Id, Name, Asc = ""; public float X, Y; public string[] Stats; public int[] Needs = new int[0]; public bool Quest, Free, SetOnly;      // Type: 0 small, 1 notable, 2 keystone, 3 jewel socket, 4 start of an ascendancy, 5 start of a class, 6 attribute. Needs: points that must be taken before this one can be
            public readonly List<Node> Links = new List<Node>(); public Dictionary<string, KeyValuePair<string, string[]>> Other;      // name and stats that are different for one class ("Huntress")
            /// <summary>Name as this class sees it.</summary>
            public string NameFor(string cls) { KeyValuePair<string, string[]> o; return Other != null && Other.TryGetValue(BaseClass(cls), out o) ? o.Key : Name; }
            public string[] StatsFor(string cls) { KeyValuePair<string, string[]> o; return Other != null && Other.TryGetValue(BaseClass(cls), out o) && o.Value.Length > 0 ? o.Value : Stats; }
        }
        public sealed class Cls { public string Name; public int Str, Dex, Int, Start; public readonly Dictionary<string, string> Asc = new Dictionary<string, string>(); }      // Asc: "Huntress3" -> "Ritualist"
        static Dictionary<int, Node> nodes; static Dictionary<string, Node> names; static List<Node[]> edges; static List<int> bends; static List<Cls> classes;
        static void Tree()
        {
            lock (gate)
            {
                if (nodes != null) return; object o = Json.Parse(Text("tree")); Dictionary<int, Node> d = new Dictionary<int, Node>(); names = new Dictionary<string, Node>(); edges = new List<Node[]>(); bends = new List<int>(); classes = new List<Cls>();
                foreach (object x in Json.List(o, "nodes"))
                {
                    List<object> a = Json.List(x); Node n = new Node(); n.Num = Json.ToInt(a[0]); n.Id = (string)a[1]; n.X = Json.ToInt(a[2]); n.Y = Json.ToInt(a[3]); n.Type = Json.ToInt(a[4]); n.Name = (string)a[5]; n.Stats = Strings(Json.List(a[6]));
                    if (a.Count > 7) { n.Asc = Json.Str(a[7], "asc"); n.Quest = Json.Int(a[7], "quest") > 0; n.Free = Json.Int(a[7], "free") > 0; n.SetOnly = Json.Int(a[7], "setOnly") > 0; List<object> need = Json.List(a[7], "need"); if (need.Count > 0) { n.Needs = new int[need.Count]; for (int i = 0; i < n.Needs.Length; i++) n.Needs[i] = Json.ToInt(need[i]); } if (Json.Has(a[7], "alt")) { n.Other = new Dictionary<string, KeyValuePair<string, string[]>>(); foreach (KeyValuePair<string, object> p in Json.Map(a[7], "alt")) n.Other[p.Key] = new KeyValuePair<string, string[]>((string)Json.List(p.Value)[0], Strings(Json.List(Json.List(p.Value)[1]))); } }
                    d[n.Num] = n; names[n.Id] = n;
                }
                foreach (object x in Json.List(o, "edges")) { List<object> a = Json.List(x); Node p, q; if (d.TryGetValue(Json.ToInt(a[0]), out p) && d.TryGetValue(Json.ToInt(a[1]), out q)) { p.Links.Add(q); q.Links.Add(p); edges.Add(new Node[] { p, q }); bends.Add(a.Count > 2 ? Json.ToInt(a[2]) : 0); } }
                foreach (object x in Json.List(o, "classes")) { Cls c = new Cls(); c.Name = Json.Str(x, "name"); c.Str = Json.Int(x, "str"); c.Dex = Json.Int(x, "dex"); c.Int = Json.Int(x, "int"); c.Start = Json.Int(x, "start"); foreach (object y in Json.List(x, "asc")) c.Asc[Json.Str(y, "id")] = Json.Str(y, "name"); classes.Add(c); }
                nodes = d;
            }
        }
        static string[] Strings(List<object> l) { string[] r = new string[l.Count]; for (int i = 0; i < r.Length; i++) r[i] = l[i] as string ?? ""; return r; }
        public static Node NodeOf(int number) { Tree(); Node n; return nodes.TryGetValue(number, out n) ? n : null; }
        public static Node NodeOf(string logId) { Tree(); Node n; return logId != null && names.TryGetValue(logId, out n) ? n : null; }
        public static ICollection<Node> Nodes { get { Tree(); return nodes.Values; } }
        public static IList<Node[]> Edges { get { Tree(); return edges; } }
        /// <summary>For each of the Edges: 0 = a straight line, otherwise the circle it runs on (radius Radii[number]). The sign says on which side the middle of the circle lies.</summary>
        public static IList<int> Bends { get { Tree(); return bends; } }
        public static readonly int[] Radii = { 0, 82, 164, 334, 488, 657, 839, 250, 1076, 1320 };
        public static IList<Cls> Classes { get { Tree(); return classes; } }

        /// <summary>"Ritualist" and "Huntress" both give "Huntress". Unknown names come back as they are.</summary>
        public static string BaseClass(string name) { foreach (Cls c in Classes) { if (c.Name == name) return name; foreach (KeyValuePair<string, string> a in c.Asc) if (a.Value == name || a.Key == name) return c.Name; } return name ?? ""; }
        public static Cls ClassOf(string name) { string b = BaseClass(name); foreach (Cls c in Classes) if (c.Name == b) return c; return null; }
        /// <summary>"Huntress3" gives "Ritualist".</summary>
        public static string AscendancyName(string id) { foreach (Cls c in Classes) foreach (KeyValuePair<string, string> a in c.Asc) if (a.Key == id) return a.Value; return id ?? ""; }
        public static string AscendancyId(string name) { foreach (Cls c in Classes) foreach (KeyValuePair<string, string> a in c.Asc) if (a.Value == name) return a.Key; return ""; }

        // ---- areas ----
        public sealed class Area { public string Id, Name, Kind; public int Act, Level; public bool Waypoint; public string[] Links; public bool Safe { get { return Kind == "town" || Kind == "hideout"; } } }     // Kind: town, hideout, campaign, trial, map, other
        static Dictionary<string, Area> areas;
        public static Area AreaOf(string id)
        {
            lock (gate) if (areas == null) { Dictionary<string, Area> d = new Dictionary<string, Area>(); foreach (object x in Json.List(Json.Parse(Text("areas")))) { List<object> a = Json.List(x); Area r = new Area(); r.Id = (string)a[0]; r.Name = (string)a[1]; r.Act = Json.ToInt(a[2]); r.Level = Json.ToInt(a[3]); r.Kind = (string)a[4]; r.Links = Strings(Json.List(a[5])); r.Waypoint = Json.ToInt(a[6]) > 0; d[r.Id] = r; } areas = d; }
            Area v; return id != null && areas.TryGetValue(id, out v) ? v : null;
        }
        /// <summary>Town or hideout. An unknown area that calls itself a hideout counts too.</summary>
        public static bool Safe(string id) { Area a = AreaOf(id); return a != null ? a.Safe : id != null && id.StartsWith("Hideout", StringComparison.Ordinal); }
        public static string AreaName(string id) { Area a = AreaOf(id); return a != null ? a.Name : id ?? ""; }

        // ---- gems ----
        public sealed class GemInfo
        {
            public string Name, Id, Type, Color, Category = ""; public int Str, Dex, Int, Tier; public bool Lineage; public string[] Tags;      // Type: active, spirit, support. Str, Dex, Int: how much of the attribute asked for is this one, in percent. Tier: the uncut gem it can be made from, 0 for what only comes with gear or class. Category: one skill can't hold two supports of the same ("Rapid Attacks")
            /// <summary>Made from an uncut gem, so its level is up to him. Skills that come with gear or class have none of their own.</summary>
            public bool Own { get { return Tier > 0 && Type != "support"; } }
            /// <summary>Always on.</summary>
            public bool Aura { get { return Type == "spirit" || Array.IndexOf(Tags, "persistent") >= 0; } }
            /// <summary>Made from an uncut spirit gem: only those have the levels 4, 8 and 14. Skeletons and the like are always on too, but made from an uncut skill gem (1, 3, 5, 7, 9, 11, 13).</summary>
            public bool Spirit { get { return Type != "support" && (Tier == 4 || Tier == 8 || Tier == 14); } }
        }
        static Dictionary<string, GemInfo> gemNames, gemIds, supports;
        static void Gems()
        {
            lock (gate)
            {
                if (gemNames != null) return; Dictionary<string, GemInfo> n = new Dictionary<string, GemInfo>(StringComparer.OrdinalIgnoreCase), d = new Dictionary<string, GemInfo>(), u = new Dictionary<string, GemInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (object x in Json.List(Json.Parse(Text("gems")))) { List<object> a = Json.List(x), w = Json.List(a[4]); GemInfo g = new GemInfo(); g.Name = (string)a[0]; g.Id = (string)a[1]; g.Type = (string)a[2]; g.Color = a[3] as string ?? ""; g.Str = Json.ToInt(w[0]); g.Dex = Json.ToInt(w[1]); g.Int = Json.ToInt(w[2]); g.Tier = Json.ToInt(a[5]); g.Lineage = Json.ToInt(a[6]) > 0; g.Tags = Strings(Json.List(a[7])); d[g.Id] = g; GemInfo old; if (!n.TryGetValue(g.Name, out old) || g.Tier > 0 || old.Tier == 0 && g.Id.IndexOf("Unique", StringComparison.Ordinal) < 0) n[g.Name] = g; if (g.Type == "support") { g.Category = a.Count > 8 ? (string)a[8] : Bare(g.Name); u[g.Name] = g; } }
                gemIds = d; supports = u; gemNames = n;
            }
        }
        /// <summary>By name ("Herald of Ice") or by the game's id ("Metadata/Items/Gems/SkillGemHeraldOfIce"). Null when unknown. When several have this name: the one that can be made from an uncut gem.</summary>
        public static GemInfo Gem(string nameOrId) { Gems(); GemInfo v; if (nameOrId == null) return null; return gemNames.TryGetValue(nameOrId.Replace('’', '\''), out v) || gemIds.TryGetValue(nameOrId, out v) ? v : null; }
        /// <summary>The support with this name. Five names belong to a skill too ("Unleash").</summary>
        public static GemInfo Support(string name) { Gems(); GemInfo v; return name != null && supports.TryGetValue(name.Replace('’', '\'').Trim(), out v) ? v : null; }
        /// <summary>Which uncut gem makes this skill or support, by name or by the game's id. "Rapid Attacks I|Rapid Attacks II" (a picture that fits both): the first one that is known. The lowest levels are the game's own (crafting_level), the same as in Path of Building and on poe2db.</summary>
        public static Cut CutOf(string name)
        {
            Cut c = new Cut(); GemInfo g = null; if (name != null) foreach (string x in name.Split('|')) { if (g != null) break; GemInfo s = Support(x), a = Gem(x.Trim()); g = s != null && (a == null || !a.Own) ? s : a; } if (g == null) return c; bool support = g.Type == "support";
            if (g.Tier > 0) { c.Kind = support ? "Uncut Support Gem" : g.Spirit ? "Uncut Spirit Gem" : "Uncut Skill Gem"; c.Level = g.Tier; c.Text = c.Kind + " (Level " + c.Level + ") or higher"; c.Line = "Make it from an " + c.Text; }
            else { c.Text = support ? "Can’t be cut: buy it" : "Can’t be cut: it comes with gear or class"; c.Line = support ? "Buy it, it can’t be made from an uncut gem" : "It comes with gear or class"; } return c;
        }
        /// <summary>"Rapid Attacks II" without its number.</summary>
        public static string Bare(string name) { int i = name.LastIndexOf(' '); return i > 0 && Array.IndexOf(Numbers, name.Substring(i + 1)) > 0 ? name.Substring(0, i) : name; }
        /// <summary>2 for "Rapid Attacks II", 0 for a name without a number.</summary>
        public static int Number(string name) { int i = name.LastIndexOf(' '); return i < 0 ? 0 : Math.Max(0, Array.IndexOf(Numbers, name.Substring(i + 1))); }
        static readonly string[] Numbers = { "", "I", "II", "III", "IV", "V" };
        /// <summary>The level of the character that a gem of this level needs (place 0 isn't used). The same for all skills, make-data.py checks it.</summary>
        public static readonly int[] GemLevels = { 1, 1, 3, 6, 10, 14, 18, 22, 26, 31, 36, 41, 46, 52, 58, 64, 66, 72, 78, 84, 90 };
        /// <summary>How much of an attribute a skill gem of this level needs, when `percent` of its weight lies there (GemInfo.Str, Dex, Int). The game's own rule: Mirage Archer level 14 needs 103 Dexterity, Bloodied Blade level 4 13 Strength and 13 Dexterity.</summary>
        public static int GemNeeds(int level, int percent) { if (percent <= 0 || level < 1) return 0; int n = (int)Math.Floor((5 + (GemLevels[Math.Min(level, 20)] - (level == 1 ? 4 : 3)) * 1.7) * Math.Pow(percent / 100.0, 0.9) + 0.5) + 4; return n < 8 ? 0 : n; }
        /// <summary>Every support takes this much of the attribute of its colour, all supports of all skills together. The skills window counts it: "Support Gem Capacity: Str (7/124)" is seven red ones in use with 622 Strength.</summary>
        public const int SupportNeeds = 5;

        // ---- items ----
        public sealed class BaseInfo { public string Name, Class; public int DropLevel, Str, Dex, Int, Level; public double HitMin, HitMax, Crit, Speed, Heals; }      // HitMin, HitMax: physical damage. Crit in percent. Speed: attacks per second. Heals: life or mana of one flask use. Class: "Two Hand Sword", "Ring", "Body Armour" ...
        public sealed class RuneInfo { public string Name, Id; public Dictionary<string, string[]> On = new Dictionary<string, string[]>(); }     // On: "Martial Weapon" -> what it does there
        static Dictionary<string, BaseInfo> bases; static HashSet<string> uniques; static Dictionary<string, RuneInfo> runes;
        static void Items()
        {
            lock (gate)
            {
                if (bases != null) return; object o = Json.Parse(Text("items")); Dictionary<string, BaseInfo> d = new Dictionary<string, BaseInfo>(); uniques = new HashSet<string>(); runes = new Dictionary<string, RuneInfo>();
                foreach (KeyValuePair<string, object> p in Json.Map(o, "bases")) { List<object> a = Json.List(p.Value); BaseInfo b = new BaseInfo(); b.Name = p.Key; b.Class = (string)a[0]; b.DropLevel = Json.ToInt(a[1]); b.Str = Json.ToInt(a[2]); b.Dex = Json.ToInt(a[3]); b.Int = Json.ToInt(a[4]); b.Level = Json.ToInt(a[5]); if (a.Count > 10) { b.HitMin = Json.ToInt(a[6]); b.HitMax = Json.ToInt(a[7]); b.Crit = Json.ToInt(a[8]) / 100.0; int t = Json.ToInt(a[9]); b.Speed = t > 0 ? 1000.0 / t : 0; b.Heals = Json.ToInt(a[10]); } d[p.Key] = b; }
                foreach (object x in Json.List(o, "uniques")) uniques.Add((string)x); foreach (object x in Json.List(o, "runes")) { List<object> a = Json.List(x); RuneInfo r = new RuneInfo(); r.Name = (string)a[0]; r.Id = (string)a[1]; foreach (KeyValuePair<string, object> p in Json.Map(a[2])) r.On[p.Key] = Strings(Json.List(p.Value)); if (!runes.ContainsKey(r.Name)) runes[r.Name] = r; }
                bases = d;
            }
        }
        public static BaseInfo Base(string name) { Items(); BaseInfo b; return name != null && bases.TryGetValue(name, out b) ? b : null; }
        /// <summary>The base inside a longer name: "Dense Gargantuan Mana Flask of the Plentiful" gives "Gargantuan Mana Flask".</summary>
        public static BaseInfo BaseIn(string name) { Items(); BaseInfo best = null; if (name != null) { BaseInfo e; if (bases.TryGetValue(name, out e)) return e; foreach (BaseInfo b in bases.Values) if ((best == null || b.Name.Length > best.Name.Length) && name.IndexOf(b.Name, StringComparison.Ordinal) >= 0) best = b; } return best; }
        public static bool IsUnique(string name) { Items(); return name != null && uniques.Contains(name.Replace('’', '\'')); }
        public static RuneInfo Rune(string name) { Items(); RuneInfo r; return name != null && runes.TryGetValue(name.Replace('’', '\''), out r) ? r : null; }

        // ---- the builds from the guide ----
        public static List<Build> Builds() { List<Build> l = new List<Build>(); foreach (string n in new string[] { "build-gloomswarm", "build-shadow", "build-monk" }) { string t = Text(n); if (t == null) continue; Build b = Build.Read(t); b.BuiltIn = true; l.Add(b); } return l; }
    }
}
