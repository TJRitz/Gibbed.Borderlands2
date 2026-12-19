// Borderlands 4 UI-wiring tests (2026-12-19): the YAML
// text-splice editor, the serial codec, account-id path
// derivation, game registration / Mods exclusion, and the
// shell wiring, all on synthetic fixtures (a fake
// SteamID64, a fake Epic id, invented YAML and serials —
// never a real account). The donated-save corpus runs
// locally only when it is present: decrypted YAML is
// re-encrypted under the synthetic id and must round-trip
// byte-identically, every item serial must round-trip
// through the codec, and a splice edit must leave the
// rest of the payload untouched. CI prints SKIP for the
// corpus so the gap stays visible.

using System;
using System.IO;
using System.Linq;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveEdit.Games;
using TJ.Borderlands.SaveFormats;

internal static partial class Program
{
    private const string SyntheticSerial = "@UgoFqp2W6@h3yKHL8A(p)<vAS";

    private const string SyntheticCharacterYaml =
        "state: \n" +
        "  char_guid: 0123456789ABCDEF0123456789ABCDEF\n" +
        "  class: Char_DarkSiren\n" +
        "  char_name: Synthetic Hunter\n" +
        "  player_difficulty: Normal\n" +
        "  true_mode: false\n" +
        "  highest_unlocked_mayhem_level: 7\n" +
        "  experience: \n" +
        "  - type: Character\n" +
        "    level: 51\n" +
        "    points: 3800063\n" +
        "  - type: Specialization\n" +
        "    level: 77\n" +
        "    points: 15548753\n" +
        "  inventory: \n" +
        "    items: \n" +
        "      backpack: \n" +
        "        slot_0: \n" +
        "          serial: '" + SyntheticSerial + "'\n" +
        "          flags: 1\n" +
        "    equipped_inventory: \n" +
        "      equipped: \n" +
        "        slot_5: \n" +
        "        - serial: '" + SyntheticSerial + "'\n" +
        "          flags: 1\n" +
        "    active_slot: 1\n" +
        "  currencies: \n" +
        "    cash: 30182233\n" +
        "    eridium: 44172\n" +
        "  ammo: \n" +
        "    pistol: 647\n" +
        "  checkpoint_name: World_P.FT_Synthetic\n" +
        "  world_region_name: KairosGeneric\n" +
        "  lostloot: \n" +
        "    items: \n" +
        "    - serial: '" + SyntheticSerial + "'\n" +
        "      in_machine: true\n" +
        "globals: \n" +
        "  vault_hunter_level: 5\n" +
        "missions: \n" +
        "save_game_header: \n" +
        "  guid: FEDCBA9876543210FEDCBA9876543210\n" +
        "  original_platform: STEAM\n" +
        "pips: \n";

    private const string SyntheticBl4ProfileYaml =
        "inputprefs: \n" +
        "ui: \n" +
        "domains: \n" +
        "  local: \n" +
        "    shared: \n" +
        "      currencies: \n" +
        "        vaultcard01_tokens: 413\n" +
        "        vaultcard02_tokens: 179\n" +
        "      experience: \n" +
        "      - type: VaultCard01_Experience\n" +
        "        level: 169\n" +
        "        points: 3996269\n" +
        "      - type: VaultCard02_Experience\n" +
        "        level: 239\n" +
        "        points: 8612825\n" +
        "      inventory: \n" +
        "        items: \n" +
        "          bank: \n" +
        "            slot_0: \n" +
        "              serial: '" + SyntheticSerial + "'\n" +
        "              state_flags: 513\n" +
        "save_game_header: \n" +
        "pips: \n";

    private static void RunBl4Tests()
    {
        RunBl4YamlTests();
        RunBl4SerialTests();
        RunBl4AccountTests();
        RunBl4PanelTests();
        RunBl4RegistrationTests();
        RunBl4WiringStaticTests();
        RunBl4CorpusTests();
    }

