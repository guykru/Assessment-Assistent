using System.Globalization;
using System.Text.RegularExpressions;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <summary>Was auf einem betroffenen System galt, als der Berater mit dem Beheben begann.</summary>
/// <param name="Wert">Bei Ereignissen und Konten nur die Anzahl.</param>
public sealed record Vorher(string System, string Rolle, string Wert, DateTime Gelesen);

/// <param name="Erledigt">Kennungen der abgehakten Schritte. Manche gibt es in der heutigen Anleitung vielleicht nicht mehr.</param>
public sealed record Behebung(DateTime Begonnen, IReadOnlyDictionary<string, DateTime> Erledigt, IReadOnlyList<Vorher> Vorher);

/// <summary>Häkchen zu den Anleitungen. Ein Häkchen heisst erledigt, nie behoben.</summary>
public sealed partial class Behebungen(Datenbank db)
{
    public Behebung? Hole(long akteId, string regelId) => Alle(akteId).GetValueOrDefault(regelId);

    /// <summary>Nach Regel-ID.</summary>
    public IReadOnlyDictionary<string, Behebung> Alle(long akteId) => db.Lesen(v =>
    {
        var schritte = v.Lies("SELECT regel_id, schritt, am FROM behebung_schritt WHERE akte_id=$1", r => (Regel: r.GetString(0), Schritt: r.GetString(1), Am: r.Zeit(2)), akteId).ToLookup(s => s.Regel);
        var vorher = v.Lies("SELECT regel_id, system, rolle, wert, gelesen FROM behebung_vorher WHERE akte_id=$1 ORDER BY system, rolle",
            r => (Regel: r.GetString(0), Vorher: new Vorher(r.GetString(1), r.GetString(2), r.GetString(3), r.Zeit(4))), akteId).ToLookup(x => x.Regel, x => x.Vorher);
        return (IReadOnlyDictionary<string, Behebung>)v.Lies("SELECT regel_id, begonnen FROM behebung WHERE akte_id=$1", r => (Regel: r.GetString(0), Begonnen: r.Zeit(1)), akteId)
            .ToDictionary(b => b.Regel, b => new Behebung(b.Begonnen, schritte[b.Regel].OrderBy(s => s.Schritt, StringComparer.Ordinal).ToDictionary(s => s.Schritt, s => s.Am), [.. vorher[b.Regel]]));
    });

    /// <summary>Das erste Häkchen merkt sich auch, was heute auf den betroffenen Systemen gilt.</summary>
    public void Setze(long akteId, string regelId, string schritt, bool erledigt) => Aendern(akteId, v =>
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
        if (v.Fuehre("INSERT INTO behebung(akte_id, regel_id, begonnen) VALUES($1, $2, $3) ON CONFLICT DO NOTHING", akteId, regelId, jetzt) > 0) Merke(v, akteId, ergebnis);
        v.Fuehre("INSERT INTO behebung_schritt(akte_id, regel_id, schritt, am) VALUES($1, $2, $3, $4) ON CONFLICT DO NOTHING", akteId, regelId, schritt, jetzt);
    });

    /// <summary>Von vorne beginnen: Das nächste Häkchen merkt sich den Stand neu.</summary>
    public void Neu(long akteId, string regelId) => Aendern(akteId, v => v.Fuehre("DELETE FROM behebung WHERE akte_id=$1 AND regel_id=$2", akteId, regelId));

    /// <summary>Nur beim Entfernen von Hand: Der Import gehörte vielleicht zu einem anderen Kunden. Ersetzt ihn ein neues ZIP, bleiben die Werte für den Vergleich.</summary>
    internal static void VergissWerte(SqliteConnection v, long akteId, long importId) =>
        v.Fuehre("DELETE FROM behebung_vorher WHERE akte_id=$1 AND import_sha256=(SELECT sha256 FROM import WHERE id=$2)", akteId, importId);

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
        var systeme = v.Lies($"SELECT s.name, {Importe.Rolle}, i.beginn, i.sha256 FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1",
            r => (Name: r.GetString(0), Rolle: r.GetString(1), Beginn: r.GetString(2), Sha256: r.GetString(3)), akteId);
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

    private static string Wert(Ergebnis ergebnis, Einzelergebnis e)
    {
        if (ergebnis.Regel.Ereignis is not null) return Zahl(ergebnis.Vorkommen?.Where(x => x.System == e.System).Sum(x => x.Anzahl) ?? 0);
        // Einzelheiten sind oft Namen von Konten. Kein Name steht an einer zweiten Stelle.
        if (ergebnis.Regel.Einzelheiten is null) return e.Gelesen;
        return int.TryParse(e.Gelesen, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? Zahl(n) : Zahl(e.Einzelheiten?.Count ?? 0);
    }

    private static string Zahl(int n) => n.ToString(CultureInfo.InvariantCulture);
}
