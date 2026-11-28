using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Felix.Launcher.ViewModels;

namespace Felix.Launcher;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        try
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://FelixLauncher/Assets/logo.png")));
        }
        catch
        {
            // pas de logo : on garde l'icône par défaut
        }

        Opened += async (_, _) =>
        {
            if (DataContext is MainViewModel vm)
            {
                vm.PropertyChanged += OnViewModelPropertyChanged;
                await vm.InitializeAsync();
            }
        };
        Closing += (_, _) => (DataContext as MainViewModel)?.Shutdown();
    }

    /// <summary>Garde le journal calé sur sa dernière ligne.</summary>
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.LogText))
            return;
        var box = this.FindControl<TextBox>("LogBox");
        if (box is not null)
            box.CaretIndex = box.Text?.Length ?? 0;
    }

    private async void OnAddServer(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { IsBusy: false } vm)
            return;
        await new AddServerWindow(vm.AddServerAsync).ShowDialog(this);
    }

    private async void OnChooseFolder(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { IsBusy: false } vm)
            return;

        var path = await PickFolderAsync("Choisis le dossier du jeu");
        if (path is not null)
            await vm.ChangeGameDirAsync(path);
    }

    private async void OnMoveInstall(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { IsBusy: false } vm)
            return;

        var path = await PickFolderAsync("Choisis le nouveau dossier d'installation");
        if (path is not null)
            vm.MoveInstall(path);
    }

    private async void OnCopyLog(object? sender, RoutedEventArgs e)
    {
        var clipboard = GetTopLevel(this)?.Clipboard;
        if (clipboard is not null && DataContext is MainViewModel vm)
            await clipboard.SetTextAsync(vm.LogText);
    }

    private async Task<string?> PickFolderAsync(string title)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
        });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }
}
