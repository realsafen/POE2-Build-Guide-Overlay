#!/usr/bin/env python3
"""Makes data/quests.json and data/quests.gz: what to do with each quest item, and what not to miss in each area.
   python3 -I make-quests.py <folder with base_items.json and world_areas.json> <the program's folder>

The two tables below are the source. Names of items come from the game's own file, so they can't be misspelled. Everything is checked before it is written:
ids, areas, steps of the builds, lengths, nothing twice, at most three notes for an area. Where each line comes from stands in docs/quests-sources.md."""
import gzip, json, os, re, sys

ITEMS, KINDS, NOTES = [], [], []
def item(ids, do, text, why="", step="", got="", at="", who="", need=1, part="", partwhy="", act=0, also="", past=""):
    """ids: ends of the game's paths, all with the same order. do: use (right-click), give (to somebody), place (use it at a place), keep. got: areas where he gets it. at: areas where it is used or handed in, empty: anywhere.
    need: so many of them are needed, before that part and partwhy count. also: other ids the picture reader has for it. past: areas he can only get to when it is used."""
    ITEMS.append(dict(ids=[full(i) for i in ids.split()], do=do, text=text, why=why, step=step, got=got.split(), at=at.split(), who=who, need=need, part=part, partwhy=partwhy, act=act, also=also.split(), past=past.split()))
def kind(id, name, of, do="", text="", why="", also="", step="", at=""):
    """A picture that several things share. of: the things. Which of them it is, the step that is open decides, then the area, then the act. do, text, why: what is right for all of them."""
    KINDS.append(dict(id=id, name=name, of=[full(i) for i in of.split()], do=do, text=text, why=why, ids=also.split(), step=step, at=at.split()))
def note(area, id, kind, text, why="", item="", step="", past="", after=""):
    """kind: bonus (for good), item (a quest item to pick up), way (needed to go on), extra (worth it). item: gone from the list once that was in his bag, all of them when there are several. past: areas that show that it lies behind him. after: it makes sense only when he has been there."""
    NOTES.append(dict(area=area, id=area + ":" + id, kind=kind, text=text, why=why, item=" ".join(full(i) for i in item.split()), step=step, past=past.split(), after=after.split()))
def full(i): return i if re.match(r"(SoulCores|Sanctum|Ultimatum|Abyss|Skillbooks|Tattoos|Runes|Gallows)", i) or "/" not in i else "Gallows/" + i

BOOK, BOOKWHY = "Right-click the Book of Specialisation", "2 weapon set points. Only then they count"
def book(id, step, got, act=0): item(id, "use", BOOK, BOOKWHY, step=step, got=got, act=act)

# ---- act 1 ----
item("Act1/CroneDrop", "use", "Right-click the Head of the Winter Wolf", "+10% cold resistance, for good", step="q0", got="G1_2")
item("Act1/RunedArtifact1 Act1/RunedArtifact2 Act1/RunedArtifact3", "give", "Bring all three runed pieces to Renly", "In Clearfell Encampment. He makes spikes from them", got="G1_5", at="G1_town", who="Renly", past="G1_7", need=3, part="Keep the runed piece, you need three", partwhy="They are at the Obelisks of Rust in the Red Vale")
item("Act1/Spikes", "place", "Stab the Runed Spikes into the three seals", "At the Tree of Souls in the Grelwood", got="G1_town", at="G1_4", past="G1_7")
item("Act1/GraveyardKey1 Act1/GraveyardKey2", "place", "Open the Memorial Gate with both key pieces", "In the Cemetery of the Eternals", got="G1_9 G1_8", at="G1_7", past="G1_11", need=2, part="Get the second key piece too", partwhy="One is in the Tomb, one in the Mausoleum")
item("Act1/RingOfTheCount", "give", "Bring Count Lachlann’s Ring to Una", "In Clearfell Encampment. It heals the Hooded One", got="G1_7", at="G1_town", who="Una")
item("Act1/KnightsSwordQuest", "place", "Put the Knight’s Sword on the Knight’s Grave", "In the Cemetery of the Eternals. An Orb of Alchemy", got="G1_7", at="G1_7")
book("Act1/CrowbellSkillBook", "q1", "G1_11")
item("Act1/SpiritDraught1", "use", "Right-click the Gembloom Skull", "30 Spirit, for good", step="q2", got="G1_12")
item("Act1/Lute", "give", "Bring Una her lute", "In Clearfell Encampment. 2 weapon set points", step="q3", got="G1_13_1", at="G1_town", who="Una")
book("Act1/UnaSkillBook", "q3", "G1_town")
item("Act1/CraftingBenchTools", "give", "Bring Renly his Smithing Tools", "In Clearfell Encampment. He opens the salvage bench", got="G1_13_2", at="G1_town", who="Renly")
item("SoulCores/RuneBlankQuest SoulCores/RuneBlankQuestConquerors", "give", "Bring the Blank Rune to Renly", "In Clearfell Encampment. You pick which rune it becomes", got="G1_13_2", at="G1_town", who="Renly", act=1)
item("Act1/ManorGargoyleDrop", "use", "Right-click Candlemass’ Essence", "+20 life, for good", step="q4", got="G1_15")
item("Conquerors/ReforgingHammer", "give", "Bring the Reforging Hammer to Varric", "In Clearfell Encampment. He builds a bench with it", got="G1_8", at="G1_town", who="Varric", act=1)
item("Conquerors/CrimsonIron", "keep", "Keep the Sanguar Resin", "For weapons at Varric’s Reforging Bench", got="G1_8", at="G1_town", act=1)

