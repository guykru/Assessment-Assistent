using System.Globalization;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace AssessmentAssistent.Regeln;

/// <summary>Liest Regeldateien. Was unvollständig oder falsch geschrieben ist, wird gemeldet und nicht geladen.</summary>
public static partial class RegelLader
{
    private static readonly string[] Felder =
        ["id", "titel", "bereich", "gilt_fuer", "pfad", "vergleich", "sollwert", "schwere", "begruendung", "massnahme", "quelle",
         "stand_der_quelle", "standardwert", "erfahrungswert", "nur_wenn", "einzelheiten", "quelle_standard", "ausser", "schritte", "pruefbefehl", "risiko", "aufwand", "herkunft", "anzeige"];
    private static readonly string[] FelderHerkunft = ["richtlinie", "mdm"];
    private static readonly string[] FelderAnzeige = ["name", "werte", "einheit", "soll"];
    private static readonly string[] FelderEreignis = ["ereignis", "ab", "zaehlweise", "nicht_neben", "protokoll"];
    private static readonly string[] NurEinstellung = ["pfad", "vergleich", "sollwert", "standardwert", "erfahrungswert", "einzelheiten", "quelle_standard", "ausser", "schritte", "pruefbefehl", "risiko", "aufwand", "herkunft", "anzeige"];
    private static readonly string[] FelderAusnahme = ["art", "id", "ereignis", "code", "textklasse", "nur_auf", "quelle", "stand_der_quelle"];
    private static readonly string[] FelderNurWenn = ["pfad", "vergleich", "sollwert", "standardwert", "ausser"];

    private const string NurWennForm = "nur_wenn braucht pfad, vergleich und sollwert";

    private static readonly Dictionary<string, string> Bereiche = Gleichnamig("fslogix", "defender", "version", "zustand", "ereignis", "ad", "entra");
    private static readonly Dictionary<string, string> Ziele = Gleichnamig(Bewerter.Worker, Bewerter.Server, "verwaltungsserver", "entra-id");
    // Diese vier liest der Sammler
    private static readonly Dictionary<string, string> Protokolle = Gleichnamig("Application", "System", "Microsoft-Windows-Windows Defender/Operational", "Microsoft-FSLogix-Apps/Operational");
    private static readonly Dictionary<string, bool> JaNein = new() { ["true"] = true, ["false"] = false };
    private static readonly Dictionary<string, bool> Ab = new() { ["1"] = true, ["schwelle"] = false };
    private static readonly Dictionary<string, Zaehlweise> Zaehlweisen = new() { ["summe"] = Zaehlweise.Summe, ["hoechste"] = Zaehlweise.Hoechste };
    private static readonly Dictionary<string, Geraeteart> Geraete = new() { ["nur-entra"] = Geraeteart.NurEntra, ["server-2025"] = Geraeteart.Server2025 };
    private static readonly Dictionary<string, Schwere> Schweren =
        new() { ["hoch"] = Schwere.Hoch, ["mittel"] = Schwere.Mittel, ["tief"] = Schwere.Tief };
    private static readonly Dictionary<string, Aufwand> Aufwaende = new() { ["klein"] = Aufwand.Klein, ["mittel"] = Aufwand.Mittel, ["gross"] = Aufwand.Gross };
    private static readonly Dictionary<string, Vergleich> Vergleiche = new()
    {
        ["gleich"] = Vergleich.Gleich, ["mindestens"] = Vergleich.Mindestens, ["hoechstens"] = Vergleich.Hoechstens,
        ["enthaelt"] = Vergleich.Enthaelt, ["fehlt"] = Vergleich.Fehlt, ["anzahl"] = Vergleich.Anzahl,
        ["fehlt_muster"] = Vergleich.FehltMuster, ["nur_muster"] = Vergleich.NurMuster, ["enthaelt_muster"] = Vergleich.EnthaeltMuster,
    };

    private sealed class Ungueltig(string grund) : Exception(grund);

