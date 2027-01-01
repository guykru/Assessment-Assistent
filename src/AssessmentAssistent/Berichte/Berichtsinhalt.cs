using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Berichte;

public enum Berichtsart { EineSeite, Voll }

/// <param name="Erfahrungswert">Die Vorgabe stammt von fleXunite, nicht vom Hersteller.</param>
/// <param name="Systeme">Betroffene Systeme. Auf «Eine Seite» leer.</param>
/// <param name="AkzeptiertWeil">Nur gesetzt, solange die Annahme gilt.</param>
/// <param name="Quelle">Nummer in den Quellen des Berichts, ab 1.</param>
public sealed record Berichtsbefund(string RegelId, string Titel, string Bereich, Schwere Schwere, string Begruendung, string Massnahme, string Gelesen, string Vorgabe,
    bool Erfahrungswert, int Betroffen, int Geprueft, IReadOnlyList<string> Systeme, string Luecken, string? AkzeptiertWeil, int Quelle, DateOnly GeprueftAm)
{
    /// <summary>Betroffene Konten, höchstens <see cref="HoechstensNamen"/>. Nie auf «Eine Seite». Fehlen sie, fehlt auch das Feld: So behalten ältere Berichte ihre Prüfsumme.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Einzelheiten { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int WeitereEinzelheiten { get; init; }

    /// <summary>Welche der betroffenen Systeme gewöhnliche Server sind. Hat die Regel nur Worker geprüft, fehlt das Feld: So behalten ältere Berichte ihre Prüfsumme.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Server { get; init; }

    /// <summary>Die Einzelheiten sind Ausnahmen von Richtlinien, keine Konten.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SindAusnahmen { get; init; }

    /// <summary>Vom Berater übernommene Vermutung der KI. Nur beim Befund im vollen Bericht. Fehlt sie, fehlt auch das Feld: So behalten ältere Berichte ihre Prüfsumme.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Analysebild? KiAnalyse { get; init; }

    public const int HoechstensNamen = 50;
}

/// <summary>Eine Regel ohne Abweichung. Auch «erfüllt» und «nicht prüfbar» lassen sich nur mit ID und Quelle nachprüfen.</summary>
/// <param name="Quelle">Nummer in den Quellen des Berichts, ab 1.</param>
/// <param name="Grund">Bei «nicht prüfbar» der Grund, bei «unter der Schwelle» die Menge, bei erfüllten Richtlinien die Ausnahmen.</param>
public sealed record Regelzeile(string Titel, string RegelId, int Quelle, DateOnly GeprueftAm, string Grund = "")
{
    /// <summary>Die Vorgabe stammt von fleXunite, nicht vom Hersteller. Trifft das nicht zu, fehlt das Feld: So behalten ältere Berichte ihre Prüfsumme.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Erfahrungswert { get; init; }
}

/// <param name="Umfang">Zum Beispiel «5 Worker», «3 von 5 Workern» oder «nicht gelesen».</param>
/// <param name="Zahlen">Leer, wenn es zu diesem Bereich keine bewertete Regel gibt.</param>
/// <param name="Einschraenkungen">Welche Systeme warum nicht oder nur teilweise gelesen sind. Auf «Eine Seite» leer.</param>
public sealed record Berichtsbereich(string Name, bool Gelesen, string Umfang, Zahlen? Zahlen, IReadOnlyList<Berichtsbefund> Abweichungen, IReadOnlyList<Regelzeile> NichtPruefbar,
    IReadOnlyList<Regelzeile> Erfuellt, IReadOnlyList<Regelzeile> NichtAnwendbar, IReadOnlyList<string> Einschraenkungen)
{
    /// <summary>Ereignisse, die vorkamen, aber seltener als die Schwelle. Gibt es keine, fehlt das Feld: So behalten ältere Berichte ihre Prüfsumme.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Regelzeile>? UnterSchwelle { get; init; }

    /// <summary>Nur bei «Programme»: die Sicherheitsliste oder dass keine geladen war. Sonst fehlt das Feld, wie die folgenden wegen der Prüfsumme.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Grundlage { get; init; }

    /// <summary>Tabellen unter den Befunden, nur bei «Programme».</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Auswertungsteil>? Auswertungen { get; init; }
}

/// <summary>Eine ungeprüfte Vermutung der KI, die der Berater übernommen hat.</summary>
public sealed record KiAbsatz(string Quelle, int Id, int Anzahl, int Worker, string Ursache, string Empfehlung);

