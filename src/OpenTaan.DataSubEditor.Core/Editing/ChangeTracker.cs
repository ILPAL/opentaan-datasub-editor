using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Core.Editing;

public enum ChangeKind
{
    ValueChanged,
    FieldRenamed,
    FieldAdded,
    FieldRemoved,
    NodeRenamed,
    TextChanged,
    Added,
    Removed,
    Moved,
    Reordered,
}

/// <summary>One difference between a table as it was saved and as it is now.</summary>
public sealed class RecordChange
{
    private readonly Func<IEditCommand> _revert;
    private readonly RecordNode? _removed;

    internal RecordChange(ChangeKind kind, RecordNode node, RecordField? field, string? before, string? after, Func<IEditCommand> revert, RecordNode? removed = null)
    {
        Kind = kind;
        Node = node;
        Field = field;
        Before = before;
        After = after;
        _revert = revert;
        _removed = removed;
    }

    public ChangeKind Kind { get; }

    /// <summary>The changed node, or for a removed one the parent it had.</summary>
    public RecordNode Node { get; }

    /// <summary>The changed field, or null when the change is of the node or the field is gone.</summary>
    public RecordField? Field { get; }

    public string? Before { get; }

    public string? After { get; }

    public string Path => _removed is null ? NodeLabels.Path(Node)
        : Node.Parent is null ? NodeLabels.Label(_removed)
        : $"{NodeLabels.Path(Node)} › {NodeLabels.Label(_removed)}";

    /// <summary>A command that undoes this change alone.</summary>
    public IEditCommand CreateRevertCommand() => _revert();

    public override string ToString() => $"{Kind} {Path} {Field?.Key}: \"{Before}\" -> \"{After}\"";
}

/// <summary>Finds what changed between a snapshot and the table now.</summary>
public static class ChangeTracker
{
    public static IReadOnlyList<RecordChange> Compare(TreeSnapshot baseline, RecordNode root)
    {
        var changes = new List<RecordChange>();
        var present = new Dictionary<int, RecordNode>();
        foreach (var node in root.DescendantsAndSelf())
        {
            present[node.Id] = node;
        }

        Visit(baseline, root, present, changes);
        return changes;
    }

    private static void Visit(TreeSnapshot baseline, RecordNode node, Dictionary<int, RecordNode> present, List<RecordChange> changes)
    {
        if (baseline.Find(node.Id) is not { } snap)
        {
            // Everything below it is new as well, unless it was moved here.
            changes.Add(new RecordChange(ChangeKind.Added, node, null, null, NodeLabels.Full(node), () => new RemoveNodeCommand(node)));
            return;
        }

        if (node.Parent is { } parent && parent.Id != snap.ParentId && present.TryGetValue(snap.ParentId, out var parentBefore))
        {
            changes.Add(new RecordChange(
                ChangeKind.Moved, node, null, NodeLabels.Path(parentBefore), NodeLabels.Path(parent),
                () => new MoveNodeCommand(node, parentBefore, PlaceOf(baseline.Find(snap.ParentId)!.ChildIds, node.Id, parentBefore))));
        }

        if (node.Name != snap.Name)
        {
            changes.Add(new RecordChange(ChangeKind.NodeRenamed, node, null, snap.Name, node.Name, () => SetTextCommand.Name(node, snap.Name)));
        }

        if (node.Text != snap.Text)
        {
            changes.Add(new RecordChange(ChangeKind.TextChanged, node, null, snap.Text, node.Text, () => SetTextCommand.Text(node, snap.Text)));
        }

        CompareFields(node, snap, changes);
        CompareChildren(baseline, node, snap, present, changes);
        foreach (var child in node.Children)
        {
            Visit(baseline, child, present, changes);
        }
    }