note("G1_1", "chest", "extra", "Open the big chest on the way", "Your first uncut skill gem", past="G1_town")
note("G1_2", "beira", "bonus", "Kill Beira, then right-click the wolf’s head", "+10% cold resistance, for good", item="Act1/CroneDrop", step="q0")
note("G1_2", "camp", "extra", "Search the Mysterious Campsite", "An uncut skill gem")
note("G1_2", "burrow", "extra", "Go down into the Mud Burrow as well", "Its boss is worth an uncut support gem", past="G1_3")
note("G1_3", "devourer", "extra", "Kill the Devourer, then talk to Renly", "An uncut support gem and 100 gold")
note("G1_4", "tree", "way", "Find the Tree of Souls, then the Red Vale", "Renly makes spikes for the tree from the pieces there", past="G1_5")
note("G1_4", "spikes", "way", "Stab the Runed Spikes into the three seals", "At the Tree of Souls. Renly makes the spikes", item="Act1/Spikes", past="G1_7", after="G1_5")
note("G1_4", "hut", "extra", "Kill Areagne in her hut, open the cauldron", "An uncut support gem and two better flasks")
note("G1_4", "bramble", "extra", "Kill the Brambleghast", "An uncut skill gem")
note("G1_5", "obelisks", "way", "Switch on all three Obelisks of Rust", "Renly needs the three runed pieces for the spikes", item="Act1/RunedArtifact1 Act1/RunedArtifact2 Act1/RunedArtifact3", past="G1_7")
note("G1_6", "druid", "extra", "Kill the Rotten Druid", "An uncut support gem")
note("G1_7", "gate", "way", "Get both key pieces for the Memorial Gate", "From the two tombs. Una needs the ring behind the gate", item="Act1/GraveyardKey1 Act1/GraveyardKey2", past="G1_11")
note("G1_7", "ruin", "extra", "Open the grave in the Ancient Ruin", "A ring. It is at the edge of the map")
note("G1_7", "knight", "extra", "Bring the Knight’s Sword back to his grave", "An enemy here drops it. You get an Orb of Alchemy")
note("G1_8", "draven", "way", "Kill Draven for his key piece", "The gate in the cemetery needs both", item="Act1/GraveyardKey2", past="G1_11")
note("G1_8", "basin", "extra", "Find the Rite of Blood behind a pillar switch", "League only. Varric builds a bench with its hammer", item="Conquerors/ReforgingHammer")
note("G1_8", "riches", "extra", "Open the room of the Forgotten Riches", "A switch on a pillar. Gold and rare chests")
note("G1_9", "asinia", "way", "Kill Asinia for her key piece", "The gate in the cemetery needs both", item="Act1/GraveyardKey1", past="G1_11")
note("G1_9", "trove", "extra", "Open the Embattled Trove", "An uncut support gem. Expect an ambush")
note("G1_11", "crowbell", "bonus", "Kill the Crowbell, then right-click the book", "2 weapon set points", step="q1")
note("G1_11", "freythorn", "bonus", "Go to Freythorn as well, it is off the way", "30 Spirit, for good", step="q2", past="G1_12")
note("G1_11", "ritual", "extra", "Do the Dryadic Ritual", "An uncut support gem")
note("G1_12", "king", "bonus", "Clear three small altars, then the big one", "The king’s skull gives 30 Spirit: right-click it", item="Act1/SpiritDraught1", step="q2")
note("G1_12", "finn", "extra", "Afterwards talk to Finn in the town", "You pick a charm: fire, cold or lightning")
note("G1_13_1", "lute", "bonus", "Take the lute from Una’s hut", "She gives 2 weapon set points for it", item="Act1/Lute", step="q3")
note("G1_13_1", "crop", "extra", "Look for the Crop Circle", "An uncut skill gem from a rare dog")
note("G1_13_2", "tools", "item", "Take the Smithing Tools from Renly’s forge", "He opens the salvage bench for them", item="Act1/CraftingBenchTools")
note("G1_13_2", "rune", "item", "Open the Blacksmith’s Chest next to the tools", "An Artificer’s Orb, and a Blank Rune for Renly", item="Runes/BlankRune")
note("G1_13_2", "leitis", "way", "Kill the Executioner, then free Leitis", "In the town she has an uncut skill gem (level 5)")
note("G1_14", "gallows", "extra", "Look for the gallows and touch the rope", "An uncut support gem")
note("G1_15", "candlemass", "bonus", "Kill Candlemass, then right-click his essence", "+20 life, for good. He is on the first floor", item="Act1/ManorGargoyleDrop", step="q4")

# ---- act 2 ----
item("Sanctum/SanctumKeyQuest", "place", "Take Balbala’s Barya to her trial", "The Trial of the Sekhemas, on the desert map", step="trial-1", got="G2_2", at="G2_13")
item("Act2/MastodonTusks", "give", "Bring the Mastodon Tusks to Zarka", "In the caravan. An uncut support gem", got="G2_5_2", at="G2_town", who="Zarka", past="G2_8")
item("Act2/EssenceOfTheWaterGod", "give", "Bring the Essence of Water to Zarka", "In the caravan. An uncut support gem", got="G2_4_3", at="G2_town", who="Zarka", past="G2_8")
item("Act2/EyeOfTheTitan", "give", "Bring the Flame Ruby to Zarka", "In the caravan. An uncut support gem", got="G2_7", at="G2_town", who="Zarka", past="G2_8")
item("Act2/AncientGateKey", "place", "Sound the horn on the roof of the caravan", "At the Halani Gates. It opens the way to Deshar", got="G2_town", at="G2_town G2_3a G2_3s", past="G2_8")
book("Act2/SerpentClanCasterBossDrop", "q5", "G2_4_1")
item("Act2/MedallionSerpentClan Act2/MedallionHyenaClan", "place", "Put both clan relics on the altar", "In the Valley of the Titans. One more charm slot", step="q6", got="G2_4_1 G2_5_2", at="G2_6", need=2, part="Keep the clan relic, you need two", partwhy="One is in Keth, the other in the Bone Pits")
item("Act2/MedallionCombined", "place", "Put the sigil on the altar", "In the Valley of the Titans. One more charm slot", step="q6", at="G2_6")
item("Act2/SuicideNote", "give", "Bring the Final Letter to Shambrin", "In the caravan. 2 weapon set points", step="q8", got="G2_8", at="G2_town", who="Shambrin")
book("Act2/FinalLetterSkillBook", "q8", "G2_town")

