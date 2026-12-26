using System.Globalization;
using AssessmentAssistent.Akten;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Demo;

/// <summary>
/// Im Demo-Modus arbeitet die App mit einer eigenen Datei voller erfundener Kunden, im Ordner «demo» des Datenordners.
/// In der echten Datenbank ändert sich dabei nur der Merker «Demo an seit». Vorbild ist DemoMode.cs aus Release Master.
/// </summary>
public sealed class DemoModus(Datenbank echt, string datenordner)
{
    private const string SeitMerker = "demo_seit", VollstaendigMerker = "demo_vollstaendig";

    private readonly Lock _sperre = new();
    private readonly string _ordner = Path.Combine(datenordner, "demo");
    private volatile Datenbank? _demo;

    public Datenbank Echt { get; } = echt;

    /// <summary>Womit neue Anfragen arbeiten. Eine laufende Anfrage behält ihre Datenbank bis zum Ende.</summary>
    public Datenbank Aktuell => _demo ?? Echt;

    public bool Aktiv => _demo is not null;

    public DateTime? Seit =>
        Merker(Echt, SeitMerker) is { } seit ? DateTime.Parse(seit, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) : null;

    /// <summary>Beim Start der App: War die Demo eingeschaltet, geht sie weiter. Gibt eine Meldung zurück, wenn das nicht klappt.</summary>
    public string? Fortsetzen()
    {
        lock (_sperre)
        {
            string? meldung = null;
            if (Merker(Echt, SeitMerker) is not null)
            {
                try
                {
                    _demo = Vorhandene() ?? Bauen();
                }
                catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException or Abgelehnt)
                {
                    // Lieber ohne Demo starten als gar nicht.
                    SetzeMerker(Echt, SeitMerker, null);
                    meldung = $"Demo-Modus beendet, die Demo-Daten liessen sich nicht öffnen: {e.Message}";
                }
            }
            Aufraeumen();
            return meldung;
        }
    }

    /// <summary>Schaltet erst um, wenn die Demo-Daten vollständig sind.</summary>
    public void Einschalten()
    {
        lock (_sperre)
        {
            if (Aktiv) throw new Abgelehnt(409, "Der Demo-Modus ist schon eingeschaltet.");
            var demo = Bauen();
            SetzeMerker(Echt, SeitMerker, DateTime.UtcNow.AlsText());
            _demo = demo;
            Aufraeumen();
        }
    }

    public void Zuruecksetzen()
    {
        lock (_sperre)
        {
            if (!Aktiv) throw NichtAktiv();
            _demo = Bauen();
            Aufraeumen();
        }
    }

    public void Beenden()
    {
        lock (_sperre)
        {
            if (!Aktiv) throw NichtAktiv();
            SetzeMerker(Echt, SeitMerker, null);
            _demo = null;
            Aufraeumen();
        }
    }

    private static Abgelehnt NichtAktiv() => new(409, "Der Demo-Modus ist nicht eingeschaltet.");

    private string[] Dateien() => Directory.Exists(_ordner) ? Directory.GetFiles(_ordner, "demo-*.db") : [];

    /// <summary>Die zuletzt gebaute Datei, ausser ihr Aufbau wurde unterbrochen.</summary>
    private Datenbank? Vorhandene()
    {
        if (Dateien().Order(StringComparer.Ordinal).LastOrDefault() is not { } datei) return null;
        var demo = new Datenbank(datei) { IstDemo = true, Journal = Echt.Journal };
        demo.Anlegen();
        return Merker(demo, VollstaendigMerker) is null ? null : demo;
    }

    private Datenbank Bauen()
    {
        Directory.CreateDirectory(_ordner);
        var demo = new Datenbank(Path.Combine(_ordner, $"demo-{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}.db")) { IstDemo = true, Journal = Echt.Journal };
        try
        {
            demo.Anlegen();
            DemoDaten.Fuellen(demo);
            SetzeMerker(demo, VollstaendigMerker, "ja");
            return demo;
        }
        catch
        {
            Loeschen(demo.Datei);
            throw;
        }
    }

    /// <summary>Löscht alle Demo-Dateien ausser der aktuellen. Was noch offen ist, verschwindet beim nächsten Mal.</summary>
    private void Aufraeumen()
    {
        foreach (var datei in Dateien())
            if (datei != _demo?.Datei) Loeschen(datei);
    }

    private static void Loeschen(string datei)
    {
        foreach (var f in new[] { datei, datei + "-wal", datei + "-shm", datei + "-journal" })
        {
            try { File.Delete(f); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private static string? Merker(Datenbank db, string name)
    {
        using var v = db.Oeffnen();
        return v.Lies("SELECT wert FROM einstellung WHERE schluessel=$1", r => r.GetString(0), name).SingleOrDefault();
    }

    private static void SetzeMerker(Datenbank db, string name, string? wert)
    {
        using var v = db.Oeffnen();
        if (wert is null) v.Fuehre("DELETE FROM einstellung WHERE schluessel=$1", name);
        else v.Fuehre("INSERT INTO einstellung(schluessel, wert) VALUES($1, $2)", name, wert);
    }
}
