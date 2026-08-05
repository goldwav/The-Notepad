// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TheNotepad.Core;

namespace TheNotepad.App
{
    internal sealed class SettingsWindow : Window
    {
        private static readonly AiProviderKind[] ProviderKinds =
        {
            AiProviderKind.OpenAI,
            AiProviderKind.Anthropic,
            AiProviderKind.OpenRouter
        };

        private readonly TheNotepadApplication _app;
        private readonly MainWindow _editor;
        private readonly AiSettings _draft;
        private readonly Grid _pageHost;
        private readonly Button _editorTab;
        private readonly Button _aiTab;
        private readonly CheckBox _wordWrap;
        private readonly CheckBox _startWithWindows;
        private readonly Grid _editorPage;
        private readonly Grid _aiPage;
        private readonly ComboBox _provider;
        private readonly ComboBox _model;
        private readonly PasswordBox _apiKey;
        private readonly TextBlock _keyStatus;
        private readonly TextBlock _providerDescription;
        private readonly TextBlock _endpoint;
        private AiProviderKind _editingProvider;
        private bool _loadingProvider;
        private bool _startupInitiallyEnabled;

        public SettingsWindow(
            TheNotepadApplication app,
            MainWindow editor,
            bool showAi)
        {
            if (app == null)
            {
                throw new ArgumentNullException("app");
            }

            if (editor == null)
            {
                throw new ArgumentNullException("editor");
            }

            _app = app;
            _editor = editor;
            _draft = CloneSettings(app.AiSettings);
            _editingProvider = _draft.ActiveProvider;

            Title = "Settings - The Notepad";
            Width = 760;
            Height = 640;
            MinWidth = 680;
            MinHeight = 540;
            Owner = editor;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.CanResize;
            Background = Ui.Brush("#1B1E1F");
            Foreground = Ui.Text;
            FontFamily = Ui.InterfaceFont;
            AutomationProperties.SetName(this, "The Notepad settings");
            AutomationProperties.SetAutomationId(this, "SettingsWindow");

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(72) });
            Content = root;

            root.Children.Add(BuildHeader());

            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(164) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            Border navigationBorder = new Border();
            navigationBorder.Background = Ui.Brush("#191C1D");
            navigationBorder.BorderBrush = Ui.Divider;
            navigationBorder.BorderThickness = new Thickness(0, 1, 1, 0);
            body.Children.Add(navigationBorder);

            StackPanel navigation = new StackPanel();
            navigation.Margin = new Thickness(10, 14, 10, 0);
            navigationBorder.Child = navigation;

            _editorTab = CreateTabButton("Editor", "\uE70F");
            _editorTab.Click += delegate { ShowPage(false); };
            navigation.Children.Add(_editorTab);

            _aiTab = CreateTabButton("AI", "\uEAB7");
            _aiTab.Click += delegate { ShowPage(true); };
            navigation.Children.Add(_aiTab);

            _pageHost = new Grid();
            Grid.SetColumn(_pageHost, 1);
            body.Children.Add(_pageHost);

            _wordWrap = CreateCheckBox("Word wrap");
            _wordWrap.IsChecked = editor.WordWrapEnabled;
            _startWithWindows = CreateCheckBox("Start The Notepad with Windows");
            InitializeStartupState();
            _editorPage = BuildEditorPage();

            _provider = CreateComboBox(false);
            AutomationProperties.SetName(_provider, "AI provider");
            AutomationProperties.SetAutomationId(
                _provider,
                "Settings.AI.Provider");
            _provider.Items.Add("OpenAI API");
            _provider.Items.Add("Anthropic");
            _provider.Items.Add("OpenRouter");
            _provider.SelectionChanged += ProviderSelectionChanged;

            _model = CreateComboBox(true);
            AutomationProperties.SetName(_model, "AI model");
            AutomationProperties.SetAutomationId(_model, "Settings.AI.Model");

            _apiKey = new PasswordBox();
            _apiKey.Height = 38;
            _apiKey.Padding = new Thickness(10, 7, 10, 7);
            _apiKey.Background = Ui.Brush("#151718");
            _apiKey.Foreground = Ui.Text;
            _apiKey.BorderBrush = Ui.Brush("#596267");
            _apiKey.BorderThickness = new Thickness(1);
            _apiKey.PasswordChar = '\u25CF';
            AutomationProperties.SetName(_apiKey, "API key");
            AutomationProperties.SetAutomationId(_apiKey, "Settings.AI.ApiKey");
            AutomationProperties.SetHelpText(
                _apiKey,
                "Leave blank to keep the saved key. API keys are protected for the current Windows user.");

