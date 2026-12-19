/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.Collections.Generic;

namespace TJ.Borderlands.SaveFormats
{
    public enum OakGame
    {
        Borderlands3,
        Wonderlands,
        Unknown,
    }

    /// <summary>
    /// A Borderlands 3 / Wonderlands save (GVAS container).
    ///
    /// Layout: GVAS header (magic, versions, engine branch,
    /// custom-version table, save class name — preserved
    /// verbatim), then a u32 payload length and the payload: a
    /// protobuf body under chained 32-byte XOR (separate constant
    /// pairs for character and profile saves). There is no
    /// checksum or compression in the container. The payload is
    /// held as a raw-preserving field tree; untouched saves
    /// serialize to the original file bytes.
    /// </summary>
    public sealed class OakSaveFile
    {
        private static readonly byte[] _PrefixChar = Hex(
            "713436b35663255feae28373f498b8182ee5422e50a20f498724e6659af07cd7");
        private static readonly byte[] _XorChar = Hex(
            "7c076983317e0c825f2e367f76b4a271382b6e87390502c6cdd8b1cca133f9b6");
        private static readonly byte[] _PrefixProf = Hex(
            "d804b9085c4e2bc0619f7c8d5d340056e77b4ec0a4d6a7011415a9931f272c8f");
        private static readonly byte[] _XorProf = Hex(
            "e8dc3a66f7ef85e0bd4aa9735799308c946359a8c9aed9587d51b01ebed07743");

        private byte[] _OriginalFileBytes;
        private byte[] _OriginalPlaintext;
        private byte[] _TrailingBytes;

        public int SaveGameVersion { get; private set; }
        public int PackageFileVersion { get; private set; }
        public string EngineBranch { get; private set; }
        public string SaveClassName { get; private set; }
        public OakGame Game { get; private set; }
        public bool IsProfile { get; private set; }
        public bool IsHeaderOnly { get; private set; }
        public ProtoMessage Payload { get; private set; }

        private byte[] _HeaderBytes;

        private OakSaveFile()
        {
        }

        private static byte[] Hex(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            }
            return bytes;
        }

        private static byte[] Decrypt(byte[] data, byte[] prefix, byte[] xorm)
        {
            var result = (byte[])data.Clone();
            for (int i = result.Length - 1; i >= 0; i--)
            {
                result[i] ^= (byte)((i < 32 ? prefix[i] : result[i - 32]) ^ xorm[i % 32]);
            }
            return result;
        }

        private static byte[] Encrypt(byte[] data, byte[] prefix, byte[] xorm)
        {
            var result = (byte[])data.Clone();
            for (int i = 0; i < result.Length; i++)
            {
                result[i] ^= (byte)((i < 32 ? prefix[i] : result[i - 32]) ^ xorm[i % 32]);
            }
            return result;
        }

        public static bool IsOakSave(byte[] data)
        {
            return data != null && data.Length >= 4 &&
                   data[0] == (byte)'G' && data[1] == (byte)'V' &&
                   data[2] == (byte)'A' && data[3] == (byte)'S';
        }

