using System.Text.Json;
using System.Text.Json.Serialization;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Regeln;

public enum Schwere { Hoch, Mittel, Tief }

public enum Aufwand { Klein, Mittel, Gross }

/// <remarks>«FehltMuster»: Kein Eintrag passt auf ein Muster. «NurMuster»: Jeder Eintrag passt auf eines. «EnthaeltMuster»: Zu jedem Muster gibt es einen Eintrag. Muster kennen * und ?.</remarks>
public enum Vergleich { Gleich, Mindestens, Hoechstens, Enthaelt, Fehlt, Anzahl, FehltMuster, NurMuster, EnthaeltMuster }

/// <summary>Was geprüft wird. Von mehreren Pfaden zählt der erste, der in den Daten vorhanden ist.</summary>
public sealed record Bedingung(IReadOnlyList<string> Pfade, Vergleich Vergleich, IReadOnlyList<string> Sollwerte)
{
    /// <summary>Nur bei «nur_wenn»: Wert, der laut Hersteller gilt, wenn die Einstellung nicht gesetzt ist.</summary>
    public string? Standardwert { get; init; }

    /// <summary>Nur bei Mustern: Einträge, die der Vergleich übergeht, weil ein Hersteller sie empfiehlt oder eine andere Regel sie meldet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Ausser { get; init; }
}

public sealed record EreignisId(string Quelle, int Id);

public enum Zaehlweise { Summe, Hoechste }

public enum Geraeteart { NurEntra, Server2025 }

/// <param name="AbEinem">Ein einzelnes Ereignis genügt. Sonst gelten die Schwellen aus den Einstellungen.</param>
/// <param name="Zaehlweise">«Hoechste»: Mehrere Ereignisse melden dasselbe Problem, pro Worker zählt nur das häufigste.</param>
/// <param name="NichtNeben">Zählt nicht, wenn dasselbe Programm auf demselben Worker auch hier vorkommt.</param>
public sealed record Ereignisbedingung(IReadOnlyList<EreignisId> Ereignisse, bool AbEinem, Zaehlweise Zaehlweise, EreignisId? NichtNeben)
{
    /// <summary>Hier stehen auch Ereignisse, die der Sammler nicht einzeln liest, sondern unter den weiteren Warnungen und Fehlern zählt.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Protokoll { get; init; }
}

/// <summary>Bekannte harmlose Ereignisse, mit Quelle des Herstellers.</summary>
public sealed record Ausnahme(string Id, EreignisId Ereignis, string? Code, string? Textklasse, Geraeteart? NurAuf, string Quelle, DateOnly GeprueftAm);

/// <summary>Alle Werte sind Erfahrungswerte von fleXunite, keine Vorgaben eines Herstellers.</summary>
/// <param name="MindestensWorker">Gleiches Ereignis auf so vielen Workern gilt als Muster.</param>
/// <param name="MindestensAnzahl">So viele gleiche Ereignisse im gelesenen Zeitraum gelten als Muster.</param>
/// <param name="WarnfristTage">Ältere Prüfdaten von Regeln werden gemeldet.</param>
/// <param name="MindestensTage">Ab so vielen gelesenen Tagen gilt «kein Ereignis» als erfüllt. Leer in Bewertungen von früher, die ohne diese Schwelle entstanden.</param>
public sealed record Schwellen(int MindestensWorker = 3, int MindestensAnzahl = 10, int WarnfristTage = 180,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? MindestensTage = null);

/// <param name="Frist">Tage, die eine Korrektur bekannt sein muss, bis ihr Fehlen ein Befund ist.</param>
public sealed record Programmvorgabe(string Produktname, int Frist);

