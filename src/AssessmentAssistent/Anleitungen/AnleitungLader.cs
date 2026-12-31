using System.Text.RegularExpressions;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;
using YamlDotNet.RepresentationModel;

namespace AssessmentAssistent.Anleitungen;

/// <summary>Liest die Anleitungen. Ein Fehler darin verhindert den Start wie bei den Listen: Sie kommen mit der App.</summary>
public static partial class AnleitungLader
{
    internal const string Worker = "worker", Server = "server";

    /// <summary>Diese Werte kennt die App aus dem Befund.</summary>
    public const string System = "system", Dienst = "dienst", Programm = "programm", Eintrag = "eintrag", Konto = "konto";
    private static readonly string[] Werte = [System, Dienst, Programm, Eintrag, Konto];

    public static Anleitungssatz Laden(string ordner)
    {
        var alle = Directory.GetFiles(ordner, "*.yaml").Order(StringComparer.Ordinal).Select(p => Path.GetFileName(p)).Select(d => (Datei: d, Anleitung: Listen.Lies(ordner, d, Lies))).ToArray();
        if (alle.GroupBy(a => a.Anleitung.Id).FirstOrDefault(g => g.Count() > 1) is { } doppelt) throw new InvalidDataException($"{doppelt.Last().Datei}: Kennung {doppelt.Key} ist doppelt");
        if (alle.SelectMany(a => a.Anleitung.Regeln.Select(r => (Regel: r, a.Datei))).GroupBy(x => x.Regel).FirstOrDefault(g => g.Count() > 1) is { } zweimal)
            throw new InvalidDataException($"{zweimal.Last().Datei}: {zweimal.Key} gehört zu zwei Anleitungen");
        return new([.. alle.Select(a => a.Anleitung)]);
    }

    private static Anleitung Lies(YamlMappingNode w)
    {
        var f = Listen.Felder(w, "id", "regeln", "einleitung", "hersteller", "quellen", "schritte");
        Anleitungsquelle[] quellen = [.. Listen.Eintraege(f, "quellen").Select(q =>
        {
            var x = Listen.Felder(q, "adresse", "stand_der_quelle");
            var adresse = Listen.Pflicht(x, "adresse");
            return Herstellerseite.Ist(adresse) ? new Anleitungsquelle(adresse, Listen.Datum(x)) : throw new InvalidDataException($"Quelle ist keine erlaubte Herstellerseite: {adresse}");
        })];
        if (quellen.Length == 0) throw new InvalidDataException("Quelle fehlt");
        var regeln = Listen.Texte(f, "regeln");
        if (regeln.Length == 0) throw new InvalidDataException("Regeln fehlen");

        Anleitungsschritt[] schritte = [.. Listen.Eintraege(f, "schritte").Select(LiesSchritt)];
        if (schritte.GroupBy(s => s.Id).FirstOrDefault(g => g.Count() > 1) is { } doppelt) throw new InvalidDataException($"Schritt {doppelt.Key} ist doppelt");
        if (schritte.Zip(schritte.Skip(1)).Any(p => p.First.Phase > p.Second.Phase)) throw new InvalidDataException("Schritte stehen nicht in der Reihenfolge der Phasen");
        foreach (var (s, weiter) in schritte.SelectMany(s => s.Folgen.Where(x => x.Weiter is not null).Select(x => (s, x.Weiter!))))
        {
            var ziel = schritte.FirstOrDefault(z => z.Id == weiter) ?? throw new InvalidDataException($"{s.Id}: Unbekannter Schritt: {weiter}");
            if (ziel.NurFuer is not null && ziel.NurFuer != s.NurFuer) throw new InvalidDataException($"{s.Id}: Der Schritt {weiter} fällt für andere Systeme weg");
        }
        foreach (var fuer in new[] { Worker, Server })
            foreach (var phase in new[] { Phase.Beheben, Phase.Pruefen })
                if (!schritte.Any(s => s.Phase == phase && (s.NurFuer is null || s.NurFuer == fuer))) throw new InvalidDataException("Die Anleitung braucht je einen Schritt zu beheben und pruefen, für Worker und Server");
        return new(Kennung(Listen.Pflicht(f, "id")), regeln, Listen.Text(f, "einleitung"), Listen.Pflicht(f, "hersteller"), schritte, quellen);
    }

