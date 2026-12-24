using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Core.Editing;

/// <summary>
/// Gives the records of a table read from elsewhere the ids of those they stand for, so that taking them over shows as
/// the values that differ and not as one table removed and another added.
/// </summary>
internal static class TreeMerge
{
    /// <summary>A copy of <paramref name="incoming"/> in which what stands for a node of <paramref name="current"/> has its id.</summary>
    public static RecordNode Adopt(RecordNode current, RecordNode incoming)
    {
        var taken = new HashSet<int>();
        return Adopt(current, incoming, IndexByIdentity(current), taken);
    }

    // Records that say who they are can have moved to another parent, such as a stock taken off the shop's list.
    private static Dictionary<(object, string), RecordNode> IndexByIdentity(RecordNode root)
    {
        var index = new Dictionary<(object, string), RecordNode>();
        foreach (var node in root.DescendantsAndSelf())
        {
            if (node.Element is { Unique: Schema.UniqueScope.Table } element && element.IdentityOf(node) is { } identity)
            {
                index.TryAdd((element, identity), node);
            }
        }

        return index;
    }

    private static RecordNode Adopt(RecordNode? current, RecordNode incoming, Dictionary<(object, string), RecordNode> index, HashSet<int> taken)
    {
        var node = new RecordNode(current?.Id ?? RecordNode.NewId(), incoming.Name, incoming.Text, incoming.Element)
        {
            IndexOrder = incoming.IndexOrder,
            ShareId = incoming.ShareId,
        };
        foreach (var field in incoming.Fields)
        {
            var before = current?.FindField(field.Key);
            node.AddField(new RecordField(before?.Id ?? RecordNode.NewId(), field.Key, field.Value, field.Definition));
        }

        var unmatched = new Dictionary<object, Queue<RecordNode>>();
        foreach (var child in current?.Children ?? [])
        {
            var kind = KindOf(child);
            if (!unmatched.TryGetValue(kind, out var queue))
            {
                unmatched.Add(kind, queue = new Queue<RecordNode>());
            }

            queue.Enqueue(child);
        }

        foreach (var child in incoming.Children)
        {
            RecordNode? match = null;
            if (child.Element is { Unique: Schema.UniqueScope.Table } element && element.IdentityOf(child) is { } identity)
            {
                match = index.GetValueOrDefault((element, identity));
            }
            else if (unmatched.TryGetValue(KindOf(child), out var queue))
            {
                queue.TryDequeue(out match);
            }

            node.AddChild(Adopt(match is not null && taken.Add(match.Id) ? match : null, child, index, taken));
        }

        return node;
    }

    // Records without an identity of their own stand for those of the same kind in the same place.
    private static object KindOf(RecordNode node) =>
        node.Element is not { } element ? node.Name
        : element.Unique == Schema.UniqueScope.Parent ? (element, element.IdentityOf(node))
        : element;
}
