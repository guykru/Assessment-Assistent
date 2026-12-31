using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Tests;

/// <summary>Alle Kunden, Systeme und eigenen Programme sind erfunden.</summary>
public sealed class NamensschutzTests
{
    private static readonly IReadOnlyDictionary<string, string> Bekannte =
        BekannteNamen.Lade(Path.Combine(Programm.Ordner, "listen"), new HashSet<string> { "Citrix Desktop Service", "Group Policy Drive Maps" });
    private static readonly Systemname[] Systeme = [new("SRV-CTX-01", true), new("SRV-CTX-02", true), new("SRV-DC-01", false)];

    private static Namensschutz Schutz(params string[] frei) => new("Muster Treuhand AG", Systeme, Bekannte, frei.ToHashSet());

    [Theory]
    [InlineData("outlook.exe", Namensart.Programm, "OUTLOOK.EXE")]
    [InlineData("NTDLL.DLL", Namensart.Modul, "ntdll.dll")]
    [InlineData("citrix desktop service", Namensart.Dienst, "Citrix Desktop Service")]
    [InlineData("Drive Maps", Namensart.Programm, "Drive Maps")]
    [InlineData("microsoft teams", Namensart.Programm, "Microsoft Teams")]
    public void Bekannte_Namen_bleiben_in_der_Schreibweise_der_Liste(string name, Namensart art, string erwartet)
    {
        var s = Schutz();
        Assert.Equal(erwartet, s.Nimm(name, art));
        Assert.Empty(s.Zuordnung);
    }

    [Theory]
    [InlineData("Microsoft-Muster-Agent", Namensart.Dienst, "Dienst A")]
    [InlineData("TreuhandTool.exe", Namensart.Programm, "Programm A")]
    [InlineData("srvctx01agent.exe", Namensart.Programm, "Programm A")]
    [InlineData("Laufwerke Bern", Namensart.Richtlinie, "Richtlinie A")]
    public void Namen_mit_Kunde_oder_System_und_Richtlinien_lassen_sich_nicht_freigeben(string name, Namensart art, string erwartet)
    {
        var s = Schutz(name);
        Assert.Equal(erwartet, s.Nimm(name, art));
        Assert.Equal((false, false), (s.Zuordnung.Single().Freigebbar, s.Zuordnung.Single().Freigegeben));
    }

    [Fact]
    public void Freigabe_gilt_einzeln_und_verschiebt_keinen_Buchstaben()
    {
        Namensschutz ohne = Schutz(), mit = Schutz("DokuPlus.dll");
        Assert.Equal(("Add-in A", "Add-in B", "Add-in A"), (ohne.Nimm("DokuPlus.dll", Namensart.Addin), ohne.Nimm("ScanFix.dll", Namensart.Addin), ohne.Nimm("dokuplus.DLL", Namensart.Addin)));
        Assert.Equal(("DokuPlus.dll", "Add-in B"), (mit.Nimm("DokuPlus.dll", Namensart.Addin), mit.Nimm("ScanFix.dll", Namensart.Addin)));
        Assert.Equal([new Ersatz("DokuPlus.dll", "Add-in A", Namensart.Addin, true, true), new Ersatz("ScanFix.dll", "Add-in B", Namensart.Addin, true, false)], mit.Zuordnung);
    }

    [Fact]
    public void Systeme_bekommen_immer_denselben_Ersatz()
    {
        var s = Schutz("SRV-CTX-02");
        Assert.Equal(("Worker 1", "Server 1", "Worker 2", "Worker 1"), (s.Nimm("SRV-CTX-02", Namensart.Worker), s.Nimm("srv-dc-01.muster.local", Namensart.Server), s.Nimm("SRV-CTX-01", Namensart.Worker), s.Nimm("srv-ctx-02", Namensart.Worker)));
        Assert.All(s.Zuordnung, e => Assert.False(e.Freigebbar || e.Freigegeben));
    }

