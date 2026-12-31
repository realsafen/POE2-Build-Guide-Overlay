using System;
using System.IO;

namespace BuildGuide
{
    /// <summary>The game's settings file: right keys, right part of the file, nothing taken that isn't certain, and his own choice stays.</summary>
    static class OptionsTest
    {
        static int checks, wrong; static void Is(object have, object want, string what) { checks++; if (!Equals(have, want)) { wrong++; Console.WriteLine("WRONG " + what + ": " + have + " instead of " + want); } }
        static GameOptions Read(string s) { return GameOptions.Read(new StringReader(s.Replace("|", "\r\n"))); }
        const string Usual = "[LOGIN]|open_inventory_panel=1|[UI]|output_all_dialogue_to_chat=true|use_wasd_to_move=true|[ACTION_KEYS]|open_character_panel=67|open_inventory_panel=73|open_passive_skills_panel=80|close_panels=32|open_skill_panel=71|[WASD_ACTION_KEYS]|open_character_panel=67|open_inventory_panel=66|open_passive_skills_panel=80 2|close_panels=32|open_skill_panel=0|[NOTIFICATIONS]|open_inventory_panel=5";
        static int Main()
        {
            GameOptions o = Read(Usual); Is(o.ToString(), "B, none, C, Ctrl+P, Space, dialogue on", "WASD"); Is(Read(Usual.Replace("move=true", "move=false")).ToString(), "I, G, C, P, Space, dialogue on", "mouse"); Is(Read(Usual.Replace("use_wasd_to_move=true|", "")).ToString(), "?, ?, C, ?, Space, dialogue on", "way of moving not known");
            Is(Read("[UI]|output_all_dialogue_to_chat=false").ToString(), "?, ?, ?, ?, ?, dialogue off", "no keys"); Is(Read("").Any, false, "empty"); Is(Read("[ACTION_KEYS]|open_inventory_panel=73 4|open_skill_panel=abc|open_character_panel=999|open_passive_skills_panel=|close_panels").Any, false, "what isn't certain");
            Is(Read("\uFEFF [ACTION_KEYS] |open_inventory_panel = 73 |open_passive_skills_panel=5").ToString(), "I, ?, ?, Mouse 4, ?, dialogue ?", "spaces");
            string dir = Path.Combine(Path.GetTempPath(), "options-test"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Settings s = new Settings(dir); Is(o.Into(s), true, "first time"); Is(Settings.KeyName(s.KeyBag) + Settings.KeyName(s.KeyTree) + Settings.KeyName(s.KeyShut), "BCtrl+PSpace", "taken over"); Is(o.Same(s), true, "same"); s.Save();
            s = new Settings(dir); Is(s.KeySkills, 0, "no key is kept"); Is(s.KeyBag, (int)'B', "kept"); Is(o.Into(s), false, "nothing new"); s.KeyBag = 'X'; Is(o.Into(s), false, "his own choice"); Is(s.KeyBag, (int)'X', "his own choice stays"); Is(o.Same(s), false, "not the same");
            Is(Read(Usual.Replace("=66", "=74")).Into(s), true, "new key in the game"); Is(s.KeyBag, (int)'J', "the game's new key"); Is(Read("").Into(s), false, "nothing known"); Is(s.KeyBag, (int)'J', "stays"); s.Reset(); Is(s.KeyBag, (int)'I', "reset"); Is(s.HoldBit, Settings.Ctrl, "hold key"); Is(o.Into(s), true, "again after a reset");
            s = new Settings(dir + "2"); Is(Read(Usual.Replace("move=true", "move=false")).Into(s), true, "only the closing key is new"); Is(s.KeyShut, 32, "closing key");
            for (int i = 0; i < 1000; i++) Speed.Add(Speed.Pop, i < 940 ? 500 : i - 940); Speed.Line l = Speed.All().Find(delegate(Speed.Line x) { return x.Id == Speed.Pop; }); Is(l.Typical, 30.0, "middle of the last 60"); Is(l.Worst, 500.0, "worst"); Is(l.Count, 1000, "count"); Speed.Sample(); System.Threading.Thread.Sleep(600); Speed.Sample(); Is(Speed.Text(" | ").Contains("cpu"), true, "processor");
            Console.WriteLine(wrong == 0 ? "OK, " + checks + " checks" : wrong + " wrong"); return wrong == 0 ? 0 : 1;
        }
    }
}
