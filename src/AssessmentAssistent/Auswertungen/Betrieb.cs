using System.Globalization;
using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

/// <param name="Sekunden">Median. Leer, wenn es dazu keine Werte gibt.</param>
public sealed record Phase(string Name, double? Sekunden);

/// <param name="NurGruppenrichtlinien">Ohne Citrix sind nur die Gruppenrichtlinien gemessen, nicht die ganze Anmeldung. Die Phasen sind dann deren Erweiterungen.</param>
/// <param name="Langsamste10">Jede zehnte Anmeldung dauert länger.</param>
/// <param name="Von">Zeitraum der gelesenen Werte. Leer bei den Gruppenrichtlinien.</param>
public sealed record Anmeldebild(bool NurGruppenrichtlinien, int Anzahl, double Median, double? Langsamste10, IReadOnlyList<Phase> Phasen, string? Laengste, bool Auffaellig, DateTime? Von = null, DateTime? Bis = null);

public sealed record Gruppenzeile(string Name, int Worker, int? SitzungenMax, double? CpuMax, string CpuWorker, double? SpeicherMax, string SpeicherWorker);

/// <summary>Alle Werte in Prozent. Leer heisst: keine Werte, nicht null Prozent.</summary>
public sealed record Stundenwert(int Stunde, double? CpuMittel, double? CpuMax, double? SpeicherMittel, double? SpeicherMax);

/// <param name="Einzelplaetze">Persönliche Arbeitsplätze zählt der Sammler nur, ihre Namen verweisen oft auf Personen.</param>
public sealed record Auslastungsbild(DateTime? Von, DateTime? Bis, IReadOnlyList<Gruppenzeile> Gruppen, IReadOnlyList<Stundenwert> Stunden, int Einzelplaetze = 0);

public sealed record Containerklasse(string Name, int Anzahl);

/// <param name="Verwaist">Leer, wenn das Verzeichnis nicht geantwortet hat.</param>
public sealed record Containerbild(int Anzahl, IReadOnlyList<Containerklasse> Klassen, int Ohne90Tage, int? Verwaist, double? VerwaistGB, int KontoNichtPruefbar,
    double? FreiGB, double? GesamtGB, double? FreiProzent, bool WenigPlatz)
{
    /// <summary>Dann sagt «0 verwaist» nichts aus.</summary>
    public bool KeinesPruefbar => Anzahl > 0 && KontoNichtPruefbar >= Anzahl;
}

/// <summary>Auswertungen zum Betrieb. Hinweise, keine Befunde.</summary>
public static class Betrieb
{
    /// <summary>Empfehlung von Microsoft, kein Erfahrungswert</summary>
    public const int WenigPlatzProzent = 20;
    public const string QuelleContainer = "https://learn.microsoft.com/en-us/fslogix/troubleshooting-container-size-space";
    public const string QuellePhasen = "https://docs.citrix.com/us/en/citrix-virtual-apps-desktops/2607-ltsr/director/troubleshoot-deployments/user-issues/user-logon.html";
    public static readonly DateOnly GeprueftAm = new(2026, 12, 26);

