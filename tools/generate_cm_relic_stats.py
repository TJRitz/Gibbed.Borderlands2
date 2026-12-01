#!/usr/bin/env python3
"""Generate cm_relic_fragment.json: class-mod and relic stat data for the
Borderlands 2 gear browser stat cards.

Parses the local vanilla game-data dumps (obj-dump text) and emits numbers
only -- no dump text is copied into the output. Keyed by item definition
path (what the editor's BaseItem.Item holds), restricted to definitions
reachable from Item Balance.json.

Mechanics (all read from the dumps; see the validation section):

  Slot grade. An attribute slot's PerGrade count is
      gradeCount = AttributeSlotBaseGrade + sum(GradeIncrease) - 1
  over every AttributeSlotUpgrade for that slot from the item definition
  and from all equipped parts, clamped at the slot MinimumGrade (0) where
  bEnforceMinimumGrade is set. A slot only applies if some upgrade with
  bActivateSlot=True targets it.

    * Class mods (BaseGrade 1): gradeCount = definitionIncrease +
      partIncrease. Stat parts add 0..5, Spec parts add -3..6 to skill
      slots, legendary definitions add 3 to skill slots.
    * Relics (BaseGrade 0): gradeCount = the Theta Upgrade part index
      (Enable parts add +1 and activate; Upgrade_GradeN adds N).
      SlotGrade-driven effects (Allegiance/Deputy/Sheriff reload and
      fire rate) read the raw slot grade = gradeCount + 1.

  Class-mod stat bonus = Init(EffectiveLevel) * scale + perGrade *
  gradeCount, where EffectiveLevel = item level + overpower level
  (ClassModItemLevel includes OP; validated against OP10 maxima).
  Init Weak/Medium/Strong = 0.01*(10+0.40L) / 0.01*(12+0.45L) /
  0.01*(15+0.50L); *Negative variants negate; AmmoRegen = 0.04*L.

  Skill points = floor(base(level) + 0.34 * gradeCount), base = 1 (<25),
  2 (25-37), 3 (38-49), 4 (50+). The level source is
  D_Attributes.Inventory.UnownedItemLevel (the item's base level; OP
  does not add): Init_BaseSkillPointCalculation's enabled
  ConditionalInitialization compares UnownedItemLevel against 50/38/25,
  while the stat/flat inits use D_Attributes.Inventory.ClassModItemLevel
  (effective level, OP included -- proven by the OP10 maxima below).
  No cap exists in the data; the largest skill gradeCount any part
  combination produces is 6 (Blue spec parts).

  Relic bonus = scaleConstant * Level + perGrade * gradeCount (the
  BaseValueConstant is ignored when Init_ModifierBase_Linear is present,
  which is every level-scaled slot; emitted baseConstant is therefore
  the effective 1.0). Level = item level; OP does NOT add
  (ArtifactItemLevel). Effects with "flat": true have no level term:
  Bonus = baseConstant + perGrade * gradeCount.

  Flat class-mod bonuses with scalesWithLevel=true:
  value = U(EffectiveLevel) * (scale + perGrade * gradeCount), where
  U(L) = universalBalanceMultiplierHealthShields *
  universalBalanceScaler^L for health/shield, and
  healthRegenerationScaler * universalBalanceScaler^L for health regen.
  With scalesWithLevel=false: value = base + perGrade * gradeCount
  (every such slot has scale 1.0 in the data).

  Kill-skill-duration flats (Blister/Reaper/Legendary Reaper) are
  encoded in SECONDS at the solo base duration. The slot itself is
  MT_PostAdd onto Att_KillSkillDurationMultiplier with
  BaseValueConstant 0 and BaseValueAttribute
  Att_*_Blister_KillSkillDuration (a constant attribute, 0.11) for
  both the base term and PerGradeUpgrade, scale 1.0, no init -- so the
  multiplier bonus is 0.11 * (1 + gradeCount) (+66% at gradeCount 5,
  +99% at 8). Kill-skill duration = multiplier * (6 + NumberOfPlayers)
  seconds (Init_KillSkillDuration; Globals KillSkillDurationsPerPlayers
  7/8/9/10s for 1-4 players), so the solo bonus in seconds is
  0.11 * 7 * (1 + gradeCount) = 0.77 + 0.77 * gradeCount (+4.62s /
  +6.93s at the maxima). Emitted base/perGrade are those second
  constants; co-op seconds scale with (6 + players) / 7.

Usage:
  python3 tools/generate_cm_relic_stats.py [--dumps DIR] [--ft-dumps DIR]
      [--gameinfo-dumps DIR] [--out FILE] [--validate-only]
"""

import argparse
import json
import lzma
import math
import re
import sys
from pathlib import Path

HOME = Path.home()
DEFAULT_DUMPS = HOME / "workspace/gibbed-bl2/docs/game-data"
DEFAULT_FT = DEFAULT_DUMPS / "ft-explorer/resources/BL2/dumps"
DEFAULT_GAMEINFO = (
    HOME / "workspace/gibbed-bl2/projects/Gibbed.Borderlands2.GameInfo"
    "/Resources/Dumps"
)
DEFAULT_OUT = Path(__file__).resolve().parent.parent / "cm_relic_fragment.json"

# ---------------------------------------------------------------------------
# Dump parsing
# ---------------------------------------------------------------------------

BLOCK_RE = re.compile(r"\*\*\* Property dump for object '(\w+) ([^']+)' \*\*\*")
EFFECT_RE = re.compile(
    r'AttributeSlotEffects\(\d+\)=\(SlotName="(?P<slot>[^"]+)",'
    r"bExternalSlot=(?P<ext>\w+),bRunEffectsAsSkill=(?P<skill>\w+),"
    r"AttributeToModify=\w+'(?P<attr>[^']+)',"
    r"ConstraintAttribute=(?:\w+'(?P<cons>[^']+)'|None),"
    r"ModifierType=(?P<mt>\w+),"
    r"BaseModifierValue=\(BaseValueConstant=(?P<bc>[-\d.]+),"
    r"BaseValueAttribute=(?:\w+'(?P<battr>[^']+)'|None),"
    r"InitializationDefinition=(?:AttributeInitializationDefinition'"
    r"(?P<init>[^']+)'|None),"
    r"BaseValueScaleConstant=(?P<scale>[-\d.]+)\),"
    r"PerGradeUpgrade=\(BaseValueConstant=(?P<pgc>[-\d.]+),"
    r"BaseValueAttribute=(?:\w+'(?P<pgattr>[^']+)'|None),"
    r"InitializationDefinition=(?:AttributeInitializationDefinition'"
    r"(?P<pginit>[^']+)'|None),"
    r"BaseValueScaleConstant=(?P<pgscale>[-\d.]+)\)"
    r"(?P<tail>[^\n]*)"
)
UPGRADE_RE = re.compile(
    r'AttributeSlotUpgrades\(\d+\)=\(SlotName="(?P<slot>[^"]+)",'
    r"GradeIncrease=(?P<inc>-?[\d.]+),bActivateSlot=(?P<act>\w+)\)"
)
BASEGRADE_RE = re.compile(
    r"AttributeSlotBaseGrade=\(BaseValueConstant=([-\d.]+)"
)
REQCLASS_RE = re.compile(
    r"RequiredPlayerClass=PlayerClassIdentifierDefinition'([^']+)'"
)
REQCLASS_PATH_RE = re.compile(
    r'RequiredPlayerClassPathName=\(PathComponentNames\[3\]="([^"]+)"'
    r'(?:,PathComponentNames\[\d+\]="([^"]*)")?'
)