    public static Regelsatz Laden(string ordner)
    {
        var gelesen = new List<(string Datei, Regel? Regel, Ausnahme? Ausnahme)>();
        var fehler = new List<Regelfehler>();
        foreach (var pfad in Directory.GetFiles(ordner, "*.yaml", SearchOption.AllDirectories))
        {
            var datei = Path.GetRelativePath(ordner, pfad).Replace('\\', '/');
            try { var (regel, ausnahme) = Lesen(File.ReadAllText(pfad)); gelesen.Add((datei, regel, ausnahme)); }
            catch (Ungueltig e) { fehler.Add(new(datei, e.Message)); }
            catch (YamlException e) { fehler.Add(new(datei, $"Datei ist nicht lesbar, Zeile {e.Start.Line}")); }
        }

        var (gueltig, ausnahmen) = (new List<Regel>(), new List<Ausnahme>());
        foreach (var gruppe in gelesen.GroupBy(g => g.Regel?.Id ?? g.Ausnahme!.Id, StringComparer.OrdinalIgnoreCase))
        {
            if (gruppe.Count() == 1)
            {
                if (gruppe.First() is { Regel: { } regel }) gueltig.Add(regel);
                else ausnahmen.Add(gruppe.First().Ausnahme!);
            }
            else fehler.AddRange(gruppe.Select(g => new Regelfehler(g.Datei, $"Regel-ID {gruppe.Key.ToUpperInvariant()} ist doppelt")));
        }

        var stand = Path.Combine(ordner, "STAND");
        return new(File.Exists(stand) ? File.ReadAllText(stand).Trim() : "unbekannt",
            [.. gueltig.OrderBy(r => r.Id, StringComparer.Ordinal)],
            [.. fehler.OrderBy(f => f.Datei, StringComparer.Ordinal)])
        { Ausnahmen = [.. ausnahmen.OrderBy(a => a.Id, StringComparer.Ordinal)] };
    }

    /// <summary>IDs der Regeln und Ausnahmen, deren Stand der Quelle länger als die Warnfrist zurückliegt.</summary>
    public static IReadOnlyList<string> Veraltet(Regelsatz satz, DateOnly heute, int warnfristTage) =>
        [.. satz.Regeln.Select(r => (r.Id, r.GeprueftAm)).Concat(satz.Ausnahmen.Select(a => (a.Id, a.GeprueftAm)))
            .Where(x => heute.DayNumber - x.GeprueftAm.DayNumber > warnfristTage).Select(x => x.Id)];

    private static (Regel?, Ausnahme?) Lesen(string yaml)
    {
        var strom = new YamlStream();
        strom.Load(new StringReader(yaml));
        if (strom.Documents.Count != 1 || strom.Documents[0].RootNode is not YamlMappingNode wurzel)
            throw new Ungueltig("Datei ist nicht lesbar: Es wird genau eine Regel erwartet");

        var istAusnahme = wurzel.Children.ContainsKey("art");
        var f = FelderVon(wurzel, istAusnahme ? FelderAusnahme : [.. Felder, .. FelderEreignis], "");
        var quelle = Text(f, "quelle") ?? throw new Ungueltig("Quelle fehlt");
        PruefeAdresse(quelle);
        if (Text(f, "quelle_standard") is { } standard)
        {
            PruefeAdresse(standard);
            if (!f.ContainsKey("standardwert")) throw new Ungueltig("Feld quelle_standard braucht standardwert");
        }
        var datum = Text(f, "stand_der_quelle") ?? throw new Ungueltig("Stand der Quelle fehlt");
        if (!DateOnly.TryParseExact(datum, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var geprueftAm))
            throw new Ungueltig("Stand der Quelle ist kein Datum in der Form 2026-12-26");

        if (istAusnahme) return (null, LiesAusnahme(f, quelle, geprueftAm));

        Bedingung[] nurWenn = [];
        if (f.TryGetValue("nur_wenn", out var knoten))
        {
            nurWenn = [.. (knoten is YamlSequenceNode mehrere ? mehrere.Children : [knoten]).Select(k =>
            {
                var v = FelderVon(k as YamlMappingNode ?? throw new Ungueltig(NurWennForm), FelderNurWenn, "nur_wenn.");
                return LiesBedingung(v, "nur_wenn.") with { Standardwert = Text(v, "standardwert") };
            })];
            if (nurWenn.Length == 0) throw new Ungueltig(NurWennForm);
        }

        var bereich = Wahl(f, "bereich", Bereiche);
        var ereignis = bereich == Ereignisse.Bereich ? LiesEreignis(f) : null;
        if (ereignis is null && FelderEreignis.FirstOrDefault(f.ContainsKey) is { } fremd) throw new Ungueltig($"Feld {fremd} passt nur zu bereich: ereignis");

        var pruefung = ereignis is null ? LiesBedingung(f, "") : null;
        return (new Regel(Pflicht(f, "id"), Pflicht(f, "titel"), bereich, LiesZiele(f, bereich),
            pruefung, nurWenn, Text(f, "standardwert"), Wahl(f, "schwere", Schweren),
            Pflicht(f, "begruendung"), Pflicht(f, "massnahme"), quelle, geprueftAm,
            ereignis is not null || (f.ContainsKey("erfahrungswert") && Wahl(f, "erfahrungswert", JaNein)), ereignis,
            pruefung is null ? null : LiesEinzelheiten(f, pruefung.Pfade[0])) 
        {
            QuelleStandard = Text(f, "quelle_standard"), Schritte = Liste(f, "schritte") is { Count: > 0 } schritte ? schritte : null, Pruefbefehl = LiesPruefbefehl(f), Risiko = Text(f, "risiko"),
            Aufwand = f.ContainsKey("aufwand") ? Wahl(f, "aufwand", Aufwaende) : null, Herkunft = LiesHerkunft(f, bereich), Anzeige = pruefung is null ? null : LiesAnzeige(f, pruefung),
        }, null);
    }