note("G2_1", "rathbreaker", "way", "Kill Rathbreaker, then talk to Zarka", "An uncut skill gem (level 5) and 200 gold", past="G2_10_1")
note("G2_10_1", "cache", "extra", "Find the Faridun War Cache past the bridge", "An Artificer’s Orb: one more rune socket")
note("G2_10_2", "risu", "way", "Kill Rudja, then let Risu out", "From then on she sells things in the caravan", past="G2_2")
note("G2_2", "balbala", "bonus", "Kill Balbala: she drops the key to a trial", "It gives your first ascendancy points", item="Sanctum/SanctumKeyQuest", step="trial-1")
note("G2_2", "bell", "extra", "Open the Bell Chest", "An uncut skill gem (level 6)")
note("G2_3", "asala", "way", "Call Asala and guard her at the levers", "Then talk to Zarka: an uncut skill gem (level 7)", past="G2_4_1 G2_5_1 G2_6")
note("G2_5_1", "bones", "extra", "Search the Shrine of Bones", "An uncut support gem (level 2)")
note("G2_5_1", "souls", "extra", "Go through the Lightless Passage", "It opens the Well of Souls, a new way to craft", past="Abyss_Hub")
note("G2_5_2", "sun", "bonus", "Kill enemies until the Sun Clan relic drops", "With the one from Keth: one more charm slot", item="Act2/MedallionHyenaClan", step="q6")
note("G2_5_2", "tusks", "way", "Kill Iktab and Ekbab, take the tusks", "Zarka needs them. She gives an uncut support gem", item="Act2/MastodonTusks", past="G2_8")
note("G2_4_1", "kabala", "bonus", "Kill Kabala, then right-click the book", "2 weapon set points", step="q5")
note("G2_4_1", "relic", "bonus", "Kill enemies until the Kabala relic drops", "With the one from the Bone Pits: one more charm slot", item="Act2/MedallionSerpentClan", step="q6")
note("G2_4_1", "shrine", "extra", "Search the Abandoned Shrine", "A magic amulet and gold")
note("G2_4_2", "tomb", "extra", "Open the chest in the Golden Tomb", "An uncut spirit gem")
note("G2_4_3", "water", "way", "Kill Azarian, take the Essence of Water", "Zarka needs it. She gives an uncut support gem", item="Act2/EssenceOfTheWaterGod", past="G2_8")
note("G2_4_3", "ring", "extra", "Pick a ring at the Elemental Offering", "Fire, cold or lightning: take what you lack")
note("G2_6", "altar", "bonus", "Put both clan relics on the altar", "One more charm slot, for good", step="q6")
note("G2_6", "seals", "way", "Switch on all three Ancient Seals", "They open the Titan Grotto", past="G2_7")
note("G2_7", "ruby", "way", "Kill Zalmarath, take the Flame Ruby", "Zarka needs it. She gives an uncut support gem", item="Act2/EyeOfTheTitan", past="G2_8")
note("G2_8", "letter", "bonus", "Follow the rhoa tracks to the Final Letter", "Shambrin gives 2 weapon set points for it", item="Act2/SuicideNote", step="q8")
note("G2_9_1", "vases", "extra", "Search the Shifting Vases", "An uncut gem")
note("G2_9_2", "sisters", "bonus", "Touch the shrine of the Sisters of Garukhan", "+10% lightning resistance, for good", step="q9")

# ---- act 3 ----
book("Act3/QuadrillaSkillBook", "q10", "G3_3")
item("Act3/SnakeLadyPotion", "give", "Bring the Corpse-snake Venom to Servi", "In Ziggurat Encampment. You pick one bonus for good", step="q11", got="G3_4", at="G3_town", who="Servi")
item("Act3/SnakeLadyPotionConsumable", "use", "Right-click the Venom Draught", "+25% stun threshold, for good", step="q11", got="G3_town")
item("Act3/SnakeLadyPotionConsumable2", "use", "Right-click the Venom Draught", "+30% ailment threshold, for good", step="q11", got="G3_town")
item("Act3/SnakeLadyPotionConsumable3", "use", "Right-click the Venom Draught", "+25% mana regeneration, for good", step="q11", got="G3_town")
item("UltimatumKeyQuest", "place", "Take the Ultimatum to the Temple of Chaos", "In the Chimeral Wetlands. 2 ascendancy points", step="trial-2", got="G3_5", at="G3_10_Airlock G3_10")
item("Act3/VaalKeyGem Act3/VaalKeyGem2 Act3/VaalKeyGem3 Act3/VaalKeyGem4 Act3/VaalKeyGem5", "place", "Open a stone door with the Small Soul Core", "Here in Jiquani’s Machinarium", got="G3_6_1", at="G3_6_1", past="G3_6_2")
item("Act3/SoulCoreConsumable", "use", "Right-click the Flame Core", "+10% fire resistance, for good", step="q12", got="G3_6_1")
item("Act3/VaalKeyGemMedium Act3/VaalKeyGemMedium2 Act3/VaalKeyGemMedium3 Act3/VaalKeyGemMedium4", "place", "Put the Medium Soul Core into a generator", "Here in Jiquani’s Sanctum. There are two of them", got="G3_6_2", at="G3_6_2")
item("Act3/VaalSoulGem", "place", "Take the Large Soul Core to the stone altar", "In the Jungle Ruins. It opens the Matlan Waterways", got="G3_6_2", at="G3_3", past="G3_2_2")
item("Act2/SpiritDraught2", "use", "Right-click the Gemrot Skull", "30 Spirit, for good", step="q14", got="G3_7", act=3)
item("Act3/BogWitchBroom", "give", "Bring Ignagduk’s Ghastly Spear to Servi", "In Ziggurat Encampment. You pick a charm", got="G3_7", at="G3_town", who="Servi")
item("Act3/VaalForgermasterHammer", "give", "Bring the Hammer of Kamasa to Oswald", "In Ziggurat Encampment. A bench and an uncut skill gem", got="G3_9", at="G3_town", who="Oswald")
item("Act3/ZigguratDoorKey", "give", "Show the Temple Door Idol to Alva", "In Ziggurat Encampment. Then put it into the big door", got="G3_11", at="G3_town", who="Alva", past="G3_12")
item("Act3/MushroomRed Act3/MushroomGreen Act3/MushroomBlue", "give", "Bring three mushrooms to the Cauldron Keeper", "Here in the Apex of Filth. A life and a mana flask", got="G3_11", at="G3_11", who="Cauldron Keeper", need=3, part="Keep the mushroom, you need three", partwhy="The Cauldron Keeper here wants them")
item("Act3/GoldIdol1 Act3/GoldIdol2 Act3/GoldIdol3 Act3/GoldIdol4 Act3/GoldIdol5 Act3/GoldIdol6 Act3/GoldIdol7", "give", "Sell the golden idols to Oswald", "In Ziggurat Encampment. They are only worth gold", got="G3_14 G3_16", at="G3_town", who="Oswald", also="GoldIdol01 GoldIdol02 GoldIdol03")
item("Act3/SacrificialHeart", "place", "Use the heart on the altar in Aggorat", "2 weapon set points. You need the dagger as well", step="q15", got="G3_14 G3_16", at="G3_16")
item("Act3/AggoratDagger", "keep", "Keep the Sacrificial Dagger", "For the altar in Aggorat, together with a heart", step="q15", at="G3_16")

