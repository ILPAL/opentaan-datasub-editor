using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Editing;

/// <summary>An unchanging copy of a table, by the ids of its nodes and fields.</summary>
public sealed class TreeSnapshot
{
    private readonly Dictionary<int, NodeSnap> _nodes;

    private TreeSnapshot(Dictionary<int, NodeSnap> nodes) => _nodes = nodes;

    internal readonly record struct FieldSnap(int Id, string Key, string Value, FieldDef? Definition);

    internal sealed record NodeSnap(
        int Id, int ParentId, string Name, string Text, ElementDef? Element, int? IndexOrder, int ShareId, FieldSnap[] Fields, int[] ChildIds);

    public static TreeSnapshot Capture(RecordNode root)
    {
        var nodes = new Dictionary<int, NodeSnap>();
        foreach (var node in root.DescendantsAndSelf())
        {
            nodes[node.Id] = new NodeSnap(
                node.Id,
                node.Parent?.Id ?? 0,
                node.Name,
                node.Text,
                node.Element,
                node.IndexOrder,
                node.ShareId,
                [.. node.Fields.Select(field => new FieldSnap(field.Id, field.Key, field.Value, field.Definition))],
                [.. node.Children.Select(child => child.Id)]);
        }

        return new TreeSnapshot(nodes);
    }

    internal NodeSnap? Find(int id) => _nodes.GetValueOrDefault(id);

    /// <summary>The value a field had, or null when it is newer.</summary>
    internal string? ValueOf(RecordNode node, RecordField field)
    {
        if (Find(node.Id) is { } snap)
        {
            foreach (var before in snap.Fields)
            {
                if (before.Id == field.Id)
                {
                    return before.Value;
                }
            }
        }

        return null;
    }

    /// <summary>Makes a node and everything below it again, with the ids they had.</summary>
    internal RecordNode Rebuild(int id)
    {
        var snap = _nodes[id];
        var node = new RecordNode(snap.Id, snap.Name, snap.Text, snap.Element) { IndexOrder = snap.IndexOrder, ShareId = snap.ShareId };
        foreach (var field in snap.Fields)
        {
            node.AddField(Rebuild(field));
        }

        foreach (var childId in snap.ChildIds)
        {
            node.AddChild(Rebuild(childId));
        }

        return node;
    }

    internal static RecordField Rebuild(FieldSnap field) => new(field.Id, field.Key, field.Value, field.Definition);
}
