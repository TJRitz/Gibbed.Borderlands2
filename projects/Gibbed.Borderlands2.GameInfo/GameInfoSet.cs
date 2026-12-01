// Phase 1 (unified editor, TJRitz fork): one game's full data set
// (asset libraries, balances, parts, classes...), loaded from that
// game's embedded dumps. InfoManager holds the active set and
// delegates its long-standing static properties to it, so every
// existing call site keeps working unchanged.

namespace Gibbed.Borderlands2.GameInfo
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

        public static GameInfoSet Load(GameKind game)
        {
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
