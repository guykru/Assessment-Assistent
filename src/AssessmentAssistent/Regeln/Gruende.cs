using System.Text.RegularExpressions;
using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Regeln;

/// <summary>Warum sich eine Regel nicht prüfen liess. Bei Gleichstand gilt diese Reihenfolge.</summary>
public enum Grundart { EntraFehlt, VerzeichnisFehlt, CitrixFehlt, WorkerFehlt, Rechte, RechteZiel, Zustimmung, WinrmZu, KeineAntwort, AnmeldungZiel, NichtErreichbar, Abgebrochen, AlterSammler, ProtokollSeitStart, ProtokollKurz, ListeFehlt, FslogixFehlt, NichtGesetzt, Weitere }

/// <summary>Wohin der Knopf führt.</summary>
public enum Grundziel { Import, Anleitung, Sicherheitsliste, Keines }

/// <param name="Schritt">Was als Nächstes zu tun ist. Leer bei «Weitere»: Dort steht nur, was der Sammler oder die App gemeldet hat.</param>
/// <param name="Systeme">Leer, wenn kein System gelesen ist, das die Regeln brauchen.</param>
public sealed record Grundgruppe(Grundart Art, string Titel, string Schritt, Grundziel Ziel, IReadOnlyList<string> Systeme, IReadOnlyList<string> RegelIds);

/// <summary>
/// Fasst «nicht prüfbar» nach Grund zusammen und ordnet die Texte ein, die Sammler und App ohnehin schreiben: So gilt es auch für alte ZIP und Bewertungen.
/// Was hier nicht bekannt ist, bleibt wörtlich stehen.
/// </summary>
public static partial class Gruende
{
    private static readonly string[] Vorspann = [Pruefer.VoraussetzungOffen, Pruefer.EinstellungNichtLesbar + ". "];

    public static Grundart Einordnen(string grund, string bereich)
    {
        var text = Kern(grund);
        bool Beginnt(string mit) => text.StartsWith(mit, StringComparison.Ordinal);
        bool Nennt(string wort) => text.Contains(wort, StringComparison.OrdinalIgnoreCase);
        return text switch
        {
            Bewerter.EntraFehlt or "Bereich entra wurde nicht gelesen" or "Bereich mandant wurde nicht gelesen" => Grundart.EntraFehlt,
            "Bereich citrix wurde nicht gelesen" => Grundart.CitrixFehlt,
            "Kein Verwaltungsserver gelesen" when bereich == Verbindungsfehler.Bereich => Grundart.CitrixFehlt,
            "Kein Verwaltungsserver gelesen" or "Bereich ad wurde nicht gelesen" => Grundart.VerzeichnisFehlt,
            "Kein Worker gelesen" or "Kein Server gelesen" => Grundart.WorkerFehlt,
            Pruefer.FslogixFehlt => Grundart.FslogixFehlt,
            "Abgebrochen" => Grundart.Abgebrochen,
            Pruefer.NichtGesetzt => Grundart.NichtGesetzt,
            // Von einem anderen System aus gelesen: Rechte auf dem eigenen Gerät helfen dort nicht
            "Zugriff verweigert, Administratorrechte auf diesem System fehlen" => Grundart.RechteZiel,
            "Name nicht gefunden" => Grundart.NichtErreichbar,
            _ when Beginnt("WinRM antwortet nicht: ") => Grundart.WinrmZu,
            _ when Beginnt("System antwortet gar nicht: ") => Grundart.KeineAntwort,
            _ when Beginnt("Anmeldung nicht möglich: ") => Grundart.AnmeldungZiel,
            // «Antwortet nicht» schreiben Sammler bis 1.16
            _ when Beginnt("Antwortet nicht: ") || Beginnt("Verbindung nicht möglich oder abgebrochen") => Grundart.NichtErreichbar,
            _ when Zeitgrenze().IsMatch(text) => Grundart.Abgebrochen,
            Auswertungen.Umgebungsbild.AlterSammler or "Bereich zustand wurde nicht gelesen" or "Bereich verbindung wurde nicht gelesen" or "Bereich absicherung wurde nicht gelesen" or "Bereich entra-anwendungen wurde nicht gelesen" => Grundart.AlterSammler,
            Sicherheit.Programmpruefung.ListeFehlt => Grundart.ListeFehlt,
            _ when Zustimmung().IsMatch(text) => Grundart.Zustimmung,
            // Das ZIP nennt jede Quelle, die der Sammler kennt. Fehlt sie, ist er älter als die Regel.
            _ when bereich == Ereignisse.Bereich && !Beginnt("Bereich ") && text.EndsWith(" wurde nicht gelesen", StringComparison.Ordinal) => Grundart.AlterSammler,
            _ when Beginnt("System nicht erreichbar") => Grundart.NichtErreichbar,
            _ when Beginnt(Ereignisse.ZuWenigGelesen) => Beginnt(Ereignisse.ZuWenigGelesen + Ereignisse.NurSeitNeustart) ? Grundart.ProtokollSeitStart : Grundart.ProtokollKurz,
            // In Entra ID und im Verzeichnis helfen Rechte auf dem eigenen Gerät nicht
            _ when bereich is not (Mandant.Einstellungen or "ad" or Verbindungsfehler.Bereich) && (Nennt("Administratorrechte nötig") || Nennt("Zugriff verweigert") || Nennt("vermutlich fehlt ein Recht")) => Grundart.Rechte,
            _ => Grundart.Weitere,
        };
    }

