using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama.Editor;

public sealed class SoundLibrary
{
    private readonly string _gameDirectory;

    public SoundLibrary(string gameDirectory)
    {
        _gameDirectory = gameDirectory;
    }

    public IReadOnlyList<NovelSound> GetSounds()
    {
        return Directory.GetFiles(_gameDirectory, "*", SearchOption.AllDirectories)
            .Where(path => SoundFile.Extensions.Contains(Path.GetExtension(path)))
            .Select(path => new NovelSound(path, GetKind(path)))
            .OrderBy(sound => sound.Kind)
            .ThenBy(sound => sound.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public string GetPath(SoundKind kind, string name, string extension)
    {
        return Path.Combine(_gameDirectory, "audio", GetFolder(kind), name + extension);
    }

    public IReadOnlyList<NovelSound> FindNamed(SoundKind kind, string name)
    {
        return GetSounds()
            .Where(sound => sound.Kind == kind && string.Equals(sound.Name, name, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    public void Import(byte[] content, string path)
    {
        IReadOnlyList<NovelSound> replacedSounds = FindNamed(GetKind(path), Path.GetFileNameWithoutExtension(path));
        string temporaryPath = path + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(temporaryPath, content);
        File.Move(temporaryPath, path, overwrite: true);

        foreach (NovelSound sound in replacedSounds.Where(sound => !string.Equals(sound.Path, path, StringComparison.OrdinalIgnoreCase)))
            File.Delete(sound.Path);
    }

    private static string GetFolder(SoundKind kind) => kind switch
    {
        SoundKind.Music => "music",
        SoundKind.Voice => "voice",
        _ => "sfx"
    };

    private SoundKind GetKind(string path)
    {
        return Path.GetRelativePath(_gameDirectory, path).Split('/', '\\') switch
        {
            ["audio", "music", _] => SoundKind.Music,
            ["audio", "sfx", _] => SoundKind.Effect,
            ["audio", "voice", _] => SoundKind.Voice,
            _ => SoundKind.Other
        };
    }
}
