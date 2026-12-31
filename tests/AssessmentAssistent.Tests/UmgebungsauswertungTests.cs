using System.Net;
using System.Net.Http.Json;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

public sealed class UmgebungsauswertungTests
{
    private static readonly Listen Mitgeliefert = Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen"));
    private static readonly DateOnly Heute = new(2026, 12, 26);
    private const string M365 = """{ "ProductReleaseIds": ["O365ProPlusRetail"] }""";

    private static Supportbild Support(DateOnly tag, params SystemDaten[] worker) => Supportende.Berechne(worker, Mitgeliefert, new(), tag);
    private static SystemDaten Server2016(string name = "W1") => Worker(name, Version("10.0.14393.1", name: "Windows Server 2016 Standard"));

    private static Umgebungsbild Bild(params SystemDaten[] systeme) => Umgebungsbild.Berechne(systeme, Mitgeliefert, new(), Heute);
    private const string Zertifikat = """{ "zertifikate": { "Zertifikate": [{ "Name": "files01.muster.example", "Herausgeber": "Muster CA", "GueltigBis": "2027-01-10T00:00:00", "Zwecke": [], "SelbstSigniert": false }] } }""";

    [Fact]
    public void Server_zaehlen_nur_bei_Support_Ende_und_Zertifikaten()
    {
        SystemDaten[] worker = [Server2016(), Worker("W2", Version())];
        var (ohne, mit) = (Bild(worker), Bild([.. worker, Server("FILES01", Version("10.0.14393.1", name: "Windows Server 2016 Standard")), Server("PRINT01", Zertifikat)]));
        Assert.Equal((2, 2, 0), (mit.Worker, mit.Server, ohne.Server));
        Assert.Equal(["FILES01", "W1"], mit.Supportende.Inhalt!.Zeilen.Single(z => z.Produkt == "Windows Server 2016").Worker);
        Assert.Equal(["PRINT01"], Assert.Single(mit.Zertifikate.Inhalt!).Worker);
        static string Text(object o) => System.Text.Json.JsonSerializer.Serialize(o);
        Assert.Equal(Text(new { ohne.Unterschiede, ohne.TeamsEdge, ohne.Ballast }), Text(new { mit.Unterschiede, mit.TeamsEdge, mit.Ballast }));
    }

    [Fact]
    public void Server_ohne_Antwort_steht_als_Luecke() =>
        Assert.Equal(["Antwortet nicht: FILES01"], Bild(Server2016(), Server("FILES01", "{}", ("version", NichtGelesen("Antwortet nicht")))).Supportende.Luecken);

    [Theory]
    [InlineData("2027-01-12", 0, Frist.Bald)]
    [InlineData("2027-01-13", -1, Frist.Abgelaufen)]
    [InlineData("2026-01-12", 365, Frist.Bald)]
    [InlineData("2026-01-11", 366, Frist.Spaeter)]
    public void Am_letzten_Tag_noch_nicht_abgelaufen(string tag, int tage, Frist frist)
    {
        var z = Assert.Single(Support(DateOnly.Parse(tag, System.Globalization.CultureInfo.InvariantCulture), Server2016()).Zeilen);
        Assert.Equal(("Windows Server 2016", tage, frist), (z.Produkt, z.Tage, z.Frist));
    }

    [Theory]
    [InlineData(-1, false, "abgelaufen")]
    [InlineData(0, false, "läuft heute ab")]
    [InlineData(1, false, "noch 1 Tag")]
    [InlineData(17, false, "noch 17 Tage")]
    [InlineData(95, true, "noch rund 3 Monate")]
    [InlineData(5, true, "noch rund 1 Monat")]
    [InlineData(1753, false, "noch 4 Jahre 10 Monate")]
    [InlineData(366, false, "noch 1 Jahr")]
    public void Restzeit_in_Worten(int tage, bool ungefaehr, string text) => Assert.Equal(text, Fristen.Text(tage, ungefaehr));

    [Fact]
    public void Office_haengt_vom_Windows_ab()
    {
        var b = Support(Heute, Worker("W1", Version(office: M365)), Worker("W2", Version("10.0.26100.1", office: M365)), Worker("W3", Version("10.0.26100.1", "Client", "Windows 11 Enterprise", office: M365)));
        Assert.Equal([("W1", 2026, Frist.Abgelaufen), ("W2", 2029, Frist.Spaeter)],
            b.Zeilen.Where(z => z.Produkt.StartsWith("Microsoft 365", StringComparison.Ordinal)).Select(z => (Assert.Single(z.Worker), z.Termin.Jahr, z.Frist)));
    }

