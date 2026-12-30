namespace AssessmentAssistent.Auswertungen;

/// <summary>Erfahrungswerte fleXunite, in den Einstellungen änderbar.</summary>
/// <param name="LueckenTage">So lange muss eine Korrektur bekannt sein, bis ihr Fehlen ein Befund ist.</param>
/// <param name="ListeTage">Ab diesem Alter weist die App auf eine alte Sicherheitsliste hin.</param>
public sealed record Grenzwerte(int SupportTage = 365, int ZertifikatTage = 90, int AnmeldungSekunden = 60, int AuslastungProzent = 85, int LueckenTage = 14, int ListeTage = 7);

public enum Frist { Abgelaufen, Bald, Spaeter }

internal static class Fristen
{
    /// <summary>Am letzten Tag gilt noch «bald».</summary>
    public static (Frist Frist, int Tage) Bis(this DateOnly ende, DateOnly stichtag, int vorwarnung)
    {
        var tage = ende.DayNumber - stichtag.DayNumber;
        return (tage < 0 ? Frist.Abgelaufen : tage <= vorwarnung ? Frist.Bald : Frist.Spaeter, tage);
    }

    /// <param name="ungefaehr">Der Hersteller nennt nur den Monat.</param>
    public static string Text(int tage, bool ungefaehr)
    {
        if (tage < 0) return "abgelaufen";
        if (tage <= 365 && !ungefaehr) return tage == 0 ? "läuft heute ab" : tage == 1 ? "noch 1 Tag" : $"noch {tage} Tage";
        var monate = Math.Max(1, (int)Math.Round(tage / 30.44));
        var (jahre, rest) = (monate / 12, monate % 12);
        var teile = new[] { jahre == 0 ? "" : jahre == 1 ? "1 Jahr" : $"{jahre} Jahre", rest == 0 ? "" : rest == 1 ? "1 Monat" : $"{rest} Monate" }.Where(t => t.Length > 0);
        return $"noch {(ungefaehr ? "rund " : "")}{string.Join(' ', teile)}";
    }
}
