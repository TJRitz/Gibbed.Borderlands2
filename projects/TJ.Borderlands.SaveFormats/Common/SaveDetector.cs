/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using TJ.Borderlands.SaveFormats.WillowOne;

namespace TJ.Borderlands.SaveFormats
{
    public enum SaveKind
    {
        Unknown,
        WillowOne,
        WillowOneCon,
        WillowOneProfile,
        WillowTwo,
        WillowTwoProfile,
        Oak,
    }

    /// <summary>
    /// Identifies a save file's kind from its bytes. Detection is
    /// strict: a kind only counts when its full parser accepts
    /// the bytes, so "detected" always means "opens".
    /// </summary>
    public static class SaveDetector
    {
        public static SaveKind Detect(byte[] data)
        {
            if (data == null || data.Length == 0)
            {
                return SaveKind.Unknown;
            }
            if (OakSaveFile.IsOakSave(data) == true)
            {
                try
                {
                    OakSaveFile.Deserialize(data);
                    return SaveKind.Oak;
                }
                catch
                {
                    return SaveKind.Unknown;
                }
            }
            if (WillowOneSaveFile.IsConContainerBytes(data) == true)
            {
                try
                {
                    WillowOneSaveFile.Deserialize(data);
                    return SaveKind.WillowOneCon;
                }
                catch
                {
                    return SaveKind.Unknown;
                }
            }
            if (Bl1SaveFile.IsBl1Save(data) == true)
            {
                try
                {
                    WillowOneSaveFile.Deserialize(data);
                    return SaveKind.WillowOne;
                }
                catch
                {
                    return SaveKind.Unknown;
                }
            }
            if (Bl1ProfileFile.IsBl1Profile(data) == true)
            {
                return SaveKind.WillowOneProfile;
            }
            try
            {
                WillowTwoSaveFile.Deserialize(data);
                return SaveKind.WillowTwo;
            }
            catch
            {
            }
            try
            {
                WillowTwoProfileFile.Deserialize(data);
                return SaveKind.WillowTwoProfile;
            }
            catch
            {
            }
            return SaveKind.Unknown;
        }

        /// <summary>
        /// Parses any supported save, returning the typed save
        /// object (WillowOneSaveFile, Bl1ProfileFile,
        /// WillowTwoSaveFile, WillowTwoProfileFile or
        /// OakSaveFile). Throws SaveFormatException with a
        /// plain-words message when nothing accepts the bytes.
        /// </summary>
        public static object ParseAny(byte[] data)
        {
            switch (Detect(data))
            {
                case SaveKind.WillowOne:
                case SaveKind.WillowOneCon:
                    return WillowOneSaveFile.Deserialize(data);
                case SaveKind.WillowOneProfile:
                    return Bl1ProfileFile.Parse(data);
                case SaveKind.WillowTwo:
                    return WillowTwoSaveFile.Deserialize(data);
                case SaveKind.WillowTwoProfile:
                    return WillowTwoProfileFile.Deserialize(data);
                case SaveKind.Oak:
                    return OakSaveFile.Deserialize(data);
                default:
                    throw new SaveFormatException(
                        "this file is not a Borderlands save the editor recognizes");
            }
        }

        /// <summary>
        /// Serializes a save object returned by ParseAny.
        /// </summary>
        public static byte[] SerializeAny(object save)
        {
            var willowOne = save as WillowOneSaveFile;
            if (willowOne != null)
            {
                return willowOne.Serialize();
            }
            var willowTwo = save as WillowTwoSaveFile;
            if (willowTwo != null)
            {
                return willowTwo.Serialize();
            }
            var profile = save as WillowTwoProfileFile;
            if (profile != null)
            {
                return profile.Serialize();
            }
            var oak = save as OakSaveFile;
            if (oak != null)
            {
                return oak.Serialize();
            }
            var bl1Profile = save as Bl1ProfileFile;
            if (bl1Profile != null)
            {
                // Bl1ProfileFile edits produce new bytes through
                // its own WithGoldenKeys-style API; an untouched
                // profile re-emits its parsed bytes.
                return bl1Profile.Serialize();
            }
            throw new ArgumentException("unsupported save object", nameof(save));
        }

        /// <summary>
        /// Verifies serialized bytes with the strict parser for
        /// their detected kind (the SafeSaveWriter verifier).
        /// </summary>
        public static void VerifyAny(byte[] data)
        {
            switch (Detect(data))
            {
                case SaveKind.WillowOne:
                case SaveKind.WillowOneCon:
                    WillowOneSaveFile.VerifySerialized(data);
                    return;
                case SaveKind.WillowOneProfile:
                    Bl1ProfileFile.Parse(data);
                    return;
                case SaveKind.WillowTwo:
                    WillowTwoSaveFile.VerifySerialized(data);
                    return;
                case SaveKind.WillowTwoProfile:
                    WillowTwoProfileFile.VerifySerialized(data);
                    return;
                case SaveKind.Oak:
                    OakSaveFile.VerifySerialized(data);
                    return;
                default:
                    throw new SaveCorruptionException(
                        "written bytes are not a recognized save");
            }
        }
    }
}
