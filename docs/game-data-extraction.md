# Game data extraction — every Borderlands game, one space

Terry's direction (Dec 18, 2026): pull apart all six main games
plus Tales and New Tales, every Borderlands game in one go on
the Dell, and replace the inherited Dumps data with data
extracted from his own installs. Raw game packages never enter
this repository; only extracted structural JSON ships.

## Dell inventory — Dec 18, 2026, 12:38 AM EST

Steam library is `C:\Program Files (x86)\Steam` only
(`libraryfolders.vdf` lists one library). No Borderlands game
process was running; Steam itself was running. No other lane's
window was touched.

| Drive | Size | Free |
|---|---|---|
| C: (NTFS) | 299,989,540,544 B (279.39 GiB) | 75,949,076,704 B (70.73 GiB) |
| G: (exFAT, "android") | 256,076,808,192 B (238.49 GiB) | 136,577,286,144 B (127.20 GiB) |
| D:, E: | not ready | — |

Installed and fully verified (`StateFlags 4`):

| Game | App | Build | Size on disk |
|---|---|---|---|
| Borderlands GOTY | 8980 | 356062 | 12,921,702,922 B |
| Borderlands GOTY Enhanced | 729040 | 9171464 | 20,011,064,108 B |
| Borderlands 2 | 49520 | 9218157 | 26,544,375,178 B |
| Borderlands: The Pre-Sequel | 261640 | 9212029 | 20,182,078,051 B |

Not installed on the Dell at this check:

| Game | App | Approx. install size |
|---|---|---|
| Tales from the Borderlands | 330830 | 7.91 GiB |
| New Tales from the Borderlands | 1454970 | 28.93 GiB |
| Borderlands 3 | 397540 | 149,780,746,442 B when last installed Dec 16 |
| Tiny Tina's Wonderlands | 1286680 | 52,360,689,605 B when last installed Dec 16 |
| Borderlands 4 | 1285190 | ~100 GB listed |

Borderlands 3 and Wonderlands were verified fully installed on
the Dell on Dec 16, 2026 and are no longer present, which
matches the Photos lane machine move freeing Dell space. They
must not be reinstalled over that lane's work without
coordination.

## Space blocker

The five missing games need roughly 318 GiB together. C: has
70.73 GiB free and the only other ready drive is the exFAT
android drive. Every game cannot sit installed on the Dell at
once today. The workable order is:

1. Extract from the four installed UE3 games now (BL1, BL1
   Enhanced, BL2, TPS) — small seek-free startup packages only,
   no game launch.
2. Tales + New Tales (~37 GiB together) fit C: if Terry wants
   them next, installed through Steam with the existing
   download cap, one at a time, extracted, then kept or
   removed on his word.
3. BL3, Wonderlands and BL4 each need a space decision first:
   free C: space, add a drive, or install-extract-remove one
   at a time. BL3 alone is about double the current free space.

## BL2 Dumps replacement state

- 24 startup packages pulled read-only from the Dell BL2
  install (build 9218157), 36 MB total, hashes recorded in the
  extraction workspace. `Startup.upk` SHA-256
  `d714e65f3ab4a21b685804dd8294662088d109868f9399392b37a017cd4d1124`,
  `WillowGame.upk` SHA-256
  `67b7d72892275b5e95a150f4ec581c8efbc84c8cda7da82338de07cd9fef4e6d`.
- `tools/dump_bl2_gameinfo.py census <package-dir>` parses all
  24 packages with TJ's own LZO (`tools/tj_lzo.py`, ported from
  TJ's SaveFormats) and the TJ UE3 parser (`tools/ue3.py`).
  Census: 910 WeaponPartDefinition, 873 WeaponBalanceDefinition,
  1,520 InventoryBalanceDefinition, 761 PackageAssetSublibrary,
  84 PackageAssetLibrary, 13 DownloadableAssetLibraryDefinition
  exports; every class the 19 GameInfo files need is present.
- Asset Library spike passed: PackageAssetSublibrary objects
  serialize LibraryType + AssetPaths directly,
  PackageAssetLibrary objects serialize SublibraryLinks in
  order, and Default__AssetLibraryManager serializes the six
  LibraryConfigs with exact bit widths (Weapon Types 7/6,
  Weapon Parts 6/11, Item Types 9/8, Item Parts 6/10,
  Manufacturers 4/7, Balance Defs 10/10). Ordering is
  serialized, not runtime-assembled, so the manager file can
  be regenerated exactly.
- Next: generate the 19 JSON files, reconcile counts (358
  weapon balances, 903 weapon parts, 36 weapon types, 1,421
  item balances, 635 item parts), prove asset-index
  round-trips, then delete the Dumps submodule. The submodule
  stays until that proof lands; vendoring inherited JSON under
  a new label would be relabeling, not replacement.

## Per-game extraction notes

- BL1 / BL1 Enhanced / BL2 / TPS: UE3 seek-free packages, same
  TJ parser route. TPS data already ships in TJ format; BL2 is
  the Dumps replacement above; BL1/BL1E item and part data is
  the same treatment.
- Tales: Telltale engine, no item/part system; extraction is
  save-format and episode data, not gear.
- BL3 / Wonderlands / New Tales / BL4: UE4/UE5 pak-based;
  item and part extraction needs a pak reader stream and the
  space decision above before installs.
