using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Prüft, dass die mitgelieferten Regeln zu Defender, FSLogix und Versionen mit den Daten des Sammlers greifen. Ob eine Aussage fachlich stimmt, prüft nur ein Mensch an der Quelle.</summary>
public sealed class EinstellungsregelnTests
{
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
    private static IEnumerable<Regel> Regeln => Satz.Regeln.Where(r => r.Pruefung is not null);

    // Feldnamen und Zahlenwerte wie von Get-MpPreference, Get-MpComputerStatus und aus der Registry
    private static Einzelergebnis Pruefe(string id, string einstellungen = "{}", string profile = "{}", string modus = "Normal", string echtzeit = "true",
        string zustand = "", string odfc = "{}", string version = "{}", string odfcOhneRichtlinie = "{}") =>
        Pruefer.Pruefe(Regeln.Single(r => r.Id == id), Gefahrenstufen.Ergaenze(Schutzregeln.Ergaenze(new("CTX-W001", "Worker",
            new Dictionary<string, Bereichsstand> { ["defender"] = new(Bereichsstand.Gelesen, "", []), ["fslogix"] = new(Bereichsstand.Gelesen, "", []), ["version"] = new(Bereichsstand.Gelesen, "", []) },
            new Dictionary<string, JsonElement>
            {
                ["defender"] = JsonDocument.Parse($$"""{ "Einstellungen": {{einstellungen}}, "Zustand": { "AMRunningMode": "{{modus}}", "RealTimeProtectionEnabled": {{echtzeit}} {{zustand}} } }""").RootElement,
                ["fslogix"] = JsonDocument.Parse($$"""{ "HKLM\\SOFTWARE\\FSLogix\\Profiles": {{profile}}, "HKLM\\SOFTWARE\\Policies\\FSLogix\\ODFC": {{odfc}}, "HKLM\\SOFTWARE\\FSLogix\\ODFC": {{odfcOhneRichtlinie}} }""").RootElement,
                ["version"] = JsonDocument.Parse(version).RootElement,
            }))));

    [Fact]
    public void Alle_Regeln_laden()
    {
        Assert.Empty(Satz.Fehler);
        Assert.Equal(15, Regeln.Count(r => r.Bereich == "ad" && r.GiltFuer is ["verwaltungsserver"]));
        Assert.Equal(22, Regeln.Count(r => r.Bereich == "entra" && r.GiltFuer is ["entra-id"]));
        Assert.Equal((30, 19, 6, 5, 11), (Regeln.Count(r => r.Bereich == "defender"), Regeln.Count(r => r.Bereich == "fslogix"), Regeln.Count(r => r.Bereich == "version"), Regeln.Count(r => r.Bereich == "zustand"), Regeln.Count(r => r.Bereich == "absicherung")));
    }

    [Fact]
    public void Diese_Regeln_gelten_auch_fuer_Server() => Assert.Equal(
        [.. new[] { 1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13 }.Select(n => $"ABS-{n:000}"), .. Enumerable.Range(1, 29).Where(n => n != 6).Select(n => $"DEF-{n:000}"), "SYS-001", "SYS-003", "SYS-004", "SYS-005", "VER-001"], Satz.Regeln.Where(r => r.Ereignis is null && r.GiltFuer.Contains("server")).Select(r => r.Id));

    [Fact]
    public void Texte_fuer_Server_reden_nicht_nur_von_Workern()
    {
        // DEF-017 und DEF-018 meinen dort wirklich nur Worker
        Assert.Equal(["DEF-017", "DEF-018"], Satz.Regeln.Where(r => r.GiltFuer.Contains("server") && $"{r.Titel} {r.Begruendung} {r.Massnahme}".Contains("Worker", StringComparison.Ordinal)).Select(r => r.Id));
    }

    [Fact]
    public void Quellen_sind_Seiten_des_Herstellers() =>
        Assert.All(Regeln, r => Assert.StartsWith(r.Id is "VRB-001" or "VRB-002" or "CTX-001" or "CTX-002" ? "https://docs.citrix.com/en-us/" : "https://learn.microsoft.com/en-us/", r.Quelle));

    [Fact]
    public void Jede_Regel_nennt_den_Aufwand()
    {
        Assert.Equal(116, Regeln.Count());
        Assert.All(Regeln, r => Assert.NotNull(r.Aufwand));
        Assert.All(Satz.Regeln.Where(r => r.Ereignis is not null), r => Assert.Null(r.Aufwand));
    }

    /// <summary>Schritte, Risiko und Prüfbefehl stehen in der Anleitung, sonst sagen zwei Stellen Verschiedenes.</summary>
    [Fact]
    public void Schritte_stehen_nur_in_der_Anleitung() => Assert.Empty(Satz.Regeln.Where(r => r.Schritte is not null || r.Risiko is not null || r.Pruefbefehl is not null).Select(r => r.Id));

    [Fact]
    public void Schweizer_Rechtschreibung() => Assert.All(Regeln, r => Assert.DoesNotContain("ß", $"{r.Titel} {r.Begruendung} {r.Massnahme}"));

    private static Einzelergebnis PruefeAd(string id, string ad) => Pruefer.Pruefe(Regeln.Single(r => r.Id == id), new("MGMT-01", "Verwaltungsserver",
        new Dictionary<string, Bereichsstand> { ["ad"] = new(Bereichsstand.Gelesen, "", []) }, new Dictionary<string, JsonElement> { ["ad"] = JsonDocument.Parse(ad).RootElement }));

    [Theory]
    [InlineData("AD-001", "KrbtgtTage", "181", "180")]
    [InlineData("AD-002", "Computerkontingent", "1", "0")]
    [InlineData("AD-013", "GastAktiv", "true", "false")]
    [InlineData("AD-015", "Mindestlaenge", "7", "8")]
    public void Active_Directory_Werte(string id, string feld, string abweichend, string erfuellt)
    {
        Assert.Equal(Status.Abweichend, PruefeAd(id, $$"""{ "{{feld}}": {{abweichend}} }""").Status);
        Assert.Equal(Status.Erfuellt, PruefeAd(id, $$"""{ "{{feld}}": {{erfuellt}} }""").Status);
        Assert.Equal(Status.NichtPruefbar, PruefeAd(id, "{}").Status); // Nicht gelesen ist nie «in Ordnung»
    }

    [Theory]
    [InlineData("AD-003", "Gruppen", "OrganisationsAdmins")]
    [InlineData("AD-004", "Gruppen", "SchemaAdmins")]
    [InlineData("AD-005", "Gruppen", "DomaenenAdmins")]
    [InlineData("AD-006", "Gruppen", "Operatoren")]
    [InlineData("AD-007", "Konten", "Delegierung")]
    [InlineData("AD-008", "Konten", "OhneVorauthentifizierung")]
    [InlineData("AD-009", "Konten", "OhneSicheresKennwort")]
    [InlineData("AD-010", "Konten", "Spn")]
    [InlineData("AD-011", "Konten", "Delegierbar")]
    [InlineData("AD-012", "Konten", "Unbenutzt")]
    [InlineData("AD-014", "Richtlinien", "Kennwort")]
    public void Active_Directory_Listen(string id, string gruppe, string feld)
    {
        var befund = PruefeAd(id, $$"""{ "{{gruppe}}": { "{{feld}}": { "Anzahl": 1, "Namen": ["a.beispiel"] } } }""");
        Assert.Equal(Status.Abweichend, befund.Status);
        Assert.Equal(["a.beispiel"], befund.Einzelheiten);
        Assert.Equal(Status.Erfuellt, PruefeAd(id, $$"""{ "{{gruppe}}": { "{{feld}}": { "Anzahl": 0, "Namen": [] } } }""").Status);
        Assert.Equal(Status.NichtPruefbar, PruefeAd(id, $$"""{ "{{gruppe}}": {} }""").Status);
    }

