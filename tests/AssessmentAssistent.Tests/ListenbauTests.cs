using System.Text.Json;
using AssessmentAssistent.Sicherheit;

namespace AssessmentAssistent.Tests;

/// <summary>Erfundene Einträge im Format des CVE-Verzeichnisses.</summary>
public sealed class ListenbauTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-listenbau-").FullName;
    private static readonly DateTime Jetzt = new(2026, 12, 30, 4, 37, 0, DateTimeKind.Utc);
    private int _nummer;

    private const string Produkte = """
        programme:
          - id: PRG-001
            name: Beispiel System
            art: windows
            weg: automatisch
            cve: { aussteller: [beispiel], hersteller: [Beispiel], produkte: [{ name: "System Server*", nur: "Server*" }, { name: "System 1*", nur: Client }] }
            quellen: [hersteller.example]
          - id: PRG-002
            name: Beispiel Browser
            art: programm
            erkennen: [Beispiel Browser]
            hersteller: "Beispiel*"
            weg: automatisch
            cve: { aussteller: [beispiel], hersteller: [Beispiel], produkte: [{ name: Browser }] }
            quellen: [hersteller.example]
            winget: [{ kennung: Beispiel.Browser.ESR, nur: "140.*" }, { kennung: Beispiel.Browser }]
          - id: PRG-003
            name: Beispiel Packer
            art: programm
            erkennen: ["Packer *"]
            hersteller: "*"
            weg: von-hand
            cve: { aussteller: ["*"], hersteller: [Packer], produkte: [{ name: Packer }] }
            quellen: [hersteller.example]
          - id: PRG-004
            name: Beispiel Notiz
            art: programm
            erkennen: ["Notiz*"]
            hersteller: "*"
            weg: hinweis
            hinweis: Erfundener Grund
        """;

    private const string Meldungen = """
        meldungen:
          - produkt: PRG-003
            veroeffentlicht: 2026-06-01
            cves: [CVE-0000-9001, CVE-0000-9002]
            cvss: 6.1
            fassungen:
              - { behoben_ab: "2.5" }
              - { von: "3.0", behoben_ab: "3.0.1", unsicher: "Hotfix ist nicht sichtbar" }
            quelle: https://hersteller.example/2-5
            stand_der_quelle: 2026-06-02
          - produkt: PRG-003
            veroeffentlicht: 2026-07-14
            sammelt: true
            fassungen:
              - { nennt: "2u", behoben_ab: "2.6", empfohlen: "2.6 vom Juli" }
              - { nennt: "3.", von: "3.0", behoben_ab: "3.1" }
            quelle: https://hersteller.example/juli
            stand_der_quelle: 2026-07-14
        ausgeschlossen:
          - { produkt: PRG-003, cve: CVE-0000-9009, grund: Nur für Mac, quelle: "https://hersteller.example/mac", stand_der_quelle: 2026-07-14 }
        """;

    public ListenbauTests()
    {
        Directory.CreateDirectory(Path.Combine(_ordner, "listen"));
        Directory.CreateDirectory(Path.Combine(_ordner, "cves", "0000", "0xxx"));
        File.WriteAllText(Path.Combine(_ordner, "listen", "programme.yaml"), Produkte);
        File.WriteAllText(Path.Combine(_ordner, "listen", "luecken-von-hand.yaml"), Meldungen);
        Schreibe("kev.json", """{ "vulnerabilities": [ { "cveID": "CVE-0000-0002" }, { "cveID": "CVE-0000-9002" } ] }""");
        Schreibe("winget.json", """{ "Beispiel.Browser": ["9.0", "150.0.1", "151.0-beta", "149.0"], "Beispiel.Browser.ESR": ["128.5", "140.10.1", "153.0"] }""");
        // Damit die Quellen der automatischen Produkte nie leer sind
        Eintrag("Browser", Bereich("1.0", "2.0"));
        Eintrag("System Server 1", Bereich("1.0", "2.0"));
    }

    public void Dispose() => Directory.Delete(_ordner, true);

    private void Schreibe(string name, string inhalt) => File.WriteAllText(Path.Combine(_ordner, name), inhalt);

    private static object Bereich(string von, string bis) => new { status = "affected", version = von, lessThan = bis };

    private string Eintrag(string produkt, params object[] versionen) => Schreibe(produkt, versionen);

    private string Schreibe(string produkt, object[] versionen, string? id = null, string aussteller = "beispiel", string hersteller = "Beispiel", string stand = "PUBLISHED", string datum = "2026-05-12T17:00:00.000Z",
        double? cvss = 8.8, double? cisa = null, string? quelle = "https://hersteller.example/meldung", string[]? plattformen = null, string standard = "unaffected")
    {
        id ??= $"CVE-0000-{++_nummer:0000}";
        object[] Wert(double? w) => w is null ? [] : [new { cvssV3_1 = new { baseScore = w } }];
        var eintrag = new
        {
            cveMetadata = new { cveId = id, state = stand, assignerShortName = aussteller, datePublished = datum, dateUpdated = "2026-06-03T10:00:00.000Z" },
            containers = new
            {
                cna = new
                {
                    affected = new object[] { new { vendor = hersteller, product = produkt, platforms = plattformen ?? [], versions = versionen, defaultStatus = standard } },
                    metrics = Wert(cvss),
                    references = quelle is null ? new object[] { new { url = "https://fremd.example/x" } } : [new { url = "https://fremd.example/x" }, new { url = quelle }],
                },
                adp = new object[] { new { metrics = Wert(cisa) } },
            },
        };
        File.WriteAllText(Path.Combine(_ordner, "cves", "0000", "0xxx", id + ".json"), JsonSerializer.Serialize(eintrag));
        return id;
    }

    private (int Rueckgabe, string Ausgabe) Baue(string alt = "-")
    {
        using var aus = new StringWriter();
        var r = Listenbau.Ausfuehren(["sicherheitsliste", _ordner, Pfad("kev.json"), Pfad("winget.json"), alt, Pfad("ziel.json")], Pfad("listen"), aus, Jetzt);
        return (r, aus.ToString());
    }

    private string Pfad(string name) => Path.Combine(_ordner, name);

    private Produktstand Stand(string produkt)
    {
        var (r, ausgabe) = Baue();
        Assert.True(r == 0, ausgabe);
        return Sicherheitsliste.Lies(File.ReadAllBytes(Pfad("ziel.json")), Sicherheit.Produkte.Laden(Pfad("listen"))).Produkte.Single(p => p.Id == produkt);
    }

    private static string Fassungen(Luecke l) => string.Join(" | ", l.Fassungen.Select(f => $"{f.Bereich.Von}..{f.Bereich.Bis}{(f.Bereich.BisEingeschlossen ? "!" : "")} {f.BehobenAb}{(f.Nur is null ? "" : " nur " + f.Nur)}"));

    [Fact]
    public void Eintrag_des_Herstellers_mit_Zahlen_wird_zur_Luecke()
    {
        var id = Eintrag("Browser", Bereich("140.0", "140.10.1"));
        var stand = Stand("PRG-002");
        var l = stand.Luecken.Single(x => x.Cve == id);
        Assert.Equal("140.0..140.10.1 140.10.1", Fassungen(l));
        Assert.Equal((8.8m, false, new DateOnly(2026, 5, 12), "https://hersteller.example/meldung", new DateOnly(2026, 6, 3)), (l.Cvss, l.Ausgenutzt, l.Veroeffentlicht, l.Quelle, l.StandDerQuelle));
        Assert.Empty(stand.Offen);
    }

    [Theory]
    [InlineData("dritter", "1.0", "2.0")]
    [InlineData("beispiel", "0", "2402 LTSR")]
    [InlineData("beispiel", "-", null)]
    public void Fremde_oder_unlesbare_Eintraege_zaehlen_als_nicht_ausgewertet(string aussteller, string von, string? bis)
    {
        var id = Schreibe("Browser", [bis is null ? new { status = "affected", version = von } : Bereich(von, bis)], aussteller: aussteller);
        var stand = Stand("PRG-002");
        Assert.DoesNotContain(stand.Luecken, l => l.Cve == id);
        Assert.Equal([new Offenes(id, new(2026, 5, 12))], stand.Offen);
    }

    [Fact]
    public void Teils_lesbarer_Eintrag_zaehlt_an_beiden_Stellen()
    {
        var id = Eintrag("Browser", Bereich("5.0", "5.1"), new { status = "affected", version = "alt" });
        var stand = Stand("PRG-002");
        Assert.Equal("5.0..5.1 5.1", Fassungen(stand.Luecken.Single(l => l.Cve == id)));
        Assert.Equal(id, Assert.Single(stand.Offen).Cve);
    }

    [Fact]
    public void Zurueckgezogene_alte_und_fremde_Eintraege_zaehlen_nirgends()
    {
        Schreibe("Browser", [Bereich("1", "2 x")], stand: "REJECTED");
        Schreibe("Browser", [Bereich("1", "2 x")], datum: "2024-12-29T17:00:00.000Z");
        Schreibe("Browser", [Bereich("1", "2 x")], hersteller: "Andere Firma");
        Schreibe("Browser", [Bereich("1", "2 x")], plattformen: ["macOS", "Linux"]);
        Schreibe("Browser", [Bereich("1", "2-rc.1")]);
        var stand = Stand("PRG-002");
        Assert.Single(stand.Luecken);
        Assert.Empty(stand.Offen);
    }

    [Theory]
    [InlineData("< 8.9.8", "..8.9.8 8.9.8")]
    [InlineData(">= 8.9.4, < 8.9.6", "8.9.4..8.9.6 8.9.6")]
    [InlineData("= 8.9.6.1", "8.9.6.1..8.9.6.1! neuer als 8.9.6.1")]
    [InlineData("<= 8.9", "..8.9! neuer als 8.9")]
    [InlineData("7.3", "7.3..7.3! neuer als 7.3")]
    public void Ausdruecke_als_Version(string version, string erwartet)
    {
        var id = Eintrag("Browser", new { status = "affected", version });
        Assert.Equal(erwartet, Fassungen(Stand("PRG-002").Luecken.Single(l => l.Cve == id)));
    }

    [Fact]
    public void Letzte_betroffene_Version_mit_behobener_daneben()
    {
        var a = Eintrag("Browser", new { status = "affected", version = "0", lessThanOrEqual = "24.001.30362 (Win), 24.001.30360 (Mac)" }, new { status = "unaffected", version = "24.001.30365" });
        var b = Eintrag("Browser", new { status = "affected", version = "0", lessThanOrEqual = "24.001.30362" });
        var luecken = Stand("PRG-002").Luecken;
        Assert.Equal("..24.001.30362! 24.001.30365", Fassungen(luecken.Single(l => l.Cve == a)));
        Assert.Equal("..24.001.30362! neuer als 24.001.30362", Fassungen(luecken.Single(l => l.Cve == b)));
    }

    [Fact]
    public void Nur_nicht_betroffene_Versionen_je_Zweig()
    {
        object Frei(string version, string? bis = null) => bis is null ? new { status = "unaffected", version } : new { status = "unaffected", version, lessThanOrEqual = bis };
        var a = Schreibe("Browser", [Frei("150.0.1", "*"), Frei("140.10.1", "140.*"), Frei("115.30", "115.*")], standard: "affected");
        var b = Schreibe("Browser", [Frei("162")], standard: "unknown");
        var c = Schreibe("Browser", [Frei("162")]); // Alles unbetroffen: widerspricht sich
        var laufend = Stand("PRG-002");
        Assert.Equal("..150.0.1 150.0.1", Fassungen(laufend.Luecken.Single(l => l.Cve == a)));
        Assert.Equal("..162 162", Fassungen(laufend.Luecken.Single(l => l.Cve == b)));
        Assert.Equal(c, Assert.Single(laufend.Offen).Cve);

        // Der feste Zweig: Ältere, nicht mehr gepflegte Zweige nennt der Hersteller nicht. Ohne eigenen Eintrag ist er nicht betroffen.
        File.WriteAllText(Pfad("listen/programme.yaml"), Produkte.Replace("produkte: [{ name: Browser }]", "produkte: [{ name: Browser, zweige: fest }]"));
        var fest = Stand("PRG-002");
        var l = fest.Luecken.Single(x => x.Cve == a);
        Assert.Equal("..115 115.30 | 115..115.30 115.30 | 116..140 140.10.1 | 140..140.10.1 140.10.1", Fassungen(l));
        Assert.Equal([true, false, true, false], l.Fassungen.Select(f => f.Unsicher is not null));
        Assert.DoesNotContain(fest.Luecken, x => x.Cve == b);
        Assert.Equal(c, Assert.Single(fest.Offen).Cve);
    }

    private static string MitZweifel(Luecke l) => string.Join(" | ", l.Fassungen.Select(f => $"{f.Bereich.Von}..{f.Bereich.Bis}{(f.Unsicher is null ? "" : " ?")}"));

    [Fact]
    public void Zwei_behobene_Versionen_im_gleichen_Zweig_lassen_den_Zwischenraum_offen()
    {
        // Zum Beispiel Hotpatch und gewöhnliches Update bei Windows Server 2025
        var a = Eintrag("System Server 2", Bereich("10.0.26100.0", "10.0.26100.700"), Bereich("10.0.26100.0", "10.0.26100.500"));
        var l = Stand("PRG-001").Luecken.Single(x => x.Cve == a);
        Assert.Equal("10.0.26100.0..10.0.26100.500 | 10.0.26100.500..10.0.26100.700 ?", MitZweifel(l));
        Assert.Equal("Der Hersteller nennt für diesen Zweig zwei behobene Versionen: 10.0.26100.500 und 10.0.26100.700", l.Fassungen[1].Unsicher);

        object Frei(string version, string bis) => new { status = "unaffected", version, lessThanOrEqual = bis };
        var b = Schreibe("Browser", [Frei("140.15", "140.*"), Frei("140.13", "140.*"), Frei("153", "*")], standard: "affected");
        File.WriteAllText(Pfad("listen/programme.yaml"), Produkte.Replace("produkte: [{ name: Browser }]", "produkte: [{ name: Browser, zweige: fest }]"));
        Assert.Equal("..140 ? | 140..140.13 | 140.13..140.15 ?", MitZweifel(Stand("PRG-002").Luecken.Single(x => x.Cve == b)));
    }

    [Fact]
    public void Windows_mit_verwechseltem_Build()
    {
        // Windows 10 21H2 und 22H2 tragen dieselben Korrekturen, der Hersteller verwechselt den Build manchmal
        var a = Eintrag("System 10", Bereich("10.0.19044.0", "10.0.19043.6332"), Bereich("10.0.22621.0", "10.0.22631.5335"));
        var b = Eintrag("System 10", Bereich("10.0.17763.0", "10.0.14393.6332"));
        var c = Eintrag("System 10", Bereich("10.0.14393.0", "10.0.17763.6332"));
        var stand = Stand("PRG-001");
        Assert.Equal("10.0.19044.0..10.0.19044.6332 | 10.0.22621.0..10.0.22621.5335", MitZweifel(stand.Luecken.Single(l => l.Cve == a)));
        Assert.Equal([b, c], stand.Offen.Select(o => o.Cve));
    }

    [Fact]
    public void Eigener_Zweig_im_groesseren_Bereich()
    {
        // TeamViewer: alles vor 15.82, aber 15.64 für ältere Systeme ist schon ab 15.64.8 behoben
        var a = Eintrag("Browser", Bereich("15.0", "15.82"), Bereich("15.64.0 (Legacy)", "15.64.8  (Legacy)"), Bereich("14.7.0", "14.7.488"));
        Assert.Equal("14.7.0..14.7.488 | 15.0..15.64.0 | 15.64.0..15.64.8 | 15.65..15.82", MitZweifel(Stand("PRG-002").Luecken.Single(l => l.Cve == a)));
    }

    [Fact]
    public void Versionen_eines_anderen_Pakets_zaehlen_nicht()
    {
        // .NET nennt im gleichen Eintrag Versionen des SDK (10.0.403) und der Runtime (10.0.13)
        File.WriteAllText(Pfad("listen/programme.yaml"), Produkte.Replace("produkte: [{ name: Browser }]", "produkte: [{ name: Browser, ohne: \"*.*.???\" }]"));
        var a = Eintrag("Browser", Bereich("10.0.0", "10.0.403"), Bereich("10.0.0", "10.0.13"));
        var b = Eintrag("Browser", Bereich("10.0.0", "10.0.403"));
        var c = Eintrag("Browser", Bereich("9.0.0", "9.0.319"), Bereich("10.0.0", "10.0.13"));
        var stand = Stand("PRG-002");
        Assert.Equal("10.0.0..10.0.13", MitZweifel(stand.Luecken.Single(l => l.Cve == a)));
        Assert.Equal([b, c], stand.Offen.Select(o => o.Cve));
    }

    [Fact]
    public void Gleicher_Name_fuer_zwei_Zweige()
    {
        // Adobe: «Acrobat Reader» meint den fortlaufenden oder den festen Zweig, erkennbar an der Version
        File.WriteAllText(Pfad("listen/programme.yaml"), Produkte.Replace("produkte: [{ name: Browser }]", "produkte: [{ name: Browser, nur: \"*.*.2????\" }, { name: Browser, nur: \"*.*.3????\" }]"));
        var a = Eintrag("Browser", Bereich("0", "26.003.22210"));
        var b = Eintrag("Browser", Bereich("0", "24.001.30529"));
        var c = Eintrag("Browser", Bereich("0", "24.5"));
        var stand = Stand("PRG-002");
        Assert.Equal("..26.003.22210 26.003.22210 nur *.*.2????", Fassungen(stand.Luecken.Single(l => l.Cve == a)));
        Assert.Equal("..24.001.30529 24.001.30529 nur *.*.3????", Fassungen(stand.Luecken.Single(l => l.Cve == b)));
        Assert.Contains(c, stand.Offen.Select(o => o.Cve));
    }

    [Fact]
    public void Sammelmeldung_mit_Nachzueglern()
    {
        File.WriteAllText(Pfad("listen/luecken-von-hand.yaml"), Meldungen.Replace("sammelt: true", "sammelt: true\n    cves: [CVE-0000-9100]"));
        var a = Schreibe("Packer", [new { status = "affected", version = "Beispiel Packer:3.0.9" }], id: "CVE-0000-9100", hersteller: "Packer", datum: "2026-07-20T01:00:00.000Z");
        var b = Schreibe("Packer", [new { status = "affected", version = "Beispiel Packer:3.0.9" }], hersteller: "Packer", datum: "2026-07-14T20:00:00.000Z");
        var stand = Stand("PRG-003");
        Assert.Contains(a, stand.Luecken.Select(l => l.Cve));
        Assert.Equal("3.0..3.1 3.1", Fassungen(stand.Luecken.Single(l => l.Cve == b))); // Oracle stellt den Namen vor die Version
        Assert.Empty(stand.Offen);
    }

    [Fact]
    public void Server_und_Arbeitsplatz_bleiben_getrennt()
    {
        var a = Eintrag("System Server 2 (Core)", Bereich("10.0", "10.5"));
        var b = Eintrag("System 11", Bereich("10.0", "10.6"));
        var luecken = Stand("PRG-001").Luecken;
        Assert.Equal("10.0..10.5 10.5 nur Server*", Fassungen(luecken.Single(l => l.Cve == a)));
        Assert.Equal("10.0..10.6 10.6 nur Client", Fassungen(luecken.Single(l => l.Cve == b)));
    }

    [Fact]
    public void Eintrag_von_Hand_geht_vor()
    {
        Schreibe("Packer", [new { status = "affected", version = "2.4" }], id: "CVE-0000-9001", aussteller: "dritter", hersteller: "Packer", cvss: 9.9);
        Schreibe("Packer", [Bereich("0", "2.5")], id: "CVE-0000-9009", aussteller: "dritter", hersteller: "Packer");
        Schreibe("Packer", [Bereich("0", "2.5")], id: "CVE-0000-9010", aussteller: "dritter", hersteller: "Packer");
        var stand = Stand("PRG-003");
        Assert.Equal(["CVE-0000-9001", "CVE-0000-9002"], stand.Luecken.Select(l => l.Cve));
        Assert.All(stand.Luecken, l => Assert.Equal((6.1m, "https://hersteller.example/2-5", "..2.5 2.5 | 3.0..3.0.1 3.0.1"), (l.Cvss, l.Quelle, Fassungen(l))));
        Assert.Equal([false, true], stand.Luecken.Select(l => l.Ausgenutzt));
        Assert.Equal("Hotfix ist nicht sichtbar", stand.Luecken[0].Fassungen[1].Unsicher);
        Assert.Equal("CVE-0000-9010", Assert.Single(stand.Offen).Cve);
    }

    [Fact]
    public void Sammelmeldung_gilt_fuer_die_Eintraege_des_Tages_und_ihre_Zweige()
    {
        string Packer(string datum, params string[] versionen) => Schreibe("Packer", [.. versionen.Select(v => new { status = "affected", version = v })], aussteller: "beispiel", hersteller: "Packer", datum: datum, cvss: 7.4);
        var a = Packer("2026-07-14T20:00:00.000Z", "2u5", "3.0.9");
        var b = Packer("2026-07-15T01:00:00.000Z", "3.0.9");
        var c = Packer("2026-07-16T01:00:00.000Z", "2u5");
        var d = Packer("2026-07-14T20:00:00.000Z", "4.0");
        var stand = Stand("PRG-003");
        var luecke = stand.Luecken.Single(l => l.Cve == a);
        Assert.Equal("..2.6 2.6 vom Juli | 3.0..3.1 3.1", Fassungen(luecke));
        Assert.Equal((7.4m, new DateOnly(2026, 7, 14), "https://hersteller.example/juli"), (luecke.Cvss, luecke.Veroeffentlicht, luecke.Quelle));
        Assert.Equal("3.0..3.1 3.1", Fassungen(stand.Luecken.Single(l => l.Cve == b)));
        Assert.Equal([d, c], stand.Offen.Select(o => o.Cve));
    }

    [Fact]
    public void Bewertung_des_Herstellers_geht_der_von_Cisa_vor()
    {
        var a = Schreibe("Browser", [Bereich("3", "4")], cvss: 5.0, cisa: 9.8);
        var b = Schreibe("Browser", [Bereich("3", "4")], cvss: null, cisa: 9.8);
        var c = Schreibe("Browser", [Bereich("3", "4")], cvss: null);
        var luecken = Stand("PRG-002").Luecken.ToDictionary(l => l.Cve, l => l.Cvss);
        Assert.Equal((5.0m, 9.8m, null), (luecken[a], luecken[b], luecken[c]));
    }

    [Fact]
    public void Ohne_Quelle_des_Herstellers_gilt_der_Eintrag_als_nicht_ausgewertet()
    {
        var id = Schreibe("Browser", [Bereich("3", "4")], quelle: null);
        Assert.Equal(id, Assert.Single(Stand("PRG-002").Offen).Cve);
    }

    [Fact]
    public void Neuste_Version_je_Zweig_ohne_Vorabversionen()
    {
        var neuste = Stand("PRG-002").Neuste;
        Assert.Equal(["140.* 140.10.1", " 150.0.1"], neuste.Select(n => $"{n.Nur} {n.Version}"));
    }

    [Fact]
    public void Gleiche_Quellen_ergeben_die_gleiche_Datei()
    {
        Eintrag("Browser", Bereich("3", "4"));
        Assert.Equal(0, Baue().Rueckgabe);
        var erste = File.ReadAllBytes(Pfad("ziel.json"));
        Assert.Equal(0, Baue().Rueckgabe);
        Assert.Equal(erste, File.ReadAllBytes(Pfad("ziel.json")));
    }

    private void Verweigert(string grund, string alt = "-")
    {
        File.Delete(Pfad("ziel.json"));
        var (r, ausgabe) = Baue(alt);
        Assert.Equal(1, r);
        Assert.Contains(grund, ausgabe);
        Assert.False(File.Exists(Pfad("ziel.json")));
    }

    [Fact]
    public void Ploetzlich_weniger_als_die_Haelfte_bricht_ab()
    {
        string[] ids = [.. Enumerable.Range(0, 3).Select(_ => Eintrag("Browser", Bereich("3", "4")))];
        Assert.Equal(0, Baue().Rueckgabe);
        File.Move(Pfad("ziel.json"), Pfad("alt.json"));
        File.Delete(Path.Combine(_ordner, "cves", "0000", "0xxx", ids[0] + ".json"));
        File.Delete(Path.Combine(_ordner, "cves", "0000", "0xxx", ids[1] + ".json"));
        Assert.Equal(0, Baue(Pfad("alt.json")).Rueckgabe);
        File.Delete(Path.Combine(_ordner, "cves", "0000", "0xxx", ids[2] + ".json"));
        Verweigert("PRG-002", Pfad("alt.json"));
    }

    [Fact]
    public void Leere_Quelle_bricht_ab()
    {
        foreach (var d in Directory.GetFiles(Path.Combine(_ordner, "cves"), "*.json", SearchOption.AllDirectories)) File.Delete(d);
        Verweigert("CVE-Verzeichnis");
    }

    [Theory]
    [InlineData("""{ "vulnerabilities": [] }""")]
    [InlineData("<html>")]
    [InlineData("[]")]
    public void Unlesbarer_Stand_von_Cisa_bricht_ab(string inhalt)
    {
        Schreibe("kev.json", inhalt);
        Verweigert("CISA");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("nichts")]
    public void Unlesbare_neuste_Versionen_brechen_ab(string inhalt)
    {
        Schreibe("winget.json", inhalt);
        Verweigert("winget");
    }

    [Fact]
    public void Kaputter_Eintrag_im_Verzeichnis_bricht_ab()
    {
        Schreibe(Path.Combine("cves", "0000", "0xxx", "CVE-0000-7777.json"), "{ \"kaputt\": ");
        Verweigert("CVE-0000-7777");
    }

    [Fact]
    public void Falscher_Aufruf_nennt_die_Angaben()
    {
        using var aus = new StringWriter();
        Assert.Equal(1, Listenbau.Ausfuehren(["sicherheitsliste"], Pfad("listen"), aus, Jetzt));
        Assert.Contains("sicherheitsliste <", aus.ToString());
    }
}
