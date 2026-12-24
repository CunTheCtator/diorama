using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;

namespace Diorama.Editor;

public static class FileReader
{
    private static readonly Regex NameSeparator = new(@"[^\p{L}\p{Nd}_]+");

    public static async Task<IReadOnlyList<(string FileName, byte[] Content)>> ReadAll(IEnumerable<IStorageItem> items)
    {
        var contents = new List<(string, byte[])>();

        foreach (IStorageFile file in items.OfType<IStorageFile>())
        {
            await using Stream stream = await file.OpenReadAsync();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            contents.Add((file.Name, memory.ToArray()));
        }

        return contents;
    }

    public static string SuggestName(string filePath)
    {
        string[] words = NameSeparator.Split(Path.GetFileNameWithoutExtension(filePath))
            .Where(word => word.Length > 0)
            .ToArray();

        return string.Concat(words.Select((word, index) =>
            (index == 0 ? char.ToLowerInvariant(word[0]) : char.ToUpperInvariant(word[0])) + word[1..]));
    }
}
