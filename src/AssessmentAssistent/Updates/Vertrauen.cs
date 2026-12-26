namespace AssessmentAssistent.Updates;

/// <summary>
/// Öffentliche Schlüssel, denen Updates vertrauen. Der private Teil ist nur das Geheimnis UPDATE_SIGNING_KEY bei GitHub, siehe docs/UPDATES.md.
/// Ohne Eintrag sind Updates abgeschaltet.
/// </summary>
public static class Vertrauen
{
    public static readonly IReadOnlyList<string> Eingebaut = [];
}