note("G3_1", "rootdredge", "extra", "Kill Rootdredge", "An uncut skill gem (level 9)")
note("G3_1", "campfire", "extra", "Open the basket at the Orok campfire", "A Lesser Jeweller’s Orb: a third support socket")
note("G3_3", "silverfist", "bonus", "Kill Mighty Silverfist, right-click the book", "2 weapon set points", step="q10")
note("G3_3", "crypts", "bonus", "Go down into the Venom Crypts as well", "The venom there gives one bonus for good", step="q11", past="G3_4")
note("G3_3", "camp", "extra", "Save the people in the Troubled Camp", "They have a chest with rare gloves")
note("G3_2_1", "camp", "extra", "Save the people in the Troubled Camp", "They have a chest with rare boots")
note("G3_4", "venom", "bonus", "Find the Corpse-snake Venom", "Servi gives one bonus for good for it", item="Act3/SnakeLadyPotion", step="q11")
note("G3_5", "xyclucian", "bonus", "Kill Xyclucian: he drops the key to a trial", "The Trial of Chaos. 2 ascendancy points", item="UltimatumKeyQuest", step="trial-2")
note("G3_5", "camp", "extra", "Search the Ravaged Camp", "A rare body armour")
note("G3_6_1", "blackjaw", "bonus", "Kill Blackjaw, right-click the Flame Core", "+10% fire resistance, for good", item="Act3/SoulCoreConsumable", step="q12")
note("G3_6_1", "cores", "way", "Pick up the Small Soul Cores", "They open the stone doors in here", past="G3_6_2")
note("G3_6_2", "generators", "way", "Put Medium Soul Cores into both generators", "That wakes the boss. He has the Large Soul Core", item="Act3/VaalSoulGem", past="G3_2_2")
note("G3_2_2", "bog", "bonus", "Go to the Azak Bog as well", "Its witch gives 30 Spirit, for good", step="q14", past="G3_7")
note("G3_2_2", "levers", "way", "Pull all levers, the big one at the end too", "It drains the Drowned City. Then ask Alva", past="G3_8")
note("G3_2_2", "belt", "extra", "Search the Ravaged Corpse", "A rare belt")
note("G3_7", "witch", "bonus", "Kill Ignagduk, right-click the Gemrot Skull", "30 Spirit, for good", item="Act2/SpiritDraught2", step="q14")
note("G3_7", "spear", "item", "Take the witch’s spear to Servi", "You pick a charm", item="Act3/BogWitchBroom")
note("G3_8", "vault", "extra", "Go into the Molten Vault as well", "A bench in the town and an uncut skill gem", past="G3_9")
note("G3_9", "mektul", "item", "Kill Mektul, take the Hammer of Kamasa", "Oswald gives a bench and an uncut skill gem for it", item="Act3/VaalForgermasterHammer")
note("G3_11", "idol", "way", "Kill the queen, take the Temple Door Idol", "It opens the big door in the town", item="Act3/ZigguratDoorKey", past="G3_12")
note("G3_11", "mushrooms", "extra", "Find three mushrooms for the Cauldron Keeper", "Red, green and blue. A life and a mana flask", item="Act3/MushroomRed Act3/MushroomGreen Act3/MushroomBlue")
note("G3_14", "heart", "bonus", "Kill Vaal Goliaths: one drops a heart", "For the altar in Aggorat. 2 weapon set points", item="Act3/SacrificialHeart", step="q15")
note("G3_14", "statue", "extra", "Touch the Chaos Statue", "One more key for the Trial of Chaos")
note("G3_14", "idols", "extra", "Take the golden idols with you", "Oswald in the town buys them")
note("G3_16", "altar", "bonus", "Use a Sacrificial Heart on the altar", "2 weapon set points. Vaal Goliaths drop the heart", step="q15")

# ---- act 4 ----
item("Act4/BoatCharter", "give", "Show the Boat Charter to Makoru", "At the dock in Kingsmarch. She sails to the islands", got="G4_town", at="G4_town", who="Makoru", past="G4_1_1 G4_2_1 G4_3_1 G4_4_1 G4_5_1 G4_7")
item("Act4/MapFragment1 Act4/MapFragment2 Act4/MapFragment3 Act4/MapFragment4", "give", "Bring the map pieces to Dannig", "In Kingsmarch. All four lead to Plunder’s Point", got="G4_1_1 G4_2_1 G4_3_1 G4_7", at="G4_town", who="Dannig", also="TreasureMapFragments", past="G4_13")
item("SoulCores/GreaterRuneBlankQuest", "give", "Bring the Blank Greater Rune to Dannig", "In Kingsmarch. You pick which rune it becomes", got="G4_1_1", at="G4_town", who="Dannig", act=4)
item("Act4/Verisium", "give", "Bring the Verisium Ingots to Dannig", "In Kingsmarch. He makes spikes from them", step="q19", got="G4_2_2", at="G4_town", who="Dannig")
item("Act4/VerisiumSpikes", "place", "Free Freya with the Verisium Spikes", "In Journey’s End. Be ready for a boss", step="q19", got="G4_town", at="G4_2_2")
item("Act4/BlindBeastSkillBook", "use", "Right-click the Mist-shrouded Tome", BOOKWHY, step="q19", got="G4_town")
item("Act4/GreatWhiteOneDrop", "give", "Bring the Shark Fin to Kaimana", "In Ngakanu. You pick one bonus for good", step="q16", got="G4_3_1", at="G4_11_1a G4_town", who="Kaimana")
item("Act4/KaomTotem", "use", "Right-click Kaom’s Lesson", "+30% armour, evasion and energy shield", step="q16", got="G4_11_1a G4_town")
item("Act4/RakiataTotem", "use", "Right-click Rakiata’s Lesson", "Its bonus counts only after that", step="q16", got="G4_11_1a G4_town")
item("Act4/SirenPearl", "give", "Bring the Humming Pearl to Rog", "In Kingsmarch. A rare Pearlescent Amulet", got="G4_3_2", at="G4_town", who="Rog")
item("Act4/ScourgeOfTheSkiesTalons", "give", "Bring the Severed Talon to Rog", "In Kingsmarch. You pick a ring", got="G4_7", at="G4_town", who="Rog")
item("Act4/PrisonerRegeneratingLiver", "give", "Bring the Ever-healing Liver to Rog", "In Kingsmarch. You pick an amulet", got="G4_5_2", at="G4_town", who="Rog")
item("Act4/PetrifiedSirenHead", "give", "Bring the Siren’s Head to Rog", "In Kingsmarch. He pays for it", got="G4_3_2", at="G4_town", who="Rog")
item("Act4/SirenVocalCords", "give", "Bring the Siren’s Vocal Cords to Rog", "In Kingsmarch. He pays for them", got="G4_3_2", at="G4_town", who="Rog")
item("Act4/PrisonKey", "place", "Open the chapel with the Chapel Key", "Here in the prison. The goddess gives a flask bonus", step="q17", got="G4_5_1", at="G4_5_1")
item("Act4/BlankTattoo1 Act4/BlankTattoo2 Act4/BlankTattoo3", "place", "Bring the blank tattoo to a Totem of Hinekora", "In the Halls of the Dead. You pick the bonus", step="q21", got="G4_4_2", at="G4_4_2")
item("Act4/Tattoo1 Act4/Tattoo2 Act4/Tattoo3 Act4/Tattoo1_2 Act4/Tattoo2_2 Act4/Tattoo3_2", "use", "Right-click the tattoo", "Its bonus counts only after that", step="q21", got="G4_4_2", also="Tattoos/TattooDex01 Tattoos/TattooInt01 Tattoos/TattooStr01")
item("Act4/BlankTattoo4", "give", "Give the Silver Coin to Navali", "In the Halls of the Dead. Then 2 weapon set points", step="q20", got="G4_4_2", at="G4_4_2 G4_4_3", who="Navali")
item("Act4/Tattoo4", "use", "Right-click the Tattoo of Hinekora", BOOKWHY, step="q20", got="G4_4_3")
book("Act4/YamaBossSkillBook", "q20", "G4_4_3")

