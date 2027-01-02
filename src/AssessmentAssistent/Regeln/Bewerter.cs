using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AssessmentAssistent.Regeln;

/// <param name="Betroffen">Anzahl Systeme mit einer Abweichung.</param>
/// <param name="Einzelheiten">Was die Regel dazu nennt, zum Beispiel betroffene Konten.</param>
/// <param name="Geprueft">Anzahl Systeme mit einer Aussage, also ohne «nicht prüfbar» und «nicht anwendbar».</param>
public sealed record Ergebnis(Regel Regel, Status Status, string Gelesen, string Grund, int Betroffen, int Geprueft,
    IReadOnlyList<Einzelergebnis> Einzeln, IReadOnlyList<Auffaelligkeit>? Auffaellig = null, IReadOnlyList<string>? Einzelheiten = null)
{
    /// <summary>Volle Anzahl der Einzelheiten: die genannten und, wo der Sammler eine lange Liste gekürzt hat, der Rest.</summary>
    public int EinzelheitenGesamt => Einzelheiten is not { } liste ? 0
        : liste.Count + (Regel.Pruefung?.Pfade[0].EndsWith("/Anzahl", StringComparison.Ordinal) == true
            ? Einzeln.Sum(e => int.TryParse(e.Gelesen, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? Math.Max(0, n - (e.Einzelheiten?.Count ?? 0)) : 0) : 0);

    /// <summary>Nur bei Programmen: offene Lücken, die schwersten zuerst, gekürzt.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Programmluecke>? Luecken { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int LueckenGesamt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int LueckenAusgenutzt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BehobenAb { get; init; }

    /// <summary>Nur bei Abstürzen von Outlook: Hinweise auf die Ursache.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Eingrenzungsbild? Eingrenzung { get; init; }

    /// <summary>Nur bei Ereignissen: wo, wann und wie oft. Leer bei Bewertungen von früher.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Vorkommen>? Vorkommen { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Weggelassen>? Weggelassen { get; init; }

    /// <summary>Nur bei Ereignissen: was kurz davor geschah und welche Funde offen sind.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Zusammenhangsbild? Zusammenhang { get; init; }

    /// <summary>Nur bei Abweichungen von Defender und FSLogix: woher der Wert kommt.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Herkunftsbild? Herkunft { get; init; }

    /// <summary>Nur bei Regeln zum Zustand: wann gelesen, wie viel Platz, wie weit die Uhr daneben liegt.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Zustandsbild? Zustand { get; init; }

    /// <summary>Nur bei Ereignissen: was an den betroffenen Systemen beim Lesen auffällig war.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Zustandsbezug? Zustandsbezug { get; init; }

    /// <summary>Nur bei Regeln zum Zustand und zu Verbindungen: Ereignisse, die auf denselben Systemen auftraten.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Verweis>? ZustandBei { get; init; }

    /// <summary>Nur bei Ereignissen: Verbindungen, die auf denselben Workern beim Lesen fehlten.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Verbindungshinweis>? Verbindungsbezug { get; init; }

    /// <summary>Prüfsumme über die Ausnahmen oder die Liste der Rollen, mit denen die Regel rechnete. Leer, wenn keine davon sie betrifft, und bei Bewertungen von früher.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Beiwerk { get; init; }

    /// <summary>Stürzt nur Outlook ab, sagt das schon der Titel.</summary>
    [JsonIgnore]
    public string Titel => Eingrenzung is { } e && Status == Status.Abweichend && Auffaellig is { Count: > 0 } a && a.All(x => x.Programm.Equals(e.Programm, StringComparison.OrdinalIgnoreCase)) ? "Outlook stürzt ab" : Regel.Titel;

    /// <summary>Woran eine Annahme bis App 0.1.22 hing, siehe <see cref="Annahme"/>. Von den Einzelheiten nur die Prüfsumme, damit kein Kontoname an einer zweiten Stelle steht.</summary>
    [JsonIgnore]
    public string Merkmal => BehobenAb is { } ab ? $"{Gelesen}\n{ab}"
        : Einzelheiten is not { Count: > 0 } liste ? Gelesen
        : $"{Gelesen}\n{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', liste.Order(StringComparer.Ordinal)))))}";
}

/// <summary>Gleiches Programm und gleiches Modul über der Schwelle.</summary>
/// <param name="Code">Der häufigste Fehlercode.</param>
/// <param name="Muster">Fehlt ohne Muster und bei Bewertungen von früher.</param>
public sealed record Auffaelligkeit(string Programm, string Modul, string Code, int Anzahl, int Worker,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<Ereignismuster>? Muster = null);

/// <summary>Gleiche Ereignisse auf einem System.</summary>
/// <param name="Benutzer">Mindestens so viele Benutzer waren betroffen. 0, wenn das Ereignis keinen nennt.</param>
/// <param name="Zeitpunkte">Die letzten 20, neuste zuerst. Leer bei Daten von einem älteren Sammler.</param>
/// <param name="Dotnet">Nur bei Abstürzen: Bei so vielen Zeitpunkten meldete .NET fast gleichzeitig einen Fehler desselben Programms.</param>
public sealed record Vorkommen(string System, string Programm, string Modul, string Code, int Anzahl, int Benutzer, DateTime? Erstes, DateTime? Letztes, IReadOnlyList<DateTime> Zeitpunkte,
    string ProgrammVersion = "", string ModulVersion = "", string Grund = "", string Name = "", string Einstufung = "", int NachStart = 0,
    int Dotnet = 0, string Dotnetfehler = "");

/// <summary>Ereignisse, die eine Regel nicht als Befund zählt. Sie bleiben sichtbar, damit «kein Ereignis» wörtlich stimmt.</summary>
/// <param name="Quelle">Seite des Herstellers, die das Ereignis als harmlos einstuft. Leer, wenn es bei einem anderen Befund steht.</param>
/// <param name="RegelId">Der andere Befund. Leer, wenn der Hersteller das Ereignis als harmlos einstuft.</param>
public sealed record Weggelassen(int Anzahl, IReadOnlyList<string> Systeme, string Quelle, DateOnly? Stand, string RegelId, string Titel);

/// <param name="BehobenAb">Version, die diese Lücke auf dem betroffenen System behebt.</param>
public sealed record Programmluecke(string Cve, string BehobenAb, DateOnly Veroeffentlicht, string Quelle, bool Ausgenutzt, decimal? Cvss);

/// <summary>Bewertet alle Regeln über alle Systeme einer Akte. Gleiche Eingabe ergibt immer das gleiche Ergebnis.</summary>
public static class Bewerter
{
    /// <summary>Ziele einer Regel, wie sie in der Regeldatei stehen.</summary>
    internal const string Worker = "citrix-worker", Server = "server";

    private static (string Modus, string Name) Ziel(string giltFuer) => giltFuer switch
    {
        Worker => ("Worker", "Worker"),
        Server => ("Server", "Server"),
        "verwaltungsserver" => ("Verwaltungsserver", "Verwaltungsserver"),
        "entra-id" => ("EntraId", "Entra ID"),
        _ => throw new ArgumentException($"Unbekanntes Ziel: {giltFuer}", nameof(giltFuer)),
    };

    public static IReadOnlyList<Ergebnis> Bewerte(Regelsatz satz, IReadOnlyList<SystemDaten> systeme, Schwellen schwellen)
    {
        var geordnet = systeme.OrderBy(s => s.System, StringComparer.Ordinal).Select(s => s.Modus == "EntraId" ? Mandant.Ergaenze(s, satz.HoheRollen) : s.Modus == "Verwaltungsserver" ? Verbindungsfehler.Ergaenze(s) : s.Modus is "Worker" or "Server" ? Absicherung.Ergaenze(Verbindungen.Ergaenze(Zustand.Ergaenze(Gefahrenstufen.Ergaenze(Schutzregeln.Ergaenze(s))))) : s).ToArray();
        return Verbindungsbezuege.Verbinde(Zustandsbezuege.Verbinde([.. satz.Regeln.Select(r => FasseZusammen(r, geordnet, satz, schwellen) with { Beiwerk = Beiwerk(r, satz) })], geordnet));
    }

    /// <summary>Was ausserhalb der Regel über ihr Ergebnis mitentscheidet. Ohne Quelle und Datum, sie ändern nichts am Ergebnis.</summary>
    private static string? Beiwerk(Regel r, Regelsatz satz)
    {
        object[] teile = r.Ereignis is { } e ? [.. satz.Ausnahmen.Where(a => e.Ereignisse.Contains(a.Ereignis)).Select(a => new { a.Ereignis, a.Code, a.Textklasse, a.NurAuf })]
            : Mandant.NutztRollen(r) ? [.. satz.HoheRollen.Keys.Order(StringComparer.Ordinal)] : [];
        return teile.Length == 0 ? null : Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(teile)));
    }

    private static Ergebnis FasseZusammen(Regel regel, SystemDaten[] systeme, Regelsatz satz, Schwellen schwellen)
    {
        (string Modus, string Name)[] ziele = [.. regel.GiltFuer.Select(Ziel)];
        SystemDaten[] passend = [.. systeme.Where(s => ziele.Any(z => z.Modus == s.Modus))];
        // Ohne Server fehlt nichts: Viele Umgebungen lesen nur Worker
        if (regel.NurServer && passend.Length == 0) return new(regel, Status.NichtAnwendbar, "", "Es sind keine gewöhnlichen Server gelesen", 0, 0, []);
        if (regel.Ereignis is not null && passend.Length > 0)
        {
            var e = Ereignisse.Pruefe(regel, satz, passend, schwellen);
            if (regel.NurServer) e = e with { Einzeln = [.. e.Einzeln.Select(x => x with { Rolle = "Server" })] };
            e = e with { Vorkommen = Zusammenhang.MitStart(e, passend) };
            e = e with { Auffaellig = Zeitmuster.MitMuster(e, passend) };
            return e with { Zusammenhang = Zusammenhang.Rechne(e, satz, passend) };
        }
        // Von weiteren Workern liest der Sammler nur Ereignisse. Für andere Regeln sind sie keine Lücke, solange ein Worker voll gelesen ist.
        if (passend.Any(s => s.Modus == "Worker" && !NurEreignisse(s))) passend = [.. passend.Where(s => !NurEreignisse(s))];
        if (regel.Bereich == Verzeichnis) passend = NeusterStandJeDomaene(passend);
        if (regel.Bereich == Verbindungsfehler.Bereich) passend = NeusterStandCitrix(passend);
        Einzelergebnis[] einzeln = [.. passend.Select(s => Pruefer.Pruefe(regel, s))];
        if (passend.Any(s => s.Modus == "Server")) einzeln = [.. einzeln.Zip(passend, (e, s) => e with { Rolle = s.Modus })];
        if (regel.Bereich is Verzeichnis or Mandant.Einstellungen) einzeln = [.. einzeln.Zip(passend, (e, s) => e with { Verzeichnis = regel.Bereich == Verzeichnis ? Domaene(s) : Mandant.Kennung(s.Daten) })];
        if (regel.Bereich == Verzeichnis && passend.Select(Domaene).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            einzeln = [.. einzeln.Zip(passend, MitDomaene)];
        if (einzeln.Length == 0) return new(regel, Status.NichtPruefbar, "", ziele[0].Modus == "EntraId" ? EntraFehlt : $"Kein {ziele[0].Name} gelesen", 0, 0, einzeln);

        int Anzahl(Status s) => einzeln.Count(e => e.Status == s);
        var status = Anzahl(Status.Abweichend) > 0 ? Status.Abweichend
            : Anzahl(Status.NichtPruefbar) > 0 ? Status.NichtPruefbar
            : Anzahl(Status.Erfuellt) > 0 ? Status.Erfuellt : Status.NichtAnwendbar;
        return new(regel, status, Werte(einzeln), Luecken(einzeln),
            Anzahl(Status.Abweichend), Anzahl(Status.Abweichend) + Anzahl(Status.Erfuellt), einzeln, Einzelheiten: Einzelheiten(einzeln)) { Herkunft = Herkunft.Rechne(regel, einzeln, systeme), Zustand = Zustand.Bild(regel, passend) };
    }

    private const string Verzeichnis = "ad";
    internal const string EntraFehlt = "Entra ID ist nicht gelesen";

    /// <summary>
    /// Mehrere Server lesen dieselbe Domäne: Es zählt der neuste Stand. Wer das Verzeichnis abgewählt hat, ist neben einem anderen keine Lücke.
    /// Wer beim Lesen scheiterte, bleibt eine, denn er kann in einer anderen Domäne stehen.
    /// </summary>
    private static SystemDaten[] NeusterStandJeDomaene(SystemDaten[] server)
    {
        SystemDaten[] mit = [.. server.Where(s => s.Bereiche.ContainsKey(Verzeichnis))];
        if (mit.Length == 0) return server;
        return [.. mit.GroupBy(s => Domaene(s) ?? "\n" + s.System, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(s => s.BeginnVon(Verzeichnis), StringComparer.Ordinal).First()).OrderBy(s => s.System, StringComparer.Ordinal)];
    }

    /// <summary>Zwei Verwaltungsserver fragen meist denselben Delivery Controller. Es gilt das neuste ZIP mit Daten, sonst das neuste mit einem Grund.</summary>
    private static SystemDaten[] NeusterStandCitrix(SystemDaten[] server) =>
        [.. server.OrderBy(s => s.Daten.ContainsKey(Verbindungsfehler.Bereich) ? 0 : s.Bereiche.ContainsKey(Verbindungsfehler.Bereich) ? 1 : 2).ThenByDescending(s => s.BeginnVon(Verbindungsfehler.Bereich), StringComparer.Ordinal).Take(1)];

    private static string? Domaene(SystemDaten s) => s.Daten.TryGetValue(Verzeichnis, out var d) && d.ValueKind == JsonValueKind.Object
        && d.TryGetProperty("Domaene", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString() : null;

    /// <summary>Bei mehreren Domänen sagt der Name allein nicht, welches Konto gemeint ist. Konten aus fremden Domänen nennt der Sammler schon mit deren Namen.</summary>
    private static Einzelergebnis MitDomaene(Einzelergebnis e, SystemDaten s) => e.Einzelheiten is not { } namen || Domaene(s) is not { } domaene ? e
        : e with { Einzelheiten = [.. namen.Select(n => n.Contains('\\') ? n : $"{domaene}\\{n}")] };

    private static string[]? Einzelheiten(Einzelergebnis[] einzeln)
    {
        string[] alle = [.. einzeln.SelectMany(e => e.Einzelheiten ?? []).Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase)];
        return alle.Length == 0 ? null : alle;
    }

    internal static bool NurEreignisse(SystemDaten s) => s.Bereiche.ContainsKey(Ereignisse.Bereich) && s.Bereiche.Keys.All(b => b is Ereignisse.Bereich or Schutzregeln.Bereich or Gefahrenstufen.Bereich);

    internal static string Werte(IReadOnlyList<Einzelergebnis> einzeln)
    {
        var gruppen = einzeln.Where(e => e.Gelesen.Length > 0).GroupBy(e => e.Gelesen, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal).ToArray();
        return gruppen.Length == 1 ? gruppen[0].Key : string.Join(", ", gruppen.Select(g => $"{g.Key} ({Systeme(g.Count())})"));
    }

    // Auch neben einer Abweichung muss sichtbar bleiben, dass einzelne Systeme keine Aussage zuliessen.
    internal static string Luecken(IReadOnlyList<Einzelergebnis> einzeln)
    {
        var offen = einzeln.Where(e => e.Status == Status.NichtPruefbar).ToArray();
        return offen.Length == 0 ? "" : $"{Systeme(offen.Length)} nicht prüfbar: "
            + string.Join("; ", offen.Select(e => e.Grund).Distinct().Order(StringComparer.Ordinal));
    }

    private static string Systeme(int anzahl) => anzahl == 1 ? "1 System" : $"{anzahl} Systeme";
}
