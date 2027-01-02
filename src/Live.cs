using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>
    /// What reaches everybody without a new version: repaired builds, and parts of the program that are switched off for now, like reading pictures after a patch of the game.
    /// Data only. It comes from the branch "live" of the same page as the updates, where GitHub puts it after its tests (tools/live.py). A small list (live.json) says what there is, and names each file with its SHA-256.
    /// The last answer stays in the folder "live", so it counts without internet too. Whatever is broken or strange is thrown away: then the builds inside the program count, and nothing is switched off that wasn't before.
    /// A switch from there can only turn a part off, never on.
    /// </summary>
    static class Live
    {
        public const string ListFile = "live.json"; const string Host = "https://raw.githubusercontent.com/"; const int Most = 64 << 10, MostFile = 2 << 20, MostText = 8 << 20;
        /// <summary>The parts that can be switched off, and how they are called for him.</summary>
        static readonly string[] Names = { "look", "Looking at your game windows", "bag", "Reading your inventory", "skills", "Reading your skills", "sheet", "Reading your character page", "tree", "Reading the passive tree", "items", "Checking items with Ctrl+C", "file", "Marking points on the game’s tree", "fetch", "Looking for build files in Downloads", "options", "Reading your keys from the game", "art", "Showing the game’s pictures", "prices", "Live prices", "builds", "Build fixes without an update", "report", "Reporting a problem" };
        public sealed class Stop { public string Part = "", Why = ""; public string Name { get { return Names[Array.IndexOf(Names, Part) + 1]; } } }
        sealed class Entry { public string Id = "", File = "", Sha = "", Note = ""; public int Size; }
        /// <summary>One answer. Never changed once it is made, so every thread may read it.</summary>
        sealed class Answer { public string At = ""; public readonly List<Entry> Files = new List<Entry>(); public readonly List<Stop> Stops = new List<Stop>(); }
        static volatile Answer now = new Answer(); static string dir = "", tag = ""; static readonly object gate = new object();
        public static DateTime LookedAt = DateTime.MinValue;      // when the page last answered since the start
        static string Trouble = "";

        public static bool Off(string part) { return Why(part) != null; }
        /// <summary>"" when no reason is given, null when the part is on.</summary>
        static string Why(string part) { foreach (Stop s in now.Stops) if (s.Part == part) return s.Why; return null; }
        public static IList<Stop> Stops { get { return now.Stops; } }
        /// <summary>One line for him: what is off, and why.</summary>
        public static string Said(Stop s) { return s.Name + " is switched off for now" + (s.Why.Length > 0 ? ": " + s.Why : ""); }
        /// <summary>The part of these that is off, or null.</summary>
        public static Stop Find(params string[] parts) { foreach (Stop s in now.Stops) if (Array.IndexOf(parts, s.Part) >= 0) return s; return null; }

        // ---- reading the list ---------------------------------------------------------------------------------------
        static Answer Read(string text)
        {
            object o = Json.Parse(text); if (Json.Int(o, "format") != 1) throw new FormatException("a list this version doesn't know"); Answer a = new Answer(); a.At = Json.Str(o, "at"); if (Json.Time(o, "at") == DateTime.MinValue) throw new FormatException("no time in the list");
            foreach (object x in Json.List(o, "builds"))
            {
                Entry e = new Entry(); e.Id = Json.Str(x, "id"); e.Sha = Json.Str(x, "sha256"); e.Size = Json.Int(x, "size"); e.Note = Clean(Json.Str(x, "note")); if (!Regex.IsMatch(e.Id, @"^[a-z0-9-]{1,40}\z") || !Regex.IsMatch(e.Sha, @"^[0-9a-f]{64}\z") || e.Size < 1 || e.Size > MostFile || !Fits(Json.Str(x, "from"), "")) continue;
                e.File = e.Id + "-" + e.Sha.Substring(0, 12) + ".gz"; a.Files.Add(e);      // the name is made here, not taken from the list
            }
            foreach (object x in Json.List(o, "off")) { Stop s = new Stop(); s.Part = Json.Str(x, "part"); s.Why = Clean(Json.Str(x, "why")); int i = Array.IndexOf(Names, s.Part); if (i >= 0 && i % 2 == 0 && Fits(Json.Str(x, "from"), Json.Str(x, "to")) && !a.Stops.Exists(delegate(Stop y) { return y.Part == s.Part; })) a.Stops.Add(s); }
            return a;
        }
        static string Clean(string s) { s = Regex.Replace(s, @"\p{C}", "").Trim().TrimEnd('.').Replace('\'', '’'); return s.Length > 120 ? s.Substring(0, 119).TrimEnd() + "…" : s; }
        /// <summary>This version is one of those from "from" to "to". An empty one means no limit, one that makes no sense fits nothing.</summary>
        static bool Fits(string from, string to) { Version me = Updater.NumberOf(Made.Version), a = Updater.NumberOf(from), b = Updater.NumberOf(to); return (from.Length == 0 || a != null && me >= a) && (to.Length == 0 || b != null && me <= b); }
        /// <summary>Everything was put there before this program was built, so the builds inside are newer.</summary>
        static bool Stale(Answer a) { return Made.Built.Length > 0 && string.CompareOrdinal(a.At, Made.Built) < 0; }

        // ---- at the start -------------------------------------------------------------------------------------------
        /// <summary>In the background: what the page said last time.</summary>
        public static void Open(string folder)
        {
            lock (gate)
            {
                dir = folder; now = new Answer(); tag = ""; string f = Path.Combine(dir, ListFile); try { if (!File.Exists(f)) return; string t = File.ReadAllText(f); int e = t.IndexOf('\n'); if (e < 0) return; now = Read(t.Substring(e + 1)); tag = t.Substring(0, e).Trim(); } catch (Exception x) { if (!Mild(x)) throw; Program.Say("live | the kept answer can't be read: " + x.Message); }
            }
        }
        static bool Mild(Exception x) { return x is IOException || x is InvalidDataException || x is UnauthorizedAccessException || x is FormatException || x is IndexOutOfRangeException || x is ArgumentException || x is System.Net.WebException || x is Updater.Trouble; }
        /// <summary>The builds inside the program, with those in place of them that were repaired since.</summary>
        public static List<Build> Over(List<Build> own)
        {
            Answer a = now; if (Stale(a) || Off("builds")) return own; List<Build> l = new List<Build>(own); foreach (Entry e in a.Files)
            {
                int i = l.FindIndex(delegate(Build b) { return b.Id == e.Id; }); if (i < 0) continue; try { byte[] raw = Kept(e); if (raw == null) continue; Build b = Make(e, raw); if (b.Write() == l[i].Write()) continue; l[i] = b; Program.Say("live | " + e.Id + " from the page, " + a.At); } catch (Exception x) { if (!Mild(x)) throw; Program.Say("live | " + e.Id + ": " + x.Message); }
            }
            return l;
        }
        static byte[] Kept(Entry e) { string f = Path.Combine(dir, e.File); if (!File.Exists(f)) return null; byte[] raw = File.ReadAllBytes(f); return Right(e, raw) ? raw : null; }
        static bool Right(Entry e, byte[] raw) { if (raw.Length != e.Size) return false; using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(raw)).Replace("-", "").ToLowerInvariant() == e.Sha; }
        static Build Make(Entry e, byte[] raw)
        {
            using (System.IO.Compression.GZipStream z = new System.IO.Compression.GZipStream(new MemoryStream(raw), System.IO.Compression.CompressionMode.Decompress)) using (MemoryStream m = new MemoryStream())
            {
                byte[] b = new byte[65536]; int n; while ((n = z.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > MostText) throw new FormatException("far too big"); }
                Build r = Build.Read(Encoding.UTF8.GetString(m.ToArray()).TrimStart('\uFEFF')); if (r.Id != e.Id) throw new FormatException("the file is another build"); r.BuiltIn = true; return r;
            }
        }

        // ---- asking the page ----------------------------------------------------------------------------------------
        public sealed class News { public readonly List<Build> Builds = new List<Build>(); public readonly List<string> Notes = new List<string>(); public readonly List<Stop> Off = new List<Stop>(), On = new List<Stop>(); }
        /// <summary>In the background, takes as long as it takes. Null when nothing is new or the page can't be reached: then everything stays as it is.</summary>
        public static News Look(string source, IList<Build> have) { return Look(source, have, Updater.Get); }
        public delegate byte[] Getter(string address, int most, ref string tag);
        /// <summary>get: only the test has another one.</summary>
        public static News Look(string source, IList<Build> have, Getter get)
        {
            if (source.Length == 0 || dir.Length == 0) return null; lock (gate)
            {
                try
                {
                    string root = Host + source + "/live/", t = tag; byte[] raw = get(root + ListFile, Most, ref t); if (LookedAt == DateTime.MinValue) Program.Say("live | the page answers" + (raw == null ? ", nothing new" : "")); LookedAt = DateTime.Now; if (raw == null) { Quiet(""); return null; }
                    string text = Encoding.UTF8.GetString(raw).TrimStart('\uFEFF'); Answer a = Read(text), old = now; if (string.CompareOrdinal(a.At, old.At) < 0) return null;      // an older copy from one of GitHub's many computers
                    News r = new News(); bool whole = true; Directory.CreateDirectory(dir); if (!Stale(a) && !a.Stops.Exists(delegate(Stop s) { return s.Part == "builds"; })) foreach (Entry e in a.Files)
                    {
                        Build mine = null; foreach (Build b in have) if (b.Id == e.Id && b.BuiltIn) mine = b; if (mine == null) continue; if (Kept(e) != null && old.Files.Exists(delegate(Entry x) { return x.Sha == e.Sha; })) continue;
                        try
                        {
                            string none = ""; byte[] file = get(root + e.File, e.Size, ref none); if (file == null || !Right(e, file)) throw new FormatException("it arrived damaged"); Build b = Make(e, file); List<string> said = new List<string>(); Journal.Silent = true; try { SelfTest.OneBuild(b, e.Id, said); } finally { Journal.Silent = false; } if (b.Class != mine.Class) throw new FormatException("another class"); foreach (string x in said) if (x.IndexOf(": no such point", StringComparison.Ordinal) > 0) throw new FormatException(x);      // played through at four levels: a build that would stop the program never gets in
                            string f = Path.Combine(dir, e.File), part = f + ".part"; File.WriteAllBytes(part, file); if (File.Exists(f)) File.Delete(f); File.Move(part, f); if (b.Write() != mine.Write()) { r.Builds.Add(b); r.Notes.Add(e.Note); }
                        }
                        catch (Exception x) { if (!(x is OutOfMemoryException)) { whole = false; Program.Say("live | " + e.Id + " not taken: " + x.Message); } else throw; }
                    }
                    if (!whole) { a.Files.RemoveAll(delegate(Entry e) { return Kept(e) == null; }); t = ""; }      // asked again next time
                    foreach (Stop s in a.Stops) if (!old.Stops.Exists(delegate(Stop y) { return y.Part == s.Part; })) r.Off.Add(s); foreach (Stop s in old.Stops) if (!a.Stops.Exists(delegate(Stop y) { return y.Part == s.Part; })) r.On.Add(s);
                    now = a; tag = t; Settings.Write(Path.Combine(dir, ListFile), (whole ? t : "") + "\n" + text); foreach (string f in Directory.GetFiles(dir, "*.gz")) if (!a.Files.Exists(delegate(Entry e) { return string.Equals(e.File, Path.GetFileName(f), StringComparison.OrdinalIgnoreCase); })) File.Delete(f);
                    Quiet(""); if (r.Builds.Count + r.Off.Count + r.On.Count == 0) return null; Program.Say("live | " + a.At + " | builds " + r.Builds.Count + " | off now: " + string.Join(", ", a.Stops.ConvertAll<string>(delegate(Stop s) { return s.Part; }).ToArray())); return r;
                }
                catch (Exception x) { if (!Mild(x)) throw; Quiet(x.Message); return null; }
            }
        }
        /// <summary>The same trouble is written down once, not four times an hour.</summary>
        static void Quiet(string s) { if (s == Trouble) return; Trouble = s; Program.Say("live | " + (s.Length > 0 ? s : "the page answers again")); }
    }
}
