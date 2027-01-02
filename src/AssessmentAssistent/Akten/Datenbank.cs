using System.Globalization;
using AssessmentAssistent.Import;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace AssessmentAssistent.Akten;

/// <summary>Die SQLite-Datei mit allen Akten.</summary>
public sealed class Datenbank(string datei)
{
    /// <summary>Gleich wie «user_version» in Schema.sql.</summary>
    internal const int Schemastand = 17;

    /// <summary>Heisst wie eine fertige Sicherung: Bricht die App mitten im Sichern ab, verschwindet auch dieser Rest beim Löschen.</summary>
    internal const string HalbeSicherung = "sicherung-neu.db";

    private const string BereinigenOffen = "bereinigen_offen";

    public string Datei { get; } = datei;

    /// <summary>Unterscheidet die echten Akten und jeden Aufbau der Demo, siehe <see cref="Bestandswache"/>.</summary>
    public string Kennung => IstDemo ? Path.GetFileNameWithoutExtension(Datei) : "echt";

    /// <summary>Datenbank des Demo-Modus. Ohne Pool, damit Windows die Datei nach dem Beenden löschen kann.</summary>
    public bool IstDemo { get; init; }

    /// <summary>Eine einzelne Akte auf dem Weg zu oder von einer anderen Person. Ohne Pool wie die Demo. Ihrem Aufbau traut die App nicht.</summary>
    public bool Zwischendatei { get; init; }

    /// <summary>Wie SQLite unfertige Schreibschritte absichert: «wal» oder «truncate», siehe Umgebung.</summary>
    public string Journal { get; init; } = "wal";

    public void Anlegen()
    {
        using var schema = new StreamReader(typeof(Datenbank).Assembly.GetManifestResourceStream("Schema.sql")!);
        using var v = Verbinde(SqliteOpenMode.ReadWriteCreate);
        v.Fuehre("PRAGMA foreign_keys=OFF"); // Gilt nur für diese Verbindung: Sonst löscht der Umbau von «system» alles, was daran hängt
        using var t = v.BeginTransaction(); // Ganz oder gar nicht, auch «user_version»
        var stand = v.Lies("PRAGMA user_version", r => r.GetInt64(0)).Single();
        // Eine neuere App hat die Datei schon umgebaut. Lieber nicht starten als sie beschädigen.
        if (stand > Schemastand) throw new Abgelehnt(409, "Diese Akten stammen von einer neueren Version der App. Bitte die neueste Version installieren.");
        if (stand == 1) v.Fuehre("ALTER TABLE akte ADD COLUMN ki_erlaubt INTEGER NOT NULL DEFAULT 0");
        if (stand is >= 1 and <= 4) v.Fuehre("ALTER TABLE bewertung ADD COLUMN grenzwerte TEXT");
        if (stand is >= 1 and <= 5) v.Fuehre("ALTER TABLE bewertung ADD COLUMN listen TEXT");
        if (stand is >= 1 and <= 6) v.Fuehre("ALTER TABLE system ADD COLUMN rolle TEXT");
        if (stand is >= 1 and <= 7) v.Fuehre("ALTER TABLE bewertung ADD COLUMN programme TEXT");
        // Ein Schlüssel lässt sich in SQLite nur ändern, indem man die Tabelle neu anlegt.
        if (stand is >= 1 and <= 8) v.Fuehre("""
            CREATE TABLE system_neu(id INTEGER PRIMARY KEY AUTOINCREMENT, import_id INTEGER NOT NULL REFERENCES import(id) ON DELETE CASCADE, name TEXT NOT NULL, rolle TEXT, UNIQUE(import_id, name, rolle));
            INSERT INTO system_neu(id, import_id, name, rolle) SELECT id, import_id, name, rolle FROM system;
            DROP TABLE system;
            ALTER TABLE system_neu RENAME TO system;
            """);
        if (stand is >= 1 and <= 9) v.Fuehre("ALTER TABLE akte ADD COLUMN ki_analyse_erlaubt INTEGER NOT NULL DEFAULT 0; ALTER TABLE akte ADD COLUMN ki_erlaubt_am TEXT; ALTER TABLE akte ADD COLUMN ki_analyse_erlaubt_am TEXT;");
        // Vorher gab es die Tabellen nicht. Welche Häkchen von damals behoben, ist offen: Für sie gibt es keine Kontrolle
        if (stand == 11) v.Fuehre("ALTER TABLE behebung ADD COLUMN regel_sha256 TEXT; ALTER TABLE behebung ADD COLUMN behoben TEXT; ALTER TABLE behebung_schritt ADD COLUMN behebt INTEGER NOT NULL DEFAULT 0;");
        if (stand is 11 or 12) v.Fuehre("ALTER TABLE behebung_schritt ADD COLUMN weg TEXT");
        if (stand is >= 1 and <= 13) v.Fuehre("ALTER TABLE bereich ADD COLUMN import_id INTEGER REFERENCES import(id) ON DELETE CASCADE; ALTER TABLE bereich ADD COLUMN versuch_id INTEGER REFERENCES import(id) ON DELETE SET NULL; ALTER TABLE bereich ADD COLUMN versuch_grund TEXT;");
        if (stand is >= 1 and <= 16) v.Fuehre("ALTER TABLE akte ADD COLUMN ereignis_tage INTEGER NOT NULL DEFAULT 14");
        v.Fuehre(schema.ReadToEnd());
        if (stand is >= 1 and <= 16) Importe.UebernimmAbende(v);
        if (stand is >= 1 and <= 9) KiUebertragungen.UebernimmHinweise(v);
        // Die Applikationen der vorhandenen Akten. Eine weitergegebene Akte bringt keine eigene Liste mit
        if (stand is >= 1 and <= 15 && !Zwischendatei) Applikationen.Abgleichen(v, nachholen: true);
        t.Commit();
    }

