using System.Globalization;
using AssessmentAssistent.Auswertungen;
using YamlDotNet.RepresentationModel;
using static AssessmentAssistent.Auswertungen.Listen;

namespace AssessmentAssistent.Sicherheit;

/// <param name="Nur">Muster auf die Version oder, bei Windows, auf die Art der Installation. Trennt Zweige, die sonst gleich aussehen.</param>
/// <param name="Fest">Nur feste Zweige wie Firefox ESR. Gilt für Einträge, die nur nennen, was nicht betroffen ist.</param>
/// <param name="Ohne">Behobene Versionen, die zu einem anderen Paket gehören, wie die des SDK bei .NET.</param>
public sealed record Verzeichnisname(string Name, string? Nur, bool Fest, string? Ohne);

/// <summary>Wie das Produkt im CVE-Verzeichnis heisst und wer Einträge dazu schreiben darf. Alles Muster.</summary>
public sealed record Verzeichniseintrag(IReadOnlyList<string> Aussteller, IReadOnlyList<string> Hersteller, IReadOnlyList<Verzeichnisname> Produkte);

public sealed record Paket(string Kennung, string? Nur);

/// <param name="Weg">«automatisch», «von-hand» oder «hinweis», siehe listen/LIESMICH.md.</param>
/// <param name="Hinweis">Was die Prüfung nicht abdeckt.</param>
/// <param name="VersionAusName">Die Version steht im Namen. Einzelne Pakete von .NET tragen daneben eine andere Nummer.</param>
/// <param name="NurBekannteZweige">Ein Zweig (erste zwei Stellen), zu dem die Sicherheitsliste nichts nennt, ist nicht prüfbar. Er bekommt oft keine Updates und keine Meldungen mehr.</param>
public sealed record Produkt(string Id, string Name, string Art, IReadOnlyList<string> Erkennen, IReadOnlyList<string> Ausser, string? Hersteller, string Weg, string? Hinweis,
    Verzeichniseintrag? Cve, IReadOnlyList<string> Quellen, IReadOnlyList<Paket> Winget, bool VersionAusName = false, bool NurBekannteZweige = false)
{
    public const string Automatisch = "automatisch", VonHand = "von-hand", NurHinweis = "hinweis";
    public const string Programm = "programm", Windows = "windows", Office = "office", Teams = "teams";

    public bool IstQuelle(string adresse) => Uri.TryCreate(adresse, UriKind.Absolute, out var a) && a is { Scheme: "https", IsDefaultPort: true, UserInfo: "" } && Quellen.Contains(a.Host);
}

public static class Produkte
{
    private const string Datei = "programme.yaml";

    public static IReadOnlyList<Produkt> Laden(string ordner) => Lies(ordner, Datei, w =>
    {
        Produkt[] alle = [.. Eintraege(Felder(w, "programme"), "programme").Select(LiesProdukt)];
        return alle.GroupBy(p => p.Id).FirstOrDefault(g => g.Count() > 1) is { } doppelt ? throw new InvalidDataException($"{doppelt.Key}: ID ist doppelt") : alle;
    });

    private static Produkt LiesProdukt(YamlMappingNode knoten)
    {
        var id = (knoten.Children.TryGetValue("id", out var k) ? (k as YamlScalarNode)?.Value : null) ?? throw new InvalidDataException("Feld fehlt: id");
        try
        {
            var f = Felder(knoten, "id", "name", "art", "erkennen", "ausser", "hersteller", "weg", "hinweis", "cve", "quellen", "winget", "version_aus_name", "nur_bekannte_zweige");
            string[] Freiwillig(string feld) => f.ContainsKey(feld) ? Texte(f, feld) : [];
            var (art, weg) = (Pflicht(f, "art"), Pflicht(f, "weg"));
            if (art is not (Produkt.Programm or Produkt.Windows or Produkt.Office or Produkt.Teams)) throw new InvalidDataException($"Unbekannte Art: {art}");
            if (weg is not (Produkt.Automatisch or Produkt.VonHand or Produkt.NurHinweis)) throw new InvalidDataException($"Unbekannter Weg: {weg}");
            var produkt = new Produkt(id, Pflicht(f, "name"), art, Freiwillig("erkennen"), Freiwillig("ausser"), Text(f, "hersteller"), weg, Text(f, "hinweis"),
                f.GetValueOrDefault("cve") is YamlMappingNode c ? LiesCve(c) : null, Freiwillig("quellen"),
                f.ContainsKey("winget") ? [.. Eintraege(f, "winget").Select(e => { var x = Felder(e, "kennung", "nur"); return new Paket(Pflicht(x, "kennung"), Text(x, "nur")); })] : [],
                Text(f, "version_aus_name") == "true", Text(f, "nur_bekannte_zweige") == "true");
            if (art == Produkt.Programm && (produkt.Erkennen.Count == 0 || produkt.Hersteller is null)) throw new InvalidDataException("Ein Programm braucht erkennen und hersteller");
            if (weg == Produkt.NurHinweis ? produkt.Hinweis is null : produkt.Cve is null || produkt.Quellen.Count == 0)
                throw new InvalidDataException("Für den Weg «hinweis» ist hinweis nötig, sonst cve und quellen");
            return produkt;
        }
        catch (InvalidDataException e) { throw new InvalidDataException($"{id}: {e.Message}"); }
    }

