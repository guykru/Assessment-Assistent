using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class UebersichtTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly Uebersicht _u;
    private readonly long _id;

    public UebersichtTests()
    {
        _u = new(_test.Db);
        _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;
    }

    public void Dispose() => _test.Dispose();

    private static Regel Regel(string id, Schwere schwere, string pfad) => new(id, "Titel " + id, "defender", ["citrix-worker"], new([pfad], Vergleich.Gleich, ["1"]), [], null,
        schwere, "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false);

    private static Regel Ereignisregel(string id, int ereignis, Schwere schwere) => new(id, "Titel " + id, "ereignis", ["citrix-worker"], null, [], null,
        schwere, "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false, new([new("Beispiel", ereignis)], true, Zaehlweise.Summe, null));

    /// <summary>R1 bis R3: 1 ist erfüllt, 0 weicht ab, fehlt ist «nicht prüfbar».</summary>
    private void Bewerte(object defender, params (string Worker, double Tage)[] ereignisse) => Bewerte(defender, _ => true, 90, ereignisse);

    private void Bewerte(object defender, Func<int, bool> lesbar, int anzahl, params (string Worker, double Tage)[] ereignisse)
    {
        var zip = new ZipBauer().Bereich("CTX-W001", "defender", defender);
        foreach (var (worker, tage) in ereignisse)
            zip.Bereich(worker, "ereignis", new
            {
                TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00",
                Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-03T08:00:00", TageGelesen = tage } },
                Quellen = Enumerable.Range(1, 4).Select(id => new { Quelle = "Beispiel", Protokoll = "Application", Ids = new[] { id }, Gelesen = lesbar(id), Grund = lesbar(id) ? "" : "Zugriff verweigert" }),
                Gruppen = new[] { (1, 5), (2, 7), (3, 90), (4, 6) }.Where(_ => anzahl > 0).Select(g => new { Quelle = "Beispiel", Id = g.Item1, Stufe = "Fehler", Programm = $"p{g.Item1}.exe", Modul = "m.dll", Code = "", Textklasse = "", Anzahl = g.Item2 }),
                Weitere = Array.Empty<object>(),
            });
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        new Bewertungen(_test.Db).Bewerten(_id, new("1.0", [Regel("DEF-001", Schwere.Hoch, "defender/R1"), Regel("DEF-002", Schwere.Mittel, "defender/R2"), Regel("DEF-003", Schwere.Tief, "defender/R3"),
            .. ereignisse.Length == 0 ? [] : new[] { Ereignisregel("EVT-001", 1, Schwere.Hoch), Ereignisregel("EVT-002", 2, Schwere.Hoch), Ereignisregel("EVT-003", 3, Schwere.Tief), Ereignisregel("EVT-004", 4, Schwere.Mittel) }], []));
    }

    [Fact]
    public void Karte_zaehlt_akzeptierte_Abweichungen_getrennt()
    {
        Bewerte(new { R1 = 0, R2 = 0 });
        new Bearbeitungen(_test.Db).Akzeptieren(_id, "DEF-002", "Grund");
        Assert.Equal(new Zahlen(1, 0, 0, 1, 0, 1), Assert.Single(_u.Karten()).Zahlen! with { AkzeptiertHoch = 0, AkzeptiertMittel = 0, AkzeptiertTief = 0 });
    }

    [Fact]
    public void Ohne_Worker_ist_der_naechste_Schritt_der_Import()
    {
        var k = Assert.Single(_u.Karten());
        Assert.Equal((null, Schritt.Importieren), (k.Zahlen, k.Naechster));
    }

    [Fact]
    public void Noch_zu_waehlen_ist_hoechstens_die_Zahl_offener_Abweichungen()
    {
        Bewerte(new { R1 = 0, R2 = 0, R3 = 1 });
        var k = Assert.Single(_u.Karten());
        Assert.Equal((Schritt.BefundeWaehlen, 2), (k.Naechster, k.NochZuWaehlen));
        new Bearbeitungen(_test.Db).Waehlen(_id, ["DEF-001", "DEF-002"]);
        k = Assert.Single(_u.Karten());
        Assert.Equal((Schritt.BerichtErstellen, 0), (k.Naechster, k.NochZuWaehlen));
    }

    [Fact]
    public void Ohne_offene_Abweichung_ist_der_Bericht_bereit()
    {
        Bewerte(new { R1 = 1, R2 = 1, R3 = 1 });
        var k = Assert.Single(_u.Karten());
        Assert.Equal((Schritt.BerichtErstellen, Aktenstand.BerichtBereit), (k.Naechster, k.Akte.Stand));
    }

    [Fact]
    public void Abgeschlossene_Akte_laesst_sich_nur_oeffnen()
    {
        Bewerte(new { R1 = 0 });
        new Aktenablage(_test.Db).SetzeStand(_id, Aktenstand.Abgeschlossen);
        Assert.Equal(Schritt.AkteOeffnen, Assert.Single(_u.Karten()).Naechster);
    }

    [Fact]
    public void Bereiche_stehen_immer_alle_da()
    {
        string[] alle = ["defender", "fslogix", "version", "ereignis", "ad", "entra"];
        Assert.Equal(alle, _u.Bereiche(_id).Select(b => b.Bereich));
        Assert.All(_u.Bereiche(_id), b => Assert.False(b.Gelesen));
        Bewerte(new { R1 = 0 });
        Assert.Equal(alle, _u.Bereiche(_id).Select(b => b.Bereich));
        Assert.Equal((new Zahlen(1, 0, 0, 2, 0, 0), true), (_u.Bereiche(_id)[0].Zahlen, _u.Bereiche(_id)[0].Gelesen));
        Assert.Equal((null, false), (_u.Bereiche(_id)[5].Zahlen, _u.Bereiche(_id)[5].Gelesen));
    }

    [Fact]
    public void Stabilitaet_nennt_hoechstens_drei_Haeufungen()
    {
        Bewerte(new { R1 = 1 }, ("CTX-W001", 14));
        var s = _u.Stabilitaet(_id)!;
        Assert.Equal([new("EVT-002", "Titel EVT-002: p2.exe", Schwere.Hoch, "m.dll", 7, 1), new("EVT-001", "Titel EVT-001: p1.exe", Schwere.Hoch, "m.dll", 5, 1), new("EVT-004", "Titel EVT-004: p4.exe", Schwere.Mittel, "m.dll", 6, 1)], s.Oben);
        Assert.Equal((1, 14, 0, null, 3), (s.Worker, s.TageGewaehlt, s.KuerzereWorker, s.KuerzesteTage, s.Schwellen.MindestensWorker));
    }

    [Fact]
    public void Kurzer_Zeitraum_wird_genannt()
    {
        Bewerte(new { R1 = 1 }, ("CTX-W001", 14), ("CTX-W002", 9), ("CTX-W003", 14), ("CTX-W004", 9), ("CTX-W005", 14));
        var s = _u.Stabilitaet(_id)!;
        Assert.Equal((5, 2, 9d), (s.Worker, s.KuerzereWorker, s.KuerzesteTage));
    }

    [Theory]
    [InlineData(4, 0, false)]
    [InlineData(1, 3, false)]
    [InlineData(0, 4, true)]
    public void Nicht_lesbare_Protokolle_zaehlen_nicht_als_ruhig(int lesbare, int nichtPruefbar, bool ohneAussage)
    {
        Bewerte(new { R1 = 1 }, id => id <= lesbare, 0, ("CTX-W001", 14));
        var s = _u.Stabilitaet(_id)!;
        Assert.Equal((0, nichtPruefbar, ohneAussage), (s.Oben.Count, s.NichtPruefbar, s.OhneAussage));
    }

    [Fact]
    public void Teilweise_gelesene_Systeme_sind_gezaehlt()
    {
        var zip = new ZipBauer().Bereich("CTX-W001", "defender", new { R1 = 1 }, "teilweise", "Rechte fehlen", "R2").Bereich("CTX-W002", "defender", new { R1 = 1 });
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        Assert.Equal([1, 0, 0, 0, 0, 0], _u.Bereiche(_id).Select(b => b.Teilweise));
    }

    [Fact]
    public void Ohne_gelesene_Ereignisse_gibt_es_keine_Stabilitaet()
    {
        Bewerte(new { R1 = 1 });
        Assert.Null(_u.Stabilitaet(_id));
    }

    [Fact]
    public void Systeme_stehen_einmal_mit_neustem_Datum_und_eigenen_dringenden_Befunden()
    {
        var ablage = new Importe(_test.Db);
        ZipInhalt Lies(ZipBauer z) => SammlerZip.Lesen(new MemoryStream(z.Bauen()));
        ablage.Importieren(_id, Lies(new ZipBauer().Beginn("2026-12-26T09:00:00").Bereich("SRV-1", "defender", new { R1 = 0, R2 = 0 }).Bereich("SRV-2", "defender", new { R1 = 1, R2 = 0 })
            .Bereich("SRV-2", "version", new { Windows = new { ProductName = "Windows Server 2022 Standard" } }).Bereich("SRV-3", "defender", null, "nicht gelesen", "System nicht erreichbar: Beispiel")), true);
        ablage.Importieren(_id, Lies(new ZipBauer().Modus("Verwaltungsserver").Beginn("2026-12-28T09:00:00").Bereich("SRV-1", "ad", new { X = 1 })), true);
        ablage.Importieren(_id, Lies(new ZipBauer().Modus("EntraId").Bereich("Mandant", "entra", new { X = 1 })), true);
        Assert.All(_u.Systeme(_id), s => Assert.Null(s.Dringend)); // noch nicht bewertet
        Regel ad = Regel("AD-007", Schwere.Hoch, "ad/X") with { Bereich = "ad", GiltFuer = ["verwaltungsserver"], Pruefung = new(["ad/X"], Vergleich.Gleich, ["0"]) };
        new Bewertungen(_test.Db).Bewerten(_id, new("1.0", [Regel("DEF-001", Schwere.Hoch, "defender/R1"), Regel("DEF-002", Schwere.Mittel, "defender/R2"), ad], []));
        var zeilen = _u.Systeme(_id);
        Assert.Equal([("SRV-1", "Worker, Verwaltungsserver", 1, ""), ("SRV-2", "Worker", 0, ""), ("SRV-3", "Worker", null, "System nicht erreichbar: Beispiel")], zeilen.Select(z => (z.Name, z.Rolle, z.Dringend, z.Grund)));
        Assert.StartsWith("2026-12-28", zeilen[0].DatenVom);
        Assert.Equal("Windows Server 2022 Standard", zeilen[1].Betriebssystem);
        var kopf = _u.Kopf(_id);
        Assert.Equal((2, 2, 3), (kopf.Systeme, kopf.Worker, kopf.Offen));
        new Bearbeitungen(_test.Db).Akzeptieren(_id, "DEF-001", "Grund");
        Assert.Equal((0, 2), (_u.Systeme(_id)[0].Dringend, _u.Kopf(_id).Offen));
    }

    [Theory]
    [InlineData(4, Bereichslage.NichtInstalliert)]
    [InlineData(3, Bereichslage.NichtGelesen)]
    public void FSLogix_fehlt_erst_wenn_alle_Worker_es_melden(int ohne, Bereichslage lage)
    {
        var zip = new ZipBauer();
        for (var i = 1; i <= 4; i++) zip.Bereich($"CTX-W00{i}", "defender", new { R1 = 1 }).Bereich($"CTX-W00{i}", "fslogix", null, "nicht gelesen", i <= ohne ? "FSLogix nicht installiert" : "Abgebrochen");
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        Assert.Equal((lage, Bereichslage.Gelesen), (_u.Bereiche(_id).Single(b => b.Bereich == "fslogix").Lage, _u.Bereiche(_id).Single(b => b.Bereich == "defender").Lage));
    }

    [Fact]
    public async Task Schnittstelle_liefert_Karten_und_Akte()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        Assert.Equal("Importieren", Assert.Single((await c.GetFromJsonAsync<JsonElement>("/api/uebersicht")).EnumerateArray()).GetProperty("naechster").GetString());
        var a = await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/uebersicht");
        Assert.Equal((6, JsonValueKind.Null), (a.GetProperty("bereiche").GetArrayLength(), a.GetProperty("stabilitaet").ValueKind));
        Assert.Equal((JsonValueKind.Null, 0), (a.GetProperty("fazit").ValueKind, a.GetProperty("aufgaben").GetArrayLength()));
        Assert.Equal((0, JsonValueKind.Null), ((await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/kopf")).GetProperty("systeme").GetInt32(), (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/kopf")).GetProperty("offen").ValueKind));
        Assert.Empty((await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/systeme")).EnumerateArray());
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await c.GetAsync("/api/akten/999/systeme")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await c.GetAsync("/api/akten/999/uebersicht")).StatusCode);
    }
}
