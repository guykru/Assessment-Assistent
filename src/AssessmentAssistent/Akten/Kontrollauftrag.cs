using System.Text.Json;
using System.Text.RegularExpressions;
using AssessmentAssistent.Anleitungen;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Akten;

public sealed record Auftragssystem(string Name, string Rolle, IReadOnlyList<string> Bereiche);

/// <summary>Was der Sammler nach dem Beheben noch lesen muss. Nennt nie den Kunden.</summary>
/// <param name="Modus">«Verwaltungsserver» oder «EntraId»: Beides liest der Sammler nicht im selben Lauf.</param>
/// <param name="Befunde">So viele Befunde warten in diesem Modus auf die Kontrolle.</param>
/// <param name="Tage">Zeitraum der Ereignisse, mindestens wie beim ersten Mal. Sonst wären andere Befunde danach nicht mehr prüfbar.</param>
/// <param name="Gesamt">So viele Systeme enthält die Akte in diesem Modus.</param>
/// <param name="Ohne">Systeme, deren Namen der Sammler nicht annähme.</param>
public sealed partial record Kontrollauftrag(string Modus, int Befunde, int Tage, int Gesamt, IReadOnlyList<Auftragssystem> Systeme, IReadOnlyList<string> Ohne)
{
    public const string Datei = "kontrolle.json", Entra = "EntraId", Zentral = "Verwaltungsserver";
    private const int Format = 1, StandardTage = 14, HoechstensTage = 30;

    /// <summary>Mehr liest der Sammler nicht in einem Lauf. Der Rest wartet auf den nächsten Auftrag.</summary>
    private const int HoechstensSysteme = 500;

