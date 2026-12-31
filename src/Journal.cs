using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BuildGuide
{
    /// <summary>
    /// One readable file per own character, characters\NAME-journal.txt: what changed, when, and how the program knows it. So a mistake can be found later, and the player can see that nothing was missed.
    /// Write may be called from everywhere: it never throws and never waits for the disk. A character without a name yet waits until he has one, and somebody who may be another player gets no file.
    /// </summary>
    static class Journal
    {
        public sealed class Entry { public DateTime At; public string Text = "", Source = ""; }
        sealed class Book { public readonly List<Entry> Entries = new List<Entry>(); public readonly StringBuilder Waiting = new StringBuilder(); }
        const int Kept = 200;                                               // so many entries stay in memory for the overlay
        static readonly ConditionalWeakTable<Character, Book> books = new ConditionalWeakTable<Character, Book>(); static readonly object gate = new object();
        public static string Folder = "";                                   // ...\characters, set by Roster. "": nothing is written
        /// <summary>Where one line about a correction goes besides the journal. App: Program.Say.</summary>
        [ThreadStatic] public static bool Silent;                          // while a repaired build is tried out with a made-up character
        public static Action<string> Diary;

        /// <summary>One change. source: one of Sources, or in a few words how the program knows ("check", "picture").</summary>
        public static void Write(Character c, string text, string source) { Write(c, text, source, DateTime.Now); }
        /// <summary>at: for lines of the log their own time.</summary>
        public static void Write(Character c, string text, string source, DateTime at)
        {
            if (Silent || c == null || string.IsNullOrEmpty(text)) return; text = text.Replace('\r', ' ').Replace('\n', ' ');
            lock (gate)
            {
                Book b = books.GetOrCreateValue(c); b.Entries.Add(new Entry { At = at, Text = text, Source = source ?? "" }); if (b.Entries.Count > Kept * 2) b.Entries.RemoveRange(0, Kept); b.Waiting.Append(at.ToString("yyyy-MM-dd HH:mm:ss")).Append("  ").Append(text); if (!string.IsNullOrEmpty(source)) b.Waiting.Append("  [").Append(source).Append(']'); b.Waiting.Append("\r\n");
                if (Folder.Length > 0 && c.Mine && c.Name.Length > 0 && c.Name != Roster.NewName) { Disk.Add(FileOf(c.Name), b.Waiting.ToString()); b.Waiting.Length = 0; }
            }
        }
        /// <summary>The last changes, newest first.</summary>
        public static List<Entry> Last(Character c, int n) { List<Entry> r = new List<Entry>(); Book b; lock (gate) if (c != null && books.TryGetValue(c, out b)) for (int i = b.Entries.Count - 1; i >= 0 && r.Count < n; i--) r.Add(b.Entries[i]); return r; }
        public static string FileOf(string name) { return Path.Combine(Folder, Disk.Name(name) + "-journal.txt"); }
        public static void Say(string text) { Action<string> d = Diary; if (d != null) try { d(text); } catch (Exception) { } }
    }

    /// <summary>
    /// new-lines.txt in the user folder: every kind of line in the game's log that the program doesn't know, once, with the first time and how often. The next version can learn from it.
    /// Nobody's chat and nobody's name may get in here. So a line of the form "Word: text" is left out (local chat looks like that), a number becomes #, a text in quotes, a path or a link becomes three dots,
    /// and every word that isn't one of the game's own words or a common English one becomes &lt;name&gt;.
    /// </summary>
    sealed class NewLines
    {
        sealed class Kind { public DateTime At; public int Count; public string Text; }
        const int System = 200, Engine = 100;                                // so many kinds at most: messages to the player, lines of the engine
        readonly string file; readonly Dictionary<string, Kind> kinds = new Dictionary<string, Kind>(); readonly Dictionary<ulong, Kind> seen = new Dictionary<ulong, Kind>(); HashSet<string> words; bool changed; DateTime saved = DateTime.UtcNow; int system, engine;

        public NewLines(string folder)
        {
            file = Path.Combine(folder, "new-lines.txt"); try { if (File.Exists(file)) foreach (string l in File.ReadAllLines(file, Encoding.UTF8)) { Match m = Regex.Match(l, @"^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d) +(\d+)  (.+)$"); DateTime t; int n; if (m.Success && int.TryParse(m.Groups[2].Value, out n) && DateTime.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) New(m.Groups[3].Value, t).Count = n; } } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        Kind New(string text, DateTime at) { Kind k; if (kinds.TryGetValue(text, out k)) return k; if (text[0] == ':' ? system >= System : engine >= Engine) return null; if (text[0] == ':') system++; else engine++; return kinds[text] = new Kind { At = at, Text = text }; }

        /// <summary>One line the program doesn't know, still as bytes. The same text with other numbers is found again without making it a string.</summary>
        public void Add(byte[] b, int from, int text, int to) { lock (kinds) Count(b, from, text, to); }
        void Count(byte[] b, int from, int text, int to)
        {
            ulong h = 14695981039346656037; for (int i = text; i < to; i++) if (b[i] < '0' || b[i] > '9') h = (h ^ b[i]) * 1099511628211; Kind k;
            if (!seen.TryGetValue(h, out k)) { DateTime t; string s = Of(Encoding.UTF8.GetString(b, text, Math.Min(to - text, 400))); if (seen.Count > 20000) seen.Clear(); seen[h] = k = s == null || !GameLog.Stamp(b, from, out t) ? null : New(s, t); } if (k != null) { k.Count++; changed = true; }
        }
        /// <summary>The kind of a line, or null when it may be chat.</summary>
        string Of(string s)
        {
            if (words == null) Learn(); bool message = s.StartsWith(": ", StringComparison.Ordinal); if (!message) { if (s.Length == 0 || !char.IsLetter(s[0])) return null; int c = s.IndexOf(": ", StringComparison.Ordinal); if (c > 0 && (s.IndexOf(' ') >= c || Voices.Is(s.Substring(0, c)))) return null; Match a = Regex.Match(s, "^Achie?vement stored: [A-Za-z0-9]+$"); if (a.Success) return Regex.Replace(s, @"\d+", "#"); }
            s = Regex.Replace(s, "\"[^\"]*\"|(?<=^|[ (=])'[^']*'(?=$|[ ).,;])", "…"); s = Regex.Replace(s, @"\S*(?:://|\\|/|::)\S*", "…");
            s = Regex.Replace(s, @"[\w’']*[^\W\d][\w’']*", delegate(Match m) { string w = m.Value; return w.Length > 23 || words.Contains(w.Replace("’", "'").ToLowerInvariant()) ? w : "<name>"; }); s = Regex.Replace(s, @"\d+(?:[.,:]\d+)*", "#"); s = Regex.Replace(s, "<name>(?:[ ,-]*<name>)+", "<name>"); s = s.Trim(); return s.Length > 160 ? s.Substring(0, 160) : s.Length < 3 ? null : s;      // no name is longer than 23 letters
        }
        const string Common = "a about access accept accepted achievement achievements activating active afk age ago all allow allowed already an and any anybody are area ascendancy ascension at autoreply back be because been before bench benches bonus boss bug but by can cancel cancelled cannot can't caught change changed changes character characters chat choose claim clear click client closer collected complete completed connect connected connection cost couldn't crafting create created currency current currently cursor day days deaths decline declined delete destroyed did didn't died disabled disconnect disconnected display displays do does doesn't don't done door doors down each effect enabled ended english enough enter entered entrance error exist expired failed far filter find finished first for found free friend friends from full game get given go gold guild has have he help her here hidden hideout him his hour hours how id identified if ignore ignored imported in increase instance instances into invalid invite invited is isn't it it's item items its join joined just key keys kill killed kills known language last latency leader league leave left less letter level levels list local lock locked login long lost made map maps market may me message messages minute minutes mission mod mode modify mods more most move moved must my name name's need new next no none not nothing now number object of off offer ok old on once one online only open opened or other others our out over own owner page party passive passives pay people permanent place placed played player player's players please point points portal portals purchase quest quests ready realm reached receive received reclaimed remaining removed renamed request requested required requires reset restore returned revealed reward room run save saved second seconds seems sell send sent server set she should skill skills slot slots so some someone space specified stack stands stash started state still stored store strongbox success successfully sure tab take taken tall template than thank that the their them then there these they this those time times to too trade trader trial try turn unable unknown unlock unlocked until up use used valid vote wait waiting waystone waypoint was we were what when where which while who will with within without won't world wrong yes yet you your yourself";
        /// <summary>The words of the game itself: passives, areas, gems, items.</summary>
        void Learn()
        {
            words = new HashSet<string>(Common.Split(' ')); foreach (string n in new string[] { "tree", "areas", "gems", "items" }) { string t = Game.Text(n) ?? ""; int i = 0; while (i < t.Length) { if (!char.IsLetter(t[i])) { i++; continue; } int a = i; while (i < t.Length && (char.IsLetter(t[i]) || t[i] == '\'' && i + 1 < t.Length && char.IsLetter(t[i + 1]))) i++; words.Add(t.Substring(a, i - a).ToLowerInvariant()); } }
        }
        /// <summary>Only when there is something new, and at most once a minute unless it has to be now.</summary>
        public void Save(bool atOnce)
        {
            List<Kind> l; lock (kinds) { if (!changed || !atOnce && (DateTime.UtcNow - saved).TotalSeconds < 60) return; changed = false; saved = DateTime.UtcNow; l = new List<Kind>(); foreach (Kind k in kinds.Values) l.Add(new Kind { At = k.At, Count = k.Count, Text = k.Text }); } l.Sort(delegate(Kind a, Kind b) { int c = (a.Text[0] == ':' ? 0 : 1) - (b.Text[0] == ':' ? 0 : 1); return c != 0 ? c : a.At.CompareTo(b.At); });
            StringBuilder s = new StringBuilder("Lines in the game's log that Build Guide doesn't know yet: first time, how often, what kind. No chat, no names of players: # is a number, <name> a word that could be a name.\r\n"); foreach (Kind k in l) s.Append(k.At.ToString("yyyy-MM-dd HH:mm:ss")).Append(k.Count.ToString().PadLeft(8)).Append("  ").Append(k.Text).Append("\r\n"); Disk.Put(file, s.ToString());
        }
    }

    /// <summary>Writes files on a thread of its own, one after the other, so that a slow disk never holds up the window. The program doesn't end before that thread is done.</summary>
    static class Disk
    {
        sealed class Job { public string File, Text; public bool More; }
        const int Big = 1 << 20;                                            // a file that only grows loses its older half here
        static readonly List<Job> jobs = new List<Job>(); static bool busy; public static volatile bool Failed;      // Failed: something couldn't be written, whoever has it writes it again
        static Disk() { AppDomain.CurrentDomain.ProcessExit += delegate { Wait(); }; }

        /// <summary>Writes the whole file. text null: deletes it.</summary>
        public static void Put(string file, string text) { lock (jobs) { jobs.RemoveAll(delegate(Job j) { return j.File == file; }); jobs.Add(new Job { File = file, Text = text }); Begin(); } }
        /// <summary>Writes something at the end of the file.</summary>
        public static void Add(string file, string text) { lock (jobs) { Job j = jobs.Find(delegate(Job x) { return x.File == file; }); if (j != null && j.Text != null) j.Text += text; else jobs.Add(new Job { File = file, Text = text, More = true }); Begin(); } }
        static void Begin() { if (busy) return; busy = true; Thread t = new Thread(Work); t.Name = "save"; t.Start(); }
        /// <summary>Waits until everything is on the disk.</summary>
        public static void Wait() { lock (jobs) while (busy) if (!Monitor.Wait(jobs, 3000)) return; }
        static void Work()
        {
            while (true)
            {
                Job j; lock (jobs) { if (jobs.Count == 0) { busy = false; Monitor.PulseAll(jobs); return; } j = jobs[0]; jobs.RemoveAt(0); }
                int i = 0; while (!Do(j)) { if (++i == 20) { Failed |= !j.More; break; } Thread.Sleep(100); }       // a virus scanner may hold the file for a moment
            }
        }
        /// <summary>First the new file, whole and really on the disk, then it takes the place of the old one. That one stays as .bak.</summary>
        static bool Do(Job j)
        {
            try
            {
                if (j.Text == null) { File.Delete(j.File); File.Delete(j.File + ".bak"); return true; } byte[] b = Encoding.UTF8.GetBytes(j.Text);
                if (j.More) { using (FileStream f = new FileStream(j.File, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { f.Write(b, 0, b.Length); if (f.Length <= Big) return true; } try { Shorten(j.File); } catch (IOException) { } catch (UnauthorizedAccessException) { } return true; }      // it is written: if only the shortening fails, the next one does it
                string t = j.File + ".new"; using (FileStream f = new FileStream(t, FileMode.Create, FileAccess.Write)) { f.Write(b, 0, b.Length); f.Flush(true); } if (File.Exists(j.File)) File.Replace(t, j.File, j.File + ".bak"); else File.Move(t, j.File); return true;
            }
            catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        static void Shorten(string file)
        {
            byte[] b = File.ReadAllBytes(file); int from = Array.IndexOf(b, (byte)10, b.Length / 2) + 1; string t = file + ".new"; using (FileStream f = new FileStream(t, FileMode.Create, FileAccess.Write)) f.Write(b, from, b.Length - from); File.Delete(file); File.Move(t, file);
        }
        /// <summary>A name as Windows can use it for a file. CON, COM1 and so on are devices, not files.</summary>
        public static string Name(string name)
        {
            string s = name; foreach (char x in Path.GetInvalidFileNameChars()) s = s.Replace(x, '_'); string u = s.ToUpperInvariant(); bool device = u == "CON" || u == "PRN" || u == "AUX" || u == "NUL" || u.Length == 4 && (u.StartsWith("COM", StringComparison.Ordinal) || u.StartsWith("LPT", StringComparison.Ordinal));
            return s != name || device || s.EndsWith(".", StringComparison.Ordinal) || s.EndsWith(" ", StringComparison.Ordinal) ? s.TrimEnd('.', ' ') + "_" + Roster.Key(name).Substring(0, 6) : s;
        }
    }
}
