using System.Text.Json;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sammler;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

public sealed class Einstellungen(Datenbank db)
{
    private const string Schluessel = "schwellen", Signaturschluessel = "signatur", Grenzschluessel = "grenzwerte";

    private const int Mindestdauer = 7;

    public Schwellen Lesen()
    {
        using var v = db.Oeffnen();
        return Lesen(v);
    }

    internal static Schwellen Lesen(SqliteConnection v) =>
        (v.Lies("SELECT wert FROM einstellung WHERE schluessel=$1", r => JsonSerializer.Deserialize<Schwellen>(r.GetString(0)), Schluessel)
            .SingleOrDefault() ?? new()) is var s && s.MindestensTage is null ? s with { MindestensTage = Mindestdauer } : s;

    public void Speichern(Schwellen s)
    {
        if (s.MindestensWorker < 1 || s.MindestensAnzahl < 1) throw new Abgelehnt(400, "Jeder Schwellenwert muss mindestens 1 sein.");
        if (s.MindestensWorker > 1000 || s.MindestensAnzahl > 10000) throw new Abgelehnt(400, "Höchstens 1000 Worker und 10000 Mal. Darüber fände die App nichts mehr.");
        if (s.MindestensTage is < 1 or > 30) throw new Abgelehnt(400, "Die Mindestdauer muss zwischen 1 und 30 Tagen liegen.");
        if (s.WarnfristTage is < 1 or > 3650) throw new Abgelehnt(400, "Die Warnfrist muss zwischen 1 und 3650 Tagen liegen.");
        Schreiben(Schluessel, JsonSerializer.Serialize(s));
    }

    public Grenzwerte Grenzwerte()
    {
        using var v = db.Oeffnen();
        return Grenzwerte(v);
    }

    /// <summary>Die Schwellen, mit denen die Akte bewertet ist. Ohne Bewertung gelten die Einstellungen.</summary>
    public Grenzwerte Grenzwerte(long akteId)
    {
        using var v = db.Oeffnen();
        return v.Lies("SELECT grenzwerte FROM bewertung WHERE akte_id=$1 ORDER BY id DESC LIMIT 1", r => r.IsDBNull(0) ? null : JsonSerializer.Deserialize<Grenzwerte>(r.GetString(0)), akteId).SingleOrDefault() ?? Grenzwerte(v);
    }

    internal static Grenzwerte Grenzwerte(SqliteConnection v) =>
        v.Lies("SELECT wert FROM einstellung WHERE schluessel=$1", r => JsonSerializer.Deserialize<Grenzwerte>(r.GetString(0)), Grenzschluessel).SingleOrDefault() ?? new();

    public void SpeichereGrenzwerte(Grenzwerte g)
    {
        if (new[] { g.SupportTage, g.ZertifikatTage, g.AnmeldungSekunden, g.AuslastungProzent, g.LueckenTage, g.ListeTage }.Any(w => w < 1)) throw new Abgelehnt(400, "Jeder Schwellenwert muss mindestens 1 sein.");
        if (g.AnmeldungSekunden > 3600) throw new Abgelehnt(400, "Die Anmeldung ist höchstens 3600 Sekunden.");
        if (g.AuslastungProzent > 100) throw new Abgelehnt(400, "Die Auslastung ist höchstens 100 Prozent.");
        if (g.SupportTage > 3650 || g.ZertifikatTage > 3650) throw new Abgelehnt(400, "Die Vorwarnung ist höchstens 3650 Tage.");
        if (g.LueckenTage > 3650 || g.ListeTage > 3650) throw new Abgelehnt(400, "Die Schwellen für Programme sind höchstens 3650 Tage.");
        Schreiben(Grenzschluessel, JsonSerializer.Serialize(g));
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
