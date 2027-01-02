using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

/// <summary>Ein ZIP beim falschen Kunden muss sich ohne Rest wieder entfernen lassen.</summary>
public sealed class ImportEntfernenTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly Aktenablage _akten;
    private readonly Importe _importe;
    private readonly Bewertungen _bewertungen;
    private readonly Bearbeitungen _bearbeitungen;
    private readonly long _id;

    private static readonly Regelsatz Satz = new("0.4", [new("DEF-001", "Titel", "defender", ["citrix-worker"], new(["defender/Wert"], Vergleich.Gleich, ["1"]), [], null,
        Schwere.Hoch, "Weil.", "Tun.", "https://example.com/a", new(2026, 12, 6), false)], []);

    public ImportEntfernenTests()
    {
        (_akten, _importe, _bewertungen, _bearbeitungen) = (new(_test.Db), new(_test.Db), new(_test.Db), new(_test.Db));
        _id = _akten.Anlegen("Muster AG").Id;
    }

    public void Dispose() => _test.Dispose();

    private static object Ereignis(string quelle) => new
    {
        TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00", Protokolle = Array.Empty<object>(), Quellen = Array.Empty<object>(), Gruppen = Array.Empty<object>(),
        Weitere = new[] { new { Quelle = quelle, Id = 7, Protokoll = "System", Stufe = "Warnung", Anzahl = 3 } },
    };

    private long Importiere(string modus, string beginn, params (string Name, object Wert)[] systeme)
    {
        var zip = systeme.Aggregate(new ZipBauer().Modus(modus).Beginn(beginn), (b, s) => b.Bereich(s.Name, "defender", new { s.Wert }).Bereich(s.Name, "ereignis", Ereignis("Dienst-" + s.Name)));
        _importe.Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        if (modus == "Worker" || _akten.Hole(_id).Stand != Aktenstand.ImportOffen) _bewertungen.Bewerten(_id, Satz);
        return _importe.Alle(_id).Max(i => i.Id);
    }

    private Befund Befund() => Assert.Single(_bearbeitungen.Befunde(_id));

    [Fact]
    public void Liste_nennt_Systeme_und_Daten()
    {
        Importiere("Worker", "2026-12-01T09:00:00", ("CTX-W002", 1), ("CTX-W001", 1));
        Importiere("Verwaltungsserver", "2026-12-02T09:00:00", ("SRV-V01", 1));
        Importiere("Worker", "2026-12-03T09:00:00", ("CTX-W002", 1));
        var alle = _importe.Alle(_id);
        Assert.Equal(["Worker: CTX-W001, CTX-W002", "Verwaltungsserver: SRV-V01", "Worker: CTX-W002"], alle.Select(i => $"{i.Modus}: {string.Join(", ", i.Systeme.Select(s => s.Name))}"));
        Assert.Equal(new DateTime(2026, 12, 1, 9, 0, 0), alle[0].Beginn);
        Assert.Equal(DateTime.UtcNow, alle[0].Importiert, TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void Liste_nennt_Rolle_und_was_nicht_antwortete()
    {
        var zip = new ZipBauer().Format(2).Modus("Verwaltungsserver").Rolle("Server").Bereich("A-FILES", "defender", new { }, "teilweise", "Recht fehlt")
            .Rolle("Worker").Bereich("CTX-W004", "defender", null, "nicht gelesen", "Antwortet nicht").Bereich("CTX-W004", "version", null, "nicht gelesen", "Antwortet nicht").Bereich("CTX-W001", "defender", new { });
        _importe.Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), false);
        Assert.Equal([new("CTX-W001", "Worker", ""), new("CTX-W004", "Worker", "Antwortet nicht"), new Importsystem("A-FILES", "Server", "")], Assert.Single(_importe.Alle(_id)).Systeme);
    }

    [Fact]
    public void Der_Rest_wird_neu_bewertet()
    {
        Importiere("Worker", "2026-12-05T09:00:00", ("CTX-W001", 1));
        var falsch = Importiere("Worker", "2026-12-01T09:00:00", ("FREMD-W01", 0));
        Assert.Equal(Status.Abweichend, Befund().Ergebnis.Status);
        _importe.Entfernen(_id, falsch, Satz);
        Assert.Equal(["CTX-W001"], _importe.Daten(_id).Select(s => s.System));
        Assert.Equal((Status.Erfuellt, 1), (Befund().Ergebnis.Status, Befund().Ergebnis.Einzeln.Count));
        Assert.Equal((Aktenstand.BerichtBereit, new DateTime(2026, 12, 5, 9, 0, 0)), (_akten.Hole(_id).Stand, _akten.Hole(_id).DatenVom));
    }

    [Fact]
    public void Ohne_Worker_steht_die_Akte_wieder_am_Anfang()
    {
        var falsch = Importiere("Worker", "2026-12-01T09:00:00", ("FREMD-W01", 0));
        _bearbeitungen.Speichern(_id, "DEF-001", "Eigener Titel", null, null);
        _bearbeitungen.Waehlen(_id, ["DEF-001"]);
        _importe.Entfernen(_id, falsch, Satz);
        Assert.Equal((Aktenstand.ImportOffen, null), (_akten.Hole(_id).Stand, _akten.Hole(_id).DatenVom));
        Assert.Null(_bewertungen.Aktuelle(_id));
        Assert.Empty(_bearbeitungen.Gewaehlt(_id));
        Importiere("Worker", "2026-12-02T09:00:00", ("CTX-W001", 0));
        Assert.Equal("Eigener Titel", Befund().Titel); // Texte des Beraters bleiben
    }

    /// <summary>Das zentrale Lesen kann einen Worker als gewöhnlichen Server erkennen. Dann ist kein Worker mehr da.</summary>
    [Fact]
    public void Wird_der_letzte_Worker_zum_Server_bleibt_keine_alte_Bewertung()
    {
        Importiere("Worker", "2026-12-01T09:00:00", ("CTX-W001", 0));
        _bearbeitungen.Speichern(_id, "DEF-001", "Eigener Titel", null, null);
        _bearbeitungen.Waehlen(_id, ["DEF-001"]);
        var zip = new ZipBauer().Format(2).Modus("Verwaltungsserver").Beginn("2026-12-02T09:00:00").Rolle("Server").Bereich("CTX-W001", "defender", new { Wert = 0 });
        _importe.Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true, Satz);
        Assert.Equal((Status.NichtPruefbar, 0), (Befund().Ergebnis.Status, Befund().Ergebnis.Einzeln.Count)); // Die Regel gilt nur für Worker
        Assert.Empty(_bearbeitungen.Gewaehlt(_id));
        Importiere("Worker", "2026-12-03T09:00:00", ("CTX-W002", 0));
        Assert.Equal("Eigener Titel", Befund().Titel);
    }

    [Fact]
    public void Eine_Annahme_behaelt_nichts_aus_einem_entfernten_Import()
    {
        Importiere("Worker", "2026-12-01T09:00:00", ("CTX-W001", 0));
        var falsch = Importiere("Worker", "2026-12-02T09:00:00", ("FREMD-W01", 0));
        _bearbeitungen.Akzeptieren(_id, "DEF-001", "Grund");
        _importe.Entfernen(_id, falsch, Satz);
        Assert.True(Befund().Akzeptiert);
        falsch = Importiere("Worker", "2026-12-03T09:00:00", ("FREMD-W01", "FREMDWERT"));
        _bearbeitungen.Akzeptieren(_id, "DEF-001", "Grund zwei");
        _importe.Entfernen(_id, falsch, Satz);
        Assert.Equal((true, "Grund zwei"), (Befund().Akzeptiert, Befund().AkzeptiertWeil)); // Was blieb, war angenommen
        Assert.Equal(0, _test.Zahl("SELECT COUNT(*) FROM bearbeitung WHERE akzeptiert_bei_wert LIKE '%FREMDWERT%'"));
    }

    [Fact]
    public void Es_bleibt_kein_Rest_in_der_Datei()
    {
        Importiere("Worker", "2026-12-01T09:00:00", ("CTX-W001", 1));
        var falsch = Importiere("Worker", "2026-12-02T09:00:00", ("FREMD-W01", "FREMDWERT"));
        _bearbeitungen.Akzeptieren(_id, "DEF-001", "Grund");
        _test.Db.Schreiben(v => KiHinweise.Speichern(v, _id, new("Dienst-FREMD-W01", 7), new("Ursache", "Empfehlung", "Modell")));
        _test.Db.Schreiben(v => KiHinweise.Speichern(v, _id, new("Dienst-CTX-W001", 7), new("Ursache", "Empfehlung", "Modell")));
        _test.Db.Sichern("0.1.0");
        _importe.Entfernen(_id, falsch, Satz);
        Assert.Equal(1, _test.Zahl("SELECT COUNT(*) FROM ki_hinweis"));
        TestDatenbank.SchliesseVerbindungen(_test.Db);
        foreach (var datei in Directory.GetFiles(Path.GetDirectoryName(_test.Db.Datei)!))
            Assert.DoesNotContain("FREMD", Encoding.UTF8.GetString(File.ReadAllBytes(datei)));
    }

    [Fact]
    public void Nach_dem_Ersetzen_bleibt_kein_Rest_der_alten_Daten()
    {
        Importiere("Worker", "2026-12-01T09:00:00", ("CTX-W001", "ALTWERT"));
        Importiere("Worker", "2026-12-02T09:00:00", ("CTX-W001", 1));
        _test.Db.Sichern("0.2.0"); // Die Kopie vom letzten Update enthält den alten Stand auch
        _importe.BereinigeNachErsetzen();
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(_test.Db.Datei)!, "sicherung-*"));
        Assert.Equal(1, _test.Zahl("SELECT COUNT(*) FROM bewertung"));
        TestDatenbank.SchliesseVerbindungen(_test.Db);
        foreach (var datei in Directory.GetFiles(Path.GetDirectoryName(_test.Db.Datei)!))
            Assert.DoesNotContain("ALTWERT", Encoding.UTF8.GetString(File.ReadAllBytes(datei)));
    }

    [Fact]
    public void Anderer_Mandant_faellt_beim_Ersetzen_auf()
    {
        ZipInhalt Zip(string mandant, string beginn) => SammlerZip.Lesen(new MemoryStream(new ZipBauer().Modus("EntraId").Beginn(beginn).Bereich("Mandant", "entra", new { MandantId = mandant }).Bauen()));
        _importe.Importieren(_id, Zip("1111", "2026-12-01T09:00:00"), false);
        Assert.Equal(["Mandant"], Assert.Throws<Abgelehnt>(() => _importe.Importieren(_id, Zip("1111", "2026-12-02T09:00:00"), false)).Ersetzt!);
        Assert.Equal(["Mandant (anderer Mandant als bisher)"], Assert.Throws<Abgelehnt>(() => _importe.Importieren(_id, Zip("2222", "2026-12-02T09:00:00"), false)).Ersetzt!);
    }

    [Fact]
    public void Abgeschlossene_Akte_bleibt_wie_sie_ist()
    {
        var nr = Importiere("Worker", "2026-12-01T09:00:00", ("CTX-W001", 1));
        _akten.SetzeStand(_id, Aktenstand.Abgeschlossen);
        Assert.Equal(409, Assert.Throws<Abgelehnt>(() => _importe.Entfernen(_id, nr, Satz)).Status);
        Assert.Single(_importe.Alle(_id));
    }

    [Fact]
    public void Import_eines_anderen_Kunden_bleibt_unberuehrt()
    {
        var nr = Importiere("Worker", "2026-12-01T09:00:00", ("CTX-W001", 1));
        var andere = _akten.Anlegen("Beispiel AG").Id;
        Assert.Equal(404, Assert.Throws<Abgelehnt>(() => _importe.Entfernen(andere, nr, Satz)).Status);
        Assert.Single(_importe.Alle(_id));
    }

    [Fact]
    public async Task Schnittstelle_nennt_Kunde_und_Systeme_und_entfernt()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        var zip = new ZipBauer().Bereich("CTX-W002", "defender", new { Wert = 1 }).Bereich("CTX-W001", "defender", new { Wert = 1 }).Bauen();
        var e = await (await c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(zip))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("Muster AG", "CTX-W001,CTX-W002"), (e.GetProperty("kunde").GetString(), string.Join(",", e.GetProperty("systeme").EnumerateArray())));
        var zeile = Assert.Single((await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/importe")).EnumerateArray());
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/akten/{id}/importe/{zeile.GetProperty("id").GetInt64()}")).StatusCode);
        Assert.Equal(0, (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/importe")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/akten/999/importe")).StatusCode);
    }
}
