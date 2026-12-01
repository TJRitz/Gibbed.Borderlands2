# Changelog

One list of what changed in each version. This is the source of truth — the
in-app Updates page (`Tabs/AboutView.xaml`), the release notes in
`.github/workflows/build.yml`, and the README all copy from here. When a
change lands, add it under **Unreleased** first; when a version ships, move
those lines into that version's section.

## [Unreleased]

- The editor is becoming one editor for the whole series: it is now **TJ Ritz's Borderlands Save Editor** (the "2" is gone — it edits more than one game now). The download and exe carry the new name, and the auto-updater understands both the new and the old names, so existing installs keep updating. Your settings, logs and backups move to the new AppData folder (%APPDATA%\TJ Ritzs Borderlands Save Editor) automatically the first time — nothing is deleted.
- **Borderlands: The Pre-Sequel support (in progress).** The editor now opens, edits and saves Pre-Sequel saves. It detects the game from the save itself — open a save and the game switcher in the toolbar follows it, and the open dialog starts in that game's save folder. Working now: Character, General, Currency (Moonstone), Backpack and Bank with the new Lasers category and Oz Kits in place of relics, the New Weapon / New Item pickers with every Pre-Sequel balance, Sync Parts and Sync All (cap level 70, no OP), TJ's Perfect for the Pre-Sequel (same Perfect parts, and accessory #2 is always Piercing Rounds — 30% chance to ignore shields — lasers included), BLOZ( item codes (paste, copy and JSON import/export all speak the active game's code), Fast Travel, Black Market (with the laser ammo SDU and the 36-slot bank), and Game Patches for BorderlandsPreSequel.exe (weapon and item sanity checks; weapon patterns verified against OpenBLCMM's published TPS edits, the item check disabled at its call site with the same pattern Borderlands 2 uses — it only patches when the pattern matches your exe exactly once, and the read-only diagnostic reports the scan when it doesn't). Still to come for the Pre-Sequel: stat cards and the god-roll detector in Browse Gear (the card says so plainly for now), the Custom Items catalog, the full Pre-Sequel theme pack, and skill-tree and mission names (skills and missions still edit, they show their game codes for now).
- Pre-Sequel starter themes: Elpis, Helios, Concordia and Veins of Helios — the Pre-Sequel gets its own theme pack, built around its own places. Pick Pre-Sequel in Settings, then a theme. More are coming.
- Fixed: Black Market SDU counts above the purchasable max (modded saves, like the infinite-ammo counts) were clamped back down when the tab loaded, which would have undone them on save. Above-max counts are kept now; the cap only stops raising a normal count past the max.
- Game Patches (Settings): the editor can now disable Borderlands 2's sanity check itself — the same hex edit OpenBLCMM and the Hex Multitool make — so hybrid and modded gear from Custom Items survives loading without a separate tool. Weapons and items (shields, grenades, class mods, relics) are both covered: the item check is disabled at its call site, located by byte pattern, so item hybrids no longer need the Sanity Saver SDK mod once patched (an exe patched by the Hex Multitool's NOP form is recognized too). It finds Borderlands2.exe automatically (Steam or Epic) or by Browse, patches by byte pattern (never a guessed offset) and refuses builds it doesn't recognize, always writes a timestamped backup first (next to the game exe and in your AppData folder), verifies the patched exe byte-for-byte, and Restore puts the original back. It won't patch while the game is running. Hybrid notes say when your game already has the check off. Patch patterns researched from OpenBLCMM (github.com/BLCM/OpenBLCMM), the Borderlands Hex Multitool (github.com/c0dycode/Borderlands-Hex-Multitool — weapon patterns credited there to TechnoJackers; the item call-site pattern recovered from its shipped library) and the BLCM wiki hex-edit archive.
- Game Patches console card (Settings): turn on the in-game console for Borderlands 2 and The Pre-Sequel — the `set` command enabled (that's how text mods run), the auto-`say` prefix removed so commands stay commands, and your choice of console key written to WillowInput.ini (backed up first; Restore console puts the exe and the ini back). Same safety rules as the sanity patches: byte-pattern patching with exactly-one-match refusal, timestamped exe backups, byte-for-byte verification, no patching while the game runs. The standalone Assault on Dragon Keep game is never targeted — the `set` edit breaks it, so the editor refuses that exe. Console patterns credited to Shadowevil1996 via the Borderlands Hex Multitool (c0dycode); the patching implementation is the editor's own.
- Game Patches array-limit card (Settings): remove the game's 100-entry console array cap for Borderlands 2 and The Pre-Sequel, so big text mods load past the cap instead of being cut off (the truncation warning goes with it). Writes the modern byte forms OpenBLCMM documents; an exe patched with the Hex Multitool's older forms — whose warning still prints at exactly 100 entries — is recognized as "removed (old-style)" and upgraded on Remove. Same safety rules as the other Game Patches: byte-pattern patching with exactly-one-match refusal, timestamped exe backups, byte-for-byte verification, no patching while the game runs, and Restore array limit puts the cap back. The standalone Assault on Dragon Keep game is never targeted. Patterns from the Borderlands Hex Multitool (c0dycode — its pattern set credited there to TechnoJackers) with the modern byte forms from OpenBLCMM; the patching implementation is the editor's own.
- Game Patches currency caps + backpack/bank space (Settings): raise how much cash, eridium, Moonstone, Torgue tokens and Seraph crystals a character can hold (stock up to 999,999,999), and how many backpack and bank slots the game allows once the matching SDUs are bought (up to 9,999). The card shows the numbers currently in the exe; the constant table must match exactly once and every current value must look sane, or nothing is written. Restore writes back the exact numbers that were in the exe before the editor first changed them (a value record next to the backups remembers them), or the stock numbers when none were recorded. One honest exception: the pre-UHD Pre-Sequel build's currency table could not be verified — the Hex Multitool reads its caps at one pair of offsets and writes at another — so currency caps report "not covered for this build" there instead of guessing; the current UHD/2022 builds are covered. Same safety rules as the other Game Patches: timestamped exe backups, byte-for-byte verification, no patching while the game runs, and the standalone Assault on Dragon Keep game is never targeted. Patterns from the Borderlands Hex Multitool (c0dycode — its pattern set credited there to TechnoJackers); the patching implementation is the editor's own.
- Fixed: the editor could open with an empty black content area on every tab — the section dropdown, tab strip and tab control could talk each other into selecting nothing, so no tab ever showed. Section selection now runs through one guarded source that always keeps a tab selected.
- The theme name no longer repeats in the title bar: the caption shows the app name only, and the theme name stays as the big label at the top right of the toolbar.
- Corrected: Custom Items hybrid warnings now name the current ways to keep hybrids — disabling the game's sanity check (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod) — and the hybrid group is renamed to match.
- Custom Items: community modded gear gets its own category under New Weapon and New Item (and a Custom Items filter in the gear browser). The built-in catalog has 41 verified entries — cut content like the Wisp Jar and the Bloody Harvest Candies, max-roll class mods, and the classic hybrid set (unlimited-ammo Conference Call, 38.2 fire-rate Infinity, nuke pistols, 1M shield, +22 Fleet Banshee) — each with a note on what it does. Hybrids are labelled honestly: the game's sanity check deletes them on load unless it is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod), so keep them in the Bank. Built-in entries come out at your saved Sync All cap.
- Community catalog: the Custom Items list also loads items shared by the community from the public Borderlands2-Custom-Items repo (github.com/TJRitz/Borderlands2-Custom-Items), with author credit and screenshots, cached on your PC so it works offline too. Made a modded item of your own? "Submit your item" in the picker or browser opens the repo — post the code, a description, and a screenshot of it in game, and it can join the catalog for everyone.
- Modded gear in your save groups under Custom Items in the Backpack and Bank lists instead of Unknown, showing the raw balance/item name so you can see what you have. Pasted modded codes land there too.
- Browse Gear button in Backpack and Bank: a weapon/item browser window listing every gun and item by its real name, with DLC, type and search filters. Pick one and it builds whole; swap any legal part and the stat card updates live (damage, accuracy, fire rate, reload, magazine, crit, elemental, sustained DPS at your level and OP level). Shields and grenade mods get stat cards too.
- Class mods and relics get stat cards in the browser too: a class mod shows its skill boosts at your level (with the level where the next point lands), its stat bonuses and penalties, and flat bonuses like grenade capacity; a relic shows its grade (from its Theta part) and every bonus its Enable parts switch on. Class-mod stats scale with your OP level; relic bonuses stop at level 80 and the card says so.
- The god-roll detector now rates class mods and relics: class mods are scored on their stat bonuses and skill points against the best legal parts (specialization, stat and penalty parts), relics on their Theta grade and enabled effects. Apply Best Legal Build swaps in the best parts, max-grade Theta included.
- God-roll detector in the browser: rates the build God Roll / Great / Good / Holding You Back against the best legal parts for that gun's balance, names the weak-link part, and can apply the best legal build in one click. It also shows how many of TJ's Perfect parts the build already matches.
- Keyboard shortcuts finished: C / D / B / Delete now work in the Bank too, Ctrl+Delete deletes the selected slot, Ctrl+C copies the code in the Hybrid tab, menus and tooltips show the real shortcuts, and Ctrl+V no longer hijacks pasting text into name boxes (Settings has the full list).
- Backpack and Bank lists stay smooth with hundreds of weapons and items: the lists now only build the rows on screen instead of every row, with grouping, collapse, tick boxes and multi-select working exactly as before.
- More of the editor now follows your theme: the Sync All OP slider, toolbar checkboxes and toggles, the Raw tab's number boxes and filter box, validation highlights, dropdown and submenu scrollbars, lists and tab panels all match your theme instead of showing stock Windows styling.
- Fixed: Settings checkboxes (like the hide-sections list) could be toggled by clicking empty space far to the right of the box — the clickable area stretched across the whole card. Only the box and its label toggle now.

- Saving is brick-proof now: the editor checks the new save data against the game's own SHA1/CRC32 checks before it touches your file, writes it to a temporary file and checks that too, backs up your current save, and only then swaps the new one in — so a failed save can never overwrite a good one. This also fixes very large saves (over 256 KB, like Add All Weapons builds) writing a block table the game could reject even though the editor's own check passed. Profile saves get the same protection.
- Old Gibbed icons replaced with modern theme-tinted icons everywhere: right-click menus, warning triangles, the Raw tab and dropdown arrows all follow your theme now, and checked menu items (like the Sync All cap) show their tick.
- Location theme pack: 34 new themes, one per place from Southern Shelf to Helios Fallen, each coloured from the place and the enemies and vehicles you fight there. Pick Locations in Settings, then a place. Southern Shelf is the ice-white one; Sanctuary wears Crimson Raider green and red.
- Rarity theme pack: 10 new themes, one for every loot rarity from Common to Effervescent, each coloured from its rarity colour. Pick Rarities in Settings, then a rarity. Legendary is the orange beam colour; Effervescent mixes violet, teal and pink like its rainbow beam.
- Character theme pack: 16 new themes — Roland, Brick, Tiny Tina, Lilith, Mordecai, Handsome Jack, Angel, Mad Moxxi, Marcus, Scooter, Ellie, Claptrap, Mr. Torgue, Sir Hammerlock, Captain Scarlett and Professor Nakayama — each coloured from the character. Pick Characters in Settings, then a character.
- The window title bar follows your theme now: the caption and its minimize, maximize and close buttons recolour with every theme.
- Long location names shrink to fit the title box, so Wildlife Exploitation Preserve and friends stay readable.
- Sync All button in Backpack and Bank: one click brings every weapon and item in that tab up to your saved cap — pick Normal (level 30), TVHM (level 50) or UVHM plus an OP level on a slider (max 80 OP10). Right-click the button to change the cap; the first click asks once, then it remembers. It never syncs gear down.
- Fixed: the Sync All button did nothing when clicked before a cap was picked — the cap menu never opened, so nothing ever synced. The menu opens on the first click now, and picking a cap sticks for next time.
- Weapons now always land in their real category in the Backpack and Bank lists: every weapon in the game is recognized by its balance (all 358 of them), so gemstone guns like the Dragon Keep Torpedo show under Assault Rifles instead of Unknown.
- TJ's Presets is one menu now, grouped by weapon type, and it works on the guns you have selected or ticked (select-all applies each gun's own type). SMGs get Hyperion/Dahl grip and stock variants (HH, DH, HD) on top of Preset 1/2. This replaces the old "TJ's Presets" and "Add preset to current weapon" buttons.
- TJ's Picks page now lists every preset, including the SMG grip/stock variants (HH, DH, HD), with buttons for them and for Preset 1/2 across all weapon types at once.
- Settings, logs and backups survive updates: they now live in your AppData folder instead of next to the exe, so deleting the old folder to update no longer wipes them. Existing settings, logs and backups move over automatically the first time.
- Release downloads use clean hyphenated names (TJ-Ritzs-Borderlands-Save-Editor.exe and .zip) instead of the dotted names GitHub made out of the spaces. The auto-updater understands every name the editor has ever shipped under.

