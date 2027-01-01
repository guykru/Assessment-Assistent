using System.Globalization;
using AssessmentAssistent.Regeln;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace AssessmentAssistent.Berichte;

/// <summary>Setzt einen <see cref="Planinhalt"/> als Excel-Datei. Jede Zelle ist ein Text oder eine Zahl, nie eine Formel.</summary>
public static class ExcelPlan
{
    internal const int LaengsteZelle = 32767, HoechstensSysteme = 100;
    internal static readonly string[] Staende = ["Offen", "In Arbeit", "Erledigt", "Zurückgestellt"];

    /// <summary>Platz in <see cref="Vorlagen"/>.</summary>
    private enum Art : uint { Standard, Kopf, Text, Fest, Hoch, Mittel, Tief, Zahl, Eingabe, Termin, Titel, Satz }

    private sealed record Spalte(string Name, double Breite);
    private readonly record struct Zelle(Art Art, string? Text = null, int? Zahl = null);

    public static byte[] Erstelle(Planinhalt i)
    {
        using var ziel = new MemoryStream();
        using (var d = SpreadsheetDocument.Create(ziel, SpreadsheetDocumentType.Workbook))
        {
            d.PackageProperties.Title = Berichtssammler.Sauber($"{i.Kunde}, Massnahmenplan");
            var buch = d.AddWorkbookPart();
            buch.AddNewPart<WorkbookStylesPart>().Stylesheet = Vorlagen();
            var (blaetter, namen) = (new Sheets(), new DefinedNames());
            buch.Workbook = new Workbook(blaetter, namen);
            void Blatt(string name, Worksheet inhalt, int spalten = 0, int zeilen = 0)
            {
                var teil = buch.AddNewPart<WorksheetPart>();
                teil.Worksheet = inhalt;
                var nummer = (uint)blaetter.ChildElements.Count;
                blaetter.Append(new Sheet { Name = name, SheetId = nummer + 1, Id = buch.GetIdOfPart(teil) });
                if (spalten == 0) return;
                // Excel merkt sich den Filter zusätzlich als verborgenen Namen
                namen.Append(new DefinedName($"{name}!$A$1:${Buchstabe(spalten - 1)}${zeilen + 1}") { Name = "_xlnm._FilterDatabase", LocalSheetId = nummer, Hidden = true },
                    new DefinedName($"{name}!$1:$1") { Name = "_xlnm.Print_Titles", LocalSheetId = nummer });
            }
            Massnahmen(i, Blatt);
            Befunde(i, Blatt);
            Blatt("Hinweise", Hinweise(i));
        }
        return ziel.ToArray();
    }

    private delegate void Ablage(string name, Worksheet inhalt, int spalten, int zeilen);

    private static void Massnahmen(Planinhalt i, Ablage ablegen)
    {
        Spalte[] spalten = [new("Nr.", 6), new("Massnahme", 34), new("Schwere", 10), new("Aufwand", 10), new("Befunde", 9), new("Betroffene Systeme", 28), new("Schritte", 60),
            new("Verantwortlich", 20), new("Termin", 13), new("Stand", 15), new("Bemerkung", 34)];
        Zelle[][] zeilen = [.. i.Massnahmen.Select(m => new Zelle[]
        {
            new(Art.Zahl, Zahl: m.Nummer), new(Art.Fest, m.Titel), Stufe(m.Schwere), new(Art.Text, Aufwandtext(m.Aufwand)), new(Art.Zahl, Zahl: m.Befunde), new(Art.Text, Systeme(m.Systeme)),
            new(Art.Text, m.Schritte.Count == 1 ? m.Schritte[0] : string.Join('\n', m.Schritte.Select((s, n) => $"{n + 1}. {s}"))), new(Art.Eingabe), new(Art.Termin), new(Art.Eingabe), new(Art.Eingabe),
        })];
        if (zeilen.Length == 0) zeilen = [[new(Art.Zahl), new(Art.Text, "Keine offenen Abweichungen")]];
        var auswahl = new DataValidation(new Formula1($"\"{string.Join(',', Staende)}\""))
        {
            Type = DataValidationValues.List, AllowBlank = true, ShowErrorMessage = true, ErrorTitle = "Stand", Error = "Bitte einen Stand aus der Liste wählen.",
            SequenceOfReferences = new() { InnerText = $"J2:J{i.Massnahmen.Count + 1}" },
        };
        var termin = new DataValidation(new Formula1("36526")) // 1. Januar 2000
        {
            Type = DataValidationValues.Date, Operator = DataValidationOperatorValues.GreaterThanOrEqual, AllowBlank = true, ShowErrorMessage = true, ErrorTitle = "Termin", Error = "Bitte ein Datum eingeben, zum Beispiel 31.03.2027.",
            SequenceOfReferences = new() { InnerText = $"I2:I{i.Massnahmen.Count + 1}" },
        };
        ablegen("Massnahmen", Tabelle(spalten, zeilen, 2, i.Demo, i.Massnahmen.Count == 0 ? null : new DataValidations(auswahl, termin) { Count = 2 }), spalten.Length, zeilen.Length);
    }

