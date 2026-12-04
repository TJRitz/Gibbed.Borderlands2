// Phase 1 (unified editor, TJRitz fork): which Borderlands game a
// save / data set belongs to. The shell stays game-agnostic; game
// modules (SaveEdit) and per-game data sets (InfoManager) key off
// this. More games join in later phases (BL3, Wonderlands, BL1...).

namespace Gibbed.Borderlands2.GameInfo
{
    public enum GameKind
    {
        Borderlands2 = 0,
        PreSequel = 1,
        Borderlands1 = 2,
    }
}
