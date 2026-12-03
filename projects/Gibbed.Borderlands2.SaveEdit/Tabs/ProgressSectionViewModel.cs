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

// Added 2026-12-03 (TJRitz fork): the grouped Progress section —
// Missions, Fast Travel, DLC Unlocks, and the new Challenges /
// Lockouts / Exploration panel.

using System.ComponentModel.Composition;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(ProgressSectionViewModel))]
    internal class ProgressSectionViewModel : PropertyChangedBase
    {
        [Import(typeof(MissionViewModel))]
        public MissionViewModel Mission { get; set; }

        [Import(typeof(FastTravelViewModel))]
        public FastTravelViewModel FastTravel { get; set; }

        [Import(typeof(DlcUnlocksViewModel))]
        public DlcUnlocksViewModel DlcUnlocks { get; set; }

        [Import(typeof(ProgressExtrasViewModel))]
        public ProgressExtrasViewModel Extras { get; set; }
    }
}
