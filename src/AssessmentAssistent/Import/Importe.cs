using System.Text.RegularExpressions;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Import;

/// <param name="NeueSysteme">Systeme, die es in der Akte in dieser Rolle noch nicht gab. Der eigene Server zählt einmal, auch wenn er in zwei Rollen im ZIP steht.</param>
/// <param name="Systeme">Alle Systeme aus dem ZIP. Zusammen mit dem Kunden fällt so ein Import am falschen Ort auf.</param>
public sealed record Importergebnis(string Modus, int NeueSysteme, IReadOnlyList<string> Ersetzt, IReadOnlyList<string> FehlendeModi, string Kunde, IReadOnlyList<string> Systeme)
{
    /// <summary>Nur bei einer Kontrolle: So viele Bereiche hat sie ersetzt.</summary>
    public int? Bereiche { get; init; }

    /// <summary>Was die Kontrolle nicht lesen konnte, je System mit Grund.</summary>
    public IReadOnlyList<string> NichtGelesen { get; init; } = [];

    /// <summary>Applikationen, die bisher in keiner Akte vorkamen.</summary>
    public IReadOnlyList<string> NeueApplikationen { get; init; } = [];

    /// <summary>Die Akte kennt von diesen Systemen schon einen neueren Stand. Nur die Ereignisse kamen dazu.</summary>
    public IReadOnlyList<string> Ergaenzt { get; init; } = [];

    /// <summary>Diese Systeme antworteten nicht. Ihr letzter gelesener Stand bleibt.</summary>
    public IReadOnlyList<string> NichtErreichbar { get; init; } = [];
}

/// <param name="Grund">Warum von diesem System gar nichts gelesen wurde, sonst leer.</param>
public sealed record Importsystem(string Name, string Rolle, string Grund)
{
    /// <summary>Die übrigen Angaben stammen aus einem neueren Import.</summary>
    public bool NurEreignisse { get; init; }
}

/// <param name="Systeme">Nur die noch geltenden. Was ein späterer Import ersetzt hat, gibt es nicht mehr. Geordnet nach Rolle und Name.</param>
/// <param name="Sammler">Version des Sammlers, der das ZIP geschrieben hat. Leer, wenn das ZIP keine nennt.</param>
public sealed record Importzeile(long Id, string Modus, IReadOnlyList<Importsystem> Systeme, DateTime Beginn, DateTime Importiert, string Sammler)
{
    /// <summary>Las nur einzelne Bereiche. Die Systeme gehören weiter zu ihrem ersten Import.</summary>
    public bool Kontrolle { get; init; }

    /// <summary>Den Rest ersetzt ein neueres ZIP, oder er wurde nie übernommen. Nur die Ereignisse zählen noch mit.</summary>
    public bool NurEreignisse { get; init; }
}

