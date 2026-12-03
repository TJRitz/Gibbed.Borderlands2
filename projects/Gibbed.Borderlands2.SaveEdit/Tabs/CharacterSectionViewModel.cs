/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

// Added 2026-12-03 (TJRitz fork): the grouped Character section —
// General, Character, Skills, Vehicle, and the new Character
// Details panel (the readable home for what the old Raw tab held:
// playtime, dates, toggles, save identity).

using System.ComponentModel.Composition;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(CharacterSectionViewModel))]
    internal class CharacterSectionViewModel : PropertyChangedBase
    {
        [Import(typeof(GeneralViewModel))]
        public GeneralViewModel General { get; set; }

        [Import(typeof(CharacterViewModel))]
        public CharacterViewModel Character { get; set; }

        [Import(typeof(SkillsViewModel))]
        public SkillsViewModel Skills { get; set; }

        [Import(typeof(VehicleViewModel))]
        public VehicleViewModel Vehicle { get; set; }

        [Import(typeof(CharacterDetailsViewModel))]
        public CharacterDetailsViewModel Details { get; set; }
    }
}