    private static void RunBl4YamlTests()
    {
        var yaml = SyntheticCharacterYaml;
        Check(Oak2Yaml.GetScalar(yaml, "state", "char_name") == "Synthetic Hunter",
            "BL4 YAML: character name reads from state");
        Check(Oak2Yaml.GetScalar(yaml, "state", "currencies", "cash") == "30182233",
            "BL4 YAML: cash reads from state.currencies");
        Check(Oak2Yaml.GetListEntryScalar(yaml, "Character", "level", "state", "experience") == "51" &&
              Oak2Yaml.GetListEntryScalar(yaml, "Specialization", "points", "state", "experience") == "15548753",
            "BL4 YAML: experience entries read by type");
        Check(Oak2Yaml.GetScalar(yaml, "state", "no_such_field") == null &&
              Oak2Yaml.HasPath(yaml, "state", "no_such_field") == false,
            "BL4 YAML: absent field reads as absent, never invented");

        // A splice changes one value token and nothing else.
        var edited = Oak2Yaml.SetScalar(yaml, "999", "state", "currencies", "cash");
        Check(edited != yaml &&
              Oak2Yaml.GetScalar(edited, "state", "currencies", "cash") == "999" &&
              edited.Replace("cash: 999", "cash: 30182233") == yaml,
            "BL4 YAML: cash splice touches only the cash line");
        Check(Oak2Yaml.SetScalar(yaml, "30182233", "state", "currencies", "cash") == yaml,
            "BL4 YAML: setting the stored value is a byte-identical no-op");
        Check(Oak2Yaml.SetScalar(yaml, "5", "state", "no_such_field") == yaml,
            "BL4 YAML: splicing an absent field invents nothing");

        var levelEdited = Oak2Yaml.SetListEntryScalar(
            yaml, "Character", "level", "52", "state", "experience");
        Check(Oak2Yaml.GetListEntryScalar(levelEdited, "Character", "level", "state", "experience") == "52" &&
              Oak2Yaml.GetListEntryScalar(levelEdited, "Specialization", "level", "state", "experience") == "77",
            "BL4 YAML: list-entry splice hits only the named entry");

        // Quoting and spacing survive a splice.
        var quoted = Oak2Yaml.SetScalar(yaml, "Renamed Hunter", "state", "char_name");
        Check(quoted.Contains("char_name: Renamed Hunter\n"),
            "BL4 YAML: name splice keeps the line shape");
        var serials = Oak2Yaml.EnumerateSerials(yaml);
        Check(serials.Count == 3 &&
              serials[0].Container == "Backpack" && serials[0].Slot == "slot_0" &&
              serials[1].Container == "Equipped" && serials[1].Slot == "slot_5" &&
              serials[2].Container == "Lost Loot",
            "BL4 YAML: serials enumerate with container and slot labels");
        var serialEdited = Oak2Yaml.SetSerial(yaml, 1, SyntheticSerial + "0");
        Check(serialEdited.Contains("serial: '" + SyntheticSerial + "0'") &&
              Oak2Yaml.EnumerateSerials(serialEdited)[0].Serial == SyntheticSerial,
            "BL4 YAML: serial splice keeps quoting and hits one slot");

        var profile = SyntheticBl4ProfileYaml;
        Check(Oak2Yaml.GetScalar(profile, "domains", "local", "shared", "currencies", "vaultcard01_tokens") == "413" &&
              Oak2Yaml.GetListEntryScalar(profile, "VaultCard02_Experience", "level", "domains", "local", "shared", "experience") == "239",
            "BL4 YAML: profile vault tokens and experience read");
        var bank = Oak2Yaml.EnumerateSerials(profile);
        Check(bank.Count == 1 && bank[0].Container == "Bank" && bank[0].Slot == "slot_0",
            "BL4 YAML: bank serial enumerates from the profile");
    }

