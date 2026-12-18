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

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Gibbed.Borderlands2.GameInfo;
using Crc32 = TJ.Borderlands.SaveFormats.Crc32;
using HuffmanCodec = TJ.Borderlands.SaveFormats.HuffmanCodec;
using Gibbed.IO;
using TjSaveCorruptionException = TJ.Borderlands.SaveFormats.SaveCorruptionException;
using WillowTwoCompression = TJ.Borderlands.SaveFormats.WillowTwoCompression;
using WillowTwoContainer = TJ.Borderlands.SaveFormats.WillowTwoContainer;
using ProtoSerializer = TJ.Borderlands.SaveFormats.Protobuf.TjProtoSerializer;
using WillowTwoSave = Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;

namespace Gibbed.Borderlands2.FileFormats
{
    public class SaveFile : INotifyPropertyChanged
    {
        #region Fields
        private Platform _Platform = Platform.Invalid;
        private WillowTwoSave.WillowTwoPlayerSaveGame _SaveGame;
        private PlayerStats _PlayerStats;

        // Phase 1 (unified editor): which game this save belongs to.
        // For Pre-Sequel saves, _SaveGame is a BL2-shaped facade over
        // _SaveGameTps (see BuildFacade/TransferFacadeToTps).
        private GameKind _Game = GameKind.Borderlands2;
        private WillowTwoSave.WillowTwoPlayerSaveGameTps _SaveGameTps;
        #endregion

        #region Properties
        public Platform Platform
        {
            get { return this._Platform; }
            set
            {
                if (value != this._Platform)
                {
                    this._Platform = value;
                    this.NotifyOfPropertyChange(nameof(Platform));
                }
            }
        }

        public WillowTwoSave.WillowTwoPlayerSaveGame SaveGame
        {
            get { return this._SaveGame; }
            set
            {
                if (value != this._SaveGame)
                {
                    this._SaveGame = value;
                    this.NotifyOfPropertyChange(nameof(SaveGame));
                }
            }
        }

        public GameKind Game
        {
            get { return this._Game; }
            set
            {
                if (value != this._Game)
                {
                    this._Game = value;
                    this.NotifyOfPropertyChange(nameof(Game));
                }
            }
        }

        // The Pre-Sequel schema object (null for Borderlands 2 saves).
        // The UI edits the SaveGame facade; this is what Serialize
        // writes for TPS saves.
        public WillowTwoSave.WillowTwoPlayerSaveGameTps SaveGameTps
        {
            get { return this._SaveGameTps; }
            set
            {
                if (value != this._SaveGameTps)
                {
                    this._SaveGameTps = value;
                    this.NotifyOfPropertyChange(nameof(SaveGameTps));
                }
            }
        }

        public PlayerStats PlayerStats
        {
            get { return this._PlayerStats; }
            set
            {
                if (value != this._PlayerStats)
                {
                    this._PlayerStats = value;
                    this.NotifyOfPropertyChange(nameof(PlayerStats));
                }
            }
        }
        #endregion

        public const int BlockSize = 0x40000;

        private static bool IsSupportedPlatform(Platform platform)
        {
            return platform == Platform.PC ||
                   platform == Platform.X360 ||
                   platform == Platform.PS3 || platform == Platform.PSVita ||
                   platform == Platform.Shield ||
                   platform == Platform.Switch;
        }

        public void Serialize(Stream output)
        {
            var saveGame = this.SaveGame;

            if (IsSupportedPlatform(this.Platform) == false)
            {
                throw new InvalidOperationException("unsupported platform");
            }

            var endian = this.Platform.GetEndian();
            var compressionScheme = this.Platform.GetCompressionScheme();

            byte[] innerUncompressedBytes;
            using (var innerUncompressedData = new MemoryStream())
            {
                if (this._Game == GameKind.PreSequel)
                {
                    // Phase 1: write the TPS schema. The facade (what
                    // the UI edited) transfers into the TPS object;
                    // TPS-only fields ride along untouched.
                    if (this._SaveGameTps == null)
                    {
                        this._SaveGameTps = new WillowTwoSave.WillowTwoPlayerSaveGameTps();
                    }

                    TransferFacadeToTps(saveGame, this._SaveGameTps);

                    if (this.PlayerStats != null)
                    {
                        this._SaveGameTps.StatsData = this.PlayerStats.Serialize(endian);
                    }

                    ProtoSerializer.Serialize(innerUncompressedData, this._SaveGameTps);
                }
                else
                {
                    if (this.PlayerStats != null)
                    {
                        saveGame.StatsData = this.PlayerStats.Serialize(endian);
                    }

                    ProtoSerializer.Serialize(innerUncompressedData, saveGame);
                }
                innerUncompressedData.Position = 0;
                innerUncompressedBytes = innerUncompressedData.ReadBytes((int)innerUncompressedData.Length);
            }

            byte[] innerCompressedBytes;
            using (var innerCompressedData = new MemoryStream())
            {
                var hash = Crc32.Hash(innerUncompressedBytes, 0, innerUncompressedBytes.Length);

                if (compressionScheme != CompressionScheme.None)
                {
                    innerCompressedData.WriteValueS32(0, Endian.Big);
                }

                innerCompressedData.WriteString("WSG");
                innerCompressedData.WriteValueU32(2, endian);
                innerCompressedData.WriteValueU32(hash, endian);
                innerCompressedData.WriteValueS32(innerUncompressedBytes.Length, endian);

                innerCompressedData.WriteBytes(HuffmanCodec.Encode(innerUncompressedBytes));

                if (compressionScheme != CompressionScheme.None)
                {
                    innerCompressedData.Position = 0;
                    innerCompressedData.WriteValueU32((uint)(innerCompressedData.Length - 4), Endian.Big);
                }

                innerCompressedData.Position = 0;
                innerCompressedBytes = innerCompressedData.ReadBytes((int)innerCompressedData.Length);
            }

            if (compressionScheme == CompressionScheme.None)
            {
                output.WriteBytes(innerCompressedBytes);
            }
            else
            {
                Wrap(output, innerCompressedBytes, compressionScheme);
            }
        }

