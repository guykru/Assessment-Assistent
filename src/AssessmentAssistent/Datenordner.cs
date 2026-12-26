namespace AssessmentAssistent;

/// <summary>Ordner für Akten und Einstellungen, im Profil des angemeldeten Benutzers.</summary>
public static class Datenordner
{
    public static string Standard() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "AssessmentAssistent");

    /// <summary>Legt den Ordner an, auf dem Mac nur für den eigenen Benutzer. Rechte eines bestehenden Ordners bleiben.</summary>
    public static void Anlegen(string ordner)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(ordner);
        else Directory.CreateDirectory(ordner, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
