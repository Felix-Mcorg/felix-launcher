using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Felix.Launcher.Controls;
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

        // macOS garde ses boutons ronds (rouge, jaune, vert) : on laisse de la place et on cache les nôtres.
        if (OperatingSystem.IsMacOS())
        {
            ExtendClientAreaChromeHints = ExtendClientAreaChromeHints.PreferSystemChrome;
            this.FindControl<StackPanel>("WindowButtons")!.IsVisible = false;
            this.FindControl<StackPanel>("BrandPanel")!.Margin = new Thickness(82, 0, 0, 0);
        }

        Opened += async (_, _) =>
        {
            // Si le système n'a pas accepté la barre intégrée (certains bureaux Linux), il garde ses propres boutons.
            if (!OperatingSystem.IsMacOS() && !IsExtendedIntoWindowDecorations)
                this.FindControl<StackPanel>("WindowButtons")!.IsVisible = false;

            if (DataContext is MainViewModel vm)
            {
                vm.PropertyChanged += OnViewModelPropertyChanged;
                ApplyUiColors(vm.CurrentTheme);
                await vm.InitializeAsync();
            }
        };
        Closing += (_, _) => (DataContext as MainViewModel)?.Shutdown();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not MainViewModel vm)
            return;

        // Garde le journal calé sur sa dernière ligne.
        if (e.PropertyName == nameof(MainViewModel.LogText))
        {
            var box = this.FindControl<TextBox>("LogBox");
            if (box is not null)
                box.CaretIndex = box.Text?.Length ?? 0;
        }
        else if (e.PropertyName == nameof(MainViewModel.CurrentTheme))
        {
            ApplyUiColors(vm.CurrentTheme);
        }
    }

    /// <summary>
    /// Les couleurs de l'interface (accent, cartes, verre) suivent le thème : on remplace les ressources de
    /// l'application, et tous les contrôles qui les utilisent se mettent à jour tout seuls.
    /// </summary>
    private void ApplyUiColors(SceneTheme theme)
    {
        var resources = Application.Current?.Resources;
        if (resources is null)
            return;

        static SolidColorBrush Solid(uint rgb, byte alpha = 255) =>
            new(Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        static Color Tint(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

        const uint white = 0xffffff, black = 0x000000;
        var accent = theme.Accent;
        var baseColor = theme.Base;
        var luminance = (0.2126 * ((accent >> 16) & 255) + 0.7152 * ((accent >> 8) & 255) + 0.0722 * (accent & 255)) / 255.0;

        resources["AccentBrush"] = Solid(accent);
        resources["AccentHoverBrush"] = Solid(SakuraPalette.Lerp(accent, white, 0.25));
        resources["AccentPressedBrush"] = Solid(SakuraPalette.Lerp(accent, black, 0.18));
        resources["AccentEdgeBrush"] = Solid(SakuraPalette.Lerp(accent, black, 0.42));
        resources["AccentDisabledBrush"] = Solid(SakuraPalette.Lerp(accent, 0x555555, 0.72));
        resources["OnAccentBrush"] = Solid(luminance > 0.55 ? 0x1c0b14u : 0xfff6f6u);

        resources["SurfaceBrush"] = Solid(baseColor, 0xf2);
        resources["SurfaceAltBrush"] = Solid(SakuraPalette.Lerp(baseColor, white, 0.08));
        resources["SurfaceHoverBrush"] = Solid(SakuraPalette.Lerp(baseColor, white, 0.15));
        resources["BorderBrushSoft"] = Solid(SakuraPalette.Lerp(baseColor, white, 0.22));
        resources["GlassBrush"] = Solid(SakuraPalette.Lerp(baseColor, black, 0.35), 0x99);
        resources["GlassHoverBrush"] = Solid(SakuraPalette.Lerp(baseColor, white, 0.10), 0xcc);

        // Couleur d'accent du système (curseur, cases à cocher, sélections)
        resources["SystemAccentColor"] = Tint(accent);
        resources["SystemAccentColorLight1"] = Tint(SakuraPalette.Lerp(accent, white, 0.25));
        resources["SystemAccentColorLight2"] = Tint(SakuraPalette.Lerp(accent, white, 0.45));
        resources["SystemAccentColorLight3"] = Tint(SakuraPalette.Lerp(accent, white, 0.65));
        resources["SystemAccentColorDark1"] = Tint(SakuraPalette.Lerp(accent, black, 0.18));
        resources["SystemAccentColorDark2"] = Tint(SakuraPalette.Lerp(accent, black, 0.35));
        resources["SystemAccentColorDark3"] = Tint(SakuraPalette.Lerp(accent, black, 0.5));

        Background = Solid(SakuraPalette.Lerp(baseColor, black, 0.4));

        // Halo lumineux du bouton JOUER, de la couleur du thème
        var play = this.FindControl<Button>("PlayButton");
        if (play is not null)
        {
            play.Effect = new DropShadowEffect
            {
                Color = Tint(accent),
                BlurRadius = 34,
                OffsetX = 0,
                OffsetY = 0,
                Opacity = 0.75,
            };
        }
    }

    // ---------------------------------------------------------------- barre du haut

    private void OnTitleBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        if (e.ClickCount == 2)
            OnToggleMaximize(sender, e);
        else
            BeginMoveDrag(e);
    }

    private void OnMinimize(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnToggleMaximize(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnClose(object? sender, RoutedEventArgs e) => Close();

    // ---------------------------------------------------------------- paramètres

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
