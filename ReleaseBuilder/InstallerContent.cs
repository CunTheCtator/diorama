namespace Diorama.ReleaseBuilder;

public sealed record InstallerContent(string Title, string FileName, string Version, string ExePath, byte[] Icon)
{
    public string SetupFileName => SaveStore.GetSafeFileName($"{Title} {Version}") + " Setup.exe";
}
