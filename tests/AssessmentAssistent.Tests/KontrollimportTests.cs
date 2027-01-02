using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

/// <summary>Eine Kontrolle liest nur einzelne Bereiche. Alles andere in der Akte muss bleiben.</summary>
public sealed class KontrollimportTests : IDisposable
{
    private const string Erster = "2026-12-01T09:00:00", Spaeter = "2026-12-20T09:00:00";
    private static readonly Regelsatz Satz = new("0.4", [Regel("DEF-001", "defender", "citrix-worker"), Regel("FSL-001", "fslogix", "citrix-worker"), Regel("ADD-001", "ad", "verwaltungsserver")], []);
    private static Regel Regel(string id, string bereich, string ziel) => new(id, "Titel " + id, bereich, [ziel], new([bereich + "/Wert"], Vergleich.Gleich, ["1"]), [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/a", new(2026, 12, 6), false);

    private readonly TestDatenbank _test = new();
    private readonly Importe _importe;
    private readonly Behebungen _behebungen;
    private readonly long _id;

    public KontrollimportTests()
    {
        (_importe, _behebungen) = (new(_test.Db), new(_test.Db));
        _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;
        Importiere(new ZipBauer().Format(3).Modus("Verwaltungsserver").Beginn(Erster)
            .Rolle("Worker").Bereich("CTX-W001", "defender", new { Wert = 0 }).Bereich("CTX-W001", "fslogix", new { Wert = 0 }).Bereich("CTX-W002", "defender", new { Wert = 0 }).Bereich("CTX-W002", "fslogix", new { Wert = 1 })
            .Rolle("Server").Bereich("SRV-V01", "defender", new { Wert = 0 }).Rolle("Verwaltungsserver").Bereich("SRV-V01", "ad", new { Wert = 0 }));
    }

    public void Dispose() => _test.Dispose();

    private Importergebnis Importiere(ZipBauer zip, bool ersetzen = false) => _importe.Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), ersetzen, Satz);
    private static ZipBauer Kontrolle(string beginn = Spaeter) => new ZipBauer().Format(4).Modus("Verwaltungsserver").Beginn(beginn).Rolle("Worker");
    private SystemDaten System(string name, string modus = "Worker") => _importe.Daten(_id).Single(s => s.System == name && s.Modus == modus);
    private int Wert(string name, string bereich, string modus = "Worker") => System(name, modus).Daten[bereich].GetProperty("Wert").GetInt32();
    private string Abgelehnt(ZipBauer zip)
    {
        var vorher = _test.Zahl("SELECT COUNT(*) FROM import");
        var e = Assert.Throws<Abgelehnt>(() => Importiere(zip));
        Assert.Equal((409, vorher), (e.Status, _test.Zahl("SELECT COUNT(*) FROM import")));
        return e.Message;
    }

    [Fact]
    public void Ersetzt_nur_die_gelesenen_Bereiche()
    {
        var e = Importiere(Kontrolle().Bereich("ctx-w001", "defender", new { Wert = 1 }));
        Assert.Equal((1, 0, 0, 0), (e.Bereiche, e.NeueSysteme, e.Ersetzt.Count, e.NichtGelesen.Count));
        Assert.Equal((1, 0, 0, 1), (Wert("CTX-W001", "defender"), Wert("CTX-W001", "fslogix"), Wert("CTX-W002", "defender"), Wert("CTX-W002", "fslogix")));
        Assert.Equal(4, _importe.Daten(_id).Count);
        Assert.Equal(4 + 2, _test.Zahl("SELECT COUNT(*) FROM rohdatei WHERE system_id IS NOT NULL"));
    }

