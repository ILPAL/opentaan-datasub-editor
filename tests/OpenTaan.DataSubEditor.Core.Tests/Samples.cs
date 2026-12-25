using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Tests;

/// <summary>Tables with invented values. Nothing in the tests comes from the client's own files.</summary>
internal static class Samples
{
    public static TheoryData<string> TableNames => [.. DataSubTables.All.Select(table => table.FileName)];

    public static TableDef Table(string fileName) => DataSubTables.ByFileName(fileName)!;

    /// <summary>A table that holds every kind of record its schema knows, each with a value in every field.</summary>
    public static RecordNode Full(TableDef table)
    {
        var root = table.Root.CreateNode();
        var number = 0;
        Grow(root, ref number);
        return root;
    }

    public static DataSubDocument Document(TableDef table, RecordNode? root = null, string? path = null) =>
        DataSubDocument.Decode(DataSubContainer.Wrap(table.Codec.Encode(root ?? Full(table)), DataSubWrapping.Stock), path ?? table.FileName);

    public static RecordNode Find(this DataSubDocument document, string element, string id) =>
        document.Root.DescendantsAndSelf().First(node => node.Name == element && node.Element!.IdentityOf(node) == id);

    public static RecordNode First(this DataSubDocument document, string element) =>
        document.Root.DescendantsAndSelf().First(node => node.Name == element);

    public static byte[] Records(this DataSubDocument document) => document.Table.Codec.Encode(document.Root);

    public static void Set(this DataSubDocument document, RecordNode node, string field, string value) =>
        document.Execute(SetTextCommand.Value(node.FindField(field)!, value));

    private static void Grow(RecordNode node, ref int number)
    {
        foreach (var field in node.Fields.Where(field => field.Definition is { } definition
            && definition.Name != node.Element!.IdField && definition != node.Element.MapKey && definition.Choices.Count == 0))
        {
            number++;
            field.Value = field.Definition!.Type switch
            {
                FieldType.Text => $"Mẫu 견본 <&\"> {number}{(field.Definition.IsMultiline ? "\r\nhai" : string.Empty)}",
                FieldType.F32 => $"{number}.25",
                FieldType.I32 => $"-{number}",
                FieldType.U8 => $"{number % 200}",
                _ => field.Definition.Format((uint)number),
            };
        }

        if (node.IsFreeForm)
        {
            node.AddField(new RecordField("exp", "1.5"));
            var child = node.AddChild(new RecordNode("child", "chữ"));
            child.AddField(new RecordField("a b".Replace(" ", "-", StringComparison.Ordinal), string.Empty));
            return;
        }

        foreach (var kind in StructureEdits.Addable(node))
        {
            StructureEdits.Add(node, kind, out _).Do();
            if (node.Element!.PartFor(kind) is ListPart or PairedListsPart)
            {
                StructureEdits.Add(node, kind, out _).Do();
            }
        }

        foreach (var child in node.Children)
        {
            Grow(child, ref number);
        }
    }
}

/// <summary>A folder that is removed again when the test ends.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("opentaan-datasub-").FullName;

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
