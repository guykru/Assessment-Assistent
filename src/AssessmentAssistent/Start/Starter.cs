using System.Net;

namespace AssessmentAssistent.Start;

/// <remarks>
/// «Temporaer»: gleiche Version, aber macOS führt sie aus einem temporären Ordner aus. «FremderBenutzer»: Die App kennt den Code
/// dieses Datenordners nicht. «OhneNachweis»: Sie nennt sich so, weist sich aber nicht aus, wie 0.1.4 und älter. «Container»: Er hat einen eigenen Code und lässt sich nur von aussen beenden.
/// </remarks>
public enum Startlage { Frei, EigeneApp, AndereVersion, OhneNachweis, FremdesProgramm, Temporaer, FremderBenutzer, Container }

public interface ISystemzugriff
{
    Startlage Pruefe();
    /// <summary>Wie «Pruefe», aber ohne den Port selbst zu belegen. Der eben gestartete Dienst fände ihn sonst besetzt und bräche ab.</summary>
    Startlage PruefeDienst();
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
    private static readonly TimeSpan Nachfragen = TimeSpan.FromSeconds(5);
    private readonly string _grund = Path.Combine(datenordner, Grunddatei);

    public int Ausfuehren()
    {
        File.Delete(_grund);
        var lage = ErsteLage();
        if (lage is Startlage.AndereVersion or Startlage.OhneNachweis or Startlage.Temporaer)
        {
            // Zum Beispiel nach dem Ersetzen der App auf dem Mac, während die alte noch läuft.
            system.BeendeAndere();
            lage = WarteAuf(Startlage.Frei);
            if (lage == Startlage.Temporaer) lage = Startlage.EigeneApp; // Sie lässt sich nicht beenden, arbeitet aber richtig
        }
        if (lage == Startlage.Frei)
        {
            system.StarteDienst();
            lage = WarteAuf(Startlage.EigeneApp, system.PruefeDienst);
        }
        // Nur eine App, die sich ausgewiesen hat, öffnet sich von selbst. Ein fremdes Programm könnte die Startseite sonst vortäuschen.
        if (lage is Startlage.EigeneApp or Startlage.AndereVersion)
        {
            system.OeffneBrowser(lage == Startlage.EigeneApp ? Anmeldeseite() : Programm.Adresse);
            return 0;
        }
        system.OeffneBrowser(Fehlerseite(lage == Startlage.FremdesProgramm
            ? $"Port {Programm.Port} ist durch ein anderes Programm belegt. Beenden Sie es und starten Sie die App noch einmal."
            : lage == Startlage.FremderBenutzer
            ? "Die App läuft schon unter einem anderen Benutzer dieses Geräts. Beenden Sie sie dort in der App mit «App beenden» und starten Sie sie hier noch einmal."
            : lage == Startlage.Container
            ? $"Auf Port {Programm.Port} läuft die App in einem Container. Sie kann sich hier nicht ausweisen. Haben Sie ihn selbst gestartet, öffnen Sie im Browser {Programm.Adresse}. Sonst beenden Sie ihn und starten Sie die App noch einmal."
            : lage == Startlage.OhneNachweis
            ? $"Auf Port {Programm.Port} läuft ein Programm, das sich als diese App ausgibt, sich aber nicht ausweist. Vielleicht ist es eine alte Version. Beenden Sie es oder starten Sie das Gerät neu, und starten Sie die App noch einmal."
            : File.Exists(_grund) ? File.ReadAllText(_grund)
            : $"Einzelheiten stehen in der Datei {Path.Combine(datenordner, Protokoll.Dateiname)}."));
        return 1;
    }

    /// <summary>Gibt 0 zurück, sobald keine eigene App mehr läuft.</summary>
    public int Beenden()
    {
        if (ErsteLage() is Startlage.Frei or Startlage.FremdesProgramm or Startlage.FremderBenutzer or Startlage.Container) return 0;
        system.BeendeAndere();
        if (WarteAuf(Startlage.Frei) != Startlage.Frei) return 1;
        system.WarteAufEnde();
        return 0;
    }

    private Startlage Pruefe(Func<Startlage>? pruefe = null) => (pruefe ?? system.Pruefe)() is var lage && lage == Startlage.Temporaer && temporaer ? Startlage.EigeneApp : lage;

    /// <summary>
    /// Beendet sich die App gerade, bricht die Verbindung ab und sie sieht aus wie ein fremdes Programm. So nach jedem Update auf dem Mac,
    /// dort startet die neue App, während die alte endet. Erst wenn es dabei bleibt, ist es ein fremdes.
    /// </summary>
    private Startlage ErsteLage()
    {
        var ende = DateTime.UtcNow + (warten < Nachfragen ? warten : Nachfragen);
        while (true)
        {
            var lage = Pruefe();
            if (lage != Startlage.FremdesProgramm || DateTime.UtcNow > ende) return lage;
            Thread.Sleep(20);
        }
    }

    private Startlage WarteAuf(Startlage gewuenscht, Func<Startlage>? pruefe = null)
    {
        var ende = DateTime.UtcNow + warten;
        while (true)
        {
            var lage = Pruefe(pruefe);
            if (lage == gewuenscht || File.Exists(_grund) || DateTime.UtcNow > ende) return lage;
            Thread.Sleep(20);
        }
    }

    /// <summary>Eine Datei, die den Code als Formular an die App schickt. So steht er weder in der Adresse noch in einer Befehlszeile, die andere Benutzer sehen.</summary>
    private string Anmeldeseite()
    {
        var datei = Path.Combine(datenordner, "oeffnen.html");
        Zugang.SchreibeNurFuerMich(datei, $$"""
            <!doctype html><html lang="de-CH"><meta charset="utf-8"><title>Assessment Assistent</title>
            <style>body{background:#0B0E09;color:#EDF1E8;font:16px/1.5 sans-serif;margin:15vh auto;text-align:center}</style>
            <form method="post" action="{{Programm.Adresse}}/api/zugang"><input type="hidden" name="code" value="{{new Zugang(datenordner).Code}}">
            <noscript><button>Assessment Assistent öffnen</button></noscript></form>
            <script>document.forms[0].submit()</script></html>
            """);
        return datei;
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
