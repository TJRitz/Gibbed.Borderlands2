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
        // prompts (ThemedMessageBoxWindow) and the BL1 gear
        // picker. Close button only (prompts don't minimize
        // or maximize), caption painted TjBackground with no
        // divider border, so title and content are one surface
        // inside the single 1px frame; the caption row drags
        // the window via DragMove.
        //
        // The black band under the buttons (Terry's builds
        // #591 and #595) survived two rounds of frame tuning,
        // so here is the mechanism, proven on the #595
        // screenshot: the band is exactly one caption height
        // tall (35px = the 34px caption row + the 1px frame),
        // and the frame's bottom border line is visible ABOVE
        // it — the themed surface ends, and the strip below
        // sits outside the client area but inside the window
        // rectangle, unpainted, so it renders black. The
        // reflection that zeroes CaptionHeight /
        // ResizeBorderThickness / GlassFrameThickness does
        // land (verified against the runtime type, and now
        // read back at runtime — see SetChromeProperty), but
        // WPF's SizeToContent first measure still accounts a
        // WindowChrome window with stale non-client sizing:
        // the window comes out one caption height taller than
        // its client area no matter what the chrome values
        // say. This is a known WPF bug class (a re-measure
        // after activation also clears it).
        //
        // The fix removes the mechanism instead of tuning it:
        // an auto-sized dialog (SizeToContent, i.e. every
        // message prompt) gets NO WindowChrome and NO OS
        // frame at all — WindowStyle.None — so there is no
        // non-client area for the first measure to
        // mis-account, and on Loaded the window's size is
        // snapped to the measured visual tree and pinned
        // (SizeToContent.Manual), so the window is exactly
        // its content by construction. A fixed-size dialog
        // (the gear picker, explicit Width/Height) keeps
        // WindowChrome — explicit sizes don't mis-measure —
        // and gets its resize border back so it can be
        // dragged bigger like any window. Trade-off, stated
        // plainly: borderless prompts lose the DWM drop
        // shadow; the 1px themed frame carries the edge.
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
                // An auto-sized dialog (SizeToContent, every
                // message prompt) takes the borderless path:
                // no WindowChrome, WindowStyle.None, size
                // snapped to the visual tree on Loaded (see
                // ApplyDialog). WindowStyle can only change
                // before the window is shown; ApplyDialog is
                // called from the dialog constructors, so the
                // pre-show path is the one that runs. A dialog
                // that somehow arrives already visible keeps
                // the chrome path instead of failing.
                var autoSizedDialog = dialog == true &&
                    window.SizeToContent != SizeToContent.Manual &&
                    window.IsVisible == false;

                // System.Windows.Shell.WindowChrome only exists in
                // .NET Framework 4.5+ (in 4.0 it lived in the separate
                // Microsoft.Windows.Shell library), and this project
                // compiles against net40, so the chrome is built by
                // reflection. On a true 4.0 runtime the type is
                // missing and the window keeps its OS caption.
                // Borderless dialogs need no chrome object at
                // all; the caption row and DragMove below are
                // plain WPF.
                var chrome = autoSizedDialog == true
                    ? null
                    : CreateWindowChrome(dialog);
                if (autoSizedDialog == false && chrome == null)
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
                // The margin compensates a maximized WindowChrome
                // window extending past the screen edges;
                // borderless dialogs never maximize, so they
                // keep a zero margin.
                Action applyState = () =>
                {
                    bool maximized = window.WindowState == WindowState.Maximized;
                    root.Margin = maximized == true && chrome != null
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
                    // WindowStyle cannot change once the window is shown.
                    // Auto-sized dialogs go borderless (no OS frame,
                    // no non-client area to mis-measure); every
                    // other window pins SingleBorderWindow, which
                    // is already the default on the pre-show path.
                    window.WindowStyle = autoSizedDialog == true
                        ? WindowStyle.None
                        : WindowStyle.SingleBorderWindow;
                }

                if (chrome != null)
                {
                    SetWindowChrome(window, chrome);
                }
                else
                {
                    // Borderless auto-sized dialog: pin the size
                    // to the measured visual tree once loaded,
                    // so the window is exactly its content —
                    // no leftover strip can survive. Two-pass
                    // measure: the first pass finds the width
                    // the wrapped message wants (clamped to
                    // the window's Min/Max), the second
                    // measures the height at that exact width.
                    // Left/Top shift by half the size change so
                    // the dialog stays centred where
                    // WindowStartupLocation put it.
                    RoutedEventHandler snapSize = null;
                    snapSize = (sender, args) =>
                    {
                        window.Loaded -= snapSize;
                        try
                        {
                            root.Measure(new Size(window.MaxWidth, window.MaxHeight));
                            var width = Math.Max(window.MinWidth,
                                Math.Min(window.MaxWidth, root.DesiredSize.Width));
                            root.Measure(new Size(width, window.MaxHeight));
                            var height = Math.Max(window.MinHeight,
                                Math.Min(window.MaxHeight, root.DesiredSize.Height));
                            var oldWidth = window.ActualWidth;
                            var oldHeight = window.ActualHeight;
                            window.SizeToContent = SizeToContent.Manual;
                            window.Width = width;
                            window.Height = height;
                            if (double.IsNaN(window.Left) == false &&
                                double.IsNaN(window.Top) == false)
                            {
                                window.Left -= (width - oldWidth) / 2.0;
                                window.Top -= (height - oldHeight) / 2.0;
                            }
                        }
                        catch
                        {
                            // A failed snap leaves the
                            // SizeToContent size, which is
                            // already borderless-exact; never
                            // break the prompt over sizing.
                        }
                    };
                    window.Loaded += snapSize;
                }

                if (dialog == true)
                {
                    // Esc closes every dialog. The message
                    // prompts also carry IsCancel buttons;
                    // closing here answers the same way (the
                    // prompt's OnClosing maps a buttonless
                    // close to the Esc result), and the gear
                    // picker gains the Esc-to-close every
                    // dialog should have.
                    window.PreviewKeyDown += (sender, args) =>
                    {
                        if (args.Key == Key.Escape)
                        {
                            args.Handled = true;
                            window.Close();
                        }
                    };
                }

                applyState();
            }
            catch
            {
                // Never break the editor over its title bar: put the
                // original content back and leave the OS caption.
                // A borderless dialog whose chrome build failed
                // mid-swap must get its OS frame back too, or
                // it would show frameless with no caption.
                try
                {
                    var parent = VisualTreeHelper.GetParent(content) as Panel;
                    if (parent != null)
                    {
                        parent.Children.Remove(content);
                    }

                    window.Content = content;
                    if (window.IsVisible == false)
                    {
                        window.WindowStyle = WindowStyle.SingleBorderWindow;
                    }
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
            // Dialogs reserve zero caption height: the caption
            // row is plain content and drags via DragMove. The
            // shell keeps its real caption height (OS drag,
            // double-click maximize, snap).
            SetChromeProperty(chrome, "CaptionHeight",
                dialog == true ? 0.0 : _CaptionHeight);
            // Resize border + 1px glass (drop shadow) for the
            // shell and for fixed-size dialogs (the gear
            // picker, which should drag-resize like any
            // window). Auto-sized dialogs never reach this
            // code — they take the borderless path in
            // ApplyCore, because SizeToContent mis-measures
            // WindowChrome windows no matter what these
            // values say (see ApplyDialog).
            SetChromeProperty(chrome, "ResizeBorderThickness",
                new Thickness(_ResizeBorder));
            SetChromeProperty(chrome, "GlassFrameThickness",
                new Thickness(1.0));
            SetChromeProperty(chrome, "CornerRadius", new CornerRadius(0.0));
            SetChromeProperty(chrome, "UseAeroCaptionButtons", false);
            return chrome;
        }

        // Set a WindowChrome property by reflection and READ
        // IT BACK. The black-band hunt burned two builds on
        // the question "did the set land?"; a silent no-op
        // (missing property, setter refusing the value) now
        // lands in the error log with the property name
        // instead of failing invisibly.
        private static void SetChromeProperty(object chrome, string name, object value)
        {
            var property = _WindowChromeType.GetProperty(name);
            if (property == null)
            {
                ErrorLog.Log(
                    "ThemedWindowChrome: WindowChrome has no property '" + name +
                    "' on this runtime; the themed title bar may size wrong.",
                    null);
                return;
            }

            property.SetValue(chrome, value, null);
            var readBack = property.GetValue(chrome, null);
            if (object.Equals(readBack, value) == false)
            {
                ErrorLog.Log(
                    "ThemedWindowChrome: WindowChrome." + name + " read back as '" +
                    readBack + "' after setting '" + value +
                    "'; the themed title bar may size wrong.",
                    null);
            }
        }

        private static void SetWindowChrome(Window window, object chrome)
        {
            var method = _WindowChromeType.GetMethod(
                "SetWindowChrome",
                BindingFlags.Public | BindingFlags.Static);
            if (method == null)
            {
                ErrorLog.Log(
                    "ThemedWindowChrome: WindowChrome.SetWindowChrome is missing on this runtime; windows keep their OS frame sizing.",
                    null);
                return;
            }

            method.Invoke(null, new[] { window, chrome });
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
            if (method == null)
            {
                ErrorLog.Log(
                    "ThemedWindowChrome: WindowChrome.SetIsHitTestVisibleInChrome is missing on this runtime; caption buttons may not click.",
                    null);
                return;
            }

            method.Invoke(null, new object[] { element, true });
        }
    }
}
