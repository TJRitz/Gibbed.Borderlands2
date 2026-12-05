// Borderlands 1 .sav reader/writer (TJRitz fork, BL1 phase 1).
//
// Port of the Python codec proven byte-identical on all twelve
// samples (bl1_roundtrip.py / bl1_roundtrip_enhanced.py):
// WSG v2, no in-file checksum, revision-branched Enhanced
// fields, WT inventory split rule on write. Detection is
// strict: magic + version + PLYR + a full parse that lands
// exactly on EOF (original) or EOF-after-trailing (Enhanced).

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Gibbed.Borderlands2.FileFormats.WillowOneSave
{
    public static class Bl1SaveFile
    {
        public static bool IsBl1Save(byte[] data)
        {
            if (data == null || data.Length < 15)
            {
                return false;
            }

            if (data[0] != (byte)'W' || data[1] != (byte)'S' || data[2] != (byte)'G')
            {
                return false;
            }

            // Version 2 little-endian, or byte-swapped (console).
            var versionLe = BitConverter.ToInt32(data, 3);
            var versionBe = (data[3] << 24) | (data[4] << 16) | (data[5] << 8) | data[6];
            if (versionLe != 2 && versionBe != 2)
            {
                return false;
            }

            return data[7] == (byte)'P' && data[8] == (byte)'L' &&
                   data[9] == (byte)'Y' && data[10] == (byte)'R';
        }

        public static Bl1SaveGame Deserialize(Stream stream)
        {
            var data = ReadAll(stream);
            var reader = new Reader(data);
            var save = new Bl1SaveGame();

            var magic = reader.ReadBytes(3);
            if (magic[0] != (byte)'W' || magic[1] != (byte)'S' || magic[2] != (byte)'G')
            {
                throw new SaveFormatException("not a Borderlands 1 save (bad magic)");
            }

            var version = reader.ReadInt32();
            if (version != 2)
            {
                // Byte-swapped version means a big-endian console save.
                reader.BigEndian = true;
                version = (data[3] << 24) | (data[4] << 16) | (data[5] << 8) | data[6];
                if (version != 2)
                {
                    throw new SaveFormatException("unsupported Borderlands 1 save version " + version);
                }
            }

            var plyr = reader.ReadBytes(4);
            if (plyr[0] != (byte)'P' || plyr[1] != (byte)'L' || plyr[2] != (byte)'Y' || plyr[3] != (byte)'R')
            {
                throw new SaveFormatException("not a Borderlands 1 save (bad PLYR tag)");
            }

            save.Revision = reader.ReadInt32();
            var enhanced = save.IsEnhanced;

            save.PlayerClass = reader.ReadString();
            save.Level = reader.ReadInt32();
            save.Experience = reader.ReadInt32();
            save.SkillPoints = reader.ReadInt32();
            save.Unknown1 = reader.ReadInt32();
            save.Cash = reader.ReadInt32();
            save.FinishedPlaythrough1 = reader.ReadInt32();

            var skillCount = reader.ReadCount("skills");
            for (var i = 0; i < skillCount; i++)
            {
                save.Skills.Add(new Bl1Skill
                {
                    Name = reader.ReadString(),
                    Level = reader.ReadInt32(),
                    Experience = reader.ReadInt32(),
                    InUse = reader.ReadInt32(),
                });
            }

            for (var i = 0; i < 4; i++)
            {
                save.Vehicle[i] = reader.ReadInt32();
            }

            var poolCount = reader.ReadCount("ammo pools");
            for (var i = 0; i < poolCount; i++)
            {
                save.AmmoPools.Add(new Bl1AmmoPool
                {
                    Resource = reader.ReadString(),
                    Pool = reader.ReadString(),
                    Remaining = reader.ReadSingle(),
                    SduLevel = reader.ReadInt32(),
                });
            }

            var itemCount = reader.ReadCount("items");
            for (var i = 0; i < itemCount; i++)
            {
                save.Items.Add(ReadItem(reader, enhanced));
            }

            save.BackpackSize = reader.ReadInt32();
            save.EquipSlots = reader.ReadInt32();

            var weaponCount = reader.ReadCount("weapons");
            for (var i = 0; i < weaponCount; i++)
            {
                save.Weapons.Add(ReadWeapon(reader, enhanced));
            }

            var challengeBlockLength = reader.ReadInt32();
            var challengeBlock = reader.ReadBytes(challengeBlockLength);
            var challengeReader = new Reader(challengeBlock) { BigEndian = reader.BigEndian };
            save.ChallengeBlockId = challengeReader.ReadInt32();
            challengeReader.ReadInt32(); // data length (count*7+2), recomputed on write
            var challengeCount = challengeReader.ReadInt16();
            for (var i = 0; i < challengeCount; i++)
            {
                save.Challenges.Add(new Bl1Challenge
                {
                    Id = challengeReader.ReadByte(),
                    Static = challengeReader.ReadInt16(),
                    Value = challengeReader.ReadInt32(),
                });
            }

            var locationCount = reader.ReadCount("locations");
            for (var i = 0; i < locationCount; i++)
            {
                save.Locations.Add(reader.ReadString());
            }

            save.CurrentLocation = reader.ReadString();

            for (var i = 0; i < 5; i++)
            {
                save.SaveInfo[i] = reader.ReadInt32();
            }

            save.SaveNumber = reader.ReadInt32();
            for (var i = 0; i < 2; i++)
            {
                save.SaveInfo2[i] = reader.ReadInt32();
            }

            var questListCount = reader.ReadCount("quest lists");
            for (var i = 0; i < questListCount; i++)
            {
                var list = new Bl1QuestList
                {
                    Index = reader.ReadInt32(),
                    CurrentQuest = reader.ReadString(),
                };
                var questCount = reader.ReadCount("quests");
                for (var q = 0; q < questCount; q++)
                {
                    var quest = new Bl1Quest
                    {
                        Name = reader.ReadString(),
                        Progress = reader.ReadInt32(),
                        Dlc1 = reader.ReadInt32(),
                        Dlc2 = reader.ReadInt32(),
                    };
                    var objectiveCount = reader.ReadCount("quest objectives");
                    for (var o = 0; o < objectiveCount; o++)
                    {
                        quest.Objectives.Add(new Bl1QuestObjective
                        {
                            Description = reader.ReadString(),
                            Progress = reader.ReadInt32(),
                        });
                    }

                    list.Quests.Add(quest);
                }

                save.QuestLists.Add(list);
            }

            save.TotalPlayTime = reader.ReadInt32();
            save.LastPlayedDate = reader.ReadString();
            save.CharacterName = reader.ReadString();
            for (var i = 0; i < 3; i++)
            {
                save.Colors[i] = reader.ReadInt32();
            }

            save.Head = reader.ReadInt32();

            if (enhanced == true)
            {
                save.EnhancedUnknown2 = reader.ReadBytes(85);
            }

            save.PromoCodesUsed = ReadInt32List(reader);
            save.PromoCodesRequiringNotification = ReadInt32List(reader);

            var echoListCount = reader.ReadCount("echo lists");
            for (var i = 0; i < echoListCount; i++)
            {
                var list = new Bl1EchoList { Index = reader.ReadInt32() };
                var echoCount = reader.ReadCount("echoes");
                for (var e = 0; e < echoCount; e++)
                {
                    list.Echoes.Add(new Bl1Echo
                    {
                        Name = reader.ReadString(),
                        Dlc1 = reader.ReadInt32(),
                        Dlc2 = reader.ReadInt32(),
                    });
                }

                save.EchoLists.Add(list);
            }

            var dlcSize = reader.ReadInt32();
            var dlcBlock = reader.ReadBytes(dlcSize);
            ReadDlcSections(save, dlcBlock, reader.BigEndian, enhanced);

            if (enhanced == true)
            {
                save.EnhancedTrailing = reader.ReadRemaining();
            }
            else if (reader.Position != data.Length)
            {
                throw new SaveFormatException("Borderlands 1 save has trailing bytes at revision " + save.Revision);
            }

            return save;
        }

        public static void Serialize(Stream stream, Bl1SaveGame save)
        {
            var writer = new Writer();
            var enhanced = save.IsEnhanced;

            writer.WriteBytes(new[] { (byte)'W', (byte)'S', (byte)'G' });
            writer.WriteInt32(2);
            writer.WriteBytes(new[] { (byte)'P', (byte)'L', (byte)'Y', (byte)'R' });
            writer.WriteInt32(save.Revision);

            writer.WriteString(save.PlayerClass);
            writer.WriteInt32(save.Level);
            writer.WriteInt32(save.Experience);
            writer.WriteInt32(save.SkillPoints);
            writer.WriteInt32(save.Unknown1);
            writer.WriteInt32(save.Cash);
            writer.WriteInt32(save.FinishedPlaythrough1);

            writer.WriteInt32(save.Skills.Count);
            foreach (var skill in save.Skills)
            {
                writer.WriteString(skill.Name);
                writer.WriteInt32(skill.Level);
                writer.WriteInt32(skill.Experience);
                writer.WriteInt32(skill.InUse);
            }

            foreach (var value in save.Vehicle)
            {
                writer.WriteInt32(value);
            }

            writer.WriteInt32(save.AmmoPools.Count);
            foreach (var pool in save.AmmoPools)
            {
                writer.WriteString(pool.Resource);
                writer.WriteString(pool.Pool);
                writer.WriteSingle(pool.Remaining);
                writer.WriteInt32(pool.SduLevel);
            }

            // Inventory split (the game's rule, measured from
            // WillowTree's footprint): when a secondary-inventory
            // section exists and is active, level-override and
            // DLC-grade objects live there; everything else
            // stays in the primary pack.
            var secondary = FindSecondarySection(save);
            var split = secondary != null && secondary.SecondaryFlag != 0;
            var primaryItems = new List<Bl1Item>();
            var secondaryItems = new List<Bl1Item>();
            var primaryWeapons = new List<Bl1Weapon>();
            var secondaryWeapons = new List<Bl1Weapon>();
            foreach (var item in save.Items)
            {
                if (split == true && GoesToSecondary(item) == true)
                {
                    secondaryItems.Add(item);
                }
                else
                {
                    primaryItems.Add(item);
                }
            }

            foreach (var weapon in save.Weapons)
            {
                if (split == true && GoesToSecondary(weapon) == true)
                {
                    secondaryWeapons.Add(weapon);
                }
                else
                {
                    primaryWeapons.Add(weapon);
                }
            }

            writer.WriteInt32(primaryItems.Count);
            foreach (var item in primaryItems)
            {
                WriteItem(writer, item, enhanced);
            }

            writer.WriteInt32(save.BackpackSize);
            writer.WriteInt32(save.EquipSlots);

            writer.WriteInt32(primaryWeapons.Count);
            foreach (var weapon in primaryWeapons)
            {
                WriteWeapon(writer, weapon, enhanced);
            }

            writer.WriteInt32(save.Challenges.Count * 7 + 10);
            writer.WriteInt32(save.ChallengeBlockId);
            writer.WriteInt32(save.Challenges.Count * 7 + 2);
            writer.WriteInt16((short)save.Challenges.Count);
            foreach (var challenge in save.Challenges)
            {
                writer.WriteByte(challenge.Id);
                writer.WriteInt16(challenge.Static);
                writer.WriteInt32(challenge.Value);
            }

            writer.WriteInt32(save.Locations.Count);
            foreach (var location in save.Locations)
            {
                writer.WriteString(location);
            }

            writer.WriteString(save.CurrentLocation);

            foreach (var value in save.SaveInfo)
            {
                writer.WriteInt32(value);
            }

            writer.WriteInt32(save.SaveNumber);
            foreach (var value in save.SaveInfo2)
            {
                writer.WriteInt32(value);
            }

            writer.WriteInt32(save.QuestLists.Count);
            foreach (var list in save.QuestLists)
            {
                writer.WriteInt32(list.Index);
                writer.WriteString(list.CurrentQuest);
                writer.WriteInt32(list.Quests.Count);
                foreach (var quest in list.Quests)
                {
                    writer.WriteString(quest.Name);
                    writer.WriteInt32(quest.Progress);
                    writer.WriteInt32(quest.Dlc1);
                    writer.WriteInt32(quest.Dlc2);
                    writer.WriteInt32(quest.Objectives.Count);
                    foreach (var objective in quest.Objectives)
                    {
                        writer.WriteString(objective.Description);
                        writer.WriteInt32(objective.Progress);
                    }
                }
            }

            writer.WriteInt32(save.TotalPlayTime);
            writer.WriteString(save.LastPlayedDate);
            writer.WriteString(save.CharacterName);
            foreach (var color in save.Colors)
            {
                writer.WriteInt32(color);
            }

            writer.WriteInt32(save.Head);

            if (enhanced == true)
            {
                writer.WriteBytes(save.EnhancedUnknown2 ?? new byte[85]);
            }

            WriteInt32List(writer, save.PromoCodesUsed);
            WriteInt32List(writer, save.PromoCodesRequiringNotification);

            writer.WriteInt32(save.EchoLists.Count);
            foreach (var list in save.EchoLists)
            {
                writer.WriteInt32(list.Index);
                writer.WriteInt32(list.Echoes.Count);
                foreach (var echo in list.Echoes)
                {
                    writer.WriteString(echo.Name);
                    writer.WriteInt32(echo.Dlc1);
                    writer.WriteInt32(echo.Dlc2);
                }
            }

            WriteDlcSections(writer, save, secondaryItems, secondaryWeapons, enhanced);

            if (enhanced == true && save.EnhancedTrailing != null)
            {
                writer.WriteBytes(save.EnhancedTrailing);
            }

            var bytes = writer.ToArray();
            stream.Write(bytes, 0, bytes.Length);
        }

        private static bool GoesToSecondary(Bl1Object obj)
        {
            if (obj.LevelIndex != 0)
            {
                return true;
            }

            var grade = obj is Bl1Weapon ? ((Bl1Weapon)obj).Grade : ((Bl1Item)obj).Grade;
            return grade != null && grade.StartsWith("dlc", StringComparison.OrdinalIgnoreCase);
        }

        private static Bl1DlcSection FindSecondarySection(Bl1SaveGame save)
        {
            foreach (var section in save.DlcSections)
            {
                if (section.Id == Bl1DlcSection.SecondaryInventorySectionId)
                {
                    return section;
                }
            }

            return null;
        }

        private static void ReadDlcSections(Bl1SaveGame save, byte[] block, bool bigEndian, bool enhanced)
        {
            var reader = new Reader(block) { BigEndian = bigEndian };
            while (reader.Position < block.Length)
            {
                var section = new Bl1DlcSection { Id = reader.ReadUInt32() };
                var length = reader.ReadInt32();
                var start = reader.Position;
                var end = start + length;
                if (length < 0 || end > block.Length)
                {
                    throw new SaveFormatException("Borderlands 1 DLC section length out of range");
                }

                if (section.Id == Bl1DlcSection.BankSectionId)
                {
                    section.BankFlag = reader.ReadByte();
                    section.BankSize = reader.ReadInt32();
                    section.BankEntryCount = reader.ReadInt32();
                    section.BankEntries = TryReadBankEntries(reader, section.BankEntryCount, end, enhanced);
                }
                else if (section.Id == Bl1DlcSection.FlagsSectionId)
                {
                    section.FlagValues = new int[4];
                    for (var i = 0; i < 4; i++)
                    {
                        section.FlagValues[i] = reader.ReadInt32();
                    }
                }
                else if (section.Id == Bl1DlcSection.Section3Id)
                {
                    section.Section3Flag = reader.ReadByte();
                }
                else if (section.Id == Bl1DlcSection.SecondaryInventorySectionId)
                {
                    section.SecondaryFlag = reader.ReadByte();
                    var itemCount = reader.ReadCount("secondary items");
                    for (var i = 0; i < itemCount; i++)
                    {
                        save.Items.Add(ReadItem(reader, enhanced));
                    }

                    var weaponCount = reader.ReadCount("secondary weapons");
                    for (var i = 0; i < weaponCount; i++)
                    {
                        save.Weapons.Add(ReadWeapon(reader, enhanced));
                    }
                }

                var remainderLength = end - reader.Position;
                if (remainderLength < 0)
                {
                    throw new SaveFormatException("Borderlands 1 DLC section overran its length");
                }

                section.Remainder = reader.ReadBytes(remainderLength);
                save.DlcSections.Add(section);
            }
        }

        private static void WriteDlcSections(
            Writer writer,
            Bl1SaveGame save,
            List<Bl1Item> secondaryItems,
            List<Bl1Weapon> secondaryWeapons,
            bool enhanced)
        {
            var block = new Writer();
            foreach (var section in save.DlcSections)
            {
                var body = new Writer();
                if (section.Id == Bl1DlcSection.BankSectionId)
                {
                    body.WriteByte(section.BankFlag);
                    body.WriteInt32(section.BankSize);
                    if (section.BankEntries != null)
                    {
                        body.WriteInt32(section.BankEntries.Count);
                        foreach (var entry in section.BankEntries)
                        {
                            WriteBankEntry(body, entry, enhanced);
                        }
                    }
                    else
                    {
                        body.WriteInt32(section.BankEntryCount);
                    }
                }
                else if (section.Id == Bl1DlcSection.FlagsSectionId)
                {
                    foreach (var value in section.FlagValues ?? new int[4])
                    {
                        body.WriteInt32(value);
                    }
                }
                else if (section.Id == Bl1DlcSection.Section3Id)
                {
                    body.WriteByte(section.Section3Flag);
                }
                else if (section.Id == Bl1DlcSection.SecondaryInventorySectionId)
                {
                    body.WriteByte(section.SecondaryFlag);
                    body.WriteInt32(secondaryItems.Count);
                    foreach (var item in secondaryItems)
                    {
                        WriteItem(body, item, enhanced);
                    }

                    body.WriteInt32(secondaryWeapons.Count);
                    foreach (var weapon in secondaryWeapons)
                    {
                        WriteWeapon(body, weapon, enhanced);
                    }
                }

                if (section.Id != Bl1DlcSection.BankSectionId || section.BankEntries == null)
                {
                    body.WriteBytes(section.Remainder ?? new byte[0]);
                }
                var bodyBytes = body.ToArray();
                block.WriteUInt32(section.Id);
                block.WriteInt32(bodyBytes.Length);
                block.WriteBytes(bodyBytes);
            }

            var blockBytes = block.ToArray();
            writer.WriteInt32(blockBytes.Length);
            writer.WriteBytes(blockBytes);
        }

        // Strict bank entry parse. Any deviation returns null
        // and the caller keeps the raw section bytes, so an
        // unrecognized bank layout can never corrupt a save.
        private static List<Bl1BankEntry> TryReadBankEntries(Reader reader, int count, int end, bool enhanced)
        {
            var start = reader.Position;
            try
            {
                if (count < 0 || count > 10000)
                {
                    return null;
                }

                var entries = new List<Bl1BankEntry>();
                for (var i = 0; i < count; i++)
                {
                    entries.Add(ReadBankEntry(reader, enhanced));
                }

                if (reader.Position != end)
                {
                    reader.Position = start;
                    return null;
                }

                return entries;
            }
            catch (Exception)
            {
                reader.Position = start;
                return null;
            }
        }

        private static Bl1BankEntry ReadBankEntry(Reader reader, bool enhanced)
        {
            var entry = new Bl1BankEntry { TypeId = reader.ReadByte() };
            int slotCount;
            if (entry.TypeId == Bl1BankEntry.WeaponTypeId)
            {
                slotCount = 14;
            }
            else if (entry.TypeId == Bl1BankEntry.ItemTypeId)
            {
                slotCount = 9;
            }
            else
            {
                throw new SaveFormatException("Borderlands 1 bank entry has unknown type");
            }

            entry.Parts = new string[slotCount];
            for (var slot = 0; slot < slotCount; slot++)
            {
                entry.Parts[slot] = ReadBankPartSlot(reader);
                if (slot == 2)
                {
                    var packed = reader.ReadUInt32();
                    entry.Quality = (int)(packed & 0xFFFF);
                    entry.LevelIndex = (int)(packed >> 16);
                }
            }

            for (var i = 0; i < 8; i++)
            {
                if (reader.ReadByte() != 0)
                {
                    throw new SaveFormatException("Borderlands 1 bank footer padding is not zero");
                }
            }

            entry.EquipSlot = reader.ReadByte();
            entry.Marker = reader.ReadByte();
            if (enhanced == true)
            {
                entry.Junk = reader.ReadByte();
                entry.Locked = reader.ReadByte();
            }

            entry.Quantity = entry.IsWeapon ? reader.ReadInt32() : reader.ReadByte();
            return entry;
        }

        private static string ReadBankPartSlot(Reader reader)
        {
            var mask = reader.ReadByte();
            if (mask == 0)
            {
                for (var i = 0; i < 24; i++)
                {
                    if (reader.ReadByte() != 0)
                    {
                        throw new SaveFormatException("Borderlands 1 bank empty slot is not zero-filled");
                    }
                }

                return "None";
            }

            if (mask != 0x20)
            {
                throw new SaveFormatException("Borderlands 1 bank part slot has unknown mask");
            }

            var paddingWords = 0;
            while (reader.PeekUInt32() == 0)
            {
                reader.ReadUInt32();
                paddingWords++;
                if (paddingWords > 5)
                {
                    throw new SaveFormatException("Borderlands 1 bank part slot padding is too long");
                }
            }

            var componentCount = 6 - paddingWords;
            var components = new string[componentCount];
            for (var i = 0; i < componentCount; i++)
            {
                components[i] = reader.ReadString();
                if (string.IsNullOrEmpty(components[i]) == true)
                {
                    throw new SaveFormatException("Borderlands 1 bank part component is empty");
                }
            }

            return string.Join(".", components);
        }

        private static void WriteBankEntry(Writer writer, Bl1BankEntry entry, bool enhanced)
        {
            writer.WriteByte((byte)entry.TypeId);
            for (var slot = 0; slot < entry.Parts.Length; slot++)
            {
                WriteBankPartSlot(writer, entry.Parts[slot]);
                if (slot == 2)
                {
                    writer.WriteUInt32((uint)((entry.Quality & 0xFFFF) | ((entry.LevelIndex & 0xFFFF) << 16)));
                }
            }

            for (var i = 0; i < 8; i++)
            {
                writer.WriteByte(0);
            }

            writer.WriteByte((byte)entry.EquipSlot);
            writer.WriteByte((byte)entry.Marker);
            if (enhanced == true)
            {
                writer.WriteByte((byte)entry.Junk);
                writer.WriteByte((byte)entry.Locked);
            }

            if (entry.IsWeapon)
            {
                writer.WriteInt32(entry.Quantity);
            }
            else
            {
                writer.WriteByte((byte)entry.Quantity);
            }
        }

        private static void WriteBankPartSlot(Writer writer, string part)
        {
            if (string.IsNullOrEmpty(part) == true || part == "None")
            {
                writer.WriteByte(0);
                for (var i = 0; i < 24; i++)
                {
                    writer.WriteByte(0);
                }

                return;
            }

            var components = part.Split('.');
            if (components.Length < 1 || components.Length > 6)
            {
                throw new SaveFormatException("Borderlands 1 bank part path has too many components: " + part);
            }

            writer.WriteByte(0x20);
            for (var i = 0; i < 6 - components.Length; i++)
            {
                writer.WriteUInt32(0);
            }

            foreach (var component in components)
            {
                writer.WriteString(component);
            }
        }

        private static Bl1Weapon ReadWeapon(Reader reader, bool enhanced)
        {
            var weapon = new Bl1Weapon();
            for (var i = 0; i < weapon.Parts.Length; i++)
            {
                weapon.Parts[i] = reader.ReadString();
            }

            ReadObjectValues(reader, weapon, enhanced);
            return weapon;
        }

        private static Bl1Item ReadItem(Reader reader, bool enhanced)
        {
            var item = new Bl1Item();
            for (var i = 0; i < item.Parts.Length; i++)
            {
                item.Parts[i] = reader.ReadString();
            }

            ReadObjectValues(reader, item, enhanced);
            return item;
        }

        private static void ReadObjectValues(Reader reader, Bl1Object obj, bool enhanced)
        {
            obj.AmmoOrQuantity = reader.ReadInt32();
            var packed = reader.ReadUInt32();
            obj.Quality = (int)(packed & 0xFFFF);
            obj.LevelIndex = (int)(packed >> 16);
            obj.EquipSlot = reader.ReadInt32();
            if (enhanced == true)
            {
                obj.Junk = reader.ReadInt32();
                obj.Locked = reader.ReadInt32();
            }
        }

        private static void WriteWeapon(Writer writer, Bl1Weapon weapon, bool enhanced)
        {
            foreach (var part in weapon.Parts)
            {
                writer.WriteString(part);
            }

            WriteObjectValues(writer, weapon, enhanced);
        }

        private static void WriteItem(Writer writer, Bl1Item item, bool enhanced)
        {
            foreach (var part in item.Parts)
            {
                writer.WriteString(part);
            }

            WriteObjectValues(writer, item, enhanced);
        }

        private static void WriteObjectValues(Writer writer, Bl1Object obj, bool enhanced)
        {
            writer.WriteInt32(obj.AmmoOrQuantity);
            writer.WriteUInt32((uint)((obj.Quality & 0xFFFF) | ((obj.LevelIndex & 0xFFFF) << 16)));
            writer.WriteInt32(obj.EquipSlot);
            if (enhanced == true)
            {
                writer.WriteInt32(obj.Junk);
                writer.WriteInt32(obj.Locked);
            }
        }

        private static List<int> ReadInt32List(Reader reader)
        {
            var count = reader.ReadCount("int list");
            var list = new List<int>();
            for (var i = 0; i < count; i++)
            {
                list.Add(reader.ReadInt32());
            }

            return list;
        }

        private static void WriteInt32List(Writer writer, List<int> list)
        {
            writer.WriteInt32(list.Count);
            foreach (var value in list)
            {
                writer.WriteInt32(value);
            }
        }

        private static byte[] ReadAll(Stream stream)
        {
            using (var memory = new MemoryStream())
            {
                var buffer = new byte[8192];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    memory.Write(buffer, 0, read);
                }

                return memory.ToArray();
            }
        }

        // UE3 FString + primitive reads, endian-aware.
        private class Reader
        {
            private readonly byte[] _Data;
            public int Position;
            public bool BigEndian;

            public Reader(byte[] data)
            {
                this._Data = data;
            }

            public byte[] ReadBytes(int count)
            {
                if (count < 0 || this.Position + count > this._Data.Length)
                {
                    throw new SaveFormatException("Borderlands 1 save is truncated");
                }

                var bytes = new byte[count];
                Array.Copy(this._Data, this.Position, bytes, 0, count);
                this.Position += count;
                return bytes;
            }

            public byte[] ReadRemaining()
            {
                return this.ReadBytes(this._Data.Length - this.Position);
            }

            public byte ReadByte()
            {
                return this.ReadBytes(1)[0];
            }

            public short ReadInt16()
            {
                var bytes = this.ReadBytes(2);
                return this.BigEndian == true
                    ? (short)((bytes[0] << 8) | bytes[1])
                    : (short)(bytes[0] | (bytes[1] << 8));
            }

            public int ReadInt32()
            {
                var bytes = this.ReadBytes(4);
                return this.BigEndian == true
                    ? (bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3]
                    : bytes[0] | (bytes[1] << 8) | (bytes[2] << 16) | (bytes[3] << 24);
            }

            public uint ReadUInt32()
            {
                return (uint)this.ReadInt32();
            }

            public uint PeekUInt32()
            {
                var position = this.Position;
                var value = this.ReadUInt32();
                this.Position = position;
                return value;
            }

            public float ReadSingle()
            {
                var bytes = this.ReadBytes(4);
                if (this.BigEndian == true)
                {
                    Array.Reverse(bytes);
                }

                return BitConverter.ToSingle(bytes, 0);
            }

            public int ReadCount(string what)
            {
                var count = this.ReadInt32();
                if (count < 0 || count > 1000000)
                {
                    throw new SaveFormatException("Borderlands 1 save has an implausible " + what + " count");
                }

                return count;
            }

            public string ReadString()
            {
                var length = this.ReadInt32();
                if (length == 0)
                {
                    return string.Empty;
                }

                if (length > 0)
                {
                    var bytes = this.ReadBytes(length);
                    var count = length;
                    if (count > 0 && bytes[count - 1] == 0)
                    {
                        count--;
                    }

                    return Encoding.GetEncoding(28591).GetString(bytes, 0, count);
                }

                var chars = -length - 1;
                var utf16 = this.ReadBytes((chars + 1) * 2);
                var text = Encoding.Unicode.GetString(utf16, 0, utf16.Length);
                return text.TrimEnd('\0');
            }
        }

        private class Writer
        {
            private readonly MemoryStream _Stream = new MemoryStream();

            public byte[] ToArray()
            {
                return this._Stream.ToArray();
            }

            public void WriteBytes(byte[] bytes)
            {
                this._Stream.Write(bytes, 0, bytes.Length);
            }

            public void WriteByte(byte value)
            {
                this._Stream.WriteByte(value);
            }

            public void WriteInt16(short value)
            {
                this._Stream.WriteByte((byte)(value & 0xFF));
                this._Stream.WriteByte((byte)((value >> 8) & 0xFF));
            }

            public void WriteInt32(int value)
            {
                this._Stream.WriteByte((byte)(value & 0xFF));
                this._Stream.WriteByte((byte)((value >> 8) & 0xFF));
                this._Stream.WriteByte((byte)((value >> 16) & 0xFF));
                this._Stream.WriteByte((byte)((value >> 24) & 0xFF));
            }

            public void WriteUInt32(uint value)
            {
                this.WriteInt32((int)value);
            }

            public void WriteSingle(float value)
            {
                this.WriteBytes(BitConverter.GetBytes(value));
            }

            public void WriteString(string value)
            {
                if (string.IsNullOrEmpty(value) == true)
                {
                    this.WriteInt32(0);
                    return;
                }

                var wide = false;
                foreach (var c in value)
                {
                    if (c > 256)
                    {
                        wide = true;
                        break;
                    }
                }

                if (wide == true)
                {
                    this.WriteInt32(-1 - value.Length);
                    this.WriteBytes(Encoding.Unicode.GetBytes(value));
                    this.WriteBytes(new byte[] { 0, 0 });
                }
                else
                {
                    this.WriteInt32(value.Length + 1);
                    this.WriteBytes(Encoding.GetEncoding(28591).GetBytes(value));
                    this.WriteByte(0);
                }
            }
        }
    }
}
