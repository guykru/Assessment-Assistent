using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Berichte;

/// <summary>Sätze, die PDF und Word gleich sagen.</summary>
public static class Berichtstexte
{
    public const string KiHinweis = "KI-Vermutung, nicht geprüft · zählt in keiner Übersicht mit";

    public static string Datum(DateTime d) => d.ToString("dd.MM.yyyy");
    public static string Datum(DateOnly d) => d.ToString("dd.MM.yyyy");
    public static string Wort(Schwere s) => s.ToString().ToLowerInvariant();
    public static string Zeichen(Schwere s) => s switch { Schwere.Hoch => "■", Schwere.Mittel => "◆", _ => "●" };
    public static string Anzahl(int n, string eins, string viele) => $"{n} {(n == 1 ? eins : viele)}";
    public static int Abweichungen(this Zahlen z) => z.Hoch + z.Mittel + z.Tief;
    public static string Adresse(string quelle) => quelle.Replace("https://", "");
    public static string Stand(Berichtsinhalt i) => $"Daten vom {Datum(i.DatenVom)} · Regelstand {i.Regelstand}";
    public static string Fuss(Berichtsinhalt i) => i.Demo ? "Vertraulich · Alle Daten erfunden" : "Vertraulich";

    /// <summary>Abweichungen, die nicht akzeptiert sind.</summary>
    public static int Offen(Zahlen z) => z.Abweichungen() - z.Akzeptiert;

    /// <summary>Ob es überhaupt eine Aussage gibt. «Keine Abweichung» darf nie heissen, dass nichts lesbar war.</summary>
    private static bool Geprueft(Zahlen z) => z.Abweichungen() + z.Erfuellt > 0;

    public static string Titel(Berichtsinhalt i) => i.Kunde + ": " + (i.Gewaehlt.Count switch
    {
        1 => "ein Befund", 2 => "zwei Befunde", 3 => "drei Befunde",
        _ => Geprueft(i.Zahlen) ? "keine offene Abweichung" : "nichts prüfbar",
    });

    /// <summary>Steht dort, wo sonst die gewählten Befunde stehen.</summary>
    public static (string Titel, string Text) OhneBefund(Zahlen z)
    {
        var saetze = new List<string>();
        if (z.Erfuellt > 0) saetze.Add($"{Anzahl(z.Erfuellt, "Regel ist", "Regeln sind")} erfüllt.");
        if (z.Akzeptiert > 0) saetze.Add($"{Anzahl(z.Akzeptiert, "Abweichung ist", "Abweichungen sind")} bewusst akzeptiert.");
        if (z.NichtPruefbar > 0) saetze.Add($"{Anzahl(z.NichtPruefbar, "Regel liess", "Regeln liessen")} sich nicht prüfen und {(z.NichtPruefbar == 1 ? "ist" : "sind")} hier nicht beurteilt.");
        return (Geprueft(z) ? "Keine offene Abweichung gefunden" : "Es liess sich nichts prüfen", string.Join(" ", saetze));
    }

    public static string Kurz(Zahlen z)
    {
        var n = z.Abweichungen();
        return Anzahl(n, "Abweichung", "Abweichungen") + (n > 0 ? $", davon {z.Hoch} hoch" : "") + (z.Akzeptiert > 0 ? $", {z.Akzeptiert} bewusst akzeptiert" : "") + $", {z.NichtPruefbar} nicht prüfbar";
    }

    /// <summary>Bereiche mit gleichem Umfang in einer Zeile.</summary>
    public static IReadOnlyList<(string Bereiche, string Umfang)> Gelesenes(Berichtsinhalt i) =>
        [.. i.Bereiche.GroupBy(b => b.Name == "Ereignisse" && i.Stabilitaet is { } s ? $"{b.Umfang}, {Zeitraum(s)}" : b.Umfang)
            .Select(g => (string.Join(", ", g.Select(b => b.Name)), g.First().Gelesen && !g.Key.StartsWith("gelesen", StringComparison.Ordinal) ? "gelesen: " + g.Key : g.Key))];

    /// <summary>Zeitraum der Ereignisse. Kürzere Protokolle stehen immer dabei.</summary>
    public static string Zeitraum(Stabilitaet s) => $"{Anzahl(s.TageGewaehlt, "Tag", "Tage")} gewählt" + (s.KuerzereWorker == 0 ? ""
        : $", {Anzahl(s.KuerzereWorker, "Worker reicht", "Worker reichen")} weniger weit zurück, am kürzesten {Anzahl((int)s.KuerzesteTage!.Value, "Tag", "Tage")}");