        [Flags]
        public enum DeserializeSettings
        {
            None = 0,
            IgnoreSha1Mismatch = 1 << 0,
            IgnoreCrc32Mismatch = 1 << 1,
            IgnoreReencodeMismatch = 1 << 2,
        }

        public static SaveFile Deserialize(Stream input, Platform platform, DeserializeSettings settings)
        {
            if (IsSupportedPlatform(platform) == false)
            {
                throw new ArgumentException("unsupported platform", nameof(platform));
            }

            if (input.Position + 20 > input.Length)
            {
                throw new SaveCorruptionException("not enough data for save header");
            }

            var check = input.ReadValueU32(Endian.Big);
            if (check == 0x434F4E20)
            {
                throw new SaveFormatException(ConContainerMessage);
            }
            input.Seek(-4, SeekOrigin.Current);

            var compressionScheme = platform.GetCompressionScheme();

            byte[] uncompressedBytes;
            if (compressionScheme == CompressionScheme.None)
            {
                uncompressedBytes = input.ReadBytes((int)(input.Length - input.Position));
            }
            else
            {
                uncompressedBytes = Unwrap(input, compressionScheme, settings);
            }

            using (var outerData = new MemoryStream(uncompressedBytes))
            {
                var endian = platform.GetEndian();

                uint innerSize = compressionScheme == CompressionScheme.None
                    ? (uint)outerData.Length
                    : outerData.ReadValueU32(Endian.Big);

                var magic = outerData.ReadString(3);
                if (magic != "WSG")
                {
                    throw new SaveCorruptionException("invalid magic");
                }

                var version = outerData.ReadValueU32(endian);
                if (version != 2)
                {
                    throw new SaveCorruptionException("invalid or unsupported version");
                }

                var readCRC32Hash = outerData.ReadValueU32(endian);
                var innerUncompressedSize = outerData.ReadValueS32(endian);

                var innerCompressedBytes = outerData.ReadBytes((int)(innerSize - 3 - 4 - 4 - 4));
                var innerUncompressedBytes = HuffmanCodec.Decode(innerCompressedBytes,
                                                                    innerUncompressedSize);
                if (innerUncompressedBytes.Length != innerUncompressedSize)
                {
                    throw new SaveCorruptionException("huffman decompression failure");
                }

                var computedCRC32Hash = Crc32.Hash(innerUncompressedBytes, 0, innerUncompressedBytes.Length);
                if ((settings & DeserializeSettings.IgnoreCrc32Mismatch) == 0 &&
                    computedCRC32Hash != readCRC32Hash)
                {
                    throw new SaveCorruptionException("invalid CRC32 hash");
                }

                // Phase 1 (unified editor): game detection. A save
                // only round-trips byte-identical under its own
                // game's schema (fields 58-62 differ), so strict-
                // parse as Borderlands 2 first, then as The
                // Pre-Sequel. Borderlands 2 error behavior is
                // preserved: if both fail, the BL2 failure throws.
                WillowTwoSave.WillowTwoPlayerSaveGame saveGame;
                PlayerStats playerStats;
                Exception bl2Failure;
                bool bl2Parsed = TryParseBl2(
                    innerUncompressedBytes, endian, settings,
                    out saveGame, out playerStats, out bl2Failure);
                if (bl2Parsed == true &&
                    IsPreSequelPlayerClass(saveGame.PlayerClass) == false)
                {
                    return new SaveFile()
                    {
                        Platform = platform,
                        Game = GameKind.Borderlands2,
                        SaveGame = saveGame,
                        PlayerStats = playerStats,
                    };
                }

                WillowTwoSave.WillowTwoPlayerSaveGameTps saveGameTps;
                PlayerStats playerStatsTps;
                Exception tpsFailure;
                if (TryParseTps(innerUncompressedBytes, endian, settings,
                                out saveGameTps, out playerStatsTps, out tpsFailure) == true)
                {
                    return new SaveFile()
                    {
                        Platform = platform,
                        Game = GameKind.PreSequel,
                        SaveGame = BuildFacade(saveGameTps),
                        SaveGameTps = saveGameTps,
                        PlayerStats = playerStatsTps,
                    };
                }

                if (bl2Parsed == true &&
                    IsPreSequelPlayerClass(saveGame.PlayerClass) == true)
                {
                    // BL2 parsed cleanly but the class says
                    // Pre-Sequel and the TPS strict-parse failed.
                    // Never silently downgrade: opening as BL2
                    // would drop the TPS fields 58-62 on the next
                    // save. Fail loud with the TPS failure instead
                    // (2026-12-02 TPS correctness fix). A BL2 save
                    // that merely fails the re-encode compare
                    // (bl2Parsed == false, saveGame still assigned)
                    // falls through to the real BL2 failure below
                    // instead of this message.
                    throw new SaveCorruptionException(
                        "this looks like a Pre-Sequel save (its class is " +
                        "Pre-Sequel) but it does not parse under the " +
                        "Pre-Sequel save format, so it was not opened " +
                        "as a Borderlands 2 save (that would lose " +
                        "Pre-Sequel data on save): " +
                        (tpsFailure == null ? "unknown error" : tpsFailure.Message));
                }

                throw bl2Failure;
            }
        }

