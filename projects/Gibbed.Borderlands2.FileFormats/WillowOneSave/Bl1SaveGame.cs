// Borderlands 1 save model (TJRitz fork, BL1 phase 1).
//
// Mirrors the WSG v2 layout fingerprinted in
// ~/workspace/borderlands-editor/bl1-format-fingerprint.md and
// bl1-enhanced-fingerprint.md: revision 35 = original 2009 GOTY,
// revision >= 39 = GOTY Enhanced. Fields whose semantics are
// unknown are preserved verbatim (SaveInfo, the two Enhanced
// boolean arrays, DLC section remainders, quest-list indices) —
// the writer never "fixes" or synthesizes them.

using System.Collections.Generic;

namespace Gibbed.Borderlands2.FileFormats.WillowOneSave
{
    public class Bl1SaveGame
    {
        public const int EnhancedRevision = 39;

        public int Revision;
        public string PlayerClass;
        public int Level;
        public int Experience;
        public int SkillPoints;
        public int Unknown1;
        public int Cash;
        public int FinishedPlaythrough1;

        public List<Bl1Skill> Skills = new List<Bl1Skill>();
        public int[] Vehicle = new int[4];
        public List<Bl1AmmoPool> AmmoPools = new List<Bl1AmmoPool>();

        // Unified inventory: primary-pack and DLC Section-4
        // objects merge here on read; the writer re-splits them
        // by the game's rule (level-override or DLC-grade
        // objects live in Section 4).
        public List<Bl1Item> Items = new List<Bl1Item>();
        public List<Bl1Weapon> Weapons = new List<Bl1Weapon>();

        public int BackpackSize;
        public int EquipSlots;

        public int ChallengeBlockId;
        public List<Bl1Challenge> Challenges = new List<Bl1Challenge>();

        public List<string> Locations = new List<string>();
        public string CurrentLocation;

        public int[] SaveInfo = new int[5];
        public int SaveNumber;
        public int[] SaveInfo2 = new int[2];

        public List<Bl1QuestList> QuestLists = new List<Bl1QuestList>();

        public int TotalPlayTime;
        public string LastPlayedDate;
        public string CharacterName;
        public int[] Colors = new int[3];
        public int Head;

        // Enhanced only: 85-byte boolean array, verbatim.
        public byte[] EnhancedUnknown2;

        public List<int> PromoCodesUsed = new List<int>();
        public List<int> PromoCodesRequiringNotification = new List<int>();

        public List<Bl1EchoList> EchoLists = new List<Bl1EchoList>();

        public List<Bl1DlcSection> DlcSections = new List<Bl1DlcSection>();

        // Enhanced only: trailing bytes to EOF (80-byte boolean
        // array in samples), verbatim.
        public byte[] EnhancedTrailing;

        public bool IsEnhanced
        {
            get { return this.Revision >= EnhancedRevision; }
        }
    }

    public class Bl1Skill
    {
        public string Name;
        public int Level;
        public int Experience;
        public int InUse;
    }

    public class Bl1AmmoPool
    {
        public string Resource;
        public string Pool;
        public float Remaining;
        public int SduLevel;
    }

    // Shared object values: after the part strings, every BL1
    // weapon/item carries ammo-or-quantity, a packed
    // quality/level-index u32, an equip slot, and (Enhanced
    // only) junk + locked flags.
    public abstract class Bl1Object
    {
        public int AmmoOrQuantity;
        public int Quality;     // packed low 16 bits, 0-5
        public int LevelIndex;  // packed high 16 bits; requirement = LevelIndex - 2 (0 = none)
        public int EquipSlot;   // 0 = backpack; weapons 1-4, items 1 = equipped
        public int Junk;        // Enhanced only (star/junk toggle)
        public int Locked;      // Enhanced only

        public int LevelRequirement
        {
            get { return this.LevelIndex == 0 ? 0 : this.LevelIndex - 2; }
        }
    }

    public class Bl1Weapon : Bl1Object
    {
        // Grade, Manufacturer, Type, Body, Grip, Magazine,
        // Barrel, Sight, Stock, Action, Accessory, Material,
        // Prefix, Title.
        public string[] Parts = new string[14];

