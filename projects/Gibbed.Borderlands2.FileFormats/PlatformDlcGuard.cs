/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System;
using System.Collections.Generic;
using Gibbed.Borderlands2.GameInfo;
using WillowTwoSave = Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;

namespace Gibbed.Borderlands2.FileFormats
{
    // Added 2026-12-02 (TJRitz fork, console P0 pack): the DLC
    // conversion guard. Converting a character between platforms
    // is a built-in feature (General tab platform dropdown), but
    // some DLC never shipped on some consoles. Converting a save
    // that carries such DLC to a console without it makes the
    // game refuse the save or strip the content — silently, until
    // now. This guard finds those mismatches so the UI can warn
    // before converting. Warn-only by design: it reports, the
    // user decides.
    //
    // The matrix is deliberately small and evidence-based (see
    // platform-support-audit.md §5): Commander Lilith & the Fight
    // for Sanctuary (package 22, "Anemone") released in 2019 for
    // PC/PS4/Xbox One and is included in the Switch collection;
    // it never shipped on Xbox 360, PS3, PS Vita or NVIDIA
    // SHIELD (all pre-2019 platforms). The Pre-Sequel itself
    // never shipped on PS Vita. Every other BL2/TPS DLC shipped
    // on every platform the editor supports, so nothing else is
    // guarded until evidence says otherwise.
    public sealed class DlcConversionFinding
    {
        public string PackageDisplayName { get; internal set; }
        public string Evidence { get; internal set; }
        public string Reason { get; internal set; }
    }

    public static class PlatformDlcGuard
    {
        // Commander Lilith & the Fight for Sanctuary.
        public const int AnemonePackageId = 22;

        private static readonly Platform[] _AnemoneUnavailableOn =
        {
            Platform.X360,
            Platform.PS3,
            Platform.PSVita,
            Platform.Shield,
        };

        // extraItemPackageIds: DLC package ids of items the caller
        // knows about beyond the save's unpacked WeaponData /
        // ItemData (the editor passes bank items, which live in
        // the save as packed serials). May be null.
        public static List<DlcConversionFinding> FindConversionProblems(
            WillowTwoSave.WillowTwoPlayerSaveGame saveGame,
            GameKind game,
            Platform target,
            IEnumerable<int> extraItemPackageIds)
        {
            var findings = new List<DlcConversionFinding>();
            if (saveGame == null)
            {
                return findings;
            }

            if (game == GameKind.PreSequel)
            {
                if (target == Platform.PSVita)
                {
                    findings.Add(new DlcConversionFinding()
                    {
                        PackageDisplayName = "Borderlands: The Pre-Sequel",
                        Evidence = "this is a Pre-Sequel save",
                        Reason = "The Pre-Sequel never came out on " +
                                 "PlayStation Vita, so this save " +
                                 "cannot be played there.",
                    });
                }

                return findings;
            }

            if (Array.IndexOf(_AnemoneUnavailableOn, target) < 0)
            {
                return findings;
            }

            int missions = 0;
            if (saveGame.MissionPlaythroughs != null)
            {
                foreach (var playthrough in saveGame.MissionPlaythroughs)
                {
                    if (playthrough == null || playthrough.MissionData == null)
                    {
                        continue;
                    }

                    foreach (var mission in playthrough.MissionData)
                    {
                        if (mission != null &&
                            mission.DLCPackageId == AnemonePackageId)
                        {
                            missions++;
                        }
                    }
                }
            }

            int gear = 0;
            if (saveGame.WeaponData != null)
            {
                foreach (var weapon in saveGame.WeaponData)
                {
                    if (weapon != null && IsAnemoneBalance(weapon.Balance) == true)
                    {
                        gear++;
                    }
                }
            }

            if (saveGame.ItemData != null)
            {
                foreach (var item in saveGame.ItemData)
                {
                    if (item != null && IsAnemoneBalance(item.Balance) == true)
                    {
                        gear++;
                    }
                }
            }

            if (extraItemPackageIds != null)
            {
                foreach (var packageId in extraItemPackageIds)
                {
                    if (packageId == AnemonePackageId)
                    {
                        gear++;
                    }
                }
            }

            int customizations = CountContaining(
                saveGame.AppliedCustomizations, "Anemone");
            int stations = CountContaining(
                saveGame.VisitedTeleporters, "Anemone");

            if (missions == 0 && gear == 0 &&
                customizations == 0 && stations == 0)
            {
                return findings;
            }

            var evidenceParts = new List<string>();
            if (missions > 0)
            {
                evidenceParts.Add(missions + (missions == 1 ? " mission" : " missions"));
            }

            if (gear > 0)
            {
                evidenceParts.Add(gear + (gear == 1 ? " item" : " items"));
            }

            if (customizations > 0)
            {
                evidenceParts.Add(customizations +
                                  (customizations == 1 ? " customization" : " customizations"));
            }

            if (stations > 0)
            {
                evidenceParts.Add(stations +
                                  (stations == 1 ? " fast-travel station" : " fast-travel stations"));
            }

            findings.Add(new DlcConversionFinding()
            {
                PackageDisplayName = "Commander Lilith & the Fight for Sanctuary",
                Evidence = string.Join(", ", evidenceParts.ToArray()),
                Reason = PlatformNames.DisplayName(target) +
                         " never got that DLC, so the game there " +
                         "cannot load that content — it will refuse " +
                         "the save or strip those missions and items.",
            });

            return findings;
        }

        private static bool IsAnemoneBalance(string balance)
        {
            return string.IsNullOrEmpty(balance) == false &&
                   balance.StartsWith(
                       "GD_Anemone", StringComparison.OrdinalIgnoreCase) == true;
        }

        private static int CountContaining(List<string> values, string needle)
        {
            if (values == null)
            {
                return 0;
            }

            int count = 0;
            foreach (var value in values)
            {
                if (string.IsNullOrEmpty(value) == false &&
                    value.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
