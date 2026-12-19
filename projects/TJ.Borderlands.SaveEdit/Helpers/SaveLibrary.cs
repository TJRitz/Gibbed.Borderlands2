/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-12-02).
 *
 * Save Library: discovery, describing and grouping behind the
 * save library sidebar.
 *
 * This is a new file written for the fork, not part of the original
 * software. Based on Gibbed's Borderlands 2 Save Editor
 * (Copyright (c) 2019 Rick), released under the zlib license:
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

// Added 2026-12-02 (TJRitz fork): the Save Library sidebar
// (Terry's ask — the editor finds your saves itself, grouped by
// game, and one click opens one; no file dialog needed). This
// file is the engine: discovery (the usual save folders, Steam's
// userdata copies, and folders the user pointed at), describing
// (character name/class/level/playthrough plus the equipped
// gear's display names, so a row says "Maya · Siren · Level 80"
// with her guns named instead of "Save0001"), and grouping.
//
// Game-agnostic by design (Terry, 2026-12-02): the sidebar
// applies to every game with an inventory system. A per-game
// ISaveDescriber turns a file into a SaveLibraryEntry; the row
// model, grouping and UI never change per game. Borderlands 2
// and The Pre-Sequel share the WillowTwo format, so one
// describer covers both and reports each save's real game.
// Borderlands 1 joined with its editor phase, Borderlands 3
// and Wonderlands on 2026-12-18 through the shared Oak
// describer, and Borderlands 4 on 2026-12-19 through its
// own describer, with no sidebar rework.
//
// Dedupe: describing reuses Search Saves' engine —
// SaveSearchIndexer.TryLoadSaveDetected (the platform-detecting
// sibling of its loader), SaveSearchIndexer.WithGame (the
// atomic game switch that keeps the open save untouched),
// SaveSearchIndexer.ReadSaveHeader, and SlotDisplay's naming
// (the same names the Backpack list shows). There is no second
// scanner and no second naming system. Discovery reuses
// SaveLoad.GameSavePath and SteamCloudCheck.FindSteamPath.
//
// Efficiency: describing reads the whole save (the format has
// no header-only shortcut worth trusting) but decodes only the
// equipped slots — a handful of items, not the backpack. Results
// are cached per file (path + length + last-write time), so a
// rescan of unchanged saves is instant and only new or edited
// saves are re-read. A file no describer can read becomes a
// plainly marked row with the reason — the scan never fails
// over one bad file (warn-only, like everything else here).

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using TJ.Borderlands.SaveFormats.WillowTwo;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveFormats.WillowTwo.Models;
using TJ.Borderlands.SaveEdit.Games;

namespace TJ.Borderlands.SaveEdit
{
    // One save in the library. Plain detached data computed at
    // describe time; nothing here references the open save.
    // IsCurrentlyOpen is the one live flag (the shell flips it
    // when a save opens or closes), so the entry raises
    // PropertyChanged for that alone.
    internal sealed class SaveLibraryEntry : INotifyPropertyChanged
    {
        public string FilePath { get; set; }
        public string FileName { get; set; }
        public DateTime LastModified { get; set; }

        public bool IsReadable { get; set; }
        // Plain-words reason when IsReadable is false.
        public string UnreadableReason { get; set; }

        // Null when unreadable. GameName is the grouping key the
        // UI shows ("Borderlands 2", "The Pre-Sequel", ...).
        public GameKind? Game { get; set; }
        public string GameName { get; set; }
        public string PlatformName { get; set; }

        public string CharacterName { get; set; }
        public string CharacterClass { get; set; }
        public int Level { get; set; }
        // Profile files (Borderlands 3 profile.sav) are not
        // characters: the row names the profile and summarizes
        // keys/bank instead of inventing a Level 0 character.
        public bool IsProfile { get; set; }
        public string ProfileSummary { get; set; }
        // "UVHM", "TVHM · OP5", ... — empty when unknown.
        public string PlaythroughText { get; set; }

        // Equipped weapon display names in quick-slot order
        // (Up, Down, Left, Right).
        public List<string> EquippedWeapons { get; set; }
        // The rest of the loadout, labelled: shield, grenade mod,
        // class mod, relic / Oz kit — only the slots the save
        // actually has equipped.
        public List<string> EquippedGear { get; set; }

