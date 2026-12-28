using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AssessmentAssistent.Tests;

public sealed class GrundgeruestTests(AppFactory app) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Zustand_meldet_bereit()
    {
        var j = await app.Client().GetFromJsonAsync<JsonElement>("/api/zustand");
        Assert.True(j.GetProperty("bereit").GetBoolean());
        Assert.False(j.GetProperty("demo").GetBoolean());
    }

    /// <summary>Unter Windows schriebe die App sonst auch ins Ereignisprotokoll, das andere Benutzer lesen.</summary>
    [Fact]
    public void Meldungen_gehen_nur_ins_eigene_Protokoll() =>
        Assert.IsType<Start.Protokoll>(Assert.Single(app.Services.GetServices<ILoggerProvider>()));

    [Fact]
    public async Task Fremder_Host_wird_abgelehnt()
    {
        var r = new HttpRequestMessage(HttpMethod.Get, "/api/zustand");
        r.Headers.Host = "boese.example";
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client().SendAsync(r)).StatusCode);
    }

    [Theory]
    [InlineData("https://boese.example")]
    [InlineData("null")]
    [InlineData("http://localhost:9999")]
    public async Task Schreiben_von_fremder_Seite_wird_abgelehnt(string herkunft)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, "/api/akten") { Content = JsonContent.Create(new { name = "Muster AG" }) };
        r.Headers.Add("Origin", herkunft);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Client().SendAsync(r)).StatusCode);
    }

    [Fact]
    public async Task Schreiben_von_der_eigenen_Seite_ist_erlaubt()
    {
        var r = new HttpRequestMessage(HttpMethod.Post, "/api/gibt-es-nicht");
        r.Headers.Add("Origin", "http://localhost");
        Assert.Equal(HttpStatusCode.NotFound, (await app.Client().SendAsync(r)).StatusCode);
    }

    [Fact]
    public async Task Seite_darf_nur_eigene_Inhalte_laden()
    {
        var antwort = await app.Client().GetAsync("/api/zustand");
        Assert.Equal("default-src 'self'; frame-ancestors 'none'", antwort.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("DENY", antwort.Headers.GetValues("X-Frame-Options").Single());
        Assert.True(antwort.Headers.CacheControl!.NoStore); // Sonst bleiben Kontonamen im Zwischenspeicher des Browsers
    }

    [Fact]
    public async Task Datenordner_wird_nur_fuer_den_eigenen_Benutzer_angelegt()
    {
        await app.Client().GetAsync("/api/zustand");
        Assert.True(Directory.Exists(app.Ordner));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(app.Ordner));
    }
}
