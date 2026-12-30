using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Sicherheit;

/// <summary>
/// Baut die tägliche Liste aus dem CVE-Verzeichnis, dem Verzeichnis ausgenutzter Lücken der CISA und den Versionen von winget.
/// Läuft nur bei GitHub, siehe .github/workflows/sicherheitsliste.yml. Was nicht lesbar ist, zählt er als offen und verschweigt es nie.
/// </summary>
public static partial class Listenbau
{
    private const int Monate = 24;
    private const string Aufruf = "sicherheitsliste <Ordner CVE-Verzeichnis> <Datei CISA> <Datei winget> <alte Liste oder -> <Ziel>";

    // Wortlaut nach https://www.cve.org/legal/termsofuse. Er gehört zu jeder Kopie.
    internal const string Lizenz = "CVE Usage: MITRE hereby grants you a perpetual, worldwide, non-exclusive, no-charge, royalty-free, irrevocable copyright license to reproduce, prepare derivative works of, publicly display, publicly perform, sublicense, and distribute Common Vulnerabilities and Exposures (CVE®). Any copy you make for such purposes is authorized provided that you reproduce MITRE's copyright designation and this license in any such copy. "
        + "DISCLAIMERS: ALL DOCUMENTS AND THE INFORMATION CONTAINED THEREIN PROVIDED BY MITRE ARE PROVIDED ON AN \"AS IS\" BASIS AND THE CONTRIBUTOR, THE ORGANIZATION HE/SHE REPRESENTS OR IS SPONSORED BY (IF ANY), THE MITRE CORPORATION, ITS BOARD OF TRUSTEES, OFFICERS, AGENTS, AND EMPLOYEES, DISCLAIM ALL WARRANTIES, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO ANY WARRANTY THAT THE USE OF THE INFORMATION THEREIN WILL NOT INFRINGE ANY RIGHTS OR ANY IMPLIED WARRANTIES OF MERCHANTABILITY OR FITNESS FOR A PARTICULAR PURPOSE.";

    public static int Ausfuehren(string[] args, string listenordner, TextWriter aus, DateTime jetzt)
    {
        if (args is not [_, var cve, var cisa, var winget, var alt, var ziel])
        {
            aus.WriteLine($"Aufruf: {Aufruf}");
            return 1;
        }
        try
        {
            var produkte = Produkte.Laden(listenordner);
            var hand = Handliste.Laden(listenordner, produkte);
            var (ausgenutzt, neuste) = (LiesCisa(cisa), LiesWinget(winget));
            var ab = DateOnly.FromDateTime(jetzt).AddMonths(-Monate);
            var eintraege = LiesVerzeichnis(cve, produkte, ab);
            var liste = new Sicherheitsliste(Sicherheitsliste.AktuellesFormat, jetzt, $"Copyright © 1999-{jetzt.Year}, The MITRE Corporation. {Lizenz}",
                [.. produkte.Select(p => Baue(p, hand, eintraege, ausgenutzt, neuste, ab))]);
            foreach (var p in produkte.Zip(liste.Produkte))
            {
                aus.WriteLine($"{p.First.Id} {p.First.Name}: {p.Second.Luecken.Count} Lücken, {p.Second.Offen.Count} nicht ausgewertet, neuste {string.Join(", ", p.Second.Neuste.Select(n => n.Version))}");
                if (p.Second.Offen.Count > 0) aus.WriteLine($"    offen: {string.Join(", ", p.Second.Offen.TakeLast(20).Select(o => $"{o.Cve} ({o.Veroeffentlicht:yyyy-MM-dd})"))}");
                if (p.First.Weg == Produkt.Automatisch && p.Second.Luecken.Count == 0) throw new InvalidDataException($"CVE-Verzeichnis nennt keine einzige Lücke zu {p.First.Id} {p.First.Name}");
            }
            if (alt != "-") Vergleiche(Sicherheitsliste.Lies(File.ReadAllBytes(alt), produkte), liste);
            var inhalt = JsonSerializer.SerializeToUtf8Bytes(liste, Sicherheitsliste.Json);
            _ = Sicherheitsliste.Lies(inhalt, produkte); // Was die App ablehnen würde, wird nie veröffentlicht
            File.WriteAllBytes(ziel, inhalt);
            aus.WriteLine($"Geschrieben: {inhalt.Length:N0} Bytes");
            return 0;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            aus.WriteLine($"Abgebrochen, die bisherige Liste bleibt: {e.Message}");
            return 1;
        }
    }

