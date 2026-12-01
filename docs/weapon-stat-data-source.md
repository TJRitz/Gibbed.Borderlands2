# Weapon Stat Data Source — Research for the Weapon/Item Browser + God-Roll Detector

**Purpose:** pick a usable **offline-bundled** stat data source for Borderlands 2 weapons (base
damage per balance, part stat modifiers, elemental damage/chance) for the future weapon/item
browser with live stat card and god-roll detector in TJ Ritz's Borderlands 2 Save Editor.

**Companion doc:** `docs/weapon-stat-math.md` — the verified math. This doc does not repeat it;
it answers only *"where do the numbers come from, can we ship them, and how do they join onto
our balances/parts?"*

**Verified math recap (from `weapon-stat-math.md`, not re-derived here):**

- Damage and Status Effect Damage scale as `β = 1.13 ^ effectiveLevel`; OP10 at level 80 counts
  as effective level 90 for damage. **Only** damage and elemental (status effect) damage scale
  with level — mag size, fire interval, reload, spread, etc. do not.
- Final stat per attribute:
  `Final = [(Base + PreAdd) × (1 + Positive Scale) ÷ (1 − Negative Scale)] + PostAdd`,
  with **Grade** bonuses converted first via `Bonus = Base + (PerGrade × Grades)` using the
  weapon-type definition's grade table.
- Status Effect Damage base is `8 × β` for every weapon type; elemental chance is
  `Status Chance Base × Status Chance Modifier` (× per-surface modifier in combat, not on card).

**Bottom line up front:** build our own small JSON stat file, keyed by the fork's existing asset
paths, derived primarily from **bl2.parts' source data** (already transcribed for generic parts
in `weapon-stat-math.md`), with gaps filled from a **one-time parse of raw game object dumps**
(OpenBLCMM datapack or a dump from our own game install) used at build time only. Ship only the
extracted numbers — never a raw dump, never scraped wiki/Lootlemon content. Details and the
licensing reasoning are in §5–§7.

---

## 1. What the fork already has — and the exact gap

Inspected read-only: `projects/Gearbox` (only `Gibbed.Gearbox.Common` bit/Huffman helpers and
`Gibbed.Gearbox.WPF` UI helpers — no game data at all) and the GameInfo/SaveEdit data loading
(`InfoManager` static loader → `Loaders/*` → `Resources/Dumps/*.json`, the Gibbed
`Borderlands2Dumps` submodule).

Every game object is keyed by its full Unreal asset path, stored as `ResourcePath`, e.g.
`GD_Weap_SniperRifles.Barrel.SR_Barrel_Vladof`,
`GD_Anemone_Weapons.AssaultRifle.PeakOpener.AR_PeakOpener`. Current dump contents:

| File | Entries | Fields present | Stat numbers? |
|---|---|---|---|
| `Weapon Balance.json` | 358 | `base` (inheritance chain), `weapon_type`, `manufacturers` (asset paths), `parts` (→ part-list) | **None** |
| `Weapon Balance Part Lists.json` | 358 | per-slot legal part asset paths + `mode` (Additive/Selective/Complete) | **None** |
| `Weapon Parts.json` | 903 | `type` (slot: Body 346, Barrel 208, Material 137, Elemental 49, Accessory1 46, Grip 44, Sight 39, Stock 18, …), `prefixes`, `titles` | **None** |
| `Weapon Types.json` | 36 | `type`, `name`, per-slot part-list refs, `titles`/`prefixes` | **None** |
| `Item Balance.json` / `Item Parts.json` | 1,421 / 635 | same pattern for shields/grenades/class mods/relics | **None** |

So the fork knows **which parts are legal on which balance** (exactly what a browser and a
god-roll detector need for enumeration) and how to name the result — but it cannot compute a
single card number. The missing data is precisely:

1. **Weapon-type definition base values** per manufacturer (base damage coefficient ×β, mag
   size, fire interval, reload, spread, status chance base, …) — 36 weapon types.
2. **Grade conversion tables** per definition (Base/PerGrade per attribute).
3. **Per-part attribute modifiers** for all 903 weapon parts (PreAdd/Scale/PostAdd/Grade,
   including conditional "On <manufacturer>:" and "On Zoom:" bonuses and two-pass pairs).
4. **Unique definition overrides** — unique weapons (Harold, Infinity, Fibber, …) carry their
   own barrel/body parts *and* in some cases their own definition rows; generic tables alone
   will misprice them.
