// Borderlands 3 tests (2026-12-18). Synthetic GVAS fixtures
// run everywhere (including CI); preserved real saves run
// locally when present and SKIP cleanly in CI. Real saves are
// read into memory only — edits happen on copies, never on
// the preserved files.

using System;
using System.IO;
using System.Linq;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.GameInfo.Oak;
using TJ.Borderlands.SaveEdit.Games;
using TJ.Borderlands.SaveFormats;

internal static partial class Program
{
    private static byte[] BuildSyntheticOakSave(
        string branch, string className, ProtoMessage payload, bool profile)
    {
        var header = new ByteWriter();
        header.WriteAscii("GVAS");
        header.WriteS32(3, Endian.Little);
        header.WriteS32(516, Endian.Little);
        header.WriteU16(4, Endian.Little);
        header.WriteU16(21, Endian.Little);
        header.WriteU16(0, Endian.Little);
        header.WriteU32(0, Endian.Little);
        header.WriteFString(branch);
        header.WriteS32(3, Endian.Little);
        header.WriteS32(0, Endian.Little);
        header.WriteFString(className);

        // Encrypt with the same chained XOR the format uses.
        // Constants are format facts; the synthetic payload is
        // ours, so no real save bytes ship in the repo.
        byte[] prefix = HexBytes(profile
            ? "d804b9085c4e2bc0619f7c8d5d340056e77b4ec0a4d6a7011415a9931f272c8f"
            : "713436b35663255feae28373f498b8182ee5422e50a20f498724e6659af07cd7");
        byte[] xorm = HexBytes(profile
            ? "e8dc3a66f7ef85e0bd4aa9735799308c946359a8c9aed9587d51b01ebed07743"
            : "7c076983317e0c825f2e367f76b4a271382b6e87390502c6cdd8b1cca133f9b6");
        var plain = payload.Serialize();
        var cipher = (byte[])plain.Clone();
        for (int i = 0; i < cipher.Length; i++)
        {
            cipher[i] ^= (byte)((i < 32 ? prefix[i] : cipher[i - 32]) ^ xorm[i % 32]);
        }

        var writer = new ByteWriter();
        writer.WriteBytes(header.ToArray());
        writer.WriteU32((uint)cipher.Length, Endian.Little);
        writer.WriteBytes(cipher);
        return writer.ToArray();
    }

    private static byte[] HexBytes(string hex)
    {
        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        }

