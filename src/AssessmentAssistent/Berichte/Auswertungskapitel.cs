using System.Globalization;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Sicherheit;
using static AssessmentAssistent.Berichte.Berichtssammler;
using static AssessmentAssistent.Berichte.Berichtstexte;

namespace AssessmentAssistent.Berichte;

/// <summary>Eine Auswertung im vollen Bericht. PDF und Word setzen dieselbe Tabelle.</summary>
/// <param name="Zeilen">Leer, wenn nichts gelesen wurde oder nichts gefunden ist. Was davon gilt, sagen Lücken und Einleitung.</param>
/// <param name="Luecken">Was nicht gelesen ist und warum.</param>
public sealed record Auswertungsteil(string Titel, string Einleitung, IReadOnlyList<string> Spalten, IReadOnlyList<IReadOnlyList<string>> Zeilen, string Fussnote, IReadOnlyList<string> Luecken);

public static class Auswertungskapitel
{
    /// <summary>So viele Zeilen zeigt auch die Seite «Umgebung» auf einmal.</summary>
    private const int HoechstensZeilen = 20;
    /// <summary>Was abläuft, soll dastehen. Hunderte Zeilen helfen aber niemandem.</summary>
    private const int HoechstensFaellig = 40;
    private const int HoechstensWerte = 6;

