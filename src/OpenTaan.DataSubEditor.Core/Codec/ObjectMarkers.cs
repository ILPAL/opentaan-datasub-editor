using OpenTaan.DataSubEditor.Core.Format;

namespace OpenTaan.DataSubEditor.Core.Codec;

/// <summary>
/// How the records mark an object. An object is written where it is first met, after its class and a key; anywhere
/// else, only its key is. The client files objects and trees under their keys as it reads.
/// </summary>
internal static class ObjectMarkers
{
    public const ushort NewObject = 0x47AA;
    public const ushort ObjectReadBefore = 0x47BB;
    public const ushort NewTree = 0x27AA;
    public const ushort TreeReadBefore = 0x27BB;

    /// <summary>The most objects a table holds: their keys are 16 bits.</summary>
    public const int MostObjects = ushort.MaxValue + 1;

    /// <summary>The deepest an item's data tree nests, which is what the server accepts.</summary>
    public const int DeepestTree = 32;

    public static void WriteNew(RecordWriter writer, uint classId, int objectKey)
    {
        writer.WriteUInt16(NewObject);
        writer.WriteUInt32(classId);
        writer.WriteUInt16(Key(objectKey));
    }

    public static void WriteReference(RecordWriter writer, int objectKey)
    {
        writer.WriteUInt16(ObjectReadBefore);
        writer.WriteUInt16(Key(objectKey));
    }

    public static ushort Key(int count) => count < MostObjects
        ? (ushort)count
        : throw new InvalidOperationException($"The table holds more than {MostObjects} objects, the most the format can number.");
}
