/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

// Mission tab — added 2026-11-29 for the TJRitz fork (mission tab #127,
// mission checkboxes/delete #7). Shows every mission in the save by its
// proper display name (never just the internal code), grouped by
// playthrough and by episode/DLC, with per-row status editing, tick-to-
// delete, add-a-missing-mission, and pending-reward clearing.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Linq;
using System.Windows;
using Caliburn.Micro;
using TJ.Borderlands.SaveFormats.WillowTwo.Models;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(MissionViewModel))]
    internal class MissionViewModel : PropertyChangedBase
    {
        // Status words shown in the UI, lowercase to match Terry's style.
        // They map 1:1 to MissionStatus (NotStarted 0, Active 1,
        // RequiredObjectivesComplete 2, ReadyToTurnIn 3, Complete 4,
        // Failed 5).
        internal static readonly string[] StatusNames = new[]
        {
            "not started",
            "active",
            "objectives done",
            "ready to turn in",
            "complete",
            "failed",
        };

        internal static readonly string[] NewMissionStatusOptions = new[]
        {
            "not started",
            "active",
        };

        internal static string StatusToName(MissionStatus status)
        {
            switch (status)
            {
                case MissionStatus.NotStarted:
                    return "not started";
                case MissionStatus.Active:
                    return "active";
                case MissionStatus.RequiredObjectivesComplete:
                    return "objectives done";
                case MissionStatus.ReadyToTurnIn:
                    return "ready to turn in";
                case MissionStatus.Complete:
                    return "complete";
                case MissionStatus.Failed:
                    return "failed";
                default:
                    return "not started";
            }
        }

        internal static MissionStatus StatusFromName(string name)
        {
            switch (name)
            {
                case "active":
                    return MissionStatus.Active;
                case "objectives done":
                    return MissionStatus.RequiredObjectivesComplete;
                case "ready to turn in":
                    return MissionStatus.ReadyToTurnIn;
                case "complete":
                    return MissionStatus.Complete;
                case "failed":
                    return MissionStatus.Failed;
                default:
                    return MissionStatus.NotStarted;
            }
        }

        // One entry from Missions.json: the proper display name, the
        // mission number (for sorting), and the DLC flags the game stores
        // per mission (needed when adding a mission the save lacks).
        internal sealed class MissionInfo
        {
            public MissionInfo(string name, int number, bool isFromDLC, int dlcPackageId)
            {
                this.Name = name;
                this.Number = number;
                this.IsFromDLC = isFromDLC;
                this.DLCPackageId = dlcPackageId;
            }

            public string Name { get; private set; }
            public int Number { get; private set; }
            public bool IsFromDLC { get; private set; }
            public int DLCPackageId { get; private set; }
        }

        // The full mission list, built into the tab: Missions.json is a
        // dump file, not an embedded resource, and SaveEdit has no JSON
        // library, so the code -> display-name lookup lives here. All 287
        // entries, generated from Missions.json; the is-from-DLC / package
        // flags are the values observed in Terry's saves (225 codes, zero
        // conflicts) with a prefix-family fallback for the 62 codes no
        // save in the set contains.
        private static readonly Dictionary<string, MissionInfo> _Missions =
            new Dictionary<string, MissionInfo>(StringComparer.OrdinalIgnoreCase)
        {
            { "GD_Episode01.M_Ep1_Champion", new MissionInfo("My First Gun", 0, false, 0) },
            { "GD_Episode02.M_Ep2_Henchman", new MissionInfo("Blindsided", 1, false, 0) },
            { "GD_Episode02.M_Ep2a_MoreGuns", new MissionInfo("Cleaning up the Berg", 2, false, 0) },
            { "GD_Episode02.M_Ep2c_Henchman", new MissionInfo("Best Minion Ever", 3, false, 0) },
            { "GD_Episode03.M_Ep3_CatchARide", new MissionInfo("The Road to Sanctuary", 4, false, 0) },
            { "GD_Episode04.M_Ep4_WelcomeToSanctuary", new MissionInfo("Plan B", 5, false, 0) },
            { "GD_Episode05.M_Ep5_ThePhoenix", new MissionInfo("Hunting the Firehawk", 6, false, 0) },
            { "GD_Episode06.M_Ep6_RescueRoland", new MissionInfo("A Dam Fine Rescue", 7, false, 0) },
            { "GD_Episode07.M_Ep7_ATrainToCatch", new MissionInfo("A Train to Catch", 8, false, 0) },
            { "GD_Episode08.M_Ep8_SanctuaryTakesOff", new MissionInfo("Rising Action", 9, false, 0) },
            { "GD_Episode09.M_Ep9_GetBackToSanctuary", new MissionInfo("Bright Lights, Flying City", 10, false, 0) },
            { "GD_Episode10.M_Ep10_BirdISTheWord", new MissionInfo("Wildlife Preservation", 11, false, 0) },
            { "GD_Episode11.M_Ep11_LikeATonOf", new MissionInfo("The Once and Future Slab", 12, false, 0) },
            { "GD_Episode12.M_Ep12_BecomingJack", new MissionInfo("The Man Who Would Be Jack", 13, false, 0) },
            { "GD_Episode13.M_Ep13_KillAngel", new MissionInfo("Where Angels Fear to Tread", 14, false, 0) },
            { "GD_Episode14.M_Ep14_SearchingTheWreckage", new MissionInfo("Where Angels Fear to Tread (Part 2)", 15, false, 0) },
            { "GD_Episode16.M_Ep16_LockAndLoad", new MissionInfo("Toil and Trouble", 16, false, 0) },
            { "GD_Episode15.M_Ep15_CharacterAssassination", new MissionInfo("Data Mining", 17, false, 0) },
            { "GD_Episode17.M_Ep17_KillJack", new MissionInfo("The Talon of God", 18, false, 0) },
            { "GD_Z1_ThisTown.M_ThisTown", new MissionInfo("This Town Ain't Big Enough", 19, false, 0) },
            { "GD_Z1_BadHairDay.M_BadHairDay", new MissionInfo("Bad Hair Day", 20, false, 0) },
            { "GD_Episode02.M_Ep2b_Henchman", new MissionInfo("Shielded Favors", 21, false, 0) },
            { "GD_Z1_Symbiosis.M_Symbiosis", new MissionInfo("Symbiosis", 22, false, 0) },
            { "GD_Z1_HandsomeJackHere.M_HandsomeJackHere", new MissionInfo("Handsome Jack Here!", 23, false, 0) },
            { "GD_Z1_Assasinate.M_AssasinateTheAssassins", new MissionInfo("Assassinate the Assassins", 24, false, 0) },
            { "GD_Z1_NameGame.M_NameGame", new MissionInfo("The Name Game", 25, false, 0) },
            { "GD_Z1_RockPaperGenocide.M_RockPaperGenocide_Fire", new MissionInfo("Rock, Paper, Genocide: Fire Weapons!", 26, false, 0) },
            { "GD_Z1_RockPaperGenocide.M_RockPaperGenocide_Shock", new MissionInfo("Rock, Paper, Genocide: Shock Weapons!", 27, false, 0) },
            { "GD_Z1_RockPaperGenocide.M_RockPaperGenocide_Corrosive", new MissionInfo("Rock, Paper, Genocide: Corrosive Weapons!", 28, false, 0) },
            { "GD_Z1_RockPaperGenocide.M_RockPaperGenocide_Amp", new MissionInfo("Rock, Paper, Genocide: Slag Weapons!", 29, false, 0) },
            { "GD_Z1_ClapTrapStash.M_ClapTrapStash", new MissionInfo("Claptrap's Secret Stash", 30, false, 0) },
            { "GD_Z1_Surgery.M_PerformSurgery", new MissionInfo("Do No Harm", 31, false, 0) },
            { "GD_Z3_MedicalMystery.M_MedicalMystery", new MissionInfo("Medical Mystery", 32, false, 0) },
            { "GD_Z3_MedicalMystery2.M_MedicalMystery2", new MissionInfo("Medical Mystery: X-Com-municate", 33, false, 0) },
            { "GD_Z1_NoVacancy.BalanceDefs.M_NoVacancy", new MissionInfo("No Vacancy", 34, false, 0) },
            { "gd_z3_neitherrainsleet.M_NeitherRainSleetSkags", new MissionInfo("Neither Rain nor Sleet nor Skags", 35, false, 0) },
            { "GD_Z1_ChildrenOfPhoenix.M_EternalFlame", new MissionInfo("Cult Following: Eternal Flame", 36, false, 0) },
            { "GD_Z1_ChildrenOfPhoenix.M_FalseIdols", new MissionInfo("Cult Following: False Idols", 37, false, 0) },
            { "GD_Z1_ChildrenOfPhoenix.M_LightingTheMatch", new MissionInfo("Cult Following: Lighting the Match", 38, false, 0) },
            { "GD_Z1_ChildrenOfPhoenix.M_TheEnkindling", new MissionInfo("Cult Following: The Enkindling", 39, false, 0) },
            { "GD_Z1_InMemoriam.M_InMemoriam", new MissionInfo("In Memoriam", 40, false, 0) },
            { "GD_Z3_PositiveSelfImage.M_PositiveSelfImage", new MissionInfo("Positive Self Image", 41, false, 0) },
            { "gd_z3_toocloseformissiles.M_TooCloseForMissiles", new MissionInfo("Too Close For Missiles", 42, false, 0) },
            { "GD_Z1_CordiallyInvited.M_CordiallyInvited", new MissionInfo("You Are Cordially Invited: Party Prep", 43, false, 0) },
            { "GD_Z1_CordiallyInvited.M_CordiallyInvited02", new MissionInfo("You Are Cordially Invited: RSVP", 44, false, 0) },
            { "GD_Z1_CordiallyInvited.M_CordiallyInvited03", new MissionInfo("You Are Cordially Invited: Tea Party", 45, false, 0) },
            { "GD_Z1_MightyMorphin.M_MightyMorphin", new MissionInfo("Mighty Morphin'", 46, false, 0) },
            { "GD_Z1_MineAllMine.M_MineAllMine", new MissionInfo("Mine, All Mine", 47, false, 0) },
            { "GD_Z1_TrainRobbery.M_TrainRobbery", new MissionInfo("The Pretty Good Train Robbery", 48, false, 0) },
            { "gd_z1_nohardfeelings.M_NoHardFeelings", new MissionInfo("No Hard Feelings", 49, false, 0) },
            { "GD_Z3_OutOfBody.M_OutOfBody", new MissionInfo("Out of Body Experience", 50, false, 0) },
            { "GD_Z2_SplinterGroup.M_SplinterGroup", new MissionInfo("Splinter Group", 51, false, 0) },
            { "GD_Z3_GoodBadMordecai.M_GoodBadMordecai", new MissionInfo("The Good, the Bad, and the Mordecai", 52, false, 0) },
            { "GD_Z1_IceManCometh.M_IceManCometh", new MissionInfo("The Ice Man Cometh", 53, false, 0) },
            { "GD_Z2_ArmsDealer.M_ArmsDealer", new MissionInfo("Arms Dealing", 54, false, 0) },
            { "GD_Z1_BanditSlaughter.M_BanditSlaughter1", new MissionInfo("Bandit Slaughter: Round 1", 55, false, 0) },
            { "GD_Z1_BanditSlaughter.M_BanditSlaughter2", new MissionInfo("Bandit Slaughter: Round 2", 56, false, 0) },
            { "GD_Z1_BanditSlaughter.M_BanditSlaughter3", new MissionInfo("Bandit Slaughter: Round 3", 57, false, 0) },
            { "GD_Z1_BanditSlaughter.M_BanditSlaughter4", new MissionInfo("Bandit Slaughter: Round 4", 58, false, 0) },
            { "GD_Z1_BanditSlaughter.M_BanditSlaughter5", new MissionInfo("Bandit Slaughter: Round 5", 59, false, 0) },
            { "GD_Z3_ColdShoulder.M_ColdShoulder", new MissionInfo("The Cold Shoulder", 60, false, 0) },
            { "GD_Z2_MeetWithEllie.M_MeetWithEllie", new MissionInfo("Clan War: Starting the War", 61, false, 0) },
            { "GD_Z2_RiggedRace.M_RiggedRace", new MissionInfo("Clan War: First Place", 62, false, 0) },
            { "GD_Z2_LuckysDirtyMoney.M_FamFeudDeadDrop", new MissionInfo("Clan War: Reach the Dead Drop", 63, false, 0) },
            { "GD_Z2_LuckysDirtyMoney.M_LuckysDirtyMoney", new MissionInfo("Clan War: End of the Rainbow", 64, false, 0) },
            { "GD_Z2_TrailerTrashin.M_TrailerTrashin", new MissionInfo("Clan War: Trailer Trashing", 65, false, 0) },
            { "GD_Z2_WakeyWakey.M_WakeyWakey", new MissionInfo("Clan War: Wakey Wakey", 66, false, 0) },
            { "GD_Z2_DuelingBanjos.M_DuelingBanjos", new MissionInfo("Clan War: Zafords vs. Hodunks", 67, false, 0) },
            { "GD_Z3_HiddenJournals.M_HiddenJournals", new MissionInfo("Hidden Journals", 68, false, 0) },
            { "GD_Z1_HiddenJournalsFurniture.M_HiddenJournalsFurniture", new MissionInfo("Torture Chairs", 69, false, 0) },
            { "gd_z1_minecartmischief.M_MinecartMischief", new MissionInfo("Minecart Mischief", 70, false, 0) },
            { "GD_Z2_TaggartBiography.M_TaggartBiography", new MissionInfo("Stalker of Stalkers", 71, false, 0) },
            { "GD_Z2_MothersDayGift.BalanceDefs.M_MothersDayGift", new MissionInfo("Best Mother's Day Ever", 72, false, 0) },
            { "gd_z2_notetoself.M_NoteToSelf", new MissionInfo("Note for Self-Person", 73, false, 0) },
            { "GD_Z1_PerfectlyPeaceful.M_PerfectlyPeaceful", new MissionInfo("Perfectly Peaceful", 74, false, 0) },
            { "GD_Z2_SafeAndSound.M_SafeAndSound", new MissionInfo("Safe and Sound", 75, false, 0) },
            { "GD_Z2_SlapHappy.M_SlapHappy", new MissionInfo("Slap-Happy", 76, false, 0) },
            { "GD_Z3_SwallowedWhole.M_SwallowedWhole", new MissionInfo("Swallowed Whole", 77, false, 0) },
            { "GD_Z1_WontGetFooled.M_WontGetFooled", new MissionInfo("Won't Get Fooled Again", 78, false, 0) },
            { "GD_Z2_ClaptrapBirthdayBash.M_ClaptrapBirthdayBash", new MissionInfo("Claptrap's Birthday Bash!", 79, false, 0) },
            { "GD_Z2_CreatureSlaughter.M_CreatureSlaughter_1", new MissionInfo("Creature Slaughter: Round 1", 80, false, 0) },
            { "GD_Z2_CreatureSlaughter.M_CreatureSlaughter_2", new MissionInfo("Creature Slaughter: Round 2", 81, false, 0) },
            { "GD_Z2_CreatureSlaughter.M_CreatureSlaughter_3", new MissionInfo("Creature Slaughter: Round 3", 82, false, 0) },
            { "GD_Z2_CreatureSlaughter.M_CreatureSlaughter_4", new MissionInfo("Creature Slaughter: Round 4", 83, false, 0) },
            { "GD_Z2_CreatureSlaughter.M_CreatureSlaughter_5", new MissionInfo("Creature Slaughter: Round 5", 84, false, 0) },
            { "GD_Z2_DoctorsOrders.M_DoctorsOrders", new MissionInfo("Doctor's Orders", 85, false, 0) },
            { "GD_Z2_Overlooked.M_Overlooked", new MissionInfo("The Overlooked: Medicine Man", 86, false, 0) },
            { "GD_Z2_Overlooked2.M_Overlooked2", new MissionInfo("The Overlooked: Shields Up", 87, false, 0) },
            { "GD_Z2_Overlooked3.M_Overlooked3", new MissionInfo("The Overlooked: This Is Only a Test", 88, false, 0) },
            { "GD_Z2_FreeWilly.M_FreeWilly", new MissionInfo("Animal Rights", 89, false, 0) },
            { "GD_Z2_PoeticLicense.M_PoeticLicense", new MissionInfo("Poetic License", 90, false, 0) },
            { "GD_Z2_Rakkaholics.M_Rakkaholics", new MissionInfo("Rakkaholics Anonymous", 91, false, 0) },
            { "GD_Z1_ShootMeInTheFace.M_ShootMeInTheFace", new MissionInfo("Shoot This Guy in the Face", 92, false, 0) },
            { "GD_Z3_Bane.M_Bane", new MissionInfo("The Bane", 93, false, 0) },
            { "GD_Z2_BlowTheBridge.M_BlowTheBridge", new MissionInfo("3:10 to Kaboom", 94, false, 0) },
            { "GD_Z2_TheBankJob.M_TheBankJob", new MissionInfo("Breaking the Bank", 95, false, 0) },
            { "GD_Z2_KillTheSheriff.M_KillTheSheriff", new MissionInfo("Showdown", 96, false, 0) },
            { "GD_Z2_RockosModernStrife.M_RockosModernStrife", new MissionInfo("Rocko's Modern Strife", 97, false, 0) },
            { "GD_Z2_DefendSlabTower.M_DefendSlabTower", new MissionInfo("Defend Slab Tower", 98, false, 0) },
            { "GD_Z2_HellHathNo.M_FloodingHyperionCity", new MissionInfo("Hell Hath No Fury", 99, false, 0) },
            { "GD_Z2_HomeMovies.M_HomeMovies", new MissionInfo("Home Movies", 100, false, 0) },
            { "GD_Z3_HyperionContract873.M_HyperionContract873", new MissionInfo("Hyperion Contract #873", 101, false, 0) },
            { "GD_Z2_HyperionStatue.M_MonumentsVandalism", new MissionInfo("Statuesque", 102, false, 0) },
            { "GD_Z2_Skagzilla2.M_Skagzilla2_Pup", new MissionInfo("Animal Rescue: Medicine", 103, false, 0) },
            { "GD_Z2_Skagzilla2.M_Skagzilla2_Adult", new MissionInfo("Animal Rescue: Food", 104, false, 0) },
            { "GD_Z2_Skagzilla2.M_Skagzilla2_Den", new MissionInfo("Animal Rescue: Shelter", 105, false, 0) },
            { "GD_Z2_WrittenByVictor.M_WrittenByVictor", new MissionInfo("Written by the Victor", 106, false, 0) },
            { "GD_Z1_BearerBadNews.M_BearerBadNews", new MissionInfo("Bearer of Bad News", 107, false, 0) },
            { "GD_Z1_BFFs.M_BFFs", new MissionInfo("BFFs", 108, false, 0) },
            { "GD_Z2_DemonHunter.M_DemonHunter", new MissionInfo("Demon Hunter", 109, false, 0) },
            { "GD_Z2_ARealBoy.M_ARealBoy_Clothes", new MissionInfo("A Real Boy: Clothes Make the Man", 110, false, 0) },
            { "GD_Z2_ARealBoy.M_ARealBoy_ArmLeg", new MissionInfo("A Real Boy: Face Time", 111, false, 0) },
            { "GD_Z2_ARealBoy.M_ARealBoy_Human", new MissionInfo("A Real Boy: Human", 112, false, 0) },
            { "GD_Z3_CaptureTheFlags.M_CaptureTheFlags", new MissionInfo("Capture the Flags", 113, false, 0) },
            { "GD_Z3_ChosenOne.M_ChosenOne", new MissionInfo("The Chosen One", 114, false, 0) },
            { "GD_Z3_CustomerService.M_CustomerService", new MissionInfo("Customer Service", 115, false, 0) },
            { "GD_Z3_GrandmotherHouse.M_GrandmotherHouse", new MissionInfo("To Grandmother's House We Go", 116, false, 0) },
            { "GD_Z3_GreatEscape.M_GreatEscape", new MissionInfo("The Great Escape", 117, false, 0) },
            { "GD_Z3_KillYourself.M_KillYourself", new MissionInfo("Kill Yourself", 118, false, 0) },
            { "GD_Z3_LostTreasure.M_LostTreasure", new MissionInfo("The Lost Treasure", 119, false, 0) },
            { "GD_Z3_MonsterMash1.M_MonsterMash1", new MissionInfo("Monster Mash (Part 1)", 120, false, 0) },
            { "GD_Z3_MonsterMash2.M_MonsterMash2", new MissionInfo("Monster Mash (Part 2)", 121, false, 0) },
            { "GD_Z3_MonsterMash3.M_MonsterMash3", new MissionInfo("Monster Mash (Part 3)", 122, false, 0) },
            { "GD_Z3_RobotSlaughter.M_RobotSlaughter_1", new MissionInfo("Hyperion Slaughter: Round 1", 123, false, 0) },
            { "GD_Z3_RobotSlaughter.M_RobotSlaughter_2", new MissionInfo("Hyperion Slaughter: Round 2", 124, false, 0) },
            { "GD_Z3_RobotSlaughter.M_RobotSlaughter_3", new MissionInfo("Hyperion Slaughter: Round 3", 125, false, 0) },
            { "GD_Z3_RobotSlaughter.M_RobotSlaughter_4", new MissionInfo("Hyperion Slaughter: Round 4", 126, false, 0) },
            { "GD_Z3_RobotSlaughter.M_RobotSlaughter_5", new MissionInfo("Hyperion Slaughter: Round 5", 127, false, 0) },
            { "GD_Z3_HungryLikeSkag.M_HungryLikeSkag", new MissionInfo("Hungry Like the Skag", 128, false, 0) },
            { "GD_Z3_ThisJustIn.M_ThisJustIn", new MissionInfo("This Just In", 129, false, 0) },
            { "GD_Z3_UncleTeddy.M_UncleTeddy", new MissionInfo("Uncle Teddy", 130, false, 0) },
            { "GD_Z3_YouDontKnowJack.M_YouDontKnowJack", new MissionInfo("Get to Know Jack", 131, false, 0) },
            { "GD_Z2_ThresherRaid.M_ThresherRaid", new MissionInfo("You. Will. Die. (Seriously.)", 132, false, 0) },
            { "GD_Orchid_Plot.M_Orchid_PlotMission01", new MissionInfo("A Warm Welcome", 200, true, 1) },
            { "GD_Orchid_Plot_Mission02.M_Orchid_PlotMission02", new MissionInfo("My Life For A Sandskiff", 201, true, 1) },
            { "GD_Orchid_Plot_Mission03.M_Orchid_PlotMission03", new MissionInfo("A Study in Scarlett", 202, true, 1) },
            { "GD_Orchid_Plot_Mission04.M_Orchid_PlotMission04", new MissionInfo("Two Easy Pieces", 203, true, 1) },
            { "GD_Orchid_Plot_Mission05.M_Orchid_PlotMission05", new MissionInfo("The Hermit", 204, true, 1) },
            { "GD_Orchid_Plot_Mission06.M_Orchid_PlotMission06", new MissionInfo("Crazy About You", 205, true, 1) },
            { "GD_Orchid_Plot_Mission07.M_Orchid_PlotMission07", new MissionInfo("Whoops", 206, true, 1) },
            { "GD_Orchid_Plot_Mission08.M_Orchid_PlotMission08", new MissionInfo("Let There Be Light", 207, true, 1) },
            { "GD_Orchid_Plot_Mission09.M_Orchid_PlotMission09", new MissionInfo("X Marks The Spot", 208, true, 1) },
            { "GD_Orchid_SM_FireWater.M_Orchid_FireWater", new MissionInfo("Fire Water", 209, true, 1) },
            { "GD_Orchid_SM_Message.M_Orchid_MessageInABottle1", new MissionInfo("Message in a Bottle", 210, true, 1) },
            { "GD_Orchid_SM_Message.M_Orchid_MessageInABottle2", new MissionInfo("Message in a Bottle", 211, true, 1) },
            { "GD_Orchid_SM_Message.M_Orchid_MessageInABottle3", new MissionInfo("Message in a Bottle", 212, true, 1) },
            { "GD_Orchid_SM_Message.M_Orchid_MessageInABottle4", new MissionInfo("Message in a Bottle", 213, true, 1) },
            { "GD_Orchid_SM_Message.M_Orchid_MessageInABottle6", new MissionInfo("Message In A Bottle", 214, true, 1) },
            { "GD_Orchid_SM_BuryPast.M_Orchid_BuryingThePast", new MissionInfo("Burying the Past", 215, true, 1) },
            { "GD_Orchid_SM_JockoLegUp.M_Orchid_JockoLegUp", new MissionInfo("Giving Jocko A Leg Up", 216, true, 1) },
            { "GD_Orchid_SM_MansBestFriend.M_Orchid_MansBestFriend", new MissionInfo("Man's Best Friend", 217, true, 1) },
            { "GD_Orchid_SM_Wingman.M_Orchid_Wingman", new MissionInfo("Wingman", 218, true, 1) },
            { "GD_Orchid_SM_Declaration.M_Orchid_DeclarationAgainstIndependents", new MissionInfo("Declaration Against Independents", 219, true, 1) },
            { "GD_Orchid_SM_Grendel.M_Orchid_Grendel", new MissionInfo("Grendel", 220, true, 1) },
            { "GD_Orchid_SM_Scurvy.M_Orchid_ScurvyDogs", new MissionInfo("Ye Scurvy Dogs", 221, true, 1) },
            { "GD_Orchid_SM_Smells.M_Orchid_SmellsLikeVictory", new MissionInfo("Smells Like Victory", 222, true, 1) },
            { "GD_Orchid_SM_Deserters.M_Orchid_Deserters", new MissionInfo("Just Desserts for Desert Deserters", 223, true, 1) },
            { "GD_Orchid_SM_Tetanus.M_Orchid_CatchRideTetanus", new MissionInfo("Catch-A-Ride, and Also Tetanus", 224, true, 1) },
            { "GD_Orchid_SM_KnowIt.M_Orchid_KnowItWhenSeeIt", new MissionInfo("I Know It When I See It", 225, true, 1) },
            { "GD_Orchid_SM_FloppyCopy.M_Orchid_DontCopyThatFloppy", new MissionInfo("Don't Copy That Floppy", 226, true, 1) },
            { "GD_Orchid_SM_Freedom.M_Orchid_FreedomOfSpeech", new MissionInfo("Freedom of Speech", 227, true, 1) },
            { "GD_Orchid_SM_Race.M_Orchid_Race", new MissionInfo("Faster Than the Speed of Love", 228, true, 1) },
            { "GD_Orchid_Raid.M_Orchid_Raid1", new MissionInfo("Hyperius the Invincible", 229, true, 1) },
            { "GD_Orchid_Raid.M_Orchid_Raid3", new MissionInfo("Master Gee the Invincible", 230, true, 1) },
            { "GD_Orchid_SM_EndGameClone.M_Orchid_EndGame", new MissionInfo("Treasure of the Sands", 231, true, 1) },
            { "GD_IrisEpisode01.M_IrisEp1_HighwayToHell", new MissionInfo("Highway To Hell", 300, true, 3) },
            { "GD_IrisEpisode01.M_IrisEp1_WTTJ", new MissionInfo("Welcome To The Jungle", 301, true, 3) },
            { "GD_IrisEpisode02.M_IrisEp2_CultOfPersonality", new MissionInfo("Battle: Appetite for Destruction", 302, true, 3) },
            { "GD_IrisEpisode02.M_IrisEp2_FindBattle", new MissionInfo("Burn, Baby, Burn", 303, true, 3) },
            { "GD_IrisEpisode03_Battle.M_IrisEp3Battle_BarFight", new MissionInfo("Battle: Bar Room Blitz", 304, true, 3) },
            { "GD_IrisEpisode03.M_IrisEp3_ChopSuey", new MissionInfo("Chop Suey", 305, true, 3) },
            { "GD_IrisEpisode04.M_IrisEp4_AMontage", new MissionInfo("A Montage", 306, true, 3) },
            { "GD_IrisEpisode04.M_IrisEp4_TrainningWithTina", new MissionInfo("Eat Cookies and Crap Thunder", 307, true, 3) },
            { "GD_IrisEpisode04_Battle.M_IrisEp4Battle_Race", new MissionInfo("Battle: The Death Race", 308, true, 3) },
            { "GD_IrisEpisode04.M_IrisEp4_CherryBomb", new MissionInfo("Get Your Motor Running", 309, true, 3) },
            { "GD_IrisEpisode05.M_IrisEp5_CageMatch", new MissionInfo("Breaking and Entering", 310, true, 3) },
            { "GD_IrisEpisode05.M_HeavensDoor", new MissionInfo("Knockin' on Heaven's Door", 311, true, 3) },
            { "GD_IrisEpisode05_Battle.M_IrisEp5Battle_FlyboyGyro", new MissionInfo("Battle: Twelve O' Clock High", 312, true, 3) },
            { "GD_IrisEpisode05.M_IrisEp5_KickStartMyHeart", new MissionInfo("Kickstart My Heart", 313, true, 3) },
            { "GD_IrisEpisode06.M_IrisEp6_LongWayToTheTop", new MissionInfo("Long Way To The Top", 314, true, 3) },
            { "GD_IrisDL2_ProductRecall.M_IrisDL2_ProductRecall", new MissionInfo("Totally Recall", 315, true, 3) },
            { "GD_IrisEpisode03_Battle.M_IrisEp3Battle_BarFight2", new MissionInfo("Tier 2 Battle: Bar Room Blitz", 316, true, 3) },
            { "GD_IrisEpisode03_Battle.M_IrisEp3Battle_BarFight3", new MissionInfo("Tier 3 Battle: Bar Room Blitz", 317, true, 3) },
            { "GD_IrisEpisode03_Battle.M_IrisEp3Battle_BarFightR3", new MissionInfo("Tier 3 Rematch: Bar Room Blitz", 318, true, 3) },
            { "GD_IrisDL2_DontTalkAbtMama.M_IrisDL2_DontTalkAbtMama", new MissionInfo("Mother-Lover", 319, true, 3) },
            { "GD_IrisDL2_PumpkinHead.M_IrisDL2_PumpkinHead", new MissionInfo("Number One Fan", 320, true, 3) },
            { "GD_IrisHUB_WalkTheDog.M_IrisHUB_WalkTheDog", new MissionInfo("Walking the Dog", 321, true, 3) },
            { "GD_IrisHUB_MatterOfTaste.M_IrisHUB_MatterOfTaste", new MissionInfo("Matter Of Taste", 322, true, 3) },
            { "GD_IrisHUB_MonsterHunter.M_IrisHUB_MonsterHunter", new MissionInfo("Monster Hunter", 323, true, 3) },
            { "GD_IrisHUB_Wanted.M_IrisHUB_Wanted", new MissionInfo("Everybody Wants to be Wanted", 324, true, 3) },
            { "GD_IrisHUB_SmackTalk.M_IrisHUB_SmackTalk", new MissionInfo("Interview with a Vault Hunter", 325, true, 3) },
            { "GD_IrisEpisode04_Battle.M_IrisEp4Battle_Race2", new MissionInfo("Tier 2 Battle: The Death Race", 326, true, 3) },
            { "GD_IrisEpisode04_Battle.M_IrisEp4Battle_Race4", new MissionInfo("Tier 3 Battle: The Death Race", 327, true, 3) },
            { "GD_IrisEpisode04_Battle.M_IrisEp4Battle_RaceR4", new MissionInfo("Tier 3 Rematch: The Death Race", 328, true, 3) },
            { "GD_IrisHUB_GasGuzzlers.M_IrisHUB_GasGuzzlers", new MissionInfo("Gas Guzzlers", 329, true, 3) },
            { "GD_IrisDL3_PSYouSuck.M_IrisDL3_PSYouSuck", new MissionInfo("Say That To My Face", 330, true, 3) },
            { "GD_IrisDL3_MySkag.M_IrisDL3_MySkag", new MissionInfo("My Husband the Skag", 331, true, 3) },
            { "GD_IrisEpisode05_Battle.M_IrisEp5Battle_FlyboyGyro2", new MissionInfo("Tier 2 Battle: Twelve O' Clock High", 332, true, 3) },
            { "GD_IrisEpisode05_Battle.M_IrisEp5Battle_FlyboyGyro3", new MissionInfo("Tier 3 Battle: Twelve O' Clock High", 333, true, 3) },
            { "GD_IrisEpisode05_Battle.M_IrisEp5Battle_FlyboyGyroR3", new MissionInfo("Tier 3 Rematch: Twelve O' Clock High", 334, true, 3) },
            { "GD_IrisDL3_CommAppeal.M_IrisDL3_CommAppeal", new MissionInfo("Commercial Appeal", 335, true, 3) },
            { "GD_IrisEpisode02_Battle.M_IrisEp2Battle_CoP2", new MissionInfo("Tier 2 Battle: Appetite for Destruction", 336, true, 3) },
            { "GD_IrisEpisode02_Battle.M_IrisEp2Battle_CoP3", new MissionInfo("Tier 3 Battle: Appetite for Destruction", 337, true, 3) },
            { "GD_IrisEpisode02_Battle.M_IrisEp2Battle_CoPR3", new MissionInfo("Tier 3 Rematch: Appetite for Destruction", 338, true, 3) },
            { "GD_IrisRaidBoss.M_Iris_RaidPete", new MissionInfo("Pete the Invincible", 339, true, 3) },
            { "GD_Sage_Ep1.M_Sage_Mission01", new MissionInfo("Savage Lands", 400, true, 4) },
            { "GD_Sage_Ep3.M_Sage_Mission03", new MissionInfo("Professor Nakayama, I Presume?", 401, true, 4) },
            { "GD_Sage_Ep4.M_Sage_Mission04", new MissionInfo("A-Hunting We Will Go", 402, true, 4) },
            { "GD_Sage_Ep5.M_Sage_Mission05", new MissionInfo("The Fall of Nakayama", 403, true, 4) },
            { "GD_Sage_SM_AcquiredTaste.M_Sage_AcquiredTaste", new MissionInfo("An Acquired Taste", 404, true, 4) },
            { "GD_Sage_SM_BorokCage.M_Sage_BorokCage", new MissionInfo("Still Just a Borok in a Cage", 405, true, 4) },
            { "GD_Sage_SM_EggOnFace.M_Sage_EggOnFace", new MissionInfo("Egg on Your Face", 406, true, 4) },
            { "GD_Sage_SM_RareSpawns.M_Sage_RareSpawns", new MissionInfo("I Like My Monsters Rare", 407, true, 4) },
            { "GD_Sage_SM_DahliaMurder.M_Sage_DahliaMurder", new MissionInfo("The Rakk Dahlia Murder", 408, true, 4) },
            { "GD_Sage_SM_Urine.M_Sage_Urine", new MissionInfo("Urine, You're Out", 409, true, 4) },
            { "GD_Sage_SM_FollowGlow.M_Sage_FollowGlow", new MissionInfo("Follow The Glow", 410, true, 4) },
            { "GD_Sage_SM_Nakarama.M_Sage_Nakayamarama", new MissionInfo("Nakayama-rama", 411, true, 4) },
            { "GD_Sage_SM_OldPukey.M_Sage_OldPukey", new MissionInfo("Ol' Pukey", 412, true, 4) },
            { "GD_Sage_SM_PallingAround.M_Sage_PallingAround", new MissionInfo("Palling Around", 413, true, 4) },
            { "GD_Sage_SM_BigFeet.M_Sage_BigFeet", new MissionInfo("Big Feet", 414, true, 4) },
            { "GD_Sage_SM_NowYouSeeIt.M_Sage_NowYouSeeIt", new MissionInfo("Now You See It", 415, true, 4) },
            { "GD_Sage_Raid.M_Sage_Raid", new MissionInfo("Voracidous the Invincible", 416, true, 4) },
            { "GD_FlaxMissions.M_BloodHarvest", new MissionInfo("The Bloody Harvest", 500, true, 5) },
            { "GD_FlaxMissions.M_TrickOrTreat", new MissionInfo("Trick or Treat", 501, true, 5) },
            { "GD_Aster_Plot_Mission01.M_Aster_PlotMission01", new MissionInfo("A Role-Playing Game", 600, true, 9) },
            { "GD_Aster_Plot_Mission02.M_Aster_PlotMission02", new MissionInfo("Denial, Anger, Initiative", 601, true, 9) },
            { "GD_Aster_Plot_Mission03.M_Aster_PlotMission03", new MissionInfo("Dwarven Allies", 602, true, 9) },
            { "GD_Aster_Plot_Mission04.M_Aster_PlotMission04", new MissionInfo("A Game of Games", 603, true, 9) },
            { "GD_Aster_CriticalFail.M_CriticalFail", new MissionInfo("Critical Fail", 604, true, 9) },
            { "GD_Aster_DemonicSouls.M_DemonicSouls", new MissionInfo("Lost Souls", 605, true, 9) },
            { "GD_Aster_EllieDress.M_EllieDress", new MissionInfo("Ell in Shining Armor", 606, true, 9) },
            { "GD_Aster_FakeGeekGuy.M_FakeGeekGuy", new MissionInfo("Fake Geek Guy", 607, true, 9) },
            { "GD_Aster_MMORPGFPS.M_MMORPGFPS", new MissionInfo("MMORPGFPS", 608, true, 9) },
            { "GD_Aster_RollInsight.M_RollInsight", new MissionInfo("Roll Insight", 609, true, 9) },
            { "GD_Aster_TreeHugger.M_TreeHugger", new MissionInfo("Tree Hugger", 610, true, 9) },
            { "GD_Aster_Post-Crumpocalyptic.M_Post-Crumpocalyptic", new MissionInfo("Post-Crumpocalyptic", 611, true, 9) },
            { "GD_Aster_ClapTrapBeard.M_ClapTrapBeard", new MissionInfo("The Beard Makes The Man", 612, true, 9) },
            { "GD_Aster_ClaptrapWand.M_WandMakesTheMan", new MissionInfo("My Kingdom for a Wand", 613, true, 9) },
            { "GD_Aster_ClaptrapApprentice.M_ClaptrapApprentice", new MissionInfo("The Claptrap's Apprentice", 614, true, 9) },
            { "GD_Aster_SwordInStone.M_SwordInStoner", new MissionInfo("The Sword in The Stoner", 615, true, 9) },
            { "GD_Aster_AmuletDoNothing.M_AmuletDoNothing", new MissionInfo("The Amulet", 616, true, 9) },
            { "GD_Aster_DeadBrother.M_MyDeadBrother", new MissionInfo("My Dead Brother", 617, true, 9) },
            { "GD_Aster_LootNinja.M_LootNinja", new MissionInfo("Loot Ninja", 618, true, 9) },
            { "GD_Aster_WinterIsComing.M_WinterIsComing", new MissionInfo("Winter is a Bloody Business", 619, true, 9) },
            { "GD_Aster_PetButtStallion.M_PettButtStallion", new MissionInfo("Pet Butt Stallion", 620, true, 9) },
            { "GD_Aster_FeedButtStallion.M_FeedButtStallion", new MissionInfo("Feed Butt Stallion", 621, true, 9) },
            { "GD_Aster_RaidBoss.M_Aster_RaidBoss", new MissionInfo("Raiders of the Last Boss", 622, true, 9) },
            { "GD_Aster_TempleSlaughter.M_TempleSlaughterIntro", new MissionInfo("Find Murderlin's Temple", 623, true, 9) },
            { "GD_Aster_TempleSlaughter.M_TempleSlaughter1", new MissionInfo("Magic Slaughter: Round 1", 624, true, 9) },
            { "GD_Aster_TempleSlaughter.M_TempleSlaughter2", new MissionInfo("Magic Slaughter: Round 2", 625, true, 9) },
            { "GD_Aster_TempleSlaughter.M_TempleSlaughter3", new MissionInfo("Magic Slaughter: Round 3", 626, true, 9) },
            { "GD_Aster_TempleSlaughter.M_TempleSlaughter4", new MissionInfo("Magic Slaughter: Round 4", 627, true, 9) },
            { "GD_Aster_TempleSlaughter.M_TempleSlaughter5", new MissionInfo("Magic Slaughter: Round 5", 628, true, 9) },
            { "GD_Aster_TempleTower.M_TempleTower", new MissionInfo("The Magic of Childhood", 629, true, 9) },
            { "GD_Aster_TempleSlaughter.M_TempleSlaughter6Badass", new MissionInfo("Magic Slaughter: Badass Round", 630, true, 9) },
            { "GD_Lobelia_UnlockDoor.M_Lobelia_UnlockDoor", new MissionInfo("Dr. T and the Vault Hunters", 700, true, 10) },
            { "GD_Lobelia_TestingZone.M_TestingZone", new MissionInfo("A History of Simulated Violence", 701, true, 10) },
            { "GD_Lobelia_TestingZone.M_TestingZoneRepeatable", new MissionInfo("More History of Simulated Violence", 702, true, 10) },
            { "GD_Allium_TG_Plot_Mission01.M_Allium_ThanksgivingMission01", new MissionInfo("The Hunger Pangs", 800, true, 19) },
            { "GD_Allium_GrandmaFlexington.M_ListenToGrandma", new MissionInfo("Grandma Flexington's Story", 801, true, 19) },
            { "GD_Allium_Side_GrandmaRaid.M_ListenToGrandmaRaid", new MissionInfo("Grandma Flexington's Story: Raid Difficulty", 802, true, 19) },
            { "GD_Allium_KillSnowman.M_KillSnowman", new MissionInfo("Get Frosty", 850, true, 19) },
            { "GD_Allium_Delivery.M_Delivery", new MissionInfo("Special Delivery", 851, true, 19) },
            { "GD_Nast_Vday_Mission_Plot.M_Nast_Vday", new MissionInfo("A Match Made on Pandora", 900, true, 20) },
            { "GD_Nast_Vday_Mission_Side01.M_Nast_Vday_Side01", new MissionInfo("Learning to Love", 901, true, 20) },
            { "GD_Nast_Easter_Plot_M01.M_Nast_Easter", new MissionInfo("Fun, Sun, and Guns", 950, true, 20) },
            { "GD_Nast_Easter_Mission_Side01.M_Nast_Easter_Side01", new MissionInfo("Victims of Vault Hunters", 951, true, 20) },
            { "GD_Anemone_Plot_Mission010.M_Anemone_PlotMission010", new MissionInfo("The Dawn of New Pandora", 1000, true, 22) },
            { "GD_Anemone_Plot_Mission020.M_Anemone_PlotMission020", new MissionInfo("Spore Chores", 1001, true, 22) },
            { "GD_Anemone_Plot_Mission025.M_Anemone_PlotMission025", new MissionInfo("Winging It", 1002, true, 22) },
            { "GD_Anemone_Plot_Mission030.M_Anemone_PlotMission030", new MissionInfo("A Hard Place", 1003, true, 22) },
            { "GD_Anemone_Plot_Mission040.M_Anemone_PlotMission040", new MissionInfo("Shooting The Moon", 1004, true, 22) },
            { "GD_Anemone_Plot_Mission050.M_Anemone_PlotMission050", new MissionInfo("The Cost of Progress", 1005, true, 22) },
            { "GD_Anemone_Plot_Mission060.M_Anemone_PlotMission060", new MissionInfo("Paradise Found", 1006, true, 22) },
            { "GD_Anemone_Side_OddestCouple.M_Anemone_OddestCouple", new MissionInfo("The Oddest Couple", 1007, true, 22) },
            { "GD_Anemone_Side_SpaceCowboy.M_Anemone_SpaceCowboy", new MissionInfo("Space Cowboy", 1008, true, 22) },
            { "GD_Anemone_Side_VaughnPart1.M_Anemone_VaughnPart1", new MissionInfo("The Vaughnguard", 1009, true, 22) },
            { "GD_Anemone_Side_HypoOathPart1.M_HypocriticalOathPart1", new MissionInfo("Hypocritical Oath", 1010, true, 22) },
            { "GD_Anemone_Side_VaughnPart2.M_Anemone_VaughnPart2", new MissionInfo("The Hunt is Vaughn", 1011, true, 22) },
            { "GD_Anemone_Side_HypoOathPart2.M_HypocriticalOathPart2", new MissionInfo("Cadeuceus", 1012, true, 22) },
            { "GD_Anemone_Side_Echoes.M_Anemone_EchoesOfThePast", new MissionInfo("Echoes of the Past", 1013, true, 22) },
            { "GD_Anemone_Side_Sirentology.M_Anemone_Sirentology", new MissionInfo("Sirentology", 1014, true, 22) },
            { "GD_Anemone_Side_Claptocurrency.M_Claptocurrency", new MissionInfo("Claptocurrency", 1015, true, 22) },
            { "GD_Anemone_Side_MyBrittlePony.M_Anemone_MyBrittlePony", new MissionInfo("My Brittle Pony", 1016, true, 22) },
            { "GD_Anemone_Side_RaidBoss.M_Anemone_CacophonousLure", new MissionInfo("A Most Cacophonous Lure", 1017, true, 22) },
            { "GD_Anemone_Side_EyeSnipers.M_Anemone_EyeOfTheSnipers", new MissionInfo("BFFFs", 1018, true, 22) },
            { "GD_Anemone_Side_VaughnPart3.M_Anemone_VaughnPart3", new MissionInfo("Chief Executive Overlord", 1019, true, 22) },
        };

        // The Pre-Sequel mission table (added 2026-12-02):
        // Gibbed's BorderlandsOzDumps Missions.json (zlib),
        // verified against the wiki mission flow and a real
        // level-70 Aurelia save (all 93 mission paths in that
        // save are in this table; DLC package ids parsed from
        // the save's own MissionData agree 100%). The 5
        // internal/unused dump entries are deliberately not
        // listed, so they can never be offered as playable.
        private static readonly Dictionary<string, MissionInfo> _TpsMissions =
            new Dictionary<string, MissionInfo>(StringComparer.OrdinalIgnoreCase)
        {
            { "GD_Co_Chapter01.M_CH01a_MoonShot", new MissionInfo("Welcome to Helios", 0, false, 0) },
            { "GD_Co_Chapter01.M_CH01b_MoonShot", new MissionInfo("Lost Legion Invasion", 1, false, 0) },
            { "GD_Co_Chapter02.M_CH02_Airstrip", new MissionInfo("Marooned", 2, false, 0) },
            { "GD_Co_Chapter03.M_Co_Ch03_Concordia", new MissionInfo("Systems Jammed", 3, false, 0) },
            { "GD_Co_Chapter04.M_Co_Chapter04", new MissionInfo("A New Direction", 4, false, 0) },
            { "GD_Co_Chapter05.M_Cork_WreckMain", new MissionInfo("Intelligences of the Artificial Persuasion", 5, false, 0) },
            { "GD_Cork_DahlFactory_Plot.M_Cork_DahlFactory_Plot", new MissionInfo("Let's Build a Robot Army", 6, false, 0) },
            { "GD_Cork_HeliosFoothold_Plot.M_Cork_HeliosFoothold", new MissionInfo("Home Sweet Home", 7, false, 0) },
            { "GD_Cork_RandDFacility_Plot.M_Cork_RandDFacility", new MissionInfo("Science and Violence", 8, false, 0) },
            { "GD_Cork_InnerHull_Plot.M_Cork_InnerHull", new MissionInfo("Watch Your Step", 9, false, 0) },
            { "GD_Co_LaserRebootMission.M_LaserRebootMission", new MissionInfo("Eye to Eye", 10, false, 0) },
            { "GD_Co_Chapter11.M_DahlDigsite", new MissionInfo("The Beginning of the End", 11, false, 0) },
            { "GD_Co_Motivation.M_Motivation", new MissionInfo("Land Among the Stars", 16, false, 0) },
            { "GD_Co_FollowYourHeart.M_FollowYourHeart", new MissionInfo("Follow Your Heart", 17, false, 0) },
            { "GD_Co_LastRequests.M_LastRequests", new MissionInfo("Last Requests", 18, false, 0) },
            { "GD_Co_TalesFromElpis.M_TalesFromElpis", new MissionInfo("Tales from Elpis", 19, false, 0) },
            { "GD_Co_NovaNoProblem.M_NovaNoProblem", new MissionInfo("Nova? No Problem!", 20, false, 0) },
            { "GD_Co_ToroToro.M_ToroToro", new MissionInfo("Torgue-o! Torgue-o!", 21, false, 0) },
            { "gd_cork_allthelittlecreatures.M_AllTheLittleCreatures", new MissionInfo("All the Little Creatures", 22, false, 0) },
            { "GD_Cork_Resistors.M_Resistors", new MissionInfo("Recruitment Drive", 23, false, 0) },
            { "GD_Co_WhereforeArtThou.M_Co_WhereforeArtThou", new MissionInfo("Wherefore Art Thou?", 24, false, 0) },
            { "GD_Co_EmptyBillabong.M_EmptyBillaBong", new MissionInfo("The Empty Billabong", 25, false, 0) },
            { "GD_Co_Boomshakalaka.M_Boomshakalaka", new MissionInfo("Boomshakalaka", 26, false, 0) },
            { "GD_Co_SpaceSlam.M_SpaceSlam", new MissionInfo("Space Slam", 27, false, 0) },
            { "GD_Co_IceHoles.M_Co_IceHoles", new MissionInfo("Bunch of Ice Holes", 28, false, 0) },
            { "GD_Co_PopRacing.M_Co_PopRacing", new MissionInfo("Pop Racing", 29, false, 0) },
            { "GD_Co_ToArms.M_Co_ToArms", new MissionInfo("To Arms!", 30, false, 0) },
            { "GD_Co_Zapped.M_Co_Zapped1", new MissionInfo("Zapped 1.0", 31, false, 0) },
            { "GD_Co_Zapped.M_Co_Zapped2", new MissionInfo("Zapped 2.0", 32, false, 0) },
            { "GD_Co_Zapped.M_Co_Zapped3", new MissionInfo("Zapped 3.0", 33, false, 0) },
            { "GD_Cork_Grinding.M_Cork_Grinding", new MissionInfo("Grinders", 34, false, 0) },
            { "GD_Co_TreasuresofECHO.M_Co_TreasuresofECHO", new MissionInfo("Treasures of ECHO Madre", 35, false, 0) },
            { "GD_Co_HomeDelivery.M_HomeDelivery", new MissionInfo("Home Delivery", 36, false, 0) },
            { "GD_Cork_AnotherPickle.M_Cork_AnotherPickle", new MissionInfo("Another Pickle", 37, false, 0) },
            { "GD_Co_RoughLove.M_Co_RoughLove", new MissionInfo("Rough Love", 38, false, 0) },
            { "GD_Co_YouAskHowHigh.M_Co_YouAskHowHigh", new MissionInfo("Nothing is Never an Option", 39, false, 0) },
            { "GD_Cork_Rocketeering.M_Rocketeering", new MissionInfo("No Such Thing as a Free Launch", 40, false, 0) },
            { "GD_Co_SecretChamber.M_SecretChamber", new MissionInfo("The Secret Chamber", 41, false, 0) },
            { "GD_Co_WipingSlate.M_WipingSlate", new MissionInfo("Wiping the Slate", 42, false, 0) },
            { "GD_Co_SubLevel13.M_Co_SubLevel13Part1", new MissionInfo("Sub-Level 13", 43, false, 0) },
            { "GD_Co_SubLevel13.M_Co_SubLevel13Part2", new MissionInfo("Sub-Level 13: Part 2", 44, false, 0) },
            { "GD_Co_VoyageOfCaptainChef.M_VoyageOfCaptainChef", new MissionInfo("The Voyage of Captain Chef", 45, false, 0) },
            { "GD_Co_ReturnOfCapnChef.M_ReturnOfCaptainChef", new MissionInfo("Return of Captain Chef", 46, false, 0) },
            { "GD_Co_Boarding_Party.M_BoardingParty", new MissionInfo("Boarding Party", 47, false, 0) },
            { "GD_Co_Detention.M_Detention", new MissionInfo("An Urgent Message", 48, false, 0) },
            { "GD_Co_PushButtonMission.M_PushButtonMission", new MissionInfo("Handsome AI", 49, false, 0) },
            { "GD_Co_Paint_Job.M_Paint_Job", new MissionInfo("Paint Job", 50, false, 0) },
            { "GD_Co_Kill_Meg.M_Kill_Meg", new MissionInfo("Kill Meg", 51, false, 0) },
            { "GD_Co_Hot_Head.M_Hot_Head", new MissionInfo("Hot Head", 52, false, 0) },
            { "GD_Co_VoiceOver.M_VoiceOver", new MissionInfo("Voice Over", 53, false, 0) },
            { "GD_Co_Cleanliness_Uprising.M_Cleanliness_Uprising", new MissionInfo("Cleanliness Uprising", 54, false, 0) },
            { "GD_Co_Side_EngineerMoonShot.M_EngineerMoonShot", new MissionInfo("To the Moon", 55, false, 0) },
            { "GD_Co_Side_LockAndLoad.M_LockAndLoad", new MissionInfo("Lock and Load", 56, false, 0) },
            { "GD_Co_Side_FreshAir.M_FreshAir", new MissionInfo("Fresh Air", 57, false, 0) },
            { "GD_Co_Side_Loop.M_InfiniteLoop", new MissionInfo("Infinite Loop", 58, false, 0) },
            { "GD_Co_Side_Lab19.M_Lab19", new MissionInfo("Lab 19", 59, false, 0) },
            { "GD_Co_Side_RocketSurgery.M_RocketSurgery", new MissionInfo("It Ain't Rocket Surgery", 60, false, 0) },
            { "GD_Cork_BackOnSchedule.M_BackOnSchedule", new MissionInfo("Quarantine: Back On Schedule", 61, false, 0) },
            { "GD_Cork_Quarantine.M_Quarantine", new MissionInfo("Quarantine: Infestation", 62, false, 0) },
            { "GD_Cork_PerfectHibernation.M_PerfectHibernation", new MissionInfo("In Perfect Hibernation", 63, false, 0) },
            { "GD_Cork_TroubleWithSpaceHurps.M_TroubleWithSpaceHurps", new MissionInfo("Trouble with Space Hurps", 64, false, 0) },
            { "GD_Cork_Eradicate.M_Eradicate", new MissionInfo("Eradicate!", 65, false, 0) },
            { "GD_Cork_DontGetCocky.M_DontGetCocky", new MissionInfo("Don't Get Cocky", 66, false, 0) },
            { "GD_Co_Side_Exploders.M_Exploders", new MissionInfo("Things That Go Boom", 67, false, 0) },
            { "GD_Co_Side_Reshirt.M_RedShirt", new MissionInfo("Red, Then Dead", 68, false, 0) },
            { "GD_Co_DontShootMessenger.MissionDef.M_DontShootMsgr", new MissionInfo("Don't Shoot the Messenger", 69, false, 0) },
            { "GD_Co_Side_PickingUp.M_PickingUpThePieces", new MissionInfo("Picking Up the Pieces", 70, false, 0) },
            { "GD_Co_Side_TheDon.M_TheDon", new MissionInfo("The Don", 71, false, 0) },
            { "GD_Co_Side_TheseAreTheBots.M_TheseAreTheBots", new MissionInfo("These are the Bots", 72, false, 0) },
            { "GD_Co_Side_Z8MTRP.M_Z8nTRP", new MissionInfo("Z8N-TP", 73, false, 0) },
            { "GD_Co_CorkRaid.M_CorkRaid", new MissionInfo("The Bestest Story Ever Told", 74, false, 0) },
            { "GD_Co_GuardianHunter.MissionDef.M_GuardianHunter", new MissionInfo("Guardian Hunter", 75, false, 0) },
            { "GD_Co_GuardianHunter.MissionDef.M_SterwinForever", new MissionInfo("Sterwin Forever", 76, false, 0) },
            { "GD_EridianSlaughter.MissionDef.M_EridianSlaughter01", new MissionInfo("Digistructed Madness: Round 1", 100, true, 2) },
            { "GD_EridianSlaughter.MissionDef.M_EridianSlaughter02", new MissionInfo("Digistructed Madness: Round 2", 101, true, 2) },
            { "GD_EridianSlaughter.MissionDef.M_EridianSlaughter03", new MissionInfo("Digistructed Madness: Round 3", 102, true, 2) },
            { "GD_EridianSlaughter.MissionDef.M_EridianSlaughter04", new MissionInfo("Digistructed Madness: Round 4", 103, true, 2) },
            { "GD_EridianSlaughter.MissionDef.M_EridianSlaughter05", new MissionInfo("Digistructed Madness: Round 5", 104, true, 2) },
            { "GD_EridianSlaughter.MissionDef.M_EridianSlaughter_Badass", new MissionInfo("Digistructed Madness: The Badass Round", 105, true, 2) },
            { "GD_Co_MoonSlaughter.M_Co_MoonSlaughter01", new MissionInfo("DAHL Combat Training: Round 1", 200, true, 1) },
            { "GD_Co_MoonSlaughter.M_Co_MoonSlaughter02", new MissionInfo("DAHL Combat Training: Round 2", 201, true, 1) },
            { "GD_Co_MoonSlaughter.M_Co_MoonSlaughter03", new MissionInfo("DAHL Combat Training: Round 3", 202, true, 1) },
            { "GD_Co_MoonSlaughter.M_Co_MoonSlaughter04", new MissionInfo("DAHL Combat Training: Round 4", 203, true, 1) },
            { "GD_Co_MoonSlaughter.M_Co_MoonSlaughter05", new MissionInfo("DAHL Combat Training: Round 5", 204, true, 1) },
            { "GD_Ma_Chapter02.M_Ma_Chapter02", new MissionInfo("Enter the Claptrap", 300, true, 5) },
            { "GD_Ma_Chapter03.M_Ma_Chapter03", new MissionInfo("File Search", 301, true, 5) },
            { "GD_Ma_RightBrainCluster.M_Ma_RightCluster", new MissionInfo("The Psychology of a Claptrap", 302, true, 5) },
            { "GD_Ma_Chapter05.M_Ma_Chapter05", new MissionInfo("END OF LINE", 303, true, 5) },
            { "GD_Ma_Chapter06.M_Ma_Chapter06", new MissionInfo("System Shutdown", 304, true, 5) },
            { "GD_Ma_Side_ShredOfDignity.M_Ma_Side_ShredOfDignity", new MissionInfo("Corrosion of Dignity", 305, true, 5) },
            { "GD_Ma_Side_SpywareInFromCold.M_Ma_Side_SpywareInFromCold", new MissionInfo("Spyware Who Came in from the Cold", 306, true, 5) },
            { "GD_Ma_Side_CookieDataMining.M_Ma_Side_CookieDataMining", new MissionInfo("Chip's Data Mining Adventure", 307, true, 5) },
            { "GD_Ma_Side_EgoTrap.M_Ma_Side_EgoTrap", new MissionInfo("3G0-TP", 308, true, 5) },
            { "GD_Ma_Side_IdTrap.M_Ma_Side_IdTrap", new MissionInfo("1D-TP", 309, true, 5) },
            { "GD_Ma_Side_MINAC.M_Ma_Side_MINAC", new MissionInfo("Rose Tinting", 310, true, 5) },
            { "GD_Ma_Side_BadTrap.M_Ma_Side_BadTrap", new MissionInfo("A Deadlier Game", 311, true, 5) },
            { "GD_Ma_Side_ByteClub.M_Ma_Side_ByteClub", new MissionInfo("Byte Club", 312, true, 5) },
            { "GD_Ma_Side_StopTheMusic.M_Ma_Side_StopTheMusic", new MissionInfo("You Can Stop the Music", 313, true, 5) },
            { "GD_Ma_Side_SumOfSomeFears.M_Ma_Side_SumOfSomeFears", new MissionInfo("The Sum of Some Fears", 314, true, 5) },
            { "GD_Ma_Side_SuperEgoTrap.M_Ma_Side_SuperEgoTrap", new MissionInfo("5UP4-3G0-TP", 315, true, 5) },
            { "GD_Ma_Side_TempleOfBoom.M_Ma_Side_TempleofBoom", new MissionInfo("The Temple of Boom", 316, true, 5) },
            { "GD_Ma_Side_H4X0rz.M_Ma_Side_H4X0rz", new MissionInfo("h4X0rz", 317, true, 5) },
            { "GD_Ma_Side_H4X0rz.M_Ma_Side_H4X0rz_Repeat", new MissionInfo("l33t h4X0rz", 318, true, 5) },
        };

        // The mission table for the active game. Both games
        // have one now; the table decides names and DLC
        // attribution per game.
        private static Dictionary<string, MissionInfo> ActiveMissions
        {
            get
            {
                return TJ.Borderlands.GameInfo.InfoManager.CurrentGame ==
                       TJ.Borderlands.GameInfo.GameKind.PreSequel
                    ? _TpsMissions
                    : _Missions;
            }
        }

        // Main-story test per game: BL2 story missions are the
        // GD_Episode* codes; TPS story missions are table
        // numbers 0-11 (the GD_Co_Chapter* chain).
        private static bool IsStoryMission(string code)
        {
            if (string.IsNullOrEmpty(code) == true)
            {
                return false;
            }

            if (TJ.Borderlands.GameInfo.InfoManager.CurrentGame ==
                TJ.Borderlands.GameInfo.GameKind.PreSequel)
            {
                MissionInfo info;
                return TryGetInfo(code, out info) == true &&
                       info.IsFromDLC == false &&
                       info.Number >= 0 && info.Number <= 11;
            }

            return code.StartsWith("GD_Episode",
                                   StringComparison.OrdinalIgnoreCase) == true;
        }

        internal static bool TryGetInfo(string code, out MissionInfo info)
        {
            if (string.IsNullOrEmpty(code) == true)
            {
                info = null;
                return false;
            }

            return ActiveMissions.TryGetValue(code, out info);
        }

        // The proper display name for a mission code. Unknown codes (a
        // modded save with a mission Missions.json never heard of) fall
        // back to the code itself rather than vanishing from the list.
        internal static string GetDisplayName(string code)
        {
            MissionInfo info;
            if (TryGetInfo(code, out info) == true)
            {
                return info.Name;
            }

            return string.IsNullOrEmpty(code) == true ? "(unknown mission)" : code;
        }

        // Episode/DLC group for a mission. DLC missions use the package
        // display name from the editor's own downloadable-package data
        // (which carries the corrected names, e.g. Orchid -> "Captain
        // Scarlett and Her Pirate's Booty"); base-game missions split
        // into the main story (GD_Episode*) and side missions (the rest).
        internal static string GetGroupName(string code, bool isFromDLC, int dlcPackageId)
        {
            if (isFromDLC == true)
            {
                var package = TJ.Borderlands.GameInfo.InfoManager.DownloadablePackages.Items
                                                  .Select(kv => kv.Value)
                                                  .FirstOrDefault(p => p.Id == dlcPackageId);
                if (package != null &&
                    string.IsNullOrEmpty(package.DisplayName) == false)
                {
                    return package.DisplayName;
                }

                return dlcPackageId == 0
                    ? "DLC"
                    : string.Format("DLC Pack {0}", dlcPackageId);
            }

            if (IsStoryMission(code) == true)
            {
                return "Main Story";
            }

            return "Side Missions";
        }

        // Group sort order: main story first, then side missions, then
        // the DLC groups (alphabetical by group name within the sort).
        internal static int GetGroupOrder(string code, bool isFromDLC)
        {
            if (isFromDLC == true)
            {
                return 2;
            }

            if (IsStoryMission(code) == true)
            {
                return 0;
            }

            return 1;
        }

        // Added 2026-12-01 for the DLC Unlocks tab. Both games
        // have a built-in mission table since 2026-12-02 (the
        // Pre-Sequel table above came from Gibbed's
        // BorderlandsOzDumps), so the table decides mission
        // names and DLC attribution in either game.
        internal static bool UsesMissionTable
        {
            get { return true; }
        }

        // Every table mission belonging to one DLC package, in chain
        // order (mission number, then name), from the active
        // game's table.
        internal static List<KeyValuePair<string, MissionInfo>> GetDlcMissions(
            int dlcPackageId)
        {
            return ActiveMissions
                .Where(kv => kv.Value.IsFromDLC == true &&
                             kv.Value.DLCPackageId == dlcPackageId)
                .OrderBy(kv => kv.Value.Number)
                .ThenBy(kv => kv.Value.Name)
                .ToList();
        }

        // True when a mission belongs to the given DLC package. With
        // the mission table (Borderlands 2) the table decides; without
        // it (Pre-Sequel) the save row's own flags decide, so this
        // takes the row's stored values alongside the code.
        internal static bool IsDlcMission(
            string code, bool isFromDLC, int dlcPackageId, int packageId)
        {
            if (UsesMissionTable == true)
            {
                MissionInfo info;
                return TryGetInfo(code, out info) == true &&
                       info.IsFromDLC == true &&
                       info.DLCPackageId == packageId;
            }

            return isFromDLC == true && dlcPackageId == packageId;
        }

        // How far the base-game main story has progressed in one
        // playthrough: completed main-story missions (per-game
        // story test). The DLC Unlocks tab uses this only for its
        // entry-point warning.
        internal static int CountStoryProgress(MissionPlaythroughViewModel playthrough)
        {
            if (playthrough == null)
            {
                return 0;
            }

            return playthrough.Missions.Count(m =>
                m.Data.Status == MissionStatus.Complete &&
                IsStoryMission(m.Code) == true);
        }

        #region Fields
        private readonly ObservableCollection<MissionPlaythroughViewModel> _Playthroughs =
            new ObservableCollection<MissionPlaythroughViewModel>();
        private MissionPlaythroughViewModel _SelectedPlaythrough;
        private readonly ObservableCollection<AssetDisplay> _MissingMissions =
            new ObservableCollection<AssetDisplay>();
        private string _SelectedMissingMissionCode;
        private string _NewMissionStatusName = "not started";
        #endregion

        #region Properties
        public ObservableCollection<MissionPlaythroughViewModel> Playthroughs
        {
            get { return this._Playthroughs; }
        }

        // Added 2026-12-03 (TJRitz fork): the pending-reward tools
        // mark a mission complete with rewards owed. The edit goes
        // through the row copy so ExportData writes it back instead
        // of stomping it.
        // Every mission in the game, grouped the way the
        // Missions tab groups them (story, side missions, each
        // DLC). The pending-rewards screen lists from this so
        // any mission can carry a reward, started or not
        // (Terry, 2026-12-04).
        public List<MissionCatalogEntry> GetMissionCatalog()
        {
            return ActiveMissions
                .Select(kv => new MissionCatalogEntry
                {
                    Code = kv.Key,
                    Name = kv.Value.Name,
                    Number = kv.Value.Number,
                    IsFromDLC = kv.Value.IsFromDLC,
                    DLCPackageId = kv.Value.DLCPackageId,
                    Group = GetGroupName(kv.Key, kv.Value.IsFromDLC, kv.Value.DLCPackageId),
                    GroupOrder = GetGroupOrder(kv.Key, kv.Value.IsFromDLC),
                })
                .OrderBy(x => x.GroupOrder)
                .ThenBy(x => x.Group)
                .ThenBy(x => x.Number)
                .ThenBy(x => x.Name)
                .ToList();
        }

        public class MissionCatalogEntry
        {
            public string Code { get; set; }
            public string Name { get; set; }
            public int Number { get; set; }
            public bool IsFromDLC { get; set; }
            public int DLCPackageId { get; set; }
            public string Group { get; set; }
            public int GroupOrder { get; set; }
        }

        // Put a mission into the state the game grants pending
        // rewards from (Complete + NeedsRewards), adding it to
        // the playthrough first when the character has never
        // started it. Returns false only when the playthrough
        // or mission is unknown.
        public bool EnsureMissionRewardOwed(int playthroughIndex, string missionPath)
        {
            var playthrough = this._Playthroughs.FirstOrDefault(p => p.Index == playthroughIndex);
            if (playthrough == null)
            {
                return false;
            }

            var row = playthrough.Missions.FirstOrDefault(m => m.Code == missionPath);
            if (row == null)
            {
                MissionInfo info;
                if (TryGetInfo(missionPath, out info) == false)
                {
                    return false;
                }

                if (playthrough.AddMission(missionPath, info, MissionStatus.Complete) == false)
                {
                    return false;
                }

                row = playthrough.Missions.FirstOrDefault(m => m.Code == missionPath);
                if (row == null)
                {
                    return false;
                }
            }

            row.Data.Status = MissionStatus.Complete;
            row.Data.NeedsRewards = true;
            playthrough.RebuildGroupsPublic();
            this.RebuildMissingMissions();
            return true;
        }

        public bool MarkMissionRewardOwed(int playthroughIndex, string missionPath)
        {
            var playthrough = this._Playthroughs.FirstOrDefault(p => p.Index == playthroughIndex);
            var row = playthrough?.Missions.FirstOrDefault(m => m.Code == missionPath);
            if (row == null)
            {
                return false;
            }

            row.Data.Status = MissionStatus.Complete;
            row.Data.NeedsRewards = true;
            playthrough.RebuildGroupsPublic();
            return true;
        }

        public bool HasPlaythroughs
        {
            get { return this._Playthroughs.Count > 0; }
        }

        public MissionPlaythroughViewModel SelectedPlaythrough
        {
            get { return this._SelectedPlaythrough; }
            set
            {
                if (this._SelectedPlaythrough != value)
                {
                    this._SelectedPlaythrough = value;
                    this.NotifyOfPropertyChange(nameof(SelectedPlaythrough));
                    this.RebuildMissingMissions();
                }
            }
        }

        // Every mission in Missions.json that is NOT already in the
        // selected playthrough, as display name + code, grouped by
        // episode/DLC. Rebuilt whenever the playthrough changes or a
        // mission is added, so a mission can never be added twice.
        public ObservableCollection<AssetDisplay> MissingMissions
        {
            get { return this._MissingMissions; }
        }

        public string SelectedMissingMissionCode
        {
            get { return this._SelectedMissingMissionCode; }
            set
            {
                if (this._SelectedMissingMissionCode != value)
                {
                    this._SelectedMissingMissionCode = value;
                    this.NotifyOfPropertyChange(nameof(SelectedMissingMissionCode));
                }
            }
        }

        public IEnumerable<string> NewMissionStatuses
        {
            get { return NewMissionStatusOptions; }
        }

        public string NewMissionStatusName
        {
            get { return this._NewMissionStatusName; }
            set
            {
                if (this._NewMissionStatusName != value)
                {
                    this._NewMissionStatusName = value;
                    this.NotifyOfPropertyChange(nameof(NewMissionStatusName));
                }
            }
        }
        #endregion

        // Added 2026-12-01: the DLC Unlocks tab adds/completes
        // missions through this tab's playthroughs; afterwards the
        // missing-missions list has to be rebuilt so the Missions
        // tab never offers a mission the DLC tab just added.
        internal void NotifyDlcMissionsChanged()
        {
            this.RebuildMissingMissions();
        }

        private void RebuildMissingMissions()
        {
            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (this._SelectedPlaythrough != null)
            {
                foreach (var row in this._SelectedPlaythrough.Missions)
                {
                    present.Add(row.Code);
                }
            }

            var missing = ActiveMissions
                .Where(kv => present.Contains(kv.Key) == false)
                .Select(kv => new
                {
                    Code = kv.Key,
                    Info = kv.Value,
                    Group = GetGroupName(kv.Key, kv.Value.IsFromDLC, kv.Value.DLCPackageId),
                    GroupOrder = GetGroupOrder(kv.Key, kv.Value.IsFromDLC),
                })
                .OrderBy(x => x.GroupOrder)
                .ThenBy(x => x.Group)
                .ThenBy(x => x.Info.Number)
                .ThenBy(x => x.Info.Name)
                .Select(x => new AssetDisplay(x.Info.Name, x.Code, x.Group))
                .ToList();

            this._MissingMissions.Clear();
            foreach (var item in missing)
            {
                this._MissingMissions.Add(item);
            }

            var first = this._MissingMissions.FirstOrDefault();
            this.SelectedMissingMissionCode = first == null ? null : first.Path;
        }

        // The four per-playthrough buttons (delete ticked, tick all,
        // untick all, clear pending rewards) live inside the playthrough
        // TabControl's reused content template. Caliburn.Micro action
        // routing failed here twice in the field: its cached action
        // target stuck on the first playthrough (NesManiac's v1.0.2
        // report), and the $dataContext route never fired at all
        // (Terry's test: all four buttons dead on Normal, TVHM and
        // UVHM). The buttons are plain Click handlers now
        // (MissionView.xaml.cs) that read the button's DataContext —
        // the on-screen playthrough — at click time and call these
        // forwarders. The SelectedPlaythrough fallback covers a button
        // context ever coming up empty: the TabControl binds
        // SelectedItem to SelectedPlaythrough, so the fallback is the
        // visible tab too. Either way the action lands on the
        // playthrough on screen.
        public void DoDeleteTicked(MissionPlaythroughViewModel playthrough)
        {
            var target = playthrough ?? this.SelectedPlaythrough;
            if (target != null)
            {
                target.DoDeleteTicked();
            }
        }

        public void DoTickAll(MissionPlaythroughViewModel playthrough)
        {
            var target = playthrough ?? this.SelectedPlaythrough;
            if (target != null)
            {
                target.DoTickAll();
            }
        }

        public void DoUntickAll(MissionPlaythroughViewModel playthrough)
        {
            var target = playthrough ?? this.SelectedPlaythrough;
            if (target != null)
            {
                target.DoUntickAll();
            }
        }

        public void DoClearPendingRewards(MissionPlaythroughViewModel playthrough)
        {
            var target = playthrough ?? this.SelectedPlaythrough;
            if (target != null)
            {
                target.DoClearPendingRewards();
            }
        }

        public void DoAddMissingMission()
        {
            if (this.SelectedPlaythrough == null)
            {
                ThemedMessageBox.Show(
                    "Open a save first.",
                    "Add Mission",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (string.IsNullOrEmpty(this.SelectedMissingMissionCode) == true)
            {
                ThemedMessageBox.Show(
                    "There is nothing missing in this playthrough — every mission is already here.",
                    "Add Mission",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            MissionInfo info;
            if (TryGetInfo(this.SelectedMissingMissionCode, out info) == false)
            {
                ThemedMessageBox.Show(
                    "That mission is not in the mission list.",
                    "Add Mission",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var added = this.SelectedPlaythrough.AddMission(
                this.SelectedMissingMissionCode,
                info,
                StatusFromName(this.NewMissionStatusName));
            if (added == false)
            {
                ThemedMessageBox.Show(
                    "That mission is already in this playthrough.",
                    "Add Mission",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            // The added mission drops out of the missing list.
            this.RebuildMissingMissions();
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame)
        {
            this._Playthroughs.Clear();
            this._MissingMissions.Clear();
            this._SelectedMissingMissionCode = null;

            if (saveGame != null &&
                saveGame.MissionPlaythroughs != null)
            {
                // Playthrough is the LIST INDEX (0 = Normal, 1 = TVHM,
                // 2 = UVHM). MissionPlaythroughData has a PlayThroughNumber
                // field in the schema, but real saves leave it unset, so
                // the index is the only thing to trust. Saves may have
                // more slots than the usual three (Save0003 has four) and
                // empty slots are normal (a fresh character has three
                // empty ones) — all of them are shown, none are skipped.
                for (var i = 0; i < saveGame.MissionPlaythroughs.Count; i++)
                {
                    var data = saveGame.MissionPlaythroughs[i] ??
                               new MissionPlaythroughData();
                    this._Playthroughs.Add(new MissionPlaythroughViewModel(i, data));
                }
            }

            this.SelectedPlaythrough = this._Playthroughs.FirstOrDefault();
            this.NotifyOfPropertyChange(nameof(HasPlaythroughs));
        }

        public void ClearData()
        {
            this._Playthroughs.Clear();
            this._MissingMissions.Clear();
            this._SelectedMissingMissionCode = null;
            this.SelectedPlaythrough = null;
            this.NotifyOfPropertyChange(nameof(HasPlaythroughs));
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame)
        {
            if (saveGame == null ||
                saveGame.MissionPlaythroughs == null)
            {
                return;
            }

            foreach (var playthrough in this._Playthroughs)
            {
                if (playthrough.Index < 0 ||
                    playthrough.Index >= saveGame.MissionPlaythroughs.Count)
                {
                    continue;
                }

                var data = saveGame.MissionPlaythroughs[playthrough.Index];
                if (data == null)
                {
                    continue;
                }

                var activeMission = playthrough.ActiveMission;
                if (string.IsNullOrEmpty(activeMission) == false &&
                    playthrough.Missions.Any(m => m.Code == activeMission) == false)
                {
                    // The active mission was deleted: point at another
                    // active mission, or at nothing (empty string is what
                    // empty playthrough slots already store).
                    activeMission = playthrough.Missions
                                               .Where(m => m.Data.Status == MissionStatus.Active)
                                               .Select(m => m.Code)
                                               .FirstOrDefault() ?? string.Empty;
                }

                data.MissionData.Clear();
                foreach (var row in playthrough.Missions)
                {
                    data.MissionData.Add(row.Data);
                }

                data.ActiveMission = activeMission;

                if (playthrough.PendingRewardsCleared == true)
                {
                    data.PendingMissionRewards.Clear();
                }
            }
        }
    }

    // One mission row. Wraps a copy of the save's MissionData (the tab
    // edits the copy; ExportData writes it back, like the backpack tab),
    // so closing without saving leaves the save untouched.
    internal class MissionRowViewModel : PropertyChangedBase
    {
        private readonly MissionData _Data;
        private bool _IsTicked;

        public MissionRowViewModel(MissionData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            this._Data = data;
        }

        public MissionData Data
        {
            get { return this._Data; }
        }

        public string Code
        {
            get { return this._Data.Mission ?? string.Empty; }
        }

        // The proper display name from Missions.json — never just the
        // code on its own (that was the whole complaint).
        public string DisplayName
        {
            get { return MissionViewModel.GetDisplayName(this.Code); }
        }

        public string Group
        {
            get
            {
                return MissionViewModel.GetGroupName(
                    this.Code, this._Data.IsFromDLC, this._Data.DLCPackageId);
            }
        }

        public int GroupOrder
        {
            get { return MissionViewModel.GetGroupOrder(this.Code, this._Data.IsFromDLC); }
        }

        public int Number
        {
            get
            {
                MissionViewModel.MissionInfo info;
                if (MissionViewModel.TryGetInfo(this.Code, out info) == true)
                {
                    return info.Number;
                }

                return int.MaxValue;
            }
        }

        public string StatusName
        {
            get { return MissionViewModel.StatusToName(this._Data.Status); }
            set
            {
                var status = MissionViewModel.StatusFromName(value);
                if (status != this._Data.Status)
                {
                    this._Data.Status = status;
                    this.NotifyOfPropertyChange(nameof(StatusName));
                }
            }
        }

        public IEnumerable<string> StatusNames
        {
            get { return MissionViewModel.StatusNames; }
        }

        public bool IsTicked
        {
            get { return this._IsTicked; }
            set
            {
                if (this._IsTicked != value)
                {
                    this._IsTicked = value;
                    this.NotifyOfPropertyChange(nameof(IsTicked));
                }
            }
        }

        // Shown as-is. Some saves store the 999,999,999 game-stage
        // sentinel here — it is displayed, never clamped or "fixed".
        public int GameStage
        {
            get { return this._Data.GameStage; }
        }

        // Objectives progress values are counters/bitfields, not just
        // 0/1, so this only counts how many objectives have any progress
        // at all. Editing objective progress is out of scope.
        public string ObjectivesText
        {
            get
            {
                var progress = this._Data.ObjectivesProgress;
                if (progress == null || progress.Count == 0)
                {
                    return "no objectives";
                }

                var started = progress.Count(v => v != 0);
                return string.Format("objectives {0}/{1}", started, progress.Count);
            }
        }

        public bool NeedsRewards
        {
            get { return this._Data.NeedsRewards; }
        }

        // Small grey second line: the internal code, the game stage, and
        // a needs-rewards flag when set.
        public string DetailText
        {
            get
            {
                var text = string.Format("{0} · stage {1}", this.Code, this.GameStage);
                if (this._Data.NeedsRewards == true)
                {
                    text += " · needs rewards";
                }

                return text;
            }
        }
    }

    // One episode/DLC group inside a playthrough.
    internal class MissionGroupViewModel : PropertyChangedBase
    {
        private readonly ObservableCollection<MissionRowViewModel> _Missions;

        public MissionGroupViewModel(string name, IEnumerable<MissionRowViewModel> missions)
        {
            this.Name = name;
            this._Missions = new ObservableCollection<MissionRowViewModel>(missions);
        }

        public string Name { get; private set; }

        public ObservableCollection<MissionRowViewModel> Missions
        {
            get { return this._Missions; }
        }

        public int Count
        {
            get { return this._Missions.Count; }
        }
    }

    // One playthrough slot (list index 0 = Normal, 1 = TVHM, 2 = UVHM;
    // a fourth or later slot is just "playthrough N"). Wraps the live
    // MissionPlaythroughData for its pending rewards and active mission,
    // and owns copies of its missions.
    internal class MissionPlaythroughViewModel : PropertyChangedBase
    {
        private readonly MissionPlaythroughData _Data;
        private readonly ObservableCollection<MissionRowViewModel> _Missions =
            new ObservableCollection<MissionRowViewModel>();
        private readonly ObservableCollection<MissionGroupViewModel> _Groups =
            new ObservableCollection<MissionGroupViewModel>();
        private string _ActiveMission;
        private bool _PendingRewardsCleared;

        public MissionPlaythroughViewModel(int index, MissionPlaythroughData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            this.Index = index;
            this._Data = data;
            this._ActiveMission = data.ActiveMission ?? string.Empty;

            foreach (var mission in data.MissionData ?? new List<MissionData>())
            {
                if (mission == null)
                {
                    continue;
                }

                this.AddRow(CopyMission(mission));
            }

            this.RebuildGroups();
        }

        // A copy of one mission entry, so edits stay in the tab until
        // the save is written. Objectives progress and sub-objective
        // indexes are copied list-for-list; the game stage is copied
        // untouched (including the 999,999,999 sentinel).
        private static MissionData CopyMission(MissionData source)
        {
            return new MissionData()
            {
                Mission = source.Mission,
                Status = source.Status,
                IsFromDLC = source.IsFromDLC,
                DLCPackageId = source.DLCPackageId,
                ObjectivesProgress = new List<int>(
                    source.ObjectivesProgress ?? new List<int>()),
                ActiveObjectiveSetIndex = source.ActiveObjectiveSetIndex,
                SubObjectiveSetIndexes = new List<int>(
                    source.SubObjectiveSetIndexes ?? new List<int>()),
                NeedsRewards = source.NeedsRewards,
                Unknown9 = source.Unknown9,
                HeardKickoff = source.HeardKickoff,
                GameStage = source.GameStage,
            };
        }

        public int Index { get; private set; }

        public string Name
        {
            get
            {
                switch (this.Index)
                {
                    case 0:
                        return "normal";
                    case 1:
                        return "tvhm";
                    case 2:
                        return "uvhm";
                    default:
                        return string.Format("playthrough {0}", this.Index + 1);
                }
            }
        }

        public MissionPlaythroughData Data
        {
            get { return this._Data; }
        }

        public string ActiveMission
        {
            get { return this._ActiveMission; }
        }

        public bool PendingRewardsCleared
        {
            get { return this._PendingRewardsCleared; }
        }

        public ObservableCollection<MissionRowViewModel> Missions
        {
            get { return this._Missions; }
        }

        public ObservableCollection<MissionGroupViewModel> Groups
        {
            get { return this._Groups; }
        }

        public bool HasMissions
        {
            get { return this._Missions.Count > 0; }
        }

        public int PendingRewardCount
        {
            get
            {
                if (this._PendingRewardsCleared == true)
                {
                    return 0;
                }

                return this._Data.PendingMissionRewards == null
                    ? 0
                    : this._Data.PendingMissionRewards.Count;
            }
        }

        public string PendingRewardText
        {
            get
            {
                var count = this.PendingRewardCount;
                return count == 1
                    ? "1 pending reward"
                    : string.Format("{0} pending rewards", count);
            }
        }

        public int TickedCount
        {
            get { return this._Missions.Count(m => m.IsTicked == true); }
        }

        public string HeaderText
        {
            get
            {
                return string.Format(
                    "{0} ({1} mission{2}, {3})",
                    this.Name,
                    this._Missions.Count,
                    this._Missions.Count == 1 ? string.Empty : "s",
                    this.PendingRewardText);
            }
        }

        private void AddRow(MissionData data)
        {
            var row = new MissionRowViewModel(data);
            ((PropertyChangedBase)row).PropertyChanged += this.OnRowPropertyChanged;
            this._Missions.Add(row);
        }

        private void RemoveRow(MissionRowViewModel row)
        {
            ((PropertyChangedBase)row).PropertyChanged -= this.OnRowPropertyChanged;
            this._Missions.Remove(row);
        }

        private void OnRowPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MissionRowViewModel.IsTicked))
            {
                this.NotifyOfPropertyChange(nameof(TickedCount));
            }
        }

        public void RebuildGroupsPublic()
        {
            this.RebuildGroups();
        }

        private void RebuildGroups()
        {
            var groups = this._Missions
                .GroupBy(m => m.Group)
                .Select(g => new
                {
                    Name = g.Key,
                    Order = g.Min(m => m.GroupOrder),
                    Rows = g.OrderBy(m => m.Number)
                            .ThenBy(m => m.DisplayName)
                            .ToList(),
                })
                .OrderBy(g => g.Order)
                .ThenBy(g => g.Name)
                .ToList();

            this._Groups.Clear();
            foreach (var group in groups)
            {
                this._Groups.Add(new MissionGroupViewModel(group.Name, group.Rows));
            }

            this.NotifyOfPropertyChange(nameof(HasMissions));
            this.NotifyOfPropertyChange(nameof(HeaderText));
            this.NotifyOfPropertyChange(nameof(TickedCount));
        }

        // Adds a mission the playthrough is missing. Returns false when
        // the mission is already here, so a duplicate can never be made.
        // New missions start with empty objectives, game stage 0, and
        // HeardKickoff false; the status is not started unless Terry
        // picks active. Reward contents are never rebuilt — a new
        // mission simply has no pending rewards.
        public bool AddMission(string code, MissionViewModel.MissionInfo info, MissionStatus status)
        {
            if (this._Missions.Any(m => string.Equals(m.Code, code, StringComparison.OrdinalIgnoreCase) == true))
            {
                return false;
            }

            var data = new MissionData()
            {
                Mission = code,
                Status = status,
                IsFromDLC = info.IsFromDLC,
                DLCPackageId = info.DLCPackageId,
                ObjectivesProgress = new List<int>(),
                ActiveObjectiveSetIndex = 0,
                SubObjectiveSetIndexes = new List<int>(),
                NeedsRewards = false,
                Unknown9 = 0,
                HeardKickoff = false,
                GameStage = 0,
            };

            this.AddRow(data);

            if (status == MissionStatus.Active &&
                string.IsNullOrEmpty(this._ActiveMission) == true)
            {
                this._ActiveMission = code;
            }

            this.RebuildGroups();
            return true;
        }

        public void DoTickAll()
        {
            foreach (var row in this._Missions)
            {
                row.IsTicked = true;
            }
        }

        public void DoUntickAll()
        {
            foreach (var row in this._Missions)
            {
                row.IsTicked = false;
            }
        }

        public void DoDeleteTicked()
        {
            var ticked = this._Missions.Where(m => m.IsTicked == true).ToList();
            if (ticked.Count == 0)
            {
                ThemedMessageBox.Show(
                    "Nothing is ticked — tick a mission first, then delete.",
                    "Delete Missions",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var result = ThemedMessageBox.Show(
                string.Format(
                    "Delete {0} ticked mission{1} from {2}? This cannot be undone.",
                    ticked.Count,
                    ticked.Count == 1 ? string.Empty : "s",
                    this.Name),
                "Delete Missions",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            var deletedActive = ticked.Any(m => m.Code == this._ActiveMission);
            foreach (var row in ticked)
            {
                this.RemoveRow(row);
            }

            if (deletedActive == true)
            {
                this._ActiveMission = this._Missions
                                          .Where(m => m.Data.Status == MissionStatus.Active)
                                          .Select(m => m.Code)
                                          .FirstOrDefault() ?? string.Empty;
            }

            this.RebuildGroups();
        }

        // Pending rewards hold the weapon/item rewards for finished
        // missions. Clearing drops the whole list for this playthrough
        // (the game tolerates empty pending rewards, as fresh saves
        // show); the reward contents themselves are never rebuilt.
        public void DoClearPendingRewards()
        {
            if (this.PendingRewardCount == 0)
            {
                ThemedMessageBox.Show(
                    "There are no pending rewards in this playthrough.",
                    "Clear Pending Rewards",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var result = ThemedMessageBox.Show(
                string.Format(
                    "Clear all {0} pending reward{1} from {2}? The missions stay, only their waiting rewards go.",
                    this.PendingRewardCount,
                    this.PendingRewardCount == 1 ? string.Empty : "s",
                    this.Name),
                "Clear Pending Rewards",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            this._PendingRewardsCleared = true;
            this.NotifyOfPropertyChange(nameof(PendingRewardCount));
            this.NotifyOfPropertyChange(nameof(PendingRewardText));
            this.NotifyOfPropertyChange(nameof(HeaderText));
        }
    }
}
