// fix11 checks folded into the repo suite (Dec 6, 2026):
// FFYL SDK mod, settings-UI fixes (batch C), and the SDK
// layout-census + dedupe-identity fixtures (batch B).
// Folded from the mission harness so CI guards them.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Gibbed.Borderlands2.SaveEdit;
using Newtonsoft.Json.Linq;

internal static partial class Program
{
    private static void RunFix11Tests()
    {
        RunSdkSettingsUiTests();
        RunFix11CensusTests();
        RunMoveInFfylTests();
        RunTjJsonTests();
    }

    // Newtonsoft retirement (Dec 17, 2026): the parser changed,
    // the settings format did not. A settings-shaped document
    // round-trips byte-for-byte, date-looking strings stay
    // strings, whole numbers stay whole, strict JSON only.
    private static void RunTjJsonTests()
    {
        var settingsText =
            "{\r\n" +
            "  \"theme\": \"After Hours\",\r\n" +
            "  \"customTheme\": {\r\n" +
            "    \"TjAccent\": \"#E87722\"\r\n" +
            "  },\r\n" +
            "  \"hiddenSections\": [],\r\n" +
            "  \"autoMaximize\": true,\r\n" +
            "  \"inventoryLayout\": 2,\r\n" +
            "  \"lastFolder\": \"2026-12-17T10:00:00Z\"\r\n" +
            "}";
        var parsed = TjJson.Parse(settingsText) as JObject;
        Check(parsed != null && TjJson.Write(parsed) == settingsText,
            "tjjson: settings document round-trips byte-for-byte");
        JToken folder;
        Check(parsed != null &&
              parsed.TryGetValue("lastFolder", out folder) == true &&
              folder.Type == JTokenType.String &&
              folder.JsonStringOrNull() == "2026-12-17T10:00:00Z",
            "tjjson: date-looking string stays a string");
        var strict = false;
        try
        {
            TjJson.Parse("{\"a\":1,}");
        }
        catch
        {
            strict = true;
        }

        Check(strict == true, "tjjson: trailing comma rejected (strict JSON)");
        Check(TjJson.Write(TjJson.Number(2)) == "2" &&
              TjJson.Write(TjJson.Number(2.5)) == "2.5",
            "tjjson: whole numbers stay whole, fractions stay fractions");
    }

    private static void RunSdkSettingsUiTests()
    {
        // fix11 batch C: settings values, enum dropdowns,
        // escapes, version/author segments, slider tracks,
        // Browse selection + scroll preservation wiring.
        var root = Path.Combine(
            Path.GetTempPath(), "tj-sdk-settings-ui-" + global::System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "sdk_mods", "settings"));

        // Spawn Multiplier replica (real source shape:
        // decorator kwargs, StrEnum choices via list(),
        // f-string description concatenation).
        var spawnDir = Path.Combine(root, "sdk_mods", "SpawnMultiplierReplica");
        Directory.CreateDirectory(spawnDir);
        File.WriteAllText(Path.Combine(spawnDir, "__init__.py"),
            "from enum import StrEnum\n" +
            "from mods_base import SliderOption, SpinnerOption, build_mod\n" +
            "class SpawnLimitType(StrEnum):\n" +
            "    Standard = \"Standard\"\n" +
            "    Linear = \"Linear\"\n" +
            "    Unlimited = \"Unlimited\"\n" +
            "    Custom = \"Custom\"\n" +
            "@SliderOption(\n" +
            "    identifier=\"Multiplier\",\n" +
            "    value=4,\n" +
            "    min_value=1,\n" +
            "    max_value=25,\n" +
            "    description=\"The amount to multiply spawns by.\",\n" +
            ").set_on_change()\n" +
            "def multiplier_slider(opt, new_value):\n    pass\n" +
            "@SpinnerOption(\n" +
            "    identifier=\"Spawn Limit\",\n" +
            "    value=SpawnLimitType.Linear,\n" +
            "    choices=list(SpawnLimitType),\n" +
            "    description=(\n" +
            "        \"How to handle the spawn limit.\"\n" +
            "        f\" {SpawnLimitType.Standard}: Don't change it;\"\n" +
            "        f\" {SpawnLimitType.Linear}: Increase linearly with the multiplier;\"\n" +
            "        f\" {SpawnLimitType.Unlimited}: Remove it;\"\n" +
            "        f\" {SpawnLimitType.Custom}: Apply a custom multiplier.\"\n" +
            "    ),\n" +
            ").set_on_change()\n" +
            "def spawn_limit_spinner(opt, new_value):\n    pass\n" +
            "mod = build_mod(options=[multiplier_slider, spawn_limit_spinner])\n");

