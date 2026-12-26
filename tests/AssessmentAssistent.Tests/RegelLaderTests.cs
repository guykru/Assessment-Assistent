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
        geprueft_am: 2026-12-26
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
        Assert.Equal(Vergleich.Gleich, r.Pruefung.Vergleich);
        Assert.Equal([@"fslogix/HKLM\SOFTWARE\FSLogix\Profiles/Enabled"], r.Pruefung.Pfade);
        Assert.Equal(["1"], r.Pruefung.Sollwerte);
        Assert.Equal(new DateOnly(2026, 12, 26), r.GeprueftAm);
        Assert.Null(r.NurWenn);
        Assert.Null(r.Standardwert);
        Assert.False(r.Erfahrungswert);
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
        Assert.Equal(Vergleich.Enthaelt, r.NurWenn!.Vergleich);
        Assert.Equal(["ServerDatacenter"], r.NurWenn.Sollwerte);
    }

    [Fact]
    public void Ohne_Quelle_wird_nicht_geladen() { Schreibe(Ohne("quelle")); ErwarteFehler("Quelle fehlt"); }

    [Fact]
    public void Ohne_Pruefdatum_wird_nicht_geladen() { Schreibe(Ohne("geprueft_am")); ErwarteFehler("Prüfdatum fehlt"); }

    [Theory]
    [InlineData("http://example.com/quelle")]
    [InlineData("Handbuch Seite 3")]
    public void Quelle_muss_https_sein(string quelle) { Schreibe(Mit("quelle", quelle)); ErwarteFehler("Quelle ist keine https-Adresse"); }

    [Theory]
    [InlineData("geprueft_am", "26.12.2026", "Prüfdatum ist kein Datum in der Form 2026-12-26")]
    [InlineData("schwere", "schlimm", "Unbekannter Wert für schwere: schlimm")]
    [InlineData("schwere", "0", "Unbekannter Wert für schwere: 0")]
    [InlineData("vergleich", "ungefaehr", "Unbekannter Wert für vergleich: ungefaehr")]
    [InlineData("bereich", "drucker", "Unbekannter Wert für bereich: drucker")]
    [InlineData("gilt_fuer", "alle", "Unbekannter Wert für gilt_fuer: alle")]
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
        Assert.Empty(Assert.Single(Laden().Regeln).Pruefung.Sollwerte);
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
        Assert.Equal(["a/b", "c/d"], r.Pruefung.Pfade);
        Assert.Equal(["1", "2.10"], r.Pruefung.Sollwerte);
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
}
