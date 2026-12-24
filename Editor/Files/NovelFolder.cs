using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diorama.ReleaseBuilder;

namespace Diorama.Editor;

public sealed class NovelFolder
{
    public const string ConfigFileName = "config.cdio";
    public const string CharactersFileName = "characters.cdio";
    public const string AliasesFileName = "assets.cdio";

    private const string NewScriptTemplate = "@label {0} {{\n    \n    @end\n}}\n";
    private const string NewConfigTemplate = "title \"{0}\"\nstart start\nversion 1.0.0\n";
    private const string NewAliasesTemplate = "// map \"images/cgs/map.png\"\n";
    private const string NewGalleryTemplate = "images {\n}\n\nhidden {\n}\n\nendings {\n}\n";
    private const string NewLookTemplate = """
        dialogueBox {
            color #262840
            bottomColor #0e0e1c
            opacity 0.82
            bottomOpacity 0.94
            border #ffffff
            borderOpacity 0.35
            borderWidth 2
            corner 30
            textColor #f5f3ee
            shadow true
            left 140
            right 140
            bottom 44
            lines 4
            horizontalPadding 64
            verticalPadding 46
        }

        namePlate {
            borderWidth 2
            corner 30
            position left
            overlap 0.4
        }

        buttons {
            color #262840
            bottomColor #0e0e1c
            opacity 0.86
            bottomOpacity 0.94
            border #ffffff
            borderOpacity 0.35
            borderWidth 2
            corner 26
            textColor #f5f3ee
        }

        hoveredButtons {
            color #5c629e
            bottomColor #3a3e70
            opacity 0.95
            bottomOpacity 0.97
            border #ffffff
            borderOpacity 0.9
            textColor #f5f3ee
        }

        menus {
            color #262840
            bottomColor #0e0e1c
            textColor #f5f3ee
            accentColor #ffd666
            shadeColor #000000
            titleButtons center
        }

        novelPage {
            color #000000
            opacity 0.68
            textColor #f5f3ee
            shadow true
            left 240
            right 240
            top 100
            bottom 120
        }

        """;

    private static readonly string[] SettingsFileNames = { ConfigFileName, CharactersFileName, AliasesFileName, InterfaceLook.FileName, GalleryConfig.FileName };
    private static readonly string[] AssetDirectories = { "images", "audio" };

    private readonly List<NovelFile> _files = new();
    private readonly List<NovelFile> _drafts = new();
    private readonly PluginTexts _pluginTexts = new();

    private string _assetState;

    public PluginCode Plugins { get; private set; } = PluginCode.Unread;
    public PluginCatalog PluginCatalog { get; set; } = PluginCatalog.Empty;
    public string ProjectDirectory { get; }
    public string GameDirectory { get; }
    public string PluginDirectory => Path.Combine(GameDirectory, "plugins");
    public bool HasPlugins => _files.Exists(file => file.IsPlugin) || PluginLibraries.Count > 0;
    public IReadOnlyList<string> PluginLibraries => FindPluginFiles("*.dll");
    public IReadOnlyList<PluginSource> PluginSources => _files
        .Where(file => file.IsPlugin)
        .Select(file => new PluginSource(file.Name, file.Text))
        .ToArray();
    public IReadOnlyList<NovelFile> Files => _files
        .Concat(_drafts.Where(draft => draft.IsModified || !draft.IsDraft))
        .OrderBy(GetOrder)
        .ThenBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
        .ToArray();
    public NovelFile CharactersFile => _files.Find(file => file.Name == CharactersFileName);
    public IReadOnlyDictionary<string, string> CharacterNames => ParseSettings(CharactersFileName)?.Blocks
        .ToDictionary(block => block.Key, block => block.Value.GetText("name", block.Key)) ?? new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> Aliases => ParseSettings(AliasesFileName)?.Root.Entries
        .ToDictionary(entry => entry.Key, entry => entry.Value.Value) ?? new Dictionary<string, string>();
    public string StartLabel => ParseSettings(ConfigFileName)?.Root.GetText("start", "") ?? "";
    public string Title => ParseSettings(ConfigFileName)?.Root.GetText("title", null) ?? Path.GetFileName(ProjectDirectory);

    private NovelFolder(string projectDirectory)
    {
        ProjectDirectory = projectDirectory;
        GameDirectory = Path.Combine(projectDirectory, "game");
        FindNewFiles();
        FindNewAssets();
    }

