# Where the quest items and area notes come from

Checked on 29 Dec 2026 for patch 1.0.1 (client 1.0.1.2.2). The table itself stands in `tools/make-quests.py`, which writes `data/quests.json` and refuses to when an area, an item, a step of the builds or a source here is missing. All sentences are our own.

## Sources
| | What | State |
|---|---|---|
| G | The game's own tables (repoe-fork/poe2): `base_items.json`, `world_areas.json`, `audio.json`. In audio.json every sentence has a name that says when it is spoken, that shows who takes what | 1.0.1.2.2 |
| T | Passive tree of 1.0 in Path of Building: the 19 hidden points for quest rewards, with their exact values | 1.0 |
| I | https://poe2db.tw/us/Quest_Items : the game's own help text on every quest item: what to do with it, what it grants | live, 29 Dec 2026 |
| D | https://poe2db.tw/us/Act_1 to Act_6: quests with rewards, points of interest of each area | Dec 2026 |
| L | A whole campaign as the game's log shows it (test file of Exiled Exchange 2): order of the areas, when the points came | 1.0.0, 11 Dec 2026 |
| P | https://poexile.com/campaign/ : a list of 190 steps | 1.0.1, 29 Dec 2026 |
| M | https://metabot.gg/en/path-of-exile-2/quest-items : all quest items with giver and taker | 1.0.1.2.2 |
| C | https://conquestcapped.com/guides/path-of-exile-2/ act-1, act-3, act-4, act-5, league-quests | 1.0, 12 Dec 2026 |
| K | https://conquestcapped.com/guides/path-of-exile-2/tips-and-tricks/ : rewards that always come | 1.0, 11 Dec 2026 |
| A | https://aelegionbuilds.com/tools/route/act-5/ | 1.0.1 |
| B | https://mobalytics.gg/poe-2/profile/lolcohol/guides/act-5-campaign-rewards-and-permanent-buffs | 25 Dec 2026 |
| E | https://eso-ui.com/news/path-of-exile-2-act-5-act-6-missables/ | Dec 2026 |
| O | https://opiest.com/guides/poe-2-act-5-act-6-puzzles-secrets-bosses-guide/ | 1.0 |
| S | https://games.gg/path-of-exile-2/guides/path-of-exile-2-plunders-point-map-pieces-loot-guide/ | 1.0.1, 28 Dec 2026 |
| V | https://www.poe-vault.com/poe2/news/where-to-find-the-knights-sword-in-path-of-exile-2-and-what-it-is-for | Dec 2026 |
| W | https://gamertagmythras.com/blog/path-of-exile-2/path-of-exile-2-conquerors-league-quests-walkthrough | 1.0 |
| H | https://allthings.how/path-of-exile-2-ogham-prison/ | Dec 2026 |
| R | https://gamesradar.com/games/action-rpg/path-of-exile-2-ancient-vows : where the two relics drop. Older, but P says the same for 1.0.1 | before 1.0 |

