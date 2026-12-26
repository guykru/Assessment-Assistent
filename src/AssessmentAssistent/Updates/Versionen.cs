using System.Text.RegularExpressions;

namespace AssessmentAssistent.Updates;

/// <summary>Versionen haben immer drei Zahlen, zum Beispiel 0.2.1.</summary>
public static partial class Versionen
{
    [GeneratedRegex(@"^\d{1,5}\.\d{1,5}\.\d{1,5}\z")]
    private static partial Regex Muster();

    public static bool Gueltig(string version) => Muster().IsMatch(version);

    public static bool IstNeuer(string angeboten, string installiert) =>
        Gueltig(angeboten) && Gueltig(installiert) && Version.Parse(angeboten) > Version.Parse(installiert);
}
