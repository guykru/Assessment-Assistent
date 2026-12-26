using System.Globalization;
using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

/// <param name="Sekunden">Median. Leer, wenn es dazu keine Werte gibt.</param>
public sealed record Phase(string Name, double? Sekunden);

/// <param name="NurGruppenrichtlinien">Ohne Citrix sind nur die Gruppenrichtlinien gemessen, nicht die ganze Anmeldung. Die Phasen sind dann deren Erweiterungen.</param>
/// <param name="Langsamste10">Jede zehnte Anmeldung dauert länger.</param>
/// <param name="Von">Zeitraum, den der Sammler bei Citrix abgefragt hat. Leer bei den Gruppenrichtlinien.</param>
public sealed record Anmeldebild(bool NurGruppenrichtlinien, int Anzahl, double Median, double? Langsamste10, IReadOnlyList<Phase> Phasen, string? Laengste, bool Auffaellig, DateTime? Von = null, DateTime? Bis = null);

public sealed record Gruppenzeile(string Name, int Worker, int? SitzungenMax, double? CpuMax, string CpuWorker, double? SpeicherMax, string SpeicherWorker);

/// <summary>Alle Werte in Prozent. Leer heisst: keine Werte, nicht null Prozent.</summary>
public sealed record Stundenwert(int Stunde, double? CpuMittel, double? CpuMax, double? SpeicherMittel, double? SpeicherMax);

public sealed record Auslastungsbild(DateTime Von, DateTime Bis, IReadOnlyList<Gruppenzeile> Gruppen, IReadOnlyList<Stundenwert> Stunden);

public sealed record Containerklasse(string Name, int Anzahl);

/// <param name="Verwaist">Leer, wenn das Verzeichnis nicht geantwortet hat.</param>
public sealed record Containerbild(int Anzahl, IReadOnlyList<Containerklasse> Klassen, int Ohne90Tage, int? Verwaist, double? VerwaistGB, int KontoNichtPruefbar,
    double? FreiGB, double? GesamtGB, double? FreiProzent, bool WenigPlatz);

