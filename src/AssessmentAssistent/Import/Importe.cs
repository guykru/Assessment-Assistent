using System.Text.RegularExpressions;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Import;

/// <param name="NeueSysteme">Systeme, die es in der Akte in dieser Rolle noch nicht gab. Der eigene Server zählt einmal, auch wenn er in zwei Rollen im ZIP steht.</param>
/// <param name="Systeme">Alle Systeme aus dem ZIP. Zusammen mit dem Kunden fällt so ein Import am falschen Ort auf.</param>
public sealed record Importergebnis(string Modus, int NeueSysteme, IReadOnlyList<string> Ersetzt, IReadOnlyList<string> FehlendeModi, string Kunde, IReadOnlyList<string> Systeme);

/// <param name="Grund">Warum von diesem System gar nichts gelesen wurde, sonst leer.</param>
public sealed record Importsystem(string Name, string Rolle, string Grund);

/// <param name="Systeme">Nur die noch geltenden. Was ein späterer Import ersetzt hat, gibt es nicht mehr. Geordnet nach Rolle und Name.</param>
/// <param name="Sammler">Version des Sammlers, der das ZIP geschrieben hat. Leer, wenn das ZIP keine nennt.</param>
public sealed record Importzeile(long Id, string Modus, IReadOnlyList<Importsystem> Systeme, DateTime Beginn, DateTime Importiert, string Sammler);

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

        var alte = Ersetzte(v, akteId, zip);
        string[] ersetzt = [.. alte.Select(a => a.Name).Distinct()], namen = [.. zip.Systeme.Select(s => s.System).Distinct().Order(StringComparer.Ordinal)];
        if (alte.Count > 0 && !ersetzen) throw new Abgelehnt(409, "Diese Systeme sind schon in der Akte.", ersetzt);
        foreach (var (id, _, _) in alte) v.Fuehre("DELETE FROM system WHERE id=$1", id);
        // Ein ZIP, von dem kein System mehr gilt, verschwindet ganz.
        v.Fuehre("DELETE FROM import WHERE akte_id=$1 AND NOT EXISTS (SELECT 1 FROM system WHERE import_id=import.id)", akteId);

        Speichern(v, akteId, zip);

        var modi = FuehreNach(v, akte);
        // Ohne Worker gäbe es fast nur Lücken zu zeigen
        if (!modi.Contains("Worker")) { if (alte.Count > 0) OhneBewertung(v, akteId); }
        else if (satz is not null) Bewertungen.Bewerten(v, akteId, satz);
        return new Importergebnis(zip.Modus, namen.Except(alte.Select(a => a.System), StringComparer.OrdinalIgnoreCase).Count(), ersetzt,
            [.. SammlerZip.Modi.Except(modi)], akte.Name, namen);
    });

    /// <summary>Setzt Stand und Datum der Akte nach den geltenden Importen. Gibt die Rollen ihrer Systeme zurück.</summary>
    private static string[] FuehreNach(SqliteConnection v, Akte akte)
    {
        var geltend = v.Lies($"SELECT DISTINCT {Rolle}, i.beginn FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1", r => (Rolle: r.GetString(0), Beginn: r.Zeit(1)), akte.Id);
        var stand = !geltend.Any(g => g.Rolle == "Worker") ? Aktenstand.ImportOffen : akte.Stand == Aktenstand.ImportOffen ? Aktenstand.InBewertung : akte.Stand;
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
        return (IReadOnlyList<Importzeile>)v.Lies("SELECT id, modus, beginn, importiert FROM import WHERE akte_id=$1 ORDER BY id", r => new Importzeile(r.GetInt64(0), r.GetString(1),
            [.. v.Lies($"""
                SELECT s.name, {Rolle}, CASE WHEN EXISTS (SELECT 1 FROM bereich WHERE system_id=s.id AND status<>'{Bereichsstand.NichtGelesen}') THEN ''
                  ELSE COALESCE((SELECT grund FROM bereich WHERE system_id=s.id ORDER BY name LIMIT 1), '') END
                FROM system s JOIN import i ON i.id=s.import_id WHERE i.id=$1
                """, s => new Importsystem(s.GetString(0), s.GetString(1), s.GetString(2)), r.GetInt64(0))
                .OrderBy(s => Array.IndexOf(Folge, s.Rolle)).ThenBy(s => s.Name, StringComparer.Ordinal)], r.Zeit(2), r.Zeit(3), Sammlerversion(v, r.GetInt64(0))), akteId);
    });

    private static string Sammlerversion(SqliteConnection v, long import)
    {
        var kopf = v.Lies("SELECT inhalt FROM rohdatei WHERE import_id=$1 AND lower(pfad)='sammler.json'", r => r.GetFieldValue<byte[]>(0), import);
        return kopf.Count > 0 && SammlerZip.Json(kopf[0]) is var json && json.TryGetProperty("Version", out var wert) && wert.ValueKind == JsonValueKind.String
            && Versionsnummer.IsMatch(wert.GetString()!) ? wert.GetString()! : "";
    }

    private static readonly Regex Versionsnummer = new(@"^\d{1,4}(\.\d{1,4}){1,3}\z");

    /// <summary>
    /// Entfernt ein ZIP, das zum Beispiel beim falschen Kunden gelandet ist, samt allem, was daraus entstand, und bewertet den Rest neu.
    /// Die Texte des Beraters bleiben. Systeme, die das ZIP ersetzt hat, kommen nicht zurück.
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
            v.Fuehre("DELETE FROM import WHERE id=$1", nr);
            // Jede frühere Bewertung nennt Namen und Werte der entfernten Systeme.
            v.Fuehre("DELETE FROM bewertung WHERE akte_id=$1", akteId);
            if (FuehreNach(v, akte).Contains("Worker")) Bewertungen.Bewerten(v, akteId, satz);
            else Bearbeitungen.Abgleichen(v, akteId);
            Bearbeitungen.VergissAlteWerte(v, akteId);
            KiHinweise.EntferneUeberzaehlige(v, akteId);
            return true;
        });
        db.Bereinigen();
    }

    /// <summary>Ein ZIP kann den letzten Worker durch einen Server ersetzen. Die alte Bewertung gälte dann für Daten, die es nicht mehr gibt.</summary>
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
    internal static IReadOnlyList<SystemDaten> Daten(SqliteConnection v, long akteId)
    {
        var systeme = v.Lies($"SELECT s.id, s.name, {Rolle}, i.beginn, i.importiert FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1",
            r => (Id: r.GetInt64(0), Name: r.GetString(1), Modus: r.GetString(2), Beginn: r.GetString(3), Importiert: r.Zeit(4)), akteId);
        return [.. systeme.OrderBy(s => s.Name, StringComparer.Ordinal).ThenBy(s => s.Modus, StringComparer.Ordinal).Select(s => LiesSystem(v, s.Id, s.Name, s.Modus) with { Beginn = s.Beginn, Importiert = s.Importiert })];
    }

    private static SystemDaten LiesSystem(SqliteConnection v, long id, string name, string modus)
    {
        var bereiche = v.Lies("SELECT name, status, grund, nicht_lesbar FROM bereich WHERE system_id=$1",
            r => (Name: r.GetString(0), Stand: new Bereichsstand(r.GetString(1), r.GetString(2), JsonSerializer.Deserialize<string[]>(r.GetString(3))!)), id)
            .ToDictionary(b => b.Name, b => b.Stand);
        var daten = new Dictionary<string, JsonElement>();
        foreach (var (bereich, stand) in bereiche)
        {
            if (stand.Status == Bereichsstand.NichtGelesen) continue;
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
        var alte = v.Lies($"SELECT s.id, s.name, {Rolle} FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1",
            r => (Id: r.GetInt64(0), Name: r.GetString(1), Art: Art(r.GetString(2))), akteId);
        var andererMandant = zip.Modus == "EntraId" && Kennung(zip.Systeme.Select(s => s.Daten)) is { } jetzt
            && Kennung(alte.Where(s => s.Art == "EntraId").Select(s => LiesSystem(v, s.Id, s.Name, zip.Modus).Daten)) is { } bisher && !jetzt.Equals(bisher, StringComparison.OrdinalIgnoreCase);
        return [.. alte.Where(s => neu.ContainsKey((s.Name.ToUpperInvariant(), s.Art))).OrderBy(s => s.Name, StringComparer.Ordinal).Select(s =>
        {
            string[] ohne = [.. v.Lies("SELECT name FROM bereich WHERE system_id=$1 AND status<>$2", r => r.GetString(0), s.Id, Bereichsstand.NichtGelesen)
                .Where(b => !neu[(s.Name.ToUpperInvariant(), s.Art)].Bereiche.TryGetValue(b, out var jetzt) || jetzt.Status == Bereichsstand.NichtGelesen).Order(StringComparer.Ordinal)];
            string[] zusatz = [.. andererMandant ? ["anderer Mandant als bisher"] : Array.Empty<string>(), .. ohne.Length == 0 ? Array.Empty<string>() : [$"danach ohne {string.Join(", ", ohne)}"]];
            return (s.Id, s.Name, zusatz.Length == 0 ? s.Name : $"{s.Name} ({string.Join(", ", zusatz)})");
        })];

        // Ob eine Maschine Worker oder Server ist, erkennt erst das zentrale Lesen. Der Verwaltungsserver liefert andere Bereiche und bleibt daneben stehen.
        static string Art(string rolle) => rolle == "Server" ? "Worker" : rolle;
        static string? Kennung(IEnumerable<IReadOnlyDictionary<string, JsonElement>> daten) =>
            daten.Select(d => d.TryGetValue(Mandant.Einstellungen, out var e) && e.ValueKind == JsonValueKind.Object && e.TryGetProperty("MandantId", out var id)
                && id.ValueKind == JsonValueKind.String ? id.GetString() : null).FirstOrDefault(id => !string.IsNullOrEmpty(id));
    }

    private static void Speichern(SqliteConnection v, long akteId, ZipInhalt zip)
    {
        var import = v.Einfuegen("INSERT INTO import(akte_id, modus, sha256, beginn, tage, administrator, importiert) VALUES($1, $2, $3, $4, $5, $6, $7)",
            akteId, zip.Modus, zip.Sha256, zip.Beginn.AlsText(), zip.Tage, zip.Administrator, DateTime.UtcNow.AlsText());
        // Der eigene Server kann in zwei Rollen vorkommen. Welche Datei zu welcher gehört, sagt der Bereich.
        Dictionary<string, long> ids = new(StringComparer.OrdinalIgnoreCase), dateien = new(StringComparer.OrdinalIgnoreCase);
        foreach (var s in zip.Systeme)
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
            v.Fuehre("INSERT INTO rohdatei(import_id, system_id, pfad, inhalt) VALUES($1, $2, $3, $4)", import, system, pfad, inhalt);
        }
    }
}