public sealed class Importe(Datenbank db)
{
    /// <summary>Übernimmt ein ZIP ganz oder gar nicht. Von jedem System gilt nur der zuletzt importierte Stand, als Verwaltungsserver und als Worker oder Server getrennt.</summary>
    /// <param name="satz">Bewertet im selben Schritt neu: Scheitert das, bleibt auch der alte Stand der Daten.</param>
    public Importergebnis Importieren(long akteId, ZipInhalt zip, bool ersetzen, Regelsatz? satz = null) => db.Schreiben(v =>
    {
        var akte = Aktenablage.Hole(v, akteId);
        if (akte.Stand == Aktenstand.Abgeschlossen) throw new Abgelehnt(409, "Die Akte ist abgeschlossen. Es lässt sich nichts mehr importieren.");
        if (v.Lies("SELECT 1 FROM import WHERE akte_id=$1 AND sha256=$2", _ => 0, akteId, zip.Sha256).Count > 0)
            throw new Abgelehnt(409, "Dieses ZIP ist schon importiert.");

        if (zip.Kontrolle) return Kontrollieren(v, akte, zip, satz);

        var vorher = Systeme(v, akteId);
        long? Alt(SystemDaten s) => vorher.Where(a => a.Name.Equals(s.System, StringComparison.OrdinalIgnoreCase) && a.Art == Art(s.Modus)).Select(a => (long?)a.Id).FirstOrDefault();
        // Ein älterer Abend ergänzt nur. Das neuste Datum zählt: Auch ein einzelner Bereich aus einer Kontrolle ginge sonst verloren
        SystemDaten[] aelter = [.. zip.Systeme.Where(s => Alt(s) is { } id && Neuster(v, id) > zip.Beginn)];
        // Antwortete ein System zuletzt nicht, gilt sein letzter gelesener Stand, egal in welcher Reihenfolge die ZIPs kommen
        SystemDaten[] nachgeholt = [.. aelter.Where(s => !OhneWerte(s) && !HatWerte(v, Alt(s)!.Value))], ergaenzt = [.. aelter.Except(nachgeholt)];
        SystemDaten[] stumm = [.. zip.Systeme.Except(ergaenzt).Where(s => Alt(s) is { } id && OhneWerte(s) && HatWerte(v, id))];
        SystemDaten[] neu = [.. zip.Systeme.Except(ergaenzt).Except(stumm)];
        var mitEreignissen = ergaenzt.Where(s => s.Daten.ContainsKey(Ereignisse.Bereich)).ToArray();
        var versuche = nachgeholt.ToDictionary(s => s, s => v.Lies("SELECT s.import_id, COALESCE((SELECT grund FROM bereich WHERE system_id=s.id AND grund<>'' ORDER BY name LIMIT 1), '') FROM system s WHERE s.id=$1", r => (Import: r.GetInt64(0), Grund: r.GetString(1)), Alt(s)!.Value).Single());
        if (neu.Length == 0 && stumm.Length == 0 && mitEreignissen.Length == 0) throw new Abgelehnt(409, "Die Akte enthält schon neuere Angaben als dieses ZIP. Es wurde nichts ersetzt.");
        if (neu.Length == 0 && stumm.Length == 0 && NeusterAbend(v, akteId) is { } neuster && zip.Beginn < neuster.AddDays(-Ereignisverlauf.HoechstensTage))
            throw new Abgelehnt(409, $"Das ZIP vom {Tag(zip.Beginn)} ist mehr als {Ereignisverlauf.HoechstensTage} Tage älter als der neuste Abend in der Akte. Seine Ereignisse zählen nicht mehr mit.");

        var alte = Ersetzte(v, akteId, zip with { Systeme = neu });
        string[] ersetzt = [.. alte.Select(a => a.Name).Distinct()], namen = [.. zip.Systeme.Select(s => s.System).Distinct().Order(StringComparer.Ordinal)];
        if (!ersetzen && Ersetzte(v, akteId, zip with { Systeme = [.. neu.Except(nachgeholt)] }).Count > 0) throw new Abgelehnt(409, "Diese Systeme sind schon in der Akte.", ersetzt);
        foreach (var (id, _, _) in alte) v.Fuehre("DELETE FROM system WHERE id=$1", id);

        var import = NeuerImport(v, akteId, zip);
        Speichern(v, import, zip, neu);
        foreach (var s in neu.Concat(mitEreignissen)) MerkeAbend(v, import, s.System, s.Modus, zip);
        foreach (var (s, versuch) in versuche)
            v.Fuehre("UPDATE bereich SET versuch_id=$2, versuch_grund=$3 WHERE system_id=(SELECT id FROM system WHERE import_id=$1 AND name=$4 AND rolle=$5)", import, versuch.Import, versuch.Grund, s.System, s.Modus);
        foreach (var s in stumm)
            foreach (var (bereich, stand) in s.Bereiche)
                v.Fuehre("UPDATE bereich SET versuch_id=$3, versuch_grund=$4 WHERE system_id=$1 AND name=$2", Alt(s)!.Value, bereich, import, stand.Grund);
        Verfallen(v, akteId);
        Aufraeumen(v, akteId);
        // Ein nachgereichter Abend kann zeigen, dass der Fehler nach dem Beheben noch vorkam. Die nächste Bewertung entscheidet neu
        if (mitEreignissen.Length > 0) Behebungen.VergissBehoben(v, akteId);

        var modi = FuehreNach(v, akte);
        // Nur vom Verwaltungsserver selbst gäbe es fast nur Lücken zu zeigen
        if (!Bewertbar(v, akteId)) { if (alte.Count > 0) OhneBewertung(v, akteId); }
        else if (satz is not null) Bewertungen.Bewerten(v, akteId, satz);
        return new Importergebnis(zip.Modus, namen.Except(vorher.Select(a => a.Name), StringComparer.OrdinalIgnoreCase).Count(), ersetzt,
            Fehlende(modi, zip), akte.Name, namen) { NeueApplikationen = Applikationen.Abgleichen(v, satz?.Programme?.Produkte), Ergaenzt = Namen(mitEreignissen), NichtErreichbar = Namen(stumm.Concat(aelter.Where(s => OhneWerte(s) && HatWerte(v, Alt(s)!.Value)))) };
    });

    private static string[] Namen(IEnumerable<SystemDaten> systeme) => [.. systeme.Select(s => s.System).Distinct().Order(StringComparer.Ordinal)];
    private static bool OhneWerte(SystemDaten s) => s.Bereiche.Values.All(b => b.Status == Bereichsstand.NichtGelesen);
    private static bool HatWerte(SqliteConnection v, long system) => v.Lies("SELECT 1 FROM bereich WHERE system_id=$1 AND status<>$2 LIMIT 1", _ => 0, system, Bereichsstand.NichtGelesen).Count > 0;

    private static DateTime Neuster(SqliteConnection v, long system) =>
        v.Lies("SELECT MAX(COALESCE(n.beginn, i.beginn)) FROM system s JOIN import i ON i.id=s.import_id LEFT JOIN bereich b ON b.system_id=s.id LEFT JOIN import n ON n.id=b.import_id WHERE s.id=$1", r => r.Zeit(0), system).Single();

    // ---------- Abende ----------

    private static bool MerkeAbend(SqliteConnection v, long import, string system, string modus, ZipInhalt zip) =>
        zip.Dateien.TryGetValue(SammlerZip.DatenPfad(system, Ereignisse.Bereich), out var inhalt) && zip.Systeme.Any(s => s.System == system && s.Modus == modus && s.Daten.ContainsKey(Ereignisse.Bereich))
            && v.Fuehre("INSERT INTO abend(import_id, system, art, beginn, inhalt) VALUES($1, $2, $3, $4, $5)", import, system, Art(modus), zip.Beginn.AlsText(), inhalt) > 0;

