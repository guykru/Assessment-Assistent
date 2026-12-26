using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using static AssessmentAssistent.Berichte.PdfBausteine;

namespace AssessmentAssistent.Berichte;

/// <summary>Setzt einen <see cref="Berichtsinhalt"/> als PDF. Liest selbst nichts und baut keine Verbindung auf.</summary>
public static class PdfBericht
{
    /// <summary>Schriftgrössen für «Eine Seite», von der gewünschten zur kleinsten.</summary>
    private static readonly double[] Stufen = [9.5, 8.75, 8];
    private static readonly XColor Hell = XColor.FromArgb(0xC4, 0xCD, 0xB9);
    // PDFsharp teilt sich Schriften über das ganze Programm.
    private static readonly Lock Einzeln = new();

    public static byte[] Erstelle(Berichtsinhalt inhalt)
    {
        lock (Einzeln)
        {
            Schriften.Bereitstellen();
            return EineSeite(inhalt);
        }
    }

    private static byte[] EineSeite(Berichtsinhalt i)
    {
        foreach (var groesse in Stufen)
        {
            var pdf = Setze(Seite(i, groesse));
            if (pdf.PageCount > 1) continue;
            Zeichne(pdf.Pages[0], g =>
            {
                Bild(g, "kopf.png", 0, 0, Breite, 149);
                Bild(g, "logo-hell.png", Rand, 30, 110, 22.4);
                Rechts(g, "Die Zweitmeinung", 9.5, 53);
                var titel = Titelschrift(Berichtstexte.Titel(i), 24, 13);
                g.DrawString(Kuerze(Berichtstexte.Titel(i), Nutzbreite, titel), titel, XBrushes.White, Rand, 100);
                g.DrawString(Berichtstexte.Stand(i), Font(9.5), new XSolidBrush(Hell), Rand, 120);
                g.DrawString(Berichtstexte.Fuss(i), Font(8.5), Pinsel(Leise), Rand, Hoehe - 24);
            });
            return Fertig(pdf, i);
        }
        var laengster = i.Gewaehlt.MaxBy(b => b.Begruendung.Length + b.Massnahme.Length);
        throw new Abgelehnt(422, $"Die Texte passen nicht auf eine Seite. Am längsten ist «{laengster?.Titel}». Bitte dort kürzen.");
    }

    private static Document Seite(Berichtsinhalt i, double groesse)
    {
        var d = Neu(i, groesse);
        var s = Abschnitt(d, oben: 172);
        var titelgroesse = groesse * 1.42;
        foreach (var (b, nr) in i.Gewaehlt.Select((b, n) => (b, n + 1)))
        {
            Befundtitel(s.Tabelle(0.85, 0.15).Zeile(linie: false, innen: 3), $"{nr}. {b.Titel}", b.Schwere, titelgroesse, 1);
            s.Spaltenpaar(b.Begruendung, b.Massnahme, groesse);
            var p = s.Absatz(5, 12);
            p.Format.Borders.Bottom = new Border { Width = 0.6, Color = Linie };
            p.Format.Borders.DistanceFromBottom = 9;
            p.Schreibe($"{b.Bereich} · Quelle: ", Nutzbreite, groesse * 0.9, farbe: Leise);
            p.Verweise(i.Quellen[b.Quelle - 1], Berichtstexte.Adresse(i.Quellen[b.Quelle - 1]), Nutzbreite, groesse * 0.9);
            p.Schreibe($", geprüft am {Berichtstexte.Datum(b.GeprueftAm)}", Nutzbreite, groesse * 0.9, farbe: Leise);
        }
        if (i.Gewaehlt.Count == 0)
        {
            var (titel, text) = Berichtstexte.OhneBefund(i.Zahlen);
            s.Absatz(6, 4).Schreibe(titel, Nutzbreite, titelgroesse, fett: true);
            s.Absatz(0, 14).Schreibe(text, Nutzbreite, groesse);
        }

        s.Absatz(8, 6).Schreibe("Was geprüft wurde", Nutzbreite, titelgroesse, fett: true);
        var t = s.Tabelle(0.33, 0.67);
        foreach (var (links, rechts) in Berichtstexte.Gelesenes(i).Append(("Alle Bereiche", Berichtstexte.Kurz(i.Zahlen))))
        {
            var z = t.Zeile();
            z.Cells[0].AddParagraph().Schreibe(links, Nutzbreite * 0.33 - 8, groesse);
            z.Cells[1].AddParagraph().Schreibe(rechts, Nutzbreite * 0.67 - 8, groesse);
        }
        if (Berichtstexte.MitEreignis(i)) s.Absatz(6).Schreibe(Berichtstexte.Schwelle(i.Schwellen), Nutzbreite, groesse * 0.9, farbe: Leise);
        return d;
    }

