using AssessmentAssistent.Akten;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;

namespace AssessmentAssistent.Tests;

public sealed class WordBerichtTests
{
    private static Berichtsinhalt Muster(Berichtsart art, params Berichtsbefund[] befunde)
    {
        if (befunde.Length == 0) befunde = [Berichtsmuster.Befund(1), Berichtsmuster.Befund(2, Schwere.Mittel) with { AkzeptiertWeil = "Ein anderer Dienst prüft." }, Berichtsmuster.Befund(3, Schwere.Tief)];
        return art == Berichtsart.Voll ? Berichtsmuster.Voll(befunde) : Berichtsmuster.EineSeite(befunde);
    }

    private static T Oeffne<T>(Berichtsinhalt inhalt, Func<WordprocessingDocument, T> lies)
    {
        var datei = WordBericht.Erstelle(inhalt);
        if (Environment.GetEnvironmentVariable("PDF_ABLEGEN") is { } ordner)
            File.WriteAllBytes(Path.Combine(ordner, $"{inhalt.Art}-{inhalt.Gewaehlt.Count}-{inhalt.Demo}-{datei.Length}.docx"), datei);
        using var d = WordprocessingDocument.Open(new MemoryStream(datei), false);
        return lies(d);
    }

    private static string Text(Berichtsinhalt inhalt) => Oeffne(inhalt, d => string.Join("\n", d.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>().Select(p => p.InnerText)));

    private static void Gueltig(Berichtsinhalt inhalt) =>
        Assert.Empty(Oeffne(inhalt, d => new OpenXmlValidator(FileFormatVersions.Microsoft365).Validate(d).Select(f => $"{f.Path?.XPath}: {f.Description}").ToArray()));

    [Theory]
    [InlineData(Berichtsart.EineSeite, false)]
    [InlineData(Berichtsart.EineSeite, true)]
    [InlineData(Berichtsart.Voll, false)]
    [InlineData(Berichtsart.Voll, true)]
    public void Datei_ist_gueltig(Berichtsart art, bool demo) => Gueltig(Muster(art) with { Demo = demo });

    [Fact]
    public void Nicht_gelesene_Bereiche_zeigen_keine_Nullen_und_Akzeptierte_haben_eine_Spalte()
    {
        var inhalt = Muster(Berichtsart.Voll);
        string[] Zeile(Zahlen z) => Oeffne(inhalt with { Bereiche = [inhalt.Bereiche[0] with { Name = "Probebereich", Umfang = "Umfang", Zahlen = z }] },
            d => d.MainDocumentPart!.Document!.Body!.Descendants<TableRow>().Select(r => r.Elements<TableCell>().Select(c => c.InnerText).ToArray()).First(r => r[0] == "Probebereich"));
        Assert.Equal(["Probebereich", "–", "–", "–", "–", "–", "–", "Umfang"], Zeile(new(0, 0, 0, 0, 0, 0, 4)));
        Assert.Equal(["Probebereich", "1", "0", "0", "2", "3", "5", "Umfang"], Zeile(new(1, 0, 0, 3, 5, 2, 4)));
    }

    [Fact]
    public void Befund_nennt_die_Konten() => Assert.Contains("Namen: a.beispiel, svc-sql und 7 weitere",
        Text(Muster(Berichtsart.Voll, Berichtsmuster.Befund(1) with { Einzelheiten = ["a.beispiel", "svc-sql"], WeitereEinzelheiten = 7 })));

    [Fact]
    public void KiAnalyse_steht_gekennzeichnet_beim_Befund()
    {
        var inhalt = Muster(Berichtsart.Voll, Berichtsmuster.Befund(1) with { KiAnalyse = Berichtsmuster.Analyse });
        Gueltig(inhalt);
        Assert.All(Berichtsmuster.Analysesaetze, s => Assert.Contains(s, Text(inhalt)));
        Assert.DoesNotContain("Nachfrage", Text(inhalt));
        Assert.DoesNotContain("KI-Vermutung", Text(Muster(Berichtsart.EineSeite, Berichtsmuster.Befund(1) with { KiAnalyse = Berichtsmuster.Analyse })));
    }

