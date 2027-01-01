using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Sicherheit;

/// <summary>Produkt mit offenen Lücken auf der Seite «Programme».</summary>
/// <param name="Schwere">Leer, solange alle Korrekturen noch in der Frist sind. Dann gibt es keinen Befund.</param>
public sealed record Programmzeile(string Id, string Name, string Gelesen, string BehobenAb, int Luecken, int Ausgenutzt, int AeltesteTage, IReadOnlyList<string> Worker, IReadOnlyList<string> Server, Schwere? Schwere);

public sealed record Versionszeile(string Name, string Gelesen, string Neuste, IReadOnlyList<string> Worker, IReadOnlyList<string> Server);

/// <param name="ListeVom">Leer, wenn keine Sicherheitsliste geladen war.</param>
/// <param name="Unbekannt">Programme, die nicht in der Liste der Produkte stehen.</param>
/// <param name="NichtPruefbar">Bekannte und installierte Produkte ohne Aussage, je mit Grund.</param>
/// <param name="SeitDemLesen">Lücken, die erst nach dem Lesen bekannt wurden.</param>
/// <param name="Updates">Einträge mit KB-Nummer. Windows führt Updates zu Office in derselben Liste, sie sind keine Programme.</param>
public sealed record Programmbild(DateTime? ListeVom, string? Pruefsumme, string? Hinweis, int Geprueft, IReadOnlyList<Programmzeile> Offen, IReadOnlyList<string> Unbekannt,
    IReadOnlyList<string> NichtPruefbar, IReadOnlyList<Versionszeile> Neuer, int SeitDemLesen, int Frist, int Updates = 0)
{
    private const string OhneListe = "Es war keine Sicherheitsliste geladen";

    public Auswertung<Lueckenkarte> Luecken() => ListeVom is null ? new(["Bekannte Sicherheitslücken wurden nicht geprüft: " + OhneListe], null) { Kurz = "nicht geprüft" } : new([], new(Offen, Geprueft, SeitDemLesen));
    public Auswertung<Ungeprueft> NichtGeprueft() => new([], new(Unbekannt, NichtPruefbar, Updates > 0));
    public Auswertung<IReadOnlyList<Versionszeile>> NeuereVersion() => ListeVom is null ? new(["Neuste Versionen sind nicht bekannt: " + OhneListe], null) { Kurz = "nicht geprüft" } : new([], Neuer);
}

public sealed record Lueckenkarte(IReadOnlyList<Programmzeile> Offen, int Geprueft, int SeitDemLesen);
public sealed record Ungeprueft(IReadOnlyList<string> Unbekannt, IReadOnlyList<string> NichtPruefbar, bool OhneUpdates);

/// <summary>
/// Vergleicht die gelesenen Versionen mit der Sicherheitsliste. Reine Logik ohne Uhr und Netz: Es zählt der Tag, an dem der Sammler gelesen hat.
/// Im Zweifel «nicht prüfbar». Ein falscher Befund ist schlimmer als eine sichtbare Lücke.
/// </summary>
public static partial class Programmpruefung
{
    public const string Bereich = "programm";
    internal const int HoechstensGenannt = 100;
    /// <summary>Quelle, wenn es zum Produkt keine Meldung gibt.</summary>
    internal const string Verzeichnis = "https://www.cve.org/";
    private static readonly DateOnly Einteilung = new(2026, 12, 30);
    private const decimal Hoch = 9.0m, Mittel = 7.0m; // Erfahrungswerte fleXunite

    /// <param name="Art">Art der Installation von Windows: «Server», «Server Core» oder «Client».</param>
    private sealed record Installation(string Text, Produktversion? Version, string Art);

    private sealed record Treffer(Luecke Luecke, Fassung Fassung, Installation Installation, bool Faellig);

    private sealed record Befund(SystemDaten System, Einzelergebnis Einzel, IReadOnlyList<Installation> Installationen, IReadOnlyList<Treffer> Treffer, IReadOnlyList<string> SeitDemLesen, DateOnly Lesetag)
    {
        /// <summary>Der Tag, für den die Aussage gilt. Sonst der Tag des Lesens.</summary>
        public DateOnly Stichtag { get; init; } = Lesetag;
    }

