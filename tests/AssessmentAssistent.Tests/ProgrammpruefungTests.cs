using System.Text.Json;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

public sealed class ProgrammpruefungTests
{
    private static readonly DateOnly Lesetag = new(2026, 12, 11);

    private static Produkt P(string id, string name, string art = "programm", string weg = "automatisch", params string[] erkennen) =>
        new(id, name, art, erkennen, [], art == "programm" ? "Beispiel*" : null, weg, weg == "hinweis" ? "Erfundener Grund" : null, null, ["example.com"], []);

    private static readonly Produkt[] Alle =
    [
        P("PRG-001", "Beispiel System", "windows"), P("PRG-002", "Beispiel Browser", erkennen: "Beispiel Browser*"), P("PRG-003", "Beispiel Büro", "office", "von-hand"),
        P("PRG-004", "Beispiel Treffen", "teams", "hinweis"),
    ];

    private static Luecke L(string cve, string bis, int tage, decimal? cvss = 7.5m, bool ausgenutzt = false, string? von = null, string? nur = null, string? unsicher = null) =>
        new(cve, [new(Versionsbereich.Lies(von, bis, false)!, bis, nur, unsicher)], ausgenutzt, Lesetag.AddDays(-tage), "https://example.com/" + cve, Lesetag, cvss);

    private static Sicherheitsliste Liste(string id, Luecke[] luecken, int offen = 0, params Neuste[] neuste) => new(1, new(2026, 12, 29, 4, 37, 0, DateTimeKind.Utc), "Erfunden",
        [.. Alle.Select(p => p.Id == id ? new Produktstand(id, luecken, [.. Enumerable.Range(1, offen).Select(i => new Offenes($"CVE-0000-99{i:00}", Lesetag))], neuste) : Leer(p.Id))]);

    /// <summary>Nennt nur den Build der erfundenen Server, mit einer längst behobenen Lücke.</summary>
    private static Produktstand Leer(string id) => new(id, id == "PRG-001" ? [L("CVE-0000-0000", "10.0.20348.1", 30, von: "10.0.20348.0")] : [], [], []);

    private static SystemDaten Browser(string system, params string[] versionen) =>
        Worker(system, Version(programme: string.Join(",", versionen.Select((v, i) => Programm("Beispiel Browser", v, i == 1)))));

    private static (Ergebnis Ergebnis, Programmbild Bild) Pruefe(string id, Sicherheitsliste? liste, params SystemDaten[] systeme)
    {
        var (ergebnisse, bild) = Lauf(liste, systeme);
        return (ergebnisse.Single(e => e.Regel.Id == id), bild);
    }

    private static (IReadOnlyList<Ergebnis> Ergebnisse, Programmbild Bild) Lauf(Sicherheitsliste? liste, params SystemDaten[] systeme) =>
        Programmpruefung.Pruefe(Alle, liste, "AB", [.. systeme.Select(s => s with { Beginn = "2026-12-11T08:00:00Z" })], 14);

    private static Ergebnis Browserbefund(params Luecke[] luecken) => Pruefe("PRG-002", Liste("PRG-002", luecken), Browser("W1", "1.0")).Ergebnis;