    [Theory]
    [InlineData(Berichtsart.EineSeite)]
    [InlineData(Berichtsart.Voll)]
    public void Word_und_PDF_sagen_dasselbe(Berichtsart art)
    {
        var inhalt = Muster(art, Berichtsmuster.Befund(1), Berichtsmuster.Befund(2, Schwere.Mittel) with { AkzeptiertWeil = "Ein anderer Dienst prüft." }, Berichtsmuster.Befund(3, Schwere.Tief) with { Erfahrungswert = true });
        var selten = new Regelzeile("Programm stürzt ab", "EVT-901", 1, new(2026, 12, 6), "9-mal auf 2 Workern") { Erfahrungswert = true };
        if (art == Berichtsart.Voll) inhalt = inhalt with { Bereiche = [.. inhalt.Bereiche.Select(b => b.Name == "Ereignisse" ? b with { UnterSchwelle = [selten] } : b)] };
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(PdfBericht.Erstelle(inhalt));
        string Dicht(string t) => t.Replace(" ", "").Replace("\n", "");
        var texte = new[] { Dicht(string.Concat(pdf.GetPages().SelectMany(s => s.Letters).Select(b => b.Value))), Dicht(Text(inhalt)) };
        List<string> aussagen = [Berichtstexte.Kurz(inhalt.Zahlen)];
        foreach (var b in art == Berichtsart.Voll ? inhalt.Bereiche[0].Abweichungen : inhalt.Gewaehlt)
            aussagen.AddRange([b.Titel, b.Begruendung, b.Massnahme, Berichtstexte.Wort(b.Schwere), Berichtstexte.Adresse(inhalt.Quellen[b.Quelle - 1]), art == Berichtsart.Voll ? "" : Berichtstexte.Quellenstand(b)]);
        if (art == Berichtsart.Voll) aussagen.AddRange([Berichtstexte.UnterSchwelleSatz, Berichtstexte.Zusatz(selten), Berichtstexte.Herkunft(selten)]);
        foreach (var (bereiche, umfang) in Berichtstexte.Gelesenes(inhalt)) aussagen.AddRange([bereiche, umfang]);
        if (art == Berichtsart.Voll)
        {
            foreach (var b in inhalt.Bereiche[0].Abweichungen) aussagen.AddRange([Berichtstexte.Vorgabekopf(b), Berichtstexte.Betroffen(b), Berichtstexte.Herkunft(b), b.AkzeptiertWeil ?? ""]);
            foreach (var b in inhalt.Bereiche) aussagen.AddRange([b.Name, Berichtstexte.Kopf(b), Berichtstexte.Aussage(b), .. b.NichtPruefbar.SelectMany(l => new[] { l.Titel, l.Grund, Berichtstexte.Herkunft(l) }), .. b.Erfuellt.Select(l => l.Titel), .. b.Erfuellt.Select(Berichtstexte.Herkunft), .. b.Einschraenkungen]);
            aussagen.Add(Berichtstexte.UmgebungTitel);
            foreach (var a in inhalt.Auswertungen!) aussagen.AddRange([a.Titel, a.Einleitung, a.Fussnote, .. a.Luecken, .. a.Spalten, .. a.Zeilen.SelectMany(z => z)]);
            aussagen.AddRange([Berichtstexte.Kopf(inhalt.Stabilitaet!), Berichtstexte.Schwelle(inhalt.Schwellen), Berichtstexte.SoBewertet(inhalt), "auffällig in Verbindung mit beispiel-addin.dll",
                "Application Hang, ID 1002 · 11-mal auf 2 Workern", inhalt.Ki[0].Ursache, inhalt.Ki[0].Empfehlung, Berichtstexte.KiHinweis]);
        }
        Assert.All(aussagen, a => Assert.All(texte, t => Assert.Contains(Dicht(a), t)));
    }

    [Theory]
    [InlineData(Berichtsart.EineSeite)]
    [InlineData(Berichtsart.Voll)]
    public void Steuerzeichen_machen_die_Datei_nicht_kaputt(Berichtsart art)
    {
        var inhalt = Muster(art, Berichtsmuster.Befund(1) with { Titel = "Vor\u0007\u0000nach", Begruendung = "Eins\nZwei\uFFFF" }) with { Kunde = "A\u0001 & <B>" };
        Gueltig(inhalt);
        Assert.Contains("Vornach", Text(inhalt));
    }

    [Fact]
    public void Text_mit_spitzen_Klammern_bleibt_Text()
    {
        var inhalt = Muster(Berichtsart.Voll, Berichtsmuster.Befund(1) with { Massnahme = "<w:p>Wert & «mehr»</w:p>" });
        Assert.Contains("<w:p>Wert & «mehr»</w:p>", Text(inhalt));
    }

