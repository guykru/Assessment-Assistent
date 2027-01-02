using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <summary>Was auf einem betroffenen System galt, als der Berater mit dem Beheben begann.</summary>
/// <param name="Wert">Bei Ereignissen und Konten nur die Anzahl.</param>
public sealed record Vorher(string System, string Rolle, string Wert, DateTime Gelesen);

/// <param name="Erledigt">Kennungen der abgehakten Schritte. Manche gibt es in der heutigen Anleitung vielleicht nicht mehr.</param>
public sealed record Behebung(DateTime Begonnen, IReadOnlyDictionary<string, DateTime> Erledigt, IReadOnlyList<Vorher> Vorher)
{
    /// <summary>Das letzte Häkchen bei einem Schritt, der etwas ändert. Ohne gibt es keine Kontrolle.</summary>
    public DateTime? Behebend { get; init; }

    /// <summary>Wann die App zum ersten Mal sah, dass der Fehler weg ist.</summary>
    public DateTime? Behoben { get; init; }

    /// <summary>Je Schritt der gewählte Weg, soweit es mehrere gab.</summary>
    public IReadOnlyDictionary<string, string> Wege { get; init; } = new Dictionary<string, string>();

    /// <summary>Was die Regel beim ersten Häkchen verlangte.</summary>
    public string? RegelSha256 { get; init; }
}

/// <summary>Häkchen zu den Anleitungen. Ein Häkchen heisst erledigt, nie behoben.</summary>
public sealed partial class Behebungen(Datenbank db)
{
    public Behebung? Hole(long akteId, string regelId) => Alle(akteId).GetValueOrDefault(regelId);

    /// <summary>Nach Regel-ID.</summary>
    public IReadOnlyDictionary<string, Behebung> Alle(long akteId) => db.Lesen(v => Alle(v, akteId));

    internal static IReadOnlyDictionary<string, Behebung> Alle(SqliteConnection v, long akteId)
    {
        var schritte = v.Lies("SELECT regel_id, schritt, am, behebt, weg FROM behebung_schritt WHERE akte_id=$1", r => (Regel: r.GetString(0), Schritt: r.GetString(1), Am: r.Zeit(2), Behebt: r.GetInt64(3) == 1, Weg: r.IsDBNull(4) ? null : r.GetString(4)), akteId).ToLookup(s => s.Regel);
        var vorher = v.Lies("SELECT regel_id, system, rolle, wert, gelesen FROM behebung_vorher WHERE akte_id=$1 ORDER BY system, rolle",
            r => (Regel: r.GetString(0), Vorher: new Vorher(r.GetString(1), r.GetString(2), r.GetString(3), r.Zeit(4))), akteId).ToLookup(x => x.Regel, x => x.Vorher);
        return (IReadOnlyDictionary<string, Behebung>)v.Lies("SELECT regel_id, begonnen, behoben, regel_sha256 FROM behebung WHERE akte_id=$1",
                r => (Regel: r.GetString(0), Begonnen: r.Zeit(1), Behoben: r.IsDBNull(2) ? (DateTime?)null : r.Zeit(2), Sha256: r.IsDBNull(3) ? null : r.GetString(3)), akteId)
            .ToDictionary(b => b.Regel, b => new Behebung(b.Begonnen, schritte[b.Regel].OrderBy(s => s.Schritt, StringComparer.Ordinal).ToDictionary(s => s.Schritt, s => s.Am), [.. vorher[b.Regel]])
            { Behebend = schritte[b.Regel].Where(s => s.Behebt).Max(s => (DateTime?)s.Am), Behoben = b.Behoben, RegelSha256 = b.Sha256, Wege = schritte[b.Regel].Where(s => s.Weg is not null).ToDictionary(s => s.Schritt, s => s.Weg!) });
    }