    /// <param name="nummer">Gibt einer Quelle ihre Nummer im Verzeichnis des Berichts.</param>
    public static IReadOnlyList<Auswertungsteil> Umgebung(Umgebungsbild bild, Listen listen, Grenzwerte grenzwerte, DateOnly stichtag, IReadOnlySet<string> abgewaehlt, Func<string, int> nummer)
    {
        if (bild.Worker == 0) return [];
        var teile = new List<Auswertungsteil>();
        string Quelle(string adresse, DateOnly geprueftAm) => $"[{nummer(adresse)}], Stand {Datum(geprueftAm)}";
        string Vorwarnung(int tage) => $"Stand am {Datum(stichtag)}. Vorwarnung ab {Anzahl(tage, "Tag", "Tagen")}, Erfahrungswert fleXunite.";
        // Namen helfen bei den wenigen, die abweichen
        string Aus(IReadOnlyList<string> namen, int alle) => namen.Count * 2 > alle ? $"{namen.Count}" : $"{namen.Count} ({Aufzaehlung(namen, 4)})";
        string Auf(IReadOnlyList<string> worker) => Aus(worker, bild.Worker);
        // Support-Ende und Zertifikate zählen auch gewöhnliche Server
        string AufSystemen(IReadOnlyList<string> systeme) => Aus(systeme, bild.Worker + bild.Server);
        var spalte = bild.Server > 0 ? "Systeme" : "Worker";

        void Teil<T>(string name, string titel, Auswertung<T> a, Func<T, Tabelle> setze) where T : class { if (!abgewaehlt.Contains(name)) teile.Add(Setze(titel, a, setze)); }

        Teil(Berichtswahl.Supportende, "Support-Ende", bild.Supportende, s => new(s.Zeilen.Count + s.Aelter.Count == 0 ? "Kein Produkt mit belegtem Termin gefunden." : "",
            ["Produkt", spalte, "Termin", "Stand", "Quelle"],
            s.Aelter.Select(a => new[] { a.Text, AufSystemen(a.Worker), "kein belegter Termin", "älter als Versionen mit belegtem Termin", "" }).Concat(s.Zeilen.Select(z => new[] { z.Termin.Hinweis is { Length: > 0 } hinweis ? $"{z.Produkt} ({hinweis})" : z.Produkt, AufSystemen(z.Worker), z.Termin.Anzeige, z.Stand, Quelle(z.Termin.Quelle, z.Termin.GeprueftAm) })),
            (s.OhneTermin.Count > 0 ? $"Ohne belegten Termin: {Aufzaehlung(s.OhneTermin, 10)}. " : "") + Vorwarnung(grenzwerte.SupportTage)));

        Teil(Berichtswahl.Unterschiede, "Unterschiede zwischen den Workern", bild.Unterschiede, u => new(
            $"Hinweis, keine Abweichung von einer Vorgabe. {Anzahl(u.Gleich, "Merkmal ist", "Merkmale sind")} überall gleich.{(u.Unterschiede.Count == 0 ? " Keine Unterschiede gefunden." : "")}",
            ["Merkmal", "Die meisten Worker", "Anders"],
            u.Unterschiede.Take(HoechstensZeilen).Select(m => new[] { m.Merkmal, m.Meiste?.Text ?? "kein häufigster Wert", string.Join("\n", Gekuerzt([.. m.Andere.Select(a => $"{Aufzaehlung(a.Worker, 6)}: {a.Text}")], HoechstensWerte, "weitere Werte")) }),
            Weitere(u.Unterschiede.Count - HoechstensZeilen, "weiterer Unterschied", "weitere Unterschiede")));

        Teil(Berichtswahl.Zertifikate, "Zertifikate", bild.Zertifikate, liste =>
        {
            var faellig = liste.Count(z => z.Frist != Frist.Spaeter); // Sie stehen in der Liste zuoberst
            var gezeigt = Math.Clamp(faellig, HoechstensZeilen, HoechstensFaellig);
            return new(liste.Count == 0 ? "Im Speicher des Computers liegen keine Zertifikate." : "", ["Name", spalte, "Läuft ab"],
                liste.Take(gezeigt).Select(z => new[] { $"{z.Name} ({z.Zweck}, {(z.SelbstSigniert ? "selbst signiert" : z.Herausgeber)})", AufSystemen(z.Worker), Datum(z.GueltigBis) + (z.Frist == Frist.Spaeter ? "" : ", " + z.Stand) }),
                $"{Weitere(liste.Count - gezeigt, "weiteres Zertifikat", "weitere Zertifikate", davon: faellig > gezeigt ? $", davon {faellig - gezeigt} bald oder abgelaufen," : "")} {Vorwarnung(grenzwerte.ZertifikatTage)}".Trim());
        });

        Teil(Berichtswahl.TeamsEdge, "Teams und Edge", bild.TeamsEdge, t =>
        {
            string JeWert(IEnumerable<Wert> werte) => Kette([.. werte.Select(w => $"{w.Text} auf {Auf(w.Worker)}")], HoechstensWerte);
            var zeilen = t.Voraussetzungen.Select(v => new[] { v.Text, v.Anzeige + (v.Stand != Erfuellung.Erfuellt && v.Worker.Count > 0 && v.Worker.Count < bild.Worker ? $" ({Aufzaehlung(v.Worker, 4)})" : "")
                + (v.Stand == Erfuellung.Fehlt && v.Grund.Length > 0 ? ", " + v.Grund : "") }).ToList();
            if (t.Klassisch is { } k) zeilen.Add(["Klassisches Teams", k.Anzeige + (k.Worker.Count > 0 && k.Worker.Count < bild.Worker ? $" ({Aufzaehlung(k.Worker, 4)})" : "")]);
            if (t.EdgeVersionen.Count > 0) zeilen.Add(["Edge", JeWert(t.EdgeVersionen)]);
            zeilen.AddRange(t.EdgeRichtlinien.Select(r => new[] { $"Edge: {r.Merkmal}", JeWert(r.Meiste is { } m ? r.Andere.Prepend(m) : r.Andere) }));
            return new("Geprüft sind die Voraussetzungen, nicht ob eine Sitzung optimiert lief. Zu Edge nur Angaben, kein Urteil.", ["Voraussetzung", "Stand"], zeilen, $"Quelle zu Teams: {Quelle(TeamsEdge.Quelle, TeamsEdge.GeprueftAm)}{(t.Klassisch is null ? "" : $". Zum klassischen Teams: {Quelle(TeamsEdge.QuelleKlassisch, TeamsEdge.GeprueftAm)}")}");
        });

        Teil(Berichtswahl.Ballast, "Möglicher Ballast", bild.Ballast, b =>
        {
            string[] Zeile(string art, IReadOnlyList<Wert> liste, string menge) => [art, menge + (liste.Count == 0 ? "" : ": " + Kette([.. liste.Select(w => w.Worker.Count == bild.Worker ? w.Text : $"{w.Text} ({w.Worker.Count} von {bild.Worker})")], HoechstensZeilen))];
            return new("Microsoft nennt diese Punkte als Kandidaten zum Abschalten auf VDI. Ob sie gebraucht werden, entscheidet der Kunde.", ["Art", "Aktiv"],
            [
                Zeile("Dienste", b.Dienste, $"{b.Dienste.Count} von {listen.Ballast.Dienste.Count} Kandidaten"),
                Zeile("Geplante Aufgaben", b.Aufgaben, $"{b.Aufgaben.Count} von {listen.Ballast.Aufgaben.Count} Kandidaten"),
                Zeile("Autostarts des Computers", b.Autostarts, $"{Anzahl(b.Autostarts.Count, "Eintrag", "Einträge")} ohne Empfehlung des Herstellers"),
            ], $"Quelle: {Quelle(listen.Ballast.Quelle, listen.Ballast.GeprueftAm)}");
        });
        return teile;
    }

