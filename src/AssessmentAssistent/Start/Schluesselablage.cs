using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AssessmentAssistent.Start;

/// <summary>Verwahrt einen Schlüssel. Er verlässt die Ablage nur für die Anfrage an seinen Dienst, nie in Richtung Oberfläche.</summary>
public interface ISchluesselablage
{
    /// <summary>Im Container kommt der Schlüssel von aussen.</summary>
    bool Aenderbar { get; }
    bool Vorhanden { get; }
    string? Lesen();
    void Speichern(string schluessel);
    void Entfernen();
}

/// <summary>Jeder Dienst hat einen eigenen Schlüssel mit eigenem Ablageort.</summary>
/// <param name="Name">Heisst so in der Ablage des Systems.</param>
/// <param name="Bezeichnung">Heisst so in Meldungen.</param>
/// <param name="Muster">Der Schlüsselbund bekommt den Wert als Teil einer Befehlszeile, deshalb sind nur harmlose Zeichen erlaubt.</param>
/// <param name="Falsch">Meldung, wenn eine Eingabe nicht zum Muster passt.</param>
public sealed partial record Schluesselart(string Name, string Bezeichnung, Regex Muster, string Falsch)
{
    [GeneratedRegex(@"^[A-Za-z0-9_]{20,255}\z")]
    private static partial Regex MusterGitHub();

    [GeneratedRegex(@"^sk-ant-[A-Za-z0-9_-]{20,250}\z")]
    private static partial Regex MusterKi();

    public static readonly Schluesselart GitHub = new("github", "Leseschlüssel", MusterGitHub(),
        "Das ist kein Leseschlüssel von GitHub. Er beginnt mit «github_pat_» und enthält keine Leerzeichen.");

    public static readonly Schluesselart Ki = new("ki", "KI-Schlüssel", MusterKi(),
        "Das ist kein Schlüssel von Anthropic. Er beginnt mit «sk-ant-» und enthält keine Leerzeichen.");

    public string Geprueft(string? eingabe) => eingabe?.Trim() is { } s && Gueltig(s) ? s : throw new Abgelehnt(400, Falsch);

    public bool Gueltig(string s) => Muster.IsMatch(s);

    public static Abgelehnt NichtLesbar() => new(409, "Der gespeicherte Schlüssel ist nicht lesbar. Bitte neu eintragen.");

    /// <summary>Die Ablage dieses Systems. Unter Linux ist es das Secret des Containers.</summary>
    public ISchluesselablage Ablage(string datenordner) =>
        OperatingSystem.IsWindows() ? new Windowsablage(datenordner, this)
        : OperatingSystem.IsMacOS() ? new Schluesselbund("ch.flexunite.assessment-assistent", this)
        : new Dateiablage($"/run/secrets/{Name}_schluessel", this);
}

/// <summary>Eine Datei, die nur gelesen wird. Im Container ist es das Secret aus docker-compose.yml.</summary>
public sealed class Dateiablage(string datei, Schluesselart art) : ISchluesselablage
{
    public bool Aenderbar => false;
    public bool Vorhanden => File.Exists(datei);

    public string? Lesen()
    {
        if (!Vorhanden) return null;
        try
        {
            if (File.ReadAllText(datei).Trim() is var s && art.Gueltig(s)) return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        throw new Abgelehnt(409, $"Die Datei mit dem {art.Bezeichnung} ist nicht lesbar oder enthält keinen Schlüssel.");
    }

    public void Speichern(string schluessel) => throw new NotSupportedException();
    public void Entfernen() => throw new NotSupportedException();
}

/// <summary>Verschlüsselt mit dem Datenschutz von Windows (DPAPI): Nur dieses Benutzerkonto auf diesem Gerät kann die Datei lesen.</summary>
[SupportedOSPlatform("windows")]
public sealed class Windowsablage(string datenordner, Schluesselart art) : ISchluesselablage
{
    private readonly string _datei = Path.Combine(datenordner, art.Name + ".schluessel");

    public bool Aenderbar => true;
    public bool Vorhanden => File.Exists(_datei);

    public string? Lesen()
    {
        if (!Vorhanden) return null;
        try { return Encoding.ASCII.GetString(ProtectedData.Unprotect(File.ReadAllBytes(_datei), null, DataProtectionScope.CurrentUser)); }
        catch (Exception e) when (e is CryptographicException or IOException or UnauthorizedAccessException) { throw Schluesselart.NichtLesbar(); }
    }

    public void Speichern(string schluessel) =>
        File.WriteAllBytes(_datei, ProtectedData.Protect(Encoding.ASCII.GetBytes(schluessel), null, DataProtectionScope.CurrentUser));

    public void Entfernen() => File.Delete(_datei);
}

/// <summary>Der Schlüsselbund des Mac, über das mitgelieferte Programm «security».</summary>
public sealed class Schluesselbund(string dienst, Schluesselart art) : ISchluesselablage
{
    public bool Aenderbar => true;
    public bool Vorhanden => Security(null, "find-generic-password", "-s", dienst, "-a", art.Name).Code == 0;

    public string? Lesen()
    {
        if (!Vorhanden) return null;
        var (code, aus) = Security(null, "find-generic-password", "-s", dienst, "-a", art.Name, "-w");
        return code == 0 && art.Gueltig(aus.Trim()) ? aus.Trim() : throw Schluesselart.NichtLesbar();
    }

    public void Speichern(string schluessel)
    {
        // Über die Eingabe statt als Argument: Argumente sieht jedes Programm in der Prozessliste.
        Security($"add-generic-password -U -s {dienst} -a {art.Name} -w {art.Geprueft(schluessel)}\n", "-i");
        if (Lesen() != schluessel) throw new Abgelehnt(409, "Der Schlüsselbund hat den Schlüssel nicht angenommen.");
    }

    public void Entfernen() => Security(null, "delete-generic-password", "-s", dienst, "-a", art.Name);

    private static (int Code, string Ausgabe) Security(string? eingabe, params string[] argumente)
    {
        using var p = Process.Start(new ProcessStartInfo("/usr/bin/security", argumente)
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
        })!;
        p.ErrorDataReceived += (_, _) => { }; // Verwerfen, damit das Programm nicht auf uns wartet
        p.BeginErrorReadLine();
        if (eingabe is not null) p.StandardInput.Write(eingabe);
        p.StandardInput.Close();
        var aus = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, aus);
    }
}
