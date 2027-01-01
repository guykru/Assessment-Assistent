using AssessmentAssistent.Akten;
using AssessmentAssistent.Anleitungen;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Die Texte standen bisher in der Oberfläche. Der Wortlaut ist derselbe.</summary>
public sealed class ErsteSchritteTests
{
    private static readonly Listen Liste = Quellbestand.Mitgeliefert;
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
    private static readonly Zusammenhangsbild Leer = new([], [], [], false);
    private static readonly DateTime Zeit = new(2026, 12, 26, 9, 0, 0);

    private static Vorkommen V(string system, string programm = "", string code = "", string grund = "") => new(system, programm, "", code, 5, 0, Zeit, Zeit, [Zeit], Grund: grund);
    private static Befund Befund(string regelId, Vorkommen[] vorkommen, Zusammenhangsbild? z = null, Eingrenzungsbild? eingrenzung = null, Status status = Status.Abweichend)
    {
        var regel = Satz.Regeln.Single(r => r.Id == regelId);
        Auffaelligkeit[] auffaellig = [.. vorkommen.GroupBy(v => (v.Programm, v.Modul)).Select(g => new Auffaelligkeit(g.Key.Programm, g.Key.Modul, "", g.Sum(v => v.Anzahl), g.Count()))];
        return new(new(regel, status, "", "", 1, 1, [.. vorkommen.Select(v => new Einzelergebnis(v.System, status, "", ""))], auffaellig) { Vorkommen = vorkommen, Zusammenhang = z, Eingrenzung = eingrenzung },
            regel.Titel, regel.Begruendung, regel.Massnahme, false, false, null, null);
    }
    private static IReadOnlyList<ErsterSchritt> Schritte(Befund b, params Befund[] weitere) => ErsteSchritte.Zu(b, Liste, weitere.Append(b).ToDictionary(x => x.Ergebnis.Regel.Id));
    private static Eingrenzungsbild Outlook(bool verdacht, string vergleich = "") => new("OUTLOOK.EXE", verdacht ? [new("Beispiel", "b.dll", "1", "", [])] : [], [], [], vergleich, "", ["Eins", "Zwei"]);

    [Theory]
    [InlineData(true, "", "addin")]
    [InlineData(false, "Beispiel", "unterschied")]
    [InlineData(false, "", "offen")]
    public void Outlook_mit_und_ohne_Verdacht(bool verdacht, string vergleich, string fall) =>
        Assert.Equal([new($"zuerst-outlook-{fall}-1", "Eins"), new ErsterSchritt($"zuerst-outlook-{fall}-2", "Zwei")], Schritte(Befund("EVT-001", [V("CTX-W001", "OUTLOOK.EXE")], eingrenzung: Outlook(verdacht, vergleich))));

    [Fact]
    public void Eingrenzung_gilt_nur_wenn_Outlook_auffaellt() => Assert.Empty(Schritte(Befund("EVT-001", [V("CTX-W001", "excel.exe")], eingrenzung: Outlook(true))));

    [Fact]
    public void Dienst_mit_Code()
    {
        var erwartet = Liste.Code(Codeeintrag.Dienst, "1069")!.Schritte;
        var s = Schritte(Befund("EVT-023", [V("CTX-W001", "Beispieldienst", "1069")]));
        Assert.Equal(erwartet, s.Select(x => x.Text));
        Assert.Equal(("zuerst-dienst-1069-1", null), (s[0].Id, s[0].Gruppe));
    }

    [Fact]
    public void Derselbe_Code_bei_zwei_Diensten_steht_einmal_und_zwei_Codes_mit_Ueberschrift()
    {
        var gleich = Schritte(Befund("EVT-023", [V("CTX-W001", "A", "1069"), V("CTX-W001", "B", "1069")]));
        Assert.Equal(gleich.Count, gleich.Select(x => x.Id).Distinct().Count());
        var zwei = Schritte(Befund("EVT-023", [V("CTX-W001", "A", "1069"), V("CTX-W001", "B", "1053")]));
        Assert.Equal(["1069", "1053"], zwei.Select(x => x.Gruppe).Distinct().Select(g => Liste.Codes.Single(c => c.Art == "dienst" && g == $"Fehler {c.Code}: {c.Titel}").Code));
    }

