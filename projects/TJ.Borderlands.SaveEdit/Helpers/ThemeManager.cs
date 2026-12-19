/* Copyright (c) 2026 TJ Ritz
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

// Added 2026-11-29 (TJRitz fork): applies the selected theme. The theme
// is a ResourceDictionary (Themes/*.xaml) merged into the application
// resources; every view reads its colours with DynamicResource, so
// swapping the dictionary re-skins the whole editor live. The saved theme
// is applied once at startup (AppBootstrapper, before the shell window is
// created) and again whenever the Settings tab picks a different theme.
// A theme dictionary is recognised by the TjBackground brush it defines,
// so at most one theme is ever merged at a time. A theme that fails to
// load just leaves the default WPF look — the editor never breaks over it.
//
// Custom theme (added 2026-11-29, reworked 2026-11-29): when the theme
// is "Custom" there is no file of its own — the DarkOrange preset file
// is loaded and its 15 Tj* brushes are re-coloured with the user's own
// colours (SettingsViewModel.CurrentCustomColors). The styles in the
// file reference those same brush instances, so re-colouring the
// brushes re-skins the whole editor. The Custom theme can never drift
// from the presets, because it IS the preset file with different
// colours; a brush with no custom colour keeps the DarkOrange value.

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace TJ.Borderlands.SaveEdit
{
    internal static class ThemeManager
    {
        // Re-entry guard: applying a theme can raise settings change
        // notifications that ask for the theme again. One apply at a
        // time, ever — a nested call is dropped instead of recursing
        // until the stack blows.
        private static bool _applying;

        private static string FileNameForTheme(string theme)
        {
            switch (theme)
            {
                case "Vault Yellow":
                    return "VaultYellow.xaml";
                case "Eridium Purple":
                    return "EridiumPurple.xaml";
                case "Crimson Raider":
                    return "CrimsonRaider.xaml";
                case "Light":
                    return "Light.xaml";
                // Added 2026-11-29: Weeknd album themes — one per album,
                // in album order (oldest first). Each is its own
                // dictionary in Themes/Weeknd/ with the same 15 Tj*
                // brushes as the presets, plus TjTitleFont /
                // TjTitleFontWeight / TjBackgroundImage.
                case "House of Balloons":
                    return "Weeknd/HouseOfBalloons.xaml";
                case "Thursday":
                    return "Weeknd/Thursday.xaml";
                case "Echoes of Silence":
                    return "Weeknd/EchoesOfSilence.xaml";
                case "Trilogy":
                    return "Weeknd/Trilogy.xaml";
                case "Kiss Land":
                    return "Weeknd/KissLand.xaml";
                case "Beauty Behind the Madness":
                    return "Weeknd/BeautyBehindTheMadness.xaml";
                case "Starboy":
                    return "Weeknd/Starboy.xaml";
                case "My Dear Melancholy,":
                    return "Weeknd/MyDearMelancholy.xaml";
                case "After Hours":
                    return "Weeknd/AfterHours.xaml";
                case "Dawn FM":
                    return "Weeknd/DawnFM.xaml";
                case "Dawn FM (Collector's)":
                    return "Weeknd/DawnFMCollectors.xaml";
                case "Hurry Up Tomorrow":
                    return "Weeknd/HurryUpTomorrow.xaml";
                // Added 2026-11-30: Vault Hunter themes — one per
                // playable character, in Themes/VaultHunters/.
                case "Maya":
                    return "VaultHunters/Maya.xaml";
                case "Zer0":
                    return "VaultHunters/Zer0.xaml";
                case "Salvador":
                    return "VaultHunters/Salvador.xaml";
                case "Axton":
                    return "VaultHunters/Axton.xaml";
                case "Gaige":
                    return "VaultHunters/Gaige.xaml";
                case "Krieg":
                    return "VaultHunters/Krieg.xaml";
                // Added 2026-11-30: Manufacturer themes — one per gun
                // maker, in Themes/Manufacturers/.
                case "Jakobs":
                    return "Manufacturers/Jakobs.xaml";
                case "Maliwan":
                    return "Manufacturers/Maliwan.xaml";
                case "Tediore":
                    return "Manufacturers/Tediore.xaml";
                case "Vladof":
                    return "Manufacturers/Vladof.xaml";
                case "Dahl":
                    return "Manufacturers/Dahl.xaml";
                case "Hyperion":
                    return "Manufacturers/Hyperion.xaml";
                case "Torgue":
                    return "Manufacturers/Torgue.xaml";
                // Added 2026-12-01: Community fan-tribute themes, in
                // Themes/Community/. Ki11er Six is included with the
                // creator's OK (Dec 1, 2026) — a tribute theme, not
                // an endorsement. Other creators' themes ship only
                // after they say yes.
                case "Ki11er Six":
                    return "Community/Ki11erSix.xaml";
                // Added 2026-12-01: Location themes — 34 places, in
                // game-progression order, in Themes/Locations/. Each
                // is coloured from the place and the enemies and
                // vehicles fought there (spec: location-themes-spec.md
                // in the project notes). Southern Shelf alone carries
                // the ice-white identity; The Fridge is enemy-led.
                case "Southern Shelf":
                    return "Locations/SouthernShelf.xaml";
                case "Three Horns Divide":
                    return "Locations/ThreeHornsDivide.xaml";
                case "Three Horns Valley":
                    return "Locations/ThreeHornsValley.xaml";
                case "Sanctuary":
                    return "Locations/Sanctuary.xaml";
                case "Frostburn Canyon":
                    return "Locations/FrostburnCanyon.xaml";
                case "The Fridge":
                    return "Locations/TheFridge.xaml";
                case "The Dust":
                    return "Locations/TheDust.xaml";
                case "Bloodshot Stronghold":
                    return "Locations/BloodshotStronghold.xaml";
                case "Tundra Express":
                    return "Locations/TundraExpress.xaml";
                case "The Highlands":
                    return "Locations/TheHighlands.xaml";
                case "Wildlife Exploitation Preserve":
                    return "Locations/WildlifeExploitationPreserve.xaml";
                case "Caustic Caverns":
                    return "Locations/CausticCaverns.xaml";
                case "Opportunity":
                    return "Locations/Opportunity.xaml";
                case "Lynchwood":
                    return "Locations/Lynchwood.xaml";
                case "Thousand Cuts":
                    return "Locations/ThousandCuts.xaml";
                case "Sawtooth Cauldron":
                    return "Locations/SawtoothCauldron.xaml";
                case "Arid Nexus Badlands":
                    return "Locations/AridNexusBadlands.xaml";
                case "Arid Nexus Boneyard":
                    return "Locations/AridNexusBoneyard.xaml";
                case "Eridium Blight":
                    return "Locations/EridiumBlight.xaml";
                case "Hero's Pass":
                    return "Locations/HerosPass.xaml";
                case "Vault of the Warrior":
                    return "Locations/VaultOfTheWarrior.xaml";
                case "Terramorphous Peak":
                    return "Locations/TerramorphousPeak.xaml";
                case "Fink's Slaughterhouse":
                    return "Locations/FinksSlaughterhouse.xaml";
                case "Southpaw Steam & Power":
                    return "Locations/SouthpawSteamAndPower.xaml";
                case "Control Core Angel":
                    return "Locations/ControlCoreAngel.xaml";
                case "Oasis":
                    return "Locations/Oasis.xaml";
                case "Wurmwater":
                    return "Locations/Wurmwater.xaml";
                case "Hayter's Folly":
                    return "Locations/HaytersFolly.xaml";
                case "Badass Crater":
                    return "Locations/BadassCrater.xaml";
                case "Hunter's Grotto":
                    return "Locations/HuntersGrotto.xaml";
                case "Flamerock Refuge":
                    return "Locations/FlamerockRefuge.xaml";
                case "Dragon Keep":
                    return "Locations/DragonKeep.xaml";
                case "Digistruct Peak":
                    return "Locations/DigistructPeak.xaml";
                case "Helios Fallen":
                    return "Locations/HeliosFallen.xaml";
                // Added 2026-12-01: Rarity themes — one per loot
                // rarity, in rarity order (Common first,
                // Effervescent last), in Themes/Rarities/. Each is
                // coloured from its rarity colour (spec:
                // rarity-character-themes-spec.md in the project
                // notes).
                case "Common":
                    return "Rarities/Common.xaml";
                case "Uncommon":
                    return "Rarities/Uncommon.xaml";
                case "Rare":
                    return "Rarities/Rare.xaml";
                case "Epic":
                    return "Rarities/Epic.xaml";
                case "Legendary":
                    return "Rarities/Legendary.xaml";
                case "E-Tech":
                    return "Rarities/E-Tech.xaml";
                case "Pearlescent":
                    return "Rarities/Pearlescent.xaml";
                case "Seraph":
                    return "Rarities/Seraph.xaml";
                case "Gemstone":
                    return "Rarities/Gemstone.xaml";
                case "Effervescent":
                    return "Rarities/Effervescent.xaml";
                // Added 2026-12-01: Character themes — 16 named
                // characters, in Themes/Characters/. Each is
                // coloured from the character's own look (spec:
                // rarity-character-themes-spec.md in the project
                // notes). Handsome Jack leads with blue so he does
                // not read as the Hyperion theme; Mr. Torgue leads
                // with logo blue for the same reason.
                case "Roland":
                    return "Characters/Roland.xaml";
                case "Brick":
                    return "Characters/Brick.xaml";
                case "Tiny Tina":
                    return "Characters/TinyTina.xaml";
                case "Lilith":
                    return "Characters/Lilith.xaml";
                case "Mordecai":
                    return "Characters/Mordecai.xaml";
                case "Handsome Jack":
                    return "Characters/HandsomeJack.xaml";
                case "Angel":
                    return "Characters/Angel.xaml";
                case "Mad Moxxi":
                    return "Characters/MadMoxxi.xaml";
                case "Marcus":
                    return "Characters/Marcus.xaml";
                case "Scooter":
                    return "Characters/Scooter.xaml";
                case "Ellie":
                    return "Characters/Ellie.xaml";
                case "Claptrap":
                    return "Characters/Claptrap.xaml";
                case "Mr. Torgue":
                    return "Characters/MrTorgue.xaml";
                case "Sir Hammerlock":
                    return "Characters/SirHammerlock.xaml";
                case "Captain Scarlett":
                    return "Characters/CaptainScarlett.xaml";
                case "Professor Nakayama":
                    return "Characters/ProfessorNakayama.xaml";
                // Added 2026-12-01 (Phase 1): Pre-Sequel starter
                // pack — Elpis, Helios, Concordia, Veins of Helios,
                // in Themes/PreSequel/. Per-game packs: each game
                // module names its theme-pack category, and future
                // games add their own folder + cases here.
                // Completed 2026-12-04: the full Pre-Sequel pack —
                // 39 themes (locations in game order, the six
                // hunters, Scav, Glitch, and the TPS cast), all in
                // Themes/PreSequel/ under the "Pre-Sequel" category.
                case "Elpis":
                    return "PreSequel/Elpis.xaml";
                case "Helios":
                    return "PreSequel/Helios.xaml";
                case "Concordia":
                    return "PreSequel/Concordia.xaml";
                case "Veins of Helios":
                    return "PreSequel/VeinsOfHelios.xaml";
                case "Serenity's Waste":
                    return "PreSequel/SerenitysWaste.xaml";
                case "Regolith Range":
                    return "PreSequel/RegolithRange.xaml";
                case "Triton Flats":
                    return "PreSequel/TritonFlats.xaml";
                case "Stanton's Liver":
                    return "PreSequel/StantonsLiver.xaml";
                case "Outlands Canyon":
                    return "PreSequel/OutlandsCanyon.xaml";
                case "Outlands Spur":
                    return "PreSequel/OutlandsSpur.xaml";
                case "Crisis Scar":
                    return "PreSequel/CrisisScar.xaml";
                case "Pity's Fall":
                    return "PreSequel/PitysFall.xaml";
                case "Vorago Solitude":
                    return "PreSequel/VoragoSolitude.xaml";
                case "Lunar Launching Station":
                    return "PreSequel/LunarLaunchingStation.xaml";
                case "Eye of Helios":
                    return "PreSequel/EyeOfHelios.xaml";
                case "Research & Development":
                    return "PreSequel/ResearchAndDevelopment.xaml";
                case "Hub of Heroism":
                    return "PreSequel/HubOfHeroism.xaml";
                case "Tycho's Ribs":
                    return "PreSequel/TychosRibs.xaml";
                case "Eleseer":
                    return "PreSequel/Eleseer.xaml";
                case "Jackpot":
                    return "PreSequel/Jackpot.xaml";
                case "Deck 13½":
                    return "PreSequel/Deck135.xaml";
                case "Motherlessboard":
                    return "PreSequel/Motherlessboard.xaml";
                case "The Nexus":
                    return "PreSequel/TheNexus.xaml";
                case "Holodome":
                    return "PreSequel/Holodome.xaml";
                case "Athena":
                    return "PreSequel/Athena.xaml";
                case "Wilhelm":
                    return "PreSequel/Wilhelm.xaml";
                case "Nisha":
                    return "PreSequel/Nisha.xaml";
                case "Fragtrap":
                    return "PreSequel/Fragtrap.xaml";
                case "Doppelganger":
                    return "PreSequel/Doppelganger.xaml";
                case "Aurelia":
                    return "PreSequel/Aurelia.xaml";
                case "Scav":
                    return "PreSequel/Scav.xaml";
                case "Glitch":
                    return "PreSequel/Glitch.xaml";
                case "Janey Springs":
                    return "PreSequel/JaneySprings.xaml";
                case "Nurse Nina":
                    return "PreSequel/NurseNina.xaml";
                case "Pickle":
                    return "PreSequel/Pickle.xaml";
                case "Zarpedon":
                    return "PreSequel/Zarpedon.xaml";
                case "Felicity":
                    return "PreSequel/Felicity.xaml";
                case "RedBelly":
                    return "PreSequel/RedBelly.xaml";
                case "Gladstone":
                    return "PreSequel/Gladstone.xaml";
                case "Borderlands Orange":
                default:
                    return "DarkOrange.xaml";
            }
        }

        public static void ApplyCurrentTheme()
        {
            ApplyTheme(SettingsViewModel.CurrentTheme);
        }

        public static void ApplyTheme(string theme)
        {
            if (_applying)
            {
                return;
            }
            _applying = true;
            try
            {
                var app = Application.Current;
                if (app == null)
                {
                    return;
                }

                var merged = app.Resources.MergedDictionaries;

                // Remove any previously applied theme dictionary first.
                for (int i = merged.Count - 1; i >= 0; i--)
                {
                    if (merged[i].Contains("TjBackground") == true)
                    {
                        merged.RemoveAt(i);
                    }
                }

                ResourceDictionary dictionary;
                if (theme == "Custom")
                {
                    dictionary = BuildCustomThemeDictionary(
                        SettingsViewModel.CurrentCustomColors);
                }
                else
                {
                    var uri = new Uri(
                        "pack://application:,,,/Themes/" + FileNameForTheme(theme),
                        UriKind.Absolute);
                    dictionary = new ResourceDictionary { Source = uri };
                }

                merged.Add(dictionary);
            }
            catch (Exception ex)
            {
                // A theme that fails to load leaves the default WPF look;
                // never break the editor over it. The failure is logged
                // (2026-12-01) instead of swallowed silently, so a broken
                // theme file shows up in the Error Log tab.
                ErrorLog.Log("Theme failed to load: " + theme, ex);
            }
            finally
            {
                _applying = false;
            }
        }

        // Builds the Custom theme dictionary. Loads the DarkOrange
        // preset file and re-colours its 15 Tj* brushes with the user's
        // own colours. The styles in the file reference those same
        // brush instances, so re-colouring the brushes re-skins the
        // whole editor — the Custom theme can never drift from the
        // presets. A brush with no custom colour keeps the DarkOrange
        // value, so the dictionary is always complete. (Re-colouring a
        // brush loaded from BAML is a standard WPF pattern: the brushes
        // are plain objects, not frozen.)
        private static ResourceDictionary BuildCustomThemeDictionary(
            IDictionary<string, Color> colors)
        {
            var uri = new Uri(
                "pack://application:,,,/Themes/DarkOrange.xaml",
                UriKind.Absolute);
            var dictionary = new ResourceDictionary { Source = uri };

            if (colors != null)
            {
                foreach (var key in SettingsViewModel.CustomThemeBrushKeys)
                {
                    Color color;
                    if (colors.TryGetValue(key, out color) == false)
                    {
                        continue;
                    }

                    var brush = dictionary[key] as SolidColorBrush;
                    if (brush != null)
                    {
                        brush.Color = color;
                    }
                }
            }

            // Added 2026-11-30 (TJRitz fork): the Custom theme's title
            // font is the user's own pick from the Settings tab. Other
            // themes keep their own TjTitleFont. An unknown name just
            // falls back to the default font at render time.
            string titleFont = SettingsViewModel.CurrentCustomTitleFont;
            if (string.IsNullOrEmpty(titleFont) == false)
            {
                dictionary["TjTitleFont"] = new FontFamily(titleFont);
            }

            return dictionary;
        }
    }
}
