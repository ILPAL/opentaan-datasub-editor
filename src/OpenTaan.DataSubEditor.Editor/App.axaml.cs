using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using OpenTaan.DataSubEditor.Editor.Services;
using OpenTaan.DataSubEditor.Editor.ViewModels;
using OpenTaan.DataSubEditor.Editor.Views;

namespace OpenTaan.DataSubEditor.Editor;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            var viewModel = new MainWindowViewModel(new DialogService(window), AppSettings.Load());
            window.DataContext = viewModel;
            desktop.MainWindow = window;

            // A folder or file passed on the command line (or via "Open with…") is opened directly.
            var argument = desktop.Args?.FirstOrDefault(argument => !argument.StartsWith('-'));
            window.Opened += async (_, _) =>
            {
                if (argument is not null && Path.Exists(argument))
                {
                    await viewModel.OpenPathAsync(argument);
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