    private static void RunBl4SerialTests()
    {
        string error;
        Check(Oak2Serial.TryValidate(SyntheticSerial, out error) == true,
            "BL4 serial: synthetic serial round-trips through the codec");
        Check(Oak2Serial.DecodeToText(SyntheticSerial) ==
              "1, 2| 50 {12} {34:5} {56:[7 9]} \"test\"|",
            "BL4 serial: decoded token text matches the stored tokens");
        var tokens = Oak2Serial.Decode(SyntheticSerial);
        Check(Oak2Serial.Encode(tokens) == SyntheticSerial,
            "BL4 serial: decode then encode is byte-identical");
        Check(Oak2Serial.TryValidate("", out error) == false && error != null,
            "BL4 serial: empty serial refused plainly");
        Check(Oak2Serial.TryValidate("@U!!!not a serial!!!", out error) == false,
            "BL4 serial: garbage serial refused, never written");
        Check(Oak2Serial.TryValidate(SyntheticSerial.Substring(0, 10), out error) == false,
            "BL4 serial: truncated serial refused by round-trip");
    }

    private static void RunBl4AccountTests()
    {
        Oak2Account account;
        var steamPath = @"C:\Users\Synthetic\Documents\My Games\Borderlands 4\Saved\SaveGames\" +
                        FakeSteamId + @"\Profiles\client\1.sav";
        Check(Oak2Account.TryFromPath(steamPath, out account) == true &&
              account.Kind == Oak2AccountKind.Steam,
            "BL4 account: Steam id derives from the SaveGames folder");
        var opened = account.Open(
            Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId).Serialize());
        Check(opened.IsCharacter == true && opened.YamlText == SyntheticCharacterYaml,
            "BL4 account: path-derived key opens the save it names");
        Check(account.ToString().Contains(FakeSteamId.ToString()) == false &&
              Oak2Account.MaskPath(steamPath).Contains(FakeSteamId.ToString()) == false &&
              Oak2Account.MaskPath(steamPath).Contains("<account>") == true,
            "BL4 account: id never appears in ToString or a masked path");

        var epicPath = @"C:\Users\Synthetic\Documents\My Games\Borderlands 4\Saved\SaveGames\" +
                       FakeEpicId + @"\Profiles\profile.sav";
        Check(Oak2Account.TryFromPath(epicPath, out account) == true &&
              account.Kind == Oak2AccountKind.Epic,
            "BL4 account: Epic id derives from the SaveGames folder");
        Check(account.Open(
                  Oak2SaveFile.CreateFromYamlEpic(SyntheticBl4ProfileYaml, FakeEpicId).Serialize())
                  .IsProfile == true,
            "BL4 account: Epic path-derived key opens the profile");

