#!/usr/bin/env python3
"""Generate GearStats.json for the Borderlands 2 weapon/item browser.

Derives a segregated, numbers-only stat dataset from the bl2.parts source
data (apple1417/bl2.parts, `_data/*.yml`, parsed with PyYAML `safe_load`
only -- no code from the source repository is ever executed) joined onto
this fork's existing GameInfo dumps by asset path.

Outputs (defaults are relative to this repository):
  projects/Gibbed.Borderlands2.GameInfo/Resources/GearStats.json
  docs/gear-stat-data.md   (provenance / schema / coverage / validation)

Usage:
  python3 tools/generate_gear_stats.py [--source DIR] [--validate-only]

The source is pinned to bl2.parts commit
aa58f271f7b90a3ff9e66bd7b529091483bc824d. Point --source at the `_data`
directory of a checkout of that commit (default: /tmp/bl2parts/_data).

Licensing: the derived data compilation is GPL-3.0 (see metadata in the
output and docs/gear-stat-data.md); editor code remains zlib.
"""

import argparse
import json
import math
import subprocess
import sys
from collections import Counter, defaultdict
from pathlib import Path

import yaml

SOURCE_COMMIT = "aa58f271f7b90a3ff9e66bd7b529091483bc824d"
REPO_ROOT = Path(__file__).resolve().parent.parent
DUMPS_DIR = REPO_ROOT / "projects/Gibbed.Borderlands2.GameInfo/Resources/Dumps"
OUT_JSON = REPO_ROOT / "projects/Gibbed.Borderlands2.GameInfo/Resources/GearStats.json"
OUT_DOCS = REPO_ROOT / "docs/gear-stat-data.md"
DEFAULT_FRAGMENT = REPO_ROOT / "cm_relic_fragment.json"
FRAGMENT_KEYS = [
    "classMods",
    "classModParts",
    "relics",
    "relicEnableParts",
    "gradeTables",
    "balanceConstants",
]

WEAPON_FILES = ["pistols", "rifles", "smgs", "shotguns", "snipers", "launchers"]
# bl2.parts part category -> schema slot (semantic slot; see slot notes in
# docs/gear-stat-data.md for how dump `type` quirks were verified against).
WEAPON_PART_CATEGORIES = {
    "bodies": "Body",
    "grips": "Grip",
    "barrels": "Barrel",
    "sights": "Sight",
    "stocks": "Stock",
    "elements": "Elemental",
    "accessories": "Accessory1",
    "alt_accessories": "Accessory1",
    "materials": "Material",
}
ITEM_FILES = {"shields": "Shield", "grenades": "GrenadeMod"}
ITEM_PART_CATEGORIES = {
    "alpha": "Alpha",
    "beta": "Beta",
    "gamma": "Gamma",
    "delta": "Delta",
    "epsilon": "Epsilon",
    "zeta": "Zeta",
    "eta": "Eta",
    "theta": "Theta",
    "material": "Material",
}
BETA_STR = "&beta;"
SHIELD_LEVEL_STR = "[Shield Level]"


# --------------------------------------------------------------------------
# Source loading / row hygiene
# --------------------------------------------------------------------------

def load_yaml(path):
    with open(path, encoding="utf-8") as fh:
        return yaml.safe_load(fh)


def load_dump(name):
    with open(DUMPS_DIR / name, encoding="utf-8-sig") as fh:
        return json.load(fh)


def is_tps_row(row):
    """True for TPS variants mixed into bl2.parts data."""
    original = row.get("_original") or {}
    if original.get("game") == "TPS":
        return True
    name = row.get("name") or ""
    return "(TPS)" in name or ", TPS)" in name


def clean_name(row):
    """Display name without BL2/TPS disambiguation suffixes."""
    original = row.get("_original") or {}
    if original.get("name"):
        return original["name"]
    name = row.get("name") or ""
    if name.endswith(" (BL2)"):
        name = name[: -len(" (BL2)")]
    return name


def dedupe_rows(rows):
    """Drop TPS variants; for duplicate paths keep the first BL2 row.

    bl2.parts lists the BL2 row before its TPS twin (verified across all
    duplicate paths at the pinned commit). A few same-path pairs are the
    same game object shared by two uniques (identical numbers, different
    display names); keeping the first is numerically lossless there. The
    two pairs whose numbers differ (Transformer/Kala, Neogenator/
    Reogenator) are BL2/TPS twins without `_original`; the BL2 row is
    first in both cases.
    """
    out = {}
    for row in rows:
        if is_tps_row(row):
            continue
        path = row["_obj_name"]
        if path not in out:
            out[path] = row
    return out


# --------------------------------------------------------------------------
# Schema conversion
# --------------------------------------------------------------------------

def formula_kind(formula):
    """Return ('beta', None) | ('shield_level', offset) | (None, None)."""
    if not isinstance(formula, dict):
        return None, None
    mult = formula.get("multiplier_str")
    if mult == BETA_STR:
        return "beta", None
    if mult == SHIELD_LEVEL_STR:
        return "shield_level", formula.get("offset", 0)
    return None, None


