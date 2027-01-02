using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BuildGuide
{
    /// <summary>All builds: the one inside the program, and the ones he loaded himself. Those are files in the folder "builds".</summary>
    sealed class Shelf
    {
        readonly string dir; public readonly List<Build> All = new List<Build>();
        public Shelf(string folder)
        {
            dir = folder; Program.Try(delegate { All.AddRange(Live.Over(Game.Builds())); }); if (!Directory.Exists(dir)) return;
            foreach (string f in Directory.GetFiles(dir, "*.json")) { string file = f; Program.Try(delegate { Build b = Build.Read(File.ReadAllText(file)); b.Id = Path.GetFileNameWithoutExtension(file); if (Find(b.Id) == null) All.Add(b); }); }
        }
        public Build Find(string id) { foreach (Build b in All) if (b.Id == id) return b; return null; }
        /// <summary>The same build loaded again takes the place of the old one, and the progress in it stays.</summary>
        public void Keep(Build b) { Build old = Find(b.Id); if (old != null) All[All.IndexOf(old)] = b; else All.Add(b); Settings.Write(Path.Combine(dir, b.Id + ".json"), b.Write()); }
        /// <summary>A repaired one from the page takes the place of the one inside the program.</summary>
        public void Swap(Build b) { Build old = Find(b.Id); if (old != null && old.BuiltIn) All[All.IndexOf(old)] = b; }
        public bool Remove(string id) { Build b = Find(id); if (b == null || b.BuiltIn) return false; All.Remove(b); try { File.Delete(Path.Combine(dir, id + ".json")); } catch (IOException) { } catch (UnauthorizedAccessException) { } return true; }

        /// <summary>A build from a Path of Building code or file, or from .build files of the game: several of those are the stages of one build. Throws FormatException with a sentence for the player.</summary>
        public static Build From(string[] texts, string[] names)
        {
            List<string> stages = new List<string>(); foreach (string x in texts) { string t = x.Trim().TrimStart('\uFEFF'); if (t.Length > 0) stages.Add(t); } if (stages.Count == 0) throw new FormatException("There is no text on the clipboard. Copy the code first"); string first = stages[0], name = names[0]; Build b; if (stages.Exists(Ours)) { if (stages.Count > 1) throw new FormatException("This kind of build is loaded one file at a time"); return Whole(first); }
            if (first[0] == '{') b = stages.Count == 1 ? BuildFile.Read(first, name) : BuildFile.Read(stages, names, ""); else if (stages.Count > 1) throw new FormatException("Only .build files can be loaded together. Take one file"); else if (first.Length < 400 && first.IndexOf("://", StringComparison.Ordinal) > 0) throw new FormatException("That's a link. Open it in your browser and copy the code there");
            else b = Pob.ToBuild(Pob.Read(first[0] == '<' ? first : Pob.Decode(first)), name); b.BuiltIn = false; if (b.Name.Length == 0) b.Name = name.Length > 0 ? name : "My build"; b.Id = Slug(b.Name) + "-" + Sha1(string.Join("\n", stages.ToArray())).Substring(0, 6); return b;
        }
        /// <summary>A whole build in this program's own format, like those in the folder "builds" of its page.</summary>
        static bool Ours(string t) { if (t[0] != '{') return false; try { object o = Json.Parse(t); return Json.Int(o, "format") == Build.Format && Json.Str(o, "id").Length > 0 && Json.List(o, "points").Count > 0 && Json.Has(o, "play"); } catch (FormatException) { return false; } }
        /// <summary>Played through at four levels before it is taken, like the ones from the page. It keeps its name, so the progress in it stays.</summary>
        static Build Whole(string t)
        {
            Build b = Build.Read(t); b.BuiltIn = false; b.Own = true; b.Id = Slug(b.Id); if (Game.Builds().Exists(delegate(Build x) { return x.Id == b.Id; })) b.Id += "-own"; bool was = Journal.Silent; Journal.Silent = true; try { SelfTest.OneBuild(b, b.Id, new List<string>()); } finally { Journal.Silent = was; } return b;
        }
        /// <summary>Two .build files that are stages of one build: the same page, or the same maker, ascendancy and name apart from the stage in front ("Lvl 1-23 - Cyclone", "Endgame - Cyclone").</summary>
        public static bool Belong(string one, string two)
        {
            object a, b; try { if (one == two || one.Trim()[0] != '{' || two.Trim()[0] != '{') return false; a = Json.Parse(one); b = Json.Parse(two); } catch (FormatException) { return false; } catch (IndexOutOfRangeException) { return false; }
            Func<object, string, string> get = delegate(object o, string k) { return Json.Str(o, k).Trim(); }; if (get(a, "ascendancy") != get(b, "ascendancy")) return false; string link = get(a, "link"); if (link.Length > 0 || get(b, "link").Length > 0) return link == get(b, "link");
            string x = get(a, "name"), y = get(b, "name"), one1, one2, two1, two2; Route.Parts(x, out one1, out one2); Route.Parts(y, out two1, out two2); return one2.Length > 0 && one2 == two2 && one1 != two1 && get(a, "author") == get(b, "author");
        }
        static string Slug(string s) { StringBuilder b = new StringBuilder(); foreach (char c in s.ToLowerInvariant()) if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9') b.Append(c); else if (b.Length > 0 && b[b.Length - 1] != '-') b.Append('-'); string r = b.ToString().Trim('-'); return r.Length == 0 ? "build" : r.Length > 40 ? r.Substring(0, 40).Trim('-') : r; }
        static string Sha1(string s) { using (SHA1 h = SHA1.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant(); }
    }
}
