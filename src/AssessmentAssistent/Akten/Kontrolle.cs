using System.Globalization;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Akten;

/// <summary>Bei Einstellungen gelten die ersten beiden, bei Ereignissen «NichtMehrAufgetreten», «NichtMehrAuffaellig» (noch vereinzelt, unter der Schwelle), «TrittWeiterAuf» und «ZuFrueh».</summary>
public enum Kontrollstand { Behoben, BestehtNoch, NichtNeuGelesen, NichtPruefbar, NichtMehrAufgetreten, NichtMehrAuffaellig, TrittWeiterAuf, ZuFrueh, WiederAufgetreten }

/// <param name="Vorher">Leer, wenn das System erst nach dem ersten Häkchen dazukam.</param>
/// <param name="Nachher">Bei Ereignissen, wie oft es seit dem Beheben auftrat. Leer, wenn das System nicht neu gelesen ist.</param>
public sealed record Kontrollzeile(string System, string Rolle, string Vorher, DateTime? VorherGelesen, string Nachher, DateTime? NachherGelesen, Kontrollstand Stand, string Grund);

/// <summary>Vergleicht nach dem neuen Lesen mit dem Stand beim ersten Häkchen. Reine Logik ohne Uhr, Netz und Datenbank.</summary>
/// <param name="Behebend">Seit diesem Häkchen zählt die Kontrolle, in UTC.</param>
/// <param name="Gelesen">Das neuste Lesen, in der Ortszeit des Systems.</param>
/// <param name="Tage">Nur bei Ereignissen: So viele Tage sind seit dem Beheben gelesen.</param>
/// <param name="Noetig">Nur bei Ereignissen: Ab so vielen Tagen sagt «kein Ereignis» etwas. Erfahrungswert fleXunite.</param>
public sealed record Kontrolle(Kontrollstand Stand, DateTime Behebend, DateTime Gelesen, IReadOnlyList<Kontrollzeile> Systeme, bool RegelGeaendert, double? Tage = null, int? Noetig = null)
{
    /// <summary>Der Fehler ist weg, soweit sich das sagen lässt.</summary>
    public bool Weg => Stand is Kontrollstand.Behoben or Kontrollstand.NichtMehrAufgetreten or Kontrollstand.NichtMehrAuffaellig;

    private const string FehltJetzt = "Die Regel hat dieses System nicht geprüft";

    /// <summary>Leer, solange kein betroffenes System nach dem Beheben neu gelesen ist.</summary>
    /// <param name="zone">Die Zeitzone der App. Annahme: Die gelesenen Systeme stehen in derselben, das ZIP nennt nur die Ortszeit.</param>
    public static Kontrolle? Rechne(Behebung? behebung, Ergebnis? ergebnis, IReadOnlyList<SystemDaten> systeme, IReadOnlyList<Ausnahme> ausnahmen, Schwellen schwellen, TimeZoneInfo zone)
    {
        if (behebung?.Behebend is not { } behebend || behebung.Vorher.Count == 0 || ergebnis is null) return null;
        var bereiche = Regelbereiche.Eigene(ergebnis.Regel);
        var ab = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(behebend, DateTimeKind.Utc), zone);
        // Beides: Ein ZIP von vor dem Beheben lässt sich auch danach noch importieren
        bool Neu(SystemDaten s) => bereiche.All(b => s.ImportiertVon(b) > behebend && Zeit(s.BeginnVon(b)) > ab);
        // Eine Kontrolle, die den Bereich nicht lesen konnte, lässt den alten Wert stehen
        Leseversuch? Versuch(SystemDaten s) => Neu(s) ? null : bereiche.Select(b => s.Bereiche.GetValueOrDefault(b)?.Versuch).FirstOrDefault(v => v is not null && v.Importiert > behebend && Zeit(v.Beginn) > ab);
        DateTime Beginn(SystemDaten s) => Versuch(s) is { } v ? Zeit(v.Beginn) : bereiche.Select(b => Zeit(s.BeginnVon(b))).DefaultIfEmpty(Zeit(s.Beginn)).Min();
        bool Versucht(SystemDaten? s) => s is not null && (Neu(s) || Versuch(s) is not null);

        var vorher = behebung.Vorher.Select(v => (v.System, v.Rolle, Vorher: (Vorher?)v));
        var dazu = ergebnis.Einzeln.Where(e => e.Status == Status.Abweichend && !behebung.Vorher.Any(v => Gleich(v.System, e.System))).Select(e => (e.System, Rolle: e.Rolle ?? "", Vorher: (Vorher?)null));
        var paare = vorher.Concat(dazu).Select(x => (x.System, x.Rolle, x.Vorher,
            Jetzt: systeme.Where(s => Gleich(s.System, x.System)).OrderBy(s => s.Modus == x.Rolle ? 0 : ergebnis.Einzeln.Any(e => Gleich(e.System, s.System) && (e.Rolle ?? s.Modus) == s.Modus) ? 1 : 2).FirstOrDefault())).ToArray();
        if (!paare.Any(p => Versucht(p.Jetzt))) return null;
        var gelesen = paare.Where(p => Versucht(p.Jetzt)).Max(p => Beginn(p.Jetzt!));

        var ereignis = ergebnis.Regel.Ereignis is not null;
        var nachlauf = paare.Select(p => ereignis && p.Jetzt is { } s && Neu(s) ? Ereignisse.Seit(ergebnis, ausnahmen, s, ab, schwellen) : null).ToArray();
        // Worker, deren Protokolle mit jedem Neustart beginnen, erreichen die Dauer allein nie
        var zusammen = nachlauf.Sum(n => n is { SeitStart: true, Luecke: null } ? n.Tage : 0);
        double Tage(Nachlauf n) => Math.Round(n.SeitStart ? zusammen : n.Tage, 1); // Der Sammler liefert Zehntel

