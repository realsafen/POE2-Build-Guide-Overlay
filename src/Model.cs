using System;
using System.Collections.Generic;

namespace BuildGuide
{
    // =================================================================================================================
    //  The shared format. Every part of the program speaks it. See docs/FORMAT.md. Don't change it alone.
    // =================================================================================================================

    enum Kind { Point, Refund, Gem, Item, Rune, Quest, Trial, Change, Buy }
    /// <summary>Later: not possible yet. Now: can be done. Done. Skipped: the player said no. Replaced: something newer took its place, it doesn't matter any more.</summary>
    enum State { Later, Now, Done, Skipped, Replaced }

    /// <summary>One thing to do. Made by Plan.Steps(build) from the lists of a build, in build order.</summary>
    sealed class Step
    {
        public string Id = "";                 // never changes: the player's progress is kept under it. "p:56651", "r:23162" (a second time for the same point: "p:56651:2"), "gear:weapon-agnar", "gem:herald-of-ice", "q1", "trial-1", "change-41"
        public Kind Kind; public int Level = 1;       // from this character level on it can be done
        public string Do = "", Why = ""; public List<string> How = new List<string>();      // "Take Primal Instinct" / "8% attack speed, bigger area" / up to 4 short lines
        public bool Must;                      // needed for the finished build, or a permanent bonus: the overlay warns when it is left behind
        public string Area = ""; public int AreaLevel, Act;      // where it happens: the game's area id ("G1_11"). Several ids are divided by a space
        public int Points, Spirit, Ascendancy; // what it gives for good: weapon set points, Spirit, ascendancy points
        public string Bonus = "";              // other permanent bonus in words: "+10% cold resistance"
        public string After = "";              // id of the step that has to be done first: the places for body runes open with "p:39552"
        public Take Take; public Wear Wear; public GemPlan Gem;  // the entry it was made from, or null
        public int Order;                      // place in the build, set by Plan.Steps

        public static Step From(object o)
        {
            Step s = new Step(); s.Id = Json.Str(o, "id"); s.Kind = (Kind)Enum.Parse(typeof(Kind), Json.Has(o, "kind") ? Json.Str(o, "kind") : "Quest", true); s.Level = Math.Max(1, Json.Int(o, "level")); s.Do = Json.Str(o, "do"); s.Why = Json.Str(o, "why"); s.How = Json.Strings(o, "how"); s.Must = Json.Yes(o, "must");
            s.Area = Json.Str(o, "area"); s.AreaLevel = Json.Int(o, "areaLevel"); s.Act = Json.Int(o, "act"); s.Points = Json.Int(o, "points"); s.Spirit = Json.Int(o, "spirit"); s.Ascendancy = Json.Int(o, "ascendancy"); s.Bonus = Json.Str(o, "bonus"); s.After = Json.Str(o, "after"); return s;
        }
        public Out Write() { return new Out().Put("id", Id).Put("kind", Kind.ToString().ToLowerInvariant()).Put("level", Level).Put("do", Do).Put("why", Why).Put("how", How).Put("must", Must).Put("area", Area).Put("areaLevel", AreaLevel).Put("act", Act).Put("points", Points).Put("spirit", Spirit).Put("ascendancy", Ascendancy).Put("bonus", Bonus).Put("after", After); }
    }

    /// <summary>One passive point: take it, or give it back.</summary>
    sealed class Take
    {
        public int Node; public string Id = "";       // the number Path of Building uses, and the name the log and .build files use ("projectiles15")
        public int Level = 1; public bool Out;         // Out: refund it
        public string Pick = "", Why = "", After = ""; // Pick: attribute points: "Strength", "Dexterity" or "Intelligence"
        public int Set, Trial;                         // Set: 0 both, 1 or 2 only for that weapon set. Trial: 1 to 4 for ascendancy points (0 for normal ones)
        public static Take From(object o) { Take t = new Take(); t.Node = Json.Int(o, "node"); t.Id = Json.Str(o, "id"); t.Level = Math.Max(1, Json.Int(o, "level")); t.Out = Json.Yes(o, "out"); t.Pick = Json.Str(o, "pick"); t.Why = Json.Str(o, "why"); t.Set = Json.Int(o, "set"); t.Trial = Json.Int(o, "trial"); t.After = Json.Str(o, "after"); return t; }
        public Out Write() { return new Out().Put("node", Node).Put("id", Id).Put("level", Level).Put("out", Out).Put("pick", Pick).Put("why", Why).Put("set", Set).Put("trial", Trial).Put("after", After); }
    }

