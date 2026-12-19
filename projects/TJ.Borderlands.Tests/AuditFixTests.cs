// Audit P0/P1 fix stream tests: profile dirty guard wiring,
// atomic settings persistence, plain-words failure messages,
// the Oak profile dialog filter / empty-state wording, and
// the Borderlands 4 (Oak2) container foundation. BL4 checks
// are synthetic only — a fake SteamID64 and a fake Epic id,
// never a real account — and prove the container shape the
// real-save reports established: AES-256-ECB, base key XOR
// account id, zlib level 6 YAML, 4-byte little-endian length
// trailer, PKCS7.

using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using TJ.Borderlands.SaveEdit;
using TJ.Borderlands.SaveFormats;

internal static partial class Program
{
    private const ulong FakeSteamId = 76561190000000000UL;
    private const string FakeEpicId = "0123456789abcdef0123456789abcdef";

    private const string FakeCharacterYaml =
        "state: \n" +
        "  char_name: Synthetic\n" +
        "  level: 12\n" +
        "save_game_header: \n" +
        "  save_game_id: 1\n" +
        "pips: \n";

    private const string FakeProfileYaml =
        "inputprefs: \n" +
        "ui: \n" +
        "onlineprefs: \n" +
        "domains: \n" +
        "  local: \n" +
        "save_game_header: \n" +
        "pips: \n";

    private static void RunAuditFixTests()
    {
        RunOak2ContainerTests();
        RunOak2KindTests();
        RunSettingsAtomicTests();
        RunFriendlyErrorTests();
        RunProfileGuardStaticTests();
    }

    private static bool BytesSame(byte[] left, byte[] right)
    {
        return left != null && right != null && left.SequenceEqual(right);
    }

