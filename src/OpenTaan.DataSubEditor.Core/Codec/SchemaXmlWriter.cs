using System.Xml;
using System.Xml.Linq;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Codec;

/// <summary>
/// The XML of a table whose records are just what its schema says. For the tables the OpenTaan server also converts,
/// it is the XML the server writes and reads.
/// </summary>
internal sealed class SchemaXmlWriter
{
    private readonly SharedPlaces _objects = new();
    private readonly SharedPlaces _trees = new();

    // The objects and trees a later element refers to, which therefore say their key.
    private readonly HashSet<RecordNode> _named = [];

    public SchemaXmlWriter(RecordNode root)
    {
        var shared = new Dictionary<int, List<RecordNode>>();
        foreach (var node in root.DescendantsAndSelf().Where(node => node.ShareId != 0))
        {
            if (!shared.TryGetValue(node.ShareId, out var written))
            {
                shared.Add(node.ShareId, written = []);
            }

            if (written.Find(before => before.ContentEquals(node)) is { } first)
            {
                _named.Add(first);
            }
            else
            {
                written.Add(node);
            }
        }
    }

    public IEnumerable<XElement> Children(RecordNode node)
    {
        foreach (var part in node.Element!.ChildParts)
        {
            foreach (var child in SchemaCodec.ChildrenOf(node, part))
            {
                yield return part is TreePart ? Tree(child) : Record(child);
            }
        }
    }

    private XElement Record(RecordNode node)
    {
        XAttribute? objectKey = null;
        if (node.Element!.ClassName is not null)
        {
            if (_objects.TryGetWritten(node, out var before))
            {
                return new XElement($"{node.Name}Ref", new XAttribute(XmlFields.ObjectKey, before));
            }

            var key = _objects.Add(node);
            objectKey = _named.Contains(node) ? new XAttribute(XmlFields.ObjectKey, key) : null;
        }

        var element = new XElement(node.Name);
        if (node.Element.MapKey is { } mapKey && node.FindField(mapKey.Name) is { } keyField)
        {
            element.Add(XmlFields.Write(keyField));
        }

        element.Add(objectKey);
        foreach (var field in node.Fields.Where(field => field.Definition != node.Element.MapKey))
        {
            element.Add(XmlFields.Write(field));
        }

        foreach (var child in Children(node))
        {
            element.Add(child);
        }

        return element;
    }

    private XElement Tree(RecordNode node)
    {
        if (_trees.TryGetWritten(node, out var before))
        {
            return new XElement($"{node.Name}Ref", new XAttribute(XmlFields.TreeKey, before));
        }

        var key = _trees.Add(node);
        return new XElement(
            node.Name,
            _named.Contains(node) ? new XAttribute(XmlFields.TreeKey, key) : null,
            node.Children.Select(Plain));
    }

    private static XElement Plain(RecordNode node)
    {
        if (NotPlain(node) is { } problem)
        {
            throw new InvalidOperationException($"{NodeLabels.Path(node)} cannot be written as XML: {problem}.");
        }

        return new XElement(
            node.Name,
            node.Fields.Select(field => new XAttribute(field.Key, field.Value)),
            node.Children.Count != 0 ? node.Children.Select(Plain) : node.Text.Length != 0 ? node.Text : null);
    }

    // What plain XML cannot say, or would not keep.
    private static string? NotPlain(RecordNode node)
    {
        if (!IsName(node.Name))
        {
            return $"\"{node.Name}\" is not an XML name";
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in node.Fields)
        {
            if (!IsName(field.Key) || field.Key == "xmlns")
            {
                return $"its attribute \"{field.Key}\" does not have an XML name";
            }

            if (!names.Add(field.Key))
            {
                return $"it has two attributes named {field.Key}";
            }
        }

        return node.Text.Length == 0 ? null
            : node.Children.Count != 0 ? "it has both text and children"
            : string.IsNullOrWhiteSpace(node.Text) ? "its text is only white space"
            : node.Text.Contains('\r') ? "its text holds a carriage return"
            : null;
    }

    private static bool IsName(string name) =>
        name.Length != 0 && XmlConvert.IsStartNCNameChar(name[0]) && name.All(XmlConvert.IsNCNameChar);
}
