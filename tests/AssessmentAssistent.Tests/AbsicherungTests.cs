using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

/// <summary>Regeln ABS-001 bis ABS-013 über denselben Weg wie in der App. Alle Namen und Werte sind erfunden.</summary>
public sealed class AbsicherungTests
{
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
    private const string Gut = """ "InDomaene": true, "SmbServer": { "Smb1": false, "Signatur": true }, "Smb1Teil": false, "SmbClient": { "Signatur": true }, "LmStufe": 5, "Firewall": { "Domain": true, "Private": true, "Public": true } """;

    private static string Daten(string felder, string build) => $$"""{ "absicherung": { {{felder}} }, "version": { "Windows": { "Build": "{{build}}" } } }""";
    private static Einzelergebnis Pruefe(int regel, SystemDaten system) => Assert.Single(Bewerter.Bewerte(Satz, [system], new()).Single(e => e.Regel.Id == $"ABS-{regel:000}").Einzeln);
    private static Einzelergebnis Auf(int regel, string felder, string build = "10.0.20348.1", Bereichsstand? stand = null) =>
        Pruefe(regel, Server("SRV-01", Daten(felder, build), stand is null ? [] : [("absicherung", stand)]));
    private static string Dc(string ldap, string dienst = "Aus", int stufe = 5) => $$"""{{Gut.Replace("\"LmStufe\": 5", $"\"LmStufe\": {stufe}")}}, "Domaenencontroller": true, "Laps": "Nicht eingerichtet", "Ldap": {{ldap}}, "Druckdienst": "{{dienst}}" """;
    private static string Mitglied(string laps) => $$"""{{Gut}}, "Domaenencontroller": false, "Laps": "{{laps}}" """;

    [Fact]
    public void Ein_abgesicherter_Server_und_Domaenencontroller_ergeben_keinen_Befund()
    {
        Assert.All(new[] { 1, 2, 3, 4, 5, 6, 7 }, n => Assert.Equal(Status.Erfuellt, Auf(n, Mitglied("Active Directory")).Status));
        Assert.All(new[] { 10, 11, 12, 13 }, n => Assert.Equal(Status.NichtAnwendbar, Auf(n, Mitglied("Active Directory")).Status));
        var dc = Dc("""{ "Erzwungen": null, "Integritaet": 2, "Kanalbindung": 2 }""");
        Assert.All(new[] { 1, 2, 3, 4, 5, 10, 11, 12, 13 }, n => Assert.Equal(Status.Erfuellt, Auf(n, dc).Status));
        // Ein Domänencontroller hat kein lokales Administratorkonto
        Assert.All(new[] { 6, 7 }, n => Assert.Equal(Status.NichtAnwendbar, Auf(n, dc).Status));
    }

    [Theory]
    [InlineData("true", "true", Status.Abweichend)]
    [InlineData("true", "false", Status.Erfuellt)] // Der Dienst nähme es an, der Teil von Windows fehlt
    [InlineData("false", "true", Status.Erfuellt)]
    [InlineData("null", "false", Status.Erfuellt)]
    [InlineData("true", "null", Status.NichtPruefbar)]
    [InlineData("null", "true", Status.NichtPruefbar)]
    public void Smb1_zaehlt_nur_mit_Dienst_und_Teil(string dienst, string teil, Status erwartet) =>
        Assert.Equal(erwartet, Auf(1, $$""" "SmbServer": { "Smb1": {{dienst}}, "Signatur": true }, "Smb1Teil": {{teil}} """).Status);

    [Fact]
    public void Signatur_gilt_fuer_Worker_und_Server()
    {
        const string ohne = """ "SmbServer": { "Smb1": false, "Signatur": false }, "Smb1Teil": false, "SmbClient": { "Signatur": false } """;
        Assert.All(new[] { 2, 3 }, n => Assert.Equal(Status.Abweichend, Auf(n, ohne).Status));
        Assert.All(new[] { 2, 3 }, n => Assert.Equal(Status.Abweichend, Pruefe(n, Worker("CTX-W001", Daten(ohne, "10.0.20348.1"))).Status));
    }

