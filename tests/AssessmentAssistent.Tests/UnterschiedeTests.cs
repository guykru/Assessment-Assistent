using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

public sealed class UnterschiedeTests
{
    private static SystemDaten Defender(string name, string einstellungen, string zustand = "{}") =>
        Worker(name, $$"""{ "defender": { "Einstellungen": {{einstellungen}}, "Zustand": {{zustand}} } }""");

    private static SystemDaten Profil(string name, string werte) => Worker(name, $$"""{ "fslogix": { "HKLM\\SOFTWARE\\FSLogix\\Profiles": {{werte}} } }""");

    [Fact]
    public void Abweichender_Worker_wird_genannt()
    {
        var b = Unterschiede.Berechne([Profil("W1", """{ "LockedRetryCount": 3, "Enabled": 1 }"""), Profil("W2", """{ "LockedRetryCount": 3, "Enabled": 1 }"""), Profil("W3", """{ "LockedRetryCount": 12, "Enabled": 1 }""")]);
        var u = Assert.Single(b.Unterschiede);
        Assert.Equal((3, 1, @"FSLogix: Profiles\LockedRetryCount"), (b.Worker, b.Gleich, u.Merkmal));
        Assert.Equal("3", u.Meiste!.Text);
        Assert.Equal(["W1", "W2"], u.Meiste.Worker);
        Assert.Equal("12", Assert.Single(u.Andere).Text);
        Assert.Equal(["W3"], u.Andere[0].Worker);
        Assert.Empty(b.NichtVerglichen);
    }

    [Fact]
    public void Gleichstand_nennt_keinen_meisten_Wert()
    {
        var u = Assert.Single(Unterschiede.Berechne([Profil("W1", """{ "VolumeType": "vhd" }"""), Profil("W2", """{ "VolumeType": "vhdx" }""")]).Unterschiede);
        Assert.Null(u.Meiste);
        Assert.Equal(["vhd", "vhdx"], u.Andere.Select(a => a.Text));
    }

    [Fact]
    public void Ein_Worker_ergibt_keinen_Vergleich()
    {
        var b = Unterschiede.Berechne([Profil("W1", """{ "Enabled": 1 }""")]);
        Assert.Equal((1, 0), (b.Worker, b.Gleich));
        Assert.Empty(b.Unterschiede);
    }

    [Fact]
    public void Nicht_lesbar_ist_kein_Unterschied()
    {
        const string daten = """{ "defender": { "Einstellungen": { "ExclusionPath": ["C:\\A"] } } }""";
        var b = Unterschiede.Berechne([Worker("W1", daten), Worker("W2", daten),
            Worker("W3", """{ "defender": { "Einstellungen": {} } }""", ("defender", Teilweise("Ausschlüsse fehlen", "Einstellungen/ExclusionPath"))),
            Worker("W4", "{}", ("defender", NichtGelesen("Dienst läuft nicht")))]);
        Assert.Empty(b.Unterschiede);
        Assert.Equal(["Defender, Ausschlüsse fehlen: W3", "Defender, Dienst läuft nicht: W4"], b.NichtVerglichen);
    }

    /// <summary>«Teilweise» ohne Liste der Lücken: Ein fehlender Wert kann gesetzt sein.</summary>
    [Fact]
    public void Fehlender_Wert_in_lueckenhaftem_Bereich_ist_unbekannt() =>
        Assert.Empty(Unterschiede.Berechne([Profil("W1", """{ "Enabled": 1 }"""), Worker("W2", """{ "fslogix": { "HKLM\\SOFTWARE\\FSLogix\\Profiles": {} } }""", ("fslogix", Teilweise("Recht fehlt")))]).Unterschiede);

    [Fact]
    public void Gleiche_Luecke_steht_einmal_da()
    {
        var worker = new[] { "W1", "W2", "W3" }.Select(n => Worker(n, "{ \"defender\": {} }", ("defender", Teilweise("Rechte fehlen", "Einstellungen")))).ToArray();
        Assert.Equal(["Defender, Rechte fehlen"], Unterschiede.Berechne(worker).NichtVerglichen);
    }

    [Fact]
    public void Worker_nur_mit_Ereignissen_zaehlt_nicht()
    {
        var b = Unterschiede.Berechne([Profil("W1", """{ "Enabled": 1 }"""), Profil("W2", """{ "Enabled": 1 }"""), Worker("W3", """{ "ereignis": {} }""")]);
        Assert.Equal(2, b.Worker);
        Assert.Empty(b.NichtVerglichen);
    }

