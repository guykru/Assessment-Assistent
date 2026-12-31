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

    [Theory]
    [InlineData("Gebr. Weiß GmbH", "Weiss und WEISS melden", "[entfernt] und [entfernt] melden")]
    [InlineData("Banque de Neuchâtel SA", "Neuchatel de la", "[entfernt] de la")]
    [InlineData("Señor Ibañez SA", "Ibanez, Senor", "[entfernt], [entfernt]")]
    [InlineData("Hölzli Bau AG", "Ho\u0308lzli, HOELZLI und Holzli", "[entfernt], [entfernt] und [entfernt]")]
    [InlineData("Hölzli Bau AG", "Hö\u00adlz\u200bli meldet", "[entfernt] meldet")]
    [InlineData("Müller und Söhne AG", "Absturz und Neustart", "Absturz und Neustart")]
    [InlineData("ABC AG", "ABCTool auf abc", "[entfernt] auf [entfernt]")]
    public void Der_Kunde_verschwindet_in_jeder_Schreibweise(string kunde, string frage, string erwartet) =>
        Assert.Equal(erwartet, new Namensschutz(kunde, Systeme, Bekannte, new HashSet<string>()).Frage(frage));

    [Theory]
    [InlineData("Hölzli Bau AG", "HolzliFibu.exe")]
    [InlineData("Gebr. Weiß GmbH", "WeissApp.exe")]
    [InlineData("Crédit Hôpital SA", "HopitalApp.exe")]
    [InlineData("ABC AG", "ABCTool.exe")]
    [InlineData("ABC AG", "abcag.exe")]
    [InlineData("Muster AG", "dc1sync.exe")]
    [InlineData("Muster AG", "sqlbackup.exe")]
    [InlineData("Muster AG", "appsrv01.exe")]
    [InlineData("Muster AG", "hzbauagent.exe")]
    public void Kurze_Namen_und_andere_Schreibweisen_sperren_die_Freigabe(string kunde, string programm)
    {
        var s = new Namensschutz(kunde, [new("DC1", false), new("SQL", false), new("APP-SRV-01.intra.firma.test", false)], Bekannte, new HashSet<string> { programm }, domaenen: ["ad.hzbau.net"]);
        Assert.Equal("Programm A", s.Nimm(programm, Namensart.Programm));
        Assert.False(s.Zuordnung.Single().Freigebbar);
    }

    [Theory]
    [InlineData("Domäne hzbau.net, NetBIOS HZBAU", "Domäne [entfernt], NetBIOS [entfernt]")]
    [InlineData("dc=hzbau,dc=net", "dc=[entfernt],dc=net")]
    [InlineData("im AD von irgendwas.swiss oder firma.lokal", "im AD von [entfernt] oder [entfernt]")]
    [InlineData("Stürzt z.B. OUTLOOK.EXE oder ntdll.dll wegen .NET oder ASP.NET ab?", "Stürzt z.B. OUTLOOK.EXE oder ntdll.dll wegen .NET oder ASP.NET ab?")]
    [InlineData("C:/Users/hmeier/Dokumente fehlt", "[entfernt] fehlt")]
    [InlineData("//fs/daten/hmeier fehlt", "[entfernt] fehlt")]
    [InlineData(@"C:\Users\hmeier\Eigene Dateien\Offerte Meier.docx fehlt", "[entfernt] fehlt")]
    [InlineData(@"Unter \\fs\Team Bern\Liste fehlt etwas", "Unter [entfernt] fehlt etwas")]
    [InlineData("MUSTER/hmeier und hmeier@ und 010.001.002.003 und 00-1A-2B-3C-4D-5E", "[entfernt] und [entfernt] und [entfernt] und [entfernt]")]
    [InlineData("Worker und/oder Server am 26.12.2026", "Worker und/oder Server am 26.12.2026")]
    public void Domaenen_Pfade_und_Adressen_verschwinden(string frage, string erwartet) =>
        Assert.Equal(erwartet, new Namensschutz("Muster AG", Systeme, Bekannte, new HashSet<string>(), domaenen: ["ad.hzbau.net"]).Frage(frage));

    [Fact]
    public void Unbekannte_Programme_der_Akte_verschwinden_aus_Fragen()
    {
        var s = new Namensschutz("Muster AG", Systeme, Bekannte, new HashSet<string> { "ScanFix.dll" }, programme: [new("DokuPlus.exe", Namensart.Programm), new("ScanFix.dll", Namensart.Modul), new("OUTLOOK.EXE", Namensart.Programm), new("update.exe", Namensart.Programm)]);
        s.Nimm("ScanFix.dll", Namensart.Addin);
        Assert.Equal("Programm A oder ScanFix.dll in Outlook, nach dem Update mit Programm B?", s.Frage("DokuPlus oder ScanFix.dll in Outlook, nach dem Update mit update.exe?"));
    }

    [Fact]
    public void Freigegebene_Namen_bleiben_beim_Zuruecksetzen_ganz()
    {
        Ersatz[] namen = [new("FibuPlus.exe", "Programm A", Namensart.Programm, true, false), new("A-Trust Signer.exe", "Programm B", Namensart.Programm, true, true), new("SRV-CTX-01", "Worker 1", Namensart.Worker, false, false)];
        Assert.Equal("Programm A-Trust Signer.exe und FibuPlus.exe auf SRV-CTX-01, nicht Worker 1-3",
            Namensschutz.Zurueck("Programm A-Trust Signer.exe und Programm A auf Worker 1, nicht Worker 1-3", namen));
    }

    [Fact]
    public void Die_Liste_ist_vollstaendig_belegt_und_ohne_Doppelte() => Assert.True(Bekannte.Count > 150);

    [Theory]
    [InlineData("Liegt es am Beispiel Viewer?", "Liegt es am Programm A?")]
    [InlineData("Liegt es an Microsoft Edge?", "Liegt es an Microsoft Edge?")]
    public void Installierte_Programme_heissen_in_einer_Frage_kuerzer(string frage, string erwartet) =>
        Assert.Equal(erwartet, new Namensschutz("Muster Treuhand AG", [], new Dictionary<string, string>(), new HashSet<string>(), null, null,
            [new("Beispiel Viewer 7.2 (x64)", Namensart.Programm), new("Microsoft Edge", Namensart.Programm)]).Frage(frage));
}