def read_dump_text(dumps_dir, ft_dir, name):
    """Read a dump as text: decompressed .txt in dumps_dir if present,
    else the ft-explorer .dump.xz."""
    txt = dumps_dir / f"{name}.dump.txt"
    if txt.exists():
        return txt.read_text(encoding="utf-8", errors="replace")
    xz = ft_dir / f"{name}.dump.xz"
    return lzma.decompress(xz.read_bytes()).decode("utf-8", "replace")


def parse_blocks(text):
    """Return {object_path: block_text} for a dump."""
    out = {}
    parts = BLOCK_RE.split(text)
    # split yields [prefix, class, path, body, class, path, body, ...]
    for i in range(1, len(parts), 3):
        out[parts[i + 1]] = parts[i + 2]
    return out


def parse_effects(block):
    effects = []
    for m in EFFECT_RE.finditer(block):
        d = m.groupdict()
        tail = d.pop("tail") or ""
        d["enforce_min"] = "bEnforceMinimumGrade=True" in tail
        d["allies"] = "bIncludeAlliesAsTarget=True" in tail
        for k in ("bc", "scale", "pgc", "pgscale"):
            d[k] = float(d[k])
        effects.append(d)
    return effects


def parse_upgrades(block):
    return [
        {
            "slot": m.group("slot"),
            "increase": float(m.group("inc")),
            "activate": m.group("act") == "True",
        }
        for m in UPGRADE_RE.finditer(block)
    ]


def num(x):
    """Trim float noise; emit ints where integral."""
    x = round(float(x), 6)
    return int(x) if x == int(x) else x


# ---------------------------------------------------------------------------
# Labels
# ---------------------------------------------------------------------------

# Attribute path -> human label (before constraint prefixes).
ATTR_LABELS = {
    "D_Attributes.ActiveSkillCooldownResource.ActiveSkillCooldownConsumptionRate":
        "Action Skill Cooldown Rate",
    "D_Attributes.GameplayAttributes.PlayerCriticalHitBonus":
        "Critical Hit Damage",
    "D_Attributes.GameplayAttributes.PlayerCurrentWeaponAmmoRegenerationMultiplier":
        "Ammo Regeneration",
    "D_Attributes.Weapon.WeaponReloadSpeed": "Reload Speed",
    "D_Attributes.Weapon.WeaponFireInterval": "Fire Rate",
    "D_Attributes.Weapon.WeaponClipSize": "Magazine Size",
    "D_Attributes.Weapon.WeaponSpread": "Weapon Spread",
    "D_Attributes.Weapon.WeaponPerShotAccuracyImpulse": "Recoil",
    "D_Attributes.Weapon.WeaponBurstInterval": "Burst Delay",
    "D_Attributes.Weapon.WeaponExtraShotChance": "Extra Shot Chance",
    "D_Attributes.AccuracyResourcePool.AccuracyMinValue": "Accuracy",
    "D_Attributes.AccuracyResourcePool.AccuracyMaxValue": "Maximum Accuracy",
    "D_Attributes.AccuracyResourcePool.AccuracyOnIdleRegenerationRate":
        "Accuracy Recovery",
    "D_Attributes.ShieldResourcePool.ShieldMaxValue": "Shield Capacity",
    "D_Attributes.ShieldResourcePool.ShieldOnIdleRegenerationRate":
        "Shield Recharge Rate",
    "D_Attributes.ShieldResourcePool.ShieldOnIdleRegenerationDelay":
        "Shield Recharge Delay",
    "D_Attributes.HealthResourcePool.HealthMaxValue_Player": "Max Health",
    "D_Attributes.HealthResourcePool.HealthOnIdleRegenerationRate":
        "Health Regeneration",
    "D_Attributes.DamageSourceModifiers.InstigatedMeleeDamageModifier":
        "Melee Damage",
    "D_Attributes.DamageSourceModifiers.InstigatedGrenadeDamageModifier":
        "Grenade Damage",
    "D_Attributes.DamageSourceModifiers.InstigatedStatusEffectDamageModifier":
        "Status Effect Damage",
    "D_Attributes.DamageTypeModifers.InstigatedIncendiaryStatusDamageModifier":
        "Burn Damage",
    "D_Attributes.DamageTypeModifers.InstigatedIncendiaryStatusChanceModifier":
        "Ignite Chance",
    "D_Attributes.DamageTypeModifers.InstigatedCorrosiveStatusDamageModifier":
        "Corrosive Status Damage",
    "D_Attributes.DamageTypeModifers.InstigatedShockStatusDamageModifier":
        "Shock Status Damage",
    "D_Attributes.StatusEffectModifiers.InstigatedIncendiaryStatusChanceModifier":
        "Ignite Chance",
    "D_Attributes.StatusEffectModifiers.InstigatedCorrosiveStatusChanceModifier":
        "Corrosive Status Chance",
    "D_Attributes.StatusEffectModifiers.InstigatedShockStatusChanceModifier":
        "Shock Status Chance",
    "D_Attributes.DamageTypeModifers.InstigatedIncindiaryDamageModifier":
        "Fire Damage",
    "D_Attributes.DamageTypeModifers.InstigatedCorrosiveDamageModifier":
        "Corrosive Damage",
    "D_Attributes.DamageTypeModifers.InstigatedShockDamageModifier":
        "Shock Damage",
    "D_Attributes.DamageTypeModifers.InstigatedExplosiveDamageModifier":
        "Explosive Damage",
    "D_Attributes.DamageTypeModifers.InstigatedAmpDamageModifier": "Amp Damage",
    "D_Attributes.DamageTypeModifers.ExplosiveImpactDamageModifier":
        "Explosive Damage",
    "D_Attributes.DamageTypeModifers.ShockImpactDamageModifier": "Shock Damage",
    "D_Attributes.injured.TimeToBeRevivedMultiplier": "Revive Time",
    "D_Attributes.SkillAttributes.RevivalHealthMultiplier": "Revive Health",
    "D_Attributes.MeleeSkillCooldownResource.MeleeSkillCooldownConsumptionRate":
        "Melee Override Cooldown Rate",
    "D_Attributes.ExperienceResourcePool.ExperiencePointsFromCombatScale":
        "Combat Experience",
    "D_Attributes.Shops.ShopTimerRate": "Shop Timer Rate",
    "D_Attributes.AfterburnerResource.AfterburnerMaxValue": "Boost Capacity",
    "D_Attributes.AfterburnerResource.AfterburnerOnIdleRegenerationRate":
        "Boost Recharge Rate",
    "D_Attributes.AfterburnerResource.AfterburnerOnIdleRegenerationDelay":
        "Boost Recharge Delay",
    "GD_Artifacts.BalanceAttributes.Attribute_ArtifactHealthRegenPercent":
        "Health Regeneration (% of Max Health)",
    "GD_Orchid_Artifacts.Attributes.Attribute_HealthPercentReturnedOnKill":
        "Health Returned on Kill",
    "GD_Sage_Artifacts.Attributes.Attr_SeraphBreathDamageBonus":
        "Damage Bonus",
    "GD_Aster_Artifacts.Misc.Attr_Friendship": "Friendship",
    "GD_Balance.Weighting.GearDrops_RareWeightModifier": "Rare Loot Chance",
    "GD_Balance.Weighting.GearDrops_CommonWeightModifier": "Common Loot Chance",
    "GD_Lilac_ClassMods.Attributes.Att_KillSkillDurationMultiplier":
        "Kill Skill Duration",
    "GD_Lilac_ClassMods.Attributes.Att_KillSkillDurationMultiplier_ForTeamClassMod":
        "Kill Skill Duration",
    "GD_Lobelia_ClassMods.Attributes.Att_Lobelia_KillSkillDurationMultiplier":
        "Kill Skill Duration",
    "GD_Lilac_ClassMods.Attributes.Att_WoundModFireRate": "Fire Rate",
    "D_Attributes.Ammo_Grenade_Protean.Ammo_Grenade_ProteanMaxValue":
        "Grenade Capacity",
}

