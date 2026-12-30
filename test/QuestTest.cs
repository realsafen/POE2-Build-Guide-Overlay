using System;
using System.Collections.Generic;
using System.IO;

namespace BuildGuide
{
    /// <summary>The quest items and area notes as the program reads them, and what a picture of the bag does to a character. tools/make-quests.py has checked the table itself against the game's own files.</summary>
    static class QuestTest
    {
        static int bad, good;
        static void Say(string s) { bad++; Console.WriteLine("  WRONG " + s); }
        static void Is(string what, object got, object want) { if (Equals(got, want)) good++; else Say(what + ": \"" + got + "\", should be \"" + want + "\""); }
        static BagThing T(string id, string name, int level) { BagThing b = new BagThing(); b.Id = id; b.Name = name; b.Level = level; b.Count = 1; return b; }
        static BagThing T(string id) { return T(id, "", 0); }
        static Seen Bag(bool whole, params BagThing[] things) { Seen s = new Seen(); s.Window = "inventory"; s.BagSeen = whole; s.Bag.AddRange(things); return s; }
        static string News(Character me, Seen s, DateTime at) { return string.Join("; ", Quests.Merge(me, s, at).ToArray()); }
        static Character Me(string area) { Character c = new Character(); c.Name = "Test"; c.Area = area; c.Level = 10; return c; }
        const string Wolf = "Gallows/Act1/CroneDrop", Book = "Skillbooks/BileSoakedTome", Books = "Book of Specialisation|Mist-shrouded Tome";

