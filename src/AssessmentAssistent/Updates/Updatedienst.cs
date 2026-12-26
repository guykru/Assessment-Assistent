using System.ComponentModel;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Start;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Updates;

public sealed record Fund(string Version, string Notizen, DateTime Veroeffentlicht, long Groesse);

public sealed record Updatestand(string Version, bool SchluesselVorhanden, bool SchluesselAenderbar, bool ImContainer, string? LetztesErgebnis);

/// <summary>Sucht, lädt, prüft und übergibt Updates. Nichts davon geschieht ohne Klick.</summary>
public sealed class Updatedienst(Updatequelle quelle, GitHubReleases github, ISchluesselablage ablage, IInstallierer installierer,
    DemoModus demo, Umgebung umgebung, Schreibsperre sperre, ILogger<Updatedienst> log)
{
    private const string Merker = "update_auf";
    private static readonly TimeSpan WarteAufImport = TimeSpan.FromMinutes(2);

    private readonly SemaphoreSlim _einzeln = new(1, 1);
    private readonly string _ordner = Path.Combine(Path.GetDirectoryName(demo.Echt.Datei)!, "updates");
    private volatile Release? _gefunden;
    private string? _ergebnis;

    public Updatestand Stand() => new(quelle.Installiert, ablage.Vorhanden, ablage.Aenderbar, umgebung.ImContainer, _ergebnis);

    public void SpeichereSchluessel(string? eingabe)
    {
        PruefeAblage();
        ablage.Speichern(Schluesselart.GitHub.Geprueft(eingabe));
    }

    public void EntferneSchluessel()
    {
        PruefeAblage();
        ablage.Entfernen();
    }

    public async Task<Fund?> Suchen(CancellationToken ct)
    {
        PruefeDemo();
        _gefunden = null;
        _gefunden = await github.Neueste(quelle, Schluessel(), ct);
        return _gefunden is { } r ? new(r.Version, r.Notizen, r.Veroeffentlicht, r.Groesse) : null;
    }

    /// <summary>Gibt im Container die Befehle zurück, die das Update abschliessen. Sonst ist das Setup gestartet und die App muss sich beenden.</summary>
    public async Task<string[]?> Aktualisieren(CancellationToken ct)
    {
        PruefeDemo();
        if (!_einzeln.Wait(0, CancellationToken.None)) throw new Abgelehnt(409, "Das Update läuft schon.");
        try
        {
            var release = _gefunden ?? throw new Abgelehnt(409, "Bitte zuerst nach Updates suchen.");
            installierer.Pruefe();
            var datei = await LadeGeprueft(release, ct);
            try
            {
                if (umgebung.ImContainer)
                {
                    Sichern();
                    return [$"docker load -i daten/updates/{Path.GetFileName(datei)}", "docker compose up -d"];
                }
                await Uebergeben(datei, release.Version);
                return null;
            }
            catch
            {
                File.Delete(datei);
                throw;
            }
        }
        finally { _einzeln.Release(); }
    }

    /// <summary>Beim Start der App: Hat das letzte Update geklappt? Danach aufräumen.</summary>
    public void NachStart()
    {
        using (var v = demo.Echt.Oeffnen())
        {
            if (v.Lies("SELECT wert FROM einstellung WHERE schluessel=$1", r => r.GetString(0), Merker).SingleOrDefault() is { } auf)
            {
                _ergebnis = Versionen.IstNeuer(auf, quelle.Installiert)
                    ? $"Das Update auf Version {auf} hat nicht geklappt. Version {quelle.Installiert} läuft weiter."
                    : $"Aktualisiert auf Version {quelle.Installiert}.";
                Vergiss(v);
            }
        }
        try
        {
            demo.Echt.EntferneAlteSicherung();
            // Im Container wartet die geladene Datei auf den Befehl, der sie einspielt.
            if (Directory.Exists(_ordner))
                foreach (var f in Directory.GetFiles(_ordner))
                    if (!umgebung.ImContainer || Path.GetFileName(f) == quelle.Dateiname(quelle.Installiert)) File.Delete(f);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log.LogWarning(e, "Reste des letzten Updates lassen sich nicht löschen"); }
        installierer.Aufraeumen();
    }

    private async Task<string> LadeGeprueft(Release release, CancellationToken ct)
    {
        if (Directory.Exists(_ordner)) Directory.Delete(_ordner, recursive: true);
        Directory.CreateDirectory(_ordner);
        var datei = Path.Combine(_ordner, quelle.Dateiname(release.Version));
        try
        {
            var schluessel = Schluessel();
            using var sig = new MemoryStream();
            await github.Datei(quelle, release.Signatur, schluessel, sig, ct);
            await using (var ziel = File.Create(datei)) await github.Datei(quelle, release.Datei, schluessel, ziel, ct);

            var angaben = Signatur.Pruefe(datei, System.Text.Encoding.UTF8.GetString(sig.ToArray()), quelle.Vertraute);
            if (angaben.Version != release.Version || !Versionen.IstNeuer(angaben.Version, quelle.Installiert))
                throw new Abgelehnt(409, "Die Datei gehört nicht zur angebotenen Version. Das Update wird nicht installiert.");
            return datei;
        }
        catch
        {
            File.Delete(datei);
            throw;
        }
    }

    private async Task Uebergeben(string datei, string version)
    {
        await sperre.Schliessen(WarteAufImport);
        try
        {
            Sichern();
            using (var v = demo.Echt.Oeffnen()) v.Fuehre("INSERT OR REPLACE INTO einstellung(schluessel, wert) VALUES($1, $2)", Merker, version);
            try { installierer.Starte(datei, version); }
            catch (Exception e) when (e is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException or System.Xml.XmlException)
            {
                log.LogError(e, "Update auf Version {Version} liess sich nicht starten", version);
                using (var v = demo.Echt.Oeffnen()) Vergiss(v);
                throw new Abgelehnt(409, $"Das Update liess sich nicht starten. Version {quelle.Installiert} läuft weiter.");
            }
        }
        catch
        {
            sperre.Oeffnen();
            throw;
        }
    }

    private void Sichern()
    {
        try { demo.Echt.Sichern(quelle.Installiert); }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException)
        {
            log.LogError(e, "Sicherung vor dem Update gescheitert");
            throw new Abgelehnt(409, "Die Sicherung der Akten ist gescheitert. Das Update wurde nicht gestartet.");
        }
    }

    private string Schluessel() => ablage.Lesen() ?? throw new Abgelehnt(409, ablage.Aenderbar
        ? "Bitte zuerst den Leseschlüssel eintragen." : "Der Leseschlüssel fehlt. Die Anleitung steht in LIESMICH.md bei docker-compose.yml.");

    private void PruefeAblage()
    {
        PruefeDemo();
        if (!ablage.Aenderbar) throw new Abgelehnt(409, "Den Leseschlüssel bekommt der Container aus einer Datei. Die Anleitung steht in LIESMICH.md bei docker-compose.yml.");
    }

    private void PruefeDemo()
    {
        if (demo.Aktiv) throw new Abgelehnt(409, "Im Demo-Modus sind Updates gesperrt.");
    }

    private static void Vergiss(SqliteConnection v) => v.Fuehre("DELETE FROM einstellung WHERE schluessel=$1", Merker);
}