    /// <summary>Verschwinden plötzlich viele Lücken, hat sich eher eine Quelle geändert als die Wirklichkeit.</summary>
    private static void Vergleiche(Sicherheitsliste alt, Sicherheitsliste neu)
    {
        foreach (var a in alt.Produkte)
            if (neu.Produkte.FirstOrDefault(p => p.Id == a.Id) is { } n && n.Luecken.Count * 2 < a.Luecken.Count)
                throw new InvalidDataException($"{a.Id} hat nur noch {n.Luecken.Count} statt {a.Luecken.Count} Lücken");
    }

    private static Produktstand Baue(Produkt p, Handliste hand, IReadOnlyDictionary<string, Eintrag[]> verzeichnis, HashSet<string> ausgenutzt, Dictionary<string, string[]> winget, DateOnly ab)
    {
        Neuste[] neuste = [.. p.Winget.Select(w => winget.GetValueOrDefault(w.Kennung, []).Where(v => w.Nur is null || Muster.Passt(w.Nur, v)).Select(Produktversion.Lies).OfType<Produktversion>().Max() is { } v ? new Neuste(v, w.Nur) : null).OfType<Neuste>()];
        if (p.Cve is null) return new(p.Id, [], [], neuste);

        var eintraege = verzeichnis[p.Id];
        Handmeldung[] meldungen = [.. hand.Meldungen.Where(m => m.Produkt == p.Id && m.Veroeffentlicht >= ab)];
        var (luecken, offen) = (new List<Luecke>(), new List<Offenes>());
        foreach (var m in meldungen)
            foreach (var cve in m.Cves)
                luecken.Add(new(cve, [.. m.Fassungen.Select(f => f.AlsFassung)], ausgenutzt.Contains(cve), m.Veroeffentlicht, m.Quelle, m.StandDerQuelle, m.Cvss ?? eintraege.FirstOrDefault(e => e.Cve == cve)?.Cvss));
        var erledigt = luecken.Select(l => l.Cve).ToHashSet();
        foreach (var e in eintraege.Where(e => !erledigt.Contains(e.Cve) && !hand.Ausgeschlossen.Contains((p.Id, e.Cve))))
        {
            if (meldungen.Where(m => m.Sammelt && e.Veroeffentlicht.DayNumber - m.Veroeffentlicht.DayNumber is 0 or 1).MaxBy(m => m.Veroeffentlicht) is { } sammel
                && sammel.Fassungen.Where(f => f.Nennt is null || e.Genannt.Any(v => v[(v.LastIndexOf(':') + 1)..].StartsWith(f.Nennt, StringComparison.OrdinalIgnoreCase))).Select(f => f.AlsFassung).ToArray() is { Length: > 0 } fassungen)
                luecken.Add(new(e.Cve, fassungen, ausgenutzt.Contains(e.Cve), sammel.Veroeffentlicht, sammel.Quelle, sammel.StandDerQuelle, sammel.Cvss ?? e.Cvss));
            else if (p.Weg == Produkt.Automatisch && e is { VomHersteller: true, Quelle: { } quelle })
            {
                if (e.Fassungen.Count > 0) luecken.Add(new(e.Cve, e.Fassungen, ausgenutzt.Contains(e.Cve), e.Veroeffentlicht, quelle, e.Stand, e.Cvss));
                if (e.Unlesbar) offen.Add(new(e.Cve, e.Veroeffentlicht));
            }
            else offen.Add(new(e.Cve, e.Veroeffentlicht));
        }
        return new(p.Id, [.. luecken.OrderBy(l => l.Veroeffentlicht).ThenBy(l => l.Cve, StringComparer.Ordinal)], [.. offen.OrderBy(o => o.Veroeffentlicht).ThenBy(o => o.Cve, StringComparer.Ordinal)], neuste);
    }

