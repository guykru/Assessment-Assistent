using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <summary>«BerichtErneuern» und «Abschliessen» kennt erst, wer den Inhalt der Berichte vergleicht, siehe <see cref="Berichtsliste.MitBericht"/>.</summary>
public enum Schritt { Importieren, Bewerten, BefundeWaehlen, BerichtErstellen, BerichtErneuern, Abschliessen, AkteOeffnen }

/// <summary>Jede Regel zählt höchstens einmal: Hoch, Mittel und Tief nur die offenen Abweichungen, die akzeptierten stehen für sich.</summary>
/// <param name="NichtGelesen">Kein System lieferte, was die Regel braucht. Bei 0 fehlt das Feld: So behalten ältere Berichte ihre Prüfsumme.</param>
public sealed record Zahlen(int Hoch, int Mittel, int Tief, int NichtPruefbar, int Erfuellt, int Akzeptiert, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int NichtGelesen = 0)
{
    /// <summary>Akzeptierte je Schwere, nur für <see cref="Frueher"/>.</summary>
    [JsonIgnore] public int AkzeptiertHoch { get; init; }
    [JsonIgnore] public int AkzeptiertMittel { get; init; }
    [JsonIgnore] public int AkzeptiertTief { get; init; }

    /// <summary>Nichts davon ist gelesen. Nullen sähen dann aus wie ein gutes Ergebnis.</summary>
    [JsonIgnore] public bool AllesOffen => NichtGelesen > 0 && Hoch + Mittel + Tief + NichtPruefbar + Erfuellt + Akzeptiert == 0;

    /// <summary>Dieselben Befunde, gezählt wie bis App 0.1.22. Daran hängt die Prüfsumme: Eine andere Zählung allein macht keinen Bericht alt.</summary>
    internal Zahlen Frueher() => new(Hoch + AkzeptiertHoch, Mittel + AkzeptiertMittel, Tief + AkzeptiertTief, NichtPruefbar + NichtGelesen, Erfuellt, Akzeptiert);

    public static Zahlen Aus(IReadOnlyCollection<Befund> befunde)
    {
        int Abweichend(Schwere s) => befunde.Count(b => b.Offen && b.Ergebnis.Regel.Schwere == s);
        int Akzeptiert(Schwere s) => befunde.Count(b => b.Akzeptiert && b.Ergebnis.Regel.Schwere == s);
        return new(Abweichend(Schwere.Hoch), Abweichend(Schwere.Mittel), Abweichend(Schwere.Tief), befunde.Count(b => b is { Ergebnis.Status: Status.NichtPruefbar, NichtGelesen: false }),
            befunde.Count(b => b.Ergebnis.Status == Status.Erfuellt), befunde.Count(b => b.Akzeptiert), befunde.Count(b => b.NichtGelesen))
            { AkzeptiertHoch = Akzeptiert(Schwere.Hoch), AkzeptiertMittel = Akzeptiert(Schwere.Mittel), AkzeptiertTief = Akzeptiert(Schwere.Tief) };
    }
}

/// <param name="Zahlen">Leer, solange nichts bewertet ist.</param>
/// <param name="BerichtVom">Wann zuletzt ein Bericht erstellt wurde.</param>
public sealed record Kundenkarte(Akte Akte, Zahlen? Zahlen, Schritt Naechster, int NochZuWaehlen, DateTime? BerichtVom);

/// <param name="Zahlen">Leer, wenn es zu diesem Bereich keine bewertete Regel gibt.</param>
/// <param name="Gelesen">Mindestens ein System lieferte Daten zu diesem Bereich.</param>
/// <param name="Lage">Warum es keine Daten gibt: nicht gelesen oder auf keinem Worker installiert.</param>
/// <param name="Teilweise">So viele Systeme sind nur teilweise gelesen.</param>
public sealed record Bereichszeile(string Bereich, Zahlen? Zahlen, bool Gelesen, int Teilweise = 0)
{
    public Bereichslage Lage { get; init; } = Gelesen ? Bereichslage.Gelesen : Bereichslage.NichtGelesen;
}

public enum Bereichslage { Gelesen, NichtGelesen, NichtInstalliert }