## [1.0] — Dec 1, 2026

- 31 looks: 5 preset themes, 12 Weeknd album themes, 6 Vault Hunters, 7 manufacturers, plus a Custom theme to pick your own colours. Pick a theme set first, then a theme.
- Theme name shown in the toolbar.
- Each Weeknd album theme uses its own album font for the title.
- Album title text is bigger and easier to read.
- Vault Hunter themes are in game order: Axton, Maya, Salvador, Zer0, then Gaige and Krieg.
- Manufacturer themes are in alphabetical order.
- The colour picker follows your theme now: dark popup, readable headings, modern buttons.
- Updates tab replacing About, with support info and donations.
- Auto updater: check for new versions and install them from the Updates section.
- Save As button next to Save, and every save you open gets a backup copy in a backups folder next to the exe.
- Black Market SDU tab.
- Profile tab and profile.bin picker.
- Golden Keys editor in the Profile tab.
- Badass Rank is one box now, and Badass Tokens has its own box.
- Section dropdown navigation (shows the current section on launch, readable on every theme).
- Section dropdown highlight is the hover colour on all 30 themes: the selected section stays readable instead of a solid accent bar.
- Sanity checker toggle on Backpack and Bank, with readable text on every theme.
- Mission tab and Skills tab.
- Fresh characters load all their skills automatically.
- JSON import/export.
- Bank Sync Parts and Backpack Sync Parts.
- Sync Parts: new "level" aspect for weapons and items.
- Hybrid item builder: build any weapon from any parts, no checker.
- Hybrid part dropdowns grouped by weapon family: Pistols, SMGs, Shotguns, Sniper Rifles, Assault Rifles, Launchers — no more one endless list.
- Hybrid dropdowns are select-only now: click anywhere to open one and pick — no typing.
- Hybrid dropdowns show real part names (Dahl Assault Rifle, Jakobs Sniper Rifle) instead of asset paths.
- Backpack and Bank dropdowns show real part names too, and the Type box shows the weapon's name and its DLC (Peak Opener Assault Rifle — Commander Lilith and the Fight for Sanctuary).
- New Weapon and New Item: pick a DLC set, then pick the weapon or item by its real name — the editor loads all its parts for you, prefix and title included.
- Open in Hybrid Editor button on Backpack and Bank: open the selected weapon in the Hybrid editor to mix its parts freely (weapons and items).
- Character tab cleaned up, level capped at 80 and Overpower at 10.
- Bank toolbar buttons are in the same order as Backpack now — the only difference is Add to Backpack instead of Add to Bank.
- New TJ icon.
- Modern 2026 look: rounded corners, hover feedback, dark mode.
- Toolbar buttons match the theme (New Weapon and New Item included).
- Every button in the editor matches the toolbar buttons, including the number-box spinners and the Raw tab.
- Backpack and Bank panels match the theme, no white boxes.
- Every number box in the app (grade, game stage, level, currency, keys and more) matches the theme on all 30 themes, no white boxes.
- Raw tab rework: readable rows, whole-block expand, collections shown as read-only labels.
- Picker blanking fix: part boxes no longer go blank.
- Loaded weapons and items show their parts in the dropdowns again (Backpack, Bank and Hybrid).
- Toolbar buttons are 40 tall now: bigger than the too-small 28, smaller than the stretched 52.
- Prefix and Title are plain text boxes now: they never had a dropdown list, so the empty arrow is gone.
- Save to New Slot button: writes the save to the next free slot and removes the old one, so Steam Cloud can't clobber it with the old copy.
- Normal Save still saves to the same slot, as before.
- New Weapon and New Item pickers are grouped and collapsible now: weapons by type then rarity, items by category (class mods per Vault Hunter, relics, shields, grenade mods, usable items, customizations).
- Backpack and Bank lists are grouped now: weapons sit in collapsible sections by type (pistols, SMGs, assault rifles, shotguns, sniper rifles, rocket launchers) and items by kind (shields, grenade mods, class mods, relics, customizations, mission items) — the editor knows what each thing is from its balance, so anything you add lands in the right section straight away, no trip in-game needed. The Weapons and Items totals stay at the top.
- Backpack and Bank lists scroll now: the mouse wheel and the themed scrollbar work on the left lists, so everything below the fold is reachable.
- The three sync-parts dropdowns are the same height as the Sync Parts button now.
- Manufacturer and Body are free to change now: pick any manufacturer or body for the weapon type, not just the ones from its balance.
- Manufacturer and Body now warn when they don't match the gun's balance: a warning icon next to the part says it isn't legal and the game may remove it when you load in. The disable sanity checker box turns the warnings off.
- Part dropdowns are grouped now: open a grip, barrel or sight and the parts sit in collapsible groups by maker, family or element, just like the pickers.
- The no-part choice always sits in its own None group at the top of a part dropdown.
- Add TJ's Presets button next to Sync Parts: pick a weapon type and a part up there, then apply TJ's Perfect parts to every gun of that type — Preset 1 or Preset 2, they only differ by accessory.
- TJ's Picks tab: TJ's recommendation page — his Perfect parts for every weapon type with Add to your guns buttons (Preset 1 or 2, both Backpack and Bank), his Kiss Land theme pick, and his settings pick.
- Select more than one item at a time in the Backpack and Bank: hold Ctrl to pick items one by one, or Shift to pick a whole range — Delete, Duplicate, Add to Bank/Backpack and Copy Code all work on everything selected.
- Add "Add preset to current weapon" button next to TJ's Presets: apply Preset 1 or 2 to the weapon you have selected, using that weapon's own type — no second gun of the same type needed.
- Fixed a crash when Sync Parts copied a whole gun onto one whose balance rejects its type (a Jakobs shotgun onto the Flakker): the editor now falls back instead of throwing, and Sync Parts copies the balance before the type.
- Sync Parts "main parts" no longer copies the name: answering No keeps the target's own prefix and title, so a Flakker stays a Flakker instead of becoming a Filled Coach Gun.
- New Weapon only lists packs that actually have a weapon in them: the Mechromancer pack, Poker Night, Loot Chest 2, Community Day 2013, the extra Headhunter pack and Peony are gone from that menu (they still show in New Item, where they do have things). Krieg's Buzzaxe is out of the weapon picker entirely — it's a skill weapon, not a usable gun.
- Fixed clicking a weapon twice (or going back to one) wiping its balance and every part to None: the editor's dropdowns no longer follow the list cursor, and a blank pushback from a rebinding dropdown is ignored instead of overwriting the gun. TJ's Picks "Apply theme" also sets the theme category first, so the Settings theme box no longer comes back blank.
- Sights, grips, stocks, elemental parts and both accessories are free to change now, like Manufacturer and Body already were: pick any part from the weapon family, and a warning icon says when the part isn't legal for this gun's balance. Barrel and Material stay tied to the balance.
- Part dropdowns no longer show the no-part choice twice: a balance whose own part list holds a real "None" part (like the Leather Longrider's sight) used to list it next to the None entry, so the dropdown read "None (2)".
- Add preset to current weapon actually fires now: its Preset 1 and Preset 2 buttons never ran at all, because the menu commands looked up the wrong control across the popup boundary.
- Add preset to current weapon now says what it did: how many parts changed and how many the gun's balance couldn't take, instead of always claiming the preset landed.
- Hybrid editor now builds items as well as weapons — any item, any parts, no checker; Open in Hybrid Editor works for items from Backpack and Bank.
- Hybrid part slots all offer the entire part pool now: every weapon slot (body, grip, barrel, sight, stock, elemental, both accessories, material) lists every weapon part, and every item slot (Alpha through Theta, plus material) lists every item part — still grouped so it stays navigable. Hybrid is the no-checker builder, so any part can go in any slot.
- Add All Weapons button on Backpack and Bank: pick a DLC set, then the weapon types and rarity — it builds every matching gun whole and drops it in, Normal or with TJ's Preset 1 or 2. It adds them all — no cap, the save holds more than the in-game hold limit — and always says what went in. The panel stays open while you pick, so opening the set or rarity dropdown no longer snaps it shut.
- Gemstone is its own rarity in Add All Weapons: the gemstone guns — Dragon Keep's Butt Stallion guns and the Fight for Sanctuary effervescent guns (Hornet, Infinity, HellFire, Toothpick, Swordsplosion and the rest) carry a nameless prefix, so they grade Legendary and Pearlescent in the data — the gemstone choice finds them by that prefix.
- Add All Items button on Backpack and Bank: pick a DLC set, then the item categories — it builds every matching item whole and drops it in. It adds them all — no cap, the save holds more than the in-game hold limit — and always says what went in. The panel stays open while you pick, so opening the set dropdown no longer snaps it shut. Items have no rarity filter: the data has no clean rarity signal for items, so Add All Items filters by category only.
- The toolbar now pairs each picker with its own bulk-add: New Weapon then Add All Weapons, New Item then Add All Items.
- Switching the sync-parts kind from weapon to item (or back) no longer leaves the type box blank: the first type shows at once — shield for item, shotgun for weapon.
- The toolbar divider lines on Backpack and Bank are gone — on dark themes they were nearly invisible and just read as wide empty gaps.
- Missions tab sections start closed.
- Expander headers open with a click anywhere on the row, not just the arrow.
- Error log file lives in a logs folder next to the exe.
- Error Log tab: read the error log right in the editor.
- Releases ship as a zip — extract it anywhere and run the exe.
- Settings: auto-maximise toggle, hide sections.