    private static void RunOak2ContainerTests()
    {
        var created = Oak2SaveFile.CreateFromYaml(FakeCharacterYaml, FakeSteamId);
        var fileBytes = created.Serialize();
        Check(fileBytes.Length % 16 == 0 && fileBytes.Length > 0,
            "BL4: serialized save fits the AES block container");
        Check(created.IsEdited == false && created.IsCharacter == true,
            "BL4: synthetic character YAML reads as a character, unedited");

        var opened = Oak2SaveFile.Deserialize(fileBytes, FakeSteamId);
        Check(opened.YamlText == FakeCharacterYaml,
            "BL4: YAML round-trips verbatim through encrypt/decrypt");
        Check(BytesSame(opened.Serialize(), fileBytes),
            "BL4: untouched serialize is byte-identical to the opened file");
        Check(opened.IsEdited == false,
            "BL4: freshly opened save is not edited");

        // Edited YAML re-encrypts and reparses with the edit.
        opened.YamlText = FakeCharacterYaml.Replace("level: 12", "level: 13");
        Check(opened.IsEdited == true,
            "BL4: edited YAML marks the save edited");
        var editedBytes = opened.Serialize();
        Check(BytesSame(editedBytes, fileBytes) == false,
            "BL4: edited YAML re-encrypts to different bytes");
        var reopened = Oak2SaveFile.Deserialize(editedBytes, FakeSteamId);
        Check(reopened.YamlText.Contains("level: 13"),
            "BL4: edited YAML reparses with the new value");

        // Reverting the edit restores the original bytes.
        opened.YamlText = FakeCharacterYaml;
        Check(opened.IsEdited == false &&
              BytesSame(opened.Serialize(), fileBytes),
            "BL4: reverting the YAML restores byte-identical serialize");

        // After a write, the written bytes are the untouched state.
        opened.YamlText = FakeCharacterYaml.Replace("level: 12", "level: 20");
        var written = opened.Serialize();
        opened.MarkSaved(written);
        Check(opened.IsEdited == false &&
              BytesSame(opened.Serialize(), written),
            "BL4: MarkSaved makes the written bytes the untouched state");

        // Verbatim means verbatim: CRLF, trailing spaces and
        // non-ASCII survive untouched.
        var messyYaml = "state: \r\n  char_name: Caf\u00e9  \r\nsave_game_header: \r\n";
        var messy = Oak2SaveFile.CreateFromYaml(messyYaml, FakeSteamId);
        var messyOpened = Oak2SaveFile.Deserialize(messy.Serialize(), FakeSteamId);
        Check(messyOpened.YamlText == messyYaml,
            "BL4: CRLF, trailing spaces and unicode YAML survive verbatim");

        // Wrong account id fails plainly, with the store hint.
        string wrongIdMessage = null;
        try
        {
            Oak2SaveFile.Deserialize(fileBytes, FakeSteamId + 1);
        }
        catch (SaveCorruptionException ex)
        {
            wrongIdMessage = ex.Message;
        }
        Check(wrongIdMessage != null &&
              wrongIdMessage.Contains("could not be decrypted") &&
              wrongIdMessage.Contains("SteamID64"),
            "BL4: wrong SteamID64 fails plainly and names the fix");

        // Corrupt shapes fail plainly too.
        string corruptMessage = null;
        try
        {
            Oak2SaveFile.Deserialize(new byte[17], FakeSteamId);
        }
        catch (SaveCorruptionException ex)
        {
            corruptMessage = ex.Message;
        }
        Check(corruptMessage != null &&
              corruptMessage.Contains("not a Borderlands 4 save"),
            "BL4: non-container size fails plainly");

        var flipped = (byte[])fileBytes.Clone();
        flipped[0] ^= 0xFF;
        flipped[16] ^= 0xFF;
        bool flippedRejected = false;
        try
        {
            Oak2SaveFile.Deserialize(flipped, FakeSteamId);
        }
        catch (SaveCorruptionException)
        {
            flippedRejected = true;
        }
        Check(flippedRejected,
            "BL4: corrupted ciphertext is rejected, never half-parsed");

        // Epic key: round-trip, normalization, wrong id.
        var epicCreated = Oak2SaveFile.CreateFromYamlEpic(FakeProfileYaml, FakeEpicId);
        var epicBytes = epicCreated.Serialize();
        var epicOpened = Oak2SaveFile.DeserializeEpic(epicBytes, FakeEpicId);
        Check(epicOpened.YamlText == FakeProfileYaml && epicOpened.IsProfile == true,
            "BL4: Epic-keyed profile round-trips and reads as a profile");
        Check(BytesSame(
                Oak2SaveFile.DeriveEpicKey("01234567-89AB-CDEF-0123-456789ABCDEF"),
                Oak2SaveFile.DeriveEpicKey(FakeEpicId)) &&
              BytesSame(
                Oak2SaveFile.DeriveEpicKey("0x" + FakeEpicId),
                Oak2SaveFile.DeriveEpicKey(FakeEpicId)),
            "BL4: Epic id dashes, case and 0x prefix normalize to one key");
        bool epicWrongRejected = false;
        try
        {
            Oak2SaveFile.DeserializeEpic(
                epicBytes, "fedcba9876543210fedcba9876543210");
        }
        catch (SaveCorruptionException)
        {
            epicWrongRejected = true;
        }
        Check(epicWrongRejected,
            "BL4: wrong Epic id is rejected plainly");
        bool epicInvalidRejected = false;
        try
        {
            Oak2SaveFile.DeriveEpicKey("not-an-epic-id");
        }
        catch (ArgumentException)
        {
            epicInvalidRejected = true;
        }
        Check(epicInvalidRejected,
            "BL4: a non-hex32 Epic id is refused before any decrypt");

        // Decrypt tolerance: the 8-byte adler+length trailer
        // and the bare-zlib shape other tools write both open.
        var yamlBytes = new UTF8Encoding(false).GetBytes(FakeCharacterYaml);
        var compressed = ZlibCodec.Compress(yamlBytes, 0, yamlBytes.Length);

        var eightTrailer = new byte[compressed.Length + 8];
        Array.Copy(compressed, eightTrailer, compressed.Length);
        WriteU32Le(eightTrailer, compressed.Length, Adler32ForTest(yamlBytes));
        WriteU32Le(eightTrailer, compressed.Length + 4, (uint)yamlBytes.Length);
        var eightOpened = Oak2SaveFile.Deserialize(
            EncryptForTest(eightTrailer, Oak2SaveFile.DeriveSteamKey(FakeSteamId)),
            FakeSteamId);
        Check(eightOpened.YamlText == FakeCharacterYaml,
            "BL4: 8-byte adler+length trailer decrypts (tolerant reader)");

        var bareOpened = Oak2SaveFile.Deserialize(
            EncryptForTest(compressed, Oak2SaveFile.DeriveSteamKey(FakeSteamId)),
            FakeSteamId);
        Check(bareOpened.YamlText == FakeCharacterYaml,
            "BL4: bare zlib payload with no trailer decrypts (tolerant reader)");

        // But a trailer that lies about the length is refused:
        // tolerance must not become a wrong-key back door.
        var lyingTrailer = new byte[compressed.Length + 4];
        Array.Copy(compressed, lyingTrailer, compressed.Length);
        WriteU32Le(lyingTrailer, compressed.Length, (uint)yamlBytes.Length + 5);
        bool lyingRejected = false;
        try
        {
            Oak2SaveFile.Deserialize(
                EncryptForTest(lyingTrailer, Oak2SaveFile.DeriveSteamKey(FakeSteamId)),
                FakeSteamId);
        }
        catch (SaveCorruptionException)
        {
            lyingRejected = true;
        }
        Check(lyingRejected,
            "BL4: a length trailer that disagrees with the YAML is rejected");
    }

