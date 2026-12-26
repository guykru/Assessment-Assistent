using System.Text.Json;
using AssessmentAssistent.Sammler;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <summary>Alle Werte sind Erfahrungswerte von fleXunite, keine Vorgaben eines Herstellers.</summary>
/// <param name="MindestensWorker">Gleicher Absturz auf so vielen Workern gilt als Muster.</param>
/// <param name="MindestensAnzahl">So viele gleiche Abstürze im gelesenen Zeitraum gelten als Muster.</param>
/// <param name="WarnfristTage">Ältere Prüfdaten von Regeln werden gemeldet.</param>
public sealed record Schwellen(int MindestensWorker = 3, int MindestensAnzahl = 10, int WarnfristTage = 180);

public sealed class Einstellungen(Datenbank db)
{
    private const string Schluessel = "schwellen", Signaturschluessel = "signatur";

    public Schwellen Lesen()
    {
        using var v = db.Oeffnen();
        return Lesen(v);
    }

    internal static Schwellen Lesen(SqliteConnection v) =>
        v.Lies("SELECT wert FROM einstellung WHERE schluessel=$1", r => JsonSerializer.Deserialize<Schwellen>(r.GetString(0)), Schluessel)
            .SingleOrDefault() ?? new();

    public void Speichern(Schwellen s)
    {
        if (s.MindestensWorker < 1 || s.MindestensAnzahl < 1 || s.WarnfristTage < 1) throw new Abgelehnt(400, "Jeder Schwellenwert muss mindestens 1 sein.");
        Schreiben(Schluessel, JsonSerializer.Serialize(s));
    }

    public Signaturart Signatur()
    {
        using var v = db.Oeffnen();
        return v.Lies("SELECT wert FROM einstellung WHERE schluessel=$1", r => Enum.Parse<Signaturart>(r.GetString(0)), Signaturschluessel).SingleOrDefault();
    }

    public void SpeichereSignatur(Signaturart art) => Schreiben(Signaturschluessel, art.ToString());

    private void Schreiben(string schluessel, string wert)
    {
        using var v = db.Oeffnen();
        v.Fuehre("INSERT INTO einstellung(schluessel, wert) VALUES($1, $2) ON CONFLICT(schluessel) DO UPDATE SET wert=excluded.wert",
            schluessel, wert);
    }
}
