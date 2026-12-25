using OpenTaan.DataSubEditor.Core.Codec;
using OpenTaan.DataSubEditor.Core.Validation;

namespace OpenTaan.DataSubEditor.Core.Schema;

/// <summary>One of the client's ten DataSub tables.</summary>
public sealed class TableDef
{
    /// <summary>The name the client gives the file, such as <c>data01.0m</c>.</summary>
    public required string FileName { get; init; }

    /// <summary>What the table holds, in a word or two.</summary>
    public required string Title { get; init; }

    public required string Description { get; init; }

    /// <summary>The root of the tree; its name is the root of the XML.</summary>
    public required ElementDef Root { get; init; }

    /// <summary>The kinds of record the table view offers, the first being the one it starts on.</summary>
    public required IReadOnlyList<ElementDef> Views { get; init; }

    /// <summary>
    /// Whether the OpenTaan server reads the table as well, from a copy of its own. That copy must be the same, or the
    /// client shows one thing and the server does another.
    /// </summary>
    public bool IsReadByServer { get; init; }

    internal ITableCodec Codec { get; init; } = SchemaCodec.Instance;

    /// <summary>Checks of this table beyond those its schema implies.</summary>
    internal Action<ValidationRun>? Validate { get; init; }

    public override string ToString() => $"{FileName} ({Title})";
}
