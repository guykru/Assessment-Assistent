using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

public sealed class RegelLaderTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-regeln-").FullName;

    private const string Gueltig = """
        id: FSL-001
        titel: Kurzer Titel der Regel
        bereich: fslogix
        gilt_fuer: citrix-worker
        pfad: fslogix/HKLM\SOFTWARE\FSLogix\Profiles/Enabled
        vergleich: gleich
        sollwert: 1
        schwere: hoch
        begruendung: Warum das wichtig ist.
        massnahme: Was zu tun ist.
        quelle: https://example.com/quelle
        stand_der_quelle: 2026-12-26
        """;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private void Schreibe(string yaml, string datei = "a.yaml") => File.WriteAllText(Path.Combine(_ordner, datei), yaml);

    private static string Ohne(string feld) =>
        string.Join('\n', Gueltig.Split('\n').Where(z => !z.StartsWith(feld + ":", StringComparison.Ordinal)));

    private static string Mit(string feld, string wert) => Ohne(feld) + $"\n{feld}: {wert}\n";

    private Regelsatz Laden() => RegelLader.Laden(_ordner);

    private void ErwarteFehler(string grund)
    {
        var satz = Laden();
        Assert.Empty(satz.Regeln);
        Assert.Equal(new Regelfehler("a.yaml", grund), Assert.Single(satz.Fehler));
    }

    [Fact]
    public void Gueltige_Regel_wird_geladen()
    {
        Schreibe(Gueltig);
        File.WriteAllText(Path.Combine(_ordner, "STAND"), "1.0\n");
        var satz = Laden();
        Assert.Empty(satz.Fehler);
        Assert.Equal("1.0", satz.Stand);
        var r = Assert.Single(satz.Regeln);
        Assert.Equal("FSL-001", r.Id);
        Assert.Equal(Schwere.Hoch, r.Schwere);
        Assert.Equal(Vergleich.Gleich, r.Pruefung!.Vergleich);
        Assert.Equal([@"fslogix/HKLM\SOFTWARE\FSLogix\Profiles/Enabled"], r.Pruefung!.Pfade);
        Assert.Equal(["1"], r.Pruefung!.Sollwerte);
        Assert.Equal(new DateOnly(2026, 12, 26), r.GeprueftAm);
        Assert.Empty(r.NurWenn);
        Assert.Null(r.Standardwert);
        Assert.False(r.Erfahrungswert);
    }

    [Fact]
    public void Protokoll_nur_bei_Ereignissen_und_nur_bekannte()
    {
        const string ereignis = """
            id: EVT-900
            titel: Titel
            bereich: ereignis
            gilt_fuer: citrix-worker
            ereignis: disk/157
            ab: schwelle
            schwere: mittel
            begruendung: Weil.
            massnahme: Tun.
            quelle: https://example.com/quelle
            stand_der_quelle: 2026-12-26
            protokoll: 
            """;
        Schreibe(ereignis + "System");
        Assert.Equal("System", Assert.Single(Laden().Regeln).Ereignis!.Protokoll);
        Schreibe(ereignis + "Security");
        ErwarteFehler("Unbekannter Wert für protokoll: Security");
        Schreibe(Gueltig + "\nprotokoll: System");
        ErwarteFehler("Feld protokoll passt nur zu bereich: ereignis");
    }

    [Fact]
    public void Wahlfreie_Felder_werden_gelesen()
    {
        Schreibe(Gueltig + """

            standardwert: 0
            erfahrungswert: true
            nur_wenn:
              pfad: version/Windows/EditionID
              vergleich: enthaelt
              sollwert: ServerDatacenter
            """);
        var r = Assert.Single(Laden().Regeln);
        Assert.Equal("0", r.Standardwert);
        Assert.True(r.Erfahrungswert);
        var b = Assert.Single(r.NurWenn);
        Assert.Equal(Vergleich.Enthaelt, b.Vergleich);
        Assert.Equal(["ServerDatacenter"], b.Sollwerte);
    }

    [Fact]
    public void Nur_wenn_darf_eine_Liste_sein()
    {
        Schreibe(Gueltig + """

            nur_wenn:
              - { pfad: version/Windows/A, vergleich: gleich, sollwert: 1 }
              - { pfad: version/Windows/B, vergleich: mindestens, sollwert: 2, standardwert: 0 }
            """);
        Assert.Equal(["version/Windows/A", "version/Windows/B"], Assert.Single(Laden().Regeln).NurWenn.Select(b => Assert.Single(b.Pfade)));
    }

    [Theory]
    [InlineData("nur_wenn: []")]
    [InlineData("nur_wenn: [Server]")]
    [InlineData("nur_wenn: Server")]
    public void Unbrauchbares_nur_wenn(string zeile) { Schreibe(Gueltig + "\n" + zeile + "\n"); ErwarteFehler("nur_wenn braucht pfad, vergleich und sollwert"); }

    [Fact]
    public void Schritte_Pruefbefehl_Risiko_und_Aufwand()
    {
        Schreibe(Gueltig + "\nschritte: [Zuerst, Danach]\npruefbefehl: Get-MpPreference | Select-Object PUAProtection\nrisiko: Klein\naufwand: mittel\n");
        var r = Assert.Single(RegelLader.Laden(_ordner).Regeln);
        Assert.Equal(["Zuerst", "Danach"], r.Schritte!);
        Assert.Equal(("Get-MpPreference | Select-Object PUAProtection", "Klein", Aufwand.Mittel), (r.Pruefbefehl, r.Risiko, r.Aufwand));
    }

    [Theory]
    [InlineData("aufwand: riesig", "Unbekannter Wert für aufwand: riesig")]
    [InlineData("pruefbefehl: Set-MpPreference -PUAProtection 1", "Feld pruefbefehl darf nur lesen")]
    [InlineData("pruefbefehl: Get-ADUser x | Remove-ADUser", "Feld pruefbefehl darf nur lesen")]
    [InlineData("pruefbefehl: Get-Item x; reg delete y", "Feld pruefbefehl darf nur lesen")]
    [InlineData("herkunft: {richtlinie: X}", "Feld herkunft passt nur zu bereich: defender")]
    [InlineData("anzeige: {werte: {'1': ein}}", "Feld fehlt: anzeige.name")]
    [InlineData("anzeige: {name: Beispiel, werte: {'0': aus}}", "anzeige.werte nennt den Sollwert nicht: 1")]
    [InlineData("anzeige: {name: Beispiel, werte: {'1': ein}, einheit: [Tag, Tage]}", "anzeige braucht entweder werte oder einheit")]
    [InlineData("anzeige: {name: Beispiel, einheit: [Tag]}", "anzeige.einheit braucht Einzahl und Mehrzahl")]
    [InlineData("anzeige: {name: Beispiel, wort: x}", "Unbekanntes Feld: anzeige.wort")]
    public void Unbrauchbare_neue_Felder(string zeile, string grund) { Schreibe(Gueltig + "\n" + zeile + "\n"); ErwarteFehler(grund); }

    [Fact]
    public void Ohne_Quelle_wird_nicht_geladen() { Schreibe(Ohne("quelle")); ErwarteFehler("Quelle fehlt"); }

    [Fact]
    public void Ohne_Stand_der_Quelle_wird_nicht_geladen() { Schreibe(Ohne("stand_der_quelle")); ErwarteFehler("Stand der Quelle fehlt"); }

    [Theory]
    [InlineData("http://example.com/quelle")]
    [InlineData("Handbuch Seite 3")]
    public void Quelle_muss_https_sein(string quelle) { Schreibe(Mit("quelle", quelle)); ErwarteFehler("Quelle ist keine https-Adresse"); }

    [Theory]
    [InlineData("stand_der_quelle", "26.12.2026", "Stand der Quelle ist kein Datum in der Form 2026-12-26")]
    [InlineData("schwere", "schlimm", "Unbekannter Wert für schwere: schlimm")]
    [InlineData("schwere", "0", "Unbekannter Wert für schwere: 0")]
    [InlineData("vergleich", "ungefaehr", "Unbekannter Wert für vergleich: ungefaehr")]
    [InlineData("bereich", "drucker", "Unbekannter Wert für bereich: drucker")]
    [InlineData("gilt_fuer", "alle", "Unbekannter Wert für gilt_fuer: alle")]
    [InlineData("gilt_fuer", "[]", "Feld fehlt: gilt_fuer")]
    [InlineData("gilt_fuer", "[citrix-worker, alle]", "Unbekannter Wert für gilt_fuer: alle")]
    [InlineData("gilt_fuer", "[citrix-worker, citrix-worker]", "Feld gilt_fuer nennt einen Wert doppelt")]
    [InlineData("gilt_fuer", "[citrix-worker, entra-id]", "gilt_fuer als Liste geht nur für citrix-worker und server")]
    [InlineData("gilt_fuer", "server", "server passt nur zu bereich: defender, version, zustand, absicherung oder ereignis")]
    [InlineData("erfahrungswert", "vielleicht", "Unbekannter Wert für erfahrungswert: vielleicht")]
    public void Falsche_Werte_sind_Fehler(string feld, string wert, string grund) { Schreibe(Mit(feld, wert)); ErwarteFehler(grund); }

    [Theory]
    [InlineData("id")]
    [InlineData("titel")]
    [InlineData("pfad")]
    [InlineData("sollwert")]
    [InlineData("massnahme")]
    public void Fehlendes_Pflichtfeld_wird_genannt(string feld) { Schreibe(Ohne(feld)); ErwarteFehler($"Feld fehlt: {feld}"); }

    [Fact]
    public void Anzahl_braucht_eine_pruefbare_Vorgabe()
    {
        Schreibe(Mit("vergleich", "anzahl").Replace("sollwert: 1", "sollwert: wenige"));
        ErwarteFehler("Sollwert für anzahl muss die Form 3, <=3 oder >=3 haben");
    }

    [Theory]
    [InlineData("mindestens")]
    [InlineData("hoechstens")]
    [InlineData("anzahl")]
    public void Grenzen_haben_genau_einen_Sollwert(string vergleich)
    {
        Schreibe(Mit("vergleich", vergleich).Replace("sollwert: 1", "sollwert: [1, 2]"));
        ErwarteFehler($"{vergleich} braucht genau einen Sollwert");
    }

    [Fact]
    public void Pfad_nennt_Bereich_und_Einstellung()
    {
        Schreibe(Mit("pfad", "Enabled"));
        ErwarteFehler("Pfad braucht die Form bereich/einstellung: Enabled");
    }

    [Fact]
    public void Fehlt_kommt_ohne_Sollwert_aus()
    {
        Schreibe(Ohne("sollwert").Replace("vergleich: gleich", "vergleich: fehlt"));
        Assert.Empty(Assert.Single(Laden().Regeln).Pruefung!.Sollwerte);
    }

    private const string Ereignisregel = """
        id: EVT-020
        titel: Unerwarteter Neustart
        bereich: ereignis
        gilt_fuer: citrix-worker
        ereignis: [Microsoft-Windows-Kernel-Power/41, EventLog/6008]
        ab: schwelle
        zaehlweise: hoechste
        schwere: hoch
        begruendung: Warum das wichtig ist.
        massnahme: Was zu tun ist.
        quelle: https://example.com/quelle
        stand_der_quelle: 2026-12-26
        """;

    private const string Ausnahme = """
        art: ausnahme
        id: AUS-002
        ereignis: NETLOGON/5719
        code: "0xC00000E5"
        nur_auf: server-2025
        quelle: https://example.com/quelle
        stand_der_quelle: 2026-12-26
        """;

    [Fact]
    public void Ereignisregel_wird_geladen()
    {
        Schreibe(Ereignisregel);
        Schreibe(Ereignisregel.Replace("EVT-020", "EVT-021").Replace("ab: schwelle", "ab: 1").Replace("zaehlweise: hoechste", "nicht_neben: Application Error/1000"), "b.yaml");
        var satz = Laden();
        Assert.Empty(satz.Fehler);
        var (a, b) = (satz.Regeln[0], satz.Regeln[1]);
        Assert.Equal([new("Microsoft-Windows-Kernel-Power", 41), new("EventLog", 6008)], a.Ereignis!.Ereignisse);
        Assert.Equal((false, Zaehlweise.Hoechste, null), (a.Ereignis.AbEinem, a.Ereignis.Zaehlweise, a.Ereignis.NichtNeben));
        Assert.Equal((true, Zaehlweise.Summe, new EreignisId("Application Error", 1000)), (b.Ereignis!.AbEinem, b.Ereignis.Zaehlweise, b.Ereignis.NichtNeben));
        Assert.Null(a.Pruefung);
        Assert.All(satz.Regeln, r => Assert.True(r.Erfahrungswert));
    }

    [Fact]
    public void Voraussetzung_mit_Standardwert()
    {
        const string voraussetzung = "nur_wenn: { pfad: defender/Art, vergleich: gleich, sollwert: 1, standardwert: 0 }";
        Schreibe(Gueltig.Replace("FSL-001", "FSL-009") + "\n" + voraussetzung + "\n");
        Schreibe(Ereignisregel + "\n" + voraussetzung + "\n", "b.yaml");
        var satz = Laden();
        Assert.Empty(satz.Fehler);
        Assert.All(satz.Regeln, r => Assert.Equal("0", Assert.Single(r.NurWenn).Standardwert));
    }

    [Theory]
    [InlineData("ab: schwelle", "ab: schwelle\npfad: ereignis/Gruppen", "Feld pfad passt nicht zu einer Ereignisregel")]
    [InlineData("ab: schwelle", "ab: schwelle\nerfahrungswert: false", "Feld erfahrungswert passt nicht zu einer Ereignisregel")]
    [InlineData("[Microsoft-Windows-Kernel-Power/41, EventLog/6008]", "Application Error", "Ereignis braucht die Form Quelle/ID: Application Error")]
    [InlineData("[Microsoft-Windows-Kernel-Power/41, EventLog/6008]", "Application Error/x", "Ereignis braucht die Form Quelle/ID: Application Error/x")]
    [InlineData("ereignis: [Microsoft-Windows-Kernel-Power/41, EventLog/6008]", "", "Feld fehlt: ereignis")]
    [InlineData("ab: schwelle", "ab: 5", "Unbekannter Wert für ab: 5")]
    [InlineData("ab: schwelle", "", "Feld fehlt: ab")]
    [InlineData("citrix-worker", "verwaltungsserver", "Ereignisregeln gelten für citrix-worker oder server, nicht für beide")]
    [InlineData("gilt_fuer: citrix-worker", "gilt_fuer: [citrix-worker, server]", "Ereignisregeln gelten für citrix-worker oder server, nicht für beide")]
    public void Falsche_Ereignisregel(string alt, string neu, string grund) { Schreibe(Ereignisregel.Replace(alt, neu)); ErwarteFehler(grund); }

    [Fact]
    public void Ereignis_nur_im_Bereich_ereignis() { Schreibe(Gueltig + "\nereignis: Application Error/1000\n"); ErwarteFehler("Feld ereignis passt nur zu bereich: ereignis"); }

    [Fact]
    public void Ausnahme_wird_geladen()
    {
        Schreibe(Ausnahme);
        var satz = Laden();
        Assert.Empty(satz.Fehler);
        Assert.Empty(satz.Regeln);
        Assert.Equal([new("AUS-002", new("NETLOGON", 5719), "0xC00000E5", null, Geraeteart.Server2025, "https://example.com/quelle", new(2026, 12, 26))], satz.Ausnahmen);
        Assert.Equal(["AUS-002"], RegelLader.Veraltet(satz, new DateOnly(2027, 12, 26), 180));
    }

    [Theory]
    [InlineData("quelle: https://example.com/quelle", "", "Quelle fehlt")]
    [InlineData("nur_auf: server-2025", "nur_auf: server-1999", "Unbekannter Wert für nur_auf: server-1999")]
    [InlineData("nur_auf: server-2025", "schwere: hoch", "Unbekanntes Feld: schwere")]
    [InlineData("code: \"0xC00000E5\"", "", "Eine Ausnahme braucht code oder textklasse")]
    [InlineData("art: ausnahme", "art: regel", "Unbekannter Wert für art: regel")]
    public void Falsche_Ausnahme(string alt, string neu, string grund) { Schreibe(Ausnahme.Replace(alt, neu)); ErwarteFehler(grund); }

    [Fact]
    public void Regel_und_Ausnahme_mit_gleicher_Id()
    {
        Schreibe(Gueltig, "a.yaml");
        Schreibe(Ausnahme.Replace("AUS-002", "FSL-001"), "b.yaml");
        var satz = Laden();
        Assert.Equal((0, 0, 2), (satz.Regeln.Count, satz.Ausnahmen.Count, satz.Fehler.Count));
    }

    [Fact]
    public void Doppelte_Id_ist_ein_Fehler()
    {
        Schreibe(Gueltig, "a.yaml");
        Schreibe(Mit("id", "fsl-001"), "b.yaml");
        var satz = Laden();
        Assert.Empty(satz.Regeln);
        Assert.Equal(["a.yaml", "b.yaml"], satz.Fehler.Select(f => f.Datei));
        Assert.All(satz.Fehler, f => Assert.Equal("Regel-ID FSL-001 ist doppelt", f.Grund));
    }

    [Fact]
    public void Unbekanntes_Feld_ist_ein_Fehler() { Schreibe(Gueltig + "\nschwehre: hoch\n"); ErwarteFehler("Unbekanntes Feld: schwehre"); }

    [Fact]
    public void Unbekanntes_Feld_in_nur_wenn_ist_ein_Fehler()
    {
        Schreibe(Gueltig + "\nnur_wenn:\n  pfad: a/b\n  vergleich: gleich\n  sollwert: 1\n  soll: 2\n");
        ErwarteFehler("Unbekanntes Feld: nur_wenn.soll");
    }

    [Fact]
    public void Kaputte_Datei_stoppt_die_uebrigen_nicht()
    {
        Schreibe("id: [offen", "a.yaml");
        Schreibe("", "b.yaml");
        Schreibe(Gueltig, "c.yaml");
        var satz = Laden();
        Assert.Single(satz.Regeln);
        Assert.Equal(["a.yaml", "b.yaml"], satz.Fehler.Select(f => f.Datei));
        Assert.All(satz.Fehler, f => Assert.StartsWith("Datei ist nicht lesbar", f.Grund));
    }

    [Fact]
    public void Pfad_und_Sollwert_duerfen_Listen_sein()
    {
        Schreibe(Ohne("pfad").Replace("sollwert: 1", "sollwert: [1, 2.10]") + "\npfad:\n  - a/b\n  - c/d\n");
        var r = Assert.Single(Laden().Regeln);
        Assert.Equal(["a/b", "c/d"], r.Pruefung!.Pfade);
        Assert.Equal(["1", "2.10"], r.Pruefung!.Sollwerte);
    }

    [Fact]
    public void Reihenfolge_ist_nach_Id()
    {
        Schreibe(Gueltig, "a.yaml");
        Schreibe(Mit("id", "DEF-002"), "b.yaml");
        Assert.Equal(["DEF-002", "FSL-001"], Laden().Regeln.Select(r => r.Id));
    }

    [Theory]
    [InlineData(180, 0)]
    [InlineData(181, 1)]
    public void Veraltet_ab_Tag_181(int tage, int erwartet)
    {
        Schreibe(Gueltig);
        Assert.Equal(erwartet, RegelLader.Veraltet(Laden(), new DateOnly(2026, 12, 26).AddDays(tage), 180).Count);
    }

    [Fact]
    public void Fehlender_Ordner_wird_gemeldet() =>
        Assert.Throws<DirectoryNotFoundException>(() => RegelLader.Laden(Path.Combine(_ordner, "gibt-es-nicht")));

    [Fact]
    public void Mitgelieferte_Regeln_sind_alle_gueltig()
    {
        var satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
        Assert.Empty(satz.Fehler);
        Assert.NotEmpty(satz.Stand);
    }

    [Fact]
    public void Regel_mit_Einzelheiten_wird_geladen()
    {
        Schreibe(Gueltig + "\neinzelheiten: fslogix/Konten/Namen\n");
        Assert.Equal("fslogix/Konten/Namen", Assert.Single(Laden().Regeln).Einzelheiten);
    }

    [Theory]
    [InlineData("defender/Konten/Namen")]
    [InlineData("fslogix")]
    public void Einzelheiten_aus_anderem_Bereich_werden_abgelehnt(string pfad)
    {
        Schreibe(Gueltig + $"\neinzelheiten: {pfad}\n");
        ErwarteFehler("Feld einzelheiten braucht einen Pfad im gleichen Bereich wie pfad");
    }
}
