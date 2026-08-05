// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using TheNotepad.Core;

namespace TheNotepad.App
{
    public sealed class MainWindow : Window
    {
        private readonly TheNotepadApplication _app;
        private readonly EditorWorkspace _workspace;
        private readonly DispatcherTimer _saveTimer;
        private readonly DispatcherTimer _editSyncTimer;
        private readonly DispatcherTimer _undoTimer;
        private readonly Dictionary<string, Button> _navigationButtons;
        private readonly List<TextBlock> _navigationLabels;

        private Grid _root;
        private ColumnDefinition _navigationColumn;
        private StackPanel _noteStack;
        private StackPanel _tabStack;
        private TextBox _editor;
        private TextBlock _lineNumbers;
        private TextBlock _cursorStatus;
        private TextBlock _lineStatus;
        private TextBlock _characterStatus;
        private TextBlock _saveStatus;
        private TextBlock _encodingStatus;
        private TextBlock _lineEndingStatus;
        private TextBlock _zoomStatus;
        private Border _undoToast;
        private TextBlock _undoText;
        private AiAssistantPanel _aiAssistantPanel;
        private NoteDocument _selectedNote;
        private NoteDocument _deletedNote;
        private int _deletedIndex;
        private bool _syncingEditor;
        private bool _updatingNoteFromEditor;
        private bool _navigatorCollapsed;
        private string _activeFilter;
        private string _findText;
        private bool _wordWrap;
        private double _baseEditorFontSize;
        private string _statusBodySnapshot;
        private int _statusLineCount;
        private int _statusCharacterCount;
        private NoteDocument _pendingEditorNote;

        public MainWindow(TheNotepadApplication app)
        {
            _app = app;
            _workspace = new EditorWorkspace(app.Session);
            _navigationButtons = new Dictionary<string, Button>();
            _navigationLabels = new List<TextBlock>();
            _activeFilter = "notes";
            _navigatorCollapsed = app.Session.NavigatorCollapsed;
            _findText = string.Empty;
            AutomationProperties.SetName(this, "The Notepad editor");
            AutomationProperties.SetAutomationId(this, "MainWindow");
            AutomationProperties.SetHelpText(this, "Plain-text editor with separate Notes and Stickies views.");
            _baseEditorFontSize = 19;

            Title = "The Notepad";
            Width = 1150;
            Height = 820;
            MinWidth = 720;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            Background = Ui.Brush("#17191A");
            Foreground = Ui.Brush("#F5F7F8");
            FontFamily = Ui.InterfaceFont;

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(6),
                CornerRadius = new CornerRadius(10),
                GlassFrameThickness = new Thickness(0)
            });

            _saveTimer = new DispatcherTimer();
            _saveTimer.Interval = TimeSpan.FromMilliseconds(450);
            _saveTimer.Tick += SaveTimerTick;

            _editSyncTimer = new DispatcherTimer();
            _editSyncTimer.Interval = TimeSpan.FromMilliseconds(180);
            _editSyncTimer.Tick += EditSyncTimerTick;

            _undoTimer = new DispatcherTimer();
            _undoTimer.Interval = TimeSpan.FromSeconds(10);
            _undoTimer.Tick += UndoTimerTick;

            BuildInterface();
            AttachAllNotes();
            ApplyNavigatorState();

            NoteDocument initial = app.Session.FindById(app.Session.SelectedNoteId);
            if (initial == null)
            {
                initial = _workspace.GetOpenDocuments().FirstOrDefault();
            }

            if (initial == null)
            {
                initial = _workspace.CreateRegularNote();
                AttachNote(initial);
            }

            if (!initial.IsOpen)
            {
                initial.IsOpen = true;
            }

            SetFilter(initial.IsSticky ? "stickies" : "notes");
            SelectNote(initial, false);
            RefreshTabs();