    [Fact]
    public void Listen_in_anderer_Reihenfolge_sind_gleich() =>
        Assert.Empty(Unterschiede.Berechne([Defender("W1", """{ "ExclusionPath": ["C:\\A", "C:\\B"] }"""), Defender("W2", """{ "ExclusionPath": ["c:\\b", "C:\\A"] }""")]).Unterschiede);

    /// <summary>Ids und Stufen gehören paarweise zusammen. Einzeln sortiert ginge eine Vertauschung verloren.</summary>
    [Fact]
    public void Regeln_zur_Angriffsflaeche_werden_paarweise_verglichen()
    {
        const string v = "\"AttackSurfaceReductionRules_Ids\": [\"a\", \"b\"], \"AttackSurfaceReductionRules_Actions\":";
        var u = Assert.Single(Unterschiede.Berechne([Defender("W1", $"{{ {v} [1, 2] }}"), Defender("W2", $"{{ {v} [2, 1] }}")]).Unterschiede);
        Assert.Equal(("Defender: AttackSurfaceReductionRules", "a=1, b=2"), (u.Merkmal, u.Andere[0].Text));
    }

    [Fact]
    public void Updates_nur_bei_gleichem_Build()
    {
        static SystemDaten W(string name, string build, string kb) => Worker(name, Version(build, mehr: $", \"Updates\": [{kb}]"));
        var b = Unterschiede.Berechne([W("W1", "10.0.20348.2849", "\"KB1\", \"KB2\""), W("W2", "10.0.20348.2700", "\"KB1\""), W("W3", "10.0.26100.1", "\"KB9\"")]);
        var u = Assert.Single(b.Unterschiede, x => x.Merkmal.Contains("KB", StringComparison.Ordinal));
        Assert.Equal("Update KB2, Build 20348", u.Merkmal);
        Assert.Equal(["fehlt", "installiert"], u.Andere.Select(a => a.Text).Order());
    }

    [Fact]
    public void Fehlendes_Programm_heisst_nicht_installiert()
    {
        var mit = Version(programme: Programm("Beispiel A", "1.2") + "," + Programm("Beispiel A", "1.0", bit32: true));
        var ohne = Version(programme: Programm("Beispiel A", "1.2"));
        var u = Assert.Single(Unterschiede.Berechne([Worker("W1", mit), Worker("W2", mit), Worker("W3", ohne)]).Unterschiede);
        Assert.Equal(("Beispiel A (32 Bit)", "1.0", "nicht installiert"), (u.Merkmal, u.Meiste!.Text, u.Andere[0].Text));
    }

    /// <summary>Manche Programme tragen ihre Version im Namen. Das ist ein Unterschied, nicht zwei.</summary>
    [Fact]
    public void Version_im_Namen_ergibt_eine_Zeile()
    {
        var u = Assert.Single(Unterschiede.Berechne([Worker("W1", Version(programme: Programm("Laufzeit (x64) - 14.38", "14.38"))), Worker("W2", Version(programme: Programm("Laufzeit (x64) - 14.40", "14.40")))]).Unterschiede);
        Assert.Equal("Laufzeit (x64)", u.Merkmal);
        Assert.Equal(["14.38", "14.40"], u.Andere.Select(a => a.Text));
    }

    [Fact]
    public void Signaturstand_von_Defender_wird_nicht_verglichen()
    {
        var u = Unterschiede.Berechne([Defender("W1", "{}", """{ "AntivirusSignatureVersion": "1.1", "AntivirusSignatureAge": 1, "RealTimeProtectionEnabled": true }"""),
            Defender("W2", "{}", """{ "AntivirusSignatureVersion": "1.2", "AntivirusSignatureAge": 0, "RealTimeProtectionEnabled": false }""")]).Unterschiede;
        Assert.Equal("Defender: RealTimeProtectionEnabled", Assert.Single(u).Merkmal);
    }

    /// <summary>Ein verändertes ZIP darf die Seite nicht abbrechen.</summary>
    [Fact]
    public void Unerwartete_Daten_brechen_nichts_ab() =>
        Assert.Empty(Unterschiede.Berechne([Worker("W1", """{ "version": [], "fslogix": "x", "defender": { "Einstellungen": 5 } }"""), Worker("W2", """{ "version": { "Programme": 3, "Windows": null, "Updates": {} }, "fslogix": { "a": 1 }, "defender": {} }""")]).Unterschiede);
}
