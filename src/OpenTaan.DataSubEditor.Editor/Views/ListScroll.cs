using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace OpenTaan.DataSubEditor.Editor.Views;

internal static class ListScroll
{
    /// <summary>Scrolls a list back to its first row and column.</summary>
    public static void ToStart(ListBox list)
    {
        if (list.FindDescendantOfType<ScrollViewer>() is { } viewer)
        {
            viewer.Offset = default(Vector);
        }
    }
}