        private bool _IsCurrentlyOpen;
        public bool IsCurrentlyOpen
        {
            get { return this._IsCurrentlyOpen; }
            set
            {
                if (this._IsCurrentlyOpen != value)
                {
                    this._IsCurrentlyOpen = value;
                    var handler = this.PropertyChanged;
                    if (handler != null)
                    {
                        handler(this, new PropertyChangedEventArgs(nameof(IsCurrentlyOpen)));
                    }
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        // "Maya · Siren · Level 80 · UVHM · OP10" — who this save
        // is, at a glance. Unreadable rows lead with the file
        // name, since nothing else is known about them.
        public string TitleLine
        {
            get
            {
                if (this.IsReadable == false)
                {
                    return this.FileName;
                }

                if (this.IsProfile == true)
                {
                    return (this.GameName ?? "Borderlands") + " Profile";
                }

                var title = string.Format(
                    "{0} · {1} · Level {2}",
                    this.CharacterName, this.CharacterClass, this.Level);
                if (string.IsNullOrEmpty(this.PlaythroughText) == false)
                {
                    title += " · " + this.PlaythroughText;
                }
                return title;
            }
        }

        public string WeaponsLine
        {
            get
            {
                if (this.IsReadable == false)
                {
                    return string.Empty;
                }
                if (this.IsProfile == true)
                {
                    return this.ProfileSummary ?? string.Empty;
                }
                if (this.EquippedWeapons == null || this.EquippedWeapons.Count == 0)
                {
                    return "No weapons equipped yet";
                }
                return "Equipped: " + string.Join(", ", this.EquippedWeapons.ToArray());
            }
        }

        public string GearLine
        {
            get
            {
                if (this.IsReadable == false ||
                    this.EquippedGear == null || this.EquippedGear.Count == 0)
                {
                    return string.Empty;
                }
                return string.Join(" · ", this.EquippedGear.ToArray());
            }
        }

        public bool HasGearLine
        {
            get { return string.IsNullOrEmpty(this.GearLine) == false; }
        }

        // The small print: file name, platform when it isn't PC,
        // and when the save was last written.
        public string SubLine
        {
            get
            {
                var parts = new List<string>();
                if (this.IsReadable == true)
                {
                    parts.Add(this.FileName);
                }
                if (string.IsNullOrEmpty(this.PlatformName) == false &&
                    this.PlatformName != "PC")
                {
                    parts.Add(this.PlatformName);
                }
                parts.Add(this.LastModified.ToString("MMM d, yyyy h:mm tt"));
                return string.Join(" · ", parts.ToArray());
            }
        }

        public string UnreadableLine
        {
            get
            {
                return this.IsReadable == true
                    ? string.Empty
                    : "Couldn't be read — " + this.UnreadableReason;
            }
        }
    }

    internal sealed class SaveLibraryGroup
    {
        public string GameName { get; set; }
        public List<SaveLibraryEntry> Entries { get; set; }

        public string HeaderText
        {
            get
            {
                return string.Format(
                    "{0} ({1})", this.GameName, this.Entries.Count);
            }
        }
    }

    // Turns one file into a library row. TryDescribe returns
    // false when the file is not this describer's kind of save
    // at all (another game's describer may claim it); a claimed
    // file always produces an entry, readable or plainly marked
    // unreadable with the reason.
    internal interface ISaveDescriber
    {
        bool TryDescribe(string path, out SaveLibraryEntry entry);
    }

    internal static class SaveDescribers
    {
        // Order matters only when formats could overlap. The
        // Oak describer claims GVAS files first so a
        // Borderlands 3 or Wonderlands save can never fall
        // into the WillowTwo loader.
        public static readonly ISaveDescriber[] All = new ISaveDescriber[]
        {
            new Bl4SaveDescriber(),
            new OakSaveDescriber(),
            new Bl1SaveDescriber(),
            new WillowTwoSaveDescriber(),
        };
    }



    // Borderlands 4 (Oak2 format, 2026-12-19). The account
    // folder in the path names the encryption key
    // (SaveGames\<account id>\Profiles\); the describer
    // derives it from the path, decrypts locally, and
    // describes the character or profile. The id is never
    // logged, shown in a row or sent anywhere. A file whose
    // path carries no account folder is not claimed here —
    // opening it by hand asks for the id instead.
    internal sealed class Bl4SaveDescriber : ISaveDescriber
    {
        public bool TryDescribe(string path, out SaveLibraryEntry entry)
        {
            entry = null;
            TJ.Borderlands.SaveFormats.Oak2Account account;
            if (TJ.Borderlands.SaveFormats.Oak2Account.TryFromPath(path, out account) == false)
            {
                return false;
            }
            bool bl4Path = path.IndexOf(
                "Borderlands 4", StringComparison.OrdinalIgnoreCase) >= 0;
            if (bl4Path == false &&
                path.IndexOf("SaveGames", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }

            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch
            {
                return false;
            }
            if (bytes.Length == 0 || bytes.Length % 16 != 0)
            {
                return false;
            }

            TJ.Borderlands.SaveFormats.Oak2SaveFile save;
            try
            {
                save = account.Open(bytes);
            }
            catch
            {
                // Not decryptable under the folder account:
                // another game's SaveGames tree, or a corrupt
                // file. Only claim it when the path names
                // Borderlands 4, with the plain reason.
                if (bl4Path == false)
                {
                    return false;
                }
                entry = new SaveLibraryEntry()
                {
                    FilePath = path,
                    FileName = Path.GetFileName(path),
                    PlatformName = "PC",
                    Game = GameKind.Borderlands4,
                    GameName = GameModules.For(GameKind.Borderlands4).DisplayName,
                    EquippedWeapons = new List<string>(),
                    EquippedGear = new List<string>(),
                    IsReadable = false,
                    UnreadableReason =
                        "this Borderlands 4 save could not be decrypted with the account id in its folder name",
                };
                try
                {
                    entry.LastModified = File.GetLastWriteTime(path);
                }
                catch
                {
                    entry.LastModified = DateTime.MinValue;
                }
                return true;
            }

            if (save.Kind == TJ.Borderlands.SaveFormats.Oak2SaveKind.Unknown)
            {
                return false;
            }

            entry = new SaveLibraryEntry()
            {
                FilePath = path,
                FileName = Path.GetFileName(path),
                PlatformName = "PC",
                Game = GameKind.Borderlands4,
                GameName = GameModules.For(GameKind.Borderlands4).DisplayName,
                EquippedWeapons = new List<string>(),
                EquippedGear = new List<string>(),
            };
            try
            {
                entry.LastModified = File.GetLastWriteTime(path);
            }
            catch
            {
                entry.LastModified = DateTime.MinValue;
            }

            var yaml = save.YamlText;
            if (save.IsProfile == true)
            {
                entry.IsProfile = true;
                entry.CharacterName = entry.GameName + " Profile";
                entry.CharacterClass = "Profile";
                entry.Level = 0;
                long tokens = 0;
                for (int cardId = 1; cardId <= 5; cardId++)
                {
                    tokens += Bl4SaveFields.GetLong(
                        yaml, 0, "domains", "local", "shared", "currencies",
                        "vaultcard0" + cardId + "_tokens");
                }
                entry.ProfileSummary = string.Format(
                    "{0} Vault Card Token(s) · {1} Bank Item(s)",
                    tokens,
                    Bl4SaveFields.CountSerials(yaml, "Bank"));
                entry.IsReadable = true;
                return true;
            }

            var name = TJ.Borderlands.SaveFormats.Oak2Yaml.GetScalar(
                yaml, "state", "char_name");
            entry.CharacterName = string.IsNullOrEmpty(name) == true
                ? "Unnamed Vault Hunter"
                : name;
            entry.CharacterClass = Bl4SaveFields.ClassDisplayName(
                TJ.Borderlands.SaveFormats.Oak2Yaml.GetScalar(yaml, "state", "class"));
            entry.Level = Bl4SaveFields.ClampToBox(
                Bl4SaveFields.GetListEntryLong(
                    yaml, "Character", "level", 0, "state", "experience"));
            var difficulty = TJ.Borderlands.SaveFormats.Oak2Yaml.GetScalar(
                yaml, "state", "player_difficulty");
            long mayhem = Bl4SaveFields.GetLong(
                yaml, 0, "state", "highest_unlocked_mayhem_level");
            entry.PlaythroughText =
                (string.IsNullOrEmpty(difficulty) == true ? string.Empty : difficulty) +
                (mayhem > 0 ? " · Mayhem " + mayhem : string.Empty);
            int equipped = Bl4SaveFields.CountSerials(yaml, "Equipped");
            if (equipped > 0)
            {
                entry.EquippedWeapons.Add(equipped + " Equipped Item(s)");
            }
            entry.IsReadable = true;
            return true;
        }
    }

    // Borderlands 3 / Wonderlands (GVAS/Oak format,
    // 2026-12-18). Claims GVAS files only: a character or
    // profile from either game is described from the Oak
    // engine; an unknown GVAS file is claimed as plainly
    // unreadable here rather than guessed at or handed to
    // another game's loader.
    // Item serials are not decoded yet, so equipped rows name
    // the filled slots honestly instead of inventing gear
    // names.
    internal sealed class OakSaveDescriber : ISaveDescriber
    {
        public bool TryDescribe(string path, out SaveLibraryEntry entry)
        {
            entry = null;
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch
            {
                return false;
            }

            if (TJ.Borderlands.SaveFormats.OakSaveFile.IsOakSave(bytes) == false)
            {
                return false;
            }

            entry = new SaveLibraryEntry()
            {
                FilePath = path,
                FileName = Path.GetFileName(path),
                PlatformName = "PC",
                EquippedWeapons = new List<string>(),
                EquippedGear = new List<string>(),
            };
            try
            {
                entry.LastModified = File.GetLastWriteTime(path);
            }
            catch
            {
                entry.LastModified = DateTime.MinValue;
            }

            try
            {
                var save = TJ.Borderlands.SaveFormats.OakSaveFile.Deserialize(bytes);
                if (save.Game != TJ.Borderlands.SaveFormats.OakGame.Borderlands3 &&
                    save.Game != TJ.Borderlands.SaveFormats.OakGame.Wonderlands)
                {
                    entry.IsReadable = false;
                    entry.UnreadableReason =
                        "this GVAS save class (" + save.SaveClassName +
                        ") is not a Borderlands 3 or Wonderlands character or profile I recognize";
                    return true;
                }

                bool isWonderlands =
                    save.Game == TJ.Borderlands.SaveFormats.OakGame.Wonderlands;
                entry.Game = isWonderlands == true
                    ? GameKind.Wonderlands
                    : GameKind.Borderlands3;
                entry.GameName = GameModules.For(entry.Game.Value).DisplayName;

                if (save.IsHeaderOnly == true)
                {
                    entry.IsReadable = false;
                    entry.UnreadableReason =
                        "this " + entry.GameName +
                        " file is only a header stub with no character data in it";
                    return true;
                }

                if (save.IsProfile == true)
                {
                    entry.IsProfile = true;
                    entry.CharacterName = entry.GameName + " Profile";
                    entry.CharacterClass = "Profile";
                    entry.Level = 0;
                    entry.ProfileSummary = isWonderlands == true
                        ? string.Format(
                            "{0} Skeleton Key(s) · Myth Rank {1} · {2} Bank Item(s) · {3} Lost Loot Item(s)",
                            save.GetCategoryQuantity(TJ.Borderlands.SaveFormats.OakSaveFile.SkeletonKeyCategoryHash),
                            save.MythRank,
                            save.BankItemCount,
                            save.LostLootItemCount)
                        : string.Format(
                            "{0} Golden Key(s) · {1} Diamond Key(s) · Vault Card Keys {2}/{3}/{4} · {5} Bank Item(s) · {6} Lost Loot Item(s)",
                            save.GetCategoryQuantity(TJ.Borderlands.SaveFormats.OakSaveFile.GoldenKeyCategoryHash),
                            save.GetCategoryQuantity(TJ.Borderlands.SaveFormats.OakSaveFile.DiamondKeyCategoryHash),
                            save.GetCategoryQuantity(TJ.Borderlands.SaveFormats.OakSaveFile.VaultCard1KeyCategoryHash),
                            save.GetCategoryQuantity(TJ.Borderlands.SaveFormats.OakSaveFile.VaultCard2KeyCategoryHash),
                            save.GetCategoryQuantity(TJ.Borderlands.SaveFormats.OakSaveFile.VaultCard3KeyCategoryHash),
                            save.BankItemCount,
                            save.LostLootItemCount);
                    entry.IsReadable = true;
                    return true;
                }

                entry.CharacterName = string.IsNullOrEmpty(save.CharacterName) == true
                    ? (isWonderlands == true ? "Unnamed Fate Maker" : "Unnamed Vault Hunter")
                    : save.CharacterName;
                if (isWonderlands == true)
                {
                    var primary = TJ.Borderlands.GameInfo.Oak.OakData.WonderlandsClassDisplayName(
                        save.WonderlandsPrimaryClassPath);
                    var secondaryPath = save.WonderlandsSecondaryClassPath;
                    entry.CharacterClass = string.IsNullOrEmpty(secondaryPath) == true
                        ? primary
                        : primary + " / " +
                          TJ.Borderlands.GameInfo.Oak.OakData.WonderlandsClassDisplayName(secondaryPath);
                    entry.Level =
                        TJ.Borderlands.GameInfo.Oak.OakData.WonderlandsLevelForExperience(save.ExperiencePoints);
                    var playthrough =
                        TJ.Borderlands.GameInfo.Oak.OakData.PlaythroughDisplayName(
                            GameKind.Wonderlands, save.LastPlaythroughIndex);
                    int chaos = save.GetChaosLevel(save.LastPlaythroughIndex);
                    entry.PlaythroughText = chaos > 0
                        ? playthrough + " · Chaos " + chaos
                        : playthrough;
                }
                else
                {
                    entry.CharacterClass =
                        TJ.Borderlands.GameInfo.Oak.OakData.Borderlands3ClassDisplayName(save.PlayerClassPath);
                    entry.Level =
                        TJ.Borderlands.GameInfo.Oak.OakData.Borderlands3LevelForExperience(save.ExperiencePoints);
                    var playthrough =
                        TJ.Borderlands.GameInfo.Oak.OakData.PlaythroughDisplayName(save.LastPlaythroughIndex);
                    int mayhem = save.GetMayhemLevel(save.LastPlaythroughIndex);
                    entry.PlaythroughText = mayhem > 0
                        ? playthrough + " · Mayhem " + mayhem
                        : playthrough;
                }

                int weaponSlotsFilled = 0;
                foreach (var slot in save.EquippedSlots)
                {
                    var slotName =
                        TJ.Borderlands.GameInfo.Oak.OakData.SlotDisplayName(slot.SlotPath);
                    if (isWonderlands == true && slotName == "Shield")
                    {
                        slotName = "Ward";
                    }
                    bool filled = slot.Enabled == true && slot.InventoryIndex >= 0;
                    if (slotName.StartsWith("Weapon ", StringComparison.Ordinal) == true)
                    {
                        if (filled == true)
                        {
                            weaponSlotsFilled++;
                        }
                    }
                    else if (filled == true)
                    {
                        entry.EquippedGear.Add(slotName + ": Equipped");
                    }
                }

                if (weaponSlotsFilled > 0)
                {
                    entry.EquippedWeapons.Add(
                        weaponSlotsFilled + " Weapon Slot(s) Filled");
                }

                entry.IsReadable = true;
            }
            catch (Exception ex)
            {
                entry.IsReadable = false;
                entry.UnreadableReason = ex.Message;
            }

            return true;
        }
    }

    // Borderlands 1 (WSG format, both editions). Claims only
    // files the BL1 detector recognizes; a claimed file that
    // fails the strict parse is listed unreadable with the
    // reason instead of falling through.
    internal sealed class Bl1SaveDescriber : ISaveDescriber
    {
        public bool TryDescribe(string path, out SaveLibraryEntry entry)
        {
            entry = null;
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch
            {
                return false;
            }

            if (TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.IsBl1Save(bytes) == false)
            {
                return false;
            }

            entry = new SaveLibraryEntry()
            {
                FilePath = path,
                FileName = Path.GetFileName(path),
                EquippedWeapons = new List<string>(),
                EquippedGear = new List<string>(),
            };
            try
            {
                entry.LastModified = File.GetLastWriteTime(path);
            }
            catch
            {
                entry.LastModified = DateTime.MinValue;
            }

            entry.Game = GameKind.Borderlands1;
            entry.GameName = GameModules.For(GameKind.Borderlands1).DisplayName;

            try
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame save;
                using (var stream = new MemoryStream(bytes))
                {
                    save = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(stream);
                }

                entry.CharacterName = save.CharacterName;
                entry.CharacterClass = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ClassDisplayName(save.PlayerClass);
                entry.Level = save.Level;
                entry.PlatformName = save.IsEnhanced == true ? "GOTY Enhanced" : "Original GOTY";
                // The two editions keep separate save homes and
                // separate libraries in game, so the library
                // groups them separately too (Terry, 2026-12-04:
                // "separate the saves detection between the
                // game of the year edition and the original").
                entry.GameName = "Borderlands 1 — " + entry.PlatformName;
                entry.PlaythroughText = save.FinishedPlaythrough1 != 0
                    ? "Playthrough 2 unlocked"
                    : "Playthrough 1";
                foreach (var weapon in save.Weapons)
                {
                    if (weapon.EquipSlot >= 1 && weapon.EquipSlot <= 4)
                    {
                        entry.EquippedWeapons.Add(TJ.Borderlands.GameInfo.Bl1.Bl1Data.ObjectDisplayName(
                            weapon.Prefix, weapon.Title, weapon.Type));
                    }
                }

                foreach (var item in save.Items)
                {
                    if (item.EquipSlot == 1)
                    {
                        entry.EquippedGear.Add(TJ.Borderlands.GameInfo.Bl1.Bl1Data.ObjectDisplayName(
                            item.Prefix, item.Title, item.Type));
                    }
                }

                entry.IsReadable = true;
            }
            catch (Exception ex)
            {
                entry.IsReadable = false;
                entry.UnreadableReason = ex.Message;
            }

            return true;
        }
    }

    // Borderlands 2 + The Pre-Sequel (shared WillowTwo format;
    // SaveFile.Deserialize reports each save's real game from
    // its player class, and the entry groups by that).
    internal sealed class WillowTwoSaveDescriber : ISaveDescriber
    {
        public bool TryDescribe(string path, out SaveLibraryEntry entry)
        {
            entry = NewEntry(path);

            string error;
            var saveFile = SaveSearchIndexer.TryLoadSaveDetected(path, out error);
            if (saveFile == null)
            {
                // Not claimed: the file matched no WillowTwo
                // platform, or it is locked in a console
                // container. A container is unambiguously a
                // WillowTwo save the user still has to extract,
                // so claim it with that plain reason; anything
                // else falls through (a future describer may
                // know it, and the scanner's unreadable row
                // carries the explanation either way).
                if (error != null && error == SaveFile.ConContainerMessage)
                {
                    entry.IsReadable = false;
                    entry.UnreadableReason = error;
                    return true;
                }
                entry = null;
                return false;
            }

            entry.Game = saveFile.Game;
            entry.GameName = GameModules.For(saveFile.Game).DisplayName;
            entry.PlatformName = PlatformNames.DisplayName(saveFile.Platform);

            var saveGame = saveFile.SaveGame;
            var described = entry;
            SaveSearchIndexer.WithGame(saveFile.Game, () =>
            {
                string name;
                string className;
                int level;
                SaveSearchIndexer.ReadSaveHeader(saveFile, out name, out className, out level);
                described.CharacterName = name;
                described.CharacterClass = className;
                described.Level = level;
                described.PlaythroughText = PlaythroughText(saveGame, saveFile.Game);
                described.EquippedWeapons = EquippedWeaponNames(saveGame, saveFile);
                described.EquippedGear = EquippedGearNames(saveGame, saveFile);
            });

            entry.IsReadable = true;
            return true;
        }

        private static SaveLibraryEntry NewEntry(string path)
        {
            var entry = new SaveLibraryEntry()
            {
                FilePath = path,
                FileName = Path.GetFileName(path),
                EquippedWeapons = new List<string>(),
                EquippedGear = new List<string>(),
            };
            try
            {
                entry.LastModified = File.GetLastWriteTime(path);
            }
            catch
            {
                entry.LastModified = DateTime.MinValue;
            }
            return entry;
        }

        // "Normal" / "TVHM" / "UVHM" from the playthrough the
        // save was last played in, plus the OP choice on
        // Borderlands 2. Odd values (modded saves) fall back to
        // the plain playthrough number instead of guessing.
        private static string PlaythroughText(
            WillowTwoPlayerSaveGame saveGame, GameKind game)
        {
            if (saveGame == null)
            {
                return string.Empty;
            }

            string text;
            switch (saveGame.LastPlaythroughNumber)
            {
                case 0: text = "Normal"; break;
                case 1: text = "TVHM"; break;
                case 2: text = "UVHM"; break;
                default:
                    text = "Playthrough " + (saveGame.LastPlaythroughNumber + 1);
                    break;
            }

            if (game == GameKind.Borderlands2 &&
                saveGame.LastOverpowerChoice.HasValue == true &&
                saveGame.LastOverpowerChoice.Value > 0)
            {
                text += " · OP" + saveGame.LastOverpowerChoice.Value;
            }
            return text;
        }

        // Equipped weapons in quick-slot order, named the way
        // the Backpack list names them (SlotDisplay). A slot
        // that fails to decode is skipped — the row still
        // describes the save.
        private static List<string> EquippedWeaponNames(
            WillowTwoPlayerSaveGame saveGame, SaveFile saveFile)
        {
            var names = new List<string>();
            if (saveGame == null || saveGame.PackedWeaponData == null)
            {
                return names;
            }

            var equipped = saveGame.PackedWeaponData
                .Where(p => p.QuickSlot != QuickWeaponSlot.None)
                .OrderBy(p => (int)p.QuickSlot);
            foreach (var packed in equipped)
            {
                try
                {
                    var slot = BackpackDataHelper.Decode(
                        packed.InventorySerialNumber, saveFile.Platform);
                    var weapon = slot as BaseWeapon;
                    if (weapon != null)
                    {
                        names.Add(SlotDisplay.WeaponDisplayName(weapon, saveFile.Game));
                    }
                }
                catch
                {
                    // One undecodable slot never sinks the row.
                }
            }
            return names;
        }

        // Shield, grenade mod, class mod and relic / Oz kit by
        // name, in loadout order. Categories come from
        // SlotDisplay.ItemCategory (the Backpack list's kinds);
        // anything else equipped still gets named, after the
        // four loadout slots.
        private static List<string> EquippedGearNames(
            WillowTwoPlayerSaveGame saveGame, SaveFile saveFile)
        {
            var labelled = new List<string>();
            if (saveGame == null || saveGame.PackedItemData == null)
            {
                return labelled;
            }

            var artifactLabel = GameModules.For(saveFile.Game).ArtifactLabel;
            var bySlot = new Dictionary<string, string>();
            var extras = new List<string>();

            foreach (var packed in saveGame.PackedItemData)
            {
                // Negative quantity is a DLC expansion
                // placeholder, not gear (BackpackViewModel
                // treats it the same way).
                if (packed.Equipped == false || packed.Quantity < 0)
                {
                    continue;
                }

                try
                {
                    var slot = BackpackDataHelper.Decode(
                        packed.InventorySerialNumber, saveFile.Platform);
                    var item = slot as BaseItem;
                    if (item == null)
                    {
                        continue;
                    }

                    var name = SlotDisplay.ItemDisplayName(item);
                    var category = SlotDisplay.ItemCategory(item, saveFile.Game);
                    string label = null;
                    if (category == "Shields") label = "Shield";
                    else if (category == "Grenade Mods") label = "Grenade";
                    else if (category == "Class Mods") label = "Class Mod";
                    else if (category == artifactLabel) label = artifactLabel == "Oz Kits" ? "Oz Kit" : "Relic";

                    if (label != null && bySlot.ContainsKey(label) == false)
                    {
                        bySlot[label] = name;
                    }
                    else
                    {
                        extras.Add(name);
                    }
                }
                catch
                {
                    // One undecodable slot never sinks the row.
                }
            }

            foreach (var label in new[] { "Shield", "Grenade", "Class Mod", "Relic", "Oz Kit" })
            {
                string name;
                if (bySlot.TryGetValue(label, out name) == true)
                {
                    labelled.Add(label + ": " + name);
                }
            }
            labelled.AddRange(extras);
            return labelled;
        }
    }

    // Discovery + cached describing + grouping. One instance
    // per library view model; the cache lives as long as the
    // editor does.
    internal sealed class SaveLibraryScanner
    {
        // Steam AppIDs whose userdata folders hold save copies.
        // Borderlands 2's is the same id SteamCloudCheck uses.
        // BL2, TPS, BL1 GOTY, BL1 GOTY Enhanced, BL3,
        // Wonderlands, Borderlands 4.
        private static readonly int[] _SteamAppIds = new[] { 49520, 261640, 8980, 729040, 397540, 1769870, 1285190 };

        private sealed class CacheSlot
        {
            public long Length;
            public long WriteTicks;
            public SaveLibraryEntry Entry;
        }

        private readonly Dictionary<string, CacheSlot> _Cache =
            new Dictionary<string, CacheSlot>(StringComparer.OrdinalIgnoreCase);

        // Diagnostics (and the harness's proof that rescans hit
        // the cache instead of re-reading files).
        public int CacheHits { get; private set; }
        public int CacheMisses { get; private set; }

        // Where the Open dialog should start (2026-12-03,
        // Terry's ask): the folder that actually holds this
        // game's saves, found by looking — the game's SaveData
        // The selected game's own save location, auto-detected:
        // Documents\My Games\<game>\WillowGame\SaveData and its
        // SteamID subfolders. The folder holding the newest
        // .sav wins (the account the user actually plays).
        // Returns null when the game has no saves there.
        public static string GameSaveFolder(GameKind kind)
        {
            string bestFolder = null;
            DateTime bestWrite = DateTime.MinValue;

            var saveData = SaveLoad.GameSavePath(kind);
            if (string.IsNullOrEmpty(saveData) == false)
            {
                ConsiderSaveFolder(saveData, ref bestFolder, ref bestWrite);
                foreach (var sub in SafeSubdirectories(saveData))
                {
                    ConsiderSaveFolder(sub, ref bestFolder, ref bestWrite);
                }
            }

            return bestFolder;
        }

        // One BL1 edition's save home (2026-12-04): the two
        // editions keep separate folders, and each has a plain
        // SaveData level and a Binaries\SaveData variant. The
        // variant holding saves wins (newest .sav); with no saves
        // anywhere, the plain SaveData path is returned so the
        // Settings card can still name where the edition lives.
        public static string Bl1EditionSaveFolder(bool enhanced)
        {
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents) == true)
            {
                return null;
            }

            var edition = enhanced == true
                ? "Borderlands Game of the Year"
                : "Borderlands";
            string bestFolder = null;
            DateTime bestWrite = DateTime.MinValue;
            foreach (var level in new[] { "SaveData", Path.Combine("Binaries", "SaveData") })
            {
                var folder = Path.Combine(documents, "My Games", edition, level);
                ConsiderSaveFolder(folder, ref bestFolder, ref bestWrite);
                foreach (var sub in SafeSubdirectories(folder))
                {
                    ConsiderSaveFolder(sub, ref bestFolder, ref bestWrite);
                }
            }

            return bestFolder ?? Path.Combine(documents, "My Games", edition, "SaveData");
        }

        // root and its SteamID subfolders, Steam's userdata
        // copies for the game's AppID, and the user's own
        // library folders. The folder whose newest .sav is most
        // recent wins (the one the user actually plays from).
        // Returns null when no .sav turns up anywhere.
        public static string BestSaveFolder(
            GameKind kind, IEnumerable<string> customFolders)
        {
            string bestFolder = null;
            DateTime bestWrite = DateTime.MinValue;

            var saveData = SaveLoad.GameSavePath(kind);
            if (string.IsNullOrEmpty(saveData) == false)
            {
                ConsiderSaveFolder(saveData, ref bestFolder, ref bestWrite);
                foreach (var sub in SafeSubdirectories(saveData))
                {
                    ConsiderSaveFolder(sub, ref bestFolder, ref bestWrite);
                }
            }

            int appId = 0;
            int.TryParse(GameModules.For(kind).SteamAppId, out appId);
            if (appId != 0)
            {
                try
                {
                    var steamPath = SteamCloudCheck.FindSteamPath();
                    if (string.IsNullOrEmpty(steamPath) == false)
                    {
                        var userdata = Path.Combine(steamPath, "userdata");
                        foreach (var account in SafeSubdirectories(userdata))
                        {
                            var remote = Path.Combine(
                                account, appId.ToString(), "remote");
                            ConsiderSaveFolder(remote, ref bestFolder, ref bestWrite);
                            ConsiderSaveFolder(Path.Combine(remote, "SaveData"), ref bestFolder, ref bestWrite);
                        }
                    }
                }
                catch
                {
                    // No Steam: the Documents folders above stand.
                }
            }

            if (customFolders != null)
            {
                foreach (var folder in customFolders)
                {
                    if (string.IsNullOrEmpty(folder) == true ||
                        Directory.Exists(folder) == false)
                    {
                        continue;
                    }

                    try
                    {
                        foreach (var file in Directory.GetFiles(
                            folder, "*.sav", SearchOption.AllDirectories))
                        {
                            var write = File.GetLastWriteTimeUtc(file);
                            if (write > bestWrite)
                            {
                                bestWrite = write;
                                bestFolder = Path.GetDirectoryName(file);
                            }
                        }
                    }
                    catch
                    {
                        // Unreadable tree: skip, never fatal.
                    }
                }
            }

            return bestFolder;
        }

        private static void ConsiderSaveFolder(
            string folder, ref string bestFolder, ref DateTime bestWrite)
        {
            if (string.IsNullOrEmpty(folder) == true ||
                Directory.Exists(folder) == false)
            {
                return;
            }

            try
            {
                foreach (var file in Directory.GetFiles(folder, "*.sav"))
                {
                    var write = File.GetLastWriteTimeUtc(file);
                    if (write > bestWrite)
                    {
                        bestWrite = write;
                        bestFolder = folder;
                    }
                }
            }
            catch
            {
                // Unreadable folder: skip, never fatal.
            }
        }

        // Every .sav the library should describe: the games'
        // SaveData folders (root + the SteamID subfolders inside
        // them), Steam's userdata copies, and the user's own
        // folders (searched through their subfolders, since a
        // pointed-at backup tree nests however it nests).
        // De-duplicated by full path; a folder that cannot be
        // listed is skipped, never fatal.
        public List<string> DiscoverFiles(IEnumerable<string> customFolders)
        {
            var found = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var module in GameModules.All)
            {
                var saveData = SaveLoad.GameSavePath(module.Kind);
                if (string.IsNullOrEmpty(saveData) == false)
                {
                    // Oak account folders nest differently per
                    // store (SteamID, Epic account id, sometimes
                    // one more level), so Borderlands 3 and
                    // Wonderlands scan recursively; a flat scan
                    // found the Wonderlands profile and missed
                    // the Fate Makers beside it. Borderlands 4
                    // nests Profiles\client under its account
                    // folder, so it scans recursively too.
                    bool oak = module.Kind == TJ.Borderlands.GameInfo.GameKind.Borderlands3 ||
                               module.Kind == TJ.Borderlands.GameInfo.GameKind.Wonderlands ||
                               module.Kind == TJ.Borderlands.GameInfo.GameKind.Borderlands4;
                    AddFolderFiles(saveData, recursive: oak, found, seen);
                    if (oak == false)
                    {
                        foreach (var sub in SafeSubdirectories(saveData))
                        {
                            AddFolderFiles(sub, recursive: false, found, seen);
                        }
                    }
                }
            }

            // BL1 has two edition folders; GameSavePath returns
            // the first that exists, so scan the other too. Each
            // edition also keeps a Binaries\SaveData variant
            // (2026-12-04: Terry's Enhanced saves live there and
            // the flat scan never saw them) — scan both levels
            // and their subfolders.
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents) == false)
            {
                foreach (var edition in new[] { "Borderlands", "Borderlands Game of the Year" })
                {
                    foreach (var level in new[] { "SaveData", Path.Combine("Binaries", "SaveData") })
                    {
                        var folder = Path.Combine(documents, "My Games", edition, level);
                        if (Directory.Exists(folder) == true)
                        {
                            AddFolderFiles(folder, recursive: true, found, seen);
                        }
                    }
                }
            }

