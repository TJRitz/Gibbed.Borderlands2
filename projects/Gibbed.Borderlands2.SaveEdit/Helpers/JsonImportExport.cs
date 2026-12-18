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

// Added 2026-11-29: JSON import/export of the backpack and bank (#178).
// The export writes one versioned JSON file holding every backpack and
// bank slot; the import rebuilds the slots from it. Each entry carries
// the slot code (exactly what the Copy Code button produces, with the
// unique ID zeroed) plus the metadata needed to rebuild the slot: kind
// (weapon/item), type, display name, and the slot's unique ID, so a
// round-trip keeps each slot's identity. Import re-rolls a fresh unique
// ID only when the exported one would collide with an ID already in use
// (the #154 lesson -- never give two slots the same unique ID). Invalid
// entries are skipped and counted, never fatal.

using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TJ.Borderlands.SaveFormats.WillowTwo;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class JsonImportExport
    {
        public const int CurrentVersion = 1;

        public sealed class ImportResult
        {
            // Kept in file order, so an import reproduces the export
            // order exactly (weapons and items stay interleaved).
            public readonly List<IPackableSlot> BackpackSlots = new List<IPackableSlot>();
            public readonly List<IPackableSlot> BankSlots = new List<IPackableSlot>();

            public int SkippedCount;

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

        public static string ExportToJson(
            IEnumerable<IBackpackSlotViewModel> backpackSlots,
            IEnumerable<IBaseSlotViewModel> bankSlots)
        {
            var root = new JObject();
            root.Add("version", new JValue(CurrentVersion));
            root.Add("app", new JValue("Gibbed.Borderlands2.SaveEdit"));
            root.Add("game", new JValue(GameModules.Current.DisplayName));
            root.Add("exportedAt",
                     new JValue(DateTime.UtcNow.ToString(
                         "yyyy-MM-ddTHH:mm:ssZ",
                         CultureInfo.InvariantCulture)));

            var backpack = new JArray();
            if (backpackSlots != null)
            {
                foreach (var viewModel in backpackSlots)
                {
                    if (viewModel == null)
                    {
                        continue;
                    }

                    // Safe Load (2026-12-02): preserved
                    // custom/modded slots have no decodable model
                    // to export; they stay in the save and are
                    // left out of the export (the export dialog
                    // reports the skip).
                    if (viewModel is CustomPreservedSlotViewModel)
                    {
                        continue;
                    }

                    AddSlot(backpack, viewModel.BackpackSlot, viewModel.DisplayName, isBank: false);
                }
            }
            root.Add("backpack", backpack);

            var bank = new JArray();
            if (bankSlots != null)
            {
                foreach (var viewModel in bankSlots)
                {
                    if (viewModel == null)
                    {
                        continue;
                    }
                    if (viewModel is CustomPreservedSlotViewModel)
                    {
                        continue;
                    }

                    AddSlot(bank, viewModel.BaseSlot, viewModel.DisplayName, isBank: true);
                }
            }
            root.Add("bank", bank);

            return TjJson.Write(root);
        }

        public static ImportResult ImportFromJson(string json, IEnumerable<int> existingUniqueIds)
        {
            JToken rootValue;
            try
            {
                rootValue = TjJson.Parse(json);
            }
            catch (JsonException e)
            {
                throw new JsonImportException("not valid JSON: " + e.Message, e);
            }

            var root = rootValue as JObject;
            if (root == null)
            {
                throw new JsonImportException("top level must be a JSON object");
            }

            var version = 1;
            JToken versionValue;
            if (root.TryGetValue("version", out versionValue) == true)
            {
                var versionNumber = versionValue.JsonNumberOrNull();
                int parsedVersion;
                if (versionNumber == null || TjJson.TryGetInt32(versionNumber, out parsedVersion) == false)
                {
                    throw new JsonImportException("\"version\" must be an integer");
                }
                version = parsedVersion;
            }

            if (version > CurrentVersion)
            {
                throw new JsonImportException(
                    "unsupported version " + version +
                    " (this editor writes version " + CurrentVersion + ")");
            }
            if (version < 1)
            {
                throw new JsonImportException("unsupported version " + version);
            }

            // IDs already in use (both lists, plus every ID assigned during
            // this import) -- an imported slot keeps its exported unique ID
            // unless it would collide with one of these.
            var usedUniqueIds = new HashSet<int>(existingUniqueIds ?? Enumerable.Empty<int>());

            var result = new ImportResult();
            ImportSlotArray(root, "backpack", result, usedUniqueIds, isBank: false);
            ImportSlotArray(root, "bank", result, usedUniqueIds, isBank: true);
            return result;
        }

        private static void AddSlot(
            JArray array,
            IPackableSlot slot,
            string displayName,
            bool isBank)
        {
            if (slot == null)
            {
                return;
            }

            var kind = InventoryFileIO.GetKind(slot);
            if (kind == null)
            {
                return;
            }

            var entry = new JObject();
            entry.Add("kind", new JValue(kind));
            entry.Add("type", new JValue(InventoryFileIO.GetSlotType(slot)));
            entry.Add("name",
                      new JValue(string.IsNullOrEmpty(displayName) == true
                                         ? "Unknown"
                                         : displayName));
            entry.Add("uniqueId", new JValue(slot.UniqueId));
            entry.Add("code", new JValue(InventoryFileIO.EncodeSlotToCode(slot, isBank)));
            array.Add(entry);
        }

        private static void ImportSlotArray(
            JObject root,
            string name,
            ImportResult result,
            HashSet<int> usedUniqueIds,
            bool isBank)
        {
            JToken value;
            if (root.TryGetValue(name, out value) == false)
            {
                return;
            }

            var array = value as JArray;
            if (array == null)
            {
                throw new JsonImportException("\"" + name + "\" must be an array");
            }

            var slots = isBank == true ? result.BankSlots : result.BackpackSlots;
            foreach (var item in array)
            {
                var entry = item as JObject;
                if (entry == null)
                {
                    // malformed entry: skip it, keep going
                    result.SkippedCount++;
                    continue;
                }

                IPackableSlot slot;
                if (ImportSlotEntry(entry, usedUniqueIds, isBank, out slot) == false)
                {
                    result.SkippedCount++;
                    continue;
                }

                slots.Add(slot);
            }
        }

        private static bool ImportSlotEntry(
            JObject entry,
            HashSet<int> usedUniqueIds,
            bool isBank,
            out IPackableSlot slot)
        {
            slot = null;

            // "kind" is advisory metadata: when present it must agree with
            // the decoded slot; when missing, the decoded slot decides.
            string kind = null;
            JToken kindValue;
            if (entry.TryGetValue("kind", out kindValue) == true)
            {
                var kindString = kindValue.JsonStringOrNull();
                if (kindString == null)
                {
                    return false;
                }
                kind = kindString;
                if (kind != "weapon" && kind != "item")
                {
                    return false;
                }
            }

            JToken codeValue;
            if (entry.TryGetValue("code", out codeValue) == false)
            {
                return false;
            }
            var codeString = codeValue.JsonStringOrNull();
            if (codeString == null)
            {
                return false;
            }

            // Keep the exported unique ID unless it would collide
            // with an ID already in use (#154). A missing or
            // non-integer uniqueId just gets a fresh one -- the code
            // itself never carries the ID.
            int? exportedUniqueId = null;
            JToken uniqueIdValue;
            if (entry.TryGetValue("uniqueId", out uniqueIdValue) == true)
            {
                var uniqueIdNumber = uniqueIdValue.JsonNumberOrNull();
                int parsedUniqueId;
                if (uniqueIdNumber != null &&
                    TjJson.TryGetInt32(uniqueIdNumber, out parsedUniqueId) == true)
                {
                    exportedUniqueId = parsedUniqueId;
                }
            }

            // The decode itself (prefix rule, codec, kind check,
            // unique-ID assignment) is shared with the .txt/.xml
            // formats in InventoryFileIO.
            return InventoryFileIO.TryDecodeSlot(
                codeString, kind, isBank, exportedUniqueId, usedUniqueIds, out slot);
        }
    }

    internal sealed class JsonImportException : Exception
    {
        public JsonImportException(string message)
            : base(message)
        {
        }

        public JsonImportException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
