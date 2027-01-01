using AssessmentAssistent.Akten;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;

namespace AssessmentAssistent.Api;

/// <summary>Die Seite «Bekannte Applikationen» und die Applikationen einer Akte.</summary>
public static class ApplikationenApi
{
    public static void Einbinden(WebApplication app)
    {
        app.MapGet("/api/applikationen", (Warnungen w, Regelsatz satz) => new { Zeilen = w.Alle(satz.Programme!) });
        app.MapGet("/api/applikationen/warnungen", (Warnungen w, Regelsatz satz, Einstellungen einstellungen) => new { Liste = Listenstand.Aus(satz.Programme!, einstellungen.Grenzwerte().ListeTage), Kunden = w.JeKunde(satz.Programme!) });
        app.MapGet("/api/akten/{id:long}/applikationen", (long id, Warnungen w, Regelsatz satz) => w.DerAkte(id, satz.Programme!));
    }
}
