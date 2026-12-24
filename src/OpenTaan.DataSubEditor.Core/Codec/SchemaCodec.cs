using System.Xml.Linq;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Codec;

/// <summary>The codec of every table whose records are just what its schema says.</summary>
internal sealed class SchemaCodec : ITableCodec
{
    public static SchemaCodec Instance { get; } = new();

    public RecordNode Decode(TableDef table, byte[] records)
    {
        var reader = new RecordReader(records);
        var root = new Decoder(reader).Body(table.Root);
        return reader.Remaining == 0 ? root : throw reader.Error($"{reader.Remaining} bytes follow the table");
    }

    public byte[] Encode(RecordNode root)
    {
        var writer = new RecordWriter();
        new Encoder(writer).Body(root);
        return writer.ToArray();
    }

    public IEnumerable<XElement> ToXml(RecordNode root) => new SchemaXmlWriter(root).Children(root);

    public RecordNode FromXml(TableDef table, XElement root) => new SchemaXmlReader().Root(table.Root, root);

    /// <summary>The fields of a record, one after another.</summary>
    internal static void ReadField(RecordReader reader, RecordNode node, FieldDef field) =>
        node.AddField(new RecordField(field, field.Read(reader)));

    internal static void WriteField(RecordWriter writer, RecordNode node, FieldDef field) =>
        field.Write(writer, node.GetValue(field.Name)
            ?? throw new InvalidOperationException($"{NodeLabels.Label(node)} has no {field.Name}."));

    /// <summary>The key a record is filed under: its own where the node has one, or its id.</summary>
    internal static void WriteMapKey(RecordWriter writer, RecordNode node)
    {
        if (node.Element!.MapKey is { } key)
        {
            key.Write(writer, node.Element.IdentityOf(node)!);
        }
    }

    private sealed class Decoder(RecordReader reader)
    {
        private readonly Dictionary<ushort, RecordNode?> _objects = [];
        private readonly Dictionary<ushort, RecordNode> _trees = [];

        public RecordNode Body(ElementDef element)
        {
            var node = new RecordNode(element);
            foreach (var part in element.Parts)
            {
                switch (part)
                {
                    case FieldPart { Field: var field }:
                        ReadField(reader, node, field);
                        break;
                    case InlinePart inline:
                        node.AddChild(Body(inline.Element));
                        break;
                    case RepeatPart repeat:
                        for (var i = 0; i < repeat.Count; i++)
                        {
                            node.AddChild(Place(repeat));
                        }

                        break;
                    case ListPart list:
                        for (var left = reader.ReadCount(smallestElement: 1); left > 0; left--)
                        {
                            node.AddChild(Entry(list));
                        }

                        break;
                    case OptionalPart optional:
                        if (Flag())
                        {
                            node.AddChild(Place(optional));
                        }

                        break;
                    case TreePart tree:
                        if (Flag())
                        {
                            node.AddChild(Tree(tree.Element));
                        }

                        break;
                    case PairedListsPart paired:
                        ReadPairs(node, paired.Element);
                        break;
                    case ConstantPart constant:
                        if (reader.ReadUInt16() != constant.First || reader.ReadUInt16() != constant.Second)
                        {
                            throw reader.Error("the table does not start as it should");
                        }

                        break;
                }
            }

            return node;
        }

        private RecordNode Entry(ListPart list)
        {
            var mapKey = list.Elements[0].MapKey;
            var key = mapKey?.Read(reader);
            var node = Place(list);
            if (key is not null && node.GetValue(node.Element!.IdField) != key)
            {
                node.InsertField(0, new RecordField(node.Element.MapKey!, key));
            }

            return node;
        }

        private RecordNode Place(ChildPart part)
        {
            if (part.Elements[0].ClassName is null)
            {
                return Body(part.Elements[0]);
            }

            var marker = reader.ReadUInt16();
            if (marker == ObjectMarkers.ObjectReadBefore)
            {
                var named = reader.ReadUInt16();
                return _objects.GetValueOrDefault(named) is { } before && part.Elements.Contains(before.Element)
                    ? before.CloneShared()
                    : throw reader.Error($"a reference names the object {named}, which is not one read before it");
            }

            if (marker != ObjectMarkers.NewObject)
            {
                throw reader.Error("an object does not start as one does");
            }

            var classId = reader.ReadUInt32();
            var element = part.Elements.FirstOrDefault(candidate => candidate.ClassId == classId)
                ?? throw reader.Error($"there is an object of the class 0x{classId:X8} where one of {string.Join(" or ", part.Elements)} goes");
            var key = reader.ReadUInt16();
            if (!_objects.TryAdd(key, null))
            {
                throw reader.Error($"two objects have the key {key}");
            }

            var node = Body(element);
            _objects[key] = node;
            return node;
        }

        private bool Flag() => reader.ReadByte() switch
        {
            0 => false,
            1 => true,
            var other => throw reader.Error($"the flag that says whether something follows it is {other}, not 0 or 1"),
        };

        private RecordNode Tree(ElementDef element)
        {
            var marker = reader.ReadUInt16();
            var key = reader.ReadUInt16();
            if (marker == ObjectMarkers.TreeReadBefore)
            {
                return _trees.TryGetValue(key, out var before)
                    ? before.CloneShared()
                    : throw reader.Error($"a reference names the tree {key}, which is not one read before it");
            }

            if (marker != ObjectMarkers.NewTree)
            {
                throw reader.Error("a data tree does not start as one does");
            }

            var node = new RecordNode(element);
            node.AddChild(FreeNode(depth: 1));
            return _trees.TryAdd(key, node) ? node : throw reader.Error($"two trees have the key {key}");
        }