    /// <summary>Was ausserhalb des längsten Zeitraums liegt, zählt nie mehr mit. Es sind Daten des Kunden, darum bleiben sie nicht liegen.</summary>
    private static void Verfallen(SqliteConnection v, long akteId)
    {
        if (NeusterAbend(v, akteId) is { } neuster)
            v.Fuehre("DELETE FROM abend WHERE import_id IN (SELECT id FROM import WHERE akte_id=$1) AND beginn<$2", akteId, neuster.AddDays(-Ereignisverlauf.HoechstensTage).AlsText());
    }

    private static DateTime? NeusterAbend(SqliteConnection v, long akteId) =>
        v.Lies("SELECT a.beginn FROM abend a JOIN import i ON i.id=a.import_id WHERE i.akte_id=$1 ORDER BY a.beginn DESC LIMIT 1", r => r.Zeit(0), akteId) is [var neuster] ? neuster : null;

    /// <summary>Akten von früher: Was sie an Ereignissen haben, wird zum ersten Abend.</summary>
    internal static void UebernimmAbende(SqliteConnection v) => v.Fuehre($"""
        INSERT INTO abend(import_id, system, art, beginn, inhalt)
          SELECT r.import_id, s.name, CASE {Rolle} WHEN 'Server' THEN 'Worker' ELSE {Rolle} END, n.beginn, r.inhalt
            FROM rohdatei r JOIN system s ON s.id=r.system_id JOIN import i ON i.id=s.import_id JOIN import n ON n.id=r.import_id
              JOIN bereich b ON b.system_id=s.id AND b.name='{Ereignisse.Bereich}' AND b.status<>'{Bereichsstand.NichtGelesen}'
            WHERE lower(r.pfad)=lower('systeme/' || s.name || '/{Ereignisse.Bereich}.json')
        """);

    /// <summary>Wer gerade auf dem Verwaltungsserver gelesen hat, soll nicht hören, dass der Verwaltungsserver fehlt.</summary>
    private static string[] Fehlende(string[] modi, ZipInhalt zip) => [.. SammlerZip.Modi.Except(modi).Where(m => m != zip.Modus)];

    /// <summary>Fragt nach, bevor ein ZIP vermutlich am falschen Ort landet oder die Zeiten durcheinanderbringt.</summary>
    public void PruefeHerkunft(long akteId, ZipInhalt zip) => db.Lesen(v =>
    {
        if (v.Lies("SELECT a.name FROM import i JOIN akte a ON a.id=i.akte_id WHERE i.sha256=$1 AND a.id<>$2 LIMIT 1", r => r.GetString(0), zip.Sha256, akteId).SingleOrDefault() is { } anderer)
            throw new Abgelehnt(409, $"Dieses ZIP ist schon bei «{anderer}» importiert.", rueckfrage: true);
        // Einen Tag Spielraum wegen anderer Zeitzonen
        if (zip.Beginn > DateTime.Now.AddDays(1)) throw new Abgelehnt(409, $"Das ZIP trägt ein Datum in der Zukunft ({Tag(zip.Beginn)}). Vermutlich geht die Uhr des gelesenen Systems falsch. Spätere Importe gälten dann als älter.", rueckfrage: true);
        return true;
    });

    /// <summary>Ob sich eine Bewertung lohnt: ein Worker, ein gelesener Server, das Active Directory oder Entra ID.</summary>
    internal static bool Bewertbar(SqliteConnection v, long akteId) => v.Lies($"""
        SELECT 1 FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1 AND ({Rolle}='Worker'
          OR EXISTS (SELECT 1 FROM bereich b WHERE b.system_id=s.id AND b.status<>'{Bereichsstand.NichtGelesen}' AND ({Rolle} IN ('Server', 'EntraId') OR b.name='ad'))) LIMIT 1
        """, _ => 0, akteId).Count > 0;

    /// <summary>Bereiche, die mindestens ein System geliefert hat.</summary>
    internal static HashSet<string> GeleseneBereiche(SqliteConnection v, long akteId) =>
        [.. v.Lies($"SELECT DISTINCT b.name FROM bereich b JOIN system s ON s.id=b.system_id JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1 AND b.status<>'{Bereichsstand.NichtGelesen}'", r => r.GetString(0), akteId)];

    private static string Tag(DateTime zeit) => zeit.ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Ein ZIP, von dem nichts mehr gilt, verschwindet ganz.</summary>
    private static void Aufraeumen(SqliteConnection v, long akteId)
    {
        v.Fuehre("""
            DELETE FROM import WHERE akte_id=$1 AND NOT EXISTS (SELECT 1 FROM system WHERE import_id=import.id)
              AND NOT EXISTS (SELECT 1 FROM bereich WHERE import_id=import.id OR versuch_id=import.id) AND NOT EXISTS (SELECT 1 FROM abend WHERE import_id=import.id)
            """, akteId);
        // Zählen nur noch die Ereignisse, braucht es vom ZIP bloss den Kopf: Er nennt die Version des Sammlers
        v.Fuehre("""
            DELETE FROM rohdatei WHERE system_id IS NULL AND lower(pfad)<>'sammler.json' AND import_id IN (SELECT id FROM import WHERE akte_id=$1)
              AND NOT EXISTS (SELECT 1 FROM system WHERE import_id=rohdatei.import_id) AND NOT EXISTS (SELECT 1 FROM bereich WHERE import_id=rohdatei.import_id)
            """, akteId);
    }

