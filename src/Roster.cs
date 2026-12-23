using System;
using UnityEngine;

namespace BellheartArena
{
    // Coordinates are spawn points near each vanilla arena, using the game's built-in entry grounding logic.
    internal sealed class Duel
    {
        internal readonly string Name, Room, Target;
        internal readonly Vector2 Point;
        internal readonly Action<PlayerData> Setup;
        internal readonly Func<PlayerData, bool> Won;
        internal readonly int Act;
        // Custom entries (see Custom.cs): menu label, plugin that must stay enabled, and a key suffix so their records stay separate.
        internal string Tag, Requires, Variant;
        // Custom boss in a room without a built-in encounter: no vanilla finale controller to judge victory.
        internal bool Standalone;
        // Variant that another mod starts and runs itself from Room (see Variants.cs).
        internal Host Host;
        internal string FightRoom => Host?.Arena ?? Room;
        internal string Key => Room + "/" + Target + (Variant == null ? "" : "#" + Variant);

        internal Duel(int act, string name, string room, float x, float y, string target,
             Action<PlayerData> setup, Func<PlayerData, bool> won = null)
        {
            Act = act; Name = name; Room = room; Target = target;
            Point = new Vector2(x, y); Setup = setup; Won = won;
        }

        internal void Prepare(PlayerData p)
        {
            p.permadeathMode = default;
            p.blackThreadWorld = Act == 3;
            p.act3_wokeUp = p.act3_enclaveWakeSceneCompleted = true;
            p.disablePause = p.disableInventory = p.isInvincible = false;
            p.disableSaveQuit = true;
            p.SeenBindPrompt = true;
            p.atBench = false;
            p.hasDash = p.hasWalljump = p.hasBrolly = p.hasHarpoonDash = p.hasDoubleJump = true;
            p.hasNeedolin = p.hasSuperJump = true;
            p.IsSilkSpoolBroken = false;
            p.HeroCorpseScene = "";
            p.healthBlue = 0;
            p.ResetTempRespawn();
            p.QuestCompletionData = new QuestCompletionData();
            string quest = Target switch
            {
                "Bone Flyer Giant" when Room == "Bone_East_08" => "Beastfly Hunt",
                "Slab Fly Broodmother" => "Broodmother Hunt",
                "Song Knight" => "Song Knight",
                "Abyss Mass" => "Steel Sentinel Pt2",
                "Pinstress Boss" => "Pinstress Battle",
                "Garmond Black Threaded Fighter" => "Garmond Black Threaded",
                "Tormented Trobbio" => "Tormented Trobbio",
                "Bone Hunter Trapper" => "Ant Trapper",
                "Mapper Spar NPC" => "Shakra Final Quest",
                "Bay Gull Huge" => "Giant Gull Hunt",
                "Blue Angel" => "Bay Linecaster",
                "Bay Pirate Boss" when Room == "Bay_Treasure_Island" => "Bay Final Treasure Final",
                "Blue Assistant" => "Extractor Blue",
                "Skull King" => "Skull King",
                _ => null
            };
            if (quest != null) p.QuestCompletionData.SetData(quest, QuestCompletionData.Accepted);
            if (Room == "Peak_07") p.QuestCompletionData.SetData("Pinstress Battle Pre", QuestCompletionData.Completed);
            p.slab_cloak_battle_completed = true;
            Setup(p);
        }