note("G4_town", "charter", "way", "Get the Boat Charter from Rog", "Then Makoru at the dock sails to the islands", item="Act4/BoatCharter", past="G4_1_1 G4_2_1 G4_3_1 G4_4_1 G4_5_1 G4_7")
note("G4_1_1", "map", "item", "Search the Flayed Sailor for a map piece", "All four lead to Plunder’s Point. Dannig wants them", item="Act4/MapFragment1", past="G4_13")
note("G4_1_1", "beast", "extra", "Kill the Blind Beast", "A Blank Greater Rune for Dannig, an uncut skill gem")
note("G4_1_1", "orb", "extra", "Open the Fossilised Formation", "A Lesser Jeweller’s Orb")
note("G4_1_2", "matiki", "way", "Kill Krutog, then open Matiki’s cage", "He shows the way to the Eye of Hinekora", past="G4_4_1")
note("G4_2_1", "map", "item", "Open the Dead Man’s Chest for a map piece", "All four lead to Plunder’s Point. Dannig wants them", item="Act4/MapFragment2", past="G4_13")
note("G4_2_2", "hartlin", "bonus", "Kill Captain Hartlin, take the Verisium", "Dannig’s spikes free Freya. Then 2 weapon set points", item="Act4/Verisium", step="q19")
note("G4_3_1", "shark", "bonus", "Kill the Great White One, take the fin", "Kaimana in Ngakanu gives one bonus for good", item="Act4/GreatWhiteOneDrop", step="q16")
note("G4_3_1", "map", "item", "Search the Petrified Pirate for a map piece", "All four lead to Plunder’s Point. Dannig wants them", item="Act4/MapFragment3", past="G4_13")
note("G4_3_1", "crab", "extra", "Kill the rare crab in the Crabshell Cavern", "An uncut support gem (level 4)")
note("G4_3_2", "pearl", "item", "Open the Beckoning Clam twice", "Its pearl: Rog gives a rare amulet for it", item="Act4/SirenPearl")
note("G4_4_1", "hall", "bonus", "Pay your respects in the Silent Hall", "+5% mana, for good. After the three tests", step="q18")
note("G4_4_2", "tests", "bonus", "Do all three small tests", "Three tattoos: 5% resistance or 5 of an attribute", step="q21")
note("G4_4_2", "yama", "bonus", "Beat Yama, give his Silver Coin to Navali", "2 weapon set points in the end", item="Act4/BlankTattoo4", step="q20")
note("G4_4_3", "navali", "bonus", "Talk to Navali, then right-click her tattoo", "2 weapon set points", item="Act4/Tattoo4", step="q20")
note("G4_5_1", "chapel", "bonus", "Find the Chapel Key, ask the goddess", "30% more life or mana from flasks, for good", item="Act4/PrisonKey", step="q17")
note("G4_5_1", "armoury", "extra", "Look for the lever of the Armoury", "A room full of gear")
note("G4_5_2", "prisoner", "item", "Kill the Prisoner, take his liver", "Rog gives an amulet for it", item="Act4/PrisonerRegeneratingLiver")
note("G4_7", "talon", "item", "Kill the Scourge of the Skies, take the talon", "Rog gives a ring for it", item="Act4/ScourgeOfTheSkiesTalons")
note("G4_7", "map", "item", "Search the Corpse Nest for a map piece", "All four lead to Plunder’s Point. Dannig wants them", item="Act4/MapFragment4", past="G4_13")
note("G4_8b", "bells", "extra", "Ring the golden bells", "Morning: 3 Regal Orbs. Evening: 3 Exalted Orbs")

# ---- act 5 ----
item("Act5/HarbourBoatshedKey", "place", "Open the chest on the Fair Marylene", "The ship here in the harbour. Three rare jewels", got="G5_1", at="G5_1")
item("Act5/WaterWheelVial", "use", "Right-click the Mysterious Vial", "+5% life, for good", step="q22", got="G5_town")
item("Act5/CyclopsBossDrop", "give", "Bring Veronica to Cedrus", "In the Hideaway. 2 weapon set points", step="q23", got="G5_6", at="G5_town", who="Cedrus")
book("Act5/CyclopsBossSkillBook", "q23", "G5_town")
item("Act3/SpiritDraught3", "use", "Right-click the Gemcrust Skull", "40 Spirit, for good", step="q24", got="G5_8_2", act=5)
book("Act5/DwarvenPipeBossSkillBook", "q25", "G5_4")
item("Act5/DominusBust1 Act5/DominusBust2 Act5/DominusBust3 Act5/DominusBust4", "place", "Set up the four busts in the dining room", "The names there say which one goes where", got="G5_11", at="G5_11")
item("Act5/CradleScroll", "use", "Right-click the Twilight Doctrine", "It gives a lot of experience", got="G5_13")

