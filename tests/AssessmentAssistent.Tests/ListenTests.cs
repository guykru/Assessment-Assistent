using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Tests;

public sealed class ListenTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-listen-").FullName;

    private const string Gueltig = """
        termine:
          - id: SUP-001
            produkt: Beispiel 1
            programm: Beispiel*
            version_beginnt: "1."
            termin: 2027-03
            hinweis: Erfundener Hinweis
            quelle: https://learn.microsoft.com/erfunden
            geprueft_am: 2026-12-26
        ohne_termin:
          - name: Beispielfamilie
            programm: Beispiel*
        """;

    private const string Ballast = """
        dienste: [A, B]
        aufgaben: [C]
        quelle: https://learn.microsoft.com/erfunden
        geprueft_am: 2026-12-26
        """;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private Listen Lade(string termine, string ballast = Ballast)
    {
        File.WriteAllText(Path.Combine(_ordner, "support-ende.yaml"), termine);
        File.WriteAllText(Path.Combine(_ordner, "ballast.yaml"), ballast);
        return Listen.Laden(_ordner);
    }

    private static Listen Mitgeliefert() => Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen"));

    /// <summary>Ohne die Listen startet die App nicht. Die Pakete zählen ihre Ordner einzeln auf.</summary>
    [Theory]
    [InlineData("Dockerfile", "COPY {0}/ {0}/")]
    [InlineData(".dockerignore", "!{0}/")]
    [InlineData("installer/mac/bauen.sh", "$bau/programm/{0}\"")]
    public void Jedes_Paket_enthaelt_alle_mitgelieferten_Ordner(string datei, string eintrag)
    {
        var wurzel = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(wurzel.FullName, "Dockerfile"))) wurzel = wurzel.Parent!;
        var text = File.ReadAllText(Path.Combine(wurzel.FullName, datei));
        foreach (var ordner in new[] { "regeln", "listen", "demo", "sammler" }) Assert.Contains(string.Format(eintrag, ordner), text);
    }

    [Fact]
    public void Termin_nur_mit_Monat_endet_am_letzten_Tag()
    {
        var t = Assert.Single(Lade(Gueltig).Termine);
        Assert.Equal((2027, 3, null, new DateOnly(2027, 3, 31)), (t.Jahr, t.Monat, t.Tag, t.Letzter));
        Assert.Equal("Erfundener Hinweis", t.Hinweis);
        Assert.Equal(new DateOnly(2027, 1, 12), Assert.Single(Lade(Gueltig.Replace("2027-03", "2027-01-12")).Termine).Letzter);
    }

    [Theory]
    [InlineData("    quelle: https://learn.microsoft.com/erfunden\n", "", "Feld fehlt: quelle")]
    [InlineData("https://learn", "http://learn", "Quelle ist keine https-Adresse")]
    [InlineData("    geprueft_am: 2026-12-26", "", "Feld fehlt: geprueft_am")]
    [InlineData("termin: 2027-03", "termin: März", "Termin braucht die Form 2027-03 oder 2027-03-31")]
    [InlineData("    programm: Beispiel*\n    version", "    version", "Genau eines von")]
    [InlineData("programm: Beispiel*\n    version", "programm: Beispiel*\n    windows_build: 1\n    version", "Genau eines von")]
    [InlineData("hinweis:", "hinweiss:", "Unbekanntes Feld: hinweiss")]
    public void Fehlerhafter_Eintrag_bricht_das_Laden_ab(string alt, string neu, string grund)
    {
        var yaml = Gueltig.ReplaceLineEndings("\n");
        Assert.Contains(alt, yaml);
        var e = Assert.Throws<InvalidDataException>(() => Lade(yaml.Replace(alt, neu)));
        Assert.Contains("support-ende.yaml", e.Message);
        Assert.Contains("SUP-001", e.Message);
        Assert.Contains(grund, e.Message);
    }

    [Fact]
    public void Ballast_braucht_Quelle_und_Pruefdatum() =>
        Assert.Contains("ballast.yaml", Assert.Throws<InvalidDataException>(() => Lade(Gueltig, Ballast.Replace("quelle:", "xquelle:"))).Message);

    [Fact]
    public void Doppelte_ID_wird_abgelehnt() =>
        Assert.Contains("doppelt", Assert.Throws<InvalidDataException>(() => Lade(Gueltig.Replace("ohne_termin:", Gueltig[Gueltig.IndexOf("  - id", StringComparison.Ordinal)..Gueltig.IndexOf("ohne_termin", StringComparison.Ordinal)] + "ohne_termin:"))).Message);

    [Fact]
    public void Mitgelieferte_Listen_stammen_von_den_Herstellern()
    {
        var l = Mitgeliefert();
        Assert.All(l.Termine, t => Assert.Contains(new Uri(t.Quelle).Host, new[] { "learn.microsoft.com", "support.citrix.com" }));
        Assert.Equal("learn.microsoft.com", new Uri(l.Ballast.Quelle).Host);
        Assert.Equal((31, 29), (l.Ballast.Dienste.Distinct().Count(), l.Ballast.Aufgaben.Distinct().Count()));
    }

    [Theory]
    [InlineData("Windows Server 2016", "2027-01-12")]
    [InlineData("Windows Server 2019", "2029-01-09")]
    [InlineData("Windows Server 2022", "2031-10-14")]
    [InlineData("Windows Server 2025", "2034-11-14")]
    [InlineData("Windows 10 22H2", "2025-10-14")]
    [InlineData("Windows 11 23H2", "2026-11-10")]
    [InlineData("Windows 11 24H2", "2027-10-12")]
    [InlineData("Windows 11 25H2", "2028-10-10")]
    [InlineData("Windows 11 26H1", "2029-03-13")]
    [InlineData("Windows 11 26H2", "2029-10-09")]
    [InlineData("Microsoft 365 Apps auf Windows Server 2016", "2025-10-14")]
    [InlineData("Microsoft 365 Apps auf Windows Server 2019", "2025-10-14")]
    [InlineData("Microsoft 365 Apps auf Windows Server 2022", "2026-10-31")]
    [InlineData("Microsoft 365 Apps auf Windows Server 2025", "2029-10-31")]
    [InlineData("Office 2016", "2025-10-14")]
    [InlineData("Office 2019", "2025-10-14")]
    [InlineData("Office LTSC 2021", "2026-10-13")]
    [InlineData("Klassisches Teams", "2025-07-01")]
    [InlineData("Citrix VDA 2203 LTSR", "2027-03-31")]
    public void Mitgelieferter_Termin(string produkt, string termin) =>
        Assert.Equal(DateOnly.Parse(termin, CultureInfo.InvariantCulture), Assert.Single(Mitgeliefert().Termine, t => t.Produkt == produkt).Letzter);

    [Fact]
    public void Alte_Pruefdaten_werden_gemeldet()
    {
        var l = Lade(Gueltig);
        Assert.Empty(l.Veraltet(new(2027, 6, 24), 180));
        Assert.Equal(["SUP-001", "Liste Ballast", "Voraussetzungen Teams", "Quellen Betrieb"], l.Veraltet(new(2027, 6, 25), 180));
    }

    [Fact]
    public async Task Seite_Regeln_meldet_auch_alte_Listen()
    {
        await using var app = new AppFactory { Listenordner = _ordner };
        Lade(Gueltig.Replace("2026-12-26", "2020-01-01"));
        var r = await app.Client().GetFromJsonAsync<JsonElement>("/api/regeln");
        Assert.Contains("SUP-001", r.GetProperty("veraltet").EnumerateArray().Select(x => x.GetString()));
    }
}
