using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Import;

/// <param name="NeueSysteme">Systeme, die es in der Akte in diesem Modus noch nicht gab.</param>
/// <param name="Systeme">Alle Systeme aus dem ZIP. Zusammen mit dem Kunden fällt so ein Import am falschen Ort auf.</param>
public sealed record Importergebnis(string Modus, int NeueSysteme, IReadOnlyList<string> Ersetzt, IReadOnlyList<string> FehlendeModi, string Kunde, IReadOnlyList<string> Systeme);

/// <param name="Systeme">Nur die noch geltenden. Was ein späterer Import ersetzt hat, gibt es nicht mehr.</param>
public sealed record Importzeile(long Id, string Modus, IReadOnlyList<string> Systeme, DateTime Beginn, DateTime Importiert);

public sealed class Importe(Datenbank db)
{
    /// <summary>Übernimmt ein ZIP ganz oder gar nicht. Von jedem System gilt je Modus nur der zuletzt importierte Stand.</summary>
    public Importergebnis Importieren(long akteId, ZipInhalt zip, bool ersetzen) => db.Schreiben(v =>
    {
        var akte = Aktenablage.Hole(v, akteId);
        if (akte.Stand == Aktenstand.Abgeschlossen) throw new Abgelehnt(409, "Die Akte ist abgeschlossen. Es lässt sich nichts mehr importieren.");
        if (v.Lies("SELECT 1 FROM import WHERE akte_id=$1 AND sha256=$2", _ => 0, akteId, zip.Sha256).Count > 0)
            throw new Abgelehnt(409, "Dieses ZIP ist schon importiert.");

        var alte = Ersetzte(v, akteId, zip);
        string[] ersetzt = [.. alte.Select(a => a.Name)];
        if (alte.Count > 0 && !ersetzen) throw new Abgelehnt(409, "Diese Systeme sind schon in der Akte.", ersetzt);
        foreach (var (id, _) in alte) v.Fuehre("DELETE FROM system WHERE id=$1", id);
        // Ein ZIP, von dem kein System mehr gilt, verschwindet ganz.
        v.Fuehre("DELETE FROM import WHERE akte_id=$1 AND NOT EXISTS (SELECT 1 FROM system WHERE import_id=import.id)", akteId);

        Speichern(v, akteId, zip);

        var modi = FuehreNach(v, akte);
        return new Importergebnis(zip.Modus, zip.Systeme.Count - ersetzt.Length, ersetzt,
            [.. SammlerZip.Modi.Except(modi)], akte.Name, [.. zip.Systeme.Select(s => s.System).Order(StringComparer.Ordinal)]);
    });

    /// <summary>Setzt Stand und Datum der Akte nach den geltenden Importen. Gibt deren Modi zurück.</summary>
    private static string[] FuehreNach(SqliteConnection v, Akte akte)
    {
        var geltend = v.Lies("SELECT modus, beginn FROM import WHERE akte_id=$1", r => (Modus: r.GetString(0), Beginn: r.Zeit(1)), akte.Id);
        var stand = !geltend.Any(g => g.Modus == "Worker") ? Aktenstand.ImportOffen : akte.Stand == Aktenstand.ImportOffen ? Aktenstand.InBewertung : akte.Stand;
        v.Fuehre("UPDATE akte SET stand=$1, daten_vom=$2 WHERE id=$3", stand.ToString(), geltend.Count == 0 ? null : geltend.Min(g => g.Beginn).AlsText(), akte.Id);
        return [.. geltend.Select(g => g.Modus)];
    }

    /// <summary>In der Reihenfolge, in der sie importiert wurden.</summary>
    public IReadOnlyList<Importzeile> Alle(long akteId) => db.Lesen(v =>
    {
        Aktenablage.Hole(v, akteId);
        return (IReadOnlyList<Importzeile>)v.Lies("SELECT id, modus, beginn, importiert FROM import WHERE akte_id=$1 ORDER BY id", r => new Importzeile(r.GetInt64(0), r.GetString(1),
            [.. v.Lies("SELECT name FROM system WHERE import_id=$1", s => s.GetString(0), r.GetInt64(0)).Order(StringComparer.Ordinal)], r.Zeit(2), r.Zeit(3)), akteId);
    });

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