        public static OakSaveFile Deserialize(byte[] fileBytes)
        {
            if (fileBytes == null)
            {
                throw new ArgumentNullException(nameof(fileBytes));
            }
            if (IsOakSave(fileBytes) == false)
            {
                throw new SaveFormatException("not a GVAS save (bad magic)");
            }
            var reader = new ByteReader(fileBytes);
            reader.Position = 4;
            int saveGameVersion = reader.ReadS32(Endian.Little);
            int packageFileVersion = reader.ReadS32(Endian.Little);
            reader.ReadU16(Endian.Little);
            reader.ReadU16(Endian.Little);
            reader.ReadU16(Endian.Little);
            reader.ReadU32(Endian.Little); // changelist, preserved via header bytes
            string branch = reader.ReadFString();
            reader.ReadS32(Endian.Little); // custom version format
            int customVersionCount = reader.ReadS32(Endian.Little);
            if (customVersionCount < 0 || customVersionCount > 4096)
            {
                throw new SaveCorruptionException(
                    "custom version count " + customVersionCount + " is implausible");
            }
            reader.ReadBytes(customVersionCount * 20);
            string className = reader.ReadFString();
            int headerEnd = reader.Position;

            var save = new OakSaveFile
            {
                SaveGameVersion = saveGameVersion,
                PackageFileVersion = packageFileVersion,
                EngineBranch = branch,
                SaveClassName = className,
                _OriginalFileBytes = (byte[])fileBytes.Clone(),
            };
            save._HeaderBytes = new byte[headerEnd];
            Array.Copy(fileBytes, 0, save._HeaderBytes, 0, headerEnd);
            save.IsProfile = className != null &&
                             className.IndexOf("Profile", StringComparison.Ordinal) >= 0;
            save.Game = DetectGame(branch, className);
            save.IsHeaderOnly = headerEnd >= fileBytes.Length;
            if (save.IsHeaderOnly == true)
            {
                save.Payload = new ProtoMessage();
                save._OriginalPlaintext = new byte[0];
                save._TrailingBytes = new byte[0];
                return save;
            }

            uint payloadLength = reader.ReadU32(Endian.Little);
            if (payloadLength > (uint)reader.Remaining)
            {
                throw new SaveCorruptionException(
                    "payload length " + payloadLength + " exceeds the file");
            }
            var cipher = reader.ReadBytes((int)payloadLength);
            save._TrailingBytes = reader.ReadRemaining();
            var prefix = save.IsProfile == true ? _PrefixProf : _PrefixChar;
            var xorm = save.IsProfile == true ? _XorProf : _XorChar;
            var plaintext = Decrypt(cipher, prefix, xorm);
            save.Payload = ProtoMessage.Parse(plaintext);
            save._OriginalPlaintext = plaintext;
            return save;
        }

        private static OakGame DetectGame(string branch, string className)
        {
            if (className == "OakSaveGame" || className == "BP_DefaultOakProfile_C")
            {
                return OakGame.Borderlands3;
            }
            if (className == "BPSaveGame_Default_C" || className == "OakProfile")
            {
                return OakGame.Wonderlands;
            }
            if (branch != null && branch.StartsWith("DAFFODIL", StringComparison.Ordinal) == true)
            {
                return OakGame.Wonderlands;
            }
            if (branch != null && branch.StartsWith("OAK", StringComparison.Ordinal) == true)
            {
                return OakGame.Borderlands3;
            }
            return OakGame.Unknown;
        }

        public byte[] Serialize()
        {
            if (this.IsHeaderOnly == true)
            {
                return (byte[])this._OriginalFileBytes.Clone();
            }
            var plaintext = this.Payload.Serialize();
            if (this._OriginalFileBytes != null &&
                ByteArrayExtensions.BytesEqual(plaintext, this._OriginalPlaintext) == true)
            {
                return (byte[])this._OriginalFileBytes.Clone();
            }
            var prefix = this.IsProfile == true ? _PrefixProf : _PrefixChar;
            var xorm = this.IsProfile == true ? _XorProf : _XorChar;
            var cipher = Encrypt(plaintext, prefix, xorm);
            var writer = new ByteWriter();
            writer.WriteBytes(this._HeaderBytes);
            writer.WriteU32((uint)cipher.Length, Endian.Little);
            writer.WriteBytes(cipher);
            if (this._TrailingBytes != null)
            {
                writer.WriteBytes(this._TrailingBytes);
            }
            return writer.ToArray();
        }

        public static void VerifySerialized(byte[] fileBytes)
        {
            Deserialize(fileBytes);
        }

        // ---- Typed accessors (field numbers are format facts) ----

        public int SaveGameId
        {
            get { return this.Payload.GetInt32(1, 0); }
            set { this.Payload.SetInt32(1, value); }
        }

        public int ExperiencePoints
        {
            get { return this.Payload.GetInt32(7, 0); }
            set { this.Payload.SetInt32(7, value); }
        }

        public int ItemCount
        {
            get { return this.Payload.GetFields(10).Count; }
        }

