using System.Globalization;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class BerichtsinhaltTests : IDisposable
{
    private static readonly Listen Mitgeliefert = Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen"));
    private readonly TestDatenbank _test = new();
    private readonly Bearbeitungen _b;
    private readonly long _id;
    private int _tag;

    private static Regel Regel(int nr, Schwere schwere, string quelle) => new($"DEF-00{nr}", $"Titel {nr}", "defender", ["citrix-worker"], new([$"defender/R{nr}"], Vergleich.Gleich, ["1", "2"]), [], null,
        schwere, $"Grund {nr}.", $"Schritt {nr}.", quelle, new(2026, 12, 6), false);

    private static readonly Regel Absturz = new("EVT-001", "Programm stürzt ab", "ereignis", ["citrix-worker"], null, [], null, Schwere.Hoch, "Weil.", "Tun.",
        "https://example.com/d", new(2026, 12, 26), false, new([new("Application Error", 1000)], false, Zaehlweise.Summe, null));
    private static readonly Regel Haenger = Absturz with { Id = "EVT-002", Titel = "Programm hängt", Ereignis = new([new("Application Hang", 1002)], true, Zaehlweise.Summe, null) };

    private static readonly Regelsatz Satz = new("0.3", [Regel(1, Schwere.Tief, "https://example.com/a"), Regel(2, Schwere.Hoch, "https://example.com/b"), Regel(3, Schwere.Mittel, "https://example.com/a"),
        Regel(4, Schwere.Mittel, "https://example.com/c"), Absturz], []);

    public BerichtsinhaltTests()
    {
        _b = new(_test.Db);
        _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;
    }

    public void Dispose() => _test.Dispose();

    private double _tageGelesen = 9;
    private object Ereignisse => new
    {
        TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00",
        Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-11-03T08:00:00", TageGelesen = _tageGelesen } },
        Quellen = new[] { new { Quelle = "Application Error", Protokoll = "Application", Ids = new[] { 1000 }, Gelesen = true, Grund = "" }, new { Quelle = "Application Hang", Protokoll = "Application", Ids = new[] { 1002 }, Gelesen = true, Grund = "" } },
        Gruppen = new[] { new { Quelle = "Application Error", Id = 1000, Stufe = "Fehler", Programm = "OUTLOOK.EXE", Modul = "beispiel-addin.dll", Code = "", Textklasse = "", Anzahl = 12 },
            new { Quelle = "Application Hang", Id = 1002, Stufe = "Fehler", Programm = "OUTLOOK.EXE", Modul = "", Code = "", Textklasse = "", Anzahl = 11 } },
        Weitere = new[] { new { Quelle = "Beispiel-Dienst", Id = 7, Protokoll = "System", Stufe = "Warnung", Anzahl = 3 } },
    };

    private void Bewerte(object? defender = null, Regelsatz? satz = null)
    {
        var zip = new ZipBauer().Beginn($"2026-12-{++_tag:00}T09:00:00").Bereich("CTX-W001", "defender", defender ?? new { R1 = 0, R2 = 0, R3 = 0 })
            .Bereich("CTX-W002", "defender", new { R1 = 1, R2 = 0, R3 = 1 }).Bereich("CTX-W002", "fslogix", null, "nicht gelesen", "FSLogix fehlt").Bereich("CTX-W001", "ereignis", Ereignisse).Bauen();
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip)), true);
        new Bewertungen(_test.Db).Bewerten(_id, satz ?? Satz);
    }

    private Berichtsinhalt Sammle(Berichtsart art = Berichtsart.Voll) => new Berichtssammler(_test.Db, new KiHinweise(_test.Db, Satz, null!, new(), null!), Mitgeliefert).Sammle(_id, art);

    /// <summary>«Trifft nicht zu» allein wäre falsch: Das Ereignis kam vor, zählt aber laut Hersteller nicht.</summary>
    [Fact]
    public void Weggelassene_Ereignisse_stehen_mit_dem_Grund_im_Bericht()
    {
        var satz = Satz with { Ausnahmen = [new("AUS-001", new("Application Error", 1000), null, null, null, "https://example.com/h", new(2026, 12, 26))] };
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(new ZipBauer().Beginn("2026-12-26T09:00:00").Bereich("CTX-W001", "ereignis", Ereignisse).Bauen())), true, satz);
        Assert.Equal("12-mal auf 1 Worker, laut Hersteller harmlos", Sammle().Bereiche.SelectMany(b => b.Erfuellt).Single(z => z.RegelId == "EVT-001").Grund);
    }

    /// <summary>PDF und Word sagen «aus» statt 0, wie die Oberfläche.</summary>
    [Fact]
    public void Gelesen_und_Vorgabe_stehen_in_Worten()
    {
        Bewerte(satz: Satz with { Regeln = [.. Satz.Regeln.Select(r => r.Id == "DEF-002" ? r with { Anzeige = new("Beispielschutz", new Dictionary<string, string> { ["0"] = "aus", ["1"] = "ein", ["2"] = "ein (Advanced)" }) } : r)] });
        Assert.Equal(("aus", "ein oder ein (Advanced)"), (Befund("DEF-002").Gelesen, Befund("DEF-002").Vorgabe));
        Assert.Equal("1 oder 2", Befund("DEF-003").Vorgabe);
    }

    /// <summary>Stürzt nur Outlook ab, sagen das App, Bericht und Präsentation gleich.</summary>
    [Fact]
    public void Abstuerze_von_Outlook_heissen_ueberall_so()
    {
        Bewerte();
        Assert.Equal("Outlook stürzt ab", Befund("EVT-001").Titel);
        Assert.Equal("Outlook stürzt ab", Sammle().Stabilitaet!.Oben[0].Text);
        _b.Speichern(_id, "EVT-001", "Outlook stürzt ab", null, null);
        Assert.False(_b.Befunde(_id).Single(b => b.Ergebnis.Regel.Id == "EVT-001").Bearbeitet);
        _b.Speichern(_id, "EVT-001", "Eigener Titel", null, null);
        Assert.Equal("Eigener Titel", Befund("EVT-001").Titel);
    }

    private Berichtsbefund Befund(string id) => Sammle().Bereiche.SelectMany(b => b.Abweichungen).Single(b => b.RegelId == id);

    private void Hinweis(string quelle, int id, bool uebernommen)
    {
        _test.Db.Schreiben(v => KiHinweise.Speichern(v, _id, new(quelle, id), new KiAntwort("Ursache " + quelle, "Empfehlung", "Claude Opus 5.6")));
        if (uebernommen) _test.Fuehre($"UPDATE ki_hinweis SET uebernommen=1 WHERE quelle='{quelle}'");
    }

    private static void Abgelehnt(string meldung, Action a)
    {
        var e = Assert.Throws<Abgelehnt>(a);
        Assert.Equal((409, meldung), (e.Status, e.Message));
    }

    [Fact]
    public void Bereiche_und_Befunde_sind_geordnet()
    {
        Bewerte();
        var i = Sammle();
        Assert.Equal(["Defender", "FSLogix", "Versionen", "Ereignisse", "Active Directory", "Entra ID"], i.Bereiche.Select(b => b.Name));
        Assert.Equal(["DEF-002", "DEF-003", "DEF-001"], i.Bereiche[0].Abweichungen.Select(b => b.RegelId));
        Assert.Equal(["2 Worker", "nicht gelesen", "nicht gelesen", "1 Worker", "nicht gelesen", "nicht gelesen"], i.Bereiche.Select(b => b.Umfang));
        Assert.Equal("Titel 4", Assert.Single(i.Bereiche[0].NichtPruefbar).Titel);
        Assert.StartsWith("2 Systeme nicht prüfbar: ", i.Bereiche[0].NichtPruefbar[0].Grund);
        Assert.Equal(("0.3", new Zahlen(2, 1, 1, 1, 0, 0), 1, 9d), (i.Regelstand, i.Zahlen, i.Stabilitaet!.Worker, i.Stabilitaet.KuerzesteTage));
    }

    [Fact]
    public void Andere_Warnfrist_macht_keinen_Bericht_veraltet()
    {
        Bewerte();
        var vorher = Sammle().Pruefsumme();
        new Einstellungen(_test.Db).Speichern(new(WarnfristTage: 90));
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        Assert.Equal((90, vorher), (Sammle().Schwellen.WarnfristTage, Sammle().Pruefsumme()));
        new Einstellungen(_test.Db).Speichern(new(MindestensAnzahl: 11, WarnfristTage: 90));
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        Assert.NotEqual(vorher, Sammle().Pruefsumme());
    }

    [Fact]
    public void Befund_nennt_Wert_Vorgabe_und_Systeme()
    {
        Bewerte();
        var b = Befund("DEF-001");
        Assert.Equal(("1 oder 2", false, 1, 2), (b.Vorgabe, b.Erfahrungswert, b.Betroffen, b.Geprueft));
        Assert.Equal(["CTX-W001"], b.Systeme);
        Assert.Equal(("Ab 3 Workern oder 10-mal", true), (Befund("EVT-001").Vorgabe, Befund("EVT-001").Erfahrungswert));
    }

    private void MitServern()
    {
        Bewerte();
        var zip = new ZipBauer().Format(2).Modus("Verwaltungsserver").Beginn("2026-12-26T09:30:00").Rolle("Server")
            .Bereich("FILES01", "defender", new { R1 = 0, R2 = 1, R3 = 1 }).Bereich("PRINT01", "defender", new { R1 = 1, R2 = 1, R3 = 1 })
            .Bereich("PRINT01", "version", Umgebungsmuster2016).Bauen();
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip)), true);
        new Bewertungen(_test.Db).Bewerten(_id, Satz with { Regeln = [.. Satz.Regeln.Select(r => r.Bereich == "defender" ? r with { GiltFuer = ["citrix-worker", "server"] } : r)] });
    }

    private static readonly object Umgebungsmuster2016 = new { Windows = new { ProductName = "Windows Server 2016 Standard", Build = "10.0.14393.1", InstallationType = "Server" }, Office = new { }, Programme = Array.Empty<object>() };

    [Fact]
    public void Voller_Bericht_nennt_Worker_und_Server_getrennt()
    {
        MitServern();
        Assert.Equal("1 Worker (CTX-W001), 1 Server (FILES01) von 4 geprüften Systemen", Berichtstexte.Betroffen(Befund("DEF-001")));
        Assert.Null(Berichtstexte.Systeme(Befund("DEF-001")));
        Assert.Equal("2 Worker (CTX-W001, CTX-W002) von 4 geprüften Systemen", Berichtstexte.Betroffen(Befund("DEF-002")));
        Assert.Equal("4 Systeme", Sammle().Bereiche[0].Umfang);
        Assert.DoesNotContain("FILES01", JsonSerializer.Serialize(Sammle().Bereiche[3]));
    }

    [Fact]
    public void Tabelle_zum_Support_Ende_heisst_mit_Servern_Systeme()
    {
        MitServern();
        var teil = Sammle().Auswertungen!.Single(t => t.Titel == "Support-Ende");
        Assert.Equal(["Produkt", "Systeme", "Termin", "Stand", "Quelle"], teil.Spalten);
        Assert.Equal("1 (PRINT01)", teil.Zeilen.Single(z => z[0].StartsWith("Windows Server 2016", StringComparison.Ordinal))[1]);
    }

    private static Regel AdRegel(string id, string pfad) => new(id, "Titel " + id, "ad", ["verwaltungsserver"], new([$"ad/{pfad}/Anzahl"], Vergleich.Gleich, ["0"]), [], null,
        Schwere.Hoch, "Weil.", "Tun.", "https://example.com/ad", new(2026, 12, 26), false, Einzelheiten: $"ad/{pfad}/Namen");

    private static readonly Regelsatz MitAd = Satz with { Regeln = [.. Satz.Regeln, AdRegel("AD-010", "Konten/Spn"), AdRegel("AD-012", "Konten/Unbenutzt")] };

    private static string[] Konten(int n) => [.. Enumerable.Range(1, n).Select(i => $"konto{i:000}")];

    private void BewerteMitAd(int anzahl, string[] namen, string status = "gelesen")
    {
        var zip = new ZipBauer().Modus("Verwaltungsserver").Beginn("2026-12-26T09:30:00")
            .Bereich("MGMT-01", "ad", status == "nicht gelesen" ? null : new { Domaene = "muster.example", Konten = new { Spn = new { Anzahl = anzahl, Namen = namen }, Unbenutzt = new { Anzahl = 0, Namen = Array.Empty<string>() } } }, status, status == "gelesen" ? "" : "Bitte mit einem Konto der Domäne starten").Bauen();
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip)), true);
        Bewerte(satz: MitAd);
    }

    [Fact]
    public void Voller_Bericht_nennt_die_Konten()
    {
        BewerteMitAd(2, ["svc-sql", "a.beispiel\u0007"]);
        Assert.Equal(["a.beispiel", "svc-sql"], Befund("AD-010").Einzelheiten!);
        Assert.Equal("a.beispiel, svc-sql", Berichtstexte.Namen(Befund("AD-010")));
        Assert.DoesNotContain("Einzelheiten", JsonSerializer.Serialize(Befund("DEF-001"))); // Sonst gälten alle früher erstellten Berichte als veraltet
    }

    [Fact]
    public void Eine_Seite_nennt_keine_Kontonamen()
    {
        BewerteMitAd(2, ["a.beispiel", "svc-sql"]);
        _b.Waehlen(_id, ["AD-010"]);
        var seite = Sammle(Berichtsart.EineSeite);
        Assert.Equal("2", Assert.Single(seite.Gewaehlt).Gelesen);
        Assert.DoesNotContain("beispiel", JsonSerializer.Serialize(seite));
        Assert.Contains("beispiel", JsonSerializer.Serialize(Sammle()));
    }

    [Theory]
    [InlineData(50, 50, 50, 0)]
    [InlineData(62, 62, 50, 12)]
    [InlineData(1200, 500, 50, 1150)] // Der Sammler kürzt die Namen auf 500, die Zahl stimmt trotzdem
    public void Lange_Listen_sind_gekuerzt_und_nennen_die_volle_Anzahl(int anzahl, int imZip, int genannt, int weitere)
    {
        BewerteMitAd(anzahl, Konten(imZip));
        var b = Befund("AD-010");
        Assert.Equal((genannt, weitere), (b.Einzelheiten!.Count, b.WeitereEinzelheiten));
        if (weitere > 0) Assert.EndsWith($"konto050 und {weitere} weitere", Berichtstexte.Namen(b));
        else Assert.EndsWith("konto050", Berichtstexte.Namen(b));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fehlendes_Active_Directory_ist_ein_Satz(bool gescheitert)
    {
        if (gescheitert) BewerteMitAd(0, [], "nicht gelesen"); else Bewerte(satz: MitAd);
        var bereich = Sammle().Bereiche.Single(b => b.Name == "Active Directory");
        Assert.Empty(bereich.NichtPruefbar);
        Assert.Equal((0, 2), (bereich.Zahlen!.NichtPruefbar, bereich.Zahlen.NichtGelesen));
        Assert.Equal("Dieser Bereich wurde nicht gelesen und ist nicht beurteilt.", Berichtstexte.Aussage(bereich));
        Assert.Equal(gescheitert ? ["MGMT-01: Bitte mit einem Konto der Domäne starten"] : [], bereich.Einschraenkungen);
    }

    [Fact]
    public void Texte_des_Beraters_gehen_vor()
    {
        Bewerte();
        _b.Speichern(_id, "DEF-001", "Eigener Titel", null, "Eigener\u0007 Schritt.\r\nZweite Zeile.");
        var b = Befund("DEF-001");
        Assert.Equal(("Eigener Titel", "Grund 1.", "Eigener Schritt.\nZweite Zeile."), (b.Titel, b.Begruendung, b.Massnahme));
    }

    [Fact]
    public void Akzeptierte_Abweichung_steht_mit_Begruendung_drin()
    {
        Bewerte();
        _b.Akzeptieren(_id, "DEF-001", "Anderswo geregelt.");
        Assert.Equal("Anderswo geregelt.", Befund("DEF-001").AkzeptiertWeil);
        Assert.Equal(1, Sammle().Zahlen.Akzeptiert);
    }

    [Fact]
    public void Geaenderter_Wert_hebt_die_Annahme_im_Bericht_auf()
    {
        Bewerte();
        _b.Akzeptieren(_id, "DEF-001", "Anderswo geregelt.");
        Bewerte(new { R1 = 9, R2 = 0, R3 = 0 });
        Assert.Null(Befund("DEF-001").AkzeptiertWeil);
    }

    [Fact]
    public void Nur_uebernommene_KiHinweise_kommen_hinein()
    {
        Bewerte();
        Hinweis("Application Hang", 1002, true);
        Hinweis("Beispiel-Dienst", 7, false);
        Assert.Equal(new KiAbsatz("Application Hang", 1002, 11, 1, "Ursache Application Hang", "Empfehlung"), Assert.Single(Sammle().Ki));
    }

    private long Analyse(bool uebernommen)
    {
        var ki = new KiAnalysen(_test.Db, Satz, new(new Dictionary<string, string>()), new Quellbestand.ErfundeneKi(), new(), new SchluesselImSpeicher { Wert = NachgestellteKi.Schluessel });
        new KiZustimmungen(_test.Db).Setze(_id, false, true);
        ki.Analysiere(_id, "EVT-001", new HashSet<string>(), ki.Vorschau(_id, "EVT-001", new HashSet<string>()).Pruefsumme, null).GetAwaiter().GetResult();
        var nr = ki.Hole(_id, "EVT-001")!.Id;
        ki.Frage(_id, nr, "Warum?", ki.Fragevorschau(_id, nr, "Warum?").Pruefsumme).GetAwaiter().GetResult();
        ki.Uebernehmen(_id, nr, uebernommen);
        return nr;
    }

    [Fact]
    public void Nur_eine_uebernommene_KiAnalyse_steht_beim_Befund_und_nur_im_vollen_Bericht()
    {
        Bewerte();
        var nr = Analyse(uebernommen: false);
        Assert.Null(Befund("EVT-001").KiAnalyse);
        _test.Fuehre($"UPDATE ki_analyse SET uebernommen=1 WHERE id={nr}");
        var a = Befund("EVT-001").KiAnalyse!;
        Assert.Equal("Erfunden auf CTX-W001", a.Analyse.Ursachen[0].Titel);
        Assert.Empty(a.Fragen);
        Assert.Null(Befund("DEF-001").KiAnalyse);
        _b.Waehlen(_id, ["EVT-001"]);
        Assert.All([.. Sammle().Gewaehlt, .. Sammle(Berichtsart.EineSeite).Gewaehlt], b => Assert.Null(b.KiAnalyse));
        Assert.DoesNotContain("Erfunden auf", JsonSerializer.Serialize<object>(new Praesentationssammler(_test.Db).Sammle(_id)));
    }

    /// <summary>Nachfragen stehen nicht im Bericht, also macht eine weitere ihn nicht veraltet.</summary>
    [Fact]
    public void Eine_Nachfrage_macht_den_Bericht_nicht_veraltet()
    {
        Bewerte();
        var ohne = Sammle().Pruefsumme();
        var nr = Analyse(uebernommen: true);
        var mit = Sammle().Pruefsumme();
        Assert.NotEqual(ohne, mit);
        _test.Fuehre($"DELETE FROM ki_frage WHERE ki_analyse_id={nr}");
        Assert.Equal(mit, Sammle().Pruefsumme());
    }

    [Fact]
    public void KiAnalyse_fehlt_wenn_der_Befund_nicht_mehr_abweicht()
    {
        Bewerte();
        Analyse(uebernommen: true);
        Bewerte(satz: Satz with { Regeln = [.. Satz.Regeln.Where(r => r.Id != "EVT-001")] });
        Assert.DoesNotContain(Sammle().Bereiche.SelectMany(b => b.Abweichungen), b => b.KiAnalyse is not null);
    }

    [Fact]
    public void KiHinweis_zu_inzwischen_geprueftem_Ereignis_fehlt()
    {
        Bewerte();
        Hinweis("Application Hang", 1002, true);
        Bewerte(satz: Satz with { Regeln = [.. Satz.Regeln, Haenger] });
        Assert.Empty(Sammle().Ki);
    }

    [Fact]
    public void Auch_Regeln_ohne_Abweichung_nennen_ID_und_Quelle()
    {
        Bewerte(new { R1 = 1, R2 = 1, R3 = 1 }, Satz with { Regeln = [Satz.Regeln[0], Satz.Regeln[2], Satz.Regeln[3]] });
        var i = Sammle();
        var (erfuellt, luecke) = (Assert.Single(i.Bereiche[0].Erfuellt, r => r.RegelId == "DEF-001"), Assert.Single(i.Bereiche[0].NichtPruefbar));
        Assert.Equal(("Titel 1", "https://example.com/a", new DateOnly(2026, 12, 6)), (erfuellt.Titel, i.Quellen[erfuellt.Quelle - 1], erfuellt.GeprueftAm));
        Assert.Equal(("DEF-004", "https://example.com/c"), (luecke.RegelId, i.Quellen[luecke.Quelle - 1]));
    }

    [Fact]
    public void Teilweise_gelesen_steht_mit_Grund_da()
    {
        var zip = new ZipBauer().Bereich("CTX-W001", "defender", new { R1 = 0 }, "teilweise", "Rechte fehlen", "R2").Bereich("CTX-W002", "defender", new { R1 = 0 }, "teilweise", "Rechte fehlen", "R2")
            .Bereich("CTX-W003", "defender", new { R1 = 0 }).Bereich("CTX-W001", "fslogix", null, "nicht gelesen", "FSLogix fehlt");
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        var i = Sammle();
        Assert.Equal("3 Worker, davon 2 nur teilweise gelesen", i.Bereiche[0].Umfang);
        Assert.Equal(["CTX-W001, CTX-W002: Rechte fehlen"], i.Bereiche[0].Einschraenkungen);
        Assert.Equal(["CTX-W001: FSLogix fehlt"], i.Bereiche[1].Einschraenkungen);
        Assert.Contains(("Defender", "gelesen: 3 Worker, davon 2 nur teilweise gelesen"), Berichtstexte.Gelesenes(i));
        _b.Waehlen(_id, ["DEF-001"]);
        Assert.All(Sammle(Berichtsart.EineSeite).Bereiche, b => Assert.Empty(b.Einschraenkungen));
    }

    private static readonly Regelsatz Echt = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
    private static readonly Regelsatz MitEntra = Satz with { Regeln = [.. Satz.Regeln, .. Echt.Regeln.Where(r => r.Bereich == "entra")], HoheRollen = Mitgeliefert.Rollennamen };

    private static object Richtlinie(string name, int ohneBenutzer) => new
    {
        Name = name, Zustand = "enabled", Alle = true, Rollen = Array.Empty<string>(), OhneRollen = Array.Empty<string>(), Benutzer = 0, Gruppen = 0, OhneBenutzer = ohneBenutzer, OhneGruppen = 0, OhneGaeste = false,
        AlleAnwendungen = true, OhneAnwendungen = 0, Programme = new[] { "all" }, Verfahren = Array.Empty<string>(), Bedingungen = Array.Empty<string>(), Verknuepfung = "OR", Verlangt = new[] { "mfa" }, Staerke = false,
    };

    private static object Mandanteneinstellungen(params object[] richtlinien) => new { Sicherheitsstandards = false, Richtlinien = richtlinien, Sms = false, Anruf = false, Umstellung = "migrationComplete" };

    private static object Rollen(bool abrufbare, params string[] globale) => new
    {
        AbrufbareGelesen = abrufbare,
        Zuweisungen = globale.Select(n => new { Rolle = "62e90394-69f5-4237-9190-012177145e10", Art = "Benutzer", Name = n, Aktiv = true, Gast = false, Synchronisiert = false, Abrufbar = false, Mandantweit = true }).ToArray(),
    };

    private void BewerteMitEntra(object? einstellungen, object? rollen, string grundEinstellungen = "", string grundRollen = "")
    {
        static string Stand(object? daten, string grund) => daten is null ? "nicht gelesen" : grund.Length > 0 ? "teilweise" : "gelesen";
        var zip = new ZipBauer().Modus("EntraId").Beginn("2026-12-26T09:30:00").Bereich("Mandant", "entra", einstellungen, Stand(einstellungen, grundEinstellungen), grundEinstellungen)
            .Bereich("Mandant", "entra-rollen", rollen, Stand(rollen, grundRollen), grundRollen).Bauen();
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip)), true);
        Bewerte(satz: MitEntra);
    }

    private Berichtsbereich EntraKapitel(Berichtsart art = Berichtsart.Voll) => Sammle(art).Bereiche.Single(b => b.Name == "Entra ID");

    [Fact]
    public void Entra_nennt_keine_Zahl()
    {
        BewerteMitEntra(Mandanteneinstellungen(), Rollen(true));
        Assert.Contains(("Entra ID", "gelesen"), Berichtstexte.Gelesenes(Sammle()));
        Assert.Empty(EntraKapitel().Einschraenkungen);
    }

    [Fact]
    public void Nur_Rollen_gelesen_heisst_teilweise()
    {
        BewerteMitEntra(null, Rollen(true, "a@muster.example", "b@muster.example"), "Zustimmung für «Policy.Read.All» fehlt");
        var b = EntraKapitel();
        Assert.Equal((true, "teilweise gelesen"), (b.Gelesen, b.Umfang));
        Assert.Equal(["Einstellungen: Zustimmung für «Policy.Read.All» fehlt"], b.Einschraenkungen);
        Assert.Contains(b.NichtPruefbar, r => r.RegelId == "ENT-003");
        Assert.Contains(b.Erfuellt, r => r.RegelId == "ENT-007");
        var zeile = new Uebersicht(_test.Db).Bereiche(_id).Single(z => z.Bereich == "entra");
        Assert.Equal((true, 1), (zeile.Gelesen, zeile.Teilweise));
    }

    [Fact]
    public void Nichts_aus_Entra_ID_gelesen_ist_ein_Satz()
    {
        BewerteMitEntra(null, null, "Anmeldung abgebrochen", "Anmeldung abgebrochen");
        var b = EntraKapitel();
        Assert.Equal((false, "nicht gelesen", 0), (b.Gelesen, b.Umfang, b.NichtPruefbar.Count));
        Assert.Equal(["Anmeldung abgebrochen"], b.Einschraenkungen);
        Assert.Equal("Dieser Bereich wurde nicht gelesen und ist nicht beurteilt.", Berichtstexte.Aussage(b));
    }

    [Fact]
    public void Bericht_sagt_dass_abrufbare_Rollen_fehlen()
    {
        BewerteMitEntra(Mandanteneinstellungen(), Rollen(false, "a@muster.example"), "", "Abrufbare Rollen (Privileged Identity Management): Recht fehlt");
        var b = EntraKapitel();
        Assert.Equal("teilweise gelesen", b.Umfang);
        Assert.Equal(["Rollen: Abrufbare Rollen (Privileged Identity Management): Recht fehlt"], b.Einschraenkungen);
        Assert.Contains("Abrufbare Rollen (Privileged Identity Management) waren nicht lesbar", b.NichtPruefbar.Single(r => r.RegelId == "ENT-006").Grund);
    }

    [Fact]
    public void Bericht_nennt_Ausnahmen_der_Richtlinien()
    {
        BewerteMitEntra(Mandanteneinstellungen(Richtlinie("MFA für alle", 2)), Rollen(true, "a@muster.example", "b@muster.example"));
        var b = EntraKapitel();
        // Auch eine erfüllte Regel nennt ihre Ausnahmen, aber keine Konten
        Assert.Equal("Ausnahmen: Richtlinie «MFA für alle»: ohne 2 Benutzer", b.Erfuellt.Single(r => r.RegelId == "ENT-003").Grund);
        Assert.Equal("", b.Erfuellt.Single(r => r.RegelId == "ENT-007").Grund);

        BewerteMitEntra(Mandanteneinstellungen(new { Name = "Probe", Zustand = "enabledForReportingButNotEnforced", Alle = true, Verlangt = new[] { "mfa" } }), Rollen(true, "a@muster.example"));
        Assert.Equal(("Ausnahmen: ", "Richtlinie «Probe»: nur Berichtsmodus"), (Berichtstexte.Namenkopf(Befund("ENT-003")), Berichtstexte.Namen(Befund("ENT-003"))));
        Assert.Equal(("Namen: ", "a@muster.example"), (Berichtstexte.Namenkopf(Befund("ENT-007")), Berichtstexte.Namen(Befund("ENT-007"))));

        _b.Waehlen(_id, ["ENT-007", "ENT-003"]);
        Assert.DoesNotContain("a@muster", JsonSerializer.Serialize(Sammle(Berichtsart.EineSeite)));
    }

    [Theory]
    [InlineData("a\u200Bb\u00ADc\uFEFFd", "abcd")]
    [InlineData("a\u2028b\u3000c", "a\nb c")]
    public void Unsichtbare_Zeichen_fallen_weg(string text, string erwartet) => Assert.Equal(erwartet, Berichtssammler.Sauber(text));

    [Fact]
    public void Gleiche_Quelle_erhaelt_eine_Nummer()
    {
        Bewerte();
        var i = Sammle();
        Assert.Equal(["https://example.com/b", "https://example.com/a", "https://example.com/c", "https://example.com/d"], i.Quellen);
        Assert.Equal([1, 2, 2], i.Bereiche[0].Abweichungen.Select(b => b.Quelle));
    }

    private static object Seltene(int anzahl) => new
    {
        TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00",
        Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-03T08:00:00", TageGelesen = 20 } },
        Quellen = new[] { new { Quelle = "Application Error", Protokoll = "Application", Ids = new[] { 1000 }, Gelesen = true, Grund = "" } },
        Gruppen = anzahl == 0 ? [] : new[] { new { Quelle = "Application Error", Id = 1000, Stufe = "Fehler", Programm = "OUTLOOK.EXE", Modul = "", Code = "", Textklasse = "", Anzahl = anzahl } },
        Weitere = Array.Empty<object>(),
    };

    private Berichtsbereich BewerteEreignisse(int w1, int w2)
    {
        var zip = new ZipBauer().Beginn($"2026-12-{++_tag:00}T09:00:00").Bereich("CTX-W001", "ereignis", Seltene(w1)).Bereich("CTX-W002", "ereignis", Seltene(w2)).Bauen();
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip)), true);
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        return Sammle().Bereiche.Single(b => b.Name == "Ereignisse");
    }

    [Fact]
    public void Ereignis_unter_der_Schwelle_heisst_nicht_trifft_nicht_zu()
    {
        var b = BewerteEreignisse(5, 4);
        Assert.Empty(b.Erfuellt);
        var zeile = Assert.Single(b.UnterSchwelle!);
        Assert.Equal(("EVT-001", "9-mal auf 2 Workern", true), (zeile.RegelId, zeile.Grund, zeile.Erfahrungswert));
        Assert.Equal("Programm stürzt ab (9-mal auf 2 Workern)", Berichtstexte.Zusatz(zeile));
        Assert.Equal("Keine Abweichung gefunden.", Berichtstexte.Aussage(b));
    }

    [Fact]
    public void Ohne_Ereignis_gibt_es_keine_Liste_unter_der_Schwelle()
    {
        var b = BewerteEreignisse(0, 0);
        Assert.Null(b.UnterSchwelle);
        Assert.Equal("EVT-001", Assert.Single(b.Erfuellt).RegelId);
    }

    [Theory]
    [InlineData(1, "erfuellt")]
    [InlineData(null, "luecke")]
    [InlineData(1, "anwendbar")]
    public void Erfahrungswert_steht_auch_ohne_Abweichung_dabei(int? wert, string liste)
    {
        var regel = Satz.Regeln[0] with { Erfahrungswert = true };
        if (liste == "anwendbar") regel = regel with { NurWenn = [new(["defender/R2"], Vergleich.Gleich, ["9"])] };
        Bewerte(new { R1 = wert, R2 = 0, R3 = 0 }, Satz with { Regeln = [regel, .. Satz.Regeln.Skip(1)] });
        var b = Sammle().Bereiche[0];
        var zeile = (liste switch { "erfuellt" => b.Erfuellt, "luecke" => b.NichtPruefbar, _ => b.NichtAnwendbar }).Single(z => z.RegelId == "DEF-001");
        Assert.EndsWith(", Stand der Quelle: 06.12.2026 · Erfahrungswert fleXunite", Berichtstexte.Herkunft(zeile));
        Assert.All(b.Erfuellt.Concat(b.NichtPruefbar).Concat(b.NichtAnwendbar).Where(z => z.RegelId != "DEF-001"), z => Assert.DoesNotContain("Erfahrungswert", Berichtstexte.Herkunft(z)));
    }

    /// <summary>Die Prüfsummen stammen aus der App vor den neuen Feldern. Ändern sie sich, gälten alle früheren Berichte als veraltet.</summary>
    [Fact]
    public void Fruehere_Berichte_behalten_ihre_Pruefsumme()
    {
        Assert.Equal("740D96EE97F0D70FE551CD5D43902CA952A3D66320FB5655D7DDA0BC946005C8", Berichtsmuster.EineSeite(Berichtsmuster.Befund(1)).Pruefsumme());
        Assert.Equal("F95230C8C69CE84EEC3BDC7E6035370AD0AA38139FB574B547A5ABB81A3AAB84", Berichtsmuster.Voll(Berichtsmuster.Befund(1)).Pruefsumme());
    }

    [Fact]
    public void Gleicher_Stand_ergibt_gleiche_Pruefsumme()
    {
        Bewerte();
        var vorher = Sammle().Pruefsumme();
        Assert.Equal(vorher, Sammle().Pruefsumme());
        new Bewertungen(_test.Db).Bewerten(_id, Satz); // nur der Zeitpunkt ist neu
        Assert.Equal(vorher, Sammle().Pruefsumme());
    }

    [Fact]
    public void Eine_Seite_gilt_nur_mit_sichtbaren_Aenderungen_als_geaendert()
    {
        _tageGelesen = 14; // Sonst brächte der zweite Abend einen gelesenen Tag dazu, und das steht auf der Seite
        BewerteMitAd(2, ["a", "b"]);
        _b.Waehlen(_id, ["AD-010"]);
        var (voll, seite, tag) = (Sammle().Pruefsumme(), Sammle(Berichtsart.EineSeite).Pruefsumme(), Sammle().DatenVom);
        BewerteMitAd(3, ["a", "b", "c"]);
        _b.Waehlen(_id, ["AD-010"]);
        Assert.NotEqual(voll, Sammle().Pruefsumme());
        var spaeter = Sammle(Berichtsart.EineSeite);
        Assert.Equal(2, spaeter.Stabilitaet!.Verlauf!.Abende); // Auch das steht auf der Seite
        Assert.Equal(seite, (spaeter with { DatenVom = tag, Stabilitaet = spaeter.Stabilitaet with { Verlauf = null } }).Pruefsumme());
    }

    [Fact]
    public void Neuer_Text_ergibt_andere_Pruefsumme()
    {
        Bewerte();
        _b.Waehlen(_id, ["DEF-002"]);
        var (voll, seite) = (Sammle().Pruefsumme(), Sammle(Berichtsart.EineSeite).Pruefsumme());
        _b.Speichern(_id, "DEF-001", "Anders", null, null);
        Assert.NotEqual(voll, Sammle().Pruefsumme());
        Assert.Equal(seite, Sammle(Berichtsart.EineSeite).Pruefsumme()); // DEF-001 steht nicht auf der Seite
        _b.Speichern(_id, "DEF-002", "Anders", null, null);
        Assert.NotEqual(seite, Sammle(Berichtsart.EineSeite).Pruefsumme());
    }

    /// <summary>Zwei Worker mit Windows Server 2016, dessen Support am 12.01.2027 endet, und mit abweichenden Programmen.</summary>
    /// <param name="bewertetAm">Ortszeit: Der Stichtag ist der Tag, der beim Berater gilt, egal in welcher Zeitzone.</param>
    private void BewerteUmgebung(string bewertetAm = "2026-12-26T12:00:00", int programme = 1, object? zertifikate = null)
    {
        object Version(int worker) => new
        {
            Windows = new { ProductName = "Windows Server 2016 Standard", Build = "10.0.14393.1", InstallationType = "Server" }, Office = new { }, Updates = Array.Empty<string>(),
            Programme = Enumerable.Range(10, programme).Select(n => new { Name = $"Beispiel {n}", Version = $"{worker}.0", Hersteller = "Beispiel", Bit32 = false }),
        };
        var zip = new ZipBauer().Bereich("CTX-W001", "version", Version(1)).Bereich("CTX-W002", "version", Version(2));
        if (zertifikate is not null) zip.Bereich("CTX-W001", "zertifikate", zertifikate).Bereich("CTX-W002", "zertifikate", null, "nicht gelesen", "Zugriff verweigert");
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        _test.Fuehre($"UPDATE bewertung SET am='{DateTime.Parse(bewertetAm, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal).ToUniversalTime().AlsText()}'");
    }

    private Auswertungsteil Teil(string titel) => Sammle().Auswertungen!.Single(a => a.Titel == titel);

    [Fact]
    public void Abgewaehlte_Auswertung_fehlt_im_Bericht()
    {
        BewerteUmgebung();
        var wahl = new Berichtswahl(_test.Db);
        Assert.Equal(["Support-Ende", "Unterschiede zwischen den Workern", "Zertifikate", "Teams und Edge", "Möglicher Ballast"], Sammle().Auswertungen!.Select(a => a.Titel));
        var vorher = Sammle().Pruefsumme();
        wahl.Setze(_id, Berichtswahl.Supportende, false);
        Assert.DoesNotContain(Sammle().Auswertungen!, a => a.Titel == "Support-Ende");
        Assert.DoesNotContain(Sammle().Quellen, q => q.Contains("windows-server-release-info"));
        Assert.NotEqual(vorher, Sammle().Pruefsumme());
        foreach (var name in new[] { Berichtswahl.Unterschiede, Berichtswahl.Zertifikate, Berichtswahl.TeamsEdge, Berichtswahl.Ballast }) wahl.Setze(_id, name, false);
        Assert.Null(Sammle().Auswertungen);
    }

    [Theory]
    [InlineData("2026-12-26T00:01:00", "noch 17 Tage", "26.12.2026")]
    [InlineData("2026-12-26T23:59:00", "noch 17 Tage", "26.12.2026")]
    [InlineData("2027-01-13T12:00:00", "abgelaufen", "13.01.2027")]
    public void Stichtag_ist_das_Datum_der_Bewertung(string bewertetAm, string stand, string stichtag)
    {
        BewerteUmgebung(bewertetAm);
        var teil = Teil("Support-Ende");
        Assert.Equal(["Windows Server 2016 (Ende des erweiterten Supports)", "2", "12.01.2027", stand], teil.Zeilen[0].Take(4));
        Assert.Contains("Stand am " + stichtag, teil.Fussnote);
        Assert.Contains("Vorwarnung ab 365 Tagen, Erfahrungswert fleXunite.", teil.Fussnote);
    }

    [Fact]
    public void Bericht_nutzt_die_Listen_der_Bewertung()
    {
        BewerteUmgebung();
        new Bewertungen(_test.Db).Bewerten(_id, Satz with { Listen = Mitgeliefert });
        var andere = Mitgeliefert with { Termine = [] };
        Berichtsinhalt Mit(Listen listen) => new Berichtssammler(_test.Db, new KiHinweise(_test.Db, Satz, null!, new(), null!), listen).Sammle(_id, Berichtsart.Voll);
        Assert.Equal(Mit(Mitgeliefert).Pruefsumme(), Mit(andere).Pruefsumme());
        _test.Fuehre("UPDATE bewertung SET listen=NULL");
        Assert.NotEqual(Mit(Mitgeliefert).Pruefsumme(), Mit(andere).Pruefsumme());
    }

    [Fact]
    public void Quellen_der_Termine_stehen_im_Verzeichnis()
    {
        BewerteUmgebung();
        var i = Sammle();
        var nummer = i.Quellen.ToList().FindIndex(q => q.Contains("windows-server-release-info")) + 1;
        Assert.True(nummer > 0);
        Assert.Equal($"[{nummer}], Stand 25.12.2026", i.Auswertungen![0].Zeilen[0][4]);
    }

    [Fact]
    public void Eine_Seite_bleibt_unveraendert()
    {
        Bewerte();
        _b.Waehlen(_id, ["DEF-002"]);
        var seite = Sammle(Berichtsart.EineSeite);
        Assert.Null(seite.Auswertungen);
        Assert.DoesNotContain("Auswertungen", JsonSerializer.Serialize(seite)); // Sonst gälten alle früher erstellten Seiten als veraltet
        new Berichtswahl(_test.Db).Setze(_id, Berichtswahl.Ballast, false);
        Assert.Equal(seite.Pruefsumme(), Sammle(Berichtsart.EineSeite).Pruefsumme());
    }

    [Fact]
    public void Nicht_gelesene_Auswertung_steht_mit_Grund_im_Bericht()
    {
        BewerteUmgebung(zertifikate: new { Zertifikate = new[] { new { Name = "ctx.example", Herausgeber = "Muster CA", GueltigBis = "2027-01-04T00:00:00", Zwecke = Array.Empty<string>(), SelbstSigniert = false } } });
        Assert.Equal(["Zugriff verweigert: CTX-W002"], Teil("Zertifikate").Luecken);
        Assert.Equal(["ctx.example (ohne Einschränkung, Muster CA)", "1 (CTX-W001)", "04.01.2027, noch 9 Tage"], Teil("Zertifikate").Zeilen[0]);
        var ballast = Teil("Möglicher Ballast");
        Assert.Equal(["Mit diesem Sammler nicht gelesen"], ballast.Luecken);
        Assert.Equal(("", 0, ""), (ballast.Einleitung, ballast.Zeilen.Count, ballast.Fussnote)); // Kein Satz, der nach «nichts gefunden» klingt
    }

    [Fact]
    public void Viele_Unterschiede_sind_gekuerzt_und_das_steht_dabei()
    {
        BewerteUmgebung(programme: 25);
        var teil = Teil("Unterschiede zwischen den Workern");
        Assert.Equal(20, teil.Zeilen.Count);
        Assert.Contains("5 weitere Unterschiede", teil.Fussnote);
    }

    /// <summary>Wie bei den Schwellen für Ereignisse: Eine bewertete Akte bleibt, wie sie ist, bis zur nächsten Bewertung.</summary>
    [Fact]
    public void Neue_Schwellen_gelten_erst_ab_der_naechsten_Bewertung()
    {
        BewerteUmgebung();
        var vorher = Sammle().Pruefsumme();
        new Einstellungen(_test.Db).SpeichereGrenzwerte(new(SupportTage: 5));
        Assert.Equal(vorher, Sammle().Pruefsumme());
        Assert.Equal(365, new Einstellungen(_test.Db).Grenzwerte(_id).SupportTage);
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        Assert.Contains("Vorwarnung ab 5 Tagen", Teil("Support-Ende").Fussnote);
    }

    [Fact]
    public void Viele_verschiedene_Werte_in_einer_Zelle_sind_gekuerzt()
    {
        var zip = new ZipBauer();
        foreach (var n in Enumerable.Range(1, 30))
            zip.Bereich($"CTX-W{n:000}", "version", new { Windows = new { }, Office = new { }, Updates = Array.Empty<string>(), Programme = new[] { new { Name = "Beispiel", Version = $"{n}.0", Hersteller = "Beispiel", Bit32 = false }, new { Name = "Microsoft Edge", Version = $"{100 + n}.0", Hersteller = "Beispiel", Bit32 = false } } })
                .Bereich($"CTX-W{n:000}", "ballast", new { Dienste = Array.Empty<object>(), Aufgaben = Array.Empty<string>(), Autostarts = new[] { new { Name = $"Start {n}", Datei = "a.exe" } } })
                .Bereich($"CTX-W{n:000}", "zertifikate", new { Zertifikate = Enumerable.Range(1, 3).Select(z => new { Name = $"c{n}-{z}.example", Herausgeber = "Muster CA", GueltigBis = "2027-01-04T00:00:00", Zwecke = Array.Empty<string>(), SelbstSigniert = false }) });
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        var zelle = Teil("Unterschiede zwischen den Workern").Zeilen.Single(z => z[0].Contains("Beispiel"))[2];
        Assert.Equal(7, zelle.Split('\n').Length);
        Assert.EndsWith(" weitere Werte", zelle);
        Assert.EndsWith(" weitere", Teil("Teams und Edge").Zeilen.Single(z => z[0] == "Edge")[1]);
        Assert.EndsWith(" und 10 weitere", Teil("Möglicher Ballast").Zeilen[2][1]);
        Assert.Equal(40, Teil("Zertifikate").Zeilen.Count);
        Assert.Contains("50 weitere Zertifikate, davon 50 bald oder abgelaufen, in der App auf der Seite «Umgebung».", Teil("Zertifikate").Fussnote);
    }

    [Fact]
    public void Zu_altes_Windows_und_klassisches_Teams_stehen_im_Bericht()
    {
        var zip = new ZipBauer().Bereich("CTX-W001", "version", new { Windows = new { ProductName = "Windows Server 2008 R2 Standard", Build = "6.1.7601.1", InstallationType = "Server" }, Office = new { }, Updates = Array.Empty<string>(), Programme = new[] { new { Name = "Teams Machine-Wide Installer", Version = "1.0", Hersteller = "Beispiel", Bit32 = false } } });
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
        var teil = Teil("Support-Ende");
        Assert.Equal("", teil.Einleitung);
        Assert.Equal(["Windows Server 2008 R2 Standard, Build 7601", "1", "kein belegter Termin", "älter als Versionen mit belegtem Termin", ""], teil.Zeilen[0]);
        Assert.Contains(["Klassisches Teams", "noch auf 1"], Teil("Teams und Edge").Zeilen);
        Assert.Contains(Sammle().Quellen, q => q.Contains("teams-classic-client-end-of-availability"));
    }

    [Fact]
    public void Konten_die_alle_nicht_pruefbar_sind_heissen_nicht_null_verwaist()
    {
        BewerteBetrieb(new { Anzahl = 0, GroesseGB = 0 }, nichtPruefbar: 412);
        Assert.Contains(["Konto existiert nicht mehr", "bei allen 412 nicht prüfbar"], Teil("FSLogix-Container").Zeilen);
    }

    /// <summary>Betriebsdaten eines Verwaltungsservers. «verwaist» leer heisst: Das Verzeichnis hat nicht geantwortet.</summary>
    private void BewerteBetrieb(object? verwaist, int gruppen = 1, int nichtPruefbar = 3)
    {
        BewerteUmgebung(); // Ohne ZIP «Worker» gibt es keine Bewertung
        var zip = new ZipBauer().Modus("Verwaltungsserver").Bereich("MGMT-01", "citrix", new
        {
            Von = "2026-11-11T00:00:00", Bis = "2026-12-11T09:00:00", Verschluesselt = true,
            Anmeldung = new { Anzahl = 3412, MedianMs = 47000, P90Ms = 82000, Phasen = new object[] { new { Name = "Start der Maschine", Anzahl = 0, MedianMs = (int?)null }, new { Name = "Gruppenrichtlinien", Anzahl = 3380, MedianMs = 18600 } } },
            Worker = Enumerable.Range(1, gruppen).Select(n => new { Name = $"CTX-W{n:000}", Gruppe = $"Gruppe {n:00}", SitzungenMax = 31, CpuMax = 91, SpeicherMax = (int?)null, Stunden = Array.Empty<object>() }),
        }).Bereich("MGMT-01", "container", new { Anzahl = 412, GroesseGB = 4100, Klassen = new { Bis5 = 161, Bis15 = 148, Bis30 = 84, Ueber30 = 19 }, Ohne90Tage = 58, Verwaist = verwaist, KontoNichtPruefbar = nichtPruefbar, FreiGB = 1638, GesamtGB = 8192 });
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
    }

    [Fact]
    public void Bericht_nennt_Zeitraum_und_Anzahl_Anmeldungen()
    {
        BewerteBetrieb(new { Anzahl = 17, GroesseGB = 212 });
        Assert.Equal(["Anmeldedauer", "Auslastung", "FSLogix-Container"], Sammle().Auswertungen!.Skip(5).Select(a => a.Titel));
        var anmeldung = Teil("Anmeldedauer");
        Assert.Equal("Median 47 s aus 3’412 Anmeldungen vom 11.11.2026 bis 11.12.2026. Jede zehnte dauert länger als 82 s. Am längsten dauert: Gruppenrichtlinien.", anmeldung.Einleitung);
        Assert.Equal([["Start der Maschine", "keine Werte"], ["Gruppenrichtlinien", "18,6 s"]], anmeldung.Zeilen);
        Assert.Equal(["Gruppe 01", "1", "31", "91 % (CTX-W001), auffällig", "keine Werte"], Teil("Auslastung").Zeilen[0]);
        Assert.Contains("vom 11.11.2026 bis 11.12.2026", Teil("Auslastung").Einleitung);
    }

    [Fact]
    public void Bericht_sagt_dass_Phasen_sich_ueberlappen()
    {
        BewerteBetrieb(null);
        var i = Sammle();
        Assert.Contains("Die Phasen laufen teils gleichzeitig, ihre Summe entspricht nicht der Gesamtdauer.", Teil("Anmeldedauer").Fussnote);
        Assert.Contains(i.Quellen, q => q.Contains("user-logon"));
        Assert.Contains(i.Quellen, q => q.Contains("troubleshooting-container-size-space"));
    }

    [Fact]
    public void Eigene_Schwellen_heissen_Erfahrungswert_fleXunite()
    {
        BewerteBetrieb(null);
        Assert.Contains("Auffällig ab 60 s, Erfahrungswert fleXunite.", Teil("Anmeldedauer").Fussnote);
        Assert.Contains("Auffällig ab 85 %, Erfahrungswert fleXunite.", Teil("Auslastung").Fussnote);
        Assert.Contains("90 Tage: Erfahrungswert fleXunite.", Teil("FSLogix-Container").Fussnote);
        Assert.Contains("Microsoft empfiehlt unter 20 % einen Alarm", Teil("FSLogix-Container").Fussnote);
        Assert.Contains("Einteilung nach Grösse und 90 Tage: Erfahrungswert fleXunite.", Teil("FSLogix-Container").Fussnote);
    }

    [Fact]
    public void Nicht_gepruefte_Konten_heissen_im_Bericht_nicht_verwaist()
    {
        BewerteBetrieb(null);
        var teil = Teil("FSLogix-Container");
        Assert.Equal("19 % frei, 1,6 von 8 TB. Weniger als 20 %.", teil.Einleitung);
        Assert.Contains(["Konto existiert nicht mehr", "nicht geprüft, das Verzeichnis hat nicht geantwortet"], teil.Zeilen);
        Assert.Contains(["Ohne Änderung seit 90 Tagen (lange nicht benutzt)", "58"], teil.Zeilen);
    }

    [Fact]
    public void Verwaiste_Container_stehen_mit_Groesse_im_Bericht()
    {
        BewerteBetrieb(new { Anzahl = 17, GroesseGB = 212 });
        Assert.Contains(["Konto existiert nicht mehr (verwaist)", "17, zusammen 212 GB. Bei 3 nicht prüfbar"], Teil("FSLogix-Container").Zeilen);
    }

    [Fact]
    public void Viele_Gruppen_sind_gekuerzt_und_verweisen_auf_die_Seite_Betrieb()
    {
        BewerteBetrieb(null, gruppen: 23);
        Assert.Equal(20, Teil("Auslastung").Zeilen.Count);
        Assert.Contains("3 weitere Bereitstellungsgruppen in der App auf der Seite «Betrieb».", Teil("Auslastung").Fussnote);
    }

    [Fact]
    public void Abgewaehlte_Betriebsauswertung_fehlt_im_Bericht()
    {
        BewerteBetrieb(null);
        var wahl = new Berichtswahl(_test.Db);
        wahl.Setze(_id, Berichtswahl.Container, false);
        Assert.Equal(["Anmeldedauer", "Auslastung"], Sammle().Auswertungen!.Skip(5).Select(a => a.Titel));
        Assert.DoesNotContain(Sammle().Quellen, q => q.Contains("fslogix/troubleshooting"));
        wahl.Setze(_id, Berichtswahl.Anmeldung, false);
        wahl.Setze(_id, Berichtswahl.Auslastung, false);
        Assert.Equal(5, Sammle().Auswertungen!.Count);
    }

    [Fact]
    public void Ohne_Bewertung_gibt_es_keinen_Bericht() => Abgelehnt("Zuerst ein ZIP importieren. Bewerten lassen sich Worker, Server, Active Directory und Entra ID.", () => Sammle());

    [Fact]
    public void Eine_Seite_braucht_gewaehlte_Befunde()
    {
        Bewerte();
        Abgelehnt("Bitte zuerst Befunde wählen.", () => Sammle(Berichtsart.EineSeite));
    }

    [Fact]
    public void Eine_Seite_zeigt_die_Auswahl_in_der_Reihenfolge_und_keine_Systeme()
    {
        Bewerte();
        _b.Waehlen(_id, ["DEF-001", "DEF-002"]);
        var i = Sammle(Berichtsart.EineSeite);
        Assert.Equal(["DEF-001", "DEF-002"], i.Gewaehlt.Select(b => b.RegelId));
        Assert.DoesNotContain("CTX-W", JsonSerializer.Serialize(i));
        Assert.Equal("https://example.com/b", i.Quellen[i.Gewaehlt[1].Quelle - 1]);
    }

    [Fact]
    public void Eine_Seite_ohne_offene_Abweichung_geht()
    {
        Bewerte(new { R1 = 1, R2 = 1, R3 = 1 }, Satz with { Regeln = [Satz.Regeln[0], Satz.Regeln[2], Satz.Regeln[3]] });
        var i = Sammle(Berichtsart.EineSeite);
        Assert.Empty(i.Gewaehlt);
        Assert.Equal(1, i.Zahlen.NichtPruefbar);
    }

    [Theory]
    [InlineData("Muster AG", false, "Muster AG - Voller Bericht - 2026-12-26.pdf")]
    [InlineData("A/B: <C>", false, "A_B_ _C_ - Voller Bericht - 2026-12-26.pdf")]
    [InlineData("Muster AG", true, "DEMO Muster AG - Voller Bericht - 2026-12-26.pdf")]
    public void Dateiname(string kunde, bool demo, string erwartet) => Assert.Equal(erwartet, new Berichtsinhalt(Berichtsart.Voll, kunde, new(2026, 12, 26, 9, 0, 0), "0.3", default, new(),
        new(0, 0, 0, 0, 0, 0), [], [], null, [], [], demo).Dateiname("pdf"));

    [Theory]
    [InlineData(Vergleich.Gleich, "a oder b oder c oder d")]
    [InlineData(Vergleich.Mindestens, "mindestens a oder b oder c oder d")]
    [InlineData(Vergleich.Hoechstens, "höchstens a oder b oder c oder d")]
    [InlineData(Vergleich.Enthaelt, "enthält a, b, c, d")]
    [InlineData(Vergleich.Fehlt, "ohne a, b, c und 1 weitere")]
    [InlineData(Vergleich.FehltMuster, "ohne a, b, c und 1 weitere")]
    [InlineData(Vergleich.NurMuster, "nur Einträge wie a, b, c, d")]
    [InlineData(Vergleich.Anzahl, "Anzahl a oder b oder c oder d")]
    public void Vorgabe_in_den_Worten_der_Oberflaeche(Vergleich vergleich, string erwartet) => Assert.Equal(erwartet, Vorgabetext.Aus(new(["x"], vergleich, ["a", "b", "c", "d"])));

    [Fact]
    public void Vorgabe_ohne_Sollwert() => Assert.Equal("nicht gesetzt", Vorgabetext.Aus(new(["x"], Vergleich.Fehlt, [])));

    [Theory]
    [InlineData("Höchstens 10 Minuten davor trat 2-mal auf Worker 1 auf: Beispiel.", true)]
    [InlineData("Protokolle: 14 Tage auf Worker 1.", false)]
    public void Zeitspannen_der_App_sind_im_Bericht_als_Erfahrungswert_ausgewiesen(string angabe, bool genannt)
    {
        var a = Berichtsmuster.Analyse with { Angaben = [new(1, angabe)] };
        Assert.Equal(genannt, Berichtstexte.KiAnalyse(a).Any(x => x.Text.Contains("Erfahrungswerte fleXunite", StringComparison.Ordinal)));
    }
}
