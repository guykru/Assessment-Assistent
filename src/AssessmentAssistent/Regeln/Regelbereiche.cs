namespace AssessmentAssistent.Regeln;

/// <summary>Welche Bereiche der Sammler lesen muss, damit eine Regel etwas sagen kann. Die Kontrolle nach dem Beheben liest nur sie.</summary>
public static class Regelbereiche
{
    private const string Version = "version", TeamsUndEdge = "teams-edge", Defender = "defender";

    /// <summary>Hier steht, was die Regel prüft. Ist es neu gelesen, zählt die Kontrolle.</summary>
    public static IReadOnlyList<string> Eigene(Regel regel) => regel.Ereignis is not null ? [Ereignisse.Bereich]
        : regel.Programm is { } p ? [p.Produktname.Contains("Teams", StringComparison.OrdinalIgnoreCase) ? TeamsUndEdge : Version]
        : [.. (regel.Pruefung?.Pfade ?? []).SelectMany(Quellen).Distinct()];

    /// <summary>Dazu, wovon die Regel abhängt. Ob ein Ereignis harmlos ist, hängt zum Teil von der Version von Windows ab.</summary>
    public static IReadOnlyList<string> Alle(Regel regel) =>
        [.. Eigene(regel).Concat(regel.Ereignis is null ? [] : [Version]).Concat(regel.NurWenn.SelectMany(b => b.Pfade).SelectMany(Quellen)).Distinct()];

    /// <summary>Der Sammler kennt nur seine eigenen Bereiche. Einige rechnet erst die App daraus.</summary>
    private static string[] Quellen(string pfad) => pfad.Split('/')[0] switch
    {
        Schutzregeln.Bereich or Gefahrenstufen.Bereich => [Defender],
        Mandant.Bereich when pfad.StartsWith(Mandant.PfadGeheimnisse, StringComparison.Ordinal) || pfad.StartsWith(Mandant.PfadZertifikate, StringComparison.Ordinal) => [Mandant.Anwendungen],
        Mandant.Bereich => [Mandant.Einstellungen, Mandant.Rollen],
        var bereich => [bereich],
    };
}
