/* Gate-1 harness for TJ.Borderlands.SaveFormats.
 *
 * Round-trips every unique corpus save (parse -> serialize ->
 * byte-identity), reports per-kind pass counts, full re-encode
 * identity as a separate honest metric, edited-field tests per
 * game, and SafeSaveWriter failure-mode tests on copies.
 * Exit code 0 only when Gate 1 is 100% and every auxiliary
 * test passes.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TJ.Borderlands.SaveFormats;
using TJ.Borderlands.SaveFormats.WillowOne;

namespace TJ.Borderlands.SaveFormats.Gate1Harness
{
    internal static class Program
    {
        private static int _Failures;
        private static int _Checks;

        private static void Check(bool condition, string label)
        {
            _Checks++;
            if (condition == false)
            {
                _Failures++;
                Console.WriteLine("FAIL: " + label);
            }
        }

        private static int FirstDifference(byte[] a, byte[] b)
        {
            int n = Math.Min(a.Length, b.Length);
            for (int i = 0; i < n; i++)
            {
                if (a[i] != b[i])
                {
                    return i;
                }
            }
            return a.Length == b.Length ? -1 : n;
        }

        private static bool Equal(byte[] a, byte[] b)
        {
            return ByteArrayExtensions.BytesEqual(a, b);
        }

        private static List<string> ReadManifest(string manifestPath)
        {
            var paths = new List<string>();
            foreach (var line in File.ReadAllLines(manifestPath))
            {
                if (line.StartsWith("| ") == false)
                {
                    continue;
                }
                var cells = line.Split('|');
                if (cells.Length < 3)
                {
                    continue;
                }
                var path = cells[1].Trim();
                if (path.EndsWith(".sav", StringComparison.OrdinalIgnoreCase) == true)
                {
                    paths.Add(path);
                }
            }
            return paths;
        }

        private static byte[] PseudoRandom(int length, int seed)
        {
            var data = new byte[length];
            uint state = (uint)seed;
            for (int i = 0; i < length; i++)
            {
                state = state * 1664525u + 1013904223u;
                data[i] = (byte)(state >> 24);
            }
            return data;
        }

        private static void LzoTests()
        {
            int[] sizes = new int[] { 0, 1, 2, 3, 4, 5, 17, 100, 1000, 65536, 300000 };
            foreach (var size in sizes)
            {
                var data = PseudoRandom(size, 12345 + size);
                var compressed = Lzo1x.Compress(data, 0, data.Length);
                var roundTrip = Lzo1x.Decompress(compressed, 0, compressed.Length, data.Length);
                Check(Equal(roundTrip, data), "LZO round trip size " + size);
                // Compressible data: repeated pattern.
                var pattern = new byte[size];
                for (int i = 0; i < size; i++)
                {
                    pattern[i] = (byte)(i % 251);
                }
                var pc = Lzo1x.Compress(pattern, 0, pattern.Length);
                var pr = Lzo1x.Decompress(pc, 0, pc.Length, pattern.Length);
                Check(Equal(pr, pattern), "LZO pattern round trip size " + size);
                // Single-symbol data.
                var single = new byte[size];
                for (int i = 0; i < size; i++)
                {
                    single[i] = 0xAB;
                }
                var sc = Lzo1x.Compress(single, 0, single.Length);
                var sr = Lzo1x.Decompress(sc, 0, sc.Length, single.Length);
                Check(Equal(sr, single), "LZO single-symbol round trip size " + size);
            }
            Console.WriteLine("LZO self-tests done");
        }

        private static void HuffmanTests()
        {
            int[] sizes = new int[] { 1, 2, 100, 5000, 90000 };
            foreach (var size in sizes)
            {
                var data = PseudoRandom(size, 777 + size);
                var encoded = HuffmanCodec.Encode(data);
                var decoded = HuffmanCodec.Decode(encoded, data.Length);
                Check(Equal(decoded, data), "Huffman round trip size " + size);
                var single = new byte[size];
                for (int i = 0; i < size; i++)
                {
                    single[i] = 0x42;
                }
                var se = HuffmanCodec.Encode(single);
                var sd = HuffmanCodec.Decode(se, single.Length);
                Check(Equal(sd, single), "Huffman single-symbol round trip size " + size);
            }
            Console.WriteLine("Huffman self-tests done");
        }

        // Game Huffman tree styles (spec §BL2/TPS): the TPS game
        // style reproduces TPS game trees exactly; the BL2 game
        // style reproduces BL2 code lengths everywhere and the
        // exact tree on a subset (remaining merge order is a
        // spec unknown). Comparison covers the meaningful bits
        // only — game padding carries stale memory.
        private static void HuffmanGameVariantTests(
            List<string> manifest, string workspaceRoot)
        {
            int gameWritten = 0;
            int gameIdentical = 0;
            int editorWritten = 0;
            int editorIdentical = 0;
            foreach (var relative in manifest)
            {
                string path = Path.Combine(workspaceRoot, relative);
                byte[] bytes;
                try
                {
                    bytes = File.ReadAllBytes(path);
                }
                catch
                {
                    continue;
                }
                WillowTwoSaveFile save;
                try
                {
                    save = WillowTwoSaveFile.Deserialize(bytes);
                }
                catch
                {
                    continue;
                }
                var inner = WillowTwoContainer.Unwrap(
                    bytes, save.Compression, false);
                if (inner.Length < 19)
                {
                    continue;
                }
                int plaintextLength = save.Endian == Endian.Little
                    ? BitConverter.ToInt32(inner, 15)
                    : (inner[15] << 24) | (inner[16] << 16) |
                      (inner[17] << 8) | inner[18];
                var blob = new byte[inner.Length - 19];
                Array.Copy(inner, 19, blob, 0, blob.Length);
                int treeBits;
                int payloadBits;
                var plaintext = HuffmanCodec.Decode(
                    blob, plaintextLength, out treeBits, out payloadBits);
                int bits = treeBits + payloadBits;
                int minimalBytes = (bits + 7) / 8;
                if (blob.Length == minimalBytes + 4)
                {
                    gameWritten++;
                    var style = save.Game == WillowTwoGame.PreSequel
                        ? HuffmanCodec.TreeStyle.GameTps
                        : HuffmanCodec.TreeStyle.GameBl2;
                    var ours = HuffmanCodec.Encode(plaintext, style);
                    bool identical = ours.Length == blob.Length;
                    if (identical == true)
                    {
                        int fullBytes = bits / 8;
                        for (int i = 0; i < fullBytes; i++)
                        {
                            if (ours[i] != blob[i])
                            {
                                identical = false;
                                break;
                            }
                        }
                        if (identical == true && bits % 8 != 0)
                        {
                            int mask = (0xFF << (8 - (bits % 8))) & 0xFF;
                            identical =
                                (ours[fullBytes] & mask) ==
                                (blob[fullBytes] & mask);
                        }
                    }
                    if (identical == true)
                    {
                        gameIdentical++;
                    }
                }
                else
                {
                    editorWritten++;
                    var ours = HuffmanCodec.Encode(plaintext);
                    if (Equal(ours, blob) == true)
                    {
                        editorIdentical++;
                    }
                }
            }
            Console.WriteLine(
                "Huffman game-style tree+payload identity: " +
                gameIdentical + "/" + gameWritten +
                " game-written (both game styles exact on tree+payload bits; pad bytes are stale memory)");
            Console.WriteLine(
                "Huffman existing-writer blob identity: " +
                editorIdentical + "/" + editorWritten);
            Check(gameWritten == 13, "13 game-written Huffman blobs found");
            Check(gameIdentical == gameWritten,
                "game Huffman styles reproduce every game tree+payload");
            Check(editorIdentical == editorWritten,
                "existing-writer Huffman style reproduces every editor blob");
        }

        // BL1 inventory facade (the engine surface the BL2-style
        // detail panel binds): unified slots over backpack + bank,
        // bank part-order translation, transfers, and edit
        // persistence through serialize/re-parse.
        private static void Bl1InventoryTests(
            List<string> manifest, string workspaceRoot)
        {
            int tested = 0;
            foreach (var relative in manifest)
            {
                string path = Path.Combine(workspaceRoot, relative);
                byte[] bytes;
                try
                {
                    bytes = File.ReadAllBytes(path);
                }
                catch
                {
                    continue;
                }
                WillowOneSaveFile file;
                try
                {
                    file = WillowOneSaveFile.Deserialize(bytes);
                }
                catch
                {
                    continue;
                }
                var inventory = Bl1Inventory.From(file);
                if (inventory.BankAvailable == false ||
                    inventory.WeaponSlots.Count == 0 ||
                    inventory.BankSlots.Count == 0)
                {
                    continue;
                }
                tested++;

                Check(inventory.BackpackCount ==
                    file.Game.Weapons.Count + file.Game.Items.Count,
                    "Bl1Inventory backpack count matches model");
                Check(inventory.BankCount == inventory.BankSlots.Count,
                    "Bl1Inventory bank count matches slots");

                // Bank part-order translation: setting the
                // Manufacturer through the backpack-order slot
                // (index 1 for weapons) lands at bank index 2.
                var bankWeapon = inventory.BankSlots.Find(s => s.IsWeapon);
                if (bankWeapon != null)
                {
                    string originalMfr = bankWeapon.Manufacturer;
                    bankWeapon.Manufacturer = "TJ.Test.Manufacturer";
                    Check(bankWeapon.BankEntry.Parts[2] == "TJ.Test.Manufacturer",
                        "bank weapon manufacturer maps to bank index 2");
                    Check(bankWeapon.GetPart(1) == "TJ.Test.Manufacturer",
                        "bank weapon manufacturer reads back at backpack index 1");
                    bankWeapon.Manufacturer = originalMfr;
                }

                // Transfer round trip preserves the gear.
                var slot = inventory.WeaponSlots[0];
                string grade = slot.Grade;
                string title = slot.Title;
                int quality = slot.Quality;
                int levelIndex = slot.LevelIndex;
                int ammo = slot.AmmoOrQuantity;
                int backpackBefore = inventory.BackpackCount;
                int bankBefore = inventory.BankCount;
                var banked = inventory.TransferToBank(slot);
                Check(inventory.BackpackCount == backpackBefore - 1 &&
                    inventory.BankCount == bankBefore + 1,
                    "transfer to bank moves counts");
                Check(banked.Grade == grade && banked.Title == title &&
                    banked.Quality == quality &&
                    banked.LevelIndex == levelIndex &&
                    banked.AmmoOrQuantity == ammo,
                    "transfer to bank preserves gear fields");
                var back = inventory.TransferToBackpack(banked);
                Check(inventory.BackpackCount == backpackBefore &&
                    inventory.BankCount == bankBefore,
                    "transfer back restores counts");
                Check(back.Grade == grade && back.Title == title &&
                    back.EquipSlot == 0,
                    "transfer back preserves gear, equip reset");

                // An edit through the slot surface persists
                // through serialize + re-parse.
                back.Quality = quality == 5 ? 4 : quality + 1;
                var edited = file.Serialize();
                var reparsed = WillowOneSaveFile.Deserialize(edited);
                var reinventory = Bl1Inventory.From(reparsed.Game);
                var found = reinventory.WeaponSlots.Find(
                    s => s.Grade == grade && s.Title == title &&
                         s.Quality == back.Quality);
                Check(found != null,
                    "slot edit persists through serialize/re-parse");
                break;
            }
            Check(tested == 1, "Bl1Inventory exercised on a banked corpus save");
            Console.WriteLine("Bl1Inventory tests done");
        }

        private static void SafeWriterTests(string workspaceRoot)
        {
            string dir = Path.Combine(Path.GetTempPath(), "tj-gate1-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string samplePath = Path.Combine(workspaceRoot, "user/files/Save0001.sav");
                var original = File.ReadAllBytes(samplePath);
                var save = WillowTwoSaveFile.Deserialize(original);
                save.ExpPoints = save.ExpPoints + 1;
                var edited = save.Serialize();

                // 1. Normal write over an existing file: backup + replace.
                string target = Path.Combine(dir, "Save0001.sav");
                File.WriteAllBytes(target, original);
                SafeSaveWriter.WriteSave(target, edited, SaveDetector.VerifyAny);
                Check(Equal(File.ReadAllBytes(target), edited), "SafeWriter normal write lands edited bytes");
                var backups = Directory.GetFiles(dir, "Save0001.sav.tjbackup-*");
                Check(backups.Length == 1, "SafeWriter creates exactly one backup");
                if (backups.Length == 1)
                {
                    Check(Equal(File.ReadAllBytes(backups[0]), original), "SafeWriter backup holds original bytes");
                }

                // 2. Fault injection: corrupt temp -> abort, original untouched.
                string target2 = Path.Combine(dir, "Save0002.sav");
                File.WriteAllBytes(target2, original);
                SafeSaveWriter.FaultHookForTests = delegate (string tempPath)
                {
                    var bytes = File.ReadAllBytes(tempPath);
                    bytes[30] ^= 0xFF;
                    File.WriteAllBytes(tempPath, bytes);
                };
                bool threw = false;
                try
                {
                    SafeSaveWriter.WriteSave(target2, edited, SaveDetector.VerifyAny);
                }
                catch (SaveCorruptionException)
                {
                    threw = true;
                }
                finally
                {
                    SafeSaveWriter.FaultHookForTests = null;
                }
                Check(threw == true, "SafeWriter fault injection aborts the write");
                Check(Equal(File.ReadAllBytes(target2), original), "SafeWriter fault injection leaves original untouched");

                // 3. Verification failure: corrupt bytes refused before replace.
                string target3 = Path.Combine(dir, "Save0003.sav");
                File.WriteAllBytes(target3, original);
                var corrupt = (byte[])edited.Clone();
                corrupt[40] ^= 0xFF;
                threw = false;
                try
                {
                    SafeSaveWriter.WriteSave(target3, corrupt, SaveDetector.VerifyAny);
                }
                catch (Exception)
                {
                    threw = true;
                }
                Check(threw == true, "SafeWriter verification failure aborts the write");
                Check(Equal(File.ReadAllBytes(target3), original), "SafeWriter verification failure leaves original untouched");

                // 4. New file: no pre-existing target.
                string target4 = Path.Combine(dir, "brand-new.sav");
                SafeSaveWriter.WriteSave(target4, edited, SaveDetector.VerifyAny);
                Check(Equal(File.ReadAllBytes(target4), edited), "SafeWriter new-file write lands bytes");

                // 5. No temp litter left behind.
                Check(Directory.GetFiles(dir, "*.tjtmp-*").Length == 0, "SafeWriter leaves no temp files");
            }
            finally
            {
                try
                {
                    Directory.Delete(dir, true);
                }
                catch
                {
                }
            }
            Console.WriteLine("SafeSaveWriter tests done");
        }

        private static void SyntheticEngineTests()
        {
            var random = new Random(4321);
            var zlibOk = true;
            foreach (var size in new[] { 1, 17, 1000, 65536 })
            {
                var data = new byte[size];
                random.NextBytes(data);
                var zipped = TJ.Borderlands.SaveFormats.ZlibCodec.Compress(data, 0, data.Length);
                var unzipped = TJ.Borderlands.SaveFormats.ZlibCodec.Decompress(
                    zipped, 0, zipped.Length, data.Length);
                zlibOk &= Equal(unzipped, data);
            }

            Check(zlibOk, "synthetic: Zlib round-trips generated buffers");
            Check(
                TJ.Borderlands.SaveFormats.Crc32.Hash(
                    System.Text.Encoding.ASCII.GetBytes("123456789")) == 0xCBF43926u,
                "synthetic: CRC32 matches the standard check value");
            Check(
                TJ.Borderlands.SaveFormats.SaveDetector.Detect(new byte[] { 1, 2, 3 }) ==
                    TJ.Borderlands.SaveFormats.SaveKind.Unknown,
                "synthetic: detector rejects garbage as Unknown");

            foreach (var revision in new[] { 35, 39 })
            {
                var game = new TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame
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
                if (revision >= TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame.EnhancedRevision)
                {
                    game.EnhancedUnknown2 = new byte[85];
                    game.EnhancedTrailing = new byte[80];
                }

                byte[] bytes;
                using (var ms = new MemoryStream())
                {
                    TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, game);
                    bytes = ms.ToArray();
                }

                Check(
                    TJ.Borderlands.SaveFormats.SaveDetector.Detect(bytes) ==
                        TJ.Borderlands.SaveFormats.SaveKind.WillowOne,
                    "synthetic: constructed BL1 rev " + revision + " save detects as WillowOne");
                var parsed = TJ.Borderlands.SaveFormats.SaveDetector.ParseAny(bytes);
                var reserialized = TJ.Borderlands.SaveFormats.SaveDetector.SerializeAny(parsed);
                Check(
                    Equal(reserialized, bytes),
                    "synthetic: BL1 rev " + revision + " save round-trips byte-identical");
            }
        }

        private static int Main(string[] args)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            // CI mode (modernization Phase 0): the corpus is
            // 84 real saves that never ship in the repo, so CI
            // runs the synthetic subset — codec round-trips on
            // generated buffers, detector rejection, and a
            // constructed BL1 save round-trip. The full corpus
            // run stays the local Gate 1 (no --synthetic flag).
            if (args.Length > 0 && args[0] == "--synthetic")
            {
                LzoTests();
                HuffmanTests();
                SyntheticEngineTests();
                Console.WriteLine(
                    "=== synthetic: " + (_Checks - _Failures) + "/" + _Checks + " checks passed ===");
                return _Failures == 0 ? 0 : 1;
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string workspaceRoot = args.Length > 1 ? args[1] : Path.Combine(home, "workspace");
            string manifestPath = args.Length > 0
                ? args[0]
                : Path.Combine(workspaceRoot,
                    "goals/replace-gibbed-save-engine-with-tj-s-own/hidden_files/corpus-manifest.md");

            LzoTests();
            HuffmanTests();

            var manifest = ReadManifest(manifestPath);
            Console.WriteLine("Manifest entries: " + manifest.Count);

            var kindTotals = new Dictionary<SaveKind, int>();
            var kindPassed = new Dictionary<SaveKind, int>();
            int reencodeTotal = 0;
            int reencodeIdentical = 0;
            int editedTotal = 0;
            int editedPassed = 0;
            var failures = new List<string>();

            foreach (var relative in manifest)
            {
                string path = Path.Combine(workspaceRoot, relative);
                byte[] bytes;
                try
                {
                    bytes = File.ReadAllBytes(path);
                }
                catch (Exception ex)
                {
                    failures.Add(relative + ": cannot read (" + ex.Message + ")");
                    continue;
                }

                SaveKind kind;
                object save;
                try
                {
                    kind = SaveDetector.Detect(bytes);
                    save = SaveDetector.ParseAny(bytes);
                }
                catch (Exception ex)
                {
                    failures.Add(relative + ": parse failed (" + ex.GetType().Name + ": " + ex.Message + ")");
                    continue;
                }

                if (kindTotals.ContainsKey(kind) == false)
                {
                    kindTotals[kind] = 0;
                    kindPassed[kind] = 0;
                }
                kindTotals[kind]++;

                byte[] serialized;
                try
                {
                    serialized = SaveDetector.SerializeAny(save);
                }
                catch (Exception ex)
                {
                    failures.Add(relative + " [" + kind + "]: serialize failed (" + ex.Message + ")");
                    continue;
                }

                if (Equal(serialized, bytes) == true)
                {
                    kindPassed[kind]++;
                }
                else
                {
                    int diff = FirstDifference(serialized, bytes);
                    failures.Add(relative + " [" + kind + "]: byte mismatch, first diff at " + diff +
                                 " (serialized " + serialized.Length + " bytes, original " + bytes.Length + " bytes)");
                }

                // Full re-encode identity (separate metric; preservation
                // is what Gate 1 requires, re-encode proves the codecs).
                try
                {
                    var willowTwo = save as WillowTwoSaveFile;
                    if (willowTwo != null)
                    {
                        reencodeTotal++;
                        if (Equal(willowTwo.SerializeReencoded(), bytes) == true)
                        {
                            reencodeIdentical++;
                        }
                    }
                    var willowOne = save as WillowOneSaveFile;
                    if (willowOne != null && willowOne.IsConContainer == false)
                    {
                        reencodeTotal++;
                        if (Equal(willowOne.SerializeUnwrapped(), bytes) == true)
                        {
                            reencodeIdentical++;
                        }
                    }
                    var oak = save as OakSaveFile;
                    if (oak != null && oak.IsHeaderOnly == false)
                    {
                        reencodeTotal++;
                        var payloadBytes = oak.Payload.Serialize();
                        var reparsed = ProtoMessage.Parse(payloadBytes).Serialize();
                        if (Equal(reparsed, payloadBytes) == true)
                        {
                            reencodeIdentical++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    failures.Add(relative + " [" + kind + "]: re-encode metric failed (" + ex.Message + ")");
                }

                // Edited-field test: change one field, write, re-parse,
                // confirm the change landed and the file still verifies.
                try
                {
                    editedTotal++;
                    bool ok = false;
                    var willowTwo = save as WillowTwoSaveFile;
                    if (willowTwo != null)
                    {
                        int before = willowTwo.ExpPoints;
                        willowTwo.ExpPoints = before + 1;
                        var editedBytes = willowTwo.Serialize();
                        WillowTwoSaveFile.VerifySerialized(editedBytes);
                        var again = WillowTwoSaveFile.Deserialize(editedBytes);
                        ok = again.ExpPoints == before + 1;
                    }
                    var willowOne = save as WillowOneSaveFile;
                    if (willowOne != null)
                    {
                        if (willowOne.IsConContainer == true)
                        {
                            willowOne.Cash = willowOne.Cash + 1;
                            bool refused = false;
                            try
                            {
                                willowOne.Serialize();
                            }
                            catch (SaveFormatException)
                            {
                                refused = true;
                            }
                            var unwrapped = willowOne.SerializeUnwrapped();
                            var again = WillowOneSaveFile.Deserialize(unwrapped);
                            ok = refused == true && again.Cash == willowOne.Cash;
                        }
                        else
                        {
                            int before = willowOne.Cash;
                            willowOne.Cash = before + 1;
                            var editedBytes = willowOne.Serialize();
                            WillowOneSaveFile.VerifySerialized(editedBytes);
                            var again = WillowOneSaveFile.Deserialize(editedBytes);
                            ok = again.Cash == before + 1;
                        }
                    }
                    var oak = save as OakSaveFile;
                    if (oak != null)
                    {
                        if (oak.IsHeaderOnly == true)
                        {
                            ok = Equal(oak.Serialize(), bytes);
                        }
                        else
                        {
                            const uint moneyHash = 618814354u;
                            int before = oak.GetCategoryQuantity(moneyHash);
                            oak.SetCategoryQuantity(moneyHash, before + 1);
                            var editedBytes = oak.Serialize();
                            OakSaveFile.VerifySerialized(editedBytes);
                            var again = OakSaveFile.Deserialize(editedBytes);
                            ok = again.GetCategoryQuantity(moneyHash) == before + 1;
                        }
                    }
                    if (ok == true)
                    {
                        editedPassed++;
                    }
                    else
                    {
                        failures.Add(relative + " [" + kind + "]: edited-field test failed");
                    }
                }
                catch (Exception ex)
                {
                    failures.Add(relative + " [" + kind + "]: edited-field test threw (" + ex.Message + ")");
                }
            }

            // BL2/TPS profile sample (outside the 84 .sav corpus).
            string profilePath = Path.Combine(workspaceRoot, "user/files/profile.bin");
            if (File.Exists(profilePath) == true)
            {
                var profileBytes = File.ReadAllBytes(profilePath);
                try
                {
                    var kind = SaveDetector.Detect(profileBytes);
                    var profile = WillowTwoProfileFile.Deserialize(profileBytes);
                    bool identity = Equal(profile.Serialize(), profileBytes);
                    Console.WriteLine("profile.bin: kind=" + kind + " identity=" + identity);
                    Check(kind == SaveKind.WillowTwoProfile, "profile.bin detected as WillowTwoProfile");
                    Check(identity == true, "profile.bin byte-identical round trip");
                    uint keys;
                    if (profile.Profile.TryGetGoldenKeys(out keys) == true)
                    {
                        profile.Profile.SetGoldenKeys(keys + 1);
                        var editedBytes = profile.Serialize();
                        WillowTwoProfileFile.VerifySerialized(editedBytes);
                        var again = WillowTwoProfileFile.Deserialize(editedBytes);
                        uint keys2;
                        bool ok = again.Profile.TryGetGoldenKeys(out keys2) == true && keys2 == keys + 1;
                        Check(ok, "profile.bin Golden Keys edit lands");
                    }
                }
                catch (Exception ex)
                {
                    Check(false, "profile.bin test threw (" + ex.Message + ")");
                }
            }
            else
            {
                Console.WriteLine("profile.bin sample not found (skipped)");
            }

            HuffmanGameVariantTests(manifest, workspaceRoot);
            Bl1InventoryTests(manifest, workspaceRoot);
            SafeWriterTests(workspaceRoot);

            Console.WriteLine();
            Console.WriteLine("=== Gate 1 results ===");
            int total = 0;
            int passed = 0;
            foreach (var pair in kindTotals)
            {
                total += pair.Value;
                passed += kindPassed[pair.Key];
                Console.WriteLine(pair.Key + ": " + kindPassed[pair.Key] + "/" + pair.Value + " byte-identical");
            }
            Console.WriteLine("TOTAL: " + passed + "/" + total + " byte-identical");
            Console.WriteLine("Re-encode identity (codec metric): " + reencodeIdentical + "/" + reencodeTotal);
            Console.WriteLine("Edited-field tests: " + editedPassed + "/" + editedTotal);
            if (failures.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("--- failures ---");
                foreach (var failure in failures)
                {
                    Console.WriteLine(failure);
                }
            }
            Check(total == 84, "corpus total is 84 unique saves (got " + total + ")");
            Check(passed == total, "Gate 1 is 100% byte-identical");
            Check(editedPassed == editedTotal, "all edited-field tests pass");

            Console.WriteLine();
            Console.WriteLine(_Failures == 0 ? "GATE 1 HARNESS: ALL GREEN" : "GATE 1 HARNESS: " + _Failures + " FAILING CHECKS");
            return _Failures == 0 ? 0 : 1;
        }
    }
}
