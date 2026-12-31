using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

public sealed class PrueferTests
{
    private const string Pfad = "defender/Einstellungen/Wert";

    private static Regel RegelMit(Vergleich v, params string[] soll) => new("DEF-001", "Titel", "defender", ["citrix-worker"],
        new([Pfad], v, soll), [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false);

    private static SystemDaten Daten(string json, string status = Bereichsstand.Gelesen, string grund = "", params string[] nichtLesbar) =>
        new("CTX-W001", "Worker",
            new Dictionary<string, Bereichsstand> { ["defender"] = new(status, grund, nichtLesbar) },
            new Dictionary<string, JsonElement> { ["defender"] = JsonDocument.Parse(json).RootElement });

    private static SystemDaten DatenMit(string wert) => Daten($$"""{ "Einstellungen": { "Wert": {{wert}} } }""");

    private const string Leer = """{ "Einstellungen": {} }""";

    [Theory]
    [InlineData(Vergleich.Gleich, "1", "1", Status.Erfuellt)]
    [InlineData(Vergleich.Gleich, "\"01\"", "1", Status.Erfuellt)]
    [InlineData(Vergleich.Gleich, "1.0", "1", Status.Erfuellt)]
    [InlineData(Vergleich.Gleich, "true", "True", Status.Erfuellt)]
    [InlineData(Vergleich.Gleich, "\"\"", "1", Status.Abweichend)]
    [InlineData(Vergleich.Gleich, "0", "1", Status.Abweichend)]
    [InlineData(Vergleich.Gleich, "[\"1\"]", "1", Status.Erfuellt)]
    [InlineData(Vergleich.Gleich, "[1,2]", "1", Status.NichtPruefbar)]
    [InlineData(Vergleich.Mindestens, "\"2.9.10\"", "2.9.9", Status.Erfuellt)]
    [InlineData(Vergleich.Mindestens, "\"2.9\"", "2.9.0", Status.Erfuellt)]
    [InlineData(Vergleich.Mindestens, "\"2.9\"", "2.9.1", Status.Abweichend)]
    [InlineData(Vergleich.Mindestens, "\"26200.10005\"", "26200.9999", Status.Erfuellt)]
    [InlineData(Vergleich.Mindestens, "\"unbekannt\"", "2.9", Status.NichtPruefbar)]
    [InlineData(Vergleich.Mindestens, "-1", "0", Status.Abweichend)]
    [InlineData(Vergleich.Hoechstens, "200", "180", Status.Abweichend)]
    [InlineData(Vergleich.Hoechstens, "180", "180", Status.Erfuellt)]
    [InlineData(Vergleich.Enthaelt, "[\".vhd\",\".VHDX\"]", ".vhdx", Status.Erfuellt)]
    [InlineData(Vergleich.Enthaelt, "\".vhdx\"", ".vhdx", Status.Erfuellt)]
    [InlineData(Vergleich.Enthaelt, "[]", ".vhdx", Status.Abweichend)]
    [InlineData(Vergleich.Enthaelt, "[\".vhdx.lock\"]", ".vhdx", Status.Abweichend)]
    [InlineData(Vergleich.Fehlt, "[\"C:\\\\\"]", "C:\\", Status.Abweichend)]
    [InlineData(Vergleich.Fehlt, "[\"D:\\\\\"]", "C:\\", Status.Erfuellt)]
    [InlineData(Vergleich.Anzahl, "\"einer\"", "<=2", Status.Erfuellt)]
    [InlineData(Vergleich.Anzahl, "[1,2,3]", "<=2", Status.Abweichend)]
    [InlineData(Vergleich.Anzahl, "[1,2]", "2", Status.Erfuellt)]
    [InlineData(Vergleich.Anzahl, "[]", ">=1", Status.Abweichend)]
    public void Vergleiche(Vergleich v, string json, string soll, Status erwartet) =>
        Assert.Equal(erwartet, Pruefer.Pruefe(RegelMit(v, soll), DatenMit(json)).Status);

    [Fact]
    public void Bei_gleich_genuegt_einer_von_mehreren_Sollwerten() =>
        Assert.Equal(Status.Erfuellt, Pruefer.Pruefe(RegelMit(Vergleich.Gleich, "1", "2"), DatenMit("2")).Status);

    /// <summary>In einer langen Liste von Ausschlüssen muss der Befund den heiklen nennen.</summary>
    [Fact]
    public void Bei_fehlt_nennt_der_Befund_nur_die_Treffer() =>
        Assert.Equal(new Einzelergebnis("CTX-W001", Status.Abweichend, "cmd.exe, java.exe", ""),
            Pruefer.Pruefe(RegelMit(Vergleich.Fehlt, "java.exe", "cmd.exe"), DatenMit("[\"cmd.exe\",\"beispiel.exe\",\"java.exe\"]")));

    [Fact]
    public void Bei_enthaelt_braucht_es_alle_Sollwerte()
    {
        var e = Pruefer.Pruefe(RegelMit(Vergleich.Enthaelt, ".vhd", ".vhdx"), DatenMit("[\".vhd\"]"));
        Assert.Equal(new Einzelergebnis("CTX-W001", Status.Abweichend, ".vhd", ""), e);
    }

    [Fact]
    public void Fehlt_ohne_Sollwert_erlaubt_keinen_Wert() =>
        Assert.Equal(Status.Abweichend, Pruefer.Pruefe(RegelMit(Vergleich.Fehlt), DatenMit("0")).Status);

    // Reihenfolge der Entscheidung

    [Fact]
    public void Nicht_gelesener_Bereich_ist_nicht_pruefbar()
    {
        var e = Pruefer.Pruefe(RegelMit(Vergleich.Gleich, "1"),
            Daten("""{ "Einstellungen": { "Wert": 1 } }""", Bereichsstand.NichtGelesen, "Modul fehlt"));
        Assert.Equal((Status.NichtPruefbar, "Modul fehlt"), (e.Status, e.Grund));
    }

    [Fact]
    public void Unbekannter_Bereich_ist_nicht_pruefbar()
    {
        var leer = new SystemDaten("CTX-W001", "Worker", new Dictionary<string, Bereichsstand>(), new Dictionary<string, JsonElement>());
        var e = Pruefer.Pruefe(RegelMit(Vergleich.Gleich, "1"), leer);
        Assert.Equal((Status.NichtPruefbar, "Bereich defender wurde nicht gelesen"), (e.Status, e.Grund));
    }

    [Theory]
    [InlineData("\"Server\"", Status.Erfuellt)]
    [InlineData("\"Client\"", Status.NichtAnwendbar)]
    public void Nur_wenn_entscheidet_ueber_anwendbar(string art, Status erwartet)
    {
        var regel = RegelMit(Vergleich.Gleich, "1") with { NurWenn = [new(["defender/Art"], Vergleich.Gleich, ["Server"])] };
        Assert.Equal(erwartet, Pruefer.Pruefe(regel, Daten($$"""{ "Art": {{art}}, "Einstellungen": { "Wert": 1 } }""")).Status);
    }

    [Fact]
    public void Unklares_nur_wenn_ist_nicht_pruefbar()
    {
        var regel = RegelMit(Vergleich.Gleich, "1") with { NurWenn = [new(["defender/Art"], Vergleich.Gleich, ["Server"])] };
        Assert.Equal(Status.NichtPruefbar, Pruefer.Pruefe(regel, DatenMit("1")).Status);
    }

    [Theory]
    [InlineData("1", "1", Status.Erfuellt)]
    [InlineData("1", "0", Status.NichtAnwendbar)]
    [InlineData("0", "1", Status.NichtAnwendbar)]
    [InlineData("null", "0", Status.NichtAnwendbar)] // Trifft eine sicher nicht zu, ist die andere egal
    [InlineData("null", "1", Status.NichtPruefbar)]
    [InlineData("1", "null", Status.NichtPruefbar)]
    public void Mehrere_Voraussetzungen_gelten_alle(string a, string b, Status erwartet)
    {
        var regel = RegelMit(Vergleich.Gleich, "1") with { NurWenn = [new(["defender/A"], Vergleich.Gleich, ["1"]), new(["defender/B"], Vergleich.Gleich, ["1"])] };
        Assert.Equal(erwartet, Pruefer.Pruefe(regel, Daten($$"""{ "A": {{a}}, "B": {{b}}, "Einstellungen": { "Wert": 1 } }""")).Status);
    }

    [Theory]
    [InlineData(Vergleich.Enthaelt)]
    [InlineData(Vergleich.Fehlt)]
    public void Verborgene_Ausschluesse_sind_nicht_pruefbar(Vergleich v)
    {
        var e = Pruefer.Pruefe(RegelMit(v, ".vhdx") with { Standardwert = "" },
            Daten(Leer, Bereichsstand.Teilweise, "Administratorrechte fehlen", "Einstellungen/WERT"));
        Assert.Equal((Status.NichtPruefbar, "Einstellung war nicht lesbar. Administratorrechte fehlen"), (e.Status, e.Grund));
    }

    [Fact]
    public void Von_mehreren_Gruenden_steht_nur_der_passende() =>
        Assert.Equal("Einstellung war nicht lesbar. Zweiter Grund", Pruefer.Pruefe(RegelMit(Vergleich.Fehlt),
            Daten("{}", Bereichsstand.Teilweise, "Erster Grund. Zweiter Grund", "Zustand", "Einstellungen/Wert")).Grund);

    [Fact]
    public void Verborgener_uebergeordneter_Schluessel_gilt_auch_fuer_seine_Werte() =>
        Assert.Equal("Einstellung war nicht lesbar. Kein Zugriff", Pruefer.Pruefe(RegelMit(Vergleich.Fehlt),
            Daten("{}", Bereichsstand.Teilweise, "Kein Zugriff", "Einstellungen")).Grund);

    [Fact]
    public void Luecke_in_teilweise_gelesenem_Bereich_ist_nicht_pruefbar()
    {
        var e = Pruefer.Pruefe(RegelMit(Vergleich.Fehlt), Daten(Leer, Bereichsstand.Teilweise, "3 Schlüssel nicht lesbar"));
        Assert.Equal((Status.NichtPruefbar, "3 Schlüssel nicht lesbar"), (e.Status, e.Grund));
    }

    [Fact]
    public void Nicht_gesetzt_erfuellt_die_Regel_fehlt()
    {
        var e = Pruefer.Pruefe(RegelMit(Vergleich.Fehlt), Daten(Leer));
        Assert.Equal((Status.Erfuellt, "nicht gesetzt"), (e.Status, e.Gelesen));
    }

    [Theory]
    [InlineData("1", Status.Erfuellt)]
    [InlineData("0", Status.Abweichend)]
    public void Standardwert_gilt_wenn_nichts_gesetzt_ist(string standard, Status erwartet)
    {
        var e = Pruefer.Pruefe(RegelMit(Vergleich.Gleich, "1") with { Standardwert = standard }, Daten(Leer));
        Assert.Equal((erwartet, $"nicht gesetzt, Standard {standard}"), (e.Status, e.Gelesen));
    }

    [Theory]
    [InlineData(Leer)]
    [InlineData("""{ "Einstellungen": { "Wert": null } }""")]
    [InlineData("{}")]
    public void Ohne_Standardwert_wird_nicht_geraten(string json)
    {
        var e = Pruefer.Pruefe(RegelMit(Vergleich.Gleich, "1"), Daten(json));
        Assert.Equal((Status.NichtPruefbar, "Einstellung ist nicht gesetzt"), (e.Status, e.Grund));
    }

    [Fact]
    public void Erster_vorhandener_Pfad_zaehlt()
    {
        var regel = RegelMit(Vergleich.Gleich, "1") with { Pruefung = new(["defender/Richtlinie/Wert", Pfad], Vergleich.Gleich, ["1"]) };
        Assert.Equal(Status.Erfuellt, Pruefer.Pruefe(regel, DatenMit("1")).Status);
        Assert.Equal(Status.Abweichend, Pruefer.Pruefe(regel,
            Daten("""{ "Richtlinie": { "Wert": 0 }, "Einstellungen": { "Wert": 1 } }""")).Status);
    }

    [Fact]
    public void Verborgener_Vorrang_verhindert_eine_Aussage()
    {
        // Die Richtlinie ginge vor, war aber nicht lesbar: Der zweite Pfad allein genügt nicht.
        var regel = RegelMit(Vergleich.Gleich, "1") with { Pruefung = new(["defender/Richtlinie/Wert", Pfad], Vergleich.Gleich, ["1"]) };
        var e = Pruefer.Pruefe(regel, Daten("""{ "Einstellungen": { "Wert": 1 } }""", Bereichsstand.Teilweise, "", "Richtlinie/Wert"));
        Assert.Equal(Status.NichtPruefbar, e.Status);
    }

    [Fact]
    public void Registry_Schluessel_ist_ein_Schritt_und_Gross_Klein_zaehlt_nicht()
    {
        var regel = RegelMit(Vergleich.Gleich, "1") with
        { Bereich = "fslogix", Pruefung = new([@"fslogix/hklm\software\fslogix\profiles/enabled"], Vergleich.Gleich, ["1"]) };
        var daten = new SystemDaten("CTX-W001", "Worker",
            new Dictionary<string, Bereichsstand> { ["fslogix"] = new(Bereichsstand.Gelesen, "", []) },
            new Dictionary<string, JsonElement>
            { ["fslogix"] = JsonDocument.Parse("""{ "HKLM\\SOFTWARE\\FSLogix\\Profiles": { "Enabled": 1 } }""").RootElement });
        Assert.Equal(Status.Erfuellt, Pruefer.Pruefe(regel, daten).Status);
    }

    [Fact]
    public void Verschachtelter_Wert_ist_nicht_vergleichbar()
    {
        var e = Pruefer.Pruefe(RegelMit(Vergleich.Gleich, "1"), DatenMit("""{ "A": 1 }"""));
        Assert.Equal((Status.NichtPruefbar, "Wert ist nicht vergleichbar"), (e.Status, e.Grund));
    }

    private static Einzelergebnis MitNamen(string wert) => Pruefer.Pruefe(
        RegelMit(Vergleich.Gleich, "0") with { Einzelheiten = "defender/Einstellungen/Namen" }, Daten($$"""{ "Einstellungen": {{wert}} }"""));

    [Fact]
    public void Abweichung_nennt_die_Konten()
    {
        var e = MitNamen("""{ "Wert": 2, "Namen": ["a.muster", "b.muster"] }""");
        Assert.Equal(Status.Abweichend, e.Status);
        Assert.Equal(["a.muster", "b.muster"], e.Einzelheiten!);
    }

    [Fact]
    public void Erfuellte_Regel_ohne_Liste_bleibt_ohne_Einzelheiten()
    {
        Assert.Null(MitNamen("""{ "Wert": 0, "Namen": [] }""").Einzelheiten);
        Assert.Null(MitNamen("""{ "Wert": 0 }""").Einzelheiten);
    }

    /// <summary>PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert.</summary>
    [Fact]
    public void Einzelner_Name_ohne_Klammern_gilt_als_Liste() =>
        Assert.Equal(["a.muster"], MitNamen("""{ "Wert": 1, "Namen": "a.muster" }""").Einzelheiten!);

    [Fact]
    public void Offen_im_Wert_heisst_nicht_pruefbar_mit_Grund()
    {
        var e = Pruefer.Pruefe(RegelMit(Vergleich.Gleich, "Ja"), DatenMit("""{ "Offen": "Richtlinie gilt nur für einzelne Orte" }"""));
        Assert.Equal((Status.NichtPruefbar, "", "Richtlinie gilt nur für einzelne Orte"), (e.Status, e.Gelesen, e.Grund));
    }
}