    private static void CompareFields(RecordNode node, TreeSnapshot.NodeSnap snap, List<RecordChange> changes)
    {
        for (var i = 0; i < node.Fields.Count; i++)
        {
            var field = node.Fields[i];

            // The fields of a record stay in place, so the one at the same index is nearly always the same.
            var index = i < snap.Fields.Length && snap.Fields[i].Id == field.Id ? i : Array.FindIndex(snap.Fields, before => before.Id == field.Id);
            if (index < 0)
            {
                changes.Add(new RecordChange(ChangeKind.FieldAdded, node, field, null, field.Value, () => new RemoveFieldCommand(node, field)));
                continue;
            }

            var before = snap.Fields[index];
            if (field.Key != before.Key)
            {
                changes.Add(new RecordChange(ChangeKind.FieldRenamed, node, field, before.Key, field.Key, () => SetTextCommand.Key(field, before.Key)));
            }

            if (field.Value != before.Value)
            {
                changes.Add(new RecordChange(ChangeKind.ValueChanged, node, field, before.Value, field.Value, () => SetTextCommand.Value(field, before.Value)));
            }
        }

        foreach (var before in snap.Fields)
        {
            if (node.Fields.All(field => field.Id != before.Id))
            {
                changes.Add(new RecordChange(
                    ChangeKind.FieldRemoved, node, null, $"{before.Key}=\"{before.Value}\"", null,
                    () => new InsertFieldCommand(node, TreeSnapshot.Rebuild(before), PlaceOf([.. snap.Fields.Select(field => field.Id)], before.Id, [.. node.Fields.Select(field => field.Id)]))));
            }
        }
    }

    private static void CompareChildren(TreeSnapshot baseline, RecordNode node, TreeSnapshot.NodeSnap snap, Dictionary<int, RecordNode> present, List<RecordChange> changes)
    {
        if (node.Children.Count == snap.ChildIds.Length && node.Children.Select(child => child.Id).SequenceEqual(snap.ChildIds))
        {
            return;
        }

        foreach (var childId in snap.ChildIds.Where(id => !present.ContainsKey(id)))
        {
            var removed = baseline.Rebuild(childId);
            changes.Add(new RecordChange(
                ChangeKind.Removed, node, null, NodeLabels.Full(removed), null,
                () => new InsertNodeCommand(node, baseline.Rebuild(childId), PlaceOf(snap.ChildIds, childId, node), $"Restore {NodeLabels.Label(removed)}"),
                removed));
        }

        var stayed = node.Children.Select(child => child.Id).Where(snap.ChildIds.ToHashSet().Contains).ToList();
        var inOrder = snap.ChildIds.Where(stayed.ToHashSet().Contains).ToList();
        if (!stayed.SequenceEqual(inOrder))
        {
            changes.Add(new RecordChange(ChangeKind.Reordered, node, null, null, null, () => new ReplaceChildrenCommand(node, InOrder(node, inOrder), "Restore the order")));
        }
    }

    /// <summary>The children of a node with those there were before in the order they had, and the others where they are.</summary>
    private static List<RecordNode> InOrder(RecordNode node, List<int> order)
    {
        var before = order.ToHashSet();
        var byId = node.Children.ToDictionary(child => child.Id);
        var next = 0;
        return [.. node.Children.Select(child => before.Contains(child.Id) ? byId[order[next++]] : child)];
    }

    private static int PlaceOf(IReadOnlyList<int> before, int id, RecordNode parent) => PlaceOf(before, id, [.. parent.Children.Select(child => child.Id)]);

    /// <summary>
    /// Where what had <paramref name="id"/> goes back: after the nearest one before it that is still there, or first.
    /// It is worked out when the change is reverted, so reverting several in any order brings the same order back.
    /// </summary>
    private static int PlaceOf(IReadOnlyList<int> before, int id, List<int> now)
    {
        for (var i = before.ToList().IndexOf(id) - 1; i >= 0; i--)
        {
            var index = now.IndexOf(before[i]);
            if (index >= 0)
            {
                return index + 1;
            }
        }

        return 0;
    }
}