## Quest items
| Item | Order | Sources |
|---|---|---|
| Head of the Winter Wolf `Act1/CroneDrop` | Right-click the Head of the Winter Wolf | I T M P |
| Runed Girdle `Act1/RunedArtifact1` and 2 more | Bring all three runed pieces to Renly | M C |
| Runed Spikes `Act1/Spikes` | Stab the Runed Spikes into the three seals | M P C |
| Asinia's Memorial Key Piece `Act1/GraveyardKey1` and 1 more | Open the Memorial Gate with both key pieces | M P C |
| Count Lachlann's Ring `Act1/RingOfTheCount` | Bring Count Lachlann’s Ring to Una | M P G (UnaNewSignetRingResponse) |
| Knight's Sword `Act1/KnightsSwordQuest` | Put the Knight’s Sword on the Knight’s Grave | V W G (Conq_A1_ReturnMissingSword) |
| Book of Specialisation `Act1/CrowbellSkillBook` | Right-click the Book of Specialisation | I P C L |
| Gembloom Skull `Act1/SpiritDraught1` | Right-click the Gembloom Skull | I T M P |
| Una's Lute `Act1/Lute` | Bring Una her lute | M P C G (UnaLuteQuestEnd) |
| Book of Specialisation `Act1/UnaSkillBook` | Right-click the Book of Specialisation | I M L |
| Smithing Tools `Act1/CraftingBenchTools` | Bring Renly his Smithing Tools | M P C G (RenlyToolsFound) |
| Blank Rune `SoulCores/RuneBlankQuest` and 1 more | Bring the Blank Rune to Renly | I M C |
| Candlemass' Essence `Act1/ManorGargoyleDrop` | Right-click Candlemass’ Essence | I T M P |
| Reforging Hammer `Conquerors/ReforgingHammer` | Bring the Reforging Hammer to Varric | M C W G (Conq_A1_HammerPickUp) |
| Sanguar Resin `Conquerors/CrimsonIron` | Keep the Sanguar Resin | C W |
| Balbala's Barya `Sanctum/SanctumKeyQuest` | Take Balbala’s Barya to her trial | I M P G (ShambrinTraitorQuestEnd) |
| Mastodon Tusks `Act2/MastodonTusks` | Bring the Mastodon Tusks to Zarka | I M P D |
| The Essence of Water `Act2/EssenceOfTheWaterGod` | Bring the Essence of Water to Zarka | I M P D |
| The Flame Ruby `Act2/EyeOfTheTitan` | Bring the Flame Ruby to Zarka | I M P D |
| The Horn of the Vastiri `Act2/AncientGateKey` | Sound the horn on the roof of the caravan | I M P |
| Book of Specialisation `Act2/SerpentClanCasterBossDrop` | Right-click the Book of Specialisation | I P L |
| Kabala Clan Relic `Act2/MedallionSerpentClan` and 1 more | Put both clan relics on the altar | M T P D |
| Sigil of the Third Pact `Act2/MedallionCombined` | Put the sigil on the altar | I T |
| Final Letter `Act2/SuicideNote` | Bring the Final Letter to Shambrin | M P L G (ShambrinTraditionsTollEnd) |
| Book of Specialisation `Act2/FinalLetterSkillBook` | Right-click the Book of Specialisation | I M L |
| Book of Specialisation `Act3/QuadrillaSkillBook` | Right-click the Book of Specialisation | I P C L |
| Corpse-snake Venom `Act3/SnakeLadyPotion` | Bring the Corpse-snake Venom to Servi | M C P G (Servi_G3_Snake_Pit) |
| Venom Draught of Stone `Act3/SnakeLadyPotionConsumable` | Right-click the Venom Draught | I T C |
| Venom Draught of the Veil `Act3/SnakeLadyPotionConsumable2` | Right-click the Venom Draught | I T C |
| Venom Draught of Clarity `Act3/SnakeLadyPotionConsumable3` | Right-click the Venom Draught | I T C |
| Chimeral Inscribed Ultimatum `UltimatumKeyQuest` | Take the Ultimatum to the Temple of Chaos | I M P D |
| Small Soul Core `Act3/VaalKeyGem` and 4 more | Open a stone door with the Small Soul Core | C P G (Alva_G3_Machinarium_1) |
| The Flame Core `Act3/SoulCoreConsumable` | Right-click the Flame Core | I T M P |
| Medium Soul Core `Act3/VaalKeyGemMedium` and 3 more | Put the Medium Soul Core into a generator | P C G (Alva_G3_Machinarium_2) |
| Large Soul Core `Act3/VaalSoulGem` | Take the Large Soul Core to the stone altar | M P L G (Alva_G3_InTownAfterLargeSoulCoreGet) |
| Gemrot Skull `Act2/SpiritDraught2` | Right-click the Gemrot Skull | I T M C |
| Ignagduk's Ghastly Spear `Act3/BogWitchBroom` | Bring Ignagduk’s Ghastly Spear to Servi | M C P D |
| The Hammer of Kamasa `Act3/VaalForgermasterHammer` | Bring the Hammer of Kamasa to Oswald | M C P D |
| Temple Door Idol `Act3/ZigguratDoorKey` | Show the Temple Door Idol to Alva | M C P G (Alva_G3_Key_to_Ziggurat) |
| Red Mushroom `Act3/MushroomRed` and 2 more | Bring three mushrooms to the Cauldron Keeper | C D G (AggoratCroneGiveAllMushrooms) |
| Golden Idol `Act3/GoldIdol1` and 9 more | Sell the golden idols to Oswald | I M C |
| Sacrificial Heart `Act3/SacrificialHeart` | Use the heart on the altar in Aggorat | I M C P |
| Sacrificial Dagger `Act3/AggoratDagger` | Keep the Sacrificial Dagger | I M |
| Boat Charter `Act4/BoatCharter` | Show the Boat Charter to Makoru | M P D G (RogCharterObtained) |
| Torn Map Piece `Act4/MapFragment1` and 4 more | Bring the map pieces to Dannig | S I M |
| Blank Greater Rune `SoulCores/GreaterRuneBlankQuest` | Bring the Blank Greater Rune to Dannig | I M C |
| Verisium Ingots `Act4/Verisium` | Bring the Verisium Ingots to Dannig | M P D G (DannigA4QuestForge) |
| Verisium Spikes `Act4/VerisiumSpikes` | Free Freya with the Verisium Spikes | M P |
| Mist-shrouded Tome `Act4/BlindBeastSkillBook` | Right-click the Mist-shrouded Tome | I M P D |
| Shark Fin `Act4/GreatWhiteOneDrop` | Bring the Shark Fin to Kaimana | M P D L |
| Kaom's Lesson `Act4/KaomTotem` | Right-click Kaom’s Lesson | I T |
| Rakiata's Lesson `Act4/RakiataTotem` | Right-click Rakiata’s Lesson | I T |
| Humming Pearl `Act4/SirenPearl` | Bring the Humming Pearl to Rog | I M C P |
| Severed Talon `Act4/ScourgeOfTheSkiesTalons` | Bring the Severed Talon to Rog | M D G (KingsmarchRogScourgeOfTheSkiesTalon) |
| Ever-healing Liver `Act4/PrisonerRegeneratingLiver` | Bring the Ever-healing Liver to Rog | M D G (KingsmarchRogLiver) |
| The Siren's Head `Act4/PetrifiedSirenHead` | Bring the Siren’s Head to Rog | M G (KingsmarchRogSirenHead) |
| The Siren's Vocal Cords `Act4/SirenVocalCords` | Bring the Siren’s Vocal Cords to Rog | M G (KingsmarchRogSirenCords) |
| Chapel Key `Act4/PrisonKey` | Open the chapel with the Chapel Key | D P |
| Blank Tattoo of Tawhoa `Act4/BlankTattoo1` and 2 more | Bring the blank tattoo to a Totem of Hinekora | I M P D |
| Dexterity Tattoo of Tawhoa `Act4/Tattoo1` and 8 more | Right-click the tattoo | I T M |
| Silver Coin `Act4/BlankTattoo4` | Give the Silver Coin to Navali | I M P |
| Tattoo of Hinekora `Act4/Tattoo4` | Right-click the Tattoo of Hinekora | I M P |
| Book of Specialisation `Act4/YamaBossSkillBook` | Right-click the Book of Specialisation | I D L |
| Seafarer's Key `Act5/HarbourBoatshedKey` | Open the chest on the Fair Marylene | A B E O |
| Mysterious Vial `Act5/WaterWheelVial` | Right-click the Mysterious Vial | I T M P |
| Veronica `Act5/CyclopsBossDrop` | Bring Veronica to Cedrus | M P E |
| Book of Specialisation `Act5/CyclopsBossSkillBook` | Right-click the Book of Specialisation | I M L |
| Gemcrust Skull `Act3/SpiritDraught3` | Right-click the Gemcrust Skull | I T M P |
| Book of Specialisation `Act5/DwarvenPipeBossSkillBook` | Right-click the Book of Specialisation | I P L |
| Bust of Voll `Act5/DominusBust1` and 3 more | Set up the four busts in the dining room | A P O |
| Twilight Doctrine `Act5/CradleScroll` | Right-click the Twilight Doctrine | I A B |
| Book of Specialisation `Act6/OrianaSkillBook` | Right-click the Book of Specialisation | I P E |
| Book of Specialisation `Act6/BeastKilledSkillBook` | Right-click the Book of Specialisation | I P E |
| Outpost Key `Conquerors/Act1MissionChestKey` and 17 more | Open the treasury with the key | C W H |
| Olroth's Boon `Endgame/LogbookQuestRune1` | Right-click Olroth’s Boon | I M |
| Vorana's Boon `Endgame/LogbookQuestRune2` | Right-click Vorana’s Boon | I T |
| Uhtred's Boon `Endgame/LogbookQuestRune3` | Right-click Uhtred’s Boon | I T |
| Medved's Boon `Endgame/LogbookQuestRune4` | Right-click Medved’s Boon | I T |
| Book of Specialisation `Skillbooks/BileSoakedTome` | Right-click the Book of Specialisation | I T |
| Barya `Sanctum/Barya` | Take the Barya to the Trial of the Sekhemas | I M |
| Key `FaustusLockboxKey` | Use the key before you leave this area | C H A |
| Blank Rune `Runes/BlankRune` | (decided by the act) | I M |
| Boon `EndgameQuestRune` | Right-click the boon | I T |
| Book of Knowledge `Skillbooks/AtlasSkillBook` and 8 more | Right-click the Book of Knowledge | I |
| Crystalline Core of Knowledge `Skillbooks/SkillOrb` | Right-click the Crystalline Core | I |
| Venom Draught `SnakeLadyPotion` | Right-click the Venom Draught | I T |