    [Fact]
    public void Client_und_Server_mit_gleichem_Build_26100()
    {
        var b = Support(Heute, Worker("W1", Version("10.0.26100.1", "Server", "Windows Server 2025 Standard")), Worker("W2", Version("10.0.26100.1", "Client", "Windows 10 Enterprise")));
        Assert.Equal([("Windows 11 24H2", "W2"), ("Windows Server 2025", "W1")], b.Zeilen.Select(z => (z.Produkt, Assert.Single(z.Worker))));
    }

    /// <summary>LTSC und Pro tragen denselben Build, haben aber andere Termine.</summary>
    [Theory]
    [InlineData("Windows 11 Enterprise LTSC 2024")]
    [InlineData("Windows 11 Pro")]
    public void Andere_Ausgabe_mit_gleichem_Build_bekommt_keinen_falschen_Termin(string name)
    {
        var b = Support(Heute, Worker("W1", Version("10.0.26100.1", "Client", name)));
        Assert.Empty(b.Zeilen);
        Assert.Contains(name, Assert.Single(b.OhneTermin));
    }

    [Fact]
    public void Bekanntes_Produkt_ohne_Termin_wird_gemeldet()
    {
        const string vda = "Citrix Virtual Apps and Desktops 7 - Virtual Delivery Agent";
        var b = Support(Heute, Worker("W1", Version(programme: string.Join(',', Programm(vda, "2203.0.3000.1"), Programm("Beispiel Viewer", "7")))), Worker("W2", Version(programme: Programm(vda, "2402.0.100.1"))));
        Assert.Equal("Citrix VDA 2203 LTSR", Assert.Single(b.Zeilen, z => z.Termin.Programm is not null).Produkt);
        Assert.Equal(["Citrix VDA 2402.0.100.1"], b.OhneTermin);
    }

    [Theory]
    [InlineData("Microsoft Office Professional Plus 2019 - de-de", "Office 2019")]
    [InlineData("Microsoft Office Standard 2016", "Office 2016")]
    [InlineData("Microsoft Office Professional Plus 2013", "Office 2013")]
    [InlineData("Microsoft Office Standard 2010", "Office 2010")]
    [InlineData("Microsoft Office LTSC Professional Plus 2021 - de-de", "Office LTSC 2021")]
    [InlineData("Microsoft Office Professional Plus 2021 - de-de", "Office 2021")]
    [InlineData("Teams Machine-Wide Installer", "Klassisches Teams")]
    public void Programme_werden_am_Namen_erkannt(string programm, string produkt) =>
        Assert.Equal(produkt, Assert.Single(Support(Heute, Worker("W1", Version(programme: Programm(programm, "16.0")))).Zeilen, z => z.Termin.Programm is not null).Produkt);

    [Fact]
    public void Dotnet_steht_je_Zweig_einmal_pro_System()
    {
        var b = Support(Heute, Worker("W1", Version(programme: string.Join(',', new[] { "Microsoft .NET Runtime - 6.0.36 (x64)", "Microsoft Windows Desktop Runtime - 6.0.36 (x64)", "Microsoft ASP.NET Core 8.0.34 - Shared Framework (x64)",
            "Microsoft .NET 8.0.34 - Windows Server Hosting", "Microsoft .NET Runtime - 9.0.8 (x86)", "Microsoft .NET Runtime - 10.0.6 (x64)", "Microsoft .NET Framework 4.8 SDK" }.Select(n => Programm(n, "64.1"))))));
        Assert.Equal([(".NET 6", "12.11.2024", "W1"), (".NET 8", "10.11.2026", "W1"), (".NET 9", "10.11.2026", "W1")],
            b.Zeilen.Where(z => z.Produkt.StartsWith(".NET", StringComparison.Ordinal)).Select(z => (z.Produkt, z.Termin.Anzeige, Assert.Single(z.Worker))));
        // Die Bewertung speichert die Listen: Die weiteren Namen dürfen dabei nicht verloren gehen
        var gespeichert = System.Text.Json.JsonSerializer.Deserialize<Listen>(System.Text.Json.JsonSerializer.Serialize(Listen.Laden(SicherheitslisteTests.Listenordner)))!;
        Assert.Contains(gespeichert.Termine, t => t.Passt("Microsoft Windows Desktop Runtime - 6.0.36 (x64)"));
    }

