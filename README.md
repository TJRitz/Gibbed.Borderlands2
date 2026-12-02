# TJ Ritz's Borderlands Save Editor

[![Build](https://github.com/TJRitz/Gibbed.Borderlands2/actions/workflows/build.yml/badge.svg)](https://github.com/TJRitz/Gibbed.Borderlands2/actions)

A fork of Rick Gibbed's Borderlands 2 save editor — but not just a copy of it. This editor takes Rick's design and improves on it and expands on it: a modern UI, the quality-of-life features players have been asking for since 2017, and a plan bigger than Borderlands 2. The goal is one maintained editor for every game in the series.

Rick's editor hasn't been maintained in years. Back on November 9, 2021, I asked Rick for a sync-all-parts button — the one thing I always wished the editor had. I never got a response, so I built it myself, and then I kept going: doing exactly what should have been done this entire time. Rick's name and credit stay right where they belong, and this fork is under the same zlib license he released his work under. This is his foundation, carried forward.

Borderlands 2 and Borderlands: The Pre-Sequel are supported today. Borderlands 1, Borderlands 3, Tiny Tina's Wonderlands, Borderlands 4, and Borderlands 5 are on the roadmap.

I got tired of setting every gun part one at a time. This editor fixes that, and a lot more. Designed and tested by TJ Ritz, built with Aurora.

> **v1.0.1 is out now.** Download it from the Releases page — extract the zip anywhere and run the exe inside. **On v1.0? Download 1.0.1 by hand, once:** the v1.0 updater looks for the update file under its spaced name, but GitHub stores release files with dots, so v1.0 can't find it. From 1.0.1 on, the updater accepts every name form and updates work normally again. What's new: Pre-Sequel support, DLC Unlocks (skip a DLC, raids left ready to accept), Search Saves across all your characters, black-rarity highlighting, hybrid presets, the Ki11er Six tribute theme, and Pre-Sequel profile editing.
>
> **The Pre-Sequel is here.** This is now TJ Ritz's Borderlands Save Editor — one editor for the whole series. Borderlands: The Pre-Sequel is supported (open/edit/save, Backpack/Bank with Lasers and Oz Kits, Sync All, TJ's Perfect, BLOZ codes, Game Patches), alongside full Borderlands 2 support. Pre-Sequel stat cards, its Custom Items catalog and the full theme pack follow.

## Download

Grab the latest release from [Releases](https://github.com/TJRitz/Gibbed.Borderlands2/releases/latest). It's a **zip file** — extract it anywhere and run `TJ Ritzs Borderlands Save Editor.exe`. No install.

**Back up your saves first.** Copy your save folder before you edit anything.

**Windows Defender may flag the exe as a Trojan.** That's a false positive — the exe is unsigned, so Defender's heuristics guess wrong. Click **Allow** and it runs fine. Code signing is planned for a later release.

## What's new in this fork

### Build any gun in one click
- **New Weapon / New Item** — pick a DLC set, then pick the weapon or item by its real name. The editor loads all its parts for you, prefix and title included. No more setting parts one by one.
- **Real names everywhere** — part dropdowns show the actual in-game names (Dahl Assault Rifle, Jakobs Sniper Rifle) instead of the game's cryptic asset codes. The Type box shows the weapon's name and its DLC (Peak Opener Assault Rifle — Commander Lilith and the Fight for Sanctuary).
- **Add All Weapons / Add All Items** — pick a DLC set, then the weapon types and rarity (or the item categories), and it builds every matching gun or item whole, straight into your Backpack or Bank. No cap.
- **Browse Gear** — a weapon/item browser window listing every gun and item by its real name, with DLC, type and search filters. Pick one and it builds whole; swap any legal part and the stat card updates live (damage, accuracy, fire rate, reload, magazine, crit, elemental, sustained DPS at your level and OP level). The god-roll detector rates the build God Roll / Great / Good / Holding You Back against the best legal parts for that gun's balance, names the weak-link part, and can apply the best legal build in one click.
- **Grouped Backpack and Bank lists** — weapons sit in collapsible sections by type, items by kind, so the editor knows what everything is from its balance, and the lists scroll so you can reach it all. Every weapon in the game is recognized by its balance (all 358 of them), so gemstone guns land in their real category instead of Unknown, and the lists only build the rows on screen, so they stay smooth with hundreds of weapons.

### Custom Items and the community catalog

- **Custom Items** — community modded gear gets its own category under New Weapon and New Item (and a Custom Items filter in the gear browser). The built-in catalog has 41 verified entries: cut content like the Wisp Jar and the Bloody Harvest Candies, max-roll class mods, and the classic hybrid set (unlimited-ammo Conference Call, 38.2 fire-rate Infinity, nuke pistols, 1M shield, +22 Fleet Banshee). Hybrids are labelled honestly — the game's sanity check deletes them on load unless it is disabled (Settings → Game Patches in this editor, [OpenBLCMM](https://github.com/BLCM/OpenBLCMM) hex edit, or the [Sanity Saver](https://bl-sdk.github.io/mods/SanitySaver/) SDK mod), so keep them in the Bank.
- **Community catalog** — the Custom Items list also loads items shared by the community from the public [Borderlands2-Custom-Items](https://github.com/TJRitz/Borderlands2-Custom-Items) repo, with author credit and screenshots, cached on your PC so it works offline too. Made a modded item of your own? "Submit your item" in the picker or browser opens the repo — post the code, a description, and a screenshot of it in game, and it can join the catalog for everyone.
- Modded gear already in your save groups under **Custom Items** in the Backpack and Bank lists instead of Unknown, showing the raw balance/item name.

### Game Patches
- **Disable the sanity check from inside the editor** — Settings → Game Patches finds Borderlands2.exe (Steam or Epic, or Browse), patches it by byte pattern — never a guessed offset — and refuses builds it doesn't recognize. A timestamped backup of the exe is always written first (next to the game exe and in your AppData folder), the patched exe is verified byte-for-byte, and **Restore original** puts the backup back. It won't patch while the game is running. No separate hex tool needed. Weapons and items (shields, grenades, class mods, relics) are both covered — the item check is disabled at its call site, located by byte pattern — so item hybrids no longer need the [Sanity Saver](https://bl-sdk.github.io/mods/SanitySaver/) SDK mod once patched (an exe patched by the Hex Multitool's NOP form is recognized too). Patch patterns researched from [OpenBLCMM](https://github.com/BLCM/OpenBLCMM), the [Borderlands Hex Multitool](https://github.com/c0dycode/Borderlands-Hex-Multitool) (weapon patterns credited there to TechnoJackers; the item call-site pattern recovered from its shipped library) and the BLCM wiki hex-edit archive.
- **In-game console** — the same card turns on the console for Borderlands 2 and The Pre-Sequel: the `set` command enabled (that's how text mods run), the auto-`say` prefix removed so commands stay commands, and your choice of console key written to WillowInput.ini (backed up first; **Restore console** puts the exe and the ini back). Same byte-pattern safety as the sanity patches. The standalone Assault on Dragon Keep game is never patched — the `set` edit breaks it. Console patterns credited to Shadowevil1996 via the Hex Multitool.
- **Array limit** — the same card removes the game's 100-entry console array cap for both games, so big text mods load past the cap instead of being cut off (the truncation warning goes with it). It writes the modern form of the edit; an exe patched the old way by another tool — whose warning still prints at exactly 100 entries — is recognized and upgraded. **Restore array limit** puts the cap back. Patterns from the Hex Multitool (c0dycode — its pattern set credited there to TechnoJackers) with the modern byte forms from [OpenBLCMM](https://github.com/BLCM/OpenBLCMM).
- **Currency caps + backpack/bank space** — the same card raises how much cash, eridium, Moonstone and tokens a character can hold (up to 999,999,999) and how many backpack and bank slots the game allows once the matching SDUs are bought (up to 9,999). It shows the numbers currently in your exe, refuses unless the constant table matches exactly once with every current value sane, and **Restore** writes back the exact numbers that were there before the editor first changed them. The pre-UHD Pre-Sequel build's currency table couldn't be verified (the Hex Multitool reads and writes it at different offsets), so currency caps say "not covered for this build" there instead of guessing. Patterns from the [Hex Multitool](https://github.com/c0dycode/Borderlands-Hex-Multitool) (c0dycode — its pattern set credited there to TechnoJackers); the patching here is the editor's own.
- **Max level** — the same card raises the level cap past the stock 80 (Borderlands 2) / 70 (The Pre-Sequel): type a max up to 255 and characters keep leveling with enemies scaling along. Borderlands 2 warns you when the number you type would push max level + OP past 100 (OP10 adds +10), where loot and ammo stop spawning correctly and saves can break. **Restore max level** writes back the exact stock bytes from before the editor first raised the cap. The cap sites are verified against real game exes — the base-cap call must land on the game's own "return 50" function and the DLC-cap numbers must sum to the stock cap, or nothing is written. Patterns from the [Hex Multitool](https://github.com/c0dycode/Borderlands-Hex-Multitool) (c0dycode — its pattern set credited there to TechnoJackers, the level-key location to Shadowevil1996); the patching here is the editor's own.

### DLC Unlocks
- **DLC Unlocks tab** — one card per DLC: unlock its fast travel stations, complete or reset its missions in bulk in the playthrough you pick (Borderlands 2 also adds missing chain missions as complete), unlock OP10 from the Digistruct Peak card, and unlock all heads & skins in your profile. Completing a DLC unlocks its raid — the raid mission is left ready for you to accept in-game, and the status line names it. The status line reports exactly what changed, warnings never block an edit, and the tab is honest about its limits: heads & skins are unlock-all only (which profile bit belongs to which head/skin isn't known), mission completion is status-only, and the game still checks that you own the DLC — areas, items and characters from DLC you don't own won't load.

### Search Saves
- **Search Saves tab** — find any gun or item across all your saves at once. Point it at a folder (one-click buttons for your Borderlands 2 and Pre-Sequel save folders) or pick save files, and it lists every backpack, bank and equipped item with its name, type, level (OP included), rarity and parts, plus the character and save file it lives in — Borderlands 2 and Pre-Sequel saves mix in one scan, badged per result. Filter by text (name, type, character, file, even part names), game, location, rarity or level range; click a result for its parts and stat card read-only, and Copy Code hands you its BL2( / BLOZ( code to paste into another save. It only ever reads: your save files are never modified and the save you have open is untouched. Unreadable files are skipped with the reason shown, big folders load with progress and Cancel. PC saves only; item rarity isn't in the game data, so the rarity filter covers weapons; Pre-Sequel stat cards say "coming soon" for now.

### Sync Parts and TJ's Presets
- **Sync Parts** — pick a source weapon and copy its parts to the other weapons in one click. Three boxes: kind (weapon / item), type, and part (all parts, grip, barrel, sight, stock, elemental, accessories, material, prefix, title, game stage, level). Answering "all parts" asks whether to copy everything or just the main parts — main parts keeps the target's own name.
- **Sync All** — one click brings every weapon and item in the tab up to your saved cap: Normal (level 30), TVHM (level 50), or UVHM plus an OP level on a slider (max 80 OP10). Right-click the button to change the cap; it never syncs gear down.
- **TJ's Presets** — one menu, grouped by weapon type, applying TJ's Perfect parts to the guns you have selected or ticked: pistols get a Maliwan sight and Jakobs grip, SMGs Maliwan sight with Dahl/Hyperion grip and stock combos, and so on. Preset 1 is all damage accessories, Preset 2 swaps in the alternates (binary pistols, flying SMGs, crit snipers, wild assault rifles), and SMGs get HH / DH / HD grip-and-stock variants on top.
- **TJ's Picks tab** — TJ's recommendation page: every preset listed per weapon type (including the SMG variants) with buttons that apply them to Backpack and Bank, hybrid presets, his Kiss Land theme pick, and his settings pick.
- **Hybrid Presets** (on TJ's Picks, asked for by NAureliosV) — one-click part swaps for famous hybrid combos on specific guns: Bullets Go Fasterfied Sand Hawk, Jakobs-Grip Twister, Maliwan-Grip Torgue-Exhaust Norfleet, Jakobs-Grip Pimpernel, Rapid Infinity, Double Lady Fist, Vertical-Grip Interfacer, Vertical-Grip Conference Call, and on the Pre-Sequel the Dahl Torrent, Jakobs-Grip Vertical-Grip Flakker and Double 88 Fragnum. Select the gun in the Backpack tab, then Apply — only the preset's part(s) change, everything else stays untouched, and the wrong gun is refused with an explanation instead of being edited. Honest label on every card: **Unverified — needs in-game test**. These are candidate hybrid combos believed to survive the game's load check because every swapped part is in the gun's balance pool (verified against the game data), but none has been confirmed in-game yet — test on a spare copy first. Pool-legal parts pass the editor's sanity check, so these guns won't flag black-rarity here; the in-game load is the real test. (The out-of-pool hybrids the game deletes live in Custom Items, labelled Bank-only.)

### Hybrid builder
- **Hybrid tab** — build any weapon from any parts, with no incorrect-part checker getting in the way. Pick a part from any weapon, see the live name preview, then add it to the Backpack or Bank, save, or copy its code.
- **Open in Hybrid Editor** — a button on Backpack and Bank that loads the selected weapon or item into the Hybrid editor to mix its parts freely.

### Save safety
- **Save to New Slot** — writes the save to the next free slot and removes the old one, so Steam Cloud can't clobber your edit with the old copy. (Steam Cloud decides from its own cached timestamps, not the file — saving to the same slot can lose your changes.)
- **Steam Cloud warning** — the editor warns you once per session after saving, so you know to pick LOCAL if Steam asks.
- **Running-game warning** — warns before saving while Borderlands 2 is still running, since the game can overwrite your edit when it quits.
- **Auto-backups** — every save you open gets a backup copy in a `backups` folder in your AppData folder, so updates can't wipe your backups. Settings and logs live there too.
- **Brick-proof saving** — the editor checks the new save data against the game's own SHA1/CRC32 checks before it touches your file, writes it to a temporary file and checks that too, backs up your current save, and only then swaps the new one in — so a failed save can never overwrite a good one. Very large saves (over 256 KB) write a correct block table too.
- **Save As** — save under a new name, even on a brand-new character.

### Themes and look
- **92 looks** — 5 preset themes, 12 The Weeknd album themes, 6 Vault Hunters, 7 manufacturers, 34 location themes (one per place, coloured from the place and the enemies and vehicles you fight there), 10 rarity themes (one for every loot rarity), 16 character themes (Roland to Professor Nakayama), 1 community theme (Ki11er Six — a fan tribute included with his OK; a tribute theme, not an endorsement), plus a Custom theme to pick your own colours. Each Weeknd album theme uses its own album font for the title, each location, rarity and character theme uses a fitting system font, and the window title bar follows the theme too.
- **Modern 2026 UI** — rounded corners, hover feedback, themed dropdowns, scrollbars, tooltips, and context menus, and a dark mode that's actually designed. The old Gibbed bitmap icons are gone: menus, warning triangles and the Raw tab use modern icons that follow your theme, and sliders, toolbar checkboxes, number boxes and validation highlights match the theme instead of showing stock Windows styling.
- **Section navigation** — a dropdown (or tabs, your choice) to jump between sections, with a hide-sections option in Settings. Every section shows its page as soon as you pick it: with no save open, a save section shows a "no save open yet" card with an Open Save button over its page instead of an empty black pane, and opening a save fills the section in. Backpack and Bank swap in reliably too — if a section page ever fails to build, you get a clear error card instead of the previous page silently staying put.

### Quality of life
- **Multi-select** — hold Ctrl to pick items one by one, or Shift to pick a whole range, in Backpack and Bank. Delete, Duplicate, Add to Bank/Backpack, and Copy Code all work on everything selected.

### Keyboard shortcuts
- **Ctrl+N / Ctrl+O / Ctrl+S / Ctrl+Shift+S** — new save, open save, save, save as. These work everywhere.
- **C / D / B / Delete** (Backpack and Bank lists) — copy codes, duplicate, add to bank (add to backpack in the Bank), delete. They act on your multi-selection if you have one, otherwise your ticked slots, otherwise the selected slot — the same as the toolbar buttons. The list has to be focused first: click a row, then press the key.
- **Ctrl+C / Ctrl+D / Ctrl+B / Ctrl+Delete** (Backpack and Bank lists) — the same four actions, but only on the selected slot (or every slot in a multi-selection); ticked slots are ignored. This is what the right-click menu does, and the menu shows these keys.
- **Ctrl+V** (Backpack and Bank) — paste BL2 codes from the clipboard. In a text box (like the prefix and title boxes) Ctrl+V still pastes text normally.
- **Ctrl+C** (Hybrid) — copy the BL2 code for the weapon or item you are building. In a number box Ctrl+C still copies text normally.
- Shift plus a letter still jumps to items starting with that letter, and none of the plain keys fire while you are typing in a text box. The full list also lives in Settings.
- **Balance warnings** — a warning icon next to a manufacturer or body that doesn't match the gun's balance, saying it isn't legal and the game may remove it when you load in. The disable sanity checker box turns the warnings off.
- **Black-rarity highlighting** — gear that fails the sanity check (illegal parts for its balance, the hybrids the game deletes on load) stands out in the Backpack and Bank lists with a warning icon and bold italic warning-coloured text, so hybrids are visible at a glance without opening every slot. The verdict is the same balance check behind the warning icons, barrel and material included, and it clears live when you fix the part. Modded Custom Items gear isn't flagged. Settings → editor → "highlight black-rarity items" turns it off.
- **Profile tab** — edit Golden Keys, Badass Rank (one box now), and Badass Tokens from profile.bin, for Borderlands 2 and The Pre-Sequel alike (the tab names the game the open profile belongs to, and DLC Unlocks' heads & skins unlock-all works on both games' profiles).
- **Black Market SDU tab, Mission tab, Skills tab, DLC Unlocks tab** — fresh characters load all their skills automatically. The Skills tab knows every skill tree in both games (all six Borderlands 2 classes and all six Pre-Sequel Vault Hunters, with real tiers and maximum grades), and the Mission tab carries the full mission list for both games (103 Pre-Sequel missions including Claptastic Voyage, the Holodome and Shock Drop), so missing missions can be added and DLC Unlocks can complete whole Pre-Sequel DLC chains. The Vehicle tab covers the Pre-Sequel's Moon Buggy and StingRay alongside the Borderlands 2 vehicles.
- **Settings** — update checks, auto-backups, remember last folder, overwrite confirmation, UI size, custom title font, navigation style.
- **Updates tab** — replaces Gibbed's About page: what's new, an auto-updater, support info, and donations.
- **Error Log tab** — read the error log right in the editor.

## Coming next
- Infinite ammo, an unlock-all vehicle skins button, and an add-a-skill picker.
- Custom presets in Settings, and reorderable toolbar buttons.
- The rest of the series: Borderlands 1, Borderlands 3, Tiny Tina's Wonderlands, Borderlands 4, and Borderlands 5.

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
