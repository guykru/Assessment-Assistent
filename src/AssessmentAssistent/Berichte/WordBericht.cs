using AssessmentAssistent.Regeln;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;
using Pic = DocumentFormat.OpenXml.Drawing.Pictures;
using Wp = DocumentFormat.OpenXml.Drawing.Wordprocessing;

namespace AssessmentAssistent.Berichte;

/// <summary>Setzt einen <see cref="Berichtsinhalt"/> als Word-Datei mit echten Formatvorlagen, damit der Berater weiterschreiben kann.</summary>
public static class WordBericht
{
    /// <summary>Seite A4 und Ränder in Zwanzigstelpunkt.</summary>
    private const int Breite = 11906, Hoehe = 16838, Rand = 930, Nutzbreite = Breite - 2 * Rand;
    private const string Leise = "5C6652", Linie = "DDE1D8", Gruen = "92D93F", Hell = "C4CDB9", Weiss = "FFFFFF";

    public static byte[] Erstelle(Berichtsinhalt inhalt)
    {
        using var ziel = new MemoryStream();
        using (var d = WordprocessingDocument.Create(ziel, WordprocessingDocumentType.Document))
        {
            (d.PackageProperties.Title, d.PackageProperties.Subject) = (Berichtssammler.Sauber($"{inhalt.Kunde}, {inhalt.Artname}"), Berichtssammler.Sauber(Berichtstexte.Stand(inhalt)));
            new Schreiber(d.AddMainDocumentPart(), inhalt).Schreibe();
        }
        return ziel.ToArray();
    }

    private static string Farbe(Schwere s) => s switch { Schwere.Hoch => "B3261E", Schwere.Mittel => "8A5A00", _ => "2B5FB0" };

    private sealed class Schreiber(MainDocumentPart haupt, Berichtsinhalt i)
    {
        private readonly Body _body = new();
        private uint _bildnummer;

        public void Schreibe()
        {
            var seite = i.Art == Berichtsart.EineSeite;
            // Calibri läuft schmaler als Inter. Was im PDF auf eine Seite passt, passt so auch in Word.
            var groesse = seite ? PdfBericht.Groesse(i) + 0.5 : 10;
            Vorlagen(groesse);
            var abschnitt = new SectionProperties();
            if (seite)
            {
                abschnitt.Append(Kopfzeile(HeaderFooterValues.Default, KopfEineSeite), Fusszeile(HeaderFooterValues.Default, mitZahl: false));
                EineSeite(groesse);
            }
            else
            {
                abschnitt.Append(Kopfzeile(HeaderFooterValues.First, Titelbild), Kopfzeile(HeaderFooterValues.Default, KopfVoll),
                    Fusszeile(HeaderFooterValues.First, mitZahl: false), Fusszeile(HeaderFooterValues.Default, mitZahl: true));
                Voll();
            }
            abschnitt.Append(new PageSize { Width = Breite, Height = Hoehe },
                new PageMargin { Top = seite ? 1360 : 1500, Bottom = 900, Left = Rand, Right = Rand, Header = 0, Footer = 400, Gutter = 0 });
            if (!seite) abschnitt.Append(new TitlePage());
            _body.Append(abschnitt);
            haupt.Document = new Document(_body);
        }

        // Bausteine

        private void Vorlagen(double groesse)
        {
            static string Halb(double punkt) => ((int)Math.Round(punkt * 2)).ToString();
            Style Kopf(int stufe, double punkt, int davor) => new(
                new StyleName { Val = "heading " + stufe }, new BasedOn { Val = "Normal" }, new NextParagraphStyle { Val = "Normal" }, new PrimaryStyle(),
                new StyleParagraphProperties(new KeepNext(), new SpacingBetweenLines { Before = davor.ToString(), After = "60" }, new OutlineLevel { Val = stufe - 1 }),
                new StyleRunProperties(new Bold(), new FontSize { Val = Halb(punkt) })) { Type = StyleValues.Paragraph, StyleId = "Heading" + stufe };
            haupt.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(
                new DocDefaults(
                    new RunPropertiesDefault(new RunPropertiesBaseStyle(new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Calibri", EastAsia = "Calibri" }, new Color { Val = "12160E" },
                        new FontSize { Val = Halb(groesse) }, new Languages { Val = "de-CH" })),
                    new ParagraphPropertiesDefault(new ParagraphPropertiesBaseStyle(new SpacingBetweenLines { Before = "0", After = "0", Line = "252", LineRule = LineSpacingRuleValues.Auto }))),
                new Style(new StyleName { Val = "Normal" }, new PrimaryStyle()) { Type = StyleValues.Paragraph, StyleId = "Normal", Default = true },
                Kopf(1, 20, 480), Kopf(2, i.Art == Berichtsart.EineSeite ? groesse * 1.42 : 13, i.Art == Berichtsart.EineSeite ? 0 : 200));
        }

