using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AssessmentAssistent.Sicherheit;

/// <param name="BehobenAb">Text für die Massnahme, meist die Version.</param>
/// <param name="Nur">Siehe <see cref="Verzeichnisname"/>.</param>
/// <param name="Unsicher">Grund, weshalb die Version allein die Lücke nicht beweist.</param>
public sealed record Fassung(Versionsbereich Bereich, string BehobenAb, string? Nur = null, string? Unsicher = null);

/// <summary>Eine bekannte Lücke eines Produkts mit einem Bereich je betroffenem Zweig.</summary>
public sealed record Luecke(string Cve, IReadOnlyList<Fassung> Fassungen, bool Ausgenutzt, DateOnly Veroeffentlicht, string Quelle, DateOnly StandDerQuelle, decimal? Cvss = null);

/// <summary>Meldung im Verzeichnis, deren betroffene Versionen nicht belegt lesbar sind.</summary>
public sealed record Offenes(string Cve, DateOnly Veroeffentlicht);

public sealed record Neuste(Produktversion Version, string? Nur = null);

public sealed record Produktstand(string Id, IReadOnlyList<Luecke> Luecken, IReadOnlyList<Offenes> Offen, IReadOnlyList<Neuste> Neuste);

/// <param name="Hinweis">Urheberhinweis des CVE-Verzeichnisses. Er gehört zu jeder Weitergabe.</param>
public sealed partial record Sicherheitsliste(int Format, DateTime Erstellt, string Hinweis, IReadOnlyList<Produktstand> Produkte)
{
    public const int AktuellesFormat = 1, HoechstensBytes = 20_000_000;

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Liest nur, was vollständig ist und auf bekannte Hersteller verweist. Die Datei kommt aus dem Internet.</summary>
    public static Sicherheitsliste Lies(byte[] inhalt, IReadOnlyList<Produkt> produkte)
    {
        if (inhalt.Length > HoechstensBytes) throw new InvalidDataException("Die Liste ist zu gross.");
        Sicherheitsliste liste;
        try { liste = JsonSerializer.Deserialize<Sicherheitsliste>(inhalt, Json) ?? throw new InvalidDataException("Die Liste ist leer."); }
        catch (JsonException e) { throw new InvalidDataException("Die Liste ist nicht lesbar.", e); }
        if (liste.Format != AktuellesFormat) throw new InvalidDataException("Die Liste hat ein Format, das diese Version der App nicht kennt.");
        if (liste.Erstellt.Kind != DateTimeKind.Utc) throw new InvalidDataException("Die Liste nennt keine Weltzeit.");
        if (liste.Produkte.Any(p => p is null) || liste.Produkte.GroupBy(p => p.Id).Any(g => g.Count() > 1)) throw new InvalidDataException("Die Liste nennt ein Produkt doppelt oder leer.");
        foreach (var p in liste.Produkte)
        {
            if (produkte.FirstOrDefault(x => x.Id == p.Id) is not { } produkt) continue;
            if (p.Luecken.Any(l => l is null || !Kennung().IsMatch(l.Cve) || !produkt.IstQuelle(l.Quelle) || l.Fassungen.Count == 0 || l.Cvss is < 0 or > 10
                    || l.Fassungen.Any(f => f is null || !Kurz(f.BehobenAb) || !Kurz(f.Nur) || !Kurz(f.Unsicher)))
                || p.Offen.Any(o => o is null || !Kennung().IsMatch(o.Cve)) || p.Neuste.Any(n => n is null || !Kurz(n.Nur)))
                throw new InvalidDataException($"Die Liste ist bei {produkt.Name} nicht vollständig oder verweist auf eine fremde Seite.");
        }
        // Eine neuere Liste kann mehr Produkte nennen, als diese Version der App kennt. Kennt sie gar keines, ist es die falsche Liste
        Produktstand[] bekannte = [.. liste.Produkte.Where(p => produkte.Any(x => x.Id == p.Id))];
        if (bekannte.Length == 0) throw new InvalidDataException("Die Liste nennt kein Produkt, das diese Version der App kennt.");
        return liste with { Produkte = bekannte };
    }

    internal static bool IstKennung(string cve) => Kennung().IsMatch(cve);

    private static bool Kurz(string? text) => text is null || (text.Length is > 0 and <= 300 && !text.Any(char.IsControl));

    [GeneratedRegex(@"^CVE-[0-9]{4}-[0-9]{4,12}\z")]
    private static partial Regex Kennung();
}
