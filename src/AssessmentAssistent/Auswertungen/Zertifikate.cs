using System.Globalization;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

public sealed record Zertifikatzeile(string Name, string Herausgeber, string Zweck, bool SelbstSigniert, IReadOnlyList<string> Worker, DateOnly GueltigBis, Frist Frist, int Tage)
{
    public string Stand => Fristen.Text(Tage, ungefaehr: false);
}

public static class Zertifikate
{
    private static readonly Dictionary<string, string> Zwecke = new()
    {
        ["1.3.6.1.5.5.7.3.1"] = "Serverauthentifizierung",
        ["1.3.6.1.5.5.7.3.2"] = "Clientauthentifizierung",
        ["1.3.6.1.5.5.7.3.3"] = "Codesignatur",
        ["1.3.6.1.5.5.7.3.4"] = "E-Mail",
        ["1.3.6.1.4.1.311.54.1.2"] = "Remotedesktop",
        ["1.3.6.1.4.1.311.20.2.2"] = "Smartcard-Anmeldung",
    };

    public static IReadOnlyList<Zertifikatzeile> Berechne(IReadOnlyList<SystemDaten> worker, Grenzwerte grenzwerte, DateOnly stichtag) =>
        [.. worker.SelectMany(w => w.Bereich("zertifikate").Feld("Zertifikate").Liste().Select(z => (Zertifikat: z, w.System)))
            .Select(x => (Bis: Datum(x.Zertifikat.Text("GueltigBis")), Name: x.Zertifikat.Text("Name"), Herausgeber: x.Zertifikat.Text("Herausgeber"),
                Zweck: Zweck([.. x.Zertifikat.Feld("Zwecke").Texte()]), Selbst: x.Zertifikat.Text("SelbstSigniert") == "true", x.System))
            .Where(x => x.Bis is not null)
            .GroupBy(x => (Bis: x.Bis!.Value, x.Name, x.Herausgeber, x.Zweck, x.Selbst))
            .Select(g =>
            {
                var (frist, tage) = g.Key.Bis.Bis(stichtag, grenzwerte.ZertifikatTage);
                return new Zertifikatzeile(g.Key.Name, g.Key.Herausgeber, g.Key.Zweck, g.Key.Selbst, [.. g.Select(x => x.System).Distinct().Order(StringComparer.Ordinal)], g.Key.Bis, frist, tage);
            }).OrderBy(z => z.Tage).ThenBy(z => z.Name, StringComparer.Ordinal)];

    internal static int OhneDatum(SystemDaten w) => w.Bereich("zertifikate").Feld("Zertifikate").Liste().Count(z => Datum(z.Text("GueltigBis")) is null);

    private static string Zweck(string[] oids) =>
        oids.Length == 0 ? "ohne Einschränkung" : string.Join(", ", oids.Select(o => Zwecke.GetValueOrDefault(o, "andere")).Distinct());

    private static DateOnly? Datum(string text) =>
        DateTime.TryParseExact(text, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? DateOnly.FromDateTime(d) : null;
}
