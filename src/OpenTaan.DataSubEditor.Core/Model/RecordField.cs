using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Model;

/// <summary>One value of a <see cref="RecordNode"/>, held as the text the user sees and edits.</summary>
public sealed class RecordField
{
    public RecordField(FieldDef definition, string value)
        : this(RecordNode.NewId(), definition.Name, value, definition)
    {
    }

    /// <summary>A free-form attribute, as the nodes of an item's data tree have.</summary>
    public RecordField(string key, string value)
        : this(RecordNode.NewId(), key, value, null)
    {
    }

    internal RecordField(int id, string key, string value, FieldDef? definition)
    {
        Id = id;
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Value = value ?? throw new ArgumentNullException(nameof(value));
        Definition = definition;
    }

    public int Id { get; }

    /// <summary>The name of the field in the schema and in XML.</summary>
    public string Key { get; set; }

    public string Value { get; set; }

    /// <summary>What the schema says about the field, or null for a free-form attribute.</summary>
    public FieldDef? Definition { get; }

    /// <summary>The name shown to the user.</summary>
    public string Label => Definition?.Label ?? Key;

    public override string ToString() => $"{Key}=\"{Value}\"";
}