        /// <summary>
        /// Category quantities (currencies/keys) live in repeated
        /// field 9 entries {1: category hash, 2: quantity} on
        /// character saves and field 136 on profiles. An absent
        /// entry means quantity 0.
        /// </summary>
        public int GetCategoryQuantity(uint categoryHash)
        {
            int fieldNumber = this.IsProfile == true ? 136 : 9;
            foreach (var field in this.Payload.GetFields(fieldNumber))
            {
                var entry = field.GetMessage();
                if (entry != null && (uint)entry.GetVarint(1, -1) == categoryHash)
                {
                    return entry.GetInt32(2, 0);
                }
            }
            return 0;
        }

        public void SetCategoryQuantity(uint categoryHash, int quantity)
        {
            int fieldNumber = this.IsProfile == true ? 136 : 9;
            foreach (var field in this.Payload.GetFields(fieldNumber))
            {
                var entry = field.GetMessage();
                if (entry != null && (uint)entry.GetVarint(1, -1) == categoryHash)
                {
                    entry.SetInt32(2, quantity);
                    field.SetMessage(entry);
                    return;
                }
            }
            var newEntry = new ProtoMessage();
            newEntry.SetVarint(1, categoryHash);
            newEntry.SetInt32(2, quantity);
            this.Payload.Fields.Add(ProtoField.CreateMessage(fieldNumber, newEntry));
        }
        // ---- Currency / key category hashes (format facts) ----
        // Currencies and keys are inventory-category quantities
        // keyed by a hash of the category asset path. The values
        // below are verified present in preserved real saves
        // (an absent entry reads as quantity 0).

        public const uint MoneyCategoryHash = 618814354u;
        public const uint EridiumCategoryHash = 3679636065u;
        public const uint GoldenKeyCategoryHash = 4031389239u;
        public const uint DiamondKeyCategoryHash = 2268671775u;
        public const uint VaultCard1KeyCategoryHash = 3707609395u;
        public const uint VaultCard2KeyCategoryHash = 182401352u;
        public const uint VaultCard3KeyCategoryHash = 3896398502u;
        // Wonderlands names for shared hashes, plus Lost Souls.
        public const uint MoonOrbCategoryHash = EridiumCategoryHash;
        public const uint SkeletonKeyCategoryHash = GoldenKeyCategoryHash;
        public const uint LostSoulCategoryHash = 3866544553u;

        // ---- Character fields ----

        // Preferred character name (field 43): the name the
        // game and the Save Library show.
        public string CharacterName
        {
            get { return this.Payload.GetString(43, string.Empty); }
            set { this.Payload.SetString(43, value ?? string.Empty); }
        }

        // Player class path (field 4, subfield 1), read-only:
        // changing class is not a safe single-field edit.
        public string PlayerClassPath
        {
            get
            {
                var data = this.Payload.GetMessage(4);
                return data == null ? string.Empty : data.GetString(1, string.Empty);
            }
        }

        public int TimePlayedSeconds
        {
            get { return this.Payload.GetInt32(3, 0); }
        }

        public int LastPlaythroughIndex
        {
            get { return this.Payload.GetInt32(14, 0); }
            set { this.Payload.SetInt32(14, value); }
        }

        public int PlaythroughsCompleted
        {
            get { return this.Payload.GetInt32(15, 0); }
            set { this.Payload.SetInt32(15, value); }
        }

        // Unspent skill points (ability data field 13,
        // subfield 1). The tree itself is preserved untouched
        // until the skills surface lands.
        public int AbilityPoints
        {
            get
            {
                var data = this.Payload.GetMessage(13);
                return data == null ? 0 : data.GetInt32(1, 0);
            }
            set
            {
                var data = this.Payload.GetMessage(13) ?? new ProtoMessage();
                data.SetInt32(1, value);
                this.Payload.SetMessage(13, data);
            }
        }

        // Points already spent in the skill trees (field 13,
        // repeated subfield 2, points at subfield 2).
        public int SpentAbilityPoints
        {
            get
            {
                var data = this.Payload.GetMessage(13);
                if (data == null)
                {
                    return 0;
                }

                int spent = 0;
                foreach (var field in data.GetFields(2))
                {
                    var entry = field.GetMessage();
                    if (entry != null)
                    {
                        spent += entry.GetInt32(2, 0);
                    }
                }

                return spent;
            }
        }