    [Fact]
    public void Unbekannter_Code_ergibt_nichts() => Assert.Empty(Schritte(Befund("EVT-023", [V("CTX-W001", "A", "4711")])));

    [Fact]
    public void Aktualisierung_der_Richtlinien()
    {
        var z = Leer with { Richtlinien = new(["Beispieldienst"], 10, 11, 100, Zeit, Zeit.AddHours(12), [new("CTX-W001", [Zeit], [Zeit])]) };
        Assert.Equal(["Auf CTX-W001 als Administrator «gpresult /h $env:TEMP\\richtlinien.html /f» ausführen und im Bericht nachsehen, welche Richtlinie den Dienst «Beispieldienst» einstellt. Den Bericht danach löschen.",
            "Diese Einstellung auf einem Worker ausnehmen und einen halben Tag warten.", "Bleibt der Dienst dort aktiv, die Richtlinie berichtigen. Sonst liegt es nicht an ihr."], Schritte(Befund("EVT-022", [V("CTX-W001", "Beispieldienst")], z)).Select(s => s.Text));
        var mehrere = z with { Richtlinien = z.Richtlinien with { Programme = ["A", "B"] } };
        Assert.Equal("Bleiben die Dienste dort aktiv, die Richtlinie berichtigen. Sonst liegt es nicht an ihr.", Schritte(Befund("EVT-022", [V("CTX-W001", "A")], mehrere))[2].Text);
    }

    [Fact]
    public void Neustart_mit_zwei_Arten()
    {
        var z = Leer with { Vorfaelle = [new("CTX-W001", Zeit, "Bluescreen", "0x9F", []), new("CTX-W002", Zeit, "", "", []), new("CTX-W003", Zeit, "nicht gelesen", "", [])] };
        var s = Schritte(Befund("EVT-020", [V("CTX-W001"), V("CTX-W002")], z));
        Assert.Equal([.. Liste.Code("neustart", "Bluescreen")!.Schritte, .. Liste.Code("neustart", "keine Angabe")!.Schritte], s.Select(x => x.Text));
        Assert.Equal(["Bluescreen (CTX-W001)", "keine Angabe (CTX-W002)"], s.Select(x => x.Gruppe).Distinct());
        Assert.Contains("zuerst-neustart-keine-angabe-1", s.Select(x => x.Id));
        Assert.All(Schritte(Befund("EVT-020", [V("CTX-W001")], z with { Vorfaelle = [z.Vorfaelle[0]] })), x => Assert.Null(x.Gruppe));
    }

    [Fact]
    public void Fund_offen_und_bereinigt()
    {
        var offen = new Fund("Trojan:Win32/Beispiel.A", "schwerwiegend", ["CTX-W002", "CTX-W003"], Zeit, false, "keine", false, "");
        Assert.Equal(["CTX-W002 und CTX-W003 in den Wartungsmodus nehmen und vollständig scannen: Start-MpScan -ScanType FullScan.", "Auf dem Worker prüfen: Get-MpThreatDetection zeigt Datei und Ergebnis.",
            "Klären, wie die Datei auf den Worker kam. Liegt sie im Image oder im Profil, dort entfernen."], Schritte(Befund("EVT-040", [V("CTX-W002")], Leer with { Funde = [offen] })).Select(s => s.Text));
        Assert.Equal(["zuerst-fund-pruefen", "zuerst-fund-herkunft"], Schritte(Befund("EVT-040", [V("CTX-W002")], Leer with { Funde = [offen with { Bereinigt = true }] })).Select(s => s.Id));
        var mitCode = Schritte(Befund("EVT-041", [V("CTX-W002")], Leer with { Funde = [offen with { Code = "0x80508022" }] }));
        Assert.Equal(Liste.Code("defender", "0x80508022")!.Schritte[0], mitCode[0].Text);
        Assert.Equal("zuerst-fund-0x80508022-1", mitCode[0].Id);
    }

