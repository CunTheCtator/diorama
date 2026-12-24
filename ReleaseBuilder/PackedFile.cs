namespace Diorama.ReleaseBuilder;

public sealed record PackedFile(string Path, byte[] Content, bool IsProgram = false);
