using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Core.Editing;

/// <summary>Finds and replaces text in a table's values, and in the tags and attribute names of its free-form nodes.</summary>
public static class TreeSearch
{
    public static bool Matches(RecordNode node, string query, StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        if (node.IsFreeForm && (node.Name.Contains(query, comparison) || node.Text.Contains(query, comparison)))
        {
            return true;
        }

        foreach (var field in node.Fields)
        {
            if (field.Value.Contains(query, comparison) || (field.Definition is null && field.Key.Contains(query, comparison)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The nodes that hold <paramref name="query"/>, in document order.</summary>
    public static IReadOnlyList<RecordNode> Find(RecordNode root, string query) =>
        query.Length == 0 ? [] : [.. root.DescendantsAndSelf().Where(node => Matches(node, query))];

    /// <summary>
    /// One undoable step that replaces <paramref name="find"/> in values, or null when nothing would change. With
    /// <paramref name="wholeValue"/>, only in values that are exactly it, so that replacing 10 leaves 100 alone.
    /// </summary>
    public static CompositeCommand? CreateReplaceAllCommand(IEnumerable<RecordNode> nodes, string find, string replacement, bool wholeValue)
    {
        ArgumentException.ThrowIfNullOrEmpty(find);
        ArgumentNullException.ThrowIfNull(replacement);
        const StringComparison Comparison = StringComparison.OrdinalIgnoreCase;

        var commands = new List<IEditCommand>();
        foreach (var node in nodes)
        {
            foreach (var field in node.Fields)
            {
                if (Replaced(field.Value) is { } value)
                {
                    commands.Add(SetTextCommand.Value(field, value));
                }
            }

            if (Replaced(node.Text) is { } text)
            {
                commands.Add(SetTextCommand.Text(node, text));
            }
        }

        return commands.Count == 0 ? null : new CompositeCommand($"Replace \"{find}\" ({commands.Count})", commands);

        string? Replaced(string value)
        {
            if (wholeValue ? !value.Equals(find, Comparison) : !value.Contains(find, Comparison))
            {
                return null;
            }

            var result = wholeValue ? replacement : value.Replace(find, replacement, Comparison);
            return result == value ? null : result;
        }
    }
}