# Resistance relics use *ImpactDamageModifier for damage TAKEN.
RESISTANCE_LABELS = {
    "D_Attributes.DamageTypeModifers.IncendiaryImpactDamageModifier":
        "Fire Damage Taken",
    "D_Attributes.DamageTypeModifers.ShockImpactDamageModifier":
        "Shock Damage Taken",
    "D_Attributes.DamageTypeModifers.CorrosiveImpactDamageModifier":
        "Corrosive Damage Taken",
    "D_Attributes.DamageTypeModifers.ExplosiveImpactDamageModifier":
        "Explosive Damage Taken",
    "D_Attributes.DamageTypeModifers.AmpImpactDamageModifier":
        "Amp Damage Taken",
    "D_Attributes.DamageTypeModifers.NormalImpactDamageModifier":
        "Non-Elemental Damage Taken",
}
RESISTANCE_DEFS = {
    "GD_Artifacts.A_Item.Artifact_Resistance",
    "GD_Gladiolus_Artifacts.A_Item.Artifact_ResistanceProtection",
}

WEAPON_TYPE_LABELS = {
    "Assault_Rifle": "Assault Rifle",
    "RocketLauncher": "Rocket Launcher",
    "Pistol": "Pistol",
    "Shotgun": "Shotgun",
    "SMG": "SMG",
    "Sniper_Rifle": "Sniper Rifle",
}
AMMO_LABELS = {
    "Combat_Rifle": "Assault Rifle",
    "Patrol_SMG": "SMG",
    "Repeater_Pistol": "Pistol",
    "Rocket_Launcher": "Launcher",
    "Combat_Shotgun": "Shotgun",
    "Sniper_Rifle": "Sniper Rifle",
}


def clean_segment(attr):
    seg = attr.rsplit(".", 1)[-1]
    seg = re.sub(r"^(Instigated|Player|Attribute_|Attr_)", "", seg)
    seg = re.sub(r"(Modifier|Multiplier|_Player)$", "", seg)
    seg = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", seg)
    seg = seg.replace("_", " ").strip()
    return seg or attr


def make_label(attr, cons, allies, item_def):
    if item_def in RESISTANCE_DEFS and attr in RESISTANCE_LABELS:
        label = RESISTANCE_LABELS[attr]
    elif attr in ATTR_LABELS:
        label = ATTR_LABELS[attr]
    elif attr == "D_Attributes.Weapon.WeaponDamage":
        label = "Damage"
    elif "_MaxValue" in attr and "AmmoResource_" in attr:
        m = re.search(r"AmmoResource_(\w+)\.", attr)
        ammo = AMMO_LABELS.get(m.group(1), clean_segment(attr)) if m else ""
        label = f"{ammo} Ammo Capacity".strip()
    else:
        label = clean_segment(attr)

    prefix = ""
    if cons:
        m = re.search(r"Weapon_Is_(\w+)$", cons)
        if m and m.group(1) in WEAPON_TYPE_LABELS:
            prefix = WEAPON_TYPE_LABELS[m.group(1)] + " "
        m = re.search(r"Weapon_Is_(\w+)$", cons)
        if m and "WeaponManufacturer" in cons:
            prefix = m.group(1) + " "
        if cons.endswith("Att_TeamConstraint") or allies:
            prefix = "Team " + prefix
        if cons.endswith("Attribute_DeputyCount"):
            label = label + " (party scaling)"
    if attr == "D_Attributes.Weapon.WeaponDamage" and not prefix:
        label = "Gun Damage"
    return (prefix + label).strip()


# ---------------------------------------------------------------------------
# Class mods
# ---------------------------------------------------------------------------

