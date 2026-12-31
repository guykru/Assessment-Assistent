using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

public sealed class BewerterTests
{
    private static Regel Regel(string id = "DEF-001", Schwere schwere = Schwere.Hoch, string ziel = "citrix-worker") =>
        new(id, "Titel", "defender", ziel.Split(' '), new(["defender/Wert"], Vergleich.Gleich, ["1"]), [], null, schwere,
            "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false);

    private static Regelsatz Satz(params Regel[] regeln) => new("1.0", regeln, []);

    private static SystemDaten System(string name, int wert, string modus = "Worker") => new(name, modus,
        new Dictionary<string, Bereichsstand> { ["defender"] = new(Bereichsstand.Gelesen, "", []) },
        new Dictionary<string, JsonElement> { ["defender"] = JsonDocument.Parse($$"""{ "Wert": {{wert}} }""").RootElement });

    private static SystemDaten Ungelesen(string name, string grund = "Modul fehlt") => new(name, "Worker",
        new Dictionary<string, Bereichsstand> { ["defender"] = new(Bereichsstand.NichtGelesen, grund, []) }, new Dictionary<string, JsonElement>());

    private static Ergebnis Eines(Regel regel, params SystemDaten[] systeme) => Assert.Single(Bewerter.Bewerte(Satz(regel), systeme, new()));

    private static Ergebnis Abweichung(string id, Schwere schwere) => new(Regel(id, schwere), Status.Abweichend, "0", "", 1, 1, []);

    [Fact]
    public void Eine_Abweichung_genuegt()
    {
        var e = Eines(Regel(), System("W1", 1), System("W2", 1), System("W3", 0), System("W4", 1), System("W5", 1));
        Assert.Equal((Status.Abweichend, 1, 5), (e.Status, e.Betroffen, e.Geprueft));
        Assert.Equal("0 (1 System), 1 (4 Systeme)", e.Gelesen);
        Assert.Equal(["W1", "W2", "W3", "W4", "W5"], e.Einzeln.Select(x => x.System));
    }

    [Fact]
    public void Luecke_wird_nicht_zu_erfuellt()
    {
        var e = Eines(Regel(), System("W1", 1), System("W2", 1), Ungelesen("W3"));
        Assert.Equal((Status.NichtPruefbar, 0, 2), (e.Status, e.Betroffen, e.Geprueft));
        Assert.Equal("1 System nicht prüfbar: Modul fehlt", e.Grund);
    }

    [Fact]
    public void Luecken_neben_einer_Abweichung_bleiben_sichtbar()
    {
        var e = Eines(Regel(), System("W1", 0), Ungelesen("W3", "Modul fehlt"), Ungelesen("W2", "Kein Zugriff"));
        Assert.Equal((Status.Abweichend, 1, 1), (e.Status, e.Betroffen, e.Geprueft));
        Assert.Equal("2 Systeme nicht prüfbar: Kein Zugriff; Modul fehlt", e.Grund);
    }

    [Fact]
    public void Ueberall_erfuellt()
    {
        var e = Eines(Regel(), System("W1", 1), System("W2", 1));
        Assert.Equal((Status.Erfuellt, "1", "", 0, 2), (e.Status, e.Gelesen, e.Grund, e.Betroffen, e.Geprueft));
    }

    private static SystemDaten NurEreignisse(string name) => new(name, "Worker",
        new Dictionary<string, Bereichsstand> { ["ereignis"] = new(Bereichsstand.Gelesen, "", []) },
        new Dictionary<string, JsonElement> { ["ereignis"] = JsonDocument.Parse("{}").RootElement });

    [Fact]
    public void Nur_fuer_Ereignisse_gelesene_Worker_zaehlen_bei_anderen_Regeln_nicht_mit()
    {
        var e = Eines(Regel(), System("CTX-W001", 1), NurEreignisse("CTX-W002"));
        Assert.Equal((Status.Erfuellt, "", 1), (e.Status, e.Grund, e.Geprueft));
        Assert.Equal(["CTX-W001"], e.Einzeln.Select(x => x.System));
    }

    [Fact]
    public void Fehlt_der_Bereich_auf_allen_Workern_bleibt_die_Regel_nicht_pruefbar()
    {
        var e = Eines(Regel(), NurEreignisse("CTX-W001"), NurEreignisse("CTX-W002"));
        Assert.Equal((Status.NichtPruefbar, "2 Systeme nicht prüfbar: Bereich defender wurde nicht gelesen"), (e.Status, e.Grund));
    }

    [Fact]
    public void Fehlt_der_Bereich_auf_einem_voll_gelesenen_Worker_bleibt_die_Luecke_sichtbar()
    {
        var ohne = new SystemDaten("CTX-W002", "Worker", new Dictionary<string, Bereichsstand> { ["version"] = new(Bereichsstand.Gelesen, "", []), ["ereignis"] = new(Bereichsstand.Gelesen, "", []) }, new Dictionary<string, JsonElement>());
        Assert.Equal(Status.NichtPruefbar, Eines(Regel(), System("CTX-W001", 1), ohne).Status);
    }

    [Fact]
    public void Nicht_anwendbar_nur_wenn_es_fuer_alle_gilt()
    {
        var regel = Regel() with { NurWenn = [new(["defender/Wert"], Vergleich.Gleich, ["1"])] };
        Assert.Equal(Status.NichtAnwendbar, Eines(regel, System("W1", 0), System("W2", 0)).Status);
        Assert.Equal(Status.Erfuellt, Eines(regel, System("W1", 0), System("W2", 1)).Status);
    }

    [Theory]
    [InlineData("citrix-worker", "Kein Worker gelesen")]
    [InlineData("verwaltungsserver", "Kein Verwaltungsserver gelesen")]
    [InlineData("entra-id", "Entra ID ist nicht gelesen")]
    public void Fehlender_Modus(string ziel, string grund)
    {
        var e = Eines(Regel(ziel: ziel));
        Assert.Equal((Status.NichtPruefbar, grund, 0, 0), (e.Status, e.Grund, e.Betroffen, e.Geprueft));
    }

    [Fact]
    public void Nur_Systeme_des_passenden_Modus_zaehlen()
    {
        var e = Eines(Regel(ziel: "verwaltungsserver"), System("W1", 0), System("V1", 1, "Verwaltungsserver"));
        Assert.Equal((Status.Erfuellt, 1), (e.Status, e.Geprueft));
    }

    [Fact]
    public void Worker_und_Server_getrennt()
    {
        var regel = Regel(ziel: "citrix-worker server");
        var e = Eines(regel, System("W1", 1), System("W2", 0), System("FILES01", 0, "Server"), System("MGMT", 0, "Verwaltungsserver"));
        Assert.Equal((Status.Abweichend, 2, 3), (e.Status, e.Betroffen, e.Geprueft));
        Assert.Equal([("FILES01", "Server"), ("W1", "Worker"), ("W2", "Worker")], e.Einzeln.Select(x => (x.System, x.Rolle!)));
        Assert.Contains("\"Rolle\"", JsonSerializer.Serialize(e));
        Assert.DoesNotContain("Rolle", JsonSerializer.Serialize(Eines(regel, System("W1", 0)))); // Ohne Server bleibt das Ergebnis, wie es war
    }

    [Fact]
    public void Regel_nur_fuer_Worker_sieht_keinen_Server() =>
        Assert.Equal((Status.Erfuellt, 1), (Eines(Regel(), System("W1", 1), System("FILES01", 0, "Server")).Status, Eines(Regel(), System("W1", 1), System("FILES01", 0, "Server")).Geprueft));

    [Fact]
    public void Ein_Server_verdeckt_keine_Luecke_bei_den_Workern() =>
        Assert.Equal(Status.NichtPruefbar, Eines(Regel(ziel: "citrix-worker server"), NurEreignisse("CTX-W001"), System("FILES01", 1, "Server")).Status);

    [Fact]
    public void Schutzregeln_gelten_auch_auf_Servern()
    {
        var regel = Regel(ziel: "citrix-worker server") with { Pruefung = new(["asr/abc"], Vergleich.Gleich, ["Blockiert"]) };
        var server = System("FILES01", 0, "Server") with { Daten = new Dictionary<string, JsonElement> { ["defender"] = JsonDocument.Parse("""{ "Einstellungen": { "AttackSurfaceReductionRules_Ids": ["ABC"], "AttackSurfaceReductionRules_Actions": [1] } }""").RootElement } };
        Assert.Equal(Status.Erfuellt, Eines(regel, server).Status);
    }

    [Fact]
    public void Verschiedene_Werte_werden_genannt() =>
        Assert.Equal("0 (1 System), 2 (1 System)", Eines(Regel(), System("W1", 2), System("W2", 0)).Gelesen);

    [Fact]
    public void Reihenfolge_der_Systeme_ist_egal()
    {
        SystemDaten[] systeme = [System("W2", 0), Ungelesen("W3"), System("w1", 1), System("W10", 2)];
        var satz = Satz(Regel(), Regel("DEF-002"));
        Assert.Equal(JsonSerializer.Serialize(Bewerter.Bewerte(satz, systeme, new())),
            JsonSerializer.Serialize(Bewerter.Bewerte(satz, [.. systeme.Reverse()], new())));
    }

    [Fact]
    public void Vorschlag_nach_Schwere_dann_Id()
    {
        Ergebnis[] alle = [Abweichung("A-1", Schwere.Mittel), Abweichung("D-1", Schwere.Hoch), Abweichung("C-1", Schwere.Hoch), Abweichung("B-1", Schwere.Hoch)];
        Assert.Equal(["B-1", "C-1", "D-1"], Bewerter.Vorschlag(alle, new HashSet<string>()).Select(e => e.Regel.Id));
        Assert.Equal(["C-1", "D-1", "A-1"], Bewerter.Vorschlag(alle, new HashSet<string> { "B-1" }).Select(e => e.Regel.Id));
    }

    [Fact]
    public void Nur_Abweichungen_werden_vorgeschlagen()
    {
        Ergebnis[] alle = [Abweichung("A-1", Schwere.Hoch) with { Status = Status.NichtPruefbar }, Abweichung("B-1", Schwere.Tief)];
        Assert.Equal(["B-1"], Bewerter.Vorschlag(alle, new HashSet<string>()).Select(e => e.Regel.Id));
    }

    private static readonly Regel Adregel = Regel("AD-010", ziel: "verwaltungsserver") with
    {
        Bereich = "ad", Pruefung = new(["ad/Anzahl"], Vergleich.Gleich, ["0"]), Einzelheiten = "ad/Namen",
    };

    private static SystemDaten Server(string name, string domaene, string beginn, params string[] konten) => new(name, "Verwaltungsserver",
        new Dictionary<string, Bereichsstand> { ["ad"] = new(Bereichsstand.Gelesen, "", []) },
        new Dictionary<string, JsonElement> { ["ad"] = JsonSerializer.SerializeToElement(new { Domaene = domaene, Anzahl = konten.Length, Namen = konten }) }) { Beginn = beginn };

    [Fact]
    public void Zwei_Server_derselben_Domaene_zaehlen_einmal()
    {
        var e = Eines(Adregel, Server("V1", "muster.example", "2026-12-20T09:00:00", "alt.muster"), Server("V2", "MUSTER.example", "2026-12-21T09:00:00", "neu.muster"));
        Assert.Equal((Status.Abweichend, "1", 1, 1), (e.Status, e.Gelesen, e.Betroffen, e.Geprueft));
        Assert.Equal(["neu.muster"], e.Einzelheiten!);
    }

    [Fact]
    public void Zwei_Domaenen_zaehlen_beide()
    {
        var e = Eines(Adregel, Server("V1", "muster.example", "2026-12-20T09:00:00", "b.muster"), Server("V2", "beispiel.example", "2026-12-21T09:00:00", "a.muster"));
        Assert.Equal((2, 2), (e.Betroffen, e.Geprueft));
        Assert.Equal([@"beispiel.example\a.muster", @"muster.example\b.muster"], e.Einzelheiten!);
    }

    [Fact]
    public void Gleicher_Name_in_zwei_Domaenen_sind_zwei_Konten()
    {
        var e = Eines(Adregel, Server("V1", "a.example", "2026-12-20T09:00:00", "admin", @"STAMM\chef"), Server("V2", "b.example", "2026-12-21T09:00:00", "admin", @"STAMM\chef"));
        // Konten aus einer dritten Domäne tragen deren Namen schon und sind für beide dieselben
        Assert.Equal([@"a.example\admin", @"b.example\admin", @"STAMM\chef"], e.Einzelheiten!);
        Assert.Equal(3, e.EinzelheitenGesamt);
    }

    [Fact]
    public void Server_ohne_Active_Directory_ist_keine_Luecke_neben_einem_mit()
    {
        var ohne = System("V0", 1, "Verwaltungsserver");
        Assert.Equal((Status.Erfuellt, ""), (Eines(Adregel, ohne, Server("V1", "muster.example", "x")).Status, Eines(Adregel, ohne, Server("V1", "muster.example", "x")).Grund));
        Assert.Equal(Status.NichtPruefbar, Eines(Adregel, ohne).Status);
    }

    /// <summary>Der gescheiterte Server kann in einer anderen Domäne stehen.</summary>
    [Fact]
    public void Gescheitertes_Lesen_des_Verzeichnisses_bleibt_sichtbar()
    {
        var gescheitert = new SystemDaten("V0", "Verwaltungsserver", new Dictionary<string, Bereichsstand> { ["ad"] = new(Bereichsstand.NichtGelesen, "Verzeichnis antwortet nicht", []) }, new Dictionary<string, JsonElement>());
        Assert.Equal("1 System nicht prüfbar: Verzeichnis antwortet nicht", Eines(Adregel, gescheitert, Server("V1", "muster.example", "x")).Grund);
    }
}
