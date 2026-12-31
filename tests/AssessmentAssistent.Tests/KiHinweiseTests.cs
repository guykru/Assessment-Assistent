using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class KiHinweiseTests : IAsyncLifetime
{
    private const string Hang = "Application Hang", Eigene = "Beispiel-Fachanwendung";
    private readonly AppFactory _app = new() { KiAblage = new() { Wert = NachgestellteKi.Schluessel } };
    private HttpClient _c = null!;
    private long _id;

    public async Task InitializeAsync()
    {
        _c = _app.Client();
        var akte = await (await _c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>();
        _id = akte.GetProperty("id").GetInt64();
        await Importiere("2026-12-26T09:00:00", ersetzen: false);
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    private async Task Importiere(string beginn, bool ersetzen, params (string Quelle, int Id)[] weitere)
    {
        if (weitere.Length == 0) weitere = [(Hang, 1002), (Eigene, 300), ("MusterAG-Schnittstelle", 1), ("Dienst CTX-W001", 2)];
        var zip = new ZipBauer().Beginn(beginn).Bereich("CTX-W001", "ereignis", new
        {
            TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00", Protokolle = Array.Empty<object>(), Quellen = Array.Empty<object>(), Gruppen = Array.Empty<object>(),
            Weitere = weitere.Select(w => new { w.Quelle, w.Id, Protokoll = "Application", Stufe = "Fehler", Anzahl = 987 }),
        }).Bauen();
        (await _c.PostAsync($"/api/akten/{_id}/import?ersetzen={ersetzen}", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
    }

    private Task<HttpResponseMessage> Zustimmung(bool erteilt) => _c.PutAsJsonAsync($"/api/akten/{_id}/ki-zustimmungen", new { hinweis = erteilt, analyse = false });
    private Task<HttpResponseMessage> Hole(string quelle = Hang, int id = 1002, bool nameGeprueft = false) => _c.PostAsJsonAsync($"/api/akten/{_id}/ki-hinweise", new { quelle, id, nameGeprueft });
    private Task<JsonElement> Seite() => _c.GetFromJsonAsync<JsonElement>($"/api/akten/{_id}/ereignisse");
    private async Task<JsonElement> Zeile(string quelle = Hang) => (await Seite()).GetProperty("ohneRegel").EnumerateArray().Single(o => o.GetProperty("quelle").GetString() == quelle);

    private async Task Abgelehnt(HttpStatusCode status, string meldung, Task<HttpResponseMessage> anfrage)
    {
        var a = await anfrage;
        Assert.Equal((status, meldung), (a.StatusCode, (await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString()));
        Assert.Empty(_app.Ki.Anfragen);
    }

    [Fact]
    public async Task Hinweis_steht_beim_Ereignis()
    {
        Assert.False((await Seite()).GetProperty("ki").GetProperty("erlaubt").GetBoolean()); // Standard ist aus
        (await Zustimmung(true)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await Hole()).StatusCode);
        var ki = (await Seite()).GetProperty("ki");
        Assert.True(ki.GetProperty("erlaubt").GetBoolean() && ki.GetProperty("schluesselVorhanden").GetBoolean());
        var h = (await Zeile()).GetProperty("hinweis");
        Assert.Equal(("Erfundene Ursache.", "Erfundene Empfehlung.", "Claude Opus 5.6", false), (h.GetProperty("ursache").GetString(), h.GetProperty("empfehlung").GetString(),
            h.GetProperty("modell").GetString(), h.GetProperty("uebernommen").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, (await Zeile(Eigene)).GetProperty("hinweis").ValueKind);
        var gesendet = Assert.Single(_app.Ki.Anfragen);
        foreach (var geheim in new[] { "Muster", "CTX-W001", "987", "Fehler" }) Assert.DoesNotContain(geheim, gesendet.Kopf + gesendet.Inhalt);
    }

    [Fact]
    public async Task KI_Anfrage_enthaelt_keinen_Kontonamen()
    {
        var zip = new ZipBauer().Modus("Verwaltungsserver").Beginn("2026-12-26T09:30:00").Bereich("MGMT-01", "ad", new
        {
            Domaene = "geheim.example", Gruppen = new { SchemaAdmins = new { Anzahl = 1, Namen = new[] { "a.beispiel.adm" } } },
        }).Bauen();
        (await _c.PostAsync($"/api/akten/{_id}/import?ersetzen=false", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
        Assert.Contains("a.beispiel.adm", await _c.GetStringAsync($"/api/akten/{_id}/befunde"));
        await Zustimmung(true);
        Assert.Equal(HttpStatusCode.NoContent, (await Hole()).StatusCode);
        var gesendet = Assert.Single(_app.Ki.Anfragen);
        foreach (var geheim in new[] { "a.beispiel", "geheim.example", "MGMT-01" }) Assert.DoesNotContain(geheim, gesendet.Kopf + gesendet.Inhalt);
    }

    [Fact]
    public async Task Ohne_Zustimmung() => await Abgelehnt(HttpStatusCode.Conflict, "Für diesen Kunden ist keine Zustimmung zu KI-Hinweisen bestätigt.", Hole());

    [Fact]
    public async Task Ohne_Schluessel()
    {
        await Zustimmung(true);
        _app.KiAblage.Wert = null;
        await Abgelehnt(HttpStatusCode.Conflict, "Bitte zuerst den Schlüssel für die KI-Hinweise eintragen.", Hole());
    }

    [Fact]
    public async Task Abgeschlossene_Akte()
    {
        await Zustimmung(true);
        new Akten.Aktenablage(new Akten.Datenbank(Path.Combine(_app.Ordner, "akten.db"))).SetzeStand(_id, Akten.Aktenstand.Abgeschlossen);
        await Abgelehnt(HttpStatusCode.Conflict, "Die Akte ist abgeschlossen.", Hole());
    }

    [Theory]
    [InlineData("MusterAG-Schnittstelle", 1)]
    [InlineData("Dienst CTX-W001", 2)]
    public async Task Quelle_mit_Kundenname_oder_Servername(string quelle, int id)
    {
        await Zustimmung(true);
        Assert.Equal("Gesperrt", (await Zeile(quelle)).GetProperty("urteil").GetString());
        await Abgelehnt(HttpStatusCode.Conflict, "Der Name der Quelle enthält den Namen des Kunden oder eines Systems, oder er ist kein üblicher Name einer Quelle. Er wird nicht übertragen.", Hole(quelle, id, nameGeprueft: true));
    }

    [Theory]
    [InlineData("Freier Text", 1002)]
    [InlineData(Hang, 1003)]
    [InlineData(null, 1002)]
    public async Task Nur_Ereignisse_dieser_Akte(string? quelle, int id)
    {
        await Zustimmung(true);
        await Abgelehnt(HttpStatusCode.BadRequest, "Dieses Ereignis steht nicht unter «Ohne geprüfte Regel».", Hole(quelle!, id));
    }

    [Fact]
    public async Task Unbekannte_Quelle_braucht_eine_Bestaetigung()
    {
        await Zustimmung(true);
        await Abgelehnt(HttpStatusCode.Conflict, "Bitte zuerst bestätigen, dass der Name der Quelle den Kunden nicht verrät.", Hole(Eigene, 300));
        Assert.Equal(HttpStatusCode.NoContent, (await Hole(Eigene, 300, nameGeprueft: true)).StatusCode);
        Assert.Single(_app.Ki.Anfragen);
    }

    [Fact]
    public async Task In_der_Demo_gesperrt()
    {
        await _c.PostAsync("/api/demo/ein", null);
        var muster = (await _c.GetFromJsonAsync<JsonElement>("/api/akten")).EnumerateArray().Single(a => a.GetProperty("name").GetString() == "Muster AG").GetProperty("id").GetInt64();
        await _c.PutAsJsonAsync($"/api/akten/{muster}/ki-zustimmungen", new { hinweis = true, analyse = false });
        await Abgelehnt(HttpStatusCode.Conflict, "Im Demo-Modus sind KI-Hinweise gesperrt.", _c.PostAsJsonAsync($"/api/akten/{muster}/ki-hinweise", new { quelle = Hang, id = 1002 }));
        await Abgelehnt(HttpStatusCode.Conflict, "Im Demo-Modus sind KI-Hinweise gesperrt.", _c.DeleteAsync("/api/ki/schluessel"));
        var zeile = (await _c.GetFromJsonAsync<JsonElement>($"/api/akten/{muster}/ereignisse")).GetProperty("ohneRegel")[0];
        Assert.Equal("Erfundenes Beispiel", zeile.GetProperty("hinweis").GetProperty("modell").GetString());
    }

    [Fact]
    public async Task Zwei_Klicks_eine_Anfrage()
    {
        await Zustimmung(true);
        var weiter = new TaskCompletionSource();
        _app.Ki.BeimFragen = () => weiter.Task;
        var klicks = new[] { Hole(), Hole() };
        for (var i = 0; i < 200 && _app.Ki.Anfragen.Count == 0; i++) await Task.Delay(10);
        await Task.Delay(100);
        weiter.SetResult();
        Assert.All(await Task.WhenAll(klicks), a => Assert.Equal(HttpStatusCode.NoContent, a.StatusCode));
        (await Hole()).EnsureSuccessStatusCode();
        Assert.Single(_app.Ki.Anfragen);
    }

    [Fact]
    public async Task Kunde_waehrend_der_Anfrage_geloescht()
    {
        await Zustimmung(true);
        _app.Ki.BeimFragen = async () => (await _c.DeleteAsync($"/api/akten/{_id}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await Hole()).StatusCode);
    }

    [Fact]
    public async Task Hinweise_aendern_keine_Befunde()
    {
        await Zustimmung(true);
        var vorher = await _c.GetStringAsync($"/api/akten/{_id}/befunde");
        (await Hole()).EnsureSuccessStatusCode();
        var nr = (await Zeile()).GetProperty("hinweis").GetProperty("id").GetInt64();
        (await _c.PutAsJsonAsync($"/api/akten/{_id}/ki-hinweise/{nr}", new { uebernommen = true })).EnsureSuccessStatusCode();
        Assert.True((await Zeile()).GetProperty("hinweis").GetProperty("uebernommen").GetBoolean());
        Assert.Equal(vorher, await _c.GetStringAsync($"/api/akten/{_id}/befunde"));
        (await _c.DeleteAsync($"/api/akten/{_id}/ki-hinweise/{nr}")).EnsureSuccessStatusCode();
        Assert.Equal(JsonValueKind.Null, (await Zeile()).GetProperty("hinweis").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.DeleteAsync($"/api/akten/{_id}/ki-hinweise/{nr}")).StatusCode);
    }

    [Fact]
    public async Task Widerruf_sperrt_neue_Abfragen_und_laesst_Vorhandenes()
    {
        await Zustimmung(true);
        (await Hole()).EnsureSuccessStatusCode();
        (await Zustimmung(false)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Hole(Eigene, 300, nameGeprueft: true)).StatusCode);
        Assert.Single(_app.Ki.Anfragen);
        Assert.Equal(JsonValueKind.Object, (await Zeile()).GetProperty("hinweis").ValueKind);
    }

    [Fact]
    public async Task Fehler_des_Dienstes_speichert_nichts()
    {
        await Zustimmung(true);
        _app.Ki.Status = HttpStatusCode.Unauthorized;
        var a = await Hole();
        Assert.Equal(HttpStatusCode.Conflict, a.StatusCode);
        Assert.Contains("lehnt den Schl", await a.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, (await Zeile()).GetProperty("hinweis").ValueKind);
        _app.Ki.Status = HttpStatusCode.OK;
        Assert.Equal(HttpStatusCode.NoContent, (await Hole()).StatusCode);
    }

    [Fact]
    public async Task Hinweis_verschwindet_mit_dem_Ereignis_und_kommt_wieder()
    {
        await Zustimmung(true);
        (await Hole()).EnsureSuccessStatusCode();
        await Importiere("2026-12-27T09:00:00", true, (Eigene, 300));
        Assert.Single((await Seite()).GetProperty("ohneRegel").EnumerateArray());
        await Importiere("2026-12-28T09:00:00", true, (Hang.ToUpperInvariant(), 1002));
        Assert.Equal(JsonValueKind.Object, (await Zeile(Hang.ToUpperInvariant())).GetProperty("hinweis").ValueKind);
        (await Hole(Hang.ToUpperInvariant())).EnsureSuccessStatusCode();
        Assert.Single(_app.Ki.Anfragen);
    }

    [Fact]
    public async Task Fremder_Hinweis_ist_nicht_erreichbar()
    {
        await Zustimmung(true);
        (await Hole()).EnsureSuccessStatusCode();
        var nr = (await Zeile()).GetProperty("hinweis").GetProperty("id").GetInt64();
        var andere = (await (await _c.PostAsJsonAsync("/api/akten", new { name = "Test AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        Assert.Equal(HttpStatusCode.NotFound, (await _c.DeleteAsync($"/api/akten/{andere}/ki-hinweise/{nr}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.PutAsJsonAsync($"/api/akten/{andere}/ki-hinweise/{nr}", new { uebernommen = true })).StatusCode);
    }

    [Fact]
    public async Task Schluessel_eintragen_und_nirgends_wiederfinden()
    {
        _app.KiAblage.Wert = null;
        var falsch = await _c.PutAsJsonAsync("/api/ki/schluessel", new { schluessel = "geheim falsch" });
        Assert.Equal(HttpStatusCode.BadRequest, falsch.StatusCode);
        Assert.DoesNotContain("geheim", await falsch.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await _c.PutAsJsonAsync("/api/ki/schluessel", new { schluessel = $" {NachgestellteKi.Schluessel}\n" })).StatusCode);
        Assert.Equal(NachgestellteKi.Schluessel, _app.KiAblage.Wert);

        await Zustimmung(true);
        var texte = new StringBuilder();
        foreach (var status in new[] { HttpStatusCode.BadRequest, HttpStatusCode.InternalServerError, HttpStatusCode.OK })
        {
            _app.Ki.Status = status;
            texte.Append(await (await Hole()).Content.ReadAsStringAsync());
        }
        texte.Append(await _c.GetStringAsync("/api/ki")).Append((await Seite()).GetRawText());
        foreach (var datei in Directory.GetFiles(_app.Ordner, "*", SearchOption.AllDirectories))
        {
            using var s = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            texte.Append(new StreamReader(s, Encoding.Latin1).ReadToEnd());
        }
        Assert.DoesNotContain(NachgestellteKi.Schluessel, texte.ToString());
        Assert.Contains("\"schluesselVorhanden\":true", texte.ToString());

        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync("/api/ki/schluessel")).StatusCode);
        Assert.Null(_app.KiAblage.Wert);
    }
}
