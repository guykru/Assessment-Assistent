using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using static AssessmentAssistent.Tests.Erfunden.Umgebungsmuster;

namespace AssessmentAssistent.Tests;

public sealed class ApplikationslisteTests
{
    private static readonly Produkt[] Produkte =
    [
        new("PRG-001", "Beispiel System", "windows", [], [], null, "automatisch", null, null, ["example.com"], []),
        new("PRG-002", "Beispiel Browser", "programm", ["Beispiel Browser*"], [], "Beispiel*", "automatisch", null, null, ["example.com"], []),
    ];

    private static string P(string name, string version, string hersteller = "Beispiel") => Programm(name, version).Replace("\"Hersteller\":\"Beispiel\"", $"\"Hersteller\":{System.Text.Json.JsonSerializer.Serialize(hersteller)}");

    private static IReadOnlyList<Applikation> Aus(params SystemDaten[] systeme) => Applikationsliste.Aus(systeme, Produkte);

    [Theory]
    [InlineData("Beispiel Packer 4.1.0 (x64)", "4.1.0.0", "Beispiel Packer")]
    [InlineData("Beispiel Packer 4.1 (64-bit)", "4.1.3", "Beispiel Packer")]
    [InlineData("Beispiel Browser (x64 de)", "143.0", "Beispiel Browser")]
    [InlineData("Beispiel Browser (x86 pt-BR)", "143.0", "Beispiel Browser")]
    [InlineData("Beispiel Paket (x64) - 14.38.1", "14.38.1.0", "Beispiel Paket")]
    [InlineData("Beispiel Editor version 3.2", "3.2", "Beispiel Editor")]
    [InlineData("Beispiel Tool 2024", "24.1", "Beispiel Tool 2024")]
    [InlineData("Beispiel 7", "7.0", "Beispiel")]
    [InlineData("Beispiel 7", "70.1", "Beispiel 7")]
    [InlineData("Beispiel Tool (Server)", "1.0", "Beispiel Tool (Server)")]
    [InlineData("4.1.0", "4.1.0", "4.1.0")]
    [InlineData("Beispiel Sprache 3.11.4 (64-bit)", "3.11.4150.0", "Beispiel Sprache")]
    [InlineData("Beispiel Runtime - 8.0.11 (x64)", "64.44.23253", "Beispiel Runtime")]
    [InlineData("(x64)", "", "(x64)")]
    public void Kurzname_laesst_nur_Version_und_Bauart_weg(string name, string version, string kurz) => Assert.Equal(kurz, Applikationsliste.Kurzname(name, version));

    [Fact]
    public void Gleiche_Applikation_ist_eine_Zeile()
    {
        var a = Assert.Single(Aus(
            Worker("W1", Version(programme: P("Beispiel Packer 4.1.0 (x64)", "4.1.0"))), Worker("W2", Version(programme: P("Beispiel Packer 10.0", "10.0"))),
            Server("S1", Version(programme: P("BEISPIEL PACKER 4.1.0", "4.1.0")))), x => x.ProduktId is null);
        Assert.Equal(["4.1.0", "10.0"], a.Versionen);
        Assert.Equal(["W1", "W2"], a.Worker);
        Assert.Equal(["S1"], a.Server);
    }

    [Fact]
    public void Aehnliche_bleiben_getrennt()
    {
        var alle = Aus(Worker("W1", Version(programme: string.Join(",", P("Beispiel Tool 2024", "24.1"), P("Beispiel Tool 2025", "25.1"), P("Beispiel Tool 2025", "25.1", "Andere AG"), P("Update for Beispiel (KB1234567)", ""), P("  ", "1")))));
        Assert.Equal(["Beispiel Tool 2024 Beispiel", "Beispiel Tool 2025 Andere AG", "Beispiel Tool 2025 Beispiel"], alle.Where(a => a.ProduktId is null).Select(a => $"{a.Name} {a.Hersteller}"));
    }

    [Fact]
    public void Bekanntes_Produkt_ist_eine_Zeile_samt_Windows()
    {
        var alle = Aus(Worker("W1", Version(programme: string.Join(",", P("Beispiel Browser 1.0", "1.0"), P("Beispiel Browser Zusatz", "2.0")))));
        Assert.Equal([("PRG-002", "Beispiel Browser"), ("PRG-001", "Beispiel System")], alle.Select(a => (a.ProduktId!, a.Name)));
        Assert.Equal(["1.0", "2.0"], alle[0].Versionen);
        Assert.Equal(2, alle[0].Schluessel.Count); // Jeder Name steht für sich in der Datenbank
    }

    [Fact]
    public void Nicht_gelesen_und_kaputt_ergibt_nichts()
    {
        Assert.Empty(Aus(Worker("W1", "{}"), Worker("W2", """{ "version": { "Programme": [null, 3, {}] } }""")));
        Assert.Equal("Beispiel Eins Zwei", Assert.Single(Aus(Worker("W1", """{ "version": { "Programme": [{"Name": "Beispiel\nEins\u0000Zwei"}] } }"""))).Name);
    }
}
