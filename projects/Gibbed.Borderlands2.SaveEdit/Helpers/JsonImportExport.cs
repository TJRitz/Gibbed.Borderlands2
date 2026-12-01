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
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class JsonImportExport
    {
        public const int CurrentVersion = 1;

        // One shared Random for the whole import (#154): a fresh Random
        // per slot seeds from the clock, so slots imported in the same
        // tick would all get the same unique ID.
        private static readonly Random _UniqueIdRandom = new Random();

        private static readonly Regex _CodeSignature =
            new Regex(@"(?<prefix>BL2|BLOZ)\((?<data>(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?)\)",
                      RegexOptions.CultureInvariant);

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
            var root = new JsonObject();
            root.Add("version", new JsonNumber(CurrentVersion));
            root.Add("app", new JsonString("Gibbed.Borderlands2.SaveEdit"));
            root.Add("game", new JsonString(GameModules.Current.DisplayName));
            root.Add("exportedAt",
                     new JsonString(DateTime.UtcNow.ToString(
                         "yyyy-MM-ddTHH:mm:ssZ",
                         CultureInfo.InvariantCulture)));

            var backpack = new JsonArray();
            if (backpackSlots != null)
            {
                foreach (var viewModel in backpackSlots)
                {
                    if (viewModel == null)
                    {
                        continue;
                    }
                    AddSlot(backpack, viewModel.BackpackSlot, viewModel.DisplayName,
                            slot => BackpackDataHelper.Encode(slot, Platform.PC));
                }
            }
            root.Add("backpack", backpack);

            var bank = new JsonArray();
            if (bankSlots != null)
            {
                foreach (var viewModel in bankSlots)
                {
                    if (viewModel == null)
                    {
                        continue;
                    }
                    AddSlot(bank, viewModel.BaseSlot, viewModel.DisplayName,
                            slot => BaseDataHelper.Encode(slot, Platform.PC));
                }
            }
            root.Add("bank", bank);

            return JsonWriter.Write(root);
        }

        public static ImportResult ImportFromJson(string json, IEnumerable<int> existingUniqueIds)
        {
            JsonValue rootValue;
            try
            {
                rootValue = JsonParser.Parse(json);
            }
            catch (JsonParseException e)
            {
                throw new JsonImportException("not valid JSON: " + e.Message, e);
            }

            var root = rootValue as JsonObject;
            if (root == null)
            {
                throw new JsonImportException("top level must be a JSON object");
            }

            var version = 1;
            JsonValue versionValue;
            if (root.TryGetValue("version", out versionValue) == true)
            {
                var versionNumber = versionValue as JsonNumber;
                int parsedVersion;
                if (versionNumber == null || versionNumber.TryGetInt32(out parsedVersion) == false)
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
            JsonArray array,
            IPackableSlot slot,
            string displayName,
            Func<IPackableSlot, byte[]> encode)
        {
            if (slot == null)
            {
                return;
            }

            var kind = GetKind(slot);
            if (kind == null)
            {
                return;
            }

            var entry = new JsonObject();
            entry.Add("kind", new JsonString(kind));
            entry.Add("type", new JsonString(GetSlotType(slot)));
            entry.Add("name",
                      new JsonString(string.IsNullOrEmpty(displayName) == true
                                         ? "Unknown"
                                         : displayName));
            entry.Add("uniqueId", new JsonNumber(slot.UniqueId));
            entry.Add("code", new JsonString(EncodeSlotToCode(slot, encode)));
            array.Add(entry);
        }

        // The same code the Copy Code button produces
        // (BackpackViewModel.EncodeSlotToCode /
        // BankViewModel.CopySelectedSlotCode): the unique ID is zeroed
        // first, so the code does not carry it -- the JSON entry carries
        // it instead.
        private static string EncodeSlotToCode(IPackableSlot slot, Func<IPackableSlot, byte[]> encode)
        {
            var copy = (IPackableSlot)slot.Clone();
            copy.UniqueId = 0;

            var data = encode(copy);
            return GameCodes.PrefixForCurrent() + Convert.ToBase64String(data, Base64FormattingOptions.None) + ")";
        }

        private static string GetKind(IPackableSlot slot)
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

        private static string GetSlotType(IPackableSlot slot)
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

        private static void ImportSlotArray(
            JsonObject root,
            string name,
            ImportResult result,
            HashSet<int> usedUniqueIds,
            bool isBank)
        {
            JsonValue value;
            if (root.TryGetValue(name, out value) == false)
            {
                return;
            }

            var array = value as JsonArray;
            if (array == null)
            {
                throw new JsonImportException("\"" + name + "\" must be an array");
            }

            var slots = isBank == true ? result.BankSlots : result.BackpackSlots;
            foreach (var item in array.Items)
            {
                var entry = item as JsonObject;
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
            JsonObject entry,
            HashSet<int> usedUniqueIds,
            bool isBank,
            out IPackableSlot slot)
        {
            slot = null;

            // "kind" is advisory metadata: when present it must agree with
            // the decoded slot; when missing, the decoded slot decides.
            string kind = null;
            JsonValue kindValue;
            if (entry.TryGetValue("kind", out kindValue) == true)
            {
                var kindString = kindValue as JsonString;
                if (kindString == null)
                {
                    return false;
                }
                kind = kindString.Value;
                if (kind != "weapon" && kind != "item")
                {
                    return false;
                }
            }

            JsonValue codeValue;
            if (entry.TryGetValue("code", out codeValue) == false)
            {
                return false;
            }
            var codeString = codeValue as JsonString;
            if (codeString == null)
            {
                return false;
            }

            var match = _CodeSignature.Match(codeString.Value);
            if (match.Success == false)
            {
                return false;
            }

            // Phase 1: a code only decodes into its own game's save.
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
            if (decodedKind == null || (kind != null && kind != decodedKind))
            {
                return false;
            }

            // Keep the exported unique ID unless it would collide with an
            // ID already in use (#154). A missing or non-integer uniqueId
            // just gets a fresh one -- the code itself never carries the ID.
            int uniqueId = 0;
            var hasUniqueId = false;
            JsonValue uniqueIdValue;
            if (entry.TryGetValue("uniqueId", out uniqueIdValue) == true)
            {
                var uniqueIdNumber = uniqueIdValue as JsonNumber;
                int parsedUniqueId;
                if (uniqueIdNumber != null &&
                    uniqueIdNumber.TryGetInt32(out parsedUniqueId) == true)
                {
                    uniqueId = parsedUniqueId;
                    hasUniqueId = true;
                }
            }
            if (hasUniqueId == false || usedUniqueIds.Contains(uniqueId) == true)
            {
                do
                {
                    uniqueId = _UniqueIdRandom.Next(int.MinValue, int.MaxValue);
                }
                while (usedUniqueIds.Contains(uniqueId) == true);
            }
            usedUniqueIds.Add(uniqueId);
            packable.UniqueId = uniqueId;

            slot = packable;
            return true;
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