note("G5_1", "ship", "extra", "Kill the Admiral, take his key to the ship", "The chest on the Fair Marylene: three rare jewels")
note("G5_town", "well", "bonus", "Ask Elwynian about the well", "It leads to +5% life, for good", step="q22", past="G5_3_1")
note("G5_town", "veronica", "bonus", "Got Veronica? Bring her to Cedrus", "2 weapon set points, once you right-click his book", item="Act5/CyclopsBossSkillBook", step="q23", after="G5_6")      # the bag reader has no picture of Veronica
note("G5_2", "cellars", "extra", "Climb down into the three smugglers’ cellars", "A rare item in each")
note("G5_3_1", "nests", "bonus", "Destroy the roach nests on the waterwheel", "Then Elwynian has a vial: +5% life, for good", step="q22")
note("G5_3_1", "rafe", "extra", "Rafe’s stash: the wall switch at the waypoint", "An uncut spirit gem", after="G5_12")
note("G5_5", "arena", "bonus", "Call Cedrus, then go to the Grand Arena", "2 weapon set points, off the way", step="q23", past="G5_6")
note("G5_6", "thrax", "bonus", "Kill Thrax, take Veronica with you", "Cedrus in the Hideaway gives 2 weapon set points", step="q23")
note("G5_6", "cassius", "extra", "Search Cassius, the man pinned to a wall", "A whole set of gear")
note("G5_7", "statues", "extra", "Solve the Ring of Statues", "A chest with gold and an item, sometimes a unique")
note("G5_8_1", "crypt", "bonus", "Go to the Blighted Crypt first", "40 Spirit, for good", step="q24", past="G5_8_2")
note("G5_8_2", "heart", "bonus", "Destroy the Heart of the Blight", "Then right-click the Gemcrust Skull: 40 Spirit", item="Act3/SpiritDraught3", step="q24")
note("G5_8_2", "elwynian", "extra", "Talk to Elwynian afterwards", "An uncut skill gem (level 14)")
note("G5_9", "maze", "extra", "Search the corners of the Hedge Maze", "Two chests")
note("G5_10", "den", "bonus", "Go to the Den of Pleasure as well", "2 weapon set points, off the way", step="q25", past="G5_4")
note("G5_4", "armando", "bonus", "Kill Armando, then right-click the book", "2 weapon set points", step="q25")
note("G5_11", "busts", "way", "Find the four busts for the dining room", "The names there say which one goes where", item="Act5/DominusBust1 Act5/DominusBust2 Act5/DominusBust3 Act5/DominusBust4", past="G5_13")
note("G5_11", "gemling", "extra", "Use the Gemling Apparatus", "A Gemcutter’s Prism")
note("G5_12", "rafe", "extra", "Talk to Rafe in the Makeshift Prison", "He tells of his stash in the Cisterns: a spirit gem")
note("G5_13", "doctrine", "extra", "Take the scroll from the Children’s Library", "Right-click it: a lot of experience")
note("G5_14", "tithings", "extra", "Click each shrine at the Forgotten Tithings", "Orbs. Stand right next to them")
note("G5_15", "bells", "extra", "Ring all three Tolling Bells", "Each gives an orb")
note("G5_15", "gate", "way", "Kill Magnus, then pull the lever", "It opens the Sea Gate", past="G5_16")

# ---- act 6 ----
book("Act6/OrianaSkillBook", "q26", "G6_5")
book("Act6/BeastKilledSkillBook", "q27", "G_Endgame_Town", act=6)

note("G6_1", "dreamers", "way", "Free Asala, Doryani and Tavakai first", "In any order. Then the way to Oriana opens", past="G6_5")
note("G6_2", "kaladi", "extra", "Find Kaladi near a waterfall", "She lets you pick a unique item")
note("G6_5", "oriana", "bonus", "Kill Oriana, then right-click the book", "2 weapon set points. Take it before you leave", step="q26")
note("G6_6_1", "essences", "extra", "Break the essence crystals on the way", "Free essences")
note("G_Endgame_Town", "doryani", "bonus", "Talk to Doryani, then right-click his book", "2 weapon set points", step="q27")

# ---- the battles of the league: the leader drops the key of the treasury in the same area ----
BATTLES = {"Act1MissionChestKey": "ForestCamp", "Act1VillageOffenceTreasuryKey": "Village_Offense", "Act1PrisonTreasuryKey": "Prison", "Act1NobleCemeteryTreasuryKey": "NobleCemetery", "Act2CaravanTreasuryKey": "Caravan", "Act2FaridunGatesTreasuryKey": "FaridunGates", "Act2FaridunQimahTreasuryKey": "FaridunQimah", "Act2SerpentClanTreasuryKey": "SerpentClan", "Act3CarverTreasuryKey": "Carver", "Act3PictRitualTreasuryKey": "Picts_Ritual", "Act3PictVillageTreasuryKey": "Picts_Village Picts_Village2", "Act4GoblinCampTreasuryKey": "GoblinCamp", "Act4KaruiOffenceTreasuryKey": "Karui_Offence", "Act4LostMenRitualTreasuryKey": "LostMen_Ritual", "Act5EstateSiegeTreasuryKey": "EstateSiege", "Act5LighthouseTreasuryKey": "Lighthouse Lighthouse2 Docks", "Act5QuarryTreasuryKey": "QuarryCamp", "Act5TemplesTreasuryKey": "Temples"}
FIELDS = ["Conquerors_" + a for v in BATTLES.values() for a in v.split()]
item(" ".join("Conquerors/" + k for k in BATTLES), "place", "Open the treasury with the key", "In this area. The key doesn’t work anywhere else", got=" ".join(FIELDS), at=" ".join(FIELDS), act=1)
for a in FIELDS: note(a, "key", "extra", "Pick up the key when their leader falls", "It opens the treasury in this area")