def convert_base_entry(entry):
    kind, _ = formula_kind(entry.get("value_formula"))
    return {
        "attribute": entry["attribute"],
        "value": entry["value"],
        "levelScaled": kind == "beta",
    }


def convert_grade_entry(entry):
    # Schema fields: slot, attribute, base, perGrade, type.
    # Extensions (documented in docs/gear-stat-data.md): levelScaled,
    # shieldLevelOffset, constraint. Weapon grade conversions never use
    # them (all type "scale", no formulas/constraints); item conversions
    # do, and dropping them would corrupt shield/grenade math.
    base_kind, base_offset = formula_kind(entry.get("base_formula"))
    per_kind, per_offset = formula_kind(entry.get("per_grade_formula"))
    offset = base_offset if base_kind == "shield_level" else per_offset
    return {
        "slot": entry["slot"],
        "attribute": entry["attribute"],
        "base": entry["base"],
        "perGrade": entry["per_grade"],
        "type": entry["type"],
        "levelScaled": base_kind == "beta" or per_kind == "beta",
        "shieldLevelOffset": offset if (base_kind == "shield_level" or per_kind == "shield_level") else None,
        "constraint": entry.get("constraint"),
    }


def convert_effect(bonus):
    restrict = bonus.get("restrict") or {}
    kind, _ = formula_kind(bonus.get("value_formula"))
    return {
        "attribute": bonus.get("attribute"),
        "slot": bonus.get("slot"),
        "type": bonus["type"],
        "value": bonus["value"],
        "levelScaled": kind == "beta",
        "restrictManu": restrict.get("manu"),
        "restrictZoom": bool(restrict.get("zoom")),
        "postInit": bool(restrict.get("post_init")),
    }


def convert_effects(row):
    return [convert_effect(b) for b in row.get("bonuses") or []]


# --------------------------------------------------------------------------
# Generation
# --------------------------------------------------------------------------

def generate(source_dir):
    weapon_types = load_dump("Weapon Types.json")
    weapon_parts_dump = load_dump("Weapon Parts.json")
    items_dump = load_dump("Items.json")
    item_parts_dump = load_dump("Item Parts.json")

    stats = {
        "metadata": {
            "source": "bl2.parts (apple1417)",
            "sourceCommit": SOURCE_COMMIT,
            "license": "GPL-3.0 for bl2.parts-derived data compilation; numeric game facts extracted and re-schema'd",
            "generatedBy": "tools/generate_gear_stats.py",
        },
        "weaponDefinitions": {},
        "weaponParts": {},
        "itemDefinitions": {},
        "itemParts": {},
    }
    report = {
        "slot_disagreements": Counter(),  # (category slot, dump type) -> n
        "item_slot_mismatches": [],
        "source_rows_not_in_dump": Counter(),
    }

    # --- weapons -----------------------------------------------------------
    for fname in WEAPON_FILES:
        data = load_yaml(source_dir / f"{fname}.yml")
        meta_defs = dedupe_rows(data["meta"]["definitions"])
        top_defs = dedupe_rows(data["definitions"])

        for path in sorted(set(meta_defs) | set(top_defs)):
            if path not in weapon_types:
                report["source_rows_not_in_dump"][f"{fname}:definitions"] += 1
                continue
            meta = meta_defs.get(path, {})
            top = top_defs.get(path, {})
            name = clean_name(top) or clean_name(meta) or weapon_types[path].get("name") or path
            stats["weaponDefinitions"][path] = {
                "name": name,
                "base": [convert_base_entry(b) for b in meta.get("base") or []],
                "grades": [convert_grade_entry(g) for g in meta.get("grades") or []],
                "bonuses": convert_effects(top),
            }

        for category, slot in WEAPON_PART_CATEGORIES.items():
            for path, row in dedupe_rows(data.get(category) or []).items():
                dump_entry = weapon_parts_dump.get(path)
                if dump_entry is None:
                    report["source_rows_not_in_dump"][f"{fname}:{category}"] += 1
                    continue
                dump_type = dump_entry.get("type")
                # Dump type is authoritative for Accessory2 detection (one
                # part: the World Burn barrel). Otherwise the semantic
                # category slot wins over known dump-type quirks (stocks
                # dumped as "11", materials dumped as "Body", AR/SMG
                # accessories dumped as "Elemental", SMG sights dumped as
                # "Stock", launcher stocks dumped as "Grip"); every
                # disagreement is counted for the coverage report.
                part_slot = "Accessory2" if dump_type == "Accessory2" else slot
                if dump_type != part_slot:
                    report["slot_disagreements"][(slot, dump_type)] += 1
                stats["weaponParts"][path] = {
                    "name": clean_name(row),
                    "slot": part_slot,
                    "effects": convert_effects(row),
                }

    # --- items -------------------------------------------------------------
    for fname, kind in ITEM_FILES.items():
        data = load_yaml(source_dir / f"{fname}.yml")
        meta_defs = dedupe_rows(data["meta"]["definitions"])
        top_defs = dedupe_rows(data["definitions"])

        for path in sorted(set(meta_defs) | set(top_defs)):
            dump_entry = items_dump.get(path)
            if dump_entry is None or dump_entry.get("type") != kind:
                report["source_rows_not_in_dump"][f"{fname}:definitions"] += 1
                continue
            meta = meta_defs.get(path, {})
            top = top_defs.get(path, {})
            base = [convert_base_entry(b) for b in meta.get("base") or []]
            bonuses = []
            for bonus in top.get("bonuses") or []:
                # Item definition pre-adds are the item's base values.
                if bonus["type"] == "pre-add":
                    base.append(convert_base_entry(bonus))
                else:
                    bonuses.append(convert_effect(bonus))
            stats["itemDefinitions"][path] = {
                "name": clean_name(top) or clean_name(meta) or path,
                "kind": kind,
                "base": base,
                "grades": [convert_grade_entry(g) for g in meta.get("grades") or []],
                "bonuses": bonuses,
            }

        for category, slot in ITEM_PART_CATEGORIES.items():
            for path, row in dedupe_rows(data.get(category) or []).items():
                dump_entry = item_parts_dump.get(path)
                if dump_entry is None:
                    report["source_rows_not_in_dump"][f"{fname}:{category}"] += 1
                    continue
                dump_type = dump_entry.get("type")
                if dump_type != slot:
                    report["item_slot_mismatches"].append((path, category, dump_type))
                stats["itemParts"][path] = {
                    "name": clean_name(row),
                    "slot": dump_type,
                    "effects": convert_effects(row),
                }

    return stats, report, {
        "weapon_types": weapon_types,
        "weapon_parts": weapon_parts_dump,
        "items": items_dump,
        "item_parts": item_parts_dump,
    }


