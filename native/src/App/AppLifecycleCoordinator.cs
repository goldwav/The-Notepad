// SPDX-License-Identifier: MPL-2.0
using System;

namespace TheNotepad.App
{
    public interface ISystemTrayIcon : IDisposable
    {
        event EventHandler OpenEditorRequested;
        event EventHandler ShowAllStickiesRequested;
        event EventHandler HideAllStickiesRequested;
        event EventHandler ExitRequested;

        bool IsVisible { get; }
        void Show();
        void Hide();
        void SetToolTip(string text);
    }

    public interface IAppLifecycleActions
    {
        void ShowEditor();
        void HideEditor();
        void ShowAllStickies();
        void HideAllStickies();
        void Shutdown();
    }

    public sealed class AppLifecycleOptions
    {
        public AppLifecycleOptions()
        {
            KeepRunningWhenEditorCloses = true;
            StartHiddenWhenLaunchedAtLogin = true;
            ShowTrayIcon = true;
        }

        public bool KeepRunningWhenEditorCloses { get; set; }
        public bool StartHiddenWhenLaunchedAtLogin { get; set; }
        public bool ShowTrayIcon { get; set; }
    }

    public enum EditorCloseDisposition
    {
        CloseAndExit,
        CancelAndHide
    }

    public sealed class AppLifecycleCoordinator : IDisposable
    {
        private readonly ISystemTrayIcon _trayIcon;
        private readonly IAppLifecycleActions _actions;
        private readonly AppLifecycleOptions _options;
        private bool _started;
        private bool _exitRequested;
        private bool _disposed;

        public AppLifecycleCoordinator(
            ISystemTrayIcon trayIcon,
            IAppLifecycleActions actions,
            AppLifecycleOptions options)
        {
            if (trayIcon == null)
            {
                throw new ArgumentNullException("trayIcon");
            }

            if (actions == null)
            {
                throw new ArgumentNullException("actions");
            }

            _trayIcon = trayIcon;
            _actions = actions;
            _options = options ?? new AppLifecycleOptions();

            _trayIcon.OpenEditorRequested += OnOpenEditorRequested;
            _trayIcon.ShowAllStickiesRequested += OnShowAllStickiesRequested;
            _trayIcon.HideAllStickiesRequested += OnHideAllStickiesRequested;
            _trayIcon.ExitRequested += OnExitRequested;
        }

        public bool ExitRequested
        {
            get { return _exitRequested; }
        }

        public void Start(bool launchedAtLogin)
        {
            ThrowIfDisposed();
            if (_started)
            {
                return;
            }

            _started = true;
            if (_options.ShowTrayIcon)
            {
                _trayIcon.Show();
            }

            bool shouldStartHidden =
                launchedAtLogin && _options.StartHiddenWhenLaunchedAtLogin;
            if (shouldStartHidden)
            {
                _actions.HideEditor();
            }
            else
            {
                _actions.ShowEditor();
            }
        }

        /// <summary>
        /// Hides to the tray only when the icon is available, so the application
        /// can never become an invisible process with no route back to the editor.
        /// </summary>
        public EditorCloseDisposition OnEditorCloseRequested()
        {
            ThrowIfDisposed();
            if (_exitRequested || !_options.KeepRunningWhenEditorCloses)
            {
                return EditorCloseDisposition.CloseAndExit;
            }

            if (!_options.ShowTrayIcon || !_trayIcon.IsVisible)
            {
                return EditorCloseDisposition.CloseAndExit;
            }

            _actions.HideEditor();
            return EditorCloseDisposition.CancelAndHide;
        }

        public void OpenEditor()
        {
            ThrowIfDisposed();
            _actions.ShowEditor();
        }

        public void RequestExit()
        {
            ThrowIfDisposed();
            if (_exitRequested)
            {
                return;
            }

            _exitRequested = true;
            _trayIcon.Hide();
            _actions.Shutdown();
        }

        /// <summary>
        /// Restores normal tray behavior when the user cancels an unsaved-changes
        /// prompt that was initiated by the tray's Exit command.
        /// </summary>
        public void CancelExitRequest()
        {
            ThrowIfDisposed();
            if (!_exitRequested)
            {
                return;
            }

            _exitRequested = false;
            if (_options.ShowTrayIcon && !_trayIcon.IsVisible)
            {
                _trayIcon.Show();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _trayIcon.OpenEditorRequested -= OnOpenEditorRequested;
            _trayIcon.ShowAllStickiesRequested -= OnShowAllStickiesRequested;
            _trayIcon.HideAllStickiesRequested -= OnHideAllStickiesRequested;
            _trayIcon.ExitRequested -= OnExitRequested;
            _trayIcon.Dispose();
        }

        private void OnOpenEditorRequested(object sender, EventArgs args)
        {
            if (!_disposed)
            {
                _actions.ShowEditor();
            }
        }

        private void OnShowAllStickiesRequested(object sender, EventArgs args)
        {
            if (!_disposed)
            {
                _actions.ShowAllStickies();
            }
        }

        private void OnHideAllStickiesRequested(object sender, EventArgs args)
        {
            if (!_disposed)
            {
                _actions.HideAllStickies();
            }
        }

        private void OnExitRequested(object sender, EventArgs args)
        {
            if (!_disposed)
            {
                RequestExit();
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException("AppLifecycleCoordinator");
            }
        }
    }
}