            _keyStatus = BodyText(string.Empty);
            _keyStatus.Margin = new Thickness(0, 7, 0, 0);
            _providerDescription = BodyText(string.Empty);
            _providerDescription.TextWrapping = TextWrapping.Wrap;
            _endpoint = BodyText(string.Empty);
            _endpoint.FontFamily = Ui.EditorFont;
            _endpoint.FontSize = 12;
            _aiPage = BuildAiPage();

            _pageHost.Children.Add(_editorPage);
            _pageHost.Children.Add(_aiPage);

            root.Children.Add(BuildFooter());

            _loadingProvider = true;
            _provider.SelectedIndex = ProviderIndex(_draft.ActiveProvider);
            _loadingProvider = false;
            LoadProviderFields(_draft.ActiveProvider);
            ShowPage(showAi);

            PreviewKeyDown += delegate (object sender, KeyEventArgs args)
            {
                if (args.Key == Key.Escape)
                {
                    Close();
                    args.Handled = true;
                }
            };
        }

        private UIElement BuildHeader()
        {
            Border header = new Border();
            header.BorderBrush = Ui.Divider;
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(24, 15, 24, 12);

            StackPanel stack = new StackPanel();
            header.Child = stack;
            stack.Children.Add(new TextBlock
            {
                Text = "Settings",
                FontSize = 23,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Text
            });
            stack.Children.Add(new TextBlock
            {
                Text = "Choose how the editor behaves and connect an optional AI provider.",
                Margin = new Thickness(0, 5, 0, 0),
                Foreground = Ui.Muted,
                FontSize = 13
            });
            return header;
        }

        private Grid BuildEditorPage()
        {
            Grid page = PageGrid();
            StackPanel content = new StackPanel();
            content.Margin = new Thickness(28, 24, 28, 24);
            page.Children.Add(content);

            content.Children.Add(PageTitle("Editor"));
            content.Children.Add(PageDescription(
                "Keep everyday editing comfortable. Changes apply when you save settings."));

            Border editing = SectionCard();
            editing.Margin = new Thickness(0, 24, 0, 0);
            StackPanel editingContent = SectionContent();
            editing.Child = editingContent;
            editingContent.Children.Add(SectionTitle("Text editing"));
            editingContent.Children.Add(_wordWrap);
            content.Children.Add(editing);

            Border startup = SectionCard();
            startup.Margin = new Thickness(0, 14, 0, 0);
            StackPanel startupContent = SectionContent();
            startup.Child = startupContent;
            startupContent.Children.Add(SectionTitle("Windows"));
            startupContent.Children.Add(_startWithWindows);
            TextBlock startupHelp = BodyText(
                "Runs in the notification area so desktop stickies can be restored after sign-in.");
            startupHelp.TextWrapping = TextWrapping.Wrap;
            startupHelp.Margin = new Thickness(27, 5, 0, 0);
            startupContent.Children.Add(startupHelp);
            content.Children.Add(startup);
            return page;
        }

        private Grid BuildAiPage()
        {
            Grid page = PageGrid();
            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            page.Children.Add(scroll);

            StackPanel content = new StackPanel();
            content.Margin = new Thickness(28, 24, 28, 24);
            scroll.Content = content;

            content.Children.Add(PageTitle("AI"));
            content.Children.Add(PageDescription(
                "Bring your own API key. The Notepad does not include an AI subscription."));

            Border privacy = new Border();
            privacy.Background = Ui.Brush("#172A34");
            privacy.BorderBrush = Ui.Brush("#2F7EA5");
            privacy.BorderThickness = new Thickness(1);
            privacy.CornerRadius = new CornerRadius(7);
            privacy.Padding = new Thickness(14, 12, 14, 12);
            privacy.Margin = new Thickness(0, 20, 0, 16);
            TextBlock privacyText = BodyText(
                "Nothing is sent in the background. When you choose Send, only your instruction and the current selection—or the full note when nothing is selected—go to the provider below.");
            privacyText.Foreground = Ui.Brush("#D8F1FC");
            privacyText.TextWrapping = TextWrapping.Wrap;
            privacy.Child = privacyText;
            content.Children.Add(privacy);

            Border providerCard = SectionCard();
            StackPanel providerContent = SectionContent();
            providerCard.Child = providerContent;
            providerContent.Children.Add(SectionTitle("Provider"));
            providerContent.Children.Add(FieldLabel("Use for AI requests"));
            providerContent.Children.Add(_provider);
            _providerDescription.Margin = new Thickness(0, 9, 0, 0);
            providerContent.Children.Add(_providerDescription);
            _endpoint.Margin = new Thickness(0, 7, 0, 0);
            providerContent.Children.Add(_endpoint);

            providerContent.Children.Add(FieldLabel("Model"));
            providerContent.Children.Add(_model);
            TextBlock modelHelp = BodyText(
                "Choose a suggestion or enter any model ID supported by this provider.");
            modelHelp.Margin = new Thickness(0, 7, 0, 0);
            modelHelp.TextWrapping = TextWrapping.Wrap;
            providerContent.Children.Add(modelHelp);

            providerContent.Children.Add(FieldLabel("API key"));
            providerContent.Children.Add(_apiKey);
            providerContent.Children.Add(_keyStatus);

            Button removeKey = Ui.TextButton("Remove saved key", string.Empty, false);
            removeKey.Margin = new Thickness(0, 12, 0, 0);
            removeKey.HorizontalAlignment = HorizontalAlignment.Left;
            removeKey.Click += delegate { RemoveCurrentKey(); };
            AutomationProperties.SetAutomationId(removeKey, "Settings.AI.RemoveKey");
            providerContent.Children.Add(removeKey);
            content.Children.Add(providerCard);

            TextBlock keyHelp = BodyText(
                "Keys are encrypted with Windows Data Protection for this Windows account. They are not stored in notes, recovery files, logs, or the project folder.");
            keyHelp.TextWrapping = TextWrapping.Wrap;
            keyHelp.Margin = new Thickness(2, 13, 2, 0);
            content.Children.Add(keyHelp);
            return page;
        }

        private UIElement BuildFooter()
        {
            Border footer = new Border();
            footer.BorderBrush = Ui.Divider;
            footer.BorderThickness = new Thickness(0, 1, 0, 0);
            footer.Padding = new Thickness(18, 15, 18, 15);
            Grid.SetRow(footer, 2);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            footer.Child = buttons;

            Button cancel = Ui.TextButton("Cancel", string.Empty, false);
            cancel.Click += delegate { Close(); };
            buttons.Children.Add(cancel);

            Button save = Ui.TextButton("Save settings", string.Empty, true);
            save.Margin = new Thickness(0);
            save.Click += delegate { SaveSettings(); };
            AutomationProperties.SetAutomationId(save, "Settings.Save");
            buttons.Children.Add(save);
            return footer;
        }

        private void InitializeStartupState()
        {
            _startupInitiallyEnabled = false;
            if (_app.StartupRegistration == null)
            {
                _startWithWindows.IsEnabled = false;
                return;
            }

            StartupRegistrationState state = _app.StartupRegistration.GetState();
            _startupInitiallyEnabled =
                state.IsRegistered && state.MatchesExpectedCommand;
            _startWithWindows.IsChecked = _startupInitiallyEnabled;
            if (!state.Succeeded)
            {
                _startWithWindows.ToolTip = state.ErrorMessage;
            }
        }

        private void ShowPage(bool showAi)
        {
            _editorPage.Visibility = showAi
                ? Visibility.Collapsed
                : Visibility.Visible;
            _aiPage.Visibility = showAi
                ? Visibility.Visible
                : Visibility.Collapsed;
            SetTabState(_editorTab, !showAi);
            SetTabState(_aiTab, showAi);

            if (showAi)
            {
                _provider.Focus();
            }
            else
            {
                _wordWrap.Focus();
            }
        }

        private void ProviderSelectionChanged(
            object sender,
            SelectionChangedEventArgs args)
        {
            if (_loadingProvider || _provider.SelectedIndex < 0)
            {
                return;
            }

            CommitProviderFields();
            _editingProvider = ProviderKinds[_provider.SelectedIndex];
            _draft.ActiveProvider = _editingProvider;
            LoadProviderFields(_editingProvider);
        }

        private void LoadProviderFields(AiProviderKind kind)
        {
            _editingProvider = kind;
            AiProviderSettings settings = _draft.FindProvider(kind);
            _model.Items.Clear();
            string[] suggestions = ModelSuggestions(kind);
            for (int index = 0; index < suggestions.Length; index++)
            {
                _model.Items.Add(suggestions[index]);
            }

            _model.Text = settings == null ? string.Empty : settings.Model;
            _apiKey.Password = string.Empty;
            UpdateProviderCopy(kind, settings);
        }

        private void CommitProviderFields()
        {
            AiProviderSettings settings = _draft.FindProvider(_editingProvider);
            if (settings == null || _model == null || _apiKey == null)
            {
                return;
            }

            settings.Model = string.IsNullOrWhiteSpace(_model.Text)
                ? ModelSuggestions(_editingProvider)[0]
                : _model.Text.Trim();
            if (!string.IsNullOrWhiteSpace(_apiKey.Password))
            {
                settings.ApiKey = _apiKey.Password.Trim();
                _apiKey.Password = string.Empty;
            }

            UpdateKeyStatus(settings);
        }

        private void RemoveCurrentKey()
        {
            AiProviderSettings settings = _draft.FindProvider(_editingProvider);
            if (settings == null)
            {
                return;
            }

            settings.ApiKey = string.Empty;
            _apiKey.Password = string.Empty;
            UpdateKeyStatus(settings);
            _apiKey.Focus();
        }

        private void UpdateProviderCopy(
            AiProviderKind kind,
            AiProviderSettings settings)
        {
            if (kind == AiProviderKind.OpenAI)
            {
                _providerDescription.Text =
                    "Uses the OpenAI API. A ChatGPT subscription does not automatically include API usage or credits.";
                _endpoint.Text = "api.openai.com/v1/responses";
            }
            else if (kind == AiProviderKind.Anthropic)
            {
                _providerDescription.Text =
                    "Uses Anthropic's Messages API with your Anthropic Console API key.";
                _endpoint.Text = "api.anthropic.com/v1/messages";
            }
            else
            {
                _providerDescription.Text =
                    "Uses OpenRouter to access supported models through one API key. Provider pricing and routing rules apply.";
                _endpoint.Text = "openrouter.ai/api/v1/chat/completions";
            }

            UpdateKeyStatus(settings);
        }

        private void UpdateKeyStatus(AiProviderSettings settings)
        {
            bool configured =
                settings != null && !string.IsNullOrWhiteSpace(settings.ApiKey);
            _keyStatus.Text = configured
                ? "A key is saved for this Windows user. Leave the field blank to keep it."
                : "No key is saved for this provider.";
            _keyStatus.Foreground = configured
                ? Ui.Brush("#9FE6B4")
                : Ui.Brush("#FFD79A");
        }

        private void SaveSettings()
        {
            CommitProviderFields();

            bool startupEnabled = _startWithWindows.IsChecked == true;
            bool startupChanged =
                _app.StartupRegistration != null &&
                startupEnabled != _startupInitiallyEnabled;

            if (startupChanged)
            {
                try
                {
                    StartupRegistrationResult startupResult =
                        _app.StartupRegistration.SetEnabled(startupEnabled);
                    if (!startupResult.Succeeded)
                    {
                        MessageBox.Show(
                            this,
                            startupResult.ErrorMessage,
                            "Startup setting",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        return;
                    }
                }
                catch (Exception exception)
                {
                    MessageBox.Show(
                        this,
                        "The Windows startup setting could not be changed. " +
                        "No other settings were saved.\n\n" + exception.Message,
                        "Startup setting",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
            }

            try
            {
                _app.SaveAiSettings(_draft);
            }
            catch (Exception exception)
            {
                string rollbackWarning = string.Empty;
                if (startupChanged)
                {
                    try
                    {
                        StartupRegistrationResult rollbackResult =
                            _app.StartupRegistration.SetEnabled(_startupInitiallyEnabled);
                        if (!rollbackResult.Succeeded)
                        {
                            rollbackWarning =
                                "\n\nThe Windows startup setting could not be restored: " +
                                rollbackResult.ErrorMessage;
                        }
                    }
                    catch (Exception rollbackException)
                    {
                        rollbackWarning =
                            "\n\nThe Windows startup setting could not be restored: " +
                            rollbackException.Message;
                    }
                }

                MessageBox.Show(
                    this,
                    "AI settings could not be saved.\n\n" +
                    exception.Message + rollbackWarning,
                    "Settings save failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            _editor.SetWordWrap(_wordWrap.IsChecked == true);
            DialogResult = true;
            Close();
        }

        private static AiSettings CloneSettings(AiSettings source)
        {
            AiSettings clone = AiSettings.CreateDefault();
            if (source == null)
            {
                return clone;
            }

            clone.ActiveProvider = source.ActiveProvider;
            for (int index = 0; index < ProviderKinds.Length; index++)
            {
                AiProviderSettings from = source.FindProvider(ProviderKinds[index]);
                AiProviderSettings to = clone.FindProvider(ProviderKinds[index]);
                if (from != null && to != null)
                {
                    to.Model = from.Model;
                    to.ApiKey = from.ApiKey;
                }
            }

            return clone;
        }

        private static int ProviderIndex(AiProviderKind provider)
        {
            for (int index = 0; index < ProviderKinds.Length; index++)
            {
                if (ProviderKinds[index] == provider)
                {
                    return index;
                }
            }

            return 0;
        }

        private static string[] ModelSuggestions(AiProviderKind provider)
        {
            if (provider == AiProviderKind.OpenAI)
            {
                return new[]
                {
                    "gpt-5.6-terra",
                    "gpt-5.6-sol",
                    "gpt-5.6-luna"
                };
            }

            if (provider == AiProviderKind.Anthropic)
            {
                return new[]
                {
                    "claude-sonnet-5",
                    "claude-opus-5",
                    "claude-haiku-4-5"
                };
            }

            return new[]
            {
                "~anthropic/claude-haiku-latest",
                "~google/gemini-flash-latest",
                "openrouter/auto"
            };
        }

        private static Grid PageGrid()
        {
            Grid page = new Grid();
            page.Background = Ui.Brush("#1B1E1F");
            return page;
        }

        private static Button CreateTabButton(string label, string glyph)
        {
            Button button = Ui.TextButton(label, glyph, false);
            button.Height = 44;
            button.Margin = new Thickness(0, 0, 0, 5);
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            AutomationProperties.SetAutomationId(
                button,
                "Settings.Tab." + label);
            return button;
        }

        private static void SetTabState(Button button, bool selected)
        {
            button.Background = selected
                ? Ui.Brush("#33383C")
                : Brushes.Transparent;
            button.BorderBrush = selected
                ? Ui.Accent
                : Brushes.Transparent;
            button.BorderThickness = selected
                ? new Thickness(3, 0, 0, 0)
                : new Thickness(0);
            AutomationProperties.SetItemStatus(
                button,
                selected ? "Selected" : "Not selected");
        }

        private static ComboBox CreateComboBox(bool editable)
        {
            ComboBox box = new ComboBox();
            box.IsEditable = editable;
            box.Height = 38;
            box.Padding = new Thickness(8, 5, 8, 5);
            box.Background = Ui.Brush("#151718");
            box.Foreground = Ui.Text;
            box.BorderBrush = Ui.Brush("#596267");
            box.BorderThickness = new Thickness(1);
            return box;
        }

        private static CheckBox CreateCheckBox(string label)
        {
            CheckBox box = new CheckBox();
            box.Content = label;
            box.Foreground = Ui.Text;
            box.FontSize = 14;
            box.Margin = new Thickness(0, 10, 0, 0);
            box.VerticalContentAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(box, label);
            return box;
        }

        private static Border SectionCard()
        {
            return new Border
            {
                Background = Ui.Brush("#222629"),
                BorderBrush = Ui.Divider,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8)
            };
        }

        private static StackPanel SectionContent()
        {
            return new StackPanel
            {
                Margin = new Thickness(18, 16, 18, 18)
            };
        }

        private static TextBlock PageTitle(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Text
            };
        }

        private static TextBlock PageDescription(string text)
        {
            TextBlock block = BodyText(text);
            block.FontSize = 13;
            block.Margin = new Thickness(0, 6, 0, 0);
            block.TextWrapping = TextWrapping.Wrap;
            return block;
        }

        private static TextBlock SectionTitle(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Text
            };
        }

        private static TextBlock FieldLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Subtle,
                Margin = new Thickness(0, 17, 0, 6)
            };
        }

        private static TextBlock BodyText(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12,
                Foreground = Ui.Muted
            };
        }
    }
}