    public static (IReadOnlyList<Ergebnis> Ergebnisse, Programmbild Bild) Pruefe(IReadOnlyList<Produkt> produkte, Sicherheitsliste? liste, string? pruefsumme, IReadOnlyList<SystemDaten> systeme, int fristTage)
    {
        SystemDaten[] passend = [.. systeme.Where(Zaehlt).OrderBy(s => s.System, StringComparer.Ordinal).ThenBy(s => s.Modus, StringComparer.Ordinal)];
        var (ergebnisse, offen, nichtPruefbar, neuer, seitDemLesen) = (new List<Ergebnis>(), new List<Programmzeile>(), new List<string>(), new List<Versionszeile>(), new HashSet<string>());
        foreach (var p in produkte)
        {
            var stand = liste?.Produkte.FirstOrDefault(x => x.Id == p.Id);
            Befund[] befunde = [.. passend.Select(s => Pruefe(p, liste is not null, stand, s, fristTage))];
            neuer.AddRange(Neuer(p, stand, befunde));
            if (p.Weg == Produkt.NurHinweis)
            {
                if (befunde.Any(b => b.Installationen.Count > 0)) nichtPruefbar.Add($"{p.Name}: {p.Hinweis}");
                continue;
            }
            seitDemLesen.UnionWith(befunde.SelectMany(b => b.SeitDemLesen));
            ergebnisse.Add(Fasse(p, stand, befunde, fristTage));
            if (Zeile(p, befunde, ergebnisse[^1]) is { } zeile) offen.Add(zeile);
            nichtPruefbar.AddRange(befunde.Where(b => b.Einzel.Status == Status.NichtPruefbar && (b.Installationen.Count > 0 || liste is null)).GroupBy(b => b.Einzel.Grund)
                .OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{p.Name}: {g.Key}{(stand is null || g.Key.Contains("noch nicht ausgewertet", StringComparison.Ordinal) ? "" : $" ({string.Join(", ", g.Select(b => b.System.System))})")}"));
        }
        // Office steht auch in der Liste der Programme. Geprüft wird es über seine eigene Angabe, wenn es sie gibt.
        var office = produkte.Where(p => p.Art == Produkt.Office).ToArray();
        var fremd = passend.SelectMany(s => Programmliste(s).Where(x => !office.Any(p => Heisst(p, x.Name, x.Hersteller) && Finde(p, s).Any()))).Where(x => !produkte.Any(p => Ist(p, x.Name, x.Hersteller))).ToLookup(x => Kbnummer().IsMatch(x.Name), x => $"{x.Name} {x.Version}".Trim());
        string[] Einmal(bool updates) => [.. fremd[updates].Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
        // Ohne Liste sagt der eine Satz «nicht geprüft» alles, je Produkt braucht es ihn nicht.
        return (ergebnisse, new(liste?.Erstellt, liste is null ? null : pruefsumme, liste?.Hinweis, ergebnisse.Count(e => e.Geprueft > 0),
            [.. offen.OrderBy(z => z.Schwere is null).ThenBy(z => z.Schwere).ThenByDescending(z => z.Luecken).ThenBy(z => z.Id, StringComparer.Ordinal)],
            Einmal(false), liste is null ? [] : nichtPruefbar, neuer, seitDemLesen.Count, fristTage, Einmal(true).Length));
    }

    internal static bool Zaehlt(SystemDaten s) => s.Modus == "Server" || (s.Modus == "Worker" && !Bewerter.NurEreignisse(s));

    /// <summary>Auch eine leere Liste ist gelesen.</summary>
    internal static bool Gelesen(SystemDaten s) => Umgebungsbild.Grund(s, "version", ["Programme"]) is null && s.Bereich("version").Feld("Programme") is not null;

    /// <summary>So viele Systeme nimmt die Prüfung auf.</summary>
    public static (int Worker, int Server) Anzahl(IReadOnlyList<SystemDaten> systeme) => (systeme.Count(s => Zaehlt(s) && s.Modus == "Worker"), systeme.Count(s => s.Modus == "Server"));

    internal const string ListeFehlt = "Keine Sicherheitsliste geladen";

    /// <summary>
    /// Dieselbe Prüfung für heute: Auch Lücken, die erst nach dem Lesen bekannt wurden, zählen. Der Kunde kann seither aktualisiert haben,
    /// deshalb entsteht daraus eine Warnung und kein Befund.
    /// </summary>
    /// <returns>Je Warnung auch die Systeme, auf denen das Produkt installiert, aber nicht prüfbar ist.</returns>
    public static (IReadOnlyList<(Programmzeile Zeile, int SeitDemLesen, IReadOnlyList<string> Ungeprueft)> Warnungen, IReadOnlySet<string> NichtPruefbar) Warne(IReadOnlyList<Produkt> produkte, Sicherheitsliste liste, IReadOnlyList<SystemDaten> systeme, int fristTage, DateOnly stichtag)
    {
        SystemDaten[] passend = [.. systeme.Where(Zaehlt).OrderBy(s => s.System, StringComparer.Ordinal).ThenBy(s => s.Modus, StringComparer.Ordinal)];
        var (warnungen, nichtPruefbar) = (new List<(Programmzeile Zeile, int SeitDemLesen, IReadOnlyList<string> Ungeprueft)>(), new HashSet<string>());
        foreach (var p in produkte.Where(p => p.Weg != Produkt.NurHinweis))
        {
            var stand = liste.Produkte.FirstOrDefault(x => x.Id == p.Id);
            Befund[] befunde = [.. passend.Select(s => Pruefe(p, true, stand, s, fristTage, stichtag))];
            var ergebnis = Fasse(p, stand, befunde, fristTage);
            // «Nicht anwendbar» heisst bei einer gefundenen Applikation: Ihre Version fehlt, zum Beispiel bei Office ohne eigene Angabe
            if (ergebnis.Status is Status.NichtPruefbar or Status.NichtAnwendbar) nichtPruefbar.Add(p.Id);
            if (Zeile(p, befunde, ergebnis) is { } zeile)
                warnungen.Add((zeile, befunde.Where(b => zeile.Worker.Concat(zeile.Server).Contains(b.System.System)).SelectMany(b => b.Treffer.Where(t => t.Luecke.Veroeffentlicht > b.Lesetag)).Select(t => t.Luecke.Cve).Distinct().Count(),
                    [.. befunde.Where(b => b.Einzel.Status == Status.NichtPruefbar && b.Installationen.Count > 0).Select(b => b.System.System).Distinct()]));
        }
        return ([.. warnungen.OrderBy(w => w.Zeile.Schwere is null).ThenBy(w => w.Zeile.Schwere).ThenByDescending(w => w.Zeile.Luecken).ThenBy(w => w.Zeile.Id, StringComparer.Ordinal)], nichtPruefbar);
    }

    private static Befund Pruefe(Produkt p, bool geladen, Produktstand? stand, SystemDaten s, int frist, DateOnly? stichtag = null)
    {
        var teil = p.Art switch { Produkt.Windows => "Windows", Produkt.Office => "Office", Produkt.Teams => "Teams", _ => "Programme" };
        var bereich = p.Art == Produkt.Teams ? "teams-edge" : "version";
        if (Umgebungsbild.Grund(s, bereich, [teil]) is { } fehlt) return Ohne(Status.NichtPruefbar, fehlt, []);
        // Auch eine leere Liste ist eine Aussage, eine fehlende nicht
        if (p.Art == Produkt.Programm && s.Bereich("version").Feld("Programme") is null) return Ohne(Status.NichtPruefbar, Umgebungsbild.AlterSammler, []);
        Installation[] installationen = [.. Finde(p, s)];
        if (installationen.Length == 0) return Ohne(Status.NichtAnwendbar, "Nicht installiert", []);
        if (!geladen) return Ohne(Status.NichtPruefbar, ListeFehlt, installationen);
        if (stand is null) return Ohne(Status.NichtPruefbar, "Die Sicherheitsliste nennt dieses Produkt nicht", installationen);
        if (!DateOnly.TryParseExact(s.BeginnVon(bereich) is { Length: >= 10 } beginn ? beginn[..10] : "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var lesetag))
            return Ohne(Status.NichtPruefbar, "Tag des Lesens ist nicht bekannt", installationen);

        var gilt = stichtag > lesetag ? stichtag.Value : lesetag;
        var alle = (from l in stand.Luecken
                    from i in installationen
                    where i.Version is not null
                    let f = p.Art == Produkt.Windows ? Windowsfassung(stand, l, i) : Programmfassung(l, i)
                    where f is not null
                    select new Treffer(l, f, i, f.Unsicher is null && (l.Ausgenutzt || gilt.DayNumber - l.Veroeffentlicht.DayNumber >= frist))).ToArray();
        string[] danach = [.. alle.Where(t => t.Luecke.Veroeffentlicht > gilt).Select(t => t.Luecke.Cve).Distinct()];
        Treffer[] bekannt = [.. alle.Where(t => t.Luecke.Veroeffentlicht <= gilt)], sicher = [.. bekannt.Where(t => t.Fassung.Unsicher is null)];
        var offen = stand.Offen.Count(o => o.Veroeffentlicht <= gilt);
        var meldungen = offen == 1 ? "1 Meldung des Herstellers ist noch nicht ausgewertet" : $"{offen} Meldungen des Herstellers sind noch nicht ausgewertet";
        // Mehrere Fassungen nebeneinander: Es zählt die älteste betroffene, sonst die älteste.
        var gelesen = sicher.Select(t => t.Installation).Concat(sicher.Length > 0 ? [] : installationen).OrderBy(i => i.Version is not null).ThenBy(i => i.Version).First().Text;

        var (status, grund) = sicher.Any(t => t.Faellig) ? (Status.Abweichend, offen > 0 ? meldungen : "")
            : installationen.FirstOrDefault(i => i.Version is null) is { } unlesbar ? (Status.NichtPruefbar, unlesbar.Text.Length == 0 ? "Keine Version angegeben" : $"Version «{unlesbar.Text}» ist nicht lesbar")
            : bekannt.FirstOrDefault(t => t.Fassung.Unsicher is not null) is { } u ? (Status.NichtPruefbar, u.Fassung.Unsicher!)
            : p.Art == Produkt.Windows && installationen.FirstOrDefault(i => !stand.Luecken.SelectMany(l => l.Fassungen).Any(f => Gilt(f, i) && f.Bereich.Bis.Beginn(3) == i.Version!.Beginn(3))) is { } build ? (Status.NichtPruefbar, build.Art.Length == 0 ? ArtFehlt : $"Build {build.Version!.Beginn(3)} steht nicht in der Sicherheitsliste")
            : p.NurBekannteZweige && installationen.Where(i => !Zweige(stand).Contains(i.Version!.Beginn(2))).MinBy(i => i.Version) is { } ohneAngabe ? (Status.NichtPruefbar, $"Zweig {ohneAngabe.Version!.Beginn(2)} steht nicht in der Sicherheitsliste")
            : offen > 0 ? (Status.NichtPruefbar, meldungen)
            : (Status.Erfuellt, sicher.Select(t => t.Luecke.Cve).Distinct().Count() switch { 0 => "", 1 => "1 Lücke, Korrektur noch in der Frist", var n => $"{n} Lücken, Korrektur noch in der Frist" });
        return new(s, new(s.System, status, gelesen, grund), installationen, sicher, danach, lesetag) { Stichtag = gilt };

        Befund Ohne(Status status, string grund, Installation[] gefunden) => new(s, new(s.System, status, gefunden.Length > 0 ? gefunden[0].Text : "", grund), gefunden, [], [], default);
    }

    private static HashSet<string> Zweige(Produktstand stand) => [.. stand.Luecken.SelectMany(l => l.Fassungen).Select(f => f.Bereich.Bis).Concat(stand.Neuste.Select(n => n.Version)).Select(v => v.Beginn(2))];

    private const string ArtFehlt = "Ob Windows ein Server oder ein Arbeitsplatz ist, wurde nicht gelesen";

    private static bool Gilt(Fassung f, Installation i) => f.Nur is null || Passt(f.Nur, i);

    /// <summary>«Client» und «Server*» meinen die Art von Windows, alles andere die Version.</summary>
    private static bool Passt(string nur, Installation i) => Muster.Passt(nur, MeintArt(nur) ? i.Art : i.Text);
    private static bool MeintArt(string nur) => nur.StartsWith("Client", StringComparison.OrdinalIgnoreCase) || nur.StartsWith("Server", StringComparison.OrdinalIgnoreCase);

    /// <summary>Ist die Art von Windows nicht bekannt, bleibt offen, ob die Lücke dieses System betrifft.</summary>
    private static Fassung? Programmfassung(Luecke l, Installation i) => l.Fassungen.FirstOrDefault(f => Gilt(f, i) && f.Bereich.Enthaelt(i.Version!))
        ?? (i.Art.Length > 0 || l.Fassungen.FirstOrDefault(f => f.Nur is { } nur && MeintArt(nur) && f.Bereich.Enthaelt(i.Version!)) is not { } offen ? null : offen with { Unsicher = ArtFehlt });

    /// <summary>
    /// Microsoft nennt vereinzelt einen Bereich über mehrere Builds hinweg, sein Ende gehört dann zu einem fremden Build. Updates von Windows sind kumulativ:
    /// Ist die nächste Korrektur für den eigenen Build vom gleichen Tag oder später installiert, ist auch diese Lücke behoben. Sonst bleibt sie offen, ohne Befund.
    /// </summary>
    private static Fassung? Windowsfassung(Produktstand stand, Luecke l, Installation i)
    {
        Fassung[] passend = [.. l.Fassungen.Where(f => Gilt(f, i))];
        if (passend.Any(Eigen)) return passend.FirstOrDefault(f => Eigen(f) && f.Bereich.Enthaelt(i.Version!));
        if (passend.FirstOrDefault(f => f.Bereich.Enthaelt(i.Version!)) is not { } fremd) return null;
        var naechste = stand.Luecken.Where(x => x.Veroeffentlicht >= l.Veroeffentlicht).SelectMany(x => x.Fassungen.Where(f => Gilt(f, i) && f.Unsicher is null && Eigen(f)).Select(f => (x.Veroeffentlicht, f.Bereich)))
            .GroupBy(x => x.Veroeffentlicht).MinBy(g => g.Key);
        return naechste?.All(x => !x.Bereich.Enthaelt(i.Version!)) == true ? null : fremd with { Unsicher = "Microsoft nennt für diesen Build keine behobene Version" };

        bool Eigen(Fassung f) => f.Bereich.Bis.Beginn(3) == i.Version!.Beginn(3);
    }

    private static Ergebnis Fasse(Produkt p, Produktstand? stand, Befund[] befunde, int frist)
    {
        Einzelergebnis[] einzeln = [.. befunde.Select(b => b.Einzel)];
        if (befunde.Any(b => b.System.Modus == "Server")) einzeln = [.. befunde.Select(b => b.Einzel with { Rolle = b.System.Modus })];
        int Anzahl(Status s) => einzeln.Count(e => e.Status == s);
        var status = Anzahl(Status.Abweichend) > 0 ? Status.Abweichend : Anzahl(Status.NichtPruefbar) > 0 ? Status.NichtPruefbar : Anzahl(Status.Erfuellt) > 0 ? Status.Erfuellt : Status.NichtAnwendbar;

        Befund[] betroffen = [.. befunde.Where(b => b.Einzel.Status == Status.Abweichend)];
        // Ist das Produkt ohnehin zu aktualisieren, zählen auch die Lücken, deren Korrektur noch in der Frist ist: Das Ziel behebt alle.
        var treffer = betroffen.SelectMany(b => b.Treffer).ToArray();
        Programmluecke[] luecken = [.. treffer.GroupBy(t => t.Luecke.Cve).Select(g => (g.First().Luecke, Ab: Neuste([.. g]))).OrderByDescending(x => x.Luecke.Ausgenutzt).ThenByDescending(x => x.Luecke.Cvss ?? Mittel)
            .ThenByDescending(x => x.Luecke.Veroeffentlicht).ThenBy(x => x.Luecke.Cve, StringComparer.Ordinal)
            .Select(x => new Programmluecke(x.Luecke.Cve, x.Ab, x.Luecke.Veroeffentlicht, x.Luecke.Quelle, x.Luecke.Ausgenutzt, x.Luecke.Cvss))];
        var ausgenutzt = luecken.Count(l => l.Ausgenutzt);
        var schwere = luecken.Length == 0 ? Schwere.Mittel : EinSchwere(luecken);
        var ab = luecken.Length == 0 ? null : Ziel(treffer);
        // Als Quelle dient die Meldung zur schwersten Lücke, sonst die neuste zum Produkt.
        var beleg = luecken.Length > 0 ? treffer.First(t => t.Luecke.Cve == luecken[0].Cve).Luecke : stand?.Luecken.LastOrDefault();

        var begruendung = luecken.Length == 0 ? "Bekannte Sicherheitslücken lassen sich oft ohne weiteres Zutun ausnutzen, sobald sie öffentlich sind."
            : (luecken.Length == 1 ? "Für die gelesene Version ist 1 Sicherheitslücke bekannt, die der Hersteller in einer neueren Version behoben hat." : $"Für die gelesene Version sind {luecken.Length} Sicherheitslücken bekannt, die der Hersteller in neueren Versionen behoben hat.")
                + (ausgenutzt == 0 ? "" : luecken.Length == 1 ? " Laut CISA wird sie bereits ausgenutzt." : ausgenutzt == 1 ? " Laut CISA wird eine davon bereits ausgenutzt." : $" Laut CISA werden {ausgenutzt} davon bereits ausgenutzt.");
        if (p.Hinweis is { } hinweis) begruendung += $" {hinweis}.";
        var image = betroffen.Length == 0 || betroffen.Any(b => b.System.Modus == "Worker") ? " im Image" : "";
        var massnahme = $"{p.Name} {Auf(ab, p.Art == Produkt.Windows ? "Build" : "Version")} aktualisieren und den Updateweg{image} prüfen.";

        var regel = new Regel(p.Id, $"{p.Name} hat bekannte Sicherheitslücken", Bereich, [Bewerter.Worker, Bewerter.Server], null, [], null, schwere, begruendung, massnahme,
            beleg?.Quelle ?? Verzeichnis, beleg?.StandDerQuelle ?? Einteilung, true) { Programm = new(p.Name, frist), Aufwand = Aufwand.Mittel, Schritte = Schritte(p, ab, image.Length > 0) };
        var grund = string.Join("; ", einzeln.Where(e => e.Status is Status.Abweichend or Status.Erfuellt && e.Grund.Length > 0).Select(e => e.Grund).Distinct().Order(StringComparer.Ordinal).Prepend(Bewerter.Luecken(einzeln)).Where(t => t.Length > 0));
        if (einzeln.Length == 0) (status, grund) = (Status.NichtPruefbar, "Kein Worker gelesen");
        return new(regel, status, Bewerter.Werte(einzeln), grund, Anzahl(Status.Abweichend), Anzahl(Status.Abweichend) + Anzahl(Status.Erfuellt), einzeln)
        {
            Luecken = luecken.Length == 0 ? null : [.. luecken.Take(HoechstensGenannt)], LueckenGesamt = luecken.Length, LueckenAusgenutzt = ausgenutzt, BehobenAb = ab,
        };
    }

    /// <summary>Immer dieselben Schritte. Was am Produkt besonders ist, steht im Hinweis der Begründung.</summary>
    private static string[] Schritte(Produkt p, string? ab, bool image) =>
    [
        $"Klären, wie {p.Name} heute aktualisiert wird{(image ? " und ob das Image denselben Weg nutzt" : "")}.",
        $"{(image ? "Im Image" : "Auf einem System")} {Auf(ab, p.Art == Produkt.Windows ? "Build" : "Version")} aktualisieren und mit einer Testgruppe prüfen.",
        image ? "Das Image verteilen und die Systeme danach neu lesen." : "Auf die übrigen Systeme verteilen und sie danach neu lesen.",
    ];

    private static string Auf(string? ab, string was) => ab is null ? "auf die neuste Version" : ab.StartsWith("neuer als", StringComparison.Ordinal) ? $"auf {(was == "Build" ? "einen Build" : "eine Version")} {ab}" : $"auf {was} {ab} oder neuer";

    private static Schwere EinSchwere(IReadOnlyList<Programmluecke> luecken) =>
        luecken.Any(l => l.Ausgenutzt || l.Cvss >= Hoch) ? Schwere.Hoch : luecken.Any(l => l.Cvss is null or >= Mittel) ? Schwere.Mittel : Schwere.Tief;

    private static string Neuste(IReadOnlyList<Treffer> treffer) => treffer.MaxBy(t => t.Fassung.Bereich.Bis)!.Fassung.BehobenAb;

    /// <summary>Jede betroffene Installation braucht die höchste ihrer behobenen Versionen. Bei mehreren Zweigen sind das mehrere.</summary>
    private static string Ziel(IReadOnlyList<Treffer> treffer) => string.Join(" oder ", treffer.GroupBy(t => (t.Installation.Text, t.Installation.Art))
        .Select(g => g.MaxBy(t => t.Fassung.Bereich.Bis)!.Fassung).OrderBy(f => f.Bereich.Bis).Select(f => f.BehobenAb).Distinct(StringComparer.Ordinal));

    private static Programmzeile? Zeile(Produkt p, Befund[] befunde, Ergebnis e)
    {
        Befund[] offen = [.. befunde.Where(b => b.Treffer.Count > 0 && b.Einzel.Status is Status.Abweichend or Status.Erfuellt)];
        if (e.Status == Status.Abweichend) offen = [.. offen.Where(b => b.Einzel.Status == Status.Abweichend)];
        Treffer[] treffer = [.. offen.SelectMany(b => b.Treffer)];
        if (treffer.Length == 0) return null;
        return new(p.Id, p.Name, Bewerter.Werte([.. offen.Select(b => b.Einzel)]), Ziel(treffer), treffer.Select(t => t.Luecke.Cve).Distinct().Count(), treffer.Where(t => t.Luecke.Ausgenutzt).Select(t => t.Luecke.Cve).Distinct().Count(),
            offen.Max(b => b.Stichtag.DayNumber - b.Treffer.Min(t => t.Luecke.Veroeffentlicht.DayNumber)), Namen(offen, "Worker"), Namen(offen, "Server"), e.Status == Status.Abweichend ? e.Regel.Schwere : null);
    }

    private static string[] Namen(IEnumerable<Befund> befunde, string modus) => [.. befunde.Where(b => b.System.Modus == modus).Select(b => b.System.System)];

    private static IEnumerable<Versionszeile> Neuer(Produkt p, Produktstand? stand, Befund[] befunde) => stand is null ? [] :
        befunde.SelectMany(b => b.Installationen.Where(i => i.Version is not null).Select(i => (Befund: b, i.Text, i.Version, Neuste: stand.Neuste.FirstOrDefault(n => n.Nur is null || Passt(n.Nur, i))?.Version)))
            .Where(x => x.Neuste is not null && x.Neuste.CompareTo(x.Version) > 0
                // Das Paketverzeichnis hinkt manchmal nach
                && !x.Befund.Treffer.Any(t => t.Installation.Text == x.Text && t.Fassung.Bereich.Bis.CompareTo(x.Neuste) > 0)).GroupBy(x => (x.Text, Neuste: x.Neuste!.ToString())).OrderBy(g => g.First().Version)
            .Select(g => new Versionszeile(p.Name, g.Key.Text, g.Key.Neuste, [.. Namen(g.Select(x => x.Befund), "Worker").Distinct()], [.. Namen(g.Select(x => x.Befund), "Server").Distinct()]));

    internal static string[] Version(Produkt p, string name, string version) => [p.VersionAusName && VersionImNamen().Match(name) is { Success: true } m ? m.Value : version];

    /// <summary>Gelesene Versionen eines Produkts, wie sie der Sammler nennt.</summary>
    internal static string[] Versionen(Produkt p, SystemDaten s) => [.. Finde(p, s).Select(i => i.Text)];

    private static IEnumerable<Installation> Finde(Produkt p, SystemDaten s)
    {
        var version = s.Bereich("version");
        IEnumerable<string> texte = p.Art switch
        {
            Produkt.Windows => [version.Feld("Windows").Feld("Build").Text()],
            Produkt.Office => version.Feld("Office").Feld("ProductReleaseIds").Texte().Any(i => i.Contains("O365", StringComparison.OrdinalIgnoreCase)) ? [version.Feld("Office").Feld("VersionToReport").Text()] : [],
            Produkt.Teams => s.Bereich("teams-edge").Feld("Teams").Texte(),
            _ => Programmliste(s).Where(x => Ist(p, x.Name, x.Hersteller)).SelectMany(x => Version(p, x.Name, x.Version)),
        };
        return texte.Select(t => t.Trim()).Distinct().Select(t => new Installation(t, Produktversion.Lies(t), version.Feld("Windows").Feld("InstallationType").Text()));
    }

    [GeneratedRegex(@"(?<![\d.])\d+\.\d+\.\d+(?![\d.])")]
    private static partial Regex VersionImNamen();

    [GeneratedRegex(@"\(KB\d+\)", RegexOptions.IgnoreCase)]
    internal static partial Regex Kbnummer();

    internal static bool Ist(Produkt p, string name, string hersteller) => p.Art == Produkt.Programm && Heisst(p, name, hersteller);

    internal static bool Heisst(Produkt p, string name, string hersteller) => p.Hersteller is { } h && Muster.Passt(h, hersteller)
        && p.Erkennen.Any(m => Muster.Passt(m, name)) && !p.Ausser.Any(m => Muster.Passt(m, name));

    internal static IEnumerable<(string Name, string Version, string Hersteller)> Programmliste(SystemDaten s) =>
        s.Bereich("version").Feld("Programme").Liste().Select(e => (e.Text("Name").Trim(), e.Text("Version").Trim(), e.Text("Hersteller").Trim()));
}
