using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace BuildGuide
{
    /// <summary>
    /// What the game's own settings file says about its keys and the option "Output Dialogue To Chat". Only these lines are kept, nothing is ever written there. The part [LOGIN] is skipped.
    /// A key stands there as its Windows number, "81 2" is Ctrl+Q. Other second numbers are not known for certain, such a key counts as unknown.
    /// </summary>
    sealed class GameOptions
    {
        public const string Name = "poe2_production_Config.ini"; public const int Unknown = -1, Shut = 4;
        static readonly string[] Lines = { "open_inventory_panel", "open_skill_panel", "open_character_panel", "open_passive_skills_panel", "close_panels" };      // the first four in the order of KeyWatch.Windows
        /// <summary>What was read last, or null.</summary>
        public static volatile GameOptions Last;
        public readonly int[] Keys = { Unknown, Unknown, Unknown, Unknown, Unknown };      // as in Settings: number plus Ctrl. 0: the game has no key for it
        public int Talk = Unknown;                                  // 1: the option is on. 0: off
        public bool Any { get { return Talk != Unknown || Array.Exists(Keys, delegate(int k) { return k != Unknown; }); } }

        /// <summary>The file of the game that was played last, or null.</summary>
        public static string Find()
        {
            string best = null; DateTime at = DateTime.MinValue; foreach (string d in Pob.DocumentFolders()) { string f = Path.Combine(d, "My Games", "Path of Exile 2", Name); if (!File.Exists(f)) continue; DateTime t = File.GetLastWriteTimeUtc(f); if (best == null || t > at) { best = f; at = t; } } return best;
        }
        public static GameOptions Read(string file) { using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader r = new StreamReader(f)) return Read(r); }
        public static GameOptions Read(TextReader r)
        {
            GameOptions o = new GameOptions(); Dictionary<string, string> mouse = new Dictionary<string, string>(), wasd = new Dictionary<string, string>(); string part = "", moves = "", line;
            while ((line = r.ReadLine()) != null)
            {
                line = line.Trim('\uFEFF', ' ', '\t'); if (line.StartsWith("[", StringComparison.Ordinal)) { part = line; continue; } bool keys = part == "[ACTION_KEYS]", other = part == "[WASD_ACTION_KEYS]"; if (!keys && !other && part != "[UI]") continue;
                int e = line.IndexOf('='); if (e < 1) continue; string name = line.Substring(0, e).Trim(), v = line.Substring(e + 1).Trim();
                if (part == "[UI]") { if (name == "output_all_dialogue_to_chat") o.Talk = v == "true" ? 1 : v == "false" ? 0 : Unknown; else if (name == "use_wasd_to_move") moves = v; } else if (Array.IndexOf(Lines, name) >= 0) (keys ? mouse : wasd)[name] = v;
            }
            for (int i = 0; i < Lines.Length; i++)      // the game has one list for each way of moving. Not known which one is in use: only what both say alike
            {
                string a, b; bool one = mouse.TryGetValue(Lines[i], out a), two = wasd.TryGetValue(Lines[i], out b); o.Keys[i] = moves == "true" && two ? Key(b) : moves == "false" && one ? Key(a) : one && two ? a == b ? Key(a) : Unknown : one ? Key(a) : two ? Key(b) : Unknown;
            }
            return o;
        }
        static int Key(string v)
        {
            string[] p = v.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); int vk, with = 0; if (p.Length < 1 || p.Length > 2 || !int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out vk) || p.Length == 2 && !int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out with)) return Unknown;
            return vk == 0 ? 0 : vk > 254 || with != 0 && with != 2 ? Unknown : vk | (with == 2 ? Settings.Ctrl : 0);
        }

        /// <summary>Takes the game's keys over. A key he has chosen here himself stays, until he gives the window another key in the game. True when something is different now.</summary>
        public bool Into(Settings s)
        {
            string[] old = s.GameKeys.Split(','); bool news = false; int[] own = Own(s); string[] seen = new string[Keys.Length];
            for (int i = 0; i < Keys.Length; i++) { string was = i < old.Length ? old[i] : "", now = Keys[i] == Unknown ? was : Keys[i].ToString(CultureInfo.InvariantCulture); seen[i] = now; if (now != was && own[i] != Keys[i]) { own[i] = Keys[i]; news = true; } }
            string all = string.Join(",", seen); if (all == s.GameKeys) return false; s.GameKeys = all; s.KeyBag = own[0]; s.KeySkills = own[1]; s.KeySheet = own[2]; s.KeyTree = own[3]; s.KeyShut = own[4]; return news;
        }
        static int[] Own(Settings s) { return new int[] { s.KeyBag, s.KeySkills, s.KeySheet, s.KeyTree, s.KeyShut }; }
        /// <summary>The keys in use are the ones the game's file names.</summary>
        public bool Same(Settings s) { int[] own = Own(s); for (int i = 0; i < 4; i++) if (Keys[i] != own[i]) return false; return true; }
        /// <summary>For the diary.</summary>
        public override string ToString() { return string.Join(", ", Array.ConvertAll<int, string>(Keys, delegate(int k) { return k == Unknown ? "?" : Settings.KeyName(k); })) + ", dialogue " + (Talk == 1 ? "on" : Talk == 0 ? "off" : "?"); }
    }
}
