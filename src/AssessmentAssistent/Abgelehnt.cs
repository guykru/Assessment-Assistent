namespace AssessmentAssistent;

/// <summary>Eine Eingabe, die nicht geht. Die Meldung ist für den Berater bestimmt, der Status für die Schnittstelle.</summary>
/// <param name="ersetzt">Systeme, die ein Import ersetzen würde. Die Oberfläche fragt damit nach.</param>
public sealed class Abgelehnt(int status, string meldung, IReadOnlyList<string>? ersetzt = null) : Exception(meldung)
{
    public int Status { get; } = status;
    public IReadOnlyList<string>? Ersetzt { get; } = ersetzt;
}
