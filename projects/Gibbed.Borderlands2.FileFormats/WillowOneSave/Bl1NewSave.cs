// Fresh Borderlands 1 character builder (BL1 phase 1).
//
// Builds a new Enhanced (revision 39) save modeled on the
// fingerprinted fresh samples: level 1 at Fyrestone, intro
// quest state, the class starter weapon + Hyperion "Swatter"
// + Torgue repeater, two proficiencies, starter ammo pools,
// the full challenge table at zero, and the five DLC sections
// in their fresh shape. The unknown 16-byte section
// (0xFF052012) carries fresh random bytes, as it differs on
// every real save.

using System;
using System.Collections.Generic;

namespace Gibbed.Borderlands2.FileFormats.WillowOneSave
{
    public static class Bl1NewSave
    {
        // The fresh challenge table as (Id, Static) pairs
        // under the corrected Byte Id + Int16 Static split.
        // These are the same 191 records the old short+byte
        // table wrote (old "1621" = Id 85, Static 262), so a
        // fresh save's bytes are unchanged by the split fix.
        private static readonly short[][] ChallengeRecords =
        {
            new short[] {85, 262}, new short[] {86, 262}, new short[] {87, 262}, new short[] {88, 262}, new short[] {89, 262}, new short[] {90, 262},
            new short[] {91, 262}, new short[] {93, 262}, new short[] {94, 262}, new short[] {143, 262}, new short[] {144, 262}, new short[] {145, 262},
            new short[] {146, 262}, new short[] {147, 262}, new short[] {148, 262}, new short[] {149, 262}, new short[] {150, 262}, new short[] {151, 262},
            new short[] {152, 262}, new short[] {153, 262}, new short[] {154, 262}, new short[] {155, 262}, new short[] {156, 262}, new short[] {95, 262},
            new short[] {96, 262}, new short[] {97, 262}, new short[] {98, 262}, new short[] {99, 262}, new short[] {100, 262}, new short[] {101, 262},
            new short[] {102, 262}, new short[] {103, 262}, new short[] {104, 262}, new short[] {105, 262}, new short[] {204, 262}, new short[] {106, 262},
            new short[] {107, 262}, new short[] {108, 262}, new short[] {109, 262}, new short[] {110, 262}, new short[] {178, 262}, new short[] {111, 262},
            new short[] {112, 262}, new short[] {113, 262}, new short[] {114, 262}, new short[] {115, 262}, new short[] {116, 262}, new short[] {117, 262},
            new short[] {118, 262}, new short[] {119, 262}, new short[] {120, 262}, new short[] {121, 262}, new short[] {122, 262}, new short[] {139, 262},
            new short[] {140, 262}, new short[] {157, 262}, new short[] {158, 262}, new short[] {159, 262}, new short[] {160, 262}, new short[] {166, 262},
            new short[] {123, 262}, new short[] {124, 262}, new short[] {125, 262}, new short[] {126, 262}, new short[] {127, 262}, new short[] {128, 262},
            new short[] {129, 262}, new short[] {130, 262}, new short[] {131, 262}, new short[] {132, 262}, new short[] {133, 262}, new short[] {134, 262},
            new short[] {135, 262}, new short[] {136, 262}, new short[] {137, 262}, new short[] {138, 262}, new short[] {141, 262}, new short[] {142, 262},
            new short[] {161, 262}, new short[] {162, 262}, new short[] {163, 262}, new short[] {164, 262}, new short[] {165, 262}, new short[] {167, 262},
            new short[] {168, 262}, new short[] {169, 262}, new short[] {170, 262}, new short[] {171, 262}, new short[] {172, 262}, new short[] {173, 262},
            new short[] {174, 262}, new short[] {175, 262}, new short[] {176, 262}, new short[] {177, 262}, new short[] {183, 262}, new short[] {179, 262},
            new short[] {180, 262}, new short[] {181, 262}, new short[] {184, 262}, new short[] {185, 262}, new short[] {186, 262}, new short[] {187, 262},
            new short[] {188, 262}, new short[] {189, 262}, new short[] {190, 262}, new short[] {191, 262}, new short[] {192, 262}, new short[] {193, 262},
            new short[] {194, 262}, new short[] {195, 262}, new short[] {196, 262}, new short[] {197, 262}, new short[] {198, 262}, new short[] {199, 262},
            new short[] {203, 262}, new short[] {200, 262}, new short[] {201, 262}, new short[] {202, 262}, new short[] {205, 262}, new short[] {206, 262},
            new short[] {207, 262}, new short[] {208, 262}, new short[] {209, 262}, new short[] {210, 262}, new short[] {211, 262}, new short[] {212, 262},
            new short[] {213, 262}, new short[] {214, 262}, new short[] {215, 262}, new short[] {216, 262}, new short[] {217, 262}, new short[] {218, 262},
            new short[] {219, 262}, new short[] {220, 262}, new short[] {221, 262}, new short[] {222, 262}, new short[] {223, 262}, new short[] {224, 262},
            new short[] {225, 262}, new short[] {226, 262}, new short[] {227, 262}, new short[] {228, 262}, new short[] {229, 262}, new short[] {230, 262},
            new short[] {231, 262}, new short[] {232, 262}, new short[] {233, 262}, new short[] {234, 262}, new short[] {235, 262}, new short[] {236, 262},
            new short[] {237, 262}, new short[] {238, 262}, new short[] {239, 262}, new short[] {240, 262}, new short[] {241, 262}, new short[] {242, 262},
            new short[] {243, 262}, new short[] {244, 262}, new short[] {245, 262}, new short[] {246, 262}, new short[] {247, 262}, new short[] {248, 262},
            new short[] {249, 262}, new short[] {250, 262}, new short[] {251, 262}, new short[] {252, 262}, new short[] {253, 262}, new short[] {254, 262},
            new short[] {255, 262}, new short[] {0, 263}, new short[] {1, 263}, new short[] {2, 263}, new short[] {3, 263}, new short[] {4, 263},
            new short[] {5, 1287}, new short[] {6, 1287}, new short[] {7, 1287}, new short[] {8, 1287}, new short[] {9, 1287}, new short[] {10, 1287},
            new short[] {11, 1287}, new short[] {12, 1287}, new short[] {13, 1287}, new short[] {14, 1287}, new short[] {15, 1287}, new short[] {16, 1287},
            new short[] {17, 1287}, new short[] {18, 1287}, new short[] {19, 263}, new short[] {20, 263}, new short[] {21, 263},
        };

