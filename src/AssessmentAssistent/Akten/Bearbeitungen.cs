using AssessmentAssistent.Regeln;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <summary>Was der Berater zu einer Regel erfasst hat. Leere Texte bedeuten: Es gilt der Text der Regel.</summary>
public sealed record Bearbeitung(string RegelId, string? Titel, string? Begruendung, string? Massnahme, string? AkzeptiertWeil, string? AkzeptiertBeiWert);

/// <summary>Ein Ergebnis zusammen mit dem, was der Berater dazu erfasst hat.</summary>
/// <param name="Akzeptiert">Bewusst akzeptierte Abweichung. Gilt nur, solange der gelesene Wert derselbe ist.</param>
public sealed record Befund(Ergebnis Ergebnis, string Titel, string Begruendung, string Massnahme, bool Bearbeitet,
    bool Akzeptiert, string? AkzeptiertWeil, string? Hinweis)
{
    public bool Offen => Ergebnis.Status == Status.Abweichend && !Akzeptiert;
}

/// <summary>Bearbeitungen hängen an der Regel und nicht an der Bewertung. So überstehen sie eine neue Bewertung.</summary>
public sealed class Bearbeitungen(Datenbank db)
{
    internal const int HoechstensGewaehlt = 3, LaengsterTitel = 200;

    /// <summary>Alle Befunde der letzten Bewertung, geordnet nach Regel-ID.</summary>
    public IReadOnlyList<Befund> Befunde(long akteId)
    {
        using var v = db.Oeffnen();
        return Befunde(v, akteId);
    }

    public void Speichern(long akteId, string regelId, string? titel, string? begruendung, string? massnahme) => Aendern(akteId, v =>
    {
        if (titel?.Trim().Length > LaengsterTitel) throw new Abgelehnt(400, $"Der Titel darf höchstens {LaengsterTitel} Zeichen haben.");
        var ergebnis = Finde(v, akteId, regelId).Ergebnis;
        var regel = ergebnis.Regel;
        v.Fuehre("""
            INSERT INTO bearbeitung(akte_id, regel_id, titel, begruendung, massnahme) VALUES($1, $2, $3, $4, $5)
            ON CONFLICT(akte_id, regel_id) DO UPDATE SET titel=excluded.titel, begruendung=excluded.begruendung, massnahme=excluded.massnahme
            """, akteId, regelId, Eigener(titel, ergebnis.Titel), Eigener(begruendung, regel.Begruendung), Eigener(massnahme, regel.Massnahme));
    });

    public void Akzeptieren(long akteId, string regelId, string weil) => Aendern(akteId, v =>
    {
        if (string.IsNullOrWhiteSpace(weil)) throw new Abgelehnt(400, "Bitte begründen, warum die Abweichung akzeptiert ist.");
        var e = Finde(v, akteId, regelId).Ergebnis;
        if (e.Status != Status.Abweichend) throw new Abgelehnt(409, "Nur eine Abweichung lässt sich akzeptieren.");
        v.Fuehre("""
            INSERT INTO bearbeitung(akte_id, regel_id, akzeptiert_weil, akzeptiert_bei_wert) VALUES($1, $2, $3, $4)
            ON CONFLICT(akte_id, regel_id) DO UPDATE SET akzeptiert_weil=excluded.akzeptiert_weil, akzeptiert_bei_wert=excluded.akzeptiert_bei_wert
            """, akteId, regelId, weil.Trim(), e.Merkmal);
    });

    public void AkzeptierenAufheben(long akteId, string regelId) => Aendern(akteId, v =>
        v.Fuehre("UPDATE bearbeitung SET akzeptiert_weil=NULL, akzeptiert_bei_wert=NULL WHERE akte_id=$1 AND regel_id=$2", akteId, regelId));

    /// <summary>Legt die Befunde für «Eine Seite» fest, in dieser Reihenfolge.</summary>
    public void Waehlen(long akteId, IReadOnlyList<string> regelIds) => Aendern(akteId, v =>
    {
        if (regelIds.Count > HoechstensGewaehlt) throw new Abgelehnt(400, $"Es lassen sich höchstens {HoechstensGewaehlt} Befunde wählen.");
        if (regelIds.Distinct().Count() != regelIds.Count) throw new Abgelehnt(400, "Ein Befund ist doppelt gewählt.");
        if (regelIds.Any(id => !Finde(v, akteId, id).Offen)) throw new Abgelehnt(409, "Nur eine offene Abweichung lässt sich wählen.");
        SchreibeAuswahl(v, akteId, regelIds);
    });

    /// <summary>Leer: Noch nichts gewählt, es gilt der Vorschlag.</summary>
    public IReadOnlyList<string> Gewaehlt(long akteId)
    {
        using var v = db.Oeffnen();
        return Gewaehlt(v, akteId);
    }

    /// <summary>Nimmt Befunde aus der Auswahl, die keine offenen Abweichungen mehr sind, und führt den Stand der Akte nach.</summary>
    internal static void Abgleichen(SqliteConnection v, long akteId)
    {
        var befunde = Befunde(v, akteId);
        var offen = befunde.Where(b => b.Offen).Select(b => b.Ergebnis.Regel.Id).ToHashSet();
        string[] gewaehlt = [.. Gewaehlt(v, akteId).Where(offen.Contains)];
        SchreibeAuswahl(v, akteId, gewaehlt);
        var bereit = NochZuWaehlen(befunde, gewaehlt) == 0;
        v.Fuehre("UPDATE akte SET stand=$1 WHERE id=$2 AND stand IN ($3, $4)", (bereit ? Aktenstand.BerichtBereit : Aktenstand.InBewertung).ToString(),
            akteId, nameof(Aktenstand.InBewertung), nameof(Aktenstand.BerichtBereit));
    }

