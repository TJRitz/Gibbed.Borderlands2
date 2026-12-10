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
                        // Route through WM_SYSCOMMAND so the
                        // work-area maximize interception in
                        // WorkAreaWndProc handles it (see there).
                        var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                        if (_FakeMaximized || window.WindowState == WindowState.Maximized)
                        {
                            PostMessage(handle, 0x0112, new IntPtr(0xF120), IntPtr.Zero);
                        }
                        else
                        {
                            PostMessage(handle, 0x0112, new IntPtr(0xF000), IntPtr.Zero);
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
                    bool maximized = _FakeMaximized || window.WindowState == WindowState.Maximized;
                    root.Margin = maximized == true && chrome != null
                        ? new Thickness(_ResizeBorder)
                        : new Thickness(0.0);
                    maximizePath.Data = Geometry.Parse(maximized ? _RestoreGlyph : _MaximizeGlyph);
                    maximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
                };
                _RefreshChromeState = applyState;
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
                    // Terry, Dec 9 2026: maximized, the editor covered
                    // the Windows taskbar and the auto-hide taskbar
                    // would not reveal over it. The maximized rect
                    // must respect the monitor work area, and with an
                    // auto-hide taskbar it must leave the taskbar's
                    // reveal strip uncovered. The hook is installed
                    // BEFORE SetWindowChrome: HwndSource hooks run
                    // last-added-first, and WindowChrome rewrites
                    // both WM_GETMINMAXINFO and WM_WINDOWPOSCHANGING
                    // sizing (verified Dec 9 2026 — with the hook
                    // installed after the chrome, its values were
                    // correct and the window still landed on the
                    // chrome's rect), so this hook must be added
                    // first to write last. It writes the full
                    // MINMAXINFO, track sizes included, so nothing
                    // else changes.
                    if (dialog == false)
                    {
                        InstallWorkAreaHook(window);
                    }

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

        // WM_GETMINMAXINFO work-area clamp (see the call site in
        // ApplyCore). All values are device pixels, as the message
        // requires. The maximized size is the monitor work area
        // plus the resize-border overhang the root margin already
        // compensates for; with an auto-hide taskbar the edge the
        // taskbar lives on keeps a 2px reveal strip uncovered, so
        // the taskbar stays visible and hoverable exactly like it
        // does over any other maximized window.
        private const int _WmGetMinMaxInfo = 0x0024;
        private const int _MonitorDefaultToNearest = 2;
        private const uint _AbmGetState = 0x00000004;
        private const uint _AbmGetTaskbarPos = 0x00000005;
        private const int _AbsAutohide = 0x00000001;
        private const int _AbeLeft = 0;
        private const int _AbeTop = 1;
        private const int _AbeRight = 2;
        private const int _AbeBottom = 3;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public NativePoint Reserved;
            public NativePoint MaxSize;
            public NativePoint MaxPosition;
            public NativePoint MinTrackSize;
            public NativePoint MaxTrackSize;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect Work;
            public uint Flags;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct AppBarData
        {
            public uint Size;
            public IntPtr Window;
            public uint CallbackMessage;
            public uint Edge;
            public NativeRect Rect;
            public IntPtr Param;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        private static extern IntPtr SHAppBarMessage(uint message, ref AppBarData data);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, ref NativeRect rect);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct WindowPlacement
        {
            public int Length;
            public int Flags;
            public int ShowCmd;
            public NativePoint MinPosition;
            public NativePoint MaxPosition;
            public NativeRect NormalPosition;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetWindowPlacement(IntPtr hwnd, ref WindowPlacement placement);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);


        private static void InstallWorkAreaHook(Window window)
        {
            // Apply can run before or after the window's HWND
            // exists (Caliburn creates the shell window, then the
            // chrome is applied): install immediately when the
            // source is already there, otherwise on
            // SourceInitialized.
            if (InstallWorkAreaHookNow(window) == false)
            {
                EventHandler install = null;
                install = (sender, args) =>
                {
                    window.SourceInitialized -= install;
                    InstallWorkAreaHookNow(window);
                };
                window.SourceInitialized += install;
            }
        }

        private static bool InstallWorkAreaHookNow(Window window)
        {
            try
            {
                var source = PresentationSource.FromVisual(window) as System.Windows.Interop.HwndSource;
                if (source == null)
                {
                    return false;
                }

                // Subclass the window proc instead of adding an
                // HwndSource hook: WindowChrome rewrites the
                // maximized rect inside its own message handling
                // after every HwndSource hook has run (verified
                // Dec 9 2026 in both hook orders — correct values
                // in, chrome's rect out). The chrome worker also
                // subclasses the proc, so this subclass is
                // installed at ApplicationIdle, after the worker
                // exists: as the outermost proc the clamp calls
                // the previous proc first, then has the last
                // write on WM_GETMINMAXINFO and
                // WM_WINDOWPOSCHANGING.
                IntPtr hwnd = source.Handle;
                window.Dispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                    new Action(() =>
                    {
                        try
                        {
                            _WorkAreaProc = WorkAreaWndProc;
                            _PreviousWndProc = SetWindowLongPtr(
                                hwnd, _GwlpWndProc,
                                System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(_WorkAreaProc));
                            if (_PreviousWndProc == IntPtr.Zero)
                            {
                                source.AddHook(WorkAreaHook);
                            }

                        }
                        catch
                        {
                        }
                    }));
                return true;
            }
            catch
            {
                // No hook, no clamp: the window keeps
                // WindowChrome's own maximized sizing, which
                // is the pre-fix behaviour — never break the
                // editor over its title bar.
                return true;
            }
        }

        private const int _GwlpWndProc = -4;

        private delegate IntPtr WndProcDelegate(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        private static WndProcDelegate _WorkAreaProc;
        private static IntPtr _PreviousWndProc;

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr newLong);

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr CallWindowProc(IntPtr prevProc, IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        private static bool _FakeMaximized;
        private static NativeRect _FakeRestoreRect;
        private static Action _RefreshChromeState;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        private static void RefreshMaximizeGlyph(IntPtr hwnd)
        {
            if (_RefreshChromeState != null)
            {
                _RefreshChromeState();
            }
        }

        private static void FakeMaximize(IntPtr hwnd)
        {
            try
            {
                if (_FakeMaximized == false)
                {
                    GetWindowRect(hwnd, ref _FakeRestoreRect);
                }

                IntPtr monitor = MonitorFromWindow(hwnd, _MonitorDefaultToNearest);
                var info = new MonitorInfo();
                info.Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MonitorInfo));
                if (monitor == IntPtr.Zero || GetMonitorInfo(monitor, ref info) == false)
                {
                    return;
                }

                uint dpi = 96;
                try
                {
                    dpi = GetDpiForWindow(hwnd);
                    if (dpi == 0)
                    {
                        dpi = 96;
                    }
                }
                catch
                {
                    dpi = 96;
                }

                int border = (int)Math.Round(_ResizeBorder * dpi / 96.0);
                int x = info.Work.Left - border;
                int y = info.Work.Top - border;
                int cx = info.Work.Right - info.Work.Left + 2 * border;
                int cy = info.Work.Bottom - info.Work.Top + 2 * border;

                var bar = new AppBarData();
                bar.Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(AppBarData));
                int state = SHAppBarMessage(_AbmGetState, ref bar).ToInt32();
                if ((state & _AbsAutohide) != 0)
                {
                    SHAppBarMessage(_AbmGetTaskbarPos, ref bar);
                    switch ((int)bar.Edge)
                    {
                        case _AbeBottom:
                            cy -= 2;
                            break;
                        case _AbeTop:
                            y += 2;
                            cy -= 2;
                            break;
                        case _AbeLeft:
                            x += 2;
                            cx -= 2;
                            break;
                        case _AbeRight:
                            cx -= 2;
                            break;
                    }
                }

                _FakeMaximized = true;
                SetWindowPos(hwnd, IntPtr.Zero, x, y, cx, cy, 0x0004 | 0x0020);
                RefreshMaximizeGlyph(hwnd);
            }
            catch (Exception ex)
            {
                ErrorLog.Log("FakeMaximize failed: " + ex.Message, null);
            }
        }

        private static void FakeRestore(IntPtr hwnd)
        {
            try
            {
                _FakeMaximized = false;
                SetWindowPos(
                    hwnd, IntPtr.Zero,
                    _FakeRestoreRect.Left, _FakeRestoreRect.Top,
                    _FakeRestoreRect.Right - _FakeRestoreRect.Left,
                    _FakeRestoreRect.Bottom - _FakeRestoreRect.Top,
                    0x0004 | 0x0020);
                RefreshMaximizeGlyph(hwnd);
            }
            catch (Exception ex)
            {
                ErrorLog.Log("FakeRestore failed: " + ex.Message, null);
            }
        }

        private static IntPtr WorkAreaWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam)
        {
            // Maximize is intercepted, not clamped: USER and
            // WindowChrome between them re-derive the maximized
            // rect past every MINMAXINFO / WINDOWPOSCHANGING /
            // NCCALCSIZE adjustment (verified Dec 9 2026 — all
            // clamps wrote the right values, the window still
            // landed on the chrome rect, and post-hoc
            // corrections were re-fixed). So SC_MAXIMIZE sizes
            // the window to the work area directly (minus the
            // auto-hide taskbar's reveal strip) without ever
            // entering the maximized state chrome would
            // re-derive from; SC_RESTORE puts back the saved
            // rect. ShowWindow(SW_MAXIMIZE) also arrives as
            // SC_MAXIMIZE, so the caption button, double-click,
            // Win+Up and programmatic maximize all take this
            // path.
            if (msg == 0x0112) // WM_SYSCOMMAND
            {
                int command = wParam.ToInt32() & 0xFFF0;
                if (command == 0xF000) // SC_MAXIMIZE
                {
                    FakeMaximize(hwnd);
                    return IntPtr.Zero;
                }

                if (command == 0xF120 && _FakeMaximized) // SC_RESTORE
                {
                    FakeRestore(hwnd);
                    return IntPtr.Zero;
                }
            }

            if (msg == 0x0216 && _FakeMaximized) // WM_MOVING: user drags the fake-maximized window
            {
                _FakeMaximized = false;
                RefreshMaximizeGlyph(hwnd);
            }

            IntPtr result = CallWindowProc(_PreviousWndProc, hwnd, msg, wParam, lParam);

            if (msg == 0x0005 && _FakeMaximized == false) // WM_SIZE
            {
                // WPF's WindowState setter flips WS_MAXIMIZE
                // directly, so WM_SIZE can arrive with
                // SIZE_RESTORED; ask the placement instead.
                var placement = new WindowPlacement();
                placement.Length = System.Runtime.InteropServices.Marshal.SizeOf(typeof(WindowPlacement));
                bool placementOk = GetWindowPlacement(hwnd, ref placement);
                if (placementOk == false || placement.ShowCmd != 3)
                {
                    return result;
                }

                // A maximize that bypassed WM_SYSCOMMAND (WPF's
                // WindowState setter sets WS_MAXIMIZE directly):
                // convert it to the work-area fake maximize.
                // Deferred so the state change finishes first;
                // WindowState.Normal restores the pre-maximize
                // rect, which FakeMaximize then saves as the
                // restore rect.
                var source = System.Windows.Interop.HwndSource.FromHwnd(hwnd);
                var window = source != null ? source.RootVisual as Window : null;
                if (window != null)
                {
                    window.Dispatcher.BeginInvoke(
                        System.Windows.Threading.DispatcherPriority.Normal,
                        new Action(() =>
                        {
                            if (window.WindowState == WindowState.Maximized)
                            {
                                window.WindowState = WindowState.Normal;
                                FakeMaximize(hwnd);
                            }
                        }));
                }
            }

            if (msg == _WmGetMinMaxInfo || msg == _WmWindowPosChanging)
            {
                bool handled = false;
                WorkAreaHook(hwnd, msg, wParam, lParam, ref handled);
            }

            if (msg == 0x0083 && wParam != IntPtr.Zero) // WM_NCCALCSIZE, wParam=TRUE
            {
                // WindowChrome adjusts the proposed window rect
                // itself in rgrc[0] here (verified Dec 9 2026: the
                // WINDOWPOS said -8/1094 and the window still
                // landed at the chrome's -9/1098). Clamp rgrc[0]
                // after the chain has run so the rect USER
                // applies is the clamped one.
                try
                {
                    var calc = (NcCalcSizeParams)System.Runtime.InteropServices.Marshal.PtrToStructure(
                        lParam, typeof(NcCalcSizeParams));
                    NativeRect proposed = calc.Rect0;
                    IntPtr monitor = MonitorFromWindow(hwnd, _MonitorDefaultToNearest);
                    var info = new MonitorInfo();
                    info.Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MonitorInfo));
                    if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info))
                    {
                        int workHeight = info.Work.Bottom - info.Work.Top;
                        int workWidth = info.Work.Right - info.Work.Left;
                        int height = proposed.Bottom - proposed.Top;
                        int width = proposed.Right - proposed.Left;
                        if (height >= workHeight && width >= workWidth)
                        {
                            uint dpi = 96;
                            try
                            {
                                dpi = GetDpiForWindow(hwnd);
                                if (dpi == 0)
                                {
                                    dpi = 96;
                                }
                            }
                            catch
                            {
                                dpi = 96;
                            }

                            int border = (int)Math.Round(_ResizeBorder * dpi / 96.0);
                            var bar = new AppBarData();
                            bar.Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(AppBarData));
                            int state = SHAppBarMessage(_AbmGetState, ref bar).ToInt32();
                            if ((state & _AbsAutohide) != 0)
                            {
                                SHAppBarMessage(_AbmGetTaskbarPos, ref bar);
                                int maxBottom = info.Work.Bottom + border - 2;
                                int minTop = info.Work.Top - border + 2;
                                int minLeft = info.Work.Left - border + 2;
                                int maxRight = info.Work.Right + border - 2;
                                switch ((int)bar.Edge)
                                {
                                    case _AbeBottom:
                                        if (proposed.Bottom > maxBottom)
                                        {
                                            proposed.Bottom = maxBottom;
                                        }

                                        break;
                                    case _AbeTop:
                                        if (proposed.Top < minTop)
                                        {
                                            proposed.Top = minTop;
                                        }

                                        break;
                                    case _AbeLeft:
                                        if (proposed.Left < minLeft)
                                        {
                                            proposed.Left = minLeft;
                                        }

                                        break;
                                    case _AbeRight:
                                        if (proposed.Right > maxRight)
                                        {
                                            proposed.Right = maxRight;
                                        }

                                        break;
                                }

                                // With WVR_VALIDRECTS (which
                                // WindowChrome returns) USER takes
                                // the window rect from rgrc[1], so
                                // clamp it to the same bounds as
                                // rgrc[0] (verified Dec 9 2026:
                                // rgrc[0] and lppos clamped, window
                                // still landed on the chrome rect
                                // carried in rgrc[1]).
                                NativeRect valid = calc.Rect1;
                                switch ((int)bar.Edge)
                                {
                                    case _AbeBottom:
                                        if (valid.Bottom > maxBottom)
                                        {
                                            valid.Bottom = maxBottom;
                                        }

                                        break;
                                    case _AbeTop:
                                        if (valid.Top < minTop)
                                        {
                                            valid.Top = minTop;
                                        }

                                        break;
                                    case _AbeLeft:
                                        if (valid.Left < minLeft)
                                        {
                                            valid.Left = minLeft;
                                        }

                                        break;
                                    case _AbeRight:
                                        if (valid.Right > maxRight)
                                        {
                                            valid.Right = maxRight;
                                        }

                                        break;
                                }

                                calc.Rect1 = valid;
                                calc.Rect0 = proposed;
                                System.Runtime.InteropServices.Marshal.StructureToPtr(calc, lParam, false);

                                // USER applies the window rect from
                                // lppos, not rgrc[0] — WindowChrome
                                // rewrites lppos to its own maximized
                                // rect here (verified Dec 9 2026), so
                                // clamp lppos to the same bounds.
                                if (calc.WindowPosPtr != IntPtr.Zero)
                                {
                                    var lp = (WindowPos)System.Runtime.InteropServices.Marshal.PtrToStructure(
                                        calc.WindowPosPtr, typeof(WindowPos));
                                    switch ((int)bar.Edge)
                                    {
                                        case _AbeBottom:
                                            if (lp.Y + lp.Height > maxBottom)
                                            {
                                                lp.Height = maxBottom - lp.Y;
                                            }

                                            break;
                                        case _AbeTop:
                                            if (lp.Y < minTop)
                                            {
                                                lp.Height -= minTop - lp.Y;
                                                lp.Y = minTop;
                                            }

                                            break;
                                        case _AbeLeft:
                                            if (lp.X < minLeft)
                                            {
                                                lp.Width -= minLeft - lp.X;
                                                lp.X = minLeft;
                                            }

                                            break;
                                        case _AbeRight:
                                            if (lp.X + lp.Width > maxRight)
                                            {
                                                lp.Width = maxRight - lp.X;
                                            }

                                            break;
                                    }

                                    System.Runtime.InteropServices.Marshal.StructureToPtr(lp, calc.WindowPosPtr, false);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    ErrorLog.Log("WorkAreaHook nccalc clamp failed: " + ex.Message, null);
                }
            }

            return result;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct WindowPos
        {
            public IntPtr Window;
            public IntPtr InsertAfter;
            public int X;
            public int Y;
            public int Width;
            public int Height;
            public uint Flags;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct NcCalcSizeParams
        {
            public NativeRect Rect0;
            public NativeRect Rect1;
            public NativeRect Rect2;
            public IntPtr WindowPosPtr;
        }

        private const int _WmWindowPosChanging = 0x0046;
        private const uint _SwpNoSize = 0x0001;

        private static IntPtr WorkAreaHook(
            IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == _WmWindowPosChanging)
            {
                // WindowChrome re-derives the maximized rect after
                // WM_GETMINMAXINFO (verified Dec 9 2026: the
                // MINMAXINFO values were right and the window still
                // landed 2px too tall), so the final clamp lives
                // here, on the rect actually being applied: a
                // full-work-area-height move (a maximize) may not
                // cover the auto-hide taskbar's reveal strip.
                try
                {
                    var pos = (WindowPos)System.Runtime.InteropServices.Marshal.PtrToStructure(
                        lParam, typeof(WindowPos));
                    if ((pos.Flags & _SwpNoSize) == 0 && pos.Height > 0)
                    {
                        IntPtr monitor = MonitorFromWindow(hwnd, _MonitorDefaultToNearest);
                        var info = new MonitorInfo();
                        info.Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MonitorInfo));
                        if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info))
                        {
                            int workHeight = info.Work.Bottom - info.Work.Top;
                            int workWidth = info.Work.Right - info.Work.Left;
                            if (pos.Height >= workHeight && pos.Width >= workWidth)
                            {
                                uint dpi = 96;
                                try
                                {
                                    dpi = GetDpiForWindow(hwnd);
                                    if (dpi == 0)
                                    {
                                        dpi = 96;
                                    }
                                }
                                catch
                                {
                                    dpi = 96;
                                }

                                int border = (int)Math.Round(_ResizeBorder * dpi / 96.0);
                                var bar = new AppBarData();
                                bar.Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(AppBarData));
                                int state = SHAppBarMessage(_AbmGetState, ref bar).ToInt32();
                                int reserve = (state & _AbsAutohide) != 0 ? 2 : 0;
                                if (reserve > 0)
                                {
                                    SHAppBarMessage(_AbmGetTaskbarPos, ref bar);
                                    switch ((int)bar.Edge)
                                    {
                                        case _AbeBottom:
                                            int maxBottom = info.Work.Bottom + border - reserve;
                                            if (pos.Y + pos.Height > maxBottom)
                                            {
                                                pos.Height = maxBottom - pos.Y;
                                            }

                                            break;
                                        case _AbeTop:
                                            int minTop = info.Work.Top - border + reserve;
                                            if (pos.Y < minTop)
                                            {
                                                pos.Height -= minTop - pos.Y;
                                                pos.Y = minTop;
                                            }

                                            break;
                                        case _AbeLeft:
                                            int minLeft = info.Work.Left - border + reserve;
                                            if (pos.X < minLeft)
                                            {
                                                pos.Width -= minLeft - pos.X;
                                                pos.X = minLeft;
                                            }

                                            break;
                                        case _AbeRight:
                                            int maxRight = info.Work.Right + border - reserve;
                                            if (pos.X + pos.Width > maxRight)
                                            {
                                                pos.Width = maxRight - pos.X;
                                            }

                                            break;
                                    }

                                    System.Runtime.InteropServices.Marshal.StructureToPtr(pos, lParam, false);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    ErrorLog.Log("WorkAreaHook pos clamp failed: " + ex.Message, null);
                }

                return IntPtr.Zero;
            }

            if (msg != _WmGetMinMaxInfo)
            {
                return IntPtr.Zero;
            }

            try
            {
                IntPtr monitor = MonitorFromWindow(hwnd, _MonitorDefaultToNearest);
                if (monitor == IntPtr.Zero)
                {
                    return IntPtr.Zero;
                }

                var info = new MonitorInfo();
                info.Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MonitorInfo));
                if (GetMonitorInfo(monitor, ref info) == false)
                {
                    return IntPtr.Zero;
                }

                uint dpi = 96;
                try
                {
                    dpi = GetDpiForWindow(hwnd);
                    if (dpi == 0)
                    {
                        dpi = 96;
                    }
                }
                catch
                {
                    dpi = 96;
                }

                int border = (int)Math.Round(_ResizeBorder * dpi / 96.0);
                int workWidth = info.Work.Right - info.Work.Left;
                int workHeight = info.Work.Bottom - info.Work.Top;

                var mmi = (MinMaxInfo)System.Runtime.InteropServices.Marshal.PtrToStructure(
                    lParam, typeof(MinMaxInfo));
                mmi.MaxPosition.X = info.Work.Left - info.Monitor.Left - border;
                mmi.MaxPosition.Y = info.Work.Top - info.Monitor.Top - border;
                mmi.MaxSize.X = workWidth + 2 * border;
                mmi.MaxSize.Y = workHeight + 2 * border;

                // Auto-hide taskbar: leave its 2px reveal strip
                // uncovered on the edge it lives on.
                var bar = new AppBarData();
                bar.Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(AppBarData));
                int state = SHAppBarMessage(_AbmGetState, ref bar).ToInt32();
                if ((state & _AbsAutohide) != 0)
                {
                    SHAppBarMessage(_AbmGetTaskbarPos, ref bar);
                    switch ((int)bar.Edge)
                    {
                        case _AbeBottom:
                            mmi.MaxSize.Y -= 2;
                            break;
                        case _AbeTop:
                            mmi.MaxPosition.Y += 2;
                            mmi.MaxSize.Y -= 2;
                            break;
                        case _AbeLeft:
                            mmi.MaxPosition.X += 2;
                            mmi.MaxSize.X -= 2;
                            break;
                        case _AbeRight:
                            mmi.MaxSize.X -= 2;
                            break;
                    }
                }

                // Track sizes mirror what WPF itself would write
                // from the window's Min/Max sizes, so resize limits
                // are unchanged by this hook winning the message.
                var window = System.Windows.Interop.HwndSource.FromHwnd(hwnd) != null
                    ? System.Windows.Interop.HwndSource.FromHwnd(hwnd).RootVisual as Window
                    : null;
                if (window != null)
                {
                    double scale = dpi / 96.0;
                    if (window.MinWidth > 0)
                    {
                        mmi.MinTrackSize.X = (int)Math.Ceiling(window.MinWidth * scale);
                    }

                    if (window.MinHeight > 0)
                    {
                        mmi.MinTrackSize.Y = (int)Math.Ceiling(window.MinHeight * scale);
                    }
                    mmi.MaxTrackSize.X = double.IsInfinity(window.MaxWidth)
                        ? mmi.MaxSize.X
                        : (int)Math.Floor(window.MaxWidth * scale);
                    mmi.MaxTrackSize.Y = double.IsInfinity(window.MaxHeight)
                        ? mmi.MaxSize.Y
                        : (int)Math.Floor(window.MaxHeight * scale);
                }

                System.Runtime.InteropServices.Marshal.StructureToPtr(mmi, lParam, false);
                handled = true;
            }
            catch (Exception ex)
            {
                // Any failure leaves the message to WindowChrome's
                // own sizing (the pre-fix behaviour).
                ErrorLog.Log("WorkAreaHook failed: " + ex.Message, null);
            }

            return IntPtr.Zero;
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
