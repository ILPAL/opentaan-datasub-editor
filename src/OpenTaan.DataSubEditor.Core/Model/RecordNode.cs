using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Model;

/// <summary>
/// One node of an opened table: a record, a section that groups records, or a free-form node of an item's data tree.
/// </summary>
/// <remarks>
/// <para>
/// Every node and field has a process-unique <see cref="Id"/> that survives edits, so change tracking can tell an
/// edited record from one that was removed and another that was added.
/// </para>
/// <para>
/// A free-form node has no <see cref="Element"/>: its name, its <see cref="Text"/> and its attributes are all data.
/// </para>
/// </remarks>
public sealed class RecordNode
{
    private static int s_nextId;

    private readonly List<RecordField> _fields = [];
    private readonly List<RecordNode> _children = [];

    /// <summary>A record or section as the schema describes it, without any field yet.</summary>
    public RecordNode(ElementDef element)
        : this(NewId(), element.Name, string.Empty, element)
    {
    }

    /// <summary>A free-form node.</summary>
    public RecordNode(string name, string text = "")
        : this(NewId(), name, text, null)
    {
    }

    internal RecordNode(int id, string name, string text, ElementDef? element)
    {
        Id = id;
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Text = text ?? throw new ArgumentNullException(nameof(text));
        Element = element;
    }

    internal static int NewId() => Interlocked.Increment(ref s_nextId);

    public int Id { get; }

    public ElementDef? Element { get; }

    /// <summary>The element name in XML; for a free-form node, its tag.</summary>
    public string Name { get; set; }

    /// <summary>The text of a free-form node. Records have none.</summary>
    public string Text { get; set; }

    /// <summary>
    /// The record's place in an index the table keeps apart from the tree (the shop's rows by id), or null for a
    /// record added since the file was opened, which goes after the others.
    /// </summary>
    public int? IndexOrder { get; set; }

    /// <summary>
    /// Not 0 for an object the records hold once and refer to elsewhere: every node shown for it has the same value.
    /// They are written as one object for as long as they stay equal.
    /// </summary>
    public int ShareId { get; set; }

    public RecordNode? Parent { get; private set; }

    public IReadOnlyList<RecordField> Fields => _fields;

    public IReadOnlyList<RecordNode> Children => _children;

    public bool IsFreeForm => Element is null;

    public int IndexInParent => Parent?._children.IndexOf(this) ?? -1;

    public RecordNode Root
    {
        get
        {
            var node = this;
            while (node.Parent is { } parent)
            {
                node = parent;
            }

            return node;
        }
    }

    // ---- Fields -----------------------------------------------------------------------------

    public RecordField? FindField(string key)
    {
        foreach (var field in _fields)
        {
            if (string.Equals(field.Key, key, StringComparison.Ordinal))
            {
                return field;
            }
        }

        return null;
    }

    public string? GetValue(string? key) => key is null ? null : FindField(key)?.Value;

    public void AddField(RecordField field) => InsertField(_fields.Count, field);

    public void InsertField(int index, RecordField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        _fields.Insert(Math.Clamp(index, 0, _fields.Count), field);
    }

    /// <summary>Removes the field and returns the index it had, or -1 when the node does not have it.</summary>
    public int RemoveField(RecordField field)
    {
        var index = _fields.IndexOf(field);
        if (index >= 0)
        {
            _fields.RemoveAt(index);
        }

        return index;
    }

    // ---- Children ---------------------------------------------------------------------------

    public RecordNode AddChild(RecordNode child)
    {
        InsertChild(_children.Count, child);
        return child;
    }

    public void InsertChild(int index, RecordNode child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (child.Parent is not null)
        {
            throw new InvalidOperationException("The node already has a parent; remove it first.");
        }

        for (var ancestor = this; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ReferenceEquals(ancestor, child))
            {
                throw new InvalidOperationException("A node cannot contain itself.");
            }
        }

        _children.Insert(Math.Clamp(index, 0, _children.Count), child);
        child.Parent = this;
    }

    /// <summary>Removes the child and returns the index it had, or -1 when it is not a child.</summary>
    public int RemoveChild(RecordNode child)
    {
        var index = _children.IndexOf(child);
        if (index >= 0)
        {
            _children.RemoveAt(index);
            child.Parent = null;
        }

        return index;
    }

    /// <summary>Replaces all children at once and returns those there were.</summary>
    internal List<RecordNode> SwapChildren(IReadOnlyList<RecordNode> children)
    {
        var before = _children.ToList();
        foreach (var child in before)
        {
            child.Parent = null;
        }

        _children.Clear();
        foreach (var child in children)
        {
            _children.Add(child);
            child.Parent = this;
        }

        return before;
    }

    // ---- Traversal --------------------------------------------------------------------------

    /// <summary>This node and then everything below it, in document order.</summary>
    public IEnumerable<RecordNode> DescendantsAndSelf()
    {
        var stack = new Stack<RecordNode>();
        stack.Push(this);
        while (stack.TryPop(out var node))
        {
            yield return node;
            for (var i = node._children.Count - 1; i >= 0; i--)
            {
                stack.Push(node._children[i]);
            }
        }
    }

    public IEnumerable<RecordNode> Ancestors()
    {
        for (var node = Parent; node is not null; node = node.Parent)
        {
            yield return node;
        }
    }

    // ---- Copying ----------------------------------------------------------------------------

    /// <summary>A deep copy with fresh ids that shares nothing with this node (used for "Duplicate").</summary>
    public RecordNode DeepClone() => Clone(shared: false);

    /// <summary>A deep copy that stands for the same object of the records.</summary>
    internal RecordNode CloneShared()
    {
        if (ShareId == 0)
        {
            ShareId = Id;
        }

        return Clone(shared: true);
    }

    private RecordNode Clone(bool shared)
    {
        var copy = new RecordNode(NewId(), Name, Text, Element) { ShareId = shared ? ShareId : 0 };
        foreach (var field in _fields)
        {
            copy._fields.Add(new RecordField(NewId(), field.Key, field.Value, field.Definition));
        }

        foreach (var child in _children)
        {
            copy.AddChild(child.Clone(shared));
        }

        return copy;
    }

    /// <summary>Whether two nodes hold the same data, whatever their ids.</summary>
    public bool ContentEquals(RecordNode other)
    {
        if (Element != other.Element || Name != other.Name || Text != other.Text
            || _fields.Count != other._fields.Count || _children.Count != other._children.Count)
        {
            return false;
        }

        for (var i = 0; i < _fields.Count; i++)
        {
            if (_fields[i].Key != other._fields[i].Key || _fields[i].Value != other._fields[i].Value)
            {
                return false;
            }
        }

        for (var i = 0; i < _children.Count; i++)
        {
            if (!_children[i].ContentEquals(other._children[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override string ToString() => $"<{Name}> ({_fields.Count} fields, {_children.Count} children)";
}