        // ----------------------------------------------------------------
        // Platform auto-detection (2026-12-02, TJRitz fork console
        // P0 pack). The platform used to come only from the Open
        // dialog filter; picking wrong produced a cryptic "invalid
        // SHA1 hash". The file itself carries enough signal to
        // identify its platform: a platform only counts as detected
        // when the FULL strict Deserialize succeeds under it (SHA1,
        // decompression, WSG version/CRC32, Huffman, protobuf and
        // the re-encode compare), so "detected" always means "opens
        // exactly like it would have with the right filter picked".
        // Wrong-platform files still fail closed — detection never
        // guesses past a failed parse.
        // ----------------------------------------------------------------

        public const string ConContainerMessage =
            "This is an Xbox 360 container file (a CON file), not the " +
            "save itself. Open it in Horizon (free), extract the " +
            "SaveGame.sav inside, then open that file here. " +
            "Step-by-step instructions are in the Updates tab under " +
            "Console guides.";

        // Every platform this editor can open, in detection order.
        private static readonly Platform[] _DetectablePlatforms =
        {
            Platform.PC,
            Platform.X360,
            Platform.PS3,
            Platform.PSVita,
            Platform.Shield,
            Platform.Switch,
        };

        public static bool IsConContainer(byte[] data)
        {
            return data != null &&
                   data.Length >= 4 &&
                   data[0] == 0x43 && data[1] == 0x4F &&
                   data[2] == 0x4E && data[3] == 0x20;
        }

        // Returns every platform under which the bytes strictly
        // deserialize. Normally exactly one. PS Vita and NVIDIA
        // SHIELD share endian, compression and asset packing, so a
        // save in that shared format legitimately matches both —
        // the caller decides (the UI asks, unless the save is
        // Pre-Sequel, which never shipped on Vita).
        public static List<Platform> DetectPlatforms(
            byte[] data, DeserializeSettings settings)
        {
            var candidates = new List<Platform>();
            if (data == null || data.Length < 20 ||
                IsConContainer(data) == true)
            {
                return candidates;
            }

            foreach (var platform in _DetectablePlatforms)
            {
                try
                {
                    using (var input = new MemoryStream(data, false))
                    {
                        Deserialize(input, platform, settings);
                    }

                    candidates.Add(platform);
                }
                catch (Exception)
                {
                    // Not this platform (or not a save at all).
                    // Detection only ever reports platforms that
                    // parse cleanly end to end.
                }
            }

            return candidates;
        }

