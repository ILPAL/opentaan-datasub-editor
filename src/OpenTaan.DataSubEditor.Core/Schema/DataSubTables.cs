using OpenTaan.DataSubEditor.Core.Schema.Tables;

namespace OpenTaan.DataSubEditor.Core.Schema;

/// <summary>The ten tables of the client's <c>DataSub</c> folder.</summary>
public static class DataSubTables
{
    public static IReadOnlyList<TableDef> All { get; } =
    [
        ItemSchema.Table,
        ShopSchema.Table,
        StringSchema.Table,
        WordSchema.Table,
        ColorSchema.Table,
        WeaponSchema.Table,
        DropSchema.Table,
        MapSchema.Table,
        OptionSchema.Table,
        BingoSchema.Table,
    ];

    /// <summary>The table a file of this name holds in the client, or null.</summary>
    public static TableDef? ByFileName(string fileName) =>
        All.FirstOrDefault(table => string.Equals(table.FileName, fileName, StringComparison.OrdinalIgnoreCase));

    /// <summary>The table whose XML has this root, or null.</summary>
    public static TableDef? ByXmlRoot(string name) => All.FirstOrDefault(table => table.Root.Name == name);
}
