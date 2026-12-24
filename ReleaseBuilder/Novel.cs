using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public sealed record Novel(string Directory, GameConfig Config)
{
    public string GameDirectory => Path.Combine(Directory, "game");
    public string FileName => SaveStore.GetSafeFileName(Config.Title);

    public static Novel Load(string path)
    {
        string directory = Path.GetFullPath(path);
        string gameDirectory = Path.Combine(directory, "game");

        if (!File.Exists(Path.Combine(gameDirectory, "config.cdio")))
            throw new ReleaseException($"'{path}' needs to be a novel's folder, with a 'game' folder and a 'config.cdio' in it.");

        return new Novel(directory, GameConfig.From(SettingsFile.Load(new FolderGameFiles(gameDirectory), "config.cdio")));
    }

    public IconPicture LoadIcon()
    {
        (FolderGameFiles files, AliasTable aliases) = OpenFiles();
        return Config.GetIconPath(aliases) is string path ? new IconPicture(Picture.Load(files, path)) : null;
    }

    public InstallPicture CreateInstallPicture()
    {
        (FolderGameFiles files, AliasTable aliases) = OpenFiles();
        InterfaceLook look = InterfaceLook.Load(files);
        string path = Config.TitleScreen.Background is string background
            ? BackgroundImages.Find(files, aliases, background)
            : look.Menus.Image is string image ? InterfaceLook.GetImagePath(aliases, image) : null;

        return new InstallPicture(look, path is null ? null : Picture.Load(files, path));
    }

    public PluginBuild CompilePlugins()
    {
        return PluginCompiler.Compile(
            FindPluginFiles(".cs").Select(path => new PluginSource(Path.GetFileName(path), File.ReadAllText(path))).ToArray(),
            FindPluginFiles(".dll")
        );
    }

    private (FolderGameFiles Files, AliasTable Aliases) OpenFiles()
    {
        var files = new FolderGameFiles(GameDirectory);
        var aliases = new AliasTable();
        aliases.LoadGlobal(files);
        return (files, aliases);
    }

    private IReadOnlyList<string> FindPluginFiles(string extension)
    {
        string directory = Path.Combine(GameDirectory, "plugins");

        return System.IO.Directory.Exists(directory)
            ? System.IO.Directory.GetFiles(directory, "*" + extension).Order(StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();
    }
}