    /// <summary>A stat an item must have. Text is the game's own line with # for the number: "+#% to Fire Resistance". Sums use a name from docs/FORMAT.md: "sum:elemental resistance".</summary>
    sealed class Stat
    {
        public string Text = ""; public double Min, Good; public bool Must = true, Sure;      // Good: from here on it can't get better for this build (0 = more is better). Sure: a unique with random lines, not every copy has this one
        /// <summary>Only something to look for, without a number: "increased Evasion Rating".</summary>
        public bool Wish { get { return !Must && Min == 0 && Text.IndexOf('#') >= 0; } }
        /// <summary>The same in plain words. "#% increased Evasion Rating" and "+# to Evasion Rating" have to stay different.</summary>
        public string Words { get { string t = Text; if (t.StartsWith("Adds # to # ", System.StringComparison.Ordinal)) return "Added " + t.Substring(12); t = (t.StartsWith("#", System.StringComparison.Ordinal) ? t : t.Replace("#% of ", "a part of ")).Replace("+#% to ", "+% ").Replace("+# to ", "+ ").Replace("#", "").Replace("  ", " ").Trim(); return t.Length == 0 ? Text : char.ToUpperInvariant(t[0]) + t.Substring(1); } }
        public static Stat From(object o) { Stat s = new Stat(); s.Text = Json.Str(o, "text"); s.Min = Json.Num(o, "min"); s.Good = Json.Num(o, "good"); s.Must = !Json.Yes(o, "nice"); s.Sure = Json.Yes(o, "sure"); return s; }
        public Out Write() { return new Out().Put("text", Text).Put("min", Min).Put("good", Good).Put("nice", !Must).Put("sure", Sure); }
    }

    /// <summary>Something to wear from a level on.</summary>
    sealed class Wear
    {
        public string Id = "", Slot = "";              // slots: see Slots.All
        public int Level = 1, Until;                   // Until: last level it is worn (0 = open end, or until the next entry for the slot)
        public string Name = "", Base = ""; public bool Unique, Must, RuneOnly;      // RuneOnly: the item stays, only runes change
        public string Why = "", After = ""; public List<string> How = new List<string>();
        public int NeedLevel, Str, Dex, Int;           // what the item asks for
        /// <summary>A rare thing of a guide that says which stats to look for, but not how much. Its base is only a suggestion: any item with enough of these stats will do. Not for flasks and charms, there the base is what counts.</summary>
        public bool Loose { get { return !Unique && !RuneOnly && Stats.Count > 0 && !Slot.EndsWith("flask", System.StringComparison.Ordinal) && !Slot.StartsWith("Charm", System.StringComparison.Ordinal) && Stats.TrueForAll(delegate(Stat s) { return !s.Must; }) && Stats.Exists(delegate(Stat s) { return s.Wish; }); } }
        /// <summary>The stats of the list that an item doesn't have, the most important first.</summary>
        public List<Stat> Without(Item i) { return Stats.FindAll(delegate(Stat s) { return i.Value(s.Text) <= 0; }); }
        /// <summary>At least half of the list is on it. Of an item that is known by name only, the base has to be the one of the guide.</summary>
        public bool Enough(Item i) { Game.BaseInfo b = Slot.StartsWith("Weapon", System.StringComparison.Ordinal) || Slot.StartsWith("Offhand", System.StringComparison.Ordinal) ? Game.Base(Base) : null; return i != null && (b == null || i.Class.Length == 0 || Kind(b.Class) == Kind(i.Class)) && (i.NameOnly ? i.Base.Length > 0 && Game.Bare(i.Base) == Game.Bare(Base) : Without(i).Count * 2 <= Stats.Count); }
        static string Kind(string c) { return c.Substring(c.LastIndexOf(' ') + 1); }
        public List<Stat> Stats = new List<Stat>(); public List<string> Runes = new List<string>(); public int Sockets;
        public string Price = "", Search = ""; public int BuyAt;    // "up to 2.5 div", link to the trade site, level from which to look for it (0 = when it can be worn)
        public static Wear From(object o)
        {
            Wear w = new Wear(); w.Id = Json.Str(o, "id"); w.Slot = Json.Str(o, "slot"); w.Level = Math.Max(1, Json.Int(o, "level")); w.Until = Json.Int(o, "until"); w.Name = Json.Str(o, "name"); w.Base = Json.Str(o, "base"); w.Unique = Json.Yes(o, "unique"); w.Must = Json.Yes(o, "must"); w.RuneOnly = Json.Yes(o, "runeOnly"); w.Why = Json.Str(o, "why"); w.How = Json.Strings(o, "how");
            w.NeedLevel = Json.Int(o, "needLevel"); w.Str = Json.Int(o, "str"); w.Dex = Json.Int(o, "dex"); w.Int = Json.Int(o, "int"); foreach (object s in Json.List(o, "stats")) w.Stats.Add(Stat.From(s)); w.Runes = Json.Strings(o, "runes"); w.Sockets = Json.Int(o, "sockets"); w.Price = Json.Str(o, "price"); w.Search = Json.Str(o, "search"); w.BuyAt = Json.Int(o, "buyAt"); w.After = Json.Str(o, "after"); return w;
        }
        public Out Write()
        {
            List<object> st = new List<object>(); foreach (Stat s in Stats) st.Add(s.Write());
            return new Out().Put("id", Id).Put("slot", Slot).Put("level", Level).Put("until", Until).Put("name", Name).Put("base", Base).Put("unique", Unique).Put("must", Must).Put("runeOnly", RuneOnly).Put("why", Why).Put("how", How).Put("needLevel", NeedLevel).Put("str", Str).Put("dex", Dex).Put("int", Int).Put("stats", st).Put("runes", Runes).Put("sockets", Sockets).Put("price", Price).Put("search", Search).Put("buyAt", BuyAt).Put("after", After);
        }
    }

