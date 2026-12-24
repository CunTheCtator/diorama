namespace Diorama.Editor;

public sealed record AliasItem(string Name, string Path, NovelImage Image, NovelSound Sound, bool Exists, string Warning, long ChangedAt);
