using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <summary>Eine ungeprüfte Vermutung der KI zu einem Ereignis. Nie ein Befund, zählt nirgends mit.</summary>
/// <param name="Uebernommen">Der Berater will den Hinweis im Bericht haben.</param>
public sealed record KiHinweis(long Id, string Ursache, string Empfehlung, string Modell, DateTime Am, bool Uebernommen);

/// <param name="Urteil">Ob der Name der Quelle übertragen werden darf.</param>
public sealed record OffenesEreignis(string Quelle, int Id, string Stufe, int Anzahl, int Worker, DateTime? Letzte, Quellenurteil Urteil, KiHinweis? Hinweis, IReadOnlyList<Ereignismuster>? Muster = null);

/// <summary>Lässt nur eine Abfrage aufs Mal durch. So kostet ein Doppelklick nicht doppelt.</summary>
public sealed class KiWarteschlange
{
    private readonly List<(string Datei, long Akte, string Regel)> _laufende = [];

    public SemaphoreSlim Einzeln { get; } = new(1, 1);

    internal bool Laeuft((string, long, string) was)
    {
        lock (_laufende) return _laufende.Contains(was);
    }

    /// <summary>Gilt als laufend, bis das Ergebnis freigegeben ist, auch während es noch wartet.</summary>
    internal IDisposable Merke((string, long, string) was)
    {
        lock (_laufende) _laufende.Add(was);
        return new Eintrag(this, was);
    }

    private sealed class Eintrag(KiWarteschlange schlange, (string, long, string) was) : IDisposable
    {
        public void Dispose()
        {
            lock (schlange._laufende) schlange._laufende.Remove(was);
        }
    }
}

public sealed class KiHinweise(Datenbank db, Regelsatz satz, IKiDienst dienst, KiWarteschlange schlange, [FromKeyedServices("ki")] ISchluesselablage ablage)
{
    private const string Spalten = "SELECT id, ursache, empfehlung, modell, am, uebernommen, quelle, ereignis_id FROM ki_hinweis";

    /// <summary>Ereignisse ohne geprüfte Regel, mit ihrem Hinweis. Ein Hinweis zu einem Ereignis, das es nicht mehr gibt, bleibt gespeichert, zählt hier aber nicht.</summary>
    public IReadOnlyList<OffenesEreignis> Offene(long akteId)
    {
        using var v = db.Oeffnen();
        return Offene(v, akteId);
    }

    public void SetzeZustimmung(long akteId, bool erteilt) => db.Schreiben(v =>
    {
        if (Aktenablage.Hole(v, akteId).Stand == Aktenstand.Abgeschlossen && erteilt) throw Abgeschlossen();
        return v.Fuehre("UPDATE akte SET ki_erlaubt=$1, ki_erlaubt_am=$2 WHERE id=$3", erteilt ? 1 : 0, erteilt ? DateTime.UtcNow.AlsText() : null, akteId);
    });

    /// <summary>Fragt den KI-Dienst, wenn es noch keinen Hinweis gibt.</summary>
    /// <param name="nameGeprueft">Der Berater hat bestätigt, dass der Name der Quelle den Kunden nicht verrät.</param>
    public async Task Hole(long akteId, EreignisId ereignis, bool nameGeprueft)
    {
        if (db.IstDemo) throw new Abgelehnt(409, "Im Demo-Modus sind KI-Hinweise gesperrt.");
        await schlange.Einzeln.WaitAsync();
        try
        {
            var auftrag = db.Schreiben(v => Pruefe(v, akteId, ereignis, nameGeprueft) is { } g ? Tuple.Create(g, KiUebertragungen.Beginne(v, akteId, KiUebertragungen.Hinweis, KiDienst.Uebertragungstext(g))) : null);
            if (auftrag is not var (gesucht, nr)) return;
            // Ohne Abbruch, wenn die Seite geschlossen wird: Die Antwort ist bezahlt und wird gespeichert.
            await KiUebertragungen.Sende(db, akteId, nr, () => dienst.Frage(gesucht, CancellationToken.None), a => a.Modell, (v, a) => Speichern(v, akteId, gesucht, a));
        }
        finally { schlange.Einzeln.Release(); }
    }

    public void Uebernehmen(long akteId, long nr, bool ja) => Aendern(akteId, v => v.Fuehre("UPDATE ki_hinweis SET uebernommen=$1 WHERE id=$2 AND akte_id=$3", ja ? 1 : 0, nr, akteId));

    public void Verwerfen(long akteId, long nr) => Aendern(akteId, v => v.Fuehre("DELETE FROM ki_hinweis WHERE id=$1 AND akte_id=$2", nr, akteId));

    internal static int Speichern(SqliteConnection v, long akteId, EreignisId ereignis, KiAntwort a) =>
        v.Fuehre("INSERT INTO ki_hinweis(akte_id, quelle, ereignis_id, ursache, empfehlung, modell, am) VALUES($1, $2, $3, $4, $5, $6, $7)",
            akteId, ereignis.Quelle, ereignis.Id, a.Ursache, a.Empfehlung, a.Modell, DateTime.UtcNow.AlsText());

