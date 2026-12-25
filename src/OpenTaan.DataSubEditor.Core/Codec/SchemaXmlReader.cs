using System.Xml.Linq;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;
using static OpenTaan.DataSubEditor.Core.Codec.XmlFields;

namespace OpenTaan.DataSubEditor.Core.Codec;

/// <summary>Reads what <see cref="SchemaXmlWriter"/> and the OpenTaan server write.</summary>
internal sealed class SchemaXmlReader
{
    private const string RefSuffix = "Ref";

    private readonly Dictionary<ushort, RecordNode> _objects = [];
    private readonly Dictionary<ushort, RecordNode> _trees = [];
    private int _objectCount;
    private int _treeCount;

    /// <summary>The whole table. The attributes of the root say how the file is wrapped, and are read elsewhere.</summary>
    public RecordNode Root(ElementDef definition, XElement element)
    {
        var node = new RecordNode(definition);
        ReadChildren(node, element);
        return node;
    }

    private RecordNode Record(ElementDef definition, XElement element)
    {
        var node = new RecordNode(definition);
        var names = definition.Fields.Select(field => field.Name).ToList();
        if (definition.MapKey is { } mapKey)
        {
            names.Add(mapKey.Name);
        }

        if (definition.ClassName is not null)
        {
            names.Add(ObjectKey);
            File(element, node, ObjectKey, _objects, ref _objectCount);
        }

        NoOthers(element, names);
        if (definition.MapKey is { } key && (definition.IdField is null ? Read(element, key) : ReadOptional(element, key)) is { } keyField
            && (definition.IdField is not { } idField || keyField.Value != element.Attribute(idField)?.Value))
        {
            node.AddField(keyField);
        }

        foreach (var field in definition.Fields)
        {
            node.AddField(Read(element, field));
        }

        ReadChildren(node, element);
        return node;
    }

    private void ReadChildren(RecordNode node, XElement element)
    {
        var definition = node.Element!;
        var parts = definition.ChildParts;
        var names = parts.SelectMany(part => part.Elements)
            .SelectMany(child => child.ClassName is null && !IsTree(definition, child) ? new[] { child.Name } : [child.Name, child.Name + RefSuffix])
            .ToArray();
        var next = 0;
        var held = new int[parts.Count];
        foreach (var child in Children(element, names))
        {
            var name = child.Name.LocalName;
            var index = parts.TakeWhile(part => !part.Elements.Any(kind => name == kind.Name || name == kind.Name + RefSuffix)).Count();
            if (index < next)
            {
                throw Refusal(child, $"{element.Name} holds {child.Name} after {parts[next].Elements[0]}, where it goes before");
            }

            next = index;
            held[index]++;
            node.AddChild(Child(parts[index], child));
        }

        for (var i = 0; i < parts.Count; i++)
        {
            var (least, most) = parts[i] switch
            {
                InlinePart => (1, 1),
                RepeatPart repeat => (repeat.Count, repeat.Count),
                OptionalPart or TreePart => (0, 1),
                _ => (0, int.MaxValue),
            };
            if (held[i] < least || held[i] > most)
            {
                throw Refusal(element, $"{element.Name} holds {held[i]} of {parts[i].Elements[0]}, where it holds {(held[i] < least ? least : most)}");
            }
        }
    }

    private RecordNode Child(ChildPart part, XElement element)
    {
        var name = element.Name.LocalName;
        if (part.Elements.FirstOrDefault(kind => kind.Name == name) is { } definition)
        {
            return part is TreePart ? Tree(definition, element) : Record(definition, element);
        }

        var keyName = part is TreePart ? TreeKey : ObjectKey;
        NoOthers(element, [keyName]);
        Children(element);
        return ReadKey(element, keyName) is { } key
            && (part is TreePart ? _trees : _objects).TryGetValue(key, out var before)
            && name == before.Name + RefSuffix
            ? before.CloneShared()
            : throw Refusal(element, $"{name} does not name an element before it");
    }

    private RecordNode Tree(ElementDef definition, XElement element)
    {
        NoOthers(element, [TreeKey]);
        var node = new RecordNode(definition);
        var roots = element.Elements().ToList();
        if (roots.Count != 1 || element.Nodes().Count() != 1)
        {
            throw Refusal(element, $"{element.Name} holds one element, the root of the tree");
        }

        node.AddChild(FreeNode(roots[0], depth: 1));
        File(element, node, TreeKey, _trees, ref _treeCount);
        return node;
    }

    private static RecordNode FreeNode(XElement element, int depth)
    {
        if (depth > ObjectMarkers.DeepestTree)
        {
            throw Refusal(element, $"a tree nests more than {ObjectMarkers.DeepestTree} deep");
        }

        if (element.Name.Namespace != XNamespace.None
            || element.Attributes().Any(attribute => attribute.IsNamespaceDeclaration || attribute.Name.Namespace != XNamespace.None))
        {
            throw Refusal(element, $"{element.Name.LocalName} uses an XML namespace, which a tree cannot hold");
        }

        var children = element.Elements().ToList();
        if (children.Count != 0 && element.Nodes().Any(content => content is XText))
        {
            throw Refusal(element, $"{element.Name} holds both text and elements, where it holds either");
        }

        var node = new RecordNode(element.Name.LocalName, children.Count == 0 ? element.Value : string.Empty);
        foreach (var attribute in element.Attributes())
        {
            node.AddField(new RecordField(attribute.Name.LocalName, attribute.Value));
        }

        foreach (var child in children)
        {
            node.AddChild(FreeNode(child, depth + 1));
        }

        return node;
    }

    private static bool IsTree(ElementDef parent, ElementDef child) => parent.PartFor(child) is TreePart;

    private static void File(XElement element, RecordNode node, string keyName, Dictionary<ushort, RecordNode> filed, ref int count)
    {
        var key = ReadKey(element, keyName) ?? ObjectMarkers.Key(count);
        count++;
        if (!filed.TryAdd(key, node))
        {
            throw Refusal(element, $"two elements have the {keyName} {key}");
        }
    }
}
