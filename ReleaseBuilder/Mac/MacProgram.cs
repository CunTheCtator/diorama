using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Diorama.ReleaseBuilder;

public sealed class MacProgram
{
    private const uint UniversalMagic = 0xCAFEBABE;
    private const uint Arm64Magic = 0xFEEDFACF;
    private const int Arm64Processor = 0x0100000C;
    private const int CommandsStart = 32;
    private const uint SegmentCommand = 0x19;
    private const uint SignatureCommand = 0x1D;

    private const uint SignatureMagic = 0xFADE0CC0;
    private const uint DirectoryMagic = 0xFADE0C02;
    private const uint RequirementsMagic = 0xFADE0C01;
    private const uint CertificateMagic = 0xFADE0B01;
    private const uint DirectorySlot = 0;
    private const uint RequirementsSlot = 2;
    private const uint AlternateDirectorySlot = 0x1000;
    private const uint CertificateSlot = 0x10000;
    private const int DirectoryHeaderSize = 88;
    private const int SpecialSlotCount = 3;
    private const uint DirectoryVersion = 0x20400;
    private const uint AdHocFlag = 2;
    private const ulong MainProgramFlag = 1;
    private const byte Sha256Type = 2;
    private const int HashSize = 32;
    private const int ShortHashSize = 20;
    private const int PageSizeBits = 12;
    private const int PageSize = 1 << PageSizeBits;
    private const long MemoryPageSize = 0x4000;

    private readonly byte[] _content;
    private readonly int _signatureCommand;
    private readonly int _textSegment;
    private readonly int _linkSegment;

    private MacProgram(byte[] content)
    {
        _content = content;

        if (BinaryPrimitives.ReadUInt32LittleEndian(content) != Arm64Magic)
            throw new ReleaseException("A Mac program has an unknown format.");

        int position = CommandsStart;

        for (int index = ReadInt32(16); index > 0; index--)
        {
            uint command = (uint)ReadInt32(position);

            if (command == SignatureCommand)
                _signatureCommand = position;
            else if (command == SegmentCommand && GetSegmentName(position) == "__TEXT")
                _textSegment = position;
            else if (command == SegmentCommand && GetSegmentName(position) == "__LINKEDIT")
                _linkSegment = position;

            position += ReadInt32(position + 4);
        }

        if (_signatureCommand == 0 || _textSegment == 0 || _linkSegment == 0)
            throw new ReleaseException("A Mac program has no signature that can be replaced.");
    }

    public static byte[] TakeArm64(byte[] content)
    {
        if (BinaryPrimitives.ReadUInt32BigEndian(content) != UniversalMagic)
            return content;

        for (int index = 0; index < BinaryPrimitives.ReadInt32BigEndian(content.AsSpan(4)); index++)
        {
            ReadOnlySpan<byte> entry = content.AsSpan(8 + index * 20, 20);

            if (BinaryPrimitives.ReadInt32BigEndian(entry) == Arm64Processor)
            {
                int offset = BinaryPrimitives.ReadInt32BigEndian(entry[8..]);
                return content.AsSpan(offset, BinaryPrimitives.ReadInt32BigEndian(entry[12..])).ToArray();
            }
        }

        throw new ReleaseException("A Mac library isn't made for Apple Silicon.");
    }

    public static byte[] GetSignatureHash(byte[] program)
    {
        ReadOnlySpan<byte> signature = program.AsSpan(new MacProgram(program).SignatureStart);

        for (int index = 0; index < BinaryPrimitives.ReadInt32BigEndian(signature[8..]); index++)
        {
            uint slot = BinaryPrimitives.ReadUInt32BigEndian(signature[(12 + index * 8)..]);
            ReadOnlySpan<byte> directory = signature[BinaryPrimitives.ReadInt32BigEndian(signature[(16 + index * 8)..])..];

            if (slot is DirectorySlot or >= AlternateDirectorySlot and < AlternateDirectorySlot + 5 && directory[37] == Sha256Type)
            {
                int length = BinaryPrimitives.ReadInt32BigEndian(directory[4..]);
                return SHA256.HashData(directory[..length])[..ShortHashSize];
            }
        }

        throw new ReleaseException("A Mac library has a signature of an unknown kind.");
    }

    public static byte[] Sign(byte[] program, string identifier, byte[] information, byte[] resourceList)
    {
        return new MacProgram((byte[])program.Clone()).Sign(identifier, information, resourceList);
    }

    private int SignatureStart => ReadInt32(_signatureCommand + 8);

