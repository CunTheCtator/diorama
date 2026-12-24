using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;

namespace Diorama.Editor;

public sealed class PluginTexts
{
    private static readonly Regex TextLiteral = new("\"([^\"\\\\\\r\\n]+)\"");

    private readonly Dictionary<(string Path, DateTime ChangedAt), IReadOnlyList<string>> _libraryTexts = new();

    public static IEnumerable<string> FindInCode(string code)
    {
        return TextLiteral.Matches(code).Select(match => match.Groups[1].Value);
    }

    public IReadOnlyList<string> FindInLibrary(string path)
    {
        var key = (path, File.GetLastWriteTimeUtc(path));

        if (!_libraryTexts.TryGetValue(key, out IReadOnlyList<string> texts))
        {
            texts = ReadLibrary(path);
            _libraryTexts[key] = texts;
        }

        return texts;
    }

    private static IReadOnlyList<string> ReadLibrary(string path)
    {
        var texts = new List<string>();

        try
        {
            using var library = new PEReader(new MemoryStream(File.ReadAllBytes(path)));

            if (!library.HasMetadata)
                return texts;

            MetadataReader reader = library.GetMetadataReader();

            if (reader.GetHeapSize(HeapIndex.UserString) <= 1)
                return texts;

            for (UserStringHandle handle = MetadataTokens.UserStringHandle(1); !handle.IsNil; handle = reader.GetNextHandle(handle))
                texts.Add(reader.GetUserString(handle));
        }
        catch (BadImageFormatException)
        {
        }

        return texts;
    }
}
