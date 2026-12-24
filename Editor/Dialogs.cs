using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public static class Dialogs
{
    private static readonly Regex Name = new(@"^[\p{L}\p{Nd}_]+$");

    public static bool IsName(string text) => text is not null && Name.IsMatch(text);

    public static Task Tell(Window owner, string text) => Ask(owner, text, "OK");

    public static async Task<bool> Confirm(Window owner, string text, string confirmText)
    {
        return await Ask(owner, text, "Cancel", confirmText) == confirmText;
    }

    public static Task<string> Ask(Window owner, string text, params string[] answers)
    {
        Window window = CreateWindow(text);
        AddButtons(window, answers.Select(answer => (answer, (Func<string>)(() => answer))).ToArray());
        return window.ShowDialog<string>(owner);
    }

    public static Task<string> AskForName(Window owner, string text, string confirmText = "Create", string name = "", Func<string, string> findProblem = null)
    {
        Window window = CreateWindow(text);
        var input = new TextBox { Text = name };
        var hint = new TextBlock { Text = "Only letters, digits and _", Opacity = 0.6, TextWrapping = TextWrapping.Wrap };
        var panel = (StackPanel)window.Content;
        panel.Children.Add(input);
        panel.Children.Add(hint);
        AddButtons(window, ("Cancel", () => null), (confirmText, () => input.Text));

        Button create = ((StackPanel)panel.Children[^1]).Children.OfType<Button>().Last();
        create.IsEnabled = IsName(name);
        input.TextChanged += (_, _) =>
        {
            string problem = IsName(input.Text) ? findProblem?.Invoke(input.Text) : null;
            hint.Text = problem ?? "Only letters, digits and _";
            create.IsEnabled = IsName(input.Text) && problem is null;
        };
        window.Opened += (_, _) =>
        {
            input.Focus();
            input.SelectAll();
        };

        return window.ShowDialog<string>(owner);
    }

    private static Window CreateWindow(string text) => new()
    {
        Title = "Diorama Editor",
        Width = 460,
        SizeToContent = SizeToContent.Height,
        CanResize = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
        Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 16,
            Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } }
        }
    };

    private static void AddButtons(Window window, params (string Text, Func<string> GetResult)[] items)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10
        };

        foreach ((string text, Func<string> getResult) in items)
        {
            var button = new Button
            {
                Content = text,
                IsDefault = text == items[^1].Text,
                IsCancel = text == items[0].Text && items.Length > 1
            };
            button.Classes.Set("accent", button.IsDefault);
            button.Click += (_, _) => window.Close(getResult());
            row.Children.Add(button);
        }

        ((StackPanel)window.Content).Children.Add(row);
    }
}