# --------------------------------------------------------------------------
# Stat math (validation; mirrors docs/weapon-stat-math.md via the
# data-source doc recap: Final = [(Base + PreAdd) x (1 + PositiveScale)
# / (1 - NegativeScale)] + PostAdd, grades converted first via
# Bonus = Base + PerGrade x Grades, beta = 1.13^effectiveLevel)
# --------------------------------------------------------------------------

def beta(effective_level):
    return 1.13 ** effective_level


def _applies(effect, manufacturer, zoom):
    if effect["restrictManu"] is not None and effect["restrictManu"] != manufacturer:
        return False
    if effect["restrictZoom"] and not zoom:
        return False
    return True


def _collect(definition, parts, effective_level, manufacturer, zoom, post_init_pass):
    """Return {attribute: (base, pre_add, pos_scale, neg_scale, post_add)}."""
    b = beta(effective_level)
    grade_totals = defaultdict(float)
    direct = defaultdict(list)  # attribute -> [(type, value)]

    def feed(effect):
        if effect["postInit"] != post_init_pass:
            return
        if not _applies(effect, manufacturer, zoom):
            return
        value = effect["value"] * (b if effect["levelScaled"] else 1)
        if effect["type"] == "grade":
            grade_totals[effect["slot"]] += value
        else:
            direct[effect["attribute"]].append((effect["type"], value))

    if not post_init_pass:
        for effect in definition.get("bonuses") or []:
            feed(effect)
    for part in parts:
        for effect in part.get("effects") or []:
            feed(effect)

    # Grade conversion: one conversion per slot from the definition table.
    conversions = {g["slot"]: g for g in definition.get("grades") or []}
    for slot, grades in grade_totals.items():
        conv = conversions.get(slot)
        if conv is None:
            continue
        value = conv["base"] + conv["perGrade"] * grades
        if conv["levelScaled"]:
            value *= b
        if conv["shieldLevelOffset"] is not None:
            value *= effective_level + conv["shieldLevelOffset"]
        direct[conv["attribute"]].append((conv["type"], value))

    out = {}
    base_values = defaultdict(float)
    if not post_init_pass:
        for entry in definition.get("base") or []:
            base_values[entry["attribute"]] += entry["value"] * (b if entry["levelScaled"] else 1)
    for attribute in set(base_values) | set(direct):
        pre = sum(v for t, v in direct[attribute] if t == "pre-add")
        pos = sum(v for t, v in direct[attribute] if t == "scale" and v > 0)
        neg = sum(v for t, v in direct[attribute] if t == "scale" and v < 0)
        post = sum(v for t, v in direct[attribute] if t == "post-add")
        out[attribute] = (base_values[attribute], pre, pos, neg, post)
    return out


def compute_attribute(definition, parts, attribute, effective_level,
                      manufacturer=None, zoom=False):
    first = _collect(definition, parts, effective_level, manufacturer, zoom, False)
    base, pre, pos, neg, post = first.get(attribute, (0.0, 0.0, 0.0, 0.0, 0.0))
    value = (base + pre) * (1 + pos) / (1 - neg) + post
    # Post-init pass: post-init effects re-apply on the computed value.
    second = _collect(definition, parts, effective_level, manufacturer, zoom, True)
    if attribute in second:
        _, pre2, pos2, neg2, post2 = second[attribute]
        value = (value + pre2) * (1 + pos2) / (1 - neg2) + post2
    return value


