using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Auf dem eigenen Gerät und im Container schreibt SQLite verschieden, deshalb läuft alles zweimal.</summary>
public sealed class DemoTests() : DemoTestsBasis("wal");
public sealed class DemoImContainerTests() : DemoTestsBasis("truncate");

public abstract class DemoTestsBasis : IDisposable
{
    private readonly TestDatenbank _test;
    private readonly string _ordner;
    private readonly DemoModus _demo;

    protected DemoTestsBasis(string journal)
    {
        _test = new(journal);
        _ordner = Path.GetDirectoryName(_test.Db.Datei)!;
        _demo = Neu();
    }

    public void Dispose() => _test.Dispose();

    private DemoModus Neu() => new(_test.Db, _ordner);

    private string[] Dateien() => Directory.Exists(Path.Combine(_ordner, "demo")) ? Directory.GetFiles(Path.Combine(_ordner, "demo"), "demo-*") : [];

    private static IReadOnlyList<Akte> Kunden(DemoModus d) => new Aktenablage(d.Aktuell).Alle();

    private static IReadOnlyList<Befund> Befunde(DemoModus d, string kunde) =>
        new Bearbeitungen(d.Aktuell).Befunde(Kunden(d).Single(a => a.Name == kunde).Id);

    /// <summary>Inhalt aller Tabellen ausser den Einstellungen. Dort steht der Merker, dass die Demo läuft.</summary>
    private string Inhalt()
    {
        var text = new StringBuilder();
        using var v = _test.Db.Oeffnen();
        foreach (var t in _test.Tabellen().Except(["einstellung"]).Order())
            foreach (var zeile in v.Lies($"SELECT * FROM {t}", r => string.Join("|", Enumerable.Range(0, r.FieldCount).Select(i => r.GetValue(i)))))
                text.Append(t).Append(':').AppendLine(zeile);
        return text.ToString();
    }

    [Fact]
    public void Demo_laesst_echte_Daten_unberuehrt()
    {
        new Aktenablage(_test.Db).Anlegen("Echt AG");
        var vorher = Inhalt();
        _demo.Einschalten();
        Assert.True(_demo.Aktiv);
        Assert.NotNull(_demo.Seit);
        var akten = new Aktenablage(_demo.Aktuell);
        Assert.DoesNotContain("Echt AG", akten.Alle().Select(a => a.Name));
        akten.Loeschen(akten.Anlegen("Neu in der Demo").Id);
        akten.Loeschen(akten.Alle()[0].Id);
        _demo.Beenden();
        Assert.Equal(vorher, Inhalt());
        Assert.Equal((false, null), (_demo.Aktiv, _demo.Seit));
        Assert.Equal(["Echt AG"], Kunden(_demo).Select(a => a.Name));
        Assert.Equal(0, _test.Zahl("SELECT COUNT(*) FROM einstellung"));
    }

    [Fact]
    public void Demo_bringt_vier_Kunden_und_ein_frueheres_Assessment()
    {
        _demo.Einschalten();
        Assert.Equal([("Beispiel AG", Aktenstand.ImportOffen), ("Demo GmbH", Aktenstand.Abgeschlossen), ("Muster AG", Aktenstand.InBewertung), ("Muster AG 2025", Aktenstand.Abgeschlossen), ("Test AG", Aktenstand.BerichtBereit)],
            Kunden(_demo).Select(a => (a.Name, a.Stand)));
    }

    [Fact]
    public void Demo_zeigt_jedes_Ergebnis_eines_Vergleichs()
    {
        _demo.Einschalten();
        var v = new Vergleiche(_demo.Aktuell).Lies(Kunden(_demo).Single(a => a.Name == "Muster AG").Id, null);
        Assert.Equal("Muster AG 2025", v.Mit?.Name);
        Assert.Equal(Enum.GetValues<Vergleichsstand>(), v.Bild!.Zeilen.Select(z => z.Stand).Distinct());
    }

    [Fact]
    public void Demo_zeigt_alle_Ergebnisse()
    {
        _demo.Einschalten();
        var befunde = Befunde(_demo, "Muster AG");
        Assert.Equal(Enum.GetValues<Status>(), befunde.Select(b => b.Ergebnis.Status).Distinct().Order());
        Assert.Equal(Enum.GetValues<Schwere>(), befunde.Where(b => b.Ergebnis.Status == Status.Abweichend).Select(b => b.Ergebnis.Regel.Schwere).Distinct().Order());
        Assert.Contains(befunde, b => b.Akzeptiert);
        Assert.Contains(befunde, b => b.Ergebnis.Betroffen > 0 && b.Ergebnis.Betroffen < b.Ergebnis.Geprueft);
    }

