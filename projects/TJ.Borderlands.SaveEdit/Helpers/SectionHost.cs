/* Copyright (c) 2026 TJ Ritz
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

// Added 2026-12-03 (TJRitz fork): explicit hosting for the views
// nested inside the grouped sections (Character, Inventory,
// Progress, Profile). Mirrors the shell's RefreshActiveSectionView:
// locate + bind under a guard, cache successes per view model, and
// show a visible error card (also logged) instead of a silent blank
// when a nested view fails to load.

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    internal static class SectionHost
    {
        private static readonly Dictionary<object, object> _ViewCache =
            new Dictionary<object, object>();

        public static void Host(ContentControl host, object model)
        {
            HostCore(host, model, null);
        }

        // Added 2026-12-06 (1.4.1): hosting for selection-driven
        // detail panes (the selected backpack/bank item). Those
        // used to bind through Caliburn's View.Model convention,
        // so a view-creation failure on selection escaped as an
        // unhandled exception dialog (the 1.4.0 TjComboBox crash
        // surfaced exactly that way). Routing them through this
        // host puts failures on the themed error card + log like
        // every section. A null model clears the pane (nothing
        // selected), which section hosting never needs.
        public static void HostDetail(ContentControl host, object model)
        {
            if (host == null)
            {
                return;
            }

            if (model == null)
            {
                host.Content = null;
                return;
            }

            HostCore(host, model, "Item details");
        }

        private static void HostCore(ContentControl host, object model, string displayName)
        {
            if (host == null || model == null)
            {
                return;
            }

            ErrorLog.LogAction("HOST " + model.GetType().Name);
            object cached;
            if (_ViewCache.TryGetValue(model, out cached) == true)
            {
                host.Content = cached;
                return;
            }

            try
            {
                var view = TjViewLocator.LocateForModel(model) as DependencyObject;
                if (view == null)
                {
                    throw new InvalidOperationException(
                        "No view could be located for " + model.GetType().Name + ".");
                }

                ErrorLog.LogAction("HOST bind " + model.GetType().Name);
                TjViewBinder.Bind(model, view);
                _ViewCache[model] = view;
                ErrorLog.LogAction("HOST content " + model.GetType().Name);
                host.Content = view;
                ErrorLog.LogAction("HOST done " + model.GetType().Name);
            }
            catch (Exception ex)
            {
                var name = displayName ??
                    model.GetType().Name.Replace("ViewModel", string.Empty);
                ErrorLog.Log(
                    "Nested section '" + name + "' failed to load; showing the error card instead.",
                    ex);
                host.Content = BuildErrorView(name, ex);
            }
        }

        private static object BuildErrorView(string name, Exception ex)
        {
            var root = ex;
            while (root.InnerException != null)
            {
                root = root.InnerException;
            }

            var text = new TextBlock
            {
                Text = "The " + name + " panel failed to load: " + root.Message,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8),
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, "TjText");
            return text;
        }
    }
}