        // Plain-language explanation for a file no platform
        // matched, so the open dialog never has to show a bare
        // "invalid SHA1 hash" again.
        public static string DescribeUndetectedSave(byte[] data)
        {
            if (IsConContainer(data) == true)
            {
                return ConContainerMessage;
            }

            if (data == null || data.Length < 20)
            {
                return "This file is too small to be a Borderlands 2 " +
                       "or Pre-Sequel save. If you copied it from a " +
                       "console, the copy may be incomplete — copy " +
                       "it again and retry.";
            }

            // Switch saves store the inner WSG layer directly, so
            // they start with the WSG magic.
            if (data[0] == (byte)'W' && data[1] == (byte)'S' &&
                data[2] == (byte)'G')
            {
                return "This looks like a Nintendo Switch save, but " +
                       "it failed its integrity checks — the file " +
                       "may be damaged or only partly copied. " +
                       "Re-extract it from the Switch and try again.";
            }

            bool sha1Valid;
            using (var sha1 = System.Security.Cryptography.SHA1.Create())
            {
                var computed = sha1.ComputeHash(data, 20, data.Length - 20);
                sha1Valid = true;
                for (int i = 0; i < 20; i++)
                {
                    if (data[i] != computed[i])
                    {
                        sha1Valid = false;
                        break;
                    }
                }
            }

            if (sha1Valid == true)
            {
                return "This file has a valid Borderlands save " +
                       "wrapper, but its contents did not parse as " +
                       "Borderlands 2 or The Pre-Sequel on any " +
                       "platform (PC, Xbox 360, PlayStation 3, " +
                       "PlayStation Vita, NVIDIA SHIELD or Nintendo " +
                       "Switch). It may be damaged, or a save from " +
                       "a different Borderlands game.";
            }

            return "This does not look like a Borderlands 2 or " +
                   "Pre-Sequel save the editor can open. The usual " +
                   "causes: it is still inside its console " +
                   "container (an Xbox 360 CON file, or a PS3/PS4 " +
                   "save that has not been decrypted yet), it is a " +
                   "save from a different game, or the file is " +
                   "damaged. The Updates tab has step-by-step " +
                   "Console guides for getting saves out of each " +
                   "console.";
        }

        // ----------------------------------------------------------------
        // Phase 1 (unified editor): BL2/TPS detection + facade transfer
        // ----------------------------------------------------------------

        // The Pre-Sequel's six player classes (resource paths from
        // the TPS Player Classes dump). Used only as a secondary
        // detection signal; the strict re-encode compare is primary.
        private static readonly string[] _PreSequelPlayerClasses =
        {
            "Crocus_Baroness.Character.CharClass_Baroness",
            "GD_Enforcer.Character.CharClass_Enforcer",
            "GD_Gladiator.Character.CharClass_Gladiator",
            "GD_Lawbringer.Character.CharClass_Lawbringer",
            "GD_Prototype.Character.CharClass_Prototype",
            "Quince_Doppel.Character.charclass_doppelganger",
        };

