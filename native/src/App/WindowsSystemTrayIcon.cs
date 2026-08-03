// SPDX-License-Identifier: MPL-2.0
using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace TheNotepad.App
{
    /// <summary>
    /// Dependency-free Windows notification-area icon implemented with
    /// Shell_NotifyIcon. Construct and dispose it on the WPF dispatcher thread.
    /// </summary>
    public sealed class WindowsSystemTrayIcon : ISystemTrayIcon
    {
        private const int TrayCallbackMessage = 0x8000 + 82;
        private const int WindowMessageNull = 0x0000;
        private const int WindowMessageLeftButtonUp = 0x0202;
        private const int WindowMessageLeftButtonDoubleClick = 0x0203;
        private const int WindowMessageRightButtonUp = 0x0205;
        private const int WindowMessageContextMenu = 0x007B;
        private const int NotifyIconSelect = 0x0400;
        private const int NotifyIconKeySelect = 0x0401;

        private const uint NotifyIconAdd = 0x00000000;
        private const uint NotifyIconModify = 0x00000001;
        private const uint NotifyIconDelete = 0x00000002;
        private const uint NotifyIconSetVersion = 0x00000004;
        private const uint NotifyIconMessage = 0x00000001;
        private const uint NotifyIconIcon = 0x00000002;
        private const uint NotifyIconTip = 0x00000004;
        private const uint NotifyIconVersion4 = 4;

        private const uint MenuString = 0x00000000;
        private const uint MenuSeparator = 0x00000800;
        private const uint TrackRightButton = 0x0002;
        private const uint TrackReturnCommand = 0x0100;

        private const uint CommandOpen = 1001;
        private const uint CommandShowStickies = 1002;
        private const uint CommandHideStickies = 1003;
        private const uint CommandExit = 1004;

        private readonly HwndSource _messageSource;
        private readonly uint _taskbarCreatedMessage;
        private readonly IntPtr _iconHandle;
        private readonly bool _ownsIconHandle;
        private string _toolTip;
        private bool _visible;
        private bool _disposed;

        public WindowsSystemTrayIcon(string toolTip, string executablePath)
        {
            _toolTip = NormalizeToolTip(toolTip);

            HwndSourceParameters parameters = new HwndSourceParameters(
                "The Notepad notification area");
            parameters.Width = 1;
            parameters.Height = 1;
            parameters.PositionX = -32000;
            parameters.PositionY = -32000;
            parameters.WindowStyle = unchecked((int)0x80000000); // WS_POPUP
            parameters.ExtendedWindowStyle = 0x00000080; // WS_EX_TOOLWINDOW

            _messageSource = new HwndSource(parameters);
            _messageSource.AddHook(WindowProcedure);
            _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");

            bool ownsIcon;
            _iconHandle = LoadApplicationIcon(executablePath, out ownsIcon);
            _ownsIconHandle = ownsIcon;
        }

        public event EventHandler OpenEditorRequested;
        public event EventHandler ShowAllStickiesRequested;
        public event EventHandler HideAllStickiesRequested;
        public event EventHandler ExitRequested;

        public bool IsVisible
        {
            get { return _visible; }
        }

        public void Show()
        {
            InvokeOnDispatcher(
                delegate
                {
                    ThrowIfDisposed();
                    if (_visible)
                    {
                        return;
                    }

                    if (!AddIcon())
                    {
                        throw new InvalidOperationException(
                            "Windows did not add The Notepad to the notification area.");
                    }

                    _visible = true;
                });
        }

        public void Hide()
        {
            InvokeOnDispatcher(
                delegate
                {
                    if (_disposed || !_visible)
                    {
                        return;
                    }

                    NotifyIconData data = CreateIconData();
                    ShellNotifyIcon(NotifyIconDelete, ref data);
                    _visible = false;
                });
        }

        public void SetToolTip(string text)
        {
            string normalized = NormalizeToolTip(text);
            InvokeOnDispatcher(
                delegate
                {
                    ThrowIfDisposed();
                    _toolTip = normalized;
                    if (_visible)
                    {
                        NotifyIconData data = CreateIconData();
                        data.Flags = NotifyIconTip;
                        ShellNotifyIcon(NotifyIconModify, ref data);
                    }
                });
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            InvokeOnDispatcher(DisposeCore);
        }

        private bool AddIcon()
        {
            NotifyIconData data = CreateIconData();
            data.Flags = NotifyIconMessage | NotifyIconIcon | NotifyIconTip;
            if (!ShellNotifyIcon(NotifyIconAdd, ref data))
            {
                return false;
            }

            data.TimeoutOrVersion = NotifyIconVersion4;
            ShellNotifyIcon(NotifyIconSetVersion, ref data);
            return true;
        }

        private NotifyIconData CreateIconData()
        {
            NotifyIconData data = new NotifyIconData();
            data.Size = (uint)Marshal.SizeOf(typeof(NotifyIconData));
            data.WindowHandle = _messageSource.Handle;
            data.Identifier = 1;
            data.CallbackMessage = TrayCallbackMessage;
            data.IconHandle = _iconHandle;
            data.ToolTip = _toolTip;
            data.BalloonText = string.Empty;
            data.BalloonTitle = string.Empty;
            return data;
        }

        private IntPtr WindowProcedure(
            IntPtr windowHandle,
            int message,
            IntPtr wordParameter,
            IntPtr longParameter,
            ref bool handled)
        {
            if (message == _taskbarCreatedMessage && _visible)
            {
                try
                {
                    AddIcon();
                }
                catch
                {
                }

                handled = true;
                return IntPtr.Zero;
            }

            if (message != TrayCallbackMessage)
            {
                return IntPtr.Zero;
            }

            int notification = unchecked((int)longParameter.ToInt64()) & 0xFFFF;
            if (notification == WindowMessageLeftButtonDoubleClick ||
                notification == NotifyIconSelect ||
                notification == NotifyIconKeySelect)
            {
                Raise(OpenEditorRequested);
                handled = true;
            }
            else if (notification == WindowMessageRightButtonUp ||
                notification == WindowMessageContextMenu)
            {
                ShowContextMenu();
                handled = true;
            }
            else if (notification == WindowMessageLeftButtonUp)
            {
                handled = true;
            }

            return IntPtr.Zero;
        }

        private void ShowContextMenu()
        {
            IntPtr menu = CreatePopupMenu();
            if (menu == IntPtr.Zero)
            {
                return;
            }

            try
            {
                AppendMenu(menu, MenuString, CommandOpen, "Open The Notepad");
                AppendMenu(menu, MenuSeparator, 0, string.Empty);
                AppendMenu(menu, MenuString, CommandShowStickies, "Show all stickies");
                AppendMenu(menu, MenuString, CommandHideStickies, "Hide all stickies");
                AppendMenu(menu, MenuSeparator, 0, string.Empty);
                AppendMenu(menu, MenuString, CommandExit, "Exit");

                NativePoint cursor;
                if (!GetCursorPos(out cursor))
                {
                    cursor.X = 0;
                    cursor.Y = 0;
                }

                SetForegroundWindow(_messageSource.Handle);
                uint command = TrackPopupMenuEx(
                    menu,
                    TrackRightButton | TrackReturnCommand,
                    cursor.X,
                    cursor.Y,
                    0,
                    _messageSource.Handle,
                    IntPtr.Zero);
                PostMessage(
                    _messageSource.Handle,
                    WindowMessageNull,
                    IntPtr.Zero,
                    IntPtr.Zero);

                if (command == CommandOpen)
                {
                    Raise(OpenEditorRequested);
                }
                else if (command == CommandShowStickies)
                {
                    Raise(ShowAllStickiesRequested);
                }
                else if (command == CommandHideStickies)
                {
                    Raise(HideAllStickiesRequested);
                }
                else if (command == CommandExit)
                {
                    Raise(ExitRequested);
                }
            }
            finally
            {
                DestroyMenu(menu);
            }
        }

        private void Raise(EventHandler handler)
        {
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void DisposeCore()
        {
            if (_disposed)
            {
                return;
            }

            if (_visible)
            {
                NotifyIconData data = CreateIconData();
                ShellNotifyIcon(NotifyIconDelete, ref data);
                _visible = false;
            }

            _messageSource.RemoveHook(WindowProcedure);
            _messageSource.Dispose();

            if (_ownsIconHandle && _iconHandle != IntPtr.Zero)
            {
                DestroyIcon(_iconHandle);
            }

            _disposed = true;
        }

        private void InvokeOnDispatcher(Action action)
        {
            Dispatcher dispatcher = _messageSource.Dispatcher;
            if (dispatcher.CheckAccess())
            {
                action();
            }
            else if (!dispatcher.HasShutdownStarted &&
                !dispatcher.HasShutdownFinished)
            {
                dispatcher.Invoke(action);
            }
        }

        private static IntPtr LoadApplicationIcon(
            string executablePath,
            out bool ownsIcon)
        {
            ownsIcon = false;
            if (!string.IsNullOrWhiteSpace(executablePath))
            {
                IntPtr[] largeIcons = new IntPtr[1];
                IntPtr[] smallIcons = new IntPtr[1];
                uint count = ExtractIconEx(
                    executablePath,
                    0,
                    largeIcons,
                    smallIcons,
                    1);
                if (largeIcons[0] != IntPtr.Zero)
                {
                    DestroyIcon(largeIcons[0]);
                }

                if (count > 0 && smallIcons[0] != IntPtr.Zero)
                {
                    ownsIcon = true;
                    return smallIcons[0];
                }
            }

            return LoadIcon(IntPtr.Zero, new IntPtr(32512)); // IDI_APPLICATION
        }

        private static string NormalizeToolTip(string text)
        {
            string result = string.IsNullOrWhiteSpace(text)
                ? "The Notepad"
                : text.Replace("\r", " ").Replace("\n", " ");
            return result.Length > 127 ? result.Substring(0, 127) : result;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException("WindowsSystemTrayIcon");
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NotifyIconData
        {
            public uint Size;
            public IntPtr WindowHandle;
            public uint Identifier;
            public uint Flags;
            public uint CallbackMessage;
            public IntPtr IconHandle;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string ToolTip;

            public uint State;
            public uint StateMask;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string BalloonText;

            public uint TimeoutOrVersion;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string BalloonTitle;

            public uint BalloonFlags;
            public Guid ItemGuid;
            public IntPtr BalloonIconHandle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool Shell_NotifyIcon(
            uint message,
            ref NotifyIconData data);

        private static bool ShellNotifyIcon(
            uint message,
            ref NotifyIconData data)
        {
            return Shell_NotifyIcon(message, ref data);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint ExtractIconEx(
            string file,
            int iconIndex,
            IntPtr[] largeIcons,
            IntPtr[] smallIcons,
            uint iconCount);

        [DllImport("user32.dll")]
        private static extern IntPtr LoadIcon(IntPtr instance, IntPtr iconName);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr icon);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string message);

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AppendMenu(
            IntPtr menu,
            uint flags,
            uint identifier,
            string text);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyMenu(IntPtr menu);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern uint TrackPopupMenuEx(
            IntPtr menu,
            uint flags,
            int x,
            int y,
            int reserved,
            IntPtr window,
            IntPtr parameters);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(
            IntPtr window,
            uint message,
            IntPtr wordParameter,
            IntPtr longParameter);
    }
}