5. The same three layers for **items** (635 parts: shield capacity/delay/rate + specials,
   grenade damage/radius/fuse, class-mod and relic scaling) if the browser covers items, which
   the planned feature does ("weapon/item browser").

Any candidate source must be judged on whether it supplies 1–5, and on how its keys join to our
asset paths.

**Mapping key fact:** our join key is the asset path. A source keyed by asset path joins 1:1
with zero ambiguity. A source keyed by display name ("Jakobs barrel", "Unkempt Harold") needs a
hand-built, hand-verified name→path table — doable (903 parts), but every row is a chance to
attach numbers to the wrong part, and DLC/TPS name collisions must be filtered deliberately.

---

## 2. Candidate sources

### 2.1 bl2.parts (apple1417) — curated part/definition tables

- **What it is:** community site (author apple1417) presenting per-weapon-type part guides plus
  "Full … Parts Reference" pages listing **every** part's bonuses, including unique barrels/
  bodies (e.g. pistol reference lists Infinity, Unkempt Harold, Fibber 1/2/3, Grog Nozzle…),
  definitions with grade conversions, shields, grenades, and launchers. Terry has confirmed
  this is exact data straight from the BL2 code, and `weapon-stat-math.md` is transcribed from
  it. Numbers on the reference pages are shown in raw form (grade counts and flat values,
  colour-coded by bonus type); the guide pages present the converted multipliers.
- **Format / acquisition:** **downloadable, no scraping needed.** The site source is the public
  GitHub repo `apple1417/bl2.parts` (Jekyll site; `_data/` holds the structured data,
  `_sdk_dumper/` holds the dumper used to extract it from the game). Clone the repo and parse
  `_data`; fall back to parsing the rendered `…/all_parts/` HTML only if a needed table exists
  solely as page content. Do **not** scrape the live site page-by-page when the repo gives the
  same data in structured form.
- **Coverage:** all six weapon types **including launchers** (the one type
  `weapon-stat-math.md` §§8–12 did not transcribe), shields, grenades; generic **and** unique
  parts/definitions; all DLC content present in the game data it was dumped from (Anemone/Fight
  for Sanctuary uniques such as Peak Opener-era gear appear; TPS-only rows are mixed in and
  must be filtered out — the guides label BL2 vs TPS variants). **Not covered: class mods and
  relics** (no guide exists on the site; `weapon-stat-math.md` §16/§18 covers their scaling
  formula only partially).
- **Mapping onto our data:** **by display name + slot + weapon type, not by asset path.** The
  site never prints `GD_Weap_Pistol.Barrel.…` paths. Joining requires a mapping table:
  (weapon type, slot, site part name) → `ResourcePath`, built once against our 903 parts and
  verified by checking that every mapped part actually appears in the relevant balances' part
  lists. Ambiguity is manageable but real: e.g. "Bandit" barrel exists once per weapon type
  (fine — type disambiguates), while unique names must match our barrel/body part names, and
  site names like "E-Tech (Homing)" vs our part naming need case-by-case confirmation.
  Definitions map by (weapon type, manufacturer) → our 36 `Weapon Types.json` entries, which
  is clean.
- **Licensing:** repo is **GPL-3.0**. The underlying numbers are Gearbox game facts extracted
  from the game (see §3 for the game-data question that applies to every candidate). GPL-3.0
  governs apple1417's site code and data compilation as published: if we copy `_data` files or
  a mechanically transformed version of them into our repo, the safe course is to keep that
  data file (and its generator script) under GPL-3.0 with attribution and a link to the repo,
  segregated from the zlib-licensed editor code. Re-deriving the same factual numbers into our
  own schema (as `weapon-stat-math.md` already does in prose/table form) is a much weaker
  copyright nexus — facts and short numeric values are not protectable expression in US law —
  but attribution to bl2.parts should be kept regardless, both ethically and to keep the
  provenance auditable. **Risk: low, provided we attribute and don't relicense their files as
  our own zlib data.**
- **Verdict:** **primary source.** It is the only candidate that is simultaneously complete for
  weapons/shields/grenades, human-verified against the game, downloadable in structured form,
  and already validated by Terry + `weapon-stat-math.md`.

### 2.2 Raw game object dumps (OpenBLCMM datapacks / BLCMM Object Explorer data / own-install dump)