    private static void Befunde(Planinhalt i, Ablage ablegen)
    {
        var mitVergleich = i.VerglichenMit is not null;
        Spalte[] spalten = [new("Massnahme Nr.", 11), new("Regel", 11), new("Befund", 40), new("Bereich", 16), new("Schwere", 10), .. mitVergleich ? new[] { new Spalte("Seit dem letzten Assessment", 17) } : [],
            new("Gelesen", 30), new("Vorgabe", 28), new("Vorgabe von", 20), new("Betroffen", 11), new("Systeme", 28), new("Empfehlung", 50), new("Bewusst akzeptiert, weil", 30), new("Quelle", 40)];
        Zelle[][] zeilen = [.. i.Befunde.Select(b => (Zelle[])[new(Art.Zahl, Zahl: b.Massnahme), new(Art.Text, b.RegelId), new(Art.Fest, b.Titel), new(Art.Text, b.Bereich), Stufe(b.Schwere),
            .. mitVergleich ? new[] { new Zelle(Art.Text, b.Seither) } : [], new(Art.Text, b.Gelesen), new(Art.Text, b.Vorgabe), new(Art.Text, b.Erfahrungswert ? "Erfahrungswert fleXunite" : "Hersteller"),
            new(Art.Text, b.Geprueft > 0 ? $"{b.Betroffen} von {b.Geprueft}" : ""), new(Art.Text, Systeme(b.Systeme)), new(Art.Text, b.Empfehlung), new(Art.Text, b.AkzeptiertWeil ?? ""), new(Art.Text, b.Quelle)])];
        ablegen("Befunde", Tabelle(spalten, zeilen, 3, i.Demo), spalten.Length, zeilen.Length);
    }

    private static Worksheet Hinweise(Planinhalt i)
    {
        static string Tag(DateTime t) => t.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        string[] saetze =
        [
            .. i.Demo ? new[] { "Demo: Alle Namen, Firmen und Zahlen sind erfunden." } : [],
            $"Daten vom {Tag(i.DatenVom)}, Regelstand {i.Regelstand}.",
            "Auf dem Blatt «Massnahmen» füllen Sie die Spalten Verantwortlich, Termin, Stand und Bemerkung aus. Der Stand lässt sich aus einer Liste wählen.",
            "Jede Massnahme fasst Befunde zusammen, die sich in einem Arbeitsgang erledigen lassen. Ihre Nummer steht auf dem Blatt «Befunde» bei jedem Befund.",
            "Reihenfolge und Aufwand sind Erfahrungswerte von fleXunite. Zuerst kommt, was am schwersten wiegt.",
            "Bewusst akzeptierte Abweichungen stehen mit ihrer Begründung auf dem Blatt «Befunde» und gehören zu keiner Massnahme.",
            .. i.NichtPruefbar > 0 ? new[] { $"{i.NichtPruefbar} {(i.NichtPruefbar == 1 ? "Regel liess" : "Regeln liessen")} sich nicht prüfen. {(i.NichtPruefbar == 1 ? "Sie steht" : "Sie stehen")} nicht in dieser Datei." } : [],
            .. i.VerglichenMit is { } v ? new[] { $"«Seit dem letzten Assessment» vergleicht mit «{v.Name}», Daten vom {Tag(v.DatenVom)}." } : [],
            "Die Datei nennt Namen von Servern. Konten nennt sie nicht, sondern nur deren Anzahl. Geben Sie die Datei nur an Personen weiter, die sie brauchen.",
            "Der Plan ist eine Momentaufnahme. Was hier eingetragen ist, kommt nicht in die App zurück.",
        ];
        Zelle[][] zeilen = [[new(Art.Titel, $"Massnahmenplan {i.Kunde}")], .. saetze.Select(s => new[] { new Zelle(Art.Satz, s) })];
        var (raender, seite, fuss) = Seite(quer: false, i.Demo);
        return new Worksheet(new SheetViews(new SheetView { WorkbookViewId = 0, ShowGridLines = false }), Breiten([new("", 110)]), new SheetData(zeilen.Select((z, n) => Zeile(z, n + 1))), raender, seite, fuss);
    }