    public static Anmeldebild? Anmeldung(IReadOnlyList<SystemDaten> systeme, Grenzwerte g)
    {
        // Aus dem neusten ZIP, das eine Anmeldung enthält
        if (systeme.Neuste("citrix").Where(d => d.Feld("Anmeldung").Feld("MedianMs").Zahl() is not null).Select(d => (JsonElement?)d).FirstOrDefault() is { } quelle)
        {
            var citrix = quelle.Feld("Anmeldung");
            return Bild(false, Ganz(citrix.Feld("Anzahl")), citrix.Feld("MedianMs").Zahl()!.Value, citrix.Feld("P90Ms").Zahl(),
                citrix.Feld("Phasen").Liste().Select(p => (p.Text("Name"), p.Feld("MedianMs").Zahl()))) with { Von = Zeit(citrix, "Von") ?? Zeit(quelle, "Von"), Bis = Zeit(citrix, "Bis") ?? Zeit(quelle, "Bis") };
        }

        var worker = systeme.Neuste("anmeldung").Select(d => (Anzahl: Ganz(d.Feld("Anzahl")), Ms: d.Feld("MedianMs").Zahl(), Teile: d.Feld("Erweiterungen"))).Where(w => w.Anzahl > 0 && w.Ms is not null).ToArray();
        if (worker.Length == 0) return null;
        var erweiterungen = worker.SelectMany(w => w.Teile.Liste()).Select(e => (Name: e.Text("Name"), Anzahl: Ganz(e.Feld("Anzahl")), Ms: e.Feld("MedianMs").Zahl()))
            .Where(e => e.Ms is not null).GroupBy(e => e.Name).Select(e => (e.Key, Ms: (double?)Mitte(e.Select(x => (x.Ms!.Value, x.Anzahl))))).OrderByDescending(e => e.Ms).Take(8);
        return Bild(true, worker.Sum(w => w.Anzahl), Mitte(worker.Select(w => (w.Ms!.Value, w.Anzahl))), null, erweiterungen);

        Anmeldebild Bild(bool nurGpo, int anzahl, double median, double? p90, IEnumerable<(string Name, double? Ms)> phasen)
        {
            var sekunden = Sekunden(median)!.Value;
            Phase[] alle = [.. phasen.Select(p => new Phase(p.Name, Sekunden(p.Ms)))];
            return new(nurGpo, anzahl, sekunden, Sekunden(p90), alle, alle.Where(p => p.Sekunden > 0).MaxBy(p => p.Sekunden)?.Name, sekunden >= g.AnmeldungSekunden);
        }
    }