    /// <summary>Ersetzt nur, was die Kontrolle gelesen hat. Jeder Bereich behält so sein Datum.</summary>
    private static Importergebnis Kontrollieren(SqliteConnection v, Akte akte, ZipInhalt zip, Regelsatz? satz)
    {
        var alte = Systeme(v, akte.Id);
        if (zip.Modus == "EntraId" && AndererMandant(v, alte, zip)) throw new Abgelehnt(409, "Das ZIP stammt aus einem anderen Mandanten als die Akte. Es wurde nichts ersetzt.");
        string[] fremd = [.. zip.Systeme.Where(s => Zu(s) is null).Select(s => s.System).Distinct()];
        if (fremd.Length > 0) throw new Abgelehnt(409, $"Diese Kontrolle passt nicht zur Akte. Unbekannt: {string.Join(", ", fremd)}. Es wurde nichts ersetzt.");

        var import = NeuerImport(v, akte.Id, zip);
        var beginn = zip.Beginn.AlsText();
        var (ersetzt, veraltet, ergaenzt, gescheitert) = (0, 0, 0, new List<string>());
        foreach (var s in zip.Systeme)
        {
            var (id, name, _) = Zu(s)!.Value;
            if (MerkeAbend(v, import, s.System, s.Modus, zip)) ergaenzt++;
            var bisher = LiesSystem(v, id, name, s.Modus);
            var importbeginn = v.Lies("SELECT i.beginn FROM system s JOIN import i ON i.id=s.import_id WHERE s.id=$1", r => r.GetString(0), id).Single();
            foreach (var (bereich, stand) in s.Bereiche)
            {
                var alt = bisher.Bereiche.GetValueOrDefault(bereich);
                if (alt is not null && string.CompareOrdinal(alt.Beginn ?? importbeginn, beginn) >= 0) { veraltet++; continue; }
                if (stand.Status == Bereichsstand.NichtGelesen && alt is not null)
                {
                    gescheitert.Add($"{name}: {stand.Grund}");
                    if (string.CompareOrdinal(alt.Versuch?.Beginn ?? "", beginn) < 0) v.Fuehre("UPDATE bereich SET versuch_id=$3, versuch_grund=$4 WHERE system_id=$1 AND name=$2", id, bereich, import, stand.Grund);
                    continue;
                }
                // Nur den ersten Stand: Was eine frühere Kontrolle las, ist mit dieser überholt
                v.Fuehre("""
                    INSERT INTO bereich_vorher(system_id, name, status, grund, nicht_lesbar, inhalt)
                      SELECT system_id, name, status, grund, nicht_lesbar, (SELECT inhalt FROM rohdatei WHERE system_id=$1 AND pfad=$3 COLLATE NOCASE)
                        FROM bereich WHERE system_id=$1 AND name=$2 AND import_id IS NULL
                    """, id, bereich, SammlerZip.DatenPfad(name, bereich));
                v.Fuehre("DELETE FROM bereich WHERE system_id=$1 AND name=$2", id, bereich);
                v.Fuehre("DELETE FROM rohdatei WHERE system_id=$1 AND pfad=$2 COLLATE NOCASE", id, SammlerZip.DatenPfad(name, bereich));
                v.Fuehre("INSERT INTO bereich(system_id, name, status, grund, nicht_lesbar, import_id) VALUES($1, $2, $3, $4, $5, $6)", id, bereich, stand.Status, stand.Grund, JsonSerializer.Serialize(stand.NichtLesbar), import);
                if (zip.Dateien.TryGetValue(SammlerZip.DatenPfad(s.System, bereich), out var inhalt))
                    v.Fuehre("INSERT INTO rohdatei(import_id, system_id, pfad, inhalt) VALUES($1, $2, $3, $4)", import, id, SammlerZip.DatenPfad(name, bereich), inhalt);
                ersetzt++;
            }
        }
        if (ersetzt == 0 && ergaenzt == 0 && gescheitert.Count == 0) throw new Abgelehnt(409, veraltet > 0 ? "Die Akte enthält schon neuere Angaben als dieses ZIP. Es wurde nichts ersetzt." : "Diese Kontrolle enthält keine Angaben.");
        foreach (var (pfad, inhalt) in zip.Dateien.Where(d => !d.Key.StartsWith("systeme/", StringComparison.OrdinalIgnoreCase)))
            v.Fuehre("INSERT INTO rohdatei(import_id, pfad, inhalt) VALUES($1, $2, $3)", import, pfad, inhalt);
        Verfallen(v, akte.Id);
        Aufraeumen(v, akte.Id);

        var modi = FuehreNach(v, akte);
        if (satz is not null && Bewertbar(v, akte.Id)) Bewertungen.Bewerten(v, akte.Id, satz);
        return new(zip.Modus, 0, [], Fehlende(modi, zip), akte.Name, [.. zip.Systeme.Select(s => s.System).Distinct().Order(StringComparer.Ordinal)]) { Bereiche = ersetzt, NichtGelesen = [.. gescheitert.Distinct()], NeueApplikationen = Applikationen.Abgleichen(v, satz?.Programme?.Produkte) };

        (long Id, string Name, string Art)? Zu(SystemDaten s) => alte.Where(a => a.Name.Equals(s.System, StringComparison.OrdinalIgnoreCase) && a.Art == Art(s.Modus)).Select(a => ((long, string, string)?)a).FirstOrDefault();
    }