    [Fact]
    public void Demo_fasst_Ereignisse_zu_Aufgaben_zusammen()
    {
        _demo.Einschalten();
        var aufgaben = Aufgaben.Aus(Befunde(_demo, "Muster AG"), DemoDaten.Regeln().Listen!.Aufgaben);
        Assert.All(aufgaben, a => Assert.NotEmpty(a.Schritte));
        Assert.Contains(aufgaben, a => a.Id == "neustarts" && a.RegelIds.Contains("DEMO-EVT-004") && a.RegelIds.Contains("DEMO-EVT-005"));
    }

    [Fact]
    public void Demo_zeigt_Worker_und_Server()
    {
        _demo.Einschalten();
        var ausnahme = Befunde(_demo, "Muster AG").Single(b => b.Ergebnis.Regel.Id == "DEF-003").Ergebnis;
        Assert.Equal(["FILES01"], ausnahme.Einzeln.Where(e => e is { Rolle: "Server", Status: Status.Abweichend }).Select(e => e.System));
        var bild = Umgebungsbild.Berechne(new Importe(_demo.Aktuell).Daten(Kunden(_demo).Single(a => a.Name == "Muster AG").Id), DemoDaten.Regeln().Listen!, new(), new(2026, 12, 29));
        Assert.Equal((5, 3), (bild.Worker, bild.Server));
        Assert.Equal(["CTX-W005", "PRINT01"], bild.Supportende.Inhalt!.Zeilen.Single(z => z.Produkt == "Windows Server 2016").Worker);
        Assert.Contains(bild.Zertifikate.Inhalt!, z => z.Worker.Contains("FILES01"));
    }

    [Fact]
    public void Demo_zeigt_Programme()
    {
        _demo.Einschalten();
        var programme = Befunde(_demo, "Muster AG").Where(b => b.Ergebnis.Regel.Bereich == "programm").ToDictionary(b => b.Ergebnis.Regel.Id, b => b.Ergebnis);
        Assert.Equal(["Abweichend", "Abweichend", "Abweichend", "Erfuellt", "NichtPruefbar", "NichtAnwendbar"], programme.OrderBy(p => p.Key).Select(p => p.Value.Status.ToString()));
        Assert.Equal((6, 1, "143.0.30", Schwere.Hoch), (programme["PRG-002"].LueckenGesamt, programme["PRG-002"].LueckenAusgenutzt, programme["PRG-002"].BehobenAb, programme["PRG-002"].Regel.Schwere));
        Assert.All(programme.Values.SelectMany(e => e.Luecken ?? []), l => Assert.StartsWith("CVE-0000-", l.Cve));
        var bild = new Bewertungen(_demo.Aktuell).Aktuelle(Kunden(_demo).Single(a => a.Name == "Muster AG").Id)!.Programme!;
        Assert.Equal((4, 3), (bild.Offen.Count, bild.SeitDemLesen));
        Assert.NotEmpty(bild.Unbekannt);
        Assert.NotEmpty(bild.NichtPruefbar);
        Assert.NotEmpty(bild.Neuer);
    }

    [Fact]
    public void Demo_zeigt_Active_Directory()
    {
        _demo.Einschalten();
        var ad = Befunde(_demo, "Muster AG").Where(b => b.Ergebnis.Regel.Bereich == "ad").ToArray();
        Assert.Equal(15, ad.Length);
        Assert.All(ad, b => Assert.True(b.Ergebnis.Status is Status.Abweichend or Status.Erfuellt, b.Ergebnis.Regel.Id));
        Assert.Contains(ad, b => b.Ergebnis.Einzelheiten?.Count > 20);
        Assert.Contains(ad, b => b.Ergebnis.Status == Status.Erfuellt);
    }