        private RecordNode FreeNode(int depth)
        {
            if (depth > ObjectMarkers.DeepestTree)
            {
                throw reader.Error($"a data tree nests more than {ObjectMarkers.DeepestTree} deep");
            }

            var node = new RecordNode(reader.ReadText(), reader.ReadText());
            for (var left = reader.ReadCount(2 * sizeof(uint)); left > 0; left--)
            {
                node.AddField(new RecordField(reader.ReadText(), reader.ReadText()));
            }

            for (var left = reader.ReadCount(4 * sizeof(uint)); left > 0; left--)
            {
                node.AddChild(FreeNode(depth + 1));
            }

            return node;
        }

        // Where one list is shorter, its texts are read as empty: writing then makes them the same length.
        private void ReadPairs(RecordNode node, ElementDef element)
        {
            var lists = element.Fields.Select(_ =>
            {
                var texts = new string[reader.ReadCount(sizeof(uint))];
                for (var i = 0; i < texts.Length; i++)
                {
                    texts[i] = reader.ReadText();
                }

                return texts;
            }).ToArray();
            for (var i = 0; i < lists.Max(list => list.Length); i++)
            {
                var pair = new RecordNode(element);
                for (var f = 0; f < lists.Length; f++)
                {
                    pair.AddField(new RecordField(element.Fields[f], i < lists[f].Length ? lists[f][i] : string.Empty));
                }

                node.AddChild(pair);
            }
        }
    }

    private sealed class Encoder(RecordWriter writer)
    {
        private readonly SharedPlaces _objects = new();
        private readonly SharedPlaces _trees = new();

        public void Body(RecordNode node)
        {
            foreach (var part in node.Element!.Parts)
            {
                if (part is FieldPart { Field: var field })
                {
                    WriteField(writer, node, field);
                    continue;
                }

                if (part is ConstantPart constant)
                {
                    writer.WriteUInt16(constant.First);
                    writer.WriteUInt16(constant.Second);
                    continue;
                }

                var children = ChildrenOf(node, (ChildPart)part);
                switch (part)
                {
                    case InlinePart:
                        Body(children.Single());
                        break;
                    case RepeatPart repeat:
                        if (children.Count != repeat.Count)
                        {
                            throw new InvalidOperationException($"{NodeLabels.Label(node)} holds {children.Count} of {repeat.Element.Plural}, not {repeat.Count}.");
                        }

                        children.ForEach(Place);
                        break;
                    case ListPart:
                        writer.WriteCount(children.Count);
                        foreach (var child in children)
                        {
                            WriteMapKey(writer, child);
                            Place(child);
                        }

                        break;
                    case OptionalPart:
                        if (Flag(node, children))
                        {
                            Place(children[0]);
                        }

                        break;
                    case TreePart:
                        if (Flag(node, children))
                        {
                            Tree(children[0]);
                        }

                        break;
                    case PairedListsPart paired:
                        foreach (var column in paired.Element.Fields)
                        {
                            writer.WriteCount(children.Count);
                            children.ForEach(child => WriteField(writer, child, column));
                        }

                        break;
                }
            }
        }

        private bool Flag(RecordNode node, List<RecordNode> children)
        {
            if (children.Count > 1)
            {
                throw new InvalidOperationException($"{NodeLabels.Label(node)} holds {children.Count} of {children[0].Element!.Plural}, where it can hold one.");
            }

            writer.WriteByte((byte)children.Count);
            return children.Count == 1;
        }

        private void Place(RecordNode node)
        {
            if (node.Element!.ClassName is null)
            {
                Body(node);
            }
            else if (_objects.TryGetWritten(node, out var before))
            {
                ObjectMarkers.WriteReference(writer, before);
            }
            else
            {
                ObjectMarkers.WriteNew(writer, node.Element.ClassId, _objects.Add(node));
                Body(node);
            }
        }

        private void Tree(RecordNode node)
        {
            if (_trees.TryGetWritten(node, out var before))
            {
                writer.WriteUInt16(ObjectMarkers.TreeReadBefore);
                writer.WriteUInt16(ObjectMarkers.Key(before));
                return;
            }

            writer.WriteUInt16(ObjectMarkers.NewTree);
            writer.WriteUInt16(ObjectMarkers.Key(_trees.Add(node)));
            FreeNode(node.Children.Count == 1 ? node.Children[0]
                : throw new InvalidOperationException($"{NodeLabels.Path(node)} must hold one element, the root of the tree."));
        }

        private void FreeNode(RecordNode node)
        {
            writer.WriteText(node.Name);
            writer.WriteText(node.Text);
            writer.WriteCount(node.Fields.Count);
            foreach (var field in node.Fields)
            {
                writer.WriteText(field.Key);
                writer.WriteText(field.Value);
            }

            writer.WriteCount(node.Children.Count);
            foreach (var child in node.Children)
            {
                FreeNode(child);
            }
        }
    }

    internal static List<RecordNode> ChildrenOf(RecordNode node, ChildPart part)
    {
        var children = new List<RecordNode>();
        foreach (var child in node.Children)
        {
            if (child.Element is { } element && ReferenceEquals(node.Element!.PartFor(element), part))
            {
                children.Add(child);
            }
        }

        return children;
    }
}
