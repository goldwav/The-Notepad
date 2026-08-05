// SPDX-License-Identifier: MPL-2.0
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TheNotepad.Core;

namespace TheNotepad.App
{
    internal sealed class AssistantDrawerHost : Grid
    {
        private readonly AiAssistantPanel _panel;

        public AssistantDrawerHost(UIElement editorSurface, AiAssistantPanel panel)
        {
            if (editorSurface == null)
            {
                throw new ArgumentNullException("editorSurface");
            }

            if (panel == null)
            {
                throw new ArgumentNullException("panel");
            }

            _panel = panel;
            ClipToBounds = true;
            Children.Add(editorSurface);
            Children.Add(panel);
            SizeChanged += delegate
            {
                _panel.Width = Math.Min(390, Math.Max(0, ActualWidth));
            };
        }
    }

    internal sealed class AiAssistantPanel : Border, IDisposable
    {

        private readonly TheNotepadApplication _app;
        private readonly TextBox _editor;
        private readonly Func<NoteDocument> _getSelectedNote;
        private readonly Action _openSettings;
        private readonly StackPanel _conversation;
        private readonly ScrollViewer _conversationScroll;
        private readonly TextBlock _providerStatus;
        private readonly TextBlock _contextStatus;
        private readonly TextBlock _status;
        private readonly Border _configurationCard;
        private readonly Border _proposalCard;
        private TextBox _prompt;
        private readonly TextBox _proposal;
        private Button _send;
        private Button _cancel;
        private readonly Button _apply;
        private readonly Button _copy;
        private readonly Button _discard;
        private CancellationTokenSource _requestCancellation;
        private AiQuickAction _quickAction;
        private EditorSnapshot _requestSnapshot;
        private string _replacementText;
        private bool _userCancelled;
        private bool _disposed;

