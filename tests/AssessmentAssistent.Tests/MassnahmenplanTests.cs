using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Regeln;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;

namespace AssessmentAssistent.Tests;

public sealed class MassnahmenplanTests : IDisposable
{
    private readonly TestDatenbank _test = new();

    public void Dispose() => _test.Dispose();

    private static Planmassnahme Massnahme(string titel = "Aufgabe", string[]? systeme = null, string[]? schritte = null) => new(1, titel, Schwere.Hoch, Aufwand.Klein, 2, systeme ?? ["CTX-W001"], schritte ?? ["Erstens.", "Zweitens."]);
    private static Planbefund Befund(string titel = "Befund", string? weil = null) => new(weil is null ? 1 : null, "DEF-001", titel, "Defender", Schwere.Hoch, "aus", "ein", false, 1, 3, ["CTX-W001"], "Einschalten.", "https://example.com/quelle", weil, "neu");
    private static Planinhalt Plan(Planmassnahme[] massnahmen, Planbefund[] befunde, bool verglichen = false) =>
        new("Muster AG", new(2026, 12, 26), "0.26", massnahmen, befunde, 3, verglichen ? new(1, "Muster AG 2025", new(2025, 12, 26), true) : null, false);

    /// <summary>Alle Zellen je Blatt, nach Adresse. Prüft nebenbei, dass die Datei gültig ist und keine Formel enthält.</summary>
    private static Dictionary<string, Dictionary<string, string>> Lies(byte[] datei, Action<SpreadsheetDocument>? dazu = null)
    {
        using var d = SpreadsheetDocument.Open(new MemoryStream(datei), false);
        Assert.Empty(new OpenXmlValidator(FileFormatVersions.Microsoft365).Validate(d).Select(f => $"{f.Path?.XPath}: {f.Description}"));
        dazu?.Invoke(d);
        return d.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().ToDictionary(s => s.Name!.Value!, s =>
        {
            var blatt = ((WorksheetPart)d.WorkbookPart.GetPartById(s.Id!)).Worksheet!;
            Assert.Empty(blatt.Descendants<CellFormula>());
            return blatt.Descendants<Cell>().ToDictionary(c => c.CellReference!.Value!, c => c.InlineString?.Text?.Text ?? c.CellValue?.Text ?? "");
        });
    }

    [Fact]
    public void Drei_Blaetter_mit_leeren_Feldern_zum_Ausfuellen()
    {
        var b = Lies(ExcelPlan.Erstelle(Plan([Massnahme()], [Befund()])), d =>
        {
            var pruefungen = d.WorkbookPart!.WorksheetParts.SelectMany(t => t.Worksheet!.Descendants<DataValidation>()).ToArray();
            Assert.Equal([("J2:J2", "\"Offen,In Arbeit,Erledigt,Zurückgestellt\""), ("I2:I2", "36526")], pruefungen.Select(p => (p.SequenceOfReferences!.InnerText!, p.Formula1!.Text)));
        });
        Assert.Equal(["Massnahmen", "Befunde", "Hinweise"], b.Keys);
        var m = b["Massnahmen"];
        Assert.Equal(["Nr.", "Massnahme", "Schwere", "Aufwand", "Befunde", "Betroffene Systeme", "Schritte", "Verantwortlich", "Termin", "Stand", "Bemerkung"], "ABCDEFGHIJK".Select(s => m[s + "1"]));
        Assert.Equal(["1", "Aufgabe", "hoch", "klein", "2", "CTX-W001", "1. Erstens.\n2. Zweitens.", "", "", "", ""], "ABCDEFGHIJK".Select(s => m[s + "2"]));
        Assert.Equal(["1", "DEF-001", "Befund", "Defender", "hoch", "aus", "ein", "Hersteller", "1 von 3", "CTX-W001", "Einschalten.", "", "https://example.com/quelle"], "ABCDEFGHIJKLM".Select(s => b["Befunde"][s + "2"]));
        Assert.Contains("3 Regeln liessen sich nicht prüfen. Sie stehen nicht in dieser Datei.", b["Hinweise"].Values);
        Assert.Contains(b["Hinweise"].Values, t => t.Contains("Erfahrungswerte von fleXunite"));
    }

    [Theory]
    [InlineData("=HYPERLINK(\"https://example.com\",\"Klick\")")]
    [InlineData("+41 44 000 00 00")]
    [InlineData("-1")]
    [InlineData("@SUMME(A1)")]
    public void Text_bleibt_Text(string titel)
    {
        var b = Lies(ExcelPlan.Erstelle(Plan([Massnahme(titel)], [Befund(titel)])), d =>
        {
            // Mit «QuotePrefix» bleibt es auch nach dem Bearbeiten der Zelle Text
            var formate = d.WorkbookPart!.WorkbookStylesPart!.Stylesheet!.CellFormats!.Elements<CellFormat>().ToArray();
            var zellen = d.WorkbookPart.WorksheetParts.SelectMany(t => t.Worksheet!.Descendants<Cell>()).Where(c => c.InlineString?.Text?.Text == titel).ToArray();
            Assert.Equal(2, zellen.Length);
            Assert.All(zellen, c => Assert.True(c.DataType! == CellValues.InlineString && formate[(int)c.StyleIndex!.Value].QuotePrefix! == true));
        });
        Assert.Equal((titel, titel), (b["Massnahmen"]["B2"], b["Befunde"]["C2"]));
    }

