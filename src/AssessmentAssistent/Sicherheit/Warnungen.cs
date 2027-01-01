using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Sicherheit;

/// <param name="SeitDemLesen">So viele der Lücken wurden erst nach dem Lesen bekannt.</param>
/// <param name="Schwere">Leer, solange alle Korrekturen noch in der Frist sind.</param>
/// <param name="Ungeprueft">Systeme, auf denen dieselbe Applikation nicht prüfbar ist.</param>
/// <param name="ImBefund">Die letzte Bewertung der Akte nennt das Produkt schon als Abweichung.</param>
public sealed record Warnung(string ProduktId, string Name, string Gelesen, string BehobenAb, int Luecken, int Ausgenutzt, int SeitDemLesen, IReadOnlyList<string> Worker, IReadOnlyList<string> Server, IReadOnlyList<string> Ungeprueft, Schwere? Schwere, bool ImBefund);

/// <param name="NichtPruefbar">Applikationen ohne Aussage.</param>
/// <param name="NichtGelesen">Systeme, deren Programme der Sammler nicht lesen konnte.</param>
/// <param name="Grund">Warum es zu diesem Kunden gar keine Aussage gibt.</param>
public sealed record Kundenwarnungen(long AkteId, string Kunde, DateTime? DatenVom, int WorkerGesamt, int ServerGesamt, int Applikationen, int NichtPruefbar, IReadOnlyList<string> NichtGelesen, IReadOnlyList<Warnung> Warnungen, string? Grund);

/// <param name="Grund">Leer, wenn geprüft.</param>
/// <param name="Neuste">Nur wenn es für alle Zweige dieselbe ist.</param>
public sealed record Bekannte(string Name, string Hersteller, bool Geprueft, string? Grund, string? Neuste, DateOnly? BekanntSeit, bool Neu, int Kunden);

public enum Aussage { Luecken, Keine, NichtPruefbar }

/// <param name="Teilweise">Warum sie auf einzelnen Systemen nicht prüfbar ist, obwohl es für andere eine Aussage gibt.</param>
/// <param name="LautNeuerListe">So viele Lücken ergäbe eine neue Bewertung mit der geladenen Liste, wenn es mehr sind als jetzt.</param>
/// <param name="Neuer">Je gelesene Version die neuere, falls es eine gibt.</param>
public sealed record Aktenapplikation(string Name, string Hersteller, IReadOnlyList<string> Versionen, IReadOnlyList<string> Worker, IReadOnlyList<string> Server, Aussage Aussage, string? Grund,
    int Luecken, IReadOnlyList<string> BetroffeneWorker, IReadOnlyList<string> BetroffeneServer, int SeitDemLesen, string? BehobenAb, string? Teilweise, int LautNeuerListe, IReadOnlyList<Versionszeile> Neuer);

/// <summary>Vergleicht auf dem Gerät die bekannten Applikationen aller Kunden mit der Sicherheitsliste. Gespeichert wird davon nichts.</summary>
public sealed class Warnungen(Datenbank db, Bewertungen bewertungen, Einstellungen einstellungen)
{
    public const int TageNeu = 7;
    internal const string NichtInDerListe = "steht nicht in der Sicherheitsliste";

    private static DateOnly Heute => DateOnly.FromDateTime(DateTime.Now);

    private IReadOnlyList<(Akte Akte, IReadOnlyList<SystemDaten> Systeme)> Lies() => db.Lesen(v => (IReadOnlyList<(Akte, IReadOnlyList<SystemDaten>)>)
        [.. Aktenablage.Alle(v).Select(a => (a, Importe.Daten(v, a.Id, Applikationen.Bereiche)))]);

