using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Akten;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Tests;

/// <summary>Was passiert, wenn ein zweites Fenster, ein anderes Programm oder ein voller Datenträger dazwischenkommt.</summary>
public sealed class StoerungenTests : IDisposable
{
    private readonly TestDatenbank _test = new();

    public void Dispose() => _test.Dispose();

    private static async Task<string> Bestand(HttpClient c) => (await c.GetFromJsonAsync<JsonElement>("/api/zustand")).GetProperty("bestand").GetString()!;

    private static Task<HttpResponseMessage> Sende(HttpClient c, HttpMethod art, string pfad, string bestand)
    {
        var r = new HttpRequestMessage(art, "/api/" + pfad);
        r.Headers.Add("X-Bestand", bestand);
        return c.SendAsync(r);
    }

    [Fact]
    public async Task Altes_Demofenster_aendert_keine_echte_Akte()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        await c.PostAsJsonAsync("/api/akten", new { name = "Echt AG" });
        var echt = await Bestand(c);
        await c.PostAsync("/api/demo/ein", null);
        var demo = await Bestand(c);
        await c.PostAsync("/api/demo/zurueck", null);
        var frisch = await Bestand(c);
        Assert.Equal(3, new[] { echt, demo, frisch }.Distinct().Count());
        Assert.Equal(HttpStatusCode.Conflict, (await Sende(c, HttpMethod.Delete, "akten/1", demo)).StatusCode);
        await c.PostAsync("/api/demo/aus", null);

        foreach (var (art, pfad) in new[] { (HttpMethod.Delete, "akten/1"), (HttpMethod.Get, "akten/1") })
        {
            var abgelehnt = await Sende(c, art, pfad, frisch);
            var antwort = await abgelehnt.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(HttpStatusCode.Conflict, abgelehnt.StatusCode);
            Assert.True(antwort.GetProperty("veraltet").GetBoolean());
            Assert.Contains("Demo-Modus", antwort.GetProperty("fehler").GetString());
        }
        Assert.Equal(1, (await c.GetFromJsonAsync<JsonElement>("/api/akten")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await Sende(c, HttpMethod.Delete, "akten/1", echt)).StatusCode);
    }

    [Fact]
    public async Task Gesperrte_Datei_wird_schnell_und_verstaendlich_gemeldet()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        await c.GetAsync("/api/zustand");
        using var fremd = new SqliteConnection($"Data Source={Path.Combine(app.Ordner, "akten.db")};Pooling=False");
        fremd.Open();
        fremd.Fuehre("BEGIN IMMEDIATE");
        var uhr = Stopwatch.StartNew();
        var antwort = await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, antwort.StatusCode);
        Assert.Contains("gesperrt", (await antwort.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString());
        Assert.InRange(uhr.Elapsed.TotalSeconds, 0, 15);
    }

    [Theory]
    [InlineData(5, 503, "gerade gesperrt")]
    [InlineData(6, 503, "gerade gesperrt")]
    [InlineData(13, 507, "Datenträger ist voll")]
    public async Task Fehler_der_Datenbank_tragen_eine_Meldung(int code, int status, string text)
    {
        var ctx = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        await new Fehlermeldungen(_ => throw new SqliteException("intern", code)).InvokeAsync(ctx);
        ctx.Response.Body.Position = 0;
        Assert.Equal(status, ctx.Response.StatusCode);
        Assert.Contains(text, JsonDocument.Parse(ctx.Response.Body).RootElement.GetProperty("fehler").GetString());
    }

    [Fact]
    public async Task Andere_Fehler_der_Datenbank_bleiben_Fehler() =>
        await Assert.ThrowsAsync<SqliteException>(() => new Fehlermeldungen(_ => throw new SqliteException("intern", 11)).InvokeAsync(new DefaultHttpContext()));

    private bool Enthaelt(string text) => Directory.GetFiles(Path.GetDirectoryName(_test.Db.Datei)!).Any(datei =>
    {
        using var s = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(s, Encoding.Latin1);
        return r.ReadToEnd().Contains(text, StringComparison.Ordinal);
    });

    [Fact]
    public void Verhindertes_Bereinigen_wird_beim_Start_nachgeholt()
    {
        var akten = new Aktenablage(_test.Db);
        var a = akten.Anlegen("CTX-GEHEIM");
        using (var leser = new SqliteConnection($"Data Source={_test.Db.Datei};Pooling=False"))
        {
            leser.Open();
            leser.Fuehre("BEGIN");
            leser.Lies("SELECT COUNT(*) FROM akte", r => r.GetInt64(0));
            akten.Loeschen(a.Id); // Der Kunde ist weg, auch wenn das Aufräumen noch nicht geht
            Assert.Empty(akten.Alle());
            Assert.True(Enthaelt("CTX-GEHEIM"));
        }
        _test.Db.HoleBereinigenNach();
        Assert.False(Enthaelt("CTX-GEHEIM"));
        Assert.Equal(0, _test.Zahl("SELECT COUNT(*) FROM einstellung"));
    }

    [Fact]
    public void Halbe_Sicherung_verschwindet_mit_dem_Kunden()
    {
        var akten = new Aktenablage(_test.Db);
        var a = akten.Anlegen("CTX-GEHEIM");
        _test.Db.Sichern("0.2.0");
        var ordner = Path.GetDirectoryName(_test.Db.Datei)!;
        // So bleibt die Kopie liegen, wenn die App mitten im Sichern abbricht
        File.Move(Path.Combine(ordner, "sicherung-0.2.0.db"), Path.Combine(ordner, Datenbank.HalbeSicherung));
        akten.Loeschen(a.Id);
        Assert.False(Enthaelt("CTX-GEHEIM"));
    }
}
