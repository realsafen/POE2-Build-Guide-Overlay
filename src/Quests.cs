using System;
using System.Collections.Generic;

namespace BuildGuide
{
    /// <summary>
    /// What to do with a quest item. Id as in BagThing, for a picture that several things share the picture, with a + behind it for things that belong together (the three runed pieces are one QuestItem). Do: "use" (right-click it in the bag), "give" (bring it to Who), "place" (use it at a place) or "keep".
    /// Text: an order in one short line ("Right-click the Head of the Winter Wolf"), Why: the reason with the reward. Step: the build's step for the permanent bonus behind it ("q0"), or "".
    /// Act: 1 to 6. From: areas where he gets it. Areas: where it is used or handed in, empty when that works anywhere. Need: so many of them belong together, before that there is nothing to do.
    /// </summary>
    sealed class QuestItem
    {
        public string Id = "", Name = "", Do = "", Text = "", Why = "", Step = "", Who = ""; public int Act, Need = 1; public string[] Areas = None, From = None;
        internal static readonly string[] None = new string[0]; internal string Part = "", PartWhy = ""; internal string[] Ids = None, Of = None, Past = None; internal bool Local; internal Dictionary<string, string> Names = new Dictionary<string, string>();      // Part, PartWhy: Text and Why as long as some are missing. Ids: other ids that mean the same. Of: the things that share this picture. Past: areas he can only get to when it is used. Local: it can't be taken out of its area
        internal QuestItem As(string way, string text, string why) { QuestItem q = (QuestItem)MemberwiseClone(); q.Do = way; q.Text = text; q.Why = why; return q; }
    }
    /// <summary>One thing not to miss in an area. Kind: "bonus" (for good), "item" (a quest item to pick up), "way" (needed to go on), "extra" (worth it). Item: id of the quest item, it is picked up once that was in the bag; several with a space between them: all of them. Step: id of the build's step, or "". Past: areas that show that it lies behind him. After: it makes sense only when he has been to all of these.</summary>
    sealed class AreaNote { public string Area = "", Id = "", Text = "", Why = "", Kind = "", Item = "", Step = ""; public string[] Past = QuestItem.None, After = QuestItem.None; }

    /// <summary>What to do with quest items, and what not to miss where. From data/quests.json, made and checked by tools/make-quests.py. Where each line comes from stands in docs/quests-sources.md.</summary>
    static class Quests
    {
        static readonly object gate = new object(); static Dictionary<string, QuestItem> items; static List<QuestItem> all; static Dictionary<string, List<AreaNote>> notes;
        static void Load()
        {
            lock (gate)
            {
                if (items != null) return; Dictionary<string, QuestItem> d = new Dictionary<string, QuestItem>(); List<QuestItem> l = new List<QuestItem>(); Dictionary<string, List<AreaNote>> n = new Dictionary<string, List<AreaNote>>(); string text = Game.Text("quests"); object o = text == null ? null : Json.Parse(text);
                foreach (object x in Json.List(o, "items"))
                {
                    QuestItem q = new QuestItem(); q.Id = Json.Str(x, "id"); q.Name = Json.Str(x, "name"); q.Act = Json.Int(x, "act"); q.Do = Json.Str(x, "do"); q.Text = Json.Str(x, "text"); q.Why = Json.Str(x, "why"); q.Step = Json.Str(x, "step"); q.Who = Json.Str(x, "who"); q.From = Json.Strings(x, "from").ToArray(); q.Areas = Json.Strings(x, "at").ToArray();
                    q.Need = Math.Max(1, Json.Int(x, "need")); q.Part = Json.Str(x, "part"); q.PartWhy = Json.Str(x, "partWhy"); q.Past = Json.Strings(x, "past").ToArray(); q.Local = Json.Yes(x, "local"); q.Ids = Json.Strings(x, "ids").ToArray(); q.Of = Json.Strings(x, "of").ToArray(); foreach (KeyValuePair<string, object> p in Json.Map(x, "names")) q.Names[p.Key] = p.Value as string ?? ""; l.Add(q); d[q.Id] = q; foreach (string i in q.Ids) d[i] = q;
                }
                foreach (QuestItem q in l.ToArray()) { QuestItem one; if (q.Of.Length != 1 || q.Text.Length > 0 || !d.TryGetValue(q.Of[0], out one)) continue; d[q.Id] = one; l.Remove(q); string[] more = new string[one.Ids.Length + 1]; one.Ids.CopyTo(more, 0); more[one.Ids.Length] = q.Id; one.Ids = more; }      // a picture that only one thing of the campaign has: it is that thing
                foreach (object x in Json.List(o, "notes")) { AreaNote a = new AreaNote(); a.Area = Json.Str(x, "area"); a.Id = Json.Str(x, "id"); a.Kind = Json.Str(x, "kind"); a.Text = Json.Str(x, "text"); a.Why = Json.Str(x, "why"); a.Item = Json.Str(x, "item"); a.Step = Json.Str(x, "step"); a.Past = Json.Strings(x, "past").ToArray(); a.After = Json.Strings(x, "after").ToArray(); List<AreaNote> m; if (!n.TryGetValue(a.Area, out m)) n[a.Area] = m = new List<AreaNote>(); m.Add(a); }
                all = l; notes = n; items = d;
            }
        }
        /// <summary>Everything about quest items, for tests.</summary>
        internal static List<QuestItem> All { get { Load(); return all; } }

