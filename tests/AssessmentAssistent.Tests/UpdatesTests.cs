using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Updates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AssessmentAssistent.Tests;

public sealed class UpdatesTests : IDisposable
{
    private readonly NachgestelltesGitHub _github = new();
    private readonly AppFactory _app;
    private readonly HttpClient _client;

    public UpdatesTests()
    {
        _app = new() { GitHub = _github };
        _client = _app.Client();
    }

    public void Dispose() => _app.Dispose();

    private async Task<(HttpStatusCode Status, string Fehler)> Schicke(string pfad)
    {
        var antwort = await _client.PostAsync("/api/updates/" + pfad, null);
        var text = await antwort.Content.ReadAsStringAsync();
        return (antwort.StatusCode, antwort.IsSuccessStatusCode || text.Length == 0 ? "" : JsonDocument.Parse(text).RootElement.GetProperty("fehler").GetString()!);
    }

    private async Task<string> Fehler(string pfad)
    {
        var (status, fehler) = await Schicke(pfad);
        Assert.Equal(HttpStatusCode.Conflict, status);
        return fehler;
    }

    private async Task Suche() => Assert.Equal(HttpStatusCode.OK, (await Schicke("suchen")).Status);

    private bool Gestoppt => _app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested;

    private void NichtsPassiert()
    {
        Assert.Empty(_app.Installierer.Gestartet);
        var updates = Path.Combine(_app.Ordner, "updates");
        Assert.Empty(Directory.Exists(updates) ? Directory.GetFiles(updates) : []);
        Assert.False(Gestoppt);
    }

    [Fact]
    public async Task Ohne_Klick_keine_Anfrage()
    {
        await _client.GetAsync("/");
        var stand = await _client.GetFromJsonAsync<JsonElement>("/api/updates");
        Assert.Equal("0.2.0", stand.GetProperty("version").GetString());
        Assert.Empty(_github.Anfragen);
    }

    [Fact]
    public async Task Suche_findet_eine_neue_Version()
    {
        var j = JsonDocument.Parse(await (await _client.PostAsync("/api/updates/suchen", null)).Content.ReadAsStringAsync()).RootElement.GetProperty("neu");
        Assert.Equal("0.2.1", j.GetProperty("version").GetString());
        Assert.Equal("Schnellerer Import <b>neu</b>", j.GetProperty("notizen").GetString());
        Assert.Equal(_github.Datei.Length, j.GetProperty("groesse").GetInt64());
        Assert.Empty(_app.Installierer.Gestartet);
    }

    [Theory]
    [InlineData("0.2.0")]
    [InlineData("0.1.9")]
    [InlineData("unsinn")]
    public async Task Nichts_Neues(string version)
    {
        _github.Version = version;
        var antwort = await _client.PostAsync("/api/updates/suchen", null);
        Assert.Contains("\"neu\":null", await antwort.Content.ReadAsStringAsync());
        Assert.Equal("Bitte zuerst nach Updates suchen.", await Fehler("aktualisieren"));
    }

    [Fact]
    public async Task Update_laedt_prueft_sichert_und_startet_das_Setup()
    {
        await _client.PostAsJsonAsync("/api/akten", new { name = "Muster AG" });
        _app.Installierer.BeimStart = () => Assert.True(File.Exists(Path.Combine(_app.Ordner, "sicherung-0.2.0.db")));
        var ende = _app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        await Suche();
        Assert.Equal((HttpStatusCode.Accepted, ""), await Schicke("aktualisieren"));
        Assert.Equal(["Neues Programm"], _app.Installierer.Gestartet);
        Assert.True(ende.WaitHandle.WaitOne(5000));
    }

    [Fact]
    public async Task Keine_Anfrage_traegt_eine_Anmeldung()
    {
        await Suche();
        await Schicke("aktualisieren");
        Assert.Equal(4, _github.Anfragen.Count);
        Assert.All(_github.Anfragen, a => Assert.False(a.Angemeldet, a.Adresse));
    }

