// Phase 1 (unified editor, TJRitz fork): which Borderlands game a
// save / data set belongs to. The shell stays game-agnostic; game
// modules (SaveEdit) and per-game data sets (InfoManager) key off
// this. Borderlands 3 and Wonderlands joined 2026-12-18 and
// Borderlands 4 on 2026-12-19, behind the same seam.

namespace TJ.Borderlands.GameInfo
{
    public enum GameKind
    {
        Borderlands2 = 0,
        PreSequel = 1,
        Borderlands1 = 2,
        Borderlands3 = 3,
        Wonderlands = 4,
        Borderlands4 = 5,
    }
}