    /// <summary>Nach dem Ersetzen dürfen die alten Daten auch in freien Seiten und im Protokoll der Datenbank nicht liegen bleiben.</summary>
    public void BereinigeNachErsetzen() => db.Bereinigen();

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
        var systeme = v.Lies("SELECT s.id, s.name, i.modus, i.beginn FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1",
            r => (Id: r.GetInt64(0), Name: r.GetString(1), Modus: r.GetString(2), Beginn: r.GetString(3)), akteId);
        return [.. systeme.OrderBy(s => s.Name, StringComparer.Ordinal).ThenBy(s => s.Modus, StringComparer.Ordinal).Select(s => LiesSystem(v, s.Id, s.Name, s.Modus) with { Beginn = s.Beginn })];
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

    /// <summary>Systeme, die das ZIP ersetzt. Der Name nennt Bereiche, die danach fehlen, zum Beispiel weil nur noch Ereignisse kommen.</summary>
    private static List<(long Id, string Name)> Ersetzte(SqliteConnection v, long akteId, ZipInhalt zip)
    {
        var neu = zip.Systeme.ToDictionary(s => s.System, s => s.Bereiche, StringComparer.OrdinalIgnoreCase);
        var alte = v.Lies("SELECT s.id, s.name FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1 AND i.modus=$2",
            r => (Id: r.GetInt64(0), Name: r.GetString(1)), akteId, zip.Modus);
        var andererMandant = zip.Modus == "EntraId" && Kennung(zip.Systeme.Select(s => s.Daten)) is { } jetzt
            && Kennung(alte.Select(s => LiesSystem(v, s.Id, s.Name, zip.Modus).Daten)) is { } bisher && !jetzt.Equals(bisher, StringComparison.OrdinalIgnoreCase);
        return [.. alte.Where(s => neu.ContainsKey(s.Name)).OrderBy(s => s.Name, StringComparer.Ordinal).Select(s =>
        {
            string[] ohne = [.. v.Lies("SELECT name FROM bereich WHERE system_id=$1", r => r.GetString(0), s.Id)
                .Where(b => !neu[s.Name].ContainsKey(b)).Order(StringComparer.Ordinal)];
            string[] zusatz = [.. andererMandant ? ["anderer Mandant als bisher"] : Array.Empty<string>(), .. ohne.Length == 0 ? Array.Empty<string>() : [$"danach ohne {string.Join(", ", ohne)}"]];
            return (s.Id, zusatz.Length == 0 ? s.Name : $"{s.Name} ({string.Join(", ", zusatz)})");
        })];

        static string? Kennung(IEnumerable<IReadOnlyDictionary<string, JsonElement>> daten) =>
            daten.Select(d => d.TryGetValue(Mandant.Einstellungen, out var e) && e.ValueKind == JsonValueKind.Object && e.TryGetProperty("MandantId", out var id)
                && id.ValueKind == JsonValueKind.String ? id.GetString() : null).FirstOrDefault(id => !string.IsNullOrEmpty(id));
    }

    private static void Speichern(SqliteConnection v, long akteId, ZipInhalt zip)
    {
        var import = v.Einfuegen("INSERT INTO import(akte_id, modus, sha256, beginn, tage, administrator, importiert) VALUES($1, $2, $3, $4, $5, $6, $7)",
            akteId, zip.Modus, zip.Sha256, zip.Beginn.AlsText(), zip.Tage, zip.Administrator, DateTime.UtcNow.AlsText());
        var ids = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in zip.Systeme)
        {
            var id = ids[s.System] = v.Einfuegen("INSERT INTO system(import_id, name) VALUES($1, $2)", import, s.System);
            foreach (var (name, stand) in s.Bereiche)
                v.Fuehre("INSERT INTO bereich(system_id, name, status, grund, nicht_lesbar) VALUES($1, $2, $3, $4, $5)",
                    id, name, stand.Status, stand.Grund, JsonSerializer.Serialize(stand.NichtLesbar));
        }
        foreach (var (pfad, inhalt) in zip.Dateien)
        {
            var teile = pfad.Split('/');
            long? system = teile.Length > 2 && teile[0].Equals("systeme", StringComparison.OrdinalIgnoreCase) && ids.TryGetValue(teile[1], out var id) ? id : null;
            v.Fuehre("INSERT INTO rohdatei(import_id, system_id, pfad, inhalt) VALUES($1, $2, $3, $4)", import, system, pfad, inhalt);
        }
    }
}