/// <param name="Rolle">Alle Rollen, in denen das System gelesen ist, zum Beispiel «Worker».</param>
/// <param name="Dringend">Offene Befunde mit der Schwere «hoch», bei denen dieses System abweicht. Leer, solange nichts bewertet oder das System nicht gelesen ist.</param>
/// <param name="Grund">Warum das System nicht gelesen ist, sonst leer.</param>
public sealed record Systemzeile(string Name, string Rolle, string Betriebssystem, string DatenVom, int? Dringend, string Grund);

/// <summary>Was über jeder Seite einer Akte steht.</summary>
/// <param name="Offen">Abweichungen ohne die bewusst akzeptierten.</param>
/// <param name="Ki">Offene Abweichungen, die sich mit der KI analysieren lassen.</param>
/// <param name="Bewertbar">Die Daten genügen für eine Bewertung, auch wenn es noch keine gibt.</param>
public sealed record Aktenkopf(Akte Akte, int Systeme, int Worker, int? Offen, int Ki, bool Bewertbar);

public sealed record Haeufung(string RegelId, string Text, Schwere Schwere, string Modul, int Anzahl, int Worker);

/// <param name="KuerzereWorker">Worker, deren Protokolle weniger weit zurückreichen als gewählt.</param>
/// <param name="NichtPruefbar">So viele Regeln zu Ereignissen liessen sich nicht prüfen.</param>
/// <param name="OhneAussage">Keine einzige Regel zu Ereignissen liess sich prüfen. «Nichts gefunden» wäre dann falsch.</param>
/// <param name="Verlauf">Fehlt bei nur einem Abend: So behalten ältere Berichte ihre Prüfsumme.</param>
public sealed record Stabilitaet(int Worker, int TageGewaehlt, int KuerzereWorker, double? KuerzesteTage, IReadOnlyList<Haeufung> Oben, Schwellen Schwellen, int NichtPruefbar = 0, bool OhneAussage = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Abendspanne? Verlauf = null)
{
    /// <summary>Was neben den gefundenen Häufungen offen bleibt, sonst leer.</summary>
    public string Offen => NichtPruefbar == 0 ? "" : $"{NichtPruefbar} {(NichtPruefbar == 1 ? "Regel zu Ereignissen liess" : "Regeln zu Ereignissen liessen")} sich nicht prüfen.";

    /// <summary>Der Satz, wenn es keine Häufung gibt. App und Berichte sagen dasselbe.</summary>
    public string Ruhig => this switch
    {
        { OhneAussage: true, NichtPruefbar: 0 } => "Keine Regel zu Ereignissen ist anwendbar. Zur Stabilität gibt es keine Aussage.",
        { OhneAussage: true } => "Die Ereignisse liessen sich nicht prüfen. Zur Stabilität gibt es keine Aussage.",
        _ => $"Keine Häufung über der Schwelle gefunden{(NichtPruefbar > 0 ? ", aber " + Offen : ".")}",
    };
}

/// <summary>Zahlen für Startseite und Kundenakte. Rechnet nichts neu, sondern zählt die gespeicherte Bewertung.</summary>
public sealed class Uebersicht(Datenbank db)
{
    /// <summary>Alle Bereiche in der Reihenfolge der Oberfläche und der Berichte.</summary>
    public static readonly IReadOnlyList<string> AlleBereiche = ["defender", "fslogix", "version", Zustand.Bereich, Verbindungen.Bereich, Absicherung.Bereich, Verbindungsfehler.Bereich, Programmpruefung.Bereich, Ereignisse.Bereich, "ad", "entra"];

    public IReadOnlyList<Kundenkarte> Karten() => db.Lesen(v => (IReadOnlyList<Kundenkarte>)[.. Aktenablage.Alle(v).Select(a => Karte(v, a))]);

    public Kundenkarte Karte(long akteId) => db.Lesen(v => Karte(v, Aktenablage.Hole(v, akteId)));

    public IReadOnlyList<Bereichszeile> Bereiche(long akteId) => db.Lesen(v => Bereiche(Bearbeitungen.Befunde(v, akteId), Importe.Daten(v, akteId)));

    /// <summary>Systeme des Kunden, je Name eine Zeile. Der Mandant in Entra ID ist kein System.</summary>
    public IReadOnlyList<Systemzeile> Systeme(long akteId) => db.Lesen(v =>
    {
        Aktenablage.Hole(v, akteId);
        return Systeme(Bearbeitungen.Befunde(v, akteId), Importe.Daten(v, akteId), Bewertungen.Aktuelle(v, akteId) is not null);
    });