        // The Static a fresh save carries for one challenge id
        // (262 for ids the fresh table does not list). Used when
        // the editor adds a challenge record the save lacks, so
        // the new record matches the game's own table.
        public static short FreshChallengeStatic(int id)
        {
            foreach (var record in ChallengeRecords)
            {
                if (record[0] == id)
                {
                    return record[1];
                }
            }

            return 262;
        }

        public static Bl1SaveGame Create(string classPath)
        {
            var save = new Bl1SaveGame
            {
                Revision = 39,
                PlayerClass = classPath,
                Level = 1,
                Experience = 0,
                SkillPoints = 0,
                Unknown1 = 0,
                Cash = 0,
                FinishedPlaythrough1 = 0,
                BackpackSize = 12,
                EquipSlots = 2,
                TotalPlayTime = 0,
                LastPlayedDate = DateTime.Now.ToString("yyyyMMddHHmmss"),
                CharacterName = ShortClassName(classPath),
                Head = 1,
                CurrentLocation = "Fyrestone",
                SaveNumber = 1,
                EnhancedUnknown2 = new byte[85],
                EnhancedTrailing = new byte[80],
            };
            save.Colors[0] = unchecked((int)0xFFCC4D40);
            save.Colors[1] = unchecked((int)0xFF111111);
            save.Colors[2] = unchecked((int)0xFF111111);
            save.SaveInfo[3] = unchecked((int)0xAF271334);
            save.SaveInfo[4] = 2;
            save.SaveInfo2[0] = 39;
            save.SaveInfo2[1] = 1;

            save.Skills.Add(Proficiency("Skill_PistolProficiency"));
            save.Skills.Add(Proficiency(ClassProficiency(classPath)));

            foreach (var pool in StarterPools(classPath))
            {
                save.AmmoPools.Add(pool);
            }

            save.Weapons.Add(ClassStarterWeapon(classPath));
            save.Weapons.Add(Swatter());
            save.Weapons.Add(TorgueRepeater());

            save.ChallengeBlockId = 3;
            foreach (var record in ChallengeRecords)
            {
                save.Challenges.Add(new Bl1Challenge
                {
                    Id = (byte)record[0],
                    Static = record[1],
                    Value = 0,
                });
            }

            save.Locations.Add("Fyrestone");

            var mordecai = classPath.IndexOf("mordecai", StringComparison.OrdinalIgnoreCase) >= 0;
            for (var i = 0; i < 3; i++)
            {
                var list = new Bl1QuestList
                {
                    Index = mordecai == true ? 0 : i,
                    CurrentQuest = "Z0_Missions.Missions.M_IntroStateSaver",
                };
                list.Quests.Add(new Bl1Quest
                {
                    Name = "Z0_Missions.Missions.M_IntroStateSaver",
                    Progress = 2,
                });
                save.QuestLists.Add(list);
            }

            var echoes = new Bl1EchoList { Index = 0 };
            echoes.Echoes.Add(new Bl1Echo { Name = "Z0_Echos.VoG.Z0E_VoG_FyrestoneCustom01" });
            save.EchoLists.Add(echoes);

            save.DlcSections.Add(new Bl1DlcSection
            {
                Id = Bl1DlcSection.BankSectionId,
                BankFlag = 2,
                BankSize = 12,
                BankEntryCount = 0,
            });
            save.DlcSections.Add(new Bl1DlcSection
            {
                Id = Bl1DlcSection.FlagsSectionId,
                FlagValues = new int[4],
            });
            save.DlcSections.Add(new Bl1DlcSection
            {
                Id = Bl1DlcSection.Section3Id,
                Section3Flag = 1,
            });
            save.DlcSections.Add(new Bl1DlcSection
            {
                Id = Bl1DlcSection.SecondaryInventorySectionId,
                SecondaryFlag = 3,
            });
            var unknown = new byte[16];
            new Random().NextBytes(unknown);
            save.DlcSections.Add(new Bl1DlcSection
            {
                Id = 0xFF052012,
                Remainder = unknown,
            });

            return save;
        }

