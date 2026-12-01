using System.Collections.Concurrent;
using System.Text;

namespace Felix.Launcher;

/// <summary>
/// Journal du launcher et du jeu. Les lignes arrivent de n'importe quel thread (le jeu en écrit des milliers
/// au démarrage) : elles sont mises en file, écrites dans un fichier, puis l'interface les récupère par
/// petits paquets. Avant, chaque ligne recréait un texte de 80 000 caractères sur le thread de l'interface :
/// c'est ce qui figeait la fenêtre (« ne répond pas »).
/// </summary>
public sealed class LogBuffer
{
    private readonly ConcurrentQueue<string> _queue = new();
    private readonly object _fileLock = new();
    private StreamWriter? _writer;

    public string? Directory { get; private set; }

    /// <summary>Ouvre logs/launcher.log (l'ancien devient launcher.previous.log). Sans effet si impossible.</summary>
    public void OpenFile(string directory)
    {
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "launcher.log");
            if (File.Exists(path))
                File.Move(path, Path.Combine(directory, "launcher.previous.log"), overwrite: true);
            lock (_fileLock)
            {
                _writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite),
                    new UTF8Encoding(false)) { AutoFlush = false };
            }
            Directory = directory;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _writer = null; // pas de fichier de journal : on garde seulement l'affichage
        }
    }

    public void Add(string line)
    {
        _queue.Enqueue(line);
        lock (_fileLock)
        {
            try
            {
                _writer?.WriteLine(line);
            }
            catch (IOException)
            {
                // disque plein ou fichier verrouillé : sans importance pour le jeu
            }
        }
    }

    /// <summary>Récupère au plus <paramref name="max"/> lignes en attente.</summary>
    public int Drain(List<string> into, int max)
    {
        var count = 0;
        while (count < max && _queue.TryDequeue(out var line))
        {
            into.Add(line);
            count++;
        }
        return count;
    }

    public void Flush()
    {
        lock (_fileLock)
        {
            try
            {
                _writer?.Flush();
            }
            catch (IOException)
            {
                // ignoré
            }
        }
    }
}

/// <summary>
/// Transmet les messages de progression à l'interface au plus 10 fois par seconde
/// (sauf à chaque changement d'étape), pour ne jamais l'inonder.
/// </summary>
public sealed class ThrottledProgress<T> : IProgress<T>
{
    private readonly IProgress<T> _inner;
    private readonly Func<T, int> _stepOf;
    private long _lastTicks;
    private int _lastStep = int.MinValue;

    public ThrottledProgress(IProgress<T> inner, Func<T, int> stepOf)
    {
        _inner = inner;
        _stepOf = stepOf;
    }

    public void Report(T value)
    {
        var step = _stepOf(value);
        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lastTicks);
        if (step == Volatile.Read(ref _lastStep) && now - last < 100)
            return;
        Interlocked.Exchange(ref _lastTicks, now);
        Volatile.Write(ref _lastStep, step);
        _inner.Report(value);
    }
}

/// <summary>Écrit les plantages inattendus dans logs/crash.log pour qu'on puisse savoir ce qui s'est passé.</summary>
public static class CrashLog
{
    private static string? _directory;

    public static void Install(string installRoot)
    {
        _directory = Path.Combine(installRoot, "logs");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write("Plantage", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Write("Erreur dans une tâche", e.Exception);
            e.SetObserved();
        };
    }

    public static void Write(string title, Exception? exception)
    {
        if (_directory is null)
            return;
        try
        {
            System.IO.Directory.CreateDirectory(_directory);
            File.AppendAllText(
                Path.Combine(_directory, "crash.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {title}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // le journal de plantage ne doit jamais en provoquer un autre
        }
    }
}