# ---- after the campaign: only what gives something for good ----
item("Endgame/LogbookQuestRune1", "use", "Right-click Olroth’s Boon", "1 weapon set point", act=10)
item("Endgame/LogbookQuestRune2", "use", "Right-click Vorana’s Boon", "+5% to all elemental resistances, for good", act=10)
item("Endgame/LogbookQuestRune3", "use", "Right-click Uhtred’s Boon", "10 Spirit, for good", act=10)
item("Endgame/LogbookQuestRune4", "use", "Right-click Medved’s Boon", "+5% life and mana, for good", act=10)

# ---- pictures that several things share ----
kind("Skillbooks/BileSoakedTome", "Book of Specialisation", "Act1/CrowbellSkillBook Act1/UnaSkillBook Act2/SerpentClanCasterBossDrop Act2/FinalLetterSkillBook Act3/QuadrillaSkillBook Act4/BlindBeastSkillBook Act4/YamaBossSkillBook Act5/CyclopsBossSkillBook Act5/DwarvenPipeBossSkillBook Act6/OrianaSkillBook Act6/BeastKilledSkillBook", "use", BOOK, BOOKWHY)
kind("Sanctum/Barya", "Barya", "", "place", "Take the Barya to the Trial of the Sekhemas", "On the desert map. 2 ascendancy points", step="trial-1", at="G2_13")
kind("FaustusLockboxKey", "Key", "Act5/HarbourBoatshedKey Conquerors/Act1MissionChestKey", "place", "Use the key before you leave this area", "It opens a treasury or a chest in here")
kind("DjinnFlaskFull", "Mysterious Vial", "Act5/WaterWheelVial")
kind("Runes/BlankRune", "Blank Rune", "SoulCores/RuneBlankQuest SoulCores/GreaterRuneBlankQuest")
kind("SnakeLadyPotionRed", "Venom Draught of Stone", "Act3/SnakeLadyPotionConsumable")
kind("SnakeLadyPotionBlue", "Venom Draught of Clarity", "Act3/SnakeLadyPotionConsumable3")
kind("EndgameQuestRune", "Boon", "Endgame/LogbookQuestRune1 Endgame/LogbookQuestRune2 Endgame/LogbookQuestRune3 Endgame/LogbookQuestRune4", "use", "Right-click the boon", "Its bonus counts only after that")
kind("Skillbooks/AtlasSkillBook", "Book of Knowledge", "", "use", "Right-click the Book of Knowledge", "Points for the Atlas. Only then they count", also="Skillbooks/AbyssAtlasSkillBook Skillbooks/BreachAtlasSkillBook Skillbooks/DeliriumAtlasSkillBook Skillbooks/ExpeditionAtlasSkillBook Skillbooks/MapBossAtlasSkillBook Skillbooks/PinnacleAtlasSkillBook Skillbooks/RitualAtlasSkillBook Skillbooks/UniqueAtlasSkillBook")
kind("Skillbooks/SkillOrb", "Crystalline Core of Knowledge", "", "use", "Right-click the Crystalline Core", "Points for the Atlas. Only then they count")
kind("SnakeLadyPotion", "Venom Draught", "Act3/SnakeLadyPotionConsumable Act3/SnakeLadyPotionConsumable2 Act3/SnakeLadyPotionConsumable3", "use", "Right-click the Venom Draught", "Its bonus counts only after that")

ORDER, DO = ["bonus", "item", "way", "extra"], ["use", "give", "place", "keep"]
LONGTEXT, LONGWHY = 45, 55
# areas of the campaign without a note, and why
SILENT = {"G1_10": "no way leads there", "G2_3a": "the way through opens with the horn", "G2_3s": "the same", "G2_8a": "no way leads there", "G2_11": "a short way", "G2_12": "only the last boss", "G3_10_Airlock": "the trial stands in the build", "G3_12": "only the boss", "G3_15": "no way leads there", "G3_17": "only the last boss", "G4_8a": "nothing sure", "G4_10": "only the boss", "G4_11_1a": "nothing sure", "G4_11_1b": "nothing sure", "G4_11_2": "only the last boss", "G4_13": "nothing sure", "G4_14": "nothing sure", "G4_9_": "nothing sure", "G5_16": "only the last boss", "G6_3": "nothing sure", "G6_4": "nothing sure", "G6_6_2": "only the last boss: the build has the step"}

