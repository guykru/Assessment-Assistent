using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AssessmentAssistent.Updates;

/// <summary>Verwahrt den Leseschlüssel für GitHub. Er verlässt die Ablage nur für die Anfrage an GitHub, nie in Richtung Oberfläche.</summary>
public interface ISchluesselablage
{
    /// <summary>Im Container kommt der Schlüssel von aussen.</summary>
    bool Aenderbar { get; }
    bool Vorhanden { get; }
    string? Lesen();
    void Speichern(string schluessel);
    void Entfernen();
}

public static partial class Schluesselablage
{
    /// <summary>Nur diese Zeichen kommen in Schlüsseln von GitHub vor. Der Schlüsselbund bekommt den Wert als Teil einer Befehlszeile, deshalb ist das zwingend.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9_]{20,255}\z")]
    private static partial Regex Muster();

    public static string Geprueft(string? eingabe) => eingabe?.Trim() is { } s && Muster().IsMatch(s)
        ? s : throw new Abgelehnt(400, "Das ist kein Leseschlüssel von GitHub. Er beginnt mit «github_pat_» und enthält keine Leerzeichen.");

    public static bool Gueltig(string s) => Muster().IsMatch(s);

    public static Abgelehnt NichtLesbar() => new(409, "Der gespeicherte Schlüssel ist nicht lesbar. Bitte neu eintragen.");
}

/// <summary>Eine Datei, die nur gelesen wird. Im Container ist es das Secret aus docker-compose.yml.</summary>
public sealed class Dateiablage(string datei) : ISchluesselablage
{
    public bool Aenderbar => false;
    public bool Vorhanden => File.Exists(datei);

    public string? Lesen()
    {
        if (!Vorhanden) return null;
        try
        {
            if (File.ReadAllText(datei).Trim() is var s && Schluesselablage.Gueltig(s)) return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        throw new Abgelehnt(409, "Die Datei mit dem Leseschlüssel ist nicht lesbar oder enthält keinen Schlüssel.");
    }

    public void Speichern(string schluessel) => throw new NotSupportedException();
    public void Entfernen() => throw new NotSupportedException();
}

/// <summary>Verschlüsselt mit dem Datenschutz von Windows (DPAPI): Nur dieses Benutzerkonto auf diesem Gerät kann die Datei lesen.</summary>
[SupportedOSPlatform("windows")]
public sealed class Windowsablage(string datenordner) : ISchluesselablage
{
    private readonly string _datei = Path.Combine(datenordner, "github.schluessel");

    public bool Aenderbar => true;
    public bool Vorhanden => File.Exists(_datei);

    public string? Lesen()
    {
        if (!Vorhanden) return null;
        try { return Encoding.ASCII.GetString(ProtectedData.Unprotect(File.ReadAllBytes(_datei), null, DataProtectionScope.CurrentUser)); }
        catch (Exception e) when (e is CryptographicException or IOException or UnauthorizedAccessException) { throw Schluesselablage.NichtLesbar(); }
    }

    public void Speichern(string schluessel) =>
        File.WriteAllBytes(_datei, ProtectedData.Protect(Encoding.ASCII.GetBytes(schluessel), null, DataProtectionScope.CurrentUser));

    public void Entfernen() => File.Delete(_datei);
}

/// <summary>Der Schlüsselbund des Mac, über das mitgelieferte Programm «security».</summary>
public sealed class Schluesselbund(string dienst) : ISchluesselablage
{
    private const string Konto = "github";

    public bool Aenderbar => true;
    public bool Vorhanden => Security(null, "find-generic-password", "-s", dienst, "-a", Konto).Code == 0;

    public string? Lesen()
    {
        if (!Vorhanden) return null;
        var (code, aus) = Security(null, "find-generic-password", "-s", dienst, "-a", Konto, "-w");
        return code == 0 && Schluesselablage.Gueltig(aus.Trim()) ? aus.Trim() : throw Schluesselablage.NichtLesbar();
    }

    public void Speichern(string schluessel)
    {
        // Über die Eingabe statt als Argument: Argumente sieht jedes Programm in der Prozessliste.
        Security($"add-generic-password -U -s {dienst} -a {Konto} -w {Schluesselablage.Geprueft(schluessel)}\n", "-i");
        if (Lesen() != schluessel) throw new Abgelehnt(409, "Der Schlüsselbund hat den Schlüssel nicht angenommen.");
    }

    public void Entfernen() => Security(null, "delete-generic-password", "-s", dienst, "-a", Konto);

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
