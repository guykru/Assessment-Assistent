using System.Text.RegularExpressions;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Sicherheit;

/// <param name="Schluessel">Unter diesen Schlüsseln steht sie in der Datenbank. Ein bekanntes Produkt kann mehrere Namen haben.</param>
/// <param name="ProduktId">Leer, wenn die App das Produkt nicht kennt.</param>
public sealed record Applikation(IReadOnlyList<string> Schluessel, string Name, string Hersteller, string? ProduktId, IReadOnlyList<string> Versionen, IReadOnlyList<string> Worker, IReadOnlyList<string> Server);

/// <summary>Macht aus den gelesenen Programmen eine Liste ohne Doppel. Im Zweifel bleiben zwei Einträge stehen.</summary>
public static partial class Applikationsliste
{
    /// <summary>Ein Name, wie ihn die Datenbank führt: ohne Version und ohne Bezug zu einem Kunden.</summary>
    public sealed record Eintrag(string Schluessel, string Name, string Hersteller);

    private sealed record Fund(Eintrag Eintrag, Produkt? Produkt, string[] Versionen, SystemDaten System);

    private static readonly (string Art, string Name)[] EigeneAngabe = [(Produkt.Windows, "Windows"), (Produkt.Office, "Microsoft 365 Apps"), (Produkt.Teams, "Microsoft Teams")];

    /// <summary>Alle Namen, unabhängig davon, welche Produkte die App kennt.</summary>
    public static IEnumerable<Eintrag> Eintraege(IReadOnlyList<SystemDaten> systeme) => systeme.Where(Programmpruefung.Zaehlt).SelectMany(s => Funde(s, [])).Select(f => f.Eintrag).DistinctBy(e => e.Schluessel);

    public static IReadOnlyList<Applikation> Aus(IReadOnlyList<SystemDaten> systeme, IReadOnlyList<Produkt> produkte) =>
    [
        .. systeme.Where(Programmpruefung.Zaehlt).SelectMany(s => Funde(s, produkte)).GroupBy(f => f.Produkt?.Id ?? "\n" + f.Eintrag.Schluessel).Select(g =>
        {
            var erster = g.First();
            string[] Namen(string modus) => [.. g.Where(f => f.System.Modus == modus).Select(f => f.System.System).Distinct().Order(StringComparer.Ordinal)];
            return new Applikation([.. g.Select(f => f.Eintrag.Schluessel).Distinct()], erster.Produkt?.Name ?? erster.Eintrag.Name, erster.Eintrag.Hersteller, erster.Produkt?.Id,
                [.. g.SelectMany(f => f.Versionen).Where(v => v.Length > 0).Distinct().OrderBy(Produktversion.Lies).ThenBy(v => v, StringComparer.Ordinal)], Namen("Worker"), Namen("Server"));
        }).OrderBy(a => a.Name, StringComparer.InvariantCultureIgnoreCase).ThenBy(a => a.Hersteller, StringComparer.InvariantCultureIgnoreCase),
    ];

    private static IEnumerable<Fund> Funde(SystemDaten s, IReadOnlyList<Produkt> produkte)
    {
        var office = false;
        foreach (var (art, name) in EigeneAngabe)
        {
            var p = produkte.FirstOrDefault(x => x.Art == art);
            if (Programmpruefung.Versionen(p ?? Nur(art), s).Where(v => v.Length > 0).ToArray() is not { Length: > 0 } versionen) continue;
            office |= art == Produkt.Office;
            yield return new(Als(name, "Microsoft"), p, versionen, s);
        }
        foreach (var (roh, version, hersteller) in Programmpruefung.Programmliste(s))
        {
            var (name, von) = (Sauber(roh), Sauber(hersteller));
            if (name.Length == 0 || Programmpruefung.Kbnummer().IsMatch(roh)) continue;
            // Office nennt seine Version genauer an eigener Stelle
            var buero = produkte.FirstOrDefault(p => p.Art == Produkt.Office && Programmpruefung.Heisst(p, roh, hersteller));
            if (buero is not null && office) continue;
            var produkt = buero ?? produkte.FirstOrDefault(p => Programmpruefung.Ist(p, roh, hersteller));
            yield return new(Als(Kurzname(name, Sauber(version)), von), produkt, produkt is { Art: Produkt.Programm } ? Programmpruefung.Version(produkt, roh, version) : [Sauber(version)], s);
        }
    }

    /// <summary>Unter welchem Namen die Seite einen Eintrag der Datenbank zeigt.</summary>
    internal static (string? ProduktId, string Name) Anzeige(Eintrag e, IReadOnlyList<Produkt> produkte)
    {
        var art = e.Hersteller == "Microsoft" ? EigeneAngabe.FirstOrDefault(x => x.Name == e.Name).Art : null;
        var p = (art is null ? null : produkte.FirstOrDefault(x => x.Art == art)) ?? produkte.FirstOrDefault(x => x.Art is Produkt.Programm or Produkt.Office && Programmpruefung.Heisst(x, e.Name, e.Hersteller));
        return (p?.Id, p?.Name ?? e.Name);
    }

    private static Produkt Nur(string art) => new("", "", art, [], [], null, Produkt.NurHinweis, null, null, [], []);

    private static Eintrag Als(string name, string hersteller) => new($"{name.ToUpperInvariant()}\n{hersteller.ToUpperInvariant()}", name, hersteller);

    /// <summary>Lässt die Version am Ende weg, wenn sie dem gelesenen Feld entspricht oder drei Stellen hat, und Angaben wie «(x64 de)».</summary>
    public static string Kurzname(string name, string version)
    {
        var kurz = name;
        while (true)
        {
            var neu = Bauart().Replace(kurz, "");
            if (Endziffern().Match(neu) is { Success: true } m && (m.Groups[1].Value.Count(c => c == '.') >= 2 || version == m.Groups[1].Value || version.StartsWith(m.Groups[1].Value + ".", StringComparison.Ordinal))) neu = neu[..m.Index];
            neu = neu.TrimEnd(' ', '-', '–', ',');
            if (neu.Length == 0) return name;
            if (neu == kurz) return kurz;
            kurz = neu;
        }
    }

    private static string Sauber(string text) => Leerraum().Replace(text, " ").Trim();

    [GeneratedRegex(@"[\s\p{C}]+")]
    private static partial Regex Leerraum();

    [GeneratedRegex(@"\s*(\((x64|x86|amd64|arm64|64-bit|32-bit)([ ,]+[a-z]{2,3}(-[a-z]{2,4})?)?\)|\s(x64|x86|64-bit|32-bit))$", RegexOptions.IgnoreCase)]
    private static partial Regex Bauart();

    [GeneratedRegex(@"(?:\s*[-–,])?\s+(?:version\s+|v)?(\d+(?:\.\d+)*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Endziffern();
}