CHARACTERS = {
    "Assassin": "Zer0",
    "Mercenary": "Salvador",
    "Siren": "Maya",
    "Soldier": "Axton",
    "Psycho": "Krieg",
    "Mechromancer": "Gaige",
}
SKILL_LETTERS = {f"Skill{i}": chr(ord("A") + i - 1) for i in range(1, 7)}
INIT_NAMES = {
    "Init_StatBonus_Weak": "Weak",
    "Init_StatBonus_Medium": "Medium",
    "Init_StatBonus_Strong": "Strong",
    "Init_StatBonus_Weak_Negative": "WeakNegative",
    "Init_StatBonus_Medium_Negative": "MediumNegative",
    "Init_StatBonus_Strong_Negative": "StrongNegative",
    "Init_StatBonus_AmmoRegen": "AmmoRegen",
}
HEALTH_INIT = "Init_HealthBonusFromClassMods_Formula"
REGEN_INIT = "Init_HealthRegenerationBonusFromClassMods_Formula"


def build_attr_constants(ft_dir):
    """Constant attribute values used as BaseValueAttribute by flat
    slots, read from the ConstantAttributeValueResolver dump
    (e.g. Att_Lilac_Blister_KillSkillDuration = 0.11)."""
    text = read_dump_text(Path("/nonexistent"), ft_dir,
                          "ConstantAttributeValueResolver")
    out = {}
    for path, block in parse_blocks(text).items():
        m = re.search(r"ConstantValue=([-\d.]+)", block)
        if m and ":ConstantAttributeValueResolver" in path:
            out[path.split(":ConstantAttributeValueResolver")[0]] = \
                float(m.group(1))
    return out


def kill_skill_base_seconds(ft_dir):
    """Solo kill-skill base duration from GlobalsDefinition
    (KillSkillDurationsPerPlayers: 7s at 1 player, +1s per extra
    player; Init_KillSkillDuration = multiplier * (6 + players))."""
    text = read_dump_text(Path("/nonexistent"), ft_dir, "GlobalsDefinition")
    block = parse_blocks(text).get("GD_Globals.General.Globals", "")
    m = re.search(r"KillSkillDurationsPerPlayers\(0\)="
                  r"\(Players=1,Duration=([-\d.]+)\)", block)
    return float(m.group(1)) if m else 7.0


def character_of(path, block):
    m = REQCLASS_RE.search(block)
    if m:
        return CHARACTERS.get(m.group(1).rsplit(".", 1)[-1])
    m = re.search(r"A_Item_(\w+)\.", path)
    if m:
        return CHARACTERS.get(m.group(1))
    if "A_Item_Lilac" in path:
        return "Krieg"
    return None


def flat_kind(attr):
    if attr.endswith("HealthMaxValue_Player"):
        return "health"
    if attr.endswith("ShieldMaxValue"):
        return "shield"
    if attr.endswith("HealthOnIdleRegenerationRate"):
        return "healthRegen"
    if attr.endswith("Ammo_Grenade_ProteanMaxValue"):
        return "grenadeCapacity"
    if "KillSkillDuration" in attr:
        return "killSkillDuration"
    return "other"


def build_class_mods(cm_blocks, wanted, warnings, attr_constants,
                     ksd_seconds):
    out = {}
    for path in sorted(wanted):
        block = cm_blocks[path]
        effects = parse_effects(block)
        upgrades = parse_upgrades(block)
        def_inc = {}
        def_act = {}
        for u in upgrades:
            def_inc[u["slot"]] = def_inc.get(u["slot"], 0) + u["increase"]
            if u["activate"]:
                def_act[u["slot"]] = True

        skill_slots = []
        stats = []
        flats = []
        for e in effects:
            slot = e["slot"]
            if slot == "Flavor" or slot.endswith("_Offhand"):
                continue
            if "Offhand" in e["attr"] or "OffHand" in e["attr"]:
                continue  # offhand twin of a main-hand effect in same slot
            if slot.startswith("Skill"):
                skill_slots.append({
                    "slot": SKILL_LETTERS[slot],
                    "skill": e["attr"],
                    "definitionIncrease": num(def_inc.get(slot, 0)),
                    "definitionActivated": bool(def_act.get(slot)),
                })
                continue
            if not def_act.get(slot):
                warnings.append(
                    f"{path}: slot {slot} has an effect but no activating "
                    "definition upgrade; excluded")
                continue
            init_name = (e["init"] or "").rsplit(".", 1)[-1]
            label = make_label(e["attr"], e["cons"], e["allies"], path)
            def_fields = {
                "definitionIncrease": num(def_inc.get(slot, 0)),
                "definitionActivated": bool(def_act.get(slot)),
            }
            if init_name in INIT_NAMES:
                stats.append({
                    "slot": slot,
                    "attribute": e["attr"],
                    "label": label,
                    "init": INIT_NAMES[init_name],
                    "scale": num(e["scale"]),
                    "perGrade": num(e["pgc"] * e["pgscale"]),
                    **def_fields,
                })
            elif init_name in (HEALTH_INIT, REGEN_INIT):
                flats.append({
                    "slot": slot,
                    "attribute": e["attr"],
                    "label": label,
                    "kind": flat_kind(e["attr"]),
                    "scale": num(e["scale"]),
                    "perGrade": num(e["pgscale"]),
                    "base": num(e["bc"]),
                    "scalesWithLevel": True,
                    **def_fields,
                })
            else:
                # No init: constant term is BaseValueAttribute (a constant
                # attribute) or BaseValueConstant, times scale.
                base = attr_constants.get(e["battr"], e["bc"]) * e["scale"]
                per_grade = attr_constants.get(e["pgattr"], e["pgc"]) \
                    * e["pgscale"]
                kind = flat_kind(e["attr"])
                if kind == "killSkillDuration":
                    # Multiplier bonus -> bonus seconds at the solo base
                    # duration (see module docstring).
                    base *= ksd_seconds
                    per_grade *= ksd_seconds
                flats.append({
                    "slot": slot,
                    "attribute": e["attr"],
                    "label": label,
                    "kind": kind,
                    "scale": num(e["scale"]),
                    "perGrade": num(per_grade),
                    "base": num(base),
                    "scalesWithLevel": False,
                    **def_fields,
                })
        skill_slots.sort(key=lambda s: s["slot"])
        out[path] = {
            "character": character_of(path, block),
            "skillSlots": skill_slots,
            "stats": stats,
            "flats": flats,
        }
    return out


