using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace OpenTaan.DataSubEditor.Core.Format;

/// <summary>Writes the little-endian values of a table's records.</summary>
public sealed class RecordWriter
{
    private readonly ArrayBufferWriter<byte> _buffer = new(64 * 1024);

    public byte[] ToArray() => _buffer.WrittenSpan.ToArray();

    public void WriteByte(byte value)
    {
        _buffer.GetSpan(sizeof(byte))[0] = value;
        _buffer.Advance(sizeof(byte));
    }

    public void WriteUInt16(ushort value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(_buffer.GetSpan(sizeof(ushort)), value);
        _buffer.Advance(sizeof(ushort));
    }

    public void WriteUInt32(uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.GetSpan(sizeof(uint)), value);
        _buffer.Advance(sizeof(uint));
    }

    public void WriteCount(int count) => WriteUInt32((uint)count);

    public void WriteText(string text)
    {
        WriteCount(text.Length);
        _buffer.Write(MemoryMarshal.AsBytes(text.AsSpan()));
    }
}