    [Fact]
    public void Gemeinsame_Ursache_mit_Verweis_nur_wenn_dort_etwas_zu_tun_ist()
    {
        var z = Leer with { Ausloeser = [new("EVT-031", "Kein Netz zum Domänencontroller", 3, 3, "CTX-W001", [new(Zeit, "x", "", true)], [])] };
        var b = Befund("EVT-050", [V("CTX-W001")], z);
        var s = Schritte(b, Befund("EVT-031", [V("CTX-W001")]));
        Assert.Equal(["Zuerst den Befund «Kein Netz zum Domänencontroller» beheben.", "Danach neu lesen. Verschwinden beide Befunde, war es dieselbe Ursache.", $"Bleibt dieser Befund: {b.Massnahme}"], s.Select(x => x.Text));
        Assert.Equal("EVT-031", s[0].RegelId);
        Assert.Null(Schritte(b, Befund("EVT-031", [], status: Status.Erfuellt))[0].RegelId);
    }

    [Fact]
    public void Kennung_ohne_Namen_aus_dem_ZIP()
    {
        var z = Leer with { Funde = [new("Böse<b>", "", ["CTX-<x>"], Zeit, false, "", false, "'; Remove-Item")], Ausloeser = [] };
        Assert.All(Schritte(Befund("EVT-040", [V("CTX-<x>", "Dienst 'x'")], z)), s => Assert.True(Behebungen.IstSchritt(s.Id)));
        Assert.All(Liste.Codes.SelectMany(c => c.Art is "bluescreen" or "absturz" ? [] : new[] { $"zuerst-{c.Art}-{c.Code.ToLowerInvariant().Replace(' ', '-')}-1" }), id => Assert.True(Behebungen.IstSchritt(id), id));
    }

    [Fact]
    public void Server_bekommt_Texte_fuer_Server()
    {
        var s = Schritte(Befund("EVT-123", [V("SRV-01", "A", "1069")]));
        Assert.Equal(Liste.Code("dienst", "1069")!.FuerServer().Schritte, s.Select(x => x.Text));
        Assert.All(s, x => Assert.DoesNotContain("Worker", x.Text));
        Assert.Contains("in einem Wartungsfenster vollständig scannen", Schritte(Befund("EVT-140", [V("SRV-01")], Leer with { Funde = [new("X", "", ["SRV-01"], Zeit, false, "", false, "")] }))[0].Text);
    }

    [Fact]
    public void Nur_bei_Abweichung() => Assert.Empty(Schritte(Befund("EVT-023", [V("CTX-W001", "A", "1069")], status: Status.Erfuellt)));

    private static Anleitungsbild Bild(params string[] erledigt)
    {
        var b = Befund("EVT-050", [V("CTX-W001"), V("CTX-W002"), V("CTX-W002")]);
        var satz = AnleitungLader.Laden(Path.Combine(Start.Programm.Ordner, "anleitungen"));
        return Anleitungsbild.Zu(b, satz, Liste, new Dictionary<string, Befund>(), new(Zeit, erledigt.ToDictionary(e => e, _ => Zeit), []))!;
    }

    [Fact]
    public void Fortschritt_zaehlt_nur_was_es_noch_gibt()
    {
        var gesamt = Bild().Anleitung.Schritte.Count;
        Assert.Equal(new(0, gesamt, Fortschrittsstand.NichtBegonnen), Bild("gibt-es-nicht-mehr").Fortschritt);
        Assert.Empty(Bild("gibt-es-nicht-mehr").Erledigt);
        Assert.Equal(new(1, gesamt, Fortschrittsstand.Begonnen), Bild("dienst").Fortschritt);
        Assert.Equal(new(1, gesamt, Fortschrittsstand.Begonnen), Bild("registrierung").Fortschritt);
        Assert.Equal(new(1, gesamt, Fortschrittsstand.KontrolleOffen), Bild("dienst-neu-starten").Fortschritt);
        Assert.Equal(new(2, gesamt, Fortschrittsstand.KontrolleOffen), Bild("dienst-neu-starten", "registrierung").Fortschritt);
        Assert.Equal(new(2, gesamt, Fortschrittsstand.KontrolleOffen), Bild("dienst-neu-starten", "registrierung", "kontrolle").Fortschritt);
    }

    [Fact]
    public void Haeufigstes_System_zuerst() => Assert.Equal(["CTX-W002", "CTX-W001"], Bild().Werte["system"]);
}
