using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class EreignisApiTests : IAsyncLifetime
{
    private readonly AppFactory _app = new();
    private HttpClient _c = null!;

    public Task InitializeAsync() { _c = _app.Client(); return Task.CompletedTask; }
    public async Task DisposeAsync() => await _app.DisposeAsync();

    private static object Daten(int abstuerze) => new
    {
        TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00",
        Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-03T08:00:00", TageGelesen = 14 } },
        Quellen = new[] { new { Quelle = "Application Error", Protokoll = "Application", Ids = new[] { 1000 }, Gelesen = true, Grund = "" } },
        Gruppen = new[] { new { Quelle = "Application Error", Id = 1000, Stufe = "Fehler", Programm = "OUTLOOK.EXE", Modul = "beispiel-addin.dll", Code = "0xC0000005", Textklasse = "", Anzahl = abstuerze } },
        Weitere = new[] { new { Quelle = "Beispiel-Fachanwendung", Id = 300, Protokoll = "Application", Stufe = "Fehler", Anzahl = 4, Zeitpunkte = Enumerable.Range(0, 7).Select(i => new DateTime(2026, 12, 25, 18, 0, 0).AddMinutes(-60 * i)) } },
    };

    private async Task<long> Akte(string modus = "Worker")
    {
        var akte = await (await _c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>();
        var id = akte.GetProperty("id").GetInt64();
        var zip = new ZipBauer().Modus(modus).Bereich("CTX-W001", "ereignis", Daten(5)).Bereich("CTX-W002", "ereignis", Daten(6)).Bauen();
        (await _c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
        return id;
    }

    private Task<JsonElement> Hole(string pfad) => _c.GetFromJsonAsync<JsonElement>("/api/" + pfad);
    private Task<HttpResponseMessage> Schwellen(object eingabe) => _c.PutAsJsonAsync("/api/einstellungen/schwellen", eingabe);

    [Fact]
    public async Task Seite_zeigt_Auffaelliges_und_Ereignisse_ohne_Regel()
    {
        var e = await Hole($"akten/{await Akte()}/ereignisse");
        Assert.Equal(["CTX-W001", "CTX-W002"], e.GetProperty("zeitraeume").EnumerateArray().Select(z => z.GetProperty("system").GetString()));
        Assert.Equal((3, 10), (e.GetProperty("schwellen").GetProperty("mindestensWorker").GetInt32(), e.GetProperty("schwellen").GetProperty("mindestensAnzahl").GetInt32()));
        var a = Assert.Single(e.GetProperty("auffaellig").EnumerateArray());
        Assert.Equal(("EVT-001", "Outlook stürzt ab", "Hoch", "OUTLOOK.EXE", "beispiel-addin.dll", 11, 2), (a.GetProperty("regelId").GetString(), a.GetProperty("titel").GetString(),
            a.GetProperty("schwere").GetString(), a.GetProperty("programm").GetString(), a.GetProperty("modul").GetString(), a.GetProperty("anzahl").GetInt32(), a.GetProperty("worker").GetInt32()));
        var o = Assert.Single(e.GetProperty("ohneRegel").EnumerateArray());
        Assert.Equal(("Beispiel-Fachanwendung", 300, "Fehler", 8, 2), (o.GetProperty("quelle").GetString(), o.GetProperty("id").GetInt32(), o.GetProperty("stufe").GetString(),
            o.GetProperty("anzahl").GetInt32(), o.GetProperty("worker").GetInt32()));
        Assert.Equal(("Abstand", 60), (Assert.Single(o.GetProperty("muster").EnumerateArray()).GetProperty("art").GetString(), o.GetProperty("muster")[0].GetProperty("minuten").GetInt32()));
        Assert.Empty(a.GetProperty("muster").EnumerateArray());
    }

    /// <summary>Ein Lauf um 20 Uhr, dessen Protokolle am Morgen neu begannen.</summary>
    private static byte[] Abend(int tag, int anzahl)
    {
        var t = new DateTime(2026, 12, tag);
        var daten = new
        {
            TageGewaehlt = 14, Von = t.AddDays(-14), Bis = t.AddHours(20), LetzterStart = t.AddHours(1),
            Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = t.AddHours(1), TageGelesen = 0.8 } },
            Quellen = new[] { new { Quelle = "Application Error", Protokoll = "Application", Ids = new[] { 1000 }, Gelesen = true, Grund = "" } },
            Gruppen = new[] { new { Quelle = "Application Error", Id = 1000, Protokoll = "Application", Stufe = "Fehler", Programm = "OUTLOOK.EXE", Modul = "", Code = "", Textklasse = "", Anzahl = anzahl, Erste = t.AddHours(10), Letzte = t.AddHours(10),
                JeStunde = new Dictionary<string, int> { [$"{t:yyyy-MM-dd}T10"] = anzahl } } },
            Weitere = Array.Empty<object>(),
        };
        return new ZipBauer().Beginn($"{t.AddHours(20):s}").Bereich("CTX-W001", "ereignis", daten).Bauen();
    }

    [Fact]
    public async Task Verlauf_zaehlt_je_Tag_und_der_Zeitraum_bewertet_neu()
    {
        var id = (await (await _c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        async Task Importiere(byte[] zip) => (await _c.PostAsync($"/api/akten/{id}/import?ersetzen=true", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
        await Importiere(Abend(1, 15));
        Assert.Equal(JsonValueKind.Null, (await Hole($"akten/{id}/ereignisse")).GetProperty("verlauf").ValueKind);
        await Importiere(Abend(13, 12));

        async Task<(int Anzahl, int JeTag, int Zeitraum)> Lies()
        {
            var e = await Hole($"akten/{id}/ereignisse");
            var v = e.GetProperty("verlauf");
            return (Assert.Single(e.GetProperty("auffaellig").EnumerateArray()).GetProperty("anzahl").GetInt32(),
                Assert.Single(v.GetProperty("zeilen").EnumerateArray()).GetProperty("jeTag").EnumerateObject().Sum(t => t.Value.GetInt32()), v.GetProperty("zeitraum").GetInt32());
        }
        Assert.Equal((27, 27, 14), await Lies());
        Assert.Equal("aus 2 Abenden, 01.12. bis 13.12.2026", (await Hole($"akten/{id}/uebersicht")).GetProperty("stabilitaet").GetProperty("verlauf").GetProperty("text").GetString());

        (await _c.PutAsJsonAsync($"/api/akten/{id}/zeitraum", new { tage = 7 })).EnsureSuccessStatusCode();
        var kurz = await Hole($"akten/{id}/ereignisse");
        Assert.Equal(12, Assert.Single(kurz.GetProperty("auffaellig").EnumerateArray()).GetProperty("anzahl").GetInt32());
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, (await _c.PutAsJsonAsync($"/api/akten/{id}/zeitraum", new { tage = 8 })).StatusCode);
    }

    [Fact]
    public async Task Leere_Liste_sagt_warum()
    {
        var id = (await (await _c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        var gesperrt = new { TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00", Protokolle = Array.Empty<object>(), Gruppen = Array.Empty<object>(), Weitere = Array.Empty<object>(),
            Quellen = new[] { new { Quelle = "Application Error", Protokoll = "Application", Ids = new[] { 1000 }, Gelesen = false, Grund = "Zugriff verweigert" } } };
        (await _c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(new ZipBauer().Bereich("CTX-W001", "ereignis", gesperrt).Bauen()))).EnsureSuccessStatusCode();
        Assert.Equal("Die Ereignisse liessen sich nicht prüfen. Zur Stabilität gibt es keine Aussage.", (await Hole($"akten/{id}/ereignisse")).GetProperty("stabilitaet").GetProperty("ruhig").GetString());
    }

    [Fact]
    public async Task Geaenderter_Titel_und_Akzeptiert_erscheinen_auch_hier()
    {
        var id = await Akte();
        (await _c.PutAsJsonAsync($"/api/akten/{id}/befunde/EVT-001", new { titel = "Eigener Titel" })).EnsureSuccessStatusCode();
        (await _c.PutAsJsonAsync($"/api/akten/{id}/befunde/EVT-001/akzeptiert", new { weil = "Bekannt." })).EnsureSuccessStatusCode();
        var a = Assert.Single((await Hole($"akten/{id}/ereignisse")).GetProperty("auffaellig").EnumerateArray());
        Assert.Equal(("Eigener Titel", true), (a.GetProperty("titel").GetString(), a.GetProperty("akzeptiert").GetBoolean()));
    }

    [Fact]
    public async Task Neue_Schwellen_wirken_erst_mit_neuer_Bewertung()
    {
        var id = await Akte();
        var vorher = (await Hole($"akten/{id}/ereignisse")).GetRawText();
        Assert.Equal(HttpStatusCode.NoContent, (await Schwellen(new { mindestensWorker = 4, mindestensAnzahl = 20, mindestensTage = 5 })).StatusCode);
        var s = await Hole("einstellungen/schwellen");
        Assert.Equal((4, 20, 180), (s.GetProperty("mindestensWorker").GetInt32(), s.GetProperty("mindestensAnzahl").GetInt32(), s.GetProperty("warnfristTage").GetInt32()));
        Assert.Equal(5, s.GetProperty("mindestensTage").GetInt32());
        Assert.Equal(vorher, (await Hole($"akten/{id}/ereignisse")).GetRawText());

        (await _c.PostAsync($"/api/akten/{id}/bewerten", null)).EnsureSuccessStatusCode();
        var neu = await Hole($"akten/{id}/ereignisse");
        Assert.Equal(4, neu.GetProperty("schwellen").GetProperty("mindestensWorker").GetInt32());
        Assert.Equal(0, neu.GetProperty("auffaellig").GetArrayLength());
        var befunde = await Hole($"akten/{id}/befunde");
        Assert.Equal(20, befunde.GetProperty("schwellen").GetProperty("mindestensAnzahl").GetInt32());
    }

    [Fact]
    public async Task Warnfrist_wirkt_auf_den_Hinweis_und_laesst_die_Schwellen_stehen()
    {
        await Schwellen(new { mindestensWorker = 4, mindestensAnzahl = 20, mindestensTage = 5 });
        Assert.Equal(HttpStatusCode.NoContent, (await _c.PutAsJsonAsync("/api/einstellungen/warnfrist", new { tage = 3650 })).StatusCode);
        var regeln = await Hole("regeln");
        Assert.Equal((3650, 0), (regeln.GetProperty("warnfristTage").GetInt32(), regeln.GetProperty("veraltet").GetArrayLength()));
        var s = await Hole("einstellungen/schwellen");
        Assert.Equal((4, 20, 3650), (s.GetProperty("mindestensWorker").GetInt32(), s.GetProperty("mindestensAnzahl").GetInt32(), s.GetProperty("warnfristTage").GetInt32()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3651)]
    [InlineData(null)]
    public async Task Unsinnige_Warnfrist_wird_abgelehnt(int? tage)
    {
        var a = await _c.PutAsJsonAsync("/api/einstellungen/warnfrist", new { tage });
        Assert.Equal((HttpStatusCode.BadRequest, "Die Warnfrist muss zwischen 1 und 3650 Tagen liegen."), (a.StatusCode, (await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString()));
        Assert.Equal(180, (await Hole("regeln")).GetProperty("warnfristTage").GetInt32());
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(3, 0)]
    [InlineData(-1, 10)]
    public async Task Unsinnige_Schwellen_ergeben_400(int worker, int anzahl)
    {
        var a = await Schwellen(new { mindestensWorker = worker, mindestensAnzahl = anzahl, mindestensTage = 7 });
        Assert.Equal(HttpStatusCode.BadRequest, a.StatusCode);
        Assert.Equal("Jeder Schwellenwert muss mindestens 1 sein.", (await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public async Task Unsinnige_Mindestdauer_wird_abgelehnt(int tage)
    {
        var a = await Schwellen(new { mindestensWorker = 3, mindestensAnzahl = 10, mindestensTage = tage });
        Assert.Equal((HttpStatusCode.BadRequest, "Die Mindestdauer muss zwischen 1 und 30 Tagen liegen."), (a.StatusCode, (await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString()));
        Assert.Equal(7, (await Hole("einstellungen/schwellen")).GetProperty("mindestensTage").GetInt32());
    }

    [Fact]
    public async Task Befunde_nennen_Ursache_je_Code_und_verbinden_sich()
    {
        var id = (await (await _c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        const string kernel = "Microsoft-Windows-Kernel-Power", stopp = "Microsoft-Windows-WER-SystemErrorReporting", dienste = "Service Control Manager", defender = "Microsoft-Windows-Windows Defender";
        object Gruppe(string quelle, int nr, string um, string code = "", string grund = "", string fund = "", string programm = "", int anzahl = 1) => new { Quelle = quelle, Id = nr, Stufe = "Fehler", Programm = programm, Modul = "", Code = code,
            Textklasse = "", Anzahl = anzahl, Grund = grund, Name = fund, Einstufung = fund.Length > 0 ? "hoch" : "", Erste = um, Letzte = um, Zeitpunkte = new[] { um } };
        var daten = new
        {
            TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00", Weitere = Array.Empty<object>(),
            Protokolle = new[] { new { Name = "System", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-03T08:00:00", TageGelesen = 14 } },
            Quellen = new[] { (kernel, new[] { 41 }), ("EventLog", [6008]), (stopp, [1001]), (dienste, [7000, 7001, 7022]), (defender, [1008, 1116, 1119]) }.Select(q => new { Quelle = q.Item1, Protokoll = "System", Ids = q.Item2, Gelesen = true, Grund = "" }),
            Gruppen = new[]
            {
                Gruppe(kernel, 41, "2026-12-20T09:40:00", "0x0000009F", "Bluescreen", anzahl: 10), Gruppe(stopp, 1001, "2026-12-20T09:41:00", "0x0000009F"), Gruppe(dienste, 7000, "2026-12-20T10:00:00", "1069", programm: "Beispieldienst", anzahl: 10),
                Gruppe(defender, 1116, "2026-12-20T11:00:00", fund: "Trojan:Win32/Beispiel.A"), Gruppe(defender, 1119, "2026-12-20T11:01:00", "0x80508022", "Entfernen", "Trojan:Win32/Beispiel.A"),
            },
        };
        (await _c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(new ZipBauer().Bereich("CTX-W001", "ereignis", daten).Bauen()))).EnsureSuccessStatusCode();
        var befunde = (await Hole($"akten/{id}/befunde")).GetProperty("befunde").EnumerateArray().ToDictionary(b => b.GetProperty("regel").GetProperty("id").GetString()!);

        var dienst = befunde["EVT-023"];
        Assert.Equal("dienst", dienst.GetProperty("codeart").GetString());
        var ursache = dienst.GetProperty("vorkommen")[0].GetProperty("ursache");
        Assert.Equal("Anmeldung des Dienstkontos fehlgeschlagen", ursache.GetProperty("titel").GetString());
        Assert.True(ursache.GetProperty("schritte").GetArrayLength() > 0);

        var vorfall = befunde["EVT-020"].GetProperty("zusammenhang").GetProperty("vorfaelle")[0];
        Assert.Equal(("Bluescreen", "DRIVER_POWER_STATE_FAILURE", "Windows hat mit einem Bluescreen angehalten"), (vorfall.GetProperty("grund").GetString(), vorfall.GetProperty("stoppcode").GetProperty("name").GetString(), vorfall.GetProperty("ursache").GetProperty("titel").GetString()));
        Assert.Equal("Abweichend", befunde["EVT-020"].GetProperty("zusammenhang").GetProperty("verweise").GetProperty("EVT-021").GetProperty("status").GetString());

        var fund = befunde["EVT-040"].GetProperty("zusammenhang").GetProperty("funde")[0];
        Assert.Equal(("Trojan:Win32/Beispiel.A", "ERR_MP_REBOOT_REQUIRED"), (fund.GetProperty("name").GetString(), fund.GetProperty("ursache").GetProperty("name").GetString()));
    }

    /// <summary>Worker und Server stehen auf der Seite getrennt. Die Zahlen der Worker bleiben, wie sie ohne Server wären.</summary>
    [Fact]
    public async Task Server_stehen_in_einem_eigenen_Abschnitt()
    {
        var id = await Akte();
        var zip = new ZipBauer().Format(2).Modus("Verwaltungsserver").Beginn("2026-12-26T09:30:00").Rolle("Server").Bereich("SRV-APP01", "ereignis", Daten(12)).Bereich("SRV-ALT01", "defender", new { }).Bauen();
        (await _c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
        var e = await Hole($"akten/{id}/ereignisse");
        Assert.Equal(["CTX-W001", "CTX-W002"], e.GetProperty("zeitraeume").EnumerateArray().Select(z => z.GetProperty("system").GetString()));
        Assert.Equal("EVT-001", Assert.Single(e.GetProperty("auffaellig").EnumerateArray()).GetProperty("regelId").GetString());
        Assert.Equal("EVT-001", Assert.Single(e.GetProperty("stabilitaet").GetProperty("oben").EnumerateArray()).GetProperty("regelId").GetString());
        Assert.Equal(8, Assert.Single(e.GetProperty("ohneRegel").EnumerateArray()).GetProperty("anzahl").GetInt32());

        var s = e.GetProperty("server");
        Assert.Equal("SRV-APP01", Assert.Single(s.GetProperty("zeitraeume").EnumerateArray()).GetProperty("system").GetString());
        Assert.Equal("SRV-ALT01", Assert.Single(s.GetProperty("ohneEreignisse").EnumerateArray()).GetString());
        var a = Assert.Single(s.GetProperty("auffaellig").EnumerateArray());
        Assert.Equal(("EVT-101", 12, 1), (a.GetProperty("regelId").GetString(), a.GetProperty("anzahl").GetInt32(), a.GetProperty("worker").GetInt32()));
        Assert.Equal(4, Assert.Single(s.GetProperty("ohneRegel").EnumerateArray()).GetProperty("anzahl").GetInt32());

        var b = (await Hole($"akten/{id}/befunde")).GetProperty("befunde").EnumerateArray().Single(x => x.GetProperty("regel").GetProperty("id").GetString() == "EVT-101");
        Assert.True(b.GetProperty("fuerServer").GetBoolean());
        Assert.Contains("SRV-APP01", b.GetProperty("lesestand").GetProperty("systeme").EnumerateArray().Select(x => x.GetProperty("system").GetString()));
    }

    [Fact]
    public async Task Befund_einer_Ereignisregel_nennt_die_Haeufungen()
    {
        var b = (await Hole($"akten/{await Akte()}/befunde")).GetProperty("befunde").EnumerateArray().Single(x => x.GetProperty("regel").GetProperty("id").GetString() == "EVT-001");
        Assert.Equal("OUTLOOK.EXE", Assert.Single(b.GetProperty("auffaellig").EnumerateArray()).GetProperty("programm").GetString());
        var v = b.GetProperty("vorkommen").EnumerateArray().First();
        Assert.Equal(("absturz", "STATUS_ACCESS_VIOLATION"), (b.GetProperty("codeart").GetString(), v.GetProperty("ursache").GetProperty("name").GetString()));
        var stand = b.GetProperty("lesestand");
        Assert.Equal(("Application", 2), (Assert.Single(stand.GetProperty("protokolle").EnumerateArray()).GetString(), stand.GetProperty("systeme").GetArrayLength()));
        Assert.Equal("OUTLOOK.EXE", b.GetProperty("eingrenzung").GetProperty("programm").GetString());
    }

    [Fact]
    public async Task Ohne_Worker_bleibt_alles_leer()
    {
        var e = await Hole($"akten/{await Akte("Verwaltungsserver")}/ereignisse");
        Assert.Equal(JsonValueKind.Null, e.GetProperty("schwellen").ValueKind);
        Assert.All(["zeitraeume", "auffaellig", "ohneRegel"], f => Assert.Equal(0, e.GetProperty(f).GetArrayLength()));
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync("/api/akten/99/ereignisse")).StatusCode);
    }
}
