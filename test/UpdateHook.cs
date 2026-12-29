using System;
using System.Diagnostics;

namespace BuildGuide
{
    // The way in for tests: sends the updater to a stand-in for GitHub on this PC, and pulls the plug at chosen moments. The real program can't be sent there by accident or on purpose:
    // this is a file of its own in "test", the program is built from src\*.cs only (build.bat, make.sh and tools/release.py alike), and release.py refuses an exe that holds the name below.
    sealed partial class Updater
    {
        static Updater()
        {
            string r = Environment.GetEnvironmentVariable("BUILDGUIDE_UPDATE_TEST"), p = Environment.GetEnvironmentVariable("BUILDGUIDE_UPDATE_PATIENCE"); if (string.IsNullOrEmpty(r)) return; Root = r; Patience = string.IsNullOrEmpty(p) ? 3000 : int.Parse(p);
        }
        static partial void Also(Uri u, ref bool allowed) { if (u.Host == "127.0.0.1" && Root.IndexOf("://127.0.0.1:", StringComparison.Ordinal) > 0) allowed = true; }
        static partial void PowerCut(string where) { if (Environment.GetEnvironmentVariable("BUILDGUIDE_UPDATE_CUT") == where.Replace(" ", "_")) Process.GetCurrentProcess().Kill(); }
    }
}
