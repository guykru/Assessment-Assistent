using System.Text.Json;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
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
            PruefeZeichen(inhalt);
            return inhalt.Art == Berichtsart.EineSeite ? EineSeite(inhalt) : Voll(inhalt);
        }
    }

    /// <summary>Zeichen, die Inter nicht hat, wären im PDF leere Kästchen. Word nimmt dafür eine andere Schrift.</summary>
    private static void PruefeZeichen(Berichtsinhalt i)
    {
        i = i.Sichtbar();
        static IEnumerable<string> Texte(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.String => [e.GetString()!],
            JsonValueKind.Array => e.EnumerateArray().SelectMany(Texte),
            JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Texte(p.Value)),
            _ => [],
        };
        foreach (var text in Texte(JsonSerializer.SerializeToElement(i)))
            foreach (var zeichen in text.EnumerateRunes())
                if (zeichen.Value != '\n' && !Schriften.Kann(zeichen))
                    throw new Abgelehnt(422, $"Das Zeichen «{zeichen}» lässt sich im PDF nicht darstellen. Es steht in «{(text.Length > 80 ? text[..80] + "…" : text)}». Bitte ersetzen oder den Bericht als Word-Datei erstellen.");
    }

    /// <summary>Titel von «Eine Seite», für PDF und Word gleich umbrochen.</summary>
    public static (double Groesse, IReadOnlyList<string> Zeilen) Titel(Berichtsinhalt i)
    {
        lock (Einzeln)
        {
            Schriften.Bereitstellen();
            return Titelzeilen(i.Kunde, Berichtstexte.Titelende(i), Nutzbreite, 24, 14, 12);
        }
    }

    /// <summary>Ob «Warum wichtig» und «Was zu tun ist» nebeneinander Platz haben.</summary>
    public static bool Nebeneinander(string warum, string tun, double groesse)
    {
        lock (Einzeln)
        {
            Schriften.Bereitstellen();
            return PaarPasst(warum, tun, groesse);
        }
    }

    /// <summary>Die Schriftgrösse, mit der «Eine Seite» auf eine Seite passt. Lehnt ab, wenn es keine gibt.</summary>
    public static double Groesse(Berichtsinhalt inhalt)
    {
        lock (Einzeln)
        {
            Schriften.Bereitstellen();
            return Passend(inhalt).Groesse;
        }
    }

    private static (PdfDocument Pdf, double Groesse) Passend(Berichtsinhalt i)
    {
        foreach (var groesse in Stufen)
        {
            var pdf = Setze(Seite(i, groesse));
            if (pdf.PageCount == 1) return (pdf, groesse);
        }
        var laengster = i.Gewaehlt.MaxBy(b => b.Begruendung.Length + b.Massnahme.Length);
        throw new Abgelehnt(422, $"Die Texte passen nicht auf eine Seite. Am längsten ist «{laengster?.Titel}». Bitte dort kürzen.");
    }

    private static byte[] EineSeite(Berichtsinhalt i)
    {
        var (pdf, _) = Passend(i);
        Zeichne(pdf.Pages[0], g =>
        {
            Bild(g, "kopf.png", 0, 0, Breite, 149);
            Bild(g, "logo-hell.png", Rand, 30, 110, 22.4);
            Rechts(g, "Die Zweitmeinung", 9.5, 53);
            var (titelgroesse, titel) = Titel(i);
            Titelblock(g, titel, titelgroesse, Rand, 100);
            g.DrawString(Berichtstexte.Stand(i), Font(9.5), new XSolidBrush(Hell), Rand, 120);
            g.DrawString(Berichtstexte.Fuss(i), Font(8.5), Pinsel(Leise), Rand, Hoehe - 24);
        });
        return Fertig(pdf, i);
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
            p.Schreibe(Berichtstexte.Quellenstand(b), Nutzbreite, groesse * 0.9, farbe: Leise);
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

    private const double Normal = 9, Klein = 8.2, Gross = 12;

    private static byte[] Voll(Berichtsinhalt i)
    {
        var d = Neu(i, Normal);
        var s = Abschnitt(d, oben: 74);
        Uebersichtsseite(s, i);
        var seitenumbruch = true;
        foreach (var b in i.Bereiche)
        {
            Bereich(s, b, seitenumbruch || b.Abweichungen.Count > 0);
            seitenumbruch = b.Abweichungen.Count > 0;
        }
        Auswertungen(s, i);
        Stabilitaetsseite(s, i);
        Grundlagen(s, i);

        var pdf = Setze(d);
        // Eine leere Seite von MigraDoc ergäbe einen fehlerhaften Datenstrom, deshalb kommt sie erst hier dazu.
        var titelseite = pdf.InsertPage(0);
        (titelseite.Width, titelseite.Height) = (XUnit.FromPoint(Breite), XUnit.FromPoint(Hoehe));
        Zeichne(titelseite, g => Titelseite(g, i));
        for (var nr = 2; nr <= pdf.PageCount; nr++)
            Zeichne(pdf.Pages[nr - 1], g =>
            {
                g.DrawRectangle(new XSolidBrush(XColor.FromArgb(0x07, 0x0A, 0x04)), 0, 0, Breite, 45);
                Bild(g, "logo-hell.png", Rand, 14, 81, 16.5);
                var kunde = Kuerze(i.Kunde, Nutzbreite - 200, Font(8.6));
                Rechts(g, $"{kunde} · {i.Artname}", 8.6, 26);
                g.DrawString(Berichtstexte.Fuss(i), Font(8.5), Pinsel(Leise), Rand, Hoehe - 24);
                g.DrawString($"Seite {nr} von {pdf.PageCount}", Font(8.5), Pinsel(Leise), new XRect(Rand, Hoehe - 32.5, Nutzbreite, 11), XStringFormats.TopRight);
            });
        return Fertig(pdf, i);
    }

    private static void Titelseite(XGraphics g, Berichtsinhalt i)
    {
        Bild(g, "titel.png", 0, 0, Breite, Hoehe);
        Bild(g, "logo-hell.png", 48, 48, 147, 30);
        g.DrawString("Vertraulich", Font(9.5), new XSolidBrush(Hell), new XRect(48, 50, Breite - 96, 12), XStringFormats.TopRight);
        var (groesse, kunde) = Titelzeilen(i.Kunde, "", Breite - 96, 58, 34, 16);
        Titelblock(g, kunde, groesse, 48, 315);
        g.DrawString("Assessment der Citrix- und", Font(22), Pinsel(Gruen), 48, 358);
        g.DrawString("Microsoft-Umgebung", Font(22), Pinsel(Gruen), 48, 387);
        g.DrawString(i.Artname, Font(11.5), new XSolidBrush(Hell), 48, 422);

        g.DrawLine(new XPen(XColor.FromArgb(0x4A, 0x5A, 0x3A), 0.7), 48, 729, Breite - 48, 729);
        void Angabe(double x, string name, string wert)
        {
            g.DrawString(name, Font(9.5), new XSolidBrush(Hell), x, 754);
            g.DrawString(wert, Font(9.5, fett: true), XBrushes.White, x, 769);
        }
        Angabe(48, "Daten vom", Berichtstexte.Datum(i.DatenVom));
        Angabe(180, "Regelstand", Kuerze(i.Regelstand, 125, Font(9.5, fett: true)));
        Angabe(315, "Gelesene Bereiche", $"{i.Bereiche.Count(b => b.Gelesen)} von {i.Bereiche.Count}");
        var fehlt = i.Bereiche.Where(b => !b.Gelesen).Select(b => b.Name).ToArray();
        if (fehlt.Length > 0)
        {
            var schrift = Font(fehlt.Length > 3 ? 7 : 8.5);
            g.DrawString(Kuerze("Nicht gelesen: " + string.Join(", ", fehlt), Breite - 48 - 315, schrift), schrift, new XSolidBrush(Hell), 315, 784);
        }
        if (i.Demo) g.DrawString("Alle Daten erfunden", Font(8.5), new XSolidBrush(XColor.FromArgb(0x8A, 0x95, 0x7E)), 48, 816);
    }

    private static void Ueberschrift(Section s, string text, bool neueSeite)
    {
        var p = s.Absatz(neueSeite ? 0 : 26, 4);
        (p.Format.PageBreakBefore, p.Format.KeepWithNext, p.Format.OutlineLevel) = (neueSeite, true, OutlineLevel.Level1);
        p.Schreibe(text, Nutzbreite, 18.5, fett: true);
    }

    private static void Zwischentitel(Section s, string text)
    {
        var p = s.Absatz(14, 4);
        p.Format.KeepWithNext = true;
        p.Schreibe(text, Nutzbreite, Gross, fett: true);
    }

    private static Paragraph Text(Section s, string text, double davor = 0, bool leise = false, bool mitNaechstem = false)
    {
        var p = s.Absatz(davor, 3);
        p.Format.KeepWithNext = mitNaechstem;
        p.Schreibe(text, Nutzbreite, leise ? Klein : Normal, farbe: leise ? Leise : null);
        return p;
    }

    /// <summary>Kopfzeile einer Tabelle, wiederholt sich auf jeder Seite.</summary>
    private static Table Tabelle(Section s, double[] anteile, params string[] kopf)
    {
        var t = s.Tabelle(anteile);
        var z = t.Zeile();
        z.HeadingFormat = true; // Kein KeepWith: Damit zählte die erste Zeile zum Kopf und stünde nach jedem Umbruch noch einmal da
        for (var i = 0; i < kopf.Length; i++) z.Cells[i].AddParagraph().Schreibe(kopf[i], anteile[i] * Nutzbreite - 8, Klein, farbe: Leise);
        return t;
    }

    private static void Zelle(Row z, int spalte, string text, double anteil, bool fett = false, bool rechts = false, Color? farbe = null)
    {
        var p = z.Cells[spalte].AddParagraph();
        if (rechts) p.Format.Alignment = ParagraphAlignment.Right;
        p.Schreibe(text, anteil * Nutzbreite - 8, Normal, fett, farbe);
    }

    private static void Uebersichtsseite(Section s, Berichtsinhalt i)
    {
        Ueberschrift(s, "Übersicht", neueSeite: false);
        Text(s, $"{Berichtstexte.Stand(i)} · {Berichtstexte.Kurz(i.Zahlen)}", leise: true);
        double[] breiten = [0.2, 0.08, 0.08, 0.08, 0.12, 0.14, 0.1, 0.2];
        var t = Tabelle(s, breiten, "Bereich", "Hoch", "Mittel", "Tief", "Akzeptiert", "Nicht prüfbar", "Erfüllt", "Gelesen");
        foreach (var b in i.Bereiche)
        {
            var z = t.Zeile();
            Zelle(z, 0, b.Name, breiten[0], fett: true);
            int?[] zahlen = b.Zahlen is { AllesOffen: true } ? new int?[6] : [b.Zahlen?.Hoch, b.Zahlen?.Mittel, b.Zahlen?.Tief, b.Zahlen?.Akzeptiert, b.Zahlen?.NichtPruefbar, b.Zahlen?.Erfuellt];
            for (var n = 0; n < zahlen.Length; n++) Zelle(z, n + 1, zahlen[n]?.ToString() ?? "–", breiten[n + 1], farbe: zahlen[n] is null or 0 ? Leise : null);
            Zelle(z, 7, b.Umfang, breiten[7]);
        }
        if (i.Gewaehlt.Count > 0)
        {
            Zwischentitel(s, "Die wichtigsten Befunde");
            double[] spalten = [0.68, 0.17, 0.15];
            var g = Tabelle(s, spalten, "Befund", "Bereich", "Schwere");
            foreach (var (b, nr) in i.Gewaehlt.Select((b, n) => (b, n + 1)))
            {
                var z = g.Zeile();
                Zelle(z, 0, $"{nr}. {b.Titel}", spalten[0], fett: true);
                Zelle(z, 1, b.Bereich, spalten[1]);
                Zelle(z, 2, $"{Berichtstexte.Zeichen(b.Schwere)} {Berichtstexte.Wort(b.Schwere)}", spalten[2], fett: true, farbe: Farbe(b.Schwere));
            }
        }
        else if (Berichtstexte.Offen(i.Zahlen) == 0)
        {
            var (titel, text) = Berichtstexte.OhneBefund(i.Zahlen);
            Zwischentitel(s, titel);
            Text(s, text);
        }
    }

    private static void Bereich(Section s, Berichtsbereich b, bool neueSeite)
    {
        Ueberschrift(s, b.Name, neueSeite);
        Text(s, Berichtstexte.Kopf(b), leise: true, mitNaechstem: true);
        if (b.Grundlage is { } grundlage) Text(s, grundlage, mitNaechstem: true);
        if (Berichtstexte.Aussage(b) is { Length: > 0 } satz) Text(s, satz, 2);
        foreach (var x in b.Abweichungen) Befund(s, x);
        if (b.NichtPruefbar.Count > 0)
        {
            Zwischentitel(s, "Nicht prüfbar");
            double[] breiten = [0.46, 0.54];
            var lang = b.NichtPruefbar.Where(l => Zeilen(l.Grund, breiten[1] * Nutzbreite - 8, Font(Normal)) > HoechstensZeilen).ToArray();
            if (lang.Length < b.NichtPruefbar.Count)
            {
                var t = Tabelle(s, breiten, "Regel", "Grund");
                foreach (var l in b.NichtPruefbar.Except(lang))
                {
                    var z = t.Zeile();
                    Zelle(z, 0, l.Titel, breiten[0]);
                    z.Cells[0].AddParagraph().Schreibe(Berichtstexte.Herkunft(l), breiten[0] * Nutzbreite - 8, Klein, farbe: Leise);
                    Zelle(z, 1, l.Grund, breiten[1]);
                }
            }
            foreach (var l in lang)
            {
                Benannt(s, l.Titel + ": ", l.Grund);
                Text(s, Berichtstexte.Herkunft(l), leise: true);
            }
        }
        Liste(s, "Erfüllt", Berichtstexte.ErfuelltSatz, b.Erfuellt);
        Liste(s, "Unter der Schwelle", Berichtstexte.UnterSchwelleSatz, b.UnterSchwelle ?? []);
        Liste(s, "Nicht anwendbar", Berichtstexte.NichtAnwendbarSatz, b.NichtAnwendbar);
        Tabellen(s, b.Auswertungen ?? []);
    }

    private static void Liste(Section s, string titel, string satz, IReadOnlyList<Regelzeile> punkte)
    {
        if (punkte.Count == 0) return;
        Zwischentitel(s, titel);
        Text(s, satz, leise: true, mitNaechstem: true);
        foreach (var punkt in punkte)
        {
            var p = s.Absatz(0, 1.5);
            (p.Format.LeftIndent, p.Format.FirstLineIndent) = (10, -10);
            p.Schreibe("•  " + Berichtstexte.Zusatz(punkt) + "  ", Nutzbreite - 12, Normal);
            p.Schreibe(Berichtstexte.Herkunft(punkt), Nutzbreite - 12, Klein, farbe: Leise);
        }
    }

    private static void Benannt(Section s, string name, string text)
    {
        var p = s.Absatz(5, 2);
        p.Schreibe(name, Nutzbreite, Normal, fett: true);
        p.Schreibe(text, Nutzbreite, Normal);
    }

    /// <summary>Ein Befund bleibt auf einer Seite zusammen, solange seine Texte dafür kurz genug sind.</summary>
    private static void Befund(Section s, Berichtsbefund b)
    {
        double[] breiten = [0.25, 0.25, 0.35, 0.15];
        var zusatz = new List<(string Name, string Text)>();
        string Wert(string name, string text, double anteil)
        {
            if (Zeilen(text, anteil * Nutzbreite - 8, Font(Normal)) <= 8) return text.Length > 0 ? text : "–";
            zusatz.Add((name + ": ", text));
            return "siehe unten";
        }
        var (gelesen, vorgabe) = (Wert("Gelesen", b.Gelesen, breiten[0]), Wert(Berichtstexte.Vorgabekopf(b), b.Vorgabe, breiten[1]));
        if (Berichtstexte.Namen(b) is { } namen) zusatz.Add((Berichtstexte.Namenkopf(b), namen));
        if (Berichtstexte.Systeme(b) is { } systeme) zusatz.Add(("Betroffene Systeme: ", systeme));
        if (b.Luecken.Length > 0) zusatz.Add((Berichtstexte.Lueckenkopf(b), b.Luecken));
        if (b.AkzeptiertWeil is { } weil) zusatz.Add(("Bewusst akzeptiert: ", weil));

        var t = s.Tabelle(breiten);
        t.Format.SpaceBefore = 0;
        var kopf = t.Zeile(linie: false, innen: 3);
        kopf.TopPadding = 14;
        Befundtitel(kopf, b.Titel, b.Schwere, Gross, 3);
        void Dreierzeile(Row z, string links, string mitte, string rechts, double groesse, Color? farbe)
        {
            z.Cells[2].MergeRight = 1;
            z.Cells[0].AddParagraph().Schreibe(links, breiten[0] * Nutzbreite - 8, groesse, farbe: farbe);
            z.Cells[1].AddParagraph().Schreibe(mitte, breiten[1] * Nutzbreite - 8, groesse, farbe: farbe);
            z.Cells[2].AddParagraph().Schreibe(rechts, Nutzbreite / 2 - 8, groesse, farbe: farbe);
        }
        Dreierzeile(t.Zeile(), "Gelesen", Berichtstexte.Vorgabekopf(b), "Betroffen", Klein, Leise);
        Dreierzeile(t.Zeile(), gelesen, vorgabe, Berichtstexte.Betroffen(b), Normal, null);

        if (PaarPasst(b.Begruendung, b.Massnahme, Normal) && zusatz.Sum(z => Zeilen(z.Name + z.Text, Nutzbreite, Font(Normal, fett: true))) <= HoechstensZeilen / 2)
        {
            var abstand = t.Zeile(linie: false, innen: 0);
            (abstand.HeightRule, abstand.Height) = (RowHeightRule.Exactly, 6);
            var paar = t.Zeile(linie: false, innen: 1);
            (paar.Cells[0].MergeRight, paar.Cells[2].MergeRight) = (1, 1);
            Paar(paar.Cells[0], paar.Cells[2], b.Begruendung, b.Massnahme, Normal);
            foreach (var (name, text) in zusatz)
            {
                var z = Ganz(t);
                z.Schreibe(name, Nutzbreite - 6, Normal, fett: true);
                z.Schreibe(text, Nutzbreite - 6, Normal);
            }
            Ganz(t).Schreibe(Berichtstexte.Herkunft(b), Nutzbreite, Klein, farbe: Leise);
            var letzte = t.Rows[t.Rows.Count - 1];
            letzte.BottomPadding = 9;
            Unterstreiche(letzte);
        }
        else
        {
            s.Spaltenpaar(b.Begruendung, b.Massnahme, Normal);
            foreach (var (name, text) in zusatz) Benannt(s, name, text);
            var p = Text(s, Berichtstexte.Herkunft(b), 5, leise: true);
            p.Format.Borders.Bottom = new Border { Width = 0.6, Color = Linie };
            p.Format.Borders.DistanceFromBottom = 9;
        }
        t.Rows[0].KeepWith = t.Rows.Count - 1;
        if (b.KiAnalyse is not { } analyse) return;
        var absaetze = Berichtstexte.KiAnalyse(analyse);
        foreach (var (absatz, n) in absaetze.Select((a, n) => (a, n)))
        {
            // Nur die Kennzeichnung und ein Titel brauchen ihren nächsten Absatz. Alles zusammenzuhalten, ginge bei langen Antworten nicht.
            var p = Balken(s, letzter: n == absaetze.Count - 1, mitNaechstem: n == 0 || absatz.Text.Length == 0);
            if (n == 0) p.Format.SpaceBefore = 8;
            if (absatz.Fett.Length > 0) p.Schreibe(absatz.Fett, Nutzbreite - 14, Normal, fett: true);
            if (absatz.Text.Length > 0) p.Schreibe(absatz.Text, Nutzbreite - 14, n == 0 ? Klein : Normal, farbe: n == 0 ? Leise : null);
        }
    }

    /// <summary>Ein Absatz mit Balken am Rand: So sieht im Bericht aus, was von der KI stammt.</summary>
    private static Paragraph Balken(Section s, bool letzter, bool mitNaechstem)
    {
        var p = s.Absatz(0, letzter ? 10 : 0);
        p.Format.LeftIndent = 12;
        p.Format.Borders.Left = new Border { Width = 2.4, Color = Grau };
        p.Format.Borders.DistanceFromLeft = 10;
        p.Format.KeepWithNext = mitNaechstem;
        return p;
    }

    private static Paragraph Ganz(Table t)
    {
        var z = t.Zeile(linie: false, innen: 2);
        z.TopPadding = 5;
        z.Cells[0].MergeRight = 3;
        return z.Cells[0].AddParagraph();
    }

    private static void Auswertungen(Section s, Berichtsinhalt i)
    {
        if (i.Auswertungen is not { } teile) return;
        Ueberschrift(s, Berichtstexte.UmgebungTitel, neueSeite: true);
        Text(s, Berichtstexte.UmgebungSatz, leise: true, mitNaechstem: true);
        Tabellen(s, teile);
    }

    private static void Tabellen(Section s, IReadOnlyList<Auswertungsteil> teile)
    {
        foreach (var a in teile)
        {
            Zwischentitel(s, a.Titel);
            if (a.Einleitung.Length > 0) Text(s, a.Einleitung, leise: true, mitNaechstem: a.Zeilen.Count > 0);
            foreach (var l in a.Luecken) Text(s, Berichtstexte.Luecke + l, mitNaechstem: a.Zeilen.Count > 0);
            var breiten = Berichtstexte.Spalten(a);
            var lang = a.Zeilen.Where(z => z.Select((text, n) => Zeilen(text, breiten[n] * Nutzbreite - 8, Font(Normal))).Max() > HoechstensZeilen).ToArray();
            if (lang.Length < a.Zeilen.Count)
            {
                var t = Tabelle(s, breiten, [.. a.Spalten]);
                foreach (var zeile in a.Zeilen.Except(lang))
                {
                    var z = t.Zeile();
                    for (var n = 0; n < zeile.Count; n++) Zelle(z, n, zeile[n], breiten[n]);
                }
            }
            foreach (var zeile in lang)
                for (var n = 0; n < zeile.Count; n++) Benannt(s, a.Spalten[n] + ": ", zeile[n]);
            if (a.Fussnote.Length > 0) Text(s, a.Fussnote, 4, leise: true);
        }
    }

    private static void Stabilitaetsseite(Section s, Berichtsinhalt i)
    {
        Ueberschrift(s, "Stabilität", neueSeite: true);
        if (i.Stabilitaet is not { } st)
            Text(s, Berichtstexte.OhneEreignisse);
        else
        {
            Text(s, Berichtstexte.Kopf(st), leise: true, mitNaechstem: true);
            if (st.Oben.Count == 0) Text(s, st.Ruhig);
            else
            {
                double[] breiten = [0.64, 0.14, 0.11, 0.11];
                var t = Tabelle(s, breiten, "Häufigste Ereignisse", "Schwere", "Anzahl", "Worker");
                foreach (var h in st.Oben)
                {
                    var z = t.Zeile();
                    Zelle(z, 0, h.Text, breiten[0], fett: true);
                    if (h.Modul.Length > 0) z.Cells[0].AddParagraph().Schreibe(Berichtstexte.Verbindung(h), breiten[0] * Nutzbreite - 8, Klein, farbe: Leise);
                    Zelle(z, 1, $"{Berichtstexte.Zeichen(h.Schwere)} {Berichtstexte.Wort(h.Schwere)}", breiten[1], fett: true, farbe: Farbe(h.Schwere));
                    Zelle(z, 2, h.Anzahl.ToString(), breiten[2]);
                    Zelle(z, 3, h.Worker.ToString(), breiten[3]);
                }
            }
            if (st.Oben.Count > 0 && st.NichtPruefbar > 0) Text(s, st.Offen, 5);
            Text(s, Berichtstexte.Schwelle(st.Schwellen), 5, leise: true);
        }
        if (i.Ki.Count == 0) return;
        Zwischentitel(s, "Ereignisse ohne geprüfte Regel");
        foreach (var k in i.Ki)
        {
            Paragraph Absatz(bool letzter = false) => Balken(s, letzter, mitNaechstem: !letzter);
            var kopf = Absatz();
            kopf.Schreibe(Berichtstexte.Kopf(k), Nutzbreite - 14, Normal, fett: true);
            kopf.Schreibe(Berichtstexte.Menge(k), Nutzbreite - 14, Normal);
            Absatz().Schreibe("Mögliche Ursache: " + k.Ursache, Nutzbreite - 14, Normal);
            Absatz().Schreibe("Empfehlung: " + k.Empfehlung, Nutzbreite - 14, Normal);
            Absatz(letzter: true).Schreibe(Berichtstexte.KiHinweis, Nutzbreite - 14, Klein, farbe: Leise);
        }
    }

    private static void Grundlagen(Section s, Berichtsinhalt i)
    {
        Ueberschrift(s, "Grundlagen", neueSeite: false);
        Zwischentitel(s, "Was gelesen wurde");
        var t = s.Tabelle(0.4, 0.6);
        foreach (var (bereiche, umfang) in Berichtstexte.Gelesenes(i))
        {
            var z = t.Zeile();
            Zelle(z, 0, bereiche, 0.4);
            Zelle(z, 1, umfang, 0.6);
        }
        foreach (var satz in Berichtstexte.Einschraenkungen(i)) Text(s, satz, 3, leise: true);
        Zwischentitel(s, "So wurde bewertet");
        Text(s, Berichtstexte.SoBewertet(i));
        if (i.Listenhinweis is { } hinweis) Text(s, hinweis, 3, leise: true);
        if (i.Quellen.Count == 0) return;
        Zwischentitel(s, "Quellen");
        foreach (var (quelle, nr) in i.Quellen.Select((q, n) => (q, n + 1)))
        {
            var p = s.Absatz(0, 2);
            p.Schreibe($"[{nr}] ", Nutzbreite, Normal);
            p.Verweise(quelle, Berichtstexte.Adresse(quelle), Nutzbreite - 24, Normal);
        }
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

    /// <param name="unten">Grundlinie der letzten Zeile.</param>
    private static void Titelblock(XGraphics g, IReadOnlyList<string> zeilen, double groesse, double x, double unten)
    {
        for (var n = 0; n < zeilen.Count; n++) g.DrawString(zeilen[n], Font(groesse, fett: true), XBrushes.White, x, unten - (zeilen.Count - 1 - n) * groesse * 1.2);
    }

    private static XSolidBrush Pinsel(Color c) => new(XColor.FromArgb((int)c.R, (int)c.G, (int)c.B));
}
