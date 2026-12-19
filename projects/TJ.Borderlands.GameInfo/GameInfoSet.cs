// Phase 1 (unified editor, TJRitz fork): one game's full data set
// (asset libraries, balances, parts, classes...), loaded from that
// game's embedded dumps. InfoManager holds the active set and
// delegates its long-standing static properties to it, so every
// existing call site keeps working unchanged.

namespace TJ.Borderlands.GameInfo
{
    public sealed class GameInfoSet
    {
        public GameKind Game { get; private set; }
        public InfoDictionary<DownloadablePackageDefinition> DownloadablePackages { get; private set; }
        public InfoDictionary<DownloadableContentDefinition> DownloadableContents { get; private set; }
        public InfoDictionary<Platform, PlatformConfiguration> PlatformConfigurations { get; private set; }
        public AssetLibraryManager AssetLibraryManager { get; private set; }
        public InfoDictionary<PlayerClassDefinition> PlayerClasses { get; private set; }
        public InfoDictionary<WeaponTypeDefinition> WeaponTypes { get; private set; }
        public InfoDictionary<WeaponNamePartDefinition> WeaponNameParts { get; private set; }
        public InfoDictionary<WeaponBalanceDefinition> WeaponBalance { get; private set; }
        public InfoDictionary<WeaponPartDefinition> WeaponParts { get; private set; }
        public InfoDictionary<ItemDefinition> Items { get; private set; }
        public InfoDictionary<ItemNamePartDefinition> ItemNameParts { get; private set; }
        public InfoDictionary<ItemBalanceDefinition> ItemBalance { get; private set; }
        public InfoDictionary<ItemPartDefinition> ItemParts { get; private set; }
        public InfoDictionary<CustomizationDefinition> Customizations { get; private set; }
        public InfoDictionary<TravelStationDefinition> TravelStations { get; private set; }
        public InfoDictionary<FastTravelStationOrdering> FastTravelStationOrdering { get; private set; }

        private GameInfoSet()
        {
        }

        // Embedded-resource prefix per game: Borderlands 2 data lives
        // at Resources/Dumps/..., Pre-Sequel data at
        // Resources/Tps/Dumps/...
        public static string ResourcePrefixFor(GameKind game)
        {
            switch (game)
            {
                case GameKind.PreSequel:
                    return "Tps.";
                default:
                    return "";
            }
        }

