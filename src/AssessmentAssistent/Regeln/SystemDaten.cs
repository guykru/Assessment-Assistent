using System.Text.Json;

namespace AssessmentAssistent.Regeln;

/// <summary>Wie gut ein Bereich gelesen wurde: «gelesen», «teilweise» oder «nicht gelesen».</summary>
/// <param name="NichtLesbar">Einstellungen, die der Sammler nicht sehen durfte, als Pfad innerhalb des Bereichs.</param>
public sealed record Bereichsstand(string Status, string Grund, IReadOnlyList<string> NichtLesbar)
{
    public const string Gelesen = "gelesen", Teilweise = "teilweise", NichtGelesen = "nicht gelesen";

    /// <summary>Wann der Sammler den Bereich las, wenn eine Kontrolle ihn später neu las als den Rest des Systems.</summary>
    public string? Beginn { get; init; }

    public DateTime? Importiert { get; init; }

    /// <summary>Eine Kontrolle konnte den Bereich nicht lesen. Es gilt weiter der Wert von vorher.</summary>
    public Leseversuch? Versuch { get; init; }
}

public sealed record Leseversuch(string Beginn, DateTime Importiert, string Grund);

/// <summary>Alles, was der Sammler auf einem System gelesen hat. Schlüssel ist jeweils der Bereich, zum Beispiel «defender».</summary>
/// <param name="Modus">Die Rolle des Systems: «Worker», «Server», «Verwaltungsserver» oder «EntraId».</param>
public sealed record SystemDaten(string System, string Modus,
    IReadOnlyDictionary<string, Bereichsstand> Bereiche, IReadOnlyDictionary<string, JsonElement> Daten)
{
    /// <summary>Wann der Sammler gelesen hat. Als Text sortierbar.</summary>
    public string Beginn { get; init; } = "";

    /// <summary>Wann das ZIP in die Akte kam, nach der Uhr der App.</summary>
    public DateTime Importiert { get; init; }

    public string BeginnVon(string bereich) => Bereiche.GetValueOrDefault(bereich)?.Beginn ?? Beginn;

    public DateTime ImportiertVon(string bereich) => Bereiche.GetValueOrDefault(bereich)?.Importiert ?? Importiert;
}