    /// <param name="Genannt">Betroffene Versionen, wie sie dastehen.</param>
    /// <param name="Unlesbar">Mindestens eine Angabe war nicht lesbar.</param>
    private sealed record Eintrag(string Cve, bool VomHersteller, IReadOnlyList<Fassung> Fassungen, bool Unlesbar, IReadOnlyList<string> Genannt, DateOnly Veroeffentlicht, DateOnly Stand, string? Quelle, decimal? Cvss);

    private static Dictionary<string, Eintrag[]> LiesVerzeichnis(string ordner, IReadOnlyList<Produkt> produkte, DateOnly ab)
    {
        Produkt[] gesucht = [.. produkte.Where(p => p.Cve is not null)];
        // Nummern werden bis zu Jahren im Voraus vergeben, der Name sagt nur ungefähr, wie alt ein Eintrag ist.
        string[] dateien = [.. Directory.EnumerateFiles(ordner, "CVE-*.json", SearchOption.AllDirectories)
            .Where(d => !int.TryParse(Path.GetFileName(d).AsSpan(4, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var jahr) || jahr is 0 || jahr >= ab.Year - 3)];
        var gefunden = new ConcurrentBag<(string Produkt, Eintrag Eintrag)>();
        try
        {
            Parallel.ForEach(dateien, datei =>
            {
                try
                {
                    using var json = JsonDocument.Parse(File.ReadAllBytes(datei));
                    foreach (var p in gesucht) if (Lies(json.RootElement, p, ab) is { } e) gefunden.Add((p.Id, e));
                }
                catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException) { throw new InvalidDataException($"{Path.GetFileName(datei)} im CVE-Verzeichnis ist nicht lesbar"); }
            });
        }
        catch (AggregateException e) { throw new InvalidDataException(e.InnerExceptions[0].Message, e); }
        if (gefunden.IsEmpty) throw new InvalidDataException("CVE-Verzeichnis ist leer");
        return gesucht.ToDictionary(p => p.Id, p => gefunden.Where(g => g.Produkt == p.Id).Select(g => g.Eintrag).ToArray());
    }

    private static Eintrag? Lies(JsonElement wurzel, Produkt p, DateOnly ab)
    {
        var (meta, cna) = (wurzel.Feld("cveMetadata"), wurzel.Feld("containers").Feld("cna"));
        if (meta.Feld("state").Text() != "PUBLISHED" || cna.Feld("affected") is not { } affected) return null;
        var (cve, namen) = (p.Cve!, new List<(JsonElement Teil, Verzeichnisname[] Namen)>());
        foreach (var a in ((JsonElement?)affected).Liste())
            if (cve.Hersteller.Any(h => Muster.Passt(h, a.Text("vendor").Trim())) && NichtNurFremd(a) && cve.Produkte.Where(n => Muster.Passt(n.Name, a.Text("product").Trim())).ToArray() is { Length: > 0 } passend)
                namen.Add((a, passend));
        if (namen.Count == 0 || Tag(meta.Feld("datePublished").Text()) is not { } tag || tag < ab) return null;

        var (fassungen, fremde, unlesbar) = (new List<Fassung>(), new List<string>(), false);
        foreach (var (teil, passend) in namen)
        {
            var (gelesen, ganz) = LiesFassungen(teil, passend, p.Art == Produkt.Windows, fremde);
            unlesbar |= !ganz;
            fassungen.AddRange(gelesen.Where(f => !fassungen.Contains(f)));
        }
        // Nennt der Hersteller zu einem Zweig nur ein anderes Paket, fehlt die Angabe zu diesem
        unlesbar |= fremde.Any(von => fassungen.All(f => (f.Bereich.Von?.ToString() ?? "0") != von));
        if (fassungen.Count == 0 && !unlesbar) return null; // nur Vorabversionen
        fassungen = Bereinige(fassungen, p.Art == Produkt.Programm);
        var aussteller = meta.Feld("assignerShortName").Text();
        return new(meta.Feld("cveId").Text(), cve.Aussteller.Any(m => Muster.Passt(m, aussteller)), fassungen, unlesbar,
            [.. namen.SelectMany(n => n.Teil.Feld("versions").Liste()).Where(v => v.Text("status") == "affected").Select(v => v.Text("version"))],
            tag, Tag(meta.Feld("dateUpdated").Text()) ?? tag, cna.Feld("references").Liste().Select(r => r.Text("url")).FirstOrDefault(p.IstQuelle),
            Bewertung(cna) ?? wurzel.Feld("containers").Feld("adp").Liste().Select(a => Bewertung(a)).FirstOrDefault(w => w is not null));
    }