    /// <summary>Warnungen je Kunde, die dringendsten zuerst. Abgeschlossene Akten fehlen.</summary>
    public IReadOnlyList<Kundenwarnungen> JeKunde(Programmgrundlage g)
    {
        var frist = einstellungen.Grenzwerte().LueckenTage;
        // Bei vielen grossen Kunden dauert das Rechnen Sekunden. Es gilt, bis sich Akten, Bewertungen, Liste, Frist oder der Tag ändern.
        var stand = string.Join('\n', db.Lesen(v => v.Lies("""
            SELECT json_array(a.id, a.name, a.stand, a.daten_vom, (SELECT json_group_array(id) FROM import WHERE akte_id=a.id), (SELECT MAX(id) FROM bewertung WHERE akte_id=a.id)) FROM akte a ORDER BY a.id
            """, r => r.GetString(0))).Prepend($"{db.Datei} {g.Pruefsumme} {frist} {Heute:O}"));
        if (_zuletzt is { } z && z.Stand == stand) return z.Kunden;
        IReadOnlyList<Kundenwarnungen> kunden = [.. Lies().Where(x => x.Akte.Stand != Aktenstand.Abgeschlossen).AsParallel().Select(x => JeKunde(g, x.Akte, x.Systeme, frist)).AsEnumerable()
            .OrderBy(k => k.Warnungen.Count == 0).ThenBy(k => k.Warnungen.Count == 0 || k.Warnungen[0].Schwere is null).ThenBy(k => k.Warnungen.FirstOrDefault()?.Schwere).ThenBy(k => k.Kunde, StringComparer.InvariantCultureIgnoreCase)];
        _zuletzt = new(stand, kunden);
        return kunden;
    }

    private sealed record Zuletzt(string Stand, IReadOnlyList<Kundenwarnungen> Kunden);
    private static volatile Zuletzt? _zuletzt;

    private Kundenwarnungen JeKunde(Programmgrundlage g, Akte akte, IReadOnlyList<SystemDaten> systeme, int frist)
    {
        var applikationen = Applikationsliste.Aus(systeme, g.Produkte);
        var (worker, server) = Programmpruefung.Anzahl(systeme);
        string[] nichtGelesen = [.. systeme.Where(s => Programmpruefung.Zaehlt(s) && !Programmpruefung.Gelesen(s)).Select(s => s.System).Distinct()];
        var grund = worker + server == 0 ? "Es ist kein Worker und kein Server gelesen" : applikationen.Count == 0 ? "Die Programme sind nicht gelesen" : g.Liste is null ? "Es ist keine Sicherheitsliste geladen" : null;
        var (gefunden, ohneAussage) = grund is null ? Programmpruefung.Warne(g.Produkte, g.Liste!, systeme, frist, Heute) : ([], new HashSet<string>());
        HashSet<string> schon = gefunden.Count == 0 ? [] : [.. (bewertungen.Programme(akte.Id)?.Offen ?? []).Where(z => z.Schwere is not null).Select(z => z.Id)];
        return new(akte.Id, akte.Name, akte.DatenVom, worker, server, applikationen.Count, applikationen.Count(a => Grund(g, a.ProduktId) is not null || (ohneAussage.Contains(a.ProduktId!) && !gefunden.Any(w => w.Zeile.Id == a.ProduktId))), nichtGelesen,
            [.. gefunden.Select(w => new Warnung(w.Zeile.Id, w.Zeile.Name, w.Zeile.Gelesen, w.Zeile.BehobenAb, w.Zeile.Luecken, w.Zeile.Ausgenutzt, w.SeitDemLesen, w.Zeile.Worker, w.Zeile.Server, w.Ungeprueft, w.Zeile.Schwere, schon.Contains(w.Zeile.Id)))], grund);
    }

    /// <summary>Alle Applikationen auf diesem Gerät, auch aus abgeschlossenen Akten. Kundennamen kommen nicht vor.</summary>
    public IReadOnlyList<Bekannte> Alle(Programmgrundlage g)
    {
        var seit = new Applikationen(db).BekanntSeit();
        var heute = Heute;
        return [.. Lies().AsParallel().AsOrdered().SelectMany(x => Applikationsliste.Aus(x.Systeme, g.Produkte)).AsEnumerable().GroupBy(a => a.ProduktId ?? "\n" + a.Schluessel[0]).Select(gruppe =>
        {
            var erste = gruppe.First();
            DateOnly[] tage = [.. gruppe.SelectMany(a => a.Schluessel).Distinct().Where(seit.ContainsKey).Select(s => seit[s])];
            DateOnly? bekannt = tage.Length == 0 ? null : tage.Min();
            var (grund, neuste) = (Grund(g, erste.ProduktId), g.Liste?.Produkte.FirstOrDefault(p => p.Id == erste.ProduktId)?.Neuste.Select(n => n.Version.ToString()).Distinct().ToArray());
            return new Bekannte(erste.Name, erste.Hersteller, grund is null, grund, neuste is [var eine] ? eine : null, bekannt, bekannt is { } b && heute.DayNumber - b.DayNumber <= TageNeu, gruppe.Count());
        }).OrderBy(b => b.Name, StringComparer.InvariantCultureIgnoreCase).ThenBy(b => b.Hersteller, StringComparer.InvariantCultureIgnoreCase)];
    }

