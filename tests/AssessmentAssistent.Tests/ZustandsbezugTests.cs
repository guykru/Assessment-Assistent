using System.Text.Json;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

/// <summary>Hinweis bei Abstürzen: Was am betroffenen System beim Lesen auffällig war. Alle Namen und Zahlen sind erfunden.</summary>
public sealed class ZustandsbezugTests
{
    private const string Absturz = "Application Error", Knapp = "Microsoft-Windows-Resource-Exhaustion-Detector";
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));

    private static SystemDaten System(string name, int frei, int absturz = 0, int knapp = 0, int hoechst = 10, int speicher = 32768, bool zustand = true)
    {
        object Gruppe(string quelle, int id, int anzahl) => new { Quelle = quelle, Id = id, Stufe = "Fehler", Programm = "beispiel.exe", Modul = "beispiel.dll", Code = "0xc0000005", Textklasse = "", Anzahl = anzahl, AnzahlBenutzer = 1,
            Erste = "2027-01-03T08:00:00", Letzte = "2027-01-04T08:00:00", Zeitpunkte = new[] { "2027-01-04T08:00:00" } };
        var ereignis = new
        {
            TageGewaehlt = 14, Bis = "2027-01-04T09:00:00", LetzterStart = "2026-12-20T03:00:00",
            Protokolle = new[] { new { Name = "System", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-01T08:00:00", TageGelesen = 14.0 }, new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-01T08:00:00", TageGelesen = 14.0 } },
            Quellen = Satz.Regeln.Where(r => r.Ereignis is not null).SelectMany(r => r.Ereignis!.Ereignisse).Distinct().Select(e => new { e.Quelle, Protokoll = e.Quelle == Absturz ? "Application" : "System", Ids = new[] { e.Id }, Gelesen = true, Grund = "" }),
            Gruppen = new[] { (Quelle: Absturz, Id: 1000, Anzahl: absturz), (Quelle: Knapp, Id: 2004, Anzahl: knapp) }.Where(g => g.Anzahl > 0).Select(g => Gruppe(g.Quelle, g.Id, g.Anzahl)), Weitere = Array.Empty<object>(),
        };
        var stand = new { GelesenAm = "2027-01-04T09:12:00", Systemlaufwerk = "C:", Laufwerke = new[] { new { Buchstabe = "C:", GroesseMB = 1000, FreiMB = frei * 10 } }, Neustart = new { Aussteht = false }, Uhr = (object?)null,
            Auslagerung = new[] { new { Laufwerk = "C:", Fest = true, GroesseMB = 1000, HoechstMB = hoechst * 10 } }, ArbeitsspeicherMB = speicher };
        return Worker(name, zustand ? JsonSerializer.Serialize(new { ereignis, zustand = stand }) : JsonSerializer.Serialize(new { ereignis }));
    }

    private static Ergebnis Bewerte(string regel, params SystemDaten[] systeme) => Bewerter.Bewerte(Satz, systeme, new()).Single(e => e.Regel.Id == regel);
    private static SystemDaten[] Uebrige(int frei) => [.. Enumerable.Range(4, 5).Select(n => System($"CTX-W00{n}", frei))];

    [Fact]
    public void Absturz_und_volles_Laufwerk_auf_demselben_Worker()
    {
        SystemDaten[] systeme = [System("CTX-W003", 3, absturz: 14, hoechst: 96), .. Uebrige(40)];
        var bezug = Bewerte("EVT-001", systeme).Zustandsbezug!;
        Assert.Equal(["SYS-001", "SYS-005"], bezug.Hinweise.Select(h => h.RegelId));
        Assert.All(bezug.Hinweise, h => Assert.Equal((5, 0), (h.OhneEreignis, h.Auch)));
        Assert.Equal([new Einzelwert("CTX-W003", "3")], bezug.Hinweise[0].Betroffen);
        Assert.Equal([new Einzelwert("CTX-W003", "96")], bezug.Hinweise[1].Betroffen);
        Assert.Equal((new DateTime(2027, 1, 4, 9, 12, 0), 0), (bezug.Von, bezug.Arbeitsspeicher.Count));
        Assert.Equal([new Verweis("EVT-001", "Programm stürzt wiederholt ab")], Bewerte("SYS-001", systeme).ZustandBei!.Select(v => v with { Titel = "Programm stürzt wiederholt ab" }));
    }

    [Fact]
    public void Ohne_Ueberschneidung_kein_Hinweis()
    {
        Assert.Null(Bewerte("EVT-001", [System("CTX-W003", 40, absturz: 14), .. Uebrige(3)]).Zustandsbezug); // voll nur, wo nichts abstürzt
        Assert.Null(Bewerte("SYS-001", [System("CTX-W003", 40, absturz: 14), .. Uebrige(3)]).ZustandBei);
        Assert.Null(Bewerte("EVT-001", System("CTX-W003", 3, absturz: 1), System("CTX-W004", 3)).Zustandsbezug); // unter der Schwelle
        Assert.Null(Bewerte("EVT-024", System("CTX-W003", 3), System("CTX-W004", 3)).Zustandsbezug);
    }

    [Fact]
    public void Sind_alle_voll_sagt_es_der_Vergleich() =>
        Assert.Equal((5, 5), Bewerte("EVT-001", [System("CTX-W003", 3, absturz: 14), .. Uebrige(3)]).Zustandsbezug!.Hinweise[0] is var h ? (h.OhneEreignis, h.Auch) : default);

    [Fact]
    public void Nicht_gelesener_Zustand_zaehlt_nirgends()
    {
        Assert.Null(Bewerte("EVT-001", System("CTX-W003", 3, absturz: 14, zustand: false), System("CTX-W004", 3)).Zustandsbezug);
        Assert.Equal(1, Bewerte("EVT-001", System("CTX-W003", 3, absturz: 14), System("CTX-W004", 40), System("CTX-W005", 40, zustand: false)).Zustandsbezug!.Hinweise[0].OhneEreignis);
    }

    [Fact]
    public void Server_und_Worker_bleiben_getrennt()
    {
        SystemDaten[] systeme = [System("CTX-W003", 3, absturz: 14), System("CTX-W004", 40), System("SRV-APP01", 4, absturz: 14) with { Modus = "Server" }, System("SRV-APP02", 4) with { Modus = "Server" }];
        Assert.Equal(("CTX-W003", 1, 0), Bewerte("EVT-001", systeme).Zustandsbezug!.Hinweise[0] is var w ? (w.Betroffen.Single().System, w.OhneEreignis, w.Auch) : default);
        Assert.Equal(("SRV-APP01", 1, 1), Bewerte("EVT-101", systeme).Zustandsbezug!.Hinweise[0] is var s ? (s.Betroffen.Single().System, s.OhneEreignis, s.Auch) : default);
        Assert.Equal(["EVT-001", "EVT-101"], Bewerte("SYS-001", systeme).ZustandBei!.Select(v => v.RegelId));
    }

    [Fact]
    public void Knapper_Speicher_nennt_verschiedene_Groessen()
    {
        var bezug = Bewerte("EVT-024", System("CTX-W003", 3, knapp: 12, speicher: 16383), System("CTX-W004", 40, speicher: 32767), System("CTX-W005", 40)).Zustandsbezug!;
        Assert.Equal([(16, "CTX-W003"), (32, "CTX-W004,CTX-W005")], bezug.Arbeitsspeicher.Select(g => (g.GB, string.Join(",", g.Systeme))));
        Assert.Empty(Bewerte("EVT-024", System("CTX-W003", 3, knapp: 12), System("CTX-W004", 40)).Zustandsbezug!.Arbeitsspeicher);
    }

    [Fact]
    public void Unterschiede_nennen_nur_den_Arbeitsspeicher()
    {
        var bild = Unterschiede.Berechne([System("CTX-W001", 3, hoechst: 90, speicher: 16384), System("CTX-W002", 40, speicher: 32767), System("CTX-W003", 50)]);
        var u = Assert.Single(bild.Unterschiede);
        Assert.Equal(("Arbeitsspeicher", "32 GB", "16 GB"), (u.Merkmal, u.Meiste!.Text, Assert.Single(u.Andere).Text));
        Assert.Empty(Unterschiede.Berechne([System("CTX-W001", 3), System("CTX-W002", 3)]).Unterschiede);
        // Ein ZIP von früher neben einem neuen ist eine Lücke, kein Unterschied
        var gemischt = Unterschiede.Berechne([System("CTX-W001", 3), System("CTX-W002", 3), Worker("CTX-W003", """{ "version": {} }""")]);
        Assert.Empty(gemischt.Unterschiede);
        Assert.Contains("Arbeitsspeicher, nicht gelesen: CTX-W003", gemischt.NichtVerglichen);
        Assert.Contains("Arbeitsspeicher, Arbeitsspeicher: Zugriff verweigert: CTX-W002", Unterschiede.Berechne([System("CTX-W001", 3), Verdeckt(System("CTX-W002", 3), "ArbeitsspeicherMB", "Arbeitsspeicher: Zugriff verweigert"), System("CTX-W003", 3)]).NichtVerglichen);
        Assert.Empty(Unterschiede.Berechne([System("CTX-W001", 3), Verdeckt(System("CTX-W002", 3), "Uhr", "Uhrzeit: antwortet nicht")]).NichtVerglichen);
    }

    private static SystemDaten Verdeckt(SystemDaten s, string feld, string grund) => s with { Bereiche = new Dictionary<string, Bereichsstand>(s.Bereiche) { ["zustand"] = Teilweise(grund, feld) } };
}
