#!/usr/bin/env python3
"""Generate Tps/GearStats.json for the Borderlands: The Pre-Sequel
weapon/item browser and part-effect descriptions.

TPS counterpart of tools/generate_gear_stats.py (BL2). Derives the
same-schema stat dataset from the same bl2.parts source data
(apple1417/bl2.parts, `_data/*.yml`, parsed with PyYAML `safe_load`
only) joined onto this fork's TPS GameInfo dumps by asset path, plus
a class-mod / Oz-kit fragment derived from the TPS obj dumps
(ft-explorer TPS dumps, numbers only).

Outputs:
  projects/Gibbed.Borderlands2.GameInfo/Resources/Tps/GearStats.json
  docs/tps-gear-stat-data.md   (provenance / schema / coverage)

Usage:
  python3 tools/generate_tps_gear_stats.py [--source DIR]
      [--ft-dumps DIR] [--validate-only]

The bl2.parts source is pinned to commit
aa58f271f7b90a3ff9e66bd7b529091483bc824d (same pin as BL2).

Licensing: the bl2.parts-derived data compilation is GPL-3.0 (see
metadata in the output); editor code remains zlib.

Divergences from the BL2 generator (each also documented in
docs/tps-gear-stat-data.md and the output metadata):

1. Row selection is inverted: TPS-marked rows win; unmarked
   duplicate paths keep the LAST row (the TPS twin follows the BL2
   row in source order); a BL2-marked-only row whose path exists in
   the TPS dumps is kept as a shared-path fallback and counted
   (bl2.parts splits a path into BL2/TPS rows when the numbers
   differ, e.g. Amp/Turtle shield grade tables, so an unsplit
   shared path carries one set of numbers for both games).
2. lasers.yml is included (TPS-only in the source).
3. The dump join is case-insensitive (TPS dump keys mix
   `gd_cork_...` and `GD_Cork_...` casing) and output keys use the
   TPS dump's exact casing, because the C# loader's dictionaries
   are Ordinal.
4. restrictManu "Old Hyperion" is normalized to "Hyperion_Old"
   (the manufacturer asset's last segment, which is what the C#
   engine compares against). "Bandit" stays "Bandit" for the same
   reason; TPS display naming (Scav) is a presentation concern.
5. Level scaling uses the TPS universal balance scaler 1.10
   (BL2: 1.13), read from the TPS ConstantAttributeValueResolver
   dump. Validation math uses beta = 1.10^level. The schema's
   `levelScaled` flag is unchanged; engines must apply the TPS
   scaler for TPS data (recorded in metadata.levelScaler and
   balanceConstants.universalBalanceScaler).
6. Weapon meta definitions (base/grades) have no BL2/TPS variants
   in the source and are shared; shield meta definitions do have
   TPS variants and the TPS row is selected.
7. Class mods and Oz kits come from the TPS obj dumps (the TPS
   analogue of the BL2 cm_relic_fragment.json pipeline, folded
   into this generator). Oz kits occupy the schema's `relics` /
   `relicEnableParts` sections (TPS Artifact items are Oz kits).
   Oz effects carry documented extension fields (init,
   modifierType, constraint, raw constants) because Oz kits use
   stat-init curves and slam-damage inits the BL2 relic formula
   cannot express.
"""

import argparse
import json
import lzma
import math
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

import yaml

sys.path.insert(0, str(Path(__file__).resolve().parent))
import generate_gear_stats as bl2  # conversion helpers + schema logic
import generate_cm_relic_stats as cmbl2  # dump parsers + label helpers

SOURCE_COMMIT = bl2.SOURCE_COMMIT
REPO_ROOT = Path(__file__).resolve().parent.parent
DUMPS_DIR = REPO_ROOT / "projects/Gibbed.Borderlands2.GameInfo/Resources/Tps/Dumps"
OUT_JSON = REPO_ROOT / "projects/Gibbed.Borderlands2.GameInfo/Resources/Tps/GearStats.json"
OUT_DOCS = REPO_ROOT / "docs/tps-gear-stat-data.md"
DEFAULT_SOURCE = Path.home() / "workspace/borderlands-editor/tps-gearstats/_data"
DEFAULT_FT = (
    Path.home()
    / "workspace/gibbed-bl2/docs/game-data/ft-explorer/resources/TPS/dumps"
)

TPS_SCALER = 1.10  # verified from TPS resolver dump at runtime

WEAPON_FILES = ["pistols", "rifles", "smgs", "shotguns", "snipers",
                "launchers", "lasers"]
WEAPON_PART_CATEGORIES = bl2.WEAPON_PART_CATEGORIES
ITEM_FILES = bl2.ITEM_FILES
ITEM_PART_CATEGORIES = bl2.ITEM_PART_CATEGORIES


# --------------------------------------------------------------------------
# Source loading / TPS row selection
# --------------------------------------------------------------------------

def load_yaml(path):
    with open(path, encoding="utf-8") as fh:
        return yaml.safe_load(fh)


def load_dump(name):
    with open(DUMPS_DIR / name, encoding="utf-8-sig") as fh:
        return json.load(fh)


def row_game(row):
    """'TPS' | 'BL2' | None from _original / name suffix."""
    original = row.get("_original") or {}
    if original.get("game") in ("TPS", "BL2"):
        return original["game"]
    name = row.get("name") or ""
    if "(TPS)" in name or ", TPS)" in name:
        return "TPS"
    if "(BL2)" in name:
        return "BL2"
    return None


def clean_name_tps(row):
    original = row.get("_original") or {}
    if original.get("name"):
        return original["name"]
    name = row.get("name") or ""
    if name.endswith(" (TPS)"):
        name = name[: -len(" (TPS)")]
    if name.endswith(" (BL2)"):
        name = name[: -len(" (BL2)")]
    return name


def pick_tps_rows(rows):
    """{lower_path: (row, reason)} with TPS selection rules.

    Reasons: 'tps-marked', 'unmarked-single', 'unmarked-dup-last'
    (TPS twin follows BL2 row in source order; verified for the
    Transformer/Kala, Neogenator/Reogenator, Bonny/Bazza,
    Conference Call/Viral Marketer and Volcano/Magma pairs),
    'bl2-only-fallback' (BL2-marked row, no TPS twin; kept only
    when the path joins to the TPS dumps, and counted).
    """
    by_path = defaultdict(list)
    for row in rows:
        by_path[row["_obj_name"].lower()].append(row)
    out = {}
    for path, group in by_path.items():
        tps = [r for r in group if row_game(r) == "TPS"]
        if tps:
            out[path] = (tps[0], "tps-marked")
            continue
        unmarked = [r for r in group if row_game(r) is None]
        if unmarked:
            if len(group) == 1:
                out[path] = (group[0], "unmarked-single")
            else:
                out[path] = (unmarked[-1], "unmarked-dup-last")
            continue
        out[path] = (group[0], "bl2-only-fallback")
    return out


def normalize_effect(effect):
    """bl2.convert_effect plus TPS restrictManu normalization."""
    if effect.get("restrictManu") == "Old Hyperion":
        effect = dict(effect)
        effect["restrictManu"] = "Hyperion_Old"
    return effect


def convert_effects_tps(row):
    return [normalize_effect(e) for e in bl2.convert_effects(row)]


# --------------------------------------------------------------------------
# bl2.parts generation (weapons / shields / grenades)
# --------------------------------------------------------------------------