def build_class_mod_parts(part_blocks, warnings):
    out = {}
    for path, block in sorted(part_blocks.items()):
        if "Default__" in path:
            continue
        ups = parse_upgrades(block)
        if ".Specialization." in path:
            # Key presence in "increases" is activation: every spec
            # upgrade in the data has bActivateSlot=True (including 0
            # and -3 increases), and Spec_NoSkill has no upgrades at
            # all, so it emits {}. Warn if that ever stops holding,
            # because a non-activating spec upgrade cannot be
            # represented by key presence alone.
            inc = {}
            for u in ups:
                if not u["activate"]:
                    warnings.append(
                        f"{path}: spec upgrade for {u['slot']} has "
                        "bActivateSlot=False; key-presence activation "
                        "would misrepresent it")
                inc[SKILL_LETTERS[u["slot"]]] = num(u["increase"])
            out[path] = {"kind": "spec", "increases": inc}
        else:
            # Stat parts list every stat slot; the part's own slot is the
            # one its family names (PrimaryStat->PrimaryStatBonus, etc.).
            # In the data every stat-part upgrade has
            # bActivateSlot=False: stat/flat slots are activated by the
            # item definition only. "activated" records the part's own
            # flag for its slot so consumers need not assume it.
            if ".StatPrimary02." in path:
                slot = "PrimaryStatBonus02"
            elif ".StatPrimary." in path:
                slot = "PrimaryStatBonus"
            elif ".StatPenalty." in path:
                slot = "StatPenalty"
            else:
                continue
            own = [u for u in ups if u["slot"] == slot]
            inc = own[0]["increase"] if own else 0
            out[path] = {
                "kind": "stat",
                "slot": slot,
                "increase": num(inc),
                "activated": any(u["activate"] for u in own),
            }
    return out


# ---------------------------------------------------------------------------
# Relics
# ---------------------------------------------------------------------------

def build_relics(art_blocks, wanted, warnings):
    out = {}
    for path in sorted(wanted):
        block = art_blocks[path]
        effects = parse_effects(block)
        upgrades = parse_upgrades(block)
        def_act = sorted({u["slot"] for u in upgrades if u["activate"]})
        effs = []
        for e in effects:
            attr = e["attr"]
            if "Offhand" in attr or "OffHand" in attr:
                continue
            if attr.endswith("Proxy"):
                continue  # replaced by the SlotGrade final slots below
            if attr.endswith("Attribute_DeputyCount"):
                continue  # internal party counter, not a displayed stat
            label = make_label(attr, e["cons"], e["allies"], path)
            if e["battr"] and "Attribute_SlotGrade_" in e["battr"]:
                # value = slotGrade * scale = (gradeCount + 1) * scale
                effs.append({
                    "slot": e["slot"],
                    "attribute": attr,
                    "label": label,
                    "scaleConstant": 0,
                    "perGrade": num(e["scale"]),
                    "baseConstant": num(e["scale"]),
                    "flat": True,
                })
            elif e["init"]:
                effs.append({
                    "slot": e["slot"],
                    "attribute": attr,
                    "label": label,
                    "scaleConstant": num(e["scale"]),
                    "perGrade": num(e["pgc"] * e["pgscale"]),
                    "baseConstant": 1,
                    "flat": False,
                })
            else:
                effs.append({
                    "slot": e["slot"],
                    "attribute": attr,
                    "label": label,
                    "scaleConstant": 0,
                    "perGrade": num(e["pgc"] * e["pgscale"]),
                    "baseConstant": num(e["bc"] * e["scale"]),
                    "flat": True,
                })
        entry = {"effects": effs}
        def_act = [s for s in def_act
                   if any(e["slot"] == s for e in effs)]
        if def_act:
            entry["definitionActivatedSlots"] = def_act
        out[path] = entry
    return out


def build_relic_enable_parts(part_blocks):
    out = {}
    for path, block in sorted(part_blocks.items()):
        if "Default__" in path:
            continue
        ups = parse_upgrades(block)
        slots = sorted({u["slot"] for u in ups if u["activate"]})
        if slots:
            out[path] = slots
    return out


# ---------------------------------------------------------------------------
# Balance constants
# ---------------------------------------------------------------------------

def build_balance_constants(ft_dir):
    text = read_dump_text(Path("/nonexistent"), ft_dir,
                          "ConstantAttributeValueResolver")
    blocks = parse_blocks(text)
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
        out[key] = num(float(m.group(1))) if m else None
    return out


# ---------------------------------------------------------------------------
# Coverage
# ---------------------------------------------------------------------------

def reachable_definitions(gameinfo_dir):
    with open(gameinfo_dir / "Item Balance.json", encoding="utf-8-sig") as fh:
        balances = json.load(fh)
    with open(gameinfo_dir / "Items.json", encoding="utf-8-sig") as fh:
        items = json.load(fh)
    reachable = set()
    for v in balances.values():
        if v.get("item"):
            reachable.add(v["item"])
        reachable.update(v.get("items") or [])
    cm = sorted(p for p in reachable
                if items.get(p, {}).get("type") in ("ClassMod", "CrossDLCClassMod"))
    relics = sorted(p for p in reachable
                    if items.get(p, {}).get("type") == "Artifact")
    return cm, relics


# ---------------------------------------------------------------------------
# Validation
# ---------------------------------------------------------------------------

def init_value(name, level):
    if name == "Weak":
        return 0.01 * (10 + 0.40 * level)
    if name == "Medium":
        return 0.01 * (12 + 0.45 * level)
    if name == "Strong":
        return 0.01 * (15 + 0.50 * level)
    if name == "WeakNegative":
        return -0.01 * (10 + 0.40 * level)
    if name == "MediumNegative":
        return -0.01 * (12 + 0.45 * level)
    if name == "StrongNegative":
        return -0.01 * (15 + 0.50 * level)
    if name == "AmmoRegen":
        return 0.04 * level
    raise ValueError(name)


def skill_base(level):
    return 4 if level >= 50 else 3 if level >= 38 else 2 if level >= 25 else 1


def skill_points(level, grade_count):
    return math.floor(skill_base(level) + 0.34 * max(0, grade_count))


def relic_bonus(eff, level, grade):
    if eff["flat"]:
        return eff["baseConstant"] + eff["perGrade"] * grade
    return eff["baseConstant"] * eff["scaleConstant"] * level \
        + eff["perGrade"] * grade


def cm_stat_bonus(stat, eff_level, grade_count):
    return init_value(stat["init"], eff_level) * stat["scale"] \
        + stat["perGrade"] * grade_count


