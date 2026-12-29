using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BuildGuide
{
    /// <summary>What was heard, and what it proves. Done: the quest or trial is finished. Fight: he is fighting that boss right now, so it is alive: takes back a Likely for the same step. Given: he has got the quest, or is on it.
    /// Likely: the boss is dead as far as one can hear. He heard it, then walked on alive and didn't hear it again: right 120 of 120 times in two whole campaigns, but no proof. Put the step aside, don't tick it.</summary>
    enum Proof { Done, Fight, Given, Likely }
    /// <summary>Step: id of the step in a build ("q3", "trial-1", "queen"), or "trial": the next trial that is still open.</summary>
    sealed class TalkFact { public string Step = "", Why = "", Areas = ""; public Proof Proof; public string Rule = ""; }        // Areas: where the sentence counts, "" = anywhere. Rule: the word from the table in tools/make-talk.py

    /// <summary>What NPCs and bosses say. The game writes what is said out loud into its log when the option "Output Dialogue To Chat" is on. Only sentences that prove something are inside the program, as fingerprints made by tools/make-talk.py.</summary>
    static class Talk
    {
        static readonly object gate = new object(); static readonly List<TalkFact> Nothing = new List<TalkFact>();
        static HashSet<string> speakers; static readonly Dictionary<ulong, string> said = new Dictionary<ulong, string>(); static readonly Dictionary<string, List<TalkFact>> facts = new Dictionary<string, List<TalkFact>>(); static readonly List<KeyValuePair<string, string[]>> system = new List<KeyValuePair<string, string[]>>();
        static void Load()
        {
            lock (gate)
            {
                if (speakers != null) return; HashSet<string> who = new HashSet<string>(); foreach (string line in (Game.Text("talk") ?? "").Split('\n'))
                {
                    if (line.Length < 2) continue; if (line[0] == '@') { who.UnionWith(line.Substring(1).Split(' ')); continue; } string[] p = line.Substring(1).Split('|'); List<TalkFact> l = new List<TalkFact>();
                    foreach (string x in p[1].Split(';')) { string[] f = x.Split(','); TalkFact t = new TalkFact(); t.Step = f[0]; t.Rule = f[1]; t.Areas = f[2]; t.Proof = f[1] == "done" ? Proof.Done : f[1] == "wait" ? Proof.Likely : f[1] == "fight" || f[1] == "busy" ? Proof.Fight : Proof.Given; t.Why = "heard " + p[0]; l.Add(t); } facts[p[0]] = l;
                    if (line[0] == '!') system.Add(new KeyValuePair<string, string[]>(p[0], p[2].Split(' '))); else foreach (string m in p[2].Split(' ')) said[ulong.Parse(m, NumberStyles.HexNumber, CultureInfo.InvariantCulture)] = p[0];
                }
                speakers = who;
            }
        }

        /// <summary>The game's name of a sentence ("Kabala_PreEmerge"), or null when it proves nothing. speaker and text as they stand in the log, speaker "" for a line of the game itself (": You have ..."). Fast: called for every such line. Never keeps or reports anything else: other players' chat looks the same in the log.</summary>
        public static string IdOf(string speaker, string text)
        {
            if (string.IsNullOrEmpty(text)) return null; Load(); string id;
            if (string.IsNullOrEmpty(speaker)) { foreach (KeyValuePair<string, string[]> s in system) if (All(text, s.Value)) return s.Key; return null; }
            string who = Letters(speaker, 99); if (speakers.Contains(who) && said.TryGetValue(Mark(who, text), out id)) return id;
            int i = speaker.IndexOf(','); if (i < 1) return null; who = Letters(speaker.Substring(0, i), 99) + ","; return speakers.Contains(who) && said.TryGetValue(Mark(who, text), out id) ? id : null;      // the title behind the name changes with patches. A player can't have a comma in his name
        }
        /// <summary>What the sentence proves by itself, never null. Better ask Ears: it also looks at the area and at what happens next.</summary>
        public static List<TalkFact> Facts(string id) { Load(); List<TalkFact> l; return id != null && facts.TryGetValue(id, out l) ? l : Nothing; }
        /// <summary>How many different sentences of a step follow this rule.</summary>
        internal static int Count(string step, string rule) { Load(); int n = 0; foreach (List<TalkFact> l in facts.Values) foreach (TalkFact f in l) if (f.Step == step && f.Rule == rule) n++; return n; }

        static bool All(string text, string[] words) { foreach (string w in words) if (text.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0) return false; return true; }
        /// <summary>Small letters and digits only, without marks like &lt;i&gt;{..}: quotes, dots and spaces are written differently here and there.</summary>
        static string Letters(string s, int most)
        {
            StringBuilder b = new StringBuilder(most); for (int i = 0; i < s.Length && b.Length < most; i++) { char c = s[i]; int end; if (c == '<' && (end = s.IndexOf('>', i)) > 0) i = end; else if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c)); } return b.ToString();
        }
        static ulong Mark(string who, string text) { ulong h = 14695981039346656037UL; foreach (char c in who + "|" + Letters(text, 60)) { h = (h ^ (byte)c) * 1099511628211UL; h = (h ^ (byte)(c >> 8)) * 1099511628211UL; } return h >> 12; }
    }

    /// <summary>
    /// Listens to the log of one character, line by line and in order, and says what is settled. Most bosses die without a word, so it also draws the one safe conclusion: he heard the boss in its area,
    /// didn't die after that, and walked on into another area. Party members and chat don't matter: only sentences of the game count, each only in its own area.
    /// </summary>
    sealed class Ears
    {
        const double Moment = 5, Quick = 4;       // seconds. Moment: what a boss says about a death comes within that time. Quick: who leaves that soon after a word of the boss has run away
        string area; bool down; DateTime downAt;  // down: he is dead, the boss is still talking
        readonly Dictionary<string, KeyValuePair<TalkFact, DateTime>> fights = new Dictionary<string, KeyValuePair<TalkFact, DateTime>>(); readonly HashSet<string> likely = new HashSet<string>(), settled = new HashSet<string>(), parts = new HashSet<string>(); TalkFact last; DateTime lastAt;      // fights: by step, in this visit, and when he was heard last. last: a "dead" that waits a moment, he may have died with it
        static readonly List<TalkFact> Nothing = new List<TalkFact>();
        public Ears(string area) { this.area = area ?? ""; }

        /// <summary>Every line of the log, in order. me: the name of this character. Returns what this line settles, mostly an empty list. Don't change it.</summary>
        public List<TalkFact> Take(LogLine l, string me)
        {
            if (l == null) return Nothing; List<TalkFact> r = null; bool died = l.What == What.Slain && l.Name == me;
            if (last != null && died && (l.At - lastAt).TotalSeconds <= Moment) { likely.Remove(last.Step); Add(ref r, last, Proof.Fight, "said when he died"); last = null; }
            if (last != null && (l.At - lastAt).TotalSeconds > Moment) { settled.Add(last.Step); Add(ref r, last, Proof.Done, last.Why); last = null; }
            if (died) { down = true; downAt = l.At; fights.Clear(); }
            else if (l.What == What.Area)
            {
                if (l.Id != area) foreach (KeyValuePair<TalkFact, DateTime> f in fights.Values) if (f.Key.Rule == "fight" && (l.At - f.Value).TotalSeconds >= Quick && !settled.Contains(f.Key.Step) && likely.Add(f.Key.Step)) Add(ref r, f.Key, Proof.Likely, "heard the boss in " + area + " and walked on alive");
                fights.Clear(); down = false; area = l.Id;
            }
            else if (l.What == What.Login || l.What == What.Open) { fights.Clear(); down = false; }      // logged out in the middle of a fight: nobody knows how it ended
            else if (l.What == What.Talk) foreach (TalkFact f in Talk.Facts(l.Id)) if (Here(f)) Heard(f, l, ref r);
            return r ?? Nothing;
        }
        /// <summary>The player says it isn't done after all: listen again.</summary>
        public void Forget(string step) { settled.Remove(step); likely.Remove(step); parts.RemoveWhere(delegate(string id) { foreach (TalkFact f in Talk.Facts(id)) if (f.Step == step) return true; return false; }); }
        void Heard(TalkFact f, LogLine l, ref List<TalkFact> r)
        {
            bool taunt = down && (l.At - downAt).TotalSeconds <= Moment;
            switch (f.Rule)
            {
                case "fight": case "busy": if (down || settled.Contains(f.Step)) return; fights[f.Step] = new KeyValuePair<TalkFact, DateTime>(f, l.At); likely.Remove(f.Step); Add(ref r, f, Proof.Fight, f.Why); return;
                case "wait": if (taunt || settled.Contains(f.Step)) return; fights.Remove(f.Step); likely.Add(f.Step); last = f; lastAt = l.At; Add(ref r, f, Proof.Likely, f.Why); return;
                case "part": if (parts.Add(l.Id) && Heard(f.Step) == Talk.Count(f.Step, "part")) { settled.Add(f.Step); Add(ref r, f, Proof.Done, f.Why); } else Add(ref r, f, Proof.Given, f.Why); return;
                case "done": fights.Remove(f.Step); if (f.Step != "trial") settled.Add(f.Step); Add(ref r, f, Proof.Done, f.Why); return;
                default: Add(ref r, f, f.Proof, f.Why); return;
            }
        }
        int Heard(string step) { int n = 0; foreach (string id in parts) foreach (TalkFact f in Talk.Facts(id)) if (f.Step == step) n++; return n; }
        /// <summary>A sentence counts only where it belongs. An entry that ends with _ stands for all areas that begin like that.</summary>
        bool Here(TalkFact f)
        {
            if (f.Areas.Length == 0 || area.Length == 0) return true; foreach (string a in f.Areas.Split(' ')) if (a == area || a[a.Length - 1] == '_' && area.StartsWith(a, StringComparison.Ordinal)) return true; return false;
        }
        static void Add(ref List<TalkFact> r, TalkFact f, Proof proof, string why) { if (r == null) r = new List<TalkFact>(); TalkFact n = new TalkFact(); n.Step = f.Step; n.Areas = f.Areas; n.Rule = f.Rule; n.Proof = proof; n.Why = why; r.Add(n); }
    }
}