    private static Worksheet Tabelle(Spalte[] spalten, Zelle[][] zeilen, int feste, bool demo, DataValidations? pruefung = null)
    {
        var ecke = Buchstabe(feste) + "2";
        var sicht = new SheetView(new Pane { HorizontalSplit = feste, VerticalSplit = 1, TopLeftCell = ecke, ActivePane = PaneValues.BottomRight, State = PaneStateValues.Frozen },
            new Selection { Pane = PaneValues.BottomRight, ActiveCell = ecke, SequenceOfReferences = new() { InnerText = ecke } }) { WorkbookViewId = 0 };
        var (raender, seite, fuss) = Seite(quer: true, demo);
        // Das Schema verlangt genau diese Reihenfolge
        var blatt = new Worksheet(new SheetProperties(new PageSetupProperties { FitToPage = true }), new SheetViews(sicht), Breiten(spalten),
            new SheetData([Zeile([.. spalten.Select(s => new Zelle(Art.Kopf, s.Name))], 1), .. zeilen.Select((z, n) => Zeile(z, n + 2))]),
            new AutoFilter { Reference = $"A1:{Buchstabe(spalten.Length - 1)}{zeilen.Length + 1}" });
        if (pruefung is not null) blatt.Append(pruefung);
        blatt.Append(raender, seite, fuss);
        return blatt;
    }

    private static (PageMargins Raender, PageSetup Seite, HeaderFooter Fuss) Seite(bool quer, bool demo) =>
        (new() { Left = 0.4, Right = 0.4, Top = 0.5, Bottom = 0.6, Header = 0.3, Footer = 0.3 },
            new() { PaperSize = 9, Orientation = quer ? OrientationValues.Landscape : OrientationValues.Portrait, FitToWidth = 1, FitToHeight = 0 },
            new() { OddFooter = new OddFooter($"&L{(demo ? "DEMO, alles erfunden" : "Vertraulich")}&R&P / &N") });

    private static Columns Breiten(Spalte[] spalten) => new(spalten.Select((s, n) => new Column { Min = (uint)n + 1, Max = (uint)n + 1, Width = s.Breite, CustomWidth = true }));

    private static Row Zeile(Zelle[] zellen, int nummer) => new(zellen.Select((z, n) =>
    {
        var zelle = new Cell { CellReference = Buchstabe(n) + nummer, StyleIndex = (uint)z.Art };
        if (z.Zahl is { } zahl) zelle.CellValue = new(zahl);
        else if (z.Text is { Length: > 0 } text)
        {
            zelle.DataType = CellValues.InlineString;
            zelle.InlineString = new(new Text(Gekuerzt(Berichtssammler.Sauber(text))) { Space = SpaceProcessingModeValues.Preserve });
        }
        return zelle;
    })) { RowIndex = (uint)nummer };

    private static string Gekuerzt(string text)
    {
        if (text.Length <= LaengsteZelle) return text;
        var ende = LaengsteZelle - 1;
        if (char.IsHighSurrogate(text[ende - 1])) ende--;
        return text[..ende] + "…";
    }