def generate(source_dir):
    weapon_types = load_dump("Weapon Types.json")
    weapon_parts_dump = load_dump("Weapon Parts.json")
    items_dump = load_dump("Items.json")
    item_parts_dump = load_dump("Item Parts.json")
    wt_ci = {k.lower(): k for k in weapon_types}
    wp_ci = {k.lower(): k for k in weapon_parts_dump}
    items_ci = {k.lower(): k for k in items_dump}
    ip_ci = {k.lower(): k for k in item_parts_dump}

    stats = {
        "metadata": {
            "source": "bl2.parts (apple1417)",
            "sourceCommit": SOURCE_COMMIT,
            "license": "GPL-3.0 for bl2.parts-derived data compilation; numeric game facts extracted and re-schema'd",
            "generatedBy": "tools/generate_tps_gear_stats.py",
            "game": "TPS",
            "levelScaler": TPS_SCALER,
        },
        "weaponDefinitions": {},
        "weaponParts": {},
        "itemDefinitions": {},
        "itemParts": {},
    }
    report = {
        "slot_disagreements": Counter(),
        "item_slot_mismatches": [],
        "source_rows_not_in_dump": Counter(),
        "selection_reasons": Counter(),
        "bl2_fallback_paths": [],
        "unmarked_dup_last_paths": [],
    }

    def note_selection(path_lower, reason):
        report["selection_reasons"][reason] += 1
        if reason == "bl2-only-fallback":
            report["bl2_fallback_paths"].append(path_lower)
        elif reason == "unmarked-dup-last":
            report["unmarked_dup_last_paths"].append(path_lower)

    # --- weapons -----------------------------------------------------------
    for fname in WEAPON_FILES:
        data = load_yaml(source_dir / f"{fname}.yml")
        meta_defs = pick_tps_rows(data["meta"]["definitions"])
        top_defs = pick_tps_rows(data["definitions"])

        for path_lower in sorted(set(meta_defs) | set(top_defs)):
            dump_key = wt_ci.get(path_lower)
            if dump_key is None:
                report["source_rows_not_in_dump"][f"{fname}:definitions"] += 1
                continue
            meta, meta_reason = meta_defs.get(path_lower, ({}, None))
            top, top_reason = top_defs.get(path_lower, ({}, None))
            if top_reason:
                note_selection(path_lower, top_reason)
            if meta_reason and meta_reason != "unmarked-single":
                note_selection(path_lower, meta_reason)
            name = (clean_name_tps(top) or clean_name_tps(meta)
                    or weapon_types[dump_key].get("name") or dump_key)
            stats["weaponDefinitions"][dump_key] = {
                "name": name,
                "base": [bl2.convert_base_entry(b) for b in meta.get("base") or []],
                "grades": [bl2.convert_grade_entry(g) for g in meta.get("grades") or []],
                "bonuses": convert_effects_tps(top),
            }

        for category, slot in WEAPON_PART_CATEGORIES.items():
            for path_lower, (row, reason) in pick_tps_rows(
                    data.get(category) or []).items():
                dump_key = wp_ci.get(path_lower)
                if dump_key is None:
                    report["source_rows_not_in_dump"][f"{fname}:{category}"] += 1
                    continue
                note_selection(path_lower, reason)
                dump_type = weapon_parts_dump[dump_key].get("type")
                # Same slot rule as BL2: semantic category slot,
                # dump type authoritative for Accessory2. TPS
                # shotgun/sniper stocks dump as "Invalid" (BL2:
                # "11"); the category slot wins there too.
                part_slot = "Accessory2" if dump_type == "Accessory2" else slot
                if dump_type != part_slot:
                    report["slot_disagreements"][(slot, dump_type)] += 1
                stats["weaponParts"][dump_key] = {
                    "name": clean_name_tps(row),
                    "slot": part_slot,
                    "effects": convert_effects_tps(row),
                }

    # --- items (shields / grenades) ----------------------------------------
    for fname, kind in ITEM_FILES.items():
        data = load_yaml(source_dir / f"{fname}.yml")
        meta_defs = pick_tps_rows(data["meta"]["definitions"])
        top_defs = pick_tps_rows(data["definitions"])

        for path_lower in sorted(set(meta_defs) | set(top_defs)):
            dump_key = items_ci.get(path_lower)
            if dump_key is None or items_dump[dump_key].get("type") != kind:
                report["source_rows_not_in_dump"][f"{fname}:definitions"] += 1
                continue
            meta, meta_reason = meta_defs.get(path_lower, ({}, None))
            top, top_reason = top_defs.get(path_lower, ({}, None))
            if top_reason:
                note_selection(path_lower, top_reason)
            if meta_reason and meta_reason != "unmarked-single":
                note_selection(path_lower, meta_reason)
            base = [bl2.convert_base_entry(b) for b in meta.get("base") or []]
            bonuses = []
            for bonus in top.get("bonuses") or []:
                if bonus["type"] == "pre-add":
                    base.append(bl2.convert_base_entry(bonus))
                else:
                    bonuses.append(normalize_effect(bl2.convert_effect(bonus)))
            stats["itemDefinitions"][dump_key] = {
                "name": clean_name_tps(top) or clean_name_tps(meta) or dump_key,
                "kind": kind,
                "base": base,
                "grades": [bl2.convert_grade_entry(g) for g in meta.get("grades") or []],
                "bonuses": bonuses,
            }

        for category, slot in ITEM_PART_CATEGORIES.items():
            for path_lower, (row, reason) in pick_tps_rows(
                    data.get(category) or []).items():
                dump_key = ip_ci.get(path_lower)
                if dump_key is None:
                    report["source_rows_not_in_dump"][f"{fname}:{category}"] += 1
                    continue
                note_selection(path_lower, reason)
                dump_type = item_parts_dump[dump_key].get("type")
                if dump_type != slot:
                    report["item_slot_mismatches"].append(
                        (dump_key, category, dump_type))
                stats["itemParts"][dump_key] = {
                    "name": clean_name_tps(row),
                    "slot": dump_type,
                    "effects": convert_effects_tps(row),
                }

    return stats, report, {
        "weapon_types": weapon_types,
        "weapon_parts": weapon_parts_dump,
        "items": items_dump,
        "item_parts": item_parts_dump,
    }


# --------------------------------------------------------------------------
# Class-mod / Oz-kit fragment from the TPS obj dumps
# --------------------------------------------------------------------------

TPS_CHARACTERS = {
    "Gladiator": "Athena",
    "Enforcer": "Wilhelm",
    "Lawbringer": "Nisha",
    "Prototype": "Claptrap",
    "Doppel": "Jack",
    "Doppelganger": "Jack",
    "Baroness": "Aurelia",
}

TPS_ATTR_LABELS = dict(cmbl2.ATTR_LABELS)
TPS_ATTR_LABELS.update({
    "D_Attributes.DamageTypeModifers.InstigatedIceDamageModifier":
        "Cryo Damage",
    "D_Attributes.StatusEffectModifiers.InstigatedIceStatusChanceModifier":
        "Freeze Chance",
    "D_Attributes.DamageTypeModifers.InstigatedIceStatusChanceModifier":
        "Freeze Chance",
    "D_Attributes.OxygenResourcePool.OxygenMaxValue": "Oxygen Capacity",
    "D_Attributes.Movement.AirControl": "Air Control",
    "D_Attributes.Slam.Slam_FireDamage": "Slam Damage (Fire)",
    "D_Attributes.Slam.Slam_ShockDamage": "Slam Damage (Shock)",
    "D_Attributes.Slam.Slam_CorrosiveDamage": "Slam Damage (Corrosive)",
    "D_Attributes.Slam.Slam_CryoDamage": "Slam Damage (Cryo)",
    "D_Attributes.Slam.Slam_NormalDamage": "Slam Damage (Non-Elemental)",
})


def make_label_tps(attr, cons, allies, item_def):
    label = TPS_ATTR_LABELS.get(attr) or cmbl2.clean_segment(attr)
    if attr == "D_Attributes.Weapon.WeaponDamage":
        label = "Gun Damage"
    prefix = ""
    if cons:
        m = re.search(r"Weapon_Is_(\w+)$", cons)
        if m and m.group(1) in cmbl2.WEAPON_TYPE_LABELS:
            prefix = cmbl2.WEAPON_TYPE_LABELS[m.group(1)] + " "
        if "WeaponManufacturer" in cons and m:
            prefix = m.group(1) + " "
        if cons.endswith("Att_TeamConstraint") or allies:
            prefix = "Team " + prefix
        if cons.endswith("IsAirborne"):
            label = label + " (while airborne)"
    return (prefix + label).strip()


def character_of_tps(path, block):
    m = cmbl2.REQCLASS_RE.search(block)
    if m:
        return TPS_CHARACTERS.get(m.group(1).rsplit(".", 1)[-1])
    m = re.search(r"A_Item_(\w+)\.", path)
    if m:
        return TPS_CHARACTERS.get(m.group(1))
    return None


def read_tps_dump(ft_dir, name):
    return lzma.decompress((ft_dir / f"{name}.dump.xz").read_bytes()).decode(
        "utf-8", "replace")


def build_attr_constants_tps(ft_dir):
    text = read_tps_dump(ft_dir, "ConstantAttributeValueResolver")
    out = {}
    for path, block in cmbl2.parse_blocks(text).items():
        m = re.search(r"ConstantValue=([-\d.]+)", block)
        if m and ":ConstantAttributeValueResolver" in path:
            out[path.split(":ConstantAttributeValueResolver")[0]] = float(m.group(1))
    return out


def build_balance_constants_tps(ft_dir):
    text = read_tps_dump(ft_dir, "ConstantAttributeValueResolver")
    blocks = cmbl2.parse_blocks(text)
    wanted = {
        "universalBalanceScaler":
            "GD_Balance_HealthAndDamage.HealthAndDamage."
            "Att_UniversalBalanceScaler",
        "universalBalanceMultiplierHealthShields":
            "GD_Balance_HealthAndDamage.HealthAndDamage."
            "Att_UniversalBalanceMultiplier_HealthShields",
        "healthRegenerationScaler":
            "GD_Balance_HealthAndDamage.HealthAndDamage."
            "Att_HealthRegenerationFromItems_Scaler",
    }
    out = {}
    for key, attr in wanted.items():
        block = blocks.get(f"{attr}:ConstantAttributeValueResolver_0", "")
        m = re.search(r"ConstantValue=([-\d.]+)", block)
        out[key] = cmbl2.num(float(m.group(1))) if m else None
    return out


def kill_skill_base_seconds_tps(ft_dir):
    text = read_tps_dump(ft_dir, "GlobalsDefinition")
    block = cmbl2.parse_blocks(text).get("GD_Globals.General.Globals", "")
    m = re.search(r"KillSkillDurationsPerPlayers\(0\)="
                  r"\(Players=1,Duration=([-\d.]+)\)", block)
    return float(m.group(1)) if m else 7.0


def reachable_definitions_tps():
    balances = load_dump("Item Balance.json")
    items = load_dump("Items.json")
    reachable = set()
    for v in balances.values():
        if v.get("item"):
            reachable.add(v["item"])
        reachable.update(v.get("items") or [])
    cm = sorted(p for p in reachable
                if items.get(p, {}).get("type") in ("ClassMod", "CrossDLCClassMod"))
    oz = sorted(p for p in reachable
                if items.get(p, {}).get("type") == "Artifact")
    return cm, oz


