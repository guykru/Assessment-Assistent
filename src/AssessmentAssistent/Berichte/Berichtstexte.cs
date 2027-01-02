using AssessmentAssistent.Akten;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using System.Text.RegularExpressions;

namespace AssessmentAssistent.Berichte;

/// <summary>Sätze, die PDF und Word gleich sagen.</summary>
public static partial class Berichtstexte
{
    [GeneratedRegex(@"höchstens \d+ Minuten", RegexOptions.IgnoreCase)]
    private static partial Regex Zeitspanne();

    internal const string Programme = "Programme";
    private const string KiMarke = "KI-Vermutung, nicht geprüft", KiZaehltNicht = " · zählt in keiner Übersicht mit";
    public const string KiHinweis = KiMarke + KiZaehltNicht;

    /// <summary>Die Absätze einer übernommenen Analyse. Zuoberst steht, dass sie eine Vermutung ist.</summary>
    public static IReadOnlyList<(string Fett, string Text)> KiAnalyse(Analysebild a)
    {
        static string Satz(IReadOnlyList<Beleg> belege) => string.Join(" ", belege.Select(b => $"{b.Text} ({(b.Angaben.Count == 0 ? "ohne Beleg in den Angaben" : $"Angabe {Aufzaehlung(b.Angaben)}")})"));
        var absaetze = new List<(string, string)> { (KiMarke, $"{KiZaehltNicht} · {a.Modell} · {Datum(a.Am.ToLocalTime())}") };
        if (a.Veraltet) absaetze.Add(("", $"Beruht auf Daten vom {Datum(a.DatenVom)}. Seither kamen andere Daten dazu."));
        if (a.Analyse.Zusammenfassung.Length > 0) absaetze.Add(("", a.Analyse.Zusammenfassung));
        if (a.Analyse.Ursachen.Count == 0) absaetze.Add(("", "Die KI nennt keine Ursache, die sich mit den Angaben belegen lässt."));
        foreach (var (u, nr) in a.Analyse.Ursachen.Select((u, i) => (u, i + 1)))
        {
            absaetze.Add(($"KI-Vermutung {nr}: {u.Titel}", ""));
            if (u.Dafuer.Count > 0) absaetze.Add(("Dafür: ", Satz(u.Dafuer)));
            if (u.Dagegen.Count > 0) absaetze.Add(("Dagegen: ", Satz(u.Dagegen)));
            absaetze.Add(("Prüfen: ", $"{u.Pruefen} {u.Bedeutung}"));
        }
        if (a.Analyse.Fehlt.Count > 0) absaetze.Add(("Was der KI fehlt: ", string.Join(" ", a.Analyse.Fehlt)));
        var genannt = a.Analyse.Ursachen.SelectMany(u => u.Dafuer.Concat(u.Dagegen)).SelectMany(b => b.Angaben).ToHashSet();
        absaetze.AddRange(a.Angaben.Where(x => genannt.Contains(x.Nr)).Select(x => ($"Angabe {x.Nr}: ", x.Text)));
        if (a.Angaben.Any(x => genannt.Contains(x.Nr) && Zeitspanne().IsMatch(x.Text))) absaetze.Add(("", "Die Zeitspannen in Minuten sind Erfahrungswerte fleXunite, ebenso die Grenze von mindestens zwei Treffern."));
        return absaetze;

        static string Aufzaehlung(IReadOnlyList<int> n) => n.Count == 1 ? $"{n[0]}" : $"{string.Join(", ", n.SkipLast(1))} und {n[^1]}";
    }

    public const string UmgebungTitel = "Umgebung und Betrieb", UmgebungSatz = "Auswertungen der gelesenen Daten. Sie zählen in keiner Übersicht mit.", Luecke = "Lücke: ";

    /// <summary>Breite der Spalten einer Auswertung, für PDF und Word.</summary>
    public static double[] Spalten(Auswertungsteil a) => a.Spalten.Count switch { 5 when a.Titel == "Auslastung" => [0.25, 0.1, 0.17, 0.24, 0.24], 5 when a.Titel == "Bekannte Sicherheitslücken" => [0.25, 0.17, 0.17, 0.18, 0.23], 5 => [0.34, 0.17, 0.14, 0.15, 0.2], 4 => [0.3, 0.2, 0.2, 0.3], 3 => [0.4, 0.25, 0.35], _ => [0.35, 0.65] };

