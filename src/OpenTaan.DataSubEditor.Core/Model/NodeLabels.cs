namespace OpenTaan.DataSubEditor.Core.Model;

/// <summary>How a node is named to the user.</summary>
public static class NodeLabels
{
    private const int LongestTitle = 60;

    /// <summary>The kind of record and what tells it from the others, such as <c>Stock 101</c>.</summary>
    public static string Label(RecordNode node)
    {
        if (node.Element is not { } element)
        {
            return node.Name.Length == 0 ? "(unnamed)" : node.Name;
        }

        if (element.IdentityOf(node) is { } identity)
        {
            return $"{element.Label} {OneLine(identity)}";
        }

        return element.IsRepeated && node.Parent is { } parent
            ? $"{element.Label} {Ordinal(parent, node)}"
            : element.Label;
    }

    /// <summary>The name a record goes by, such as the name of an item, or an empty text.</summary>
    public static string Title(RecordNode node) => OneLine(node.GetValue(node.Element?.TitleField) ?? string.Empty);

    /// <summary>The label and the title together.</summary>
    public static string Full(RecordNode node) => Title(node) is { Length: > 0 } title ? $"{Label(node)} · {title}" : Label(node);

    /// <summary>Where a node is, from below the root, such as <c>Stocks › Stock 101 › Row 770</c>.</summary>
    public static string Path(RecordNode node) =>
        node.Parent is null ? Label(node)
        : string.Join(" › ", node.Ancestors().Reverse().Skip(1).Append(node).Select(Label));

    /// <summary>A text on one line, cut when it is long.</summary>
    public static string OneLine(string text, int longest = LongestTitle)
    {
        var line = text.Replace("\r\n", " ↵ ", StringComparison.Ordinal).Replace('\n', '↵').Replace('\r', '↵');
        return line.Length <= longest ? line : string.Concat(line.AsSpan(0, longest - 1), "…");
    }

    private static int Ordinal(RecordNode parent, RecordNode node)
    {
        var ordinal = 0;
        foreach (var sibling in parent.Children)
        {
            if (sibling.Element == node.Element)
            {
                ordinal++;
            }

            if (ReferenceEquals(sibling, node))
            {
                break;
            }
        }

        return ordinal;
    }
}