    /// <summary>
    /// Legt vor einem Update eine Kopie neben die Datei und ersetzt damit die letzte. Mehr als eine gibt es nie:
    /// Jede Kopie müsste beim Löschen eines Kunden mit verschwinden.
    /// </summary>
    public void Sichern(string version)
    {
        var neu = Path.Combine(Ordner, HalbeSicherung);
        File.Delete(neu);
        try
        {
            using (var v = Oeffnen()) v.Fuehre("VACUUM INTO $1", neu);
            foreach (var alt in Sicherungen().Where(d => d != neu)) File.Delete(alt);
            File.Move(neu, Path.Combine(Ordner, $"sicherung-{version}.db"));
        }
        catch
        {
            File.Delete(neu);
            throw;
        }
    }

    public void EntferneSicherung()
    {
        foreach (var datei in Sicherungen()) File.Delete(datei);
    }

    private string[] Sicherungen() => Directory.GetFiles(Ordner, "sicherung-*.db");

    /// <summary>Nach 14 Tagen hat sich die neue Version bewährt.</summary>
    public void EntferneAlteSicherung()
    {
        if (Sicherungen().Any(d => File.GetLastWriteTimeUtc(d) < DateTime.UtcNow.AddDays(-14))) EntferneSicherung();
    }

    private string Ordner => Path.GetDirectoryName(Datei)!;

    /// <summary>Öffnet nur eine vorhandene Datei. Eine gelöschte entsteht nicht leer neu.</summary>
    public SqliteConnection Oeffnen() => Verbinde(SqliteOpenMode.ReadWrite);

