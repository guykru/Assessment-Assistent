using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using AssessmentAssistent.Tests.Erfunden;
using AssessmentAssistent.Updates;

namespace AssessmentAssistent.Tests;

public sealed class ListenablageTests : IDisposable
{
    private static readonly IReadOnlyList<Produkt> Eigene = Produkte.Laden(SicherheitslisteTests.Listenordner);
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-liste-").FullName;
    private readonly NachgestelltesGitHub _github = new();
    private readonly Listenablage _ablage;

    public ListenablageTests() => _ablage = Neu();
    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private Listenablage Neu() => new(_ordner, Eigene, new GitHubLader(new HttpClient(_github, disposeHandler: false)));

    /// <summary>Chrome vor 150.0 hat eine Lücke. Zu Edge ist eine Meldung offen.</summary>
    private static byte[] Liste(string erstellt = "2026-12-29T04:37:00Z", string bis = "150.0", bool fremd = false) => Encoding.UTF8.GetBytes($$"""
        {"format":1,"erstellt":"{{erstellt}}","hinweis":"Erfunden","produkte":[
        {"id":"PRG-004","luecken":[],"offen":[{"cve":"CVE-0000-0002","veroeffentlicht":"2026-11-01"}],"neuste":[]},
        {"id":"PRG-009","luecken":[{"cve":"CVE-0000-0001","fassungen":[{"bereich":{"von":null,"bis":"{{bis}}","bisEingeschlossen":false},"behobenAb":"{{bis}}"}],"ausgenutzt":false,
        "veroeffentlicht":"2026-05-12","quelle":"https://{{(fremd ? "boese.example" : "chromereleases.googleblog.com")}}/x","standDerQuelle":"2026-05-12","cvss":8.8}],"offen":[],"neuste":[]}]}
        """);

    private Task<Listenstand> Lade() => _ablage.Laden(7, CancellationToken.None);

    private async Task<string> Grund()
    {
        var e = await Assert.ThrowsAsync<Abgelehnt>(Lade);
        Assert.Equal(409, e.Status);
        return e.Message;
    }

    [Fact]
    public void Ohne_Liste() => Assert.Equal(new(null, 20, 0, 0, false), _ablage.Stand(7));

    [Fact]
    public async Task Laden_fragt_genau_eine_Adresse_und_nennt_nichts_Eigenes()
    {
        _github.Liste = Liste();
        var stand = await Lade();
        Assert.Equal((new DateTime(2026, 12, 29, 4, 37, 0, DateTimeKind.Utc), 2, 1), (stand.Erstellt, stand.Produkte, stand.NichtAusgewertet));
        Assert.Equal([("https://raw.githubusercontent.com/guykru/Assessment-Assistent/sicherheitsliste/sicherheitsliste.json", false)], _github.Anfragen);
        Assert.Equal(["Accept", "User-Agent"], _github.Kopfzeilen);
        // Nach einem Neustart gilt sie weiter
        Assert.Equal(stand.Erstellt, Neu().Stand(7).Erstellt);
        Assert.Equal(["sicherheitsliste.json"], Directory.GetFiles(_ordner).Select(Path.GetFileName));
        Assert.Matches("^[0-9A-F]{64}$", Neu().Grundlage.Pruefsumme!);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public async Task Alter_der_Liste(int tage, bool alt)
    {
        _github.Liste = Liste(DateTime.UtcNow.AddDays(-tage).ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture));
        var stand = await Lade();
        Assert.Equal((tage, alt), (stand.Tage, stand.Alt));
    }

    [Theory]
    [InlineData("fehlt", "Bei GitHub liegt keine Sicherheitsliste. Die bisherige Liste bleibt.")]
    [InlineData("voll", "GitHub nimmt im Moment keine weiteren Anfragen an. Bitte in einer Stunde noch einmal versuchen.")]
    [InlineData("netz", "GitHub ist nicht erreichbar.")]
    [InlineData("abbruch", "Der Download ist abgebrochen. Bitte noch einmal versuchen.")]
    [InlineData("unsicher", "GitHub verweist auf eine unsichere Adresse. Die bisherige Liste bleibt.")]
    [InlineData("gross", "Die Datei ist zu gross. Die bisherige Liste bleibt.")]
    [InlineData("kaputt", "Die Liste ist nicht lesbar. Die bisherige Liste bleibt.")]
    [InlineData("fremd", "Die Liste ist bei Google Chrome nicht vollständig oder verweist auf eine fremde Seite. Die bisherige Liste bleibt.")]
    [InlineData("alt", "Die Liste bei GitHub ist älter als die vorhandene. Die bisherige Liste bleibt.")]
    public async Task Fehler_laesst_die_bisherige_Liste_stehen(string fall, string meldung)
    {
        _github.Liste = Liste();
        await Lade();
        var vorher = File.ReadAllBytes(Path.Combine(_ordner, "sicherheitsliste.json"));
        _github.Liste = fall switch
        {
            "fehlt" => null, "gross" => new byte[Sicherheitsliste.HoechstensBytes + 1], "kaputt" => Encoding.UTF8.GetBytes("<html>"), "fremd" => Liste("2026-12-30T04:37:00Z", fremd: true),
            "alt" => Liste("2026-12-28T04:37:00Z"), _ => Liste("2026-12-30T04:37:00Z"),
        };
        (_github.KeinNetz, _github.Abbruch, _github.ListeNach, _github.Status) = (fall == "netz", fall == "abbruch", fall == "unsicher" ? "http://boese.example/x" : null, fall == "voll" ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK);
        Assert.Equal(meldung, await Grund());
        Assert.Equal(vorher, File.ReadAllBytes(Path.Combine(_ordner, "sicherheitsliste.json")));
        Assert.Equal(29, _ablage.Stand(7).Erstellt!.Value.Day);
        Assert.Single(Directory.GetFiles(_ordner));
    }

