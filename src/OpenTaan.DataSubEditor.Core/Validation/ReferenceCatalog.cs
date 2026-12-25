using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Validation;

/// <summary>What the ids in some tables name, so that a field that holds one can say what it is.</summary>
public sealed class ReferenceCatalog
{
    private readonly Dictionary<RefKind, Dictionary<uint, string>> _names;

    private ReferenceCatalog(Dictionary<RefKind, Dictionary<uint, string>> names) => _names = names;

    public static ReferenceCatalog Empty { get; } = new([]);

    /// <summary>The records of one table that others name.</summary>
    public static ReferenceCatalog Of(RecordNode root)
    {
        var names = new Dictionary<RefKind, Dictionary<uint, string>>();
        foreach (var node in root.DescendantsAndSelf())
        {
            if (node.Element is not { Provides: not RefKind.None } element)
            {
                continue;
            }

            if (!names.TryGetValue(element.Provides, out var ofKind))
            {
                names.Add(element.Provides, ofKind = []);
            }

            if (element.IdentityOf(node) is { } identity && element.FindField(element.IdField!)!.TryParse(identity, out var id))
            {
                ofKind.TryAdd(id, NodeLabels.Title(node));
            }
        }

        return new ReferenceCatalog(names);
    }

    /// <summary>All of <paramref name="catalogs"/> together; the first that knows a kind of thing answers for it.</summary>
    public static ReferenceCatalog Merge(IEnumerable<ReferenceCatalog> catalogs)
    {
        var names = new Dictionary<RefKind, Dictionary<uint, string>>();
        foreach (var (kind, ofKind) in catalogs.SelectMany(catalog => catalog._names))
        {
            names.TryAdd(kind, ofKind);
        }

        return new ReferenceCatalog(names);
    }

    /// <summary>Whether the table that holds this kind of thing is known.</summary>
    public bool Covers(RefKind kind) => _names.ContainsKey(kind);

    /// <summary>Everything of a kind, by id.</summary>
    public IEnumerable<KeyValuePair<uint, string>> All(RefKind kind) =>
        _names.TryGetValue(kind, out var ofKind) ? ofKind.OrderBy(entry => entry.Key) : [];

    public string? Find(RefKind kind, uint id) => _names.TryGetValue(kind, out var ofKind) ? ofKind.GetValueOrDefault(id) : null;

    /// <summary>What the id in a field names, or null when the field names nothing or it is not known.</summary>
    public string? Describe(RecordNode node, RecordField field) => Describe(node, field, field.Value);

    /// <summary>What a field would name if it held <paramref name="value"/>.</summary>
    public string? Describe(RecordNode node, RecordField field, string value) =>
        NamedId(node, field, value) is { } id && Find(field.Definition!.Reference, id) is { } name
            ? name.Length == 0 ? "(no name)" : name
            : null;

    /// <summary>The id a field names something by, or null when it names nothing: 0 and the largest number do not.</summary>
    public static uint? NamedId(RecordNode node, RecordField field) => NamedId(node, field, field.Value);

    private static uint? NamedId(RecordNode node, RecordField field, string value) =>
        field.Definition is { Reference: not RefKind.None } definition
        && definition.ReferenceWhen?.Invoke(node) != false
        && definition.TryParse(value, out var id)
        && id is not (0 or uint.MaxValue)
            ? id
            : null;

    /// <summary>What a kind of thing is called, and the file that holds it.</summary>
    internal static (string Name, string File) Where(RefKind kind) => kind switch
    {
        RefKind.Item => ("an item", "data00.0m"),
        RefKind.Color => ("a colour", "data04.0m"),
        RefKind.GameItem => ("a game item", "data06.0m"),
        RefKind.OptionType => ("an option type", "data08.0m"),
        RefKind.BingoCard => ("a bingo card", "data09.0m"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