/// <summary>Alles, was in einem Bericht steht. PDF und Word setzen nur diesen Inhalt um.</summary>
public sealed record Berichtsinhalt(Berichtsart Art, string Kunde, DateTime DatenVom, string Regelstand, DateTime BewertetAm, Schwellen Schwellen, Zahlen Zahlen,
    IReadOnlyList<Berichtsbefund> Gewaehlt, IReadOnlyList<Berichtsbereich> Bereiche, Stabilitaet? Stabilitaet, IReadOnlyList<KiAbsatz> Ki, IReadOnlyList<string> Quellen, bool Demo)
{
    private const int LaengsterName = 100;

    /// <summary>Das Kapitel «Umgebung und Betrieb». Fehlt es, fehlt auch das Feld: So behalten Berichte ohne das Kapitel ihre Prüfsumme.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Auswertungsteil>? Auswertungen { get; init; }

    /// <summary>Urheberhinweis zu den Angaben über Sicherheitslücken.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Listenhinweis { get; init; }

    public string Artname => Art == Berichtsart.EineSeite ? "Eine Seite" : "Voller Bericht";

    /// <summary>Ändert sich mit jeder Aussage des Berichts. Eine neue Bewertung mit gleichem Ergebnis zählt nicht als Änderung, die Warnfrist auch nicht: Sie steht in keinem Bericht.</summary>
    public string Pruefsumme()
    {
        static Schwellen OhneWarnfrist(Schwellen s) => s with { WarnfristTage = new Schwellen().WarnfristTage };
        var inhalt = Sichtbar() with { Zahlen = Zahlen.Frueher(), Bereiche = [.. Bereiche.Select(b => b with { Zahlen = b.Zahlen?.Frueher() })], BewertetAm = default, Schwellen = OhneWarnfrist(Schwellen), Stabilitaet = Stabilitaet is { } s ? s with { Schwellen = OhneWarnfrist(s.Schwellen) } : null };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(inhalt)));
    }

    /// <summary>«Eine Seite» zeigt zu einem Befund weder Wert noch Vorgabe noch Systeme, wohl aber, dass die Vorgabe von fleXunite stammt.</summary>
    internal Berichtsinhalt Sichtbar() => Art != Berichtsart.EineSeite ? this
        : this with { Gewaehlt = [.. Gewaehlt.Select(b => b with { Gelesen = "", Vorgabe = "", Luecken = "", AkzeptiertWeil = null, Betroffen = 0, Geprueft = 0, Erfahrungswert = Berichtstexte.NenntErfahrungswert(b) })] };

    public string Dateiname(string endung) => Dateiname(Kunde, Artname, DateOnly.FromDateTime(DatenVom), endung, Demo);

    internal static string Dateiname(string kunde, string art, DateOnly tag, string endung, bool demo)
    {
        // Was Windows in Dateinamen nicht erlaubt, unabhängig vom System, auf dem die App läuft.
        var name = string.Concat(kunde.Take(LaengsterName).Select(z => char.IsControl(z) || char.IsSurrogate(z) || "\\/:*?\"<>|".Contains(z) ? '_' : z));
        return $"{(demo ? "DEMO " : "")}{name} - {art} - {tag:yyyy-MM-dd}.{endung}";
    }
}

public sealed class Berichtssammler(Datenbank db, KiHinweise ki, Listen listen)
{
    private static readonly Dictionary<string, string> Namen = new()
    {
        ["defender"] = "Defender", ["fslogix"] = "FSLogix", ["version"] = "Versionen", [Zustand.Bereich] = "Zustand", [Verbindungen.Bereich] = "Verbindungen", [Absicherung.Bereich] = "Absicherung", [Verbindungsfehler.Bereich] = "Citrix", ["programm"] = "Programme", ["ereignis"] = "Ereignisse", ["ad"] = "Active Directory", ["entra"] = "Entra ID",
    };

    internal static string Name(string bereich) => Namen.GetValueOrDefault(bereich, bereich);

