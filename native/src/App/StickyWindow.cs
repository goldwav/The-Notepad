using System;
using System.Globalization;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Shell;
using TheNotepad.Core;

namespace TheNotepad.App
{
    public sealed class StickyWindow : Window
    {
        private readonly TheNotepadApplication _app;
        private readonly NoteDocument _note;
        private Border _surface;
        private TextBlock _title;
        private TextBox _body;
        private Button _pinButton;
        private CheckBox _keepOnTop;
        private ContextMenu _contextMenu;
        private MenuItem _pinMenuItem;
        private bool _syncingBody;
        private bool _applyingPlacement;
        private bool _allowClose;

        public StickyWindow(TheNotepadApplication app, NoteDocument note)
        {
            _app = app;
            _note = note;
            Language = XmlLanguage.GetLanguage(CultureInfo.CurrentUICulture.IetfLanguageTag);

            Title = note.Title;
            AutomationProperties.SetName(this, "Sticky note: " + DisplayTitle());
            AutomationProperties.SetAutomationId(this, "StickyWindow." + note.Id);
            AutomationProperties.SetHelpText(this, "Desktop sticky note. Press F6 for note controls, Shift+F10 for options, or Alt+Space for the window menu.");
            Width = note.Width;
            Height = note.Height;
            MinWidth = 220;
            MinHeight = 160;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = note.Left;
            Top = note.Top;
            ShowInTaskbar = true;
            ShowActivated = false;
            AllowsTransparency = false;
            Background = Brushes.Transparent;
            Topmost = note.IsPinned;

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                CornerRadius = new CornerRadius(14),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6),
                UseAeroCaptionButtons = false
            });

            Content = BuildContent();

            Loaded += delegate
            {
                ApplyPlacementFromNote();
            };
            LocationChanged += SavePlacement;
            SizeChanged += SavePlacement;
            Closing += OnClosing;
            Closed += delegate { _note.PropertyChanged -= OnNoteChanged; };
            PreviewKeyDown += OnPreviewKeyDown;
            _note.PropertyChanged += OnNoteChanged;
        }

        public NoteDocument Note
        {
            get { return _note; }
        }

        public void ApplyPlacementFromNote()
        {
            _applyingPlacement = true;
            Left = _note.Left;
            Top = _note.Top;
            Width = _note.Width;
            Height = _note.Height;
            _applyingPlacement = false;
        }

        public void CloseForDelete()
        {
            _allowClose = true;
            Close();
        }

        public void CloseForShutdown()
        {
            _allowClose = true;
            Close();
        }

        private UIElement BuildContent()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 40 });

            var header = new Grid
            {
                Margin = new Thickness(12, 0, 8, 0),
                Cursor = Cursors.SizeAll
            };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.MouseLeftButtonDown += OnHeaderMouseDown;

            _title = new TextBlock
            {
                Text = DisplayTitle(),
                FontFamily = Ui.Font,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Text,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            AutomationProperties.SetName(_title, "Sticky note title: " + DisplayTitle());
            AutomationProperties.SetAutomationId(_title, "Sticky.Title");
            AutomationProperties.SetHeadingLevel(_title, AutomationHeadingLevel.Level2);
            header.Children.Add(_title);

            _pinButton = Ui.IconButton("\uE718", "Keep on top");
            _pinButton.Foreground = _note.IsPinned ? Ui.Accent : Ui.Muted;
            AutomationProperties.SetAutomationId(_pinButton, "Sticky.KeepOnTopButton");
            AutomationProperties.SetItemStatus(_pinButton, _note.IsPinned ? "On" : "Off");
            AutomationProperties.SetHelpText(_pinButton, "Toggle whether this sticky note stays above other windows. Current state: " + (_note.IsPinned ? "on." : "off."));
            _pinButton.Click += delegate
            {
                _note.IsPinned = !_note.IsPinned;
                _app.SaveNow();
            };
            Grid.SetColumn(_pinButton, 1);
            header.Children.Add(_pinButton);

            var openButton = Ui.IconButton("\uE8A7", "Open in editor");
            AutomationProperties.SetAutomationId(openButton, "Sticky.OpenInEditor");
            openButton.Click += delegate { _app.OpenInEditor(_note); };
            Grid.SetColumn(openButton, 2);
            header.Children.Add(openButton);

            var hideButton = Ui.IconButton("\uE711", "Hide sticky");
            AutomationProperties.SetAutomationId(hideButton, "Sticky.Hide");
            hideButton.Click += delegate { _app.HideSticky(_note); };
            Grid.SetColumn(hideButton, 3);
            header.Children.Add(hideButton);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            _body = new TextBox
            {
                Text = _note.Body ?? string.Empty,
                AcceptsReturn = true,
                AcceptsTab = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Foreground = Ui.Text,
                CaretBrush = Ui.Text,
                FontFamily = Ui.Font,
                FontSize = 15,
                Padding = new Thickness(14, 8, 14, 10),
                SelectionBrush = Ui.AccentDim
            };
            _body.Language = Language;
            _body.FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            AutomationProperties.SetName(_body, "Sticky note text: " + DisplayTitle());
            AutomationProperties.SetAutomationId(_body, "Sticky.Body");
            AutomationProperties.SetHelpText(_body, "Edit the sticky note. Press F6 to move to note controls, Shift+F10 for note options, or Alt+Space for the window menu.");
            InputMethod.SetIsInputMethodEnabled(_body, true);
            InputMethod.SetIsInputMethodSuspended(_body, false);
            _body.TextChanged += delegate
            {
                if (_syncingBody)
                {
                    return;
                }

                _note.Body = _body.Text;
                _app.ScheduleSave();
            };
            Grid.SetRow(_body, 1);
            root.Children.Add(_body);

            var footer = new Grid { Margin = new Thickness(14, 0, 12, 4) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _keepOnTop = new CheckBox
            {
                Content = "Keep on top",
                IsChecked = _note.IsPinned,
                Foreground = Ui.Muted,
                FontFamily = Ui.Font,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(_keepOnTop, "Keep sticky note on top");
            AutomationProperties.SetAutomationId(_keepOnTop, "Sticky.KeepOnTopCheckbox");
            AutomationProperties.SetHelpText(_keepOnTop, "When checked, this sticky note stays above other windows.");
            _keepOnTop.Click += delegate
            {
                _note.IsPinned = _keepOnTop.IsChecked == true;
                _app.SaveNow();
            };
            footer.Children.Add(_keepOnTop);

            var hint = new TextBlock
            {
                Text = "Double-click header to open",
                Foreground = Ui.Subtle,
                FontFamily = Ui.Font,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(hint, 1);
            footer.Children.Add(hint);
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            _surface = new Border
            {
                Background = Ui.StickyBackground(_note.Tone),
                BorderBrush = Ui.StickyBorder(_note.Tone),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Effect = Ui.DropShadow(),
                Child = root
            };
            _contextMenu = BuildContextMenu();
            _surface.ContextMenu = _contextMenu;
            return _surface;
        }

        private ContextMenu BuildContextMenu()
        {
            var menu = new ContextMenu
            {
                Background = Ui.Panel,
                Foreground = Ui.Text,
                BorderBrush = Ui.Divider,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4),
                Template = Ui.DarkContextMenuTemplate()
            };
            AutomationProperties.SetName(menu, "Sticky note options");
            AutomationProperties.SetAutomationId(menu, "Sticky.OptionsMenu");

            var open = new MenuItem { Header = "Open in editor" };
            open.Style = Ui.DarkMenuItemStyle();
            AutomationProperties.SetName(open, "Open sticky note in editor");
            AutomationProperties.SetAutomationId(open, "Sticky.Options.OpenInEditor");
            open.Click += delegate { _app.OpenInEditor(_note); };
            menu.Items.Add(open);

            _pinMenuItem = new MenuItem { Header = "Keep on top", IsCheckable = true, IsChecked = _note.IsPinned };
            _pinMenuItem.Style = Ui.DarkMenuItemStyle();
            AutomationProperties.SetName(_pinMenuItem, "Keep sticky note on top");
            AutomationProperties.SetAutomationId(_pinMenuItem, "Sticky.Options.KeepOnTop");
            AutomationProperties.SetHelpText(_pinMenuItem, "Toggle whether this sticky note stays above other windows.");
            _pinMenuItem.Click += delegate
            {
                _note.IsPinned = _pinMenuItem.IsChecked;
                _app.SaveNow();
            };
            menu.Items.Add(_pinMenuItem);

            menu.Items.Add(new Separator());

            var hide = new MenuItem { Header = "Hide sticky" };
            hide.Style = Ui.DarkMenuItemStyle();
            AutomationProperties.SetName(hide, "Hide sticky note");
            AutomationProperties.SetAutomationId(hide, "Sticky.Options.Hide");
            hide.Click += delegate { _app.HideSticky(_note); };
            menu.Items.Add(hide);

            var remove = new MenuItem { Header = "Delete note" };
            remove.Style = Ui.DarkMenuItemStyle();
            AutomationProperties.SetName(remove, "Delete sticky note");
            AutomationProperties.SetAutomationId(remove, "Sticky.Options.Delete");
            remove.Click += delegate { _app.EditorWindow.DeleteNote(_note); };
            menu.Items.Add(remove);
            return menu;
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            ModifierKeys modifiers = Keyboard.Modifiers;

            if ((modifiers & ModifierKeys.Alt) == ModifierKeys.Alt && key == Key.Space)
            {
                Point menuPoint = PointToScreen(new Point(8, 8));
                SystemCommands.ShowSystemMenu(this, menuPoint);
                e.Handled = true;
                return;
            }

            if (key == Key.F6)
            {
                if (_body != null && _body.IsKeyboardFocusWithin)
                {
                    if ((modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                    {
                        _keepOnTop.Focus();
                    }
                    else
                    {
                        _pinButton.Focus();
                    }
                }
                else if (_body != null)
                {
                    _body.Focus();
                }

                e.Handled = true;
                return;
            }

            if (key == Key.Apps ||
                (key == Key.F10 && (modifiers & ModifierKeys.Shift) == ModifierKeys.Shift))
            {
                OpenOptionsMenu();
                e.Handled = true;
            }
        }

        private void OpenOptionsMenu()
        {
            if (_contextMenu == null || _surface == null)
            {
                return;
            }

            _contextMenu.PlacementTarget = _surface;
            _contextMenu.Placement = PlacementMode.Bottom;
            _contextMenu.HorizontalOffset = 8;
            _contextMenu.IsOpen = true;
            _contextMenu.Focus();
        }

        private void OnHeaderMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                _app.OpenInEditor(_note);
                e.Handled = true;
                return;
            }

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                try
                {
                    DragMove();
                }
                catch (InvalidOperationException)
                {
                }
            }
        }

        private void OnNoteChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<object, PropertyChangedEventArgs>(OnNoteChanged), sender, e);
                return;
            }

            if (e.PropertyName == "Title")
            {
                Title = DisplayTitle();
                _title.Text = DisplayTitle();
                AutomationProperties.SetName(this, "Sticky note: " + DisplayTitle());
                AutomationProperties.SetName(_title, "Sticky note title: " + DisplayTitle());
                AutomationProperties.SetName(_body, "Sticky note text: " + DisplayTitle());
            }
            else if (e.PropertyName == "Body")
            {
                if (_body.Text != (_note.Body ?? string.Empty))
                {
                    _syncingBody = true;
                    _body.Text = _note.Body ?? string.Empty;
                    _syncingBody = false;
                }
            }
            else if (e.PropertyName == "IsPinned")
            {
                Topmost = _note.IsPinned;
                _keepOnTop.IsChecked = _note.IsPinned;
                _pinButton.Foreground = _note.IsPinned ? Ui.Accent : Ui.Muted;
                AutomationProperties.SetItemStatus(_pinButton, _note.IsPinned ? "On" : "Off");
                AutomationProperties.SetHelpText(_pinButton, "Toggle whether this sticky note stays above other windows. Current state: " + (_note.IsPinned ? "on." : "off."));
                if (_pinMenuItem != null)
                {
                    _pinMenuItem.IsChecked = _note.IsPinned;
                    AutomationProperties.SetItemStatus(_pinMenuItem, _note.IsPinned ? "On" : "Off");
                }
            }
            else if (e.PropertyName == "Tone")
            {
                _surface.Background = Ui.StickyBackground(_note.Tone);
                _surface.BorderBrush = Ui.StickyBorder(_note.Tone);
            }
        }

        private void SavePlacement(object sender, EventArgs e)
        {
            if (_applyingPlacement || WindowState != WindowState.Normal)
            {
                return;
            }

            _note.Left = Left;
            _note.Top = Top;
            _note.Width = ActualWidth;
            _note.Height = ActualHeight;
            _app.ScheduleSave();
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            if (_allowClose)
            {
                return;
            }

            e.Cancel = true;
            _app.HideSticky(_note);
        }

        private string DisplayTitle()
        {
            return string.IsNullOrWhiteSpace(_note.Title) ? "Untitled note" : _note.Title;
        }
    }
}