        /// <summary>Ein Stück Text. Zeilenumbrüche bleiben, andere Steuerzeichen gäbe es in Word nicht.</summary>
        private static Run Lauf(string text, bool fett = false, string? farbe = null, double? groesse = null, bool unterstrichen = false)
        {
            var format = new RunProperties();
            if (fett) format.Bold = new Bold();
            if (farbe is not null) format.Color = new Color { Val = farbe };
            if (groesse is { } g) format.FontSize = new FontSize { Val = ((int)Math.Round(g * 2)).ToString() };
            if (unterstrichen) format.Underline = new Underline { Val = UnderlineValues.Single };
            var lauf = new Run(format);
            foreach (var (zeile, n) in Berichtssammler.Sauber(text).Split('\n').Select((z, n) => (z, n)))
            {
                if (n > 0) lauf.Append(new Break());
                lauf.Append(new Text(zeile) { Space = SpaceProcessingModeValues.Preserve });
            }
            return lauf;
        }

        private static Paragraph Absatz(IEnumerable<OpenXmlElement> inhalt, int davor = 0, int danach = 0, string? vorlage = null, bool mitNaechstem = false, bool rechts = false, bool linie = false, bool neueSeite = false, bool balken = false)
        {
            var format = new ParagraphProperties();
            if (vorlage is not null) format.ParagraphStyleId = new ParagraphStyleId { Val = vorlage };
            if (mitNaechstem) format.KeepNext = new KeepNext();
            if (neueSeite) format.PageBreakBefore = new PageBreakBefore();
            if (linie) format.ParagraphBorders = new ParagraphBorders { BottomBorder = new BottomBorder { Val = BorderValues.Single, Size = 4, Space = 8, Color = Linie } };
            if (balken) format.ParagraphBorders = new ParagraphBorders { LeftBorder = new LeftBorder { Val = BorderValues.Single, Size = 18, Space = 8, Color = "8A957E" } };
            if (davor > 0 || danach > 0) format.SpacingBetweenLines = new SpacingBetweenLines { Before = davor.ToString(), After = danach.ToString() };
            if (balken) format.Indentation = new Indentation { Left = "240" };
            if (rechts) format.Justification = new Justification { Val = JustificationValues.Right };
            return new Paragraph([format, .. inhalt]);
        }

        private static Paragraph Absatz(string text, int davor = 0, int danach = 40, bool leise = false, bool mitNaechstem = false) =>
            Absatz([leise ? Lauf(text, farbe: Leise, groesse: 9) : Lauf(text)], davor, danach, mitNaechstem: mitNaechstem);

        private void Ueberschrift(string text, bool neueSeite) => _body.Append(Absatz([Lauf(text)], vorlage: "Heading1", neueSeite: neueSeite));
        private void Zwischentitel(string text) => _body.Append(Absatz([Lauf(text)], vorlage: "Heading2"));

        private Hyperlink Verweis(string quelle, double groesse) =>
            new(Lauf(Berichtstexte.Adresse(quelle), farbe: Leise, groesse: groesse, unterstrichen: true)) { Id = haupt.AddHyperlinkRelationship(new Uri(quelle), true).Id };

        private static TableCell Zelle(int breite, IEnumerable<OpenXmlElement> absaetze, bool linie = true, bool strich = false, int spalten = 1)
        {
            var format = new TableCellProperties { TableCellWidth = new TableCellWidth { Width = breite.ToString(), Type = TableWidthUnitValues.Dxa } };
            if (spalten > 1) format.GridSpan = new GridSpan { Val = spalten };
            var rahmen = new TableCellBorders();
            if (strich) rahmen.LeftBorder = new LeftBorder { Val = BorderValues.Single, Size = 18, Color = Gruen };
            if (linie) rahmen.BottomBorder = new BottomBorder { Val = BorderValues.Single, Size = 4, Color = Linie };
            if (rahmen.HasChildren) format.TableCellBorders = rahmen;
            return new TableCell([format, .. absaetze]);
        }

