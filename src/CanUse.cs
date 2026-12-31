using System;
using System.Collections.Generic;

namespace BuildGuide
{
    /// <summary>"Can I use it yet?" for one item or skill of the build. Lacks: what is known to be missing, "12 more Dexterity". Unseen: what it asks for and nobody knows whether he has it, "45 Dexterity". Neither: he can use it.</summary>
    sealed class Use { public readonly List<string> Lacks = new List<string>(), Unseen = new List<string>(); public int Level; public bool Yes { get { return Level == 0 && Lacks.Count == 0 && Unseen.Count == 0; } } }      // Level: the level it needs when he hasn't reached it, else 0

    sealed partial class Guide
    {
        /// <summary>Null when the question makes no sense: points, quests, runes, new supports for a skill he already has, and what is done.</summary>
        public Use Can(Step s)
        {
            Work(); if (s == null || !ids.TryGetValue(s.Id, out s) || Over(state[s.Order])) return null; if (s.Wear != null) return s.Wear.RuneOnly || s.Wear.Name.Length + s.Wear.Base.Length == 0 ? null : Can(s.Wear); if (s.Gem == null || Plan.Before(s.Gem, Build.Gems)) return null;
            Game.GemInfo i = Info(s.Gem); if (i == null) return null; Use u = new Use(); if (i.Own) { int from = Game.GemLevels[Math.Min(i.Tier, 20)]; if (from > Me.Level) u.Level = from; for (int c = 0; c < 3; c++) Wants(u, c, Need(i, c)); }
            int spirit; Step q; double more; Known k; bool seen = Me.Stats.TryGetValue("spirit", out k) && !Old(k); if (costs.TryGetValue(s, out spirit)) { if (Dry(s, out q, out more)) u.Lacks.Add(N(Math.Ceiling(more)) + " more Spirit"); else if (!seen && !Build.BuiltIn) u.Unseen.Add(spirit + " Spirit"); } else if (i.Type == "spirit") u.Unseen.Add("Spirit"); return i.Own || u.Lacks.Count + u.Unseen.Count > 0 ? u : null;
        }
        /// <summary>The same for an item, also one he hasn't reached.</summary>
        public Use Can(Wear w)
        {
            Use u = new Use(); if (w.NeedLevel > Me.Level) u.Level = w.NeedLevel; if (w.Slot == "Gloves" && Fists.Has(this, null)) return u; int[] need = { w.Str, w.Dex, w.Int }; for (int c = 0; c < 3; c++) Wants(u, c, need[c]); return u;      // with Way of the Stonefist gloves ask for nothing
        }
        static Game.GemInfo Info(GemPlan g) { return (g.Gem.Length > 0 ? Game.Gem(g.Gem) : null) ?? Game.Gem(g.Name); }
        /// <summary>What the lowest gem of this skill asks for.</summary>
        static int Need(Game.GemInfo i, int c) { return Game.GemNeeds(i.Tier, c == 0 ? i.Str : c == 1 ? i.Dex : i.Int); }
        /// <summary>So much he has in any case: what his class starts with, and what the points he has taken give. Gear only adds to it.</summary>
        double Least(int c) { Game.Cls start = Game.ClassOf(Me.Class.Length > 0 ? Me.Class : Build.Class); return start == null ? 0 : (c == 0 ? start.Str : c == 1 ? start.Dex : start.Int) + Since(Sheet.Name(Attribute[c]), DateTime.MinValue); }
        void Wants(Use u, int c, int need)
        {
            if (need <= 0) return; string name = Sheet.Name(Attribute[c]); Known v; if (Me.Stats.TryGetValue(Attribute[c], out v)) { double has = v.Value + (v.Value >= need ? 0 : Since(name, v.At)); if (has >= need) return; if (!Old(v)) { u.Lacks.Add(N(need - has) + " more " + name); return; } }
            if (Least(c) >= need) return; u.Unseen.Add(need + " " + name);
        }
        /// <summary>A new skill that he can't use: his Strength, Dexterity or Intelligence is known and too low also for its lowest gem. It waits, as an item does.</summary>
        bool Thin(Step s) { if (s.Gem == null || Me.Stats.Count == 0 || Plan.Before(s.Gem, Build.Gems)) return false; Game.GemInfo i = Info(s.Gem); Known k; return i != null && i.Own && Short(Need(i, 0), Need(i, 1), Need(i, 2), out k).Length > 0; }
    }
}