        // Escapes: \n becomes a real newline, unknown
        // escapes (\d) survive, \x41 decodes.
        var escDir = Path.Combine(root, "sdk_mods", "EscapesMod");
        Directory.CreateDirectory(escDir);
        File.WriteAllText(Path.Combine(escDir, "__init__.py"),
            "from mods_base import BoolOption, build_mod\n" +
            "esc = BoolOption(\"Escapes\", True, description=\"line one\\nline two \\d stays \\x41 end\")\n" +
            "build_mod()\n");

        // f-string settings path.
        var fsDir = Path.Combine(root, "sdk_mods", "FStringSettingsMod");
        Directory.CreateDirectory(fsDir);
        File.WriteAllText(Path.Combine(fsDir, "__init__.py"),
            "from mods_base import SETTINGS_DIR, build_mod\n" +
            "build_mod(settings_file=f\"{SETTINGS_DIR}/FStringSettings.json\")\n");

        // Mod with no options at all (Unlocked Vehicles /
        // Unofficial Patch SDK shape): truthful note.
        var noneDir = Path.Combine(root, "sdk_mods", "NoOptionsMod");
        Directory.CreateDirectory(noneDir);
        File.WriteAllText(Path.Combine(noneDir, "__init__.py"),
            "from mods_base import build_mod\nbuild_mod()\n");

        var mods = SdkMods.EnumerateMods(root);
        var spawn = mods.FirstOrDefault(m => m.Name == "SpawnMultiplierReplica");
        Check(spawn != null, "fix11C: spawn replica enumerated");
        if (spawn != null)
        {
            var mult = spawn.Options.FirstOrDefault(o => o.Identifier == "Multiplier");
            var multDefault = mult == null ? null : mult.DefaultValue.JsonNumberOrNull();
            Check(mult != null && multDefault != null && multDefault.Value == 4 &&
                  mult.MinValue == 1 && mult.MaxValue == 25,
                "fix11C: decorator slider kwargs load (value 4, range 1-25, not 0)");
            var limit = spawn.Options.FirstOrDefault(o => o.Identifier == "Spawn Limit");
            var limitDefault = limit == null ? null : limit.DefaultValue.JsonStringOrNull();
            Check(limit != null && limit.Choices.Count == 4 &&
                  limit.Choices[0] == "Standard" && limit.Choices[1] == "Linear" &&
                  limit.Choices[2] == "Unlimited" && limit.Choices[3] == "Custom" &&
                  limitDefault != null && limitDefault == "Linear",
                "fix11C: enum dropdown binds (list(Enum) choices, Linear default)");
            Check(limit != null &&
                  limit.Description.Contains("Standard: Don't change it") &&
                  limit.Description.Contains("Linear: Increase linearly") &&
                  limit.Description.Contains("{SpawnLimitType") == false &&
                  limit.Description.Contains("SpawnLimitType.") == false,
                "fix11C: description enum references read as plain names");
            // Saved value wins over default; missing value
            // falls back to the declared default.
            var settings = TjJson.Parse(
                "{\"options\":{\"Multiplier\":7,\"Spawn Limit\":\"Custom\"}}") as JObject;
            var multLoaded = SdkMods.GetOptionValue(settings, mult).JsonNumberOrNull();
            var limitLoaded = SdkMods.GetOptionValue(settings, limit).JsonStringOrNull();
            Check(multLoaded != null && multLoaded.Value == 7 &&
                  limitLoaded != null && limitLoaded == "Custom",
                "fix11C: saved settings values load");
            var empty = TjJson.Parse("{}") as JObject;
            var multFallback = SdkMods.GetOptionValue(empty, mult).JsonNumberOrNull();
            Check(multFallback != null && multFallback.Value == 4,
                "fix11C: missing saved value falls back to declared default");
        }

        var esc = mods.FirstOrDefault(m => m.Name == "EscapesMod");
        var escOpt = esc == null ? null : esc.Options.FirstOrDefault(o => o.Identifier == "Escapes");
        Check(escOpt != null &&
              escOpt.Description.Contains("line one\nline two") &&
              escOpt.Description.Contains("\\d stays") &&
              escOpt.Description.Contains("A end") &&
              escOpt.Description.Contains("\\n") == false,
            "fix11C: description escapes unescaped (\\n real newline, \\d kept, \\x41 decoded)");

