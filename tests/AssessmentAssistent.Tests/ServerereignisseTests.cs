using System.Text.Json;
using System.Text.Json.Nodes;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Gewöhnliche Server haben eigene Befunde. Alle Namen und Zeiten sind erfunden.</summary>
public sealed class ServerereignisseTests
{
    private const string Absturz = "Application Error", Dienste = "Service Control Manager", Kernel = "Microsoft-Windows-Kernel-Power", Stopp = "Microsoft-Windows-WER-SystemErrorReporting";
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
    private static readonly Schwellen Sieben = new() { MindestensTage = 7 };

    private sealed record Gruppe(string Quelle, int Id, int Anzahl, string Programm = "", string Grund = "", string Code = "", params string[] Um);

    private static SystemDaten System(string name, string modus, double tage, bool seitStart, params Gruppe[] gruppen)
    {
        var ids = Satz.Regeln.Where(r => r.Ereignis is not null).SelectMany(r => r.Ereignis!.Ereignisse).Distinct();
        var ereignis = JsonSerializer.SerializeToElement(new
        {
            TageGewaehlt = 14, LetzterStart = "2026-12-26T06:01:00",
            Protokolle = new[] { new { Name = "System", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-01T08:00:00", TageGelesen = tage, SeitStart = seitStart } },
            Quellen = ids.Select(e => new { e.Quelle, Protokoll = "System", Ids = new[] { e.Id }, Gelesen = true, Grund = "" }),
            Gruppen = gruppen.Select(g => new { g.Quelle, g.Id, Stufe = "Fehler", g.Programm, Modul = "", g.Code, Textklasse = "", g.Anzahl, g.Grund, Name = "", Einstufung = "", Zeitpunkte = g.Um.Select(u => $"2026-12-26T{u}:00") }),
            Weitere = Array.Empty<object>(),
        });
        return new(name, modus, new Dictionary<string, Bereichsstand> { ["ereignis"] = new("gelesen", "", []) }, new Dictionary<string, JsonElement> { ["ereignis"] = ereignis });
    }

    private static SystemDaten Server(string name, params Gruppe[] gruppen) => System(name, "Server", 14, false, gruppen);
    private static SystemDaten Worker(string name, params Gruppe[] gruppen) => System(name, "Worker", 14, false, gruppen);
    private static Ergebnis Befund(string regel, params SystemDaten[] systeme) => Bewerter.Bewerte(Satz, systeme, Sieben).Single(e => e.Regel.Id == regel);

    [Fact]
    public void Worker_und_Server_bleiben_getrennt()
    {
        SystemDaten[] alle = [Server("SRV-APP01", new Gruppe(Absturz, 1000, 12, "beispiel.exe")), Worker("CTX-W001", new Gruppe(Absturz, 1000, 11, "outlook.exe"))];
        Assert.Equal("beispiel.exe: 12-mal auf 1 Server", Befund("EVT-101", alle).Gelesen);
        Assert.Equal("outlook.exe: 11-mal auf 1 Worker", Befund("EVT-001", alle).Gelesen);
        Assert.Equal(("SRV-APP01", "Server"), Assert.Single(Befund("EVT-101", alle).Einzeln.Select(e => (e.System, e.Rolle))));
        Assert.Null(Befund("EVT-101", alle).Eingrenzung);
    }

    /// <summary>7031 heisst: Windows hat danach eine Massnahme ausgeführt. Ausgefallen ist der Dienst trotzdem.</summary>
    [Fact]
    public void Dienst_mit_und_ohne_Massnahme_zaehlt_zusammen()
    {
        Assert.Equal((Status.Abweichend, "Beispieldienst: 12-mal auf 1 Worker"), (Befund("EVT-022", Worker("CTX-W001", new Gruppe(Dienste, 7031, 12, "Beispieldienst"))) is var a ? (a.Status, a.Gelesen) : default));
        Gruppe[] beide = [new(Dienste, 7031, 6, "Beispieldienst"), new(Dienste, 7034, 5, "Beispieldienst")];
        Assert.Equal("Beispieldienst: 11-mal auf 1 Worker", Befund("EVT-022", Worker("CTX-W001", beide)).Gelesen);
        Assert.Equal("Beispieldienst: 11-mal auf 1 Server", Befund("EVT-122", Server("SRV-APP01", beide)).Gelesen);
    }

    [Fact]
    public void Nicht_uebernommene_Einstellungen_je_Bereich()
    {
        const string Laufwerke = "Group Policy Drive Maps";
        SystemDaten[] alle = [.. new[] { "CTX-W001", "CTX-W002", "CTX-W003" }.Select(n => Worker(n, new Gruppe(Laufwerke, 4098, 4, "Drive Maps", "Benutzer", "0x80070005")))];
        Assert.Equal((Status.Abweichend, "Drive Maps: 12-mal auf 3 Workern"), (Befund("EVT-032", alle).Status, Befund("EVT-032", alle).Gelesen));
        Assert.Equal(Status.NichtAnwendbar, Befund("EVT-132", alle).Status);
        Assert.Empty(Ereignisse.OhneGeprueft(Satz, alle));
        // Ein Sammler vor 1.13 nennt die Quellen nicht
        var alt = Worker("CTX-W001");
        var ohne = JsonNode.Parse(alt.Daten["ereignis"].GetRawText())!;
        ohne["Quellen"] = new JsonArray();
        Assert.Equal(Status.NichtPruefbar, Befund("EVT-032", alt with { Daten = new Dictionary<string, JsonElement> { ["ereignis"] = JsonSerializer.SerializeToElement(ohne) } }).Status);
    }

    /// <summary>Server sind verschieden: Je 5-mal auf zwei Servern ist noch keine Häufung.</summary>
    [Theory]
    [InlineData(5, 5, 0, Status.Erfuellt, "höchstens")]
    [InlineData(10, 0, 0, Status.Abweichend, "10-mal auf 1 Server")]
    [InlineData(1, 1, 1, Status.Abweichend, "3-mal auf 3 Servern")]
    public void Zehnmal_auf_demselben_Server_oder_auf_dreien(int a, int b, int c, Status status, string gelesen)
    {
        SystemDaten S(string name, int n) => n == 0 ? Server(name) : Server(name, new Gruppe(Dienste, 7034, n, "Beispieldienst"));
        var e = Befund("EVT-122", S("SRV-APP01", a), S("SRV-APP02", b), S("SRV-APP03", c));
        Assert.Equal(status, e.Status);
        if (status == Status.Abweichend) Assert.EndsWith(gelesen, e.Gelesen); else Assert.Contains("10-mal auf 2 Servern", e.Gelesen);
    }

    [Theory]
    [InlineData("EVT-120", Kernel, 41)]
    [InlineData("EVT-121", Stopp, 1001)]
    [InlineData("EVT-126", "Ntfs", 55)]
    [InlineData("EVT-126", "Ntfs", 98)]
    [InlineData("EVT-140", "Microsoft-Windows-Windows Defender", 1116)]
    [InlineData("EVT-141", "Microsoft-Windows-Windows Defender", 1119)]
    public void Ab_einem_Mal(string regel, string quelle, int id) => Assert.Equal(Status.Abweichend, Befund(regel, Server("SRV-FILE01", new Gruppe(quelle, id, 1))).Status);

    /// <summary>Tage mehrerer Server ergeben nie zusammen sieben, sie sind verschieden.</summary>
    [Fact]
    public void Tage_mehrerer_Server_zaehlen_nicht_zusammen()
    {
        var e = Befund("EVT-120", System("SRV-APP01", "Server", 4, true), System("SRV-APP02", "Server", 4, true), Server("SRV-FILE01"));
        Assert.Equal([Status.NichtPruefbar, Status.NichtPruefbar, Status.Erfuellt], e.Einzeln.Select(x => x.Status));
        Assert.Contains("4 von 14 Tagen", e.Einzeln[0].Grund);
        Assert.DoesNotContain("zusammen", e.Grund);
        Assert.DoesNotContain("Worker", e.Grund);
    }

    [Theory]
    [InlineData("EVT-101", "Ab 10-mal auf demselben Server oder auf 3 Servern")]
    [InlineData("EVT-120", "Schon ab einem Ereignis")]
    [InlineData("EVT-001", "Ab 3 Workern oder 10-mal")]
    public void Vorgabe_nennt_die_Schwelle(string regel, string text) => Assert.Equal(text, Berichte.Vorgabetext.Aus(Satz.Regeln.Single(r => r.Id == regel), new()));

    /// <summary>Ein ZIP vor Sammler 1.10 enthält von Servern keine Ereignisse.</summary>
    [Fact]
    public void Altes_ZIP_ist_nicht_erfuellt()
    {
        var alt = new SystemDaten("SRV-FILE01", "Server", new Dictionary<string, Bereichsstand> { ["defender"] = new("gelesen", "", []) }, new Dictionary<string, JsonElement> { ["defender"] = JsonSerializer.SerializeToElement(new { }) });
        var e = Befund("EVT-120", alt);
        Assert.Equal(Status.NichtPruefbar, e.Status);
        Assert.Contains("nicht gelesen", e.Einzeln[0].Grund);
    }

    [Fact]
    public void Gemeinsame_Ursache_verweist_auf_den_Befund_fuer_Server()
    {
        SystemDaten Bei(string name) => Server(name, new Gruppe(Dienste, 7000, 5, "Beispieldienst", Um: ["06:04"]), new Gruppe("NETLOGON", 5719, 1, Um: ["06:02"]));
        var a = Assert.Single(Befund("EVT-123", Bei("SRV-APP01"), Bei("SRV-APP02"), Bei("SRV-APP03"), Worker("CTX-W001", new Gruppe("NETLOGON", 5719, 1, Um: ["06:02"]))).Zusammenhang!.Ausloeser);
        Assert.Equal(("EVT-131", "Server gestartet"), (a.RegelId, a.Ablauf[0].Text));
        Assert.Equal("EVT-121", Befund("EVT-120", Server("SRV-APP01", new Gruppe(Kernel, 41, 1, Grund: "Bluescreen", Code: "0x0000009F", Um: ["09:40"]))).Zusammenhang!.Bluescreen!.RegelId);
        Assert.Equal("EVT-021", Befund("EVT-020", Worker("CTX-W001", new Gruppe(Kernel, 41, 1, Grund: "Bluescreen", Code: "0x0000009F", Um: ["09:40"]))).Zusammenhang!.Bluescreen!.RegelId);
    }

    /// <summary>Ohne Server gibt es nichts zu prüfen. 18 Befunde «nicht prüfbar» wären eine Lücke, die es nicht gibt.</summary>
    [Fact]
    public void Ohne_Server_nicht_anwendbar()
    {
        var e = Befund("EVT-120", Worker("CTX-W001"));
        Assert.Equal((Status.NichtAnwendbar, "Es sind keine gewöhnlichen Server gelesen"), (e.Status, e.Grund));
        Assert.Equal(Status.NichtPruefbar, Befund("EVT-020", Server("SRV-APP01")).Status);
    }

    /// <summary>Jede Regel für Server hat dieselbe Quelle und dieselben Ereignisse wie ihr Gegenstück und spricht nicht von Workern.</summary>
    [Fact]
    public void Dreiundzwanzig_Gegenstuecke()
    {
        var regeln = Satz.Regeln.ToDictionary(r => r.Id);
        Regel[] server = [.. Satz.Regeln.Where(r => r.Ereignis is not null && r.GiltFuer is ["server"])];
        Assert.Equal(23, server.Length);
        Assert.All(server, r =>
        {
            var w = regeln[$"EVT-0{r.Id[^2..]}"];
            Assert.Equal(w.Ereignis!.Ereignisse, r.Ereignis!.Ereignisse);
            Assert.Equal((w.Quelle, w.GeprueftAm, w.Schwere, w.Ereignis.Zaehlweise, w.Ereignis.NichtNeben), (r.Quelle, r.GeprueftAm, r.Schwere, r.Ereignis.Zaehlweise, r.Ereignis.NichtNeben));
            Assert.Equal(w.Ereignis.AbEinem || r.Id == "EVT-120", r.Ereignis.AbEinem);
            Assert.Contains("auf Servern", r.Titel);
            Assert.DoesNotMatch("Worker|Sitzung|Image|Provisioning", $"{r.Titel} {r.Begruendung} {r.Massnahme}");
        });
    }
}
