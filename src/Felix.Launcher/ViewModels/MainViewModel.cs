using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Felix.Core.Accounts;
using Felix.Core.Models;
using Felix.Core.Play;
using Felix.Core.Server;
using Felix.Core.Settings;
using Felix.Core.Sync;
using Felix.Core.Updates;

namespace Felix.Launcher.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private const int MaxVisibleLogLines = 300;

    private readonly AppServices _services;
    private readonly StartupArgs _startup;
    private readonly BootstrapBridge _bridge;
    private readonly LogBuffer _log = new();
    private readonly Queue<string> _visibleLog = new();
    private readonly DispatcherTimer _serverTimer;
    private readonly DispatcherTimer _logTimer;
    private Manifest? _manifest;
    private LauncherUpdate? _update;
    private CancellationTokenSource? _playCts;
    private PlayStep? _lastStep;
    private ServerItem? _selectedServer;
    private bool _switching;
    private bool _loadingInstall;

    // Écran principal
    private string _playText = "JOUER";
    private string _stepText = "";
    private string _detail = "";
    private double _progressPercent;
    private bool _isIndeterminate;
    private bool _isBusy;
    private bool _isGameRunning;
    private bool _isSettingsOpen;
    private int _settingsTabIndex;
    private bool _updateVisible;
    private string _updateText = "";
    private string _packInfo = "";
    private string _liveStatus = "";

    // Paramètres
    private string _username = "";
    private double _ramGb = 4;
    private string _gameDir = "";
    private string _serverAddress = "";
    private string _serverMotd = "";
    private string _serverPlayers = "";
    private string _filesTitle = "Fichiers du modpack";
    private string _logText = "";
    private string _updateStatusText = "";
    private string _installRoot = "";
    private bool _autoUpdate = true;
    private bool _isUninstallPanelVisible;
    private bool _deleteGameData;

    public MainViewModel(AppServices services, StartupArgs startup)
    {
        _services = services;
        _startup = startup;
        _bridge = new BootstrapBridge(startup);

        PlayCommand = new AsyncCommand(PlayAsync, () => !IsBusy);
        RefreshCommand = new AsyncCommand(RefreshAsync, () => !IsBusy);
        OpenFolderCommand = new AsyncCommand(() => { OpenFolder(GameDir); return Task.CompletedTask; });
        ResetFolderCommand = new AsyncCommand(ResetGameDirAsync, () => !IsBusy);
        RemoveServerCommand = new AsyncCommand(RemoveServerAsync, () => !IsBusy && Servers.Count > 1);
        UpdateCommand = new AsyncCommand(() => { ApplyUpdate(); return Task.CompletedTask; }, () => !IsBusy);
        OpenSettingsCommand = new AsyncCommand(() => { IsSettingsOpen = true; return Task.CompletedTask; });
        CloseSettingsCommand = new AsyncCommand(() => { IsSettingsOpen = false; return Task.CompletedTask; });
        ClearLogCommand = new AsyncCommand(() => { _visibleLog.Clear(); LogText = ""; return Task.CompletedTask; });
        OpenLogsFolderCommand = new AsyncCommand(() => { OpenFolder(LogsDirectory); return Task.CompletedTask; });
        CheckUpdatesCommand = new AsyncCommand(() => CheckUpdateAsync(manual: true));
        CreateShortcutsCommand = new AsyncCommand(() => RunBootstrapCommandAsync("Raccourcis créés.", "--shortcuts", "create"),
            () => IsManaged);
        RemoveShortcutsCommand = new AsyncCommand(() => RunBootstrapCommandAsync("Raccourcis supprimés.", "--shortcuts", "remove"),
            () => IsManaged);
        ShowUninstallCommand = new AsyncCommand(() => { IsUninstallPanelVisible = true; return Task.CompletedTask; });
        CancelUninstallCommand = new AsyncCommand(() => { IsUninstallPanelVisible = false; return Task.CompletedTask; });
        ConfirmUninstallCommand = new AsyncCommand(() => { Uninstall(); return Task.CompletedTask; });

        _serverTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _serverTimer.Tick += async (_, _) => await RefreshServerAsync();

        // Le journal s'affiche par petits paquets, 4 fois par seconde au plus.
        _logTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _logTimer.Tick += (_, _) => DrainLog();
    }

    // ---------------------------------------------------------------- écran principal

    public string PlayText { get => _playText; private set => Set(ref _playText, value); }
    public string StepText { get => _stepText; private set => Set(ref _stepText, value); }
    public string Detail { get => _detail; private set => Set(ref _detail, value); }
    public double ProgressPercent { get => _progressPercent; private set => Set(ref _progressPercent, value); }
    public bool IsIndeterminate { get => _isIndeterminate; private set => Set(ref _isIndeterminate, value); }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!Set(ref _isBusy, value))
                return;
            Raise(nameof(IsNotBusy));
            PlayCommand.RaiseCanExecuteChanged();
            RefreshCommand.RaiseCanExecuteChanged();
            ResetFolderCommand.RaiseCanExecuteChanged();
            UpdateCommand.RaiseCanExecuteChanged();
            RemoveServerCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsNotBusy => !_isBusy;

    /// <summary>Vrai quand Minecraft tourne : le décor animé s'arrête pour ne pas consommer de processeur.</summary>
    public bool IsGameRunning
    {
        get => _isGameRunning;
        private set
        {
            if (Set(ref _isGameRunning, value))
                Raise(nameof(AnimationsOn));
        }
    }

    public bool AnimationsOn => !_isGameRunning;

    public bool IsSettingsOpen
    {
        get => _isSettingsOpen;
        private set
        {
            if (Set(ref _isSettingsOpen, value))
                Raise(nameof(IsMainVisible));
        }
    }

    public bool IsMainVisible => !_isSettingsOpen;

    public int SettingsTabIndex { get => _settingsTabIndex; set => Set(ref _settingsTabIndex, value); }

    public bool UpdateVisible { get => _updateVisible; private set => Set(ref _updateVisible, value); }
    public string UpdateText { get => _updateText; private set => Set(ref _updateText, value); }

    /// <summary>« Felix Factory · Minecraft 1.20.1 · Forge · ● 3/20 en ligne » : discret, sous le bouton JOUER.</summary>
    public string ServerCaption
    {
        get
        {
            var parts = new List<string>();
            if (SelectedServer is not null)
                parts.Add(SelectedServer.Name);
            if (_packInfo.Length > 0)
                parts.Add(_packInfo);
            if (_liveStatus.Length > 0)
                parts.Add(_liveStatus);
            return string.Join(" · ", parts);
        }
    }

    public AsyncCommand PlayCommand { get; }
    public AsyncCommand OpenSettingsCommand { get; }
    public AsyncCommand CloseSettingsCommand { get; }
    public AsyncCommand UpdateCommand { get; }

    // ---------------------------------------------------------------- paramètres : général

    public string Username
    {
        get => _username;
        set
        {
            if (Set(ref _username, value))
                Raise(nameof(UsernameHint));
        }
    }

    public string UsernameHint =>
        string.IsNullOrWhiteSpace(_username) || OfflineAccount.IsValidUsername(_username)
            ? ""
            : "Pseudo invalide : 3 à 16 caractères (lettres, chiffres, _).";

    public double RamGb
    {
        get => _ramGb;
        set
        {
            if (Set(ref _ramGb, Math.Round(value)))
                Raise(nameof(RamText));
        }
    }

    public string RamText => $"Mémoire : {(int)RamGb} Go";
    public string GameDir { get => _gameDir; private set => Set(ref _gameDir, value); }

    public AsyncCommand OpenFolderCommand { get; }
    public AsyncCommand ResetFolderCommand { get; }

    // ---------------------------------------------------------------- paramètres : serveurs

    public ObservableCollection<ServerItem> Servers { get; } = new();

    public ServerItem? SelectedServer
    {
        get => _selectedServer;
        set
        {
            if (Set(ref _selectedServer, value) && !_switching && value is not null)
                _ = SwitchServerAsync();
        }
    }

    public string ServerAddress { get => _serverAddress; private set => Set(ref _serverAddress, value); }
    public string ServerMotd { get => _serverMotd; private set => Set(ref _serverMotd, value); }
    public string ServerPlayers { get => _serverPlayers; private set => Set(ref _serverPlayers, value); }

    public AsyncCommand RemoveServerCommand { get; }

    private string ManifestUrl => SelectedServer?.Profile.ManifestUrl ?? AppConfig.DefaultManifestUrl;

    // ---------------------------------------------------------------- paramètres : mods et journal

    public ObservableCollection<FileRowViewModel> Files { get; } = new();
    public string FilesTitle { get => _filesTitle; private set => Set(ref _filesTitle, value); }
    public AsyncCommand RefreshCommand { get; }

    public string LogText { get => _logText; private set => Set(ref _logText, value); }
    public AsyncCommand ClearLogCommand { get; }
    public AsyncCommand OpenLogsFolderCommand { get; }

    private string LogsDirectory => Path.Combine(_startup.InstallRoot ?? LauncherPaths.DefaultInstallRoot, "logs");

    // ---------------------------------------------------------------- paramètres : installation

    public string VersionText => $"{AppConfig.AppName} v{AppServices.CurrentVersionText}";
    public bool IsManaged => _bridge.IsManaged;
    public bool IsNotManaged => !IsManaged;
    public string InstallRoot { get => _installRoot; private set => Set(ref _installRoot, value); }
    public string UpdateStatusText { get => _updateStatusText; private set => Set(ref _updateStatusText, value); }

    public bool AutoUpdate
    {
        get => _autoUpdate;
        set
        {
            if (Set(ref _autoUpdate, value) && !_loadingInstall)
                _ = RunBootstrapCommandAsync(null, "--set", "auto-update", value ? "on" : "off");
        }
    }

    public bool IsUninstallPanelVisible { get => _isUninstallPanelVisible; private set => Set(ref _isUninstallPanelVisible, value); }
    public bool DeleteGameData { get => _deleteGameData; set => Set(ref _deleteGameData, value); }

    public string GameDataWarning =>
        $"Si tu coches la case, le dossier {LauncherPaths.DefaultGameDir} et les dossiers de jeu de tes serveurs seront effacés, mondes compris. Sinon, ils sont conservés.";

    public AsyncCommand CheckUpdatesCommand { get; }
    public AsyncCommand CreateShortcutsCommand { get; }
    public AsyncCommand RemoveShortcutsCommand { get; }
    public AsyncCommand ShowUninstallCommand { get; }
    public AsyncCommand CancelUninstallCommand { get; }
    public AsyncCommand ConfirmUninstallCommand { get; }

    // ---------------------------------------------------------------- démarrage et arrêt

    public async Task InitializeAsync()
    {
        _log.OpenFile(LogsDirectory);
        _logTimer.Start();

        var settings = _services.Settings.Load();
        Username = string.IsNullOrWhiteSpace(settings.Username) ? $"Joueur{Random.Shared.Next(1000, 9999)}" : settings.Username;
        RamGb = settings.RamGb;

        var profiles = settings.Servers.Count > 0
            ? settings.Servers
            : new[]
            {
                new ServerProfile
                {
                    Id = AppConfig.DefaultServerId,
                    Name = AppConfig.DefaultServerName,
                    ManifestUrl = AppConfig.DefaultManifestUrl,
                },
            };

        _switching = true;
        foreach (var profile in profiles)
            Servers.Add(new ServerItem(profile));
        SelectedServer = Servers.FirstOrDefault(s => s.Profile.Id == settings.SelectedServerId) ?? Servers[0];
        _switching = false;
        GameDir = SelectedServer.Profile.ResolveGameDir();
        ServerAddress = SelectedServer.Profile.ManifestUrl;
        RaiseCaption();
        RemoveServerCommand.RaiseCanExecuteChanged();

        LoadInstallInfo();
        LogLine($"{VersionText} · {Environment.OSVersion} · .NET {Environment.Version}");
        LogLine($"Serveur : {SelectedServer.Name} · dossier du jeu : {GameDir}");

        _ = CheckUpdateAsync(manual: false);
        await RefreshAsync();
        _serverTimer.Start();
    }

    public void Shutdown()
    {
        _serverTimer.Stop();
        _logTimer.Stop();
        SaveSettings();
        _log.Flush();
    }

    private void SaveSettings()
    {
        try
        {
            _services.Settings.Save(new LauncherSettings
            {
                Username = Username.Trim(),
                RamGb = (int)RamGb,
                Servers = Servers.Select(s => s.Profile).ToList(),
                SelectedServerId = SelectedServer?.Profile.Id,
            });
        }
        catch (IOException ex)
        {
            LogLine($"Impossible d'enregistrer les réglages : {ex.Message}");
        }
    }

    // ---------------------------------------------------------------- liste des fichiers et état du serveur

    public async Task RefreshAsync()
    {
        if (IsBusy)
            return;
        try
        {
            var manifest = await _services.Manifests.FetchAsync(ManifestUrl);
            _manifest = manifest;
            _packInfo = $"Minecraft {manifest.Minecraft.Version} · {Capitalize(manifest.Minecraft.Loader)}";
            ServerAddress = manifest.Server?.Address is { Length: > 0 } address ? address : "Aucune adresse de serveur";
            RaiseCaption();

            var gameDir = GameDir;
            var plan = await Task.Run(() => _services.Sync.PlanAsync(manifest, gameDir));
            BuildRows(manifest, plan);
            await RefreshServerAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or NotSupportedException or InvalidDataException
                                       or System.Text.Json.JsonException or InvalidOperationException)
        {
            _packInfo = "Modpack indisponible";
            RaiseCaption();
            LogLine($"Impossible de lire la liste du modpack : {ex.Message}");
        }
    }

    private void BuildRows(Manifest manifest, SyncPlan plan)
    {
        var toDownload = plan.ToDownload.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows = manifest.Files
            .Where(f => f.Mode == SyncMode.Sync)
            .OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
            .Select(f => new FileRowViewModel(f.Path, toDownload.Contains(f.Path) ? FileState.NeedsDownload : FileState.UpToDate))
            .ToList();
        rows.AddRange(plan.ToDelete.Select(p => new FileRowViewModel(p, FileState.ToRemove)));

        Files.Clear();
        foreach (var row in rows)
            Files.Add(row);

        var current = rows.Count(r => r.State != FileState.ToRemove);
        var upToDate = rows.Count(r => r.State == FileState.UpToDate);
        FilesTitle = $"Fichiers du modpack · {upToDate}/{current} à jour";
    }

    private async Task RefreshServerAsync()
    {
        var address = _manifest?.Server?.Address;
        if (string.IsNullOrWhiteSpace(address))
        {
            _liveStatus = "";
            ServerMotd = "";
            ServerPlayers = "";
            RaiseCaption();
            return;
        }

        var status = await ServerPing.QueryAsync(address, TimeSpan.FromSeconds(5));
        if (!status.Online)
        {
            _liveStatus = "● hors ligne";
            ServerMotd = "";
            ServerPlayers = "";
        }
        else
        {
            _liveStatus = $"● {status.PlayersOnline}/{status.PlayersMax} en ligne";
            ServerMotd = status.Motd;
            var players = $"{status.PlayersOnline}/{status.PlayersMax} joueurs";
            if (status.PlayerNames.Count > 0)
                players += " : " + string.Join(", ", status.PlayerNames.Take(8));
            ServerPlayers = players;
        }
        RaiseCaption();
    }

    private void RaiseCaption() => Raise(nameof(ServerCaption));

    // ---------------------------------------------------------------- jouer

    private async Task PlayAsync()
    {
        if (!OfflineAccount.IsValidUsername(Username))
        {
            SettingsTabIndex = 0;
            IsSettingsOpen = true;
            LogLine("Pseudo invalide : 3 à 16 caractères (lettres, chiffres, _).");
            return;
        }

        SaveSettings();
        IsBusy = true;
        IsGameRunning = false;
        PlayText = "PRÉPARATION…";
        StepText = "Préparation…";
        Detail = "";
        IsIndeterminate = true;
        ProgressPercent = 0;
        _lastStep = null;
        _playCts = new CancellationTokenSource();
        var ct = _playCts.Token;

        try
        {
            // Limite les messages de progression (CmlLib en envoie des milliers) avant qu'ils n'atteignent l'interface.
            var progress = new ThrottledProgress<PlayProgress>(new Progress<PlayProgress>(OnProgress), p => (int)p.Step);
            var options = new PlayOptions(ManifestUrl, GameDir, Username.Trim(), (int)RamGb * 1024);

            // Tout le travail se fait sur un thread de fond : l'interface ne reste jamais bloquée dessus.
            var exitCode = await Task.Run(() => _services.Play.PlayAsync(options, progress, LogGameLine, ct), ct);

            StepText = exitCode == 0 ? "Jeu fermé" : "Le jeu s'est arrêté de façon inattendue";
            LogLine(exitCode == 0
                ? "Le jeu s'est fermé normalement."
                : $"Le jeu s'est arrêté avec le code {exitCode} (plantage ?). Regarde l'onglet Journal dans les Paramètres.");
        }
        catch (OperationCanceledException)
        {
            StepText = "Annulé";
        }
        catch (PlayException ex)
        {
            StepText = "Erreur";
            Detail = ex.Message;
            LogLine(ex.Message);
        }
        catch (Exception ex)
        {
            StepText = "Erreur inattendue";
            Detail = ex.Message;
            LogLine($"Erreur inattendue : {ex}");
            CrashLog.Write("Erreur pendant Jouer", ex);
        }
        finally
        {
            IsGameRunning = false;
            IsBusy = false;
            PlayText = "JOUER";
            IsIndeterminate = false;
            ProgressPercent = 0;
            await RefreshAsync();
        }
    }

    private void OnProgress(PlayProgress p)
    {
        StepText = $"Étape {(int)p.Step}/4 · {p.Message}";
        if (p.Fraction is { } fraction)
        {
            IsIndeterminate = false;
            ProgressPercent = Math.Clamp(fraction, 0, 1) * 100;
        }
        else
        {
            IsIndeterminate = true;
        }
        Detail = p.Detail ?? "";

        if (_lastStep != p.Step)
        {
            _lastStep = p.Step;
            LogLine(p.Message);
            if (p.Step == PlayStep.Launch)
            {
                PlayText = "JEU EN COURS";
                IsGameRunning = true;
            }
        }
    }

    // ---------------------------------------------------------------- dossier du jeu

    public async Task ChangeGameDirAsync(string path)
    {
        if (IsBusy)
            return;
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogLine($"Impossible d'utiliser ce dossier : {ex.Message}");
            return;
        }

        if (SelectedServer is not null)
            SelectedServer.Profile = SelectedServer.Profile with { GameDir = path };
        GameDir = path;
        SaveSettings();
        LogLine($"Dossier du jeu : {path}");
        await RefreshAsync();
    }

    private async Task ResetGameDirAsync()
    {
        if (IsBusy || SelectedServer is null)
            return;
        SelectedServer.Profile = SelectedServer.Profile with { GameDir = null };
        GameDir = SelectedServer.Profile.ResolveGameDir();
        SaveSettings();
        LogLine($"Dossier du jeu : {GameDir}");
        await RefreshAsync();
    }

    // ---------------------------------------------------------------- liste des serveurs

    /// <summary>Appelé par la fenêtre « Ajouter un serveur ». Retourne un message d'erreur, ou null si c'est réussi.</summary>
    public async Task<string?> AddServerAsync(string link)
    {
        if (IsBusy)
            return "Attends la fin de l'opération en cours.";
        if (!ManifestLink.TryNormalize(link, out var url, out var error))
            return error;
        if (Servers.Any(s => string.Equals(s.Profile.ManifestUrl, url, StringComparison.OrdinalIgnoreCase)))
            return "Ce serveur est déjà dans ta liste.";

        Manifest manifest;
        try
        {
            manifest = await _services.Manifests.FetchAsync(url);
        }
        catch (Exception ex) when (ex is HttpRequestException or NotSupportedException or InvalidDataException
                                       or System.Text.Json.JsonException or OperationCanceledException)
        {
            return $"Impossible de lire ce modpack ({ex.Message}). Vérifie le lien : il doit mener à un manifest.json de Felix Launcher.";
        }

        var name = string.IsNullOrWhiteSpace(manifest.Name) ? new Uri(url).Host : manifest.Name.Trim();
        var id = ServerProfiles.UniqueId(name, Servers.Select(s => s.Profile.Id));
        var item = new ServerItem(new ServerProfile { Id = id, Name = name, ManifestUrl = url });

        Servers.Add(item);
        RemoveServerCommand.RaiseCanExecuteChanged();
        LogLine($"Serveur ajouté : {name}");
        SelectedServer = item; // change de serveur et enregistre
        return null;
    }

    private Task RemoveServerAsync()
    {
        if (IsBusy || SelectedServer is null || Servers.Count <= 1)
            return Task.CompletedTask;

        var removed = SelectedServer;
        _switching = true;
        Servers.Remove(removed);
        SelectedServer = Servers[0];
        _switching = false;
        RemoveServerCommand.RaiseCanExecuteChanged();
        LogLine($"Serveur retiré de la liste : {removed.Name} (ses fichiers restent dans {removed.Profile.ResolveGameDir()}).");
        return SwitchServerAsync();
    }

    private async Task SwitchServerAsync()
    {
        if (SelectedServer is null || IsBusy)
            return;

        GameDir = SelectedServer.Profile.ResolveGameDir();
        SaveSettings();
        _manifest = null;
        Files.Clear();
        FilesTitle = "Fichiers du modpack";
        _packInfo = "Chargement…";
        _liveStatus = "";
        ServerAddress = SelectedServer.Profile.ManifestUrl;
        ServerMotd = "";
        ServerPlayers = "";
        StepText = "";
        RaiseCaption();
        LogLine($"Serveur : {SelectedServer.Name} · dossier du jeu : {GameDir}");
        await RefreshAsync();
    }

    private void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LogLine($"Impossible d'ouvrir le dossier : {ex.Message}");
        }
    }

    // ---------------------------------------------------------------- mises à jour du launcher

    private async Task CheckUpdateAsync(bool manual)
    {
        if (manual)
            UpdateStatusText = "Recherche en cours…";

        var current = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0);
        LauncherUpdate? update;
        try
        {
            update = await _services.Updates.CheckAsync(current);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            if (manual)
                UpdateStatusText = "Impossible de vérifier pour l'instant. Vérifie ta connexion.";
            return;
        }

        if (update is null)
        {
            if (manual)
                UpdateStatusText = $"Tu as la dernière version ({AppServices.CurrentVersionText}).";
            return;
        }

        _update = update;
        UpdateText = $"Nouvelle version disponible : {update.Version}";
        UpdateStatusText = UpdateText;
        UpdateVisible = true;
        LogLine($"Nouvelle version du launcher : {update.Version}");
    }

    /// <summary>
    /// Passe le relais au démarreur : il télécharge la nouvelle version et la relance.
    /// (Un programme ne peut pas se remplacer lui-même pendant qu'il tourne.)
    /// </summary>
    private void ApplyUpdate()
    {
        if (_update is null)
            return;

        try
        {
            if (_bridge.IsManaged)
            {
                _bridge.RunDetached("--update", "--yes", "--wait-pid", Environment.ProcessId.ToString());
                CloseApplication();
            }
            else
            {
                // lancé à la main (sans démarreur) : on ouvre la page des releases
                Process.Start(new ProcessStartInfo(AppConfig.ReleasesUrl) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            LogLine($"Impossible de lancer la mise à jour : {ex.Message}");
        }
    }

    // ---------------------------------------------------------------- installation (via le démarreur)

    private void LoadInstallInfo()
    {
        var info = _bridge.ReadInfo();
        _loadingInstall = true;
        InstallRoot = info.InstallRoot ?? LauncherPaths.DefaultInstallRoot;
        AutoUpdate = info.AutoUpdate;
        _loadingInstall = false;

        Raise(nameof(IsManaged));
        Raise(nameof(IsNotManaged));
        CreateShortcutsCommand.RaiseCanExecuteChanged();
        RemoveShortcutsCommand.RaiseCanExecuteChanged();
    }

    private async Task RunBootstrapCommandAsync(string? successMessage, params string[] arguments)
    {
        if (!_bridge.IsManaged)
            return;
        try
        {
            var code = await _bridge.RunAsync(arguments);
            if (code != 0)
                LogLine($"Le démarreur a répondu avec le code {code} ({string.Join(' ', arguments)}).");
            else if (successMessage is not null)
                LogLine(successMessage);
        }
        catch (Exception ex)
        {
            LogLine($"Impossible de contacter le démarreur : {ex.Message}");
        }
    }

    /// <summary>Déplace l'installation : le launcher se ferme, le démarreur déplace les fichiers puis le relance.</summary>
    public void MoveInstall(string newFolder)
    {
        if (!_bridge.IsManaged)
            return;
        try
        {
            LogLine($"Déplacement de l'installation vers {newFolder}…");
            _log.Flush();
            _bridge.RunDetached("--move-install", newFolder, "--wait-pid", Environment.ProcessId.ToString(), "--yes");
            CloseApplication();
        }
        catch (Exception ex)
        {
            LogLine($"Impossible de déplacer l'installation : {ex.Message}");
        }
    }

    private void Uninstall()
    {
        if (!_bridge.IsManaged)
            return;
        try
        {
            LogLine("Désinstallation…");
            _log.Flush();
            var arguments = new List<string> { "--uninstall", "--wait-pid", Environment.ProcessId.ToString(), "--yes" };
            if (DeleteGameData)
                arguments.Add("--delete-game-data");
            _bridge.RunDetached(arguments.ToArray());
            CloseApplication();
        }
        catch (Exception ex)
        {
            LogLine($"Impossible de lancer la désinstallation : {ex.Message}");
        }
    }

    private static void CloseApplication()
    {
        if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
    }

    // ---------------------------------------------------------------- journal

    /// <summary>Ajoute une ligne au journal (utilisable depuis n'importe quel thread).</summary>
    private void LogLine(string text) => _log.Add($"[{DateTime.Now:HH:mm:ss}] {text}");

    private void LogGameLine(string line) => _log.Add(line);

    /// <summary>Appelé 4 fois par seconde : transfère un paquet de lignes vers l'affichage.</summary>
    private void DrainLog()
    {
        var batch = new List<string>();
        if (_log.Drain(batch, 400) == 0)
        {
            _log.Flush();
            return;
        }

        foreach (var line in batch)
            _visibleLog.Enqueue(line);
        while (_visibleLog.Count > MaxVisibleLogLines)
            _visibleLog.Dequeue();

        LogText = string.Join("\n", _visibleLog);
        _log.Flush();
    }

    private static string Capitalize(string text) =>
        string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
