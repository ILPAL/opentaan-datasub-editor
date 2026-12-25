using System.Text.RegularExpressions;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Validation;

namespace OpenTaan.DataSubEditor.Core.Schema.Tables;

/// <summary>
/// Checks of single tables. Nearly all are warnings: each is something the client's own tables never do, or that cannot
/// be what was meant, and does not stop the file from being written. An error is what would make the client go wrong.
/// </summary>
internal static partial class TableRules
{
    /// <summary>The client keeps one list of weapons for each category, and does not check that there is one.</summary>
    private const int LastWeaponCategory = 3;

    private static readonly string[] ColorFields = ["field46", "field48", "field4A"];

    public static void Items(ValidationRun run)
    {
        foreach (var node in run.Root.DescendantsAndSelf())
        {
            if (node.FindField("field44") is { } count && Number(count) is { } said
                && ColorFields.Count(name => Number(node.FindField(name)) is not (0 or null)) is var held && said != held)
            {
                run.Warn($"Colour count is {said}, but the item has {held} colours", node, count);
            }
        }
    }

    public static void Shop(ValidationRun run)
    {
        foreach (var stock in run.All(ShopSchema.Stock))
        {
            if (stock.Parent?.Element == ShopSchema.Unlisted)
            {
                if (stock.Children.Count == 0)
                {
                    run.Warn("An unlisted stock without rows is not saved", stock);
                }
            }
            else if (stock.Children.All(row => Number(row.FindField(ShopSchema.Offered)) == 0))
            {
                run.Warn("The stock is listed but offers no row, so nobody can buy it", stock);
            }
        }

        foreach (var row in run.All(ShopSchema.Row))
        {
            if (Number(row.FindField("firstItemId")) == 0 && Number(row.FindField("secondItemId")) == 0
                && Number(row.FindField("bingoCardId")) == 0 && Number(row.FindField("givenGold")) == 0)
            {
                run.Warn("The row gives nothing: it has no item, no bingo card and no gold", row);
            }

            var (offered, mark) = (row.FindField(ShopSchema.Offered)!, row.FindField(ShopSchema.OfferedMark)!);
            if (Number(offered) is { } isOffered && Number(mark) is { } marked && (isOffered != 0) != (marked != 0))
            {
                run.Warn($"{mark.Label} is {marked}, but the row is {(isOffered != 0 ? "offered" : "not offered")}", row, mark);
            }
        }
    }

    public static void Strings(ValidationRun run)
    {
        HashSet<string>? keys = null;
        foreach (var node in run.All(StringSchema.String))
        {
            var value = node.FindField("value")!;
            if (!value.Value.Contains("#sb(", StringComparison.Ordinal))
            {
                continue;
            }

            keys ??= [.. run.All(StringSchema.String).Select(text => text.GetValue("key")!)];
            foreach (var missing in TextReference().Matches(value.Value).Select(match => match.Groups[1].Value).Where(key => !keys.Contains(key)))
            {
                run.Warn($"It shows the text \"{missing}\", which is not in the table", node, value);
            }
        }
    }

    public static void Words(ValidationRun run)
    {
        foreach (var word in run.All(WordSchema.Banned).Where(word => word.GetValue("text") is ""))
        {
            run.Warn("The word is empty", word, word.FindField("text"));
        }
    }

    public static void Weapons(ValidationRun run)
    {
        foreach (var weapon in run.All(WeaponSchema.Weapon))
        {
            if (weapon.FindField(WeaponSchema.Category) is { } category && Number(category) > LastWeaponCategory)
            {
                run.Error($"{category.Label} must be 0 to {LastWeaponCategory}: the client writes over other memory for a higher one", weapon, category);
            }

            InOrder(run, weapon, "optionGateMin", "optionGateMax");
            var missiles = weapon.Children.Where(child => child.Element == WeaponSchema.Missile).Select(missile => Number(missile.FindField("id"))).ToHashSet();
            foreach (var fire in weapon.Children.Where(child => child.Element == WeaponSchema.Shot).SelectMany(shot => shot.Children))
            {
                var missile = fire.FindField("missileTypeId")!;
                if (Number(missile) is { } id && !missiles.Contains(id))
                {
                    run.Warn($"The weapon has no missile type {id}", fire, missile);
                }
            }
        }
    }

    public static void Drops(ValidationRun run)
    {
        foreach (var drop in run.All(DropSchema.Drop))
        {
            InOrder(run, drop, "minQuality", "maxQuality");
        }
    }

    public static void Bingo(ValidationRun run)
    {
        foreach (var card in run.All(BingoSchema.Card))
        {
            var grid = card.FindField("gridSize")!;
            if (Number(grid) is not { } size)
            {
                continue;
            }

            var cells = Section(card, BingoSchema.Cells);
            var materials = Section(card, BingoSchema.Items).Select(material => Number(material.FindField("id"))).ToHashSet();
            if (cells.Count != size * size)
            {
                run.Warn($"A grid of {size} has {size * size} cells, and the card has {cells.Count}", card, grid);
            }

            if (card.FindField("requiredLines") is { } lines && Number(lines) is { } required && required > (2 * size) + 2)
            {
                run.Warn($"A grid of {size} has only {(2 * size) + 2} lines", card, lines);
            }

            foreach (var cell in cells)
            {
                if (cell.FindField("position") is { } position && Number(position) >= size * size)
                {
                    run.Warn($"The last position of a grid of {size} is {(size * size) - 1}", cell, position);
                }

                if (cell.FindField("objectiveId") is { } objective && Number(objective) is { } id && id != 0 && !materials.Contains(id))
                {
                    run.Warn($"The card has no material {id}", cell, objective);
                }
            }

            if (Section(card, BingoSchema.Rewards).Count == 0)
            {
                run.Warn("The card has no rewards", card);
            }
        }
    }

    private static IReadOnlyList<RecordNode> Section(RecordNode card, ElementDef section) => card.Children.Single(child => child.Element == section).Children;

    private static void InOrder(ValidationRun run, RecordNode node, string lowName, string highName)
    {
        var (low, high) = (node.FindField(lowName)!, node.FindField(highName)!);
        if (Number(low) is { } from && Number(high) is { } to && from > to)
        {
            run.Warn($"{low.Label} is {from}, more than {high.Label} ({to})", node, low);
        }
    }

    private static long? Number(RecordField? field) =>
        field?.Definition!.TryParse(field.Value, out var bits) == true
            ? field.Definition.Type == FieldType.I32 ? unchecked((int)bits) : bits
            : null;

    [GeneratedRegex(@"#sb\(([^)]*)\)")]
    private static partial Regex TextReference();
}