    [Fact]
    public void Demo_zeigt_Entra_ID_und_eine_Akte_ohne()
    {
        _demo.Einschalten();
        Befund[] Entra(string kunde) => [.. Befunde(_demo, kunde).Where(b => b.Ergebnis.Regel.Bereich == "entra")];
        var muster = Entra("Muster AG");
        Assert.Equal(22, muster.Length);
        Assert.All(new[] { Status.Abweichend, Status.Erfuellt, Status.NichtPruefbar }, s => Assert.Contains(muster, b => b.Ergebnis.Status == s));
        Assert.Contains(muster, b => b.Ergebnis.Regel.Einzelheiten?.EndsWith("/Ausnahmen", StringComparison.Ordinal) == true && b.Ergebnis.Einzelheiten?.Count > 0);
        Assert.Contains(muster, b => b.Ergebnis.Regel.Id == "ENT-006" && b.Ergebnis.Status == Status.Abweichend);
        Assert.All(Entra("Test AG"), b => Assert.Equal(Status.NichtPruefbar, b.Ergebnis.Status));
    }

    private Betriebsbild Betrieb(string kunde) => Betriebsbild.Berechne(new Importe(_demo.Aktuell).Daten(Kunden(_demo).Single(a => a.Name == kunde).Id), new());

    [Fact]
    public void Demo_zeigt_alle_Betriebsdaten()
    {
        _demo.Einschalten();
        var b = Betrieb("Muster AG");
        Assert.Equal((false, 47.0, "Gruppenrichtlinien"), (b.Anmeldung.Inhalt!.NurGruppenrichtlinien, b.Anmeldung.Inhalt.Median, b.Anmeldung.Inhalt.Laengste));
        Assert.Equal((91.0, 24), (b.Auslastung.Inhalt!.Gruppen.Max(g => g.CpuMax), b.Auslastung.Inhalt.Stunden.Count(s => s.CpuMax is not null)));
        Assert.Equal((412, true, 17), (b.Container.Inhalt!.Anzahl, b.Container.Inhalt.WenigPlatz, b.Container.Inhalt.Verwaist));
    }

    [Fact]
    public void Demo_zeigt_auch_eine_Akte_ohne_Citrix()
    {
        _demo.Einschalten();
        var b = Betrieb("Test AG");
        Assert.True(b.Anmeldung.Inhalt!.NurGruppenrichtlinien);
        Assert.Null(b.Auslastung.Inhalt);
        Assert.NotEmpty(b.Anmeldung.Luecken);
    }

    [Fact]
    public void Demo_ueberlebt_Neustart()
    {
        _demo.Einschalten();
        new Aktenablage(_demo.Aktuell).Anlegen("Neu in der Demo");
        var neu = Neu();
        Assert.Null(neu.Fortsetzen());
        Assert.Equal((true, _demo.Aktuell.Datei, _demo.Seit), (neu.Aktiv, neu.Aktuell.Datei, neu.Seit));
        Assert.Contains("Neu in der Demo", Kunden(neu).Select(a => a.Name));
    }

    [Fact]
    public void Ohne_Demo_aendert_ein_Neustart_nichts()
    {
        Assert.Null(_demo.Fortsetzen());
        Assert.False(_demo.Aktiv);
    }

    [Fact]
    public void Halb_aufgebaute_Demo_wird_neu_gebaut()
    {
        _demo.Einschalten();
        var alt = _demo.Aktuell;
        using (var v = alt.Oeffnen())
        {
            v.Fuehre("DELETE FROM einstellung");
            v.Fuehre("DELETE FROM akte");
        }
        var neu = Neu();
        neu.Fortsetzen();
        Assert.NotEqual(alt.Datei, neu.Aktuell.Datei);
        Assert.Equal(5, Kunden(neu).Count);
        Assert.False(File.Exists(alt.Datei));
    }

    [Fact]
    public void Unlesbare_Demo_verhindert_den_Start_nicht()
    {
        _demo.Einschalten();
        File.WriteAllText(_demo.Aktuell.Datei, "Das ist keine Datenbank, sondern nur ein langer Text ohne Bedeutung.");
        var neu = Neu();
        Assert.Contains("Demo-Modus", neu.Fortsetzen());
        Assert.False(neu.Aktiv);
        Assert.Empty(Dateien());
    }

    [Fact]
    public void Beenden_loescht_die_Datei()
    {
        _demo.Einschalten();
        Assert.NotEmpty(Dateien());
        var alt = _demo.Aktuell;
        _demo.Beenden();
        Assert.Empty(Dateien());
        // Eine noch laufende Anfrage darf die gelöschte Datei nicht leer wieder anlegen.
        Assert.ThrowsAny<Exception>(() => alt.Oeffnen());
        Assert.Empty(Dateien());
    }