/// <summary>Genau eines von «Pruefung», «Ereignis» und «Programm» ist gesetzt.</summary>
/// <param name="GiltFuer">Ein oder mehrere Ziele: «citrix-worker», «server», «verwaltungsserver», «entra-id».</param>
/// <param name="NurWenn">Trifft eine dieser Bedingungen nicht zu, ist die Regel «nicht anwendbar».</param>
/// <param name="Standardwert">Wert, der laut Hersteller gilt, wenn die Einstellung nicht gesetzt ist.</param>
/// <param name="Erfahrungswert">Der Sollwert stammt von fleXunite, nicht vom Hersteller.</param>
/// <param name="Einzelheiten">Pfad zu einer Liste von Texten, die der Befund nennt, zum Beispiel betroffene Konten.</param>
public sealed record Regel(string Id, string Titel, string Bereich, [property: JsonConverter(typeof(TextOderListe))] IReadOnlyList<string> GiltFuer, Bedingung? Pruefung, IReadOnlyList<Bedingung> NurWenn,
    string? Standardwert, Schwere Schwere, string Begruendung, string Massnahme, string Quelle, DateOnly GeprueftAm, bool Erfahrungswert,
    Ereignisbedingung? Ereignis = null, string? Einzelheiten = null)
{
    /// <summary>Seite des Herstellers, die den Standardwert nennt, wenn es nicht die Quelle ist.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? QuelleStandard { get; init; }

    /// <summary>Name und Werte in Worten. Leer bei Ereignissen und in Bewertungen von früher.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Anzeige? Anzeige { get; init; }

    /// <summary>Was genau zu tun ist, in dieser Reihenfolge. Leer bei Ereignissen und in Bewertungen von früher.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Schritte { get; init; }

    /// <summary>Befehl, der nach der Änderung den Wert zeigt. Er liest nur.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Pruefbefehl { get; init; }

    /// <summary>Was bei der Änderung schiefgehen kann.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Risiko { get; init; }

    /// <summary>Erfahrungswert von fleXunite.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Aufwand? Aufwand { get; init; }

    /// <summary>Nur bei Defender: woran die App eine Richtlinie erkennt.</summary>
    [JsonIgnore]
    public Richtliniennamen? Herkunft { get; init; }

    /// <summary>Ein Befund nur für gewöhnliche Server.</summary>
    [JsonIgnore]
    public bool NurServer => GiltFuer is [Bewerter.Server];

    /// <summary>Gesetzt bei Befunden zu bekannten Sicherheitslücken, siehe <see cref="Sicherheit.Programmpruefung"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Programmvorgabe? Programm { get; init; }
}

/// <summary>Bewertungen von früher nennen ein einzelnes Ziel als Text.</summary>
internal sealed class TextOderListe : JsonConverter<IReadOnlyList<string>>
{
    public override IReadOnlyList<string>? Read(ref Utf8JsonReader leser, Type typ, JsonSerializerOptions optionen) =>
        leser.TokenType == JsonTokenType.String ? [leser.GetString()!] : JsonSerializer.Deserialize<string[]>(ref leser, optionen);

    public override void Write(Utf8JsonWriter ziel, IReadOnlyList<string> wert, JsonSerializerOptions optionen) => JsonSerializer.Serialize(ziel, wert.ToArray(), optionen);
}

/// <summary>Adressen, auf die eine Regel verweisen darf. Eine Akte von jemand anderem könnte sonst auf eine fremde Seite führen.</summary>
public static class Herstellerseite
{
    // «example.com» ist für Beispiele reserviert und gehört niemandem. Die Regeln der Demo nutzen es.
    private static readonly string[] Erlaubt = ["learn.microsoft.com", "support.microsoft.com", "support.citrix.com", "docs.citrix.com", "developer-docs.citrix.com", "www.citrix.com", "example.com",
        // Quellen zu bekannten Sicherheitslücken, wie in listen/programme.yaml
        "msrc.microsoft.com", "devblogs.microsoft.com", "issues.chromium.org", "www.adobe.com", "chromereleases.googleblog.com", "www.mozilla.org", "helpx.adobe.com", "www.7-zip.org", "github.com", "notepad-plus-plus.org", "www.videolan.org",
        "www.chiark.greenend.org.uk", "www.oracle.com", "www.teamviewer.com", "www.cve.org"];

    public static bool Ist(string adresse) => Uri.TryCreate(adresse, UriKind.Absolute, out var a) && a is { Scheme: "https", IsDefaultPort: true, UserInfo: "" } && Erlaubt.Contains(a.Host);
}

public sealed record Regelfehler(string Datei, string Grund);

public sealed record Regelsatz(string Stand, IReadOnlyList<Regel> Regeln, IReadOnlyList<Regelfehler> Fehler)
{
    public IReadOnlyList<Ausnahme> Ausnahmen { get; init; } = [];

    /// <summary>Namen von Ereignisquellen, die in den mitgelieferten Regeln stehen. Sie stammen vom Hersteller.</summary>
    public IReadOnlySet<string> Ereignisquellen => Regeln.SelectMany(r => r.Ereignis?.Ereignisse ?? []).Concat(Ausnahmen.Select(a => a.Ereignis)).Select(e => e.Quelle)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Termine und Ballast, mit denen die Akte bewertet wird. Leer nur in Tests, dann gelten die mitgelieferten.</summary>
    public Listen? Listen { get; init; }

    /// <summary>Produkte und Sicherheitsliste. Leer nur in Tests, dann werden Programme nicht geprüft.</summary>
    public Sicherheit.Programmgrundlage? Programme { get; init; }

    /// <summary>Rollen in Entra ID mit hohen Rechten, Kennung und Name, aus «listen/entra-rollen.yaml».</summary>
    public IReadOnlyDictionary<string, string> HoheRollen { get; init; } = new Dictionary<string, string>();
}
