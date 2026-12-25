using System.Xml.Linq;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;
using OpenTaan.DataSubEditor.Core.Schema.Tables;
using static OpenTaan.DataSubEditor.Core.Codec.XmlFields;

namespace OpenTaan.DataSubEditor.Core.Codec;

/// <summary>
/// The codec of the shop table, whose records link stocks and rows both ways.
/// </summary>
/// <remarks>
/// <para>
/// The records are two maps: the stocks the shop lists, each with the rows it offers, and then every row by its id. A
/// row also names its stock. A row its stock does not offer is only in the second map, and so is a stock the shop does
/// not list, which is written with the first of its rows.
/// </para>
/// <para>
/// The editor shows each row once, under its stock, with whether it is offered, and the stocks in two sections: listed
/// and unlisted. The second map is made again on writing, in the order it was read, with new rows after the others; so
/// a new row can never be missing from it. Records in which a stock offers the row of another are refused.
/// </para>
/// </remarks>
internal sealed class ShopCodec : ITableCodec
{
    private const string RowsElement = "Rows";
    private const string StockAttribute = "stock";
    private const string NotShown = "The shop table links its stocks and rows in a way this editor does not show";

    // The deepest the records may nest objects, and more than those of the client's table do.
    private const int DeepestObject = 32;

    private static readonly ElementDef Stock = ShopSchema.Stock;
    private static readonly ElementDef Row = ShopSchema.Row;
    private static readonly string StockRef = $"{Stock.Name}Ref";
    private static readonly string RowRef = $"{Row.Name}Ref";

    // Where, among a row's fields, the records name its stock: after its id.
    private static readonly FieldDef RowId = Row.Fields[0];
    private static readonly FieldDef[] RowRest = [.. Row.Fields.Skip(1)];

    public RecordNode Decode(TableDef table, byte[] records)
    {
        var reader = new RecordReader(records);
        var graph = new BinaryGraph(reader);
        var stocks = graph.Map(graph.Stock);
        var rows = graph.Map(graph.Row);
        return reader.Remaining == 0
            ? Arrange(table, stocks, rows)
            : throw reader.Error($"{reader.Remaining} bytes follow the table");
    }

    public byte[] Encode(RecordNode root)
    {
        var writer = new RecordWriter();
        var keys = new Dictionary<RecordNode, int>();
        var listed = ListedStocks(root);
        var rows = IndexedRows(root);

        writer.WriteCount(listed.Count);
        foreach (var stock in listed)
        {
            SchemaCodec.WriteMapKey(writer, stock);
            WriteStock(stock);
        }

        writer.WriteCount(rows.Count);
        foreach (var row in rows)
        {
            SchemaCodec.WriteMapKey(writer, row);
            WriteRow(row);
        }

        return writer.ToArray();

        bool WrittenBefore(RecordNode node)
        {
            if (keys.TryGetValue(node, out var before))
            {
                ObjectMarkers.WriteReference(writer, before);
                return true;
            }

            ObjectMarkers.WriteNew(writer, node.Element!.ClassId, keys.Count);
            keys.Add(node, keys.Count);
            return false;
        }

        void WriteStock(RecordNode stock)
        {
            if (WrittenBefore(stock))
            {
                return;
            }

            WriteFields(stock, Stock.Fields);
            var offered = OfferedRows(stock);
            writer.WriteCount(offered.Count);
            foreach (var row in offered)
            {
                WriteRow(row);
            }
        }

        void WriteRow(RecordNode row)
        {
            if (WrittenBefore(row))
            {
                return;
            }

            SchemaCodec.WriteField(writer, row, RowId);
            WriteStock(row.Parent!);
            WriteFields(row, RowRest);
        }

        void WriteFields(RecordNode node, IReadOnlyList<FieldDef> fields)
        {
            foreach (var field in fields)
            {
                SchemaCodec.WriteField(writer, node, field);
            }
        }
    }

