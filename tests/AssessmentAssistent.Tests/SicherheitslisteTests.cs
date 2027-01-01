using System.Text;
using AssessmentAssistent.Sicherheit;

namespace AssessmentAssistent.Tests;

public sealed class SicherheitslisteTests
{
    internal static readonly string Listenordner = Path.Combine(AppContext.BaseDirectory, "listen");
    private static readonly IReadOnlyList<Produkt> Eigene = Produkte.Laden(Listenordner);

    private const string Gueltig = """
        {"format":1,"erstellt":"2026-12-30T04:37:00Z","hinweis":"Erfunden","produkte":[{"id":"PRG-009","luecken":[
        {"cve":"CVE-0000-0001","fassungen":[{"bereich":{"von":"1.0","bis":"2.0","bisEingeschlossen":false},"behobenAb":"2.0"}],"ausgenutzt":false,"veroeffentlicht":"2026-05-12","quelle":"https://chromereleases.googleblog.com/x","standDerQuelle":"2026-05-12","cvss":8.8}],
        "offen":[],"neuste":[{"version":"3.0"}]}]}
        """;

    private static Sicherheitsliste Lies(string text) => Sicherheitsliste.Lies(Encoding.UTF8.GetBytes(text), Eigene);

    [Fact]
    public void Gueltige_Liste_wird_gelesen()
    {
        var liste = Lies(Gueltig);
        Assert.Equal(new DateTime(2026, 12, 30, 4, 37, 0, DateTimeKind.Utc), liste.Erstellt);
        Assert.Equal("3.0", liste.Produkte.Single().Neuste.Single().Version.ToString());
    }

    [Theory]
    [InlineData("\"format\":1", "\"format\":2")]
    [InlineData("https://chromereleases.googleblog.com/x", "http://chromereleases.googleblog.com/x")]
    [InlineData("https://chromereleases.googleblog.com/x", "https://fremd.example/x")]
    [InlineData("https://chromereleases.googleblog.com/x", "https://chromereleases.googleblog.com@fremd.example/x")]
    [InlineData("https://chromereleases.googleblog.com/x", "https://learn.microsoft.com/x")]
    [InlineData("\"von\":\"1.0\"", "\"von\":\"x\"")]
    [InlineData("\"bis\":\"2.0\",", "")]
    [InlineData("\"fassungen\":[", "\"fassungen\":[null,")]
    [InlineData("\"offen\":[],", "")]
    [InlineData("CVE-0000-0001", "CVE-1 <b>")]
    [InlineData("PRG-009", "PRG-999")] // Kein einziges bekanntes Produkt
    [InlineData("2026-12-30T04:37:00Z", "2026-12-30T04:37:00")]
    [InlineData("{\"format\"", "[{\"format\"")]
    public void Fremdes_und_Kaputtes_wird_abgelehnt(string alt, string neu)
    {
        Assert.Contains(alt, Gueltig);
        Assert.Throws<InvalidDataException>(() => Lies(Gueltig.Replace(alt, neu)));
    }

    /// <summary>So kann die Liste wachsen, ohne dass jede App zuerst ein Update braucht.</summary>
    [Fact]
    public void Unbekanntes_Produkt_wird_uebersprungen()
    {
        var (vorher, jetzt) = (Lies(Gueltig), Lies(Gueltig.Replace("\"produkte\":[", "\"produkte\":[{\"id\":\"PRG-999\",\"luecken\":[],\"offen\":[],\"neuste\":[]},")));
        Assert.Equal(vorher.Produkte.Select(p => p.Id), jetzt.Produkte.Select(p => p.Id));
    }

    [Fact]
    public void Zu_grosse_Liste_wird_abgelehnt() =>
        Assert.Throws<InvalidDataException>(() => Lies(Gueltig + new string(' ', Sicherheitsliste.HoechstensBytes)));

    [Fact]
    public void Mitgelieferte_Produkte_und_Meldungen_sind_vollstaendig()
    {
        Assert.Equal(20, Eigene.Count);
        Assert.Equal(["automatisch 9", "hinweis 4", "von-hand 7"], Eigene.GroupBy(p => p.Weg).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"));
        var hand = Handliste.Laden(Listenordner, Eigene);
        Assert.All(Eigene.Where(p => p.Weg == Produkt.VonHand), p => Assert.Contains(hand.Meldungen, m => m.Produkt == p.Id));
    }

    [Fact]
    public void Office_Zweige_schliessen_ohne_Loch_aneinander_an()
    {
        foreach (var m in Handliste.Laden(Listenordner, Eigene).Meldungen.Where(m => m.Produkt == "PRG-002"))
        {
            Assert.Null(m.Fassungen[0].Bereich.Von);
            foreach (var (a, b) in m.Fassungen.Zip(m.Fassungen.Skip(1))) Assert.Equal(int.Parse(a.Bereich.Bis.ToString().Split('.')[2]) + 1, int.Parse(b.Bereich.Von!.ToString().Split('.')[2]));
        }
    }

    [Theory]
    [InlineData("quellen: [hersteller.example]", "quellen: []")]
    [InlineData("weg: von-hand", "weg: anders")]
    [InlineData("art: programm", "art: anders")]
    [InlineData("weg: von-hand", "weg: von-hand\n    fremd: 1")]
    [InlineData("erkennen: [Packer]", "ausser: [Packer]")]
    public void Unvollstaendiges_Produkt_verhindert_den_Start(string alt, string neu)
    {
        const string yaml = """
            programme:
              - id: PRG-001
                name: Packer
                art: programm
                erkennen: [Packer]
                hersteller: "*"
                weg: von-hand
                cve: { aussteller: ["*"], hersteller: [Packer], produkte: [{ name: Packer }] }
                quellen: [hersteller.example]
            """;
        var ordner = Directory.CreateTempSubdirectory("aa-produkte-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(ordner, "programme.yaml"), yaml);
            Assert.Single(Produkte.Laden(ordner));
            Assert.Contains(alt, yaml);
            File.WriteAllText(Path.Combine(ordner, "programme.yaml"), yaml.Replace(alt, neu));
            Assert.Contains("PRG-001", Assert.Throws<InvalidDataException>(() => Produkte.Laden(ordner)).Message);
        }
        finally { Directory.Delete(ordner, true); }
    }
}