        public string Grade { get { return this.Parts[0]; } set { this.Parts[0] = value; } }
        public string Manufacturer { get { return this.Parts[1]; } set { this.Parts[1] = value; } }
        public string Type { get { return this.Parts[2]; } set { this.Parts[2] = value; } }
        public string Body { get { return this.Parts[3]; } set { this.Parts[3] = value; } }
        public string Grip { get { return this.Parts[4]; } set { this.Parts[4] = value; } }
        public string Magazine { get { return this.Parts[5]; } set { this.Parts[5] = value; } }
        public string Barrel { get { return this.Parts[6]; } set { this.Parts[6] = value; } }
        public string Sight { get { return this.Parts[7]; } set { this.Parts[7] = value; } }
        public string Stock { get { return this.Parts[8]; } set { this.Parts[8] = value; } }
        public string Action { get { return this.Parts[9]; } set { this.Parts[9] = value; } }
        public string Accessory { get { return this.Parts[10]; } set { this.Parts[10] = value; } }
        public string Material { get { return this.Parts[11]; } set { this.Parts[11] = value; } }
        public string Prefix { get { return this.Parts[12]; } set { this.Parts[12] = value; } }
        public string Title { get { return this.Parts[13]; } set { this.Parts[13] = value; } }
    }

    public class Bl1Item : Bl1Object
    {
        // Grade, Type, Body, LeftSide, RightSide, Material,
        // Manufacturer, Prefix, Title.
        public string[] Parts = new string[9];

        public string Grade { get { return this.Parts[0]; } set { this.Parts[0] = value; } }
        public string Type { get { return this.Parts[1]; } set { this.Parts[1] = value; } }
        public string Body { get { return this.Parts[2]; } set { this.Parts[2] = value; } }
        public string LeftSide { get { return this.Parts[3]; } set { this.Parts[3] = value; } }
        public string RightSide { get { return this.Parts[4]; } set { this.Parts[4] = value; } }
        public string Material { get { return this.Parts[5]; } set { this.Parts[5] = value; } }
        public string Manufacturer { get { return this.Parts[6]; } set { this.Parts[6] = value; } }
        public string Prefix { get { return this.Parts[7]; } set { this.Parts[7] = value; } }
        public string Title { get { return this.Parts[8]; } set { this.Parts[8] = value; } }
    }

    // One challenge record: Byte Id + Int16 Static + Int32
    // Value (7 bytes). The split matters: a record the old
    // short+byte read called "1621" is challenge 85 ("Shots
    // Fired") variant 6. Static distinguishes the variant
    // records that share one challenge id.
    public class Bl1Challenge
    {
        public byte Id;
        public short Static;
        public int Value;
    }

    public class Bl1QuestList
    {
        public int Index;
        public string CurrentQuest;
        public List<Bl1Quest> Quests = new List<Bl1Quest>();
    }

    public class Bl1Quest
    {
        public string Name;
        public int Progress;
        public int Dlc1;
        public int Dlc2;
        public List<Bl1QuestObjective> Objectives = new List<Bl1QuestObjective>();
    }

    public class Bl1QuestObjective
    {
        public string Description;
        public int Progress;
    }

    public class Bl1EchoList
    {
        public int Index;
        public List<Bl1Echo> Echoes = new List<Bl1Echo>();
    }

    public class Bl1Echo
    {
        public string Name;
        public int Dlc1;
        public int Dlc2;
    }

    // One DLC-block section. The four known ids are decoded;
    // anything past the decoded fields (and whole unknown
    // sections) rides in Remainder verbatim.
    // One Moxxi's Underdome bank entry. Part slots use the
    // bank's own order (manufacturer third), which differs
    // from backpack order; the conversion helpers map
    // between the two. "None" marks an empty slot.
    public class Bl1BankEntry
    {
        public const int WeaponTypeId = 1;
        public const int ItemTypeId = 2;

        public int TypeId;
        public string[] Parts;
        public int Quality;
        public int LevelIndex;
        public int EquipSlot;
        public int Marker;   // footer byte the game writes as 1
        public int Junk;     // Enhanced only
        public int Locked;   // Enhanced only
        public int Quantity; // weapons: ammo; items: quantity byte

        public bool IsWeapon
        {
            get { return this.TypeId == WeaponTypeId; }
        }

        public int LevelRequirement
        {
            get { return this.LevelIndex == 0 ? 0 : this.LevelIndex - 2; }
        }