        public AiAssistantPanel(
            TheNotepadApplication app,
            TextBox editor,
            Func<NoteDocument> getSelectedNote,
            Action openSettings)
        {
            if (app == null)
            {
                throw new ArgumentNullException("app");
            }

            if (editor == null)
            {
                throw new ArgumentNullException("editor");
            }

            if (getSelectedNote == null)
            {
                throw new ArgumentNullException("getSelectedNote");
            }

            if (openSettings == null)
            {
                throw new ArgumentNullException("openSettings");
            }

            _app = app;
            _editor = editor;
            _getSelectedNote = getSelectedNote;
            _openSettings = openSettings;
            _quickAction = AiQuickAction.Custom;
            _replacementText = string.Empty;

            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Stretch;
            Width = 390;
            Background = Ui.Brush("#202425");
            BorderBrush = Ui.Brush("#596267");
            BorderThickness = new Thickness(1, 0, 0, 0);
            Visibility = Visibility.Collapsed;
            Panel.SetZIndex(this, 60);
            Effect = new DropShadowEffect
            {
                BlurRadius = 18,
                Direction = 180,
                ShadowDepth = 5,
                Opacity = 0.35,
                Color = Colors.Black
            };
            AutomationProperties.SetName(this, "AI assistant");
            AutomationProperties.SetAutomationId(this, "AiAssistant.Panel");

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Child = root;

            root.Children.Add(BuildHeader());

            StackPanel context = new StackPanel();
            context.Margin = new Thickness(17, 12, 17, 8);
            Grid.SetRow(context, 1);
            root.Children.Add(context);

            _providerStatus = new TextBlock();
            _providerStatus.Foreground = Ui.Subtle;
            _providerStatus.FontSize = 12;
            _providerStatus.TextTrimming = TextTrimming.CharacterEllipsis;
            context.Children.Add(_providerStatus);

            _contextStatus = new TextBlock();
            _contextStatus.Foreground = Ui.Brush("#D8F1FC");
            _contextStatus.FontSize = 12;
            _contextStatus.FontWeight = FontWeights.SemiBold;
            _contextStatus.Margin = new Thickness(0, 5, 0, 0);
            context.Children.Add(_contextStatus);

            _configurationCard = BuildConfigurationCard();
            Grid.SetRow(_configurationCard, 2);
            root.Children.Add(_configurationCard);

            _conversation = new StackPanel();
            _conversation.Margin = new Thickness(14, 6, 14, 10);
            _conversationScroll = new ScrollViewer();
            _conversationScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _conversationScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _conversationScroll.Content = _conversation;
            Grid.SetRow(_conversationScroll, 3);
            root.Children.Add(_conversationScroll);
            AddWelcomeMessage();

            _proposal = new TextBox();
            _proposal.IsReadOnly = true;
            _proposal.AcceptsReturn = true;
            _proposal.TextWrapping = TextWrapping.Wrap;
            _proposal.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _proposal.MaxHeight = 176;
            _proposal.MinHeight = 84;
            _proposal.Padding = new Thickness(10);
            _proposal.Background = Ui.Brush("#151718");
            _proposal.Foreground = Ui.Text;
            _proposal.BorderBrush = Ui.Brush("#596267");
            _proposal.BorderThickness = new Thickness(1);
            _proposal.FontFamily = Ui.EditorFont;
            _proposal.FontSize = 13;
            AutomationProperties.SetName(_proposal, "AI edit preview");
            AutomationProperties.SetAutomationId(_proposal, "AiAssistant.Preview");

            _apply = Ui.TextButton("Replace selection", string.Empty, true);
            _apply.Click += delegate { ApplyProposal(); };
            AutomationProperties.SetAutomationId(_apply, "AiAssistant.Apply");

            _copy = Ui.TextButton("Copy", string.Empty, false);
            _copy.Click += delegate { CopyProposal(); };
            AutomationProperties.SetAutomationId(_copy, "AiAssistant.Copy");

            _discard = Ui.TextButton("Discard", string.Empty, false);
            _discard.Margin = new Thickness(0);
            _discard.Click += delegate { DiscardProposal(); };
            AutomationProperties.SetAutomationId(_discard, "AiAssistant.Discard");

            _proposalCard = BuildProposalCard();
            _proposalCard.Visibility = Visibility.Collapsed;
            Grid.SetRow(_proposalCard, 4);
            root.Children.Add(_proposalCard);

            Border composer = BuildComposer();
            Grid.SetRow(composer, 5);
            root.Children.Add(composer);

            _status = new TextBlock();
            _status.Text = "Nothing is sent until you choose Send.";
            _status.Foreground = Ui.Muted;
            _status.FontSize = 11;
            _status.TextWrapping = TextWrapping.Wrap;
            _status.Margin = new Thickness(17, 0, 17, 12);
            Grid.SetRow(_status, 6);
            AutomationProperties.SetName(_status, "AI assistant status");
            AutomationProperties.SetAutomationId(_status, "AiAssistant.Status");
            AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
            root.Children.Add(_status);

            _editor.SelectionChanged += EditorContextChanged;
            _editor.TextChanged += EditorContextChanged;
            PreviewKeyDown += PanelPreviewKeyDown;
        }

        public bool IsOpen
        {
            get { return Visibility == Visibility.Visible; }
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                ClosePanel();
            }
            else
            {
                OpenPanel();
            }
        }

        public void OpenPanel()
        {
            if (_disposed)
            {
                return;
            }

            Visibility = Visibility.Visible;
            RefreshConfiguration();
            UpdateContextStatus();
            _prompt.Focus();
        }

        public void ClosePanel()
        {
            CancelRequest();
            Visibility = Visibility.Collapsed;
            _editor.Focus();
        }

        public void CancelRequest()
        {
            _userCancelled = true;
            if (_requestCancellation != null)
            {
                _requestCancellation.Cancel();
            }
        }

        public void RefreshConfiguration()
        {
            AiProviderSettings provider = GetActiveProvider();
            bool configured = provider != null &&
                !string.IsNullOrWhiteSpace(provider.Model) &&
                !string.IsNullOrWhiteSpace(provider.ApiKey);

            _providerStatus.Text = configured
                ? ProviderName(provider.Provider) + "  •  " + provider.Model
                : "AI provider not configured";
            _configurationCard.Visibility = configured
                ? Visibility.Collapsed
                : Visibility.Visible;
            _send.IsEnabled = configured && CanSendCurrentContext();
            UpdateContextStatus();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CancelRequest();
            if (_requestCancellation != null)
            {
                _requestCancellation.Dispose();
                _requestCancellation = null;
            }

            _editor.SelectionChanged -= EditorContextChanged;
            _editor.TextChanged -= EditorContextChanged;
            PreviewKeyDown -= PanelPreviewKeyDown;
        }