    public Berichtsinhalt Sammle(long akteId, Berichtsart art) => db.Lesen(v =>
    {
        var akte = Aktenablage.Hole(v, akteId);
        var bewertung = VerlangeBewertung(v, akteId);
        var (befunde, systeme, auswahl) = (Bearbeitungen.Befunde(v, akteId), Importe.Daten(v, akteId), Bearbeitungen.Gewaehlt(v, akteId));
        var voll = art == Berichtsart.Voll;
        if (!voll) VerlangeAuswahl(befunde, auswahl);

        var quellen = new List<string>();
        int Nummer(string quelle)
        {
            var nummer = quellen.IndexOf(quelle) + 1;
            if (nummer == 0) { quellen.Add(quelle); nummer = quellen.Count; }
            return nummer;
        }
        Regelzeile Nenne(Befund b) => new(Sauber(b.Titel), b.Ergebnis.Regel.Id, Nummer(b.Ergebnis.Regel.Quelle), b.Ergebnis.Regel.GeprueftAm,
            Ereignisse.MengeUnterSchwelle(b.Ergebnis) is { } menge ? menge
            : b.Ergebnis.Status == Status.NichtPruefbar ? Sauber(b.Ergebnis.Grund)
            : b.Ergebnis is { Status: Status.Erfuellt, Weggelassen.Count: > 0 } ? Sauber(b.Ergebnis.Gelesen)
            : b.Ergebnis is { Status: Status.Erfuellt, Einzelheiten: { Count: > 0 } ausnahmen } && Mandant.NenntAusnahmen(b.Ergebnis.Regel) ? Berichtstexte.Ausnahmen + Sauber(string.Join("; ", ausnahmen)) : "")
        { Erfahrungswert = b.Ergebnis.Regel.Erfahrungswert || Ereignisse.MengeUnterSchwelle(b.Ergebnis) is not null };
        Berichtsbefund Setze(Befund b)
        {
            var regel = b.Ergebnis.Regel;
            var nummer = Nummer(regel.Quelle);
            string[]? namen = !voll || b.Ergebnis.Status != Status.Abweichend ? null
                : b.Ergebnis.Luecken is { Count: > 0 } luecken ? [.. luecken.Take(HoechstensLuecken).Select(l => l.Cve + (l.Ausgenutzt ? " (ausgenutzt)" : ""))]
                : b.Ergebnis.Einzelheiten is { Count: > 0 } liste ? [.. liste.Take(Berichtsbefund.HoechstensNamen).Select(Sauber)] : null;
            return new(regel.Id, Sauber(b.Titel), Namen[regel.Bereich], regel.Schwere, Sauber(b.Begruendung), Sauber(b.Massnahme), Sauber(Worte.Gelesen(b.Ergebnis)),
                Sauber(regel.Pruefung is not null ? Worte.Soll(regel) : regel.Programm is { } programm ? Vorgabetext.Aus(programm, b.Ergebnis.BehobenAb) : Vorgabetext.Aus(regel, bewertung.Schwellen)), regel.Erfahrungswert || regel.Ereignis is not null,
                b.Ergebnis.Betroffen, b.Ergebnis.Geprueft,
                voll ? [.. b.Ergebnis.Einzeln.Where(e => e.Status == Status.Abweichend).Select(e => Sauber(e.System))] : [],
                voll ? Sauber(b.Ergebnis.Grund) : "", b.Akzeptiert ? Sauber(b.AkzeptiertWeil!) : null, nummer, regel.GeprueftAm)
            { Einzelheiten = namen, WeitereEinzelheiten = namen is null ? 0 : (b.Ergebnis.Luecken is null ? b.Ergebnis.EinzelheitenGesamt : b.Ergebnis.LueckenGesamt) - namen.Length, Server = voll && b.Ergebnis.Einzeln.Any(e => e.Rolle is not null) ? [.. b.Ergebnis.Einzeln.Where(e => e is { Status: Status.Abweichend, Rolle: "Server" }).Select(e => Sauber(e.System))] : null,
                SindAusnahmen = namen is not null && Mandant.NenntAusnahmen(regel) };
        }

        var analysen = voll ? KiAnalysen.Uebernommene(v, akteId).ToDictionary(a => a.RegelId, Fuer) : [];
        var (programme, abgewaehlt) = (bewertung.Programme, Berichtswahl.Abgewaehlt(v, akteId));
        // «Eine Seite» trägt nur, was darauf steht. Sonst gälte sie nach jeder anderen Änderung als veraltet.
        Berichtsbereich[] bereiche = [.. Uebersicht.Bereiche(befunde, systeme).Select(z =>
        {
            Befund[] Mit(Status s) => voll ? [.. befunde.Where(b => b.Ergebnis.Regel.Bereich == z.Bereich && b.Ergebnis.Status == s)] : [];
            // «Trifft nicht zu» wäre falsch, wenn das Ereignis vorkam.
            var selten = Mit(Status.Erfuellt).Where(b => Ereignisse.MengeUnterSchwelle(b.Ergebnis) is not null).ToArray();
            var bild = z.Bereich == Programmpruefung.Bereich ? programme : null;
            var tabellen = voll && bild is not null ? Auswertungskapitel.Programme(bild, Programmpruefung.Anzahl(systeme), akte.DatenVom!.Value, abgewaehlt) : [];
            return new Berichtsbereich(Namen[z.Bereich], z.Gelesen, Umfang(z.Bereich, systeme) + (z.Gelesen && bild is { ListeVom: null } ? Berichtstexte.LueckenUngeprueft : ""), z.Zahlen,
                [.. Mit(Status.Abweichend).OrderBy(b => b.Ergebnis.Regel.Schwere).ThenBy(b => b.Ergebnis.Regel.Id, StringComparer.Ordinal).Select(b => Setze(b) with { KiAnalyse = analysen.GetValueOrDefault(b.Ergebnis.Regel.Id) })],
                // Fehlt das ganze Verzeichnis oder die Sicherheitsliste, sagt das ein Satz. Jede Regel einzeln zu nennen, hilft niemandem.
                [.. (z.Bereich is "ad" or "entra" or Verbindungsfehler.Bereich && !z.Gelesen) || bild is { ListeVom: null } ? [] : Mit(Status.NichtPruefbar).Select(Nenne)], [.. Mit(Status.Erfuellt).Except(selten).Select(Nenne)], [.. Mit(Status.NichtAnwendbar).Select(Nenne)],
                voll ? Einschraenkungen(z.Bereich, systeme) : []) { UnterSchwelle = selten.Length > 0 ? [.. selten.Select(Nenne)] : null, Grundlage = voll && bild is not null ? Berichtstexte.Grundlage(bild.ListeVom) : null, Auswertungen = tabellen.Count > 0 ? tabellen : null };
        })];
        Berichtsbefund[] gewaehlt = [.. auswahl.Select(id => Setze(befunde.Single(b => b.Ergebnis.Regel.Id == id)))];

        var stabilitaet = Uebersicht.Stabilitaet(befunde, systeme, bewertung.Schwellen);
        if (stabilitaet is not null)
            stabilitaet = stabilitaet with { Oben = voll ? [.. stabilitaet.Oben.Select(h => h with { Text = Sauber(h.Text), Modul = Sauber(h.Modul) })] : [] };

        IReadOnlyList<Auswertungsteil> auswertungen = [];
        if (voll)
        {
            // Ab dem Tag der Bewertung gerechnet, sonst gälte jeder Bericht am nächsten Tag als veraltet.
            var (stichtag, grenzwerte) = (DateOnly.FromDateTime(bewertung.Am.ToLocalTime()), bewertung.Grenzwerte ?? Einstellungen.Grenzwerte(v));
            var benutzt = bewertung.Listen ?? listen;
            auswertungen = [.. Auswertungskapitel.Umgebung(Umgebungsbild.Berechne(systeme, benutzt, grenzwerte, stichtag), benutzt, grenzwerte, stichtag, abgewaehlt, Nummer),
                .. Auswertungskapitel.Betrieb(Betriebsbild.Berechne(systeme, grenzwerte), grenzwerte, abgewaehlt, Nummer, befunde.Any(b => b.Ergebnis.Regel.Bereich == Verbindungsfehler.Bereich))];
        }

        return new Berichtsinhalt(art, Sauber(akte.Name), akte.DatenVom!.Value, bewertung.Regelstand, bewertung.Am, bewertung.Schwellen, Zahlen.Aus(befunde), gewaehlt, bereiche, stabilitaet,
            voll ? [.. ki.Offene(v, akteId).Where(o => o.Hinweis is { Uebernommen: true })
                .Select(o => new KiAbsatz(Sauber(o.Quelle), o.Id, o.Anzahl, o.Worker, Sauber(o.Hinweis!.Ursache), Sauber(o.Hinweis.Empfehlung)))] : [],
            quellen, db.IstDemo) { Auswertungen = auswertungen.Count > 0 ? auswertungen : null, Listenhinweis = voll && programme?.Hinweis is { Length: > 0 } hinweis ? Sauber(hinweis) : null };
    });

