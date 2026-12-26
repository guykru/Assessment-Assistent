using System.Text.Json;
using System.Text.RegularExpressions;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Auswertungen;

public enum Erfuellung { Erfuellt, Fehlt, NichtPruefbar }

/// <param name="Worker">Die Worker, für die der Stand gilt. Fehlt etwas auf einem, zählt nur das.</param>
public sealed record Voraussetzung(string Text, Erfuellung Stand, IReadOnlyList<string> Worker, string Grund)
{
    public string Anzeige => Stand switch
    {
        Erfuellung.Erfuellt => "erfüllt",
        Erfuellung.Fehlt => $"fehlt auf {Worker.Count}",
        _ => $"nicht prüfbar, {Grund}",
    };
}

/// <summary>Angabe, keine Voraussetzung: Microsoft verlangt die Entfernung des klassischen Teams für die Optimierung nicht.</summary>
/// <param name="Worker">Worker, auf denen es noch installiert ist.</param>
/// <param name="NichtGelesen">Auf so vielen Workern sind die Programme nicht gelesen.</param>
public sealed record KlassischesTeams(IReadOnlyList<string> Worker, int NichtGelesen)
{
    public string Anzeige => (Worker.Count > 0 ? $"noch auf {Worker.Count}" : NichtGelesen > 0 ? "" : "nicht installiert")
        + (NichtGelesen > 0 ? $"{(Worker.Count > 0 ? ", " : "")}auf {NichtGelesen} nicht prüfbar, Programme nicht gelesen" : "");
}

/// <param name="Klassisch">Leer, wenn auf keinem Worker Teams installiert ist.</param>
public sealed record TeamsEdgeBild(IReadOnlyList<Voraussetzung> Voraussetzungen, KlassischesTeams? Klassisch, IReadOnlyList<Wert> EdgeVersionen, IReadOnlyList<Unterschied> EdgeRichtlinien);

/// <summary>Voraussetzungen für die Optimierung von Teams unter Citrix. Ob eine Sitzung optimiert lief, ist damit nicht gesagt.</summary>
public static partial class TeamsEdge
{
    public const string Quelle = "https://learn.microsoft.com/en-us/microsoftteams/vdi-2";
    public const string QuelleKlassisch = "https://learn.microsoft.com/en-us/microsoftteams/teams-classic-client-end-of-availability";
    public static readonly DateOnly GeprueftAm = new(2026, 12, 26);
    private static readonly Version AbTeams = new(24295, 605, 3225, 8804), AbCu3 = new(2203, 0, 3000), AbCr = new(2305, 0), AbKanaele = new(2603, 0);

    public static TeamsEdgeBild Berechne(IReadOnlyList<SystemDaten> worker)
    {
        SystemDaten[] alle = [.. worker.Where(w => w.Bereich("version") is not null || w.Bereich("teams-edge") is not null)];
        var teams = alle.ToDictionary(w => w, w => w.Bereich("teams-edge").Feld("Teams") is { } t ? Versionen([.. ((JsonElement?)t).Texte()]) : null);
        var programme = alle.ToDictionary(w => w, w => w.Bereich("version").Feld("Programme") is { } p ? ((JsonElement?)p).Liste().Select(e => (Name: e.Text("Name"), Version: e.Text("Version"))).ToArray() : null);
        var vda = alle.ToDictionary(w => w, w => programme[w]?.Where(p => Vda().IsMatch(p.Name)).Select(p => AlsVersion(p.Version)).OfType<Version>().Max());
        bool? Klassisch(SystemDaten w) => programme[w]?.Any(p => p.Name.Equals("Teams Machine-Wide Installer", StringComparison.OrdinalIgnoreCase));

        List<Voraussetzung> punkte = [];
        KlassischesTeams? klassisch = null;
        if (alle.Length > 0 && alle.All(w => teams[w] is { Length: 0 } && Klassisch(w) == false))
            punkte.Add(new("Neues Teams", Erfuellung.NichtPruefbar, [], "auf keinem Worker installiert"));
        else if (alle.Length > 0)
        {
            punkte.Add(Punkt("Neues Teams ab 24295.605", "Teams nicht gelesen", w => teams[w]?.Any(v => v >= AbTeams)));
            punkte.Add(Punkt("VDA ab 2203 LTSR CU3 oder 2305", "VDA nicht erkannt", w => vda[w] is { } v ? v >= AbCr || (v.Major == 2203 && v >= AbCu3) : null));
            // Davor braucht es eine Richtlinie von Citrix. Ihr Ort in der Registry ist nicht belegt.
            punkte.Add(Punkt("Kanäle für Teams erlaubt", "Richtlinie nicht gelesen", w => vda[w] >= AbKanaele ? true : null));
            klassisch = new([.. alle.Where(w => Klassisch(w) == true).Select(w => w.System).Order(StringComparer.Ordinal)], alle.Count(w => Klassisch(w) is null));
        }

        var edge = alle.SelectMany(w => (programme[w] ?? []).Where(p => p.Name.Equals("Microsoft Edge", StringComparison.OrdinalIgnoreCase) && p.Version.Length > 0).Select(p => (p.Version.Split('.')[0], w.System))).Gruppiert();
        SystemDaten[] mitRichtlinien = [.. alle.Where(w => w.Bereich("teams-edge").Feld("EdgeRichtlinien") is not null)];
        return new(punkte, klassisch, edge, mitRichtlinien.Length == 0 ? [] : [.. new[] { "StartupBoostEnabled", "BackgroundModeEnabled" }.Select(name =>
        {
            var werte = mitRichtlinien.Select(w => (w.Bereich("teams-edge").Feld("EdgeRichtlinien").Feld(name).Text() switch { "" => "nicht gesetzt", "0" => "aus", "1" => "ein", var t => t }, w.System)).Gruppiert();
            return new Unterschied(name, werte[0], [.. werte.Skip(1)]);
        })]);

        Voraussetzung Punkt(string text, string grund, Func<SystemDaten, bool?> erfuellt)
        {
            var staende = alle.Select(w => (w.System, Stand: erfuellt(w))).ToArray();
            string[] Mit(bool? stand) => [.. staende.Where(s => s.Stand == stand).Select(s => s.System).Order(StringComparer.Ordinal)];
            if (Mit(false) is { Length: > 0 } fehlt) return new(text, Erfuellung.Fehlt, fehlt, Mit(null).Length > 0 ? $"auf {Mit(null).Length} nicht prüfbar, {grund}" : "");
            return Mit(null) is { Length: > 0 } offen ? new(text, Erfuellung.NichtPruefbar, offen, grund) : new(text, Erfuellung.Erfuellt, Mit(true), "");
        }
    }

    /// <summary>Leer heisst: nicht installiert. Steht etwas da, das keine Version ist, gilt es als nicht gelesen.</summary>
    private static Version[]? Versionen(string[] texte)
    {
        Version[] v = [.. texte.Select(AlsVersion).OfType<Version>()];
        return v.Length == 0 && texte.Length > 0 ? null : v;
    }

    private static Version? AlsVersion(string text) => Version.TryParse(text, out var v) ? v : null;

    [GeneratedRegex("^Citrix.*Virtual Delivery Agent", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Vda();
}