    /// <summary>A skill with its supports, most important support first.</summary>
    sealed class GemPlan
    {
        public string Id = "", Name = "", Gem = "";    // Gem: the game's id ("Metadata/Items/Gems/SkillGemHeraldOfIce"), found with Game.Gem(name)
        public int Level = 1, Until, Set;              // Set: 0 both weapon sets, 1 or 2 only that one
        public List<string> Supports = new List<string>(); public string Why = "", Note = "", After = ""; public bool Must;
        public static GemPlan From(object o) { GemPlan g = new GemPlan(); g.Id = Json.Str(o, "id"); g.Name = Json.Str(o, "name"); g.Gem = Json.Str(o, "gem"); g.Level = Math.Max(1, Json.Int(o, "level")); g.Until = Json.Int(o, "until"); g.Set = Json.Int(o, "set"); g.Supports = Json.Strings(o, "supports"); g.Why = Json.Str(o, "why"); g.Note = Json.Str(o, "note"); g.Must = Json.Yes(o, "must"); g.After = Json.Str(o, "after"); return g; }
        public Out Write() { return new Out().Put("id", Id).Put("name", Name).Put("gem", Gem).Put("level", Level).Put("until", Until).Put("set", Set).Put("supports", Supports).Put("why", Why).Put("note", Note).Put("must", Must).Put("after", After); }
    }

    /// <summary>Which keys to press between two levels.</summary>
    sealed class Play
    {
        public int From = 1, To = 100; public List<string> Do = new List<string>(); public string Boss = "", After = "";      // After: id of the step these keys need: until then the ones before stay
        public static Play Read(object o) { Play p = new Play(); p.From = Json.Int(o, "from"); p.To = Json.Int(o, "to"); p.Do = Json.Strings(o, "do"); p.Boss = Json.Str(o, "boss"); p.After = Json.Str(o, "after"); return p; }
        public Out Write() { return new Out().Put("from", From).Put("to", To).Put("do", Do).Put("boss", Boss).Put("after", After); }
    }

    /// <summary>What the character sheet should show from a level on. Names: Stats.All. Only what is listed is checked.</summary>
    sealed class Target
    {
        public int Level = 1; public Dictionary<string, double> Min = new Dictionary<string, double>(); public string Why = "";
        public static Target From(object o) { Target t = new Target(); t.Level = Math.Max(1, Json.Int(o, "level")); t.Why = Json.Str(o, "why"); foreach (KeyValuePair<string, object> p in Json.Map(o, "min")) if (p.Value is double) t.Min[p.Key] = (double)p.Value; return t; }
        public Out Write() { Out m = new Out(); foreach (KeyValuePair<string, double> p in Min) m[p.Key] = p.Value; return new Out().Put("level", Level).Put("why", Why).Put("min", m); }
    }

    /// <summary>The big change of the whole tree, and what must be ready before it.</summary>
    sealed class Respec
    {
        public int Level; public string Do = "", Why = ""; public int PointsOut, PointsStay; public List<Need> Needs = new List<Need>(); public List<string> How = new List<string>();
        public static Respec From(object o) { Respec r = new Respec(); r.Level = Json.Int(o, "level"); r.Do = Json.Str(o, "do"); r.Why = Json.Str(o, "why"); r.PointsOut = Json.Int(o, "pointsOut"); r.PointsStay = Json.Int(o, "pointsStay"); r.How = Json.Strings(o, "how"); foreach (object n in Json.List(o, "needs")) r.Needs.Add(Need.Read(n)); return r; }
        public Out Write() { List<object> n = new List<object>(); foreach (Need x in Needs) n.Add(x.Write()); return new Out().Put("level", Level).Put("do", Do).Put("why", Why).Put("pointsOut", PointsOut).Put("pointsStay", PointsStay).Put("how", How).Put("needs", n); }
    }
    sealed class Need
    {
        public string Id = "", Do = "", Why = "", Price = "", Step = ""; public int From;      // Step: id of the step that settles it, if there is one. From: level from which to remind
        public static Need Read(object o) { Need n = new Need(); n.Id = Json.Str(o, "id"); n.Do = Json.Str(o, "do"); n.Why = Json.Str(o, "why"); n.Price = Json.Str(o, "price"); n.Step = Json.Str(o, "step"); n.From = Json.Int(o, "from"); return n; }
        public Out Write() { return new Out().Put("id", Id).Put("do", Do).Put("why", Why).Put("price", Price).Put("step", Step).Put("from", From); }
    }

