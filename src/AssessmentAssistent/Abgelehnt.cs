namespace AssessmentAssistent;

/// <summary>Eine Eingabe, die nicht geht. Die Meldung ist für den Berater bestimmt, der Status für die Schnittstelle.</summary>
/// <param name="ersetzt">Systeme, die ein Import ersetzen würde. Die Oberfläche fragt damit nach.</param>
/// <param name="aelter">Nur wenn das ZIP älter ist als etwas, das es ersetzen würde: der Satz dazu.</param>
public sealed class Abgelehnt(int status, string meldung, IReadOnlyList<string>? ersetzt = null, string? aelter = null) : Exception(meldung)
{
    public int Status { get; } = status;
    public IReadOnlyList<string>? Ersetzt { get; } = ersetzt;
    public string? Aelter { get; } = aelter;
}