    [Fact]
    public void Jeder_Bereich_behaelt_sein_Datum()
    {
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }));
        var s = System("CTX-W001");
        Assert.StartsWith(Spaeter, s.BeginnVon("defender"), StringComparison.Ordinal);
        Assert.StartsWith(Erster, s.BeginnVon("fslogix"), StringComparison.Ordinal);
        Assert.True(s.ImportiertVon("defender") > s.ImportiertVon("fslogix"));
        Assert.Equal(DateTime.Parse(Erster, global::System.Globalization.CultureInfo.InvariantCulture), new Aktenablage(_test.Db).Hole(_id).DatenVom);
    }

    [Fact]
    public void Nicht_gelesen_laesst_den_alten_Wert_stehen()
    {
        var e = Importiere(Kontrolle().Bereich("CTX-W001", "defender", null, "nicht gelesen", "Antwortet nicht").Bereich("CTX-W002", "defender", new { Wert = 1 }));
        Assert.Equal(["CTX-W001: Antwortet nicht"], e.NichtGelesen);
        var stand = System("CTX-W001").Bereiche["defender"];
        Assert.Equal(["", "Antwortet nicht"], _importe.Alle(_id)[1].Systeme.Select(s => s.Grund).Order(StringComparer.Ordinal));
        Assert.Equal((0, Bereichsstand.Gelesen, "Antwortet nicht"), (Wert("CTX-W001", "defender"), stand.Status, stand.Versuch!.Grund));
        // Gelingt es später, ist der Versuch vergessen
        Importiere(Kontrolle("2026-12-21T09:00:00").Bereich("CTX-W001", "defender", new { Wert = 1 }));
        Assert.Null(System("CTX-W001").Bereiche["defender"].Versuch);
    }

    [Fact]
    public void Unbekanntes_System_wird_ganz_abgelehnt()
    {
        Assert.Contains("FREMD-W01", Abgelehnt(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }).Bereich("FREMD-W01", "defender", new { Wert = 1 })), StringComparison.Ordinal);
        Assert.Contains("CTX-W001", Abgelehnt(Kontrolle().Rolle("Verwaltungsserver").Bereich("CTX-W001", "ad", new { Wert = 1 })), StringComparison.Ordinal);
        Assert.Equal(0, Wert("CTX-W001", "defender"));
    }

    [Fact]
    public void Anderer_Mandant_wird_abgelehnt()
    {
        static ZipBauer Entra(int format, string beginn, string mandant, int wert) => new ZipBauer().Format(format).Modus("EntraId").Beginn(beginn).Rolle("EntraId").Bereich("Mandant", "entra", new { MandantId = mandant, Wert = wert });
        Importiere(Entra(1, Erster, "aaaa", 0));
        Assert.Contains("anderen Mandanten", Abgelehnt(Entra(4, Spaeter, "bbbb", 1)), StringComparison.Ordinal);
        Importiere(Entra(4, Spaeter, "aaaa", 1));
        Assert.Equal(1, Wert("Mandant", "entra", "EntraId"));
    }

    [Fact]
    public void Aelteres_ZIP_ueberschreibt_nichts_Neueres()
    {
        Assert.Contains("neuere Angaben", Abgelehnt(Kontrolle("2026-11-30T09:00:00").Bereich("CTX-W001", "defender", new { Wert = 1 })), StringComparison.Ordinal);
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }));
        Assert.Contains("neuere Angaben", Abgelehnt(Kontrolle("2026-12-10T09:00:00").Bereich("CTX-W001", "defender", new { Wert = 0 })), StringComparison.Ordinal);
    }

    [Fact]
    public void Jede_Rolle_behaelt_ihre_Bereiche()
    {
        Importiere(Kontrolle().Rolle("Server").Bereich("SRV-V01", "defender", new { Wert = 1 }).Rolle("Verwaltungsserver").Bereich("SRV-V01", "ad", new { Wert = 1 }));
        Assert.Equal((1, 1), (Wert("SRV-V01", "defender", "Server"), Wert("SRV-V01", "ad", "Verwaltungsserver")));
        Assert.Equal(["defender"], System("SRV-V01", "Server").Bereiche.Keys);
    }

    [Fact]
    public void Entfernen_der_Kontrolle_laesst_den_Rest()
    {
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }));
        var zeile = _importe.Alle(_id)[1];
        Assert.Equal((true, "CTX-W001"), (zeile.Kontrolle, Assert.Single(zeile.Systeme).Name));
        Assert.False(_importe.Alle(_id)[0].Kontrolle);
        _importe.Entfernen(_id, zeile.Id, Satz);
        Assert.Equal(["defender", "fslogix"], System("CTX-W001").Bereiche.Keys.Order());
        Assert.Equal((0, null), (Wert("CTX-W001", "defender"), System("CTX-W001").Bereiche["defender"].Beginn));
        Assert.Equal(4, _importe.Daten(_id).Count);
        Assert.Equal(0, _test.Zahl("SELECT COUNT(*) FROM bereich_vorher"));
    }

    [Fact]
    public void Entfernen_laesst_Systeme_mit_einem_einzigen_Bereich_stehen()
    {
        Importiere(Kontrolle().Rolle("Server").Bereich("SRV-V01", "defender", new { Wert = 1 }));
        _importe.Entfernen(_id, _importe.Alle(_id)[1].Id, Satz);
        Assert.Equal(0, Wert("SRV-V01", "defender", "Server"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Nach_zwei_Kontrollen_kommt_der_erste_Stand_zurueck(int zuerst)
    {
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }).Bereich("CTX-W002", "defender", new { Wert = 1 }));
        Importiere(Kontrolle("2026-12-21T09:00:00").Bereich("CTX-W001", "defender", new { Wert = 2 }));
        var kontrollen = _importe.Alle(_id).Where(i => i.Kontrolle).ToArray();
        _importe.Entfernen(_id, kontrollen[zuerst].Id, Satz);
        Assert.Equal(zuerst == 0 ? (2, 0) : (0, 1), (Wert("CTX-W001", "defender"), Wert("CTX-W002", "defender")));
        _importe.Entfernen(_id, kontrollen[1 - zuerst].Id, Satz);
        Assert.Equal((0, 0), (Wert("CTX-W001", "defender"), Wert("CTX-W002", "defender")));
        Assert.False(Assert.Single(_importe.Alle(_id)).Kontrolle);
    }

    /// <summary>Kontrollen bis App 0.1.18 merkten sich den ersten Stand nicht.</summary>
    [Fact]
    public void Ohne_gemerkten_Stand_bleibt_das_System_als_nicht_gelesen()
    {
        Importiere(Kontrolle().Rolle("Server").Bereich("SRV-V01", "defender", new { Wert = 1 }));
        _test.Fuehre("DELETE FROM bereich_vorher");
        _importe.Entfernen(_id, _importe.Alle(_id)[1].Id, Satz);
        var stand = System("SRV-V01", "Server").Bereiche["defender"];
        Assert.Equal((Bereichsstand.NichtGelesen, "Die Kontrolle mit diesen Angaben wurde entfernt"), (stand.Status, stand.Grund));
    }

    [Fact]
    public void Volles_Lesen_danach_raeumt_die_Kontrolle_weg()
    {
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }));
        Importiere(new ZipBauer().Beginn("2026-12-22T09:00:00").Bereich("CTX-W001", "defender", new { Wert = 1 }).Bereich("CTX-W001", "fslogix", new { Wert = 1 }), ersetzen: true);
        Assert.Equal(2, _importe.Alle(_id).Count);
        Assert.Null(System("CTX-W001").Bereiche["defender"].Beginn);
    }

    [Fact]
    public void Volles_ZIP_vor_der_Kontrolle_ersetzt_sie_nicht()
    {
        ZipBauer Zip(string beginn) => new ZipBauer().Beginn(beginn).Bereich("CTX-W001", "defender", new { Wert = 0 });
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }));
        Assert.Contains("neuere Angaben", Assert.Throws<Abgelehnt>(() => Importiere(Zip("2026-12-10T09:00:00"))).Message, StringComparison.Ordinal);
        Assert.Equal(["CTX-W001 (danach ohne fslogix)"], Assert.Throws<Abgelehnt>(() => Importiere(Zip("2026-12-22T09:00:00"))).Ersetzt);
    }

    [Fact]
    public void Verschwindet_der_erste_Import_verschwindet_auch_die_Kontrolle()
    {
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }));
        _importe.Entfernen(_id, _importe.Alle(_id)[0].Id, Satz);
        Assert.Equal((0, 0), (_test.Zahl("SELECT COUNT(*) FROM import"), _test.Zahl("SELECT COUNT(*) FROM rohdatei")));
    }

    [Fact]
    public void Weitergabe_behaelt_das_Datum_je_Bereich()
    {
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }).Bereich("CTX-W002", "defender", null, "nicht gelesen", "Antwortet nicht"));
        var weitergabe = new Weitergabe.Aktenweitergabe(_test.Db);
        const string passwort = "ein langes Kennwort 2026";
        using var datei = weitergabe.Ausgeben(_id, passwort).Datei;
        var neu = weitergabe.Einlesen(datei, passwort, ersetzen: true).Neu!.AkteId;
        var systeme = _importe.Daten(neu);
        Assert.StartsWith(Spaeter, systeme.Single(s => s.System == "CTX-W001").BeginnVon("defender"), StringComparison.Ordinal);
        Assert.Equal("Antwortet nicht", systeme.Single(s => s.System == "CTX-W002").Bereiche["defender"].Versuch!.Grund);
        // Auch dort lässt sich die Kontrolle wieder entfernen
        _importe.Entfernen(neu, _importe.Alle(neu)[1].Id, Satz);
        Assert.Equal(0, _importe.Daten(neu).Single(s => s.System == "CTX-W001").Daten["defender"].GetProperty("Wert").GetInt32());
    }

    private Kontrolle? Rechne(string regel) => Akten.Kontrolle.Rechne(_behebungen.Hole(_id, regel), new Bewertungen(_test.Db).Aktuelle(_id)!.Ergebnisse.Single(e => e.Regel.Id == regel), _importe.Daten(_id), [], new(), TimeZoneInfo.Utc);

    private void Behebe(string regel)
    {
        _behebungen.Setze(_id, regel, "tun", true, behebt: true);
        _test.Fuehre("UPDATE behebung_schritt SET am='2026-12-10T12:00:00.0000000Z'");
    }

    [Fact]
    public void Kontrolle_zaehlt_nur_den_Bereich_der_Regel()
    {
        Behebe("DEF-001");
        Behebe("FSL-001");
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 1 }).Bereich("CTX-W002", "defender", new { Wert = 1 }));
        Assert.Equal(Kontrollstand.Behoben, Rechne("DEF-001")!.Stand);
        Assert.Null(Rechne("FSL-001"));
    }

    [Fact]
    public void Gescheiterter_Versuch_heisst_nicht_pruefbar()
    {
        Behebe("DEF-001");
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", null, "nicht gelesen", "Antwortet nicht").Bereich("CTX-W002", "defender", new { Wert = 1 }));
        var k = Rechne("DEF-001")!;
        Assert.Equal((Kontrollstand.NichtPruefbar, "Antwortet nicht"), (k.Stand, k.Systeme.Single(s => s.System == "CTX-W001").Grund));
        Assert.Equal(Kontrollstand.Behoben, k.Systeme.Single(s => s.System == "CTX-W002").Stand);
    }

    [Fact]
    public void Erstes_Haekchen_merkt_sich_das_Datum_des_Bereichs()
    {
        Importiere(Kontrolle().Bereich("CTX-W001", "defender", new { Wert = 0 }));
        _behebungen.Setze(_id, "DEF-001", "tun", true, behebt: true);
        Assert.Equal([20, 1], _behebungen.Hole(_id, "DEF-001")!.Vorher.OrderBy(v => v.System).Select(v => v.Gelesen.Day));
    }

    [Fact]
    public void Jede_Regel_nennt_Bereiche_des_Sammlers()
    {
        string[] bekannt = ["defender", "fslogix", "version", "zustand", "teams-edge", "verbindung", "ereignis", "ad", "entra", "entra-rollen", "entra-anwendungen", "absicherung", "citrix"]; // «citrix» steht nie in einem Auftrag für die Kontrolle, siehe Kontrollauftrag
        var regeln = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln")).Regeln;
        Assert.All(regeln, r => Assert.True(Regelbereiche.Eigene(r).Count > 0 && Regelbereiche.Alle(r).All(bekannt.Contains), r.Id + ": " + string.Join(", ", Regelbereiche.Alle(r))));
        Assert.Equal(["entra", "entra-rollen"], Regelbereiche.Alle(regeln.Single(r => r.Id == "ENT-006")));
        Assert.Equal(["ereignis", "version"], Regelbereiche.Alle(regeln.Single(r => r.Id == "EVT-001")));
    }
}
