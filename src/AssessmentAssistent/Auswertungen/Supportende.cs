using System.Globalization;
using System.Text.RegularExpressions;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

public sealed record Supportzeile(string Produkt, IReadOnlyList<string> Worker, Termin Termin, Frist Frist, int Tage)
{
    public string Stand => Fristen.Text(Tage, Termin.Tag is null);
}

/// <param name="OhneTermin">Bekannte Produkte, zu denen es keinen belegten Termin gibt.</param>
/// <param name="Aelter">Windows und Programme ohne eigenen Termin, die älter sind als eine Version mit belegtem Termin. Vermutlich ohne Support, darum auffällig statt neutral.</param>
public sealed record Supportbild(IReadOnlyList<Supportzeile> Zeilen, IReadOnlyList<string> OhneTermin, IReadOnlyList<Wert> Aelter);

public static class Supportende
{
    public static Supportbild Berechne(IReadOnlyList<SystemDaten> worker, Listen listen, Grenzwerte grenzwerte, DateOnly stichtag)
    {
        var (treffer, ohne) = (new List<(Termin Termin, string Worker)>(), new SortedSet<string>(StringComparer.OrdinalIgnoreCase));
        var aelter = new List<(string, string)>();
        int AeltesterBuild(bool server) => listen.Termine.Where(t => t.WindowsBuild is not null && t.Server == server).Select(t => Zahl(t.WindowsBuild!)).DefaultIfEmpty(0).Min();
        int NeusteMitTermin(string programm) => listen.Termine.Where(t => t.VersionBeginnt is not null && Passt(t.Programm!, programm)).Select(t => Hauptversion(t.VersionBeginnt!)).DefaultIfEmpty(0).Max();
        foreach (var w in worker)
        {
            if (w.Bereich("version") is not { } version) continue;
            var (fenster, build) = (version.Feld("Windows"), w.Build());
            var (name, server) = (fenster.Feld("ProductName").Text(), fenster.Feld("InstallationType").Text().StartsWith("Server", StringComparison.Ordinal));

            if (build.Length > 0)
            {
                // Pro und LTSC tragen denselben Build wie Enterprise, haben aber andere Termine.
                var langzeit = name.Contains("LTSC", StringComparison.OrdinalIgnoreCase) || name.Contains("LTSB", StringComparison.OrdinalIgnoreCase);
                var belegt = !langzeit && (server || name.Contains("Enterprise", StringComparison.OrdinalIgnoreCase) || name.Contains("Education", StringComparison.OrdinalIgnoreCase));
                if (belegt && listen.Termine.FirstOrDefault(t => t.WindowsBuild == build && t.Server == server) is { } t) treffer.Add((t, w.System));
                else if (!langzeit && Zahl(build) is > 0 and var n && n < AeltesterBuild(server)) aelter.Add(($"{(name.Length > 0 ? name : "Windows")}, Build {build}", w.System));
                else ohne.Add($"{(name.Length > 0 ? name : "Windows")}, Build {build}");
            }
            if (server && version.Feld("Office").Feld("ProductReleaseIds").Texte().Any(p => p.StartsWith("O365", StringComparison.OrdinalIgnoreCase))
                && listen.Termine.FirstOrDefault(t => t.OfficeAufBuild == build) is { } office) treffer.Add((office, w.System));

            foreach (var p in version.Feld("Programme").Liste())
            {
                var (programm, stand) = (p.Text("Name"), p.Text("Version"));
                if (listen.Termine.FirstOrDefault(t => t.Programm is { } m && Passt(m, programm) && stand.StartsWith(t.VersionBeginnt ?? "", StringComparison.Ordinal)) is { } t) treffer.Add((t, w.System));
                else if (listen.OhneTermin.FirstOrDefault(f => Passt(f.Programm, programm)) is { } f)
                {
                    var anzeige = $"{f.Name} {stand}".Trim();
                    if (Hauptversion(stand) is > 0 and var n && n < NeusteMitTermin(programm)) aelter.Add((anzeige, w.System));
                    else ohne.Add(anzeige);
                }
            }
        }
        return new([.. treffer.GroupBy(t => t.Termin).Select(g =>
        {
            var (frist, tage) = g.Key.Letzter.Bis(stichtag, grenzwerte.SupportTage);
            return new Supportzeile(g.Key.Produkt, [.. g.Select(t => t.Worker).Distinct().Order(StringComparer.Ordinal)], g.Key, frist, tage);
        }).OrderBy(z => z.Tage).ThenBy(z => z.Produkt, StringComparer.Ordinal)], [.. ohne], aelter.Gruppiert());
    }

    private static int Zahl(string build) => int.TryParse(build, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;

    private static int Hauptversion(string version) => Zahl(version.Split('.')[0]);

    private static bool Passt(string muster, string name) =>
        Regex.IsMatch(name, "^" + Regex.Escape(muster).Replace(@"\*", ".*", StringComparison.Ordinal) + @"\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
}
