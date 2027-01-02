using System.ComponentModel;
using System.Diagnostics;
using System.Xml.Linq;

namespace AssessmentAssistent.Updates;

/// <summary>Ersetzt die App durch eine schon geprüfte Datei und startet sie neu.</summary>
public interface IInstallierer
{
    /// <summary>Lehnt ab, wenn es hier nicht geht. Läuft vor dem Download.</summary>
    void Pruefe();
    /// <summary>Danach beendet sich die App.</summary>
    void Starte(string datei, string version);
    /// <summary>Beim Start der App: Reste des letzten Updates entfernen.</summary>
    void Aufraeumen();
    /// <summary>macOS führt die App aus einem temporären, schreibgeschützten Ordner aus.</summary>
    bool Temporaer => false;
}

public sealed class KeinInstallierer(bool imContainer) : IInstallierer
{
    public void Pruefe()
    {
        if (!imContainer) throw new Abgelehnt(409, "Updates gibt es nur für Windows, Mac und Docker.");
    }
    public void Starte(string datei, string version) => throw new NotSupportedException();
    public void Aufraeumen() { }
}

/// <summary>Übergibt an Windows Installer. Er ersetzt die alte Version in einem Zug und startet die App wieder, siehe installer/windows/Package.wxs.</summary>
public sealed class Windowsinstallierer : IInstallierer
{
    public void Pruefe() { }
    public void Starte(string datei, string version) => Process.Start(
        Path.Combine(Environment.SystemDirectory, "msiexec.exe"),
        ["/i", datei, "/qb", "NEUSTART=1", "/l*v", Path.Combine(Path.GetDirectoryName(datei)!, "setup.log")]).Dispose();
    public void Aufraeumen() { }
}

/// <summary>Tauscht die App im Ordner aus, in dem sie liegt. Die alte bleibt daneben, bis die neue läuft.</summary>
public sealed class Macinstallierer(string programmordner) : IInstallierer
{
    private const string Kennung = "ch.flexunite.assessment-assistent", Rest = ".assessment-assistent-";

    /// <summary>Der Ordner «…/Assessment Assistent.app», oder null beim Entwickeln.</summary>
    private readonly DirectoryInfo? _app = new DirectoryInfo(programmordner.TrimEnd('/')) is { Name: "MacOS", Parent: { Name: "Contents", Parent: { Extension: ".app" } app } } ? app : null;

    /// <summary>Solange die App die Markierung «aus dem Internet geladen» trägt, startet macOS sie aus einem eigenen Ordner («App Translocation»), auch aus «Programme».</summary>
    public static bool ImTemporaerenOrdner(string programmordner) => programmordner.Contains("/AppTranslocation/", StringComparison.Ordinal);

    public bool Temporaer => ImTemporaerenOrdner(programmordner);

    public void Pruefe()
    {
        if (_app is null) throw new Abgelehnt(409, "Updates gibt es nur für die installierte App.");
        if (Temporaer) throw new Abgelehnt(409, "macOS führt die App aus einem temporären Ordner aus. Die Anleitung dazu steht in den Einstellungen unter «Updates».");
        var probe = Path.Combine(_app.Parent!.FullName, Rest + "probe");
        try
        {
            Directory.CreateDirectory(probe);
            Directory.Delete(probe);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new Abgelehnt(409, "Bitte die App zuerst in den Ordner «Programme» verschieben.");
        }
    }

    public void Starte(string datei, string version)
    {
        var tausch = Path.Combine(_app!.Parent!.FullName, Rest + Guid.NewGuid().ToString("N"));
        var (neu, alt) = (Path.Combine(tausch, "neu"), Path.Combine(tausch, "alt.app"));
        Directory.CreateDirectory(neu);
        try
        {
            Rufe("/usr/bin/ditto", "-x", "-k", datei, neu);
            var app = Directory.GetDirectories(neu, "*.app").Single();
            var angaben = XDocument.Load(Path.Combine(app, "Contents", "Info.plist")).Descendants("string").Select(e => e.Value).ToHashSet();
            if (!angaben.Contains(Kennung) || !angaben.Contains(version)) throw new IOException("Unerwarteter Inhalt");

            Directory.Move(_app.FullName, alt);
            try
            {
                Directory.Move(app, _app.FullName);
                // Die neue App beendet die alte selbst, siehe Starter.
                Rufe("/usr/bin/open", "-n", _app.FullName);
            }
            catch
            {
                if (Directory.Exists(_app.FullName)) Directory.Move(_app.FullName, Path.Combine(tausch, "gescheitert.app"));
                Directory.Move(alt, _app.FullName);
                throw;
            }
        }
        catch
        {
            // Liess sich die alte App nicht zurückschieben, ist sie hier die einzige
            if (!Directory.Exists(alt)) Directory.Delete(tausch, recursive: true);
            throw;
        }
    }

    public void Aufraeumen()
    {
        if (_app is null) return;
        try
        {
            foreach (var rest in _app.Parent!.GetDirectories(Rest + "*")) rest.Delete(recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // Beim nächsten Start noch einmal
    }

    private static void Rufe(string programm, params string[] argumente)
    {
        using var p = Process.Start(programm, argumente);
        p.WaitForExit();
        if (p.ExitCode != 0) throw new Win32Exception($"{Path.GetFileName(programm)} endet mit {p.ExitCode}");
    }
}