    /// <summary>Nur was im Bericht steht. Sonst gälte er nach einer weiteren Nachfrage als veraltet.</summary>
    private static Analysebild Fuer(Analysebild a)
    {
        Beleg[] Belege(IReadOnlyList<Beleg> belege) => [.. belege.Select(b => b with { Text = Sauber(b.Text) })];
        return a with
        {
            Id = 0, Angaben = [.. a.Angaben.Select(x => x with { Text = Sauber(x.Text) })], Namen = [], Fragen = [],
            Analyse = new([.. a.Analyse.Ursachen.Select(u => new Ursache(Sauber(u.Titel), Belege(u.Dafuer), Belege(u.Dagegen), Sauber(u.Pruefen), Sauber(u.Bedeutung)))], [.. a.Analyse.Fehlt.Select(Sauber)], Sauber(a.Analyse.Zusammenfassung)),
        };
    }

    internal static Bewertung VerlangeBewertung(SqliteConnection v, long akteId) => Bewertungen.Aktuelle(v, akteId) ?? throw new Abgelehnt(409, Bewertungen.Fehlt);

    /// <summary>Ein Vorschlag der App gehört nicht ungeprüft vor den Kunden.</summary>
    internal static void VerlangeAuswahl(IReadOnlyList<Befund> befunde, IReadOnlyCollection<string> auswahl)
    {
        if (auswahl.Count == 0 && befunde.Any(b => b.Offen)) throw new Abgelehnt(409, "Bitte zuerst Befunde wählen.");
    }

