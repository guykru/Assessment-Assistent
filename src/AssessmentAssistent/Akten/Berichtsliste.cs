using AssessmentAssistent.Berichte;

namespace AssessmentAssistent.Akten;

/// <param name="Geaendert">Der Bericht sähe heute anders aus.</param>
public sealed record LetzterBericht(string Format, DateTime Am, bool Geaendert);

/// <param name="Grund">Warum es diesen Bericht noch nicht gibt.</param>
public sealed record Berichtsstand(bool Moeglich, string? Grund, LetzterBericht? Letzter);

/// <summary>Erstellt Berichte und merkt sich, wann. Die Dateien selbst bleiben nicht in der App: Sie wären eine zweite Kopie von Kundendaten.</summary>
public sealed class Berichtsliste(Datenbank db, Berichtssammler sammler)
{
    /// <param name="format">«pdf» oder «docx».</param>
    public (byte[] Datei, string Name) Erstelle(long akteId, Berichtsart art, string format)
    {
        var inhalt = sammler.Sammle(akteId, art);
        var datei = format == "pdf" ? PdfBericht.Erstelle(inhalt) : WordBericht.Erstelle(inhalt);
        db.Schreiben(v =>
        {
            Aktenablage.Hole(v, akteId); // Der Kunde könnte inzwischen gelöscht sein
            return v.Fuehre("INSERT INTO bericht(akte_id, art, format, am, pruefsumme) VALUES($1, $2, $3, $4, $5)", akteId, art.ToString(), format, DateTime.UtcNow.AlsText(), inhalt.Pruefsumme());
        });
        return (datei, inhalt.Dateiname(format));
    }

    /// <summary>Gibt es schon einen Bericht, ist er zu erneuern, oder die Akte ist fertig.</summary>
    public Kundenkarte MitBericht(Kundenkarte karte)
    {
        if (karte is not { Naechster: Schritt.BerichtErstellen, BerichtVom: not null }) return karte;
        var geaendert = Enum.GetValues<Berichtsart>().Any(art => Stand(karte.Akte.Id, art).Letzter is { Geaendert: true });
        return karte with { Naechster = geaendert ? Schritt.BerichtErneuern : Schritt.Abschliessen };
    }

    public Berichtsstand Stand(long akteId, Berichtsart art)
    {
        string? summe = null, grund = null;
        try { summe = sammler.Sammle(akteId, art).Pruefsumme(); }
        catch (Abgelehnt e) when (e.Status == 409) { grund = e.Message; }
        using var v = db.Oeffnen();
        return new(grund is null, grund, v.Lies("SELECT format, am, pruefsumme FROM bericht WHERE akte_id=$1 AND art=$2 ORDER BY id DESC LIMIT 1",
            r => new LetzterBericht(r.GetString(0), r.Zeit(1), r.GetString(2) != summe), akteId, art.ToString()).SingleOrDefault());
    }
}