    private static DateOnly? Tag(string zeit) => DateTimeOffset.TryParse(zeit, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var z) ? DateOnly.FromDateTime(z.UtcDateTime) : null;

    private static bool NichtNurFremd(JsonElement teil) =>
        teil.Feld("platforms").Texte().ToArray() is not { Length: > 0 } p || p.Any(x => !Fremd().IsMatch(x));

    private static decimal? Bewertung(JsonElement? container)
    {
        foreach (var m in container.Feld("metrics").Liste())
            foreach (var art in (string[])["cvssV3_1", "cvssV4_0", "cvssV3_0"])
                if (m.Feld(art).Feld("baseScore") is { ValueKind: JsonValueKind.Number } w) return w.GetDecimal();
        return null;
    }

    /// <summary>Ganz ist falsch, sobald eine Angabe nicht lesbar war.</summary>
    /// <param name="namen">Bei mehreren gilt je Angabe der, dessen «nur» auf die behobene Version passt.</param>
    /// <param name="fremde">Nimmt den Beginn der Bereiche auf, die zu einem anderen Paket gehören.</param>
    private static (List<Fassung> Fassungen, bool Ganz) LiesFassungen(JsonElement teil, Verzeichnisname[] namen, bool windows, List<string> fremde)
    {
        JsonElement[] alle = [.. teil.Feld("versions").Liste()], betroffen = [.. alle.Where(v => v.Text("status") == "affected")], frei = [.. alle.Where(v => v.Text("status") == "unaffected")];
        if (betroffen.Length == 0) return teil.Text("defaultStatus") != "unaffected" && Umgekehrt(frei, namen[0]) is { } u ? (u, true) : ([], false);
        var (fassungen, ganz) = (new List<Fassung>(), true);
        foreach (var v in betroffen)
        {
            var (von, vor, bis) = (OhneZusatz(v.Text("version")), OhneZusatz(v.Text("lessThan")), OhneZusatz(v.Text("lessThanOrEqual")));
            if (Vorab().IsMatch(vor.Length > 0 ? vor : bis.Length > 0 ? bis : von)) continue; // Vorabversionen, nicht im Einsatz
            if (namen[0].Ohne is { } ohne && Muster.Passt(ohne, vor.Length > 0 ? vor : bis)) { fremde.Add(von); continue; }
            if (windows) vor = RichtigerBuild(von, vor);
            if (Lies(von, vor, bis) is not { } bereich || (namen.Length == 1 ? namen[0] : namen.FirstOrDefault(n => n.Nur is null || Muster.Passt(n.Nur, bereich.Bis.ToString()))) is not { } name) { ganz = false; continue; }
            var ab = !bereich.BisEingeschlossen ? bereich.Bis
                : frei.Select(f => Produktversion.Lies(f.Text("version").Trim())).OfType<Produktversion>().Where(f => f.CompareTo(bereich.Bis) > 0).Min();
            fassungen.Add(new(bereich, ab?.ToString() ?? $"neuer als {bereich.Bis}", name.Nur));
        }
        return (fassungen, ganz);
    }

    /// <summary>TeamViewer: «15.64.8 (Legacy Windows 7 &amp; 8)» wird zu «15.64.8».</summary>
    private static string OhneZusatz(string version) => MitZusatz().Match(version.Trim()) is { Success: true } m ? m.Groups[1].Value : version.Trim();

    // Windows mit gleichen Korrekturen: Nur der Build unterscheidet sich, die letzte Stelle ist dieselbe.
    private static readonly string[][] Geschwister = [["19041", "19042", "19043", "19044", "19045"], ["22621", "22631"], ["26100", "26200"]];

