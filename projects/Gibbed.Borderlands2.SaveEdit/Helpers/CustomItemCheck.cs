// New file added 2026-12-02 (TJRitz fork): Safe Load detection
// for weapons/items whose balance, type, manufacturer or parts
// are not in the editor's game data (custom/modded gear, e.g.
// Arcania weapons added by SDK mods). Such slots still decode
// and round-trip (the serial format stores asset indexes), but
// the editor must not rewrite their parts: it cannot know what
// the custom parts do, and writing stock parts over them would
// destroy the modded item in game.

using System;
using System.Collections.Generic;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class CustomItemCheck
    {
        private static GameKind? _CachedKind;
        private static HashSet<string> _KnownWeaponParts;
        private static HashSet<string> _KnownWeaponManufacturers;
        private static HashSet<string> _KnownItemParts;
        private static HashSet<string> _KnownItemManufacturers;

        private static void EnsureCaches()
        {
            var kind = GameModules.Current.Kind;
            if (_CachedKind == kind && _KnownWeaponParts != null)
            {
                return;
            }

            _CachedKind = kind;

            _KnownWeaponParts = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in InfoManager.WeaponParts.Items)
            {
                _KnownWeaponParts.Add(kv.Key);
            }
            foreach (var kv in InfoManager.WeaponNameParts.Items)
            {
                _KnownWeaponParts.Add(kv.Key);
            }

            _KnownWeaponManufacturers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in InfoManager.WeaponBalance.Items)
            {
                if (kv.Value.Manufacturers != null)
                {
                    foreach (var manufacturer in kv.Value.Manufacturers)
                    {
                        _KnownWeaponManufacturers.Add(manufacturer);
                    }
                }
            }

            _KnownItemParts = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in InfoManager.ItemParts.Items)
            {
                _KnownItemParts.Add(kv.Key);
            }
            foreach (var kv in InfoManager.ItemNameParts.Items)
            {
                _KnownItemParts.Add(kv.Key);
            }

            _KnownItemManufacturers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in InfoManager.ItemBalance.Items)
            {
                if (kv.Value.Manufacturers != null)
                {
                    foreach (var manufacturer in kv.Value.Manufacturers)
                    {
                        _KnownItemManufacturers.Add(manufacturer);
                    }
                }
            }

            // Cross-type modding is content the editor knows: a
            // manufacturer or part from the other table (a shield
            // maker on a gun, an item part on a weapon) is known,
            // not custom. Only values in NEITHER table count.
            _KnownWeaponManufacturers.UnionWith(_KnownItemManufacturers);
            _KnownItemManufacturers.UnionWith(_KnownWeaponManufacturers);
            _KnownWeaponParts.UnionWith(_KnownItemParts);
            _KnownItemParts.UnionWith(_KnownWeaponParts);
        }

        private static bool IsNoPart(string value)
        {
            return string.IsNullOrEmpty(value) == true ||
                   value == "None" ||
                   SanityCheckerSettings.IsNonePart(value) == true;
        }

        private static bool IsUnknownPart(string value, HashSet<string> knownParts)
        {
            return IsNoPart(value) == false && knownParts.Contains(value) == false;
        }

        public static bool IsUnknownWeapon(BaseWeapon weapon)
        {
            if (weapon == null)
            {
                return false;
            }

            EnsureCaches();

            // A blank/new weapon under construction is not a
            // custom item.
            if (IsNoPart(weapon.Balance) == true && IsNoPart(weapon.WeaponType) == true)
            {
                return false;
            }

            // A balance from the OTHER table (a weapon balance
            // on an item, or an item balance on a weapon) is
            // cross-type modding the editor has always handled —
            // the balance is known, just paired unusually. Only
            // a balance in NEITHER table is custom content.
            if (IsNoPart(weapon.Balance) == false &&
                InfoManager.WeaponBalance.TryGetValue(weapon.Balance, out var balance) == false &&
                InfoManager.ItemBalance.TryGetValue(weapon.Balance, out var itemBalance) == false)
            {
                return true;
            }

            if (IsNoPart(weapon.WeaponType) == false &&
                InfoManager.WeaponTypes.TryGetValue(weapon.WeaponType, out var weaponType) == false)
            {
                return true;
            }

            if (IsNoPart(weapon.Manufacturer) == false &&
                _KnownWeaponManufacturers.Contains(weapon.Manufacturer) == false)
            {
                return true;
            }

            return IsUnknownPart(weapon.BodyPart, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.GripPart, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.BarrelPart, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.SightPart, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.StockPart, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.ElementalPart, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.Accessory1Part, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.Accessory2Part, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.MaterialPart, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.PrefixPart, _KnownWeaponParts) ||
                   IsUnknownPart(weapon.TitlePart, _KnownWeaponParts);
        }

        public static bool IsUnknownItem(BaseItem item)
        {
            if (item == null)
            {
                return false;
            }

            EnsureCaches();

            if (IsNoPart(item.Balance) == true && IsNoPart(item.Item) == true)
            {
                return false;
            }

            // Cross-type balances (see IsUnknownWeapon) are
            // known content, not custom.
            if (IsNoPart(item.Balance) == false &&
                InfoManager.ItemBalance.TryGetValue(item.Balance, out var balance) == false &&
                InfoManager.WeaponBalance.TryGetValue(item.Balance, out var weaponBalance) == false)
            {
                return true;
            }

            if (IsNoPart(item.Item) == false &&
                InfoManager.Items.TryGetValue(item.Item, out var definition) == false)
            {
                return true;
            }

            if (IsNoPart(item.Manufacturer) == false &&
                _KnownItemManufacturers.Contains(item.Manufacturer) == false)
            {
                return true;
            }

            return IsUnknownPart(item.AlphaPart, _KnownItemParts) ||
                   IsUnknownPart(item.BetaPart, _KnownItemParts) ||
                   IsUnknownPart(item.GammaPart, _KnownItemParts) ||
                   IsUnknownPart(item.DeltaPart, _KnownItemParts) ||
                   IsUnknownPart(item.EpsilonPart, _KnownItemParts) ||
                   IsUnknownPart(item.ZetaPart, _KnownItemParts) ||
                   IsUnknownPart(item.EtaPart, _KnownItemParts) ||
                   IsUnknownPart(item.ThetaPart, _KnownItemParts) ||
                   IsUnknownPart(item.MaterialPart, _KnownItemParts) ||
                   IsUnknownPart(item.PrefixPart, _KnownItemParts) ||
                   IsUnknownPart(item.TitlePart, _KnownItemParts);
        }
    }
}
