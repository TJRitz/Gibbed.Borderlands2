# Pick-a-gun / pick-an-item: how the parts are worked out

The New Weapon / New Item picker (Backpack and Bank tabs) lists every
weapon and item in a DLC set by its real in-game name, and picking one
builds a complete, correctly-parted weapon or item — type, balance,
manufacturer, every part, prefix, title — with no hand-picking. The
builder is `Helpers/PickerBuilder.cs`, shared by both tabs. Stored
values stay full asset paths everywhere; only the display changes.

## The three legs (per Terry)

1. **Internal names first.** The fork's dumps carry every part pool
   (`Weapon/Item Balance Part Lists`) and every part's own titles and
   prefixes (`Weapon/Item Parts`, newly embedded as resources with
   `WeaponPartDefinition` / `ItemPartDefinition` + loaders, since they
   were on disk but not loaded). A balance resolves through its base
   chain to a type/item, manufacturers, and one pool per slot — the
   same `Create()` the editor already uses.
2. **Decoded codes as proof.** A published `BL2(...)` code decodes
   (the editor's own `PackedWeapon`/`PackedItem` field order) to the
   exact parts the game puts in the editor. The picker rules were
   checked slot-by-slot against decoded codes (see the validation
   table below). The decoder used is `/tmp/bl2decode.py`, a Python
   re-implementation of the editor's own decode path.
3. **Community homework, used not re-derived.** The BLCM/BLCMods
   wiki "Understanding Item and Weapon Parts Definitions" documents
   where each item type's parts live (shields Alpha=Body,
   Beta=Battery, Gamma=Capacitor, Delta=Accessory,
   Material=Material; class mods Alpha=Specialization,
   Beta=StatPrimary, Gamma=StatPrimary02, Material=StatPenalty;
   grenades/relics in the balance's `PartListCollection`), and
   Helsabot's Gibbed-items guide documents the legitimacy rules
   (purple+ guns have an accessory — the Rapid Infinity is the
   documented exception). The Borderlands Wiki "Shields in
   Borderlands 2" page documents the same four shield components +
   material. The fork's dumps already contain every pool, so no
   weapon/item part list needed a web lookup — the wiki and guides
   were used for slot semantics and legitimacy rules only.

## Default-part rules

The game rolls parts randomly; the picker needs one deterministic
pick per slot. Weapons (`PickDefaultPart`), in order:

1. Empty pool → `"None"` (the slot does not apply, e.g. a pistol
   has no stock).
2. One option → it (body is single-option in 354 of 356 concrete
   balances, material in 355 of 356).
3. Attachment slots (sight, stock, accessory) prefer the `"None"`
   part when the pool offers one: a clean base gun.
4. A part matching the gun's manufacturer (token-equal in the last
   segment).
5. First in pool order.

Elemental does **not** prefer None: Maliwan pools have no None, so
first-in-pool gives Fire for Maliwan and None for everyone else,
which is correct — Maliwan guns are always elemental.

Items take the **first in the pool, per slot, no manufacturer
matching**: the game rolls mixed manufacturers for item parts (the
decoded Bee is a Torgue body with a Tediore battery and capacitor),
so manufacturer matching would be wrong here.

## Prefix precedence — barrel → accessory → elemental

The decoded codes prove the order. The Toothpick's accessory carries
"Deadly" and its element "Incendiary", but the published code's
prefix is the barrel's nameless `Prefix_Gemstone_Rock` — so the
barrel wins. The Harold's barrel has no prefix, so its accessory's
"Double Penetrating" wins. The Infinity's barrel carries "Rapid".
A nameless unique prefix (Gemstone) displays as no prefix word at
all, which is why those guns show bare titles ("Toothpick",
"Peak Opener").

Title: the barrel's own titles (one per manufacturer — pick this
gun's), else the weapon type's titles (generic guns are named by
their type, e.g. a Dahl sniper is a "Callipeen"), else `"None"`.
19 barrels have no titles at all (generic/Bandit/Tediore barrels,
Buzzaxe blades, the Harpoon barrel); those guns fall through to the
type title, and the picker row shows the type name. Do not invent a
unique name for a generic gun.

Items: an item with `HasFullName` (the Bee, the Retainer, every
relic and customization) gets prefix/title `"None"` — the decoded
codes carry `"None"` there. Otherwise the item's own Titles[0] /
Prefixes[0], else the first title/prefix found on the picked parts
in slot order Alpha→Theta→Material (the Bee's title lives on its
Delta/accessory part).

## Validation (Python mirror of the exact C# algorithm)

`/tmp/picker_mirror.py` mirrors `Create()`, the pick rules, the
display names and the DLC indexes line for line, and runs them over
every balance in the dumps. Results:

- **Weapons: 358 balances → 356 listable, 2 not listable.**
  `GD_Anemone_Weapons.A_Weapons_Unique.Pistol_The_Gremlins` has no
  weapon type to resolve (abstract). `GD_Anemone_Weapons.
  AssaultRifle.PeakOpener.AR_PeakOpener` is the Peak Opener's
  *parent* balance — its part list carries only grip/sight/stock,
  no body/barrel/material, so it builds an empty shell; `BuildWeapon`
  returns null for it (validity gate: body/barrel/material must not
  be `"None"`). Its child `AR_Torgue_5_PeakOpener` is the real Peak
  Opener. Every one of the 356 builds has a non-`"None"` type,
  balance, manufacturer, body, barrel and material, and a display
  name.
