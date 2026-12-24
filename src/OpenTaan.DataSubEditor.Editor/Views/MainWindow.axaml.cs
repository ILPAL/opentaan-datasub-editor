using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenTaan.DataSubEditor.Editor.Controls;
using OpenTaan.DataSubEditor.Editor.ViewModels;

namespace OpenTaan.DataSubEditor.Editor.Views;

public partial class MainWindow : Window
{
    private MainWindowViewModel? _viewModel;
    private bool _closeConfirmed;

    public MainWindow()
    {
        InitializeComponent();

        // Tunnel so the table's undo and redo win over those of a focused text box.
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);

        // Leaving a field ends the current undo step: typing 3000 is one step, and the next field is another.
        AddHandler(LostFocusEvent, (_, _) => _viewModel?.Current?.Document.History.BreakMerge(), RoutingStrategies.Bubble);

        SearchBox.KeyDown += OnSearchKeyDown;
        Table.InspectorRequested += (_, _) => Dispatcher.UIThread.Post(Inspector.FocusLongText, DispatcherPriority.Background);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.FocusSearchRequested -= OnFocusSearch;
        }

        _viewModel = DataContext as MainWindowViewModel;
        if (_viewModel is not null)
        {
            _viewModel.FocusSearchRequested += OnFocusSearch;
        }
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        CommitCell();
        if (_closeConfirmed || _viewModel is null || _viewModel.ModifiedCount == 0)
        {
            return;
        }

        e.Cancel = true;
        if (await _viewModel.ConfirmCloseAsync())
        {
            _closeConfirmed = true;
            Close();
        }
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        // Cmd on macOS, Ctrl elsewhere.
        var command = Avalonia.Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control;
        if ((e.KeyModifiers & command) == 0)
        {
            return;
        }

        var shift = (e.KeyModifiers & KeyModifiers.Shift) != 0;
        var document = _viewModel.Current;
        e.Handled = e.Key switch
        {
            Key.Z when shift => Run(document?.RedoCommand),
            Key.Z => Run(document?.UndoCommand),
            Key.Y => Run(document?.RedoCommand),
            Key.S when shift => Run(_viewModel.SaveAllCommand),
            Key.S => Run(_viewModel.SaveCommand),
            Key.O => Run(_viewModel.OpenFolderCommand),
            Key.F => Run(_viewModel.FocusSearchCommand),
            Key.H => Run(document?.ToggleReplaceCommand),
            Key.D => Run(document?.Inspector.DuplicateCommand),
            Key.D1 => Run(_viewModel.SelectViewCommand, EditorView.Tree),
            Key.D2 => Run(_viewModel.SelectViewCommand, EditorView.Table),
            Key.D3 => Run(_viewModel.SelectViewCommand, EditorView.Xml),
            Key.D4 => Run(_viewModel.SelectViewCommand, EditorView.Changes),
            _ => false,
        };
    }

    // A cell being edited is taken over when it loses the focus, which a key or closing the window does not make it do.
    private void CommitCell() => (FocusManager?.GetFocusedElement() as Control)?.FindAncestorOfType<TableRowView>()?.CommitEdit();

    private bool Run(System.Windows.Input.ICommand? command, object? parameter = null)
    {
        CommitCell();
        if (command?.CanExecute(parameter) == true)
        {
            command.Execute(parameter);
        }

        return true;
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel?.Current is not { } document)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter when (e.KeyModifiers & KeyModifiers.Shift) != 0:
                document.FindPreviousCommand.Execute(null);
                break;
            case Key.Enter:
                document.FindNextCommand.Execute(null);
                break;
            case Key.Escape:
                document.SearchText = string.Empty;
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnFocusSearch(object? sender, EventArgs e)
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }
}