    private static Document Neu(Berichtsinhalt i, double groesse)
    {
        var d = new Document();
        (d.Info.Title, d.Info.Subject) = ($"{i.Kunde}, {i.Artname}", Berichtstexte.Stand(i));
        var normal = d.Styles["Normal"]!;
        (normal.Font.Name, normal.Font.Size, normal.Font.Color) = (Schriften.Familie, groesse, Schrift);
        (normal.ParagraphFormat.LineSpacingRule, normal.ParagraphFormat.LineSpacing) = (LineSpacingRule.Multiple, 1.15);
        return d;
    }

    private static Section Abschnitt(Document d, double oben)
    {
        var s = d.AddSection();
        s.PageSetup = d.DefaultPageSetup.Clone();
        s.PageSetup.PageFormat = PageFormat.A4;
        (s.PageSetup.LeftMargin, s.PageSetup.RightMargin, s.PageSetup.TopMargin, s.PageSetup.BottomMargin) = (Rand, Rand, oben, 48);
        return s;
    }

    private static PdfDocument Setze(Document d)
    {
        var r = new PdfDocumentRenderer { Document = d };
        r.RenderDocument();
        return r.PdfDocument;
    }

    private static byte[] Fertig(PdfDocument pdf, Berichtsinhalt i)
    {
        if (i.Demo)
            foreach (var seite in pdf.Pages)
                Zeichne(seite, g =>
                {
                    g.RotateAtTransform(-55, new XPoint(Breite / 2, Hoehe / 2));
                    g.DrawString("DEMO", Font(150, fett: true), new XSolidBrush(XColor.FromArgb(46, 128, 128, 128)), new XRect(0, 0, Breite, Hoehe), XStringFormats.Center);
                });
        using var ziel = new MemoryStream();
        pdf.Save(ziel);
        return ziel.ToArray();
    }

    private static void Zeichne(PdfPage seite, Action<XGraphics> arbeit)
    {
        using var g = XGraphics.FromPdfPage(seite, XGraphicsPdfPageOptions.Append);
        arbeit(g);
    }

    private static void Bild(XGraphics g, string name, double x, double y, double breite, double hoehe)
    {
        using var quelle = new MemoryStream(Schriften.Datei(name));
        using var bild = XImage.FromStream(quelle);
        g.DrawImage(bild, x, y, breite, hoehe);
    }

    private static void Rechts(XGraphics g, string text, double groesse, double y) =>
        g.DrawString(text, Font(groesse), new XSolidBrush(Hell), new XRect(Rand, y - groesse, Nutzbreite, groesse * 1.3), XStringFormats.TopRight);

    /// <summary>Grösste Schrift, mit der die Zeile passt.</summary>
    private static XFont Titelschrift(string text, double groesse, double kleinste)
    {
        while (groesse > kleinste && Messe(text, Font(groesse, fett: true)) > Nutzbreite) groesse--;
        return Font(groesse, fett: true);
    }

    private static XSolidBrush Pinsel(Color c) => new(XColor.FromArgb((int)c.R, (int)c.G, (int)c.B));
}