    public IEnumerable<XElement> ToXml(RecordNode root)
    {
        var written = new HashSet<RecordNode>();
        yield return new XElement(ShopSchema.Stocks.Name, ListedStocks(root).Select(stock => StockElement(stock, keyed: true)));
        yield return new XElement(RowsElement, IndexedRows(root).Select(row => RowElement(row, holder: null, keyed: true)));

        XElement StockElement(RecordNode stock, bool keyed)
        {
            if (!written.Add(stock))
            {
                return new XElement(StockRef, Key(stock, keyed), Write(stock.FindField(ShopSchema.Id)!));
            }

            var element = new XElement(Stock.Name, Key(stock, keyed), Stock.Fields.Select(field => Write(stock.FindField(field.Name)!)));
            foreach (var row in OfferedRows(stock))
            {
                element.Add(RowElement(row, stock, keyed: false));
            }

            return element;
        }

        XElement RowElement(RecordNode row, RecordNode? holder, bool keyed)
        {
            var id = Write(row.FindField(ShopSchema.Id)!);
            if (!written.Add(row))
            {
                return new XElement(RowRef, Key(row, keyed), id);
            }

            var stock = row.Parent!;
            var stockWritten = written.Contains(stock);
            return new XElement(
                Row.Name,
                Key(row, keyed),
                id,
                stockWritten && stock != holder ? new XAttribute(StockAttribute, Write(stock.FindField(ShopSchema.Id)!).Value) : null,
                RowRest.Select(field => Write(row.FindField(field.Name)!)),
                stockWritten ? null : StockElement(stock, keyed: false));
        }

        // A map key is written only where the element is the map's own entry.
        static XAttribute? Key(RecordNode node, bool keyed) =>
            keyed && node.FindField(node.Element!.MapKey!.Name) is { } key ? Write(key) : null;
    }

    public RecordNode FromXml(TableDef table, XElement root)
    {
        var sections = Children(root, ShopSchema.Stocks.Name, RowsElement);
        if (!sections.Select(section => section.Name.LocalName).SequenceEqual([ShopSchema.Stocks.Name, RowsElement]))
        {
            throw Refusal(root, $"{root.Name} holds {ShopSchema.Stocks.Name} and then {RowsElement}, and nothing else");
        }

        sections.ForEach(section => NoOthers(section, []));
        var graph = new XmlGraph();
        var stocks = Children(sections[0], Stock.Name, StockRef).Select(element => (Key(element, Stock), graph.Stock(element, depth: 1))).ToList();
        var rows = Children(sections[1], Row.Name, RowRef).Select(element => (Key(element, Row), graph.Row(element, holder: null, depth: 1))).ToList();
        return Arrange(table, stocks, rows);

        static string Key(XElement element, ElementDef definition) =>
            (ReadOptional(element, definition.MapKey!) ?? Read(element, definition.Fields[0])).Value;
    }

    // ---- The tree from the graph, and back ---------------------------------------------------

    private static List<RecordNode> OfferedRows(RecordNode stock) =>
        [.. stock.Children.Where(row => row.FindField(ShopSchema.Offered) is { } offered && offered.Definition!.TryParse(offered.Value, out var bits) && bits != 0)];

    private static IReadOnlyList<RecordNode> ListedStocks(RecordNode root) =>
        root.Children.Single(section => section.Element == ShopSchema.Stocks).Children;

    private static List<RecordNode> IndexedRows(RecordNode root) =>
        [.. root.Children.SelectMany(section => section.Children).SelectMany(stock => stock.Children).OrderBy(row => row.IndexOrder ?? int.MaxValue)];

