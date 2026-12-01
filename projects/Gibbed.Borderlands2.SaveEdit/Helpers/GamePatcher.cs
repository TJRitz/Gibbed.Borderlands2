// Added 2026-12-01 (TJRitz fork): Game Patches — patch the game's
// own exe from inside the editor, starting with the item sanity
// check. The sanity check deletes hybrid/modded gear on load; with
// it disabled, hybrids survive (see Custom Items). Until now that
// meant a separate tool (OpenBLCMM's hex edit, the Borderlands Hex
// Multitool, or the Sanity Saver SDK mod). This does the same edit
// here so the editor is an all-in-one tool.
//
// The check is two native validators: ValidateWeaponDefinition
// (nine per-slot branch flips, patterns verified from the
// community hex-edit archive) and ValidateItemDefinition (one
// call site, located by the epilogue pattern that follows it;
// the call is replaced with "return true" — the same bypass
// the Hex Multitool applies as five NOPs, recovered from its
// shipped library and credited below).
//
// Safety rules (all mandatory, in order):
//   * Never patch while the game is running.
//   * Patch by byte-pattern search with wildcards, never by fixed
//     offset. A pattern must match exactly once; zero or multiple
//     matches means "unknown build" and nothing is written.
//   * Before any write, a timestamped backup of the exe is made
//     next to the exe (and a second copy in the AppData data
//     folder). If no backup can be written, nothing is patched.
//   * The backup is read back and compared byte-for-byte with the
//     original before the patch goes in.
//   * Only the bytes that differ are written, in place. The file
//     is then re-read and verified: same length, patched pattern
//     present exactly once, and every byte outside the patch
//     ranges identical to the backup. Any mismatch restores the
//     backup immediately.
//   * Restore copies the newest backup back over the exe and
//     verifies byte-identity. With no backup, restore reverses
//     the patch bytes instead (after backing up the patched exe).
//
// Pattern research: OpenBLCMM (github.com/BLCM/OpenBLCMM), the
// Borderlands Hex Multitool (github.com/c0dycode/
// Borderlands-Hex-Multitool — weapon patterns credited there to
// TechnoJackers; the item call-site pattern and its NOP bypass
// recovered from the Multitool's BorderlandsMTLibrary, v1.40),
// the BLCM wiki Hex Edits archive, and Sanity Saver's
// documented validator spec — see sanity-check-patch-research.md
// in the project notes.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Win32;

