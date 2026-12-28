using System.Net;

namespace AssessmentAssistent.Start;

/// <remarks>«Temporaer»: gleiche Version, aber macOS führt sie aus einem temporären Ordner aus.</remarks>
public enum Startlage { Frei, EigeneApp, AndereVersion, FremdesProgramm, Temporaer }

public interface ISystemzugriff
{
    Startlage Pruefe();
    void StarteDienst();
    void BeendeAndere();
    void WarteAufEnde();
    void OeffneBrowser(string adresse);
}

/// <summary>Was beim Klick auf das Symbol geschieht: App im Hintergrund starten, falls sie nicht schon läuft, und den Browser öffnen.</summary>
/// <param name="temporaer">Auch dieser Starter läuft aus dem temporären Ordner. Dann ist die laufende App so gut wie er.</param>
public sealed class Starter(ISystemzugriff system, string datenordner, TimeSpan warten, bool temporaer = false)
{
    /// <summary>Hier hinein schreibt der Dienst, warum er nicht startet, wenn der Berater etwas dagegen tun kann.</summary>
    public const string Grunddatei = "start-grund.txt";
    private readonly string _grund = Path.Combine(datenordner, Grunddatei);

    public int Ausfuehren()
    {
        File.Delete(_grund);
        var lage = Pruefe();
        if (lage is Startlage.AndereVersion or Startlage.Temporaer)
        {
            // Zum Beispiel nach dem Ersetzen der App auf dem Mac, während die alte noch läuft.
            system.BeendeAndere();
            lage = WarteAuf(Startlage.Frei);
            if (lage is Startlage.AndereVersion or Startlage.Temporaer) lage = Startlage.EigeneApp; // Etwa der Container: Er lässt sich nur von aussen beenden
        }
        if (lage == Startlage.Frei)
        {
            system.StarteDienst();
            lage = WarteAuf(Startlage.EigeneApp);
        }
        if (lage == Startlage.EigeneApp)
        {
            system.OeffneBrowser(Programm.Adresse);
            return 0;
        }
        system.OeffneBrowser(Fehlerseite(lage == Startlage.FremdesProgramm
            ? $"Port {Programm.Port} ist durch ein anderes Programm belegt. Beenden Sie es und starten Sie die App noch einmal."
            : File.Exists(_grund) ? File.ReadAllText(_grund)
            : $"Einzelheiten stehen in der Datei {Path.Combine(datenordner, Protokoll.Dateiname)}."));
        return 1;
    }

    /// <summary>Gibt 0 zurück, sobald keine eigene App mehr läuft.</summary>
    public int Beenden()
    {
        if (system.Pruefe() is Startlage.Frei or Startlage.FremdesProgramm) return 0;
        system.BeendeAndere();
        if (WarteAuf(Startlage.Frei) != Startlage.Frei) return 1;
        system.WarteAufEnde();
        return 0;
    }

    private Startlage Pruefe() => system.Pruefe() is var lage && lage == Startlage.Temporaer && temporaer ? Startlage.EigeneApp : lage;

    private Startlage WarteAuf(Startlage gewuenscht)
    {
        var ende = DateTime.UtcNow + warten;
        while (true)
        {
            var lage = Pruefe();
            if (lage == gewuenscht || File.Exists(_grund) || DateTime.UtcNow > ende) return lage;
            Thread.Sleep(20);
        }
    }

    private string Fehlerseite(string grund)
    {
        var datei = Path.Combine(datenordner, "start-fehler.html");
        File.WriteAllText(datei, $$"""
            <!doctype html><html lang="de-CH"><meta charset="utf-8"><title>Assessment Assistent</title>
            <style>body{background:#0B0E09;color:#EDF1E8;font:16px/1.5 sans-serif;max-width:40em;margin:15vh auto;padding:0 1em;overflow-wrap:anywhere}</style>
            <h1>Die App startet nicht</h1><p>{{WebUtility.HtmlEncode(grund)}}</p></html>
            """);
        return datei;
    }
}
