using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <summary>Welche Auswertungen im vollen Bericht stehen. Gespeichert ist nur die Abwahl: Neue Auswertungen stehen von selbst darin.</summary>
public sealed class Berichtswahl(Datenbank db)
{
    public const string Supportende = "supportende", Unterschiede = "unterschiede", Zertifikate = "zertifikate", TeamsEdge = "teams-edge", Ballast = "ballast",
        Anmeldung = "anmeldung", Auslastung = "auslastung", Container = "container", Fehlschlaege = "fehlschlaege",
        Luecken = "luecken", NichtGeprueft = "nicht-geprueft", NeuereVersion = "neuere-version";
    internal static readonly HashSet<string> Namen = [Supportende, Unterschiede, Zertifikate, TeamsEdge, Ballast, Anmeldung, Auslastung, Container, Fehlschlaege, Luecken, NichtGeprueft, NeuereVersion];

    public IReadOnlySet<string> Abgewaehlt(long akteId) => db.Lesen(v => Abgewaehlt(v, akteId));

    internal static IReadOnlySet<string> Abgewaehlt(SqliteConnection v, long akteId) =>
        v.Lies("SELECT auswertung FROM nicht_im_bericht WHERE akte_id=$1", r => r.GetString(0), akteId).ToHashSet();

    /// <param name="auswertung">Mehrere mit Komma getrennt. Sie ändern sich zusammen oder gar nicht.</param>
    public void Setze(long akteId, string auswertung, bool imBericht)
    {
        var namen = auswertung.Split(',');
        if (!namen.All(Namen.Contains)) throw new Abgelehnt(404, "Diese Auswertung gibt es nicht.");
        db.Schreiben(v =>
        {
            if (Aktenablage.Hole(v, akteId).Stand == Aktenstand.Abgeschlossen) throw new Abgelehnt(409, "Die Akte ist abgeschlossen und lässt sich nicht mehr ändern.");
            foreach (var name in namen) v.Fuehre(imBericht ? "DELETE FROM nicht_im_bericht WHERE akte_id=$1 AND auswertung=$2" : "INSERT OR IGNORE INTO nicht_im_bericht(akte_id, auswertung) VALUES($1, $2)", akteId, name);
            return true;
        });
    }
}