    /// <summary>Gelöschtes wird überschrieben: Kundendaten dürfen nicht in freien Seiten der Datei liegen bleiben.</summary>
    private SqliteConnection Verbinde(SqliteOpenMode modus)
    {
        var v = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Datei, Mode = modus, Pooling = !IstDemo && !Zwischendatei && modus == SqliteOpenMode.ReadWrite, ForeignKeys = true, DefaultTimeout = 5 }.ToString());
        try
        {
            v.Open();
            if (Zwischendatei)
            {
                v.Fuehre("PRAGMA trusted_schema=OFF");
                raw.sqlite3_db_config(v.Handle, raw.SQLITE_DBCONFIG_DEFENSIVE, 1, out _); // Kein Befehl darf den Aufbau an SQLite vorbei ändern
                raw.sqlite3_limit(v.Handle, raw.SQLITE_LIMIT_ATTACHED, 0); // Von hier führt kein Weg zu den anderen Akten
            }
            // Nur «wal» merkt sich die Datei, «truncate» gilt je Verbindung.
            if (Journal != "wal" || modus == SqliteOpenMode.ReadWriteCreate) v.Fuehre("PRAGMA journal_mode=" + Journal);
            v.Fuehre("PRAGMA secure_delete=ON");
            return v;
        }
        catch
        {
            v.Dispose(); // Sonst bleibt eine unlesbare Datei offen, und Windows löscht keine offene Datei
            throw;
        }
    }

    /// <summary>Liest alles aus einem einzigen Stand, auch wenn daneben geschrieben wird.</summary>
    public T Lesen<T>(Func<SqliteConnection, T> arbeit)
    {
        using var v = Oeffnen();
        using var t = v.BeginTransaction(deferred: true);
        return arbeit(v);
    }

    /// <summary>Führt mehrere Schreibschritte ganz oder gar nicht aus.</summary>
    public T Schreiben<T>(Func<SqliteConnection, T> arbeit)
    {
        using var v = Oeffnen();
        using var t = v.BeginTransaction();
        var ergebnis = arbeit(v);
        t.Commit();
        return ergebnis;
    }

    /// <summary>
    /// Baut die Datei neu auf und leert das Protokoll daneben. Nötig nach dem Löschen von Kundendaten.
    /// Verhindert das gerade ein anderer Zugriff oder ein voller Datenträger, geschieht es beim nächsten Start.
    /// </summary>
    public void Bereinigen()
    {
        using var v = Oeffnen();
        try
        {
            v.Fuehre("INSERT OR REPLACE INTO einstellung(schluessel, wert) VALUES($1, 'ja')", BereinigenOffen);
            v.Fuehre("VACUUM");
            if (!LeereProtokoll()) return;
            v.Fuehre("DELETE FROM einstellung WHERE schluessel=$1", BereinigenOffen);
            LeereProtokoll();
        }
        catch (SqliteException) { }

        // Die erste Spalte ist 1, wenn noch jemand liest.
        bool LeereProtokoll() => v.Lies("PRAGMA wal_checkpoint(TRUNCATE)", r => r.GetInt64(0)).Single() == 0;
    }

    public void HoleBereinigenNach()
    {
        bool offen;
        using (var v = Oeffnen()) offen = v.Lies("SELECT 1 FROM einstellung WHERE schluessel=$1", r => r.GetInt64(0), BereinigenOffen).Count > 0;
        if (offen) Bereinigen();
    }
}

public static class SqliteErweiterungen
{
    private static SqliteCommand Befehl(SqliteConnection v, string sql, object?[] werte)
    {
        var b = v.CreateCommand();
        b.CommandText = sql;
        for (var i = 0; i < werte.Length; i++) b.Parameters.AddWithValue("$" + (i + 1), werte[i] ?? DBNull.Value);
        return b;
    }

    /// <summary>Werte heissen im SQL $1, $2 und so weiter.</summary>
    public static int Fuehre(this SqliteConnection v, string sql, params object?[] werte)
    {
        using var b = Befehl(v, sql, werte);
        return b.ExecuteNonQuery();
    }

    public static long Einfuegen(this SqliteConnection v, string sql, params object?[] werte)
    {
        using var b = Befehl(v, sql + " RETURNING id", werte);
        return (long)b.ExecuteScalar()!;
    }

    public static List<T> Lies<T>(this SqliteConnection v, string sql, Func<SqliteDataReader, T> zeile, params object?[] werte)
    {
        using var b = Befehl(v, sql, werte);
        using var r = b.ExecuteReader();
        var liste = new List<T>();
        while (r.Read()) liste.Add(zeile(r));
        return liste;
    }

    public static string AlsText(this DateTime zeit) => zeit.ToString("o", CultureInfo.InvariantCulture);

    public static DateTime Zeit(this SqliteDataReader r, int spalte) =>
        DateTime.Parse(r.GetString(spalte), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