    public static Auslastungsbild? Auslastung(IReadOnlyList<SystemDaten> systeme)
    {
        var quellen = systeme.Neuste("citrix").Where(d => d.Feld("Worker").Liste().Any()).ToArray();
        if (quellen.Length == 0) return null;
        // Derselbe Worker zählt nur einmal, mit dem neusten Stand
        var worker = quellen.SelectMany(d => d.Feld("Worker").Liste()).DistinctBy(w => w.Text("Name"), StringComparer.OrdinalIgnoreCase).ToArray();
        var gruppen = worker.GroupBy(w => w.Text("Gruppe") is { Length: > 0 } n ? n : "ohne Gruppe").OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x =>
        {
            var (cpu, cpuWorker) = Hoechster(x, "CpuMax");
            var (speicher, speicherWorker) = Hoechster(x, "SpeicherMax");
            return new Gruppenzeile(x.Key, x.Count(), x.Max(w => (int?)w.Feld("SitzungenMax").Zahl(Hoechstens)), cpu, cpuWorker, speicher, speicherWorker);
        });
        var stunden = worker.SelectMany(w => w.Feld("Stunden").Liste()).Where(s => s.Feld("Stunde").Zahl() is not null).ToLookup(s => Ganz(s.Feld("Stunde")));
        return new(quellen.Min(d => Zeit(d, "AuslastungVon") ?? Zeit(d, "Von")), quellen.Max(d => Zeit(d, "AuslastungBis") ?? Zeit(d, "Bis")), [.. gruppen], [.. Enumerable.Range(0, 24).Select(h =>
            new Stundenwert(h, Mittel(stunden[h], "Cpu"), stunden[h].Max(s => Prozent(s, "CpuMax")), Mittel(stunden[h], "Speicher"), stunden[h].Max(s => Prozent(s, "SpeicherMax"))))], quellen.Max(Einzelplaetze));
    }

    public static Fehlerbild? Fehlschlaege(IReadOnlyList<SystemDaten> systeme) => systeme.Neuste("citrix").Select(Verbindungsfehler.Bild).FirstOrDefault(b => b is not null);

    /// <summary>Zwei Verwaltungsserver sehen meist dieselbe Freigabe. Es gilt der neuste Stand.</summary>
    public static Containerbild? Container(IReadOnlyList<SystemDaten> systeme)
    {
        if (systeme.Neuste("container").FirstOrDefault() is not { ValueKind: JsonValueKind.Object } c) return null;
        double? frei = c.Feld("FreiGB").Zahl(), gesamt = c.Feld("GesamtGB").Zahl();
        var prozent = gesamt > 0 && frei <= gesamt ? 100 * frei / gesamt : null;
        var klassen = c.Feld("Klassen");
        return new(Ganz(c.Feld("Anzahl")), [new("bis 5 GB", Ganz(klassen.Feld("Bis5"))), new("über 5 bis 15 GB", Ganz(klassen.Feld("Bis15"))), new("über 15 bis 30 GB", Ganz(klassen.Feld("Bis30"))), new("über 30 GB", Ganz(klassen.Feld("Ueber30")))],
            Ganz(c.Feld("Ohne90Tage")), (int?)c.Feld("Verwaist").Feld("Anzahl").Zahl(Hoechstens), c.Feld("Verwaist").Feld("GroesseGB").Zahl(), Ganz(c.Feld("KontoNichtPruefbar")), frei, gesamt, prozent, prozent < WenigPlatzProzent);
    }

    /// <summary>Daten eines Bereichs, das neuste ZIP zuerst</summary>
    private static IEnumerable<JsonElement> Neuste(this IReadOnlyList<SystemDaten> systeme, string bereich) =>
        systeme.OrderByDescending(s => s.BeginnVon(bereich), StringComparer.Ordinal).ThenBy(s => s.System, StringComparer.Ordinal).Select(s => s.Bereich(bereich)).OfType<JsonElement>();

    /// <summary>Mehr Anmeldungen oder Container hat keine Umgebung. So läuft auch keine Summe über.</summary>
    private const int Hoechstens = 10_000_000;

    /// <summary>Eine unsinnige Zahl, etwa aus einem beschädigten ZIP, gilt wie eine fehlende.</summary>
    private static double? Zahl(this JsonElement? e, double hoechstens = 1e10) => e is { ValueKind: JsonValueKind.Number } z && z.GetDouble() is >= 0 and var d && d <= hoechstens ? d : null;
    private static int Ganz(JsonElement? e) => (int)(e.Zahl(Hoechstens) ?? 0);
    /// <summary>Gerundet wie angezeigt, damit «85 %» und «auffällig ab 85 %» zusammenpassen.</summary>
    private static double? Prozent(JsonElement e, string feld) => e.Feld(feld).Zahl(100.5) is { } z ? Math.Min(100, Math.Round(z, MidpointRounding.AwayFromZero)) : null;
    internal static int Einzelplaetze(JsonElement citrix) => Ganz(citrix.Feld("Einzelplaetze"));
    private static double? Sekunden(double? ms) => ms is null ? null : Math.Round(ms.Value / 1000, 1, MidpointRounding.AwayFromZero);
    private static DateTime? Zeit(JsonElement? e, string feld) => DateTime.TryParse(e?.Text(feld), CultureInfo.InvariantCulture, DateTimeStyles.None, out var z) ? z : null;

    private static (double? Wert, string Worker) Hoechster(IEnumerable<JsonElement> worker, string feld) =>
        worker.Where(w => Prozent(w, feld) is not null).OrderByDescending(w => w.Feld(feld).Zahl()).FirstOrDefault() is { ValueKind: JsonValueKind.Object } w ? (Prozent(w, feld), w.Text("Name")) : (null, "");

    /// <summary>Ein Worker mit mehr gemessenen Stunden zählt mehr.</summary>
    private static double? Mittel(IEnumerable<JsonElement> stunden, string feld)
    {
        var werte = stunden.Select(s => (Wert: s.Feld(feld).Zahl(100.5), Anzahl: Ganz(s.Feld("Anzahl")))).Where(s => s.Wert is not null && s.Anzahl > 0).ToArray();
        return werte.Length == 0 ? null : Math.Round(Math.Min(100, werte.Sum(s => s.Wert!.Value * s.Anzahl) / werte.Sum(s => (long)s.Anzahl)), 1);
    }

    /// <summary>Mittlerer der Mediane, nach Anzahl gewichtet. Der Sammler schreibt keine einzelnen Dauern.</summary>
    private static double Mitte(IEnumerable<(double Ms, int Anzahl)> werte)
    {
        var sortiert = werte.OrderBy(w => w.Ms).ToArray();
        double haelfte = sortiert.Sum(w => (long)w.Anzahl) / 2.0, bisher = 0;
        foreach (var w in sortiert) if ((bisher += w.Anzahl) >= haelfte) return w.Ms;
        return sortiert[^1].Ms;
    }
}