        /// <summary>What to do with a quest item, by the id that the picture reader gives it. Null when the program has nothing to say about it. For a picture that several things share: what is right for all of them, Step is "" when they belong to different steps.</summary>
        public static QuestItem Item(string id) { Load(); QuestItem q; if (id == null || !items.TryGetValue(id, out q)) return null; return q.Text.Length == 0 && q.Of.Length > 0 ? Item(q.Of[0]) : q; }
        /// <summary>The thing that gives the bonus of a step by a right-click: the Head of the Winter Wolf for "q0". Null when there is none.</summary>
        public static QuestItem ForStep(string step) { Load(); return string.IsNullOrEmpty(step) ? null : all.Find(delegate(QuestItem q) { return q.Step == step && q.Do == "use"; }); }

        /// <summary>
        /// What to do with this thing in his bag right now. Better than Item: it knows which Book of Specialisation it is (open says that a step isn't done yet and that he has been where it happens), which Blank Rune (by the act),
        /// and that three runed pieces belong together: as long as one is missing, Do is "keep". Null when the program has nothing to say about it, or when the thing must be used by now: he has been where he can't get before.
        /// </summary>
        public static QuestItem Now(BagThing b, Character me, Func<string, bool> open)
        {
            QuestItem q = Item(b.Id), s; if (q == null || !items.TryGetValue(b.Id, out s)) return null; if (b.Id == "Sanctum/Barya" && Game.BaseClass(me.Class) != me.Class) return null;      // some Barya: worth a word until he has his ascendancy, later he collects and sells them
            if (s.Of.Length > 1)
            {
                List<QuestItem> could = new List<QuestItem>(); foreach (string id in s.Of) { QuestItem x = Item(id); if (x != null) could.Add(x); } int act = ActOf(me); QuestItem best = null;
                foreach (QuestItem x in could) if (x.Step.Length > 0 && open != null && open(x.Step) && x.Act <= act && (best == null || Array.IndexOf(x.From, me.Area) >= 0 || Array.IndexOf(best.From, me.Area) < 0 && x.Act >= best.Act)) best = x;      // got right here, or else the newest one
                if (best == null) best = could.Find(delegate(QuestItem x) { return x.Step.Length == 0 && Array.IndexOf(x.From, me.Area) >= 0; }); if (best == null && s.Text.Length == 0) foreach (QuestItem x in could) if (best == null || x.Act <= act && x.Act > best.Act) best = x; if (best != null) q = best;
            }
            foreach (string p in q.Past) if (Been(me, p)) return null; bool there = Array.IndexOf(q.Areas, me.Area) >= 0; if (q.Local && !there || s.Of.Length > 0 && Local(s) && q == s) return null;      // it stayed in its area
            if (q.Need > 1) { HashSet<string> have = new HashSet<string>(); have.Add(b.Id); foreach (BagThing x in me.Bag) if (Item(x.Id) == q) have.Add(x.Id); if (have.Count < q.Need) return q.As("keep", q.Part, q.PartWhy); }
            int i = q.Why.IndexOf(". ", StringComparison.Ordinal); return there && i > 0 && q.Why.StartsWith("In ", StringComparison.Ordinal) ? q.As(q.Do, q.Text, q.Why.Substring(i + 2)) : q;      // he knows where he is
        }
        static bool Local(QuestItem picture) { foreach (string id in picture.Of) { QuestItem q = Item(id); if (q == null || !q.Local) return false; } return picture.Of.Length > 0; }
        static bool Been(Character me, string area) { return me.Shown.Contains("been:" + area); }
        /// <summary>The act he plays in: where he is, or else the last one he has been to.</summary>
        static int ActOf(Character me)
        {
            Game.Area a = Game.AreaOf(me.Area); if (a != null && a.Act > 0 && a.Act < 7 && a.Id.IndexOf("Hideout", StringComparison.Ordinal) < 0) return a.Act; int act = 1; foreach (string x in me.Shown) if (x.StartsWith("been:", StringComparison.Ordinal) && (a = Game.AreaOf(x.Substring(5))) != null && (a.Kind == "campaign" || a.Kind == "town") && a.Act < 11) act = Math.Max(act, a.Act); return act;
        }

