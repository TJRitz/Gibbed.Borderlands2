// New file added 2026-12-02 (TJRitz fork): Safe Load row for a
// backpack/bank slot whose serial this editor cannot decode
// because it references custom/modded content (e.g. an Arcania
// weapon from an SDK mod: its balance/part indexes point past
// the stock asset tables). Before Safe Load such slots were
// kept in a hidden "broken" list and the open dialog framed
// them as failed loads; a re-encode mismatch could even fail
// the whole save open. Now the slot shows in the list as
// Custom / Unknown, its original packed data is written back
// verbatim on save (position included), and operations that
// would rewrite it (part sync, presets, duplicate, move
// between backpack and bank) are refused with an explanation
// instead of destroying it.

using System;
using Caliburn.Micro;
using TJ.Borderlands.SaveFormats.WillowTwo;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;
using TJ.Borderlands.SaveFormats.WillowTwo.Models;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal class CustomPreservedSlotViewModel : PropertyChangedBase, IBackpackSlotViewModel, IBaseSlotViewModel, ICustomUnknownSlot
    {
        public System.Collections.ObjectModel.ObservableCollection<GearStatLine> StatLines { get; } =
            new System.Collections.ObjectModel.ObservableCollection<GearStatLine>();

        public string StatNote
        {
            get { return "Custom/modded gear — kept exactly as stored, no stat card."; }
        }

        private readonly PackedWeaponData _PackedWeaponData;
        private readonly PackedItemData _PackedItemData;
        private readonly BankSlot _BankSlot;
        private readonly byte[] _Serial;
        private readonly bool _IsWeapon;
        private readonly int _UniqueId;
        private readonly int _GradeIndex;
        private readonly int _GameStage;
        private readonly string _ErrorMessage;
        private readonly IPackableSlot _StubSlot;
        private bool _IsTicked;
        private int _Index;

        private CustomPreservedSlotViewModel(
            PackedWeaponData packedWeaponData,
            PackedItemData packedItemData,
            BankSlot bankSlot,
            byte[] serial,
            bool fallbackIsWeapon,
            Platform platform,
            Exception exception)
        {
            this._PackedWeaponData = packedWeaponData;
            this._PackedItemData = packedItemData;
            this._BankSlot = bankSlot;
            this._Serial = serial;
            this._ErrorMessage = exception != null ? exception.Message : "unknown decode failure";

            var isWeapon = fallbackIsWeapon;
            var uniqueId = 0;
            var gradeIndex = -1;
            var gameStage = -1;
            if (BackpackDataHelper.TryReadHeader(
                    serial,
                    platform,
                    out var headerIsWeapon,
                    out var headerUniqueId,
                    out var setId,
                    out var headerGradeIndex,
                    out var headerGameStage) == true)
            {
                isWeapon = headerIsWeapon;
                uniqueId = headerUniqueId;
                gradeIndex = headerGradeIndex;
                gameStage = headerGameStage;
            }

            this._IsWeapon = isWeapon;
            this._UniqueId = uniqueId;
            this._GradeIndex = gradeIndex;
            this._GameStage = gameStage;

            // The stub only carries the unique id (used by the
            // editor's duplicate-id checks). It is never encoded:
            // export writes the original packed data instead, and
            // every operation that would encode or convert the
            // stub refuses preserved slots first.
            if (bankSlot != null)
            {
                this._StubSlot = isWeapon == true
                    ? (IPackableSlot)new BaseWeapon() { UniqueId = uniqueId }
                    : new BaseItem() { UniqueId = uniqueId };
            }
            else
            {
                this._StubSlot = isWeapon == true
                    ? (IPackableSlot)new BackpackWeapon() { UniqueId = uniqueId }
                    : new BackpackItem() { UniqueId = uniqueId };
            }
        }

        public static CustomPreservedSlotViewModel FromBackpackWeapon(
            PackedWeaponData packed, Platform platform, Exception exception)
        {
            return new CustomPreservedSlotViewModel(
                packed, null, null, packed.InventorySerialNumber, true, platform, exception);
        }

        public static CustomPreservedSlotViewModel FromBackpackItem(
            PackedItemData packed, Platform platform, Exception exception)
        {
            return new CustomPreservedSlotViewModel(
                null, packed, null, packed.InventorySerialNumber, false, platform, exception);
        }

        public static CustomPreservedSlotViewModel FromBankSlot(
            BankSlot bankSlot, Platform platform, Exception exception)
        {
            return new CustomPreservedSlotViewModel(
                null, null, bankSlot, bankSlot.InventorySerialNumber, false, platform, exception);
        }

        public PackedWeaponData PackedWeaponData
        {
            get { return this._PackedWeaponData; }
        }

        public PackedItemData PackedItemData
        {
            get { return this._PackedItemData; }
        }

        public BankSlot BankSlot
        {
            get { return this._BankSlot; }
        }

        public byte[] SerialBytes
        {
            get { return this._Serial; }
        }

        public bool IsWeapon
        {
            get { return this._IsWeapon; }
        }

        public string ErrorMessage
        {
            get { return this._ErrorMessage; }
        }

        public bool IsCustomUnknown
        {
            get { return true; }
        }

        public IBackpackSlot BackpackSlot
        {
            get { return this._StubSlot as IBackpackSlot; }
        }

        public IPackableSlot BaseSlot
        {
            get { return this._StubSlot; }
        }

        public string DisplayName
        {
            get
            {
                var kind = this._IsWeapon == true ? "Custom weapon" : "Custom item";
                if (this._GameStage >= 0)
                {
                    return string.Format(
                        "{0} (modded, level {1})",
                        kind,
                        SlotDisplay.LevelText(this._GameStage, GameModules.Current.Kind));
                }

                return kind + " (modded)";
            }
        }

        public string DisplayGroup
        {
            get { return "Custom / Unknown"; }
        }

        public string DisplayCategory
        {
            get { return "Custom / Unknown"; }
        }

        public int DisplayGroupOrder
        {
            get { return 3; }
        }

        public int DisplayCategoryOrder
        {
            get { return 0; }
        }

        public bool IsTicked
        {
            get { return this._IsTicked; }
            set
            {
                this._IsTicked = value;
                this.NotifyOfPropertyChange(nameof(IsTicked));
            }
        }

        public int Index
        {
            get { return this._Index; }
            set
            {
                this._Index = value;
                this.NotifyOfPropertyChange(nameof(Index));
            }
        }

        // A custom/modded slot is not a sanity failure — it is
        // warned about as custom content, never flagged
        // black-rarity and never "fixed".
        public bool FailsSanityCheck
        {
            get { return false; }
        }

        public string KindText
        {
            get { return this._IsWeapon == true ? "Weapon" : "Item"; }
        }

        public string LevelText
        {
            get
            {
                return this._GameStage >= 0
                    ? SlotDisplay.LevelText(this._GameStage, GameModules.Current.Kind)
                    : "unknown";
            }
        }

        public string DetailText
        {
            get
            {
                return "This slot holds custom/modded content this editor doesn't know (for example a weapon added by a mod). " +
                       "Safe Load keeps it exactly as stored — saving writes its original data back untouched, so it stays in your game. " +
                       "It can't be part-edited, synced, duplicated or moved between the backpack and bank from here, because the editor can't rewrite content it can't read. " +
                       "You can still copy its code, or delete the slot if you really want it gone.";
            }
        }
    }
}