    /// <summary>Der Berater kopiert den Befehl beim Kunden. Deshalb sind nur Befehle erlaubt, die lesen.</summary>
    private static string? LiesPruefbefehl(Dictionary<string, YamlNode> f) => Text(f, "pruefbefehl") is not { } befehl ? null
        : NurLesend().IsMatch(befehl) && !Aendernd().IsMatch(befehl) ? befehl : throw new Ungueltig("Feld pruefbefehl darf nur lesen");

    [GeneratedRegex(@"^\(?(Get-|Search-ADAccount |w32tm /query /status$|gpresult |dsregcmd )")]
    private static partial Regex NurLesend();

    [GeneratedRegex(@"\b(Set|Remove|Add|New|Disable|Enable|Clear|Invoke|Start|Stop|Update|Out|Export|Reset|Restart|Unlock|Move|Rename)-|[;>&`]", RegexOptions.IgnoreCase)]
    private static partial Regex Aendernd();

    private static Richtliniennamen? LiesHerkunft(Dictionary<string, YamlNode> f, string bereich)
    {
        if (!f.TryGetValue("herkunft", out var knoten)) return null;
        if (bereich != "defender") throw new Ungueltig("Feld herkunft passt nur zu bereich: defender");
        var h = FelderVon(knoten as YamlMappingNode ?? throw new Ungueltig("herkunft braucht richtlinie"), FelderHerkunft, "herkunft.");
        return Liste(h, "richtlinie") is { Count: > 0 } richtlinie ? new(richtlinie, Liste(h, "mdm")) : throw new Ungueltig("herkunft braucht richtlinie");
    }

    private static Anzeige? LiesAnzeige(Dictionary<string, YamlNode> f, Bedingung pruefung)
    {
        if (!f.TryGetValue("anzeige", out var knoten)) return null;
        var a = FelderVon(knoten as YamlMappingNode ?? throw new Ungueltig("anzeige braucht name"), FelderAnzeige, "anzeige.");
        var (name, einheit, soll) = (Pflicht(a, "name", "anzeige."), Liste(a, "einheit"), Text(a, "soll"));
        Dictionary<string, string>? werte = null;
        if (a.TryGetValue("werte", out var w))
        {
            werte = [];
            foreach (var (wert, wort) in (w as YamlMappingNode ?? throw new Ungueltig("anzeige.werte braucht Wert und Wort")).Children)
                if (wert is not YamlScalarNode { Value: { Length: > 0 } k } || wort is not YamlScalarNode { Value: { Length: > 0 } v } || !werte.TryAdd(k, v)) throw new Ungueltig("anzeige.werte braucht Wert und Wort");
            if (soll is null && pruefung.Sollwerte.FirstOrDefault(s => !werte.Keys.Contains(s, StringComparer.OrdinalIgnoreCase)) is { } ohne) throw new Ungueltig($"anzeige.werte nennt den Sollwert nicht: {ohne}");
        }
        if (einheit.Count is not (0 or 2)) throw new Ungueltig("anzeige.einheit braucht Einzahl und Mehrzahl");
        if (einheit.Count > 0 && werte is not null) throw new Ungueltig("anzeige braucht entweder werte oder einheit");
        return new(name, werte, einheit.Count > 0 ? einheit : null, soll);
    }

