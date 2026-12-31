using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

/// <summary>Regeln SYS-001 bis SYS-005 über denselben Weg wie in der App. Alle Zahlen sind erfunden.</summary>
public sealed class ZustandTests
{
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));

    private static string Laufwerk(string buchstabe, long groesse, long frei) => $$"""{ "Buchstabe": "{{buchstabe}}", "GroesseMB": {{groesse}}, "FreiMB": {{frei}} }""";

    private static string Daten(string laufwerke = "[]", string auslagerung = "[]", string uhr = "null", string neustart = "false", string domaene = "true", string gelesen = "2027-01-04T09:12:00") => $$"""
        { "zustand": { "GelesenAm": "{{gelesen}}", "Systemlaufwerk": "C:", "Laufwerke": {{laufwerke}}, "Neustart": { "Aussteht": {{neustart}}, "Gruende": [] }, "Uhr": {{uhr}}, "Auslagerung": {{auslagerung}}, "ArbeitsspeicherMB": 32768 },
          "version": { "Geraet": { "InDomaene": {{domaene}}, "InEntra": false } } }
        """;

    private static Ergebnis Bewerte(string regel, params SystemDaten[] systeme) => Bewerter.Bewerte(Satz, systeme, new()).Single(e => e.Regel.Id == regel);
    private static Einzelergebnis Pruefe(string regel, string daten, Bereichsstand? stand = null) => Assert.Single(Bewerte(regel, Worker("CTX-W001", daten, stand is null ? [] : [("zustand", stand)])).Einzeln);

    [Theory]
    [InlineData(100000, 9900, "9", Status.Abweichend)]
    [InlineData(100000, 9999, "9", Status.Abweichend)]
    [InlineData(100000, 10000, "10", Status.Erfuellt)]
    [InlineData(100000, 0, "0", Status.Abweichend)]
    public void Freier_Platz_wird_abgerundet(long groesse, long frei, string gelesen, Status status)
    {
        var e = Pruefe("SYS-001", Daten($"[{Laufwerk("C:", groesse, frei)}]"));
        Assert.Equal((status, gelesen), (e.Status, e.Gelesen));
        e = Pruefe("SYS-002", Daten($"[{Laufwerk("C:", 100000, 50000)}, {Laufwerk("D:", groesse, frei)}, {Laufwerk("E:", 100000, 90000)}]"));
        Assert.Equal((status, gelesen), (e.Status, e.Gelesen));
    }

    [Theory]
    [InlineData(904, "91", Status.Abweichend)]
    [InlineData(900, "90", Status.Erfuellt)]
    public void Belegung_wird_aufgerundet(int hoechst, string gelesen, Status status)
    {
        var e = Pruefe("SYS-005", Daten(auslagerung: $$"""[{ "Laufwerk": "C:", "Fest": true, "GroesseMB": 1000, "HoechstMB": {{hoechst}} }, { "Laufwerk": "D:", "Fest": true, "GroesseMB": 1000, "HoechstMB": 5 }]"""));
        Assert.Equal((status, gelesen), (e.Status, e.Gelesen));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""[{ "Laufwerk": "C:", "Fest": false, "GroesseMB": 1000, "HoechstMB": 999 }]""")]
    [InlineData("""[{ "Laufwerk": "C:", "Fest": true, "GroesseMB": 1000, "HoechstMB": 999 }, { "Laufwerk": "D:", "Fest": false, "GroesseMB": 1000, "HoechstMB": 1 }]""")]
    public void Eine_Auslagerungsdatei_die_wachsen_kann_ist_kein_Befund(string auslagerung) => Assert.Equal(Status.NichtAnwendbar, Pruefe("SYS-005", Daten(auslagerung: auslagerung)).Status);

    [Theory]
    [InlineData(-73, "73", Status.Abweichend)]
    [InlineData(73, "73", Status.Abweichend)]
    [InlineData(-60, "60", Status.Erfuellt)]
    [InlineData(0, "0", Status.Erfuellt)]
    public void Uhrzeit_zaehlt_in_beide_Richtungen(int sekunden, string gelesen, Status status)
    {
        var e = Pruefe("SYS-004", Daten(uhr: $$"""{ "AbweichungSekunden": {{sekunden}} }"""));
        Assert.Equal((status, gelesen), (e.Status, e.Gelesen));
    }

    [Fact]
    public void Uhrzeit_ohne_Domaene_und_ohne_Antwort()
    {
        Assert.Equal(Status.NichtAnwendbar, Pruefe("SYS-004", Daten(domaene: "false")).Status);
        var e = Pruefe("SYS-004", Daten(), Teilweise("Uhrzeit: Domänencontroller antwortet nicht", "Uhr"));
        Assert.Equal((Status.NichtPruefbar, "Einstellung war nicht lesbar. Uhrzeit: Domänencontroller antwortet nicht"), (e.Status, e.Grund));
        Assert.Equal(Status.NichtPruefbar, Pruefe("SYS-004", Daten(uhr: """{ "AbweichungSekunden": "viel" }""")).Status);
    }

    [Theory]
    [InlineData("true", Status.Abweichend)]
    [InlineData("false", Status.Erfuellt)]
    [InlineData("null", Status.NichtPruefbar)]
    public void Neustart(string wert, Status status) => Assert.Equal(status, Pruefe("SYS-003", Daten(neustart: wert)).Status);

    [Fact]
    public void Ein_gesperrtes_Laufwerk_verdeckt_nur_die_anderen()
    {
        var (daten, stand) = (Daten($"[{Laufwerk("C:", 1000, 500)}, {Laufwerk("E:", 1000, 500)}]"), Teilweise("Laufwerk D: gesperrt oder ohne Dateisystem. Uhrzeit: Domänencontroller antwortet nicht", "Laufwerke", "Uhr"));
        Assert.Equal(Status.Erfuellt, Pruefe("SYS-001", daten, stand).Status);
        var e = Pruefe("SYS-002", daten, stand);
        Assert.Equal((Status.NichtPruefbar, "Voraussetzung nicht prüfbar: Einstellung war nicht lesbar. Laufwerk D: gesperrt oder ohne Dateisystem"), (e.Status, e.Grund));
    }

    [Fact]
    public void Nur_Laufwerk_C_und_ein_Laufwerk_als_Einzelwert()
    {
        // PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert
        Assert.Equal(Status.NichtAnwendbar, Pruefe("SYS-002", Daten(Laufwerk("C:", 1000, 500))).Status);
        Assert.Equal((Status.Erfuellt, "50"), Pruefe("SYS-001", Daten(Laufwerk("C:", 1000, 500))) is var e ? (e.Status, e.Gelesen) : default);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"text\"")]
    [InlineData("[1, null, []]")]
    [InlineData("""[{ "Buchstabe": "C:", "GroesseMB": 0, "FreiMB": 0 }]""")]
    [InlineData("""[{ "Buchstabe": "C:", "GroesseMB": -5, "FreiMB": 1 }]""")]
    [InlineData("""[{ "Buchstabe": "C:", "GroesseMB": 100, "FreiMB": 101 }]""")]
    [InlineData("""[{ "Buchstabe": "C:", "GroesseMB": "100", "FreiMB": "50" }]""")]
    [InlineData("""[{ "Buchstabe": "C:", "GroesseMB": 1e300, "FreiMB": 50 }]""")]
    [InlineData("""[{ "Buchstabe": 7, "GroesseMB": 100, "FreiMB": 50 }]""")]
    public void Unsinnige_Angaben_sind_nicht_pruefbar(string laufwerke) => Assert.Equal(Status.NichtPruefbar, Pruefe("SYS-001", Daten(laufwerke)).Status);

    [Theory]
    [InlineData("null")]
    [InlineData("7")]
    [InlineData("""[{ "Laufwerk": "C:", "Fest": true, "GroesseMB": 0, "HoechstMB": 1 }]""")]
    [InlineData("""[{ "Laufwerk": "C:", "Fest": "ja", "GroesseMB": 10, "HoechstMB": 1 }]""")]
    public void Unsinnige_Auslagerung_ist_nicht_pruefbar(string auslagerung) => Assert.Equal(Status.NichtPruefbar, Pruefe("SYS-005", Daten(auslagerung: auslagerung)).Status);

    [Fact]
    public void Altes_ZIP_nennt_den_aelteren_Sammler()
    {
        var alt = Worker("CTX-W001", """{ "version": { "Geraet": { "InDomaene": true } } }""");
        var befunde = Satz.Regeln.Where(r => r.Bereich == Zustand.Bereich).Select(r => Bewerte(r.Id, alt)).ToArray();
        Assert.Equal(5, befunde.Length);
        Assert.All(befunde, e => { Assert.Equal((Status.NichtPruefbar, "Bereich zustand wurde nicht gelesen"), (e.Status, e.Einzeln[0].Grund)); Assert.Null(e.Zustand); });
        Assert.Equal(Grundart.AlterSammler, Gruende.Einordnen("Bereich zustand wurde nicht gelesen", Zustand.Bereich));
    }

    /// <summary>Berichte von früher sind mit Prüfsumme abgelegt. Der neue Bereich darf darin nicht auftauchen.</summary>
    [Fact]
    public void Der_Bereich_steht_nur_in_Bewertungen_die_ihn_kennen()
    {
        static Befund Befund(string id, string bereich) => AufgabenTests.Befund(id, Schwere.Mittel, bereich: bereich);
        SystemDaten[] systeme = [Worker("CTX-W001", Daten())];
        Assert.DoesNotContain(Uebersicht.Bereiche([Befund("DEF-001", "defender")], systeme), z => z.Bereich == Zustand.Bereich);
        Assert.Contains(Uebersicht.Bereiche([Befund("SYS-001", Zustand.Bereich)], systeme), z => z.Bereich == Zustand.Bereich);
        Assert.DoesNotContain("Zustand", JsonSerializer.Serialize(new Ergebnis(Satz.Regeln[0], Status.Erfuellt, "", "", 0, 1, [])), StringComparison.Ordinal);
    }

    [Fact]
    public void Bild_nennt_Laufwerke_Uhren_und_den_Zeitraum_des_Lesens()
    {
        var a = Worker("CTX-W001", Daten($"[{Laufwerk("C:", 130048, 3891)}, {Laufwerk("D:", 1000, 500)}]", uhr: """{ "AbweichungSekunden": -73 }"""));
        var b = Worker("CTX-W002", Daten($"[{Laufwerk("C:", 1000, 500)}]", uhr: """{ "AbweichungSekunden": 2 }""", gelesen: "2027-01-04T09:20:00"));
        var c = Server("SRV-APP01", Daten($"[{Laufwerk("C:", 1000, 400)}, {Laufwerk("D:", 1000, 1)}]", gelesen: "kein Datum"));
        var bild = Bewerte("SYS-001", a, b, c).Zustand!;
        Assert.Equal((new DateTime(2027, 1, 4, 9, 12, 0), new DateTime(2027, 1, 4, 9, 20, 0)), (bild.Von, bild.Bis));
        Assert.Equal([new("CTX-W001", "C:", 130048, 3891, 2), new("CTX-W002", "C:", 1000, 500, 50), new("SRV-APP01", "C:", 1000, 400, 40)], bild.Laufwerke);
        Assert.Empty(bild.Uhren);
        Assert.Equal([new("CTX-W001", "D:", 1000, 500, 50)], Bewerte("SYS-002", a, b, c).Zustand!.Laufwerke);
        Assert.Equal([new("CTX-W001", -73), new("CTX-W002", 2)], Bewerte("SYS-004", a, b, c).Zustand!.Uhren);
        Assert.Null(Bewerte("DEF-001", a).Zustand);
    }
}