- **What it is:** full Unreal property dumps of the game's definition objects —
  `WeaponPartDefinition` (with `WeaponAttributeEffects`: attribute, modifier type
  MT_PreAdd/MT_Scale/MT_PostAdd, base value), `WeaponTypeDefinition`,
  `WeaponBalanceDefinition`, `AttributeInitializationDefinition` (grade/init tables),
  `ShieldDefinition`, `GrenadeModDefinition`, `ClassModDefinition`, etc. This is the ground
  truth every other source ultimately derives from. Public routes:
  - **OpenBLCMM-Data datapacks** (`BLCM/OpenBLCMM-Data` releases): `blcmm_data_BL2-2023-04-20-01.jar`
    (329 MB) — downloadable jar containing the Object Explorer dump set for BL2 (TPS and AoDK
    packs separate). Format is OpenBLCMM's datapack layout; the payload is the same class of
    text property dumps.
  - **BLCMM/FilterTool-era bundled data**, e.g. the ft-explorer bundle (a copy already sits in
    this repo at `docs/game-data/ft-explorer/resources/BL2/dumps/*.dump.xz` — see the caution
    in §7 before touching it).
  - **Self-dump from our own install:** PythonSDK object dumping, or UModel/UE Explorer UPK
    export after Unreal Package Decompressor. Most defensible provenance (our own purchased
    copy), most work.
- **Coverage:** **complete** — every balance, part, definition, DLC package, class mods,
  relics, including fields bl2.parts omits (e.g. projectile definitions, firing modes, weights).
  Nothing is missing; the work is filtering, not hunting.
- **Mapping onto our data:** **perfect — keyed by the exact asset path.** Dump object headers
  are literally `WeaponPartDefinition GD_Weap_SMG.Barrel.SMG_Barrel_Tediore`, the same string
  as our `ResourcePath`. No name table, no ambiguity. This also makes raw dumps the ideal
  **verification oracle** for the bl2.parts name→path mapping: any mapped part's modifiers can
  be diffed against the dump.
- **Costs:** a real parser must be written (property-dump text → attribute effects), including
  the `ConsolidatedAttributeInitData` indirection (part lists reference init-data indices; the
  real numbers live in the consolidated table — documented on the BLCMods wiki page
  "Understanding Item and Weapon Parts Definitions"). Conditional bonuses (manufacturer/zoom/
  post-init) are encoded as separate effect lists and must be modelled, matching the
  "On X:"/"On Post-Init:" structure bl2.parts already flattens for us.
- **Licensing:** **the hard case.** The dump content is Gearbox/2K copyrighted game data. No
  datapack release carries a license granting redistribution of the game data itself; the
  ft-explorer bundle explicitly says redistribution of its bundled data "should be cleared
  with LightChaosman first" (its code is BSD-3-Clause; the data is not his to license).
  Shipping a raw dump (or the 329 MB datapack) inside our editor would be redistributing
  Gearbox's data wholesale — **do not do this.** Using a dump **at build time** to extract the
  small subset of numeric modifiers we need, then shipping only those numbers keyed by asset
  path, is the same posture Gibbed's dumps and bl2.parts already occupy (see §3): factual
  numbers, minimal expression, non-commercial fan tool. Risk is not zero, but it is the
  community-standard posture and far below shipping raw dumps.
- **Verdict:** **gap-filler and verification oracle, build-time only.** Specifically: class-mod
  and relic stat constants (absent from bl2.parts), any unique-definition rows bl2.parts
  flattens ambiguously, and automated cross-checks of the name→path mapping.

### 2.3 Gibbed's Borderlands2Dumps + Gibbed.Borderlands2.Datamining (already in the fork)

- **What it is:** the JSON dumps the fork already loads (structure only, §1), generated by
  Gibbed's datamining tools (`DumpBalance`, `DumpParts`, …) that read a running game instance.
- **Coverage for stats:** **none.** `DumpParts` extracts part identity/slot/name data, not
  `WeaponAttributeEffects`. The tools could in principle be extended to dump attribute effects,
  but that is new reverse-engineering work duplicating §2.2's existing dumps.
- **Licensing:** code is **zlib** (same as the fork); the dumps repo ships game-derived JSON
  under the same practical posture as §3. Already bundled and shipping in this editor today.
- **Verdict:** **keep as the structural skeleton** (balances, part lists, names — it is already
  the join target). Not a stat source; do not extend the datamining tools when §2.2 dumps
  already contain the answer.