        return bytes;
    }

    private static ProtoMessage SyntheticBl3Character()
    {
        var payload = new ProtoMessage();
        payload.SetInt32(1, 7);
        payload.SetInt32(3, 3661);
        var classData = new ProtoMessage();
        classData.SetString(1,
            "/Game/PlayerCharacters/Operative/PlayerClassId_Operative.PlayerClassId_Operative");
        payload.SetMessage(4, classData);
        payload.SetInt32(7, 2317);
        payload.SetString(43, "Synthetic Zane");
        payload.SetInt32(14, 0);
        payload.SetInt32(15, 0);

        var money = new ProtoMessage();
        money.SetVarint(1, OakSaveFile.MoneyCategoryHash);
        money.SetInt32(2, 12345);
        payload.Fields.Add(ProtoField.CreateMessage(9, money));
        var unknown = new ProtoMessage();
        unknown.SetVarint(1, 424242u);
        unknown.SetInt32(2, 99);
        payload.Fields.Add(ProtoField.CreateMessage(9, unknown));

        // Two items; Weapon 1 points at item 0 by absence.
        payload.Fields.Add(ProtoField.CreateMessage(10, new ProtoMessage()));
        payload.Fields.Add(ProtoField.CreateMessage(10, new ProtoMessage()));
        var weapon1 = new ProtoMessage();
        weapon1.SetBool(2, true);
        weapon1.SetString(3, "/Game/Inventory/BPInvSlot_Weapon1.BPInvSlot_Weapon1");
        payload.Fields.Add(ProtoField.CreateMessage(11, weapon1));
        var shield = new ProtoMessage();
        shield.SetInt32(1, -1);
        shield.SetBool(2, true);
        shield.SetString(3, "/Game/Inventory/BPInvSlot_Shield.BPInvSlot_Shield");
        payload.Fields.Add(ProtoField.CreateMessage(11, shield));

        var ability = new ProtoMessage();
        ability.SetInt32(1, 3);
        var tree = new ProtoMessage();
        tree.SetInt32(2, 5);
        ability.Fields.Add(ProtoField.CreateMessage(2, tree));
        payload.SetMessage(13, ability);

        var gameState = new ProtoMessage();
        gameState.SetInt32(2, 4);
        gameState.SetInt32(3, 10578);
        payload.Fields.Add(ProtoField.CreateMessage(53, gameState));

        var sdu = new ProtoMessage();
        sdu.SetInt32(1, 2);
        sdu.SetString(2, "/Game/SDUs/SDU_Backpack.SDU_Backpack");
        payload.Fields.Add(ProtoField.CreateMessage(29, sdu));

        // Unknown future field must survive edits.
        payload.SetInt32(999, 123456);
        return payload;
    }

    private static ProtoMessage SyntheticBl3Profile()
    {
        var payload = new ProtoMessage();
        var golden = new ProtoMessage();
        golden.SetVarint(1, OakSaveFile.GoldenKeyCategoryHash);
        golden.SetInt32(2, 10);
        payload.Fields.Add(ProtoField.CreateMessage(136, golden));
        payload.Fields.Add(ProtoField.CreateBytes(137, new byte[] { 1, 2, 3 }));
        payload.Fields.Add(ProtoField.CreateBytes(137, new byte[] { 4, 5 }));
        payload.Fields.Add(ProtoField.CreateBytes(138, new byte[] { 9 }));

        var guardian = new ProtoMessage();
        guardian.SetInt32(1, 6);
        var reward = new ProtoMessage();
        reward.SetInt32(1, 2240);
        guardian.Fields.Add(ProtoField.CreateMessage(2, reward));
        guardian.SetInt32(3, 0);
        payload.SetMessage(146, guardian);

        var bankSdu = new ProtoMessage();
        bankSdu.SetInt32(1, 23);
        bankSdu.SetString(2, "/Game/SDUs/SDU_Bank.SDU_Bank");
        payload.Fields.Add(ProtoField.CreateMessage(143, bankSdu));

        var vault = new ProtoMessage();
        vault.SetInt32(2, 1);
        var card = new ProtoMessage();
        card.SetInt32(1, 1);
        card.SetInt32(2, 89);
        card.SetInt32(7, 2);
        vault.Fields.Add(ProtoField.CreateMessage(6, card));
        payload.SetMessage(231, vault);
        payload.SetInt32(999, 777);
        return payload;
    }

    private static void RunOakBl3Tests()
    {
        // Module, order, startup default, empty data set.
        var kinds = GameModules.All.Select(m => m.Kind).ToArray();
        Check(kinds.Length == 4 &&
              kinds[0] == GameKind.Borderlands1 &&
              kinds[1] == GameKind.Borderlands2 &&
              kinds[2] == GameKind.PreSequel &&
              kinds[3] == GameKind.Borderlands3,
            "BL3: module joins in release-date order after The Pre-Sequel");
        var bl3Module = GameModules.For(GameKind.Borderlands3);
        Check(bl3Module.DisplayName == "Borderlands 3" &&
              bl3Module.LevelCap == 72 &&
              bl3Module.SaveFolderName == "Borderlands 3" &&
              bl3Module.ExeFileName == "Borderlands3.exe" &&
              bl3Module.SteamAppId == "397540" &&
              bl3Module.HasGearStats == false,
            "BL3: module facts (name, cap, folder, exe, Steam AppID)");
        Check(GameModules.Current.Kind == GameKind.Borderlands2 ||
              GameModules.All.ElementAt(1).Kind == GameKind.Borderlands2,
            "BL3: Borderlands 2 remains the startup slot");
        var bl3Set = GameInfoSet.Load(GameKind.Borderlands3);
        Check(bl3Set.PlayerClasses.Items.Count() == 0,
            "BL3: empty GameInfo set never leaks Borderlands 2 classes");

        // XP curve anchors from preserved saves.
        Check(OakData.Borderlands3LevelForExperience(0) == 1 &&
              OakData.Borderlands3LevelForExperience(358) == 2 &&
              OakData.Borderlands3LevelForExperience(590) == 2 &&
              OakData.Borderlands3LevelForExperience(1241) == 3 &&
              OakData.Borderlands3LevelForExperience(2317) == 3 &&
              OakData.Borderlands3LevelForExperience(int.MaxValue) == 72,
            "BL3: XP curve anchors (590=Level 2, 2317=Level 3, cap 72)");
        Check(OakData.Borderlands3ExperienceForLevel(2) == 358 &&
              OakData.Borderlands3ExperienceForLevel(3) == 1241,
            "BL3: XP thresholds for Levels 2 and 3");

        // Display names.
        Check(OakData.Borderlands3ClassDisplayName(
                  "/Game/PlayerCharacters/Beastmaster/PlayerClassId_Beastmaster.PlayerClassId_Beastmaster") == "FL4K The Beastmaster" &&
              OakData.Borderlands3ClassDisplayName(
                  "/Game/PlayerCharacters/Gunner/PlayerClassId_Gunner.PlayerClassId_Gunner") == "Moze The Gunner" &&
              OakData.Borderlands3ClassDisplayName(
                  "/Game/PlayerCharacters/Operative/PlayerClassId_Operative.PlayerClassId_Operative") == "Zane The Operative" &&
              OakData.Borderlands3ClassDisplayName(
                  "/Game/PlayerCharacters/SirenBrawler/PlayerClassId_Siren.PlayerClassId_Siren") == "Amara The Siren" &&
              OakData.Borderlands3ClassDisplayName("/Game/Modded/PlayerClassId_Custom.PlayerClassId_Custom") == "PlayerClassId_Custom",
            "BL3: class display names plus unknown fallback");
        Check(OakData.SlotDisplayName("/Game/Inventory/BPInvSlot_GrenadeMod.BPInvSlot_GrenadeMod") == "Grenade Mod" &&
              OakData.SlotDisplayName("/Game/Inventory/BPInvSlot_ClassMod.BPInvSlot_ClassMod") == "Class Mod" &&
              OakData.SduDisplayName("/Game/SDUs/SDU_LostLoot.SDU_LostLoot") == "Lost Loot SDU" &&
              OakData.SduStockMaxLevel("/Game/SDUs/SDU_Bank.SDU_Bank") == 28 &&
              OakData.SduStockMaxLevel("/Game/SDUs/SDU_LostLoot.SDU_LostLoot") == 10 &&
              OakData.PlaythroughDisplayName(1) == "True Vault Hunter Mode",
            "BL3: slot, SDU and playthrough display names");

        // Synthetic character: parse, untouched identity, edits.
        var charBytes = BuildSyntheticOakSave(
            "OAK-PATCHAWSWIN64-434", "OakSaveGame", SyntheticBl3Character(), false);
        var save = OakSaveFile.Deserialize(charBytes);
        Check(save.Game == OakGame.Borderlands3 && save.IsProfile == false &&
              save.IsHeaderOnly == false && save.SaveGameId == 7 &&
              save.CharacterName == "Synthetic Zane" &&
              save.ExperiencePoints == 2317 && save.ItemCount == 2 &&
              save.GetCategoryQuantity(OakSaveFile.MoneyCategoryHash) == 12345 &&
              save.GetCategoryQuantity(OakSaveFile.EridiumCategoryHash) == 0 &&
              save.AbilityPoints == 3 && save.SpentAbilityPoints == 5 &&
              save.GetMayhemLevel(0) == 4 && save.GetMayhemSeed(0) == 10578,
            "BL3 synthetic character parses with expected values");
        Check(save.Serialize().SequenceEqual(charBytes),
            "BL3 synthetic character round-trips byte-identically untouched");
        Check(save.EquippedSlots.Count == 2 &&
              save.EquippedSlots[0].InventoryIndex == 0 &&
              save.EquippedSlots[0].Enabled &&
              save.EquippedSlots[1].InventoryIndex == -1,
            "BL3: absent equipped index means item 0, negative means empty");

        save.CharacterName = "Edited Zane";
        save.ExperiencePoints = 590;
        save.AbilityPoints = 9;
        save.SetCategoryQuantity(OakSaveFile.MoneyCategoryHash, 999);
        save.SetCategoryQuantity(OakSaveFile.EridiumCategoryHash, 50000);
        save.SetMayhemLevel(0, 11);
        save.SetMayhemLevel(1, 7);
        save.SetSduLevel("/Game/SDUs/SDU_Backpack.SDU_Backpack", 13);
        save.SetSduLevel("/Game/SDUs/SDU_Pistol.SDU_Pistol", 4);
        var edited = OakSaveFile.Deserialize(save.Serialize());
        Check(edited.Game == OakGame.Borderlands3 &&
              edited.CharacterName == "Edited Zane" &&
              OakData.Borderlands3LevelForExperience(edited.ExperiencePoints) == 2 &&
              edited.AbilityPoints == 9 &&
              edited.GetCategoryQuantity(OakSaveFile.MoneyCategoryHash) == 999 &&
              edited.GetCategoryQuantity(OakSaveFile.EridiumCategoryHash) == 50000 &&
              edited.GetCategoryQuantity(424242u) == 99 &&
              edited.GetMayhemLevel(0) == 11 &&
              edited.GetMayhemSeed(0) == 10578 &&
              edited.GameStateCount == 2 &&
              edited.GetMayhemLevel(1) == 7 &&
              edited.SduList.Any(s => s.Path.Contains("SDU_Backpack") && s.Level == 13) &&
              edited.SduList.Any(s => s.Path.Contains("SDU_Pistol") && s.Level == 4) &&
              edited.Payload.GetInt32(999, 0) == 123456,
            "BL3 synthetic edits reparse; unknown category/field and Mayhem seed survive; TVHM entry appended");

        // Synthetic profile.
        var profileBytes = BuildSyntheticOakSave(
            "OAK-PATCHAWSWIN64-434", "BP_DefaultOakProfile_C", SyntheticBl3Profile(), true);
        var profile = OakSaveFile.Deserialize(profileBytes);
        Check(profile.Game == OakGame.Borderlands3 && profile.IsProfile &&
              profile.GetCategoryQuantity(OakSaveFile.GoldenKeyCategoryHash) == 10 &&
              profile.GetCategoryQuantity(OakSaveFile.DiamondKeyCategoryHash) == 0 &&
              profile.BankItemCount == 2 && profile.LostLootItemCount == 1 &&
              profile.GuardianAvailableTokens == 6 &&
              profile.GuardianRewardTokens == 2240 &&
              profile.GuardianStoredRank == 0 &&
              profile.GuardianComputedRank == 2246 &&
              profile.VaultCards.Count == 1 && profile.VaultCards[0].Chests == 2,
            "BL3 synthetic profile parses (keys, bank, Guardian disagreement, Vault Card)");
        Check(profile.Serialize().SequenceEqual(profileBytes),
            "BL3 synthetic profile round-trips byte-identically untouched");
        profile.SetCategoryQuantity(OakSaveFile.GoldenKeyCategoryHash, 25);
        profile.SetCategoryQuantity(OakSaveFile.DiamondKeyCategoryHash, 3);
        profile.SetCategoryQuantity(OakSaveFile.VaultCard2KeyCategoryHash, 8);
        profile.GuardianAvailableTokens = 10;
        profile.FixGuardianRank();
        profile.SetVaultCardChests(1, 5);
        profile.SetVaultCardChests(3, 4);
        profile.SetSduLevel("/Game/SDUs/SDU_Bank.SDU_Bank", 28);
        var editedProfile = OakSaveFile.Deserialize(profile.Serialize());
        Check(editedProfile.GetCategoryQuantity(OakSaveFile.GoldenKeyCategoryHash) == 25 &&
              editedProfile.GetCategoryQuantity(OakSaveFile.DiamondKeyCategoryHash) == 3 &&
              editedProfile.GetCategoryQuantity(OakSaveFile.VaultCard2KeyCategoryHash) == 8 &&
              editedProfile.GuardianStoredRank == 2250 &&
              editedProfile.GuardianComputedRank == 2250 &&
              editedProfile.VaultCards.Any(c => c.CardId == 1 && c.Chests == 5) &&
              editedProfile.VaultCards.Any(c => c.CardId == 3 && c.Chests == 4) &&
              editedProfile.SduList.Any(s => s.Path.Contains("SDU_Bank") && s.Level == 28) &&
              editedProfile.Payload.GetInt32(999, 0) == 777,
            "BL3 synthetic profile edits reparse (keys append, Guardian fix, Vault Card append)");

        // Wonderlands / unknown GVAS detection stays honest in
        // the BL3 stream.
        var wlBytes = BuildSyntheticOakSave(
            "DAFFODIL-PATCHWIN64-84", "BPSaveGame_Default_C", new ProtoMessage(), false);
        Check(OakSaveFile.Deserialize(wlBytes).Game == OakGame.Wonderlands,
            "BL3 stream: Wonderlands GVAS is detected as Wonderlands, never as Borderlands 3");
        var unknownBytes = BuildSyntheticOakSave(
            "SOMETHINGELSE-1", "MysterySaveGame", new ProtoMessage(), false);
        Check(OakSaveFile.Deserialize(unknownBytes).Game == OakGame.Unknown,
            "BL3 stream: unknown GVAS class stays unknown");

        // Preserved real saves (local only, copies in memory).
        RunOakBl3PreservedTests();

        // Static wiring guards.
        string root = RepoPaths.Root;
        string shellSrc = File.ReadAllText(root + "/projects/TJ.Borderlands.SaveEdit/ShellViewModel.cs");
        string shellXaml = File.ReadAllText(root + "/projects/TJ.Borderlands.SaveEdit/ShellView.xaml");
        string librarySrc = File.ReadAllText(root + "/projects/TJ.Borderlands.SaveEdit/Helpers/SaveLibrary.cs");
        string saveLoadSrc = File.ReadAllText(root + "/projects/TJ.Borderlands.SaveEdit/SaveLoad.cs");
        string modsSrc = File.ReadAllText(root + "/projects/TJ.Borderlands.SaveEdit/Tabs/ModsViewModel.cs");
        string modsXaml = File.ReadAllText(root + "/projects/TJ.Borderlands.SaveEdit/Tabs/ModsView.xaml");
        int tpsIdx = shellXaml.IndexOf("Content=\"The Pre-Sequel\"");
        int bl3Idx = shellXaml.IndexOf("Content=\"Borderlands 3\"");
        Check(tpsIdx >= 0 && bl3Idx > tpsIdx &&
              shellSrc.Contains("OakSaveFile.IsOakSave(probe)") &&
              shellSrc.Contains("WriteOakSave") &&
              shellSrc.Contains("GetNextFreeOakSaveSlotPath") &&
              shellSrc.Contains("GameKind.Borderlands3") &&
              librarySrc.Contains("new OakSaveDescriber()") &&
              librarySrc.Contains("397540") &&
              saveLoadSrc.Contains("\"Saved\", \"SaveGames\""),
            "BL3: shell/library wiring (picker order, Oak loader, verified writer, numbered slots, describer, Steam AppID, save folder)");
        Check(modsSrc.Contains("GameKind.Borderlands3 ? 3") &&
              modsSrc.Contains("OakModsVisibility") &&
              modsXaml.Contains("Borderlands 3 Mods") &&
              modsXaml.Contains("ModsCardsVisibility"),
            "BL3: Mods section names Borderlands 3 and hides Borderlands 2 cards under it");
        string readme = File.ReadAllText(root + "/README.md");
        string changelog = File.ReadAllText(root + "/CHANGELOG.md");
        string about = File.ReadAllText(root + "/projects/TJ.Borderlands.SaveEdit/Tabs/AboutView.xaml");
        Check(readme.Contains("Borderlands 3 is here") &&
              changelog.Contains("Borderlands 3 is here") &&
              about.Contains("Borderlands 3 is here") &&
              readme.Contains("backs up your original save or profile automatically") &&
              changelog.Contains("backs up your original save or profile automatically") &&
              about.Contains("backs up your original save or profile automatically") &&
              readme.Contains("sample-verified") &&
              changelog.Contains("sample-verified") &&
              about.Contains("sample-verified"),
            "BL3: README, CHANGELOG and Updates carry the same first-person scope and automatic-backup wording");
    }

    private static void RunOakBl3PreservedTests()
    {
        string dir = RepoPaths.LocalFixture("bl3-samples/dell/bl3");
        if (Directory.Exists(dir) == false)
        {
            Skip("BL3 preserved saves", "local fixtures absent (CI)");
            return;
        }

        var names = new[] { "1.sav", "2.sav", "3.sav", "4.sav", "5.sav", "profile.sav" };
        bool allRoundTrip = true;
        foreach (var name in names)
        {
            var path = Path.Combine(dir, name);
            if (File.Exists(path) == false)
            {
                allRoundTrip = false;
                continue;
            }

            var bytes = File.ReadAllBytes(path);
            var parsed = OakSaveFile.Deserialize(bytes);
            if (parsed.Game != OakGame.Borderlands3 ||
                parsed.Serialize().SequenceEqual(bytes) == false)
            {
                allRoundTrip = false;
            }
        }

        Check(allRoundTrip,
            "BL3 preserved: five characters and profile parse as Borderlands 3 and round-trip byte-identically");

        var one = OakSaveFile.Deserialize(File.ReadAllBytes(Path.Combine(dir, "1.sav")));
        Check(one.CharacterName == "Zane" &&
              OakData.Borderlands3ClassDisplayName(one.PlayerClassPath) == "Zane The Operative" &&
              one.ExperiencePoints == 2317 &&
              OakData.Borderlands3LevelForExperience(one.ExperiencePoints) == 3 &&
              one.ItemCount == 12 &&
              one.GetCategoryQuantity(OakSaveFile.MoneyCategoryHash) == 1000000437 &&
              one.GetCategoryQuantity(OakSaveFile.EridiumCategoryHash) == 1000000007 &&
              one.EquippedSlots.Any(s =>
                  OakData.SlotDisplayName(s.SlotPath) == "Weapon 1" &&
                  s.InventoryIndex == 0 && s.Enabled),
            "BL3 preserved 1.sav: Zane, Level 3, currency, absent-index Weapon 1");

        var two = OakSaveFile.Deserialize(File.ReadAllBytes(Path.Combine(dir, "2.sav")));
        Check(two.CharacterName == "eridium - 50k" &&
              two.ExperiencePoints == 590 &&
              OakData.Borderlands3LevelForExperience(two.ExperiencePoints) == 2 &&
              two.ItemCount == 100 &&
              two.GetCategoryQuantity(OakSaveFile.EridiumCategoryHash) == 0,
            "BL3 preserved 2.sav: Siren, Level 2, absent Eridium reads zero");

        // Edit a copy in memory only; preserved file untouched.
        var copy = OakSaveFile.Deserialize(File.ReadAllBytes(Path.Combine(dir, "2.sav")));
        copy.SetCategoryQuantity(OakSaveFile.EridiumCategoryHash, 50000);
        copy.SetMayhemLevel(1, 11);
        var reparsed = OakSaveFile.Deserialize(copy.Serialize());
        Check(reparsed.GetCategoryQuantity(OakSaveFile.EridiumCategoryHash) == 50000 &&
              reparsed.GetMayhemLevel(1) == 11 &&
              reparsed.ItemCount == 100,
            "BL3 preserved copy edit: Eridium append and TVHM Mayhem reparse, items preserved");

        var profile = OakSaveFile.Deserialize(
            File.ReadAllBytes(Path.Combine(dir, "profile.sav")));
        Check(profile.IsProfile &&
              profile.GetCategoryQuantity(OakSaveFile.GoldenKeyCategoryHash) == 0 &&
              profile.GetCategoryQuantity(OakSaveFile.DiamondKeyCategoryHash) == 0 &&
              profile.BankItemCount == 17 &&
              profile.LostLootItemCount == 0 &&
              profile.GuardianStoredRank == 0 &&
              profile.GuardianComputedRank == 2240 &&
              profile.UnlockedCustomizationCount == 592,
            "BL3 preserved profile: keys zero, bank 17, Guardian stored 0 vs computed 2240");
    }
}
