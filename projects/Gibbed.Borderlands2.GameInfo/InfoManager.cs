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

// Phase 1 (unified editor, TJRitz fork): InfoManager now holds one
// GameInfoSet per game and delegates to the active one. The static
// property surface is unchanged, so existing call sites are
// behavior-identical for Borderlands 2. SetGame() swaps the active
// set when a save of another game is opened (or the user switches
// games in the shell); sets load lazily and are cached.

using System.Collections.Generic;

namespace Gibbed.Borderlands2.GameInfo
{
    public static class InfoManager
    {
        private static readonly Dictionary<GameKind, GameInfoSet> _Sets =
            new Dictionary<GameKind, GameInfoSet>();
        private static GameInfoSet _Current;

        public static GameKind CurrentGame
        {
            get { return _Current.Game; }
        }

        public static GameInfoSet Current
        {
            get { return _Current; }
        }

        public static void SetGame(GameKind game)
        {
            GameInfoSet set;
            if (_Sets.TryGetValue(game, out set) == false)
            {
                set = GameInfoSet.Load(game);
                _Sets.Add(game, set);
            }

            _Current = set;
        }

        public static InfoDictionary<DownloadablePackageDefinition> DownloadablePackages
        {
            get { return _Current.DownloadablePackages; }
        }

        public static InfoDictionary<DownloadableContentDefinition> DownloadableContents
        {
            get { return _Current.DownloadableContents; }
        }

        public static InfoDictionary<Platform, PlatformConfiguration> PlatformConfigurations
        {
            get { return _Current.PlatformConfigurations; }
        }

        public static AssetLibraryManager AssetLibraryManager
        {
            get { return _Current.AssetLibraryManager; }
        }

        public static InfoDictionary<PlayerClassDefinition> PlayerClasses
        {
            get { return _Current.PlayerClasses; }
        }

        public static InfoDictionary<WeaponTypeDefinition> WeaponTypes
        {
            get { return _Current.WeaponTypes; }
        }

        public static InfoDictionary<WeaponNamePartDefinition> WeaponNameParts
        {
            get { return _Current.WeaponNameParts; }
        }

        public static InfoDictionary<WeaponBalanceDefinition> WeaponBalance
        {
            get { return _Current.WeaponBalance; }
        }

        public static InfoDictionary<WeaponPartDefinition> WeaponParts
        {
            get { return _Current.WeaponParts; }
        }

        public static InfoDictionary<ItemDefinition> Items
        {
            get { return _Current.Items; }
        }

        public static InfoDictionary<ItemNamePartDefinition> ItemNameParts
        {
            get { return _Current.ItemNameParts; }
        }

        public static InfoDictionary<ItemBalanceDefinition> ItemBalance
        {
            get { return _Current.ItemBalance; }
        }

        public static InfoDictionary<ItemPartDefinition> ItemParts
        {
            get { return _Current.ItemParts; }
        }

        public static InfoDictionary<CustomizationDefinition> Customizations
        {
            get { return _Current.Customizations; }
        }

        public static InfoDictionary<TravelStationDefinition> TravelStations
        {
            get { return _Current.TravelStations; }
        }

        public static InfoDictionary<FastTravelStationOrdering> FastTravelStationOrdering
        {
            get { return _Current.FastTravelStationOrdering; }
        }

        static InfoManager()
        {
            SetGame(GameKind.Borderlands2);
        }

        // Just a way to get the static initializer called.
        public static void Touch()
        {
        }
    }
}