def build_class_mods_tps(cm_blocks, wanted, warnings, attr_constants,
                         ksd_seconds):
    out = {}
    for path in sorted(wanted):
        block = cm_blocks[path]
        effects = cmbl2.parse_effects(block)
        upgrades = cmbl2.parse_upgrades(block)
        def_inc, def_act = {}, {}
        for u in upgrades:
            def_inc[u["slot"]] = def_inc.get(u["slot"], 0) + u["increase"]
            if u["activate"]:
                def_act[u["slot"]] = True

        skill_slots, stats_list, flats = [], [], []
        for e in effects:
            slot = e["slot"]
            if slot == "Flavor" or slot.endswith("_Offhand"):
                continue
            if "Offhand" in e["attr"] or "OffHand" in e["attr"]:
                continue
            if slot.startswith("Skill"):
                skill_slots.append({
                    "slot": cmbl2.SKILL_LETTERS[slot],
                    "skill": e["attr"],
                    "definitionIncrease": cmbl2.num(def_inc.get(slot, 0)),
                    "definitionActivated": bool(def_act.get(slot)),
                })
                continue
            if not def_act.get(slot):
                warnings.append(
                    f"{path}: slot {slot} has an effect but no activating "
                    "definition upgrade; excluded")
                continue
            init_name = (e["init"] or "").rsplit(".", 1)[-1]
            label = make_label_tps(e["attr"], e["cons"], e["allies"], path)
            def_fields = {
                "definitionIncrease": cmbl2.num(def_inc.get(slot, 0)),
                "definitionActivated": bool(def_act.get(slot)),
            }
            if init_name in cmbl2.INIT_NAMES:
                stats_list.append({
                    "slot": slot,
                    "attribute": e["attr"],
                    "label": label,
                    "init": cmbl2.INIT_NAMES[init_name],
                    "scale": cmbl2.num(e["scale"]),
                    "perGrade": cmbl2.num(e["pgc"] * e["pgscale"]),
                    **def_fields,
                })
            elif init_name in (cmbl2.HEALTH_INIT, cmbl2.REGEN_INIT):
                flats.append({
                    "slot": slot,
                    "attribute": e["attr"],
                    "label": label,
                    "kind": cmbl2.flat_kind(e["attr"]),
                    "scale": cmbl2.num(e["scale"]),
                    "perGrade": cmbl2.num(e["pgscale"]),
                    "base": cmbl2.num(e["bc"]),
                    "scalesWithLevel": True,
                    **def_fields,
                })
            else:
                base = attr_constants.get(e["battr"], e["bc"]) * e["scale"]
                per_grade = attr_constants.get(e["pgattr"], e["pgc"]) \
                    * e["pgscale"]
                kind = cmbl2.flat_kind(e["attr"])
                if kind == "killSkillDuration":
                    base *= ksd_seconds
                    per_grade *= ksd_seconds
                flats.append({
                    "slot": slot,
                    "attribute": e["attr"],
                    "label": label,
                    "kind": kind,
                    "scale": cmbl2.num(e["scale"]),
                    "perGrade": cmbl2.num(per_grade),
                    "base": cmbl2.num(base),
                    "scalesWithLevel": False,
                    **def_fields,
                })
        skill_slots.sort(key=lambda s: s["slot"])
        out[path] = {
            "character": character_of_tps(path, block),
            "skillSlots": skill_slots,
            "stats": stats_list,
            "flats": flats,
        }
    return out


def build_class_mod_parts_tps(part_blocks, warnings):
    # Same part families as BL2 (GD_Cork_ClassMods.Specialization /
    # StatPrimary / StatPrimary02 / StatPenalty); reuse BL2 logic.
    return cmbl2.build_class_mod_parts(part_blocks, warnings)


OZ_STRUCTURAL_SLOTS = {
    "FireIcon", "ShockIcon", "CorrosiveIcon", "IceIcon",
    "ExplosiveIcon", "Grade", "Slam",
}


def oz_effect_encoding(e, item_def):
    """BL2 relic fields + TPS extensions for one Oz-kit effect."""
    init_name = (e["init"] or "").rsplit(".", 1)[-1] or None
    label = make_label_tps(e["attr"], e["cons"], e["allies"], item_def)
    per_grade = cmbl2.num(e["pgc"] * e["pgscale"])
    ext = {
        "init": init_name,
        "modifierType": e["mt"],
        "constraint": e["cons"],
        "baseValueConstant": cmbl2.num(e["bc"]),
        "perGradeConstant": cmbl2.num(e["pgc"]),
        "perGradeScale": cmbl2.num(e["pgscale"]),
        "baseValueAttribute": e["battr"],
    }
    if init_name == "Init_ModifierBase_Linear":
        # MoonItemItemLevel-linear: bonus = scale*Level + perGrade*grade
        body = {"scaleConstant": cmbl2.num(e["scale"]),
                "perGrade": per_grade, "baseConstant": 1, "flat": False}
    elif init_name in cmbl2.INIT_NAMES:
        # Stat-init curve: bonus = Init(level)*scale + perGrade*grade.
        # `init` extension carries the curve name (Weak/Medium/...).
        ext["init"] = cmbl2.INIT_NAMES[init_name]
        body = {"scaleConstant": cmbl2.num(e["scale"]),
                "perGrade": per_grade, "baseConstant": 1, "flat": False}
    elif init_name and init_name.startswith("Init_PlayerSlamMaxDamage"):
        # Slam damage: player slam base damage at item level x scale.
        body = {"scaleConstant": cmbl2.num(e["scale"]),
                "perGrade": per_grade, "baseConstant": 1, "flat": False}
    elif init_name:
        # Kit-specific inits (Hyperventilator, Tranq, Moonlight Saga,
        # Springs oxygen, shield capacity, moon-item health regen):
        # raw constants preserved in extensions; BL2 fields carry the
        # linear reading as a fallback.
        body = {"scaleConstant": cmbl2.num(e["scale"]),
                "perGrade": per_grade,
                "baseConstant": cmbl2.num(e["bc"]), "flat": False}
    else:
        body = {"scaleConstant": 0, "perGrade": per_grade,
                "baseConstant": cmbl2.num(e["bc"] * e["scale"]),
                "flat": True}
    return {"slot": e["slot"], "attribute": e["attr"], "label": label,
            **body, **ext}


def build_oz_kits(art_blocks, wanted, warnings):
    out = {}
    skipped_structural = Counter()
    for path in sorted(wanted):
        block = art_blocks[path]
        effects = cmbl2.parse_effects(block)
        upgrades = cmbl2.parse_upgrades(block)
        def_act = sorted({u["slot"] for u in upgrades if u["activate"]})
        effs = []
        for e in effects:
            if e["slot"] in OZ_STRUCTURAL_SLOTS:
                skipped_structural[e["slot"]] += 1
                continue
            if "Offhand" in e["attr"] or "OffHand" in e["attr"]:
                continue
            effs.append(oz_effect_encoding(e, path))
        entry = {"effects": effs}
        def_act = [s for s in def_act if any(e["slot"] == s for e in effs)]
        if def_act:
            entry["definitionActivatedSlots"] = def_act
        out[path] = entry
    return out, skipped_structural


def generate_fragment(ft_dir):
    cm_blocks = {}
    cm_blocks.update(cmbl2.parse_blocks(read_tps_dump(ft_dir, "ClassModDefinition")))
    cm_blocks.update(cmbl2.parse_blocks(read_tps_dump(ft_dir, "CrossDLCClassModDefinition")))
    art_blocks = cmbl2.parse_blocks(read_tps_dump(ft_dir, "ArtifactDefinition"))
    cm_part_blocks = cmbl2.parse_blocks(read_tps_dump(ft_dir, "ClassModPartDefinition"))
    art_part_blocks = cmbl2.parse_blocks(read_tps_dump(ft_dir, "ArtifactPartDefinition"))

    cm_wanted, oz_wanted = reachable_definitions_tps()
    warnings = []
    cm_missing = [p for p in cm_wanted if p not in cm_blocks]
    oz_missing = [p for p in oz_wanted if p not in art_blocks]

    stat_def_inc = {}
    for p in cm_wanted:
        if p in cm_blocks:
            for u in cmbl2.parse_upgrades(cm_blocks[p]):
                stat_def_inc[(p, u["slot"])] = \
                    stat_def_inc.get((p, u["slot"]), 0) + u["increase"]

    class_mods = build_class_mods_tps(
        cm_blocks, [p for p in cm_wanted if p in cm_blocks], warnings,
        build_attr_constants_tps(ft_dir),
        kill_skill_base_seconds_tps(ft_dir))
    oz_kits, skipped_structural = build_oz_kits(
        art_blocks, [p for p in oz_wanted if p in art_blocks], warnings)

    fragment = {
        "classMods": class_mods,
        "classModParts": build_class_mod_parts_tps(cm_part_blocks, warnings),
        "relics": oz_kits,
        "relicEnableParts": cmbl2.build_relic_enable_parts(art_part_blocks),
        "gradeTables": {
            "relicGradeMin": 0,
            "relicGradeMax": 15,
            "classModItemGrade": [],
            "classModGradeNote": (
                "TPS: no level-to-grade table exists in "
                "ClassModBalanceDefinition or InventoryBalanceDefinition: "
                "class-mod grade is encoded entirely in parts "
                "(GD_Cork_ClassMods Spec/StatPrimary/StatPrimary02/"
                "StatPenalty GradeIncrease 0..5, Spec skill increases "
                "-3..6) plus definition AttributeSlotUpgrades. Skill "
                "per-grade increase is 0.34 on every TPS skill effect "
                "(verified across all 286 skill effects in the TPS "
                "ClassModDefinition dump), and the TPS "
                "Init_BaseSkillPointCalculation thresholds are the same "
                "50/38/25 as BL2. Stat parts never activate their slot; "
                "stat/flat activation comes from the definition "
                "(definitionActivated). Spec key presence is activation, "
                "including 0/-3 values; Spec_NoSkill emits {}."
            ),
            "skillPointCap": None,
            "combinationRule": (
                "gradeCount(slot) = AttributeSlotBaseGrade + sum of "
                "GradeIncrease over all AttributeSlotUpgrades for that "
                "slot (item definition + equipped parts) - 1, clamped at "
                "0 where the slot enforces MinimumGrade=0; the slot "
                "applies only if an upgrade with bActivateSlot=True "
                "targets it. Class mods (BaseGrade 1): gradeCount = "
                "definitionIncrease + partIncrease; stat bonus = "
                "Init(ItemLevel)*scale + perGrade*gradeCount (TPS has "
                "no overpower levels; ItemLevel caps at 70); skill "
                "points = floor(base(UnownedItemLevel) + "
                "0.34*gradeCount) with base 1/2/3/4 at levels "
                "<25/25/38/50. Oz kits (BaseGrade 0, schema section "
                "`relics`): gradeCount = Theta Upgrade_Grade index "
                "(0..15) for Attribute/Effect slots (definition +1 "
                "cancels the -1); Element slots are activated only by "
                "EnableSpecial Alpha parts and their effects carry "
                "perGrade 0 (slam damage scales with item level via "
                "Init_PlayerSlamMaxDamage, x1.0 elemental / x1.2 "
                "non-elemental); Oxygen gradeCount is always 0. Oz "
                "effect value by `init` extension: "
                "Init_ModifierBase_Linear -> scaleConstant*Level + "
                "perGrade*gradeCount; Weak/Medium/Strong (and "
                "Negative/AmmoRegen) -> stat-init curve at ItemLevel "
                "x scaleConstant + perGrade*gradeCount; "
                "Init_PlayerSlamMaxDamage -> player slam base damage "
                "at ItemLevel x scaleConstant; null init -> flat "
                "baseConstant + perGrade*gradeCount. Structural Oz "
                "slots (FireIcon/ShockIcon/CorrosiveIcon/IceIcon/"
                "ExplosiveIcon/Grade/Slam) are excluded from effects; "
                "raw constants for every kept effect are preserved in "
                "the baseValueConstant/perGradeConstant/perGradeScale "
                "extension fields. Level scaling everywhere uses the "
                "TPS universal balance scaler 1.10."
            ),
        },
        "balanceConstants": build_balance_constants_tps(ft_dir),
    }
    info = {
        "cm_wanted": cm_wanted, "oz_wanted": oz_wanted,
        "cm_missing": cm_missing, "oz_missing": oz_missing,
        "warnings": warnings, "stat_def_inc": stat_def_inc,
        "skipped_structural": skipped_structural,
    }
    return fragment, info