        // Borderlands 1, Borderlands 3, Wonderlands and
        // Borderlands 4 do not use the
        // BL2-shaped definition system at all (BL1 parts are
        // string paths resolved against the BL1 manifest
        // tables; BL3/Wonderlands gear lives in item serials whose decode
        // tables are a later stream). Their sets are empty on
        // purpose: any BL2-shaped read while one of them is
        // active gets nothing instead of silently wrong BL2
        // data.
        public static GameInfoSet LoadEmpty(GameKind game)
        {
            return new GameInfoSet
            {
                Game = game,
                DownloadablePackages = new InfoDictionary<DownloadablePackageDefinition>(new System.Collections.Generic.Dictionary<string, DownloadablePackageDefinition>()),
                DownloadableContents = new InfoDictionary<DownloadableContentDefinition>(new System.Collections.Generic.Dictionary<string, DownloadableContentDefinition>()),
                PlatformConfigurations = new InfoDictionary<Platform, PlatformConfiguration>(new System.Collections.Generic.Dictionary<Platform, PlatformConfiguration>()),
                AssetLibraryManager = new AssetLibraryManager
                {
                    Configurations = new System.Collections.Generic.Dictionary<AssetGroup, AssetLibraryConfiguration>(),
                    Sets = new System.Collections.Generic.List<AssetLibrarySet>(),
                },
                PlayerClasses = new InfoDictionary<PlayerClassDefinition>(new System.Collections.Generic.Dictionary<string, PlayerClassDefinition>()),
                WeaponTypes = new InfoDictionary<WeaponTypeDefinition>(new System.Collections.Generic.Dictionary<string, WeaponTypeDefinition>()),
                WeaponNameParts = new InfoDictionary<WeaponNamePartDefinition>(new System.Collections.Generic.Dictionary<string, WeaponNamePartDefinition>()),
                WeaponBalance = new InfoDictionary<WeaponBalanceDefinition>(new System.Collections.Generic.Dictionary<string, WeaponBalanceDefinition>()),
                WeaponParts = new InfoDictionary<WeaponPartDefinition>(new System.Collections.Generic.Dictionary<string, WeaponPartDefinition>()),
                Items = new InfoDictionary<ItemDefinition>(new System.Collections.Generic.Dictionary<string, ItemDefinition>()),
                ItemNameParts = new InfoDictionary<ItemNamePartDefinition>(new System.Collections.Generic.Dictionary<string, ItemNamePartDefinition>()),
                ItemBalance = new InfoDictionary<ItemBalanceDefinition>(new System.Collections.Generic.Dictionary<string, ItemBalanceDefinition>()),
                ItemParts = new InfoDictionary<ItemPartDefinition>(new System.Collections.Generic.Dictionary<string, ItemPartDefinition>()),
                Customizations = new InfoDictionary<CustomizationDefinition>(new System.Collections.Generic.Dictionary<string, CustomizationDefinition>()),
                TravelStations = new InfoDictionary<TravelStationDefinition>(new System.Collections.Generic.Dictionary<string, TravelStationDefinition>()),
                FastTravelStationOrdering = new InfoDictionary<FastTravelStationOrdering>(new System.Collections.Generic.Dictionary<string, FastTravelStationOrdering>()),
            };
        }

        public static GameInfoSet Load(GameKind game)
        {
            if (game == GameKind.Borderlands1 || game == GameKind.Borderlands3 ||
                game == GameKind.Wonderlands || game == GameKind.Borderlands4)
            {
                return LoadEmpty(game);
            }

            var prefix = ResourcePrefixFor(game);
            var set = new GameInfoSet()
            {
                Game = game,
            };

            set.DownloadablePackages = Loaders.DownloadablePackageDefinitionLoader.Load(prefix);
            set.DownloadableContents = Loaders.DownloadableContentDefinitionLoader.Load(
                prefix, set.DownloadablePackages);

            set.PlatformConfigurations = Loaders.PlatformConfigurationLoader.Load(prefix);
            set.AssetLibraryManager = Loaders.AssetLibraryManagerLoader.Load(prefix);
            set.PlayerClasses = Loaders.PlayerClassDefinitionLoader.Load(
                prefix, set.DownloadableContents);

            set.WeaponTypes = Loaders.WeaponTypeDefinitionLoader.Load(prefix);
            set.WeaponNameParts = Loaders.WeaponNamePartDefinitionLoader.Load(prefix);
            set.WeaponBalance = Loaders.WeaponBalanceDefinitionLoader.Load(prefix, set.WeaponTypes);
            set.WeaponParts = Loaders.WeaponPartDefinitionLoader.Load(prefix);

            set.Items = Loaders.ItemDefinitionLoader.Load(prefix);
            set.ItemNameParts = Loaders.ItemNamePartDefinitionLoader.Load(prefix);
            set.ItemBalance = Loaders.ItemBalanceDefinitionLoader.Load(prefix, set.Items);
            set.ItemParts = Loaders.ItemPartDefinitionLoader.Load(prefix);

            set.Customizations = Loaders.CustomizationDefinitionLoader.Load(
                prefix, set.DownloadableContents);

            set.TravelStations = Loaders.TravelStationDefinitionLoader.Load(
                prefix, set.DownloadableContents);
            set.FastTravelStationOrdering = Loaders.FastTravelStationOrderingLoader.Load(
                prefix, set.TravelStations, set.DownloadableContents);

            return set;
        }
    }
}
