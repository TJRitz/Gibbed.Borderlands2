"""
Move In Fight For Your Life — Borderlands 1 (both editions).

In stock Borderlands 1, getting downed locks you in place:
the injured state (WillowPawn.injured.BeginState) writes
AccelRate = 0, so the pawn cannot accelerate at all until
it is revived. Borderlands 2 lets you crawl; Borderlands 1
does not.

What this mod does: while a player pawn is in the injured
state (bInjuredState == 1), it restores AccelRate to the
class default (2048) and caps GroundSpeed at a crawl
(175 by default — about crouch speed, 440 x 0.4 = 176).
The cap is re-applied after the game's own movement update
every tick, so the game's per-tick speed recompute cannot
undo it. The moment the pawn leaves the injured state
(Second Wind, revive, bleed-out), nothing is touched: the
game's own GoFromInjuredToHealthy restores AccelRate and
the next movement update recomputes full GroundSpeed.

How it hooks in (one script hook, no native hooks):
  POST WillowGame.WillowPawn:UpdateMovementAttributes —
  the native per-tick movement recompute. After it runs,
  if the pawn is a player pawn in the injured state,
  AccelRate is restored when zeroed and GroundSpeed is
  capped at the crawl speed.

Fail-open: any unexpected error leaves the pawn exactly
as the game made it — worst case, stock behavior.

Both editions: Original GOTY and GOTY Enhanced gate
movement with the same injured.BeginState AccelRate = 0
write and the same defaults (verified from both games'
WillowGame packages), so one mod serves both.

Co-op note: movement is host-authoritative. The crawl
works fully when the host runs the mod; a guest running
it alone still gets local prediction help, but the host
has the final say on positions.
"""

from mods_base import SliderOption, build_mod, hook
from unrealsdk.hooks import Type

__version_info__: tuple[int, int, int] = (1, 0, 0)
__version__: str = "1.0.0"
__author__: str = "TJ Ritz"

# Engine.Pawn class default; injured.BeginState zeroes it,
# GoFromInjuredToHealthy restores exactly this value.
DEFAULT_ACCEL_RATE = 2048.0

CRAWL_SPEED = SliderOption(
    "Crawl speed",
    175,
    25,
    440,
    step=5,
    is_integer=True,
    description=(
        "How fast you crawl while downed. 175 is about "
        "crouch speed (the Borderlands 2 crawl feel); "
        "440 is full run speed. Applies while in Fight "
        "For Your Life only — normal movement is "
        "untouched."
    ),
)


def _is_player_pawn(obj) -> bool:
    """True when obj's class chain includes WillowPlayerPawn."""
    try:
        cls = obj.Class
        while cls is not None:
            if str(cls.Name) == "WillowPlayerPawn":
                return True
            cls = cls.SuperField
        return False
    except Exception:
        # If the class walk fails, treat the pawn as a
        # player pawn: capping a downed NPC's speed is
        # harmless, missing the player would break the mod.
        return True


@hook("WillowGame.WillowPawn:UpdateMovementAttributes", Type.POST)
def _crawl(obj, args, ret, func):
    try:
        if int(obj.bInjuredState) != 1:
            return
        if not _is_player_pawn(obj):
            return
        if float(obj.AccelRate) <= 0.0:
            obj.AccelRate = DEFAULT_ACCEL_RATE
        crawl = float(CRAWL_SPEED.value)
        if float(obj.GroundSpeed) > crawl:
            obj.GroundSpeed = crawl
    except Exception:
        # Never break movement over this mod: on anything
        # unexpected, the pawn keeps the game's values.
        pass


build_mod()
