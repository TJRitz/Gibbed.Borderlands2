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

    public class Bl1Challenge
    {
        public short Id;
        public byte Type;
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
    public class Bl1DlcSection
    {
        public const uint BankSectionId = 0x43211234;
        public const uint FlagsSectionId = 0x02151984;
        public const uint Section3Id = 0x32235947;
        public const uint SecondaryInventorySectionId = 0x234BA901;

        public uint Id;
        public byte[] Remainder = new byte[0];

        // Bank (0x43211234): flag byte, bank size, entry count.
        // Entry bytes stay in Remainder until a game-written
        // bank sample proves the entry codec (BL1-4 gate).
        public byte BankFlag;
        public int BankSize;
        public int BankEntryCount;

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
