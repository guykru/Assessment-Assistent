using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Woher ein abweichender Wert kommt. Alle Namen sind erfunden.</summary>
public sealed class HerkunftTests
{
    private const string Ort = @"SOFTWARE\Policies\Microsoft\Windows Defender\", Profile = @"HKLM\SOFTWARE\FSLogix\Profiles", Office = @"HKLM\SOFTWARE\Policies\FSLogix\ODFC";
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));

    private static SystemDaten System(string name, string modus, params (string Bereich, object Daten)[] bereiche) => new(name, modus,
        bereiche.ToDictionary(b => b.Bereich, _ => new Bereichsstand("gelesen", "", [])), bereiche.ToDictionary(b => b.Bereich, b => JsonSerializer.SerializeToElement(b.Daten)));

    private static SystemDaten Worker(string name, object einstellungen, string[]? richtlinie = null, string[]? mdm = null, string[]? ausRichtlinie = null, string[]? ausMdm = null) => System(name, "Worker",
        ("defender", new { Zustand = new { AMRunningMode = "Normal" }, Einstellungen = einstellungen, Herkunft = new { Richtlinie = richtlinie ?? [], Mdm = mdm ?? [], AusschluesseRichtlinie = ausRichtlinie ?? [], AusschluesseMdm = ausMdm ?? [] } }));

    private static SystemDaten Fslogix(string name, Dictionary<string, object> daten) => System(name, "Worker", ("fslogix", daten));
    private static SystemDaten Gpo(params (string Name, string[] Werte)[] richtlinien) => System("SRV-V01", "Verwaltungsserver", ("gpo", new { Richtlinien = richtlinien.Select(r => new { r.Name, r.Werte }) }));

    private static Ergebnis Befund(string regel, params SystemDaten[] systeme) => Bewerter.Bewerte(Satz, systeme, new()).Single(e => e.Regel.Id == regel);
    private static string Orte(Ergebnis e) => string.Join(" | ", e.Herkunft!.Orte.Select(o => $"{o.Art} {string.Join(",", o.Systeme)}{(o.Eintraege.Count > 0 ? ": " + string.Join(",", o.Eintraege) : "")}"));

    private static readonly object OhneVerhalten = new { DisableBehaviorMonitoring = true };

    [Fact]
    public void Defender_nach_dem_Ort_in_der_Registry()
    {
        string[] name = [@"Real-Time Protection\DisableBehaviorMonitoring"], intune = ["AllowBehaviorMonitoring"];
        Assert.Equal("Richtlinie W1", Orte(Befund("DEF-008", Worker("W1", OhneVerhalten, name))));
        Assert.Equal("Mdm W1", Orte(Befund("DEF-008", Worker("W1", OhneVerhalten, mdm: intune))));
        Assert.Equal("Richtlinie W1 | Mdm W1", Orte(Befund("DEF-008", Worker("W1", OhneVerhalten, name, intune))));
        Assert.Equal("Lokal W1", Orte(Befund("DEF-008", Worker("W1", OhneVerhalten, ["PUAProtection"]))));
        Assert.Equal("Richtlinie W2 | Lokal W1", Orte(Befund("DEF-008", Worker("W1", OhneVerhalten), Worker("W2", OhneVerhalten, name))));
    }

    /// <summary>Ein ZIP von Sammler 1.10 darf nie «lokal» ergeben.</summary>
    [Fact]
    public void Ohne_gelesene_Herkunft_keine_Aussage()
    {
        var alt = System("W1", "Worker", ("defender", new { Zustand = new { AMRunningMode = "Normal" }, Einstellungen = OhneVerhalten }));
        Assert.Equal("NichtGelesen W1", Orte(Befund("DEF-008", alt)));
        Assert.False(Befund("DEF-008", alt).Herkunft!.RichtlinienGelesen);
    }

    /// <summary>Zu dieser Einstellung ist der Name bei Intune nicht bekannt.</summary>
    [Fact]
    public void Ohne_bekannten_Namen_bei_Intune_bleibt_die_Herkunft_offen()
    {
        Assert.Equal("Offen W1", Orte(Befund("DEF-006", Worker("W1", new { RandomizeScheduleTaskTimes = false }))));
        Assert.Equal("Richtlinie W1", Orte(Befund("DEF-006", Worker("W1", new { RandomizeScheduleTaskTimes = false }, ["RandomizeScheduleTaskTimes"]))));
    }

    [Fact]
    public void Ausschluesse_einzeln()
    {
        var e = Befund("DEF-003", Worker("W1", new { ExclusionPath = new[] { @"C:\Temp", @"C:\", @"C:\Fachanwendung" } }, [@"Exclusions\Paths"], ausRichtlinie: [@"c:\temp", @"C:\Fachanwendung"]));
        Assert.Equal(@"Richtlinie W1: C:\Temp | Lokal W1: C:\", Orte(e));
    }

    /// <summary>Regeln mit Mustern nennen dieselben Einträge wie der Befund, nicht das Muster und nicht die Ausnahmen.</summary>
    [Fact]
    public void Ausschluesse_nach_Muster()
    {
        var pfade = Befund("DEF-022", Worker("W1", new { ExclusionPath = new[] { @"C:\Temp\beispiel", @"C:\Windows\Temp\a.log", @"%windir%\TEMP\*\*.VHD", @"D:\Daten" } }, ausRichtlinie: [@"C:\Temp\beispiel"]));
        Assert.Equal(@"Richtlinie W1: C:\Temp\beispiel | Lokal W1: C:\Windows\Temp\a.log", Orte(pfade));
        var programme = Befund("DEF-023", Worker("W1", new { ExclusionProcess = new[] { "beispiel.exe", @"C:\Beispiel\a.exe", "frxsvc.exe" } }, ausMdm: ["beispiel.exe"]));
        Assert.Equal("Mdm W1: beispiel.exe", Orte(programme));
    }

    [Fact]
    public void Nur_abweichende_Systeme()
    {
        Assert.Equal("Lokal W1", Orte(Befund("DEF-008", Worker("W1", OhneVerhalten), Worker("W2", new { DisableBehaviorMonitoring = false }))));
        Assert.Null(Befund("DEF-008", Worker("W2", new { DisableBehaviorMonitoring = false })).Herkunft);
        Assert.Null(Befund("DEF-007", System("W1", "Worker", ("defender", new { Zustand = new { AMRunningMode = "Normal", IsTamperProtected = false } }))).Herkunft);
    }

    [Fact]
    public void Gruppenrichtlinien_mit_derselben_Einstellung()
    {
        var gpo = Gpo(("Worker Basis", [Ort + @"Real-Time Protection\DisableBehaviorMonitoring", Ort + "PUAProtection"]), ("Andere", [Ort + "PUAProtection"]));
        var e = Befund("DEF-008", Worker("W1", OhneVerhalten), gpo);
        Assert.Equal(["Worker Basis"], e.Herkunft!.Gruppenrichtlinien);
        Assert.True(e.Herkunft.RichtlinienGelesen);
        Assert.Equal(["Ausschlüsse"], Befund("DEF-003", Worker("W1", new { ExclusionPath = @"C:\Temp" }), Gpo(("Ausschlüsse", [Ort + @"Exclusions\Paths"]))).Herkunft!.Gruppenrichtlinien);
    }

    private const string Basis = "10000000-0000-0000-0000-000000000000", Probe = "20000000-0000-0000-0000-000000000000";
    private static SystemDaten GpoMitId(params (string Id, string Name)[] richtlinien) =>
        System("SRV-V01", "Verwaltungsserver", ("gpo", new { Richtlinien = richtlinien.Select(r => new { r.Id, r.Name, Werte = new[] { Ort + @"Real-Time Protection\DisableBehaviorMonitoring" } }), Lueckenhaft = false }));
    private static SystemDaten Mit(string name, object? richtlinien) => System(name, "Worker",
        ("defender", new { Zustand = new { AMRunningMode = "Normal" }, Einstellungen = OhneVerhalten, Herkunft = new { Richtlinie = Array.Empty<string>(), Mdm = Array.Empty<string>() } }), ("zustand", new { Richtlinien = richtlinien }));
    private static string Wirkung(Ergebnis e) => e.Herkunft!.Wirkung is not { } w ? "keine Angabe" : string.Join(" | ", w.Select(r => $"{r.Name}: {string.Join(",", r.Systeme)}; {string.Join(",", r.Unbekannt)}"));

    [Fact]
    public void Wirkung_nach_Kennung()
    {
        var gpo = GpoMitId((Probe, "Worker"), (Basis, "Worker"));
        Assert.Equal("Worker: W1,W2;  | Worker: ; ", Wirkung(Befund("DEF-008", Mit("W1", new[] { Basis.ToUpperInvariant() }), Mit("W2", Basis), gpo)));
        // Ein System ohne Angabe ist nie «wirkt nicht»
        Assert.Equal("Basis: W1; W2", Wirkung(Befund("DEF-008", Mit("W1", new[] { Basis }), Mit("W2", null), GpoMitId((Basis, "Basis")))));
    }

    [Fact]
    public void Ohne_Angaben_bleibt_die_Wirkung_offen()
    {
        var gpo = GpoMitId((Basis, "Basis"));
        Assert.Equal("keine Angabe", Wirkung(Befund("DEF-008", Worker("W1", OhneVerhalten), gpo)));
        Assert.Equal("keine Angabe", Wirkung(Befund("DEF-008", Mit("W1", null), gpo)));
        Assert.Equal("keine Angabe", Wirkung(Befund("DEF-008", Mit("W1", new[] { Basis }), Gpo(("Alt", [Ort + @"Real-Time Protection\DisableBehaviorMonitoring"])))));
        Assert.Equal("keine Angabe", Wirkung(Befund("DEF-008", Mit("W1", new[] { Basis }))));
    }

    [Fact]
    public void Fslogix_ist_offen_oder_Standard()
    {
        Dictionary<string, object> Daten(object profile) => new() { [Profile] = profile };
        var gesetzt = Befund("FSL-005", Fslogix("W1", Daten(new { Enabled = 1, LockedRetryCount = 12 })), Gpo(("Profile", [@"SOFTWARE\FSLogix\Profiles\LockedRetryCount"])));
        Assert.Equal("Offen W1", Orte(gesetzt));
        Assert.True(gesetzt.Herkunft!.BleibtStehen);
        Assert.Equal(["Profile"], gesetzt.Herkunft.Gruppenrichtlinien);
        var fehlt = Befund("FSL-005", Fslogix("W1", Daten(new { Enabled = 1 })));
        Assert.Equal("Standard W1", Orte(fehlt));
        Assert.False(fehlt.Herkunft!.BleibtStehen);
    }

    [Fact]
    public void Office_Container_steht_am_Ort_fuer_Richtlinien()
    {
        var e = Befund("FSL-013", Fslogix("W1", new() { [Office] = new { Enabled = 1, VolumeType = "vhd" }, [Profile] = new { Enabled = 0 } }));
        Assert.Equal("Richtlinie W1", Orte(e));
        Assert.False(e.Herkunft!.BleibtStehen);
    }
}