    public Aktenkopf Kopf(long akteId) => db.Lesen(v =>
    {
        var befunde = Bewertungen.Aktuelle(v, akteId) is null ? null : Bearbeitungen.Befunde(v, akteId);
        var gelesen = Systeme([], Importe.Daten(v, akteId), false).Where(s => s.Grund.Length == 0).ToArray();
        return new Aktenkopf(Aktenablage.Hole(v, akteId), gelesen.Length, gelesen.Count(s => s.Rolle.Split(", ").Contains("Worker")), befunde?.Count(b => b.Offen),
            befunde?.Count(KiEinstieg.Zaehlt) ?? 0, Importe.Bewertbar(v, akteId));
    });

    internal static IReadOnlyList<Systemzeile> Systeme(IReadOnlyList<Befund> befunde, IReadOnlyList<SystemDaten> systeme, bool bewertet)
    {
        // Befunde zu Verzeichnis, Mandant und Citrix gehören keinem einzelnen System, auch wenn ein Verwaltungsserver sie gelesen hat.
        Befund[] dringende = [.. befunde.Where(b => b.Offen && b.Ergebnis.Regel is { Schwere: Schwere.Hoch, Bereich: not ("ad" or Mandant.Einstellungen or Verbindungsfehler.Bereich) })];
        return [.. systeme.Where(s => s.Modus != "EntraId").GroupBy(s => s.System, StringComparer.OrdinalIgnoreCase).Select(g =>
        {
            var gelesen = g.Any(s => s.Daten.Count > 0);
            var windows = g.OrderByDescending(s => s.BeginnVon("version"), StringComparer.Ordinal).Select(s => s.Bereich("version").Feld("Windows").Feld("ProductName").Text()).FirstOrDefault(n => n.Length > 0) ?? "";
            return new Systemzeile(g.First().System, string.Join(", ", g.Select(s => s.Modus).Distinct().OrderBy(m => Array.IndexOf(Importe.Folge, m))), windows, g.Max(s => s.Beginn)!,
                bewertet && gelesen ? dringende.Count(b => b.Ergebnis.Einzeln.Any(e => e.Status == Status.Abweichend && string.Equals(e.System, g.Key, StringComparison.OrdinalIgnoreCase))) : null,
                gelesen ? "" : g.SelectMany(s => s.Bereiche.Values).Select(b => b.Grund).FirstOrDefault(t => t.Length > 0) ?? "Nichts gelesen");
        }).OrderBy(z => Array.IndexOf(Importe.Folge, z.Rolle.Split(", ")[0])).ThenBy(z => z.Name, StringComparer.Ordinal)];
    }

    public Stabilitaet? Stabilitaet(long akteId) => db.Lesen(v => Stabilitaet(Bearbeitungen.Befunde(v, akteId), Importe.Daten(v, akteId), Bewertungen.Aktuelle(v, akteId)?.Schwellen));

    internal static IReadOnlyList<Bereichszeile> Bereiche(IReadOnlyList<Befund> befunde, IReadOnlyList<SystemDaten> systeme) =>
        // Bewertungen von früher kennen die Programme, den Zustand, die Verbindungen, die Absicherung und Citrix nicht. Ihre Berichte bleiben, wie sie sind.
        [.. AlleBereiche.Where(x => x is not (Programmpruefung.Bereich or Zustand.Bereich or Verbindungen.Bereich or Absicherung.Bereich or Verbindungsfehler.Bereich) || befunde.Any(b => b.Ergebnis.Regel.Bereich == x)).Select(bereich =>
        {
            Befund[] eigene = [.. befunde.Where(b => b.Ergebnis.Regel.Bereich == bereich)];
            return new Bereichszeile(bereich, eigene.Length == 0 ? null : Zahlen.Aus(eigene), systeme.Any(s => Gelesen(bereich, s)), systeme.Count(s => Teilweise(bereich, s))) is var zeile && OhneFslogix(bereich, systeme) ? zeile with { Lage = Bereichslage.NichtInstalliert } : zeile;
        })];

