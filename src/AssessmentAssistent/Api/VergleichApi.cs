using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Api;

public static class VergleichApi
{
    public static void Einbinden(WebApplication app) => app.MapGet("/api/akten/{id:long}/vergleich", (long id, long? mit, Vergleiche vergleiche) => vergleiche.Lies(id, mit));
}