    [Fact]
    public void Citrix_Workspace_App_zaehlt_nur_mit_dem_Hauptprogramm()
    {
        var b = Support(Heute, Worker("W1", Version(programme: string.Join(',', Programm("Citrix Workspace 2409", "24.9.0.1"), Programm("Citrix Workspace (DV)", "1"), Programm("Citrix Workspace (USB)", "2"), Programm("Citrix Workspace(SSON)", "3"),
            Programm("Citrix Workspace Inside", "4"), Programm("Citrix Workspace Environment Management Console", "5")))));
        Assert.Equal(["Citrix Workspace App 24.9.0.1"], b.OhneTermin);
    }

    [Theory]
    [InlineData("6.3.9600.1", "Server", "Windows Server 2012 R2 Standard")]
    [InlineData("10.0.19044.1", "Client", "Windows 10 Enterprise")]
    [InlineData("10.0.19044.1", "Client", "Windows 10 Pro")]
    public void Aelter_als_alle_belegten_Versionen_ist_auffaellig(string build, string art, string name)
    {
        var b = Support(Heute, Worker("W1", Version(build, art, name)));
        var a = Assert.Single(b.Aelter);
        Assert.Contains(name, a.Text);
        Assert.Equal(["W1"], a.Worker);
        Assert.Empty(b.OhneTermin);
    }

    [Theory]
    [InlineData("1912.0.6000.6", true)]
    [InlineData("2112.0.0.100", true)]
    [InlineData("7.16.0.100", true)]
    [InlineData("2212.1.0.100", false)]
    [InlineData("2402.0.100.1", false)]
    public void Citrix_VDA_ohne_Termin(string version, bool aelter)
    {
        var b = Support(Heute, Worker("W1", Version(programme: Programm("Citrix Virtual Apps and Desktops 7 - Virtual Delivery Agent", version))));
        Assert.Equal(aelter ? [$"Citrix VDA {version}"] : [], b.Aelter.Select(a => a.Text));
        Assert.Equal(aelter ? [] : [$"Citrix VDA {version}"], b.OhneTermin);
        Assert.DoesNotContain(b.Zeilen, z => z.Termin.Programm is not null);
    }

    [Fact]
    public void Citrix_VDA_7_15_ist_seit_2022_ohne_Support()
    {
        var z = Assert.Single(Support(Heute, Worker("W1", Version(programme: Programm("Citrix Virtual Delivery Agent 7.15", "7.15.9000.1")))).Zeilen, z => z.Termin.Programm is not null);
        Assert.Equal(("Citrix VDA 7.15 LTSR", "15.08.2022", Frist.Abgelaufen), (z.Produkt, z.Termin.Anzeige, z.Frist));
    }

    [Fact]
    public void Office_2021_und_Bedingung_fuer_Microsoft_365_Apps()
    {
        Assert.All(Mitgeliefert.Termine.Where(t => t.Produkt.EndsWith("2021", StringComparison.Ordinal)), t => Assert.Equal("13.10.2026", t.Anzeige));
        foreach (var id in new[] { "SUP-011", "SUP-012", "SUP-013" })
            Assert.Equal("Sicherheitsupdates bis 10.10.2028, nur für nicht verwaltete Geräte mit Updates direkt von Microsoft", Mitgeliefert.Termine.Single(t => t.Id == id).Hinweis);
    }

    [Fact]
    public void Ltsc_gilt_nicht_als_aelter() => Assert.Empty(Support(Heute, Worker("W1", Version("10.0.17763.1", "Client", "Windows 10 Enterprise LTSC 2019"))).Aelter);

    private static SystemDaten MitZertifikat(string name, string zertifikat, string bis, string zwecke = "\"1.3.6.1.5.5.7.3.1\"") => Worker(name,
        $$"""{ "zertifikate": { "Zertifikate": [{ "Name": "{{zertifikat}}", "Herausgeber": "Muster CA", "GueltigBis": "{{bis}}T23:59:59", "Zwecke": [{{zwecke}}], "SelbstSigniert": false }] } }""");

    [Fact]
    public void Zertifikat_abgelaufen_bald_spaeter()
    {
        var z = Zertifikate.Berechne([MitZertifikat("W1", "c", "2027-03-27"), MitZertifikat("W2", "b", "2027-03-26"), MitZertifikat("W3", "a", "2026-12-25", "\"1.2.3\"")], new(), Heute);
        Assert.Equal([("a", Frist.Abgelaufen, "andere"), ("b", Frist.Bald, "Serverauthentifizierung"), ("c", Frist.Spaeter, "Serverauthentifizierung")], z.Select(x => (x.Name, x.Frist, x.Zweck)));
    }

