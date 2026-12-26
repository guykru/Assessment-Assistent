namespace AssessmentAssistent.Auswertungen;

/// <summary>Erfahrungswerte fleXunite, in den Einstellungen änderbar.</summary>
public sealed record Grenzwerte(int SupportTage = 365, int ZertifikatTage = 90, int AnmeldungSekunden = 60, int AuslastungProzent = 85);

public enum Frist { Abgelaufen, Bald, Spaeter }

internal static class Fristen
{
    /// <summary>Am letzten Tag gilt noch «bald».</summary>
    public static (Frist Frist, int Tage) Bis(this DateOnly ende, DateOnly stichtag, int vorwarnung)
    {
        var tage = ende.DayNumber - stichtag.DayNumber;
        return (tage < 0 ? Frist.Abgelaufen : tage <= vorwarnung ? Frist.Bald : Frist.Spaeter, tage);
    }
}
