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
//
// The console card (added with the Multitool absorption) turns
// on the in-game console for both games: the `set` command
// enabled, the auto-`say` prefix removed, and the console key
// written to WillowInput.ini. Console patterns are credited in
// the Multitool to Shadowevil1996; the full pattern inventory
// (anchors, version tables, quirks) is in
// multitool-patterns-full.md in the project notes. The
// standalone Assault on Dragon Keep game is never targeted by
// the console patches — the `set` edit breaks it — so console
// patching refuses exes it positively identifies as that game.
//
// The array-limit card (Multitool absorption, step 2)
// removes the 100-entry cap the game puts on console
// arrays: past 100 entries a dump is truncated and a
// warning prints, which breaks large text mods. Two sites
// (the cap compare and the warning branch) are patched
// with the modern byte forms OpenBLCMM documents; the Hex
// Multitool still ships the older single-byte forms, which
// this editor recognizes as "removed (old-style)" and
// upgrades on enable — the old message form still prints
// the warning at exactly 100 entries. Patterns and the
// old/modern distinction are from multitool-patterns-full.md
// §5 in the project notes.
//
// The currency-cap and backpack/bank cards (Multitool
// absorption, step 3) are value patches: an anchor pattern
// locates a constant table in the exe, and Int32 caps /
// space counts are read and written at fixed offsets from
// it. The same discipline applies — the anchor must match
// exactly once and every current value must look sane
// before anything is written — plus a value record next to
// the backups remembers the numbers that were there before
// this editor first changed them, so Restore writes those
// exact numbers back. Anchors and offsets are from
// multitool-patterns-full.md §7-§8. Two Multitool quirks
// are deliberately not copied: its pre-UHD Pre-Sequel
// currency read/write offsets disagree, so that one build
// is left uncovered rather than guessed at, and its vault
// space readback truncates to a byte, where this editor
// reads the full Int32 it wrote.
//
// The max-level card (Multitool absorption, step 4 — the
// last one) raises the level cap past the stock 80
// (Borderlands 2) / 70 (The Pre-Sequel). The cap is
// computed in two places that must agree — a base-cap
// call replaced with a constant, and one DLC-cap global
// raised so the DLC sum reaches the same number — plus
// an enemy-scaling clamp that stops enemies scaling past
// the cap, and a vestigial base-50 byte that is verified
// but never changes value. Every site is resolved by
// pattern with a pre-image strong enough to refuse a
// wrong build: the base-cap call must land on the game's
// own "return 50" function, and the scaling global's
// neighbours must still sum to the stock cap. Derivations
// were settled against real exes by disassembly (the
// Multitool's own sources disagreed on two of them; the
// code structure decided). Patterns and restore tables
// are from multitool-patterns-full.md §6; the level-key
// location is credited there to Shadowevil1996.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveEdit.Games;