    /// <summary>Setzt Stand und Datum der Akte nach den geltenden Importen. Gibt die Rollen ihrer Systeme zurück.</summary>
    private static string[] FuehreNach(SqliteConnection v, Akte akte)
    {
        var geltend = v.Lies($"""
            SELECT DISTINCT {Rolle}, COALESCE(n.beginn, i.beginn) FROM system s JOIN import i ON i.id=s.import_id
              LEFT JOIN bereich b ON b.system_id=s.id LEFT JOIN import n ON n.id=b.import_id WHERE i.akte_id=$1
            """, r => (Rolle: r.GetString(0), Beginn: r.Zeit(1)), akte.Id);
        var stand = !Bewertbar(v, akte.Id) ? Aktenstand.ImportOffen : akte.Stand == Aktenstand.ImportOffen ? Aktenstand.InBewertung : akte.Stand;
        v.Fuehre("UPDATE akte SET stand=$1, daten_vom=$2 WHERE id=$3", stand.ToString(), geltend.Count == 0 ? null : geltend.Min(g => g.Beginn).AlsText(), akte.Id);
        return [.. geltend.Select(g => g.Rolle).Distinct()];
    }

    /// <summary>Importe von früher nennen keine Rolle.</summary>
    internal static readonly string[] Folge = ["Worker", "Server", "Verwaltungsserver", "EntraId"];
    internal const string Rolle = "COALESCE(s.rolle, i.modus)";

    /// <summary>In der Reihenfolge, in der sie importiert wurden.</summary>
    public IReadOnlyList<Importzeile> Alle(long akteId) => db.Lesen(v =>
    {
        Aktenablage.Hole(v, akteId);
        return (IReadOnlyList<Importzeile>)v.Lies("SELECT id, modus, beginn, importiert FROM import WHERE akte_id=$1 ORDER BY id", r =>
        {
            var id = r.GetInt64(0);
            var systeme = v.Lies($"""
                SELECT s.name, {Rolle}, COALESCE((SELECT versuch_grund FROM bereich WHERE system_id=s.id AND versuch_id=$1 ORDER BY name LIMIT 1),
                  CASE WHEN EXISTS (SELECT 1 FROM bereich WHERE system_id=s.id AND status<>'{Bereichsstand.NichtGelesen}') THEN ''
                  ELSE COALESCE((SELECT grund FROM bereich WHERE system_id=s.id ORDER BY name LIMIT 1), '') END)
                FROM system s JOIN import i ON i.id=s.import_id WHERE i.id=$1 OR EXISTS (SELECT 1 FROM bereich WHERE system_id=s.id AND (import_id=$1 OR versuch_id=$1))
                """, s => new Importsystem(s.GetString(0), s.GetString(1), s.GetString(2)), id);
            var eigene = v.Lies("SELECT 1 FROM system WHERE import_id=$1 LIMIT 1", _ => 0, id).Count > 0;
            var kontrolle = !eigene && Kopf(v, id) is { } kopf && kopf.TryGetProperty("Format", out var f) && f.ValueKind == JsonValueKind.Number && f.TryGetInt32(out var n) && n == SammlerZip.Kontrollformat;
            // Von früheren Abenden zählen nur noch die Ereignisse, das System gehört zu einem neueren Import
            systeme.AddRange(v.Lies("SELECT DISTINCT system, art FROM abend WHERE import_id=$1", a => new Importsystem(a.GetString(0), a.GetString(1), "") { NurEreignisse = true }, id)
                .Where(a => !systeme.Any(s => s.Name.Equals(a.Name, StringComparison.OrdinalIgnoreCase) && Art(s.Rolle) == a.Rolle)).ToArray());
            return new Importzeile(id, r.GetString(1), [.. systeme.OrderBy(s => Array.IndexOf(Folge, s.Rolle)).ThenBy(s => s.Name, StringComparer.Ordinal)], r.Zeit(2), r.Zeit(3), Sammlerversion(v, id))
                { Kontrolle = kontrolle, NurEreignisse = !eigene && !kontrolle };
        }, akteId);
    });

    private static JsonElement? Kopf(SqliteConnection v, long import) =>
        v.Lies("SELECT inhalt FROM rohdatei WHERE import_id=$1 AND lower(pfad)='sammler.json'", r => r.GetFieldValue<byte[]>(0), import) is [var kopf, ..] ? SammlerZip.Json(kopf) : null;

    private static string Sammlerversion(SqliteConnection v, long import) =>
        Kopf(v, import) is { } json && json.TryGetProperty("Version", out var wert) && wert.ValueKind == JsonValueKind.String && Versionsnummer.IsMatch(wert.GetString()!) ? wert.GetString()! : "";

    private static readonly Regex Versionsnummer = new(@"^\d{1,4}(\.\d{1,4}){1,3}\z");

