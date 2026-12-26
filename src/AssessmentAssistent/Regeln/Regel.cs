namespace AssessmentAssistent.Regeln;

public enum Schwere { Hoch, Mittel, Tief }

public enum Vergleich { Gleich, Mindestens, Hoechstens, Enthaelt, Fehlt, Anzahl }

/// <summary>Was geprüft wird. Von mehreren Pfaden zählt der erste, der in den Daten vorhanden ist.</summary>
public sealed record Bedingung(IReadOnlyList<string> Pfade, Vergleich Vergleich, IReadOnlyList<string> Sollwerte);

/// <param name="NurWenn">Trifft diese Bedingung nicht zu, ist die Regel «nicht anwendbar».</param>
/// <param name="Standardwert">Wert, der laut Hersteller gilt, wenn die Einstellung nicht gesetzt ist.</param>
/// <param name="Erfahrungswert">Der Sollwert stammt von fleXunite, nicht vom Hersteller.</param>
public sealed record Regel(string Id, string Titel, string Bereich, string GiltFuer, Bedingung Pruefung, Bedingung? NurWenn,
    string? Standardwert, Schwere Schwere, string Begruendung, string Massnahme, string Quelle, DateOnly GeprueftAm, bool Erfahrungswert);

public sealed record Regelfehler(string Datei, string Grund);

public sealed record Regelsatz(string Stand, IReadOnlyList<Regel> Regeln, IReadOnlyList<Regelfehler> Fehler);