    /// <summary>Entfernt Hinweise zu Ereignissen, die in keinem geltenden Import mehr stehen.</summary>
    internal static void EntferneUeberzaehlige(SqliteConnection v, long akteId)
    {
        var vorhanden = Ereignisse.OhneGeprueft(new("", [], []), [.. Importe.Daten(v, akteId).Where(s => s.Modus == "Worker")]).Select(o => (o.Quelle.ToUpperInvariant(), o.Id)).ToHashSet();
        foreach (var (nr, ereignis) in v.Lies("SELECT id, quelle, ereignis_id FROM ki_hinweis WHERE akte_id=$1", r => (r.GetInt64(0), (r.GetString(1).ToUpperInvariant(), r.GetInt32(2))), akteId))
            if (!vorhanden.Contains(ereignis)) v.Fuehre("DELETE FROM ki_hinweis WHERE id=$1", nr);
    }

    /// <summary>Gibt das Ereignis so zurück, wie es in den Daten steht, oder null, wenn es schon einen Hinweis hat.</summary>
    private EreignisId? Pruefe(SqliteConnection v, long akteId, EreignisId ereignis, bool nameGeprueft)
    {
        var akte = Aktenablage.Hole(v, akteId);
        if (akte.Stand == Aktenstand.Abgeschlossen) throw Abgeschlossen();
        if (!akte.KiErlaubt) throw new Abgelehnt(409, "Für diesen Kunden ist keine Zustimmung zu KI-Hinweisen bestätigt.");
        // Nur was in den Daten steht. So lässt sich kein freier Text übertragen.
        var offen = Offene(v, akteId).FirstOrDefault(o => o.Id == ereignis.Id && o.Quelle == ereignis.Quelle)
            ?? throw new Abgelehnt(400, "Dieses Ereignis steht nicht unter «Ohne geprüfte Regel».");
        if (offen.Hinweis is not null) return null;
        if (offen.Urteil == Quellenurteil.Gesperrt)
            throw new Abgelehnt(409, "Der Name der Quelle enthält den Namen des Kunden oder eines Systems, oder er ist kein üblicher Name einer Quelle. Er wird nicht übertragen.");
        if (offen.Urteil == Quellenurteil.Bestaetigen && !nameGeprueft)
            throw new Abgelehnt(409, "Bitte zuerst bestätigen, dass der Name der Quelle den Kunden nicht verrät.");
        if (!ablage.Vorhanden) throw new Abgelehnt(409, "Bitte zuerst den Schlüssel für die KI-Hinweise eintragen.");
        return new(offen.Quelle, offen.Id);
    }

    internal IReadOnlyList<OffenesEreignis> Offene(SqliteConnection v, long akteId)
    {
        var akte = Aktenablage.Hole(v, akteId);
        if (Bewertungen.Aktuelle(v, akteId) is not { } bewertung) return [];
        var systeme = Importe.Daten(v, akteId);
        string[] namen = [.. systeme.Select(s => s.System).Distinct()];
        var domaenen = new Angabenquelle(akte.Name, systeme, satz, new Dictionary<string, string>()).Domaenen;
        var ausRegeln = satz.Ereignisquellen;
        // Massgebend sind die Regeln der gespeicherten Bewertung. So steht jedes Ereignis an genau einem Ort, auch wenn die App inzwischen neue Regeln hat.
        var bewertet = satz with { Regeln = [.. bewertung.Ergebnisse.Select(e => e.Regel)] };
        var hinweise = v.Lies(Spalten + " WHERE akte_id=$1", r => (Ereignis: (r.GetString(6).ToUpperInvariant(), r.GetInt32(7)),
            Hinweis: new KiHinweis(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.Zeit(4), r.GetInt64(5) == 1)), akteId).ToDictionary(h => h.Ereignis, h => h.Hinweis);
        return [.. Ereignisse.OhneGeprueft(bewertet, [.. systeme.Where(s => s.Modus == "Worker")]).Select(o => new OffenesEreignis(o.Quelle, o.Id, o.Stufe, o.Anzahl, o.Worker, o.Letzte,
            Quellenpruefung.Pruefe(o.Quelle, akte.Name, namen, ausRegeln, domaenen), hinweise.GetValueOrDefault((o.Quelle.ToUpperInvariant(), o.Id)), o.Muster))];
    }

    private void Aendern(long akteId, Func<SqliteConnection, int> arbeit) => db.Schreiben(v =>
    {
        if (Aktenablage.Hole(v, akteId).Stand == Aktenstand.Abgeschlossen) throw Abgeschlossen();
        return arbeit(v) == 1 ? 1 : throw new Abgelehnt(404, "Diesen Hinweis gibt es nicht mehr.");
    });

    private static Abgelehnt Abgeschlossen() => new(409, "Die Akte ist abgeschlossen.");
}
