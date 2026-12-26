using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Ki;

/// <param name="Modell">Welches Modell geantwortet hat, zum Anzeigen.</param>
public sealed record KiAntwort(string Ursache, string Empfehlung, string Modell);

/// <summary>Einzige Stelle, die einen KI-Dienst fragt. Mehr als Quelle und ID eines Ereignisses nimmt sie nicht entgegen.</summary>
public interface IKiDienst
{
    Task<KiAntwort> Frage(EreignisId ereignis, CancellationToken ct);
}
