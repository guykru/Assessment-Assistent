using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests.Erfunden;

/// <summary>Baut erfundene Daten eines Workers. «Daten» ist JSON mit einem Eintrag pro Bereich.</summary>
internal static class Umgebungsmuster
{
    public static SystemDaten Worker(string name, string daten, params (string Bereich, Bereichsstand Stand)[] staende)
    {
        var d = JsonDocument.Parse(daten).RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
        var b = d.Keys.ToDictionary(k => k, _ => new Bereichsstand(Bereichsstand.Gelesen, "", []));
        foreach (var (bereich, stand) in staende) b[bereich] = stand;
        return new(name, "Worker", b, d);
    }

    public static SystemDaten Server(string name, string daten, params (string Bereich, Bereichsstand Stand)[] staende) => Worker(name, daten, staende) with { Modus = "Server" };

    public static Bereichsstand Teilweise(string grund, params string[] nichtLesbar) => new(Bereichsstand.Teilweise, grund, nichtLesbar);
    public static Bereichsstand NichtGelesen(string grund) => new(Bereichsstand.NichtGelesen, grund, []);

    public static string Version(string build = "10.0.20348.2849", string art = "Server", string name = "Windows Server 2022 Standard", string anzeige = "21H2", string office = "{}", string programme = "", string mehr = "") => $$"""
        { "version": { "Windows": { "ProductName": "{{name}}", "DisplayVersion": "{{anzeige}}", "Build": "{{build}}", "InstallationType": "{{art}}" }, "Office": {{office}}, "Programme": [{{programme}}] {{mehr}} } }
        """;

    public static string Programm(string name, string version, bool bit32 = false) =>
        JsonSerializer.Serialize(new { Name = name, Version = version, Hersteller = "Beispiel", Bit32 = bit32 });
}
