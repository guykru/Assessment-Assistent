using AssessmentAssistent.Akten;
using AssessmentAssistent.Anleitungen;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sammler;

namespace AssessmentAssistent.Api;

/// <summary>Alles, woraus der Auftrag für die Kontrolle entsteht.</summary>
public sealed class Kontrollauftraege(Aktenablage akten, Bewertungen bewertungen, Bearbeitungen bearbeitungen, Behebungen behebungen, Importe importe, Regelsatz satz, Anleitungssatz anleitungen, Listen listen)
{
    public IReadOnlyList<Kontrollauftrag> Zu(long id)
    {
        if (akten.Hole(id).Stand == Aktenstand.Abgeschlossen || bewertungen.Aktuelle(id) is not { } bewertung) return [];
        return Kontrollauftrag.Rechne(bearbeitungen.Befunde(id), behebungen.Alle(id), importe.Daten(id), satz, anleitungen, listen, bewertung.Schwellen, DateTime.UtcNow, TimeZoneInfo.Local);
    }

    public byte[] Datei(long id, string modus) => (Zu(id).FirstOrDefault(a => a.Modus == modus) ?? throw new Abgelehnt(404, "Kein Befund wartet auf eine Kontrolle.")).AlsDatei(DateOnly.FromDateTime(DateTime.Now));
}

public static class KontrolleApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/akten/{id:long}/kontrolle", (long id, Kontrollauftraege auftraege) => auftraege.Zu(id));
        app.MapGet("/api/akten/{id:long}/kontrolle/{modus}/auftrag", (long id, string modus, Kontrollauftraege auftraege) =>
            Results.File(auftraege.Datei(id, modus), "application/json", Kontrollauftrag.Datei));
        app.MapGet("/api/akten/{id:long}/kontrolle/{modus}/paket", (long id, string modus, Kontrollauftraege auftraege, Sammlerpaket paket, Einstellungen einstellungen) =>
        {
            var art = einstellungen.Signatur();
            return Results.File(paket.Zip(art, auftraege.Datei(id, modus)), "application/zip", $"fleXunite-Sammler-{paket.Angaben(art).Version}-Kontrolle.zip");
        });
    }
}