    /// <summary>
    /// Entfernt ein ZIP, das zum Beispiel beim falschen Kunden gelandet ist, samt allem, was daraus entstand, und bewertet den Rest neu.
    /// Die Texte des Beraters bleiben. Systeme, die das ZIP ersetzt hat, kommen nicht zurück. War es eine Kontrolle, gilt wieder, was vorher gelesen war.
    /// </summary>
    public void Entfernen(long akteId, long nr, Regelsatz satz)
    {
        db.Lesen(v => Pruefe(v, akteId, nr));
        // Wie beim Löschen eines Kunden: Auch die Kopie vom letzten Update enthält die Daten.
        db.EntferneSicherung();
        db.Schreiben(v =>
        {
            var akte = Pruefe(v, akteId, nr);
            KiUebertragungen.Vergiss(v, akteId, nr);
            Behebungen.VergissWerte(v, akteId, nr);
            StelleZurueck(v, nr);
            v.Fuehre("DELETE FROM import WHERE id=$1", nr);
            Aufraeumen(v, akteId);
            // Jede frühere Bewertung nennt Namen und Werte der entfernten Systeme.
            v.Fuehre("DELETE FROM bewertung WHERE akte_id=$1", akteId);
            FuehreNach(v, akte);
            if (Bewertbar(v, akteId)) Bewertungen.Bewerten(v, akteId, satz);
            else Bearbeitungen.Abgleichen(v, akteId);
            Bearbeitungen.VergissAlteWerte(v, akteId);
            KiHinweise.EntferneUeberzaehlige(v, akteId);
            Applikationen.Abgleichen(v);
            return true;
        });
        db.Bereinigen();
    }

    /// <summary>Ohne die Kontrolle gilt wieder der erste Stand. Sonst fehlte ein System ganz, und der Befund hiesse fälschlich «erfüllt».</summary>
    private static void StelleZurueck(SqliteConnection v, long kontrolle)
    {
        foreach (var (id, system, bereich) in v.Lies("SELECT s.id, s.name, b.name FROM bereich b JOIN system s ON s.id=b.system_id WHERE b.import_id=$1", r => (r.GetInt64(0), r.GetString(1), r.GetString(2)), kontrolle))
        {
            var pfad = SammlerZip.DatenPfad(system, bereich);
            v.Fuehre("DELETE FROM rohdatei WHERE system_id=$1 AND pfad=$2 COLLATE NOCASE", id, pfad);
            v.Fuehre("""
                INSERT INTO rohdatei(import_id, system_id, pfad, inhalt)
                  SELECT s.import_id, s.id, $3, a.inhalt FROM bereich_vorher a JOIN system s ON s.id=a.system_id WHERE s.id=$1 AND a.name=$2 AND a.inhalt IS NOT NULL
                """, id, bereich, pfad);
            // Kontrollen bis App 0.1.18 merkten sich den ersten Stand nicht
            if (v.Fuehre("UPDATE bereich SET import_id=NULL, status=a.status, grund=a.grund, nicht_lesbar=a.nicht_lesbar FROM bereich_vorher a WHERE bereich.system_id=$1 AND bereich.name=$2 AND a.system_id=$1 AND a.name=$2", id, bereich) == 0)
                v.Fuehre("UPDATE bereich SET import_id=NULL, status=$3, grund=$4, nicht_lesbar='[]' WHERE system_id=$1 AND name=$2", id, bereich, Bereichsstand.NichtGelesen, "Die Kontrolle mit diesen Angaben wurde entfernt");
            v.Fuehre("DELETE FROM bereich_vorher WHERE system_id=$1 AND name=$2", id, bereich);
        }
    }

    /// <summary>Ein ZIP kann das letzte bewertbare System durch eines ersetzen, das nicht antwortete. Die alte Bewertung gälte dann für Daten, die es nicht mehr gibt.</summary>
    private static void OhneBewertung(SqliteConnection v, long akteId)
    {
        v.Fuehre("DELETE FROM bewertung WHERE akte_id=$1", akteId);
        Bearbeitungen.Abgleichen(v, akteId);
        Bearbeitungen.VergissAlteWerte(v, akteId);
        KiHinweise.EntferneUeberzaehlige(v, akteId);
    }

    /// <summary>Nach dem Ersetzen dürfen die alten Daten weder in freien Seiten und im Protokoll der Datenbank noch in der Kopie vom letzten Update liegen bleiben.</summary>
    public void BereinigeNachErsetzen()
    {
        db.EntferneSicherung();
        db.Bereinigen();
    }

    private static Akte Pruefe(SqliteConnection v, long akteId, long nr)
    {
        var akte = Aktenablage.Hole(v, akteId);
        if (akte.Stand == Aktenstand.Abgeschlossen) throw new Abgelehnt(409, "Die Akte ist abgeschlossen. Es lässt sich nichts mehr entfernen.");
        if (v.Lies("SELECT 1 FROM import WHERE id=$1 AND akte_id=$2", _ => 0, nr, akteId).Count == 0) throw new Abgelehnt(404, "Diesen Import gibt es nicht mehr.");
        return akte;
    }

    public IReadOnlyList<SystemDaten> Daten(long akteId)
    {
        using var v = db.Oeffnen();
        return Daten(v, akteId);
    }

