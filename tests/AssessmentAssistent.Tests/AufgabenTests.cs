using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;

namespace AssessmentAssistent.Tests;

public sealed class AufgabenTests
{
    internal static Befund Befund(string id, Schwere schwere, Status status = Status.Abweichend, bool akzeptiert = false, Aufwand? aufwand = null, string bereich = "defender", string grund = "", Einzelergebnis[]? einzeln = null) =>
        new(new(new(id, "Titel " + id, bereich, ["citrix-worker"], null, [], null, schwere, "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false) { Aufwand = aufwand },
            status, "", grund, 1, 1, einzeln ?? []), "Titel " + id, "Weil.", "Tun.", false, akzeptiert, akzeptiert ? "Grund" : null, null);

    internal static IReadOnlyList<Aufgabenvorlage> Vorlagen { get; } = Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen")).Aufgaben;

    private static IReadOnlyList<Aufgabe> Aus(params Befund[] befunde) => Aufgaben.Aus(befunde, Vorlagen);

    [Fact]
    public void Jede_Regel_und_jedes_Produkt_gehoert_zu_genau_einer_Aufgabe()
    {
        var regeln = RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "regeln")).Regeln.Select(r => r.Id).ToArray();
        var demo = RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "demo", "regeln")).Regeln.Select(r => r.Id).ToArray();
        var produkte = Produkte.Laden(Path.Combine(Start.Programm.Ordner, "listen")).Select(p => p.Id).ToArray();
        Assert.All(regeln.Concat(produkte).Concat(demo), id => Assert.NotNull(Aufgaben.Vorlage(id, Vorlagen)));
        // Umgekehrt nennt die Liste keine Kennung, die es nicht gibt
        Assert.Empty(Vorlagen.SelectMany(v => v.Regeln).Where(r => !r.Contains('*')).Except(regeln).Except(produkte).Except(demo));
        Assert.Equal("windows-updates", Aufgaben.Vorlage("PRG-001", Vorlagen)!.Id);
        Assert.Equal("programme", Aufgaben.Vorlage("PRG-010", Vorlagen)!.Id);
    }

    [Fact]
    public void Befunde_derselben_Aufgabe_stehen_zusammen()
    {
        var a = Assert.Single(Aus(Befund("PRG-008", Schwere.Tief), Befund("PRG-018", Schwere.Hoch), Befund("PRG-010", Schwere.Hoch), Befund("PRG-013", Schwere.Hoch), Befund("PRG-014", Schwere.Hoch)));
        Assert.Equal(("programme", "Programme aktualisieren", Schwere.Hoch, 4), (a.Id, a.Titel, a.Schwere, a.Dringend));
        Assert.Equal(["PRG-010", "PRG-013", "PRG-014", "PRG-018", "PRG-008"], a.RegelIds);
        Assert.NotEmpty(a.Schritte);
    }

    [Fact]
    public void Vorschlag_nimmt_je_Aufgabe_den_schwersten_Befund()
    {
        var a = Aus(Befund("PRG-008", Schwere.Tief), Befund("PRG-010", Schwere.Hoch), Befund("PRG-013", Schwere.Hoch), Befund("DEF-007", Schwere.Hoch, aufwand: Aufwand.Klein), Befund("AD-007", Schwere.Hoch, aufwand: Aufwand.Gross), Befund("DEF-002", Schwere.Mittel));
        Assert.Equal(["PRG-010", "DEF-007", "AD-007"], Aufgaben.Vorschlag(a));
    }

    [Fact]
    public void Vorschlag_fuellt_mit_weiteren_Befunden_auf()
    {
        Assert.Equal(["PRG-010", "PRG-013", "PRG-014"], Aufgaben.Vorschlag(Aus(Befund("PRG-014", Schwere.Hoch), Befund("PRG-010", Schwere.Hoch), Befund("PRG-013", Schwere.Hoch), Befund("PRG-018", Schwere.Hoch))));
        Assert.Equal(["PRG-010", "DEF-007", "PRG-013"], Aufgaben.Vorschlag(Aus(Befund("PRG-010", Schwere.Hoch), Befund("PRG-013", Schwere.Hoch), Befund("DEF-007", Schwere.Hoch))));
        Assert.Empty(Aufgaben.Vorschlag([]));
    }

    [Fact]
    public void Nur_Server_bekommen_eigene_Schritte()
    {
        static Befund Server(string id) { var b = Befund(id, Schwere.Hoch); return b with { Ergebnis = b.Ergebnis with { Regel = b.Ergebnis.Regel with { GiltFuer = ["server"] } } }; }
        foreach (var (worker, server) in new[] { ("EVT-041", "EVT-141"), ("EVT-025", "EVT-125") })
        {
            Assert.DoesNotContain(Assert.Single(Aus(Server(server))).Schritte, s => s.Contains("Image"));
            Assert.Contains(Assert.Single(Aus(Server(server), Befund(worker, Schwere.Hoch))).Schritte, s => s.Contains("Image"));
        }
    }

    [Fact]
    public void Nur_offene_Abweichungen_zaehlen()
    {
        Befund[] alle = [Befund("DEF-007", Schwere.Hoch, akzeptiert: true), Befund("DEF-002", Schwere.Mittel, Status.NichtPruefbar), Befund("DEF-011", Schwere.Mittel, Status.Erfuellt), Befund("DEF-012", Schwere.Mittel), Befund("DEF-001", Schwere.Hoch)];
        Assert.Equal(["DEF-001", "DEF-012"], Aus(alle).SelectMany(a => a.RegelIds));
        Assert.Empty(Aus());
    }

    [Fact]
    public void Ohne_Zuordnung_wird_der_Befund_selbst_zur_Aufgabe()
    {
        var a = Assert.Single(Aus(Befund("XYZ-001", Schwere.Mittel, aufwand: Aufwand.Klein)));
        Assert.Equal(("XYZ-001", "Titel XYZ-001", Aufwand.Klein), (a.Id, a.Titel, a.Aufwand));
        Assert.Empty(a.Schritte);
    }

    [Fact]
    public void Aufwand_ist_der_hoechste_und_bei_Ereignissen_jener_der_Liste()
    {
        Assert.Equal(Aufwand.Gross, Assert.Single(Aus(Befund("DEF-003", Schwere.Hoch, aufwand: Aufwand.Klein), Befund("DEF-004", Schwere.Hoch, aufwand: Aufwand.Gross))).Aufwand);
        Assert.Equal(Aufwand.Klein, Assert.Single(Aus(Befund("EVT-023", Schwere.Mittel))).Aufwand);
        Assert.Null(Assert.Single(Aus(Befund("XYZ-001", Schwere.Mittel))).Aufwand);
    }

    [Fact]
    public void Reihenfolge_nach_Schwere_dringenden_Befunden_Aufwand_und_Anzahl()
    {
        var a = Aus(Befund("EVT-023", Schwere.Mittel), Befund("DEF-002", Schwere.Mittel, aufwand: Aufwand.Klein), Befund("DEF-011", Schwere.Mittel, aufwand: Aufwand.Klein), // beide klein, zwei Befunde vor einem
            Befund("DEF-007", Schwere.Hoch, aufwand: Aufwand.Klein), Befund("AD-007", Schwere.Hoch, aufwand: Aufwand.Gross), Befund("XYZ-001", Schwere.Hoch),
            Befund("PRG-010", Schwere.Hoch, aufwand: Aufwand.Mittel), Befund("PRG-013", Schwere.Hoch, aufwand: Aufwand.Mittel));
        Assert.Equal(["programme", "manipulationsschutz", "XYZ-001", "ad-delegierung", "defender-einstellungen", "dienste"], a.Select(x => x.Id));
    }
}