    /// <summary>Das erste Häkchen merkt sich auch, was heute auf den betroffenen Systemen gilt.</summary>
    /// <param name="behebt">Der Schritt ändert etwas. Die Kontrolle zählt ab dem letzten solchen Häkchen.</param>
    public void Setze(long akteId, string regelId, string schritt, bool erledigt, bool behebt = false, string? weg = null) => Aendern(akteId, v =>
    {
        if (!IstSchritt(schritt)) throw new Abgelehnt(404, "Diesen Schritt gibt es nicht.");
        var ergebnis = Bearbeitungen.Befunde(v, akteId).FirstOrDefault(b => b.Ergebnis.Regel.Id == regelId)?.Ergebnis ?? throw new Abgelehnt(404, "Diesen Befund gibt es nicht.");
        if (ergebnis.Status != Status.Abweichend) throw new Abgelehnt(409, "Schritte lassen sich nur bei einer Abweichung abhaken.");
        if (!erledigt)
        {
            v.Fuehre("DELETE FROM behebung_schritt WHERE akte_id=$1 AND regel_id=$2 AND schritt=$3", akteId, regelId, schritt);
            return;
        }
        var jetzt = DateTime.UtcNow.AlsText();
        if (v.Fuehre("INSERT INTO behebung(akte_id, regel_id, begonnen, regel_sha256) VALUES($1, $2, $3, $4) ON CONFLICT DO NOTHING", akteId, regelId, jetzt, Pruefsumme(ergebnis.Regel)) > 0) Merke(v, akteId, ergebnis);
        var neu = v.Fuehre("INSERT INTO behebung_schritt(akte_id, regel_id, schritt, am, behebt, weg) VALUES($1, $2, $3, $4, $5, $6) ON CONFLICT DO NOTHING", akteId, regelId, schritt, jetzt, behebt ? 1 : 0, weg) > 0;
        // Wer noch einmal etwas ändert, beginnt eine neue Runde
        if (neu && behebt) v.Fuehre("UPDATE behebung SET behoben=NULL WHERE akte_id=$1 AND regel_id=$2", akteId, regelId);
    });