def validate(fragment):
    print("\n=== Validation ===")
    fails = []

    def check(name, got, want, tol=0.6):
        ok = abs(got - want) <= tol
        print(f"  {'PASS' if ok else 'FAIL'} {name}: got {got:.2f}, "
              f"documented {want}")
        if not ok:
            fails.append(name)

    R = fragment["relics"]
    def eff(path, slot=None, attr_part=None):
        for e in R[path]["effects"]:
            if slot and e["slot"] != slot:
                continue
            if attr_part and attr_part not in e["attribute"]:
                continue
            return e
        raise KeyError((path, slot, attr_part))

    dmg = eff("GD_Artifacts.A_Item.Artifact_AggressionA", "Effect1")
    check("damage relic L50 g15 %", relic_bonus(dmg, 50, 15) * 100, 30)
    check("damage relic L80 g15 %", relic_bonus(dmg, 80, 15) * 100, 39)
    cd = eff("GD_Artifacts.A_Item.Artifact_Proficiency", "Effect1")
    check("cooldown L50 g15 %", relic_bonus(cd, 50, 15) * 100, 35)
    check("cooldown L80 g15 %", relic_bonus(cd, 80, 15) * 100, 47)
    bone_d = eff("GD_Gladiolus_Artifacts.A_Item.Artifact_ElementalProficiency",
                 "Effect1")
    bone_c = eff("GD_Gladiolus_Artifacts.A_Item.Artifact_ElementalProficiency",
                 "Effect7")
    check("Bone L80 damage %", relic_bonus(bone_d, 80, 15) * 100, 39)
    check("Bone L80 cooldown %", relic_bonus(bone_c, 80, 15) * 100, 47)
    prot = eff("GD_Artifacts.A_Item.Artifact_Protection", "Effect1")
    check("Protection L50 %", relic_bonus(prot, 50, 15) * 100, 30)
    check("Protection L80 %", relic_bonus(prot, 80, 15) * 100, 39)
    vit = eff("GD_Artifacts.A_Item.Artifact_Vitality", "Effect1")
    check("Vitality L50 %", relic_bonus(vit, 50, 15) * 100, 50)
    check("Vitality L80 %", relic_bonus(vit, 80, 15) * 100, 62)
    ten_t = eff("GD_Artifacts.A_Item.Artifact_Tenacity", "Effect1")
    ten_h = eff("GD_Artifacts.A_Item.Artifact_Tenacity", "Effect2")
    check("Tenacity L80 revive time %", relic_bonus(ten_t, 80, 15) * 100, 39)
    check("Tenacity L80 revive health %", relic_bonus(ten_h, 80, 15) * 100, 180.5)
    stock = eff("GD_Artifacts.A_Item.Artifact_Stockpile", "Effect1")
    check("Stockpile L80 ammo %", relic_bonus(stock, 80, 15) * 100, 85)
    shock = eff("GD_Artifacts.A_Item.Artifact_Resistance", "Effect2")
    check("Resistance shock L80 %", relic_bonus(shock, 80, 15) * 100, -50)

    # Class mods: section 19.5 documented maxima. OP10 (effective level
    # 90) unless noted; gradeCount = definitionIncrease + partIncrease
    # with the max part for the slot (A5/B5/C5 = 5), except the Hunter
    # reload penalty, whose documented roll carries the C0 part.
    # definitionIncrease is read from the fragment itself (the same
    # fields the C# engine consumes); STAT_DEF_INC, recomputed from
    # the dumps in main(), cross-checks them.
    CM = fragment["classMods"]
    PARTS = fragment["classModParts"]
    max_part = {"PrimaryStatBonus": 5, "PrimaryStatBonus02": 5,
                "StatPenalty": 5}

    mismatches = []
    for path, cm in CM.items():
        for entry in cm["stats"] + cm["flats"]:
            want_inc = STAT_DEF_INC.get((path, entry["slot"]), 0)
            if entry["definitionIncrease"] != want_inc:
                mismatches.append((path, entry["slot"]))
            if entry["definitionActivated"] is not True:
                mismatches.append((path, entry["slot"] + ":not-activated"))
    ok = not mismatches
    print(f"  {'PASS' if ok else 'FAIL'} fragment definitionIncrease/"
          f"definitionActivated match dumps on every stat/flat"
          + ("" if ok else f": {mismatches[:5]}"))
    if not ok:
        fails.append("definition fields cross-check")

    def cm_check(name, path, slot_name, want, eff_level=90, part=None):
        stat = next(s for s in CM[path]["stats"] if s["slot"] == slot_name)
        p = max_part[slot_name] if part is None else part
        d = stat["definitionIncrease"]
        g = d + p
        got = abs(cm_stat_bonus(stat, eff_level, g)) * 100
        check(f"{name} (grade {g:g} = def {d:g} + part {p:g})",
              got, want, tol=1.6)

    cm_check("Renegade pistol damage OP10",
             "GD_ClassMods.A_Item_Merc.ClassMod_Merc_Renegade",
             "PrimaryStatBonus", 57.5)
    cm_check("Veteran reload OP10",
             "GD_ClassMods.A_Item_Soldier.ClassMod_Soldier_Veteran",
             "PrimaryStatBonus", 65)
    cm_check("Fox ignite OP10",
             "GD_ClassMods.A_Item_Siren.ClassMod_Siren_Fox",
             "PrimaryStatBonus", 58)
    cm_check("Torch burn OP10",
             "GD_Lilac_ClassMods.A_Item_Lilac.ClassMod_Psycho_Torch",
             "PrimaryStatBonus", 65)
    cm_check("Stalker pistol fire rate OP10",
             "GD_ClassMods.A_Item_Assassin.ClassMod_Assassin_Stalker",
             "PrimaryStatBonus", 52)
    cm_check("Stalker pistol mag OP10",
             "GD_ClassMods.A_Item_Assassin.ClassMod_Assassin_Stalker",
             "PrimaryStatBonus02", 52)
    cm_check("Raider AR accuracy OP10",
             "GD_ClassMods.A_Item_Merc.ClassMod_Merc_Raider",
             "PrimaryStatBonus", 57.5)
    cm_check("Specialist SMG accuracy OP10",
             "GD_ClassMods.A_Item_Soldier.ClassMod_Soldier_Specialist",
             "PrimaryStatBonus", 57.5)
    cm_check("Catalyst team elemental OP10",
             "GD_Tulip_ClassMods.A_Item_Mechromancer.ClassMod_Mechromancer_Catalyst",
             "PrimaryStatBonus", 59)
    cm_check("Legendary Hunter cooldown OP10",
             "GD_ClassMods.A_Item_Assassin.ClassMod_Assassin_Z_LegendaryHunter",
             "PrimaryStatBonus", 51)
    cm_check("Legendary Hunter crit OP10",
             "GD_ClassMods.A_Item_Assassin.ClassMod_Assassin_Z_LegendaryHunter",
             "PrimaryStatBonus02", 41.8)
    cm_check("Legendary Hunter reload penalty OP10 (C0 part)",
             "GD_ClassMods.A_Item_Assassin.ClassMod_Assassin_Z_LegendaryHunter",
             "StatPenalty", 36.8, part=0)
    cm_check("Legendary Siren cooldown L50",
             "GD_ClassMods.A_Item_Siren.ClassMod_Siren_Z_LegendarySiren",
             "PrimaryStatBonus", 40, eff_level=50)

    # Skill points, end-to-end through the fragment: gradeCount =
    # skill-slot definitionIncrease + spec-part increase (key
    # presence in the spec increases map is activation, including 0
    # and negative values; Spec_NoSkill emits {}).
    def pts_check(name, level, grade_count, want):
        got = skill_points(level, grade_count)
        ok = got == want
        print(f"  {'PASS' if ok else 'FAIL'} {name}: got +{got}, "
              f"documented +{want}")
        if not ok:
            fails.append(name)

    def skill_grade(path, letter, spec_path):
        slot = next(s for s in CM[path]["skillSlots"]
                    if s["slot"] == letter)
        spec = PARTS[spec_path]["increases"]
        activated = slot["definitionActivated"] or letter in spec
        return slot["definitionIncrease"] + spec.get(letter, 0), activated

    hunter = "GD_ClassMods.A_Item_Assassin.ClassMod_Assassin_Z_LegendaryHunter"
    g, act = skill_grade(hunter, "A",
                         "GD_ClassMods.Specialization.Spec_Legendary")
    pts_check(f"Legendary L30 (grade {g:g}, activated {act})", 30, g, 3)
    pts_check("Legendary L50", 50, g, 5)
    slayer = "GD_ClassMods.A_Item_Assassin.ClassMod_Assassin_Z_SlayerOfTerramorphous"
    g, act = skill_grade(slayer, "A",
                         "GD_ClassMods.Specialization.Spec_NoSkill")
    pts_check(f"Slayer L50 (grade {g:g}, activated {act})", 50, g, 4)
    noskill = PARTS["GD_ClassMods.Specialization.Spec_NoSkill"]["increases"]
    ok = noskill == {}
    print(f"  {'PASS' if ok else 'FAIL'} Spec_NoSkill emits increases {{}}"
          f": got {noskill}")
    if not ok:
        fails.append("Spec_NoSkill empty")
    legendary_spec = PARTS["GD_ClassMods.Specialization.Spec_Legendary"]["increases"]
    ok = legendary_spec == {"A": 0, "B": 0, "C": 0}
    print(f"  {'PASS' if ok else 'FAIL'} Spec_Legendary key-presence at 0 "
          f"(activation): got {legendary_spec}")
    if not ok:
        fails.append("Spec_Legendary zero keys")
    stat_parts = [p for p in PARTS.values() if p["kind"] == "stat"]
    n_act = sum(1 for p in stat_parts if p["activated"])
    print(f"  INFO stat parts with activated=True: {n_act}/"
          f"{len(stat_parts)} (stat/flat activation is definition-only "
          "in the data)")

    pts_check("Green (Spec_AS1) L50", 50,
              PARTS["GD_ClassMods.Specialization.Spec_AS1"]["increases"]["A"], 5)
    blue = PARTS["GD_ClassMods.Specialization.Spec_AS1_BS2"]["increases"]
    pts_check("Blue top skill L50", 50, blue["A"], 6)
    pts_check("Blue second skill L50", 50, blue["B"], 5)
    purple = PARTS["GD_ClassMods.Specialization.Spec_AS1_BS2_CS3"]["increases"]
    pts_check("Purple skill A L50", 50, purple["A"], 5)
    pts_check("Purple skill B L50", 50, purple["B"], 4)
    pts_check("Purple skill C L50", 50, purple["C"], 4)
    purple_neg = PARTS["GD_ClassMods.Specialization.Spec_AS1_BS2_-CS3"]["increases"]
    pts_check("Purple -3 variant skill C L50 (clamped)", 50, purple_neg["C"], 4)

    # Flats at OP10, gradeCount 5 (A5/B5/C5 parts, definition 0).
    bc = fragment["balanceConstants"]
    U = bc["universalBalanceMultiplierHealthShields"] \
        * bc["universalBalanceScaler"] ** 90
    UR = bc["healthRegenerationScaler"] * bc["universalBalanceScaler"] ** 90

    def flat_check(name, path, slot_name, want, tol_pct=2.0):
        f = next(x for x in CM[path]["flats"] if x["slot"] == slot_name)
        g = f["definitionIncrease"] + 5
        base_u = UR if f["kind"] == "healthRegen" else U
        got = base_u * (f["scale"] + f["perGrade"] * g)
        ok = abs(got - want) <= abs(want) * tol_pct / 100
        print(f"  {'PASS' if ok else 'FAIL'} {name} (grade {g:g} = def "
              f"{f['definitionIncrease']:g} + part 5): got {got:,.0f}, "
              f"documented {want:,}")
        if not ok:
            fails.append(name)

    flat_check("Survivor health OP10",
               "GD_ClassMods.A_Item_Assassin.ClassMod_Assassin_Survivor",
               "PrimaryStatBonus", 1196988)
    flat_check("Survivor regen OP10",
               "GD_ClassMods.A_Item_Assassin.ClassMod_Assassin_Survivor",
               "PrimaryStatBonus02", 31420)
    flat_check("Raider shield OP10",
               "GD_ClassMods.A_Item_Merc.ClassMod_Merc_Raider",
               "StatPenalty", -335157)

    # Non-scaling flats through the C# formula base + perGrade *
    # gradeCount: Blister grenade capacity (+6) and kill-skill
    # duration in solo seconds (+66% = +4.62s; Legendary Reaper
    # +99% = +6.93s at gradeCount 8 = def 3 + part 5).
    def plain_flat_check(name, path, slot_name, want, tol=0.005):
        f = next(x for x in CM[path]["flats"] if x["slot"] == slot_name)
        g = f["definitionIncrease"] + 5
        got = f["base"] + f["perGrade"] * g
        ok = abs(got - want) <= tol
        print(f"  {'PASS' if ok else 'FAIL'} {name} (grade {g:g} = def "
              f"{f['definitionIncrease']:g} + part 5): got {got:.2f}, "
              f"documented {want}")
        if not ok:
            fails.append(name)

    plain_flat_check("Blister grenade capacity",
                     "GD_Lilac_ClassMods.A_Item_Lilac.ClassMod_Psycho_Blister",
                     "PrimaryStatBonus", 6)
    plain_flat_check("Blister kill skill duration (s, +66%)",
                     "GD_Lilac_ClassMods.A_Item_Lilac.ClassMod_Psycho_Blister",
                     "PrimaryStatBonus02", 4.62)
    plain_flat_check("Reaper team kill skill duration (s, +66%)",
                     "GD_Lilac_ClassMods.A_Item_Lilac.ClassMod_Psycho_Reaper",
                     "PrimaryStatBonus", 4.62)
    plain_flat_check("Legendary Reaper team kill skill duration (s, +99%)",
                     "GD_Lobelia_ClassMods.A_Item_Psycho.ClassMod_Psycho_Legendary_Reaper",
                     "PrimaryStatBonus", 6.93)

    print(f"=== Validation {'FAILED: ' + ', '.join(fails) if fails else 'all passed'} ===")
    return not fails


