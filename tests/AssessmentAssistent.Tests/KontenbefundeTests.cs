using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Alle Konten sind erfunden.</summary>
public sealed class KontenbefundeTests
{
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
    private static Ergebnis Befund(string regel, params (string System, string[] Konten)[] je) => new(Satz.Regeln.Single(r => r.Id == regel), Status.Abweichend, "", "", je.Length, je.Length,
        [.. je.Select(j => new Einzelergebnis(j.System, Status.Abweichend, "", "", j.Konten))]);

    [Fact]
    public void Dasselbe_Konto_in_zwei_Befunden()
    {
        var k = Kontenbefunde.Rechne([Befund("AD-005", ("MGMT-01", ["admin-test", "admin-muster"])), Befund("AD-012", ("MGMT-01", ["Admin-Test"])), Befund("AD-010", ("MGMT-01", ["admin-test"]))]);
        Assert.Equal(["admin-test"], k["AD-005"].Keys);
        Assert.Equal(["AD-010", "AD-012"], k["AD-005"]["admin-test"]);
        Assert.Equal(["AD-005", "AD-010"], k["AD-012"]["Admin-Test"]);
    }

    [Fact]
    public void Operatoren_stehen_mit_ihrer_Gruppe_da() =>
        Assert.Equal(["AD-006"], Kontenbefunde.Rechne([Befund("AD-010", ("MGMT-01", ["svc-test"])), Befund("AD-006", ("MGMT-01", ["svc-test (Sicherungs-Operatoren)"]))])["AD-010"]["svc-test"]);

    /// <summary>Derselbe Name in zwei Domänen ist nicht dasselbe Konto, auch wenn der Sammler eine Domäne nicht nennt.</summary>
    [Fact]
    public void Nur_innerhalb_derselben_Domaene() =>
        Assert.Empty(Kontenbefunde.Rechne([Befund("AD-005", ("MGMT-01", ["admin-test"])), Befund("AD-012", ("MGMT-02", ["admin-test"]))])["AD-005"]);

    [Fact]
    public void Richtlinien_Anwendungen_und_Ausnahmen_sind_keine_Konten()
    {
        Assert.Equal(["AD-003", "AD-004", "AD-005", "AD-006", "AD-007", "AD-008", "AD-009", "AD-010", "AD-011", "AD-012", "ENT-006", "ENT-008", "ENT-009", "ENT-017"], Satz.Regeln.Where(Kontenbefunde.NenntKonten).Select(r => r.Id));
        Assert.False(Kontenbefunde.Rechne([Befund("AD-005", ("MGMT-01", ["Basis"])), Befund("AD-014", ("MGMT-01", ["Basis"]))]).ContainsKey("AD-014"));
    }

    [Theory]
    [InlineData("svc-test", "svc-test")]
    [InlineData("svc-test (deaktiviert)", "svc-test")]
    [InlineData("svc-test (deaktiviert) (Druck-Operatoren, Sicherungs-Operatoren)", "svc-test")]
    [InlineData("SRV-TEST$", "SRV-TEST$")]
    [InlineData("ANDERE\\svc-test", null)]
    [InlineData("Fremdes Konto (Kennung 1105)", null)]
    public void Anmeldename_ohne_Zusatz_und_nur_aus_der_eigenen_Domaene(string konto, string? name) => Assert.Equal(name, Kontenbefunde.Anmeldename(konto));
}