    /// <summary>Der Berater bestätigt: Behoben war es schon vor dem letzten Lesen, nur abgehakt hat er später. Die Häkchen rücken vor das Lesen, und die Kontrolle zählt.</summary>
    public void WarVorher(long akteId, string regelId, Regelsatz satz) => Aendern(akteId, v =>
    {
        var bewertung = Bewertungen.Aktuelle(v, akteId);
        var systeme = Importe.Daten(v, akteId);
        if (bewertung?.Ergebnisse.FirstOrDefault(e => e.Regel.Id == regelId)?.Regel is not { } regel
            || Kontrolle.VorHaekchen(Alle(v, akteId).GetValueOrDefault(regelId), regel, systeme, TimeZoneInfo.Local) is not { } gelesen) throw new Abgelehnt(409, "Seit dem ersten Häkchen ist nichts neu gelesen.");
        var vorher = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(gelesen, DateTimeKind.Unspecified), TimeZoneInfo.Local).AddMinutes(-1).AlsText();
        v.Fuehre("UPDATE behebung_schritt SET am=$3 WHERE akte_id=$1 AND regel_id=$2 AND behebt=1 AND am>$3", akteId, regelId, vorher);
        MerkeBehoben(v, akteId, bewertung.Ergebnisse, systeme, satz.Ausnahmen, bewertung.Schwellen, DateTime.UtcNow);
    });

    /// <summary>Von vorne beginnen: Das nächste Häkchen merkt sich den Stand neu.</summary>
    public void Neu(long akteId, string regelId) => Aendern(akteId, v => v.Fuehre("DELETE FROM behebung WHERE akte_id=$1 AND regel_id=$2", akteId, regelId));

    /// <summary>Nur beim Entfernen von Hand: Der Import gehörte vielleicht zu einem anderen Kunden. Ersetzt ihn ein neues ZIP, bleiben die Werte für den Vergleich.</summary>
    internal static void VergissWerte(SqliteConnection v, long akteId, long importId)
    {
        v.Fuehre("DELETE FROM behebung_vorher WHERE akte_id=$1 AND import_sha256=(SELECT sha256 FROM import WHERE id=$2)", akteId, importId);
        // «Behoben» kann auf diesem Import beruhen. Die nächste Bewertung entscheidet neu
        VergissBehoben(v, akteId);
    }

    internal static void VergissBehoben(SqliteConnection v, long akteId) => v.Fuehre("UPDATE behebung SET behoben=NULL WHERE akte_id=$1", akteId);

    /// <summary>Nach jeder Bewertung: Ist ein Fehler weg, merkt sich die App das. Nur so erkennt sie, dass er wiederkommt.</summary>
    internal static void MerkeBehoben(SqliteConnection v, long akteId, IReadOnlyList<Ergebnis> ergebnisse, IReadOnlyList<SystemDaten> systeme, IReadOnlyList<Ausnahme> ausnahmen, Schwellen schwellen, DateTime am)
    {
        var nachRegel = ergebnisse.ToDictionary(e => e.Regel.Id);
        foreach (var (regelId, behebung) in Alle(v, akteId).Where(b => b.Value.Behoben is null))
            if (Kontrolle.Rechne(behebung, nachRegel.GetValueOrDefault(regelId), systeme, ausnahmen, schwellen, TimeZoneInfo.Local) is { Weg: true })
                v.Fuehre("UPDATE behebung SET behoben=$3 WHERE akte_id=$1 AND regel_id=$2", akteId, regelId, am.AlsText());
    }

    /// <summary>Nur was über das Ergebnis entscheidet. Ein besserer Text ändert die Regel nicht.</summary>
    internal static string Pruefsumme(Regel r) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { r.Pruefung, r.NurWenn, r.Standardwert, r.Ereignis, r.Programm }, Bewertungen.Format)));

    internal static bool IstSchritt(string schritt) => Schrittform().IsMatch(schritt);

    [GeneratedRegex(@"^[a-z0-9-]{1,80}\z")]
    private static partial Regex Schrittform();

    private void Aendern(long akteId, Action<SqliteConnection> arbeit) => db.Schreiben(v =>
    {
        if (Aktenablage.Hole(v, akteId).Stand == Aktenstand.Abgeschlossen) throw new Abgelehnt(409, "Die Akte ist abgeschlossen und lässt sich nicht mehr ändern.");
        arbeit(v);
        return true;
    });

    private static void Merke(SqliteConnection v, long akteId, Ergebnis ergebnis)
    {
        var systeme = v.Lies($"SELECT s.name, {Importe.Rolle}, COALESCE(n.beginn, i.beginn), COALESCE(n.sha256, i.sha256) FROM system s JOIN import i ON i.id=s.import_id LEFT JOIN bereich b ON b.system_id=s.id AND b.name=$2 LEFT JOIN import n ON n.id=b.import_id WHERE i.akte_id=$1",
            r => (Name: r.GetString(0), Rolle: r.GetString(1), Beginn: r.GetString(2), Sha256: r.GetString(3)), akteId, Regelbereiche.Eigene(ergebnis.Regel).FirstOrDefault() ?? "");
        foreach (var e in ergebnis.Einzeln.Where(e => e.Status == Status.Abweichend))
        {
            // Dasselbe System kann in zwei Rollen gelesen sein. Es zählt die, für die der Befund gilt.
            var passend = systeme.Where(s => s.Name == e.System).OrderBy(s => Rang(s.Rolle)).ToArray();
            if (passend.Length == 0) continue;
            var (_, rolle, beginn, sha256) = passend[0];
            v.Fuehre("INSERT INTO behebung_vorher(akte_id, regel_id, system, rolle, wert, gelesen, import_sha256) VALUES($1, $2, $3, $4, $5, $6, $7) ON CONFLICT DO NOTHING",
                akteId, ergebnis.Regel.Id, e.System, rolle, Wert(ergebnis, e), beginn, sha256);

            int Rang(string r) => e.Rolle is { } eigene ? r == eigene ? 0 : 1 : ergebnis.Regel.GiltFuer.Any(z => Ziel(z) == r) ? 0 : 1;
        }
    }

    private static string Ziel(string giltFuer) => giltFuer switch { Bewerter.Worker => "Worker", Bewerter.Server => "Server", "entra-id" => "EntraId", _ => "Verwaltungsserver" };

    internal static string Wert(Ergebnis ergebnis, Einzelergebnis e)
    {
        if (ergebnis.Regel.Ereignis is not null) return Zahl(Ereignisse.Summe((ergebnis.Vorkommen ?? []).Where(x => x.System == e.System).Select(x => x.Anzahl)));
        // Einzelheiten sind oft Namen von Konten. Kein Name steht an einer zweiten Stelle.
        if (ergebnis.Regel.Einzelheiten is null) return e.Gelesen;
        return int.TryParse(e.Gelesen, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? Zahl(n) : Zahl(e.Einzelheiten?.Count ?? 0);
    }

    private static string Zahl(int n) => n.ToString(CultureInfo.InvariantCulture);
}
