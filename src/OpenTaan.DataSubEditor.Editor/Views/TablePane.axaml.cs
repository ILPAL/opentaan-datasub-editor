using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenTaan.DataSubEditor.Editor.Controls;
using OpenTaan.DataSubEditor.Editor.ViewModels;

namespace OpenTaan.DataSubEditor.Editor.Views;

public partial class TablePane : UserControl
{
    private readonly TranslateTransform _headerOffset = new();
    private DocumentViewModel? _document;
    private bool _isShowing;

    public TablePane()
    {
        InitializeComponent();
        Header.RenderTransform = _headerOffset;
        List.SelectionChanged += OnSelectionChanged;
        List.KeyDown += OnListKeyDown;
        List.AddHandler(ScrollViewer.ScrollChangedEvent, (_, e) =>
        {
            if (e.Source is ScrollViewer viewer && viewer.FindAncestorOfType<ListBox>() == List && viewer.TemplatedParent == List)
            {
                _headerOffset.X = -viewer.Offset.X;
            }
        });
    }

    /// <summary>A text of several lines is to be edited in the inspector.</summary>
    public event EventHandler? InspectorRequested;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_document is not null)
        {
            _document.Records.RowsChanged -= OnRowsChanged;
            _document.Records.PropertyChanged -= OnRecordsPropertyChanged;
            _document.SelectionRevealed -= OnSelectionRevealed;
        }

        _document = DataContext as DocumentViewModel;
        if (_document is not null)
        {
            _document.Records.RowsChanged += OnRowsChanged;
            _document.Records.PropertyChanged += OnRecordsPropertyChanged;
            _document.SelectionRevealed += OnSelectionRevealed;
            ShowStart();
        }
    }

    // The list is the same for every table and kind of record, and would stay where the last one was scrolled to.
    private void ShowStart()
    {
        Dispatcher.UIThread.Post(() => ListScroll.ToStart(List), DispatcherPriority.Background);
        OnSelectionRevealed(this, EventArgs.Empty);
    }

    private void OnRecordsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RecordTableViewModel.Columns))
        {
            ShowStart();
        }
    }

    private void OnRowsChanged(object? sender, EventArgs e) => ShowSelection(scroll: false);

    private void OnSelectionRevealed(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() => ShowSelection(scroll: true), DispatcherPriority.Background);

    private void ShowSelection(bool scroll)
    {
        if (_document is null || !_document.IsTableView)
        {
            return;
        }

        var row = _document.Records.RowOf(_document.SelectedNode);
        _isShowing = true;
        List.SelectedItem = row;
        _isShowing = false;
        if (scroll && row is not null)
        {
            List.ScrollIntoView(row);
        }
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_isShowing && List.SelectedItem is TableRowViewModel row)
        {
            _document?.SelectShown(row.Node);
        }
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is TextBox || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key is Key.F2 or Key.Enter)
        {
            e.Handled = Edit(List.SelectedIndex, -1);
        }
        else if (e.Key is Key.Delete or Key.Back && _document?.Inspector.CanDelete == true)
        {
            _document.Inspector.DeleteCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnMoveDown(object? sender, int column)
    {
        if (List.SelectedIndex >= 0 && List.SelectedIndex < List.ItemCount - 1)
        {
            List.SelectedIndex++;
            List.ScrollIntoView(List.SelectedIndex);
            Dispatcher.UIThread.Post(() => Edit(List.SelectedIndex, column), DispatcherPriority.Background);
        }
    }

    private void OnInspectorRequested(object? sender, EventArgs e) => InspectorRequested?.Invoke(this, EventArgs.Empty);

    private bool Edit(int index, int column) =>
        index >= 0 && List.ContainerFromIndex(index)?.FindDescendantOfType<TableRowView>()?.BeginEdit(column) == true;
}
