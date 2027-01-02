using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;
using AssessmentAssistent.Weitergabe;

namespace AssessmentAssistent.Tests;

/// <summary>Die Protokolle des Kunden werden jede Nacht gelöscht. Erst mehrere Abende zusammen zeigen, was sich häuft.</summary>
public sealed class VerlaufimportTests : IDisposable
{
    private static readonly Regelsatz Satz = new("0.4", [new("DEF-001", "Titel", "defender", ["citrix-worker"], new(["defender/Wert"], Vergleich.Gleich, ["1"]), [], null,
        Schwere.Hoch, "Weil.", "Tun.", "https://example.com/a", new(2026, 12, 6), false),
        new("EVT-001", "Programm stürzt ab", "ereignis", ["citrix-worker"], null, [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/b", new(2026, 12, 6), false) { Ereignis = new([new("Application Error", 1000)], false, Zaehlweise.Summe, null) }], []);

    private readonly TestDatenbank _test = new();
    private readonly Aktenablage _akten;
    private readonly Importe _importe;
    private readonly long _id;

    public VerlaufimportTests()
    {
        (_akten, _importe) = (new(_test.Db), new(_test.Db));
        _id = _akten.Anlegen("Muster AG").Id;
    }

    public void Dispose() => _test.Dispose();

    private static string Beginn(int tag) => new DateTime(2026, 12, 1, 20, 0, 0).AddDays(tag - 1).ToString("s");

    /// <summary>Ein Lauf um 20 Uhr. Das Protokoll reicht nur bis zum Morgen zurück, ein Ereignis je Anzahl um 10 Uhr.</summary>
    private static object Ereignis(int tag, int anzahl)
    {
        var heute = new DateTime(2026, 12, 1).AddDays(tag - 1);
        var zeit = heute.AddHours(10).ToString("s");
        return new
        {
            TageGewaehlt = 14, Von = heute.AddHours(20).AddDays(-14).ToString("s"), Bis = heute.AddHours(20).ToString("s"), LetzterStart = heute.AddHours(1).ToString("s"),
            Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = heute.AddHours(1).ToString("s"), TageGelesen = 0.8, SeitStart = false, VorStart = 0 } },
            Quellen = Array.Empty<object>(),
            Gruppen = anzahl == 0 ? [] : new[] { new { Quelle = "Application Error", Id = 1000, Protokoll = "Application", Stufe = "Fehler", Anzahl = anzahl, Erste = zeit, Letzte = zeit, Zeitpunkte = Enumerable.Repeat(zeit, Math.Min(anzahl, 20)),
                JeStunde = new Dictionary<string, int> { [heute.AddHours(10).ToString("yyyy-MM-ddTHH")] = anzahl } } },
            Weitere = Array.Empty<object>(),
        };
    }

    private static ZipBauer Abend(int tag, int anzahl, int wert = 0, params string[] systeme) => (systeme.Length == 0 ? ["CTX-W001"] : systeme)
        .Aggregate(new ZipBauer().Beginn(Beginn(tag)), (b, s) => b.Bereich(s, "defender", new { Wert = wert }).Bereich(s, "ereignis", Ereignis(tag, anzahl)));

    private Importergebnis Importiere(ZipBauer zip, bool ersetzen = true) => _importe.Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), ersetzen, Satz);
    private SystemDaten System(string name = "CTX-W001") => Assert.Single(_importe.Daten(_id), s => s.System == name);
    private int Anzahl(string name = "CTX-W001") => System(name).Daten["ereignis"].GetProperty("Gruppen").EnumerateArray().Sum(g => g.GetProperty("Anzahl").GetInt32());
    private int Wert() => System().Daten["defender"].GetProperty("Wert").GetInt32();

    [Fact]
    public void Ein_Abend_bleibt_wie_im_ZIP()
    {
        Importiere(Abend(1, 3));
        Assert.Equal(JsonSerializer.Serialize(Ereignis(1, 3)), System().Daten["ereignis"].GetRawText());
    }

    [Fact]
    public void Drei_Abende_zaehlen_zusammen_der_Rest_ist_der_neuste()
    {
        Importiere(Abend(1, 3, 0));
        Importiere(Abend(2, 4, 1));
        Importiere(Abend(3, 5, 2));
        Assert.Equal((12, 2), (Anzahl(), Wert()));
        Assert.Equal([true, true, false], _importe.Alle(_id).Select(i => i.NurEreignisse));
        Assert.All(_importe.Alle(_id), i => Assert.Equal(("CTX-W001", false), (Assert.Single(i.Systeme).Name, i.Kontrolle)));
    }

    [Fact]
    public void Reihenfolge_spielt_keine_Rolle()
    {
        Importiere(Abend(3, 5, 2));
        var e = Importiere(Abend(1, 3, 0), ersetzen: false);
        Assert.Equal(["CTX-W001"], e.Ergaenzt);
        Assert.Equal((0, 0), (e.NeueSysteme, e.Ersetzt.Count));
        Importiere(Abend(2, 4, 1), ersetzen: false);
        Assert.Equal((12, 2), (Anzahl(), Wert()));
        // Vom älteren ZIP bleiben nur die Ereignisse und der Kopf
        Assert.Equal(2, _test.Zahl("SELECT COUNT(*) FROM rohdatei WHERE import_id<>(SELECT MIN(id) FROM import)"));
    }

