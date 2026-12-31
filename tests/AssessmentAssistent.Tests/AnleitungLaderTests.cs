using System.Text.Json;
using AssessmentAssistent.Anleitungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

public sealed class AnleitungLaderTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-anleitungen-").FullName;

    private const string Gueltig = """
        id: beispiel
        regeln: [EVT-001]
        hersteller: Beispiel
        quellen:
          - adresse: https://learn.microsoft.com/erfunden
            stand_der_quelle: 2026-12-26
        schritte:
          - id: ansehen
            phase: ursache
            titel: Dienst auf dem Worker ansehen
            befehl: Get-Service -Name {dienst}
            art: liest
            erwartet: Running
            folgen:
              - wenn: Stopped
                dann: Dienst starten
                weiter: starten
          - id: starten
            phase: beheben
            titel: Dienst starten
            befehl: Start-Service -Name {dienst}
            art: aendert
            risiko: Der Dienst fällt wieder aus.
            rueckweg: Dienst anhalten.
          - id: pruefen
            phase: pruefen
            titel: Dienst läuft
        """;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private Anleitungssatz Lade(params string[] dateien)
    {
        for (var i = 0; i < dateien.Length; i++) File.WriteAllText(Path.Combine(_ordner, i == 0 ? "beispiel.yaml" : $"beispiel{i + 1}.yaml"), dateien[i]);
        return AnleitungLader.Laden(_ordner);
    }

    /// <summary>Jeder Fehler nennt Datei und Grund.</summary>
    private void Scheitert(string grund, params string[] dateien)
    {
        var e = Assert.Throws<InvalidDataException>(() => Lade(dateien));
        Assert.Contains(".yaml: ", e.Message);
        Assert.Contains(grund, e.Message);
    }

    private static string Ohne(string zeile) => string.Join('\n', Gueltig.Split('\n').Where(z => z.Trim() != zeile));
    private static string Mit(string alt, string neu) => Gueltig.Contains(alt) ? Gueltig.Replace(alt, neu) : throw new ArgumentException(alt);

    [Fact]
    public void Gueltige_laedt()
    {
        var a = Assert.Single(Lade(Gueltig).Alle);
        Assert.Equal(["ansehen", "starten", "pruefen"], a.Schritte.Select(s => s.Id));
        Assert.Equal((Phase.Ursache, Befehlsart.Liest, "Running"), (a.Schritte[0].Phase, a.Schritte[0].Art!.Value, a.Schritte[0].Erwartet));
        Assert.Equal(new Folge("Stopped", "Dienst starten", "starten"), Assert.Single(a.Schritte[0].Folgen));
        Assert.Equal(new Anleitungsquelle("https://learn.microsoft.com/erfunden", new(2026, 12, 26)), Assert.Single(a.Quellen));
    }

    [Fact]
    public void Mitgelieferte_laden()
    {
        var alle = AnleitungLader.Laden(Path.Combine(Start.Programm.Ordner, "anleitungen")).Alle;
        Assert.NotEmpty(alle);
        Assert.All(alle.SelectMany(a => a.Quellen), q => Assert.DoesNotContain("example.com", q.Adresse));
        var bekannt = RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "regeln")).Regeln.Select(r => r.Id).ToHashSet();
        Assert.Empty(alle.SelectMany(a => a.Regeln).Except(bekannt));
    }

    /// <summary>Regeln zu Active Directory, Entra ID und Programmen folgen in Paket 4.</summary>
    [Fact]
    public void Jede_Regel_hat_eine_Anleitung()
    {
        var anleitungen = AnleitungLader.Laden(Path.Combine(Start.Programm.Ordner, "anleitungen"));
        var ohne = RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "regeln")).Regeln.Where(r => (r.Ereignis is not null || r.Bereich is "defender" or "fslogix" or "version") && anleitungen.Zu(r) is null).Select(r => r.Id);
        Assert.Empty(ohne);
    }

    /// <summary>Nennt die App eine Herkunft, gibt es dort auch einen Weg.</summary>
    [Fact]
    public void Zu_jeder_bekannten_Herkunft_gibt_es_einen_Weg()
    {
        var anleitungen = AnleitungLader.Laden(Path.Combine(Start.Programm.Ordner, "anleitungen"));
        foreach (var regel in RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "regeln")).Regeln.Where(r => r.Herkunft is not null))
        {
            var wege = anleitungen.Zu(regel)!.Schritte.SelectMany(s => s.Wege).Select(w => w.Name).ToHashSet();
            Assert.True(regel.Herkunft!.Richtlinie.Count == 0 || wege.Contains(Wegart.Gruppenrichtlinie), regel.Id);
            Assert.True(regel.Herkunft.Mdm.Count == 0 || wege.Contains(Wegart.Intune), regel.Id);
            Assert.True(wege.Contains(Wegart.Lokal), regel.Id);
        }
    }

    private const string Wege = """
        wege:
              lokal:
                befehl: Set-MpPreference -ExclusionPath {eintrag}
                art: aendert
              gruppenrichtlinie:
                punkte: [Auf dem Worker ansehen]
        """;

    private static string MitWegen(string wege = Wege) => Mit("befehl: Start-Service -Name {dienst}\n    art: aendert", wege);

    [Fact]
    public void Wege_laden_in_fester_Reihenfolge()
    {
        var satz = Lade(MitWegen());
        var wege = satz.Alle[0].Schritte[1].Wege;
        Assert.Equal([Wegart.Gruppenrichtlinie, Wegart.Lokal], wege.Select(w => w.Name));
        Assert.Equal((Befehlsart.Aendert, "Auf dem Server ansehen"), (wege[1].Art, satz.Alle[0].Fuer(server: true).Schritte[1].Wege[0].Punkte[0]));
    }

    [Fact]
    public void Falsche_Wege()
    {
        Scheitert("mindestens zwei", MitWegen("wege:\n      lokal:\n        punkte: [A]"));
        Scheitert("ist leer", MitWegen("wege:\n      intune:\n        rueckweg: A\n      lokal:\n        punkte: [A]"));
        Scheitert("ersetzen befehl", MitWegen(Wege + "\n    punkte: [A]"));
        Scheitert("zur Phase beheben", Gueltig + "\n    wege:\n      intune:\n        punkte: [A]\n      lokal:\n        punkte: [A]");
        Scheitert("risiko und rueckweg", MitWegen().Replace("    rueckweg: Dienst anhalten.\n", ""));
        Scheitert("Unbekannter Platzhalter", MitWegen(Wege.Replace("{eintrag}", "{fremd}")));
        Scheitert("befehl und art", MitWegen(Wege.Replace("art: aendert", "rueckweg: A")));
    }

    [Fact]
    public void Server_lesen_nichts_von_Workern_oder_Images()
    {
        var anleitungen = AnleitungLader.Laden(Path.Combine(Start.Programm.Ordner, "anleitungen"));
        foreach (var regel in RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "regeln")).Regeln.Where(r => r.Ereignis is not null && r.NurServer))
            Assert.DoesNotMatch("Worker|Image|Wartungsmodus|Citrix|Studio|Sitzungen je", JsonSerializer.Serialize(anleitungen.Zu(regel), new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }

    [Theory]
    [InlineData("risiko: Der Dienst fällt wieder aus.")]
    [InlineData("rueckweg: Dienst anhalten.")]
    public void Aendern_ohne_Risiko_oder_Rueckweg(string zeile) => Scheitert("risiko und rueckweg", Ohne(zeile));

    [Theory]
    [InlineData("Remove-Item x")]
    [InlineData("chkdsk C: /f")]
    [InlineData("Test-ComputerSecureChannel -Repair")]
    [InlineData("Test-ComputerSecureChannel -rep")]
    [InlineData("Get-Item x; Stop-Service y")]
    [InlineData("Get-Service x | Stop-Service")]
    [InlineData("Get-Service x | ForEach-Object { $_.Stop() }")]
    [InlineData("w32tm /resync")]
    [InlineData("nltest /sc_reset")]
    [InlineData("ipconfig /release")]
    public void Aendernder_Befehl_als_liest(string befehl) => Scheitert("liest nur", Mit("Get-Service -Name {dienst}", $"'{befehl}'"));

    [Theory]
    [InlineData("Get-Service -Name {dienst} | Select-Object Status, StartType")]
    [InlineData("Test-NetConnection -ComputerName {dienst} -Port 3268")]
    [InlineData("Test-ComputerSecureChannel")]
    [InlineData("Resolve-DnsName {dienst}")]
    [InlineData("gpresult /r /scope computer")]
    [InlineData("w32tm /query /status")]
    [InlineData("nltest /sc_query")]
    [InlineData("chkdsk C:")]
    [InlineData("setspn -Q {dienst}")]
    [InlineData("netstat -anob")]
    public void Lesender_Befehl(string befehl) => Assert.Single(Lade(Mit("Get-Service -Name {dienst}", $"'{befehl}'")).Alle);

    [Fact] public void Sprung_zu_unbekanntem_Schritt() => Scheitert("Unbekannter Schritt: weg", Mit("weiter: starten", "weiter: weg"));
    [Fact] public void Sprung_zu_einem_Schritt_der_wegfaellt() => Scheitert("fällt", Mit("titel: Dienst starten", "titel: Dienst starten\n    nur_fuer: worker"));
    [Fact] public void Doppelter_Schritt() => Scheitert("doppelt", Mit("- id: pruefen", "- id: starten"));
    [Fact] public void Doppelte_Kennung() => Scheitert("doppelt", Gueltig, Gueltig.Replace("EVT-001", "EVT-002"));
    [Fact] public void Regel_in_zwei_Anleitungen() => Scheitert("EVT-001 gehört zu zwei Anleitungen", Gueltig, Gueltig.Replace("id: beispiel", "id: beispiel2"));
    [Fact] public void Unbekannter_Platzhalter() => Scheitert("Unbekannter Platzhalter: {konto}", Mit("Get-Service -Name {dienst}", "Get-Service -Name {konto}"));
    [Theory]
    [InlineData("Get-Service -Name '{dienst}'")]
    [InlineData("Get-Service -Name \"{dienst}\"")]
    [InlineData("Get-Service -Name \"a {dienst} b\"")]
    [InlineData("Get-Service -Name x{dienst}")]
    public void Platzhalter_in_Anfuehrungszeichen(string befehl) => Scheitert("allein", Mit("befehl: Get-Service -Name {dienst}", $"befehl: |-\n      {befehl}"));
    [Fact] public void Mehrere_Zeilen() => Scheitert("eine Zeile", Mit("befehl: Get-Service -Name {dienst}", "befehl: |-\n      Get-Service\n      Get-Process"));
    [Fact] public void Fremde_Quelle() => Scheitert("Quelle", Mit("https://learn.microsoft.com/erfunden", "https://learn.microsoft.com.fremd.test/x"));
    [Fact] public void Ohne_Quelle() => Scheitert("Quelle", Mit("quellen:\n  - adresse: https://learn.microsoft.com/erfunden\n    stand_der_quelle: 2026-12-26", "quellen: []"));
    [Fact] public void Unbekanntes_Feld() => Scheitert("Unbekanntes Feld: hinweis", Mit("titel: Dienst läuft", "hinweis: x"));
    [Fact] public void Befehl_ohne_Art() => Scheitert("art", Mit("    art: liest\n", ""));
    [Fact] public void Phasen_in_falscher_Reihenfolge() => Scheitert("Reihenfolge", Mit("phase: pruefen", "phase: vorbereiten"));
    [Theory]
    [InlineData("phase: beheben", "phase: ursache")]
    [InlineData("titel: Dienst läuft", "titel: Dienst läuft\n    nur_fuer: worker")]
    public void Beheben_und_Pruefen_sind_Pflicht(string alt, string neu) => Scheitert("braucht je einen Schritt", Mit(alt, neu));
    [Theory]
    [InlineData("kontrolle")]
    [InlineData("zuerst-1")]
    [InlineData("Gross")]
    public void Vergebene_oder_falsche_Kennung(string id) => Scheitert("Kennung", Mit("- id: pruefen", $"- id: {id}"));

    [Fact]
    public void Eingabe_ist_ein_Platzhalter()
    {
        var a = Lade(Mit("befehl: Get-Service -Name {dienst}", "eingaben:\n      - name: controller\n        text: Name des Controllers\n    befehl: Resolve-DnsName {controller}")).Alle[0];
        Assert.Equal(new Eingabe("controller", "Name des Controllers"), Assert.Single(a.Schritte[0].Eingaben));
    }

    [Fact]
    public void Fuer_Server_ersetzt_das_Wort_und_laesst_Schritte_weg()
    {
        var a = Lade(Mit("  - id: starten", "  - id: image\n    phase: beheben\n    titel: Im Image beheben\n    nur_fuer: worker\n  - id: plan\n    phase: beheben\n    titel: Wartungsfenster planen\n    nur_fuer: server\n  - id: starten")).Alle[0];
        Assert.Equal(["ansehen", "plan", "starten", "pruefen"], a.Fuer(server: true).Schritte.Select(s => s.Id));
        Assert.Equal("Dienst auf dem Server ansehen", a.Fuer(server: true).Schritte[0].Titel);
        Assert.Equal(["ansehen", "image", "starten", "pruefen"], a.Fuer(server: false).Schritte.Select(s => s.Id));
        Assert.Equal("Dienst auf dem Worker ansehen", a.Fuer(server: false).Schritte[0].Titel);
    }
}
