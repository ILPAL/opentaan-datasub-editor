using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace OpenTaan.DataSubEditor.Core.Format;

/// <summary>Reads the little-endian values of a table's records.</summary>
public sealed class RecordReader(byte[] records)
{
    public int Position { get; private set; }

    public int Remaining => records.Length - Position;

    public byte ReadByte() => Take(sizeof(byte))[0];

    public ushort ReadUInt16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(sizeof(ushort)));

    public uint ReadUInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(sizeof(uint)));

    /// <summary>A count of elements that each take at least <paramref name="smallestElement"/> bytes.</summary>
    public int ReadCount(int smallestElement)
    {
        var count = ReadUInt32();
        if (count > (uint)(Remaining / Math.Max(1, smallestElement)))
        {
            throw Error($"a list says it holds {count} elements, more than there is room for");
        }

        return (int)count;
    }

    /// <summary>A u32 count of UTF-16 code units and then the units, kept exactly, valid text or not.</summary>
    public string ReadText() => new(MemoryMarshal.Cast<byte, char>(Take(ReadCount(sizeof(char)) * sizeof(char))));

    public DataSubFormatException Error(string problem) => new($"The records cannot be read: at byte {Position}, {problem}.");

    private ReadOnlySpan<byte> Take(int size)
    {
        if (size > Remaining)
        {
            throw Error("they end in the middle of a value");
        }

        var taken = records.AsSpan(Position, size);
        Position += size;
        return taken;
    }
}
