using System.Diagnostics;
using System.Text.Json;

namespace Felix.Launcher;

/// <summary>Les réglages d'installation, lus dans bootstrap.json (fichier géré par le démarreur).</summary>
public sealed record InstallInfo(string? InstallRoot, bool AutoUpdate);

/// <summary>
/// Pont vers le démarreur : le launcher ne modifie jamais l'installation lui-même, il demande au démarreur
/// (déplacer, désinstaller, raccourcis, mises à jour automatiques). Les commandes sont décrites dans le README du démarreur.
/// </summary>
public sealed class BootstrapBridge
{
    private readonly StartupArgs _args;

    public BootstrapBridge(StartupArgs args) => _args = args;

    public string? BootstrapperPath => _args.Bootstrapper;

    public bool IsManaged => !string.IsNullOrEmpty(BootstrapperPath) && File.Exists(BootstrapperPath);

    public InstallInfo ReadInfo()
    {
        var root = _args.InstallRoot;
        var autoUpdate = true;
        try
        {
            if (!string.IsNullOrEmpty(_args.BootstrapConfig) && File.Exists(_args.BootstrapConfig))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(_args.BootstrapConfig));
                var element = document.RootElement;
                if (element.TryGetProperty("installRoot", out var r) && r.ValueKind == JsonValueKind.String)
                    root = r.GetString() ?? root;
                if (element.TryGetProperty("autoUpdate", out var a) && a.ValueKind == JsonValueKind.False)
                    autoUpdate = false;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            // fichier illisible : on garde les valeurs par défaut
        }
        return new InstallInfo(root, autoUpdate);
    }

    /// <summary>Lance une commande du démarreur sans fenêtre et attend sa fin. Retourne son code de sortie.</summary>
    public Task<int> RunAsync(params string[] arguments) => Task.Run(() =>
    {
        using var process = Process.Start(CreateInfo(arguments));
        if (process is null)
            return -1;
        return process.WaitForExit(60_000) ? process.ExitCode : -2;
    });

    /// <summary>Lance une commande du démarreur sans l'attendre (le launcher va se fermer juste après).</summary>
    public void RunDetached(params string[] arguments)
    {
        Process.Start(CreateInfo(arguments))?.Dispose();
    }

    private ProcessStartInfo CreateInfo(string[] arguments)
    {
        var info = new ProcessStartInfo(BootstrapperPath!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);
        return info;
    }
}
