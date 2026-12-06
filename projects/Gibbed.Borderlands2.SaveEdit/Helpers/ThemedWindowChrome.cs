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

// Added 2026-12-01 (TJRitz fork): theme-aware title bar for the shell
// window. The OS-coloured caption is replaced with a custom caption
// built on System.Windows.Shell.WindowChrome (set up by
// reflection: the type is .NET 4.5+, this project targets net40): a 34px caption row
// painted from the theme brushes (TjSurface + TjBorder, TjText app
// title), the app icon, and custom minimize /
// maximize / close buttons (styles TjCaptionButtonStyle /
// TjCaptionCloseButtonStyle in App.xaml; the close button keeps the
// standard Windows red hover). Every brush is set with
// SetResourceReference, so the caption recolours live when the theme
// changes, exactly like the rest of the editor.
//
// What WindowChrome keeps for free: drag-move by the caption,
// double-click caption to maximize/restore, Aero snap (drag to edge,
// Win+arrow keys), resize borders (ResizeBorderThickness), the
// right-click / Alt+Space system menu, and the taskbar title
// (window.Title is untouched). The buttons opt into hit-testing with
// WindowChrome.SetIsHitTestVisibleInChrome; everything else in the
// caption row lets drags through.
//
// Maximized compensation: a maximized WindowChrome window extends
// past the screen edges by the resize border, which would clip the
// caption buttons. The root border gets a margin of the resize
// border thickness while maximized (and 0 otherwise), updated on
// StateChanged and Loaded.
//
// Honest caveats:
// - Windows 11 snap-layouts flyout (hovering the maximize button)
//   does not appear: it needs the OS to hit-test the maximize button
//   as HTMAXBUTTON, which custom chrome buttons do not report. Snap
//   by dragging or Win+arrows still works. UseAeroCaptionButtons
//   would restore the flyout but bring back OS-coloured buttons, so
//   it stays off.
// - GlassFrameThickness is 1px so DWM keeps the window drop shadow;
//   the root border paints over that pixel, so no glass shows.
// - All sizes are WPF device-independent units, so the caption scales
//   with the display DPI like the rest of the window; per-monitor
//   DPI behaviour follows the app's existing manifest settings.
// - If anything here throws, Apply restores the plain window: the
//   editor never breaks over its title bar.

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Reflection;
using System.Windows.Shapes;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class ThemedWindowChrome
    {
        private const double _CaptionHeight = 34.0;
        private const double _ResizeBorder = 6.0;

        private const string _MinimizeGlyph = "M 0,6 L 12,6";
        private const string _MaximizeGlyph = "M 1,1 L 11,1 L 11,11 L 1,11 Z";
        private const string _RestoreGlyph = "M 3,3 L 11,3 L 11,11 L 3,11 Z M 1,9 L 1,1 L 9,1 L 9,3 M 3,9 L 1,9";
        private const string _CloseGlyph = "M 1,1 L 11,11 M 11,1 L 1,11";

        public static void Apply(Window window, string appTitle)
        {
            ApplyCore(window, appTitle, false);
        }

        // Added 2026-12-06 (1.4.3): dialog variant for message
        // prompts (ThemedMessageBoxWindow). The full shell chrome
        // made prompts read as two stacked boxes — a TjSurface
        // caption over TjBackground content inside the root border
        // — and its resize border + glass frame made
        // SizeToContent over-size the window, leaving a black
        // strip under the buttons. Dialog mode: close button
        // only (prompts don't minimize or maximize), caption
        // painted TjBackground so title and content are one
        // surface inside the single 1px frame, and zero resize
        // border / glass frame so SizeToContent measures the
        // content exactly.
        //
        // Terry's build #591 test showed that was not enough:
        // the prompt still read as double-boxed (a divider
        // line under the title inside the outer frame) with
        // the black band still under the buttons. Two causes
        // remained. (1) The caption kept its 1px bottom
        // border — a line across the surface that splits the
        // prompt into a title box and a message box. Dialog
        // captions now carry no border at all: one surface,
        // one outer frame. (2) WindowChrome's CaptionHeight
        // is counted twice by SizeToContent (once as content,
        // once as frame), so the window came out one caption
        // height too tall and the leftover strip at the
        // bottom rendered black. Dialog chrome now reserves
        // zero caption height — the caption row is ordinary
        // content, SizeToContent measures the visual tree
        // exactly, and the window hugs its message. Dragging
        // still works: the caption row calls DragMove.
        public static void ApplyDialog(Window window, string appTitle)
        {
            ApplyCore(window, appTitle, true);
        }

        private static void ApplyCore(Window window, string appTitle, bool dialog)
        {
            if (window == null)
            {
                return;
            }

            var content = window.Content as UIElement;
            if (content == null)
            {
                // Caliburn normally sets the content before EnsureWindow
                // returns, but if it ever arrives later, retry once the
                // window has loaded instead of skipping the chrome.
                RoutedEventHandler retry = null;
                retry = (sender, args) =>
                {
                    window.Loaded -= retry;
                    ApplyCore(window, appTitle, dialog);
                };
                window.Loaded += retry;
                return;
            }

            var appliedBorder = content as Border;
            if (appliedBorder != null && (appliedBorder.Tag as string) == "TjThemedChrome")
            {
                return;
            }

            try
            {
                // System.Windows.Shell.WindowChrome only exists in
                // .NET Framework 4.5+ (in 4.0 it lived in the separate
                // Microsoft.Windows.Shell library), and this project
                // compiles against net40, so the chrome is built by
                // reflection. On a true 4.0 runtime the type is
                // missing and the window keeps its OS caption.
                var chrome = CreateWindowChrome(dialog);
                if (chrome == null)
                {
                    return;
                }

                // Caption row: icon, app title + theme name, buttons.
                var captionGrid = new Grid { ClipToBounds = true };
                captionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                captionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
                captionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                if (window.Icon != null)
                {
                    var icon = new Image
                    {
                        Source = window.Icon,
                        Width = 16.0,
                        Height = 16.0,
                        Margin = new Thickness(10.0, 0.0, 6.0, 0.0),
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    Grid.SetColumn(icon, 0);
                    captionGrid.Children.Add(icon);
                }

                var titleText = new TextBlock
                {
                    Text = appTitle,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                titleText.SetResourceReference(TextBlock.ForegroundProperty, "TjText");

                // The caption shows the app title only (Terry,
                // 2026-12-01): the theme name already sits as the big
                // label at the top right of the toolbar, so repeating
                // it here showed it twice.
                var titlePanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(2.0, 0.0, 0.0, 0.0),
                };
                titlePanel.Children.Add(titleText);
                Grid.SetColumn(titlePanel, 1);
                captionGrid.Children.Add(titlePanel);

                var minimizeButton = MakeCaptionButton(
                    "TjCaptionButtonStyle", _MinimizeGlyph, "Minimize",
                    () => window.WindowState = WindowState.Minimized);
                var maximizePath = MakeGlyph(_MaximizeGlyph);
                var maximizeButton = MakeCaptionButton(
                    "TjCaptionButtonStyle", maximizePath, "Maximize",
                    () =>
                    {
                        if (window.WindowState == WindowState.Maximized)
                        {
                            window.WindowState = WindowState.Normal;
                        }
                        else
                        {
                            window.WindowState = WindowState.Maximized;
                        }
                    });
                var closeButton = MakeCaptionButton(
                    "TjCaptionCloseButtonStyle", _CloseGlyph, "Close",
                    () => window.Close());

                var buttonsPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                if (dialog == false)
                {
                    buttonsPanel.Children.Add(minimizeButton);
                    buttonsPanel.Children.Add(maximizeButton);
                }

                buttonsPanel.Children.Add(closeButton);
                Grid.SetColumn(buttonsPanel, 2);
                captionGrid.Children.Add(buttonsPanel);

                var caption = new Border
                {
                    // Dialog captions carry no bottom border:
                    // the divider line split the prompt into a
                    // title box over a message box inside the
                    // outer frame (Terry's build #591 report:
                    // "still double boxed"). One surface, one
                    // frame. The shell keeps its divider.
                    BorderThickness = dialog == true
                        ? new Thickness(0.0)
                        : new Thickness(0.0, 0.0, 0.0, 1.0),
                    Child = captionGrid,
                };
                // Dialog captions paint TjBackground, the same
                // surface as the content, so the prompt reads as
                // one box instead of a title box stacked on a
                // content box (Terry's 1.4.2 report).
                caption.SetResourceReference(
                    Border.BackgroundProperty, dialog == true ? "TjBackground" : "TjSurface");
                caption.SetResourceReference(Border.BorderBrushProperty, "TjBorder");

                if (dialog == true)
                {
                    // Dialog chrome reserves zero caption
                    // height (see CreateWindowChrome), so the
                    // OS no longer drags the window by this
                    // row. DragMove restores it; button clicks
                    // mark the event handled before it bubbles
                    // here, so the close button still clicks.
                    caption.MouseLeftButtonDown += (sender, args) =>
                    {
                        if (args.LeftButton == MouseButtonState.Pressed)
                        {
                            try
                            {
                                window.DragMove();
                            }
                            catch
                            {
                                // DragMove throws if the button
                                // was released mid-gesture; a
                                // missed drag is harmless.
                            }
                        }
                    };
                }

                // Root: caption row over the original shell content,
                // wrapped in a themed 1px window border.
                var rootGrid = new Grid();
                rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(_CaptionHeight) });
                rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
                Grid.SetRow(caption, 0);
                rootGrid.Children.Add(caption);

                var root = new Border
                {
                    BorderThickness = new Thickness(1.0),
                    Child = rootGrid,
                    Tag = "TjThemedChrome",
                };
                root.SetResourceReference(Border.BackgroundProperty, "TjBackground");
                root.SetResourceReference(Border.BorderBrushProperty, "TjBorder");

                // State: maximized margin compensation + glyph swap.
                Action applyState = () =>
                {
                    bool maximized = window.WindowState == WindowState.Maximized;
                    root.Margin = maximized
                        ? new Thickness(_ResizeBorder)
                        : new Thickness(0.0);
                    maximizePath.Data = Geometry.Parse(maximized ? _RestoreGlyph : _MaximizeGlyph);
                    maximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
                };
                window.StateChanged += (sender, args) => applyState();
                window.Loaded += (sender, args) => applyState();

                // Inactive window: caption text dims to the muted tone,
                // like an OS caption losing focus.
                window.Activated += (sender, args) =>
                {
                    titleText.SetResourceReference(TextBlock.ForegroundProperty, "TjText");
                };
                window.Deactivated += (sender, args) =>
                {
                    titleText.SetResourceReference(TextBlock.ForegroundProperty, "TjTextMuted");
                };

                // Everything built: swap the content under the caption
                // and turn the chrome on.
                window.Content = null;
                Grid.SetRow(content, 1);
                rootGrid.Children.Add(content);
                window.Content = root;
                if (window.IsVisible == false)
                {
                    // WindowStyle cannot change once the window is shown;
                    // it is already SingleBorderWindow by default, this
                    // just pins it on the normal pre-show path.
                    window.WindowStyle = WindowStyle.SingleBorderWindow;
                }

                SetWindowChrome(window, chrome);
                applyState();
            }
            catch
            {
                // Never break the editor over its title bar: put the
                // original content back and leave the OS caption.
                try
                {
                    var parent = VisualTreeHelper.GetParent(content) as Panel;
                    if (parent != null)
                    {
                        parent.Children.Remove(content);
                    }

                    window.Content = content;
                }
                catch
                {
                }
            }
        }

        private static Path MakeGlyph(string data)
        {
            var path = new Path
            {
                Data = Geometry.Parse(data),
                Width = 12.0,
                Height = 12.0,
                StrokeThickness = 1.0,
                SnapsToDevicePixels = true,
            };
            // Glyph colour follows the button Foreground, so the close
            // glyph turns white on its red hover (App.xaml styles).
            path.SetBinding(
                Shape.StrokeProperty,
                new Binding("Foreground")
                {
                    RelativeSource = new RelativeSource(
                        RelativeSourceMode.FindAncestor, typeof(Button), 1),
                });
            return path;
        }

        private static Button MakeCaptionButton(string styleKey, string glyph, string toolTip, Action onClick)
        {
            return MakeCaptionButton(styleKey, MakeGlyph(glyph), toolTip, onClick);
        }

        private static Button MakeCaptionButton(string styleKey, Path glyph, string toolTip, Action onClick)
        {
            var button = new Button
            {
                Content = glyph,
                ToolTip = toolTip,
            };

            var style = Application.Current != null
                ? Application.Current.TryFindResource(styleKey) as Style
                : null;
            if (style != null)
            {
                button.Style = style;
            }

            SetIsHitTestVisibleInChrome(button);
            button.Click += (sender, args) => onClick();
            return button;
        }

        private static readonly Type _WindowChromeType =
            typeof(Window).Assembly.GetType("System.Windows.Shell.WindowChrome");

        private static object CreateWindowChrome(bool dialog)
        {
            if (_WindowChromeType == null)
            {
                return null;
            }

            var chrome = Activator.CreateInstance(_WindowChromeType);
            // Dialogs reserve zero caption height. With a
            // caption height set, SizeToContent counts it
            // twice (content plus frame), the window comes
            // out one caption too tall, and the leftover
            // strip under the buttons renders black (Terry's
            // build #591 screenshot). Zero caption height =
            // the caption row is plain content and the window
            // measures exactly its visual tree; the row
            // drags via DragMove instead. The shell keeps
            // its real caption height.
            SetChromeProperty(chrome, "CaptionHeight",
                dialog == true ? 0.0 : _CaptionHeight);
            // Dialogs: no resize border and no glass frame. With
            // either present, SizeToContent over-sizes the window
            // past its content and the leftover strip renders as
            // a black band under the buttons (Terry's 1.4.2
            // report). Zero frame = the window measures exactly
            // its content. The shell keeps its resize border and
            // 1px glass (drop shadow).
            SetChromeProperty(chrome, "ResizeBorderThickness",
                new Thickness(dialog == true ? 0.0 : _ResizeBorder));
            SetChromeProperty(chrome, "GlassFrameThickness",
                new Thickness(dialog == true ? 0.0 : 1.0));
            SetChromeProperty(chrome, "CornerRadius", new CornerRadius(0.0));
            SetChromeProperty(chrome, "UseAeroCaptionButtons", false);
            return chrome;
        }

        private static void SetChromeProperty(object chrome, string name, object value)
        {
            var property = _WindowChromeType.GetProperty(name);
            if (property != null)
            {
                property.SetValue(chrome, value, null);
            }
        }

        private static void SetWindowChrome(Window window, object chrome)
        {
            var method = _WindowChromeType.GetMethod(
                "SetWindowChrome",
                BindingFlags.Public | BindingFlags.Static);
            if (method != null)
            {
                method.Invoke(null, new[] { window, chrome });
            }
        }

        private static void SetIsHitTestVisibleInChrome(UIElement element)
        {
            if (_WindowChromeType == null)
            {
                return;
            }

            var method = _WindowChromeType.GetMethod(
                "SetIsHitTestVisibleInChrome",
                BindingFlags.Public | BindingFlags.Static);
            if (method != null)
            {
                method.Invoke(null, new object[] { element, true });
            }
        }
    }
}