    private static IReadOnlyList<string> LiesZiele(Dictionary<string, YamlNode> f, string bereich)
    {
        var ziele = Liste(f, "gilt_fuer");
        if (ziele.Count == 0) throw new Ungueltig("Feld fehlt: gilt_fuer");
        if (ziele.FirstOrDefault(z => !Ziele.ContainsKey(z)) is { } fremd) throw new Ungueltig($"Unbekannter Wert für gilt_fuer: {fremd}");
        if (ziele.Distinct().Count() < ziele.Count) throw new Ungueltig("Feld gilt_fuer nennt einen Wert doppelt");
        if (ziele.Count > 1 && ziele.Any(z => z is not (Bewerter.Worker or Bewerter.Server))) throw new Ungueltig("gilt_fuer als Liste geht nur für citrix-worker und server");
        // Mehr liest der Sammler auf einem gewöhnlichen Server nicht.
        if (ziele.Contains(Bewerter.Server) && bereich is not ("defender" or "version" or Zustand.Bereich or Ereignisse.Bereich)) throw new Ungueltig("server passt nur zu bereich: defender, version, zustand oder ereignis");
        return ziele;
    }

    private static void PruefeAdresse(string quelle)
    {
        if (!Uri.TryCreate(quelle, UriKind.Absolute, out var adresse) || adresse.Scheme != Uri.UriSchemeHttps) throw new Ungueltig("Quelle ist keine https-Adresse");
    }

    private static string? LiesEinzelheiten(Dictionary<string, YamlNode> f, string pfadDerRegel)
    {
        if (Text(f, "einzelheiten") is not { } pfad) return null;
        var teile = pfad.Split('/');
        return teile.Length >= 2 && !teile.Any(string.IsNullOrWhiteSpace) && teile[0] == pfadDerRegel.Split('/')[0] ? pfad
            : throw new Ungueltig("Feld einzelheiten braucht einen Pfad im gleichen Bereich wie pfad");
    }

    private static Ereignisbedingung LiesEreignis(Dictionary<string, YamlNode> f)
    {
        if (NurEinstellung.FirstOrDefault(f.ContainsKey) is { } fremd) throw new Ungueltig($"Feld {fremd} passt nicht zu einer Ereignisregel");
        if (LiesZiele(f, Ereignisse.Bereich) is not [Bewerter.Worker or Bewerter.Server]) throw new Ungueltig("Ereignisregeln gelten für citrix-worker oder server, nicht für beide");
        var ereignisse = Liste(f, "ereignis");
        if (ereignisse.Count == 0) throw new Ungueltig("Feld fehlt: ereignis");
        return new([.. ereignisse.Select(LiesId)], Wahl(f, "ab", Ab), f.ContainsKey("zaehlweise") ? Wahl(f, "zaehlweise", Zaehlweisen) : Zaehlweise.Summe,
            Text(f, "nicht_neben") is { } neben ? LiesId(neben) : null) { Protokoll = f.ContainsKey("protokoll") ? Wahl(f, "protokoll", Protokolle) : null };
    }

    private static Ausnahme LiesAusnahme(Dictionary<string, YamlNode> f, string quelle, DateOnly geprueftAm)
    {
        Wahl(f, "art", Gleichnamig("ausnahme"));
        var (code, textklasse) = (Text(f, "code"), Text(f, "textklasse"));
        // Ohne Einschränkung fiele das ganze Ereignis unbemerkt weg.
        if (code is null && textklasse is null) throw new Ungueltig("Eine Ausnahme braucht code oder textklasse");
        return new(Pflicht(f, "id"), LiesId(Pflicht(f, "ereignis")), code, textklasse, f.ContainsKey("nur_auf") ? Wahl(f, "nur_auf", Geraete) : null, quelle, geprueftAm);
    }

