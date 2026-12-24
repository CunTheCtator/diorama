using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Diorama.Editor;

public sealed class EditorSettings
{
    public static string FilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Diorama Editor", "settings.json");

    public string LastNovel { get; set; }
    public HashSet<string> TrustedNovels { get; set; } = new();
    public bool HasLivePreview { get; set; } = true;

    public static EditorSettings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<EditorSettings>(File.ReadAllBytes(FilePath)) ?? new EditorSettings();
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return new EditorSettings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllBytes(FilePath, JsonSerializer.SerializeToUtf8Bytes(this));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