# --------------------------------------------------------------------------
# Cork remap + obj-dump supplement
#
# bl2.parts keys TPS-returning uniques under their BL2 paths
# (GD_Weap_Pistol.Barrel.Pistol_Barrel_Jakobs_Maggie) while the TPS
# dumps carry Cork-prefixed paths (GD_Cork_Weap_Pistol...). The remap
# pass joins those by Cork-normalized path, then by unique last
# segment. Parts with no bl2.parts row at all (glitch attachments,
# moonstone attachments, Boss Nova / Petunia uniques, the cryo-resist
# capacitor, four weapon types) are supplemented from the TPS obj
# dumps (WeaponPartDefinition / ShieldPartDefinition /
# GrenadeModPartDefinition / WeaponTypeDefinition), whose effect
# arrays convert 1:1 into the schema (calibrated against the mapped
# set in supplement(); see docs).
# --------------------------------------------------------------------------

_OBJ_BLOCK_RE = re.compile(
    r"\*\*\* Property dump for object '(\w+) ([^']+)' \*\*\*")
_OBJ_EFF_RE = re.compile(
    r"^(WeaponAttributeEffects|ExternalAttributeEffects|"
    r"ZoomWeaponAttributeEffects|ZoomExternalAttributeEffects|"
    r"ItemAttributeEffects)\(\d+\)=\(AttributeToModify=(?:\w+)'([^']+)',"
    r"ModifierType=(MT_\w+),BaseModifierValue=\(BaseValueConstant=([-\d.]+),"
    r"BaseValueAttribute=(?:\w+'([^']+)'|None),"
    r"InitializationDefinition=(?:\w+'([^']+)'|None),"
    r"BaseValueScaleConstant=([-\d.]+)\)\)")
_OBJ_UPG_RE = re.compile(
    r'^AttributeSlotUpgrades\(\d+\)=\(SlotName="([^"]+)",'
    r"GradeIncrease=(-?\d+),bActivateSlot=(\w+)\)")
_OBJ_SLOT_EFF_RE = re.compile(
    r'^AttributeSlotEffects\(\d+\)=\(SlotName="([^"]+)",bExternalSlot=\w+,'
    r"bRunEffectsAsSkill=\w+,AttributeToModify=(?:\w+)'([^']+)',"
    r"ConstraintAttribute=(?:\w+'([^']+)'|None),ModifierType=(MT_\w+),"
    r"BaseModifierValue=\(BaseValueConstant=([-\d.]+),"
    r"BaseValueAttribute=(?:\w+'([^']+)'|None),"
    r"InitializationDefinition=(?:\w+'([^']+)'|None),"
    r"BaseValueScaleConstant=([-\d.]+)\),"
    r"PerGradeUpgrade=\(BaseValueConstant=([-\d.]+),"
    r"BaseValueAttribute=(?:\w+'([^']+)'|None),"
    r"InitializationDefinition=(?:\w+'([^']+)'|None),"
    r"BaseValueScaleConstant=([-\d.]+)\)")
_OBJ_MT = {"MT_PreAdd": "pre-add", "MT_Scale": "scale",
           "MT_PostAdd": "post-add"}
_WEAPON_IS_MANU = {"HyperionOld": "Hyperion_Old", "OldHyperion": "Hyperion_Old"}


def _obj_blocks(ft_dir, name):
    text = read_tps_dump(ft_dir, name)
    parts = _OBJ_BLOCK_RE.split(text)
    return {parts[i + 1]: parts[i + 2] for i in range(1, len(parts), 3)}


def _beta_init_coefficients(ft_dir):
    """Init path -> beta coefficient for level-scaled inits.

    A beta init has ValueFormula Multiplier=(const), Level=(scaler
    attribute), Power=(level attribute), Offset=(const): its value is
    Multiplier * beta^level + Offset. The schema's levelScaled value
    is the beta coefficient (Offset must be 0; flagged otherwise).
    """
    coeffs = {}
    formula_re = re.compile(
        r"ValueFormula=\(bEnabled=True,"
        r"Multiplier=\(BaseValueConstant=([-\d.]+),"
        r"BaseValueAttribute=(?:\w+'([^']+)'|None),"
        r"InitializationDefinition=(?:\w+'[^']+'|None),"
        r"BaseValueScaleConstant=([-\d.]+)\),"
        r"Level=\(BaseValueConstant=([-\d.]+),"
        r"BaseValueAttribute=(?:\w+'([^']+)'|None),"
        r"InitializationDefinition=(?:\w+'[^']+'|None),"
        r"BaseValueScaleConstant=([-\d.]+)\),"
        r"Power=\(BaseValueConstant=([-\d.]+),"
        r"BaseValueAttribute=(?:\w+'([^']+)'|None),"
        r"InitializationDefinition=(?:\w+'[^']+'|None),"
        r"BaseValueScaleConstant=([-\d.]+)\),"
        r"Offset=\(BaseValueConstant=([-\d.]+),")
    for path, block in _obj_blocks(ft_dir, "AttributeInitializationDefinition").items():
        m = formula_re.search(block)
        if not m:
            continue
        (mult_bc, mult_attr, mult_scale, _lvl_bc, lvl_attr, _lvl_scale,
         _pow_bc, pow_attr, _pow_scale, offset_bc) = m.groups()
        if (lvl_attr and lvl_attr.endswith("Att_UniversalBalanceScaler")
                and pow_attr and "Level" in pow_attr and not mult_attr):
            coeffs[path] = (float(mult_bc) * float(mult_scale),
                            float(offset_bc))
    return coeffs


def _num(value):
    value = float(value)
    return int(value) if value == int(value) else round(value, 6)


def _schema_effect(attribute, slot, etype, value, level_scaled=False,
                   post_init=False, restrict_manu=None, restrict_zoom=False):
    return {
        "attribute": attribute,
        "levelScaled": bool(level_scaled),
        "postInit": bool(post_init),
        "restrictManu": restrict_manu,
        "restrictZoom": bool(restrict_zoom),
        "slot": slot,
        "type": etype,
        "value": _num(value),
    }


def _obj_value(bc, battr, init, scale, beta_coeffs, flags):
    """Convert an obj BaseValue tuple to (value, levelScaled, restrictManu)."""
    bc, scale = float(bc), float(scale)
    if init:
        if init in beta_coeffs:
            coeff, offset = beta_coeffs[init]
            if offset:
                flags.append(f"beta init with nonzero offset: {init}")
            return coeff * scale, True, None
        flags.append(f"non-beta init in supplement: {init}")
        return bc * scale, False, None
    if battr:
        # Willow semantics (calibrated vs yml): with a
        # BaseValueAttribute present the value is attribute * scale
        # and BaseValueConstant is ignored (grips carry bc=0,
        # laser barrels bc=1, both yield scale when the flag is on).
        manu = re.search(r"Weapon_Is_(\w+)$", battr)
        if manu:
            name = _WEAPON_IS_MANU.get(manu.group(1), manu.group(1))
            return scale, False, name
        flags.append(
            f"attribute-driven value (per-unit coefficient kept): {battr}")
        return scale, False, None
    return bc * scale, False, None


def _obj_part_effects(block, beta_coeffs, flags, item_effects=False):
    effects = []
    for line in block.splitlines():
        s = line.strip()
        m = _OBJ_UPG_RE.match(s)
        if m:
            slot, inc, act = m.groups()
            if int(inc) != 0 or act == "True":
                effects.append(_schema_effect(None, slot, "grade", int(inc)))
            continue
        m = _OBJ_EFF_RE.match(s)
        if not m:
            continue
        arr, attr, mt, bc, battr, init, scale = m.groups()
        if arr == "ItemAttributeEffects":
            if not item_effects or attr.endswith("SlotGradeMinusRarity"):
                continue
        value, level_scaled, manu = _obj_value(
            bc, battr, init, scale, beta_coeffs, flags)
        if value == 0:
            continue
        effects.append(_schema_effect(
            attr, None, _OBJ_MT[mt], value, level_scaled,
            restrict_manu=manu, restrict_zoom=arr.startswith("Zoom")))
    return effects


def _clean_segment(segment):
    for prefix in ("Glitch_Attachment_", "Moonstone_Attachment_"):
        if segment.startswith(prefix):
            segment = segment[len(prefix):]
            if prefix.startswith("Glitch"):
                return f"Glitch Attachment {segment}"
            break
    spaced = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", segment)
    return spaced.replace("_", " ").strip()


def _obj_title_name(block, name_blocks):
    m = re.search(r"TitleList\(\d+\)=(?:\w+)'([^']+)'", block)
    if m and m.group(1) in name_blocks:
        pm = re.search(r"^  PartName=(.+)$", name_blocks[m.group(1)],
                       re.MULTILINE)
        if pm:
            return pm.group(1).strip()
    return None


_WD_SCALARS = [
    ("WeaponBurstInterval", "BurstInterval"),
    ("WeaponBurstShotAccuracyImpulseScale", "BurstShotAccuracyImpulseScale"),
    ("WeaponClipSize", "ClipSize"),
    ("WeaponFireInterval", "FireRate"),
    ("WeaponPerShotAccuracyImpulse", "PerShotAccuracyImpulse"),
    ("WeaponProjectilesPerShot", "ProjectilesPerShot"),
    ("WeaponReloadSpeed", "ReloadTime"),
    ("WeaponShotCost", "ShotCost"),
    ("WeaponSpread", "Spread"),
    ("WeaponZoomEndFOV", "ZoomedEndFOV"),
]


