using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace BuildGuide
{
    /// <summary>
    /// A build from a page that programs may not read. Maxroll forbids that (https://maxroll.gg/robots.txt), so this program never asks that site for anything: it opens the page in the player's own browser, he clicks the export button there,
    /// and the .build files that he downloads from then on are found here. Only names and times of files ending in .build are looked at, and only while he waits for them.
    /// </summary>
    sealed class Fetch
    {
        public const int Minutes = 30;                              // after that nobody waits any more
        public readonly string Url; public readonly DateTime Since; readonly List<string> places; public List<string> Files = new List<string>();      // Files: found so far, the oldest first
        public Fetch(string url, DateTime since, List<string> where) { Url = url; Since = since; places = where; }

        /// <summary>The address of a build page on Maxroll. "": it isn't a link to Maxroll. wrong: a sentence for the player when it is one, but without a build for this game.</summary>
        public static string Page(string text, out string wrong)
        {
            wrong = ""; string t = (text ?? "").Trim(); Uri u; if (t.Length == 0 || t.Length > 400 || t.IndexOfAny(new char[] { ' ', '\n', '\r', '\t', '"', '<', '>' }) >= 0) return ""; if (t.StartsWith("maxroll.gg/", StringComparison.OrdinalIgnoreCase) || t.StartsWith("www.maxroll.gg/", StringComparison.OrdinalIgnoreCase)) t = "https://" + t;
            if (!Uri.TryCreate(t, UriKind.Absolute, out u) || u.Scheme != "https" && u.Scheme != "http" || u.Host != "maxroll.gg" && u.Host != "www.maxroll.gg" || !u.IsDefaultPort || u.UserInfo.Length > 0) return "";
            string[] p = u.AbsolutePath.Split(new char[] { '/' }, StringSplitOptions.RemoveEmptyEntries); if (p.Length == 0 || p[0] != "poe2") { wrong = p.Length > 0 && p[0] == "poe" ? "That build is for the first Path of Exile" : "That page isn’t about Path of Exile 2"; return ""; }
            if (p.Length < 3 || Array.IndexOf(new string[] { "news", "tierlists", "tier-lists", "getting-started", "resources", "category" }, p[1]) >= 0) { wrong = "There is no build on that page. Copy the link of a build guide"; return ""; } return "https://maxroll.gg" + u.AbsolutePath;
        }

        /// <summary>His folder for downloads, and the game's own folder for builds: some save the files right there.</summary>
        public static List<string> Places()
        {
            List<string> r = new List<string>(); string d = Downloads(); if (d.Length > 0) r.Add(d); if (Pob.Documents.Length > 0) r.Add(Path.Combine(Pob.Documents, "Downloads")); string g = BuildFile.Folder(); if (g != null) r.Add(g); return r;
        }
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint how, IntPtr token, out IntPtr path);
        static string Downloads()
        {
            if (Pob.Documents.Length > 0) return ""; IntPtr p = IntPtr.Zero; try { if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) == 0) return Marshal.PtrToStringUni(p) ?? ""; } catch (EntryPointNotFoundException) { } catch (DllNotFoundException) { } finally { if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p); }
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); return home.Length > 0 ? Path.Combine(home, "Downloads") : "";
        }

        /// <summary>A file from before he opened the page: from the last day when its name has the words of the address in it, or from the last hour. He may have downloaded first, or have opened the page once more.</summary>
        bool Fits(string name, DateTime at)
        {
            if (at >= Since.AddSeconds(-2)) return true; if (at >= Since.AddMinutes(-60)) return true; if (at < Since.AddHours(-24)) return false; string n = name.ToLowerInvariant(); int hits = 0; foreach (string w in Url.Substring(Url.LastIndexOf('/') + 1).ToLowerInvariant().Split('-')) { if (w.Length < 3 || w == "build" || w == "guide") continue; if (n.IndexOf(w, StringComparison.Ordinal) < 0) return false; hits++; } return hits >= 2;
        }
        /// <summary>The build a file belongs to, from its name: "Lvl_1-30_-_Cyclone (1)" gives "Cyclone".</summary>
        static string Of(string file) { string stage, rest; Route.Parts(System.Text.RegularExpressions.Regex.Replace(Path.GetFileNameWithoutExtension(file).Replace('_', ' '), @"\s*\(\d+\)$", ""), out stage, out rest); return rest.Length > 0 ? rest : stage; }
        /// <summary>In the background. All .build files that came since he opened the page, and older ones that fit (only the newest build of those), without those this program writes for the game.</summary>
        public List<string> Look()
        {
            List<KeyValuePair<DateTime, string>> l = new List<KeyValuePair<DateTime, string>>(); foreach (string d in places)
            {
                try
                {
                    if (!Directory.Exists(d)) continue; foreach (FileInfo f in new DirectoryInfo(d).GetFiles("*.build"))
                    {
                        if (!f.Extension.Equals(".build", StringComparison.OrdinalIgnoreCase) || f.Length < 2 || f.Length > Pob.MaxText || f.Name.StartsWith("Build Guide", StringComparison.OrdinalIgnoreCase)) continue; DateTime at = f.CreationTimeUtc > f.LastWriteTimeUtc ? f.CreationTimeUtc : f.LastWriteTimeUtc; if (Fits(f.Name, at)) l.Add(new KeyValuePair<DateTime, string>(at, f.FullName));
                    }
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            l.Sort(delegate(KeyValuePair<DateTime, string> a, KeyValuePair<DateTime, string> b) { return a.Key != b.Key ? a.Key.CompareTo(b.Key) : string.CompareOrdinal(a.Value, b.Value); }); if (l.Count > 0) { string newest = Of(l[l.Count - 1].Value); l.RemoveAll(delegate(KeyValuePair<DateTime, string> x) { return x.Key < Since.AddSeconds(-2) && Of(x.Value) != newest; }); } return l.ConvertAll<string>(delegate(KeyValuePair<DateTime, string> x) { return x.Value; });
        }
        /// <summary>The texts of the files. The same stage downloaded twice counts once. names: how the files are called, a stage without a level in its name may have one there.</summary>
        public static string[] Read(List<string> files, out string[] names)
        {
            List<string> t = new List<string>(), n = new List<string>(); foreach (string f in files) { string s = File.ReadAllText(f); if (t.Contains(s)) continue; t.Add(s); n.Add(Path.GetFileNameWithoutExtension(f)); } names = n.ToArray(); return t.ToArray();
        }
    }
}