        private UIElement BuildHeader()
        {
            Border header = new Border();
            header.Background = Ui.Brush("#1A1D1E");
            header.BorderBrush = Ui.Divider;
            header.BorderThickness = new Thickness(0, 0, 0, 1);

            Grid layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Child = layout;

            StackPanel title = new StackPanel();
            title.Orientation = Orientation.Horizontal;
            title.VerticalAlignment = VerticalAlignment.Center;
            title.Margin = new Thickness(17, 0, 0, 0);
            title.Children.Add(new DecorativeTextBlock
            {
                Text = "\uEAB7",
                FontFamily = Ui.IconFont,
                FontSize = 17,
                Foreground = Ui.Brush("#7DD5FF"),
                VerticalAlignment = VerticalAlignment.Center
            });
            title.Children.Add(new TextBlock
            {
                Text = "AI assistant",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Text,
                Margin = new Thickness(9, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            layout.Children.Add(title);

            Button close = Ui.IconButton("\uE8BB", "Close AI assistant", 44);
            close.Height = 55;
            close.Click += delegate { ClosePanel(); };
            AutomationProperties.SetAutomationId(close, "AiAssistant.Close");
            Grid.SetColumn(close, 1);
            layout.Children.Add(close);
            return header;
        }

        private Border BuildConfigurationCard()
        {
            Border card = new Border();
            card.Background = Ui.Brush("#302713");
            card.BorderBrush = Ui.Brush("#8A6B1E");
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(7);
            card.Padding = new Thickness(12);
            card.Margin = new Thickness(14, 0, 14, 8);

            StackPanel content = new StackPanel();
            card.Child = content;
            content.Children.Add(new TextBlock
            {
                Text = "Connect a provider to begin",
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Text,
                FontSize = 13
            });
            TextBlock help = new TextBlock();
            help.Text = "Add an OpenAI, Anthropic, or OpenRouter API key in Settings. Normal editing stays offline.";
            help.Foreground = Ui.Muted;
            help.FontSize = 12;
            help.TextWrapping = TextWrapping.Wrap;
            help.Margin = new Thickness(0, 5, 0, 9);
            content.Children.Add(help);

            Button settings = Ui.TextButton("Open AI settings", string.Empty, false);
            settings.HorizontalAlignment = HorizontalAlignment.Left;
            settings.Margin = new Thickness(0);
            settings.Click += delegate
            {
                _openSettings();
                RefreshConfiguration();
            };
            AutomationProperties.SetAutomationId(settings, "AiAssistant.OpenSettings");
            content.Children.Add(settings);
            return card;
        }

        private Border BuildProposalCard()
        {
            Border card = new Border();
            card.Background = Ui.Brush("#222A2D");
            card.BorderBrush = Ui.Brush("#2F7EA5");
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(8);
            card.Padding = new Thickness(12);
            card.Margin = new Thickness(14, 4, 14, 10);

            StackPanel content = new StackPanel();
            card.Child = content;
            content.Children.Add(new TextBlock
            {
                Text = "Proposed edit",
                Foreground = Ui.Text,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 8)
            });
            content.Children.Add(_proposal);

            WrapPanel actions = new WrapPanel();
            actions.Margin = new Thickness(0, 10, 0, 0);
            actions.Children.Add(_apply);
            actions.Children.Add(_copy);
            actions.Children.Add(_discard);
            content.Children.Add(actions);
            return card;
        }

        private Border BuildComposer()
        {
            Border composer = new Border();
            composer.BorderBrush = Ui.Divider;
            composer.BorderThickness = new Thickness(0, 1, 0, 0);
            composer.Padding = new Thickness(14, 12, 14, 9);

            StackPanel content = new StackPanel();
            composer.Child = content;

            WrapPanel presets = new WrapPanel();
            presets.Margin = new Thickness(0, 0, 0, 8);
            presets.Children.Add(QuickButton(
                "Prioritize",
                AiQuickAction.PrioritizeTasks,
                "Prioritize these tasks. Put the most important and time-sensitive work first while preserving checkboxes and useful details."));
            presets.Children.Add(QuickButton(
                "Rewrite",
                AiQuickAction.RewriteClearly,
                "Rewrite this so it is clear, concise, and professional while preserving the original meaning."));
            presets.Children.Add(QuickButton(
                "Improve code",
                AiQuickAction.ImproveCode,
                "Improve this code for correctness and readability. Preserve its language and intended behavior."));
            presets.Children.Add(QuickButton(
                "Check",
                AiQuickAction.CheckQuality,
                "Review this for clarity, correctness, omissions, and inconsistencies. Explain anything that should be fixed."));
            content.Children.Add(presets);

            _prompt = new TextBox();
            _prompt.AcceptsReturn = true;
            _prompt.TextWrapping = TextWrapping.Wrap;
            _prompt.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _prompt.MinHeight = 76;
            _prompt.MaxHeight = 120;
            _prompt.Padding = new Thickness(10);
            _prompt.Background = Ui.Brush("#151718");
            _prompt.Foreground = Ui.Text;
            _prompt.CaretBrush = Brushes.White;
            _prompt.BorderBrush = Ui.Brush("#596267");
            _prompt.BorderThickness = new Thickness(1);
            _prompt.FontFamily = Ui.InterfaceFont;
            _prompt.FontSize = 13;
            _prompt.Text = string.Empty;
            _prompt.PreviewKeyDown += PromptPreviewKeyDown;
            _prompt.TextChanged += delegate
            {
                if (string.IsNullOrWhiteSpace(_prompt.Text))
                {
                    _quickAction = AiQuickAction.Custom;
                }

                UpdateContextStatus();
            };
            AutomationProperties.SetName(_prompt, "AI instruction");
            AutomationProperties.SetAutomationId(_prompt, "AiAssistant.Instruction");
            AutomationProperties.SetHelpText(_prompt, "Describe what you want. Press Control Enter to send.");
            content.Children.Add(_prompt);

            Grid actions = new Grid();
            actions.Margin = new Thickness(0, 9, 0, 0);
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.Children.Add(actions);

            TextBlock hint = new TextBlock();
            hint.Text = "Ctrl+Enter to send";
            hint.Foreground = Ui.Muted;
            hint.FontSize = 11;
            hint.VerticalAlignment = VerticalAlignment.Center;
            actions.Children.Add(hint);

            _cancel = Ui.TextButton("Cancel", string.Empty, false);
            _cancel.Visibility = Visibility.Collapsed;
            _cancel.Click += delegate { CancelRequest(); };
            AutomationProperties.SetAutomationId(_cancel, "AiAssistant.Cancel");
            Grid.SetColumn(_cancel, 1);
            actions.Children.Add(_cancel);

            _send = Ui.TextButton("Send", string.Empty, true);
            _send.Margin = new Thickness(0);
            _send.Click += SendClicked;
            AutomationProperties.SetAutomationId(_send, "AiAssistant.Send");
            Grid.SetColumn(_send, 2);
            actions.Children.Add(_send);
            return composer;
        }

        private Button QuickButton(
            string label,
            AiQuickAction action,
            string instruction)
        {
            Button button = Ui.TextButton(label, string.Empty, false);
            button.Height = 30;
            button.Padding = new Thickness(9, 0, 9, 0);
            button.Margin = new Thickness(0, 0, 6, 6);
            button.FontSize = 11;
            button.Click += delegate
            {
                _quickAction = action;
                _prompt.Text = instruction;
                _prompt.CaretIndex = _prompt.Text.Length;
                _prompt.Focus();
                UpdateContextStatus();
            };
            AutomationProperties.SetAutomationId(
                button,
                "AiAssistant.Quick." + label.Replace(" ", string.Empty));
            return button;
        }

        private async void SendClicked(object sender, RoutedEventArgs args)
        {
            await SendAsync();
        }

        private async Task SendAsync()
        {
            if (_requestCancellation != null || _disposed)
            {
                return;
            }

            AiProviderSettings provider = GetActiveProvider();
            if (provider == null || string.IsNullOrWhiteSpace(provider.ApiKey))
            {
                ShowStatus("Add an API key in AI settings before sending.", true);
                _configurationCard.Visibility = Visibility.Visible;
                return;
            }

            string instruction = (_prompt.Text ?? string.Empty).Trim();
            if (instruction.Length == 0)
            {
                ShowStatus("Describe what you want the assistant to do.", true);
                _prompt.Focus();
                return;
            }

            EditorSnapshot snapshot = CaptureSnapshot();
            if (snapshot == null)
            {
                ShowStatus("Open a note before using the assistant.", true);
                return;
            }

            int maximumContextCharacters = AiPromptBuilder.GetMaximumContextCharacters(_quickAction);
            if (snapshot.ContextText.Length > maximumContextCharacters)
            {
                ShowStatus(
                    "Select a smaller passage. AI requests are limited to " +
                    maximumContextCharacters + " characters.",
                    true);
                return;
            }

            _requestSnapshot = snapshot;
            _replacementText = string.Empty;
            _proposalCard.Visibility = Visibility.Collapsed;
            AddConversationBubble("You", instruction, true);
            SetBusy(true);
            _userCancelled = false;
            _requestCancellation = new CancellationTokenSource();
            _requestCancellation.CancelAfter(TimeSpan.FromSeconds(60));

            try
            {
                AiAssistantRequest request = new AiAssistantRequest();
                request.Provider = provider.Provider;
                request.Model = provider.Model;
                request.ApiKey = provider.ApiKey;
                request.Action = _quickAction;
                request.Instruction = instruction;
                request.Context = new AiEditorContext
                {
                    Title = string.Empty,
                    Text = snapshot.ContextText,
                    IsSelection = snapshot.IsSelection
                };
                request.MaxOutputTokens =
                    AiPromptBuilder.GetRecommendedMaxOutputTokens(_quickAction);

                AiAssistantResult result = await _app.AiAssistantService.RunAsync(
                    request,
                    _requestCancellation.Token);

                if (_disposed)
                {
                    return;
                }

                NoteDocument currentNote = _getSelectedNote();
                if (currentNote == null || currentNote.Id != snapshot.NoteId)
                {
                    _requestSnapshot = null;
                    ShowStatus("The response finished after you switched notes, so it was not shown or applied.", true);
                    return;
                }

                string answer = string.IsNullOrWhiteSpace(result.Answer)
                    ? "The provider returned no explanation."
                    : result.Answer.Trim();
                AddConversationBubble("Assistant", answer, false);

                if (result.HasReplacement &&
                    !string.IsNullOrWhiteSpace(result.ReplacementText))
                {
                    _replacementText = result.ReplacementText;
                    _proposal.Text = _replacementText;
                    _apply.Content = snapshot.IsSelection
                        ? CreateButtonLabel("Replace selection")
                        : CreateButtonLabel("Replace note");
                    _proposalCard.Visibility = Visibility.Visible;
                    UpdateApplyAvailability();
                }

                ShowStatus(
                    result.WasTruncated
                        ? "The provider stopped before finishing. Review the partial result carefully."
                        : result.HasReplacement
                            ? "Review the proposal. Your note has not changed."
                            : "Response ready. Your note has not changed.",
                    result.WasTruncated);
            }
            catch (OperationCanceledException)
            {
                if (_disposed)
                {
                    return;
                }

                ShowStatus(
                    _userCancelled
                        ? "Request cancelled. Nothing was changed."
                        : "The provider did not respond within 60 seconds. Nothing was changed.",
                    !_userCancelled);
            }
            catch (Exception exception)
            {
                if (_disposed)
                {
                    return;
                }

                ShowStatus(
                    string.IsNullOrWhiteSpace(exception.Message)
                        ? "The AI request failed. Nothing was changed."
                        : exception.Message + " Nothing was changed.",
                    true);
            }
            finally
            {
                CancellationTokenSource completed = _requestCancellation;
                _requestCancellation = null;
                if (completed != null)
                {
                    completed.Dispose();
                }

                if (!_disposed)
                {
                    SetBusy(false);
                    _quickAction = AiQuickAction.Custom;
                }
            }
        }

        private void ApplyProposal()
        {
            if (!CanApplyProposal())
            {
                ShowStatus(
                    "The note changed after this proposal was created. Send the request again before replacing text.",
                    true);
                UpdateApplyAvailability();
                return;
            }

            _editor.Focus();
            _editor.Select(_requestSnapshot.SelectionStart, _requestSnapshot.SelectionLength);
            _editor.SelectedText = _replacementText;
            _editor.CaretIndex =
                _requestSnapshot.SelectionStart + _replacementText.Length;
            _editor.SelectionLength = 0;
            AddConversationBubble(
                "The Notepad",
                _requestSnapshot.IsSelection
                    ? "Applied the proposal to the selected text."
                    : "Applied the proposal to the note.",
                false);
            DiscardProposal();
            ShowStatus("Applied. Use Ctrl+Z to undo.", false);
        }

        private void CopyProposal()
        {
            if (string.IsNullOrEmpty(_replacementText))
            {
                return;
            }

            try
            {
                Clipboard.SetText(_replacementText);
                ShowStatus("Proposal copied. Your note has not changed.", false);
            }
            catch
            {
                ShowStatus("Windows could not copy the proposal to the clipboard.", true);
            }
        }

        private void DiscardProposal()
        {
            bool restoreFocus = _proposalCard.IsKeyboardFocusWithin;
            _replacementText = string.Empty;
            _requestSnapshot = null;
            _proposal.Text = string.Empty;
            _proposalCard.Visibility = Visibility.Collapsed;
            if (restoreFocus && !_disposed)
            {
                _prompt.Focus();
            }
        }

        private void SetBusy(bool busy)
        {
            _send.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
            _cancel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            _prompt.IsEnabled = !busy;
            _configurationCard.IsEnabled = !busy;
            if (busy)
            {
                ShowStatus("Working… Nothing will be changed automatically.", false);
                _cancel.Focus();
            }
            else
            {
                RefreshConfiguration();
                if (_proposalCard.Visibility == Visibility.Visible && _apply.IsEnabled)
                {
                    _apply.Focus();
                }
                else
                {
                    _prompt.Focus();
                }
            }
        }

        private void AddWelcomeMessage()
        {
            AddConversationBubble(
                "Assistant",
                "Ask for a clearer rewrite, task priorities, code improvements, or a quality check. Select text first to limit the context.",
                false);
        }

        private void AddConversationBubble(
            string author,
            string message,
            bool user)
        {
            Border bubble = new Border();
            bubble.Background = user
                ? Ui.Brush("#17394A")
                : Ui.Brush("#2A2F31");
            bubble.BorderBrush = user
                ? Ui.Brush("#2F7EA5")
                : Ui.Divider;
            bubble.BorderThickness = new Thickness(1);
            bubble.CornerRadius = new CornerRadius(7);
            bubble.Padding = new Thickness(11, 9, 11, 9);
            bubble.Margin = new Thickness(user ? 30 : 0, 0, user ? 0 : 22, 8);

            StackPanel content = new StackPanel();
            bubble.Child = content;
            content.Children.Add(new TextBlock
            {
                Text = author,
                Foreground = user ? Ui.Brush("#9CE1FF") : Ui.Subtle,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            });
            TextBlock body = new TextBlock();
            body.Text = message ?? string.Empty;
            body.Foreground = Ui.Text;
            body.FontSize = 13;
            body.TextWrapping = TextWrapping.Wrap;
            body.Margin = new Thickness(0, 4, 0, 0);
            content.Children.Add(body);
            _conversation.Children.Add(bubble);
            _conversationScroll.ScrollToEnd();
        }

        private EditorSnapshot CaptureSnapshot()
        {
            NoteDocument note = _getSelectedNote();
            if (note == null || _editor.IsReadOnly)
            {
                return null;
            }

            string documentText = _editor.Text ?? string.Empty;
            int start = Math.Max(0, Math.Min(_editor.SelectionStart, documentText.Length));
            int length = Math.Max(0, Math.Min(
                _editor.SelectionLength,
                documentText.Length - start));
            bool selection = length > 0;
            return new EditorSnapshot
            {
                NoteId = note.Id,
                SourceDocumentText = documentText,
                ContextText = selection
                    ? documentText.Substring(start, length)
                    : documentText,
                IsSelection = selection,
                SelectionStart = selection ? start : 0,
                SelectionLength = selection ? length : documentText.Length
            };
        }

        private bool CanApplyProposal()
        {
            if (_requestSnapshot == null ||
                string.IsNullOrEmpty(_replacementText))
            {
                return false;
            }

            NoteDocument note = _getSelectedNote();
            string current = _editor.Text ?? string.Empty;
            return AiEditProposalSafety.CanApply(
                _requestSnapshot.NoteId,
                _requestSnapshot.SourceDocumentText,
                _requestSnapshot.ContextText,
                _requestSnapshot.SelectionStart,
                _requestSnapshot.SelectionLength,
                note == null ? null : note.Id,
                current);
        }

        private void UpdateApplyAvailability()
        {
            if (_apply == null)
            {
                return;
            }

            bool canApply = CanApplyProposal();
            _apply.IsEnabled = canApply;
            AutomationProperties.SetHelpText(
                _apply,
                canApply
                    ? "Replace the captured text with this proposal."
                    : "The captured text changed. Send the request again.");

            if (_proposalCard.Visibility == Visibility.Visible && !canApply)
            {
                ShowStatus(
                    "The note changed after this proposal was created. Send the request again before replacing text.",
                    true);
            }
        }

        private bool CanSendCurrentContext()
        {
            EditorSnapshot snapshot = CaptureSnapshot();
            int maximumContextCharacters = AiPromptBuilder.GetMaximumContextCharacters(_quickAction);
            return snapshot != null &&
                snapshot.ContextText.Length <= maximumContextCharacters;
        }

        private void UpdateContextStatus()
        {
            EditorSnapshot snapshot = CaptureSnapshot();
            if (snapshot == null)
            {
                _contextStatus.Text = "No note selected";
                if (_send != null)
                {
                    _send.IsEnabled = false;
                }

                return;
            }

            AiProviderSettings provider = GetActiveProvider();
            int maximumContextCharacters = AiPromptBuilder.GetMaximumContextCharacters(_quickAction);
            if (_send != null)
            {
                _send.IsEnabled = provider != null &&
                    !string.IsNullOrWhiteSpace(provider.Model) &&
                    !string.IsNullOrWhiteSpace(provider.ApiKey) &&
                    snapshot.ContextText.Length <= maximumContextCharacters;
            }

            _contextStatus.Text = (snapshot.IsSelection ? "Selection" : "Full note") +
                "  •  " + snapshot.ContextText.Length + " characters";
            if (snapshot.ContextText.Length > maximumContextCharacters)
            {
                _contextStatus.Text += "  •  select a smaller passage";
                _contextStatus.Foreground = Ui.Brush("#FFD79A");
            }
            else
            {
                _contextStatus.Foreground = Ui.Brush("#D8F1FC");
            }

            UpdateApplyAvailability();
        }

        private AiProviderSettings GetActiveProvider()
        {
            AiSettings settings = _app.AiSettings;
            return settings == null
                ? null
                : settings.FindProvider(settings.ActiveProvider);
        }

        private void EditorContextChanged(object sender, EventArgs args)
        {
            if (IsOpen)
            {
                UpdateContextStatus();
            }
        }

        private void PromptPreviewKeyDown(object sender, KeyEventArgs args)
        {
            if (args.Key == Key.Enter &&
                (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                args.Handled = true;
                SendClicked(sender, new RoutedEventArgs());
            }
        }

        private void PanelPreviewKeyDown(object sender, KeyEventArgs args)
        {
            if (args.Key == Key.Escape)
            {
                ClosePanel();
                args.Handled = true;
            }
        }

        private void ShowStatus(string message, bool error)
        {
            _status.Text = message;
            _status.Foreground = error
                ? Ui.Brush("#FFB4AB")
                : Ui.Muted;


            AutomationPeer peer = FrameworkElementAutomationPeer.FromElement(_status);
            if (peer == null)
            {
                peer = new FrameworkElementAutomationPeer(_status);
            }
            peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        private static string ProviderName(AiProviderKind provider)
        {
            if (provider == AiProviderKind.OpenAI)
            {
                return "OpenAI API";
            }

            if (provider == AiProviderKind.Anthropic)
            {
                return "Anthropic";
            }

            return "OpenRouter";
        }

        private static object CreateButtonLabel(string label)
        {
            return new TextBlock
            {
                Text = label,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private sealed class EditorSnapshot
        {
            public string NoteId { get; set; }
            public string SourceDocumentText { get; set; }
            public string ContextText { get; set; }
            public bool IsSelection { get; set; }
            public int SelectionStart { get; set; }
            public int SelectionLength { get; set; }
        }
    }
}
