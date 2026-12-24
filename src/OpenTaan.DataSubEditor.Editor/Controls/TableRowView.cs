using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using OpenTaan.DataSubEditor.Editor.ViewModels;

namespace OpenTaan.DataSubEditor.Editor.Controls;

/// <summary>
/// The cells of one row of the table. They are plain texts, and only the one being edited is a text box, so scrolling
/// through a table of thousands of cells stays fast.
/// </summary>
public sealed class TableRowView : Panel
{
    public const double RowHeight = 30;

    public static readonly StyledProperty<IReadOnlyList<TableColumn>?> ColumnsProperty =
        AvaloniaProperty.Register<TableRowView, IReadOnlyList<TableColumn>?>(nameof(Columns));

    private TableRowViewModel? _row;
    private TextBox? _editor;
    private int _editing = -1;

    public IReadOnlyList<TableColumn>? Columns
    {
        get => GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    /// <summary>Raised when Enter ends the editing of a cell; the argument is the column to go on with below.</summary>
    public event EventHandler<int>? MoveDownRequested;

    /// <summary>Raised when a cell holds a text of several lines, which the inspector edits.</summary>
    public event EventHandler? InspectorRequested;

    /// <summary>Starts editing a cell, or the first that can be edited when <paramref name="column"/> is negative.</summary>
    public bool BeginEdit(int column)
    {
        if (_row is null || Columns is not { } columns)
        {
            return false;
        }

        if (column < 0)
        {
            column = columns.TakeWhile(candidate => _row.Editable(candidate) is null).Count();
        }

        if (column >= columns.Count || columns[column].Field is null)
        {
            return false;
        }

        if (_row.Editable(columns[column]) is not { } value)
        {
            InspectorRequested?.Invoke(this, EventArgs.Empty);
            return false;
        }

        EndEdit(commit: true);
        _editing = column;
        _editor = new TextBox { Text = value, Classes = { "mono", "cell", "editing" } };
        _editor.LostFocus += OnEditorLostFocus;
        _editor.AddHandler(KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);
        Children.Add(_editor);
        _editor.Focus();
        _editor.SelectAll();
        return true;
    }

    /// <summary>Takes over the cell being edited, for a command that needs it before the text box loses the focus.</summary>
    public void CommitEdit()
    {
        FocusList();
        EndEdit(commit: true);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ColumnsProperty)
        {
            EndEdit(commit: false);
            Children.Clear();
            foreach (var _ in Columns ?? [])
            {
                Children.Add(new TextBlock { Classes = { "cell" }, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            }

            ShowCells();
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        EndEdit(commit: true);
        if (_row is not null)
        {
            _row.PropertyChanged -= OnRowChanged;
        }

        _row = DataContext as TableRowViewModel;
        if (_row is not null)
        {
            _row.PropertyChanged += OnRowChanged;
        }

        ShowCells();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EndEdit(commit: true);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        // The first click selects the record; one on a record that is selected edits the cell.
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            && this.FindAncestorOfType<ListBoxItem>() is { IsSelected: true }
            && (_editor is null || !_editor.IsPointerOver))
        {
            e.Handled = BeginEdit(ColumnAt(e.GetPosition(this).X));
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = 0.0;
        for (var i = 0; i < Children.Count; i++)
        {
            var column = Children[i] == _editor ? _editing : i;
            Children[i].Measure(new Size(Columns![column].Width - (Children[i] == _editor ? 2 : 16), RowHeight));
            width += Children[i] == _editor ? 0 : Columns[column].Width;
        }

        return new Size(width, RowHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var x = 0.0;
        for (var i = 0; i < (Columns?.Count ?? 0) && i < Children.Count; i++)
        {
            var width = Columns![i].Width;
            Children[i].Arrange(new Rect(x + 8, 0, width - 16, RowHeight));
            if (i == _editing)
            {
                _editor?.Arrange(new Rect(x, 1, width - 2, RowHeight - 2));
            }

            x += width;
        }

        return finalSize;
    }

    private int ColumnAt(double x)
    {
        for (var i = 0; i < (Columns?.Count ?? 0); i++)
        {
            x -= Columns![i].Width;
            if (x < 0)
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => ShowCells();

    private void ShowCells()
    {
        if (_row is null || Columns is not { } columns)
        {
            return;
        }

        for (var i = 0; i < columns.Count; i++)
        {
            var cell = (TextBlock)Children[i];
            var info = _row.Describe(columns[i]);
            cell.Text = info.Text;
            cell.Classes.Set("place", columns[i].Field is null);
            cell.Classes.Set("text", columns[i].Field is { IsText: true });
            cell.Classes.Set("none", info.Text == "0");
            cell.Classes.Set("changed", info.IsChanged);
            cell.Classes.Set("bad", info.HasError);
            cell.Classes.Set("match", info.IsMatch);
            ToolTip.SetTip(cell, info.ToolTip);
        }
    }

    private void EndEdit(bool commit)
    {
        if (_editor is not { } editor)
        {
            return;
        }

        var column = _editing;
        _editor = null;
        _editing = -1;
        editor.LostFocus -= OnEditorLostFocus;
        Children.Remove(editor);
        if (commit && Columns is { } columns && column < columns.Count)
        {
            _row?.Commit(columns[column], editor.Text ?? string.Empty);
        }
    }

    private void OnEditorLostFocus(object? sender, RoutedEventArgs e) => EndEdit(commit: true);

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        var column = _editing;
        switch (e.Key)
        {
            case Key.Escape:
                FocusList();
                EndEdit(commit: false);
                e.Handled = true;
                break;
            case Key.Enter:
                CommitEdit();
                MoveDownRequested?.Invoke(this, column);
                e.Handled = true;
                break;
            case Key.Tab:
                var step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1;
                var next = column + step;
                while (next >= 0 && next < Columns!.Count && _row?.Editable(Columns[next]) is null)
                {
                    next += step;
                }

                if (next >= 0 && next < Columns!.Count)
                {
                    BeginEdit(next);
                }

                e.Handled = true;
                break;
        }
    }

    // Before the text box goes, so that the focus stays in the list and not nowhere. Leaving it would commit the
    // text, so it stops listening first.
    private void FocusList()
    {
        if (_editor is not null)
        {
            _editor.LostFocus -= OnEditorLostFocus;
        }

        this.FindAncestorOfType<ListBoxItem>()?.Focus();
    }
}
