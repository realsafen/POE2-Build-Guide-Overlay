using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>
    /// "Report a problem": the only thing in this program that sends anything, and only after he has pressed Submit. It goes to a small program at Cloudflare, which puts it into a private list on GitHub.
    /// What he typed, version, build, level, a picture of the overlay, the end of the diary and the progress of the character. Names of characters, the Windows name and folders are taken out of all of it. Never the game's log.
    /// Written to the folder "reports" first and deleted once it has arrived, so nothing is lost without internet.
    /// </summary>
    static class Report
    {
        public const string Address = "https://overlay-reports.realsafen.workers.dev"; const int Most = 2400000, MostPicture = 880000, MostDiary = 60000, MostState = 290000, Patience = 20000; static readonly UTF8Encoding Plain = new UTF8Encoding(false);

        /// <summary>One report. Everything in it has gone through Clean already, apart from the two pictures: the overlay paints its own without names, and that of the game he has seen himself.</summary>
        public sealed class Draft
        {
            public string Text = "", Errors = "", Speed = "", Diary = "", State = "", Cause = ""; public bool Crash; public readonly Out Facts = new Out(); public byte[] Shot, Game;
            /// <summary>All the words of it, as he may read them before he sends them.</summary>
            public string Words()
            {
                StringBuilder b = new StringBuilder(); foreach (KeyValuePair<string, object> p in Facts) b.Append(p.Key).Append(": ").Append(p.Value).Append("\n"); if (Errors.Length > 0) b.Append("\nErrors\n").Append(Errors).Append("\n"); if (Speed.Length > 0) b.Append("\nSpeed\n").Append(Speed).Append("\n");
                return b.Append("\nYour progress, and what the program read last\n").Append(State).Append("\n\nThe end of the program’s diary\n").Append(Diary).ToString();
            }
            /// <summary>First line the words, then one line for each file.</summary>
            public string Pack(string id)
            {
                Out o = new Out(); o.Put("format", 1).Put("id", id).Put("text", Text).Put("errors", Errors).Put("speed", Speed).Put("cause", Cause).Put("crash", Crash); foreach (KeyValuePair<string, object> p in Facts) o[p.Key] = p.Value; StringBuilder b = new StringBuilder(OneLine(Json.Write(o)));
                Add(b, "state.json", Plain.GetBytes(State)); Add(b, "diary.txt", Plain.GetBytes(Diary)); if (Shot != null && Shot.Length <= MostPicture) Add(b, "overlay.png", Shot); if (Game != null && Game.Length <= MostPicture && b.Length + Game.Length * 4 / 3 < Most) Add(b, "game.jpg", Game); return b.ToString();
            }
            static void Add(StringBuilder b, string name, byte[] d) { if (d.Length > 0) b.Append('\n').Append(name).Append(' ').Append(Convert.ToBase64String(d)); }
            /// <summary>Json.Write breaks lines only between its parts: inside a text they are written as \n.</summary>
            static string OneLine(string s) { return s.Replace("\r", "").Replace("\n", " "); }
        }

        // ---- what must not go along --------------------------------------------------------------------------------
        static readonly Regex Folders = new Regex(@"\b[A-Za-z]:(?:[\\/]+[^\\/|""<>\r\n:*?]+)*[\\/]+|\\\\+[^\\/|""<>\r\n:*?\s]+(?:[\\/]+[^\\/|""<>\r\n:*?]+)*[\\/]+"), Mail = new Regex(@"[\w.+-]+@[\w-]+\.[\w.-]+");
        /// <summary>Takes names of characters, the Windows name, mail addresses and folders out of a text. mine: the one he plays.</summary>
        public static Func<string, string> Cleaner(IEnumerable<string> names, string mine, string windows)
        {
            List<string> all = new List<string>(); foreach (string n in names) if (n.Length > 0 && !all.Contains(n)) all.Add(n); if (mine.Length > 0 && !all.Contains(mine)) all.Add(mine); List<KeyValuePair<Regex, string>> out1 = new List<KeyValuePair<Regex, string>>(); List<string> order = new List<string>(all); order.Sort(delegate(string a, string b) { return a.Length != b.Length ? b.Length.CompareTo(a.Length) : string.CompareOrdinal(a, b); });
            foreach (string n in order) out1.Add(new KeyValuePair<Regex, string>(Word(n), n == mine ? "(my character)" : "(character " + (all.IndexOf(n) + 1) + ")")); if (windows.Length > 1) out1.Add(new KeyValuePair<Regex, string>(Word(windows), "(me)"));
            return delegate(string s) { if (string.IsNullOrEmpty(s)) return s ?? ""; s = Folders.Replace(s, "(folder)/"); s = Mail.Replace(s, "(mail)"); foreach (KeyValuePair<Regex, string> p in out1) s = p.Key.Replace(s, p.Value); return s; };
        }
        static Regex Word(string n) { return new Regex(@"(?<![\p{L}\p{N}])" + Regex.Escape(n) + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }

        // ---- its parts -------------------------------------------------------------------------------------------
        static readonly string[] Private = { "Character", "LogFile", "PobFolder", "UpdateFrom", "Picked" };
        /// <summary>The character as it is saved, without its name, with the journal, the settings and what the last picture showed. So the same state can be loaded to look for the mistake.</summary>
        public static string StateOf(Character me, Build b, Settings set, Seen seen, DateTime seenAt, Func<string, string> clean)
        {
            Out o = new Out(); if (me != null) { Dictionary<string, object> c = Json.Map(Json.Parse(me.Write())); c.Remove("name"); c.Remove("pobFile"); o["character"] = c; List<object> l = new List<object>(); foreach (Journal.Entry e in Journal.Last(me, 120)) l.Add(Json.Time(e.At) + " " + e.Text); o.Put("journal", l); }
            if (b != null) o.Put("build", b.Id).Put("loadedByHim", !b.BuiltIn); if (seen != null) o["lastLook"] = Looked(seen, seenAt); List<object> s = new List<object>(); foreach (System.Reflection.FieldInfo f in typeof(Settings).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)) if (!f.IsInitOnly && Array.IndexOf(Private, f.Name) < 0) s.Add(f.Name + "=" + Convert.ToString(f.GetValue(set), System.Globalization.CultureInfo.InvariantCulture)); o.Put("settings", s);
            string t = clean(Json.Write(o)); if (Plain.GetByteCount(t) <= MostState) return t; o.Remove("journal"); t = clean(Json.Write(o)); return Plain.GetByteCount(t) <= MostState ? t : t.Substring(0, MostState / 4);
        }
        static Out Looked(Seen s, DateTime at)
        {
            Out o = new Out(); o.Put("at", at).Put("window", s.Window).Put("open", s.Open).Put("why", s.Why); if (!s.NodesSeen) return o; o["freePoints"] = (double)s.Points; List<string> on = new List<string>(), off = new List<string>(); foreach (KeyValuePair<int, bool> p in s.Nodes) { Game.Node n = Game.NodeOf(p.Key); string id = n == null ? p.Key.ToString() : n.Id; if (p.Value) on.Add(id); else off.Add(id); } o["taken"] = string.Join(" ", on.ToArray()); o["empty"] = string.Join(" ", off.ToArray()); return o;
        }
        /// <summary>The end of the diary, whole lines.</summary>
        public static string Tail(string file, Func<string, string> clean)
        {
            try
            {
                using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    int n = (int)Math.Min(f.Length, MostDiary); bool cut = n < f.Length; f.Seek(-n, SeekOrigin.End); byte[] b = new byte[n]; int got = 0, k; while (got < n && (k = f.Read(b, got, n - got)) > 0) got += k; string s = Encoding.UTF8.GetString(b, 0, got); if (cut) s = s.Substring(s.IndexOf('\n') + 1); return clean(s.Replace("\r", ""));
                }
            }
            catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; }
        }
        /// <summary>Names of characters that stand in the diary, also those the program doesn't keep any more.</summary>
        public static List<string> Named(string file) { List<string> r = new List<string>(); foreach (Match m in Regex.Matches(Tail(file, delegate(string s) { return s; }), @"(?m)\bcharacter (\S{2,30}) [A-Z][\w ]{2,30} level \d")) if (!r.Contains(m.Groups[1].Value)) r.Add(m.Groups[1].Value); return r; }
        /// <summary>The same mistake gives the same sixteen signs on every PC: its kind and where it happened, without line numbers.</summary>
        public static string CauseOf(string error)
        {
            string[] l = error.Replace("\r", "").Split('\n'); string s = Regex.Match(l[0], @"^[\w.]+").Value; int n = 0; foreach (string x in l) { Match m = Regex.Match(x, @"^\s+\w+ (BuildGuide\.[\w.<>`+]+)"); if (m.Success && n++ < 3) s += "|" + Regex.Replace(m.Groups[1].Value, @"\d+", ""); } if (n == 0) return "";
            using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Plain.GetBytes(s)), 0, 8).Replace("-", "").ToLowerInvariant();
        }
        public static byte[] Png(Bitmap b)
        {
            for (int i = 1; ; i++) using (Bitmap s = i == 1 ? null : new Bitmap(b, Math.Max(1, b.Width / i), Math.Max(1, b.Height / i))) using (MemoryStream m = new MemoryStream()) { (s ?? b).Save(m, ImageFormat.Png); if (m.Length <= MostPicture || i >= 4) return m.ToArray(); }
        }
        /// <summary>A picture of the game, made small: at most 1600 wide.</summary>
        public static byte[] Jpeg(Bitmap b, int wide)
        {
            double k = Math.Min(1, (double)wide / b.Width); ImageCodecInfo c = Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo x) { return x.FormatID == ImageFormat.Jpeg.Guid; });
            using (Bitmap s = new Bitmap(Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k)), PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear; g.DrawImage(b, new Rectangle(0, 0, s.Width, s.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); }
                for (long q = 72; ; q -= 20) using (MemoryStream m = new MemoryStream()) using (EncoderParameters p = new EncoderParameters(1)) { p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, q); s.Save(m, c, p); if (m.Length <= MostPicture || q < 30) return m.ToArray(); }
            }
        }

        // ---- on its way -------------------------------------------------------------------------------------------
        /// <summary>Sent: number of the report. Waits: no connection, it goes out later. Refused: nobody will ever take it, so it is gone.</summary>
        public enum Went { Sent, Waits, Full, Refused }
        static readonly object gate = new object(); static string dir = ""; const string SentFile = "sent.txt";
        public delegate int Poster(string address, byte[] body, out string answer);
        /// <summary>Only the test has another one.</summary>
        public static Poster Post = Send;
        public static void Open(string folder) { lock (gate) dir = folder; }
        public static bool Waiting { get { return dir.Length > 0 && Directory.Exists(dir) && Directory.GetFiles(dir, "*.report").Length > 0; } }
        /// <summary>In the background. Puts it down on the disk, then tries to send it.</summary>
        public static Went Submit(Draft d, out int number)
        {
            string id = Guid.NewGuid().ToString("N"), body = d.Pack(id); lock (gate) { string f = Path.Combine(dir, id + ".report"); bool kept = false; try { Directory.CreateDirectory(dir); File.WriteAllText(f, body, Plain); kept = true; } catch (IOException) { } catch (UnauthorizedAccessException) { } Went w = One(body, out number); if (kept && w != Went.Waits && w != Went.Full) File.Delete(f); return !kept && w != Went.Sent ? Went.Refused : w; }
        }
        /// <summary>In the background: those that are still here, at most ten. How many arrived.</summary>
        public static int Again()
        {
            lock (gate)
            {
                int sent = 0; if (!Directory.Exists(dir)) return 0; foreach (string f in Directory.GetFiles(dir, "*.report"))
                {
                    if (DateTime.UtcNow - File.GetLastWriteTimeUtc(f) > TimeSpan.FromDays(14) || new FileInfo(f).Length > Most * 2) { File.Delete(f); continue; } int n; Went w = One(File.ReadAllText(f, Plain), out n); if (w == Went.Waits || w == Went.Full) break; File.Delete(f); if (w == Went.Sent) sent++;
                }
                return sent;
            }
        }
        static Went One(string body, out int number)
        {
            number = 0; string a; int code; try { code = Post(Address + "/report", Plain.GetBytes(body), out a); } catch (WebException x) { Program.Say("report | waits: " + x.Message); return Went.Waits; } catch (IOException x) { Program.Say("report | waits: " + x.Message); return Went.Waits; }
            if (code == 200) { try { number = Json.Int(Json.Parse(a), "number"); } catch (FormatException) { } if (number < 1) return Went.Waits; Note(number); Program.Say("report | arrived as number " + number); return Went.Sent; }
            Program.Say("report | answer " + code); return code == 429 ? Went.Full : code == 400 || code == 413 ? Went.Refused : Went.Waits;
        }
        static void Note(int number) { List<string> l = Lines(); if (l.Exists(delegate(string x) { return x.StartsWith(number + " ", StringComparison.Ordinal); })) return; l.Add(number + " " + Made.Version + " " + DateTime.Now.ToString("yyyy-MM-dd")); while (l.Count > 20) l.RemoveAt(0); Settings.Write(Path.Combine(dir, SentFile), string.Join("\r\n", l.ToArray())); }
        static List<string> Lines() { string f = Path.Combine(dir, SentFile); try { return File.Exists(f) ? new List<string>(File.ReadAllLines(f)).FindAll(delegate(string x) { return Regex.IsMatch(x, @"^\d+ [\d.]+ \d{4}-\d\d-\d\d\z"); }) : new List<string>(); } catch (IOException) { return new List<string>(); } catch (UnauthorizedAccessException) { return new List<string>(); } }
        /// <summary>In the background, once after each start: which of his reports are repaired in this version? Only those that he sent from an older one, and only for 60 days.</summary>
        public static List<int> Repaired()
        {
            lock (gate)
            {
                List<int> r = new List<int>(); List<string> all = Lines(), ask = new List<string>(); Version me = Updater.NumberOf(Made.Version); foreach (string l in new List<string>(all)) { string[] p = l.Split(' '); DateTime t; if (!DateTime.TryParse(p[2], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t) || DateTime.Now - t > TimeSpan.FromDays(60)) { all.Remove(l); continue; } Version was = Updater.NumberOf(p[1]); if (me != null && was != null && was < me && ask.Count < 5) ask.Add(p[0]); } if (ask.Count == 0) return r;
                string a; try { if (Post(Address + "/fixed?n=" + string.Join(",", ask.ToArray()), null, out a) != 200) return r; foreach (object x in Json.List(Json.Parse(a), "fixed")) { int n = Json.ToInt(x); if (!ask.Contains(n.ToString())) continue; r.Add(n); all.RemoveAll(delegate(string l) { return l.StartsWith(n + " ", StringComparison.Ordinal); }); } } catch (WebException) { return r; } catch (IOException) { return r; } catch (FormatException) { return r; }
                if (r.Count > 0) Settings.Write(Path.Combine(dir, SentFile), string.Join("\r\n", all.ToArray())); return r;
            }
        }
        /// <summary>body null: only asks. Goes nowhere but to Address, no other page is followed.</summary>
        static int Send(string address, byte[] body, out string answer)
        {
            WebException first = null; foreach (int tls in new int[] { 3072, 3072 | 12288 }) try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)tls; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(address); q.AllowAutoRedirect = false; q.KeepAlive = false; q.Timeout = q.ReadWriteTimeout = body == null ? Patience : 3 * Patience; q.UserAgent = "BuildGuide"; q.ServicePoint.Expect100Continue = false;
                if (body != null) { q.Method = "POST"; q.ContentType = "text/plain; charset=utf-8"; q.ContentLength = body.Length; using (Stream s = q.GetRequestStream()) s.Write(body, 0, body.Length); } using (HttpWebResponse a = (HttpWebResponse)q.GetResponse()) return Hear(a, out answer);
            }
            catch (WebException e) { HttpWebResponse a = e.Response as HttpWebResponse; if (a != null) using (a) return Hear(a, out answer); if (e.Status != WebExceptionStatus.SecureChannelFailure && e.Status != WebExceptionStatus.SendFailure && e.Status != WebExceptionStatus.ReceiveFailure) throw; first = first ?? e; } catch (NotSupportedException) { }
            throw first;
        }
        static int Hear(HttpWebResponse a, out string answer) { using (Stream s = a.GetResponseStream()) { byte[] b = new byte[4096]; int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; answer = Encoding.UTF8.GetString(b, 0, n); } return (int)a.StatusCode; }

        // ---- after a crash ----------------------------------------------------------------------------------------
        const string CrashFile = "crash.txt";
        /// <summary>The program is about to die: the next start offers a report.</summary>
        public static void Crashed(Exception e) { try { string d = Path.Combine(Program.Folder, "reports"); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, CrashFile), Made.Version + "\n" + e, Plain); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// <summary>What went wrong last time, or "".</summary>
        public static string LastCrash() { string f = Path.Combine(dir, CrashFile); try { if (dir.Length == 0 || !File.Exists(f)) return ""; if (DateTime.UtcNow - File.GetLastWriteTimeUtc(f) > TimeSpan.FromDays(7)) { File.Delete(f); return ""; } return File.ReadAllText(f, Plain); } catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; } }
        public static void CrashTold() { try { File.Delete(Path.Combine(dir, CrashFile)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