WD = "D_Attributes.Weapon.WeaponDamage"
PPS = "D_Attributes.Weapon.WeaponProjectilesPerShot"


def validate(stats):
    lines = []
    ok = True

    def check(label, computed, expected, tol=0.51):
        nonlocal ok
        passed = abs(computed - expected) <= tol
        ok = ok and passed
        lines.append(
            f"| {label} | {computed:,.2f} | {expected:,} | {'PASS' if passed else 'FAIL'} |"
        )
        return computed

    dahl = stats["weaponDefinitions"]["GD_Weap_Pistol.A_Weapons.WeaponType_Dahl_Pistol"]
    jakobs = stats["weaponDefinitions"]["GD_Weap_Pistol.A_Weapons.WeaponType_Jakobs_Pistol"]
    for level, expected in [(1, 12.7), (50, 5048), (80, 197467), (90, 670313)]:
        check(f"Dahl pistol base damage, effective level {level}",
              compute_attribute(dahl, [], WD, level), expected)
    check("Jakobs pistol base damage, OP10 (effective level 90)",
          compute_attribute(jakobs, [], WD, 90), 1053350)

    # Double Penetrating Unkempt Harold at OP10.
    torgue = stats["weaponDefinitions"]["GD_Weap_Pistol.A_Weapons.WeaponType_Torgue_Pistol"]
    harold_parts = [
        stats["weaponParts"]["GD_Weap_Pistol.Body.Pistol_Body_Torgue_4"],
        stats["weaponParts"]["GD_Weap_Pistol.Barrel.Pistol_Barrel_Torgue_Calla"],
        stats["weaponParts"]["GD_Weap_Pistol.Grip.Pistol_Grip_Torgue"],
        stats["weaponParts"]["GD_Weap_Pistol.Accessory.Pistol_Accessory_Laser_Double"],
    ]
    harold_dmg = compute_attribute(torgue, harold_parts, WD, 90, manufacturer="Torgue")
    harold_proj = compute_attribute(torgue, harold_parts, PPS, 90, manufacturer="Torgue")
    harold_op8 = compute_attribute(torgue, harold_parts, WD, 88, manufacturer="Torgue")
    lines.append(f"| DPUH per-projectile damage, OP10 | {harold_dmg:,.2f} | (see note) | INFO |")
    lines.append(f"| DPUH raw projectiles per shot, OP10 | {harold_proj:,.2f} | 2 on card (floored) | INFO |")
    lines.append(f"| DPUH per-projectile damage, OP8 at level 80 (effective 88) | {harold_op8:,.2f} | ~1,580,000 | INFO |")

    # Smoke test: exercise the item pipeline (standard shield, L80).
    shield = stats["itemDefinitions"]["GD_Shields.A_Item.Shield_Standard"]
    cap = compute_attribute(shield, [], "D_Attributes.ShieldResourcePool.ShieldMaxValue", 80)
    lines.append(f"| Standard shield base capacity, level 80 (smoke) | {cap:,.2f} | 64 x beta(80) = {64 * beta(80):,.2f} | INFO |")

    return ok, lines, {
        "harold_dmg": harold_dmg,
        "harold_proj": harold_proj,
        "harold_op8": harold_op8,
    }


# --------------------------------------------------------------------------
# Coverage + docs
# --------------------------------------------------------------------------

def coverage(stats, dumps):
    wt, wp, it, ip = dumps["weapon_types"], dumps["weapon_parts"], dumps["items"], dumps["item_parts"]
    unmapped_wd = sorted(set(wt) - set(stats["weaponDefinitions"]))
    unmapped_wp = sorted(set(wp) - set(stats["weaponParts"]))
    shield_ids = {k for k, v in it.items() if v.get("type") == "Shield"}
    grenade_ids = {k for k, v in it.items() if v.get("type") == "GrenadeMod"}
    unmapped_id = sorted((shield_ids | grenade_ids) - set(stats["itemDefinitions"]))
    unmapped_ip = sorted(set(ip) - set(stats["itemParts"]))
    empty_wp = sum(1 for p in stats["weaponParts"].values() if not p["effects"])
    empty_ip = sum(1 for p in stats["itemParts"].values() if not p["effects"])
    return {
        "weapon_definitions": (len(stats["weaponDefinitions"]), len(wt), unmapped_wd),
        "weapon_parts": (len(stats["weaponParts"]), len(wp), unmapped_wp),
        "item_definitions": (len(stats["itemDefinitions"]), len(shield_ids) + len(grenade_ids), unmapped_id),
        "shields": (sum(1 for k in stats["itemDefinitions"] if k in shield_ids), len(shield_ids)),
        "grenades": (sum(1 for k in stats["itemDefinitions"] if k in grenade_ids), len(grenade_ids)),
        "item_parts": (len(stats["itemParts"]), len(ip), unmapped_ip),
        "empty_weapon_parts": empty_wp,
        "empty_item_parts": empty_ip,
        "unmapped_wp_by_type": Counter(wp[p].get("type") for p in unmapped_wp),
        "unmapped_ip_by_type": Counter(ip[p].get("type") for p in unmapped_ip),
    }