    private static Verzeichniseintrag LiesCve(YamlMappingNode knoten)
    {
        var f = Felder(knoten, "aussteller", "hersteller", "produkte");
        return new(Texte(f, "aussteller"), Texte(f, "hersteller"), [.. Eintraege(f, "produkte").Select(e => { var x = Felder(e, "name", "nur", "zweige", "ohne"); return new Verzeichnisname(Pflicht(x, "name"), Text(x, "nur"), Text(x, "zweige") == "fest", Text(x, "ohne")); })]);
    }
}

/// <param name="Nennt">Gilt nur, wenn der Eintrag im Verzeichnis eine Version mit diesem Beginn nennt.</param>
public sealed record Handfassung(string? Nennt, Versionsbereich Bereich, string BehobenAb, string? Nur, string? Unsicher)
{
    public Fassung AlsFassung => new(Bereich, BehobenAb, Nur, Unsicher);
}

/// <param name="Sammelt">Gilt für alle Lücken, die das Verzeichnis zum Produkt an diesem Tag oder am Tag danach nennt.</param>
public sealed record Handmeldung(string Produkt, DateOnly Veroeffentlicht, bool Sammelt, IReadOnlyList<string> Cves, decimal? Cvss, IReadOnlyList<Handfassung> Fassungen, string Quelle, DateOnly StandDerQuelle);

/// <summary>Was das CVE-Verzeichnis nicht lesbar sagt, von Hand aus den Meldungen der Hersteller nachgetragen.</summary>
/// <param name="Ausgeschlossen">Einträge, die das Produkt unter Windows nicht betreffen.</param>
public sealed record Handliste(IReadOnlyList<Handmeldung> Meldungen, IReadOnlySet<(string Produkt, string Cve)> Ausgeschlossen)
{
    private const string Datei = "luecken-von-hand.yaml";

    public static Handliste Laden(string ordner, IReadOnlyList<Produkt> produkte) => Lies(ordner, Datei, w =>
    {
        var f = Felder(w, "meldungen", "ausgeschlossen");
        string Quelle(Dictionary<string, YamlNode> x) =>
            produkte.FirstOrDefault(p => p.Id == Pflicht(x, "produkt")) is not { } p ? throw new InvalidDataException($"Unbekanntes Produkt: {Pflicht(x, "produkt")}")
            : p.IstQuelle(LiesQuelle(x)) ? LiesQuelle(x) : throw new InvalidDataException($"{p.Id}: Quelle gehört nicht zum Hersteller");
        return new Handliste([.. Eintraege(f, "meldungen").Select(e =>
        {
            var x = Felder(e, "produkt", "veroeffentlicht", "sammelt", "cves", "cvss", "fassungen", "quelle", "stand_der_quelle");
            var ort = $"{Pflicht(x, "produkt")} vom {Pflicht(x, "veroeffentlicht")}";
            var (sammelt, cves) = (Text(x, "sammelt") == "true", x.ContainsKey("cves") ? Texte(x, "cves") : []);
            if (!sammelt && cves.Length == 0) throw new InvalidDataException($"{ort}: sammelt oder cves ist nötig");
            decimal? cvss = Text(x, "cvss") is not { } c ? null : decimal.TryParse(c, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d) && d <= 10 ? d : throw new InvalidDataException($"{ort}: cvss ist keine Zahl bis 10");
            return new Handmeldung(Pflicht(x, "produkt"), Datum(x, "veroeffentlicht"), sammelt, cves, cvss, [.. Eintraege(x, "fassungen").Select(n =>
            {
                var y = Felder(n, "nennt", "nur", "von", "behoben_ab", "empfohlen", "unsicher");
                var bis = Pflicht(y, "behoben_ab");
                var bereich = Versionsbereich.Lies(Text(y, "von"), bis, false) ?? throw new InvalidDataException($"{ort}: {bis} ist keine lesbare Version");
                return new Handfassung(Text(y, "nennt"), bereich, Text(y, "empfohlen") ?? bis, Text(y, "nur"), Text(y, "unsicher"));
            })], Quelle(x), Datum(x));
        })], Eintraege(f, "ausgeschlossen").Select(e =>
        {
            var x = Felder(e, "produkt", "cve", "grund", "quelle", "stand_der_quelle");
            _ = (Pflicht(x, "grund"), Quelle(x), Datum(x));
            return (Pflicht(x, "produkt"), Pflicht(x, "cve"));
        }).ToHashSet());
    });
}