    public static string Datum(DateTime d) => d.ToString("dd.MM.yyyy");
    public static string Datum(DateOnly d) => d.ToString("dd.MM.yyyy");
    public static string Wort(Schwere s) => s.ToString().ToLowerInvariant();
    public static string Zeichen(Schwere s) => s switch { Schwere.Hoch => "■", Schwere.Mittel => "◆", _ => "●" };
    public static string Anzahl(int n, string eins, string viele) => $"{n} {(n == 1 ? eins : viele)}";
    /// <summary>Offene Abweichungen. Die bewusst akzeptierten zählen für sich.</summary>
    public static int Offen(Zahlen z) => z.Hoch + z.Mittel + z.Tief;
    public static string Adresse(string quelle) => quelle.Replace("https://", "");
    public static string Stand(Berichtsinhalt i) => $"Daten vom {Datum(i.DatenVom)} · Regelstand {i.Regelstand}";
    public static string Fuss(Berichtsinhalt i) => i.Demo ? "Vertraulich · Alle Daten erfunden" : "Vertraulich";

    /// <summary>Ob es überhaupt eine Aussage gibt. «Keine Abweichung» darf nie heissen, dass nichts lesbar war.</summary>
    private static bool Geprueft(Zahlen z) => Offen(z) + z.Akzeptiert + z.Erfuellt > 0;

    public static string Titel(Berichtsinhalt i) => i.Kunde + Titelende(i);
    public static string Titelende(Berichtsinhalt i) => ": " + (i.Gewaehlt.Count switch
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
        if (z.NichtGelesen > 0) saetze.Add($"Für {Anzahl(z.NichtGelesen, "Regel ist", "Regeln ist")} nichts gelesen.");
        return (Geprueft(z) ? "Keine offene Abweichung gefunden" : "Es liess sich nichts prüfen", string.Join(" ", saetze));
    }

    public static string Kurz(Zahlen z)
    {
        var n = Offen(z);
        return Anzahl(n, "offene Abweichung", "offene Abweichungen") + (n > 0 ? $", davon {z.Hoch} hoch" : "") + (z.Akzeptiert > 0 ? $", {z.Akzeptiert} bewusst akzeptiert" : "") + $", {z.NichtPruefbar} nicht prüfbar" + (z.NichtGelesen > 0 ? $", {z.NichtGelesen} nicht gelesen" : "");
    }

    /// <summary>Bereiche mit gleichem Umfang in einer Zeile.</summary>
    public static IReadOnlyList<(string Bereiche, string Umfang)> Gelesenes(Berichtsinhalt i) =>
        [.. i.Bereiche.GroupBy(b => b.Name == "Ereignisse" && i.Stabilitaet is { } s ? $"{b.Umfang}, {Zeitraum(s)}" : b.Umfang)
            .Select(g => (string.Join(", ", g.Select(b => b.Name)), g.First().Gelesen && char.IsDigit(g.Key[0]) ? "gelesen: " + g.Key : g.Key))];

    /// <summary>Was nur teilweise oder gar nicht lesbar war, mit Bereich, Systemen und Grund.</summary>
    public static IEnumerable<string> Einschraenkungen(Berichtsinhalt i) => i.Bereiche.SelectMany(b => b.Einschraenkungen.Select(e => $"{b.Name}: {e}"));

    /// <summary>Zeitraum der Ereignisse. Kürzere Protokolle stehen immer dabei.</summary>
    public static string Zeitraum(Stabilitaet s) => $"{Anzahl(s.TageGewaehlt, "Tag", "Tage")} gewählt{(s.Verlauf is { } v ? $", {v.Text}" : "")}" + (s.KuerzereWorker == 0 ? ""
        : $", {(s.Verlauf is null ? $"{Anzahl(s.KuerzereWorker, "Worker reicht", "Worker reichen")} weniger weit zurück, am kürzesten" : $"{s.KuerzereWorker} Worker nicht durchgehend gelesen, am wenigsten")} {(s.KuerzesteTage < 1 ? "weniger als 1 Tag" : Anzahl((int)s.KuerzesteTage!.Value, "Tag", "Tage"))}");

    public static string Schwelle(Schwellen s) => $"Schwelle für Ereignisse: {Vorgabetext.Schwelle(s)}{(Vorgabetext.Mindestdauer(s) is { Length: > 0 } dauer ? $", {dauer}" : "")}, Erfahrungswert fleXunite";

