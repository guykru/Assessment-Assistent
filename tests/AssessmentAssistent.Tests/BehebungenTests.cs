using System.Text;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class BehebungenTests : IDisposable
{
    private const string R = "DEF-001", Konten = "AD-900", Ereignisregel = "EVT-900";
    private static Regel Einstellung(string id, string bereich, string ziel, Bedingung b, string? einzelheiten = null) =>
        new(id, "Titel", bereich, [ziel], b, [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/a", new(2026, 12, 6), false, Einzelheiten: einzelheiten);
    private static readonly Regelsatz Satz = new("0.4",
    [
        Einstellung(R, "defender", "citrix-worker", new(["defender/Wert"], Vergleich.Gleich, ["1"])),
        Einstellung(Konten, "defender", "citrix-worker", new(["defender/Anzahl"], Vergleich.Hoechstens, ["0"]), "defender/Namen"),
        new(Ereignisregel, "Titel", "ereignis", ["citrix-worker"], null, [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/a", new(2026, 12, 6), true,
            new([new("Dienst", 7)], true, Zaehlweise.Summe, null)),
    ], []);

    private readonly TestDatenbank _test = new();
    private readonly Behebungen _b;
    private readonly Importe _importe;
    private readonly long _id;

    public BehebungenTests()
    {
        (_b, _importe) = (new(_test.Db), new(_test.Db));
        _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;
        Importiere("2026-12-01T09:00:00", ("CTX-W001", 0), ("CTX-W002", 5), ("CTX-W003", 1));
    }

    public void Dispose() => _test.Dispose();

    private long Importiere(string beginn, params (string Name, int Wert)[] systeme)
    {
        var zip = systeme.Aggregate(new ZipBauer().Modus("Worker").Beginn(beginn), (b, s) => b.Bereich(s.Name, "defender", new { s.Wert, Anzahl = 2, Namen = new[] { "hans.muster", "vera.beispiel" } })
            .Bereich(s.Name, "ereignis", new
            {
                TageGewaehlt = 14, LetzterStart = "2026-11-24T03:10:00", Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-11-01T00:00:00", TageGelesen = 14, SeitStart = false } },
                Quellen = new[] { new { Quelle = "Dienst", Protokoll = "Application", Ids = new[] { 7 }, Gelesen = true, Grund = "" } },
                Gruppen = new[] { new { Quelle = "Dienst", Id = 7, Anzahl = 14, Zeitpunkte = new[] { "2026-11-30T07:12:00" } } }, Weitere = Array.Empty<object>(),
            }));
        _importe.Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true, Satz);
        return _importe.Alle(_id).Max(i => i.Id);
    }

    private Behebung Stand(string regel = R) => _b.Hole(_id, regel)!;
    private static int Status(Action tun) => Assert.Throws<Abgelehnt>(tun).Status;

    [Fact]
    public void Erstes_Haekchen_merkt_sich_die_Werte()
    {
        Assert.Null(_b.Hole(_id, R));
        _b.Setze(_id, R, "a", true);
        var b = Stand();
        Assert.Equal(["a"], b.Erledigt.Keys);
        Assert.Equal(DateTime.UtcNow, b.Begonnen, TimeSpan.FromMinutes(1));
        Assert.Equal([new("CTX-W001", "Worker", "0", new(2026, 12, 1, 9, 0, 0)), new Vorher("CTX-W002", "Worker", "5", new(2026, 12, 1, 9, 0, 0))], b.Vorher);
        Assert.Equal([R], _b.Alle(_id).Keys);
    }

    [Fact]
    public void Ereignisse_als_Anzahl()
    {
        _b.Setze(_id, Ereignisregel, "a", true);
        Assert.Equal(["14", "14", "14"], Stand(Ereignisregel).Vorher.Select(v => v.Wert));
    }

    [Fact]
    public void Zweites_aendert_sie_nicht()
    {
        _b.Setze(_id, R, "a", true);
        var (begonnen, am) = (Stand().Begonnen, Stand().Erledigt["a"]);
        Importiere("2026-12-05T09:00:00", ("CTX-W001", 7));
        _b.Setze(_id, R, "b", true);
        _b.Setze(_id, R, "a", true);
        Assert.Equal((begonnen, am, "0"), (Stand().Begonnen, Stand().Erledigt["a"], Stand().Vorher[0].Wert));
        Assert.Equal(2, Stand().Erledigt.Count);
    }

    [Fact]
    public void Loesen_behaelt_den_Beginn()
    {
        _b.Setze(_id, R, "a", true);
        var begonnen = Stand().Begonnen;
        _b.Setze(_id, R, "a", false);
        Assert.Empty(Stand().Erledigt);
        Assert.Equal((begonnen, 2), (Stand().Begonnen, Stand().Vorher.Count));
    }

    [Fact]
    public void Loesen_allein_beginnt_nichts()
    {
        _b.Setze(_id, R, "a", false);
        Assert.Null(_b.Hole(_id, R));
    }

    [Fact]
    public void Neu_loescht_alles()
    {
        _b.Setze(_id, R, "a", true);
        _b.Neu(_id, R);
        Assert.Null(_b.Hole(_id, R));
        Assert.Equal(0, _test.Zahl("SELECT (SELECT COUNT(*) FROM behebung_schritt) + (SELECT COUNT(*) FROM behebung_vorher)"));
    }

    [Fact]
    public void Nur_bei_abweichendem_Befund()
    {
        Assert.Equal(404, Status(() => _b.Setze(_id, "XXX-1", "a", true)));
        Assert.Equal(404, Status(() => _b.Setze(99, R, "a", true)));
        Importiere("2026-12-05T09:00:00", ("CTX-W001", 1), ("CTX-W002", 1));
        Assert.Equal(409, Status(() => _b.Setze(_id, R, "a", true)));
    }

    [Fact]
    public void Abgeschlossene_Akte()
    {
        _b.Setze(_id, R, "a", true);
        new Aktenablage(_test.Db).SetzeStand(_id, Aktenstand.Abgeschlossen);
        Assert.Equal(409, Status(() => _b.Setze(_id, R, "b", true)));
        Assert.Equal(409, Status(() => _b.Setze(_id, R, "a", false)));
        Assert.Equal(409, Status(() => _b.Neu(_id, R)));
        Assert.Equal(["a"], Stand().Erledigt.Keys);
    }

    [Fact]
    public void Neuer_Import_behaelt_Haekchen_und_Werte()
    {
        _b.Setze(_id, R, "a", true);
        Importiere("2026-12-05T09:00:00", ("CTX-W001", 7), ("CTX-W002", 1), ("CTX-W003", 1));
        Assert.Equal([true, false], _importe.Alle(_id).Select(i => i.NurEreignisse));
        Assert.Equal((1, "0,5"), (Stand().Erledigt.Count, string.Join(',', Stand().Vorher.Select(v => v.Wert))));
    }

    [Fact]
    public void Entfernter_Import_loescht_seine_Werte()
    {
        var zweiter = Importiere("2026-12-05T09:00:00", ("CTX-W002", 6));
        _b.Setze(_id, R, "a", true);
        Assert.Equal(["CTX-W001", "CTX-W002"], Stand().Vorher.Select(v => v.System));
        _importe.Entfernen(_id, zweiter, Satz);
        Assert.Equal(["CTX-W001"], Stand().Vorher.Select(v => v.System));
        Assert.Equal(["a"], Stand().Erledigt.Keys);
    }

    [Fact]
    public void Konten_nur_als_Anzahl()
    {
        _b.Setze(_id, Konten, "a", true);
        Assert.Equal(["2", "2", "2"], Stand(Konten).Vorher.Select(v => v.Wert));
        Assert.Equal(0, _test.Zahl("SELECT COUNT(*) FROM behebung_vorher WHERE wert LIKE '%muster%'"));
    }

    [Fact]
    public async Task Gleichzeitig_beide_Haekchen()
    {
        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() => _b.Setze(_id, R, $"s{i}", true))));
        Assert.Equal((8, 2), (Stand().Erledigt.Count, Stand().Vorher.Count));
    }

    [Fact]
    public void Kunde_loeschen_loescht_alles()
    {
        _b.Setze(_id, R, "a", true);
        new Aktenablage(_test.Db).Loeschen(_id);
        Assert.Equal(0, _test.Zahl("SELECT (SELECT COUNT(*) FROM behebung) + (SELECT COUNT(*) FROM behebung_schritt) + (SELECT COUNT(*) FROM behebung_vorher)"));
    }

    [Fact]
    public void Akte_mit_Schemastand_10_oeffnet()
    {
        _test.Fuehre(TestDatenbank.OhneKontrolle + "DROP TABLE behebung_vorher; DROP TABLE behebung_schritt; DROP TABLE behebung; PRAGMA user_version = 10");
        _test.Db.Anlegen();
        _b.Setze(_id, R, "a", true);
        Assert.Equal((17, 1), (_test.Zahl("PRAGMA user_version"), Stand().Erledigt.Count));
    }

    [Fact]
    public void Akte_mit_Schemastand_11_behaelt_Haekchen()
    {
        _b.Setze(_id, R, "a", true);
        _b.Setze(_id, R, "zuerst-dienst-1", true);
        _test.Fuehre(TestDatenbank.OhneKontrolle + "ALTER TABLE behebung_schritt DROP COLUMN weg; ALTER TABLE behebung_schritt DROP COLUMN behebt; ALTER TABLE behebung DROP COLUMN regel_sha256; ALTER TABLE behebung DROP COLUMN behoben; PRAGMA user_version = 11");
        _test.Db.Anlegen();
        Assert.Equal((17, 2, null), (_test.Zahl("PRAGMA user_version"), Stand().Erledigt.Count, Stand().Behebend));
    }

    [Fact]
    public void Akte_mit_Schemastand_12_behaelt_Haekchen()
    {
        _b.Setze(_id, R, "a", true);
        _test.Fuehre(TestDatenbank.OhneKontrolle + "ALTER TABLE behebung_schritt DROP COLUMN weg; PRAGMA user_version = 12");
        _test.Db.Anlegen();
        _b.Setze(_id, R, "b", true, weg: "Intune");
        Assert.Equal((17, 2), (_test.Zahl("PRAGMA user_version"), Stand().Erledigt.Count));
        Assert.Equal(new Dictionary<string, string> { ["b"] = "Intune" }, Stand().Wege);
    }

    [Fact]
    public void Behebend_ist_das_letzte_behebende_Haekchen()
    {
        _b.Setze(_id, R, "a", true);
        Assert.Null(Stand().Behebend);
        _b.Setze(_id, R, "b", true, behebt: true);
        _b.Setze(_id, R, "c", true, behebt: true);
        _b.Setze(_id, R, "d", true);
        Assert.Equal(Stand().Erledigt["c"], Stand().Behebend);
        _b.Setze(_id, R, "c", false, behebt: true);
        Assert.Equal(Stand().Erledigt["b"], Stand().Behebend);
    }

    [Fact]
    public void Neues_behebendes_Haekchen_loescht_behoben()
    {
        _b.Setze(_id, R, "a", true, behebt: true);
        _test.Fuehre("UPDATE behebung SET behoben='2026-12-05T09:00:00.0000000Z'");
        _b.Setze(_id, R, "b", true);
        _b.Setze(_id, R, "a", true, behebt: true);
        Assert.NotNull(Stand().Behoben);
        _b.Setze(_id, R, "c", true, behebt: true);
        Assert.Null(Stand().Behoben);
    }
}
