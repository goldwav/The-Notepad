// SPDX-License-Identifier: MPL-2.0
using System.Windows;

namespace TheNotepad.App
{
    /// <summary>
    /// WPF adapter used by AppLifecycleCoordinator.
    /// </summary>
    internal sealed class WpfLifecycleActions : IAppLifecycleActions
    {
        private readonly TheNotepadApplication _application;

        public WpfLifecycleActions(TheNotepadApplication application)
        {
            _application = application;
        }

        public void ShowEditor()
        {
            MainWindow editor = _application.EditorWindow;
            if (editor == null)
            {
                return;
            }

            if (!editor.IsVisible)
            {
                editor.Show();
            }

            if (editor.WindowState == WindowState.Minimized)
            {
                editor.WindowState = WindowState.Normal;
            }

            editor.Activate();
        }

        public void HideEditor()
        {
            MainWindow editor = _application.EditorWindow;
            if (editor != null && editor.IsVisible)
            {
                editor.Hide();
            }
        }

        public void ShowAllStickies()
        {
            _application.ShowAllStickies();
        }

        public void HideAllStickies()
        {
            _application.HideAllStickies();
        }

        public void Shutdown()
        {
            MainWindow editor = _application.EditorWindow;
            if (editor != null)
            {
                // Let MainWindow run its Save / Discard / Cancel workflow before
                // the application marks itself as shutting down.
                editor.Close();
                return;
            }

            _application.BeginShutdown();
            _application.CompleteShutdown();
        }
    }
}