    [Fact]
    public void Gleiches_Zertifikat_auf_zwei_Workern_eine_Zeile() =>
        Assert.Equal(["W1", "W2"], Assert.Single(Zertifikate.Berechne([MitZertifikat("W2", "a", "2027-01-01"), MitZertifikat("W1", "a", "2027-01-01")], new(), Heute)).Worker);

    [Fact]
    public void Zertifikat_ohne_lesbares_Datum_fehlt_nicht_stillschweigend()
    {
        var b = Umgebungsbild.Berechne([MitZertifikat("W1", "a", "unbekannt"), MitZertifikat("W2", "b", "2027-01-01")], Mitgeliefert, new(), Heute);
        Assert.Contains("1 Zertifikat ohne lesbares Ablaufdatum: W1", b.Zertifikate.Luecken);
    }

    private static SystemDaten Teams(string name, string teams, string vda = "2402.0.1", string programme = "")
    {
        var v = Version(programme: Programm("Citrix 7 Virtual Delivery Agent", vda) + programme).Trim();
        return Worker(name, v[..^1] + $$""", "teams-edge": { "Teams": [{{teams}}], "EdgeRichtlinien": {} } }""");
    }

    private static Voraussetzung Punkt(string anfang, params SystemDaten[] w) => Assert.Single(TeamsEdge.Berechne(w).Voraussetzungen, v => v.Text.StartsWith(anfang, StringComparison.Ordinal));

    [Theory]
    [InlineData("\"24295.605.3225.8804\"", Erfuellung.Erfuellt)]
    [InlineData("\"3.99999.1.1\"", Erfuellung.Fehlt)]
    [InlineData("\"3.1.1.1\", \"26032.1.1.1\"", Erfuellung.Erfuellt)]
    public void Teams_Version_wird_als_Version_verglichen(string teams, Erfuellung stand) => Assert.Equal(stand, Punkt("Neues Teams", Teams("W1", teams)).Stand);

    [Theory]
    [InlineData("2203.0.3000.1", Erfuellung.Erfuellt)]
    [InlineData("2305.0.0.1", Erfuellung.Erfuellt)]
    [InlineData("2203.0.2000.1", Erfuellung.Fehlt)]
    [InlineData("2212.0.0.1", Erfuellung.Fehlt)]
    public void Vda_fuer_Teams(string vda, Erfuellung stand) => Assert.Equal(stand, Punkt("VDA", Teams("W1", "\"26032.1.1.1\"", vda)).Stand);

    [Fact]
    public void Kanaele_ab_Vda_2603_erfuellt_sonst_nicht_pruefbar()
    {
        Assert.Equal(Erfuellung.Erfuellt, Punkt("Kanäle", Teams("W1", "\"26032.1.1.1\"", "2603.0.0.1")).Stand);
        var p = Punkt("Kanäle", Teams("W1", "\"26032.1.1.1\"", "2603.0.0.1"), Teams("W2", "\"26032.1.1.1\""));
        Assert.Equal((Erfuellung.NichtPruefbar, "Richtlinie nicht gelesen"), (p.Stand, p.Grund));
        Assert.Equal(["W2"], p.Worker);
    }

    [Fact]
    public void Klassisches_Teams_und_nicht_gelesene_Version()
    {
        var alt = Worker("W2", Version(programme: Programm("Teams Machine-Wide Installer", "1.6")), ("teams-edge", NichtGelesen("Recht fehlt")));
        // Microsoft verlangt die Entfernung für die Optimierung nicht. Darum eine Angabe, keine Voraussetzung.
        var bild = TeamsEdge.Berechne([Teams("W1", "\"26032.1.1.1\""), alt]);
        Assert.DoesNotContain(bild.Voraussetzungen, v => v.Text.Contains("Klassisch", StringComparison.Ordinal));
        Assert.Equal(("noch auf 1", "W2"), (bild.Klassisch!.Anzeige, Assert.Single(bild.Klassisch.Worker)));
        Assert.Equal("nicht installiert", TeamsEdge.Berechne([Teams("W1", "\"26032.1.1.1\"")]).Klassisch!.Anzeige);
        var p = Punkt("Neues Teams", Teams("W1", "\"26032.1.1.1\""), alt);
        Assert.Equal((Erfuellung.NichtPruefbar, "Teams nicht gelesen"), (p.Stand, p.Grund));
    }