    /// <summary>Microsoft schreibt manchmal «10.0.19044.0 vor 10.0.19043.6332». Bei Geschwistern ist klar, was gemeint ist, sonst ist die Angabe nicht lesbar.</summary>
    private static string RichtigerBuild(string von, string vor)
    {
        var (a, b) = (von.Split('.'), vor.Split('.'));
        if (a.Length != 4 || b.Length != 4 || a[2] == b[2]) return vor;
        return Geschwister.Any(g => g.Contains(a[2]) && g.Contains(b[2])) ? $"{b[0]}.{b[1]}.{a[2]}.{b[3]}" : "nicht lesbar";
    }

    /// <summary>Gleicher Beginn mit zwei Enden: Nur bis zum kleineren ist die Lücke sicher. Ein eigener Zweig geht dem grösseren Bereich vor, in dem er liegt.</summary>
    private static List<Fassung> Bereinige(List<Fassung> alle, bool zweige)
    {
        var eindeutig = alle.Where(f => f.Unsicher is not null).ToList();
        foreach (var g in alle.Where(f => f.Unsicher is null).GroupBy(f => (Von: f.Bereich.Von?.ToString(), f.Nur)))
        {
            Fassung[] sortiert = [.. g.OrderBy(f => f.Bereich.Bis).ThenBy(f => f.Bereich.BisEingeschlossen)];
            var (erste, letzte) = (sortiert[0], sortiert[^1]);
            eindeutig.Add(erste);
            if (letzte.Bereich.Bis.CompareTo(erste.Bereich.Bis) > 0)
                eindeutig.Add(letzte with { Bereich = letzte.Bereich with { Von = erste.Bereich.Bis }, Unsicher = $"Der Hersteller nennt für diesen Zweig zwei behobene Versionen: {erste.BehobenAb} und {letzte.BehobenAb}" });
        }
        if (zweige)
            foreach (var aussen in eindeutig.Where(f => f.Unsicher is null).ToArray())
            {
                var innen = eindeutig.Where(f => f != aussen && f.Unsicher is null && f.Nur == aussen.Nur && f.Bereich.Von is { } v && v.CompareTo(aussen.Bereich.Von) > 0 && f.Bereich.Bis.CompareTo(aussen.Bereich.Bis) < 0)
                    .OrderBy(f => f.Bereich.Von).ToArray();
                if (innen.Length == 0) continue;
                eindeutig.Remove(aussen);
                var rest = aussen.Bereich;
                foreach (var f in innen)
                {
                    if (rest.Von is null || f.Bereich.Von!.CompareTo(rest.Von) > 0) eindeutig.Add(aussen with { Bereich = new(rest.Von, f.Bereich.Von!, false) });
                    var teile = f.Bereich.Von!.ToString().Split('.');
                    rest = rest with { Von = Produktversion.Lies($"{teile[0]}.{(teile.Length > 1 ? long.Parse(teile[1], CultureInfo.InvariantCulture) : 0) + 1}") };
                }
                if (rest.Von!.CompareTo(rest.Bis) < 0) eindeutig.Add(aussen with { Bereich = rest });
            }
        return [.. eindeutig.OrderBy(f => f.Nur, StringComparer.Ordinal).ThenBy(f => f.Bereich.Von).ThenBy(f => f.Bereich.Bis)];
    }

    private static Versionsbereich? Lies(string von, string vor, string bis)
    {
        if (vor.Length > 0) return Versionsbereich.Lies(von, vor, false);
        // Adobe: «24.001.30362 (Win), 24.001.30360 (Mac)»
        if (bis.Length > 0) return Versionsbereich.Lies(von, FuerWindows().Match(bis) is { Success: true } w ? w.Groups[1].Value : bis, true);
        if (Ausdruck().Match(von) is not { Success: true } m) return Produktversion.Lies(von) is null ? null : Versionsbereich.Lies(von, von, true);
        return m.Groups["von"].Value is var anfang && m.Groups["gleich"].Value is { Length: > 0 } genau ? Versionsbereich.Lies(genau, genau, true)
            : Versionsbereich.Lies(anfang, m.Groups["bis"].Value, m.Groups["art"].Value == "<=");
    }

