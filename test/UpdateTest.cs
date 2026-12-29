using System; using System.Collections.Generic; using System.IO; using System.Reflection; using System.Text; using System.Threading;
[assembly: AssemblyTitle("Toy")]
#if !OTHERPRODUCT
[assembly: AssemblyProduct("Build Guide")]
#else
[assembly: AssemblyProduct("Something else")]
#endif
namespace BuildGuide
{
    // A small stand-in for the program with the real Updater.cs inside. test/updatetest.py builds it in several versions and drives it.
    // --unit: the parts that need no server.   --fetch https://github.com/cli/cli/releases/latest/download/NAME: loads one file from the real GitHub, with all forwards
    static class Program
    {
        static string log = ""; static readonly object gate = new object(); static readonly Queue<Action> todo = new Queue<Action>();
        public static void Say(string s) { lock (gate) if (log.Length > 0) File.AppendAllText(log, "say " + s.Replace("\r", "").Replace("\n", " / ") + "\n"); else Console.WriteLine(s); }
        public static void Log(Exception e) { Say("ERROR " + e); }
        static void Post(Action a) { lock (todo) { todo.Enqueue(a); Monitor.Pulse(todo); } }
        static string Of(string[] a, string name) { int i = Array.IndexOf(a, name); return i < 0 ? "" : a[i + 1]; }
        static int Main(string[] a)
        {
            int code; if (Updater.First(a, out code)) return code; if (Array.IndexOf(a, "--unit") >= 0) return Updater.Unit(); if (Array.IndexOf(a, "--fetch") >= 0) return Updater.Fetch(Of(a, "--fetch"));
            string folder = Of(a, "--folder"); log = Of(a, "--log"); Updater u = new Updater(folder, Post); bool close = false; string was = null; Say("START " + u.Current + " | args " + string.Join(" ", a) + " | " + Path.GetFileName(Assembly.GetExecutingAssembly().Location)); if (u.JustUpdated) Say("JUST UPDATED | " + u.State + " | " + u.Notes.Replace("\n", " / "));
            u.Changed += delegate { string s = "STATE " + u.State + " | new " + u.New + " | notes " + u.Notes.Replace("\n", " / ") + (u.Busy ? " | busy" : ""); if (s != was) Say(was = s); }; u.CloseWanted += delegate { Say("CLOSE"); close = true; }; string wrong = u.SetSource(Of(a, "--source")); if (wrong.Length > 0) Say("SOURCE " + wrong);
            string what = Of(a, "--do"); u.ByItself = what == "daily"; foreach (string w in what.Split('+')) { if (w == "check") u.Check(); if (w == "install") u.Install(); }      // "install+install+check": three clicks at once
            int seconds = int.Parse(Of(a, "--stay")); DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            while (!close && (u.Busy || DateTime.UtcNow < end)) { Action x = null; lock (todo) { if (todo.Count == 0) Monitor.Wait(todo, 100); if (todo.Count > 0) x = todo.Dequeue(); } if (x != null) x(); } Say("END " + u.Current); return 0;
        }
    }
    static class SelfTest
    {
        public const string Fine = "OK ";
        public static int Run(string file)
        {
#if HANGS
            Thread.Sleep(Timeout.Infinite);
#endif
#if FAILS
            File.WriteAllText(file, "WRONG everything\n1 wrong in " + Made.Version + "\n"); return 1;
#else
            File.WriteAllText(file, "HINT nothing\n" + Fine + Made.Version + "\n"); return 0;
#endif
        }
    }
    sealed partial class Updater
    {
        /// <summary>Says how many bytes came, or the sentence the player would see.</summary>
        public static int Fetch(string address) { using (MemoryStream m = new MemoryStream()) try { Load(address, m, Most, null); Console.WriteLine(m.Length + " bytes, sha256 " + BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(m.ToArray())).Replace("-", "").ToLowerInvariant()); return 0; } catch (Exception e) { Console.WriteLine(Plain(e, "that address")); return 1; } }
        static int bad, all; static void Is(string what, object have, object want) { all++; if (Equals(have, want)) return; bad++; Console.WriteLine("WRONG " + what + ": have " + (have ?? "null") + ", want " + (want ?? "null")); }
        public static int Unit()
        {
            string[,] at = { { "owner/repo", "owner/repo" }, { " https://github.com/Owner/My.Repo-1 ", "Owner/My.Repo-1" }, { "http://www.github.com/a/b/", "a/b" }, { "github.com/a/b.git", "a/b" }, { "https://github.com/a/b/releases/latest", "a/b" }, { "https://github.com/a/b?tab=readme-ov-file#download", "a/b" }, { "git@github.com:a/b.git", "a/b" }, { "\"https://github.com/a/b\"\r\n", "a/b" }, { "a/b/", "a/b" }, { "HTTPS://GITHUB.COM/A/B", "A/B" }, { "name_corp/b", "name_corp/b" },
                { "a/b/c", null }, { "https://gitlab.com/a/b", null }, { "https://github.com.evil.com/a/b", null }, { "https://evil.com/github.com/a/b", null }, { "https://github.com@evil.com/a/b", null }, { "a", null }, { "a/", null }, { "/b", null }, { "https://github.com/a", null }, { "a b/c", null }, { "a/..", null }, { "a/.git", null }, { "../b", null }, { "-a/b", null }, { "a/b\nc/d", null }, { "a/b%2e", null }, { "https://github.com/a/b/../../c/d", "a/b" }, { "javascript:alert(1)", null }, { new string('a', 40) + "/b", null } };
            for (int i = 0; i < at.GetLength(0); i++) Is("address " + at[i, 0], Clean(at[i, 0]), at[i, 1]);
            string[,] host = { { "https://github.com/a/b", "True" }, { "https://release-assets.githubusercontent.com/x?y=z", "True" }, { "https://objects.githubusercontent.com/x", "True" }, { "http://github.com/a/b", "False" }, { "https://github.com:8443/a", "False" }, { "https://user@github.com/a", "False" }, { "https://api.github.com/a", "False" }, { "https://evil.com/", "False" }, { "https://githubusercontent.com/", "False" }, { "https://evilgithubusercontent.com/", "False" }, { "https://a.b.githubusercontent.com/", "False" }, { "https://x.githubusercontent.com.evil.com/", "False" }, { "ftp://github.com/a", "False" }, { "file:///etc/passwd", "False" }, { "https://GITHUB.com/a", "True" }, { "https://127.0.0.1/a", "False" } };
            for (int i = 0; i < host.GetLength(0); i++) Is("host " + host[i, 0], Allowed(new Uri(host[i, 0])).ToString(), host[i, 1]);
            Is("same number", NumberOf("1.1.7"), NumberOf("1.1.7.0")); Is("higher", NumberOf("1.1.10") > NumberOf("1.1.9"), true); Is("line", NumberOf("1.2.0") > NumberOf("1.1.999"), true); foreach (string s in new string[] { "", null, "1", "1.", "1.1.7-beta", "v1.1.7", "1.1.7 ", "1.1.7\n", "1.1.1234567", "-1.2.3", "1.1.٣" }) Is("no number " + s, NumberOf(s), null);
            string sha = new string('a', 64), good = "version=1.1.7\nsha256=" + sha + "\nsize=800000\nnew=One\nnew=Two\nnew=Three\nnew=Four\n"; Found f = Found.Read(good); Is("text", f.Text, "1.1.7"); Is("size", f.Size, 800000L); Is("three lines", string.Join("/", f.Notes.ToArray()), "One/Two/Three"); Is("again", Found.Read(f.Write()).Write(), f.Write()); Is("Windows lines and a mark", Found.Read("\uFEFF" + good.Replace("\n", "\r\n")).Text, "1.1.7");
            f = Found.Read(good.Replace("One", new string('x', 200)).Replace("Two", "a\u0007b\u202Ec")); Is("cut", f.Notes[0].Length, 90); Is("no signs that can't be seen", f.Notes[1], "abc"); foreach (string s in new string[] { "", "<html>login</html>", good.Replace("version=1.1.7", "version=latest"), good.Replace(sha, "abc"), good.Replace("size=800000", "size=0"), good.Replace("size=800000", "size=-5"), good.Replace("size=800000", "size=99999999"), good.Replace("size=800000", ""), good.Replace("sha256", "sha1") }) Is("nonsense " + s.Replace("\n", " / "), Found.Read(s), null);
            Is("old", Right("C:\\x\\Build Guide.old.exe"), "C:\\x\\Build Guide.exe"); Is("old2", Right("C:\\x\\Build Guide.old2.exe"), "C:\\x\\Build Guide.exe"); Is("new", Right("C:\\x\\Build Guide.new.exe"), "C:\\x\\Build Guide.exe"); Is("own name", Right("C:\\x\\Build Guide.exe"), "C:\\x\\Build Guide.exe"); Is("a dot in the folder", Beside("C:\\x.y\\Build Guide.exe", ".old.exe"), "C:\\x.y\\Build Guide.old.exe");
            Is("quote", Quote("C:\\a b\\"), "\"C:\\a b\\\\\""); Is("quote in it", Quote("a\"b"), "\"a\\\"b\""); Is("backslash and quote", Quote("a\\\"b"), "\"a\\\\\\\"b\""); Is("nothing", Quote(""), "\"\"");
            Console.WriteLine(all + " checks, " + bad + " wrong"); return bad;
        }
    }
}
