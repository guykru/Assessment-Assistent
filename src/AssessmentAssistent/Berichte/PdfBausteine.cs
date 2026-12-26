using AssessmentAssistent.Regeln;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using PdfSharp.Drawing;

namespace AssessmentAssistent.Berichte;

/// <summary>Farben, Masse und wiederkehrende Teile der PDF-Berichte. Alle Masse in Punkt.</summary>
public static class PdfBausteine
{
    public const double Breite = 595.28, Hoehe = 841.89, Rand = 46.5, Nutzbreite = Breite - 2 * Rand;
    /// <summary>Innenabstand der Spalte rechts vom grünen Strich.</summary>
    private const double Abstand = 12;
    /// <summary>Eine Tabellenzeile bricht nie um. Höhere Texte stehen deshalb als Absätze da, sonst wären sie abgeschnitten.</summary>
    public const int HoechstensZeilen = 25;

    public static readonly Color Schrift = new(0x12, 0x16, 0x0E), Leise = new(0x5C, 0x66, 0x52), Linie = new(0xDD, 0xE1, 0xD8), Gruen = new(0x92, 0xD9, 0x3F), Grau = new(0x8A, 0x95, 0x7E);

    public static Color Farbe(Schwere s) => s switch { Schwere.Hoch => new(0xB3, 0x26, 0x1E), Schwere.Mittel => new(0x8A, 0x5A, 0x00), _ => new(0x2B, 0x5F, 0xB0) };

    public static XFont Font(double groesse, bool fett = false) => new(Schriften.Familie, groesse, fett ? XFontStyleEx.Bold : XFontStyleEx.Regular);

    public static double Messe(string text, XFont schrift)
    {
        using var g = XGraphics.CreateMeasureContext(new XSize(Breite, Hoehe), XGraphicsUnit.Point, XPageDirection.Downwards);
        return g.MeasureString(text, schrift).Width;
    }

    /// <summary>Teilt den Text dort, wo eine neue Zeile nötig ist: bei Zeilenumbrüchen und in Wörtern, die breiter als die Spalte sind. Alles andere bricht MigraDoc selbst um.</summary>
    public static IReadOnlyList<string> Umbruch(string text, double breite, XFont schrift)
    {
        using var g = XGraphics.CreateMeasureContext(new XSize(Breite, Hoehe), XGraphicsUnit.Point, XPageDirection.Downwards);
        var teile = new List<string>();
        foreach (var absatz in text.Split('\n'))
        {
            var zeile = "";
            foreach (var wort in absatz.Split(' '))
            {
                var rest = wort;
                while (rest.Length > 1 && g.MeasureString(rest, schrift).Width > breite)
                {
                    int passt = 1, zuviel = rest.Length;
                    while (zuviel - passt > 1)
                    {
                        var mitte = (passt + zuviel) / 2;
                        if (g.MeasureString(rest[..mitte], schrift).Width <= breite) passt = mitte; else zuviel = mitte;
                    }
                    if (char.IsHighSurrogate(rest[passt - 1])) passt = passt > 1 ? passt - 1 : 2;
                    teile.Add(zeile + rest[..passt]);
                    (zeile, rest) = ("", rest[passt..]);
                }
                zeile += rest + " ";
            }
            teile.Add(zeile[..^1]);
        }
        return teile;
    }

    /// <summary>So viele Zeilen braucht der Text in dieser Spalte.</summary>
    public static int Zeilen(string text, double breite, XFont schrift) => Zeilenweise(text, breite, schrift).Count;

    /// <summary>Der Text, wie er in dieser Spalte umbricht.</summary>
    public static IReadOnlyList<string> Zeilenweise(string text, double breite, XFont schrift)
    {
        using var g = XGraphics.CreateMeasureContext(new XSize(Breite, Hoehe), XGraphicsUnit.Point, XPageDirection.Downwards);
        var leer = g.MeasureString(" ", schrift).Width;
        var zeilen = new List<string>();
        foreach (var teil in Umbruch(text, breite, schrift))
        {
            var (x, zeile) = (0d, new List<string>());
            foreach (var wort in teil.Split(' '))
            {
                var w = g.MeasureString(wort, schrift).Width;
                if (x > 0 && x + w > breite)
                {
                    zeilen.Add(string.Join(' ', zeile));
                    (x, zeile) = (0, []);
                }
                zeile.Add(wort);
                x += w + leer;
            }
            zeilen.Add(string.Join(' ', zeile));
        }
        return zeilen;
    }

    /// <summary>Setzt Text so in den Absatz, dass kein Wort über die Spalte hinausläuft.</summary>
    public static FormattedText Schreibe(this Paragraph p, string text, double breite, double groesse, bool fett = false, Color? farbe = null) =>
        Fuelle(p.AddFormattedText(), text, breite, groesse, fett, farbe);

    public static void Verweise(this Paragraph p, string quelle, string text, double breite, double groesse)
    {
        var f = Fuelle(p.AddHyperlink(quelle, HyperlinkType.Web).AddFormattedText(), text, breite, groesse, false, Leise);
        f.Underline = Underline.Single;
    }

    private static FormattedText Fuelle(FormattedText f, string text, double breite, double groesse, bool fett, Color? farbe)
    {
        f.Font.Size = groesse;
        f.Font.Bold = fett;
        if (farbe is { } c) f.Font.Color = c;
        var teile = Umbruch(text, breite, Font(groesse, fett));
        for (var i = 0; i < teile.Count; i++)
        {
            if (i > 0) f.AddLineBreak();
            f.AddText(teile[i]);
        }
        return f;
    }

