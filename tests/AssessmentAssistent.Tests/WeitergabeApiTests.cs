using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Start;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class WeitergabeApiTests : IAsyncLifetime
{
    private const string Passwort = "k7Rm-Wq4x-ERFUNDEN", Falsch = "ganz-FALSCHES-Passwort";
    private readonly AppFactory _app = new();
    private HttpClient _c = null!;
    private long _id;

    public async Task InitializeAsync()
    {
        _c = _app.Client();
        _id = (await Json(await _c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" }))).GetProperty("id").GetInt64();
        (await _c.PostAsync($"/api/akten/{_id}/import", new ByteArrayContent(new ZipBauer().Bereich("CTX-W001", "defender", new { A = 0 }).Bauen()))).EnsureSuccessStatusCode();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    private static async Task<JsonElement> Json(HttpResponseMessage a) => await a.Content.ReadFromJsonAsync<JsonElement>();
    private static async Task<(HttpStatusCode, string?)> Fehler(HttpResponseMessage a) => (a.StatusCode, (await Json(a)).GetProperty("fehler").GetString());

    private Task<HttpResponseMessage> Gib(string? passwort = Passwort) => _c.PostAsJsonAsync($"/api/akten/{_id}/weitergabe", new { passwort });

    private Task<HttpResponseMessage> Lies(byte[]? datei, string? passwort = Passwort, bool ersetzen = false)
    {
        var formular = new MultipartFormDataContent { { new StringContent("x"), "sonst" } };
        if (passwort is not null) formular.Add(new StringContent(passwort), "passwort");
        if (datei is not null) formular.Add(new ByteArrayContent(datei), "datei", "Muster AG.akte");
        return _c.PostAsync($"/api/akten/einlesen?ersetzen={ersetzen}", formular);
    }

    [Fact]
    public async Task Ausgeben_loeschen_und_wieder_einlesen()
    {
        var a = await Gib();
        Assert.Equal(("application/octet-stream", "attachment"), (a.Content.Headers.ContentType!.MediaType, a.Content.Headers.ContentDisposition!.DispositionType));
        Assert.Matches(@"^Muster AG - Akte - \d{4}-\d\d-\d\d\.akte$", a.Content.Headers.ContentDisposition.FileNameStar);
        Assert.True(a.Headers.CacheControl!.NoStore);
        var datei = await a.Content.ReadAsByteArrayAsync();
        (await _c.DeleteAsync($"/api/akten/{_id}")).EnsureSuccessStatusCode();
        var neu = await Json(await Lies(datei));
        Assert.Equal("Muster AG", neu.GetProperty("kunde").GetString());
        Assert.Equal("BerichtBereit", (await _c.GetFromJsonAsync<JsonElement>($"/api/akten/{neu.GetProperty("akteId").GetInt64()}")).GetProperty("stand").GetString());
        Assert.Empty(Directory.GetFiles(_app.Ordner, "weitergabe-*"));
    }

    [Fact]
    public async Task Vorhandener_Kunde_ergibt_409_mit_Gegenueberstellung()
    {
        var datei = await (await Gib()).Content.ReadAsByteArrayAsync();
        var a = await Lies(datei);
        Assert.Equal(HttpStatusCode.Conflict, a.StatusCode);
        var j = await Json(a);
        Assert.Equal("Diesen Kunden gibt es schon.", j.GetProperty("fehler").GetString());
        var v = j.GetProperty("vorhanden");
        Assert.Equal(("Muster AG", 1, "BerichtBereit"), (v.GetProperty("kunde").GetString(), v.GetProperty("hier").GetProperty("systeme").GetInt32(), v.GetProperty("datei").GetProperty("stand").GetString()));
        Assert.EndsWith("Z", v.GetProperty("ausgegebenAm").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Lies(datei, ersetzen: true)).StatusCode);
        Assert.Equal(1, (await _c.GetFromJsonAsync<JsonElement>("/api/akten")).GetArrayLength());
    }

    [Fact]
    public async Task Ausgeben_und_Einlesen_in_der_Demo_ergibt_409()
    {
        var datei = await (await Gib()).Content.ReadAsByteArrayAsync();
        (await _c.PostAsync("/api/demo/ein", null)).EnsureSuccessStatusCode();
        Assert.Equal((HttpStatusCode.Conflict, "Im Demo-Modus gesperrt."), await Fehler(await Gib()));
        Assert.Equal((HttpStatusCode.Conflict, "Im Demo-Modus gesperrt."), await Fehler(await Lies(datei)));
    }

    [Fact]
    public async Task Passwort_steht_weder_in_app_log_noch_in_der_Antwort()
    {
        var datei = await (await Gib()).Content.ReadAsByteArrayAsync();
        var a = await Lies(datei, Falsch);
        Assert.Equal((HttpStatusCode.BadRequest, "Das Passwort stimmt nicht, oder die Datei ist beschädigt."), await Fehler(a));
        Assert.Equal((HttpStatusCode.BadRequest, "Das Passwort braucht mindestens 12 Zeichen."), await Fehler(await Gib("ERFUNDEN")));
        foreach (var d in Directory.GetFiles(_app.Ordner))
        {
            await using var s = new FileStream(d, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var text = await new StreamReader(s).ReadToEndAsync();
            Assert.DoesNotContain("ERFUNDEN", text);
            Assert.DoesNotContain(Falsch, text);
        }
    }

    [Fact]
    public async Task Fremde_Seite_wird_abgelehnt()
    {
        foreach (var pfad in new[] { $"/api/akten/{_id}/weitergabe", "/api/akten/einlesen" })
        {
            var r = new HttpRequestMessage(HttpMethod.Post, pfad) { Content = new StringContent("") };
            r.Headers.Add("Origin", "https://boese.example");
            Assert.Equal(HttpStatusCode.Forbidden, (await _c.SendAsync(r)).StatusCode);
        }
    }

    [Fact]
    public async Task Fehlende_Datei_oder_fehlendes_Passwort_ergibt_400()
    {
        Assert.Equal((HttpStatusCode.BadRequest, "Bitte eine Datei wählen."), await Fehler(await Lies(null)));
        Assert.Equal((HttpStatusCode.BadRequest, "Bitte das Passwort eingeben."), await Fehler(await Lies([1], null)));
        Assert.Equal((HttpStatusCode.BadRequest, "Bitte eine Datei wählen."), await Fehler(await _c.PostAsync("/api/akten/einlesen", new StringContent("x"))));
        Assert.Equal((HttpStatusCode.BadRequest, "Das Passwort braucht mindestens 12 Zeichen."), await Fehler(await Gib(null)));
    }
}
