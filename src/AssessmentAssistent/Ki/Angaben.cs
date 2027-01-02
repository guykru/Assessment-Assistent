using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Ki;

public sealed record Angabe(int Nr, string Text);

/// <param name="Satz">Die mitgelieferten Regeln. Titel und Quellen kommen nur von hier, denn eine Akte kann von anderen stammen.</param>
/// <param name="Bekannte">Siehe <see cref="BekannteNamen"/>.</param>
public sealed record Angabenquelle(string Kunde, IReadOnlyList<SystemDaten> Systeme, Regelsatz Satz, IReadOnlyDictionary<string, string> Bekannte)
{
    /// <summary>Gelesene Systeme, dazu die Server, zu denen ein Worker eine Verbindung aufgebaut hat. Adressen entfernt der Namensschutz selbst.</summary>
    public IReadOnlyList<Systemname> Namen
    {
        get
        {
            Systemname[] gelesen = [.. Systeme.Where(s => s.Modus != "EntraId").Select(s => new Systemname(s.System, s.Modus == "Worker")).Distinct()];
            var bekannt = gelesen.Select(s => s.Name.Split('.')[0]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return [.. gelesen, .. Systeme.SelectMany(Verbindungen.Ziele).Select(z => z.Name).Where(n => !System.Net.IPAddress.TryParse(n, out _) && bekannt.Add(n.Split('.')[0])).Select(n => new Systemname(n, false))];
        }
    }

    /// <summary>Auch der Name der Domäne verrät den Kunden.</summary>
    public IReadOnlyList<string> Domaenen => [.. Systeme.Select(s => s.Daten.TryGetValue("ad", out var ad) ? Ereignisse.Text(ad, "Domaene") : "").Where(d => d.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Alle Namen von Programmen in der Akte. In eine Nachfrage schreibt der Berater vielleicht einen, der im Befund nicht vorkommt.</summary>
    public IReadOnlyList<Programmname> Programme => [.. Systeme.SelectMany(s => Angaben.Programmnamen(s)).Where(p => p.Name.Length > 0).DistinctBy(p => (p.Name.ToUpperInvariant(), p.Art == Namensart.Richtlinie))];
}

/// <param name="Pruefsumme">Ändert sich mit jedem Wort und mit jedem ersetzten Namen.</param>
public sealed record Angabenbild(IReadOnlyList<Angabe> Angaben, IReadOnlyList<Ersatz> Namen, string Pruefsumme);

/// <summary>
/// Bildet aus einem Befund die nummerierten Sätze für die KI. Reine Logik. Jeder Wert ist eine Zahl, ein Zeitpunkt, eine Version, ein Code,
/// ein festes Wort oder ein geprüfter Name. Fertige Texte aus der Auswertung kommen nicht vor, sie könnten Namen enthalten.
/// </summary>
public static partial class Angaben
{
    internal const int Hoechstens = 40;
    private const int HoechstensZeitpunkte = 20, HoechstensNamen = 12;
    private const int Gruppen = 6, Systeme = 12, Vergleiche = 10, HoechstensMuster = 4, HoechstensDavor = 5; // Mit zwei Sätzen Kopf und einem zu den Protokollen: 40
    /// <summary>Erfahrungswerte fleXunite.</summary>
    private const int MindestensDavor = 2;
    private static readonly TimeSpan Davor = TimeSpan.FromMinutes(10);
    private const string Outlook = "Outlook", Dienste = "Service Control Manager", Richtlinien = "Group Policy ";
    private static readonly string[] Gruende = ["Bluescreen", "Einschaltknopf", "keine Angabe", "Computer", "Benutzer", "Signaturen", "Engine"];
    private static readonly StringComparer Egal = StringComparer.OrdinalIgnoreCase;

    public static bool Moeglich(Ergebnis befund) => befund is { Regel.Ereignis: not null, Status: Status.Abweichend, Vorkommen.Count: > 0 };

    public static Angabenbild Bilde(Ergebnis befund, Angabenquelle quelle, IReadOnlySet<string> freigegeben)
    {
        if (!Moeglich(befund) || quelle.Satz.Regeln.FirstOrDefault(r => r.Id == befund.Regel.Id && r.Ereignis is not null) is not { } regel) throw new ArgumentException("Kein Befund zu einem Ereignis", nameof(befund));
        var bau = new Bau(befund with { Regel = regel }, quelle, new(quelle.Kunde, quelle.Namen, quelle.Bekannte, freigegeben, null, quelle.Domaenen));
        Angabe[] angaben = [.. bau.Saetze().Select((t, i) => new Angabe(i + 1, t))];
        var namen = bau.Namen;
        var summe = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { angaben, namen }))));
        return new(angaben, namen, summe);
    }

    internal static IEnumerable<Programmname> Programmnamen(SystemDaten s)
    {
        static IEnumerable<Programmname> Als(Namensart art, params string[] namen) => namen.SelectMany(n => n.Split(", ", StringSplitOptions.RemoveEmptyEntries)).Select(n => new Programmname(n, art));
        if (s.Daten.TryGetValue(Ereignisse.Bereich, out var d))
        {
            foreach (var g in Ereignisse.Liste(d, "Gruppen"))
            {
                var (quelle, programm, name) = (Ereignisse.Text(g, "Quelle"), Ereignisse.Text(g, "Programm"), Ereignisse.Text(g, "Name"));
                foreach (var p in quelle == Dienste ? Als(Namensart.Dienst, programm, name) : quelle == Outlook ? Als(Namensart.Addin, name, programm)
                    : quelle.StartsWith(Richtlinien, StringComparison.Ordinal) ? Als(Namensart.Richtlinie, name)
                    : Ereignisse.Zahl(g, "Id") is 2004 or 1530 ? Als(Namensart.Programm, programm, name) : Als(Namensart.Programm, programm)) yield return p;
                foreach (var p in Als(Namensart.Modul, Ereignisse.Text(g, "Modul"), Ereignisse.Text(g, "Datei"))) yield return p;
            }
            foreach (var a in Ereignisse.Liste(d, "Addins")) yield return new(Ereignisse.Text(a, "Datei"), Namensart.Modul);
        }
        foreach (var p in Ereignisse.Liste(s.Daten.GetValueOrDefault("version"), "Programme")) yield return new(Ereignisse.Text(p, "Name"), Namensart.Programm);
    }

    // ---------- Was in einem Satz stehen darf ----------

    private static string Zeit(DateTime z) => z.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
    private static string Tag(DateOnly t) => t.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>Mehrere Versionen trennt die Bewertung mit Komma.</summary>
    private static string Version(string text) => string.Join(" und ", text.Split(',', StringSplitOptions.TrimEntries).Where(v => Versionsmuster().IsMatch(v) && !PrivateAdresse().IsMatch(v)).Take(3));
    private static string Code(string text) => Codemuster().IsMatch(text) ? text : "";
    private static string Mit(string wort, string wert) => wert.Length == 0 ? "" : $", {wort} {wert}";
    private static string Menge(int n, string eins, string viele) => $"{n} {(n == 1 ? eins : viele)}";

    /// <summary>Höchstens vier Teile. Mehr Zahlen hintereinander sind eine Telefonnummer oder sonst etwas Fremdes.</summary>
    [GeneratedRegex(@"^\d{1,10}(?:\.\d{1,10}){0,3}\z")]
    private static partial Regex Versionsmuster();

    [GeneratedRegex(@"^(?:10|127|192\.168|169\.254|172\.(?:1[6-9]|2\d|3[01]))(?:\.(?:25[0-5]|2[0-4]\d|1?\d?\d)){2,3}(?<=^\d+\.\d+\.\d+\.\d+)\z")]
    private static partial Regex PrivateAdresse();

    [GeneratedRegex(@"^(0x)?[0-9A-Fa-f]{1,16}\z")]
    private static partial Regex Codemuster();

    [GeneratedRegex(@"^(Datenträger \d{1,4}|[A-Z]:)\z")]
    private static partial Regex Laufwerk();

    private sealed class Bau(Ergebnis befund, Angabenquelle quelle, Namensschutz schutz)
    {
        private readonly bool _server = befund.Regel.NurServer;
        private readonly IReadOnlyList<Vorkommen> _vorkommen = befund.Vorkommen!;
        private readonly SystemDaten[] _systeme = [.. quelle.Systeme.Where(s => s.Modus == (befund.Regel.NurServer ? "Server" : "Worker")).OrderBy(s => s.System, StringComparer.Ordinal)];
        private readonly EreignisId _ereignis = befund.Regel.Ereignis!.Ereignisse[0];

        public IReadOnlyList<Ersatz> Namen => schutz.Zuordnung;

        public IEnumerable<string> Saetze()
        {
            // Der Reihe nach, denn die Ersatznamen folgen dem ersten Auftreten.
            List<string> alle = [.. Kopf()];
            foreach (var teil in new (int Hoechstens, Func<IEnumerable<string>> Saetze)[] { (Gruppen, WasGenau), (Systeme, JeSystem), (Vergleiche, Vergleich), (HoechstensMuster, Muster), (HoechstensDavor, KurzDavor), (1, Reichweite) })
                alle.AddRange(teil.Saetze().Take(teil.Hoechstens));
            return alle;
        }

        // ---------- Namen ----------

        private string Wort => _server ? "Server" : "Worker";
        private string Woertern => _server ? "Servern" : "Workern";
        private string System(string name) => schutz.Nimm(name, _server ? Namensart.Server : Namensart.Worker);

        private string Liste(IReadOnlyCollection<string> systeme) => string.Join(", ", systeme.Take(HoechstensNamen).Select(System)) + (systeme.Count > HoechstensNamen ? $" und {systeme.Count - HoechstensNamen} weitere" : "");

        /// <summary>Was der Sammler unter «Programm» ablegt, hängt vom Ereignis ab.</summary>
        private (string Wort, Namensart Art) Programmart => _ereignis.Quelle == Dienste ? ("Dienst", Namensart.Dienst) : _ereignis.Quelle == Outlook ? ("Add-in", Namensart.Addin)
            : _ereignis.Quelle.StartsWith(Richtlinien, StringComparison.Ordinal) ? ("Bereich", Namensart.Programm) : ("Programm", Namensart.Programm);

        private string Benannt(string wort, string name, Namensart art) => schutz.Nimm(name, art) is { Length: > 0 } n ? n.StartsWith(wort + " ", StringComparison.Ordinal) && art != Namensart.Modul ? n : $"{wort} {n}" : "";

        private string Programm(string name) => Benannt(Programmart.Wort, name, Programmart.Art);

        /// <summary>Auch «Name» bedeutet je nach Ereignis etwas anderes. Der Name eines Funds von Defender geht nicht mit.</summary>
        private string Beiname(string name)
        {
            if (name.Length == 0) return "";
            if (Laufwerk().IsMatch(name)) return $"Laufwerk {name}";
            string Alle(string wort, Namensart art) => $"{wort} {string.Join(", ", name.Split(", ", StringSplitOptions.RemoveEmptyEntries).Take(3).Select(n => schutz.Nimm(n, art)))}";
            return _ereignis.Quelle == Dienste ? $"wartet auf {schutz.Nimm(name, Namensart.Dienst)}"
                : _ereignis.Quelle == Outlook ? $"Name {schutz.Nimm(name, Namensart.Addin)}"
                : _ereignis.Quelle.StartsWith(Richtlinien, StringComparison.Ordinal) ? schutz.Nimm(name, Namensart.Richtlinie)
                : _ereignis.Id == 2004 ? Alle("Speicher belegen vor allem", Namensart.Programm)
                : _ereignis.Id == 1530 ? Alle("Profil gehalten von", Namensart.Programm) : "";
        }

        // ---------- Sätze ----------

        private IEnumerable<string> Kopf()
        {
            yield return $"Befund: {befund.Titel}. {(befund.Regel.Ereignis!.Ereignisse.Count == 1 ? "Ereignis" : "Ereignisse")}: {string.Join(", ", befund.Regel.Ereignis.Ereignisse.Take(8).Select(e => $"{e.Quelle} {e.Id}"))}.";
            DateTime?[] zeiten = [_vorkommen.Min(v => v.Erstes), _vorkommen.Max(v => v.Letztes)];
            var wann = zeiten is [{ } von, { } bis] ? von == bis ? $", am {Zeit(von)}" : $", vom {Zeit(von)} bis {Zeit(bis)}" : "";
            var benutzer = _vorkommen.Max(v => v.Benutzer);
            yield return $"{Menge(Ereignisse.Summe(_vorkommen.Select(v => v.Anzahl)), "Ereignis", "Ereignisse")} auf {_vorkommen.Select(v => v.System).Distinct().Count()} von {_systeme.Length} {Woertern}{wann}."
                + (benutzer > 0 ? $" Je {Wort} und Programm {(Ereignisverlauf.Spanne(_systeme) is not null ? $"{(benutzer == 1 ? "war" : "waren")} an einem Abend bis zu {benutzer}" : benutzer == 1 ? "war 1" : $"waren bis zu {benutzer}")} Benutzer betroffen." : "");
        }

        private IEnumerable<string> WasGenau()
        {
            var gruppen = _vorkommen.GroupBy(v => (Programm: v.Programm.ToUpperInvariant(), Modul: v.Modul.ToUpperInvariant(), v.Code, v.Grund, v.Name, v.ProgrammVersion, v.ModulVersion))
                .Select(g => (Erstes: g.First(), Anzahl: Ereignisse.Summe(g.Select(v => v.Anzahl)))).OrderByDescending(g => g.Anzahl).ThenBy(g => g.Erstes.Programm, StringComparer.Ordinal).ToArray();
            var rest = gruppen.Length > Gruppen ? gruppen[(Gruppen - 1)..] : [];
            foreach (var (v, anzahl) in gruppen.Take(gruppen.Length - rest.Length))
            {
                var modul = schutz.Nimm(v.Modul, Namensart.Modul);
                string[] teile = [Programm(v.Programm) + Mit("Version", Version(v.ProgrammVersion)), modul.Length > 0 ? $"Modul {modul}{Mit("Version", Version(v.ModulVersion))}" : "",
                    Code(v.Code) is { Length: > 0 } c ? $"Code {c}" : "", Gruende.Contains(v.Grund) ? $"Grund {v.Grund}" : "", Beiname(v.Name)];
                if (teile.Where(t => t.Length > 0).ToArray() is { Length: > 0 } da) yield return $"{anzahl}-mal: {string.Join(", ", da)}.";
            }
            if (rest.Length > 0) yield return $"{Menge(Ereignisse.Summe(rest.Select(g => g.Anzahl)), "Ereignis", "Ereignisse")} mit {rest.Length} weiteren Kombinationen von Programm, Modul und Code.";
        }

        private IEnumerable<string> JeSystem()
        {
            var je = _vorkommen.GroupBy(v => v.System).Select(g => (System: g.Key, Anzahl: Ereignisse.Summe(g.Select(v => v.Anzahl)), Zeiten: g.SelectMany(v => v.Zeitpunkte).OrderDescending().Take(HoechstensZeitpunkte).ToArray()))
                .OrderByDescending(s => s.Anzahl).ThenBy(s => s.System, StringComparer.Ordinal).ToArray();
            var rest = je.Length > Systeme ? je[(Systeme - 1)..] : [];
            foreach (var (system, anzahl, zeiten) in je.Take(je.Length - rest.Length))
                yield return $"{System(system)}: {Menge(anzahl, "Ereignis", "Ereignisse")}{(zeiten.Length == 0 ? "" : $", {(zeiten.Length < anzahl ? "zuletzt " : "")}am {string.Join(", ", zeiten.Select(Zeit))}")}.";
            if (rest.Length > 0) yield return $"{rest.Length} weitere {Wort} mit zusammen {Menge(Ereignisse.Summe(rest.Select(s => s.Anzahl)), "Ereignis", "Ereignissen")}.";
        }

        private IEnumerable<string> Vergleich()
        {
            var betroffen = _vorkommen.Select(v => v.System).ToHashSet();
            // Nur wo das Ereignis gelesen ist, sagt sein Fehlen etwas
            string[] ohne = [.. befund.Einzeln.Where(e => e.Status == Status.Erfuellt && !betroffen.Contains(e.System)).Select(e => e.System)];
            if (ohne.Length > 0) yield return $"Keine solchen Ereignisse auf {Liste(ohne)}.";
            if (befund.Eingrenzung is { } bild)
            {
                foreach (var v in bild.Verdaechtige.Take(2)) foreach (var satz in Addin(v)) yield return satz;
                foreach (var (mit, wort) in new[] { (true, "mit"), (false, "ohne") })
                {
                    var addins = _systeme.Where(s => betroffen.Contains(s.System) == mit && (mit || ohne.Contains(s.System))).SelectMany(Geladene).Distinct(Egal).Order(StringComparer.OrdinalIgnoreCase).Take(HoechstensNamen).Select(a => schutz.Nimm(a, Namensart.Addin)).ToArray();
                    if (addins.Length > 0) yield return $"Add-ins in Outlook auf Workern {wort} Abstürze{(mit ? "n" : "")}: {string.Join(", ", addins)}.";
                }
            }
            foreach (var g in _systeme.Where(s => betroffen.Contains(s.System) || ohne.Contains(s.System)).GroupBy(s => (Office: Version(Aus(s, "Office", "VersionToReport")), Windows: Version(Aus(s, "Windows", "Build"))))
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Office, StringComparer.Ordinal).ThenBy(g => g.Key.Windows, StringComparer.Ordinal))
            {
                string[] teile = [.. new[] { ("Office", g.Key.Office), ("Windows", g.Key.Windows) }.Where(t => t.Item2.Length > 0).Select(t => $"{t.Item1} {t.Item2}")];
                if (teile.Length > 0) yield return $"{string.Join(", ", teile)} auf {Liste([.. g.Select(s => s.System)])}.";
            }
        }

        private IEnumerable<string> Addin(Verdacht v)
        {
            var name = string.Join(", ", v.Name.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(n => schutz.Nimm(n, Namensart.Addin)));
            var version = Version(v.Version);
            if (v.Datei.Length > 0) yield return $"{schutz.Nimm(v.Datei, Namensart.Modul)} gehört zu {name}{Mit("Version", version)}.";
            if (version.Length == 0 || v.Hersteller.Length == 0) yield break;
            foreach (var g in _systeme.SelectMany(s => Ereignisse.Liste(s.Daten.GetValueOrDefault("version"), "Programme")
                    .Where(p => Ereignisse.Text(p, "Version") == v.Version && Egal.Equals(Ereignisse.Text(p, "Hersteller"), v.Hersteller))
                    .Select(p => (s.System, Am: DateOnly.TryParseExact(Ereignisse.Text(p, "InstalliertAm"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var am) ? am : (DateOnly?)null)))
                .Where(x => x.Am is not null).GroupBy(x => x.Am!.Value).OrderByDescending(g => g.Key).Take(2))
                yield return $"{name}, Version {version}, installiert am {Tag(g.Key)} auf {Liste([.. g.Select(x => x.System).Distinct()])}.";
        }

        private static IEnumerable<string> Geladene(SystemDaten s) => !s.Daten.TryGetValue(Ereignisse.Bereich, out var d) ? []
            : Ereignisse.Liste(d, "Gruppen").Where(g => Egal.Equals(Ereignisse.Text(g, "Quelle"), Outlook) && Ereignisse.Zahl(g, "Id") == 45)
                .Select(g => Ereignisse.Text(g, "Name") is { Length: > 0 } n ? n : Ereignisse.Text(g, "Programm")).Where(n => n.Length > 0);

        private static string Aus(SystemDaten s, string teil, string feld) => s.Daten.TryGetValue("version", out var v) && Ereignisse.Feld(v, teil) is { } b ? Ereignisse.Text(b, feld) : "";

        private IEnumerable<string> Muster()
        {
            var auffaellig = (befund.Auffaellig ?? []).Where(a => a.Muster is { Count: > 0 }).ToArray();
            foreach (var a in auffaellig)
                foreach (var m in a.Muster!)
                {
                    var wer = Programm(a.Programm) is { Length: > 0 } p ? p + ": " : "";
                    yield return wer + m.Art switch
                    {
                        Musterart.Richtlinien => $"In {m.Treffer} von {m.Vergleichbar} Fällen höchstens 2 Minuten nach einer Aktualisierung der Gruppenrichtlinien.",
                        Musterart.Abstand => $"Der Abstand zwischen den Ereignissen beträgt meist rund {m.Minuten} Minuten.",
                        Musterart.Start => $"In {m.Treffer} von {m.Vergleichbar} Fällen höchstens 5 Minuten nach dem Start des Systems.",
                        Musterart.Benutzer => "Jedes Ereignis betraf einen anderen Benutzer.",
                        _ => "Alle gelesenen Worker sind ähnlich oft betroffen.",
                    };
                }
        }

        private IEnumerable<string> KurzDavor()
        {
            var eindeutig = _systeme.ToDictionary(s => s.System, Ereignisse.Eindeutig);
            var zeiten = _vorkommen.Where(v => eindeutig.ContainsKey(v.System)).SelectMany(v => v.Zeitpunkte.Where(eindeutig[v.System]).Select(z => (v.System, Zeit: z))).Distinct().ToLookup(x => x.System, x => x.Zeit);
            return quelle.Satz.Regeln.Where(r => r.Ereignis is { } e && r.NurServer == _server && !e.Ereignisse.Intersect(befund.Regel.Ereignis!.Ereignisse).Any())
                // «Nicht neben» verhindert doppelte Befunde. Hier zählt das Ereignis gerade dann, wenn das andere folgt.
                .Select(r =>
                {
                    var punkte = Ereignisse.Punkte(r with { Ereignis = r.Ereignis! with { NichtNeben = null } }, quelle.Satz.Ausnahmen, _systeme).Where(p => zeiten.Contains(p.System) && eindeutig[p.System](p.Zeit)).ToArray();
                    static bool Kurz(Ereignispunkt p, DateTime z) => p.Zeit <= z && z - p.Zeit <= Davor;
                    var je = punkte.GroupBy(p => p.System).Select(g => (System: g.Key, Treffer: zeiten[g.Key].Count(z => g.Any(p => Kurz(p, z))))).Where(x => x.Treffer >= MindestensDavor)
                        .OrderByDescending(x => x.Treffer).ThenBy(x => x.System, StringComparer.Ordinal).ToArray();
                    var welche = punkte.Where(p => zeiten[p.System].Any(z => Kurz(p, z))).Select(p => $"{p.Ereignis.Quelle} {p.Ereignis.Id}").Distinct().Order(StringComparer.Ordinal);
                    return (Regel: r, Je: je, Welche: string.Join(", ", welche));
                })
                .Where(x => x.Je.Length > 0).OrderByDescending(x => x.Je.Sum(j => j.Treffer)).ThenBy(x => x.Regel.Id, StringComparer.Ordinal)
                .Select(x => $"Höchstens 10 Minuten davor trat {string.Join(", ", x.Je.Take(HoechstensNamen).Select(j => $"{j.Treffer}-mal auf {System(j.System)}"))} auf: {x.Regel.Titel} ({x.Welche}). Die 10 Minuten sind ein Erfahrungswert.");
        }

        private IEnumerable<string> Reichweite()
        {
            var je = Ereignisse.Lesestand(befund.Regel.Ereignis!, _systeme).Systeme.Where(z => z.TageGelesen is not null).GroupBy(z => (int)z.TageGelesen!.Value).OrderByDescending(g => g.Key).ToArray();
            if (je.Length == 0) yield break;
            var genannt = 0;
            List<string> teile = [];
            foreach (var g in je)
            {
                if (genannt + g.Count() > HoechstensNamen && genannt > 0) { teile.Add($"{je.Sum(x => x.Count()) - genannt} weitere {Wort} zwischen {je[^1].Key} und {Menge(g.Key, "Tag", "Tagen")}"); break; }
                teile.Add($"{(g.Key == 0 ? "weniger als 1 Tag" : Menge(g.Key, "Tag", "Tage"))} auf {Liste([.. g.Select(z => z.System)])}");
                genannt += g.Count();
            }
            yield return $"Protokolle: {string.Join("; ", teile)}{(Ereignisverlauf.Spanne(_systeme) is { } abende ? $", zusammengezählt {abende.Text}. Dazwischen können Stunden fehlen" : "")}.";
        }
    }
}