        internal static readonly Duel[] All = {
            new(1, "Moss Mother", "Tut_03", 47, 20, "Mossbone Mother",
                p =>
                {
                    p.completedTutorial = false;
                    p.defeatedMossMother = false;
                    p.encounteredMossMother = true;
                },
                p => p.defeatedMossMother),
            new(1, "Bell Beast", "Bone_05", 88, 7, "Bone Beast",
                p =>
                {
                    p.defeatedBellBeast = false;
                    p.encounteredBellBeast = true;
                },
                p => p.defeatedBellBeast),
            new(1, "Lace · Deep Docks", "Bone_East_12", 84, 10, "Lace Boss1",
                p =>
                {
                    // Deep Docks also disables the entire Boss Scene after visiting the Citadel or meeting Lace on the alternate route.
                    p.visitedCitadel = p.encounteredLace1Grotto = false;
                    p.defeatedLace1 = p.laceLeftDocks = false;
                    p.encounteredLace1 = true;
                },
                p => p.defeatedLace1),
            new(1, "Fourth Chorus", "Bone_East_08", 76, 12, "SG_head",
                p =>
                {
                    p.defeatedSongGolem = p.destroyedSongGolemRock = false;
                    p.encounteredSongGolem = true;
                },
                p => p.defeatedSongGolem),
            new(1, "Moorwing", "Greymoor_08", 30, 8, "Vampire Gnat",
                p =>
                {
                    p.defeatedVampireGnatBoss = false;
                    p.allowVampireGnatInAltLoc = p.visitedCitadel = p.visitedBellhart = p.encounteredVampireGnatBoss = true;
                },
                p => p.defeatedVampireGnatBoss),
            new(1, "Skull Tyrant · Marrow", "Bone_15", 85, 19, "Skull King",
                p =>
                {
                    p.skullKingAwake = true;
                    p.skullKingWillInvade = p.skullKingInvaded = p.skullKingKilled = p.skullKingDefeated = p.skullKingDefeatedBlackThreaded = false;
                },
                p => p.skullKingDefeated),
            new(1, "Skull Tyrant · Bone Bottom", "Bonetown", 262, 10, "Skull King",
                p =>
                {
                    p.churchKeeperIntro = p.visitedBoneBottom = p.seenBonetownDestroyed = p.skullKingInvaded = p.skullKingDefeated = true;
                    p.skullKingWillInvade = p.skullKingKilled = p.skullKingDefeatedBlackThreaded = p.DefeatedBonetownBoss = false;
                },
                p => p.skullKingKilled),
            new(1, "Savage Beastfly · Beast Chapel", "Ant_19", 55, 36, "Bone Flyer Giant",
                p => p.defeatedBoneFlyerGiant = false,
                p => p.defeatedBoneFlyerGiant),
            new(1, "Sister Splinter", "Shellwood_18", 37, 12, "Splinter Queen",
                p =>
                {
                    p.defeatedSplinterQueen = false;
                    p.encounteredSplinterQueen = true;
                },
                p => p.defeatedSplinterQueen),
            new(1, "Widow", "Belltown_Shrine", 60, 12, "Spinner Boss",
                p =>
                {
                    p.spinnerDefeated = p.SpinnerDefeatedTimePassed = p.bellShrineBellhart = false;
                    p.encounteredSpinner = true;
                },
                p => p.spinnerDefeated),
            new(1, "Great Conchflies", "Coral_11", 50, 17, "Driller",
                p =>
                {
                    p.defeatedCoralDrillers = p.defeatedCoralDrillerSolo = p.coralDrillerSoloReady = false;
                    p.encounteredCoralDrillers = true;
                },
                p => p.defeatedCoralDrillers),
            new(1, "Last Judge", "Coral_Judge_Arena", 24, 30, "Last Judge",
                p =>
                {
                    p.defeatedLastJudge = false;
                    p.encounteredLastJudge = true;
                },
                p => p.defeatedLastJudge),
            new(1, "Phantom", "Organ_01", 74, 109, "Phantom",
                p =>
                {
                    p.defeatedPhantom = p.hasParry = false;
                },
                p => p.defeatedPhantom),
            new(1, "Moss Mother · Duo", "Weave_03", 15, 23, "Mossbone Mother",
                p =>
                {
                    p.wokeLiftWeaver = false;
                    p.defeatedMossMother = true;
                }),
            new(2, "Forebrothers Signis & Gron", "Dock_09", 36.5f, 9, "Dock Guard",
                p =>
                {
                    p.defeatedDockForemen = false;
                    p.encounteredDockForemen = true;
                },
                p => p.defeatedDockForemen),
            new(2, "Savage Beastfly · Far Fields", "Bone_East_08", 74, 10, "Bone Flyer Giant",
                p =>
                {
                    p.defeatedSongGolem = p.destroyedSongGolemRock = p.defeatedBoneFlyerGiant = true;
                    p.defeatedBoneFlyerGiantGolemScene = false;
                },
                p => p.defeatedBoneFlyerGiantGolemScene),
            new(2, "Raging Conchfly", "Coral_27", 12, 37, "Coral Conch Driller Giant Solo",
                p =>
                {
                    p.defeatedCoralDrillers = p.coralDrillerSoloReady = p.encounteredCoralDrillerSolo = true;
                    p.defeatedCoralDrillerSolo = false;
                },
                p => p.defeatedCoralDrillerSolo),
            new(2, "Voltvyrm", "Coral_29", 172.2f, 27, "Zap Core Enemy",
                p => p.defeatedZapCoreEnemy = false,
                p => p.defeatedZapCoreEnemy),
            new(2, "Disgraced Chef Lugoli", "Dust_Chef", 38, 54, "Roachkeeper Chef (1)",
                p => p.defeatedRoachkeeperChef = p.gotPickledRoachEgg = p.roachkeeperChefCorpsePrepared = false,
                p => p.defeatedRoachkeeperChef),
            new(2, "Cogwork Dancers", "Cog_Dancers", 30, 9, "Dancer",
                p =>
                {
                    p.defeatedCogworkDancers = p.UnlockedMelodyLift = false;
                    p.encounteredCogworkDancers = true;
                },
                p => p.defeatedCogworkDancers),
            new(2, "Trobbio", "Library_13", 64, 19, "Trobbio",
                p =>
                {
                    p.defeatedTrobbio = p.trobbioCleanedUp = false;
                    p.encounteredTrobbio = true;
                },
                p => p.defeatedTrobbio),
            new(2, "Garmond & Zaza", "Library_09", 68, 19, "Garmond Fighter",
                p =>
                {
                    p.garmondInLibrary = p.metGarmond = true;
                    p.garmondInEnclave = p.garmondWillAidInForumBattle = p.garmondLibraryDefeatedHornet = p.garmondLibraryOffered = p.garmondLibrarySeen = false;
                },
                p => p.garmondWillAidInForumBattle),
            new(2, "Shakra", "Greymoor_08", 37, 8, "Mapper Spar NPC",
                p =>
                {
                    p.defeatedVampireGnatBoss = p.metMapper = true;
                    p.mapperAway = p.mapperSparIntro = false;
                    p.QuestCompletionData.SetData("Shakra Final Quest", QuestCompletionData.Completed);
                }),
            new(2, "The Unravelled", "Ward_02", 43, 10, "Conductor Boss",
                p =>
                {
                    p.wardBossDefeated = false;
                    p.wardBossHatchOpened = p.collectedWardBossKey = p.wardBossEncountered = true;
                },
                p => p.wardBossDefeated),
            new(2, "Broodmother", "Slab_16b", 53, 9, "Slab Fly Broodmother",
                p => p.defeatedBroodMother = p.broodMotherEyeCollected = p.tinyBroodMotherAppeared = false,
                p => p.defeatedBroodMother),
            new(2, "First Sinner", "Slab_10b", 34, 12, "First Weaver",
                p =>
                {
                    p.defeatedFirstWeaver = p.hasSilkBomb = false;
                    p.encounteredFirstWeaver = true;
                },
                p => p.defeatedFirstWeaver),
            new(2, "Groal the Great", "Shadow_18", 54, 14, "Swamp Shaman",
                p =>
                {
                    p.DefeatedSwampShaman = false;
                    p.metSwampMuckmen = true;
                },
                p => p.DefeatedSwampShaman),
            new(2, "Father of the Flame", "Belltown_08", 65, 14, "Wisp Pyre Effigy",
                p => p.defeatedWispPyreEffigy = false,
                p => p.defeatedWispPyreEffigy),
            new(2, "Second Sentinel", "Hang_17b", 36, 8, "Song Knight",
                p =>
                {
                    p.wokeSongChevalier = p.songChevalierQuestReady = p.encounteredSongChevalierBoss = true;
                    p.songChevalierEncounters = 6;
                    p.defeatedSongChevalierBoss = p.songChevalierEncounterCooldown = false;
                },
                p => p.defeatedSongChevalierBoss),
            new(2, "Summoned Saviour", "Bone_Steel_Servant", 31, 9, "Abyss Mass",
                p =>
                {
                    p.EncounteredSummonedSaviour = true;
                    p.QuestCompletionData.SetData("Steel Sentinel", QuestCompletionData.Completed);
                }),
            new(2, "Lace · The Cradle", "Song_Tower_01", 65, 103, "Lace Boss2 New",
                p =>
                {
                    // If the lift can already return, vanilla opens it immediately, skipping the rematch intro while Lace waits.
                    p.MelodyLiftCanReturn = false;
                    p.defeatedLaceTower = p.laceTowerDoorOpened = p.laceCorpseAddedEffects = false;
                    p.laceCorpsePosX = 0;
                    p.encounteredLaceTower = true;
                },
                p => p.defeatedLaceTower),
            new(2, "Grand Mother Silk", "Cradle_03", 33, 137, "Silk Boss",
                p =>
                {
                    p.encounteredSilk = true;
                    p.soulSnareReady = false;
                }),
            new(3, "Bell Eater", "Bellway_Centipede_Arena", 127, 13, "Centipede",
                p =>
                {
                    p.bellCentipedeAppeared = true;
                    p.UnlockedFastTravelTeleport = false;
                },
                p => p.UnlockedFastTravelTeleport),
            new(3, "Crawfather", "Room_CrowCourt_02", 34, 27, "Crawfather",
                p =>
                {
                    p.defeatedCrowCourt = p.PickedUpCrowMemento = false;
                    p.encounteredCrowCourt = true;
                },
                p => p.defeatedCrowCourt),
            new(3, "Gurr the Outcast", "Bone_East_18b", 175, 11, "Bone Hunter Trapper",
                p =>
                {
                    p.defeatedAntTrapper = false;
                    p.encounteredAntTrapper = true;
                },
                p => p.defeatedAntTrapper),
            new(3, "Lost Garmond", "Coral_33", 38, 66, "Garmond Black Threaded Fighter",
                p =>
                {
                    p.garmondBlackThreadDefeated = false;
                    p.garmondFinalQuestReady = true;
                },
                p => p.garmondBlackThreadDefeated),
            new(3, "Pinstress", "Peak_07", 32, 92, "Pinstress Boss",
                p =>
                {
                    p.PinstressPeakBattleAccepted = p.PinstressPeakQuestOffered = p.PinstressPeakBattleOffered = p.visitedIceCore = true;
                }),
            new(3, "Plasmified Zango", "Crawl_10", 30, 12, "Blue Assistant",
                p =>
                {
                    p.BlueAssistantCorpseFound = p.BlueAssistantEnemyEncountered = true;
                    p.BlueAssistantBloodCount = 4;
                }),
            new(3, "Shrine Guardian Seth", "Shellwood_22", 112, 11, "Seth",
                p =>
                {
                    p.defeatedSeth = p.sethLeftShellwood = p.sethRevived = false;
                    p.sethConvo = 0;
                    p.encounteredSeth = true;
                },
                p => p.defeatedSeth),
            new(3, "Tormented Trobbio", "Library_13", 65, 19, "Tormented Trobbio",
                p =>
                {
                    p.defeatedTrobbio = p.trobbioCleanedUp = p.tormentedTrobbioLurking = p.encounteredTormentedTrobbio = true;
                    p.defeatedTormentedTrobbio = false;
                },
                p => p.defeatedTormentedTrobbio),
            new(3, "Watcher at the Edge", "Coral_39", 151, 11, "Coral Warrior Grey",
                p =>
                {
                    p.wokeGreyWarrior = true;
                    p.defeatedGreyWarrior = false;
                },
                p => p.defeatedGreyWarrior),
            new(3, "Palestag", "Clover_19", 21, 15, "Cloverstag White Boss",
                p =>
                {
                    p.defeatedWhiteCloverstag = false;
                    p.encounteredWhiteCloverstag = p.encounteredWhiteCloverstagMid = true;
                },
                p => p.defeatedWhiteCloverstag),
            new(3, "Clover Dancers", "Clover_10", 92, 41, "Dancer",
                p =>
                {
                    p.defeatedCloverDancers = p.cloverDancerRegrowth = false;
                    p.encounteredCloverDancers = p.summonedLakeOrbs = true;
                },
                p => p.defeatedCloverDancers),
            new(3, "Skarrsinger Karmelita", "Memory_Ant_Queen", 140, 23, "Hunter Queen Boss",
                p => p.defeatedAntQueen = p.defeatedAntQueenAfterRedMemory = false,
                p => p.defeatedAntQueen),
            new(3, "Crust King Khann", "Memory_Coral_Tower", 50.02f, 554, "Coral King",
                p =>
                {
                    p.defeatedCoralKing = p.CollectedHeartCoral = false;
                    p.encounteredCoralKing = true;
                },
                p => p.defeatedCoralKing),
            new(3, "Nyleth", "Shellwood_11b_Memory", 16, 114, "Flower Queen Boss",
                p =>
                {
                    p.defeatedFlowerQueen = p.flowerQueenHeartAppeared = false;
                    p.encounteredFlowerQueen = true;
                },
                p => p.defeatedFlowerQueen),
            new(3, "Lost Lace", "Abyss_Cocoon", 29, 10, "Lost Lace Boss",
                p => p.EncounteredLostLace = p.CompletedRedMemory = true),
            new(4, "Captain Blueblood · Raid", "Bay_01", 136, 14, "Bay Pirate Boss",
                p =>
                {
                    p.UnlockedBaySubmersible = p.completedMemory_seafarer = p.BayTownAssaultIsActive = true;
                    p.defeatedBayTownAssault = p.bayPirateBossFinalEncountered = false;
                    p.bayPirateBossDefeated_posX = 0;
                },
                p => p.defeatedBayTownAssault),
            new(4, "Dreadclaw · Depths", "Bay_Cave_11", 153, 55, "Bay Pirate Hulk Kelp Variant",
                p =>
                {
                    p.defeatedKelpPirateCrew = false;
                    p.encounteredKelpPirateCrew = true;
                },
                p => p.defeatedKelpPirateCrew),
            new(4, "Abersham the Insatiable", "Bay_Island_Pillars", 100.21f, 177, "Bay Gull Huge",
                p =>
                {
                    p.bayHugeGullChasedFromTavern = true;
                    p.defeatedBayGull = false;
                },
                p => p.defeatedBayGull),
            new(4, "Plasmidia", "Bay_Cave_10", 27.71f, 13, "Blue Angel",
                p =>
                {
                    p.defeatedBlueAngel = false;
                    p.encounteredBlueAngel = true;
                    p.LinecasterToolState = 2;
                },
                p => p.defeatedBlueAngel),
            new(4, "Plasmalax", "Bay_Island_Basement", 293.87f, 13, "Head",
                p =>
                {
                    p.BaySubmersibleDidFirstTravel = false;
                    p.blueWhale_encountered = true;
                }),
            new(4, "Captain Blueblood · Finale", "Bay_Treasure_Island", 281, 61, "Bay Pirate Boss",
                p =>
                {
                    p.defeatedBayTownAssault = p.completedMemory_seafarer = p.bayPirateBossFinalEncountered = true;
                    p.upgradedSeafarerCrest = false;
                    p.bayPirateBossDefeated_posX = 0;
                },
                p => p.bayPirateBossDefeated_posX > 0),
            new(4, "Scourer Bosun · Fort", "Bay_Fort_08", 52, 9, "Bay Pirate Hulk",
                p => p.bayFort08_battleCompleted = false,
                p => p.bayFort08_battleCompleted)
        };
    }
}
