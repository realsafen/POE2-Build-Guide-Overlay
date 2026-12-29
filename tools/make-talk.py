#!/usr/bin/env python3
"""Makes data/talk.gz: which spoken sentences prove something about a step of the builds.
   python3 -I make-talk.py <folder with audio.json> <out/talk.gz>

With the game option "Output Dialogue To Chat" on, the game writes what is said out loud into its log: "Kabala, Constrictor Queen: Wakes!".
Only what is spoken in the world gets there. The long texts of a dialogue window never do, nor what the player's own character says.
The file holds no sentence, only a short fingerprint of each (speaker and the first 60 letters), the game's own name for it, and what it proves."""
import collections, gzip, json, re, sys, unicodedata

# step, proof, areas (empty: anywhere), names of the sentences, speakers seen in real logs that audio.json doesn't name
#   fight: he is fighting this boss right now, and once he walks on alive it is dead      busy: fighting, but the step isn't over when he leaves
#   done:  can't be said before it is done      given: he has got the quest, or is on it
#   wait:  done, unless he died in the same moment  part: done when all sentences of the step with "part" were heard
TABLE = [
 ("q0",  "fight", "G1_2",    r"CarrionCrone(BeStill|SummonWolves|Aggro|Swell|Rotten)", ""),
 ("q2",  "fight", "G1_12",   r"(KingInTheMists_(Canopy|Druid_)Emerge|TheKingInTheMists_(NatureSkill|CallCreatures|SummonEffigy|MovementHex|StationaryHex|ActivateEffigy|AllEffigies|Generic|StaffSlam|Cascade|Transform|Treant))", ""),
 ("q2",  "wait",  "G1_12",   r"KingInTheMists_(PlayerDies|Druid_Death)$", ""),
 ("q5",  "fight", "G2_4_1",  r"Kabala_(Emerge|Succumb|Summon|Rune)", ""),
 ("q12", "fight", "G3_6_1",  r"BlackJaw_", ""),
 ("q14", "fight", "G3_7",    r"Ignagduk_", ""),
 ("q19", "busy",  "G4_2_2",  r"CaptainRoth", ""),
 ("q20", "fight", "G4_4_2",  r"YamaBoss_(?!CombatDefeat)", ""),
 ("q20", "done",  "G4_4_2",  r"(YamaBoss_CombatDefeat|NavaliA4_Wild_DefeatYama)", ""),
 ("q21", "given", "G4_4_2",  r"Hinekora_(Tawhoa|Tasalio|Ngamahu)TestStart", ""),
 ("q21", "part",  "G4_4_2",  r"Hinekora_(Tawhoa|Tasalio|Ngamahu)TestEnd", ""),
 ("q22", "given", "G5_town", r"Elwynian_TheWell_C1wild", ""),
 ("q22", "done",  "G5_town", r"Elwynian_WellQuestTurnIn(Not)?Known_B2wild", ""),
 ("q23", "busy",  "G5_6",    r"CyclopsMiniBoss_(?!PreEmerge|OnDeath|PlayerDeath)", ""),
 ("q23", "done",  "G5_town", r"Cedrus_BringVeronicaBackWild", ""),
 ("q24", "given", "G5_8_2",  r"Elwynian_OnEnteringBlightedCrypt_A1wild", ""),
 ("q24", "done",  "G5_8_2",  r"Elwynian_OnBlightDestroyed_(A1|D1)_Wild", ""),
 ("q25", "fight", "G5_4",    r"Armando_(?!Death|PlayerDeath|Pre)", ""),
 ("q25", "done",  "G5_4",    r"Armando_Death_", ""),
 ("q26", "fight", "G6_5",    r"CountessDream_(?!Death|PlayerDeath)", "Oriana, the Fractured"),
 ("q26", "done",  "G6_5",    r"(CountessDream_Death|Mentor_A6_AfterOrianaFight_)", "Oriana, the Fractured"),
 ("q27", "busy",  "G6_6_2",  r"Mentor_SubdueIt", ""),
 ("trial-1", "done", "Sanctum_1_Foyer_1 G3_10", r"(BalbalaAfterRattlecageFight|TrialmasterG3_ApproachInRewardRoomUnascended)", ""),
 ("trial",   "done", "Sanctum_2_Foyer_2",       r"BalbalaAfterStatueDuoDefeat", ""),
 ("trial",   "done", "G3_10",                   r"TrialmasterG3_ApproachInRewardRoomGainMoreAscensionPoints", ""),
 ("trial-4", "done", "",                        r"(ZarokhBoss_Death_|BalbalaAfterZarokhFight|TrialmasterBoss_Death[AB]_)", ""),
]
# lines without a speaker, written in any case, also with the option off: all these words must be in them. The last seven come once per Steam account
SYSTEM = [("QueenDevotion", "proven devotion", "queen", ""), ("QueenDevotion2", "proved devotion", "queen", ""),
 ("FRGemSkull1", "Achivement stored: FRGemSkull1", "q2", "G1_"), ("FRGemSkull2", "Achivement stored: FRGemSkull2", "q14", "G3_"), ("FRGemSkull3", "Achivement stored: FRGemSkull3", "q24", "G5_"),
 ("FRAscend1", "Achivement stored: FRAscend1", "trial-1", ""), ("FRAscend2", "Achivement stored: FRAscend2", "trial-2", ""), ("FRAscend3", "Achivement stored: FRAscend3", "trial-3", ""), ("FRAscend4", "Achivement stored: FRAscend4", "trial-4", "")]