def group_paths(paths, dumps_map, cap=40):
    groups = defaultdict(list)
    for p in paths:
        groups[dumps_map[p].get("type")].append(p)
    out = []
    for key in sorted(groups, key=lambda k: str(k)):
        group = sorted(groups[key])
        out.append(f"**{key}** ({len(group)}):")
        out.append("")
        for p in group[:cap]:
            out.append(f"- `{p}`")
        if len(group) > cap:
            out.append(f"- … and {len(group) - cap} more (count exact; list capped)")
        out.append("")
    return out


def write_docs(stats, report, cov, dumps, val_lines, val_extra):
    wd_m, wd_t, wd_u = cov["weapon_definitions"]
    wp_m, wp_t, wp_u = cov["weapon_parts"]
    id_m, id_t, id_u = cov["item_definitions"]
    ip_m, ip_t, ip_u = cov["item_parts"]
    slot_rows = "\n".join(
        f"| {slot} | {dtype} | {n} |"
        for (slot, dtype), n in sorted(report["slot_disagreements"].items())
    ) or "| — | — | 0 |"
    src_skip = "\n".join(
        f"| {k} | {n} |" for k, n in sorted(report["source_rows_not_in_dump"].items())
    ) or "| — | 0 |"

    doc = f"""# Gear Stat Data — Provenance, Schema, Coverage, Validation

Generated by `tools/generate_gear_stats.py`. Do not hand-edit the numbers
in `GearStats.json`; regenerate instead.

## Provenance

- **Source:** bl2.parts (apple1417), `_data/*.yml` only, commit
  `{SOURCE_COMMIT}`, parsed with PyYAML `safe_load` (no source-repo code
  executed). `lasers.yml` (TPS-only) excluded entirely.
- **Join target:** this fork's GameInfo dumps (`Weapon Types.json`,
  `Weapon Parts.json`, `Items.json`, `Item Parts.json`), keyed by asset
  path (`_obj_name` in bl2.parts is the same path string).
- **Output:** `projects/Gibbed.Borderlands2.GameInfo/Resources/GearStats.json`
  — segregated, numbers-only derived data. No wiki/Lootlemon content, no
  raw game dumps, no art or flavour text.
- **TPS filtering:** rows with `_original.game == TPS` or a `(TPS)` name
  suffix are excluded; where BL2/TPS rows share a path the BL2 row is
  kept. Duplicate paths without `_original` keep the first row (BL2 row
  precedes its TPS twin in source order; verified at the pinned commit).
  TPS-only paths (Scav/Old Hyperion era packages such as `GD_Cork_*`,
  `GD_Ma_*`, `GD_Petunia_*`) fall out via the dump path filter.
- **Licensing:** bl2.parts is GPL-3.0; the derived data compilation in
  `GearStats.json` (and its generator) is GPL-3.0 with attribution to
  apple1417/bl2.parts, segregated from the zlib-licensed editor code.
  The underlying numbers are numeric game facts extracted and
  re-schema'd into this fork's own structure; Borderlands 2 is a
  Gearbox/2K property and this is a non-commercial fan tool. If a data
  author or Gearbox ever objects, the single data file can be pulled
  without touching editor code.

## Schema

Top level: `metadata`, `weaponDefinitions`, `weaponParts`,
`itemDefinitions`, `itemParts`, plus the merged class-mod/relic
sections (`classMods`, `classModParts`, `relics`,
`relicEnableParts`, `gradeTables`, `balanceConstants`). Keys are
asset paths.

- **Weapon definition:** `name`, `base[]` (`attribute`, `value`,
  `levelScaled`), `grades[]` (grade conversion table: `slot`,
  `attribute`, `base`, `perGrade`, `type`), `bonuses[]` (Effects).
  Base/grades come from bl2.parts `meta.definitions`; bonuses from the
  top-level `definitions` row of the same path.
- **Weapon part:** `name`, `slot` (Body, Grip, Barrel, Sight, Stock,
  Elemental, Accessory1, Accessory2, Material), `effects[]`.
- **Item definition:** `name`, `kind` (Shield | GrenadeMod), `base[]`,
  `grades[]`, `bonuses[]`. Definition pre-add bonuses are base values
  and live in `base[]`; remaining bonuses stay in `bonuses[]`. Grade
  conversions come from `meta.definitions` (item meta `base` is empty
  in the source; base values are the definition pre-adds).
- **Item part:** `name`, `slot` (Alpha…Theta, Material, from the dump
  `type`, which agrees with the bl2.parts category for every mapped
  part), `effects[]`.
- **Effect:** `attribute` (null for grade effects), `slot` (grade slot,
  null otherwise), `type` (`pre-add` | `scale` | `post-add` | `grade`),
  `value`, `levelScaled` (true when the source `value_formula`
  multiplier is beta), `restrictManu`, `restrictZoom`, `postInit`.

### Documented schema extensions (item grade conversions only)

Weapon grade conversions are uniformly `type: "scale"` with no
formulas, matching the base schema exactly. Item grade conversions in
the source also use `pre-add`/`post-add` types, beta formulas, element
constraints (grenades), and a `[Shield Level]` multiplier, so grade
entries carry three extra fields:

- `levelScaled` — converted value is multiplied by beta.
- `shieldLevelOffset` — when non-null, converted value is multiplied by
  `(effectiveLevel + shieldLevelOffset)` instead (Blockade damage
  resists; the Prismatic Bulwark rows are TPS and filtered out).
- `constraint` — element constraint string (e.g. `"Fire"`) or null;
  the conversion applies only in that element context. Grenade grade
  slots already encode the element in the slot name
  (`StatusEffectChanceModifier_Incendiary`, etc.).

Forcing item conversions to `"scale"` would corrupt the math (e.g. a
grenade blast-radius conversion of +120 pre-add per grade), so the
source `type` is preserved. Engines that only read the base fields
still parse the file; item math needs the extensions.

### Slot assignment (weapon parts)

Slot is the semantic bl2.parts category slot, verified per path
against the dump `type`. The dump `type` is authoritative for
Accessory2 detection: exactly one mapped part carries it (the World
Burn barrel, `GD_Anemone_Weapons.Rocket_Launcher.WorldBurn.L_Barrel_Torgue_WorldBurn`),
and it is slotted Accessory2. AR/SMG `alt_accessories` are **not**
Accessory2 in the dump (Rapier dumps as Elemental; Cry Baby and
Marek's Mouth are TPS and absent from the dump), so they slot as
Accessory1 like other accessories.

The dump `type` has systematic quirks that make it unusable as the
slot directly: shotgun/sniper stocks dump as `"11"`, many materials
dump as `Body`, AR/SMG accessories dump as `Elemental`, SMG sights
dump as `Stock`, launcher stocks dump as `Grip`. Disagreements between
the assigned slot and the dump `type` (mapped parts only):

| Assigned slot | Dump type | Parts |
|---|---|---|
{slot_rows}

## Coverage

| Section | Mapped | Dump total |
|---|---|---|
| Weapon definitions | {wd_m} | {wd_t} |
| Weapon parts | {wp_m} | {wp_t} |
| Item definitions (shields {cov['shields'][0]}/{cov['shields'][1]} + grenades {cov['grenades'][0]}/{cov['grenades'][1]}) | {id_m} | {id_t} |
| Item parts | {ip_m} | {ip_t} |

- Unmapped weapon definition: {', '.join(f'`{p}`' for p in wd_u) if wd_u else 'none'}
  (Krieg's Buzzaxe has no bl2.parts data; the engine should report
  missing data for it rather than inventing numbers.)
- Mapped parts with genuinely no effects (`"effects": []`):
  {cov['empty_weapon_parts']} weapon parts, {cov['empty_item_parts']} item parts.
  A part absent from `GearStats.json` means *no source data*, which is
  different from an empty effects list.
- Item parts cover shields/grenades only. The remaining dump item
  parts are class-mod/relic parts, for which bl2.parts has no data
  (see `docs/weapon-stat-data-source.md` §2.1); they are listed below
  as unmapped, not guessed.
- Source rows skipped because their path is not in the BL2 dumps
  (TPS-only gear, by category):

| Source | Rows skipped |
|---|---|
{src_skip}

### Unmapped weapon parts ({len(wp_u)} of {wp_t}), grouped by dump type

""" + "\n".join(group_paths(wp_u, dumps["weapon_parts"])) + f"""
### Unmapped item parts ({len(ip_u)} of {ip_t}), grouped by dump type

""" + "\n".join(group_paths(ip_u, dumps["item_parts"])) + f"""
## Validation

Math (per `docs/weapon-stat-data-source.md` recap of the verified
stat math): beta = 1.13^effectiveLevel (OP10 at level 80 = effective
90); grade bonuses are summed per slot and converted once via
`Bonus = Base + PerGrade x Grades`; then per attribute
`Final = [(Base + PreAdd) x (1 + PositiveScale) / (1 - NegativeScale)] + PostAdd`
with NegativeScale the signed sum of negative scale values (so an
element part's -0.2 scale divides damage by 1.2). Manufacturer-
restricted effects apply only on a matching-manufacturer weapon;
zoom-restricted effects are excluded from card math; post-init
effects apply in a second pass over the computed value. The
generator's `--validate` mode (run by default) recomputes:

| Check | Computed | Expected | Result |
|---|---|---|---|
""" + "\n".join(val_lines) + f"""

**Double Penetrating Unkempt Harold (OP10).** Parts: Torgue pistol
definition (`GD_Weap_Pistol.A_Weapons.WeaponType_Torgue_Pistol`, base
damage 16 x beta), Very Rare Torgue body
(`GD_Weap_Pistol.Body.Pistol_Body_Torgue_4`, +24 damage grades),
Harold barrel (`GD_Weap_Pistol.Barrel.Pistol_Barrel_Torgue_Calla`,
+8 damage grades, +0.2 damage scale on Torgue), Torgue grip
(`GD_Weap_Pistol.Grip.Pistol_Grip_Torgue`, +3 damage grades), Double
Laser accessory (`GD_Weap_Pistol.Accessory.Pistol_Accessory_Laser_Double`,
-5 damage grades, projectiles (1 + 0.4) x 1.6 = 2.24), no element.
Damage grades total 30 -> scale 0.90, plus the barrel's +0.2 Torgue
scale -> x2.10. Computed per-projectile damage at OP10:
**{val_extra['harold_dmg']:,.0f}**, projectiles 2.24 raw -> **2** on
card (floored).

The widely quoted ~1.58M DPUH card value is the OP8-at-level-80 card
(effective level 88): the same build computes to
{val_extra['harold_op8']:,.0f} there, and OP10 is exactly 1.13^2
times that. Grade conversion and conditional handling were checked
against this: no alternative reading (per-part conversion, dropping
the Torgue conditional) lands on 1.58M at effective level 90, while
the level-88 reading matches it directly. OP10 DPUH at ~2.01M x2 is
the correct card.

## Caveats

- Class mods and relics have no bl2.parts source; their sections
  come from the merged cm_relic_fragment.json (see the class-mod /
  relic section of docs/gear-stat-data.md; item definitions still
  cover shields/grenades only).
- The Buzzaxe weapon definition is absent (no source data).
- Three mapped effects reference attributes bl2.parts marks invalid
  (`WeaponMeleeDamage` x1, `WeaponBulletSpeed` x2); they are kept as
  numbers and an engine may ignore unknown attributes.
- Display rounding for card values is an engine concern; this file
  stores exact source values.
- `GearStats.json` must be added to the GameInfo project's embedded
  resources by whoever wires up loading (the csproj lists resources
  explicitly); that integration is outside this data drop.
"""
    OUT_DOCS.write_text(doc, encoding="utf-8")


