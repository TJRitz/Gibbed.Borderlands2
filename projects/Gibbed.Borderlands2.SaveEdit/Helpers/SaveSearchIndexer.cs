/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-12-01).
 *
 * Multi-save search indexer: reads save files read-only and builds
 * the searchable gear index behind the Search Saves section.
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

// Added 2026-12-01 (TJRitz fork): Search Saves (NAureliosV's ask —
// search bank/backpack across multiple saves). The indexer reads
// each save with the editor's own load path (SaveFile.Deserialize +
// BackpackDataHelper/BaseDataHelper.Decode, the same calls
// BackpackViewModel.ImportData and BankViewModel.ImportData make)
// but never opens anything for editing: files are opened read-only,
// nothing is written, and the decoded slots are fresh objects owned
// by the index — the open save's view models are never touched.
//
// Isolation (the hard requirement — searching must not disturb the
// open save): slot decoding and naming read the ACTIVE game's data
// set through InfoManager (AssetLibraryManager lookups in
// BaseWeapon.Unpack, name-part lookups in SlotDisplay), so a
// Pre-Sequel file scanned while a Borderlands 2 save is open must
// decode against the Pre-Sequel data. WithGame below switches the
// active game, runs one synchronous chunk of decoding, and restores
// the original game in a finally block. It is only ever called on
// the UI thread and the chunk never yields or pumps messages, so
// no frame can render and no binding can re-read InfoManager while
// the wrong game is active; the open save's view models (which only
// consult InfoManager from property getters during binding/render)
// therefore never observe the switch. The lookups themselves are
// read-only (AssetLibraryManagerHelpers only reads sets, libraries
// and indexes), and the index keeps only detached strings/ints plus
// its own decoded slot clones. SaveFile.Deserialize touches no
// editor state at all (it builds a new SaveFile from the stream).
//
// Chunking: FileIndexer.Step decodes at most a few dozen slots per
// call so the view model can yield to the dispatcher between
// chunks — progress and Cancel stay live even on a folder with
// thousands of items, and no background thread ever races the UI
// thread over InfoManager's active set.
//
// Robustness: a file that fails to load is reported as skipped with
// the reason and the scan continues; a slot that fails to decode is
// counted and skipped without losing the rest of its save. Loads
// use IgnoreReencodeMismatch: re-encode strictness is the editor's
// round-trip opinion for editing, and read-only indexing should
// still find gear in a save the game itself accepts (SHA1, CRC32,
// Huffman and protobuf validity are all still enforced). Game
// detection still works under that setting — a Pre-Sequel save
// routes to the Pre-Sequel parse by its player class (see
// SaveFile.Deserialize).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TJ.Borderlands.SaveFormats.WillowTwo;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;
using TJ.Borderlands.SaveFormats.WillowTwo.Models;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    // One indexed weapon or item. Plain detached data (strings and
    // ints computed at index time) plus the decoded slot clone the
    // details panel computes stats from. Nothing here references
    // the open save.
    internal sealed class IndexedGear
    {
        public string DisplayName { get; set; }
        public string Category { get; set; }
        public bool IsWeapon { get; set; }
        // Weapons only; null for items (item rarity is not in the
        // game data — see PickerBuilder.RarityForBalance).
        public string Rarity { get; set; }
        public int Grade { get; set; }
        public int GameStage { get; set; }
        public string LevelText { get; set; }
        public GameKind Game { get; set; }
        public string GameBadge { get; set; }
        public string GameName { get; set; }
        // "Backpack", "Bank" or "Equipped" (equipped gear lives in
        // the backpack data, so it comes free with the same decode).
        public string Source { get; set; }
        public int Quantity { get; set; }
        public string CharacterName { get; set; }
        public string CharacterClass { get; set; }
        public int CharacterLevel { get; set; }
        public string CharacterLabel { get; set; }
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public string PartsSummary { get; set; }
        public List<PartLine> PartLines { get; set; }
        // BL2(...)/BLOZ(...) code, only when the stored serial
        // round-trips exactly (the same check ImportData makes), so
        // a shown code always reproduces this gear.
        public string Code { get; set; }
        public string SearchText { get; set; }

        // The decoded slot clone (BaseWeapon or BaseItem), owned by
        // the index. Used read-only by the details builder.
        public IPackableSlot Slot { get; set; }

        public string RarityText
        {
            get { return this.Rarity ?? "—"; }
        }

        public string SubLine
        {
            get
            {
                return string.Format(
                    "{0} • {1} • Lv {2} • {3} ({4}) • {5}",
                    this.Category,
                    this.RarityText,
                    this.LevelText,
                    this.CharacterLabel,
                    this.FileName,
                    this.Source);
            }
        }
    }

    internal sealed class PartLine
    {
        public string Slot { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
    }

    internal sealed class SkippedSave
    {
        public string FileName { get; set; }
        public string Reason { get; set; }
    }

    // Everything the read-only details panel shows for one result.
    internal sealed class GearDetails
    {
        public string Title { get; set; }
        public string HeaderText { get; set; }
        public List<PartLine> PartLines { get; set; }
        public List<GearStatLine> StatLines { get; set; }
        public string PartEffectsText { get; set; }
        public string GodRollText { get; set; }
        public string Message { get; set; }
        public string Code { get; set; }

        public bool HasStatLines
        {
            get { return this.StatLines != null && this.StatLines.Count > 0; }
        }

        public bool HasPartEffects
        {
            get { return string.IsNullOrEmpty(this.PartEffectsText) == false; }
        }

        public bool HasGodRoll
        {
            get { return string.IsNullOrEmpty(this.GodRollText) == false; }
        }

        public bool HasMessage
        {
            get { return string.IsNullOrEmpty(this.Message) == false; }
        }

        public bool HasCode
        {
            get { return string.IsNullOrEmpty(this.Code) == false; }
        }
    }

    internal static class SaveSearchIndexer
    {
        // Runs action with game's data set active, restoring the
        // previously active game afterwards even on failure. UI
        // thread only; action must be synchronous and must not pump
        // messages (see the isolation note at the top of this file).
        internal static void WithGame(GameKind game, System.Action action)
        {
            var original = GameModules.Current.Kind;
            try
            {
                if (original != game)
                {
                    GameModules.SetCurrent(game);
                }

                action();
            }
            finally
            {
                if (GameModules.Current.Kind != original)
                {
                    GameModules.SetCurrent(original);
                }
            }
        }

        // Loads one save file read-only. Returns null and sets
        // error when the file cannot be read as a PC save.
        internal static SaveFile TryLoadSave(string path, out string error)
        {
            error = null;
            try
            {
                using (var input = File.OpenRead(path))
                {
                    return SaveFile.Deserialize(
                        input,
                        Platform.PC,
                        SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
                }
            }
            catch (Exception ex)
            {
                error = RootMessage(ex);
                return null;
            }
        }

        // Added 2026-12-02 (TJRitz fork, Save Library): the
        // platform-detecting sibling of TryLoadSave. The Save
        // Library describes console saves too (they open fine
        // through SaveOpenHelper), so its read-only load detects
        // the platform from the file instead of assuming PC —
        // but without SaveOpenHelper's dialogs: a scan must never
        // pop a message box. The PS Vita / SHIELD pair parses
        // identically either way, so the first candidate is fine
        // for describing; opening still goes through
        // SaveOpenHelper, which asks. Returns null and sets error
        // when no platform matches or the parse fails.
        internal static SaveFile TryLoadSaveDetected(string path, out string error)
        {
            error = null;
            try
            {
                var data = File.ReadAllBytes(path);
                if (SaveFile.IsConContainer(data) == true)
                {
                    error = SaveFile.ConContainerMessage;
                    return null;
                }

                var candidates = SaveFile.DetectPlatforms(
                    data,
                    SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
                if (candidates.Count == 0)
                {
                    error = SaveFile.DescribeUndetectedSave(data);
                    return null;
                }

                using (var input = new MemoryStream(data, false))
                {
                    return SaveFile.Deserialize(
                        input,
                        candidates[0],
                        SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
                }
            }
            catch (Exception ex)
            {
                error = RootMessage(ex);
                return null;
            }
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

        // The character header every read-only reader needs: name,
        // class display name and level. Shared by FileIndexer
        // (Search Saves) and the Save Library describer so both
        // name a character identically. Class lookup reads the
        // active game's data — call inside WithGame(saveFile.Game).
        internal static void ReadSaveHeader(
            SaveFile saveFile,
            out string characterName,
            out string characterClass,
            out int characterLevel)
        {
            var saveGame = saveFile == null ? null : saveFile.SaveGame;
            characterName = "(unnamed)";
            if (saveGame != null &&
                saveGame.UIPreferences != null &&
                saveGame.UIPreferences.CharacterName != null &&
                saveGame.UIPreferences.CharacterName.Length > 0)
            {
                var name = Encoding.UTF8.GetString(saveGame.UIPreferences.CharacterName);
                if (string.IsNullOrEmpty(name) == false)
                {
                    characterName = name;
                }
            }

            characterClass = saveGame == null
                ? "Unknown class"
                : SlotDisplay.CharacterClassName(saveGame.PlayerClass);
            characterLevel = saveGame == null ? 0 : saveGame.ExpLevel;
        }

        // The filter behind the search box. Pure over the index, so
        // it is unit-testable without any UI. Text matching is
        // token-AND over the precomputed haystack ("corrosive
        // conference" finds the Corrosive Conference Call). A null
        // game/source/rarity means "all"; a rarity filter excludes
        // items, whose rarity is not in the game data. Level bounds
        // compare against the stored grade (80 OP5 is grade 85).
        internal static List<IndexedGear> ApplyFilter(
            IEnumerable<IndexedGear> items,
            string searchText,
            GameKind? game,
            string source,
            string rarity,
            int? minGrade,
            int? maxGrade)
        {
            var tokens = string.IsNullOrEmpty(searchText) == true
                ? new string[0]
                : searchText.ToLowerInvariant()
                    .Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

            var results = new List<IndexedGear>();
            foreach (var item in items)
            {
                if (game.HasValue == true && item.Game != game.Value)
                {
                    continue;
                }
                if (string.IsNullOrEmpty(source) == false &&
                    string.Equals(item.Source, source, StringComparison.Ordinal) == false)
                {
                    continue;
                }
                if (string.IsNullOrEmpty(rarity) == false &&
                    string.Equals(item.Rarity, rarity, StringComparison.Ordinal) == false)
                {
                    continue;
                }
                if (minGrade.HasValue == true && item.Grade < minGrade.Value)
                {
                    continue;
                }
                if (maxGrade.HasValue == true && item.Grade > maxGrade.Value)
                {
                    continue;
                }

                var matches = true;
                foreach (var token in tokens)
                {
                    if (item.SearchText.IndexOf(token, StringComparison.Ordinal) < 0)
                    {
                        matches = false;
                        break;
                    }
                }
                if (matches == false)
                {
                    continue;
                }

                results.Add(item);
            }

            results.Sort((a, b) =>
            {
                var byName = string.Compare(
                    a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                if (byName != 0)
                {
                    return byName;
                }
                var byCharacter = string.Compare(
                    a.CharacterLabel, b.CharacterLabel, StringComparison.OrdinalIgnoreCase);
                if (byCharacter != 0)
                {
                    return byCharacter;
                }
                return string.Compare(
                    a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase);
            });
            return results;
        }

        // Builds the read-only details for one result, reusing the
        // gear browser's stat engine at the item's own level. The
        // stat computation reads the active game's data, so it runs
        // inside WithGame like the decoding does.
        internal static GearDetails BuildDetails(IndexedGear gear)
        {
            var details = new GearDetails()
            {
                Title = gear.DisplayName,
                PartLines = gear.PartLines,
                StatLines = new List<GearStatLine>(),
                PartEffectsText = string.Empty,
                GodRollText = string.Empty,
                Message = string.Empty,
                Code = gear.Code,
            };

            var header = new StringBuilder();
            header.Append(gear.Category);
            header.Append(" • ");
            header.Append(gear.Rarity != null
                ? gear.Rarity
                : "rarity not in the game data (items)");
            header.Append(" • Level ");
            header.Append(gear.LevelText);
            header.AppendFormat(" (grade {0}, game stage {1})", gear.Grade, gear.GameStage);
            header.AppendLine();
            header.Append(gear.CharacterLabel);
            header.Append(" • ");
            header.Append(gear.GameName);
            header.Append(" • ");
            header.Append(gear.Source);
            if (gear.Quantity > 1)
            {
                header.AppendFormat(" • ×{0}", gear.Quantity);
            }
            header.AppendLine();
            header.Append(gear.FileName);
            details.HeaderText = header.ToString();

            try
            {
                WithGame(gear.Game, () =>
                {
                    if (GameModules.For(gear.Game).HasGearStats == false)
                    {
                        details.StatLines.Add(new GearStatLine()
                        {
                            Label = "Stat cards",
                            Value = "coming soon",
                            Detail = "Stat cards for " + gear.GameName +
                                " are coming in a later update. Parts and levels above are exact.",
                        });
                        return;
                    }

                    int level;
                    int overpower;
                    SlotDisplay.StatLevel(gear.Grade, gear.Game, out level, out overpower);
                    level = Math.Max(1, level);

                    GearStatResult stats = null;
                    var weapon = gear.Slot as BaseWeapon;
                    var item = gear.Slot as BaseItem;
                    if (weapon != null)
                    {
                        stats = GearStatEngine.ComputeWeapon(weapon, level, overpower);
                        var godRoll = GodRollAnalyzer.Analyze(weapon, level, overpower);
                        details.GodRollText = GodRollAnalyzer.Describe(godRoll);
                    }
                    else if (item != null)
                    {
                        stats = GearStatEngine.ComputeItem(item, level, overpower);
                        if (GearStatEngine.IsClassMod(item) == true ||
                            GearStatEngine.IsRelic(item) == true)
                        {
                            var godRoll = GodRollAnalyzer.AnalyzeItem(item, level, overpower);
                            details.GodRollText = GodRollAnalyzer.Describe(godRoll);
                        }
                    }

                    if (stats != null)
                    {
                        details.StatLines.AddRange(stats.Lines);
                        details.PartEffectsText =
                            string.Join(Environment.NewLine, stats.PartEffects.ToArray());
                        details.Message = stats.Message ?? string.Empty;
                    }
                });
            }
            catch (Exception ex)
            {
                details.Message = "Stat card unavailable: " + ex.Message;
            }

            return details;
        }

        // Indexes one loaded save in chunks. Step decodes the next
        // chunk of slots (atomically, under the save's game) and
        // returns the gear found; Done reports completion. The
        // header (character name/class/level) is resolved in the
        // first step, under the save's game.
        internal sealed class FileIndexer
        {
            private sealed class WorkItem
            {
                public byte[] Serial;
                public bool IsBackpack;
                public QuickWeaponSlot QuickSlot;
                public int Quantity;
                public bool Equipped;
            }

            private readonly SaveFile _SaveFile;
            private readonly string _Path;
            private readonly List<WorkItem> _Work = new List<WorkItem>();
            private int _Cursor;
            private bool _HeaderDone;
            private string _CharacterName;
            private string _CharacterClass;
            private int _CharacterLevel;

            public int UnreadableSlots { get; private set; }
            public int ExpansionSlots { get; private set; }

            public FileIndexer(SaveFile saveFile, string path)
            {
                this._SaveFile = saveFile;
                this._Path = path;

                var saveGame = saveFile.SaveGame;
                if (saveGame == null)
                {
                    return;
                }

                if (saveGame.PackedWeaponData != null)
                {
                    foreach (var packed in saveGame.PackedWeaponData)
                    {
                        this._Work.Add(new WorkItem()
                        {
                            Serial = packed.InventorySerialNumber,
                            IsBackpack = true,
                            QuickSlot = packed.QuickSlot,
                            Quantity = 1,
                            Equipped = packed.QuickSlot != QuickWeaponSlot.None,
                        });
                    }
                }

                if (saveGame.PackedItemData != null)
                {
                    foreach (var packed in saveGame.PackedItemData)
                    {
                        // Negative quantity marks a DLC expansion
                        // placeholder, not gear (BackpackViewModel
                        // keeps these aside the same way).
                        if (packed.Quantity < 0)
                        {
                            this.ExpansionSlots++;
                            continue;
                        }

                        this._Work.Add(new WorkItem()
                        {
                            Serial = packed.InventorySerialNumber,
                            IsBackpack = true,
                            Quantity = packed.Quantity,
                            Equipped = packed.Equipped,
                        });
                    }
                }

                if (saveGame.BankSlots != null)
                {
                    foreach (var bankSlot in saveGame.BankSlots)
                    {
                        this._Work.Add(new WorkItem()
                        {
                            Serial = bankSlot.InventorySerialNumber,
                            IsBackpack = false,
                            Quantity = 1,
                            Equipped = false,
                        });
                    }
                }
            }

            public bool Done
            {
                get { return this._Cursor >= this._Work.Count; }
            }

            public int TotalSlots
            {
                get { return this._Work.Count; }
            }

            public List<IndexedGear> Step(int maxSlots)
            {
                var found = new List<IndexedGear>();
                WithGame(this._SaveFile.Game, () =>
                {
                    if (this._HeaderDone == false)
                    {
                        this.ReadHeader();
                        this._HeaderDone = true;
                    }

                    var stop = Math.Min(this._Work.Count, this._Cursor + maxSlots);
                    while (this._Cursor < stop)
                    {
                        var work = this._Work[this._Cursor];
                        this._Cursor++;
                        var gear = this.DecodeOne(work);
                        if (gear != null)
                        {
                            found.Add(gear);
                        }
                    }
                });
                return found;
            }

            private void ReadHeader()
            {
                ReadSaveHeader(
                    this._SaveFile,
                    out this._CharacterName,
                    out this._CharacterClass,
                    out this._CharacterLevel);
            }

            private IndexedGear DecodeOne(WorkItem work)
            {
                IPackableSlot slot;
                try
                {
                    slot = work.IsBackpack == true
                        ? (IPackableSlot)BackpackDataHelper.Decode(work.Serial, Platform.PC)
                        : BaseDataHelper.Decode(work.Serial, Platform.PC);
                }
                catch (Exception)
                {
                    this.UnreadableSlots++;
                    return null;
                }

                if (slot == null)
                {
                    this.UnreadableSlots++;
                    return null;
                }

                var backpackWeapon = slot as BackpackWeapon;
                if (backpackWeapon != null)
                {
                    backpackWeapon.QuickSlot = work.QuickSlot;
                }
                var backpackItem = slot as BackpackItem;
                if (backpackItem != null)
                {
                    backpackItem.Quantity = work.Quantity;
                    backpackItem.Equipped = work.Equipped;
                }

                return this.Describe(slot, work);
            }

            private IndexedGear Describe(IPackableSlot slot, WorkItem work)
            {
                var game = this._SaveFile.Game;
                var module = GameModules.For(game);
                var weapon = slot as BaseWeapon;
                var item = slot as BaseItem;

                string displayName;
                string category;
                string rarity = null;
                int grade;
                int gameStage;
                List<PartLine> partLines;
                if (weapon != null)
                {
                    displayName = SlotDisplay.WeaponDisplayName(weapon, game);
                    category = SlotDisplay.WeaponCategory(weapon, game);
                    rarity = PickerBuilder.RarityForBalance(weapon.Balance);
                    grade = weapon.ManufacturerGradeIndex;
                    gameStage = weapon.GameStage;
                    partLines = WeaponPartLines(weapon);
                }
                else
                {
                    displayName = SlotDisplay.ItemDisplayName(item);
                    category = SlotDisplay.ItemCategory(item, game);
                    grade = item.ManufacturerGradeIndex;
                    gameStage = item.GameStage;
                    partLines = ItemPartLines(item);
                }

                var source = work.IsBackpack == false
                    ? "Bank"
                    : (work.Equipped == true ? "Equipped" : "Backpack");

                var gear = new IndexedGear()
                {
                    DisplayName = displayName,
                    Category = category,
                    IsWeapon = weapon != null,
                    Rarity = rarity,
                    Grade = grade,
                    GameStage = gameStage,
                    LevelText = SlotDisplay.LevelText(grade, game),
                    Game = game,
                    GameBadge = game == GameKind.PreSequel ? "TPS" : "BL2",
                    GameName = module.DisplayName,
                    Source = source,
                    Quantity = work.Quantity,
                    CharacterName = this._CharacterName,
                    CharacterClass = this._CharacterClass,
                    CharacterLevel = this._CharacterLevel,
                    CharacterLabel = string.Format(
                        "{0} — {1} Lv {2}",
                        this._CharacterName, this._CharacterClass, this._CharacterLevel),
                    FileName = Path.GetFileName(this._Path),
                    FilePath = this._Path,
                    PartLines = partLines,
                    Slot = slot,
                };
                gear.PartsSummary = string.Join(
                    " • ",
                    partLines.Where(p => p.Slot != "Balance" && p.Slot != "Item")
                             .Select(p => p.Name)
                             .ToArray());
                gear.Code = TryEncodeCode(slot, work.Serial, game);
                gear.SearchText = BuildSearchText(gear);
                return gear;
            }

            // The item code, only when re-encoding the decoded slot
            // reproduces the stored serial byte for byte (the same
            // round-trip check ImportData makes before trusting a
            // slot). The unique ID is zeroed in the code, matching
            // Copy Code in Backpack/Bank.
            private static string TryEncodeCode(
                IPackableSlot slot, byte[] originalSerial, GameKind game)
            {
                try
                {
                    var test = BaseDataHelper.Encode(slot, Platform.PC);
                    if (originalSerial == null ||
                        test.SequenceEqual(originalSerial) == false)
                    {
                        return null;
                    }

                    var copy = (IPackableSlot)slot.Clone();
                    copy.UniqueId = 0;
                    var data = BaseDataHelper.Encode(copy, Platform.PC);
                    return GameModules.For(game).CodePrefix +
                           Convert.ToBase64String(data, Base64FormattingOptions.None) + ")";
                }
                catch (Exception)
                {
                    return null;
                }
            }

            private static string BuildSearchText(IndexedGear gear)
            {
                var sb = new StringBuilder();
                sb.Append(gear.DisplayName).Append(' ');
                sb.Append(gear.Category).Append(' ');
                if (gear.Rarity != null)
                {
                    sb.Append(gear.Rarity).Append(' ');
                }
                sb.Append(gear.CharacterName).Append(' ');
                sb.Append(gear.CharacterClass).Append(' ');
                sb.Append(gear.FileName).Append(' ');
                sb.Append(gear.Source).Append(' ');
                sb.Append(gear.GameBadge).Append(' ');
                sb.Append(gear.GameName).Append(' ');
                sb.Append("level ").Append(gear.LevelText).Append(' ');
                foreach (var part in gear.PartLines)
                {
                    sb.Append(part.Name).Append(' ');
                    sb.Append(part.Path).Append(' ');
                }
                return sb.ToString().ToLowerInvariant();
            }

            private static List<PartLine> WeaponPartLines(BaseWeapon weapon)
            {
                var lines = new List<PartLine>();
                AddLine(lines, "Type", weapon.WeaponType);
                AddLine(lines, "Balance", weapon.Balance);
                AddLine(lines, "Manufacturer", weapon.Manufacturer);
                AddLine(lines, "Body", weapon.BodyPart);
                AddLine(lines, "Grip", weapon.GripPart);
                AddLine(lines, "Barrel", weapon.BarrelPart);
                AddLine(lines, "Sight", weapon.SightPart);
                AddLine(lines, "Stock", weapon.StockPart);
                AddLine(lines, "Elemental", weapon.ElementalPart);
                AddLine(lines, "Accessory #1", weapon.Accessory1Part);
                AddLine(lines, "Accessory #2", weapon.Accessory2Part);
                AddLine(lines, "Material", weapon.MaterialPart);
                AddLine(lines, "Prefix", weapon.PrefixPart);
                AddLine(lines, "Title", weapon.TitlePart);
                return lines;
            }

            private static List<PartLine> ItemPartLines(BaseItem item)
            {
                var lines = new List<PartLine>();
                AddLine(lines, "Item", item.Item);
                AddLine(lines, "Balance", item.Balance);
                AddLine(lines, "Manufacturer", item.Manufacturer);
                AddLine(lines, "Alpha", item.AlphaPart);
                AddLine(lines, "Beta", item.BetaPart);
                AddLine(lines, "Gamma", item.GammaPart);
                AddLine(lines, "Delta", item.DeltaPart);
                AddLine(lines, "Epsilon", item.EpsilonPart);
                AddLine(lines, "Zeta", item.ZetaPart);
                AddLine(lines, "Eta", item.EtaPart);
                AddLine(lines, "Theta", item.ThetaPart);
                AddLine(lines, "Material", item.MaterialPart);
                AddLine(lines, "Prefix", item.PrefixPart);
                AddLine(lines, "Title", item.TitlePart);
                return lines;
            }

            // One details row: the friendly name the dropdowns show
            // (HybridViewModel.FriendlyPartName — real in-game words
            // where the data has them), with the raw path kept
            // alongside. "None" parts are omitted.
            private static void AddLine(List<PartLine> lines, string slot, string path)
            {
                if (string.IsNullOrEmpty(path) == true || path == "None")
                {
                    return;
                }

                lines.Add(new PartLine()
                {
                    Slot = slot,
                    Name = HybridViewModel.FriendlyPartName(path),
                    Path = path,
                });
            }
        }
    }
}
