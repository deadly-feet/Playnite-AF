using Playnite.Common;
using Playnite.Native;
using Playnite.Windows;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace Playnite.Controls
{
    public class EmptyWindowAutomationPeer : FrameworkElementAutomationPeer
    {
        private static readonly List<AutomationPeer> emptyList = new List<AutomationPeer>();

        public EmptyWindowAutomationPeer(FrameworkElement owner) : base(owner)
        {
        }

        protected override string GetNameCore()
        {
            return nameof(EmptyWindowAutomationPeer);
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.Window;
        }

        protected override List<AutomationPeer> GetChildrenCore()
        {
            return emptyList;
        }
    }

    [TemplatePart(Name = "PART_ButtonMinimize", Type = typeof(Button))]
    [TemplatePart(Name = "PART_ButtonMaximize", Type = typeof(Button))]
    [TemplatePart(Name = "PART_ButtonClose", Type = typeof(Button))]
    [TemplatePart(Name = "PART_TextTitle", Type = typeof(TextBlock))]
    public class WindowBase : Window, INotifyPropertyChanged
    {
        private const uint ABM_GETAUTOHIDEBAREX = 0x0000000B;
        private const int WM_SIZE = 0x0005;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_MOUSELEAVE = 0x02A3;
        private const int SIZE_MAXIMIZED = 2;
        private const uint TME_LEAVE = 0x00000002;
        private const uint WINEVENT_OUTOFCONTEXT = 0;
        private const int OBJID_WINDOW = 0;
        private const int CHILDID_SELF = 0;

        private enum AppBarEdge : uint
        {
            Left,
            Top,
            Right,
            Bottom
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AppBarData
        {
            public int Size;
            public IntPtr Window;
            public uint CallbackMessage;
            public uint Edge;
            public RECT Bounds;
            public IntPtr Parameter;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TrackMouseEventData
        {
            public uint Size;
            public uint Flags;
            public IntPtr Window;
            public uint HoverTime;
        }

        [DllImport("shell32.dll", EntryPoint = "SHAppBarMessage")]
        private static extern IntPtr ShellAppBarMessage(uint message, ref AppBarData data);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool TrackMouseEvent(ref TrackMouseEventData eventTrack);

        public readonly WindowPositionHandler PositionHandler;
        private readonly EmptyWindowAutomationPeer emptyAutomationPeer;
        private HwndSource hwndSource;
        private bool hasAutoHideTaskbarOnMonitor;
        private bool isRefreshingMaximizedFrame;
        private readonly HashSet<IntPtr> autoHideTaskbarWindows = new HashSet<IntPtr>();
        private IntPtr taskbarWinEventHook;
        private readonly WinEventDelegate taskbarWinEventCallback;
        private readonly Dictionary<int, Action> hotKeyHandlers = new Dictionary<int, Action>();

        private Button MinimizeButton;
        private Button MaximizeButton;
        private Button CloseButton;
        private TextBlock TextTitle;

        public static TextFormattingMode TextFormattingMode { get; private set; } = TextFormattingMode.Ideal;
        public static TextRenderingMode TextRenderingMode { get; private set; } = TextRenderingMode.Auto;
        public event PropertyChangedEventHandler PropertyChanged;
        public readonly Guid Id = Guid.NewGuid();

        public static readonly RoutedEvent ClosedRoutedEvent = EventManager.RegisterRoutedEvent(
            "ClosedRouted",
            RoutingStrategy.Bubble,
            typeof(RoutedEventHandler),
            typeof(WindowBase));

        public event RoutedEventHandler ClosedRouted
        {
            add { AddHandler(ClosedRoutedEvent, value); }
            remove { RemoveHandler(ClosedRoutedEvent, value); }
        }

        public static readonly RoutedEvent LoadedRoutedEvent = EventManager.RegisterRoutedEvent(
            "LoadedRouted",
            RoutingStrategy.Bubble,
            typeof(RoutedEventHandler),
            typeof(WindowBase));

        public event RoutedEventHandler LoadedRouted
        {
            add { AddHandler(LoadedRoutedEvent, value); }
            remove { RemoveHandler(LoadedRoutedEvent, value); }
        }

        public static readonly RoutedEvent ActivatedRoutedEvent = EventManager.RegisterRoutedEvent(
            "ActivatedRouted",
            RoutingStrategy.Bubble,
            typeof(RoutedEventHandler),
            typeof(WindowBase));

        public event RoutedEventHandler ActivatedRouted
        {
            add { AddHandler(ActivatedRoutedEvent, value); }
            remove { RemoveHandler(ActivatedRoutedEvent, value); }
        }

        // The reason we currently don't have accessibility/automation interaface enabled is because of performance.
        // For some reason certain controls, like listviews, degrade a lot performance wise when accessibility is enabled.
        // It doesn't seem to be an issue in Playnite itself from my testing (content of listview basically doesn't matter),
        // so most likely WPF bug.
        protected override AutomationPeer OnCreateAutomationPeer()
        {
            var acc = PlayniteApplication.Current?.AppSettings.AccessibilityInterface;
            if (acc != null)
            {
                switch (acc.Value)
                {
                    case AccessibilityInterfaceOptions.Auto:
                        return Computer.GetScreenReaderActive() ? base.OnCreateAutomationPeer() : emptyAutomationPeer;
                    case AccessibilityInterfaceOptions.AlwaysOn:
                        return base.OnCreateAutomationPeer();
                    case AccessibilityInterfaceOptions.AlwaysOff:
                    default:
                        return emptyAutomationPeer;
                }
            }
            else
            {
                return emptyAutomationPeer;
            }
        }

        public bool HasChildWindow
        {
            get => WindowManager.GetHasChild(this);
        }

        public bool ShowMinimizeButton
        {
            get
            {
                return (bool)GetValue(ShowMinimizeButtonProperty);
            }

            set
            {
                SetValue(ShowMinimizeButtonProperty, value);
            }
        }

        public bool ShowMaximizeButton
        {
            get
            {
                return (bool)GetValue(ShowMaximizeButtonProperty);
            }

            set
            {
                SetValue(ShowMaximizeButtonProperty, value);
            }
        }

        public bool ShowCloseButton
        {
            get
            {
                return (bool)GetValue(ShowCloseButtonProperty);
            }

            set
            {
                SetValue(ShowCloseButtonProperty, value);
            }
        }

        public bool ShowTitle
        {
            get
            {
                return (bool)GetValue(ShowTitleProperty);
            }

            set
            {
                SetValue(ShowTitleProperty, value);
            }
        }

        public bool BlockAltF4
        {
            get
            {
                return (bool)GetValue(BlockAltF4Property);
            }

            set
            {
                SetValue(BlockAltF4Property, value);
            }
        }

        public static readonly DependencyProperty ShowMinimizeButtonProperty =
            DependencyProperty.Register(nameof(ShowMinimizeButton), typeof(bool), typeof(WindowBase), new PropertyMetadata(true, ShowMinimizeButtonPropertyChanged));
        public static readonly DependencyProperty ShowMaximizeButtonProperty =
            DependencyProperty.Register(nameof(ShowMaximizeButton), typeof(bool), typeof(WindowBase), new PropertyMetadata(true, ShowMaximizeButtonPropertyChanged));
        public static readonly DependencyProperty ShowCloseButtonProperty =
            DependencyProperty.Register(nameof(ShowCloseButton), typeof(bool), typeof(WindowBase), new PropertyMetadata(true, ShowCloseButtonPropertyChanged));
        public static readonly DependencyProperty ShowTitleProperty =
            DependencyProperty.Register(nameof(ShowTitle), typeof(bool), typeof(WindowBase), new PropertyMetadata(true, ShowTitlePropertyChanged));
        public static readonly DependencyProperty BlockAltF4Property =
            DependencyProperty.Register(nameof(BlockAltF4), typeof(bool), typeof(WindowBase), new PropertyMetadata(false));

        public bool IsShown { get; private set; }
        public bool WasClosed { get; private set; }
        public IntPtr Handle { get; private set; }
        public bool? DialogResultFixed { get; set; } = null;

        static WindowBase()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(WindowBase), new FrameworkPropertyMetadata(typeof(WindowBase)));
        }

        public WindowBase() : base()
        {
            taskbarWinEventCallback = TaskbarWinEventCallback;
            // Disabled as this breaks combobox binding on multiple places: https://github.com/JosefNemec/Playnite/issues/4385
            // It's originally a fix from: https://github.com/JosefNemec/Playnite/pull/4359
            //Language = XmlLanguage.GetLanguage(Localization.ApplicationLanguageCultureInfo.Name);
            emptyAutomationPeer = new EmptyWindowAutomationPeer(this);
            Style defaultStyle = (Style)Application.Current?.TryFindResource(typeof(WindowBase));
            if (defaultStyle != null)
            {
                Style = defaultStyle;
            }

            if (ThemeManager.ForceLTRLayout)
                FlowDirection = FlowDirection.LeftToRight;

            else if (Localization.IsRightToLeft)
                FlowDirection = FlowDirection.RightToLeft;

            TextOptions.SetTextFormattingMode(this, TextFormattingMode);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode);
            Closed += (_, __) =>
            {
                hwndSource?.RemoveHook(HwndHook);
                if (taskbarWinEventHook != IntPtr.Zero)
                {
                    User32.UnhookWinEvent(taskbarWinEventHook);
                    taskbarWinEventHook = IntPtr.Zero;
                }
                IsShown = false;
                WasClosed = true;
                RaiseEvent(new RoutedEventArgs(ClosedRoutedEvent));
            };

            Loaded += (_, __) =>
            {
                Handle = new WindowInteropHelper(this).Handle;
                hwndSource = HwndSource.FromHwnd(Handle);
                hwndSource.AddHook(HwndHook);
                IsShown = true;
                if (WindowState == WindowState.Maximized && hasAutoHideTaskbarOnMonitor)
                {
                    RefreshMaximizedFrame();
                }
                RaiseEvent(new RoutedEventArgs(LoadedRoutedEvent));
            };

            Activated += (_, __) =>
            {
                RaiseEvent(new RoutedEventArgs(ActivatedRoutedEvent));
            };

            PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.System && e.SystemKey == Key.F4 && BlockAltF4)
                {
                    e.Handled = true;
                }
            };

            // This fixes an issue if SizeToContent is used on windows with custom WindowChrome (all Playnite windows)
            // https://stackoverflow.com/questions/29207331/wpf-window-with-custom-chrome-has-unwanted-outline-on-right-and-bottom
            SourceInitialized += (_, e) =>
            {
                if (SizeToContent == SizeToContent.WidthAndHeight)
                {
                    InvalidateMeasure();
                }
            };

            if (PlayniteApplication.Current?.AppSettings != null)
            {
                if (PlayniteApplication.Current.Mode == SDK.ApplicationMode.Fullscreen)
                {
                    IsHitTestVisible = !PlayniteApplication.Current.AppSettings.Fullscreen.HideMouserCursor;
                }
            }
        }

        public WindowBase(string savePositionName, bool saveSize = true) : this()
        {
            if (PlayniteApplication.Current?.AppSettings != null)
            {
                PositionHandler = new WindowPositionHandler(this, savePositionName, PlayniteApplication.Current.AppSettings.WindowPositions, saveSize);
            }
        }

        public static void SetTextRenderingOptions(TextFormattingModeOptions formatting, TextRenderingModeOptions rendering)
        {
            TextFormattingMode = (TextFormattingMode)formatting;
            TextRenderingMode = (TextRenderingMode)rendering;
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            if (Template != null)
            {
                MinimizeButton = Template.FindName("PART_ButtonMinimize", this) as Button;
                if (MinimizeButton != null)
                {
                    MinimizeButton.Click += MinimizeButton_Click;
                    MinimizeButton.Visibility = ShowMinimizeButton == true ? Visibility.Visible : Visibility.Collapsed;
                }

                MaximizeButton = Template.FindName("PART_ButtonMaximize", this) as Button;
                if (MaximizeButton != null)
                {
                    MaximizeButton.Click += MaximizeButton_Click;
                    MaximizeButton.Visibility = ShowMaximizeButton == true ? Visibility.Visible : Visibility.Collapsed;
                }

                CloseButton = Template.FindName("PART_ButtonClose", this) as Button;
                if (CloseButton != null)
                {
                    CloseButton.Click += CloseButton_Click;
                    CloseButton.Visibility = ShowCloseButton == true ? Visibility.Visible : Visibility.Collapsed;
                }

                TextTitle = Template.FindName("PART_TextTitle", this) as TextBlock;
                if (TextTitle != null)
                {
                    TextTitle.Visibility = ShowTitle == true ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void MaximizeButton_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
            }
            else
            {
                WindowState = WindowState.Maximized;
            }
        }

        private static void ShowTitlePropertyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var window = (WindowBase)sender;
            if (window.TextTitle != null)
            {
                window.TextTitle.Visibility = (bool)e.NewValue == true ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private static void ShowCloseButtonPropertyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var window = (WindowBase)sender;
            if (window.CloseButton != null)
            {
                window.CloseButton.Visibility = (bool)e.NewValue == true ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private static void ShowMaximizeButtonPropertyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var window = (WindowBase)sender;
            if (window.MaximizeButton != null)
            {
                window.MaximizeButton.Visibility = (bool)e.NewValue == true ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private static void ShowMinimizeButtonPropertyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var window = (WindowBase)sender;
            if (window.MinimizeButton != null)
            {
                window.MinimizeButton.Visibility = (bool)e.NewValue == true ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public void OnPropertyChanged([CallerMemberName]string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // WindowChrome makes borderless WPF windows cover the taskbar when maximized.
            // Use the monitor work area so the shell can reveal an auto-hidden taskbar.
            if (msg == 0x0024) // WM_GETMINMAXINFO
            {
                var monitor = User32.MonitorFromWindow(hwnd, MonitorOptions.MONITOR_DEFAULTTONEAREST);
                if (monitor != IntPtr.Zero)
                {
                    var monitorInfo = User32.GetMonitorInfo(monitor);
                    var minMaxInfo = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                    hasAutoHideTaskbarOnMonitor = false;
                    autoHideTaskbarWindows.Clear();
                    minMaxInfo.ptMaxPosition = new POINT(
                        monitorInfo.rcWork.Left - monitorInfo.rcMonitor.Left,
                        monitorInfo.rcWork.Top - monitorInfo.rcMonitor.Top);
                    minMaxInfo.ptMaxSize = new POINT(
                        monitorInfo.rcWork.Right - monitorInfo.rcWork.Left,
                        monitorInfo.rcWork.Bottom - monitorInfo.rcWork.Top);

                    // An auto-hidden taskbar does not reduce rcWork. Leave a one-pixel
                    // strip on its edge so the shell can detect the pointer reaching it.
                    foreach (AppBarEdge edge in Enum.GetValues(typeof(AppBarEdge)))
                    {
                        var appBarData = new AppBarData
                        {
                            Size = Marshal.SizeOf(typeof(AppBarData)),
                            Edge = (uint)edge,
                            Bounds = monitorInfo.rcMonitor
                        };

                        var appBar = ShellAppBarMessage(ABM_GETAUTOHIDEBAREX, ref appBarData);
                        if (appBar == IntPtr.Zero)
                        {
                            continue;
                        }

                        hasAutoHideTaskbarOnMonitor = true;
                        autoHideTaskbarWindows.Add(appBar);

                        switch (edge)
                        {
                            case AppBarEdge.Left:
                                minMaxInfo.ptMaxPosition.X++;
                                minMaxInfo.ptMaxSize.X--;
                                break;
                            case AppBarEdge.Top:
                                minMaxInfo.ptMaxPosition.Y++;
                                minMaxInfo.ptMaxSize.Y--;
                                break;
                            case AppBarEdge.Right:
                                minMaxInfo.ptMaxSize.X--;
                                break;
                            case AppBarEdge.Bottom:
                                minMaxInfo.ptMaxSize.Y--;
                                break;
                        }
                    }

                    Marshal.StructureToPtr(minMaxInfo, lParam, true);
                    handled = true;
                    RegisterTaskbarWinEventHook();
                }
            }

            if (msg == WM_SIZE && wParam.ToInt32() == SIZE_MAXIMIZED &&
                hasAutoHideTaskbarOnMonitor && !isRefreshingMaximizedFrame)
            {
                isRefreshingMaximizedFrame = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(RefreshMaximizedFrame));
            }

            if (hasAutoHideTaskbarOnMonitor && WindowState == WindowState.Maximized && msg == WM_MOUSEMOVE)
            {
                var trackMouse = new TrackMouseEventData
                {
                    Size = (uint)Marshal.SizeOf(typeof(TrackMouseEventData)),
                    Flags = TME_LEAVE,
                    Window = hwnd
                };
                TrackMouseEvent(ref trackMouse);
            }

            if (hasAutoHideTaskbarOnMonitor && WindowState == WindowState.Maximized && msg == WM_MOUSELEAVE)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(RefreshMaximizedFrame));
            }

            if (msg == Winuser.WM_HOTKEY)
            {
                var hotKeyId = wParam.ToInt32();
                if (hotKeyHandlers.TryGetValue(hotKeyId, out var handler))
                {
                    handler();
                    handled = true;
                }
            }

            return IntPtr.Zero;
        }

        private void RegisterTaskbarWinEventHook()
        {
            if (taskbarWinEventHook != IntPtr.Zero || !hasAutoHideTaskbarOnMonitor)
            {
                return;
            }

            taskbarWinEventHook = User32.SetWinEventHook(
                (uint)AppBarEvent.ObjectShow,
                (uint)AppBarEvent.ObjectLocationChange,
                IntPtr.Zero,
                taskbarWinEventCallback,
                0,
                0,
                WINEVENT_OUTOFCONTEXT);
        }

        private void TaskbarWinEventCallback(IntPtr hook, uint eventType, IntPtr window, int objectId,
            int childId, uint eventThread, uint eventTime)
        {
            if ((eventType == (uint)AppBarEvent.ObjectShow || eventType == (uint)AppBarEvent.ObjectLocationChange) &&
                objectId == OBJID_WINDOW && childId == CHILDID_SELF && autoHideTaskbarWindows.Contains(window))
            {
                if (IsVisible && WindowState == WindowState.Maximized && IsAutoHideTaskbarVisible())
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(RefreshMaximizedFrame));
                }
            }
        }

        private bool IsAutoHideTaskbarVisible()
        {
            foreach (var taskbar in autoHideTaskbarWindows)
            {
                if (User32.IsWindowVisible(taskbar) && User32.GetWindowRect(taskbar, out var taskbarBounds) &&
                    taskbarBounds.Width > 1 && taskbarBounds.Height > 1)
                {
                    var monitor = User32.MonitorFromWindow(Handle, MonitorOptions.MONITOR_DEFAULTTONEAREST);
                    if (monitor != IntPtr.Zero)
                    {
                        var monitorBounds = User32.GetMonitorInfo(monitor).rcMonitor;
                        if (taskbarBounds.Left < monitorBounds.Right && taskbarBounds.Right > monitorBounds.Left &&
                            taskbarBounds.Top < monitorBounds.Bottom && taskbarBounds.Bottom > monitorBounds.Top)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private void RefreshMaximizedFrame()
        {
            try
            {
                if (!IsVisible || WindowState != WindowState.Maximized || Handle == IntPtr.Zero ||
                    !User32.GetWindowRect(Handle, out var bounds))
                {
                    return;
                }

                User32.SetWindowPos(Handle, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height,
                    SWP.FRAMECHANGED | SWP.NOCOPYBITS | SWP.NOZORDER | SWP.NOOWNERZORDER | SWP.NOACTIVATE);
                User32.RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero,
                    RDW.INVALIDATE | RDW.FRAME | RDW.ALLCHILDREN | RDW.UPDATENOW);
                InvalidateVisual();
            }
            finally
            {
                isRefreshingMaximizedFrame = false;
            }
        }

        public void RegisterHotKeyHandler(int hotKeyId, HotKey hotKey, Action handler)
        {
            var success = User32.RegisterHotKey(Handle, hotKeyId, (uint)hotKey.Modifiers, (uint)KeyInterop.VirtualKeyFromKey(hotKey.Key));
            if (success)
            {
                hotKeyHandlers.AddOrUpdate(hotKeyId, handler);
            }
            else
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        public void UnregisterHotKeyHandler(int hotKeyId)
        {
            if (!hotKeyHandlers.ContainsKey(hotKeyId))
            {
                return;
            }

            if (WasClosed)
            {
                return;
            }

            var success = User32.UnregisterHotKey(Handle, hotKeyId);
            if (success)
            {
                hotKeyHandlers.Remove(hotKeyId);
            }
            else
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
    }
}