            // Store variants of the Oak folder names: some
            // installs keep Wonderlands under plain
            // "Wonderlands" and Borderlands 3 under "Borderlands3".
            if (string.IsNullOrEmpty(documents) == false)
            {
                foreach (var variant in new[] { "Wonderlands", "Borderlands3" })
                {
                    var folder = Path.Combine(documents, "My Games", variant, "Saved", "SaveGames");
                    if (Directory.Exists(folder) == true)
                    {
                        AddFolderFiles(folder, recursive: true, found, seen);
                    }
                }
            }

            foreach (var steamFolder in SteamSaveFolders())
            {
                // Recursive: cloud layouts vary by game (BL2 keeps
                // saves under a SteamID subfolder, BL1 Enhanced
                // under SaveData), and a flat scan missed them.
                AddFolderFiles(steamFolder, recursive: true, found, seen);
            }

            if (customFolders != null)
            {
                foreach (var folder in customFolders)
                {
                    if (string.IsNullOrEmpty(folder) == false &&
                        Directory.Exists(folder) == true)
                    {
                        AddFolderFiles(folder, recursive: true, found, seen);
                    }
                }
            }

            found.Sort(StringComparer.OrdinalIgnoreCase);
            return found;
        }

        // Steam's per-account save copies:
        // userdata\<account>\<appid>\remote\SaveData (and the
        // remote root, where some installs keep them).
        private static IEnumerable<string> SteamSaveFolders()
        {
            var folders = new List<string>();
            try
            {
                var steamPath = SteamCloudCheck.FindSteamPath();
                if (string.IsNullOrEmpty(steamPath) == true)
                {
                    return folders;
                }

                var userdata = Path.Combine(steamPath, "userdata");
                foreach (var account in SafeSubdirectories(userdata))
                {
                    foreach (var appId in _SteamAppIds)
                    {
                        var remote = Path.Combine(account, appId.ToString(), "remote");
                        folders.Add(remote);
                        folders.Add(Path.Combine(remote, "SaveData"));
                    }
                }
            }
            catch
            {
                // No Steam, no Steam folders — the Documents
                // folders still cover the usual installs.
            }
            return folders;
        }

        // Every .sav under a folder, searched through its
        // subfolders (2026-12-05, Terry's Search Saves report:
        // BL2/TPS saves live one level down in SaveData\<SteamID>,
        // and a flat listing of SaveData found none). A folder
        // that cannot be listed is skipped, never fatal.
        public static List<string> CollectSaveFiles(string folder)
        {
            var found = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(folder) == false &&
                Directory.Exists(folder) == true)
            {
                AddFolderFiles(folder, recursive: true, found, seen);
            }
            found.Sort(StringComparer.OrdinalIgnoreCase);
            return found;
        }

        private static List<string> SafeSubdirectories(string folder)
        {
            try
            {
                if (Directory.Exists(folder) == false)
                {
                    return new List<string>();
                }
                return Directory.GetDirectories(folder).ToList();
            }
            catch
            {
                return new List<string>();
            }
        }

        private static void AddFolderFiles(
            string folder, bool recursive, List<string> found, HashSet<string> seen)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(folder, "*.sav");
            }
            catch
            {
                return;
            }

            foreach (var file in files)
            {
                if (seen.Add(file) == true)
                {
                    found.Add(file);
                }
            }

            if (recursive == true)
            {
                foreach (var sub in SafeSubdirectories(folder))
                {
                    AddFolderFiles(sub, recursive: true, found, seen);
                }
            }
        }

        // Describes one file, from the cache when the file is
        // unchanged (same length and last-write time). A file
        // no describer claims becomes an unreadable row carrying
        // the plainest explanation available.
        public SaveLibraryEntry Describe(string path)
        {
            long length;
            long writeTicks;
            try
            {
                var info = new FileInfo(path);
                length = info.Length;
                writeTicks = info.LastWriteTimeUtc.Ticks;
            }
            catch (Exception ex)
            {
                return Unreadable(path, "the file couldn't be opened (" + ex.Message + ")");
            }

            CacheSlot slot;
            if (this._Cache.TryGetValue(path, out slot) == true &&
                slot.Length == length &&
                slot.WriteTicks == writeTicks)
            {
                this.CacheHits++;
                return slot.Entry;
            }

            this.CacheMisses++;
            var entry = DescribeUncached(path);
            this._Cache[path] = new CacheSlot()
            {
                Length = length,
                WriteTicks = writeTicks,
                Entry = entry,
            };
            return entry;
        }

        // Drops one file's cached description (the editor just
        // wrote that save, so its row must re-read).
        public void Invalidate(string path)
        {
            if (string.IsNullOrEmpty(path) == false)
            {
                this._Cache.Remove(path);
            }
        }

        private static SaveLibraryEntry DescribeUncached(string path)
        {
            ErrorLog.LogAction("LIBRARY describe " + path);
            foreach (var describer in SaveDescribers.All)
            {
                SaveLibraryEntry entry;
                try
                {
                    if (describer.TryDescribe(path, out entry) == true && entry != null)
                    {
                        return entry;
                    }
                }
                catch (Exception ex)
                {
                    // A describer blowing up on one file must not
                    // sink the scan; the row says so plainly.
                    return Unreadable(path, RootMessage(ex));
                }
            }

            return Unreadable(path, UndetectedReason(path));
        }

        // The explanation for a file no describer claimed: the
        // format layer's own plain-words diagnosis when it has
        // one (locked container, wrong game, damaged).
        private static string UndetectedReason(string path)
        {
            try
            {
                var data = File.ReadAllBytes(path);
                return SaveFile.DescribeUndetectedSave(data);
            }
            catch (Exception ex)
            {
                return RootMessage(ex);
            }
        }

        private static SaveLibraryEntry Unreadable(string path, string reason)
        {
            var entry = new SaveLibraryEntry()
            {
                FilePath = path,
                FileName = Path.GetFileName(path),
                IsReadable = false,
                UnreadableReason = reason,
                EquippedWeapons = new List<string>(),
                EquippedGear = new List<string>(),
            };
            try
            {
                entry.LastModified = File.GetLastWriteTime(path);
            }
            catch
            {
                entry.LastModified = DateTime.MinValue;
            }
            return entry;
        }

        private static string RootMessage(Exception ex)
        {
            var root = ex;
            while (root.InnerException != null)
            {
                root = root.InnerException;
            }
            return root.Message;
        }

        // Groups readable entries by game (in GameModules order,
        // so Borderlands 2 leads and future games append),
        // sorted within a group by level (highest first), then
        // character name, then file name. Unreadable entries
        // form one last group so they never hide among real
        // saves. Pure over the entries — unit-testable.
        public static List<SaveLibraryGroup> BuildGroups(
            IEnumerable<SaveLibraryEntry> entries)
        {
            var groups = new List<SaveLibraryGroup>();
            var list = entries == null
                ? new List<SaveLibraryEntry>()
                : entries.ToList();

            foreach (var module in GameModules.All)
            {
                var inGame = list
                    .Where(e => e.IsReadable == true && e.Game == module.Kind)
                    .ToList();
                if (inGame.Count == 0)
                {
                    continue;
                }

                // Borderlands 1's two editions are separate
                // games in every way that matters to saves
                // (separate folders, separate formats), so
                // they get separate groups instead of one
                // lumped "Borderlands 1" pile.
                if (module.Kind == GameKind.Borderlands1)
                {
                    foreach (var edition in new[] { "Original GOTY", "GOTY Enhanced" })
                    {
                        var inEdition = inGame
                            .Where(e => e.PlatformName == edition)
                            .ToList();
                        if (inEdition.Count == 0)
                        {
                            continue;
                        }

                        inEdition.Sort(CompareEntries);
                        groups.Add(new SaveLibraryGroup()
                        {
                            GameName = "Borderlands 1 — " + edition,
                            Entries = inEdition,
                        });
                    }

                    var unknownEdition = inGame
                        .Where(e => e.PlatformName != "Original GOTY" &&
                                    e.PlatformName != "GOTY Enhanced")
                        .ToList();
                    if (unknownEdition.Count > 0)
                    {
                        unknownEdition.Sort(CompareEntries);
                        groups.Add(new SaveLibraryGroup()
                        {
                            GameName = module.DisplayName,
                            Entries = unknownEdition,
                        });
                    }

                    continue;
                }

                inGame.Sort(CompareEntries);
                groups.Add(new SaveLibraryGroup()
                {
                    GameName = module.DisplayName,
                    Entries = inGame,
                });
            }

            // Readable entries whose game has no module yet
            // (a future describer ahead of its editor phase)
            // still group under their own name.
            var ungrouped = list
                .Where(e => e.IsReadable == true &&
                            (e.Game.HasValue == false ||
                             GameModules.All.All(m => m.Kind != e.Game.Value)))
                .GroupBy(e => e.GameName ?? "Other saves");
            foreach (var extra in ungrouped)
            {
                var extraEntries = extra.ToList();
                extraEntries.Sort(CompareEntries);
                groups.Add(new SaveLibraryGroup()
                {
                    GameName = extra.Key,
                    Entries = extraEntries,
                });
            }

            var unreadable = list.Where(e => e.IsReadable == false).ToList();
            if (unreadable.Count > 0)
            {
                unreadable.Sort((a, b) => string.Compare(
                    a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase));
                groups.Add(new SaveLibraryGroup()
                {
                    GameName = "Couldn't be read",
                    Entries = unreadable,
                });
            }

            return groups;
        }

        private static int CompareEntries(SaveLibraryEntry a, SaveLibraryEntry b)
        {
            var byLevel = b.Level.CompareTo(a.Level);
            if (byLevel != 0)
            {
                return byLevel;
            }
            var byName = string.Compare(
                a.CharacterName, b.CharacterName, StringComparison.OrdinalIgnoreCase);
            if (byName != 0)
            {
                return byName;
            }
            return string.Compare(
                a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase);
        }
    }
}