    /// <summary>Die geltenden Daten der Akte, geordnet nach Systemname.</summary>
    /// <param name="nur">Liest nur den Inhalt dieser Bereiche, den Stand aller.</param>
    internal static IReadOnlyList<SystemDaten> Daten(SqliteConnection v, long akteId, IReadOnlyCollection<string>? nur = null)
    {
        var systeme = v.Lies($"SELECT s.id, s.name, {Rolle}, i.beginn, i.importiert FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1",
            r => (Id: r.GetInt64(0), Name: r.GetString(1), Modus: r.GetString(2), Beginn: r.GetString(3), Importiert: r.Zeit(4)), akteId);
        var daten = systeme.OrderBy(s => s.Name, StringComparer.Ordinal).ThenBy(s => s.Modus, StringComparer.Ordinal).Select(s => LiesSystem(v, s.Id, s.Name, s.Modus, nur) with { Beginn = s.Beginn, Importiert = s.Importiert });
        return nur?.Contains(Ereignisse.Bereich) == false ? [.. daten] : MitVerlauf(v, akteId, [.. daten]);
    }

    /// <summary>Zählt die Abende eines Systems zusammen. Mit nur einem bleibt alles, wie es im ZIP steht.</summary>
    private static SystemDaten[] MitVerlauf(SqliteConnection v, long akteId, SystemDaten[] systeme)
    {
        var abende = v.Lies("SELECT a.system, a.art, a.beginn, i.importiert, a.id FROM abend a JOIN import i ON i.id=a.import_id WHERE i.akte_id=$1",
            r => (Schluessel: (r.GetString(0).ToUpperInvariant(), r.GetString(1)), Beginn: r.GetString(2), Importiert: r.Zeit(3), Id: r.GetInt64(4)), akteId).ToLookup(a => a.Schluessel);
        if (abende.Count == 0) return systeme;
        var tage = Aktenablage.Hole(v, akteId).EreignisTage;
        // Derselbe Zeitraum für alle Systeme: Sonst stünden in einer Tabelle Zahlen aus verschiedenen Wochen
        var ab = Ereignisverlauf.Ab(abende.SelectMany(a => a).Max(a => DateTime.Parse(a.Beginn, System.Globalization.CultureInfo.InvariantCulture)), tage);
        return [.. systeme.Select(s =>
        {
            var eigene = abende[(s.System.ToUpperInvariant(), Art(s.Modus))].OrderByDescending(a => a.Beginn, StringComparer.Ordinal).ThenByDescending(a => a.Id).ToArray();
            var gelesen = s.Daten.ContainsKey(Ereignisse.Bereich);
            if (eigene.Length == 0 || (eigene.Length == 1 && gelesen)) return s;
            var daten = Ereignisverlauf.Zusammen([.. eigene.Select(a => new Abend(a.Beginn, SammlerZip.Json(v.Lies("SELECT inhalt FROM abend WHERE id=$1", r => r.GetFieldValue<byte[]>(0), a.Id).Single())))], ab, tage);
            var bereiche = new Dictionary<string, Bereichsstand>(s.Bereiche);
            // Diesmal kamen keine Ereignisse. Die früheren Abende gelten trotzdem, mit ihrem Datum
            if (!gelesen) bereiche[Ereignisse.Bereich] = new(Bereichsstand.Teilweise, bereiche.GetValueOrDefault(Ereignisse.Bereich)?.Grund is { Length: > 0 } g ? $"Zuletzt nicht gelesen: {g}" : "", []) { Beginn = eigene[0].Beginn, Importiert = eigene[0].Importiert };
            return s with { Bereiche = bereiche, Daten = new Dictionary<string, JsonElement>(s.Daten) { [Ereignisse.Bereich] = daten } };
        })];
    }

    private static SystemDaten LiesSystem(SqliteConnection v, long id, string name, string modus, IReadOnlyCollection<string>? nur = null)
    {
        var bereiche = v.Lies("""
            SELECT b.name, b.status, b.grund, b.nicht_lesbar, n.beginn, n.importiert, u.beginn, u.importiert, b.versuch_grund
              FROM bereich b LEFT JOIN import n ON n.id=b.import_id LEFT JOIN import u ON u.id=b.versuch_id WHERE b.system_id=$1
            """, r => (Name: r.GetString(0), Stand: new Bereichsstand(r.GetString(1), r.GetString(2), JsonSerializer.Deserialize<string[]>(r.GetString(3))!)
            {
                Beginn = r.IsDBNull(4) ? null : r.GetString(4), Importiert = r.IsDBNull(5) ? null : r.Zeit(5),
                Versuch = r.IsDBNull(6) ? null : new(r.GetString(6), r.Zeit(7), r.IsDBNull(8) ? "" : r.GetString(8)),
            }), id)
            .ToDictionary(b => b.Name, b => b.Stand);
        var daten = new Dictionary<string, JsonElement>();
        foreach (var (bereich, stand) in bereiche)
        {
            if (stand.Status == Bereichsstand.NichtGelesen || nur?.Contains(bereich) == false) continue;
            var inhalt = v.Lies("SELECT inhalt FROM rohdatei WHERE system_id=$1 AND pfad=$2 COLLATE NOCASE", r => r.GetFieldValue<byte[]>(0),
                id, SammlerZip.DatenPfad(name, bereich));
            if (inhalt.Count > 0) daten[bereich] = SammlerZip.Json(inhalt[0]);
        }
        return new(name, modus, bereiche, daten);
    }

