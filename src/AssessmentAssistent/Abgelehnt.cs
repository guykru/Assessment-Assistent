namespace AssessmentAssistent;

/// <summary>Eine Eingabe, die nicht geht. Die Meldung ist für den Berater bestimmt, der Status für die Schnittstelle.</summary>
public sealed class Abgelehnt(int status, string meldung) : Exception(meldung)
{
    public int Status { get; } = status;
}