    [Theory]
    [InlineData(Berichtsart.EineSeite)]
    [InlineData(Berichtsart.Voll)]
    public void Demo_traegt_das_Wasserzeichen_auch_auf_der_ersten_Seite(Berichtsart art)
    {
        static int Zeichen(Berichtsinhalt i) => Oeffne(i, d =>
        {
            var kopfzeilen = d.MainDocumentPart!.Document!.Body!.Descendants<HeaderReference>().ToArray();
            Assert.NotEmpty(kopfzeilen);
            return kopfzeilen.Count(h => ((HeaderPart)d.MainDocumentPart.GetPartById(h.Id!)).Header!.OuterXml.Contains("string=\"DEMO\"")) == kopfzeilen.Length ? kopfzeilen.Length : 0;
        });
        Assert.Equal(art == Berichtsart.Voll ? 2 : 1, Zeichen(Muster(art) with { Demo = true }));
        Assert.Equal(0, Zeichen(Muster(art)));
    }

    [Fact]
    public void Ueberschriften_sind_echte_Formatvorlagen() => Oeffne(Muster(Berichtsart.Voll), d =>
    {
        var haupt = d.MainDocumentPart!;
        string[] Mit(string vorlage) => [.. haupt.Document!.Body!.Descendants<Paragraph>().Where(p => p.ParagraphProperties?.ParagraphStyleId?.Val == vorlage).Select(p => p.InnerText)];
        Assert.Equal(["Übersicht", "Defender", "FSLogix", "Versionen", "Ereignisse", "Active Directory", "Entra ID", "Umgebung und Betrieb", "Stabilität", "Grundlagen"], Mit("Heading1"));
        Assert.Contains(Mit("Heading2"), t => t.StartsWith("Echtzeitschutz 1 ist ausgeschaltet"));
        Assert.Equal(["heading 1", "heading 2"], haupt.StyleDefinitionsPart!.Styles!.Elements<Style>().Where(s => s.StyleId!.Value!.StartsWith("Heading")).Select(s => s.StyleName!.Val!.Value));
        return 0;
    });

    [Fact]
    public void Quellen_sind_echte_Links_und_Seitenzahlen_Felder() => Oeffne(Muster(Berichtsart.Voll), d =>
    {
        Assert.Contains(d.MainDocumentPart!.HyperlinkRelationships, l => l.Uri.ToString() == Berichtsmuster.Quellen[0]);
        Assert.Contains(d.MainDocumentPart.FooterParts, f => f.Footer!.OuterXml.Contains("NUMPAGES"));
        return 0;
    });

    [Fact]
    public void Lange_Texte_auf_einer_Seite_sind_kleiner()
    {
        static string Groesse(Berichtsinhalt i) => Oeffne(i, d => d.MainDocumentPart!.StyleDefinitionsPart!.Styles!.DocDefaults!.Descendants<FontSize>().Single().Val!.Value!);
        var warum = string.Concat(Enumerable.Repeat("Wort und ", 56));
        Assert.Equal("20", Groesse(Muster(Berichtsart.EineSeite)));
        Assert.Equal("17", Groesse(Muster(Berichtsart.EineSeite, [.. Enumerable.Range(1, 3).Select(n => Berichtsmuster.Befund(n, warum: warum))])));
    }

    [Theory]
    [InlineData(60, true)]
    [InlineData(3000, false)]
    public void Sehr_lange_Texte_stehen_untereinander_wie_im_PDF(int laenge, bool nebeneinander)
    {
        var inhalt = Muster(Berichtsart.EineSeite, Berichtsmuster.Befund(1, warum: string.Concat(Enumerable.Repeat("Wort und ", laenge / 9))));
        Assert.Equal(nebeneinander, Oeffne(inhalt, d => d.MainDocumentPart!.Document!.Body!.Elements<Table>().Any(t => t.InnerText.Contains("Warum wichtig"))));
        Gueltig(inhalt);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(100)]
    [InlineData(200)]
    public void Titel_der_einen_Seite_hat_hoechstens_zwei_Zeilen(int laenge)
    {
        var name = string.Concat(Enumerable.Repeat("Muster ", 30))[..laenge].Trim();
        var inhalt = Muster(Berichtsart.EineSeite) with { Kunde = name };
        var titel = Oeffne(inhalt, d => (Paragraph)d.MainDocumentPart!.Document!.Body!.Elements<Paragraph>().First().CloneNode(true));
        Assert.EndsWith(": drei Befunde", titel.InnerText);
        Assert.InRange(titel.Descendants<Break>().Count(), 0, 1);
        Assert.InRange(titel.InnerText.Length, 20, 170);
        Gueltig(inhalt);
    }

    [Fact]
    public void Zu_lange_Texte_werden_auch_hier_abgelehnt() =>
        Assert.Equal(422, Assert.Throws<Abgelehnt>(() => WordBericht.Erstelle(Muster(Berichtsart.EineSeite, Berichtsmuster.Befund(1, tun: new string('a', 9000))))).Status);
}