        // Mission counts across every playthrough (field 17):
        // status 2 is completed.
        public int MissionCount
        {
            get
            {
                int count = 0;
                foreach (var field in this.Payload.GetFields(17))
                {
                    var playthrough = field.GetMessage();
                    if (playthrough != null)
                    {
                        count += playthrough.GetFields(1).Count;
                    }
                }

                return count;
            }
        }

        public int CompletedMissionCount
        {
            get
            {
                int count = 0;
                foreach (var field in this.Payload.GetFields(17))
                {
                    var playthrough = field.GetMessage();
                    if (playthrough == null)
                    {
                        continue;
                    }

                    foreach (var missionField in playthrough.GetFields(1))
                    {
                        var mission = missionField.GetMessage();
                        if (mission != null && mission.GetInt32(1, 0) == 2)
                        {
                            count++;
                        }
                    }
                }

                return count;
            }
        }

        public int ChallengeCount
        {
            get { return this.Payload.GetFields(28).Count; }
        }

        // Equipped slots (field 11): slot path, the inventory
        // index it points at (negative = empty slot; an absent
        // index is item 0, the proto3 default), and whether
        // the slot is unlocked yet.
        public List<OakEquippedSlot> EquippedSlots
        {
            get
            {
                var slots = new List<OakEquippedSlot>();
                foreach (var field in this.Payload.GetFields(11))
                {
                    var entry = field.GetMessage();
                    if (entry == null)
                    {
                        continue;
                    }

                    slots.Add(new OakEquippedSlot
                    {
                        SlotPath = entry.GetString(3, string.Empty),
                        InventoryIndex = entry.GetInt32(1, 0),
                        Enabled = entry.GetBool(2, false),
                    });
                }

                return slots;
            }
        }

        // Character SDUs (field 29) and profile SDUs (field
        // 143) share the {level, path} shape.
        public List<OakSdu> SduList
        {
            get { return ReadSduList(this.IsProfile == true ? 143 : 29); }
        }

        public void SetSduLevel(string sduPath, int level)
        {
            int fieldNumber = this.IsProfile == true ? 143 : 29;
            foreach (var field in this.Payload.GetFields(fieldNumber))
            {
                var entry = field.GetMessage();
                if (entry != null && entry.GetString(2, string.Empty) == sduPath)
                {
                    entry.SetInt32(1, level);
                    field.SetMessage(entry);
                    return;
                }
            }

            var newEntry = new ProtoMessage();
            newEntry.SetInt32(1, level);
            newEntry.SetString(2, sduPath);
            this.Payload.Fields.Add(ProtoField.CreateMessage(fieldNumber, newEntry));
        }

        private List<OakSdu> ReadSduList(int fieldNumber)
        {
            var list = new List<OakSdu>();
            foreach (var field in this.Payload.GetFields(fieldNumber))
            {
                var entry = field.GetMessage();
                if (entry == null)
                {
                    continue;
                }

                list.Add(new OakSdu
                {
                    Level = entry.GetInt32(1, 0),
                    Path = entry.GetString(2, string.Empty),
                });
            }

            return list;
        }

        // Mayhem lives per playthrough in the game-state list
        // (field 53, subfield 2; the seed is subfield 3). The
        // top-level legacy field is absent in real saves and
        // is never written.
        public int GameStateCount
        {
            get { return this.Payload.GetFields(53).Count; }
        }

        public int GetMayhemLevel(int playthroughIndex)
        {
            var fields = this.Payload.GetFields(53);
            if (playthroughIndex < 0 || playthroughIndex >= fields.Count)
            {
                return 0;
            }

            var entry = fields[playthroughIndex].GetMessage();
            return entry == null ? 0 : entry.GetInt32(2, 0);
        }

