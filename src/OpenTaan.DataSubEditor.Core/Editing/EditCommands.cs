using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Core.Editing;

/// <summary>A reversible change to a table.</summary>
public interface IEditCommand
{
    string Description { get; }

    void Do();

    void Undo();
}

/// <summary>A command that can absorb the next one, so typing "1", "12", "123" becomes one undo step.</summary>
public interface IMergeableEditCommand : IEditCommand
{
    /// <summary>Tries to fold <paramref name="next"/>, which has already run, into this command.</summary>
    bool TryMerge(IEditCommand next);
}

/// <summary>Sets one text of a node or field: a value, the name of an attribute, a tag or its text.</summary>
public sealed class SetTextCommand : IMergeableEditCommand
{
    private readonly object _target;
    private readonly TextSlot _slot;
    private readonly string _before;
    private string _after;

    private enum TextSlot
    {
        FieldValue,
        FieldKey,
        NodeName,
        NodeText,
    }

    private SetTextCommand(object target, TextSlot slot, string after, string description)
    {
        _target = target;
        _slot = slot;
        _before = Current;
        _after = after;
        Description = description;
    }

    public string Description { get; }

    private string Current
    {
        get => _slot switch
        {
            TextSlot.FieldValue => ((RecordField)_target).Value,
            TextSlot.FieldKey => ((RecordField)_target).Key,
            TextSlot.NodeName => ((RecordNode)_target).Name,
            _ => ((RecordNode)_target).Text,
        };
        set
        {
            switch (_slot)
            {
                case TextSlot.FieldValue:
                    ((RecordField)_target).Value = value;
                    break;
                case TextSlot.FieldKey:
                    ((RecordField)_target).Key = value;
                    break;
                case TextSlot.NodeName:
                    ((RecordNode)_target).Name = value;
                    break;
                default:
                    ((RecordNode)_target).Text = value;
                    break;
            }
        }
    }

    public static SetTextCommand Value(RecordField field, string value) => new(field, TextSlot.FieldValue, value, $"Set {field.Label}");

    /// <summary>Renames a free-form attribute.</summary>
    public static SetTextCommand Key(RecordField field, string key) => new(field, TextSlot.FieldKey, key, $"Rename {field.Key}");

    /// <summary>Renames a free-form node.</summary>
    public static SetTextCommand Name(RecordNode node, string name) => new(node, TextSlot.NodeName, name, $"Rename {node.Name}");

    /// <summary>Sets the text of a free-form node.</summary>
    public static SetTextCommand Text(RecordNode node, string text) => new(node, TextSlot.NodeText, text, $"Set the text of {node.Name}");

    public void Do() => Current = _after;

    public void Undo() => Current = _before;

    public bool TryMerge(IEditCommand next)
    {
        if (next is not SetTextCommand other || !ReferenceEquals(other._target, _target) || other._slot != _slot)
        {
            return false;
        }

        _after = other._after;
        return true;
    }
}

public sealed class InsertFieldCommand(RecordNode node, RecordField added, int index = int.MaxValue) : IEditCommand
{
    public string Description => $"Add {added.Key}";

    public void Do() => node.InsertField(index, added);

    public void Undo() => node.RemoveField(added);
}

public sealed class RemoveFieldCommand(RecordNode node, RecordField removed) : IEditCommand
{
    private int _index = -1;

    public string Description => $"Remove {removed.Key}";

    public void Do() => _index = node.RemoveField(removed);

    public void Undo() => node.InsertField(_index, removed);
}

public sealed class InsertNodeCommand(RecordNode parent, RecordNode node, int index = int.MaxValue, string? description = null) : IEditCommand
{
    public string Description { get; } = description ?? $"Add {NodeLabels.Label(node)}";

    public void Do() => parent.InsertChild(index, node);

    public void Undo() => parent.RemoveChild(node);
}

public sealed class RemoveNodeCommand(RecordNode node) : IEditCommand
{
    private readonly RecordNode _parent = node.Parent ?? throw new ArgumentException("The root cannot be removed.", nameof(node));
    private int _index = -1;

    public string Description { get; } = $"Delete {NodeLabels.Label(node)}";

    public void Do() => _index = _parent.RemoveChild(node);

    public void Undo() => _parent.InsertChild(_index, node);
}

/// <summary>Moves a node within its parent or to another one.</summary>
public sealed class MoveNodeCommand(RecordNode node, RecordNode parent, int index, string? description = null) : IEditCommand
{
    private readonly RecordNode _parentBefore = node.Parent ?? throw new ArgumentException("The root cannot be moved.", nameof(node));
    private int _indexBefore = -1;

    public string Description { get; } = description ?? $"Move {NodeLabels.Label(node)}";

    public void Do()
    {
        _indexBefore = _parentBefore.RemoveChild(node);
        parent.InsertChild(index, node);
    }

    public void Undo()
    {
        parent.RemoveChild(node);
        _parentBefore.InsertChild(_indexBefore, node);
    }
}

/// <summary>Replaces all children of a node at once.</summary>
public sealed class ReplaceChildrenCommand(RecordNode parent, IReadOnlyList<RecordNode> children, string description) : IEditCommand
{
    private IReadOnlyList<RecordNode> _other = children;

    public string Description { get; } = description;

    public void Do() => _other = parent.SwapChildren(_other);

    public void Undo() => _other = parent.SwapChildren(_other);
}

/// <summary>Several commands applied and undone as one step.</summary>
public sealed class CompositeCommand(string description, IReadOnlyList<IEditCommand> commands) : IEditCommand
{
    public string Description { get; } = description;

    public int Count => commands.Count;

    public void Do()
    {
        foreach (var command in commands)
        {
            command.Do();
        }
    }

    public void Undo()
    {
        for (var i = commands.Count - 1; i >= 0; i--)
        {
            commands[i].Undo();
        }
    }
}