### 2.4 Borderlands Wiki (Fandom) — variant charts and weapon pages

- **What it is:** per-weapon articles with "Variant Chart" subpages listing **final card stats**
  (damage/accuracy/fire rate/reload/mag/elemental) for specific part combinations at specific
  levels, plus qualitative part-effect summaries. MediaWiki API allows structured retrieval
  (no HTML scraping needed).
- **Coverage:** strong for uniques/legendaries, patchy for generic parts; final stats only —
  reverse-engineering per-part modifiers from variant rows is underdetermined (many part
  combinations map to the same displayed row, rounding hides exact values).
- **Licensing:** **CC-BY-SA** ("Community content is available under CC-BY-SA unless otherwise
  noted"). Bundling wiki-derived data would oblige us to license that data CC-BY-SA with
  attribution and share-alike — doable for a segregated data file, but it would permanently
  encumber the dataset and conflicts with keeping the whole repo under zlib. Screenshots/card
  images on the wiki are Gearbox assets, not CC material, and must not be bundled at all.
- **Verdict:** **validation cross-check only** (spot-check computed cards against variant-chart
  rows at matched level/parts). Do not bundle wiki data; the share-alike cost buys nothing
  bl2.parts doesn't already give us cleanly.

### 2.5 Lootlemon

- **What it is:** polished per-item guides for legendary/unique gear: one representative stat
  card per item (e.g. a "Dva Infinity" at a fixed level), parts notes, drop sources/rates,
  splash/effect write-ups. Covers uniques only — no generic part-modifier tables.
- **Format / acquisition:** **no API, no dataset download.** Any reuse means scraping HTML.
- **Licensing:** proprietary site; its Terms of Service (last modified 2020-07-23; governed by
  Bavarian/German law) grant no reuse license for the database. Germany/EU recognises a
  **sui generis database right** — systematic extraction of a substantial part of their compiled
  database is exactly what that right covers, even though individual game facts are free.
  Scraping-and-bundling is the highest-risk option on this list relative to its value.
- **Verdict:** **do not scrape, do not bundle.** Human spot-checks of a computed unique card
  against a Lootlemon page during development are ordinary reference use; nothing from
  Lootlemon should ship.

### 2.6 Community spreadsheets, calculators, and code libraries

- **Loot Turtle's part tables** (preserved in the Gearbox-forum "Vault Hunting 101" post,
  mirrored at blstats.com): qualitative direction-of-effect per part (green/red), prefix/title
  lists. Pre-dates later DLC/OP scaling; no exact modifiers. Useful history, not a data source.
- **DPS calculators / spreadsheets** (e.g. the old SourceForge "Borderlands 2 DPS Calculator",
  public domain; various Google Sheets): take final card stats as *input* — they contain no
  part data to extract.
- **`nicklozon/borderlands-2-lib`:** damage/DPS calculation library; models player/skills
  around user-supplied weapon stats rather than shipping a part database.
- **`KillianM00/bl2-save-editor`:** claims per-part stat modifiers resolved from "Gibbed JSON
  exports" — but Gibbed's JSON contains no modifiers (§1), so its estimator's numbers are
  necessarily hand-entered approximations from elsewhere, of unknown provenance and accuracy.
  Its README restricts use to "personal and educational" purposes. Not authoritative; do not
  copy its tables.
- **Verdict:** none is a viable primary source. At most, sanity references. This category is
  listed so nobody re-proposes it later: **the exact-modifier data exists only in §2.1 and
  §2.2; everything else is downstream, qualitative, or final-stat-only.**

---

## 3. The game-data licensing question (applies to every candidate)

Plainly: **Borderlands 2's numbers are Gearbox/2K's game data.** No candidate above comes with
a license from Gearbox to redistribute that data, because none exists. What mitigates the risk
in practice, and what we should rely on — in order of strength:

1. **Facts vs expression.** Individual numeric facts (a barrel adds +6 grades of Weapon Damage;
   base damage coefficient 11.2) are not copyrightable expression under US law (*Feist*); a
   small, re-schema'd table of numbers keyed by asset path carries minimal protectable
   expression. This is the same basis on which Gibbed's dumps, bl2.parts, the wiki, and
   Lootlemon all operate. (EU database right is the counterweight — it protects substantial
   *investment in a compilation*, which is why we must not lift Lootlemon's or the wiki's
   compilation wholesale; our own extraction from game data/bl2.parts does not copy their
   investment.)
