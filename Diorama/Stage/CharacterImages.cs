using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class CharacterImages
{
    public const string Body = "body";
    public const string Outfits = "outfits";
    public const string Faces = "faces";
    public const string Items = "items";
    public const string DefaultExpression = "default";
    public const string NoItem = "nothing";

    private readonly INovelContent _novel;

    public CharacterImages(INovelContent novel)
    {
        _novel = novel;
    }

    public string FindPath(CharacterProfile profile, string expression, string outfit, string item)
    {
        return GetPath(profile, expression, outfit ?? (HasImages(profile, Outfits) ? profile.Outfit : null), item);
    }

    public void CheckExpression(CharacterProfile profile, string expression, string outfit = null, string item = null)
    {
        _novel.CheckImage(GetPath(profile, expression, outfit, item));
    }

    public void CheckLayers(CharacterProfile profile, string outfit, string item)
    {
        string facePath = GetImages(profile, Faces).Order().First();
        _novel.CheckImage(JoinLayers(profile, outfit, facePath, item));
    }

    public void CheckDefaultOutfit(CharacterProfile profile)
    {
        if (HasLayers(profile) && HasImages(profile, Outfits))
            _novel.CheckImage(GetOutfitPath(profile, profile.Outfit));
    }

    public void CheckOutfit(CharacterProfile profile, string outfit)
    {
        CheckLayer(profile, "change outfits", $"has no outfit '{outfit}'", GetOutfitPath(profile, outfit));
    }

    public void CheckItem(CharacterProfile profile, string item)
    {
        CheckLayer(profile, "hold items", $"has no item '{item}'", GetItemPath(profile, item));
    }

    private void CheckLayer(CharacterProfile profile, string action, string problem, string path)
    {
        if (!HasLayers(profile))
            throw new CommandException($"'{profile.Id}' can't {action} without face images in '{GetDirectory(profile)}/{Faces}'.");

        if (!_novel.Files.Exists(path))
            throw new CommandException($"'{profile.Id}' {problem}: the image '{path}' doesn't exist.");
    }

    private string GetPath(CharacterProfile profile, string expression, string outfit, string item)
    {
        string wholePath = $"{GetDirectory(profile)}/{expression}.png";
        string path = _novel.Aliases.Resolve(expression, wholePath);
        string facePath = $"{GetDirectory(profile)}/{Faces}/{expression}.png";

        if (path != wholePath || !_novel.Files.Exists(facePath) && (_novel.Files.Exists(wholePath) || !HasLayers(profile)))
            return path;

        return JoinLayers(profile, outfit, facePath, item);
    }

    private string JoinLayers(CharacterProfile profile, string outfit, string facePath, string item)
    {
        string bodyPath = $"{GetDirectory(profile)}/{Body}.png";
        string[] layers =
        {
            _novel.Files.Exists(bodyPath) ? bodyPath : null,
            outfit is null ? null : GetOutfitPath(profile, outfit),
            facePath,
            item is null ? null : GetItemPath(profile, item)
        };

        return TextureLibrary.JoinLayers(layers.Where(layer => layer is not null));
    }

    private bool HasLayers(CharacterProfile profile) => HasImages(profile, Faces);

    private bool HasImages(CharacterProfile profile, string directory) => GetImages(profile, directory).Any();

    private IEnumerable<string> GetImages(CharacterProfile profile, string directory)
    {
        return _novel.Files.GetFiles($"{GetDirectory(profile)}/{directory}", ".png");
    }

    private static string GetDirectory(CharacterProfile profile) => $"images/characters/{profile.Id}";

    private static string GetOutfitPath(CharacterProfile profile, string outfit) => $"{GetDirectory(profile)}/{Outfits}/{outfit}.png";

    private static string GetItemPath(CharacterProfile profile, string item) => $"{GetDirectory(profile)}/{Items}/{item}.png";
}
