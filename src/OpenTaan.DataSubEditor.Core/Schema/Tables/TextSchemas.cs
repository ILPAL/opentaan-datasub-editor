using static OpenTaan.DataSubEditor.Core.Schema.Tables.FieldFactory;

namespace OpenTaan.DataSubEditor.Core.Schema.Tables;

/// <summary><c>data02.0m</c>: the client's messages.</summary>
internal static class StringSchema
{
    public static readonly ElementDef String = new(
        "String",
        "Text",
        Text("key", "Key", "The name the client asks for the text by. Renaming it makes the client show !sb(key) instead."),
        new FieldPart(new FieldDef("value", FieldType.Text, "Text", "What the client shows. It fills in %d and %s, so keep them, in the same order.") { IsFormat = true, IsMultiline = true }))
    {
        IdField = "key",
        TitleField = "value",
        Summary = ["value"],
        Unique = UniqueScope.Table,
    };

    public static readonly ElementDef Strings = new("Strings", "Texts", new ConstantPart(0x27AA, 0), new ListPart(String)) { IsSection = true };

    public static readonly TableDef Table = new()
    {
        FileName = "data02.0m",
        Title = "Texts",
        Description = "The client's messages and labels, by key.",
        Root = new ElementDef("StringTable", "Texts", new InlinePart(Strings)),
        Views = [String],
        Validate = TableRules.Strings,
    };
}

/// <summary><c>data03.0m</c>: the words the client's name and chat filter uses.</summary>
internal static class WordSchema
{
    public static readonly ElementDef Banned = new(
        "Word",
        "Word",
        Text("text", "Word", "A word the filter masks in chat and refuses in names."),
        Text("second", "Second text", "Stored beside the word. The client reads it but never uses it, and it is empty in the client's table."))
    {
        TitleField = "text",
        Summary = ["text"],
    };

    public static readonly ElementDef NameWord = new(
        "NameWord",
        "Name word",
        Text("text", "Word", "Used only when a new name is checked. The client's table has none."))
    {
        TitleField = "text",
        Summary = ["text"],
    };

    public static readonly ElementDef BannedWords = new("Banned", "Banned words", new PairedListsPart(Banned)) { IsSection = true };

    public static readonly ElementDef NameWords = new("Names", "Name words", new ListPart(NameWord)) { IsSection = true };

    public static readonly TableDef Table = new()
    {
        FileName = "data03.0m",
        Title = "Banned words",
        Description = "The words the client masks in chat and refuses in names.",
        Root = new ElementDef("WordTable", "Banned words", new InlinePart(BannedWords), new InlinePart(NameWords)),
        Views = [Banned, NameWord],
        Validate = TableRules.Words,
    };
}

/// <summary><c>data04.0m</c>: the colours items come in.</summary>
internal static class ColorSchema
{
    public static readonly ElementDef Color = new(
        "Color",
        "Colour",
        U16("id", "Colour id", "Items and bingo rewards name the colour by this id."),
        U8("field0A", "Kind", "Which colours of the shop it is among.", choices: [new("0", "Item colour"), new("1", "Skin colour")]),
        Text("name", "Name"),
        Text("resource", "Resource", "The name of the palette that colours a piece. The shop sorts by its first letter, one of r, o, y, g, b, d, v and a, and leaves out any other."),
        U8("field14", "Finish", "The tab of the shop's colours it is on. Keep it from 1 to 3 on item colours: the client does not check it.", initial: "1", choices: [new("1", "Plain"), new("2", "Mat"), new("3", "Glossy")]),
        U8("field15", "Premium only", "Whether the shop offers the colour for premium avatars only.", choices: YesNo))
    {
        MapKey = Key(FieldType.U16, "The table files the colour under this key instead of its id."),
        IdField = "id",
        TitleField = "name",
        Summary = ["name", "resource"],
        Unique = UniqueScope.Table,
        Provides = RefKind.Color,
    };

    public static readonly ElementDef Colors = new("Colors", "Colours", new ListPart(Color)) { IsSection = true };

    public static readonly TableDef Table = new()
    {
        FileName = "data04.0m",
        Title = "Colours",
        Description = "The colours items come in, by id.",
        Root = new ElementDef("ColorTable", "Colours", new InlinePart(Colors)),
        Views = [Color],
    };
}