using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class GamePatcher
    {
        internal enum PatchState
        {
            ExeMissing,     // no exe path / file not there
            Enabled,        // original bytes found: sanity check on
            Disabled,       // patched bytes found: sanity check off
            UnknownBuild,   // neither pattern found
            Ambiguous,      // a pattern matched more than once
            Unreadable,     // file could not be read
            NotCovered,     // no verified patterns for this group yet
        }

        internal sealed class PatchResult
        {
            public bool Success;
            public string Message;
            public string BackupPath;
        }

        // One patch site. OriginalVariants are tried strictest
        // first (null entries are wildcards): the first variant
        // with exactly one match wins; a variant with more than
        // one match means the site is ambiguous and patching
        // refuses. Patched has the same length as the variants;
        // null entries mean "leave this byte as it is" (jump
        // displacements, which drift between builds), non-null
        // entries are the bytes written.
        private sealed class PatchSite
        {
            public string Name;
            public byte?[][] OriginalVariants;
            public byte?[] Patched;

            // Other patched forms this editor recognizes as
            // "already disabled" but never writes (the Hex
            // Multitool's five NOPs at the item call site, where
            // this editor writes mov eax, 1). Null when none.
            public byte?[][] AlternatePatchedForms;

            // True when the original bytes cannot be rebuilt
            // from the pattern alone (the item call's rel32
            // target differs per game build). Patching records
            // the original bytes in a patch record next to the
            // backups; the no-backup reverse restore uses that
            // record and refuses without it, rather than writing
            // a guessed call target.
            public bool RequiresRecordedOriginal;

            // The pattern that matches the patched form: patched
            // bytes where Patched sets them, the variant's bytes
            // (or wildcards) elsewhere.
            public byte?[] PatchedVariant(byte?[] originalVariant)
            {
                var pattern = new byte?[originalVariant.Length];
                for (int i = 0; i < pattern.Length; i++)
                {
                    pattern[i] = this.Patched[i].HasValue == true
                        ? this.Patched[i]
                        : originalVariant[i];
                }

                return pattern;
            }
        }

        private sealed class PatchGroup
        {
            public string Name;
            public PatchSite[] Sites;

            public bool IsCovered
            {
                get { return this.Sites != null && this.Sites.Length > 0; }
            }
        }

        // Resolves a site against the exe bytes. Returns the
        // match offset, or -1 (not found) / -2 (ambiguous).
        // patchedForm selects which form to look for.
        private static int ResolveSite(
            byte[] bytes, PatchSite site, bool patchedForm)
        {
            foreach (var variant in site.OriginalVariants)
            {
                var patterns = new List<byte?[]>();
                if (patchedForm == true)
                {
                    patterns.Add(site.PatchedVariant(variant));
                    if (site.AlternatePatchedForms != null)
                    {
                        foreach (var alternate in site.AlternatePatchedForms)
                        {
                            patterns.Add(alternate);
                        }
                    }
                }
                else
                {
                    patterns.Add(variant);
                }

                foreach (var pattern in patterns)
                {
                    var matches = FindPattern(bytes, pattern);
                    if (matches.Count == 1)
                    {
                        return matches[0];
                    }

                    if (matches.Count > 1)
                    {
                        return -2;
                    }
                }
            }

            return -1;
        }

        // ----------------------------------------------------------------
        // Patch sites
        // ----------------------------------------------------------------

        // Weapons: one site per part slot inside
        // ValidateWeaponDefinition. Each site is
        //   cmp dword ptr [edi+off], 0
        //   lea eax, [edi+off]
        //   je  skip-validation
        // and the patch flips it to cmp -1 / jne, so the skip is
        // always taken (a part field is never -1) and the slot's
        // legality test never runs. Only bytes 3 and 7 change.
        // Stock and Material carry the jump displacement (0x11)
        // in the strict variant to stay unique; the loose variant
        // wildcards it and is only used when it still matches
        // exactly once.
        private static PatchSite WeaponSite(string name, byte offset, bool needsDisplacement)
        {
            var strict = new byte?[]
            {
                0x83, 0x7F, offset, 0x00, 0x8D, 0x47, offset, 0x74,
            };
            var variants = new List<byte?[]>();
            if (needsDisplacement == true)
            {
                var strictWithDisplacement = new byte?[9];
                Array.Copy(strict, strictWithDisplacement, 8);
                strictWithDisplacement[8] = 0x11;
                variants.Add(strictWithDisplacement);

                var loose = new byte?[9];
                Array.Copy(strict, loose, 8);
                loose[8] = null;
                variants.Add(loose);
            }
            else
            {
                variants.Add(strict);
            }

            var patched = new byte?[variants[0].Length];
            patched[3] = 0xFF;
            patched[7] = 0x75;

            return new PatchSite()
            {
                Name = name,
                OriginalVariants = variants.ToArray(),
                Patched = patched,
            };
        }

        private static readonly PatchGroup _WeaponGroup = new PatchGroup()
        {
            Name = "Weapons",
            Sites = new[]
            {
                WeaponSite("Weapon Body", 0x10, false),
                WeaponSite("Weapon Grip", 0x14, false),
                WeaponSite("Weapon Barrel", 0x18, false),
                WeaponSite("Weapon Sight", 0x1C, false),
                WeaponSite("Weapon Stock", 0x20, true),
                WeaponSite("Weapon Element", 0x24, false),
                WeaponSite("Weapon Accessory 1", 0x28, false),
                WeaponSite("Weapon Accessory 2", 0x2C, false),
                WeaponSite("Weapon Material", 0x30, true),
            },
        };

        // Items (ValidateItemDefinition: shields, grenades, class
        // mods, relics, usable items). One call site, recovered
        // from the Hex Multitool's BorderlandsMTLibrary (v1.40,
        // GetItemSanityBytes / EnableItemBypass): the Multitool
        // locates the call by the 15-byte epilogue that follows
        // it — add esp, 4 / pop ebp / ret 0x44 / int3 padding —
        // and NOPs the five call bytes five bytes before the
        // match. This editor writes mov eax, 1 (B8 01 00 00 00)
        // instead: same length, but it forces the validator's
        // true result instead of relying on whatever EAX already
        // held. The Multitool's NOP form is recognized as
        // already-disabled. The call's rel32 target differs per
        // game build, so the original bytes are recorded at
        // patch time (see RequiresRecordedOriginal) — the
        // Multitool instead carries a per-version restore table;
        // recording the actual bytes covers every build the
        // locator pattern matches, with no table to go stale.
        // Coverage follows the locator pattern: Steam through
        // the 2022 update and Epic (the Multitool v1.40 set);
        // the standalone Assault on Dragon Keep exe is a
        // different binary and is not targeted here. The
        // Multitool shares this one locator across Borderlands 2
        // and The Pre-Sequel (its library carries restore tables
        // for both games, and its item bypass was added "to both
        // games"), so both game profiles use this same site —
        // the exactly-one-candidate rule is what confirms the
        // locator on each exe before anything is written.
        private static PatchSite ItemCallSite()
        {
            var locator = new byte?[]
            {
                0x83, 0xC4, 0x04, 0x5D, 0xC2, 0x44, 0x00,
                0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC,
            };

            var original = new byte?[5 + locator.Length];
            original[0] = 0xE8;
            // original[1..4] stay wildcards: the rel32 target.
            Array.Copy(locator, 0, original, 5, locator.Length);

            var patched = new byte?[original.Length];
            patched[0] = 0xB8;
            patched[1] = 0x01;
            patched[2] = 0x00;
            patched[3] = 0x00;
            patched[4] = 0x00;

            var multitoolForm = new byte?[original.Length];
            for (int i = 0; i < 5; i++)
            {
                multitoolForm[i] = 0x90;
            }

            Array.Copy(locator, 0, multitoolForm, 5, locator.Length);

            return new PatchSite()
            {
                Name = "Item Validator Call",
                OriginalVariants = new[] { original },
                Patched = patched,
                AlternatePatchedForms = new[] { multitoolForm },
                RequiresRecordedOriginal = true,
            };
        }

        private static readonly PatchGroup _ItemGroup = new PatchGroup()
        {
            Name = "Items",
            Sites = new[]
            {
                ItemCallSite(),
            },
        };

        private static readonly PatchGroup[] _Groups = new[]
        {
            _WeaponGroup,
            _ItemGroup,
        };

        // ----------------------------------------------------------------
        // The Pre-Sequel profile (Phase 1)
        // ----------------------------------------------------------------

        // TPS weapons: the same ValidateWeaponDefinition idiom
        // with esi instead of edi, and each site carries its jump
        // displacement plus the shared tail (push eax; lea ecx,
        // [ebp-0x24]) that keeps the pattern unique. Patterns
        // verified against OpenBLCMM's published TPS Windows hex
        // edits (byte patterns are format facts; the patching
        // engine here is this editor's own). Only bytes 3 and 7
        // change, exactly like Borderlands 2.
        private static PatchSite TpsWeaponSite(string name, byte offset, byte displacement)
        {
            var strict = new byte?[]
            {
                0x83, 0x7E, offset, 0x00, 0x8D, 0x46, offset, 0x74,
                displacement, 0x50, 0x8D, 0x4D, 0xDC,
            };
            var loose = (byte?[])strict.Clone();
            loose[8] = null;

            var patched = new byte?[strict.Length];
            patched[3] = 0xFF;
            patched[7] = 0x75;

            return new PatchSite()
            {
                Name = name,
                OriginalVariants = new[] { strict, loose },
                Patched = patched,
            };
        }

        private static readonly PatchGroup _TpsWeaponGroup = new PatchGroup()
        {
            Name = "Weapons",
            Sites = new[]
            {
                TpsWeaponSite("Weapon Body", 0x10, 0x30),
                TpsWeaponSite("Weapon Grip", 0x14, 0x0D),
                TpsWeaponSite("Weapon Barrel", 0x18, 0x11),
                TpsWeaponSite("Weapon Sight", 0x1C, 0x11),
                TpsWeaponSite("Weapon Stock", 0x20, 0x11),
                TpsWeaponSite("Weapon Element", 0x24, 0x11),
                TpsWeaponSite("Weapon Accessory 1", 0x28, 0x11),
                TpsWeaponSite("Weapon Accessory 2", 0x2C, 0x11),
                TpsWeaponSite("Weapon Material", 0x30, 0x11),
            },
        };

        // TPS items use the shared _ItemGroup above: the item
        // call-site locator is one pattern for both games in
        // the Hex Multitool's library (see ItemCallSite), so
        // there is no second pattern set to maintain. The
        // exactly-one-candidate rule confirms the locator on
        // each real BorderlandsPreSequel.exe before patching;
        // when it does not resolve, patching refuses and the
        // read-only diagnostic reports what the scan found.

        private sealed class PatchProfile
        {
            public GameKind Game;
            public string DisplayName;
            public string ExeFileName;
            public string ProcessName;
            public int SteamAppId;
            public string SteamFolderName;
            public string EpicFolderName;
            public PatchGroup WeaponGroup;
            public PatchGroup ItemGroup;

            public PatchGroup[] Groups
            {
                get { return new[] { this.WeaponGroup, this.ItemGroup }; }
            }
        }

        private static readonly PatchProfile _Bl2Profile = new PatchProfile()
        {
            Game = GameKind.Borderlands2,
            DisplayName = "Borderlands 2",
            ExeFileName = "Borderlands2.exe",
            ProcessName = "Borderlands2",
            SteamAppId = 49520,
            SteamFolderName = "Borderlands 2",
            EpicFolderName = "Borderlands2",
            WeaponGroup = _WeaponGroup,
            ItemGroup = _ItemGroup,
        };

        private static readonly PatchProfile _TpsProfile = new PatchProfile()
        {
            Game = GameKind.PreSequel,
            DisplayName = "Borderlands: The Pre-Sequel",
            ExeFileName = "BorderlandsPreSequel.exe",
            ProcessName = "BorderlandsPreSequel",
            SteamAppId = 261640,
            SteamFolderName = "BorderlandsPreSequel",
            EpicFolderName = "BorderlandsPreSequel",
            WeaponGroup = _TpsWeaponGroup,
            ItemGroup = _ItemGroup,
        };

        private static PatchProfile ProfileFor(GameKind game)
        {
            return game == GameKind.PreSequel ? _TpsProfile : _Bl2Profile;
        }

        // ----------------------------------------------------------------
        // Finding the game
        // ----------------------------------------------------------------

        // Best-effort auto-detect: Steam (registry + libraryfolders),
        // Epic (launcher manifests), then the usual install folders.
        // Returns null when nothing is found — the user can Browse.
        public static string FindBorderlands2Exe()
        {
            return FindGameExe(GameKind.Borderlands2);
        }

        public static string FindGameExe(GameKind game)
        {
            foreach (var candidate in CandidateExePaths(ProfileFor(game)))
            {
                try
                {
                    if (File.Exists(candidate) == true)
                    {
                        return candidate;
                    }
                }
                catch
                {
                }
            }

            return null;
        }

        private static IEnumerable<string> CandidateExePaths(PatchProfile profile)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Steam's uninstall registry entry names the install
            // folder directly (the same key OpenBLCMM reads).
            foreach (var path in SteamUninstallCandidatePaths(profile))
            {
                if (seen.Add(path) == true)
                {
                    yield return path;
                }
            }

            // Steam libraries.
            foreach (var steamRoot in SteamRoots())
            {
                foreach (var library in SteamLibraries(steamRoot))
                {
                    var path = Path.Combine(
                        library,
                        "steamapps", "common", profile.SteamFolderName,
                        "Binaries", "Win32", profile.ExeFileName);
                    if (seen.Add(path) == true)
                    {
                        yield return path;
                    }
                }
            }

            // Epic Games Launcher manifests.
            foreach (var path in EpicCandidatePaths(profile))
            {
                if (seen.Add(path) == true)
                {
                    yield return path;
                }
            }

            // Usual fixed locations, as a last resort.
            var fixedPaths = new[]
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\" + profile.SteamFolderName + @"\Binaries\Win32\" + profile.ExeFileName,
                @"C:\Program Files\Steam\steamapps\common\" + profile.SteamFolderName + @"\Binaries\Win32\" + profile.ExeFileName,
                @"C:\Program Files\Epic Games\" + profile.EpicFolderName + @"\Binaries\Win32\" + profile.ExeFileName,
                @"C:\Program Files (x86)\Epic Games\" + profile.EpicFolderName + @"\Binaries\Win32\" + profile.ExeFileName,
            };
            foreach (var path in fixedPaths)
            {
                if (seen.Add(path) == true)
                {
                    yield return path;
                }
            }
        }

        // HKLM\...\Uninstall\Steam App 49520 → InstallLocation.
        private static IEnumerable<string> SteamUninstallCandidatePaths(PatchProfile profile)
        {
            var paths = new List<string>();
            var keyNames = new[]
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + profile.SteamAppId,
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + profile.SteamAppId,
            };

            foreach (var keyName in keyNames)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(keyName))
                    {
                        if (key == null)
                        {
                            continue;
                        }

                        var installLocation = key.GetValue("InstallLocation") as string;
                        if (string.IsNullOrEmpty(installLocation) == false)
                        {
                            paths.Add(Path.Combine(
                                installLocation, "Binaries", "Win32", profile.ExeFileName));
                        }
                    }
                }
                catch
                {
                }
            }

            return paths;
        }

        private static IEnumerable<string> SteamRoots()
        {
            var roots = new List<string>();

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (key != null)
                    {
                        var path = key.GetValue("SteamPath") as string;
                        if (string.IsNullOrEmpty(path) == false)
                        {
                            roots.Add(path.Replace('/', '\\'));
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                {
                    if (key != null)
                    {
                        var path = key.GetValue("InstallPath") as string;
                        if (string.IsNullOrEmpty(path) == false)
                        {
                            roots.Add(path);
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Valve\Steam"))
                {
                    if (key != null)
                    {
                        var path = key.GetValue("InstallPath") as string;
                        if (string.IsNullOrEmpty(path) == false)
                        {
                            roots.Add(path);
                        }
                    }
                }
            }
            catch
            {
            }

            return roots;
        }

        // The Steam root itself plus every library in
        // steamapps\libraryfolders.vdf.
        private static IEnumerable<string> SteamLibraries(string steamRoot)
        {
            var libraries = new List<string>();
            libraries.Add(steamRoot);

            try
            {
                var vdfPath = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdfPath) == true)
                {
                    var text = File.ReadAllText(vdfPath);
                    // libraryfolders.vdf lists each library as
                    // "path"  "D:\\SteamLibrary" — pull those values.
                    int index = 0;
                    while (true)
                    {
                        int keyIndex = text.IndexOf("\"path\"", index, StringComparison.OrdinalIgnoreCase);
                        if (keyIndex < 0)
                        {
                            break;
                        }

                        int valueStart = text.IndexOf('"', keyIndex + 6);
                        if (valueStart < 0)
                        {
                            break;
                        }

                        int valueEnd = text.IndexOf('"', valueStart + 1);
                        if (valueEnd < 0)
                        {
                            break;
                        }

                        var value = text.Substring(valueStart + 1, valueEnd - valueStart - 1)
                            .Replace("\\\\", "\\");
                        if (string.IsNullOrEmpty(value) == false)
                        {
                            libraries.Add(value);
                        }

                        index = valueEnd + 1;
                    }
                }
            }
            catch
            {
            }

            return libraries;
        }

        // Epic manifests are JSON .item files under
        // %ProgramData%\Epic\EpicGamesLauncher\Data\Manifests with an
        // InstallLocation per game. Pick the Borderlands 2 one.
        private static IEnumerable<string> EpicCandidatePaths(PatchProfile profile)
        {
            var paths = new List<string>();

            try
            {
                var programData = Environment.GetFolderPath(
                    Environment.SpecialFolder.CommonApplicationData);
                var manifestFolder = Path.Combine(
                    programData, "Epic", "EpicGamesLauncher", "Data", "Manifests");
                if (Directory.Exists(manifestFolder) == false)
                {
                    return paths;
                }

                foreach (var manifestPath in Directory.GetFiles(manifestFolder, "*.item"))
                {
                    try
                    {
                        var text = File.ReadAllText(manifestPath);
                        if (text.IndexOf("Borderlands", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            continue;
                        }

                        var installLocation = JsonStringValue(text, "InstallLocation");
                        if (string.IsNullOrEmpty(installLocation) == true)
                        {
                            continue;
                        }

                        paths.Add(Path.Combine(
                            installLocation, "Binaries", "Win32", profile.ExeFileName));
                        paths.Add(Path.Combine(
                            installLocation, profile.EpicFolderName, "Binaries", "Win32", profile.ExeFileName));
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            return paths;
        }

        // Minimal "key": "value" extraction for the Epic manifests —
        // enough for InstallLocation without a JSON dependency.
        private static string JsonStringValue(string text, string key)
        {
            var needle = "\"" + key + "\"";
            int keyIndex = text.IndexOf(needle, StringComparison.Ordinal);
            if (keyIndex < 0)
            {
                return null;
            }

            int colon = text.IndexOf(':', keyIndex + needle.Length);
            if (colon < 0)
            {
                return null;
            }

            int valueStart = text.IndexOf('"', colon);
            if (valueStart < 0)
            {
                return null;
            }

            var builder = new StringBuilder();
            for (int i = valueStart + 1; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < text.Length)
                {
                    builder.Append(text[i + 1]);
                    i++;
                    continue;
                }

                if (c == '"')
                {
                    return builder.ToString();
                }

                builder.Append(c);
            }

            return null;
        }

        // ----------------------------------------------------------------
        // Reading patch state
        // ----------------------------------------------------------------

        public static PatchState GetWeaponPatchState(string exePath)
        {
            return GetWeaponPatchState(exePath, GameKind.Borderlands2);
        }

        public static PatchState GetWeaponPatchState(string exePath, GameKind game)
        {
            return GetGroupState(exePath, ProfileFor(game).WeaponGroup);
        }

        public static PatchState GetItemPatchState(string exePath)
        {
            return GetItemPatchState(exePath, GameKind.Borderlands2);
        }

        public static PatchState GetItemPatchState(string exePath, GameKind game)
        {
            return GetGroupState(exePath, ProfileFor(game).ItemGroup);
        }

        private static PatchState GetGroupState(string exePath, PatchGroup group)
        {
            if (group.IsCovered == false)
            {
                return PatchState.NotCovered;
            }

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                return PatchState.ExeMissing;
            }

            byte[] bytes;
            try
            {
                bytes = ReadExeBytes(exePath);
            }
            catch
            {
                return PatchState.Unreadable;
            }

            return GetGroupStateFromBytes(bytes, group);
        }

        private static PatchState GetGroupStateFromBytes(byte[] bytes, PatchGroup group)
        {
            if (group.IsCovered == false)
            {
                return PatchState.NotCovered;
            }

            bool anyOriginal = false;
            bool anyPatched = false;
            bool anyMissing = false;

            foreach (var site in group.Sites)
            {
                int originalOffset = ResolveSite(bytes, site, false);
                int patchedOffset = ResolveSite(bytes, site, true);

                if (originalOffset == -2 || patchedOffset == -2)
                {
                    return PatchState.Ambiguous;
                }

                if (originalOffset >= 0 && patchedOffset >= 0)
                {
                    return PatchState.Ambiguous;
                }

                if (originalOffset >= 0)
                {
                    anyOriginal = true;
                }
                else if (patchedOffset >= 0)
                {
                    anyPatched = true;
                }
                else
                {
                    anyMissing = true;
                }
            }

            if (anyOriginal == true && anyPatched == true)
            {
                // Some sites patched, some not — a half-patched exe
                // (another tool, or an interrupted write). Treat as
                // ambiguous: restore is the safe move.
                return PatchState.Ambiguous;
            }

            if (anyMissing == true)
            {
                // At least one site matches neither form: this
                // build's code differs from the known patterns.
                // Refuse rather than patch a subset.
                return PatchState.UnknownBuild;
            }

            if (anyPatched == true)
            {
                return PatchState.Disabled;
            }

            if (anyOriginal == true)
            {
                return PatchState.Enabled;
            }

            return PatchState.UnknownBuild;
        }

        // Session caches for the Custom Items hybrid notes:
        // detection reads the exe once per group, then remembers.
        // Invalidated whenever this editor patches or restores.
        private static readonly Dictionary<GameKind, bool> _WeaponDisabledCache =
            new Dictionary<GameKind, bool>();
        private static readonly Dictionary<GameKind, bool> _ItemDisabledCache =
            new Dictionary<GameKind, bool>();

        // True when the sanity check for that kind of gear is off
        // in this PC's game exe (patched bytes present). Used by
        // the hybrid notes: a weapon hybrid only needs the weapon
        // check off, an item hybrid only the item check.
        public static bool IsSanityCheckDisabledFor(bool weapon)
        {
            return IsSanityCheckDisabledFor(weapon, GameModules.Current.Kind);
        }

        public static bool IsSanityCheckDisabledFor(bool weapon, GameKind game)
        {
            var cache = weapon == true ? _WeaponDisabledCache : _ItemDisabledCache;
            bool cached;
            if (cache.TryGetValue(game, out cached) == true)
            {
                return cached;
            }

            bool disabled = false;
            try
            {
                var exePath = SettingsViewModel.CurrentGameExePath(game);
                if (string.IsNullOrEmpty(exePath) == true ||
                    File.Exists(exePath) == false)
                {
                    exePath = FindGameExe(game);
                }

                if (string.IsNullOrEmpty(exePath) == false)
                {
                    var state = weapon == true
                        ? GetWeaponPatchState(exePath, game)
                        : GetItemPatchState(exePath, game);
                    disabled = state == PatchState.Disabled;
                }
            }
            catch
            {
                disabled = false;
            }

            cache[game] = disabled;
            return disabled;
        }

        private static void InvalidateSanityCaches()
        {
            _WeaponDisabledCache.Clear();
            _ItemDisabledCache.Clear();
        }

        // ----------------------------------------------------------------
        // Item diagnostic (read-only)
        // ----------------------------------------------------------------

        // Scans the exe for the item validator call site: every
        // match of the 15-byte epilogue locator, classified by
        // the five bytes before it. This writes nothing — it is
        // the evidence trail when an exe build does not resolve
        // cleanly (unknown or ambiguous), so the locator can be
        // checked against that build. Returns a human-readable
        // report; candidateCount counts call-site candidates
        // (original or patched form).
        public static string RunItemDiagnostic(string exePath, out int candidateCount)
        {
            return RunItemDiagnostic(exePath, GameKind.Borderlands2, out candidateCount);
        }

        public static string RunItemDiagnostic(string exePath, GameKind game, out int candidateCount)
        {
            candidateCount = 0;
            var report = new StringBuilder();
            report.AppendLine("Game Patches item diagnostic (read-only scan, nothing written)");
            report.AppendLine("exe: " + exePath);

            byte[] bytes;
            try
            {
                bytes = ReadExeBytes(exePath);
            }
            catch (Exception ex)
            {
                report.AppendLine("could not read exe: " + ex.Message);
                return report.ToString();
            }

            report.AppendLine("exe size: " + bytes.Length + " bytes");
            report.AppendLine("game: " + ProfileFor(game).DisplayName);

            // The item bypass locates one call site: five call
            // bytes followed by the 15-byte epilogue locator
            // (add esp, 4 / pop ebp / ret 0x44 / int3 padding).
            // List every locator match and classify the five
            // bytes before it. Patching needs exactly one
            // candidate in either the original (E8 call) or a
            // patched (mov eax, 1 / five NOPs) form. Both games
            // share this locator, so the scan is the same scan.
            var site = ProfileFor(game).ItemGroup.Sites[0];
            var locator = new byte?[15];
            Array.Copy(site.OriginalVariants[0], 5, locator, 0, 15);
            var locatorMatches = FindPattern(bytes, locator);
            report.AppendLine("item call locator matches: " + locatorMatches.Count);

            foreach (var match in locatorMatches)
            {
                int callOffset = match - 5;
                if (callOffset < 0)
                {
                    report.AppendLine(string.Format(
                        "  locator at 0x{0:X} (no room for a call before it)", match));
                    continue;
                }

                var callBytes = new byte[5];
                Array.Copy(bytes, callOffset, callBytes, 0, 5);
                string form;
                if (callBytes[0] == 0xE8)
                {
                    form = "original call (sanity check on)";
                    candidateCount++;
                }
                else if (callBytes[0] == 0xB8 && callBytes[1] == 0x01 &&
                    callBytes[2] == 0x00 && callBytes[3] == 0x00 &&
                    callBytes[4] == 0x00)
                {
                    form = "patched by this editor (mov eax, 1)";
                    candidateCount++;
                }
                else if (callBytes[0] == 0x90 && callBytes[1] == 0x90 &&
                    callBytes[2] == 0x90 && callBytes[3] == 0x90 &&
                    callBytes[4] == 0x90)
                {
                    form = "patched with NOPs (Hex Multitool form)";
                    candidateCount++;
                }
                else
                {
                    form = "not a call site";
                }

                report.AppendLine(string.Format(
                    "  call site at 0x{0:X}: {1} — {2}",
                    callOffset, BytesToHex(callBytes), form));
            }

            report.AppendLine("call-site candidates: " + candidateCount +
                " (patching requires exactly one)");
            report.AppendLine(
                "Zero candidates = this build's item validator call does not match the known locator. More than one = the locator is not unique on this build. Either way nothing is written; send this report to Aurora so the pattern can be checked for this build.");

            if (game == GameKind.PreSequel && candidateCount != 1)
            {
                // The shared locator did not resolve on this
                // Pre-Sequel exe: append the generic idiom scan
                // so the report still carries evidence about
                // where this build's item validator lives.
                AppendTpsItemIdiomScan(bytes, report);
            }

            return report.ToString();
        }


        // Extra evidence for a Pre-Sequel exe where the shared
        // item locator did not resolve to exactly one call
        // site: every cmp [reg+off],0 / lea / je site (the
        // idiom the weapon check uses), across registers and
        // part-field offsets, with the known TPS weapon sites
        // (esi family) marked as the anchor. Read-only; if the
        // item validator's call site ever moves in a future
        // build, this scan is the evidence for finding it.
        private static void AppendTpsItemIdiomScan(
            byte[] bytes, StringBuilder report)
        {
            report.AppendLine("additional scan — validator idiom sites (cmp [reg+off],0 / lea / je):");
            int idiomCandidates = 0;

            var weaponOffsets = new List<int>();
            foreach (var site in _TpsWeaponGroup.Sites)
            {
                int offset = ResolveSite(bytes, site, false);
                if (offset < 0)
                {
                    offset = ResolveSite(bytes, site, true);
                }

                if (offset >= 0)
                {
                    weaponOffsets.Add(offset);
                }
            }

            report.AppendLine("known weapon sites found: " + weaponOffsets.Count +
                " of " + _TpsWeaponGroup.Sites.Length + " (the anchor — these are the weapon check)");

            // cmp dword ptr [reg+off], 0 ; lea eax, [reg+off] ; je
            // ModRM reg field selects the base register; the lea
            // always loads eax. Scan the plausible part-field
            // offsets (0x08..0x40 step 4).
            var familyNames = new[] { "eax", "ecx", "edx", "ebx", "esi", "edi" };
            var familyCodes = new byte[] { 0x78, 0x79, 0x7A, 0x7B, 0x7E, 0x7F };
            var leaCodes = new byte[] { 0x40, 0x41, 0x42, 0x43, 0x46, 0x47 };
            for (int f = 0; f < familyNames.Length; f++)
            {
                for (int off = 0x08; off <= 0x40; off += 4)
                {
                    var pattern = new byte?[]
                    {
                        0x83, familyCodes[f], (byte)off, 0x00,
                        0x8D, leaCodes[f], (byte)off, 0x74,
                    };
                    foreach (var match in FindPattern(bytes, pattern))
                    {
                        bool isWeaponSite = familyNames[f] == "esi" &&
                            weaponOffsets.Contains(match);
                        report.AppendLine(string.Format(
                            "  candidate at 0x{0:X}: [{1}+0x{2:X2}]{3}",
                            match, familyNames[f], off,
                            isWeaponSite == true ? " [known weapon site]" : ""));
                        if (isWeaponSite == false)
                        {
                            idiomCandidates++;
                        }
                    }
                }
            }

            report.AppendLine("non-weapon idiom candidates: " + idiomCandidates);
            report.AppendLine(
                "These are candidate item-validator sites on this build. Nothing is written; send this report to Aurora so the item pattern can be checked for this build.");
        }

        // ----------------------------------------------------------------
        // Patching
        // ----------------------------------------------------------------

        public static PatchResult DisableSanityCheck(string exePath)
        {
            return DisableSanityCheck(exePath, GameKind.Borderlands2);
        }

        public static PatchResult DisableSanityCheck(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (GameRunningCheck.IsGameRunning(profile.ProcessName) == true)
            {
                result.Message = profile.DisplayName + " is still running. Quit the game first — patching a running game exe is not safe.";
                return result;
            }

            byte[] original;
            try
            {
                original = ReadExeBytes(exePath);
            }
            catch (Exception ex)
            {
                result.Message = profile.ExeFileName + " could not be read: " + ex.Message;
                return result;
            }

            // Every covered group must resolve cleanly: Enabled
            // (patch it) or Disabled (already off, skip it).
            // Anything else refuses the whole patch.
            var groupsToPatch = new List<PatchGroup>();
            var alreadyOff = new List<string>();
            foreach (var group in profile.Groups)
            {
                if (group.IsCovered == false)
                {
                    continue;
                }

                var state = GetGroupStateFromBytes(original, group);
                if (state == PatchState.Disabled)
                {
                    alreadyOff.Add(group.Name);
                    continue;
                }

                if (state != PatchState.Enabled)
                {
                    result.Message = group.Name + ": " + StateRefusalMessage(state);
                    return result;
                }

                groupsToPatch.Add(group);
            }

            if (groupsToPatch.Count == 0)
            {
                result.Success = true;
                result.Message = "The sanity check is already disabled in this exe. Nothing to do.";
                return result;
            }

            // Locate every site and build the patched image in memory.
            // Sites whose original bytes cannot be rebuilt from the
            // pattern (the item call) have their original segment
            // captured for the patch record.
            var patched = (byte[])original.Clone();
            var ranges = new List<int[]>();
            var recordedSites = new List<RecordedSite>();
            foreach (var group in groupsToPatch)
            {
                foreach (var site in group.Sites)
                {
                    int offset = ResolveSite(original, site, false);
                    if (offset < 0)
                    {
                        result.Message = group.Name + ": " + StateRefusalMessage(
                            offset == -1 ? PatchState.UnknownBuild : PatchState.Ambiguous);
                        return result;
                    }

                    if (site.RequiresRecordedOriginal == true)
                    {
                        var segment = new byte[site.Patched.Length];
                        Array.Copy(original, offset, segment, 0, segment.Length);
                        recordedSites.Add(new RecordedSite()
                        {
                            SiteName = site.Name,
                            Offset = offset,
                            OriginalBytes = segment,
                        });
                    }

                    for (int i = 0; i < site.Patched.Length; i++)
                    {
                        if (site.Patched[i].HasValue == true &&
                            patched[offset + i] != site.Patched[i].Value)
                        {
                            patched[offset + i] = site.Patched[i].Value;
                            ranges.Add(new[] { offset + i, 1 });
                        }
                    }
                }
            }

            // Backup first. No backup, no patch.
            string backupPath;
            string backupError;
            if (TryCreateBackup(exePath, original, out backupPath, out backupError) == false)
            {
                result.Message = "A backup of " + profile.ExeFileName + " could not be written, so nothing was patched. " + backupError;
                return result;
            }

            result.BackupPath = backupPath;

            // Write only the changed bytes, in place.
            try
            {
                using (var stream = new FileStream(
                    exePath, FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    foreach (var range in ranges)
                    {
                        stream.Seek(range[0], SeekOrigin.Begin);
                        stream.Write(patched, range[0], range[1]);
                    }

                    stream.Flush();
                }
            }
            catch (Exception ex)
            {
                RestoreFromBackupFile(exePath, backupPath);
                result.Message = "Writing the patch failed (" + ex.Message + "). The original exe was restored from the backup.";
                return result;
            }

            // Verify: re-read and compare against the expected image.
            string verifyError;
            if (VerifyPatched(exePath, patched, out verifyError) == false)
            {
                RestoreFromBackupFile(exePath, backupPath);
                result.Message = "The patch did not verify (" + verifyError + "). The original exe was restored from the backup.";
                return result;
            }

            // The patch verified: record the original bytes of any
            // recorded-original sites so the no-backup reverse
            // restore can put the exact call back. A record that
            // fails to save does not fail the patch — the backup
            // restore path still covers undo — but it is noted.
            string recordNote = "";
            if (recordedSites.Count > 0)
            {
                if (SavePatchRecord(exePath, original.Length, recordedSites) == false)
                {
                    recordNote = "\n\nNote: the patch record for the item call could not be saved, so undoing this patch needs the backup above (or Steam's verify) rather than the reverse-patch path.";
                }
            }

            InvalidateSanityCaches();
            result.Success = true;
            var patchedNames = new List<string>();
            foreach (var group in groupsToPatch)
            {
                patchedNames.Add(group.Name);
            }

            result.Message = "Sanity check disabled for: " + string.Join(", ", patchedNames.ToArray()) +
                ". Hybrid and modded gear of those kinds will now survive loading in game." +
                "\n\nBackup of the original exe:\n" + backupPath +
                "\n\nUse \"Restore original\" in Settings → Game Patches to undo this at any time." +
                recordNote;
            return result;
        }

        public static PatchResult RestoreOriginal(string exePath)
        {
            return RestoreOriginal(exePath, GameKind.Borderlands2);
        }

        public static PatchResult RestoreOriginal(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (GameRunningCheck.IsGameRunning(profile.ProcessName) == true)
            {
                result.Message = "Borderlands 2 is still running. Quit the game first, then restore.";
                return result;
            }

            var backupPath = FindNewestBackup(exePath);
            if (backupPath != null)
            {
                byte[] backupBytes;
                try
                {
                    backupBytes = File.ReadAllBytes(backupPath);
                }
                catch (Exception ex)
                {
                    result.Message = "The backup could not be read: " + ex.Message;
                    return result;
                }

                // The backup must itself be a recognized exe: every
                // covered group in a known state. Refuse a backup
                // that matches nothing we recognize.
                foreach (var group in profile.Groups)
                {
                    if (group.IsCovered == false)
                    {
                        continue;
                    }

                    var backupState = GetGroupStateFromBytes(backupBytes, group);
                    if (backupState == PatchState.UnknownBuild ||
                        backupState == PatchState.Ambiguous)
                    {
                        result.Message = "The newest backup (" + backupPath + ") does not match a recognized " + profile.ExeFileName + " build, so it was not restored. Nothing was changed.";
                        return result;
                    }
                }

                try
                {
                    File.Copy(backupPath, exePath, true);
                }
                catch (Exception ex)
                {
                    result.Message = "Restoring failed: " + ex.Message;
                    return result;
                }

                // Verify byte-identity with the backup.
                try
                {
                    var restored = ReadExeBytes(exePath);
                    if (BytesEqual(restored, backupBytes) == false)
                    {
                        result.Message = "The restore did not verify byte-for-byte. The backup is still at:\n" + backupPath + "\n\nCopy it over " + profile.ExeFileName + " by hand to finish the restore.";
                        return result;
                    }
                }
                catch (Exception ex)
                {
                    result.Message = "The restore could not be verified: " + ex.Message + "\n\nThe backup is still at:\n" + backupPath;
                    return result;
                }

                DeletePatchRecord(exePath);
                InvalidateSanityCaches();
                result.Success = true;
                result.BackupPath = backupPath;
                result.Message = "Original " + profile.ExeFileName + " restored from backup. The sanity check is back on.\n\nBackup used:\n" + backupPath;
                return result;
            }

            // No backup: reverse the patch bytes instead, after
            // backing up the current (patched) exe.
            byte[] current;
            try
            {
                current = ReadExeBytes(exePath);
            }
            catch (Exception ex)
            {
                result.Message = profile.ExeFileName + " could not be read: " + ex.Message;
                return result;
            }

            var groupsToReverse = new List<PatchGroup>();
            foreach (var group in profile.Groups)
            {
                if (group.IsCovered == false)
                {
                    continue;
                }

                var state = GetGroupStateFromBytes(current, group);
                if (state == PatchState.Enabled)
                {
                    continue;
                }

                if (state != PatchState.Disabled)
                {
                    result.Message = group.Name + ": " + StateRefusalMessage(state);
                    return result;
                }

                groupsToReverse.Add(group);
            }

            if (groupsToReverse.Count == 0)
            {
                result.Success = true;
                result.Message = "This exe already has the sanity check on. Nothing to restore.";
                return result;
            }

            // Sites whose original bytes come from the patch record
            // (the item call) need a valid record before anything
            // is written. Without one — patched by another tool, or
            // the record is gone — reversing would mean guessing a
            // call target, so refuse and point at the safe routes.
            var patchRecord = LoadPatchRecord(exePath);
            foreach (var group in groupsToReverse)
            {
                foreach (var site in group.Sites)
                {
                    if (site.RequiresRecordedOriginal == false)
                    {
                        continue;
                    }

                    if (FindRecordedSite(patchRecord, current, site) == null)
                    {
                        result.Message = group.Name + ": this exe's item call was patched without a patch record this editor can use (another tool may have patched it), so the original call bytes cannot be rebuilt safely. Nothing was changed.\n\nTo restore the item sanity check, either restore a backup of the exe or use Steam's \"verify integrity of game files\" — both put the original exe back.";
                        return result;
                    }
                }
            }

            string newBackupPath;
            string backupError;
            if (TryCreateBackup(exePath, current, out newBackupPath, out backupError) == false)
            {
                result.Message = "A backup of the current exe could not be written, so nothing was changed. " + backupError;
                return result;
            }

            result.BackupPath = newBackupPath;

            var restoredBytes = (byte[])current.Clone();
            var ranges = new List<int[]>();
            foreach (var group in groupsToReverse)
            {
                foreach (var site in group.Sites)
                {
                    int offset = ResolveSite(current, site, true);
                    if (offset < 0)
                    {
                        result.Message = group.Name + ": " + StateRefusalMessage(
                            offset == -1 ? PatchState.UnknownBuild : PatchState.Ambiguous);
                        return result;
                    }

                    // Reverse: recorded-original sites take their
                    // bytes from the patch record; other sites use
                    // the strictest variant's fixed bytes at the
                    // patched positions.
                    if (site.RequiresRecordedOriginal == true)
                    {
                        var recorded = FindRecordedSite(patchRecord, current, site);
                        for (int i = 0; i < site.Patched.Length; i++)
                        {
                            if (site.Patched[i].HasValue == true &&
                                restoredBytes[offset + i] != recorded.OriginalBytes[i])
                            {
                                restoredBytes[offset + i] = recorded.OriginalBytes[i];
                                ranges.Add(new[] { offset + i, 1 });
                            }
                        }

                        continue;
                    }

                    var strictest = site.OriginalVariants[0];
                    for (int i = 0; i < site.Patched.Length; i++)
                    {
                        if (site.Patched[i].HasValue == true &&
                            strictest[i].HasValue == true &&
                            restoredBytes[offset + i] != strictest[i].Value)
                        {
                            restoredBytes[offset + i] = strictest[i].Value;
                            ranges.Add(new[] { offset + i, 1 });
                        }
                    }
                }
            }

            try
            {
                using (var stream = new FileStream(
                    exePath, FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    foreach (var range in ranges)
                    {
                        stream.Seek(range[0], SeekOrigin.Begin);
                        stream.Write(restoredBytes, range[0], range[1]);
                    }

                    stream.Flush();
                }
            }
            catch (Exception ex)
            {
                RestoreFromBackupFile(exePath, newBackupPath);
                result.Message = "Reversing the patch failed (" + ex.Message + "). The exe was put back as it was.";
                return result;
            }

            string verifyError;
            bool statesOk = VerifyPatched(exePath, restoredBytes, out verifyError);
            if (statesOk == true)
            {
                foreach (var group in groupsToReverse)
                {
                    if (GetGroupState(exePath, group) != PatchState.Enabled)
                    {
                        statesOk = false;
                        verifyError = group.Name + " did not return to the enabled state";
                        break;
                    }
                }
            }

            if (statesOk == false)
            {
                RestoreFromBackupFile(exePath, newBackupPath);
                result.Message = "The reverse patch did not verify (" + (verifyError ?? "state check failed") + "). The exe was put back as it was.";
                return result;
            }

            DeletePatchRecord(exePath);
            InvalidateSanityCaches();
            result.Success = true;
            result.Message = "Sanity check restored (patch bytes reversed — no earlier backup was found). The patched exe was backed up first:\n" + newBackupPath;
            return result;
        }

        private static string StateRefusalMessage(PatchState state)
        {
            switch (state)
            {
                case PatchState.UnknownBuild:
                    return "This game exe does not match any build the editor knows how to patch, so nothing was changed. This can happen with a new game update — the editor needs updated patch data for it.";
                case PatchState.Ambiguous:
                    return "The patch pattern matched this exe in more than one place, so patching would be a guess. Nothing was changed.";
                case PatchState.Unreadable:
                    return "The game exe could not be read. Nothing was changed.";
                default:
                    return "This game exe cannot be patched safely. Nothing was changed.";
            }
        }


        // ----------------------------------------------------------------
        // Patch record (original bytes for recorded-original sites)
        // ----------------------------------------------------------------

        // The item call's rel32 target differs per game build, so
        // patching records the exact original segment here. The
        // record lives in the AppData game-backups folder, keyed
        // by exe file name, and is only trusted when it still
        // lines up with the exe on disk: same exe length, the
        // recorded offset still resolves as the patched form, and
        // the recorded bytes still match the original pattern.
        private sealed class RecordedSite
        {
            public string SiteName;
            public int Offset;
            public byte[] OriginalBytes;
        }

        private sealed class PatchRecord
        {
            public int ExeLength;
            public List<RecordedSite> Sites = new List<RecordedSite>();
        }

        private static string PatchRecordPath(string exePath)
        {
            try
            {
                var folder = AppPaths.GameBackupsFolder;
                if (folder == null)
                {
                    return null;
                }

                return Path.Combine(
                    folder, Path.GetFileName(exePath) + ".tjpatch-record.txt");
            }
            catch
            {
                return null;
            }
        }

        private static bool SavePatchRecord(
            string exePath, int exeLength, List<RecordedSite> sites)
        {
            try
            {
                var path = PatchRecordPath(exePath);
                if (path == null)
                {
                    return false;
                }

                var builder = new StringBuilder();
                builder.AppendLine("TJ Ritz's Borderlands Save Editor — game patch record");
                builder.AppendLine("exe=" + Path.GetFileName(exePath));
                builder.AppendLine("exeLength=" + exeLength);
                foreach (var site in sites)
                {
                    builder.AppendLine("site=" + site.SiteName);
                    builder.AppendLine("offset=" + site.Offset);
                    builder.AppendLine("original=" + BytesToHex(site.OriginalBytes));
                }

                File.WriteAllText(path, builder.ToString());

                // Read it back: a record that does not parse is no
                // record at all.
                var loaded = LoadPatchRecord(exePath);
                return loaded != null && loaded.Sites.Count == sites.Count;
            }
            catch
            {
                return false;
            }
        }

        private static PatchRecord LoadPatchRecord(string exePath)
        {
            try
            {
                var path = PatchRecordPath(exePath);
                if (path == null || File.Exists(path) == false)
                {
                    return null;
                }

                var record = new PatchRecord();
                RecordedSite current = null;
                foreach (var rawLine in File.ReadAllLines(path))
                {
                    var line = rawLine.Trim();
                    int equals = line.IndexOf('=');
                    if (equals <= 0)
                    {
                        continue;
                    }

                    var key = line.Substring(0, equals);
                    var value = line.Substring(equals + 1);
                    if (key == "exeLength")
                    {
                        int length;
                        if (int.TryParse(value, out length) == true)
                        {
                            record.ExeLength = length;
                        }
                    }
                    else if (key == "site")
                    {
                        current = new RecordedSite() { SiteName = value };
                        record.Sites.Add(current);
                    }
                    else if (key == "offset" && current != null)
                    {
                        int offset;
                        if (int.TryParse(value, out offset) == true)
                        {
                            current.Offset = offset;
                        }
                    }
                    else if (key == "original" && current != null)
                    {
                        current.OriginalBytes = HexToBytes(value);
                    }
                }

                return record.Sites.Count > 0 ? record : null;
            }
            catch
            {
                return null;
            }
        }

        private static void DeletePatchRecord(string exePath)
        {
            try
            {
                var path = PatchRecordPath(exePath);
                if (path != null && File.Exists(path) == true)
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        // The recorded site for this patch site, but only when it
        // still describes the exe bytes in hand: same length, the
        // recorded offset is where the patched form resolves, and
        // the recorded bytes match the original pattern there.
        private static RecordedSite FindRecordedSite(
            PatchRecord record, byte[] bytes, PatchSite site)
        {
            if (record == null || bytes == null)
            {
                return null;
            }

            if (record.ExeLength != 0 && record.ExeLength != bytes.Length)
            {
                return null;
            }

            foreach (var recorded in record.Sites)
            {
                if (recorded.SiteName != site.Name ||
                    recorded.OriginalBytes == null ||
                    recorded.OriginalBytes.Length != site.Patched.Length ||
                    recorded.Offset < 0 ||
                    recorded.Offset + site.Patched.Length > bytes.Length)
                {
                    continue;
                }

                if (ResolveSite(bytes, site, true) != recorded.Offset)
                {
                    continue;
                }

                bool matchesOriginal = true;
                var variant = site.OriginalVariants[0];
                for (int i = 0; i < variant.Length; i++)
                {
                    if (variant[i].HasValue == true &&
                        recorded.OriginalBytes[i] != variant[i].Value)
                    {
                        matchesOriginal = false;
                        break;
                    }
                }

                if (matchesOriginal == true)
                {
                    return recorded;
                }
            }

            return null;
        }

        private static string BytesToHex(byte[] bytes)
        {
            var builder = new StringBuilder();
            foreach (var b in bytes)
            {
                builder.Append(b.ToString("X2"));
            }

            return builder.ToString();
        }

        private static byte[] HexToBytes(string hex)
        {
            if (hex == null || (hex.Length & 1) != 0)
            {
                return null;
            }

            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                int hi = HexDigit(hex[i * 2]);
                int lo = HexDigit(hex[i * 2 + 1]);
                if (hi < 0 || lo < 0)
                {
                    return null;
                }

                bytes[i] = (byte)((hi << 4) | lo);
            }

            return bytes;
        }

        private static int HexDigit(char c)
        {
            if (c >= '0' && c <= '9')
            {
                return c - '0';
            }

            if (c >= 'A' && c <= 'F')
            {
                return c - 'A' + 10;
            }

            if (c >= 'a' && c <= 'f')
            {
                return c - 'a' + 10;
            }

            return -1;
        }

        // ----------------------------------------------------------------
        // Backups
        // ----------------------------------------------------------------

        private const string _BackupMarker = ".tjbackup-";

        // Writes a timestamped backup next to the exe, plus a second
        // copy in the AppData data folder (game-backups). At least
        // one must succeed and verify byte-identical to the
        // original bytes. Returns the path of the beside-exe backup
        // when it exists, else the AppData one.
        private static bool TryCreateBackup(
            string exePath, byte[] originalBytes,
            out string backupPath, out string error)
        {
            backupPath = null;
            error = null;

            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var exeFolder = Path.GetDirectoryName(exePath);
            var exeName = Path.GetFileName(exePath);
            var errors = new List<string>();

            string besidePath = null;
            try
            {
                besidePath = Path.Combine(exeFolder, exeName + _BackupMarker + stamp);
                File.WriteAllBytes(besidePath, originalBytes);
                var readBack = File.ReadAllBytes(besidePath);
                if (BytesEqual(readBack, originalBytes) == false)
                {
                    errors.Add("the backup next to the exe did not verify");
                    besidePath = null;
                }
            }
            catch (Exception ex)
            {
                errors.Add("backup next to the exe failed: " + ex.Message);
                besidePath = null;
            }

            string appDataPath = null;
            try
            {
                var folder = AppPaths.GameBackupsFolder;
                if (folder != null)
                {
                    appDataPath = Path.Combine(folder, exeName + _BackupMarker + stamp);
                    File.WriteAllBytes(appDataPath, originalBytes);
                    var readBack = File.ReadAllBytes(appDataPath);
                    if (BytesEqual(readBack, originalBytes) == false)
                    {
                        errors.Add("the AppData backup did not verify");
                        appDataPath = null;
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add("AppData backup failed: " + ex.Message);
                appDataPath = null;
            }

            backupPath = besidePath ?? appDataPath;
            if (backupPath == null)
            {
                error = string.Join("; ", errors.ToArray());
                return false;
            }

            return true;
        }

        // Newest backup for this exe: beside the exe first (by
        // timestamp in the name), then the AppData folder.
        public static string FindNewestBackup(string exePath)
        {
            if (string.IsNullOrEmpty(exePath) == true)
            {
                return null;
            }

            var exeName = Path.GetFileName(exePath);
            var candidates = new List<string>();

            try
            {
                var exeFolder = Path.GetDirectoryName(exePath);
                if (Directory.Exists(exeFolder) == true)
                {
                    candidates.AddRange(Directory.GetFiles(
                        exeFolder, exeName + _BackupMarker + "*"));
                }
            }
            catch
            {
            }

            try
            {
                var folder = AppPaths.GameBackupsFolder;
                if (folder != null && Directory.Exists(folder) == true)
                {
                    candidates.AddRange(Directory.GetFiles(
                        folder, exeName + _BackupMarker + "*"));
                }
            }
            catch
            {
            }

            string newest = null;
            foreach (var candidate in candidates)
            {
                if (newest == null ||
                    string.Compare(
                        Path.GetFileName(candidate),
                        Path.GetFileName(newest),
                        StringComparison.Ordinal) > 0)
                {
                    newest = candidate;
                }
            }

            return newest;
        }

        private static bool RestoreFromBackupFile(string exePath, string backupPath)
        {
            try
            {
                if (backupPath != null && File.Exists(backupPath) == true)
                {
                    File.Copy(backupPath, exePath, true);
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        // ----------------------------------------------------------------
        // Byte helpers
        // ----------------------------------------------------------------

        private static byte[] ReadExeBytes(string exePath)
        {
            // ReadWrite share so a running game does not block the
            // state check (patching itself refuses while running).
            using (var stream = new FileStream(
                exePath, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            {
                var bytes = new byte[stream.Length];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int read = stream.Read(bytes, offset, bytes.Length - offset);
                    if (read <= 0)
                    {
                        break;
                    }

                    offset += read;
                }

                return bytes;
            }
        }

        // All offsets where the pattern matches (wildcards = null).
        private static List<int> FindPattern(byte[] bytes, byte?[] pattern)
        {
            var matches = new List<int>();
            if (pattern == null || pattern.Length == 0 ||
                bytes.Length < pattern.Length)
            {
                return matches;
            }

            // Anchor on the first non-wildcard byte for speed.
            int anchor = 0;
            while (anchor < pattern.Length && pattern[anchor].HasValue == false)
            {
                anchor++;
            }

            if (anchor >= pattern.Length)
            {
                return matches;
            }

            byte anchorByte = pattern[anchor].Value;
            int lastStart = bytes.Length - pattern.Length;

            // Jump between anchor-byte occurrences instead of
            // testing every offset — the exe is tens of MB and
            // state checks run at Settings startup.
            int searchFrom = anchor;
            while (searchFrom < bytes.Length)
            {
                int anchorPos = Array.IndexOf(
                    bytes, anchorByte, searchFrom, bytes.Length - searchFrom);
                if (anchorPos < 0)
                {
                    break;
                }

                int start = anchorPos - anchor;
                if (start > lastStart)
                {
                    break;
                }

                bool match = true;
                for (int i = 0; i < pattern.Length; i++)
                {
                    if (pattern[i].HasValue == true &&
                        bytes[start + i] != pattern[i].Value)
                    {
                        match = false;
                        break;
                    }
                }

                if (match == true)
                {
                    matches.Add(start);
                }

                searchFrom = anchorPos + 1;
            }

            return matches;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        // The file on disk must equal the expected image, which
        // itself differs from the pre-patch bytes only inside the
        // patch ranges (guaranteed by construction).
        private static bool VerifyPatched(
            string exePath, byte[] expected, out string error)
        {
            error = null;

            byte[] actual;
            try
            {
                actual = ReadExeBytes(exePath);
            }
            catch (Exception ex)
            {
                error = "re-read failed: " + ex.Message;
                return false;
            }

            if (actual.Length != expected.Length)
            {
                error = "file length changed";
                return false;
            }

            for (int i = 0; i < actual.Length; i++)
            {
                if (actual[i] != expected[i])
                {
                    error = "byte at offset " + i + " is not what was written";
                    return false;
                }
            }

            return true;
        }
    }
}
