// New file added 2026-12-02 (TJRitz fork): Safe Load marker
// for slots carrying modded/custom content the editor's game
// data does not know (custom balances, parts or items — e.g.
// Arcania weapons). Bulk operations check this marker and skip
// such slots instead of rewriting them.

namespace Gibbed.Borderlands2.SaveEdit
{
    internal interface ICustomUnknownSlot
    {
        bool IsCustomUnknown { get; }
    }
}
