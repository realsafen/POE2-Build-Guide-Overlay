using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace BuildGuide
{
    /// <summary>What the player chose, kept as readable lines in settings.txt under AppData. Every public field that isn't readonly is one line of the file.</summary>
    sealed class Settings
    {
        // keys: the Windows key number, plus 0x10000 for Ctrl, 0x20000 for Shift, 0x40000 for Alt
        public const int Ctrl = 0x10000, Shift = 0x20000, Alt = 0x40000;
        public int KeyOpen = 0x74, KeyLock = 0x74 | Ctrl, KeyDone = 0x74 | Shift, KeyBig = 0x74 | Ctrl | Shift;      // F5 with nothing, Ctrl, Shift, Ctrl+Shift
        public bool Locked, Big, Up = true; public string Tab = "Now"; public float Size = 1f, Solid = 0.94f;     // Size: 0.7 to 2, everything grows together
        public int X = int.MinValue, Y = int.MinValue, PopX = int.MinValue, PopY = int.MinValue;
        public bool Pops = true, PopSound, PopTown; public int PopSeconds = 9;
        public string Build = "", Character = "", LogFile = "", PobFolder = ""; public bool WithWindows, ItemCheck = true, GameFile = true;       // GameFile: keep the game's own .build file up to date
        public bool Look = true, LookKeep; public int KeyBag = 'I', KeySkills = 'G', KeySheet = 'C', KeyTree = 'P', KeyShut;      // KeyShut: closes all windows of the game, like Esc. Look: one picture of the game when he opens or closes one of these four windows. The keys are the game's own. LookKeep: keep those windows as pictures in the folder "pictures", to find mistakes
        public string GameKeys = "";                                // the same keys as the game's settings file named them last. Only when that changes, they are taken over again
        public string HoldKey = "Ctrl";                             // while it is held over the locked overlay, its buttons work: "Ctrl", "Alt", "Shift" or "Off"
        public int HoldBit { get { return HoldKey == "Ctrl" ? Ctrl : HoldKey == "Alt" ? Alt : HoldKey == "Shift" ? Shift : 0; } }
        public bool TreeOpen = true, Tips = true;      // TreeOpen: the Tree page comes up by itself with the game's passive tree, when there are points to spend. Tips: pop-ups about quest items and things not to miss in an area
        public string Talk = "";       // his answer on the first page, about the game's option "Output Dialogue To Chat": "" not asked yet, "later", or "done" and when
        public bool TalkDone { get { return Talk.StartsWith("done", StringComparison.Ordinal); } }
        public DateTime TalkAt { get { DateTime t; return TalkDone && Talk.Length > 5 && DateTime.TryParseExact(Talk.Substring(5), "yyyy-MM-dd HH:mm:ss", En, DateTimeStyles.None, out t) ? t : DateTime.MinValue; } }
        public string Theme = "Midnight"; public bool Pictures = true, LivePrices = true;      // Theme: one of Theme.All. Pictures: the game's own pictures of skills and items, otherwise the program's signs
        public bool UpdateCheck = true; public string UpdateFrom = "";      // look for a newer version once a day. UpdateFrom: his own address for it, "" = the one built into the exe
        public string Version = "", Picked = "";          // Version: of the program that used this file last, a newer one closes an older one that is still open. Picked: the .build file the game has loaded last
        readonly string file; public readonly string Folder; static readonly CultureInfo En = CultureInfo.InvariantCulture;

        Settings() { }
        public Settings(string folder)
        {
            Folder = folder; file = Path.Combine(folder, "settings.txt"); string[] lines = new string[0]; try { Directory.CreateDirectory(folder); if (File.Exists(file)) lines = File.ReadAllLines(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (string line in lines) { int e = line.IndexOf('='); if (e < 1) continue; FieldInfo f = typeof(Settings).GetField(line.Substring(0, e).Trim(), BindingFlags.Public | BindingFlags.Instance); if (f != null && !f.IsInitOnly) Put(f, line.Substring(e + 1).Trim()); } Sane();
        }
        void Put(FieldInfo f, string v)
        {
            int i; float d; if (f.FieldType == typeof(string)) f.SetValue(this, v); else if (f.FieldType == typeof(bool)) { if (v == "yes" || v == "no") f.SetValue(this, v == "yes"); }
            else if (f.FieldType == typeof(float)) { if (float.TryParse(v, NumberStyles.Float, En, out d)) f.SetValue(this, d); }
            else if (f.Name.StartsWith("Key", StringComparison.Ordinal)) { i = KeyFrom(v); if (i > 0 || v == "0" && f.Name != "KeyOpen") f.SetValue(this, i); } else if (int.TryParse(v, NumberStyles.Integer, En, out i)) f.SetValue(this, i);
        }
        string Get(FieldInfo f)
        {
            object v = f.GetValue(this); if (v is bool) return (bool)v ? "yes" : "no"; if (v is float) return ((float)v).ToString("0.###", En); if (!(v is int)) return (string)v ?? ""; int i = (int)v; if (!f.Name.StartsWith("Key", StringComparison.Ordinal)) return i.ToString(En);
            return ((i & Ctrl) != 0 ? "Ctrl+" : "") + ((i & Shift) != 0 ? "Shift+" : "") + ((i & Alt) != 0 ? "Alt+" : "") + (i & 0xFFFF).ToString(En);
        }
        static int KeyFrom(string v) { int k = 0, n; foreach (string p in v.Split('+')) if (p == "Ctrl") k |= Ctrl; else if (p == "Shift") k |= Shift; else if (p == "Alt") k |= Alt; else if (int.TryParse(p, NumberStyles.None, En, out n) && n > 0 && n < 255) k |= n; else return 0; return (k & 0xFFFF) == 0 ? 0 : k; }
        void Sane() { Size = Between(Size, 0.7f, 2f); Solid = Between(Solid, 0.3f, 1f); PopSeconds = Math.Max(3, Math.Min(60, PopSeconds)); if (Tab.Length == 0) Tab = "Now"; }

        public void Save()
        {
            Sane(); List<string> o = new List<string>(); foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance)) if (!f.IsInitOnly) o.Add(f.Name + "=" + Get(f)); Write(file, string.Join("\r\n", o.ToArray()) + "\r\n");
        }
        /// <summary>Everything back to normal. The build, the character and the progress stay.</summary>
        public void Reset() { Settings n = new Settings(); foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance)) if (!f.IsInitOnly && Array.IndexOf(Stay, f.Name) < 0) f.SetValue(this, f.GetValue(n)); Save(); }
        static readonly string[] Stay = { "Build", "Character", "Version", "Picked", "UpdateFrom", "Talk" };
        /// <summary>Writes a new file next to the old one and swaps them, so a power cut never leaves half a file. False when Windows doesn't allow it.</summary>
        public static bool Write(string path, string text)
        {
            string t = path + ".new"; try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(t, text); if (File.Exists(path)) File.Replace(t, path, null); else File.Move(t, path); return true; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { File.WriteAllText(path, text); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        public static float Between(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }
        public static string KeyName(int key)
        {
            string s = ""; if ((key & Ctrl) != 0) s += "Ctrl+"; if ((key & Shift) != 0) s += "Shift+"; if ((key & Alt) != 0) s += "Alt+"; int vk = key & 0xFFFF; if (vk == 0) return "none"; if (vk == 5) return s + "Mouse 4"; if (vk == 6) return s + "Mouse 5"; Keys k = (Keys)vk;
            if (k >= Keys.D0 && k <= Keys.D9) return s + ((char)vk).ToString(); if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return s + "Num " + (vk - (int)Keys.NumPad0);
            switch (k) { case Keys.Oemtilde: return s + "`"; case Keys.OemMinus: return s + "-"; case Keys.Oemplus: return s + "="; case Keys.Oemcomma: return s + ","; case Keys.OemPeriod: return s + "."; case Keys.OemOpenBrackets: return s + "["; case Keys.Oem6: return s + "]"; case Keys.Oem5: return s + "\\"; case Keys.Oem1: return s + ";"; case Keys.Oem7: return s + "'"; case Keys.OemQuestion: return s + "/"; case Keys.Capital: return s + "Caps Lock"; case Keys.Next: return s + "Page Down"; case Keys.Prior: return s + "Page Up"; case Keys.Back: return s + "Backspace"; case Keys.Return: return s + "Enter"; }
            return s + k;
        }
    }
}