        private static TableCell Zelle(int breite, string text, bool fett = false, string? farbe = null, double? groesse = null, bool mitNaechstem = false) =>
            Zelle(breite, [Absatz([Lauf(text, fett, farbe, groesse)], 50, 50, mitNaechstem: mitNaechstem)]);

        /// <summary>Tabelle mit festen Spalten, damit lange Pfade umbrechen statt die Spalte zu verbreitern.</summary>
        private static Table Tabelle(int[] breiten, params IEnumerable<TableRow> zeilen) => new([
            new TableProperties
            {
                TableWidth = new TableWidth { Width = breiten.Sum().ToString(), Type = TableWidthUnitValues.Dxa },
                TableLayout = new TableLayout { Type = TableLayoutValues.Fixed },
                TableCellMarginDefault = new TableCellMarginDefault { TableCellLeftMargin = new TableCellLeftMargin { Width = 0, Type = TableWidthValues.Dxa }, TableCellRightMargin = new TableCellRightMargin { Width = 110, Type = TableWidthValues.Dxa } },
            },
            new TableGrid(breiten.Select(b => new GridColumn { Width = b.ToString() })), .. zeilen]);

        private static TableRow Zeile(params IEnumerable<OpenXmlElement> zellen) => new([new TableRowProperties(new CantSplit()), .. zellen]);

        private static TableRow Kopfzeile(int[] breiten, params string[] texte) => new([new TableRowProperties(new CantSplit(), new TableHeader()),
            .. texte.Select((t, n) => Zelle(breiten[n], t, farbe: Leise, groesse: 9, mitNaechstem: true))]);

        private static int[] Anteile(params double[] anteile) => [.. anteile.Select(a => (int)(a * Nutzbreite))];

        private static Run Schwerewort(Schwere s, double? groesse = null) => Lauf($"{Berichtstexte.Zeichen(s)} {Berichtstexte.Wort(s)}", fett: true, Farbe(s), groesse);

        /// <summary>Titel als Überschrift 2, rechts daneben die Schwere. Ein Tabulator statt einer Tabelle, damit die Gliederung in Word stimmt.</summary>
        private static Paragraph Befundtitel(string titel, Schwere s)
        {
            var p = Absatz([Lauf(titel), new Run(new TabChar()), Schwerewort(s, 11)], vorlage: "Heading2");
            p.ParagraphProperties!.Tabs = new Tabs(new TabStop { Val = TabStopValues.Right, Position = Nutzbreite });
            return p;
        }

        /// <summary>Nebeneinander, sehr lange Texte untereinander wie im PDF. Sonst bliebe eine halbe Seite leer.</summary>
        /// <param name="groesse">Schriftgrösse im PDF.</param>
        private void Spaltenpaar(string warum, string tun, double groesse)
        {
            if (!PdfBericht.Nebeneinander(warum, tun, groesse))
            {
                _body.Append(Absatz([Lauf("Warum wichtig", fett: true)], 80, mitNaechstem: true), Absatz([Lauf(warum)]), Absatz([Lauf("Was zu tun ist", fett: true)], 80, mitNaechstem: true), Absatz([Lauf(tun)]));
                return;
            }
            var breiten = Anteile(0.5, 0.5);
            static Paragraph[] Spalte(string titel, string text, bool eingerueckt)
            {
                Paragraph[] p = [Absatz([Lauf(titel, fett: true)], mitNaechstem: true), Absatz([Lauf(text)])];
                if (eingerueckt) foreach (var x in p) x.ParagraphProperties!.Indentation = new Indentation { Left = "240" };
                return p;
            }
            _body.Append(Tabelle(breiten, new TableRow(Zelle(breiten[0], Spalte("Warum wichtig", warum, false), linie: false), Zelle(breiten[1], Spalte("Was zu tun ist", tun, true), linie: false, strich: true))));
        }

        // Kopf und Fuss