    [Fact]
    public void Zuruecksetzen_stellt_den_Anfang_wieder_her()
    {
        _demo.Einschalten();
        var akten = new Aktenablage(_demo.Aktuell);
        akten.Anlegen("Neu in der Demo");
        akten.Loeschen(akten.Alle().Single(a => a.Name == "Muster AG").Id);
        _demo.Zuruecksetzen();
        Assert.Equal(["Beispiel AG", "Demo GmbH", "Muster AG", "Muster AG 2025", "Test AG"], Kunden(_demo).Select(a => a.Name));
        Assert.Single(Dateien(), d => d.EndsWith(".db", StringComparison.Ordinal));
    }

    [Fact]
    public void Umschalten_im_falschen_Zustand_wird_abgelehnt()
    {
        Assert.Equal(409, Assert.Throws<Abgelehnt>(_demo.Beenden).Status);
        Assert.Equal(409, Assert.Throws<Abgelehnt>(_demo.Zuruecksetzen).Status);
        _demo.Einschalten();
        Assert.Equal(409, Assert.Throws<Abgelehnt>(_demo.Einschalten).Status);
    }

    private static readonly Listen Mitgeliefert = Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen"));
    private static readonly string[] Echt = [.. new[] { 1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13 }.Select(n => $"ABS-{n:000}"), .. Enumerable.Range(1, 15).Select(n => $"AD-{n:000}"), "CTX-001", "CTX-002", .. Enumerable.Range(1, 30).Select(n => $"DEF-{n:000}"), .. Enumerable.Range(1, 22).Select(n => $"ENT-{n:000}"), .. Enumerable.Range(1, 19).Select(n => $"FSL-{n:000}"), .. Enumerable.Range(1, 5).Select(n => $"SYS-{n:000}"), .. Enumerable.Range(1, 6).Select(n => $"VRB-{n:000}")];
    private static readonly string[] OhneContainerart = ["FSL-013", "FSL-014", "FSL-015", "FSL-016", "FSL-017"]; // Die Demo-Kunden haben weder Office-Container noch Cloud Cache

    [Fact]
    public void Demo_nutzt_die_echten_Regeln()
    {
        var echt = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln")).Regeln.ToDictionary(r => r.Id);
        var demo = DemoDaten.Regeln().Regeln.Where(r => r.Bereich is "ad" or "defender" or "entra" or "fslogix" or "zustand" or "verbindung" or "absicherung" or "citrix").ToArray();
        Assert.Equal(Echt, demo.Select(r => r.Id));
        Assert.All(demo, r => Assert.Equal((echt[r.Id].Titel, echt[r.Id].Quelle, echt[r.Id].GeprueftAm), (r.Titel, r.Quelle, r.GeprueftAm)));
    }

    [Fact]
    public void Jede_echte_Regel_ist_in_der_Demo_pruefbar()
    {
        _demo.Einschalten();
        // Den Zustand liest erst Sammler 1.16, die Verbindungen erst 1.18, die Absicherung erst 1.22, die Fehler von Citrix erst 1.23. Die übrigen Kunden zeigen, wie ein älteres ZIP aussieht
        Assert.All(Befunde(_demo, "Muster AG").Where(b => b.Ergebnis.Regel.Bereich is "zustand" or "verbindung" or "absicherung" or "citrix"), b => Assert.True(b.Ergebnis.Status is Status.Abweichend or Status.Erfuellt, b.Ergebnis.Regel.Id));
        foreach (var kunde in new[] { "Test AG", "Demo GmbH" })
        {
            Assert.All(Befunde(_demo, kunde).Where(b => b.Ergebnis.Regel.Bereich is not ("ad" or "entra" or "zustand" or "verbindung" or "absicherung" or "citrix") && Echt.Contains(b.Ergebnis.Regel.Id)), b => Assert.True(
                OhneContainerart.Contains(b.Ergebnis.Regel.Id) || (kunde == "Demo GmbH" && b.Ergebnis.Regel.Id == "DEF-026") ? b.Ergebnis.Status == Status.NichtAnwendbar
                : kunde == "Test AG" && b.Ergebnis.Regel.Id is "DEF-020" or "DEF-027" or "DEF-028" or "DEF-025" or "DEF-026" or "FSL-010" ? b.Ergebnis.Status == Status.NichtPruefbar : // Dort ist die Windows-Version nicht gelesen
                b.Ergebnis.Status is Status.Abweichend or Status.Erfuellt,
                $"{kunde}: {b.Ergebnis.Regel.Id}"));
        }
    }