    private static RecordNode Arrange(TableDef table, List<(string Key, StockEntry Stock)> stocks, List<(string Key, RowEntry Row)> rows)
    {
        var listed = new RecordNode(ShopSchema.Stocks);
        var unlisted = new RecordNode(ShopSchema.Unlisted);
        var root = new RecordNode(table.Root);
        root.AddChild(listed);
        root.AddChild(unlisted);

        foreach (var (key, stock) in stocks)
        {
            if (stock.Node.Parent is not null)
            {
                throw new DataSubFormatException($"{NotShown}: the stock {stock.Node.GetValue(ShopSchema.Id)} is listed twice.");
            }

            Place(stock, listed, key);
        }

        var order = 0;
        foreach (var (key, row) in rows)
        {
            if (row.Stock.Node.Parent is null)
            {
                Place(row.Stock, unlisted, key: null);
            }

            if (row.Node.IndexOrder is not null)
            {
                throw new DataSubFormatException($"{NotShown}: the row {row.Node.GetValue(ShopSchema.Id)} is indexed twice.");
            }

            if (row.Node.Parent is null)
            {
                Offer(row, offered: false);
            }

            row.Node.IndexOrder = order++;
            SetKey(row.Node, key);
        }

        return root.Children.SelectMany(section => section.Children).SelectMany(stock => stock.Children).FirstOrDefault(row => row.IndexOrder is null) is { } missing
            ? throw new DataSubFormatException($"{NotShown}: the row {missing.GetValue(ShopSchema.Id)} is not in the index of rows.")
            : root;

        static void Offer(RowEntry row, bool offered)
        {
            row.Stock.Node.AddChild(row.Node);
            row.Node.AddField(new RecordField(Row.FindField(ShopSchema.Offered)!, offered ? "1" : "0"));
        }

        static void Place(StockEntry stock, RecordNode section, string? key)
        {
            section.AddChild(stock.Node);
            SetKey(stock.Node, key);
            foreach (var row in stock.Rows)
            {
                if (row.Stock != stock || row.Node.Parent is not null)
                {
                    throw new DataSubFormatException($"{NotShown}: the stock {stock.Node.GetValue(ShopSchema.Id)} offers the row {row.Node.GetValue(ShopSchema.Id)}, which is of another stock or is there twice.");
                }

                Offer(row, offered: true);
            }
        }

        static void SetKey(RecordNode node, string? key)
        {
            if (key is not null && key != node.GetValue(node.Element!.IdField))
            {
                node.InsertField(0, new RecordField(node.Element.MapKey!, key));
            }
        }
    }

    private sealed class StockEntry(RecordNode node)
    {
        public RecordNode Node { get; } = node;

        public List<RowEntry> Rows { get; } = [];
    }

    private sealed class RowEntry(RecordNode node)
    {
        public RecordNode Node { get; } = node;

        public StockEntry Stock { get; set; } = null!;
    }

    // ---- The graph from the records ----------------------------------------------------------

    private sealed class BinaryGraph(RecordReader reader)
    {
        private readonly Dictionary<ushort, object> _objects = [];
        private int _depth;

        public List<(string Key, T Entry)> Map<T>(Func<T> place)
        {
            var entries = new List<(string, T)>();
            for (var left = reader.ReadCount(sizeof(uint) + sizeof(uint)); left > 0; left--)
            {
                entries.Add((ShopCodec.Stock.MapKey!.Read(reader), place()));
            }

            return entries;
        }

        public StockEntry Stock() => Place(ShopCodec.Stock, () => new StockEntry(new RecordNode(ShopCodec.Stock)), stock =>
        {
            foreach (var field in ShopCodec.Stock.Fields)
            {
                SchemaCodec.ReadField(reader, stock.Node, field);
            }

            for (var left = reader.ReadCount(sizeof(uint)); left > 0; left--)
            {
                stock.Rows.Add(Row());
            }
        });

        public RowEntry Row() => Place(ShopCodec.Row, () => new RowEntry(new RecordNode(ShopCodec.Row)), row =>
        {
            SchemaCodec.ReadField(reader, row.Node, RowId);
            row.Stock = Stock();
            foreach (var field in RowRest)
            {
                SchemaCodec.ReadField(reader, row.Node, field);
            }
        });

