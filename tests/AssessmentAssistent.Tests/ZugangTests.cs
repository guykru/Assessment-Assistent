using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Start;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AssessmentAssistent.Tests;

public sealed class ZugangTests : IDisposable
{
    private readonly AppFactory _app = new();
    private readonly HttpClient _fremd;
    public ZugangTests() => _fremd = _app.ClientOhneZugang();
    public void Dispose() => _app.Dispose();

    private Zugang Zugang => _app.Services.GetRequiredService<Zugang>();

    private static async Task<HttpResponseMessage> Anmelden(HttpClient c, string code, string? herkunft = null)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, "/api/zugang") { Content = new FormUrlEncodedContent([new("code", code)]) };
        if (herkunft is not null) r.Headers.Add("Origin", herkunft);
        return await c.SendAsync(r);
    }

    [Fact]
    public async Task Ohne_Zugang_ist_jede_Adresse_der_App_gesperrt()
    {
        var pfade = _app.Services.GetServices<EndpointDataSource>().SelectMany(q => q.Endpoints).OfType<RouteEndpoint>()
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Select(m => (m, "/" + e.RoutePattern.RawText!.TrimStart('/'))))
            .Where(p => p.Item2 is not ("/api/zustand" or "/api/zugang")).ToList();
        Assert.True(pfade.Count > 40);
        foreach (var (methode, pfad) in pfade.Append(("GET", "/api/gibt-es-nicht")).Append(("GET", "/API/akten")))
        {
            var antwort = await _fremd.SendAsync(new HttpRequestMessage(new(methode), pfad.Replace("{", "").Replace("}", "").Replace(":int", "").Replace(":long", "")));
            Assert.True(antwort.StatusCode == HttpStatusCode.Unauthorized, $"{methode} {pfad}: {antwort.StatusCode}");
        }
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/praesentation.html")]
    public async Task Ohne_Zugang_zeigt_jede_Seite_den_Weg_ueber_das_Symbol(string pfad)
    {
        var antwort = await _fremd.GetAsync(pfad);
        var seite = await antwort.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
        Assert.Equal("text/html", antwort.Content.Headers.ContentType!.MediaType);
        Assert.Contains("Bitte über das Symbol öffnen", seite);
        Assert.DoesNotContain("<form", seite);
        Assert.Equal(HttpStatusCode.OK, (await _app.Client().GetAsync(pfad)).StatusCode);
    }

    [Fact]
    public async Task Im_Container_fragt_die_Seite_nach_dem_Code()
    {
        using var app = new AppFactory { Umgebung = new(ImContainer: true) };
        var seite = await (await app.ClientOhneZugang().GetAsync("/")).Content.ReadAsStringAsync();
        Assert.Contains("Zugangscode eingeben", seite);
        Assert.Contains("name=\"code\"", seite);
        Assert.DoesNotContain("Der Code stimmt nicht", seite);
        Assert.DoesNotContain("über das Symbol", seite);
    }

    [Fact]
    public async Task Zustand_nennt_ohne_Zugang_nichts_ueber_die_Akten()
    {
        var j = await _fremd.GetFromJsonAsync<JsonElement>("/api/zustand?anfrage=abc");
        Assert.Equal(["app", "version", "imContainer", "temporaer", "nachweis"], j.EnumerateObject().Select(p => p.Name));
        Assert.Equal(Zugang.Nachweis("abc"), j.GetProperty("nachweis").GetString());
        var mit = await _app.Client().GetFromJsonAsync<JsonElement>("/api/zustand");
        Assert.False(mit.GetProperty("demo").GetBoolean());
        Assert.NotEmpty(mit.GetProperty("bestand").GetString()!);
    }

    [Fact]
    public async Task Richtiger_Code_oeffnet_die_App_fuer_diese_Sitzung()
    {
        var antwort = await Anmelden(_fremd, " " + Zugang.Code + "\n", "null"); // Die Datei des Starters hat die Herkunft «null»
        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        var seite = await antwort.Content.ReadAsStringAsync();
        Assert.Contains($"data-seite=\"{Zugang.Seitenwert}\"", seite);
        Assert.DoesNotContain(Zugang.Cookiewert, seite);
        var cookie = Assert.Single(antwort.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.DoesNotContain("max-age", cookie);
        Assert.DoesNotContain("expires", cookie);
        Assert.DoesNotContain(Zugang.Code.ToLowerInvariant(), cookie);
        Assert.DoesNotContain(Zugang.Seitenwert, cookie);
        _fremd.DefaultRequestHeaders.Add(Zugang.Seitenkopf, Zugang.Seitenwert);
        Assert.Equal(HttpStatusCode.OK, (await _fremd.GetAsync("/api/akten")).StatusCode);
    }

    [Fact]
    public async Task Im_Container_gilt_der_Zugang_400_Tage()
    {
        using var app = new AppFactory { Umgebung = new(ImContainer: true) };
        var c = app.ClientOhneZugang();
        var antwort = await Anmelden(c, app.Services.GetRequiredService<Zugang>().Code, "http://localhost");
        Assert.Contains("max-age=34560000", Assert.Single(antwort.Headers.GetValues("Set-Cookie")).ToLowerInvariant());
    }

    [Theory]
    [InlineData("")]
    [InlineData("falsch")]
    public async Task Falscher_Code_wird_abgelehnt(string code)
    {
        using var app = new AppFactory { Umgebung = new(ImContainer: true) };
        var c = app.ClientOhneZugang();
        var antwort = await Anmelden(c, code);
        Assert.Equal(HttpStatusCode.Forbidden, antwort.StatusCode);
        Assert.Contains("Der Code stimmt nicht", await antwort.Content.ReadAsStringAsync());
        Assert.False(antwort.Headers.Contains("Set-Cookie"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/akten")).StatusCode);
    }

    [Fact]
    public async Task Fremde_Seite_darf_auch_den_Zugang_nicht_ansprechen()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Anmelden(_fremd, Zugang.Code, "https://boese.example")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _fremd.GetAsync("/api/akten")).StatusCode);
    }

    [Fact]
    public async Task Falsches_Cookie_oeffnet_nichts()
    {
        foreach (var wert in new[] { "", "falsch", Zugang.Code, Zugang.Nachweis("cookie"), Zugang.Beendewert, Zugang.Cookiewert[..^1] })
        {
            var r = new HttpRequestMessage(HttpMethod.Get, "/api/akten");
            r.Headers.Add("Cookie", $"{Zugang.Cookiename}={wert}");
            Assert.Equal(HttpStatusCode.Unauthorized, (await _fremd.SendAsync(r)).StatusCode);
        }
    }

    /// <summary>Der Browser schickt ein Cookie an jeden Dienst auf 127.0.0.1, gleich an welchem Port. Es allein darf deshalb nichts öffnen.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("falsch")]
    public async Task Cookie_allein_oeffnet_keine_Akten(string? seite)
    {
        HttpRequestMessage Anfrage(string pfad, string? art = null)
        {
            var r = new HttpRequestMessage(HttpMethod.Get, pfad);
            r.Headers.Add("Cookie", $"{Zugang.Cookiename}={Zugang.Cookiewert}");
            if (seite is not null) r.Headers.Add(Zugang.Seitenkopf, seite);
            if (art is not null) r.Headers.Add("Sec-Fetch-Mode", art);
            return r;
        }
        var antwort = await _fremd.SendAsync(Anfrage("/api/akten"));
        Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
        // Ohne das Cookie zeigt die Startseite den Weg zum Anmelden. Sonst lüde sie sich endlos neu
        Assert.Contains("expires=Thu, 01 Jan 1970", Assert.Single(antwort.Headers.GetValues("Set-Cookie")));
        Assert.False((await _fremd.SendAsync(Anfrage("/api/akten", "navigate"))).Headers.Contains("Set-Cookie"));
        Assert.False((await (await _fremd.SendAsync(Anfrage("/api/zustand"))).Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("bestand", out _));
        Assert.Equal(HttpStatusCode.OK, (await _fremd.SendAsync(Anfrage("/"))).StatusCode);
    }

    [Fact]
    public async Task Starter_beendet_die_App_ohne_Cookie()
    {
        async Task<HttpStatusCode> Beende(string pfad, string wert)
        {
            var r = new HttpRequestMessage(HttpMethod.Post, pfad);
            r.Headers.Add(Zugang.Kopfzeile, wert);
            return (await _fremd.SendAsync(r)).StatusCode;
        }
        var leben = _app.Services.GetRequiredService<IHostApplicationLifetime>();
        // Den Nachweis gibt die App jedem. Er darf nichts beenden.
        Assert.Equal(HttpStatusCode.Unauthorized, await Beende("/api/beenden", Zugang.Nachweis("beenden")));
        Assert.Equal(HttpStatusCode.Unauthorized, await Beende("/api/demo/ein", Zugang.Beendewert)); // gilt nur fürs Beenden
        Assert.False(leben.ApplicationStopping.IsCancellationRequested);
        Assert.Equal(HttpStatusCode.Accepted, await Beende("/api/beenden", Zugang.Beendewert));
    }

    [Theory]
    [InlineData("cross-site", "no-cors", false)]
    [InlineData("same-site", "cors", false)] // Ein anderer Port auf diesem Gerät
    [InlineData("cross-site", "navigate", true)]
    [InlineData("same-origin", "cors", true)]
    [InlineData("none", "navigate", true)]
    public async Task Fremde_Seiten_erfahren_nicht_ob_die_App_laeuft(string ort, string art, bool erlaubt)
    {
        var r = new HttpRequestMessage(HttpMethod.Get, "/bilder/symbol.svg");
        r.Headers.Add("Sec-Fetch-Site", ort);
        r.Headers.Add("Sec-Fetch-Mode", art);
        if (erlaubt) Assert.Equal(HttpStatusCode.OK, (await _fremd.SendAsync(r)).StatusCode);
        else await Assert.ThrowsAnyAsync<Exception>(() => _fremd.SendAsync(r)); // Die Verbindung bricht ab
    }

    [Fact]
    public void Code_bleibt_und_gehoert_nur_dem_Benutzer()
    {
        var ordner = Directory.CreateTempSubdirectory("aa-zugang-").FullName;
        try
        {
            var erster = new Zugang(ordner);
            var datei = Path.Combine(ordner, "zugangscode.txt");
            Assert.Matches("^[0-9a-f]{32}$", erster.Code); // 128 Bit
            Assert.Equal(erster.Code, File.ReadAllText(datei).Trim());
            Assert.Equal(erster.Cookiewert, new Zugang(ordner).Cookiewert);
            Assert.Equal(erster.Nachweis("x"), new Zugang(ordner).Nachweis("x"));
            Assert.NotEqual(erster.Nachweis("x"), erster.Nachweis("y"));
            if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(datei));
            File.WriteAllText(datei, "zu kurz"); // Ein erratbarer Code gilt nicht
            var neu = new Zugang(ordner);
            Assert.Matches("^[0-9a-f]{32}$", neu.Code);
            Assert.NotEqual(erster.Code, neu.Code);
            if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(datei));
        }
        finally { Directory.Delete(ordner, recursive: true); }
    }
}