    /// <summary>Im Bericht nur Tabellen, die Kurven bleiben in der App.</summary>
    public static IReadOnlyList<Auswertungsteil> Betrieb(Betriebsbild bild, Grenzwerte grenzwerte, IReadOnlySet<string> abgewaehlt, Func<string, int> nummer, bool mitFehlschlaegen = true)
    {
        if (!bild.Vorhanden) return [];
        var teile = new List<Auswertungsteil>();
        string Quelle(string adresse) => $"Quelle: [{nummer(adresse)}], Stand {Datum(Auswertungen.Betrieb.GeprueftAm)}.";
        static string Zeitraum(DateTime? von, DateTime? bis) => von is { } v && bis is { } b ? $" vom {Datum(v)} bis {Datum(b)}" : "";
        // Windows nennt die Dauer der Gruppenrichtlinien in ganzen Sekunden, 0 heisst dort nicht «sofort»
        static string Sekunden(double? s) => s is null ? "keine Werte" : s <= 0 ? "unter 1 s" : $"{Dezimal(s.Value)} s";
        void Teil<T>(string name, string titel, Auswertung<T> a, Func<T, Tabelle> setze) where T : class { if (!abgewaehlt.Contains(name)) teile.Add(Setze(titel, a, setze)); }

        Teil(Berichtswahl.Anmeldung, "Anmeldedauer", bild.Anmeldung, a => new(
            $"Median {Sekunden(a.Median)} {(a.NurGruppenrichtlinien ? "für die Gruppenrichtlinien, mittlerer Worker," : "aus")} {Tausend(a.Anzahl)} Anmeldungen"
                + $"{Zeitraum(a.Von, a.Bis)}."
                + (a.Langsamste10 is > 0 and var p90 ? $" Jede zehnte dauert länger als {Sekunden(p90)}." : "") + (a.Laengste is { } laengste ? $" Am längsten dauert: {laengste}." : ""),
            [a.NurGruppenrichtlinien ? "Erweiterung der Gruppenrichtlinien" : "Phase", "Median"],
            a.Phasen.Select(p => new[] { p.Name, Sekunden(p.Sekunden) }),
            (a.NurGruppenrichtlinien ? "" : $"Die Phasen laufen teils gleichzeitig, ihre Summe entspricht nicht der Gesamtdauer. {Quelle(Auswertungen.Betrieb.QuellePhasen)} ")
                + $"{(a.Auffaellig ? "Auffällig: Der Median liegt auf oder über der Schwelle. " : "")}Auffällig ab {grenzwerte.AnmeldungSekunden} s, Erfahrungswert fleXunite."));

        // Nur mit Zahlen und wenn die Bewertung die Regeln dazu kennt: Sonst stünde in Berichten von früher ein neuer Abschnitt, und sie gälten als geändert. Die Lücke nennt das Kapitel «Citrix»
        if (mitFehlschlaegen && bild.Fehlschlaege.Inhalt is not null) Teil(Berichtswahl.Fehlschlaege, "Fehlgeschlagene Verbindungen", bild.Fehlschlaege, f => new(
            (f.Gesamt is { } gesamt ? $"{Tausend(f.Gescheitert)} von {Tausend(gesamt)} Verbindungen gescheitert{(f.AnteilProzent is { } anteil ? $", {Dezimal(anteil)} %" : "")}" : $"{Tausend(f.Gescheitert)} Verbindungen gescheitert, der Anteil fehlt")
                + $"{Zeitraum(f.Von, f.Bis)}.{(f.Gruppen.Count > 0 ? $" Betroffen: {Kette([.. f.Gruppen.Select(g => $"{g.Name} ({Tausend(g.Gescheitert)}{(g.AnteilProzent is { } p ? $", {Dezimal(p)} %" : "")})")], HoechstensWerte)}." : "")}",
            ["Ursache", "Anzahl", "Zuletzt", "Zuerst prüfen"],
            f.Ursachen.Take(HoechstensZeilen).Select(u => new[] { u.Name, Tausend(u.Anzahl), u.Letztes is { } l ? Datum(l) : "", u.Pruefen }),
            $"{Weitere(f.Ursachen.Count - HoechstensZeilen, "weitere Ursache", "weitere Ursachen", "Betrieb")} {(f.Abgebrochen > 0 ? $"{Anzahl(f.Abgebrochen, "Abbruch", "Abbrüche")} durch Benutzer nicht mitgezählt. " : "")}Citrix zählt Wiederverbindungen nicht als Anmeldung, der Anteil ist eine Näherung. {Quelle(Regeln.Verbindungsfehler.Quelle).Replace(Datum(Auswertungen.Betrieb.GeprueftAm), Datum(Regeln.Verbindungsfehler.StandDerQuelle))} Auffällig über {Regeln.Verbindungsfehler.AuffaelligProzent} %, Erfahrungswert fleXunite.".Trim()));

        Teil(Berichtswahl.Auslastung, "Auslastung", bild.Auslastung, a =>
        {
            string Wert(double? z, string worker) => z is null ? "keine Werte" : $"{z} % ({worker}){(z >= grenzwerte.AuslastungProzent ? ", auffällig" : "")}";
            // Die am stärksten ausgelasteten Gruppen fehlen nie
            var gezeigt = a.Gruppen.OrderByDescending(g => Math.Max(g.CpuMax ?? 0, g.SpeicherMax ?? 0)).Take(HoechstensZeilen).ToHashSet();
            return new($"Höchste Stundenwerte aus dem Citrix Monitor Service{Zeitraum(a.Von, a.Bis)}.{(a.Einzelplaetze > 0 ? $" Dazu {Anzahl(a.Einzelplaetze, "persönlicher Arbeitsplatz", "persönliche Arbeitsplätze")}, nur gezählt." : "")}",
                ["Bereitstellungsgruppe", "Worker", "Sitzungen je Worker, höchstens", "CPU", "Speicher"],
                a.Gruppen.Where(gezeigt.Contains).Select(g => new[] { g.Name, $"{g.Worker}", $"{g.SitzungenMax}", Wert(g.CpuMax, g.CpuWorker), Wert(g.SpeicherMax, g.SpeicherWorker) }),
                $"{Weitere(a.Gruppen.Count - gezeigt.Count, "weitere Bereitstellungsgruppe", "weitere Bereitstellungsgruppen", "Betrieb")} Auffällig ab {grenzwerte.AuslastungProzent} %, Erfahrungswert fleXunite.".Trim());
        });

        Teil(Berichtswahl.Container, "FSLogix-Container", bild.Container, c => new(
            c.FreiProzent is { } frei ? $"{Math.Floor(frei)} % frei, {Speichermenge(c.FreiGB!.Value, c.GesamtGB!.Value)}.{(c.WenigPlatz ? $" Weniger als {Auswertungen.Betrieb.WenigPlatzProzent} %." : "")}" : "Freier Platz nicht gelesen.",
            ["Container", "Anzahl"],
            [
                .. c.Klassen.Select(k => new[] { k.Name, Tausend(k.Anzahl) }), ["Alle Container", Tausend(c.Anzahl)],
                ["Ohne Änderung seit 90 Tagen (lange nicht benutzt)", Tausend(c.Ohne90Tage)],
                c.Verwaist is not null && c.KeinesPruefbar ? ["Konto existiert nicht mehr", $"bei allen {Tausend(c.Anzahl)} nicht prüfbar"]
                    : c.Verwaist is { } verwaist
                    ? ["Konto existiert nicht mehr (verwaist)", $"{Tausend(verwaist)}, zusammen {Dezimal(c.VerwaistGB ?? 0)} GB{(c.KontoNichtPruefbar > 0 ? $". Bei {Tausend(c.KontoNichtPruefbar)} nicht prüfbar" : "")}"]
                    : ["Konto existiert nicht mehr", "nicht geprüft, das Verzeichnis hat nicht geantwortet"],
            ],
            $"Microsoft empfiehlt unter {Auswertungen.Betrieb.WenigPlatzProzent} % einen Alarm. {Quelle(Auswertungen.Betrieb.QuelleContainer)} Einteilung nach Grösse und 90 Tage: Erfahrungswert fleXunite."));
        return teile;
    }

