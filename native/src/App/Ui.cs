// SPDX-License-Identifier: MPL-2.0
using System;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace TheNotepad.App
{
    internal static class Ui
    {
        public static readonly FontFamily InterfaceFont = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily EditorFont = new FontFamily("Cascadia Mono, Cascadia Code, Consolas");
        public static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public static readonly FontFamily Font = InterfaceFont;
        public static Brush Text { get { return Brush("#F1F4F5"); } }
        public static Brush Muted { get { return Brush("#ADB5B9"); } }
        public static Brush Subtle { get { return Brush("#B4BCC0"); } }
        public static Brush Accent { get { return Brush("#39B9F6"); } }
        public static Brush AccentDim { get { return Brush("#6339B9F6"); } }
        public static Brush Panel { get { return Brush("#222629"); } }
        public static Brush Divider { get { return Brush("#3A4145"); } }

        public static Brush Brush(string value)
        {
            if (SystemParameters.HighContrast)
            {
                string color = value == null ? string.Empty : value.ToUpperInvariant();

                if (color == "#00FFFFFF")
                {
                    return Brushes.Transparent;
                }

                if (IsOneOf(color,
                    "#39B9F6", "#6339B9F6", "#2F7EA5", "#6BD3FF", "#7DD5FF", "#3A4246"))
                {
                    return SystemColors.HighlightBrush;
                }

                if (color == "#07121A")
                {
                    return SystemColors.HighlightTextBrush;
                }

                if (IsOneOf(color,
                    "#F1F4F5", "#EEF2F4", "#E7EBED", "#F5F7F8", "#F2F3F4",
                    "#F4F6F7", "#FFFFFF", "#D4D8DA", "#ADB3B6", "#A9B0B4",
                    "#7B8489", "#ADB5B9", "#B4BCC0", "#8F989D", "#9FE6B4",
                    "#FFB4AB"))
                {
                    return SystemColors.WindowTextBrush;
                }

                if (IsOneOf(color,
                    "#3A4145", "#3A3E40", "#45FFFFFF", "#52575A", "#26FFFFFF",
                    "#596267", "#23898B", "#78628C", "#8A6B1E"))
                {
                    return SystemColors.WindowTextBrush;
                }

                if (color == "#12FFFFFF" || color == "#33383C")
                {
                    return SystemColors.ControlBrush;
                }

                return SystemColors.WindowBrush;
            }

            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
            brush.Freeze();
            return brush;
        }

        public static Button TextButton(string label, string glyph, bool primary)
        {
            StackPanel content = new StackPanel();
            content.Orientation = Orientation.Horizontal;

            if (!string.IsNullOrWhiteSpace(glyph))
            {
                TextBlock icon = new DecorativeTextBlock();
                icon.Text = glyph;
                icon.FontFamily = IconFont;
                icon.FontSize = 17;
                icon.VerticalAlignment = VerticalAlignment.Center;
                icon.Margin = new Thickness(0, 0, 9, 0);
                content.Children.Add(icon);
            }

            TextBlock text = new TextBlock();
            text.Text = label;
            text.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add(text);

            Button button = BaseButton(primary ? "#39B9F6" : "#00FFFFFF", primary ? "#07121A" : "#F1F4F5");
            button.Content = content;
            button.Height = 40;
            button.Padding = new Thickness(15, 0, 15, 0);
            button.Margin = new Thickness(0, 0, 10, 0);
            button.BorderBrush = primary ? Brush("#6BD3FF") : Brushes.Transparent;
            button.BorderThickness = primary ? new Thickness(1) : new Thickness(0);
            ConfigureAccessibility(
                button,
                label,
                "TextButton." + ToAutomationId(label),
                primary ? label + ". Primary action." : label);
            return button;
        }

        public static Button IconButton(string glyph, string toolTip, double width)
        {
            Button button = BaseButton("#00FFFFFF", "#EEF2F4");
            button.Width = width;
            button.Height = 38;
            button.Padding = new Thickness(0);
            button.ToolTip = toolTip;
            button.Content = new DecorativeTextBlock
            {
                Text = glyph,
                FontFamily = IconFont,
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            ConfigureAccessibility(
                button,
                toolTip,
                "IconButton." + ToAutomationId(toolTip),
                toolTip);
            return button;
        }

        public static Button IconButton(string glyph, string toolTip)
        {
            return IconButton(glyph, toolTip, 38);
        }

        public static Button NavigationButton(string label, string glyph)
        {
            StackPanel content = new StackPanel();
            content.Orientation = Orientation.Horizontal;
            content.VerticalAlignment = VerticalAlignment.Center;

            TextBlock icon = new DecorativeTextBlock();
            icon.Text = glyph;
            icon.FontFamily = IconFont;
            icon.FontSize = 20;
            icon.Width = 31;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.Tag = "icon";

            TextBlock text = new TextBlock();
            text.Text = label;
            text.FontSize = 14;
            text.VerticalAlignment = VerticalAlignment.Center;
            text.Tag = "label";

            content.Children.Add(icon);
            content.Children.Add(text);

            Button button = BaseButton("#00FFFFFF", "#E7EBED");
            button.Content = content;
            button.Height = 50;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Padding = new Thickness(16, 0, 8, 0);
            button.Margin = new Thickness(7, 2, 7, 2);
            button.Tag = label.ToLowerInvariant();
            button.ToolTip = label;
            ConfigureAccessibility(
                button,
                label,
                "Navigation." + ToAutomationId(label),
                "Open the " + label + " view.");
            return button;
        }

        public static Border Card(string tone, bool selected)
        {
            Border border = new Border();
            border.CornerRadius = new CornerRadius(7);
            border.BorderThickness = new Thickness(selected ? 2 : 1);
            border.BorderBrush = selected ? Brush("#39B9F6") : Brush("#26FFFFFF");
            border.Background = selected ? Brush("#33383C") : ToneBrush(tone);
            border.Margin = new Thickness(10, 6, 10, 6);
            border.Padding = new Thickness(14, 12, 8, 12);
            border.MinHeight = 100;
            return border;
        }

        public static Brush ToneBrush(string tone)
        {
            if (SystemParameters.HighContrast)
            {
                return SystemColors.WindowBrush;
            }

            if (tone == "purple")
            {
                return Brush("#5C4B6D");
            }

            if (tone == "teal")
            {
                return Brush("#106D6E");
            }

            if (tone == "slate")
            {
                return Brush("#384044");
            }

            return Brush("#674D0B");
        }

        public static Brush ToneHeaderBrush(string tone)
        {
            if (SystemParameters.HighContrast)
            {
                return SystemColors.ControlBrush;
            }

            if (tone == "purple")
            {
                return Brush("#493B59");
            }

            if (tone == "teal")
            {
                return Brush("#0D5D5E");
            }

            if (tone == "slate")
            {
                return Brush("#2E3538");
            }

            return Brush("#594006");
        }

        public static Brush StickyBackground(string tone)
        {
            if (SystemParameters.HighContrast)
            {
                return SystemColors.WindowBrush;
            }

            if (tone == "purple")
            {
                return Brush("#42374D");
            }

            if (tone == "teal")
            {
                return Brush("#124B4C");
            }

            if (tone == "slate")
            {
                return Brush("#30373A");
            }

            return Brush("#4A3A12");
        }

        public static Brush StickyBorder(string tone)
        {
            if (SystemParameters.HighContrast)
            {
                return SystemColors.WindowTextBrush;
            }

            if (tone == "purple")
            {
                return Brush("#78628C");
            }

            if (tone == "teal")
            {
                return Brush("#23898B");
            }

            if (tone == "slate")
            {
                return Brush("#596267");
            }

            return Brush("#8A6B1E");
        }

        public static DropShadowEffect DropShadow()
        {
            return new DropShadowEffect
            {
                BlurRadius = 28,
                ShadowDepth = 7,
                Opacity = SystemParameters.HighContrast ? 0 : 0.42,
                Color = Colors.Black
            };
        }

        public static Style DarkMenuItemStyle()
        {
            Style style = new Style(typeof(MenuItem));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Text));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, InterfaceFont));
            style.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 8, 18, 8)));

            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetBinding(Border.BackgroundProperty, new Binding("Background")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetBinding(Border.PaddingProperty, new Binding("Padding")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetBinding(ContentPresenter.ContentProperty, new Binding("Header")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            presenter.SetBinding(TextElement.ForegroundProperty, new Binding("Foreground")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);

            ControlTemplate template = new ControlTemplate(typeof(MenuItem));
            template.VisualTree = border;
            style.Setters.Add(new Setter(Control.TemplateProperty, template));

            Trigger hover = new Trigger();
            hover.Property = MenuItem.IsHighlightedProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#3A4246")));
            hover.Setters.Add(new Setter(Control.ForegroundProperty, SystemParameters.HighContrast ? SystemColors.HighlightTextBrush : Text));
            style.Triggers.Add(hover);

            Trigger disabled = new Trigger();
            disabled.Property = UIElement.IsEnabledProperty;
            disabled.Value = false;
            disabled.Setters.Add(new Setter(Control.ForegroundProperty, SystemColors.GrayTextBrush));
            disabled.Setters.Add(new Setter(Control.OpacityProperty, SystemParameters.HighContrast ? 1.0 : 0.62));
            style.Triggers.Add(disabled);
            return style;
        }

        public static ControlTemplate DarkContextMenuTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetBinding(Border.BackgroundProperty, new Binding("Background")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetBinding(Border.BorderThicknessProperty, new Binding("BorderThickness")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetBinding(Border.PaddingProperty, new Binding("Padding")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            border.SetValue(Border.EffectProperty, DropShadow());

            FrameworkElementFactory items = new FrameworkElementFactory(typeof(StackPanel));
            items.SetValue(System.Windows.Controls.Panel.IsItemsHostProperty, true);
            border.AppendChild(items);

            ControlTemplate template = new ControlTemplate(typeof(ContextMenu));
            template.VisualTree = border;
            return template;
        }

        private static Button BaseButton(string background, string foreground)
        {
            Button button = new Button();
            button.FontFamily = InterfaceFont;
            button.FontSize = 14;
            button.Foreground = Brush(foreground);
            button.Background = Brush(background);
            button.BorderThickness = new Thickness(0);
            button.Cursor = System.Windows.Input.Cursors.Arrow;
            button.FocusVisualStyle = CreateFocusVisualStyle();
            button.Template = CreateButtonTemplate();

            Style style = new Style(typeof(Button));
            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Control.OpacityProperty, 0.88));
            style.Triggers.Add(hover);

            Trigger focus = new Trigger();
            focus.Property = UIElement.IsKeyboardFocusWithinProperty;
            focus.Value = true;
            focus.Setters.Add(new Setter(Control.BorderBrushProperty, Brush("#7DD5FF")));
            focus.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(2)));
            style.Triggers.Add(focus);
            button.Style = style;
            return button;
        }

        private static ControlTemplate CreateButtonTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetBinding(Border.BackgroundProperty, new Binding("Background")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetBinding(Border.BorderThicknessProperty, new Binding("BorderThickness")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetBinding(Border.PaddingProperty, new Binding("Padding")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = border;
            return template;
        }

        private static Style CreateFocusVisualStyle()
        {
            Style style = new Style();
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BorderBrushProperty, Brush("#7DD5FF"));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(2));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            border.SetValue(FrameworkElement.MarginProperty, new Thickness(-3));
            border.SetValue(UIElement.IsHitTestVisibleProperty, false);
            border.SetValue(UIElement.SnapsToDevicePixelsProperty, true);

            ControlTemplate template = new ControlTemplate();
            template.VisualTree = border;
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static void ConfigureAccessibility(
            Button button,
            string name,
            string automationId,
            string helpText)
        {
            AutomationProperties.SetName(button, name ?? string.Empty);
            AutomationProperties.SetAutomationId(button, automationId ?? string.Empty);
            AutomationProperties.SetHelpText(button, helpText ?? string.Empty);
        }

        private static string ToAutomationId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "Action";
            }

            StringBuilder builder = new StringBuilder();
            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if (char.IsLetterOrDigit(character))
                {
                    builder.Append(character);
                }
            }

            return builder.Length == 0 ? "Action" : builder.ToString();
        }

        private static bool IsOneOf(string value, params string[] candidates)
        {
            for (int index = 0; index < candidates.Length; index++)
            {
                if (string.Equals(value, candidates[index], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }

    // Decorative icon glyphs are represented by their parent control's accessible name.
    internal sealed class DecorativeTextBlock : TextBlock
    {
        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return null;
        }
    }
}