    /// <summary>Systeme, die das ZIP ersetzt. Der Name nennt Bereiche, die danach fehlen: Es kommen nur noch Ereignisse, oder das System antwortete diesmal nicht.</summary>
    private static List<(long Id, string System, string Name)> Ersetzte(SqliteConnection v, long akteId, ZipInhalt zip)
    {
        var neu = zip.Systeme.ToDictionary(s => (s.System.ToUpperInvariant(), Art(s.Modus)));
        var alte = Systeme(v, akteId);
        var andererMandant = AndererMandant(v, alte, zip);
        return [.. alte.Where(s => neu.ContainsKey((s.Name.ToUpperInvariant(), s.Art))).OrderBy(s => s.Name, StringComparer.Ordinal).Select(s =>
        {
            string[] ohne = [.. v.Lies("SELECT name FROM bereich WHERE system_id=$1 AND status<>$2", r => r.GetString(0), s.Id, Bereichsstand.NichtGelesen)
                .Where(b => !neu[(s.Name.ToUpperInvariant(), s.Art)].Bereiche.TryGetValue(b, out var jetzt) || jetzt.Status == Bereichsstand.NichtGelesen).Order(StringComparer.Ordinal)];
            string[] zusatz = [.. andererMandant ? ["anderer Mandant als bisher"] : Array.Empty<string>(), .. ohne.Length == 0 ? Array.Empty<string>() : [$"danach ohne {string.Join(", ", ohne)}"]];
            return (s.Id, s.Name, zusatz.Length == 0 ? s.Name : $"{s.Name} ({string.Join(", ", zusatz)})");
        })];
    }

    private static List<(long Id, string Name, string Art)> Systeme(SqliteConnection v, long akteId) =>
        v.Lies($"SELECT s.id, s.name, {Rolle} FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1", r => (r.GetInt64(0), r.GetString(1), Art(r.GetString(2))), akteId);

    /// <summary>Ob eine Maschine Worker oder Server ist, erkennt erst das zentrale Lesen. Der Verwaltungsserver liefert andere Bereiche und bleibt daneben stehen.</summary>
    private static string Art(string rolle) => rolle == "Server" ? "Worker" : rolle;

    private static bool AndererMandant(SqliteConnection v, List<(long Id, string Name, string Art)> alte, ZipInhalt zip)
    {
        return zip.Modus == "EntraId" && Kennung(zip.Systeme.Select(s => s.Daten)) is { } jetzt
            && Kennung(alte.Where(s => s.Art == "EntraId").Select(s => LiesSystem(v, s.Id, s.Name, zip.Modus).Daten)) is { } bisher && !jetzt.Equals(bisher, StringComparison.OrdinalIgnoreCase);

        static string? Kennung(IEnumerable<IReadOnlyDictionary<string, JsonElement>> daten) =>
            daten.Select(Mandant.Kennung).FirstOrDefault(id => id is not null);
    }

    private static long NeuerImport(SqliteConnection v, long akteId, ZipInhalt zip) => v.Einfuegen("INSERT INTO import(akte_id, modus, sha256, beginn, tage, administrator, importiert) VALUES($1, $2, $3, $4, $5, $6, $7)",
        akteId, zip.Modus, zip.Sha256, zip.Beginn.AlsText(), zip.Tage, zip.Administrator, DateTime.UtcNow.AlsText());

    /// <param name="systeme">Nur diese. Was die Akte neuer kennt oder nicht antwortete, bleibt weg.</param>
    private static void Speichern(SqliteConnection v, long import, ZipInhalt zip, IReadOnlyList<SystemDaten> systeme)
    {
        // Der eigene Server kann in zwei Rollen vorkommen. Welche Datei zu welcher gehört, sagt der Bereich.
        Dictionary<string, long> ids = new(StringComparer.OrdinalIgnoreCase), dateien = new(StringComparer.OrdinalIgnoreCase);
        foreach (var s in systeme)
        {
            var id = ids[s.System] = v.Einfuegen("INSERT INTO system(import_id, name, rolle) VALUES($1, $2, $3)", import, s.System, s.Modus);
            foreach (var (name, stand) in s.Bereiche)
            {
                dateien[SammlerZip.DatenPfad(s.System, name)] = id;
                v.Fuehre("INSERT INTO bereich(system_id, name, status, grund, nicht_lesbar) VALUES($1, $2, $3, $4, $5)",
                    id, name, stand.Status, stand.Grund, JsonSerializer.Serialize(stand.NichtLesbar));
            }
        }
        foreach (var (pfad, inhalt) in zip.Dateien)
        {
            var teile = pfad.Split('/');
            long? system = dateien.TryGetValue(pfad, out var genau) ? genau : teile.Length > 2 && teile[0].Equals("systeme", StringComparison.OrdinalIgnoreCase) && ids.TryGetValue(teile[1], out var id) ? id : null;
            if (system is null && teile[0].Equals("systeme", StringComparison.OrdinalIgnoreCase)) continue;
            v.Fuehre("INSERT INTO rohdatei(import_id, system_id, pfad, inhalt) VALUES($1, $2, $3, $4)", import, system, pfad, inhalt);
        }
    }
}
