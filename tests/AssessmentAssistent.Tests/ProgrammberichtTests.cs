using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

/// <summary>Das Kapitel «Programme» und die gleichnamige Seite.</summary>
public sealed class ProgrammberichtTests : IDisposable
{
    private static readonly Listen Mitgeliefert = Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen"));
    private static readonly DateOnly Tag = new(2026, 12, 1);
    private readonly TestDatenbank _test = new();
    private readonly long _id;

    public ProgrammberichtTests() => _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;

    public void Dispose() => _test.Dispose();

    private static Produkt P(string id, string name, string weg = "automatisch") =>
        new(id, name, "programm", [name], [], "Beispiel", weg, weg == "hinweis" ? "Erfundener Grund" : null, null, ["example.com"], []);

    private static readonly Produkt[] Produkte = [P("PRG-001", "Beispiel Browser"), P("PRG-002", "Beispiel Viewer"), P("PRG-003", "Beispiel Player", "hinweis")];

    private static Luecke L(int nr, string bis, bool ausgenutzt = false) =>
        new($"CVE-0000-{nr:0000}", [new(Versionsbereich.Lies(null, bis, false)!, bis)], ausgenutzt, Tag.AddDays(-nr), "https://example.com/sicherheit", Tag, 7.5m);

    private static Sicherheitsliste Liste(int luecken = 2) => new(1, new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Local).ToUniversalTime(), "Erfundener Urheberhinweis",
        [new("PRG-001", [.. Enumerable.Range(1, luecken).Select(n => L(n, "2.0", n == 1))], [], [new(Produktversion.Lies("2.1")!)]), new("PRG-002", [], [], []), new("PRG-003", [], [], [])]);

    private Berichtsinhalt Bewerte(Sicherheitsliste? liste, Berichtsart art = Berichtsart.Voll)
    {
        object Version(params (string Name, string Version)[] programme) => new
        {
            Windows = new { ProductName = "Windows Server 2022", Build = "10.0.20348.1", InstallationType = "Server" }, Office = new { }, Updates = Array.Empty<string>(),
            Programme = programme.Select(p => new { p.Name, p.Version, Hersteller = "Beispiel", Bit32 = false }),
        };
        var zip = new ZipBauer().Beginn("2026-12-26T09:00:00").Bereich("CTX-W001", "version", Version(("Beispiel Browser", "1.0"), ("Beispiel Player", "3.0"), ("Beispiel Fachanwendung", "12.3"), ("Update for Beispiel Office 2013 (KB1234567) 32-Bit Edition", "")))
            .Bereich("CTX-W002", "version", Version(("Beispiel Browser", "2.0"), ("Beispiel Viewer", "7.0"))).Bauen();
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip)), true);
        new Bewertungen(_test.Db).Bewerten(_id, new("0.3", [], []) { Programme = new(Produkte, liste, liste is null ? null : "AB") });
        return Sammle(art);
    }

    private Berichtsinhalt Sammle(Berichtsart art = Berichtsart.Voll) =>
        new Berichtssammler(_test.Db, new KiHinweise(_test.Db, new("0.3", [], []), null!, new(), null!), Mitgeliefert).Sammle(_id, art);

    private static Berichtsbereich Kapitel(Berichtsinhalt i) => i.Bereiche.Single(b => b.Name == "Programme");
    private static Auswertungsteil Teil(Berichtsinhalt i, string titel) => Kapitel(i).Auswertungen!.Single(a => a.Titel == titel);

    [Fact]
    public void Kapitel_nennt_Liste_Luecken_und_was_nicht_geprueft_ist()
    {
        var i = Bewerte(Liste());
        Assert.Equal("Sicherheitsliste vom 20.12.2026", Kapitel(i).Grundlage);
        var luecken = Teil(i, "Bekannte Sicherheitslücken");
        Assert.Equal("1 von 2 geprüften Produkten hat offene Lücken, für die es eine Korrektur gibt.", luecken.Einleitung);
        Assert.Equal(["Beispiel Browser", "1.0", "2.0", "2, davon 1 ausgenutzt", "1 Worker (CTX-W001)"], Assert.Single(luecken.Zeilen));
        Assert.Contains("Frist von 14 Tagen sind Erfahrungswerte fleXunite", luecken.Fussnote);
        var offen = Teil(i, "Nicht geprüft");
        Assert.Contains(offen.Zeilen, z => z[0] == "1 Programm kennt die Liste nicht. Das heisst nicht, dass es sicher ist." && z[1] == "Beispiel Fachanwendung 12.3");
        Assert.Contains(offen.Zeilen, z => z[1] == "Beispiel Player: Erfundener Grund");
        Assert.Equal("Updates mit KB-Nummer, meist zu Office, sind nicht mitgezählt.", offen.Fussnote);
        Assert.Equal(["Beispiel Browser", "1.0", "2.1", "1 Worker (CTX-W001)"], Teil(i, "Neuere Version vorhanden").Zeilen[0]);
        Assert.Equal("Erfundener Urheberhinweis", i.Listenhinweis);
    }

    [Fact]
    public void Befund_nennt_hoechstens_zehn_Luecken()
    {
        var befund = Assert.Single(Kapitel(Bewerte(Liste(12))).Abweichungen);
        Assert.Equal((10, 2), (befund.Einzelheiten!.Count, befund.WeitereEinzelheiten));
        Assert.Equal("CVE-0000-0001 (ausgenutzt)", befund.Einzelheiten[0]);
        Assert.Equal("Offene Sicherheitslücken: ", Berichtstexte.Namenkopf(befund));
        // Die Version nennt der Hersteller, nur die Schwere stammt von fleXunite
        Assert.Equal(("Behoben ab", "2.0"), (Berichtstexte.Vorgabekopf(befund), befund.Vorgabe));
        Assert.EndsWith("Stand der Quelle: 01.12.2026 · Schwere: Erfahrungswert fleXunite", Berichtstexte.Herkunft(befund));
    }

    [Fact]
    public void Ohne_Liste_steht_es_ausdruecklich_da()
    {
        var i = Bewerte(null);
        Assert.Equal("Bekannte Sicherheitslücken wurden nicht geprüft: Es war keine Sicherheitsliste geladen.", Kapitel(i).Grundlage);
        Assert.NotEqual("Keine Regel ist anwendbar.", Berichtstexte.Aussage(Kapitel(i)));
        Assert.Equal("2 Worker, bekannte Lücken nicht geprüft", Kapitel(i).Umfang);
        Assert.Empty(Kapitel(i).NichtPruefbar); // Der eine Satz sagt alles
        Assert.Equal(["Nicht geprüft"], Kapitel(i).Auswertungen!.Select(a => a.Titel));
        Assert.Null(i.Listenhinweis);
        Assert.Contains(Berichtstexte.Gelesenes(Sammle(Berichtsart.EineSeite)), g => g.Umfang.Contains("bekannte Lücken nicht geprüft"));
    }

    [Fact]
    public void Abgewaehlte_Karte_fehlt()
    {
        Bewerte(Liste());
        var wahl = new Berichtswahl(_test.Db);
        wahl.Setze(_id, Berichtswahl.NichtGeprueft, false);
        Assert.Equal(["Bekannte Sicherheitslücken", "Neuere Version vorhanden"], Kapitel(Sammle()).Auswertungen!.Select(a => a.Titel));
        wahl.Setze(_id, Berichtswahl.Luecken, false);
        wahl.Setze(_id, Berichtswahl.NeuereVersion, false);
        Assert.Null(Kapitel(Sammle()).Auswertungen);
    }

    [Fact]
    public void Eine_Seite_und_Praesentation_nennen_keine_Systeme()
    {
        Bewerte(Liste());
        new Bearbeitungen(_test.Db).Waehlen(_id, ["PRG-001"]);
        var seite = JsonSerializer.Serialize(Sammle(Berichtsart.EineSeite));
        var gezeigt = JsonSerializer.Serialize(new Praesentationssammler(_test.Db).Sammle(_id));
        Assert.All([seite, gezeigt], text =>
        {
            Assert.Contains("PRG-001", seite);
            Assert.DoesNotContain("CTX-W", text);
            Assert.DoesNotContain("CVE-0000", text);
            Assert.DoesNotContain("Fachanwendung", text);
        });
    }

    [Fact]
    public void Pdf_und_Word_zeigen_das_Kapitel()
    {
        var i = Bewerte(Liste());
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(PdfBericht.Erstelle(i));
        using var word = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(new MemoryStream(WordBericht.Erstelle(i)), false);
        static string Eng(string text) => string.Concat(text.Where(z => !char.IsWhiteSpace(z)));
        Assert.All([string.Concat(pdf.GetPages().Select(s => s.Text)), word.MainDocumentPart!.Document!.Body!.InnerText], text =>
            Assert.All(["Sicherheitsliste vom 20.12.2026", "Bekannte Sicherheitslücken", "CVE-0000-0001 (ausgenutzt)", "Beispiel Fachanwendung 12.3", "Neuere Version vorhanden", "Erfundener Urheberhinweis"], satz => Assert.Contains(Eng(satz), Eng(text))));
    }

    [Fact]
    public async Task Seite_liefert_die_gespeicherte_Pruefung()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        Assert.Equal(JsonValueKind.Null, (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/programme")).GetProperty("luecken").ValueKind);
        var zip = new ZipBauer().Bereich("CTX-W001", "version", new { Windows = new { Build = "10.0.20348.1" }, Programme = new[] { new { Name = "Beispiel Fachanwendung", Version = "1", Hersteller = "Beispiel" } } }).Bauen();
        (await c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(zip))).EnsureSuccessStatusCode();
        (await c.PutAsJsonAsync($"/api/akten/{id}/auswertungen/nicht-geprueft/bericht", new { imBericht = false })).EnsureSuccessStatusCode();

        var p = await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/programme");
        Assert.Equal((1, 0, 14), (p.GetProperty("worker").GetInt32(), p.GetProperty("server").GetInt32(), p.GetProperty("frist").GetInt32()));
        Assert.Equal(JsonValueKind.Null, p.GetProperty("listeVom").ValueKind);
        Assert.Contains("keine Sicherheitsliste geladen", p.GetProperty("luecken").GetProperty("luecken")[0].GetString());
        Assert.Equal(JsonValueKind.Null, p.GetProperty("luecken").GetProperty("inhalt").ValueKind);
        Assert.False(p.GetProperty("nichtGeprueft").GetProperty("imBericht").GetBoolean());
        Assert.Equal("Beispiel Fachanwendung 1", p.GetProperty("nichtGeprueft").GetProperty("inhalt").GetProperty("unbekannt")[0].GetString());
    }
}
