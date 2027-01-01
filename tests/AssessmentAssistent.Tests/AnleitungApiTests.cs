using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class AnleitungApiTests : IAsyncLifetime
{
    private const string Regel = "EVT-050";
    private readonly AppFactory _app = new();
    private HttpClient _c = null!;
    private long _id;

    public async Task DisposeAsync() => await _app.DisposeAsync();

    public async Task InitializeAsync()
    {
        _c = _app.Client();
        var ereignis = new
        {
            TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00", Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-03T08:00:00", TageGelesen = 14 } },
            Quellen = new[] { new { Quelle = "Citrix Desktop Service", Protokoll = "Application", Ids = new[] { 1022 }, Gelesen = true, Grund = "" } },
            Gruppen = new[] { new { Quelle = "Citrix Desktop Service", Id = 1022, Stufe = "Fehler", Anzahl = 14, Zeitpunkte = new[] { "2026-12-26T07:12:00" } } }, Weitere = Array.Empty<object>(),
        };
        _id = (await (await _c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        (await _c.PostAsync($"/api/akten/{_id}/import", new ByteArrayContent(new ZipBauer().Bereich("CTX-W003", "ereignis", ereignis).Bauen()))).EnsureSuccessStatusCode();
    }

    private string Pfad(string regel = Regel, long? id = null) => $"/api/akten/{id ?? _id}/anleitungen/{regel}";
    private Task<HttpResponseMessage> Hake(string schritt, bool ja = true, string regel = Regel, long? id = null) => _c.PutAsJsonAsync($"{Pfad(regel, id)}/schritte/{schritt}", new { erledigt = ja });
    private Task<JsonElement> Hole() => _c.GetFromJsonAsync<JsonElement>(Pfad());
    private async Task<string> Stand()
    {
        var b = (await _c.GetFromJsonAsync<JsonElement>($"/api/akten/{_id}/befunde")).GetProperty("befunde").EnumerateArray().Single(x => x.GetProperty("regel").GetProperty("id").GetString() == Regel).GetProperty("fortschritt");
        return $"{b.GetProperty("erledigt")} {b.GetProperty("stand")}";
    }

    [Fact]
    public async Task Anleitung_mit_Werten_und_Haekchen()
    {
        var a = await Hole();
        Assert.Equal("CTX-W003", a.GetProperty("werte").GetProperty("system")[0].GetString());
        Assert.Equal(("dienst", "Ursache", "Liest"), (a.GetProperty("anleitung").GetProperty("schritte")[0].GetProperty("id").GetString(), a.GetProperty("anleitung").GetProperty("schritte")[0].GetProperty("phase").GetString(), a.GetProperty("anleitung").GetProperty("schritte")[0].GetProperty("art").GetString()));
        Assert.Equal("0 NichtBegonnen", await Stand());
        Assert.Equal(1, (await (await Hake("dienst")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("erledigt").GetInt32());
        Assert.Equal("1 Begonnen", await Stand());
        Assert.True((await Hole()).GetProperty("erledigt").TryGetProperty("dienst", out _));
        Assert.Equal(HttpStatusCode.OK, (await Hake("dienst", false)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Hake("kontrolle")).StatusCode); // Den letzten Schritt setzt nur der Import
        await Hake("dienst");
        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(Pfad())).StatusCode);
        Assert.Equal("0 NichtBegonnen", await Stand());
    }

    [Fact]
    public async Task Unbekanntes_ergibt_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Hake("gibt-es-nicht")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Hake("dienst", id: 99)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Hake("dienst", regel: "XXX-001")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(Pfad(id: 99))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(Pfad("EVT-021"))).StatusCode); // kein Bluescreen, nichts zu beheben
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.PutAsJsonAsync($"{Pfad()}/schritte/dienst", new { })).StatusCode);
    }

    [Fact]
    public async Task Weg_wird_mit_dem_Haekchen_gespeichert()
    {
        var zip = new ZipBauer().Bereich("CTX-W003", "defender", new { Zustand = new { AMRunningMode = "Normal" }, Einstellungen = new { ExclusionPath = new[] { @"C:\Temp" } }, Herkunft = new { Richtlinie = Array.Empty<string>(), Mdm = Array.Empty<string>(), AusschluesseRichtlinie = Array.Empty<string>(), AusschluesseMdm = Array.Empty<string>() } }).Bauen();
        (await _c.PostAsync($"/api/akten/{_id}/import?ersetzen=true", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
        Task<HttpResponseMessage> Setze(string schritt, string weg) => _c.PutAsJsonAsync($"{Pfad("DEF-003")}/schritte/{schritt}", new { erledigt = true, weg });
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.OK), ((await Setze("aendern", "Fremd")).StatusCode, (await Setze("grund", "Lokal")).StatusCode, (await Setze("aendern", "Lokal")).StatusCode));
        var bild = await _c.GetFromJsonAsync<JsonElement>(Pfad("DEF-003"));
        Assert.Equal(("Lokal", @"C:\Temp"), (bild.GetProperty("wege").GetProperty("aendern").GetString(), bild.GetProperty("werte").GetProperty("eintrag")[0].GetString()));
        // DEF-003 hat einen Schritt zum Beheben. Ob er wirkt, zeigt erst das neue Lesen
        foreach (var schritt in bild.GetProperty("anleitung").GetProperty("schritte").EnumerateArray().Where(s => s.GetProperty("phase").GetString() == "Beheben"))
            await Hake(schritt.GetProperty("id").GetString()!, regel: "DEF-003");
        Assert.Equal("KontrolleOffen", (await _c.GetFromJsonAsync<JsonElement>(Pfad("DEF-003"))).GetProperty("fortschritt").GetProperty("stand").GetString());
    }

    [Fact]
    public async Task Befunde_nennen_die_Kontrolle()
    {
        async Task<JsonElement> Kontrolle() => (await _c.GetFromJsonAsync<JsonElement>($"/api/akten/{_id}/befunde")).GetProperty("befunde").EnumerateArray().Single(x => x.GetProperty("regel").GetProperty("id").GetString() == Regel).GetProperty("kontrolle");
        await Hake("dienst-neu-starten");
        Assert.Equal(JsonValueKind.Null, (await Kontrolle()).ValueKind);
        var zip = new ZipBauer().Beginn(DateTime.Now.AddDays(9).ToString("s")).Bereich("CTX-W003", "ereignis", new
        {
            TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00", Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-03T08:00:00", TageGelesen = 14 } },
            Quellen = new[] { new { Quelle = "Citrix Desktop Service", Protokoll = "Application", Ids = new[] { 1001, 1017, 1022 }, Gelesen = true, Grund = "" } }, Gruppen = Array.Empty<object>(), Weitere = Array.Empty<object>(),
        }).Bauen();
        (await _c.PostAsync($"/api/akten/{_id}/import?ersetzen=true&trotzdem=true", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
        var k = await Kontrolle();
        Assert.Equal(("NichtMehrAufgetreten", true, "14-mal", "0-mal"), (k.GetProperty("stand").GetString(), k.GetProperty("weg").GetBoolean(), k.GetProperty("systeme")[0].GetProperty("vorher").GetString(), k.GetProperty("systeme")[0].GetProperty("nachher").GetString()));
    }
}