namespace TJ.Borderlands.SaveEdit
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

            // Set when a BL1 patch switch was refused
            // because the patch.txt beside the exe is
            // foreign: the caller offers the adoption
            // dialog and retries with adoptForeign.
            public bool NeedsAdoption;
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

            // The older patched form of this site, as a mask
            // like Patched (null entries keep the variant's
            // byte): the Hex Multitool's single-byte array-limit
            // forms, where this editor writes OpenBLCMM's modern
            // bytes. A site found in its legacy form counts as
            // patched, but enabling upgrades it to the modern
            // form and the state rows say "old-style". Null when
            // the site has no legacy form.
            public byte?[] LegacyPatched;

            // True when the original bytes cannot be rebuilt
            // from the pattern alone (the item call's rel32
            // target differs per game build). Patching records
            // the original bytes in a patch record next to the
            // backups; the no-backup reverse restore uses that
            // record and refuses without it, rather than writing
            // a guessed call target.
            public bool RequiresRecordedOriginal;

            // Optional per-variant exe-version gates, parallel
            // to OriginalVariants (null = every variant applies
            // to every version). A variant is skipped when the
            // exe version falls outside its [min, max] range.
            // The console `say` site needs this: its patch
            // mechanism changed with the UHD update, and the
            // pre-UHD anchor could false-match on a UHD exe
            // (the Hex Multitool selects the mechanism by exe
            // version the same way). All variants of a site
            // share one length and one patch window, so the
            // Patched mask lines up whichever variant matched.
            public int[] VariantMinVersions;
            public int[] VariantMaxVersions;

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

            // The pattern that matches the legacy patched form:
            // legacy bytes where LegacyPatched sets them, the
            // variant's bytes (or wildcards) elsewhere.
            public byte?[] LegacyVariant(byte?[] originalVariant)
            {
                var pattern = new byte?[originalVariant.Length];
                for (int i = 0; i < pattern.Length; i++)
                {
                    pattern[i] = this.LegacyPatched[i].HasValue == true
                        ? this.LegacyPatched[i]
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

        // Which form a site was found in. Stock is the
        // unpatched bytes; Patched is this editor's form (or
        // an equivalent alternate another tool writes);
        // LegacyPatched is an older tool's form this editor
        // upgrades on enable.
        private enum SiteForm
        {
            Stock,
            Patched,
            LegacyPatched,
            Unknown,
            Ambiguous,
        }

        // Resolves one form of a site against the exe bytes.
        // Returns the match offset, or -1 (not found) / -2
        // (ambiguous). version is the exe's version-enum
        // value (see GetExeVersion); variants gated outside
        // it are skipped.
        private static int ResolveSiteForm(
            byte[] bytes, PatchSite site, int version, SiteForm form)
        {
            for (int v = 0; v < site.OriginalVariants.Length; v++)
            {
                if (site.VariantMinVersions != null &&
                    version < site.VariantMinVersions[v])
                {
                    continue;
                }

                if (site.VariantMaxVersions != null &&
                    version > site.VariantMaxVersions[v])
                {
                    continue;
                }

                var variant = site.OriginalVariants[v];
                var patterns = new List<byte?[]>();
                if (form == SiteForm.Patched)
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
                else if (form == SiteForm.LegacyPatched)
                {
                    if (site.LegacyPatched != null)
                    {
                        patterns.Add(site.LegacyVariant(variant));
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

        // Resolves a site against the exe bytes. Returns the
        // match offset, or -1 (not found) / -2 (ambiguous).
        // patchedForm selects which form to look for; the
        // patched search also matches legacy forms, so a
        // site patched the old way still reads as patched
        // (ClassifySite tells the forms apart where the
        // distinction matters).
        private static int ResolveSite(
            byte[] bytes, PatchSite site, bool patchedForm, int version)
        {
            if (patchedForm == false)
            {
                return ResolveSiteForm(bytes, site, version, SiteForm.Stock);
            }

            int offset = ResolveSiteForm(bytes, site, version, SiteForm.Patched);
            if (offset != -1)
            {
                return offset;
            }

            return ResolveSiteForm(bytes, site, version, SiteForm.LegacyPatched);
        }

        // Classifies a site: which form its bytes are in.
        // More than one form matching (or any form matching
        // twice) is Ambiguous — patching refuses rather than
        // guessing which site is real.
        private static SiteForm ClassifySite(
            byte[] bytes, PatchSite site, int version, out int offset)
        {
            int stock = ResolveSiteForm(bytes, site, version, SiteForm.Stock);
            int patched = ResolveSiteForm(bytes, site, version, SiteForm.Patched);
            int legacy = ResolveSiteForm(bytes, site, version, SiteForm.LegacyPatched);

            if (stock == -2 || patched == -2 || legacy == -2)
            {
                offset = -1;
                return SiteForm.Ambiguous;
            }

            int found = 0;
            if (stock >= 0)
            {
                found++;
            }

            if (patched >= 0)
            {
                found++;
            }

            if (legacy >= 0)
            {
                found++;
            }

            if (found > 1)
            {
                offset = -1;
                return SiteForm.Ambiguous;
            }

            if (stock >= 0)
            {
                offset = stock;
                return SiteForm.Stock;
            }

            if (patched >= 0)
            {
                offset = patched;
                return SiteForm.Patched;
            }

            if (legacy >= 0)
            {
                offset = legacy;
                return SiteForm.LegacyPatched;
            }

            offset = -1;
            return SiteForm.Unknown;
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
        // legality test never runs. Only the compare immediate
        // and the jump opcode change.
        //
        // The 8-byte core idiom is NOT unique in the exe: the
        // Stock core (off 0x20) occurs at three other places
        // and the Material core (off 0x30) at one other place
        // in the verified Borderlands2.exe. An earlier form
        // of this site carried a loose variant (core +
        // wildcard displacement) as a fallback, and that
        // fallback poisoned classification of an already-
        // patched exe: the stock search missed the real
        // (patched) site, fell through to the loose variant,
        // matched the stray copies, and the whole weapons
        // group read "unknown — matched more than once" on
        // an exe whose weapons patch was correctly in place
        // (Terry's Dec 6, 2026 field report: items OFF,
        // weapons unknown, backup from the successful patch
        // beside the exe).
        //
        // Both variants are therefore anchored in the code
        // that surrounds every real site — the part-load
        // call before it (lea ecx, [ebp-x] / mov byte
        // [ebp-4], 1 / call) and the validation call after
        // it (push eax / lea ecx, [ebp-0x24] / call) — so a
        // stray copy of the bare idiom can never match:
        //   full:  prefix + core + tail (26 bytes)
        //   tail:  core + tail, prefix wildcarded (26 bytes)
        // The jump displacement is wildcarded in both (it
        // differs per slot and build: 0x30 Body, 0x0D Grip,
        // 0x11 the rest on the verified build); the anchors
        // carry the uniqueness. Verified against the real
        // Borderlands2.exe: every site matches exactly once
        // stock, exactly once in patched form after patching,
        // and zero times in stock form after patching.
        private static PatchSite WeaponSite(string name, byte offset, bool needsDisplacement)
        {
            // needsDisplacement is kept in the signature for
            // call-site stability; the anchored variants
            // wildcard the displacement for every slot.
            var full = new byte?[]
            {
                // lea ecx, [ebp-x]; mov byte ptr [ebp-4], 1; call rel32
                0x8D, 0x4D, null, 0xC6, 0x45, 0xFC, 0x01, 0xE8,
                null, null, null, null,
                // cmp dword ptr [edi+off], 0; lea eax, [edi+off]; je disp
                0x83, 0x7F, offset, 0x00, 0x8D, 0x47, offset, 0x74, null,
                // push eax; lea ecx, [ebp-0x24]; call
                0x50, 0x8D, 0x4D, 0xDC, 0xE8,
            };
            var tail = new byte?[full.Length];
            Array.Copy(full, 12, tail, 12, full.Length - 12);

            var patched = new byte?[full.Length];
            patched[15] = 0xFF;
            patched[19] = 0x75;

            return new PatchSite()
            {
                Name = name,
                OriginalVariants = new[] { full, tail },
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
        // with esi instead of edi. Patterns verified against
        // OpenBLCMM's published TPS Windows hex edits (byte
        // patterns are format facts; the patching engine here
        // is this editor's own). Only the compare immediate
        // and the jump opcode change, exactly like Borderlands 2.
        //
        // The bare idiom is not unique here either — every
        // slot's core occurs once more elsewhere in the
        // verified BorderlandsPreSequel.exe — so, to the same
        // standard as Borderlands 2, both variants are
        // anchored in the surrounding code (the part-load
        // call before the site, the validation call after
        // it) and the jump displacement is wildcarded: the
        // anchors carry the uniqueness, stray copies of the
        // bare idiom match neither variant, and a patched
        // exe classifies cleanly instead of falling through
        // to a loose search that can match strays.
        private static PatchSite TpsWeaponSite(string name, byte offset, byte displacement)
        {
            // displacement is kept in the signature for
            // call-site stability; the anchored variants
            // wildcard it (0x30 Body, 0x0D Grip, 0x11 the
            // rest on the verified build).
            var full = new byte?[]
            {
                // lea ecx, [ebp-x]; mov byte ptr [ebp-4], 1; call rel32
                0x8D, 0x4D, null, 0xC6, 0x45, 0xFC, 0x01, 0xE8,
                null, null, null, null,
                // cmp dword ptr [esi+off], 0; lea eax, [esi+off]; je disp
                0x83, 0x7E, offset, 0x00, 0x8D, 0x46, offset, 0x74, null,
                // push eax; lea ecx, [ebp-0x24]
                0x50, 0x8D, 0x4D, 0xDC,
            };
            var tail = new byte?[full.Length];
            Array.Copy(full, 12, tail, 12, full.Length - 12);

            var patched = new byte?[full.Length];
            patched[15] = 0xFF;
            patched[19] = 0x75;

            return new PatchSite()
            {
                Name = name,
                OriginalVariants = new[] { full, tail },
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

        // ----------------------------------------------------------------
        // The console card (Multitool absorption)
        // ----------------------------------------------------------------

        // The in-game console needs two exe edits plus a config
        // key (the key lives in WillowInput.ini, handled further
        // down — it is not a byte patch):
        //
        //   * `set` command enable. Stock, the console's `set`
        //     command is compiled out by a test: add esp, 0xC /
        //     test eax, eax / jne ... — the patch flips the
        //     test's second byte C0 -> FF (test eax, edi in
        //     encoding terms; in practice it makes the branch
        //     always fall through to the `set` handler). One
        //     byte changes. Patterns verified from the Hex
        //     Multitool's library (SetCommandWildcard /
        //     SetCommandByte; console patterns credited there
        //     to Shadowevil1996). This edit is what lets text
        //     mods run in game.
        //
        //   * auto-`say` removal. Stock, console input that is
        //     not a known command gets prefixed with "say " and
        //     sent as chat text. The prefix is a UTF-16 string
        //     ("say " = 73 00 61 00 79 00 20 00) inside a longer
        //     console string; zeroing its first six bytes
        //     removes the prefix while leaving the space. The
        //     string layout changed with the UHD update, so
        //     the site carries a UHD+ variant and a pre-UHD
        //     variant, selected by exe version exactly like
        //     the Multitool selects its mechanism. Restore
        //     writes the correct stock bytes (73 00 61 00
        //     79 00) — the Multitool has a restore quirk that
        //     writes "s9y" on one path; not copied here.
        //
        // Both sites follow the sanity discipline: exactly one
        // match per site with the stock bytes as the pre-image,
        // or nothing is written. Unlike the sanity groups, the
        // console sites resolve per site — an exe with `set`
        // already enabled by another tool still gets its `say`
        // prefix removed (and vice versa).
        //
        // The standalone Assault on Dragon Keep game must never
        // get the `set` edit (it breaks that game); console
        // patching refuses exes identified as that standalone
        // (see IsDragonKeepStandalone).

        // `set` site, Borderlands 2. Strict variant: the
        // Multitool's 12-byte byte-form anchor followed by the
        // 8-byte site. Loose variant: the site alone, padded
        // with leading wildcards so both variants share the
        // patch byte at index 16. Only byte 16 changes
        // (C0 -> FF). The anchor's push immediate (bytes
        // 2-5) and call displacement (bytes 8-11) are
        // build-specific — an absolute string address and a
        // call target — so they are wildcarded: the literal
        // anchor matched no real exe (verified against a
        // 1.0.257.2863302 build, where the plain variant
        // carried the site), while the wildcarded anchor
        // matches exactly once.
        private static PatchSite Bl2SetCommandSite()
        {
            var anchored = new byte?[]
            {
                0xFF, 0x68, null, null, null, null, 0x51, 0xE8,
                null, null, null, null,
                0x83, 0xC4, 0x0C, 0x85, 0xC0, 0x75, 0x1A, 0x6A,
            };
            var plain = new byte?[anchored.Length];
            var site = new byte?[]
            {
                0x83, 0xC4, 0x0C, 0x85, 0xC0, 0x75, 0x1A, 0x6A,
            };
            Array.Copy(site, 0, plain, 12, site.Length);

            var patched = new byte?[anchored.Length];
            patched[16] = 0xFF;

            return new PatchSite()
            {
                Name = "Console Set Command",
                OriginalVariants = new[] { anchored, plain },
                Patched = patched,
            };
        }

        // `set` site, The Pre-Sequel. Same test, one byte
        // longer (the site ends 6A 01). The Multitool's TPS
        // byte-form anchor is 16 bytes and already ends with
        // the site's first four bytes, so the strict variant
        // is anchor + site[4..8]. Patch byte at index 16.
        // The anchor's push immediate and call displacement
        // drift between builds exactly like Borderlands 2's,
        // so bytes 2-5 and 8-11 are wildcarded (the literal
        // anchor matched no real exe; the wildcarded one
        // matches exactly once).
        private static PatchSite TpsSetCommandSite()
        {
            var anchored = new byte?[]
            {
                0xFF, 0x68, null, null, null, null, 0x51, 0xE8,
                null, null, null, null, 0x83, 0xC4, 0x0C, 0x85,
                0xC0, 0x75, 0x1A, 0x6A, 0x01,
            };
            var plain = new byte?[anchored.Length];
            var site = new byte?[]
            {
                0x83, 0xC4, 0x0C, 0x85, 0xC0, 0x75, 0x1A, 0x6A, 0x01,
            };
            Array.Copy(site, 0, plain, 12, site.Length);

            var patched = new byte?[anchored.Length];
            patched[16] = 0xFF;

            return new PatchSite()
            {
                Name = "Console Set Command",
                OriginalVariants = new[] { anchored, plain },
                Patched = patched,
            };
        }

        // The stock "say" window shared by every say variant:
        // UTF-16 s, a, y (the trailing space pair stays).
        private static readonly byte[] _SayWindowStock =
            new byte[] { 0x73, 0x00, 0x61, 0x00, 0x79, 0x00 };

        // `say` site builder. Both variants are 33 bytes with
        // the six-byte window at index 16, so one Patched mask
        // serves both. The UHD+ variant is the documented
        // string pattern (UTF-16 tail of "…aw [GT]" + "say " +
        // "msg ") with the window written as its literal stock
        // bytes instead of the Multitool's wildcards — the
        // pre-image check is the point. The pre-UHD variant is
        // game-specific (see the two builders below).
        private static PatchSite SaySite(byte?[] preUhdVariant)
        {
            var uhd = new byte?[]
            {
                0x61, 0x00, 0x77, 0x00, 0x20, 0x00, 0x5B, 0x00,
                0x47, 0x00, 0x54, 0x00, 0x5D, 0x00, 0x00, 0x00,
                0x73, 0x00, 0x61, 0x00, 0x79, 0x00,
                0x20, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x6D, 0x73, 0x67, 0x20,
                null,
            };

            var patched = new byte?[uhd.Length];
            for (int i = 0; i < _SayWindowStock.Length; i++)
            {
                patched[16 + i] = 0x00;
            }

            return new PatchSite()
            {
                Name = "Console Say Prefix",
                OriginalVariants = new[] { uhd, preUhdVariant },
                Patched = patched,
                VariantMinVersions = new[] { 2, int.MinValue },
                VariantMaxVersions = new[] { int.MaxValue, 1 },
            };
        }

        // Pre-UHD Borderlands 2: the Multitool anchors on the
        // ASCII tail "ionTime\0" and patches six bytes at
        // anchor+8. The variant pads eight wildcards in front
        // so the window lands at index 16 like the UHD+ form;
        // the fixed content is the anchor plus the literal
        // stock window (the pre-image check).
        private static PatchSite Bl2SaySite()
        {
            var preUhd = new byte?[33];
            var anchor = new byte?[]
            {
                0x69, 0x6F, 0x6E, 0x54, 0x69, 0x6D, 0x65, 0x00,
            };
            Array.Copy(anchor, 0, preUhd, 8, anchor.Length);
            for (int i = 0; i < _SayWindowStock.Length; i++)
            {
                preUhd[16 + i] = _SayWindowStock[i];
            }

            return SaySite(preUhd);
        }

        // Pre-UHD Pre-Sequel: the Multitool anchors on the
        // bytes after the window (space pair, padding, "Poly")
        // and patches six bytes at anchor-5 — the window's
        // last byte is the anchor's first. The variant writes
        // the whole stock sequence: window, then the anchor
        // tail. Sixteen leading wildcards put the window at
        // index 16.
        private static PatchSite TpsSaySite()
        {
            var preUhd = new byte?[33];
            for (int i = 0; i < _SayWindowStock.Length; i++)
            {
                preUhd[16 + i] = _SayWindowStock[i];
            }

            var tail = new byte?[]
            {
                0x20, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x50, 0x6F, 0x6C, 0x79,
            };
            Array.Copy(tail, 0, preUhd, 22, tail.Length);

            return SaySite(preUhd);
        }

        // The Multitool's Pre-Sequel patch list removes `say`
        // at a code site instead of the string: the five bytes
        // before this pattern become push 0 + NOPs
        // (6A 00 90 90 90). This editor patches the string
        // form for both games (same end state, and the string
        // restore bytes are known exactly), but recognizes
        // the code form as "already removed" so an exe patched
        // that way is not patched twice or misreported. The
        // code form's stock bytes are a build-specific push
        // immediate, so it is never reversed here — restore
        // says so and points at the backup / Steam verify.
        private static readonly byte?[] _TpsSayCodePatchedPattern =
            new byte?[]
            {
                0x6A, 0x00, 0x90, 0x90, 0x90,
                0x8D, 0x4D, 0x98, null, null, null, null, null,
                0x8D, 0x4D, 0xD4, 0x51,
            };

        private static readonly PatchGroup _Bl2ConsoleGroup = new PatchGroup()
        {
            Name = "Console",
            Sites = new[]
            {
                Bl2SetCommandSite(),
                Bl2SaySite(),
            },
        };

        private static readonly PatchGroup _TpsConsoleGroup = new PatchGroup()
        {
            Name = "Console",
            Sites = new[]
            {
                TpsSetCommandSite(),
                TpsSaySite(),
            },
        };

        // ----------------------------------------------------------------
        // The array-limit card (Multitool absorption, step 2)
        // ----------------------------------------------------------------

        // The game caps console arrays at 100 entries: a dump
        // past 100 is truncated and a warning prints, which
        // breaks large text mods. Two sites lift the cap:
        //
        //   * the limit site: the `jle` guarding the cap,
        //     right before the cmp-100 anchor. Stock 7E (jle)
        //     becomes EB (jmp) so the cap path is always
        //     skipped.
        //   * the message site: the branch that prints the
        //     truncation warning. Borderlands 2 jumps over
        //     it with a six-byte EB 7F + NOPs; The Pre-Sequel
        //     flips its jl to jmp with one byte.
        //
        // The Hex Multitool still writes the older forms
        // (limit 7E -> 75, BL2 message 8C -> 85): jne instead
        // of jmp, which still conditions on the compare — the
        // old message form prints the warning at exactly 100
        // entries. This editor writes the modern forms
        // OpenBLCMM documents and recognizes the old ones as
        // legacy (see PatchSite.LegacyPatched): enabling
        // upgrades them, restoring writes stock bytes either
        // way. Patterns verified from the Multitool's library
        // (c0dycode; its pattern set credited there to
        // TechnoJackers) and OpenBLCMM's hex dictionary —
        // multitool-patterns-full.md §5 in the project notes.
        // Byte patterns are format facts; the patching engine
        // here is this editor's own.

        // The limit site, shared by both games: the patch
        // byte is the jle immediately before the cmp-100
        // anchor. Only byte 0 changes (7E -> EB; the
        // Multitool's legacy form writes 75).
        private static PatchSite ArrayLimitSite()
        {
            var original = new byte?[]
            {
                0x7E, 0x05, 0xB9, 0x64, 0x00, 0x00, 0x00,
                0x3B, 0xF9, 0x0F, 0x8D,
            };

            var patched = new byte?[original.Length];
            patched[0] = 0xEB;

            var legacy = new byte?[original.Length];
            legacy[0] = 0x75;

            return new PatchSite()
            {
                Name = "Array Limit",
                OriginalVariants = new[] { original },
                Patched = patched,
                LegacyPatched = legacy,
            };
        }

        private static readonly PatchSite _ArrayLimitSite = ArrayLimitSite();

        // The stock warning-branch window shared by both
        // Borderlands 2 message variants: jl +0x7B as a
        // six-byte near jump (0F 8C 7B 00 00 00). The modern
        // form replaces all six bytes; the legacy form only
        // flips 8C -> 85.
        private static readonly byte[] _Bl2ArrayMessageStock =
            new byte[] { 0x0F, 0x8C, 0x7B, 0x00, 0x00, 0x00 };

        // Borderlands 2 message site. Both variants are 23
        // bytes with the six-byte window at index 6. The UHD+
        // variant is the documented wildcard form (cmp eax,
        // 100, the window, then the dump code) with the
        // window written as its literal stock bytes — the
        // pre-image check is the point; the stack
        // displacement stays wildcarded. The pre-UHD variant
        // is the Multitool's byte-pattern form (literal
        // displacement), padded with leading wildcards so
        // the window lands at index 6 like the UHD+ form.
        // Version-gated like the console say site: the
        // mechanism's surroundings changed with UHD.
        private static PatchSite Bl2ArrayMessageSite()
        {
            var uhd = new byte?[]
            {
                0x8B, 0x40, 0x04, 0x83, 0xF8, 0x64,
                0x0F, 0x8C, 0x7B, 0x00, 0x00, 0x00,
                0x8B, 0x8D, null, null, null, null,
                0x83, 0xC0, 0x9D, 0x50, 0x68,
            };

            var preUhd = new byte?[uhd.Length];
            for (int i = 0; i < _Bl2ArrayMessageStock.Length; i++)
            {
                preUhd[6 + i] = _Bl2ArrayMessageStock[i];
            }

            var tail = new byte?[]
            {
                0x8B, 0x8D, 0x9C, 0xEE, 0xFF, 0xFF,
                0x83, 0xC0, 0x9D, 0x50,
            };
            Array.Copy(tail, 0, preUhd, 12, tail.Length);

            var patched = new byte?[uhd.Length];
            var modern = new byte[] { 0xEB, 0x7F, 0x90, 0x90, 0x90, 0x90 };
            for (int i = 0; i < modern.Length; i++)
            {
                patched[6 + i] = modern[i];
            }

            var legacy = new byte?[uhd.Length];
            legacy[7] = 0x85;

            return new PatchSite()
            {
                Name = "Array Limit Message",
                OriginalVariants = new[] { uhd, preUhd },
                Patched = patched,
                LegacyPatched = legacy,
                VariantMinVersions = new[] { 2, int.MinValue },
                VariantMaxVersions = new[] { int.MaxValue, 1 },
            };
        }

        // The Pre-Sequel message site: one byte (the jl
        // before the dump code) flips 7C -> EB. The strict
        // variant is the documented wildcard form (cmp eax,
        // 100, the branch, then the dump code) with the
        // displacement wildcarded; the loose variant is the
        // Multitool's byte-pattern form (literal
        // displacement), padded so the branch byte stays at
        // index 6. The legacy form writes 75 (jne) — the
        // original BLCMM-era edit; the Multitool already
        // writes the modern EB here.
        private static PatchSite TpsArrayMessageSite()
        {
            var strict = new byte?[]
            {
                0x8B, 0x40, 0x04, 0x83, 0xF8, 0x64,
                0x7C, 0x7B, 0x8B, 0x8D, null, null, null, null,
                0x83, 0xC0, 0x9D, 0x50, 0x68,
            };

            var loose = new byte?[strict.Length];
            var site = new byte?[]
            {
                0x7C, 0x7B, 0x8B, 0x8D, 0x94, 0xEE, 0xFF, 0xFF,
            };
            Array.Copy(site, 0, loose, 6, site.Length);

            var patched = new byte?[strict.Length];
            patched[6] = 0xEB;

            var legacy = new byte?[strict.Length];
            legacy[6] = 0x75;

            return new PatchSite()
            {
                Name = "Array Limit Message",
                OriginalVariants = new[] { strict, loose },
                Patched = patched,
                LegacyPatched = legacy,
            };
        }

        private static readonly PatchGroup _Bl2ArrayLimitGroup = new PatchGroup()
        {
            Name = "Array Limit",
            Sites = new[]
            {
                _ArrayLimitSite,
                Bl2ArrayMessageSite(),
            },
        };

        private static readonly PatchGroup _TpsArrayLimitGroup = new PatchGroup()
        {
            Name = "Array Limit",
            Sites = new[]
            {
                _ArrayLimitSite,
                TpsArrayMessageSite(),
            },
        };

        // ----------------------------------------------------------------
        // Infinite ammo: ammo pools never decrease
        // ----------------------------------------------------------------

        // How ammo works in both games (settled against the
        // real exes by disassembly): every ammo type is a
        // resource pool whose current value is the total
        // ammo carried (clip + reserve). Firing lowers the
        // pool through the pool's SetCurrentValue — the one
        // choke point every pool change funnels through —
        // and lowers the weapon's clip count from script.
        // The clip count is script-side, so no exe byte can
        // stop it counting down; what the exe CAN stop is
        // the pool going down. With the pool pinned, the
        // clip still cycles, but every reload refills it
        // from a reserve that never empties.
        //
        // The patch: SetCurrentValue's clamp block (the
        // min/max clamp every new pool value passes) is
        // diverted through a short routine parked in int3
        // padding between two functions. The routine
        // checks the pool's vtable: ammo pools
        // (UAmmoResourcePool — grenades included, they are
        // an ammo pool) get new = max(new, current) before
        // the stock clamp runs, so their value can rise
        // but never fall. Health, shield, oxygen and
        // experience pools keep the stock clamp untouched.
        //
        // Two sites per game: the clamp block (its first
        // instruction becomes a jump to the routine) and
        // the padding cave (context bytes around the int3
        // run anchor it; the routine is written into the
        // run). The jump displacements are baked into the
        // patched bytes, so the sites are only valid at
        // the verified distance apart — the state check
        // measures that distance and refuses any exe where
        // it differs, exactly like a pattern mismatch.
        // Patterns verified exactly-once against real
        // Borderlands2.exe / BorderlandsPreSequel.exe
        // builds; the analysis is the editor's own (no
        // multitool pattern exists for this).

        // Borderlands 2 clamp site: the SetCurrentValue
        // clamp block with its surroundings. The patch
        // replaces the block's first instruction
        // (movss xmm1, [esi+0x44], at index 26) with a
        // jump to the cave routine; the routine replays
        // that instruction and jumps back to index 31.
        private static PatchSite Bl2InfiniteAmmoClampSite()
        {
            var original = new byte?[]
            {
                0xF3, 0x0F, 0x11, 0x8E, 0xE4, 0x00, 0x00, 0x00,
                0x0F, 0x57, 0xC9, 0xF3, 0x0F, 0x10, 0xCA, 0xF3,
                0x0F, 0x2C, 0xC9, 0x0F, 0x57, 0xD2, 0xF3, 0x0F,
                0x2A, 0xD1, 0xF3, 0x0F, 0x10, 0x4E, 0x44, 0x0F,
                0x2F, 0xCB, 0x76, 0x07, 0xF3, 0x0F, 0x11, 0x4E,
                0x6C, 0xEB, 0x17, 0x0F, 0x2F, 0xC8, 0x76, 0x05,
                0x0F, 0x28, 0xC1, 0xEB, 0x08, 0x0F, 0x2F, 0xD0,
                0x77, 0x03, 0x0F, 0x28, 0xC2, 0xF3, 0x0F, 0x11,
                0x46, 0x6C,
            };

            var patched = new byte?[original.Length];
            var jump = new byte[] { 0xE9, 0x21, 0x36, 0xFD, 0xFF };
            for (int i = 0; i < jump.Length; i++)
            {
                patched[26 + i] = jump[i];
            }

            return new PatchSite()
            {
                Name = "Infinite Ammo Clamp",
                OriginalVariants = new[] { original },
                Patched = patched,
            };
        }

        // The Pre-Sequel clamp site: the same clamp block
        // (the Pre-Sequel's SetCurrentValue carries one
        // extra instruction before it, so the block's
        // first instruction sits at index 30).
        private static PatchSite TpsInfiniteAmmoClampSite()
        {
            var original = new byte?[]
            {
                0xF3, 0x0F, 0x5C, 0xC8, 0xF3, 0x0F, 0x11, 0x8E,
                0xE4, 0x00, 0x00, 0x00, 0x0F, 0x57, 0xC9, 0xF3,
                0x0F, 0x10, 0xCA, 0xF3, 0x0F, 0x2C, 0xC9, 0x0F,
                0x57, 0xD2, 0xF3, 0x0F, 0x2A, 0xD1, 0xF3, 0x0F,
                0x10, 0x4E, 0x44, 0x0F, 0x2F, 0xCB, 0x76, 0x07,
                0xF3, 0x0F, 0x11, 0x4E, 0x6C, 0xEB, 0x17, 0x0F,
                0x2F, 0xC8, 0x76, 0x05, 0x0F, 0x28, 0xC1, 0xEB,
                0x08, 0x0F, 0x2F, 0xD0, 0x77, 0x03, 0x0F, 0x28,
                0xC2, 0xF3, 0x0F, 0x11, 0x46, 0x6C,
            };

            var patched = new byte?[original.Length];
            var jump = new byte[] { 0xE9, 0xC7, 0x56, 0x06, 0x00 };
            for (int i = 0; i < jump.Length; i++)
            {
                patched[30 + i] = jump[i];
            }

            return new PatchSite()
            {
                Name = "Infinite Ammo Clamp",
                OriginalVariants = new[] { original },
                Patched = patched,
            };
        }

        // A cave site: an int3 padding run between two
        // functions, anchored by the bytes on both sides
        // so the pattern matches exactly once. The patch
        // writes the routine into the start of the run;
        // restore writes the int3 bytes back.
        private static PatchSite InfiniteAmmoCaveSite(
            byte[] before, int caveLength, byte[] after, byte[] code)
        {
            var original = new byte?[before.Length + caveLength + after.Length];
            for (int i = 0; i < before.Length; i++)
            {
                original[i] = before[i];
            }

            for (int i = 0; i < caveLength; i++)
            {
                original[before.Length + i] = 0xCC;
            }

            for (int i = 0; i < after.Length; i++)
            {
                original[before.Length + caveLength + i] = after[i];
            }

            var patched = new byte?[original.Length];
            for (int i = 0; i < code.Length; i++)
            {
                patched[before.Length + i] = code[i];
            }

            return new PatchSite()
            {
                Name = "Infinite Ammo Routine",
                OriginalVariants = new[] { original },
                Patched = patched,
            };
        }

        // The cave routine, same shape in both games:
        //   cmp dword ptr [esi], <ammo pool vtable>
        //   jne replay
        //   movss xmm1, [esi+0x6c]   ; current pool value
        //   maxss xmm0, xmm1         ; new = max(new, current)
        // replay:
        //   movss xmm1, [esi+0x44]   ; the displaced instruction
        //   jmp back into the clamp block
        // Only the vtable address and the jump-back
        // displacement differ per game.
        private static PatchSite Bl2InfiniteAmmoCaveSite()
        {
            return InfiniteAmmoCaveSite(
                new byte[]
                {
                    0x01, 0x8B, 0x01, 0x8B, 0x50, 0x0C, 0x56, 0xFF,
                    0xD2, 0x8B, 0xC6, 0x5E, 0x5D, 0xC2, 0x04, 0x00,
                },
                75,
                new byte[]
                {
                    0x53, 0x8B, 0xDC, 0x83, 0xEC, 0x08, 0x83, 0xE4,
                    0xF0, 0x83, 0xC4, 0x04, 0x55, 0x8B, 0x6B, 0x04,
                },
                new byte[]
                {
                    0x81, 0x3E, 0x08, 0x65, 0x8C, 0x01, 0x75, 0x09,
                    0xF3, 0x0F, 0x10, 0x4E, 0x6C, 0xF3, 0x0F, 0x5F,
                    0xC1, 0xF3, 0x0F, 0x10, 0x4E, 0x44, 0xE9, 0xC4,
                    0xC9, 0x02, 0x00,
                });
        }

        private static PatchSite TpsInfiniteAmmoCaveSite()
        {
            return InfiniteAmmoCaveSite(
                new byte[]
                {
                    0x8B, 0xCE, 0xE8, 0x0E, 0x5C, 0x85, 0xFF, 0xC7,
                    0x06, 0x50, 0xE7, 0x64, 0x01, 0x5E, 0x5D, 0xC3,
                },
                53,
                new byte[]
                {
                    0x55, 0x8B, 0xEC, 0x53, 0x8B, 0xD9, 0x83, 0x7B,
                    0x08, 0x00, 0xF3, 0x0F, 0x10, 0x43, 0x04, 0xF3,
                },
                new byte[]
                {
                    0x81, 0x3E, 0x68, 0x3F, 0x7A, 0x01, 0x75, 0x09,
                    0xF3, 0x0F, 0x10, 0x4E, 0x6C, 0xF3, 0x0F, 0x5F,
                    0xC1, 0xF3, 0x0F, 0x10, 0x4E, 0x44, 0xE9, 0x1E,
                    0xA9, 0xF9, 0xFF,
                });
        }

        private static readonly PatchGroup _Bl2InfiniteAmmoGroup = new PatchGroup()
        {
            Name = "Infinite Ammo",
            Sites = new[]
            {
                Bl2InfiniteAmmoClampSite(),
                Bl2InfiniteAmmoCaveSite(),
            },
        };

        private static readonly PatchGroup _TpsInfiniteAmmoGroup = new PatchGroup()
        {
            Name = "Infinite Ammo",
            Sites = new[]
            {
                TpsInfiniteAmmoClampSite(),
                TpsInfiniteAmmoCaveSite(),
            },
        };

        // ----------------------------------------------------------------
        // Value patches: currency caps + backpack/vault space
        // ----------------------------------------------------------------

        // One number inside a value table: an Int32 (or a
        // single trigger byte) at a fixed offset from the
        // anchor match. StockValue is the number a stock exe
        // holds; MinValue/MaxValue bound what the card will
        // write; the Sanity range is the wider plausibility
        // window a current value must fall in before the
        // table is trusted at all (another tool may already
        // have raised it).
        private sealed class ValueSlot
        {
            public string Name;
            public int OffsetFromAnchor;
            public int Size;
            public int StockValue;
            public int MinValue;
            public int MaxValue;
            public int SanityMinValue;
            public int SanityMaxValue;
        }

        // One anchored value table, for one exe-version
        // range. The anchor must match exactly once and
        // every slot must read sane, or the table is refused
        // whole — the currency anchor is a repetitive run of
        // 999s, so the full pattern plus the slot checks are
        // what pin the real table down.
        private sealed class ValueLayout
        {
            public byte?[] AnchorPattern;
            public int MinVersion;
            public int MaxVersion;
            public ValueSlot[] Slots;
        }

        // A run of stock 999 constants (E7 03 00 00 each),
        // the currency cap table's anchor material.
        private static byte?[] CapTableRun(int groups)
        {
            var pattern = new byte?[groups * 4];
            for (int i = 0; i < groups; i++)
            {
                pattern[i * 4] = 0xE7;
                pattern[i * 4 + 1] = 0x03;
                pattern[i * 4 + 2] = 0x00;
                pattern[i * 4 + 3] = 0x00;
            }

            return pattern;
        }

        // The UHD+ currency anchor, identical in both games:
        // one 999, a four-byte gap (the Seraph cap slot on
        // Borderlands 2 — wildcarded so the anchor still
        // matches after that cap is raised), eight more
        // 999s, and a trailing 0x54 that pins the table's
        // end. 41 bytes.
        private static byte?[] UhdCapAnchorPattern()
        {
            var pattern = new byte?[41];
            var head = CapTableRun(1);
            Array.Copy(head, 0, pattern, 0, head.Length);
            var tail = CapTableRun(8);
            Array.Copy(tail, 0, pattern, 8, tail.Length);
            pattern[40] = 0x54;
            return pattern;
        }

        private static ValueSlot CurrencySlot(
            string name, int offsetFromAnchor, int stockValue)
        {
            return new ValueSlot()
            {
                Name = name,
                OffsetFromAnchor = offsetFromAnchor,
                Size = 4,
                StockValue = stockValue,
                MinValue = stockValue,
                MaxValue = 999999999,
                SanityMinValue = 1,
                SanityMaxValue = 999999999,
            };
        }

        // Borderlands 2 currency caps, UHD and later: the
        // four caps sit just before the anchored table (and
        // Seraph in its wildcard gap). Stock caps are the
        // in-game maxima: $99,999,999 cash, 500 eridium with
        // every SDU, 999 Torgue tokens, 999 Seraph crystals.
        private static ValueLayout Bl2CurrencyUhdLayout()
        {
            return new ValueLayout()
            {
                AnchorPattern = UhdCapAnchorPattern(),
                MinVersion = 2,
                MaxVersion = int.MaxValue,
                Slots = new[]
                {
                    CurrencySlot("Cash cap", -12, 99999999),
                    CurrencySlot("Eridium cap", -8, 500),
                    CurrencySlot("Torgue token cap", -4, 999),
                    CurrencySlot("Seraph crystal cap", 4, 999),
                },
            };
        }

        // Borderlands 2 currency caps, pre-UHD: the table is
        // six 999s and the caps sit further ahead of it (the
        // Multitool reads and writes these offsets
        // consistently for this build).
        private static ValueLayout Bl2CurrencyPreUhdLayout()
        {
            return new ValueLayout()
            {
                AnchorPattern = CapTableRun(6),
                MinVersion = int.MinValue,
                MaxVersion = 1,
                Slots = new[]
                {
                    CurrencySlot("Cash cap", -28, 99999999),
                    CurrencySlot("Eridium cap", -24, 500),
                    CurrencySlot("Torgue token cap", -20, 999),
                    CurrencySlot("Seraph crystal cap", -12, 999),
                },
            };
        }

        // The Pre-Sequel currency caps, UHD and later: cash
        // and Moonstone (500 with every SDU). The pre-UHD
        // Pre-Sequel build is deliberately not covered: the
        // Multitool reads its caps at one pair of offsets
        // and writes at another, so which pair is right
        // cannot be settled from its library — the editor
        // says so instead of guessing.
        private static ValueLayout TpsCurrencyUhdLayout()
        {
            return new ValueLayout()
            {
                AnchorPattern = UhdCapAnchorPattern(),
                MinVersion = 2,
                MaxVersion = int.MaxValue,
                Slots = new[]
                {
                    CurrencySlot("Cash cap", -12, 99999999),
                    CurrencySlot("Moonstone cap", -8, 500),
                },
            };
        }

        private static ValueSlot TriggerSlot(
            string name, int offsetFromAnchor, int stockValue)
        {
            return new ValueSlot()
            {
                Name = name,
                OffsetFromAnchor = offsetFromAnchor,
                Size = 1,
                StockValue = stockValue,
                MinValue = stockValue,
                MaxValue = stockValue,
                SanityMinValue = 1,
                SanityMaxValue = 100,
            };
        }

        private static ValueSlot SpaceSlot(
            string name, int offsetFromAnchor, int stockValue)
        {
            return new ValueSlot()
            {
                Name = name,
                OffsetFromAnchor = offsetFromAnchor,
                Size = 4,
                StockValue = stockValue,
                MinValue = stockValue,
                MaxValue = 9999,
                SanityMinValue = 1,
                SanityMaxValue = 100000,
            };
        }

        // Backpack and vault (bank) space, both games: one
        // anchor (the base-12 backpack constant and the
        // branch after it), then per container a trigger
        // byte and a space Int32. The game uses the space
        // once purchased SDUs bring capacity to the trigger
        // count, so stock trigger and stock space are both
        // the SDU maximum: 39 backpack slots and a 24-slot
        // bank in both games. (The bank figures were first
        // wired as 16 / 36 from secondary sources; the real
        // exes settled it — the capacity clamp at the
        // anchor reads cmp/mov 24 in both games, and 24 is
        // the bank SDU maximum: 6 base + 9 upgrades x 2.)
        // Applying writes the stock trigger back alongside
        // the chosen space, so the space takes over exactly
        // when the SDUs max out.
        private static ValueLayout BackpackLayout(
            int vaultTriggerOffset, int vaultStockSpace)
        {
            return new ValueLayout()
            {
                AnchorPattern = new byte?[]
                {
                    0x0C, 0x00, 0x00, 0x00, 0xEB, 0x0A, 0x83, 0xF8,
                },
                MinVersion = int.MinValue,
                MaxVersion = int.MaxValue,
                Slots = new[]
                {
                    TriggerSlot("Backpack trigger", 8, 39),
                    SpaceSlot("Backpack space", 12, 39),
                    TriggerSlot("Vault trigger", vaultTriggerOffset, vaultStockSpace),
                    SpaceSlot("Vault space", vaultTriggerOffset + 4, vaultStockSpace),
                },
            };
        }

        // ----------------------------------------------------------------
        // Max level site data (Multitool absorption, step 4)
        // ----------------------------------------------------------------
        //
        // The level cap is computed by two functions that
        // must agree, plus an enemy-scaling clamp:
        //
        //   * LevelCheck2 takes the base cap from a call to a
        //     tiny function that returns 50, adds each owned
        //     DLC's contribution, and clamps the result to
        //     LevelCheck1's sum. Raising the cap replaces
        //     the call with `mov eax, <v>` — and <v> must
        //     equal the target max, because the clamp takes
        //     the smaller of the two computations.
        //   * LevelCheck1 returns 50 plus one global per
        //     level-cap DLC (Borderlands 2: 11 + 11 + 8 =
        //     80 with the Lilith DLC; The Pre-Sequel: 10 +
        //     10 = 70). The patch raises ONE of those globals
        //     (the "scaling" byte — the low byte of its
        //     Int32) so the sum reaches the same max. The
        //     50 in its `lea` is the LevelCheck1 site: it is
        //     verified (it must read 0x32) but never changes
        //     value — the Multitool writes 0x32 over 0x32.
        //   * The enemy-scaling site is a `jge` that clamps
        //     a scaled enemy level to the cap; NOPing it
        //     lets enemies scale past the stock cap.
        //
        // Derivations (where each write lands relative to
        // its pattern) were settled by disassembling real
        // exes: the Multitool's exe and DLL disagreed on
        // the Borderlands 2 enemy site (+7 vs +12 — +12 is
        // the function epilogue and would corrupt it; +7
        // is the `jge`) and the Pre-Sequel LevelCheck2
        // site (+13 vs +11 — +11 is a readback offset in
        // the DLL, +13 is the call). Pre-UHD variants
        // cannot be settled from a UHD+ exe, so they stay
        // version-gated behind pre-images that refuse a
        // wrong derivation: the LevelCheck2 call must land
        // on the game's `return 50` function, the scaling
        // global's neighbours must still sum to the stock
        // cap, and the enemy site must hold `7D 02`.
        //
        // Site specs are version-banded like the value
        // layouts: the first spec whose version range
        // contains the exe version applies.

        private sealed class MaxLevelSiteSpec
        {
            public byte?[] Pattern;
            public int SiteDelta;   // site offset = match + SiteDelta
            public int MinVersion;
            public int MaxVersion;
        }

        private sealed class MaxLevelProfile
        {
            public MaxLevelSiteSpec[] LevelCheck1Specs;
            public MaxLevelSiteSpec[] ScalingSpecs;
            public MaxLevelSiteSpec[] EnemySpecs;

            // Stock LevelCheck2 call bytes per exe version
            // (the Multitool's restore tables), used only
            // when no recorded originals exist — and only
            // when the entry's call still lands on the
            // game's `return 50` function in the exe in
            // hand. A same-version build with a different
            // call target exists (the item call site proved
            // it), so the table alone is never trusted.
            public Dictionary<int, byte[]> LevelCheck2StockByVersion;
            public byte[] LevelCheck2StockPreUhd;
        }

        private static MaxLevelSiteSpec MaxLevelSpec(
            byte?[] pattern, int siteDelta, int minVersion, int maxVersion)
        {
            return new MaxLevelSiteSpec()
            {
                Pattern = pattern,
                SiteDelta = siteDelta,
                MinVersion = minVersion,
                MaxVersion = maxVersion,
            };
        }

        // The LevelCheck1 patterns. UHD form (both games,
        // 2 <= version < 4 for Borderlands 2, version >= 2
        // for The Pre-Sequel): the 0x32 is the lea
        // displacement at match+14. DLC form (Borderlands 2
        // version >= 4, where a third global joined the
        // sum): the 0x32 is a literal pattern byte at
        // match+21.
        private static byte?[] LevelCheck1UhdPattern()
        {
            return new byte?[]
            {
                0xA1, null, null, null, null, 0x8B, 0x0D,
                null, null, null, null, 0x8D, 0x44, 0x01, null, 0xC3,
            };
        }

        private static byte?[] LevelCheck1DlcPattern()
        {
            return new byte?[]
            {
                0x8B, 0x0D, null, null, null, null, 0x03, 0x0D,
                null, null, null, null, 0x8B, 0x15, null, null,
                null, null, 0x8D, 0x44, 0x11, 0x32, 0xC3,
            };
        }

        // The LevelCheck2 function prologue, shared by both
        // games and every version. The call to the base-cap
        // function sits at match+13.
        private static readonly byte?[] _LevelCheck2Pattern = new byte?[]
        {
            0xCC, 0xCC, 0x55, 0x8B, 0xEC, 0x83, 0xEC, 0x08,
            0x56, 0x57, 0x89, 0x4D, 0xF8,
        };

        // The scaling patterns locate the DLC-cap globals
        // table in .data. Borderlands 2's UHD wildcard
        // covers the table's tail (the -1.0 floats after
        // the cap globals); the scaling global sits before
        // the match (-9 with the Lilith global present,
        // -1 without it). The Pre-Sequel's UHD pattern is
        // the table itself (31, 28, 31, 30 — unrelated
        // globals after the two cap globals), scaling
        // global at -8.
        private static byte?[] Bl2ScalingUhdPattern()
        {
            return new byte?[]
            {
                0x00, 0x00, 0x00, null, 0x00, 0x00, 0x00, null,
                0x00, 0x00, 0x00, 0x00, 0x00, 0x80, 0xBF,
                0x00, 0x00, 0x80, 0xBF, 0x00, 0x00, 0x80, 0xBF,
                0x00, 0x00, 0x80, 0xBF, 0x1F,
            };
        }

        private static MaxLevelProfile Bl2MaxLevelProfile()
        {
            return new MaxLevelProfile()
            {
                LevelCheck1Specs = new[]
                {
                    MaxLevelSpec(LevelCheck1DlcPattern(), 21, 4, int.MaxValue),
                    MaxLevelSpec(LevelCheck1UhdPattern(), 14, 2, 3),
                    MaxLevelSpec(
                        new byte?[] { 0xC3, 0x55, 0x8B, 0xEC, 0x83, 0x3D, 0xB8 },
                        -1, int.MinValue, 1),
                },
                ScalingSpecs = new[]
                {
                    MaxLevelSpec(Bl2ScalingUhdPattern(), -9, 4, int.MaxValue),
                    MaxLevelSpec(Bl2ScalingUhdPattern(), -1, 2, 3),
                    MaxLevelSpec(
                        new byte?[]
                        {
                            0x00, 0x00, 0x00, 0x08, 0x00, 0x00, 0x00,
                            0x00, 0x00, 0x80, 0xBF,
                        },
                        -5, int.MinValue, 1),
                },
                EnemySpecs = new[]
                {
                    MaxLevelSpec(
                        new byte?[]
                        {
                            0x5E, 0x8B, 0xE5, 0x5D, 0xC3, 0x3B, 0xF0,
                            null, null, 0x8B, 0xC6, 0x5E, 0x8B, 0xE5,
                            0x5D, 0xC3,
                        },
                        7, 2, int.MaxValue),
                    MaxLevelSpec(
                        new byte?[]
                        {
                            0x01, 0x00, 0x00, 0x00, 0x5E, 0x8B, 0xE5,
                            0x5D, 0xC3, 0x3B, 0xF0,
                        },
                        11, int.MinValue, 1),
                },
                LevelCheck2StockByVersion = new Dictionary<int, byte[]>()
                {
                    { 4, new byte[] { 0xE8, 0xB0, 0x7C, 0xDD, 0xFF } },
                    { 8, new byte[] { 0xE8, 0xF0, 0x6D, 0xDD, 0xFF } },
                    { 16, new byte[] { 0xE8, 0xE0, 0x6A, 0xDD, 0xFF } },
                    { 32, new byte[] { 0xE8, 0xD0, 0x77, 0xDD, 0xFF } },
                    { 64, new byte[] { 0xE8, 0xC0, 0x6B, 0xDD, 0xFF } },
                    { 128, new byte[] { 0xE8, 0x10, 0x8B, 0xDD, 0xFF } },
                    { 256, new byte[] { 0xE8, 0x30, 0x7E, 0xDD, 0xFF } },
                    { 512, new byte[] { 0xE8, 0x80, 0x70, 0xDD, 0xFF } },
                    { 1024, new byte[] { 0xE8, 0x50, 0x6F, 0xDD, 0xFF } },
                },
                LevelCheck2StockPreUhd =
                    new byte[] { 0xE8, 0x60, 0x26, 0x1A, 0xFF },
            };
        }

        private static MaxLevelProfile TpsMaxLevelProfile()
        {
            return new MaxLevelProfile()
            {
                LevelCheck1Specs = new[]
                {
                    MaxLevelSpec(LevelCheck1UhdPattern(), 14, 2, int.MaxValue),
                    MaxLevelSpec(
                        new byte?[]
                        {
                            0xC3, 0x55, 0x8B, 0xEC, 0x6A, 0xFF, 0x68,
                            0x6D, 0x21, 0x61, 0x01,
                        },
                        -1, int.MinValue, 1),
                },
                ScalingSpecs = new[]
                {
                    MaxLevelSpec(
                        new byte?[]
                        {
                            0x1F, 0x00, 0x00, 0x00, 0x1C, 0x00, 0x00,
                            0x00, 0x1F, 0x00, 0x00, 0x00, 0x1E, 0x00,
                            0x00, 0x00,
                        },
                        -8, 2, int.MaxValue),
                    MaxLevelSpec(
                        new byte?[]
                        {
                            0x00, 0x00, 0x00, 0x00, 0x00, 0x80, 0xBF,
                            0x00, 0x00, 0x80, 0xBF, 0x00, 0x00, 0x80,
                            0xBF, 0x00, 0x00, 0x80, 0xBF, 0x00, 0x00,
                            0x80, 0xBF, 0x00, 0x00, 0x80, 0xBF, 0x00,
                            0x00, 0x80, 0xBF,
                        },
                        -5, int.MinValue, 1),
                },
                EnemySpecs = new[]
                {
                    MaxLevelSpec(
                        new byte?[]
                        {
                            0x08, 0x5E, 0xB8, 0x01, 0x00, 0x00, 0x00,
                            0x5B, 0xC3, 0x3B, 0xD8,
                        },
                        11, int.MinValue, int.MaxValue),
                },
                LevelCheck2StockByVersion = new Dictionary<int, byte[]>()
                {
                    { 4, new byte[] { 0xE8, 0x30, 0x39, 0xDC, 0xFF } },
                    { 8, new byte[] { 0xE8, 0x30, 0x43, 0xDC, 0xFF } },
                    { 16, new byte[] { 0xE8, 0xA0, 0x36, 0xDC, 0xFF } },
                    { 32, new byte[] { 0xE8, 0xD0, 0x45, 0xDC, 0xFF } },
                    { 64, new byte[] { 0xE8, 0x60, 0x48, 0xDC, 0xFF } },
                    { 128, new byte[] { 0xE8, 0xE0, 0x44, 0xDC, 0xFF } },
                    { 256, new byte[] { 0xE8, 0x50, 0x42, 0xDC, 0xFF } },
                    { 512, new byte[] { 0xE8, 0x10, 0x4A, 0xDC, 0xFF } },
                },
                LevelCheck2StockPreUhd =
                    new byte[] { 0xE8, 0x40, 0xA2, 0x93, 0xFF },
            };
        }

        private sealed class PatchProfile
        {
            public GameKind Game;
            public string DisplayName;
            public string ExeFileName;
            public string ProcessName;
            public int SteamAppId;
            public string SteamFolderName;

            // Extra steamapps\common folder names probed
            // after SteamFolderName (older or alternate
            // install folder spellings). May be null.
            public string[] SteamFolderAliases;
            public string EpicFolderName;
            public PatchGroup WeaponGroup;
            public PatchGroup ItemGroup;
            public PatchGroup ConsoleGroup;
            public PatchGroup ArrayLimitGroup;
            public PatchGroup InfiniteAmmoGroup;

            // The infinite-ammo sites carry baked jump
            // displacements, so they are only valid at one
            // distance apart: cave pattern match offset
            // minus clamp pattern match offset in the
            // verified build. Any other distance reads as
            // an unknown build and nothing is written.
            public int InfiniteAmmoCaveDistance;

            // Value tables: the currency layouts are
            // version-gated (the first whose range contains
            // the exe version applies; none means the build
            // is not covered), the backpack layout is one
            // table for every version.
            public ValueLayout[] CurrencyLayouts;
            public ValueLayout BackpackLayout;

            // Max-level site data (four-site patch, resolved
            // by its own machinery — see ResolveMaxLevel).
            public MaxLevelProfile MaxLevel;

            // Documents\My Games\<IniFolderName>\WillowGame\
            // Config\WillowInput.ini — where ConsoleKey lives.
            public string IniFolderName;

            // PE FileVersion string -> version-enum value, the
            // same mapping the Hex Multitool uses to pick patch
            // mechanisms (2 = UHD, 4 = UHD DLC, ...). Unknown
            // versions map to FutureVersion, which selects the
            // modern (UHD+) mechanisms — and the exactly-one
            // rule still refuses anything that does not match.
            public Dictionary<string, int> VersionTable;
            public int FutureVersion;

            // The groups DisableSanityCheck / RestoreOriginal
            // act on. The console and array-limit groups, the
            // value tables, and max level are patched and
            // restored separately (EnableConsole /
            // RestoreConsole, EnableArrayLimit /
            // RestoreArrayLimit, ApplyCurrencyCaps /
            // RestoreCurrencyCaps, ApplyBackpackSpace /
            // RestoreBackpackSpace, ApplyMaxLevel /
            // RestoreMaxLevel) so the features never undo
            // each other by accident; RestoreOriginal's
            // whole-exe backup copy still restores
            // everything the backup holds.
            public PatchGroup[] SanityGroups
            {
                get { return new[] { this.WeaponGroup, this.ItemGroup }; }
            }
        }

        private static Dictionary<string, int> BuildVersionTable(
            params string[] entries)
        {
            var table = new Dictionary<string, int>();
            foreach (var entry in entries)
            {
                var parts = entry.Split('=');
                table[parts[0]] = int.Parse(parts[1]);
            }

            return table;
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
            ConsoleGroup = _Bl2ConsoleGroup,
            ArrayLimitGroup = _Bl2ArrayLimitGroup,
            InfiniteAmmoGroup = _Bl2InfiniteAmmoGroup,
            InfiniteAmmoCaveDistance = -182736,
            CurrencyLayouts = new[]
            {
                Bl2CurrencyUhdLayout(),
                Bl2CurrencyPreUhdLayout(),
            },
            BackpackLayout = BackpackLayout(42, 24),
            MaxLevel = Bl2MaxLevelProfile(),
            IniFolderName = "Borderlands 2",
            FutureVersion = 2048,
            VersionTable = BuildVersionTable(
                "1.0.38.1055911=1",
                "1.0.112.1838877=2",
                "1.0.228.55487=4",
                "1.0.228.1890495=4",
                "1.0.18.2132147=8",
                "1.0.19.2134463=16",
                "1.0.138.2140712=32",
                "1.0.145.2209847=64",
                "1.0.222.2140712=128",
                "1.0.236.2209847=256",
                "1.0.179.2464059=512",
                "1.0.257.2863302=1024"),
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
            ConsoleGroup = _TpsConsoleGroup,
            ArrayLimitGroup = _TpsArrayLimitGroup,
            InfiniteAmmoGroup = _TpsInfiniteAmmoGroup,
            InfiniteAmmoCaveDistance = 415450,
            CurrencyLayouts = new[]
            {
                TpsCurrencyUhdLayout(),
            },
            BackpackLayout = BackpackLayout(39, 24),
            MaxLevel = TpsMaxLevelProfile(),
            IniFolderName = "Borderlands The Pre-Sequel",
            FutureVersion = 1024,
            VersionTable = BuildVersionTable(
                "1.0.50.1100103=1",
                "1.0.94.1838608=2",
                "1.0.3.2132293=4",
                "1.0.4.2134471=8",
                "1.0.110.2140713=16",
                "1.0.125.2209892=32",
                "1.0.96.2140713=64",
                "1.0.107.2209892=128",
                "1.0.155.2464059=256",
                "1.0.182.2863302=512"),
        };

        // Byte-patch profiles exist for Borderlands 2 and The
        // Pre-Sequel only. Borderlands 1 is INI-only in Game
        // Patches (see the Bl1* APIs further down): it has no
        // byte-patch profile, and byte-patch APIs must never
        // act on it. Borderlands 3, Wonderlands and
        // Borderlands 4 have no Game Patches in this editor
        // at all. Asking for a profile for any of them is a
        // programming error, refused loudly instead of
        // silently patching the wrong game's exe — a
        // Borderlands 4 selection must never fall through to
        // the Borderlands 2 profile.
        private static PatchProfile ProfileFor(GameKind game)
        {
            if (game == GameKind.Borderlands1)
            {
                throw new InvalidOperationException(
                    "Borderlands 1 has no byte-patch profile; use the Bl1* INI APIs.");
            }

            if (game == GameKind.Borderlands3 ||
                game == GameKind.Wonderlands ||
                game == GameKind.Borderlands4)
            {
                throw new InvalidOperationException(
                    "Game Patches do not apply to this game in this editor; no exe will be touched.");
            }

            return game == GameKind.PreSequel ? _TpsProfile : _Bl2Profile;
        }

        // ----------------------------------------------------------------
        // Borderlands 1 (INI-only patches)
        // ----------------------------------------------------------------

        // Added 2026-12-05 (TJRitz fork): Borderlands 1 Game
        // Patches. BL1 gets config-file edits only — console
        // key, skip startup movies, and (GOTY Enhanced) the
        // launcher switch. No exe bytes are ever touched: the
        // original's console commands act as chat unless
        // Engine.u is hex-patched, and with no verified sample
        // on hand the editor does not ship that patch. The two
        // editions keep separate INI folders and exe names, so
        // their backups can never collide.
        public enum Bl1Edition
        {
            Original,
            Enhanced,
        }

        private static readonly PatchProfile _Bl1OriginalProfile = new PatchProfile()
        {
            Game = GameKind.Borderlands1,
            DisplayName = "Borderlands 1",
            ExeFileName = "Borderlands.exe",
            ProcessName = "Borderlands",
            SteamAppId = 8980,
            SteamFolderName = "Borderlands",
            EpicFolderName = "",
            IniFolderName = "Borderlands",
        };

        private static readonly PatchProfile _Bl1EnhancedProfile = new PatchProfile()
        {
            Game = GameKind.Borderlands1,
            DisplayName = "Borderlands 1 (GOTY Enhanced)",
            ExeFileName = "BorderlandsGOTY.exe",
            ProcessName = "BorderlandsGOTY",
            SteamAppId = 729040,

            // The real steamapps\common folder is
            // "BorderlandsGOTYEnhanced" (Terry's Dec 6,
            // 2026 field report: the spaced name probed a
            // folder that does not exist, so every library
            // scan missed and the BL1 switches read "not
            // found" on a PC where the game was installed
            // and playable). The spaced spelling stays as
            // a probed alias; the appmanifest route below
            // reads Steam's own installdir and needs no
            // folder-name guess at all.
            SteamFolderName = "BorderlandsGOTYEnhanced",
            SteamFolderAliases = new[]
            {
                "Borderlands Game of the Year Enhanced",
            },
            EpicFolderName = "",
            IniFolderName = "Borderlands Game of the Year",
        };

        private static PatchProfile Bl1ProfileFor(Bl1Edition edition)
        {
            return edition == Bl1Edition.Enhanced
                ? _Bl1EnhancedProfile
                : _Bl1OriginalProfile;
        }

        // Which edition an exe path belongs to, by exe
        // file name — for callers that hold a path
        // rather than an edition (deploy errors).
        internal static Bl1Edition Bl1EditionFromExePath(string exePath)
        {
            return string.IsNullOrEmpty(exePath) == false &&
                    string.Equals(
                        Path.GetFileName(exePath), "BorderlandsGOTY.exe",
                        StringComparison.OrdinalIgnoreCase) == true
                ? Bl1Edition.Enhanced
                : Bl1Edition.Original;
        }

        // The edition's display name, used by every BL1
        // status line so the card always names the
        // edition it is acting on.
        public static string Bl1EditionName(Bl1Edition edition)
        {
            return edition == Bl1Edition.Enhanced
                ? "Borderlands 1 GOTY Enhanced"
                : "Borderlands 1 (Original GOTY)";
        }

        // First-run edition default: the edition whose
        // exe detection finds installed (Enhanced first
        // when both are), then the edition whose config
        // folder exists, else Enhanced. The toolbar
        // dropdown overrides and persists the choice.
        public static Bl1Edition ResolveBl1EditionDefault()
        {
            if (FindBl1Exe(Bl1Edition.Enhanced) != null)
            {
                return Bl1Edition.Enhanced;
            }

            if (FindBl1Exe(Bl1Edition.Original) != null)
            {
                return Bl1Edition.Original;
            }

            if (Bl1IniFolderExists(Bl1Edition.Enhanced) == true)
            {
                return Bl1Edition.Enhanced;
            }

            if (Bl1IniFolderExists(Bl1Edition.Original) == true)
            {
                return Bl1Edition.Original;
            }

            return Bl1Edition.Enhanced;
        }

        // The exe's version-enum value from its PE FileVersion
        // string, via the profile's table (the Hex Multitool's
        // mapping). Anything unlisted or unreadable maps to
        // the profile's Future value, which selects the modern
        // (UHD+) patch mechanisms; the exactly-one rule still
        // refuses exes whose bytes do not match.
        private static int GetExeVersion(string exePath, PatchProfile profile)
        {
            try
            {
                var info = FileVersionInfo.GetVersionInfo(exePath);
                var fileVersion = info.FileVersion;
                int version;
                if (fileVersion != null &&
                    profile.VersionTable.TryGetValue(
                        fileVersion.Trim(), out version) == true)
                {
                    return version;
                }
            }
            catch
            {
            }

            return profile.FutureVersion;
        }

        // The standalone Assault on Dragon Keep game ("Tiny
        // Tina's Assault on Dragon Keep: A Wonderlands
        // One-shot Adventure") is a different binary from
        // Borderlands 2, and the console `set` edit breaks it.
        // Console patching refuses exes that positively
        // identify as that standalone — by install path or by
        // the version resource's product strings. Borderlands
        // 2 itself (which contains the Dragon Keep DLC) does
        // not carry these strings in its exe path or product
        // name, so it is never mistaken for the standalone.
        public static bool IsDragonKeepStandalone(string exePath)
        {
            if (string.IsNullOrEmpty(exePath) == true)
            {
                return false;
            }

            try
            {
                if (ContainsDragonKeepMarker(exePath) == true)
                {
                    return true;
                }

                var info = FileVersionInfo.GetVersionInfo(exePath);
                return ContainsDragonKeepMarker(info.ProductName) == true ||
                    ContainsDragonKeepMarker(info.FileDescription) == true ||
                    ContainsDragonKeepMarker(info.InternalName) == true;
            }
            catch
            {
                return false;
            }
        }

        private static bool ContainsDragonKeepMarker(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }

            return text.IndexOf(
                    "Dragon Keep", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf(
                    "One-shot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf(
                    "OneShot", StringComparison.OrdinalIgnoreCase) >= 0;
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
            // Borderlands 1 has no byte-patch profile; its
            // best-effort locator is FindBl1Exe.
            if (game == GameKind.Borderlands1)
            {
                return null;
            }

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

            // Steam libraries: Steam's own appmanifest
            // installdir first (authoritative — no folder
            // name is guessed), then the known folder
            // names.
            foreach (var steamRoot in SteamRoots())
            {
                foreach (var library in SteamLibraries(steamRoot))
                {
                    foreach (var installDir in SteamAppManifestInstallDirs(
                        profile, new[] { library }))
                    {
                        var manifestPath = Path.Combine(
                            installDir,
                            "Binaries", "Win32", profile.ExeFileName);
                        if (seen.Add(manifestPath) == true)
                        {
                            yield return manifestPath;
                        }
                    }

                    foreach (var folderName in SteamFolderNames(profile))
                    {
                        var path = Path.Combine(
                            library,
                            "steamapps", "common", folderName,
                            "Binaries", "Win32", profile.ExeFileName);
                        if (seen.Add(path) == true)
                        {
                            yield return path;
                        }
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
        internal static IEnumerable<string> SteamLibraries(string steamRoot)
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

        // The profile's steamapps\common folder names:
        // the primary name, then any aliases.
        private static IEnumerable<string> SteamFolderNames(
            PatchProfile profile)
        {
            var names = new List<string>();
            if (string.IsNullOrEmpty(profile.SteamFolderName) == false)
            {
                names.Add(profile.SteamFolderName);
            }

            if (profile.SteamFolderAliases != null)
            {
                foreach (var alias in profile.SteamFolderAliases)
                {
                    if (string.IsNullOrEmpty(alias) == false &&
                        names.Contains(alias) == false)
                    {
                        names.Add(alias);
                    }
                }
            }

            return names;
        }

        // Steam's own record of where a game is installed:
        // steamapps\appmanifest_<appid>.acf carries
        // "installdir" — the folder under
        // steamapps\common. Reading it needs no
        // folder-name guess, so a renamed or unexpected
        // install folder still resolves (the BL1 GOTY
        // Enhanced folder is "BorderlandsGOTYEnhanced",
        // not the spaced spelling an earlier build
        // probed — Terry's Dec 6, 2026 field report).
        private static IEnumerable<string> SteamAppManifestInstallDirs(
            PatchProfile profile, IEnumerable<string> steamLibraries)
        {
            var dirs = new List<string>();
            if (steamLibraries == null)
            {
                return dirs;
            }

            foreach (var library in steamLibraries)
            {
                try
                {
                    var manifestPath = Path.Combine(
                        library, "steamapps",
                        "appmanifest_" + profile.SteamAppId + ".acf");
                    if (File.Exists(manifestPath) == false)
                    {
                        continue;
                    }

                    var installDir = ParseAppManifestInstallDir(
                        File.ReadAllText(manifestPath));
                    if (string.IsNullOrEmpty(installDir) == false)
                    {
                        dirs.Add(Path.Combine(
                            library, "steamapps", "common", installDir));
                    }
                }
                catch
                {
                }
            }

            return dirs;
        }

        internal static string ParseAppManifestInstallDir(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return null;
            }

            int keyIndex = text.IndexOf(
                "\"installdir\"", StringComparison.OrdinalIgnoreCase);
            if (keyIndex < 0)
            {
                return null;
            }

            int valueStart = text.IndexOf('"', keyIndex + 12);
            if (valueStart < 0)
            {
                return null;
            }

            int valueEnd = text.IndexOf('"', valueStart + 1);
            if (valueEnd < 0)
            {
                return null;
            }

            var value = text.Substring(
                valueStart + 1, valueEnd - valueStart - 1)
                .Replace("\\\\", "\\").Trim();
            return string.IsNullOrEmpty(value) == true ? null : value;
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
            var profile = ProfileFor(game);
            return GetGroupState(exePath, profile, profile.WeaponGroup);
        }

        public static PatchState GetItemPatchState(string exePath)
        {
            return GetItemPatchState(exePath, GameKind.Borderlands2);
        }

        public static PatchState GetItemPatchState(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            return GetGroupState(exePath, profile, profile.ItemGroup);
        }

        // True when the exe already carries a console hex
        // edit from the BLCMM / Hex Multitool family: the
        // `set`-command test flip (test eax, eax -> test
        // eax, edi encoding, C0 -> FF), the auto-`say`
        // removal, or an array-limit edit in either its
        // modern or legacy form. This editor's own console
        // and array-limit patches write the same bytes as
        // those tools, so the bytes alone cannot prove which
        // tool made the edit — and do not need to: the
        // variant is recognized either way, every patch
        // here classifies around those sites, and no patch
        // in this editor ever writes over them except the
        // console/array sections that own them. The status
        // line names the variant so a BLCMM-edited exe reads
        // as known and patchable, never as an unknown build.
        public static bool HasBlcmmHexEdit(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                return false;
            }

            byte[] bytes;
            try
            {
                bytes = ReadExeBytes(exePath);
            }
            catch
            {
                return false;
            }

            int version = GetExeVersion(exePath, profile);
            return HasBlcmmHexEditFromBytes(bytes, profile, version);
        }

        private static bool HasBlcmmHexEditFromBytes(
            byte[] bytes, PatchProfile profile, int version)
        {
            var groups = new List<PatchGroup>();
            if (profile.ConsoleGroup != null)
            {
                groups.Add(profile.ConsoleGroup);
            }

            if (profile.ArrayLimitGroup != null)
            {
                groups.Add(profile.ArrayLimitGroup);
            }

            foreach (var group in groups)
            {
                foreach (var site in group.Sites)
                {
                    int offset;
                    var form = ClassifySite(bytes, site, version, out offset);
                    if (form == SiteForm.Patched ||
                        form == SiteForm.LegacyPatched)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static PatchState GetGroupState(
            string exePath, PatchProfile profile, PatchGroup group)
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

            return GetGroupStateFromBytes(
                bytes, group, GetExeVersion(exePath, profile));
        }

        private static PatchState GetGroupStateFromBytes(
            byte[] bytes, PatchGroup group, int version)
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
                int originalOffset = ResolveSite(bytes, site, false, version);
                int patchedOffset = ResolveSite(bytes, site, true, version);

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
            // Borderlands 1 has no sanity-check byte patch in
            // this editor (INI-only), so there is nothing to
            // report as disabled.
            if (game == GameKind.Borderlands1)
            {
                return false;
            }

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
                AppendTpsItemIdiomScan(
                    bytes, report, GetExeVersion(exePath, ProfileFor(game)));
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
            byte[] bytes, StringBuilder report, int version)
        {
            report.AppendLine("additional scan — validator idiom sites (cmp [reg+off],0 / lea / je):");
            int idiomCandidates = 0;

            var weaponOffsets = new List<int>();
            foreach (var site in _TpsWeaponGroup.Sites)
            {
                int offset = ResolveSite(bytes, site, false, version);
                if (offset < 0)
                {
                    offset = ResolveSite(bytes, site, true, version);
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

        // Writes the changed byte ranges of an expected image
        // into the exe in place, then re-reads the exe and
        // compares it against the expected image byte-for-byte.
        // Any failure restores the backup immediately. The
        // caller must have created (and verified) the backup
        // before calling — no backup, no patch.
        private static bool WriteAndVerifyImage(
            string exePath, byte[] expectedImage, List<int[]> ranges,
            string backupPath, out string error)
        {
            error = null;

            try
            {
                using (var stream = new FileStream(
                    exePath, FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    foreach (var range in ranges)
                    {
                        stream.Seek(range[0], SeekOrigin.Begin);
                        stream.Write(expectedImage, range[0], range[1]);
                    }

                    stream.Flush();
                }
            }
            catch (Exception ex)
            {
                RestoreFromBackupFile(exePath, backupPath);
                error = "writing failed (" + ex.Message + ")";
                return false;
            }

            string verifyError;
            if (VerifyPatched(exePath, expectedImage, out verifyError) == false)
            {
                RestoreFromBackupFile(exePath, backupPath);
                error = "verification failed (" + verifyError + ")";
                return false;
            }

            return true;
        }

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

            int version = GetExeVersion(exePath, profile);

            // Every covered group must resolve cleanly: Enabled
            // (patch it) or Disabled (already off, skip it).
            // Anything else refuses the whole patch.
            var groupsToPatch = new List<PatchGroup>();
            var alreadyOff = new List<string>();
            foreach (var group in profile.SanityGroups)
            {
                if (group.IsCovered == false)
                {
                    continue;
                }

                var state = GetGroupStateFromBytes(original, group, version);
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
                    int offset = ResolveSite(original, site, false, version);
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

            // Write only the changed bytes, in place, then
            // verify against the expected image.
            string writeError;
            if (WriteAndVerifyImage(
                    exePath, patched, ranges, backupPath, out writeError) == false)
            {
                result.Message = "The patch did not go in (" + writeError + "). The original exe was restored from the backup.";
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
                int backupVersion = GetExeVersion(backupPath, profile);
                foreach (var group in profile.SanityGroups)
                {
                    if (group.IsCovered == false)
                    {
                        continue;
                    }

                    var backupState = GetGroupStateFromBytes(
                        backupBytes, group, backupVersion);
                    if (backupState == PatchState.UnknownBuild ||
                        backupState == PatchState.Ambiguous)
                    {
                        result.Message = "The newest backup (" + backupPath + ") does not match a recognized " + profile.ExeFileName + " build, so it was not restored. Nothing was changed.";
                        return result;
                    }
                }

                // The console and array-limit sites are
                // deliberately not part of this check: the
                // backup copy restores the whole exe, console
                // and array-limit state included, and their
                // cards report whatever state comes back. Only
                // the sanity groups gate the restore, as before.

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

            int version = GetExeVersion(exePath, profile);
            var groupsToReverse = new List<PatchGroup>();
            foreach (var group in profile.SanityGroups)
            {
                if (group.IsCovered == false)
                {
                    continue;
                }

                var state = GetGroupStateFromBytes(current, group, version);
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

                    if (FindRecordedSite(patchRecord, current, site, version) == null)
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
                    int offset = ResolveSite(current, site, true, version);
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
                        var recorded = FindRecordedSite(patchRecord, current, site, version);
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

            string writeError;
            bool statesOk = WriteAndVerifyImage(
                exePath, restoredBytes, ranges, newBackupPath, out writeError);
            string verifyError = writeError;
            if (statesOk == true)
            {
                foreach (var group in groupsToReverse)
                {
                    if (GetGroupState(exePath, profile, group) != PatchState.Enabled)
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
        // Console card: state, enable, restore
        // ----------------------------------------------------------------

        // Per-site console state for the Settings card.
        // SetState/SayState reuse PatchState: Enabled = stock
        // bytes (set off / say present), Disabled = patched
        // (set on / say removed). SayState counts the
        // Multitool's TPS code-site form as removed;
        // SayCodeFormPatched records that form separately
        // because this editor does not reverse it.
        internal sealed class ConsoleState
        {
            public PatchState SetState = PatchState.ExeMissing;
            public PatchState SayState = PatchState.ExeMissing;
            public bool SayStringPatched;
            public bool SayCodeFormPatched;
            public string ConsoleKey;
            public bool IniFound;
            public bool IniBackupExists;
            public bool DragonKeepStandalone;
        }

        public static ConsoleState GetConsoleState(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var state = new ConsoleState();
            state.DragonKeepStandalone = IsDragonKeepStandalone(exePath);

            var iniPath = ConsoleIniPath(profile);
            state.IniFound = iniPath != null && File.Exists(iniPath);
            state.ConsoleKey = GetConsoleKey(profile);
            state.IniBackupExists = FindNewestIniBackup(profile) != null;

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                return state;
            }

            byte[] bytes;
            try
            {
                bytes = ReadExeBytes(exePath);
            }
            catch
            {
                state.SetState = PatchState.Unreadable;
                state.SayState = PatchState.Unreadable;
                return state;
            }

            FillConsoleSiteStates(
                bytes, profile, GetExeVersion(exePath, profile), state);
            return state;
        }

        private static void FillConsoleSiteStates(
            byte[] bytes, PatchProfile profile, int version, ConsoleState state)
        {
            var setSite = profile.ConsoleGroup.Sites[0];
            var saySite = profile.ConsoleGroup.Sites[1];

            state.SetState = GetSiteState(bytes, setSite, version);

            var sayStringState = GetSiteState(bytes, saySite, version);
            state.SayStringPatched = sayStringState == PatchState.Disabled;
            state.SayState = sayStringState;
            state.SayCodeFormPatched = false;

            if (profile.Game == GameKind.PreSequel)
            {
                var codeMatches = FindPattern(bytes, _TpsSayCodePatchedPattern);
                if (codeMatches.Count > 1)
                {
                    state.SayState = PatchState.Ambiguous;
                }
                else if (codeMatches.Count == 1)
                {
                    state.SayCodeFormPatched = true;
                    if (sayStringState == PatchState.Enabled)
                    {
                        // Removed at the code site by another
                        // tool; the string itself is still stock.
                        state.SayState = PatchState.Disabled;
                    }
                }
            }
        }

        // One site's state: stock (Enabled), patched
        // (Disabled), or a refusal state. Both forms present,
        // or either form ambiguous, is Ambiguous.
        private static PatchState GetSiteState(
            byte[] bytes, PatchSite site, int version)
        {
            int originalOffset = ResolveSite(bytes, site, false, version);
            int patchedOffset = ResolveSite(bytes, site, true, version);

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
                return PatchState.Enabled;
            }

            if (patchedOffset >= 0)
            {
                return PatchState.Disabled;
            }

            return PatchState.UnknownBuild;
        }

        // Writes a site's patched bytes into the expected
        // image at a resolved offset, recording the changed
        // ranges.
        private static void WritePatchedBytes(
            byte[] patched, PatchSite site, int offset,
            List<int[]> ranges)
        {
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

        // Applies a site's patched bytes to the expected image.
        // The caller has already confirmed the site resolves
        // in its stock form exactly once.
        private static bool ApplySitePatch(
            byte[] original, byte[] patched, PatchSite site,
            int version, List<int[]> ranges)
        {
            int offset = ResolveSite(original, site, false, version);
            if (offset < 0)
            {
                return false;
            }

            WritePatchedBytes(patched, site, offset, ranges);
            return true;
        }

        // Upgrades a site found in its legacy patched form to
        // this editor's modern form (the array-limit sites:
        // an older tool's jne becomes jmp). The caller has
        // already confirmed the site classifies as legacy.
        private static bool UpgradeSitePatch(
            byte[] original, byte[] patched, PatchSite site,
            int version, List<int[]> ranges)
        {
            int offset = ResolveSiteForm(
                original, site, version, SiteForm.LegacyPatched);
            if (offset < 0)
            {
                return false;
            }

            WritePatchedBytes(patched, site, offset, ranges);
            return true;
        }

        // Reverses a site's patched bytes back to stock. The
        // console and array-limit sites have fixed stock
        // bytes at their patch positions (set: C0; say:
        // 73 00 61 00 79 00 — the correct restore bytes, not
        // the Multitool's "s9y" quirk; array limit: 7E, the
        // 0F 8C window, 7C), identical across variants and
        // across the modern/legacy patched forms, so the
        // strictest variant's bytes are the restore bytes.
        private static bool ReverseSitePatch(
            byte[] current, byte[] restored, PatchSite site,
            int version, List<int[]> ranges)
        {
            int offset = ResolveSite(current, site, true, version);
            if (offset < 0)
            {
                return false;
            }

            var strictest = site.OriginalVariants[0];
            for (int i = 0; i < site.Patched.Length; i++)
            {
                if (site.Patched[i].HasValue == true &&
                    strictest[i].HasValue == true &&
                    restored[offset + i] != strictest[i].Value)
                {
                    restored[offset + i] = strictest[i].Value;
                    ranges.Add(new[] { offset + i, 1 });
                }
            }

            return true;
        }

        public static PatchResult EnableConsole(
            string exePath, GameKind game, string consoleKey)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            var key = CanonicalConsoleKey(consoleKey);
            if (key == null)
            {
                result.Message = "\"" + consoleKey + "\" is not a console key the editor can set. Pick one from the list. Nothing was changed.";
                return result;
            }

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so the console patches were not applied — the `set` edit breaks that game. Point the card at Borderlands 2 or The Pre-Sequel instead. Nothing was changed.";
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

            int version = GetExeVersion(exePath, profile);
            var state = new ConsoleState();
            FillConsoleSiteStates(original, profile, version, state);

            if (state.SetState != PatchState.Enabled &&
                state.SetState != PatchState.Disabled)
            {
                result.Message = "Console `set` command: " + StateRefusalMessage(state.SetState);
                return result;
            }

            if (state.SayState != PatchState.Enabled &&
                state.SayState != PatchState.Disabled)
            {
                result.Message = "Console auto-`say`: " + StateRefusalMessage(state.SayState);
                return result;
            }

            var setSite = profile.ConsoleGroup.Sites[0];
            var saySite = profile.ConsoleGroup.Sites[1];
            bool patchSet = state.SetState == PatchState.Enabled;
            bool patchSay = state.SayState == PatchState.Enabled;

            var notes = new List<string>();
            string backupPath = null;

            if (patchSet == true || patchSay == true)
            {
                var patched = (byte[])original.Clone();
                var ranges = new List<int[]>();
                if ((patchSet == true &&
                        ApplySitePatch(original, patched, setSite, version, ranges) == false) ||
                    (patchSay == true &&
                        ApplySitePatch(original, patched, saySite, version, ranges) == false))
                {
                    result.Message = "A console patch site stopped resolving while the patch was being prepared, so nothing was written.";
                    return result;
                }

                string backupError;
                if (TryCreateBackup(exePath, original, out backupPath, out backupError) == false)
                {
                    result.Message = "A backup of " + profile.ExeFileName + " could not be written, so nothing was patched. " + backupError;
                    return result;
                }

                result.BackupPath = backupPath;

                string writeError;
                if (WriteAndVerifyImage(
                        exePath, patched, ranges, backupPath, out writeError) == false)
                {
                    result.Message = "The console patch did not go in (" + writeError + "). The original exe was restored from the backup.";
                    return result;
                }

                // Belt and braces: both sites must now read as
                // patched, not just byte-equal to the image.
                var check = new ConsoleState();
                try
                {
                    FillConsoleSiteStates(
                        ReadExeBytes(exePath), profile, version, check);
                }
                catch
                {
                    check.SetState = PatchState.Unreadable;
                    check.SayState = PatchState.Unreadable;
                }

                if (check.SetState != PatchState.Disabled ||
                    check.SayState != PatchState.Disabled)
                {
                    RestoreFromBackupFile(exePath, backupPath);
                    result.Message = "The console patch wrote but the sites did not read back as patched, so the original exe was restored from the backup.";
                    return result;
                }

                if (patchSet == true)
                {
                    notes.Add("`set` command enabled");
                }

                if (patchSay == true)
                {
                    notes.Add("auto-`say` prefix removed");
                }
            }
            else
            {
                notes.Add("the console is already enabled in this exe");
                if (state.SayCodeFormPatched == true &&
                    state.SayStringPatched == false)
                {
                    notes.Add("the auto-`say` prefix was already removed by another tool");
                }
            }

            // The console key: skip the write when the INI
            // already has the chosen key.
            string iniNote;
            bool iniOk;
            var currentKey = GetConsoleKey(profile);
            if (currentKey != null &&
                string.Equals(currentKey, key, StringComparison.OrdinalIgnoreCase) == true)
            {
                iniOk = true;
                iniNote = "console key already set to " + key + " in WillowInput.ini.";
            }
            else
            {
                iniOk = TrySetConsoleKey(profile, key, out iniNote);
            }

            result.Success = iniOk;
            var message = new StringBuilder();
            message.Append(iniOk == true
                ? "Console ready in " + profile.ExeFileName + ": "
                : "Console patched in " + profile.ExeFileName + ", but the key step needs attention: ");
            message.Append(string.Join(", ", notes.ToArray()));
            message.Append(".");
            if (backupPath != null)
            {
                message.Append("\n\nBackup of the original exe:\n" + backupPath);
            }

            message.Append("\n\n" + iniNote);
            message.Append("\n\nIn game, press " + key + " to open the console, then type a command — `set` commands (how text mods run) work now, and commands are no longer turned into chat text. Steam's \"verify integrity of game files\" undoes the exe edits — just enable the console again here.");
            message.Append("\n\nUse \"Restore console\" in Settings → Game Patches to undo this at any time.");
            result.Message = message.ToString();
            return result;
        }

        public static PatchResult RestoreConsole(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so nothing was changed — this card only patches Borderlands 2 and The Pre-Sequel.";
                return result;
            }

            if (GameRunningCheck.IsGameRunning(profile.ProcessName) == true)
            {
                result.Message = profile.DisplayName + " is still running. Quit the game first, then restore.";
                return result;
            }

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

            int version = GetExeVersion(exePath, profile);
            var state = new ConsoleState();
            FillConsoleSiteStates(current, profile, version, state);

            if (state.SetState != PatchState.Enabled &&
                state.SetState != PatchState.Disabled)
            {
                result.Message = "Console `set` command: " + StateRefusalMessage(state.SetState);
                return result;
            }

            if (state.SayState != PatchState.Enabled &&
                state.SayState != PatchState.Disabled)
            {
                result.Message = "Console auto-`say`: " + StateRefusalMessage(state.SayState);
                return result;
            }

            var setSite = profile.ConsoleGroup.Sites[0];
            var saySite = profile.ConsoleGroup.Sites[1];
            bool reverseSet = state.SetState == PatchState.Disabled;
            bool reverseSay = state.SayStringPatched == true;

            var notes = new List<string>();
            string backupPath = null;

            if (reverseSet == true || reverseSay == true)
            {
                var restored = (byte[])current.Clone();
                var ranges = new List<int[]>();
                if ((reverseSet == true &&
                        ReverseSitePatch(current, restored, setSite, version, ranges) == false) ||
                    (reverseSay == true &&
                        ReverseSitePatch(current, restored, saySite, version, ranges) == false))
                {
                    result.Message = "A console patch site stopped resolving while the restore was being prepared, so nothing was written.";
                    return result;
                }

                string backupError;
                if (TryCreateBackup(exePath, current, out backupPath, out backupError) == false)
                {
                    result.Message = "A backup of the current exe could not be written, so nothing was changed. " + backupError;
                    return result;
                }

                result.BackupPath = backupPath;

                string writeError;
                if (WriteAndVerifyImage(
                        exePath, restored, ranges, backupPath, out writeError) == false)
                {
                    result.Message = "The console restore did not go in (" + writeError + "). The exe was put back as it was.";
                    return result;
                }

                var check = new ConsoleState();
                try
                {
                    FillConsoleSiteStates(
                        ReadExeBytes(exePath), profile, version, check);
                }
                catch
                {
                    check.SetState = PatchState.Unreadable;
                    check.SayStringPatched = true;
                }

                if ((reverseSet == true && check.SetState != PatchState.Enabled) ||
                    (reverseSay == true && check.SayStringPatched == true))
                {
                    RestoreFromBackupFile(exePath, backupPath);
                    result.Message = "The console restore wrote but the sites did not read back as stock, so the exe was put back as it was.";
                    return result;
                }

                if (reverseSet == true)
                {
                    notes.Add("`set` command back to stock");
                }

                if (reverseSay == true)
                {
                    notes.Add("auto-`say` prefix restored");
                }
            }
            else
            {
                notes.Add("the console patches are already off in this exe");
            }

            if (state.SayCodeFormPatched == true)
            {
                notes.Add("note: this exe's auto-`say` removal was also done by another tool at a code site whose stock bytes differ per build, so that part was left alone — restore an exe backup (\"Restore original\") or use Steam's \"verify integrity of game files\" to undo it fully");
            }

            string iniNote;
            int iniResult = TryRestoreConsoleKey(profile, out iniNote);

            result.Success = iniResult != 2;
            var message = new StringBuilder();
            message.Append("Console restored in " + profile.ExeFileName + ": ");
            message.Append(string.Join(", ", notes.ToArray()));
            message.Append(".");
            if (backupPath != null)
            {
                message.Append("\n\nThe patched exe was backed up first:\n" + backupPath);
            }

            message.Append("\n\n" + iniNote);
            result.Message = message.ToString();
            return result;
        }

        // ----------------------------------------------------------------
        // Array-limit card: state, enable, restore
        // ----------------------------------------------------------------

        // Per-site array-limit state for the Settings card.
        // LimitState/MessageState reuse PatchState: Enabled =
        // stock bytes (cap on / warning present), Disabled =
        // removed. The Legacy flags record removal by an
        // older tool's bytes (the Hex Multitool's forms),
        // which enabling upgrades to the modern form.
        internal sealed class ArrayLimitState
        {
            public PatchState LimitState = PatchState.ExeMissing;
            public bool LimitLegacy;
            public PatchState MessageState = PatchState.ExeMissing;
            public bool MessageLegacy;
            public bool DragonKeepStandalone;
        }

        public static ArrayLimitState GetArrayLimitState(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var state = new ArrayLimitState();
            state.DragonKeepStandalone = IsDragonKeepStandalone(exePath);

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                return state;
            }

            byte[] bytes;
            try
            {
                bytes = ReadExeBytes(exePath);
            }
            catch
            {
                state.LimitState = PatchState.Unreadable;
                state.MessageState = PatchState.Unreadable;
                return state;
            }

            FillArrayLimitSiteStates(
                bytes, profile, GetExeVersion(exePath, profile), state);
            return state;
        }

        private static void FillArrayLimitSiteStates(
            byte[] bytes, PatchProfile profile, int version,
            ArrayLimitState state)
        {
            var limitSite = profile.ArrayLimitGroup.Sites[0];
            var messageSite = profile.ArrayLimitGroup.Sites[1];

            int offset;
            var limitForm = ClassifySite(bytes, limitSite, version, out offset);
            state.LimitState = FormToPatchState(limitForm);
            state.LimitLegacy = limitForm == SiteForm.LegacyPatched;

            var messageForm = ClassifySite(bytes, messageSite, version, out offset);
            state.MessageState = FormToPatchState(messageForm);
            state.MessageLegacy = messageForm == SiteForm.LegacyPatched;
        }

        private static PatchState FormToPatchState(SiteForm form)
        {
            switch (form)
            {
                case SiteForm.Stock:
                    return PatchState.Enabled;
                case SiteForm.Patched:
                case SiteForm.LegacyPatched:
                    return PatchState.Disabled;
                case SiteForm.Ambiguous:
                    return PatchState.Ambiguous;
                default:
                    return PatchState.UnknownBuild;
            }
        }

        public static PatchResult EnableArrayLimit(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so the array-limit patches were not applied — this card only patches Borderlands 2 and The Pre-Sequel. Nothing was changed.";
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

            int version = GetExeVersion(exePath, profile);
            var limitSite = profile.ArrayLimitGroup.Sites[0];
            var messageSite = profile.ArrayLimitGroup.Sites[1];

            int offset;
            var limitForm = ClassifySite(original, limitSite, version, out offset);
            var messageForm = ClassifySite(original, messageSite, version, out offset);

            if (limitForm == SiteForm.Unknown || limitForm == SiteForm.Ambiguous)
            {
                result.Message = "Array limit: " + StateRefusalMessage(FormToPatchState(limitForm));
                return result;
            }

            if (messageForm == SiteForm.Unknown || messageForm == SiteForm.Ambiguous)
            {
                result.Message = "Array limit message: " + StateRefusalMessage(FormToPatchState(messageForm));
                return result;
            }

            bool patchLimit = limitForm == SiteForm.Stock;
            bool upgradeLimit = limitForm == SiteForm.LegacyPatched;
            bool patchMessage = messageForm == SiteForm.Stock;
            bool upgradeMessage = messageForm == SiteForm.LegacyPatched;

            if (patchLimit == false && upgradeLimit == false &&
                patchMessage == false && upgradeMessage == false)
            {
                result.Success = true;
                result.Message = "The array limit is already removed in this exe, with the modern patch bytes. Nothing to do.";
                return result;
            }

            var patched = (byte[])original.Clone();
            var ranges = new List<int[]>();
            if ((patchLimit == true &&
                    ApplySitePatch(original, patched, limitSite, version, ranges) == false) ||
                (upgradeLimit == true &&
                    UpgradeSitePatch(original, patched, limitSite, version, ranges) == false) ||
                (patchMessage == true &&
                    ApplySitePatch(original, patched, messageSite, version, ranges) == false) ||
                (upgradeMessage == true &&
                    UpgradeSitePatch(original, patched, messageSite, version, ranges) == false))
            {
                result.Message = "An array-limit patch site stopped resolving while the patch was being prepared, so nothing was written.";
                return result;
            }

            string backupPath;
            string backupError;
            if (TryCreateBackup(exePath, original, out backupPath, out backupError) == false)
            {
                result.Message = "A backup of " + profile.ExeFileName + " could not be written, so nothing was patched. " + backupError;
                return result;
            }

            result.BackupPath = backupPath;

            string writeError;
            if (WriteAndVerifyImage(
                    exePath, patched, ranges, backupPath, out writeError) == false)
            {
                result.Message = "The array-limit patch did not go in (" + writeError + "). The original exe was restored from the backup.";
                return result;
            }

            // Belt and braces: both sites must now read as
            // removed with the modern bytes, not just
            // byte-equal to the image.
            var check = new ArrayLimitState();
            try
            {
                FillArrayLimitSiteStates(
                    ReadExeBytes(exePath), profile, version, check);
            }
            catch
            {
                check.LimitState = PatchState.Unreadable;
                check.MessageState = PatchState.Unreadable;
            }

            if (check.LimitState != PatchState.Disabled ||
                check.LimitLegacy == true ||
                check.MessageState != PatchState.Disabled ||
                check.MessageLegacy == true)
            {
                RestoreFromBackupFile(exePath, backupPath);
                result.Message = "The array-limit patch wrote but the sites did not read back as removed, so the original exe was restored from the backup.";
                return result;
            }

            var notes = new List<string>();
            if (patchLimit == true)
            {
                notes.Add("100-entry array cap removed");
            }
            else if (upgradeLimit == true)
            {
                notes.Add("array cap patch upgraded from the old-style bytes to the modern form");
            }

            if (patchMessage == true)
            {
                notes.Add("truncation warning removed");
            }
            else if (upgradeMessage == true)
            {
                notes.Add("warning patch upgraded from the old-style bytes (which still printed at exactly 100 entries) to the modern form");
            }

            result.Success = true;
            result.Message = "Array limit removed in " + profile.ExeFileName + ": " +
                string.Join(", ", notes.ToArray()) +
                ".\n\nBig text mods now load past the game's 100-entry array cap instead of being cut off. Steam's \"verify integrity of game files\" undoes this — just remove the limit again here." +
                "\n\nBackup of the original exe:\n" + backupPath +
                "\n\nUse \"Restore array limit\" in Settings → Game Patches to undo this at any time.";
            return result;
        }

        public static PatchResult RestoreArrayLimit(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so nothing was changed — this card only patches Borderlands 2 and The Pre-Sequel.";
                return result;
            }

            if (GameRunningCheck.IsGameRunning(profile.ProcessName) == true)
            {
                result.Message = profile.DisplayName + " is still running. Quit the game first, then restore.";
                return result;
            }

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

            int version = GetExeVersion(exePath, profile);
            var limitSite = profile.ArrayLimitGroup.Sites[0];
            var messageSite = profile.ArrayLimitGroup.Sites[1];

            int offset;
            var limitForm = ClassifySite(current, limitSite, version, out offset);
            var messageForm = ClassifySite(current, messageSite, version, out offset);

            if (limitForm == SiteForm.Unknown || limitForm == SiteForm.Ambiguous)
            {
                result.Message = "Array limit: " + StateRefusalMessage(FormToPatchState(limitForm));
                return result;
            }

            if (messageForm == SiteForm.Unknown || messageForm == SiteForm.Ambiguous)
            {
                result.Message = "Array limit message: " + StateRefusalMessage(FormToPatchState(messageForm));
                return result;
            }

            bool reverseLimit = limitForm != SiteForm.Stock;
            bool reverseMessage = messageForm != SiteForm.Stock;

            if (reverseLimit == false && reverseMessage == false)
            {
                result.Success = true;
                result.Message = "This exe already has the stock 100-entry array cap. Nothing to restore.";
                return result;
            }

            var restored = (byte[])current.Clone();
            var ranges = new List<int[]>();
            if ((reverseLimit == true &&
                    ReverseSitePatch(current, restored, limitSite, version, ranges) == false) ||
                (reverseMessage == true &&
                    ReverseSitePatch(current, restored, messageSite, version, ranges) == false))
            {
                result.Message = "An array-limit patch site stopped resolving while the restore was being prepared, so nothing was written.";
                return result;
            }

            string backupPath;
            string backupError;
            if (TryCreateBackup(exePath, current, out backupPath, out backupError) == false)
            {
                result.Message = "A backup of the current exe could not be written, so nothing was changed. " + backupError;
                return result;
            }

            result.BackupPath = backupPath;

            string writeError;
            if (WriteAndVerifyImage(
                    exePath, restored, ranges, backupPath, out writeError) == false)
            {
                result.Message = "The array-limit restore did not go in (" + writeError + "). The exe was put back as it was.";
                return result;
            }

            var check = new ArrayLimitState();
            try
            {
                FillArrayLimitSiteStates(
                    ReadExeBytes(exePath), profile, version, check);
            }
            catch
            {
                check.LimitState = PatchState.Unreadable;
                check.MessageState = PatchState.Unreadable;
            }

            if (check.LimitState != PatchState.Enabled ||
                check.MessageState != PatchState.Enabled)
            {
                RestoreFromBackupFile(exePath, backupPath);
                result.Message = "The array-limit restore wrote but the sites did not read back as stock, so the exe was put back as it was.";
                return result;
            }

            var notes = new List<string>();
            if (reverseLimit == true)
            {
                notes.Add("100-entry array cap back on");
            }

            if (reverseMessage == true)
            {
                notes.Add("truncation warning restored");
            }

            result.Success = true;
            result.Message = "Array limit restored in " + profile.ExeFileName + ": " +
                string.Join(", ", notes.ToArray()) +
                ".\n\nThe patched exe was backed up first:\n" + backupPath;
            return result;
        }

        // ----------------------------------------------------------------
        // Infinite-ammo card: state, enable, restore
        // ----------------------------------------------------------------

        // Per-site infinite-ammo state for the Settings
        // card. ClampState/CaveState reuse PatchState:
        // Enabled = stock bytes (ammo runs out), Disabled
        // = patched (pools pinned). Both sites must agree
        // at the verified distance apart; anything else
        // reads as an unknown build.
        internal sealed class InfiniteAmmoState
        {
            public PatchState ClampState = PatchState.ExeMissing;
            public PatchState CaveState = PatchState.ExeMissing;
            public bool DragonKeepStandalone;
        }

        public static InfiniteAmmoState GetInfiniteAmmoState(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var state = new InfiniteAmmoState();
            state.DragonKeepStandalone = IsDragonKeepStandalone(exePath);

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                return state;
            }

            byte[] bytes;
            try
            {
                bytes = ReadExeBytes(exePath);
            }
            catch
            {
                state.ClampState = PatchState.Unreadable;
                state.CaveState = PatchState.Unreadable;
                return state;
            }

            FillInfiniteAmmoSiteStates(
                bytes, profile, GetExeVersion(exePath, profile), state);
            return state;
        }

        private static void FillInfiniteAmmoSiteStates(
            byte[] bytes, PatchProfile profile, int version,
            InfiniteAmmoState state)
        {
            var clampSite = profile.InfiniteAmmoGroup.Sites[0];
            var caveSite = profile.InfiniteAmmoGroup.Sites[1];

            int clampOffset;
            var clampForm = ClassifySite(bytes, clampSite, version, out clampOffset);
            int caveOffset;
            var caveForm = ClassifySite(bytes, caveSite, version, out caveOffset);

            state.ClampState = FormToPatchState(clampForm);
            state.CaveState = FormToPatchState(caveForm);

            // The baked jumps only land right at the
            // verified distance. Both sites resolving
            // anywhere else means a build this patch was
            // never verified on — report it as unknown
            // rather than patching a jump into the dark.
            if (clampOffset >= 0 && caveOffset >= 0 &&
                caveOffset - clampOffset != profile.InfiniteAmmoCaveDistance)
            {
                state.ClampState = PatchState.UnknownBuild;
                state.CaveState = PatchState.UnknownBuild;
            }
        }

        public static PatchResult EnableInfiniteAmmo(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so the infinite-ammo patch was not applied — this card only patches Borderlands 2 and The Pre-Sequel. Nothing was changed.";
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

            int version = GetExeVersion(exePath, profile);
            var clampSite = profile.InfiniteAmmoGroup.Sites[0];
            var caveSite = profile.InfiniteAmmoGroup.Sites[1];

            var state = new InfiniteAmmoState();
            FillInfiniteAmmoSiteStates(original, profile, version, state);

            if (state.ClampState != PatchState.Enabled &&
                state.ClampState != PatchState.Disabled)
            {
                result.Message = "Infinite ammo: " + StateRefusalMessage(state.ClampState);
                return result;
            }

            if (state.CaveState != PatchState.Enabled &&
                state.CaveState != PatchState.Disabled)
            {
                result.Message = "Infinite ammo: " + StateRefusalMessage(state.CaveState);
                return result;
            }

            bool patchClamp = state.ClampState == PatchState.Enabled;
            bool patchCave = state.CaveState == PatchState.Enabled;

            if (patchClamp == false && patchCave == false)
            {
                result.Success = true;
                result.Message = "Infinite ammo is already on in this exe. Nothing to do.";
                return result;
            }

            var patched = (byte[])original.Clone();
            var ranges = new List<int[]>();
            if ((patchClamp == true &&
                    ApplySitePatch(original, patched, clampSite, version, ranges) == false) ||
                (patchCave == true &&
                    ApplySitePatch(original, patched, caveSite, version, ranges) == false))
            {
                result.Message = "An infinite-ammo patch site stopped resolving while the patch was being prepared, so nothing was written.";
                return result;
            }

            string backupPath;
            string backupError;
            if (TryCreateBackup(exePath, original, out backupPath, out backupError) == false)
            {
                result.Message = "A backup of " + profile.ExeFileName + " could not be written, so nothing was patched. " + backupError;
                return result;
            }

            result.BackupPath = backupPath;

            string writeError;
            if (WriteAndVerifyImage(
                    exePath, patched, ranges, backupPath, out writeError) == false)
            {
                result.Message = "The infinite-ammo patch did not go in (" + writeError + "). The original exe was restored from the backup.";
                return result;
            }

            // Belt and braces: both sites must now read as
            // patched, not just byte-equal to the image.
            var check = new InfiniteAmmoState();
            try
            {
                FillInfiniteAmmoSiteStates(
                    ReadExeBytes(exePath), profile, version, check);
            }
            catch
            {
                check.ClampState = PatchState.Unreadable;
                check.CaveState = PatchState.Unreadable;
            }

            if (check.ClampState != PatchState.Disabled ||
                check.CaveState != PatchState.Disabled)
            {
                RestoreFromBackupFile(exePath, backupPath);
                result.Message = "The infinite-ammo patch wrote but the sites did not read back as patched, so the original exe was restored from the backup.";
                return result;
            }

            result.Success = true;
            result.Message = "Infinite ammo is on in " + profile.ExeFileName +
                ": ammo pools (grenades included) no longer go down, so firing never empties your reserve. The clip still counts down and reloads like normal — the reload just always refills from a reserve that never runs out. Health, shields" +
                (profile.Game == GameKind.PreSequel ? ", oxygen" : "") +
                " and experience are untouched.\n\nIf a pool is empty when you turn this on, pick up that ammo once — from there it never runs out. Steam's \"verify integrity of game files\" undoes this — just turn it on again here." +
                "\n\nBackup of the original exe:\n" + backupPath +
                "\n\nUse \"Restore infinite ammo\" in Settings → Game Patches to undo this at any time.";
            return result;
        }

        public static PatchResult RestoreInfiniteAmmo(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so nothing was changed — this card only patches Borderlands 2 and The Pre-Sequel.";
                return result;
            }

            if (GameRunningCheck.IsGameRunning(profile.ProcessName) == true)
            {
                result.Message = profile.DisplayName + " is still running. Quit the game first, then restore.";
                return result;
            }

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

            int version = GetExeVersion(exePath, profile);
            var clampSite = profile.InfiniteAmmoGroup.Sites[0];
            var caveSite = profile.InfiniteAmmoGroup.Sites[1];

            var state = new InfiniteAmmoState();
            FillInfiniteAmmoSiteStates(current, profile, version, state);

            if (state.ClampState != PatchState.Enabled &&
                state.ClampState != PatchState.Disabled)
            {
                result.Message = "Infinite ammo: " + StateRefusalMessage(state.ClampState);
                return result;
            }

            if (state.CaveState != PatchState.Enabled &&
                state.CaveState != PatchState.Disabled)
            {
                result.Message = "Infinite ammo: " + StateRefusalMessage(state.CaveState);
                return result;
            }

            bool reverseClamp = state.ClampState == PatchState.Disabled;
            bool reverseCave = state.CaveState == PatchState.Disabled;

            if (reverseClamp == false && reverseCave == false)
            {
                result.Success = true;
                result.Message = "This exe already has stock ammo behaviour. Nothing to restore.";
                return result;
            }

            var restored = (byte[])current.Clone();
            var ranges = new List<int[]>();
            if ((reverseClamp == true &&
                    ReverseSitePatch(current, restored, clampSite, version, ranges) == false) ||
                (reverseCave == true &&
                    ReverseSitePatch(current, restored, caveSite, version, ranges) == false))
            {
                result.Message = "An infinite-ammo patch site stopped resolving while the restore was being prepared, so nothing was written.";
                return result;
            }

            string backupPath;
            string backupError;
            if (TryCreateBackup(exePath, current, out backupPath, out backupError) == false)
            {
                result.Message = "A backup of the current exe could not be written, so nothing was changed. " + backupError;
                return result;
            }

            result.BackupPath = backupPath;

            string writeError;
            if (WriteAndVerifyImage(
                    exePath, restored, ranges, backupPath, out writeError) == false)
            {
                result.Message = "The infinite-ammo restore did not go in (" + writeError + "). The exe was put back as it was.";
                return result;
            }

            var check = new InfiniteAmmoState();
            try
            {
                FillInfiniteAmmoSiteStates(
                    ReadExeBytes(exePath), profile, version, check);
            }
            catch
            {
                check.ClampState = PatchState.Unreadable;
                check.CaveState = PatchState.Unreadable;
            }

            if (check.ClampState != PatchState.Enabled ||
                check.CaveState != PatchState.Enabled)
            {
                RestoreFromBackupFile(exePath, backupPath);
                result.Message = "The infinite-ammo restore wrote but the sites did not read back as stock, so the exe was put back as it was.";
                return result;
            }

            result.Success = true;
            result.Message = "Infinite ammo restored in " + profile.ExeFileName +
                ": ammo pools go down when you fire again, exactly like stock." +
                "\n\nThe patched exe was backed up first:\n" + backupPath;
            return result;
        }

        // ----------------------------------------------------------------
        // Value patches: currency caps + backpack/vault space
        // ----------------------------------------------------------------

        private enum ValueResolve
        {
            Found,
            Unknown,
            Ambiguous,
            NotCovered,
        }

        private static int ReadInt32LE(byte[] bytes, int offset)
        {
            return bytes[offset] |
                (bytes[offset + 1] << 8) |
                (bytes[offset + 2] << 16) |
                (bytes[offset + 3] << 24);
        }

        private static void WriteInt32LE(byte[] bytes, int offset, int value)
        {
            bytes[offset] = (byte)(value & 0xFF);
            bytes[offset + 1] = (byte)((value >> 8) & 0xFF);
            bytes[offset + 2] = (byte)((value >> 16) & 0xFF);
            bytes[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static int ReadSlotValue(byte[] bytes, ValueSlot slot, int anchorOffset)
        {
            int offset = anchorOffset + slot.OffsetFromAnchor;
            return slot.Size == 1 ? bytes[offset] : ReadInt32LE(bytes, offset);
        }

        private static bool IntArraysEqual(int[] a, int[] b)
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

        // The currency layout for this exe version, or null
        // when no layout covers it (the pre-UHD Pre-Sequel
        // build — see TpsCurrencyUhdLayout).
        private static ValueLayout CurrencyLayoutFor(PatchProfile profile, int version)
        {
            foreach (var layout in profile.CurrencyLayouts)
            {
                if (version >= layout.MinVersion && version <= layout.MaxVersion)
                {
                    return layout;
                }
            }

            return null;
        }

        // Resolves a value table: the anchor must match
        // exactly once and every slot must read inside its
        // sanity range. Anything else refuses whole — a
        // repetitive anchor plus a guessed table is how the
        // wrong bytes get written.
        private static ValueResolve ResolveValueLayout(
            byte[] bytes, ValueLayout layout, int version,
            out int anchorOffset, out int[] values)
        {
            anchorOffset = -1;
            values = null;

            if (layout == null ||
                version < layout.MinVersion ||
                version > layout.MaxVersion)
            {
                return ValueResolve.NotCovered;
            }

            var matches = FindPattern(bytes, layout.AnchorPattern);
            if (matches.Count == 0)
            {
                return ValueResolve.Unknown;
            }

            if (matches.Count > 1)
            {
                return ValueResolve.Ambiguous;
            }

            anchorOffset = matches[0];
            values = new int[layout.Slots.Length];
            for (int i = 0; i < layout.Slots.Length; i++)
            {
                var slot = layout.Slots[i];
                int offset = anchorOffset + slot.OffsetFromAnchor;
                if (offset < 0 || offset + slot.Size > bytes.Length)
                {
                    return ValueResolve.Unknown;
                }

                int value = ReadSlotValue(bytes, slot, anchorOffset);
                if (value < slot.SanityMinValue || value > slot.SanityMaxValue)
                {
                    return ValueResolve.Unknown;
                }

                values[i] = value;
            }

            return ValueResolve.Found;
        }

        private static PatchState ValueResolveToPatchState(ValueResolve resolve)
        {
            switch (resolve)
            {
                case ValueResolve.Ambiguous:
                    return PatchState.Ambiguous;
                case ValueResolve.NotCovered:
                    return PatchState.NotCovered;
                default:
                    return PatchState.UnknownBuild;
            }
        }

        private static string ValueRefusalMessage(
            ValueResolve resolve, PatchProfile profile, string what)
        {
            if (resolve == ValueResolve.NotCovered)
            {
                return "This " + profile.DisplayName + " exe is a build whose " +
                    what + " table layout could not be verified, so " + what +
                    " patching is off for it rather than guessing. Nothing was changed. The current UHD/2022 builds are covered.";
            }

            return what + ": " + StateRefusalMessage(ValueResolveToPatchState(resolve));
        }

        // Slot metadata for the Settings card (names are the
        // same for every covered version of a game).
        public static string[] CurrencySlotNames(GameKind game)
        {
            var slots = ProfileFor(game).CurrencyLayouts[0].Slots;
            var names = new string[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                names[i] = slots[i].Name;
            }

            return names;
        }

        public static int[] CurrencyStockValues(GameKind game)
        {
            var slots = ProfileFor(game).CurrencyLayouts[0].Slots;
            var values = new int[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                values[i] = slots[i].StockValue;
            }

            return values;
        }

        public static int[] CurrencyMaxValues(GameKind game)
        {
            var slots = ProfileFor(game).CurrencyLayouts[0].Slots;
            var values = new int[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                values[i] = slots[i].MaxValue;
            }

            return values;
        }

        public const int MaxSpaceValue = 9999;

        public static int BackpackStockSpace(GameKind game)
        {
            return StockValueOfSlot(ProfileFor(game).BackpackLayout, "Backpack space");
        }

        public static int VaultStockSpace(GameKind game)
        {
            return StockValueOfSlot(ProfileFor(game).BackpackLayout, "Vault space");
        }

        // Max level bounds for the Settings card. The cap
        // is stored in single bytes, so 255 is the hard
        // ceiling. Borderlands 2's OP levels add on top of
        // the cap (OP10 = +10); past a combined 100, loot
        // and ammo stop spawning correctly and saves can
        // break, so a Borderlands 2 max above 90 earns the
        // OP warning. The Pre-Sequel has no OP levels.
        public const int MaxLevelMaxValue = 255;
        public const int MaxLevelOpSafeMax = 90;

        // The stock cap for display before an exe is read
        // (current builds). GetMaxLevelState reports the
        // version-exact stock cap once an exe resolves —
        // pre-Lilith Borderlands 2 builds stock at 72.
        public static int MaxLevelDefaultStockCap(GameKind game)
        {
            return game == GameKind.Borderlands2 ? 80 : 70;
        }

        private static int StockValueOfSlot(ValueLayout layout, string slotName)
        {
            foreach (var slot in layout.Slots)
            {
                if (slot.Name == slotName)
                {
                    return slot.StockValue;
                }
            }

            return 0;
        }

        // Per-slot currency state for the Settings card.
        // State reuses PatchState: Enabled = the caps are at
        // their restore target (stock, or the values the
        // value record holds), Disabled = the table resolved
        // but a cap differs. Values aligns with
        // CurrencySlotNames and is null unless resolved.
        internal sealed class CurrencyState
        {
            public PatchState State = PatchState.ExeMissing;
            public int[] Values;
            public bool HasRecord;
            public bool DragonKeepStandalone;
        }

        public static CurrencyState GetCurrencyState(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var state = new CurrencyState();
            state.DragonKeepStandalone = IsDragonKeepStandalone(exePath);

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                return state;
            }

            byte[] bytes;
            try
            {
                bytes = ReadExeBytes(exePath);
            }
            catch
            {
                state.State = PatchState.Unreadable;
                return state;
            }

            FillCurrencyState(
                bytes, exePath, profile, GetExeVersion(exePath, profile), state);
            return state;
        }

        private static void FillCurrencyState(
            byte[] bytes, string exePath, PatchProfile profile,
            int version, CurrencyState state)
        {
            var layout = CurrencyLayoutFor(profile, version);
            int anchorOffset;
            int[] values;
            var resolve = ResolveValueLayout(
                bytes, layout, version, out anchorOffset, out values);
            if (resolve != ValueResolve.Found)
            {
                state.State = ValueResolveToPatchState(resolve);
                state.Values = null;
                return;
            }

            state.Values = values;
            var target = ValueRestoreTarget(
                exePath, bytes, layout, version, "currency", out state.HasRecord);
            state.State = IntArraysEqual(values, target) == true
                ? PatchState.Enabled
                : PatchState.Disabled;
        }

        // Backpack/vault state for the Settings card, same
        // PatchState reading as CurrencyState.
        internal sealed class BackpackState
        {
            public PatchState State = PatchState.ExeMissing;
            public int BackpackSpace;
            public int VaultSpace;
            public bool HasRecord;
            public bool DragonKeepStandalone;
        }

        public static BackpackState GetBackpackState(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var state = new BackpackState();
            state.DragonKeepStandalone = IsDragonKeepStandalone(exePath);

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                return state;
            }

            byte[] bytes;
            try
            {
                bytes = ReadExeBytes(exePath);
            }
            catch
            {
                state.State = PatchState.Unreadable;
                return state;
            }

            FillBackpackState(
                bytes, exePath, profile, GetExeVersion(exePath, profile), state);
            return state;
        }

        private static void FillBackpackState(
            byte[] bytes, string exePath, PatchProfile profile,
            int version, BackpackState state)
        {
            var layout = profile.BackpackLayout;
            int anchorOffset;
            int[] values;
            var resolve = ResolveValueLayout(
                bytes, layout, version, out anchorOffset, out values);
            if (resolve != ValueResolve.Found)
            {
                state.State = ValueResolveToPatchState(resolve);
                return;
            }

            state.BackpackSpace = values[1];
            state.VaultSpace = values[3];
            var target = ValueRestoreTarget(
                exePath, bytes, layout, version, "backpack", out state.HasRecord);
            state.State = IntArraysEqual(values, target) == true
                ? PatchState.Enabled
                : PatchState.Disabled;
        }

        // The values Restore writes: the recorded originals
        // when a valid value record exists, else the stock
        // constants.
        private static int[] ValueRestoreTarget(
            string exePath, byte[] bytes, ValueLayout layout,
            int version, string groupName, out bool hasRecord)
        {
            var group = FindValueRecordGroup(
                LoadValueRecord(exePath), bytes, layout, version, groupName);
            hasRecord = group != null;

            var target = new int[layout.Slots.Length];
            for (int i = 0; i < layout.Slots.Length; i++)
            {
                var slot = layout.Slots[i];
                int recorded;
                target[i] = group != null &&
                    group.Values.TryGetValue(slot.Name, out recorded) == true
                    ? recorded
                    : slot.StockValue;
            }

            return target;
        }

        private enum ValueWriteOutcome
        {
            Success,
            BackupFailed,
            WriteFailed,
            RecheckFailed,
        }

        // The shared value-patch write path: timestamped
        // backups first (no backup, no write), write only
        // the value ranges, verify byte-for-byte, then
        // re-resolve the table and check the numbers read
        // back as intended. Any failure puts the backup
        // back.
        private static ValueWriteOutcome ExecuteValuePatch(
            string exePath, byte[] current, byte[] updated,
            List<int[]> ranges, Func<byte[], bool> stateCheck,
            out string backupPath, out string error)
        {
            backupPath = null;
            error = null;

            string backupError;
            if (TryCreateBackup(exePath, current, out backupPath, out backupError) == false)
            {
                error = backupError;
                return ValueWriteOutcome.BackupFailed;
            }

            string writeError;
            if (WriteAndVerifyImage(
                    exePath, updated, ranges, backupPath, out writeError) == false)
            {
                error = writeError;
                return ValueWriteOutcome.WriteFailed;
            }

            bool ok = false;
            try
            {
                ok = stateCheck(ReadExeBytes(exePath));
            }
            catch
            {
                ok = false;
            }

            if (ok == false)
            {
                RestoreFromBackupFile(exePath, backupPath);
                return ValueWriteOutcome.RecheckFailed;
            }

            return ValueWriteOutcome.Success;
        }

        private static string ValueWriteFailureMessage(
            ValueWriteOutcome outcome, PatchProfile profile,
            string what, string error, bool restoring)
        {
            switch (outcome)
            {
                case ValueWriteOutcome.BackupFailed:
                    return "A backup of " + profile.ExeFileName +
                        " could not be written, so nothing was changed. " + error;
                case ValueWriteOutcome.WriteFailed:
                    return "The " + what + (restoring == true ? " restore" : " patch") +
                        " did not go in (" + error + "). The original exe was restored from the backup.";
                default:
                    return "The " + what + (restoring == true ? " restore" : " patch") +
                        " wrote but the values did not read back as intended, so the original exe was restored from the backup.";
            }
        }

        // Writes one slot's value into the updated image,
        // recording the changed range. Returns false when
        // the value is already there.
        private static bool WriteSlotValue(
            byte[] updated, ValueSlot slot, int anchorOffset,
            int value, List<int[]> ranges)
        {
            int offset = anchorOffset + slot.OffsetFromAnchor;
            if (slot.Size == 1)
            {
                if (updated[offset] == (byte)value)
                {
                    return false;
                }

                updated[offset] = (byte)value;
            }
            else
            {
                if (ReadInt32LE(updated, offset) == value)
                {
                    return false;
                }

                WriteInt32LE(updated, offset, value);
            }

            ranges.Add(new[] { offset, slot.Size });
            return true;
        }

        private static string FormatValue(int value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        public static PatchResult ApplyCurrencyCaps(
            string exePath, GameKind game, int[] requested)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so the currency caps were not changed — this card only patches Borderlands 2 and The Pre-Sequel. Nothing was changed.";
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

            int version = GetExeVersion(exePath, profile);
            var layout = CurrencyLayoutFor(profile, version);
            int anchorOffset;
            int[] current;
            var resolve = ResolveValueLayout(
                original, layout, version, out anchorOffset, out current);
            if (resolve != ValueResolve.Found)
            {
                result.Message = ValueRefusalMessage(resolve, profile, "currency caps");
                return result;
            }

            if (requested == null || requested.Length != layout.Slots.Length)
            {
                result.Message = "The currency cap values did not line up with this game's currencies, so nothing was changed.";
                return result;
            }

            for (int i = 0; i < layout.Slots.Length; i++)
            {
                var slot = layout.Slots[i];
                if (requested[i] < slot.MinValue || requested[i] > slot.MaxValue)
                {
                    result.Message = "The " + slot.Name.ToLowerInvariant() +
                        " must be between " + FormatValue(slot.MinValue) +
                        " and " + FormatValue(slot.MaxValue) +
                        ", so nothing was changed.";
                    return result;
                }
            }

            var updated = (byte[])original.Clone();
            var ranges = new List<int[]>();
            var notes = new List<string>();
            for (int i = 0; i < layout.Slots.Length; i++)
            {
                var slot = layout.Slots[i];
                if (WriteSlotValue(updated, slot, anchorOffset, requested[i], ranges) == true)
                {
                    notes.Add(slot.Name + " " + FormatValue(current[i]) +
                        " → " + FormatValue(requested[i]));
                }
            }

            if (ranges.Count == 0)
            {
                result.Success = true;
                result.Message = "The currency caps in this exe already match the values above. Nothing to do.";
                return result;
            }

            var wanted = (int[])requested.Clone();
            string backupPath;
            string error;
            var outcome = ExecuteValuePatch(
                exePath, original, updated, ranges,
                checkBytes =>
                {
                    int checkAnchor;
                    int[] checkValues;
                    return ResolveValueLayout(
                        checkBytes, layout, version,
                        out checkAnchor, out checkValues) == ValueResolve.Found &&
                        IntArraysEqual(checkValues, wanted) == true;
                },
                out backupPath, out error);
            if (outcome != ValueWriteOutcome.Success)
            {
                result.Message = ValueWriteFailureMessage(
                    outcome, profile, "currency cap", error, false);
                return result;
            }

            result.BackupPath = backupPath;

            bool recorded = RecordValueOriginals(
                exePath, original, layout, version, "currency", current);

            result.Success = true;
            result.Message = "Currency caps updated in " + profile.ExeFileName + ": " +
                string.Join(", ", notes.ToArray()) +
                ".\n\nCharacters can now hold that much before the game stops counting. Steam's \"verify integrity of game files\" undoes this — just apply the caps again here." +
                (recorded == true
                    ? ""
                    : "\n\nNote: the original cap values could not be recorded, so Restore will write the stock caps instead of the exact numbers that were here.") +
                "\n\nBackup of the original exe:\n" + backupPath +
                "\n\nUse \"Restore currency caps\" in Settings → Game Patches to put the original caps back.";
            return result;
        }

        public static PatchResult RestoreCurrencyCaps(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so nothing was changed — this card only patches Borderlands 2 and The Pre-Sequel.";
                return result;
            }

            if (GameRunningCheck.IsGameRunning(profile.ProcessName) == true)
            {
                result.Message = profile.DisplayName + " is still running. Quit the game first, then restore.";
                return result;
            }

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

            int version = GetExeVersion(exePath, profile);
            var layout = CurrencyLayoutFor(profile, version);
            int anchorOffset;
            int[] currentValues;
            var resolve = ResolveValueLayout(
                current, layout, version, out anchorOffset, out currentValues);
            if (resolve != ValueResolve.Found)
            {
                result.Message = ValueRefusalMessage(resolve, profile, "currency caps");
                return result;
            }

            bool hasRecord;
            var target = ValueRestoreTarget(
                exePath, current, layout, version, "currency", out hasRecord);

            if (IntArraysEqual(currentValues, target) == true)
            {
                RemoveValueRecordGroup(exePath, "currency");
                result.Success = true;
                result.Message = "The currency caps in this exe are already at their original values. Nothing to restore.";
                return result;
            }

            var restored = (byte[])current.Clone();
            var ranges = new List<int[]>();
            var notes = new List<string>();
            for (int i = 0; i < layout.Slots.Length; i++)
            {
                var slot = layout.Slots[i];
                if (WriteSlotValue(restored, slot, anchorOffset, target[i], ranges) == true)
                {
                    notes.Add(slot.Name + " back to " + FormatValue(target[i]));
                }
            }

            string backupPath;
            string error;
            var outcome = ExecuteValuePatch(
                exePath, current, restored, ranges,
                checkBytes =>
                {
                    int checkAnchor;
                    int[] checkValues;
                    return ResolveValueLayout(
                        checkBytes, layout, version,
                        out checkAnchor, out checkValues) == ValueResolve.Found &&
                        IntArraysEqual(checkValues, target) == true;
                },
                out backupPath, out error);
            if (outcome != ValueWriteOutcome.Success)
            {
                result.Message = ValueWriteFailureMessage(
                    outcome, profile, "currency cap", error, true);
                return result;
            }

            result.BackupPath = backupPath;
            RemoveValueRecordGroup(exePath, "currency");

            result.Success = true;
            result.Message = "Currency caps restored in " + profile.ExeFileName + ": " +
                string.Join(", ", notes.ToArray()) +
                (hasRecord == true
                    ? ".\n\nThose are the exact numbers that were in the exe before this editor first changed them."
                    : ".\n\nNo recorded originals were found, so the stock caps were written.") +
                "\n\nThe patched exe was backed up first:\n" + backupPath;
            return result;
        }

        public static PatchResult ApplyBackpackSpace(
            string exePath, GameKind game, int backpackSpace, int vaultSpace)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so the backpack and bank space was not changed — this card only patches Borderlands 2 and The Pre-Sequel. Nothing was changed.";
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

            int version = GetExeVersion(exePath, profile);
            var layout = profile.BackpackLayout;
            int anchorOffset;
            int[] current;
            var resolve = ResolveValueLayout(
                original, layout, version, out anchorOffset, out current);
            if (resolve != ValueResolve.Found)
            {
                result.Message = ValueRefusalMessage(resolve, profile, "backpack space");
                return result;
            }

            // Slots: backpack trigger, backpack space, vault
            // trigger, vault space. Triggers always go back
            // to stock so the chosen space takes over exactly
            // when the SDUs max out.
            var wanted = new[]
            {
                layout.Slots[0].StockValue,
                backpackSpace,
                layout.Slots[2].StockValue,
                vaultSpace,
            };

            for (int i = 0; i < layout.Slots.Length; i++)
            {
                var slot = layout.Slots[i];
                if (wanted[i] < slot.MinValue || wanted[i] > slot.MaxValue)
                {
                    result.Message = "The " + slot.Name.ToLowerInvariant() +
                        " must be between " + FormatValue(slot.MinValue) +
                        " and " + FormatValue(slot.MaxValue) +
                        ", so nothing was changed.";
                    return result;
                }
            }

            var updated = (byte[])original.Clone();
            var ranges = new List<int[]>();
            var notes = new List<string>();
            if (WriteSlotValue(updated, layout.Slots[1], anchorOffset, backpackSpace, ranges) == true)
            {
                notes.Add("backpack " + FormatValue(current[1]) +
                    " → " + FormatValue(backpackSpace) + " slots");
            }

            if (WriteSlotValue(updated, layout.Slots[3], anchorOffset, vaultSpace, ranges) == true)
            {
                notes.Add("bank " + FormatValue(current[3]) +
                    " → " + FormatValue(vaultSpace) + " slots");
            }

            WriteSlotValue(updated, layout.Slots[0], anchorOffset, wanted[0], ranges);
            WriteSlotValue(updated, layout.Slots[2], anchorOffset, wanted[2], ranges);

            if (ranges.Count == 0)
            {
                result.Success = true;
                result.Message = "The backpack and bank space in this exe already match the values above. Nothing to do.";
                return result;
            }

            string backupPath;
            string error;
            var outcome = ExecuteValuePatch(
                exePath, original, updated, ranges,
                checkBytes =>
                {
                    int checkAnchor;
                    int[] checkValues;
                    return ResolveValueLayout(
                        checkBytes, layout, version,
                        out checkAnchor, out checkValues) == ValueResolve.Found &&
                        IntArraysEqual(checkValues, wanted) == true;
                },
                out backupPath, out error);
            if (outcome != ValueWriteOutcome.Success)
            {
                result.Message = ValueWriteFailureMessage(
                    outcome, profile, "backpack space", error, false);
                return result;
            }

            result.BackupPath = backupPath;

            bool recorded = RecordValueOriginals(
                exePath, original, layout, version, "backpack", current);

            result.Success = true;
            result.Message = "Backpack and bank space updated in " + profile.ExeFileName + ": " +
                (notes.Count > 0
                    ? string.Join(", ", notes.ToArray())
                    : "space triggers put back to stock so the space below applies") +
                ".\n\nThe bigger space applies once the matching SDUs are bought in game — the space takes over when your SDU capacity maxes out, so buy the SDUs and the extra slots open up. Steam's \"verify integrity of game files\" undoes this — just apply the space again here." +
                (recorded == true
                    ? ""
                    : "\n\nNote: the original space values could not be recorded, so Restore will write the stock space instead of the exact numbers that were here.") +
                "\n\nBackup of the original exe:\n" + backupPath +
                "\n\nUse \"Restore space\" in Settings → Game Patches to put the original space back.";
            return result;
        }

        public static PatchResult RestoreBackpackSpace(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so nothing was changed — this card only patches Borderlands 2 and The Pre-Sequel.";
                return result;
            }

            if (GameRunningCheck.IsGameRunning(profile.ProcessName) == true)
            {
                result.Message = profile.DisplayName + " is still running. Quit the game first, then restore.";
                return result;
            }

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

            int version = GetExeVersion(exePath, profile);
            var layout = profile.BackpackLayout;
            int anchorOffset;
            int[] currentValues;
            var resolve = ResolveValueLayout(
                current, layout, version, out anchorOffset, out currentValues);
            if (resolve != ValueResolve.Found)
            {
                result.Message = ValueRefusalMessage(resolve, profile, "backpack space");
                return result;
            }

            bool hasRecord;
            var target = ValueRestoreTarget(
                exePath, current, layout, version, "backpack", out hasRecord);

            if (IntArraysEqual(currentValues, target) == true)
            {
                RemoveValueRecordGroup(exePath, "backpack");
                result.Success = true;
                result.Message = "The backpack and bank space in this exe are already at their original values. Nothing to restore.";
                return result;
            }

            var restored = (byte[])current.Clone();
            var ranges = new List<int[]>();
            var notes = new List<string>();
            for (int i = 0; i < layout.Slots.Length; i++)
            {
                var slot = layout.Slots[i];
                if (WriteSlotValue(restored, slot, anchorOffset, target[i], ranges) == true &&
                    slot.Size == 4)
                {
                    notes.Add(slot.Name.ToLowerInvariant() + " back to " +
                        FormatValue(target[i]) + " slots");
                }
            }

            string backupPath;
            string error;
            var outcome = ExecuteValuePatch(
                exePath, current, restored, ranges,
                checkBytes =>
                {
                    int checkAnchor;
                    int[] checkValues;
                    return ResolveValueLayout(
                        checkBytes, layout, version,
                        out checkAnchor, out checkValues) == ValueResolve.Found &&
                        IntArraysEqual(checkValues, target) == true;
                },
                out backupPath, out error);
            if (outcome != ValueWriteOutcome.Success)
            {
                result.Message = ValueWriteFailureMessage(
                    outcome, profile, "backpack space", error, true);
                return result;
            }

            result.BackupPath = backupPath;
            RemoveValueRecordGroup(exePath, "backpack");

            result.Success = true;
            result.Message = "Backpack and bank space restored in " + profile.ExeFileName + ": " +
                (notes.Count > 0
                    ? string.Join(", ", notes.ToArray())
                    : "space triggers back to stock") +
                (hasRecord == true
                    ? ".\n\nThose are the exact numbers that were in the exe before this editor first changed them."
                    : ".\n\nNo recorded originals were found, so the stock space was written.") +
                "\n\nThe patched exe was backed up first:\n" + backupPath;
            return result;
        }

        // ----------------------------------------------------------------
        // Max level: state, apply, restore
        // ----------------------------------------------------------------
        //
        // Four sites (see the site data above): LevelCheck1
        // (vestigial 0x32, verified only), LevelCheck2 (the
        // base-cap call, replaced with `mov eax, <v>`), the
        // scaling global (one DLC-cap byte), and the enemy
        // clamp (`jge` NOPed). The two cap computations
        // must agree, so status requires LevelCheck2 and
        // the scaling byte to decode to the same max.
        // State reuses PatchState: Enabled = stock cap,
        // Disabled = raised cap (CurrentMax says to what).

        internal sealed class MaxLevelState
        {
            public PatchState State = PatchState.ExeMissing;
            public int CurrentMax = -1;
            public int StockMax = -1;
            public bool HasRecord;
            public bool DragonKeepStandalone;

            // True when RestoreMaxLevel can run: a clean
            // raised cap, or a mixed state where every site
            // still resolved (restore writes the stock
            // forms back site by site).
            public bool CanRestore;
        }

        public static MaxLevelState GetMaxLevelState(string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var state = new MaxLevelState();
            state.DragonKeepStandalone = IsDragonKeepStandalone(exePath);
            state.StockMax = MaxLevelDefaultStockCap(game);

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                return state;
            }

            byte[] bytes;
            try
            {
                bytes = ReadExeBytes(exePath);
            }
            catch
            {
                state.State = PatchState.Unreadable;
                return state;
            }

            int version = GetExeVersion(exePath, profile);
            var resolution = ResolveMaxLevel(bytes, profile, version);
            state.State = resolution.State;
            state.CurrentMax = resolution.CurrentMax;
            state.StockMax = resolution.StockMax;
            state.HasRecord =
                ValidMaxLevelRecord(exePath, bytes, resolution) != null;
            state.CanRestore =
                resolution.State == PatchState.Disabled ||
                (resolution.State == PatchState.Ambiguous &&
                    resolution.FailedSite == null);
            return state;
        }

        private enum MaxLevelSiteForm
        {
            Stock,
            Patched,
            Unknown,
            Ambiguous,
        }

        private sealed class MaxLevelResolution
        {
            public PatchState State = PatchState.UnknownBuild;
            public int CurrentMax = -1;
            public int StockMax = -1;
            public int LevelCheck1Offset = -1;
            public int LevelCheck2Offset = -1;
            public int ScalingOffset = -1;
            public int EnemyOffset = -1;
            public MaxLevelSiteForm LevelCheck1Form = MaxLevelSiteForm.Unknown;
            public MaxLevelSiteForm LevelCheck2Form = MaxLevelSiteForm.Unknown;
            public MaxLevelSiteForm ScalingForm = MaxLevelSiteForm.Unknown;
            public MaxLevelSiteForm EnemyForm = MaxLevelSiteForm.Unknown;

            // Display name of the site that refused, when a
            // single site is to blame. Null for mixed states
            // (every site resolved, but not to one answer).
            public string FailedSite;
        }

        private static MaxLevelResolution ResolveMaxLevel(
            byte[] bytes, PatchProfile profile, int version)
        {
            var resolution = new MaxLevelResolution();
            resolution.StockMax = MaxLevelStockCap(profile.Game, version);

            var pe = ParsePeImage(bytes);

            int offset;
            resolution.LevelCheck1Form = ResolveLevelCheck1Site(
                bytes, profile, version, out offset);
            resolution.LevelCheck1Offset = offset;

            int levelCheck2Max;
            resolution.LevelCheck2Form = ResolveLevelCheck2Site(
                bytes, profile, version, pe, out offset, out levelCheck2Max);
            resolution.LevelCheck2Offset = offset;

            int scalingMax;
            resolution.ScalingForm = ResolveScalingSite(
                bytes, profile, version, out offset, out scalingMax);
            resolution.ScalingOffset = offset;

            resolution.EnemyForm = ResolveEnemySite(
                bytes, profile, version, out offset);
            resolution.EnemyOffset = offset;

            var forms = new[]
            {
                resolution.LevelCheck1Form,
                resolution.LevelCheck2Form,
                resolution.ScalingForm,
                resolution.EnemyForm,
            };
            var names = new[]
            {
                "level-check 1", "level-check 2", "scaling", "enemy-scaling",
            };

            for (int i = 0; i < forms.Length; i++)
            {
                if (forms[i] == MaxLevelSiteForm.Ambiguous)
                {
                    resolution.State = PatchState.Ambiguous;
                    resolution.FailedSite = names[i];
                    return resolution;
                }
            }

            for (int i = 0; i < forms.Length; i++)
            {
                if (forms[i] == MaxLevelSiteForm.Unknown)
                {
                    resolution.State = PatchState.UnknownBuild;
                    resolution.FailedSite = names[i];
                    return resolution;
                }
            }

            // Every site resolved. LevelCheck1 is vestigial
            // (0x32 either way), so the verdict comes from
            // the other three.
            if (resolution.LevelCheck2Form == MaxLevelSiteForm.Stock &&
                resolution.ScalingForm == MaxLevelSiteForm.Stock &&
                resolution.EnemyForm == MaxLevelSiteForm.Stock)
            {
                resolution.State = PatchState.Enabled;
                resolution.CurrentMax = resolution.StockMax;
                return resolution;
            }

            if (resolution.LevelCheck2Form == MaxLevelSiteForm.Patched &&
                resolution.ScalingForm == MaxLevelSiteForm.Patched &&
                resolution.EnemyForm == MaxLevelSiteForm.Patched &&
                levelCheck2Max == scalingMax)
            {
                resolution.State = PatchState.Disabled;
                resolution.CurrentMax = levelCheck2Max;
                return resolution;
            }

            resolution.State = PatchState.Ambiguous;
            return resolution;
        }

        private static MaxLevelSiteSpec MaxLevelSpecFor(
            MaxLevelSiteSpec[] specs, int version)
        {
            foreach (var spec in specs)
            {
                if (version >= spec.MinVersion && version <= spec.MaxVersion)
                {
                    return spec;
                }
            }

            return null;
        }

        private static MaxLevelSiteForm ResolveLevelCheck1Site(
            byte[] bytes, PatchProfile profile, int version, out int offset)
        {
            offset = -1;

            var spec = MaxLevelSpecFor(profile.MaxLevel.LevelCheck1Specs, version);
            if (spec == null)
            {
                return MaxLevelSiteForm.Unknown;
            }

            var matches = FindPattern(bytes, spec.Pattern);
            if (matches.Count > 1)
            {
                return MaxLevelSiteForm.Ambiguous;
            }

            if (matches.Count == 0)
            {
                return MaxLevelSiteForm.Unknown;
            }

            int site = matches[0] + spec.SiteDelta;
            if (site < 0 || site >= bytes.Length || bytes[site] != 0x32)
            {
                return MaxLevelSiteForm.Unknown;
            }

            offset = site;
            return MaxLevelSiteForm.Stock;
        }

        private static MaxLevelSiteForm ResolveLevelCheck2Site(
            byte[] bytes, PatchProfile profile, int version, PeImage pe,
            out int offset, out int decodedMax)
        {
            offset = -1;
            decodedMax = -1;

            var matches = FindPattern(bytes, _LevelCheck2Pattern);
            if (matches.Count > 1)
            {
                return MaxLevelSiteForm.Ambiguous;
            }

            if (matches.Count == 0)
            {
                return MaxLevelSiteForm.Unknown;
            }

            int site = matches[0] + 13;
            if (site + 5 > bytes.Length)
            {
                return MaxLevelSiteForm.Unknown;
            }

            if (bytes[site] == 0xE8)
            {
                // Stock only when the call still lands on
                // the game's own `return 50` base-cap
                // function — the pre-image that keeps a
                // wrong-build derivation from writing.
                var callBytes = SliceBytes(bytes, site, 5);
                if (LevelCheck2CallTargetsBaseCap(
                        bytes, pe, site, callBytes) == false)
                {
                    return MaxLevelSiteForm.Unknown;
                }

                offset = site;
                decodedMax = MaxLevelStockCap(profile.Game, version);
                return MaxLevelSiteForm.Stock;
            }

            if (bytes[site] == 0xB8 &&
                bytes[site + 2] == 0 &&
                bytes[site + 3] == 0 &&
                bytes[site + 4] == 0)
            {
                int max = MaxLevelFromLevelCheck2Value(
                    profile.Game, version, bytes[site + 1]);
                if (max < MaxLevelStockCap(profile.Game, version) ||
                    max > MaxLevelMaxValue)
                {
                    return MaxLevelSiteForm.Unknown;
                }

                offset = site;
                decodedMax = max;
                return MaxLevelSiteForm.Patched;
            }

            return MaxLevelSiteForm.Unknown;
        }

        private static MaxLevelSiteForm ResolveScalingSite(
            byte[] bytes, PatchProfile profile, int version,
            out int offset, out int decodedMax)
        {
            offset = -1;
            decodedMax = -1;

            var spec = MaxLevelSpecFor(profile.MaxLevel.ScalingSpecs, version);
            if (spec == null)
            {
                return MaxLevelSiteForm.Unknown;
            }

            var matches = FindPattern(bytes, spec.Pattern);
            if (matches.Count > 1)
            {
                return MaxLevelSiteForm.Ambiguous;
            }

            if (matches.Count == 0)
            {
                return MaxLevelSiteForm.Unknown;
            }

            int site = matches[0] + spec.SiteDelta;
            if (site < 0 || site + 12 > bytes.Length)
            {
                return MaxLevelSiteForm.Unknown;
            }

            if (MaxLevelScalingNeighboursOk(
                    bytes, profile.Game, version, site) == false)
            {
                return MaxLevelSiteForm.Unknown;
            }

            int value = ReadInt32LE(bytes, site);
            if (value == MaxLevelScalingStockByte(profile.Game))
            {
                offset = site;
                decodedMax = MaxLevelStockCap(profile.Game, version);
                return MaxLevelSiteForm.Stock;
            }

            int max = value + MaxLevelScalingK(profile.Game, version);
            if (value < 0 || value > 255 ||
                max <= MaxLevelStockCap(profile.Game, version) ||
                max > MaxLevelMaxValue)
            {
                return MaxLevelSiteForm.Unknown;
            }

            offset = site;
            decodedMax = max;
            return MaxLevelSiteForm.Patched;
        }

        private static MaxLevelSiteForm ResolveEnemySite(
            byte[] bytes, PatchProfile profile, int version, out int offset)
        {
            offset = -1;

            var spec = MaxLevelSpecFor(profile.MaxLevel.EnemySpecs, version);
            if (spec == null)
            {
                return MaxLevelSiteForm.Unknown;
            }

            var matches = FindPattern(bytes, spec.Pattern);
            if (matches.Count > 1)
            {
                return MaxLevelSiteForm.Ambiguous;
            }

            if (matches.Count == 0)
            {
                return MaxLevelSiteForm.Unknown;
            }

            int site = matches[0] + spec.SiteDelta;
            if (site < 0 || site + 2 > bytes.Length)
            {
                return MaxLevelSiteForm.Unknown;
            }

            if (bytes[site] == 0x7D && bytes[site + 1] == 0x02)
            {
                offset = site;
                return MaxLevelSiteForm.Stock;
            }

            if (bytes[site] == 0x90 && bytes[site + 1] == 0x90)
            {
                offset = site;
                return MaxLevelSiteForm.Patched;
            }

            return MaxLevelSiteForm.Unknown;
        }

        // The DLC-cap globals after the scaling global must
        // still hold their stock contributions, so the
        // LevelCheck1 sum (50 + scaling + neighbours) is
        // the stock cap before patching and the raised cap
        // after. A build whose table layout differs fails
        // here and refuses instead of mis-writing.
        private static bool MaxLevelScalingNeighboursOk(
            byte[] bytes, GameKind game, int version, int site)
        {
            if (game == GameKind.Borderlands2)
            {
                if (version >= 4)
                {
                    return ReadInt32LE(bytes, site + 4) == 11 &&
                        ReadInt32LE(bytes, site + 8) == 8;
                }

                return ReadInt32LE(bytes, site + 4) == 11;
            }

            return ReadInt32LE(bytes, site + 4) == 10;
        }

        private static int MaxLevelStockCap(GameKind game, int version)
        {
            if (game == GameKind.Borderlands2)
            {
                return version >= 4 ? 80 : 72;
            }

            return 70;
        }

        // The constant written at LevelCheck2 for a target
        // max. LevelCheck2's result is clamped to
        // LevelCheck1's sum, so both computations must
        // land on the max: Borderlands 2 before the Lilith
        // DLC and The Pre-Sequel reach it through DLC
        // contributions the constant has to leave room
        // for (max - 22 / max - 20), where current
        // Borderlands 2 writes the max itself.
        private static int MaxLevelLevelCheck2Value(
            GameKind game, int version, int maxLevel)
        {
            if (game == GameKind.Borderlands2)
            {
                return version >= 4 ? maxLevel : maxLevel - 22;
            }

            return maxLevel - 20;
        }

        private static int MaxLevelFromLevelCheck2Value(
            GameKind game, int version, int value)
        {
            if (game == GameKind.Borderlands2)
            {
                return version >= 4 ? value : value + 22;
            }

            return value + 20;
        }

        // max = scaling byte + K (50 base + neighbours).
        private static int MaxLevelScalingK(GameKind game, int version)
        {
            if (game == GameKind.Borderlands2)
            {
                return version >= 4 ? 69 : 61;
            }

            return 60;
        }

        private static int MaxLevelScalingStockByte(GameKind game)
        {
            return game == GameKind.Borderlands2 ? 11 : 10;
        }

        private static string MaxLevelRefusalMessage(
            MaxLevelResolution resolution)
        {
            if (resolution.State == PatchState.Ambiguous &&
                resolution.FailedSite == null)
            {
                return "The max-level sites in this exe are in mixed states (some stock, some raised, or raised to different caps) — likely another tool patched part of it. Nothing was changed. Restore the exe from a backup or Steam's \"verify integrity of game files\", then apply the max level here.";
            }

            string site = resolution.FailedSite ?? "max level";
            if (resolution.State == PatchState.Ambiguous)
            {
                return "The " + site + " pattern matched this exe in more than one place, so patching would be a guess. Nothing was changed.";
            }

            return "The " + site + " site in this exe does not match any build the editor knows how to patch, so nothing was changed. This can happen with a new game update — the editor needs updated patch data for it.";
        }

        // ----------------------------------------------------------------
        // PE section map (for the LevelCheck2 call check)
        // ----------------------------------------------------------------
        //
        // Just enough of the PE headers to translate
        // between file offsets and virtual addresses and to
        // know which sections are executable. Any parse
        // failure returns null, which fails the call check
        // and refuses — never guesses.

        private sealed class PeSection
        {
            public uint VirtualAddress;
            public uint RawPointer;
            public uint RawSize;
            public bool Executable;
        }

        private sealed class PeImage
        {
            public ulong ImageBase;
            public List<PeSection> Sections = new List<PeSection>();
        }

        private static PeImage ParsePeImage(byte[] bytes)
        {
            try
            {
                if (bytes.Length < 0x40 ||
                    bytes[0] != 0x4D || bytes[1] != 0x5A)
                {
                    return null;
                }

                int peOffset = ReadInt32LE(bytes, 0x3C);
                if (peOffset < 0 || peOffset + 24 > bytes.Length)
                {
                    return null;
                }

                if (bytes[peOffset] != 0x50 || bytes[peOffset + 1] != 0x45 ||
                    bytes[peOffset + 2] != 0 || bytes[peOffset + 3] != 0)
                {
                    return null;
                }

                int sectionCount = ReadUInt16LE(bytes, peOffset + 6);
                int optionalSize = ReadUInt16LE(bytes, peOffset + 20);
                if (sectionCount <= 0 || sectionCount > 96)
                {
                    return null;
                }

                var pe = new PeImage();
                int optional = peOffset + 24;
                int magic = ReadUInt16LE(bytes, optional);
                if (magic == 0x10B)
                {
                    pe.ImageBase = (uint)ReadInt32LE(bytes, optional + 28);
                }
                else if (magic == 0x20B)
                {
                    pe.ImageBase =
                        (uint)ReadInt32LE(bytes, optional + 24) |
                        ((ulong)(uint)ReadInt32LE(bytes, optional + 28) << 32);
                }
                else
                {
                    return null;
                }

                int sectionTable = optional + optionalSize;
                if (sectionTable + sectionCount * 40 > bytes.Length)
                {
                    return null;
                }

                for (int i = 0; i < sectionCount; i++)
                {
                    int at = sectionTable + i * 40;
                    uint characteristics = (uint)ReadInt32LE(bytes, at + 36);
                    pe.Sections.Add(new PeSection()
                    {
                        VirtualAddress = (uint)ReadInt32LE(bytes, at + 12),
                        RawPointer = (uint)ReadInt32LE(bytes, at + 20),
                        RawSize = (uint)ReadInt32LE(bytes, at + 16),
                        Executable = (characteristics & 0x20000000) != 0,
                    });
                }

                return pe;
            }
            catch
            {
                return null;
            }
        }

        private static int ReadUInt16LE(byte[] bytes, int offset)
        {
            return bytes[offset] | (bytes[offset + 1] << 8);
        }

        private static bool TryOffsetToVa(
            PeImage pe, int offset, out ulong va)
        {
            va = 0;
            if (pe == null || offset < 0)
            {
                return false;
            }

            foreach (var section in pe.Sections)
            {
                if (offset >= section.RawPointer &&
                    offset < section.RawPointer + section.RawSize)
                {
                    va = pe.ImageBase + section.VirtualAddress +
                        (ulong)(offset - section.RawPointer);
                    return true;
                }
            }

            return false;
        }

        private static bool TryVaToOffset(
            PeImage pe, ulong va, out int offset, out bool executable)
        {
            offset = -1;
            executable = false;
            if (pe == null || va < pe.ImageBase)
            {
                return false;
            }

            ulong rva = va - pe.ImageBase;
            foreach (var section in pe.Sections)
            {
                if (rva >= section.VirtualAddress &&
                    rva < section.VirtualAddress + section.RawSize)
                {
                    offset = (int)(section.RawPointer +
                        (rva - section.VirtualAddress));
                    executable = section.Executable;
                    return true;
                }
            }

            return false;
        }

        // True when the five call bytes, placed at the
        // LevelCheck2 site, call the game's base-cap
        // function (`mov eax, 50; ret`) in an executable
        // section. Guards both the stock pre-image and
        // the restore table.
        private static bool LevelCheck2CallTargetsBaseCap(
            byte[] bytes, PeImage pe, int site, byte[] callBytes)
        {
            if (pe == null || callBytes == null ||
                callBytes.Length != 5 || callBytes[0] != 0xE8)
            {
                return false;
            }

            ulong siteVa;
            if (TryOffsetToVa(pe, site, out siteVa) == false)
            {
                return false;
            }

            int rel = ReadInt32LE(callBytes, 1);
            ulong targetVa = (ulong)((long)siteVa + 5 + rel);

            int targetOffset;
            bool executable;
            if (TryVaToOffset(pe, targetVa, out targetOffset, out executable) == false ||
                executable == false)
            {
                return false;
            }

            if (targetOffset + 6 > bytes.Length)
            {
                return false;
            }

            return bytes[targetOffset] == 0xB8 &&
                bytes[targetOffset + 1] == 0x32 &&
                bytes[targetOffset + 2] == 0 &&
                bytes[targetOffset + 3] == 0 &&
                bytes[targetOffset + 4] == 0 &&
                bytes[targetOffset + 5] == 0xC3;
        }

        private static byte[] SliceBytes(byte[] bytes, int offset, int length)
        {
            var slice = new byte[length];
            Array.Copy(bytes, offset, slice, 0, length);
            return slice;
        }

        // Writes site bytes into the updated image,
        // recording the changed range. Returns false when
        // the bytes are already there.
        private static bool WriteMaxLevelBytes(
            byte[] updated, int offset, byte[] siteBytes, List<int[]> ranges)
        {
            bool same = true;
            for (int i = 0; i < siteBytes.Length; i++)
            {
                if (updated[offset + i] != siteBytes[i])
                {
                    same = false;
                    break;
                }
            }

            if (same == true)
            {
                return false;
            }

            Array.Copy(siteBytes, 0, updated, offset, siteBytes.Length);
            ranges.Add(new[] { offset, siteBytes.Length });
            return true;
        }

        public static PatchResult ApplyMaxLevel(
            string exePath, GameKind game, int maxLevel)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so the max level was not changed — this card only patches Borderlands 2 and The Pre-Sequel. Nothing was changed.";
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

            int version = GetExeVersion(exePath, profile);
            int stock = MaxLevelStockCap(game, version);
            if (maxLevel < stock || maxLevel > MaxLevelMaxValue)
            {
                result.Message = "The max level for " + profile.DisplayName +
                    " must be between " + stock + " (stock) and " +
                    MaxLevelMaxValue + ", so nothing was changed.";
                return result;
            }

            var resolution = ResolveMaxLevel(original, profile, version);
            if (resolution.State != PatchState.Enabled &&
                resolution.State != PatchState.Disabled)
            {
                result.Message = MaxLevelRefusalMessage(resolution);
                return result;
            }

            if (resolution.State == PatchState.Disabled &&
                resolution.CurrentMax == maxLevel)
            {
                result.Success = true;
                result.Message = "The max level in this exe is already " +
                    maxLevel + ". Nothing to do.";
                return result;
            }

            // The stock cap itself is Restore's job: writing
            // it through Apply would leave the sites in
            // mixed forms (a raised-form LevelCheck2 with a
            // stock scaling byte), which status rightly
            // refuses to call either state.
            if (maxLevel == stock)
            {
                if (resolution.State == PatchState.Enabled)
                {
                    result.Success = true;
                    result.Message = "The max level in this exe is already the stock " +
                        stock + ". Nothing to do.";
                    return result;
                }

                result.Message = stock + " is the stock cap for " +
                    profile.DisplayName +
                    " — use \"Restore max level\" to put it back. Nothing was changed.";
                return result;
            }

            var updated = (byte[])original.Clone();
            var ranges = new List<int[]>();
            WriteMaxLevelBytes(
                updated, resolution.LevelCheck2Offset,
                new byte[]
                {
                    0xB8,
                    (byte)MaxLevelLevelCheck2Value(game, version, maxLevel),
                    0, 0, 0,
                },
                ranges);
            WriteMaxLevelBytes(
                updated, resolution.ScalingOffset,
                new byte[]
                {
                    (byte)(maxLevel - MaxLevelScalingK(game, version)),
                },
                ranges);
            WriteMaxLevelBytes(
                updated, resolution.EnemyOffset,
                new byte[] { 0x90, 0x90 }, ranges);
            // LevelCheck1 is vestigial (0x32 either way):
            // resolution verified it, and it is never
            // written.

            if (ranges.Count == 0)
            {
                result.Success = true;
                result.Message = "The max level in this exe is already " +
                    maxLevel + ". Nothing to do.";
                return result;
            }

            string backupPath;
            string error;
            var outcome = ExecuteValuePatch(
                exePath, original, updated, ranges,
                checkBytes =>
                {
                    var check = ResolveMaxLevel(checkBytes, profile, version);
                    return check.State == PatchState.Disabled &&
                        check.CurrentMax == maxLevel;
                },
                out backupPath, out error);
            if (outcome != ValueWriteOutcome.Success)
            {
                result.Message = ValueWriteFailureMessage(
                    outcome, profile, "max level", error, false);
                return result;
            }

            result.BackupPath = backupPath;

            // A raise from stock remembers the exact
            // originals for Restore. A raise from an
            // already-raised exe keeps the record it has;
            // with no record, Restore falls back to the
            // guarded version table.
            bool recorded = true;
            if (resolution.State == PatchState.Enabled)
            {
                recorded = SaveMaxLevelRecord(
                    exePath, original, resolution, maxLevel);
            }

            result.Success = true;
            result.Message = "Max level raised to " + maxLevel + " in " +
                profile.ExeFileName + " (stock is " + stock + ")." +
                (game == GameKind.Borderlands2 &&
                    maxLevel > MaxLevelOpSafeMax
                    ? "\n\nOP warning: OP levels add on top of this cap (OP10 = +10), so at OP10 the effective level is " +
                        (maxLevel + 10) +
                        ". Keep max level + OP at 100 or below — past that, loot and ammo stop spawning correctly and saves can break."
                    : "") +
                "\n\nCharacters can now level past " + stock +
                ", and enemies scale with them. Steam's \"verify integrity of game files\" undoes this — just apply the max level again here." +
                (recorded == true
                    ? ""
                    : "\n\nNote: the original max-level bytes could not be recorded, so Restore will use the editor's version table instead of the exact bytes that were here.") +
                "\n\nBackup of the original exe:\n" + backupPath +
                "\n\nUse \"Restore max level\" in Settings → Game Patches to put the stock cap back.";
            return result;
        }

        public static PatchResult RestoreMaxLevel(
            string exePath, GameKind game)
        {
            var profile = ProfileFor(game);
            var result = new PatchResult();

            if (string.IsNullOrEmpty(exePath) == true ||
                File.Exists(exePath) == false)
            {
                result.Message = profile.ExeFileName + " was not found. Use Browse to point at it first.";
                return result;
            }

            if (IsDragonKeepStandalone(exePath) == true)
            {
                result.Message = "This looks like the standalone Assault on Dragon Keep game, so nothing was changed — this card only patches Borderlands 2 and The Pre-Sequel.";
                return result;
            }

            if (GameRunningCheck.IsGameRunning(profile.ProcessName) == true)
            {
                result.Message = profile.DisplayName + " is still running. Quit the game first, then restore.";
                return result;
            }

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

            int version = GetExeVersion(exePath, profile);
            var resolution = ResolveMaxLevel(current, profile, version);

            if (resolution.State == PatchState.Enabled)
            {
                DeleteMaxLevelRecord(exePath);
                result.Success = true;
                result.Message = "The max level in this exe is already the stock " +
                    resolution.StockMax + ". Nothing to restore.";
                return result;
            }

            // Restore works from a clean raised state or a
            // mixed one, as long as every site individually
            // resolved to a known form.
            if (resolution.LevelCheck1Form == MaxLevelSiteForm.Unknown ||
                resolution.LevelCheck1Form == MaxLevelSiteForm.Ambiguous ||
                resolution.LevelCheck2Form == MaxLevelSiteForm.Unknown ||
                resolution.LevelCheck2Form == MaxLevelSiteForm.Ambiguous ||
                resolution.ScalingForm == MaxLevelSiteForm.Unknown ||
                resolution.ScalingForm == MaxLevelSiteForm.Ambiguous ||
                resolution.EnemyForm == MaxLevelSiteForm.Unknown ||
                resolution.EnemyForm == MaxLevelSiteForm.Ambiguous)
            {
                result.Message = MaxLevelRefusalMessage(resolution);
                return result;
            }

            // The stock LevelCheck2 call: recorded
            // originals first, then the version table.
            // Either way the call must still land on the
            // game's base-cap function in this exe — a
            // same-version build with a different call
            // target exists, so an unchecked table entry
            // could corrupt the call.
            var pe = ParsePeImage(current);
            byte[] levelCheck2Stock = null;
            bool fromRecord = false;
            var record = ValidMaxLevelRecord(exePath, current, resolution);
            if (record != null &&
                LevelCheck2CallTargetsBaseCap(
                    current, pe, resolution.LevelCheck2Offset,
                    record.LevelCheck2Bytes) == true)
            {
                levelCheck2Stock = record.LevelCheck2Bytes;
                fromRecord = true;
            }
            else
            {
                byte[] tableBytes = null;
                if (version < 2)
                {
                    tableBytes = profile.MaxLevel.LevelCheck2StockPreUhd;
                }
                else
                {
                    profile.MaxLevel.LevelCheck2StockByVersion.TryGetValue(
                        version, out tableBytes);
                }

                if (tableBytes != null &&
                    LevelCheck2CallTargetsBaseCap(
                        current, pe, resolution.LevelCheck2Offset,
                        tableBytes) == true)
                {
                    levelCheck2Stock = tableBytes;
                }
            }

            if (resolution.LevelCheck2Form == MaxLevelSiteForm.Patched &&
                levelCheck2Stock == null)
            {
                result.Message = "The stock max-level bytes for this exe build could not be confirmed (no recorded originals, and the version table entry does not check out against this exe), so nothing was changed. Restore the exe from a backup or Steam's \"verify integrity of game files\" to put the stock cap back.";
                return result;
            }

            var restored = (byte[])current.Clone();
            var ranges = new List<int[]>();
            bool levelCheck2Restored = false;
            if (resolution.LevelCheck2Form == MaxLevelSiteForm.Patched)
            {
                levelCheck2Restored = WriteMaxLevelBytes(
                    restored, resolution.LevelCheck2Offset,
                    levelCheck2Stock, ranges);
            }

            if (resolution.ScalingForm == MaxLevelSiteForm.Patched)
            {
                WriteMaxLevelBytes(
                    restored, resolution.ScalingOffset,
                    new byte[]
                    {
                        (byte)MaxLevelScalingStockByte(game),
                    },
                    ranges);
            }

            if (resolution.EnemyForm == MaxLevelSiteForm.Patched)
            {
                WriteMaxLevelBytes(
                    restored, resolution.EnemyOffset,
                    new byte[] { 0x7D, 0x02 }, ranges);
            }

            if (ranges.Count == 0)
            {
                DeleteMaxLevelRecord(exePath);
                result.Success = true;
                result.Message = "The max level in this exe is already the stock " +
                    resolution.StockMax + ". Nothing to restore.";
                return result;
            }

            string backupPath;
            string error;
            var outcome = ExecuteValuePatch(
                exePath, current, restored, ranges,
                checkBytes =>
                {
                    var check = ResolveMaxLevel(checkBytes, profile, version);
                    return check.State == PatchState.Enabled;
                },
                out backupPath, out error);
            if (outcome != ValueWriteOutcome.Success)
            {
                result.Message = ValueWriteFailureMessage(
                    outcome, profile, "max level", error, true);
                return result;
            }

            result.BackupPath = backupPath;
            DeleteMaxLevelRecord(exePath);

            result.Success = true;
            result.Message = "Max level restored to the stock " +
                resolution.StockMax + " in " + profile.ExeFileName + "." +
                (levelCheck2Restored == true
                    ? (fromRecord == true
                        ? "\n\nThose are the exact bytes that were in the exe before this editor first raised the cap."
                        : "\n\nNo recorded originals were found, so the stock bytes for this exe version were written (checked against the exe first).")
                    : "") +
                "\n\nThe patched exe was backed up first:\n" + backupPath;
            return result;
        }

        // ----------------------------------------------------------------
        // Max level record: the site bytes that were in
        // the exe before this editor first raised the cap,
        // so Restore writes the exact stock call back. One
        // text file per exe next to the backups, mirroring
        // the value record. A record only counts when it
        // still describes the exe in hand: same length and
        // the sites still resolve at the recorded offsets.
        // ----------------------------------------------------------------

        private sealed class MaxLevelRecord
        {
            public int ExeLength;
            public int LevelCheck1Offset = -1;
            public byte[] LevelCheck1Bytes;
            public int LevelCheck2Offset = -1;
            public byte[] LevelCheck2Bytes;
            public int ScalingOffset = -1;
            public byte[] ScalingBytes;
            public int EnemyOffset = -1;
            public byte[] EnemyBytes;
            public int AppliedMax = -1;
        }

        private static string MaxLevelRecordPath(string exePath)
        {
            try
            {
                var folder = AppPaths.GameBackupsFolder;
                if (folder == null)
                {
                    return null;
                }

                return Path.Combine(
                    folder, Path.GetFileName(exePath) + ".tjmaxlevel-record.txt");
            }
            catch
            {
                return null;
            }
        }

        private static MaxLevelRecord LoadMaxLevelRecord(string exePath)
        {
            try
            {
                var path = MaxLevelRecordPath(exePath);
                if (path == null || File.Exists(path) == false)
                {
                    return null;
                }

                var record = new MaxLevelRecord();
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
                    int parsed;
                    switch (key)
                    {
                        case "exeLength":
                            if (int.TryParse(value, out parsed) == true)
                            {
                                record.ExeLength = parsed;
                            }

                            break;
                        case "levelCheck1Offset":
                            if (int.TryParse(value, out parsed) == true)
                            {
                                record.LevelCheck1Offset = parsed;
                            }

                            break;
                        case "levelCheck1Bytes":
                            record.LevelCheck1Bytes = HexToBytes(value);
                            break;
                        case "levelCheck2Offset":
                            if (int.TryParse(value, out parsed) == true)
                            {
                                record.LevelCheck2Offset = parsed;
                            }

                            break;
                        case "levelCheck2Bytes":
                            record.LevelCheck2Bytes = HexToBytes(value);
                            break;
                        case "scalingOffset":
                            if (int.TryParse(value, out parsed) == true)
                            {
                                record.ScalingOffset = parsed;
                            }

                            break;
                        case "scalingBytes":
                            record.ScalingBytes = HexToBytes(value);
                            break;
                        case "enemyOffset":
                            if (int.TryParse(value, out parsed) == true)
                            {
                                record.EnemyOffset = parsed;
                            }

                            break;
                        case "enemyBytes":
                            record.EnemyBytes = HexToBytes(value);
                            break;
                        case "appliedMax":
                            if (int.TryParse(value, out parsed) == true)
                            {
                                record.AppliedMax = parsed;
                            }

                            break;
                    }
                }

                if (record.LevelCheck2Bytes == null ||
                    record.LevelCheck2Bytes.Length != 5)
                {
                    return null;
                }

                return record;
            }
            catch
            {
                return null;
            }
        }

        private static MaxLevelRecord ValidMaxLevelRecord(
            string exePath, byte[] bytes, MaxLevelResolution resolution)
        {
            var record = LoadMaxLevelRecord(exePath);
            if (record == null)
            {
                return null;
            }

            if (record.ExeLength != bytes.Length ||
                record.LevelCheck2Offset != resolution.LevelCheck2Offset ||
                record.ScalingOffset != resolution.ScalingOffset ||
                record.EnemyOffset != resolution.EnemyOffset)
            {
                return null;
            }

            return record;
        }

        private static bool SaveMaxLevelRecord(
            string exePath, byte[] original,
            MaxLevelResolution resolution, int appliedMax)
        {
            try
            {
                var path = MaxLevelRecordPath(exePath);
                if (path == null)
                {
                    return false;
                }

                var builder = new StringBuilder();
                builder.AppendLine("TJ Ritz's Borderlands Save Editor — max level patch record");
                builder.AppendLine("exe=" + Path.GetFileName(exePath));
                builder.AppendLine("exeLength=" + original.Length);
                builder.AppendLine("levelCheck1Offset=" + resolution.LevelCheck1Offset);
                builder.AppendLine("levelCheck1Bytes=" + BytesToHex(
                    SliceBytes(original, resolution.LevelCheck1Offset, 1)));
                builder.AppendLine("levelCheck2Offset=" + resolution.LevelCheck2Offset);
                builder.AppendLine("levelCheck2Bytes=" + BytesToHex(
                    SliceBytes(original, resolution.LevelCheck2Offset, 5)));
                builder.AppendLine("scalingOffset=" + resolution.ScalingOffset);
                builder.AppendLine("scalingBytes=" + BytesToHex(
                    SliceBytes(original, resolution.ScalingOffset, 1)));
                builder.AppendLine("enemyOffset=" + resolution.EnemyOffset);
                builder.AppendLine("enemyBytes=" + BytesToHex(
                    SliceBytes(original, resolution.EnemyOffset, 2)));
                builder.AppendLine("appliedMax=" + appliedMax);
                File.WriteAllText(path, builder.ToString());

                // Read it back: a record that does not parse
                // is no record at all.
                var loaded = LoadMaxLevelRecord(exePath);
                return loaded != null &&
                    loaded.ExeLength == original.Length &&
                    loaded.LevelCheck2Offset == resolution.LevelCheck2Offset;
            }
            catch
            {
                return false;
            }
        }

        private static void DeleteMaxLevelRecord(string exePath)
        {
            try
            {
                var path = MaxLevelRecordPath(exePath);
                if (path != null && File.Exists(path) == true)
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        // ----------------------------------------------------------------
        // Value record: the numbers that were in the exe
        // before this editor first changed them, so Restore
        // writes those exact numbers back. One text file per
        // exe next to the backups, one group per value card.
        // A record only counts when it still describes the
        // exe in hand: same length, the anchor still
        // resolves at the recorded offset, and every slot
        // has a recorded sane value.
        // ----------------------------------------------------------------

        private sealed class ValueRecordGroup
        {
            public string Group;
            public int AnchorOffset;
            public Dictionary<string, int> Values =
                new Dictionary<string, int>();
        }

        private sealed class ValueRecord
        {
            public int ExeLength;
            public List<ValueRecordGroup> Groups =
                new List<ValueRecordGroup>();
        }

        private static string ValueRecordPath(string exePath)
        {
            try
            {
                var folder = AppPaths.GameBackupsFolder;
                if (folder == null)
                {
                    return null;
                }

                return Path.Combine(
                    folder, Path.GetFileName(exePath) + ".tjvalue-record.txt");
            }
            catch
            {
                return null;
            }
        }

        private static ValueRecord LoadValueRecord(string exePath)
        {
            try
            {
                var path = ValueRecordPath(exePath);
                if (path == null || File.Exists(path) == false)
                {
                    return null;
                }

                var record = new ValueRecord();
                ValueRecordGroup currentGroup = null;
                string currentSlot = null;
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
                    else if (key == "group")
                    {
                        currentGroup = new ValueRecordGroup()
                        {
                            Group = value,
                            AnchorOffset = -1,
                        };
                        record.Groups.Add(currentGroup);
                        currentSlot = null;
                    }
                    else if (key == "anchor" && currentGroup != null)
                    {
                        int anchor;
                        if (int.TryParse(value, out anchor) == true)
                        {
                            currentGroup.AnchorOffset = anchor;
                        }
                    }
                    else if (key == "slot" && currentGroup != null)
                    {
                        currentSlot = value;
                    }
                    else if (key == "value" && currentGroup != null && currentSlot != null)
                    {
                        int slotValue;
                        if (int.TryParse(value, out slotValue) == true)
                        {
                            currentGroup.Values[currentSlot] = slotValue;
                        }
                    }
                }

                return record.Groups.Count > 0 ? record : null;
            }
            catch
            {
                return null;
            }
        }

        private static bool SaveValueRecord(string exePath, ValueRecord record)
        {
            try
            {
                var path = ValueRecordPath(exePath);
                if (path == null)
                {
                    return false;
                }

                if (record.Groups.Count == 0)
                {
                    if (File.Exists(path) == true)
                    {
                        File.Delete(path);
                    }

                    return true;
                }

                var builder = new StringBuilder();
                builder.AppendLine("TJ Ritz's Borderlands Save Editor — game value patch record");
                builder.AppendLine("exe=" + Path.GetFileName(exePath));
                builder.AppendLine("exeLength=" + record.ExeLength);
                foreach (var group in record.Groups)
                {
                    builder.AppendLine("group=" + group.Group);
                    builder.AppendLine("anchor=" + group.AnchorOffset);
                    foreach (var pair in group.Values)
                    {
                        builder.AppendLine("slot=" + pair.Key);
                        builder.AppendLine("value=" + pair.Value);
                    }
                }

                File.WriteAllText(path, builder.ToString());

                // Read it back: a record that does not parse
                // is no record at all.
                var loaded = LoadValueRecord(exePath);
                return loaded != null &&
                    loaded.Groups.Count == record.Groups.Count;
            }
            catch
            {
                return false;
            }
        }

        private static ValueRecordGroup FindValueRecordGroup(
            ValueRecord record, byte[] bytes, ValueLayout layout,
            int version, string groupName)
        {
            if (record == null || bytes == null || layout == null)
            {
                return null;
            }

            if (record.ExeLength != 0 && record.ExeLength != bytes.Length)
            {
                return null;
            }

            int anchorOffset;
            int[] values;
            if (ResolveValueLayout(
                    bytes, layout, version, out anchorOffset, out values) !=
                ValueResolve.Found)
            {
                return null;
            }

            foreach (var group in record.Groups)
            {
                if (group.Group != groupName ||
                    group.AnchorOffset != anchorOffset)
                {
                    continue;
                }

                bool complete = true;
                foreach (var slot in layout.Slots)
                {
                    int recorded;
                    if (group.Values.TryGetValue(slot.Name, out recorded) == false ||
                        recorded < slot.SanityMinValue ||
                        recorded > slot.SanityMaxValue)
                    {
                        complete = false;
                        break;
                    }
                }

                if (complete == true)
                {
                    return group;
                }
            }

            return null;
        }

        // Records the pre-apply values as this card's
        // originals, unless a valid record already holds
        // earlier ones (applying twice keeps the first
        // originals, so Restore undoes both applies).
        private static bool RecordValueOriginals(
            string exePath, byte[] bytes, ValueLayout layout,
            int version, string groupName, int[] originalValues)
        {
            try
            {
                var record = LoadValueRecord(exePath);
                if (FindValueRecordGroup(
                        record, bytes, layout, version, groupName) != null)
                {
                    return true;
                }

                if (record == null)
                {
                    record = new ValueRecord();
                }

                record.ExeLength = bytes.Length;
                record.Groups.RemoveAll(g => g.Group == groupName);

                int anchorOffset;
                int[] ignored;
                if (ResolveValueLayout(
                        bytes, layout, version, out anchorOffset, out ignored) !=
                    ValueResolve.Found)
                {
                    return false;
                }

                var group = new ValueRecordGroup()
                {
                    Group = groupName,
                    AnchorOffset = anchorOffset,
                };
                for (int i = 0; i < layout.Slots.Length; i++)
                {
                    group.Values[layout.Slots[i].Name] = originalValues[i];
                }

                record.Groups.Add(group);
                return SaveValueRecord(exePath, record);
            }
            catch
            {
                return false;
            }
        }

        private static void RemoveValueRecordGroup(string exePath, string groupName)
        {
            try
            {
                var record = LoadValueRecord(exePath);
                if (record == null)
                {
                    return;
                }

                if (record.Groups.RemoveAll(g => g.Group == groupName) > 0)
                {
                    SaveValueRecord(exePath, record);
                }
            }
            catch
            {
            }
        }

        // ----------------------------------------------------------------
        // Console key (WillowInput.ini)
        // ----------------------------------------------------------------

        // UE3 key names the picker offers. Tilde is the stock
        // console key; the rest are keys Borderlands leaves
        // free or rarely uses.
        public static readonly string[] ConsoleKeyNames = new[]
        {
            "Tilde",
            "F1", "F2", "F3", "F4", "F5", "F6",
            "F7", "F8", "F9", "F10", "F11", "F12",
            "Insert", "Home", "End", "PageUp", "PageDown",
            "Pause", "ScrollLock",
        };

        internal static string CanonicalConsoleKey(string key)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                return null;
            }

            foreach (var name in ConsoleKeyNames)
            {
                if (string.Equals(
                        name, key.Trim(), StringComparison.OrdinalIgnoreCase) == true)
                {
                    return name;
                }
            }

            return null;
        }

        private static string ConsoleIniPath(PatchProfile profile)
        {
            return IniFilePath(profile, "WillowInput.ini");
        }

        // Documents\My Games\<IniFolderName>\WillowGame\Config\<fileName>
        private static string IniFilePath(PatchProfile profile, string fileName)
        {
            try
            {
                var documents = Environment.GetFolderPath(
                    Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(documents) == true)
                {
                    return null;
                }

                return Path.Combine(
                    documents, "My Games", profile.IniFolderName,
                    "WillowGame", "Config", fileName);
            }
            catch
            {
                return null;
            }
        }

        private static string IniConfigFolder(PatchProfile profile)
        {
            var path = IniFilePath(profile, "WillowInput.ini");
            return path == null ? null : Path.GetDirectoryName(path);
        }

        // The ConsoleKey currently in WillowInput.ini, or null
        // when the file, section, or key is absent.
        public static string GetConsoleKey(GameKind game)
        {
            // Borderlands 1 reads its key per edition via
            // GetBl1ConsoleKey.
            if (game == GameKind.Borderlands1)
            {
                return null;
            }

            return GetConsoleKey(ProfileFor(game));
        }

        private static string GetConsoleKey(PatchProfile profile)
        {
            try
            {
                var path = ConsoleIniPath(profile);
                if (path == null || File.Exists(path) == false)
                {
                    return null;
                }

                bool utf8Bom;
                var text = DecodeIniText(File.ReadAllBytes(path), out utf8Bom);
                return ParseConsoleKey(text);
            }
            catch
            {
                return null;
            }
        }

        private static string ParseConsoleKey(string text)
        {
            return ParseIniKey(text, "[Engine.Console]", "ConsoleKey");
        }

        // The last value of keyName inside [section] (the game
        // reads the last one), or null when the section or key
        // is absent. Commented lines (';' first) never count.
        internal static string ParseIniKey(
            string text, string section, string keyName)
        {
            string value = null;
            bool inSection = false;
            foreach (var rawLine in SplitIniLines(text))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("[") == true)
                {
                    inSection = string.Equals(
                        line, section,
                        StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                if (inSection == true && IsIniKeyLine(line, keyName) == true)
                {
                    int equals = line.IndexOf('=');
                    value = line.Substring(equals + 1).Trim();
                }
            }

            return string.IsNullOrEmpty(value) == true ? null : value;
        }

        private static bool IsConsoleKeyLine(string trimmedLine)
        {
            return IsIniKeyLine(trimmedLine, "ConsoleKey");
        }

        internal static bool IsIniKeyLine(string trimmedLine, string keyName)
        {
            if (trimmedLine.StartsWith(
                    keyName, StringComparison.OrdinalIgnoreCase) == false)
            {
                return false;
            }

            var rest = trimmedLine.Substring(keyName.Length).TrimStart();
            return rest.StartsWith("=") == true;
        }

        private static string[] SplitIniLines(string text)
        {
            return text.Split(
                new[] { "\r\n", "\n" }, StringSplitOptions.None);
        }

        // Rewrites the [Engine.Console] ConsoleKey value,
        // preserving every other line. Existing ConsoleKey
        // lines in the section all get the new value (so the
        // result is the same whichever one the game reads);
        // a missing key is inserted under the section header;
        // a missing section is appended.
        internal static string EditConsoleKeyText(string text, string key)
        {
            return EditIniKeyText(text, "[Engine.Console]", "ConsoleKey", key);
        }

        // The generic section/key editor behind EditConsoleKeyText
        // (Borderlands 1's DisableLauncher reuses it): every
        // existing key line in the section gets the new value,
        // a missing key is inserted under the section header,
        // a missing section is appended. Untouched lines keep
        // their exact bytes — lines are split and rejoined on
        // the file's own newline, never reformatted.
        internal static string EditIniKeyText(
            string text, string section, string keyName, string value)
        {
            var newline = text.Contains("\r\n") == true ? "\r\n" : "\n";
            var lines = new List<string>(SplitIniLines(text));

            int sectionIndex = -1;
            int sectionEnd = lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("[") == false)
                {
                    continue;
                }

                if (sectionIndex < 0)
                {
                    if (string.Equals(
                            line, section,
                            StringComparison.OrdinalIgnoreCase) == true)
                    {
                        sectionIndex = i;
                    }
                }
                else
                {
                    sectionEnd = i;
                    break;
                }
            }

            if (sectionIndex < 0)
            {
                if (lines.Count > 0 && lines[lines.Count - 1] != "")
                {
                    lines.Add("");
                }

                lines.Add(section);
                lines.Add(keyName + "=" + value);
                lines.Add("");
                return string.Join(newline, lines.ToArray());
            }

            int replaced = 0;
            for (int i = sectionIndex + 1; i < sectionEnd; i++)
            {
                if (IsIniKeyLine(lines[i].Trim(), keyName) == true)
                {
                    lines[i] = keyName + "=" + value;
                    replaced++;
                }
            }

            if (replaced == 0)
            {
                lines.Insert(sectionIndex + 1, keyName + "=" + value);
            }

            return string.Join(newline, lines.ToArray());
        }

        // INI text round-trip: a UTF-8 BOM file stays UTF-8;
        // anything else is decoded as ISO-8859-1, which maps
        // bytes 1:1, so untouched lines re-encode to the exact
        // original bytes whatever encoding the game used.
        internal static string DecodeIniText(byte[] bytes, out bool utf8Bom)
        {
            utf8Bom = bytes.Length >= 3 &&
                bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            if (utf8Bom == true)
            {
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }

            return Encoding.GetEncoding(28591).GetString(bytes);
        }

        internal static byte[] EncodeIniText(string text, bool utf8Bom)
        {
            if (utf8Bom == false)
            {
                return Encoding.GetEncoding(28591).GetBytes(text);
            }

            var body = Encoding.UTF8.GetBytes(text);
            var bytes = new byte[body.Length + 3];
            bytes[0] = 0xEF;
            bytes[1] = 0xBB;
            bytes[2] = 0xBF;
            Array.Copy(body, 0, bytes, 3, body.Length);
            return bytes;
        }

        private static bool TrySetConsoleKey(
            PatchProfile profile, string key, out string note)
        {
            var iniPath = ConsoleIniPath(profile);
            if (iniPath == null)
            {
                note = "the WillowInput.ini path could not be worked out, so the console key was not set.";
                return false;
            }

            if (File.Exists(iniPath) == false)
            {
                note = "WillowInput.ini was not found (" + iniPath + "), so the console key was not set. Launch the game once so it creates its config files, then use Enable console again to set the key.";
                return false;
            }

            try
            {
                var originalBytes = File.ReadAllBytes(iniPath);

                string backupPath;
                string backupError;
                if (TryCreateIniBackup(
                        profile, iniPath, originalBytes,
                        out backupPath, out backupError) == false)
                {
                    note = "a backup of WillowInput.ini could not be written (" + backupError + "), so the console key was not changed.";
                    return false;
                }

                bool utf8Bom;
                var text = DecodeIniText(originalBytes, out utf8Bom);
                var edited = EditConsoleKeyText(text, key);

                ClearReadOnly(iniPath);
                File.WriteAllBytes(iniPath, EncodeIniText(edited, utf8Bom));

                var check = GetConsoleKey(profile);
                if (string.Equals(
                        check, key, StringComparison.OrdinalIgnoreCase) == false)
                {
                    try
                    {
                        File.Copy(backupPath, iniPath, true);
                    }
                    catch
                    {
                    }

                    note = "the console key did not verify after writing, so WillowInput.ini was put back from its backup.";
                    return false;
                }

                note = "console key set to " + key + " in WillowInput.ini (backup: " + backupPath + ").";
                return true;
            }
            catch (Exception ex)
            {
                note = "setting the console key failed (" + ex.Message + "). You can set it by hand: in " + iniPath + ", under [Engine.Console], set ConsoleKey=" + key + ".";
                return false;
            }
        }

        // Returns 0 = restored, 1 = nothing to restore (no
        // backup — this editor never changed the key),
        // 2 = restore attempted and failed.
        private static int TryRestoreConsoleKey(
            PatchProfile profile, out string note)
        {
            var iniPath = ConsoleIniPath(profile);
            var backupPath = FindNewestIniBackup(profile);
            if (backupPath == null || iniPath == null)
            {
                note = "no WillowInput.ini backup was found, so the console key was left as it is (this editor only changes the key after backing the file up).";
                return 1;
            }

            try
            {
                var backupBytes = File.ReadAllBytes(backupPath);
                var folder = Path.GetDirectoryName(iniPath);
                if (Directory.Exists(folder) == false)
                {
                    Directory.CreateDirectory(folder);
                }

                ClearReadOnly(iniPath);
                File.WriteAllBytes(iniPath, backupBytes);

                var restored = File.ReadAllBytes(iniPath);
                if (BytesEqual(restored, backupBytes) == false)
                {
                    note = "the WillowInput.ini restore did not verify byte-for-byte. The backup is still at " + backupPath + " — copy it over WillowInput.ini by hand to finish.";
                    return 2;
                }

                var key = GetConsoleKey(profile);
                note = "WillowInput.ini restored from backup" +
                    (key != null ? " (console key back to " + key + ")" : "") +
                    ": " + backupPath;
                return 0;
            }
            catch (Exception ex)
            {
                note = "restoring WillowInput.ini failed (" + ex.Message + "). The backup is at " + backupPath + ".";
                return 2;
            }
        }

        private static void ClearReadOnly(string path)
        {
            try
            {
                if (File.Exists(path) == false)
                {
                    return;
                }

                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(
                        path, attributes & ~FileAttributes.ReadOnly);
                }
            }
            catch
            {
            }
        }

        // Timestamped INI backup beside the INI, plus a second
        // copy in the AppData game-backups folder (named per
        // game exe + INI file so same-named INIs from
        // different games/editions never collide there). Same
        // rule as exe backups: at least one copy must write
        // and verify, or nothing is changed.
        private static bool TryCreateIniBackup(
            PatchProfile profile, string iniPath, byte[] originalBytes,
            out string backupPath, out string error)
        {
            backupPath = null;
            error = null;

            var fileName = Path.GetFileName(iniPath);
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var errors = new List<string>();

            string besidePath = null;
            try
            {
                besidePath = iniPath + _BackupMarker + stamp;
                File.WriteAllBytes(besidePath, originalBytes);
                if (BytesEqual(File.ReadAllBytes(besidePath), originalBytes) == false)
                {
                    errors.Add("the backup next to " + fileName + " did not verify");
                    besidePath = null;
                }
            }
            catch (Exception ex)
            {
                errors.Add("backup next to " + fileName + " failed: " + ex.Message);
                besidePath = null;
            }

            string appDataPath = null;
            try
            {
                var folder = AppPaths.GameBackupsFolder;
                if (folder != null)
                {
                    appDataPath = Path.Combine(
                        folder, IniBackupAppDataName(profile, fileName, stamp));
                    File.WriteAllBytes(appDataPath, originalBytes);
                    if (BytesEqual(File.ReadAllBytes(appDataPath), originalBytes) == false)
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

        private static string IniBackupAppDataName(
            PatchProfile profile, string fileName, string stamp)
        {
            return Path.GetFileNameWithoutExtension(profile.ExeFileName) +
                "." + fileName + _BackupMarker + stamp;
        }

        private static string FindNewestIniBackup(PatchProfile profile)
        {
            return FindNewestIniBackup(profile, "WillowInput.ini");
        }

        private static string FindNewestIniBackup(
            PatchProfile profile, string fileName)
        {
            var candidates = new List<string>();

            try
            {
                var iniPath = IniFilePath(profile, fileName);
                if (iniPath != null)
                {
                    var folder = Path.GetDirectoryName(iniPath);
                    if (Directory.Exists(folder) == true)
                    {
                        candidates.AddRange(Directory.GetFiles(
                            folder, fileName + _BackupMarker + "*"));
                    }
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
                        folder,
                        Path.GetFileNameWithoutExtension(profile.ExeFileName) +
                            "." + fileName + _BackupMarker + "*"));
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


        // ----------------------------------------------------------------
        // Borderlands 1 INI patches (console key, startup
        // movies, Enhanced launcher). Every write follows the
        // console-key discipline: refuse while the game runs,
        // back the file up first (at least one verified copy
        // or nothing changes), edit text preserving every
        // untouched line byte-exact, re-read and verify the
        // intended state, and put the backup back when the
        // verify fails.
        // ----------------------------------------------------------------

        internal sealed class Bl1State
        {
            public string ConsoleKey;
            public bool ConsoleIniFound;
            public bool ConsoleBackupExists;
            public bool? MoviesSkipped;
            public string MoviesNote;
            public bool MoviesCanSkip;
            public bool MoviesCanRestore;
            public bool? LauncherDisabled;
            public bool? FallDamageRemoved;
            public bool? InfiniteAmmoOn;
            public bool? BottomlessPoolsOn;
            public bool? CalmFlourishOn;
            public string FallDamageExecKey;
            public string ExePath;
        }

        public static Bl1State GetBl1State(Bl1Edition edition)
        {
            var profile = Bl1ProfileFor(edition);
            var state = new Bl1State();
            state.ConsoleKey = GetConsoleKey(profile);
            var consolePath = ConsoleIniPath(profile);
            state.ConsoleIniFound =
                consolePath != null && File.Exists(consolePath) == true;
            state.ConsoleBackupExists = FindNewestIniBackup(profile) != null;

            bool sectionFound;
            int activeMovies;
            int commentedMovies;
            int skippableMovies;
            state.MoviesSkipped = GetBl1StartupMoviesSkipped(
                edition, out sectionFound, out activeMovies,
                out commentedMovies, out skippableMovies);
            state.MoviesNote = Bl1StartupMoviesNote(
                sectionFound, activeMovies, commentedMovies, skippableMovies);
            state.MoviesCanSkip = activeMovies > 0;
            state.MoviesCanRestore = commentedMovies > 0;

            state.LauncherDisabled = GetBl1LauncherDisabled();
            state.FallDamageRemoved = GetBl1FallDamageRemoved(edition);
            state.InfiniteAmmoOn = GetBl1InfiniteAmmoOn(edition);
            state.BottomlessPoolsOn = GetBl1BottomlessPoolsOn(edition);
            state.CalmFlourishOn = GetBl1CalmFlourishOn(edition);
            state.FallDamageExecKey = GetBl1ExecBindingKey(edition);
            state.ExePath = FindBl1Exe(edition);
            return state;
        }

        public static bool Bl1IniFolderExists(Bl1Edition edition)
        {
            try
            {
                var folder = IniConfigFolder(Bl1ProfileFor(edition));
                return folder != null && Directory.Exists(folder) == true;
            }
            catch
            {
                return false;
            }
        }

        private static PatchResult Bl1Fail(string message)
        {
            var result = new PatchResult();
            result.Success = false;
            result.Message = message;
            return result;
        }

        private static PatchResult Bl1RunningGuard(PatchProfile profile)
        {
            if (GameRunningCheck.IsGameRunning(profile.ProcessName) == true)
            {
                return Bl1Fail(
                    profile.DisplayName + " is running. Quit the game first — it rewrites its config files when it exits, which would undo this change. Nothing was changed.");
            }

            return null;
        }

        // The shared INI edit runner. edit maps the file's
        // text to its new text; verify says whether a text is
        // in the intended end state. When the file is already
        // in that state, nothing is written (alreadyMessage).
        // When edit cannot reach the state (verify still
        // false on the edited text), nothing is written
        // (unreachableMessage). Otherwise: backup first,
        // write, re-read, verify — a failed verify puts the
        // backup back.
        private static PatchResult ApplyIniEdit(
            PatchProfile profile, string fileName,
            Func<string, string> edit, Func<string, bool> verify,
            string doneMessage, string alreadyMessage,
            string unreachableMessage)
        {
            var guard = Bl1RunningGuard(profile);
            if (guard != null)
            {
                return guard;
            }

            var iniPath = IniFilePath(profile, fileName);
            if (iniPath == null)
            {
                return Bl1Fail(
                    "the " + fileName + " path could not be worked out, so nothing was changed.");
            }

            if (File.Exists(iniPath) == false)
            {
                return Bl1Fail(
                    fileName + " was not found (" + iniPath + "). Launch " +
                    profile.DisplayName + " once so it creates its config files, then try again. Nothing was changed.");
            }

            string backupPath = null;
            try
            {
                var originalBytes = File.ReadAllBytes(iniPath);
                bool utf8Bom;
                var text = DecodeIniText(originalBytes, out utf8Bom);
                var edited = edit(text);

                if (edited == text)
                {
                    if (verify(text) == true)
                    {
                        var already = new PatchResult();
                        already.Success = true;
                        already.Message = alreadyMessage;
                        return already;
                    }

                    return Bl1Fail(unreachableMessage);
                }

                string backupError;
                if (TryCreateIniBackup(
                        profile, iniPath, originalBytes,
                        out backupPath, out backupError) == false)
                {
                    return Bl1Fail(
                        "a backup of " + fileName + " could not be written (" +
                        backupError + "), so nothing was changed.");
                }

                ClearReadOnly(iniPath);
                File.WriteAllBytes(iniPath, EncodeIniText(edited, utf8Bom));

                bool checkBom;
                var checkText = DecodeIniText(
                    File.ReadAllBytes(iniPath), out checkBom);
                if (verify(checkText) == false)
                {
                    try
                    {
                        File.Copy(backupPath, iniPath, true);
                    }
                    catch
                    {
                    }

                    return Bl1Fail(
                        "the change did not verify after writing, so " +
                        fileName + " was put back from its backup.");
                }

                var result = new PatchResult();
                result.Success = true;
                result.Message = doneMessage + " (backup: " + backupPath + ").";
                result.BackupPath = backupPath;
                return result;
            }
            catch (Exception ex)
            {
                // If the write itself failed partway, put the
                // backup back before reporting.
                if (backupPath != null)
                {
                    try
                    {
                        File.Copy(backupPath, iniPath, true);
                        return Bl1Fail(
                            "editing " + fileName + " failed (" + ex.Message +
                            "), so it was put back from its backup.");
                    }
                    catch
                    {
                    }
                }

                return Bl1Fail(
                    "editing " + fileName + " failed (" + ex.Message + "). Nothing was changed.");
            }
        }

        // ---- BL1 console key ----

        public static string GetBl1ConsoleKey(Bl1Edition edition)
        {
            return GetConsoleKey(Bl1ProfileFor(edition));
        }

        public static PatchResult SetBl1ConsoleKey(
            Bl1Edition edition, string key)
        {
            var profile = Bl1ProfileFor(edition);
            var canonical = CanonicalConsoleKey(key);
            if (canonical == null)
            {
                return Bl1Fail(
                    "\"" + key + "\" is not a console key name the editor knows, so the console key was not set.");
            }

            var guard = Bl1RunningGuard(profile);
            if (guard != null)
            {
                return guard;
            }

            string note;
            bool ok = TrySetConsoleKey(profile, canonical, out note);
            var result = new PatchResult();
            result.Success = ok;
            result.Message = CapitalizeFirst(note);
            if (ok == true)
            {
                result.BackupPath = FindNewestIniBackup(profile);
            }

            return result;
        }

        public static PatchResult RestoreBl1ConsoleKey(Bl1Edition edition)
        {
            var profile = Bl1ProfileFor(edition);
            var guard = Bl1RunningGuard(profile);
            if (guard != null)
            {
                return guard;
            }

            string note;
            int code = TryRestoreConsoleKey(profile, out note);
            var result = new PatchResult();
            result.Success = code == 0;
            result.Message = CapitalizeFirst(note);
            if (code == 0)
            {
                result.BackupPath = FindNewestIniBackup(profile);
            }

            return result;
        }

        // ---- BL1 exec key binding (Text Mods helper) ----
        //
        // BL1 text mods run with `exec patch.txt` from the
        // console each session. This optional helper binds
        // that command to a key in WillowInput.ini so one
        // keypress at the title screen loads the mods:
        //   Bindings=(Name="F9",Command="exec patch.txt")
        // The binding lives with the other key bindings —
        // [WillowGame.WillowPlayerInput] when present (the
        // original's section), else [Engine.PlayerInput]
        // (Enhanced), else a fresh [Engine.PlayerInput]
        // section is appended. Our binding is recognized by
        // its exec patch.txt command, so set/remove touch
        // only that line and every other binding keeps its
        // exact bytes.

        public const string Bl1ExecFileName = "patch.txt";

        private static readonly string[] _Bl1BindingSections =
        {
            "[WillowGame.WillowPlayerInput]",
            "[Engine.PlayerInput]",
        };

        // The key currently bound to exec patch.txt, or null
        // when WillowInput.ini has no such binding.
        public static string GetBl1ExecBindingKey(Bl1Edition edition)
        {
            try
            {
                var path = ConsoleIniPath(Bl1ProfileFor(edition));
                if (path == null || File.Exists(path) == false)
                {
                    return null;
                }

                bool utf8Bom;
                var text = DecodeIniText(File.ReadAllBytes(path), out utf8Bom);
                return ParseExecBindingKey(text);
            }
            catch
            {
                return null;
            }
        }

        public static PatchResult SetBl1ExecBinding(
            Bl1Edition edition, string key)
        {
            var canonical = CanonicalConsoleKey(key);
            if (canonical == null)
            {
                return Bl1Fail(
                    "\"" + key + "\" is not a key name the editor knows, so the exec binding was not set.");
            }

            return ApplyIniEdit(
                Bl1ProfileFor(edition), "WillowInput.ini",
                text => EditExecBindingText(text, canonical),
                text => string.Equals(
                    ParseExecBindingKey(text), canonical,
                    StringComparison.OrdinalIgnoreCase),
                "Exec binding set — pressing " + canonical +
                    " in game now runs exec " + Bl1ExecFileName + ".",
                "Exec binding is already on " + canonical +
                    " in WillowInput.ini. Nothing was changed.",
                "The exec binding could not be written to WillowInput.ini. Nothing was changed.");
        }

        public static PatchResult RemoveBl1ExecBinding(Bl1Edition edition)
        {
            return ApplyIniEdit(
                Bl1ProfileFor(edition), "WillowInput.ini",
                text => EditExecBindingText(text, null),
                text => ParseExecBindingKey(text) == null,
                "Exec binding removed — no key runs exec " +
                    Bl1ExecFileName + " anymore.",
                "No exec binding was found in WillowInput.ini. Nothing was changed.",
                "The exec binding could not be removed from WillowInput.ini. Nothing was changed.");
        }

        // Finds our binding's key: a Bindings= line inside a
        // bindings section whose Command is exec patch.txt.
        internal static string ParseExecBindingKey(string text)
        {
            string found = null;
            bool inBindings = false;
            foreach (var rawLine in SplitIniLines(text))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("[") == true)
                {
                    inBindings = IsBl1BindingSection(line);
                    continue;
                }

                if (inBindings == true && IsExecBindingLine(line) == true)
                {
                    found = ParseBindingName(line) ?? found;
                }
            }

            return found;
        }

        private static bool IsBl1BindingSection(string trimmedLine)
        {
            foreach (var section in _Bl1BindingSections)
            {
                if (string.Equals(
                        trimmedLine, section,
                        StringComparison.OrdinalIgnoreCase) == true)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsExecBindingLine(string trimmedLine)
        {
            if (IsIniKeyLine(trimmedLine, "Bindings") == false)
            {
                return false;
            }

            var compact = trimmedLine.Replace(" ", "").Replace("\t", "");
            return compact.IndexOf(
                "Command=\"exec" + Bl1ExecFileName + "\"",
                StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ParseBindingName(string trimmedLine)
        {
            var at = trimmedLine.IndexOf(
                "Name=\"", StringComparison.OrdinalIgnoreCase);
            if (at < 0)
            {
                return null;
            }

            var start = at + "Name=\"".Length;
            var end = trimmedLine.IndexOf('"', start);
            if (end <= start)
            {
                return null;
            }

            return trimmedLine.Substring(start, end - start);
        }

        // Sets (key != null) or removes (key == null) the
        // exec binding. Existing exec-binding lines in the
        // bindings sections are dropped first; a set then
        // appends the binding at the end of the preferred
        // section present ([WillowGame.WillowPlayerInput]
        // before [Engine.PlayerInput]), or appends a fresh
        // [Engine.PlayerInput] section when neither exists.
        // Every other line keeps its exact bytes.
        internal static string EditExecBindingText(string text, string key)
        {
            var newline = text.Contains("\r\n") == true ? "\r\n" : "\n";
            var lines = new List<string>(SplitIniLines(text));

            // Locate the bindings sections (index + end).
            var sectionStarts = new Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase);
            var sectionEnds = new Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase);
            string currentSection = null;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("[") == false)
                {
                    continue;
                }

                if (currentSection != null &&
                    sectionEnds.ContainsKey(currentSection) == false)
                {
                    sectionEnds[currentSection] = i;
                }

                currentSection = IsBl1BindingSection(line) == true
                    ? line
                    : null;
                if (currentSection != null &&
                    sectionStarts.ContainsKey(currentSection) == false)
                {
                    sectionStarts[currentSection] = i;
                }
            }

            if (currentSection != null &&
                sectionEnds.ContainsKey(currentSection) == false)
            {
                sectionEnds[currentSection] = lines.Count;
            }

            // Drop existing exec-binding lines.
            var kept = new List<string>();
            bool inBindings = false;
            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (line.StartsWith("[") == true)
                {
                    inBindings = IsBl1BindingSection(line);
                }
                else if (inBindings == true &&
                    IsExecBindingLine(line) == true)
                {
                    continue;
                }

                kept.Add(rawLine);
            }

            lines = kept;
            if (key == null)
            {
                return string.Join(newline, lines.ToArray());
            }

            var bindingLine =
                "Bindings=(Name=\"" + key + "\",Command=\"exec " +
                Bl1ExecFileName + "\")";

            // Re-locate the preferred section in the kept
            // lines and append at its end (before trailing
            // blank lines of the section).
            string preferred = null;
            foreach (var section in _Bl1BindingSections)
            {
                if (sectionStarts.ContainsKey(section) == true)
                {
                    preferred = section;
                    break;
                }
            }

            if (preferred == null)
            {
                if (lines.Count > 0 && lines[lines.Count - 1] != "")
                {
                    lines.Add("");
                }

                lines.Add("[Engine.PlayerInput]");
                lines.Add(bindingLine);
                lines.Add("");
                return string.Join(newline, lines.ToArray());
            }

            int start = -1;
            int end = lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("[") == false)
                {
                    continue;
                }

                if (start < 0)
                {
                    if (string.Equals(
                            line, preferred,
                            StringComparison.OrdinalIgnoreCase) == true)
                    {
                        start = i;
                    }
                }
                else
                {
                    end = i;
                    break;
                }
            }

            int insertAt = end;
            while (insertAt > start + 1 && lines[insertAt - 1].Trim() == "")
            {
                insertAt--;
            }

            lines.Insert(insertAt, bindingLine);
            return string.Join(newline, lines.ToArray());
        }

        private static string CapitalizeFirst(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return text;
            }

            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        // ---- BL1 startup movies ----

        // Counts the [FullScreenMovie] lines that matter:
        // active StartupMovies= (the game plays these),
        // commented ;StartupMovies= (skipped by an earlier
        // edit), and SkippableMovies= (left alone always).
        internal static void AnalyzeStartupMovies(
            string text,
            out bool sectionFound, out int activeMovies,
            out int commentedMovies, out int skippableMovies)
        {
            sectionFound = false;
            activeMovies = 0;
            commentedMovies = 0;
            skippableMovies = 0;
            bool inSection = false;
            foreach (var rawLine in SplitIniLines(text))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("[") == true)
                {
                    inSection = string.Equals(
                        line, "[FullScreenMovie]",
                        StringComparison.OrdinalIgnoreCase);
                    if (inSection == true)
                    {
                        sectionFound = true;
                    }

                    continue;
                }

                if (inSection == false)
                {
                    continue;
                }

                if (IsIniKeyLine(line, "StartupMovies") == true)
                {
                    activeMovies++;
                }
                else if (IsCommentedStartupMoviesLine(line) == true)
                {
                    commentedMovies++;
                }
                else if (IsIniKeyLine(line, "SkippableMovies") == true)
                {
                    skippableMovies++;
                }
            }
        }

        private static bool IsCommentedStartupMoviesLine(string trimmedLine)
        {
            if (trimmedLine.StartsWith(";") == false)
            {
                return false;
            }

            var rest = trimmedLine.Substring(1).TrimStart();
            return IsIniKeyLine(rest, "StartupMovies");
        }

        // Skipped means: the section is there, no active
        // StartupMovies lines remain, and there is evidence
        // of skipping — commented StartupMovies lines, or a
        // section holding only SkippableMovies lines. An
        // empty section or a missing section is not
        // "skipped"; the note text explains those cases.
        internal static bool StartupMoviesSkippedFromText(string text)
        {
            bool sectionFound;
            int activeMovies;
            int commentedMovies;
            int skippableMovies;
            AnalyzeStartupMovies(
                text, out sectionFound, out activeMovies,
                out commentedMovies, out skippableMovies);
            return sectionFound == true && activeMovies == 0 &&
                (commentedMovies > 0 || skippableMovies > 0);
        }

        private static string Bl1StartupMoviesNote(
            bool sectionFound, int activeMovies,
            int commentedMovies, int skippableMovies)
        {
            if (sectionFound == false)
            {
                return "WillowEngine.ini has no [FullScreenMovie] section, so there are no startup movie lines to skip.";
            }

            if (activeMovies == 0 && commentedMovies == 0 &&
                skippableMovies == 0)
            {
                return "No startup movie lines found in [FullScreenMovie], so there is nothing to skip.";
            }

            return "";
        }

        // Comments (skip) or uncomments (restore) the
        // StartupMovies= lines inside [FullScreenMovie].
        // Commenting prefixes the whole original line with
        // ';' and restoring removes exactly that one ';', so
        // a skip + restore round-trip returns the file to
        // its exact original bytes. SkippableMovies lines
        // and everything outside the section are untouched.
        internal static string EditStartupMoviesText(string text, bool skip)
        {
            var newline = text.Contains("\r\n") == true ? "\r\n" : "\n";
            var lines = new List<string>(SplitIniLines(text));
            bool inSection = false;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("[") == true)
                {
                    inSection = string.Equals(
                        line, "[FullScreenMovie]",
                        StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                if (inSection == false)
                {
                    continue;
                }

                if (skip == true &&
                    IsIniKeyLine(line, "StartupMovies") == true)
                {
                    lines[i] = ";" + lines[i];
                }
                else if (skip == false &&
                    IsCommentedStartupMoviesLine(line) == true)
                {
                    int semi = lines[i].IndexOf(';');
                    if (semi >= 0)
                    {
                        lines[i] = lines[i].Remove(semi, 1);
                    }
                }
            }

            return string.Join(newline, lines.ToArray());
        }

        public static bool? GetBl1StartupMoviesSkipped(Bl1Edition edition)
        {
            bool sectionFound;
            int activeMovies;
            int commentedMovies;
            int skippableMovies;
            return GetBl1StartupMoviesSkipped(
                edition, out sectionFound, out activeMovies,
                out commentedMovies, out skippableMovies);
        }

        private static bool? GetBl1StartupMoviesSkipped(
            Bl1Edition edition,
            out bool sectionFound, out int activeMovies,
            out int commentedMovies, out int skippableMovies)
        {
            sectionFound = false;
            activeMovies = 0;
            commentedMovies = 0;
            skippableMovies = 0;
            try
            {
                var path = IniFilePath(
                    Bl1ProfileFor(edition), "WillowEngine.ini");
                if (path == null || File.Exists(path) == false)
                {
                    return null;
                }

                bool utf8Bom;
                var text = DecodeIniText(File.ReadAllBytes(path), out utf8Bom);
                AnalyzeStartupMovies(
                    text, out sectionFound, out activeMovies,
                    out commentedMovies, out skippableMovies);
                return sectionFound == true && activeMovies == 0 &&
                    (commentedMovies > 0 || skippableMovies > 0);
            }
            catch
            {
                return null;
            }
        }

        public static PatchResult SetBl1SkipStartupMovies(
            Bl1Edition edition, bool skip)
        {
            var profile = Bl1ProfileFor(edition);
            return ApplyIniEdit(
                profile, "WillowEngine.ini",
                text => EditStartupMoviesText(text, skip),
                text => StartupMoviesSkippedFromText(text) == skip,
                skip == true
                    ? "Startup movies skipped — the StartupMovies lines in WillowEngine.ini are commented out, so the game goes straight to the menu."
                    : "Startup movies restored — the StartupMovies lines in WillowEngine.ini are active again.",
                skip == true
                    ? "Startup movies are already skipped in WillowEngine.ini. Nothing was changed."
                    : "Startup movies are already on in WillowEngine.ini. Nothing was changed.",
                skip == true
                    ? "No startup movie lines found in WillowEngine.ini's [FullScreenMovie] section, so there is nothing to skip. Nothing was changed."
                    : "No commented StartupMovies lines were found to restore in WillowEngine.ini. Nothing was changed.");
        }

        // ---- BL1 launcher (GOTY Enhanced only) ----

        public static bool? GetBl1LauncherDisabled()
        {
            try
            {
                var path = IniFilePath(
                    _Bl1EnhancedProfile, "WillowGame.ini");
                if (path == null || File.Exists(path) == false)
                {
                    return null;
                }

                bool utf8Bom;
                var text = DecodeIniText(File.ReadAllBytes(path), out utf8Bom);
                var value = ParseIniKey(text, "[Engine.GameInfo]", "DisableLauncher");
                return string.Equals(
                    value, "True", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return null;
            }
        }

        public static PatchResult SetBl1DisableLauncher(bool disable)
        {
            return ApplyIniEdit(
                _Bl1EnhancedProfile, "WillowGame.ini",
                text => EditIniKeyText(
                    text, "[Engine.GameInfo]", "DisableLauncher",
                    disable == true ? "True" : "False"),
                text => string.Equals(
                    ParseIniKey(text, "[Engine.GameInfo]", "DisableLauncher"),
                    disable == true ? "True" : "False",
                    StringComparison.OrdinalIgnoreCase),
                disable == true
                    ? "Launcher disabled — DisableLauncher=True is set in WillowGame.ini, so the game starts straight into Borderlands 1."
                    : "Launcher restored — DisableLauncher=False is set in WillowGame.ini, so the launcher window shows again.",
                disable == true
                    ? "The launcher is already disabled in WillowGame.ini. Nothing was changed."
                    : "The launcher is already on in WillowGame.ini. Nothing was changed.",
                "DisableLauncher could not be set in WillowGame.ini. Nothing was changed.");
        }

        // ---- BL1 fall damage (patch.txt set command) ----
        //
        // How Borderlands 1 fall damage works (read from the
        // game's own code, both editions): when a pawn lands,
        // Engine Pawn.TakeFallingDamage deals damage only
        // when the fall speed passes MaxFallSpeed (default
        // 1200) — damage is -100 * (fall speed / MaxFallSpeed),
        // capped at MaxFallSpeed, and only once the speed is
        // past -1.0 * MaxFallSpeed. MaxFallSpeed is a plain
        // pawn property with no config flag, so no INI edit
        // can reach it; a console `set` command can. The
        // switch therefore manages one marked block in
        // patch.txt (the BL1 Text Mods exec file):
        //
        //   ### TJ Game Patch: Remove Fall Damage
        //   set WillowGame.WillowPlayerPawn MaxFallSpeed 100000
        //
        // 100000 puts the damage thresholds (-50000 and
        // -100000) far past any speed a fall can reach
        // (terminal velocity is about 2500), so the damage
        // math never triggers. Restore flips the value back
        // to the game's 1200. The set is scoped to the
        // player pawn class, so enemies keep their vanilla
        // fall damage. Text Mods deploys preserve the block
        // (see Bl1TextMods.Deploy).
        //
        // Honest limit: WillowPlayerPawn.Landed also calls
        // a native ProcessFallDistance with the fall's
        // distance. That code is compiled into the game and
        // no set command reaches it; if it deals damage of
        // its own, long falls may still hurt after this
        // switch. The card says so plainly.
        //
        // Write discipline matches the INI patches: refuse
        // while the game runs, back up first (verified),
        // write, re-read, verify the block value — a failed
        // verify puts the backup back. A patch.txt this
        // editor did not merge is never edited: the switch
        // explains and changes nothing (deploying text mods
        // first backs the foreign file up, after which the
        // switch can work).

        // One marked patch.txt block per switch. The three
        // switches (fall damage, infinite ammo, bottomless
        // ammo pools) share the block machinery below: read
        // state from the block, edit the block's set lines,
        // write with the INI patches' discipline. Only the
        // marked block counts — a set line the user wrote
        // elsewhere in the file is theirs and is never read
        // as a switch's state or rewritten.
        private sealed class Bl1PatchSwitchDef
        {
            public string Header;
            public string[] OnLines;
            public string[] OffLines;
            public string[] Prefixes;
            public string Noun;
            public string AlreadyOn;
            public string AlreadyOff;
            public Func<Bl1Edition, string> OnMessage;
            public Func<Bl1Edition, string> OffMessage;
        }

        internal const string Bl1FallDamageBlockHeader =
            "### TJ Game Patch: Remove Fall Damage";

        internal const string Bl1FallDamageSetOn =
            "set WillowGame.WillowPlayerPawn MaxFallSpeed 100000";

        internal const string Bl1FallDamageSetOff =
            "set WillowGame.WillowPlayerPawn MaxFallSpeed 1200";

        internal const string Bl1InfiniteAmmoBlockHeader =
            "### TJ Game Patch: Infinite Ammo";

        internal const string Bl1BottomlessPoolsBlockHeader =
            "### TJ Game Patch: Bottomless Ammo Pools";

        internal const string Bl1CalmFlourishBlockHeader =
            "### TJ Game Patch: Calm Inventory Flourish";

        internal const string Bl1CalmFlourishSetOn =
            "set WillowGame.StatusMenuExGFxMovie CachedMaxCapacity 2147483647";

        internal const string Bl1CalmFlourishSetOff =
            "set WillowGame.StatusMenuExGFxMovie CachedMaxCapacity 0";

        private static readonly Bl1PatchSwitchDef _Bl1FallDamageSwitch =
            new Bl1PatchSwitchDef
            {
                Header = Bl1FallDamageBlockHeader,
                OnLines = new[] { Bl1FallDamageSetOn },
                OffLines = new[] { Bl1FallDamageSetOff },
                Prefixes = new[]
                {
                    "set WillowGame.WillowPlayerPawn MaxFallSpeed",
                },
                Noun = "fall damage",
                AlreadyOn =
                    "Fall damage is already removed in patch.txt. Nothing was changed.",
                AlreadyOff =
                    "Fall damage is already restored in patch.txt. Nothing was changed.",
                OnMessage = edition =>
                    "Fall damage removed — patch.txt now raises your fall-speed limit (MaxFallSpeed 100000) so falls never reach damaging speed. In game, " + Bl1PatchExecHint(edition) + " once per session to apply it.",
                OffMessage = edition =>
                    "Fall damage restored — patch.txt sets the fall-speed limit back to the game's 1200. In game, " + Bl1PatchExecHint(edition) + " (or restart the game) to apply it.",
            };

        // The game's own infinite-ammo flag
        // (Engine.InventoryManager.bInfiniteAmmo — the same
        // flag the Loaded cheat toggles). ConsumeAmmo skips
        // the pool drain, grenade cost is forced to 0, and
        // the Eridan battery never decrements. Catch:
        // InventoryManager.SetupFor sets the flag False for
        // human pawns on every spawn, so the exec must run
        // in game after loading in, and again after travel
        // or respawn — the card and status say so plainly.
        // Both class lines ship (the concrete Willow class
        // mirrors the fall-damage precedent; either alone
        // may suffice, both together are harmless).
        private static readonly Bl1PatchSwitchDef _Bl1InfiniteAmmoSwitch =
            new Bl1PatchSwitchDef
            {
                Header = Bl1InfiniteAmmoBlockHeader,
                OnLines = new[]
                {
                    "set Engine.InventoryManager bInfiniteAmmo True",
                    "set WillowGame.WillowInventoryManager bInfiniteAmmo True",
                },
                OffLines = new[]
                {
                    "set Engine.InventoryManager bInfiniteAmmo False",
                    "set WillowGame.WillowInventoryManager bInfiniteAmmo False",
                },
                Prefixes = new[]
                {
                    "set Engine.InventoryManager bInfiniteAmmo",
                    "set WillowGame.WillowInventoryManager bInfiniteAmmo",
                },
                Noun = "infinite ammo",
                AlreadyOn =
                    "Infinite ammo is already on in patch.txt. Nothing was changed.",
                AlreadyOff =
                    "Infinite ammo is already off in patch.txt. Nothing was changed.",
                OnMessage = edition =>
                    "Infinite ammo on — patch.txt sets the game's own infinite-ammo flag, so guns, grenades and Eridan weapons never drain. In game, " + Bl1PatchExecHint(edition) + " AFTER you load in: the game resets this flag every time your character spawns, so run it again after fast travel or respawn. One honest edge: a pool at exactly 0 still needs one ammo pickup before its clip refills.",
                OffMessage = edition =>
                    "Infinite ammo off — patch.txt sets the flag back to False, so ammo drains like the base game. In game, " + Bl1PatchExecHint(edition) + " after loading in (or restart the game) to apply it.",
            };

        // Both capacity clamps read
        // ResourcePoolDefinition.TotalUpgradeCount live
        // (stock 6): GetUpgradeLevel takes
        // Min(level, TotalUpgradeCount) and SetUpgradeLevel
        // rejects anything past it, which is why save-side
        // SDU levels above 6 buy nothing. Raising the count
        // to 1000 raises both clamps, so editor-written SDU
        // levels hold their capacity (SMG 180,360 at SDU
        // 1000). Title-screen exec persists (definitions
        // load at boot); with the switch off the next load
        // clamps pools back to legit sizes, ammo
        // full-at-cap — no save damage either way.
        private static readonly Bl1PatchSwitchDef _Bl1BottomlessPoolsSwitch =
            new Bl1PatchSwitchDef
            {
                Header = Bl1BottomlessPoolsBlockHeader,
                OnLines = new[]
                {
                    "set Engine.ResourcePoolDefinition TotalUpgradeCount 1000",
                },
                OffLines = new[]
                {
                    "set Engine.ResourcePoolDefinition TotalUpgradeCount 6",
                },
                Prefixes = new[]
                {
                    "set Engine.ResourcePoolDefinition TotalUpgradeCount",
                },
                Noun = "bottomless ammo pools",
                AlreadyOn =
                    "Bottomless ammo pools are already on in patch.txt. Nothing was changed.",
                AlreadyOff =
                    "Bottomless ammo pools are already off in patch.txt. Nothing was changed.",
                OnMessage = edition =>
                    "Bottomless ammo pools on — patch.txt raises the SDU upgrade cap from 6 to 1000, so high SDU levels hold their capacity instead of clamping to 6. In game, " + Bl1PatchExecHint(edition) + " once per session (the title screen is fine), then use Fill Bottomless Ammo on the Character page to fill every pool.",
                OffMessage = edition =>
                    "Bottomless ammo pools off — patch.txt sets the SDU upgrade cap back to the game's 6. In game, " + Bl1PatchExecHint(edition) + " (or restart the game) to apply it; pools above SDU 6 clamp back to their normal sizes on the next load, ammo full-at-cap.",
            };

        // Huge-backpack menu crash, flourish half (study:
        // bl1-inventory-virtualization-study.md). On first
        // inventory open, FlourishNewSlots fires one
        // ActionScript invoke per slot for
        // (MaxCapacity - CachedMaxCapacity) slots — 200,000
        // invokes at the crashing size. Setting
        // CachedMaxCapacity to int.MaxValue makes that
        // count negative, so the flourish never runs. The
        // native per-slot list build is the other half of
        // the crash and no set command reaches it — the
        // Huge Backpack Fix SDK mod (SDK Mods card) is the
        // full cure; this switch is the diagnostic +
        // partial mitigation, and the card says so.
        // GOTY Enhanced only in effect (the original game
        // has no StatusMenuExGFxMovie; the set is inert
        // there), so the switch is offered for both
        // editions with the wording naming Enhanced.
        private static readonly Bl1PatchSwitchDef _Bl1CalmFlourishSwitch =
            new Bl1PatchSwitchDef
            {
                Header = Bl1CalmFlourishBlockHeader,
                OnLines = new[] { Bl1CalmFlourishSetOn },
                OffLines = new[] { Bl1CalmFlourishSetOff },
                Prefixes = new[]
                {
                    "set WillowGame.StatusMenuExGFxMovie CachedMaxCapacity",
                },
                Noun = "calm inventory flourish",
                AlreadyOn =
                    "Calm Inventory Flourish is already on in patch.txt. Nothing was changed.",
                AlreadyOff =
                    "Calm Inventory Flourish is already off in patch.txt. Nothing was changed.",
                OnMessage = edition =>
                    "Calm Inventory Flourish on — patch.txt stops the new-slot flourish animation storm that huge backpacks trigger on first inventory open. In game, " + Bl1PatchExecHint(edition) + " once per session, before opening the inventory. Honest scope: this calms the animation half of the huge-backpack menu crash; the full cure is the Huge Backpack Fix mod on the SDK Mods card.",
                OffMessage = edition =>
                    "Calm Inventory Flourish off — patch.txt sets the flourish counter back to the game's 0, so the new-slot animation plays like stock. In game, " + Bl1PatchExecHint(edition) + " (or restart the game) to apply it.",
            };

        private static readonly Bl1PatchSwitchDef[] _Bl1PatchSwitches =
        {
            _Bl1FallDamageSwitch,
            _Bl1InfiniteAmmoSwitch,
            _Bl1BottomlessPoolsSwitch,
            _Bl1CalmFlourishSwitch,
        };

        private static bool Bl1LineMatchesPrefix(
            string line, string[] prefixes)
        {
            for (int i = 0; i < prefixes.Length; i++)
            {
                if (line.StartsWith(
                        prefixes[i],
                        StringComparison.OrdinalIgnoreCase) == true)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Bl1LinesEqual(
            List<string> actual, string[] expected)
        {
            if (actual.Count != expected.Length)
            {
                return false;
            }

            var remaining = new List<string>(expected);
            foreach (var line in actual)
            {
                int index = remaining.FindIndex(candidate =>
                    string.Equals(
                        candidate, line,
                        StringComparison.OrdinalIgnoreCase) == true);
                if (index < 0)
                {
                    return false;
                }

                remaining.RemoveAt(index);
            }

            return remaining.Count == 0;
        }

        // Finds a switch's block in patch.txt lines: the
        // header index (-1 when absent) and the indices of
        // the block's set lines (prefix matches under the
        // header, blank lines skipped, stopping at the
        // next ### header or the first non-blank line that
        // is not one of the switch's set lines).
        private static void FindBl1PatchBlock(
            List<string> lines, Bl1PatchSwitchDef def,
            out int headerIndex, out List<int> setLineIndices)
        {
            headerIndex = -1;
            setLineIndices = new List<int>();
            for (int i = 0; i < lines.Count; i++)
            {
                if (string.Equals(
                        lines[i].Trim(), def.Header,
                        StringComparison.Ordinal) == true)
                {
                    headerIndex = i;
                    break;
                }
            }

            if (headerIndex < 0)
            {
                return;
            }

            for (int j = headerIndex + 1; j < lines.Count; j++)
            {
                var line = lines[j].Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                if (Bl1LineMatchesPrefix(line, def.Prefixes) == true)
                {
                    setLineIndices.Add(j);
                    continue;
                }

                break;
            }
        }

        // Reads a switch's block state from patch.txt text:
        // true = on lines present, false = off lines
        // present, null = no readable block (absent, a
        // header without its set lines, or a mixed block).
        private static bool? Bl1PatchSwitchFromText(
            string text, Bl1PatchSwitchDef def)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return null;
            }

            var lines = new List<string>(SplitIniLines(text));
            int headerIndex;
            List<int> setLineIndices;
            FindBl1PatchBlock(lines, def, out headerIndex, out setLineIndices);
            if (headerIndex < 0 || setLineIndices.Count == 0)
            {
                return null;
            }

            var actual = new List<string>();
            foreach (var index in setLineIndices)
            {
                actual.Add(lines[index].Trim());
            }

            if (Bl1LinesEqual(actual, def.OnLines) == true)
            {
                return true;
            }

            if (Bl1LinesEqual(actual, def.OffLines) == true)
            {
                return false;
            }

            return null;
        }

        // Ensures a switch's block is present with the
        // wanted lines. Everything outside the block's set
        // lines is preserved; the file's newline style is
        // kept. A missing block is appended (with a blank
        // separator line when the file has content); a
        // header without set lines gains them under it.
        private static string EditBl1PatchSwitchText(
            string text, Bl1PatchSwitchDef def, bool on)
        {
            var wanted = on == true ? def.OnLines : def.OffLines;
            var newline = text != null && text.Contains("\r\n") == true
                ? "\r\n"
                : "\n";
            var lines = new List<string>(
                SplitIniLines(text ?? ""));

            int headerIndex;
            List<int> setLineIndices;
            FindBl1PatchBlock(lines, def, out headerIndex, out setLineIndices);

            if (headerIndex >= 0)
            {
                int insertAt = setLineIndices.Count > 0
                    ? setLineIndices[0]
                    : headerIndex + 1;
                for (int i = setLineIndices.Count - 1; i >= 0; i--)
                {
                    lines.RemoveAt(setLineIndices[i]);
                }

                for (int i = wanted.Length - 1; i >= 0; i--)
                {
                    lines.Insert(insertAt, wanted[i]);
                }

                return string.Join(newline, lines.ToArray());
            }

            // No block yet: append one. SplitIniLines keeps a
            // trailing empty entry for a final newline, so
            // drop trailing blanks before appending, then end
            // with a newline.
            while (lines.Count > 0 &&
                lines[lines.Count - 1].Trim().Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }

            if (lines.Count > 0)
            {
                lines.Add("");
            }

            lines.Add(def.Header);
            foreach (var line in wanted)
            {
                lines.Add(line);
            }

            lines.Add("");
            return string.Join(newline, lines.ToArray());
        }

        internal static bool? Bl1FallDamageFromText(string text)
        {
            return Bl1PatchSwitchFromText(text, _Bl1FallDamageSwitch);
        }

        internal static string EditBl1FallDamageText(
            string text, bool remove)
        {
            return EditBl1PatchSwitchText(text, _Bl1FallDamageSwitch, remove);
        }

        internal static bool? Bl1InfiniteAmmoFromText(string text)
        {
            return Bl1PatchSwitchFromText(text, _Bl1InfiniteAmmoSwitch);
        }

        internal static string EditBl1InfiniteAmmoText(
            string text, bool on)
        {
            return EditBl1PatchSwitchText(text, _Bl1InfiniteAmmoSwitch, on);
        }

        internal static bool? Bl1BottomlessPoolsFromText(string text)
        {
            return Bl1PatchSwitchFromText(text, _Bl1BottomlessPoolsSwitch);
        }

        internal static string EditBl1BottomlessPoolsText(
            string text, bool on)
        {
            return EditBl1PatchSwitchText(text, _Bl1BottomlessPoolsSwitch, on);
        }

        internal static bool? Bl1CalmFlourishFromText(string text)
        {
            return Bl1PatchSwitchFromText(text, _Bl1CalmFlourishSwitch);
        }

        internal static string EditBl1CalmFlourishText(
            string text, bool on)
        {
            return EditBl1PatchSwitchText(text, _Bl1CalmFlourishSwitch, on);
        }

        private static bool? GetBl1PatchSwitchOn(
            Bl1Edition edition, Bl1PatchSwitchDef def)
        {
            try
            {
                var exePath = FindBl1Exe(edition);
                if (exePath == null)
                {
                    return null;
                }

                var patchPath = Bl1TextMods.DeployedPath(exePath);
                if (patchPath == null || File.Exists(patchPath) == false)
                {
                    return false;
                }

                bool utf8Bom;
                var text = DecodeIniText(
                    File.ReadAllBytes(patchPath), out utf8Bom);
                var state = Bl1PatchSwitchFromText(text, def);
                return state ?? false;
            }
            catch
            {
                return null;
            }
        }

        public static bool? GetBl1FallDamageRemoved(Bl1Edition edition)
        {
            return GetBl1PatchSwitchOn(edition, _Bl1FallDamageSwitch);
        }

        public static bool? GetBl1InfiniteAmmoOn(Bl1Edition edition)
        {
            return GetBl1PatchSwitchOn(edition, _Bl1InfiniteAmmoSwitch);
        }

        public static bool? GetBl1BottomlessPoolsOn(Bl1Edition edition)
        {
            return GetBl1PatchSwitchOn(edition, _Bl1BottomlessPoolsSwitch);
        }

        public static bool? GetBl1CalmFlourishOn(Bl1Edition edition)
        {
            return GetBl1PatchSwitchOn(edition, _Bl1CalmFlourishSwitch);
        }

        private static string Bl1PatchExecHint(Bl1Edition edition)
        {
            var key = GetBl1ExecBindingKey(edition);
            return key != null
                ? "press " + key + " in game to run it"
                : "open the console in game and run: exec " + Bl1ExecFileName;
        }

        private static PatchResult SetBl1PatchSwitch(
            Bl1Edition edition, Bl1PatchSwitchDef def, bool on)
        {
            return SetBl1PatchSwitch(edition, def, on, false);
        }

        // adoptForeign: the user said yes to the adoption
        // dialog — the foreign patch.txt is backed up
        // (patch.txt.tjbak, the slot Text Mods Remove
        // restores) and adopted with every line kept,
        // then the switch block is written.
        private static PatchResult SetBl1PatchSwitch(
            Bl1Edition edition, Bl1PatchSwitchDef def, bool on,
            bool adoptForeign)
        {
            var profile = Bl1ProfileFor(edition);
            var guard = Bl1RunningGuard(profile);
            if (guard != null)
            {
                return guard;
            }

            var exePath = FindBl1Exe(edition);
            if (exePath == null)
            {
                return Bl1Fail(
                    profile.DisplayName + " was not found on this PC, so the " + def.Noun + " switch could not be written. Install it (Steam), then try again. Nothing was changed.");
            }

            return SetBl1PatchSwitchAtExe(
                edition, exePath, def, on, adoptForeign);
        }

        // Harness entry by switch index (0 fall damage,
        // 1 infinite ammo, 2 bottomless pools, 3 calm
        // flourish — the _Bl1PatchSwitches order).
        internal static PatchResult SetBl1PatchSwitchAtExeByIndex(
            Bl1Edition edition, string exePath, int switchIndex,
            bool on, bool adoptForeign)
        {
            return SetBl1PatchSwitchAtExe(
                edition, exePath, _Bl1PatchSwitches[switchIndex],
                on, adoptForeign);
        }

        // The switch write itself, against a known exe
        // path (the harness drives this with a fake game
        // tree). The running-game guard stays with the
        // caller above.
        private static PatchResult SetBl1PatchSwitchAtExe(
            Bl1Edition edition, string exePath,
            Bl1PatchSwitchDef def, bool on, bool adoptForeign)
        {
            var profile = Bl1ProfileFor(edition);
            var patchPath = Bl1TextMods.DeployedPath(exePath);
            if (patchPath == null)
            {
                return Bl1Fail(
                    "the patch.txt path could not be worked out, so nothing was changed.");
            }

            var exists = File.Exists(patchPath) == true;
            string backupPath = null;
            bool adoptedForeign = false;
            try
            {
                byte[] originalBytes = null;
                string text = null;
                bool utf8Bom = false;
                if (exists == true)
                {
                    originalBytes = File.ReadAllBytes(patchPath);
                    text = DecodeIniText(originalBytes, out utf8Bom);

                    // A patch.txt this editor did not merge
                    // and that does not already carry our
                    // block: without the user's yes it is
                    // left alone (the caller shows the
                    // adoption dialog at the switch); with
                    // it, the file is backed up and adopted
                    // with every line kept.
                    if (Bl1TextMods.IsOursDeployed(exePath) == false &&
                        Bl1PatchSwitchFromText(text, def) == null)
                    {
                        if (adoptForeign == false)
                        {
                            var refusal = Bl1Fail(
                                "the patch.txt beside the exe was not written by this editor, so it was left alone. Nothing was changed.");
                            refusal.NeedsAdoption = true;
                            return refusal;
                        }

                        string adoptionError;
                        if (Bl1TextMods.WriteAdoptionBackup(
                                exePath, out adoptionError) == false)
                        {
                            return Bl1Fail(
                                "a backup of patch.txt could not be written (" +
                                adoptionError + "), so nothing was changed.");
                        }

                        text = Bl1TextMods.AdoptForeignText(
                            text,
                            DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                        adoptedForeign = true;
                    }
                }
                else
                {
                    int ignored;
                    text = Bl1TextMods.BuildMergedText(
                        new List<Bl1TextModEntry>(), out ignored);
                }

                var edited = EditBl1PatchSwitchText(text, def, on);
                if (exists == true && edited == text &&
                    Bl1PatchSwitchFromText(text, def) == on)
                {
                    var already = new PatchResult();
                    already.Success = true;
                    already.Message = on == true
                        ? def.AlreadyOn
                        : def.AlreadyOff;
                    return already;
                }

                if (exists == true)
                {
                    string backupError;
                    if (TryCreateIniBackup(
                            profile, patchPath, originalBytes,
                            out backupPath, out backupError) == false)
                    {
                        return Bl1Fail(
                            "a backup of patch.txt could not be written (" +
                            backupError + "), so nothing was changed.");
                    }
                }

                ClearReadOnly(patchPath);
                File.WriteAllBytes(
                    patchPath, EncodeIniText(edited, utf8Bom));

                bool checkBom;
                var checkText = DecodeIniText(
                    File.ReadAllBytes(patchPath), out checkBom);
                if (Bl1PatchSwitchFromText(checkText, def) != on)
                {
                    try
                    {
                        if (backupPath != null)
                        {
                            File.Copy(backupPath, patchPath, true);
                        }
                        else
                        {
                            File.Delete(patchPath);
                        }
                    }
                    catch
                    {
                    }

                    return Bl1Fail(
                        "the " + def.Noun + " change did not verify after writing, so patch.txt was put back as it was.");
                }

                var result = new PatchResult();
                result.Success = true;
                result.Message = on == true
                    ? def.OnMessage(edition)
                    : def.OffMessage(edition);
                if (adoptedForeign == true)
                {
                    result.Message +=
                        " Your existing patch.txt was backed up (patch.txt.tjbak) and its lines were kept.";
                }

                if (backupPath != null)
                {
                    result.Message += " (backup: " + backupPath + ").";
                    result.BackupPath = backupPath;
                }

                return result;
            }
            catch (Exception ex)
            {
                if (backupPath != null)
                {
                    try
                    {
                        File.Copy(backupPath, patchPath, true);
                        return Bl1Fail(
                            "writing the " + def.Noun + " switch failed (" + ex.Message +
                            "), so patch.txt was put back from its backup.");
                    }
                    catch
                    {
                    }
                }

                return Bl1Fail(
                    "writing the " + def.Noun + " switch failed (" + ex.Message + "). Nothing was changed.");
            }
        }

        public static PatchResult SetBl1FallDamage(
            Bl1Edition edition, bool remove)
        {
            return SetBl1PatchSwitch(edition, _Bl1FallDamageSwitch, remove);
        }

        public static PatchResult SetBl1InfiniteAmmo(
            Bl1Edition edition, bool on)
        {
            return SetBl1PatchSwitch(edition, _Bl1InfiniteAmmoSwitch, on);
        }

        public static PatchResult SetBl1BottomlessPools(
            Bl1Edition edition, bool on)
        {
            return SetBl1PatchSwitch(edition, _Bl1BottomlessPoolsSwitch, on);
        }

        public static PatchResult SetBl1CalmFlourish(
            Bl1Edition edition, bool on)
        {
            return SetBl1PatchSwitch(edition, _Bl1CalmFlourishSwitch, on);
        }

        // Adoption variants: called after the user picks
        // "Back Up And Enable" in the foreign-patch.txt
        // dialog.
        public static PatchResult SetBl1FallDamageAdopting(
            Bl1Edition edition, bool remove)
        {
            return SetBl1PatchSwitch(
                edition, _Bl1FallDamageSwitch, remove, true);
        }

        public static PatchResult SetBl1InfiniteAmmoAdopting(
            Bl1Edition edition, bool on)
        {
            return SetBl1PatchSwitch(
                edition, _Bl1InfiniteAmmoSwitch, on, true);
        }

        public static PatchResult SetBl1BottomlessPoolsAdopting(
            Bl1Edition edition, bool on)
        {
            return SetBl1PatchSwitch(
                edition, _Bl1BottomlessPoolsSwitch, on, true);
        }

        public static PatchResult SetBl1CalmFlourishAdopting(
            Bl1Edition edition, bool on)
        {
            return SetBl1PatchSwitch(
                edition, _Bl1CalmFlourishSwitch, on, true);
        }

        // Text Mods deploy carry-over: every switch block
        // present in the current patch.txt is re-applied to
        // the freshly merged text with its current value,
        // so deploying text mods never silently undoes a
        // switch. Returns how many deployable set lines the
        // carried blocks add (for deploy verification).
        internal static int CarryBl1PatchSwitches(
            string currentText, ref string merged)
        {
            int carriedLines = 0;
            foreach (var def in _Bl1PatchSwitches)
            {
                var state = Bl1PatchSwitchFromText(currentText, def);
                if (state != null)
                {
                    merged = EditBl1PatchSwitchText(
                        merged, def, state.Value);
                    carriedLines += state.Value == true
                        ? def.OnLines.Length
                        : def.OffLines.Length;
                }
            }

            return carriedLines;
        }

        // ---- BL1 exe locator (installed label only) ----

        // Best-effort: Steam's uninstall registry entry,
        // Steam's appmanifest installdir, Steam library
        // folder scans, then the usual fixed folders. BL1
        // installs put the exe under Binaries\Win64
        // (Enhanced) or Binaries (original), so every
        // candidate folder is tried with each layout.
        // The returned path carries the edition (its
        // Binaries folder is where patch.txt lands), so
        // every consumer — fall-damage switch, Text Mods
        // deploy, SDK install — targets the edition the
        // user picked.
        public static string FindBl1Exe(Bl1Edition edition)
        {
            var profile = Bl1ProfileFor(edition);
            var libraries = new List<string>();
            foreach (var steamRoot in SteamRoots())
            {
                libraries.AddRange(SteamLibraries(steamRoot));
            }

            var roots = Bl1InstallRoots(
                profile, libraries, SteamInstallLocations(profile));
            return FindBl1ExeIn(edition, roots);
        }

        // Candidate install folders for one BL1 edition,
        // in trust order: registry InstallLocations,
        // appmanifest installdirs, library folder-name
        // scans (primary name + aliases), fixed folders.
        internal static IEnumerable<string> Bl1InstallRoots(
            Bl1Edition edition,
            IEnumerable<string> steamLibraries,
            IEnumerable<string> registryLocations)
        {
            return Bl1InstallRoots(
                Bl1ProfileFor(edition), steamLibraries, registryLocations);
        }

        private static IEnumerable<string> Bl1InstallRoots(
            PatchProfile profile,
            IEnumerable<string> steamLibraries,
            IEnumerable<string> registryLocations)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var roots = new List<string>();
            Action<string> add = root =>
            {
                if (string.IsNullOrEmpty(root) == false &&
                    seen.Add(root) == true)
                {
                    roots.Add(root);
                }
            };

            if (registryLocations != null)
            {
                foreach (var location in registryLocations)
                {
                    add(location);
                }
            }

            foreach (var dir in SteamAppManifestInstallDirs(
                profile, steamLibraries))
            {
                add(dir);
            }

            if (steamLibraries != null)
            {
                foreach (var library in steamLibraries)
                {
                    foreach (var folderName in SteamFolderNames(profile))
                    {
                        add(Path.Combine(
                            library, "steamapps", "common", folderName));
                    }
                }
            }

            foreach (var folderName in SteamFolderNames(profile))
            {
                add(@"C:\Program Files (x86)\Steam\steamapps\common\" +
                    folderName);
                add(@"C:\Program Files\Steam\steamapps\common\" +
                    folderName);
            }

            return roots;
        }

        // The exe search over explicit install folders —
        // split out so harness fixtures can drive it with
        // fake Steam trees. Layouts: Enhanced ships
        // Binaries\Win64\BorderlandsGOTY.exe, Original
        // ships Binaries\Borderlands.exe; Win32 and the
        // folder root stay probed for odd installs.
        internal static string FindBl1ExeIn(
            Bl1Edition edition, IEnumerable<string> installRoots)
        {
            var profile = Bl1ProfileFor(edition);
            var layouts = new[]
            {
                new[] { "Binaries", "Win64" },
                new[] { "Binaries", "Win32" },
                new[] { "Binaries" },
                new string[0],
            };

            if (installRoots == null)
            {
                return null;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var root in installRoots)
            {
                foreach (var layout in layouts)
                {
                    var parts = new List<string>();
                    parts.Add(root);
                    parts.AddRange(layout);
                    parts.Add(profile.ExeFileName);
                    var path = Path.Combine(parts.ToArray());
                    if (seen.Add(path) == false)
                    {
                        continue;
                    }

                    try
                    {
                        if (File.Exists(path) == true)
                        {
                            return path;
                        }
                    }
                    catch
                    {
                    }
                }
            }

            return null;
        }

        private static IEnumerable<string> SteamInstallLocations(
            PatchProfile profile)
        {
            var locations = new List<string>();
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
                            locations.Add(installLocation);
                        }
                    }
                }
                catch
                {
                }
            }

            return locations;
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
            PatchRecord record, byte[] bytes, PatchSite site, int version)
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

                if (ResolveSite(bytes, site, true, version) != recorded.Offset)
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
