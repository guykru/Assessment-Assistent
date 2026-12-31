using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

/// <summary>Vom Klick bis zur gespeicherten Analyse. Alle Namen, Zeiten und Antworten sind erfunden.</summary>
public sealed class KiAnalysenTests : IAsyncLifetime
{
    private const string Regel = "EVT-001", Antwort = """
        {"ursachen":[{"titel":"Modul A auf Worker 1","dafuer":[{"text":"Modul A steht in jedem Absturz auf Worker 1.","angaben":[3]}],"dagegen":[],"pruefen":"Add-in auf Worker 1 abschalten.","bedeutung":"Bleibt der Absturz aus, liegt es an Modul A."}],"fehlt":["Version auf Worker 2"]}
        """, Nachfrage = """{"antwort":"Ja, Worker 1 zuerst.","angaben":[3,99]}""";
    private const string Veraltet = "Die Daten haben sich geändert. Bitte die neue Vorschau prüfen.";
    private readonly AppFactory _app = new() { KiAblage = new() { Wert = NachgestellteKi.Schluessel }, Ki = new() { Text = Antwort } };
    private HttpClient _c = null!;
    private long _id;

    public async Task InitializeAsync()
    {
        _c = _app.Client();
        _id = (await Json(_c.PostAsJsonAsync("/api/akten", new { name = "Muster Treuhand AG" }))).GetProperty("id").GetInt64();
        await Importiere("2026-12-26T18:00:00", "CTX-W001", "CTX-W002");
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    // ---------- Hilfen ----------

    private static async Task<JsonElement> Json(Task<HttpResponseMessage> anfrage)
    {
        var a = await anfrage;
        Assert.True(a.IsSuccessStatusCode, await a.Content.ReadAsStringAsync());
        return await a.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static object Ereignis(int anzahl)
    {
        string[] zeiten = [.. Enumerable.Range(0, anzahl).Select(i => $"2026-12-26T{8 + i / 2:00}:{i % 2 * 30:00}:00").Reverse()];
        return new
        {
            TageGewaehlt = 14, Bis = "2026-12-26T18:00:00", LetzterStart = "2026-12-24T03:10:00", DoppelteStunden = Array.Empty<string>(),
            Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-12T08:00:00", TageGelesen = 14 } },
            Quellen = new[] { new { Quelle = "Application Error", Protokoll = "Application", Ids = new[] { 1000 }, Gelesen = true, Grund = "" } },
            Gruppen = new[] { new { Quelle = "Application Error", Id = 1000, Stufe = "Fehler", Programm = "OUTLOOK.EXE", Modul = "dokuplus.dll", Code = "0xC0000005", Textklasse = "", Anzahl = anzahl, AnzahlBenutzer = 2, Grund = "", Name = "", Datei = "", Einstufung = "",
                ProgrammVersion = "16.0.17928", ModulVersion = "4.2.0", Erste = zeiten[^1], Letzte = zeiten[0], Zeitpunkte = zeiten } },
            Addins = Array.Empty<object>(), Weitere = new[] { new { Quelle = "Application Hang", Id = 1002, Protokoll = "Application", Stufe = "Fehler", Anzahl = 5 } },
        };
    }

    private async Task Importiere(string beginn, params string[] systeme)
    {
        var zip = systeme.Aggregate(new ZipBauer().Beginn(beginn), (b, s) => b.Bereich(s, "ereignis", Ereignis(12))).Bauen();
        (await _c.PostAsync($"/api/akten/{_id}/import?ersetzen=true", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
    }

    private string A => $"/api/akten/{_id}";
    private Task<HttpResponseMessage> Zustimmung(bool erteilt) => _c.PutAsJsonAsync($"{A}/ki-zustimmungen", new { hinweis = false, analyse = erteilt });
    private Task<JsonElement> Vorschau(params string[] freigegeben) => Json(_c.PostAsJsonAsync($"{A}/ki-analysen/vorschau", new { regelId = Regel, freigegeben }));
    private Task<HttpResponseMessage> Sende(string pruefsumme, long? ersetzt = null, params string[] freigegeben) => _c.PostAsJsonAsync($"{A}/ki-analysen", new { regelId = Regel, freigegeben, pruefsumme, ersetzt });
    private async Task<HttpResponseMessage> Analysiere(long? ersetzt = null) => await Sende((await Vorschau()).GetProperty("pruefsumme").GetString()!, ersetzt);
    private async Task<JsonElement> Analyse() => (await _c.GetFromJsonAsync<JsonElement>($"{A}/ki-analysen/{Regel}")).GetProperty("analyse");
    private async Task<JsonElement[]> Liste() => [.. (await _c.GetFromJsonAsync<JsonElement>($"{A}/ki-uebertragungen")).EnumerateArray()];
    private async Task<long> Nr() => (await Analyse()).GetProperty("id").GetInt64();
    private async Task Bereit()
    {
        await Zustimmung(true);
        Assert.Equal(HttpStatusCode.NoContent, (await Analysiere()).StatusCode);
    }

    private async Task<HttpResponseMessage> Frage(string text, long? nr = null)
    {
        var n = nr ?? await Nr();
        var v = await Json(_c.PostAsJsonAsync($"{A}/ki-analysen/{n}/fragen/vorschau", new { text }));
        _app.Ki.Text = Nachfrage;
        return await _c.PostAsJsonAsync($"{A}/ki-analysen/{n}/fragen", new { text, pruefsumme = v.GetProperty("pruefsumme").GetString() });
    }

    private static async Task Meldung(string meldung, HttpResponseMessage a, HttpStatusCode status = HttpStatusCode.Conflict) =>
        Assert.Equal((status, meldung), (a.StatusCode, (await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString()));

    private async Task NichtsGesendet(string meldung, HttpResponseMessage a)
    {
        await Meldung(meldung, a);
        Assert.Empty(_app.Ki.Anfragen);
        Assert.Empty(await Liste());
    }

    private Akten.Datenbank Db => new(Path.Combine(_app.Ordner, "akten.db"));
    private string? Wert(string sql) => Db.Lesen(v => Akten.SqliteErweiterungen.Lies(v, sql, r => r.IsDBNull(0) ? null : r.GetValue(0).ToString()).Single());
    private async Task EntferneImport(int nr = 0)
    {
        var importe = await _c.GetFromJsonAsync<JsonElement>($"{A}/importe");
        (await _c.DeleteAsync($"{A}/importe/{importe[nr].GetProperty("id").GetInt64()}")).EnsureSuccessStatusCode();
    }

    // ---------- Senden ----------

    [Fact]
    public async Task Analyse_steht_mit_echten_Namen_beim_Befund()
    {
        await Bereit();
        var a = await Analyse();
        Assert.Equal("dokuplus.dll auf CTX-W001", a.GetProperty("analyse").GetProperty("ursachen")[0].GetProperty("titel").GetString());
        Assert.Equal("Version auf CTX-W002", a.GetProperty("analyse").GetProperty("fehlt")[0].GetString());
        Assert.Contains(a.GetProperty("angaben").EnumerateArray(), x => x.GetProperty("text").GetString()!.StartsWith("CTX-W001: 12 Ereignisse", StringComparison.Ordinal));
        Assert.Equal(("Claude Opus 5.6", false, false), (a.GetProperty("modell").GetString(), a.GetProperty("veraltet").GetBoolean(), a.GetProperty("uebernommen").GetBoolean()));
        Assert.StartsWith("2026-12-26T18:00:00", a.GetProperty("datenVom").GetString());
        var gespeichert = Wert("SELECT antwort FROM ki_analyse")!;
        Assert.Contains("Modul A auf Worker 1", gespeichert);
        Assert.DoesNotContain("CTX-W001", gespeichert + Wert("SELECT angaben FROM ki_analyse"));
    }

    [Fact]
    public async Task Kein_Name_verlaesst_das_Geraet_und_die_Liste_zeigt_das_Gesendete_woertlich()
    {
        await Bereit();
        (await Frage("Hat Frau Muster auf CTX-W002 etwas geändert?")).EnsureSuccessStatusCode();
        var liste = await Liste();
        Assert.Equal(["Nachfrage", "Analyse"], liste.Select(u => u.GetProperty("funktion").GetString()));
        Assert.All(liste, u => Assert.Equal(("beantwortet", "Claude Opus 5.6"), (u.GetProperty("ergebnis").GetString(), u.GetProperty("modell").GetString())));
        Assert.Equal(2, _app.Ki.Anfragen.Count);
        foreach (var (anfrage, eintrag) in _app.Ki.Anfragen.AsEnumerable().Reverse().Zip(liste))
        {
            foreach (var geheim in new[] { "CTX", "Muster", "Treuhand", "dokuplus" }) Assert.DoesNotContain(geheim, anfrage.Kopf + anfrage.Inhalt, StringComparison.OrdinalIgnoreCase);
            var gesendet = JsonDocument.Parse(anfrage.Inhalt).RootElement;
            static string Text(JsonElement e) => e.ValueKind == JsonValueKind.String ? e.GetString()! : string.Concat(e.EnumerateArray().Select(t => t.GetProperty("text").GetString()));
            var inhalt = eintrag.GetProperty("inhalt").GetString()!;
            Assert.Contains(Text(gesendet.GetProperty("system")), inhalt);
            Assert.All(gesendet.GetProperty("messages").EnumerateArray(), m => Assert.Contains(Text(m.GetProperty("content")), inhalt));
        }
        Assert.Contains("Hat Frau [entfernt] auf Worker 2 etwas geändert?", liste[0].GetProperty("inhalt").GetString());
    }

    [Fact]
    public async Task Vorschau_nennt_Angaben_Namen_und_den_ganzen_Text()
    {
        var v = await Vorschau();
        Assert.Contains("Modul Modul A", v.GetProperty("angaben")[2].GetProperty("text").GetString());
        Assert.Equal(["dokuplus.dll", "CTX-W001", "CTX-W002"], v.GetProperty("namen").EnumerateArray().Select(n => n.GetProperty("name").GetString()));
        Assert.Contains("Feste Anweisung der App", v.GetProperty("text").GetString());
        var frei = await Vorschau("dokuplus.dll");
        Assert.Contains("Modul dokuplus.dll", frei.GetProperty("angaben")[2].GetProperty("text").GetString());
        Assert.NotEqual(v.GetProperty("pruefsumme").GetString(), frei.GetProperty("pruefsumme").GetString());
        // Eine Freigabe braucht dieselbe Freigabe beim Senden
        await Zustimmung(true);
        await NichtsGesendet(Veraltet, await Sende(frei.GetProperty("pruefsumme").GetString()!));
        Assert.Equal(HttpStatusCode.NoContent, (await Sende(frei.GetProperty("pruefsumme").GetString()!, null, "dokuplus.dll")).StatusCode);
        Assert.Contains("dokuplus.dll", Assert.Single(_app.Ki.Anfragen).Inhalt);
    }

    [Fact]
    public async Task Ohne_eigene_Zustimmung_und_nach_Widerruf()
    {
        const string meldung = "Für diesen Kunden ist keine Zustimmung zur KI-Analyse bestätigt.";
        await _c.PutAsJsonAsync($"{A}/ki-zustimmungen", new { hinweis = true, analyse = false }); // Gilt nur für KI-Hinweise
        await NichtsGesendet(meldung, await Analysiere());
        await Bereit();
        await Zustimmung(false);
        await Meldung(meldung, await Analysiere(await Nr()));
        await Meldung(meldung, await Frage("Und jetzt?"));
        Assert.Single(_app.Ki.Anfragen);
        Assert.Equal(JsonValueKind.Object, (await Analyse()).ValueKind);
    }

    [Fact]
    public async Task Ohne_Schluessel()
    {
        await Zustimmung(true);
        _app.KiAblage.Wert = null;
        await NichtsGesendet("Bitte zuerst den Schlüssel für den KI-Dienst eintragen.", await Analysiere());
    }

    [Fact]
    public async Task Abgeschlossene_Akte_ist_sichtbar_aber_nicht_aenderbar()
    {
        await Bereit();
        var nr = await Nr();
        new Akten.Aktenablage(Db).SetzeStand(_id, Akten.Aktenstand.Abgeschlossen);
        foreach (var a in new[] { await Analysiere(nr), await Frage("Und jetzt?", nr), await _c.DeleteAsync($"{A}/ki-analysen/{nr}"), await _c.PutAsJsonAsync($"{A}/ki-analysen/{nr}", new { uebernommen = true }) })
            await Meldung("Die Akte ist abgeschlossen.", a);
        Assert.Single(_app.Ki.Anfragen);
        Assert.Equal(nr, await Nr());
    }

    [Fact]
    public async Task In_der_Demo_gesperrt()
    {
        await _c.PostAsync("/api/demo/ein", null);
        var muster = (await _c.GetFromJsonAsync<JsonElement>("/api/akten")).EnumerateArray().Single(a => a.GetProperty("name").GetString() == "Muster AG").GetProperty("id").GetInt64();
        await _c.PutAsJsonAsync($"/api/akten/{muster}/ki-zustimmungen", new { hinweis = false, analyse = true });
        await Meldung("Im Demo-Modus ist die KI-Analyse gesperrt.", await _c.PostAsJsonAsync($"/api/akten/{muster}/ki-analysen", new { regelId = Regel, freigegeben = Array.Empty<string>(), pruefsumme = "x" }));
        await Meldung("Im Demo-Modus ist die KI-Analyse gesperrt.", await _c.PostAsJsonAsync($"/api/akten/{muster}/ki-analysen/1/fragen", new { text = "x", pruefsumme = "x" }));
        Assert.Empty(_app.Ki.Anfragen);
    }

    [Theory]
    [InlineData("DEF-003")]
    [InlineData("EVT-002")]
    [InlineData("gibt es nicht")]
    public async Task Nur_zu_offenen_Befunden_aus_Ereignissen(string regelId)
    {
        await Meldung("Zu diesem Befund gibt es keine KI-Analyse.", await _c.PostAsJsonAsync($"{A}/ki-analysen/vorschau", new { regelId }), HttpStatusCode.NotFound);
        Assert.False((await _c.GetFromJsonAsync<JsonElement>($"{A}/ki-analysen/{regelId}")).GetProperty("moeglich").GetBoolean());
        Assert.True((await _c.GetFromJsonAsync<JsonElement>($"{A}/ki-analysen/{Regel}")).GetProperty("moeglich").GetBoolean());
    }

    [Fact]
    public async Task Neue_Daten_nach_der_Vorschau_uebertragen_nichts()
    {
        await Zustimmung(true);
        var alt = (await Vorschau()).GetProperty("pruefsumme").GetString()!;
        await Importiere("2026-12-27T18:00:00", "CTX-W003");
        await NichtsGesendet(Veraltet, await Sende(alt));
    }

    [Fact]
    public async Task Aufgezeichnet_wird_vor_dem_Senden()
    {
        await Zustimmung(true);
        JsonElement[] waehrend = [];
        _app.Ki.BeimFragen = async () => waehrend = await Liste();
        (await Analysiere()).EnsureSuccessStatusCode();
        Assert.Equal(("Analyse", "offen"), (Assert.Single(waehrend).GetProperty("funktion").GetString(), waehrend[0].GetProperty("ergebnis").GetString()));
        Assert.Contains("Worker 1", waehrend[0].GetProperty("inhalt").GetString());
    }

    [Fact]
    public async Task Gescheitertes_bleibt_in_der_Liste_und_ersetzt_nichts()
    {
        await Bereit();
        var nr = await Nr();
        _app.Ki.KeinNetz = true;
        await Meldung("Der KI-Dienst ist nicht erreichbar.", await Analysiere(nr));
        (_app.Ki.KeinNetz, _app.Ki.Text) = (false, """{"ursachen":[],"fehlt":[]}""");
        await Meldung("Der KI-Dienst hat keine brauchbare Analyse geliefert.", await Analysiere(nr));
        Assert.Equal(nr, await Nr());
        Assert.Equal(["gescheitert", "gescheitert", "beantwortet"], (await Liste()).Select(u => u.GetProperty("ergebnis").GetString()));
        Assert.All(await Liste(), u => Assert.Contains("Worker 1", u.GetProperty("inhalt").GetString()));
    }

    [Fact]
    public async Task Zwei_Klicks_eine_Anfrage()
    {
        await Zustimmung(true);
        var weiter = new TaskCompletionSource();
        _app.Ki.BeimFragen = () => weiter.Task;
        var klicks = new[] { Analysiere(), Analysiere() };
        for (var i = 0; i < 200 && _app.Ki.Anfragen.Count == 0; i++) await Task.Delay(10);
        await Task.Delay(100);
        weiter.SetResult();
        Assert.All(await Task.WhenAll(klicks), a => Assert.Equal(HttpStatusCode.NoContent, a.StatusCode));
        Assert.Single(_app.Ki.Anfragen);
    }

    [Fact]
    public async Task Neu_analysieren_tauscht_Analyse_und_Nachfragen_aus()
    {
        await Bereit();
        (await Frage("Womit beginnen?")).EnsureSuccessStatusCode();
        var alt = await Nr();
        _app.Ki.Text = Antwort.Replace("abschalten", "prüfen");
        (await Analysiere(alt)).EnsureSuccessStatusCode();
        var neu = await Analyse();
        Assert.NotEqual(alt, neu.GetProperty("id").GetInt64());
        Assert.Contains("prüfen", neu.GetProperty("analyse").GetProperty("ursachen")[0].GetProperty("pruefen").GetString());
        Assert.Equal(0, neu.GetProperty("fragen").GetArrayLength());
        (await Analysiere(alt)).EnsureSuccessStatusCode(); // Ein zweiter Klick aus einem alten Fenster
        Assert.Equal((3, 3), (_app.Ki.Anfragen.Count, (await Liste()).Length));
    }

    // ---------- Nachfragen ----------

    [Fact]
    public async Task Nachfrage_steht_mit_echten_Namen_unter_der_Analyse()
    {
        await Bereit();
        var v = await Json(_c.PostAsJsonAsync($"{A}/ki-analysen/{await Nr()}/fragen/vorschau", new { text = " Warum ctx w002? " }));
        Assert.Equal("Warum Worker 2?", v.GetProperty("text").GetString());
        (await Frage("Warum ctx w002?")).EnsureSuccessStatusCode();
        var f = (await Analyse()).GetProperty("fragen")[0];
        Assert.Equal(("Warum CTX-W002?", "Ja, CTX-W001 zuerst."), (f.GetProperty("frage").GetString(), f.GetProperty("antwort").GetString()));
        Assert.Equal([3], f.GetProperty("angaben").EnumerateArray().Select(n => n.GetInt32())); // 99 gibt es nicht
        Assert.Equal("Warum Worker 2?", Wert("SELECT frage FROM ki_frage"));
    }

    [Fact]
    public async Task Neuer_Name_in_der_Nachfrage_bekommt_einen_eigenen_Ersatz_der_bleibt()
    {
        await Bereit();
        await Importiere("2026-12-27T18:00:00", "CTX-W003");
        _app.Ki.Text = Nachfrage;
        (await Frage("Was ist mit CTX-W003?")).EnsureSuccessStatusCode();
        Assert.Contains("Was ist mit Worker 3?", _app.Ki.Anfragen[^1].Inhalt);
        Assert.Equal("Was ist mit CTX-W003?", (await Analyse()).GetProperty("fragen")[0].GetProperty("frage").GetString());
        // Der neue Name verschwindet mit seinem Import, obwohl die Analyse auf dem ersten beruht
        await EntferneImport(1);
        Assert.Equal("0", Wert("SELECT COUNT(*) FROM ki_analyse"));
    }

    [Theory]
    [InlineData(1001, "Eine Nachfrage darf höchstens 1000 Zeichen haben.")]
    [InlineData(0, "Bitte eine Frage eingeben.")]
    public async Task Nachfrage_mit_falscher_Laenge(int laenge, string meldung)
    {
        await Bereit();
        var nr = await Nr();
        await Meldung(meldung, await _c.PostAsJsonAsync($"{A}/ki-analysen/{nr}/fragen", new { text = new string('a', laenge), pruefsumme = "x" }));
        Assert.Single(_app.Ki.Anfragen);
    }

    [Fact]
    public async Task Nach_zehn_Nachfragen_ist_Schluss()
    {
        await Bereit();
        var nr = await Nr();
        for (var i = 1; i <= 10; i++) (await Frage($"Frage {i}?", nr)).EnsureSuccessStatusCode();
        await Meldung("Mehr als 10 Nachfragen sind zu einer Analyse nicht möglich.", await _c.PostAsJsonAsync($"{A}/ki-analysen/{nr}/fragen", new { text = "Noch eine?", pruefsumme = "x" }));
        Assert.Equal(11, _app.Ki.Anfragen.Count);
        Assert.Contains("Frage 9?", _app.Ki.Anfragen[^1].Inhalt); // Der Verlauf geht mit
    }

    [Fact]
    public async Task Nachfrage_mit_falscher_Pruefsumme_und_zu_fremder_Analyse()
    {
        await Bereit();
        var nr = await Nr();
        await Meldung(Veraltet, await _c.PostAsJsonAsync($"{A}/ki-analysen/{nr}/fragen", new { text = "Und?", pruefsumme = "x" }));
        var andere = (await Json(_c.PostAsJsonAsync("/api/akten", new { name = "Test AG" }))).GetProperty("id").GetInt64();
        foreach (var a in new[] { await _c.PostAsJsonAsync($"/api/akten/{andere}/ki-analysen/{nr}/fragen/vorschau", new { text = "Und?" }), await _c.DeleteAsync($"/api/akten/{andere}/ki-analysen/{nr}"), await _c.PutAsJsonAsync($"/api/akten/{andere}/ki-analysen/{nr}", new { uebernommen = true }) })
            Assert.Equal(HttpStatusCode.NotFound, a.StatusCode);
        Assert.Single(_app.Ki.Anfragen);
    }

    // ---------- Was danach geschieht ----------

    [Fact]
    public async Task Neuer_Import_macht_die_Analyse_alt_und_loescht_sie_nicht()
    {
        await Bereit();
        await Importiere("2026-12-27T18:00:00", "CTX-W001", "CTX-W002");
        Assert.True((await Analyse()).GetProperty("veraltet").GetBoolean());
        (await Analysiere(await Nr())).EnsureSuccessStatusCode();
        Assert.False((await Analyse()).GetProperty("veraltet").GetBoolean());
    }

    [Fact]
    public async Task Uebernehmen_und_verwerfen()
    {
        await Bereit();
        var nr = await Nr();
        var befunde = await _c.GetStringAsync($"{A}/befunde");
        (await _c.PutAsJsonAsync($"{A}/ki-analysen/{nr}", new { uebernommen = true })).EnsureSuccessStatusCode();
        Assert.True((await Analyse()).GetProperty("uebernommen").GetBoolean());
        Assert.Equal(befunde, await _c.GetStringAsync($"{A}/befunde"));
        (await _c.DeleteAsync($"{A}/ki-analysen/{nr}")).EnsureSuccessStatusCode();
        Assert.Equal(JsonValueKind.Null, (await Analyse()).ValueKind);
        Assert.Contains("Worker 1", Assert.Single(await Liste()).GetProperty("inhalt").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await _c.DeleteAsync($"{A}/ki-analysen/{nr}")).StatusCode);
    }

    [Fact]
    public async Task Import_entfernen_loescht_Analyse_und_Inhalt_der_Uebertragungen()
    {
        await Bereit();
        (await Frage("Womit beginnen?")).EnsureSuccessStatusCode();
        await EntferneImport();
        Assert.Equal(("0", "0"), (Wert("SELECT COUNT(*) FROM ki_analyse"), Wert("SELECT COUNT(*) FROM ki_frage")));
        var liste = await Liste();
        Assert.Equal(["Nachfrage", "Analyse"], liste.Select(u => u.GetProperty("funktion").GetString()));
        Assert.All(liste, u => Assert.Equal(JsonValueKind.Null, u.GetProperty("inhalt").ValueKind));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_waehrend_der_Anfrage_entfernt(bool hinweis)
    {
        await _c.PutAsJsonAsync($"{A}/ki-zustimmungen", new { hinweis = true, analyse = true });
        if (hinweis) _app.Ki.Text = new NachgestellteKi().Text;
        _app.Ki.BeimFragen = () => EntferneImport();
        await Meldung("Der Import wurde inzwischen entfernt. Die Antwort der KI ist verworfen.",
            hinweis ? await _c.PostAsJsonAsync($"{A}/ki-hinweise", new { quelle = "Application Hang", id = 1002 }) : await Analysiere());
        Assert.Equal(("0", "0"), (Wert("SELECT COUNT(*) FROM ki_analyse"), Wert("SELECT COUNT(*) FROM ki_hinweis")));
        var u = Assert.Single(await Liste());
        Assert.Equal((JsonValueKind.Null, "beantwortet"), (u.GetProperty("inhalt").ValueKind, u.GetProperty("ergebnis").GetString()));
    }

    [Fact]
    public async Task Akte_waehrend_der_Anfrage_abgeschlossen()
    {
        await Zustimmung(true);
        _app.Ki.BeimFragen = () => { Db.Schreiben(v => Akten.SqliteErweiterungen.Fuehre(v, "UPDATE akte SET stand='Abgeschlossen'")); return Task.CompletedTask; };
        await Meldung("Die Akte wurde inzwischen abgeschlossen. Die Antwort der KI ist verworfen.", await Analysiere());
        Assert.Equal("0", Wert("SELECT COUNT(*) FROM ki_analyse"));
        Assert.Equal("beantwortet", Assert.Single(await Liste()).GetProperty("ergebnis").GetString());
    }

    /// <summary>Ein grosser Import kann länger dauern, als SQLite wartet. Die Antwort ist bezahlt.</summary>
    [Fact]
    public async Task Gesperrte_Datenbank_kostet_die_Antwort_nicht()
    {
        await Zustimmung(true);
        Task sperre = Task.CompletedTask;
        _app.Ki.BeimFragen = async () =>
        {
            var gesperrt = new TaskCompletionSource();
            sperre = Task.Run(() => Db.Schreiben(v => { Akten.SqliteErweiterungen.Fuehre(v, "UPDATE akte SET stand=stand"); gesperrt.SetResult(); Thread.Sleep(6500); return 0; }));
            await gesperrt.Task;
        };
        Assert.Equal(HttpStatusCode.NoContent, (await Analysiere()).StatusCode);
        await sperre;
        Assert.Equal("beantwortet", Assert.Single(await Liste()).GetProperty("ergebnis").GetString());
        await Nr();
    }

    [Fact]
    public async Task Eine_laufende_Anfrage_ist_sichtbar()
    {
        await Zustimmung(true);
        async Task<bool> Laeuft() => (await _c.GetFromJsonAsync<JsonElement>($"{A}/ki-analysen/{Regel}")).GetProperty("laeuft").GetBoolean();
        List<bool> waehrend = [];
        _app.Ki.BeimFragen = async () => waehrend.Add(await Laeuft());
        (await Analysiere()).EnsureSuccessStatusCode();
        (await Frage("Warum?")).EnsureSuccessStatusCode();
        _app.Ki.KeinNetz = true;
        await Frage("Und jetzt?");
        Assert.Equal([true, true, true], waehrend);
        Assert.False(await Laeuft());
    }

    [Fact]
    public async Task Die_Zustimmung_traegt_ein_Datum()
    {
        async Task<string?> Am(string feld) => (await _c.GetFromJsonAsync<JsonElement>(A)).GetProperty(feld).GetString();
        await Zustimmung(true);
        Assert.StartsWith(DateTime.UtcNow.ToString("yyyy-MM-dd"), await Am("kiAnalyseErlaubtAm"));
        Assert.Null(await Am("kiErlaubtAm"));
        await _c.PutAsJsonAsync($"{A}/ki-zustimmungen", new { hinweis = true, analyse = true });
        await _c.PutAsJsonAsync($"{A}/ki-zustimmungen", new { hinweis = true, analyse = false });
        Assert.Null(await Am("kiAnalyseErlaubtAm"));
        Assert.NotNull(await Am("kiErlaubtAm"));
    }

    [Fact]
    public async Task Programme_und_Domaene_der_Akte_gehen_in_einer_Nachfrage_nicht_mit()
    {
        var mehr = new ZipBauer().Beginn("2026-12-27T18:00:00").Modus("Verwaltungsserver").Bereich("MGMT-01", "ad", new { Domaene = "hzbau.net" })
            .Bauen();
        (await _c.PostAsync($"/api/akten/{_id}/import?ersetzen=true", new ByteArrayContent(mehr))).EnsureSuccessStatusCode();
        await Bereit();
        (await Frage("Liegt es an dokuplus.dll oder an HZBAU?")).EnsureSuccessStatusCode();
        Assert.Contains("Liegt es an Modul A oder an [entfernt]?", (await Liste())[0].GetProperty("inhalt").GetString());
    }

    [Fact]
    public async Task Kunde_waehrend_der_Anfrage_geloescht()
    {
        await Zustimmung(true);
        _app.Ki.BeimFragen = async () => (await _c.DeleteAsync(A)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await Analysiere()).StatusCode);
        Assert.Equal(("0", "0", "0"), (Wert("SELECT COUNT(*) FROM ki_analyse"), Wert("SELECT COUNT(*) FROM ki_uebertragung"), Wert("SELECT COUNT(*) FROM ki_uebertragung_import")));
    }

    [Fact]
    public async Task Hinweis_steht_in_der_Liste()
    {
        _app.Ki.Text = new NachgestellteKi().Text;
        await _c.PutAsJsonAsync($"{A}/ki-zustimmungen", new { hinweis = true, analyse = false });
        (await _c.PostAsJsonAsync($"{A}/ki-hinweise", new { quelle = "Application Hang", id = 1002 })).EnsureSuccessStatusCode();
        var u = Assert.Single(await Liste());
        Assert.Equal(("Hinweis", "beantwortet"), (u.GetProperty("funktion").GetString(), u.GetProperty("ergebnis").GetString()));
        Assert.EndsWith("Quelle: Application Hang\nID: 1002", u.GetProperty("inhalt").GetString());
    }
}
