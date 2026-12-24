using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using OpenTaan.DataSubEditor.Editor.ViewModels;

namespace OpenTaan.DataSubEditor.Editor.Controls;

/// <summary>A line of coloured names and values, as one text block instead of one control for each.</summary>
public sealed class ChipsText : TextBlock
{
    public static readonly StyledProperty<IReadOnlyList<Chip>?> ChipsProperty =
        AvaloniaProperty.Register<ChipsText, IReadOnlyList<Chip>?>(nameof(Chips));

    public static readonly StyledProperty<IBrush?> NameBrushProperty = AvaloniaProperty.Register<ChipsText, IBrush?>(nameof(NameBrush));

    public static readonly StyledProperty<IBrush?> ValueBrushProperty = AvaloniaProperty.Register<ChipsText, IBrush?>(nameof(ValueBrush));

    public IReadOnlyList<Chip>? Chips
    {
        get => GetValue(ChipsProperty);
        set => SetValue(ChipsProperty, value);
    }

    public IBrush? NameBrush
    {
        get => GetValue(NameBrushProperty);
        set => SetValue(NameBrushProperty, value);
    }

    public IBrush? ValueBrush
    {
        get => GetValue(ValueBrushProperty);
        set => SetValue(ValueBrushProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ChipsProperty && change.Property != NameBrushProperty && change.Property != ValueBrushProperty)
        {
            return;
        }

        var inlines = new InlineCollection();
        foreach (var chip in Chips ?? [])
        {
            inlines.Add(new Run(inlines.Count == 0 ? $"{chip.Name} " : $"    {chip.Name} ") { Foreground = NameBrush });
            inlines.Add(new Run(chip.Value) { Foreground = ValueBrush });
        }

        Inlines = inlines;
    }
}
