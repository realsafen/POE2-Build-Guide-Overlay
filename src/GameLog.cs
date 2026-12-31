using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace BuildGuide
{
    /// <summary>
    /// Reads the game's own log file: first what is already there, then every new line as it is written. Most lines, chat too, are dropped while they
    /// are still bytes, so a log of 500 MB costs seconds and no memory. The file is only read, and shared with everybody.
    /// </summary>
    sealed class GameLog : IDisposable
    {
        const int Block = 1 << 20;            // read 1 MB at a time
        /// <summary>So many milliseconds between two looks for new lines: 50 while he plays, more when nobody needs them that fast.</summary>
        public int Poll { get { return poll; } set { poll = value; } } volatile int poll = 50;
        /// <summary>For how long nobody had looked when the newest lines were found: they are at most that much older.</summary>
        public double Gap { get { return gap; } } double gap; long lookedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        public GameLog(string path, long from) { Path = path; position = Math.Max(0, from); }       // from: where to go on reading (bytes), 0 = from the beginning
        public readonly string Path; public long Position { get { return Interlocked.Read(ref position); } }       // everything before it has been handed out
        /// <summary>"" when all is well, otherwise what is wrong in one short sentence.</summary>
        public string State { get { return state; } }
        /// <summary>Raised on a background thread. The list holds only lines that matter, in order. live: they were written just now, not found in the old part.</summary>
        public event Action<List<LogLine>, bool> Lines;
        /// <summary>Raised once, when the old part has been read (or there is none).</summary>
        public event Action CaughtUp;
        long position, end; volatile bool stop; volatile string state = ""; bool caught; byte[] tail = new byte[0];      // tail: the last bytes read, they end at `end`

        // ---- how the log is doing, for the page "What I see" ----
        /// <summary>App says whether the game is running. When the log stays silent then, another one is looked for, and after ten minutes the player is told.</summary>
        public bool GameRuns { get { return runs; } set { runs = value; } }
        /// <summary>Folder for new-lines.txt, set before Start. "": it isn't written.</summary>
        public string Folder = "";
        /// <summary>The time in the newest line, in the newest area line and in the newest line about points. MinValue: none seen yet.</summary>
        public DateTime LastLineAt { get { return new DateTime(Interlocked.Read(ref lineAt)); } } public DateTime LastAreaAt { get { return new DateTime(Interlocked.Read(ref areaAt)); } } public DateTime LastPointAt { get { return new DateTime(Interlocked.Read(ref pointAt)); } }
        /// <summary>How many lines have been read since the start, and how many of them mattered.</summary>
        public long LinesRead { get { return Interlocked.Read(ref read); } } public long LinesUsed { get { return Interlocked.Read(ref used); } }
        /// <summary>Another log that is written while this one is silent, or null. App should follow it, unless the player chose this one himself.</summary>
        public string Newer { get { return newer; } }
        /// <summary>The game writes what NPCs say into its log (option "Output Dialogue To Chat"). With the option on, a voice comes after 6 new campaign areas at the latest (two whole campaigns), so 8 without one mean that it is off.</summary>
        public bool TalkOn { get { return heard && silent < 8; } } public bool TalkOff { get { return silent >= 8; } } public int SilentAreas { get { return silent; } }
        /// <summary>When he said that he switched the option on: only what comes after that means something, voices and silence.</summary>
        public DateTime TalkSince { set { if (value.Ticks == Interlocked.Read(ref talkSince)) return; Interlocked.Exchange(ref talkSince, value.Ticks); silent = 0; heard = false; } }
        /// <summary>One line for the diary.</summary>
        public string Report() { Func<DateTime, string> t = delegate(DateTime x) { return x == DateTime.MinValue ? "never" : x.ToString("dd MMM HH:mm:ss", CultureInfo.InvariantCulture); }; return LinesRead + " lines read, " + LinesUsed + " used. Last line " + t(LastLineAt) + ", area " + t(LastAreaAt) + ", point " + t(LastPointAt) + ". Voices " + (TalkOn ? "on" : TalkOff ? "off" : "not heard yet") + (State.Length > 0 ? ". " + State : ""); }
        volatile bool runs, heard, inGame, away; volatile int silent; volatile string newer; long lineAt, areaAt, pointAt, read, used, since, talkSince; readonly HashSet<string> places = new HashSet<string>(); volatile NewLines unknown; internal double Minute = 60;       // since: lines without a known one. away: the game's window isn't in front. Minute: in seconds, tests make it shorter

        public void Start() { Thread t = new Thread(Work); t.IsBackground = true; t.Name = "game log"; t.Start(); }
        public void Dispose() { stop = true; NewLines n = unknown; if (n != null) n.Save(true); }

        void Work()
        {
            byte[] b = new byte[Block]; int failed = 0; if (Folder.Length > 0) unknown = new NewLines(Folder);
            while (!stop)
            {
                try { using (FileStream f = Open(Path)) { if (failed > 0) state = ""; failed = 0; Follow(f, b); } }
                catch (FileNotFoundException) { state = "The game hasn’t written its log file yet."; position = end = 0; Caught(); } catch (DirectoryNotFoundException) { state = "The game’s log folder isn’t there."; position = end = 0; Caught(); }
                catch (IOException) { state = "The log file can’t be read right now."; } catch (UnauthorizedAccessException) { state = "Windows doesn’t let me read the log file."; }
                if (state.Length > 0 && ++failed == 8) Caught(); for (int i = 0; i < 5 && !stop; i++) Thread.Sleep(Poll);      // nobody waits longer than two seconds for a locked file
            }
        }
        void Caught() { if (caught) return; caught = true; Action h = CaughtUp; if (h != null) h(); }
        public static FileStream Open(string path) { return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1); }

        /// <summary>Reads to the end and then waits for more. Comes back when the name leads to another file, or the file was cut: then it starts again from the front. Roster drops what it already had.</summary>
        void Follow(FileStream f, byte[] b)
        {
            long at = Ends(f) && f.Length >= position ? position : 0; int have = 0, quiet = 0; end = at; tail = new byte[0];      // b[0..have) is the beginning of a line that isn't finished, it starts at `at`
            bool live = caught && f.Length - at < 262144;      // a big file that turns up later is an old log
            if (at > 0 && !heard && silent == 0) LookBack(f, at, b); DateTime changed = DateTime.UtcNow, looked = changed;
            while (!stop)
            {
                long size = f.Length; gap = Speed.Since(lookedAt); lookedAt = System.Diagnostics.Stopwatch.GetTimestamp();
                if (size == end)
                {
                    live = true; if (!caught) { if (unknown != null) unknown.Save(true); Caught(); } if (++quiet % 10 == 0 && !File.Exists(Path) || quiet % 40 == 0 && !Same()) { position = end = 0; return; }      // deleted: Windows may only let a new one be made once nobody holds the old one
                    if (quiet % 20 == 0) { if (unknown != null) unknown.Save(false); if (Silent(changed, ref looked)) return; }
                    Thread.Sleep(Poll); continue;
                }
                if (!Ends(f)) { position = end = 0; return; }
                quiet = 0; changed = DateTime.UtcNow; newer = null; f.Position = end; int n = f.Read(b, have, b.Length - have); if (n <= 0) continue; have += n; end += n;
                tail = new byte[Math.Min(64, have)]; Buffer.BlockCopy(b, have - tail.Length, tail, 0, tail.Length);
                List<LogLine> found = new List<LogLine>(); int from = 0, to, last = -1;
                while ((to = Array.IndexOf(b, (byte)10, from, have - from)) >= 0)
                {
                    int text; LogLine l = Look(b, from, to, out text); read++; if (text > 0) last = from; if (l == null) { since++; if (text > 0) Strange(b, from, text, to); } else { l.End = at + to + 1; found.Add(l); used++; since = 0; Note(l); } from = to + 1;
                }
                DateTime t; if (last >= 0 && Stamp(b, last, out t)) Interlocked.Exchange(ref lineAt, t.Ticks); state = since > 5000 ? "The log grows, but I don’t know its lines. The game may write it in a new way." : "";      // 1285 is the most that ever came in a row
                if (from == 0 && have == b.Length) from = have;         // no line that matters is that long
                have -= from; at += from; if (have > 0 && from > 0) Buffer.BlockCopy(b, from, b, 0, have);
                Action<List<LogLine>, bool> h = Lines; if (found.Count > 0 && h != null) h(found, live); Interlocked.Exchange(ref position, at); if (caught && unknown != null) unknown.Save(false);
            }
        }
        /// <summary>Nothing new at the moment. Does the game write somewhere else? True: open the file again, in case Windows has shown the wrong one.</summary>
        bool Silent(DateTime changed, ref DateTime looked)
        {
            DateTime now = DateTime.UtcNow; double m = (now - changed).TotalSeconds / Minute; if (!runs || m < 1) { newer = null; if (since <= 5000) state = ""; return false; }
            if ((now - looked).TotalSeconds >= Minute)
            {
                looked = now; string other = Found(); newer = other != null && !string.Equals(System.IO.Path.GetFullPath(other), System.IO.Path.GetFullPath(Path), StringComparison.OrdinalIgnoreCase) && File.GetLastWriteTimeUtc(other) > File.GetLastWriteTimeUtc(Path) ? other : null; if (m >= 10 && !Same()) return true;
            }
            if (newer != null) state = "The game writes into another log: " + newer; else if (since <= 5000) state = m >= 10 && !away ? "The game runs, but its log has been silent for more than 10 minutes." : ""; return false;      // in front of the game something comes at least every 15 minutes: then it says that he is away
        }
        internal Func<string> Found = Find;
        void Note(LogLine l)
        {
            if (l.What == What.Open) inGame = away = false; else if (l.What == What.Talk) { if (l.Name.Length > 0 && l.At.Ticks >= Interlocked.Read(ref talkSince)) { heard = true; silent = 0; } } else if ((l.What == What.Take || l.What == What.Refund) && Game.NodeOf(l.Id) != null || l.What == What.RefundAll || l.What == What.Points) Interlocked.Exchange(ref pointAt, l.At.Ticks);
            else if (l.What == What.Area) { inGame = true; Interlocked.Exchange(ref areaAt, l.At.Ticks); Game.Area a = Game.AreaOf(l.Id); if (a != null && a.Kind == "campaign" && places.Add(l.Id + l.Seed) && l.At.Ticks >= Interlocked.Read(ref talkSince)) silent++; if (places.Count > 2000) places.Clear(); }
        }
        /// <summary>A line that doesn't matter. Is it a voice, or "[WINDOW] Lost focus"? And do we know this kind of line? Chat ends here.</summary>
        void Strange(byte[] b, int from, int text, int to)
        {
            byte c = b[text]; if (c == '[' && to - text >= 19 && b[text + 1] == 'W') { if (b[text + 9] == 'L' && b[text + 14] == 'f') away = true; else if (b[text + 9] == 'G' && b[text + 16] == 'f') away = false; } if (c == '#' || c == '$' || c == '%' || c == '&' || c == '@' || c == '^' || c == '<' || c == '*' || c == '[') return; if (to > from && b[to - 1] == 13) to--;
            if (c != ':')
            {
                int i = text, most = Math.Min(to - 1, text + 60); while (i < most && b[i] != ':') i++; if (i < most && b[i + 1] == ' ' && Voices.Is(b, from, text, i)) { DateTime t; if (Stamp(b, from, out t) && t.Ticks >= Interlocked.Read(ref talkSince)) { heard = true; silent = 0; } return; }
            }
            int k = from + 20; while (k < text && b[k] != '[') k++; if (unknown != null && (c == ':' || inGame && (b[k + 1] == 'I' || b[k + 1] == 'D'))) unknown.Add(b, from, text, to);      // the engine's warnings are of no use
        }
        /// <summary>When reading goes on in the middle: were there voices before?</summary>
        void LookBack(FileStream f, long to, byte[] b)
        {
            long at = Math.Max(0, to - 4 * Block); f.Position = at; int have = 0; NewLines keep = unknown; unknown = null;
            while (at < to) { int n = f.Read(b, have, (int)Math.Min(b.Length - have, to - at)); if (n <= 0) break; at += n; have += n; int from = 0, end; while ((end = Array.IndexOf(b, (byte)10, from, have - from)) >= 0) { int text; LogLine l = Look(b, from, end, out text); if (l != null) Note(l); else if (text > 0) Strange(b, from, text, end); from = end + 1; } have = from == 0 && have == b.Length ? 0 : have - from; if (have > 0) Buffer.BlockCopy(b, from, b, 0, have); }
            unknown = keep;
        }
        /// <summary>"2026/12/18 13:58:31" as bytes.</summary>
        public static bool Stamp(byte[] b, int i, out DateTime t)
        {
            t = DateTime.MinValue; int y = Two(b, i) * 100 + Two(b, i + 2), m = Two(b, i + 5), d = Two(b, i + 8), h = Two(b, i + 11), n = Two(b, i + 14), s = Two(b, i + 17); if (y < 2000 || m < 1 || m > 12 || d < 1 || d > DateTime.DaysInMonth(y, m) || h < 0 || h > 23 || n < 0 || n > 59 || s < 0 || s > 59) return false; t = new DateTime(y, m, d, h, n, s); return true;
        }
        static int Two(byte[] b, int i) { int x = b[i] - 48, y = b[i + 1] - 48; return x < 0 || x > 9 || y < 0 || y > 9 ? -1000 : x * 10 + y; }
        /// <summary>Reads a part of a log again, from the end of one line to the end of another. For checks, on any thread.</summary>
        public static List<LogLine> Again(string path, long from, long to)
        {
            List<LogLine> r = new List<LogLine>(); if (to <= from || to - from > 64 << 20) return r; byte[] b = new byte[to - from]; using (FileStream f = Open(path)) { if (f.Length < to) return null; f.Position = from; int have = 0, n; while (have < b.Length && (n = f.Read(b, have, b.Length - have)) > 0) have += n; if (have < b.Length) return null; }
            int at = 0, end; while ((end = Array.IndexOf(b, (byte)10, at, b.Length - at)) >= 0) { int text; LogLine l = Look(b, at, end, out text); if (l != null) { l.End = from + end + 1; r.Add(l); } at = end + 1; } return r;
        }
        /// <summary>The game only adds to its log. So what was read last must still stand where it was.</summary>
        bool Ends(FileStream f)
        {
            if (f.Length < end) return false; if (end == 0) return true; byte[] b = new byte[tail.Length]; f.Position = end - tail.Length; int have = 0, n; while (have < b.Length && (n = f.Read(b, have, b.Length - have)) > 0) have += n;
            for (int i = 0; i < b.Length; i++) if (b[i] != tail[i]) return false; return true;
        }
        bool Same() { using (FileStream f = Open(Path)) return Ends(f); }

        // ---- what a line means ----

        /// <summary>A quick look at the bytes. Nearly every line ends here.</summary>
        static LogLine Look(byte[] b, int from, int to, out int text)      // text: where the text begins, 0 when it isn't a line of the usual form
        {
            text = 0; if (to > from && b[to - 1] == 13) to--; if (from + 3 < to && b[from] == 0xEF) from += 3; if (to - from < 45 || to - from > 2000 || b[from + 4] != '/' || b[from + 10] != ' ') return null;
            if (b[to - 1] != '*' || b[to - 2] != '*')
            {
                int i = from + 20, end = Math.Min(to, from + 90); while (i < end && b[i] != ']') i++; i += 2; if (i + 1 > to || i > end) return null; text = i; if (i + 9 > to) return null; byte c = b[i], d = b[i + 1];
                if (!(c >= 'A' && c <= 'Z' && Speech(b, i, to) || c == ':' && d == ' ' || c == 'S' && d == 'u' || c == 'G' && d == 'e' || c == 'A' && d == 's' || c == '[' && (d == 'S' && b[i + 2] == 'C' && i + 20 < to && b[i + 20] != '(' || d == 'B' && b[i + 2] == 'u'))) return null;
            }
            return Meaning(Encoding.UTF8.GetString(b, from, to - from));
        }
        /// <summary>"Una: You found my lute!": a name of at most 60 letters, a colon, a space. The engine's own lines of that form come by the thousand and are left out.</summary>
        static bool Speech(byte[] b, int i, int to)
        {
            if (b[i] == 'T' && b[i + 1] == 'i' && b[i + 5] == 'h' || b[i] == 'D' && b[i + 3] == 'd' && b[i + 7] == 'h') return false; int most = Math.Min(to - 1, i + 60); while (i < most && b[i] != ':') i++; return i < most && b[i + 1] == ' ';      // Tile hash, Doodad hash
        }
        const RegexOptions Opt = RegexOptions.CultureInvariant;
        static readonly Regex Up = new Regex(@"^: ([^:""]{1,48}) \(([^()]{2,40})\) is now level (\d{1,3})$", Opt), Dead = new Regex(@"^: ([^:""]{1,48}) has (?:been slain|committed suicide)\.$", Opt), Move = new Regex(@"^: ([^:""]{1,48}) has (joined|left) the area\.$", Opt),
            Got = new Regex(@"^: You have received (\d{1,3}|an?) (Weapon Set )?Passive Skill Points?\.$", Opt), Back = new Regex(@"^: (?:All )?(?:of )?your passive (?:skills?|skill points?|points?) (?:has|have) been (?:refunded|reset)\.?$", Opt | RegexOptions.IgnoreCase),
            Place = new Regex(@"^Generating level (\d{1,3}) area ""([^""]+)"" with seed (\d{1,18})$", Opt), Node = new Regex(@"^Successfully (un)?allocated passive skill id: (\S+), name: (.*)$", Opt), Map = new Regex(@"^Act \d+$", Opt);

        /// <summary>What a line means, or null when it doesn't matter. Chat never matters: it starts with a sign or a name, never with a colon or one of the words below.</summary>
        public static LogLine Meaning(string line)
        {
            DateTime at; line = (line ?? "").TrimEnd('\r', '\n', ' '); if (line.Length < 45 || !DateTime.TryParseExact(line.Substring(0, 19), "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) return null;
            if (string.CompareOrdinal(line, 19, " ***** LOG FILE OPENING *****", 0, line.Length) == 0) return new LogLine { What = What.Open, At = at };
            int from = Text(line); if (from < 0) return null; string s = line.Substring(from); Match m;
            if (s.StartsWith(": ", StringComparison.Ordinal))
            {
                if (s.IndexOf(") is now level ", StringComparison.Ordinal) > 0 && (m = Up.Match(s)).Success) return new LogLine { What = What.Level, At = at, Name = m.Groups[1].Value, Class = string.Intern(m.Groups[2].Value), Level = Number(m.Groups[3].Value) };
                if (s.IndexOf(" has ", StringComparison.Ordinal) > 0)
                {
                    if ((m = Dead.Match(s)).Success) return new LogLine { What = What.Slain, At = at, Name = m.Groups[1].Value };
                    if ((m = Move.Match(s)).Success) return new LogLine { What = m.Groups[2].Value == "joined" ? What.Joined : What.Left, At = at, Name = m.Groups[1].Value };
                }
                if (s.IndexOf("assive", StringComparison.Ordinal) < 0) return Heard("", s.Substring(2), at);
                if ((m = Got.Match(s)).Success) return new LogLine { What = What.Points, At = at, Count = m.Groups[1].Value[0] == 'a' ? 1 : Number(m.Groups[1].Value), WeaponSet = m.Groups[2].Success };
                return Back.IsMatch(s) ? new LogLine { What = What.RefundAll, At = at } : Heard("", s.Substring(2), at);
            }
            if (s.StartsWith("Successfully ", StringComparison.Ordinal)) return (m = Node.Match(s)).Success ? new LogLine { What = m.Groups[1].Success ? What.Refund : What.Take, At = at, Id = string.Intern(m.Groups[2].Value), Name = string.Intern(m.Groups[3].Value) } : null;      // the same few thousand names again and again: kept once
            if (s.StartsWith("Generating ", StringComparison.Ordinal)) return (m = Place.Match(s)).Success ? new LogLine { What = What.Area, At = at, Level = Number(m.Groups[1].Value), Id = string.Intern(m.Groups[2].Value), Seed = long.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) } : null;
            if (s.StartsWith("Async connecting to ", StringComparison.Ordinal)) return s.IndexOf("login", 20, StringComparison.OrdinalIgnoreCase) > 0 ? new LogLine { What = What.Login, At = at } : null;
            if (s.StartsWith("[SCENE] Set Source [", StringComparison.Ordinal) && s.EndsWith("]", StringComparison.Ordinal)) { string n = s.Substring(20, s.Length - 21); return n.Length == 0 || n[0] == '(' || n == "Atlas" || Map.IsMatch(n) ? null : new LogLine { What = What.AreaName, At = at, Name = n }; }      // (null): between two areas, Act N and Atlas: he looks at the map
            int colon = s.IndexOf(": ", StringComparison.Ordinal); if (colon > 0 && colon <= 60 && s[0] >= 'A' && s[0] <= 'Z') return s.StartsWith("Achi", StringComparison.Ordinal) && s.IndexOf(" stored: ", StringComparison.Ordinal) > 0 ? Heard("", s, at) : Heard(s.Substring(0, colon), s.Substring(colon + 2), at);
            const string plan = "[BuildPlanner] Successfully loaded build '"; if (s.StartsWith(plan, StringComparison.Ordinal) && s.EndsWith("'", StringComparison.Ordinal)) { string p = s.Substring(plan.Length, s.Length - plan.Length - 1); return new LogLine { What = What.Planner, At = at, Id = p.StartsWith("file:", StringComparison.Ordinal) ? p.Substring(5) : p }; }
            return null;
        }
        /// <summary>A sentence, if the program knows it. Local chat looks the same, it ends here. who "": a line of the game itself.</summary>
        static LogLine Heard(string who, string text, DateTime at) { string id = Talk.IdOf(who, text); return id == null ? null : new LogLine { What = What.Talk, At = at, Name = string.Intern(who), Id = string.Intern(id) }; }
        /// <summary>Where the text begins, behind "2026/12/18 13:58:31 602039343 3ef23181 [INFO Client 17140] ", or -1 when the line doesn't begin like that.</summary>
        static int Text(string s)
        {
            int i = 20; if (s[19] != ' ') return -1; while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++; if (i == 20 || i >= s.Length || s[i] != ' ') return -1;
            int a = ++i; while (i < s.Length && (s[i] >= '0' && s[i] <= '9' || s[i] >= 'a' && s[i] <= 'f')) i++; if (i == a || string.CompareOrdinal(s, i, " [", 0, 2) != 0) return -1;
            a = i += 2; while (i < s.Length && s[i] >= 'A' && s[i] <= 'Z') i++; if (i == a || string.CompareOrdinal(s, i, " Client ", 0, 8) != 0) return -1;
            a = i += 8; while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++; return i > a && string.CompareOrdinal(s, i, "] ", 0, 2) == 0 ? i + 2 : -1;
        }
        static int Number(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }

        // ---- where the log is ----

        /// <summary>Looks for the log where Steam, Epic and GGG's own launcher put the game. The newest one wins. Null when there is none.</summary>
        public static string Find()
        {
            List<string> dirs = new List<string>(); string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), pf64 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            foreach (string p in new string[] { pf, pf64 }) { dirs.Add(System.IO.Path.Combine(p, @"Grinding Gear Games\Path of Exile 2")); dirs.Add(System.IO.Path.Combine(p, @"Steam\steamapps\common\Path of Exile 2")); }
            Try(delegate
            {
                string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; if (steam == null) return; dirs.Add(System.IO.Path.Combine(steam, @"steamapps\common\Path of Exile 2"));
                string lib = System.IO.Path.Combine(steam, @"steamapps\libraryfolders.vdf"); if (File.Exists(lib)) foreach (Match m in Regex.Matches(File.ReadAllText(lib), "\"path\"\\s+\"([^\"]+)\"")) dirs.Add(System.IO.Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), @"steamapps\common\Path of Exile 2"));
            });
            Try(delegate
            {
                string epic = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); if (!Directory.Exists(epic)) return;
                foreach (string f in Directory.GetFiles(epic, "*.item")) { string t = File.ReadAllText(f); if (t.IndexOf("Path of Exile 2", StringComparison.OrdinalIgnoreCase) < 0) continue; Match m = Regex.Match(t, "\"InstallLocation\"\\s*:\\s*\"([^\"]+)\""); if (m.Success) dirs.Add(m.Groups[1].Value.Replace(@"\\", @"\")); }
            });
            string best = null; DateTime when = DateTime.MinValue;
            foreach (string d in dirs) Try(delegate { string f = System.IO.Path.Combine(d, @"logs\Client.txt"); if (File.Exists(f) && File.GetLastWriteTimeUtc(f) > when) { best = f; when = File.GetLastWriteTimeUtc(f); } });
            return best;
        }
        static void Try(Action a) { try { a(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { } catch (ArgumentException) { } }
    }

    /// <summary>Is it somebody of the game who speaks? Players have names of one word. Voices have several ("The Hooded One"), except the people of the towns.</summary>
    static class Voices
    {
        static readonly HashSet<string> town = new HashSet<string>("Renly Una Finn Leitis Zarka Shambrin Risu Rog Servi Alva Doryani Makoru Rhodri Dannig Tavakai Matiki Kanu Oswald Hilda Ange Cedrus Varric Elwynian Oriana Lumerius Hinekora Delwyn Torbik Tujen Mortimer Navali Jado Innocence".Split(' ')), small = new HashSet<string>("of the The in to from and de at for with a an".Split(' '));
        /// <summary>The line begins at `from`, the text at `text` and the colon behind the name is at `colon`.</summary>
        public static bool Is(byte[] b, int from, int text, int colon) { int i = from + 20; while (i < text && b[i] != '[') i++; return i + 1 < text && b[i + 1] == 'I' && Is(Encoding.UTF8.GetString(b, text, colon - text)); }      // INFO: warnings about missing files look alike
        public static bool Is(string who)
        {
            if (town.Contains(who)) return true; string[] w = who.Split(new char[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length < 2 || !char.IsUpper(who[0]) || who == who.ToUpperInvariant()) return false; foreach (string x in w) if (!char.IsUpper(x[0]) && !small.Contains(x)) return false; return true;
        }
    }
}
