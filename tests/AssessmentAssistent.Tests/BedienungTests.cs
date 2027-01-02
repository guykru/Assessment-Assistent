using System.Text.Json.Nodes;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Anleitungen;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

/// <summary>Entscheide der zehnten Prüfung: Bewerten ohne Worker, eine Zählung, Annahme, nächster Schritt.</summary>
public sealed class BedienungTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly Aktenablage _akten;
    private readonly Importe _importe;
    private readonly Bewertungen _bewertungen;
    private readonly Bearbeitungen _b;
    private readonly long _id;

    public BedienungTests()
    {
        (_akten, _importe, _bewertungen, _b) = (new(_test.Db), new(_test.Db), new(_test.Db), new(_test.Db));
        _id = _akten.Anlegen("Muster AG").Id;
    }

    public void Dispose() => _test.Dispose();

    private static Regel Regel(string id, string bereich, string pfad, Vergleich vergleich = Vergleich.Gleich, string soll = "1", params string[] ziele) => new(id, "Titel " + id, bereich, ziele.Length == 0 ? ["citrix-worker"] : ziele,
        new([$"{bereich}/{pfad}"], vergleich, [soll]), [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false);

    private static ZipInhalt Zip(ZipBauer b) => SammlerZip.Lesen(new MemoryStream(b.Bauen()));
    private Importergebnis Importiere(ZipBauer b, params Regel[] regeln) => _importe.Importieren(_id, Zip(b), true, new("1.0", regeln, []));
    private Befund Befund(string id = "DEF-001") => _b.Befunde(_id).Single(b => b.Ergebnis.Regel.Id == id);

    // Bewerten ohne Worker

    [Theory]
    [InlineData("Verwaltungsserver", "Server", "defender", Aktenstand.InBewertung)]
    [InlineData("Verwaltungsserver", null, "ad", Aktenstand.InBewertung)]
    [InlineData("EntraId", null, "entra", Aktenstand.InBewertung)]
    [InlineData("Verwaltungsserver", null, "defender", Aktenstand.ImportOffen)] // Der eigene Server allein sagt nichts
    public void Auch_ohne_Worker_wird_bewertet(string modus, string? rolle, string bereich, Aktenstand erwartet)
    {
        var zip = new ZipBauer().Modus(modus).Format(rolle is null ? 1 : 2).Rolle(rolle).Bereich("SRV-01", bereich, new { Wert = 0 });
        Importiere(zip, Regel("DEF-001", bereich, "Wert", ziele: ["server", "verwaltungsserver", "entra-id"]));
        Assert.Equal(erwartet, _akten.Hole(_id).Stand);
        Assert.Equal(erwartet == Aktenstand.InBewertung, _bewertungen.Aktuelle(_id) is not null);
    }

    [Fact]
    public void Nicht_gelesene_Server_allein_lassen_den_Import_offen()
    {
        Importiere(new ZipBauer().Format(2).Modus("Verwaltungsserver").Rolle("Server").Bereich("FILES01", "defender", null, "nicht gelesen", "Antwortet nicht"), Regel("DEF-001", "defender", "R1"));
        Assert.Equal(Aktenstand.ImportOffen, _akten.Hole(_id).Stand);
    }

    [Fact]
    public void Akte_von_frueher_ohne_Worker_laesst_sich_nachtraeglich_bewerten()
    {
        var satz = new Regelsatz("1.0", [Regel("DEF-001", "defender", "R1", ziele: ["server"])], []);
        _importe.Importieren(_id, Zip(new ZipBauer().Format(2).Modus("Verwaltungsserver").Rolle("Server").Bereich("FILES01", "defender", new { R1 = 0 })), false);
        _akten.SetzeStand(_id, Aktenstand.ImportOffen);
        var u = new Uebersicht(_test.Db);
        Assert.Equal((Schritt.Bewerten, true), (u.Karte(_id).Naechster, u.Kopf(_id).Bewertbar));
        _bewertungen.Bewerten(_id, satz);
        Assert.Equal(Aktenstand.InBewertung, _akten.Hole(_id).Stand);
    }

    [Fact]
    public void Ein_Modus_gilt_nach_seinem_eigenen_Import_nicht_als_fehlend() =>
        Assert.Equal(["Worker", "EntraId"], Importiere(new ZipBauer().Format(2).Modus("Verwaltungsserver").Rolle("Server").Bereich("FILES01", "defender", new { R1 = 1 })).FehlendeModi);

    // Eine Zählung

    [Fact]
    public void Nicht_gelesen_zaehlt_getrennt_von_nicht_pruefbar()
    {
        Importiere(new ZipBauer().Bereich("CTX-W001", "defender", new { R1 = 0 }).Bereich("CTX-W001", "fslogix", null, "nicht gelesen", "Zugriff verweigert"),
            Regel("DEF-001", "defender", "R1"), Regel("DEF-002", "defender", "R2"), Regel("FSL-001", "fslogix", "F1"), Regel("ENT-001", "entra", "E1", ziele: ["entra-id"]));
        Assert.Equal(new Zahlen(1, 0, 0, 1, 0, 0, 2), new Uebersicht(_test.Db).Karte(_id).Zahlen);
        Assert.Equal(["ENT-001", "FSL-001"], _b.Befunde(_id).Where(b => b.NichtGelesen).Select(b => b.Ergebnis.Regel.Id));
    }

    [Fact]
    public void Fehlt_FSLogix_auf_dem_Worker_ist_es_nicht_ungelesen()
    {
        Importiere(new ZipBauer().Bereich("CTX-W001", "fslogix", null, "nicht gelesen", "FSLogix nicht installiert"), Regel("FSL-001", "fslogix", "F1"));
        Assert.False(Befund("FSL-001").NichtGelesen);
    }

    [Fact]
    public void Bericht_nennt_offene_und_akzeptierte_getrennt() =>
        Assert.Equal("3 offene Abweichungen, davon 1 hoch, 2 bewusst akzeptiert, 4 nicht prüfbar, 5 nicht gelesen", Berichtstexte.Kurz(new(1, 1, 1, 4, 9, 2, 5)));

    // Annahme

    private void Lies(string system, object daten, string tag, params Regel[] regeln) => Importiere(new ZipBauer().Beginn($"2026-12-{tag}T09:00:00").Bereich(system, "defender", daten), regeln);

    [Fact]
    public void Annahme_gilt_weiter_wenn_ein_System_behoben_ist()
    {
        var r = Regel("DEF-001", "defender", "R1");
        Lies("CTX-W001", new { R1 = 0 }, "01", r);
        Lies("CTX-W002", new { R1 = 2 }, "02", r);
        _b.Akzeptieren(_id, "DEF-001", "Grund");
        Lies("CTX-W002", new { R1 = 1 }, "03", r);
        Assert.True(Befund().Akzeptiert);
    }

    [Fact]
    public void Annahme_endet_wenn_mehr_Systeme_abweichen()
    {
        var r = Regel("DEF-001", "defender", "R1");
        Lies("CTX-W001", new { R1 = 0 }, "01", r);
        _b.Akzeptieren(_id, "DEF-001", "Grund");
        Lies("CTX-W002", new { R1 = 0 }, "02", r);
        Assert.Equal((false, "Seit der Annahme sind mehr Systeme betroffen"), (Befund().Akzeptiert, Befund().Hinweis));
    }

    [Theory]
    [InlineData(40, true)]
    [InlineData(60, false)]
    public void Annahme_gilt_weiter_wenn_ein_Zahlenwert_besser_wird(int danach, bool gilt)
    {
        var r = Regel("DEF-001", "defender", "R1", Vergleich.Hoechstens, "30");
        Lies("CTX-W001", new { R1 = 50 }, "01", r);
        _b.Akzeptieren(_id, "DEF-001", "Grund");
        Lies("CTX-W001", new { R1 = danach }, "02", r);
        Assert.Equal(gilt, Befund().Akzeptiert);
    }

    [Fact]
    public void Annahme_gilt_weiter_wenn_weniger_Konten_betroffen_sind()
    {
        var r = Regel("DEF-001", "defender", "Anzahl", soll: "0") with { Einzelheiten = "defender/Namen" };
        Lies("CTX-W001", new { Anzahl = 2, Namen = new[] { "a.muster", "b.muster" } }, "01", r);
        _b.Akzeptieren(_id, "DEF-001", "Grund");
        using (var v = _test.Db.Oeffnen()) Assert.DoesNotContain("muster", v.Lies("SELECT akzeptiert_bei_wert FROM bearbeitung", z => z.GetString(0)).Single());
        Lies("CTX-W001", new { Anzahl = 1, Namen = new[] { "b.muster" } }, "02", r);
        Assert.True(Befund().Akzeptiert);
    }

    private static Ergebnis Ereignis(int anzahl, int systeme, params string[] programme) => new(Regel("EVT-001", "ereignis", "x") with { Pruefung = null, Ereignis = new([new("Beispiel", 1)], true, Zaehlweise.Summe, null) },
        Status.Abweichend, $"{anzahl} Ereignisse", "", systeme, systeme, [.. Enumerable.Range(1, systeme).Select(i => new Einzelergebnis($"CTX-W{i:000}", Status.Abweichend, $"{anzahl}", ""))],
        [.. programme.Select(p => new Auffaelligkeit(p, "m.dll", "", anzahl, systeme))]);

    [Fact]
    public void Annahme_zu_Ereignissen_haengt_nicht_an_der_Anzahl()
    {
        var alt = Annahme.Aus(Ereignis(14, 2, "a.exe"));
        Assert.Null(Annahme.Bruch(alt, Ereignis(90, 4, "a.exe")));
        Assert.NotNull(Annahme.Bruch(alt, Ereignis(14, 5, "a.exe")));
        Assert.NotNull(Annahme.Bruch(alt, Ereignis(14, 2, "a.exe", "b.exe")));
    }

    [Fact]
    public void Annahme_zu_einem_Programm_endet_bei_einer_schwereren_oder_ausgenutzten_Luecke()
    {
        static Ergebnis Programm(Schwere schwere, int luecken, int ausgenutzt) => new(new("PRG-002", "Titel", "programm", ["citrix-worker"], null, [], null, schwere, "Weil.", "Tun.", "https://example.com/q", new(2026, 12, 26), true) { Programm = new("Beispiel", 14) },
            Status.Abweichend, "1.0", "", 1, 1, [new("W1", Status.Abweichend, "1.0", "")]) { LueckenGesamt = luecken, LueckenAusgenutzt = ausgenutzt, BehobenAb = "2.0" };
        var alt = Annahme.Aus(Programm(Schwere.Mittel, 1, 0));
        Assert.Null(Annahme.Bruch(alt, Programm(Schwere.Mittel, 3, 0)));
        Assert.Null(Annahme.Bruch(alt, Programm(Schwere.Tief, 1, 0)));
        Assert.NotNull(Annahme.Bruch(alt, Programm(Schwere.Hoch, 2, 0)));
        Assert.NotNull(Annahme.Bruch(Annahme.Aus(Programm(Schwere.Hoch, 2, 1)), Programm(Schwere.Hoch, 3, 2)));
        // Annahmen bis App 0.1.29 merkten sich beides nicht
        var frueher = JsonNode.Parse(alt)!.AsObject();
        frueher.Remove("Ausgenutzt"); frueher.Remove("Schwere");
        Assert.Null(Annahme.Bruch(frueher.ToJsonString(), Programm(Schwere.Hoch, 3, 2)));
    }

    [Fact]
    public void Annahme_von_frueher_gilt_bei_gleichem_Wert()
    {
        var r = Regel("DEF-001", "defender", "R1");
        Lies("CTX-W001", new { R1 = 0 }, "01", r);
        _b.Akzeptieren(_id, "DEF-001", "Grund");
        _test.Fuehre("UPDATE bearbeitung SET akzeptiert_bei_wert='0'");
        Assert.True(Befund().Akzeptiert);
        _test.Fuehre("UPDATE bearbeitung SET akzeptiert_bei_wert='2'");
        Assert.False(Befund().Akzeptiert);
    }

    // Veraltet

    [Fact]
    public void Geaenderte_Schwellen_machen_die_Bewertung_veraltet()
    {
        var satz = new Regelsatz("1.0", [Regel("DEF-001", "defender", "R1")], []);
        Lies("CTX-W001", new { R1 = 0 }, "01");
        var b = _bewertungen.Bewerten(_id, satz);
        Assert.Null(Bewertungen.Veraltet(b, satz, b.Schwellen with { WarnfristTage = 9 }, b.Grenzwerte! with { ListeTage = 99 }));
        Assert.Equal("Seit dieser Bewertung haben sich Schwellen in den Einstellungen geändert.", Bewertungen.Veraltet(b, satz, b.Schwellen with { MindestensAnzahl = 99 }, b.Grenzwerte));
        Assert.NotNull(Bewertungen.Veraltet(b, satz, b.Schwellen, b.Grenzwerte! with { LueckenTage = 99 }));
    }

    // Fazit, Umbenennen, Abschluss

    [Fact]
    public void Fazit_beugt_Verbindungen_richtig() =>
        Assert.Equal("Verbindungen sind noch nicht gelesen.", Fazit.Aus([], [], [new("verbindung", new(0, 0, 0, 0, 0, 0, 1), false)]).Fehlt);

    [Fact]
    public void Kunde_laesst_sich_umbenennen()
    {
        _akten.Anlegen("Test AG");
        Assert.Equal("Neuer Name AG", _akten.Umbenennen(_id, " Neuer Name AG ").Name);
        Assert.Equal(409, Assert.Throws<Abgelehnt>(() => _akten.Umbenennen(_id, "test ag")).Status);
        Assert.Equal(400, Assert.Throws<Abgelehnt>(() => _akten.Umbenennen(_id, " ")).Status);
        Assert.Equal("NEUER NAME AG", _akten.Umbenennen(_id, "NEUER NAME AG").Name);
        _akten.SetzeStand(_id, Aktenstand.Abgeschlossen);
        Assert.Equal(409, Assert.Throws<Abgelehnt>(() => _akten.Umbenennen(_id, "Anders AG")).Status);
    }

    [Fact]
    public void Abschliessen_nennt_wie_viele_Befunde_fehlen()
    {
        Lies("CTX-W001", new { R1 = 0, R2 = 0 }, "01", Regel("DEF-001", "defender", "R1"), Regel("DEF-002", "defender", "R2"));
        _b.Waehlen(_id, ["DEF-001"]);
        Assert.Equal("Bitte zuerst noch 1 Befund für das Gespräch wählen.", Assert.Throws<Abgelehnt>(() => _b.Abschliessen(_id, true)).Message);
    }

    // Kontrolle, die vor dem letzten Häkchen gelesen wurde

    private static readonly string Gestern = DateTime.Now.AddHours(-20).ToString("s"), Heute = DateTime.Now.AddHours(-1).ToString("s");

    [Fact]
    public void Spaet_gesetztes_Haekchen_laesst_sich_berichtigen()
    {
        var r = Regel("DEF-001", "defender", "R1");
        var (behebungen, satz) = (new Behebungen(_test.Db), new Regelsatz("1.0", [r], []));
        Importiere(new ZipBauer().Beginn(Gestern).Bereich("CTX-W001", "defender", new { R1 = 0 }), r);
        behebungen.Setze(_id, "DEF-001", "aendern", true, behebt: true); // Abgehakt erst nach dem Lesen von heute
        Assert.Null(Spaet());
        Importiere(new ZipBauer().Beginn(Heute).Bereich("CTX-W001", "defender", new { R1 = 1 }), r);
        Assert.Null(Rechne());
        Assert.Equal(DateTime.Parse(Heute), Spaet());
        behebungen.WarVorher(_id, "DEF-001", satz);
        Assert.Equal(Kontrollstand.Behoben, Rechne()!.Stand);
        Assert.NotNull(behebungen.Hole(_id, "DEF-001")!.Behoben);
        Assert.Equal(409, Assert.Throws<Abgelehnt>(() => behebungen.WarVorher(_id, "DEF-001", satz)).Status);

        Kontrolle? Rechne() => Kontrolle.Rechne(behebungen.Hole(_id, "DEF-001"), Befund().Ergebnis, _importe.Daten(_id), [], new(), TimeZoneInfo.Local);
        DateTime? Spaet() => Kontrolle.VorHaekchen(behebungen.Hole(_id, "DEF-001"), Befund().Ergebnis.Regel, _importe.Daten(_id), TimeZoneInfo.Local);
    }

    // Schnittstelle

    private static async Task<long> Neu(HttpClient c, string name) => (await (await c.PostAsJsonAsync("/api/akten", new { name })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
    private static ZipBauer Worker(string beginn = "2026-12-26T09:00:00") => new ZipBauer().Beginn(beginn).Bereich("CTX-W001", "defender", new { Wert = 1 });

    [Fact]
    public async Task Import_fragt_bei_fremdem_ZIP_und_Datum_in_der_Zukunft_nach()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        long a = await Neu(c, "Muster AG"), b = await Neu(c, "Test AG");
        Task<HttpResponseMessage> Sende(long id, ZipBauer z, string frage = "") => c.PostAsync($"/api/akten/{id}/import{frage}", new ByteArrayContent(z.Bauen()));
        async Task<string?> Rueckfrage(HttpResponseMessage r) => r.StatusCode == HttpStatusCode.Conflict ? (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rueckfrage").GetString() : null;
        (await Sende(a, Worker())).EnsureSuccessStatusCode();
        Assert.Equal("Dieses ZIP ist schon bei «Muster AG» importiert.", await Rueckfrage(await Sende(b, Worker())));
        (await Sende(b, Worker(), "?trotzdem=true")).EnsureSuccessStatusCode();
        var morgen = DateTime.Now.AddDays(3);
        Assert.StartsWith($"Das ZIP trägt ein Datum in der Zukunft ({morgen:dd.MM.yyyy}", await Rueckfrage(await Sende(a, Worker(morgen.ToString("s")), "?ersetzen=true")));
        (await Sende(a, Worker(morgen.ToString("s")), "?ersetzen=true&trotzdem=true")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Naechster_Schritt_fuehrt_bis_zum_Abschluss()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = await Neu(c, "Muster AG");
        async Task<string> Schritt() => (await c.GetFromJsonAsync<JsonElement>("/api/uebersicht"))[0].GetProperty("naechster").GetString()!;
        Assert.Equal("Importieren", await Schritt());
        (await c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(Worker().Bauen()))).EnsureSuccessStatusCode();
        Assert.Equal("BerichtErstellen", await Schritt());
        (await c.PostAsync($"/api/akten/{id}/berichte/voll/pdf", null)).EnsureSuccessStatusCode();
        Assert.Equal("Abschliessen", await Schritt());
        (await c.PutAsJsonAsync($"/api/akten/{id}", new { name = "Neuer Name AG" })).EnsureSuccessStatusCode();
        Assert.Equal("BerichtErneuern", await Schritt());
        Assert.Equal("BerichtErneuern", (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/uebersicht")).GetProperty("karte").GetProperty("naechster").GetString());
        (await c.PutAsJsonAsync($"/api/akten/{id}/abschluss", new { abgeschlossen = true })).EnsureSuccessStatusCode();
        Assert.Equal("AkteOeffnen", await Schritt());
    }

    [Fact]
    public async Task Umgebung_einer_abgeschlossenen_Akte_rechnet_ab_dem_Tag_der_Bewertung()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = await Neu(c, "Muster AG");
        (await c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(Worker().Bauen()))).EnsureSuccessStatusCode();
        async Task<bool> Heute() => (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/umgebung")).GetProperty("standHeute").GetBoolean();
        Assert.True(await Heute());
        (await c.PutAsJsonAsync($"/api/akten/{id}/abschluss", new { abgeschlossen = true })).EnsureSuccessStatusCode();
        Assert.False(await Heute());
    }

    [Fact]
    public void Schwellen_haben_eine_Obergrenze()
    {
        var e = new Einstellungen(_test.Db);
        Assert.Equal(400, Assert.Throws<Abgelehnt>(() => e.Speichern(new(1001, 10))).Status);
        Assert.Equal(400, Assert.Throws<Abgelehnt>(() => e.SpeichereGrenzwerte(new(AnmeldungSekunden: 3601))).Status);
        e.Speichern(new(1000, 10000));
    }

    [Fact]
    public void Eine_andere_Zaehlung_macht_keinen_Bericht_alt()
    {
        var heute = new Zahlen(1, 2, 0, 3, 4, 1, 5) { AkzeptiertHoch = 1 };
        Assert.Equal(new Zahlen(2, 2, 0, 8, 4, 1), heute.Frueher());
        Assert.DoesNotContain("AkzeptiertHoch", System.Text.Json.JsonSerializer.Serialize(heute));
    }

    [Theory]
    [InlineData(50, 100, true)]
    [InlineData(40, 60, true)]
    [InlineData(100, 50, false)]
    [InlineData(100, 100, false)]
    [InlineData(90, 100, false)]
    public void Auch_ein_einzelnes_schlechteres_System_beendet_die_Annahme(int eins, int zwei, bool gilt)
    {
        var regel = Regel("DEF-001", "defender", "R1", Vergleich.Hoechstens, "30");
        Ergebnis Mit(params int[] werte) => new Ergebnis(regel, Status.Abweichend, "", "", werte.Length, werte.Length, [.. werte.Select((w, n) => new Einzelergebnis($"CTX-W00{n}", Status.Abweichend, $"{w}", ""))]);
        Assert.Equal(gilt, Annahme.Bruch(Annahme.Aus(Mit(50, 100)), Mit(eins, zwei)) is null);
        Assert.NotNull(Annahme.Bruch("{abc}", Mit(50)));
        Assert.NotNull(Annahme.Bruch("{}", Mit(50)));
    }

    [Fact]
    public void Annahme_wandert_nicht_auf_ein_anderes_System()
    {
        var r = Regel("DEF-001", "defender", "R1");
        Lies("CTX-W001", new { R1 = 0 }, "01", r);
        Lies("CTX-W002", new { R1 = 1 }, "02", r);
        _b.Akzeptieren(_id, "DEF-001", "Grund");
        Lies("CTX-W001", new { R1 = 1 }, "03", r);
        Lies("CTX-W002", new { R1 = 0 }, "04", r);
        Assert.Equal((false, "Seit der Annahme ist ein anderes System betroffen"), (Befund().Akzeptiert, Befund().Hinweis));
    }
}