def _obj_weapon_definition(block, beta_coeffs, flags):
    def scalar(prop):
        m = re.search(rf"^  {prop}=([-\d.]+)", block, re.MULTILINE)
        return float(m.group(1)) if m else None

    def base_tuple(prop):
        m = re.search(
            rf"^  {prop}=\(BaseValueConstant=([-\d.]+),"
            r"BaseValueAttribute=(?:\w+'([^']+)'|None),"
            r"InitializationDefinition=(?:\w+'([^']+)'|None),"
            r"BaseValueScaleConstant=([-\d.]+)\)", block, re.MULTILINE)
        return m.groups() if m else None

    base = []
    for attr_name, prop in _WD_SCALARS:
        value = scalar(prop)
        if value is None:
            flags.append(f"WD scalar missing: {prop}")
            continue
        base.append({"attribute": f"D_Attributes.Weapon.{attr_name}",
                     "levelScaled": False, "value": _num(value)})
    for attr_name, prop in (("WeaponDamage", "InstantHitDamage"),
                            ("WeaponStatusEffectDamage", "StatusEffectDamage"),
                            ("WeaponBaseStatusEffectChanceModifier",
                             "BaseStatusEffectChanceModifier")):
        tup = base_tuple(prop)
        if tup is None:
            flags.append(f"WD base tuple missing: {prop}")
            continue
        value, level_scaled, _manu = _obj_value(*tup, beta_coeffs, flags)
        base.append({"attribute": f"D_Attributes.Weapon.{attr_name}",
                     "levelScaled": level_scaled, "value": _num(value)})

    grades = []
    for line in block.splitlines():
        m = _OBJ_SLOT_EFF_RE.match(line.strip())
        if not m:
            continue
        (slot, attr, constraint, mt, b_bc, b_battr, b_init, b_scale,
         p_bc, p_battr, p_init, p_scale) = m.groups()
        base_v, base_ls, _ = _obj_value(b_bc, b_battr, b_init, b_scale,
                                        beta_coeffs, flags)
        per_v, per_ls, _ = _obj_value(p_bc, p_battr, p_init, p_scale,
                                      beta_coeffs, flags)
        grades.append({
            "attribute": attr,
            "base": _num(base_v),
            "constraint": constraint,
            "levelScaled": bool(base_ls or per_ls),
            "perGrade": _num(per_v),
            "shieldLevelOffset": None,
            "slot": slot,
            "type": _OBJ_MT[mt],
        })

    bonuses = []
    for line in block.splitlines():
        m = _OBJ_EFF_RE.match(line.strip())
        if m and m.group(1) != "ItemAttributeEffects":
            arr, attr, mt, bc, battr, init, scale = m.groups()
            value, level_scaled, manu = _obj_value(
                bc, battr, init, scale, beta_coeffs, flags)
            if value == 0 and not battr and not init:
                continue
            bonuses.append(_schema_effect(
                attr, None, _OBJ_MT[mt], value, level_scaled,
                restrict_manu=manu, restrict_zoom=arr.startswith("Zoom")))
    return base, grades, bonuses


def _cork_norm(path_lower):
    return ("gd_" + path_lower[8:]) if path_lower.startswith("gd_cork_") \
        else path_lower


def supplement(stats, report, dumps, source_dir, ft_dir):
    """Cork remap + obj-dump supplement. Returns validation lines."""
    lines = []
    flags = []
    beta_coeffs = _beta_init_coefficients(ft_dir)
    wpd = _obj_blocks(ft_dir, "WeaponPartDefinition")
    wnpd = _obj_blocks(ft_dir, "WeaponNamePartDefinition")
    spd = _obj_blocks(ft_dir, "ShieldPartDefinition")
    gpd = _obj_blocks(ft_dir, "GrenadeModPartDefinition")
    wtd = _obj_blocks(ft_dir, "WeaponTypeDefinition")

    # ---- converter calibration on the mapped set ----------------------
    def eff_key(e):
        return (e["attribute"], e["slot"], e["type"],
                round(float(e["value"]), 4), bool(e["levelScaled"]),
                bool(e["restrictZoom"]))

    def comparable(effects):
        # Exclude bl2.parts curation the obj dump cannot express:
        # postInit firing-mode effects (Fibber) and grade-0 slot
        # activations (kept or dropped per conversion base).
        return Counter(eff_key(e) for e in effects
                       if not e.get("postInit")
                       and not (e["type"] == "grade" and e["value"] == 0))

    wp_exact = wp_total = 0
    for path, entry in stats["weaponParts"].items():
        if path not in wpd:
            continue
        wp_total += 1
        obj = comparable(_obj_part_effects(wpd[path], beta_coeffs, flags))
        yml = comparable(entry.get("effects") or [])
        if obj == yml:
            wp_exact += 1
    lines.append(
        f"| Obj-dump weapon-part converter vs bl2.parts (mapped set, "
        f"ignoring postInit/restrictManu/grade-0-activation curation) | "
        f"{wp_exact}/{wp_total} exact | all | "
        f"{'PASS' if wp_exact == wp_total else 'INFO'} |")

    wd_exact = wd_total = 0
    for path, entry in stats["weaponDefinitions"].items():
        if path not in wtd:
            continue
        wd_total += 1
        base, grades, bonuses = _obj_weapon_definition(
            wtd[path], beta_coeffs, flags)

        def canon(rows):
            return sorted(json.dumps(r, sort_keys=True) for r in rows)

        if (canon(base) == canon(entry["base"])
                and canon(grades) == canon(entry["grades"])
                and Counter(eff_key(e) for e in bonuses)
                == Counter(eff_key(e) for e in entry["bonuses"])):
            wd_exact += 1
    lines.append(
        f"| Obj-dump weapon-definition converter vs bl2.parts (mapped "
        f"set) | {wd_exact}/{wd_total} exact | all | "
        f"{'PASS' if wd_exact == wd_total else 'INFO'} |")

    ip_exact = ip_total = 0
    for path, entry in stats["itemParts"].items():
        block = spd.get(path) or gpd.get(path)
        if block is None:
            continue
        ip_total += 1
        obj = comparable(_obj_part_effects(
            block, beta_coeffs, flags, item_effects=True))
        yml = comparable(entry.get("effects") or [])
        if obj == yml:
            ip_exact += 1
    lines.append(
        f"| Obj-dump item-part converter vs bl2.parts (mapped shield/"
        f"grenade parts) | {ip_exact}/{ip_total} exact | all | "
        f"{'PASS' if ip_exact == ip_total else 'INFO'} |")

    # ---- Cork remap ----------------------------------------------------
    remaps = []

    def remap_pool(entries):
        by_norm, by_seg = {}, {}
        for path_lower, payload in entries:
            by_norm.setdefault(_cork_norm(path_lower), []).append(
                (path_lower, payload))
            by_seg.setdefault(path_lower.rsplit(".", 1)[-1], []).append(
                (path_lower, payload))
        return by_norm, by_seg

    def pick_remap(dump_key, by_norm, by_seg):
        norm_hits = by_norm.get(_cork_norm(dump_key.lower()), [])
        if len(norm_hits) == 1:
            return norm_hits[0]
        seg_hits = by_seg.get(dump_key.lower().rsplit(".", 1)[-1], [])
        if len(seg_hits) == 1:
            return seg_hits[0]
        if seg_hits:
            sigs = {repr(p) for _p, p in seg_hits}
            if len(sigs) == 1:
                return seg_hits[0]
        return None

    wp_pool = []
    for fname in WEAPON_FILES:
        data = load_yaml(source_dir / f"{fname}.yml")
        for category, slot in WEAPON_PART_CATEGORIES.items():
            for path_lower, (row, _reason) in pick_tps_rows(
                    data.get(category) or []).items():
                if path_lower not in {k.lower() for k in dumps["weapon_parts"]}:
                    wp_pool.append((path_lower, (row, slot)))
    by_norm, by_seg = remap_pool(wp_pool)
    for dump_key in sorted(set(dumps["weapon_parts"])
                           - set(stats["weaponParts"])):
        hit = pick_remap(dump_key, by_norm, by_seg)
        if not hit:
            continue
        _src, (row, slot) = hit
        dump_type = dumps["weapon_parts"][dump_key].get("type")
        stats["weaponParts"][dump_key] = {
            "name": clean_name_tps(row),
            "slot": "Accessory2" if dump_type == "Accessory2" else slot,
            "effects": convert_effects_tps(row),
        }
        remaps.append((dump_key, _src))

    ip_pool = []
    for fname in ITEM_FILES:
        data = load_yaml(source_dir / f"{fname}.yml")
        for category in ITEM_PART_CATEGORIES:
            for path_lower, (row, _reason) in pick_tps_rows(
                    data.get(category) or []).items():
                if path_lower not in {k.lower() for k in dumps["item_parts"]}:
                    ip_pool.append((path_lower, row))
    by_norm, by_seg = remap_pool(ip_pool)
    for dump_key in sorted(set(dumps["item_parts"])
                           - set(stats["itemParts"])):
        hit = pick_remap(dump_key, by_norm, by_seg)
        if not hit:
            continue
        _src, row = hit
        stats["itemParts"][dump_key] = {
            "name": clean_name_tps(row),
            "slot": dumps["item_parts"][dump_key].get("type"),
            "effects": convert_effects_tps(row),
        }
        remaps.append((dump_key, _src))

    id_pool = []
    for fname, kind in ITEM_FILES.items():
        data = load_yaml(source_dir / f"{fname}.yml")
        meta_defs = pick_tps_rows(data["meta"]["definitions"])
        top_defs = pick_tps_rows(data["definitions"])
        for path_lower in sorted(set(meta_defs) | set(top_defs)):
            if path_lower not in {k.lower() for k in dumps["items"]}:
                id_pool.append((path_lower,
                                (meta_defs.get(path_lower, ({}, None))[0],
                                 top_defs.get(path_lower, ({}, None))[0],
                                 kind)))
    by_norm, by_seg = remap_pool(id_pool)
    id_wanted = {k for k, v in dumps["items"].items()
                 if v.get("type") in ("Shield", "GrenadeMod")}
    for dump_key in sorted(id_wanted - set(stats["itemDefinitions"])):
        hit = pick_remap(dump_key, by_norm, by_seg)
        if not hit:
            continue
        _src, (meta, top, kind) = hit
        base = [bl2.convert_base_entry(b) for b in meta.get("base") or []]
        bonuses = []
        for bonus in top.get("bonuses") or []:
            if bonus["type"] == "pre-add":
                base.append(bl2.convert_base_entry(bonus))
            else:
                bonuses.append(normalize_effect(bl2.convert_effect(bonus)))
        stats["itemDefinitions"][dump_key] = {
            "name": clean_name_tps(top) or clean_name_tps(meta) or dump_key,
            "kind": kind,
            "base": base,
            "grades": [bl2.convert_grade_entry(g)
                       for g in meta.get("grades") or []],
            "bonuses": bonuses,
        }
        remaps.append((dump_key, _src))

    # ---- obj-dump supplement -------------------------------------------
    supplemented = []
    for dump_key in sorted(set(dumps["weapon_parts"])
                           - set(stats["weaponParts"])):
        block = wpd.get(dump_key)
        if block is None:
            continue
        dump_type = dumps["weapon_parts"][dump_key].get("type")
        slot = dump_type
        if slot == "Invalid":
            slot = "Stock" if "Stock" in dump_key else dump_type
        name = _obj_title_name(block, wnpd) or _clean_segment(
            dump_key.rsplit(".", 1)[-1])
        stats["weaponParts"][dump_key] = {
            "name": name,
            "slot": slot,
            "effects": _obj_part_effects(block, beta_coeffs, flags),
        }
        supplemented.append(dump_key)

    for dump_key in sorted(set(dumps["item_parts"])
                           - set(stats["itemParts"])):
        block = spd.get(dump_key) or gpd.get(dump_key)
        if block is None:
            continue
        segment = dump_key.rsplit(".", 1)[-1]
        name = _clean_segment(segment)
        if segment.endswith("IceRes"):
            name = "Maliwan (Cryo)"
        stats["itemParts"][dump_key] = {
            "name": name,
            "slot": dumps["item_parts"][dump_key].get("type"),
            "effects": _obj_part_effects(block, beta_coeffs, flags,
                                         item_effects=True),
        }
        supplemented.append(dump_key)

    enemy_markers = ("Turret", "JetFighter", "BotGun", "Powersuit",
                     "Knuckle")
    wd_supplemented, wd_skipped_enemy = [], []
    for dump_key in sorted(set(dumps["weapon_types"])
                           - set(stats["weaponDefinitions"])):
        if any(m in dump_key for m in enemy_markers):
            wd_skipped_enemy.append(dump_key)
            continue
        block = wtd.get(dump_key)
        if block is None:
            continue
        base, grades, bonuses = _obj_weapon_definition(
            block, beta_coeffs, flags)
        stats["weaponDefinitions"][dump_key] = {
            "name": dumps["weapon_types"][dump_key].get("name")
                    or _clean_segment(dump_key.rsplit(".", 1)[-1]),
            "base": base,
            "grades": grades,
            "bonuses": bonuses,
        }
        wd_supplemented.append(dump_key)

    report["cork_remaps"] = remaps
    report["obj_supplemented"] = supplemented
    report["wd_supplemented"] = wd_supplemented
    report["wd_skipped_enemy"] = wd_skipped_enemy
    report["supplement_flags"] = sorted(set(flags))
    stats["metadata"]["supplements"] = {
        "corkRemaps": len(remaps),
        "objDumpParts": len(supplemented),
        "objDumpWeaponDefinitions": len(wd_supplemented),
        "enemyWeaponTypesSkipped": wd_skipped_enemy,
        "rules": (
            "Cork remap: bl2.parts rows keyed under BL2 paths joined to "
            "Cork-prefixed TPS dump paths by normalized path, then "
            "unique last segment. Obj supplement: parts/definitions "
            "with no bl2.parts row converted from TPS obj dumps "
            "(WeaponAttributeEffects/External/Zoom arrays -> direct "
            "effects, AttributeSlotUpgrades -> grade effects kept when "
            "nonzero or slot-activating, Weapon_Is_* attribute values "
            "-> restrictManu, beta inits -> levelScaled coefficient, "
            "ItemAttributeEffects SlotGradeMinusRarity duplicates "
            "dropped). Converters calibrated against the mapped set; "
            "see docs validation table."
        ),
    }
    return lines


