using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Diorama;

public sealed class SaveStore
{
    private const string Extension = ".json";
    private const string ForbiddenCharacters = "<>:\"/\\|?*";

    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new ScriptValueConverter(), new JsonStringEnumConverter() }
    };

    private readonly string _slotDirectory;
    private readonly string _globalsPath;
    private readonly string _seenLinesPath;
    private readonly string _settingsPath;
    private readonly string _galleryPath;
    private readonly string _pluginGlobalsPath;

    public SaveStore(string directory)
    {
        _slotDirectory = Path.Combine(directory, "saves");
        _globalsPath = Path.Combine(directory, "globals" + Extension);
        _seenLinesPath = Path.Combine(directory, "seen" + Extension);
        _settingsPath = Path.Combine(directory, "settings" + Extension);
        _galleryPath = Path.Combine(directory, "gallery" + Extension);
        _pluginGlobalsPath = Path.Combine(directory, "plugins" + Extension);
    }

    public static SaveStore ForGame(string title)
    {
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return new SaveStore(Path.Combine(documents, GetSafeFileName(title)));
    }

    public static string GetSafeFileName(string title)
    {
        string name = string.Concat(title.Where(character =>
            !char.IsControl(character) && !ForbiddenCharacters.Contains(character))).Trim(' ', '.');

        return name.Length > 0 ? name : "Diorama";
    }

    public IReadOnlyList<SaveSlot> GetSlots() => Try("The saves can't be read", () =>
        GetSlotNames()
            .Select(name => new SaveSlot(name, TryRead<SaveSummary>(name)))
            .OrderByDescending(slot => slot.IsQuicksave)
            .ThenByDescending(slot => slot.SavedAt)
            .ToArray());

    public SaveData Read(string name)
    {
        return TryRead<SaveData>(name) ?? throw new SaveException("This save can't be read.");
    }

    public bool Exists(string name) => File.Exists(GetPath(name));

    public string GetThumbnailPath(string name) => Path.Combine(_slotDirectory, name + ".png");

    public string GetNewName() => Try("The saves can't be read", () =>
        (GetSlotNames().Select(ToNumber).DefaultIfEmpty(0).Max() + 1).ToString(CultureInfo.InvariantCulture));

    public string GetNewAutosaveName()
    {
        IReadOnlyList<SaveSlot> slots = GetSlots();

        return SaveSlot.Autosaves.MinBy(name =>
            slots.FirstOrDefault(slot => slot.Name == name)?.SavedAt ?? DateTime.MinValue);
    }

    public void Write(string name, SaveData data, byte[] thumbnail) => Try("The game can't be saved", () =>
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(data, Options);
        WriteBytes(GetThumbnailPath(name), thumbnail);
        WriteBytes(GetPath(name), json);
        return true;
    });

    public void Delete(string name) => Try("The save can't be deleted", () =>
    {
        File.Delete(GetPath(name));
        File.Delete(GetThumbnailPath(name));
        return true;
    });

    public IReadOnlyDictionary<string, object> ReadGlobals()
    {
        return ReadFile<Dictionary<string, object>>(_globalsPath) ?? new Dictionary<string, object>();
    }

    public void WriteGlobals(IReadOnlyDictionary<string, object> values) => WriteFile(_globalsPath, values);

    public JsonObject ReadPluginGlobals() => ReadFile<JsonObject>(_pluginGlobalsPath) ?? new JsonObject();

    public void WritePluginGlobals(JsonObject values) => WriteFile(_pluginGlobalsPath, values);

    public SeenLines ReadSeenLines(Script script)
    {
        return ReadFile<Dictionary<string, object[]>>(_seenLinesPath) is { } savedLines
            ? new SeenLines(savedLines, script)
            : new SeenLines();
    }

    public void WriteSeenLines(SeenLines lines) => WriteFile(_seenLinesPath, lines.Keys);

    public GalleryProgress ReadGallery() => ReadFile<GalleryProgress>(_galleryPath) ?? new GalleryProgress();

    public void WriteGallery(GalleryProgress progress) => WriteFile(_galleryPath, progress);

    public PlayerSettings ReadSettings() => ReadFile<PlayerSettings>(_settingsPath);

    public void WriteSettings(PlayerSettings settings) => WriteFile(_settingsPath, settings);

    private static T ReadFile<T>(string path)
        where T : class
    {
        if (!File.Exists(path))
            return null;

        return Try($"'{path}' can't be read", () =>
            JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), Options)
                ?? throw new JsonException("the file is empty"));
    }

    private static void WriteFile<T>(string path, T content) => Try($"'{Path.GetFileName(path)}' can't be saved", () =>
    {
        WriteBytes(path, JsonSerializer.SerializeToUtf8Bytes(content, Options));
        return true;
    });

    private IEnumerable<string> GetSlotNames()
    {
        if (!Directory.Exists(_slotDirectory))
            return Enumerable.Empty<string>();

        return Directory.GetFiles(_slotDirectory, "*" + Extension)
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => name == SaveSlot.Quicksave || SaveSlot.Autosaves.Contains(name) || ToNumber(name) > 0);
    }

    private static int ToNumber(string name)
    {
        return int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : 0;
    }

    private T TryRead<T>(string name)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllBytes(GetPath(name)), Options);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private string GetPath(string name) => Path.Combine(_slotDirectory, name + Extension);

    private static void WriteBytes(string path, byte[] content)
    {
        string temporaryPath = path + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(temporaryPath, content);
        File.Move(temporaryPath, path, overwrite: true);
    }

    private static T Try<T>(string problem, Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new SaveException($"{problem}: {exception.Message}");
        }
    }
}