    /// <summary>Der Weg über «Mandant» gehört dazu: Die Regeln prüfen, was die App aus den Daten des Sammlers ableitet.</summary>
    private static Einzelergebnis PruefeEntra(string id, string entra, string rollen = """{ "AbrufbareGelesen": true, "Zuweisungen": [] }""") => Pruefer.Pruefe(Regeln.Single(r => r.Id == id),
        Mandant.Ergaenze(new("Mandant", "EntraId", new Dictionary<string, Bereichsstand> { ["entra"] = new(Bereichsstand.Gelesen, "", []), ["entra-rollen"] = new(Bereichsstand.Gelesen, "", []) },
            new Dictionary<string, JsonElement> { ["entra"] = JsonDocument.Parse(entra).RootElement, ["entra-rollen"] = JsonDocument.Parse(rollen).RootElement }),
            AssessmentAssistent.Auswertungen.Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen")).Rollennamen));

    [Theory]
    [InlineData("ENT-001")]
    [InlineData("ENT-002")]
    [InlineData("ENT-003")]
    [InlineData("ENT-004")]
    [InlineData("ENT-005")]
    public void Entra_Schutz_der_Anmeldung(string id)
    {
        Assert.Equal(id == "ENT-005" ? Status.NichtPruefbar : Status.Erfuellt, PruefeEntra(id, """{ "Sicherheitsstandards": true, "Richtlinien": [] }""").Status);
        Assert.Equal(Status.Abweichend, PruefeEntra(id, """{ "Sicherheitsstandards": false, "Richtlinien": [] }""").Status);
        Assert.Equal(Status.NichtPruefbar, PruefeEntra(id, """{ "Sicherheitsstandards": false }""").Status);
    }

    [Theory]
    [InlineData("ENT-010", "AppsRegistrieren", "true", "false", "Ja")]
    [InlineData("ENT-011", "MandantenErstellen", "true", "false", "Ja")]
    [InlineData("ENT-012", "Zustimmung", """["ManagePermissionGrantsForSelf.microsoft-user-default-legacy"]""", """["ManagePermissionGrantsForSelf.microsoft-user-default-low"]""", "Jede Anwendung")]
    [InlineData("ENT-013", "Einladen", "\"everyone\"", "\"adminsGuestInvitersAndAllMembers\"", "Alle, auch Gäste")]
    [InlineData("ENT-014", "Gastrolle", "\"10dae51f-b6af-4016-8d66-8c2a99b929b3\"", "\"2af84b1e-32c8-42b7-82bc-daa82404023b\"", "Eingeschränkt")]
    [InlineData("ENT-014", "Gastrolle", "\"a0b1b346-4d3e-4e8b-98f8-753987be4970\"", "\"2AF84B1E-32c8-42b7-82bc-daa82404023b\"", "Gleich wie Mitglieder")]
    public void Entra_Rechte_von_Benutzern_und_Gaesten(string id, string feld, string abweichend, string erfuellt, string gelesen)
    {
        var befund = PruefeEntra(id, $$"""{ "{{feld}}": {{abweichend}} }""");
        Assert.Equal((Status.Abweichend, gelesen), (befund.Status, befund.Gelesen));
        Assert.Equal(Status.Erfuellt, PruefeEntra(id, $$"""{ "{{feld}}": {{erfuellt}} }""").Status);
        Assert.Equal(Status.NichtPruefbar, PruefeEntra(id, "{}").Status);
        Assert.Equal(Status.NichtPruefbar, PruefeEntra(id, $$"""{ "{{feld}}": null }""").Status);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("adminsAndGuestInviters")]
    public void Einladen_nur_durch_Berechtigte_ist_erfuellt(string wert) => Assert.Equal(Status.Erfuellt, PruefeEntra("ENT-013", $$"""{ "Einladen": "{{wert}}" }""").Status);

    [Fact]
    public void Unbekannte_Werte_sind_nicht_pruefbar()
    {
        Assert.Equal(Status.NichtPruefbar, PruefeEntra("ENT-013", """{ "Einladen": "neu" }""").Status);
        Assert.Equal(Status.NichtPruefbar, PruefeEntra("ENT-014", """{ "Gastrolle": "neu" }""").Status);
    }

    [Fact]
    public void Von_Microsoft_verwaltete_Zustimmung_ist_erfuellt() =>
        Assert.Equal(Status.Erfuellt, PruefeEntra("ENT-012", """{ "Zustimmung": "ManagePermissionGrantsForSelf.microsoft-user-default-recommended" }""").Status);

    [Fact]
    public void Ohne_Zustimmung_durch_Benutzer_ist_erfuellt()
    {
        Assert.Equal((Status.Erfuellt, "Nicht erlaubt"), PruefeEntra("ENT-012", """{ "Zustimmung": [] }""") is var e ? (e.Status, e.Gelesen) : default);
        Assert.Equal(Status.Erfuellt, PruefeEntra("ENT-012", """{ "Zustimmung": ["ManagePermissionGrantsForOwnedResource.microsoft-dynamically-managed-permissions-for-team"] }""").Status);
    }

    [Fact]
    public void Sms_und_Anruf()
    {
        Assert.Equal(Status.Abweichend, PruefeEntra("ENT-015", """{ "Sms": true, "Anruf": false }""").Status);
        Assert.Equal(Status.Erfuellt, PruefeEntra("ENT-015", """{ "Sms": false, "Anruf": false, "Umstellung": "migrationComplete" }""").Status);
        Assert.Equal(Status.NichtPruefbar, PruefeEntra("ENT-015", "{}").Status);
    }

    // Das letzte gleichnamige Feld zählt
    private static string Inhaber(params string[] felder) => $$"""{ "AbrufbareGelesen": true, "Zuweisungen": [{{string.Join(", ", felder.Select((f, i) =>
        $$"""{ "Rolle": "62e90394-69f5-4237-9190-012177145e10", "Art": "Benutzer", "Name": "a{{i}}@muster.example", "Aktiv": true, "Gast": false, "Synchronisiert": false, "Abrufbar": false, "Mandantweit": true {{f}} }"""))}}] }""";

    [Theory]
    [InlineData("ENT-006", 5, "", 4, "")]
    [InlineData("ENT-007", 1, "", 2, "")]
    [InlineData("ENT-008", 1, ", \"Synchronisiert\": true", 1, "")]
    [InlineData("ENT-009", 1, ", \"Gast\": true", 1, "")]
    public void Entra_Rollen(string id, int abweichend, string feldAbweichend, int erfuellt, string feldErfuellt)
    {
        var befund = PruefeEntra(id, "{}", Inhaber([.. Enumerable.Repeat(feldAbweichend, abweichend)]));
        Assert.Equal((Status.Abweichend, abweichend), (befund.Status, befund.Einzelheiten?.Count));
        Assert.Equal(Status.Erfuellt, PruefeEntra(id, "{}", Inhaber([.. Enumerable.Repeat(feldErfuellt, erfuellt)])).Status);
        Assert.Equal(Status.NichtPruefbar, PruefeEntra(id, "{}", """{ "AbrufbareGelesen": false, "Zuweisungen": [] }""").Status);
    }

    [Fact]
    public void Anwendung_mit_hohen_Rechten()
    {
        var befund = PruefeEntra("ENT-016", "{}", Inhaber("", ", \"Art\": \"Anwendung\", \"Name\": \"Beispiel-Sicherung\""));
        Assert.Equal((Status.Abweichend, "1"), (befund.Status, befund.Gelesen));
        Assert.Equal(["Beispiel-Sicherung"], befund.Einzelheiten);
        Assert.Equal(Status.Erfuellt, PruefeEntra("ENT-016", "{}", Inhaber("")).Status);
        Assert.Equal(Status.NichtPruefbar, PruefeEntra("ENT-016", "{}", Inhaber("", ", \"Art\": \"Gruppe\"")).Status);
    }

    private const string MitFslogix = """{ "Enabled": 1 }""";

    [Theory]
    [InlineData("DEF-027", "9e6c4e1f-7d60-472f-ba1a-a39ef669e4b2", "10.0.14393.7000", Status.Abweichend)] // Windows Server 2016
    [InlineData("DEF-027", "9e6c4e1f-7d60-472f-ba1a-a39ef669e4b2", "10.0.16299.10", Status.NichtAnwendbar)]
    [InlineData("DEF-028", "e6db77e5-3df2-4cf1-b95a-636979351e5b", "10.0.20348.2849", Status.Abweichend)]
    [InlineData("DEF-028", "e6db77e5-3df2-4cf1-b95a-636979351e5b", "10.0.17763.10", Status.NichtAnwendbar)] // Windows Server 2019
    public void Weitere_Standardregeln(string id, string kennung, string build, Status ohne)
    {
        var version = $$"""{ "Windows": { "Build": "{{build}}" } }""";
        Assert.Equal(ohne, Pruefe(id, version: version).Status);
        Einzelergebnis Stufe(int stufe) => Pruefe(id, $$"""{ "AttackSurfaceReductionRules_Ids": ["{{kennung.ToUpperInvariant()}}"], "AttackSurfaceReductionRules_Actions": [{{stufe}}] }""", version: version);
        if (ohne == Status.NichtAnwendbar) return;
        Assert.Equal((Status.Erfuellt, Status.Abweichend), (Stufe(1).Status, Stufe(2).Status));
    }

    [Theory]
    [InlineData("""{ "LowThreatDefaultAction": 0, "ModerateThreatDefaultAction": 2, "HighThreatDefaultAction": 3, "SevereThreatDefaultAction": 10 }""", Status.Erfuellt, "nicht gesetzt")]
    [InlineData("""{ "LowThreatDefaultAction": 6, "ModerateThreatDefaultAction": 0, "HighThreatDefaultAction": 9, "SevereThreatDefaultAction": 11 }""", Status.Abweichend, "Niedrig: zulassen, Hoch: keine Aktion, Schwerwiegend: nur melden")]
    [InlineData("{}", Status.NichtPruefbar, "")]
    public void Reaktion_auf_Funde(string einstellungen, Status erwartet, string gelesen)
    {
        var e = Pruefe("DEF-029", einstellungen);
        Assert.Equal((erwartet, gelesen), (e.Status, e.Gelesen));
        Assert.Equal(Status.NichtAnwendbar, Pruefe("DEF-029", einstellungen, modus: "Passive Mode").Status);
    }

    [Theory]
    [InlineData("null", Status.Abweichend)]
    [InlineData("""["C:\\Temp"]""", Status.Abweichend)]
    [InlineData("""["%TEMP%\\*\\*.VHDX"]""", Status.Abweichend)]
    [InlineData("""["\\\\dateiserver\\profile\\*\\*.VHDX"]""", Status.Erfuellt)]
    [InlineData("""["\\\\dateiserver.beispiel.ch\\profile"]""", Status.NichtAnwendbar)] // ganzer Ordner, ob er passt, ist nicht sicher
    public void Container_vom_Virenschutz_ausgenommen(string pfade, Status erwartet)
    {
        const string AufFreigabe = """{ "Enabled": 1, "VHDLocations": ["\\\\dateiserver.beispiel.ch\\profile"] }""";
        Assert.Equal(erwartet, Pruefe("DEF-030", $$"""{ "ExclusionPath": {{pfade}} }""", AufFreigabe).Status);
        Assert.Equal(Status.NichtAnwendbar, Pruefe("DEF-030", $$"""{ "ExclusionPath": {{pfade}}, "ExclusionExtension": [".vhdx"] }""", AufFreigabe).Status);
        Assert.Equal(Status.NichtAnwendbar, Pruefe("DEF-030", $$"""{ "ExclusionPath": {{pfade}} }""").Status);
    }

    [Theory]
    [InlineData(""" "VHDLocations": "\\\\files01\\profile" """, Status.Abweichend)]
    [InlineData(""" "CCDLocations": "type=smb,connectionString=\\\\files01\\profile;type=azure,connectionString=[entfernt]" """, Status.Abweichend)]
    [InlineData(""" "CCDLocations": "type=azure,connectionString=[entfernt]", "VHDLocations": "\\\\alt\\profile" """, Status.NichtAnwendbar)] // FSLogix nimmt dann nur Cloud Cache
    [InlineData(""" "VHDLocations": "D:\\Profile" """, Status.NichtAnwendbar)]
    public void Ausnahme_fuer_Container_nur_auf_einer_Freigabe(string ort, Status erwartet) =>
        Assert.Equal(erwartet, Pruefe("DEF-030", """{ "ExclusionPath": [] }""", $$"""{ "Enabled": 1, {{ort}} }""").Status);

    [Theory]
    [InlineData(false, Status.NichtAnwendbar)]
    [InlineData(true, Status.NichtPruefbar)]
    public void Container_ohne_FSLogix_oder_mit_verborgenen_Ausschluessen(bool installiert, Status erwartet)
    {
        SystemDaten s = new("CTX-W001", "Worker", new Dictionary<string, Bereichsstand>
            {
                ["defender"] = new(Bereichsstand.Teilweise, "Ausschlüsse fehlen", ["Einstellungen/ExclusionPath", "Einstellungen/ExclusionExtension"]),
                ["fslogix"] = installiert ? new(Bereichsstand.Gelesen, "", []) : new(Bereichsstand.NichtGelesen, "FSLogix nicht installiert", []),
            },
            new Dictionary<string, JsonElement>
            {
                ["defender"] = JsonDocument.Parse("""{ "Einstellungen": {}, "Zustand": { "AMRunningMode": "Normal" } }""").RootElement,
                ["fslogix"] = JsonDocument.Parse("""{ "HKLM\\SOFTWARE\\FSLogix\\Profiles": { "Enabled": 1, "VHDLocations": "\\\\files01\\profile" } }""").RootElement,
            });
        Assert.Equal(erwartet, Pruefer.Pruefe(Regeln.Single(r => r.Id == "DEF-030"), s).Status);
    }

    [Theory]
    [InlineData("FSL-016", "ClearCacheOnLogoff", true)]
    [InlineData("FSL-017", "HealthyProvidersRequiredForRegister", true)]
    [InlineData("FSL-018", "PreventLoginWithFailure", false)]
    [InlineData("FSL-019", "PreventLoginWithTempProfile", false)]
    public void Anmeldung_mit_Container(string id, string wert, bool nurCloudCache)
    {
        string Profile(string ccd, string zusatz = "") => $$"""{ "Enabled": 1{{ccd}}{{zusatz}} }""";
        const string ccd = """, "CCDLocations": "type=azure,connectionString=\"[entfernt]\"" """;
        Assert.Equal(nurCloudCache ? Status.NichtAnwendbar : Status.Abweichend, Pruefe(id, profile: Profile("")).Status);
        Assert.Equal(Status.Abweichend, Pruefe(id, profile: Profile(ccd)).Status);
        Assert.Equal(Status.Erfuellt, Pruefe(id, profile: Profile(ccd, $", \"{wert}\": 1")).Status);
        Assert.Equal(Status.NichtAnwendbar, Pruefe(id).Status);
        Assert.Equal(!nurCloudCache, Regeln.Single(r => r.Id == id).Erfahrungswert);
    }

    [Theory]
    [InlineData("true", Status.Erfuellt)]
    [InlineData("false", Status.Abweichend)]
    public void Echtzeitschutz(string wert, Status erwartet) => Assert.Equal(erwartet, Pruefe("DEF-001", echtzeit: wert).Status);

    [Theory]
    [InlineData("DEF-002", """{ "MAPSReporting": 0 }""", Status.Abweichend)]
    [InlineData("DEF-002", """{ "MAPSReporting": 1 }""", Status.Erfuellt)]
    [InlineData("DEF-002", """{ "MAPSReporting": 2 }""", Status.Erfuellt)]
    [InlineData("DEF-003", """{ "ExclusionPath": null }""", Status.Erfuellt)]
    [InlineData("DEF-003", """{ "ExclusionPath": ["C:\\Program Files\\FSLogix\\Apps\\", "%WINDIR%\\TEMP\\*\\*.VHDX"] }""", Status.Erfuellt)]
    [InlineData("DEF-003", """{ "ExclusionPath": ["D:\\Daten", "c:\\"] }""", Status.Abweichend)]
    [InlineData("DEF-003", """{ "ExclusionPath": "C:\\Users\\*" }""", Status.Abweichend)]
    [InlineData("DEF-003", """{ "ExclusionPath": ["C:\\Windows\\Temp"] }""", Status.Abweichend)]
    [InlineData("DEF-004", """{ "ExclusionExtension": ["vhd", ".vhdx"] }""", Status.Erfuellt)]
    [InlineData("DEF-004", """{ "ExclusionExtension": ["vhd", "exe"] }""", Status.Abweichend)]
    [InlineData("DEF-004", """{ "ExclusionExtension": [".PS1"] }""", Status.Abweichend)]
    [InlineData("DEF-005", """{ "ExclusionProcess": ["frxsvc.exe", "frxccds.exe"] }""", Status.Erfuellt)]
    [InlineData("DEF-005", """{ "ExclusionProcess": ["PowerShell.exe"] }""", Status.Abweichend)]
    [InlineData("DEF-005", """{ "ExclusionProcess": ["C:\\Windows\\System32\\cmd.exe"] }""", Status.Abweichend)]
    [InlineData("DEF-003", """{ "ExclusionPath": ["%windir%\\temp\\"] }""", Status.Abweichend)]
    [InlineData("DEF-021", """{ "ExclusionPath": ["%LocalAppData%\\Beispiel"] }""", Status.Abweichend)]
    [InlineData("DEF-021", """{ "ExclusionPath": "%TEMP%" }""", Status.Abweichend)]
    [InlineData("DEF-021", """{ "ExclusionPath": ["%temp%\\*\\*.vhdx", "%TEMP%\\*\\*.VHD", "%ProgramData%\\FSLogix\\Cache\\*"] }""", Status.Erfuellt)] // Empfehlung für FSLogix
    [InlineData("DEF-021", """{ "ExclusionPath": null }""", Status.Erfuellt)]
    [InlineData("DEF-022", """{ "ExclusionPath": ["C:\\Temp\\Beispiel"] }""", Status.Abweichend)]
    [InlineData("DEF-022", """{ "ExclusionPath": ["C:\\Users\\*\\AppData\\Local\\Temp"] }""", Status.Abweichend)]
    [InlineData("DEF-022", """{ "ExclusionPath": ["C:\\Windows\\Temp\\*.exe"] }""", Status.Abweichend)]
    [InlineData("DEF-022", """{ "ExclusionPath": ["C:\\Temp\\*", "C:\\Windows\\Temp"] }""", Status.Erfuellt)] // meldet DEF-003
    [InlineData("DEF-022", """{ "ExclusionPath": ["%WINDIR%\\TEMP\\*\\*.VHDX", "C:\\Programme\\Template", "C:\\Users\\*\\AppData\\Local\\Temp\\*\\*.VHD"] }""", Status.Erfuellt)]
    [InlineData("DEF-023", """{ "ExclusionProcess": ["beispiel.exe"] }""", Status.Abweichend)]
    [InlineData("DEF-023", """{ "ExclusionProcess": ["C:\\Program Files\\Beispiel\\beispiel.exe", "frxsvc.exe", "PowerShell.exe"] }""", Status.Erfuellt)]
    [InlineData("DEF-023", """{ "ExclusionProcess": [] }""", Status.Erfuellt)]
    [InlineData("DEF-024", """{ "ExclusionProcess": ["%LOCALAPPDATA%\\Beispiel\\beispiel.exe"] }""", Status.Abweichend)]
    [InlineData("DEF-024", """{ "ExclusionProcess": ["%ProgramFiles%\\Beispiel\\beispiel.exe"] }""", Status.Erfuellt)]
    [InlineData("DEF-006", """{ "RandomizeScheduleTaskTimes": true }""", Status.Erfuellt)]
    [InlineData("DEF-006", """{ "RandomizeScheduleTaskTimes": false }""", Status.Abweichend)]
    [InlineData("DEF-008", """{ "DisableBehaviorMonitoring": false }""", Status.Erfuellt)]
    [InlineData("DEF-008", """{ "DisableBehaviorMonitoring": true }""", Status.Abweichend)]
    [InlineData("DEF-009", """{ "DisableIOAVProtection": false }""", Status.Erfuellt)]
    [InlineData("DEF-009", """{ "DisableIOAVProtection": true }""", Status.Abweichend)]
    [InlineData("DEF-010", """{ "DisableScriptScanning": false }""", Status.Erfuellt)]
    [InlineData("DEF-010", """{ "DisableScriptScanning": true }""", Status.Abweichend)]
    [InlineData("DEF-011", """{ "PUAProtection": 1 }""", Status.Erfuellt)]
    [InlineData("DEF-011", """{ "PUAProtection": 0 }""", Status.Abweichend)]
    [InlineData("DEF-011", """{ "PUAProtection": 2 }""", Status.Abweichend)]
    [InlineData("DEF-012", """{ "EnableNetworkProtection": 0 }""", Status.Abweichend)]
    [InlineData("DEF-012", """{ "EnableNetworkProtection": 1 }""", Status.Erfuellt)]
    [InlineData("DEF-012", """{ "EnableNetworkProtection": 2 }""", Status.Erfuellt)]
    [InlineData("DEF-013", """{ "CloudBlockLevel": 0 }""", Status.Abweichend)]
    [InlineData("DEF-013", """{ "CloudBlockLevel": 2 }""", Status.Erfuellt)]
    [InlineData("DEF-013", """{ "CloudBlockLevel": 4 }""", Status.Erfuellt)]
    [InlineData("DEF-014", """{ "SubmitSamplesConsent": 0 }""", Status.Abweichend)]
    [InlineData("DEF-014", """{ "SubmitSamplesConsent": 1 }""", Status.Erfuellt)]
    [InlineData("DEF-014", """{ "SubmitSamplesConsent": 2 }""", Status.Abweichend)]
    [InlineData("DEF-014", """{ "SubmitSamplesConsent": 3 }""", Status.Erfuellt)]
    [InlineData("DEF-015", """{ "DisableBlockAtFirstSeen": false }""", Status.Erfuellt)]
    [InlineData("DEF-015", """{ "DisableBlockAtFirstSeen": true }""", Status.Abweichend)]
    [InlineData("DEF-016", """{ "CheckForSignaturesBeforeRunningScan": true }""", Status.Erfuellt)]
    [InlineData("DEF-016", """{ "CheckForSignaturesBeforeRunningScan": false }""", Status.Abweichend)]
    [InlineData("DEF-017", """{ "ScanAvgCPULoadFactor": 50 }""", Status.Erfuellt)]
    [InlineData("DEF-017", """{ "ScanAvgCPULoadFactor": 20 }""", Status.Erfuellt)]
    [InlineData("DEF-017", """{ "ScanAvgCPULoadFactor": 80 }""", Status.Abweichend)]
    [InlineData("DEF-017", """{ "ScanAvgCPULoadFactor": 51 }""", Status.Abweichend)]
    [InlineData("DEF-017", """{ "ScanAvgCPULoadFactor": 73 }""", Status.Abweichend)]
    [InlineData("DEF-017", """{ "ScanAvgCPULoadFactor": 99 }""", Status.Abweichend)]
    [InlineData("DEF-017", """{ "ScanAvgCPULoadFactor": 0 }""", Status.Abweichend)] // 0 schaltet die Begrenzung aus
    [InlineData("DEF-019", """{ "DisableArchiveScanning": false }""", Status.Erfuellt)]
    [InlineData("DEF-019", """{ "DisableArchiveScanning": true }""", Status.Abweichend)]
    public void Defender(string id, string einstellungen, Status erwartet) => Assert.Equal(erwartet, Pruefe(id, einstellungen).Status);

    private const string Treiberregel = "56A863A9-875E-4185-98A7-B882C64B5CE5", AndereRegel = "e6db77e5-3df2-4cf1-b95a-636979351e5b";
    private const string Server2019 = """{ "Windows": { "Build": "10.0.17763.1" } }""";

    [Theory]
    [InlineData("DEF-025", "10.0.17763.1", "Server", """ "EnableNetworkProtection": 1, "AllowNetworkProtectionOnWinServer": false """, Status.Abweichend)]
    [InlineData("DEF-025", "10.0.17763.1", "Server Core", """ "EnableNetworkProtection": 2, "AllowNetworkProtectionOnWinServer": true """, Status.Erfuellt)]
    [InlineData("DEF-025", "10.0.17763.1", "Server", """ "EnableNetworkProtection": 0, "AllowNetworkProtectionOnWinServer": false """, Status.NichtAnwendbar)] // meldet DEF-012
    [InlineData("DEF-025", "10.0.26100.1", "Client", """ "EnableNetworkProtection": 1, "AllowNetworkProtectionOnWinServer": false """, Status.NichtAnwendbar)]
    [InlineData("DEF-025", "10.0.17763.1", "Server", """ "EnableNetworkProtection": 1 """, Status.NichtPruefbar)]
    [InlineData("DEF-026", "10.0.14393.9060", "Server", """ "EnableNetworkProtection": 1, "AllowNetworkProtectionDownLevel": false """, Status.Abweichend)]
    [InlineData("DEF-026", "10.0.9600.1", "Server", """ "EnableNetworkProtection": 1, "AllowNetworkProtectionDownLevel": true """, Status.Erfuellt)]
    [InlineData("DEF-026", "10.0.17763.1", "Server", """ "EnableNetworkProtection": 1, "AllowNetworkProtectionDownLevel": false """, Status.NichtAnwendbar)]
    public void Netzwerkschutz_auf_Servern(string id, string build, string art, string werte, Status erwartet) =>
        Assert.Equal(erwartet, Pruefe(id, $"{{{werte}}}", version: $$"""{ "Windows": { "Build": "{{build}}", "InstallationType": "{{art}}" } }""").Status);

    [Fact]
    public void Programme_ohne_Pfad_meldet_nur_eine_Regel()
    {
        var namen = Regeln.Single(r => r.Id == "DEF-005").Pruefung!.Sollwerte.Where(s => !s.Contains('\\'));
        Assert.Empty(namen.Except(Regeln.Single(r => r.Id == "DEF-023").Pruefung!.Ausser!));
    }

    [Theory]
    [InlineData("1", Status.Erfuellt, "Blockiert")]
    [InlineData("0", Status.Abweichend, "Aus")]
    [InlineData("2", Status.Abweichend, "Protokolliert")]
    [InlineData("5", Status.Abweichend, "Nicht eingerichtet")]
    [InlineData("6", Status.Abweichend, "Warnt")]
    [InlineData("\"1\"", Status.Erfuellt, "Blockiert")]
    [InlineData("9", Status.NichtPruefbar, "")]
    public void Schutzregel_zaehlt_nur_wenn_sie_blockiert(string stufe, Status erwartet, string gelesen)
    {
        var e = Pruefe("DEF-020", $$"""{ "AttackSurfaceReductionRules_Ids": ["{{AndereRegel}}", "{{Treiberregel}}"], "AttackSurfaceReductionRules_Actions": [1, {{stufe}}] }""", version: Server2019);
        Assert.Equal((erwartet, gelesen), (e.Status, e.Gelesen));
    }

    [Theory]
    [InlineData("{}", Status.Abweichend)]
    [InlineData("""{ "AttackSurfaceReductionRules_Ids": null, "AttackSurfaceReductionRules_Actions": null }""", Status.Abweichend)]
    [InlineData($$"""{ "AttackSurfaceReductionRules_Ids": ["{{AndereRegel}}"], "AttackSurfaceReductionRules_Actions": [1] }""", Status.Abweichend)]
    [InlineData($$"""{ "AttackSurfaceReductionRules_Ids": "{{Treiberregel}}", "AttackSurfaceReductionRules_Actions": 1 }""", Status.Erfuellt)] // Einzelwert statt Liste, PowerShell 5.1
    [InlineData($$"""{ "AttackSurfaceReductionRules_Ids": ["{{AndereRegel}}", "{{Treiberregel}}"], "AttackSurfaceReductionRules_Actions": [1] }""", Status.NichtPruefbar)]
    [InlineData($$"""{ "AttackSurfaceReductionRules_Ids": ["{{Treiberregel}}"] }""", Status.NichtPruefbar)]
    [InlineData($$"""{ "AttackSurfaceReductionRules_Actions": [1] }""", Status.NichtPruefbar)]
    [InlineData($$"""{ "AttackSurfaceReductionRules_Ids": ["{{Treiberregel}}", "{{Treiberregel}}"], "AttackSurfaceReductionRules_Actions": [1, 2] }""", Status.NichtPruefbar)]
    public void Schutzregeln_und_Stufen_gehoeren_zusammen(string einstellungen, Status erwartet) =>
        Assert.Equal(erwartet, Pruefe("DEF-020", einstellungen, version: Server2019).Status);

    [Theory]
    [InlineData("10.0.14393.1", Status.NichtAnwendbar)] // Windows Server 2016 kennt die Regel nicht
    [InlineData("10.0.9600.1", Status.Abweichend)] // Windows Server 2012 R2 kennt sie laut Microsoft
    [InlineData("10.0.9200.1", Status.NichtAnwendbar)]
    [InlineData("10.0.15063.1", Status.NichtAnwendbar)]
    [InlineData("10.0.16299.1", Status.Abweichend)]
    [InlineData("10.0.17763.1", Status.Abweichend)]
    [InlineData("10.0.26100.1", Status.Abweichend)]
    public void Schutzregel_nur_auf_Windows_das_sie_kennt(string build, Status erwartet) =>
        Assert.Equal(erwartet, Pruefe("DEF-020", version: $$"""{ "Windows": { "Build": "{{build}}" } }""").Status);

    [Fact]
    public void Schutzregeln_uebernehmen_die_Luecken_von_Defender()
    {
        var regel = Regeln.Single(r => r.Id == "DEF-020");
        Einzelergebnis Mit(Bereichsstand? stand, string? daten)
        {
            var (bereiche, inhalte) = (new Dictionary<string, Bereichsstand> { ["version"] = new(Bereichsstand.Gelesen, "", []) }, new Dictionary<string, JsonElement> { ["version"] = JsonDocument.Parse(Server2019).RootElement });
            if (stand is not null) bereiche["defender"] = stand;
            if (daten is not null) inhalte["defender"] = JsonDocument.Parse(daten).RootElement;
            return Pruefer.Pruefe(regel, Schutzregeln.Ergaenze(new("CTX-W001", "Worker", bereiche, inhalte)));
        }
        const string zustand = """{ "Zustand": { "AMRunningMode": "Normal" }, "Einstellungen": {} }""";
        Assert.Equal((Status.NichtPruefbar, "Kein Zugriff"), Mit(new(Bereichsstand.NichtGelesen, "Kein Zugriff", []), null) is var a ? (a.Status, a.Grund) : default);
        Assert.Equal((Status.NichtPruefbar, "Bereich defender wurde nicht gelesen"), Mit(null, null) is var b ? (b.Status, b.Grund) : default);
        Assert.Equal((Status.NichtPruefbar, "Get-MpPreference fehlt"), Mit(new(Bereichsstand.Teilweise, "Get-MpPreference fehlt", []), zustand) is var c ? (c.Status, c.Grund) : default);
        Assert.Equal(Status.NichtPruefbar, Mit(new(Bereichsstand.Gelesen, "", ["Einstellungen/AttackSurfaceReductionRules_Ids"]), zustand).Status);
        Assert.Equal(Status.Abweichend, Mit(new(Bereichsstand.Gelesen, "", []), zustand).Status);
        // So steht es in ZIP-Dateien bis Sammler 1.6: Der Satz stimmt nicht, verborgen war nur ein anderes Feld.
        const string leer = """{ "Zustand": { "AMRunningMode": "Normal" }, "Einstellungen": { "AttackSurfaceReductionRules_Ids": null } }""", satz = "Ausschlüsse fehlen: Administratorrechte nötig oder per Richtlinie verborgen";
        Assert.Equal((Status.Abweichend, "nicht gesetzt, Standard Aus"), Mit(new(Bereichsstand.Teilweise, satz, ["Einstellungen/ControlledFolderAccessDefaultProtectedFolders"]), leer) is var d ? (d.Status, d.Gelesen) : default);
        Assert.Equal(Status.Abweichend, Mit(new(Bereichsstand.Teilweise, satz, ["Einstellungen/ExclusionPath"]), leer).Status);
        Assert.Equal(Status.NichtPruefbar, Mit(new(Bereichsstand.Teilweise, satz, ["Einstellungen/AttackSurfaceReductionRules_Actions"]), leer).Status);
    }

    /// <summary>Den Standardwert nennt eine andere Seite von Microsoft als die Empfehlung.</summary>
    [Fact]
    public void Standardwert_hat_eine_eigene_Quelle()
    {
        Assert.Equal(["ABS-012", "FSL-004", "FSL-005", "FSL-013", "FSL-014", "FSL-015"], Regeln.Where(r => r.QuelleStandard is not null).Select(r => r.Id));
        Assert.All(Regeln.Where(r => r.QuelleStandard is not null), r => Assert.True(Herstellerseite.Ist(r.QuelleStandard!)));
    }

    /// <summary>Die Regel muss auch nach dem Termin noch stimmen.</summary>
    [Fact]
    public void Support_von_Server_2016_steht_mit_Datum() =>
        Assert.StartsWith("Der erweiterte Support für Windows Server 2016 endet am 12. Januar 2027.", Regeln.Single(r => r.Id == "VER-001").Begruendung);

    [Theory]
    [InlineData("DEF-007", """, "IsTamperProtected": true""", Status.Erfuellt)]
    [InlineData("DEF-007", """, "IsTamperProtected": false""", Status.Abweichend)]
    [InlineData("DEF-018", """, "AntivirusSignatureAge": 0""", Status.Erfuellt)]
    [InlineData("DEF-018", """, "AntivirusSignatureAge": 3""", Status.Erfuellt)]
    [InlineData("DEF-018", """, "AntivirusSignatureAge": 4""", Status.Abweichend)]
    [InlineData("DEF-018", """, "AntivirusSignatureAge": 65535""", Status.Abweichend)] // Noch nie aktualisiert
    public void Zustand(string id, string zustand, Status erwartet) => Assert.Equal(erwartet, Pruefe(id, zustand: zustand).Status);

    [Fact]
    public void Eigener_Schwellenwert_ist_als_Erfahrungswert_ausgewiesen() =>
        Assert.Equal(["CTX-001", "CTX-002", "DEF-018", "DEF-022", "FSL-018", "FSL-019", "SYS-002", "SYS-004", "SYS-005", "VRB-005"], Regeln.Where(r => r.Erfahrungswert).Select(r => r.Id));

    /// <summary>Läuft ein anderer Virenschutz, sagt die Einstellung von Defender nichts über den Schutz.</summary>
    [Fact]
    public void Defender_im_passiven_Modus_ergibt_keinen_Befund() =>
        Assert.All(Regeln.Where(r => r.Bereich == "defender"), r => Assert.Equal(Status.NichtAnwendbar, Pruefe(r.Id, modus: "Passive", echtzeit: "false").Status));

    [Theory]
    [InlineData("FSL-001", """{ "Enabled": 1 }""", Status.Abweichend)]
    [InlineData("FSL-001", """{ "Enabled": 1, "VolumeType": "VHDX" }""", Status.Erfuellt)]
    [InlineData("FSL-001", """{ "VolumeType": "VHD" }""", Status.NichtAnwendbar)] // Ohne «Enabled» sind Profilcontainer laut Microsoft aus
    [InlineData("FSL-002", """{ "Enabled": 1 }""", Status.Abweichend)]
    [InlineData("FSL-002", """{ "Enabled": 1, "DeleteLocalProfileWhenVHDShouldApply": 1 }""", Status.Erfuellt)]
    [InlineData("FSL-003", """{ "Enabled": 1 }""", Status.Erfuellt)]
    [InlineData("FSL-003", """{ "Enabled": 1, "RoamIdentity": 1 }""", Status.Abweichend)]
    [InlineData("FSL-004", """{ "Enabled": 1 }""", Status.Abweichend)]
    [InlineData("FSL-004", """{ "Enabled": 1, "ReAttachRetryCount": 3 }""", Status.Erfuellt)]
    [InlineData("FSL-005", """{ "Enabled": 1 }""", Status.Abweichend)]
    [InlineData("FSL-005", """{ "Enabled": 1, "LockedRetryCount": 3 }""", Status.Erfuellt)]
    [InlineData("FSL-006", """{ "Enabled": 1 }""", Status.Erfuellt)]
    [InlineData("FSL-006", """{ "Enabled": 1, "ProfileType": 3 }""", Status.Abweichend)]
    [InlineData("FSL-008", """{ "Enabled": 1, "VHDLocations": ["\\\\srv.example\\a"] }""", Status.Erfuellt)]
    [InlineData("FSL-008", """{ "Enabled": 1, "VHDLocations": "\\\\srv.example\\a" }""", Status.Erfuellt)]
    [InlineData("FSL-008", """{ "Enabled": 1, "VHDLocations": ["\\\\srv.example\\a", "\\\\srv.example\\b"] }""", Status.Abweichend)]
    [InlineData("FSL-008", """{ "Enabled": 1, "CCDLocations": "type=smb" }""", Status.Erfuellt)] // Cloud Cache nutzt VHDLocations nicht
    [InlineData("FSL-009", """{ "Enabled": 1 }""", Status.Erfuellt)]
    [InlineData("FSL-009", """{ "Enabled": 1, "AccessNetworkAsComputerObject": 1 }""", Status.Abweichend)]
    [InlineData("FSL-010", """{ "Enabled": 1 }""", Status.Erfuellt)]
    [InlineData("FSL-010", """{ "Enabled": 1, "RoamSearch": 2 }""", Status.Abweichend)]
    [InlineData("FSL-011", """{ "Enabled": 1 }""", Status.Erfuellt)]
    [InlineData("FSL-011", """{ "Enabled": 1, "RedirectType": 1 }""", Status.Abweichend)]
    [InlineData("FSL-012", """{ "Enabled": 1 }""", Status.Erfuellt)]
    [InlineData("FSL-012", """{ "Enabled": 1, "VHDXSectorSize": 4096 }""", Status.Abweichend)]
    public void FSLogix(string id, string profile, Status erwartet) => Assert.Equal(erwartet, Pruefe(id, profile: profile, version: """{ "Windows": { "Build": "10.0.20348.1" } }""").Status);

    /// <summary>Laut Microsoft erst ab Windows Server 2019 nicht mehr nötig</summary>
    [Fact]
    public void Roaming_der_Suche_gilt_nicht_fuer_Server_2016() =>
        Assert.Equal(Status.NichtAnwendbar, Pruefe("FSL-010", profile: """{ "Enabled": 1, "RoamSearch": 2 }""", version: """{ "Windows": { "Build": "10.0.14393.1" } }""").Status);

    [Theory]
    [InlineData("FSL-007", """{ "Enabled": 1 }""", "{}", Status.Erfuellt)]
    [InlineData("FSL-007", """{ "Enabled": 1 }""", """{ "Enabled": 1 }""", Status.Abweichend)]
    [InlineData("FSL-007", "{}", """{ "Enabled": 1 }""", Status.NichtAnwendbar)] // Nur Office-Container neben einer anderen Profillösung
    [InlineData("FSL-013", "{}", """{ "Enabled": 1, "VolumeType": "vhd" }""", Status.Abweichend)]
    [InlineData("FSL-013", "{}", """{ "Enabled": 1, "VolumeType": "VHDX" }""", Status.Erfuellt)]
    [InlineData("FSL-013", "{}", """{ "Enabled": 1 }""", Status.Abweichend)] // Standard vhd
    [InlineData("FSL-014", "{}", """{ "Enabled": 1, "ReAttachRetryCount": 60 }""", Status.Abweichend)]
    [InlineData("FSL-014", "{}", """{ "Enabled": 1, "ReAttachRetryCount": 3 }""", Status.Erfuellt)]
    [InlineData("FSL-015", "{}", """{ "Enabled": 1, "LockedRetryCount": 12 }""", Status.Abweichend)]
    [InlineData("FSL-015", "{}", """{ "Enabled": 1, "LockedRetryCount": 3 }""", Status.Erfuellt)]
    [InlineData("FSL-014", "{}", """{ "Enabled": 1 }""", Status.Abweichend)] // Standard 60
    [InlineData("FSL-015", "{}", """{ "Enabled": 1 }""", Status.Abweichend)] // Standard 12
    [InlineData("FSL-015", """{ "Enabled": 1 }""", "{}", Status.NichtAnwendbar)]
    public void OfficeContainer(string id, string profile, string odfc, Status erwartet) => Assert.Equal(erwartet, Pruefe(id, profile: profile, odfc: odfc).Status);

    [Theory]
    [InlineData("FSL-007", """{ "Enabled": 1 }""", """{ "Enabled": 1 }""", Status.Abweichend)]
    [InlineData("FSL-013", "{}", """{ "Enabled": 1, "VolumeType": "vhd" }""", Status.Abweichend)]
    [InlineData("FSL-014", "{}", """{ "Enabled": 1, "ReAttachRetryCount": 60 }""", Status.Abweichend)]
    [InlineData("FSL-015", "{}", """{ "Enabled": 1, "LockedRetryCount": 12 }""", Status.Abweichend)]
    public void OfficeContainer_ohne_Richtlinie(string id, string profile, string odfc, Status erwartet) => Assert.Equal(erwartet, Pruefe(id, profile: profile, odfcOhneRichtlinie: odfc).Status);

    [Theory]
    [InlineData("VER-001", """{ "Windows": { "InstallationType": "Server", "Build": "10.0.14393.9784" } }""", Status.Abweichend)]
    [InlineData("VER-001", """{ "Windows": { "InstallationType": "Server", "Build": "10.0.17763.9625" } }""", Status.Erfuellt)]
    [InlineData("VER-001", """{ "Windows": { "InstallationType": "Client", "Build": "10.0.14393.1" } }""", Status.NichtAnwendbar)]
    [InlineData("VER-002", """{ "Windows": { "ProductName": "Windows 10 Enterprise", "Build": "10.0.19045.1" } }""", Status.Abweichend)]
    [InlineData("VER-002", """{ "Windows": { "ProductName": "Windows 10 Enterprise", "Build": "10.0.22631.1" } }""", Status.Abweichend)]
    [InlineData("VER-002", """{ "Windows": { "ProductName": "Windows 10 Enterprise", "Build": "10.0.26100.1" } }""", Status.Erfuellt)] // Windows 11 nennt sich in der Registry «Windows 10»
    [InlineData("VER-002", """{ "Windows": { "ProductName": "Windows 10 Enterprise LTSC 2021", "Build": "10.0.19044.1" } }""", Status.NichtAnwendbar)]
    [InlineData("VER-002", """{ "Windows": { "ProductName": "Windows Server 2022 Standard", "Build": "10.0.20348.1" } }""", Status.NichtAnwendbar)]
    [InlineData("VER-001", """{ "Windows": { "InstallationType": "Server Core", "Build": "10.0.14393.1" } }""", Status.Abweichend)]
    [InlineData("VER-002", """{ "Windows": { "ProductName": "Windows 10 Enterprise N", "Build": "10.0.19045.1" } }""", Status.Abweichend)]
    [InlineData("VER-002", """{ "Windows": { "ProductName": "Windows 10 Pro", "Build": "10.0.19045.1" } }""", Status.NichtAnwendbar)] // Pro hat eigene Termine, siehe VER-006
    [InlineData("VER-006", """{ "Windows": { "ProductName": "Windows 10 Pro", "Build": "10.0.26100.1" } }""", Status.Abweichend)]
    [InlineData("VER-006", """{ "Windows": { "ProductName": "Windows 11 Pro", "Build": "10.0.26200.1" } }""", Status.Erfuellt)]
    [InlineData("VER-006", """{ "Windows": { "ProductName": "Windows 10 Enterprise", "Build": "10.0.26100.1" } }""", Status.NichtAnwendbar)]
    [InlineData("VER-003", """{ "Windows": { "InstallationType": "Server", "Build": "10.0.20348.1" }, "Office": { "ProductReleaseIds": ["O365ProPlusRetail", "VisioProRetail"] } }""", Status.Abweichend)]
    [InlineData("VER-003", """{ "Windows": { "InstallationType": "Server Core", "Build": "10.0.17763.1" }, "Office": { "ProductReleaseIds": "O365ProPlusRetail" } }""", Status.Abweichend)]
    [InlineData("VER-003", """{ "Windows": { "InstallationType": "Server", "Build": "10.0.26100.1" }, "Office": { "ProductReleaseIds": ["O365ProPlusRetail", "VisioProRetail"] } }""", Status.Erfuellt)]
    [InlineData("VER-003", """{ "Windows": { "InstallationType": "Client", "Build": "10.0.19045.1" }, "Office": { "ProductReleaseIds": ["O365ProPlusRetail", "VisioProRetail"] } }""", Status.NichtAnwendbar)]
    [InlineData("VER-003", """{ "Windows": { "ProductName": "Windows Server 2012 R2 Datacenter Evaluation", "InstallationType": "Server", "Build": "6.3.9600.1" }, "Office": { "ProductReleaseIds": ["O365ProPlusRetail", "VisioProRetail"] } }""", Status.Abweichend)]
    [InlineData("VER-003", """{ "Windows": { "InstallationType": "Server", "Build": "10.0.20348.1" }, "Office": { "ProductReleaseIds": ["ProPlus2024Volume"] } }""", Status.NichtAnwendbar)]
    [InlineData("VER-003", """{ "Windows": { "InstallationType": "Server", "Build": "10.0.20348.1" }, "Office": {} }""", Status.NichtAnwendbar)] // Kein Office installiert
    [InlineData("VER-004", """{ "Office": { "ProductReleaseIds": ["O365ProPlusRetail"], "SharedComputerLicensing": "1" } }""", Status.Erfuellt)]
    [InlineData("VER-004", """{ "Office": { "ProductReleaseIds": ["O365ProPlusRetail"], "SharedComputerLicensing": "0" } }""", Status.Abweichend)]
    [InlineData("VER-004", """{ "Office": { "ProductReleaseIds": ["O365ProPlusRetail"] } }""", Status.NichtPruefbar)] // Kann per Richtlinie gesetzt sein, die der Sammler nicht liest
    [InlineData("VER-005", """{ "Windows": { "Build": "10.0.14393.1" }, "Office": { "ProductReleaseIds": ["O365ProPlusRetail"], "VersionToReport": "16.0.19725.20000" } }""", Status.NichtAnwendbar)] // Bleibt auf Version 2602 und bekommt Sicherheitsupdates
    [InlineData("VER-005", """{ "Windows": { "Build": "10.0.20348.1" }, "Office": { "ProductReleaseIds": ["O365ProPlusRetail"], "VersionToReport": "16.0.19127.20264" } }""", Status.Abweichend)]
    [InlineData("VER-005", """{ "Windows": { "Build": "10.0.20348.1" }, "Office": { "ProductReleaseIds": ["O365ProPlusRetail"], "VersionToReport": "16.0.20625.20254" } }""", Status.Erfuellt)]
    [InlineData("VER-005", """{ "Windows": { "Build": "10.0.20348.1" }, "Office": { "ProductReleaseIds": ["ProPlus2021Volume"], "VersionToReport": "16.0.14332.1" } }""", Status.NichtAnwendbar)]
    public void Versionen(string id, string version, Status erwartet) => Assert.Equal(erwartet, Pruefe(id, version: version).Status);

    [Fact]
    public void Ausgeschaltete_Profilcontainer_ergeben_keinen_Befund() =>
        Assert.All(Regeln.Where(r => r.Bereich == "fslogix"), r => Assert.Equal(Status.NichtAnwendbar, Pruefe(r.Id, profile: """{ "Enabled": 0 }""").Status));

    [Fact]
    public void Nicht_eingerichtete_Profilcontainer_ergeben_keinen_Befund() =>
        Assert.All(Regeln.Where(r => r.Bereich == "fslogix"), r => Assert.Equal(Status.NichtAnwendbar, Pruefe(r.Id, profile: "{}").Status));
}