    private byte[] Sign(string identifier, byte[] information, byte[] resourceList)
    {
        int codeLength = SignatureStart;
        byte[] identifierBytes = Encoding.UTF8.GetBytes(identifier + "\0");
        int pageCount = (codeLength + PageSize - 1) / PageSize;
        int hashesStart = DirectoryHeaderSize + identifierBytes.Length + SpecialSlotCount * HashSize;
        int directoryLength = hashesStart + pageCount * HashSize;
        byte[] requirements = CreateBlob(RequirementsMagic, new byte[4]);
        byte[] certificate = CreateBlob(CertificateMagic, Array.Empty<byte>());
        int signatureLength = 12 + 3 * 8 + directoryLength + requirements.Length + certificate.Length;
        int reservedLength = (signatureLength + 15) / 16 * 16;

        UpdateHeaders(codeLength, reservedLength);

        using var directory = new MemoryStream();
        WriteUInt32(directory, DirectoryMagic);
        WriteUInt32(directory, (uint)directoryLength);
        WriteUInt32(directory, DirectoryVersion);
        WriteUInt32(directory, AdHocFlag);
        WriteUInt32(directory, (uint)hashesStart);
        WriteUInt32(directory, DirectoryHeaderSize);
        WriteUInt32(directory, SpecialSlotCount);
        WriteUInt32(directory, (uint)pageCount);
        WriteUInt32(directory, (uint)codeLength);
        directory.Write(new byte[] { HashSize, Sha256Type, 0, PageSizeBits });
        directory.Write(new byte[24]);
        WriteUInt64(directory, (ulong)ReadInt64(_textSegment + 40));
        WriteUInt64(directory, (ulong)ReadInt64(_textSegment + 48));
        WriteUInt64(directory, MainProgramFlag);
        directory.Write(identifierBytes);
        directory.Write(SHA256.HashData(resourceList));
        directory.Write(SHA256.HashData(requirements));
        directory.Write(SHA256.HashData(information));

        for (int start = 0; start < codeLength; start += PageSize)
            directory.Write(SHA256.HashData(_content.AsSpan(start, Math.Min(PageSize, codeLength - start))));

        using var signed = new MemoryStream();
        signed.Write(_content, 0, codeLength);
        WriteUInt32(signed, SignatureMagic);
        WriteUInt32(signed, (uint)signatureLength);
        WriteUInt32(signed, 3);

        int offset = 12 + 3 * 8;
        WriteUInt32(signed, DirectorySlot);
        WriteUInt32(signed, (uint)offset);
        WriteUInt32(signed, RequirementsSlot);
        WriteUInt32(signed, (uint)(offset + directoryLength));
        WriteUInt32(signed, CertificateSlot);
        WriteUInt32(signed, (uint)(offset + directoryLength + requirements.Length));
        directory.WriteTo(signed);
        signed.Write(requirements);
        signed.Write(certificate);
        signed.Write(new byte[reservedLength - signatureLength]);

        return signed.ToArray();
    }

    private void UpdateHeaders(int codeLength, int signatureLength)
    {
        long linkLength = codeLength + signatureLength - ReadInt64(_linkSegment + 40);
        long memoryLength = (linkLength + MemoryPageSize - 1) / MemoryPageSize * MemoryPageSize;

        BinaryPrimitives.WriteInt32LittleEndian(_content.AsSpan(_signatureCommand + 12), signatureLength);
        BinaryPrimitives.WriteInt64LittleEndian(_content.AsSpan(_linkSegment + 32), memoryLength);
        BinaryPrimitives.WriteInt64LittleEndian(_content.AsSpan(_linkSegment + 48), linkLength);
    }

    private string GetSegmentName(int command) => Encoding.ASCII.GetString(_content, command + 8, 16).TrimEnd('\0');

    private int ReadInt32(int offset) => BinaryPrimitives.ReadInt32LittleEndian(_content.AsSpan(offset));

    private long ReadInt64(int offset) => BinaryPrimitives.ReadInt64LittleEndian(_content.AsSpan(offset));

    private static byte[] CreateBlob(uint magic, byte[] content)
    {
        using var stream = new MemoryStream();
        WriteUInt32(stream, magic);
        WriteUInt32(stream, (uint)(8 + content.Length));
        stream.Write(content);
        return stream.ToArray();
    }

    private static void WriteUInt32(Stream stream, uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        stream.Write(bytes);
    }

    private static void WriteUInt64(Stream stream, ulong value)
    {
        var bytes = new byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(bytes, value);
        stream.Write(bytes);
    }
}