    public static IReadOnlyList<Grundgruppe> Aus(IReadOnlyList<Befund> befunde, IReadOnlyList<SystemDaten> systeme)
    {
        var worker = systeme.Where(s => s.Modus == "Worker" && !Bewerter.NurEreignisse(s)).Select(s => s.System).ToHashSet();
        return [.. befunde.Where(b => b.Ergebnis.Status == Status.NichtPruefbar).Select(b => Hauptgrund(b.Ergebnis, systeme)).GroupBy(g => (g.Art, Text: g.Art == Grundart.Weitere ? g.Text : ""))
            .Select(g => Beschreibe(g.Key.Art, g.Key.Text, [.. g.SelectMany(x => x.Texte).Distinct()], [.. g.SelectMany(x => x.Systeme).Distinct().Order(StringComparer.Ordinal)], [.. g.Select(x => x.RegelId)], worker))
            .OrderBy(g => g.Art is Grundart.Weitere ? 2 : g.Art is Grundart.FslogixFehlt ? 1 : 0).ThenByDescending(g => g.RegelIds.Count).ThenBy(g => g.Art).ThenBy(g => g.Titel, StringComparer.Ordinal)];
    }

    /// <summary>Jede Regel zählt einmal: beim Grund, der die meisten Systeme betrifft.</summary>
    private static (Grundart Art, string Text, string[] Texte, string[] Systeme, string RegelId) Hauptgrund(Ergebnis e, IReadOnlyList<SystemDaten> systeme)
    {
        var regel = e.Regel;
        (string System, string Grund)[] offen = [.. e.Einzeln.Where(x => x.Status == Status.NichtPruefbar).Select(x => (x.System, x.Grund))];
        if (offen.Length == 0) offen = [("", e.Grund)];
        var gruppe = offen.Select(x => (x.System, Text: Kern(x.Grund), Art: Genauer(Einordnen(x.Grund, regel.Bereich), regel, systeme, x.System)))
            .GroupBy(x => (x.Art, Text: x.Art == Grundart.Weitere ? x.Text : "")).OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Art).ThenBy(g => g.Key.Text, StringComparer.Ordinal).First();
        return (gruppe.Key.Art, gruppe.Key.Text, [.. gruppe.Select(x => x.Text)], [.. gruppe.Select(x => x.System).Where(s => s.Length > 0)], regel.Id);
    }

    /// <summary>
    /// Bei Servern nennt der Text nur die Tage. Ob das Protokoll mit jedem Start neu beginnt, steht in den Daten.
    /// Fehlt bei einem gelesenen Server der Bereich «ereignis» ganz, stammt das ZIP von Sammler 1.9 oder älter.
    /// </summary>
    private static Grundart Genauer(Grundart art, Regel regel, IReadOnlyList<SystemDaten> systeme, string system) =>
        art == Grundart.ProtokollKurz && systeme.Any(s => s.System == system && Ereignisse.NurSeitStart(regel, s)) ? Grundart.ProtokollSeitStart
        : art == Grundart.Weitere && regel.Bereich == Ereignisse.Bereich && systeme.Any(s => s.System == system && s.Modus == "Server" && s.Bereiche.Count > 0 && !s.Bereiche.ContainsKey(Ereignisse.Bereich)) ? Grundart.AlterSammler : art;

    private static Grundgruppe Beschreibe(Grundart art, string text, string[] texte, string[] systeme, string[] regeln, HashSet<string> worker)
    {
        var (titel, schritt, ziel) = art switch
        {
            Grundart.EntraFehlt => ("Entra ID ist nicht gelesen", "Den Sammler auf einem Gerät mit Internet im Modus «Entra ID» starten und das ZIP importieren.", Grundziel.Import),
            Grundart.VerzeichnisFehlt => ("Active Directory ist nicht gelesen", "Den Sammler auf dem Verwaltungsserver starten, den Punkt «Active Directory» gewählt lassen und das ZIP importieren.", Grundziel.Import),
            Grundart.CitrixFehlt => ("Citrix ist nicht gelesen", "Den Sammler auf dem Verwaltungsserver starten, den Delivery Controller angeben und das ZIP importieren. Citrix Cloud liest der Sammler nicht.", Grundziel.Import),
            Grundart.WorkerFehlt => ("Kein Worker gelesen", "Den Sammler auf einem Worker starten und das ZIP importieren.", Grundziel.Import),
            Grundart.Rechte => ("Administratorrechte fehlten", "Den Sammler mit «Als Administrator ausführen» starten und das ZIP importieren. Verbirgt eine Richtlinie die Werte, bleibt der Punkt offen.", Grundziel.Import),
            Grundart.RechteZiel => ("Rechte auf anderen Systemen fehlten", "Den Sammler mit einem Konto starten, das auf diesen Systemen Administrator ist, oder ihn dort direkt starten. Danach das ZIP importieren.", Grundziel.Import),
            Grundart.Zustimmung => ("Die Zustimmung im Mandanten fehlt", $"Der Administrator des Kunden stimmt zu: {Fazit.Aufzaehlung([.. texte.SelectMany(t => Zustimmung().Matches(t)).Select(m => $"«{m.Groups[1].Value}»").Distinct().Order(StringComparer.Ordinal)])}. Danach neu lesen und das ZIP importieren.", Grundziel.Import),
            Grundart.WinrmZu => ("WinRM antwortet nicht", "Das System ist eingeschaltet, Port 5985 ist aber zu. Die Firewall öffnen lassen oder den Sammler dort direkt starten. Danach das ZIP importieren.", Grundziel.Import),
            Grundart.KeineAntwort => ("System antwortet gar nicht", "Es ist ausgeschaltet, oder die Firewall sperrt alles. Zuerst nachsehen, ob es läuft, dann neu lesen und das ZIP importieren.", Grundziel.Import),
            Grundart.AnmeldungZiel => ("Anmeldung nicht möglich", "Das System gehört nicht zur Domäne, seine Uhr weicht stark ab, oder Kerberos kennt den Namen nicht. Den Sammler dort direkt starten und das ZIP importieren.", Grundziel.Import),
            Grundart.NichtErreichbar => ("System war nicht erreichbar", "Name, Netz, Firewall und WinRM prüfen oder den Sammler auf dem System direkt starten. Danach das ZIP importieren.", Grundziel.Import),
            Grundart.Abgebrochen => ("Das Lesen wurde abgebrochen", "Den Sammler noch einmal bis zum Ende laufen lassen und das ZIP importieren. Dauert ein anderes System zu lange, den Sammler dort direkt starten.", Grundziel.Import),
            Grundart.AlterSammler => ("Mit einem älteren Sammler gelesen", "Mit dem aktuellen Sammler neu lesen und das ZIP importieren.", Grundziel.Import),
            Grundart.ProtokollSeitStart => ("Das Protokoll beginnt mit jedem Neustart neu", "War das System nur länger als einen Tag ausgeschaltet, mit Sammler 1.14 oder neuer neu lesen. Sonst hilft Warten nicht: Zuerst das Protokoll auf ein Laufwerk legen, das den Neustart übersteht.", Grundziel.Anleitung),
            Grundart.ProtokollKurz => ("Das Protokoll reicht zu wenig weit zurück", "Später noch einmal lesen, sobald die Protokolle weiter zurückreichen.", Grundziel.Import),
            Grundart.ListeFehlt => ("Keine Sicherheitsliste geladen", "In den Einstellungen die Sicherheitsliste laden und die Akte danach neu bewerten.", Grundziel.Sicherheitsliste),
            Grundart.FslogixFehlt => (worker.IsSubsetOf(systeme) ? "FSLogix ist auf keinem Worker installiert" : $"FSLogix ist auf {systeme.Length} von {worker.Count} Workern nicht installiert", "Setzt der Kunde dort kein FSLogix ein, ist nichts zu tun.", Grundziel.Keines),
            Grundart.NichtGesetzt => (Pruefer.NichtGesetzt, "Im Befund steht der Prüfbefehl. Den Wert auf einem System nachsehen und von Hand beurteilen.", Grundziel.Keines),
            _ => (text.Length > 0 ? text : "Ohne Angabe", "", Grundziel.Keines),
        };
        return new(art, titel, schritt, ziel, systeme, regeln);
    }

    /// <summary>Der eigentliche Grund ohne das, was die App davorschreibt.</summary>
    private static string Kern(string grund)
    {
        while (Vorspann.FirstOrDefault(v => grund.StartsWith(v, StringComparison.Ordinal)) is { } vorne) grund = grund[vorne.Length..];
        return grund;
    }

    [GeneratedRegex("Die Zustimmung zum Recht «([^»]+)» fehlt")]
    private static partial Regex Zustimmung();

    [GeneratedRegex(@"^Nach \d+ Minuten abgebrochen$")]
    private static partial Regex Zeitgrenze();
}