# --------------------------------------------------------------------------
# Stat math validation (TPS scaler)
# --------------------------------------------------------------------------

def beta_tps(effective_level):
    return TPS_SCALER ** effective_level


def _collect_tps(definition, parts, effective_level, manufacturer, zoom,
                 post_init_pass):
    b = beta_tps(effective_level)
    grade_totals = defaultdict(float)
    direct = defaultdict(list)

    def feed(effect):
        if effect["postInit"] != post_init_pass:
            return
        if not bl2._applies(effect, manufacturer, zoom):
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
            base_values[entry["attribute"]] += \
                entry["value"] * (b if entry["levelScaled"] else 1)
    for attribute in set(base_values) | set(direct):
        pre = sum(v for t, v in direct[attribute] if t == "pre-add")
        pos = sum(v for t, v in direct[attribute] if t == "scale" and v > 0)
        neg = sum(v for t, v in direct[attribute] if t == "scale" and v < 0)
        post = sum(v for t, v in direct[attribute] if t == "post-add")
        out[attribute] = (base_values[attribute], pre, pos, neg, post)
    return out


def compute_attribute_tps(definition, parts, attribute, effective_level,
                          manufacturer=None, zoom=False):
    first = _collect_tps(definition, parts, effective_level, manufacturer,
                         zoom, False)
    base, pre, pos, neg, post = first.get(attribute, (0.0, 0.0, 0.0, 0.0, 0.0))
    value = (base + pre) * (1 + pos) / (1 - neg) + post
    second = _collect_tps(definition, parts, effective_level, manufacturer,
                          zoom, True)
    if attribute in second:
        _, pre2, pos2, neg2, post2 = second[attribute]
        value = (value + pre2) * (1 + pos2) / (1 - neg2) + post2
    return value


WD = bl2.WD


def validate(stats, fragment, frag_info):
    lines = []
    ok = True

    def check(label, computed, expected, tol=0.51):
        nonlocal ok
        passed = abs(computed - expected) <= tol
        ok = ok and passed
        lines.append(
            f"| {label} | {computed:,.2f} | {expected:,} | "
            f"{'PASS' if passed else 'FAIL'} |")
        return computed

    def base_value(definition, attribute):
        return sum(e["value"] for e in definition.get("base") or []
                   if e["attribute"] == attribute)

    dahl = stats["weaponDefinitions"]["GD_Weap_Pistol.A_Weapons.WeaponType_Dahl_Pistol"]
    dahl_base = base_value(dahl, WD)
    for level in (1, 50, 70):
        check(f"Dahl pistol base damage, level {level} (beta 1.10)",
              compute_attribute_tps(dahl, [], WD, level),
              dahl_base * beta_tps(level))

    laser = stats["weaponDefinitions"]["GD_Cork_Weap_Lasers.A_Weapons.WT_Dahl_Laser"]
    laser_base = base_value(laser, WD)
    check("Dahl laser base damage, level 70 (beta 1.10)",
          compute_attribute_tps(laser, [], WD, 70),
          laser_base * beta_tps(70))

    # Cryo element part: -0.2 damage scale divides by 1.2 (TPS cryo
    # replaces BL2 slag; same -0.2 scale in source).
    cryo = stats["weaponParts"]["GD_Weap_Pistol.elemental.Pistol_Elemental_Ice"]
    dmg_plain = compute_attribute_tps(dahl, [], WD, 70)
    dmg_cryo = compute_attribute_tps(dahl, [cryo], WD, 70)
    check("Cryo pistol damage = plain / 1.2, level 70",
          dmg_cryo, dmg_plain / 1.2, tol=1.0)

    shield = stats["itemDefinitions"]["GD_Shields.A_Item.Shield_Standard"]
    cap_attr = "D_Attributes.ShieldResourcePool.ShieldMaxValue"
    cap_base = base_value(shield, cap_attr)
    cap = compute_attribute_tps(shield, [], cap_attr, 70)
    lines.append(
        f"| Standard shield base capacity, level 70 (smoke) | {cap:,.2f} | "
        f"{cap_base:g} x beta(70) = {cap_base * beta_tps(70):,.2f} | INFO |")

    # Class-mod fragment cross-check (same pattern as BL2): fragment
    # definitionIncrease/definitionActivated must match the dumps.
    mismatches = []
    for path, cm in fragment["classMods"].items():
        for entry in cm["stats"] + cm["flats"]:
            want_inc = frag_info["stat_def_inc"].get((path, entry["slot"]), 0)
            if entry["definitionIncrease"] != want_inc:
                mismatches.append((path, entry["slot"]))
            if entry["definitionActivated"] is not True:
                mismatches.append((path, entry["slot"] + ":not-activated"))
    cm_ok = not mismatches
    ok = ok and cm_ok
    lines.append(
        f"| Class-mod definitionIncrease/definitionActivated match TPS "
        f"dumps on every stat/flat | {len(mismatches)} mismatches | 0 | "
        f"{'PASS' if cm_ok else 'FAIL'} |")

    # Skill points: Celestial (legendary) CMs carry definitionIncrease
    # 3 on skill slots; with a 0-increase spec part at level 50 that
    # is floor(4 + 0.34*3) = +5 (TPS Celestial cards show +5).
    celestial = None
    for path, cm in fragment["classMods"].items():
        if "Celestial" in path and cm["skillSlots"]:
            celestial = (path, cm)
            break
    if celestial:
        path, cm = celestial
        g = cm["skillSlots"][0]["definitionIncrease"]
        pts = math.floor(cmbl2.skill_base(50) + 0.34 * max(0, g))
        passed = pts == 5
        ok = ok and passed
        lines.append(
            f"| Celestial skill points at level 50 ({path.rsplit('.', 1)[-1]}, "
            f"grade {g:g}) | +{pts} | +5 | {'PASS' if passed else 'FAIL'} |")

    # Oz kit smoke: Acrobat airborne melee (Strong init) at L70,
    # grade 15: Init(70)*scale + perGrade*15.
    acrobat = fragment["relics"]["GD_MoonItems.A_Item.MoonItem_Acrobat"]
    melee = next(e for e in acrobat["effects"] if e["slot"] == "Attribute2")
    val = cmbl2.init_value(melee["init"], 70) * melee["scaleConstant"] \
        + melee["perGrade"] * 15
    lines.append(
        f"| Acrobat Oz kit airborne melee, L70 grade 15 (smoke) | "
        f"{val * 100:.1f}% | Init {melee['init']}(70) x "
        f"{melee['scaleConstant']:g} + {melee['perGrade']:g} x 15 | INFO |")

    return ok, lines