    private static void RunOak2KindTests()
    {
        Check(Oak2SaveFile.DetectKind(FakeCharacterYaml) == Oak2SaveKind.Character,
            "BL4 kind: state block reads as character");
        Check(Oak2SaveFile.DetectKind(FakeProfileYaml) == Oak2SaveKind.Profile,
            "BL4 kind: domains/preference blocks read as profile");
        Check(Oak2SaveFile.DetectKind("save_game_header: \npips: \n") ==
              Oak2SaveKind.Unknown,
            "BL4 kind: shared header keys alone decide nothing");
        Check(Oak2SaveFile.DetectKind("") == Oak2SaveKind.Unknown &&
              Oak2SaveFile.DetectKind(null) == Oak2SaveKind.Unknown,
            "BL4 kind: empty YAML is unknown, not a guess");
        Check(Oak2SaveFile.IsCharacterYaml(FakeCharacterYaml) &&
              Oak2SaveFile.IsProfileYaml(FakeProfileYaml) &&
              Oak2SaveFile.IsProfileYaml(FakeCharacterYaml) == false,
            "BL4 kind: profile/character helpers agree with DetectKind");
        // Indented state under another key is not a character.
        Check(Oak2SaveFile.DetectKind("domains: \n  state: 1\n") ==
              Oak2SaveKind.Profile,
            "BL4 kind: only top-level keys count");
    }

