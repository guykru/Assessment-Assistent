#if DEBUG
using AssessmentAssistent.Ki;
using AssessmentAssistent.Sicherheit;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Updates;

/// <summary>
/// Für Prüfungen mit einem nachgestellten GitHub und einem nachgestellten KI-Dienst. Gibt es nur im Debug-Bau: In einer veröffentlichten App lassen sich
/// weder die Adresse noch der vertraute Schlüssel von aussen ändern.
/// </summary>
public static class Probe
{
    public static void Einrichten(IServiceCollection dienste, IConfiguration angaben, Updatequelle quelle, Func<GitHubLader, string, Listenablage> listenablage)
    {
        if (angaben["Probe:Api"] is not { Length: > 0 } api) return;
        dienste.AddSingleton(quelle with { Api = new(api), Vertraute = [angaben["Probe:Schluessel"] ?? ""] });
        dienste.AddSingleton(s => listenablage(s.GetRequiredService<GitHubLader>(), api.TrimEnd('/') + "/sicherheitsliste.json"));
        if (angaben["Probe:Ki"] is not { Length: > 0 } ki) return;
        var ablage = new ImSpeicher();
        dienste.AddKeyedSingleton<ISchluesselablage>(Schluesselart.Ki.Name, ablage);
        dienste.AddSingleton<IKiDienst>(new KiDienst(KiDienst.NeuerClient(), ablage, new(ki)));
    }

    private sealed class ImSpeicher : ISchluesselablage
    {
        private string? _wert;
        public bool Aenderbar => true;
        public bool Vorhanden => _wert is not null;
        public string? Lesen() => _wert;
        public void Speichern(string schluessel) => _wert = schluessel;
        public void Entfernen() => _wert = null;
    }
}
#endif