    private static string Buchstabe(int spalte) => ((char)('A' + spalte)).ToString();

    private static string Systeme(IReadOnlyList<string> namen) => string.Join(", ", namen.Take(HoechstensSysteme)) + (namen.Count > HoechstensSysteme ? $" und {namen.Count - HoechstensSysteme} weitere" : "");

    private static Zelle Stufe(Schwere s) => s switch { Schwere.Hoch => new(Art.Hoch, "hoch"), Schwere.Mittel => new(Art.Mittel, "mittel"), _ => new(Art.Tief, "tief") };

    private static string Aufwandtext(Aufwand? a) => a switch { Aufwand.Klein => "klein", Aufwand.Mittel => "mittel", Aufwand.Gross => "gross", _ => "offen" };

    private static Stylesheet Vorlagen()
    {
        static Font Schrift(string farbe, bool fett = false, double groesse = 10) => fett ? new(new Bold(), new FontSize { Val = groesse }, new Color { Rgb = farbe }, new FontName { Val = "Calibri" })
            : new(new FontSize { Val = groesse }, new Color { Rgb = farbe }, new FontName { Val = "Calibri" });
        static Fill Flaeche(string farbe) => new(new PatternFill(new ForegroundColor { Rgb = farbe }) { PatternType = PatternValues.Solid });
        static Color Linie() => new() { Rgb = "FFDDE1D8" };
        // QuotePrefix: Auch wer die Zelle bearbeitet, macht aus «=…» keine Formel
        static CellFormat Format(uint schrift, uint flaeche = 0, uint rahmen = 1, uint zahl = 0, bool text = true, bool mitte = false) => new(new Alignment { Vertical = VerticalAlignmentValues.Top, WrapText = true, Horizontal = mitte ? HorizontalAlignmentValues.Center : HorizontalAlignmentValues.Left })
            { FontId = schrift, FillId = flaeche, BorderId = rahmen, NumberFormatId = zahl, FormatId = 0, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true, ApplyNumberFormat = true, QuotePrefix = text };
        return new(
            new Fonts(Schrift("FF1B2016"), Schrift("FFFFFFFF", true), Schrift("FF1B2016", true), Schrift("FFB3261E", true), Schrift("FF8A5A00", true), Schrift("FF2B5FB0", true), Schrift("FF1B2016", true, 16)),
            new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }), new Fill(new PatternFill { PatternType = PatternValues.Gray125 }), Flaeche("FF11160D"), Flaeche("FFF3F9EA")),
            new Borders(new Border(new LeftBorder(), new RightBorder(), new TopBorder(), new BottomBorder(), new DiagonalBorder()),
                new Border(new LeftBorder(), new RightBorder(), new TopBorder(), new BottomBorder(Linie()) { Style = BorderStyleValues.Thin }, new DiagonalBorder()),
                new Border(new LeftBorder(Linie()) { Style = BorderStyleValues.Thin }, new RightBorder(Linie()) { Style = BorderStyleValues.Thin }, new TopBorder(Linie()) { Style = BorderStyleValues.Thin }, new BottomBorder(Linie()) { Style = BorderStyleValues.Thin }, new DiagonalBorder())),
            new CellStyleFormats(new CellFormat { FontId = 0, FillId = 0, BorderId = 0, NumberFormatId = 0 }),
            // Reihenfolge wie «Art». 14 ist das kurze Datum in der Schreibweise des Geräts.
            new CellFormats(new CellFormat { FontId = 0, FillId = 0, BorderId = 0, NumberFormatId = 0, FormatId = 0 }, Format(1, 2), Format(0), Format(2), Format(3), Format(4), Format(5), Format(0, text: false, mitte: true),
                Format(0, 3, 2, text: false), Format(0, 3, 2, 14, text: false), Format(6, rahmen: 0), Format(0, rahmen: 0)),
            new CellStyles(new CellStyle { Name = "Standard", FormatId = 0, BuiltinId = 0 }));
    }
}