    public static string Kopf(Stabilitaet s) => $"{Anzahl(s.Worker, "Worker", "Worker")} · {Zeitraum(s)}";
    public static string Verbindung(Haeufung h) => $"auffällig in Verbindung mit {h.Modul}";
    public static string OhneEreignisse => "Es liegen keine Ereignisse vor. Zur Stabilität gibt es keine Aussage.";

    /// <summary>Zahlen eines Bereichs in einer Zeile.</summary>
    public static string Kopf(Berichtsbereich b) => b.Zahlen is not { } z ? b.Umfang
        : $"{Anzahl(Offen(z), "offene Abweichung", "offene Abweichungen")}{(z.Akzeptiert > 0 ? $", {z.Akzeptiert} bewusst akzeptiert" : "")}, {z.Erfuellt} erfüllt, {z.NichtPruefbar} nicht prüfbar{(z.NichtGelesen > 0 ? $", {z.NichtGelesen} nicht gelesen" : "")}{(b.NichtAnwendbar.Count > 0 ? $", {b.NichtAnwendbar.Count} nicht anwendbar" : "")} · {b.Umfang}";

    /// <summary>Was über einen Bereich ohne Abweichung zu sagen ist, sonst leer.</summary>
    public static string Aussage(Berichtsbereich b) => b switch
    {
        { Abweichungen.Count: > 0 } => "",
        { Zahlen: null, Gelesen: true } => "Zu diesem Bereich gibt es noch keine Regel. Er ist nicht beurteilt.",
        { Gelesen: false } => "Dieser Bereich wurde nicht gelesen und ist nicht beurteilt.",
        { Erfuellt.Count: 0, UnterSchwelle: null } when Ungeprueft(b) => "Es liess sich nichts prüfen. Der Bereich ist nicht beurteilt.",
        { Erfuellt.Count: 0, UnterSchwelle: null } => "Keine Regel ist anwendbar.",
        _ when Ungeprueft(b) => "Keine Abweichung gefunden, aber nicht alles liess sich prüfen.",
        _ => "Keine Abweichung gefunden.",
    };
    /// <summary>Fehlt die Sicherheitsliste, ist die Liste der Regeln leer, nicht aber die Zahl.</summary>
    private static bool Ungeprueft(Berichtsbereich b) => b.NichtPruefbar.Count > 0 || b.Zahlen is { NichtPruefbar: > 0 };

    /// <summary>Die Titel der Regeln nennen das Problem. Deshalb braucht die Liste diesen Satz davor.</summary>
    public const string ErfuelltSatz = "Geprüft, diese Punkte treffen nicht zu:", NichtAnwendbarSatz = "Voraussetzung auf diesen Systemen nicht gegeben:";

