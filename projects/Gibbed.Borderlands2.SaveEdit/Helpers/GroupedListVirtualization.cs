// Added 2026-12-01 (TJRitz fork): grouped-list virtualization for
// the Backpack and Bank slot lists, shared by both tabs so they
// can never drift apart.
//
// The lists group two levels deep (Weapons / Items / Equipped,
// then the kind inside) with collapsible Expander headers. WPF
// turns virtualization OFF for grouped lists unless
// VirtualizingPanel.IsVirtualizingWhenGrouping is set — and that
// property (like ScrollUnit) only exists in .NET Framework 4.5+,
// while this project compiles against net40, so it cannot be
// written in XAML or C# directly. At runtime the editor runs on
// 4.8 (Windows 10/11), where the property exists, so it is set
// here by reflection. On a machine with only .NET Framework 4.0
// the fields are missing, Attach does nothing, and the lists keep
// the old pixel-scrolling behaviour (CanContentScroll=False in
// the template): slower with hundreds of rows, but correct.
//
// Virtualized group headers are thrown away when they scroll off
// screen, which would forget that a group was collapsed. The
// Expander hook below remembers each group's expanded state by
// its full path ("Weapons/Pistols") and restores it when the
// header is built again.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class GroupedListVirtualization
    {
        private sealed class State
        {
            public readonly Dictionary<string, bool> ExpandedByGroupPath =
                new Dictionary<string, bool>();
        }

        private static readonly ConditionalWeakTable<ListView, State> _States =
            new ConditionalWeakTable<ListView, State>();

        private static readonly DependencyProperty _HookedProperty =
            DependencyProperty.RegisterAttached(
                "CollapseHooked",
                typeof(bool),
                typeof(GroupedListVirtualization),
                new PropertyMetadata(false));

        private static readonly DependencyProperty _IsVirtualizingWhenGrouping =
            GetVirtualizingPanelProperty("IsVirtualizingWhenGroupingProperty");

        private static readonly DependencyProperty _ScrollUnit =
            GetVirtualizingPanelProperty("ScrollUnitProperty");

        private static bool _ClassHandlersRegistered;

        public static bool IsSupported
        {
            get
            {
                return _IsVirtualizingWhenGrouping != null &&
                       _ScrollUnit != null;
            }
        }

        public static void Attach(ListView listView)
        {
            if (listView == null || IsSupported == false)
            {
                return;
            }

            State state;
            if (_States.TryGetValue(listView, out state) == false)
            {
                _States.Add(listView, new State());
            }

            // net40: the IsVirtualizing setter lives on
            // VirtualizingStackPanel (it moved to VirtualizingPanel
            // in 4.5; the 4.5+ runtime forwards it either way).
            VirtualizingStackPanel.SetIsVirtualizing(listView, true);
            listView.SetValue(_IsVirtualizingWhenGrouping, true);
            // Item-aligned scrolling (Terry, Dec 6, 2026):
            // pixel scrolling rests with rows half-clipped
            // at the top of the list. Item units always
            // rest on a row boundary.
            listView.SetValue(
                _ScrollUnit,
                Enum.Parse(_ScrollUnit.PropertyType, "Item"));

            RegisterClassHandlers();

            listView.Loaded += OnListLoaded;
            if (listView.IsLoaded == true)
            {
                EnableLogicalScrolling(listView);
            }
        }

        private static DependencyProperty GetVirtualizingPanelProperty(string fieldName)
        {
            var field = typeof(VirtualizingPanel).GetField(
                fieldName,
                BindingFlags.Public | BindingFlags.Static);
            if (field == null)
            {
                return null;
            }

            return field.GetValue(null) as DependencyProperty;
        }

        private static void OnListLoaded(object sender, RoutedEventArgs e)
        {
            var listView = sender as ListView;
            if (listView != null)
            {
                EnableLogicalScrolling(listView);
            }
        }

        // The list template's ScrollViewer hardcodes
        // CanContentScroll=False (the fallback for .NET 4.0), so
        // flip the live template instance to logical scrolling
        // here. Idempotent: safe on every Loaded.
        private static void EnableLogicalScrolling(ListView listView)
        {
            listView.ApplyTemplate();

            var scrollViewer =
                listView.Template.FindName("PART_ScrollViewer", listView) as ScrollViewer;
            if (scrollViewer == null)
            {
                scrollViewer = FindScrollViewer(listView);
            }

            if (scrollViewer != null)
            {
                scrollViewer.CanContentScroll = true;
            }
        }

        private static ScrollViewer FindScrollViewer(DependencyObject root)
        {
            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                var scrollViewer = child as ScrollViewer;
                if (scrollViewer != null)
                {
                    return scrollViewer;
                }

                scrollViewer = FindScrollViewer(child);
                if (scrollViewer != null)
                {
                    return scrollViewer;
                }
            }

            return null;
        }

        private static void RegisterClassHandlers()
        {
            if (_ClassHandlersRegistered == true)
            {
                return;
            }

            _ClassHandlersRegistered = true;
            EventManager.RegisterClassHandler(
                typeof(Expander),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(OnExpanderLoaded));
        }

        private static void OnExpanderLoaded(object sender, RoutedEventArgs e)
        {
            var expander = sender as Expander;
            if (expander == null ||
                (bool)expander.GetValue(_HookedProperty) == true)
            {
                return;
            }

            // Find the owning slot list and this header's group
            // path. Expanders anywhere else (detail panes, other
            // tabs) have no registered ListView ancestor and are
            // ignored.
            var names = new List<string>();
            ListView listView = null;
            var current = VisualTreeHelper.GetParent(expander);
            while (current != null)
            {
                var groupItem = current as GroupItem;
                if (groupItem != null)
                {
                    var group = groupItem.DataContext as CollectionViewGroup;
                    if (group != null)
                    {
                        names.Add(Convert.ToString(group.Name));
                    }
                }

                listView = current as ListView;
                if (listView != null)
                {
                    break;
                }

                current = VisualTreeHelper.GetParent(current);
            }

            State state;
            if (listView == null ||
                names.Count == 0 ||
                _States.TryGetValue(listView, out state) == false)
            {
                return;
            }

            names.Reverse();
            var key = string.Join("/", names.ToArray());

            bool expanded;
            if (state.ExpandedByGroupPath.TryGetValue(key, out expanded) == true)
            {
                expander.IsExpanded = expanded;
            }

            expander.SetValue(_HookedProperty, true);

            // net40 Expander has Expanded/Collapsed events (no
            // IsExpandedChanged CLR event); both record the state.
            RoutedEventHandler record = (s, args) =>
            {
                state.ExpandedByGroupPath[key] = expander.IsExpanded;
            };
            expander.Expanded += record;
            expander.Collapsed += record;
        }
    }
}
