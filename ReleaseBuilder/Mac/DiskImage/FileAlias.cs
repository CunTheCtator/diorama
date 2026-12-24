using System;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class FileAlias
{
    private const int MaxVolumeName = 27;

    public static byte[] Create(MacVolume volume, string volumeName, (uint Id, string Name) folder, (uint Id, string Name) file)
    {
        string name = MacFileName.Decompose(volumeName);
        byte[] shortName = GetShortName(name);
        byte[] path = shortName.Concat(Encoding.ASCII.GetBytes($":{folder.Name}:\0{file.Name}")).ToArray();

        BigEndianWriter writer = new BigEndianWriter()
            .Short(2)
            .Short(0)
            .Byte(shortName.Length)
            .Bytes(shortName)
            .Zeros(MaxVolumeName - shortName.Length)
            .Int(volume.Date)
            .Ascii("HX")
            .Short(5)
            .Int(folder.Id)
            .Byte(file.Name.Length)
            .Ascii(file.Name)
            .Zeros(63 - file.Name.Length)
            .Int(file.Id)
            .Int(volume.Date)
            .Zeros(8)
            .Short(-1)
            .Short(-1)
            .Int(0xD02)
            .Zeros(12);

        WriteTag(writer, 0, Encoding.ASCII.GetBytes(folder.Name));
        WriteTag(writer, 16, new BigEndianWriter().Short(0).Int(volume.Date).Short(0).ToArray());
        WriteTag(writer, 17, new BigEndianWriter().Short(0).Int(volume.Date).Short(0).ToArray());
        WriteTag(writer, 1, new BigEndianWriter().Int(folder.Id).ToArray());
        WriteTag(writer, 2, path);
        WriteTag(writer, 14, new BigEndianWriter().Short(file.Name.Length).Utf16(file.Name).ToArray());
        WriteTag(writer, 15, new BigEndianWriter().Short(name.Length).Utf16(name).ToArray());
        WriteTag(writer, 18, Encoding.UTF8.GetBytes($"/{folder.Name}/{file.Name}"));
        WriteTag(writer, 19, Encoding.UTF8.GetBytes($"/Volumes/{name}"));
        writer.Short(-1).Short(0);

        byte[] content = writer.ToArray();
        return new BigEndianWriter().Zeros(4).Short(content.Length + 6).Bytes(content).ToArray();
    }

    private static byte[] GetShortName(string name)
    {
        return Encoding.ASCII.GetBytes(name.Normalize()).Take(MaxVolumeName).ToArray();
    }

    private static void WriteTag(BigEndianWriter writer, int tag, byte[] content)
    {
        writer.Short(tag).Short(content.Length).Bytes(content).Zeros(content.Length % 2);
    }
}
