using OpenTaan.DataSubEditor.Core.Codec;
using static OpenTaan.DataSubEditor.Core.Schema.Tables.FieldFactory;

namespace OpenTaan.DataSubEditor.Core.Schema.Tables;

/// <summary><c>data01.0m</c>: what the shop sells and for how much.</summary>
internal static class ShopSchema
{
    public const string Id = "id";
    public const string Offered = "offered";
    public const string OfferedMark = "field38";

    public static readonly ElementDef Row = new(
        "Row",
        "Row",
        U32(Id, "Row id", "A buy request names the row by this id."),
        Ref("firstItemId", FieldType.U32, RefKind.Item, "Item", "The item the row sells, or 0."),
        U16("firstQuantity", "Quantity", "How many of the item it gives.", initial: "1"),
        U16("firstDays", "Days", "The days the item lasts, or 0 when it never expires."),
        Ref("secondItemId", FieldType.U32, RefKind.Item, "Second item", "An item it gives as well, or 0."),
        U16("secondQuantity", "Second quantity", "How many of the second item it gives."),
        U16("secondDays", "Second days", "The days the second item lasts, or 0 when it never expires."),
        Ref("bingoCardId", FieldType.U32, RefKind.BingoCard, "Bingo card", "The bingo card it sells, or 0."),
        U32("givenGold", "Given gold", "Gold the buyer gets at once. In the client's table only cash rows give any."),
        U8("currency", "Currency", "What the row is paid in.", choices: [new("0", "Gold"), new("1", "Cash"), new("2", "League money")]),
        U32("price", "Price"),
        U8("field30", hint: $"{Unused} Its values look like leftover memory."),
        Text("field34", "Product code", "The code of the product at the old payment service. Gold rows have none."),
        U8(OfferedMark, "On sale", "Whether the client counts the row as on sale when it buys what the character in the shop wears. In the client's table it is 1 on every offered row and 0 on the rest, so change it together with Offered.", initial: "1", choices: YesNo),
        new EditorFieldPart(new FieldDef(Offered, FieldType.U8, "Offered", "Whether the stock offers the row. One that is not offered stays in the table for what was bought with it before.")
        {
            Choices = YesNo,
            Default = "1",
        }))
    {
        ClassName = "StockInst",
        MapKey = Key(FieldType.U32, "The index files the row under this key instead of its id."),
        IdField = Id,
        Summary = ["firstItemId", "firstDays", "price", "currency"],
        Unique = UniqueScope.Table,
        Hint = "One way to buy the stock: an item for some days at a price.",
    };

    public static readonly ElementDef Stock = new(
        "Stock",
        "Stock",
        U32(Id, "Stock id"),
        U16("field18", "Kind", "The client only looks for 11, a bingo card: it has its own picture and cannot be a gift.", initial: "10", choices: [new("1", "Other item"), new("10", "Worn item"), new("11", "Bingo card")]),
        Text("field1C", "Name", "The name the shop shows."),
        Text("field20", "Resource", "The name of its picture, for a stock that has one of its own."),
        LongText("field24", "Description", "What the shop says about it."),
        U16("minimumLevel", "Minimum level", "The lowest level a character may buy it at.", initial: "1"),
        U8("field2A", "Marks", "The marks the shop shows. Add them up for more than one: 3 is new and hot. New, hot and event stocks are on the front page. Event and PC room stocks cannot be gifts.", choices:
        [
            new("0", "None"),
            new("1", "New"),
            new("2", "Hot"),
            new("8", "Event"),
            new("16", "PC room only"),
        ]),
        new ListPart(Row))
    {
        ClassName = "StockDef",
        MapKey = Key(FieldType.U32, "The shop files the stock under this key instead of its id."),
        IdField = Id,
        TitleField = "field1C",
        Summary = ["field1C", "minimumLevel"],
        Unique = UniqueScope.Table,
        Hint = "Something the shop lists, with a row for each way to buy it.",
    };

    public static readonly ElementDef Stocks = new("Stocks", "Listed stocks", new ListPart(Stock))
    {
        IsSection = true,
        Hint = "The stocks the shop shows.",
    };

    public static readonly ElementDef Unlisted = new("Unlisted", "Unlisted stocks", new ListPart(Stock))
    {
        IsSection = true,
        Hint = "Stocks that are in the table but which the shop does not show.",
    };

    public static readonly TableDef Table = new()
    {
        FileName = "data01.0m",
        IsReadByServer = true,
        Title = "Shop",
        Description = "What the shop sells: stocks, their rows, and prices.",
        Root = new ElementDef("ShopTable", "Shop", new InlinePart(Stocks), new InlinePart(Unlisted)),
        Views = [Row, Stock],
        Codec = new ShopCodec(),
        Validate = TableRules.Shop,
    };
}
