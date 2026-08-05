// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using TheNotepad.Core;

namespace TheNotepad.App
{
    public sealed class TheNotepadApplication : Application
    {
        private readonly Dictionary<string, StickyWindow> _stickyWindows;
        private readonly Queue<ActivationRequest> _pendingActivations;
        private readonly string[] _launchArguments;
        private AppLifecycleCoordinator _lifecycle;
        private AiProviderClient _aiProviderClient;

        public TheNotepadApplication()
            : this(new string[0])
        {
        }

        public TheNotepadApplication(IEnumerable<string> launchArguments)
        {
            _stickyWindows = new Dictionary<string, StickyWindow>();
            _pendingActivations = new Queue<ActivationRequest>();
            _launchArguments = CopyArguments(launchArguments);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
        }

        public AppSession Session { get; private set; }
        public RecoveryStore RecoveryStore { get; private set; }
        public AiSettingsStore AiSettingsStore { get; private set; }
        public AiSettings AiSettings { get; private set; }
        public AiAssistantService AiAssistantService { get; private set; }
        public MainWindow EditorWindow { get; private set; }
        public IStartupRegistration StartupRegistration { get; private set; }
        public AppLifecycleCoordinator Lifecycle
        {
            get { return _lifecycle; }
        }

        public bool IsShuttingDown { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            RecoveryStore = new RecoveryStore(
                TheNotepad.Core.RecoveryStore.GetDefaultPath());
            Session = RecoveryStore.Load();
            PreparePlacements();
            AiSettingsStore = new AiSettingsStore(
                TheNotepad.Core.AiSettingsStore.GetDefaultPath(),
                new WindowsUserSecretProtector());
            AiSettings = AiSettingsStore.Load();
            _aiProviderClient = new AiProviderClient();
            AiAssistantService = new AiAssistantService(_aiProviderClient);

            EditorWindow = new MainWindow(this);
            MainWindow = EditorWindow;

            string hostExecutable;
            string[] startupArguments;
            ResolveStartupCommand(out hostExecutable, out startupArguments);
            StartupRegistration = new WindowsStartupRegistration(
                "The Notepad",
                hostExecutable,
                startupArguments);

            StartLifecycle(hostExecutable);
            ProcessExternalActivation(new ActivationRequest(
                Environment.CurrentDirectory,
                _launchArguments));

            for (int index = 0; index < Session.Notes.Count; index++)
            {
                if (Session.Notes[index].IsSticky &&
                    Session.Notes[index].IsVisible)
                {
                    ShowSticky(Session.Notes[index], false);
                }
            }

            while (_pendingActivations.Count > 0)
            {
                ProcessExternalActivation(_pendingActivations.Dequeue());
            }
        }

        protected override void OnSessionEnding(
            SessionEndingCancelEventArgs e)
        {
            BeginShutdown();
            base.OnSessionEnding(e);
        }

        public void HandleExternalActivation(ActivationRequest request)
        {
            if (request == null || IsShuttingDown)
            {
                return;
            }

            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(
                    new Action<ActivationRequest>(HandleExternalActivation),
                    request);
                return;
            }

            if (EditorWindow == null)
            {
                _pendingActivations.Enqueue(request);
                return;
            }

            ProcessExternalActivation(request);
        }

        public EditorCloseDisposition HandleEditorCloseRequest()
        {
            if (IsShuttingDown || _lifecycle == null)
            {
                return EditorCloseDisposition.CloseAndExit;
            }

            return _lifecycle.OnEditorCloseRequested();
        }

        public void CancelExitRequest()
        {
            if (_lifecycle != null)
            {
                _lifecycle.CancelExitRequest();
            }
        }

        public void SaveNow()
        {
            if (EditorWindow != null)
            {
                EditorWindow.CaptureSessionState();
            }

            RecoveryStore.Save(Session);
        }

        public void ScheduleSave()
        {
            if (EditorWindow != null)
            {
                EditorWindow.ScheduleSave();
            }
        }

        public void SaveAiSettings(AiSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException("settings");
            }