    [Fact]
    public void Nach_Z_folgt_AA_und_die_Antwort_bekommt_die_richtigen_Namen()
    {
        var s = Schutz();
        for (var i = 1; i <= 28; i++) s.Nimm($"werkzeug{i}.exe", Namensart.Programm);
        s.Nimm("SRV-CTX-01", Namensart.Worker);
        Assert.Equal("Programm AA", s.Zuordnung[26].Ersatzname);
        Assert.Equal("werkzeug27.exe vor werkzeug1.exe auf SRV-CTX-01, nicht Programm ABC oder Worker 10.",
            Namensschutz.Zurueck("Programm AA vor Programm A auf Worker 1, nicht Programm ABC oder Worker 10.", s.Zuordnung));
    }

    [Fact]
    public void Eine_Frage_verliert_Systeme_Kunde_Adressen_und_Pfade()
    {
        var s = Schutz();
        s.Nimm("SRV-CTX-01", Namensart.Worker);
        Assert.Equal("Auf Worker 1 ([entfernt]) bei [entfernt]-[entfernt], [entfernt], [entfernt]",
            s.Frage(@"Auf srv ctx 01 (10.1.2.3) bei Müster-Treuhand, erika@muster.ch, \\srv-dc-01\daten"));
    }

    [Theory]
    [InlineData("SRVCTX02 stürzt ab", "Worker 1 stürzt ab")]
    [InlineData("srv-ctx-02.firma.local stürzt ab", "Worker 1 stürzt ab")]
    [InlineData("srv_dc_01 fehlt", "Server 1 fehlt")]
    [InlineData("srv-ctx-01a und xsrvctx01", "[entfernt] und [entfernt]")]
    [InlineData("Der Musterkunde und MUSTER", "Der [entfernt] und [entfernt]")]
    [InlineData(@"MUSTER\erika.muster auf C:\Users\erika\x.txt hier", "[entfernt] auf [entfernt] hier")]
    [InlineData("Netz fe80::1c2d:3e4f:1 und https://intranet.muster.ch/x", "Netz [entfernt] und [entfernt]")]
    [InlineData("im AD von firma.local", "im AD von [entfernt]")]
    [InlineData("Seit 08:14:20 mit Version 16.0.17928.20216, Code 0xC0000005?", "Seit 08:14:20 mit Version 16.0.17928.20216, Code 0xC0000005?")]
    [InlineData("Hilft ein Update von OUTLOOK.EXE auf dem neusten Stand?", "Hilft ein Update von OUTLOOK.EXE auf dem neusten Stand?")]
    public void Fragen_in_vielen_Schreibweisen(string frage, string erwartet) => Assert.Equal(erwartet, Schutz().Frage(frage));

    [Fact]
    public void Ersetzte_Programme_verschwinden_auch_aus_Fragen_freigegebene_bleiben()
    {
        var s = Schutz("ScanFix.dll");
        s.Nimm("DokuPlus.dll", Namensart.Addin);
        s.Nimm("ScanFix.dll", Namensart.Addin);
        Assert.Equal("Liegt es an Add-in A oder Add-in A? Oder an ScanFix.dll?", s.Frage("Liegt es an dokuplus.dll oder DokuPlus? Oder an ScanFix.dll?"));
    }

    [Fact]
    public void Mit_bisheriger_Zuordnung_geht_es_weiter()
    {
        var erste = Schutz();
        erste.Nimm("SRV-CTX-02", Namensart.Worker);
        var zweite = new Namensschutz("Muster Treuhand AG", Systeme, Bekannte, new HashSet<string>(), erste.Zuordnung);
        Assert.Equal("Worker 2 oder Worker 1", zweite.Frage("SRV-CTX-01 oder SRV-CTX-02"));
        Assert.Single(erste.Zuordnung);
    }

    [Fact]
    public void Die_Liste_ist_vollstaendig_belegt_und_ohne_Doppelte() => Assert.True(Bekannte.Count > 150);
}
