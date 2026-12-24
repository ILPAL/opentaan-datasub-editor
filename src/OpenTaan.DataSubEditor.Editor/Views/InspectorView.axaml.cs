using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using OpenTaan.DataSubEditor.Editor.ViewModels;

namespace OpenTaan.DataSubEditor.Editor.Views;

public partial class InspectorView : UserControl
{
    private FlyoutBase? _picker;

    public InspectorView() => InitializeComponent();

    /// <summary>Puts the cursor in the first text of several lines, which the table does not edit in place.</summary>
    public void FocusLongText()
    {
        if (DataContext is InspectorViewModel inspector
            && inspector.Fields.FirstOrDefault(field => field.AcceptsReturn && field.Value.AsSpan().ContainsAny('\r', '\n')) is { } field
            && FieldList.ContainerFromItem(field)?.FindDescendantOfType<TextBox>() is { } box)
        {
            box.BringIntoView();
            box.Focus();
        }
    }

    private void OnPickerOpened(object? sender, EventArgs e)
    {
        _picker = sender as FlyoutBase;
        if (_picker?.Target?.DataContext is FieldViewModel field)
        {
            field.PickText = string.Empty;
            field.ShowPicks();
        }
    }

    private void OnPicked(object? sender, TappedEventArgs e) => Pick(sender);

    private void OnPickerKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Pick(sender);
            e.Handled = true;
        }
    }

    private void Pick(object? sender)
    {
        if (sender is ListBox { SelectedItem: PickItem item, DataContext: FieldViewModel field })
        {
            field.Value = item.Id;
            _picker?.Hide();
        }
    }
}