        private T Place<T>(ElementDef element, Func<T> create, Action<T> read)
            where T : class
        {
            var marker = reader.ReadUInt16();
            if (marker == ObjectMarkers.ObjectReadBefore)
            {
                var named = reader.ReadUInt16();
                return _objects.GetValueOrDefault(named) as T
                    ?? throw reader.Error($"a reference names the object {named}, which is not a {element} read before it");
            }

            if (marker != ObjectMarkers.NewObject || reader.ReadUInt32() != element.ClassId)
            {
                throw reader.Error($"a {element} does not start as one does");
            }

            var key = reader.ReadUInt16();
            var entry = create();
            if (!_objects.TryAdd(key, entry))
            {
                throw reader.Error($"two objects have the key {key}");
            }

            if (++_depth > DeepestObject)
            {
                throw reader.Error($"objects nest more than {DeepestObject} deep");
            }

            read(entry);
            _depth--;
            return entry;
        }
    }

    // ---- The graph from the XML --------------------------------------------------------------

    private sealed class XmlGraph
    {
        private readonly Dictionary<string, StockEntry> _stocks = [];
        private readonly Dictionary<string, RowEntry> _rows = [];

        public StockEntry Stock(XElement element, int depth)
        {
            var id = Open(element, depth, ShopCodec.Stock, []);
            if (element.Name == StockRef)
            {
                return Earlier(element, _stocks, id.Value);
            }

            var stock = new StockEntry(new RecordNode(ShopCodec.Stock));
            File(element, _stocks, id.Value, stock);
            foreach (var field in ShopCodec.Stock.Fields)
            {
                stock.Node.AddField(Read(element, field));
            }

            stock.Rows.AddRange(Children(element, ShopCodec.Row.Name, RowRef).Select(row => Row(row, stock, depth + 1)));
            return stock;
        }

        public RowEntry Row(XElement element, StockEntry? holder, int depth)
        {
            var id = Open(element, depth, ShopCodec.Row, [StockAttribute]);
            if (element.Name == RowRef)
            {
                return Earlier(element, _rows, id.Value);
            }

            var row = new RowEntry(new RecordNode(ShopCodec.Row));
            File(element, _rows, id.Value, row);
            row.Stock = (element.Attribute(StockAttribute)?.Value, Children(element, ShopCodec.Stock.Name)) switch
            {
                ({ } named, []) => Earlier(element, _stocks, named),
                (null, [var written]) => Stock(written, depth + 1),
                (null, []) => holder ?? throw Refusal(element, $"{element.Name} is in no {ShopCodec.Stock}, so it names its {StockAttribute} or holds its {ShopCodec.Stock}"),
                _ => throw Refusal(element, $"{element.Name} names its {StockAttribute} or holds one {ShopCodec.Stock}, not both nor more"),
            };
            foreach (var field in ShopCodec.Row.Fields)
            {
                row.Node.AddField(Read(element, field));
            }

            return row;
        }

        private static RecordField Open(XElement element, int depth, ElementDef definition, string[] others)
        {
            if (depth > DeepestObject)
            {
                throw Refusal(element, $"its objects nest more than {DeepestObject} deep");
            }

            var isReference = element.Name != definition.Name;
            NoOthers(element, isReference
                ? [ShopSchema.Id, definition.MapKey!.Name]
                : [.. definition.Fields.Select(field => field.Name), definition.MapKey!.Name, ObjectKey, .. others]);
            if (isReference)
            {
                Children(element);
            }

            return Read(element, definition.Fields[0]);
        }

        private static T Earlier<T>(XElement element, Dictionary<string, T> filed, string id) =>
            filed.TryGetValue(id, out var entry) ? entry : throw Refusal(element, $"{element.Name} names {id}, which no element before it is");

        private static void File<T>(XElement element, Dictionary<string, T> filed, string id, T entry)
        {
            if (!filed.TryAdd(id, entry))
            {
                throw Refusal(element, $"a {element.Name} before this one has the id {id}");
            }
        }
    }
}