    /// <summary>A loot filter that fits the build. From: level from which on. Link: the page where he follows it. By: who made it. Note: one short sentence.</summary>
    sealed class FilterTip
    {
        public string Name = "", By = "", Link = "", Note = ""; public int From = 1;
        public static FilterTip Read(object o) { FilterTip f = new FilterTip(); f.Name = Json.Str(o, "name"); f.By = Json.Str(o, "by"); f.Link = Json.Str(o, "link"); f.Note = Json.Str(o, "note"); f.From = Math.Max(1, Json.Int(o, "from")); return f; }
        public Out Write() { return new Out().Put("name", Name).Put("by", By).Put("link", Link).Put("note", Note).Put("from", From); }
    }

    /// <summary>A whole build. The two from the guide are inside the program, others are made from a Path of Building code or a .build file.</summary>
    sealed class Build
    {
        public const int Format = 1;
        public string Id = "", Name = "", Line = "", Class = "", Ascendancy = "", Patch = "", Prices = "", Source = "", SourceUrl = "";      // Class "Huntress", Ascendancy the game's id "Huntress3"
        public bool Own;                               // written in this program's own format, by hand: it counts like the ones inside, also when it was loaded from a file
        public bool BuiltIn, Guessed;                  // Guessed: the levels were worked out by the program, not written by a person
        public List<Play> Plays = new List<Play>(); public List<Take> Points = new List<Take>(); public List<Wear> Gear = new List<Wear>(); public List<GemPlan> Gems = new List<GemPlan>(); public List<Step> Steps = new List<Step>(); public List<Target> Targets = new List<Target>(); public Respec Respec; public List<string> Notes = new List<string>(); public List<FilterTip> Filters = new List<FilterTip>();

        public static Build Read(string json)
        {
            object o = Json.Parse(json); if (Json.Int(o, "format") != Format) throw new FormatException("This file isn't a build this program knows."); Build b = new Build();
            b.Id = Json.Str(o, "id"); b.Name = Json.Str(o, "name"); b.Line = Json.Str(o, "line"); b.Class = Json.Str(o, "class"); b.Ascendancy = Json.Str(o, "ascendancy"); b.Patch = Json.Str(o, "patch"); b.Prices = Json.Str(o, "prices"); b.Source = Json.Str(o, "source"); b.SourceUrl = Json.Str(o, "sourceUrl"); b.Guessed = Json.Yes(o, "guessed"); b.Own = Json.Yes(o, "own"); b.Notes = Json.Strings(o, "notes");
            foreach (object x in Json.List(o, "play")) b.Plays.Add(Play.Read(x)); foreach (object x in Json.List(o, "points")) b.Points.Add(Take.From(x)); foreach (object x in Json.List(o, "gear")) b.Gear.Add(Wear.From(x)); foreach (object x in Json.List(o, "gems")) b.Gems.Add(GemPlan.From(x)); foreach (object x in Json.List(o, "steps")) b.Steps.Add(Step.From(x)); foreach (object x in Json.List(o, "targets")) b.Targets.Add(Target.From(x)); foreach (object x in Json.List(o, "filters")) b.Filters.Add(FilterTip.Read(x));
            if (Json.Has(o, "respec")) b.Respec = Respec.From(Json.Map(o, "respec")); return b;
        }
        public string Write()
        {
            List<object> play = new List<object>(), points = new List<object>(), gear = new List<object>(), gems = new List<object>(), steps = new List<object>(), targets = new List<object>();
            foreach (Play x in Plays) play.Add(x.Write()); foreach (Take x in Points) points.Add(x.Write()); foreach (Wear x in Gear) gear.Add(x.Write()); foreach (GemPlan x in Gems) gems.Add(x.Write()); foreach (Step x in Steps) steps.Add(x.Write()); foreach (Target x in Targets) targets.Add(x.Write()); List<object> filters = new List<object>(); foreach (FilterTip x in Filters) filters.Add(x.Write());
            return Json.Write(new Out().Put("format", Format).Put("id", Id).Put("name", Name).Put("line", Line).Put("class", Class).Put("ascendancy", Ascendancy).Put("patch", Patch).Put("prices", Prices).Put("source", Source).Put("sourceUrl", SourceUrl).Put("guessed", Guessed).Put("own", Own).Put("notes", Notes).Put("play", play).Put("points", points).Put("gear", gear).Put("gems", gems).Put("steps", steps).Put("targets", targets).Put("respec", Respec == null ? null : Respec.Write()).Put("filters", filters));
        }
    }