    [Theory]
    [InlineData("http://speicher.example/datei")]
    [InlineData("https://api.github.com.boese.example/datei")]
    public async Task Weiterleitung(string ziel)
    {
        _github.Speicher = ziel;
        await Suche();
        if (ziel.StartsWith("https", StringComparison.Ordinal))
        {
            Assert.Equal(HttpStatusCode.Accepted, (await Schicke("aktualisieren")).Status);
            Assert.Equal(ziel, _github.Anfragen[^1].Adresse);
            return;
        }
        Assert.Contains("unsichere Adresse", await Fehler("aktualisieren"));
        NichtsPassiert();
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "Kein Release gefunden.")]
    [InlineData(HttpStatusCode.Forbidden, "GitHub nimmt im Moment keine weiteren Anfragen an. Bitte in einer Stunde noch einmal versuchen.")]
    [InlineData(HttpStatusCode.TooManyRequests, "GitHub nimmt im Moment keine weiteren Anfragen an. Bitte in einer Stunde noch einmal versuchen.")]
    [InlineData(HttpStatusCode.BadGateway, "GitHub antwortet mit einem Fehler. Bitte später noch einmal versuchen.")]
    public async Task Ablehnung_von_GitHub(HttpStatusCode status, string meldung)
    {
        _github.Status = status;
        Assert.Equal(meldung, await Fehler("suchen"));
    }

    [Fact]
    public async Task Kein_Netz()
    {
        _github.KeinNetz = true;
        Assert.Equal("GitHub ist nicht erreichbar.", await Fehler("suchen"));
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/zustand")).StatusCode);
    }

    [Fact]
    public async Task Abgebrochener_Download()
    {
        await Suche();
        _github.Abbruch = true;
        Assert.Contains("abgebrochen", await Fehler("aktualisieren"));
        NichtsPassiert();
    }

    [Fact]
    public async Task Falsche_Signatur()
    {
        await Suche();
        _github.Sig = _github.Signiert(_github.Name, "0.2.1");
        _github.Datei = "Falsches Programm"u8.ToArray();
        Assert.Contains("beschädigt oder verändert", await Fehler("aktualisieren"));
        NichtsPassiert();
    }

    [Fact]
    public async Task Aeltere_Version()
    {
        // Echte Signatur einer alten Version, als neue ausgegeben
        _github.Sig = _github.Signiert(_github.Name, "0.1.0");
        await Suche();
        Assert.Contains("nicht zur angebotenen Version", await Fehler("aktualisieren"));
        NichtsPassiert();
    }

    [Fact]
    public async Task In_der_Demo_gesperrt()
    {
        await Suche();
        await _client.PostAsync("/api/demo/ein", null);
        foreach (var pfad in new[] { "suchen", "aktualisieren" }) Assert.Equal("Im Demo-Modus sind Updates gesperrt.", await Fehler(pfad));
        Assert.Single(_github.Anfragen);
    }

    [Fact]
    public async Task Hindernis_vor_dem_Download()
    {
        await Suche();
        _app.Installierer.Hindernis = "Bitte die App zuerst in den Ordner «Programme» verschieben.";
        Assert.Equal(_app.Installierer.Hindernis, await Fehler("aktualisieren"));
        Assert.Single(_github.Anfragen);
    }

    private static async Task<string?> Hindernis(HttpClient c) => (await c.GetFromJsonAsync<JsonElement>("/api/updates")).GetProperty("hindernis").GetString();

    [Fact]
    public async Task Hindernis_steht_schon_auf_der_Seite()
    {
        Assert.Null(await Hindernis(_client));
        _app.Installierer.Temporaer = true;
        Assert.Equal("temporaerer-ordner", await Hindernis(_client));
    }

    [Fact]
    public async Task Ohne_eingebauten_Schluessel_wird_nichts_geladen()
    {
        using var app = new AppFactory { GitHub = new() { OhneSchluessel = true } };
        var c = app.Client();
        Assert.Equal("kein-schluessel", await Hindernis(c));
        await c.PostAsync("/api/updates/suchen", null);
        var antwort = await c.PostAsync("/api/updates/aktualisieren", null);
        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
        Assert.Contains("kein Signierschlüssel", (await antwort.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString());
        Assert.Single(app.GitHub.Anfragen);
        Assert.Empty(app.Installierer.Gestartet);
    }

    [Theory]
    [InlineData("/private/var/folders/x/AppTranslocation/y/d/Assessment Assistent.app/Contents/MacOS/", true)]
    [InlineData("/Applications/Assessment Assistent.app/Contents/MacOS/", false)]
    [InlineData("/Users/beispiel/Downloads/Assessment Assistent.app/Contents/MacOS/", false)]
    public void Temporaerer_Ordner_von_macOS(string ordner, bool erwartet)
    {
        Assert.Equal(erwartet, Macinstallierer.ImTemporaerenOrdner(ordner));
        Assert.Equal(erwartet, ((IInstallierer)new Macinstallierer(ordner)).Temporaer);
        if (erwartet) Assert.Contains("temporären", Assert.Throws<Abgelehnt>(new Macinstallierer(ordner).Pruefe).Message);
    }

    [Fact]
    public async Task Setup_startet_nicht()
    {
        await Suche();
        _app.Installierer.Fehler = new System.ComponentModel.Win32Exception(5);
        Assert.Contains("liess sich nicht starten", await Fehler("aktualisieren"));
        NichtsPassiert();
        // Die App bleibt benutzbar
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/akten", new { name = "Test AG" })).StatusCode);
    }

    [Fact]
    public async Task Sicherung_scheitert()
    {
        await Suche();
        Directory.CreateDirectory(Path.Combine(_app.Ordner, "sicherung-0.2.0.db", "x"));
        Assert.Contains("Sicherung", await Fehler("aktualisieren"));
        NichtsPassiert();
    }

    [Fact]
    public async Task Waehrend_eines_Imports()
    {
        await Suche();
        var sperre = _app.Services.GetRequiredService<Schreibsperre>();
        var import = sperre.Betreten()!;
        var update = Schicke("aktualisieren");
        await Task.Delay(300);
        Assert.False(update.IsCompleted);
        Assert.Empty(_app.Installierer.Gestartet);
        // Neue Schreibzugriffe kommen nicht mehr dazwischen
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _client.PostAsJsonAsync("/api/akten", new { name = "Zu spät" })).StatusCode);
        import.Dispose();
        Assert.Equal(HttpStatusCode.Accepted, (await update).Status);
    }

    [Fact]
    public async Task Zweimal_geklickt()
    {
        await Suche();
        using var geladen = new ManualResetEventSlim();
        _github.BeimLaden = () => geladen.Wait(5000);
        var erstes = Task.Run(() => Schicke("aktualisieren"));
        while (_github.Anfragen.Count < 4) await Task.Delay(10);
        Assert.Equal("Das Update läuft schon.", await Fehler("aktualisieren"));
        geladen.Set();
        Assert.Equal(HttpStatusCode.Accepted, (await erstes).Status);
        Assert.Single(_app.Installierer.Gestartet);
    }

    [Theory]
    [InlineData("0.2.1", "Aktualisiert auf Version 0.2.1.")]
    [InlineData("0.2.0", "Das Update auf Version 0.2.1 hat nicht geklappt. Version 0.2.0 läuft weiter.")]
    public async Task Ergebnis_nach_dem_Neustart(string danach, string meldung)
    {
        using var vorher = new AppFactory { GitHub = _github, OrdnerBehalten = true };
        var client = vorher.Client();
        await client.PostAsync("/api/updates/suchen", null);
        await client.PostAsync("/api/updates/aktualisieren", null);

        using (var neu = new AppFactory { GitHub = _github, Installiert = danach, Ordner = vorher.Ordner, OrdnerBehalten = true })
        {
            Assert.Equal(meldung, (await neu.Client().GetFromJsonAsync<JsonElement>("/api/updates")).GetProperty("letztesErgebnis").GetString());
            Assert.Empty(Directory.GetFiles(Path.Combine(vorher.Ordner, "updates")));
        }
        using var nochmals = new AppFactory { GitHub = _github, Installiert = danach, Ordner = vorher.Ordner };
        Assert.Equal(JsonValueKind.Null, (await nochmals.Client().GetFromJsonAsync<JsonElement>("/api/updates")).GetProperty("letztesErgebnis").ValueKind);
    }

    [Fact]
    public async Task Im_Container_nur_die_geprüfte_Datei_und_die_Befehle()
    {
        using var app = new AppFactory { GitHub = _github, Umgebung = new(ImContainer: true) };
        var client = app.Client();
        await client.PostAsync("/api/updates/suchen", null);
        var j = JsonDocument.Parse(await (await client.PostAsync("/api/updates/aktualisieren", null)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal([$"docker load -i daten/updates/{_github.Name}", "docker compose up -d"], j.GetProperty("befehle").EnumerateArray().Select(b => b.GetString()));
        Assert.True(File.Exists(Path.Combine(app.Ordner, "updates", _github.Name)));
        Assert.Empty(app.Installierer.Gestartet);
        Assert.False(app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/akten", new { name = "Test AG" })).StatusCode);
    }
}
