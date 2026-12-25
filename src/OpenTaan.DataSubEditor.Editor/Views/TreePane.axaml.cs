using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using OpenTaan.DataSubEditor.Editor.ViewModels;

namespace OpenTaan.DataSubEditor.Editor.Views;

public partial class TreePane : UserControl
{
    private DocumentViewModel? _document;
    private bool _isShowing;

    public TreePane()
    {
        InitializeComponent();
        List.SelectionChanged += OnSelectionChanged;
        List.DoubleTapped += OnDoubleTapped;
        List.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
    }

    private TreeRowViewModel? Selected => List.SelectedItem as TreeRowViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_document is not null)
        {
            _document.Tree.RowsChanged -= OnRowsChanged;
            _document.SelectionRevealed -= OnSelectionRevealed;
        }

        _document = DataContext as DocumentViewModel;
        if (_document is not null)
        {
            _document.Tree.RowsChanged += OnRowsChanged;
            _document.SelectionRevealed += OnSelectionRevealed;

            // The list is the same for every table, and would stay where the last one was scrolled to.
            Dispatcher.UIThread.Post(() => ListScroll.ToStart(List), DispatcherPriority.Background);
            OnSelectionRevealed(this, EventArgs.Empty);
        }
    }

    // The list forgets its selection when the rows change, so it is told from here and not by a binding.
    private void OnRowsChanged(object? sender, EventArgs e) => ShowSelection(scroll: false);

    private void OnSelectionRevealed(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() => ShowSelection(scroll: true), DispatcherPriority.Background);

    private void ShowSelection(bool scroll)
    {
        if (_document is null || !_document.IsTreeView)
        {
            return;
        }

        var row = _document.Tree.RowOf(_document.SelectedNode);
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
        if (!_isShowing && Selected is { } row)
        {
            _document?.SelectShown(row.Node);
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e) => Selected?.ToggleCommand.Execute(null);

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (_document is null || Selected is not { } row || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Right when row is { HasChildren: true, IsExpanded: false }:
                _document.Tree.SetExpanded(row.Node, true);
                break;
            case Key.Right when row.HasChildren:
                _document.Select(row.Node.Children[0]);
                break;
            case Key.Left when row.IsExpanded && row.HasChildren:
                _document.Tree.SetExpanded(row.Node, false);
                break;
            case Key.Left when _document.Tree.RowOf(row.Node.Parent) is { } parent:
                _document.Select(parent.Node);
                break;
            case Key.Delete or Key.Back when _document.Inspector.CanDelete:
                _document.Inspector.DeleteCommand.Execute(null);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