    /// <summary>The names of the gear slots, in the order they are shown, and how Path of Building and .build files call them.</summary>
    static class Slots
    {
        public static readonly string[] All = { "Weapon", "Offhand", "Weapon set 2", "Offhand set 2", "Helmet", "Chest", "Gloves", "Boots", "Belt", "Amulet", "Ring 1", "Ring 2", "Ring 3", "Charm 1", "Charm 2", "Charm 3", "Life flask", "Mana flask", "Coin 1", "Coin 2", "Jewel 1", "Jewel 2", "Jewel 3", "Jewel 4", "Jewel 5", "Jewel 6" };
        public static readonly string[] Pob = { "Weapon 1", "Weapon 2", "Weapon 1 Swap", "Weapon 2 Swap", "Helmet", "Body Armour", "Gloves", "Boots", "Belt", "Amulet", "Ring 1", "Ring 2", "Ring 3", "Charm 1", "Charm 2", "Charm 3", "Flask 1", "Flask 2", "Prospero's Coin 1", "Prospero's Coin 2" };
        public static readonly string[] Game = { "Weapon1", "Offhand1", "Weapon2", "Offhand2", "Helm1", "BodyArmour1", "Gloves1", "Boots1", "Belt1", "Amulet1", "Ring1", "Ring2", "Ring3", "Charm1", "Charm2", "Charm3", "Flask1", "Flask2" };
        public static string FromPob(string s) { int i = Array.IndexOf(Pob, s); return i < 0 ? "" : All[i]; }
        public static string FromGame(string s) { int i = Array.IndexOf(Game, s); return i < 0 ? "" : All[i]; }
        public static string ToGame(string slot) { int i = Array.IndexOf(All, slot); return i < 0 || i >= Game.Length ? "" : Game[i]; }
    }

    /// <summary>The names of the numbers on the character sheet, used in Target.Min and Character.Stats.</summary>
    static class Sheet
    {
        public static readonly string[] All = { "fire", "cold", "lightning", "chaos", "str", "dex", "int", "life", "mana", "shield", "armour", "evasion", "spirit", "speed", "gold" };
        public static string Name(string key)
        {
            switch (key) { case "fire": return "Fire resistance"; case "cold": return "Cold resistance"; case "lightning": return "Lightning resistance"; case "chaos": return "Chaos resistance"; case "str": return "Strength"; case "dex": return "Dexterity"; case "int": return "Intelligence"; case "life": return "Life"; case "mana": return "Mana"; case "shield": return "Energy shield"; case "armour": return "Armour"; case "evasion": return "Evasion"; case "spirit": return "Spirit"; case "speed": return "Movement speed"; case "gold": return "Gold"; } return key;
        }
        public static bool Percent(string key) { return key == "fire" || key == "cold" || key == "lightning" || key == "chaos" || key == "speed"; }
    }

    // ---- what is known about the player -------------------------------------------------------------------------------

    /// <summary>A number with its age and where it came from. Nothing is shown without the two.</summary>
    sealed class Known
    {
        public double Value; public DateTime At; public string From = "";      // From: one of Sources
        public Known() { } public Known(double v, DateTime at, string from) { Value = v; At = at; From = from; }
        public static Known Read(object o) { return new Known(Json.Num(o, "value"), Json.Time(o, "at"), Json.Str(o, "from")); }
        public Out Write() { Out w = new Out(); w["value"] = Value; return w.Put("at", At).Put("from", From); }
    }
    static class Sources { public const string Log = "log", Pob = "Path of Building", You = "you", Copy = "Ctrl+C", Screen = "screen"; }

    /// <summary>An item the player wears, as the game or Path of Building wrote it.</summary>
    sealed class Worn
    {
        public string Slot = "", Text = "", From = ""; public DateTime At;     // Text: what ItemText.Parse reads
        public static Worn Read(object o) { Worn w = new Worn(); w.Slot = Json.Str(o, "slot"); w.Text = Json.Str(o, "text"); w.From = Json.Str(o, "from"); w.At = Json.Time(o, "at"); return w; }
        public Out Write() { return new Out().Put("slot", Slot).Put("text", Text).Put("from", From).Put("at", At); }
    }
    /// <summary>A skill the player has, with its supports.</summary>
    sealed class GemHave
    {
        public string Name = "", From = ""; public int Level, Quality, Set; public List<string> Supports = new List<string>(); public DateTime At;      // Set: 1 or 2 when it only works in that weapon set, 3 for both, 0 not known. Supports: in the order of their sockets, "?" for one that couldn't be named
        public int Sockets, Free; public bool Whole;    // Sockets: places for supports that are open, Free: those that are empty. Whole: supports and sockets were really looked at, so what isn't in the lists isn't there
        public static GemHave Read(object o) { GemHave g = new GemHave(); g.Name = Json.Str(o, "name"); g.Level = Json.Int(o, "level"); g.Quality = Json.Int(o, "quality"); g.Set = Json.Int(o, "set"); g.Supports = Json.Strings(o, "supports"); g.From = Json.Str(o, "from"); g.At = Json.Time(o, "at"); g.Sockets = Json.Int(o, "sockets"); g.Free = Json.Int(o, "free"); g.Whole = Json.Yes(o, "read"); return g; }
        public Out Write() { return new Out().Put("name", Name).Put("level", Level).Put("quality", Quality).Put("set", Set).Put("supports", Supports).Put("from", From).Put("at", At).Put("sockets", Sockets).Put("free", Free).Put("read", Whole); }
    }
    /// <summary>Done or skipped, when, and how the program knows.</summary>
    sealed class Mark
    {
        public bool Skipped; public DateTime At; public string From = "";
        public Mark() { } public Mark(bool skipped, DateTime at, string from) { Skipped = skipped; At = at; From = from; }
        public static Mark Read(object o) { return new Mark(Json.Yes(o, "skipped"), Json.Time(o, "at"), Json.Str(o, "from")); }
        public Out Write() { return new Out().Put("skipped", Skipped).Put("at", At).Put("from", From); }
    }

