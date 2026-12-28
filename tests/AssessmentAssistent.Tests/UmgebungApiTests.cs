using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Tests.Erfunden;
using Microsoft.Extensions.DependencyInjection;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

public sealed class UmgebungApiTests : IAsyncLifetime
{
    private readonly AppFactory _app = new();
    private HttpClient _c = null!;

    public Task InitializeAsync() { _c = _app.Client(); return Task.CompletedTask; }
    public async Task DisposeAsync() => await _app.DisposeAsync();

    private static string Version2016 => JsonDocument.Parse(Version("10.0.14393.1", name: "Windows Server 2016 Standard")).RootElement.GetProperty("version").GetRawText();
    private static string Version2022 => JsonDocument.Parse(Version(mehr: ", \"Updates\": []")).RootElement.GetProperty("version").GetRawText();
    private static readonly object Zertifikat = new { Zertifikate = new[] { new { Name = "ctx.example", Herausgeber = "Muster CA", GueltigBis = "2020-01-01T00:00:00", Zwecke = Array.Empty<string>(), SelbstSigniert = false } } };

    private async Task<long> Akte(ZipBauer? zip)
    {
        var id = (await (await _c.PostAsJsonAsync("/api/akten", new { name = $"Muster {Guid.NewGuid():N}" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        if (zip is not null) await Importiere(id, zip);
        return id;
    }

    private async Task Importiere(long id, ZipBauer zip, string frage = "") =>
        (await _c.PostAsync($"/api/akten/{id}/import{frage}", new ByteArrayContent(zip.Bauen()))).EnsureSuccessStatusCode();

    private Task<JsonElement> Hole(long id) => _c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/umgebung");
    private Task<HttpResponseMessage> Waehle(long id, string name, bool an) => _c.PutAsJsonAsync($"/api/akten/{id}/auswertungen/{name}/bericht", new { imBericht = an });
    private static string[] Luecken(JsonElement e, string name) => [.. e.GetProperty(name).GetProperty("luecken").EnumerateArray().Select(l => l.GetString()!)];

    [Fact]
    public async Task Altes_Zip_nennt_die_Luecke()
    {
        var e = await Hole(await Akte(new ZipBauer().Bereich("W1", "version", Version2016).Bereich("W2", "version", Version2016)));
        Assert.Equal(2, e.GetProperty("worker").GetInt32());
        foreach (var name in new[] { "zertifikate", "ballast" })
        {
            Assert.Equal(["Mit diesem Sammler nicht gelesen"], Luecken(e, name));
            Assert.Equal(JsonValueKind.Null, e.GetProperty(name).GetProperty("inhalt").ValueKind);
        }
        Assert.Equal(["Mit diesem Sammler nicht gelesen"], Luecken(e, "teamsEdge"));
        Assert.Equal(["Updates: mit diesem Sammler nicht gelesen"], Luecken(e, "unterschiede"));
        Assert.Empty(Luecken(e, "supportende"));
        Assert.Equal("Windows Server 2016", e.GetProperty("supportende").GetProperty("inhalt").GetProperty("zeilen")[0].GetProperty("produkt").GetString());
    }

    [Fact]
    public async Task Nur_einzelne_Worker_ohne_Daten_werden_genannt()
    {
        var zip = new ZipBauer().Bereich("W1", "version", Version2022).Bereich("W1", "zertifikate", Zertifikat)
            .Bereich("W2", "version", Version2022).Bereich("W2", "zertifikate", null, "nicht gelesen", "Zugriff verweigert").Bereich("W3", "version", Version2022).Bereich("W4", "ereignis", new { });
        var e = await Hole(await Akte(zip));
        Assert.Equal(["Mit diesem Sammler nicht gelesen: W3", "Zugriff verweigert: W2"], Luecken(e, "zertifikate"));
        Assert.Equal("Abgelaufen", e.GetProperty("zertifikate").GetProperty("inhalt")[0].GetProperty("frist").GetString());
        Assert.Equal(3, e.GetProperty("worker").GetInt32());
    }

    [Fact]
    public async Task Ein_Worker_und_leere_Akte()
    {
        var e = await Hole(await Akte(new ZipBauer().Bereich("W1", "version", Version2022)));
        Assert.Equal(JsonValueKind.Null, e.GetProperty("unterschiede").GetProperty("inhalt").ValueKind);
        Assert.Equal(["Ein Vergleich braucht mindestens zwei Worker"], Luecken(e, "unterschiede"));
        e = await Hole(await Akte(null));
        Assert.Equal((0, JsonValueKind.Null), (e.GetProperty("worker").GetInt32(), e.GetProperty("supportende").GetProperty("inhalt").ValueKind));
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync("/api/akten/99/umgebung")).StatusCode);
    }

    /// <summary>Eine neue Liste kommt mit einem Update. Die Akte zeigt weiter, was bewertet wurde.</summary>
    [Fact]
    public async Task Geaenderte_Liste_wirkt_erst_mit_Neu_bewerten()
    {
        var (listen, daten) = (Directory.CreateTempSubdirectory("aa-listen-").FullName, Directory.CreateTempSubdirectory("aa-daten-").FullName);
        try
        {
            foreach (var d in Directory.GetFiles(Path.Combine(Start.Programm.Ordner, "listen"), "*.yaml")) File.Copy(d, Path.Combine(listen, Path.GetFileName(d)));
            AppFactory App() => new() { Ordner = daten, OrdnerBehalten = true, Listenordner = listen };
            long id;
            await using (var app = App())
            {
                (_c, var bisher) = (app.Client(), _c);
                id = await Akte(new ZipBauer().Bereich("W1", "version", Version2016));
                Assert.Equal("12.01.2027", await Termin());
                _c = bisher;
            }
            var datei = Path.Combine(listen, "support-ende.yaml");
            File.WriteAllText(datei, File.ReadAllText(datei).Replace("2027-01-12", "2028-02-13"));
            await using (var app = App())
            {
                _c = app.Client();
                Assert.Equal("12.01.2027", await Termin());
                (await _c.PostAsync($"/api/akten/{id}/bewerten", null)).EnsureSuccessStatusCode();
                Assert.Equal("13.02.2028", await Termin());
                using var scope = app.Services.CreateScope();
                scope.ServiceProvider.GetRequiredService<Datenbank>().Schreiben(v => v.Fuehre("UPDATE bewertung SET listen=json_set(listen, '$.Termine', json('[]'))"));
                Assert.Null(await Termin());
                scope.ServiceProvider.GetRequiredService<Datenbank>().Schreiben(v => v.Fuehre("UPDATE bewertung SET listen=NULL")); // Bewertung von früher
                Assert.Equal("13.02.2028", await Termin());
            }

            async Task<string?> Termin()
            {
                var zeilen = (await Hole(id)).GetProperty("supportende").GetProperty("inhalt").GetProperty("zeilen").EnumerateArray().ToArray();
                return zeilen.Length == 0 ? null : zeilen[0].GetProperty("termin").GetProperty("anzeige").GetString();
            }
        }
        finally
        {
            Directory.Delete(listen, true);
            Directory.Delete(daten, true);
        }
    }

    [Fact]
    public async Task Fehlende_Angaben_werden_abgelehnt_statt_geraten()
    {
        var id = await Akte(new ZipBauer().Bereich("W1", "version", Version2022));
        foreach (var (pfad, inhalt) in new (string, object)[] { ($"akten/{id}/auswertungen/ballast/bericht", new { }), ("einstellungen/grenzwerte", new { supportTage = 30 }), ("einstellungen/schwellen", new { mindestensWorker = 2 }) })
            Assert.Equal(HttpStatusCode.BadRequest, (await _c.PutAsJsonAsync("/api/" + pfad, inhalt)).StatusCode);
        Assert.True((await Hole(id)).GetProperty("ballast").GetProperty("imBericht").GetBoolean());
        Assert.Equal(365, (await _c.GetFromJsonAsync<JsonElement>("/api/einstellungen/grenzwerte")).GetProperty("supportTage").GetInt32());
    }

    [Fact]
    public async Task Seiten_nutzen_die_Schwellen_der_Bewertung()
    {
        var id = await Akte(new ZipBauer().Bereich("W1", "version", Version2016));
        (await _c.PutAsJsonAsync("/api/einstellungen/grenzwerte", new Auswertungen.Grenzwerte(1, 1, 1, 1))).EnsureSuccessStatusCode();
        async Task<int> Tage(string seite) => (await _c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/{seite}")).GetProperty("grenzwerte").GetProperty("supportTage").GetInt32();
        Assert.Equal((365, 365), (await Tage("umgebung"), await Tage("betrieb")));
        (await _c.PostAsync($"/api/akten/{id}/bewerten", null)).EnsureSuccessStatusCode();
        Assert.Equal((1, 1), (await Tage("umgebung"), await Tage("betrieb")));
    }

    [Fact]
    public async Task Ein_einzelner_Worker_heisst_nicht_nicht_gelesen()
    {
        var e = await Hole(await Akte(new ZipBauer().Bereich("W1", "version", Version2022)));
        Assert.Equal(("nur ein Worker", "nicht gelesen"), (e.GetProperty("unterschiede").GetProperty("kurz").GetString(), e.GetProperty("ballast").GetProperty("kurz").GetString()));
    }

    [Fact]
    public async Task Abwahl_bleibt_nach_neuem_Import()
    {
        var zip = () => new ZipBauer().Bereich("W1", "version", Version2022);
        var id = await Akte(zip());
        bool An(JsonElement e, string name) => e.GetProperty(name).GetProperty("imBericht").GetBoolean();
        Assert.True(An(await Hole(id), "teamsEdge"));
        Assert.Equal(HttpStatusCode.NoContent, (await Waehle(id, "teams-edge", false)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Waehle(id, "teams-edge", false)).StatusCode);
        await Importiere(id, zip().Beginn("2026-12-27T09:00:00"), "?ersetzen=true");
        var e = await Hole(id);
        Assert.Equal((false, true), (An(e, "teamsEdge"), An(e, "ballast")));
        await Waehle(id, "teams-edge", true);
        Assert.True(An(await Hole(id), "teamsEdge"));
    }

    [Fact]
    public async Task Unbekannte_Auswertung_und_abgeschlossene_Akte()
    {
        var id = await Akte(new ZipBauer().Bereich("W1", "version", Version2022));
        Assert.Equal(HttpStatusCode.NotFound, (await Waehle(id, "erfunden", false)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Waehle(99, "ballast", false)).StatusCode);
        new Datenbank(Path.Combine(_app.Ordner, "akten.db")).Schreiben(v => v.Fuehre("UPDATE akte SET stand='Abgeschlossen'"));
        Assert.Equal(HttpStatusCode.Conflict, (await Waehle(id, "ballast", false)).StatusCode);
    }
}
