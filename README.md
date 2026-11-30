# TJ Ritz's Borderlands 2 Save Editor

A fork of Rick Gibbed's Borderlands 2 save editor, with the quality-of-life features players have been asking for since 2017.

I got tired of setting every gun part one at a time. This fork fixes that, and a lot more.

> **This project is NOT dead — v1.0 is coming soon.** The new build is being worked on right now. Everything is being redesigned from the ground up to make it legitimately better: a modern UI, real part names instead of the game's cryptic codes, a live weapon stat card, and a lot more. The old builds were taken down while the redesign is underway. 1.0 drops soon.

## Download

Grab the latest exe from [Releases](https://github.com/TJRitz/Gibbed.Borderlands2/releases/latest). It's a single standalone exe — no install, just run it.

**Back up your saves first.** This is a beta. Copy your save folder before you edit anything.

## What's new in this fork

### Sync Parts (backpack)
- **Sync Parts button** — pick a source weapon and copy its parts to the other weapons in one click, instead of setting every part by hand.
- **Three-box picker** — kind (weapon / item), type (shotgun, pistol, smg, sniper, assault rifle, rocket launcher / shield, class mod, grenade mod, relic, customization, mission item, personal), part (all parts, grip, barrel, sight, stock, elemental, accessory #1, accessory #2, material, prefix, title, game stage). All lowercase, so it looks smooth.
- **"All parts" prompt** — when you pick "all parts", it asks: copy everything (the whole gun, body and all) or just the main parts (grip, barrel, sight, stock, elemental, accessories, material, prefix, title, game stage — the target stays the same gun underneath).
- Sync only touches slots matching the kind and type you picked. Tick a slot to make it the source; tick nothing and it uses the selected slot.

### Backpack
- **Checkboxes + multi-select** — tick items, then bulk Delete, Duplicate, Copy Code, or Add to Bank.
- **Single-key shortcuts** — C (copy code), D (duplicate), B (add to bank), Delete, on the ticked items.
- **Reload button** — reload the save without reopening it.
- **UniqueID batch-paste fix** — pasting several codes at once no longer gives them all the same ID.

### Updates
- Gibbed's About page is gone — replaced with our own Updates tab: what's new in this fork, plus how to get help and support the project.
- Made with love by TJ and Aurora.

## Coming next
- Bank Sync Parts (same three-box picker, for the bank)
- Sanity-checker switch (turn off the checker that turns modded parts to None)
- JSON import/export (back up your backpack and bank as JSON)
- Mission Tab (every mission with its proper name, add a mission you're missing)
- Skills Tab (skill trees laid out like in the game, with an Add All Skills button)
- Badass Rank editing (via profile.bin)
- Pre-Sequel port, then a better Borderlands 1 editor

## Testers and feedback
Join the Discord: https://discord.gg/nk88RvaUnB — report bugs, request features, and get the newest builds.

## Building from source
Open the solution in Visual Studio 2019 or later and build it. The GitHub Actions workflow `.github/workflows/build.yml` also builds it automatically on every push to master and publishes a release.

## Credits
- Original editor by **Rick Gibbed** — https://github.com/gibbed/Gibbed.Borderlands2
- This is a **modified fork** of Gibbed's editor, plainly marked as such. License: zlib (see LICENSE.md).
- The fork is **free**. Nobody is forced to pay. Donations are welcome, like Gibbed did.
