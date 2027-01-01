using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Regeln;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

/// <summary>Gescheiterte Citrix-Verbindungen: Karte, Bericht und Regeln CTX-001 und CTX-002. Alle Namen und Werte sind erfunden.</summary>
public sealed class VerbindungsfehlerTests
{
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));

    private static string Fehler(int code, int anzahl, int tag = 10) => $$"""{ "Code": {{code}}, "Anzahl": {{anzahl}}, "Letztes": "2026-12-{{tag}}T01:00:00" }""";
    private static string Gruppe(string name, string anmeldungen, params string[] fehler) => $$"""{ "Art": "{{(name == "" ? "Persönlich" : "Mehrere")}}"{{(name == "" ? "" : $", \"Gruppe\": \"{name}\"")}}, "Anmeldungen": {{anmeldungen}}, "Fehler": [{{string.Join(", ", fehler)}}] }""";
    private static SystemDaten Citrix(string anmeldungen, string[] gruppen, Bereichsstand? stand = null, string name = "MGMT-01", string beginn = "2026-12-11T09:00:00") => Mit($$""", "Verbindungen": { "Von": "2026-11-11T01:00:00", "Bis": "2026-12-10T01:00:00", "Anmeldungen": {{anmeldungen}}, "Gruppen": [{{string.Join(", ", gruppen)}}] }""", stand, name, beginn);
    private static SystemDaten Mit(string felder, Bereichsstand? stand = null, string name = "MGMT-01", string beginn = "2026-12-11T09:00:00") =>
        Verwalter(name, $$"""{ "citrix": { "Von": "2026-11-11T00:00:00", "Bis": "2026-12-11T09:00:00"{{felder}} } }""", beginn, stand is null ? [] : [("citrix", stand)]);
    private static SystemDaten Verwalter(string name, string daten, string beginn = "2026-12-11T09:00:00", params (string, Bereichsstand)[] staende)
    {
        var s = Worker(name, daten, staende);
        return s with { Modus = "Verwaltungsserver", Beginn = beginn };
    }
    private static Ergebnis Regel(int nr, params SystemDaten[] systeme) => Bewerter.Bewerte(Satz, systeme, new()).Single(e => e.Regel.Id == $"CTX-{nr:000}");
    private static Fehlerbild Bild(params SystemDaten[] systeme) => Betrieb.Fehlschlaege(systeme)!;

    [Fact]
    public void Anteil_Ursachen_und_Gruppen()
    {
        var b = Bild(Citrix("930", [Gruppe("Büro", "800", Fehler(100, 30, 12), Fehler(12, 10, 14), Fehler(4, 5), Fehler(26, 7), Fehler(1, 99)), Gruppe("", "130", Fehler(4, 25))]));
        Assert.Equal((70, 1000, 7.0, true, 7, 40), (b.Gescheitert, b.Gesamt, b.AnteilProzent, b.Auffaellig, b.Abgebrochen, b.OhnePlatz));
        // 12 und 100 heissen für den Berater dasselbe
        Assert.Equal([("Keine freie Maschine", 40, 14), ("Endgerät verband sich nicht rechtzeitig", 30, 10)], b.Ursachen.Select(u => (u.Name, u.Anzahl, u.Letztes!.Value.Day)));
        Assert.Equal([("Büro", 45, 5.4, "Keine freie Maschine"), ("Persönliche Arbeitsplätze", 25, 16.2, "Endgerät verband sich nicht rechtzeitig")], b.Gruppen.Select(g => (g.Name, g.Gescheitert, g.AnteilProzent!.Value, g.Haeufigste)));
    }

    [Theory]
    [InlineData(5, 95, Status.Erfuellt)] // genau 5 %
    [InlineData(51, 949, Status.Abweichend)]
    [InlineData(0, 100, Status.Erfuellt)]
    [InlineData(40, 59, Status.NichtPruefbar)] // zu wenige für einen Anteil
    public void Regel_zum_Anteil(int gescheitert, int anmeldungen, Status erwartet)
    {
        var s = Citrix($"{anmeldungen}", [Gruppe("Büro", $"{anmeldungen}", Fehler(4, gescheitert))]);
        Assert.Equal(erwartet, Regel(1, s).Status);
        Assert.Equal(erwartet == Status.Abweichend, Bild(s).Auffaellig);
        if (erwartet == Status.NichtPruefbar) Assert.Equal(Verbindungsfehler.ZuWenige, Assert.Single(Regel(1, s).Einzeln).Grund);
    }

    [Fact]
    public void Die_Karte_und_die_Regel_haben_dieselbe_Grenze() => Assert.Equal([$"{Verbindungsfehler.AuffaelligProzent}"], Satz.Regeln.Single(r => r.Id == "CTX-001").Pruefung!.Sollwerte);

    [Theory]
    [InlineData(100, 10, Status.Erfuellt)]
    [InlineData(100, 11, Status.Abweichend)]
    [InlineData(5, 11, Status.Abweichend)]
    [InlineData(4, 900, Status.Erfuellt)]
    public void Regel_zu_Maschinen_und_Lizenzen(int code, int anzahl, Status erwartet)
    {
        var e = Regel(2, Citrix("5000", [Gruppe("Büro", "4000", Fehler(code, anzahl)), Gruppe("Labor", "1000", Fehler(4, 1))]));
        Assert.Equal(erwartet, e.Status);
        if (erwartet == Status.Abweichend) Assert.Equal(["Büro"], Assert.Single(e.Einzeln).Einzelheiten);
    }

    [Fact]
    public void Unbekannter_Code_und_geloeschte_Gruppe_bleiben_sichtbar()
    {
        var b = Bild(Citrix("200", ["""{ "Art": "Unbekannt", "Anmeldungen": 200, "Fehler": [{ "Code": 999, "Anzahl": 3, "Letztes": null }] }"""]));
        Assert.Equal(("Ursache mit Code 999", 3), (b.Ursachen[0].Name, b.Ursachen[0].Anzahl));
        Assert.Null(b.Ursachen[0].Letztes);
        Assert.Equal("Ohne Zuordnung", b.Gruppen[0].Name);
    }

    [Fact]
    public void Ohne_Zahl_der_Anmeldungen_bleiben_die_Ursachen()
    {
        var s = Citrix("null", [Gruppe("Büro", "null", Fehler(100, 20))], new(Bereichsstand.Teilweise, "Anzahl Verbindungen: Der Delivery Controller meldet Fehler 500", ["Verbindungen/Anmeldungen"]));
        Assert.Equal((20, null, null), (Bild(s).Gescheitert, Bild(s).Gesamt, Bild(s).AnteilProzent));
        Assert.Equal(Status.NichtPruefbar, Regel(1, s).Status);
        Assert.Contains("Fehler 500", Assert.Single(Regel(1, s).Einzeln).Grund);
        Assert.Equal(Status.Abweichend, Regel(2, s).Status);
        Assert.Contains("der Anteil fehlt", Bericht(s)!.Einleitung);
    }

    [Fact]
    public void Keine_Fehler_ist_eine_Aussage()
    {
        var s = Citrix("500", [Gruppe("Büro", "500")]);
        Assert.Equal((Status.Erfuellt, Status.Erfuellt), (Regel(1, s).Status, Regel(2, s).Status));
        Assert.Equal((0, 0.0), (Bild(s).Gescheitert, Bild(s).AnteilProzent));
        Assert.Empty(Bild(s).Ursachen);
    }

    [Fact]
    public void Alter_Sammler_und_fehlendes_Citrix_nennen_den_naechsten_Schritt()
    {
        var alt = Mit("");
        Assert.Equal(Umgebungsbild.AlterSammler, Assert.Single(Regel(1, alt).Einzeln).Grund);
        Assert.Equal(["Citrix: " + Umgebungsbild.AlterSammler], Betriebsbild.Berechne([alt], new()).Fehlschlaege.Luecken);
        Assert.Equal(Grundart.AlterSammler, Gruende.Einordnen(Umgebungsbild.AlterSammler, "citrix"));
        var ohne = Regel(1, Verwalter("MGMT-01", """{ "ad": {} }"""));
        Assert.Equal((Status.NichtPruefbar, Grundart.CitrixFehlt), (ohne.Status, Gruende.Einordnen(Assert.Single(ohne.Einzeln).Grund, "citrix")));
        Assert.Equal(Grundart.CitrixFehlt, Gruende.Einordnen(Regel(1).Grund, "citrix"));
        Assert.Equal(Grundart.VerzeichnisFehlt, Gruende.Einordnen("Kein Verwaltungsserver gelesen", "ad"));
    }

    [Fact]
    public void Das_neuste_Zip_mit_Daten_gilt()
    {
        SystemDaten[] s = [Citrix("100", [Gruppe("Büro", "100", Fehler(4, 50))]), Citrix("100", [Gruppe("Büro", "100")], null, "MGMT-02", "2026-12-20T09:00:00"), Verwalter("MGMT-03", """{ "ad": {} }""", "2026-12-21T09:00:00")];
        Assert.Equal(("MGMT-02", Status.Erfuellt), (Assert.Single(Regel(1, s).Einzeln).System, Regel(1, s).Status));
        Assert.Equal(0, Bild(s).Gescheitert);
    }

    [Fact]
    public void Unsinnige_Werte_ergeben_keinen_Fehler()
    {
        foreach (var w in new[] { "-5", "1e300", "\"viele\"", "[]" })
            Assert.Null(Record.Exception(() => { var s = Citrix(w, [Gruppe("Büro", w, $$"""{ "Code": {{w}}, "Anzahl": {{w}}, "Letztes": {{w}} }"""), "7"]); Regel(1, s); Regel(2, s); Bericht(s); }));
    }

    [Fact]
    public void Im_Bericht_nur_mit_Zahlen()
    {
        var teil = Bericht(Citrix("2000", [Gruppe("Büro", "2000", Fehler(100, 150), Fehler(26, 1))]))!;
        Assert.Contains("150 von 2’150 Verbindungen gescheitert, 7 %", teil.Einleitung);
        Assert.Contains("1 Abbruch durch Benutzer", teil.Fussnote);
        Assert.Equal(["Keine freie Maschine", "150", "10.12.2026"], teil.Zeilen[0].Take(3));
        // Sonst gälten Berichte von früher als geändert
        Assert.Null(Bericht(Mit("")));
    }

    private static Auswertungsteil? Bericht(SystemDaten s) => Auswertungskapitel.Betrieb(Betriebsbild.Berechne([s], new()), new(), new HashSet<string>(), _ => 1).SingleOrDefault(t => t.Titel == "Fehlgeschlagene Verbindungen");

    [Fact]
    public void Eine_Annahme_endet_wenn_mehr_Verbindungen_scheitern()
    {
        static SystemDaten Mit(int zeit, int platz) => Citrix("5000", [Gruppe("Büro", "5000", Fehler(3, zeit), Fehler(100, platz))]);
        Assert.All(new[] { 1, 2 }, nr =>
        {
            var gemerkt = Annahme.Aus(Regel(nr, Mit(300, 120)));
            Assert.Null(Annahme.Bruch(gemerkt, Regel(nr, Mit(300, 120))));
            Assert.Null(Annahme.Bruch(gemerkt, Regel(nr, Mit(290, 100))));
            Assert.NotNull(Annahme.Bruch(gemerkt, Regel(nr, Mit(3000, 2500))));
        });
    }

    [Fact]
    public void Bei_zwei_Werten_zaehlt_der_schlechtere_und_eine_Messung_darf_schwanken()
    {
        static Ergebnis E(Regel r, params string[] werte) => new(r, Status.Abweichend, "", "", 1, 1, [.. werte.Select(w => new Einzelergebnis("W1", Status.Abweichend, w, ""))], Einzelheiten: ["X"]);
        var (ctx, vrb) = (Satz.Regeln.Single(r => r.Id == "CTX-001"), Satz.Regeln.Single(r => r.Id == "VRB-005"));
        Assert.Null(Annahme.Bruch(Annahme.Aus(E(ctx, "6.5", "10.1")), E(ctx, "6", "7")));
        Assert.NotNull(Annahme.Bruch(Annahme.Aus(E(ctx, "6.5", "10.1")), E(ctx, "6", "10.2")));
        Assert.Null(Annahme.Bruch(Annahme.Aus(E(vrb, "7")), E(vrb, "14")));
        Assert.NotNull(Annahme.Bruch(Annahme.Aus(E(vrb, "7")), E(vrb, "15")));
    }

    [Fact]
    public void Der_Anteil_steht_mit_Komma_und_Prozent() =>
        Assert.Equal("6,3 %", Worte.Gelesen(Regel(1, Citrix("1000", [Gruppe("Büro", "1000", Fehler(4, 67))]))));

    [Fact]
    public void Eine_Bewertung_ohne_die_Regeln_bekommt_keinen_neuen_Abschnitt()
    {
        var s = Citrix("1000", [Gruppe("Büro", "1000", Fehler(4, 67))]);
        Assert.NotNull(Bericht(s));
        Assert.DoesNotContain(Auswertungskapitel.Betrieb(Betriebsbild.Berechne([s], new()), new(), new HashSet<string>(), _ => 1, mitFehlschlaegen: false), t => t.Titel == "Fehlgeschlagene Verbindungen");
    }
}