    /// <summary>Die drei Karten der Seite «Programme». Sie stehen im Kapitel «Programme» unter den Befunden.</summary>
    public static IReadOnlyList<Auswertungsteil> Programme(Programmbild bild, (int Worker, int Server) alle, DateTime datenVom, IReadOnlySet<string> abgewaehlt)
    {
        var teile = new List<Auswertungsteil>();
        string Rolle(IReadOnlyList<string> namen, int von, string rolle) => $"{namen.Count} {rolle}{(namen.Count * 2 > von ? "" : $" ({Aufzaehlung(namen, 4)})")}";
        string Auf(IReadOnlyList<string> worker, IReadOnlyList<string> server) =>
            string.Join(", ", new[] { worker.Count > 0 ? Rolle(worker, alle.Worker, "Worker") : "", server.Count > 0 ? Rolle(server, alle.Server, "Server") : "" }.Where(t => t.Length > 0));
        void Teil<T>(string name, string titel, Auswertung<T> a, Func<T, Tabelle> setze) where T : class { if (!abgewaehlt.Contains(name)) teile.Add(Setze(titel, a, setze)); }

        // Ohne Liste steht dieser Satz schon am Anfang des Kapitels
        if (bild.ListeVom is not null)
            Teil(Berichtswahl.Luecken, "Bekannte Sicherheitslücken", bild.Luecken(), l => new(
                l.Offen.Count == 0 ? $"{Anzahl(l.Geprueft, "geprüftes Produkt", "geprüfte Produkte")}, keine offenen Lücken gefunden."
                    : $"{l.Offen.Count} von {Anzahl(l.Geprueft, "geprüften Produkt", "geprüften Produkten")} {(l.Offen.Count == 1 ? "hat" : "haben")} offene Lücken, für die es eine Korrektur gibt.",
                ["Programm", "Gelesen", "Behoben ab", "Offene Lücken", "Systeme"],
                l.Offen.Select(z => new[] { z.Name, z.Gelesen, z.BehobenAb, $"{z.Luecken}{(z.Ausgenutzt > 0 ? $", davon {z.Ausgenutzt} ausgenutzt" : "")}{(z.Schwere is null ? ", Korrektur noch in der Frist" : "")}", Auf(z.Worker, z.Server) }),
                $"«Ausgenutzt» laut Verzeichnis der US-Behörde CISA. Schwere und Frist von {Anzahl(bild.Frist, "Tag", "Tagen")} sind Erfahrungswerte fleXunite."
                    + (l.SeitDemLesen == 0 ? "" : $" Seit dem Lesen am {Datum(datenVom)} {(l.SeitDemLesen == 1 ? "ist 1 weitere Lücke" : $"sind {l.SeitDemLesen} weitere Lücken")} bekannt geworden.")));

        Teil(Berichtswahl.NichtGeprueft, "Nicht geprüft", bild.NichtGeprueft(), u =>
        {
            var zeilen = new List<string[]>();
            if (u.Unbekannt.Count > 0) zeilen.Add([$"{(u.Unbekannt.Count == 1 ? "1 Programm" : $"{u.Unbekannt.Count} Programme")} kennt die Liste nicht. Das heisst nicht, dass {(u.Unbekannt.Count == 1 ? "es sicher ist" : "sie sicher sind")}.",
                string.Join(", ", Gekuerzt([.. u.Unbekannt], HoechstensFaellig, "weitere in der App auf der Seite «Programme»"))]);
            if (u.NichtPruefbar.Count > 0) zeilen.Add([u.NichtPruefbar.Count == 1 ? "1 bekanntes Produkt ist nicht prüfbar." : $"{u.NichtPruefbar.Count} bekannte Produkte sind nicht prüfbar.", string.Join("\n", u.NichtPruefbar)]);
            return new(zeilen.Count == 0 ? "Alle gelesenen Programme sind geprüft." : "", ["Was", "Angaben"], zeilen, u.OhneUpdates ? "Updates mit KB-Nummer, meist zu Office, sind nicht mitgezählt." : "");
        });

        if (bild.ListeVom is { } vom)
            Teil(Berichtswahl.NeuereVersion, "Neuere Version vorhanden", bild.NeuereVersion(), n => new(
                n.Count == 0 ? "Keine neuere Version bekannt." : "Hinweis, kein Befund. Eine ältere Version kann gewollt sein.", ["Programm", "Gelesen", "Neuste Version", "Systeme"],
                n.Take(HoechstensFaellig).Select(z => new[] { z.Name, z.Gelesen, z.Neuste, Auf(z.Worker, z.Server) }),
                $"{Weitere(n.Count - HoechstensFaellig, "weitere Version", "weitere Versionen", "Programme")} Neuste Version laut Paketverzeichnis winget, Stand {Datum(vom.ToLocalTime())}. Die Angaben pflegt dort die Gemeinschaft, nicht immer der Hersteller.".Trim()));
        return teile;
    }