    private static string Umfang(string bereich, IReadOnlyList<SystemDaten> systeme)
    {
        SystemDaten[] alle = [.. systeme.Where(s => Uebersicht.Teile(bereich).Any(s.Bereiche.ContainsKey))];
        var gelesen = alle.Count(s => Uebersicht.Gelesen(bereich, s));
        if (gelesen == 0) return "nicht gelesen";
        var teilweise = alle.Count(s => Uebersicht.Teilweise(bereich, s));
        if (bereich == "entra") return teilweise > 0 ? "teilweise gelesen" : "gelesen";
        var (eins, viele, dativ) = alle.All(s => s.Modus == "Worker") ? ("Worker", "Worker", "Workern") : ("System", "Systeme", "Systemen");
        return (gelesen < alle.Length ? $"{gelesen} von {alle.Length} {dativ}" : $"{gelesen} {(gelesen == 1 ? eins : viele)}")
            + (teilweise == 0 ? "" : gelesen == 1 ? ", nur teilweise gelesen" : $", davon {teilweise} nur teilweise gelesen");
    }

    private const int HoechstensGenannt = 5;
    /// <summary>Alle Lücken eines Browsers füllten Seiten. Die schwersten stehen zuoberst.</summary>
    private const int HoechstensLuecken = 10;

    /// <summary>Gleiche Gründe stehen einmal da, mit den Namen der Systeme.</summary>
    private static string[] Einschraenkungen(string bereich, IReadOnlyList<SystemDaten> systeme) => bereich == Mandant.Einstellungen ? ZumMandanten(systeme) :
        [.. systeme.Where(s => s.Bereiche.TryGetValue(bereich, out var b) && b.Status != Bereichsstand.Gelesen && b.Grund.Length > 0).GroupBy(s => s.Bereiche[bereich].Grund)
            .Select(g => $"{(g.Count() > HoechstensGenannt ? $"{g.Count()} Systeme" : string.Join(", ", g.Select(s => s.System)))}: {Sauber(g.Key)}")];

    /// <summary>Statt des Systems steht der Teil da. Fehlen beide aus demselben Grund, genügt der Grund.</summary>
    private static string[] ZumMandanten(IReadOnlyList<SystemDaten> systeme)
    {
        var offen = systeme.SelectMany(s => new (string Teil, string Bereich)[] { ("Einstellungen", Mandant.Einstellungen), ("Rollen", Mandant.Rollen) }
            .Select(t => (t.Teil, Grund: s.Bereiche.TryGetValue(t.Bereich, out var b) && b.Status != Bereichsstand.Gelesen ? b.Grund : ""))).Where(t => t.Grund.Length > 0);
        return [.. offen.GroupBy(t => t.Grund).Select(g => (g.Count() > 1 ? "" : g.First().Teil + ": ") + Sauber(g.Key))];
    }

    /// <summary>Entfernt Zeichen, die Word und PDF nicht kennen. Texte aus Ereignissen und eingefügte Texte können sie enthalten.</summary>
    internal static string Sauber(string text)
    {
        var rein = new System.Text.StringBuilder(text.Length);
        foreach (var r in text.ReplaceLineEndings("\n").EnumerateRunes())
            if (r.Value is '\t' or 0x1680 or 0x3000) rein.Append(' ');
            else if (System.Text.Rune.GetUnicodeCategory(r) == System.Globalization.UnicodeCategory.Format || r.Value is 0x200B or (>= 0xFE00 and <= 0xFE0F)) continue; // unsichtbar
            else if (r.Value == '\n' || !(System.Text.Rune.IsControl(r) || r.Value is 0xFFFE or 0xFFFF)) rein.Append(r);
        return rein.ToString();
    }
}