def main(tables, app):
    bad = []; wrong = bad.append
    base = json.load(open(tables + "/base_items.json", encoding="utf-8")); areas = {a[0]: a for a in json.load(open(app + "/data/areas.json", encoding="utf-8"))}
    classes = {k.split("/QuestItems/", 1)[1]: v["item_class"] for k, v in base.items() if "/QuestItems/" in k}; names = {k.split("/QuestItems/", 1)[1]: v["name"] for k, v in base.items() if "/QuestItems/" in k}
    builds = {f: json.load(open(app + "/builds/" + f, encoding="utf-8")) for f in sorted(os.listdir(app + "/builds")) if f.endswith(".json")}
    steps = {s["id"]: s for b in builds.values() for s in b["steps"]}
    def line(what, text, most, dot=False):
        if not text: return
        if len(text) > most: wrong("%s: %d letters: %s" % (what, len(text), text))
        if "'" in text or '"' in text: wrong(what + ": straight quotes: " + text)
        if text != text.strip() or "  " in text or text.endswith("."): wrong(what + ": space or full stop at the end: " + text)
        if re.search(r"\b(please|simply|just)\b", text, re.I): wrong(what + ": a word we don't use: " + text)
    def act(ids, x):
        m = re.search(r"Act(\d)", ids[0]); return x["act"] or (int(m.group(1)) if m else areas[(x["got"] or x["at"])[0]][2])
    items = []; seen = {}
    for x in ITEMS:
        for i in x["ids"]:
            if i not in names: wrong("no such item: " + i); continue
            if names[i].startswith("[DNT"): wrong("not used in the game: " + i)
            if i in seen: wrong("twice: " + i)
            seen[i] = 1
        for a in x["got"] + x["at"]:
            if a not in areas: wrong("%s: no such area %s" % (x["ids"][0], a))
        if x["step"] and x["step"] not in steps: wrong("%s: no such step %s" % (x["ids"][0], x["step"]))
        if x["do"] not in DO: wrong(x["ids"][0] + ": what is " + x["do"])
        if x["do"] in ("give", "place") and not x["at"]: wrong(x["ids"][0] + ": where?")
        if x["do"] == "give" and not x["who"]: wrong(x["ids"][0] + ": to whom?")
        if x["do"] == "use" and x["at"]: wrong(x["ids"][0] + ": a right-click works anywhere")
        line(x["ids"][0], x["text"], LONGTEXT); line(x["ids"][0], x["why"], LONGWHY); line(x["ids"][0], x["part"], LONGTEXT); line(x["ids"][0], x["partwhy"], LONGWHY)
        if (x["need"] > 1) != bool(x["part"]): wrong(x["ids"][0] + ": need and part belong together")
        for a in x["past"]:
            if a not in areas: wrong("%s: no such area %s" % (x["ids"][0], a))
        o = {"id": x["ids"][0] + ("+" if len(x["ids"]) > 1 else ""), "name": names.get(x["ids"][0], ""), "act": act(x["ids"], x), "do": x["do"], "text": x["text"], "why": x["why"]}
        for k in ("step", "who"):
            if x[k]: o[k] = x[k]
        if x["got"]: o["from"] = x["got"]
        if x["at"]: o["at"] = x["at"]
        if x["past"]: o["past"] = x["past"]
        if all(classes.get(i) == "InstanceLocalItem" for i in x["ids"]): o["local"] = True      # it can't be taken out of its area
        if len(x["ids"]) + len(x["also"]) > 1: o["ids"] = (x["ids"] if len(x["ids"]) > 1 else []) + x["also"]; o["names"] = {i: names[i] for i in x["ids"][1:] if i in names and names[i] != o["name"]}
        if not o.get("names", 1): del o["names"]
        if x["need"] > 1: o["need"] = x["need"]; o["part"] = x["part"]; o["partWhy"] = x["partwhy"]
        items.append(o)
    for k in KINDS:
        for i in k["of"]:
            if i not in seen: wrong(k["id"] + ": not in the table: " + i)
        if k["id"] in seen: wrong("twice: " + k["id"])
        if k["step"] and k["step"] not in steps or any(a not in areas for a in k["at"]): wrong(k["id"] + ": step or area")
        line(k["id"], k["text"], LONGTEXT); line(k["id"], k["why"], LONGWHY); items.append({a: b for a, b in k.items() if b}); seen[k["id"]] = 1
    notes = []; texts = {}; count = {}; covered = set()
    for a in areas:                                                     # in the order of the game, and in each area the most useful first
        mine = [n for n in NOTES if n["area"] == a]; mine.sort(key=lambda n: ORDER.index(n["kind"])); count[a] = len(mine)
        many = len(mine) - len([n for n in mine if n["after"] and any(m["past"] == n["after"] for m in mine)])      # two that take turns count as one
        if many > 3: wrong("%s: %d notes" % (a, many))
        for n in mine:
            line(n["id"], n["text"], LONGTEXT); line(n["id"], n["why"], LONGWHY); notes.append({k: v for k, v in n.items() if v})
            if (n["area"], n["text"]) in texts: wrong("twice: " + n["text"])
            texts[n["area"], n["text"]] = 1
            for t in n["item"].split():
                if t not in seen and not any(t in i.get("ids", []) for i in items): wrong("%s: no such item %s" % (n["id"], t))
            for p in n["past"] + n["after"]:
                if p not in areas: wrong("%s: no such area %s" % (n["id"], p))
            if n["kind"] == "bonus" and not n["step"]: wrong(n["id"] + ": a bonus without a step")
            if n["step"]:
                covered.add(n["step"])
                if n["step"] not in steps: wrong("%s: no such step %s" % (n["id"], n["step"]))
    for n in NOTES:
        if n["area"] not in areas: wrong("%s: no such area" % n["id"])
    if len({n["id"] for n in NOTES}) < len(NOTES): wrong("an id twice")
    for b, d in builds.items():                                         # every permanent bonus of the builds has a note in one of its own areas
        for s in d["steps"]:
            if s["kind"] == "quest" and s.get("area") and re.match(r"q\d+$", s["id"]) and not any(n["step"] == s["id"] and n["area"] in s["area"].split() for n in NOTES): wrong("%s: no note for %s %s in %s" % (b, s["id"], s["do"], s["area"]))
    for a, x in areas.items():
        if x[4] == "campaign" and not x[1].startswith("[DNT") and not a.endswith("WorldMap") and not count[a] and a not in SILENT: wrong("%s %s: no note, and no reason why" % (a, x[1]))
        if a in SILENT and count[a]: wrong(a + " has notes now")
    doc = app + "/docs/quests-sources.md"; doc = open(doc, encoding="utf-8").read() if os.path.exists(doc) else ""      # no line without a source
    for x in items if doc else []:
        if (len(x.get("of", [])) != 1 or x.get("text")) and "`%s`" % x["id"].replace("Gallows/", "").rstrip("+") not in doc: wrong("no source for " + x["id"])
    for n in NOTES if doc else []:
        if "`%s`" % n["id"] not in doc and not n["area"].startswith("Conquerors_"): wrong("no source for " + n["id"])
    if bad: sys.exit("\n".join(bad))
    out = '{\n "items": [\n' + ",\n".join("  " + json.dumps(i, ensure_ascii=False) for i in items) + '\n ],\n "notes": [\n' + ",\n".join("  " + json.dumps(n, ensure_ascii=False) for n in notes) + "\n ]\n}\n"
    open(app + "/data/quests.json", "w", encoding="utf-8").write(out); small = json.dumps(json.loads(out), ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    with open(app + "/data/quests.gz", "wb") as f:
        with gzip.GzipFile(filename="", mode="wb", fileobj=f, compresslevel=9, mtime=0) as z: z.write(small)
    camp = {i for i in names if i.startswith("Gallows/") and not names[i].startswith("[DNT")}; told = {i for x in ITEMS for i in x["ids"]}
    print("%d orders for %d items, %d shared pictures, %d notes in %d areas, %d steps, %d bytes packed" % (len(ITEMS), len(told), len(KINDS), len(NOTES), len([a for a in count if count[a]]), len(covered), os.path.getsize(app + "/data/quests.gz")))
    print("left out of the campaign:", ", ".join("%s (%s)" % (names[i], i[8:]) for i in sorted(camp - told) if not i.startswith(("Gallows/Endgame", "Gallows/Conquerors"))))

main(sys.argv[1], sys.argv[2])