    [Fact]
    public void Jede_Demo_Akte_mit_Bewertung_ergibt_beide_Berichte()
    {
        _demo.Einschalten();
        var ki = new KiHinweise(_demo.Aktuell, DemoDaten.Regeln(), null!, new(), null!);
        var sammler = new Berichtssammler(_demo.Aktuell, ki, Mitgeliefert);
        foreach (var akte in Kunden(_demo).Where(a => a.Stand is Aktenstand.BerichtBereit or Aktenstand.Abgeschlossen))
            foreach (var art in Enum.GetValues<Berichtsart>())
            {
                var inhalt = sammler.Sammle(akte.Id, art);
                var (pdf, word) = (PdfBericht.Erstelle(inhalt), WordBericht.Erstelle(inhalt));
                if (Environment.GetEnvironmentVariable("PDF_ABLEGEN") is { } ordner)
                {
                    File.WriteAllBytes(Path.Combine(ordner, inhalt.Dateiname("pdf")), pdf);
                    File.WriteAllBytes(Path.Combine(ordner, inhalt.Dateiname("docx")), word);
                }
                Assert.StartsWith($"DEMO {akte.Name}", inhalt.Dateiname("pdf"));
                using var d = UglyToad.PdfPig.PdfDocument.Open(pdf);
                Assert.All(d.GetPages(), s => Assert.Contains("DEMO", string.Concat(s.Letters.Select(b => b.Value))));
                if (art == Berichtsart.EineSeite) Assert.Equal(1, d.NumberOfPages);
                Assert.Equal("PK"u8.ToArray(), word[..2]);
            }
    }

    [Fact]
    public void Demo_zeigt_alle_fuenf_Auswertungen()
    {
        _demo.Einschalten();
        var id = Kunden(_demo).Single(a => a.Name == "Muster AG").Id;
        var bild = Umgebungsbild.Berechne(new Importe(_demo.Aktuell).Daten(id), Mitgeliefert, new(), new(2026, 12, 26));
        Assert.Contains(bild.Supportende.Inhalt!.Zeilen, z => z.Frist == Frist.Abgelaufen);
        Assert.Contains(bild.Supportende.Inhalt!.Zeilen, z => z.Frist == Frist.Spaeter);
        Assert.InRange(bild.Unterschiede.Inhalt!.Unterschiede.Count, 3, 20);
        Assert.Contains(bild.Zertifikate.Inhalt!, z => z.Frist == Frist.Bald);
        Assert.Contains(bild.TeamsEdge.Inhalt!.Voraussetzungen, v => v.Stand == Erfuellung.Fehlt);
        Assert.NotEmpty(bild.TeamsEdge.Inhalt!.EdgeVersionen);
        Assert.NotEmpty(bild.Ballast.Inhalt!.Dienste);
        Assert.NotEmpty(bild.Ballast.Inhalt!.Aufgaben);
        Assert.NotEmpty(bild.Ballast.Inhalt!.Autostarts);
    }

    [Fact]
    public void Demo_enthaelt_einen_uebernommenen_KiHinweis()
    {
        _demo.Einschalten();
        var test = Kunden(_demo).Single(a => a.Name == "Test AG").Id;
        var hinweis = Assert.Single(new KiHinweise(_demo.Aktuell, DemoDaten.Regeln(), null!, new(), null!).Offene(test), o => o.Hinweis is { Uebernommen: true }).Hinweis!;
        Assert.Equal("Erfundenes Beispiel", hinweis.Modell);
    }

