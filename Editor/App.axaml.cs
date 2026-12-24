using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Diorama.Editor;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;

            if ((desktop.Args?.FirstOrDefault() ?? NovelFolder.FindNearby() ?? EditorSettings.Load().LastNovel) is string path)
                window.OpenNovel(path);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
