using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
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

    /// <param name="nummer">Gibt einer Quelle ihre Nummer im Verzeichnis des Berichts.</param>
    public static IReadOnlyList<Auswertungsteil> Umgebung(Umgebungsbild bild, Listen listen, Grenzwerte grenzwerte, DateOnly stichtag, IReadOnlySet<string> abgewaehlt, Func<string, int> nummer)
    {
        if (bild.Worker == 0) return [];
        var teile = new List<Auswertungsteil>();
        string Quelle(string adresse, DateOnly geprueftAm) => $"[{nummer(adresse)}], geprüft {Datum(geprueftAm)}";
        string Vorwarnung(int tage) => $"Stand am {Datum(stichtag)}. Vorwarnung ab {Anzahl(tage, "Tag", "Tagen")}, Erfahrungswert fleXunite.";
        // Namen helfen bei den wenigen, die abweichen
        string Auf(IReadOnlyList<string> worker) => worker.Count * 2 > bild.Worker ? $"{worker.Count}" : $"{worker.Count} ({Aufzaehlung(worker, 4)})";

        void Teil<T>(string name, string titel, Auswertung<T> a, Func<T, (string Einleitung, string[] Spalten, IEnumerable<string[]> Zeilen, string Fussnote)> setze) where T : class
        {
            if (abgewaehlt.Contains(name)) return;
            var (einleitung, spalten, zeilen, fussnote) = a.Inhalt is { } inhalt ? setze(inhalt) : ("", [], [], "");
            teile.Add(new(titel, Sauber(einleitung), spalten, [.. zeilen.Select(z => z.Select(Sauber).ToArray())], Sauber(fussnote), [.. a.Luecken.Select(Sauber)]));
        }

        Teil(Berichtswahl.Supportende, "Support-Ende", bild.Supportende, s => (s.Zeilen.Count == 0 ? "Kein Produkt mit belegtem Termin gefunden." : "",
            ["Produkt", "Worker", "Termin", "Stand", "Quelle"],
            s.Zeilen.Select(z => new[] { z.Termin.Hinweis is { Length: > 0 } hinweis ? $"{z.Produkt} ({hinweis})" : z.Produkt, Auf(z.Worker), z.Termin.Anzeige, z.Stand, Quelle(z.Termin.Quelle, z.Termin.GeprueftAm) }),
            (s.OhneTermin.Count > 0 ? $"Ohne belegten Termin: {Aufzaehlung(s.OhneTermin, 10)}. " : "") + Vorwarnung(grenzwerte.SupportTage)));

        Teil(Berichtswahl.Unterschiede, "Unterschiede zwischen den Workern", bild.Unterschiede, u => (
            $"Hinweis, keine Abweichung von einer Vorgabe. {Anzahl(u.Gleich, "Merkmal ist", "Merkmale sind")} überall gleich.{(u.Unterschiede.Count == 0 ? " Keine Unterschiede gefunden." : "")}",
            ["Merkmal", "Die meisten Worker", "Anders"],
            u.Unterschiede.Take(HoechstensZeilen).Select(m => new[] { m.Merkmal, m.Meiste?.Text ?? "kein häufigster Wert", string.Join("\n", m.Andere.Select(a => $"{Aufzaehlung(a.Worker, 6)}: {a.Text}")) }),
            Weitere(u.Unterschiede.Count - HoechstensZeilen, "weiterer Unterschied", "weitere Unterschiede")));

        Teil(Berichtswahl.Zertifikate, "Zertifikate", bild.Zertifikate, liste =>
        {
            var gezeigt = Math.Max(HoechstensZeilen, liste.Count(z => z.Frist != Frist.Spaeter)); // Was abläuft, steht immer da
            return (liste.Count == 0 ? "Im Speicher des Computers liegen keine Zertifikate." : "", ["Name", "Worker", "Läuft ab"],
                liste.Take(gezeigt).Select(z => new[] { $"{z.Name} ({z.Zweck}, {(z.SelbstSigniert ? "selbst signiert" : z.Herausgeber)})", Auf(z.Worker), Datum(z.GueltigBis) + (z.Frist == Frist.Spaeter ? "" : ", " + z.Stand) }),
                $"{Weitere(liste.Count - gezeigt, "weiteres Zertifikat", "weitere Zertifikate")} {Vorwarnung(grenzwerte.ZertifikatTage)}".Trim());
        });

        Teil(Berichtswahl.TeamsEdge, "Teams und Edge", bild.TeamsEdge, t =>
        {
            string JeWert(IEnumerable<Wert> werte) => string.Join(", ", werte.Select(w => $"{w.Text} auf {Auf(w.Worker)}"));
            var zeilen = t.Voraussetzungen.Select(v => new[] { v.Text, v.Anzeige + (v.Stand != Erfuellung.Erfuellt && v.Worker.Count > 0 && v.Worker.Count < bild.Worker ? $" ({Aufzaehlung(v.Worker, 4)})" : "")
                + (v.Stand == Erfuellung.Fehlt && v.Grund.Length > 0 ? ", " + v.Grund : "") }).ToList();
            if (t.EdgeVersionen.Count > 0) zeilen.Add(["Edge", JeWert(t.EdgeVersionen)]);
            zeilen.AddRange(t.EdgeRichtlinien.Select(r => new[] { $"Edge: {r.Merkmal}", JeWert(r.Meiste is { } m ? r.Andere.Prepend(m) : r.Andere) }));
            return ("Geprüft sind die Voraussetzungen, nicht ob eine Sitzung optimiert lief. Zu Edge nur Angaben, kein Urteil.", ["Voraussetzung", "Stand"], zeilen, $"Quelle zu Teams: {Quelle(TeamsEdge.Quelle, TeamsEdge.GeprueftAm)}");
        });

        Teil(Berichtswahl.Ballast, "Möglicher Ballast", bild.Ballast, b =>
        {
            string[] Zeile(string art, IReadOnlyList<Wert> liste, string menge) => [art, menge + (liste.Count == 0 ? "" : ": " + string.Join(", ", liste.Select(w => w.Worker.Count == bild.Worker ? w.Text : $"{w.Text} ({w.Worker.Count} von {bild.Worker})")))];
            return ("Microsoft nennt diese Punkte als Kandidaten zum Abschalten auf VDI. Ob sie gebraucht werden, entscheidet der Kunde.", ["Art", "Aktiv"],
            [
                Zeile("Dienste", b.Dienste, $"{b.Dienste.Count} von {listen.Ballast.Dienste.Count} Kandidaten"),
                Zeile("Geplante Aufgaben", b.Aufgaben, $"{b.Aufgaben.Count} von {listen.Ballast.Aufgaben.Count} Kandidaten"),
                Zeile("Autostarts des Computers", b.Autostarts, $"{Anzahl(b.Autostarts.Count, "Eintrag", "Einträge")} ohne Empfehlung des Herstellers"),
            ], $"Quelle: {Quelle(listen.Ballast.Quelle, listen.Ballast.GeprueftAm)}");
        });
        return teile;
    }

    /// <summary>Gekürzte Tabellen sagen immer, wie viel fehlt.</summary>
    private static string Weitere(int n, string eins, string viele) => n <= 0 ? "" : $"{Anzahl(n, eins, viele)} in der App auf der Seite «Umgebung».";

    private static string Aufzaehlung(IReadOnlyList<string> namen, int hoechstens)
    {
        string[] teile = namen.Count > hoechstens ? [.. namen.Take(hoechstens - 1), $"{namen.Count - hoechstens + 1} weitere"] : [.. namen];
        return teile.Length < 2 ? string.Concat(teile) : $"{string.Join(", ", teile[..^1])} und {teile[^1]}";
    }
}