    /// <summary>Wer Teams nicht einsetzt, dem fehlt auch keine Voraussetzung.</summary>
    [Fact]
    public void Ohne_Teams_fehlt_keine_Voraussetzung()
    {
        var p = Assert.Single(TeamsEdge.Berechne([Teams("W1", "")]).Voraussetzungen);
        Assert.Equal((Erfuellung.NichtPruefbar, "auf keinem Worker installiert"), (p.Stand, p.Grund));
    }

    [Fact]
    public void Unlesbare_Version_von_Teams_heisst_nicht_dass_es_fehlt()
    {
        var p = Punkt("Neues Teams", Teams("W1", "\"unbekannt\""));
        Assert.Equal((Erfuellung.NichtPruefbar, "Teams nicht gelesen"), (p.Stand, p.Grund));
    }

    [Fact]
    public void Edge_nach_Hauptversion_und_Richtlinien_ohne_Urteil()
    {
        var b = TeamsEdge.Berechne([Teams("W1", "", programme: "," + Programm("Microsoft Edge", "143.0.1.2")), Teams("W2", "", programme: "," + Programm("Microsoft Edge", "143.0.9.9"))]);
        Assert.Equal(["143"], b.EdgeVersionen.Select(e => e.Text));
        Assert.Equal([("StartupBoostEnabled", "nicht gesetzt"), ("BackgroundModeEnabled", "nicht gesetzt")], b.EdgeRichtlinien.Select(r => (r.Merkmal, r.Meiste!.Text)));
    }

    [Fact]
    public void Ballast_zaehlt_nur_laufende_oder_automatische_Dienste()
    {
        var b = Ballast.Berechne([Worker("W1", """
            { "ballast": { "Dienste": [{ "Name": "SysMain", "Start": "Auto", "Laeuft": false }, { "Name": "WSearch", "Start": "Manual", "Laeuft": true }, { "Name": "VSS", "Start": "Manual", "Laeuft": false }, { "Name": "Beispiel", "Start": "Auto", "Laeuft": true }],
              "Aufgaben": ["ScheduledDefrag", "Andere"], "Autostarts": [{ "Name": "Tray", "Datei": "tray.exe" }] } }
            """)], Mitgeliefert.Ballast);
        Assert.Equal(["SysMain", "WSearch"], b.Dienste.Select(d => d.Text));
        Assert.Equal(["ScheduledDefrag"], b.Aufgaben.Select(d => d.Text));
        Assert.Equal(["Tray (tray.exe)"], b.Autostarts.Select(d => d.Text));
    }

    [Fact]
    public async Task Grenzwerte_lassen_sich_aendern_und_werden_geprueft()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        Assert.Equal(new Grenzwerte(365, 90, 60, 85), await c.GetFromJsonAsync<Grenzwerte>("/api/einstellungen/grenzwerte"));
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync("/api/einstellungen/grenzwerte", new Grenzwerte(180, 30, 45, 100))).StatusCode);
        Assert.Equal(new Grenzwerte(180, 30, 45, 100), await c.GetFromJsonAsync<Grenzwerte>("/api/einstellungen/grenzwerte"));
        foreach (var falsch in new Grenzwerte[] { new(0), new(ZertifikatTage: 0), new(AnmeldungSekunden: 0), new(AuslastungProzent: 0), new(AuslastungProzent: 101), new(SupportTage: 36501) })
            Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/einstellungen/grenzwerte", falsch)).StatusCode);
    }

    private const string OhneBedeutung = """{ "version": { "Windows": 1, "Office": [], "Programme": [1, {}] }, "zertifikate": { "Zertifikate": [{ "Name": "a", "GueltigBis": "x" }, 3] }, "teams-edge": [], "ballast": { "Dienste": "a", "Aufgaben": {}, "Autostarts": [5] } }""";

    [Fact]
    public void Unerwartete_Daten_brechen_nichts_ab()
    {
        SystemDaten[] w = [Worker("W1", OhneBedeutung)];
        Assert.Empty(Support(Heute, w).Zeilen);
        Assert.Empty(Zertifikate.Berechne(w, new(), Heute));
        Assert.Empty(TeamsEdge.Berechne(w).EdgeVersionen);
        Assert.Empty(Ballast.Berechne(w, Mitgeliefert.Ballast).Dienste);
    }
}
