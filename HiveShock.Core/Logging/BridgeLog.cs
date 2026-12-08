using System.Text;
using HiveShock.Configuration;

namespace HiveShock.Logging;

public enum LogLevel
{
    Info,
    Warn,
    Error,
}

/// <param name="Activity">Lo que cuenta el panel de actividad de esta línea (traducible), si cuenta algo.</param>
public sealed record LogEntry(DateTime Timestamp, LogLevel Level, string Message, ActivityEvent? Activity = null)
{
    public string Formatted => $"{Timestamp:HH:mm:ss} [{Level.ToString().ToUpperInvariant()}] {Message}";
}

/// <summary>Logs a consola + archivo diario. Emite <see cref="Logged"/> para la UI.</summary>
public static class BridgeLog
{
    private static readonly object Gate = new();
    private static StreamWriter? _writer;
    private static DateTime _day;
    private static string _path = "";

    public static string Path
    {
        get
        {
            lock (Gate)
            {
                return _path;
            }
        }
    }

    public static event Action<LogEntry>? Logged;

    public static void Init()
    {
        lock (Gate)
        {
            if (_writer != null)
            {
                return;
            }

            OpenLocked(DateTime.Now.Date);
        }
    }

    /// <summary>Abre (o crea) el archivo del día indicado. Llamar con <see cref="Gate"/> tomado.</summary>
    private static void OpenLocked(DateTime day)
    {
        var dir = System.IO.Path.Combine(AppPaths.AppDirectory, "logs");
        Directory.CreateDirectory(dir);
        var path = System.IO.Path.Combine(dir, $"HiveShock-{day:yyyyMMdd}.log");
        _writer = new StreamWriter(
            new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite),
            new UTF8Encoding(false))
        {
            AutoFlush = true,
        };
        _path = path;
        _day = day;
    }

    /// <summary>Un directo que pasa de medianoche sigue en el archivo del día nuevo.</summary>
    private static void RollOverLocked(DateTime now)
    {
        if (_writer == null || now.Date == _day)
        {
            return;
        }

        var old = _writer;
        try
        {
            OpenLocked(now.Date);
        }
        catch
        {
            // Si no se puede abrir el nuevo, se sigue escribiendo en el de ayer antes que perder líneas
            // (y no se reintenta en cada línea hasta el día siguiente).
            _day = now.Date;
            return;
        }

        try
        {
            old.Dispose();
        }
        catch
        {
            // ya cerrado
        }
    }

    public static void Info(string message) => Write(LogLevel.Info, message, null);

    public static void Warn(string message) => Write(LogLevel.Warn, message, null);

    public static void Error(string message) => Write(LogLevel.Error, message, null);

    /// <summary>Línea del registro (en español) que además se cuenta en el panel de actividad.</summary>
    public static void Info(string message, ActivityEvent activity) => Write(LogLevel.Info, message, activity);

    /// <inheritdoc cref="Info(string, ActivityEvent)"/>
    public static void Warn(string message, ActivityEvent activity) => Write(LogLevel.Warn, message, activity);

    /// <inheritdoc cref="Info(string, ActivityEvent)"/>
    public static void Error(string message, ActivityEvent activity) => Write(LogLevel.Error, message, activity);

    public static void Close()
    {
        lock (Gate)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }

    private static void Write(LogLevel level, string message, ActivityEvent? activity)
    {
        var entry = new LogEntry(DateTime.Now, level, message, activity);
        var line = $"{entry.Timestamp:yyyy-MM-dd HH:mm:ss} [{level.ToString().ToUpperInvariant()}] {message}";

        try
        {
            if (level == LogLevel.Error)
            {
                Console.Error.WriteLine(line);
            }
            else
            {
                Console.Out.WriteLine(line);
            }
        }
        catch
        {
            // consola puede no existir en WinExe
        }

        lock (Gate)
        {
            try
            {
                RollOverLocked(entry.Timestamp);
                _writer?.WriteLine(line);
            }
            catch
            {
                // no romper el bridge por fallo de disco
            }
        }

        try
        {
            Logged?.Invoke(entry);
        }
        catch
        {
            // no romper por handlers de UI
        }
    }
}