    private static Anleitungsschritt LiesSchritt(YamlMappingNode w)
    {
        var f = Listen.Felder(w, "id", "phase", "titel", "text", "punkte", "befehl", "art", "eingaben", "erwartet", "folgen", "risiko", "rueckweg", "nur_fuer", "wege");
        var id = Listen.Pflicht(f, "id");
        try
        {
            if (id == Anleitungsschritt.Kontrolle || id.StartsWith(ErsteVorsilbe, StringComparison.Ordinal)) throw new InvalidDataException("Kennung ist vergeben");
            Kennung(id);
            var phase = Listen.Pflicht(f, "phase") switch
            {
                "vorbereiten" => Phase.Vorbereiten, "ursache" => Phase.Ursache, "beheben" => Phase.Beheben, "pruefen" => Phase.Pruefen,
                var fremd => throw new InvalidDataException($"Unbekannte Phase: {fremd}"),
            };
            Eingabe[] eingaben = [.. Optional(f, "eingaben").Select(e => { var x = Listen.Felder(e, "name", "text"); return new Eingabe(Listen.Pflicht(x, "name"), Listen.Pflicht(x, "text")); })];
            Folge[] folgen = [.. Optional(f, "folgen").Select(e => { var x = Listen.Felder(e, "wenn", "dann", "weiter"); return new Folge(Listen.Pflicht(x, "wenn"), Listen.Pflicht(x, "dann"), Listen.Text(x, "weiter")); })];
            var (befehl, risiko, rueckweg) = (Listen.Text(f, "befehl"), Listen.Text(f, "risiko"), Listen.Text(f, "rueckweg"));
            var art = Art(f, befehl, eingaben);
            Weg[] wege = f.TryGetValue("wege", out var knoten) ? LiesWege(knoten, eingaben) : [];
            if (wege.Length > 0 && (phase != Phase.Beheben || befehl is not null || f.ContainsKey("punkte"))) throw new InvalidDataException("wege gehören zur Phase beheben und ersetzen befehl und punkte");
            if (eingaben.FirstOrDefault(e => !wege.Select(x => x.Befehl).Append(befehl).Any(b => b?.Contains($"{{{e.Name}}}", StringComparison.Ordinal) == true)) is { } ungenutzt) throw new InvalidDataException($"Eingabe ohne Platzhalter: {ungenutzt.Name}");
            if (wege.Any(x => x.Art == Befehlsart.Aendert && (risiko is null || (x.Rueckweg ?? rueckweg) is null))) throw new InvalidDataException("Ein Befehl, der ändert, braucht risiko und rueckweg");
            if (art == Befehlsart.Aendert && (risiko is null || rueckweg is null)) throw new InvalidDataException("Ein Befehl, der ändert, braucht risiko und rueckweg");
            var fuer = Listen.Text(f, "nur_fuer");
            if (fuer is not (null or Worker or Server)) throw new InvalidDataException($"Unbekannter Wert für nur_fuer: {fuer}");
            return new(id, phase, Listen.Pflicht(f, "titel"), Listen.Text(f, "text"), f.ContainsKey("punkte") ? Listen.Texte(f, "punkte") : [], befehl, art, eingaben, Listen.Text(f, "erwartet"), folgen, risiko, rueckweg, wege, fuer);
        }
        catch (InvalidDataException x) { throw new InvalidDataException($"{id}: {x.Message}"); }
    }

    private static Befehlsart? Art(Dictionary<string, YamlNode> f, string? befehl, Eingabe[] eingaben)
    {
        Befehlsart? art = Listen.Text(f, "art") switch { null => null, "liest" => Befehlsart.Liest, "aendert" => Befehlsart.Aendert, var fremd => throw new InvalidDataException($"Unbekannte Art: {fremd}") };
        if (befehl is null != art is null) throw new InvalidDataException("befehl und art gehören zusammen");
        if (befehl is not null) PruefeBefehl(befehl, art!.Value, eingaben);
        return art;
    }

    private static Weg[] LiesWege(YamlNode knoten, Eingabe[] eingaben)
    {
        var f = Listen.Felder(knoten as YamlMappingNode ?? throw new InvalidDataException("wege braucht je Weg einen Eintrag"), "gruppenrichtlinie", "intune", "lokal");
        Weg[] wege = [.. f.Select(w =>
        {
            var x = Listen.Felder(w.Value as YamlMappingNode ?? throw new InvalidDataException($"Weg {w.Key} ist leer"), "punkte", "befehl", "art", "rueckweg");
            var (befehl, punkte) = (Listen.Text(x, "befehl"), x.ContainsKey("punkte") ? Listen.Texte(x, "punkte") : []);
            if (befehl is null && punkte.Length == 0) throw new InvalidDataException($"Weg {w.Key} ist leer");
            return new Weg(w.Key switch { "gruppenrichtlinie" => Wegart.Gruppenrichtlinie, "intune" => Wegart.Intune, _ => Wegart.Lokal }, punkte, befehl, Art(x, befehl, eingaben), Listen.Text(x, "rueckweg"));
        }).OrderBy(w => w.Name)];
        return wege.Length > 1 ? wege : throw new InvalidDataException("wege braucht mindestens zwei Wege");
    }

    /// <summary>So beginnen die Kennungen aus <see cref="ErsteSchritte"/>.</summary>
    internal const string ErsteVorsilbe = "zuerst-";

    private static void PruefeBefehl(string befehl, Befehlsart art, Eingabe[] eingaben)
    {
        if (befehl.Any(char.IsControl)) throw new InvalidDataException("Ein Befehl hat eine Zeile");
        if (art == Befehlsart.Liest && !Lesebefehl.Ist(befehl)) throw new InvalidDataException("Der Befehl steht nicht auf der Liste der Befehle, die liest nur bedeuten");
        foreach (Match m in Platzhalter().Matches(befehl))
        {
            var name = m.Groups[1].Value;
            if (!Werte.Contains(name) && !eingaben.Any(e => e.Name == name)) throw new InvalidDataException($"Unbekannter Platzhalter: {m.Value}");
            // Die App setzt den Wert selbst in Anführungszeichen. In fremden würde er zu etwas anderem
            var (vor, nach) = (befehl[..m.Index], befehl[(m.Index + m.Length)..]);
            if (vor.Count(c => c == '\'') % 2 == 1 || vor.Count(c => c == '"') % 2 == 1 || !vor.EndsWith(' ') || (nach.Length > 0 && nach[0] is not (' ' or ')' or ','))) throw new InvalidDataException($"Der Platzhalter {m.Value} muss allein stehen");
        }
    }

    [GeneratedRegex(@"\{([a-z]+)\}")]
    private static partial Regex Platzhalter();

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*\z")]
    private static partial Regex Kennungsform();

    private static string Kennung(string id) => id.Length <= 60 && Kennungsform().IsMatch(id) ? id : throw new InvalidDataException("Kennung braucht die Form beispiel-1");

    private static IEnumerable<YamlMappingNode> Optional(Dictionary<string, YamlNode> f, string feld) => f.ContainsKey(feld) ? Listen.Eintraege(f, feld) : [];
}