    /// <summary>Alle Worker melden, dass FSLogix fehlt. Weiss es nur einer nicht, ist die Frage offen.</summary>
    internal static bool OhneFslogix(string bereich, IReadOnlyList<SystemDaten> systeme) => bereich == "fslogix"
        && systeme.Where(s => s.Modus == "Worker" && !Bewerter.NurEreignisse(s)).Select(s => s.Bereiche.GetValueOrDefault(bereich)?.Grund).ToArray() is { Length: > 0 } gruende && gruende.All(g => g == Pruefer.FslogixFehlt);

    /// <summary>Was der Sammler zu einem Bereich getrennt liest. «Entra ID» besteht aus zwei Teilen mit eigenen Rechten.</summary>
    internal static string[] Teile(string bereich) => bereich == Mandant.Einstellungen ? [Mandant.Einstellungen, Mandant.Rollen] : bereich == Programmpruefung.Bereich ? ["version"] : [bereich];
    internal static bool Gelesen(string bereich, SystemDaten s) => Teile(bereich).Any(s.Daten.ContainsKey);
    internal static bool Teilweise(string bereich, SystemDaten s) => Gelesen(bereich, s) && Teile(bereich).Any(t => !s.Daten.ContainsKey(t) || s.Bereiche[t].Status == Bereichsstand.Teilweise);

    /// <summary>Die Stabilität der Worker. Befunde zu gewöhnlichen Servern stehen unter «Ereignisse» für sich.</summary>
    internal static Stabilitaet? Stabilitaet(IReadOnlyList<Befund> befunde, IReadOnlyList<SystemDaten> systeme, Schwellen? schwellen)
    {
        befunde = [.. befunde.Where(b => !b.Ergebnis.Regel.NurServer)];
        var zeitraeume = Ereignisse.Zeitraeume([.. systeme.Where(s => s.Modus == "Worker")]);
        if (schwellen is null || zeitraeume.Count == 0) return null;
        Status[] geprueft = [.. befunde.Where(b => b.Ergebnis.Regel.Bereich == Ereignisse.Bereich).Select(b => b.Ergebnis.Status)];
        Zeitraum[] kurz = [.. zeitraeume.Where(z => z.TageGelesen < z.TageGewaehlt)];
        return new(zeitraeume.Count, zeitraeume.Max(z => z.TageGewaehlt), kurz.Length, kurz.Min(z => z.TageGelesen),
            [.. befunde.SelectMany(b => (b.Ergebnis.Auffaellig ?? []).Select(a => (b.Ergebnis.Regel, b.Titel, NenntProgramm: b.Titel == b.Ergebnis.Titel && b.Titel != b.Ergebnis.Regel.Titel, a)))
                .OrderBy(x => x.Regel.Schwere).ThenByDescending(x => x.a.Anzahl).ThenBy(x => x.Regel.Id, StringComparer.Ordinal).Take(3)
                .Select(x => new Haeufung(x.Regel.Id, x.a.Programm.Length > 0 && !x.NenntProgramm ? $"{x.Titel}: {x.a.Programm}" : x.Titel, x.Regel.Schwere, x.a.Modul, x.a.Anzahl, x.a.Worker))],
            schwellen, geprueft.Count(s => s == Status.NichtPruefbar), !geprueft.Any(s => s is Status.Erfuellt or Status.Abweichend), Ereignisverlauf.Spanne(systeme.Where(s => s.Modus == "Worker")));
    }

    private static Kundenkarte Karte(SqliteConnection v, Akte akte)
    {
        var befunde = Bearbeitungen.Befunde(v, akte.Id);
        var bewertet = Bewertungen.Aktuelle(v, akte.Id) is not null;
        var fehlen = Bearbeitungen.NochZuWaehlen(befunde, Bearbeitungen.Gewaehlt(v, akte.Id));
        var schritt = akte.Stand == Aktenstand.Abgeschlossen ? Schritt.AkteOeffnen
            : !bewertet ? Importe.Bewertbar(v, akte.Id) ? Schritt.Bewerten : Schritt.Importieren
            : fehlen > 0 ? Schritt.BefundeWaehlen : Schritt.BerichtErstellen;
        return new(akte, bewertet ? Zahlen.Aus(befunde) : null, schritt, fehlen,
            v.Lies("SELECT am FROM bericht WHERE akte_id=$1 ORDER BY id DESC LIMIT 1", r => (DateTime?)r.Zeit(0), akte.Id).SingleOrDefault());
    }
}
