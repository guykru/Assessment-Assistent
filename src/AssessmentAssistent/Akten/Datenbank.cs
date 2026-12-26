using System.Globalization;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <summary>Die SQLite-Datei mit allen Akten.</summary>
public sealed class Datenbank(string datei)
{
    public string Datei { get; } = datei;

    /// <summary>Datenbank des Demo-Modus. Ohne Pool, damit Windows die Datei nach dem Beenden löschen kann.</summary>
    public bool IstDemo { get; init; }

    /// <summary>Wie SQLite unfertige Schreibschritte absichert: «wal» oder «truncate», siehe Umgebung.</summary>
    public string Journal { get; init; } = "wal";

    public void Anlegen()
    {
        using var schema = new StreamReader(typeof(Datenbank).Assembly.GetManifestResourceStream("Schema.sql")!);
        using var v = Verbinde(SqliteOpenMode.ReadWriteCreate);
        v.Fuehre(schema.ReadToEnd());
    }

    /// <summary>Öffnet nur eine vorhandene Datei. Eine gelöschte entsteht nicht leer neu.</summary>
    public SqliteConnection Oeffnen() => Verbinde(SqliteOpenMode.ReadWrite);

    /// <summary>Gelöschtes wird überschrieben: Kundendaten dürfen nicht in freien Seiten der Datei liegen bleiben.</summary>
    private SqliteConnection Verbinde(SqliteOpenMode modus)
    {
        var v = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Datei, Mode = modus, Pooling = !IstDemo, ForeignKeys = true }.ToString());
        v.Open();
        // Nur «wal» merkt sich die Datei, «truncate» gilt je Verbindung.
        if (Journal != "wal" || modus == SqliteOpenMode.ReadWriteCreate) v.Fuehre("PRAGMA journal_mode=" + Journal);
        v.Fuehre("PRAGMA secure_delete=ON");
        return v;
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

    /// <summary>Baut die Datei neu auf und leert das Protokoll daneben. Nötig nach dem Löschen von Kundendaten.</summary>
    public void Bereinigen()
    {
        using var v = Oeffnen();
        v.Fuehre("VACUUM");
        v.Fuehre("PRAGMA wal_checkpoint(TRUNCATE)");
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