/// <summary>Drei Auswertungen zum Betrieb. Hinweise, keine Befunde.</summary>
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
                citrix.Feld("Phasen").Liste().Select(p => (p.Text("Name"), p.Feld("MedianMs").Zahl()))) with { Von = Zeit(quelle, "Von"), Bis = Zeit(quelle, "Bis") };
        }

        var worker = systeme.Neuste("anmeldung").Select(d => (Anzahl: Ganz(d.Feld("Anzahl")), Ms: d.Feld("MedianMs").Zahl(), Teile: d.Feld("Erweiterungen"))).Where(w => w.Anzahl > 0 && w.Ms is not null).ToArray();
        if (worker.Length == 0) return null;
        var erweiterungen = worker.SelectMany(w => w.Teile.Liste()).Select(e => (Name: e.Text("Name"), Anzahl: Ganz(e.Feld("Anzahl")), Ms: e.Feld("MedianMs").Zahl()))
            .Where(e => e.Ms is not null).GroupBy(e => e.Name).Select(e => (e.Key, Ms: (double?)Mitte(e.Select(x => (x.Ms!.Value, x.Anzahl))))).OrderByDescending(e => e.Ms).Take(8);
        return Bild(true, worker.Sum(w => w.Anzahl), Mitte(worker.Select(w => (w.Ms!.Value, w.Anzahl))), null, erweiterungen);

        Anmeldebild Bild(bool nurGpo, int anzahl, double median, double? p90, IEnumerable<(string Name, double? Ms)> phasen)
        {
            Phase[] alle = [.. phasen.Select(p => new Phase(p.Name, Sekunden(p.Ms)))];
            return new(nurGpo, anzahl, Sekunden(median)!.Value, Sekunden(p90), alle, alle.Where(p => p.Sekunden > 0).MaxBy(p => p.Sekunden)?.Name, median >= g.AnmeldungSekunden * 1000.0);
        }
    }

    public static Auslastungsbild? Auslastung(IReadOnlyList<SystemDaten> systeme)
    {
        var quellen = systeme.Neuste("citrix").Where(d => d.Feld("Worker").Liste().Any()).ToArray();
        if (quellen.Length == 0) return null;
        // Derselbe Worker zählt nur einmal, mit dem neusten Stand
        var worker = quellen.SelectMany(d => d.Feld("Worker").Liste()).DistinctBy(w => w.Text("Name")).ToArray();
        var gruppen = worker.GroupBy(w => w.Text("Gruppe") is { Length: > 0 } n ? n : "ohne Gruppe").OrderBy(x => x.Key, StringComparer.CurrentCultureIgnoreCase).Select(x =>
        {
            var (cpu, cpuWorker) = Hoechster(x, "CpuMax");
            var (speicher, speicherWorker) = Hoechster(x, "SpeicherMax");
            return new Gruppenzeile(x.Key, x.Count(), (int?)x.Max(w => w.Feld("SitzungenMax").Zahl()), cpu, cpuWorker, speicher, speicherWorker);
        });
        var stunden = worker.SelectMany(w => w.Feld("Stunden").Liste()).ToLookup(s => Ganz(s.Feld("Stunde")));
        return new(quellen.Min(d => Zeit(d, "Von")), quellen.Max(d => Zeit(d, "Bis")), [.. gruppen], [.. Enumerable.Range(0, 24).Select(h =>
            new Stundenwert(h, Mittel(stunden[h], "Cpu"), stunden[h].Max(s => s.Feld("CpuMax").Zahl()), Mittel(stunden[h], "Speicher"), stunden[h].Max(s => s.Feld("SpeicherMax").Zahl())))]);
    }

    /// <summary>Zwei Verwaltungsserver sehen meist dieselbe Freigabe. Es gilt der neuste Stand.</summary>
    public static Containerbild? Container(IReadOnlyList<SystemDaten> systeme)
    {
        if (systeme.Neuste("container").FirstOrDefault() is not { ValueKind: JsonValueKind.Object } c) return null;
        double? frei = c.Feld("FreiGB").Zahl(), gesamt = c.Feld("GesamtGB").Zahl();
        var prozent = gesamt > 0 ? 100 * frei / gesamt : null;
        var klassen = c.Feld("Klassen");
        return new(Ganz(c.Feld("Anzahl")), [new("bis 5 GB", Ganz(klassen.Feld("Bis5"))), new("über 5 bis 15 GB", Ganz(klassen.Feld("Bis15"))), new("über 15 bis 30 GB", Ganz(klassen.Feld("Bis30"))), new("über 30 GB", Ganz(klassen.Feld("Ueber30")))],
            Ganz(c.Feld("Ohne90Tage")), (int?)c.Feld("Verwaist").Feld("Anzahl").Zahl(), c.Feld("Verwaist").Feld("GroesseGB").Zahl(), Ganz(c.Feld("KontoNichtPruefbar")), frei, gesamt, prozent, prozent < WenigPlatzProzent);
    }

    /// <summary>Daten eines Bereichs, das neuste ZIP zuerst</summary>
    private static IEnumerable<JsonElement> Neuste(this IReadOnlyList<SystemDaten> systeme, string bereich) =>
        systeme.OrderByDescending(s => s.Beginn, StringComparer.Ordinal).ThenBy(s => s.System, StringComparer.Ordinal).Select(s => s.Bereich(bereich)).OfType<JsonElement>();

    private static double? Zahl(this JsonElement? e) => e is { ValueKind: JsonValueKind.Number } z ? z.GetDouble() : null;
    private static int Ganz(JsonElement? e) => (int)(e.Zahl() ?? 0);
    private static double? Sekunden(double? ms) => ms is null ? null : Math.Round(ms.Value / 1000, 1, MidpointRounding.AwayFromZero);
    private static DateTime Zeit(JsonElement e, string feld) => DateTime.TryParse(e.Text(feld), CultureInfo.InvariantCulture, DateTimeStyles.None, out var z) ? z : default;

    private static (double? Wert, string Worker) Hoechster(IEnumerable<JsonElement> worker, string feld) =>
        worker.Where(w => w.Feld(feld).Zahl() is not null).OrderByDescending(w => w.Feld(feld).Zahl()).FirstOrDefault() is { ValueKind: JsonValueKind.Object } w ? (w.Feld(feld).Zahl(), w.Text("Name")) : (null, "");

    /// <summary>Ein Worker mit mehr gemessenen Stunden zählt mehr.</summary>
    private static double? Mittel(IEnumerable<JsonElement> stunden, string feld)
    {
        var werte = stunden.Select(s => (Wert: s.Feld(feld).Zahl(), Anzahl: Ganz(s.Feld("Anzahl")))).Where(s => s.Wert is not null && s.Anzahl > 0).ToArray();
        return werte.Length == 0 ? null : Math.Round(werte.Sum(s => s.Wert!.Value * s.Anzahl) / werte.Sum(s => s.Anzahl), 1);
    }

    /// <summary>Mittlerer der Mediane, nach Anzahl gewichtet. Der Sammler schreibt keine einzelnen Dauern.</summary>
    private static double Mitte(IEnumerable<(double Ms, int Anzahl)> werte)
    {
        var sortiert = werte.OrderBy(w => w.Ms).ToArray();
        double haelfte = sortiert.Sum(w => w.Anzahl) / 2.0, bisher = 0;
        foreach (var w in sortiert) if ((bisher += w.Anzahl) >= haelfte) return w.Ms;
        return sortiert[^1].Ms;
    }
}