    [Fact]
    public async Task Demo_enthaelt_eine_KiAnalyse_mit_Nachfrage_und_sendet_nichts()
    {
        _demo.Einschalten();
        var id = Kunden(_demo).Single(a => a.Name == "Muster AG").Id;
        var ki = new KiAnalysen(_demo.Aktuell, DemoDaten.Regeln(), new(new Dictionary<string, string>()), null!, new(), null!);
        var a = ki.Hole(id, "DEMO-EVT-001")!;
        Assert.Equal(("Erfundenes Beispiel", false, true, 1), (a.Modell, a.Veraltet, a.Uebernommen, a.Fragen.Count));
        var nummern = a.Angaben.Select(x => x.Nr).ToHashSet();
        Assert.All([.. a.Analyse.Ursachen.SelectMany(u => u.Dafuer.Concat(u.Dagegen)).Select(b => b.Angaben), a.Fragen[0].Angaben], n => { Assert.NotEmpty(n); Assert.Subset(nummern, n.ToHashSet()); });
        Assert.Contains("CTX-", JsonSerializer.Serialize(a.Analyse));

        var liste = new KiUebertragungen(_demo.Aktuell).Alle(id);
        Assert.Equal(["Analyse", "Hinweis", "Nachfrage"], liste.Select(u => u.Funktion).Order());
        Assert.All(liste, u => { Assert.Equal("beantwortet", u.Ergebnis); Assert.DoesNotContain("CTX-", u.Inhalt); Assert.DoesNotContain("Muster", u.Inhalt); });

        var pruefsumme = ki.Vorschau(id, "DEMO-EVT-001", new HashSet<string>()).Pruefsumme;
        Assert.Equal(409, (await Assert.ThrowsAsync<Abgelehnt>(() => ki.Analysiere(id, "DEMO-EVT-001", new HashSet<string>(), pruefsumme, a.Id))).Status);
        Assert.Equal(3, new KiUebertragungen(_demo.Aktuell).Alle(id).Count);
    }

    [Fact]
    public void Uebrige_Regeln_der_Demo_sind_als_Beispiel_gekennzeichnet()
    {
        var satz = DemoDaten.Regeln();
        Assert.Empty(satz.Fehler);
        Assert.Equal("Demo", satz.Stand);
        var beispiele = satz.Regeln.Where(r => !Echt.Contains(r.Id)).ToArray();
        Assert.Equal(["DEMO-EVT-001", "DEMO-EVT-002", "DEMO-EVT-003", "DEMO-EVT-004", "DEMO-EVT-005", "DEMO-EVT-006", "DEMO-EVT-007", "DEMO-EVT-008", "DEMO-EVT-009", "DEMO-EVT-010", "DEMO-EVT-011", "DEMO-EVT-012", "DEMO-EVT-013", "DEMO-EVT-014", "DEMO-EVT-015", "DEMO-EVT-016", "DEMO-VER-001", "DEMO-VER-002", "DEMO-VER-003"], beispiele.Select(r => r.Id));
        Assert.All(beispiele, r => Assert.EndsWith("(Beispiel, keine geprüfte Regel)", r.Begruendung));
        Assert.Equal(["absicherung", "ad", "citrix", "defender", "entra", "ereignis", "fslogix", "verbindung", "version", "zustand"], satz.Regeln.Select(r => r.Bereich).Distinct().Order());
    }

