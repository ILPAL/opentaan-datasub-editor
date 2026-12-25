using System.Globalization;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;
using OpenTaan.DataSubEditor.Core.Schema.Tables;

namespace OpenTaan.DataSubEditor.Core.Editing;

/// <summary>Which records can be added, copied, moved and deleted, and the commands that do it.</summary>
public static class StructureEdits
{
    /// <summary>The kinds of record that can be added to a node now.</summary>
    public static IReadOnlyList<ElementDef> Addable(RecordNode node) =>
        node.Element is not { } element ? []
        :
        [
            .. element.ChildParts
                .Where(part => part is ListPart or PairedListsPart
                    || (part is OptionalPart or TreePart && node.Children.All(child => child.Element != part.Elements[0])))
                .SelectMany(part => part.Elements),
        ];

    /// <summary>Whether a node can be deleted. Sections and records that are always there cannot.</summary>
    public static bool CanDelete(RecordNode node) => node.Parent is { } parent
        && (parent.Element is not { } holder ? true
            : node.Element is { } element && holder.PartFor(element) is ListPart or PairedListsPart or OptionalPart or TreePart);

    /// <summary>Whether a node can be copied beside itself.</summary>
    public static bool CanDuplicate(RecordNode node) => node.Parent is { } parent
        && (parent.Element is not { } holder ? true
            : node.Element is { } element && holder.PartFor(element) is ListPart or PairedListsPart);

    /// <summary>A new record of a kind, or a new free-form node, ready to be put in <paramref name="parent"/>.</summary>
    public static InsertNodeCommand Add(RecordNode parent, ElementDef? kind, out RecordNode added)
    {
        if (kind is null)
        {
            added = new RecordNode("node");
            return new InsertNodeCommand(parent, added);
        }

        added = kind.CreateNode();
        if (kind == ItemSchema.Tree)
        {
            // A tree always has a root. The client looks for these names on the two kinds of item that have one.
            var costumed = parent.Element == ItemSchema.CostumeItem || parent.Element == ItemSchema.PartnerItem;
            added.AddChild(new RecordNode(costumed ? "costume" : "option"));
        }

        GiveFreeIds(parent, added);
        return new InsertNodeCommand(parent, added, IndexAfter(parent, kind));
    }

    /// <summary>A copy of a node, to go right after it, with an id of its own.</summary>
    public static InsertNodeCommand Duplicate(RecordNode node, out RecordNode copy)
    {
        copy = node.DeepClone();
        GiveFreeIds(node.Parent!, copy);
        return new InsertNodeCommand(node.Parent!, copy, node.IndexInParent + 1, $"Duplicate {NodeLabels.Label(node)}");
    }

    /// <summary>A command that moves a node up (-1) or down (+1) among those of its list, or null when it cannot.</summary>
    public static MoveNodeCommand? Shift(RecordNode node, int by)
    {
        if (node.Parent is not { } parent || !CanDuplicate(node))
        {
            return null;
        }

        var index = node.IndexInParent + by;
        return index >= 0 && index < parent.Children.Count && SameList(parent, node, parent.Children[index])
            ? new MoveNodeCommand(node, parent, index)
            : null;
    }

    /// <summary>
    /// A command that lists a stock in the shop with all its rows offered, or takes it off the list with none, as the
    /// client's own table has them; null when the node is not a stock.
    /// </summary>
    public static CompositeCommand? ToggleListed(RecordNode node)
    {
        if (IsListed(node) is not { } listed || node.Parent?.Parent is not { } root)
        {
            return null;
        }

        var target = root.Children.Single(section => section.Element == (listed ? ShopSchema.Unlisted : ShopSchema.Stocks));
        var mark = listed ? "0" : "1";
        return new CompositeCommand($"{(listed ? "Unlist" : "List")} {NodeLabels.Label(node)}",
        [
            new MoveNodeCommand(node, target, int.MaxValue),
            .. node.Children.SelectMany(row => new[] { row.FindField(ShopSchema.Offered)!, row.FindField(ShopSchema.OfferedMark)! })
                .Where(field => field.Value != mark)
                .Select(field => SetTextCommand.Value(field, mark)),
        ]);
    }

    /// <summary>Whether the shop shows a stock; null when the node is not a stock.</summary>
    public static bool? IsListed(RecordNode node) =>
        node.Element == ShopSchema.Stock ? node.Parent?.Element == ShopSchema.Stocks : null;

    private static bool SameList(RecordNode parent, RecordNode node, RecordNode other) =>
        parent.Element is not { } holder || (other.Element is { } element && holder.PartFor(element) == holder.PartFor(node.Element!));

    // After the last child of the same part, or of a part before it.
    private static int IndexAfter(RecordNode parent, ElementDef kind)
    {
        var parts = parent.Element!.ChildParts.ToList();
        var place = parts.IndexOf(parent.Element.PartFor(kind)!);
        var index = 0;
        for (var i = 0; i < parent.Children.Count; i++)
        {
            if (parts.IndexOf(parent.Element.PartFor(parent.Children[i].Element!)!) <= place)
            {
                index = i + 1;
            }
        }

        return index;
    }

    // An id already used would be refused, so a new record, and each new one inside it, gets the next free one.
    private static void GiveFreeIds(RecordNode parent, RecordNode added)
    {
        var table = parent.Root;
        var next = new Dictionary<object, uint>();
        foreach (var node in added.DescendantsAndSelf())
        {
            // Within a copied parent, ids that are only unique there stay what they were.
            if (node.Element is not { } element || element.Unique == UniqueScope.None || (element.Unique == UniqueScope.Parent && node != added))
            {
                continue;
            }

            var others = element.Unique == UniqueScope.Parent ? parent.Children : table.DescendantsAndSelf();
            var field = element.MapKey is { } key && node.FindField(key.Name) is { } keyField ? keyField : node.FindField(element.IdField!)!;
            if (field.Definition!.IsText)
            {
                field.Value = FreeText(others, element, field);
                continue;
            }

            var group = element.UniqueGroup;
            if (!next.TryGetValue(group, out var free))
            {
                free = NextNumber(others, element, field.Definition);
            }

            field.Value = field.Definition.Format(free);
            next[group] = free < field.Definition.Maximum ? free + 1 : free;
        }
    }

    private static uint NextNumber(IEnumerable<RecordNode> others, ElementDef element, FieldDef field)
    {
        var used = new HashSet<uint>();
        foreach (var node in others)
        {
            if (node.Element is { } other && other.UniqueGroup.Equals(element.UniqueGroup) && other.IdentityOf(node) is { } identity && field.TryParse(identity, out var bits))
            {
                used.Add(bits);
            }
        }

        var next = used.Count == 0 ? 1 : used.Max();
        if (used.Count != 0 && next < field.Maximum)
        {
            return next + 1;
        }

        // The largest is taken, so look for a gap.
        for (uint free = 1; free < field.Maximum; free++)
        {
            if (!used.Contains(free))
            {
                return free;
            }
        }

        return field.Maximum;
    }

    private static string FreeText(IEnumerable<RecordNode> others, ElementDef element, RecordField field)
    {
        var used = others.Where(node => node.Element == element).Select(node => element.IdentityOf(node)).ToHashSet();
        var stem = field.Value.Length == 0 ? "newText" : field.Value;
        for (var number = 1; ; number++)
        {
            var text = number == 1 && field.Value.Length == 0 ? stem : stem + number.ToString(CultureInfo.InvariantCulture);
            if (!used.Contains(text))
            {
                return text;
            }
        }
    }
}
