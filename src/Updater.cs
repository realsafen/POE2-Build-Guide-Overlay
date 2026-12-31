using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BuildGuide
{
    /// <summary>
    /// Looks for a newer version on GitHub and puts it in place of this one. Goes online only for that, and sends nothing but the request for the file.
    /// The public names are for the window thread. The work is done on a thread of its own, one thing at a time.
    ///
    /// A release holds version.txt (version, size, SHA-256, what is new) and the exe. The new exe is loaded next to the old one, checked, and started once
    /// for a self test. Only then the files change places: "Build Guide.exe" becomes "Build Guide.old.exe", "Build Guide.new.exe" becomes "Build Guide.exe".
    /// Windows allows that while the old one runs. Whatever goes wrong before leaves the old one untouched, and First() repairs what a power cut left half done.
    /// </summary>
    sealed partial class Updater
    {
        const string Product = "Build Guide", NoteFile = "version.txt", ExeFile = "BuildGuide.exe"; const long Most = 30 << 20;      // 30 MB
        static readonly string Root = "https://github.com/", Exe = Assembly.GetExecutingAssembly().Location; static readonly int Patience = 20000;
        // Only test/UpdateHook.cs has something behind these two, and no program for players is built with it. Without it the compiler leaves the calls out.
        static partial void Also(Uri u, ref bool allowed); static partial void PowerCut(string where);

        /// <summary>A sentence for the player.</summary>
        internal sealed class Trouble : Exception { public Trouble(string said) : base(said) { } }

        readonly string folder; readonly Action<Action> onWindow; readonly Timer daily; readonly object files = new object();
        string source = "", state = "", lookedAt = "", was = ""; bool busy, atOnce = Array.IndexOf(Environment.GetCommandLineArgs(), AtOnce) >= 0; Found found; DateTime looked, tried;      // lookedAt: the address `found` came from. was: the version before the last update
        const string AtOnce = "--update-now";      // as if he had clicked. GitHub tries every new version that way: the one before has to update itself to it (tools/release.py check)

        /// <summary>onWindow runs something on the window thread, soon.</summary>
        public Updater(string folder, Action<Action> onWindow)
        {
            this.folder = folder; this.onWindow = onWindow; Wrong = ""; source = Clean(Made.Source) ?? ""; Remember(); Thread t = new Thread(Tidy); t.IsBackground = true; t.Name = "tidy"; t.Start(); daily = new Timer(delegate { onWindow(Daily); }, null, atOnce ? 5000 : 20000, 600000);
        }
        /// <summary>"owner/repository", or "" when no address is known.</summary>
        public string Source { get { return source; } }
        /// <summary>The page of the newest version, for a browser. "" without an address.</summary>
        public string Page { get { return source.Length == 0 ? "" : Root + source + "/releases/latest"; } }
        public string Current { get { return Made.Version; } }
        /// <summary>The newer version that was found, "" when there is none.</summary>
        public string New { get { return Newer == null ? "" : Newer.Text; } }
        /// <summary>What is new, up to 3 short lines: of the version that was found, or right after an update of this one.</summary>
        public string Notes { get { Found f = Newer ?? (JustUpdated && found != null && found.Number == Own ? found : null); return f == null ? "" : string.Join("\n", f.Notes.ToArray()); } }
        /// <summary>One short sentence.</summary>
        public string State { get { return state.Length > 0 ? state : source.Length == 0 ? "No address for updates yet" : "Updates come from github.com/" + source; } }
        public bool Busy { get { return busy; } }
        /// <summary>Why the last try to put a new version in place didn't work, "" when it did or when there was none. For next to the button.</summary>
        public string Wrong { get; private set; }
        /// <summary>This is the first start after an update.</summary>
        public bool JustUpdated { get; private set; }
        /// <summary>Look once a day without being asked.</summary>
        public bool ByItself { get; set; }
        public event Action Changed, CloseWanted;

        static readonly Version Own = NumberOf(Made.Version); Found Newer { get { return found != null && lookedAt == source && found.Number > Own ? found : null; } }
        void Tell(string s) { state = s; if (Changed != null) Changed(); }

        // ---- where the updates come from --------------------------------------------------------------------------
        /// <summary>Takes "owner/repository" or an address copied from the browser. "" goes back to the one built into the exe. Returns "" or what is wrong.</summary>
        public string SetSource(string text)
        {
            string s = (text ?? "").Trim().Length == 0 ? Clean(Made.Source) ?? "" : Clean(text); if (s == null) return "That isn't an address on GitHub. It looks like github.com/name/build-guide"; if (s != source) { source = s; Wrong = ""; Tell(JustUpdated && lookedAt == s ? state : ""); } return "";
        }
        static string Clean(string text)
        {
            Match m = Regex.Match((text ?? "").Trim(' ', '\t', '\r', '\n', '"', '\'', '<', '>', '(', ')'), @"^(?<at>(https?://)?(www\.)?github\.com/|git@github\.com:)?(?<owner>[a-z0-9][a-z0-9_-]{0,38})/(?<name>[a-z0-9._-]{1,100})(?<rest>[/?#]\S*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!m.Success || m.Groups["rest"].Length > 1 && !m.Groups["at"].Success) return null; string name = m.Groups["name"].Value; if (name.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4); return name.Trim('.').Length == 0 ? null : m.Groups["owner"].Value + "/" + name;
        }

        // ---- the two buttons, and once a day by itself --------------------------------------------------------------
        /// <summary>Looks once, in the background.</summary>
        public void Check() { Go(false, false); }
        /// <summary>Loads the newest version, checks it, puts it in place, starts it and asks App to close this one.</summary>
        public void Install() { Go(true, false); }
        void Daily()
        {
            if (atOnce) { atOnce = false; Install(); return; }
            DateTime n = DateTime.UtcNow; bool today = lookedAt == source && looked <= n && (n - looked).TotalHours < 24, justNow = tried <= n && (n - tried).TotalHours < 1; if (ByItself && source.Length > 0 && !today && !justNow) Go(false, true);
        }
        void Go(bool install, bool quiet)
        {
            if (busy) return; if (source.Length == 0) { Tell(""); return; } busy = true; string from = source, before = state; if (!quiet) Wrong = ""; if (!quiet) Tell("Looking for a new version");
            Thread t = new Thread(delegate()
            {
                Found f = null; string wrong = ""; bool placed = false; try { f = Look(from); if (install && f.Number > Own) { Put(f, from); placed = true; } } catch (Exception e) { wrong = Plain(e, from); }
                Program.Say("update " + from + " | " + (f == null ? "" : "there is " + f.Text + ", this is " + Made.Version) + (placed ? " | in place and started" : "") + (wrong.Length > 0 ? " | " + wrong : ""));
                onWindow(delegate
                {
                    busy = false; tried = DateTime.UtcNow; if (f != null) { found = f; lookedAt = from; looked = tried; if (!placed) Keep(); } if (from != source) return; if (install) Wrong = wrong;      // another address: he has just typed it
                    Tell(wrong.Length > 0 ? quiet ? before : wrong : placed ? "Starting " + f.Text : f.Number > Own ? "Version " + f.Text + " is out" : "This is the newest version"); if (placed && CloseWanted != null) CloseWanted();
                });
            }); t.IsBackground = true; t.Name = "update"; t.Start();
        }
        void Report(string s) { onWindow(delegate { if (busy) Tell(s); }); }

        // ---- what version.txt says --------------------------------------------------------------------------------
        sealed class Found
        {
            public Version Number; public string Text = "", Sha = ""; public long Size; public readonly List<string> Notes = new List<string>();
            /// <summary>Lines name=value. Null when something is missing or makes no sense.</summary>
            public static Found Read(string text)
            {
                Found f = new Found(); foreach (string line in text.TrimStart('\uFEFF').Split('\n'))
                {
                    int e = line.IndexOf('='); if (e < 1) continue; string k = line.Substring(0, e).Trim(), v = line.Substring(e + 1).Trim(); if (k == "version") { f.Text = v; f.Number = NumberOf(v); } else if (k == "sha256") f.Sha = v.ToLowerInvariant(); else if (k == "size") long.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out f.Size);
                    else if (k == "new" && f.Notes.Count < 3) { v = Regex.Replace(v, @"\p{C}", ""); if (v.Length > 90) v = v.Substring(0, 89).TrimEnd() + "…"; if (v.Length > 0) f.Notes.Add(v); }
                }
                return f.Number != null && Regex.IsMatch(f.Sha, @"^[0-9a-f]{64}\z") && f.Size > 0 && f.Size <= Most ? f : null;
            }
            public string Write() { StringBuilder b = new StringBuilder("version=" + Text + "\r\nsha256=" + Sha + "\r\nsize=" + Size.ToString(CultureInfo.InvariantCulture) + "\r\n"); foreach (string n in Notes) b.Append("new=" + n + "\r\n"); return b.ToString(); }
        }
        /// <summary>"1.1.7" with all four places, so that 1.1.7 and 1.1.7.0 are the same. Null when it isn't one.</summary>
        internal static Version NumberOf(string s) { Version v; return Regex.IsMatch(s ?? "", @"^\d{1,5}(\.\d{1,5}){1,3}\z", RegexOptions.ECMAScript) && Version.TryParse(s, out v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision)) : null; }

        // ---- what it remembers: update.txt next to the settings -----------------------------------------------------
        string Memo { get { return Path.Combine(folder, "update.txt"); } }
        void Remember()
        {
            string t; try { if (!File.Exists(Memo)) return; t = File.ReadAllText(Memo); } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
            found = Found.Read(t); foreach (string line in t.Split('\n')) { if (line.StartsWith("from=")) lookedAt = line.Substring(5).Trim(); if (line.StartsWith("was=")) was = line.Substring(4).Trim(); if (line.StartsWith("looked=")) DateTime.TryParse(line.Substring(7).Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out looked); }
            if (was.Length == 0) return; Version before = NumberOf(was); JustUpdated = before != null && before < Own; Program.Say("update | was " + was + ", now " + Made.Version); was = ""; if (JustUpdated) state = "Updated to " + Made.Version; Keep();
        }
        void Keep() { Settings.Write(Memo, "from=" + lookedAt + "\r\nlooked=" + looked.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) + "\r\n" + (was.Length > 0 ? "was=" + was + "\r\n" : "") + (found == null ? "" : found.Write())); }

        // ---- going online -----------------------------------------------------------------------------------------
        static Found Look(string from)
        {
            using (MemoryStream m = new MemoryStream())
            {
                Load(Root + from + "/releases/latest/download/" + NoteFile, m, 8192, null); Found f = Found.Read(Encoding.UTF8.GetString(m.ToArray())); if (f == null) throw new Trouble("The answer from GitHub makes no sense. Try again later"); return f;
            }
        }
        /// <summary>GitHub sends a download on to another address of its own (release-assets.githubusercontent.com at the end of 2026, objects.githubusercontent.com before). Nothing else is followed.</summary>
        static bool Allowed(Uri u) { bool ok = u.Scheme == "https" && u.IsDefaultPort && u.UserInfo.Length == 0 && (u.Host == "github.com" || Regex.IsMatch(u.Host, @"^[a-z0-9-]+\.githubusercontent\.com\z")); Also(u, ref ok); return ok; }
        static readonly int[] Tls = { 3072, 3072 | 12288 };      // 1.2 first: every Windows 10 and 11 speaks it. 1.3 for the day when GitHub wants nothing else
        /// <summary>For Live: one small file from this page's data, whole in memory. tag: what the page called the copy he has. Null when that is still the newest.</summary>
        public static byte[] Get(string address, int most, ref string tag)
        {
            Uri u = new Uri(address); if (!Allowed(u)) throw new Trouble("The answer came from a strange place (" + u.Host + "), so it was refused");
            try
            {
                using (HttpWebResponse a = Ask(u, tag)) using (MemoryStream m = new MemoryStream())
                {
                    if (a.StatusCode == HttpStatusCode.NotModified) return null; if (a.StatusCode != HttpStatusCode.OK || a.ContentLength > most) throw new Trouble("The answer from GitHub makes no sense"); Stopwatch clock = Stopwatch.StartNew(); byte[] b = new byte[16384]; int n;
                    using (Stream s = a.GetResponseStream()) while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > most) throw new Trouble("The file is bigger than announced"); if (clock.ElapsedMilliseconds > 3L * Patience) throw new Trouble("GitHub is too slow right now"); }
                    if (a.ContentLength >= 0 && a.ContentLength != m.Length) throw new Trouble("The connection broke off"); tag = a.Headers["ETag"] ?? ""; return m.ToArray();
                }
            }
            catch (WebException e) { HttpWebResponse a = e.Response as HttpWebResponse; if (a == null) throw; using (a) if (a.StatusCode == HttpStatusCode.NotModified) return null; throw; }
        }
        static HttpWebResponse Ask(Uri u, string tag = "")
        {
            WebException first = null; foreach (int tls in Tls) try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)tls; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(u); q.AllowAutoRedirect = false; q.KeepAlive = false; q.Timeout = q.ReadWriteTimeout = Patience; q.UserAgent = "BuildGuide"; if (tag.Length > 0) q.Headers["If-None-Match"] = tag; return (HttpWebResponse)q.GetResponse();
            }
            catch (WebException e) { if (e.Status != WebExceptionStatus.SecureChannelFailure && e.Status != WebExceptionStatus.SendFailure && e.Status != WebExceptionStatus.ReceiveFailure) throw; first = first ?? e; } catch (NotSupportedException) { }      // a Framework that doesn't know 1.3
            throw first;
        }
        /// <summary>Loads one file, at most `most` bytes. so: hears how many are there.</summary>
        static void Load(string address, Stream to, long most, Action<long> so)
        {
            Uri u = new Uri(address); Stopwatch clock = Stopwatch.StartNew(); byte[] b = new byte[65536];
            for (int hop = 0; hop < 6; hop++)
            {
                if (!Allowed(u)) throw new Trouble("The answer came from a strange place (" + u.Host + "), so it was refused");
                using (HttpWebResponse a = Ask(u))
                {
                    if ((int)a.StatusCode / 100 == 3) { string next = a.Headers["Location"]; if (string.IsNullOrEmpty(next) || !Uri.TryCreate(u, next, out u)) break; continue; } if (a.StatusCode != HttpStatusCode.OK) break;
                    long sum = 0, size = a.ContentLength; if (size > most) throw new Trouble("The file is bigger than announced, so it was thrown away");
                    using (Stream s = a.GetResponseStream()) while (true)
                    {
                        int n; try { n = s.Read(b, 0, b.Length); } catch (IOException) { n = 0; if (size < 0) size = sum + 1; } if (n <= 0) break; sum += n; if (sum > most) throw new Trouble("The file is bigger than announced, so it was thrown away");
                        to.Write(b, 0, n); if (so != null) so(sum); if (clock.ElapsedMilliseconds > 30L * Patience) throw new Trouble("GitHub is too slow right now. Try again later");
                    }
                    if (size >= 0 && sum != size) throw new Trouble("The connection broke off. Try again"); return;
                }
            }
            throw new Trouble("The answer from GitHub makes no sense. Try again later");
        }
        /// <summary>What went wrong, for the player. The details go into the diary.</summary>
        static string Plain(Exception e, string from)
        {
            if (e is Trouble) return e.Message; Program.Say("update | " + e); WebException w = e as WebException; HttpWebResponse a = w == null ? null : w.Response as HttpWebResponse;
            if (a != null) { int c = (int)a.StatusCode; a.Close(); return c == 404 ? "There is no update at github.com/" + from + " yet" : c == 407 ? "Your proxy asks for a login, so the program can't look" : "GitHub is busy right now. Try again later"; }
            if (w != null) switch (w.Status)
            {
                case WebExceptionStatus.NameResolutionFailure: case WebExceptionStatus.ProxyNameResolutionFailure: case WebExceptionStatus.ConnectFailure: return "No internet right now";
                case WebExceptionStatus.TrustFailure: case WebExceptionStatus.SecureChannelFailure: return "No safe connection to GitHub. Is the clock of this PC right?";
                default: return "GitHub doesn't answer right now. Try again later";
            }
            int code = Marshal.GetHRForException(e) & 0xFFFF; return code == 112 || code == 39 ? "The disk is full. Nothing was changed" : "Windows didn't allow it. Nothing was changed";
        }

        // ---- putting the new one in place ---------------------------------------------------------------------------
        /// <summary>"Build Guide.old.exe" and "Build Guide.new.exe" both give "Build Guide.exe".</summary>
        static string Right(string exe) { return Regex.Replace(exe, @"\.(old\d?|new)\.exe\z", ".exe", RegexOptions.IgnoreCase); }
        static string Beside(string exe, string end) { return exe.Substring(0, exe.Length - Path.GetExtension(exe).Length) + end; }
        static IEnumerable<string> Olds(string exe) { yield return Beside(exe, ".old.exe"); for (int i = 2; i < 10; i++) yield return Beside(exe, ".old" + i + ".exe"); }

        void Put(Found f, string from)
        {
            string exe = Right(Exe); if (exe.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)) throw new Trouble("Unpack the zip first. This copy runs from a temporary folder");
            lock (files)
            {
                string part = Beside(exe, ".part"), fresh = Beside(exe, ".new.exe"); FileStream s = null; try { s = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None); } catch (UnauthorizedAccessException) { } catch (IOException) { }
                bool apart = s == null; if (apart) { string dir = Path.Combine(folder, "update"); Directory.CreateDirectory(dir); part = Path.Combine(dir, "new.part"); fresh = Path.Combine(dir, Path.GetFileName(exe)); s = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None); }
                try
                {
                    int shown = -1; using (s) { Load(Root + from + "/releases/download/v" + f.Text + "/" + ExeFile, s, f.Size, delegate(long n) { int p = (int)(n * 100 / f.Size) / 5 * 5; if (p != shown) { shown = p; Report("Loading " + f.Text + ": " + p + "%"); } }); s.Flush(true); } PowerCut("loaded");      // on the disk, not only on the way there: a power cut must not leave the right name on an empty file
                    Report("Checking " + f.Text); Examine(part, f); Remove(fresh); Move(part, fresh); TryOut(fresh, f); PowerCut("checked");
                }
                catch { Remove(part); Remove(fresh); throw; }
                if (apart) { try { using (Process.Start("explorer.exe", "/select,\"" + fresh + "\"")) { } } catch (Win32Exception) { } throw new Trouble("Windows protects the program's folder. Quit the program and copy the new one there: its folder is open now"); }
                Thread.CurrentThread.IsBackground = false; try { Swap(exe, fresh, f); } finally { Thread.CurrentThread.IsBackground = true; }      // quitting waits for the few milliseconds between the two names
            }
        }
        /// <summary>Exactly the file that was announced, and exactly this program in exactly that version. Nothing is started before.</summary>
        static void Examine(string file, Found f)
        {
            byte[] sha; using (FileStream s = File.OpenRead(file)) using (SHA256 h = SHA256.Create()) { if (s.Length != f.Size) throw new Trouble("The new version arrived damaged, so it was thrown away"); sha = h.ComputeHash(s); }
            if (BitConverter.ToString(sha).Replace("-", "").ToLowerInvariant() != f.Sha) throw new Trouble("The new version arrived damaged, so it was thrown away");
            if (!IsThis(file, f.Text) || f.Number <= Own) throw new Trouble("The file isn't this program, so it was thrown away");
        }
        /// <summary>Is the file this program, in that version? The self test asks the same about itself: a release that no updater would take must not go out.</summary>
        public static bool IsThis(string file, string version)
        {
            try { FileVersionInfo v = FileVersionInfo.GetVersionInfo(file); Version n = NumberOf(version); return IsProgram(file) && v.ProductName == Product && NumberOf(v.FileVersion) == n && AssemblyName.GetAssemblyName(file).Version == n; } catch (BadImageFormatException) { } catch (FileLoadException) { } return false;
        }
        static bool IsProgram(string file)
        {
            byte[] h = new byte[4096]; int n; using (FileStream s = File.OpenRead(file)) n = s.Read(h, 0, h.Length); if (n < 512 || h[0] != 'M' || h[1] != 'Z') return false; int p = BitConverter.ToInt32(h, 60);
            return p > 0 && p < n - 24 && h[p] == 'P' && h[p + 1] == 'E' && h[p + 2] == 0 && h[p + 3] == 0 && (BitConverter.ToUInt16(h, p + 22) & 0x2002) == 2;      // can be started, isn't a library
        }
        /// <summary>Starts it once with --selftest: it loads all it holds, writes down how that went, and ends. So a version that Windows or a virus scanner doesn't let run never takes the place of one that does.</summary>
        void TryOut(string exe, Found f)
        {
            string note = Path.Combine(folder, "selftest.txt"), last = ""; Remove(note);
            try { using (Process p = Start(exe, "--selftest " + Quote(note))) if (!p.WaitForExit(4 * Patience)) p.Kill(); if (File.Exists(note)) foreach (string l in File.ReadAllLines(note)) if (l.Length > 0) last = l; } catch (Win32Exception e) { last = e.Message; } catch (InvalidOperationException e) { last = e.Message; } Remove(note);
            if (last != SelfTest.Fine + f.Text) { Program.Say("update | self test: " + last); throw new Trouble("Version " + f.Text + " doesn't run on this PC, so it was thrown away"); }
        }
        void Swap(string exe, string fresh, Found f)
        {
            string old = null; foreach (string s in Olds(exe)) if (Remove(s)) { old = s; break; } if (old == null) throw new Trouble("Old files are in the way. Delete every Build Guide.old.exe and try again");
            Free(fresh); was = Made.Version; found = f; lookedAt = source; looked = DateTime.UtcNow; Keep(); bool there = File.Exists(exe); if (there) Move(exe, old); PowerCut("between");
            try { Move(fresh, exe); } catch { if (there) Move(old, exe); throw; } PowerCut("before the start");
            try { using (Start(exe, Arguments())) { } } catch (Win32Exception e) { Program.Say("update | " + e.Message); if (there) { Move(exe, fresh); Move(old, exe); Remove(fresh); } throw new Trouble("Windows didn't let " + f.Text + " start. Nothing was changed"); }
        }
        static Process Start(string exe, string args) { ProcessStartInfo i = new ProcessStartInfo(exe, args); i.UseShellExecute = false; return Process.Start(i); }
        /// <summary>The new one gets what this one was started with, but not "started with Windows, stay out of sight": he has just clicked.</summary>
        static string Arguments() { List<string> l = new List<string>(); string[] a = Environment.GetCommandLineArgs(); for (int i = 1; i < a.Length; i++) if (a[i] != "--quiet" && a[i] != AtOnce) l.Add(Quote(a[i])); return string.Join(" ", l.ToArray()); }
        static string Quote(string a) { return "\"" + Regex.Replace(Regex.Replace(a, "(\\\\*)\"", "$1$1\\\""), @"(\\+)\z", "$1$1") + "\""; }
        /// <summary>Virus scanners hold a new file for a moment. Then it is tried again, for up to 5 seconds.</summary>
        static void Patient(Action a) { for (int i = 0; ; i++) try { a(); return; } catch (IOException) { if (i == 20) throw; Thread.Sleep(250); } catch (UnauthorizedAccessException) { if (i == 20) throw; Thread.Sleep(250); } }
        static void Move(string from, string to) { Patient(delegate { File.Move(from, to); }); }
        static void Free(string file) { Patient(delegate { using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }); }
        /// <summary>False when it is still there.</summary>
        static bool Remove(string file) { try { if (File.Exists(file)) { File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); } return true; } catch (IOException) { } catch (UnauthorizedAccessException) { } return false; }

        /// <summary>After an update the old program goes once the new one has run for 20 seconds: should the new one die right at its start, the old one is still there to be opened. What a broken-off update left behind goes too.</summary>
        void Tidy()
        {
            string exe = Right(Exe); if (exe != Exe) return; Thread.Sleep(Patience);      // he started the old one on purpose: leave everything
            for (int i = 0; i < 30; i++) { bool left = false; lock (files) { foreach (string s in Olds(exe)) left |= !Remove(s); left |= !Remove(Beside(exe, ".new.exe")) | !Remove(Beside(exe, ".part")); try { string d = Path.Combine(folder, "update"); if (Newer == null && Directory.Exists(d)) Directory.Delete(d, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } } if (!left) return; Thread.Sleep(2000); }
        }

        // ---- the first thing in Main --------------------------------------------------------------------------------
        /// <summary>True: this start is over, the program ends with `code`. It was only a self test, or a power cut had stopped an update between the two names: then the program gets its right name back and starts again.</summary>
        public static bool First(string[] args, out int code)
        {
            code = 0; int i = Array.IndexOf(args, "--selftest"); if (i >= 0) { code = SelfTest.Run(i + 1 < args.Length ? args[i + 1] : ""); return true; }
            string exe = Right(Exe); if (exe == Exe || File.Exists(exe)) return false; try { File.Move(Exe, exe); using (Start(exe, Arguments())) { } return true; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (Win32Exception) { } return false;
        }
    }
}
