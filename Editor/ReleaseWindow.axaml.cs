using System.Linq;
using Avalonia.Controls;
using Diorama.ReleaseBuilder;

namespace Diorama.Editor;

public sealed partial class ReleaseWindow : Window
{
    private readonly (CheckBox Box, ReleasePlatform Platform)[] _platforms;

    public ReleaseWindow()
    {
        InitializeComponent();

        _platforms = new[]
        {
            (WindowsBox, ReleasePlatform.Windows),
            (MacBox, ReleasePlatform.Mac),
            (LinuxBox, ReleasePlatform.Linux)
        };

        InstallerBox.IsVisible = Installer.IsAvailable;
        CancelButton.Click += (_, _) => Close();
        BuildButton.Click += (_, _) => Close(GetChoice());

        foreach ((CheckBox box, _) in _platforms)
            box.IsCheckedChanged += (_, _) => UpdateForm();
    }

    private void UpdateForm()
    {
        InstallerBox.IsEnabled = WindowsBox.IsChecked == true;
        BuildButton.IsEnabled = _platforms.Any(platform => platform.Box.IsChecked == true);
    }

    private ReleaseChoice GetChoice() => new(
        _platforms.Where(platform => platform.Box.IsChecked == true).Select(platform => platform.Platform).ToArray(),
        InstallerBox.IsChecked == true && WindowsBox.IsChecked == true
    );
}
