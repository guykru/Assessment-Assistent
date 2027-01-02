using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class ImportTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly Aktenablage _akten;
    private readonly Importe _importe;
    private readonly long _id;

    public ImportTests()
    {
        _akten = new(_test.Db);
        _importe = new(_test.Db);
        _id = _akten.Anlegen("Muster AG").Id;
    }

    public void Dispose() => _test.Dispose();

    private static ZipBauer Zip(string modus, int wert, params string[] systeme) =>
        systeme.Aggregate(new ZipBauer().Modus(modus), (b, s) => b.Bereich(s, "defender", new { Wert = wert }));

    private static ZipBauer FuenfWorker() => Zip("Worker", 1, "CTX-W001", "CTX-W002", "CTX-W003", "CTX-W004", "CTX-W005");

    private Importergebnis Importiere(ZipBauer b, bool ersetzen = false) =>
        _importe.Importieren(_id, SammlerZip.Lesen(new MemoryStream(b.Bauen())), ersetzen);

    private static int Wert(SystemDaten s) => s.Daten["defender"].GetProperty("Wert").GetInt32();

    private Dictionary<string, long> Zeilen() => _test.Tabellen().ToDictionary(t => t, t => _test.Zahl($"SELECT COUNT(*) FROM {t}"));

    [Fact]
    public void Zwei_Modi_in_einer_Akte()
    {
        var erster = Importiere(Zip("Worker", 1, "CTX-W001", "CTX-W002"));
        Assert.Equal(("Worker", 2), (erster.Modus, erster.NeueSysteme));
        Assert.Equal(["Verwaltungsserver", "EntraId"], erster.FehlendeModi);

        Assert.Equal(["EntraId"], Importiere(Zip("Verwaltungsserver", 1, "SRV-01")).FehlendeModi);
        Assert.Equal([("CTX-W001", "Worker"), ("CTX-W002", "Worker"), ("SRV-01", "Verwaltungsserver")],
            _importe.Daten(_id).Select(s => (s.System, s.Modus)));
    }

    [Fact]
    public void Daten_kommen_unveraendert_zurueck()
    {
        var zip = SammlerZip.Lesen(new MemoryStream(Zip("Worker", 1, "CTX-W001").MitBom()
            .Bereich("CTX-W001", "fslogix", new { A = "ü" }, "teilweise", "Rechte fehlen", "A/B", "C")
            .Bereich("CTX-W001", "version", null, "nicht gelesen", "Modul fehlt").Bauen()));
        _importe.Importieren(_id, zip, false);

        var (vorher, nachher) = (Assert.Single(zip.Systeme), Assert.Single(_importe.Daten(_id)));
        Assert.Equal(JsonSerializer.Serialize(vorher.Bereiche.OrderBy(b => b.Key)), JsonSerializer.Serialize(nachher.Bereiche.OrderBy(b => b.Key)));
        Assert.Equal(JsonSerializer.Serialize(vorher.Daten.OrderBy(b => b.Key)), JsonSerializer.Serialize(nachher.Daten.OrderBy(b => b.Key)));
    }

    [Theory]
    [InlineData("\"1.14\"", "1.14")]
    [InlineData("\"<b>neu</b>\"", "")]
    [InlineData("7", "")]
    [InlineData(null, "")]
    public void Jeder_Import_nennt_die_Version_des_Sammlers(string? imZip, string erwartet)
    {
        var version = imZip is null ? "" : $"\"Version\":{imZip},";
        Importiere(Zip("Worker", 1, "CTX-W001").Datei("sammler.json", $$"""{"Format":1,{{version}}"Modus":"Worker","Beginn":"2026-12-24T08:00:00","Tage":14,"Administrator":true}"""));
        Assert.Equal(erwartet, Assert.Single(_importe.Alle(_id)).Sammler);
    }

    [Fact]
    public void Gleiches_ZIP_zweimal()
    {
        Importiere(FuenfWorker());
        var e = Assert.Throws<Abgelehnt>(() => Importiere(FuenfWorker(), ersetzen: true));
        Assert.Equal((409, "Dieses ZIP ist schon importiert."), (e.Status, e.Message));
    }

    [Fact]
    public void Gleiches_System_braucht_eine_Rueckfrage()
    {
        Importiere(FuenfWorker());
        var vorher = Zeilen();
        var e = Assert.Throws<Abgelehnt>(() => Importiere(Zip("Worker", 0, "ctx-w001", "CTX-W009")));
        Assert.Equal(409, e.Status);
        Assert.Equal(["CTX-W001"], e.Ersetzt);
        Assert.Equal(vorher, Zeilen());
    }

    [Fact]
    public void Zweiter_Stand_ersetzt_den_ersten()
    {
        Importiere(FuenfWorker());
        var e = Importiere(Zip("Worker", 0, "CTX-W001"), ersetzen: true);
        Assert.Equal(0, e.NeueSysteme);
        Assert.Equal(["CTX-W001"], e.Ersetzt);
        Assert.Equal([0, 1, 1, 1, 1], _importe.Daten(_id).Select(Wert));
    }

    /// <summary>Neue Daten neben einer alten Bewertung wären ein Widerspruch: Der Import gilt ganz oder gar nicht.</summary>
    [Fact]
    public void Scheitert_die_Bewertung_bleibt_auch_der_alte_Stand()
    {
        Importiere(FuenfWorker());
        var vorher = Zeilen();
        var kaputt = new Regelsatz("1.0", [new Regel("DEF-001", "Titel", "defender", ["gibt-es-nicht"], new(["defender/Wert"], Vergleich.Gleich, ["1"]), [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/q", new(2026, 12, 26), false)], []);
        var zip = SammlerZip.Lesen(new MemoryStream(Zip("Worker", 0, "CTX-W001").Bauen()));
        Assert.Throws<ArgumentException>(() => _importe.Importieren(_id, zip, true, kaputt));
        Assert.Equal(vorher, Zeilen());
        Assert.All(_importe.Daten(_id), s => Assert.Equal(1, Wert(s)));
        _importe.Importieren(_id, zip, true, kaputt with { Regeln = [] });
        Assert.Equal(1, _test.Zahl("SELECT COUNT(*) FROM bewertung"));
    }

    [Fact]
    public void Rueckfrage_nennt_Bereiche_die_beim_Ersetzen_wegfallen()
    {
        Importiere(new ZipBauer().Bereich("CTX-W002", "version", new { }).Bereich("CTX-W002", "defender", new { }).Bereich("CTX-W002", "fslogix", new { })
            .Bereich("CTX-W002", "ereignis", new { }).Bereich("CTX-W003", "defender", new { }));
        var e = Assert.Throws<Abgelehnt>(() => Importiere(new ZipBauer().Bereich("CTX-W002", "ereignis", new { }).Bereich("CTX-W003", "defender", new { A = 1 })));
        Assert.Equal(["CTX-W002 (danach ohne defender, fslogix, version)", "CTX-W003"], e.Ersetzt);
    }

    [Fact]
    public void Gleicher_Name_in_anderem_Modus_wird_nicht_ersetzt()
    {
        Importiere(Zip("Worker", 1, "SRV-01"));
        Assert.Empty(Importiere(Zip("Verwaltungsserver", 0, "SRV-01")).Ersetzt);
        Assert.Equal(2, _importe.Daten(_id).Count);
    }

    private static ZipBauer Zentral(string worker = "CTX-W001", string server = "FILES01", string eigener = "MGMT-01", int wert = 1) => new ZipBauer().Format(2).Modus("Verwaltungsserver")
        .Rolle("Worker").Bereich(worker, "defender", new { Wert = wert }).Rolle("Server").Bereich(server, "defender", new { Wert = wert }).Rolle("Verwaltungsserver").Bereich(eigener, "defender", new { Wert = wert });

    private IEnumerable<string> Bestand() => _importe.Daten(_id).Select(s => $"{s.System} {s.Modus} {Wert(s)}");

    [Fact]
    public void Zentrales_ZIP_mit_Worker_erfuellt_beide_Modi()
    {
        var e = Importiere(Zentral());
        Assert.Equal(3, e.NeueSysteme);
        Assert.Equal(["EntraId"], e.FehlendeModi);
        Assert.Equal(Aktenstand.InBewertung, _akten.Finde(_id)!.Stand);
        Assert.Equal(["CTX-W001 Worker 1", "FILES01 Server 1", "MGMT-01 Verwaltungsserver 1"], Bestand());
    }

    [Fact]
    public void Zentrales_ZIP_ohne_Worker_wird_bewertbar()
    {
        Assert.Equal(["Worker", "EntraId"], Importiere(new ZipBauer().Format(2).Modus("Verwaltungsserver").Rolle("Server").Bereich("FILES01", "defender", new { Wert = 1 })).FehlendeModi);
        Assert.Equal(Aktenstand.InBewertung, _akten.Finde(_id)!.Stand);
    }

    [Fact]
    public void Worker_aus_zentralem_Lauf_ersetzt_den_frueheren()
    {
        Importiere(Zip("Worker", 0, "CTX-W001", "CTX-W002"));
        Assert.Equal(["CTX-W001"], Assert.Throws<Abgelehnt>(() => Importiere(Zentral())).Ersetzt);
        Importiere(Zentral(), ersetzen: true);
        Assert.Equal(["CTX-W001 Worker 1", "CTX-W002 Worker 0", "FILES01 Server 1", "MGMT-01 Verwaltungsserver 1"], Bestand());
    }

    [Fact]
    public void Eigener_Server_steht_in_beiden_Rollen()
    {
        ZipBauer Eigener(int wert) => new ZipBauer().Format(3).Modus("Verwaltungsserver").Rolle("Server").Bereich("MGMT-01", "version", new { Wert = wert })
            .Rolle("Verwaltungsserver").Bereich("MGMT-01", "defender", new { Wert = wert });
        var e = Importiere(Eigener(1));
        Assert.Equal((1, "MGMT-01"), (e.NeueSysteme, Assert.Single(e.Systeme)));
        Assert.Equal([("Server", "version"), ("Verwaltungsserver", "defender")], _importe.Daten(_id).Select(s => (s.Modus, s.Daten.Keys.Single())));
        var zweiter = Importiere(Eigener(2), ersetzen: true);
        Assert.Equal((0, "MGMT-01"), (zweiter.NeueSysteme, Assert.Single(zweiter.Ersetzt)));
        Assert.All(_importe.Daten(_id), s => Assert.Equal(2, s.Daten.Values.Single().GetProperty("Wert").GetInt32()));
    }

    [Fact]
    public void Wechsel_zwischen_Worker_und_Server_ersetzt_nicht_aber_den_Verwaltungsserver()
    {
        Importiere(Zentral("A", "B", "C", 0));
        Assert.Equal(["A", "B"], Importiere(Zentral("B", "A", "D"), ersetzen: true).Ersetzt);
        Importiere(Zip("Worker", 2, "C"), ersetzen: true);
        Assert.Equal(["A Server 1", "B Worker 1", "C Verwaltungsserver 0", "C Worker 2", "D Verwaltungsserver 1"], Bestand());
    }

    [Fact]
    public void Rueckfrage_warnt_wenn_ein_Bereich_danach_fehlt()
    {
        Importiere(Zip("Worker", 0, "CTX-W001"));
        var e = Assert.Throws<Abgelehnt>(() => Importiere(new ZipBauer().Format(2).Modus("Verwaltungsserver").Rolle("Worker").Bereich("CTX-W001", "defender", null, "nicht gelesen", "Zugriff verweigert").Bereich("CTX-W001", "version", new { Build = "1" })));
        Assert.Equal(["CTX-W001 (danach ohne defender)"], e.Ersetzt);
    }

    [Fact]
    public void Datum_der_Akte_ist_das_der_aeltesten_geltenden_Sammlung()
    {
        Importiere(Zip("Worker", 1, "CTX-W001").Beginn("2026-11-01T08:00:00"));
        Importiere(Zip("Verwaltungsserver", 1, "SRV-01").Beginn("2026-12-01T08:00:00"));
        Assert.Equal(new DateTime(2026, 11, 1, 8, 0, 0), _akten.Finde(_id)!.DatenVom);
        Importiere(Zip("Worker", 1, "CTX-W001").Beginn("2026-12-20T08:00:00"), ersetzen: true);
        Assert.Equal(new DateTime(2026, 12, 1, 8, 0, 0), _akten.Finde(_id)!.DatenVom);
    }

    [Fact]
    public void Abgeschlossene_Akte_nimmt_nichts_an()
    {
        _akten.SetzeStand(_id, Aktenstand.Abgeschlossen);
        Assert.Equal(409, Assert.Throws<Abgelehnt>(() => Importiere(FuenfWorker())).Status);
        Assert.Empty(_importe.Daten(_id));
    }

    [Fact]
    public void Ohne_Worker_bleibt_Import_offen()
    {
        Importiere(Zip("Verwaltungsserver", 1, "SRV-01"));
        Assert.Equal(Aktenstand.ImportOffen, _akten.Finde(_id)!.Stand);
        Importiere(FuenfWorker());
        Assert.Equal(Aktenstand.InBewertung, _akten.Finde(_id)!.Stand);
    }

    [Fact]
    public void Import_in_unbekannte_Akte()
    {
        var zip = SammlerZip.Lesen(new MemoryStream(FuenfWorker().Bauen()));
        Assert.Equal(404, Assert.Throws<Abgelehnt>(() => _importe.Importieren(99, zip, false)).Status);
    }

    [Fact]
    public async Task Schnittstelle_importiert_und_fragt_nach()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        Task<HttpResponseMessage> Sende(byte[] zip, string frage = "") => c.PostAsync($"/api/akten/{id}/import{frage}", new ByteArrayContent(zip));

        // Fehler lässt die Akte unverändert
        var falsch = await Sende(FuenfWorker().Verfaelscht("systeme/CTX-W001/defender.json").Bauen());
        Assert.Equal(HttpStatusCode.BadRequest, falsch.StatusCode);
        Assert.StartsWith("Die Prüfsumme von", (await falsch.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString());
        Assert.Equal("ImportOffen", (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}")).GetProperty("stand").GetString());

        var gut = await Sende(FuenfWorker().Bauen());
        Assert.Equal(HttpStatusCode.OK, gut.StatusCode);
        Assert.Equal(5, (await gut.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("neueSysteme").GetInt32());

        var neuer = Zip("Worker", 0, "CTX-W001").Bauen();
        var frage = await Sende(neuer);
        Assert.Equal(HttpStatusCode.Conflict, frage.StatusCode);
        Assert.Equal("CTX-W001", (await frage.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ersetzt")[0].GetString());
        Assert.Equal(HttpStatusCode.OK, (await Sende(neuer, "?ersetzen=true")).StatusCode);
    }

    [Fact]
    public async Task Ungueltige_Anfrage_bekommt_eine_Meldung()
    {
        await using var app = new AppFactory();
        var a = await app.Client().PostAsync("/api/akten", new StringContent("{ kaputt", null, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, a.StatusCode);
        Assert.Equal("Die Anfrage ist ungültig.", (await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString());
    }
}