    [Fact]
    public void Kaputte_Datei_auf_dem_Geraet_zaehlt_wie_keine()
    {
        File.WriteAllText(Path.Combine(_ordner, "sicherheitsliste.json"), "{");
        Assert.Null(Neu().Stand(7).Erstellt);
    }

    [Fact]
    public async Task Neue_Liste_wirkt_erst_mit_neu_bewerten()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        var zip = new ZipBauer().Bereich("CTX-W001", "version", new { Programme = new[] { new { Name = "Google Chrome", Version = "149.0", Hersteller = "Google LLC" } } }).Bauen();
        (await c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
        async Task<JsonElement> Chrome() => (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/befunde?bereich=programm")).GetProperty("befunde").EnumerateArray().Single(b => b.GetProperty("regel").GetProperty("id").GetString() == "PRG-009");
        Assert.Equal("1 System nicht prüfbar: Keine Sicherheitsliste geladen", (await Chrome()).GetProperty("grund").GetString());

        app.GitHub.Liste = Liste();
        var stand = await (await c.PostAsync("/api/sicherheitsliste", null)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, stand.GetProperty("produkte").GetInt32());
        Assert.Equal(1, (await c.GetFromJsonAsync<JsonElement>("/api/sicherheitsliste")).GetProperty("nichtAusgewertet").GetInt32());
        Assert.Equal("NichtPruefbar", (await Chrome()).GetProperty("status").GetString());

        (await c.PostAsync($"/api/akten/{id}/bewerten", null)).EnsureSuccessStatusCode();
        var befund = await Chrome();
        Assert.Equal(("Abweichend", "150.0"), (befund.GetProperty("status").GetString(), befund.GetProperty("behobenAb").GetString()));
        Assert.Equal("CVE-0000-0001", befund.GetProperty("luecken")[0].GetProperty("cve").GetString());

        // Die Frist aus den Einstellungen wirkt ebenfalls erst mit der nächsten Bewertung
        (await c.PutAsJsonAsync("/api/einstellungen/programme", new { lueckenTage = 3000, listeTage = 9 })).EnsureSuccessStatusCode();
        Assert.Equal("Abweichend", (await Chrome()).GetProperty("status").GetString());
        (await c.PostAsync($"/api/akten/{id}/bewerten", null)).EnsureSuccessStatusCode();
        Assert.Equal("Erfuellt", (await Chrome()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Schwellen_fuer_Programme_und_Auswertungen_beruehren_sich_nicht()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        (await c.PutAsJsonAsync("/api/einstellungen/programme", new { lueckenTage = 30, listeTage = 9 })).EnsureSuccessStatusCode();
        (await c.PutAsJsonAsync("/api/einstellungen/grenzwerte", new { supportTage = 100, zertifikatTage = 50, anmeldungSekunden = 40, auslastungProzent = 70 })).EnsureSuccessStatusCode();
        var g = await c.GetFromJsonAsync<JsonElement>("/api/einstellungen/grenzwerte");
        Assert.Equal((100, 30, 9), (g.GetProperty("supportTage").GetInt32(), g.GetProperty("lueckenTage").GetInt32(), g.GetProperty("listeTage").GetInt32()));
        Assert.All(new object[] { new { lueckenTage = 0, listeTage = 7 }, new { lueckenTage = 14 }, new { lueckenTage = 14, listeTage = 4000 } },
            e => Assert.Equal(HttpStatusCode.BadRequest, c.PutAsJsonAsync("/api/einstellungen/programme", e).Result.StatusCode));
    }

    [Fact]
    public async Task Im_Demo_Modus_gilt_die_erfundene_Liste()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        app.GitHub.Liste = Liste();
        (await c.PostAsync("/api/demo/ein", null)).EnsureSuccessStatusCode();
        var antwort = await c.PostAsync("/api/sicherheitsliste", null);
        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
        Assert.Contains("Demo-Modus", await antwort.Content.ReadAsStringAsync());
        Assert.Empty(app.GitHub.Anfragen);
        Assert.Equal(6, (await c.GetFromJsonAsync<JsonElement>("/api/sicherheitsliste")).GetProperty("produkte").GetInt32());
    }

    [Fact]
    public void Quellen_der_Produkte_sind_als_Herstellerseiten_erlaubt() =>
        Assert.All(Eigene.SelectMany(p => p.Quellen).Append("www.cve.org"), q => Assert.True(Herstellerseite.Ist($"https://{q}/x"), q));
}
