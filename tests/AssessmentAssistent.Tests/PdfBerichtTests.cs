using AssessmentAssistent.Akten;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace AssessmentAssistent.Tests;

public sealed class PdfBerichtTests
{
    private static readonly Berichtsinhalt Seite = Berichtsmuster.EineSeite(Berichtsmuster.Befund(1), Berichtsmuster.Befund(2, Schwere.Mittel), Berichtsmuster.Befund(3, Schwere.Tief));

    /// <summary>Text jeder Seite in der Reihenfolge, in der er gesetzt ist. Ohne Leerzeichen, weil ein PDF sie nicht sicher enthält, siehe <see cref="Enthaelt"/>.</summary>
    private static string[] Lies(Berichtsinhalt inhalt)
    {
        var pdf = PdfBericht.Erstelle(inhalt);
        if (Environment.GetEnvironmentVariable("PDF_ABLEGEN") is { } ordner)
            File.WriteAllBytes(Path.Combine(ordner, $"{inhalt.Art}-{inhalt.Gewaehlt.Count}-{inhalt.Demo}-{pdf.Length}.pdf"), pdf);
        using var d = PdfDocument.Open(pdf);
        return [.. d.GetPages().Select(s => Dicht(string.Concat(s.Letters.Select(b => b.Value))))];
    }

    private static string Dicht(string text) => text.Replace(" ", "");
    private static void Enthaelt(string erwartet, string text) => Assert.Contains(Dicht(erwartet), text);
    private static void Fehlt(string unerwartet, string text) => Assert.DoesNotContain(Dicht(unerwartet), text);

    private static string Lang(int zeichen, char z = 'a') => string.Concat(Enumerable.Repeat($"{new string(z, 7)} ", zeichen / 8));

    [Fact]
    public void PDFsharp_bleibt_unter_MIT() => // Ab 6.5 gilt AGPL-3.0 oder eine bezahlte Lizenz.
        Assert.True(typeof(PdfSharp.Pdf.PdfDocument).Assembly.GetName().Version < new Version(6, 5), "Nicht aktualisieren, siehe LIZENZEN.txt");

    [Fact]
    public void Eine_Seite_ist_eine_Seite() => Assert.Single(Lies(Seite));

    [Fact]
    public void Umlaute_und_Anfuehrungszeichen_stimmen() => Enthaelt("Zürich, Grösse und «Änderung»", Lies(Seite)[0]);

    [Fact]
    public void Datum_Regelstand_Schwere_und_Quelle_stehen_drauf()
    {
        var text = Lies(Seite)[0];
        foreach (var teil in new[] { "Muster AG: drei Befunde", "Daten vom 26.12.2026 · Regelstand 0.3", "hoch", "mittel", "tief", "learn.microsoft.com/en-us/fslogix/erfunden-eins", "geprüft am 06.12.2026",
            "3 Abweichungen, davon 3 hoch, 2 nicht prüfbar", "Entra ID", "nicht gelesen" }) Enthaelt(teil, text);
        Fehlt("CTX-W003", text);
    }

    [Fact]
    public void Quellen_sind_echte_Links()
    {
        using var d = PdfDocument.Open(PdfBericht.Erstelle(Seite));
        Assert.Contains(d.GetPage(1).GetHyperlinks(), l => l.Uri == Berichtsmuster.Quellen[0]);
    }

    [Fact]
    public void Lange_Texte_werden_kleiner_gesetzt()
    {
        var lang = Berichtsmuster.EineSeite([.. Enumerable.Range(1, 3).Select(i => Berichtsmuster.Befund(i, warum: Lang(500), tun: Lang(200, 'b')))]);
        Assert.Single(Lies(lang));
        Assert.True(Schriftgroesse(lang, "aaaaaaa") < Schriftgroesse(Seite, "Ohne"));
    }

    private static double Schriftgroesse(Berichtsinhalt inhalt, string wort)
    {
        using var d = PdfDocument.Open(PdfBericht.Erstelle(inhalt));
        return d.GetPage(1).GetWords().First(w => w.Text == wort).Letters[0].PointSize;
    }

    [Fact]
    public void Zu_lange_Texte_werden_abgelehnt()
    {
        var e = Assert.Throws<Abgelehnt>(() => PdfBericht.Erstelle(Berichtsmuster.EineSeite(Berichtsmuster.Befund(1, tun: Lang(3900)), Berichtsmuster.Befund(2, tun: Lang(4000)), Berichtsmuster.Befund(3, tun: Lang(3900)))));
        Assert.Equal((422, "Die Texte passen nicht auf eine Seite. Am längsten ist «Echtzeitschutz 2 ist ausgeschaltet». Bitte dort kürzen."), (e.Status, e.Message));
    }

    [Fact]
    public void Ein_einzelner_zu_langer_Text_wird_nicht_abgeschnitten() =>
        Assert.Equal(422, Assert.Throws<Abgelehnt>(() => PdfBericht.Erstelle(Berichtsmuster.EineSeite(Berichtsmuster.Befund(1, tun: Lang(6000))))).Status);

    [Theory]
    [InlineData(Berichtsart.EineSeite)]
    [InlineData(Berichtsart.Voll)]
    public void Demo_traegt_das_Wasserzeichen(Berichtsart art)
    {
        var inhalt = art == Berichtsart.Voll ? Berichtsmuster.Voll(Berichtsmuster.Befund(1)) : Seite;
        Assert.All(Lies(inhalt with { Demo = true }), s => Enthaelt("DEMO", s));
        Assert.All(Lies(inhalt), s => Fehlt("DEMO", s));
        Enthaelt("Alle Daten erfunden", Lies(inhalt with { Demo = true })[^1]);
    }

    [Fact]
    public void Ohne_Abweichung_steht_es_da()
    {
        var text = Lies(Berichtsmuster.EineSeite())[0];
        Enthaelt("Keine offene Abweichung gefunden", text);
        Enthaelt("2 Regeln liessen sich nicht prüfen und sind hier nicht beurteilt.", text);
    }

    [Fact]
    public void Ohne_lesbare_Daten_wirkt_es_nicht_wie_alles_gut()
    {
        var leer = Berichtsmuster.EineSeite() with { Zahlen = new Zahlen(0, 0, 0, 9, 0, 0) };
        var text = Lies(leer)[0];
        Enthaelt("Es liess sich nichts prüfen", text);
        Fehlt("Keine offene Abweichung", text);
    }

    [Fact]
    public void Schriften_sind_eingebettet()
    {
        var text = System.Text.Encoding.Latin1.GetString(PdfBericht.Erstelle(Seite));
        Assert.Contains("/FontFile2", text);
        using var d = PdfDocument.Open(PdfBericht.Erstelle(Seite));
        Assert.All(d.GetPage(1).Letters, b => Assert.Contains("Inter", b.FontName));
    }

    [Fact]
    public void Langer_Kundenname_bleibt_auf_der_Seite()
    {
        using var d = PdfDocument.Open(PdfBericht.Erstelle(Seite with { Kunde = new string('W', 200) }));
        Assert.All(d.GetPage(1).Letters, b => Assert.InRange(b.GlyphRectangle.Right, 0, 595 - 40));
    }

    [Fact]
    public async Task Gleichzeitige_Berichte_stoeren_sich_nicht()
    {
        var alle = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Lies(Seite)[0])));
        Assert.Single(alle.Distinct());
    }
}
