using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public sealed class InstallerDatabase
{
    private const string NameCharacters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz._";
    private const char TableMark = '\u4840';
    private const int PairStart = 0x3800;
    private const int SingleStart = 0x4800;
    private const uint Utf8 = 65001;

    private static readonly Guid Kind = new("000C1084-0000-0000-C000-000000000046");

    private readonly List<string> _texts = new();
    private readonly List<int> _useCounts = new();
    private readonly Dictionary<string, int> _numbers = new();

    public static void Write(
        string path, IReadOnlyList<DatabaseTable> tables, byte[] summary, IEnumerable<PackedFile> files)
    {
        var database = new InstallerDatabase();
        var streams = files.Select(file => file with { Path = EncodeName(file.Path) }).ToList();
        streams.Add(new PackedFile("\u0005SummaryInformation", summary));
        streams.AddRange(tables.Where(table => table.Rows.Count > 0).Select(database.CreateStream));
        streams.AddRange(CreateTableLists(tables).Select(database.CreateStream));
        streams.AddRange(database.CreateTextStreams());

        CompoundFile.Write(path, Kind, streams);
    }

    private static IEnumerable<DatabaseTable> CreateTableLists(IReadOnlyList<DatabaseTable> tables)
    {
        var names = new DatabaseTable("_Tables", "Name s64 key");
        var columns = new DatabaseTable("_Columns", "Table s64 key", "Number i2 key", "Name s64", "Type i2");

        foreach (DatabaseTable table in tables)
        {
            names.Add(table.Name);

            for (int index = 0; index < table.Columns.Count; index++)
                columns.Add(table.Name, index + 1, table.Columns[index].Name, table.Columns[index].Type);
        }

        return new[] { names, columns };
    }

    private PackedFile CreateStream(DatabaseTable table)
    {
        IEnumerable<uint[]> rows = table.Rows
            .Select(row => row.Select((value, index) => Encode(value, table.Columns[index])).ToArray())
            .ToArray();

        for (int index = table.Columns.Count - 1; index >= 0; index--)
        {
            int column = index;

            if (table.Columns[column].IsKey)
                rows = rows.OrderBy(row => row[column]);
        }

        uint[][] ordered = rows.ToArray();
        var writer = new LittleEndianWriter();

        for (int index = 0; index < table.Columns.Count; index++)
        {
            foreach (uint[] row in ordered)
            {
                if (table.Columns[index].IsWide)
                    writer.Int(row[index]);
                else
                    writer.Short((int)row[index]);
            }
        }

        return new PackedFile(TableMark + EncodeName(table.Name), writer.ToArray());
    }

    private uint Encode(object value, DatabaseColumn column) => value switch
    {
        null or "" => 0,
        int number when column.IsBinary => (uint)number,
        int number => column.IsWide ? (uint)number ^ 0x80000000 : (uint)(number + 0x8000),
        string text => AddText(text),
        _ => throw new ArgumentException($"{column.Name}: {value}")
    };

    private uint AddText(string text)
    {
        if (!_numbers.TryGetValue(text, out int number))
        {
            _texts.Add(text);
            _useCounts.Add(0);
            number = _texts.Count;
            _numbers[text] = number;
        }

        _useCounts[number - 1]++;
        return (uint)number;
    }

    private IEnumerable<PackedFile> CreateTextStreams()
    {
        var pool = new LittleEndianWriter().Int(Utf8);
        var data = new LittleEndianWriter();

        for (int index = 0; index < _texts.Count; index++)
        {
            byte[] text = Encoding.UTF8.GetBytes(_texts[index]);
            pool.Short(text.Length).Short(_useCounts[index]);
            data.Bytes(text);
        }

        yield return new PackedFile(TableMark + EncodeName("_StringPool"), pool.ToArray());
        yield return new PackedFile(TableMark + EncodeName("_StringData"), data.ToArray());
    }

    private static string EncodeName(string name) => string.Concat(name.Chunk(2).Select(pair => pair.Length == 2
        ? (char)(PairStart + NameCharacters.IndexOf(pair[0]) + (NameCharacters.IndexOf(pair[1]) << 6))
        : (char)(SingleStart + NameCharacters.IndexOf(pair[0]))));
}