    public static Paragraph Absatz(this Section s, double davor = 0, double danach = 0)
    {
        var p = s.AddParagraph();
        (p.Format.SpaceBefore, p.Format.SpaceAfter) = (davor, danach);
        return p;
    }

    /// <summary>Tabelle ohne Rahmen und ohne Innenabstand links. Die Breiten sind Anteile der Seite.</summary>
    public static Table Tabelle(this Section s, params double[] anteile)
    {
        var t = s.AddTable();
        (t.LeftPadding, t.RightPadding) = (0, 6);
        foreach (var a in anteile) t.AddColumn(Unit.FromPoint(a * Nutzbreite));
        return t;
    }

    public static Row Zeile(this Table t, bool linie = true, double innen = 4)
    {
        var z = t.AddRow();
        (z.TopPadding, z.BottomPadding) = (innen, innen);
        if (linie) Unterstreiche(z);
        return z;
    }

    public static void Unterstreiche(Row z) => (z.Borders.Bottom.Width, z.Borders.Bottom.Color) = (0.6, Linie);

    /// <summary>Titel links, Schwere mit Zeichen und Wort rechts.</summary>
    public static void Befundtitel(Row z, string titel, Schwere schwere, double groesse, int letzte)
    {
        z.Cells[0].MergeRight = letzte - 1;
        z.Cells[0].AddParagraph().Schreibe(titel, Nutzbreite * 0.85 - 8, groesse, fett: true);
        z.Table!.Columns[letzte].RightPadding = 0;
        var p = z.Cells[letzte].AddParagraph();
        p.Format.Alignment = ParagraphAlignment.Right;
        p.Schreibe($"{Berichtstexte.Zeichen(schwere)} {Berichtstexte.Wort(schwere)}", Nutzbreite, groesse * 0.82, fett: true, Farbe(schwere));
        z.Cells[letzte].VerticalAlignment = VerticalAlignment.Center;
    }

    /// <summary>«Warum wichtig» und «Was zu tun ist» nebeneinander, sehr lange Texte untereinander.</summary>
    public static void Spaltenpaar(this Section s, string warum, string tun, double groesse)
    {
        if (!PaarPasst(warum, tun, groesse))
        {
            foreach (var (titel, text) in new[] { ("Warum wichtig", warum), ("Was zu tun ist", tun) })
            {
                var kopf = s.Absatz(6);
                kopf.Format.KeepWithNext = true;
                kopf.Schreibe(titel, Nutzbreite, groesse, fett: true);
                s.Absatz().Schreibe(text, Nutzbreite, groesse);
            }
            return;
        }
        var z = s.Tabelle(0.5, 0.5).Zeile(linie: false, innen: 1);
        Paar(z.Cells[0], z.Cells[1], warum, tun, groesse);
    }

    private const double Links = Nutzbreite / 2 - 14, Rechts = Nutzbreite / 2 - Abstand - 6;

    public static bool PaarPasst(string warum, string tun, double groesse) => Math.Max(Zeilen(warum, Links, Font(groesse)), Zeilen(tun, Rechts, Font(groesse))) <= HoechstensZeilen;

    /// <summary>Zwei Zellen, je halb so breit wie die Seite, mit dem grünen Strich dazwischen.</summary>
    public static void Paar(Cell links, Cell rechts, string warum, string tun, double groesse)
    {
        void Fuelle(Cell c, string titel, string text, double breite)
        {
            c.AddParagraph().Schreibe(titel, breite, groesse, fett: true);
            c.AddParagraph().Schreibe(text, breite, groesse);
        }
        Fuelle(links, "Warum wichtig", warum, Links);
        Fuelle(rechts, "Was zu tun ist", tun, Rechts);
        rechts.Format.LeftIndent = Abstand;
        (rechts.Borders.Left.Width, rechts.Borders.Left.Color) = (2.4, Gruen);
    }

    /// <summary>
    /// Setzt einen Titel so gross wie möglich auf eine Zeile, sonst auf zwei. Reicht auch das nicht, wird «name» gekürzt. «ende» steht immer ganz da.
    /// </summary>
    /// <param name="zweizeilig">Grösste Schrift für zwei Zeilen.</param>
    public static (double Groesse, IReadOnlyList<string> Zeilen) Titelzeilen(string name, string ende, double breite, double gross, double zweizeilig, double klein)
    {
        for (var g = gross; g > zweizeilig; g--)
            if (Messe(name + ende, Font(g, fett: true)) <= breite) return (g, [name + ende]);
        for (var g = zweizeilig; g > klein; g--)
            if (Zeilenweise(name + ende, breite, Font(g, fett: true)) is { Count: <= 2 } zeilen) return (g, zeilen);
        var schrift = Font(klein, fett: true);
        var text = name + ende;
        while (name.Length > 1 && Zeilenweise(text, breite, schrift).Count > 2) (name, text) = (name[..^1], name[..^1].TrimEnd() + "…" + ende);
        return (klein, Zeilenweise(text, breite, schrift));
    }

    /// <summary>Ersetzt eine Zeile, die nicht passt, durch eine kürzere mit «…».</summary>
    public static string Kuerze(string text, double breite, XFont schrift)
    {
        if (Messe(text, schrift) <= breite) return text;
        while (text.Length > 1 && Messe(text + "…", schrift) > breite) text = text[..^1];
        return text.TrimEnd() + "…";
    }
}