    [Fact]
    public void Neueres_ZIP_fragt_weiterhin()
    {
        Importiere(Abend(1, 3));
        Assert.Equal(["CTX-W001"], Assert.Throws<Abgelehnt>(() => Importiere(Abend(2, 4), ersetzen: false)).Ersetzt);
        Assert.Equal(3, Anzahl());
    }

    [Fact]
    public void Dasselbe_ZIP_zaehlt_nicht_zweimal()
    {
        Importiere(Abend(1, 3));
        Importiere(Abend(2, 4));
        Assert.Contains("schon importiert", Assert.Throws<Abgelehnt>(() => Importiere(Abend(1, 3))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Worker_der_diesmal_nicht_antwortet_behaelt_seinen_Stand()
    {
        Importiere(Abend(1, 3, 1, "CTX-W001", "CTX-W002"));
        var zip = Abend(2, 4, 2).Bereich("CTX-W002", "defender", null, "nicht gelesen", "nicht erreichbar").Bereich("CTX-W002", "ereignis", null, "nicht gelesen", "nicht erreichbar");
        var e = Importiere(zip);
        Assert.Equal(["CTX-W002"], e.NichtErreichbar);
        Assert.Equal(["CTX-W001"], e.Ersetzt);
        Assert.Equal((3, 7), (Anzahl("CTX-W002"), Anzahl()));
        var stand = System("CTX-W002").Bereiche["defender"];
        Assert.Equal((Bereichsstand.Gelesen, "nicht erreichbar"), (stand.Status, stand.Versuch?.Grund));
    }

    [Fact]
    public void Ohne_Ereignisse_im_neusten_ZIP_gelten_die_frueheren_Abende()
    {
        Importiere(Abend(1, 3));
        Importiere(Abend(2, 4));
        Importiere(new ZipBauer().Beginn(Beginn(3)).Bereich("CTX-W001", "defender", new { Wert = 1 }).Bereich("CTX-W001", "ereignis", null, "nicht gelesen", "Zugriff verweigert"));
        Assert.Equal((7, 1), (Anzahl(), Wert()));
        var stand = System().Bereiche["ereignis"];
        Assert.Equal((Bereichsstand.Teilweise, "Zuletzt nicht gelesen: Zugriff verweigert", Beginn(2)), (stand.Status, stand.Grund, stand.Beginn?[..19]));
    }

    [Fact]
    public void Zeitraum_gilt_fuer_alle_Systeme_ab_dem_neusten_Abend()
    {
        Importiere(Abend(1, 3, 0, "CTX-W001", "CTX-W002"));
        Importiere(Abend(2, 4, 0, "CTX-W001", "CTX-W002"));
        Importiere(Abend(12, 5));
        Assert.Equal((12, 7), (Anzahl(), Anzahl("CTX-W002")));
        _akten.SetzeZeitraum(_id, 7, Satz);
        Assert.Equal((5, 0), (Anzahl(), Anzahl("CTX-W002")));
        Assert.Equal(7, _akten.Hole(_id).EreignisTage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void Andere_Zeitraeume_gibt_es_nicht(int tage) => Assert.Equal(400, Assert.Throws<Abgelehnt>(() => _akten.SetzeZeitraum(_id, tage, Satz)).Status);

    [Fact]
    public void Nach_dreissig_Tagen_verschwindet_ein_Abend_ganz()
    {
        Importiere(Abend(1, 3));
        Importiere(Abend(2, 4));
        Importiere(Abend(32, 5));
        Assert.Equal([new DateTime(2026, 12, 2, 20, 0, 0), new DateTime(2027, 1, 1, 20, 0, 0)], _importe.Alle(_id).Select(i => i.Beginn));
        Importiere(Abend(40, 6));
        Assert.Equal(2, _test.Zahl("SELECT COUNT(*) FROM import"));
        Assert.Equal(2, _test.Zahl("SELECT COUNT(*) FROM abend"));
    }

    [Fact]
    public void Zu_alter_Abend_wird_abgelehnt_statt_still_verworfen()
    {
        Importiere(Abend(40, 6));
        Assert.Contains("mehr als 30 Tage", Assert.Throws<Abgelehnt>(() => Importiere(Abend(1, 3))).Message, StringComparison.Ordinal);
        Assert.Equal(1, _test.Zahl("SELECT COUNT(*) FROM import"));
    }

    [Fact]
    public void Entfernen_eines_Abends_nimmt_nur_ihn_weg()
    {
        Importiere(Abend(1, 3));
        Importiere(Abend(2, 4));
        Importiere(Abend(3, 5));
        _importe.Entfernen(_id, _importe.Alle(_id)[1].Id, Satz);
        Assert.Equal(8, Anzahl());
    }

    [Fact]
    public void Kontrolle_mit_Ereignissen_ist_auch_ein_Abend()
    {
        Importiere(Abend(1, 3));
        Importiere(new ZipBauer().Format(4).Modus("Verwaltungsserver").Beginn(Beginn(2)).Rolle("Worker").Bereich("CTX-W001", "ereignis", Ereignis(2, 4)));
        Assert.Equal(7, Anzahl());
        Assert.Equal([false, true], _importe.Alle(_id).Select(i => i.Kontrolle));
    }

    [Fact]
    public void Akte_von_frueher_hat_schon_einen_Abend()
    {
        Importiere(Abend(1, 3));
        _test.Fuehre(TestDatenbank.OhneVerlauf + "PRAGMA user_version = 16");
        _test.Db.Anlegen();
        Assert.Equal(3, Anzahl());
        Importiere(Abend(2, 4));
        Assert.Equal((7, 14), (Anzahl(), _akten.Hole(_id).EreignisTage));
    }

    [Fact]
    public void Weitergabe_nimmt_die_Abende_mit()
    {
        Importiere(Abend(1, 3));
        Importiere(Abend(2, 4));
        _akten.SetzeZeitraum(_id, 30, Satz);
        using var ziel = new TestDatenbank();
        using var datei = new Aktenweitergabe(_test.Db).Ausgeben(_id, "Erfundenes-Passwort-1").Datei;
        var neu = new Aktenweitergabe(ziel.Db).Einlesen(datei, "Erfundenes-Passwort-1", false).Neu!.AkteId;
        Assert.Equal(30, new Aktenablage(ziel.Db).Hole(neu).EreignisTage);
        Assert.Equal(7, Assert.Single(new Importe(ziel.Db).Daten(neu)).Daten["ereignis"].GetProperty("Gruppen")[0].GetProperty("Anzahl").GetInt32());
    }

    [Fact]
    public void Abgeschlossene_Akte_bleibt_beim_Zeitraum()
    {
        Importiere(Abend(1, 3));
        _test.Fuehre("UPDATE akte SET stand='Abgeschlossen'");
        Assert.Equal(409, Assert.Throws<Abgelehnt>(() => _akten.SetzeZeitraum(_id, 7, Satz)).Status);
    }

    [Fact]
    public void Nachgereichter_Stand_gilt_wenn_das_System_zuletzt_nicht_antwortete()
    {
        Importiere(new ZipBauer().Beginn(Beginn(2)).Bereich("CTX-W001", "defender", null, "nicht gelesen", "nicht erreichbar").Bereich("CTX-W001", "ereignis", null, "nicht gelesen", "nicht erreichbar"));
        Importiere(Abend(1, 3, 1), ersetzen: false);
        Assert.Equal((3, 1), (Anzahl(), Wert()));
        Assert.Equal("nicht erreichbar", System().Bereiche["defender"].Versuch?.Grund);
        Assert.Equal(2, _importe.Alle(_id).Count);
    }

    [Fact]
    public void Vom_alten_ZIP_zaehlen_beim_ersetzten_System_nur_die_Ereignisse()
    {
        Importiere(Abend(1, 3, 1, "CTX-W001", "CTX-W002"));
        Importiere(Abend(2, 4));
        Assert.Equal([new("CTX-W001", "Worker", "") { NurEreignisse = true }, new Importsystem("CTX-W002", "Worker", "")], _importe.Alle(_id)[0].Systeme);
    }

    private Ereignistage? Tage() => Ereignistage.Rechne(_akten.Hole(_id).EreignisTage, _importe.Daten(_id), new Bewertungen(_test.Db).Aktuelle(_id)!.Ergebnisse, []);

    [Fact]
    public void Ohne_zweiten_Abend_gibt_es_keinen_Verlauf()
    {
        Importiere(Abend(1, 3));
        Assert.Null(Tage());
    }

    [Fact]
    public void Jeder_Tag_hat_seine_Zahl_und_ein_fehlender_fehlt()
    {
        foreach (var (tag, n) in new[] { (1, 3), (2, 0), (4, 12), (5, 1) }) Importiere(Abend(tag, n));
        var t = Tage()!;
        Assert.Equal((14, 4, 14), (t.Zeitraum, t.Abende, t.Tage.Count));
        Assert.Equal(("2026-11-22", "2026-12-05"), (t.Tage[0], t.Tage[^1]));
        var z = Assert.Single(t.Zeilen);
        Assert.Equal([new("2026-12-01", 3), new("2026-12-04", 12), new KeyValuePair<string, int>("2026-12-05", 1)], z.JeTag);
        Assert.Equal((0, "EVT-001"), (z.OhneTag, z.RegelId));
        // Am 2. gelesen und ruhig, am 3. nicht gelesen
        Assert.Equal(["2026-12-01", "2026-12-02", "2026-12-04", "2026-12-05"], Assert.Single(t.Gelesen).Stunden.Keys);
        Assert.Equal(19, t.Gelesen[0].Stunden["2026-12-02"]);
        Assert.Equal(new(5, "20:00", "01:00"), t.Luecke);
    }
}
