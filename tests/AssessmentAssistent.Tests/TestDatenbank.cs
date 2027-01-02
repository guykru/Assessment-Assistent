using AssessmentAssistent.Akten;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Tests;

/// <summary>Eine leere Datenbank in einem eigenen Ordner, der nach dem Test verschwindet.</summary>
public sealed class TestDatenbank : IDisposable
{
    /// <summary>Baut die Tabelle «system» so zurück, wie sie bis Stand 8 und bis Stand 6 aussah. Die KI-Analyse gab es damals noch nicht.</summary>
    public const string SystemMitRolle = Alt + "rolle TEXT, UNIQUE(import_id, name)); INSERT INTO system_alt(id, import_id, name, rolle) SELECT id, import_id, name, rolle FROM system; " + Tausch,
        SystemOhneRolle = Alt + "UNIQUE(import_id, name)); INSERT INTO system_alt(id, import_id, name) SELECT id, import_id, name FROM system; " + Tausch;
    /// <summary>Bis Stand 16.</summary>
    public const string OhneVerlauf = "DROP TABLE abend; ALTER TABLE akte DROP COLUMN ereignis_tage; ";
    /// <summary>Bis Stand 13.</summary>
    public const string OhneKontrolle = OhneVerlauf + "DROP TABLE bereich_vorher; ALTER TABLE bereich DROP COLUMN import_id; ALTER TABLE bereich DROP COLUMN versuch_id; ALTER TABLE bereich DROP COLUMN versuch_grund; ";
    /// <summary>Bis Stand 9.</summary>
    public const string OhneKiAnalyse = OhneKontrolle + "DROP TABLE ki_frage; DROP TABLE ki_analyse; DROP TABLE ki_uebertragung_import; DROP TABLE ki_uebertragung; ALTER TABLE akte DROP COLUMN ki_analyse_erlaubt; ALTER TABLE akte DROP COLUMN ki_erlaubt_am; ALTER TABLE akte DROP COLUMN ki_analyse_erlaubt_am; ";
    private const string Alt = OhneKiAnalyse + "PRAGMA foreign_keys=OFF; CREATE TABLE system_alt(id INTEGER PRIMARY KEY AUTOINCREMENT, import_id INTEGER NOT NULL REFERENCES import(id) ON DELETE CASCADE, name TEXT NOT NULL, ",
        Tausch = "DROP TABLE system; ALTER TABLE system_alt RENAME TO system; PRAGMA foreign_keys=ON;";

    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-db-").FullName;

    public TestDatenbank(string journal = "wal")
    {
        Db = new Datenbank(Path.Combine(_ordner, "akten.db")) { Journal = journal };
        Db.Anlegen();
    }

    public Datenbank Db { get; }

    public void Dispose()
    {
        SchliesseVerbindungen(Db);
        Directory.Delete(_ordner, recursive: true);
    }

    /// <summary>Nur für diese Datei: ClearAllPools träfe auch die Datenbanken der Tests, die gleichzeitig laufen.</summary>
    public static void SchliesseVerbindungen(Datenbank db)
    {
        using var v = db.Oeffnen();
        SqliteConnection.ClearPool(v);
    }

    public void Fuehre(string sql)
    {
        using var v = Db.Oeffnen();
        using var b = v.CreateCommand();
        b.CommandText = sql;
        b.ExecuteNonQuery();
    }

    public long Zahl(string sql)
    {
        using var v = Db.Oeffnen();
        using var b = v.CreateCommand();
        b.CommandText = sql;
        return (long)b.ExecuteScalar()!;
    }

    public IReadOnlyList<string> Tabellen()
    {
        using var v = Db.Oeffnen();
        using var b = v.CreateCommand();
        b.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'";
        using var r = b.ExecuteReader();
        var namen = new List<string>();
        while (r.Read()) namen.Add(r.GetString(0));
        return namen;
    }
}
