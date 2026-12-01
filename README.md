# TJ Ritz's Borderlands 2 Save Editor

[![Build](https://github.com/TJRitz/Gibbed.Borderlands2/actions/workflows/build.yml/badge.svg)](https://github.com/TJRitz/Gibbed.Borderlands2/actions)

A fork of Rick Gibbed's Borderlands 2 save editor, rebuilt from the ground up with the quality-of-life features players have been asking for since 2017.

I got tired of setting every gun part one at a time. This fork fixes that, and a lot more. Designed and tested by TJ Ritz, built with Aurora.

> **v1.0 is out now.** The first release is a zip here on the Releases page — download it, extract it anywhere, and run the exe inside.

## Download

Grab the latest release from [Releases](https://github.com/TJRitz/Gibbed.Borderlands2/releases/latest). It's a **zip file** — extract it anywhere and run `TJ Ritzs Borderlands 2 Save Editor.exe`. No install.

**Back up your saves first.** Copy your save folder before you edit anything.

**Windows Defender may flag the exe as a Trojan.** That's a false positive — the exe is unsigned, so Defender's heuristics guess wrong. Click **Allow** and it runs fine. Code signing is planned for a later release.

## What's new in this fork

### Build any gun in one click
- **New Weapon / New Item** — pick a DLC set, then pick the weapon or item by its real name. The editor loads all its parts for you, prefix and title included. No more setting parts one by one.
- **Real names everywhere** — part dropdowns show the actual in-game names (Dahl Assault Rifle, Jakobs Sniper Rifle) instead of the game's cryptic asset codes. The Type box shows the weapon's name and its DLC (Peak Opener Assault Rifle — Commander Lilith and the Fight for Sanctuary).
- **Add All Weapons / Add All Items** — pick a DLC set, then the weapon types and rarity (or the item categories), and it builds every matching gun or item whole, straight into your Backpack or Bank. No cap.
- **Grouped Backpack and Bank lists** — weapons sit in collapsible sections by type, items by kind, so the editor knows what everything is from its balance, and the lists scroll so you can reach it all.

### Sync Parts and TJ's Presets
- **Sync Parts** — pick a source weapon and copy its parts to the other weapons in one click. Three boxes: kind (weapon / item), type, and part (all parts, grip, barrel, sight, stock, elemental, accessories, material, prefix, title, game stage, level). Answering "all parts" asks whether to copy everything or just the main parts — main parts keeps the target's own name.
- **TJ's Presets** — one click applies TJ's Perfect parts to every gun of a type: pistols get a Maliwan sight and Jakobs grip, SMGs Maliwan sight, Dahl grip and Dahl stock, and so on. Preset 1 is all damage accessories, Preset 2 swaps in the alternates (binary pistols, flying SMGs, crit snipers, wild assault rifles).
- **Add preset to current weapon** — apply a preset to just the weapon you have selected, no second gun of the same type needed.
- **TJ's Picks tab** — TJ's recommendation page: his Perfect parts for every weapon type with buttons that apply them to Backpack and Bank, his Kiss Land theme pick, and his settings pick.

### Hybrid builder
- **Hybrid tab** — build any weapon from any parts, with no incorrect-part checker getting in the way. Pick a part from any weapon, see the live name preview, then add it to the Backpack or Bank, save, or copy its code.
- **Open in Hybrid Editor** — a button on Backpack and Bank that loads the selected weapon or item into the Hybrid editor to mix its parts freely.

### Save safety
- **Save to New Slot** — writes the save to the next free slot and removes the old one, so Steam Cloud can't clobber your edit with the old copy. (Steam Cloud decides from its own cached timestamps, not the file — saving to the same slot can lose your changes.)
- **Steam Cloud warning** — the editor warns you once per session after saving, so you know to pick LOCAL if Steam asks.
- **Running-game warning** — warns before saving while Borderlands 2 is still running, since the game can overwrite your edit when it quits.
- **Auto-backups** — every save you open gets a backup copy in a `backups` folder next to the exe. Saves are written and verified before the old file is replaced.
- **Save As** — save under a new name, even on a brand-new character.

### Themes and look
- **31 looks** — 5 preset themes, 12 The Weeknd album themes, 6 Vault Hunters, 7 manufacturers, plus a Custom theme to pick your own colours. Each Weeknd album theme uses its own album font for the title.
- **Modern 2026 UI** — rounded corners, hover feedback, themed dropdowns, scrollbars, tooltips, and context menus, and a dark mode that's actually designed.
- **Section navigation** — a dropdown (or tabs, your choice) to jump between sections, with a hide-sections option in Settings.

### Quality of life
- **Multi-select** — hold Ctrl to pick items one by one, or Shift to pick a whole range, in Backpack and Bank. Delete, Duplicate, Add to Bank/Backpack, and Copy Code all work on everything selected.
- **Balance warnings** — a warning icon next to a manufacturer or body that doesn't match the gun's balance, saying it isn't legal and the game may remove it when you load in. The disable sanity checker box turns the warnings off.
- **Profile tab** — edit Golden Keys, Badass Rank (one box now), and Badass Tokens from profile.bin.
- **Black Market SDU tab, Mission tab, Skills tab** — fresh characters load all their skills automatically.
- **Settings** — update checks, auto-backups, remember last folder, overwrite confirmation, UI size, custom title font, navigation style.
- **Updates tab** — replaces Gibbed's About page: what's new, an auto-updater, support info, and donations.
- **Error Log tab** — read the error log right in the editor.

## Coming next
- Weapon and item browser with a live stat card and god-roll detector — pick a gun and have it add all the parts correctly on its own.
- Sync All — one click brings all your gear up to the playthrough cap (never syncs gear down).
- Infinite ammo, unlock buttons for character and vehicle skins, and an add-a-skill picker.
- Custom presets in Settings, settings that survive updates, and reorderable toolbar buttons.
- Pre-Sequel port, then a better Borderlands 1 editor.

## Testers and feedback
Join the Discord: https://discord.gg/nk88RvaUnB — report bugs, request features, and get the newest builds.

## Building from source
Open `Borderlands 2.sln` in Visual Studio 2019 or later and build the SaveEdit Packaging configuration. The GitHub Actions workflow `.github/workflows/build.yml` also builds it automatically on every push to master and publishes a release on version tags.

## Credits
- Original editor by **Rick Gibbed** — https://github.com/gibbed/Gibbed.Borderlands2
- This is a **modified fork** of Gibbed's editor, plainly marked as such. License: zlib (see LICENSE.md).
- The Kiss Land title font was made by QMM / Alexander.
- The fork is **free**. Nobody is forced to pay. Donations are welcome: [PayPal](https://www.paypal.me/TerryRitzXO).
- Made with love by TJ and Aurora ❤️
