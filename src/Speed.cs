using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace BuildGuide
{
    /// <summary>How long the program takes for its work, measured while it works. For the page "Speed" and one line in the diary. Any thread may write here.</summary>
    static class Speed
    {
        public const string Start = "start", Ready = "ready", Pop = "pop", Click = "click", Draw = "draw", Shot = "shot", Read = "read", Tree = "tree", Cpu = "cpu", Memory = "memory";
        /// <summary>One line of the page. Goal: it is fast enough up to there. Typical: the middle one of the last ones. Worst: since the start.</summary>
        public sealed class Line { public readonly string Id, Name, Unit; public readonly double Goal; public int Count; public double Typical, Worst; internal readonly List<double> Last = new List<double>(); internal int At; public bool Good { get { return Typical <= Goal; } } internal Line(string id, string name, double goal, string unit) { Id = id; Name = name; Goal = goal; Unit = unit; } }
        static readonly Line[] all =
        {
            new Line(Start, "Start until the overlay is there", 2000, "ms"), new Line(Ready, "Start until it knows your character", 6000, "ms"), new Line(Pop, "Line in the game’s log until the pop-up", 100, "ms"), new Line(Click, "A click on a button", 100, "ms"), new Line(Draw, "Drawing the overlay", 40, "ms"),
            new Line(Shot, "Taking a picture of the game", 60, "ms"), new Line(Read, "Reading inventory, skills or character", 1000, "ms"), new Line(Tree, "Reading the passive tree", 500, "ms"), new Line(Cpu, "Share of your processor", 1, "%"), new Line(Memory, "Memory", 250, "MB")
        };
        const int Keep = 60;
        public static void Add(string id, double v)
        {
            lock (all) { Line l = Array.Find(all, delegate(Line x) { return x.Id == id; }); if (l.Last.Count < Keep) l.Last.Add(v); else l.Last[l.At] = v; l.At = (l.At + 1) % Keep; l.Count++; l.Worst = Math.Max(l.Worst, v); List<double> s = new List<double>(l.Last); s.Sort(); l.Typical = s[s.Count / 2]; }
        }
        public static double Since(long tick) { return (Stopwatch.GetTimestamp() - tick) * 1000.0 / Stopwatch.Frequency; }
        /// <summary>Copies of all lines, so nothing changes while they are drawn.</summary>
        public static List<Line> All() { lock (all) { List<Line> r = new List<Line>(); foreach (Line l in all) { Line c = new Line(l.Id, l.Name, l.Goal, l.Unit); c.Count = l.Count; c.Typical = l.Typical; c.Worst = l.Worst; r.Add(c); } return r; } }

        static double born = -1; static TimeSpan used; static long usedAt;
        /// <summary>Milliseconds since Windows started this program.</summary>
        public static double Age() { if (born < 0) using (Process p = Process.GetCurrentProcess()) born = Math.Max(0, (DateTime.Now - p.StartTime).TotalMilliseconds) - Since(0); return born + Since(0); }
        /// <summary>Processor time since the last call and memory. The share is that of the whole processor, as the task manager shows it.</summary>
        public static void Sample()
        {
            using (Process p = Process.GetCurrentProcess())
            {
                TimeSpan t = p.TotalProcessorTime; double ms = usedAt == 0 ? 0 : Since(usedAt); if (ms > 500) Add(Cpu, (t - used).TotalMilliseconds / ms * 100 / Environment.ProcessorCount); used = t; usedAt = Stopwatch.GetTimestamp(); Add(Memory, p.PrivateMemorySize64 / 1048576.0);
            }
        }
        public static string Show(double v, string unit) { return v.ToString(unit == "%" ? "0.0" : "0", CultureInfo.InvariantCulture) + (unit == "%" ? "%" : " " + unit); }
        /// <summary>All in one line each, for the diary and for the button "Copy".</summary>
        public static string Text(string between) { List<string> l = new List<string>(); foreach (Line x in All()) if (x.Count > 0) l.Add((between.Contains("\n") ? x.Name : x.Id) + ": " + Show(x.Typical, x.Unit) + ", worst " + Show(x.Worst, x.Unit) + ", " + x.Count + "x"); return string.Join(between, l.ToArray()); }
    }
}
