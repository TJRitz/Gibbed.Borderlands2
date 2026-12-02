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
using Gibbed.Gearbox.Common;
using Gibbed.IO;
using ICSharpCode.SharpZipLib.Zip.Compression.Streams;
using Huffman = Gibbed.Gearbox.Common.Huffman;
using ProtoSerializer = ProtoBuf.Serializer;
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
                var hash = CRC32.Hash(innerUncompressedBytes, 0, innerUncompressedBytes.Length);

                if (compressionScheme != CompressionScheme.None)
                {
                    innerCompressedData.WriteValueS32(0, Endian.Big);
                }

                innerCompressedData.WriteString("WSG");
                innerCompressedData.WriteValueU32(2, endian);
                innerCompressedData.WriteValueU32(hash, endian);
                innerCompressedData.WriteValueS32(innerUncompressedBytes.Length, endian);

                var encoder = new Huffman.Encoder();
                encoder.Build(innerUncompressedBytes);
                innerCompressedData.WriteBytes(encoder.Encode(innerUncompressedBytes));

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
                var innerUncompressedBytes = Huffman.Decoder.Decode(innerCompressedBytes,
                                                                    innerUncompressedSize);
                if (innerUncompressedBytes.Length != innerUncompressedSize)
                {
                    throw new SaveCorruptionException("huffman decompression failure");
                }

                var computedCRC32Hash = CRC32.Hash(innerUncompressedBytes, 0, innerUncompressedBytes.Length);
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
            using (var sha1 = new System.Security.Cryptography.SHA1Managed())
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
            using (var sha1 = new System.Security.Cryptography.SHA1Managed())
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

        // Internal (not private) so ProfileFile reuses this exact
        // outer-layer code -- one SHA1 computation, one block table --
        // instead of carrying its own copy.
        internal static void Wrap(Stream output, byte[] bytes, CompressionScheme compressionScheme)
        {
            byte[] compressedBytes;

            if (bytes.Length <= BlockSize)
            {
                if (compressionScheme == CompressionScheme.LZO)
                {
                    compressedBytes = new byte[bytes.Length +
                                               (bytes.Length / 16) + 64 + 3];
                    var actualCompressedSize = compressedBytes.Length;
                    var result = MiniLZO.LZO.Compress(
                        bytes,
                        0,
                        bytes.Length,
                        compressedBytes,
                        0,
                        ref actualCompressedSize,
                        new MiniLZO.CompressWorkBuffer());
                    if (result != MiniLZO.ErrorCode.Success)
                    {
                        throw new SaveCorruptionException($"LZO compression failure ({result})");
                    }

                    Array.Resize(ref compressedBytes, actualCompressedSize);
                }
                else if (compressionScheme == CompressionScheme.Zlib)
                {
                    using (var temp = new MemoryStream())
                    {
                        var zlib = new DeflaterOutputStream(temp);
                        zlib.WriteBytes(bytes);
                        zlib.Finish();
                        temp.Flush();
                        temp.Position = 0;
                        compressedBytes = temp.ReadBytes((int)temp.Length);
                    }
                }
                else
                {
                    throw new InvalidOperationException("unsupported compression scheme");
                }
            }
            else
            {
                if (compressionScheme == CompressionScheme.LZO)
                {
                    int innerCompressedOffset = 0;
                    int innerCompressedSizeLeft = bytes.Length;

                    using (var blockData = new MemoryStream())
                    {
                        // Ceil(size / BlockSize). The old formula,
                        // (size + BlockSize) / BlockSize, overcounts by
                        // one when size is an exact multiple of
                        // BlockSize, leaving a phantom zero block entry
                        // in the table.
                        var blockCount = (innerCompressedSizeLeft + BlockSize - 1) / BlockSize;
                        blockData.WriteValueS32(blockCount, Endian.Big);

                        blockData.Position = 4 + (blockCount * 8);

                        var blockInfos = new List<Tuple<uint, uint>>();
                        while (innerCompressedSizeLeft > 0)
                        {
                            var blockUncompressedSize = Math.Min(BlockSize, innerCompressedSizeLeft);

                            compressedBytes = new byte[blockUncompressedSize +
                                                       (blockUncompressedSize / 16) + 64 + 3];
                            var actualCompressedSize = compressedBytes.Length;
                            var result = MiniLZO.LZO.Compress(
                                bytes,
                                innerCompressedOffset,
                                blockUncompressedSize,
                                compressedBytes,
                                0,
                                ref actualCompressedSize,
                                new MiniLZO.CompressWorkBuffer());
                            if (result != MiniLZO.ErrorCode.Success)
                            {
                                throw new SaveCorruptionException($"LZO compression failure ({result})");
                            }

                            blockData.Write(compressedBytes, 0, actualCompressedSize);
                            // Store this block's real uncompressed
                            // size. Storing BlockSize for the last
                            // (partial) block was masked by Unwrap's
                            // Min() but a strict loader -- the game --
                            // expects the stored size to match what
                            // the block decompresses to.
                            blockInfos.Add(new Tuple<uint, uint>((uint)actualCompressedSize, (uint)blockUncompressedSize));

                            innerCompressedOffset += blockUncompressedSize;
                            innerCompressedSizeLeft -= blockUncompressedSize;
                        }

                        blockData.Position = 4;
                        foreach (var blockInfo in blockInfos)
                        {
                            blockData.WriteValueU32(blockInfo.Item1, Endian.Big);
                            blockData.WriteValueU32(blockInfo.Item2, Endian.Big);
                        }

                        blockData.Position = 0;
                        compressedBytes = blockData.ReadBytes((int)blockData.Length);
                    }
                }
                else if (compressionScheme == CompressionScheme.Zlib)
                {
                    int innerCompressedOffset = 0;
                    int innerCompressedSizeLeft = bytes.Length;

                    using (var blockData = new MemoryStream())
                    {
                        // Ceil(size / BlockSize). The old formula,
                        // (size + BlockSize) / BlockSize, overcounts by
                        // one when size is an exact multiple of
                        // BlockSize, leaving a phantom zero block entry
                        // in the table.
                        var blockCount = (innerCompressedSizeLeft + BlockSize - 1) / BlockSize;
                        blockData.WriteValueS32(blockCount, Endian.Big);

                        blockData.Position = 4 + (blockCount * 8);

                        var blockInfos = new List<Tuple<uint, uint>>();
                        while (innerCompressedSizeLeft > 0)
                        {
                            var blockUncompressedSize = Math.Min(BlockSize, innerCompressedSizeLeft);

                            using (var temp = new MemoryStream())
                            {
                                var zlib = new DeflaterOutputStream(temp);
                                zlib.Write(bytes, innerCompressedOffset, blockUncompressedSize);
                                zlib.Finish();
                                temp.Flush();

                                temp.Position = 0;
                                compressedBytes = temp.ReadBytes((int)temp.Length);
                            }

                            blockData.WriteBytes(compressedBytes);
                            // Real uncompressed size, as in the LZO
                            // branch above -- not BlockSize for the
                            // last partial block.
                            blockInfos.Add(new Tuple<uint, uint>((uint)compressedBytes.Length, (uint)blockUncompressedSize));

                            innerCompressedOffset += blockUncompressedSize;
                            innerCompressedSizeLeft -= blockUncompressedSize;
                        }

                        blockData.Position = 4;
                        foreach (var blockInfo in blockInfos)
                        {
                            blockData.WriteValueU32(blockInfo.Item1, Endian.Big);
                            blockData.WriteValueU32(blockInfo.Item2, Endian.Big);
                        }

                        blockData.Position = 0;
                        compressedBytes = blockData.ReadBytes((int)blockData.Length);
                    }
                }
                else
                {
                    throw new InvalidOperationException("unsupported platform");
                }
            }

            byte[] uncompressedBytes;
            using (var uncompressedData = new MemoryStream())
            {
                uncompressedData.WriteValueS32(bytes.Length, Endian.Big);
                uncompressedData.WriteBytes(compressedBytes);
                uncompressedData.Position = 0;
                uncompressedBytes = uncompressedData.ReadBytes((int)uncompressedData.Length);
            }

            byte[] computedHash;
            using (var sha1 = new System.Security.Cryptography.SHA1Managed())
            {
                computedHash = sha1.ComputeHash(uncompressedBytes);
            }

            output.WriteBytes(computedHash);
            output.WriteBytes(uncompressedBytes);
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
            var readSha1Hash = input.ReadBytes(20);
            // Hash range: every byte after the 20-byte hash, wherever
            // the stream started -- not Length - 20, which silently
            // hashes the wrong range if the stream was not at 0.
            using (var data = input.ReadToMemoryStream((int)(input.Length - input.Position)))
            {
                byte[] computedSha1Hash;
                using (var sha1 = new System.Security.Cryptography.SHA1Managed())
                {
                    computedSha1Hash = sha1.ComputeHash(data);
                }

                if ((settings & DeserializeSettings.IgnoreSha1Mismatch) == 0 &&
                    readSha1Hash.SequenceEqual(computedSha1Hash) == false)
                {
                    throw new SaveCorruptionException("invalid SHA1 hash");
                }

                data.Position = 0;
                var uncompressedSize = data.ReadValueU32(Endian.Big);

                var uncompressedBytes = new byte[uncompressedSize];
                if (uncompressedSize <= BlockSize)
                {
                    if (compressionScheme == CompressionScheme.LZO)
                    {
                        var actualUncompressedSize = (int)uncompressedSize;
                        var compressedSize = (int)(data.Length - 4);
                        var compressedBytes = data.ReadBytes(compressedSize);
                        var result = MiniLZO.LZO.DecompressSafe(
                            compressedBytes,
                            0,
                            (int)compressedSize,
                            uncompressedBytes,
                            0,
                            ref actualUncompressedSize);
                        if (result != MiniLZO.ErrorCode.Success)
                        {
                            throw new SaveCorruptionException($"LZO decompression failure ({result})");
                        }

                        if (actualUncompressedSize != (int)uncompressedSize)
                        {
                            throw new SaveCorruptionException("LZO decompression failure (uncompressed size mismatch)");
                        }
                    }
                    else if (compressionScheme == CompressionScheme.Zlib)
                    {
                        var compressedSize = (int)(data.Length - 4);
                        using (var temp = data.ReadToMemoryStream(compressedSize))
                        {
                            var zlib = new InflaterInputStream(temp);
                            try
                            {
                                if (ReadFully(zlib, uncompressedBytes, 0, uncompressedBytes.Length) !=
                                    uncompressedBytes.Length)
                                {
                                    throw new SaveCorruptionException(
                                        "zlib decompression failure (uncompressed size mismatch)");
                                }
                            }
                            catch (ICSharpCode.SharpZipLib.SharpZipBaseException e)
                            {
                                throw new SaveCorruptionException($"zlib decompression failure ({e.Message})", e);
                            }
                        }
                    }
                    else
                    {
                        throw new InvalidOperationException("unsupported compression scheme");
                    }
                }
                else
                {
                    if (compressionScheme == CompressionScheme.LZO)
                    {
                        var blockCount = data.ReadValueU32(Endian.Big);
                        var blockInfos = new List<Tuple<uint, uint>>();
                        for (uint i = 0; i < blockCount; i++)
                        {
                            var blockCompressedSize = data.ReadValueU32(Endian.Big);
                            var blockUncompressedSize = data.ReadValueU32(Endian.Big);
                            blockInfos.Add(new Tuple<uint, uint>(blockCompressedSize, blockUncompressedSize));
                        }

                        int uncompressedOffset = 0;
                        int uncompressedSizeLeft = (int)uncompressedSize;
                        foreach (var blockInfo in blockInfos)
                        {
                            var blockUncompressedSize = Math.Min((int)blockInfo.Item2, uncompressedSizeLeft);
                            var actualUncompressedSize = blockUncompressedSize;
                            var compressedSize = (int)blockInfo.Item1;
                            var compressedBytes = data.ReadBytes(compressedSize);
                            var result = MiniLZO.LZO.DecompressSafe(
                                compressedBytes,
                                0,
                                compressedSize,
                                uncompressedBytes,
                                uncompressedOffset,
                                ref actualUncompressedSize);
                            if (result != MiniLZO.ErrorCode.Success)
                            {
                                throw new SaveCorruptionException($"LZO decompression failure ({result})");
                            }

                            if (actualUncompressedSize != blockUncompressedSize)
                            {
                                throw new SaveCorruptionException(
                                    "LZO decompression failure (uncompressed size mismatch)");
                            }

                            uncompressedOffset += blockUncompressedSize;
                            uncompressedSizeLeft -= blockUncompressedSize;
                        }

                        if (uncompressedSizeLeft != 0)
                        {
                            throw new SaveCorruptionException("LZO decompression failure (uncompressed size left != 0)");
                        }
                    }
                    else if (compressionScheme == CompressionScheme.Zlib)
                    {
                        var blockCount = data.ReadValueU32(Endian.Big);
                        var blockInfos = new List<Tuple<uint, uint>>();
                        for (uint i = 0; i < blockCount; i++)
                        {
                            var blockCompressedSize = data.ReadValueU32(Endian.Big);
                            var blockUncompressedSize = data.ReadValueU32(Endian.Big);
                            blockInfos.Add(new Tuple<uint, uint>(blockCompressedSize, blockUncompressedSize));
                        }

                        int uncompressedOffset = 0;
                        int uncompressedSizeLeft = (int)uncompressedSize;
                        foreach (var blockInfo in blockInfos)
                        {
                            var blockUncompressedSize = Math.Min((int)blockInfo.Item2, uncompressedSizeLeft);
                            int actualUncompressedSize;
                            var compressedSize = (int)blockInfo.Item1;

                            using (var temp = data.ReadToMemoryStream(compressedSize))
                            {
                                var zlib = new InflaterInputStream(temp);
                                try
                                {
                                    // Count is this block's size.
                                    // The old code passed the whole
                                    // buffer length, so offset +
                                    // count overran the buffer on
                                    // every block after the first.
                                    actualUncompressedSize = ReadFully(
                                        zlib,
                                        uncompressedBytes,
                                        uncompressedOffset,
                                        blockUncompressedSize);
                                }
                                catch (ICSharpCode.SharpZipLib.SharpZipBaseException e)
                                {
                                    throw new SaveCorruptionException($"zlib decompression failure ({e.Message})", e);
                                }
                            }

                            if (actualUncompressedSize != blockUncompressedSize)
                            {
                                throw new SaveCorruptionException(
                                    "zlib decompression failure (uncompressed size mismatch)");
                            }

                            uncompressedOffset += blockUncompressedSize;
                            uncompressedSizeLeft -= blockUncompressedSize;
                        }

                        if (uncompressedSizeLeft != 0)
                        {
                            throw new SaveCorruptionException("zlib decompression failure (uncompressed size left != 0)");
                        }
                    }
                    else
                    {
                        throw new InvalidOperationException("unsupported compression scheme");
                    }
                }
                return uncompressedBytes;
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