        Kontrollzeile[] zeilen = [.. paare.Select((p, i) =>
        {
            var (stand, nachher, grund) = p.Jetzt is { } j && Versuch(j) is { } v ? (Kontrollstand.NichtPruefbar, "", v.Grund.Length > 0 ? v.Grund : "Diesmal nicht gelesen") : p.Jetzt is not { } s || !Neu(s) ? (Kontrollstand.NichtNeuGelesen, "", "") : nachlauf[i] is { } n ? Ereignis(n) : Einstellung(s);
            return new Kontrollzeile(p.System, p.Rolle, p.Vorher?.Wert ?? "", p.Vorher?.Gelesen, nachher, stand == Kontrollstand.NichtNeuGelesen ? null : Beginn(p.Jetzt!), stand, grund);
        }).Where(z => z.Vorher.Length > 0 || z.Stand is not (Kontrollstand.NichtMehrAufgetreten or Kontrollstand.NichtMehrAuffaellig or Kontrollstand.ZuFrueh))]; // Was dazukam, zählt nur, solange es abweicht

        (Kontrollstand, string, string) Ereignis(Nachlauf n) => n.Anzahl > 0 ? (Kontrollstand.TrittWeiterAuf, $"{(n.Mindestens ? "mindestens " : "")}{n.Anzahl}", "")
            : n.Luecke is { } grund ? (Kontrollstand.NichtPruefbar, "", grund) : (Tage(n) < n.Noetig ? Kontrollstand.ZuFrueh : n.Alle > 0 ? Kontrollstand.NichtMehrAuffaellig : Kontrollstand.NichtMehrAufgetreten, $"{n.Alle}", n.Alle > 0 ? "Unter der Schwelle der Regel" : "");

        (Kontrollstand, string, string) Einstellung(SystemDaten s)
        {
            if (ergebnis.Einzeln.FirstOrDefault(e => Gleich(e.System, s.System) && (e.Rolle ?? s.Modus) == s.Modus) is not { } e) return (Kontrollstand.NichtPruefbar, "", FehltJetzt);
            return e.Status switch
            {
                Status.Abweichend => (Kontrollstand.BestehtNoch, Behebungen.Wert(ergebnis, e), ""),
                Status.Erfuellt => (Kontrollstand.Behoben, Behebungen.Wert(ergebnis, e), ""),
                Status.NichtAnwendbar when ergebnis.Regel.Programm is not null => (Kontrollstand.Behoben, e.Grund, ""), // Entfernt statt aktualisiert
                _ => (Kontrollstand.NichtPruefbar, "", e.Grund),
            };
        }

        var schlecht = ereignis ? Kontrollstand.TrittWeiterAuf : Kontrollstand.BestehtNoch;
        bool Eines(Kontrollstand k) => zeilen.Any(z => z.Stand == k);
        var gut = !ereignis ? Kontrollstand.Behoben : Eines(Kontrollstand.NichtMehrAuffaellig) ? Kontrollstand.NichtMehrAuffaellig : Kontrollstand.NichtMehrAufgetreten;
        var gesamt = Eines(schlecht) ? behebung.Behoben is null ? schlecht : Kontrollstand.WiederAufgetreten
            : behebung.Behoben is not null ? gut // Einmal gezeigt, gilt es, bis der Fehler wiederkommt
            : Eines(Kontrollstand.NichtNeuGelesen) ? Kontrollstand.NichtNeuGelesen : Eines(Kontrollstand.NichtPruefbar) ? Kontrollstand.NichtPruefbar : Eines(Kontrollstand.ZuFrueh) ? Kontrollstand.ZuFrueh : gut;
        var gezaehlt = nachlauf.OfType<Nachlauf>().Where(n => n.Luecke is null).ToArray();
        return new(gesamt, behebend, gelesen, zeilen, behebung.RegelSha256 is { } damals && damals != Behebungen.Pruefsumme(ergebnis.Regel),
            gezaehlt.Length == 0 ? null : gezaehlt.Min(Tage), gezaehlt.Length == 0 ? null : gezaehlt.Max(n => n.Noetig));
    }

    /// <summary>Wann zuletzt neu gelesen wurde, aber vor dem letzten Häkchen. Sonst leer. Dann gilt das Lesen nicht als Kontrolle, ausser die Änderung geschah schon vorher.</summary>
    public static DateTime? VorHaekchen(Behebung? behebung, Regel regel, IReadOnlyList<SystemDaten> systeme, TimeZoneInfo zone)
    {
        if (behebung?.Behebend is not { } behebend || behebung.Behoben is not null) return null;
        var ab = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(behebend, DateTimeKind.Utc), zone);
        DateTime[] gelesen = [.. behebung.Vorher.SelectMany(v => systeme.Where(s => Gleich(s.System, v.System) && s.Modus == v.Rolle)
            .Select(s => Regelbereiche.Eigene(regel).Where(s.Daten.ContainsKey).Select(b => Zeit(s.BeginnVon(b))).DefaultIfEmpty(DateTime.MinValue).Min()).Where(z => z > v.Gelesen))];
        return gelesen.Length > 0 && gelesen.All(z => z <= ab) ? gelesen.Min() : null;
    }

    private static bool Gleich(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    private static DateTime Zeit(string beginn) => DateTime.TryParse(beginn, CultureInfo.InvariantCulture, DateTimeStyles.None, out var zeit) ? zeit : DateTime.MinValue;
}
