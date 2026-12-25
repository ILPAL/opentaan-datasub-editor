using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Core.Codec;

/// <summary>
/// Numbers objects in the order they are written, and finds the one written before for a node that stands for the
/// same object. A node edited since it was read is no longer the same object, and is written as one of its own.
/// </summary>
internal sealed class SharedPlaces
{
    private readonly Dictionary<int, List<(RecordNode Node, int Key)>> _shared = [];
    private int _count;

    public int Add(RecordNode node)
    {
        var key = _count++;
        if (node.ShareId != 0)
        {
            if (!_shared.TryGetValue(node.ShareId, out var places))
            {
                _shared.Add(node.ShareId, places = []);
            }

            places.Add((node, key));
        }

        return key;
    }

    public bool TryGetWritten(RecordNode node, out int key)
    {
        if (node.ShareId != 0 && _shared.TryGetValue(node.ShareId, out var places))
        {
            foreach (var place in places)
            {
                if (place.Node.ContentEquals(node))
                {
                    key = place.Key;
                    return true;
                }
            }
        }

        key = -1;
        return false;
    }
}