        private static string ShortClassName(string classPath)
        {
            if (classPath.IndexOf("Roland", StringComparison.OrdinalIgnoreCase) >= 0) return "Roland";
            if (classPath.IndexOf("Mordecai", StringComparison.OrdinalIgnoreCase) >= 0) return "Mordecai";
            if (classPath.IndexOf("Brick", StringComparison.OrdinalIgnoreCase) >= 0) return "Brick";
            if (classPath.IndexOf("Lilith", StringComparison.OrdinalIgnoreCase) >= 0) return "Lilith";
            return "Vault Hunter";
        }

        private static string ClassProficiency(string classPath)
        {
            if (classPath.IndexOf("Roland", StringComparison.OrdinalIgnoreCase) >= 0) return "Skill_CombatRifleProficiency";
            if (classPath.IndexOf("Brick", StringComparison.OrdinalIgnoreCase) >= 0) return "Skill_ShotgunProficiency";
            if (classPath.IndexOf("Lilith", StringComparison.OrdinalIgnoreCase) >= 0) return "Skill_SMGProficiency";
            return "Skill_SniperRifleProficiency";
        }

        private static Bl1Skill Proficiency(string name)
        {
            return new Bl1Skill
            {
                Name = "gd_skills_common.WeaponProficiencySkills." + name,
                Level = 0,
                Experience = 0,
                InUse = -1,
            };
        }

