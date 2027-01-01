using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class BerichtApiTests : IAsyncLifetime
{
    private readonly string _regeln = Directory.CreateTempSubdirectory("aa-regeln-").FullName;
    private AppFactory _app = null!;
    private HttpClient _c = null!;
    private long _id;
    private string Basis => $"/api/akten/{_id}";

    public async Task InitializeAsync()
    {
        for (var i = 1; i <= 2; i++)
            File.WriteAllText(Path.Combine(_regeln, $"{i}.yaml"), $"""
                id: DEF-00{i}
                titel: Titel {i}
                bereich: defender
                gilt_fuer: citrix-worker
                pfad: defender/A
                vergleich: gleich
                sollwert: 1
                schwere: hoch
                begruendung: Weil.
                massnahme: Tun.
                quelle: https://example.com/quelle
                stand_der_quelle: 2026-12-26
                """);
        _app = new AppFactory { Regelordner = _regeln };
        _c = _app.Client();
        _id = (await (await _c.PostAsJsonAsync("/api/akten", new { name = "Müller & Söhne" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        await Importiere();
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        Directory.Delete(_regeln, recursive: true);
    }

    private async Task Importiere(int wert = 0) => (await _c.PostAsync(Basis + "/import?ersetzen=true", new ByteArrayContent(new ZipBauer().Beginn($"2026-12-26T09:00:0{wert}")
        .Bereich("CTX-W001", "defender", new { A = wert }).Bauen()))).EnsureSuccessStatusCode();

    private async Task Waehle(params string[] ids) => (await _c.PutAsJsonAsync(Basis + "/auswahl", new { regelIds = ids })).EnsureSuccessStatusCode();
    private Task<HttpResponseMessage> Bericht(string art, string format) => _c.PostAsync($"{Basis}/berichte/{art}/{format}", null);
    private Task<HttpResponseMessage> Abschluss(bool ja) => _c.PutAsJsonAsync(Basis + "/abschluss", new { abgeschlossen = ja });
    private async Task<JsonElement> Seite(string art) => (await _c.GetFromJsonAsync<JsonElement>(Basis + "/berichte")).GetProperty(art);
    private async Task<string?> Stand() => (await _c.GetFromJsonAsync<JsonElement>(Basis)).GetProperty("stand").GetString();
    private static async Task<string?> Fehler(HttpResponseMessage a) => (await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString();

    [Theory]
    [InlineData("voll", "pdf", "%PDF", "application/pdf", "Müller & Söhne - Voller Bericht - 2026-12-26.pdf")]
    [InlineData("voll", "docx", "PK", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "Müller & Söhne - Voller Bericht - 2026-12-26.docx")]
    [InlineData("eine-seite", "pdf", "%PDF", "application/pdf", "Müller & Söhne - Eine Seite - 2026-12-26.pdf")]
    [InlineData("eine-seite", "docx", "PK", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "Müller & Söhne - Eine Seite - 2026-12-26.docx")]
    public async Task Bericht_kommt_als_Datei_mit_Namen(string art, string format, string anfang, string typ, string name)
    {
        await Waehle("DEF-001", "DEF-002");
        var a = await Bericht(art, format);
        Assert.Equal(HttpStatusCode.OK, a.StatusCode);
        Assert.Equal((typ, name, "attachment"), (a.Content.Headers.ContentType!.MediaType, a.Content.Headers.ContentDisposition!.FileNameStar, a.Content.Headers.ContentDisposition.DispositionType));
        Assert.True(a.Headers.CacheControl!.NoStore);
        Assert.StartsWith(anfang, Encoding.Latin1.GetString(await a.Content.ReadAsByteArrayAsync()));
    }

    [Fact]
    public async Task Bericht_wird_nicht_gespeichert()
    {
        await Bericht("voll", "pdf");
        await Bericht("voll", "docx");
        Assert.DoesNotContain(Directory.GetFiles(_app.Ordner, "*", SearchOption.AllDirectories), d => Path.GetExtension(d) is ".pdf" or ".docx");
        using var v = new Akten.Datenbank(Path.Combine(_app.Ordner, "akten.db")).Oeffnen();
        using var b = v.CreateCommand();
        b.CommandText = "SELECT group_concat(art || ' ' || format || ' ' || length(pruefsumme), ';') FROM bericht";
        Assert.Equal("Voll pdf 64;Voll docx 64", b.ExecuteScalar());
    }

    [Fact]
    public async Task Seite_nennt_was_moeglich_ist()
    {
        var (seite, voll) = (await Seite("eineSeite"), await Seite("voll"));
        Assert.Equal((false, "Bitte zuerst Befunde wählen."), (seite.GetProperty("moeglich").GetBoolean(), seite.GetProperty("grund").GetString()));
        Assert.Equal((true, JsonValueKind.Null), (voll.GetProperty("moeglich").GetBoolean(), voll.GetProperty("letzter").ValueKind));
        Assert.Equal(HttpStatusCode.Conflict, (await Bericht("eine-seite", "pdf")).StatusCode);
        await Waehle("DEF-002", "DEF-001");
        Assert.True((await Seite("eineSeite")).GetProperty("moeglich").GetBoolean());
        var alles = await _c.GetFromJsonAsync<JsonElement>(Basis + "/berichte");
        Assert.Equal(["Titel 2", "Titel 1"], alles.GetProperty("gewaehlt").EnumerateArray().Select(b => b.GetProperty("titel").GetString()));
        Assert.Equal((2, 0), (alles.GetProperty("zahlen").GetProperty("hoch").GetInt32(), alles.GetProperty("ki").GetInt32()));
    }

    [Fact]
    public async Task Geaendert_nach_neuem_Text()
    {
        await Bericht("voll", "pdf");
        var letzter = (await Seite("voll")).GetProperty("letzter");
        Assert.Equal(("pdf", false), (letzter.GetProperty("format").GetString(), letzter.GetProperty("geaendert").GetBoolean()));
        (await _c.PostAsync(Basis + "/bewerten", null)).EnsureSuccessStatusCode();
        Assert.False((await Seite("voll")).GetProperty("letzter").GetProperty("geaendert").GetBoolean());
        (await _c.PutAsJsonAsync(Basis + "/befunde/DEF-001", new { titel = "Eigener Titel" })).EnsureSuccessStatusCode();
        Assert.True((await Seite("voll")).GetProperty("letzter").GetProperty("geaendert").GetBoolean());
        Assert.Equal(JsonValueKind.Null, (await Seite("eineSeite")).GetProperty("letzter").ValueKind);
        var karte = Assert.Single((await _c.GetFromJsonAsync<JsonElement>("/api/uebersicht")).EnumerateArray());
        Assert.Equal(DateTime.UtcNow, karte.GetProperty("berichtVom").GetDateTime(), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Abschliessen_erst_ab_Bericht_bereit()
    {
        var a = await Abschluss(true);
        Assert.Equal((HttpStatusCode.Conflict, "Bitte zuerst noch 2 Befunde für das Gespräch wählen."), (a.StatusCode, await Fehler(a)));
        await Waehle("DEF-001", "DEF-002");
        Assert.Equal(HttpStatusCode.NoContent, (await Abschluss(true)).StatusCode);
        Assert.Equal("Abgeschlossen", await Stand());
    }

    [Fact]
    public async Task Abgeschlossene_Akte_liefert_weiter_Berichte()
    {
        await Waehle("DEF-001", "DEF-002");
        await Abschluss(true);
        Assert.Equal(HttpStatusCode.OK, (await Bericht("voll", "pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Bericht("eine-seite", "docx")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PostAsync(Basis + "/bewerten", null)).StatusCode);
    }

    [Fact]
    public async Task Wieder_oeffnen_stellt_den_Stand_her()
    {
        await Waehle("DEF-001", "DEF-002");
        await Abschluss(true);
        await Abschluss(false);
        Assert.Equal("BerichtBereit", await Stand());
        await Waehle("DEF-001");
        Assert.Equal("InBewertung", await Stand());
        await Abschluss(false); // schon offen, ändert nichts
        Assert.Equal("InBewertung", await Stand());
    }

    [Theory]
    [InlineData("halb", "pdf")]
    [InlineData("voll", "txt")]
    [InlineData("Voll", "pdf")]
    public async Task Unbekannte_Art_oder_Format_ergibt_404(string art, string format) => Assert.Equal(HttpStatusCode.NotFound, (await Bericht(art, format)).StatusCode);

    [Fact]
    public async Task Unbekannte_Akte_ergibt_404()
    {
        _id = 999;
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(Basis + "/berichte")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Bericht("voll", "pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Abschluss(true)).StatusCode);
    }
}
