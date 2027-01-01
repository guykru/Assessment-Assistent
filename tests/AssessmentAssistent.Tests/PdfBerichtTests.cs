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
        foreach (var teil in new[] { "Muster AG: drei Befunde", "Daten vom 26.12.2026 · Regelstand 0.3", "hoch", "mittel", "tief", "learn.microsoft.com/en-us/fslogix/erfunden-eins", "Stand der Quelle: 06.12.2026",
            "3 offene Abweichungen, davon 3 hoch, 2 nicht prüfbar", "Entra ID", "nicht gelesen" }) Enthaelt(teil, text);
        Fehlt("CTX-W003", text);
    }

    [Fact]
    public void Sehr_lange_Zeile_einer_Auswertung_ist_nicht_abgeschnitten()
    {
        var voll = Berichtsmuster.Voll();
        var text = string.Concat(Lies(voll with { Auswertungen = [new("Titel", "", ["Art", "Aktiv"], [["Autostarts", Lang(9000) + "Ende-der-Zeile"]], "", [])] }));
        Enthaelt("Ende-der-Zeile", text);
        Enthaelt("Autostarts", text);
        Fehlt("Umgebung und Betrieb", string.Concat(Lies(voll with { Auswertungen = null })));
    }

    /// <summary>Verschieden lange Tabellen davor schieben den Umbruch an jede Stelle, auch direkt unter die Kopfzeile.</summary>
    [Fact]
    public void Umbrochene_Tabelle_wiederholt_nur_die_Kopfzeile()
    {
        foreach (var davor in Enumerable.Range(18, 12))
        {
            var seiten = Lies(Berichtsmuster.Voll() with { Auswertungen = [
                new("Davor", "", ["Art", "Wert"], [.. Enumerable.Range(1, davor).Select(n => new[] { $"Vorzeile{n:00}", "x" })], "", []),
                new("Danach", "", ["Kopfwort", "Wert"], [.. Enumerable.Range(1, 12).Select(n => new[] { $"Datenzeile{n:00}", "x" })], "", [])] });
            var text = string.Concat(seiten);
            Assert.All(Enumerable.Range(1, 12), n => Assert.Equal(2, text.Split($"Datenzeile{n:00}").Length));
            Assert.All(Enumerable.Range(1, davor), n => Assert.Equal(2, text.Split($"Vorzeile{n:00}").Length));
            Assert.All(seiten.Where(s => s.Contains("Danach")), s => Assert.Contains("Datenzeile", s));
            Assert.All(seiten.Where(s => s.Contains("Kopfwort")), s => Assert.Contains("Datenzeile", s));
        }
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
        Assert.All(Lies(inhalt with { Demo = true }), s => Enthaelt("Alle Daten erfunden", s));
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
    public void Langer_Kundenname_verdraengt_die_Zahl_der_Befunde_nicht()
    {
        var name = "Erfundene Beispielgesellschaft für Verwaltung, Betrieb und Unterhalt der gemeinsamen Umgebung Nord und Süd AG";
        Enthaelt(name + ": drei Befunde", Lies(Seite with { Kunde = name })[0]);
        Enthaelt(": drei Befunde", Lies(Seite with { Kunde = new string('W', 200) })[0]);
        Enthaelt(name, Lies(Voll(Berichtsmuster.Befund(1)) with { Kunde = name })[0]);
    }

    [Theory]
    [InlineData("Erfundene Firma mit Name")] // passte in der Breite der Seite, aber nicht in der des Titels
    [InlineData("Beispiel Holding Schweiz AG")]
    public void Kundenname_auf_der_Titelseite_ist_nie_abgeschnitten(string name)
    {
        for (var n = name; n.Length < 60; n += "i")
        {
            using var d = PdfDocument.Open(PdfBericht.Erstelle(Voll() with { Kunde = n }));
            Enthaelt(n, Dicht(string.Concat(d.GetPage(1).Letters.Select(b => b.Value))));
            Assert.All(d.GetPage(1).Letters, b => Assert.InRange(b.GlyphRectangle.Right, 0, 595 - 46));
        }
    }

    [Theory]
    [InlineData("Neu 😀 starten", "😀")]
    [InlineData("Ordner 文件 prüfen", "文")]
    public void Zeichen_ohne_Schrift_werden_gemeldet(string text, string zeichen)
    {
        foreach (var inhalt in new[] { Berichtsmuster.EineSeite(Berichtsmuster.Befund(1, tun: text)), Voll(Berichtsmuster.Befund(1, tun: text)) })
        {
            var e = Assert.Throws<Abgelehnt>(() => PdfBericht.Erstelle(inhalt));
            Assert.Equal((422, $"Das Zeichen «{zeichen}» lässt sich im PDF nicht darstellen. Es steht in «{text}». Bitte ersetzen oder den Bericht als Word-Datei erstellen."), (e.Status, e.Message));
            Assert.NotEmpty(WordBericht.Erstelle(inhalt));
        }
    }

    [Fact]
    public void Eine_Seite_meldet_nur_Zeichen_die_dort_stehen() =>
        Assert.Single(Lies(Berichtsmuster.EineSeite(Berichtsmuster.Befund(1) with { Gelesen = "文" })));

    [Theory]
    [InlineData(3, false, "Keine Häufung über der Schwelle gefunden, aber 3 Regeln zu Ereignissen liessen sich nicht prüfen.")]
    [InlineData(1, false, "Keine Häufung über der Schwelle gefunden, aber 1 Regel zu Ereignissen liess sich nicht prüfen.")]
    [InlineData(7, true, "Die Ereignisse liessen sich nicht prüfen. Zur Stabilität gibt es keine Aussage.")]
    public void Stabilitaet_ohne_lesbare_Protokolle_ist_keine_Entwarnung(int nichtPruefbar, bool ohneAussage, string erwartet)
    {
        var voll = Voll(Berichtsmuster.Befund(1));
        voll = voll with { Stabilitaet = voll.Stabilitaet! with { Oben = [], NichtPruefbar = nichtPruefbar, OhneAussage = ohneAussage } };
        Enthaelt(erwartet, string.Concat(Lies(voll)));
        using var d = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(new MemoryStream(WordBericht.Erstelle(voll)), false);
        Assert.Contains(erwartet, d.MainDocumentPart!.Document!.Body!.InnerText);
    }

    [Fact]
    public void Stabilitaet_mit_Haeufung_nennt_auch_die_Luecken()
    {
        var voll = Voll(Berichtsmuster.Befund(1));
        Enthaelt("2 Regeln zu Ereignissen liessen sich nicht prüfen.", string.Concat(Lies(voll with { Stabilitaet = voll.Stabilitaet! with { NichtPruefbar = 2 } })));
    }

    [Fact]
    public void Beispielregel_heisst_nie_geprueft()
    {
        var b = Berichtsmuster.Befund(1) with { RegelId = "DEMO-VER-001" };
        Enthaelt("Beispiel, keine geprüfte Regel", Lies(Berichtsmuster.EineSeite(b))[0]);
        Fehlt("Stand der Quelle", Lies(Berichtsmuster.EineSeite(b))[0]);
        Enthaelt("DEMO-VER-001 · Quelle [2], Beispiel, keine geprüfte Regel", string.Concat(Lies(Voll(b))));
    }

    [Fact]
    public void Kein_Bericht_sagt_stand_der_quelle()
    {
        Enthaelt("Stand der Quelle: 06.12.2026", Lies(Seite)[0]);
        foreach (var text in new[] { Lies(Seite)[0], string.Concat(Lies(Voll(Berichtsmuster.Befund(1)))) }) Fehlt("geprüft am", text);
    }

    [Fact]
    public void Erfahrungswert_steht_auf_Eine_Seite()
    {
        Enthaelt("Stand der Quelle: 06.12.2026 · Erfahrungswert fleXunite", Lies(Berichtsmuster.EineSeite(Berichtsmuster.Befund(1) with { Erfahrungswert = true }))[0]);
        Fehlt("Erfahrungswert", Lies(Berichtsmuster.EineSeite(Berichtsmuster.Befund(1)))[0]);
    }

    [Fact]
    public void Unter_der_Schwelle_ist_eine_eigene_Liste()
    {
        var voll = Voll();
        var zeile = new Regelzeile("Programm stürzt ab", "EVT-901", 1, new(2026, 12, 6), "9-mal auf 2 Workern") { Erfahrungswert = true };
        var text = string.Concat(Lies(voll with { Bereiche = [.. voll.Bereiche.Select(b => b.Name == "Ereignisse" ? b with { Zahlen = new(0, 0, 0, 0, 1, 0), UnterSchwelle = [zeile] } : b)] }));
        Enthaelt("Aufgetreten, aber unter der Schwelle: •  Programm stürzt ab (9-mal auf 2 Workern) EVT-901 · Quelle [1], Stand der Quelle: 06.12.2026 · Erfahrungswert fleXunite", text);
    }

    [Fact]
    public async Task Gleichzeitige_Berichte_stoeren_sich_nicht()
    {
        var alle = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Lies(Seite)[0])));
        Assert.Single(alle.Distinct());
    }

    // Voller Bericht

    private static Berichtsinhalt Voll(params Berichtsbefund[] befunde) => Berichtsmuster.Voll(befunde);

    [Fact]
    public void Langer_Pfad_bleibt_in_seiner_Spalte()
    {
        var b = Berichtsmuster.Befund(1, warum: "HKLM " + new string('q', 200), tun: new string('Q', 200)) with { Gelesen = new string('ø', 100) };
        foreach (var inhalt in new[] { Voll(b), Berichtsmuster.EineSeite(b) })
        {
            using var d = PdfDocument.Open(PdfBericht.Erstelle(inhalt));
            var buchstaben = d.GetPages().SelectMany(s => s.Letters).ToArray();
            void Bis(string zeichen, double rechts, int anzahl)
            {
                var gefunden = buchstaben.Where(x => x.Value == zeichen).ToArray();
                Assert.True(gefunden.Length >= anzahl, $"{zeichen}: {gefunden.Length}");
                Assert.All(gefunden, x => Assert.InRange(x.GlyphRectangle.Right, 0, rechts));
            }
            var (rand, breite) = (PdfBausteine.Rand, PdfBausteine.Nutzbreite);
            Bis("q", rand + breite / 2, 200);
            Bis("Q", rand + breite, 200);
            if (inhalt.Art == Berichtsart.Voll) Bis("ø", rand + breite / 4, 90);
        }
    }

    [Theory]
    [InlineData("kurz und gut")]
    [InlineData(@"HKLM\SOFTWARE\FSLogix\Profiles\DeleteLocalProfileWhenVHDShouldApplyLangerNameOhneTrennung ist gesetzt")]
    [InlineData("eins\n\nzwei  mit zwei Leerzeichen")]
    [InlineData("😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀😀")]
    [InlineData("")]
    public void Umbruch_verliert_kein_Zeichen(string text)
    {
        Schriften.Bereitstellen();
        var schrift = PdfBausteine.Font(9.5);
        var teile = PdfBausteine.Umbruch(text, 80, schrift);
        Assert.Equal(text.Replace("\n", ""), string.Concat(teile));
        Assert.All(teile.SelectMany(t => t.Split(' ')), w => Assert.True(PdfBausteine.Messe(w, schrift) <= 80 || w.Length <= 2, w));
        Assert.All(teile, t => Assert.False(t.Length > 0 && char.IsLowSurrogate(t[0])));
    }

    [Fact]
    public void Titelseite_nennt_Kunde_Stand_und_Bereiche()
    {
        var titel = Lies(Voll(Berichtsmuster.Befund(1)))[0];
        foreach (var teil in new[] { "Muster AG", "Assessment der Citrix- und Microsoft-Umgebung", "Voller Bericht", "26.12.2026", "0.3", "4 von 6", "Nicht gelesen: Active Directory, Entra ID" }) Enthaelt(teil, titel);
    }

    [Fact]
    public void Jeder_Bereich_kommt_vor_auch_ungelesene()
    {
        var text = string.Concat(Lies(Voll(Berichtsmuster.Befund(1))));
        foreach (var bereich in new[] { "Defender", "FSLogix", "Versionen", "Ereignisse", "Active Directory", "Entra ID" }) Enthaelt(bereich, text);
        Enthaelt("Entra ID nicht gelesen Dieser Bereich wurde nicht gelesen und ist nicht beurteilt.", text);
        Enthaelt("Zu diesem Bereich gibt es noch keine Regel. Er ist nicht beurteilt.", text);
    }

    [Fact]
    public void Nicht_pruefbar_nennt_den_Grund()
    {
        var text = string.Concat(Lies(Voll(Berichtsmuster.Befund(1))));
        Enthaelt("Heikler Ordner ist ausgenommen DEF-901 · Quelle [1], Stand der Quelle: 06.12.2026 2 Systeme nicht prüfbar: Administratorrechte nötig", text);
        Enthaelt("Geplante Prüfung fehlt DEF-903 · Quelle [1], Stand der Quelle: 06.12.2026", text);
        Enthaelt("Defender: CTX-W004: Nicht lesbar, Rechte als Administrator nötig", text);
    }

    [Fact]
    public void Akzeptiertes_nennt_die_Begruendung() =>
        Enthaelt("Bewusst akzeptiert: Ein anderer Dienst prüft.", string.Concat(Lies(Voll(Berichtsmuster.Befund(1) with { AkzeptiertWeil = "Ein anderer Dienst prüft." }))));

    [Theory]
    [InlineData(3)]
    [InlineData(50)]
    public void Befund_nennt_die_Konten(int anzahl)
    {
        string[] konten = [.. Enumerable.Range(1, anzahl).Select(i => $"svc-dienst-mit-langem-namen-{i:00} (deaktiviert)")];
        var text = string.Concat(Lies(Voll(Berichtsmuster.Befund(1) with { Einzelheiten = konten, WeitereEinzelheiten = 7 })));
        Enthaelt("Namen: svc-dienst-mit-langem-namen-01 (deaktiviert), ", text);
        Enthaelt(konten[^1] + " und 7 weitere", text);
    }

    [Fact]
    public void Befund_nennt_Werte_Systeme_Luecken_und_Quelle()
    {
        var text = string.Concat(Lies(Voll(Berichtsmuster.Befund(1) with { Luecken = "1 System nicht prüfbar: gesperrt" }, Berichtsmuster.Befund(2) with { Erfahrungswert = true })));
        foreach (var teil in new[] { "Vorgabe des Herstellers", "Erfahrungswert fleXunite", "1 von 5 geprüften Systemen: CTX-W003", "Lücken: 1 System nicht prüfbar: gesperrt", "DEF-001 · Quelle [2], Stand der Quelle: 06.12.2026",
            "[2] learn.microsoft.com/en-us/defender-endpoint/erfunden-zwei" }) Enthaelt(teil, text);
    }

    [Fact]
    public void Stabilitaet_nennt_Zeitraum_Worker_und_Erfahrungswert()
    {
        var text = string.Concat(Lies(Voll(Berichtsmuster.Befund(1))));
        foreach (var teil in new[] { "5 Worker · 14 Tage gewählt, 2 Worker reichen weniger weit zurück, am kürzesten 9 Tage", "Programm stürzt ab: OUTLOOK.EXE", "auffällig in Verbindung mit beispiel-addin.dll",
            "Ab 3 Workern oder 10-mal, Erfahrungswert fleXunite" }) Enthaelt(teil, text);
        Fehlt("verursacht", text);
    }

    [Fact]
    public void KiHinweis_ist_gekennzeichnet()
    {
        var text = string.Concat(Lies(Voll(Berichtsmuster.Befund(1))));
        Enthaelt("Application Hang, ID 1002 · 11-mal auf 2 Workern", text);
        Enthaelt("KI-Vermutung, nicht geprüft", text);
        Fehlt("KI-Vermutung", string.Concat(Lies(Voll(Berichtsmuster.Befund(1)) with { Ki = [] })));
    }

    [Fact]
    public void KiAnalyse_steht_gekennzeichnet_beim_Befund()
    {
        var text = string.Concat(Lies(Voll(Berichtsmuster.Befund(1) with { KiAnalyse = Berichtsmuster.Analyse }, Berichtsmuster.Befund(2)) with { Ki = [] }));
        foreach (var satz in Berichtsmuster.Analysesaetze) Enthaelt(satz, text);
        Fehlt("Nachfrage", text);
        var (marke, erste, zweiter) = (text.IndexOf("KI-Vermutung", StringComparison.Ordinal), text.IndexOf(Dicht("KI-Vermutung 1: Add-in"), StringComparison.Ordinal), text.LastIndexOf("Echtzeitschutz2", StringComparison.Ordinal));
        Assert.True(marke < erste && erste < zweiter);
        Fehlt("KI-Vermutung", string.Concat(Lies(Berichtsmuster.EineSeite(Berichtsmuster.Befund(1) with { KiAnalyse = Berichtsmuster.Analyse }))));
    }

    [Fact]
    public void Bereich_ohne_Abweichung_sagt_was_offen_ist() => // FSLogix im Muster: nur eine Lücke
        Enthaelt("Es liess sich nichts prüfen. Der Bereich ist nicht beurteilt.", string.Concat(Lies(Voll(Berichtsmuster.Befund(1)))));

    [Fact]
    public void Ueberschrift_steht_nie_allein_unten()
    {
        var seiten = Lies(Voll([.. Enumerable.Range(1, 40).Select(i => Berichtsmuster.Befund(i, (Schwere)(i % 3), warum: Lang(80 + i * 23 % 400)))]));
        for (var i = 1; i <= 40; i++) Assert.Contains(seiten, s => s.Contains($"Echtzeitschutz{i}istausgeschaltet") && s.Contains($"DEF-{i:000}·"));
        Assert.Contains(seiten, s => s.Contains("NichtprüfbarRegelGrund") && s.Contains("HeiklerOrdner"));
    }

    [Fact]
    public void Sehr_lange_Texte_gehen_ueber_mehrere_Seiten()
    {
        var systeme = Enumerable.Range(1, 300).Select(i => $"CTX-W{i:000}").ToArray();
        var text = string.Concat(Lies(Voll(Berichtsmuster.Befund(1, tun: Lang(9000) + "ENDE1") with { Systeme = systeme, Luecken = Lang(6000) + "ENDE2", Gelesen = Lang(3000) + "ENDE3", AkzeptiertWeil = Lang(6000) + "ENDE4" })
            with { Ki = [new("Q", 1, 1, 1, Lang(6000) + "ENDE5", "Tun")] }));
        foreach (var ende in new[] { "ENDE1", "ENDE2", "ENDE3", "ENDE4", "ENDE5", "CTX-W300" }) Enthaelt(ende, text);
        Assert.Equal(9000 / 8 * 7, Lies(Voll(Berichtsmuster.Befund(1, tun: Lang(9000, 'ß')))).Sum(s => s.Count(z => z == 'ß')));
    }

    [Fact]
    public void Alles_bleibt_innerhalb_der_Seite()
    {
        using var d = PdfDocument.Open(PdfBericht.Erstelle(Voll([.. Enumerable.Range(1, 12).Select(i => Berichtsmuster.Befund(i, warum: Lang(900), tun: Lang(i * 180)))])));
        // Unter 40 Punkt steht nur die Fusszeile.
        Assert.All(d.GetPages().Skip(1).SelectMany(s => s.Letters).Where(b => b.GlyphRectangle.Bottom < 40), b => Assert.InRange(b.GlyphRectangle.Bottom, 18, 30));
    }

    [Fact]
    public void Seitenzahlen_stimmen()
    {
        var seiten = Lies(Voll([.. Enumerable.Range(1, 9).Select(i => Berichtsmuster.Befund(i))]));
        Assert.True(seiten.Length > 4);
        for (var i = 1; i < seiten.Length; i++) Enthaelt($"Seite {i + 1} von {seiten.Length}", seiten[i]);
        Fehlt("Seite 1 von", seiten[0]);
    }

    [Fact]
    public void Voller_Bericht_ohne_lesbare_Daten_sagt_es()
    {
        var text = string.Concat(Lies(Voll() with { Zahlen = new Zahlen(0, 0, 0, 9, 0, 0), Stabilitaet = null, Ki = [], Quellen = [] }));
        Enthaelt("Es liess sich nichts prüfen", text);
        Fehlt("Keine offene Abweichung", text);
        Enthaelt("Stabilität Es liegen keine Ereignisse vor.", text);
    }
}