        Check(Oak2Account.TryFromPath(@"C:\Downloads\1.sav", out account) == false,
            "BL4 account: a copied save carries no folder id");
        Check(Oak2Account.TryParse(FakeSteamId.ToString(), out account) == true &&
              account.Kind == Oak2AccountKind.Steam &&
              Oak2Account.TryParse(FakeEpicId, out account) == true &&
              account.Kind == Oak2AccountKind.Epic &&
              Oak2Account.TryParse("not-an-id", out account) == false,
            "BL4 account: typed Steam and Epic ids parse, garbage does not");
    }


    private static void RunBl4PanelTests()
    {
        var save = Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId);
        var character = new TJ.Borderlands.SaveEdit.Bl4CharacterViewModel();
        var inventory = new TJ.Borderlands.SaveEdit.Bl4InventoryViewModel();
        var progress = new TJ.Borderlands.SaveEdit.Bl4ProgressViewModel();
        character.ImportData(save);
        inventory.ImportData(save);
        progress.ImportData(save);
        Check(character.CharacterName == "Synthetic Hunter" &&
              character.ClassText == "Dark Siren" &&
              character.Level == 51 && character.Cash == 30182233 &&
              character.AmmoPistol == 647,
            "BL4 panels: character panel imports name, class, level, cash, ammo");
        Check(character.CapWarningText.Contains("past the Level 50 cap"),
            "BL4 panels: level past the known cap warns, never blocks");
        Check(inventory.SerialRows.Count == 3 &&
              inventory.SerialRows[0].DecodedText.Contains("{12}"),
            "BL4 panels: inventory lists item serials decoded");
        Check(progress.Difficulty == "Normal" && progress.MayhemLevel == 7 &&
              progress.VaultHunterLevel == 5,
            "BL4 panels: progress imports difficulty and levels");

        // Untouched export is a byte-identical no-op (the
        // dirty guard's baseline depends on it).
        var untouched = Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId);
        character.ExportData(untouched);
        inventory.ExportData(untouched);
        progress.ExportData(untouched);
        Check(untouched.YamlText == SyntheticCharacterYaml && untouched.IsEdited == false,
            "BL4 panels: untouched export leaves the payload byte-identical");

        // Edited export splices only the changed fields.
        character.Cash = 999;
        character.CharacterName = "Renamed Hunter";
        progress.MayhemLevel = 9;
        var edited = Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId);
        character.ExportData(edited);
        progress.ExportData(edited);
        Check(Oak2Yaml.GetScalar(edited.YamlText, "state", "currencies", "cash") == "999" &&
              Oak2Yaml.GetScalar(edited.YamlText, "state", "char_name") == "Renamed Hunter" &&
              Oak2Yaml.GetScalar(edited.YamlText, "state", "highest_unlocked_mayhem_level") == "9" &&
              Oak2Yaml.GetScalar(edited.YamlText, "state", "currencies", "eridium") == "44172",
            "BL4 panels: edited export splices changed fields only");
        var reparsed = Oak2SaveFile.Deserialize(edited.Serialize(), FakeSteamId);
        Check(reparsed.YamlText == edited.YamlText,
            "BL4 panels: edited save re-encrypts and reparses verbatim");

        // A garbage serial edit is refused before writing.
        inventory.SerialRows[0].Serial = "@Ugarbage!!";
        bool refused = false;
        try
        {
            inventory.ExportData(
                Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId));
        }
        catch (InvalidOperationException)
        {
            refused = true;
        }
        Check(refused,
            "BL4 panels: a serial that does not round-trip is refused plainly");
    }

    private static void RunBl4RegistrationTests()
    {
        var kinds = GameModules.All.Select(m => m.Kind).ToList();
        Check(kinds.Count == 6 && kinds[kinds.Count - 1] == GameKind.Borderlands4,
            "BL4: module registers last in release-date order");
        var module = GameModules.For(GameKind.Borderlands4);
        Check(module.DisplayName == "Borderlands 4" &&
              module.CodePrefix == "BL4(" &&
              module.SaveFolderName == "Borderlands 4" &&
              module.SteamAppId == "1285190" &&
              module.HasGearStats == false,
            "BL4: module names the game, code prefix, folder and app id");
        Check(GameInfoSet.Load(GameKind.Borderlands4).PlayerClasses.Items.Count() == 0,
            "BL4: GameInfo load is the deliberate empty set");

        // Mods exclusion: byte-patch APIs refuse BL4 loudly
        // instead of falling through to the BL2 profile.
        bool refused = false;
        try
        {
            TJ.Borderlands.SaveEdit.GamePatcher.FindGameExe(GameKind.Borderlands4);
        }
        catch (InvalidOperationException)
        {
            refused = true;
        }
        Check(refused,
            "BL4: GamePatcher refuses Borderlands 4 instead of using BL2 patches");
    }

    private static void RunBl4WiringStaticTests()
    {
        var root = RepoPaths.SaveEditRoot;
        var shell = File.ReadAllText(root + "/ShellViewModel.cs");
        var shellView = File.ReadAllText(root + "/ShellView.xaml");
        var library = File.ReadAllText(root + "/Helpers/SaveLibrary.cs");
        var mods = File.ReadAllText(root + "/Tabs/ModsViewModel.cs");
        Check(shellView.Contains("<ComboBoxItem Content=\"Borderlands 4\" />"),
            "BL4 wiring: game picker lists Borderlands 4 last");
        Check(shell.Contains("Bl4CharacterSection") &&
              shell.Contains("TryOpenBl4Save") &&
              shell.Contains("WriteBl4SaveFlow") &&
              shell.Contains("ReloadBl4Save") &&
              shell.Contains("ConfirmDiscardProfileChanges") &&
              shell.Contains("_Bl4ProfileSection.Profile.ConfirmDiscardProfileChanges"),
            "BL4 wiring: shell opens, writes, reloads and guards the profile");
        Check(library.Contains("Bl4SaveDescriber") &&
              library.Contains("TryFromPath"),
            "BL4 wiring: Save Library describer derives the account from the folder");
        Check(mods.Contains("GameKind.Borderlands4") &&
              mods.Contains("IsOakModsGame"),
            "BL4 wiring: Mods section excludes Borderlands 4 with BL3/Wonderlands");
        foreach (var section in new[] { "Character", "Inventory", "Progress", "Profile" })
        {
            Check(File.Exists(root + "/Tabs/Bl4" + section + "View.xaml") &&
                  File.Exists(root + "/Tabs/Bl4" + section + "SectionView.xaml") &&
                  File.Exists(root + "/Tabs/Bl4" + section + "ViewModel.cs"),
                "BL4 wiring: " + section + " section, panel and view exist");
        }
    }

    private static void RunBl4CorpusTests()
    {
        var corpus = RepoPaths.LocalFixture("bl4-saves");
        var yamlFiles = Directory.Exists(corpus) == true
            ? Directory.GetFiles(corpus, "*.yaml", SearchOption.AllDirectories)
            : new string[0];
        if (yamlFiles.Length == 0)
        {
            Skip("BL4 donor corpus round-trips",
                "donated saves are local-only and absent here");
            return;
        }

        int characters = 0;
        int profiles = 0;
        int serials = 0;
        int serialFailures = 0;
        bool roundTrips = true;
        bool spliceClean = true;
        foreach (var file in yamlFiles)
        {
            var yaml = File.ReadAllText(file);
            var kind = Oak2SaveFile.DetectKind(yaml);
            if (kind == Oak2SaveKind.Unknown)
            {
                continue;
            }
            if (kind == Oak2SaveKind.Character) { characters++; } else { profiles++; }

            // Re-encrypt under the synthetic id: the edited
            // writer shape must reproduce itself byte for
            // byte and the YAML must survive verbatim.
            var created = Oak2SaveFile.CreateFromYaml(yaml, FakeSteamId);
            var bytes = created.Serialize();
            var reopened = Oak2SaveFile.Deserialize(bytes, FakeSteamId);
            if (reopened.YamlText != yaml ||
                BytesSame(reopened.Serialize(), bytes) == false ||
                reopened.Kind != kind)
            {
                roundTrips = false;
            }

            foreach (var slot in Oak2Yaml.EnumerateSerials(yaml))
            {
                if (slot.Container == "Activities")
                {
                    continue;
                }
                serials++;
                string error;
                if (Oak2Serial.TryValidate(slot.Serial, out error) == false)
                {
                    serialFailures++;
                }
            }

            // A no-op splice of a stored value must leave
            // the whole payload untouched.
            var cash = Oak2Yaml.GetScalar(yaml, "state", "currencies", "cash");
            if (cash != null &&
                Oak2Yaml.SetScalar(yaml, cash, "state", "currencies", "cash") != yaml)
            {
                spliceClean = false;
            }
        }

        Check(characters > 0 && profiles > 0,
            "BL4 corpus: donated characters and profiles are present (" +
            characters + " character(s), " + profiles + " profile(s))");
        Check(roundTrips,
            "BL4 corpus: every donated payload re-encrypts and round-trips verbatim");
        Check(serials > 0 && serialFailures == 0,
            "BL4 corpus: all " + serials + " item serials round-trip through the codec");
        Check(spliceClean,
            "BL4 corpus: no-op splices leave donated payloads byte-identical");
    }
}