        /// <summary>What not to miss in this area, at most three, the most useful first: bonuses, quest items, the way on, extras.</summary>
        public static List<AreaNote> In(string area) { Load(); List<AreaNote> l; return area != null && notes.TryGetValue(area, out l) ? new List<AreaNote>(l) : new List<AreaNote>(); }
        /// <summary>Nothing to say about it now. It lies behind him: the thing was in his bag once ("had:" and its id in Shown), or he has been where he couldn't get without it. Or its time hasn't come yet. Or his bag says the same right now. Whether the step is done, the guide knows.</summary>
        public static bool Behind(AreaNote n, Character me)
        {
            foreach (string p in n.Past) if (Been(me, p)) return true; foreach (string p in n.After) if (!Been(me, p)) return true;
            if (n.Item.Length > 0 && Array.TrueForAll(n.Item.Split(' '), delegate(string id) { return me.Shown.Contains("had:" + id) || me.Bag.Exists(delegate(BagThing b) { return b.Id == id; }); })) return true;
            foreach (BagThing b in me.Bag) { QuestItem q = Now(b, me, null); if (q != null && q.Do != "keep" && q.Text == n.Text) return true; } return false;
        }

        // ---- the bag ----
        /// <summary>
        /// Takes over which quest items and uncut gems a picture of the bag shows. Only when the whole bag was in sight, what isn't in the picture is gone, and only then BagAt moves on; otherwise things are only added. Returns what is new, for the diary.
        /// The same thing can be read a little differently next time (the level of a gem not at all, a draught only as "a draught"): that is no news.
        /// </summary>
        public static List<string> Merge(Character me, Seen s, DateTime at)
        {
            List<string> news = new List<string>(); if (me == null || s == null || s.Bag == null || !s.BagSeen && s.Bag.Count == 0) return news; List<BagThing> old = new List<BagThing>(me.Bag), now = new List<BagThing>(s.Bag), come = new List<BagThing>(), stay = new List<BagThing>();
            for (int round = 0; round < 3; round++) for (int i = 0; i < now.Count; i++)      // first those that are exactly the same, then those that may be the same
                {
                    BagThing n = now[i]; if (n == null) continue; int k = old.FindIndex(delegate(BagThing o) { return Same(o, n, round); }); if (k < 0) continue;
                    BagThing o1 = old[k], keep = n; if (n.Level == 0 && o1.Level > 0 || Vague(n.Id) && !Vague(o1.Id)) keep = o1; stay.Add(keep); old.RemoveAt(k); now[i] = null;
                }
            foreach (BagThing n in now) if (n != null) come.Add(n); if (!s.BagSeen) { stay.AddRange(old); old.Clear(); }
            Tell(come, " in the bag", news); Tell(old, null, news); stay.AddRange(come); me.Bag = stay; if (s.BagSeen) me.BagAt = at; return news;
        }
        static bool Same(BagThing a, BagThing b, int round) { return round < 2 ? a.Id == b.Id && (a.Level == b.Level || round == 1 && (a.Level == 0 || b.Level == 0)) : Vague(a.Id) && Kin(a.Id, b.Id) || Vague(b.Id) && Kin(b.Id, a.Id); }
        /// <summary>The kind instead of the thing itself: the reader couldn't tell which of them it is.</summary>
        static bool Vague(string id) { return id == "SnakeLadyPotion" || id == "TreasureMapFragments" || id == "EndgameQuestRune" || id == "Skillbooks/AtlasSkillBook"; }
        static bool Kin(string kind, string id) { QuestItem k, q = Item(id); return q != null && items.TryGetValue(kind, out k) && (k == q || Array.IndexOf(k.Of, q.Id) >= 0); }
        /// <summary>Quest items first, then the gems, several of the same kind in one line.</summary>
        static void Tell(List<BagThing> l, string end, List<string> news)
        {
            for (int gems = 0; gems < 2; gems++) { List<string> names = new List<string>(); List<int> many = new List<int>(); foreach (BagThing b in l) { if (Gem(b) != (gems == 1)) continue; string n = NameOf(b) + (b.Level > 0 ? " level " + b.Level : ""); int i = names.IndexOf(n); if (i < 0) { names.Add(n); many.Add(1); } else many[i]++; } for (int i = 0; i < names.Count; i++) news.Add((many[i] > 1 ? many[i] + " x " : "") + names[i] + (end ?? (many[i] > 1 ? " are gone" : " is gone"))); }
        }
        static bool Gem(BagThing b) { return b.Id.StartsWith("uncut ", StringComparison.Ordinal); }
        /// <summary>The name of a thing in the bag as it can be shown: one name, also when several things look like that.</summary>
        public static string NameOf(BagThing b) { Load(); QuestItem q; string n; if (!items.TryGetValue(b.Id, out q)) return Plan.Nice(b.Name.Replace("|", " or ")); return Plan.Nice(q.Id == b.Id || !q.Names.TryGetValue(b.Id, out n) ? q.Id != b.Id && b.Name.Length > 0 && b.Name.IndexOf('|') < 0 ? b.Name : q.Name : n); }
    }
}