    [Theory]
    [InlineData(""" "LmStufe": 2 """, Status.Abweichend)]
    [InlineData(""" "LmStufe": 3 """, Status.Erfuellt)]
    [InlineData(""" "LmStufe": null """, Status.Erfuellt)] // Ohne Eintrag gilt Stufe 3
    public void Stufe_der_NTLM_Anmeldung(string felder, Status erwartet) => Assert.Equal(erwartet, Auf(4, felder).Status);

    [Fact]
    public void Ausgeschaltete_Profile_der_Firewall_stehen_beim_Befund()
    {
        var e = Auf(5, """ "Firewall": { "Domain": false, "Private": true, "Public": false } """);
        Assert.Equal((Status.Abweichend, "2"), (e.Status, e.Gelesen));
        Assert.Equal(["Domäne", "Öffentlich"], e.Einzelheiten);
        Assert.Equal(Status.NichtPruefbar, Auf(5, """ "Firewall": null """).Status);
    }

    [Theory]
    [InlineData("Active Directory", Status.Erfuellt, Status.Erfuellt)]
    [InlineData("Entra ID", Status.Erfuellt, Status.Erfuellt)]
    [InlineData("Alte Fassung", Status.Erfuellt, Status.Abweichend)]
    [InlineData("Nicht eingerichtet", Status.Abweichend, Status.Erfuellt)]
    public void Laps_ergibt_hoechstens_einen_Befund(string stand, Status verwaltet, Status fassung)
    {
        Assert.Equal((verwaltet, fassung), (Auf(6, Mitglied(stand)).Status, Auf(7, Mitglied(stand)).Status));
        // Windows Server 2016 kennt Windows LAPS nicht
        Assert.Equal(Status.NichtAnwendbar, Auf(6, Mitglied(stand), "10.0.14393.1").Status);
    }

    [Theory]
    [InlineData("false", Status.NichtPruefbar)]
    [InlineData("true", Status.Erfuellt)]
    [InlineData("null", Status.Erfuellt)] // Mitgliedschaft nicht gelesen: kein Anlass zum Zweifel
    public void Laps_in_Entra_ID_braucht_ein_Geraet_in_Entra_ID(string inEntra, Status erwartet)
    {
        var daten = Daten(Mitglied("Entra ID"), "10.0.20348.1").Replace("\"Windows\":", $"\"Geraet\": {{ \"InEntra\": {inEntra} }}, \"Windows\":");
        var e = Pruefe(6, Server("SRV-01", daten));
        Assert.Equal(erwartet, e.Status);
        if (erwartet == Status.NichtPruefbar) Assert.Equal(Absicherung.NichtInEntra, e.Grund);
    }

    [Fact]
    public void Laps_gilt_nicht_fuer_Worker_und_nicht_ohne_Domaene()
    {
        Assert.All(Bewerter.Bewerte(Satz, [Worker("CTX-W001", Daten(Mitglied("Nicht eingerichtet"), "10.0.20348.1"))], new()).Where(e => e.Regel.Id is "ABS-006" or "ABS-010"), e => Assert.Equal(Status.NichtAnwendbar, e.Status));
        Assert.Equal(Status.NichtAnwendbar, Auf(6, Mitglied("Nicht eingerichtet").Replace("\"InDomaene\": true", "\"InDomaene\": false")).Status);
    }

