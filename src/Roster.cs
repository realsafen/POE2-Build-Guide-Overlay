using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BuildGuide
{
    /// <summary>
    /// Keeps every character the log talks about, tells the player's own from party members, and knows who is being played. One file per character.
    ///
    /// WHO IS PLAYED? A login starts a session, and in one session exactly one own character plays. The log never says which one. So:
    ///  1. His own name in a level or death line settles it. Any other name that levels up in that session is somebody else.
    ///  2. One comes back to where one left, and every area has a seed of its own for each character. When only one of them has been in the first area after the login with this seed, it is him, sure. G1_1 at level 1: a new character.
    ///  3. Towns and hideouts always have the same seed. There it is a guess (Sure = false): who left from there or can have come there, and rather the one played last. Whoever
    ///     wakes up in a town or hideout was in no other one since (36 of 36 such logins in three logs), so most can be ruled out. When he then enters an area with a seed only he knows, it is sure.
    ///  4. Several points taken or given back fit to the tree of one of them and to none of the others, and no unknown name is around: it is him, sure.
    /// What happens goes to the guessed one at once, so the overlay moves on. When it turns out to be another, everything since the login is taken back from the first and given to the second.
    /// When nothing ever shows who it was, points stay with the guess only if none of the others can have been in the place of the login and no unknown name went up. Otherwise their lists may have a hole now.
    ///
    /// WHOSE NAME IS IT? "X has joined / left the area" is never said about oneself, but not every party member gets such a line. A name is the player's when
    ///  - a session that began in G1_1 gives it level 2 (nobody else can be there), or
    ///  - it dies and the same area starts again within a minute (only the player's own death does that), or
    ///  - it goes up three levels in a row, each time a point is taken afterwards, and no other name does.
    /// Until then Mine = false: it is shown when there is nobody else to show, and it is never written to disk.
    ///
    /// GOING ON LATER. roster.state holds all the log has taught so far together with the place (byte) of the last line taken and a print of it. LogAt() looks whether that very line still
    /// stands there: then reading goes on right after it. If not, the log was cut or replaced: it is read from the front, and everything older than the last line is skipped, lines of the same
    /// second are compared one by one. So nothing counts twice and nothing is left out. Files are written new, then put in place of the old one, which stays as .bak: a crash never leaves half a file.
    /// The characters come first, then roster.state, and for level, area and points roster.state is right: after a crash in between a few lines are read again, that is all.
    /// Names of others are in it only as numbers that can't be read back.
    ///
    /// IS ANYTHING MISSING? After a login, in a town and every five minutes the log is read once more in the background, from the login on or from the last check. A line that never came in is taken now. And the part is
    /// played again on a copy of the character as he was then: level, area, points and quest points are put right where they differ. What the player or an import changed meanwhile stays, the comparison starts anew behind it.
    ///
    /// WHAT DO PICTURES SAY? That is in RosterLook.cs: a picture can show who is played, and one that doesn't fit has to wait.
    /// </summary>
    sealed partial class Roster
    {
        public const string NewName = "New character";                      // until the log tells his name, at level 2
        public readonly List<Character> All = new List<Character>();        // the player's own characters, last played first. Mine = false: may be his
        public Character Current;                                           // being played, or the last one played
        public bool Sure;                                                   // the log has shown since the last login that it is Current
        public event Action CurrentChanged;                                 // another character is being played, or it became certain who it is, or he got his name

        /// <summary>What else is known about a character.</summary>
        internal sealed class More
        {
            public Dictionary<string, long> Been = new Dictionary<string, long>();      // areas he was in, with the seed (0: that visit was only a guess)
            public bool Gap, Hole, Air; public string Class = "", Town = "", Home = ""; public int Level, Look;      // Class, Level: as the log said them last, the player or an import may have put in others. Town, Home: the last town and hideout he was in. Gap: part of his life isn't in the log, he may have been elsewhere and quest points may be missing. Hole: passives may be missing. Air: a point hangs on nothing. Look: his level when a picture of his was taken over last, 0: not known
            public Dictionary<string, DateTime> Click = new Dictionary<string, DateTime>(), Many = new Dictionary<string, DateTime>(); public DateTime ClickAt; public bool Path;      // points given back with the last click, and with the last click that gave back many, with the time they had been taken
            public More Copy() { More m = (More)MemberwiseClone(); m.Been = new Dictionary<string, long>(Been); m.Click = new Dictionary<string, DateTime>(Click); m.Many = new Dictionary<string, DateTime>(Many); return m; }
        }
        /// <summary>From one login to the next.</summary>
        sealed class Session
        {
            public Character Who; public DateTime Since; public LogLine Place;                      // Who: null when none of his characters can be there. Place: the last area line
            public bool Sure, Firm, Named, Made, Start, Over;               // Firm: nothing can change it any more. Named: by his own name. Made: Who came into being in this session. Start: it began in G1_1. Over: logged out, the next login may bring him back to the same place
            public Character Before; public More BeforeMore; public int Lines; public readonly List<LogLine> Facts = new List<LogLine>();      // as long as it isn't firm: Who as he was at the login, and what has happened since
        }
        /// <summary>A name that may be the player's or a party member's.</summary>
        sealed class Maybe { public string Name = "", Class = ""; public int Level, Ups; public DateTime Died; public bool Took, Here, Proven; }

        readonly Dictionary<Character, More> more = new Dictionary<Character, More>(); readonly Dictionary<Character, List<LogLine>> lines = new Dictionary<Character, List<LogLine>>();
        readonly Dictionary<string, Maybe> maybes = new Dictionary<string, Maybe>(); readonly HashSet<string> others = new HashSet<string>(); readonly Dictionary<string, DateTime> forgotten = new Dictionary<string, DateTime>(); Session now; string shown = ""; bool dirty;

        /// <summary>One line of the log, old or new. Updates level, area, points and so on. Returns the character it was about, or null.</summary>
        public Character Take(LogLine l, bool live)
        {
            Character c = Had(l) ? null : Take(l); if (l.End > 0) ends.Add(l.End); return c;            // not before it went through without an error: otherwise the next check takes it again
        }
        Character Take(LogLine l)
        {
            switch (l.What)
            {
                case What.Login:
                    if (now == null) now = new Session { Since = l.At }; Character who = now.Over ? null : now.Who; if (who != null) { lines[who].Add(l); if (!now.Firm) now.Facts.Add(l); } now.Over = wanted = true; Sure = false; dirty = true; return who;      // for the one who was played till now: whatever he was in the middle of has ended
                case What.Area: return Enter(l);
                case What.Level: return Up(l);
                case What.Slain: return Died(l);
                case What.Joined: case What.Left: Other(l.Name); return null;
                case What.Take: case What.Refund: return Game.NodeOf(l.Id) == null ? null : Fact(l);      // atlas, Genesis tree: not the character's
                case What.RefundAll: case What.Points: case What.Talk: return Fact(l);
                case What.Planner: return Current;
            }
            return null;            // Open says nothing: a second start of the game writes it too, while he plays on
        }
        /// <summary>All lines about this character since the program was started, in order. Lines that had to wait for a name, or went to somebody else first, are in here too.</summary>
        public List<LogLine> LinesOf(Character c) { List<LogLine> l; return c != null && lines.TryGetValue(c, out l) ? new List<LogLine>(l) : new List<LogLine>(); }

        // ---- who is played -----------------------------------------------------------------------------------------

        Character Enter(LogLine l)
        {
            LogLine p = now == null ? null : now.Place; bool back = p != null && l.Seed > 1 && l.Id == p.Id && l.Seed == p.Seed;
            if (now != null && now.Over && back && !All.Exists(delegate(Character c) { return c != now.Who && Knows(c, l); })) { now.Over = now.Named = false; Show(now.Who, now.Sure); }
            else if (now == null || now.Over) { bool login = now != null; Settle(); Begin(l, login); }
            else
            {
                if (!now.Sure) { List<Character> know = All.FindAll(delegate(Character c) { return c.Mine && Knows(c, l); }); if (know.Count == 1) { bool sure = know[0] == now.Who; if (!sure) Give(know[0]); now.Sure = sure; Show(know[0], sure); } }      // another one than expected: he may be in the area of a friend, so one more is needed
                Maybe dead = null; int n = 0; foreach (Maybe m in maybes.Values) if (m.Died != DateTime.MinValue) { n++; dead = m; }
                if (n == 1 && back && !now.Named && (l.At - dead.Died).TotalSeconds <= 60) { dead.Proven = true; if (dead.Level > 0) Own(dead, dead.Level); }
            }
            foreach (Maybe m in maybes.Values) m.Died = DateTime.MinValue; now.Place = l; wanted |= Kind(l.Id) == "town"; return Fact(l);
        }
        /// <summary>login: false when the log begins in the middle of a game.</summary>
        void Begin(LogLine l, bool login)
        {
            NewLogin(); now = new Session { Since = l.At, Start = login && l.Id == "G1_1" && l.Level == 1 }; List<Character> same = All.FindAll(delegate(Character c) { return Knows(c, l); });
            if (same.Count == 1) { Play(same[0]); if (same[0].Mine) Firm(); }
            else if (now.Start && !All.Exists(delegate(Character c) { return c.Area.Length == 0; }))      // unless there is one whose place the log hasn't shown yet
            {
                Character c = Find(NewName); if (c != null && (c.Points.Count > 0 || c.Area != "G1_1")) { Drop(c); c = null; }
                if (c == null) { c = Add(NewName, "", 1); now.Made = true; } c.PointsWhole = true; Play(c); Firm();
            }
            else { Character best = null; int most = 0; foreach (Character c in All) { int n = Chance(c, l.Id); if (n > most) { most = n; best = c; } } Play(best); }
            Show(now.Who, now.Sure); wanted = true; From(before); Base(now.Who, before); if (now.Who != null) { if (login) Journal.Write(now.Who, now.Sure ? "logged in, the place shows that it is you" : "logged in, probably you", Sources.Log, l.At); }
        }
        /// <summary>Nobody has points at level 1, reaches level 14 in G1_1 or leaves it without level 2: he is an older character that the log hasn't shown yet.</summary>
        void NotNew() { Drop(now.Who); LogLine p = now.Place; now = new Session { Since = now.Since, Place = p, Start = now.Start }; if (p != null) now.Facts.Add(p); Show(null, false); }
        /// <summary>How well a character fits to the place of a login, 0 = he can't be there. From a hideout or a map one often lands in the last town or hideout, from a trial at its door, from a wood hardly ever anywhere else.</summary>
        int Chance(Character c, string area)
        {
            if (!Possible(c, area)) return 0; string from = Kind(c.Area); int n = c.Area == area ? 10 : !Woke(c, area) || from == "town" ? 1 : from == "campaign" ? 2 : from == "trial" ? 6 : 8; return n + (c == All[0] ? 7 : 0);
        }
        bool Possible(Character c, string area) { return more[c].Gap || c.Area == area || Woke(c, area) && more[c].Been.ContainsKey(area); }
        bool Woke(Character c, string area) { string k = Kind(area); return k == "town" ? more[c].Town == area : k != "hideout" || more[c].Home == area; }
        static string Kind(string area) { Game.Area a = Game.AreaOf(area); return a != null ? a.Kind : Game.Safe(area) ? "hideout" : ""; }
        bool Knows(Character c, LogLine l) { long seed; return l.Seed > 1 && more[c].Been.TryGetValue(l.Id, out seed) && seed == l.Seed; }
        void Play(Character c) { now.Who = c; if (c == null) return; now.Before = Clone(c); now.BeforeMore = more[c].Copy(); now.Lines = lines[c].Count; }
        void Firm() { if (!now.Sure && now.Facts.Count > 1) Journal.Write(now.Who, "it was you: everything since " + now.Since.ToString("HH:mm") + " counts", "check", now.Place == null ? now.Since : now.Place.At); Places(); now.Sure = now.Firm = true; now.Before = null; now.BeforeMore = null; now.Facts.Clear(); dirty = true; }
        /// <summary>He really was where this session has been.</summary>
        void Places() { foreach (LogLine f in now.Facts) if (f.What == What.Area) more[now.Who].Been[f.Id] = f.Seed; }
        void Show(Character c, bool sure)
        {
            if (c == null) { Sure = false; if (Current != null && All.Contains(Current)) return; Current = All.Count > 0 ? All[0] : null; shown = Current == null ? "" : Current.Name; Changed(); return; }
            if (sure) Proven(c); bool other = Current != c || sure && !Sure || shown != c.Name; Current = c; Sure = sure; shown = c.Name; if (All[0] != c) { All.Remove(c); All.Insert(0, c); } if (other) Changed();
        }
        void Changed() { dirty = true; changes++; Action h = CurrentChanged; if (h != null) h(); }

        /// <summary>A fact about whoever is being played.</summary>
        Character Fact(LogLine l)
        {
            if (now == null) now = new Session { Since = l.At };          // the log begins in the middle
            if (l.What == What.Take) foreach (Maybe m in maybes.Values) if (m.Here && m.Level > 0) m.Took = true;
            if (now.Firm && now.Who.Name == NewName && l.What != What.Talk && (l.What != What.Area || l.Id != "G1_1")) NotNew();
            if (now.Firm) { Apply(now.Who, l); return now.Who; }
            if (!now.Sure && (l.What == What.Take || l.What == What.Refund))
            {
                bool nobody; Character c = Fitting(l, 3, out nobody); if (c != null ? c != now.Who : nobody && now.Who != null) Give(c);
                if (c != null || nobody) { now.Sure = c != null; Show(c, now.Sure); }
            }
            now.Facts.Add(l); if (now.Who != null) Apply(now.Who, l); return now.Who;
        }
        /// <summary>The one whose tree fits to all points that came and went since the login, when it speaks against all the others. nobody: it speaks against everyone.</summary>
        Character Fitting(LogLine last, int need, out bool nobody)
        {
            LogLine first = now.Facts.Find(IsArea); nobody = first != null; bool any = false, open = false; Character best = null; List<LogLine> facts = new List<LogLine>(now.Facts); if (last != null) facts.Add(last);
            foreach (Character c in All)
            {
                if (!c.Mine || c.Name == NewName || first != null && !Possible(c, first.Id)) continue; any = true; Character b = c == now.Who ? now.Before : c; HashSet<string> have = new HashSet<string>(b.Points.Keys), young = new HashSet<string>(); foreach (string id in (c == now.Who ? now.BeforeMore : more[c]).Many.Keys) have.Add(id);
                int yes = 0, no = 0; foreach (LogLine f in facts) if (f.What == What.Take || f.What == What.Refund) { int n = Fits(b, have, young, f); if (n > 0) yes += n; else no -= n; }
                if (yes > 0 || no < 2) nobody = false; if (yes >= need && yes > 3 * no) { open |= best != null; best = c; } else if (yes >= no) open = true;
            }
            nobody &= any; foreach (Maybe m in maybes.Values) if (m.Here && m.Level > 0) open = true; return open ? null : best;      // the unknown name may be a character of his the log has never shown
        }
        /// <summary>2: he gives back what he had before. 1: it hangs on what he had before. -1: it can't be his. 0: can't tell. young: taken since the login, that proves nothing.</summary>
        static int Fits(Character c, HashSet<string> have, HashSet<string> young, LogLine l)
        {
            Game.Node n = Game.NodeOf(l.Id); int no = c.PointsWhole ? -1 : 0; if (n.Asc.Length > 0 && Game.BaseClass(n.Asc) != Game.BaseClass(c.Class)) return -1;
            if (l.What == What.Refund) return young.Remove(l.Id) ? 0 : have.Remove(l.Id) ? 2 : no; if (have.Contains(l.Id) || !young.Add(l.Id) || n.Asc.Length > 0) return 0;
            Game.Cls k = Game.ClassOf(c.Class); bool near = false; foreach (Game.Node m in n.Links) if (k != null && m.Num == k.Start || have.Contains(m.Id)) return 1; else near |= young.Contains(m.Id); return near ? 0 : no;
        }
        /// <summary>From the one who had this session so far to another one (null: to nobody).</summary>
        void Give(Character c)
        {
            Character w = now.Who; if (w != null) { if (now.Made) Drop(w); else { TakeBack(w); Journal.Write(w, "what the log said since " + now.Since.ToString("HH:mm") + " was about another character, it is taken back", "check", now.Place == null ? now.Since : now.Place.At); } } now.Made = false; now.Before = null; now.BeforeMore = null; Play(c); if (c != null) Repeat(c, now.Facts);
        }
        /// <summary>Lines from before, now for this one.</summary>
        void Repeat(Character c, List<LogLine> l) { repeating = true; try { foreach (LogLine f in l) Apply(c, f); } finally { repeating = false; basis = null; } }
        /// <summary>Undoes what the log did to him since the login: he wasn't played.</summary>
        void TakeBack(Character c)
        {
            Character b = now.Before; Facts(b, c, c.PointsFrom != Sources.Log && c.PointsAt >= now.Since); more[c] = now.BeforeMore; lines[c].RemoveRange(now.Lines, lines[c].Count - now.Lines); c.Shown = b.Shown; c.ToldLevel = b.ToldLevel;
            foreach (string id in new List<string>(c.Marks.Keys)) if (c.Marks[id].From == Sources.Log && c.Marks[id].At >= now.Since && !b.Marks.ContainsKey(id)) c.Marks.Remove(id); Unsee(b, c);
        }
        /// <summary>The log has said his name: the session is his.</summary>
        void Name(Character c)
        {
            if (now.Who != c && !now.Firm) Give(c);
            else if (now.Who != c) { if (now.Made) Drop(now.Who); now.Made = false; now.Who = c; if (now.Place != null) Repeat(c, new List<LogLine> { now.Place }); }
            Firm(); now.Named = true; foreach (string k in new List<string>(maybes.Keys)) if (maybes[k].Here) { Character x = Find(maybes[k].Name); if (x != null && !x.Mine) Drop(x); maybes.Remove(k); others.Add(k); }
            Character n = Find(NewName); if (n != null && n != c && n.Points.Count == 0 && n.Area == "G1_1") Drop(n);       // nothing is lost: G1_1 makes him again
            Show(c, true);
        }
        /// <summary>The next login has come. If the last session never got sure, it has to be decided now.</summary>
        void Settle()
        {
            if (now != null && !now.Sure && now.Who != null && now.Who.Mine)
            {
                bool nobody, only = true, points = now.Facts.Exists(IsPoint), told = points || now.Facts.Exists(delegate(LogLine f) { return f.What == What.Talk; }); Character fit = Fitting(null, 1, out nobody); if (fit != null && fit != now.Who) Give(fit); if (fit != null) now.Sure = true;
                foreach (Maybe m in maybes.Values) only &= !m.Here || m.Level == 0; LogLine first = now.Facts.Find(IsArea); List<Character> could = All.FindAll(delegate(Character c) { return c.Mine && (first == null || Possible(c, first.Id)); }); now.Sure |= only && could.Count == 1 && could[0] == now.Who;
                if (!now.Sure && told) { TakeBack(now.Who); Journal.Write(now.Who, "it never got clear who was played since " + now.Since.ToString("HH:mm") + ", so what happened then doesn't count", "check", now.Place == null ? now.Since : now.Place.At); Repeat(now.Who, now.Facts.FindAll(IsArea)); if (points) foreach (Character c in could) { more[c].Hole = true; Check(c); } } else if (!now.Sure && could.Count > 1 && now.Before != null) Unsee(now.Before, now.Who);      // it can have been the other one: what the pictures showed belongs to nobody
            }
            if (now != null && now.Who != null && (now.Sure || !now.Who.Mine)) Places(); foreach (Maybe m in maybes.Values) m.Here = false; now = null; dirty = true;
        }
        partial void NewLogin(); partial void Proven(Character c); partial void Unsee(Character b, Character c);      // for the pictures, in RosterLook.cs
        static bool IsArea(LogLine l) { return l.What == What.Area; }
        static bool IsPoint(LogLine l) { return l.What == What.Take || l.What == What.Refund || l.What == What.RefundAll || l.What == What.Points; }

        // ---- names --------------------------------------------------------------------------------------------------

        Character Up(LogLine l)
        {
            if (now == null) now = new Session { Since = l.At }; Character c = Find(l.Name), w = now.Who; bool his = false, fresh = w != null && w.Name == NewName; string k = Key(l.Name); if (c != null && !c.Mine) c = null;
            if (c != null && (fresh && l.Level == 2 || more[c].Class.Length > 0 && Game.BaseClass(more[c].Class) != Game.BaseClass(l.Class))) { Retire(c); w = now.Who; c = null; his = true; }      // he deleted that one and used the name again
            if (c != null) { Name(c); Level(c, l); return c; }
            if (l.Level == 2 && now.Start && (fresh || !now.Firm && now.Place != null && now.Place.Id == "G1_1")) { others.Remove(k); c = Find(l.Name); if (c != null) Drop(c); if (fresh) Rename(w, l.Name); else w = Add(l.Name, l.Class, 1); w.Class = l.Class; Name(w); Level(w, l); return w; }
            if (fresh && now.Place != null && now.Place.Id == "G1_1") { NotNew(); w = null; fresh = false; }
            DateTime t; if (forgotten.TryGetValue(l.Name, out t)) { if (l.At <= t) return null; forgotten.Remove(l.Name); his = true; }
            Maybe m; if (maybes.TryGetValue(k, out m)) his |= m.Proven; if (!his && (others.Contains(k) || now.Named || now.Firm && !fresh && !Heir(w, l.Class, l.Level))) { Other(l.Name); return null; }
            m = Track(l.Name); if (m.Level > 0 && l.Level == m.Level + 1 && m.Took) m.Ups++; else if (l.Level != m.Level) m.Ups = 0; m.Took = false; m.Class = l.Class; m.Level = l.Level; dirty = true;
            int names = 0; foreach (Maybe x in maybes.Values) if (x.Here && x.Level > 0) names++; if (his || m.Ups >= 3 && names == 1) { c = Own(m, l.Level - 1); Level(c, l); return c; }
            if (w == null) { c = Find(l.Name); bool made = c == null; if (made) { c = Add(l.Name, l.Class, l.Level - 1); c.Mine = false; Hidden(c); } Give(c); now.Made = made; Show(c, false); w = c; }
            if (w.Mine || w.Name != l.Name) return null; Level(w, l); return w;
        }
        Character Died(LogLine l)
        {
            if (now == null) now = new Session { Since = l.At }; Character c = Find(l.Name); if (c != null && c.Mine) { Name(c); c.Seen = l.At; lines[c].Add(l); return c; }
            if (now.Named || others.Contains(Key(l.Name))) { Other(l.Name); return null; } if (!forgotten.ContainsKey(l.Name)) { Track(l.Name).Died = l.At; dirty = true; } return null;
        }
        Maybe Track(string name) { string k = Key(name); Maybe m; if (!maybes.TryGetValue(k, out m)) maybes[k] = m = new Maybe(); m.Name = name; m.Here = true; return m; }
        void Other(string name)
        {
            string k = Key(name); Character c = Find(name); if (c != null && c.Mine) return; if (others.Add(k)) dirty = true; maybes.Remove(k); if (c == null) return;
            if (now != null && now.Who == c) Give(null); Drop(c); Show(now == null ? null : now.Who, false);
        }
        /// <summary>It is clear now that this name is the player's.</summary>
        Character Own(Maybe m, int level)
        {
            string k = Key(m.Name); maybes.Remove(k); others.Remove(k); Character w = now.Who, c = Find(m.Name);
            if (c != null) c.Mine = true;
            else if (w != null && now.Firm && (w.Name == NewName || Heir(w, m.Class, m.Level))) { Rename(w, m.Name); w.Class = m.Class; c = w; }       // the place says who it is, but he has another name now
            else { c = Add(m.Name, m.Class, level); Hidden(c); }
            if (level > c.Level) { if (level > c.Level + 1) Hidden(c); c.Level = level; } Name(c); return c;
        }
        /// <summary>Can this be w a little later, under a new name?</summary>
        static bool Heir(Character w, string cls, int level) { return w.Mine && w.Name != NewName && Game.BaseClass(w.Class) == Game.BaseClass(cls) && level > w.Level && level <= w.Level + 4; }
        void Hidden(Character c) { More m = more[c]; m.Gap = m.Hole = true; Check(c); }              // the log doesn't show his life from the beginning
        Character Find(string name) { foreach (Character c in All) if (c.Name == name) return c; return null; }
        Character Add(string name, string cls, int level) { Character c = new Character { Name = name, Class = cls, Level = Math.Max(1, level), Mine = true }; more[c] = new More(); lines[c] = new List<LogLine>(); All.Insert(0, c); dirty = true; return c; }
        void Drop(Character c) { if (basis != null && basis.Who == c) basis = null; if (All.Remove(c) && c.Mine) Delete(c.Name); more.Remove(c); lines.Remove(c); dirty = true; }
        void Rename(Character c, string name) { Delete(c.Name); if (c.Name != NewName) Journal.Write(c, "is called " + name + " now", "check"); c.Name = name; written.Remove(c); dirty = true; }
        void Retire(Character c) { string old = c.Write(); Drop(c); Disk.Put(FileOf(c.Name) + ".old", old); if (now.Who == c) now = new Session { Since = now.Since, Place = now.Place }; }
        public static string Key(string s) { ulong h = 14695981039346656037; foreach (char x in s) h = (h ^ x) * 1099511628211; return h.ToString("x16"); }

        // ---- what a line does to a character ------------------------------------------------------------------------

        void Level(Character c, LogLine l) { Apply(c, l, "level " + l.Level + (c.Class.Length > 0 && c.Class != l.Class ? ", " + l.Class + " now" : ""), true); }
        void Apply(Character c, LogLine l) { Apply(c, l, Text(c, l), now != null && now.Sure); }
        void Apply(Character c, LogLine l, string text, bool sure)
        {
            if (!repeating && now != null && c == now.Who && (basis == null || basis.Who != c || seal != Seal(c))) Base(c, before); bool whole = c.PointsWhole; Put(c, more[c], l, sure); seal = Seal(c); if (!repeating && basis != null && basis.Who == c) basis.Count++; lines[c].Add(l); dirty = true; Journal.Write(c, text, now == null || now.Sure ? Sources.Log : "log, not sure it was you", l.At);
            if (whole && !c.PointsWhole && c.Level > 1) Journal.Write(c, "points and tree don't fit any more: " + Count(c) + " points, " + Most(c) + " possible" + (more[c].Air ? ", one hangs on nothing" : ""), "check", l.At); else if (!whole && c.PointsWhole && c.Level > 1) Journal.Write(c, "points and tree fit again", "check", l.At);
        }
        static string Text(Character c, LogLine l)
        {
            switch (l.What)
            {
                case What.Area: return "area " + Game.AreaName(l.Id) + " (" + l.Id + ")"; case What.Take: return "took " + l.Name + " (" + l.Id + ")" + (c.Points.ContainsKey(l.Id) ? ", had it already" : ""); case What.Refund: return "gave back " + l.Name + " (" + l.Id + ")" + (c.Points.ContainsKey(l.Id) ? "" : ", didn't have it"); case What.RefundAll: return "gave back all points";
                case What.Points: return "+" + l.Count + (l.WeaponSet ? " weapon set points" : " points from a quest"); case What.Talk: return l.Name.Length > 0 ? "heard " + l.Name + " (" + l.Id + ")" : "message of the game: " + l.Id;
            }
            return "";
        }
        /// <summary>What a line does to a character, and nothing else: the check uses it too, in the background.</summary>
        static void Put(Character c, More m, LogLine l, bool sure)
        {
            if (c.PointsFrom != Sources.Log) { m.Click.Clear(); m.Many.Clear(); m.Path = false; if (c.PointsWhole) m.Hole = false; }       // his points came from somewhere else since the last line: that has filled the hole
            c.Seen = l.At; if (m.Path && !(l.What == What.Refund && (l.At - m.ClickAt).TotalSeconds <= 1)) { m.Path = false; Cut(c, m); }
            switch (l.What)
            {
                case What.Level: if (l.Level > Math.Max(c.Level, m.Level) + 1) m.Gap = m.Hole = true; if (l.Level != c.Level) c.LevelAt = l.At; c.Level = m.Level = l.Level; c.Class = m.Class = l.Class; if (Asc(l.Class).Length > 0) OnlyAscendancy(c, l.Class, l.At); Check(c, m); return;
                case What.Area: c.Area = l.Id; c.AreaLevel = l.Level; c.Seed = l.Seed; c.AreaAt = l.At; long seed; if (sure || !m.Been.TryGetValue(l.Id, out seed)) m.Been[l.Id] = sure ? l.Seed : 0; if (Kind(l.Id) == "town") m.Town = l.Id; else if (Kind(l.Id) == "hideout") m.Home = l.Id; m.Air = Loose(c, m).Count > 0; Check(c, m); return;
                case What.Take: Game.Node n = Game.NodeOf(l.Id); if (n.Asc.Length > 0) OnlyAscendancy(c, n.Asc, l.At); if (!c.Points.ContainsKey(l.Id)) { c.Points[l.Id] = l.At; TreeCheck.Forget(c, l.Id); } c.Refunds.Remove(l.Id); break;
                case What.Refund: Refund(c, m, l); break;
                case What.RefundAll: m.Many = new Dictionary<string, DateTime>(); m.ClickAt = l.At; foreach (string id in new List<string>(c.Points.Keys)) if (Normal(id)) { m.Many[id] = c.Points[id]; Back(c, id, l.At); } break;
                case What.Points: if (l.WeaponSet) c.SetPoints += l.Count; else c.QuestPoints += l.Count; break;
                default: return;
            }
            c.PointsAt = l.At; c.PointsFrom = Sources.Log; Check(c, m);
        }
        static void Back(Character c, string id, DateTime at) { c.Points.Remove(id); c.Refunds[id] = at; TreeCheck.Forget(c, id); }
        /// <summary>Giving back everything is one click, and it can be undone without a word in the log. When a point goes that was already gone with that click, the click was undone.</summary>
        static void Refund(Character c, More m, LogLine l)
        {
            if (!c.Points.ContainsKey(l.Id) && m.Many.ContainsKey(l.Id) && (l.At - m.ClickAt).TotalSeconds > 1)
            {
                int n = 0; foreach (string id in m.Many.Keys) if (!c.Points.ContainsKey(id)) n++; if (!m.Gap && Count(c) + n > Most(c)) m.Hole = true; else foreach (KeyValuePair<string, DateTime> p in m.Many) if (!c.Points.ContainsKey(p.Key)) { c.Points[p.Key] = p.Value; c.Refunds.Remove(p.Key); }
                m.Many = new Dictionary<string, DateTime>();
            }
            DateTime t; if (c.Points.TryGetValue(l.Id, out t))
            {
                if (l.At != m.ClickAt && !(m.Click.Count >= 5 && (l.At - m.ClickAt).TotalSeconds <= 1)) m.Click = new Dictionary<string, DateTime>();
                m.Click[l.Id] = t; m.ClickAt = l.At; if (m.Click.Count >= 5) { m.Many = m.Click; m.Path = true; }      // nobody clicks five points in one second
            }
            else if (!c.Refunds.ContainsKey(l.Id)) m.Hole = true;           // never seen that he took it
            Back(c, l.Id, l.At);
        }
        /// <summary>After a click that gave back many, nothing can hang loose. What does was undone without a word before, or went along: the log lists only the path that was clicked.</summary>
        static void Cut(Character c, More m) { foreach (string id in Loose(c, m)) { m.Many[id] = c.Points[id]; Back(c, id, c.PointsAt); } }
        /// <summary>Points that don't hang together with the start of his class. None when that can't be told: a list with holes, or a jewel that lets him take points anywhere.</summary>
        static List<string> Loose(Character c, More m)
        {
            List<string> r = new List<string>(); Game.Cls k = Game.ClassOf(c.Class); if (k == null || m.Hole) return r; foreach (Worn w in c.Gear.Values) if (w.Text.IndexOf("without being connected", StringComparison.OrdinalIgnoreCase) >= 0) return r;
            HashSet<int> held = new HashSet<int> { k.Start }; Stack<Game.Node> todo = new Stack<Game.Node>(); todo.Push(Game.NodeOf(k.Start)); while (todo.Count > 0) foreach (Game.Node n in todo.Pop().Links) if (c.Points.ContainsKey(n.Id) && held.Add(n.Num)) todo.Push(n);
            foreach (string id in c.Points.Keys) if (Normal(id) && !held.Contains(Game.NodeOf(id).Num)) r.Add(id); return r;
        }
        /// <summary>Another ascendancy takes the place of the old one, the log doesn't list what goes.</summary>
        static void OnlyAscendancy(Character c, string name, DateTime at) { string a = Asc(name); foreach (string id in new List<string>(c.Points.Keys)) { Game.Node n = Game.NodeOf(id); if (n != null && n.Asc.Length > 0 && Asc(n.Asc) != a) Back(c, id, at); } }
        static string Asc(string name) { return Game.AscendancyId(name).TrimEnd('b'); }                               // Abyssal Lich (Witch3b) has the points of the Lich (Witch3)
        static bool Normal(string id) { Game.Node n = Game.NodeOf(id); return n != null && n.Asc.Length == 0 && !n.Free && !n.Quest && n.Type != 5; }
        static int Count(Character c) { int n = 0; foreach (string id in c.Points.Keys) if (Normal(id)) n++; return n; }
        /// <summary>One point per level, those from quests, and with a weapon set point another one can be used for the second set.</summary>
        static int Most(Character c) { return c.Level - 1 + c.QuestPoints + c.SetPoints; }
        static void Check(Character c, More m) { c.PointsWhole = !m.Hole && !m.Air && (m.Gap || Count(c) <= Most(c)); }
        void Check(Character c) { Check(c, more[c]); }
        /// <summary>One sentence for the overlay when his list of points can't be right, otherwise "".</summary>
        public string Doubt { get { More m; if (Current == null || Current.PointsWhole || Current.Level < 2 || !more.TryGetValue(Current, out m)) return ""; return m.Hole ? "The log doesn’t show all your points. Open your passive tree in the game once, zoomed out." : "Your tree may differ. Open it in the game once, zoomed out."; } }

        // ---- what the player says -----------------------------------------------------------------------------------

        /// <summary>The player says who it is. When the log knows better, he only looks at the other one.</summary>
        public void Use(string name)
        {
            Character c = Find(name); if (c == null) return; if (!c.Mine) { c.Mine = true; others.Remove(Key(name)); maybes.Remove(Key(name)); } dirty = true;
            if (now == null || now.Over || now.Firm) { Show(c, now != null && !now.Over && now.Who == c); return; } if (now.Who != c) Give(c); now.Sure = true; Show(c, true);
        }
        /// <summary>Takes him off the list. When the log says his name again, he comes back.</summary>
        public void Forget(string name)
        {
            Character c = Find(name); if (c == null) return; Drop(c); if (c.Mine) forgotten[name] = when; else others.Add(Key(name)); if (now != null && now.Who == c) now = new Session { Since = now.Since, Place = now.Place, Over = now.Over }; Show(null, false);
        }

        // ---- is anything missing? -------------------------------------------------------------------------------------

        /// <summary>One look back into the log. App gets it from Due, lets Read run in the background and hands it to Compare on the window's thread.</summary>
        internal sealed class LookBack
        {
            internal string Path; internal long From, Behind, To, At; internal bool Sure; internal Character Who, Then; internal More More; internal List<LogLine> Lines; internal int Count; internal readonly HashSet<long> Played = new HashSet<long>();      // lines are looked for in From..To, facts are compared from Behind on. Then: he as he was there, after Read as he should be now. At: the last line that had come in. Count: lines he had got since Behind. Played: the same lines when they are read again
            /// <summary>Something was put right: the guide has to look again.</summary>
            public bool Repaired;
            public void Read()
            {
                List<LogLine> r = null; try { r = GameLog.Again(Path, From, To); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                if (r != null) foreach (LogLine l in r) if (l.End > Behind && l.End <= To && (l.What == What.Level ? l.Name == Who.Name : l.What == What.Area || l.What == What.Talk || IsPoint(l) && (l.Id.Length == 0 || Game.NodeOf(l.Id) != null))) { Put(Then, More, l, Sure); Played.Add(l.End); } Lines = r;
            }
        }
        LookBack basis; long from = -1, before, seal; bool wanted, repeating; int changes; DateTime looked = DateTime.UtcNow; readonly HashSet<long> ends = new HashSet<long>(); HashSet<long> late = new HashSet<long>();      // from: lines are looked for from here on, -1: not yet. basis: he as he was at the last place where the facts were right. before: place of the line before the last one. ends: lines that came in since. late: lines that hadn't come in yet at the last check
        /// <summary>When the log and the facts were compared the last time (MinValue: not yet), and what came out in one short sentence.</summary>
        public DateTime CheckedAt; public string CheckSaid = "";
        void From(long place) { from = place; ends.RemoveWhere(delegate(long e) { return e <= place; }); late.Clear(); }
        void Base(Character c, long place) { basis = c == null ? null : new LookBack { Behind = place, Who = c, Then = Clone(c), More = more[c].Copy() }; if (c != null) seal = Seal(c); }
        /// <summary>Changes when the player or an import has changed something: they leave time and source behind, or put in a new list.</summary>
        static long Seal(Character c) { return (((c.PointsAt.Ticks * 31 + c.LevelAt.Ticks) * 31 + c.Level) * 31 + c.PointsFrom.GetHashCode()) * 31 + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(c.Points); }

        /// <summary>Is it time to compare? App asks on each beat and does nothing when the answer is null. At a logout it is time at once, as long as nobody else is played. atOnce: don't wait.</summary>
        public LookBack Due(GameLog log, bool atOnce)
        {
            if (now == null || now.Who == null || log == null || again || !atOnce && (now.Over ? !wanted : (DateTime.UtcNow - looked).TotalSeconds < (wanted ? 20 : 300))) return null; looked = DateTime.UtcNow; wanted = false; if (basis == null || basis.Who != now.Who || seal != Seal(now.Who)) Base(now.Who, at); if (from < 0) From(basis.Behind);
            long to = Math.Max(log.Position, at); if (to <= from) { CheckedAt = DateTime.Now; CheckSaid = "all right"; return null; }                 // nothing new
            return new LookBack { Path = log.Path, From = from, Behind = basis.Behind, To = to, At = at, Sure = now.Sure, Who = now.Who, Then = Clone(basis.Then), More = basis.More.Copy(), Count = basis.Count };
        }
        /// <summary>Takes what was missed and puts right what differs. Returns the lines about k.Who that were missed: App gives them to his guide. Not those before a CurrentChanged: the guide made then has them from LinesOf.</summary>
        public List<LogLine> Compare(LookBack k)
        {
            List<LogLine> missed = new List<LogLine>(), r = new List<LogLine>(); if (k == null || k.Lines == null || now == null || now.Who != k.Who || at != k.At || k.From != from || basis == null || k.Behind != basis.Behind || seal != Seal(k.Who)) { wanted = true; return r; }      // something has happened meanwhile: another time
            HashSet<long> there = new HashSet<long>(), open = new HashSet<long>(); foreach (LogLine l in k.Lines) { there.Add(l.End); if (l.End <= first || ends.Contains(l.End)) continue; if (l.End <= at || late.Contains(l.End)) missed.Add(l); else open.Add(l.End); }
            foreach (long e in ends) if (e > from && !there.Contains(e)) { Said("the log has changed, so nothing could be compared"); From(at); Base(k.Who, at); return r; }
            if (open.Count > 0) { late = open; wanted = true; return r; }                                                        // they are still on their way. If not, they are missed the next time
            int replayed = 0; foreach (long e in k.Played) if (ends.Contains(e)) replayed++; bool whole = replayed == k.Count;                  // exactly the lines he had got have been played again. Otherwise the fault is in this check, and it may not touch anything
            foreach (LogLine l in missed) { ends.Add(l.End); bool last = l.End > at, old = l.End <= k.Behind; if (last) Had(l); else if (Known(l) || old && l.What == What.RefundAll) continue; bool over = now != null && now.Over; if (!last && over) now.Over = false; int events = changes; Character c = Take(l); if (changes != events) r.Clear(); if (!last && over && now != null) now.Over = true; if (c == null || c != k.Who || now == null || now.Who != c) continue; r.Add(l); if (old) Put(k.Then, k.More, l, k.Sure); }
            List<string> said = new List<string>(); if (missed.Count > 0) said.Add(missed.Count == 1 ? "1 line of the log was missed" : missed.Count + " lines of the log were missed"); if (!whole) Journal.Say("check: " + replayed + " lines read again, " + k.Count + " had come in. Facts not compared"); else if (now != null && now.Who == k.Who && basis != null) Fix(k, said); k.Repaired = said.Count > 0;
            if (k.Repaired) { Said(string.Join(", ", said.ToArray()) + ". It is right now"); if (now != null && now.Who != null) Journal.Write(now.Who, CheckSaid, "check"); dirty = true; } else { CheckedAt = DateTime.Now; CheckSaid = "all right"; } From(k.To); Base(now == null ? null : now.Who, k.To); if (now == null || now.Who != k.Who) r.Clear(); return r;
        }
        void Said(string text) { CheckedAt = DateTime.Now; CheckSaid = text; Journal.Say("check: " + text); }
        /// <summary>A missed line that is older than what is known by now.</summary>
        bool Known(LogLine l)
        {
            Character c = now.Who; DateTime t; if (l.What == What.Login || l.What == What.Area && l.At < c.AreaAt || l.What == What.Level && l.Name == c.Name && l.Level <= c.Level) return true;
            return IsPoint(l) && l.What != What.Points && ((c.PointsFrom == Sources.Pob || c.PointsFrom == Sources.Screen) && c.PointsAt > l.At || c.Points.TryGetValue(l.Id, out t) && t > l.At || c.Refunds.TryGetValue(l.Id, out t) && t > l.At);
        }
        /// <summary>k.Then is what the log says. Only something newer than the log's word about a point may differ. A level never falls.</summary>
        void Fix(LookBack k, List<string> said)
        {
            Character c = k.Who, x = k.Then; int plus = 0, less = 0; DateTime t;
            if (c.Level < x.Level) { said.Add("level " + c.Level + " is " + x.Level); c.Level = x.Level; c.LevelAt = x.LevelAt; } if (c.Area != x.Area || c.Seed != x.Seed) { said.Add("area " + c.Area + " is " + x.Area); c.Area = x.Area; c.AreaLevel = x.AreaLevel; c.Seed = x.Seed; c.AreaAt = x.AreaAt; }
            if (c.QuestPoints != x.QuestPoints || c.SetPoints != x.SetPoints) { said.Add("quest points " + c.QuestPoints + "+" + c.SetPoints + " are " + x.QuestPoints + "+" + x.SetPoints); c.QuestPoints = x.QuestPoints; c.SetPoints = x.SetPoints; }
            foreach (KeyValuePair<string, DateTime> p in x.Points) if (!c.Points.ContainsKey(p.Key) && !(c.Refunds.TryGetValue(p.Key, out t) && t > p.Value)) { c.Points[p.Key] = p.Value; c.Refunds.Remove(p.Key); plus++; }
            foreach (string id in new List<string>(c.Points.Keys)) if (!x.Points.ContainsKey(id) && x.Refunds.TryGetValue(id, out t) && t >= c.Points[id]) { Back(c, id, t); less++; }
            if (plus > 0) said.Add(plus == 1 ? "1 point added" : plus + " points added"); if (less > 0) said.Add(less == 1 ? "1 point taken off" : less + " points taken off"); if (x.PointsAt > c.PointsAt) { c.PointsAt = x.PointsAt; c.PointsFrom = x.PointsFrom; } if (x.Seen > c.Seen) c.Seen = x.Seen; if (said.Count > 0) { k.More.Look = more[c].Look; more[c] = k.More; Check(c); }      // a line that comes in late has turned the times back
        }

        // ---- going on later -----------------------------------------------------------------------------------------

        long at, seen, first; DateTime when; string last = ""; List<string> same = new List<string>(), left; bool again;      // at, when, last: place, time and print of the last line taken. seen: place of the last line looked at in this file. first: where reading began, nothing before it can be missing. same: prints of all lines taken in its second. left: those that haven't come again yet

        /// <summary>Where to go on reading this log: right after the last line taken, if it still stands there. Otherwise 0.</summary>
        public long LogAt(string path)
        {
            Again(); if (at <= 0) return 0;
            try
            {
                using (FileStream f = GameLog.Open(path))
                {
                    if (f.Length < at) return 0; byte[] b = new byte[(int)Math.Min(at, 4096)]; f.Position = at - b.Length; int have = 0, n; while (have < b.Length && (n = f.Read(b, have, b.Length - have)) > 0) have += n;
                    if (have < 2 || b[have - 1] != 10) return 0; int from = Array.LastIndexOf(b, (byte)10, have - 2) + 1; LogLine l = GameLog.Meaning(Encoding.UTF8.GetString(b, from, have - from)); if (l == null || Print(l) != last) return 0;
                    again = false; seen = first = at; wanted = true; From(at); if (now != null) Base(now.Who, at); return at;
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { } return 0;
        }
        void Again() { basis = null; from = -1; ends.Clear(); seen = first = 0; again = true; left = same.Count > 0 ? new List<string>(same) : null; }
        static string Print(LogLine l) { return Key(l.What + "|" + l.At.Ticks + "|" + l.Name + "|" + l.Class + "|" + l.Level + "|" + l.Count + "|" + l.Seed + "|" + l.Id + "|" + l.WeaponSet); }
        /// <summary>Was this line taken before? If not, it is the last one now.</summary>
        bool Had(LogLine l)
        {
            if (l.End <= 0) return false; string p = Print(l); if (!again && l.End <= at) Again(); long prev = seen; seen = l.End;                  // reading has started again from the front
            if (again)
            {
                if (l.End == at && p == last) { again = false; return true; }                            // the same file, and this is where it stopped
                if (l.At < when || l.At == when && (left == null || left.Remove(p))) return true; again = false;
            }
            if (l.At != when) same.Clear(); same.Add(p); when = l.At; before = prev; at = l.End; last = p; return false;
        }

        public Roster(string folder)                                        // folder: ...\characters, one .json each (Character.Read / Write)
        {
            Game.NodeOf(0); Game.AreaOf("");                                 // unpacked here and not at the first line, on the window's thread
            dir = Journal.Folder = folder; stateFile = Path.Combine(dir, "roster.state"); HashSet<string> files = new HashSet<string>();
            try { Directory.CreateDirectory(dir); foreach (string f in Directory.GetFiles(dir)) if (f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) files.Add(f); else if (f.EndsWith(".json.bak", StringComparison.OrdinalIgnoreCase)) files.Add(f.Substring(0, f.Length - 4)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (string f in files)
            {
                Character c = Load(f, Character.Read); if (c == null || c.Name.Length == 0 || Find(c.Name) != null) continue; c.Mine = true; All.Add(c); lines[c] = new List<LogLine>(); more[c] = new More { Gap = true, Hole = !c.PointsWhole }; if (c.Area.Length > 0) more[c].Been[c.Area] = c.Seed; if (c.Seen > when) when = c.Seen;
            }
            All.Sort(delegate(Character a, Character b) { return b.Seen.CompareTo(a.Seen); }); object o = Load(stateFile, Json.Parse); if (o != null) Restore(o); Again();      // without it: go on after the newest thing a character knows
            if (All.Count > 0) { Current = All[0]; shown = Current.Name; Sure = now != null && now.Who == Current && now.Sure && !now.Over; }
        }
        /// <summary>The file, or the one before it when it is broken.</summary>
        static T Load<T>(string file, Func<string, T> read) where T : class
        {
            foreach (string f in new string[] { file, file + ".bak" }) try { if (File.Exists(f)) return read(File.ReadAllText(f, Encoding.UTF8)); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (FormatException) { } return null;
        }
        void Restore(object o)
        {
            long.TryParse(Json.Str(o, "at"), out at); when = Json.Time(o, "when"); last = Json.Str(o, "last"); same = Json.Strings(o, "same"); foreach (string k in Json.Strings(o, "others")) others.Add(k); foreach (KeyValuePair<string, DateTime> p in Times(Json.Map(o, "forgotten"))) forgotten[p.Key] = p.Value;
            int n = 0; foreach (KeyValuePair<string, object> p in Json.Map(o, "characters"))
            {
                Character f = Character.Read(Json.Write(Json.Map(p.Value, "facts"))), c = Find(p.Key); if (c == null) { c = f; c.Name = p.Key; c.Mine = true; All.Add(c); lines[c] = new List<LogLine>(); }
                else Facts(f, c, c.PointsFrom != Sources.Log && c.PointsAt > f.PointsAt); more[c] = ReadMore(Json.Map(p.Value, "more")); All.Remove(c); All.Insert(n++, c);       // in the order they were in
            }
            foreach (KeyValuePair<string, object> p in Json.Map(o, "names")) maybes[p.Key] = new Maybe { Class = Json.Str(p.Value, "class"), Level = Json.Int(p.Value, "level"), Ups = Json.Int(p.Value, "ups"), Took = Json.Yes(p.Value, "took"), Here = Json.Yes(p.Value, "here"), Proven = Json.Yes(p.Value, "proven"), Died = Json.Time(p.Value, "died") };
            object s = Json.Map(o, "now"); if (!Json.Has(s, "since")) return;
            now = new Session { Since = Json.Time(s, "since"), Who = Find(Json.Str(s, "who")), Sure = Json.Yes(s, "sure"), Firm = Json.Yes(s, "firm"), Named = Json.Yes(s, "named"), Made = Json.Yes(s, "made"), Start = Json.Yes(s, "start"), Over = Json.Yes(s, "over"), Place = Json.Has(s, "place") ? ReadLine(Json.Map(s, "place")) : null };
            foreach (object x in Json.List(s, "facts")) now.Facts.Add(ReadLine(x)); if (Json.Has(s, "before")) { now.Before = Character.Read(Json.Write(Json.Map(s, "before"))); now.BeforeMore = ReadMore(Json.Map(s, "beforeMore")); }
            if (now.Who == null) now.Sure = now.Firm = now.Named = now.Made = false; else if (!now.Firm && now.Before == null) Play(now.Who);
        }
        string State()
        {
            Out o = new Out().Put("format", 1).Put("at", at.ToString(En)).Put("when", when).Put("last", last).Put("same", same).Put("others", new List<string>(others)).Put("forgotten", Times(forgotten)), cs = new Out(), names = new Out();
            foreach (Character c in All) if (c.Mine) cs[c.Name] = new Out().Put("facts", WriteFacts(c)).Put("more", WriteMore(more[c]));
            foreach (KeyValuePair<string, Maybe> p in maybes) names[p.Key] = new Out().Put("class", p.Value.Class).Put("level", p.Value.Level).Put("ups", p.Value.Ups).Put("took", p.Value.Took).Put("here", p.Value.Here).Put("proven", p.Value.Proven).Put("died", p.Value.Died);
            if (now != null)
            {
                bool his = now.Who != null && now.Who.Mine; Out s = new Out().Put("since", now.Since).Put("who", his ? now.Who.Name : "").Put("sure", now.Sure).Put("firm", now.Firm).Put("named", now.Named).Put("made", now.Made).Put("start", now.Start).Put("over", now.Over); if (now.Place != null) s.Put("place", WriteLine(now.Place));
                List<object> facts = new List<object>(); foreach (LogLine f in now.Facts) facts.Add(WriteLine(f)); s.Put("facts", facts); if (his && now.Before != null) { s["before"] = Json.Parse(now.Before.Write()); s.Put("beforeMore", WriteMore(now.BeforeMore)); } o["now"] = s;
            }
            return Json.Write(o.Put("characters", cs).Put("names", names));
        }
        static readonly CultureInfo En = CultureInfo.InvariantCulture;
        static Out WriteLine(LogLine f) { return new Out().Put("what", f.What.ToString()).Put("at", f.At).Put("id", f.Id).Put("level", f.Level).Put("count", f.Count).Put("seed", f.Seed == 0 ? "" : f.Seed.ToString(En)).Put("set", f.WeaponSet).Put("name", f.What == What.Talk ? f.Name : ""); }
        static LogLine ReadLine(object x) { What w; Enum.TryParse(Json.Str(x, "what"), out w); long seed; long.TryParse(Json.Str(x, "seed"), out seed); return new LogLine { What = w, At = Json.Time(x, "at"), Id = Json.Str(x, "id"), Level = Json.Int(x, "level"), Count = Json.Int(x, "count"), Seed = seed, WeaponSet = Json.Yes(x, "set"), Name = Json.Str(x, "name") }; }
        static Out Times(Dictionary<string, DateTime> d) { Out o = new Out(); foreach (KeyValuePair<string, DateTime> p in d) o[p.Key] = Json.Time(p.Value); return o; }
        static Dictionary<string, DateTime> Times(Dictionary<string, object> o) { Dictionary<string, DateTime> d = new Dictionary<string, DateTime>(); foreach (string k in o.Keys) d[k] = Json.Time(o, k); return d; }
        static Out WriteMore(More m) { Out b = new Out(); foreach (KeyValuePair<string, long> p in m.Been) b[p.Key] = (double)p.Value; return new Out().Put("been", b).Put("class", m.Class).Put("level", m.Level).Put("look", m.Look).Put("town", m.Town).Put("home", m.Home).Put("gap", m.Gap).Put("hole", m.Hole).Put("air", m.Air).Put("click", Times(m.Click)).Put("clickAt", m.ClickAt).Put("path", m.Path).Put("many", Times(m.Many)); }
        static More ReadMore(object o) { Dictionary<string, long> b = new Dictionary<string, long>(); foreach (string k in Json.Map(o, "been").Keys) b[k] = (long)Json.Num(Json.Map(o, "been"), k); return new More { Been = b, Class = Json.Str(o, "class"), Level = Json.Int(o, "level"), Look = Json.Int(o, "look"), Town = Json.Str(o, "town"), Home = Json.Str(o, "home"), Gap = Json.Yes(o, "gap"), Hole = Json.Yes(o, "hole"), Air = Json.Yes(o, "air"), Click = Times(Json.Map(o, "click")), ClickAt = Json.Time(o, "clickAt"), Path = Json.Yes(o, "path"), Many = Times(Json.Map(o, "many")) }; }
        /// <summary>What comes from the log, with the names Character.Read knows.</summary>
        static Out WriteFacts(Character c)
        {
            return new Out().Put("class", c.Class).Put("level", c.Level).Put("levelAt", c.LevelAt).Put("area", c.Area).Put("areaLevel", c.AreaLevel).Put("seed", c.Seed == 0 ? "" : c.Seed.ToString(En)).Put("areaAt", c.AreaAt).Put("seen", c.Seen).Put("points", Times(c.Points)).Put("refunds", Times(c.Refunds))
                .Put("questPoints", c.QuestPoints).Put("setPoints", c.SetPoints).Put("pointsAt", c.PointsAt).Put("pointsFrom", c.PointsFrom).Put("pointsWhole", c.PointsWhole);
        }
        /// <summary>Copies what comes from the log. import: his points are from somewhere else and newer.</summary>
        static void Facts(Character from, Character to, bool import)
        {
            to.Class = from.Class; to.Level = from.Level; to.LevelAt = from.LevelAt; to.Area = from.Area; to.AreaLevel = from.AreaLevel; to.Seed = from.Seed; to.AreaAt = from.AreaAt; to.Seen = from.Seen; to.QuestPoints = from.QuestPoints; to.SetPoints = from.SetPoints; if (import) return;
            to.Points = new Dictionary<string, DateTime>(from.Points); to.Refunds = new Dictionary<string, DateTime>(from.Refunds); to.PointsAt = from.PointsAt; to.PointsFrom = from.PointsFrom; to.PointsWhole = from.PointsWhole;
        }
        static Character Clone(Character c) { return Character.Read(c.Write()); }

        // ---- files --------------------------------------------------------------------------------------------------

        readonly string dir, stateFile; readonly Dictionary<Character, string> written = new Dictionary<Character, string>();
        public void Save(Character c) { Write(c); if (dirty) SaveState(); }
        /// <summary>Writes only what has changed, and doesn't wait for the disk. Meant to be called after each batch of lines and at the end.</summary>
        public void SaveAll() { foreach (Character c in All) Write(c); if (dirty) SaveState(); }
        /// <summary>Waits until everything is on the disk.</summary>
        public void Finish() { Disk.Wait(); }
        void Write(Character c) { if (!c.Mine || !more.ContainsKey(c)) return; if (Disk.Failed) { Disk.Failed = false; written.Clear(); } string s = c.Write(), old; if (written.TryGetValue(c, out old) && old == s) return; written[c] = s; Disk.Put(FileOf(c.Name), s); dirty = true; }
        void SaveState() { dirty = false; Disk.Put(stateFile, State()); }
        void Delete(string name) { Disk.Put(FileOf(name), null); }
        string FileOf(string name) { return Path.Combine(dir, Disk.Name(name) + ".json"); }
    }
}
