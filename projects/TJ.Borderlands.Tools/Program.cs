/* TJ.Borderlands.Tools — TJ's own Borderlands command-line tools.
 * Spark TMS pack/unpack and save verification, running on TJ's
 * SaveFormats engine and TJ codecs. Replaces the inherited
 * SparkTmsPack, SparkTmsUnpack, VerifySaves and NDesk.Options.
 */
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TJ.Borderlands.SaveFormats;
using TJ.Borderlands.SaveFormats.Protobuf;
using TJ.Borderlands.SaveFormats.WillowTwo;
using WillowTwoSave = TJ.Borderlands.SaveFormats.WillowTwo.Models;

namespace TJ.Borderlands.Tools
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length < 1 || args[0] == "-h" || args[0] == "--help")
            {
                Console.WriteLine("TJ's Borderlands Tools");
                Console.WriteLine("Usage: TJ.Borderlands.Tools <command> [options]");
                Console.WriteLine("  spark-pack [-v] <input_dir> [output_tms]");
                Console.WriteLine("  spark-unpack [-o] [-v] <input_tms> [output_dir]");
                Console.WriteLine("  verify-saves [saves_dir]   (default: saves)");
                return args.Length < 1 ? 1 : 0;
            }
            var rest = args.Skip(1).ToArray();
            try
            {
                switch (args[0])
                {
                    case "spark-pack": return SparkPack(rest);
                    case "spark-unpack": return SparkUnpack(rest);
                    case "verify-saves": return VerifySaves(rest);
                    default:
                        Console.WriteLine("Unknown command: {0}", args[0]);
                        return 1;
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("Error: {0}", e.Message);
                return 1;
            }
        }

        // TJ argument parsing: flags anywhere, positionals in order.
        private static List<string> Parse(string[] args, out HashSet<string> flags)
        {
            flags = new HashSet<string>();
            var positional = new List<string>();
            foreach (var arg in args)
            {
                if (arg == "-v" || arg == "--verbose") flags.Add("verbose");
                else if (arg == "-o" || arg == "--overwrite") flags.Add("overwrite");
                else if (arg == "-h" || arg == "--help") flags.Add("help");
                else if (arg.StartsWith("-")) throw new ArgumentException("unknown option " + arg);
                else positional.Add(arg);
            }
            return positional;
        }

        private static int SparkPack(string[] args)
        {
            HashSet<string> flags;
            var extras = Parse(args, out flags);
            if (extras.Count < 1 || extras.Count > 2 || flags.Contains("help"))
            {
                Console.WriteLine("Usage: spark-pack [-v] <input_dir> [output_tms]");
                return 1;
            }
            string baseInputPath = extras[0];
            string outputPath = extras.Count > 1 ? extras[1]
                : Path.ChangeExtension(baseInputPath + "_packed", ".tms");
            var inputPaths = Directory.GetFiles(baseInputPath);
            Array.Sort(inputPaths, StringComparer.OrdinalIgnoreCase);
            byte[] uncompressedBytes;
            using (var data = new MemoryStream())
            {
                foreach (var inputPath in inputPaths)
                {
                    var inputNameBytes = Encoding.ASCII.GetBytes(Path.GetFileName(inputPath) ?? "");
                    Array.Resize(ref inputNameBytes, inputNameBytes.Length + 1);
                    data.WriteValueS32(inputNameBytes.Length, Endian.Little);
                    data.WriteBytes(inputNameBytes);
                    var inputText = File.ReadAllText(inputPath);
                    if (inputText.Any(c => c > 127) == false)
                    {
                        var b = Encoding.ASCII.GetBytes(inputText);
                        Array.Resize(ref b, b.Length + 1);
                        data.WriteValueS32(b.Length, Endian.Little);
                        data.WriteBytes(b);
                    }
                    else
                    {
                        var b = Encoding.Unicode.GetBytes(inputText);
                        Array.Resize(ref b, b.Length + 2);
                        data.WriteValueS32(-(b.Length / 2), Endian.Little);
                        data.WriteBytes(b);
                    }
                    if (flags.Contains("verbose")) Console.WriteLine(Path.GetFileName(inputPath));
                }
                uncompressedBytes = data.ToArray();
            }
            var compressedBytes = Lzo1x.Compress(uncompressedBytes, 0, uncompressedBytes.Length);
            using (var output = File.Create(outputPath))
            {
                output.WriteValueS32(uncompressedBytes.Length, Endian.Little);
                output.WriteValueS32(inputPaths.Length, Endian.Little);
                output.WriteValueU32(0x9E2A83C1, Endian.Little);
                output.WriteValueU32(0x00020000, Endian.Little);
                output.WriteValueS32(compressedBytes.Length, Endian.Little);
                output.WriteValueS32(uncompressedBytes.Length, Endian.Little);
                output.WriteValueS32(compressedBytes.Length, Endian.Little);
                output.WriteValueS32(uncompressedBytes.Length, Endian.Little);
                output.WriteBytes(compressedBytes);
            }
            Console.WriteLine("Packed {0} file(s) into {1}", inputPaths.Length, outputPath);
            return 0;
        }

        private static int SparkUnpack(string[] args)
        {
            HashSet<string> flags;
            var extras = Parse(args, out flags);
            if (extras.Count < 1 || extras.Count > 2 || flags.Contains("help"))
            {
                Console.WriteLine("Usage: spark-unpack [-o] [-v] <input_tms> [output_dir]");
                return 1;
            }
            string inputPath = extras[0];
            string outputPath = extras.Count > 1 ? extras[1]
                : Path.ChangeExtension(inputPath, null) + "_unpack";
            using (var input = File.OpenRead(inputPath))
            {
                const uint signature = 0x9E2A83C1u;
                input.Position = 8;
                var magic = input.ReadValueU32(Endian.Little);
                if (magic != signature && magic.Swap() != signature)
                    throw new FormatException("bad magic");
                var endian = magic == signature ? Endian.Little : Endian.Big;
                input.Position = 0;
                var uncompressedSize3 = input.ReadValueU32(endian);
                var fileCount = input.ReadValueU32(endian);
                input.Position += 4;
                var version = input.ReadValueU32(endian);
                if (version != 0x00020000) throw new FormatException("bad version");
                var compressedSize1 = input.ReadValueU32(endian);
                var uncompressedSize1 = input.ReadValueU32(endian);
                var compressedSize2 = input.ReadValueU32(endian);
                var uncompressedSize2 = input.ReadValueU32(endian);
                if (compressedSize1 != compressedSize2 ||
                    uncompressedSize1 != uncompressedSize2 ||
                    uncompressedSize1 != uncompressedSize3)
                    throw new FormatException("size fields disagree");
                var compressedBytes = input.ReadBytes((int)compressedSize1);
                byte[] uncompressedBytes;
                try
                {
                    uncompressedBytes = Lzo1x.Decompress(compressedBytes, 0,
                        (int)compressedSize1, (int)uncompressedSize1);
                }
                catch
                {
                    uncompressedBytes = ZlibCodec.Decompress(compressedBytes, 0,
                        (int)compressedSize1, (int)uncompressedSize1);
                }
                using (var data = new MemoryStream(uncompressedBytes))
                {
                    for (uint i = 0; i < fileCount; i++)
                    {
                        var entryNameLength = data.ReadValueS32(endian);
                        if (entryNameLength < 0) throw new NotImplementedException("unicode entry names");
                        var entryName = data.ReadString(entryNameLength, true, Encoding.ASCII);
                        var entryTextLength = data.ReadValueS32(endian);
                        Encoding entryTextEncoding;
                        if (entryTextLength >= 0) entryTextEncoding = Encoding.GetEncoding(1252);
                        else { entryTextEncoding = Encoding.Unicode; entryTextLength = (-entryTextLength) * 2; }
                        var entryText = data.ReadString(entryTextLength, true, entryTextEncoding);
                        // Never let an entry escape the output folder.
                        var safeName = Path.GetFileName(entryName);
                        var entryPath = Path.Combine(outputPath, safeName);
                        if (flags.Contains("overwrite") == false && File.Exists(entryPath)) continue;
                        if (flags.Contains("verbose")) Console.WriteLine(safeName);
                        Directory.CreateDirectory(outputPath);
                        File.WriteAllText(entryPath, entryText, Encoding.UTF8);
                    }
                }
            }
            Console.WriteLine("Unpacked into {0}", outputPath);
            return 0;
        }

        private static int VerifySaves(string[] args)
        {
            HashSet<string> flags;
            var extras = Parse(args, out flags);
            string dir = extras.Count > 0 ? extras[0] : "saves";
            var paths = Directory.GetFiles(dir, "*.sav");
            int successes = 0, failures = 0;
            foreach (var path in paths)
            {
                var name = Path.GetFileNameWithoutExtension(path);
                try
                {
                    var bytes = File.ReadAllBytes(path);
                    var readHash = bytes.Take(20).ToArray();
                    byte[] computedHash;
                    using (var sha1 = System.Security.Cryptography.SHA1.Create())
                        computedHash = sha1.ComputeHash(bytes, 20, bytes.Length - 20);
                    if (readHash.SequenceEqual(computedHash) == false)
                    { Console.WriteLine("{0}: failed (SHA1 mismatch)", name); failures++; continue; }
                    using (var data = new MemoryStream(bytes, 20, bytes.Length - 20))
                    {
                        var uncompressedSize = data.ReadValueU32(Endian.Big);
                        var compressedBytes = data.ReadBytes((int)(data.Length - 4));
                        var uncompressedBytes = Lzo1x.Decompress(compressedBytes, 0,
                            compressedBytes.Length, (int)uncompressedSize);
                        using (var outerData = new MemoryStream(uncompressedBytes))
                        {
                            var innerSize = outerData.ReadValueU32(Endian.Big);
                            if (outerData.ReadString(3) != "WSG")
                            { Console.WriteLine("{0}: failed (bad magic)", name); failures++; continue; }
                            var version = outerData.ReadValueU32(Endian.Little);
                            if (version != 2 && version.Swap() != 2)
                            { Console.WriteLine("{0}: failed (bad version)", name); failures++; continue; }
                            var endian = version == 2 ? Endian.Little : Endian.Big;
                            outerData.ReadValueU32(endian); // hash
                            var innerUncompressedSize = outerData.ReadValueS32(endian);
                            var innerCompressed = outerData.ReadBytes((int)(innerSize - 15));
                            var innerBytes = HuffmanCodec.Decode(innerCompressed, innerUncompressedSize);
                            if (TryRoundTripBl2(innerBytes))
                            { Console.WriteLine("{0}: Borderlands 2 (round-trips)", name); successes++; }
                            else if (TryRoundTripTps(innerBytes))
                            { Console.WriteLine("{0}: The Pre-Sequel (round-trips)", name); successes++; }
                            else
                            { Console.WriteLine("{0}: failed (no schema round-trips)", name); failures++; }
                        }
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine("{0}: failed ({1})", name, e.Message);
                    failures++;
                }
            }
            Console.WriteLine("{0} processed ({1} failed, {2} succeeded).", paths.Length, failures, successes);
            return failures == 0 ? 0 : 1;
        }

        private static bool TryRoundTripBl2(byte[] innerBytes)
        {
            try
            {
                WillowTwoSave.WillowTwoPlayerSaveGame saveGame;
                using (var data = new MemoryStream(innerBytes))
                    saveGame = TjProtoSerializer.Deserialize<WillowTwoSave.WillowTwoPlayerSaveGame>(data);
                if (saveGame == null || saveGame.StatsData == null) return false;
                SaveExpansion.ExtractExpansionSavedataFromUnloadableItemData(saveGame);
                using (var testData = new MemoryStream())
                {
                    SaveExpansion.AddExpansionSavedataToUnloadableItemData(saveGame);
                    TjProtoSerializer.Serialize(testData, saveGame);
                    return innerBytes.SequenceEqual(testData.ToArray());
                }
            }
            catch { return false; }
        }

        private static bool TryRoundTripTps(byte[] innerBytes)
        {
            try
            {
                WillowTwoSave.WillowTwoPlayerSaveGameTps saveGame;
                using (var data = new MemoryStream(innerBytes))
                    saveGame = TjProtoSerializer.Deserialize<WillowTwoSave.WillowTwoPlayerSaveGameTps>(data);
                if (saveGame == null || saveGame.StatsData == null) return false;
                SaveExpansion.ExtractExpansionSavedataFromUnloadableItemData(saveGame);
                using (var testData = new MemoryStream())
                {
                    SaveExpansion.AddExpansionSavedataToUnloadableItemData(saveGame);
                    TjProtoSerializer.Serialize(testData, saveGame);
                    return innerBytes.SequenceEqual(testData.ToArray());
                }
            }
            catch { return false; }
        }
    }
}