    public static NovelFolder Open(string path)
    {
        string directory = Path.GetFullPath(path);

        if (IsGameDirectory(directory))
            directory = Path.GetDirectoryName(directory);

        return IsGameDirectory(Path.Combine(directory, "game"))
            ? new NovelFolder(directory)
            : throw new GameFileException($"'{path}' isn't a novel. A novel's folder has a 'game' folder with a 'config.cdio' in it.");
    }

    public static NovelFolder Create(string path)
    {
        string gameDirectory = Path.Combine(path, "game");

        if (Directory.Exists(gameDirectory))
            throw new GameFileException($"'{path}' already has a 'game' folder.");

        Directory.CreateDirectory(gameDirectory);
        File.WriteAllText(Path.Combine(gameDirectory, "config.cdio"), string.Format(NewConfigTemplate, Path.GetFileName(path).Replace("\"", "")));
        File.WriteAllText(Path.Combine(gameDirectory, "characters.cdio"), "");
        File.WriteAllText(Path.Combine(gameDirectory, "start.dio"), string.Format(NewScriptTemplate, "start"));

        return new NovelFolder(path);
    }

    public static string FindNearby()
    {
        string current = Directory.GetCurrentDirectory();
        string[] novels = Directory.GetDirectories(current)
            .Prepend(current)
            .Where(directory => IsGameDirectory(Path.Combine(directory, "game")))
            .ToArray();

        return novels.Length == 1 ? novels[0] : null;
    }

    public bool FindNewFiles()
    {
        _files.AddRange(_drafts.Where(draft => !draft.IsDraft));
        _drafts.RemoveAll(draft => !draft.IsDraft);

        string[] paths = Directory.GetFiles(GameDirectory, "*.dio")
            .Concat(SettingsFileNames.Select(name => Path.Combine(GameDirectory, name)).Where(File.Exists))
            .Concat(FindPluginFiles("*.cs"))
            .Concat(FindPluginContent())
            .ToArray();
        int removedCount = _files.RemoveAll(file => !paths.Contains(file.Path) && !file.IsModified);
        string[] newPaths = paths
            .Where(path => !_files.Exists(file => file.Path == path) && !_drafts.Exists(draft => draft.Path == path && draft.IsModified))
            .ToArray();

        _drafts.RemoveAll(draft => newPaths.Contains(draft.Path));
        _files.AddRange(newPaths.Select(path => new NovelFile(path, GetPluginFolder(path))));

        return removedCount > 0 || newPaths.Length > 0;
    }

