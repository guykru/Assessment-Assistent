using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

public enum Aktenstand { ImportOffen, InBewertung, BerichtBereit, Abgeschlossen }

/// <param name="KiErlaubt">Der Kunde hat zugestimmt, dass Quelle und ID von Ereignissen an den KI-Dienst gehen.</param>
/// <param name="KiAnalyseErlaubt">Der Kunde hat zugestimmt, dass Angaben zu Ereignissen ohne Namen an den KI-Dienst gehen.</param>
/// <param name="KiErlaubtAm">Wann der Berater die Zustimmung bestätigt hat. Leer, wenn sie vor dieser Angabe erteilt wurde.</param>
/// <param name="EreignisTage">So weit zurück zählen Ereignisse, wenn von einem System mehrere Abende vorliegen.</param>
/// <param name="DatenVom">Beginn der ältesten geltenden Sammlung, in der Ortszeit des gelesenen Systems.</param>
public sealed record Akte(long Id, string Name, Aktenstand Stand, DateTime Erstellt, DateTime? DatenVom, bool KiErlaubt = false, bool KiAnalyseErlaubt = false,
    DateTime? KiErlaubtAm = null, DateTime? KiAnalyseErlaubtAm = null, int EreignisTage = 14);

public sealed class Aktenablage(Datenbank db)
{
    internal const int LaengsterName = 200;
    private const string Spalten = "SELECT id, name, stand, erstellt, daten_vom, ki_erlaubt, ki_analyse_erlaubt, ki_erlaubt_am, ki_analyse_erlaubt_am, ereignis_tage FROM akte";

    public Akte Anlegen(string name)
    {
        name = Gueltig(name);
        var erstellt = DateTime.UtcNow;
        try
        {
            using var v = db.Oeffnen();
            var id = v.Einfuegen("INSERT INTO akte(name, name_schluessel, stand, erstellt) VALUES($1, $2, $3, $4)",
                name, name.ToUpperInvariant(), nameof(Aktenstand.ImportOffen), erstellt.AlsText());
            return new(id, name, Aktenstand.ImportOffen, erstellt, null);
        }
        catch (SqliteException e) when (e.SqliteExtendedErrorCode == 2067) // UNIQUE verletzt
        {
            throw new Abgelehnt(409, Doppelt);
        }
    }

    private const string Doppelt = "Diesen Kunden gibt es schon.";

    public Akte Umbenennen(long id, string name) => db.Schreiben(v =>
    {
        name = Gueltig(name);
        if (Hole(v, id).Stand == Aktenstand.Abgeschlossen) throw new Abgelehnt(409, "Die Akte ist abgeschlossen und lässt sich nicht mehr ändern.");
        if (v.Lies("SELECT 1 FROM akte WHERE name_schluessel=$1 AND id<>$2", _ => 0, name.ToUpperInvariant(), id).Count > 0) throw new Abgelehnt(409, Doppelt);
        v.Fuehre("UPDATE akte SET name=$1, name_schluessel=$2 WHERE id=$3", name, name.ToUpperInvariant(), id);
        return Hole(v, id);
    });

    private static string Gueltig(string? name)
    {
        name = name?.Trim() ?? "";
        if (name.Length == 0) throw new Abgelehnt(400, "Bitte einen Namen eingeben.");
        if (name.Length > LaengsterName) throw new Abgelehnt(400, $"Der Name darf höchstens {LaengsterName} Zeichen haben.");
        return name;
    }

    public IReadOnlyList<Akte> Alle()
    {
        using var v = db.Oeffnen();
        return Alle(v);
    }

    internal static IReadOnlyList<Akte> Alle(SqliteConnection v) => v.Lies(Spalten + " ORDER BY name_schluessel", Zeile);

    public Akte? Finde(long id)
    {
        using var v = db.Oeffnen();
        return Finde(v, id);
    }

    public Akte Hole(long id) => Finde(id) ?? throw Unbekannt();

    internal static Akte Hole(SqliteConnection v, long id) => Finde(v, id) ?? throw Unbekannt();

    private static Akte? Finde(SqliteConnection v, long id) => v.Lies(Spalten + " WHERE id=$1", Zeile, id).SingleOrDefault();

    public void SetzeStand(long id, Aktenstand stand)
    {
        using var v = db.Oeffnen();
        if (v.Fuehre("UPDATE akte SET stand=$1 WHERE id=$2", stand.ToString(), id) == 0) throw Unbekannt();
    }

    /// <summary>Gilt sofort für alle Befunde, darum gehört die neue Bewertung dazu.</summary>
    public void SetzeZeitraum(long id, int tage, Regelsatz satz) => db.Schreiben(v =>
    {
        if (!Ereignisverlauf.Zeitraeume.Contains(tage)) throw new Abgelehnt(400, "Bitte 7, 14 oder 30 Tage wählen.");
        if (Hole(v, id).Stand == Aktenstand.Abgeschlossen) throw new Abgelehnt(409, "Die Akte ist abgeschlossen und lässt sich nicht mehr ändern.");
        v.Fuehre("UPDATE akte SET ereignis_tage=$1 WHERE id=$2", tage, id);
        return Importe.Bewertbar(v, id) ? Bewertungen.Bewerten(v, id, satz) : null;
    });

    public void Loeschen(long id)
    {
        Hole(id);
        // Zuerst die Kopie vom letzten Update: Klappt das nicht, bleibt der Kunde sichtbar und lässt sich noch einmal löschen.
        db.EntferneSicherung();
        db.Schreiben(v =>
        {
            if (v.Fuehre("DELETE FROM akte WHERE id=$1", id) == 0) throw Unbekannt();
            return Applikationen.Abgleichen(v);
        });
        db.Bereinigen();
    }

    private static Abgelehnt Unbekannt() => new(404, "Diese Akte gibt es nicht.");

    private static Akte Zeile(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetString(1), Enum.Parse<Aktenstand>(r.GetString(2)), r.Zeit(3), r.IsDBNull(4) ? null : r.Zeit(4), r.GetInt64(5) == 1, r.GetInt64(6) == 1,
            r.IsDBNull(7) ? null : r.Zeit(7), r.IsDBNull(8) ? null : r.Zeit(8), r.GetInt32(9));
}
