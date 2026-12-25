using static OpenTaan.DataSubEditor.Core.Schema.Tables.FieldFactory;

namespace OpenTaan.DataSubEditor.Core.Schema.Tables;

/// <summary><c>data00.0m</c>: every item, with its options, its bonuses and the pieces of its costume.</summary>
internal static class ItemSchema
{
    /// <summary>What an item is. Pieces of a costume use the same numbers for the part they dress.</summary>
    public static readonly IReadOnlyList<Choice> Types =
    [
        new("10", "Skin"),
        new("11", "Hair"),
        new("12", "Hat"),
        new("13", "Eyes"),
        new("14", "Glasses"),
        new("15", "Mouth"),
        new("16", "Earring"),
        new("17", "Face accessory"),
        new("18", "Clothes"),
        new("21", "Back effect"),
        new("22", "Costume"),
        new("23", "Necklace"),
        new("24", "Bracelet"),
        new("25", "Ring"),
        new("26", "Partner"),
        new("27", "Letter"),
        new("28", "Bingo material"),
        new("40", "Rename card"),
        new("41", "Soul point card"),
        new("50", "Lottery ticket"),
    ];

    public static readonly ElementDef Entry = new(
        "Entry",
        "Option",
        Ref("field00", FieldType.U8, RefKind.OptionType, "Option type", "What the option changes. The types are in data08.0m."),
        new FieldPart(new FieldDef("field04", FieldType.F32, "From", "Its value at its weakest.") { BitsInXml = true }),
        new FieldPart(new FieldDef("field08", FieldType.F32, "To", "Its value at its strongest.") { BitsInXml = true }))
    {
        Summary = ["field00", "field04", "field08"],
    };

    public static readonly ElementDef OptionGroup = new("OptionGroup", "Option group", new ListPart(Entry))
    {
        ClassName = "ItemOptionGroupDef",
        Hint = "Options the item gives. Each option gets a value between its two ends.",
    };

    public static readonly ElementDef Costume = new(
        "Costume",
        "Costume piece",
        U8("field08", "Part", "The part of the character the piece dresses.", choices: Types),
        Text("field0C", "Resource", "The name of the resource the piece is drawn with."),
        Text("field10", "Colour resource 1", "The colour of the piece, by its resource name in data04.0m."),
        Text("field14", "Colour resource 2", "The second colour of the piece."),
        Text("field18", "Colour resource 3", "The third colour of the piece."))
    {
        ClassName = "ItemCostumeData",
        TitleField = "field0C",
        Summary = ["field08", "field0C"],
    };

    public static readonly ElementDef Tree = new("Tree", "Data tree")
    {
        Hint = "Free-form data the client reads by name, such as the experience and gold bonuses of an item.",
    };

    private static readonly IReadOnlyList<Choice> Categories =
    [
        new("0", "Not worn"),
        new("1", "Normal avatar"),
        new("2", "Premium avatar"),
        new("3", "Accessory"),
        new("4", "Default avatar"),
    ];

    private static readonly Part[] ItemParts =
    [
        U32("id", "Item id"),
        Text("name", "Name", "The name the client shows. Some items have none."),
        U8("field10", "Category", "Whether the item is worn, and as what. Wearing enough pieces of category 1 or 2 also gives option set 1 or 2 of data08.0m.", choices: Categories),
        U16("type", "Type", "What kind of item it is. The client decides by it what the item does.", choices: Types),
        U32("field14", hint: Unused),
        U32("field18", "Selling price", "The gold the client says a character gets for selling the item, when it never expires."),
        U16("field1C", hint: $"{Unused} It is 5000 on bingo materials and 1 on everything else, so it may be the most one slot holds.", initial: "1"),
        U8("field1E", hint: $"{Unused} Its values look like leftover memory."),
        U8("field1F", "Gender", "Who can wear the item.", choices: Genders),
        Text("field20", "Resource", "The name of the resource the item is drawn with."),
        LongText("field30", "Description", "What the client says about the item."),
        U32("soulPoints", "Soul points", "The soul points using the item adds."),
        U32("field28", hint: Unused),
        Text("field2C", hint: Unused),
        new ListPart(OptionGroup),
        new TreePart(Tree),
    ];

    private static readonly Part[] WornParts =
    [
        .. ItemParts,
        U8("field44", "Colour count", "How many of the colours below the item has."),
        Ref("field46", FieldType.U16, RefKind.Color, "Colour 1", "An id of data04.0m, or 0."),
        Ref("field48", FieldType.U16, RefKind.Color, "Colour 2", "An id of data04.0m, or 0."),
        Ref("field4A", FieldType.U16, RefKind.Color, "Colour 3", "An id of data04.0m, or 0."),
    ];

    public static readonly ElementDef Item = Kind("ItemDef", "Item", "An item that is not worn.", ItemParts);

    public static readonly ElementDef WornItem = Kind("ItemDefPart", "Worn item", "An item a character wears.", WornParts);

    public static readonly ElementDef CostumeItem = Kind("ItemDefCostume", "Costume", "A whole costume, with its pieces.", [.. WornParts, new ListPart(Costume)]);

    public static readonly ElementDef PartnerItem = Kind("ItemDefPartner", "Partner", "A partner, with the pieces of its costume.", [.. WornParts, new ListPart(Costume)]);

    public static readonly ElementDef Items = new("Items", "Items", new ListPart(WornItem, Item, CostumeItem, PartnerItem)) { IsSection = true };

    public static readonly TableDef Table = new()
    {
        FileName = "data00.0m",
        IsReadByServer = true,
        Title = "Items",
        Description = "Every item of the game: names, descriptions, options and costume pieces.",
        Root = new ElementDef("ItemDefTable", "Items", new InlinePart(Items)),
        Views = [WornItem, Item, CostumeItem, PartnerItem, Entry, Costume],
        Validate = TableRules.Items,
    };

    private static ElementDef Kind(string className, string label, string hint, Part[] parts) => new(className, label, parts)
    {
        ClassName = className,
        Hint = hint,
        MapKey = Key(FieldType.U32, "The table files the item under this key instead of its id."),
        IdField = "id",
        TitleField = "name",
        Summary = ["name", "type", "field20"],
        Unique = UniqueScope.Table,
        Provides = RefKind.Item,
    };
}
