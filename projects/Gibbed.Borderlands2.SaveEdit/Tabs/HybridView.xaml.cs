using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class HybridView : UserControl
    {
        // Type-to-search for the universal hybrid dropdowns
        // (2026-12-04): every dropdown holds every asset in
        // the game grouped by kind, so typing narrows the
        // open list by friendly name or asset path instead of
        // scrolling the whole pool. Selection still flows
        // through SelectedItem; the text box is display +
        // filter only (its binding is OneWay), so half-typed
        // text can never land in the weapon being built.
        private bool _SyncingComboText;

        // A filter that hides the current pick makes the
        // ComboBox drop its selection (and the TwoWay binding
        // would write null into the weapon). The pick is
        // stashed when filtering starts and restored if the
        // filter eats it; a real user pick always arrives
        // with AddedItems, so it is never overridden.
        private readonly System.Collections.Generic.Dictionary<ComboBox, string>
            _PreFilterSelection =
                new System.Collections.Generic.Dictionary<ComboBox, string>();
        private bool _RestoringSelection;

        // Handlers attach in code, not XAML: MyComboBox has
        // no XAML-settable TextChanged (it rides
        // TextBoxBase.TextChangedEvent), and its
        // OnSelectionChanged swallows empty-selection
        // changes, so the filter-eaten selection is restored
        // synchronously in the text handler below instead of
        // waiting for a SelectionChanged that never comes.
        private readonly System.Collections.Generic.HashSet<ComboBox>
            _HookedCombos = new System.Collections.Generic.HashSet<ComboBox>();

        public HybridView()
        {
            this.InitializeComponent();
            this.Loaded += this.OnHybridViewLoaded;
        }

        private void OnHybridViewLoaded(object sender, RoutedEventArgs e)
        {
            HookCombos(this);
        }

        private void HookCombos(DependencyObject root)
        {
            var combo = root as ComboBox;
            if (combo != null && this._HookedCombos.Add(combo) == true)
            {
                combo.AddHandler(
                    TextBoxBase.TextChangedEvent,
                    new TextChangedEventHandler(this.OnHybridComboTextChanged));
                combo.SelectionChanged += this.OnHybridComboSelectionChanged;
                combo.DropDownClosed += this.OnHybridComboDropDownClosed;
                combo.PreviewKeyDown += this.OnHybridComboPreviewKeyDown;
            }

            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                HookCombos(VisualTreeHelper.GetChild(root, i));
            }
        }

        private void OnHybridComboTextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo == null || this._SyncingComboText == true)
            {
                return;
            }

            var view = combo.ItemsSource as ICollectionView;
            if (view == null)
            {
                return;
            }

            var text = combo.Text;
            var selected = combo.SelectedItem as string;
            var selectedName = selected == null
                ? null
                : HybridViewModel.FriendlyPartName(selected);
            if (string.IsNullOrEmpty(text) == true ||
                string.Equals(text, selectedName, StringComparison.Ordinal) == true ||
                string.Equals(text, selected, StringComparison.Ordinal) == true)
            {
                if (view.Filter != null)
                {
                    view.Filter = null;
                    HybridViewModel.SearchActive = false;
                }

                return;
            }

            if (view.Filter == null)
            {
                this._PreFilterSelection[combo] = selected;
            }

            HybridViewModel.SearchActive = true;
            view.Filter = item => MatchesHybridSearch(item as string, text);

            // The filter refresh can eat the current pick
            // synchronously (and MyComboBox swallows the
            // empty SelectionChanged), so restore it here.
            if (combo.SelectedItem == null)
            {
                string stashed;
                if (this._PreFilterSelection.TryGetValue(combo, out stashed) == true &&
                    stashed != null)
                {
                    this._RestoringSelection = true;
                    try
                    {
                        combo.SelectedItem = stashed;
                    }
                    finally
                    {
                        this._RestoringSelection = false;
                    }
                }
            }

            // Only pop the list open for real typing (the
            // edit box has keyboard focus) — a programmatic
            // text change must never reopen a list the user
            // just closed.
            if (combo.IsDropDownOpen == false &&
                combo.IsKeyboardFocusWithin == true)
            {
                combo.IsDropDownOpen = true;
            }
        }

        private void OnHybridComboSelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo == null || this._RestoringSelection == true)
            {
                return;
            }

            var view = combo.ItemsSource as ICollectionView;
            if (view == null)
            {
                return;
            }

            if (view.Filter != null && e.AddedItems.Count == 0)
            {
                string stashed;
                if (this._PreFilterSelection.TryGetValue(combo, out stashed) == true &&
                    stashed != null)
                {
                    this._RestoringSelection = true;
                    try
                    {
                        combo.SelectedItem = stashed;
                    }
                    finally
                    {
                        this._RestoringSelection = false;
                    }
                }

                return;
            }

            if (view.Filter != null)
            {
                view.Filter = null;
                HybridViewModel.SearchActive = false;
            }

            this._PreFilterSelection.Remove(combo);
        }

        private void OnHybridComboDropDownClosed(
            object sender,
            EventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo == null)
            {
                return;
            }

            var view = combo.ItemsSource as ICollectionView;
            if (view != null && view.Filter != null)
            {
                view.Filter = null;
                HybridViewModel.SearchActive = false;
            }

            // Filter cleared, so the stashed pick is back in
            // the list: restore it if the filter ate it and
            // no new pick replaced it.
            string stashed;
            if (combo.SelectedItem == null &&
                this._PreFilterSelection.TryGetValue(combo, out stashed) == true &&
                stashed != null)
            {
                this._RestoringSelection = true;
                try
                {
                    combo.SelectedItem = stashed;
                }
                finally
                {
                    this._RestoringSelection = false;
                }
            }

            this._PreFilterSelection.Remove(combo);

            // Closed without a pick: the text box goes back to
            // naming the current pick, never the half-typed
            // search.
            var selected = combo.SelectedItem as string;
            var name = HybridViewModel.FriendlyPartName(selected);
            if (string.Equals(combo.Text, name, StringComparison.Ordinal) == false)
            {
                this._SyncingComboText = true;
                try
                {
                    combo.Text = name;
                }
                finally
                {
                    this._SyncingComboText = false;
                }
            }
        }

        // Enter finishes the search: one match left means
        // that match is the pick; otherwise the list just
        // closes with the current pick untouched.
        private void OnHybridComboPreviewKeyDown(
            object sender,
            System.Windows.Input.KeyEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo == null || e.Key != System.Windows.Input.Key.Enter)
            {
                return;
            }

            var view = combo.ItemsSource as ICollectionView;
            if (view != null && view.Filter != null)
            {
                string only = null;
                var count = 0;
                foreach (var item in view)
                {
                    only = item as string;
                    count++;
                    if (count > 1)
                    {
                        break;
                    }
                }

                if (count == 1 && only != null)
                {
                    combo.SelectedItem = only;
                }
            }

            combo.IsDropDownOpen = false;
            e.Handled = true;
        }

        private static bool MatchesHybridSearch(string path, string text)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return false;
            }

            if (path.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            var friendly = HybridViewModel.FriendlyPartName(path);
            return friendly != null &&
                   friendly.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