# Definition GradeIncrease sums per (item, slot), recomputed from the
# dumps during generation so validation can cross-check the fragment's
# definitionIncrease fields against the source data.
STAT_DEF_INC = {}


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------

def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--dumps", type=Path, default=DEFAULT_DUMPS)
    ap.add_argument("--ft-dumps", type=Path, default=DEFAULT_FT)
    ap.add_argument("--gameinfo-dumps", type=Path, default=DEFAULT_GAMEINFO)
    ap.add_argument("--out", type=Path, default=DEFAULT_OUT)
    ap.add_argument("--validate-only", action="store_true")
    args = ap.parse_args()

    cm_blocks = {}
    cm_blocks.update(parse_blocks(read_dump_text(
        args.dumps, args.ft_dumps, "ClassModDefinition")))
    cm_blocks.update(parse_blocks(read_dump_text(
        args.dumps, args.ft_dumps, "CrossDLCClassModDefinition")))
    art_blocks = parse_blocks(read_dump_text(
        args.dumps, args.ft_dumps, "ArtifactDefinition"))
    cm_part_blocks = parse_blocks(read_dump_text(
        args.dumps, args.ft_dumps, "ClassModPartDefinition"))
    art_part_blocks = parse_blocks(read_dump_text(
        args.dumps, args.ft_dumps, "ArtifactPartDefinition"))

    cm_wanted, relic_wanted = reachable_definitions(args.gameinfo_dumps)
    warnings = []
    cm_missing = [p for p in cm_wanted if p not in cm_blocks]
    relic_missing = [p for p in relic_wanted if p not in art_blocks]
    for p in cm_wanted:
        if p in cm_blocks:
            for u in parse_upgrades(cm_blocks[p]):
                STAT_DEF_INC[(p, u["slot"])] = \
                    STAT_DEF_INC.get((p, u["slot"]), 0) + u["increase"]

    class_mods = build_class_mods(
        cm_blocks, [p for p in cm_wanted if p in cm_blocks], warnings,
        build_attr_constants(args.ft_dumps),
        kill_skill_base_seconds(args.ft_dumps))
    relics = build_relics(
        art_blocks, [p for p in relic_wanted if p in art_blocks], warnings)

    fragment = {
        "classMods": class_mods,
        "classModParts": build_class_mod_parts(cm_part_blocks, warnings),
        "relics": relics,
        "relicEnableParts": build_relic_enable_parts(art_part_blocks),
        "gradeTables": {
            "relicGradeMin": 0,
            "relicGradeMax": 15,
            "classModItemGrade": [],
            "classModGradeNote": (
                "No level-to-grade table exists in ClassModBalanceDefinition "
                "or InventoryBalanceDefinition: class-mod grade is encoded "
                "entirely in parts (Spec/StatPrimary/StatPrimary02/"
                "StatPenalty GradeIncrease 0..5, Spec skill increases "
                "-3..6) plus definition AttributeSlotUpgrades. Stat/flat "
                "definitionIncrease ranges 0..6 (0/1 common, 3/4/6 on "
                "Lobelia legendaries), so stat gradeCount ranges 0..11; "
                "skill gradeCount ranges 0..6 (Blue spec top skill) and "
                "is 3 for legendary definitions, 0 for Slayer. Stat parts "
                "never activate their slot (bActivateSlot=False on every "
                "stat-part upgrade); stat/flat activation comes from the "
                "definition (definitionActivated). Spec key presence is "
                "activation, including 0/-3 values; Spec_NoSkill emits {}."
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
                "Init(ClassModItemLevel)*scale + perGrade*gradeCount "
                "with ClassModItemLevel = ItemLevel+OPLevel; skill "
                "points = floor(base(UnownedItemLevel) + 0.34*gradeCount) "
                "with base 1/2/3/4 at levels <25/25/38/50 and "
                "UnownedItemLevel = ItemLevel (OP does not add; "
                "Init_BaseSkillPointCalculation compares "
                "UnownedItemLevel, not ClassModItemLevel). "
                "Kill-skill-duration flats are encoded in solo seconds: "
                "the slot adds 0.11*(1+gradeCount) to the kill-skill "
                "duration multiplier (+66% at gradeCount 5, +99% at 8) "
                "and duration = multiplier*(6+players) seconds, so "
                "base = perGrade = 0.77 seconds at the 7s solo base. "
                "Relics "
                "(BaseGrade 0): gradeCount = Theta Upgrade part index "
                "(0..15); bonus = scaleConstant*ItemLevel + "
                "perGrade*gradeCount (OP does not add to relic level); "
                "SlotGrade-driven reload/fire-rate effects use "
                "gradeCount+1 and are encoded as flat effects with "
                "baseConstant = perGrade = the SlotGrade scale."
            ),
        },
        "balanceConstants": build_balance_constants(args.ft_dumps),
    }

    print(f"Class mods: {len(class_mods)}/{len(cm_wanted)} covered"
          + (f"; missing: {cm_missing}" if cm_missing else ""))
    print(f"Relics: {len(relics)}/{len(relic_wanted)} covered"
          + (f"; missing: {relic_missing}" if relic_missing else ""))
    print(f"Class-mod parts: {len(fragment['classModParts'])}; "
          f"relic enable parts: {len(fragment['relicEnableParts'])}")
    for w in warnings:
        print(f"  WARNING: {w}")

    ok = validate(fragment)
    if not args.validate_only:
        args.out.write_text(
            json.dumps(fragment, indent=1, sort_keys=True) + "\n",
            encoding="utf-8")
        print(f"Wrote {args.out}")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