    private sealed record Tabelle(string Einleitung, string[] Spalten, IEnumerable<string[]> Zeilen, string Fussnote);

    private static Auswertungsteil Setze<T>(string titel, Auswertung<T> a, Func<T, Tabelle> setze) where T : class
    {
        var t = a.Inhalt is { } inhalt ? setze(inhalt) : new("", [], [], "");
        return new(titel, Sauber(t.Einleitung), t.Spalten, [.. t.Zeilen.Select(z => z.Select(Sauber).ToArray())], Sauber(t.Fussnote), [.. a.Luecken.Select(Sauber)]);
    }

    private static string Dezimal(double z) => Math.Round(z, 1, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture).Replace('.', ',');
    private static string Tausend(int n) => n.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '’');
    private static string Speichermenge(double frei, double gesamt) => gesamt >= 1024 ? $"{Dezimal(frei / 1024)} von {Dezimal(gesamt / 1024)} TB" : $"{Dezimal(frei)} von {Dezimal(gesamt)} GB";

    /// <summary>Gekürzte Tabellen sagen immer, wie viel fehlt.</summary>
    private static string Weitere(int n, string eins, string viele, string seite = "Umgebung", string davon = "") => n <= 0 ? "" : $"{Anzahl(n, eins, viele)}{davon} in der App auf der Seite «{seite}».";

    /// <summary>Kürzt erst, wenn dadurch mindestens zwei Werte wegfallen.</summary>
    private static string[] Gekuerzt(string[] werte, int hoechstens, string rest) => werte.Length <= hoechstens + 1 ? werte : [.. werte[..hoechstens], $"{werte.Length - hoechstens} {rest}"];

    private static string Kette(string[] werte, int hoechstens)
    {
        var teile = Gekuerzt(werte, hoechstens, "weitere");
        return teile.Length == werte.Length ? string.Join(", ", teile) : $"{string.Join(", ", teile[..^1])} und {teile[^1]}";
    }

    private static string Aufzaehlung(IReadOnlyList<string> namen, int hoechstens)
    {
        string[] teile = namen.Count > hoechstens ? [.. namen.Take(hoechstens - 1), $"{namen.Count - hoechstens + 1} weitere"] : [.. namen];
        return teile.Length < 2 ? string.Concat(teile) : $"{string.Join(", ", teile[..^1])} und {teile[^1]}";
    }
}