/// <param name="Vorhanden">Mindestens ein ZIP enthält Betriebsdaten oder sagt, warum sie fehlen.</param>
public sealed record Betriebsbild(bool Vorhanden, Auswertung<Anmeldebild> Anmeldung, Auswertung<Auslastungsbild> Auslastung, Auswertung<Containerbild> Container)
{
    public static Betriebsbild Berechne(IReadOnlyList<SystemDaten> systeme, Grenzwerte g)
    {
        var anmeldung = Betrieb.Anmeldung(systeme, g);
        var auslastung = Betrieb.Auslastung(systeme);
        var container = Betrieb.Container(systeme);
        var gruende = Gruende("citrix", anmeldung is { NurGruppenrichtlinien: false }, "Anmeldung");
        string[] beiAnmeldung = anmeldung switch
        {
            null => [.. Mit("Citrix: ", gruende), .. Mit("Gruppenrichtlinien: ", Gruende("anmeldung", false))],
            { NurGruppenrichtlinien: true } => [$"Nur die Gruppenrichtlinien sind gemessen, die übrige Anmeldung fehlt: {string.Join(". ", gruende.Select(x => x == "nicht gelesen" ? "Citrix nicht gelesen" : x))}", .. Mit("Gruppenrichtlinien: ", Gruende("anmeldung", true))],
            _ => [.. Mit("Citrix: ", gruende)],
        };
        return new(systeme.Any(s => s.Bereiche.ContainsKey("citrix") || s.Bereiche.ContainsKey("container") || s.Bereiche.ContainsKey("anmeldung")),
            new(beiAnmeldung, anmeldung),
            new([.. Mit("Citrix: ", Gruende("citrix", auslastung is not null, "Worker"))], auslastung),
            new([.. Gruende("container", container is not null).Select(x => x == "nicht gelesen" ? "Freigabe der Container nicht gelesen" : x)], container));

        IEnumerable<string> Mit(string davor, string[] texte) => texte.Select(t => davor + t);

        // Gibt es Werte, zählen nur die Lücken der Systeme, die gelesen haben: Ein zweites, älteres ZIP ohne Recht stört dann nicht.
        string[] Gruende(string bereich, bool gelesen, params string[] teile)
        {
            var mit = systeme.Where(s => s.Bereiche.TryGetValue(bereich, out var b) && (!gelesen || b.Status != Bereichsstand.NichtGelesen)).ToArray();
            return mit.Length == 0 ? ["nicht gelesen"] : [.. mit.Select(s => Umgebungsbild.Grund(s, bereich, teile)).OfType<string>().Distinct().Order(StringComparer.Ordinal)];
        }
    }
}