        private static bool IsPreSequelPlayerClass(string playerClass)
        {
            if (string.IsNullOrEmpty(playerClass) == true)
            {
                return false;
            }

            foreach (var candidate in _PreSequelPlayerClasses)
            {
                if (string.Equals(candidate, playerClass, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return true;
                }
            }

            return false;
        }

        private static PlayerStats ParsePlayerStats(byte[] statsData, Endian endian)
        {
            if (statsData != null &&
                PlayerStats.IsSupportedVersion(statsData, endian) == true)
            {
                var playerStats = new PlayerStats();
                playerStats.Deserialize(statsData, endian);
                return playerStats;
            }

            return null;
        }

        private static bool TryParseBl2(
            byte[] innerUncompressedBytes,
            Endian endian,
            DeserializeSettings settings,
            out WillowTwoSave.WillowTwoPlayerSaveGame saveGame,
            out PlayerStats playerStats,
            out Exception failure)
        {
            saveGame = null;
            playerStats = null;
            failure = null;

            try
            {
                using (var innerUncompressedData = new MemoryStream(innerUncompressedBytes))
                {
                    saveGame = ProtoSerializer.Deserialize<WillowTwoSave.WillowTwoPlayerSaveGame>(
                        innerUncompressedData);
                }

                playerStats = ParsePlayerStats(saveGame.StatsData, endian);

                if ((settings & DeserializeSettings.IgnoreReencodeMismatch) == 0)
                {
                    using (var testData = new MemoryStream())
                    {
                        byte[] oldStatsData = saveGame.StatsData;
                        if (playerStats != null)
                        {
                            saveGame.StatsData = playerStats.Serialize(endian);
                        }

                        ProtoSerializer.Serialize(testData, saveGame);

                        if (playerStats != null)
                        {
                            saveGame.StatsData = oldStatsData;
                        }

                        testData.Position = 0;
                        var testBytes = testData.ReadBytes((int)testData.Length);
                        if (innerUncompressedBytes.SequenceEqual(testBytes) == false)
                        {
                            throw new SaveCorruptionException("reencode mismatch");
                        }
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                failure = e;
                return false;
            }
        }

        private static bool TryParseTps(
            byte[] innerUncompressedBytes,
            Endian endian,
            DeserializeSettings settings,
            out WillowTwoSave.WillowTwoPlayerSaveGameTps saveGame,
            out PlayerStats playerStats,
            out Exception failure)
        {
            saveGame = null;
            playerStats = null;
            failure = null;

            try
            {
                using (var innerUncompressedData = new MemoryStream(innerUncompressedBytes))
                {
                    saveGame = ProtoSerializer.Deserialize<WillowTwoSave.WillowTwoPlayerSaveGameTps>(
                        innerUncompressedData);
                }

                playerStats = ParsePlayerStats(saveGame.StatsData, endian);

                if ((settings & DeserializeSettings.IgnoreReencodeMismatch) == 0)
                {
                    using (var testData = new MemoryStream())
                    {
                        byte[] oldStatsData = saveGame.StatsData;
                        if (playerStats != null)
                        {
                            saveGame.StatsData = playerStats.Serialize(endian);
                        }

                        ProtoSerializer.Serialize(testData, saveGame);

                        if (playerStats != null)
                        {
                            saveGame.StatsData = oldStatsData;
                        }

                        testData.Position = 0;
                        var testBytes = testData.ReadBytes((int)testData.Length);
                        if (innerUncompressedBytes.SequenceEqual(testBytes) == false)
                        {
                            throw new SaveCorruptionException("reencode mismatch");
                        }
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                failure = e;
                return false;
            }
        }

        // Builds the BL2-shaped facade the UI binds to. Shared
        // fields copy by reference (same list/object instances), so
        // tab edits land on the TPS object's data directly; scalars
        // copy by value and transfer back on serialize.
        private static WillowTwoSave.WillowTwoPlayerSaveGame BuildFacade(
            WillowTwoSave.WillowTwoPlayerSaveGameTps tps)
        {
            var facade = new WillowTwoSave.WillowTwoPlayerSaveGame();
            CopySharedFields(tps, facade);
            facade.VehicleSteeringMode = tps.VehicleSteeringMode;
            return facade;
        }

        private static void TransferFacadeToTps(
            WillowTwoSave.WillowTwoPlayerSaveGame facade,
            WillowTwoSave.WillowTwoPlayerSaveGameTps tps)
        {
            CopySharedFields(facade, tps);
            tps.VehicleSteeringMode = facade.VehicleSteeringMode ?? 0;
        }

        // Every field the two schemas share (1-57 plus the
        // unserialized overpower vestiges). TPS-only fields
        // (BodySwitches, PlayerFlags,
        // DiscoveredInteractiveObjectCompassIcons,
        // SuppressAtmosphereNotifications) are never touched here.
        private static void CopySharedFields(
            WillowTwoSave.WillowTwoPlayerSaveGameTps source,
            WillowTwoSave.WillowTwoPlayerSaveGame target)
        {
            target.PlayerClass = source.PlayerClass;
            target.ExpLevel = source.ExpLevel;
            target.ExpPoints = source.ExpPoints;
            target.GeneralSkillPoints = source.GeneralSkillPoints;
            target.SpecialistSkillPoints = source.SpecialistSkillPoints;
            target.CurrencyOnHand = source.CurrencyOnHand;
            target.PlaythroughsCompleted = source.PlaythroughsCompleted;
            target.SkillData = source.SkillData;
            target.Unknown9 = source.Unknown9;
            target.Unknown10 = source.Unknown10;
            target.ResourceData = source.ResourceData;
            target.ItemData = source.ItemData;
            target.InventorySlotData = source.InventorySlotData;
            target.WeaponData = source.WeaponData;
            target.StatsData = source.StatsData;
            target.VisitedTeleporters = source.VisitedTeleporters;
            target.LastVisitedTeleporter = source.LastVisitedTeleporter;
            target.MissionPlaythroughs = source.MissionPlaythroughs;
            target.UIPreferences = source.UIPreferences;
            target.SaveGameId = source.SaveGameId;
            target.PlotMissionNumber = source.PlotMissionNumber;
            target.Unknown22 = source.Unknown22;
            target.UsedMarketingCodes = source.UsedMarketingCodes;
            target.MarketingCodesNeedingNotification = source.MarketingCodesNeedingNotification;
            target.TotalPlayTime = source.TotalPlayTime;
            target.LastSavedDate = source.LastSavedDate;
            target.DLCExpansionData = source.DLCExpansionData;
            target.Unknown28 = source.Unknown28;
            target.RegionGameStages = source.RegionGameStages;
            target.WorldDiscoveryList = source.WorldDiscoveryList;
            target.IsBadassModeSaveGame = source.IsBadassModeSaveGame;
            target.WeaponMementos = source.WeaponMementos;
            target.ItemMementos = source.ItemMementos;
            target.SaveGuid = source.SaveGuid;
            target.AppliedCustomizations = source.AppliedCustomizations;
            target.BlackMarketUpgrades = source.BlackMarketUpgrades;
            target.ActiveMissionNumber = source.ActiveMissionNumber;
            target.ChallengeList = source.ChallengeList;
            target.LevelChallengeUnlocks = source.LevelChallengeUnlocks;
            target.OneOffLevelChallengeCompletion = source.OneOffLevelChallengeCompletion;
            target.BankSlots = source.BankSlots;
            target.NumChallengePrestiges = source.NumChallengePrestiges;
            target.LockoutList = source.LockoutList;
            target.IsDLCPlayerClass = source.IsDLCPlayerClass;
            target.DLCPlayerClassPackageId = source.DLCPlayerClassPackageId;
            target.FullyExploredAreas = source.FullyExploredAreas;
            target.Unknown47 = source.Unknown47;
            target.NumGoldenKeysNotified = source.NumGoldenKeysNotified;
            target.LastPlaythroughNumber = source.LastPlaythroughNumber;
            target.ShowNewPlaythroughNotification = source.ShowNewPlaythroughNotification;
            target.ReceivedDefaultWeapon = source.ReceivedDefaultWeapon;
            target.QueuedTrainingMessages = source.QueuedTrainingMessages;
            target.PackedItemData = source.PackedItemData;
            target.PackedWeaponData = source.PackedWeaponData;
            target.AwesomeSkillDisabled = source.AwesomeSkillDisabled;
            target.MaxBankSlots = source.MaxBankSlots;
            target.ChosenVehicleCustomizations = source.ChosenVehicleCustomizations;
            target.PlayerHasPlayedInPlaythroughThree = source.PlayerHasPlayedInPlaythroughThree;
            target.NumOverpowerLevelsUnlocked = source.NumOverpowerLevelsUnlocked;
            target.LastOverpowerChoice = source.LastOverpowerChoice;
        }

        private static void CopySharedFields(
            WillowTwoSave.WillowTwoPlayerSaveGame source,
            WillowTwoSave.WillowTwoPlayerSaveGameTps target)
        {
            target.PlayerClass = source.PlayerClass;
            target.ExpLevel = source.ExpLevel;
            target.ExpPoints = source.ExpPoints;
            target.GeneralSkillPoints = source.GeneralSkillPoints;
            target.SpecialistSkillPoints = source.SpecialistSkillPoints;
            target.CurrencyOnHand = source.CurrencyOnHand;
            target.PlaythroughsCompleted = source.PlaythroughsCompleted;
            target.SkillData = source.SkillData;
            target.Unknown9 = source.Unknown9;
            target.Unknown10 = source.Unknown10;
            target.ResourceData = source.ResourceData;
            target.ItemData = source.ItemData;
            target.InventorySlotData = source.InventorySlotData;
            target.WeaponData = source.WeaponData;
            target.StatsData = source.StatsData;
            target.VisitedTeleporters = source.VisitedTeleporters;
            target.LastVisitedTeleporter = source.LastVisitedTeleporter;
            target.MissionPlaythroughs = source.MissionPlaythroughs;
            target.UIPreferences = source.UIPreferences;
            target.SaveGameId = source.SaveGameId;
            target.PlotMissionNumber = source.PlotMissionNumber;
            target.Unknown22 = source.Unknown22;
            target.UsedMarketingCodes = source.UsedMarketingCodes;
            target.MarketingCodesNeedingNotification = source.MarketingCodesNeedingNotification;
            target.TotalPlayTime = source.TotalPlayTime;
            target.LastSavedDate = source.LastSavedDate;
            target.DLCExpansionData = source.DLCExpansionData;
            target.Unknown28 = source.Unknown28;
            target.RegionGameStages = source.RegionGameStages;
            target.WorldDiscoveryList = source.WorldDiscoveryList;
            target.IsBadassModeSaveGame = source.IsBadassModeSaveGame;
            target.WeaponMementos = source.WeaponMementos;
            target.ItemMementos = source.ItemMementos;
            target.SaveGuid = source.SaveGuid;
            target.AppliedCustomizations = source.AppliedCustomizations;
            target.BlackMarketUpgrades = source.BlackMarketUpgrades;
            target.ActiveMissionNumber = source.ActiveMissionNumber;
            target.ChallengeList = source.ChallengeList;
            target.LevelChallengeUnlocks = source.LevelChallengeUnlocks;
            target.OneOffLevelChallengeCompletion = source.OneOffLevelChallengeCompletion;
            target.BankSlots = source.BankSlots;
            target.NumChallengePrestiges = source.NumChallengePrestiges;
            target.LockoutList = source.LockoutList;
            target.IsDLCPlayerClass = source.IsDLCPlayerClass;
            target.DLCPlayerClassPackageId = source.DLCPlayerClassPackageId;
            target.FullyExploredAreas = source.FullyExploredAreas;
            target.Unknown47 = source.Unknown47;
            target.NumGoldenKeysNotified = source.NumGoldenKeysNotified;
            target.LastPlaythroughNumber = source.LastPlaythroughNumber;
            target.ShowNewPlaythroughNotification = source.ShowNewPlaythroughNotification;
            target.ReceivedDefaultWeapon = source.ReceivedDefaultWeapon;
            target.QueuedTrainingMessages = source.QueuedTrainingMessages;
            target.PackedItemData = source.PackedItemData;
            target.PackedWeaponData = source.PackedWeaponData;
            target.AwesomeSkillDisabled = source.AwesomeSkillDisabled;
            target.MaxBankSlots = source.MaxBankSlots;
            target.ChosenVehicleCustomizations = source.ChosenVehicleCustomizations;
            target.PlayerHasPlayedInPlaythroughThree = source.PlayerHasPlayedInPlaythroughThree;
            target.NumOverpowerLevelsUnlocked = source.NumOverpowerLevelsUnlocked;
            target.LastOverpowerChoice = source.LastOverpowerChoice;
        }

        // Strict check of the outer wrapper (SHA1 header + block
        // table) of a wrapped file, for verifying bytes the editor
        // itself just wrote. Unwrap/Deserialize deliberately stay
        // tolerant when READING (their Min() accepts the old
        // BlockSize-for-last-block table, so saves written by older
        // builds still open and can be repaired by re-saving), but
        // bytes about to replace a user's save must satisfy the
        // strict rules a game loader applies:
        //   * the SHA1 covers every byte after the 20-byte hash;
        //   * when the payload exceeds BlockSize, the block count is
        //     exactly ceil(total / BlockSize);
        //   * each block's stored uncompressed size is exactly
        //     min(BlockSize, bytes remaining) -- the last block
        //     stores its real partial size, not BlockSize;
        //   * the compressed blocks exactly fill the file: no gap,
        //     no trailing bytes.
        // Throws SaveCorruptionException on any mismatch.
        internal static void VerifyOuterWrapper(byte[] data)
        {
            if (data == null || data.Length < 24)
            {
                throw new SaveCorruptionException(
                    "written file is too small for a save header");
            }

            byte[] computedHash;
            using (var sha1 = System.Security.Cryptography.SHA1.Create())
            {
                computedHash = sha1.ComputeHash(data, 20, data.Length - 20);
            }

            var readHash = new byte[20];
            Array.Copy(data, 0, readHash, 0, 20);
            if (readHash.SequenceEqual(computedHash) == false)
            {
                throw new SaveCorruptionException("invalid SHA1 hash");
            }

            uint totalUncompressedSize = (uint)(
                (data[20] << 24) | (data[21] << 16) |
                (data[22] << 8) | data[23]);
            if (totalUncompressedSize == 0)
            {
                throw new SaveCorruptionException(
                    "written file has a zero uncompressed size");
            }

            if (totalUncompressedSize <= BlockSize)
            {
                // Single compressed stream fills the rest of the
                // file; the decompression checks in Deserialize
                // prove it decodes to totalUncompressedSize bytes.
                return;
            }

            int bodyOffset = 24;
            if (data.Length < bodyOffset + 4)
            {
                throw new SaveCorruptionException(
                    "written file is missing its block table");
            }

            uint blockCount = (uint)(
                (data[bodyOffset] << 24) | (data[bodyOffset + 1] << 16) |
                (data[bodyOffset + 2] << 8) | data[bodyOffset + 3]);
            uint expectedBlockCount =
                (totalUncompressedSize + BlockSize - 1) / BlockSize;
            if (blockCount != expectedBlockCount)
            {
                throw new SaveCorruptionException(
                    "written file has a wrong block count");
            }

            long tableEnd = bodyOffset + 4 + (blockCount * 8L);
            if (tableEnd > data.Length)
            {
                throw new SaveCorruptionException(
                    "written file has a truncated block table");
            }

            long compressedOffset = tableEnd;
            uint remaining = totalUncompressedSize;
            for (uint i = 0; i < blockCount; i++)
            {
                int entryOffset = bodyOffset + 4 + (int)(i * 8);
                uint compressedSize = (uint)(
                    (data[entryOffset] << 24) | (data[entryOffset + 1] << 16) |
                    (data[entryOffset + 2] << 8) | data[entryOffset + 3]);
                uint uncompressedSize = (uint)(
                    (data[entryOffset + 4] << 24) | (data[entryOffset + 5] << 16) |
                    (data[entryOffset + 6] << 8) | data[entryOffset + 7]);
                uint expectedUncompressedSize =
                    Math.Min((uint)BlockSize, remaining);
                if (uncompressedSize != expectedUncompressedSize)
                {
                    throw new SaveCorruptionException(
                        "written file has a wrong block uncompressed size");
                }

                compressedOffset += compressedSize;
                remaining -= uncompressedSize;
            }

            if (remaining != 0 || compressedOffset != data.Length)
            {
                throw new SaveCorruptionException(
                    "written file's blocks do not exactly fill the file");
            }
        }

        // Full self-check of serialized save bytes, run before the
        // bytes are allowed to replace the user's file: the strict
        // outer-wrapper check above (SHA1 + block table), then a
        // complete Deserialize (SHA1 + CRC32 + Huffman + protobuf)
        // to prove the payload itself loads. The re-encode check is
        // skipped on purpose: byte-for-byte write verification is
        // the caller's job, and re-encode strictness is the
        // editor's own round-trip opinion, not a game requirement.
        // Throws SaveCorruptionException on any failure.
        public static void VerifySerialized(byte[] data, Platform platform)
        {
            if (IsSupportedPlatform(platform) == false)
            {
                throw new ArgumentException("unsupported platform", nameof(platform));
            }

            if (data == null || data.Length == 0)
            {
                throw new SaveCorruptionException("written save is empty");
            }

            if (platform.GetCompressionScheme() != CompressionScheme.None)
            {
                VerifyOuterWrapper(data);
            }

            using (var input = new MemoryStream(data))
            {
                Deserialize(
                    input,
                    platform,
                    DeserializeSettings.IgnoreReencodeMismatch);
            }
        }

        // Engine cutover (stream 5, phase 1): the BL2/TPS outer
        // container -- SHA-1 header, block table, LZO and zlib
        // compression -- is TJ's SaveFormats now
        // (WillowTwoContainer), for character saves and, through
        // ProfileFile, profile.bin alike. The protobuf models
        // above this layer are still the inherited ones; they are
        // the next gate. MiniLZO and SharpZipLib left the editor
        // with this change: TJ's LZO1X and zlib codecs produce
        // valid streams the games and the old readers decode, and
        // TJ's readers decode every stream the old writers and
        // the games produced (Gate 1 corpus, 84/84 byte-identical
        // untouched round-trips; cross-load checks in the test
        // harness). Compressed bytes differ from MiniLZO's match
        // choices, exactly as MiniLZO's differed from the game's;
        // the decompressed payload is byte-identical.
        //
        // Internal (not private) so ProfileFile reuses this exact
        // outer-layer code -- one SHA1 computation, one block table --
        // instead of carrying its own copy.
        internal static void Wrap(Stream output, byte[] bytes, CompressionScheme compressionScheme)
        {
            byte[] wrapped;
            try
            {
                wrapped = WillowTwoContainer.Wrap(bytes, ToWillowTwoCompression(compressionScheme));
            }
            catch (TjSaveCorruptionException e)
            {
                throw new SaveCorruptionException(e.Message, e);
            }

            output.Write(wrapped, 0, wrapped.Length);
        }

        // Stream.Read is not required to fill the whole request in
        // one call; loop until the count is satisfied or the stream
        // ends. Returns the total number of bytes read.
        private static int ReadFully(Stream stream, byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, offset + total, count - total);
                if (read <= 0)
                {
                    break;
                }
                total += read;
            }
            return total;
        }

        internal static byte[] Unwrap(Stream input, CompressionScheme compressionScheme, DeserializeSettings settings)
        {
            // Hash range: every byte after the 20-byte hash, wherever
            // the stream started -- read from the current position to
            // the end and hand the whole wrapped file to TJ's
            // container, which verifies the SHA1 (unless ignored)
            // and decompresses.
            var remaining = (int)(input.Length - input.Position);
            var data = new byte[remaining];
            if (ReadFully(input, data, 0, remaining) != remaining)
            {
                throw new SaveCorruptionException("not enough data for save header");
            }

            try
            {
                return WillowTwoContainer.Unwrap(
                    data,
                    ToWillowTwoCompression(compressionScheme),
                    (settings & DeserializeSettings.IgnoreSha1Mismatch) != 0);
            }
            catch (TjSaveCorruptionException e)
            {
                throw new SaveCorruptionException(e.Message, e);
            }
        }

        private static WillowTwoCompression ToWillowTwoCompression(CompressionScheme compressionScheme)
        {
            switch (compressionScheme)
            {
                case CompressionScheme.LZO:
                    return WillowTwoCompression.Lzo;
                case CompressionScheme.Zlib:
                    return WillowTwoCompression.Zlib;
                default:
                    // CompressionScheme.None never reaches Wrap/Unwrap:
                    // Switch saves are the bare inner stream and
                    // Serialize/Deserialize handle them before here.
                    // Keep the old contract if that ever changes.
                    throw new InvalidOperationException("unsupported compression scheme");
            }
        }

        #region INotifyPropertyChanged Members
        public event PropertyChangedEventHandler PropertyChanged;

        private void NotifyOfPropertyChange(string propertyName)
        {
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }
}
