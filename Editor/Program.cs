using System;
using Avalonia;
using Diorama.ReleaseBuilder;

namespace Diorama.Editor;

using TextFormatter = Avalonia.Media.TextFormatting.TextFormatter;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        LinuxEncryption.Prepare();

        if (!PreparedNovel.TryPlay())
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .With<TextFormatter>(new WrapIndentFormatter(TextFormatter.Current));
    }
}
