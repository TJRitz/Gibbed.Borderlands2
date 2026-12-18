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

// Added 2026-12-02 (TJRitz fork): inventory export/import as .txt and
// .xml, alongside the JSON backup (#178). The idea -- outputting the
// inventory as a text file for mass editing -- comes from Squiggs'
// Squigged tool in the Scooters Garage Discord; the formats and code
// here are this editor's own.
//
// Both formats carry the same entries the JSON backup carries (the
// slot code with the unique ID zeroed, plus the unique ID itself),
// and add the readable layer mass editing wants: display name, kind,
// type, level, rarity, manufacturer and the part list. On import the
// code is the source of truth; the one editable field is Level --
// change it in the file and the imported slot takes that level
// (clamped to 0..100, the editor's MaxLevel+OP ceiling). Everything
// else in the file is documentation the importer ignores.
//
// Import is warn-only, like the rest of the editor: a line or entry
// that cannot be read is skipped and counted, never fatal, and the
// caller reports the count in plain words. A code only decodes into
// its own game's save (the JSON rule), and a slot keeps its exported
// unique ID unless it would collide with an ID already in use (#154).
//
// The slot-code codec (encode/decode + unique-ID assignment) lives
// here and is shared with JsonImportExport, so all three formats
// rebuild slots exactly the same way.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class InventoryFileIO
    {
        public const int CurrentVersion = 1;

        // The editor's level ceiling: MaxLevel + OP may not pass 100
        // (the Game Patches max-level rule). Imported levels clamp
        // here instead of failing.
        public const int MaxImportLevel = 100;

        // One shared Random for the whole import (#154): a fresh
        // Random per slot seeds from the clock, so slots imported in
        // the same tick would all get the same unique ID.
        private static readonly Random _UniqueIdRandom = new Random();

        private static readonly Regex _CodeSignature =
            new Regex(@"(?<prefix>BL2|BLOZ)\((?<data>(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?)\)",
                      RegexOptions.CultureInvariant);

        private static readonly Regex _CodeHint =
            new Regex(@"(BL2|BLOZ)\(", RegexOptions.CultureInvariant);

        private static readonly Regex _LevelPattern =
            new Regex(@"(\d+)\s*(?:OP\s*(\d+))?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        #region Entries

        // One slot as the export files carry it. Level is the stored
        // grade (ManufacturerGradeIndex); LevelText is the editor's
        // display form ("72", "80 OP5").
        public sealed class Entry
        {
            public bool IsBank;
            public string Kind;
            public string Type;
            public string Name;
            public int Level;
            public string LevelText;
            public string Rarity;
            public string Manufacturer;
            public int UniqueId;
            public string Code;
            public readonly List<PartEntry> Parts = new List<PartEntry>();
        }

        public sealed class PartEntry
        {
            public string Slot;
            public string Path;
            public string Name;
        }

        // What the caller hands BuildEntries: a slot plus the display
        // name its view model shows. The delegates keep this file free
        // of view-model types: rarityOfBalance maps a balance path to
        // its rarity word, partNameOf maps a part path to its
        // friendly name, levelTextOf formats a grade for display.
        public sealed class SlotSource
        {
            public IPackableSlot Slot;
            public string DisplayName;
            public bool IsBank;
        }

        public static List<Entry> BuildEntries(
            IEnumerable<SlotSource> sources,
            Func<string, string> rarityOfBalance,
            Func<string, string> partNameOf,
            Func<int, string> levelTextOf)
        {
            var entries = new List<Entry>();
            if (sources == null)
            {
                return entries;
            }

            foreach (var source in sources)
            {
                if (source == null || source.Slot == null)
                {
                    continue;
                }

                var entry = BuildEntry(source, rarityOfBalance, partNameOf, levelTextOf);
                if (entry != null)
                {
                    entries.Add(entry);
                }
            }

            return entries;
        }

        private static Entry BuildEntry(
            SlotSource source,
            Func<string, string> rarityOfBalance,
            Func<string, string> partNameOf,
            Func<int, string> levelTextOf)
        {
            var slot = source.Slot;
            var kind = GetKind(slot);
            if (kind == null)
            {
                return null;
            }

            var entry = new Entry();
            entry.IsBank = source.IsBank;
            entry.Kind = kind;
            entry.Type = GetSlotType(slot);
            entry.Name = string.IsNullOrEmpty(source.DisplayName) == true
                             ? "Unknown"
                             : source.DisplayName;
            entry.UniqueId = slot.UniqueId;
            entry.Code = EncodeSlotToCode(slot, source.IsBank);

            var weapon = slot as BaseWeapon;
            var item = slot as BaseItem;
            if (weapon != null)
            {
                entry.Level = weapon.ManufacturerGradeIndex;
                entry.Manufacturer = FriendlyPathTail(weapon.Manufacturer, partNameOf);
                entry.Rarity = RarityOf(weapon.Balance, rarityOfBalance);
                AddPart(entry, "Body", weapon.BodyPart, partNameOf);
                AddPart(entry, "Grip", weapon.GripPart, partNameOf);
                AddPart(entry, "Barrel", weapon.BarrelPart, partNameOf);
                AddPart(entry, "Sight", weapon.SightPart, partNameOf);
                AddPart(entry, "Stock", weapon.StockPart, partNameOf);
                AddPart(entry, "Elemental", weapon.ElementalPart, partNameOf);
                AddPart(entry, "Accessory 1", weapon.Accessory1Part, partNameOf);
                AddPart(entry, "Accessory 2", weapon.Accessory2Part, partNameOf);
                AddPart(entry, "Material", weapon.MaterialPart, partNameOf);
                AddPart(entry, "Prefix", weapon.PrefixPart, partNameOf);
                AddPart(entry, "Title", weapon.TitlePart, partNameOf);
            }
            else if (item != null)
            {
                entry.Level = item.ManufacturerGradeIndex;
                entry.Manufacturer = FriendlyPathTail(item.Manufacturer, partNameOf);
                entry.Rarity = RarityOf(item.Balance, rarityOfBalance);
                AddPart(entry, "Alpha", item.AlphaPart, partNameOf);
                AddPart(entry, "Beta", item.BetaPart, partNameOf);
                AddPart(entry, "Gamma", item.GammaPart, partNameOf);
                AddPart(entry, "Delta", item.DeltaPart, partNameOf);
                AddPart(entry, "Epsilon", item.EpsilonPart, partNameOf);
                AddPart(entry, "Zeta", item.ZetaPart, partNameOf);
                AddPart(entry, "Eta", item.EtaPart, partNameOf);
                AddPart(entry, "Theta", item.ThetaPart, partNameOf);
                AddPart(entry, "Material", item.MaterialPart, partNameOf);
                AddPart(entry, "Prefix", item.PrefixPart, partNameOf);
                AddPart(entry, "Title", item.TitlePart, partNameOf);
            }

            entry.LevelText = levelTextOf != null
                                  ? levelTextOf(entry.Level)
                                  : entry.Level.ToString(CultureInfo.InvariantCulture);
            return entry;
        }

        private static void AddPart(Entry entry, string slotName, string path, Func<string, string> partNameOf)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return;
            }

            var part = new PartEntry();
            part.Slot = slotName;
            part.Path = path;
            part.Name = partNameOf != null ? partNameOf(path) : path;
            if (string.IsNullOrEmpty(part.Name) == true)
            {
                part.Name = path;
            }
            entry.Parts.Add(part);
        }

        private static string RarityOf(string balance, Func<string, string> rarityOfBalance)
        {
            if (rarityOfBalance == null || string.IsNullOrEmpty(balance) == true || balance == "None")
            {
                return "Unknown";
            }

            var rarity = rarityOfBalance(balance);
            return string.IsNullOrEmpty(rarity) == true ? "Unknown" : rarity;
        }

        private static string FriendlyPathTail(string path, Func<string, string> partNameOf)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return "None";
            }

            if (partNameOf != null)
            {
                var friendly = partNameOf(path);
                if (string.IsNullOrEmpty(friendly) == false && friendly != path)
                {
                    return friendly;
                }
            }

            var dot = path.LastIndexOf('.');
            return dot >= 0 && dot + 1 < path.Length ? path.Substring(dot + 1) : path;
        }

        #endregion

        #region Slot code codec (shared with the JSON backup)

        // The same code the Copy Code button produces: the unique ID
        // is zeroed first, so the code does not carry it -- the file
        // entry carries it instead.
        public static string EncodeSlotToCode(IPackableSlot slot, bool isBank)
        {
            var copy = (IPackableSlot)slot.Clone();
            copy.UniqueId = 0;

            var data = isBank == true
                           ? BaseDataHelper.Encode(copy, Platform.PC)
                           : BackpackDataHelper.Encode(copy, Platform.PC);
            return GameCodes.PrefixForCurrent() +
                   Convert.ToBase64String(data, Base64FormattingOptions.None) + ")";
        }

        public static string GetKind(IPackableSlot slot)
        {
            if (slot is IPackableWeapon)
            {
                return "weapon";
            }
            if (slot is IPackableItem)
            {
                return "item";
            }
            return null;
        }

        public static string GetSlotType(IPackableSlot slot)
        {
            var weapon = slot as BaseWeapon;
            if (weapon != null)
            {
                WeaponTypeDefinition definition;
                if (InfoManager.WeaponTypes.TryGetValue(weapon.WeaponType, out definition) == true)
                {
                    return definition.Type.ToString();
                }
                return "Unknown";
            }

            var item = slot as BaseItem;
            if (item != null)
            {
                ItemDefinition definition;
                if (InfoManager.Items.TryGetValue(item.Item, out definition) == true)
                {
                    return definition.Type.ToString();
                }
                return "Unknown";
            }

            return "Unknown";
        }

        // Decodes one code into a slot. Returns false (never throws)
        // for anything unreadable: wrong game's prefix, bad base64,
        // a payload the codec rejects, or a kind that disagrees with
        // the decoded slot. On success the slot's unique ID is
        // assigned: the exported one is kept unless it collides with
        // an ID in usedUniqueIds, which the caller seeds with the
        // IDs already in use and this method extends.
        public static bool TryDecodeSlot(
            string code,
            string expectedKind,
            bool isBank,
            int? exportedUniqueId,
            HashSet<int> usedUniqueIds,
            out IPackableSlot slot)
        {
            slot = null;
            if (string.IsNullOrEmpty(code) == true)
            {
                return false;
            }

            var match = _CodeSignature.Match(code);
            if (match.Success == false)
            {
                return false;
            }

            // A code only decodes into its own game's save.
            if (string.Equals(
                    match.Groups["prefix"].Value + "(",
                    GameCodes.PrefixForCurrent(),
                    StringComparison.Ordinal) == false)
            {
                return false;
            }

            IPackableSlot packable;
            try
            {
                var data = Convert.FromBase64String(match.Groups["data"].Value);
                packable = isBank == true
                               ? BaseDataHelper.Decode(data, Platform.PC)
                               : BackpackDataHelper.Decode(data, Platform.PC);
            }
            catch (Exception)
            {
                return false;
            }

            var decodedKind = GetKind(packable);
            if (decodedKind == null ||
                (expectedKind != null && expectedKind != decodedKind))
            {
                return false;
            }

            packable.UniqueId = AssignUniqueId(exportedUniqueId, usedUniqueIds);
            slot = packable;
            return true;
        }

        public static int AssignUniqueId(int? exportedUniqueId, HashSet<int> usedUniqueIds)
        {
            if (usedUniqueIds == null)
            {
                usedUniqueIds = new HashSet<int>();
            }

            int uniqueId;
            if (exportedUniqueId.HasValue == true &&
                usedUniqueIds.Contains(exportedUniqueId.Value) == false)
            {
                uniqueId = exportedUniqueId.Value;
            }
            else
            {
                do
                {
                    uniqueId = _UniqueIdRandom.Next(int.MinValue, int.MaxValue);
                }
                while (usedUniqueIds.Contains(uniqueId) == true);
            }

            usedUniqueIds.Add(uniqueId);
            return uniqueId;
        }

        // Applies an imported level override: grade and game stage
        // move together (the Sync Parts convention), clamped to
        // 0..MaxImportLevel. Returns true when clamping changed the
        // requested level.
        public static bool ApplyLevel(IPackableSlot slot, int requestedLevel)
        {
            var clamped = Math.Max(0, Math.Min(MaxImportLevel, requestedLevel));

            var weapon = slot as BaseWeapon;
            if (weapon != null)
            {
                weapon.ManufacturerGradeIndex = clamped;
                weapon.GameStage = clamped;
            }
            else
            {
                var item = slot as BaseItem;
                if (item != null)
                {
                    item.ManufacturerGradeIndex = clamped;
                    item.GameStage = clamped;
                }
            }

            return clamped != requestedLevel;
        }

        public static int GetLevel(IPackableSlot slot)
        {
            var weapon = slot as BaseWeapon;
            if (weapon != null)
            {
                return weapon.ManufacturerGradeIndex;
            }

            var item = slot as BaseItem;
            if (item != null)
            {
                return item.ManufacturerGradeIndex;
            }

            return 0;
        }

        #endregion

        #region Text format

        public static string WriteText(IEnumerable<Entry> entries, string gameDisplayName)
        {
            var list = entries != null ? entries.ToList() : new List<Entry>();
            var builder = new StringBuilder();

            builder.AppendLine("# TJ Ritz's Borderlands Save Editor -- inventory export");
            builder.AppendLine("# Game: " + (gameDisplayName ?? "Unknown"));
            builder.AppendLine("# Exported: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC");
            builder.AppendLine("#");
            builder.AppendLine("# How to mass-edit this file:");
            builder.AppendLine("#   - The Code line is the item. Import rebuilds the item from it.");
            builder.AppendLine("#   - Change a Level line and the imported item takes that level");
            builder.AppendLine("#     (\"80 OP5\" works too; levels clamp at " + MaxImportLevel + ").");
            builder.AppendLine("#   - Delete an item's whole block to leave it out; paste a Code");
            builder.AppendLine("#     line under a section to add an item.");
            builder.AppendLine("#   - Name, Rarity and Parts lines are notes for you -- import");
            builder.AppendLine("#     ignores them. Lines it cannot read are skipped and counted.");
            builder.AppendLine();

            WriteTextSection(builder, list.Where(e => e.IsBank == false), "BACKPACK");
            WriteTextSection(builder, list.Where(e => e.IsBank == true), "BANK");
            return builder.ToString();
        }

        private static void WriteTextSection(StringBuilder builder, IEnumerable<Entry> entries, string title)
        {
            builder.AppendLine("== " + title + " ==");
            builder.AppendLine();

            var index = 0;
            foreach (var entry in entries)
            {
                index++;
                builder.AppendLine("[" + index + "] " + entry.Name);
                builder.AppendLine("Kind: " + entry.Kind);
                builder.AppendLine("Type: " + entry.Type);
                // The raw grade leads so grades past the OP ceiling
                // survive the round-trip; the display form rides in
                // parentheses ("95 (80 OP10)").
                var gradeText = entry.Level.ToString(CultureInfo.InvariantCulture);
                builder.AppendLine("Level: " + (entry.LevelText == gradeText
                                                    ? gradeText
                                                    : gradeText + " (" + entry.LevelText + ")"));
                builder.AppendLine("Rarity: " + entry.Rarity);
                builder.AppendLine("Manufacturer: " + entry.Manufacturer);
                if (entry.Parts.Count > 0)
                {
                    builder.AppendLine("Parts:");
                    foreach (var part in entry.Parts)
                    {
                        builder.AppendLine("  " + part.Slot + ": " + part.Name);
                    }
                }
                builder.AppendLine("Code: " + entry.Code);
                builder.AppendLine("UniqueId: " + entry.UniqueId.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine();
            }
        }

        #endregion

        #region XML format

        public static string WriteXml(IEnumerable<Entry> entries, string gameDisplayName)
        {
            var list = entries != null ? entries.ToList() : new List<Entry>();
            var builder = new StringBuilder();

            builder.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            builder.AppendLine("<!-- TJ Ritz's Borderlands Save Editor -- inventory export. " +
                               "The <code> element is the item; edit the level attribute to change " +
                               "an item's level on import (clamps at " + MaxImportLevel + "). " +
                               "Name, rarity and parts are documentation import ignores. -->");
            builder.AppendLine("<inventory version=\"" + CurrentVersion + "\"" +
                               " game=\"" + EscapeXml(gameDisplayName ?? "Unknown") + "\"" +
                               " exportedAt=\"" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) + "\">");

            WriteXmlSection(builder, list.Where(e => e.IsBank == false), "backpack");
            WriteXmlSection(builder, list.Where(e => e.IsBank == true), "bank");

            builder.AppendLine("</inventory>");
            return builder.ToString();
        }

        private static void WriteXmlSection(StringBuilder builder, IEnumerable<Entry> entries, string title)
        {
            builder.AppendLine("  <" + title + ">");
            foreach (var entry in entries)
            {
                builder.AppendLine("    <item kind=\"" + EscapeXml(entry.Kind) + "\"" +
                                   " type=\"" + EscapeXml(entry.Type) + "\"" +
                                   " name=\"" + EscapeXml(entry.Name) + "\"" +
                                   " level=\"" + entry.Level.ToString(CultureInfo.InvariantCulture) + "\"" +
                                   " rarity=\"" + EscapeXml(entry.Rarity) + "\"" +
                                   " manufacturer=\"" + EscapeXml(entry.Manufacturer) + "\"" +
                                   " uniqueId=\"" + entry.UniqueId.ToString(CultureInfo.InvariantCulture) + "\">");
                builder.AppendLine("      <code>" + EscapeXml(entry.Code) + "</code>");
                if (entry.Parts.Count > 0)
                {
                    builder.AppendLine("      <parts>");
                    foreach (var part in entry.Parts)
                    {
                        builder.AppendLine("        <part slot=\"" + EscapeXml(part.Slot) + "\"" +
                                           " path=\"" + EscapeXml(part.Path) + "\"" +
                                           " name=\"" + EscapeXml(part.Name) + "\" />");
                    }
                    builder.AppendLine("      </parts>");
                }
                builder.AppendLine("    </item>");
            }
            builder.AppendLine("  </" + title + ">");
        }

        private static string EscapeXml(string value)
        {
            if (string.IsNullOrEmpty(value) == true)
            {
                return string.Empty;
            }

            return value.Replace("&", "&amp;")
                        .Replace("<", "&lt;")
                        .Replace(">", "&gt;")
                        .Replace("\"", "&quot;")
                        .Replace("'", "&apos;");
        }

        private static string UnescapeXml(string value)
        {
            if (string.IsNullOrEmpty(value) == true)
            {
                return string.Empty;
            }

            return value.Replace("&lt;", "<")
                        .Replace("&gt;", ">")
                        .Replace("&quot;", "\"")
                        .Replace("&apos;", "'")
                        .Replace("&amp;", "&");
        }

        #endregion

        #region Import parsing

        public sealed class ParsedEntry
        {
            public bool IsBank;
            public string Kind;
            public string Code;
            public int? LevelOverride;
            public int? UniqueId;
        }

        public sealed class ParsedImport
        {
            public readonly List<ParsedEntry> Entries = new List<ParsedEntry>();

            // Lines/entries that looked like items but could not be
            // read (bad code text, wrong game, undecodable payload).
            // Decode-time failures add to this in DecodeEntries.
            public int SkippedCount;
        }

        public sealed class ImportResult
        {
            // Kept in file order, so an import reproduces the export
            // order exactly (weapons and items stay interleaved).
            public readonly List<IPackableSlot> BackpackSlots = new List<IPackableSlot>();
            public readonly List<IPackableSlot> BankSlots = new List<IPackableSlot>();

            public int SkippedCount;
            public int LevelAdjustedCount;

            public int ImportedCount
            {
                get { return this.BackpackSlots.Count + this.BankSlots.Count; }
            }

            public int BackpackCount
            {
                get { return this.BackpackSlots.Count; }
            }

            public int BankCount
            {
                get { return this.BankSlots.Count; }
            }
        }

        // Parses the .txt format. Tolerant by design: section
        // headers switch backpack/bank (default backpack), a Code:
        // line or a bare code line emits an entry, Level:/UniqueId:
        // lines in the same block ride along. Anything else is a
        // comment. A Code: line (or bare code-looking line) that
        // does not parse counts as skipped.
        public static ParsedImport ParseText(string text)
        {
            var result = new ParsedImport();
            if (string.IsNullOrEmpty(text) == true)
            {
                return result;
            }

            var isBank = false;
            int? pendingLevel = null;
            int? pendingUniqueId = null;
            string pendingKind = null;
            // The exported block writes Code before UniqueId, and a
            // hand-edited file may order the fields either way: a
            // Level/UniqueId/Kind line after the block's Code line
            // still belongs to that block's entry until the next
            // block or section starts.
            ParsedEntry lastEntry = null;

            foreach (var rawLine in text.Split('\n'))
            {
                var line = rawLine.TrimEnd('\r').Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                if (line.StartsWith("==", StringComparison.Ordinal) == true)
                {
                    var upper = line.ToUpperInvariant();
                    if (upper.Contains("BANK") == true)
                    {
                        isBank = true;
                    }
                    else if (upper.Contains("BACKPACK") == true)
                    {
                        isBank = false;
                    }
                    pendingLevel = null;
                    pendingUniqueId = null;
                    pendingKind = null;
                    lastEntry = null;
                    continue;
                }

                if (line.StartsWith("[", StringComparison.Ordinal) == true)
                {
                    // A new item block: the previous block's pending
                    // fields do not carry over.
                    pendingLevel = null;
                    pendingUniqueId = null;
                    pendingKind = null;
                    lastEntry = null;
                    continue;
                }

                if (StartsWithField(line, "Level:") == true)
                {
                    int level;
                    if (TryParseLevel(line.Substring("Level:".Length), out level) == true)
                    {
                        if (lastEntry != null && lastEntry.LevelOverride.HasValue == false)
                        {
                            lastEntry.LevelOverride = level;
                        }
                        else
                        {
                            pendingLevel = level;
                        }
                    }
                    continue;
                }

                if (StartsWithField(line, "UniqueId:") == true)
                {
                    int uniqueId;
                    if (int.TryParse(line.Substring("UniqueId:".Length).Trim(),
                                     NumberStyles.Integer,
                                     CultureInfo.InvariantCulture,
                                     out uniqueId) == true)
                    {
                        if (lastEntry != null && lastEntry.UniqueId.HasValue == false)
                        {
                            lastEntry.UniqueId = uniqueId;
                        }
                        else
                        {
                            pendingUniqueId = uniqueId;
                        }
                    }
                    continue;
                }

                if (StartsWithField(line, "Kind:") == true)
                {
                    var kind = line.Substring("Kind:".Length).Trim().ToLowerInvariant();
                    var parsedKind = kind == "weapon" || kind == "item" ? kind : null;
                    if (lastEntry != null && lastEntry.Kind == null)
                    {
                        lastEntry.Kind = parsedKind;
                    }
                    else
                    {
                        pendingKind = parsedKind;
                    }
                    continue;
                }

                string codeText = null;
                if (StartsWithField(line, "Code:") == true)
                {
                    codeText = line.Substring("Code:".Length).Trim();
                }
                else if (_CodeHint.IsMatch(line) == true)
                {
                    codeText = line;
                }

                if (codeText != null)
                {
                    var match = _CodeSignature.Match(codeText);
                    if (match.Success == true)
                    {
                        var parsed = new ParsedEntry();
                        parsed.IsBank = isBank;
                        parsed.Kind = pendingKind;
                        parsed.Code = match.Value;
                        parsed.LevelOverride = pendingLevel;
                        parsed.UniqueId = pendingUniqueId;
                        result.Entries.Add(parsed);
                        lastEntry = parsed;
                    }
                    else
                    {
                        result.SkippedCount++;
                        lastEntry = null;
                    }

                    pendingLevel = null;
                    pendingUniqueId = null;
                    pendingKind = null;
                }
            }

            return result;
        }

        private static bool StartsWithField(string line, string field)
        {
            return line.StartsWith(field, StringComparison.OrdinalIgnoreCase) == true;
        }

        // "72" -> 72; "80 OP5" -> cap + 5 (Borderlands 2); the
        // exported "85 (80 OP5)" takes the leading grade. Returns
        // false when no number is present.
        public static bool TryParseLevel(string text, out int level)
        {
            level = 0;
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }

            var match = _LevelPattern.Match(text);
            if (match.Success == false)
            {
                return false;
            }

            int first;
            if (int.TryParse(match.Groups[1].Value, NumberStyles.Integer,
                             CultureInfo.InvariantCulture, out first) == false)
            {
                return false;
            }

            if (match.Groups[2].Success == true)
            {
                int overpower;
                if (int.TryParse(match.Groups[2].Value, NumberStyles.Integer,
                                 CultureInfo.InvariantCulture, out overpower) == true)
                {
                    var cap = GameModules.Current.LevelCap;
                    // "85 (80 OP5)": the leading number is already the
                    // grade. "80 OP5": the leading number is the cap
                    // level and the OP count rides on top.
                    level = first > cap ? first : cap + overpower;
                    return true;
                }
            }

            level = first;
            return true;
        }

        // Parses the .xml format with the same tolerance: <item>
        // blocks inside <backpack>/<bank> sections; an item whose
        // <code> is missing or unreadable counts as skipped. A file
        // with no sections falls back to every <code> as backpack.
        public static ParsedImport ParseXml(string xml)
        {
            var result = new ParsedImport();
            if (string.IsNullOrEmpty(xml) == true)
            {
                return result;
            }

            var foundSection = false;
            foundSection |= ParseXmlSection(xml, "backpack", false, result);
            foundSection |= ParseXmlSection(xml, "bank", true, result);

            if (foundSection == false)
            {
                foreach (Match codeMatch in Regex.Matches(
                             xml, @"<code[^>]*>(.*?)</code>",
                             RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant))
                {
                    var parsed = new ParsedEntry();
                    parsed.IsBank = false;
                    parsed.Code = UnescapeXml(codeMatch.Groups[1].Value).Trim();
                    result.Entries.Add(parsed);
                }
            }

            return result;
        }

        private static bool ParseXmlSection(string xml, string section, bool isBank, ParsedImport result)
        {
            var sectionMatch = Regex.Match(
                xml,
                @"<" + section + @"[^>]*>(.*?)</" + section + @">",
                RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
            if (sectionMatch.Success == false)
            {
                return false;
            }

            var body = sectionMatch.Groups[1].Value;
            foreach (Match itemMatch in Regex.Matches(
                         body, @"<item\b([^>]*)>(.*?)</item>",
                         RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant))
            {
                var attributes = itemMatch.Groups[1].Value;
                var itemBody = itemMatch.Groups[2].Value;

                var codeMatch = Regex.Match(
                    itemBody, @"<code[^>]*>(.*?)</code>",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
                if (codeMatch.Success == false)
                {
                    result.SkippedCount++;
                    continue;
                }

                var parsed = new ParsedEntry();
                parsed.IsBank = isBank;
                parsed.Code = UnescapeXml(codeMatch.Groups[1].Value).Trim();

                var kind = GetXmlAttribute(attributes, "kind");
                if (kind != null)
                {
                    kind = kind.Trim().ToLowerInvariant();
                    parsed.Kind = kind == "weapon" || kind == "item" ? kind : null;
                }

                var levelText = GetXmlAttribute(attributes, "level");
                int level;
                if (levelText != null && TryParseLevel(levelText, out level) == true)
                {
                    parsed.LevelOverride = level;
                }

                var uniqueIdText = GetXmlAttribute(attributes, "uniqueId");
                int uniqueId;
                if (uniqueIdText != null &&
                    int.TryParse(uniqueIdText.Trim(), NumberStyles.Integer,
                                 CultureInfo.InvariantCulture, out uniqueId) == true)
                {
                    parsed.UniqueId = uniqueId;
                }

                result.Entries.Add(parsed);
            }

            return true;
        }

        private static string GetXmlAttribute(string attributes, string name)
        {
            var match = Regex.Match(
                attributes,
                name + @"\s*=\s*""([^""]*)""",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return match.Success == true ? UnescapeXml(match.Groups[1].Value) : null;
        }

        // Decodes parsed entries into slots. existingUniqueIds seeds
        // the collision set (Append mode passes the IDs already in
        // the save; Replace passes none, like the JSON backup).
        // Level overrides apply after decode; a level that differs
        // from the code's own grade is an edit, and one that had to
        // clamp counts in LevelAdjustedCount.
        public static ImportResult DecodeEntries(ParsedImport parsed, IEnumerable<int> existingUniqueIds)
        {
            var result = new ImportResult();
            if (parsed == null)
            {
                return result;
            }

            result.SkippedCount = parsed.SkippedCount;
            var usedUniqueIds = new HashSet<int>(existingUniqueIds ?? Enumerable.Empty<int>());

            foreach (var entry in parsed.Entries)
            {
                IPackableSlot slot;
                if (TryDecodeSlot(entry.Code, entry.Kind, entry.IsBank,
                                  entry.UniqueId, usedUniqueIds, out slot) == false)
                {
                    result.SkippedCount++;
                    continue;
                }

                if (entry.LevelOverride.HasValue == true &&
                    entry.LevelOverride.Value != GetLevel(slot))
                {
                    if (ApplyLevel(slot, entry.LevelOverride.Value) == true)
                    {
                        result.LevelAdjustedCount++;
                    }
                }

                if (entry.IsBank == true)
                {
                    result.BankSlots.Add(slot);
                }
                else
                {
                    result.BackpackSlots.Add(slot);
                }
            }

            return result;
        }

        #endregion
    }
}
