using AssessmentAssistent.Akten;
using AssessmentAssistent.Sammler;

namespace AssessmentAssistent.Api;

public sealed record SignaturEingabe(string? Signatur);

public static class SammlerApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/sammler", (Sammlerpaket paket, Einstellungen einstellungen) => paket.Angaben(einstellungen.Signatur()));
        app.MapGet("/api/sammler/paket", (Sammlerpaket paket, Einstellungen einstellungen) =>
        {
            var art = einstellungen.Signatur();
            return Results.File(paket.Zip(art), "application/zip", $"fleXunite-Sammler-{paket.Angaben(art).Version}.zip");
        });
        app.MapPut("/api/einstellungen/signatur", (SignaturEingabe eingabe, Einstellungen einstellungen) =>
        {
            if (eingabe.Signatur == "Zertifikat") throw new Abgelehnt(400, "Das Zertifikat von fleXunite ist noch nicht beschafft.");
            var art = Enum.GetValues<Signaturart>().Where(a => a.ToString() == eingabe.Signatur).Select(a => (Signaturart?)a).SingleOrDefault();
            einstellungen.SpeichereSignatur(art ?? throw new Abgelehnt(400, "Diese Signatur gibt es nicht."));
            return Results.NoContent();
        });
    }
}
