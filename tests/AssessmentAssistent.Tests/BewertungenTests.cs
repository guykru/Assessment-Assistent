using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class BewertungenTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-regeln-").FullName;
    private readonly Bewertungen _bewertungen;
    private readonly Einstellungen _einstellungen;
    private readonly long _id;

    public BewertungenTests()
    {
        _bewertungen = new(_test.Db);
        _einstellungen = new(_test.Db);
        _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;
        File.WriteAllText(Path.Combine(_ordner, "STAND"), "1.0");
        Regel("DEF-001", "defender", "A", "hoch");
        Regel("DEF-002", "defender", "B", "mittel");
        Regel("DEF-003", "defender", "Fehlend", "tief");
        Regel("FSL-001", "fslogix", "A", "hoch");
        Regel("FSL-002", "fslogix", "A", "tief", "\nnur_wenn: { pfad: fslogix/A, vergleich: gleich, sollwert: 7 }");
    }

    public void Dispose()
    {
        _test.Dispose();
        Directory.Delete(_ordner, recursive: true);
    }

    private void Regel(string id, string bereich, string feld, string schwere, string zusatz = "", string titel = "Alter Titel") =>
        File.WriteAllText(Path.Combine(_ordner, id + ".yaml"), $"""
            id: {id}
            titel: {titel}
            bereich: {bereich}
            gilt_fuer: citrix-worker
            pfad: {bereich}/{feld}
            vergleich: gleich
            sollwert: 1
            schwere: {schwere}
            begruendung: Weil.
            massnahme: Tun.
            quelle: https://example.com/quelle
            stand_der_quelle: 2026-12-26{zusatz}
            """);

    private static byte[] Zip(string modus = "Worker") => new ZipBauer().Modus(modus)
        .Bereich("CTX-W001", "defender", new { A = 1, B = 0 }).Bereich("CTX-W001", "fslogix", new { A = 0 }).Bauen();

    private void Importiere(string modus = "Worker") =>
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(Zip(modus))), false);

    private static async Task<long> AkteMitImport(HttpClient c, string modus = "Worker")
    {
        var akte = await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>();
        var id = akte.GetProperty("id").GetInt64();
        (await c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(Zip(modus)))).EnsureSuccessStatusCode();
        return id;
    }

    private static Task<JsonElement> Befunde(HttpClient c, long id, string frage = "") => c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/befunde{frage}");

    [Fact]
    public async Task Import_bewertet_sofort()
    {
        await using var app = new AppFactory { Regelordner = _ordner };
        var c = app.Client();
        var b = await Befunde(c, await AkteMitImport(c));
        Assert.Equal("1.0", b.GetProperty("regelstand").GetString());
        Assert.Equal("2026-12-26T09:00:00", b.GetProperty("datenVom").GetString());
        Assert.Equal(["Erfuellt", "Abweichend", "NichtPruefbar", "Abweichend", "NichtAnwendbar"],
            b.GetProperty("befunde").EnumerateArray().Where(e => e.GetProperty("regel").GetProperty("bereich").GetString() != "programm").Select(e => e.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task Ohne_Worker_gibt_es_keine_Bewertung()
    {
        await using var app = new AppFactory { Regelordner = _ordner };
        var c = app.Client();
        var id = await AkteMitImport(c, "Verwaltungsserver");
        var b = await Befunde(c, id);
        Assert.Equal(JsonValueKind.Null, b.GetProperty("regelstand").ValueKind);
        Assert.Equal(0, b.GetProperty("befunde").GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync($"/api/akten/{id}/bewerten", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/akten/99/befunde")).StatusCode);
    }

    [Fact]
    public async Task Alte_Bewertung_bleibt_bei_neuen_Regeln()
    {
        var daten = Directory.CreateTempSubdirectory("aa-neustart-").FullName;
        try
        {
            long id;
            string vorher;
            await using (var app = new AppFactory { Regelordner = _ordner, Ordner = daten, OrdnerBehalten = true })
            {
                var c = app.Client();
                id = await AkteMitImport(c);
                var alt = await Befunde(c, id);
                Assert.Equal(JsonValueKind.Null, alt.GetProperty("veraltet").ValueKind);
                vorher = alt.GetProperty("befunde").GetRawText();
            }

            Regel("DEF-001", "defender", "B", "hoch", titel: "Neuer Titel");
            File.WriteAllText(Path.Combine(_ordner, "STAND"), "1.1");

            await using (var app = new AppFactory { Regelordner = _ordner, Ordner = daten, OrdnerBehalten = true })
            {
                var c = app.Client();
                var bisher = await Befunde(c, id);
                Assert.Equal(("1.0", vorher), (bisher.GetProperty("regelstand").GetString(), bisher.GetProperty("befunde").GetRawText()));
                const string hinweis = "Seit dieser Bewertung haben sich die Regeln geändert (Stand 1.0, jetzt 1.1).";
                Assert.Equal(hinweis, bisher.GetProperty("veraltet").GetString());
                Assert.Equal(hinweis, (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/berichte")).GetProperty("veraltet").GetString());
                (await c.PostAsync($"/api/akten/{id}/bewerten", null)).EnsureSuccessStatusCode();
                var neu = await Befunde(c, id);
                Assert.Equal("1.1", neu.GetProperty("regelstand").GetString());
                Assert.Equal(JsonValueKind.Null, neu.GetProperty("veraltet").ValueKind);
                var erster = neu.GetProperty("befunde")[0];
                Assert.Equal(("Neuer Titel", "Abweichend"), (erster.GetProperty("regel").GetProperty("titel").GetString(), erster.GetProperty("status").GetString()));
            }
        }
        finally
        {
            TestDatenbank.SchliesseVerbindungen(new Datenbank(Path.Combine(daten, "akten.db")));
            Directory.Delete(daten, recursive: true);
        }
    }

    [Fact]
    public void Zweimal_bewerten_ergibt_dasselbe()
    {
        Importiere();
        var satz = RegelLader.Laden(_ordner);
        var (a, b) = (_bewertungen.Bewerten(_id, satz), _bewertungen.Bewerten(_id, satz));
        Assert.NotEqual(a.Id, b.Id);
        Assert.Equal(a.RegelnSha256, b.RegelnSha256);
        Assert.Equal(JsonSerializer.Serialize(a.Ergebnisse), JsonSerializer.Serialize(b.Ergebnisse));
        Assert.Equal(JsonSerializer.Serialize(b), JsonSerializer.Serialize(_bewertungen.Aktuelle(_id)));
    }

    [Fact]
    public void Geaenderte_Regel_aendert_die_Pruefsumme()
    {
        Importiere();
        var vorher = _bewertungen.Bewerten(_id, RegelLader.Laden(_ordner)).RegelnSha256;
        Regel("DEF-001", "defender", "A", "hoch", titel: "Neuer Titel");
        Assert.NotEqual(vorher, _bewertungen.Bewerten(_id, RegelLader.Laden(_ordner)).RegelnSha256);
    }

    [Fact]
    public void Neuere_Sicherheitsliste_macht_die_Bewertung_veraltet()
    {
        Importiere();
        static Sicherheit.Sicherheitsliste Vom(int tag) => new(1, new(2026, 12, tag, 9, 0, 0, DateTimeKind.Utc), "Erfunden", []);
        var satz = RegelLader.Laden(_ordner);
        Regelsatz Mit(Sicherheit.Sicherheitsliste? l) => satz with { Programme = new([], l, l is null ? null : $"{l.Erstellt:dd}") };
        var b = _bewertungen.Bewerten(_id, Mit(Vom(20)));
        Assert.Null(Bewertungen.Veraltet(b, Mit(Vom(20))));
        Assert.Null(Bewertungen.Veraltet(b, Mit(null))); // nichts Neueres da
        Assert.Null(Bewertungen.Veraltet(b, Mit(Vom(19))));
        Assert.Equal("Seit dieser Bewertung gibt es eine neuere Sicherheitsliste (vom 21.12.2026).", Bewertungen.Veraltet(b, Mit(Vom(21))));
        Assert.Equal("Seit dieser Bewertung haben sich die Regeln geändert und gibt es eine neuere Sicherheitsliste (vom 21.12.2026).", Bewertungen.Veraltet(b with { RegelnSha256 = "" }, Mit(Vom(21))));
    }

    [Fact]
    public void Geaenderte_Ausnahme_aendert_die_Pruefsumme()
    {
        Importiere();
        var vorher = _bewertungen.Bewerten(_id, RegelLader.Laden(_ordner)).RegelnSha256;
        File.WriteAllText(Path.Combine(_ordner, "AUS-001.yaml"), "art: ausnahme\nid: AUS-001\nereignis: X/1\ncode: a\nquelle: https://example.com/a\nstand_der_quelle: 2026-12-26\n");
        Assert.NotEqual(vorher, _bewertungen.Bewerten(_id, RegelLader.Laden(_ordner)).RegelnSha256);
    }

    [Fact]
    public void Bewertung_aus_einer_Version_ohne_Ereignisregeln_bleibt_lesbar()
    {
        Importiere();
        var vorher = _bewertungen.Bewerten(_id, RegelLader.Laden(_ordner));
        using (var v = _test.Db.Oeffnen()) v.Fuehre("UPDATE ergebnis SET inhalt=json_remove(inhalt, '$.Auffaellig', '$.Regel.Ereignis')");
        Assert.Equal(JsonSerializer.Serialize(vorher), JsonSerializer.Serialize(_bewertungen.Aktuelle(_id)));
    }

    [Fact]
    public void Abgeschlossene_Akte_wird_nicht_neu_bewertet()
    {
        Importiere();
        new Aktenablage(_test.Db).SetzeStand(_id, Aktenstand.Abgeschlossen);
        Assert.Equal(409, Assert.Throws<Abgelehnt>(() => _bewertungen.Bewerten(_id, RegelLader.Laden(_ordner))).Status);
    }

    [Fact]
    public void Schwellen_werden_mitgespeichert()
    {
        Importiere();
        var satz = RegelLader.Laden(_ordner);
        _bewertungen.Bewerten(_id, satz);
        _einstellungen.Speichern(new Schwellen(MindestensWorker: 5));
        Assert.Equal(new Schwellen(5, 10, 180, 7), _einstellungen.Lesen());
        Assert.Equal(3, _bewertungen.Aktuelle(_id)!.Schwellen.MindestensWorker);
        Assert.Equal(5, _bewertungen.Bewerten(_id, satz).Schwellen.MindestensWorker);
    }

    [Theory]
    [InlineData(0, 10, 180)]
    [InlineData(3, 0, 180)]
    [InlineData(3, 10, -1)]
    public void Unsinnige_Schwellen_werden_abgelehnt(int worker, int anzahl, int tage)
    {
        Assert.Equal(400, Assert.Throws<Abgelehnt>(() => _einstellungen.Speichern(new(worker, anzahl, tage))).Status);
        Assert.Equal(new Schwellen(MindestensTage: 7), _einstellungen.Lesen());
    }

    [Fact]
    public async Task Zahlen_passen_zur_Liste()
    {
        await using var app = new AppFactory { Regelordner = _ordner };
        var c = app.Client();
        var id = await AkteMitImport(c);
        var zahlen = (await Befunde(c, id)).GetProperty("zahlen");
        var summe = 0;
        foreach (var bereich in new[] { "defender", "fslogix" })
            foreach (var status in Enum.GetNames<Status>())
            {
                var liste = await Befunde(c, id, $"?bereich={bereich}&status={status}");
                var zahl = zahlen.GetProperty(bereich).GetProperty(status).GetInt32();
                Assert.Equal(zahl, liste.GetProperty("befunde").GetArrayLength());
                Assert.Equal(zahlen.GetRawText(), liste.GetProperty("zahlen").GetRawText());
                summe += zahl;
            }
        Assert.Equal(5, summe);
        Assert.Equal(["DEF-001", "FSL-001"], (await Befunde(c, id, "?schwere=Hoch")).GetProperty("befunde").EnumerateArray()
            .Select(e => e.GetProperty("regel").GetProperty("id").GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync($"/api/akten/{id}/befunde?status=quatsch")).StatusCode);
    }

    [Fact]
    public async Task Regeln_melden_Stand_und_Fehler()
    {
        Regel("ALT-001", "defender", "A", "tief");
        var alt = Path.Combine(_ordner, "ALT-001.yaml");
        File.WriteAllText(alt, File.ReadAllText(alt).Replace("2026-12-26", "2020-01-01"));
        File.WriteAllText(Path.Combine(_ordner, "kaputt.yaml"), "id: X");
        await using var app = new AppFactory { Regelordner = _ordner };
        var r = await app.Client().GetFromJsonAsync<JsonElement>("/api/regeln");
        Assert.Equal(("1.0", 6), (r.GetProperty("stand").GetString(), r.GetProperty("anzahl").GetInt32()));
        Assert.Contains("ALT-001", r.GetProperty("veraltet").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("kaputt.yaml", Assert.Single(r.GetProperty("fehler").EnumerateArray()).GetProperty("datei").GetString());
    }

    [Fact]
    public async Task Regeln_nennen_Vorgabe_Quelle_Ausnahmen_und_Listen()
    {
        await using var app = new AppFactory();
        var r = await app.Client().GetFromJsonAsync<JsonElement>("/api/regeln");
        var regeln = r.GetProperty("regeln").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetString()!);
        Assert.Equal((146, 146), (r.GetProperty("anzahl").GetInt32(), regeln.Count));
        string? Text(string id, string feld) => regeln[id].GetProperty(feld).GetString();
        Assert.Equal(("defender", "Hoch", "höchstens 3 Tage"), (Text("DEF-018", "bereich"), Text("DEF-018", "schwere"), Text("DEF-018", "vorgabe")));
        Assert.StartsWith("https://learn.microsoft.com/", Text("DEF-018", "quelle"));
        Assert.Equal("2026-12-02", Text("DEF-018", "geprueftAm"));
        Assert.Equal(("Ab 3 Workern oder 10-mal", true, true, false), (Text("EVT-001", "vorgabe"), regeln["EVT-001"].GetProperty("erfahrungswert").GetBoolean(),
            regeln["DEF-018"].GetProperty("erfahrungswert").GetBoolean(), regeln["DEF-001"].GetProperty("erfahrungswert").GetBoolean()));
        Assert.StartsWith("https://", Text("FSL-004", "quelleStandard"));
        Assert.Equal(2, r.GetProperty("ausnahmen").GetArrayLength());
        Assert.All(r.GetProperty("ausnahmen").EnumerateArray(), a => Assert.NotEmpty(a.GetProperty("ereignis").GetProperty("quelle").GetString()!));
        var listen = r.GetProperty("listen").EnumerateArray().ToDictionary(l => l.GetProperty("name").GetString()!);
        Assert.Equal(["Support-Ende", "Möglicher Ballast", "Rollen Entra ID", "Fehlercodes"], listen.Keys);
        Assert.All(listen.Values, l => Assert.All(l.GetProperty("eintraege").EnumerateArray(), e => Assert.StartsWith("https://", e.GetProperty("quelle").GetString())));
    }
}