    public static string Schwelle(Schwellen s) => $"Schwelle für Ereignisse: {Vorgabetext.Schwelle(s)}, Erfahrungswert fleXunite";

    public static string Kopf(Stabilitaet s) => $"{Anzahl(s.Worker, "Worker", "Worker")} · {Zeitraum(s)}";
    public static string Verbindung(Haeufung h) => $"auffällig in Verbindung mit {h.Modul}";
    public static string OhneHaeufung => "Keine Häufung über der Schwelle gefunden.";
    public static string OhneEreignisse => "Es liegen keine Ereignisse vor. Zur Stabilität gibt es keine Aussage.";

    /// <summary>Zahlen eines Bereichs in einer Zeile.</summary>
    public static string Kopf(Berichtsbereich b) => b.Zahlen is not { } z ? b.Umfang
        : $"{Anzahl(z.Abweichungen(), "Abweichung", "Abweichungen")}, {z.Erfuellt} erfüllt, {z.NichtPruefbar} nicht prüfbar{(b.NichtAnwendbar.Count > 0 ? $", {b.NichtAnwendbar.Count} nicht anwendbar" : "")} · {b.Umfang}";

    /// <summary>Was über einen Bereich ohne Abweichung zu sagen ist, sonst leer.</summary>
    public static string Aussage(Berichtsbereich b) => b switch
    {
        { Abweichungen.Count: > 0 } => "",
        { Zahlen: null, Gelesen: true } => "Zu diesem Bereich gibt es noch keine Regel. Er ist nicht beurteilt.",
        { Gelesen: false } => "Dieser Bereich wurde nicht gelesen und ist nicht beurteilt.",
        { Erfuellt.Count: 0, NichtPruefbar.Count: > 0 } => "Es liess sich nichts prüfen. Der Bereich ist nicht beurteilt.",
        { Erfuellt.Count: 0 } => "Keine Regel ist anwendbar.",
        { NichtPruefbar.Count: > 0 } => "Keine Abweichung gefunden, aber nicht alles liess sich prüfen.",
        _ => "Keine Abweichung gefunden.",
    };

    /// <summary>Die Titel der Regeln nennen das Problem. Deshalb braucht die Liste diesen Satz davor.</summary>
    public const string ErfuelltSatz = "Geprüft, diese Punkte treffen nicht zu:", NichtAnwendbarSatz = "Voraussetzung auf diesen Systemen nicht gegeben:";

    public static string Vorgabekopf(Berichtsbefund b) => b.Erfahrungswert ? "Erfahrungswert fleXunite" : "Vorgabe des Herstellers";
    /// <summary>Nennt die Systeme, wenn es nicht alle sind und die Liste kurz ist. Sonst stehen sie darunter, siehe <see cref="Systeme"/>.</summary>
    public static string Betroffen(Berichtsbefund b) => $"{b.Betroffen} von {Anzahl(b.Geprueft, "geprüften System", "geprüften Systemen")}{(Knapp(b) ? ": " + string.Join(", ", b.Systeme) : "")}";
    public static string? Systeme(Berichtsbefund b) => b.Betroffen == b.Geprueft || Knapp(b) ? null : string.Join(", ", b.Systeme);
    private static bool Knapp(Berichtsbefund b) => b.Betroffen < b.Geprueft && b.Systeme.Count is > 0 and <= 5;
    public static string Herkunft(Berichtsbefund b) => $"{b.RegelId} · Quelle [{b.Quelle}], geprüft am {Datum(b.GeprueftAm)}";
    public static string Kopf(KiAbsatz k) => $"{k.Quelle}, ID {k.Id}";
    public static string Menge(KiAbsatz k) => $" · {k.Anzahl}-mal auf {Anzahl(k.Worker, "Worker", "Workern")}";

    public static string SoBewertet(Berichtsinhalt i) => $"Regelstand {i.Regelstand}, Bewertung vom {Datum(i.BewertetAm.ToLocalTime())}. Die gelesenen Werte sind mit den Vorgaben der Hersteller verglichen, ohne KI. "
        + "Eigene Vorgaben und die Schwellen für Ereignisse sind als «Erfahrungswert fleXunite» gekennzeichnet. «Nicht prüfbar» heisst: Der Wert liess sich nicht lesen, es gibt dazu keine Aussage.";

    public static bool MitEreignis(Berichtsinhalt i) => i.Gewaehlt.Any(b => b.Bereich == "Ereignisse");
}