# --------------------------------------------------------------------------
# Class-mod / relic fragment merge
# --------------------------------------------------------------------------

def _is_number(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool)


def validate_fragment(fragment):
    """Check the class-mod/relic fragment against the schema the C#
    loader expects. Returns a list of problems (empty = valid)."""
    problems = []
    if not isinstance(fragment, dict):
        return ["fragment root is not an object"]

    for key in ("classMods", "classModParts", "relics", "relicEnableParts"):
        if key in fragment and not isinstance(fragment[key], dict):
            problems.append(f"{key} is not an object")

    for path, cm in (fragment.get("classMods") or {}).items():
        if not isinstance(cm, dict):
            problems.append(f"classMods[{path}] is not an object")
            continue
        for slot in cm.get("skillSlots") or []:
            if not _is_number(slot.get("definitionIncrease")):
                problems.append(f"classMods[{path}] skill slot definitionIncrease not numeric")
        for stat in cm.get("stats") or []:
            for field in ("scale", "perGrade", "definitionIncrease"):
                if field in stat and not _is_number(stat[field]):
                    problems.append(f"classMods[{path}] stat {field} not numeric")
        for flat in cm.get("flats") or []:
            for field in ("scale", "perGrade", "base", "definitionIncrease"):
                if field in flat and not _is_number(flat[field]):
                    problems.append(f"classMods[{path}] flat {field} not numeric")

    for path, part in (fragment.get("classModParts") or {}).items():
        if not isinstance(part, dict):
            problems.append(f"classModParts[{path}] is not an object")
            continue
        if "activated" in part and not isinstance(part["activated"], bool):
            problems.append(f"classModParts[{path}] activated not boolean")
        if part.get("kind") == "stat" and not _is_number(part.get("increase")):
            problems.append(f"classModParts[{path}] increase not numeric")
        for slot, inc in (part.get("increases") or {}).items():
            if not _is_number(inc):
                problems.append(f"classModParts[{path}] increases[{slot}] not numeric")

    for path, relic in (fragment.get("relics") or {}).items():
        if not isinstance(relic, dict):
            problems.append(f"relics[{path}] is not an object")
            continue
        activated = relic.get("definitionActivatedSlots")
        if activated is not None and not isinstance(activated, list):
            problems.append(f"relics[{path}] definitionActivatedSlots not a list")
        for effect in relic.get("effects") or []:
            for field in ("scaleConstant", "perGrade", "baseConstant"):
                if field in effect and not _is_number(effect[field]):
                    problems.append(f"relics[{path}] effect {field} not numeric")

    grade_tables = fragment.get("gradeTables") or {}
    if not isinstance(grade_tables, dict):
        problems.append("gradeTables is not an object")
    else:
        for band in grade_tables.get("classModItemGrade") or []:
            for field in ("minLevel", "maxLevel", "grade"):
                if not _is_number(band.get(field)):
                    problems.append(f"gradeTables band {field} not numeric")

    constants = fragment.get("balanceConstants") or {}
    if not isinstance(constants, dict):
        problems.append("balanceConstants is not an object")
    else:
        for key, value in constants.items():
            if value is not None and not _is_number(value):
                problems.append(f"balanceConstants[{key}] not numeric or null")

    return problems