        var fs = mods.FirstOrDefault(m => m.Name == "FStringSettingsMod");
        Check(fs != null && fs.SettingsPath != null &&
              fs.SettingsPath.EndsWith(Path.Combine("settings", "FStringSettings.json")) &&
              fs.SettingsPath.Contains("{SETTINGS_DIR}") == false,
            "fix11C: {SETTINGS_DIR} f-string settings path resolves");

        var none = mods.FirstOrDefault(m => m.Name == "NoOptionsMod");
        Check(none != null && none.Options.Count == 0 &&
              none.ParseNote.Contains("declares no settings options"),
            "fix11C: option-less mod gets truthful no-options note");

        // Version/author row segments.
        var bare = new SdkModInfo();
        var full = new SdkModInfo { Version = "1.2", Author = "TJ Test" };
        Check(bare.VersionText == "" && bare.AuthorText == "" &&
              full.VersionText == "  v1.2" && full.AuthorText == "  by TJ Test",
            "fix11C: VersionText/AuthorText empty-safe (no dangling v by)");

        // Source wiring: XAML bindings, VM fallbacks,
        // Browse selection preservation, scroll guards,
        // theme slider tracks.
        var saveEditRoot =
            RepoPaths.SaveEditRoot;
        var modsXaml = File.ReadAllText(saveEditRoot + "/Tabs/ModsView.xaml");
        var modsVm = File.ReadAllText(saveEditRoot + "/Tabs/ModsViewModel.cs");
        var modsCode = File.ReadAllText(saveEditRoot + "/Tabs/ModsView.xaml.cs");
        Check(modsXaml.Contains("StringFormat='  v{0}'") == false &&
              modsXaml.Contains("StringFormat='  by {0}'") == false &&
              modsXaml.Contains("Path=VersionText") && modsXaml.Contains("Path=AuthorText"),
            "fix11C: rows bind VersionText/AuthorText, no StringFormat dangling");
        Check(modsXaml.Contains("IsSelectionRangeEnabled=\"True\"") &&
              modsXaml.Contains("SelectionEnd=\"{Binding Path=NumberValue}\"") &&
              modsXaml.Contains("ItemsSource=\"{Binding Path=DisplayChoices}\""),
            "fix11C: settings slider selection range + plain choice names bound");
        Check(modsVm.Contains("DisplayChoices") && modsVm.Contains("PlainChoiceName") &&
              modsVm.Contains("FindChoiceIndex") &&
              modsVm.Contains("this._LoadedValue ?? this.Option.DefaultValue") &&
              modsVm.Contains("BoolLabel"),
            "fix11C: option row default fallback + plain-name choice matching + toggle word");
        Check(modsXaml.Contains("SelectedItem=\"{Binding Path=SelectedSdkBrowseRow, Mode=TwoWay}\"") &&
              modsVm.Contains("selectedKey") &&
              modsVm.Contains("this._SelectedSdkBrowseRow.Entry.Db"),
            "fix11C: Browse selection is TwoWay and survives list rebuilds");
        Check(modsCode.Contains("RequestBringIntoViewEvent") &&
              modsCode.Contains("OnSdkSelectionChanged") &&
              modsCode.Contains("ScrollToVerticalOffset") &&
              modsXaml.Contains("x:Name=\"ModsPageScroller\""),
            "fix11C: page scroll preserved across selection changes (video item 8)");
        foreach (var theme in new[] { "Themes/Weeknd/AfterHours.xaml", "Themes/Light.xaml" })
        {
            var themeText = File.ReadAllText(saveEditRoot + "/" + theme);
            Check(themeText.Contains("TrackBackground") &&
                  themeText.Contains("TjTextMuted") &&
                  themeText.Contains("IsSelectionRangeEnabled") &&
                  themeText.Contains("PART_SelectionRange"),
                "fix11C: slider track visible in " + theme);
        }
    }


    private static void RunFix11CensusTests()
    {
        // fix11 batch B: layout census shapes + dedupe
        // identity (folded from the mission harness).
        var root = SdkCatalogFixtureRoot();
        string error;
        string line;
        var zipEntry = new SdkCatalogEntry
        {
            Db = "willow2", EntryFile = "FolderMod", ModuleName = "FolderMod",
            DisplayName = "Folder Mod", Version = "1.0",
            DownloadUrl = "https://example.com/FolderMod.zip",
        };
            var dropsEntry = new SdkCatalogEntry
            {
                Db = "willow1", EntryFile = "DedicatedDrops", ModuleName = "DedicatedDrops",
                DisplayName = "Dedicated Drops", Version = "1.2.0",
                DownloadUrl = "https://example.com/DedicatedDrops.zip",
            };
            var dropsSdkmod = SdkCatalogZip(
                "DedicatedDrops/__init__.py", "# drops\n",
                "DedicatedDrops/pyproject.toml",
                "[project]\nname = \"DedicatedDrops\"\nversion = \"1.2.0\"\n\n[tool.sdkmod]\nname = \"Dedicated Drops\"\n");
            var dropsZip = Bl1SdkMods.BuildStoredZip(new List<Bl1SdkMods.ZipEntryData>
            {
                new Bl1SdkMods.ZipEntryData { Name = "DedicatedDropsSDK/Borderlands/sdk_mods/DedicatedDrops.sdkmod", Data = dropsSdkmod },
                new Bl1SdkMods.ZipEntryData { Name = "DedicatedDropsSDK/Borderlands/WillowGame/CookedPC/DLC/DedicatedDropsSDK/Drops.upk", Data = global::System.Text.Encoding.UTF8.GetBytes("upk") },
                new Bl1SdkMods.ZipEntryData { Name = "DedicatedDropsSDK/Borderlands/WillowGame/CookedPC/DLC/DedicatedDropsSDK/chances.txt", Data = global::System.Text.Encoding.UTF8.GetBytes("50") },
                new Bl1SdkMods.ZipEntryData { Name = "README.md", Data = global::System.Text.Encoding.UTF8.GetBytes("readme") },
            });
            line = SdkCatalogInstall.InstallModFromBytes(root, dropsEntry, dropsZip, out error);
            Check(line != null &&
                  File.Exists(Path.Combine(root, "sdk_mods", "DedicatedDrops.sdkmod")) == true &&
                  File.Exists(Path.Combine(root, "WillowGame", "CookedPC", "DLC", "DedicatedDropsSDK", "Drops.upk")) == true &&
                  File.Exists(Path.Combine(root, "WillowGame", "CookedPC", "DLC", "DedicatedDropsSDK", "chances.txt")) == true,
                "sdk census: Dedicated Drops nested game-tree installs (sdkmod + DLC files)");

            var nestedZip = SdkCatalogZip(
                "Wrapper/UltimateScavengerMod/__init__.py", "# scav\n",
                "Wrapper/UltimateScavengerMod/data.txt", "x\n");
            line = SdkCatalogInstall.InstallModFromBytes(root, zipEntry, nestedZip, out error);
            Check(line != null &&
                  File.Exists(Path.Combine(root, "sdk_mods", "UltimateScavengerMod", "__init__.py")) == true &&
                  Directory.Exists(Path.Combine(root, "sdk_mods", "Wrapper")) == false,
                "sdk census: nested package installs the mod root, not the wrapper");

            var pyrootZip = SdkCatalogZip(
                "pyproject.toml", "[project]\nname = \"PyRootMod\"\nversion = \"1.0\"\n\n[tool.sdkmod]\nname = \"Py Root Mod\"\n",
                "src/PyRootMod/__init__.py", "# pyroot\n");
            line = SdkCatalogInstall.InstallModFromBytes(root, zipEntry, pyrootZip, out error);
            Check(line != null &&
                  File.Exists(Path.Combine(root, "sdk_mods", "PyRootMod", "__init__.py")) == true &&
                  File.Exists(Path.Combine(root, "sdk_mods", "PyRootMod", "pyproject.toml")) == true,
                "sdk census: pyproject-rooted package names folder from [project] and carries pyproject");

            var looseZip = SdkCatalogZip(
                "__init__.py", "# loose\n",
                "helper.py", "# helper\n");
            line = SdkCatalogInstall.InstallModFromBytes(root, zipEntry, looseZip, out error);
            Check(line != null &&
                  File.Exists(Path.Combine(root, "sdk_mods", "FolderMod", "helper.py")) == true,
                "sdk census: loose-root mod installs under the entry folder");

            var bundleZip = SdkCatalogZip(
                "BundleA/__init__.py", "# a\n",
                "BundleA/backends/__init__.py", "# subpackage\n",
                "BundleB/__init__.py", "# b\n");
            line = SdkCatalogInstall.InstallModFromBytes(root, zipEntry, bundleZip, out error);
            Check(line != null &&
                  File.Exists(Path.Combine(root, "sdk_mods", "BundleA", "__init__.py")) == true &&
                  File.Exists(Path.Combine(root, "sdk_mods", "BundleA", "backends", "__init__.py")) == true &&
                  File.Exists(Path.Combine(root, "sdk_mods", "BundleB", "__init__.py")) == true &&
                  Directory.Exists(Path.Combine(root, "sdk_mods", "backends")) == false,
                "sdk census: bundle installs per root, subpackages stay inside their mod");

            var innerSdkmod = SdkCatalogZip(
                "InnerMod/__init__.py", "# inner\n");
            var zipWithSdkmod = Bl1SdkMods.BuildStoredZip(new List<Bl1SdkMods.ZipEntryData>
            {
                new Bl1SdkMods.ZipEntryData { Name = "downloads/InnerMod.sdkmod", Data = innerSdkmod },
            });
            line = SdkCatalogInstall.InstallModFromBytes(root, zipEntry, zipWithSdkmod, out error);
            Check(line != null &&
                  File.Exists(Path.Combine(root, "sdk_mods", "InnerMod.sdkmod")) == true,
                "sdk census: .sdkmod inside a zip drops into sdk_mods");

            var noMarkerZip = SdkCatalogZip("notes.txt", "hello\n");
            line = SdkCatalogInstall.InstallModFromBytes(root, zipEntry, noMarkerZip, out error);
            Check(line == null && error != null && error.Contains("does not hold an SDK mod"),
                "sdk census: markerless zip fails honestly");

            // Dedupe identity (fix11).
            var eb1 = new SdkCatalogEntry
            {
                Db = "willow1", EntryFile = "EnemyBalancer", ModuleName = "EnemyBalancer",
                Author = "", DownloadUrl = "https://example.com/EnemyBalancer.sdkmod",
                SupportedGames = new List<string> { "BL1", "BL1E" },
            };
            var eb2 = new SdkCatalogEntry
            {
                Db = "willow2", EntryFile = "EnemyBalancer", ModuleName = "EnemyBalancer",
                Author = "Some Author", DownloadUrl = "https://example.com/EnemyBalancer.sdkmod",
                SupportedGames = new List<string> { "BL2", "TPS" },
            };
            var mergedEb = SdkCatalog.MergeDuplicateEntries(
                new List<SdkCatalogEntry> { eb1, eb2 });
            Check(mergedEb.Count == 1 &&
                  mergedEb[0].SupportsGame("BL1") == true &&
                  mergedEb[0].SupportsGame("BL1E") == true &&
                  mergedEb[0].SupportsGame("BL2") == true &&
                  mergedEb[0].SupportsGame("TPS") == true &&
                  mergedEb[0].Author == "Some Author",
                "sdk dedupe: EnemyBalancer dual-database copies merge into one all-games row");
            var plu51 = new SdkCatalogEntry
            {
                Db = "willow2", EntryFile = "ExpAdjuster", ModuleName = "ExpAdjuster",
                Author = "plu5", DownloadUrl = "https://example.com/releases/latest",
            };
            var plu52 = new SdkCatalogEntry
            {
                Db = "willow2", EntryFile = "SavesBackuper", ModuleName = "SavesBackuper",
                Author = "plu5", DownloadUrl = "https://example.com/releases/latest",
            };
            Check(SdkCatalog.MergeDuplicateEntries(
                      new List<SdkCatalogEntry> { plu51, plu52 }).Count == 2,
                "sdk dedupe: shared manual URL never merges different mods");
            var diffAuthor = new SdkCatalogEntry
            {
                Db = "willow2", EntryFile = "EnemyBalancer", ModuleName = "EnemyBalancer",
                Author = "Other Author", DownloadUrl = "https://example.com/other.zip",
            };
            Check(SdkCatalog.MergeDuplicateEntries(
                      new List<SdkCatalogEntry> { eb2, diffAuthor }).Count == 2,
                "sdk dedupe: same name, different author and URL stays two rows");
            var authorsTable = new SdkCatalogEntry
            {
                Db = "willow1", EntryFile = "TableMod", ModuleName = "TableMod",
            };
            SdkCatalog.ParsePyproject(
                "[project]\nname = \"TableMod\"\nversion = \"1.0\"\n\n[[project.authors]]\nname = \"Table Author\"\n\n[tool.sdkmod]\nname = \"Table Mod\"\n",
                authorsTable);
            Check(authorsTable.Author == "Table Author",
                "sdk catalog: [[project.authors]] table author is read");
    }

    private static void RunMoveInFfylTests()
    {
        string buildError;
        var sdkmod = Bl1SdkMods.BuildMoveInFfylSdkmod(out buildError);
        Check(sdkmod != null && sdkmod.Length > 0,
            "move in ffyl: .sdkmod builds from embedded sources");
        if (sdkmod == null)
        {
            return;
        }

        string buildError2;
        var sdkmod2 = Bl1SdkMods.BuildMoveInFfylSdkmod(out buildError2);
        Check(sdkmod2 != null && sdkmod.SequenceEqual(sdkmod2),
            "move in ffyl: .sdkmod build is deterministic (same bytes twice)");

        string verifyError;
        Check(Bl1SdkMods.VerifySdkmodBytes(sdkmod, out verifyError),
            "move in ffyl: built .sdkmod passes the editor's own .sdkmod verification");

        var entries = Bl1SdkMods.ReadZip(sdkmod);
        var initEntry = entries.FirstOrDefault(e =>
            e.Name == "TJMoveInFFYL/__init__.py");
        var tomlEntry = entries.FirstOrDefault(e =>
            e.Name == "TJMoveInFFYL/pyproject.toml");
        Check(entries.Count == 2 && initEntry != null && tomlEntry != null,
            "move in ffyl: .sdkmod holds exactly TJMoveInFFYL/__init__.py + pyproject.toml");

        var initText = global::System.Text.Encoding.UTF8.GetString(initEntry.Data);
        Check(initText.Contains("WillowGame.WillowPawn:UpdateMovementAttributes") &&
              initText.Contains("Type.POST") &&
              initText.Contains("bInjuredState") &&
              initText.Contains("DEFAULT_ACCEL_RATE = 2048.0"),
            "move in ffyl: POST movement hook restores AccelRate 2048 while injured");
        Check(initText.Contains("\"Crawl speed\"") &&
              initText.Contains("175") &&
              initText.Contains("25") &&
              initText.Contains("440") &&
              initText.Contains("build_mod()"),
            "move in ffyl: crawl slider 175 default, 25-440 range");
        Check(initText.Contains("except Exception") || initText.Contains("except:"),
            "move in ffyl: hook body is fail-open");

        var tomlText = global::System.Text.Encoding.UTF8.GetString(tomlEntry.Data);
        Check(tomlText.Contains("name = \"Move In Fight For Your Life\"") &&
              tomlText.Contains("TJMoveInFFYL") &&
              tomlText.Contains("auto_enable = true") &&
              tomlText.Contains("\"BL1\"") &&
              tomlText.Contains("\"BL1E\"") &&
              tomlText.Contains("TJ Ritz"),
            "move in ffyl: pyproject identity (both editions, auto-enable, author)");

        var root = Path.Combine(
            Path.GetTempPath(),
            "tj-move-in-ffyl-" + System.Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            string detail;
            Check(Bl1SdkMods.GetMoveInFfylStateInRoot(root, out detail) ==
                  Bl1SdkMods.MoveInFfylState.NotInstalled &&
                  detail.Contains("not installed"),
                "move in ffyl: fresh game root reads not installed");

            string installError;
            var installed = Bl1SdkMods.InstallMoveInFfylFromBytes(
                root, sdkmod, out installError);
            Check(installed != null &&
                  File.Exists(installed) &&
                  File.ReadAllBytes(installed).SequenceEqual(sdkmod),
                "move in ffyl: install writes the .sdkmod byte-identical to the build");
            Check(Bl1SdkMods.GetMoveInFfylStateInRoot(root, out detail) ==
                  Bl1SdkMods.MoveInFfylState.InstalledOn &&
                  detail.Contains("on \u2014 while downed you crawl at 175"),
                "move in ffyl: install switches the mod on");

            var info = SdkMods.EnumerateMods(root).FirstOrDefault(m =>
                m.Name == Bl1SdkMods.MoveInFfylModule);
            Check(info != null && info.DisplayName == "Move In Fight For Your Life",
                "move in ffyl: mod list enumerates it as Move In Fight For Your Life");

            // Plant a crawl-speed choice, toggle off and
            // on: the merge must preserve it.
            var crawl = info == null
                ? null
                : info.Options.FirstOrDefault(o =>
                    o.Identifier.IndexOf("Crawl", StringComparison.OrdinalIgnoreCase) >= 0);
            string settingsError;
            var planted = crawl != null &&
                SdkMods.SaveSettings(
                    info,
                    new List<KeyValuePair<SdkOption, JToken>>()
                    {
                        new KeyValuePair<SdkOption, JToken>(
                            crawl, new JValue(300)),
                    },
                    true,
                    out settingsError);
            Check(planted,
                "move in ffyl: crawl-speed choice saves (300)");

            Check(Bl1SdkMods.SetMoveInFfylEnabledInRoot(root, false, out settingsError) &&
                  Bl1SdkMods.GetMoveInFfylStateInRoot(root, out detail) ==
                  Bl1SdkMods.MoveInFfylState.InstalledOff &&
                  detail.Contains("installed but off"),
                "move in ffyl: restore switches it off, files stay");
            Check(Bl1SdkMods.SetMoveInFfylEnabledInRoot(root, true, out settingsError) &&
                  Bl1SdkMods.GetMoveInFfylStateInRoot(root, out detail) ==
                  Bl1SdkMods.MoveInFfylState.InstalledOn,
                "move in ffyl: enable switches it back on");

            string note;
            var settings = info == null ? null : SdkMods.LoadSettings(info, out note);
            JToken crawlRaw = null;
            if (settings != null && crawl != null)
            {
                // Settings nest under "options" + the
                // option's path (SaveSettings layout).
                JToken sectionValue;
                var current = settings;
                if (settings.TryGetValue("options", out sectionValue) == true &&
                    sectionValue as JObject != null)
                {
                    current = sectionValue as JObject;
                }

                for (var i = 0; i < crawl.Path.Count - 1 && current != null; i++)
                {
                    JToken nextValue;
                    current = current.TryGetValue(crawl.Path[i], out nextValue) == true
                        ? nextValue as JObject
                        : null;
                }

                if (current != null && crawl.Path.Count > 0)
                {
                    current.TryGetValue(
                        crawl.Path[crawl.Path.Count - 1], out crawlRaw);
                }
            }

            var crawlValue = crawlRaw.JsonNumberOrNull();
            Check(crawlValue != null && crawlValue.Value == 300,
                "move in ffyl: crawl-speed choice survives off/on toggles");
        }
        finally
        {
            try
            {
                Directory.Delete(root, true);
            }
            catch
            {
            }
        }

        // Both editions supported: no edition refuses.
        string stateDetail;
        if (GamePatcher.FindBl1Exe(GamePatcher.Bl1Edition.Original) == null)
        {
            Check(Bl1SdkMods.GetMoveInFfylState(
                      GamePatcher.Bl1Edition.Original, out stateDetail) ==
                  Bl1SdkMods.MoveInFfylState.GameNotFound &&
                  stateDetail.Contains("was not found"),
                "move in ffyl: Original edition reads game-not-found with no exe (not refused)");
        }

        var saveEditRoot = RepoPaths.SaveEditRoot;
        var modsXaml = File.ReadAllText(saveEditRoot + "/Tabs/ModsView.xaml");
        Check(modsXaml.Contains("Move In Fight For Your Life") &&
              modsXaml.Contains("Bl1EnableMoveInFfyl") &&
              modsXaml.Contains("Bl1RestoreMoveInFfyl") &&
              modsXaml.Contains("Bl1MoveInFfylStatusText") &&
              modsXaml.Contains("movement is decided by the host"),
            "move in ffyl: Game Patches section wired in XAML with co-op caveat");
        var modsVm = File.ReadAllText(saveEditRoot + "/Tabs/ModsViewModel.cs");
        Check(modsVm.Contains("public void Bl1EnableMoveInFfyl()") &&
              modsVm.Contains("public void Bl1RestoreMoveInFfyl()") &&
              modsVm.Contains("Bl1MoveInFfylStatusText"),
            "move in ffyl: view-model actions wired");
        var csproj = File.ReadAllText(saveEditRoot + "/Gibbed.Borderlands2.SaveEdit.csproj");
        Check(csproj.Contains("Resources\\MoveInFFYL\\__init__.py") &&
              csproj.Contains("Resources\\MoveInFFYL\\pyproject.toml"),
            "move in ffyl: mod sources embedded by the project");
    }

}