            AiSettingsStore.Save(settings);
            AiSettings = settings;
            if (EditorWindow != null)
            {
                EditorWindow.RefreshAiConfiguration();
            }
        }

        public void ShowSticky(NoteDocument note, bool activate)
        {
            if (note == null || IsShuttingDown)
            {
                return;
            }

            note.IsSticky = true;
            note.IsVisible = true;
            EnsureVisiblePlacement(note);

            StickyWindow window;
            if (!_stickyWindows.TryGetValue(note.Id, out window))
            {
                window = new StickyWindow(this, note);
                _stickyWindows.Add(note.Id, window);
            }

            if (!window.IsVisible)
            {
                window.Show();
            }

            if (activate)
            {
                window.Activate();
            }

            if (EditorWindow != null)
            {
                EditorWindow.ScheduleSave();
            }
        }

        public void HideSticky(NoteDocument note)
        {
            if (note == null)
            {
                return;
            }

            note.IsVisible = false;
            StickyWindow window;
            if (_stickyWindows.TryGetValue(note.Id, out window))
            {
                window.Hide();
            }

            if (EditorWindow != null)
            {
                EditorWindow.ScheduleSave();
            }
        }

        public void RemoveStickyWindow(NoteDocument note)
        {
            if (note == null)
            {
                return;
            }

            StickyWindow window;
            if (_stickyWindows.TryGetValue(note.Id, out window))
            {
                _stickyWindows.Remove(note.Id);
                window.CloseForDelete();
            }
        }

        public void OpenInEditor(NoteDocument note)
        {
            if (note == null || EditorWindow == null)
            {
                return;
            }

            if (_lifecycle != null)
            {
                _lifecycle.OpenEditor();
            }
            else
            {
                ShowEditorFallback();
            }

            EditorWindow.SelectNoteFromDesktopSticky(note);
            EditorWindow.Activate();
        }

        public void ShowAllStickies()
        {
            ResetStickyLayout();
            for (int index = 0; index < Session.Notes.Count; index++)
            {
                if (Session.Notes[index].IsSticky)
                {
                    ShowSticky(Session.Notes[index], false);
                }
            }
        }

        public void HideAllStickies()
        {
            for (int index = 0; index < Session.Notes.Count; index++)
            {
                if (Session.Notes[index].IsSticky)
                {
                    HideSticky(Session.Notes[index]);
                }
            }
        }

        public void ResetStickyLayout()
        {
            List<NoteDocument> ordered = GetDesktopOrder();
            DesktopBounds desktop = GetDesktopBounds();
            double right = desktop.Right - 315;
            double step = Math.Min(
                258,
                Math.Max(170, (desktop.Height - 380) / 2));

            for (int index = 0; index < ordered.Count; index++)
            {
                int column = index / 3;
                int row = index % 3;
                NoteDocument note = ordered[index];
                note.Width = 284;
                note.Height = 224;
                note.Left = Math.Max(
                    desktop.Left + 8,
                    right - (column * 296));
                note.Top = desktop.Top + 88 + (row * step);
                EnsureVisiblePlacement(note);

                StickyWindow window;
                if (_stickyWindows.TryGetValue(note.Id, out window))
                {
                    window.ApplyPlacementFromNote();
                }
            }

            if (EditorWindow != null)
            {
                EditorWindow.ScheduleSave();
            }
        }

        public void PrepareNewStickyPlacement(NoteDocument note)
        {
            List<NoteDocument> ordered = GetDesktopOrder();
            int index = ordered.IndexOf(note);
            if (index < 0)
            {
                index = ordered.Count;
            }

            DesktopBounds desktop = GetDesktopBounds();
            double right = desktop.Right - 315;
            double step = Math.Min(
                258,
                Math.Max(170, (desktop.Height - 380) / 2));
            int column = index / 3;
            int row = index % 3;
            note.Left = Math.Max(
                desktop.Left + 8,
                right - (column * 296));
            note.Top = desktop.Top + 88 + (row * step);
            EnsureVisiblePlacement(note);
        }

        public void BeginShutdown()
        {
            if (IsShuttingDown)
            {
                return;
            }

            IsShuttingDown = true;
            if (EditorWindow != null)
            {
                EditorWindow.CancelAiRequest();
            }

            try
            {
                SaveNow();
            }
            catch
            {
                // The editor exposes save failures during normal operation.
            }


            List<StickyWindow> windows =
                new List<StickyWindow>(_stickyWindows.Values);
            for (int index = 0; index < windows.Count; index++)
            {
                windows[index].CloseForShutdown();
            }

            _stickyWindows.Clear();
        }

        public void CompleteShutdown()
        {
            AppLifecycleCoordinator lifecycle = _lifecycle;
            _lifecycle = null;
            if (lifecycle != null)
            {
                lifecycle.Dispose();
            }

            IDisposable providerClient = _aiProviderClient as IDisposable;
            if (providerClient != null)
            {
                providerClient.Dispose();
            }

            _aiProviderClient = null;

            Shutdown();
        }

        private void StartLifecycle(string hostExecutable)
        {

            try
            {
                WindowsSystemTrayIcon trayIcon =
                    new WindowsSystemTrayIcon("The Notepad", hostExecutable);
                _lifecycle = new AppLifecycleCoordinator(
                    trayIcon,
                    new WpfLifecycleActions(this),
                    new AppLifecycleOptions());
                _lifecycle.Start(
                    WindowsStartupRegistration.IsBackgroundLaunch(
                        _launchArguments));
            }
            catch
            {
                if (_lifecycle != null)
                {
                    _lifecycle.Dispose();
                    _lifecycle = null;
                }

                ShowEditorFallback();
            }
        }

        private void ProcessExternalActivation(ActivationRequest request)
        {
            bool background =
                WindowsStartupRegistration.IsBackgroundLaunch(
                    request.Arguments);
            bool hasUserArguments = false;
            for (int index = 0; index < request.Arguments.Length; index++)
            {
                if (!string.Equals(
                    request.Arguments[index],
                    WindowsStartupRegistration.BackgroundArgument,
                    StringComparison.OrdinalIgnoreCase))
                {
                    hasUserArguments = true;
                    break;
                }
            }

            if (!background || hasUserArguments)
            {
                if (_lifecycle != null)
                {
                    _lifecycle.OpenEditor();
                }
                else
                {
                    ShowEditorFallback();
                }
            }

            OpenUserFileArguments(
                request.Arguments,
                request.WorkingDirectory);
        }

        private void OpenUserFileArguments(
            IEnumerable<string> arguments,
            string workingDirectory)
        {
            if (EditorWindow == null || arguments == null)
            {
                return;
            }

            string baseDirectory;
            try
            {
                baseDirectory = Path.GetFullPath(
                    string.IsNullOrWhiteSpace(workingDirectory)
                        ? Environment.CurrentDirectory
                        : workingDirectory);
            }
            catch
            {
                baseDirectory = Environment.CurrentDirectory;
            }

            List<string> paths = new List<string>();
            foreach (string argument in arguments)
            {
                if (string.IsNullOrWhiteSpace(argument) ||
                    string.Equals(
                        argument,
                        WindowsStartupRegistration.BackgroundArgument,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    string path = Path.IsPathRooted(argument)
                        ? argument
                        : Path.Combine(baseDirectory, argument);
                    paths.Add(Path.GetFullPath(path));
                }
                catch (Exception exception)
                {
                    if (!(exception is ArgumentException) &&
                        !(exception is NotSupportedException) &&
                        !(exception is PathTooLongException))
                    {
                        throw;
                    }

                    MessageBox.Show(
                        EditorWindow,
                        "The file path could not be opened.\n\n" +
                        exception.Message,
                        "Open file",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }

            if (paths.Count > 0)
            {
                EditorWindow.OpenFiles(paths.ToArray());
            }
        }

        private void ShowEditorFallback()
        {
            if (EditorWindow == null)
            {
                return;
            }

            if (!EditorWindow.IsVisible)
            {
                EditorWindow.Show();
            }

            if (EditorWindow.WindowState == WindowState.Minimized)
            {
                EditorWindow.WindowState = WindowState.Normal;
            }

            EditorWindow.Activate();
        }

        private void PreparePlacements()
        {
            List<NoteDocument> ordered = GetDesktopOrder();
            bool needsLayout = false;
            for (int index = 0; index < ordered.Count; index++)
            {
                if (ordered[index].Left < 0 ||
                    ordered[index].Top < 0)
                {
                    needsLayout = true;
                    break;
                }
            }

            if (needsLayout)
            {
                ResetStickyLayout();
            }
            else
            {
                for (int index = 0; index < ordered.Count; index++)
                {
                    EnsureVisiblePlacement(ordered[index]);
                }
            }
        }

        private List<NoteDocument> GetDesktopOrder()
        {
            string[] preferred = { "next", "remember", "idea", "sprint" };
            List<NoteDocument> ordered = new List<NoteDocument>();

            for (int preferredIndex = 0;
                preferredIndex < preferred.Length;
                preferredIndex++)
            {
                NoteDocument note = Session.FindById(preferred[preferredIndex]);
                if (note != null && note.IsSticky)
                {
                    ordered.Add(note);
                }
            }

            for (int index = 0; index < Session.Notes.Count; index++)
            {
                if (Session.Notes[index].IsSticky &&
                    !ordered.Contains(Session.Notes[index]))
                {
                    ordered.Add(Session.Notes[index]);
                }
            }

            return ordered;
        }

        private void EnsureVisiblePlacement(NoteDocument note)
        {
            PlacementRecovery.ClampToVisibleDesktop(note, GetDesktopBounds());
        }

        private static DesktopBounds GetDesktopBounds()
        {
            return new DesktopBounds(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight - 48);
        }

        private static string[] CopyArguments(
            IEnumerable<string> arguments)
        {
            if (arguments == null)
            {
                return new string[0];
            }

            List<string> result = new List<string>();
            foreach (string argument in arguments)
            {
                result.Add(argument ?? string.Empty);
            }

            return result.ToArray();
        }

        private static void ResolveStartupCommand(
            out string executablePath,
            out string[] startupArguments)
        {
            Assembly entryAssembly = Assembly.GetEntryAssembly();
            string entryPath = entryAssembly == null
                ? string.Empty
                : entryAssembly.Location;
            executablePath = entryPath;

            try
            {
                using (Process process = Process.GetCurrentProcess())
                {
                    if (process.MainModule != null &&
                        !string.IsNullOrWhiteSpace(
                            process.MainModule.FileName))
                    {
                        executablePath = process.MainModule.FileName;
                    }
                }
            }
            catch
            {
            }

            List<string> arguments = new List<string>();
            string hostName = Path.GetFileNameWithoutExtension(executablePath);
            if (string.Equals(
                hostName,
                "dotnet",
                StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(entryPath))
            {
                arguments.Add(entryPath);
            }

            arguments.Add(WindowsStartupRegistration.BackgroundArgument);
            startupArguments = arguments.ToArray();
        }
    }
}
