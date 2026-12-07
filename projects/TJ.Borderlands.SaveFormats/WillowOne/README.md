# WillowOne (Borderlands 1) — provenance

`Bl1SaveFile.cs`, `Bl1SaveGame.cs`, `Bl1NewSave.cs`, and
`Bl1ProfileFile.cs` are TJ's own BL1 codec, written for the
TJRitz fork's BL1 phase 1 and moved into TJ's save engine
unchanged (namespace updated to
`TJ.Borderlands.SaveFormats.WillowOne`; the codec's
`SaveFormatException` now resolves to TJ's own exception type in
the parent namespace). The codec has no Gibbed.IO dependency —
System imports only.

`WillowOneSaveFile.cs` is the engine wrapper: original-bytes
preservation for untouched saves, Xbox 360 CON extraction
(unedited CON round-trips verbatim; edited CON exports
unwrapped only, since a CON cannot be re-signed), and typed
helpers. Format contract: `engine/spec/BL1.md`. Known codec
gaps (LE-only writer, UTF-16 handling, bank footer order) are
recorded there as spec unknowns; the wrapper's preservation
covers the writer gap for untouched saves.
