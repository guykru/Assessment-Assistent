using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;
using static AssessmentAssistent.Tests.AufgabenTests;

namespace AssessmentAssistent.Tests;

public sealed class GruendeTests
{
    private static SystemDaten System(string name, string modus = "Worker", params string[] bereiche) =>
        new(name, modus, (bereiche.Length == 0 ? ["defender"] : bereiche).ToDictionary(b => b, _ => new Bereichsstand("gelesen", "", [])), new Dictionary<string, JsonElement>());

    private static Befund Offen(string id, string bereich, params (string System, string Grund)[] einzeln) =>
        Befund(id, Schwere.Hoch, Status.NichtPruefbar, bereich: bereich, einzeln: [.. einzeln.Select(e => new Einzelergebnis(e.System, Status.NichtPruefbar, "", e.Grund))]);

    [Theory]
    [InlineData("Entra ID ist nicht gelesen", "entra", Grundart.EntraFehlt)]
    [InlineData("Bereich mandant wurde nicht gelesen", "entra", Grundart.EntraFehlt)]
    [InlineData("Kein Verwaltungsserver gelesen", "ad", Grundart.VerzeichnisFehlt)]
    [InlineData("Bereich ad wurde nicht gelesen", "ad", Grundart.VerzeichnisFehlt)]
    [InlineData("Kein Worker gelesen", "defender", Grundart.WorkerFehlt)]
    [InlineData("FSLogix nicht installiert", "fslogix", Grundart.FslogixFehlt)]
    [InlineData("Voraussetzung nicht prüfbar: FSLogix nicht installiert", "version", Grundart.FslogixFehlt)]
    [InlineData("Abgebrochen", "defender", Grundart.Abgebrochen)]
    [InlineData("Mit diesem Sammler nicht gelesen", "programm", Grundart.AlterSammler)]
    [InlineData("Application Error 1000 wurde nicht gelesen", "ereignis", Grundart.AlterSammler)]
    [InlineData("Keine Sicherheitsliste geladen", "programm", Grundart.ListeFehlt)]
    [InlineData("Die Zustimmung zum Recht «Policy.Read.All» fehlt", "entra", Grundart.Zustimmung)]
    [InlineData("Voraussetzung nicht prüfbar: Einstellung war nicht lesbar. Die Zustimmung zum Recht «Policy.Read.All» fehlt", "entra", Grundart.Zustimmung)]
    [InlineData("System nicht erreichbar: Name, Netz oder Firewall prüfen", "defender", Grundart.NichtErreichbar)]
    [InlineData("Einstellung war nicht lesbar. Ausschlüsse fehlen: Administratorrechte nötig oder per Richtlinie verborgen", "defender", Grundart.Rechte)]
    [InlineData("Zugriff verweigert, Recht fehlt", "defender", Grundart.Rechte)]
    [InlineData("Einträge nicht lesbar, vermutlich fehlt ein Recht", "ereignis", Grundart.Rechte)]
    [InlineData("zu wenig gelesen: 3 von 14 Tagen", "ereignis", Grundart.ProtokollKurz)]
    [InlineData("zu wenig gelesen: Protokolle nur seit dem letzten Neustart, zusammen 3 statt 7 Tage", "ereignis", Grundart.ProtokollSeitStart)]
    [InlineData("Zugriff verweigert, Administratorrechte auf diesem System fehlen", "defender", Grundart.RechteZiel)]
    [InlineData("Antwortet nicht: ausgeschaltet, oder die Firewall lässt WinRM nicht zu", "ereignis", Grundart.NichtErreichbar)]
    [InlineData("Name nicht gefunden", "version", Grundart.NichtErreichbar)]
    [InlineData("Anmeldung nicht möglich: Das System gehört nicht zur Domäne, oder Kerberos kennt diesen Namen nicht", "defender", Grundart.AnmeldungZiel)]
    [InlineData("WinRM antwortet nicht: Das System ist eingeschaltet, Port 5985 ist aber zu", "defender", Grundart.WinrmZu)]
    [InlineData("System antwortet gar nicht: ausgeschaltet, oder die Firewall sperrt alles", "version", Grundart.KeineAntwort)]
    [InlineData("Verbindung nicht möglich oder abgebrochen (PSSessionStateBroken)", "defender", Grundart.NichtErreichbar)]
    [InlineData("Nach 15 Minuten abgebrochen", "defender", Grundart.Abgebrochen)]
    [InlineData("Einstellung ist nicht gesetzt", "defender", Grundart.NichtGesetzt)]
    [InlineData("Voraussetzung nicht prüfbar: Einstellung ist nicht gesetzt", "version", Grundart.NichtGesetzt)]
    // Ohne sicheren Schritt bleibt der Text stehen
    [InlineData("Zugriff verweigert, Rolle oder Lizenz fehlt", "entra", Grundart.Weitere)]
    [InlineData("Zugriff verweigert, Recht fehlt", "ad", Grundart.Weitere)]
    [InlineData("Die Anmeldung bei Microsoft wurde abgebrochen oder ist gescheitert. Verlangte das Fenster eine Genehmigung, fehlt die Zustimmung des Administrators", "entra", Grundart.Weitere)]
    [InlineData("Bereich defender wurde nicht gelesen", "defender", Grundart.Weitere)]
    [InlineData("Bereich ereignis wurde nicht gelesen", "ereignis", Grundart.Weitere)]
    [InlineData("Einstellung war nicht lesbar", "defender", Grundart.Weitere)]
    [InlineData("Wert ist nicht vergleichbar", "defender", Grundart.Weitere)]
    [InlineData("Vielleicht harmlos, Angaben zu Windows wurden nicht gelesen", "ereignis", Grundart.Weitere)]
    [InlineData("Durch Constrained Language Mode blockiert", "defender", Grundart.Weitere)]
    [InlineData("Die Sicherheitsliste nennt dieses Produkt nicht", "programm", Grundart.Weitere)]
    [InlineData("", "defender", Grundart.Weitere)]
    public void Texte_von_Sammler_und_App_sind_eingeordnet(string text, string bereich, Grundart art) => Assert.Equal(art, Gruende.Einordnen(text, bereich));