- **Items: 1,421 balances → 1,722 picker rows, 0 invalid.**
  `GD_ItemGrades.ClassMods.BalDef_ClassMod_AllParts` has no item
  (abstract). 43 balances cover several items each: 36 with nine
  variants (the Dragon Keep class mods — one balance × nine
  alignments) and 7 with three (six Lobelia legendary class mods +
  one Torgue common class mod). Every row builds with a valid item,
  balance, manufacturer and display name.
- **Picker rows per set (weapons):** 0:246, 1:17, 3:7, 4:12, 5:1,
  6:1, 8:8, 9:37, 10:4, 19:1, 22:22.
- **Picker rows per set (items):** 0:1004, 1:79, 2:125, 3:26,
  4:70, 5:17, 6:130, 8:9, 9:77, 10:30, 12:6, 14:6, 18:12, 19:24,
  20:24, 21:12, 22:71. Set 0 is huge because it holds 549
  customizations (skins/heads) — the picker groups by item type so
  they stay findable.

## Decoded-code cross-check

Every decoded part is inside its balance's resolved pool. Where the
pick differs from the published code it is a *valid variant* of the
same gun, not a wrong part — the picker builds the deterministic
default, not the famous roll:

| Code | Exact match | Differs (both in pool) |
| --- | --- | --- |
| Peak Opener (set 22, grade/stage 90) | 14/14 fields | — |
| Toothpick (set 22, grade/stage 90) | 12/14 | grip Vladof→Dahl (manufacturer match), accessory BanditClamp_Damage→Foregrip_Stability (first in pool) |
| Unkempt Harold (set 0, grade/stage 50) | 13/14 | accessory Laser_Double→Bayonet_2, so prefix "Double Penetrating"→"Thrusting": the picker builds a **Thrusting Unkempt Harold**, not the famous Double Penetrating one. Pick Laser_Double from the dropdown for that variant. |
| Rapid Infinity (set 0, grade/stage 50) | 14/14 | — |
| The Bee (shield) | 5/5 slots + title | — (Torgue body, Tediore battery/capacitor, Accessory7_Impact_Legendary, Title_Impact05_Legendary) |
| Retainer (shield) | 5/5 slots + title/prefix | — (Tediore body/battery, Maliwan capacitor, Title_Roid05_Order, Prefix_Balanced_NONE) |
| Hard Carry (relic) | prefix/title `"None"` | — |
| Mouthwash (relic) | prefix/title `"None"` | — |

Grade and game stage stay 0 in a picked weapon/item, exactly like
the old empty New Weapon — sync the level afterwards. UniqueId
stays 0 in the builder; the caller assigns a fresh one when the
slot is added.

## The "prefer None" accessory rule and legendaries

146 balances offer a `"None"` option in accessory1, but only two
legendary balances do: the Infinity
(`Pistol_Vladof_5_Infinity`) and its Lilith twin the Fire Drill
(`Pistol_Vladof_5_Infinity_DD`). The decoded Rapid Infinity code
proves its canonical form has accessory None — Helsabot's
documented exception to "purple+ must have an accessory". The
Harold's accessory pool has **no** None option, so it always gets
an accessory. The rule can never leave another legendary
accessory-less.

## Display format

- **Type / Balance dropdowns:** friendly name + DLC, but only when
  the DLC is exact. A balance belongs to exactly one set, so it
  always gets its DLC; a type or item gets one only when every
  balance using it lives in a single non-base set. Base game (set
  0) gets no suffix — it is the default.
  - `Peak Opener Assault Rifle — Commander Lilith and the Fight for Sanctuary`
  - `Assault Rifle Torgue 5 Peak Opener — Commander Lilith and the Fight for Sanctuary`
  - `Dahl Assault Rifle` (no suffix — Dahl assault rifles span sets 0, 9, 10, 22)
  - `Torgue 5 Calla` (base game, no suffix)
- **Correction to the original brief:** the Peak Opener is **not**
  Digistruct Peak. Its balance is in set 22 = **Commander Lilith
  and the Fight for Sanctuary** (decoded code set_id=22; the Lilith
  code guides confirm). Digistruct Peak is the UVHM2 pack (set 10,
  "Ultimate Upgrade Pack 2").
- **Other part dropdowns:** friendly name only
  (`Dahl Assault Rifle`, `Jakobs Sniper Rifle`).
- **Picker rows:** line 1 = display name (`Peak Opener`,
  `Thrusting Unkempt Harold`), line 2 = friendly balance name
  (`Assault Rifle Torgue 5 Peak Opener`). The popup header names
  the set (`Weapons — Commander Lilith and the Fight for
  Sanctuary`). Rows are grouped by weapon family (Pistols, SMGs,
  Shotguns, Sniper Rifles, Assault Rifles, Launchers) or item type
  (Shields, Grenade Mods, Class Mods, Relics, Usable Items,
  Mission Items, Customizations) — no bare "Other" group: the
  family is resolved through the data (a balance's resolved type,
  a part's class code), so DLC weapons land in their real family.

## Open in Hybrid Editor — items gap

The Hybrid editor is weapons-only: it has no Alpha–Theta item
fields, so the button is enabled for a selected weapon and
disabled for an item (tooltip explains why). Building an item
side to the Hybrid is a follow-up, not silently built here.
