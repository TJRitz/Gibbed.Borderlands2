// Modernization Phase 0 (Terry, Dec 6 2026): manual
// checklist items converted to harness checks so Terry's
// test lap shrinks to what needs his eyes and the game.
// Every check names the v1.4.3 checklist line it retires
// ("[checklist #N]"). Items already covered by the older
// suites (ammo grid math, file-off counts, patcher byte
// identity, detection fixtures) are cross-referenced in
// terry-test-lap.md; this file adds the gaps: dialog chrome
// rules, edition target paths, computed file-off counts on
// a generated pack, SDK catalog dedupe, layout-census
// fixtures, and the engine's synthetic (CI-safe) subset.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using TJ.Borderlands.SaveFormats.WillowTwo;
using TJ.Borderlands.SaveEdit;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveEdit.Games;
using TJ.Borderlands.SaveFormats;
using TJ.Borderlands.SaveFormats.WillowOne;
using TJ.Borderlands.SaveFormats.Protobuf;
using WillowTwoSave = TJ.Borderlands.SaveFormats.WillowTwo.Models;

internal static partial class Program
{
    private static void RunPhase0Tests()
    {
        RunPhase0DialogTests();
        RunPhase0AsyncIoTests();
        RunPhase0EditionTargetTests();
        RunPhase0AmmoByteTests();
        RunPhase0FileOffCountTests();
        RunPhase0SdkDedupeTests();
        RunPhase0LayoutCensusTests();
        RunPhase0EngineSyntheticTests();
        RunFix11Tests();
        RunPartsGuideTests();
    }

    // ---- Checklist #1: dialogs ----
    // The black-band bug class: auto-sized dialogs must carry
    // no WindowChrome and no OS frame, and Esc closes them.
    // The visual half (one surface, no band) stays Terry's;
    // the structural rules are pinned here.
    private static void RunPhase0DialogTests()
    {
        var chrome = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/Helpers/ThemedWindowChrome.cs");
        Check(
            chrome.Contains("var chrome = autoSizedDialog == true") &&
            chrome.Contains("? null") &&
            chrome.Contains("window.SizeToContent != SizeToContent.Manual"),
            "[checklist #1] dialogs: auto-sized dialogs get no WindowChrome object");
        Check(
            chrome.Contains("? WindowStyle.None") &&
            chrome.Contains("if (chrome != null)"),
            "[checklist #1] dialogs: auto-sized dialogs go borderless (WindowStyle.None), chrome set only when present");
        Check(
            chrome.Contains("window.PreviewKeyDown +=") &&
            chrome.Contains("args.Key == Key.Escape") &&
            chrome.Contains("window.Close()"),
            "[checklist #1] dialogs: Esc closes every dialog (PreviewKeyDown wiring)");

        var messageBoxXaml = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/Helpers/ThemedMessageBoxWindow.xaml");
        Check(
            messageBoxXaml.Contains("SizeToContent=\"WidthAndHeight\"") &&
            DeclaresWindowChrome(messageBoxXaml) == false,
            "[checklist #1] dialogs: message prompt is auto-sized and carries no WindowChrome element");

        var messageBoxCode = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/Helpers/ThemedMessageBoxWindow.xaml.cs");
        Check(
            messageBoxCode.Contains("ThemedWindowChrome.ApplyDialog"),
            "[checklist #1] dialogs: message prompts route through the themed dialog chrome");

        // Every auto-sized Window in the editor must obey the
        // same rule: no shell WindowChrome element in XAML.
        var offenders = new List<string>();
        foreach (var xamlPath in Directory.GetFiles(
            RepoPaths.SaveEditRoot, "*.xaml", SearchOption.AllDirectories))
        {
            var xaml = File.ReadAllText(xamlPath);
            if (xaml.Contains("<Window ") == false &&
                xaml.Contains("<Window>") == false &&
                xaml.Contains("<Window\n") == false)
            {
                continue;
            }

            var autoSized =
                xaml.Contains("SizeToContent=\"WidthAndHeight\"") ||
                xaml.Contains("SizeToContent=\"Width\"") ||
                xaml.Contains("SizeToContent=\"Height\"");
            if (autoSized == true && DeclaresWindowChrome(xaml) == true)
            {
                offenders.Add(Path.GetFileName(xamlPath));
            }
        }

        Check(
            offenders.Count == 0,
            "[checklist #1] dialogs: no auto-sized window XAML declares WindowChrome" +
            (offenders.Count > 0 ? " (offenders: " + string.Join(", ", offenders.ToArray()) + ")" : ""));
    }

