using System.IO;

namespace Diorama.ReleaseBuilder;

public static class NoticesFile
{
    private const string ResourceName = "THIRD-PARTY-NOTICES.txt";
    private const string FileName = "Third-party notices.txt";

    public static string Write(string directory)
    {
        string path = Path.Combine(directory, FileName);
        File.WriteAllBytes(path, EmbeddedFile.Read(ResourceName));
        return path;
    }
}
