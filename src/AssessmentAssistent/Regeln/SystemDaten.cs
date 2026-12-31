using System.Text.Json;

namespace AssessmentAssistent.Regeln;

/// <summary>Wie gut ein Bereich gelesen wurde: «gelesen», «teilweise» oder «nicht gelesen».</summary>
/// <param name="NichtLesbar">Einstellungen, die der Sammler nicht sehen durfte, als Pfad innerhalb des Bereichs.</param>
public sealed record Bereichsstand(string Status, string Grund, IReadOnlyList<string> NichtLesbar)
{
    public const string Gelesen = "gelesen", Teilweise = "teilweise", NichtGelesen = "nicht gelesen";
}

/// <summary>Alles, was der Sammler auf einem System gelesen hat. Schlüssel ist jeweils der Bereich, zum Beispiel «defender».</summary>
/// <param name="Modus">Die Rolle des Systems: «Worker», «Server», «Verwaltungsserver» oder «EntraId».</param>
public sealed record SystemDaten(string System, string Modus,
    IReadOnlyDictionary<string, Bereichsstand> Bereiche, IReadOnlyDictionary<string, JsonElement> Daten)
{
    /// <summary>Wann der Sammler gelesen hat. Als Text sortierbar.</summary>
    public string Beginn { get; init; } = "";

    /// <summary>Wann das ZIP in die Akte kam, nach der Uhr der App.</summary>
    public DateTime Importiert { get; init; }
}
