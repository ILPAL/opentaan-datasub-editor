using Avalonia.Collections;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

internal static class ListSync
{
    /// <summary>
    /// Makes <paramref name="target"/> equal to <paramref name="wanted"/> by replacing only the stretch that differs, so
    /// a list of thousands of rows keeps its scroll position and selection.
    /// </summary>
    public static void SyncTo<T>(this AvaloniaList<T> target, IReadOnlyList<T> wanted)
        where T : class
    {
        var start = 0;
        while (start < target.Count && start < wanted.Count && ReferenceEquals(target[start], wanted[start]))
        {
            start++;
        }

        var end = 0;
        while (end < target.Count - start && end < wanted.Count - start && ReferenceEquals(target[target.Count - 1 - end], wanted[wanted.Count - 1 - end]))
        {
            end++;
        }

        if (target.Count - start - end is > 0 and var gone)
        {
            target.RemoveRange(start, gone);
        }

        if (wanted.Count - start - end is > 0 and var added)
        {
            target.InsertRange(start, wanted.Skip(start).Take(added));
        }
    }
}