        private static IEnumerable<Bl1AmmoPool> StarterPools(string classPath)
        {
            if (classPath.IndexOf("Roland", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                yield return Pool("Ammo_Combat_Rifle", 160f);
            }
            else if (classPath.IndexOf("Brick", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                yield return Pool("Ammo_Combat_Shotgun", 80f);
            }
            else if (classPath.IndexOf("Lilith", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                yield return Pool("Ammo_Patrol_SMG", 320f);
            }
            else
            {
                yield return Pool("Ammo_Sniper_Rifle", 48f);
            }

            yield return Pool("Ammo_Repeater_Pistol", 200f);
        }

        private static Bl1AmmoPool Pool(string name, float remaining)
        {
            return new Bl1AmmoPool
            {
                Resource = "d_resources.AmmoResources." + name,
                Pool = "d_resourcepools.AmmoPools." + name + "_Pool",
                Remaining = remaining,
                SduLevel = 0,
            };
        }

        private static Bl1Weapon ClassStarterWeapon(string classPath)
        {
            if (classPath.IndexOf("Roland", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Weapon(1, new[]
                {
                    "gd_itemgrades.StarterGear.ItemGrade_StarterGear",
                    "gd_manufacturers.Manufacturers.Vladof",
                    "gd_weap_support_machinegun.A_Weapon.WeaponType_support_machinegun",
                    "gd_weap_combat_rifle.Body.body1",
                    "gd_weap_combat_rifle.Grip.grip2",
                    "gd_weap_support_machinegun.mag.mag2",
                    "gd_weap_combat_rifle.Barrel.barrel1_starter",
                    "gd_weap_support_machinegun.Sight.sight_none",
                    "gd_weap_combat_rifle.Stock.stock2",
                    "None",
                    "None",
                    "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Vladof_0_starter",
                    "gd_weap_names_shared.Prefix_Starter.Prefix__BrickPistol_Rusty",
                    "gd_weap_support_machinegun.Title.Title__MachineGun",
                });
            }

            if (classPath.IndexOf("Brick", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Weapon(1, new[]
                {
                    "gd_itemgrades.StarterGear.ItemGrade_StarterGear",
                    "gd_manufacturers.Manufacturers.Vladof",
                    "gd_weap_combat_shotgun.A_Weapon.WeaponType_combat_shotgun",
                    "gd_weap_combat_shotgun.Body.body1",
                    "gd_weap_combat_shotgun.Grip.grip3a",
                    "gd_weap_combat_shotgun.mag.mag1",
                    "gd_weap_combat_shotgun.Barrel.barrel2",
                    "gd_weap_combat_shotgun.Sight.sightnone",
                    "gd_weap_combat_shotgun.Stock.stock_none",
                    "None",
                    "None",
                    "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Vladof_0_starter",
                    "gd_weap_names_shared.Prefix_Starter.Prefix__BrickShotgun_Busted",
                    "gd_weap_combat_shotgun.Title.Title__Shotgun",
                });
            }

            if (classPath.IndexOf("Lilith", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Weapon(1, new[]
                {
                    "gd_itemgrades.StarterGear.ItemGrade_StarterGear",
                    "gd_manufacturers.Manufacturers.Dahl",
                    "gd_weap_patrol_smg.A_Weapon.WeaponType_patrol_smg",
                    "gd_weap_patrol_smg.Body.body3",
                    "gd_weap_patrol_smg.Grip.grip1",
                    "gd_weap_patrol_smg.mag.mag2",
                    "gd_weap_patrol_smg.Barrel.barrel1",
                    "gd_weap_patrol_smg.Sight.sight_none",
                    "gd_weap_patrol_smg.Stock.stock1",
                    "None",
                    "gd_weap_patrol_smg.acc.acc_none",
                    "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Dahl_0_starter",
                    "gd_weap_names_shared.Prefix_Starter.Prefix__LilithSMG_Simple",
                    "gd_weap_patrol_smg.Title.Title__SMG",
                });
            }

            return Weapon(1, new[]
            {
                "gd_itemgrades.StarterGear.ItemGrade_StarterGear",
                "gd_manufacturers.Manufacturers.Jakobs",
                "gd_weap_sniper_rifle.A_Weapon.WeaponType_sniper_rifle",
                "gd_weap_sniper_rifle.Body.body1",
                "gd_weap_sniper_rifle.Grip.grip4",
                "gd_weap_sniper_rifle.mag.mag1",
                "gd_weap_sniper_rifle.Barrel.barrel2",
                "gd_weap_sniper_rifle.Sight.sight1",
                "gd_weap_sniper_rifle.Stock.stock1",
                "None",
                "None",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Jakobs_0_starter",
                "gd_weap_names_shared.Prefix_Starter.Prefix__MordecaiSniper_Old",
                "gd_weap_sniper_rifle.Title.Title__SniperRifle",
            });
        }

        private static Bl1Weapon Swatter()
        {
            return Weapon(2, new[]
            {
                "gd_customweapons.Custom_Starters.CustomWeap_repeater_starter_accurate",
                "gd_manufacturers.Manufacturers.Hyperion",
                "gd_weap_repeater_pistol.A_Weapon.WeaponType_repeater_pistol",
                "gd_weap_repeater_pistol.Body.body1",
                "gd_weap_repeater_pistol.Grip.grip5",
                "gd_weap_repeater_pistol.mag.mag1",
                "gd_weap_repeater_pistol.Barrel.barrel3",
                "gd_weap_repeater_pistol.Sight.sight2",
                "None",
                "gd_weap_repeater_pistol.Action.action2",
                "gd_weap_repeater_pistol.acc.acc_none",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Hyperion_0_starter",
                "None",
                "gd_weap_repeater_pistol.Title.Title_Accuracy1_Swatter",
            });
        }

        private static Bl1Weapon TorgueRepeater()
        {
            var weapon = Weapon(0, new[]
            {
                "gd_customweapons.Custom_Starters.CustomWeap_repeater_starter_strong",
                "gd_manufacturers.Manufacturers.Torgue",
                "gd_weap_repeater_pistol.A_Weapon.WeaponType_repeater_pistol",
                "gd_weap_repeater_pistol.Body.body2",
                "gd_weap_repeater_pistol.Grip.grip4",
                "gd_weap_repeater_pistol.mag.mag1",
                "gd_weap_repeater_pistol.Barrel.barrel2",
                "gd_weap_repeater_pistol.Sight.sight_none",
                "None",
                "gd_weap_repeater_pistol.Action.action1",
                "gd_weap_repeater_pistol.acc.acc_none",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Torgue_0_starter",
                "None",
                "gd_weap_repeater_pistol.Title.Title__Repeater",
            });
            weapon.AmmoOrQuantity = 12;
            return weapon;
        }

        private static Bl1Weapon Weapon(int equipSlot, string[] parts)
        {
            var weapon = new Bl1Weapon { EquipSlot = equipSlot };
            Array.Copy(parts, weapon.Parts, parts.Length);
            return weapon;
        }
    }
}