        public Bl1Weapon ToWeapon()
        {
            var weapon = new Bl1Weapon();
            weapon.Parts[0] = this.Parts[0];
            weapon.Parts[1] = this.Parts[2];
            weapon.Parts[2] = this.Parts[1];
            for (var i = 3; i < 14; i++)
            {
                weapon.Parts[i] = this.Parts[i];
            }

            weapon.AmmoOrQuantity = this.Quantity;
            weapon.Quality = this.Quality;
            weapon.LevelIndex = this.LevelIndex;
            weapon.EquipSlot = 0;
            weapon.Junk = this.Junk;
            weapon.Locked = this.Locked;
            return weapon;
        }

        public Bl1Item ToItem()
        {
            var item = new Bl1Item();
            item.Parts[0] = this.Parts[0];
            item.Parts[1] = this.Parts[1];
            item.Parts[2] = this.Parts[3];
            item.Parts[3] = this.Parts[4];
            item.Parts[4] = this.Parts[5];
            item.Parts[5] = this.Parts[6];
            item.Parts[6] = this.Parts[2];
            item.Parts[7] = this.Parts[7];
            item.Parts[8] = this.Parts[8];
            item.AmmoOrQuantity = this.Quantity;
            item.Quality = this.Quality;
            item.LevelIndex = this.LevelIndex;
            item.EquipSlot = 0;
            item.Junk = this.Junk;
            item.Locked = this.Locked;
            return item;
        }

        public static Bl1BankEntry FromWeapon(Bl1Weapon weapon)
        {
            var entry = new Bl1BankEntry
            {
                TypeId = WeaponTypeId,
                Parts = new string[14],
                Quality = weapon.Quality,
                LevelIndex = weapon.LevelIndex,
                EquipSlot = 0,
                Marker = 1,
                Junk = weapon.Junk,
                Locked = weapon.Locked,
                Quantity = weapon.AmmoOrQuantity,
            };
            entry.Parts[0] = weapon.Parts[0];
            entry.Parts[1] = weapon.Parts[2];
            entry.Parts[2] = weapon.Parts[1];
            for (var i = 3; i < 14; i++)
            {
                entry.Parts[i] = weapon.Parts[i];
            }

            return entry;
        }

        public static Bl1BankEntry FromItem(Bl1Item item)
        {
            var entry = new Bl1BankEntry
            {
                TypeId = ItemTypeId,
                Parts = new string[9],
                Quality = item.Quality,
                LevelIndex = item.LevelIndex,
                EquipSlot = 0,
                Marker = 1,
                Junk = item.Junk,
                Locked = item.Locked,
                Quantity = item.AmmoOrQuantity,
            };
            entry.Parts[0] = item.Parts[0];
            entry.Parts[1] = item.Parts[1];
            entry.Parts[2] = item.Parts[6];
            entry.Parts[3] = item.Parts[2];
            entry.Parts[4] = item.Parts[3];
            entry.Parts[5] = item.Parts[4];
            entry.Parts[6] = item.Parts[5];
            entry.Parts[7] = item.Parts[7];
            entry.Parts[8] = item.Parts[8];
            return entry;
        }
    }

    public class Bl1DlcSection
    {
        public const uint BankSectionId = 0x43211234;
        public const uint FlagsSectionId = 0x02151984;
        public const uint Section3Id = 0x32235947;
        public const uint SecondaryInventorySectionId = 0x234BA901;

        public uint Id;
        public byte[] Remainder = new byte[0];

        // Bank (0x43211234): flag byte, bank size, entry count,
        // then the entries. Proven on game-written bank data
        // from both editions (2026-12-05): Enhanced 81 entries
        // and original 42 entries parse and re-serialize
        // byte-identically. BankEntries stays null when the
        // strict parse fails, and the raw bytes ride in
        // Remainder instead (fail closed, never corrupt).
        public byte BankFlag;
        public int BankSize;
        public int BankEntryCount;
        public System.Collections.Generic.List<Bl1BankEntry> BankEntries;

        // Flags (0x02151984): four i32s.
        public int[] FlagValues;

        // Section 3 (0x32235947): one flag byte.
        public byte Section3Flag;

        // Secondary inventory (0x234BA901): flag byte; the
        // objects themselves merge into Bl1SaveGame.Items /
        // Weapons on read and re-split on write.
        public byte SecondaryFlag;
    }
}