        public int GetMayhemSeed(int playthroughIndex)
        {
            var fields = this.Payload.GetFields(53);
            if (playthroughIndex < 0 || playthroughIndex >= fields.Count)
            {
                return 0;
            }

            var entry = fields[playthroughIndex].GetMessage();
            return entry == null ? 0 : entry.GetInt32(3, 0);
        }

        // Sets Mayhem on one playthrough, appending game-state
        // entries when the save has fewer than the index needs
        // (a Normal-only save has one entry; True Vault Hunter
        // Mode is the second). The seed is preserved.
        public void SetMayhemLevel(int playthroughIndex, int level)
        {
            if (playthroughIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playthroughIndex));
            }

            while (this.Payload.GetFields(53).Count <= playthroughIndex)
            {
                this.Payload.Fields.Add(
                    ProtoField.CreateMessage(53, new ProtoMessage()));
            }

            var field = this.Payload.GetFields(53)[playthroughIndex];
            var entry = field.GetMessage() ?? new ProtoMessage();
            entry.SetInt32(2, level);
            field.SetMessage(entry);
        }


        // ---- Wonderlands character fields ----

        // Dual-class data lives in ability data field 13,
        // subfield 7: primary branch path (1) and slotted
        // secondary branch path (3). The generic player class
        // path does not name the Fate Maker's classes.
        public string WonderlandsPrimaryClassPath
        {
            get
            {
                var dual = GetDualClassData();
                return dual == null ? string.Empty : dual.GetString(1, string.Empty);
            }
        }

        public string WonderlandsSecondaryClassPath
        {
            get
            {
                var dual = GetDualClassData();
                return dual == null ? string.Empty : dual.GetString(3, string.Empty);
            }
        }

        private ProtoMessage GetDualClassData()
        {
            var ability = this.Payload.GetMessage(13);
            return ability == null ? null : ability.GetMessage(7);
        }

        // Chaos lives per playthrough in field 19: current
        // Chaos (2), seed (3), highest unlocked Chaos (4).
        // Field 53 is Borderlands 3 Mayhem and is never read
        // for Wonderlands Chaos.
        public int GetChaosLevel(int playthroughIndex)
        {
            var entry = GetChaosEntry(playthroughIndex);
            return entry == null ? 0 : entry.GetInt32(2, 0);
        }

        public int GetChaosUnlocked(int playthroughIndex)
        {
            var entry = GetChaosEntry(playthroughIndex);
            return entry == null ? 0 : entry.GetInt32(4, 0);
        }

        public int GetChaosSeed(int playthroughIndex)
        {
            var entry = GetChaosEntry(playthroughIndex);
            return entry == null ? 0 : entry.GetInt32(3, 0);
        }

        private ProtoMessage GetChaosEntry(int playthroughIndex)
        {
            var fields = this.Payload.GetFields(19);
            if (playthroughIndex < 0 || playthroughIndex >= fields.Count)
            {
                return null;
            }

            return fields[playthroughIndex].GetMessage();
        }

        // Sets current and unlocked Chaos together so current
        // can never sit above unlocked. Unlocking Chaos also
        // needs a completed playthrough, so that flag is
        // raised with it instead of leaving an inconsistent
        // save behind. The seed is preserved.
        public void SetChaosLevel(int playthroughIndex, int level, int unlocked)
        {
            if (playthroughIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playthroughIndex));
            }

            level = Math.Max(0, Math.Min(100, level));
            unlocked = Math.Max(level, Math.Min(100, unlocked));
            while (this.Payload.GetFields(19).Count <= playthroughIndex)
            {
                this.Payload.Fields.Add(
                    ProtoField.CreateMessage(19, new ProtoMessage()));
            }

            var field = this.Payload.GetFields(19)[playthroughIndex];
            var entry = field.GetMessage() ?? new ProtoMessage();
            entry.SetInt32(2, level);
            entry.SetInt32(4, unlocked);
            field.SetMessage(entry);
            if (unlocked > 0 && this.PlaythroughsCompleted < 1)
            {
                this.PlaythroughsCompleted = 1;
            }
        }

        // Hero points (field 50): Strength, Dexterity,
        // Intelligence, Wisdom, Constitution, Attunement at
        // subfields 1-6; aspect/backstory path at 7. Stored
        // values are raw points; the game applies backstory
        // and Myth adjustments on top.
        public int GetHeroStat(int index)
        {
            var data = this.Payload.GetMessage(50);
            return data == null || index < 0 || index > 5
                ? 0
                : data.GetInt32(index + 1, 0);
        }

        public void SetHeroStat(int index, int value)
        {
            if (index < 0 || index > 5)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            var data = this.Payload.GetMessage(50) ?? new ProtoMessage();
            data.SetInt32(index + 1, Math.Max(0, value));
            this.Payload.SetMessage(50, data);
        }

        public string HeroAspectPath
        {
            get
            {
                var data = this.Payload.GetMessage(50);
                return data == null ? string.Empty : data.GetString(7, string.Empty);
            }
        }

        // Wonderlands rejects duplicate save GUIDs (field 23)
        // where Borderlands 3 tolerates them, so a duplicated
        // or new-slot Wonderlands save gets a fresh GUID.
        public void RandomizeWonderlandsGuid()
        {
            var guid = Guid.NewGuid().ToByteArray();
            this.Payload.SetBytes(23, guid);
        }

        // ---- Wonderlands profile fields ----

        // Myth Rank (profile field 208): prestige XP (1,
        // int64), last upgrade tree (2), packed points spent
        // by index (3, 28 entries), tutorial flag (4). Rank
        // is derived from XP; points can be over-allocated on
        // modded profiles and are never clamped silently.
        public long MythPrestigeExperience
        {
            get
            {
                var data = this.Payload.GetMessage(208);
                return data == null ? 0 : data.GetVarint(1, 0);
            }
            set
            {
                var data = this.Payload.GetMessage(208) ?? new ProtoMessage();
                data.SetVarint(1, (ulong)Math.Max(0L, value));
                this.Payload.SetMessage(208, data);
            }
        }

        public int MythRank
        {
            get { return MythRankForExperience(this.MythPrestigeExperience); }
        }

        public static long MythExperienceForRank(int rank)
        {
            if (rank <= 0)
            {
                return 0;
            }

            double needed = Math.Ceiling(60.0 * Math.Pow(40.0 + rank, 2.3)) -
                            Math.Ceiling(60.0 * Math.Pow(41.0, 2.3));
            return Math.Max(1L, (long)needed);
        }

        public static int MythRankForExperience(long experience)
        {
            if (experience <= 0)
            {
                return 0;
            }

            int rank = 1;
            while (MythExperienceForRank(rank + 1) <= experience)
            {
                rank++;
                if (rank > 100000)
                {
                    break;
                }
            }

            return rank;
        }

        public List<int> MythPoints
        {
            get
            {
                var points = new List<int>();
                var data = this.Payload.GetMessage(208);
                if (data != null)
                {
                    foreach (var value in data.GetPackedVarints(3))
                    {
                        points.Add((int)value);
                    }
                }

                while (points.Count < 28)
                {
                    points.Add(0);
                }

                return points;
            }
        }

        public int MythPointsSpent
        {
            get
            {
                int total = 0;
                foreach (var points in this.MythPoints)
                {
                    total += points;
                }

                return total;
            }
        }

        public void SetMythPoints(IList<int> points)
        {
            var values = new List<ulong>();
            for (int i = 0; i < 28; i++)
            {
                int value = points != null && i < points.Count ? points[i] : 0;
                values.Add((ulong)Math.Max(0, value));
            }

            var data = this.Payload.GetMessage(208) ?? new ProtoMessage();
            data.SetPackedVarints(3, values);
            this.Payload.SetMessage(208, data);
        }

        // ---- Profile fields ----

        // Bank items: Borderlands 3 stores raw serial bytes
        // in field 137; Wonderlands stores item messages in
        // field 212. Reading the other game's field would
        // invent a count, so this follows the detected game.
        public int BankItemCount
        {
            get
            {
                return this.Payload.GetFields(
                    this.Game == OakGame.Wonderlands ? 212 : 137).Count;
            }
        }

        // Lost Loot items: raw serial bytes in field 138.
        public int LostLootItemCount
        {
            get { return this.Payload.GetFields(138).Count; }
        }

        public int UnlockedCustomizationCount
        {
            get { return this.Payload.GetFields(144).Count; }
        }

        // Guardian Rank (profile field 146): available tokens
        // (1), reward entries (2, tokens at subfield 1), the
        // stored rank (3). The consistent rank is the reward
        // tokens plus the available tokens; real profiles can
        // disagree with their own stored rank, so both numbers
        // are surfaced and the fixup is explicit, never silent.
        public int GuardianAvailableTokens
        {
            get
            {
                var data = this.Payload.GetMessage(146);
                return data == null ? 0 : data.GetInt32(1, 0);
            }
            set
            {
                var data = this.Payload.GetMessage(146) ?? new ProtoMessage();
                data.SetInt32(1, value);
                this.Payload.SetMessage(146, data);
            }
        }

        public int GuardianRewardTokens
        {
            get
            {
                var data = this.Payload.GetMessage(146);
                if (data == null)
                {
                    return 0;
                }

                int tokens = 0;
                foreach (var field in data.GetFields(2))
                {
                    var entry = field.GetMessage();
                    if (entry != null)
                    {
                        tokens += entry.GetInt32(1, 0);
                    }
                }

                return tokens;
            }
        }

        public int GuardianStoredRank
        {
            get
            {
                var data = this.Payload.GetMessage(146);
                return data == null ? 0 : data.GetInt32(3, 0);
            }
        }

        public int GuardianComputedRank
        {
            get { return this.GuardianRewardTokens + this.GuardianAvailableTokens; }
        }

        // Writes the consistent rank into the stored field.
        // Reward entries and tokens are untouched.
        public void FixGuardianRank()
        {
            var data = this.Payload.GetMessage(146) ?? new ProtoMessage();
            data.SetInt32(3, this.GuardianComputedRank);
            this.Payload.SetMessage(146, data);
        }

        // Vault Card chests (profile field 231): the reward
        // lists at subfield 6 carry card id (1), XP (2) and
        // unopened chests (7).
        public List<OakVaultCard> VaultCards
        {
            get
            {
                var cards = new List<OakVaultCard>();
                var data = this.Payload.GetMessage(231);
                if (data == null)
                {
                    return cards;
                }

                foreach (var field in data.GetFields(6))
                {
                    var entry = field.GetMessage();
                    if (entry == null)
                    {
                        continue;
                    }

                    cards.Add(new OakVaultCard
                    {
                        CardId = entry.GetInt32(1, 0),
                        Experience = entry.GetInt32(2, 0),
                        Chests = entry.GetInt32(7, 0),
                    });
                }

                return cards;
            }
        }

        public void SetVaultCardChests(int cardId, int chests)
        {
            var data = this.Payload.GetMessage(231) ?? new ProtoMessage();
            foreach (var field in data.GetFields(6))
            {
                var entry = field.GetMessage();
                if (entry != null && entry.GetInt32(1, 0) == cardId)
                {
                    entry.SetInt32(7, chests);
                    field.SetMessage(entry);
                    this.Payload.SetMessage(231, data);
                    return;
                }
            }

            var newEntry = new ProtoMessage();
            newEntry.SetInt32(1, cardId);
            newEntry.SetInt32(7, chests);
            data.Fields.Add(ProtoField.CreateMessage(6, newEntry));
            if (data.GetInt32(2, 0) == 0)
            {
                data.SetInt32(2, cardId);
            }

            this.Payload.SetMessage(231, data);
        }
    }

    public sealed class OakEquippedSlot
    {
        public string SlotPath { get; set; }
        public int InventoryIndex { get; set; }
        public bool Enabled { get; set; }
    }

    public sealed class OakSdu
    {
        public string Path { get; set; }
        public int Level { get; set; }
    }

    public sealed class OakVaultCard
    {
        public int CardId { get; set; }
        public int Experience { get; set; }
        public int Chests { get; set; }
    }
}