    // A WindowChrome *element or attached property*, not
    // the word in a comment (ThemedMessageBoxWindow.xaml
    // mentions ThemedWindowChrome in prose).
    private static bool DeclaresWindowChrome(string xaml)
    {
        return xaml.Contains("<WindowChrome") == true ||
            xaml.Contains(":WindowChrome") == true ||
            xaml.Contains("WindowChrome.WindowChrome") == true;
    }

    private static void RunPhase0AsyncIoTests()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tj-async-io-tests");
        if (Directory.Exists(dir) == true)
        {
            Directory.Delete(dir, true);
        }
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "cache.bin");
        var bytes = new byte[] { 1, 2, 3, 4, 5 };
        TjAsyncIO.WriteAllBytesAtomicAsync(path, bytes, CancellationToken.None)
            .GetAwaiter().GetResult();
        var read = TjAsyncIO.ReadAllBytesAsync(path, CancellationToken.None)
            .GetAwaiter().GetResult();
        Check(read.SequenceEqual(bytes) &&
              Directory.GetFiles(dir, "*.tjtmp-*").Length == 0,
            "async IO: atomic write round-trips and leaves no temp file");
        var libraryVm = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/Tabs/SaveLibraryViewModel.cs");
        var searchVm = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/Tabs/SearchSavesViewModel.cs");
        Check(libraryVm.Contains("TjAsyncIO.RunBackgroundAsync") &&
              searchVm.Contains("TjAsyncIO.RunBackgroundAsync"),
            "async IO: save discovery runs in the background, describing stays chunked on the UI thread");
    }

    // ---- Checklist #3/#4: edition target paths ----
    // Detection fixtures already prove exe resolution; pin
    // the patch.txt target and edition round-trip per
    // edition so a switch can never write beside the wrong
    // exe.
    private static void RunPhase0EditionTargetTests()
    {
        var fixtureRoot = Path.Combine(
            Path.GetTempPath(), "tj-phase0-edition-tests");
        if (Directory.Exists(fixtureRoot) == true)
        {
            Directory.Delete(fixtureRoot, true);
        }

        Directory.CreateDirectory(fixtureRoot);
        var library = MakeBl1FixtureLibrary(
            Path.Combine(fixtureRoot, "both"), true, true,
            "BorderlandsGOTYEnhanced", true);

        var enhancedExe = FindInFixture(
            GamePatcher.Bl1Edition.Enhanced, library);
        var originalExe = FindInFixture(
            GamePatcher.Bl1Edition.Original, library);
        Check(
            enhancedExe != null && originalExe != null &&
            enhancedExe != originalExe,
            "[checklist #4] editions: both editions resolve to distinct exes in one library");
        Check(
            GamePatcher.Bl1EditionFromExePath(enhancedExe) ==
                GamePatcher.Bl1Edition.Enhanced &&
            GamePatcher.Bl1EditionFromExePath(originalExe) ==
                GamePatcher.Bl1Edition.Original,
            "[checklist #4] editions: exe path round-trips to its edition");

        var enhancedPatch = Bl1TextMods.DeployedPath(enhancedExe);
        var originalPatch = Bl1TextMods.DeployedPath(originalExe);
        Check(
            enhancedPatch != null &&
            enhancedPatch.EndsWith(Path.Combine("Binaries", "Win64", "patch.txt")) == true,
            "[checklist #4] editions: Enhanced patch.txt targets Binaries\\Win64");
        Check(
            originalPatch != null &&
            originalPatch.StartsWith(Path.GetDirectoryName(originalExe)) == true &&
            originalPatch.EndsWith("patch.txt") == true &&
            originalPatch.Contains("Win64") == false,
            "[checklist #4] editions: Original patch.txt targets the Original Binaries folder, never Win64");
    }

    // ---- Checklist #5: ammo bytes ----
    // The grid suites pin parse/format/warnings; pin the
    // byte-level promise: an untouched save carrying
    // duplicate pools re-serializes byte-identical, and a
    // typed 9999999999 survives save + reload as the same
    // stored float.
    private static void RunPhase0AmmoByteTests()
    {
        var save = new TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame();
        save.AmmoPools.Add(new TJ.Borderlands.SaveFormats.WillowOne.Bl1AmmoPool
        {
            Resource = "d_resources.AmmoResources.Ammo_Repeater_Pistol",
            Pool = "d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool",
            Remaining = 50.0f,
            SduLevel = 0,
        });
        save.AmmoPools.Add(new TJ.Borderlands.SaveFormats.WillowOne.Bl1AmmoPool
        {
            Resource = "d_resources.AmmoResources.Ammo_Repeater_Pistol",
            Pool = "d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool",
            Remaining = 999.0f,
            SduLevel = 6,
        });

        byte[] first;
        using (var ms = new MemoryStream())
        {
            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, save);
            first = ms.ToArray();
        }

        TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame reparsed;
        using (var ms = new MemoryStream(first))
        {
            reparsed = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
        }

        byte[] second;
        using (var ms = new MemoryStream())
        {
            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, reparsed);
            second = ms.ToArray();
        }

        Check(
            first.SequenceEqual(second) == true,
            "[checklist #5] ammo: untouched duplicate-carrying save re-serializes byte-identical");
        Check(
            reparsed.AmmoPools.Count == 2,
            "[checklist #5] ammo: duplicate pool records ride through untouched (editor dedupes rows, never records)");

        var vm = new Bl1CharacterViewModel();
        vm.ImportData(save);
        Bl1AmmoPoolRow row = null;
        foreach (var candidate in vm.AmmoPools)
        {
            if (candidate.DisplayName.Contains("Repeater") == true)
            {
                row = candidate;
                break;
            }
        }

        Check(row != null, "[checklist #5] ammo: repeater row present for typed-value round-trip");
        if (row != null)
        {
            row.RemainingText = "9999999999";
            var exported = save;
            vm.ExportData(exported);
            byte[] edited;
            using (var ms = new MemoryStream())
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, exported);
                edited = ms.ToArray();
            }

            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame reloaded;
            using (var ms = new MemoryStream(edited))
            {
                reloaded = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
            }

            var pool = reloaded.AmmoPools.Find(
                p => p.Pool == "d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool");
            Check(
                pool != null && pool.Remaining == (float)9999999999.0 &&
                GridNumberText.FormatAmount(pool.Remaining) == "10000000000",
                "[checklist #5] ammo: typed 9999999999 saves and reloads as 10000000000");
        }
    }

    // ---- Checklist #16: file-off counts are computed ----
    // A generated pack with known tallies proves the deploy
    // counts come from the parse, never from constants.
    private static void RunPhase0FileOffCountTests()
    {
        var work = Path.Combine(Path.GetTempPath(), "tj-phase0-fileoff-tests");
        if (Directory.Exists(work) == true)
        {
            Directory.Delete(work, true);
        }

        Directory.CreateDirectory(work);

        const int onCount = 120;
        const int offCount = 30;
        var text = new System.Text.StringBuilder();
        text.Append("#<Generated>\n");
        for (var i = 0; i < onCount; i++)
        {
            text.Append("set GD_Gen" + i + " Balance Value " + i + "\n");
        }

        for (var i = 0; i < offCount; i++)
        {
            text.Append("#set GD_GenOff" + i + " Balance Value " + i + " <off>\n");
        }

        text.Append("#</Generated>\n");

        var packPath = Path.Combine(work, "generated.txt");
        File.WriteAllText(packPath, text.ToString());
        string error;
        var added = TextMods.AddModFile(GameKind.Borderlands2, packPath, out error);
        var entry = added == null ? null : TextMods.ParseModFile(added);
        Check(entry != null, "[checklist #16] file-off: generated pack parses (" + (error ?? "ok") + ")");
        if (entry == null)
        {
            return;
        }

        entry.IncludeFileOffCommands = false;
        var offDeployable = TextMods.DeployableCommands(entry)
            .Count(c => c.Kind == TextModCommandKind.Set);
        Check(
            offDeployable == onCount,
            "[checklist #16] file-off: toggle off deploys exactly the " + onCount + " file-enabled commands (got " + offDeployable + ")");

        entry.IncludeFileOffCommands = true;
        var onDeployable = TextMods.DeployableCommands(entry)
            .Count(c => c.Kind == TextModCommandKind.Set);
        Check(
            onDeployable == onCount + offCount,
            "[checklist #16] file-off: toggle on deploys all " + (onCount + offCount) + " commands (got " + onDeployable + ")");

        var category = entry.Root.Children[0];
        Check(
            category.Commands.Count == onCount + offCount,
            "[checklist #16] file-off: category holds every parsed command for the row counts");
    }

    // ---- Checklist #11: catalog dedupe ----
    // Terry's #611 screenshot: EnemyBalancer listed twice
    // (willow1 + willow2). One merged row, games unioned.
    private static void RunPhase0SdkDedupeTests()
    {
        var willow1 = new SdkCatalogEntry
        {
            Db = "willow1",
            EntryFile = "EnemyBalancer",
            ModuleName = "EnemyBalancer",
            DisplayName = "EnemyBalancer",
            Author = "CensusAuthor",
            Version = "1.0.85",
            DownloadUrl = "https://example.com/EnemyBalancer.zip",
        };
        willow1.SupportedGames.AddRange(new[] { "BL1", "BL1E", "BL2", "TPS" });

        var willow2 = new SdkCatalogEntry
        {
            Db = "willow2",
            EntryFile = "EnemyBalancer",
            ModuleName = "EnemyBalancer",
            DisplayName = "EnemyBalancer",
            Author = "CensusAuthor",
            Version = "1.0.85",
            DownloadUrl = "https://example.com/EnemyBalancer.zip",
            Description = "Balances enemies across all four games.",
        };
        willow2.SupportedGames.AddRange(new[] { "BL1", "BL1E", "BL2", "TPS" });

        var distinct = new SdkCatalogEntry
        {
            Db = "willow2",
            EntryFile = "EnemyBalancer",
            ModuleName = "EnemyBalancer",
            DisplayName = "EnemyBalancer",
            Author = "SomeoneElse",
            Version = "2.0",
            DownloadUrl = "https://example.com/SomeoneElsesBalancer.zip",
        };

        var merged = SdkCatalog.MergeDuplicateEntries(
            new List<SdkCatalogEntry> { willow1, willow2, distinct });
        Check(
            merged.Count == 2,
            "[checklist #11] sdk dedupe: same mod in both databases merges to one row (got " + merged.Count + ")");
        var enemyBalancer = merged.Find(e => e.Author == "CensusAuthor");
        Check(
            enemyBalancer != null &&
            enemyBalancer.SupportsGame("BL1") == true &&
            enemyBalancer.SupportsGame("BL1E") == true &&
            enemyBalancer.SupportsGame("BL2") == true &&
            enemyBalancer.SupportsGame("TPS") == true,
            "[checklist #11] sdk dedupe: merged row supports every game from both listings");
        Check(
            enemyBalancer != null &&
            enemyBalancer.Description.Contains("Balances enemies") == true,
            "[checklist #11] sdk dedupe: merged row keeps the richer description");

        // Empty supported_games means "my whole database":
        // merging two empties must still cover all games.
        var emptyA = new SdkCatalogEntry
        {
            Db = "willow1",
            EntryFile = "CrossMod",
            ModuleName = "CrossMod",
            DisplayName = "CrossMod",
        };
        var emptyB = new SdkCatalogEntry
        {
            Db = "willow2",
            EntryFile = "CrossMod",
            ModuleName = "CrossMod",
            DisplayName = "CrossMod",
        };
        var mergedEmpty = SdkCatalog.MergeDuplicateEntries(
            new List<SdkCatalogEntry> { emptyA, emptyB });
        Check(
            mergedEmpty.Count == 1 &&
            mergedEmpty[0].SupportsGame("BL1") == true &&
            mergedEmpty[0].SupportsGame("TPS") == true,
            "[checklist #11] sdk dedupe: empty game lists expand per database before merging");

        // Newer version wins the merge.
        var oldEntry = new SdkCatalogEntry
        {
            Db = "willow1",
            EntryFile = "Versioned",
            ModuleName = "Versioned",
            DisplayName = "Versioned",
            Version = "1.0",
            DownloadUrl = "https://example.com/v1.zip",
        };
        var newEntry = new SdkCatalogEntry
        {
            Db = "willow2",
            EntryFile = "Versioned",
            ModuleName = "Versioned",
            DisplayName = "Versioned",
            Version = "1.1",
            DownloadUrl = "https://example.com/v11.zip",
        };
        var mergedVersion = SdkCatalog.MergeDuplicateEntries(
            new List<SdkCatalogEntry> { oldEntry, newEntry });
        Check(
            mergedVersion.Count == 1 &&
            mergedVersion[0].Version == "1.1" &&
            mergedVersion[0].DownloadUrl.Contains("v11") == true,
            "[checklist #11] sdk dedupe: newer version and its download win the merge");
    }

    // ---- Checklist #12: install layout census ----
    // Layouts the installer handles today are pinned; the
    // nested-root layout behind Terry's Dedicated Drops
    // failure is pending the fix11 census stream.
    private static void RunPhase0LayoutCensusTests()
    {
        var root = SdkCatalogFixtureRoot();

        var sdkmodEntry = new SdkCatalogEntry
        {
            Db = "willow1",
            EntryFile = "CensusSdkmod",
            ModuleName = "CensusSdkmod",
            DisplayName = "Census Sdkmod",
            Version = "1.0",
            DownloadUrl = "https://example.com/CensusSdkmod.sdkmod",
        };
        var sdkmodZip = SdkCatalogZip(
            "CensusSdkmod/__init__.py", "# census\n",
            "CensusSdkmod/pyproject.toml",
            "[project]\nname = \"CensusSdkmod\"\nversion = \"1.0\"\n\n[tool.sdkmod]\nname = \"Census Sdkmod\"\n");
        string error;
        var line = SdkCatalogInstall.InstallModFromBytes(root, sdkmodEntry, sdkmodZip, out error);
        Check(
            line != null && File.Exists(Path.Combine(root, "sdk_mods", "CensusSdkmod.sdkmod")) == true,
            "[checklist #12] layout census: .sdkmod zip installs as a drop-in file");

        var nestedEntry = new SdkCatalogEntry
        {
            Db = "willow1",
            EntryFile = "DedicatedDrops",
            ModuleName = "DedicatedDrops",
            DisplayName = "Dedicated Drops",
            Version = "1.2.0",
            DownloadUrl = "https://example.com/DedicatedDrops.zip",
        };
        var dropsSdkmod = SdkCatalogZip(
            "DedicatedDrops/__init__.py", "# drops\n",
            "DedicatedDrops/pyproject.toml",
            "[project]\nname = \"DedicatedDrops\"\nversion = \"1.2.0\"\n\n[tool.sdkmod]\nname = \"Dedicated Drops\"\n");
        var nestedZip = Bl1SdkMods.BuildStoredZip(new List<Bl1SdkMods.ZipEntryData>
        {
            new Bl1SdkMods.ZipEntryData { Name = "DedicatedDropsSDK/Borderlands/sdk_mods/DedicatedDrops.sdkmod", Data = dropsSdkmod },
            new Bl1SdkMods.ZipEntryData { Name = "DedicatedDropsSDK/Borderlands/WillowGame/CookedPC/DLC/DedicatedDropsSDK/chances.txt", Data = System.Text.Encoding.UTF8.GetBytes("50") },
        });
        line = SdkCatalogInstall.InstallModFromBytes(root, nestedEntry, nestedZip, out error);
        Check(
            line != null &&
            File.Exists(Path.Combine(root, "sdk_mods", "DedicatedDrops.sdkmod")) == true &&
            File.Exists(Path.Combine(root, "WillowGame", "CookedPC", "DLC", "DedicatedDropsSDK", "chances.txt")) == true,
            "[checklist #12] layout census: nested-root zip (Dedicated Drops shape) installs sdkmod + DLC files");
    }

    // ---- Engine synthetic subset (Gate 1, CI-safe) ----
    // The corpus run stays local (84 real saves); CI runs
    // these codec + synthetic-save checks through the same
    // entry point. Corpus mode: run the Gate1 harness
    // project directly (see README in this folder).
    private static void RunPhase0EngineSyntheticTests()
    {
        var sizes = new[] { 0, 1, 17, 1000, 65536 };
        var lzoOk = true;
        var huffmanOk = true;
        var zlibOk = true;
        var random = new Random(1234);
        foreach (var size in sizes)
        {
            var data = new byte[size];
            random.NextBytes(data);
            if (size > 0)
            {
                var compressed = Lzo1x.Compress(data, 0, data.Length);
                var roundTrip = Lzo1x.Decompress(compressed, 0, compressed.Length, data.Length);
                lzoOk &= roundTrip.SequenceEqual(data);

                var encoded = HuffmanCodec.Encode(data);
                var decoded = HuffmanCodec.Decode(encoded, data.Length);
                huffmanOk &= decoded.SequenceEqual(data);

                var zipped = ZlibCodec.Compress(data, 0, data.Length);
                var unzipped = ZlibCodec.Decompress(zipped, 0, zipped.Length, data.Length);
                zlibOk &= unzipped.SequenceEqual(data);
            }
        }

        Check(lzoOk == true, "[engine] synthetic: LZO round-trips generated buffers");
        Check(huffmanOk == true, "[engine] synthetic: Huffman round-trips generated buffers");
        Check(zlibOk == true, "[engine] synthetic: Zlib round-trips generated buffers");
        Check(
            Crc32.Hash(System.Text.Encoding.ASCII.GetBytes("123456789")) == 0xCBF43926u,
            "[engine] synthetic: CRC32 matches the standard check value");

        // TJ bit IO (Gearbox replacement): LSB-first packed
        // fields round-trip, unwritten bits stay 0xFF padding.
        var bitWriter = new TjBitWriter();
        bitWriter.WriteInt32(7, 7);
        bitWriter.WriteBoolean(true);
        bitWriter.WriteInt32(-12345678, 32);
        bitWriter.WriteUInt16(0xFFFF, 16);
        bitWriter.WriteUInt32(0xABCDEu, 20);
        var bitBytes = bitWriter.GetBuffer();
        var bitReader = new TjBitReader(bitBytes);
        Check(
            bitReader.ReadInt32(7) == 7 &&
            bitReader.ReadBoolean() == true &&
            bitReader.ReadInt32(32) == -12345678 &&
            bitReader.ReadUInt16(16) == 0xFFFF &&
            bitReader.ReadUInt32(20) == 0xABCDEu &&
            bitBytes.Length == 10 &&
            bitBytes[9] == 0xFA,
            "[engine] synthetic: TJ bit reader/writer round-trip packed fields");

        // Engine cutover stream 5 phase 1: TJ's container is
        // authoritative for BL2/TPS saves and profile.bin through
        // SaveFile.Wrap/Unwrap. LZO and zlib, single-stream and
        // multi-block, round-trip byte-identical payloads; the
        // block table stores each block's real uncompressed size
        // (the editor's strict written-file rule); a bad SHA-1 is
        // refused with the editor's corruption exception unless
        // the caller explicitly ignores it.
        var containerOk = true;
        var blockTableOk = true;
        foreach (var scheme in new[] { CompressionScheme.LZO, CompressionScheme.Zlib })
        {
            foreach (var size in new[] { 1, 1000, WillowTwoContainer.BlockSize, WillowTwoContainer.BlockSize + 12345 })
            {
                var payload = new byte[size];
                for (int i = 0; i < size; i++)
                {
                    payload[i] = (byte)((i * 31 + (i >> 8)) & 0xFF);
                }

                byte[] wrapped;
                using (var ms = new MemoryStream())
                {
                    SaveFile.Wrap(ms, payload, scheme);
                    wrapped = ms.ToArray();
                }

                byte[] unwrapped;
                using (var ms = new MemoryStream(wrapped))
                {
                    unwrapped = SaveFile.Unwrap(
                        ms, scheme, SaveFile.DeserializeSettings.None);
                }

                containerOk &= unwrapped.SequenceEqual(payload);
                SaveFile.VerifyOuterWrapper(wrapped);
                if (size > WillowTwoContainer.BlockSize)
                {
                    // [SHA-1 20][total 4][block count 4]
                    // [block0 compressed 4][block0 uncompressed 4]
                    // [block1 compressed 4][block1 uncompressed 4]
                    var lastStored = (wrapped[40] << 24) | (wrapped[41] << 16) |
                                     (wrapped[42] << 8) | wrapped[43];
                    blockTableOk &= lastStored == 12345;
                }
            }
        }

        Check(containerOk == true,
            "[engine] cutover: TJ container round-trips LZO and zlib payloads through SaveFile.Wrap/Unwrap, single and multi-block");
        Check(blockTableOk == true,
            "[engine] cutover: TJ container block table stores the real final-block size");

        var corrupt = new byte[64];
        var corruptThrew = false;
        try
        {
            using (var ms = new MemoryStream(corrupt))
            {
                SaveFile.Unwrap(ms, CompressionScheme.LZO, SaveFile.DeserializeSettings.None);
            }
        }
        catch (TJ.Borderlands.SaveFormats.SaveCorruptionException)
        {
            corruptThrew = true;
        }

        Check(corruptThrew == true,
            "[engine] cutover: bad SHA-1 still throws the editor corruption exception");

        Check(
            SaveDetector.Detect(new byte[] { 1, 2, 3, 4, 5 }) == SaveKind.Unknown &&
            SaveDetector.Detect(new byte[0]) == SaveKind.Unknown,
            "[engine] synthetic: detector rejects garbage as Unknown");

        foreach (var revision in new[] { 35, 39 })
        {
            var game = new Bl1SaveGame
            {
                Revision = revision,
                PlayerClass = "gd_Roland.PlayerClass_Roland",
                Level = 5,
                Cash = 12345,
                BackpackSize = 39,
                EquipSlots = 2,
                CharacterName = "TJ Test",
                CurrentLocation = "Fyrestone",
                LastPlayedDate = "2026-12-06",
            };
            game.AmmoPools.Add(new TJ.Borderlands.SaveFormats.WillowOne.Bl1AmmoPool
            {
                Resource = "d_resources.AmmoResources.Ammo_Repeater_Pistol",
                Pool = "d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool",
                Remaining = 200.0f,
                SduLevel = 6,
            });
            if (revision >= Bl1SaveGame.EnhancedRevision)
            {
                game.EnhancedUnknown2 = new byte[85];
                game.EnhancedTrailing = new byte[80];
            }

            byte[] bytes;
            using (var ms = new MemoryStream())
            {
                Bl1SaveFile.Serialize(ms, game);
                bytes = ms.ToArray();
            }

            Check(
                SaveDetector.Detect(bytes) == SaveKind.WillowOne,
                "[engine] synthetic: constructed BL1 rev " + revision + " save detects as WillowOne");

            var parsed = (WillowOneSaveFile)SaveDetector.ParseAny(bytes);
            var reserialized = SaveDetector.SerializeAny(parsed);
            Check(
                reserialized.SequenceEqual(bytes) == true,
                "[engine] synthetic: BL1 rev " + revision + " save round-trips byte-identical");
            Check(
                parsed.Game.Cash == 12345 && parsed.Game.Level == 5,
                "[engine] synthetic: BL1 rev " + revision + " fields survive the round-trip");
        }

        // SafeSaveWriter on synthetic bytes: backup + fault
        // abort, no corpus needed.
        var dir = Path.Combine(Path.GetTempPath(), "tj-phase0-safewriter");
        if (Directory.Exists(dir) == true)
        {
            Directory.Delete(dir, true);
        }

        Directory.CreateDirectory(dir);
        var target = Path.Combine(dir, "Save0001.sav");
        var original = new byte[] { 9, 8, 7, 6 };
        var edited = new byte[] { 1, 2, 3, 4, 5 };
        File.WriteAllBytes(target, original);
        SafeSaveWriter.WriteSave(target, edited, landed => { });
        Check(
            File.ReadAllBytes(target).SequenceEqual(edited) == true &&
            Directory.GetFiles(dir, "*.tjbak*").Length + Directory.GetFiles(dir, "*backup*").Length >= 1,
            "[engine] synthetic: SafeSaveWriter lands edited bytes with a backup");

        SafeSaveWriter.FaultHookForTests = tempPath =>
        {
            var bytes = File.ReadAllBytes(tempPath);
            bytes[0] ^= 0xFF;
            File.WriteAllBytes(tempPath, bytes);
        };
        var threw = false;
        try
        {
            SafeSaveWriter.WriteSave(target, original, landed => { });
        }
        catch
        {
            threw = true;
        }
        finally
        {
            SafeSaveWriter.FaultHookForTests = null;
        }

        Check(
            threw == true && File.ReadAllBytes(target).SequenceEqual(edited) == true,
            "[engine] synthetic: SafeSaveWriter fault injection aborts, original untouched");
        // Model gate: TjProtoSerializer wire semantics.
        var skill = new WillowTwoSave.SkillData
        {
            Skill = "GD_Skills.Test",
            Grade = 0,
            GradePoints = -1,
            EquippedSlotIndex = 2,
        };
        byte[] skillBytes;
        using (var memory = new MemoryStream())
        {
            TjProtoSerializer.Serialize(memory, skill);
            skillBytes = memory.ToArray();
        }

        var skillBack = TjProtoSerializer.Deserialize<WillowTwoSave.SkillData>(
            new MemoryStream(skillBytes));
        Check(
            skillBack.Skill == "GD_Skills.Test" && skillBack.Grade == 0 &&
            skillBack.GradePoints == -1 && skillBack.EquippedSlotIndex == 2,
            "[engine] TjProto: required defaults and negative ints round-trip");

        var guid = new WillowTwoSave.Guid
        {
            A = 0x11223344, B = 0, C = 0xFFFFFFFF, D = 7,
        };
        byte[] guidBytes;
        using (var memory = new MemoryStream())
        {
            TjProtoSerializer.Serialize(memory, guid);
            guidBytes = memory.ToArray();
        }

        Check(
            guidBytes.Length == 20 && guidBytes[0] == 0x0D &&
            guidBytes[1] == 0x44 && guidBytes[2] == 0x33,
            "[engine] TjProto: FixedSize writes fixed32 little-endian");

        var withUnknown = new List<byte>(skillBytes) { 0xF8, 0x06, 0x2A };
        var unknownBack = TjProtoSerializer.Deserialize<WillowTwoSave.SkillData>(
            new MemoryStream(withUnknown.ToArray()));
        Check(
            unknownBack.Skill == "GD_Skills.Test",
            "[engine] TjProto: unknown fields skip on read");

        // FileFormats shell gate: TJ stream value IO byte order.
        byte[] ioBytes;
        using (var memory = new MemoryStream())
        {
            memory.WriteValueU32(0x11223344, Endian.Big);
            memory.WriteValueU16(0x5566, Endian.Little);
            memory.WriteValueS32(-2, Endian.Big);
            memory.WriteString("WSG");
            ioBytes = memory.ToArray();
        }

        var ioBack = new MemoryStream(ioBytes);
        Check(
            ioBytes[0] == 0x11 && ioBytes[3] == 0x44 &&
            ioBytes[4] == 0x66 && ioBytes[5] == 0x55 &&
            ioBack.ReadValueU32(Endian.Big) == 0x11223344 &&
            ioBack.ReadValueU16(Endian.Little) == 0x5566 &&
            ioBack.ReadValueS32(Endian.Big) == -2 &&
            ioBack.ReadString(3) == "WSG" &&
            ((ushort)0x1234).Swap() == 0x3412 &&
            0x11223344u.Swap() == 0x44332211u,
            "[engine] TJ stream IO: endian values, string and swap round-trip");

    }
}
