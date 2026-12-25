using static OpenTaan.DataSubEditor.Core.Schema.Tables.FieldFactory;

namespace OpenTaan.DataSubEditor.Core.Schema.Tables;

/// <summary><c>data06.0m</c>: the items a match drops, and how likely each is.</summary>
internal static class DropSchema
{
    public static readonly ElementDef Item = new(
        "Item",
        "Game item",
        U16("itemId", "Game item id"),
        U16("field0A", "Effect", "What the item does to a shot. Extra shots also go by the item's id: 1 adds one and 2 adds two.", choices:
        [
            new("1", "Extra shots"),
            new("2", "Triple spread"),
            new("3", "More damage"),
            new("4", "Other weapon"),
            new("5", "Power or special shot"),
            new("6", "Guided"),
        ]),
        U16("field0C", "Group", "How many items of a group count for one shot: 3 of group 0, 1 of group 1, 4 of group 2, and 1 of groups 3, 4 and 5. Other groups are not safe.", choices:
        [
            new("0", "Extra shots"),
            new("1", "Spread"),
            new("2", "Damage"),
            new("3", "Other weapon"),
            new("4", "Power or special shot"),
            new("5", "Guided"),
        ]),
        U32("field10", "Order", "Which items count first when a group has too many: the lowest numbers do."),
        Text("field14", "Resource", "The name of the item's resource."),
        U32("field18", hint: $"{Unused} How many shots an item adds is fixed in its code."),
        U32("field1C", "Weapon", "The id of the weapon in data05.0m that effect 4 fires with. The client uses it for no other effect."))
    {
        ClassName = "GameItemDef",
        MapKey = Key(FieldType.U16, "The table files the item under this key instead of its id."),
        IdField = "itemId",
        TitleField = "field14",
        Summary = ["field14"],
        Unique = UniqueScope.Table,
        Provides = RefKind.GameItem,
        Hint = "An item used during a match.",
    };

    public static readonly ElementDef Drop = new(
        "Drop",
        "Drop",
        Ref("itemId", FieldType.U16, RefKind.GameItem, "Game item", "The game item that drops."),
        I32("minQuality", "Quality from", "The lowest drop quality it drops at."),
        I32("maxQuality", "Quality to", "The highest drop quality it drops at.", initial: "100"),
        I32("weightAtMin", "Weight at lowest", "How likely it is at the lowest quality, against the other drops."),
        I32("weightAtMax", "Weight at highest", "How likely it is at the highest quality, against the other drops."))
    {
        Summary = ["itemId", "minQuality", "maxQuality", "weightAtMin", "weightAtMax"],
    };

    public static readonly ElementDef Items = new("Items", "Game items", new ListPart(Item)) { IsSection = true };

    public static readonly ElementDef Drops = new("Drops", "Drops", new ListPart(Drop)) { IsSection = true };

    public static readonly TableDef Table = new()
    {
        FileName = "data06.0m",
        IsReadByServer = true,
        Title = "Game items",
        Description = "The items used in a match, and how likely each one drops.",
        Root = new ElementDef("ItemDropTable", "Game items", new InlinePart(Items), new InlinePart(Drops)),
        Views = [Drop, Item],
        Validate = TableRules.Drops,
    };
}

/// <summary><c>data07.0m</c>: the maps.</summary>
internal static class MapSchema
{
    private const int ChannelModes = 10;

    public static readonly ElementDef Map = new(
        "Map",
        "Map",
        [
            U16("id", "Map id"),
            Text("name", "Name", "The name the map list shows."),
            Text("resource", "Resource", "The name of the map's archive."),
            Text("itemBoxSkin", "Item box skin", "How the item boxes look on the map."),
            U8("type", "Type", "Hidden maps load but are never listed.", choices: [new("0", "Normal"), new("1", "Random"), new("2", "Hidden")]),
            U8("hot", "Hot map", "Whether the \"hot\" random entry includes it.", choices: YesNo),
            U8("drop", "Drop map", "Whether the \"drop\" random entry includes it.", choices: YesNo),
            U8("power", "Power map", "Whether the \"power\" random entry includes it.", choices: YesNo),
            LongText("description1", "Description"),
            LongText("description2", "Second description"),
            U8("field30", "Badge", "The badge on the map's picture. Any other number shows a wrong part of the badge's picture.", choices:
            [
                new("0", "None"),
                new("5", "1 star"),
                new("10", "2 stars"),
                new("15", "3 stars"),
                new("20", "4 stars"),
                new("110", "Plus, first"),
                new("120", "Plus, second"),
            ]),
            .. Enumerable.Range(0, ChannelModes).Select(mode => U8(
                $"mode{mode}",
                $"Mode {mode}",
                $"Whether rooms of a channel of mode {mode} can pick the map.",
                choices: YesNo)),
        ])
    {
        ClassName = "MapInfo",
        MapKey = Key(FieldType.U16, "The table files the map under this key instead of its id."),
        IdField = "id",
        TitleField = "name",
        Summary = ["name", "resource", "type"],
        Unique = UniqueScope.Table,
    };

