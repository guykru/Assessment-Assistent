using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

/// <summary>Regeln VRB-001 bis VRB-006 über denselben Weg wie in der App. Alle Namen und Zahlen sind erfunden.</summary>
public sealed class VerbindungenTests
{
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));

    private static object Port(int port, double? ms) => new { Port = port, Erreichbar = ms is not null, Millisekunden = ms };
    private static object Ziel(string art, string name, params object[] ports) => new { Art = art, Name = name, Standort = (string?)null, Grund = "", Ports = ports };
    private static object Ungeprueft(string art, string name, string grund) => new { Art = art, Name = name, Standort = (string?)null, Grund = grund, Ports = Array.Empty<object>() };
    private static object Dc(string? standort = "Zuerich", double? katalog = 1) => new { Art = "Domaene", Name = "DC01", Standort = standort, Grund = "", Ports = new[] { Port(88, 1), Port(389, 1), Port(3268, katalog) } };

    private static string Daten(object[] ziele, bool domaene = true, string? standort = "Zuerich") =>
        JsonSerializer.Serialize(new { verbindung = new { GelesenAm = "2027-01-04T09:12:00", InDomaene = domaene, Standort = standort, Ziele = ziele } });

    private static Einzelergebnis Pruefe(int regel, object[] ziele, Bereichsstand? stand = null, bool domaene = true, string? standort = "Zuerich") =>
        Assert.Single(Bewerter.Bewerte(Satz, [Worker("CTX-W001", Daten(ziele, domaene, standort), stand is null ? [] : [("verbindung", stand)])], new()).Single(e => e.Regel.Id == $"VRB-{regel:000}").Einzeln);

    [Fact]
    public void Alles_erreichbar_ergibt_keinen_Befund()
    {
        object[] ziele = [Ziel("Controller", "DDC01", Port(80, 1.2)), Ziel("Controller", "DDC02", Port(80, 1.4)), Dc(), Ziel("Profil", "FILES01", Port(445, 0.8))];
        Assert.All(Enumerable.Range(1, 6), n => Assert.Equal(Status.Erfuellt, Pruefe(n, ziele).Status));
    }

    [Fact]
    public void Kein_Controller_erreichbar_ist_ein_einziger_Befund()
    {
        object[] ziele = [Ziel("Controller", "DDC01", Port(80, null)), Ziel("Controller", "DDC02", Port(80, null))];
        var e = Pruefe(1, ziele);
        Assert.Equal((Status.Abweichend, "0"), (e.Status, e.Gelesen));
        Assert.Equal(["DDC01, Port 80", "DDC02, Port 80"], e.Einzelheiten);
        Assert.Equal(Status.NichtAnwendbar, Pruefe(2, ziele).Status);
    }

    [Fact]
    public void Ein_Domaenencontroller_ohne_Namen_im_DNS_ist_nicht_erreichbar()
    {
        var e = Pruefe(3, [Ziel("Controller", "DDC01", Port(80, 1.2)), Ungeprueft("Domaene", "DC01", "Name nicht gefunden")]);
        Assert.Equal((Status.Abweichend, "1"), (e.Status, e.Gelesen));
        Assert.Equal(["DC01, Name nicht gefunden"], e.Einzelheiten);
    }

    [Fact]
    public void Einer_von_zwei_Controllern()
    {
        object[] ziele = [Ziel("Controller", "DDC01", Port(80, 1)), Ziel("Controller", "DDC02", Port(80, null))];
        Assert.Equal(Status.Erfuellt, Pruefe(1, ziele).Status);
        var e = Pruefe(2, ziele);
        Assert.Equal((Status.Abweichend, "1"), (e.Status, e.Gelesen));
        Assert.Equal(["DDC02, Port 80"], e.Einzelheiten);
    }

    [Fact]
    public void Ein_nicht_geprueftes_Ziel_ist_eine_Luecke_und_kein_Befund()
    {
        var offen = Ungeprueft("Controller", "DDC02", "Zeigt auf eine Adresse im Internet und wird nicht geprüft");
        object[] ziele = [Ziel("Controller", "DDC01", Port(80, 1)), offen];
        Assert.Equal(Status.Erfuellt, Pruefe(1, ziele).Status);
        var e = Pruefe(2, ziele);
        Assert.Equal((Status.NichtPruefbar, "DDC02: Zeigt auf eine Adresse im Internet und wird nicht geprüft"), (e.Status, e.Grund));
        Assert.Equal(Status.Abweichend, Pruefe(2, [.. ziele, Ziel("Controller", "DDC03", Port(80, null))]).Status);
        Assert.Equal(Status.NichtPruefbar, Pruefe(1, [Ziel("Controller", "DDC01", Port(80, null)), offen]).Status); // Der zweite ist vielleicht erreichbar
    }

    [Fact]
    public void Ein_Name_den_das_DNS_nicht_kennt_ist_nicht_erreichbar_solange_es_andere_Namen_kennt()
    {
        var weg = Ungeprueft("Controller", "DDC09", "Name nicht gefunden");
        var e = Pruefe(2, [Ziel("Controller", "DDC01", Port(80, 1)), weg]);
        Assert.Equal(Status.Abweichend, e.Status);
        Assert.Equal(["DDC09, Name nicht gefunden"], e.Einzelheiten);
        Assert.Equal((Status.NichtPruefbar, "DDC09: Name nicht gefunden"), Pruefe(1, [weg]) is var x ? (x.Status, x.Grund) : default); // Dann fehlt eher das DNS
        Assert.Equal(Status.NichtPruefbar, Pruefe(1, [weg, Ziel("Profil", "10.0.0.7", Port(445, 1))]).Status); // Eine Adresse sagt nichts über das DNS
    }

    [Fact]
    public void Ohne_eingetragene_Controller_gibt_es_keine_Aussage()
    {
        var e = Pruefe(1, [Dc()]);
        Assert.Equal((Status.NichtPruefbar, "Auf dem Worker sind keine Delivery Controller eingetragen"), (e.Status, e.Grund));
        Assert.Equal((Status.NichtPruefbar, "Einstellung war nicht lesbar. Delivery Controller: Zugriff verweigert"),
            Pruefe(1, [Dc()], Teilweise("Delivery Controller: Zugriff verweigert", "Controller")) is var x ? (x.Status, x.Grund) : default);
    }

    [Fact]
    public void Ein_geschlossener_Port_am_Domaenencontroller()
    {
        var e = Pruefe(3, [Dc(katalog: null)]);
        Assert.Equal((Status.Abweichend, "1"), (e.Status, e.Gelesen));
        Assert.Equal(["DC01, Port 3268 (globaler Katalog)"], e.Einzelheiten);
        Assert.Equal(Status.NichtAnwendbar, Pruefe(3, [], domaene: false).Status);
        Assert.Equal(Status.NichtAnwendbar, Pruefe(6, [], domaene: false).Status);
        Assert.Equal(Status.NichtPruefbar, Pruefe(3, [], Teilweise("Domänencontroller: Windows nennt keinen", "Domaene")).Status);
        Assert.Equal((Status.NichtPruefbar, "Der Domänencontroller wurde nicht geprüft"), Pruefe(3, []) is var x ? (x.Status, x.Grund) : default);
    }

    [Fact]
    public void Profilfreigabe_zu()
    {
        var e = Pruefe(4, [Ziel("Profil", "FILES01", Port(445, 1)), Ziel("Profil", "FILES02", Port(445, null))]);
        Assert.Equal((Status.Abweichend, "1"), (e.Status, e.Gelesen));
        Assert.Equal(["FILES02, Port 445"], e.Einzelheiten);
        Assert.Equal((Status.NichtPruefbar, "Die Profilfreigabe ist nicht erreichbar"), Pruefe(5, [Ziel("Profil", "FILES02", Port(445, null))]) is var x ? (x.Status, x.Grund) : default);
        Assert.All([4, 5], n => Assert.Equal(Status.NichtAnwendbar, Pruefe(n, [Dc()]).Status));
        Assert.All([4, 5], n => Assert.Equal(Status.NichtPruefbar, Pruefe(n, [Ungeprueft("Profil", "KONTO.FILE.CORE.WINDOWS.NET", "Zeigt auf eine Adresse im Internet und wird nicht geprüft")]).Status));
    }

    [Theory]
    [InlineData(4.9, "4", Status.Erfuellt)]
    [InlineData(5.0, "5", Status.Abweichend)]
    [InlineData(23.4, "23", Status.Abweichend)]
    public void Profilfreigabe_langsam(double ms, string gelesen, Status status)
    {
        var e = Pruefe(5, [Ziel("Profil", "FILES01", Port(445, 0.8)), Ziel("Profil", "FILES02", Port(445, ms))]);
        Assert.Equal((status, gelesen), (e.Status, e.Gelesen));
        if (status == Status.Abweichend) Assert.Equal(["FILES02, Port 445"], e.Einzelheiten);
    }

    [Fact]
    public void Standort()
    {
        Assert.Equal(Status.Abweichend, Pruefe(6, [Dc("Bern")]).Status);
        Assert.Equal(["DC01, Standort Bern"], Pruefe(6, [Dc("Bern")]).Einzelheiten);
        Assert.Equal(Status.Erfuellt, Pruefe(6, [Dc("ZUERICH")]).Status);
        Assert.Equal((Status.NichtPruefbar, "Windows nennt den Standort nicht"), Pruefe(6, [Dc(null)]) is var x ? (x.Status, x.Grund) : default);
        Assert.Equal(Status.NichtPruefbar, Pruefe(6, [Dc()], standort: null).Status);
    }

    [Fact]
    public void Kaputte_Daten_ergeben_nie_einen_Befund()
    {
        foreach (var ziele in new[] { """ "x" """, "null", """[1, null, { "Art": 5 }, { "Art": "Controller" }, { "Art": "Controller", "Name": "A", "Ports": [{ "Port": "80", "Erreichbar": "nein" }] }]""", """[{ "Art": "Profil", "Name": "B", "Ports": [{ "Port": 445, "Erreichbar": true, "Millisekunden": -3 }] }]""" })
            Assert.All(Bewerter.Bewerte(Satz, [Worker("CTX-W001", $$"""{ "verbindung": { "InDomaene": true, "Ziele": {{ziele}} } }""")], new()).Where(e => e.Regel.Bereich == Verbindungen.Bereich), e => Assert.NotEqual(Status.Abweichend, e.Status));
    }

    [Fact]
    public void Ein_Sammler_von_frueher_ergibt_eine_Luecke_mit_passendem_Grund()
    {
        var e = Bewerter.Bewerte(Satz, [Worker("CTX-W001", Version())], new()).Single(x => x.Regel.Id == "VRB-001");
        Assert.Equal(Status.NichtPruefbar, e.Status);
        Assert.Equal(Grundart.AlterSammler, Gruende.Einordnen(e.Einzeln[0].Grund, "verbindung"));
    }

    [Fact]
    public void Ereignisse_zeigen_nur_die_passende_Verbindung_derselben_Worker()
    {
        Ergebnis Ereignis(string regel, string titel, params string[] mit) => new(Satz.Regeln.Single(r => r.Id == regel), Status.Abweichend, "", "", mit.Length, mit.Length, []) { Vorkommen = [.. mit.Select(m => new Vorkommen(m, "", "", "", 3, 0, null, null, []))] };
        object[] zu = [Ziel("Controller", "DDC01", Port(80, 1)), Ziel("Controller", "DDC02", Port(80, null)), Dc("Bern", null)];
        SystemDaten[] systeme = [Worker("CTX-W001", Daten(zu)), Worker("CTX-W002", Daten([Ziel("Controller", "DDC01", Port(80, 1)), Dc()]))];
        var alle = Verbindungsbezuege.Verbinde([Ereignis("EVT-050", "", "CTX-W001", "CTX-W002"), Ereignis("EVT-031", "", "CTX-W001"), Ereignis("EVT-051", "", "CTX-W002"), .. Bewerter.Bewerte(Satz, systeme, new()).Where(e => e.Regel.Bereich == Verbindungen.Bereich)]).ToDictionary(e => e.Regel.Id);
        Assert.Equal([("VRB-002", "CTX-W001")], alle["EVT-050"].Verbindungsbezug!.Select(h => (h.RegelId, string.Join(",", h.Systeme))));
        Assert.Equal(["VRB-003"], alle["EVT-031"].Verbindungsbezug!.Select(h => h.RegelId));
        Assert.Null(alle["EVT-051"].Verbindungsbezug); // Dort fehlte nichts
        Assert.Equal(["EVT-050"], alle["VRB-002"].ZustandBei!.Select(v => v.RegelId));
        Assert.Null(alle["VRB-006"].ZustandBei);
    }

    [Fact]
    public void Tabelle_zeigt_jeden_Worker_auch_ohne_Messung()
    {
        SystemDaten[] systeme = [Worker("CTX-W002", Version()), Worker("CTX-W001", Daten([Dc("Bern"), Ziel("Profil", "FILES01", Port(445, 28.3)), Ziel("Profil", "FILES02", Port(445, 4.9)), Ziel("Controller", "DDC01", Port(80, null))])), Server("SRV-01", Version())];
        var bild = Verbindungsbild.Berechne(systeme, Bewerter.Bewerte(Satz, systeme, new()));
        Assert.Equal([("CTX-W001", 4, ""), ("CTX-W002", 0, "Mit diesem Sammler nicht gelesen")], bild.Worker.Select(w => (w.System, w.Ziele.Count, w.Grund)));
        Assert.Equal([("DC01", true, "Bern"), ("FILES01", true, ""), ("FILES02", false, ""), ("DDC01", true, "")], bild.Worker[0].Ziele.Select(z => (z.Name, z.Auffaellig, z.AndererStandort)));
        Assert.Equal(new DateTime(2027, 1, 4, 9, 12, 0), bild.Von);
        Assert.False(Verbindungsbild.Berechne(systeme, []).Worker[0].Ziele[1].Auffaellig); // Ohne Bewertung gilt keine Grenze
    }

    [Fact]
    public void Namen_der_Ziele_gehen_nicht_an_die_KI()
    {
        SystemDaten[] systeme = [Worker("CTX-W001", Daten([Ziel("Controller", "DDC01.MUSTER.EXAMPLE", Port(80, 1)), Ziel("Profil", "10.0.0.7", Port(445, 1)), Ziel("Profil", "CTX-W001", Port(445, 1))]))];
        Assert.Equal([new("CTX-W001", true), new("DDC01.MUSTER.EXAMPLE", false)], new Angabenquelle("Muster AG", systeme, Satz, new Dictionary<string, string>()).Namen);
    }
}