2. **Publisher posture.** Take-Two's June 2025 public statement: it "generally does not seek to
   take action against mods that are single-player only, non-commercial, and respect the
   intellectual property rights of its labels and third parties." A free, non-commercial save
   editor that ships numbers (not game assets, not code, not art) sits squarely in that
   tolerated zone — as Gibbed's editor has for 14 years. This is tolerance, not a license; it
   can change, and commercial use would exit the zone immediately.
3. **Minimisation.** Ship the smallest derived dataset that powers the feature: numeric
   modifiers + base values keyed by asset path. No raw dumps, no meshes/textures/card art, no
   flavour/red text beyond what the editor already displays from its own name data, no drop
   tables. Every excluded category is risk we simply don't carry.
4. **Attribution and provenance.** Credit bl2.parts (apple1417) and Gibbed in the data file
   header and release notes; keep the generator script in-repo so anyone can see exactly how
   the numbers were derived. If Gearbox or a data author ever objects, a segregated data file
   can be pulled without touching editor code.

What would **raise** risk and must be avoided: bundling raw UPK/dump content; bundling wiki
CC-BY-SA data without honouring share-alike; scraping Lootlemon; shipping Gearbox art/screenshots;
charging money for the editor or the data.

---

## 4. Comparison table

| Source | Base values + grade tables | Part modifiers (generic) | Unique parts/definitions | Class mods / relics | Join key | Acquisition | License to ship derived numbers |
|---|---|---|---|---|---|---|---|
| **bl2.parts** (§2.1) | ✅ all types incl. launchers | ✅ exact | ✅ | ❌ | Display name → needs mapping table | `git clone` repo `_data` | GPL-3.0 repo → attribute; keep derived file GPL-3.0 or re-derive facts into own schema |
| **Raw dumps** (§2.2) | ✅ | ✅ exact, incl. conditionals | ✅ | ✅ | **Asset path (exact)** | Download datapack / self-dump; parse at build time | No grant for raw data — ship extracted numbers only, never the dump |
| Gibbed dumps (§2.3) | ❌ | ❌ | ❌ (structure only) | ❌ | Asset path | Already in repo | zlib code; structure already shipping |
| Fandom wiki (§2.4) | ❌ (final stats) | ⚠️ qualitative | ⚠️ variant rows | ⚠️ | Display name | MediaWiki API | CC-BY-SA share-alike — validation only |
| Lootlemon (§2.5) | ❌ | ❌ | ⚠️ one card per unique | ⚠️ uniques only | Display name | Scraping only | None; EU database right — do not bundle |
| Sheets/calcs/libs (§2.6) | ❌ | ❌/qualitative | ❌ | ❌ | Display name | Manual | Mixed/unknown — reference only |

---

## 5. Recommendation — the offline data pipeline

**Ship one new file, generated offline, loaded exactly like the existing dumps:**

```
projects/Gibbed.Borderlands2.GameInfo/Resources/WeaponStats.json   (name illustrative)
```

keyed by asset path, with three sections mirroring the game's own structure (and
`weapon-stat-math.md` §§5–7):

```jsonc
{
  "definitions": {            // key: Weapon Types.json ResourcePath
    "GD_Weap_Pistol.A_Weapons.WeaponType_Jakobs_Pistol": {
      "base": { "WeaponDamage": 17.6, "StatusEffectDamage": 8.0, "MagSize": 6, … },
      "grades": { "WeaponDamage": [0, 0.03], … },   // [Base, PerGrade]
      "bonuses": [ … ]        // definition-level effects (e.g. Jakobs +0.5 Crit Damage)
    }, … 36 entries
  },
  "parts": {                  // key: Weapon Parts.json ResourcePath
    "GD_Weap_Pistol.Barrel.Pistol_Barrel_Jakobs": {
      "effects": [
        { "attr": "WeaponDamage", "type": "Grade", "value": 6 },
        { "attr": "WeaponDamage", "type": "Scale", "value": 1.15, "when": "Manufacturer:Jakobs" },
        …
      ]
    }, … 903 entries (empty effects list where a part truly has none)
  },
  "items": { … }              // same shape for shields/grenades/class mods/relics, phase 2
}
```

**Generation pipeline (build-time only; the editor itself stays fully offline):**