/// <param name="Vorhanden">Mindestens ein ZIP enthält Betriebsdaten oder sagt, warum sie fehlen.</param>
public sealed record Betriebsbild(bool Vorhanden, Auswertung<Anmeldebild> Anmeldung, Auswertung<Auslastungsbild> Auslastung, Auswertung<Containerbild> Container, Auswertung<Fehlerbild> Fehlschlaege)
{
    private const string KeineWerte = "Für den Zeitraum gibt es keine Werte";

    public static Betriebsbild Berechne(IReadOnlyList<SystemDaten> systeme, Grenzwerte g)
    {
        var anmeldung = Betrieb.Anmeldung(systeme, g);
        var auslastung = Betrieb.Auslastung(systeme);
        var container = Betrieb.Container(systeme);
        var fehlschlaege = Betrieb.Fehlschlaege(systeme);
        var gruende = Gruende("citrix", anmeldung is { NurGruppenrichtlinien: false }, "Anmeldung");
        string[] beiAnmeldung = anmeldung switch
        {
            null => [.. Davor("Citrix: ", gruende), .. Davor("Gruppenrichtlinien: ", Gruende("anmeldung", false))],
            { NurGruppenrichtlinien: true } => [$"Nur die Gruppenrichtlinien sind gemessen, die übrige Anmeldung fehlt: {string.Join(". ", gruende.Select(x => x == "nicht gelesen" ? "Citrix nicht gelesen" : x))}", .. Davor("Gruppenrichtlinien: ", Gruende("anmeldung", true))],
            _ => [.. Davor("Citrix: ", gruende)],
        };
        return new(systeme.Any(s => s.Bereiche.ContainsKey("citrix") || s.Bereiche.ContainsKey("container") || s.Bereiche.ContainsKey("anmeldung")),
            Mit(beiAnmeldung, anmeldung),
            Mit([.. Davor("Citrix: ", Gruende("citrix", auslastung is not null, "Worker")), .. NurEinzelplaetze()], auslastung),
            Mit([.. Gruende("container", container is not null).Select(x => x == "nicht gelesen" ? "Freigabe der Container nicht gelesen" : x)], container),
            Mit([.. Davor("Citrix: ", fehlschlaege is null && systeme.Any(OhneFehlschlaege) ? [Umgebungsbild.AlterSammler] : Gruende("citrix", fehlschlaege is not null, "Verbindungen"))], fehlschlaege));

        // Ein Sammler bis 1.22 las Citrix, aber die gescheiterten Verbindungen nicht
        static bool OhneFehlschlaege(SystemDaten s) => s.Bereich("citrix") is { ValueKind: JsonValueKind.Object } c && c.Feld("Verbindungen") is null && !s.Bereiche["citrix"].NichtLesbar.Contains("Verbindungen");

        IEnumerable<string> Davor(string davor, string[] texte) => texte.Select(t => davor + t);

        // Gelesen, aber leer ist etwas anderes als nicht gelesen
        Auswertung<T> Mit<T>(string[] luecken, T? inhalt) where T : class => new(luecken, inhalt) { Kurz = luecken.Any(l => l.EndsWith(KeineWerte, StringComparison.Ordinal)) ? "keine Werte" : "nicht gelesen" };

        IEnumerable<string> NurEinzelplaetze() => auslastung is null && systeme.Select(s => s.Bereich("citrix")).OfType<JsonElement>().Select(Betrieb.Einzelplaetze).DefaultIfEmpty(0).Max() is > 0 and var n
            ? [$"Gefunden sind {n} persönliche Arbeitsplätze, sie werden nur gezählt"] : [];

        // Gibt es Werte, zählen nur die Lücken der Systeme, die gelesen haben: Ein zweites, älteres ZIP ohne Recht stört dann nicht.
        string[] Gruende(string bereich, bool gelesen, params string[] teile)
        {
            var mit = systeme.Where(s => s.Bereiche.TryGetValue(bereich, out var b) && (!gelesen || b.Status != Bereichsstand.NichtGelesen)).ToArray();
            return mit.Length == 0 ? ["nicht gelesen"] : [.. mit.Select(s => Umgebungsbild.Grund(s, bereich, teile) ?? (gelesen ? null : KeineWerte)).OfType<string>().Distinct().Order(StringComparer.Ordinal)];
        }
    }
}