            PreviewKeyDown += MainWindowPreviewKeyDown;
            PreviewMouseWheel += MainWindowPreviewMouseWheel;
            AllowDrop = true;
            PreviewDragOver += MainWindowPreviewDragOver;
            Drop += MainWindowDrop;
            Closing += MainWindowClosing;
            Closed += MainWindowClosed;
        }

        public void CaptureSessionState()
        {
            FlushPendingEditorText(false);
            _app.Session.SelectedNoteId = _selectedNote == null ? string.Empty : _selectedNote.Id;
            _app.Session.NavigatorCollapsed = _navigatorCollapsed;
        }

        public bool WordWrapEnabled
        {
            get { return _wordWrap; }
        }

        public void SetWordWrap(bool enabled)
        {
            _wordWrap = enabled;
            _editor.TextWrapping = _wordWrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
            _editor.HorizontalScrollBarVisibility = _wordWrap
                ? ScrollBarVisibility.Disabled
                : ScrollBarVisibility.Auto;
            UpdateLineNumbers();
        }

        public void RefreshAiConfiguration()
        {
            if (_aiAssistantPanel != null)
            {
                _aiAssistantPanel.RefreshConfiguration();
            }
        }

        public void CancelAiRequest()
        {
            if (_aiAssistantPanel != null)
            {
                _aiAssistantPanel.CancelRequest();
            }
        }

        public void ScheduleSave()
        {
            if (_saveStatus != null)
            {
                _saveStatus.Text = "Saving…";
                _saveStatus.Foreground = Ui.Brush("#D4D8DA");
            }

            _saveTimer.Stop();
            _saveTimer.Start();
        }

        public void SelectNote(NoteDocument note, bool focusEditor)
        {
            if (note == null)
            {
                return;
            }

            if (_selectedNote != note)
            {
                FlushPendingEditorText(true);
            }

            note.IsOpen = true;
            AttachNote(note);
            _selectedNote = note;
            _editor.IsReadOnly = false;
            _app.Session.SelectedNoteId = note.Id;
            SyncEditorFromSelectedNote();
            RefreshNoteList();
            RefreshTabs();
            ScheduleSave();

            if (focusEditor)
            {
                _editor.Focus();
            }
        }
        public void SelectNoteFromDesktopSticky(NoteDocument note)
        {
            if (note == null)
            {
                return;
            }

            SetFilter("stickies");
            SelectNote(note, true);
        }

        public void DeleteNote(NoteDocument note)
        {
            if (note == null)
            {
                return;
            }

            MessageBoxResult confirmation = MessageBox.Show(
                this,
                "Remove \"" + note.Title + "\" from The Notepad?\n\nA linked text file will not be deleted from disk.",
                "Delete note",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirmation != MessageBoxResult.Yes)
            {
                return;
            }

            _deletedIndex = _app.Session.Notes.IndexOf(note);
            _deletedNote = note;
            note.PropertyChanged -= NotePropertyChanged;
            _app.RemoveStickyWindow(note);
            _workspace.Remove(note);
            _app.Session.Notes.Remove(note);

            if (_selectedNote == note)
            {
                NoteDocument next = _workspace.GetOpenDocuments().LastOrDefault();
                if (next == null)
                {
                    next = _workspace.CreateRegularNote();
                    AttachNote(next);
                }

                SetFilter(next.IsSticky ? "stickies" : "notes");
                SelectNote(next, false);
            }

            _undoText.Text = note.Title + " deleted";
            _undoToast.Visibility = Visibility.Visible;
            _undoTimer.Stop();
            _undoTimer.Start();
            RefreshNoteList();
            RefreshTabs();
            ScheduleSave();
        }
        private void BuildInterface()
        {
            _root = new Grid();
            _root.Background = Ui.Brush("#17191A");
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(58) });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });

            _navigationColumn = new ColumnDefinition { Width = new GridLength(136) };
            _root.ColumnDefinitions.Add(_navigationColumn);
            _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(238) });
            _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Content = _root;
            BuildTitleBar();
            BuildTabs();
            BuildCommandBar();
            BuildNavigation();
            BuildNoteList();
            BuildEditor();
            BuildStatusBar();
            BuildUndoToast();
        }

        private void BuildTitleBar()
        {
            Border border = new Border();
            border.Background = Ui.Brush("#1B1E1F");
            border.BorderBrush = Ui.Brush("#3A3E40");
            border.BorderThickness = new Thickness(0, 0, 0, 1);
            Grid.SetRow(border, 0);
            Grid.SetColumnSpan(border, 3);
            _root.Children.Add(border);

            Grid title = new Grid();
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            border.Child = title;

            StackPanel identity = new StackPanel();
            identity.Orientation = Orientation.Horizontal;
            identity.VerticalAlignment = VerticalAlignment.Center;
            identity.Margin = new Thickness(17, 0, 0, 0);
            identity.IsHitTestVisible = false;

            identity.Children.Add(new DecorativeTextBlock
            {
                Text = "\uE8A5",
                FontFamily = Ui.IconFont,
                Foreground = Ui.Brush("#39B9F6"),
                FontSize = 18,
                VerticalAlignment = VerticalAlignment.Center
            });
            identity.Children.Add(new TextBlock
            {
                Text = "The Notepad",
                FontWeight = FontWeights.SemiBold,
                FontSize = 15,
                Margin = new Thickness(11, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            title.Children.Add(identity);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            Grid.SetColumn(actions, 1);
            title.Children.Add(actions);

            Button minimize = Ui.IconButton("\uE921", "Minimize", 55);
            minimize.Height = 51;
            minimize.Click += delegate { WindowState = WindowState.Minimized; };

            Button maximize = Ui.IconButton("\uE922", "Maximize or restore", 55);
            maximize.Height = 51;
            maximize.Click += delegate { ToggleMaximize(); };

            Button close = Ui.IconButton("\uE8BB", "Close", 55);
            close.Height = 51;
            close.Click += delegate { Close(); };

            actions.Children.Add(minimize);
            actions.Children.Add(maximize);
            actions.Children.Add(close);

            title.MouseLeftButtonDown += delegate (object sender, MouseButtonEventArgs args)
            {
                if (args.ClickCount == 2)
                {
                    ToggleMaximize();
                    return;
                }

                if (WindowState == WindowState.Maximized)
                {
                    return;
                }

                DragMove();
            };
        }

        private void BuildTabs()
        {
            Border border = new Border();
            border.Background = Ui.Brush("#191C1D");
            border.BorderBrush = Ui.Brush("#3A3E40");
            border.BorderThickness = new Thickness(0, 0, 0, 1);
            Grid.SetRow(border, 1);
            Grid.SetColumnSpan(border, 3);
            _root.Children.Add(border);

            ScrollViewer scroll = new ScrollViewer();
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Margin = new Thickness(8, 3, 8, 2);
            AutomationProperties.SetName(scroll, "Open document tabs");
            AutomationProperties.SetAutomationId(scroll, "DocumentTabs");
            _tabStack = new StackPanel();
            _tabStack.Orientation = Orientation.Horizontal;
            KeyboardNavigation.SetDirectionalNavigation(_tabStack, KeyboardNavigationMode.Cycle);
            scroll.Content = _tabStack;
            border.Child = scroll;
        }

        private void BuildCommandBar()
        {
            Border railBorder = new Border();
            railBorder.Background = Ui.Brush("#1A1D1E");
            railBorder.BorderBrush = Ui.Brush("#3A3E40");
            railBorder.BorderThickness = new Thickness(0, 0, 1, 1);
            Grid.SetRow(railBorder, 2);
            Grid.SetColumn(railBorder, 0);
            _root.Children.Add(railBorder);

            Button collapse = Ui.IconButton("\uE700", "Collapse or expand navigation", 40);
            collapse.Margin = new Thickness(15, 9, 0, 9);
            collapse.HorizontalAlignment = HorizontalAlignment.Left;
            collapse.Click += delegate { ToggleNavigator(); };
            railBorder.Child = collapse;

            Border commandBorder = new Border();
            commandBorder.Background = Ui.Brush("#1A1D1E");
            commandBorder.BorderBrush = Ui.Brush("#3A3E40");
            commandBorder.BorderThickness = new Thickness(0, 0, 0, 1);
            Grid.SetRow(commandBorder, 2);
            Grid.SetColumn(commandBorder, 1);
            Grid.SetColumnSpan(commandBorder, 2);
            _root.Children.Add(commandBorder);

            Grid command = new Grid();
            command.Margin = new Thickness(13, 8, 14, 8);
            command.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            command.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            command.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            command.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            command.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            command.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            command.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            command.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            commandBorder.Child = command;

            Button createNote = Ui.TextButton("New note", "\uE710", true);
            createNote.Click += delegate { CreateRegularNote(); };
            command.Children.Add(createNote);

            Button createSticky = Ui.TextButton("New sticky", "\uE710", false);
            createSticky.Click += delegate { CreateNewSticky(); };
            Grid.SetColumn(createSticky, 1);
            command.Children.Add(createSticky);

            Button open = Ui.TextButton("Open", "\uE8E5", false);
            open.Click += delegate { ShowOpenDialog(); };
            Grid.SetColumn(open, 2);
            command.Children.Add(open);

            Button save = Ui.TextButton("Save", "\uE74E", false);
            save.Click += delegate { SaveCurrent(false); };
            Grid.SetColumn(save, 3);
            command.Children.Add(save);

            Button ai = Ui.IconButton("\uEAB7", "Open AI assistant", 40);
            Grid.SetColumn(ai, 5);
            ai.Margin = new Thickness(0, 0, 4, 0);
            ai.Click += delegate { _aiAssistantPanel.Toggle(); };
            command.Children.Add(ai);

            Button settings = Ui.IconButton("\uE713", "Settings", 40);
            Grid.SetColumn(settings, 6);
            settings.Margin = new Thickness(0, 0, 4, 0);
            settings.Click += delegate { ShowSettings(false); };
            command.Children.Add(settings);

            ContextMenu menu = CreateGlobalStickyMenu();
            Button more = Ui.IconButton("\uE712", "More options", 40);
            Grid.SetColumn(more, 7);
            more.Click += delegate
            {
                menu.PlacementTarget = more;
                menu.Placement = PlacementMode.Bottom;
                menu.HorizontalOffset = -185;
                menu.IsOpen = true;
                menu.Focus();
            };
            command.Children.Add(more);
        }
        private void BuildNavigation()
        {
            Border border = new Border();
            border.Background = Ui.Brush("#1A1D1E");
            border.BorderBrush = Ui.Brush("#3A3E40");
            border.BorderThickness = new Thickness(0, 0, 1, 0);
            Grid.SetRow(border, 3);
            Grid.SetColumn(border, 0);
            _root.Children.Add(border);

            StackPanel panel = new StackPanel();
            panel.Margin = new Thickness(0, 10, 0, 0);
            AutomationProperties.SetName(panel, "Note views");
            AutomationProperties.SetAutomationId(panel, "NoteViewNavigation");
            KeyboardNavigation.SetDirectionalNavigation(panel, KeyboardNavigationMode.Cycle);
            border.Child = panel;

            AddNavigationButton(panel, "notes", "Notes", "\uE8A5");
            AddNavigationButton(panel, "stickies", "Stickies", "\uE8A5");
            AddNavigationButton(panel, "pinned", "Pinned", "\uE718");
            AddNavigationButton(panel, "recent", "Recent", "\uE823");
        }

        private void AddNavigationButton(StackPanel panel, string key, string label, string glyph)
        {
            Button button = Ui.NavigationButton(label, glyph);
            AutomationProperties.SetItemType(button, "Note view");
            AutomationProperties.SetPositionInSet(button, _navigationButtons.Count + 1);
            AutomationProperties.SetSizeOfSet(button, 4);
            AutomationProperties.SetItemStatus(button, key == _activeFilter ? "Selected" : "Not selected");
            StackPanel content = button.Content as StackPanel;
            if (content != null && content.Children.Count > 1)
            {
                _navigationLabels.Add((TextBlock)content.Children[1]);
            }

            button.Click += delegate { SetFilter(key); };
            _navigationButtons.Add(key, button);
            panel.Children.Add(button);
        }

        private void BuildNoteList()
        {
            Border border = new Border();
            border.Background = Ui.Brush("#202324");
            border.BorderBrush = Ui.Brush("#3A3E40");
            border.BorderThickness = new Thickness(0, 0, 1, 0);
            Grid.SetRow(border, 3);
            Grid.SetColumn(border, 1);
            _root.Children.Add(border);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            AutomationProperties.SetName(scroll, "Notes in the selected view");
            AutomationProperties.SetAutomationId(scroll, "NoteList");
            _noteStack = new StackPanel();
            scroll.Content = _noteStack;
            border.Child = scroll;
        }

        private void BuildEditor()
        {
            Grid editorGrid = new Grid();
            editorGrid.Background = Ui.Brush("#1B1E1F");
            editorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            editorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _lineNumbers = new DecorativeTextBlock();
            _lineNumbers.Foreground = Ui.Brush("#ADB3B6");
            _lineNumbers.FontFamily = Ui.EditorFont;
            _lineNumbers.FontSize = 17;
            _lineNumbers.LineHeight = 34;
            _lineNumbers.TextAlignment = TextAlignment.Center;
            _lineNumbers.Padding = new Thickness(0, 20, 0, 0);
            editorGrid.Children.Add(_lineNumbers);

            _editor = new TextBox();
            _editor.AcceptsReturn = true;
            _editor.AcceptsTab = true;
            _editor.TextWrapping = TextWrapping.NoWrap;
            _editor.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _editor.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            _editor.Background = Brushes.Transparent;
            _editor.Foreground = Ui.Brush("#F2F3F4");
            _editor.CaretBrush = Ui.Brush("#FFFFFF");
            _editor.SelectionBrush = Ui.Brush("#2F7EA5");
            _editor.BorderThickness = new Thickness(0);
            _editor.FontFamily = Ui.EditorFont;
            _editor.FontSize = _baseEditorFontSize;
            TextBlock.SetLineHeight(_editor, 34);
            _editor.Padding = new Thickness(10, 17, 22, 18);
            SpellCheck.SetIsEnabled(_editor, true);
            InputMethod.SetIsInputMethodEnabled(_editor, true);
            InputMethod.SetIsInputMethodSuspended(_editor, false);
            AutomationProperties.SetName(_editor, "Document editor");
            AutomationProperties.SetAutomationId(_editor, "DocumentEditor");
            AutomationProperties.SetHelpText(_editor, "Plain-text editor. Tab inserts a tab character. Press F6 to move to the document tabs.");
            _lineNumbers.IsHitTestVisible = false;
            _editor.TextChanged += EditorTextChanged;
            _editor.SelectionChanged += delegate { UpdateStatus(); };
            _editor.LostKeyboardFocus += delegate { FlushPendingEditorText(true); };
            Grid.SetColumn(_editor, 1);
            editorGrid.Children.Add(_editor);
            _aiAssistantPanel = new AiAssistantPanel(
                _app,
                _editor,
                delegate { return _selectedNote; },
                delegate { ShowSettings(true); });
            AssistantDrawerHost host =
                new AssistantDrawerHost(editorGrid, _aiAssistantPanel);
            Grid.SetRow(host, 3);
            Grid.SetColumn(host, 2);
            _root.Children.Add(host);

        }

        private void BuildStatusBar()
        {
            Border border = new Border();
            border.Background = Ui.Brush("#1A1D1E");
            border.BorderBrush = Ui.Brush("#3A3E40");
            border.BorderThickness = new Thickness(0, 1, 0, 0);
            Grid.SetRow(border, 4);
            Grid.SetColumnSpan(border, 3);
            _root.Children.Add(border);

            Grid status = new Grid();
            status.Margin = new Thickness(18, 0, 18, 0);
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(115) });
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128) });
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(94) });
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });
            border.Child = status;

            _cursorStatus = StatusText(0, "Ln 1, Col 1");
            _lineStatus = StatusText(1, "0 lines");
            _characterStatus = StatusText(2, "0 characters");
            _saveStatus = StatusText(3, "Recovery ready");
            _saveStatus.Foreground = Ui.Brush("#9FE6B4");
            _encodingStatus = StatusText(4, "UTF-8");
            _lineEndingStatus = StatusText(5, "CRLF");
            _zoomStatus = StatusText(6, "100%");
            status.Children.Add(_cursorStatus);
            status.Children.Add(_lineStatus);
            status.Children.Add(_characterStatus);
            status.Children.Add(_saveStatus);
            status.Children.Add(_encodingStatus);
            status.Children.Add(_lineEndingStatus);
            status.Children.Add(_zoomStatus);
            status.Children.Add(StatusText(7, "Plain text"));
        }
        private TextBlock StatusText(int column, string text)
        {
            TextBlock block = new TextBlock();
            block.Text = text;
            block.Foreground = Ui.Brush("#D4D8DA");
            block.FontSize = 12;
            block.VerticalAlignment = VerticalAlignment.Center;
            block.Padding = new Thickness(8, 0, 8, 0);
            Grid.SetColumn(block, column);
            return block;
        }

        private void BuildUndoToast()
        {
            _undoToast = new Border();
            _undoToast.Background = Ui.Brush("#282C2E");
            _undoToast.BorderBrush = Ui.Brush("#45FFFFFF");
            _undoToast.BorderThickness = new Thickness(1);
            _undoToast.CornerRadius = new CornerRadius(8);
            _undoToast.Padding = new Thickness(14, 8, 8, 8);
            _undoToast.HorizontalAlignment = HorizontalAlignment.Center;
            _undoToast.VerticalAlignment = VerticalAlignment.Bottom;
            _undoToast.Margin = new Thickness(0, 0, 0, 58);
            _undoToast.MinWidth = 270;
            _undoToast.Visibility = Visibility.Collapsed;
            Grid.SetRowSpan(_undoToast, 5);
            Grid.SetColumnSpan(_undoToast, 3);
            Panel.SetZIndex(_undoToast, 90);
            _root.Children.Add(_undoToast);

            Grid content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _undoToast.Child = content;

            _undoText = new TextBlock();
            _undoText.VerticalAlignment = VerticalAlignment.Center;
            _undoText.Margin = new Thickness(0, 0, 20, 0);
            content.Children.Add(_undoText);

            Button undo = Ui.TextButton("Undo", string.Empty, false);
            undo.Margin = new Thickness(0);
            undo.Height = 32;
            undo.Click += delegate { UndoDelete(); };
            Grid.SetColumn(undo, 1);
            content.Children.Add(undo);
        }

        private void RefreshTabs()
        {
            if (_tabStack == null)
            {
                return;
            }

            _tabStack.Children.Clear();
            List<NoteDocument> documents = _workspace.GetOpenDocuments();
            for (int index = 0; index < documents.Count; index++)
            {
                NoteDocument note = documents[index];
                Border tab = new Border();
                tab.Background = note == _selectedNote ? Ui.Brush("#303537") : Ui.Brush("#202425");
                tab.BorderBrush = note == _selectedNote ? Ui.Brush("#39B9F6") : Ui.Brush("#454A4D");
                tab.BorderThickness = new Thickness(1, note == _selectedNote ? 2 : 1, 1, 1);
                tab.CornerRadius = new CornerRadius(5, 5, 0, 0);
                tab.Margin = new Thickness(0, 0, 5, 0);

                StackPanel content = new StackPanel();
                content.Orientation = Orientation.Horizontal;
                tab.Child = content;

                bool hasUnsavedFileChanges = note.IsDirty && !string.IsNullOrWhiteSpace(note.FilePath);
                Button select = Ui.TextButton((hasUnsavedFileChanges ? "* " : string.Empty) + note.Title, string.Empty, false);
                select.Height = 33;
                select.MinWidth = 92;
                select.MaxWidth = 220;
                select.Margin = new Thickness(0);
                select.Padding = new Thickness(11, 0, 8, 0);
                select.ToolTip = string.IsNullOrWhiteSpace(note.FilePath) ? note.Title : note.FilePath;
                AutomationProperties.SetName(select, "Document tab " + note.Title + (hasUnsavedFileChanges ? ", unsaved file changes" : string.Empty) + (note == _selectedNote ? ", selected" : string.Empty));
                AutomationProperties.SetAutomationId(select, "DocumentTab_" + note.Id);
                AutomationProperties.SetHelpText(select, string.IsNullOrWhiteSpace(note.FilePath) ? "Unsaved local note." : note.FilePath);
                AutomationProperties.SetItemType(select, "Document tab");
                AutomationProperties.SetItemStatus(select, note == _selectedNote ? "Selected" : "Not selected");
                AutomationProperties.SetPositionInSet(select, index + 1);
                AutomationProperties.SetSizeOfSet(select, documents.Count);
                select.Click += delegate { OpenTab(note, true); };
                content.Children.Add(select);

                Button close = Ui.IconButton("\uE8BB", "Close " + note.Title, 30);
                AutomationProperties.SetAutomationId(close, "CloseDocumentTab_" + note.Id);
                AutomationProperties.SetHelpText(close, "Close the " + note.Title + " document tab.");
                close.Height = 30;
                close.Margin = new Thickness(0, 1, 2, 0);
                close.Click += delegate (object sender, RoutedEventArgs args)
                {
                    args.Handled = true;
                    CloseDocument(note);
                };
                content.Children.Add(close);
                _tabStack.Children.Add(tab);
            }
        }

        private void OpenTab(NoteDocument note, bool focusEditor)
        {
            if (note == null)
            {
                return;
            }

            note.IsOpen = true;
            AttachNote(note);
            SetFilter(note.IsSticky ? "stickies" : "notes");
            SelectNote(note, focusEditor);
        }

        private bool CloseDocument(NoteDocument note)
        {
            if (note == null)
            {
                return true;
            }

            if (!PromptToSave(note))
            {
                return false;
            }

            _workspace.Close(note);
            List<NoteDocument> remaining = _workspace.GetOpenDocuments();
            if (_selectedNote == note)
            {
                NoteDocument next = remaining.LastOrDefault();
                if (next == null)
                {
                    next = _workspace.CreateRegularNote();
                    AttachNote(next);
                }

                SetFilter(next.IsSticky ? "stickies" : "notes");
                SelectNote(next, true);
            }

            RefreshTabs();
            ScheduleSave();
            return true;
        }

        private void ReopenLastClosed()
        {
            NoteDocument note = _workspace.ReopenLastClosed();
            if (note != null)
            {
                OpenTab(note, true);
            }
        }
        private void RefreshNoteList()
        {
            if (_noteStack == null)
            {
                return;
            }

            _noteStack.Children.Clear();
            if (_activeFilter == "recent")
            {
                RefreshRecentFiles();
                return;
            }

            List<NoteDocument> notes = GetFilteredNotes(_activeFilter);

            if (notes.Count == 0)
            {
                TextBlock empty = new TextBlock();
                empty.Text = _activeFilter == "notes"
                    ? "No regular notes yet."
                    : _activeFilter == "stickies"
                        ? "No sticky notes yet."
                        : "Nothing to show here.";
                empty.Foreground = Ui.Brush("#8F989D");
                empty.FontSize = 13;
                empty.TextAlignment = TextAlignment.Center;
                empty.Margin = new Thickness(20, 42, 20, 0);
                _noteStack.Children.Add(empty);
                return;
            }

            for (int index = 0; index < notes.Count; index++)
            {
                _noteStack.Children.Add(CreateNoteCard(notes[index], index, notes.Count));
            }
        }

        private void RefreshRecentFiles()
        {
            if (_workspace.RecentFiles.Count == 0)
            {
                TextBlock empty = new TextBlock();
                empty.Text = "No recently opened files yet.";
                empty.Foreground = Ui.Brush("#ADB3B6");
                empty.FontSize = 13;
                empty.TextAlignment = TextAlignment.Center;
                empty.Margin = new Thickness(20, 42, 20, 0);
                _noteStack.Children.Add(empty);
                return;
            }

            for (int index = 0; index < _workspace.RecentFiles.Count; index++)
            {
                RecentFileEntry entry = _workspace.RecentFiles[index];
                Border card = Ui.Card("slate", false);
                card.Padding = new Thickness(10);
                card.Margin = new Thickness(10, 8, 10, 0);

                StackPanel content = new StackPanel();
                card.Child = content;
                Button open = Ui.TextButton(entry.DisplayName, "\uE8E5", false);
                open.HorizontalContentAlignment = HorizontalAlignment.Left;
                open.Margin = new Thickness(0);
                open.ToolTip = entry.FilePath;
                AutomationProperties.SetName(open, "Open recent file " + entry.DisplayName);
                AutomationProperties.SetHelpText(open, entry.FilePath);
                open.Click += delegate { OpenFiles(new[] { entry.FilePath }); };
                content.Children.Add(open);

                TextBlock path = new TextBlock();
                path.Text = entry.FilePath;
                path.Foreground = Ui.Brush(File.Exists(entry.FilePath) ? "#ADB3B6" : "#FFB4AB");
                path.FontSize = 11;
                path.TextTrimming = TextTrimming.CharacterEllipsis;
                path.Margin = new Thickness(8, 6, 8, 0);
                content.Children.Add(path);
                _noteStack.Children.Add(card);
            }
        }
        private Border CreateNoteCard(NoteDocument note, int position, int total)
        {
            Border card = Ui.Card(note.Tone, note == _selectedNote);
            card.Cursor = Cursors.Arrow;

            Grid layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            card.Child = layout;

            ContextMenu context = CreateNoteMenu(note);
            Button select = Ui.TextButton(note.Title, string.Empty, false);
            select.Height = double.NaN;
            select.MinHeight = 72;
            select.Margin = new Thickness(0);
            select.Padding = new Thickness(0);
            select.Background = Brushes.Transparent;
            select.BorderThickness = new Thickness(0);
            select.HorizontalAlignment = HorizontalAlignment.Stretch;
            select.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            select.VerticalContentAlignment = VerticalAlignment.Stretch;
            select.Cursor = Cursors.Arrow;
            select.Tag = note.Id;
            select.ContextMenu = context;

            StackPanel content = new StackPanel();
            TextBlock title = new TextBlock();
            title.Text = note.Title;
            title.FontWeight = FontWeights.SemiBold;
            title.FontSize = 14;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.VerticalAlignment = VerticalAlignment.Center;
            title.Margin = new Thickness(0, 0, 68, 0);
            content.Children.Add(title);

            string previewText = note.Body ?? string.Empty;
            if (previewText.Length > 280)
            {
                previewText = previewText.Substring(0, 280) + "...";
            }

            TextBlock preview = new TextBlock();
            preview.Text = previewText.Replace("\n", Environment.NewLine);
            preview.Foreground = Ui.Brush("#F5F7F8");
            preview.FontSize = 13;
            preview.LineHeight = 20;
            preview.TextTrimming = TextTrimming.CharacterEllipsis;
            preview.MaxHeight = 62;
            preview.Margin = new Thickness(0, 8, 6, 0);
            content.Children.Add(preview);
            select.Content = content;

            string accessiblePreview = previewText
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Trim();
            if (accessiblePreview.Length > 120)
            {
                accessiblePreview = accessiblePreview.Substring(0, 120) + "...";
            }

            string state = note.IsSticky ? "Sticky note." : "Regular note.";
            if (note.IsPinned)
            {
                state += " Pinned.";
            }

            if (!string.IsNullOrWhiteSpace(accessiblePreview))
            {
                state += " Preview: " + accessiblePreview;
            }

            AutomationProperties.SetName(select, "Open " + note.Title + (note == _selectedNote ? ", selected" : string.Empty));
            AutomationProperties.SetAutomationId(select, "NoteCard_" + note.Id);
            AutomationProperties.SetHelpText(select, state + " Press Enter to open or Shift+F10 for note options.");
            AutomationProperties.SetItemType(select, note.IsSticky ? "Sticky note" : "Note");
            AutomationProperties.SetItemStatus(select, note == _selectedNote ? "Selected" : "Not selected");
            AutomationProperties.SetPositionInSet(select, position + 1);
            AutomationProperties.SetSizeOfSet(select, total);
            select.Click += delegate { SelectNote(note, true); };
            select.PreviewKeyDown += delegate (object sender, KeyEventArgs args)
            {
                if (args.Key == Key.Up || args.Key == Key.Down)
                {
                    MoveNoteCardFocus(select, args.Key == Key.Up ? -1 : 1);
                    args.Handled = true;
                }
                else if (args.Key == Key.Apps ||
                    (args.Key == Key.F10 && (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift))
                {
                    context.PlacementTarget = select;
                    context.Placement = PlacementMode.Bottom;
                    context.HorizontalOffset = 0;
                    context.IsOpen = true;
                    context.Focus();
                    args.Handled = true;
                }
            };
            Grid.SetColumnSpan(select, 3);
            layout.Children.Add(select);

            Button pin = Ui.IconButton(note.IsPinned ? "\uE840" : "\uE718", note.IsPinned ? "Unpin" : "Pin", 30);
            pin.Height = 30;
            pin.VerticalAlignment = VerticalAlignment.Top;
            AutomationProperties.SetAutomationId(pin, "PinNote_" + note.Id);
            AutomationProperties.SetItemStatus(pin, note.IsPinned ? "On" : "Off");
            AutomationProperties.SetHelpText(pin, (note.IsPinned ? "Remove " : "Add ") + note.Title + (note.IsPinned ? " from" : " to") + " pinned notes.");
            pin.Click += delegate (object sender, RoutedEventArgs args)
            {
                args.Handled = true;
                note.IsPinned = !note.IsPinned;
                ScheduleSave();
                Dispatcher.BeginInvoke(new Action(delegate { FocusNoteCard(note.Id); }), DispatcherPriority.Input);
            };
            Grid.SetColumn(pin, 1);
            Panel.SetZIndex(pin, 2);
            layout.Children.Add(pin);

            Button more = Ui.IconButton("\uE712", "Note options", 30);
            more.Height = 30;
            more.VerticalAlignment = VerticalAlignment.Top;
            AutomationProperties.SetAutomationId(more, "NoteOptions_" + note.Id);
            AutomationProperties.SetHelpText(more, "Open options for " + note.Title + ".");
            more.Click += delegate (object sender, RoutedEventArgs args)
            {
                args.Handled = true;
                context.PlacementTarget = more;
                context.Placement = PlacementMode.Bottom;
                context.HorizontalOffset = -145;
                context.IsOpen = true;
                context.Focus();
            };
            Grid.SetColumn(more, 2);
            Panel.SetZIndex(more, 2);
            layout.Children.Add(more);
            return card;
        }

        private void MoveNoteCardFocus(Button current, int direction)
        {
            List<Button> selectors = new List<Button>();
            for (int index = 0; index < _noteStack.Children.Count; index++)
            {
                Border card = _noteStack.Children[index] as Border;
                Button selector = GetNoteCardSelector(card);
                if (selector != null)
                {
                    selectors.Add(selector);
                }
            }

            int currentIndex = selectors.IndexOf(current);
            if (currentIndex < 0 || selectors.Count == 0)
            {
                return;
            }

            int next = (currentIndex + direction + selectors.Count) % selectors.Count;
            selectors[next].Focus();
        }

        private void FocusNoteCard(string noteId)
        {
            for (int index = 0; index < _noteStack.Children.Count; index++)
            {
                Border card = _noteStack.Children[index] as Border;
                Button selector = GetNoteCardSelector(card);
                if (selector != null && string.Equals(selector.Tag as string, noteId, StringComparison.Ordinal))
                {
                    selector.Focus();
                    return;
                }
            }

            Button navigation;
            if (_navigationButtons.TryGetValue(_activeFilter, out navigation))
            {
                navigation.Focus();
            }
        }

        private static Button GetNoteCardSelector(Border card)
        {
            Grid layout = card == null ? null : card.Child as Grid;
            return layout == null || layout.Children.Count == 0
                ? null
                : layout.Children[0] as Button;
        }
        private ContextMenu CreateNoteMenu(NoteDocument note)
        {
            ContextMenu menu = DarkMenu();
            if (note.IsSticky)
            {
                menu.Items.Add(MenuItem(note.IsVisible ? "Hide from desktop" : "Show on desktop", delegate
                {
                    if (note.IsVisible)
                    {
                        _app.HideSticky(note);
                    }
                    else
                    {
                        _app.ShowSticky(note, true);
                    }
                }));
                menu.Items.Add(MenuItem("Move to Notes", delegate
                {
                    _app.HideSticky(note);
                    note.IsSticky = false;
                    SetFilter("notes");
                }));
            }
            else
            {
                menu.Items.Add(MenuItem("Turn into desktop sticky", delegate
                {
                    _app.ShowSticky(note, true);
                    SetFilter("stickies");
                }));
            }

            menu.Items.Add(MenuItem(note.IsPinned ? "Turn off Keep on top" : "Keep on top", delegate
            {
                note.IsPinned = !note.IsPinned;
            }));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuItem("Delete note", delegate { DeleteNote(note); }));
            return menu;
        }

        private void ShowSettings(bool showAi)
        {
            SettingsWindow window = new SettingsWindow(_app, this, showAi);
            window.ShowDialog();
            if (_aiAssistantPanel != null)
            {
                _aiAssistantPanel.RefreshConfiguration();
            }
        }

        private ContextMenu CreateGlobalStickyMenu()
        {
            ContextMenu menu = DarkMenu();
            menu.Items.Add(MenuItem("New note", delegate { CreateRegularNote(); }));
            menu.Items.Add(MenuItem("Open file...", delegate { ShowOpenDialog(); }));
            menu.Items.Add(MenuItem("Save as...", delegate { SaveCurrent(true); }));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuItem("Find...", delegate { ShowFind(); }));
            menu.Items.Add(MenuItem("Replace...", delegate { ShowReplace(); }));
            menu.Items.Add(MenuItem("Go to line...", delegate { ShowGoToLine(); }));
            menu.Items.Add(MenuItem("Print...", delegate { PrintCurrent(); }));

            MenuItem wordWrap = MenuItem("Word wrap", delegate { ToggleWordWrap(); });
            wordWrap.IsCheckable = true;
            menu.Items.Add(wordWrap);
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuItem("Show all stickies", delegate { _app.ShowAllStickies(); }));
            menu.Items.Add(MenuItem("Hide all stickies", delegate { _app.HideAllStickies(); }));
            menu.Items.Add(MenuItem("Reset desktop layout", delegate { _app.ResetStickyLayout(); }));

            MenuItem startup = MenuItem("Start with Windows", delegate
            {
                if (_app.StartupRegistration == null)
                {
                    return;
                }

                StartupRegistrationState current = _app.StartupRegistration.GetState();
                bool enable = !current.IsRegistered || !current.MatchesExpectedCommand;
                StartupRegistrationResult result = _app.StartupRegistration.SetEnabled(enable);
                if (!result.Succeeded)
                {
                    MessageBox.Show(this, result.ErrorMessage, "Startup setting", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            });
            startup.IsCheckable = true;
            menu.Items.Add(startup);
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuItem("Exit The Notepad", delegate
            {
                if (_app.Lifecycle != null)
                {
                    _app.Lifecycle.RequestExit();
                }
                else
                {
                    Close();
                }
            }));

            menu.Opened += delegate
            {
                wordWrap.IsChecked = _wordWrap;
                if (_app.StartupRegistration != null)
                {
                    StartupRegistrationState state = _app.StartupRegistration.GetState();
                    startup.IsChecked = state.IsRegistered && state.MatchesExpectedCommand;
                    startup.ToolTip = state.Succeeded ? null : state.ErrorMessage;
                }
            };
            return menu;
        }
        private static ContextMenu DarkMenu()
        {
            return new ContextMenu
            {
                Background = Ui.Brush("#282C2E"),
                Foreground = Ui.Brush("#F4F6F7"),
                BorderBrush = Ui.Brush("#52575A"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4),
                Template = Ui.DarkContextMenuTemplate()
            };
        }

        private static MenuItem MenuItem(string label, Action action)
        {
            MenuItem item = new MenuItem();
            item.Header = label;
            item.Style = Ui.DarkMenuItemStyle();
            item.Click += delegate { action(); };
            return item;
        }

        private void CreateRegularNote()
        {
            NoteDocument note = _workspace.CreateRegularNote();
            AttachNote(note);
            SetFilter("notes");
            SelectNote(note, true);
            RefreshTabs();
            ScheduleSave();
        }

        private void CreateNewSticky()
        {
            string[] tones = { "amber", "purple", "teal" };
            NoteDocument note = _workspace.CreateStickyNote();
            note.Tone = tones[_app.Session.Notes.Count % tones.Length];
            note.Body = string.Empty;
            note.IsVisible = true;

            _app.PrepareNewStickyPlacement(note);
            AttachNote(note);
            SetFilter("stickies");
            SelectNote(note, true);
            _app.ShowSticky(note, true);
            RefreshTabs();
            ScheduleSave();
        }

        private void ShowOpenDialog()
        {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Title = "Open text files";
            dialog.Filter = "Text files (*.txt;*.md;*.log;*.csv;*.json;*.xml)|*.txt;*.md;*.log;*.csv;*.json;*.xml|All files (*.*)|*.*";
            dialog.Multiselect = true;
            dialog.CheckFileExists = true;
            if (dialog.ShowDialog(this) == true)
            {
                OpenFiles(dialog.FileNames);
            }
        }

        public void OpenFiles(string[] paths)
        {
            try
            {
                List<NoteDocument> opened = _workspace.OpenFiles(paths);
                for (int index = 0; index < opened.Count; index++)
                {
                    AttachNote(opened[index]);
                }

                NoteDocument last = opened.LastOrDefault();
                if (last != null)
                {
                    SetFilter("notes");
                    SelectNote(last, true);
                }

                RefreshTabs();
                ScheduleSave();
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    this,
                    "The file could not be opened.\n\n" + exception.Message,
                    "Open file",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private bool SaveCurrent(bool saveAs)
        {
            return SaveDocument(_selectedNote, saveAs);
        }

        private bool SaveDocument(NoteDocument note, bool saveAs)
        {
            if (note == null)
            {
                return true;
            }

            if (note == _pendingEditorNote)
            {
                FlushPendingEditorText(false);
            }

            try
            {
                if (saveAs || string.IsNullOrWhiteSpace(note.FilePath))
                {
                    SaveFileDialog dialog = new SaveFileDialog();
                    dialog.Title = "Save text file";
                    dialog.Filter = "Text file (*.txt)|*.txt|Markdown file (*.md)|*.md|All files (*.*)|*.*";
                    dialog.AddExtension = true;
                    dialog.DefaultExt = ".txt";
                    dialog.OverwritePrompt = true;
                    dialog.FileName = string.IsNullOrWhiteSpace(note.FilePath)
                        ? SanitizeFileName(note.Title) + ".txt"
                        : Path.GetFileName(note.FilePath);
                    if (!string.IsNullOrWhiteSpace(note.FilePath))
                    {
                        dialog.InitialDirectory = Path.GetDirectoryName(note.FilePath);
                    }

                    if (dialog.ShowDialog(this) != true)
                    {
                        return false;
                    }

                    _workspace.SaveAs(note, dialog.FileName, true);
                }
                else
                {
                    _workspace.Save(note);
                }

                _app.SaveNow();
                RefreshTabs();
                RefreshNoteList();
                UpdateStatus();
                return true;
            }
            catch (DocumentChangedOnDiskException exception)
            {
                note.HasExternalConflict = true;
                MessageBoxResult result = MessageBox.Show(
                    this,
                    exception.Message + "\n\nSave your version as a new file instead?",
                    "File changed on disk",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                return result == MessageBoxResult.Yes && SaveDocument(note, true);
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    this,
                    "The document could not be saved.\n\n" + exception.Message,
                    "Save file",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return false;
            }
        }

        private bool PromptToSave(NoteDocument note)
        {
            if (note == _pendingEditorNote)
            {
                FlushPendingEditorText(true);
            }

            if (note == null || !note.IsDirty || string.IsNullOrWhiteSpace(note.FilePath))
            {
                return true;
            }

            MessageBoxResult choice = MessageBox.Show(
                this,
                "Save file changes to \"" + note.Title + "\"?",
                "Unsaved file changes",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);
            if (choice == MessageBoxResult.Cancel)
            {
                return false;
            }

            if (choice == MessageBoxResult.Yes)
            {
                return SaveDocument(note, false);
            }

            try
            {
                _updatingNoteFromEditor = true;
                _workspace.DiscardChanges(note);
                _updatingNoteFromEditor = false;
                if (note == _selectedNote)
                {
                    SyncEditorFromSelectedNote();
                }

                RefreshTabs();
                RefreshNoteList();
                UpdateStatus();
                ScheduleSave();
                return true;
            }
            catch (Exception exception)
            {
                _updatingNoteFromEditor = false;
                MessageBox.Show(
                    this,
                    "The original file could not be reloaded, so your changes were kept.\n\n" + exception.Message,
                    "Discard file changes",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }
        }
        private static string SanitizeFileName(string value)
        {
            string result = string.IsNullOrWhiteSpace(value) ? "Untitled" : value;
            char[] invalid = Path.GetInvalidFileNameChars();
            for (int index = 0; index < invalid.Length; index++)
            {
                result = result.Replace(invalid[index], '_');
            }

            return result;
        }
        private void SetFilter(string filter)
        {
            _activeFilter = filter;
            foreach (KeyValuePair<string, Button> pair in _navigationButtons)
            {
                pair.Value.Background = pair.Key == filter ? Ui.Brush("#12FFFFFF") : Brushes.Transparent;
                pair.Value.BorderBrush = pair.Key == filter ? Ui.Brush("#39B9F6") : Brushes.Transparent;
                pair.Value.BorderThickness = pair.Key == filter ? new Thickness(3, 0, 0, 0) : new Thickness(0);
                AutomationProperties.SetItemStatus(pair.Value, pair.Key == filter ? "Selected" : "Not selected");
            }

            if (_selectedNote == null || !MatchesFilter(_selectedNote, filter))
            {
                NoteDocument first = GetFilteredNotes(filter).FirstOrDefault();
                if (first != null)
                {
                    SelectNote(first, false);
                }
                else
                {
                    ShowEmptyFilterState();
                }
            }

            RefreshNoteList();
        }

        private List<NoteDocument> GetFilteredNotes(string filter)
        {
            IEnumerable<NoteDocument> notes = _app.Session.Notes;
            if (filter == "notes")
            {
                notes = notes.Where(delegate (NoteDocument note) { return !note.IsSticky; });
            }
            else if (filter == "stickies")
            {
                notes = notes.Where(delegate (NoteDocument note) { return note.IsSticky; });
            }
            else if (filter == "pinned")
            {
                notes = notes.Where(delegate (NoteDocument note) { return note.IsPinned; });
            }
            else if (filter == "recent")
            {
                notes = notes.OrderByDescending(delegate (NoteDocument note) { return note.UpdatedAtUtc; });
            }

            return notes.ToList();
        }

        private static bool MatchesFilter(NoteDocument note, string filter)
        {
            if (note == null)
            {
                return false;
            }

            if (filter == "notes")
            {
                return !note.IsSticky;
            }

            if (filter == "stickies")
            {
                return note.IsSticky;
            }

            if (filter == "pinned")
            {
                return note.IsPinned;
            }

            return true;
        }

        private void ShowEmptyFilterState()
        {
            _selectedNote = null;
            _app.Session.SelectedNoteId = string.Empty;
            _syncingEditor = true;
            _editor.IsReadOnly = true;
            _editor.Text = _activeFilter == "notes"
                ? "No regular notes yet."
                : _activeFilter == "stickies"
                    ? "No sticky notes yet."
                    : "Nothing to show here.";
            _syncingEditor = false;
            UpdateLineNumbers();
            _cursorStatus.Text = "Ln 1, Col 1";
            _lineStatus.Text = "0 lines";
            _characterStatus.Text = "0 characters";
        }

        private void ToggleNavigator()
        {
            _navigatorCollapsed = !_navigatorCollapsed;
            ApplyNavigatorState();
            ScheduleSave();
        }

        private void ApplyNavigatorState()
        {
            _navigationColumn.Width = new GridLength(_navigatorCollapsed ? 58 : 136);
            for (int index = 0; index < _navigationLabels.Count; index++)
            {
                _navigationLabels[index].Visibility = _navigatorCollapsed ? Visibility.Collapsed : Visibility.Visible;
            }

            foreach (Button button in _navigationButtons.Values)
            {
                button.HorizontalContentAlignment = _navigatorCollapsed
                    ? HorizontalAlignment.Center
                    : HorizontalAlignment.Left;
                button.Padding = _navigatorCollapsed
                    ? new Thickness(0)
                    : new Thickness(16, 0, 8, 0);
            }
        }

        private void AttachAllNotes()
        {
            for (int index = 0; index < _app.Session.Notes.Count; index++)
            {
                AttachNote(_app.Session.Notes[index]);
            }
        }

        private void AttachNote(NoteDocument note)
        {
            note.PropertyChanged -= NotePropertyChanged;
            note.PropertyChanged += NotePropertyChanged;
        }

        private void NotePropertyChanged(object sender, PropertyChangedEventArgs args)
        {
            NoteDocument note = sender as NoteDocument;
            if (note == null)
            {
                return;
            }

            if (_updatingNoteFromEditor)
            {
                return;
            }

            if (args.PropertyName == "Body")
            {
                _workspace.SynchronizeFromNote(note);
            }

            if (note == _selectedNote && !_updatingNoteFromEditor &&
                (args.PropertyName == "Body" || args.PropertyName == "FilePath"))
            {
                SyncEditorFromSelectedNote();
            }

            if (args.PropertyName == "Title" || args.PropertyName == "Body" ||
                args.PropertyName == "IsDirty" || args.PropertyName == "IsOpen" ||
                args.PropertyName == "FilePath" || args.PropertyName == "HasExternalConflict")
            {
                RefreshTabs();
                UpdateStatus();
            }

            if (args.PropertyName != "UpdatedAtUtc" &&
                args.PropertyName != "Left" &&
                args.PropertyName != "Top" &&
                args.PropertyName != "Width" &&
                args.PropertyName != "Height")
            {
                RefreshNoteList();
            }

            ScheduleSave();
        }
        private void SyncEditorFromSelectedNote()
        {
            if (_selectedNote == null || _editor == null)
            {
                return;
            }

            string value = (_selectedNote.Body ?? string.Empty).Replace("\n", Environment.NewLine);
            if (_editor.Text == value)
            {
                UpdateLineNumbers();
                UpdateStatus();
                return;
            }

            int caret = _editor.CaretIndex;
            _syncingEditor = true;
            _editor.Text = value;
            _editor.CaretIndex = Math.Min(caret, _editor.Text.Length);
            _syncingEditor = false;
            UpdateLineNumbers();
            UpdateStatus();
        }
        private void EditorTextChanged(object sender, TextChangedEventArgs args)
        {
            if (_syncingEditor || _selectedNote == null)
            {
                return;
            }

            _pendingEditorNote = _selectedNote;
            _editSyncTimer.Stop();
            _editSyncTimer.Start();
            UpdateLineNumbers();
            UpdateStatus();
            _saveStatus.Text = "Editing...";
            _saveStatus.Foreground = Ui.Brush("#FFD79A");
        }

        private void EditSyncTimerTick(object sender, EventArgs args)
        {
            FlushPendingEditorText(true);
        }

        private void FlushPendingEditorText(bool scheduleRecovery)
        {
            _editSyncTimer.Stop();
            NoteDocument note = _pendingEditorNote;
            _pendingEditorNote = null;
            if (note == null || _editor == null)
            {
                return;
            }

            string text = note == _selectedNote ? _editor.Text : note.Body;
            _updatingNoteFromEditor = true;
            try
            {
                _workspace.UpdateText(note, text);
            }
            finally
            {
                _updatingNoteFromEditor = false;
            }

            RefreshNoteList();
            RefreshTabs();
            UpdateLineNumbers();
            UpdateStatus();
            if (scheduleRecovery)
            {
                ScheduleSave();
            }
        }
        private void UpdateLineNumbers()
        {
            if (_lineNumbers == null || _editor == null)
            {
                return;
            }

            int lineCount = Math.Max(1, _editor.LineCount);
            if (_wordWrap || lineCount > 5000)
            {
                _lineNumbers.Text = string.Empty;
                return;
            }

            StringBuilder numbers = new StringBuilder();
            for (int line = 1; line <= lineCount; line++)
            {
                if (line > 1)
                {
                    numbers.AppendLine();
                }

                numbers.Append(line);
            }

            _lineNumbers.Text = numbers.ToString();
        }
        private void UpdateStatus()
        {
            if (_editor == null || _selectedNote == null)
            {
                return;
            }

            int caret = Math.Max(0, Math.Min(_editor.CaretIndex, _editor.Text.Length));
            int lineIndex = _editor.GetLineIndexFromCharacterIndex(caret);
            int lineStart = lineIndex < 0 ? 0 : _editor.GetCharacterIndexFromLineIndex(lineIndex);
            int line = Math.Max(1, lineIndex + 1);
            int column = Math.Max(1, caret - lineStart + 1);
            string body = _selectedNote.Body ?? string.Empty;
            if (!object.ReferenceEquals(body, _statusBodySnapshot))
            {
                _statusBodySnapshot = body;
                _statusLineCount = string.IsNullOrEmpty(body) ? 0 : Math.Max(1, _editor.LineCount);
                _statusCharacterCount = body.Length > 1000000
                    ? body.Length
                    : StringInfo.ParseCombiningCharacters(body).Length;
            }

            _cursorStatus.Text = "Ln " + line + ", Col " + column;
            _lineStatus.Text = _statusLineCount + (_statusLineCount == 1 ? " line" : " lines");
            _characterStatus.Text = _statusCharacterCount + (_statusCharacterCount == 1 ? " character" : " characters");
            _encodingStatus.Text = EditorWorkspace.GetEncodingLabel(_selectedNote);
            _lineEndingStatus.Text = EditorWorkspace.GetLineEndingLabel(_selectedNote);
            _zoomStatus.Text = Math.Round((_editor.FontSize / _baseEditorFontSize) * 100) + "%";

            if (_selectedNote.HasExternalConflict)
            {
                _saveStatus.Text = "Changed on disk";
                _saveStatus.Foreground = Ui.Brush("#FFB4AB");
            }
            else if (_selectedNote.IsDirty)
            {
                _saveStatus.Text = string.IsNullOrWhiteSpace(_selectedNote.FilePath)
                    ? "Unsaved - recovery on"
                    : "Modified";
                _saveStatus.Foreground = Ui.Brush("#FFD79A");
            }
            else
            {
                _saveStatus.Text = string.IsNullOrWhiteSpace(_selectedNote.FilePath)
                    ? "Recovery ready"
                    : "Saved to file";
                _saveStatus.Foreground = Ui.Brush("#9FE6B4");
            }
        }
        private void SaveTimerTick(object sender, EventArgs args)
        {
            _saveTimer.Stop();
            try
            {
                _app.SaveNow();
                if (_selectedNote != null && _selectedNote.IsDirty)
                {
                    _saveStatus.Text = string.IsNullOrWhiteSpace(_selectedNote.FilePath)
                        ? "Recovery saved"
                        : "Recovery saved - file modified";
                    _saveStatus.Foreground = Ui.Brush("#FFD79A");
                }
                else
                {
                    UpdateStatus();
                }
            }
            catch
            {
                _saveStatus.Text = "Recovery save failed";
                _saveStatus.Foreground = Ui.Brush("#FFB4AB");
            }
        }
        private void UndoTimerTick(object sender, EventArgs args)
        {
            _undoTimer.Stop();
            _deletedNote = null;
            _undoToast.Visibility = Visibility.Collapsed;
        }

        private void UndoDelete()
        {
            if (_deletedNote == null)
            {
                return;
            }

            NoteDocument note = _deletedNote;
            int index = Math.Max(0, Math.Min(_deletedIndex, _app.Session.Notes.Count));
            _app.Session.Notes.Insert(index, note);
            AttachNote(note);
            _deletedNote = null;
            _undoTimer.Stop();
            _undoToast.Visibility = Visibility.Collapsed;
            SelectNote(note, true);
            if (note.IsVisible)
            {
                _app.ShowSticky(note, true);
            }

            ScheduleSave();
        }

        private void ShowFind()
        {
            string value;
            if (TextPrompt.Show(this, "Find", "Text to find", _findText, out value))
            {
                _findText = value;
                FindNext();
            }
        }

        private bool FindNext()
        {
            if (string.IsNullOrEmpty(_findText) || _editor == null)
            {
                return false;
            }

            int start = Math.Min(_editor.SelectionStart + _editor.SelectionLength, _editor.Text.Length);
            int index = _editor.Text.IndexOf(_findText, start, StringComparison.CurrentCultureIgnoreCase);
            if (index < 0 && start > 0)
            {
                index = _editor.Text.IndexOf(_findText, 0, StringComparison.CurrentCultureIgnoreCase);
            }

            if (index < 0)
            {
                MessageBox.Show(this, "No more matches were found.", "Find", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }

            _editor.Select(index, _findText.Length);
            _editor.Focus();
            return true;
        }

        private void ShowReplace()
        {
            string find;
            if (!TextPrompt.Show(this, "Replace", "Text to find", _findText, out find) || string.IsNullOrEmpty(find))
            {
                return;
            }

            string replacement;
            if (!TextPrompt.Show(this, "Replace", "Replace with", string.Empty, out replacement))
            {
                return;
            }

            _findText = find;
            MessageBoxResult choice = MessageBox.Show(
                this,
                "Choose Yes to replace every match, or No to replace the next match.",
                "Replace",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);
            if (choice == MessageBoxResult.Yes)
            {
                int count = 0;
                int search = 0;
                StringBuilder result = new StringBuilder();
                while (search < _editor.Text.Length)
                {
                    int match = _editor.Text.IndexOf(find, search, StringComparison.CurrentCultureIgnoreCase);
                    if (match < 0)
                    {
                        result.Append(_editor.Text.Substring(search));
                        break;
                    }

                    result.Append(_editor.Text.Substring(search, match - search));
                    result.Append(replacement);
                    search = match + find.Length;
                    count++;
                }

                if (count > 0)
                {
                    _editor.Text = result.ToString();
                }
                else
                {
                    MessageBox.Show(this, "No matches were found.", "Replace", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            else if (choice == MessageBoxResult.No && FindNext())
            {
                _editor.SelectedText = replacement;
            }
        }

        private void ShowGoToLine()
        {
            string value;
            if (!TextPrompt.Show(this, "Go to line", "Line number", "1", out value))
            {
                return;
            }

            int line;
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out line) || line < 1 || line > _editor.LineCount)
            {
                MessageBox.Show(this, "Enter a line number from 1 to " + Math.Max(1, _editor.LineCount) + ".", "Go to line", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _editor.CaretIndex = _editor.GetCharacterIndexFromLineIndex(line - 1);
            _editor.Focus();
            _editor.ScrollToLine(line - 1);
        }

        private void PrintCurrent()
        {
            if (_selectedNote == null)
            {
                return;
            }

            PrintDialog dialog = new PrintDialog();
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            FlowDocument document = new FlowDocument();
            document.FontFamily = Ui.EditorFont;
            document.FontSize = 12;
            document.PagePadding = new Thickness(54);
            document.ColumnWidth = double.PositiveInfinity;
            document.Blocks.Add(new Paragraph(new Run(_editor.Text)));
            dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, _selectedNote.Title);
        }

        private void ToggleWordWrap()
        {
            SetWordWrap(!_wordWrap);
        }

        private void AdjustZoom(double percentage)
        {
            double clamped = Math.Max(60, Math.Min(220, percentage));
            _editor.FontSize = _baseEditorFontSize * clamped / 100;
            TextBlock.SetLineHeight(_editor, Math.Max(22, _editor.FontSize * 1.78));
            _lineNumbers.FontSize = Math.Max(11, _editor.FontSize - 2);
            _lineNumbers.LineHeight = Math.Max(22, _editor.FontSize * 1.78);
            UpdateLineNumbers();
            UpdateStatus();
        }

        private void CycleTabs(bool backwards)
        {
            List<NoteDocument> documents = _workspace.GetOpenDocuments();
            if (documents.Count < 2)
            {
                return;
            }

            int current = documents.IndexOf(_selectedNote);
            int next = backwards
                ? (current <= 0 ? documents.Count - 1 : current - 1)
                : (current + 1) % documents.Count;
            OpenTab(documents[next], true);
        }

        private void FocusFirstTab()
        {
            if (_tabStack != null && _tabStack.Children.Count > 0)
            {
                Border tab = _tabStack.Children[0] as Border;
                StackPanel panel = tab == null ? null : tab.Child as StackPanel;
                Button button = panel == null || panel.Children.Count == 0 ? null : panel.Children[0] as Button;
                if (button != null)
                {
                    button.Focus();
                    return;
                }
            }

            Button navigation;
            if (_navigationButtons.TryGetValue(_activeFilter, out navigation))
            {
                navigation.Focus();
            }
        }

        private void MainWindowPreviewMouseWheel(object sender, MouseWheelEventArgs args)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
            {
                return;
            }

            double current = (_editor.FontSize / _baseEditorFontSize) * 100;
            AdjustZoom(current + (args.Delta > 0 ? 10 : -10));
            args.Handled = true;
        }

        private void MainWindowPreviewDragOver(object sender, DragEventArgs args)
        {
            args.Effects = args.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            args.Handled = true;
        }

        private void MainWindowDrop(object sender, DragEventArgs args)
        {
            string[] paths = args.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null)
            {
                OpenFiles(paths);
            }
        }
        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void MainWindowPreviewKeyDown(object sender, KeyEventArgs args)
        {
            ModifierKeys modifiers = Keyboard.Modifiers;
            Key effectiveKey = args.Key == Key.System ? args.SystemKey : args.Key;
            if ((modifiers & ModifierKeys.Alt) == ModifierKeys.Alt && effectiveKey == Key.Space)
            {
                Point menuPoint = PointToScreen(new Point(8, 8));
                SystemCommands.ShowSystemMenu(this, menuPoint);
                args.Handled = true;
            }
            else if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && args.Key == Key.A)
            {
                _aiAssistantPanel.Toggle();
                args.Handled = true;
            }
            else if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && args.Key == Key.N)
            {
                CreateNewSticky();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.N)
            {
                CreateRegularNote();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.O)
            {
                ShowOpenDialog();
                args.Handled = true;
            }
            else if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && args.Key == Key.S)
            {
                SaveCurrent(true);
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.S)
            {
                SaveCurrent(false);
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.W)
            {
                CloseDocument(_selectedNote);
                args.Handled = true;
            }
            else if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && args.Key == Key.T)
            {
                ReopenLastClosed();
                args.Handled = true;
            }
            else if ((modifiers & ModifierKeys.Control) != 0 && args.Key == Key.Tab)
            {
                CycleTabs((modifiers & ModifierKeys.Shift) != 0);
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.F)
            {
                ShowFind();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.H)
            {
                ShowReplace();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.G)
            {
                ShowGoToLine();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.P)
            {
                PrintCurrent();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.Z && _editor.CanUndo)
            {
                _editor.Undo();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.Y && _editor.CanRedo)
            {
                _editor.Redo();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Alt && args.SystemKey == Key.Z)
            {
                ToggleWordWrap();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && (args.Key == Key.OemPlus || args.Key == Key.Add))
            {
                AdjustZoom((_editor.FontSize / _baseEditorFontSize) * 100 + 10);
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && (args.Key == Key.OemMinus || args.Key == Key.Subtract))
            {
                AdjustZoom((_editor.FontSize / _baseEditorFontSize) * 100 - 10);
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && (args.Key == Key.D0 || args.Key == Key.NumPad0))
            {
                AdjustZoom(100);
                args.Handled = true;
            }
            else if (args.Key == Key.F3)
            {
                FindNext();
                args.Handled = true;
            }
            else if (args.Key == Key.F6)
            {
                FocusFirstTab();
                args.Handled = true;
            }
            else if (modifiers == ModifierKeys.Control && args.Key == Key.B)
            {
                ToggleNavigator();
                args.Handled = true;
            }
        }

        private void MainWindowClosing(object sender, CancelEventArgs args)
        {
            FlushPendingEditorText(false);
            EditorCloseDisposition disposition = _app.HandleEditorCloseRequest();
            if (disposition == EditorCloseDisposition.CancelAndHide)
            {
                try
                {
                    _app.SaveNow();
                }
                catch (Exception exception)
                {
                    MessageBox.Show(
                        this,
                        "Recovery could not be saved before The Notepad was hidden.\n\n" + exception.Message,
                        "Recovery save failed",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    _app.CancelExitRequest();
                    args.Cancel = true;
                    return;
                }

                args.Cancel = true;
                return;
            }

            List<NoteDocument> documents = _workspace.GetOpenDocuments();
            for (int index = 0; index < documents.Count; index++)
            {
                if (!PromptToSave(documents[index]))
                {
                    _app.CancelExitRequest();
                    args.Cancel = true;
                    return;
                }
            }

            _saveTimer.Stop();
            _editSyncTimer.Stop();
            _undoTimer.Stop();
            CaptureSessionState();
            _app.BeginShutdown();
        }

        private void MainWindowClosed(object sender, EventArgs args)
        {
            if (_aiAssistantPanel != null)
            {
                _aiAssistantPanel.Dispose();
                _aiAssistantPanel = null;
            }
            _app.CompleteShutdown();
        }
    }
}
