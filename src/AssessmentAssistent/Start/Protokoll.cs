using System.Globalization;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Start;

/// <summary>
/// Schreibt Warnungen und Fehler nach «app.log» im Datenordner, zusammen höchstens ein Megabyte.
/// Meldungen aus Ausnahmen stehen nur darin, wenn sie vom Betriebssystem oder von SQLite kommen: Andere können Namen aus den Akten nennen.
/// </summary>
public sealed class Protokoll(string datenordner) : ILoggerProvider
{
    public const string Dateiname = "app.log";
    private const int Hoechstens = 500_000;

    private readonly Lock _sperre = new();
    private readonly string _datei = Path.Combine(datenordner, Dateiname);

    public ILogger CreateLogger(string kategorie) => new Schreiber(this, kategorie);

    public void Schreibe(string text, Exception? fehler = null)
    {
        for (var e = fehler; e is not null; e = e.InnerException)
            text += $"\n  {e.GetType().FullName}{(e is IOException or UnauthorizedAccessException or SqliteException or System.Net.Sockets.SocketException ? ": " + e.Message : "")}\n{e.StackTrace}";
        lock (_sperre)
        {
            try
            {
                if (File.Exists(_datei) && new FileInfo(_datei).Length > Hoechstens) File.Move(_datei, Path.Combine(datenordner, "app-alt.log"), overwrite: true);
                File.AppendAllText(_datei, $"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} {text}\n");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // Ein volles Laufwerk darf die App nicht beenden
        }
    }

    public void Dispose() { }

    private sealed class Schreiber(Protokoll protokoll, string kategorie) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel stufe) => stufe >= LogLevel.Warning;
        public void Log<TState>(LogLevel stufe, EventId id, TState state, Exception? fehler, Func<TState, Exception?, string> text)
        {
            if (IsEnabled(stufe)) protokoll.Schreibe($"{stufe} {kategorie}: {text(state, null)}", fehler);
        }
    }
}