## Areas
| Area | Note | Sources |
|---|---|---|
| The Riverbank `G1_1:chest` | Open the big chest on the way | C P |
| Clearfell `G1_2:beira` | Kill Beira, then right-click the wolf’s head | P C T |
| Clearfell `G1_2:camp` | Search the Mysterious Campsite | C P |
| Clearfell `G1_2:burrow` | Go down into the Mud Burrow as well | C P D |
| Mud Burrow `G1_3:devourer` | Kill the Devourer, then talk to Renly | D P G (RenlyDevourerKilled) |
| The Grelwood `G1_4:tree` | Find the Tree of Souls, then the Red Vale | P D C |
| The Grelwood `G1_4:spikes` | Stab the Runed Spikes into the three seals | M P C |
| The Grelwood `G1_4:hut` | Kill Areagne in her hut, open the cauldron | C P |
| The Grelwood `G1_4:bramble` | Kill the Brambleghast | C |
| The Red Vale `G1_5:obelisks` | Switch on all three Obelisks of Rust | P C M |
| The Grim Tangle `G1_6:druid` | Kill the Rotten Druid | P C |
| Cemetery of the Eternals `G1_7:gate` | Get both key pieces for the Memorial Gate | P C L |
| Cemetery of the Eternals `G1_7:ruin` | Open the grave in the Ancient Ruin | P C |
| Cemetery of the Eternals `G1_7:knight` | Bring the Knight’s Sword back to his grave | V W |
| Mausoleum of the Praetor `G1_8:draven` | Kill Draven for his key piece | P C |
| Mausoleum of the Praetor `G1_8:basin` | Find the Rite of Blood behind a pillar switch | C W D |
| Mausoleum of the Praetor `G1_8:riches` | Open the room of the Forgotten Riches | C P |
| Tomb of the Consort `G1_9:asinia` | Kill Asinia for her key piece | P C |
| Tomb of the Consort `G1_9:trove` | Open the Embattled Trove | C P D |
| Hunting Grounds `G1_11:crowbell` | Kill the Crowbell, then right-click the book | P C L |
| Hunting Grounds `G1_11:freythorn` | Go to Freythorn as well, it is off the way | P C |
| Hunting Grounds `G1_11:ritual` | Do the Dryadic Ritual | P C D |
| Freythorn `G1_12:king` | Clear three small altars, then the big one | P C T |
| Freythorn `G1_12:finn` | Afterwards talk to Finn in the town | P C D |
| Ogham Farmlands `G1_13_1:lute` | Take the lute from Una’s hut | P C L |
| Ogham Farmlands `G1_13_1:crop` | Look for the Crop Circle | C D |
| Ogham Village `G1_13_2:tools` | Take the Smithing Tools from Renly’s forge | P C M |
| Ogham Village `G1_13_2:rune` | Open the Blacksmith’s Chest next to the tools | P C I |
| Ogham Village `G1_13_2:leitis` | Kill the Executioner, then free Leitis | P C D |
| The Manor Ramparts `G1_14:gallows` | Look for the gallows and touch the rope | P C D |
| Ogham Manor `G1_15:candlemass` | Kill Candlemass, then right-click his essence | P C T |
| Vastiri Outskirts `G2_1:rathbreaker` | Kill Rathbreaker, then talk to Zarka | P D |
| Traitor's Passage `G2_2:balbala` | Kill Balbala: she drops the key to a trial | P D M |
| Traitor's Passage `G2_2:bell` | Open the Bell Chest | P D |
| The Halani Gates `G2_3:asala` | Call Asala and guard her at the levers | P D L |
| Keth `G2_4_1:kabala` | Kill Kabala, then right-click the book | P L D |
| Keth `G2_4_1:relic` | Kill enemies until the Kabala relic drops | R P |
| Keth `G2_4_1:shrine` | Search the Abandoned Shrine | P K D |
| The Lost City `G2_4_2:tomb` | Open the chest in the Golden Tomb | K P D |
| Buried Shrines `G2_4_3:water` | Kill Azarian, take the Essence of Water | P D M L |
| Buried Shrines `G2_4_3:ring` | Pick a ring at the Elemental Offering | P K D |
| Mastodon Badlands `G2_5_1:bones` | Search the Shrine of Bones | P D |
| Mastodon Badlands `G2_5_1:souls` | Go through the Lightless Passage | P L |
| The Bone Pits `G2_5_2:sun` | Kill enemies until the Sun Clan relic drops | R P D |
| The Bone Pits `G2_5_2:tusks` | Kill Iktab and Ekbab, take the tusks | P D M |
| Valley of the Titans `G2_6:altar` | Put both clan relics on the altar | P T M |
| Valley of the Titans `G2_6:seals` | Switch on all three Ancient Seals | P D |
| The Titan Grotto `G2_7:ruby` | Kill Zalmarath, take the Flame Ruby | P D M |
| Deshar `G2_8:letter` | Follow the rhoa tracks to the Final Letter | P D M G (RhoaFootprintsSeen) |
| Path of Mourning `G2_9_1:vases` | Search the Shifting Vases | P D |
| The Spires of Deshar `G2_9_2:sisters` | Touch the shrine of the Sisters of Garukhan | P D T |
| Mawdun Quarry `G2_10_1:cache` | Find the Faridun War Cache past the bridge | P K D |
| Mawdun Mine `G2_10_2:risu` | Kill Rudja, then let Risu out | P D |
| Sandswept Marsh `G3_1:rootdredge` | Kill Rootdredge | P C |
| Sandswept Marsh `G3_1:campfire` | Open the basket at the Orok campfire | P C D |
| Infested Barrens `G3_2_1:camp` | Save the people in the Troubled Camp | C D |
| The Matlan Waterways `G3_2_2:bog` | Go to the Azak Bog as well | P L D |
| The Matlan Waterways `G3_2_2:levers` | Pull all levers, the big one at the end too | P G (UseLastToReduceWaterInCamp) |
| The Matlan Waterways `G3_2_2:belt` | Search the Ravaged Corpse | P K |
| Jungle Ruins `G3_3:silverfist` | Kill Mighty Silverfist, right-click the book | P C L |
| Jungle Ruins `G3_3:crypts` | Go down into the Venom Crypts as well | P C T |
| Jungle Ruins `G3_3:camp` | Save the people in the Troubled Camp | C D |
| The Venom Crypts `G3_4:venom` | Find the Corpse-snake Venom | P C M |
| Chimeral Wetlands `G3_5:xyclucian` | Kill Xyclucian: he drops the key to a trial | P C D |
| Chimeral Wetlands `G3_5:camp` | Search the Ravaged Camp | C D |
| Jiquani's Machinarium `G3_6_1:blackjaw` | Kill Blackjaw, right-click the Flame Core | P C T |
| Jiquani's Machinarium `G3_6_1:cores` | Pick up the Small Soul Cores | P C |
| Jiquani's Sanctum `G3_6_2:generators` | Put Medium Soul Cores into both generators | P C |
| The Azak Bog `G3_7:witch` | Kill Ignagduk, right-click the Gemrot Skull | P C T |
| The Azak Bog `G3_7:spear` | Take the witch’s spear to Servi | P C M |
| The Drowned City `G3_8:vault` | Go into the Molten Vault as well | P C |
| The Molten Vault `G3_9:mektul` | Kill Mektul, take the Hammer of Kamasa | P C M |
| Apex of Filth `G3_11:idol` | Kill the queen, take the Temple Door Idol | P C M |
| Apex of Filth `G3_11:mushrooms` | Find three mushrooms for the Cauldron Keeper | C D |
| Utzaal `G3_14:heart` | Kill Vaal Goliaths: one drops a heart | P D I |
| Utzaal `G3_14:statue` | Touch the Chaos Statue | P D |
| Utzaal `G3_14:idols` | Take the golden idols with you | C D I |
| Aggorat `G3_16:altar` | Use a Sacrificial Heart on the altar | P C I L |
| Kingsmarch `G4_town:charter` | Get the Boat Charter from Rog | P M D |
| Isle of Kin `G4_1_1:map` | Search the Flayed Sailor for a map piece | S P D |
| Isle of Kin `G4_1_1:beast` | Kill the Blind Beast | C P D |
| Isle of Kin `G4_1_1:orb` | Open the Fossilised Formation | C D |
| Volcanic Warrens `G4_1_2:matiki` | Kill Krutog, then open Matiki’s cage | P D L |
| Kedge Bay `G4_2_1:map` | Open the Dead Man’s Chest for a map piece | S P D |
| Journey's End `G4_2_2:hartlin` | Kill Captain Hartlin, take the Verisium | P M D |
| Whakapanu Island `G4_3_1:shark` | Kill the Great White One, take the fin | P C D M |
| Whakapanu Island `G4_3_1:map` | Search the Petrified Pirate for a map piece | S P D |
| Whakapanu Island `G4_3_1:crab` | Kill the rare crab in the Crabshell Cavern | C D |
| Singing Caverns `G4_3_2:pearl` | Open the Beckoning Clam twice | P C D M |
| Eye of Hinekora `G4_4_1:hall` | Pay your respects in the Silent Hall | P D T |
| Halls of the Dead `G4_4_2:tests` | Do all three small tests | P D T M |
| Halls of the Dead `G4_4_2:yama` | Beat Yama, give his Silver Coin to Navali | P M D L |
| Trial of the Ancestors `G4_4_3:navali` | Talk to Navali, then right-click her tattoo | P M L |
| Abandoned Prison `G4_5_1:chapel` | Find the Chapel Key, ask the goddess | P D T |
| Abandoned Prison `G4_5_1:armoury` | Look for the lever of the Armoury | C D |
| Solitary Confinement `G4_5_2:prisoner` | Kill the Prisoner, take his liver | M P |
| Shrike Island `G4_7:talon` | Kill the Scourge of the Skies, take the talon | M P |
| Shrike Island `G4_7:map` | Search the Corpse Nest for a map piece | S P D |
| Arastas `G4_8b:bells` | Ring the golden bells | P C D |
| The Hideaway `G5_town:well` | Ask Elwynian about the well | P D |
| The Hideaway `G5_town:veronica` | Got Veronica? Bring her to Cedrus | M P E |
| Oriath Harbour `G5_1:ship` | Kill the Admiral, take his key to the ship | A B E O |
| Slums of Theopolis `G5_2:cellars` | Climb down into the three smugglers’ cellars | A B |
| The Cisterns `G5_3_1:nests` | Destroy the roach nests on the waterwheel | P D T |
| The Cisterns `G5_3_1:rafe` | Rafe’s stash: the wall switch at the waypoint | A E B |
| Den of Pleasure `G5_4:armando` | Kill Armando, then right-click the book | P D L |
| Plaza of Patrons `G5_5:arena` | Call Cedrus, then go to the Grand Arena | P A E |
| The Grand Arena `G5_6:thrax` | Kill Thrax, take Veronica with you | P M L |
| The Grand Arena `G5_6:cassius` | Search Cassius, the man pinned to a wall | A B O |
| Eternal Pantheon `G5_7:statues` | Solve the Ring of Statues | A B O |
| The Hallowed Tombs `G5_8_1:crypt` | Go to the Blighted Crypt first | P D T |
| Blighted Crypt `G5_8_2:heart` | Destroy the Heart of the Blight | P D T |
| Blighted Crypt `G5_8_2:elwynian` | Talk to Elwynian afterwards | P A O |
| Gardens of Cecilia `G5_9:maze` | Search the corners of the Hedge Maze | A C D |
| Fallen Estates `G5_10:den` | Go to the Den of Pleasure as well | P D |
| Estate of the High Templar `G5_11:busts` | Find the four busts for the dining room | P A |
| Estate of the High Templar `G5_11:gemling` | Use the Gemling Apparatus | A B D |
| The Undercroft `G5_12:rafe` | Talk to Rafe in the Makeshift Prison | P A E |
| Cradle of the Nine `G5_13:doctrine` | Take the scroll from the Children’s Library | A B I |
| The Procession Hall `G5_14:tithings` | Click each shrine at the Forgotten Tithings | A D |
| Noble Terraces `G5_15:gate` | Kill Magnus, then pull the lever | P G (A5_NobleTerraces_UrsusKilled) |
| Noble Terraces `G5_15:bells` | Ring all three Tolling Bells | A B D |
| Corrupted Expanse `G6_1:dreamers` | Free Asala, Doryani and Tavakai first | P O |
| Asala's Dream `G6_2:kaladi` | Find Kaladi near a waterfall | E O B G (OnWaterPriestessUniqueChosen) |
| Oriana's Dream `G6_5:oriana` | Kill Oriana, then right-click the book | P E L |
| Domain of the Beast `G6_6_1:essences` | Break the essence crystals on the way | E P |
| The Ziggurat Refuge `G_Endgame_Town:doryani` | Talk to Doryani, then right-click his book | P E |
| 21 battle areas of the league `Conquerors_...:key` | Pick up the key when their leader falls | C W H, the names of the keys: G |

