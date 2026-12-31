using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace BuildGuide
{
    /// <summary>What something costs right now. Div: in divine orbs.</summary>
    sealed class Price
    {
        public double Div; public int Count; public bool Few { get { return Count > 0 && Count < 8; } }      // Count: how many are for sale, 0 when that isn't known
    }

    /// <summary>
    /// Live prices of uniques, runes, gems and currency. They come from poe.ninja, but never straight from there: GitHub fetches them every two hours for everybody (tools/prices.py, branch "prices"), and this reads that one file. The last answer stays in the folder "prices", and the ones of the day of the release are inside the program, so there is always something, with its age next to it.
    /// Prices are of the softcore league that runs now. Rare things have none: no two are the same.
    /// </summary>
    static class Prices
    {
        sealed class Lot { public DateTime At; public string League = ""; public double Exalted, Chaos; public readonly Dictionary<string, Price> Uniques = new Dictionary<string, Price>(), Things = new Dictionary<string, Price>(), Names = new Dictionary<string, Price>(); }      // Names: a unique by its name alone, the cheapest base
        static volatile Lot now; static string dir = "", tag = "", trouble = ""; static readonly object gate = new object(); const int Most = 512 << 10;
        public static bool Any { get { return now != null; } } public static DateTime At { get { return now == null ? DateTime.MinValue : now.At; } } public static string League { get { return now == null ? "" : now.League; } }
        static string Key(string s) { return Regex.Replace((s ?? "").Replace('’', '\''), @"\s+", " ").Trim().ToLowerInvariant(); }

        static Lot Read(byte[] raw)
        {
            string text; using (GZipStream z = new GZipStream(new MemoryStream(raw), CompressionMode.Decompress)) using (MemoryStream m = new MemoryStream()) { byte[] b = new byte[16384]; int n; while ((n = z.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > 8 << 20) throw new FormatException("far too big"); } text = Encoding.UTF8.GetString(m.ToArray()); }
            object o = Json.Parse(text), r = Json.Map(o, "rates"); if (Json.Int(o, "format") != 1) throw new FormatException("prices this version doesn't know"); Lot l = new Lot(); DateTime at = Json.Time(o, "at"); l.At = at == DateTime.MinValue ? at : DateTime.SpecifyKind(at, DateTimeKind.Utc).ToLocalTime(); l.League = Json.Str(o, "league"); l.Exalted = Json.Num(r, "exalted"); l.Chaos = Json.Num(r, "chaos"); if (at == DateTime.MinValue || l.Exalted <= 0 || l.Chaos <= 0) throw new FormatException("no time or no rates");
            foreach (KeyValuePair<string, object> p in Json.Map(o, "uniques")) { List<object> v = Json.List(p.Value); if (v.Count < 2 || !(v[0] is double) || (double)v[0] <= 0) continue; Price x = new Price(); x.Div = (double)v[0]; x.Count = Json.ToInt(v[1]); l.Uniques[p.Key] = x; int i = p.Key.IndexOf('|'); string name = i < 0 ? p.Key : p.Key.Substring(0, i); Price old; if (!l.Names.TryGetValue(name, out old) || x.Div < old.Div) l.Names[name] = x; }
            foreach (KeyValuePair<string, object> p in Json.Map(o, "things")) if (p.Value is double && (double)p.Value > 0) { Price x = new Price(); x.Div = (double)p.Value; l.Things[p.Key] = x; } if (l.Uniques.Count < 100) throw new FormatException("too few prices"); return l;
        }
        static bool Mild(Exception x) { return x is IOException || x is InvalidDataException || x is UnauthorizedAccessException || x is FormatException || x is IndexOutOfRangeException || x is ArgumentException || x is System.Net.WebException || x is Updater.Trouble; }

        /// <summary>In the background, at the start: the newer one of what is inside the program and what was read last.</summary>
        public static void Open(string folder)
        {
            lock (gate)
            {
                dir = folder; tag = ""; now = null; Lot a = null, b = null; try { byte[] raw = Game.Packs("prices"); if (raw != null) a = Read(raw); } catch (Exception x) { if (!Mild(x)) throw; Program.Say("prices | inside: " + x.Message); }
                try { string f = Path.Combine(dir, "prices.gz"), t = Path.Combine(dir, "tag.txt"); if (File.Exists(f)) { b = Read(File.ReadAllBytes(f)); if (File.Exists(t)) tag = File.ReadAllText(t).Trim(); } } catch (Exception x) { if (!Mild(x)) throw; tag = ""; Program.Say("prices | kept: " + x.Message); } now = b == null || a != null && a.At > b.At ? a : b;
            }
        }
        /// <summary>In the background. True when there are newer ones.</summary>
        public static bool Look(string source) { return Look(source, Updater.Get); }
        public static bool Look(string source, Live.Getter get)
        {
            if (source.Length == 0 || dir.Length == 0) return false; lock (gate) try
            {
                string t = tag; byte[] raw = get("https://raw.githubusercontent.com/" + source + "/prices/prices.gz", Most, ref t); if (raw == null) return false; Lot l = Read(raw); if (now != null && l.At <= now.At) return false; now = l; tag = t; trouble = "";
                Directory.CreateDirectory(dir); string f = Path.Combine(dir, "prices.gz"), part = f + ".part"; File.WriteAllBytes(part, raw); if (File.Exists(f)) File.Delete(f); File.Move(part, f); Settings.Write(Path.Combine(dir, "tag.txt"), t); Program.Say("prices | " + l.League + " of " + l.At.ToString("d MMM HH:mm", CultureInfo.InvariantCulture) + ", " + l.Uniques.Count + " uniques"); return true;
            }
            catch (Exception x) { if (!Mild(x)) throw; if (trouble != x.Message) Program.Say("prices | " + (trouble = x.Message)); return false; }
        }

        // ---- asking -------------------------------------------------------------------------------------------------
        /// <summary>A unique of the build, or its runes. Null for everything without a market price.</summary>
        public static Price Of(Wear w)
        {
            Lot l = now; if (l == null || w == null) return null; if (w.RuneOnly) return Runes(w); if (!w.Unique) return null; Price p; string n = Key(w.Name); if (w.Base.Length > 0 && l.Uniques.TryGetValue(n + "|" + Key(w.Base), out p)) return p; return l.Names.TryGetValue(n, out p) ? p : null;
        }
        /// <summary>All runes of an item together. Null when one of them has no price.</summary>
        public static Price Runes(Wear w) { if (w.Runes.Count == 0) return null; Price r = new Price(); foreach (string s in w.Runes) { Price p = Thing(s); if (p == null) return null; r.Div += p.Div; } return r; }
        /// <summary>A rune, an uncut gem, a lineage support, a currency.</summary>
        public static Price Thing(string name) { Lot l = now; Price p; return l != null && l.Things.TryGetValue(Key(name), out p) ? p : null; }
        /// <summary>The number and the money that suits it: 2.7 and "divine", 15.6 and "chaos", 4 and "exalted".</summary>
        public static string Show(double div, out string money)
        {
            Lot l = now; double c = div * l.Chaos, e = div * l.Exalted, v; if (div >= 1) { money = "divine"; v = div; } else if (c >= 1) { money = "chaos"; v = c; } else { money = "exalted"; v = e; } if (v < 0.95) return "under 1"; return v.ToString(v >= 9.95 ? "#,0" : "0.#", CultureInfo.InvariantCulture);
        }
        static readonly Regex Limit = new Regex(@"(?:(?<lo>[\d.]+) to )?(?<n>[\d.]+) (?<m>div|exalted|ex|chaos)", RegexOptions.CultureInvariant);
        /// <summary>"up to 18 chaos" in divine, 0 when it says no number.</summary>
        public static double Pays(string text) { Lot l = now; Match m = Limit.Match(text ?? ""); double v; if (l == null || !m.Success || !double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return 0; string k = m.Groups["m"].Value; return k == "div" ? v : k == "chaos" ? v / l.Chaos : v / l.Exalted; }
        /// <summary>The live price next to what the build would pay. tone: Good when it is a good price, Warning when it is far above.</summary>
        public static string Verdict(Price p, string limit, DateTime clock, out Tone tone)
        {
            tone = Tone.Info; double most = Pays(limit); string said = Regex.Replace(limit ?? "", "^(up to|about) ", ""); if (most <= 0) return ""; if ((clock - At).TotalDays > 3) return "Our limit is " + said; if (p.Div <= most * 0.75) { tone = Tone.Good; return "Cheap right now. Our limit is " + said; } if (p.Div <= most * 1.05) { tone = Tone.Good; return "Good price. Our limit is " + said; } if (p.Div >= most * 1.35) { tone = Tone.Warning; return "Expensive right now. We said " + said; } return "A bit more than we said: " + said;
        }

        // ---- searches on the trade site ---------------------------------------------------------------------------------
        /// <summary>The same search, but only with the one or two stats that matter most, at about 60%, and wearable at his level. Never with a limit for the price: that hides everything which is offered in other money. "" when the link can't be read.</summary>
        public static string Easy(string link, int level)
        {
            int i = link.LastIndexOf('/'); if (i < 0) return ""; try
            {
                string s = link.Substring(i + 1).Replace('-', '+').Replace('_', '/'); s += new string('=', (4 - s.Length % 4) % 4); string text; using (GZipStream z = new GZipStream(new MemoryStream(Convert.FromBase64String(s)), CompressionMode.Decompress)) using (StreamReader r = new StreamReader(z, Encoding.UTF8)) text = r.ReadToEnd();
                Dictionary<string, object> q = Json.Map(Json.Parse(text)); if (q.Count == 0) return ""; List<object> groups = new List<object>(); int left = 2;
                foreach (object o in Json.List(q, "stats"))
                {
                    if (left == 0) break; Dictionary<string, object> g = new Dictionary<string, object>(Json.Map(o)); bool one = Json.Str(o, "type") == "count"; List<object> f = new List<object>(); foreach (object x in Json.List(o, "filters")) { if (left == 0) break; Dictionary<string, object> y = new Dictionary<string, object>(Json.Map(x)); if (Json.Yes(y, "disabled")) continue; double min = Json.Num(Json.Map(y, "value"), "min"); if (min > 3) { Dictionary<string, object> v = new Dictionary<string, object>(); v["min"] = Math.Max(1, Math.Floor(min * 0.6)); y["value"] = v; } f.Add(y); if (!one) left--; }
                    if (one) left--; if (f.Count > 0) { g["filters"] = f; groups.Add(g); }      // "count": one of several ways to have the same stat
                }
                if (groups.Count == 0) return ""; q["stats"] = groups; Dictionary<string, object> filters = new Dictionary<string, object>(Json.Map(q, "filters")), req = new Dictionary<string, object>(Json.Map(filters, "req_filters")), inner = new Dictionary<string, object>(Json.Map(req, "filters")), max = new Dictionary<string, object>(); max["max"] = (double)Math.Max(1, level); inner["lvl"] = max; req["filters"] = inner; filters["req_filters"] = req; filters.Remove("trade_filters"); q["filters"] = filters;
                using (MemoryStream m = new MemoryStream()) { using (GZipStream z = new GZipStream(m, CompressionMode.Compress)) { byte[] b = new UTF8Encoding(false).GetBytes(Json.Write(q)); z.Write(b, 0, b.Length); } return link.Substring(0, i + 1) + Convert.ToBase64String(m.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
            }
            catch (FormatException) { return ""; } catch (IOException) { return ""; } catch (InvalidDataException) { return ""; } catch (IndexOutOfRangeException) { return ""; }
        }
    }
}
