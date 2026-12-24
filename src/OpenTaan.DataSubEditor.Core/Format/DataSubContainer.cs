using System.Buffers.Binary;
using System.IO.Compression;

namespace OpenTaan.DataSubEditor.Core.Format;

/// <summary>How a file wraps its records. Saving reuses the values the file was opened with.</summary>
/// <param name="Compressed">Whether the records are compressed with zlib.</param>
/// <param name="ScrambleKey">The key the payload is scrambled with, or 0 when it is not. The file itself carries it.</param>
public readonly record struct DataSubWrapping(bool Compressed, uint ScrambleKey)
{
    /// <summary>The wrapping of every table the client ships.</summary>
    public static DataSubWrapping Stock { get; } = new(Compressed: true, ScrambleKey: 0xA3B473C3);
}

/// <summary>
/// The container of a <c>data0N.0m</c> file:
/// <code>
/// u32 size of the rest
/// 'S' · u8 flags (1 = zlib, 2 = scrambled) · u32 checksum · [u32 key] · [u32 size of the records] · payload
/// </code>
/// The records are compressed first and scrambled second. The checksum is <see cref="ZeroStartAdler32"/> of the records.
/// </summary>
public static class DataSubContainer
{
    /// <summary>The largest records the OpenTaan server accepts.</summary>
    public const int MaximumSize = 16 * 1024 * 1024;

    private const byte Signature = (byte)'S';
    private const byte CompressedFlag = 0x01;
    private const byte ScrambledFlag = 0x02;
    private const int SizeField = sizeof(uint);
    private const int HeaderSize = sizeof(byte) + sizeof(byte) + sizeof(uint);

    // The client's keystream: sixteen words, the first derived from the key and each next one a fixed
    // step below the last, repeated over the payload.
    private const uint KeySeedMask = 0x8473FBC1;
    private const uint KeyStep = 0x7B8C043F;
    private const int KeyWords = 16;

    /// <summary>Whether <paramref name="file"/> starts as a DataSub file does.</summary>
    public static bool Holds(ReadOnlySpan<byte> file) =>
        file.Length > SizeField + HeaderSize
        && BinaryPrimitives.ReadUInt32LittleEndian(file) == (uint)(file.Length - SizeField)
        && file[SizeField] == Signature;

    /// <summary>Decrypts and decompresses a file.</summary>
    /// <exception cref="DataSubFormatException">The file is not a DataSub file, or is damaged.</exception>
    public static byte[] Unwrap(ReadOnlySpan<byte> file, out DataSubWrapping wrapping)
    {
        if (!Holds(file))
        {
            throw new DataSubFormatException("This is not a DataSub table: it does not start with its own size and an \"S\" envelope.");
        }

        var envelope = file[SizeField..];
        var flags = envelope[1];
        if ((flags & ~(CompressedFlag | ScrambledFlag)) != 0)
        {
            throw new DataSubFormatException($"The file has flags this editor does not know (0x{flags:X2}).");
        }

        var checksum = BinaryPrimitives.ReadUInt32LittleEndian(envelope[2..]);
        var position = HeaderSize;
        uint key = 0;
        if ((flags & ScrambledFlag) != 0)
        {
            key = ReadHeaderField(envelope, ref position);
        }

        uint? size = null;
        if ((flags & CompressedFlag) != 0)
        {
            size = ReadHeaderField(envelope, ref position);
            if (size > MaximumSize)
            {
                throw new DataSubFormatException($"The file says its records are {size} bytes, more than the {MaximumSize} a table may hold.");
            }
        }

        var payload = envelope[position..].ToArray();
        if ((flags & ScrambledFlag) != 0)
        {
            Scramble(payload, key);
        }

        var records = size is { } length ? Decompress(payload, (int)length) : payload;
        if (ZeroStartAdler32.Of(records) != checksum)
        {
            throw new DataSubFormatException("The file is damaged: its checksum does not match its records.");
        }

        // The key 0 is not one the format can say: with the flag set it still scrambles.
        if ((flags & ScrambledFlag) != 0 && key == 0)
        {
            throw new DataSubFormatException("The file is scrambled with the key 0, which cannot be written back.");
        }

        wrapping = new DataSubWrapping(size is not null, key);
        return records;
    }

    /// <summary>Wraps records the way the client reads them, with the given key.</summary>
    public static byte[] Wrap(ReadOnlySpan<byte> records, DataSubWrapping wrapping)
    {
        if (records.Length > MaximumSize)
        {
            throw new InvalidOperationException($"The table is {records.Length} bytes, more than the {MaximumSize} a table may hold.");
        }

        byte flags = 0;
        var payload = records.ToArray();
        if (wrapping.Compressed)
        {
            flags |= CompressedFlag;
            payload = Compress(records);
        }

        if (wrapping.ScrambleKey != 0)
        {
            flags |= ScrambledFlag;
            Scramble(payload, wrapping.ScrambleKey);
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(0u);
        writer.Write(Signature);
        writer.Write(flags);
        writer.Write(ZeroStartAdler32.Of(records));
        if ((flags & ScrambledFlag) != 0)
        {
            writer.Write(wrapping.ScrambleKey);
        }

        if ((flags & CompressedFlag) != 0)
        {
            writer.Write((uint)records.Length);
        }

        writer.Write(payload);
        writer.Flush();
        var file = stream.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(file, (uint)(file.Length - SizeField));
        return file;
    }

    /// <summary>Scrambling and unscrambling are the same operation.</summary>
    internal static void Scramble(Span<byte> payload, uint key)
    {
        Span<byte> keystream = stackalloc byte[KeyWords * sizeof(uint)];
        var word = key ^ KeySeedMask;
        for (var index = 0; index < KeyWords; index++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(keystream[(index * sizeof(uint))..], word);
            word = unchecked(word - KeyStep);
        }

        for (var index = 0; index < payload.Length; index++)
        {
            payload[index] ^= keystream[index % keystream.Length];
        }
    }

    private static uint ReadHeaderField(ReadOnlySpan<byte> envelope, ref int position)
    {
        if (envelope.Length < position + sizeof(uint))
        {
            throw new DataSubFormatException("The file is damaged: it ends inside its header.");
        }

        var value = BinaryPrimitives.ReadUInt32LittleEndian(envelope[position..]);
        position += sizeof(uint);
        return value;
    }

    private static byte[] Compress(ReadOnlySpan<byte> records)
    {
        using var compressed = new MemoryStream();
        using (var deflater = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            deflater.Write(records);
        }

        return compressed.ToArray();
    }

    private static byte[] Decompress(byte[] payload, int size)
    {
        try
        {
            using var inflater = new ZLibStream(new MemoryStream(payload), CompressionMode.Decompress);
            var records = new byte[size];
            inflater.ReadExactly(records);
            if (inflater.ReadByte() != -1)
            {
                throw new DataSubFormatException("The file is damaged: it holds more records than it says.");
            }

            return records;
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
        {
            throw new DataSubFormatException("The file is damaged: its records cannot be decompressed.", ex);
        }
    }
}