    /// <summary>Alle Applikationen eines Kunden. Was sie ergaben, stammt aus der letzten Bewertung, wie die Befunde.</summary>
    public IReadOnlyList<Aktenapplikation> DerAkte(long id, Programmgrundlage g)
    {
        var (akte, systeme) = db.Lesen(v => (Aktenablage.Hole(v, id), Importe.Daten(v, id, Applikationen.Bereiche)));
        if (bewertungen.Aktuelle(id) is not { Programme: { } bild } bewertung) return [];
        var ergebnisse = bewertung.Ergebnisse.Where(e => e.Regel.Bereich == Programmpruefung.Bereich).ToDictionary(e => e.Regel.Id);
        var heute = g.Liste is { } liste && akte.Stand != Aktenstand.Abgeschlossen ? Programmpruefung.Warne(g.Produkte, liste, systeme, einstellungen.Grenzwerte().LueckenTage, Heute).Warnungen.ToDictionary(w => w.Zeile.Id) : [];
        // Eine neuere Liste kennt vielleicht Lücken, die schon am Lesetag bekannt waren. Ohne Hinweis stünde hier eine falsche Entwarnung
        var frist = einstellungen.Grenzwerte().LueckenTage;
        var neu = g.Liste is not null && akte.Stand != Aktenstand.Abgeschlossen && (bild.Pruefsumme != g.Pruefsumme || bild.Frist != frist)
            ? Programmpruefung.Pruefe(g.Produkte, g.Liste, g.Pruefsumme, systeme, frist).Bild.Offen.ToDictionary(z => z.Id, z => z.Luecken) : [];
        return [.. Applikationsliste.Aus(systeme, g.Produkte).Select(a =>
        {
            var produkt = g.Produkte.FirstOrDefault(p => p.Id == a.ProduktId);
            var (offen, ergebnis) = (bild.Offen.FirstOrDefault(z => z.Id == a.ProduktId), a.ProduktId is null ? null : ergebnisse.GetValueOrDefault(a.ProduktId));
            string? grund = bild.ListeVom is null ? "es war keine Sicherheitsliste geladen" : produkt is null ? NichtInDerListe : produkt.Weg == Produkt.NurHinweis ? produkt.Hinweis
                : ergebnis is null ? "seit dieser Bewertung neu in der App" : ergebnis.Status == Status.NichtAnwendbar ? "die genaue Version ist nicht gelesen" : ergebnis.Status == Status.NichtPruefbar ? ergebnis.Grund : null;
            var (aussage, danach) = (offen is not null ? Aussage.Luecken : grund is null ? Aussage.Keine : Aussage.NichtPruefbar, a.ProduktId is null ? default : heute.GetValueOrDefault(a.ProduktId));
            var teilweise = aussage == Aussage.NichtPruefbar ? "" : string.Join("; ", (ergebnis?.Einzeln ?? []).Where(e => e.Status is Status.NichtPruefbar or Status.NichtAnwendbar && a.Worker.Concat(a.Server).Contains(e.System))
                .GroupBy(e => e.Status == Status.NichtAnwendbar ? "die genaue Version ist nicht gelesen" : e.Grund).Select(x => $"{string.Join(", ", x.Select(e => e.System).Distinct())}: {x.Key}"));
            var laut = a.ProduktId is null ? 0 : neu.GetValueOrDefault(a.ProduktId);
            return new Aktenapplikation(a.Name, a.Hersteller, a.Versionen, a.Worker, a.Server, aussage, aussage == Aussage.NichtPruefbar ? grund : null, offen?.Luecken ?? 0, offen?.Worker ?? [], offen?.Server ?? [],
                danach.SeitDemLesen, danach.SeitDemLesen > 0 ? danach.Zeile.BehobenAb : null, teilweise.Length > 0 ? teilweise : null,
                laut > (offen?.Luecken ?? 0) ? laut : 0, [.. bild.Neuer.Where(n => produkt is not null && n.Name == produkt.Name)]);
        })];
    }

    private static string? Grund(Programmgrundlage g, string? id) => g.Produkte.FirstOrDefault(p => p.Id == id) is not { } p ? NichtInDerListe : p.Weg == Produkt.NurHinweis ? p.Hinweis
        : g.Liste is null ? "es ist keine Sicherheitsliste geladen" : g.Liste.Produkte.Any(x => x.Id == id) ? null : NichtInDerListe;
}