1. **Primary extraction — bl2.parts repo.** Clone `apple1417/bl2.parts`, parse `_data` (and the
   `all_parts` pages only where `_data` lacks a table). Emit definitions + part effects in
   site-name space. `weapon-stat-math.md` §§5–14 already transcribes the generic tables and
   the calculation rules (two-pass pairs, conditionals, grade conversion) — the generator
   encodes those rules once, in code, with the doc as its spec.
2. **Name→path mapping.** Hand-build `(weapon type, slot, site name) → ResourcePath` against
   our 903 parts. Machine-verify every row: the target path must exist in `Weapon Parts.json`
   with the matching slot `type`, and must appear in at least one balance part list of that
   weapon type. Unmapped site rows and unmapped fork parts are both reported — neither may
   silently default to "no effects" (a missing row and a genuinely effect-less part, e.g.
   Tediore pistol barrel, must stay distinguishable: explicit `"effects": []` vs absent key =
   build failure).
3. **Gap-fill + oracle — raw dump parse.** Parse `WeaponPartDefinition` /
   `WeaponTypeDefinition` / `AttributeInitializationDefinition` (and item equivalents) from an
   OpenBLCMM BL2 datapack or a fresh own-install dump. Use it to (a) supply class-mod/relic
   constants bl2.parts lacks, (b) resolve any bl2.parts row whose flattening is ambiguous
   (post-init pairs, Fibber-style two-stage effects), and (c) **diff every mapped part's
   effects against the dump** — mismatches block the data release until explained. The dump
   itself never enters the repo or the shipped build.
4. **Validation.** Recompute known cards and compare: the worked examples in
   `weapon-stat-math.md` §1.4 (Dahl/Jakobs pistol at L1/50/80/OP10), Fandom variant-chart rows
   at matched parts/level, and in-game screenshots for a sample of uniques (Harold, Infinity,
   Bee, Fastball). Display rounding rules (flagged unestablished in `weapon-stat-math.md` §16)
   get pinned down here, against screenshots, once.
5. **Licensing hygiene.** Data file header credits bl2.parts/apple1417 and Gibbed, states the
   derivation, and carries GPL-3.0 for the bl2.parts-derived content (or, if the numbers are
   re-derived from the raw dump with bl2.parts used only as a cross-check, documents that
   provenance instead — decide once, in the generator, and write it down). Editor code remains
   zlib; the data file is segregated so its license never touches code licensing.

**Why this shape:** bl2.parts gives human-verified, already-flattened semantics (the raw dump's
`ConsolidatedAttributeInitData` indirection and conditional encoding are exactly where a fresh
parser would introduce silent errors); the raw dump gives exact asset-path keys and complete
coverage to catch mapping mistakes. Either alone is weaker: bl2.parts alone risks name-mapping
errors and lacks class mods/relics; raw dumps alone mean re-deriving semantics apple1417
already worked out and Terry already validated.

---

## 6. Notes for the browser + god-roll detector design

- **Enumeration needs no new data.** Legal part combinations per balance already exist in
  `Weapon Balance Part Lists.json` (+ inheritance via `WeaponBalanceDefinition.Create`). The
  browser lists balances → legal parts per slot; the stat file prices each combination.
- **"God roll" must be computed, not copied.** Community god-roll lists (Lootlemon/wiki/Reddit)
  are subjective, build-dependent, and carry the licensing problems of §2.4–2.5. The detector
  should instead rank, per balance, the legal part combinations by computed card stats
  (damage, DPS incl. fire interval/mag/reload, crit, elemental DPS) and flag the Pareto-best /
  per-slot-best parts — with the ranking criterion visible and selectable (max damage vs max
  sustained DPS vs max crit), because e.g. a Jakobs grip beats a matching grip on damage while
  losing on reload. TJ's existing "Perfect" presets are the natural default criterion.
- **Elemental handling:** card elemental damage = `8 × β` base through the same attribute
  pipeline (Maliwan definition/barrel/grip modifiers, element part's ÷1.2 Weapon Damage —
  shotguns exempt, per `weapon-stat-math.md` §10.6); chance = Status Chance Base (per weapon
  type: pistols 0.6, rifles 0.3, shotguns 0.4, SMGs 0.5, snipers 1.5) × Status Chance
  Modifier. Per-element combat multipliers (slag ×3 in UVHM, flesh/armour/shield modifiers)
  affect DPS ranking, not the card — if the detector ranks by DPS, those multipliers belong in
  the ranking code as documented constants, sourced from the wiki/math doc, not in the part
  data file.
