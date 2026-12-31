using AssessmentAssistent.Regeln;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <param name="Inhalt">Wörtlich, was übertragen wurde. Leer, wenn der Import entfernt wurde, auf dem er beruhte.</param>
/// <param name="Ergebnis">Bleibt «offen», wenn die App während der Anfrage beendet wurde.</param>
public sealed record Uebertragung(long Id, DateTime Am, string Funktion, string? Inhalt, string Ergebnis, string? Modell);

/// <summary>Was je Kunde an die KI ging, aufgezeichnet vor dem Senden. Die einzige Stelle, über die eine Anfrage das Gerät verlässt.</summary>
public sealed class KiUebertragungen(Datenbank db)
{
    internal const string Hinweis = "Hinweis", Analyse = "Analyse", Nachfrage = "Nachfrage";
    internal const string Offen = "offen", Beantwortet = "beantwortet", Gescheitert = "gescheitert";

    /// <summary>Die neueste zuerst.</summary>
    public IReadOnlyList<Uebertragung> Alle(long akteId) => db.Lesen(v =>
    {
        Aktenablage.Hole(v, akteId);
        return v.Lies("SELECT id, am, funktion, inhalt, ergebnis, modell FROM ki_uebertragung WHERE akte_id=$1 ORDER BY id DESC",
            r => new Uebertragung(r.GetInt64(0), r.Zeit(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5)), akteId);
    });

    /// <summary>Importe, aus denen gelesene Worker oder Server stammen. Nur daraus entsteht, was die KI bekommt.</summary>
    internal static List<long> Grundlage(SqliteConnection v, long akteId) =>
        v.Lies($"""
            SELECT DISTINCT i.id FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1 AND {Importe.Rolle} IN ('Worker', 'Server')
            UNION SELECT b.import_id FROM bereich b JOIN system s ON s.id=b.system_id JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1 AND b.import_id IS NOT NULL AND {Importe.Rolle} IN ('Worker', 'Server')
            """, r => r.GetInt64(0), akteId);

    internal static List<long> Grundlage(SqliteConnection v, long akteId, long uebertragung) =>
        v.Lies("SELECT b.import_id FROM ki_uebertragung_import b JOIN ki_uebertragung u ON u.id=b.ki_uebertragung_id WHERE u.id=$1 AND u.akte_id=$2", r => r.GetInt64(0), uebertragung, akteId);

    internal static long Beginne(SqliteConnection v, long akteId, string funktion, string inhalt)
    {
        var nr = v.Einfuegen("INSERT INTO ki_uebertragung(akte_id, am, funktion, inhalt, ergebnis) VALUES($1, $2, $3, $4, $5)", akteId, DateTime.UtcNow.AlsText(), funktion, inhalt, Offen);
        Verbinde(v, akteId, nr);
        return nr;
    }

    private static void Verbinde(SqliteConnection v, long akteId, long nr)
    {
        foreach (var import in Grundlage(v, akteId)) v.Fuehre("INSERT INTO ki_uebertragung_import(ki_uebertragung_id, import_id) VALUES($1, $2)", nr, import);
    }

    /// <summary>Fragt die KI zu einer begonnenen Übertragung und speichert die Antwort, sofern ihre Grundlage noch da ist.</summary>
    internal static async Task Sende<T>(Datenbank db, long akteId, long nr, Func<Task<T>> frage, Func<T, string> modell, Action<SqliteConnection, T> speichern)
    {
        T antwort;
        try { antwort = await frage(); }
        catch
        {
            await Geduldig(() => db.Schreiben(v => v.Fuehre("UPDATE ki_uebertragung SET ergebnis=$1 WHERE id=$2", Gescheitert, nr)));
            throw;
        }
        var hindernis = await Geduldig(() => db.Schreiben(v =>
        {
            var akte = Aktenablage.Hole(v, akteId); // Der Kunde könnte inzwischen gelöscht sein
            v.Fuehre("UPDATE ki_uebertragung SET ergebnis=$1, modell=$2 WHERE id=$3", Beantwortet, modell(antwort), nr);
            if (v.Lies("SELECT 1 FROM ki_uebertragung WHERE id=$1 AND inhalt IS NOT NULL", _ => 0, nr).Count == 0) return "Der Import wurde inzwischen entfernt.";
            if (akte.Stand == Aktenstand.Abgeschlossen) return "Die Akte wurde inzwischen abgeschlossen.";
            speichern(v, antwort);
            return "";
        }));
        if (hindernis.Length > 0) throw new Abgelehnt(409, hindernis + " Die Antwort der KI ist verworfen.");
    }

    /// <summary>Ein grosser Import sperrt die Datei länger, als SQLite wartet. Die Antwort ist bezahlt, also wartet sie bis zu etwa einer Minute.</summary>
    private static async Task<T> Geduldig<T>(Func<T> schreiben)
    {
        for (var versuch = 1; ; versuch++)
            try { return schreiben(); }
            catch (SqliteException e) when (e.SqliteErrorCode is 5 or 6 && versuch < 12) { await Task.Delay(250); }
    }

    /// <summary>Vor dem Entfernen eines Imports, danach fehlt der Bezug. Zeitpunkt und Funktion bleiben, sonst wäre die Liste nicht vollständig.</summary>
    internal static void Vergiss(SqliteConnection v, long akteId, long import)
    {
        const string davon = "(SELECT ki_uebertragung_id FROM ki_uebertragung_import WHERE import_id=$1)";
        KiAnalysen.Vergiss(v, akteId, v.Lies("SELECT name FROM system WHERE import_id=$1", r => r.GetString(0), import).ToHashSet());
        v.Fuehre($"DELETE FROM ki_analyse WHERE ki_uebertragung_id IN {davon}", import);
        v.Fuehre($"UPDATE ki_uebertragung SET inhalt=NULL WHERE id IN {davon}", import);
    }

    /// <summary>Bis Stand 9 gab es die Liste nicht. Hinweise, die noch gespeichert sind, zeigen, was damals an die KI ging.</summary>
    internal static void UebernimmHinweise(SqliteConnection v)
    {
        foreach (var (akte, ereignis, modell, am) in v.Lies("SELECT akte_id, quelle, ereignis_id, modell, am FROM ki_hinweis ORDER BY am, id", r => (r.GetInt64(0), new EreignisId(r.GetString(1), r.GetInt32(2)), r.GetString(3), r.GetString(4))))
            Verbinde(v, akte, v.Einfuegen("INSERT INTO ki_uebertragung(akte_id, am, funktion, inhalt, ergebnis, modell) VALUES($1, $2, $3, $4, $5, $6)", akte, am, Hinweis, KiDienst.Uebertragungstext(ereignis), Beantwortet, modell));
    }
}
