namespace AssessmentAssistent.Start;

/// <summary>Wer die App ist und wo sie antwortet.</summary>
public static class Programm
{
    public const string Kennung = "assessment-assistent";
    public const int Port = 5090;
    public static string Adresse => $"http://127.0.0.1:{Port}";
    public static string Version { get; } = typeof(Programm).Assembly.GetName().Version!.ToString(3);
}
