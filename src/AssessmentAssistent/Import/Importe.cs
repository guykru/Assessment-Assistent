using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Import;

/// <param name="NeueSysteme">Systeme, die es in der Akte in diesem Modus noch nicht gab.</param>
public sealed record Importergebnis(string Modus, int NeueSysteme, IReadOnlyList<string> Ersetzt, IReadOnlyList<string> FehlendeModi);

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

        var geltend = v.Lies("SELECT modus, beginn FROM import WHERE akte_id=$1", r => (Modus: r.GetString(0), Beginn: r.Zeit(1)), akteId);
        var stand = akte.Stand == Aktenstand.ImportOffen && geltend.Any(g => g.Modus == "Worker") ? Aktenstand.InBewertung : akte.Stand;
        v.Fuehre("UPDATE akte SET stand=$1, daten_vom=$2 WHERE id=$3", stand.ToString(), geltend.Min(g => g.Beginn).AlsText(), akteId);
        return new Importergebnis(zip.Modus, zip.Systeme.Count - ersetzt.Length, ersetzt,
            [.. SammlerZip.Modi.Except(geltend.Select(g => g.Modus))]);
    });

    public IReadOnlyList<SystemDaten> Daten(long akteId)
    {
        using var v = db.Oeffnen();
        return Daten(v, akteId);
    }

    /// <summary>Die geltenden Daten der Akte, geordnet nach Systemname.</summary>
    internal static IReadOnlyList<SystemDaten> Daten(SqliteConnection v, long akteId)
    {
        var systeme = v.Lies("SELECT s.id, s.name, i.modus FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1",
            r => (Id: r.GetInt64(0), Name: r.GetString(1), Modus: r.GetString(2)), akteId);
        return [.. systeme.OrderBy(s => s.Name, StringComparer.Ordinal).ThenBy(s => s.Modus, StringComparer.Ordinal).Select(s => LiesSystem(v, s.Id, s.Name, s.Modus))];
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
        return [.. alte.Where(s => neu.ContainsKey(s.Name)).OrderBy(s => s.Name, StringComparer.Ordinal).Select(s =>
        {
            string[] ohne = [.. v.Lies("SELECT name FROM bereich WHERE system_id=$1", r => r.GetString(0), s.Id)
                .Where(b => !neu[s.Name].ContainsKey(b)).Order(StringComparer.Ordinal)];
            return (s.Id, ohne.Length == 0 ? s.Name : $"{s.Name} (danach ohne {string.Join(", ", ohne)})");
        })];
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