    [Theory]
    [InlineData("10.0.20348.1", "null", "1", Status.Abweichend)]
    [InlineData("10.0.20348.1", "null", "null", Status.Abweichend)] // Bis Windows Server 2022 ist die Signatur ohne Eintrag freiwillig
    [InlineData("10.0.20348.1", "null", "2", Status.Erfuellt)]
    [InlineData("10.0.20348.1", "1", "1", Status.Abweichend)] // Diese Version kennt «Erzwungen» nicht
    [InlineData("10.0.26100.1", "1", "1", Status.Erfuellt)]
    [InlineData("10.0.26100.1", "0", "1", Status.Abweichend)]
    [InlineData("10.0.26100.1", "0", "2", Status.Erfuellt)]
    [InlineData("10.0.26100.1", "null", "null", Status.NichtPruefbar)] // Neu installiert ja, aktualisiert vielleicht nicht
    public void Ldap_Signatur_je_nach_Windows(string build, string erzwungen, string integritaet, Status erwartet) =>
        Assert.Equal(erwartet, Auf(10, Dc($$"""{ "Erzwungen": {{erzwungen}}, "Integritaet": {{integritaet}}, "Kanalbindung": 2 }"""), build).Status);

    [Theory]
    [InlineData("10.0.20348.1", "0", Status.Abweichend)]
    [InlineData("10.0.20348.1", "1", Status.Erfuellt)]
    [InlineData("10.0.20348.1", "null", Status.Abweichend)]
    [InlineData("10.0.26100.1", "null", Status.NichtPruefbar)]
    public void Kanalbindung(string build, string wert, Status erwartet) => Assert.Equal(erwartet, Auf(11, Dc($$"""{ "Erzwungen": null, "Integritaet": 2, "Kanalbindung": {{wert}} }"""), build).Status);

    [Theory]
    [InlineData("Aus", Status.Erfuellt)]
    [InlineData("Fehlt", Status.Erfuellt)]
    [InlineData("Läuft", Status.Abweichend)]
    [InlineData("Startet bei Bedarf", Status.Abweichend)]
    public void Druckdienst(string stand, Status erwartet) => Assert.Equal(erwartet, Auf(13, Dc("""{ "Integritaet": 2, "Kanalbindung": 2 }""", stand)).Status);

    [Fact]
    public void Domaenencontroller_braucht_Stufe_5()
    {
        var dc = Dc("""{ "Integritaet": 2, "Kanalbindung": 2 }""", stufe: 3);
        Assert.Equal((Status.Erfuellt, Status.Abweichend), (Auf(4, dc).Status, Auf(12, dc).Status));
    }

    [Fact]
    public void Nicht_Gelesenes_ist_nie_in_Ordnung_und_nennt_den_Grund()
    {
        var stand = Teilweise("LDAP: Zugriff verweigert", "Ldap");
        var ohne = Dc("null");
        Assert.All(new[] { 10, 11 }, n => Assert.Equal(Status.NichtPruefbar, Auf(n, ohne, stand: stand).Status));
        Assert.Contains("Zugriff verweigert", Auf(10, ohne, stand: stand).Grund, StringComparison.Ordinal);
        Assert.All(new[] { 1, 2, 3, 5 }, n => Assert.Equal(Status.NichtPruefbar, Auf(n, """ "InDomaene": true """).Status));
    }

    [Fact]
    public void Ein_aelteres_Zip_ist_nicht_pruefbar_und_nennt_den_neuen_Sammler()
    {
        var e = Pruefe(1, Worker("CTX-W001", """{ "version": { "Windows": { "Build": "10.0.20348.1" } } }"""));
        Assert.Equal(Status.NichtPruefbar, e.Status);
    }

    [Fact]
    public void Ohne_Server_sind_Regeln_nur_fuer_Server_nicht_anwendbar() =>
        Assert.All(Bewerter.Bewerte(Satz, [Worker("CTX-W001", Daten(Gut, "10.0.20348.1"))], new()).Where(e => e.Regel.Id is "ABS-006" or "ABS-007" or "ABS-010" or "ABS-011" or "ABS-012" or "ABS-013"),
            e => Assert.Equal((Status.NichtAnwendbar, "Es sind keine gewöhnlichen Server gelesen"), (e.Status, e.Grund)));
}