    private static EreignisId LiesId(string text) => Ereignis().Match(text) is { Success: true } m
        ? new(m.Groups[1].Value, int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture))
        : throw new Ungueltig($"Ereignis braucht die Form Quelle/ID: {text}");

    [GeneratedRegex(@"^(.*\S)/([0-9]{1,5})\z")]
    private static partial Regex Ereignis();

    private static Bedingung LiesBedingung(Dictionary<string, YamlNode> f, string vor)
    {
        var pfade = Liste(f, "pfad");
        if (pfade.Count == 0) throw new Ungueltig($"Feld fehlt: {vor}pfad");
        foreach (var p in pfade)
            if (p.Split('/') is not { Length: >= 2 } teile || teile.Any(string.IsNullOrWhiteSpace))
                throw new Ungueltig($"Pfad braucht die Form bereich/einstellung: {p}");

        var name = Pflicht(f, "vergleich", vor);
        var vergleich = Wahl(f, "vergleich", Vergleiche, vor);
        var soll = Liste(f, "sollwert");
        if (soll.Count == 0 && vergleich != Vergleich.Fehlt) throw new Ungueltig($"Feld fehlt: {vor}sollwert");
        if (vergleich is Vergleich.Mindestens or Vergleich.Hoechstens or Vergleich.Anzahl && soll.Count != 1)
            throw new Ungueltig($"{name} braucht genau einen Sollwert");
        if (vergleich == Vergleich.Anzahl && !AnzahlVorgabe().IsMatch(soll[0]))
            throw new Ungueltig("Sollwert für anzahl muss die Form 3, <=3 oder >=3 haben");
        if (f.ContainsKey("ausser") && vergleich is not (Vergleich.FehltMuster or Vergleich.NurMuster)) throw new Ungueltig("Feld ausser passt nur zu fehlt_muster und nur_muster");
        return new(pfade, vergleich, soll) { Ausser = Liste(f, "ausser") is { Count: > 0 } ausser ? ausser : null };
    }

    [GeneratedRegex(@"^(<=|>=)?[0-9]{1,6}\z")]
    private static partial Regex AnzahlVorgabe();

    private static Dictionary<string, YamlNode> FelderVon(YamlMappingNode knoten, string[] erlaubt, string vor)
    {
        var f = new Dictionary<string, YamlNode>(StringComparer.Ordinal);
        foreach (var (schluessel, wert) in knoten.Children)
        {
            var name = (schluessel as YamlScalarNode)?.Value ?? "?";
            if (!erlaubt.Contains(name)) throw new Ungueltig($"Unbekanntes Feld: {vor}{name}");
            f[name] = wert;
        }
        return f;
    }

    // Alle Werte bleiben Text: Aus der Version 2.10 darf nicht die Zahl 2.1 werden.
    private static string? Text(Dictionary<string, YamlNode> f, string feld) =>
        !f.TryGetValue(feld, out var k) ? null
        : k is not YamlScalarNode s ? throw new Ungueltig($"Feld {feld} darf keine Liste sein")
        : string.IsNullOrWhiteSpace(s.Value) ? null : s.Value.Trim();

    private static string Pflicht(Dictionary<string, YamlNode> f, string feld, string vor = "") =>
        Text(f, feld) ?? throw new Ungueltig($"Feld fehlt: {vor}{feld}");

    private static T Wahl<T>(Dictionary<string, YamlNode> f, string feld, Dictionary<string, T> werte, string vor = "")
    {
        var text = Pflicht(f, feld, vor);
        return werte.TryGetValue(text, out var wert) ? wert : throw new Ungueltig($"Unbekannter Wert für {vor}{feld}: {text}");
    }

    private static IReadOnlyList<string> Liste(Dictionary<string, YamlNode> f, string feld)
    {
        if (!f.TryGetValue(feld, out var k)) return [];
        if (k is not YamlSequenceNode liste) return Text(f, feld) is { } einzeln ? [einzeln] : [];
        return [.. liste.Children.Select(c => c is YamlScalarNode { Value: { Length: > 0 } wert }
            ? wert.Trim() : throw new Ungueltig($"Feld {feld} enthält einen leeren oder verschachtelten Eintrag"))];
    }

    private static Dictionary<string, string> Gleichnamig(params string[] werte) => werte.ToDictionary(w => w);
}
