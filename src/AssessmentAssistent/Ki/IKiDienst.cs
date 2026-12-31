using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Ki;

/// <param name="Modell">Welches Modell geantwortet hat, zum Anzeigen.</param>
public sealed record KiAntwort(string Ursache, string Empfehlung, string Modell);

/// <param name="Angaben">Nummern der Angaben, auf die sich die KI stützt. Leer heisst ohne Beleg.</param>
public sealed record Beleg(string Text, IReadOnlyList<int> Angaben);

/// <param name="Bedeutung">Was das Ergebnis der Prüfung heisst.</param>
public sealed record Ursache(string Titel, IReadOnlyList<Beleg> Dafuer, IReadOnlyList<Beleg> Dagegen, string Pruefen, string Bedeutung);

/// <param name="Ursachen">Höchstens drei, die wahrscheinlichste zuerst. Leer, wenn die Angaben nicht reichen.</param>
/// <param name="Fehlt">Welche Angaben weiterhelfen würden.</param>
/// <param name="Zusammenfassung">Das Ergebnis in einem Satz.</param>
public sealed record Analyse(IReadOnlyList<Ursache> Ursachen, IReadOnlyList<string> Fehlt, string Zusammenfassung = "");

public sealed record Fragerunde(string Frage, string Antwort, IReadOnlyList<int> Angaben);
public sealed record Analyseantwort(Analyse Analyse, string Modell);
public sealed record Frageantwort(string Antwort, IReadOnlyList<int> Angaben, string Modell);

/// <summary>Einzige Stelle, die einen KI-Dienst fragt. Sie nimmt nur Quelle und ID eines Ereignisses entgegen, oder Angaben und Fragen, aus denen die Namen schon entfernt sind.</summary>
public interface IKiDienst
{
    Task<KiAntwort> Frage(EreignisId ereignis, CancellationToken ct);
    Task<Analyseantwort> Analysiere(IReadOnlyList<Angabe> angaben, CancellationToken ct);
    Task<Frageantwort> Frage(IReadOnlyList<Angabe> angaben, Analyse analyse, IReadOnlyList<Fragerunde> verlauf, string frage, CancellationToken ct);
}