        static int Main()
        {
            Table(); Builds(); Pictures(); Bags(); Now(); Notes(); Speed(); Console.WriteLine(bad == 0 ? "OK, " + good + " checks" : bad + " wrong"); return bad == 0 ? 0 : 1;
        }
        static bool Plain(string s) { foreach (char c in s) if (c == '\'' || c == '"' || c > 126 && c != '’') return false; return !s.EndsWith(".") && s == s.Trim(); }
        static void Table()
        {
            HashSet<string> ids = new HashSet<string>(); int use = 0; if (Quests.All.Count < 70) Say("only " + Quests.All.Count + " items");
            foreach (QuestItem q in Quests.All)
            {
                if (!ids.Add(q.Id)) Say("twice " + q.Id); foreach (string i in q.Ids) if (!ids.Add(i) || Quests.Item(i) != q) Say("twice " + i); if (q.Text.Length > 0 && Quests.Item(q.Id) != q) Say(q.Id + " can't be found"); if (q.Name.Length == 0) Say(q.Id + " has no name");
                if (q.Text.Length == 0 && q.Of.Length == 0) Say(q.Id + " says nothing"); if (q.Text.Length > 45 || q.Why.Length > 55 || q.Part.Length > 45 || q.PartWhy.Length > 55) Say(q.Id + " is too long"); if (!Plain(q.Text) || !Plain(q.Why) || !Plain(q.Part) || !Plain(q.PartWhy)) Say(q.Id + ": signs in " + q.Text + " / " + q.Why);
                foreach (string a in q.Areas) if (Game.AreaOf(a) == null) Say(q.Id + ": no area " + a); foreach (string a in q.From) if (Game.AreaOf(a) == null) Say(q.Id + ": no area " + a); if (q.Text.Length > 0 && Array.IndexOf(new string[] { "use", "give", "place", "keep" }, q.Do) < 0) Say(q.Id + ": " + q.Do);
                if (q.Do == "use") { use++; if (!q.Text.StartsWith("Right-click")) Say(q.Id + ": " + q.Text); } if (q.Do == "give" && (q.Who.Length == 0 || q.Areas.Length == 0 || q.Text.IndexOf(q.Who, StringComparison.Ordinal) < 0)) Say(q.Id + " goes to whom, where?");
            }
            HashSet<string> notes = new HashSet<string>(); int n = 0; foreach (string area in Areas())
            {
                List<AreaNote> l = Quests.In(area); int many = l.Count; foreach (AreaNote a in l) if (a.After.Length > 0 && l.Exists(delegate(AreaNote o) { return string.Join(" ", o.Past) == string.Join(" ", a.After); })) many--; if (many > 3) Say(area + ": " + many + " notes"); HashSet<string> said = new HashSet<string>(); int last = 0;
                foreach (AreaNote a in l)
                {
                    n++; if (!notes.Add(a.Id)) Say("twice " + a.Id); if (!said.Add(a.Text)) Say(area + " says twice: " + a.Text); if (a.Area != area) Say(a.Id + " stands in " + area); if (a.Text.Length > 45 || a.Why.Length > 55 || a.Text.Length == 0) Say(a.Id + " is too long or empty"); if (!Plain(a.Text) || !Plain(a.Why)) Say(a.Id + ": signs in " + a.Text + " / " + a.Why);
                    int k = Array.IndexOf(new string[] { "bonus", "item", "way", "extra" }, a.Kind); if (k < 0) Say(a.Id + ": " + a.Kind); if (k < last) Say(area + ": the useful things don't come first"); last = k; if (a.Item.Length > 0) foreach (string t in a.Item.Split(' ')) if (Quests.Item(t) == null) Say(a.Id + ": no item " + t); foreach (string p in a.Past) if (Game.AreaOf(p) == null) Say(a.Id + ": no area " + p);
                }
            }
            if (n < 100) Say("only " + n + " notes"); Console.WriteLine("{0} orders, {1} of them a right-click, {2} notes", Quests.All.Count, use, n);
        }
        static IEnumerable<string> Areas() { foreach (object x in Json.List(Json.Parse(Game.Text("areas")))) yield return (string)Json.List(x)[0]; }
        /// <summary>Every permanent bonus of every build has a note where it happens, and what the guide needs has its step.</summary>
        static void Builds()
        {
            foreach (Build b in Game.Builds()) { int quests = 0; foreach (Step s in b.Steps) { if (s.Kind != Kind.Quest || s.Area.Length == 0) continue; quests++; bool told = false; foreach (string a in s.Area.Split(' ')) told |= Quests.In(a).Exists(delegate(AreaNote n) { return n.Step == s.Id; }); if (!told) Say(b.Name + ": no note for " + s.Id + " " + s.Do); } Is(b.Name + ": quests", quests, 26); }
            foreach (string p in new string[] { "Act1/CroneDrop q0", "Act1/SpiritDraught1 q2", "Act1/ManorGargoyleDrop q4", "Act3/SoulCoreConsumable q12", "Act2/SpiritDraught2 q14", "Act5/WaterWheelVial q22", "Act3/SpiritDraught3 q24", "Act1/CrowbellSkillBook q1", "Act1/UnaSkillBook q3", "Act6/BeastKilledSkillBook q27" }) { string[] w = p.Split(' '); QuestItem q = Quests.Item("Gallows/" + w[0]); if (q == null) Say("no " + w[0]); else { Is(w[0], q.Step, w[1]); Is(w[0], q.Do, "use"); } }
            Is("for q0", Quests.ForStep("q0").Name, "Head of the Winter Wolf"); Is("for q22", Quests.ForStep("q22").Name, "Mysterious Vial"); if (Quests.ForStep("q9") != null || Quests.ForStep("") != null || Quests.ForStep(null) != null) Say("a shrine has no thing");
        }
        /// <summary>Everything the picture reader can call by name and that belongs to the campaign has an order, or stands in the list of things nobody needs.</summary>
        static void Pictures()
        {
            string[] silent = "Gallows/Act1/AncestralSteel Gallows/Act1/FinnsPotion Gallows/Act2/BurningHeart Gallows/Act2/DjinnFlaskEmpty Gallows/Act2/MaggotHusk RuneSpikes Gallows/Act3/FrostCore1 Gallows/Act4/DigestedSulphitePotion Gallows/Act4/GoblinGiantLipDisk Gallows/Act4/HalfDigestedSulphite Gallows/Act4/ScourgeOfTheSkiesEyes Gallows/Act4/Shovel Gallows/Incursion/AtziriBossVaultKey".Split(' ');
            string list = Environment.GetEnvironmentVariable("BAGIDS"); if (list == null || !File.Exists(list)) { Console.WriteLine("  (no list of the picture reader's ids given)"); return; } int told = 0; List<string> no = new List<string>();
            foreach (string line in File.ReadAllLines(list)) { if (line.StartsWith("#") || line.StartsWith("(")) continue; string id = line.Split('\t')[0]; if (id.StartsWith("uncut")) continue; if (Quests.Item(id) != null) told++; else if (Array.IndexOf(silent, id) >= 0) good++; else no.Add(id); }
            Console.WriteLine("{0} pictures with an order, none for: {1}", told, string.Join(", ", no.ToArray())); foreach (string x in no) if (x.StartsWith("Gallows/Act") || x.StartsWith("Gallows/Int")) Say("nothing to say about " + x);
        }
        static void Bags()
        {
            DateTime t = new DateTime(2026, 12, 29, 16, 0, 0); Character me = Me("G1_2"); BagThing wolf = T(Wolf, "Head of the Winter Wolf", 0), gem2 = T("uncut skill", "Uncut Skill Gem", 2);
            Is("first picture", News(me, Bag(true, wolf, gem2, T("uncut skill", "Uncut Skill Gem", 2)), t), "Head of the Winter Wolf in the bag; 2 x Uncut Skill Gem level 2 in the bag"); Is("things", me.Bag.Count, 3); Is("when", me.BagAt, t);
            Is("the same again", News(me, Bag(true, T(Wolf, "Head of the Winter Wolf", 0), T("uncut skill", "Uncut Skill Gem", 2), T("uncut skill", "Uncut Skill Gem", 2)), t.AddMinutes(1)), ""); Is("still", me.Bag.Count, 3); Is("newer", me.BagAt, t.AddMinutes(1));
            Is("level not read", News(me, Bag(true, T(Wolf), T("uncut skill", "Uncut Skill Gem", 0), T("uncut skill", "Uncut Skill Gem", 2)), t.AddMinutes(2)), ""); Is("the level stays", me.Bag.FindAll(delegate(BagThing b) { return b.Level == 2; }).Count, 2);
            Is("half hidden", News(me, Bag(false, T("uncut spirit", "Uncut Spirit Gem", 4)), t.AddMinutes(3)), "Uncut Spirit Gem level 4 in the bag"); Is("nothing is gone", me.Bag.Count, 4); Is("not newer", me.BagAt, t.AddMinutes(2)); Is("half hidden, nothing seen", News(me, Bag(false), t.AddMinutes(4)), ""); Is("still there", me.Bag.Count, 4);
            Is("used", News(me, Bag(true, T("uncut skill", "Uncut Skill Gem", 2)), t.AddMinutes(5)), "Head of the Winter Wolf is gone; Uncut Skill Gem level 2 is gone; Uncut Spirit Gem level 4 is gone"); Is("left", me.Bag.Count, 1); Is("empty", News(me, Bag(true), t.AddMinutes(6)), "Uncut Skill Gem level 2 is gone"); Is("nothing left", me.Bag.Count, 0);
            Is("a book", News(me, Bag(true, T(Book, Books, 0)), t.AddMinutes(7)), "Book of Specialisation in the bag"); Is("unknown thing", News(me, Bag(true, T(Book, Books, 0), T("Something/New", "Old Thing|New Thing", 0)), t.AddMinutes(8)), "Old Thing or New Thing in the bag"); Is("no picture", Quests.Merge(me, null, t).Count + Quests.Merge(null, Bag(true), t).Count, 0);
            me = Me("G3_town"); News(me, Bag(true, T("SnakeLadyPotionRed", "Venom Draught of Stone|Venom Draught of the Lost", 0)), t); Is("a draught, less sure", News(me, Bag(true, T("SnakeLadyPotion", "Venom Draught", 0)), t.AddMinutes(1)), ""); me = Me("G4_town"); News(me, Bag(true, T("Gallows/Act4/MapFragment2", "Ripped Map Piece", 0)), t); Is("a map piece, less sure", News(me, Bag(true, T("TreasureMapFragments", "Map Piece", 0)), t.AddMinutes(1)), ""); Is("the surer one stays", me.Bag[0].Id, "Gallows/Act4/MapFragment2"); Is("another map piece", News(me, Bag(true, T("Gallows/Act4/MapFragment2", "Ripped Map Piece", 0), T("Gallows/Act4/MapFragment1", "Torn Map Piece", 0)), t.AddMinutes(2)), "Torn Map Piece in the bag");
            Character back = Character.Read(me.Write()); Is("kept in the file", back.Bag.Count + back.Bag[0].Id, 2 + me.Bag[0].Id); Is("the file knows when", back.BagAt, me.BagAt);
        }
        static Func<string, bool> Open(params string[] steps) { return delegate(string s) { return Array.IndexOf(steps, s) >= 0; }; }
        static void Now()
        {
            Character me = Me("G1_town"); BagThing book = T(Book, Books, 0); me.Bag.Add(book);
            Is("which book, act 1", Quests.Now(book, me, Open("q3")).Step, "q3"); Is("which book, Crowbell open", Quests.Now(book, me, Open("q1")).Step, "q1"); Is("got right here", Quests.Now(book, me, Open("q1", "q3")).Step, "q3"); me.Area = "G1_11"; Is("got at the Crowbell", Quests.Now(book, me, Open("q1", "q3")).Step, "q1"); Is("none open", Quests.Now(book, me, Open()).Step, ""); Is("the order", Quests.Now(book, me, Open()).Text, "Right-click the Book of Specialisation"); Is("nobody asked", Quests.Now(book, me, null).Do, "use"); me.Area = "G4_town"; Is("the tome of Tujen", Quests.Now(book, me, Open("q19")).Text, "Right-click the Mist-shrouded Tome"); me.Area = "G2_town"; Is("a book of act 5 can't be open in act 2", Quests.Now(book, me, Open("q25")).Step, "");
            BagThing rune = T("Runes/BlankRune", "Blank Rune|Blank Greater Rune", 0); me = Me("G1_13_2"); Is("blank rune, act 1", Quests.Now(rune, me, null).Who, "Renly"); me.Area = "G4_1_1"; Is("blank rune, act 4", Quests.Now(rune, me, null).Who, "Dannig"); me.Area = "HideoutSummit"; me.Shown.Add("been:G4_town"); Is("blank rune, hideout in act 4", Quests.Now(rune, me, null).Who, "Dannig"); me.Shown.Clear(); me.Shown.Add("been:G2_town"); Is("blank rune, hideout in act 2", Quests.Now(rune, me, null).Who, "Renly");
            me = Me("G1_5"); BagThing one = T("Gallows/Act1/RunedArtifact2", "Runed Guard", 0); me.Bag.Add(one); Is("one of three", Quests.Now(one, me, null).Do, "keep"); Is("one of three", Quests.Now(one, me, null).Text, "Keep the runed piece, you need three"); me.Bag.Add(T("Gallows/Act1/RunedArtifact1")); Is("two of three", Quests.Now(one, me, null).Do, "keep"); me.Bag.Add(T("Gallows/Act1/RunedArtifact3")); Is("all three", Quests.Now(one, me, null).Do, "give"); Is("all three", Quests.Now(one, me, null).Who, "Renly"); Is("the table stays", Quests.Item(one.Id).Do, "give"); Is("one notice for all", ReferenceEquals(Quests.Item("Gallows/Act1/RunedArtifact3"), Quests.Item(one.Id)), true);
            BagThing key = T("FaustusLockboxKey", "Seafarer's Key|Outpost Key", 0); me = Me("G5_1"); Is("the key in the harbour", Quests.Now(key, me, null).Text, "Open the chest on the Fair Marylene"); me.Area = "Conquerors_Lighthouse"; Is("the key in a battle", Quests.Now(key, me, null).Text, "Open the treasury with the key"); me.Area = "G5_town"; Is("the key doesn't leave its area", Quests.Now(key, me, null), null); Is("the key as such", Quests.Item(key.Id).Text, "Use the key before you leave this area");
            BagThing barya = T("Sanctum/Barya", "Barya", 0); me.Area = "G2_town"; me.Class = "Huntress"; Is("a Barya, no ascendancy yet", Quests.Now(barya, me, Open()).Step, "trial-1"); me.Class = "Ritualist"; Is("a Barya, trial done", Quests.Now(barya, me, Open()), null); Is("Balbala's Barya", Quests.Now(T("Sanctum/SanctumKeyQuest"), me, Open()).Do, "place");
            Is("the vial by its picture", Quests.Item("DjinnFlaskFull").Step, "q22"); Is("an idol by its picture", Quests.Item("GoldIdol02").Who, "Oswald"); Is("a draught of unknown kind", Quests.Item("SnakeLadyPotion").Do, "use"); Is("a tattoo by its picture", Quests.Item("Tattoos/TattooInt01").Step, "q21"); Is("a map piece of unknown kind", Quests.Item("TreasureMapFragments").Who, "Dannig"); Is("nothing", Quests.Item("Gallows/Act2/MaggotHusk"), null); Is("nothing", Quests.Item(null), null); Is("nothing", Quests.Now(T("uncut skill"), me, null), null);
            BagThing spikes = T("Gallows/Act1/Spikes"); me = Me("G1_town"); Is("where", Quests.Now(spikes, me, null).Why, "At the Tree of Souls in the Grelwood"); me.Shown.Add("been:G1_7"); Is("used by now", Quests.Now(spikes, me, null), null); BagThing tools = T("Gallows/Act1/CraftingBenchTools"); Is("in the town", Quests.Now(tools, me, null).Why, "He opens the salvage bench"); me.Area = "G1_13_2"; Is("elsewhere", Quests.Now(tools, me, null).Why, "In Clearfell Encampment. He opens the salvage bench");
            BagThing core = T("Gallows/Act3/VaalKeyGem3", "Small Soul Core", 0); me = Me("G3_6_1"); Is("a core in its place", Quests.Now(core, me, null).Do, "place"); me.Area = "G3_town"; Is("a core can't be here", Quests.Now(core, me, null), null);
            Is("a name", Quests.NameOf(T("Gallows/Act1/RunedArtifact3", "Runed Skull Cap", 0)), "Runed Skull Cap"); Is("a name without the reader's", Quests.NameOf(T("Gallows/Act1/RunedArtifact3")), "Runed Skull Cap"); Is("a name with an apostrophe", Quests.NameOf(T("Gallows/Act1/Lute", "Una's Lute", 0)), "Una’s Lute");
        }
        static void Notes()
        {
            Is("Clearfell", Quests.In("G1_2").Count, 3); Is("first the bonus", Quests.In("G1_2")[0].Step, "q0"); Is("no such area", Quests.In("nowhere").Count + Quests.In(null).Count, 0); Quests.In("G1_2").Clear(); Is("a copy of its own", Quests.In("G1_2").Count, 3);
            Character old = Me("G1_4"); Predicate<AreaNote> seen = delegate(AreaNote n) { return !Quests.Behind(n, old); }; Func<string> list = delegate { return string.Join(" ", Quests.In(old.Area).FindAll(seen).ConvertAll(delegate(AreaNote n) { return n.Id.Substring(n.Id.IndexOf(':') + 1); }).ToArray()); };
            Is("Grelwood at first", list(), "tree hut bramble"); old.Shown.Add("been:G1_5"); Is("Grelwood after the Red Vale", list(), "spikes hut bramble"); old.Bag.Add(T("Gallows/Act1/Spikes")); Is("the bag says it", list(), "hut bramble"); old.Bag.Clear(); old.Shown.Add("been:G1_7"); Is("Grelwood later", list(), "hut bramble"); old.Shown.Clear(); old.Area = "G1_5"; old.Shown.Add("had:Gallows/Act1/RunedArtifact1"); old.Shown.Add("had:Gallows/Act1/RunedArtifact3"); Is("two of three", list(), "obelisks"); old.Shown.Add("had:Gallows/Act1/RunedArtifact2"); Is("all three", list(), "");
            old.Shown.Clear(); old.Area = "G1_9"; old.Bag.Add(T("Gallows/Act1/GraveyardKey2")); Is("the other key piece", list(), "asinia trove"); old.Bag.Add(T("Gallows/Act1/GraveyardKey1")); Is("both", list(), "trove"); old.Area = "G1_7"; Is("the bag tells of the gate", list(), "ruin knight"); old.Area = "G5_3_1"; old.Bag.Clear(); Is("Rafe not met", list(), "nests"); old.Shown.Add("been:G5_12"); Is("Rafe met", list(), "nests rafe");
            old.Shown.Clear(); old.Area = "G5_town"; Is("Thrax not met", list(), "well"); old.Shown.Add("been:G5_6"); Is("back from Thrax, the bag can't show Veronica", list(), "well veronica"); old.Shown.Add("been:G5_3_1"); Is("after the well", list(), "veronica"); old.Shown.Add("had:" + Quests.Now(T(Book, Books, 0), old, Open("q23")).Id); Is("Cedrus' book was there", list(), "");
            Character me = Me("G1_2"); AreaNote wolf = Quests.In("G1_2")[0], burrow = Quests.In("G1_2").Find(delegate(AreaNote n) { return n.Id == "G1_2:burrow"; }); Is("not yet", Quests.Behind(wolf, me), false); me.Bag.Add(T(Wolf)); Is("in the bag", Quests.Behind(wolf, me), true); me.Bag.Clear(); me.Shown.Add("had:" + Wolf); Is("was in the bag", Quests.Behind(wolf, me), true); Is("not there yet", Quests.Behind(burrow, me), false); me.Shown.Add("been:G1_3"); Is("was there", Quests.Behind(burrow, me), true);
        }
        static void Speed() { System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); Character me = Me("G1_2"); me.Bag.Add(T(Book, Books, 0)); for (int i = 0; i < 10000; i++) { Quests.In("G1_2"); Quests.Now(me.Bag[0], me, Open("q1")); } Console.WriteLine("  10000 questions in {0} ms", w.ElapsedMilliseconds); }
    }
}