    /// <summary>
    /// Something in the bag that the program knows by its picture. Id: the end of the game's path, "Gallows/Act1/CroneDrop" for the Head of the Winter Wolf, or "uncut skill", "uncut support", "uncut spirit".
    /// Several things can share one picture (every Book of Specialisation looks the same). Then Id is the picture ("Skillbooks/BileSoakedTome"), Name has all names with "|" between them, and Look.Items(Id) tells which items it can be: the act decides.
    /// At: when a picture last showed it, set by the guide. Level: of an uncut gem, 0 when it couldn't be read. Count: always 1, each cell with an uncut gem is a thing of its own. X, Y: the cell of its upper left corner, 0 to 11 and 0 to 4.
    /// </summary>
    sealed class BagThing { public string Id = "", Name = ""; public int Level, Count, X, Y; public DateTime At; public static BagThing Read(object o) { BagThing b = new BagThing(); b.Id = Json.Str(o, "id"); b.Name = Json.Str(o, "name"); b.Level = Json.Int(o, "level"); b.Count = Json.Int(o, "count"); b.At = Json.Time(o, "at"); return b; } public Out Write() { return new Out().Put("id", Id).Put("name", Name).Put("level", Level).Put("count", Count).Put("at", At); } }

    /// <summary>One character: facts from the log (kept by Roster), progress in the build (kept by Guide), gear, gems and numbers (from Path of Building, Ctrl+C or typed in).</summary>
    sealed class Character
    {
        public string Name = "", Class = "";           // Class as the log writes it: "Huntress", later "Ritualist". Game.BaseClass() gives the first one
        public bool Mine;                              // sure that it is the player's own, not a party member
        // from the log
        public int Level = 1; public DateTime LevelAt; public string Area = ""; public int AreaLevel; public long Seed; public DateTime AreaAt, Seen;
        public Dictionary<string, DateTime> Points = new Dictionary<string, DateTime>();    // passive points taken right now, by the log's name, with the time
        public Dictionary<string, DateTime> Refunds = new Dictionary<string, DateTime>();   // points given back, with the time of the line. Taking the point again removes it here
        public int QuestPoints, SetPoints;             // "You have received N Passive Skill Points" / "N Weapon Set Passive Skill Points", added up
        public DateTime PointsAt; public string PointsFrom = ""; public bool PointsWhole;    // PointsWhole: the list is complete (seen since level 1, or imported), not just the part the log still shows
        // progress in the build
        public string Build = ""; public Dictionary<string, Mark> Marks = new Dictionary<string, Mark>(); public List<string> Shown = new List<string>(); public int ToldLevel; public bool Agreed;   // Shown: ids of pop-ups that were on screen. ToldLevel: pop-ups are done up to this level. Agreed: the player said the catch-up is right
        // from elsewhere
        public Dictionary<string, Worn> Gear = new Dictionary<string, Worn>(); public List<GemHave> Gems = new List<GemHave>(); public Dictionary<string, Known> Stats = new Dictionary<string, Known>();
        public Dictionary<string, DateTime> Rewards = new Dictionary<string, DateTime>();      // quest rewards seen in an import, by the game's name ("QuestFlagRewardPassiveCroneDropUsed"). See Rewards.Proves
        public string PobFile = ""; public DateTime PobAt;
        // from the pictures: when each window was last read, what lies in the bag, and points to spend as the game's tree says
        public List<BagThing> Bag = new List<BagThing>(); public DateTime BagAt, WornAt, SkillsAt, TreeAt; public int TreePoints = -1; public List<string> Empty = new List<string>(); public Dictionary<string, string> Bases = new Dictionary<string, string>();      // Empty and Bases as in Seen: slots with nothing in them, and slots with a thing that is no unique
        public Dictionary<string, DateTime> LookedAt = new Dictionary<string, DateTime>(); public List<Worn> Off = new List<Worn>();     // LookedAt: slot -> when a picture last showed it clearly. One picture can show only some of them, a tooltip covers the rest. Off: what he took off, newest first, so that its numbers come back with it

        // the passive tree as pictures have shown it, by the log's names: see TreeCheck
        public Dictionary<string, string> Picks = new Dictionary<string, string>(); public Dictionary<string, int> Sets = new Dictionary<string, int>(); public string SetUsed = ""; public int Strange; public DateTime TreeFull;      // Picks: the attribute of an attribute point, "Strength". Sets: 1 or 2 for a point that counts for one weapon set only. SetUsed: "8/6", spent in each set as the game counts them. TreeFull: when the points themselves were last read
        public Dictionary<string, DateTime> TreeYes = new Dictionary<string, DateTime>(), TreeNo = new Dictionary<string, DateTime>(), TreeGone = new Dictionary<string, DateTime>(), TreeMaybe = new Dictionary<string, DateTime>();      // seen as taken, seen as not taken (only next to taken ones), and known as taken but one picture shows it empty

