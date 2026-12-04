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

// New file added 2026-11-29 (TJRitz fork): Skills tab view code-behind.
// Click handling for the skill tiles: left-click adds a point, right-click
// (or the minus button under a tile) removes one.

using System.Windows;
using System.Windows.Input;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class SkillsView
    {
        public SkillsView()
        {
            this.InitializeComponent();
        }

        private static SkillEntryViewModel GetSkill(object sender)
        {
            var element = sender as FrameworkElement;
            if (element == null)
            {
                return null;
            }

            return element.DataContext as SkillEntryViewModel;
        }

        // Hover a skill tile: show what it does in the detail
        // readout, like the game's skill screen.
        private void SkillTile_MouseEnter(object sender, MouseEventArgs e)
        {
            var skill = GetSkill(sender);
            var viewModel = this.DataContext as SkillsViewModel;
            if (skill != null && viewModel != null)
            {
                viewModel.ShowSkillDetail(skill);
            }
        }

        // Left-click a skill tile: add a point.
        private void SkillTile_Click(object sender, RoutedEventArgs e)
        {
            var skill = GetSkill(sender);
            if (skill != null)
            {
                skill.AddPoint();
                var viewModel = this.DataContext as SkillsViewModel;
                if (viewModel != null)
                {
                    viewModel.ShowSkillDetail(skill);
                }
            }
        }

        // Right-click a skill tile: remove a point.
        private void SkillTile_RightClick(object sender, MouseButtonEventArgs e)
        {
            var skill = GetSkill(sender);
            if (skill != null)
            {
                skill.RemovePoint();
                e.Handled = true;
            }
        }

        // The minus button under a skill tile: remove a point.
        private void RemovePoint_Click(object sender, RoutedEventArgs e)
        {
            var skill = GetSkill(sender);
            if (skill != null)
            {
                skill.RemovePoint();
            }
        }
    }
}
