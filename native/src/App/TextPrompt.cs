// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TheNotepad.App
{
    internal static class TextPrompt
    {
        public static bool Show(
            Window owner,
            string title,
            string label,
            string initialValue,
            out string value)
        {
            Window dialog = new Window();
            dialog.Title = title;
            dialog.Owner = owner;
            dialog.Width = 390;
            dialog.Height = 178;
            dialog.MinWidth = 340;
            dialog.ResizeMode = ResizeMode.NoResize;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dialog.Background = Ui.Brush("#202324");
            dialog.Foreground = Ui.Brush("#F4F6F7");
            dialog.FontFamily = Ui.InterfaceFont;
            dialog.ShowInTaskbar = false;

            Grid root = new Grid();
            root.Margin = new Thickness(18);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            dialog.Content = root;

            TextBlock prompt = new TextBlock();
            prompt.Text = label;
            prompt.Margin = new Thickness(0, 0, 0, 8);
            root.Children.Add(prompt);

            TextBox input = new TextBox();
            input.Text = initialValue ?? string.Empty;
            input.Height = 32;
            input.Padding = new Thickness(7, 4, 7, 4);
            input.Background = Ui.Brush("#151718");
            input.Foreground = Ui.Brush("#F4F6F7");
            input.CaretBrush = Brushes.White;
            input.BorderBrush = Ui.Brush("#596166");
            input.BorderThickness = new Thickness(1);
            Grid.SetRow(input, 1);
            root.Children.Add(input);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.HorizontalAlignment = HorizontalAlignment.Right;
            actions.VerticalAlignment = VerticalAlignment.Bottom;
            actions.Margin = new Thickness(0, 15, 0, 0);
            Grid.SetRow(actions, 2);
            root.Children.Add(actions);

            Button cancel = Ui.TextButton("Cancel", string.Empty, false);
            cancel.Margin = new Thickness(0, 0, 8, 0);
            cancel.Width = 86;
            cancel.Click += delegate { dialog.DialogResult = false; };

            Button accept = Ui.TextButton("Go", string.Empty, true);
            accept.Margin = new Thickness(0);
            accept.Width = 86;
            accept.IsDefault = true;
            accept.Click += delegate { dialog.DialogResult = true; };

            actions.Children.Add(cancel);
            actions.Children.Add(accept);

            dialog.Loaded += delegate
            {
                input.SelectAll();
                input.Focus();
            };
            dialog.PreviewKeyDown += delegate (object sender, KeyEventArgs args)
            {
                if (args.Key == Key.Escape)
                {
                    dialog.DialogResult = false;
                    args.Handled = true;
                }
            };

            bool result = dialog.ShowDialog() == true;
            value = input.Text;
            return result;
        }
    }
}