## Where sources disagree
- **Map pieces:** older pages say Makoru takes them. The game's own help text says Dannig, and S (1.0.1) explains it: Dannig takes them one by one, then Makoru sails to Plunder's Point.
- **Shark Fin and Venom Draught:** some pages say the choice can be changed later, others that it can't. So our sentences say neither. The builds say "You cannot change it later" for the draught (P: it can be changed).
- **Shifting Vases (G2_9_1):** a support gem (P) or a skill gem (older pages). We say "an uncut gem".
- **Skulls:** the ids are misleading. SpiritDraught2 (id says act 2) is the Gemrot Skull of Ignagduk in act 3, SpiritDraught3 (id says act 3) is the Gemcrust Skull of the Heart of the Blight in act 5. The picture names and the values in T prove it.

## Pictures that come from poe2db
The public export of the game's files has no picture of these, so the ones the bag reader compares with come from poe2db's picture server (taken on 29 Dec 2026 through the browser, with the player's yes): Knight's Sword, Golden Emblem, the Seafarer's Key and all treasury keys (they share one), Veronica, Twilight Doctrine, the four busts, Reforging Hammer, Sanguar Resin, Sevira's three signets and the two Coalesced Essences. They were only tested drawn into bags, nobody has seen one of them in a real bag yet: that one isn't seen still proves nothing. What to do with them also stands in the notes of the areas where they lie; for Veronica the Hideaway has a note of its own, because she has to be carried there.

## Left out, and why
- **Interlude items** (Vials of Sacred Water, Yoon's and Rangeen's Barya, Icy Tusks, Warden's Ledger, Molten One's Gift, 3 books): the interludes were taken out of the game with 1.0, their areas are gone from `world_areas.json`.
- **Ancestral Steel, Vagrant's Brew, Maggot Husk, both bladders, Burning Heart, both Decanters, Frost Cores, Half-Digested Sulphite, Sulphite Potion, Krutog's Lip Plate, Plucked Eyeballs, Shovel, the book of the Bog Witch:** they still have an entry in the game's table, but no list for 1.0.1 has them (M has all that can be got), and those that would give a bonus have no hidden point in T. The Library of Kamasa, where the Frost Cores would be, has no way in.
- **The second kind of Candlemass' Essence and three Venom Draughts (of the Lost, the Sky, the Marshes):** from the second difficulty that doesn't exist any more.
- **Atziri's Medallion:** belongs to Atziri's Temple, not to the campaign. **Vault keys of the three castles, signets, logbooks, boss keys:** after the campaign, and most of them can be sold: an order would be wrong as often as right. Only the four boons and the Atlas books are in, they give something for good.
- **Not sure enough for 1.0.1:** Ursea's drop (two pages, two answers), the Artificer's Orb in the Cemetery Block, the two Greater Runes at the chess board, what the rare enemies of act 6 give, what is in the Lost Catacombs, the Skull of the Titan, the Mystic Refuge and the Deserted Post, the Vaal Beacons.
- Two pages could not be opened: conquestcapped act-2 and act-6. Act 2 and act 6 stand on P, D, K, M and the log.