    public static readonly ElementDef Maps = new("Maps", "Maps", new ListPart(Map)) { IsSection = true };

    public static readonly TableDef Table = new()
    {
        FileName = "data07.0m",
        Title = "Maps",
        Description = "The maps, and which channel modes can pick them.",
        Root = new ElementDef("MapTable", "Maps", new InlinePart(Maps)),
        Views = [Map],
    };
}

/// <summary><c>data08.0m</c>: what item options are called and the ranges they roll in.</summary>
internal static class OptionSchema
{
    public static readonly ElementDef Option = new(
        "Option",
        "Option type",
        U8("type", "Option type"),
        new FieldPart(new FieldDef("text", FieldType.Text, "Text", "What the client shows. It fills the option's value in, so keep the part that starts with %.") { IsFormat = true }),
        U8("decimals", "Decimals", "How many decimals the value has: 0, or 2 for small fractions."),
        F32("rangeMin", "Weakest", "The weakest value the option takes. 3.4028235E+38 means no limit.", initial: "3.4028235E+38"),
        F32("rangeMax", "Strongest", "The strongest value the option takes. 3.4028235E+38 means no limit.", initial: "3.4028235E+38"))
    {
        ClassName = "ItemOptionDef",
        MapKey = Key(FieldType.U8, "The table files the option under this key instead of its type."),
        IdField = "type",
        TitleField = "text",
        Summary = ["text", "rangeMin", "rangeMax"],
        Unique = UniqueScope.Table,
        Provides = RefKind.OptionType,
    };

    public static readonly ElementDef Range = new(
        "Entry",
        "Option range",
        Ref("type", FieldType.U8, RefKind.OptionType, "Option type"),
        F32("from", "From", "Its value at its weakest."),
        F32("to", "To", "Its value at its strongest."))
    {
        Summary = ["type", "from", "to"],
    };

    public static readonly ElementDef Group = new("Group", "Option group", new ListPart(Range))
    {
        ClassName = "ItemOptionGroupDef",
        MapKey = Key(FieldType.U32, "The id of the group."),
        Unique = UniqueScope.Table,
        Hint = "Options that go together, with the range of each.",
    };

    public static readonly ElementDef Ability = new(
        "Ability",
        "Ability",
        Ref("type", FieldType.U8, RefKind.OptionType, "Option type"),
        U8("field09", "Bonus option", $"{Unused} It writes 0 for option types under 100 and 1 for the rest.", choices: YesNo),
        F32("value", "Value"))
    {
        ClassName = "IoAbility",
        Summary = ["type", "value"],
    };

    public static readonly ElementDef Set = new("Set", "Option set", new ListPart(Ability))
    {
        ClassName = "OptionList",
        MapKey = Key(FieldType.U8, "The id of the set."),
        Unique = UniqueScope.Table,
        Hint = "Options with fixed values.",
    };

    public static readonly ElementDef Options = new("Options", "Option types", new ListPart(Option)) { IsSection = true };

    public static readonly ElementDef Groups = new("Groups", "Option groups", new ListPart(Group)) { IsSection = true };

    public static readonly ElementDef Sets = new("Sets", "Option sets", new ListPart(Set)) { IsSection = true };

    public static readonly TableDef Table = new()
    {
        FileName = "data08.0m",
        Title = "Item options",
        Description = "What the options of items are called, and the values they take.",
        Root = new ElementDef("OptionTable", "Item options", new InlinePart(Options), new InlinePart(Groups), new InlinePart(Sets)),
        Views = [Option, Range, Ability],
    };
}

/// <summary><c>data09.0m</c>: the bingo cards.</summary>
internal static class BingoSchema
{
    public static readonly ElementDef Item = new(
        "Item",
        "Material",
        U32("id", "Material id", "The cell that takes the material names it by this id."),
        Ref("itemId", FieldType.U32, RefKind.Item, "Item"),
        U16("quantity", "Quantity", initial: "1"),
        Text("text", "Text", "Empty in the client's table."))
    {
        ClassName = "BingoItemDef",
        IdField = "id",
        Summary = ["itemId", "quantity"],
        Unique = UniqueScope.Parent,
        Hint = "What a cell of the card takes.",
    };