        /// <summary>A note in Shown: a picture didn't fit him, and nobody knows yet who is played. Behind it: when that was. Roster sets it and takes it away, the guide asks him.</summary>
        public const string Odd = "who:";

        public static Character Read(string json)
        {
            object o = Json.Parse(json); Character c = new Character(); c.Name = Json.Str(o, "name"); c.Class = Json.Str(o, "class"); c.Mine = Json.Yes(o, "mine"); c.Level = Math.Max(1, Json.Int(o, "level")); c.LevelAt = Json.Time(o, "levelAt"); c.Area = Json.Str(o, "area"); c.AreaLevel = Json.Int(o, "areaLevel"); long seed; if (long.TryParse(Json.Str(o, "seed"), out seed)) c.Seed = seed; c.AreaAt = Json.Time(o, "areaAt"); c.Seen = Json.Time(o, "seen");
            foreach (KeyValuePair<string, object> p in Json.Map(o, "points")) c.Points[p.Key] = Json.Time(Json.Map(o, "points"), p.Key); foreach (KeyValuePair<string, object> p in Json.Map(o, "refunds")) c.Refunds[p.Key] = Json.Time(Json.Map(o, "refunds"), p.Key); c.QuestPoints = Json.Int(o, "questPoints"); c.SetPoints = Json.Int(o, "setPoints"); c.PointsAt = Json.Time(o, "pointsAt"); c.PointsFrom = Json.Str(o, "pointsFrom"); c.PointsWhole = Json.Yes(o, "pointsWhole");
            c.Build = Json.Str(o, "build"); foreach (KeyValuePair<string, object> p in Json.Map(o, "marks")) c.Marks[p.Key] = Mark.Read(p.Value); c.Shown = Json.Strings(o, "shown"); c.ToldLevel = Json.Int(o, "toldLevel"); c.Agreed = Json.Yes(o, "agreed");
            foreach (object x in Json.List(o, "gear")) { Worn w = Worn.Read(x); if (w.Slot.Length > 0) c.Gear[w.Slot] = w; } foreach (object x in Json.List(o, "gems")) c.Gems.Add(GemHave.Read(x)); foreach (KeyValuePair<string, object> p in Json.Map(o, "stats")) c.Stats[p.Key] = Known.Read(p.Value); foreach (KeyValuePair<string, object> p in Json.Map(o, "rewards")) c.Rewards[p.Key] = Json.Time(Json.Map(o, "rewards"), p.Key); c.PobFile = Json.Str(o, "pobFile"); c.PobAt = Json.Time(o, "pobAt");
            foreach (object x in Json.List(o, "bag")) c.Bag.Add(BagThing.Read(x)); c.BagAt = Json.Time(o, "bagAt"); c.WornAt = Json.Time(o, "wornAt"); c.SkillsAt = Json.Time(o, "skillsAt"); c.TreeAt = Json.Time(o, "treeAt"); if (c.TreeAt != DateTime.MinValue) c.TreePoints = Json.Int(o, "treePoints"); foreach (KeyValuePair<string, object> p in Json.Map(o, "lookedAt")) c.LookedAt[p.Key] = Json.Time(Json.Map(o, "lookedAt"), p.Key); foreach (object x in Json.List(o, "off")) c.Off.Add(Worn.Read(x)); c.Empty = Json.Strings(o, "empty"); foreach (KeyValuePair<string, object> p in Json.Map(o, "bases")) c.Bases[p.Key] = p.Value as string ?? "";
            foreach (KeyValuePair<string, object> p in Json.Map(o, "picks")) c.Picks[p.Key] = p.Value as string ?? ""; foreach (KeyValuePair<string, object> p in Json.Map(o, "sets")) c.Sets[p.Key] = Json.Int(Json.Map(o, "sets"), p.Key); c.SetUsed = Json.Str(o, "setUsed"); c.TreeFull = Json.Time(o, "treeFull"); foreach (KeyValuePair<string, object> p in Json.Map(o, "treeYes")) c.TreeYes[p.Key] = Json.Time(Json.Map(o, "treeYes"), p.Key); foreach (KeyValuePair<string, object> p in Json.Map(o, "treeNo")) c.TreeNo[p.Key] = Json.Time(Json.Map(o, "treeNo"), p.Key); foreach (KeyValuePair<string, object> p in Json.Map(o, "treeGone")) c.TreeGone[p.Key] = Json.Time(Json.Map(o, "treeGone"), p.Key); return c;
        }
        public string Write()
        {
            Out pts = new Out(), back = new Out(), rewards = new Out(), marks = new Out(), stats = new Out(); foreach (KeyValuePair<string, DateTime> p in Points) pts[p.Key] = Json.Time(p.Value); foreach (KeyValuePair<string, DateTime> p in Refunds) back[p.Key] = Json.Time(p.Value); foreach (KeyValuePair<string, DateTime> p in Rewards) rewards[p.Key] = Json.Time(p.Value); foreach (KeyValuePair<string, Mark> p in Marks) marks[p.Key] = p.Value.Write(); foreach (KeyValuePair<string, Known> p in Stats) stats[p.Key] = p.Value.Write();
            Out picks = new Out(), sets = new Out(), yes = new Out(), no = new Out(), gone = new Out(); foreach (KeyValuePair<string, string> p in Picks) picks[p.Key] = p.Value; foreach (KeyValuePair<string, int> p in Sets) sets[p.Key] = (double)p.Value; foreach (KeyValuePair<string, DateTime> p in TreeYes) yes[p.Key] = Json.Time(p.Value); foreach (KeyValuePair<string, DateTime> p in TreeNo) no[p.Key] = Json.Time(p.Value); foreach (KeyValuePair<string, DateTime> p in TreeGone) gone[p.Key] = Json.Time(p.Value);
            List<object> gear = new List<object>(), gems = new List<object>(); foreach (Worn w in Gear.Values) gear.Add(w.Write()); foreach (GemHave g in Gems) gems.Add(g.Write()); List<object> bag = new List<object>(), off = new List<object>(); foreach (Worn w in Off) off.Add(w.Write()); foreach (BagThing b in Bag) bag.Add(b.Write()); Out bases = new Out(), looked = new Out(); foreach (KeyValuePair<string, string> p in Bases) bases[p.Key] = p.Value; foreach (KeyValuePair<string, DateTime> p in LookedAt) looked[p.Key] = Json.Time(p.Value);
            return Json.Write(new Out().Put("name", Name).Put("class", Class).Put("mine", Mine).Put("level", Level).Put("levelAt", LevelAt).Put("area", Area).Put("areaLevel", AreaLevel).Put("seed", Seed == 0 ? "" : Seed.ToString(System.Globalization.CultureInfo.InvariantCulture)).Put("areaAt", AreaAt).Put("seen", Seen).Put("points", pts).Put("refunds", back).Put("questPoints", QuestPoints).Put("setPoints", SetPoints).Put("pointsAt", PointsAt).Put("pointsFrom", PointsFrom).Put("pointsWhole", PointsWhole)
                .Put("build", Build).Put("marks", marks).Put("shown", Shown).Put("toldLevel", ToldLevel).Put("agreed", Agreed).Put("gear", gear).Put("gems", gems).Put("stats", stats).Put("rewards", rewards).Put("pobFile", PobFile).Put("pobAt", PobAt).Put("bag", bag).Put("bagAt", BagAt).Put("wornAt", WornAt).Put("skillsAt", SkillsAt).Put("treeAt", TreeAt).Put("treePoints", TreePoints).Put("lookedAt", looked).Put("off", off).Put("empty", Empty).Put("bases", bases).Put("picks", picks).Put("sets", sets).Put("setUsed", SetUsed).Put("treeFull", TreeFull).Put("treeYes", yes).Put("treeNo", no).Put("treeGone", gone));
        }
    }