# said by somebody with one word as a name: a player could have that name, so the sentence must have at least this many letters
SHORT = 7

def letters(s, most=60):
    """What is compared: small letters and digits only, without marks like <i>{..}. Talk.Letters does the same."""
    s = re.sub(r"<[^<>]*>", "", s); out = [c.lower() for c in s if unicodedata.category(c)[0] == "L" or unicodedata.category(c) == "Nd"]
    return "".join(out)[:most]
def first(text): return (text or "").split("<continue>")[0].split("\r\n")[0].split("\n")[0]
def mark(speaker, text, end=""):
    """FNV-1a, the upper 52 bits. Talk.Mark does the same."""
    h = 14695981039346656037
    for c in letters(speaker, 99) + end + "|" + letters(text):
        for b in c.encode("utf-16-le"): h = ((h ^ b) * 1099511628211) & 0xFFFFFFFFFFFFFFFF
    return "%013x" % (h >> 12)

def main(folder, out):
    audio = json.load(open(folder + "/audio.json", encoding="utf-8")); said = collections.defaultdict(list); who = {}
    for key, a in audio.items():
        names = {p["name"] for p in a["npcs"] or [] if p["name"]}; text = first(a["text"])      # the log always shows the full name
        if not letters(text): continue
        who[key] = names
        for n in names: said[letters(n, 99), letters(text)].append(key)
    rank = {"given": 0, "busy": 1, "fight": 2, "part": 3, "wait": 4, "done": 5}; facts = collections.defaultdict(list); extra = collections.defaultdict(set); lost = []
    for step, proof, areas, names, others in TABLE:
        r = re.compile(names); hits = [k for k in who if r.match(k)]
        if not hits: sys.exit("no sentence is called " + names)
        for k in hits: facts[k].append((step, proof, areas)); extra[k].update(x for x in others.split(";") if x)
    lines = []; groups = {}; short = set()
    for (n, t), keys in said.items():
        mine = [k for k in keys if k in facts]
        if not mine: continue
        name = [x for x in who[mine[0]] if letters(x, 99) == n][0]
        others = [k for k in keys if k not in facts and not k.startswith("Hideout")]      # the same speaker says the same words elsewhere: then they prove nothing but a fight in that area
        if others and any(p not in ("fight", "busy") for k in mine for _, p, _ in facts[k]): lost.append((mine[0], others[0])); continue
        if " " not in name and len(t) < SHORT: lost.append((mine[0], "too short")); continue
        kinds = {f for k in mine for f in facts[k]}; best = {}
        for step, proof, areas in kinds:                                # the same words at different moments: only the weaker proof counts
            if step not in best or rank[proof] < rank[best[step][0]]: best[step] = (proof, areas)
        g = groups.setdefault((mine[0], tuple(sorted((s, p, a) for s, (p, a) in best.items()))), set()); g.add(mark(n, t)); cut = name.split(",")[0]
        if cut != name: g.add(mark(cut, t, ",")); short.add(letters(cut, 99) + ",")      # "Kabala, Constrictor Queen": the title may change with a patch
        for x in extra[mine[0]]: g.add(mark(x, t))
    speakers = sorted({letters(n, 99) for k in facts for n in who[k] | extra[k]} | short)
    lines.append("@" + " ".join(speakers))
    for (key, best), g in groups.items(): lines.append("=" + key + "|" + ";".join("%s,%s,%s" % f for f in best) + "|" + " ".join(sorted(g)))
    for name, words, step, areas in SYSTEM: lines.append("!" + name + "|" + "%s,done,%s" % (step, areas) + "|" + words)
    marks = [m for g in groups.values() for m in g]; twice = [m for m, n in collections.Counter(marks).items() if n > 1]
    if twice: sys.exit("two sentences look the same: %s" % [k for (k, _), g in groups.items() if g & set(twice)])
    data = "\n".join(lines).encode("utf-8")
    with open(out, "wb") as f:
        with gzip.GzipFile(filename="", mode="wb", fileobj=f, compresslevel=9, mtime=0) as z: z.write(data)
    print("%d sentences, %d fingerprints, %d speakers, %d bytes packed" % (len(groups), sum(map(len, groups.values())), len(speakers), len(gzip.compress(data, 9))))
    for a, b in lost: print("  left out:", a, "|", b)
    for step in sorted({s for _, b in groups for s, _, _ in b}, key=lambda s: (s[0], int(re.sub(r"\D", "", s) or 0))): print("  ", step, dict(collections.Counter(p for _, b in groups for s, p, _ in b if s == step)))

main(sys.argv[1], sys.argv[2])
