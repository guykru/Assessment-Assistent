using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class PraesentationTests : IAsyncLifetime
{
    private readonly string _regeln = Directory.CreateTempSubdirectory("aa-regeln-").FullName;
    private AppFactory _app = null!;
    private HttpClient _c = null!;
    private long _id;
    private string Basis => $"/api/akten/{_id}";

    public async Task InitializeAsync()
    {
        for (var i = 1; i <= 3; i++) Regel($"DEF-00{i}", "defender", $"pfad: defender/A{i}\nvergleich: gleich\nsollwert: 1" + (i == 3 ? "\nerfahrungswert: true" : ""));
        Regel("AD-010", "ad", "pfad: ad/Konten/Spn/Anzahl\nvergleich: gleich\nsollwert: 0\neinzelheiten: ad/Konten/Spn/Namen", "verwaltungsserver");
        Regel("EVT-001", "ereignis", "ereignis: Application Error/1000\nab: schwelle");
        _app = new AppFactory { Regelordner = _regeln };
        _c = _app.Client();
        await Anlegen("Test AG");
        _id = await Anlegen("Muster AG");
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        Directory.Delete(_regeln, recursive: true);
    }

    private void Regel(string id, string bereich, string pruefung, string gilt = "citrix-worker") => File.WriteAllText(Path.Combine(_regeln, id + ".yaml"),
        $"id: {id}\ntitel: Titel {id}\nbereich: {bereich}\ngilt_fuer: {gilt}\n{pruefung}\nschwere: hoch\nbegruendung: Weil {id}.\nmassnahme: Tun {id}.\nquelle: https://example.com/quelle\nstand_der_quelle: 2026-12-26\n");

    private async Task<long> Anlegen(string name) =>
        (await (await _c.PostAsJsonAsync("/api/akten", new { name })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();

    private async Task Importiere(ZipBauer zip) => (await _c.PostAsync(Basis + "/import?ersetzen=true", new ByteArrayContent(zip.Bauen()))).EnsureSuccessStatusCode();

    private Task Worker(int wert = 0, int a3 = 0) => Importiere(new ZipBauer().Beginn($"2026-12-26T09:00:0{wert + a3}").Bereich("CTX-W001", "defender", new { A1 = wert, A2 = wert, A3 = a3 })
        .Bereich("CTX-W001", "ereignis", new
        {
            TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00",
            Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-03T08:00:00", TageGelesen = 9 } },
            Quellen = new[] { new { Quelle = "Application Error", Protokoll = "Application", Ids = new[] { 1000 }, Gelesen = true, Grund = "" } },
            Gruppen = new[] { new { Quelle = "Application Error", Id = 1000, Stufe = "Fehler", Programm = "OUTLOOK.EXE", Modul = "beispiel-addin.dll", Code = "", Textklasse = "", Anzahl = 12 } },
            Weitere = Array.Empty<object>(),
        }));

    private async Task Waehle(params string[] ids) => (await _c.PutAsJsonAsync(Basis + "/auswahl", new { regelIds = ids })).EnsureSuccessStatusCode();
    private async Task Akzeptiere(string id, string weil) => (await _c.PutAsJsonAsync($"{Basis}/befunde/{id}/akzeptiert", new { weil })).EnsureSuccessStatusCode();
    private Task<JsonElement> Praesentation() => _c.GetFromJsonAsync<JsonElement>(Basis + "/praesentation");
    private static string[] Titel(JsonElement liste) => [.. liste.EnumerateArray().Select(b => b.GetProperty("titel").GetString()!)];

    private async Task Abgelehnt(string meldung)
    {
        var a = await _c.GetAsync(Basis + "/praesentation");
        Assert.Equal((HttpStatusCode.Conflict, meldung), (a.StatusCode, (await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString()));
    }

    [Fact]
    public async Task Zeigt_die_gewaehlten_Befunde_in_der_gewaehlten_Reihenfolge()
    {
        await Worker();
        await Waehle("DEF-003", "DEF-001");
        (await _c.PutAsJsonAsync(Basis + "/befunde/DEF-001", new { titel = "Eigener Titel" })).EnsureSuccessStatusCode();
        var p = await Praesentation();
        Assert.Equal(("Muster AG", false), (p.GetProperty("kunde").GetString(), p.GetProperty("demo").GetBoolean()));
        Assert.Equal(["Titel DEF-003", "Eigener Titel"], Titel(p.GetProperty("befunde")));
        var b = p.GetProperty("befunde")[0];
        Assert.Equal(("defender", "Hoch", "Weil DEF-003.", "Tun DEF-003."),
            (b.GetProperty("bereich").GetString(), b.GetProperty("schwere").GetString(), b.GetProperty("begruendung").GetString(), b.GetProperty("massnahme").GetString()));
    }

    [Fact]
    public async Task Eigene_Vorgaben_sind_als_Erfahrungswert_gekennzeichnet()
    {
        await Worker();
        await Waehle("DEF-001", "DEF-003", "EVT-001");
        Assert.Equal([false, true, true], (await Praesentation()).GetProperty("befunde").EnumerateArray().Select(b => b.GetProperty("erfahrungswert").GetBoolean()));
    }

    [Fact]
    public async Task Ohne_Auswahl_kommt_409_mit_Bitte_zuerst_Befunde_waehlen()
    {
        await Abgelehnt("Zuerst ein ZIP importieren. Bewerten lassen sich Worker, Server, Active Directory und Entra ID.");
        await Worker();
        await Abgelehnt("Bitte zuerst Befunde wählen.");
    }

    [Fact]
    public async Task Ohne_Abweichung_ist_die_Liste_leer_und_die_Praesentation_moeglich()
    {
        await Worker(1, 1);
        await Akzeptiere("EVT-001", "Bekannt.");
        Assert.Empty((await Praesentation()).GetProperty("befunde").EnumerateArray());
    }

    [Fact]
    public async Task Akzeptierte_stehen_mit_Begruendung_da_verfallene_nicht()
    {
        await Worker();
        await Akzeptiere("DEF-001", "Anderswo geregelt.");
        await Waehle("DEF-002");
        var a = Assert.Single((await Praesentation()).GetProperty("akzeptiert").EnumerateArray());
        Assert.Equal(("Titel DEF-001", "Hoch", "Anderswo geregelt."), (a.GetProperty("titel").GetString(), a.GetProperty("schwere").GetString(), a.GetProperty("weil").GetString()));
        await Worker(2);
        await Waehle("DEF-002");
        Assert.Empty((await Praesentation()).GetProperty("akzeptiert").EnumerateArray());
    }

    [Fact]
    public async Task Nicht_gelesene_Bereiche_sind_als_nicht_gelesen_dabei()
    {
        await Worker();
        await Waehle("DEF-001");
        var bereiche = (await Praesentation()).GetProperty("bereiche").EnumerateArray().ToDictionary(b => b.GetProperty("bereich").GetString()!);
        Assert.Equal((true, false, false), (bereiche["defender"].GetProperty("gelesen").GetBoolean(), bereiche["fslogix"].GetProperty("gelesen").GetBoolean(), bereiche["entra"].GetProperty("gelesen").GetBoolean()));
    }

    [Fact]
    public async Task Antwort_nennt_weder_andere_Kunden_noch_Server_noch_Konten()
    {
        await Worker();
        await Importiere(new ZipBauer().Modus("Verwaltungsserver").Beginn("2026-12-26T09:30:00")
            .Bereich("MGMT-01", "ad", new { Domaene = "muster.example", Konten = new { Spn = new { Anzahl = 1, Namen = new[] { "a.beispiel.adm" } } } }));
        Assert.Contains("a.beispiel.adm", await _c.GetStringAsync(Basis + "/befunde")); // sonst prüft der Test nichts
        await Waehle("AD-010", "EVT-001");
        var text = await _c.GetStringAsync(Basis + "/praesentation");
        Assert.Contains("Titel AD-010", text);
        Assert.Contains("Outlook stürzt ab", text);
        Assert.All(["Test AG", "CTX-W001", "MGMT-01", "a.beispiel.adm", "beispiel-addin.dll", "muster.example"], w => Assert.DoesNotContain(w, text));
    }

    [Fact]
    public async Task Seite_laedt_kein_Menue()
    {
        var seite = await _c.GetStringAsync("/praesentation.html");
        Assert.Equal(["js/01-grundlagen.js", "js/11-praesentation.js"], System.Text.RegularExpressions.Regex.Matches(seite, "src=\"(js/[^\"]+)\"").Select(m => m.Groups[1].Value));
    }
}
