namespace AssessmentAssistent.Akten;

/// <summary>Die zwei Zustimmungen des Kunden. Sie werden zusammen bestätigt, gelten aber jede für sich und haben je ihr Datum.</summary>
public sealed class KiZustimmungen(Datenbank db)
{
    /// <param name="hinweis">Unbekannte Ereignisse erklären: Quelle und ID gehen an den KI-Dienst.</param>
    /// <param name="analyse">Befunde analysieren: Angaben zu Ereignissen gehen ohne Namen an den KI-Dienst.</param>
    public void Setze(long akteId, bool hinweis, bool analyse) => db.Schreiben(v =>
    {
        var akte = Aktenablage.Hole(v, akteId);
        if (akte.Stand == Aktenstand.Abgeschlossen && (hinweis && !akte.KiErlaubt || analyse && !akte.KiAnalyseErlaubt)) throw new Abgelehnt(409, "Die Akte ist abgeschlossen.");
        // Was gleich bleibt, behält sein Datum
        if (hinweis != akte.KiErlaubt) v.Fuehre("UPDATE akte SET ki_erlaubt=$1, ki_erlaubt_am=$2 WHERE id=$3", hinweis ? 1 : 0, Datum(hinweis), akteId);
        if (analyse != akte.KiAnalyseErlaubt) v.Fuehre("UPDATE akte SET ki_analyse_erlaubt=$1, ki_analyse_erlaubt_am=$2 WHERE id=$3", analyse ? 1 : 0, Datum(analyse), akteId);
        return 0;
    });

    private static string? Datum(bool erteilt) => erteilt ? DateTime.UtcNow.AlsText() : null;
}