    /// <summary>Löscht den gemerkten Wert jeder Annahme, die nicht mehr gilt. Er stammt vielleicht aus einem entfernten Import. Die Begründung bleibt.</summary>
    internal static void VergissAlteWerte(SqliteConnection v, long akteId)
    {
        var gueltig = Befunde(v, akteId).Where(b => b.Akzeptiert).Select(b => b.Ergebnis.Regel.Id).ToHashSet();
        foreach (var regel in v.Lies("SELECT regel_id FROM bearbeitung WHERE akte_id=$1", r => r.GetString(0), akteId).Where(r => !gueltig.Contains(r)))
            v.Fuehre("UPDATE bearbeitung SET akzeptiert_bei_wert=NULL WHERE akte_id=$1 AND regel_id=$2", akteId, regel);
    }

    /// <summary>Sperrt die Akte oder öffnet sie wieder. Danach gilt der Stand, der sich aus der Auswahl ergibt.</summary>
    public void Abschliessen(long akteId, bool ja) => db.Schreiben(v =>
    {
        var geschlossen = Aktenablage.Hole(v, akteId).Stand == Aktenstand.Abgeschlossen;
        if (ja == geschlossen) return 0;
        if (!ja) v.Fuehre("UPDATE akte SET stand=$1 WHERE id=$2", nameof(Aktenstand.InBewertung), akteId);
        Abgleichen(v, akteId);
        if (!ja) return 1;
        return Aktenablage.Hole(v, akteId).Stand switch
        {
            Aktenstand.BerichtBereit => v.Fuehre("UPDATE akte SET stand=$1 WHERE id=$2", nameof(Aktenstand.Abgeschlossen), akteId),
            Aktenstand.ImportOffen => throw new Abgelehnt(409, "Zuerst ein ZIP mit mindestens einem Worker importieren."),
            _ => throw new Abgelehnt(409, "Bitte zuerst die Befunde für «Eine Seite» wählen."),
        };
    });

    /// <summary>Null heisst: Der Bericht ist bereit. Ohne offene Abweichung gibt es nichts zu wählen.</summary>
    internal static int NochZuWaehlen(IReadOnlyList<Befund> befunde, IReadOnlyCollection<string> gewaehlt) =>
        Math.Min(HoechstensGewaehlt, befunde.Count(b => b.Offen)) - gewaehlt.Count;

    private void Aendern(long akteId, Action<SqliteConnection> arbeit) => db.Schreiben(v =>
    {
        if (Aktenablage.Hole(v, akteId).Stand == Aktenstand.Abgeschlossen) throw new Abgelehnt(409, "Die Akte ist abgeschlossen und lässt sich nicht mehr ändern.");
        arbeit(v);
        Abgleichen(v, akteId);
        return true;
    });

    internal static IReadOnlyList<Befund> Befunde(SqliteConnection v, long akteId)
    {
        var eigene = v.Lies("SELECT regel_id, titel, begruendung, massnahme, akzeptiert_weil, akzeptiert_bei_wert FROM bearbeitung WHERE akte_id=$1",
            r => new Bearbeitung(r.GetString(0), Text(r, 1), Text(r, 2), Text(r, 3), Text(r, 4), Text(r, 5)), akteId).ToDictionary(b => b.RegelId);
        return [.. (Bewertungen.Aktuelle(v, akteId)?.Ergebnisse ?? []).Select(e => Verbinde(e, eigene.GetValueOrDefault(e.Regel.Id)))];
    }

    private static Befund Verbinde(Ergebnis e, Bearbeitung? b)
    {
        var angenommen = e.Status == Status.Abweichend && b?.AkzeptiertWeil is not null;
        var gilt = angenommen && b!.AkzeptiertBeiWert == e.Merkmal;
        return new(e, b?.Titel ?? e.Titel, b?.Begruendung ?? e.Regel.Begruendung, b?.Massnahme ?? e.Regel.Massnahme,
            (b?.Titel ?? b?.Begruendung ?? b?.Massnahme) is not null, gilt, angenommen ? b!.AkzeptiertWeil : null,
            angenommen && !gilt ? "Der Wert hat sich seit der Annahme geändert" : null);
    }

    private static Befund Finde(SqliteConnection v, long akteId, string regelId) =>
        Befunde(v, akteId).FirstOrDefault(b => b.Ergebnis.Regel.Id == regelId) ?? throw new Abgelehnt(404, "Diesen Befund gibt es nicht.");

    internal static List<string> Gewaehlt(SqliteConnection v, long akteId) =>
        v.Lies("SELECT regel_id FROM auswahl WHERE akte_id=$1 ORDER BY platz", r => r.GetString(0), akteId);

    private static void SchreibeAuswahl(SqliteConnection v, long akteId, IReadOnlyList<string> regelIds)
    {
        v.Fuehre("DELETE FROM auswahl WHERE akte_id=$1", akteId);
        for (var i = 0; i < regelIds.Count; i++)
            v.Fuehre("INSERT INTO auswahl(akte_id, platz, regel_id) VALUES($1, $2, $3)", akteId, i + 1, regelIds[i]);
    }

    private static string? Eigener(string? text, string ausRegel) => string.IsNullOrWhiteSpace(text) || text.Trim() == ausRegel ? null : text.Trim();

    private static string? Text(SqliteDataReader r, int spalte) => r.IsDBNull(spalte) ? null : r.GetString(spalte);
}