    [Fact]
    public void Muster_AG_zeigt_Ereignisse()
    {
        _demo.Einschalten();
        var absturz = Befunde(_demo, "Muster AG").Single(b => b.Ergebnis.Regel.Id == "DEMO-EVT-001").Ergebnis;
        Assert.Equal([new("OUTLOOK.EXE", "beispiel-addin.dll", "0xC0000005", 23, 4)], absturz.Auffaellig!);
        var bild = absturz.Eingrenzung!;
        var verdacht = Assert.Single(bild.Verdaechtige);
        Assert.Equal(("Beispiel Archiv", "beispiel-addin.dll", "3.1.0", "Beispiel Software AG"), (verdacht.Name, verdacht.Datei, verdacht.Version, verdacht.Hersteller));
        Assert.Equal(["23 von 26 Abstürzen nennen die Datei dieses Add-ins, Code 0xC0000005 (Speicherzugriffsfehler).", "Outlook hat das Add-in 6-mal abgeschaltet, Grund: Absturz.",
            "Nur die Worker mit Version 3.1.0 stürzen ab. Die mit 3.0.4 nicht.", "Version 3.1.0 kam am 14.12.2026, der erste Absturz am 15.12.2026."], verdacht.Hinweise.Select(h => h.Text));
        Assert.Equal([("CTX-W001", 12), ("CTX-W002", 6), ("CTX-W003", 5), ("CTX-W004", 3), ("CTX-W005", 0)], bild.Vergleich.Select(z => (z.System, z.Abstuerze)));
        Assert.All(["DEMO-EVT-002", "DEMO-EVT-003"], id => Assert.Equal(Status.Abweichend, Befunde(_demo, "Muster AG").Single(b => b.Ergebnis.Regel.Id == id).Ergebnis.Status));

        // Gewöhnliche Server: eigener Befund, der auf den Bluescreen der Server verweist
        var neustart = Befunde(_demo, "Muster AG").Single(b => b.Ergebnis.Regel.Id == "DEMO-EVT-012").Ergebnis;
        Assert.Equal((Status.Abweichend, "4-mal auf 2 Servern", "DEMO-EVT-013"), (neustart.Status, neustart.Gelesen, neustart.Zusammenhang!.Bluescreen!.RegelId));
        Assert.Equal("DEMO-EVT-014", Assert.Single(neustart.Zusammenhang.Vorfaelle.SelectMany(v => v.Davor)).RegelId);

        // Muster: Dienst nach der Aktualisierung der Richtlinien, Einstellung bei der Anmeldung
        var dienst = Befunde(_demo, "Muster AG").Single(b => b.Ergebnis.Regel.Id == "DEMO-EVT-015").Ergebnis;
        var bezug = dienst.Zusammenhang!.Richtlinien!;
        Assert.Equal((57, 60, 100, 3), (bezug.Treffer, bezug.Vergleichbar, bezug.Minuten, bezug.Systeme.Count));
        Assert.Equal([Musterart.Benutzer], Assert.Single(Befunde(_demo, "Muster AG").Single(b => b.Ergebnis.Regel.Id == "DEMO-EVT-016").Ergebnis.Auffaellig!).Muster!.Select(m => m.Art));

        var worker = new Import.Importe(_demo.Aktuell).Daten(Kunden(_demo).Single(a => a.Name == "Muster AG").Id).Where(s => s.Modus == "Worker").ToArray();
        Assert.Equal([14, 9, 9, 14, 14], Ereignisse.Zeitraeume(worker).Select(z => (int)z.TageGelesen!));
        Assert.Equal([new("Microsoft-Windows-DistributedCOM", 10016, "Warnung", 412, 5, new(2026, 12, 26, 8, 12, 0)), new("Application Hang", 1002, "Fehler", 7, 2, new(2026, 12, 23, 14, 5, 0)), new("Beispiel-Fachanwendung", 300, "Fehler", 4, 1, new(2026, 12, 22, 9, 40, 0))],
            Ereignisse.OhneGeprueft(DemoDaten.Regeln(), worker).Select(o => o with { Muster = null }));
        Assert.Equal([new(Musterart.Abstand, 100), new(Musterart.Ueberall)], Ereignisse.OhneGeprueft(DemoDaten.Regeln(), worker)[0].Muster!);
    }

    [Fact]
    public async Task Beispielregeln_nur_in_der_Demo()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        async Task<JsonElement> Hole(string pfad) => await c.GetFromJsonAsync<JsonElement>("/api/" + pfad);
        async Task Schalte(string was) => Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync("/api/demo/" + was, null)).StatusCode);
        await c.PostAsJsonAsync("/api/akten", new { name = "Echt AG" });
        var vorher = await Hole("regeln");
        Assert.False((await Hole("demo")).GetProperty("aktiv").GetBoolean());

        await Schalte("ein");
        Assert.True((await Hole("zustand")).GetProperty("demo").GetBoolean());
        Assert.True((await Hole("regeln")).GetProperty("anzahl").GetInt32() == 129);
        var muster = (await Hole("akten")).EnumerateArray().Single(a => a.GetProperty("name").GetString() == "Muster AG").GetProperty("id").GetInt64();
        // Auch eine neue Bewertung in der Demo nutzt die Beispielregeln.
        (await c.PostAsync($"/api/akten/{muster}/bewerten", null)).EnsureSuccessStatusCode();
        Assert.All((await Hole($"akten/{muster}/befunde")).GetProperty("befunde").EnumerateArray(),
            b => Assert.Contains(b.GetProperty("regel").GetProperty("id").GetString(), DemoDaten.Regeln().Regeln.Select(r => r.Id).Concat(DemoDaten.Regeln().Programme!.Produkte.Select(p => p.Id))));

        await Schalte("zurueck");
        await Schalte("aus");
        Assert.False((await Hole("zustand")).GetProperty("demo").GetBoolean());
        Assert.Equal(vorher.GetRawText(), (await Hole("regeln")).GetRawText());
        Assert.Equal("Echt AG", Assert.Single((await Hole("akten")).EnumerateArray()).GetProperty("name").GetString());
        Assert.DoesNotContain(RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln")).Regeln, r => r.Id.StartsWith("DEMO-", StringComparison.Ordinal));
    }
}
