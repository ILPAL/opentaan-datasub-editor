using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Core.Schema;

/// <summary>A piece of a record, in the order the records hold it.</summary>
public abstract record Part;

/// <summary>A value.</summary>
public sealed record FieldPart(FieldDef Field) : Part;

/// <summary>
/// Something the records say by where they hold the record, which the editor shows as a value of it. It is in neither
/// the record's own values nor its XML attributes; the table's codec reads and writes it.
/// </summary>
public sealed record EditorFieldPart(FieldDef Field) : Part;

/// <summary>A part made of child records.</summary>
public abstract record ChildPart(IReadOnlyList<ElementDef> Elements) : Part;

/// <summary>Exactly one element with nothing around it: a section, which exists only in the editor and in XML.</summary>
public sealed record InlinePart(ElementDef Element) : ChildPart([Element]);

/// <summary>A fixed number of records one after another, without a count.</summary>
public sealed record RepeatPart(ElementDef Element, int Count) : ChildPart([Element]);

/// <summary>A u32 count and then as many records, each after its map key when its element has one.</summary>
public sealed record ListPart(params ElementDef[] Kinds) : ChildPart(Kinds);

/// <summary>A u8 flag and then, when it is 1, one record.</summary>
public sealed record OptionalPart(ElementDef Element) : ChildPart([Element]);

/// <summary>A u8 flag and then, when it is 1, a tree of free-form nodes. The element holds its root.</summary>
public sealed record TreePart(ElementDef Element) : ChildPart([Element]);

/// <summary>
/// Two lists of texts of the same length, one after the other, shown as one list whose records hold a text of each.
/// </summary>
public sealed record PairedListsPart(ElementDef Element) : ChildPart([Element]);

/// <summary>Bytes that are the same in every file.</summary>
public sealed record ConstantPart(ushort First, ushort Second) : Part;

public enum UniqueScope
{
    None,

    /// <summary>No two records of one parent have the same identity.</summary>
    Parent,

    /// <summary>No two records of the table have the same identity.</summary>
    Table,
}

/// <summary>A kind of record or section: its name, what it holds and how it is shown.</summary>
public sealed class ElementDef
{
    private readonly Dictionary<string, FieldDef> _byName = new(StringComparer.Ordinal);

    public ElementDef(string name, string label, params Part[] parts)
    {
        Name = name;
        Label = label;
        Plural = $"{label}s";
        Parts = parts;
        Fields = [.. parts.OfType<FieldPart>().Select(part => part.Field)];
        Columns = [.. parts.Select(part => (part as FieldPart)?.Field ?? (part as EditorFieldPart)?.Field).OfType<FieldDef>()];
        ChildParts = [.. parts.OfType<ChildPart>()];
        foreach (var field in Columns)
        {
            _byName.Add(field.Name, field);
        }

        foreach (var part in ChildParts.Where(part => part is not (InlinePart or OptionalPart or TreePart)))
        {
            foreach (var element in part.Elements)
            {
                element.IsRepeated = true;
            }
        }
    }

    /// <summary>The element name in XML.</summary>
    public string Name { get; }

    public string Label { get; }

    public string Plural { get; init; }

    public string? Hint { get; init; }

    /// <summary>The client's class, for a record the stream marks as an object; null for one that is only its values.</summary>
    public string? ClassName
    {
        get;
        init
        {
            field = value;
            ClassId = value is null ? 0 : ZeroStartAdler32.OfClassName(value);
        }
    }

    public uint ClassId { get; private init; }

    public IReadOnlyList<Part> Parts { get; }

    /// <summary>The values the records hold, in their order.</summary>
    public IReadOnlyList<FieldDef> Fields { get; }

    /// <summary>The values a node has, which are <see cref="Fields"/> and those only the editor shows.</summary>
    public IReadOnlyList<FieldDef> Columns { get; }

    public IReadOnlyList<ChildPart> ChildParts { get; }

    /// <summary>
    /// The key the table files the record under, which comes before the record. A node has it as a field only where it
    /// differs from the record's own id, or where the record has none.
    /// </summary>
    public FieldDef? MapKey { get; init; }

    /// <summary>The field that tells the record from others of its kind.</summary>
    public string? IdField { get; init; }

    /// <summary>The field that names the record to people.</summary>
    public string? TitleField { get; init; }

    /// <summary>The fields a row of the tree shows beside the label.</summary>
    public IReadOnlyList<string> Summary { get; init; } = [];

    public UniqueScope Unique { get; init; }

    /// <summary>What <see cref="Unique"/> compares: kinds that name the same thing, such as all items, share their ids. Compare with Equals.</summary>
    internal object UniqueGroup => Provides == RefKind.None ? this : Provides;

    /// <summary>What the record's id can be named as elsewhere.</summary>
    public RefKind Provides { get; init; }

    /// <summary>A group that exists only in the editor and in XML.</summary>
    public bool IsSection { get; init; }

    /// <summary>Whether a parent can hold several of these.</summary>
    public bool IsRepeated { get; private set; }

    public FieldDef? FindField(string name) =>
        _byName.TryGetValue(name, out var field) ? field
        : MapKey is { } key && key.Name == name ? key
        : null;

    /// <summary>What tells the record from others of its kind: its map key where it has one of its own, or its id.</summary>
    public string? IdentityOf(RecordNode node) =>
        (MapKey is { } key ? node.GetValue(key.Name) : null) ?? node.GetValue(IdField);

    /// <summary>The part of this element that holds children of <paramref name="child"/>, or null.</summary>
    public ChildPart? PartFor(ElementDef child)
    {
        foreach (var part in ChildParts)
        {
            foreach (var element in part.Elements)
            {
                if (ReferenceEquals(element, child))
                {
                    return part;
                }
            }
        }

        return null;
    }

    /// <summary>A new record with the default values and the children it cannot be without.</summary>
    public RecordNode CreateNode()
    {
        var node = new RecordNode(this);
        if (MapKey is { } key && IdField is null)
        {
            node.AddField(new RecordField(key, key.Default));
        }

        foreach (var field in Columns)
        {
            node.AddField(new RecordField(field, field.Default));
        }

        foreach (var part in ChildParts)
        {
            var count = part switch
            {
                InlinePart => 1,
                RepeatPart repeat => repeat.Count,
                _ => 0,
            };
            for (var i = 0; i < count; i++)
            {
                node.AddChild(part.Elements[0].CreateNode());
            }
        }

        return node;
    }

    public override string ToString() => Name;
}
