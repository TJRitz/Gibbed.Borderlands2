"""
Huge Backpack Fix — Borderlands 1 GOTY Enhanced.

Why huge backpacks crash the inventory menu: the game itself
never caps backpack size, but every time the inventory (or
bank deposit) menu opens, it builds one native list entry
for EVERY slot — empty ones included — and plays a
new-slot flourish animation call per slot on first open.
Somewhere past ~160,000 slots that native list work gives
out and the game crashes. Walking around with a 200,000-slot
backpack is fine; opening the menu is what kills it.

What this mod does: before the menu builds its list, the
slot array is trimmed to the items you actually carry plus
a short tail of empty slots (64 by default). The menu only
ever shows a handful of rows at a time, and no menu action
(equip, drop, compare, sell, deposit) ever targets an
empty slot, so nothing is lost — every item stays
reachable by scrolling, and the capacity readout still
shows your real numbers (e.g. "10 / 200000"). The
new-slot flourish is clamped to the visible window so it
stops firing hundreds of thousands of animation calls.

Normal backpacks are untouched: when the empty slots fit
inside the tail (any ordinary backpack — 39 slots has at
most 39 empties), the array passes through unchanged.

How it hooks in (three script hooks, no native hooks):
  1. PRE  StatusMenuExGFxMovie:SetupContainerWithData and
          BankGFxMovie:SetupContainerWithData — trim the
          Things array right before the original body
          builds one native entry per element.
  2. POST StatusMenuExGFxMovie:PrepareListOfAllInventory
          — trim the instance arrays (BackpackThings /
          AllThings) the same way, so no other menu code
          ever sees a capacity-length array.
  3. PRE  StatusMenuExGFxMovie:FlourishNewSlots — clamp
          NewSlotsToShow to 32.

Fallback note: hook 2 alone fixes the inventory page even
if a PRE hook's array-argument edit ever failed to
propagate (the caller passes the already-trimmed instance
array). The bank deposit page builds its array locally
inside extSetupDepositPage, so it relies on hook 1's
argument edit — the documented pyunrealsdk path for
mutating hook arguments. If the bank page ever crashed
while the inventory page worked, that argument edit would
be the thing to re-check.

GOTY Enhanced only: the original 2009 game has no GFx
status menu (its inventory grid only does work per actual
item), so it never had this crash and this mod declares
Enhanced support only.
"""

from mods_base import BoolOption, SliderOption, build_mod, hook
from unrealsdk.hooks import Type

__version_info__: tuple[int, int, int] = (1, 0, 0)
__version__: str = "1.0.0"
__author__: str = "TJ Ritz"

# The visible menu window is 7 rows; 32 keeps the flourish
# animation for everything on screen with margin, without
# an invoke storm.
FLOURISH_CLAMP = 32

TAIL = SliderOption(
    "Empty slots shown",
    64,
    0,
    512,
    step=1,
    is_integer=True,
    description=(
        "Empty backpack slots built in the menu list. Items "
        "always show; this only caps empty rows. Backpacks "
        "whose empty slots fit inside this number are left "
        "completely unchanged."
    ),
)

FLOURISH = BoolOption(
    "New-slot flourish",
    True,
    description=(
        "Play the new-slot animation when the menu opens "
        "(clamped to the visible window so huge backpacks "
        "don't fire it hundreds of thousands of times)."
    ),
)


def _trimmed(things: list) -> list | None:
    """
    Returns items + a short empty tail, or None when the
    array already fits (empty slots within the tail) and
    must pass through untouched.
    """
    tail = int(TAIL.value)
    items = [thing for thing in things if thing is not None]
    empties = len(things) - len(items)
    if empties <= tail:
        return None
    return items + [None] * tail


@hook("WillowGame.StatusMenuExGFxMovie:SetupContainerWithData", Type.PRE)
def _status_list(obj, args, ret, func):
    try:
        trimmed = _trimmed(list(args.Things))
        if trimmed is not None:
            args.Things = trimmed
    except Exception:
        # Never break the menu over this fix: on anything
        # unexpected, the original call runs unmodified.
        pass


@hook("WillowGame.BankGFxMovie:SetupContainerWithData", Type.PRE)
def _bank_list(obj, args, ret, func):
    try:
        trimmed = _trimmed(list(args.Things))
        if trimmed is not None:
            args.Things = trimmed
    except Exception:
        pass


@hook("WillowGame.StatusMenuExGFxMovie:PrepareListOfAllInventory", Type.POST)
def _prepare(obj, args, ret, func):
    try:
        trimmed = _trimmed(list(obj.BackpackThings))
        if trimmed is not None:
            obj.BackpackThings = trimmed
        trimmed = _trimmed(list(obj.AllThings))
        if trimmed is not None:
            obj.AllThings = trimmed
    except Exception:
        pass


@hook("WillowGame.StatusMenuExGFxMovie:FlourishNewSlots", Type.PRE)
def _flourish(obj, args, ret, func):
    try:
        if FLOURISH.value:
            args.NewSlotsToShow = min(args.NewSlotsToShow, FLOURISH_CLAMP)
        else:
            args.NewSlotsToShow = 0
    except Exception:
        pass


build_mod()
