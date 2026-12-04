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
        private static readonly short[] ChallengeIds =
        {
            1621, 1622, 1623, 1624, 1625, 1626, 1627, 1629, 1630, 1679,
            1680, 1681, 1682, 1683, 1684, 1685, 1686, 1687, 1688, 1689,
            1690, 1691, 1692, 1631, 1632, 1633, 1634, 1635, 1636, 1637,
            1638, 1639, 1640, 1641, 1740, 1642, 1643, 1644, 1645, 1646,
            1714, 1647, 1648, 1649, 1650, 1651, 1652, 1653, 1654, 1655,
            1656, 1657, 1658, 1675, 1676, 1693, 1694, 1695, 1696, 1702,
            1659, 1660, 1661, 1662, 1663, 1664, 1665, 1666, 1667, 1668,
            1669, 1670, 1671, 1672, 1673, 1674, 1677, 1678, 1697, 1698,
            1699, 1700, 1701, 1703, 1704, 1705, 1706, 1707, 1708, 1709,
            1710, 1711, 1712, 1713, 1719, 1715, 1716, 1717, 1720, 1721,
            1722, 1723, 1724, 1725, 1726, 1727, 1728, 1729, 1730, 1731,
            1732, 1733, 1734, 1735, 1739, 1736, 1737, 1738, 1741, 1742,
            1743, 1744, 1745, 1746, 1747, 1748, 1749, 1750, 1751, 1752,
            1753, 1754, 1755, 1756, 1757, 1758, 1759, 1760, 1761, 1762,
            1763, 1764, 1765, 1766, 1767, 1768, 1769, 1770, 1771, 1772,
            1773, 1774, 1775, 1776, 1777, 1778, 1779, 1780, 1781, 1782,
            1783, 1784, 1785, 1786, 1787, 1788, 1789, 1790, 1791, 1792,
            1793, 1794, 1795, 1796, 1797, 1798, 1799, 1800, 1801, 1802,
            1803, 1804, 1805, 1806, 1807, 1808, 1809, 1810, 1811, 1812,
            1813,
        };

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
            foreach (var id in ChallengeIds)
            {
                save.Challenges.Add(new Bl1Challenge
                {
                    Id = id,
                    Type = id >= 1797 && id <= 1810 ? (byte)5 : (byte)1,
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