    private static void RunSettingsAtomicTests()
    {
        var dir = Path.Combine(
            Path.GetTempPath(), "tj-audit-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "SaveEdit.settings.json");
            TjAsyncIO.WriteAllTextAtomicWithBackup(
                path, "{\"theme\":\"one\"}", new UTF8Encoding(false));
            Check(File.ReadAllText(path) == "{\"theme\":\"one\"}" &&
                  File.Exists(path + ".bak") == false,
                "settings: first atomic write lands, no backup needed yet");

            TjAsyncIO.WriteAllTextAtomicWithBackup(
                path, "{\"theme\":\"two\"}", new UTF8Encoding(false));
            Check(File.ReadAllText(path) == "{\"theme\":\"two\"}" &&
                  File.ReadAllText(path + ".bak") == "{\"theme\":\"one\"}",
                "settings: atomic replace keeps the previous copy as .bak");
            Check(Directory.GetFiles(dir, "*.tjtmp-*").Length == 0,
                "settings: no temp litter after atomic writes");

            File.WriteAllText(path, "not json at all");
            var preserved = TjAsyncIO.PreserveCorruptCopy(path);
            Check(File.Exists(preserved) &&
                  File.ReadAllText(preserved) == "not json at all" &&
                  preserved.Contains(".corrupt-"),
                "settings: corrupt copy is preserved beside the original");
            var preservedAgain = TjAsyncIO.PreserveCorruptCopy(path);
            Check(preservedAgain != preserved && File.Exists(preservedAgain),
                "settings: a second corrupt copy never overwrites the first");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    private static void RunFriendlyErrorTests()
    {
        var message = FriendlyError.Message(
            "open that save",
            new InvalidOperationException("the save header is truncated"));
        Check(message.Contains("I could not open that save.") &&
              message.Contains("the save header is truncated.") &&
              message.Contains("Error Log"),
            "friendly error: names the action, the real reason, and the log");
        Check(message.Contains("   at ") == false &&
              message.Contains("StackTrace") == false,
            "friendly error: no stack trace in the message box text");

        var wrapped = FriendlyError.Reason(
            new System.Reflection.TargetInvocationException(
                new InvalidDataException("bad block table")));
        Check(wrapped == "bad block table.",
            "friendly error: reflection shells unwrap to the real reason");

        string loggedWhat = null;
        Exception loggedEx = null;
        var boom = new IOException("disk full");
        var logged = FriendlyError.LoggedMessage(
            "save your profile", boom,
            (what, ex) => { loggedWhat = what; loggedEx = ex; });
        Check(logged.Contains("disk full") &&
              loggedWhat == "Could not save your profile." &&
              object.ReferenceEquals(loggedEx, boom),
            "friendly error: full exception is logged, plain reason is shown");
    }

    // The guard wiring itself is WPF-bound, so the harness
    // pins it statically the same way the dialog checks do:
    // every route that can throw profile edits away must run
    // the prompt, and no open/save/profile path may show a
    // raw stack trace again.
    private static void RunProfileGuardStaticTests()
    {
        var shell = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/ShellViewModel.cs");
        var oakProfile = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/Tabs/OakProfileViewModel.cs");
        var bl1Profile = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/Tabs/Bl1ProfileViewModel.cs");
        var settings = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/Tabs/SettingsViewModel.cs");
        var shellView = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/ShellView.xaml");

        Check(shell.Contains("ConfirmDiscardProfileChanges(action)") &&
              shell.Contains("ConfirmDiscardWillowTwoProfile"),
            "profile guard: shell close/open guard covers every open profile");
        Check(shell.Contains("ConfirmDiscardChanges(\"switching games\")"),
            "profile guard: game switch runs the guard even with only a profile open");
        Check(shell.Contains("ConfirmDiscardWillowTwoProfile(\"opening another profile\")"),
            "profile guard: opening another profile.bin prompts first");
        Check(shell.Contains("SerializeProfileBytesForHash") &&
              shell.Contains("ProfileData.Deserialize(snapshot)"),
            "profile guard: profile.bin hashing snapshots and restores, never mutates");
        Check(shell.Contains("CaptureProfileBaseline();") &&
              shell.Contains("_ProfileSnapshotPayload"),
            "profile guard: baseline and discard snapshot captured on profile open");

        Check(oakProfile.Contains("ConfirmDiscardProfileChanges(\"opening another profile\")") &&
              oakProfile.Contains("CaptureProfileBaseline();") &&
              oakProfile.Contains("SerializeWithEdits"),
            "profile guard: Oak profile prompts on open-another, hashes a clone");
        Check(oakProfile.Contains(
                "Filter = \"Save Files (*.sav)|*.sav|Oak Profile (profile.sav)|profile.sav|"),
            "Oak profile dialog: *.sav is the default filter, profile.sav still listed");
        Check(bl1Profile.Contains("ConfirmDiscardProfileChanges(\"opening another profile\")") &&
              bl1Profile.Contains("IsProfileDirty"),
            "profile guard: Borderlands 1 profile prompts on open-another");

        var general = File.ReadAllText(
            RepoPaths.SaveEditRoot + "/Tabs/GeneralViewModel.cs");
        Check(shell.Contains("An exception was thrown") == false &&
              oakProfile.Contains("An exception was thrown") == false &&
              bl1Profile.Contains("An exception was thrown") == false &&
              general.Contains("An exception was thrown") == false,
            "friendly errors: no raw stack-trace box on open/save/profile paths");
        Check(shell.Contains("FriendlyLogged(\"open that save\"") &&
              shell.Contains("FriendlyLogged(\"save your profile\"") &&
              oakProfile.Contains("FriendlyError.LoggedMessage"),
            "friendly errors: open/save/profile failures log details, show plain words");

        Check(settings.Contains("WriteAllTextAtomicWithBackup") &&
              settings.Contains("PreserveCorruptSettings") &&
              settings.Contains("Settings could not be saved"),
            "settings: atomic write with backup, corrupt copy kept, failures logged");
        Check(shell.Contains("ProfileEmptyStateText") &&
              shell.Contains("profile.sav. Open it to get started.") &&
              shellView.Contains("ProfileEmptyStateText") &&
              shellView.Contains("This section edits profile.bin") == false,
            "empty profile state: wording follows the game, never profile.bin for BL3/WL");
    }

    private static void WriteU32Le(byte[] data, int offset, uint value)
    {
        data[offset] = (byte)(value & 0xFF);
        data[offset + 1] = (byte)((value >> 8) & 0xFF);
        data[offset + 2] = (byte)((value >> 16) & 0xFF);
        data[offset + 3] = (byte)((value >> 24) & 0xFF);
    }

    private static uint Adler32ForTest(byte[] data)
    {
        const uint mod = 65521;
        uint a = 1;
        uint b = 0;
        foreach (var value in data)
        {
            a = (a + value) % mod;
            b = (b + a) % mod;
        }
        return (b << 16) | a;
    }

    private static byte[] EncryptForTest(byte[] payload, byte[] key)
    {
        using (var aes = Aes.Create())
        {
            aes.Key = key;
            aes.Mode = CipherMode.ECB;
            aes.Padding = PaddingMode.PKCS7;
            using (var encryptor = aes.CreateEncryptor())
            {
                return encryptor.TransformFinalBlock(payload, 0, payload.Length);
            }
        }
    }
}