    [Fact]
    public void Lange_und_unerlaubte_Zeichen()
    {
        var b = Lies(ExcelPlan.Erstelle(Plan([Massnahme("a\u0001b\u202Ec", schritte: [new string('x', 40000)])], [Befund()])));
        Assert.Equal("abc", b["Massnahmen"]["B2"]);
        Assert.Equal(32767, b["Massnahmen"]["G2"].Length);
        Assert.EndsWith("…", b["Massnahmen"]["G2"]);
    }

    [Fact]
    public void Viele_Systeme_sind_gekuerzt() =>
        Assert.EndsWith("W100 und 5 weitere", Lies(ExcelPlan.Erstelle(Plan([Massnahme(systeme: [.. Enumerable.Range(1, 105).Select(i => $"W{i:000}")])], [])))["Massnahmen"]["F2"]);

    [Fact]
    public void Ohne_offene_Befunde_steht_ein_Satz()
    {
        var b = Lies(ExcelPlan.Erstelle(Plan([], [Befund(weil: "Mit dem Kunden so vereinbart")])));
        Assert.Equal("Keine offenen Abweichungen", b["Massnahmen"]["B2"]);
        Assert.Equal(("", "Mit dem Kunden so vereinbart"), (b["Befunde"]["A2"], b["Befunde"]["L2"]));
    }

    [Fact]
    public void Mit_Vergleich_steht_eine_Spalte_mehr()
    {
        var b = Lies(ExcelPlan.Erstelle(Plan([Massnahme()], [Befund()], verglichen: true)));
        Assert.Equal(("Seit dem letzten Assessment", "neu"), (b["Befunde"]["F1"], b["Befunde"]["F2"]));
        Assert.Contains("«Seit dem letzten Assessment» vergleicht mit «Muster AG 2025», Daten vom 26.12.2025.", b["Hinweise"].Values);
    }

    [Fact]
    public void Plan_der_Demo_folgt_den_Aufgaben_und_nennt_keine_Konten()
    {
        DemoDaten.Fuellen(_test.Db);
        var id = new Aktenablage(_test.Db).Alle().Single(a => a.Name == "Muster AG").Id;
        var listen = DemoDaten.Regeln().Listen!;
        var plan = new Plansammler(_test.Db, new Vergleiche(_test.Db), listen).Sammle(id);
        var befunde = new Bearbeitungen(_test.Db).Befunde(id);
        var aufgaben = Aufgaben.Aus(befunde, listen.Aufgaben);
        Assert.Equal(aufgaben.Select((a, i) => (i + 1, a.Titel, a.RegelIds.Count)), plan.Massnahmen.Select(m => (m.Nummer, m.Titel, m.Befunde)));
        Assert.All(plan.Massnahmen, m => Assert.True(m.Systeme.Count > 0 && m.Schritte.Count > 0, m.Titel));
        Assert.Equal(befunde.Count(b => b.Ergebnis.Status == Status.Abweichend), plan.Befunde.Count);
        Assert.All(plan.Befunde, b => Assert.Equal(b.AkzeptiertWeil is null, b.Massnahme is not null));
        Assert.Contains(plan.Befunde, b => b.AkzeptiertWeil is not null);
        Assert.Equal(["neu", "nicht vergleichbar", "unverändert"], plan.Befunde.Select(b => b.Seither).Distinct().Order());
        Assert.Contains(plan.Massnahmen, m => m.Systeme.Contains("Entra ID"));

        var konten = befunde.SelectMany(b => b.Ergebnis.Regel.Bereich is "ad" or "entra" ? b.Ergebnis.Einzelheiten ?? [] : []).Select(k => k.Split(' ')[0]).Where(k => k.Contains('.') || k.Contains('-')).ToArray();
        Assert.NotEmpty(konten);
        var texte = Lies(ExcelPlan.Erstelle(plan)).Values.SelectMany(b => b.Values).ToArray();
        Assert.Empty(konten.Where(k => texte.Any(t => t.Contains(k, StringComparison.OrdinalIgnoreCase))));
    }

    [Fact]
    public async Task Ohne_Bewertung_gibt_es_keinen_Plan()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync($"/api/akten/{id}/massnahmenplan", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsync("/api/akten/999/massnahmenplan", null)).StatusCode);
    }
}
