using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;
using static AssessmentAssistent.Tests.AufgabenTests;

namespace AssessmentAssistent.Tests;

public sealed class FazitTests
{
    private static readonly Zahlen Null = new(0, 0, 0, 0, 0, 0);

    private static Fazit Aus(Befund[] befunde, params (string Bereich, Bereichslage Lage)[] bereiche) =>
        Fazit.Aus(befunde, Aufgaben.Aus(befunde, Vorlagen), [.. bereiche.Select(b => new Bereichszeile(b.Bereich, Null, b.Lage == Bereichslage.Gelesen) { Lage = b.Lage })]);

    private static Befund[] Dringend(params string[] ids) => [.. ids.Select(id => Befund(id, Schwere.Hoch))];

    [Theory]
    [InlineData("5 dringende Befunde. 4 davon behebt ein Update der Programme.", "PRG-010", "PRG-013", "PRG-014", "PRG-018", "DEF-007")]
    [InlineData("1 dringender Befund.", "PRG-010")]
    [InlineData("3 dringende Befunde.", "PRG-010", "DEF-007", "AD-007")]
    [InlineData("3 dringende Befunde. Alle behebt ein Update der Programme.", "PRG-010", "PRG-013", "PRG-014")]
    [InlineData("3 dringende Befunde. 2 davon gehören zur Aufgabe «Dienste prüfen».", "EVT-022", "EVT-122", "DEF-007")]
    public void Dringende_Befunde_stehen_zuerst(string satz, params string[] ids)
    {
        var f = Aus([.. Dringend(ids), Befund("DEF-002", Schwere.Mittel)]);
        Assert.Equal((satz, true), (f.Satz, f.Dringend));
    }

    [Theory]
    [InlineData(1, "Nichts Dringendes. 1 Befund bleibt zu prüfen.")]
    [InlineData(6, "Nichts Dringendes. 6 Befunde bleiben zu prüfen.")]
    public void Ohne_dringende_Befunde(int anzahl, string satz) =>
        Assert.Equal((satz, false), (Aus([.. Enumerable.Range(11, anzahl).Select(i => Befund($"DEF-0{i}", Schwere.Mittel))]).Satz, false));

    [Fact]
    public void Akzeptierte_Befunde_sind_nicht_dringend() =>
        Assert.Equal("Keine offenen Abweichungen.", Aus([Befund("DEF-007", Schwere.Hoch, akzeptiert: true)], ("defender", Bereichslage.Gelesen)).Satz);

    [Fact]
    public void Ohne_Abweichung_beruhigt_das_Fazit_nur_wenn_alles_gelesen_ist()
    {
        const string offen = "Bisher keine offenen Abweichungen, aber nicht alles liess sich prüfen.";
        var gut = Befund("DEF-001", Schwere.Hoch, Status.Erfuellt);
        Assert.Equal("Keine offenen Abweichungen.", Aus([gut], ("defender", Bereichslage.Gelesen)).Satz);
        Assert.Equal(offen, Aus([gut], ("defender", Bereichslage.Gelesen), ("ad", Bereichslage.NichtGelesen)).Satz);
        Assert.Equal(offen, Aus([gut, Befund("DEF-002", Schwere.Mittel, Status.NichtPruefbar)], ("defender", Bereichslage.Gelesen)).Satz);
        Assert.Equal("Keine offenen Abweichungen.", Aus([gut, Befund("FSL-001", Schwere.Mittel, Status.NichtPruefbar, bereich: "fslogix")], ("fslogix", Bereichslage.NichtInstalliert)).Satz);
        Assert.Equal("Es liess sich nichts prüfen.", Aus([Befund("DEF-002", Schwere.Mittel, Status.NichtPruefbar)]).Satz);
    }

    [Fact]
    public void Fehlende_Bereiche_werden_genannt()
    {
        var b = Dringend("DEF-007");
        Assert.Equal("Active Directory und Entra ID sind noch nicht gelesen.", Aus(b, ("defender", Bereichslage.Gelesen), ("fslogix", Bereichslage.NichtInstalliert), ("ad", Bereichslage.NichtGelesen), ("entra", Bereichslage.NichtGelesen)).Fehlt);
        Assert.Equal("Entra ID ist noch nicht gelesen.", Aus(b, ("entra", Bereichslage.NichtGelesen)).Fehlt);
        Assert.Equal("Programme sind noch nicht gelesen.", Aus(b, ("programm", Bereichslage.NichtGelesen)).Fehlt);
        Assert.Equal("", Aus(b, ("defender", Bereichslage.Gelesen)).Fehlt);
    }
}