# --------------------------------------------------------------------------
# Coverage + docs
# --------------------------------------------------------------------------

def coverage(stats, dumps):
    wt, wp, it, ip = (dumps["weapon_types"], dumps["weapon_parts"],
                      dumps["items"], dumps["item_parts"])
    unmapped_wd = sorted(set(wt) - set(stats["weaponDefinitions"]))
    unmapped_wp = sorted(set(wp) - set(stats["weaponParts"]))
    shield_ids = {k for k, v in it.items() if v.get("type") == "Shield"}
    grenade_ids = {k for k, v in it.items() if v.get("type") == "GrenadeMod"}
    unmapped_id = sorted((shield_ids | grenade_ids) - set(stats["itemDefinitions"]))
    unmapped_ip = sorted(set(ip) - set(stats["itemParts"]))
    empty_wp = sum(1 for p in stats["weaponParts"].values() if not p["effects"])
    empty_ip = sum(1 for p in stats["itemParts"].values() if not p["effects"])
    with_eff_wp = sum(1 for p in stats["weaponParts"].values() if p["effects"])
    with_eff_ip = sum(1 for p in stats["itemParts"].values() if p["effects"])
    return {
        "weapon_definitions": (len(stats["weaponDefinitions"]), len(wt), unmapped_wd),
        "weapon_parts": (len(stats["weaponParts"]), len(wp), unmapped_wp),
        "item_definitions": (len(stats["itemDefinitions"]),
                             len(shield_ids) + len(grenade_ids), unmapped_id),
        "shields": (sum(1 for k in stats["itemDefinitions"] if k in shield_ids),
                    len(shield_ids)),
        "grenades": (sum(1 for k in stats["itemDefinitions"] if k in grenade_ids),
                     len(grenade_ids)),
        "item_parts": (len(stats["itemParts"]), len(ip), unmapped_ip),
        "empty_weapon_parts": empty_wp,
        "empty_item_parts": empty_ip,
        "with_effects_weapon_parts": with_eff_wp,
        "with_effects_item_parts": with_eff_ip,
        "unmapped_wp_by_type": Counter(wp[p].get("type") for p in unmapped_wp),
        "unmapped_ip_by_type": Counter(ip[p].get("type") for p in unmapped_ip),
    }


