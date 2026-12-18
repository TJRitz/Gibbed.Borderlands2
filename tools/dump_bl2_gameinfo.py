#!/usr/bin/env python3
"""Regenerate TJ GameInfo JSON from an installed Borderlands 2.

Provenance: packages are read from Terry's own Steam install
(Dell build 9218157, verified Dec 18, 2026). Only extracted
structural JSON ships in the editor; raw packages never enter
the repository.

Current state: census + Asset Library spike. The census proves
every class the 19 GameInfo files need is present in the
startup packages, PackageAssetSublibrary objects serialize
LibraryType + AssetPaths directly, PackageAssetLibrary objects
serialize SublibraryLinks in order, and
Default__AssetLibraryManager serializes the six LibraryConfigs
with exact sublibrary/asset bit widths. Full JSON generation
is the next stream; it must reconcile counts (358 weapon
balances, 903 weapon parts, 36 weapon types, 1421 item
balances, 635 item parts) and prove asset-index round-trips
before the Dumps submodule is deleted.

Usage:
  dump_bl2_gameinfo.py census <package-dir>
"""
import collections
import glob
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ue3

NEEDED_CLASSES = [
    "WillowGame.WeaponTypeDefinition",
    "WillowGame.WeaponPartDefinition",
    "WillowGame.WeaponNamePartDefinition",
    "WillowGame.WeaponPartListDefinition",
    "WillowGame.WeaponPartListCollectionDefinition",
    "WillowGame.WeaponBalanceDefinition",
    "WillowGame.InventoryBalanceDefinition",
    "WillowGame.ItemNamePartDefinition",
    "WillowGame.ItemPartListDefinition",
    "WillowGame.ItemPartListCollectionDefinition",
    "WillowGame.CustomizationDefinition",
    "WillowGame.PackageAssetSublibrary",
    "WillowGame.PackageAssetLibrary",
    "WillowGame.DownloadableAssetLibraryDefinition",
]


def census(package_dir):
    totals = collections.Counter()
    for path in sorted(glob.glob(os.path.join(package_dir, "*.upk"))):
        pkg = ue3.Package(path)
        classes = collections.Counter(
            pkg.fullpath(e["class"]) for e in pkg.exports)
        totals.update(classes)
        print(os.path.basename(path), "exports", len(pkg.exports))
    print("\nNeeded classes:")
    missing = []
    for cls in NEEDED_CLASSES:
        print(" ", totals.get(cls, 0), cls)
        if totals.get(cls, 0) == 0:
            missing.append(cls)
    if missing:
        print("MISSING:", ", ".join(missing))
        return 1
    print("All needed classes present.")
    return 0


if __name__ == "__main__":
    if len(sys.argv) == 3 and sys.argv[1] == "census":
        sys.exit(census(sys.argv[2]))
    print(__doc__)
    sys.exit(2)
