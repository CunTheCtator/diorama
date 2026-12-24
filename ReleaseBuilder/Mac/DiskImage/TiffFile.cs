namespace Diorama.ReleaseBuilder;

public static class TiffFile
{
    private const int HeaderSize = 8;
    private const int Short = 3;
    private const int Long = 4;
    private const int Fraction = 5;

    public static byte[] Create(byte[] rgb, int width, int height, int dotsPerInch)
    {
        uint channelSizes = (uint)(HeaderSize + rgb.Length);
        uint resolution = channelSizes + 6;
        uint directory = resolution + 8 + channelSizes % 2;

        (int Tag, int Type, uint Count, uint Value)[] fields =
        {
            (256, Long, 1, (uint)width),
            (257, Long, 1, (uint)height),
            (258, Short, 3, channelSizes),
            (259, Short, 1, 1),
            (262, Short, 1, 2),
            (273, Long, 1, HeaderSize),
            (277, Short, 1, 3),
            (278, Long, 1, (uint)height),
            (279, Long, 1, (uint)rgb.Length),
            (282, Fraction, 1, resolution),
            (283, Fraction, 1, resolution),
            (296, Short, 1, 2)
        };

        BigEndianWriter writer = new BigEndianWriter()
            .Ascii("MM")
            .Short(42)
            .Int(directory)
            .Bytes(rgb)
            .Short(8)
            .Short(8)
            .Short(8)
            .Int((uint)dotsPerInch)
            .Int(1)
            .PadTo((int)directory)
            .Short(fields.Length);

        foreach ((int tag, int type, uint count, uint value) in fields)
            writer.Short(tag).Short(type).Int(count).Int(type == Short && count == 1 ? value << 16 : value);

        return writer.Int(0).ToArray();
    }
}
