using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Prüft, dass die mitgelieferten Regeln zu Defender und FSLogix mit den Daten des Sammlers greifen. Ob eine Aussage fachlich stimmt, prüft nur ein Mensch an der Quelle.</summary>
public sealed class EinstellungsregelnTests
{
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
    private static IEnumerable<Regel> Regeln => Satz.Regeln.Where(r => r.Pruefung is not null);

    // Feldnamen und Zahlenwerte wie von Get-MpPreference, Get-MpComputerStatus und aus der Registry
    private static Einzelergebnis Pruefe(string id, string einstellungen = "{}", string profile = "{}", string modus = "Normal", string echtzeit = "true") =>
        Pruefer.Pruefe(Regeln.Single(r => r.Id == id), new("CTX-W001", "Worker",
            new Dictionary<string, Bereichsstand> { ["defender"] = new(Bereichsstand.Gelesen, "", []), ["fslogix"] = new(Bereichsstand.Gelesen, "", []) },
            new Dictionary<string, JsonElement>
            {
                ["defender"] = JsonDocument.Parse($$"""{ "Einstellungen": {{einstellungen}}, "Zustand": { "AMRunningMode": "{{modus}}", "RealTimeProtectionEnabled": {{echtzeit}} } }""").RootElement,
                ["fslogix"] = JsonDocument.Parse($$"""{ "HKLM\\SOFTWARE\\FSLogix\\Profiles": {{profile}} }""").RootElement,
            }));

    [Fact]
    public void Zehn_Regeln_laden()
    {
        Assert.Empty(Satz.Fehler);
        Assert.Equal((6, 4), (Regeln.Count(r => r.Bereich == "defender"), Regeln.Count(r => r.Bereich == "fslogix")));
    }

    [Fact]
    public void Quellen_sind_Seiten_des_Herstellers() =>
        Assert.All(Regeln, r => Assert.StartsWith("https://learn.microsoft.com/en-us/", r.Quelle));

    [Fact]
    public void Schweizer_Rechtschreibung() =>
        Assert.All(Regeln, r => Assert.DoesNotContain("ß", $"{r.Titel} {r.Begruendung} {r.Massnahme}"));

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
    [InlineData("DEF-006", """{ "RandomizeScheduleTaskTimes": true }""", Status.Erfuellt)]
    [InlineData("DEF-006", """{ "RandomizeScheduleTaskTimes": false }""", Status.Abweichend)]
    public void Defender(string id, string einstellungen, Status erwartet) => Assert.Equal(erwartet, Pruefe(id, einstellungen).Status);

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
    public void FSLogix(string id, string profile, Status erwartet) => Assert.Equal(erwartet, Pruefe(id, profile: profile).Status);

    [Fact]
    public void Ausgeschaltete_Profilcontainer_ergeben_keinen_Befund() =>
        Assert.All(Regeln.Where(r => r.Bereich == "fslogix"), r => Assert.Equal(Status.NichtAnwendbar, Pruefe(r.Id, profile: """{ "Enabled": 0 }""").Status));

    [Fact]
    public void Nicht_eingerichtete_Profilcontainer_ergeben_keinen_Befund() =>
        Assert.All(Regeln.Where(r => r.Bereich == "fslogix"), r => Assert.Equal(Status.NichtAnwendbar, Pruefe(r.Id, profile: "{}").Status));
}
