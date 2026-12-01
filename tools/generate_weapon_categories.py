#!/usr/bin/env python3
"""Generate the explicit weapon balance -> category mapping used by the
Backpack/Bank category resolver.

Every weapon balance in the game data gets an explicit entry, so game
weapons (including Dragon Keep "Rock" gemstones and Fight for Sanctuary
gemstones) are recognized directly instead of falling back to name
guessing. The fallback in the resolver remains only for modded balances
that are not in the game data.

Resolution, per balance in "Weapon Balance.json":
  1. Walk the "base" chain until a balance with "weapon_type" is found;
     that weapon type's "type" field in "Weapon Types.json" is the
     category.
  2. If the chain dead-ends (exactly one balance in the data:
     GD_Anemone_Weapons.A_Weapons_Unique.Pistol_The_Gremlins, which has
     no base and no weapon_type), derive the category from the type
     token in the balance's own asset name ("Pistol_...").

Output: projects/Gibbed.Borderlands2.SaveEdit/Items/WeaponCategoryData.Generated.cs
Run from anywhere; paths are resolved relative to this script.
"""

import json
import os
import sys

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# Phase 1 (unified editor): --game bl2 (default) or --game tps.
GAME = "bl2"
if "--game" in sys.argv:
    GAME = sys.argv[sys.argv.index("--game") + 1]

if GAME == "tps":
    DUMPS = os.path.join(
        REPO, "projects", "Gibbed.Borderlands2.GameInfo", "Resources", "Tps", "Dumps")
    OUT = os.path.join(
        REPO, "projects", "Gibbed.Borderlands2.SaveEdit", "Items",
        "WeaponCategoryDataTps.Generated.cs")
    CLASS_NAME = "WeaponCategoryDataTps"
    GAME_LABEL = "The Pre-Sequel"
else:
    DUMPS = os.path.join(
        REPO, "projects", "Gibbed.Borderlands2.GameInfo", "Resources", "Dumps")
    OUT = os.path.join(
        REPO, "projects", "Gibbed.Borderlands2.SaveEdit", "Items",
        "WeaponCategoryData.Generated.cs")
    CLASS_NAME = "WeaponCategoryData"
    GAME_LABEL = "Borderlands 2"

# Asset-name type tokens, longest first so "AssaultRifle" wins over "AR".
NAME_TOKENS = [
    ("AssaultRifle", "AssaultRifle"),
    ("SniperRifle", "SniperRifle"),
    ("RocketLauncher", "RocketLauncher"),
    ("Pistol", "Pistol"),
    ("Shotgun", "Shotgun"),
    ("SMG", "SMG"),
    ("Sniper", "SniperRifle"),
    ("AR_", "AssaultRifle"),
    ("SG_", "Shotgun"),
    ("RL_", "RocketLauncher"),
    ("Laser", "Laser"),
]


def load(name):
    with open(os.path.join(DUMPS, name), encoding="utf-8-sig") as f:
        return json.load(f)


def resolve(balance_path, balances, types, seen=None):
    seen = seen or set()
    if balance_path in seen:
        return None, "base-chain cycle"
    seen.add(balance_path)
    entry = balances.get(balance_path)
    if entry is None:
        return None, "missing base balance: " + balance_path
    weapon_type_path = entry.get("weapon_type")
    if weapon_type_path:
        type_def = types.get(weapon_type_path)
        if type_def is None:
            return None, "missing weapon type: " + weapon_type_path
        return type_def["type"], "weapon_type"
    base = entry.get("base")
    if base:
        return resolve(base, balances, types, seen)
    # Dead end: derive from the type token in the asset name.
    leaf = balance_path.rsplit(".", 1)[-1]
    for token, category in NAME_TOKENS:
        if leaf.startswith(token) or ("_" + token) in leaf or token in leaf:
            return category, "asset-name token"
    return None, "no base, no weapon_type, no name token"


def main():
    balances = load("Weapon Balance.json")
    types = load("Weapon Types.json")

    mapping = {}
    failures = []
    token_derived = []
    for path in balances:
        category, how = resolve(path, balances, types)
        if category is None:
            failures.append((path, how))
        else:
            mapping[path] = category
            if how == "asset-name token":
                token_derived.append(path)

    # Asset-name-token derivations are the one non-data-derived step;
    # surface them so a future dead-end balance gets reviewed instead
    # of silently token-guessed. Expected today: exactly the Gremlins.
    for path in token_derived:
        print("NOTE asset-name-token derivation: {} -> {}".format(path, mapping[path]))
    expected_token = {
        "GD_Anemone_Weapons.A_Weapons_Unique.Pistol_The_Gremlins",
    } if GAME == "bl2" else set()
    if set(token_derived) != expected_token:
        print("Token-derived set changed; review the new dead-end balances "
              "and update expected_token if they are correct.")
        return 1

    total = len(balances)
    mapped = len(mapping)
    print("weapon balances mapped: {}/{}".format(mapped, total))
    for path, how in failures:
        print("UNRESOLVED: {} ({})".format(path, how))
    if failures:
        print("Refusing to write an incomplete mapping.")
        return 1

    if GAME == "bl2":
        torpedo = "GD_Aster_Weapons.AssaultRifles.AR_Torgue_4_Rock"
        print("Rocket Torpedo balance {} -> {}".format(torpedo, mapping[torpedo]))
        assert mapping[torpedo] == "AssaultRifle"

    lines = []
    lines.append("// <auto-generated>")
    lines.append("// Explicit weapon balance -> category mapping, generated from the")
    lines.append("// game data dumps by tools/generate_weapon_categories.py.")
    lines.append("// Coverage: {}/{} weapon balances mapped; every game weapon is".format(mapped, total))
    lines.append("// recognized directly. Game: {}. Regenerate with:".format(GAME_LABEL))
    lines.append("//   python3 tools/generate_weapon_categories.py" + (" --game tps" if GAME == "tps" else ""))
    lines.append("// Do not edit by hand.")
    lines.append("// </auto-generated>")
    lines.append("")
    lines.append("using System.Collections.Generic;")
    lines.append("using Gibbed.Borderlands2.GameInfo;")
    lines.append("")
    lines.append("namespace Gibbed.Borderlands2.SaveEdit")
    lines.append("{")
    lines.append("    internal static class " + CLASS_NAME)
    lines.append("    {")
    lines.append("        public static readonly Dictionary<string, WeaponType> ByBalance =")
    lines.append("            new Dictionary<string, WeaponType>()")
    lines.append("            {")
    for path in sorted(mapping):
        lines.append('                {{ "{}", WeaponType.{} }},'.format(path, mapping[path]))
    lines.append("            };")
    lines.append("    }")
    lines.append("}")
    lines.append("")

    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines))
    print("wrote {}".format(os.path.relpath(OUT, REPO)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
