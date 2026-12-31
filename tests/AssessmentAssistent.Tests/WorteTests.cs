using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

public sealed class WorteTests
{
    private static readonly Dictionary<string, Regel> Regeln = RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "regeln")).Regeln.ToDictionary(r => r.Id);

    [Theory]
    [InlineData("DEF-002", "0", "aus", "ein")]
    [InlineData("DEF-008", "true", "aus", "ein")]
    [InlineData("DEF-007", "false", "aus", "ein")]
    [InlineData("DEF-013", "9", "9", "mindestens hoch")]
    [InlineData("DEF-014", "2", "nie", "unbedenkliche automatisch oder alle automatisch")]
    [InlineData("DEF-018", "1", "1 Tag", "höchstens 3 Tage")]
    [InlineData("DEF-018", "5", "5 Tage", "höchstens 3 Tage")]
    [InlineData("DEF-020", "Aus", "Aus", "Blockiert")]
    [InlineData("FSL-001", "VHD", "VHD", "VHDX")]
    [InlineData("FSL-002", "nicht gesetzt, Standard 0", "nicht gesetzt, Standard nein", "ja")]
    [InlineData("FSL-004", "nicht gesetzt, Standard 60", "nicht gesetzt, Standard 60 Versuche", "höchstens 3 Versuche")]
    [InlineData("FSL-002", "nicht gesetzt", "nicht gesetzt", "ja")]
    [InlineData("VER-001", "10.0.14393.1", "10.0.14393.1", "Windows Server 2019 oder neuer (Build 17763)")]
    [InlineData("AD-003", "4", "4", "0")]
    public void Werte_stehen_in_Worten(string id, string roh, string gelesen, string soll) =>
        Assert.Equal((gelesen, soll), (Worte.Gelesen(Regeln[id], roh), Worte.Soll(Regeln[id])));

    [Fact]
    public void Jede_Einstellung_hat_einen_Namen() => Assert.All(Regeln.Values.Where(r => r.Pruefung is not null), r => Assert.False(string.IsNullOrWhiteSpace(r.Anzeige?.Name), r.Id));

    [Fact]
    public void Ueber_mehrere_Systeme_zusammengefasst()
    {
        Einzelergebnis E(string s, string wert) => new(s, Status.Abweichend, wert, "");
        var e = new Ergebnis(Regeln["DEF-002"], Status.Abweichend, "0 (3 Systeme), 2 (1 System)", "", 3, 4, [E("A", "0"), E("B", "0"), E("C", "0"), E("D", "2")]);
        Assert.Equal("aus (3 Systeme), ein (Advanced) (1 System)", Worte.Gelesen(e));
        Assert.Equal(e.Gelesen, Worte.Gelesen(e with { Regel = e.Regel with { Anzeige = null } }));
    }

    [Fact]
    public void Bewertungen_von_frueher_nehmen_nur_den_Namen_aus_den_heutigen_Regeln()
    {
        var alt = Regeln["AD-001"] with { Anzeige = null };
        Assert.Equal("Alter des Kennworts von krbtgt", Worte.Name(alt, Regeln["AD-001"]));
        Assert.Equal("KrbtgtTage", Worte.Name(alt, null));
        Assert.Equal(("200", "höchstens 180"), (Worte.Gelesen(alt, "200"), Worte.Soll(alt)));
        Assert.Null(Worte.Name(Regeln["EVT-001"], null));
    }
}
