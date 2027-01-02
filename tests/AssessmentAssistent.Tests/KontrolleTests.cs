using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;
using K = AssessmentAssistent.Akten.Kontrollstand;

namespace AssessmentAssistent.Tests;

public sealed class KontrolleTests : IDisposable
{
    private const string R = "DEF-001", E = "EVT-900", Absturz = "EVT-901";
    private static Regel Einstellung(string soll) => new(R, "Titel", "defender", ["citrix-worker"], new(["defender/Wert"], Vergleich.Gleich, [soll]), [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/a", new(2026, 12, 6), false);
    private static Regel Ereignis(string id, int nr, bool abEinem) => new(id, "Titel", "ereignis", ["citrix-worker"], null, [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/a", new(2026, 12, 6), true,
        new([new("Dienst", nr)], abEinem, Zaehlweise.Summe, null));
    private static readonly Regelsatz Satz = new("0.4", [Einstellung("1"), Ereignis(E, 7, true), Ereignis(Absturz, 8, false)], []);

    /// <summary>Der letzte Schritt zum Beheben, in UTC. In Zürich ist es eine Stunde später: 13 Uhr.</summary>
    private const string Behoben = "2026-12-10T12:00:00.0000000Z";
    private static readonly TimeZoneInfo Zuerich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    private readonly TestDatenbank _test = new();
    private readonly Behebungen _b;
    private readonly Importe _importe;
    private readonly long _id;

    public KontrolleTests()
    {
        (_b, _importe) = (new(_test.Db), new(_test.Db));
        _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;
        Importiere("2026-12-09T09:00:00", "2026-12-09T10:00:00", new Bild("CTX-W001", 0, ["2026-12-08T07:00:00"]), new Bild("CTX-W002", 5, ["2026-12-08T08:00:00"]), new Bild("CTX-W003", 1, []));
        foreach (var regel in new[] { R, E, Absturz }.Where(r => new Bearbeitungen(_test.Db).Befunde(_id).Single(b => b.Ergebnis.Regel.Id == r).Offen)) _b.Setze(_id, regel, "tun", true, behebt: true);
        _test.Fuehre($"UPDATE behebung_schritt SET am='{Behoben}'");
    }

    public void Dispose() => _test.Dispose();

    private sealed record Bild(string Name, int? Wert, string[] Zeiten, double Tage = 14, string Programm = "", bool Lesbar = true, bool SeitStart = false, int Nr = 7, string? Start = null);

    private void Importiere(string beginn, string importiert, params Bild[] systeme) => Importiere(Satz, beginn, importiert, systeme);

    private void Importiere(Regelsatz satz, string beginn, string importiert, params Bild[] systeme)
    {
        var zip = systeme.Aggregate(new ZipBauer().Modus("Worker").Beginn(beginn), (b, s) => (s.Wert is { } w ? b.Bereich(s.Name, "defender", new { Wert = w }) : b.Bereich(s.Name, "defender", new { Anderes = 1 }))
            .Bereich(s.Name, "ereignis", new
            {
                TageGewaehlt = 14, LetzterStart = s.Start ?? "2026-11-24T03:10:00", Protokolle = new[] { new { Name = "Application", s.Lesbar, Grund = "", AeltesterEintrag = "2026-11-01T00:00:00", TageGelesen = s.Tage, s.SeitStart } },
                Quellen = new[] { new { Quelle = "Dienst", Protokoll = "Application", Ids = new[] { 7, 8 }, Gelesen = s.Lesbar, Grund = s.Lesbar ? "" : "Kein Zugriff" } },
                Gruppen = s.Zeiten.Length == 0 ? [] : new object[] { new { Quelle = "Dienst", Id = s.Nr, s.Programm, Anzahl = s.Zeiten.Length, Erste = s.Zeiten.Min(), Letzte = s.Zeiten.Max(), Zeitpunkte = s.Zeiten } }, Weitere = Array.Empty<object>(),
            }));
        _importe.Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true, satz);
        _test.Fuehre($"UPDATE import SET importiert='{importiert}.0000000Z' WHERE id=(SELECT MAX(id) FROM import)");
    }

    private Kontrolle? Rechne(string regel = R, Schwellen? schwellen = null) => Kontrolle.Rechne(_b.Hole(_id, regel), new Bewertungen(_test.Db).Aktuelle(_id)!.Ergebnisse.SingleOrDefault(e => e.Regel.Id == regel),
        _importe.Daten(_id), Satz.Ausnahmen, schwellen ?? new(MindestensTage: 7), Zuerich);

    private static Bild Gut(string name, params string[] zeiten) => new(name, 1, zeiten);
    private const string Spaeter = "2026-12-20T09:00:00", SpaeterImport = "2026-12-20T10:00:00";

    [Fact]
    public void Ohne_neues_Lesen_keine_Kontrolle()
    {
        Assert.Null(Rechne());
        Assert.Null(Rechne(E));
        Assert.Null(Kontrolle.Rechne(null, null, [], [], new(), Zuerich));
    }

    /// <summary>Entfernt ist auch behoben. Bei einer Einstellung heisst «nicht anwendbar» weiter «nicht prüfbar».</summary>
    [Theory]
    [InlineData(true, K.Behoben)]
    [InlineData(false, K.NichtPruefbar)]
    public void Entferntes_Programm_ist_behoben(bool programm, K stand)
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), Gut("CTX-W002"), Gut("CTX-W003"));
        var e = new Bewertungen(_test.Db).Aktuelle(_id)!.Ergebnisse.Single(x => x.Regel.Id == R);
        e = e with { Regel = e.Regel with { Programm = programm ? new("Beispiel", 30) : null }, Einzeln = [.. e.Einzeln.Select(x => x with { Status = Status.NichtAnwendbar, Gelesen = "", Grund = "Nicht installiert" })] };
        var k = Kontrolle.Rechne(_b.Hole(_id, R)! with { Behoben = null }, e, _importe.Daten(_id), Satz.Ausnahmen, new(), Zuerich)!;
        Assert.Equal(stand, k.Stand);
        Assert.All(k.Systeme, z => Assert.Equal(programm ? ("Nicht installiert", "") : ("", "Nicht installiert"), (z.Nachher, z.Grund)));
    }

    [Fact]
    public void Ohne_behebendes_Haekchen_keine_Kontrolle()
    {
        _test.Fuehre("UPDATE behebung_schritt SET behebt=0");
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), Gut("CTX-W002"));
        Assert.Null(Rechne());
    }

    [Fact]
    public void Alle_neu_gelesen_und_gut()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), Gut("CTX-W002"));
        var k = Rechne()!;
        Assert.Equal((K.Behoben, true, false, new DateTime(2026, 12, 20, 9, 0, 0)), (k.Stand, k.Weg, k.RegelGeaendert, k.Gelesen));
        Assert.Equal([("CTX-W001", "0", "1", K.Behoben), ("CTX-W002", "5", "1", K.Behoben)], k.Systeme.Select(z => (z.System, z.Vorher, z.Nachher, z.Stand)));
    }

    [Theory]
    [InlineData("2026-12-10T12:30:00", "2026-12-20T10:00:00", false)] // vor dem Beheben gelesen, danach importiert: In Zürich war es 13 Uhr
    [InlineData("2026-12-10T13:30:00", "2026-12-20T10:00:00", true)]
    [InlineData("2026-12-10T13:30:00", "2026-12-10T11:59:00", false)] // Uhr des Systems geht vor
    public void Neu_heisst_danach_gelesen_und_danach_importiert(string beginn, string importiert, bool neu)
    {
        Importiere(beginn, importiert, Gut("CTX-W001"), Gut("CTX-W002"));
        Assert.Equal(neu, Rechne() is not null);
    }

    [Fact]
    public void Eines_besteht_noch()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), new Bild("CTX-W002", 5, []));
        Assert.Equal((K.BestehtNoch, "Behoben,BestehtNoch"), (Rechne()!.Stand, string.Join(',', Rechne()!.Systeme.Select(z => z.Stand))));
    }

    [Fact]
    public void Eines_fehlt_im_neuen_ZIP()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"));
        var k = Rechne()!;
        Assert.Equal((K.NichtNeuGelesen, "", null), (k.Stand, k.Systeme[1].Nachher, k.Systeme[1].NachherGelesen));
    }

    [Fact]
    public void Eines_laesst_sich_nicht_pruefen()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), new Bild("CTX-W002", null, []));
        var k = Rechne()!;
        Assert.Equal(K.NichtPruefbar, k.Stand);
        Assert.NotEmpty(k.Systeme[1].Grund);
    }

    [Fact]
    public void Neues_System_weicht_ab()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), Gut("CTX-W002"), new Bild("CTX-W009", 9, []));
        var k = Rechne()!;
        Assert.Equal((K.BestehtNoch, "CTX-W009", "", null, "9"), (k.Stand, k.Systeme[2].System, k.Systeme[2].Vorher, k.Systeme[2].VorherGelesen, k.Systeme[2].Nachher));
    }

    [Fact]
    public void Geaenderte_Regel_steht_dabei()
    {
        Importiere(Satz with { Regeln = [Einstellung("1") with { Titel = "Neuer Titel" }, .. Satz.Regeln.Skip(1)] }, Spaeter, SpaeterImport, Gut("CTX-W001"), Gut("CTX-W002"));
        Assert.False(Rechne()!.RegelGeaendert);
        Importiere(Satz with { Regeln = [Einstellung("0"), .. Satz.Regeln.Skip(1)] }, Spaeter, SpaeterImport, Gut("CTX-W001"));
        Assert.True(Rechne()!.RegelGeaendert);
    }

    [Fact]
    public void Wieder_aufgetreten_nach_neuem_ZIP()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), Gut("CTX-W002"));
        // «importiert» setzt der Test erst nach der Bewertung. Die nächste merkt es sich
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        Assert.NotNull(_b.Hole(_id, R)!.Behoben);
        Importiere("2026-12-21T09:00:00", "2026-12-21T10:00:00", new Bild("CTX-W001", 3, []));
        Assert.Equal(K.WiederAufgetreten, Rechne()!.Stand);
        _b.Setze(_id, R, "noch-einmal", true, behebt: true);
        Assert.Null(Rechne());
    }

    [Fact]
    public void Aelteres_ZIP_aendert_den_Stand_nicht()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), Gut("CTX-W002"));
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        Assert.NotNull(_b.Hole(_id, R)!.Behoben);
        Importiere("2026-12-01T09:00:00", "2026-12-21T10:00:00", new Bild("CTX-W001", 0, []));
        Assert.Equal((K.Behoben, true), (Rechne()!.Stand, _b.Hole(_id, R)!.Behoben is not null));
    }

    [Fact]
    public void Entfernen_loescht_behoben()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"));
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W002"));
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        Assert.NotNull(_b.Hole(_id, R)!.Behoben);
        _importe.Entfernen(_id, _importe.Alle(_id).Max(i => i.Id), Satz);
        Assert.Null(_b.Hole(_id, R)!.Behoben);
        Assert.Equal(K.NichtNeuGelesen, Rechne()!.Stand);
    }

    [Fact]
    public void Ereignis_nicht_mehr_aufgetreten_auch_wenn_alte_noch_im_Protokoll_stehen()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001", "2026-12-08T07:00:00"), Gut("CTX-W002"));
        var k = Rechne(E)!;
        Assert.Equal((K.NichtMehrAufgetreten, 9.8, 7), (k.Stand, k.Tage, k.Noetig));
        Assert.Equal([("1", "0"), ("1", "0")], k.Systeme.Select(z => (z.Vorher, z.Nachher)));
    }

    [Fact]
    public void Ereignis_tritt_weiter_auf()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001", "2026-12-08T07:00:00", "2026-12-10T13:05:00", "2026-12-12T07:00:00"), Gut("CTX-W002"));
        var k = Rechne(E)!;
        Assert.Equal((K.TrittWeiterAuf, "2", K.NichtMehrAufgetreten), (k.Stand, k.Systeme[0].Nachher, k.Systeme[1].Stand));
    }

    [Fact]
    public void Ereignis_auf_einem_neuen_System()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), Gut("CTX-W002"), Gut("CTX-W008", "2026-12-01T07:00:00"), Gut("CTX-W009", "2026-12-12T07:00:00"));
        var k = Rechne(E)!;
        Assert.Equal((K.TrittWeiterAuf, "CTX-W001,CTX-W002,CTX-W009"), (k.Stand, string.Join(',', k.Systeme.Select(z => z.System))));
    }

    [Theory]
    [InlineData("2026-12-13T09:00:00", 14, 7, K.ZuFrueh)]
    [InlineData("2026-12-17T14:00:00", 14, 7, K.NichtMehrAufgetreten)]
    [InlineData("2026-12-20T09:00:00", 3, 7, K.ZuFrueh)] // Das Protokoll reicht nicht so weit zurück
    [InlineData("2026-12-11T09:00:00", 14, null, K.ZuFrueh)]
    [InlineData("2026-12-11T14:00:00", 14, null, K.NichtMehrAufgetreten)]
    public void Genug_Tage_gelesen(string beginn, double tage, int? noetig, K erwartet)
    {
        Importiere(beginn, SpaeterImport, new Bild("CTX-W001", 1, [], tage), Gut("CTX-W002"));
        Assert.Equal(erwartet, Rechne(E, new(MindestensTage: noetig))!.Stand);
    }

    [Fact]
    public void Tage_seit_dem_Neustart_zaehlen_zusammen()
    {
        Importiere(Spaeter, SpaeterImport, new Bild("CTX-W001", 1, [], 4, SeitStart: true), new Bild("CTX-W002", 1, [], 3, SeitStart: true));
        Assert.Equal((K.NichtMehrAufgetreten, 7), (Rechne(E)!.Stand, Rechne(E)!.Tage));
    }

    [Fact]
    public void Protokoll_nicht_lesbar()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), new Bild("CTX-W002", 1, [], Lesbar: false));
        Assert.Equal((K.NichtPruefbar, "Kein Zugriff"), (Rechne(E)!.Stand, Rechne(E)!.Systeme[1].Grund));
    }

    [Fact]
    public void Was_auftrat_gilt_auch_wenn_nicht_alles_lesbar_war()
    {
        Importiere(Spaeter, SpaeterImport, Gut("CTX-W001"), new Bild("CTX-W002", 1, ["2026-12-12T07:00:00"], Lesbar: false));
        Assert.Equal((K.TrittWeiterAuf, "1"), (Rechne(E)!.Stand, Rechne(E)!.Systeme[1].Nachher));
    }

    [Fact]
    public void Einzelner_Absturz_eines_anderen_Programms_zaehlt_nicht()
    {
        string[] viele = [.. Enumerable.Range(1, 12).Select(i => $"2026-12-08T{i:00}:00:00")];
        Importiere("2026-12-09T09:00:00", "2026-12-09T10:00:00", new Bild("CTX-W001", 1, viele, Programm: "app.exe", Nr: 8));
        _b.Setze(_id, Absturz, "tun", true, behebt: true);
        _test.Fuehre($"UPDATE behebung_schritt SET am='{Behoben}'");
        Importiere(Spaeter, SpaeterImport, new Bild("CTX-W001", 1, ["2026-12-15T07:00:00"], Programm: "anderes.exe", Nr: 8));
        var k = Rechne(Absturz)!;
        Assert.Equal((K.NichtMehrAuffaellig, true, "12", "1"), (k.Stand, k.Weg, k.Systeme[0].Vorher, k.Systeme[0].Nachher)); // Aufgetreten ist noch eines, das soll dastehen
    }
}