        private HeaderReference Kopfzeile(HeaderFooterValues art, Func<HeaderPart, IEnumerable<OpenXmlElement>> inhalt)
        {
            var teil = haupt.AddNewPart<HeaderPart>();
            var laeufe = inhalt(teil).ToList();
            if (i.Demo) laeufe.Add(Wasserzeichen());
            teil.Header = new Header(new Paragraph([new ParagraphProperties(), .. laeufe]));
            return new HeaderReference { Type = art, Id = haupt.GetIdOfPart(teil) };
        }

        private IEnumerable<OpenXmlElement> KopfEineSeite(HeaderPart teil) => [Bild(teil, "kopf.png", 0, 0, 595.3, 149), Bild(teil, "logo-hell.png", 46.5, 26, 110, 22.4)];
        private IEnumerable<OpenXmlElement> Titelbild(HeaderPart teil) => [Bild(teil, "titel.png", 0, 0, 595.3, 841.9), Bild(teil, "logo-hell.png", 46.5, 48, 147, 30)];

        private IEnumerable<OpenXmlElement> KopfVoll(HeaderPart teil)
        {
            yield return Bild(teil, "kopf.png", 0, 0, 595.3, 45);
            yield return Bild(teil, "logo-hell.png", 46.5, 14, 81, 16.5);
        }

        private FooterReference Fusszeile(HeaderFooterValues art, bool mitZahl)
        {
            var teil = haupt.AddNewPart<FooterPart>();
            var titelseite = art == HeaderFooterValues.First;
            var p = Absatz([Lauf(titelseite && !i.Demo ? "" : titelseite ? "Alle Daten erfunden" : Berichtstexte.Fuss(i), farbe: titelseite ? "8A957E" : Leise, groesse: 9)]);
            p.ParagraphProperties!.Tabs = new Tabs(new TabStop { Val = TabStopValues.Right, Position = Nutzbreite });
            if (mitZahl)
            {
                SimpleField Feld(string name) => new(Lauf("1", farbe: Leise, groesse: 9)) { Instruction = $" {name} " };
                p.Append(Lauf($"  ·  {i.Kunde}, {i.Artname}", farbe: Leise, groesse: 9), new Run(new TabChar()), Lauf("Seite ", farbe: Leise, groesse: 9), Feld("PAGE"), Lauf(" von ", farbe: Leise, groesse: 9), Feld("NUMPAGES"));
            }
            teil.Footer = new Footer(p);
            return new FooterReference { Type = art, Id = haupt.GetIdOfPart(teil) };
        }