def write_docs(stats, report, cov, dumps, val_lines, fragment, frag_info):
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
    reasons = "\n".join(
        f"| {k} | {n} |" for k, n in sorted(report["selection_reasons"].items())
    )
    fallback = sorted(set(report["bl2_fallback_paths"]))
    dup_last = sorted(set(report["unmarked_dup_last_paths"]))
    bc = fragment["balanceConstants"]

    doc = f"""# TPS Gear Stat Data — Provenance, Schema, Coverage, Validation

Generated by `tools/generate_tps_gear_stats.py`. Do not hand-edit the
numbers in `Tps/GearStats.json`; regenerate instead. This is the
Pre-Sequel counterpart of `docs/gear-stat-data.md` (BL2); the schema
is the same unless a divergence is documented below.

## Provenance

- **Source (weapons/shields/grenades):** bl2.parts (apple1417),
  `_data/*.yml` only, commit `{SOURCE_COMMIT}`, parsed with PyYAML
  `safe_load`. `lasers.yml` is included (it is TPS-only).
- **Source (class mods / Oz kits):** TPS obj dumps (ft-explorer TPS
  dumps: ClassModDefinition, CrossDLCClassModDefinition,
  ClassModPartDefinition, ArtifactDefinition, ArtifactPartDefinition,
  ConstantAttributeValueResolver, GlobalsDefinition), numbers only —
  the TPS analogue of the BL2 `cm_relic_fragment.json` pipeline.
- **Join target:** this fork's TPS GameInfo dumps (`Tps/Dumps/`:
  Weapon Types, Weapon Parts, Items, Item Parts, Item Balance),
  keyed by asset path. The join is case-insensitive; output keys use
  the TPS dump's exact casing (TPS dump keys mix `gd_cork_...` and
  `GD_Cork_...`; the C# loader's dictionaries are Ordinal).
- **Output:** `projects/Gibbed.Borderlands2.GameInfo/Resources/Tps/GearStats.json`.
- **Licensing:** as BL2 — bl2.parts-derived compilation GPL-3.0 with
  attribution, segregated from the zlib editor code; obj-dump-derived
  sections are numeric game facts re-schema'd. Borderlands: The
  Pre-Sequel is a Gearbox/2K property; non-commercial fan tool.

## TPS row selection (divergence 1)

bl2.parts mixes BL2 and TPS rows. Selection per path: TPS-marked row
wins (`_original.game == TPS` or a `(TPS)` name); unmarked duplicate
paths keep the LAST row (TPS twin follows the BL2 row in source
order — Transformer/Kala, Neogenator/Reogenator, Bouncing
Bonny/Bazza, Conference Call/Viral Marketer, Volcano/Magma);
BL2-marked-only rows whose path exists in the TPS dumps are kept as
shared-path fallbacks (bl2.parts splits a path when numbers differ,
so an unsplit shared path carries one number set). Weapon meta
definitions (base/grades) have no per-game variants in the source
and are shared; shield meta definitions do (Amp/Turtle/Chimera
grade tables gain a TPS conversion) and the TPS row is selected.

| Selection reason | Rows kept |
|---|---|
{reasons}

Shared-path BL2 fallbacks ({len(fallback)}): {', '.join(f'`{p}`' for p in fallback) if fallback else 'none'}.

Unmarked-duplicate TPS twins kept ({len(dup_last)}): {', '.join(f'`{p}`' for p in dup_last) if dup_last else 'none'}.

## Schema divergences

- **Level scaler 1.10** (BL2: 1.13): TPS
  `Att_UniversalBalanceScaler` is 1.10 and
  `Att_UniversalBalanceMultiplier_HealthShields` is 82 (BL2: 80),
  read from the TPS resolver dump into `balanceConstants`.
  `levelScaled` effects must be scaled by 1.10^level for TPS
  (`metadata.levelScaler`). TPS has no overpower levels; item
  level caps at 70.
- **restrictManu normalization:** source `"Old Hyperion"` becomes
  `"Hyperion_Old"` (manufacturer asset last segment). `"Bandit"`
  stays `"Bandit"` (asset segment); TPS presentation calls that
  manufacturer Scav — description text should map it.
- **Lasers:** weapon definitions/parts from `lasers.yml`; grade
  slots include `ContinuousDamageScaleMax` (and hidden
  ContinuousDamage regen slots in source meta). Laser elemental
  parts carry no bonuses in the source (`"effects": []`).
- **Cryo:** TPS elemental parts are `*_Elemental_Ice` ("Cryo")
  with the same -0.2 damage scale as BL2 slag; slag parts do not
  exist in the TPS dumps and fall out of the join. Grenade grade
  slots include `IsIce` / `StatusEffect*_Ice`; shield grade slots
  include `IceResist`. Slag grade conversions survive only where a
  shared grenade definition carries them; no TPS part feeds them.
- **Slots:** TPS shotgun/sniper stocks dump as type `"Invalid"`
  (BL2: `"11"`); the semantic category slot wins, as in BL2.
  `Accessory2` is common in TPS (glitch attachments and second
  accessories); dump type remains authoritative for it.
- **Class mods:** same schema as BL2. Characters: Athena
  (Gladiator), Wilhelm (Enforcer), Nisha (Lawbringer), Claptrap
  (Prototype), Jack (Doppel), Aurelia (Baroness). Skill per-grade
  increase is 0.34 on all 286 TPS skill effects; skill-point
  thresholds 50/38/25 match BL2. Kill-skill solo base duration is
  7s, as BL2.
- **Oz kits** occupy `relics` / `relicEnableParts` (TPS Artifact
  items are Oz kits; Alpha=EnableSpecial, Beta/Gamma/Delta=
  Enable2nd/3rd/4th, Eta=Body, Theta=Upgrade_Grade0-15). Effects
  keep the BL2 relic fields plus extensions: `init` (null,
  `Init_ModifierBase_Linear`, a stat-init name Weak/Medium/Strong/
  Negative/AmmoRegen, `Init_PlayerSlamMaxDamage[_Juggernaut]`, or a
  kit-specific init name), `modifierType`, `constraint`, and raw
  `baseValueConstant` / `perGradeConstant` / `perGradeScale` /
  `baseValueAttribute`. Value rules are recorded in
  `gradeTables.combinationRule`. Structural slots
  (FireIcon/ShockIcon/CorrosiveIcon/IceIcon/ExplosiveIcon/Grade/
  Slam) are excluded from effects. Oz gradeCount is the Theta
  index (0-15) for Attribute/Effect slots; Element slots are
  activated only by EnableSpecial parts and carry perGrade 0
  (slam damage scales with item level, x1.0 elemental / x1.2
  non-elemental); Oxygen gradeCount is always 0.
- **gradeTables** keeps the BL2 keys; `relicGradeMin/Max` describe
  the Oz Theta range 0-15.

Slot disagreements (assigned slot vs TPS dump type, mapped parts):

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
| Class mods | {len(fragment['classMods'])} | {len(frag_info['cm_wanted'])} |
| Oz kits (relics) | {len(fragment['relics'])} | {len(frag_info['oz_wanted'])} |
| Class-mod parts | {len(fragment['classModParts'])} | — |
| Oz enable parts | {len(fragment['relicEnableParts'])} | — |

- Weapon parts with effects: {cov['with_effects_weapon_parts']} of
  {wp_m} mapped ({cov['empty_weapon_parts']} mapped with genuinely
  empty effects). Item parts with effects:
  {cov['with_effects_item_parts']} of {ip_m} mapped
  ({cov['empty_item_parts']} empty). A part absent from the JSON
  means *no source data*, different from an empty effects list.
- Unmapped weapon definitions ({len(wd_u)}): {', '.join(f'`{p}`' for p in wd_u) if wd_u else 'none'}
  (unique/turret/vehicle weapon types have no bl2.parts
  definitions; their parts still map where the source lists them).
- Unmapped item definitions: {', '.join(f'`{p}`' for p in id_u) if id_u else 'none'}.
- Item parts cover shields/grenades only in `itemParts`; class-mod
  and Oz-kit parts live in `classModParts` / `relicEnableParts`
  (plus Theta grade parts, whose rule is in `gradeTables`).
- Source rows skipped because their path is not in the TPS dumps
  (BL2-only gear, by category):

| Source | Rows skipped |
|---|---|
{src_skip}

### Unmapped weapon parts ({len(wp_u)} of {wp_t}), grouped by dump type

""" + "\n".join(bl2.group_paths(wp_u, dumps["weapon_parts"])) + f"""
### Unmapped item parts ({len(ip_u)} of {ip_t}), grouped by dump type

""" + "\n".join(bl2.group_paths(ip_u, dumps["item_parts"])) + f"""
## Cork remap + obj-dump supplement

bl2.parts keys TPS-returning uniques under BL2 paths while the TPS
dumps use Cork-prefixed paths; {len(report['cork_remaps'])} parts/
definitions were joined by Cork-normalized path (then unique last
segment) — e.g. the TPS Maggie/Fibber/Lady Fist barrels, Bonus
Package and Quasar grenades. Parts with no bl2.parts row at all
(glitch attachments, moonstone attachments, Boss Nova and Petunia
uniques, the cryo-resist capacitor) plus
{len(report['wd_supplemented'])} weapon definitions (Boss Nova,
Menace, Boxxy, Party Line) were converted from the TPS obj dumps:
WeaponAttributeEffects/External/Zoom arrays become direct effects,
AttributeSlotUpgrades become grade effects (kept when nonzero or
slot-activating), `Weapon_Is_*` attribute values become
restrictManu, beta-formula inits become levelScaled coefficients,
and ItemAttributeEffects `SlotGradeMinusRarity` duplicates of the
grade upgrades are dropped. The converters are calibrated against
the bl2.parts-mapped set (validation table below); the two things
the obj dumps cannot express are bl2.parts' own curation —
postInit firing-mode effects (Fibber) and per-manufacturer
restrictManu splits — which is why the Cork remap (bl2.parts rows)
runs before the obj supplement. Enemy weapon types
({len(report['wd_skipped_enemy'])}: turret, jet fighter, bot gun,
powersuit) are deliberately not supplemented. Remaining unmapped
item parts are currency/SDU parts, which carry no gear stats.

## Validation

Math mirrors BL2 with beta = 1.10^level (TPS scaler, verified from
the TPS resolver dump: scaler {bc['universalBalanceScaler']},
health/shield multiplier {bc['universalBalanceMultiplierHealthShields']},
regen scaler {bc['healthRegenerationScaler']}). Grade bonuses sum
per slot and convert once via `Bonus = Base + PerGrade x Grades`;
per attribute
`Final = [(Base + PreAdd) x (1 + PositiveScale) / (1 - NegativeScale)] + PostAdd`.
Manufacturer restrictions compare against the manufacturer asset's
last segment (`Bandit`, `Hyperion_Old`, ...).

| Check | Computed | Expected | Result |
|---|---|---|---|
""" + "\n".join(val_lines) + """

## Caveats

- Shared-path BL2 fallbacks (listed above) carry BL2-row numbers
  for paths bl2.parts did not split per game; if a future source
  split appears, regeneration picks the TPS row automatically.
- Weapon meta base/grades are shared across games in the source;
  per-game differences ride in definition bonuses (selected per
  game) and the 1.10 scaler.
- Kit-specific Oz inits (Hyperventilator, Tranq, Moonlight Saga
  life steal, Springs oxygen, moon-item health regen, shield
  capacity) are preserved by name with raw constants; exact card
  math for those slots needs their init formulas, which the
  extension fields identify but do not expand.
- `Tps/GearStats.json` must be added to the GameInfo project's
  embedded resources and loaded for TPS by whoever wires up the
  C# side (the BL2 loader reads the BL2 file; TPS needs its own
  load + 1.10 scaler + Scav presentation mapping). That
  integration is outside this data drop.
- Class-mod and Oz-kit slot effects carry MaximumGrade values (0
  or 12) in the dumps, but `bEnforceMaximumGrade=False` on every
  one of the 1,145 effects, so the caps are inert and no max-grade
  field is encoded (grade counts run to the Theta/skill maxima,
  e.g. Acrobat Oz airborne melee at grade 15).
- One mapped shield part inherits a bl2.parts omission:
  `GD_Shields.Battery.Battery5_Maliwan` has seven +2 resistance
  grade upgrades in the obj dump that the source row lacks; the
  dataset follows the source for mapped parts (the obj converter
  is otherwise exact on 246/247 mapped shield/grenade parts).
- Moonstone Attachment Fast Learner is attribute-driven in game
  (XP scale = 0.001 x player level); the schema has no
  attribute-driven form, so it is encoded as a flat scale of
  0.001 — descriptions should special-case it as per-level.
- Obj-supplemented parts keep grade-0 slot activations
  (GradeIncrease=0, bActivateSlot=True) where bl2.parts sometimes
  drops them; grade conversion must treat a grade-0 entry as
  activating its slot (the conversion Base applies) rather than
  as a missing slot.
"""
    OUT_DOCS.write_text(doc, encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", default=str(DEFAULT_SOURCE),
                        help="bl2.parts _data directory (pinned commit)")
    parser.add_argument("--ft-dumps", default=str(DEFAULT_FT),
                        help="TPS ft-explorer dumps directory")
    parser.add_argument("--validate-only", action="store_true",
                        help="regenerate in memory and validate without writing")
    args = parser.parse_args()

    source_dir = Path(args.source)
    if not source_dir.is_dir():
        sys.exit(f"source _data directory not found: {source_dir}")
    ft_dir = Path(args.ft_dumps)
    if not ft_dir.is_dir():
        sys.exit(f"TPS ft dumps directory not found: {ft_dir}")

    stats, report, dumps = generate(source_dir)
    supp_lines = supplement(stats, report, dumps, source_dir, ft_dir)
    fragment, frag_info = generate_fragment(ft_dir)
    for key in bl2.FRAGMENT_KEYS:
        stats[key] = fragment[key]

    # Sanity: TPS scaler from the resolver dump must match TPS_SCALER.
    scaler = fragment["balanceConstants"]["universalBalanceScaler"]
    if scaler != TPS_SCALER:
        sys.exit(f"TPS scaler mismatch: dump {scaler} != {TPS_SCALER}")

    ok, val_lines = validate(stats, fragment, frag_info)
    val_lines = supp_lines + val_lines
    cov = coverage(stats, dumps)

    print(f"weaponDefinitions: {cov['weapon_definitions'][0]}/{cov['weapon_definitions'][1]}")
    print(f"weaponParts: {cov['weapon_parts'][0]}/{cov['weapon_parts'][1]} "
          f"(with effects: {cov['with_effects_weapon_parts']}, "
          f"empty: {cov['empty_weapon_parts']})")
    print(f"itemDefinitions: {cov['item_definitions'][0]}/{cov['item_definitions'][1]} "
          f"(shields {cov['shields'][0]}/{cov['shields'][1]}, "
          f"grenades {cov['grenades'][0]}/{cov['grenades'][1]})")
    print(f"itemParts: {cov['item_parts'][0]}/{cov['item_parts'][1]} "
          f"(with effects: {cov['with_effects_item_parts']}, "
          f"empty: {cov['empty_item_parts']})")
    print(f"classMods: {len(fragment['classMods'])}/{len(frag_info['cm_wanted'])} "
          f"(missing: {frag_info['cm_missing']})")
    print(f"ozKits(relics): {len(fragment['relics'])}/{len(frag_info['oz_wanted'])} "
          f"(missing: {frag_info['oz_missing']})")
    print(f"classModParts: {len(fragment['classModParts'])}; "
          f"ozEnableParts: {len(fragment['relicEnableParts'])}")
    print(f"selection reasons: {dict(report['selection_reasons'])}")
    print(f"cork remaps: {len(report['cork_remaps'])}; "
          f"obj-supplemented parts: {len(report['obj_supplemented'])}; "
          f"obj-supplemented weapon definitions: "
          f"{len(report['wd_supplemented'])}")
    for f in report["supplement_flags"]:
        print(f"  SUPPLEMENT FLAG: {f}", file=sys.stderr)
    for w in frag_info["warnings"]:
        print(f"  WARNING: {w}", file=sys.stderr)
    if report["item_slot_mismatches"]:
        print(f"item slot mismatches: {report['item_slot_mismatches']}",
              file=sys.stderr)
    print(f"validation: {'PASS' if ok else 'FAIL'}")
    for line in val_lines:
        print(" ", line)

    if not args.validate_only:
        OUT_JSON.write_text(
            json.dumps(stats, indent=1, sort_keys=True, ensure_ascii=False) + "\n",
            encoding="utf-8",
        )
        write_docs(stats, report, cov, dumps, val_lines, fragment, frag_info)
        print(f"wrote {OUT_JSON}")
        print(f"wrote {OUT_DOCS}")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