    /// <summary>
    /// Mozilla nennt nur, was nicht betroffen ist: «140.10.1 bis 140.*» für den festen Zweig (ESR) und «150.0.1 bis *» oder nur «162» für den laufenden.
    /// Fehlt der feste Zweig, ist er nach den Meldungen von Mozilla nicht betroffen.
    /// </summary>
    private static List<Fassung>? Umgekehrt(JsonElement[] frei, Verzeichnisname name)
    {
        var grenzen = frei.Select(f => (Von: Produktversion.Lies(f.Text("version").Trim()), Bis: f.Text("lessThanOrEqual").Trim(), Ende: Zweig().Match(f.Text("lessThanOrEqual").Trim()))).ToArray();
        if (grenzen.Length == 0 || grenzen.Any(g => g.Von is null || !(g.Bis is "" or "*" || g.Ende.Success))) return null;
        if (!name.Fest) return grenzen.Where(g => !g.Ende.Success).ToArray() is [var offen] ? [new(new(null, offen.Von!, false), offen.Von!.ToString(), name.Nur)] : null;
        var (fassungen, start) = (new List<Fassung>(), (string?)null);
        foreach (var g in grenzen.Where(g => g.Ende.Success).GroupBy(g => int.Parse(g.Ende.Groups[1].Value, CultureInfo.InvariantCulture)).OrderBy(g => g.Key))
        {
            // Zwei Angaben zum gleichen Zweig: Den Zwischenraum klärt «Bereinige».
            var (zweig, von) = (g.Key, g.Min(x => x.Von));
            if (Versionsbereich.Lies(start, $"{zweig}", false) is not { } davor || Versionsbereich.Lies($"{zweig}", von!.ToString(), false) is not { } betroffen) return null;
            fassungen.Add(new(davor, von.ToString(), name.Nur, "Der Hersteller nennt diesen älteren Zweig nicht mehr"));
            if (betroffen.Von is not null) fassungen.Add(new(betroffen, von.ToString(), name.Nur)); // sonst war der Zweig von Anfang an nicht betroffen
            fassungen.AddRange(g.Where(x => x.Von!.CompareTo(von) > 0).Select(x => new Fassung(new(Produktversion.Lies($"{zweig}"), x.Von!, false), x.Von!.ToString(), name.Nur)));
            start = $"{zweig + 1}";
        }
        return fassungen;
    }

    private static HashSet<string> LiesCisa(string datei)
    {
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(datei));
            HashSet<string> alle = [.. json.RootElement.Feld("vulnerabilities").Liste().Select(v => v.Text("cveID")).Where(t => t.Length > 0)];
            return alle.Count > 0 ? alle : throw new InvalidDataException("Das Verzeichnis der CISA ist leer");
        }
        catch (JsonException e) { throw new InvalidDataException("Das Verzeichnis der CISA ist nicht lesbar", e); }
    }

    private static Dictionary<string, string[]> LiesWinget(string datei)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllBytes(datei)) is { Count: > 0 } alle ? alle : throw new InvalidDataException("Die Versionen von winget sind leer");
        }
        catch (JsonException e) { throw new InvalidDataException("Die Versionen von winget sind nicht lesbar", e); }
    }

    [GeneratedRegex(@"^(>=\s*(?<von>[0-9.]+)\s*,\s*)?(?<art><=|<)\s*(?<bis>[0-9.]+)\z|^=\s*(?<gleich>[0-9.]+)\z")]
    private static partial Regex Ausdruck();
    [GeneratedRegex(@"^([0-9.]+)\s*\([^()]*\)\z")]
    private static partial Regex MitZusatz();
    [GeneratedRegex(@"^([0-9.]+) \(Win\)")]
    private static partial Regex FuerWindows();
    [GeneratedRegex(@"^([0-9]{1,6})\.\*\z")]
    private static partial Regex Zweig();
    [GeneratedRegex(@"^[0-9.]+-(preview|rc|alpha|beta)", RegexOptions.IgnoreCase)]
    private static partial Regex Vorab();
    [GeneratedRegex("^(mac|linux|android|ios|ipad|chrome ?os)", RegexOptions.IgnoreCase)]
    private static partial Regex Fremd();
}
