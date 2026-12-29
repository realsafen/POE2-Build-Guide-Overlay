using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace BuildGuide
{
    /// <summary>
    /// Notices when Path of Building has saved something. Every two seconds it looks at names, times and sizes in the folder, nothing else.
    /// A file is only opened when it is new or changed and has come to rest. Settings.xml is never opened: it holds the login.
    /// It also looks at the file Path of Building writes at every Import (PobLive).
    /// </summary>
    sealed class PobWatch
    {
        /// <summary>Raised on a background thread: the file, when it was saved, what is in it, and whether that happened just now.</summary>
        public event Action<string, DateTime, PobFile, bool> Found;
        volatile string chosen = ""; volatile string folder; volatile bool stop;
        /// <summary>The folder it looks at, or null when there is none.</summary>
        public string Folder { get { return folder; } }
        public void Use(string dir) { chosen = dir ?? ""; }
        public void Start() { Thread t = new Thread(Watch); t.IsBackground = true; t.Name = "Path of Building"; t.Priority = ThreadPriority.BelowNormal; t.Start(); }
        public void Stop() { stop = true; }

        struct Stamp { public long Time, Size; public Stamp(FileInfo f) { Time = f.LastWriteTimeUtc.Ticks; Size = f.Length; } public bool Same(Stamp o) { return Time == o.Time && Size == o.Size; } }
        Dictionary<string, Stamp> known; const int AtStart = 60;           // so many of the newest files are read at the start

        void Watch()
        {
            while (!stop) { try { Look(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (Exception e) { Program.Log(e); } Thread.Sleep(2000); }
        }
        string live = ""; Stamp liveKnown; bool liveFirst = true;
        /// <summary>What Path of Building has just fetched from the game. Nobody has to press Save for it.</summary>
        void LookLive()
        {
            string f = PobLive.Find(chosen.Length > 0 ? chosen : folder, Program.PobFolder.Length > 0); if (f == null) return; if (f != live) { live = f; liveKnown = new Stamp(); Program.Say("Path of Building's own file found"); } FileInfo i = new FileInfo(f); Stamp s = new Stamp(i); if (s.Same(liveKnown)) return; bool first = liveFirst;
            if (!first) for (int n = 0; n < 10; n++) { Thread.Sleep(200); i.Refresh(); if (!i.Exists) return; Stamp t = new Stamp(i); if (t.Same(s)) break; s = t; }
            liveKnown = s; liveFirst = false; if (i.Length > 20000000) return; PobFile p; try { p = PobLive.Read(File.ReadAllText(f)); } catch (FormatException e) { Program.Say("pob import can't be read: " + e.Message); return; } if (p != null && Found != null) Found(f, i.LastWriteTime, p, !first);
        }
        void Look()
        {
            LookLive(); string dir = chosen.Length > 0 ? chosen : Pob.FindFolder(); if (dir != folder) { folder = dir; known = null; Program.Say("Path of Building folder " + (dir ?? "not found")); } if (dir == null || !Directory.Exists(dir)) return;
            List<FileInfo> all = new List<FileInfo>(); foreach (FileInfo f in new DirectoryInfo(dir).GetFiles("*.xml", SearchOption.AllDirectories)) if (Pob.IsBuildName(f.FullName)) all.Add(f);
            bool first = known == null; if (first) known = new Dictionary<string, Stamp>(); all.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc); });
            for (int i = 0; i < all.Count && !stop; i++)
            {
                Stamp s = new Stamp(all[i]), k; if (known.TryGetValue(all[i].FullName, out k) && k.Same(s)) continue; if (first && i >= AtStart) { known[all[i].FullName] = s; continue; }
                if (!first) { bool rest = false; for (int n = 0; n < 10 && !rest; n++) { Thread.Sleep(250); all[i].Refresh(); if (!all[i].Exists) break; Stamp t = new Stamp(all[i]); rest = t.Same(s); s = t; } if (!rest) continue; }
                Read(all[i], first); known[all[i].FullName] = s;
            }
        }
        void Read(FileInfo f, bool first)
        {
            string xml = File.ReadAllText(f.FullName); PobFile p; try { p = Pob.Read(xml); } catch (FormatException e) { if (!first) Program.Say("pob " + f.Name + " can't be read: " + e.Message); return; } if (Found != null) Found(f.FullName, f.LastWriteTime, p, !first);
        }
    }
}