    /// <param name="jetzt">In UTC.</param>
    public static IReadOnlyList<Kontrollauftrag> Rechne(IReadOnlyList<Befund> befunde, IReadOnlyDictionary<string, Behebung> behebungen, IReadOnlyList<SystemDaten> systeme,
        Regelsatz satz, Anleitungssatz anleitungen, Listen listen, Schwellen schwellen, DateTime jetzt, TimeZoneInfo zone)
    {
        var alle = befunde.ToDictionary(b => b.Ergebnis.Regel.Id);
        var teile = befunde.SelectMany(b =>
        {
            if (behebungen.GetValueOrDefault(b.Ergebnis.Regel.Id) is not { Behebend: { } behebend } behebung) return [];
            var kontrolle = Kontrolle.Rechne(behebung, b.Ergebnis, systeme, satz.Ausnahmen, schwellen, zone);
            // Citrix liest nur ein voller Lauf: Dort gibt der Berater den Delivery Controller an, und die Summen reichen 30 Tage zurück
            if (b.Ergebnis.Regel.Bereich == Verbindungsfehler.Bereich) return [];
            string[] bereiche = [.. Regelbereiche.Alle(b.Ergebnis.Regel)], eigene = [.. Regelbereiche.Eigene(b.Ergebnis.Regel)];
            return Ziele(b, behebung, kontrolle).Select(z => Finde(z, b.Ergebnis.Regel)).OfType<SystemDaten>().Distinct()
                // Nur was die Akte vom System kennt: Von manchen Workern liest der Sammler nur Ereignisse. Beim ersten Häkchen war der Bereich da.
                // Fehlt er jetzt, wurde eine Kontrolle entfernt, und er ist neu zu lesen. Von mehreren eigenen fehlen dann alle
                .Select(s => (Regel: b.Ergebnis.Regel.Id, System: s, Bereiche: bereiche.Where(n => s.Bereiche.ContainsKey(n) || eigene.Contains(n) && !eigene.Any(s.Bereiche.ContainsKey) && WarDa(behebung, s)).ToArray(), Behebend: behebend)).Where(t => t.Bereiche.Length > 0);
        }).ToArray();

        return [.. teile.GroupBy(t => t.System.Modus == Entra ? Entra : Zentral).OrderByDescending(g => g.Key, StringComparer.Ordinal).Select(g =>
        {
            var gueltig = g.ToLookup(t => g.Key == Entra || Name().IsMatch(t.System.System) && !Adresse().IsMatch(t.System.System));
            Auftragssystem[] ziele = [.. gueltig[true].GroupBy(t => t.System).Select(s => new Auftragssystem(s.Key.System, s.Key.Modus, [.. s.SelectMany(t => t.Bereiche).Distinct().Order(StringComparer.Ordinal)]))
                .OrderBy(s => s.Name, StringComparer.Ordinal).ThenBy(s => s.Rolle, StringComparer.Ordinal).Take(HoechstensSysteme)];
            return new Kontrollauftrag(g.Key, g.Select(t => t.Regel).Distinct().Count(), Zeitraum([.. g.Where(t => t.Bereiche.Contains(Ereignisse.Bereich)).Select(t => (t.System, t.Behebend))], jetzt),
                systeme.Where(s => s.Modus == Entra == (g.Key == Entra)).Select(s => s.System.ToUpperInvariant()).Distinct().Count(), ziele, [.. gueltig[false].Select(t => t.System.System).Distinct().Order(StringComparer.Ordinal)]);
        }).Where(a => a.Systeme.Count > 0)];

        static bool WarDa(Behebung behebung, SystemDaten s) => behebung.Vorher.Any(v => v.System.Equals(s.System, StringComparison.OrdinalIgnoreCase) && v.Rolle == s.Modus);

        IEnumerable<(string System, string Rolle)> Ziele(Befund b, Behebung behebung, Kontrolle? kontrolle)
        {
            if (kontrolle is null)
                return Anleitungsbild.Zu(b, anleitungen, listen, alle, behebung)?.Fortschritt.Stand != Fortschrittsstand.KontrolleOffen ? []
                    : behebung.Vorher.Select(v => (v.System, v.Rolle)).Concat(b.Ergebnis.Einzeln.Where(e => e.Status == Status.Abweichend).Select(e => (e.System, e.Rolle ?? "")));
            // «Besteht noch» wird zuerst weiter behoben. «Zu früh» lohnt sich erst nach genug Tagen
            var warten = kontrolle.Stand is Kontrollstand.NichtNeuGelesen or Kontrollstand.NichtPruefbar || kontrolle.Stand == Kontrollstand.ZuFrueh && (jetzt - kontrolle.Behebend).TotalDays >= kontrolle.Noetig;
            return !warten ? [] : kontrolle.Systeme.Where(z => z.Stand is Kontrollstand.NichtNeuGelesen or Kontrollstand.NichtPruefbar or Kontrollstand.ZuFrueh).Select(z => (z.System, z.Rolle));
        }

        SystemDaten? Finde((string System, string Rolle) z, Regel regel) => systeme.Where(s => s.System.Equals(z.System, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.Modus == z.Rolle ? 0 : Regelbereiche.Eigene(regel).Any(s.Bereiche.ContainsKey) ? 1 : 2).FirstOrDefault();
    }

    private static int Zeitraum((SystemDaten System, DateTime Behebend)[] ereignisse, DateTime jetzt)
    {
        if (ereignisse.Length == 0) return StandardTage;
        var damals = ereignisse.Max(e => e.System.Bereich(Ereignisse.Bereich).Feld("TageGewaehlt") is { ValueKind: JsonValueKind.Number } t && t.TryGetInt32(out var n) ? n : StandardTage);
        var seither = (int)Math.Ceiling((jetzt - ereignisse.Min(e => e.Behebend)).TotalDays);
        return Math.Clamp(Math.Max(damals, seither), 1, HoechstensTage);
    }

    /// <summary>Der Inhalt von kontrolle.json. Lesbar geschrieben, damit der Kunde ihn vor dem Start prüfen kann.</summary>
    public byte[] AlsDatei(DateOnly heute) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        Format, Erstellt = heute.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), Modus, Tage, Systeme = Systeme.Select(s => new { s.Name, s.Rolle, s.Bereiche }),
    }, new JsonSerializerOptions { WriteIndented = true });

    /// <summary>Gleich wie «Get-Namensfehler» im Sammler.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,253}\z")]
    private static partial Regex Name();

    [GeneratedRegex(@"^[\d.]+\z")]
    private static partial Regex Adresse();
}