    public static string Vorgabekopf(Berichtsbefund b) => b.Bereich == Programme ? "Behoben ab" : b.Erfahrungswert ? "Erfahrungswert fleXunite" : "Vorgabe des Herstellers";
    /// <summary>Nennt die Systeme, wenn es nicht alle sind und die Liste kurz ist. Sonst stehen sie darunter, siehe <see cref="Systeme"/>.</summary>
    public static string Betroffen(Berichtsbefund b)
    {
        if (b.Server is not { } server || b.Systeme.Count == 0) return Ungetrennt(b);
        string Teil(string rolle, IReadOnlyList<string> namen) => $"{namen.Count} {rolle}{(Kurz(namen) ? $" ({string.Join(", ", namen)})" : "")}";
        return string.Join(", ", new[] { ("Worker", Worker(b)), ("Server", server) }.Where(t => t.Item2.Count > 0).Select(t => Teil(t.Item1, t.Item2))) + $" von {Anzahl(b.Geprueft, "geprüften System", "geprüften Systemen")}";
    }
    private static IReadOnlyList<string> Worker(Berichtsbefund b) => [.. b.Systeme.Except(b.Server!)];
    private static bool Kurz(IReadOnlyList<string> namen) => namen.Count <= 5;
    private static string Ungetrennt(Berichtsbefund b) => $"{b.Betroffen} von {Anzahl(b.Geprueft, "geprüften System", "geprüften Systemen")}{(Knapp(b) ? ": " + string.Join(", ", b.Systeme) : "")}";
    public static string? Systeme(Berichtsbefund b) => (b.Server is { } server ? Kurz(server) && Kurz(Worker(b)) : b.Betroffen == b.Geprueft || Knapp(b)) ? null : string.Join(", ", b.Systeme);
    /// <summary>Betroffene Konten in einer Zeile, sonst null.</summary>
    public static string? Namen(Berichtsbefund b) => b.Einzelheiten is not { Count: > 0 } namen ? null
        : string.Join(", ", namen) + (b.WeitereEinzelheiten > 0 ? $" und {b.WeitereEinzelheiten} weitere" : "");
    public const string Ausnahmen = "Ausnahmen: ";
    public static string Namenkopf(Berichtsbefund b) => b.SindAusnahmen ? Ausnahmen : b.Bereich == Programme ? "Offene Sicherheitslücken: " : "Namen: ";
    public static string Lueckenkopf(Berichtsbefund b) => b.Bereich == Programme ? "Hinweis: " : "Lücken: ";
    /// <summary>Was hinter einer erfüllten Regel steht, zum Beispiel Ausnahmen einer Richtlinie.</summary>
    public static string Zusatz(Regelzeile r) => r.Grund.Length > 0 ? $"{r.Titel} ({r.Grund})" : r.Titel;
    private static bool Knapp(Berichtsbefund b) => b.Betroffen < b.Geprueft && b.Systeme.Count is > 0 and <= 5;
    public static string Herkunft(Berichtsbefund b) => Herkunft(b.RegelId, b.Quelle, b.GeprueftAm) + (b.Bereich == Programme ? " · Schwere: Erfahrungswert fleXunite" : "");
    public static string Herkunft(Regelzeile r) => Herkunft(r.RegelId, r.Quelle, r.GeprueftAm) + (r.Erfahrungswert ? Erfahrungswert : "");
    private static string Herkunft(string regelId, int quelle, DateOnly geprueftAm) => $"{regelId} · Quelle [{quelle}]{Stand(regelId, geprueftAm)}";

    /// <summary>Die erfundenen Regeln der Demo hat niemand geprüft, siehe demo/LIESMICH.md.</summary>
    private static string Stand(string regelId, DateOnly geprueftAm) =>
        regelId.StartsWith("DEMO-", StringComparison.Ordinal) ? ", Beispiel, keine geprüfte Regel" : $", Stand der Quelle: {Datum(geprueftAm)}";
    public const string UnterSchwelleSatz = "Aufgetreten, aber unter der Schwelle:";
    private const string Erfahrungswert = " · Erfahrungswert fleXunite";

    /// <summary>Folgt auf «Eine Seite» der Quelle.</summary>
    public static string Quellenstand(Berichtsbefund b) => Stand(b.RegelId, b.GeprueftAm) + (NenntErfahrungswert(b) ? Erfahrungswert : "");

    /// <summary>Bei Ereignissen steht auf «Eine Seite» die ganze Schwelle samt Kennzeichnung, siehe <see cref="MitEreignis"/>.</summary>
    public static bool NenntErfahrungswert(Berichtsbefund b) => b.Erfahrungswert && b.Bereich != "Ereignisse";
    public static string Kopf(KiAbsatz k) => $"{k.Quelle}, ID {k.Id}";
    public static string Menge(KiAbsatz k) => $" · {k.Anzahl}-mal auf {Anzahl(k.Worker, "Worker", "Workern")}";

    public static string SoBewertet(Berichtsinhalt i) => $"Regelstand {i.Regelstand}, Bewertung vom {Datum(i.BewertetAm.ToLocalTime())}. Die gelesenen Werte sind mit den Vorgaben der Hersteller verglichen, ohne KI. "
        + "Eigene Vorgaben und die Schwellen für Ereignisse sind als «Erfahrungswert fleXunite» gekennzeichnet. «Nicht prüfbar» heisst: Der Wert liess sich nicht lesen, es gibt dazu keine Aussage.";

    /// <summary>Was die Prüfung der Programme trägt oder verhindert. Steht unter dem Titel des Kapitels.</summary>
    public static string Grundlage(DateTime? listeVom) => listeVom is { } vom ? $"Sicherheitsliste vom {Datum(vom.ToLocalTime())}" : "Bekannte Sicherheitslücken wurden nicht geprüft: Es war keine Sicherheitsliste geladen.";
    public const string LueckenUngeprueft = ", bekannte Lücken nicht geprüft";

    public static bool MitEreignis(Berichtsinhalt i) => i.Gewaehlt.Any(b => b.Bereich == "Ereignisse");
}