    // ---- what happens -------------------------------------------------------------------------------------------------

    enum What { Open, Login, Level, Area, Take, Refund, RefundAll, Points, Joined, Left, Slain, AreaName, Planner, Talk }
    /// <summary>One line of the game's log that matters. Everything else, chat included, is skipped and never kept.</summary>
    sealed class LogLine
    {
        public What What; public DateTime At; public string Name = "", Class = "";    // Name: a character (Level, Slain, Joined, Left), a passive (Take, Refund) or an area (AreaName)
        public int Level, Count; public long Seed, End; public string Id = ""; public bool WeaponSet;      // Level: of the character or the area. Id: of the passive or the area, for Planner the path of the .build file the game has just loaded, for Talk the game's name of the sentence an NPC or boss has said ("UnaLuteQuestEnd", Name: who said it). Seed: of the area, the same place has the same one again. Count, WeaponSet: for Points. End: place in the log file right after this line (bytes)
    }

    enum Tone { Step, Warning, Good, Bad, Info }
    /// <summary>What comes up on the screen by itself. Shown one at a time, each Id only once per character.</summary>
    sealed class Popup
    {
        public string Id = "", Title = ""; public Tone Tone; public List<PopLine> Lines = new List<PopLine>(); public int More;      // More: "and 3 more in the overlay"
        public double Seconds;                         // 0: as long as the settings say
        public bool Now;                               // answer to something the player just did (Ctrl+C): shown at once, also outside of towns
    }
    sealed class PopLine { public string Text = "", Why = ""; public Kind Kind; public Step Step; public PopLine() { } public PopLine(Kind kind, string text, string why, Step step) { Kind = kind; Text = text; Why = why; Step = step; } }

    /// <summary>Something he should know now. Level 2: act now. Level 1: soon. Level 0: a tip, nothing is wrong. Tab and Slot: the page that shows more ("Gems", "Gear", "Tree"). Ask: only he can say that it is done, so it gets a button for its step.</summary>
    sealed class Warning { public string Id = "", Text = "", Why = "", Tab = "", Slot = ""; public int Level = 1; public Step Step; public DateTime At; public string From = ""; public bool Ask; }     // At and From: age and source of what is behind it, if there is something
}