    public static readonly ElementDef Cell = new(
        "Cell",
        "Cell",
        U8("position", "Position", "Where the cell is, row by row, from 0."),
        U8("kind", "Kind", choices: [new("0", "Material"), new("1", "Free"), new("2", "Ring")]),
        U32("objectiveId", "Material id", "The id of a material of this card, or 0 for a free cell."),
        Ref("materialItemId", FieldType.U32, RefKind.Item, "Item", "The item that fills the cell, or 0 for a free cell."),
        U8("required", "Required", "How many of the item fill it.", initial: "1"))
    {
        ClassName = "BingoCellDef",
        IdField = "position",
        Summary = ["kind", "materialItemId", "required"],
        Unique = UniqueScope.Parent,
    };

    public static readonly ElementDef Reward = new(
        "Reward",
        "Reward",
        U8("kind", "Kind", "What the reward gives.", initial: "1", choices: [new("1", "Item"), new("2", "Gold"), new("3", "Experience")]),
        new FieldPart(new FieldDef("itemIdOrAmount", FieldType.U32, "Item or amount", "The item it gives, or how much gold or experience.")
        {
            Reference = RefKind.Item,
            ReferenceWhen = reward => reward.GetValue("kind") == "1",
        }),
        U32("weight", "Weight", "How likely it is, against the other rewards of the card.", initial: "1"),
        U32("quantity", "Quantity", "How many of the item it gives.", initial: "1"),
        Ref("variant1", FieldType.U32, RefKind.Color, "Colour 1", "An id of data04.0m, or 0. 4294967295 is no colour: the client finds none and draws the default one."),
        Ref("variant2", FieldType.U32, RefKind.Color, "Colour 2", "An id of data04.0m, or 0."),
        Ref("variant3", FieldType.U32, RefKind.Color, "Colour 3", "An id of data04.0m, or 0."),
        U16("days", "Days", "The days the item lasts, or 0."),
        new FieldPart(new FieldDef("expires", FieldType.U32, "Expires", "When the item expires, packed the way the client packs a date and time.") { IsHex = true, Default = "0x5451FFFF" }))
    {
        ClassName = "BingoRewardDef",
        Summary = ["itemIdOrAmount", "quantity", "weight", "days"],
        Hint = "Completing the card gives one of its rewards.",
    };

    public static readonly ElementDef Items = new("Items", "Materials", new ListPart(Item)) { IsSection = true };

    public static readonly ElementDef Cells = new("Cells", "Cells", new ListPart(Cell)) { IsSection = true };

    public static readonly ElementDef Rewards = new("Rewards", "Rewards", new ListPart(Reward)) { IsSection = true };

    public static readonly ElementDef Card = new(
        "Card",
        "Bingo card",
        U32("id", "Card id", "A shop row that sells the card names it by this id."),
        Text("title", "Title"),
        U8("field10", hint: $"{Unused} It is 1 on every card of the client's table.", initial: "1"),
        U8("gridSize", "Grid size", "How many cells wide and high the card is.", initial: "3"),
        U8("requiredLines", "Required lines", "How many full lines complete it.", initial: "1"),
        Text("texture", "Picture", "The name of its picture."),
        U8("field18", "Gender", "Whose shop lists the card.", choices: Genders),
        new InlinePart(Items),
        new InlinePart(Cells),
        new InlinePart(Rewards))
    {
        ClassName = "BingoCardDef",
        MapKey = Key(FieldType.U32, "The table files the card under this key instead of its id."),
        IdField = "id",
        TitleField = "title",
        Summary = ["title", "gridSize", "requiredLines"],
        Unique = UniqueScope.Table,
        Provides = RefKind.BingoCard,
    };

    public static readonly ElementDef Cards = new("Cards", "Bingo cards", new ListPart(Card)) { IsSection = true };

    public static readonly TableDef Table = new()
    {
        FileName = "data09.0m",
        IsReadByServer = true,
        Title = "Bingo cards",
        Description = "The bingo cards: their cells, materials and rewards.",
        Root = new ElementDef("BingoCardTable", "Bingo cards", new InlinePart(Cards)),
        Views = [Card, Reward, Cell, Item],
        Validate = TableRules.Bingo,
    };
}