    [Fact]
    public void Korrektur_seit_14_Tagen_ist_eine_Abweichung()
    {
        var (e, bild) = Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 14), L("CVE-0000-0002", "2.1", 20), L("CVE-0000-0003", "0.9", 20)]), Browser("W1", "1.0"), Browser("W2", "2.1"));
        Assert.Equal((Status.Abweichend, "2.1", 1, 2), (e.Status, e.BehobenAb, e.Betroffen, e.Geprueft));
        Assert.Equal(["CVE-0000-0001", "CVE-0000-0002"], e.Luecken!.Select(l => l.Cve));
        Assert.Equal("Beispiel Browser hat bekannte Sicherheitslücken", e.Regel.Titel);
        Assert.Equal("Beispiel Browser auf Version 2.1 oder neuer aktualisieren und den Updateweg im Image prüfen.", e.Regel.Massnahme);
        Assert.Equal(["Klären, wie Beispiel Browser heute aktualisiert wird und ob das Image denselben Weg nutzt.", "Im Image auf Version 2.1 oder neuer aktualisieren und mit einer Testgruppe prüfen.", "Das Image verteilen und die Systeme danach neu lesen."], e.Regel.Schritte!);
        Assert.Equal("Für die gelesene Version sind 2 Sicherheitslücken bekannt, die der Hersteller in neueren Versionen behoben hat.", e.Regel.Begruendung);
        Assert.Equal(("programm", true, 14), (e.Regel.Bereich, e.Regel.Erfahrungswert, e.Regel.Programm!.Frist));
        var zeile = Assert.Single(bild.Offen);
        Assert.Equal(("PRG-002", "1.0", "2.1", 2, 0, 20, Schwere.Mittel), (zeile.Id, zeile.Gelesen, zeile.BehobenAb, zeile.Luecken, zeile.Ausgenutzt, zeile.AeltesteTage, zeile.Schwere));
        Assert.Equal(["W1"], zeile.Worker);
    }

    /// <summary>Das Paketverzeichnis hinkt manchmal nach. Zwei verschiedene Ziele nebeneinander wären ein Widerspruch.</summary>
    [Fact]
    public void Neuste_Version_unter_der_behobenen_wird_nicht_genannt()
    {
        Assert.Empty(Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 20)], 0, new Neuste(Produktversion.Lies("1.5")!)), Browser("W1", "1.0")).Bild.Neuer);
        Assert.Single(Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 20)], 0, new Neuste(Produktversion.Lies("2.0")!)), Browser("W1", "1.0")).Bild.Neuer);
    }

    [Fact]
    public void In_der_Frist_ist_erfuellt_aber_sichtbar()
    {
        var (e, bild) = Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 13)]), Browser("W1", "1.0"));
        Assert.Equal((Status.Erfuellt, "1 Lücke, Korrektur noch in der Frist"), (e.Status, e.Grund));
        Assert.Null(Assert.Single(bild.Offen).Schwere);
    }

    [Fact]
    public void Ausgenutzte_Luecke_hat_keine_Frist()
    {
        var e = Browserbefund(L("CVE-0000-0001", "2.0", 1, 5.0m, ausgenutzt: true));
        Assert.Equal((Status.Abweichend, Schwere.Hoch), (e.Status, e.Regel.Schwere));
        Assert.EndsWith("Laut CISA wird sie bereits ausgenutzt.", e.Regel.Begruendung);
    }

    [Fact]
    public void Nach_dem_Lesen_bekannt_geworden_ist_nur_eine_Zahl()
    {
        var (e, bild) = Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", -1, ausgenutzt: true)]), Browser("W1", "1.0"), Browser("W2", "1.0"));
        Assert.Equal((Status.Erfuellt, ""), (e.Status, e.Grund));
        Assert.Equal((1, 0), (bild.SeitDemLesen, bild.Offen.Count));
    }

    [Theory]
    [InlineData("9.0", Schwere.Hoch)]
    [InlineData("8.9", Schwere.Mittel)]
    [InlineData("7.0", Schwere.Mittel)]
    [InlineData(null, Schwere.Mittel)]
    [InlineData("6.9", Schwere.Tief)]
    public void Schwere_aus_der_Bewertung(string? cvss, Schwere schwere) =>
        Assert.Equal(schwere, Browserbefund(L("CVE-0000-0001", "2.0", 30, cvss is null ? null : decimal.Parse(cvss, System.Globalization.CultureInfo.InvariantCulture))).Regel.Schwere);

    [Fact]
    public void Ohne_Liste_nicht_pruefbar()
    {
        var (e, bild) = Pruefe("PRG-002", null, Browser("W1", "1.0"));
        Assert.Equal((Status.NichtPruefbar, "1 System nicht prüfbar: Keine Sicherheitsliste geladen"), (e.Status, e.Grund));
        Assert.Null(bild.ListeVom);
    }

    [Fact]
    public void Unlesbare_Version_ist_nicht_pruefbar()
    {
        var (e, bild) = Pruefe("PRG-002", Liste("PRG-002", []), Browser("W1", "alt"));
        Assert.Equal((Status.NichtPruefbar, "1 System nicht prüfbar: Version «alt» ist nicht lesbar"), (e.Status, e.Grund));
        Assert.Equal(["Beispiel Browser: Version «alt» ist nicht lesbar (W1)"], bild.NichtPruefbar);
    }

    [Fact]
    public void Ohne_Lesetag_oder_Version_keine_Aussage()
    {
        var (ergebnisse, _) = Programmpruefung.Pruefe(Alle, Liste("PRG-002", []), "AB", [Browser("W1", "1.0")], 14);
        Assert.Equal("1 System nicht prüfbar: Tag des Lesens ist nicht bekannt", ergebnisse.Single(e => e.Regel.Id == "PRG-002").Grund);
        Assert.Equal("1 System nicht prüfbar: Keine Version angegeben", Pruefe("PRG-002", Liste("PRG-002", []), Browser("W1", "")).Ergebnis.Grund);
    }

    [Fact]
    public void Nicht_gelesene_Programme_sind_nicht_pruefbar()
    {
        var w = Worker("W1", "{}", ("version", NichtGelesen("Zugriff verweigert")));
        Assert.Equal((Status.NichtPruefbar, "1 System nicht prüfbar: Zugriff verweigert"), (Pruefe("PRG-002", Liste("PRG-002", []), w).Ergebnis.Status, Pruefe("PRG-002", Liste("PRG-002", []), w).Ergebnis.Grund));
        var teils = Worker("W1", Version(), ("version", Teilweise("Registry nicht lesbar", "Programme")));
        Assert.Equal(Status.NichtPruefbar, Pruefe("PRG-002", Liste("PRG-002", []), teils).Ergebnis.Status);
        Assert.Equal(Status.Erfuellt, Pruefe("PRG-001", Liste("PRG-002", []), teils).Ergebnis.Status);
    }

    [Fact]
    public void Fehlt_die_Liste_der_Programme_ist_nichts_pruefbar() =>
        Assert.Equal("1 System nicht prüfbar: Mit diesem Sammler nicht gelesen", Pruefe("PRG-002", Liste("PRG-002", []), Worker("W1", """{ "version": { "Windows": { "Build": "10.0.20348.2849" } } }""")).Ergebnis.Grund);

    [Fact]
    public void Offene_Meldung_ohne_Treffer_ist_nie_erfuellt()
    {
        Assert.Equal((Status.NichtPruefbar, "1 System nicht prüfbar: 1 Meldung des Herstellers ist noch nicht ausgewertet"),
            (Pruefe("PRG-002", Liste("PRG-002", [], 1), Browser("W1", "1.0")).Ergebnis.Status, Pruefe("PRG-002", Liste("PRG-002", [], 1), Browser("W1", "1.0")).Ergebnis.Grund));
        Assert.Equal(Status.NichtPruefbar, Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 3)], 2), Browser("W1", "1.0")).Ergebnis.Status);
        var mit = Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 30)], 2), Browser("W1", "1.0")).Ergebnis;
        Assert.Equal((Status.Abweichend, "2 Meldungen des Herstellers sind noch nicht ausgewertet"), (mit.Status, mit.Grund));
    }

    [Fact]
    public void Nicht_sichtbarer_Hotfix_ist_nicht_pruefbar()
    {
        var e = Browserbefund(L("CVE-0000-0001", "2.0", 30, unsicher: "Hotfix ist nicht sichtbar"));
        Assert.Equal((Status.NichtPruefbar, "1 System nicht prüfbar: Hotfix ist nicht sichtbar"), (e.Status, e.Grund));
    }

    [Fact]
    public void Doppelt_installiert_zaehlt_einmal_mit_der_aeltesten_Version()
    {
        var (e, bild) = Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 30)]), Browser("W1", "2.0", "1.0"));
        Assert.Equal((Status.Abweichend, "1.0", 1), (e.Status, e.Gelesen, e.Betroffen));
        Assert.Equal("1.0", Assert.Single(bild.Offen).Gelesen);
    }

    [Fact]
    public void Zweige_nebeneinander_werden_beide_geprueft()
    {
        var e = Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "10.5", 30, von: "10.0")]), Browser("W1", "8.0", "10.1")).Ergebnis;
        Assert.Equal((Status.Abweichend, "10.1", "10.5"), (e.Status, e.Gelesen, e.BehobenAb));
    }

    [Fact]
    public void Fremder_Hersteller_bleibt_unbekannt()
    {
        var w = Worker("W1", Version(programme: """{ "Name": "Beispiel Browser", "Version": "1.0", "Hersteller": "Andere AG" }"""));
        var (e, bild) = Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 30)]), w);
        Assert.Equal(Status.NichtAnwendbar, e.Status);
        Assert.Equal(["Beispiel Browser 1.0"], bild.Unbekannt);
    }

    [Fact]
    public void Windows_trennt_Server_und_Arbeitsplatz()
    {
        var liste = Liste("PRG-001", [L("CVE-0000-0001", "10.0.26100.5000", 30, von: "10.0.26100.0", nur: "Server*"), L("CVE-0000-0002", "10.0.26100.4000", 30, von: "10.0.26100.0", nur: "Client")]);
        var e = Pruefe("PRG-001", liste, Worker("W1", Version("10.0.26100.4500", "Client")), Server("S1", Version("10.0.26100.4500", "Server Core"))).Ergebnis;
        Assert.Equal((Status.Abweichend, 1, 2), (e.Status, e.Betroffen, e.Geprueft));
        Assert.Equal(["Worker:Erfuellt", "Server:Abweichend"], e.Einzeln.OrderByDescending(x => x.System).Select(x => $"{x.Rolle}:{x.Status}"));
        Assert.EndsWith("und den Updateweg prüfen.", e.Regel.Massnahme);
        Assert.Contains("auf Build 10.0.26100.5000 oder neuer", e.Regel.Massnahme);
    }

    /// <summary>Microsoft nennt vereinzelt einen Bereich über mehrere Builds hinweg. Updates von Windows sind kumulativ, darum zählt der eigene Build.</summary>
    [Theory]
    [InlineData("10.0.17763.9625", 30, Status.Erfuellt)]
    [InlineData("10.0.17763.9625", 29, Status.Erfuellt)] // Korrektur für den eigenen Build erst später genannt
    [InlineData("10.0.17763.9625", 31, Status.NichtPruefbar)] // nur eine ältere Korrektur
    [InlineData("10.0.17763.8000", 30, Status.Abweichend)]
    [InlineData("10.0.19045.7000", 30, Status.Abweichend)] // hier endet der Bereich im eigenen Build
    public void Windows_Bereich_ueber_fremde_Builds(string build, int tageB, Status erwartet)
    {
        var liste = Liste("PRG-001", [L("CVE-0000-000A", "10.0.19045.7417", 30, von: "10.0.0", nur: "Server*"), L("CVE-0000-000B", "10.0.17763.9000", tageB, von: "10.0.17763.0", nur: "Server*")]);
        var e = Pruefe("PRG-001", liste, Worker("W1", Version(build))).Ergebnis;
        Assert.Equal(erwartet, e.Status);
        if (erwartet == Status.Abweichend) Assert.Equal([build.Contains("17763", StringComparison.Ordinal) ? "CVE-0000-000B" : "CVE-0000-000A"], e.Luecken!.Select(l => l.Cve));
        if (erwartet == Status.NichtPruefbar) Assert.Contains("Microsoft nennt für diesen Build keine behobene Version", e.Grund);
    }

    /// <summary>Ein Build ohne jede Angabe bekommt meist keine Updates mehr. «Erfüllt» wäre dort falsch.</summary>
    [Fact]
    public void Windows_Build_ohne_Angabe_ist_nicht_pruefbar()
    {
        var liste = Liste("PRG-001", [L("CVE-0000-0001", "10.0.26100.5000", 30, von: "10.0.26100.0", nur: "Server*"), L("CVE-0000-0002", "10.0.26200.5000", 30, von: "10.0.26200.0", nur: "Client")]);
        var e = Pruefe("PRG-001", liste, Worker("W1", Version("10.0.18363.1", "Client")), Worker("W2", Version("10.0.26100.9000", "Client")), Worker("W3", Version("10.0.26100.9000"))).Ergebnis;
        Assert.Equal([(Status.NichtPruefbar, "Build 10.0.18363 steht nicht in der Sicherheitsliste"), (Status.NichtPruefbar, "Build 10.0.26100 steht nicht in der Sicherheitsliste"), (Status.Erfuellt, "")], e.Einzeln.Select(x => (x.Status, x.Grund)));
        Assert.Equal("Ob Windows ein Server oder ein Arbeitsplatz ist, wurde nicht gelesen", Assert.Single(Pruefe("PRG-001", liste, Worker("W1", Version("10.0.26100.9000", ""))).Ergebnis.Einzeln).Grund);
    }

    [Fact]
    public void Windows_Luecke_mit_eigenem_und_fremdem_Bereich_zaehlt_nach_dem_eigenen()
    {
        var beide = new Luecke("CVE-0000-000A", [new(Versionsbereich.Lies("10.0.0", "10.0.19045.7417", false)!, "10.0.19045.7417"), new(Versionsbereich.Lies("10.0.17763.0", "10.0.17763.9000", false)!, "10.0.17763.9000")],
            false, Lesetag.AddDays(-30), "https://example.com/a", Lesetag, 7.5m);
        Assert.Equal(Status.Erfuellt, Pruefe("PRG-001", Liste("PRG-001", [beide]), Worker("W1", Version("10.0.17763.9625"))).Ergebnis.Status);
        Assert.Equal("10.0.17763.9000", Pruefe("PRG-001", Liste("PRG-001", [beide]), Worker("W1", Version("10.0.17763.8000"))).Ergebnis.BehobenAb);
        Assert.Equal(Status.NichtPruefbar, Pruefe("PRG-001", Liste("PRG-001", [L("CVE-0000-000A", "10.0.19045.7417", 30, von: "10.0.0")]), Worker("W1", Version("10.0.17763.9625"))).Ergebnis.Status);
    }

    [Fact]
    public void Office_zaehlt_nur_als_Microsoft_365()
    {
        static SystemDaten Mit(string ids) => Worker("W1", Version(office: $$"""{ "VersionToReport": "16.0.100.1", "ProductReleaseIds": {{ids}} }"""));
        var liste = Liste("PRG-003", [L("CVE-0000-0001", "16.0.100.2", 30)]);
        Assert.Equal(Status.Abweichend, Pruefe("PRG-003", liste, Mit("\"O365ProPlusRetail\"")).Ergebnis.Status);
        Assert.Equal(Status.NichtAnwendbar, Pruefe("PRG-003", liste, Mit("[\"ProPlus2024Volume\"]")).Ergebnis.Status);
    }

    [Fact]
    public void Teams_bekommt_nur_Hinweise()
    {
        var w = Worker("W1", """{ "version": { "Windows": { "Build": "10.0.20348.2849" }, "Programme": [] }, "teams-edge": { "Teams": ["24295.605.1.1"] } }""");
        var (ergebnisse, bild) = Lauf(Liste("PRG-004", [], 0, new Neuste(Produktversion.Lies("26000.1")!)), w);
        Assert.DoesNotContain(ergebnisse, e => e.Regel.Id == "PRG-004");
        Assert.Equal(["Beispiel Treffen: Erfundener Grund"], bild.NichtPruefbar);
        var neuer = Assert.Single(bild.Neuer);
        Assert.Equal(("Beispiel Treffen", "24295.605.1.1", "26000.1"), (neuer.Name, neuer.Gelesen, neuer.Neuste));
    }

    [Fact]
    public void Neuere_Version_im_gleichen_Zweig()
    {
        var liste = Liste("PRG-002", [], 0, new Neuste(Produktversion.Lies("1.9")!, "1.*"), new Neuste(Produktversion.Lies("3.0")!));
        var bild = Pruefe("PRG-002", liste, Browser("W1", "1.0"), Browser("W2", "1.0"), Browser("W3", "2.0"), Browser("W4", "1.9"), Browser("W5", "3.0")).Bild;
        Assert.Equal(["1.0 1.9 W1,W2", "2.0 3.0 W3"], bild.Neuer.Select(n => $"{n.Gelesen} {n.Neuste} {string.Join(',', n.Worker)}"));
    }

    [Fact]
    public void Verwaltungsserver_und_reine_Ereignisse_zaehlen_nicht()
    {
        var ereignisse = Worker("W2", """{ "ereignis": {} }""");
        var e = Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 30)]), Browser("W1", "1.0"), ereignisse, Browser("V1", "1.0") with { Modus = "Verwaltungsserver" }).Ergebnis;
        Assert.Equal(["W1"], e.Einzeln.Select(x => x.System));
    }

    [Fact]
    public void Viele_Luecken_nennt_der_Befund_gekuerzt_mit_voller_Zahl()
    {
        var e = Browserbefund([.. Enumerable.Range(1, 150).Select(i => L($"CVE-0000-{i:0000}", "2.0", 30, i == 150 ? 9.9m : 5m))]);
        Assert.Equal((Programmpruefung.HoechstensGenannt, 150, "CVE-0000-0150"), (e.Luecken!.Count, e.LueckenGesamt, e.Luecken[0].Cve));
    }

    [Fact]
    public void Bewusste_Annahme_haengt_an_der_behobenen_Version() =>
        Assert.NotEqual(Browserbefund(L("CVE-0000-0001", "2.0", 30)).Merkmal, Browserbefund(L("CVE-0000-0001", "2.0", 30), L("CVE-0000-0002", "2.1", 30)).Merkmal);

    [Fact]
    public void Gleiche_Eingabe_ergibt_das_Gleiche()
    {
        SystemDaten[] systeme = [Browser("W1", "1.0"), Browser("W2", "1.1")];
        string Text(IEnumerable<SystemDaten> s) => JsonSerializer.Serialize(Pruefe("PRG-002", Liste("PRG-002", [L("CVE-0000-0001", "2.0", 30), L("CVE-0000-0002", "2.0", 30)]), [.. s]));
        Assert.Equal(Text(systeme), Text(systeme.Reverse()));
    }

    // --- Mitgelieferte Liste der Produkte ---

    private static readonly IReadOnlyList<Produkt> Eigene = Produkte.Laden(SicherheitslisteTests.Listenordner);

    private static (Ergebnis Ergebnis, Programmbild Bild) Echt(string id, string hersteller, Luecke[] luecken, Neuste[] neuste, params (string Name, string Version)[] programme)
    {
        var w = Worker("W1", Version(programme: string.Join(",", programme.Select(p => JsonSerializer.Serialize(new { p.Name, p.Version, Hersteller = hersteller }))))) with { Beginn = "2026-12-11T08:00:00Z" };
        var liste = new Sicherheitsliste(1, new(2026, 12, 29, 4, 37, 0, DateTimeKind.Utc), "Erfunden", [.. Eigene.Select(p => p.Id == id ? new Produktstand(id, luecken, [], neuste) : Leer(p.Id))]);
        var (ergebnisse, bild) = Programmpruefung.Pruefe(Eigene, liste, "AB", [w], 14);
        return (ergebnisse.Single(e => e.Regel.Id == id), bild);
    }

    private static (Ergebnis Ergebnis, Programmbild Bild) DotNet(params (string Name, string Version)[] programme) =>
        Echt("PRG-006", "Microsoft Corporation", [L("CVE-0000-0001", "8.0.20", 30, von: "8.0.0"), L("CVE-0000-0002", "10.0.2", 30, von: "10.0.0")], [new(Produktversion.Lies("8.0.34")!, "8.*")], programme);

    [Theory]
    [InlineData("Microsoft .NET Runtime - 8.0.34 (x86)")]
    [InlineData("Microsoft Windows Desktop Runtime - 8.0.34 (x64)")]
    [InlineData("Microsoft ASP.NET Core 8.0.34 - Shared Framework (x64)")]
    [InlineData("Microsoft .NET 8.0.34 - Windows Server Hosting")]
    public void Dotnet_Version_steht_im_Namen(string name)
    {
        var (e, bild) = DotNet((name, "64.136.61665"));
        Assert.Equal((Status.Erfuellt, "8.0.34"), (e.Status, e.Gelesen));
        Assert.Empty(bild.Neuer);
        Assert.Empty(bild.NichtPruefbar);
    }

    [Fact]
    public void Dotnet_Zweig_ohne_Angabe_ist_nicht_pruefbar()
    {
        var (e, bild) = DotNet(("Microsoft .NET Runtime - 6.0.36 (x64)", "6.0.36.34217"));
        Assert.Equal((Status.NichtPruefbar, "6.0.36"), (e.Status, e.Gelesen));
        Assert.Contains("Zweig 6.0 steht nicht in der Sicherheitsliste", e.Grund);
        Assert.Equal([".NET Runtime: Zweig 6.0 steht nicht in der Sicherheitsliste (W1)"], bild.NichtPruefbar);
        Assert.Equal(Status.NichtPruefbar, DotNet(("Microsoft .NET Runtime - 6.0.36 (x64)", "1"), ("Microsoft .NET Runtime - 8.0.34 (x64)", "1")).Ergebnis.Status);
        // Eine Lücke in 8 bleibt sichtbar
        Assert.Equal((Status.Abweichend, "8.0.10"), DotNet(("Microsoft .NET Runtime - 6.0.36 (x64)", "1"), ("Microsoft .NET Runtime - 8.0.10 (x64)", "1")).Ergebnis is var beide ? (beide.Status, beide.Gelesen) : default);
    }

    [Fact]
    public void Citrix_Workspace_App_zaehlt_nur_mit_dem_Hauptprogramm()
    {
        var (e, bild) = Echt("PRG-008", "Citrix Systems, Inc.", [], [new(Produktversion.Lies("25.9.0")!)], ("Citrix Workspace 2409", "24.9.0.1"), ("Citrix Workspace (DV)", "24.9.1.2"), ("Citrix Workspace (USB)", "24.9.1.3"),
            ("Citrix Workspace(SSON)", "24.9.1.4"), ("Citrix Workspace Inside", "24.9.1.5"), ("Citrix Workspace Environment Management Console", "2407.1"));
        Assert.Equal("24.9.0.1", e.Gelesen);
        Assert.Equal(["24.9.0.1"], bild.Neuer.Select(n => n.Gelesen));
        Assert.Equal(5, bild.Unbekannt.Count);
    }

    [Fact]
    public void Java_Zweig_ohne_Angabe_ist_nicht_pruefbar()
    {
        Luecke[] luecken = [L("CVE-0000-0001", "17.0.20", 30, von: "17.0")];
        Assert.Equal(Status.Erfuellt, Echt("PRG-018", "Oracle Corporation", luecken, [], ("Java(TM) SE Development Kit 17.0.20 (64-bit)", "17.0.20.0")).Ergebnis.Status);
        var e = Echt("PRG-018", "Oracle Corporation", luecken, [], ("Java 7 Update 80", "7.0.800")).Ergebnis;
        Assert.Equal((Status.NichtPruefbar, "1 System nicht prüfbar: Zweig 7.0 steht nicht in der Sicherheitsliste"), (e.Status, e.Grund));
    }

    /// <summary>Citrix nennt diese Lücke nur für Windows 10 und 11. Das steht nicht in der Version des VDA, sondern in der Art der Installation von Windows.</summary>
    [Theory]
    [InlineData("Client", Status.Abweichend)]
    [InlineData("Server", Status.Erfuellt)]
    [InlineData("", Status.NichtPruefbar)]
    public void Citrix_VDA_unterscheidet_Arbeitsplatz_und_Server(string art, Status erwartet)
    {
        var w = Worker("W1", Version(art: art, programme: """{ "Name": "Citrix Virtual Apps and Desktops 7 2311 - Virtual Delivery Agent", "Version": "2311.0.0.1", "Hersteller": "Citrix Systems, Inc." }""")) with { Beginn = "2026-12-11T08:00:00Z" };
        var hand = Handliste.Laden(SicherheitslisteTests.Listenordner, Eigene).Meldungen.Single(m => m.Produkt == "PRG-007" && m.Cves.Contains("CVE-2025-6759"));
        var luecke = new Luecke("CVE-2025-6759", [.. hand.Fassungen.Select(f => f.AlsFassung)], false, hand.Veroeffentlicht, hand.Quelle, hand.StandDerQuelle, hand.Cvss);
        var liste = new Sicherheitsliste(1, new(2026, 12, 29, 4, 37, 0, DateTimeKind.Utc), "Erfunden", [.. Eigene.Select(p => new Produktstand(p.Id, p.Id == "PRG-007" ? [luecke] : [], [], []))]);
        Assert.Equal(erwartet, Programmpruefung.Pruefe(Eigene, liste, "AB", [w], 14).Ergebnisse.Single(e => e.Regel.Id == "PRG-007").Status);
    }

    [Fact]
    public void Geprueftes_Office_steht_nicht_unter_nicht_geprueft()
    {
        string programm = """{ "Name": "Microsoft 365 Apps for enterprise - de-de", "Version": "16.0.1.1", "Hersteller": "Microsoft Corporation" }""";
        string[] Unbekannt(string office) => [.. Programmpruefung.Pruefe(Eigene, null, null, [Worker("W1", Version(office: office, programme: programm))], 14).Bild.Unbekannt];
        Assert.Empty(Unbekannt("""{ "VersionToReport": "16.0.100.1", "ProductReleaseIds": "O365ProPlusRetail" }"""));
        Assert.Single(Unbekannt("{}")); // hier hat es keine Regel geprüft
    }

    [Fact]
    public void Office_Updates_sind_keine_Programme()
    {
        var bild = Echt("PRG-008", "Microsoft Corporation", [], [], ("Security Update for Microsoft Office 2013 (KB5002198) 32-Bit Edition", ""), ("Beispiel Fachanwendung", "1.0")).Bild;
        Assert.Equal(["Beispiel Fachanwendung 1.0"], bild.Unbekannt);
        Assert.Equal((1, true), (bild.Updates, bild.NichtGeprueft().Inhalt!.OhneUpdates));
        Assert.False(Echt("PRG-008", "x", [], [], ("Beispiel Fachanwendung", "1.0")).Bild.NichtGeprueft().Inhalt!.OhneUpdates);
    }
}
