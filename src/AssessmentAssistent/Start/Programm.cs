namespace AssessmentAssistent.Start;

/// <summary>Wer die App ist und wo sie antwortet.</summary>
public static class Programm
{
    public const string Kennung = "assessment-assistent";
    public const int Port = 5090;
    public static string Adresse => $"http://127.0.0.1:{Port}";

    /// <summary>Hier liegen Seiten, Regeln und Demo-Daten.</summary>
    public static string Ordner { get; } = FindeOrdner(AppContext.BaseDirectory);
    public static string Version { get; } = typeof(Programm).Assembly.GetName().Version!.ToString(3);

    /// <summary>Neben dem Programm. In der Mac-App unter «Resources»: Neben dem Programm verlangt macOS für jede Datei eine Signatur.</summary>
    internal static string FindeOrdner(string programmordner)
    {
        var ressourcen = Path.GetFullPath(Path.Combine(programmordner, "..", "Resources"));
        return Directory.Exists(Path.Combine(ressourcen, "wwwroot")) ? ressourcen : programmordner;
    }
}