- **Level handling:** browser stat card takes level + OP level; damage/elemental damage use
  `β = 1.13^(level+OP)`, everything else is level-invariant. Manufacturer grade index on the
  save does not enter card math.
- **Items phase:** shields/grenades follow the same pipeline (bl2.parts covers both, incl.
  unique definition rows); class mods/relics come from the raw-dump parse (§5 step 3) since
  bl2.parts has no guide for them. Their level-scaling formulas are partially established in
  `weapon-stat-math.md` §18; per-attribute constants still need dump rows before item cards
  can claim exactness — ship weapon cards first, item cards when validated.

---

## 7. Cautions and open items

- **`docs/game-data/ft-explorer/` in this repo:** a FilterTool/BLCMM Explorer bundle (code
  BSD-3-Clause, © CJ Kucera) containing BL2/TPS/AoDK dump files under `resources/*/dumps/`.
  Its README states redistribution of the bundled data should be cleared with LightChaosman
  first. This research **did not process those dump files** (the bundle tripped an
  execution-risk check during inspection, and its provenance/licensing for redistribution is
  unclear in any case). Recommendation: treat that folder as reference-only, do not ship or
  copy from it, and obtain the §5-step-3 dump fresh from the OpenBLCMM-Data releases (or a
  self-dump) with provenance recorded. Whether `docs/game-data/` should remain in the repo at
  all is a separate cleanup decision for Terry.
- **TPS contamination:** bl2.parts mixes BL2 and TPS rows (labelled). The generator must
  filter to BL2 explicitly; several definitions differ (e.g. Jakobs crit bonuses). The fork is
  BL2-only; TPS data has its own docs (`tps-weapon-stat-math.md`) and must not leak in.
- **Anemone (Fight for Sanctuary) coverage:** confirm during mapping that every
  `GD_Anemone_*` part in our 903 has a bl2.parts row; any miss goes to the raw-dump gap-fill,
  not to a guessed default. (bl2.parts does list Anemone uniques, e.g. Pyrophobia (Anemone)
  barrel, so coverage looks good — but "looks" is not verification; the §5-step-2 report is.)
- **Rounding:** card display rounding per field is still unestablished
  (`weapon-stat-math.md` §16.3). Pin it during validation (§5 step 4); a stat card that is
  internally exact but rounds differently from the game will read as "wrong" to users.
- **No live scraping anywhere in the pipeline.** Repo clone + datapack download are one-time,
  version-pinned inputs. Pin the bl2.parts commit and datapack version in the generator so
  the shipped numbers are reproducible.

---

## Sources

- Fork inspection (read-only): `projects/Gibbed.Borderlands2.GameInfo/Resources/Dumps/*.json`,
  `InfoManager.cs`, `WeaponPartDefinition.cs`, `WeaponBalanceDefinition.cs`,
  `WeaponTypeDefinition.cs`, `projects/Gearbox/*`, `LICENSE.txt` (zlib).
- `docs/weapon-stat-math.md` (verified math; bl2.parts transcription; §16 gaps).
- bl2.parts: https://bl2.parts/ · full references e.g. https://bl2.parts/pistols/all_parts/ ,
  https://bl2.parts/launchers/all_parts/ · source repo https://github.com/apple1417/bl2.parts
  (GPL-3.0).
- OpenBLCMM-Data datapacks: https://github.com/BLCM/OpenBLCMM-Data/releases/ ·
  OpenBLCMM: https://github.com/BLCM/OpenBLCMM/releases/
- BLCMods wiki: https://github.com/BLCM/BLCMods/wiki/Home ·
  "Understanding Item and Weapon Parts Definitions" (ConsolidatedAttributeInitData).
- Gibbed datamining tools: https://github.com/gibbed/gibbed.borderlands2.datamining (zlib) ·
  editor: https://github.com/gibbed/Gibbed.Borderlands2 (zlib).
- Borderlands Wiki (Fandom): CC-BY-SA community content (footer licensing on article pages).
- Lootlemon: https://www.lootlemon.com/ · Terms of Service
  https://www.lootlemon.com/terms-of-service (no reuse grant; Bavarian law).
- Take-Two/Gearbox mod posture (June 2025 statement, via Eurogamer coverage): no action
  generally sought against single-player, non-commercial mods respecting IP rights.
- ft-explorer bundle README/COPYING (in-repo, read as text only): BSD-3-Clause code; bundled
  data redistribution to be cleared with LightChaosman.
