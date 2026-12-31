using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AssessmentAssistent.Ki;

public enum Namensart { Programm, Modul, Addin, Dienst, Richtlinie, Worker, Server }

/// <param name="Freigebbar">Der Berater darf den echten Namen für diese Analyse freigeben.</param>
/// <param name="Freigegeben">Der echte Name wird übertragen.</param>
public sealed record Ersatz(string Name, string Ersatzname, Namensart Art, bool Freigebbar, bool Freigegeben);

public sealed record Systemname(string Name, bool Worker);
public sealed record Programmname(string Name, Namensart Art);

/// <summary>Ersetzt Namen, bevor ein Text das Haus verlässt. Im Zweifel ersetzt sie zu viel. Reine Logik.</summary>
/// <param name="bisher">Zuordnung einer früheren Übertragung derselben Analyse.</param>
/// <param name="domaenen">Gelesene Domänen, etwa «firma.local».</param>
/// <param name="programme">Alles aus der Akte, was in einer Frage vorkommen könnte.</param>
public sealed partial class Namensschutz(string kunde, IReadOnlyList<Systemname> systeme, IReadOnlyDictionary<string, string> bekannte, IReadOnlySet<string> freigegeben, IReadOnlyList<Ersatz>? bisher = null,
    IReadOnlyList<string>? domaenen = null, IReadOnlyList<Programmname>? programme = null)
{
    public const string Entfernt = "[entfernt]";
    private const int Kurz = Quellenpruefung.Kurz;
    /// <summary>So heissen viele Dateien, und so steht es auch in einer gewöhnlichen Frage. Mit Endung wird trotzdem ersetzt.</summary>
    private static readonly HashSet<string> Alltag = [.. "update updater setup agent client service server launcher installer helper host start print system dienst programm worker office windows".Split(' ').Select(Gleichen)];

    /// <summary>Ihre Produkte verraten keinen Kunden, auch wenn sie nicht in der Liste stehen.</summary>
    private static readonly string[] Hersteller = ["Microsoft ", "Citrix ", "Windows "];

    private static readonly StringComparer Egal = StringComparer.OrdinalIgnoreCase;
    private readonly List<Ersatz> _zuordnung = [.. bisher ?? []];
    private readonly HashSet<string> _bekannt = bekannte.Keys.ToHashSet(Egal), _frei = freigegeben.ToHashSet(Egal);
    private readonly string[] _systemnamen = [.. systeme.Select(s => s.Name)];
    // Auch der Name eines Systems kann seine Domäne tragen
    private readonly string[] _domaenen = [.. (domaenen ?? []).Concat(systeme.Where(s => s.Name.Contains('.')).Select(s => s.Name[(s.Name.IndexOf('.') + 1)..])).Distinct(Egal)];

    /// <summary>In der Reihenfolge des ersten Auftretens.</summary>
    public IReadOnlyList<Ersatz> Zuordnung => _zuordnung;

    /// <summary>Der Name, der übertragen wird: aus der Liste, freigegeben oder ersetzt.</summary>
    public string Nimm(string name, Namensart art)
    {
        name = name.Trim();
        if (name.Length == 0) return "";
        var system = art is Namensart.Worker or Namensart.Server;
        if (system) name = _systemnamen.FirstOrDefault(s => Egal.Equals(s, name)) ?? _systemnamen.FirstOrDefault(s => Egal.Equals(Rechnername(s), Rechnername(name))) ?? name;
        // Eine Richtlinie kann heissen wie ein Programm, freigeben lässt sie sich trotzdem nicht.
        var da = _zuordnung.FirstOrDefault(e => Egal.Equals(e.Name, name) && (e.Art == Namensart.Richtlinie) == (art == Namensart.Richtlinie));
        if (da is null)
        {
            var urteil = system || art == Namensart.Richtlinie ? Quellenurteil.Gesperrt : Urteil(name);
            if (urteil == Quellenurteil.Bekannt) return bekannte.TryGetValue(name, out var liste) ? liste : name;
            var frei = urteil == Quellenurteil.Bestaetigen;
            da = new(name, $"{Wort(art)} {(system ? $"{Anzahl(art) + 1}" : Buchstaben(Anzahl(art)))}", art, frei, frei && _frei.Contains(name));
            _zuordnung.Add(da);
        }
        return da.Freigegeben ? da.Name : da.Ersatzname;
    }

    private Quellenurteil Urteil(string name) => Quellenpruefung.Pruefe(name, kunde, _systemnamen, _bekannt, _domaenen);

    /// <summary>Nimmt aus freiem Text alles heraus, was die App erkennt. Namen von Personen erkennt sie nicht, deshalb braucht es die Vorschau.</summary>
    public string Frage(string text)
    {
        // Ein zerlegter Umlaut oder ein unsichtbares Zeichen würde einen Namen mitten durchschneiden
        text = string.Concat(text.Normalize(NormalizationForm.FormC).Where(c => char.GetUnicodeCategory(c) != UnicodeCategory.Format));
        List<(string Text, bool Fertig)> teile = [(text, false)];
        void Ersetze(Func<string, List<(string, bool)>> wie) => teile = [.. teile.SelectMany(t => t.Fertig ? [t] : wie(t.Text))];
        Ersetze(t => Entferne(Adressen(), t));
        Ersetze(Namen);
        Ersetze(t => Entferne(Domaenen(), t));
        return string.Concat(teile.Select(t => t.Text));
    }

    /// <summary>Setzt in einer Antwort die echten Namen wieder ein.</summary>
    public static string Zurueck(string text, IReadOnlyList<Ersatz> zuordnung)
    {
        var namen = zuordnung.Where(e => !e.Freigegeben).ToDictionary(e => e.Ersatzname, e => e.Name);
        if (namen.Count == 0) return text;
        // Ein freigegebener Name kann wie ein Ersatzname beginnen: «Programm A-Trust.exe» ist nicht «Programm A».
        var frei = zuordnung.Where(e => e.Freigegeben).Select(e => $"(?:{Wort(e.Art)} )?{Regex.Escape(e.Name)}");
        var muster = string.Join('|', frei.Concat(namen.Keys.Select(Regex.Escape)).OrderByDescending(n => n.Length));
        return Regex.Replace(text, $@"(?<!\w)(?:{muster})(?!\w|[-–]\d)", t => namen.GetValueOrDefault(t.Value, t.Value), RegexOptions.CultureInvariant);
    }

    /// <summary>Ob eine gespeicherte Zuordnung von hier stammen kann. Akten kommen auch von anderen Geräten.</summary>
    public static bool Stimmig(Ersatz? e) => e is not null && e.Name.Length > 0 && Ersatzmuster().IsMatch(e.Ersatzname) && (e.Freigebbar || !e.Freigegeben)
        && !(e.Freigebbar && e.Art is Namensart.Worker or Namensart.Server or Namensart.Richtlinie);

    [GeneratedRegex(@"^(?:(?:Programm|Modul|Add-in|Dienst|Richtlinie) [A-Z]{1,4}|(?:Worker|Server) \d{1,6})\z")]
    private static partial Regex Ersatzmuster();

    private static string Rechnername(string name) => name.Split('.')[0];
    private int Anzahl(Namensart art) => _zuordnung.Count(e => e.Art == art);
    private static string Wort(Namensart art) => art == Namensart.Addin ? "Add-in" : art.ToString();

    /// <summary>0 ist A, 25 ist Z, 26 ist AA.</summary>
    private static string Buchstaben(int nr) => nr < 26 ? ((char)('A' + nr)).ToString() : Buchstaben(nr / 26 - 1) + (char)('A' + nr % 26);

    // ---------- Freier Text ----------

    private static List<(string, bool)> Entferne(Regex was, string text)
    {
        List<(string, bool)> teile = [];
        var ab = 0;
        foreach (Match m in was.Matches(text))
        {
            teile.Add((text[ab..m.Index], false));
            teile.Add((Entfernt, true));
            ab = m.Index + m.Length;
        }
        teile.Add((text[ab..], false));
        return teile;
    }

    /// <summary>Vergleicht Wort für Wort ohne Satzzeichen, Umlaute und Grossschreibung. So hilft es nicht, einen Namen anders zu schreiben.</summary>
    private List<(string, bool)> Namen(string text)
    {
        (string Wort, int Ab, int Bis)[] woerter = [.. Wortmuster().Matches(text).Select(m => (Gleichen(m.Value), m.Index, m.Index + m.Length))];
        (string Name, Func<string> Ersatz, bool System, bool NurGanz)[] gesucht =
        [
            .. systeme.SelectMany(s => new[] { s.Name, Rechnername(s.Name) }.Distinct().Select(n => (Gleichen(n), (Func<string>)(() => Nimm(s.Name, s.Worker ? Namensart.Worker : Namensart.Server)), true, false))),
            .. _zuordnung.Where(e => !e.Freigegeben && e.Art is not (Namensart.Worker or Namensart.Server)).ToArray()
                .SelectMany(e => new[] { e.Name, Path.GetFileNameWithoutExtension(e.Name) }.Distinct().Select(n => (Gleichen(n), (Func<string>)(() => e.Ersatzname), false, false))),
            .. (programme ?? []).Where(p => p.Name.Trim().Length > 1 && !_zuordnung.Any(e => Egal.Equals(e.Name, p.Name.Trim())) && Fremd(p.Name.Trim()))
                .SelectMany(p => new[] { p.Name, Path.GetFileNameWithoutExtension(p.Name), Nachspann().Replace(p.Name, "") }.Select(Gleichen).Distinct().Where(n => n.Length >= Kurz && !Alltag.Contains(n))
                    .Select(n => (n, (Func<string>)(() => Nimm(p.Name, p.Art)), false, true))),
        ];
        gesucht = [.. gesucht.Where(g => g.Name.Length > 0).OrderByDescending(g => g.Name.Length)];
        var ausKunde = Quellenpruefung.Kennwoerter(kunde, _domaenen);

        List<(string, bool)> teile = [];
        var ab = 0;
        for (var i = 0; i < woerter.Length; i++)
        {
            if (Finde(i) is not { } fund) continue;
            var ende = woerter[fund.Letztes].Bis;
            // Der Name der Domäne geht nie mit, und hinter «KUNDE/» steht ein Benutzer
            ende += (fund.System ? Zusatz() : fund.Ersatz == Entfernt ? Benutzerteil() : null)?.Match(text, ende) is { Success: true } z ? z.Length : 0;
            teile.Add((text[ab..woerter[i].Ab], false));
            teile.Add((fund.Ersatz, true));
            ab = ende;
            while (i + 1 < woerter.Length && woerter[i + 1].Ab < ende) i++;
        }
        teile.Add((text[ab..], false));
        return teile;

        (string Ersatz, int Letztes, bool System)? Finde(int i)
        {
            (string, int, bool)? enthaelt = null;
            foreach (var g in gesucht)
            {
                var zusammen = "";
                for (var j = i; j < woerter.Length && zusammen.Length < g.Name.Length; j++)
                {
                    zusammen += woerter[j].Wort;
                    if (zusammen == g.Name) return (g.Ersatz(), j, g.System);
                    if (!g.NurGanz && g.Name.Length >= Kurz && zusammen.StartsWith(g.Name, StringComparison.Ordinal)) enthaelt ??= (Entfernt, j, g.System);
                }
                if (!g.NurGanz && g.Name.Length >= Kurz && woerter[i].Wort.Contains(g.Name, StringComparison.Ordinal)) enthaelt ??= (Entfernt, i, g.System);
            }
            return enthaelt ?? (ausKunde.Any(k => k.Length < Kurz - 1 ? woerter[i].Wort == k : k.Length < Kurz ? woerter[i].Wort.StartsWith(k, StringComparison.Ordinal) : woerter[i].Wort.Contains(k, StringComparison.Ordinal)) ? (Entfernt, i, false) : null);
        }
    }

    private bool Fremd(string name) => Urteil(name) switch { Quellenurteil.Bekannt => false, Quellenurteil.Gesperrt => true, _ => !Hersteller.Any(h => name.StartsWith(h, StringComparison.OrdinalIgnoreCase)) };

    private static string Gleichen(string text) => string.Concat(Quellenpruefung.Woerter(text));

    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+")]
    private static partial Regex Wortmuster();

    /// <summary>Version und Zusatz eines installierten Programms: «Beispiel Viewer 7.2 (x64)» heisst in einer Frage «Beispiel Viewer».</summary>
    [GeneratedRegex(@"(?:\s+(?:v?\d[\d.]*|\([^)]*\)|-\s.*))+\s*$")]
    private static partial Regex Nachspann();

    [GeneratedRegex(@"\G(?:\.[\p{L}\p{N}-]+)+")]
    private static partial Regex Zusatz();

    [GeneratedRegex(@"\G(?:[./][\p{L}\p{N}_-]+)+")]
    private static partial Regex Benutzerteil();

    /// <summary>
    /// Link, Pfad auch mit Leerzeichen, E-Mail, «Domäne\Benutzer», IPv4, IPv6, MAC.
    /// Ein Leerzeichen gehört zum Pfad, wenn danach noch ein Trennzeichen oder eine Dateiendung kommt.
    /// </summary>
    [GeneratedRegex("""
        \b[a-z][a-z0-9+.-]{1,9}://\S+
        |(?:\b[a-z]:[\\/]|\\\\|(?<![:\w])//)(?:[^\\/\s,;:()"«»]+(?:[ ][^\\/\s,;:()"«»]+){0,4}[\\/])*(?:[^\\/\s,;:()"«»]*\.\w{1,5}(?!\S)|[^\\/\s,;:()"«»]+(?:[ ][^\\/\s,;:()"«»]+){0,5}?\.\w{2,5}(?!\w)|[^\s,;()"«»]*)
        |[^\s,;<>()]+@[^\s,;<>()]*
        |[^\s,;()]*\\\S*
        |(?<![\d.])(?:(?:25[0-5]|2[0-4]\d|[01]?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|[01]?\d?\d)(?![\d.]\d|\d)(?:/\d+)?
        |(?<![\w:-])(?:[0-9a-f]{2}[-:]){5}[0-9a-f]{2}(?![\w:-])
        |(?<![\w:])(?:[0-9a-f]{0,4}:){2,7}(?<=::|(?:[0-9a-f]{1,4}:){4})(?:[0-9a-f]{0,4}:?)*(?:%\w+)?
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Adressen();

    /// <summary>Was wie der Name einer Domäne aussieht: «wort.wort», ausser bei Programmdateien und .NET.</summary>
    [GeneratedRegex(@"(?<![\w.-])(?!(?:asp|ado|vb)\.net\b)(?:[\w-]+\.)+(?!(?:exe|dll|sys|msi|msix|ocx|cpl|drv|dmp|evtx|etl|log|ini|xml|config|admx|adml|ps1|cmd|bat)(?![\w-]))\p{L}[\w-]+(?![\w-]|\.\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Domaenen();
}