    /// <summary>Die Einordnung lebt von diesen Texten. Ändert sie jemand im Sammler, fällt es hier auf.</summary>
    [Theory]
    [InlineData("'FSLogix nicht installiert'")]
    [InlineData("'Zugriff verweigert, Administratorrechte auf diesem System fehlen'")]
    [InlineData("'Antwortet nicht: ")]
    [InlineData("'WinRM antwortet nicht: ")]
    [InlineData("'System antwortet gar nicht: ")]
    [InlineData("'Name nicht gefunden'")]
    [InlineData("'Anmeldung nicht möglich: ")]
    [InlineData("\"Verbindung nicht möglich oder abgebrochen (")]
    [InlineData(" Minuten abgebrochen")]
    [InlineData("'Abgebrochen'")]
    [InlineData("'System nicht erreichbar: ")]
    [InlineData("Administratorrechte nötig oder per Richtlinie verborgen")]
    [InlineData("'Zugriff verweigert, Recht fehlt'")]
    [InlineData("vermutlich fehlt ein Recht'")]
    [InlineData("Die Zustimmung zum Recht «$Recht» fehlt")]
    public void Der_Sammler_schreibt_diese_Texte(string text)
    {
        var ordner = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(ordner, "sammler", "Sammler.ps1"))) ordner = Path.GetDirectoryName(ordner)!;
        Assert.Contains(text, File.ReadAllText(Path.Combine(ordner, "sammler", "Sammler.ps1")));
    }

    [Fact]
    public void Jede_Regel_zaehlt_genau_einmal_beim_haeufigsten_Grund()
    {
        Befund[] alle = [Offen("DEF-003", "defender", ("W1", "Zugriff verweigert, Recht fehlt"), ("W2", "Zugriff verweigert, Recht fehlt"), ("W3", "Zugriff verweigert, Recht fehlt"), ("W4", "Abgebrochen")),
            Offen("DEF-004", "defender", ("W4", "Abgebrochen"), ("W1", "Zugriff verweigert, Recht fehlt")), // Gleichstand: Rechte steht vor Abgebrochen
            Offen("ENT-001", "entra"), Offen("DEF-005", "defender", ("W1", "Etwas Neues")), Befund("DEF-001", Schwere.Hoch)];
        var gruppen = Gruende.Aus(alle, [System("W1"), System("W2"), System("W3"), System("W4")]);
        Assert.Equal(4, gruppen.Sum(g => g.RegelIds.Count));
        Assert.Equal((Grundart.Rechte, 2, "W1, W2, W3"), (gruppen[0].Art, gruppen[0].RegelIds.Count, string.Join(", ", gruppen[0].Systeme)));
        Assert.Contains(gruppen, g => g is { Art: Grundart.Weitere, Titel: "Etwas Neues", Schritt: "", Ziel: Grundziel.Keines });
        Assert.All(gruppen.Where(g => g.Art != Grundart.Weitere), g => Assert.NotEmpty(g.Schritt));
        Assert.Equal(Grundart.Weitere, gruppen[^1].Art);
    }

    [Theory]
    [InlineData(4, "FSLogix ist auf keinem Worker installiert")]
    [InlineData(1, "FSLogix ist auf 1 von 4 Workern nicht installiert")]
    public void FSLogix_nennt_die_Zahl_der_Worker(int ohne, string titel)
    {
        var g = Assert.Single(Gruende.Aus([Offen("FSL-001", "fslogix", [.. Enumerable.Range(1, ohne).Select(i => ($"W{i}", "FSLogix nicht installiert"))])], [.. Enumerable.Range(1, 4).Select(i => System($"W{i}")), System("W5", "Worker", "ereignis")]));
        Assert.Equal((titel, Grundziel.Keines), (g.Titel, g.Ziel));
    }

    [Fact]
    public void Zustimmung_nennt_alle_fehlenden_Rechte()
    {
        var g = Assert.Single(Gruende.Aus([Offen("ENT-001", "entra", ("M", "Die Zustimmung zum Recht «Policy.Read.All» fehlt")), Offen("ENT-006", "entra", ("M", "Die Zustimmung zum Recht «Directory.Read.All» fehlt"))], []));
        Assert.StartsWith("Der Administrator des Kunden stimmt zu: «Directory.Read.All» und «Policy.Read.All».", g.Schritt);
    }

    /// <summary>Bis Sammler 1.9 hatten Server keine Ereignisse. Bei einem Worker sagt der fehlende Bereich nichts über das Alter.</summary>
    [Theory]
    [InlineData("Server", Grundart.AlterSammler)]
    [InlineData("Worker", Grundart.Weitere)]
    public void Server_ohne_Ereignisse_stammt_von_einem_aelteren_Sammler(string modus, Grundart art) =>
        Assert.Equal(art, Assert.Single(Gruende.Aus([Offen("EVT-120", "ereignis", ("S", "Bereich ereignis wurde nicht gelesen"))], [System("S", modus, "version")])).Art);

    [Fact]
    public void Jeder_Grund_ausser_den_weiteren_nennt_einen_Schritt()
    {
        string[] texte = ["Zugriff verweigert, Administratorrechte auf diesem System fehlen", "Name nicht gefunden", "Nach 15 Minuten abgebrochen", "Einstellung ist nicht gesetzt"];
        Assert.All(Gruende.Aus([.. texte.Select((t, i) => Offen($"DEF-{i}", "defender", ("S", t)))], [System("S")]), g => Assert.NotEmpty(g.Schritt));
    }

    /// <summary>Bei Servern nennt der Text nur die Tage. Warten hülfe nicht, wenn das Protokoll mit jedem Start neu beginnt.</summary>
    [Theory]
    [InlineData(true, Grundart.ProtokollSeitStart)]
    [InlineData(false, Grundart.ProtokollKurz)]
    public void Protokoll_seit_dem_Start_gilt_auch_bei_Servern(bool seitStart, Grundart art)
    {
        var daten = JsonSerializer.SerializeToElement(new
        {
            TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00", Protokolle = new[] { new { Name = "System", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-20T08:00:00", TageGelesen = 3.0, SeitStart = seitStart } },
            Quellen = new[] { new { Quelle = "Beispiel", Protokoll = "System", Ids = new[] { 1 }, Gelesen = true, Grund = "" } }, Gruppen = Array.Empty<object>(), Weitere = Array.Empty<object>(),
        });
        var server = System("SRV-1", "Server", "ereignis") with { Daten = new Dictionary<string, JsonElement> { ["ereignis"] = daten } };
        var befund = Offen("EVT-120", "ereignis", ("SRV-1", "zu wenig gelesen: 3 von 14 Tagen"));
        befund = befund with { Ergebnis = befund.Ergebnis with { Regel = befund.Ergebnis.Regel with { Ereignis = new([new("Beispiel", 1)], false, Zaehlweise.Summe, null) } } };
        Assert.Equal(art, Assert.Single(Gruende.Aus([befund], [server])).Art);
    }
}
