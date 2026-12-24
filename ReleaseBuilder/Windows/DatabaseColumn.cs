using System;
using System.Globalization;

namespace Diorama.ReleaseBuilder;

public sealed record DatabaseColumn(string Name, int Type)
{
    private const int Nullable = 0x1000;
    private const int Key = 0x2000;
    private const int WideNumber = 0x0104;
    private const int Binary = 0x0900;

    public bool IsKey => (Type & Key) != 0;
    public bool IsWide => (Type & ~(Nullable | Key)) == WideNumber;
    public bool IsBinary => (Type & ~(Nullable | Key)) == Binary;

    public static DatabaseColumn Parse(string text)
    {
        string[] parts = text.Split(' ');
        char kind = parts[1][0];
        int size = int.Parse(parts[1][1..], CultureInfo.InvariantCulture);
        int type = char.ToLowerInvariant(kind) switch
        {
            's' => 0x0D00 | size,
            'l' => 0x0F00 | size,
            'v' => Binary,
            'i' when size == 2 => 0x0502,
            'i' => WideNumber,
            _ => throw new ArgumentException(text)
        };

        return new DatabaseColumn(parts[0], type | (char.IsUpper(kind) ? Nullable : 0) | (parts.Length > 2 ? Key : 0));
    }
}