    public bool FindNewAssets()
    {
        string state = string.Join('|', AssetDirectories
            .Select(name => Path.Combine(GameDirectory, name))
            .Where(Directory.Exists)
            .SelectMany(directory => Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
            .Order(StringComparer.Ordinal));
        bool isNew = state != _assetState;
        _assetState = state;
        return isNew;
    }

    public GameFiles GetCurrentFiles() => new EditedGameFiles(new FolderGameFiles(GameDirectory))
    {
        Texts = Files.Where(file => !file.IsPlugin).ToDictionary(file => file.Name, file => file.Text)
    };

    public NovelFile CreateScript(string name)
    {
        return CreateFile(Path.Combine(GameDirectory, name + ".dio"), string.Format(NewScriptTemplate, name));
    }

    public NovelFile OpenLook() => OpenSettings(InterfaceLook.FileName);

    public NovelFile OpenGallery() => OpenSettings(GalleryConfig.FileName);

    public NovelFile OpenSettings(string name)
    {
        if (_files.Concat(_drafts).FirstOrDefault(file => file.Name == name) is NovelFile existing)
            return existing;

        string path = Path.Combine(name.Split('/').Prepend(GameDirectory).ToArray());
        var draft = NovelFile.CreateDraft(path, GetPluginFolder(path), name switch
        {
            InterfaceLook.FileName => NewLookTemplate,
            GalleryConfig.FileName => NewGalleryTemplate,
            AliasesFileName => NewAliasesTemplate,
            _ => ""
        });
        _drafts.Add(draft);
        return draft;
    }

    public NovelFile FindCurrent(NovelFile file)
    {
        return _files.Contains(file) || _drafts.Contains(file) ? file : _files.Find(other => other.Path == file.Path);
    }

    public NovelFile CreatePlugin(string name, PluginKind kind)
    {
        Directory.CreateDirectory(PluginDirectory);
        return CreateFile(Path.Combine(PluginDirectory, PluginTemplate.GetClassName(name) + ".cs"), PluginTemplate.Create(name, kind));
    }

    public void Rename(NovelFile file, string name)
    {
        string path = Path.Combine(Path.GetDirectoryName(file.Path), name + Path.GetExtension(file.Path));

        if (path == file.Path)
            return;

        if (File.Exists(path) && !string.Equals(path, file.Path, StringComparison.OrdinalIgnoreCase))
            throw new GameFileException($"'{Path.GetFileName(path)}' already exists.");

        file.Rename(path);
        FindNewFiles();
    }

    public void Delete(NovelFile file)
    {
        File.Delete(file.Path);
        _files.Remove(file);
        _drafts.Remove(file);
    }

    private NovelFile CreateFile(string path, string text)
    {
        if (File.Exists(path))
            throw new GameFileException($"'{Path.GetFileName(path)}' already exists.");

        File.WriteAllText(path, text);
        FindNewFiles();
        return _files.Find(file => file.Path == path);
    }

    public IReadOnlySet<string> FindTextsInPlugins()
    {
        return FindOutsideCode()
            .Select(File.ReadAllText)
            .Concat(PluginSources.Where(source => IsFree(source.FileName)).Select(source => source.Text))
            .SelectMany(PluginTexts.FindInCode)
            .Concat(PluginLibraries.Where(IsFree).SelectMany(_pluginTexts.FindInLibrary))
            .ToHashSet();
    }

    public void Use(PluginCode plugins) => Plugins = plugins.Or(Plugins);

    public PluginCatalog ReadPlugins(CommandRegistry commands, INovelContent content)
    {
        return PluginCatalog.Read(Plugins.Plugins, Plugins.Screens, commands, content, hasAllPlugins: Plugins.IsRead && !FindOutsideCode().Any());
    }

    public IReadOnlyList<string> FindPluginsWith(Func<string, bool> isWanted)
    {
        return PluginSources
            .Where(source => PluginTexts.FindInCode(source.Text).Any(isWanted))
            .Select(source => source.FileName)
            .Concat(PluginLibraries.Where(path => _pluginTexts.FindInLibrary(path).Any(isWanted)).Select(Path.GetFileName))
            .ToArray();
    }

    private IReadOnlyList<string> FindPluginFiles(string pattern)
    {
        return Directory.Exists(PluginDirectory)
            ? Directory.GetFiles(PluginDirectory, pattern).Order(StringComparer.OrdinalIgnoreCase).ToArray()
            : Array.Empty<string>();
    }

    private IReadOnlyList<string> FindPluginContent()
    {
        return Directory.Exists(PluginDirectory)
            ? Directory.GetDirectories(PluginDirectory).SelectMany(directory => Directory.GetFiles(directory, "*.cdio")).ToArray()
            : Array.Empty<string>();
    }

    private string GetPluginFolder(string path)
    {
        string folder = Path.GetRelativePath(GameDirectory, Path.GetDirectoryName(path)).Replace('\\', '/');
        return folder.StartsWith("plugins/") ? folder + "/" : "";
    }

    private IEnumerable<string> FindOutsideCode()
    {
        return Directory.GetFiles(ProjectDirectory, "*.cs", new EnumerationOptions { RecurseSubdirectories = true })
            .Where(path => !IsBuildOutput(path) && !_files.Exists(file => file.Path == path));
    }

    private bool IsFree(string pluginFile) => !Plugins.IsRead || Plugins.FreeFiles.Contains(pluginFile);

    private bool IsBuildOutput(string path)
    {
        string firstDirectory = Path.GetRelativePath(ProjectDirectory, path).Split('/', '\\')[0];
        return firstDirectory is "bin" or "obj" or "release" or PluginProject.SupportDirectory;
    }

    private static bool IsGameDirectory(string path) => File.Exists(Path.Combine(path, "config.cdio"));

    private SettingsFile ParseSettings(string name)
    {
        try
        {
            string text = Files.FirstOrDefault(file => file.Name == name)?.Text ?? "";
            return SettingsFile.Parse(text.ReplaceLineEndings("\n").Split('\n'), name);
        }
        catch (GameFileException)
        {
            return null;
        }
    }

    private static int GetOrder(NovelFile file)
    {
        if (file.IsScript)
            return -1;

        return file.IsPlugin || file.IsPluginContent ? SettingsFileNames.Length : Array.IndexOf(SettingsFileNames, file.Name);
    }
}
