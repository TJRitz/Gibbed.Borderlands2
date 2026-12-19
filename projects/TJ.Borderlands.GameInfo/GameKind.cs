// Phase 1 (unified editor, TJRitz fork): which Borderlands game a
// save / data set belongs to. The shell stays game-agnostic; game
// modules (SaveEdit) and per-game data sets (InfoManager) key off
// this. Borderlands 3 joined 2026-12-18; Wonderlands and
// the later games join behind the same seam.

namespace TJ.Borderlands.GameInfo
{
    public enum GameKind
    {
        Borderlands2 = 0,
        PreSequel = 1,
        Borderlands1 = 2,
        Borderlands3 = 3,
    }
}
