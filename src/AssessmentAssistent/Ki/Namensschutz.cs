using System.Text.RegularExpressions;

namespace AssessmentAssistent.Ki;

public enum Namensart { Programm, Modul, Addin, Dienst, Richtlinie, Worker, Server }

/// <param name="Freigebbar">Der Berater darf den echten Namen für diese Analyse freigeben.</param>
/// <param name="Freigegeben">Der echte Name wird übertragen.</param>
public sealed record Ersatz(string Name, string Ersatzname, Namensart Art, bool Freigebbar, bool Freigegeben);

public sealed record Systemname(string Name, bool Worker);

/// <summary>Ersetzt Namen, bevor ein Text das Haus verlässt. Im Zweifel ersetzt sie zu viel. Reine Logik.</summary>
/// <param name="bisher">Zuordnung einer früheren Übertragung derselben Analyse.</param>
public sealed partial class Namensschutz(string kunde, IReadOnlyList<Systemname> systeme, IReadOnlyDictionary<string, string> bekannte, IReadOnlySet<string> freigegeben, IReadOnlyList<Ersatz>? bisher = null)
{
    public const string Entfernt = "[entfernt]";
    private const int Kurz = 4; // Ein kürzerer Name steckt zufällig in vielen Wörtern und zählt nur als ganzes Wort

    private static readonly StringComparer Egal = StringComparer.OrdinalIgnoreCase;
    private readonly List<Ersatz> _zuordnung = [.. bisher ?? []];
    private readonly HashSet<string> _bekannt = bekannte.Keys.ToHashSet(Egal), _frei = freigegeben.ToHashSet(Egal);
    private readonly string[] _systemnamen = [.. systeme.Select(s => s.Name)];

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
            var urteil = system || art == Namensart.Richtlinie ? Quellenurteil.Gesperrt : Quellenpruefung.Pruefe(name, kunde, _systemnamen, _bekannt);
            if (urteil == Quellenurteil.Bekannt) return bekannte.TryGetValue(name, out var liste) ? liste : name;
            var frei = urteil == Quellenurteil.Bestaetigen;
            da = new(name, $"{Wort(art)} {(system ? $"{Anzahl(art) + 1}" : Buchstaben(Anzahl(art)))}", art, frei, frei && _frei.Contains(name));
            _zuordnung.Add(da);
        }
        return da.Freigegeben ? da.Name : da.Ersatzname;
    }

    /// <summary>Nimmt aus freiem Text alles heraus, was die App erkennt. Namen von Personen erkennt sie nicht, deshalb braucht es die Vorschau.</summary>
    public string Frage(string text)
    {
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
        return namen.Count == 0 ? text
            : Regex.Replace(text, $@"(?<!\w)(?:{string.Join('|', namen.Keys.OrderByDescending(n => n.Length).Select(Regex.Escape))})(?!\w)", t => namen[t.Value], RegexOptions.CultureInvariant);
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
        (string Name, Func<string> Ersatz, bool System)[] gesucht =
        [
            .. systeme.SelectMany(s => new[] { s.Name, Rechnername(s.Name) }.Distinct().Select(n => (Gleichen(n), (Func<string>)(() => Nimm(s.Name, s.Worker ? Namensart.Worker : Namensart.Server)), true))),
            .. _zuordnung.Where(e => !e.Freigegeben && e.Art is not (Namensart.Worker or Namensart.Server)).ToArray()
                .SelectMany(e => new[] { e.Name, Path.GetFileNameWithoutExtension(e.Name) }.Distinct().Select(n => (Gleichen(n), (Func<string>)(() => e.Ersatzname), false))),
        ];
        gesucht = [.. gesucht.Where(g => g.Name.Length > 0).OrderByDescending(g => g.Name.Length)];
        string[] ausKunde = [.. Quellenpruefung.Woerter(kunde).Where(w => !Quellenpruefung.Rechtsformen.Contains(w)).Select(Gleichen).Where(w => w.Length > 0)];

        List<(string, bool)> teile = [];
        var ab = 0;
        for (var i = 0; i < woerter.Length; i++)
        {
            if (Finde(i) is not { } fund) continue;
            var ende = woerter[fund.Letztes].Bis;
            if (fund.System) ende += Zusatz().Match(text, ende) is { Success: true } z ? z.Length : 0; // Der Name der Domäne geht nie mit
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
                    if (g.Name.Length >= Kurz && zusammen.StartsWith(g.Name, StringComparison.Ordinal)) enthaelt ??= (Entfernt, j, g.System);
                }
                if (g.Name.Length >= Kurz && woerter[i].Wort.Contains(g.Name, StringComparison.Ordinal)) enthaelt ??= (Entfernt, i, g.System);
            }
            return enthaelt ?? (ausKunde.Any(k => k.Length < Kurz ? woerter[i].Wort == k : woerter[i].Wort.Contains(k, StringComparison.Ordinal)) ? (Entfernt, i, false) : null);
        }
    }

    /// <summary>«Müller», «Mueller» und «Muller» sind dasselbe.</summary>
    private static string Gleichen(string text) => string.Concat(Quellenpruefung.Woerter(text)).Replace("ae", "a").Replace("oe", "o").Replace("ue", "u");

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Wortmuster();

    [GeneratedRegex(@"\G(?:\.[\p{L}\p{N}-]+)+")]
    private static partial Regex Zusatz();

    /// <summary>E-Mail, Link, Pfad oder «Domäne\Benutzer», IPv4, IPv6.</summary>
    [GeneratedRegex(@"[^\s,;<>()]+@[^\s,;<>()]+|\b[a-z]{2,6}://\S+|[^\s,;()]*\\\S*|(?<![\d.])(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)(?![\d.]\d|\d)(?:/\d+)?|(?<![\w:])(?:[0-9a-f]{0,4}:){2,7}(?<=::|(?:[0-9a-f]{1,4}:){4})(?:[0-9a-f]{0,4}:?)*(?:%\w+)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Adressen();

    /// <summary>Was wie der Name einer Domäne aussieht.</summary>
    [GeneratedRegex(@"(?<![\w.-])(?:[\w-]+\.)+(?:local|lan|intern|internal|corp|home|test|example|ch|li|de|at|com|org|eu)(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Domaenen();
}