        /// <summary>Bild hinter dem Text, gemessen ab der Ecke der Seite. Masse in Punkt.</summary>
        private Run Bild(HeaderPart teil, string name, double x, double y, double breite, double hoehe)
        {
            var bild = teil.AddImagePart(ImagePartType.Png);
            bild.FeedData(new MemoryStream(Schriften.Datei(name)));
            static long Emu(double punkt) => (long)(punkt * 12700);
            var nummer = ++_bildnummer;
            return new Run(new Drawing(new Wp.Anchor(
                new Wp.SimplePosition { X = 0, Y = 0 },
                new Wp.HorizontalPosition(new Wp.PositionOffset(Emu(x).ToString())) { RelativeFrom = Wp.HorizontalRelativePositionValues.Page },
                new Wp.VerticalPosition(new Wp.PositionOffset(Emu(y).ToString())) { RelativeFrom = Wp.VerticalRelativePositionValues.Page },
                new Wp.Extent { Cx = Emu(breite), Cy = Emu(hoehe) }, new Wp.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 }, new Wp.WrapNone(),
                new Wp.DocProperties { Id = nummer, Name = "Bild " + nummer, Description = name.StartsWith("logo", StringComparison.Ordinal) ? "Logo fleXunite" : "" },
                new Wp.NonVisualGraphicFrameDrawingProperties(),
                new A.Graphic(new A.GraphicData(new Pic.Picture(
                    new Pic.NonVisualPictureProperties(new Pic.NonVisualDrawingProperties { Id = nummer, Name = name }, new Pic.NonVisualPictureDrawingProperties()),
                    new Pic.BlipFill(new A.Blip { Embed = teil.GetIdOfPart(bild) }, new A.Stretch(new A.FillRectangle())),
                    new Pic.ShapeProperties(new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = Emu(breite), Cy = Emu(hoehe) }), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
                { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            {
                DistanceFromTop = 0, DistanceFromBottom = 0, DistanceFromLeft = 0, DistanceFromRight = 0, SimplePos = false, RelativeHeight = nummer, BehindDoc = true, Locked = false,
                LayoutInCell = true, AllowOverlap = true,
            }));
        }

        /// <summary>So legt Word selbst ein Wasserzeichen an. Es lässt sich dort über «Entwurf, Wasserzeichen» entfernen.</summary>
        private static Run Wasserzeichen() => new(new Picture("""
            <w:pict xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" xmlns:v="urn:schemas-microsoft-com:vml" xmlns:o="urn:schemas-microsoft-com:office:office">
            <v:shapetype id="_x0000_t136" coordsize="21600,21600" o:spt="136" adj="10800" path="m@7,l@8,m@5,21600l@6,21600e"><v:formulas><v:f eqn="sum #0 0 10800"/><v:f eqn="prod #0 2 1"/><v:f eqn="sum 21600 0 @1"/><v:f eqn="sum 0 0 @2"/><v:f eqn="sum 21600 0 @3"/><v:f eqn="if @0 @3 0"/><v:f eqn="if @0 21600 @1"/><v:f eqn="if @0 0 @2"/><v:f eqn="if @0 @4 21600"/><v:f eqn="mid @5 @6"/><v:f eqn="mid @8 @5"/><v:f eqn="mid @7 @8"/><v:f eqn="mid @6 @7"/><v:f eqn="sum @6 0 @5"/></v:formulas><v:path textpathok="t" o:connecttype="custom" o:connectlocs="@9,0;@10,10800;@11,21600;@12,10800" o:connectangles="270,180,90,0"/><v:textpath on="t" fitshape="t"/></v:shapetype>
            <v:shape id="PowerPlusWaterMarkObject1" o:spid="_x0000_s2049" type="#_x0000_t136" style="position:absolute;margin-left:0;margin-top:0;width:480pt;height:160pt;rotation:315;z-index:251658752;mso-position-horizontal:center;mso-position-horizontal-relative:page;mso-position-vertical:center;mso-position-vertical-relative:page" fillcolor="#808080" stroked="f"><v:fill opacity=".25"/><v:textpath style="font-family:&quot;Calibri&quot;;font-size:1pt" string="DEMO"/></v:shape>
            </w:pict>
            """));

        // Eine Seite

        private void EineSeite(double groesse)
        {
            var klein = groesse * 0.9;
            var (titelgroesse, titel) = PdfBericht.Titel(i);
            _body.Append(Absatz([Lauf(string.Join('\n', titel), fett: true, Weiss, titelgroesse)]));
            // Zusammen immer gleich hoch, sonst rutscht die helle Zeile unter das dunkle Kopfbild oder der erste Befund hinein.
            _body.Append(Absatz([Lauf($"{Berichtstexte.Stand(i)} · Die Zweitmeinung", farbe: Hell, groesse: 10)], danach: 1650 - (int)(titel.Count * titelgroesse * 25)));
            foreach (var (b, nr) in i.Gewaehlt.Select((b, n) => (b, n + 1)))
            {
                _body.Append(Befundtitel($"{nr}. {b.Titel}", b.Schwere));
                Spaltenpaar(b.Begruendung, b.Massnahme, groesse - 0.5);
                _body.Append(Absatz([Lauf($"{b.Bereich} · Quelle: ", farbe: Leise, groesse: klein), Verweis(i.Quellen[b.Quelle - 1], klein),
                    Lauf(Berichtstexte.Quellenstand(b), farbe: Leise, groesse: klein)], 90, 180, linie: true));
            }
            if (i.Gewaehlt.Count == 0) OhneBefund();
            Zwischentitel("Was geprüft wurde");
            _body.Append(Gelesenes(Berichtstexte.Gelesenes(i).Append(("Alle Bereiche", Berichtstexte.Kurz(i.Zahlen)))));
            // Nach einer Tabelle braucht Word immer einen Absatz.
            _body.Append(Berichtstexte.MitEreignis(i) ? Absatz(Berichtstexte.Schwelle(i.Schwellen), 60, 0, leise: true) : Absatz([]));
        }

        private void OhneBefund()
        {
            var (titel, text) = Berichtstexte.OhneBefund(i.Zahlen);
            Zwischentitel(titel);
            _body.Append(Absatz(text, danach: 200));
        }

        private static Table Gelesenes(IEnumerable<(string Links, string Rechts)> zeilen)
        {
            var breiten = Anteile(0.36, 0.64);
            return Tabelle(breiten, zeilen.Select(z => Zeile(Zelle(breiten[0], z.Links), Zelle(breiten[1], z.Rechts))));
        }

        // Voller Bericht

        private void Voll()
        {
            _body.Append(Absatz([Lauf("Vertraulich", farbe: Hell)], danach: 3600, rechts: true));
            _body.Append(Absatz([Lauf(i.Kunde, fett: true, Weiss, i.Kunde.Length > 60 ? 20 : i.Kunde.Length > 18 ? 32 : 56)], danach: 160));
            _body.Append(Absatz([Lauf("Assessment der Citrix- und\nMicrosoft-Umgebung", farbe: Gruen, groesse: 24)], danach: 200));
            _body.Append(Absatz([Lauf(i.Artname, farbe: Hell, groesse: 12)], danach: 1600));
            _body.Append(Absatz([Lauf(Berichtstexte.Stand(i), farbe: Weiss)]));
            var fehlt = string.Join(", ", i.Bereiche.Where(b => !b.Gelesen).Select(b => b.Name));
            _body.Append(Absatz([Lauf($"Gelesene Bereiche: {i.Bereiche.Count(b => b.Gelesen)} von {i.Bereiche.Count}{(fehlt.Length > 0 ? $"\nNicht gelesen: {fehlt}" : "")}", farbe: Hell)]));

            Uebersicht();
            var umbruch = true;
            foreach (var b in i.Bereiche)
            {
                Bereich(b, umbruch || b.Abweichungen.Count > 0);
                umbruch = b.Abweichungen.Count > 0;
            }
            Auswertungen();
            Stabilitaet();
            Grundlagen();
        }

        private void Uebersicht()
        {
            Ueberschrift("Übersicht", neueSeite: true);
            _body.Append(Absatz($"{Berichtstexte.Stand(i)} · {Berichtstexte.Kurz(i.Zahlen)}", danach: 80, leise: true, mitNaechstem: true));
            var breiten = Anteile(0.19, 0.08, 0.09, 0.08, 0.12, 0.14, 0.1, 0.2);
            _body.Append(Tabelle(breiten, i.Bereiche.Select(b =>
            {
                int?[] zahlen = b.Zahlen is { AllesOffen: true } ? new int?[6] : [b.Zahlen?.Hoch, b.Zahlen?.Mittel, b.Zahlen?.Tief, b.Zahlen?.Akzeptiert, b.Zahlen?.NichtPruefbar, b.Zahlen?.Erfuellt];
                return Zeile([Zelle(breiten[0], b.Name, fett: true), .. zahlen.Select((z, n) => Zelle(breiten[n + 1], z?.ToString() ?? "–", farbe: z is null or 0 ? Leise : null)), Zelle(breiten[7], b.Umfang)]);
            }).Prepend(Kopfzeile(breiten, "Bereich", "Hoch", "Mittel", "Tief", "Akzeptiert", "Nicht prüfbar", "Erfüllt", "Gelesen"))));
            if (i.Gewaehlt.Count > 0)
            {
                Zwischentitel("Die wichtigsten Befunde");
                var spalten = Anteile(0.68, 0.17, 0.15);
                _body.Append(Tabelle(spalten, i.Gewaehlt.Select((b, n) => Zeile(Zelle(spalten[0], $"{n + 1}. {b.Titel}", fett: true), Zelle(spalten[1], b.Bereich),
                    Zelle(spalten[2], [Absatz([Schwerewort(b.Schwere)], 50, 50)]))).Prepend(Kopfzeile(spalten, "Befund", "Bereich", "Schwere"))));
            }
            else if (Berichtstexte.Offen(i.Zahlen) == 0) OhneBefund();
        }

        private void Bereich(Berichtsbereich b, bool neueSeite)
        {
            Ueberschrift(b.Name, neueSeite);
            _body.Append(Absatz(Berichtstexte.Kopf(b), leise: true, mitNaechstem: true));
            if (b.Grundlage is { } grundlage) _body.Append(Absatz(grundlage, mitNaechstem: true));
            if (Berichtstexte.Aussage(b) is { Length: > 0 } satz) _body.Append(Absatz(satz, 40));
            foreach (var x in b.Abweichungen) Befund(x);
            if (b.NichtPruefbar.Count > 0)
            {
                Zwischentitel("Nicht prüfbar");
                var breiten = Anteile(0.46, 0.54);
                _body.Append(Tabelle(breiten, b.NichtPruefbar.Select(l => new TableRow(Zelle(breiten[0], [Absatz([Lauf(l.Titel)], 50), Absatz([Lauf(Berichtstexte.Herkunft(l), farbe: Leise, groesse: 9)], 0, 50)]), Zelle(breiten[1], l.Grund))).Prepend(Kopfzeile(breiten, "Regel", "Grund"))));
            }
            Liste("Erfüllt", Berichtstexte.ErfuelltSatz, b.Erfuellt);
            Liste("Unter der Schwelle", Berichtstexte.UnterSchwelleSatz, b.UnterSchwelle ?? []);
            Liste("Nicht anwendbar", Berichtstexte.NichtAnwendbarSatz, b.NichtAnwendbar);
            Tabellen(b.Auswertungen ?? []);
        }

        private void Liste(string titel, string satz, IReadOnlyList<Regelzeile> punkte)
        {
            if (punkte.Count == 0) return;
            Zwischentitel(titel);
            _body.Append(Absatz(satz, leise: true, mitNaechstem: true));
            foreach (var punkt in punkte) _body.Append(Absatz([Lauf($"•  {Berichtstexte.Zusatz(punkt)}  "), Lauf(Berichtstexte.Herkunft(punkt), farbe: Leise, groesse: 9)], danach: 20));
        }

        private void Befund(Berichtsbefund b)
        {
            var breiten = Anteile(0.25, 0.25, 0.5);
            _body.Append(Befundtitel(b.Titel, b.Schwere));
            _body.Append(Tabelle(breiten, Kopfzeile(breiten, "Gelesen", Berichtstexte.Vorgabekopf(b), "Betroffen"),
                new TableRow(Zelle(breiten[0], b.Gelesen.Length > 0 ? b.Gelesen : "–", mitNaechstem: true), Zelle(breiten[1], b.Vorgabe, mitNaechstem: true), Zelle(breiten[2], Berichtstexte.Betroffen(b), mitNaechstem: true))));
            // Ohne Absatz dazwischen verbindet Word die beiden Tabellen zu einer.
            _body.Append(Absatz([Lauf("", groesse: 4)], mitNaechstem: true));
            Spaltenpaar(b.Begruendung, b.Massnahme, 9);
            void Benannt(string name, string text) => _body.Append(Absatz([Lauf(name, fett: true), Lauf(text)], 80));
            if (Berichtstexte.Namen(b) is { } namen) Benannt(Berichtstexte.Namenkopf(b), namen);
            if (Berichtstexte.Systeme(b) is { } systeme) Benannt("Betroffene Systeme: ", systeme);
            if (b.Luecken.Length > 0) Benannt(Berichtstexte.Lueckenkopf(b), b.Luecken);
            if (b.AkzeptiertWeil is { } weil) Benannt("Bewusst akzeptiert: ", weil);
            _body.Append(Absatz([Lauf(Berichtstexte.Herkunft(b), farbe: Leise, groesse: 9)], 80, 160, linie: true));
            if (b.KiAnalyse is not { } analyse) return;
            foreach (var (absatz, n) in Berichtstexte.KiAnalyse(analyse).Select((a, n) => (a, n)))
                _body.Append(Absatz([Lauf(absatz.Fett, fett: true), n == 0 ? Lauf(absatz.Text, farbe: Leise, groesse: 9) : Lauf(absatz.Text)], mitNaechstem: n == 0 || absatz.Text.Length == 0, balken: true));
            _body.Append(Absatz([Lauf("", groesse: 5)]));
        }

        private void Auswertungen()
        {
            if (i.Auswertungen is not { } teile) return;
            Ueberschrift(Berichtstexte.UmgebungTitel, neueSeite: true);
            _body.Append(Absatz(Berichtstexte.UmgebungSatz, leise: true, mitNaechstem: true));
            Tabellen(teile);
        }

        private void Tabellen(IReadOnlyList<Auswertungsteil> teile)
        {
            foreach (var a in teile)
            {
                Zwischentitel(a.Titel);
                if (a.Einleitung.Length > 0) _body.Append(Absatz(a.Einleitung, leise: true, mitNaechstem: a.Zeilen.Count > 0));
                foreach (var l in a.Luecken) _body.Append(Absatz(Berichtstexte.Luecke + l, mitNaechstem: a.Zeilen.Count > 0));
                if (a.Zeilen.Count > 0)
                {
                    var breiten = Anteile(Berichtstexte.Spalten(a));
                    // Ohne CantSplit, damit sehr hohe Zeilen umbrechen dürfen
                    _body.Append(Tabelle(breiten, a.Zeilen.Select(z => new TableRow(z.Select((text, n) => Zelle(breiten[n], text)))).Prepend(Kopfzeile(breiten, [.. a.Spalten]))));
                }
                if (a.Fussnote.Length > 0) _body.Append(Absatz(a.Fussnote, 60, leise: true));
            }
        }

        private void Stabilitaet()
        {
            Ueberschrift("Stabilität", neueSeite: true);
            if (i.Stabilitaet is not { } st) _body.Append(Absatz(Berichtstexte.OhneEreignisse));
            else
            {
                _body.Append(Absatz(Berichtstexte.Kopf(st), danach: 80, leise: true, mitNaechstem: true));
                if (st.Oben.Count == 0) _body.Append(Absatz(st.Ruhig));
                else
                {
                    var breiten = Anteile(0.64, 0.14, 0.11, 0.11);
                    _body.Append(Tabelle(breiten, st.Oben.Select(h => Zeile(
                        Zelle(breiten[0], [Absatz([Lauf(h.Text, fett: true)], 50, h.Modul.Length > 0 ? 0 : 50), .. h.Modul.Length > 0 ? new[] { Absatz([Lauf(Berichtstexte.Verbindung(h), farbe: Leise, groesse: 9)], 0, 50) } : []]),
                        Zelle(breiten[1], [Absatz([Schwerewort(h.Schwere)], 50, 50)]), Zelle(breiten[2], h.Anzahl.ToString()), Zelle(breiten[3], h.Worker.ToString())))
                        .Prepend(Kopfzeile(breiten, "Häufigste Ereignisse", "Schwere", "Anzahl", "Worker"))));
                }
                if (st.Oben.Count > 0 && st.NichtPruefbar > 0) _body.Append(Absatz(st.Offen, 60));
                _body.Append(Absatz(Berichtstexte.Schwelle(st.Schwellen), 60, leise: true));
            }
            if (i.Ki.Count == 0) return;
            Zwischentitel("Ereignisse ohne geprüfte Regel");
            foreach (var k in i.Ki)
                _body.Append(Absatz([Lauf(Berichtstexte.Kopf(k), fett: true), Lauf(Berichtstexte.Menge(k))], mitNaechstem: true, balken: true),
                    Absatz([Lauf("Mögliche Ursache: " + k.Ursache)], mitNaechstem: true, balken: true), Absatz([Lauf("Empfehlung: " + k.Empfehlung)], mitNaechstem: true, balken: true),
                    Absatz([Lauf(Berichtstexte.KiHinweis, farbe: Leise, groesse: 9)], balken: true), Absatz([Lauf("", groesse: 5)]));
        }

        private void Grundlagen()
        {
            Ueberschrift("Grundlagen", neueSeite: false);
            Zwischentitel("Was gelesen wurde");
            _body.Append(Gelesenes(Berichtstexte.Gelesenes(i)));
            foreach (var satz in Berichtstexte.Einschraenkungen(i)) _body.Append(Absatz(satz, 40, leise: true));
            Zwischentitel("So wurde bewertet");
            _body.Append(Absatz(Berichtstexte.SoBewertet(i)));
            if (i.Listenhinweis is { } hinweis) _body.Append(Absatz(hinweis, 40, leise: true));
            if (i.Quellen.Count == 0) return;
            Zwischentitel("Quellen");
            foreach (var (quelle, nr) in i.Quellen.Select((q, n) => (q, n + 1))) _body.Append(Absatz([Lauf($"[{nr}] "), Verweis(quelle, 10)], danach: 20));
        }
    }
}