def merge_fragment(stats, fragment_path):
    """Merge the class-mod/relic fragment into the stats dict in
    place. Missing fragment = warn and skip (the bl2.parts
    sections are complete without it). Untouched sections keep
    their exact bytes: the output is dumped with the same
    indent/sort_keys settings the file was written with, which
    round-trips byte-for-byte (verified against the shipped
    GearStats.json)."""
    fragment_path = Path(fragment_path)
    if not fragment_path.is_file():
        print(f"WARNING: class-mod/relic fragment not found at "
              f"{fragment_path}; merging skipped", file=sys.stderr)
        return False

    fragment = json.loads(fragment_path.read_text(encoding="utf-8"))
    problems = validate_fragment(fragment)
    if problems:
        for problem in problems:
            print(f"fragment problem: {problem}", file=sys.stderr)
        sys.exit("class-mod/relic fragment failed validation")

    merged = []
    for key in FRAGMENT_KEYS:
        if key in fragment:
            stats[key] = fragment[key]
            merged.append(key)
    print(f"merged fragment sections: {', '.join(merged) or 'none'}")
    return True


def merge_only(fragment_path, out_path=OUT_JSON):
    """Merge the fragment into the existing GearStats.json
    without regenerating the bl2.parts sections."""
    stats = json.loads(Path(out_path).read_text(encoding="utf-8"))
    if not merge_fragment(stats, fragment_path):
        return 1
    Path(out_path).write_text(
        json.dumps(stats, indent=1, sort_keys=True, ensure_ascii=False) + "\n",
        encoding="utf-8",
    )
    print(f"wrote {out_path}")
    return 0


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", default="/tmp/bl2parts/_data",
                        help="bl2.parts _data directory (pinned commit)")
    parser.add_argument("--validate-only", action="store_true",
                        help="regenerate in memory and validate without writing")
    parser.add_argument("--fragment", default=str(DEFAULT_FRAGMENT),
                        help="class-mod/relic fragment JSON to merge in")
    parser.add_argument("--merge-only", action="store_true",
                        help="only merge the fragment into the existing "
                             "GearStats.json (no bl2.parts regeneration)")
    args = parser.parse_args()

    if args.merge_only:
        return merge_only(args.fragment)

    source_dir = Path(args.source)
    if not source_dir.is_dir():
        sys.exit(f"source _data directory not found: {source_dir}")
    try:
        head = subprocess.run(
            ["git", "-C", str(source_dir.parent), "rev-parse", "HEAD"],
            capture_output=True, text=True, timeout=10,
        ).stdout.strip()
        if head and head != SOURCE_COMMIT:
            print(f"WARNING: source HEAD {head} != pinned {SOURCE_COMMIT}", file=sys.stderr)
    except Exception:
        pass

    stats, report, dumps = generate(source_dir)
    merge_fragment(stats, args.fragment)
    ok, val_lines, val_extra = validate(stats)
    cov = coverage(stats, dumps)

    print(f"weaponDefinitions: {cov['weapon_definitions'][0]}/{cov['weapon_definitions'][1]}")
    print(f"weaponParts: {cov['weapon_parts'][0]}/{cov['weapon_parts'][1]} "
          f"(empty effects: {cov['empty_weapon_parts']})")
    print(f"itemDefinitions: {cov['item_definitions'][0]}/{cov['item_definitions'][1]} "
          f"(shields {cov['shields'][0]}/{cov['shields'][1]}, grenades {cov['grenades'][0]}/{cov['grenades'][1]})")
    print(f"itemParts: {cov['item_parts'][0]}/{cov['item_parts'][1]} "
          f"(empty effects: {cov['empty_item_parts']})")
    print(f"validation: {'PASS' if ok else 'FAIL'}")
    for line in val_lines:
        print(" ", line)
    if report["item_slot_mismatches"]:
        print(f"item slot mismatches: {report['item_slot_mismatches']}", file=sys.stderr)

    if not args.validate_only:
        OUT_JSON.write_text(
            json.dumps(stats, indent=1, sort_keys=True, ensure_ascii=False) + "\n",
            encoding="utf-8",
        )
        write_docs(stats, report, cov, dumps, val_lines, val_extra)
        print(f"wrote {OUT_JSON}")
        print(f"wrote {OUT_DOCS}")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
