using System.Text.Json;
using System.Text.Json.Nodes;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Regeln;

public sealed record Laufwerkszeile(string System, string Laufwerk, long GroesseMB, long FreiMB, int FreiProzent);

/// <param name="Sekunden">Negativ: Die Uhr geht nach.</param>
public sealed record Uhrzeile(string System, int Sekunden);

/// <param name="Von">Ältester Zeitpunkt des Lesens.</param>
/// <param name="Laufwerke">Nur bei Regeln zum freien Platz.</param>
/// <param name="Uhren">Nur bei der Regel zur Uhrzeit.</param>
public sealed record Zustandsbild(DateTime? Von, DateTime? Bis, IReadOnlyList<Laufwerkszeile> Laufwerke, IReadOnlyList<Uhrzeile> Uhren);

/// <summary>
/// Rechnet aus dem gelesenen Zustand die Zahlen, die Regeln vergleichen: Prozent statt Megabyte, Sekunden ohne Vorzeichen.
/// Gerundet wird immer zur auffälligen Seite, damit Runden keinen Befund versteckt.
/// </summary>
public static class Zustand
{
    public const string Bereich = "zustand";
    internal const string PfadSystem = "zustand/System/FreiProzent", PfadAndere = "zustand/Andere/FreiProzent", PfadUhr = "zustand/Uhr/Betrag", PfadAuslagerung = "zustand/Auslagerungsdatei/HoechstProzent";
    private const long HoechstensMB = 1L << 40; // Mehr gibt es nicht. Hält die Rechnung im Zahlenbereich.

    public static SystemDaten Ergaenze(SystemDaten s)
    {
        if (s.Bereich(Bereich) is not { ValueKind: JsonValueKind.Object } gelesen) return s;
        var stand = s.Bereiche[Bereich];
        var daten = JsonNode.Parse(gelesen.GetRawText())!.AsObject();
        bool Verborgen(string feld) => s.Verborgen(Bereich, feld);
        JsonObject Offen(string feld, string sonst) => new() { ["Offen"] = Verborgen(feld) ? Pruefer.NichtLesbar(stand, [feld]) : sonst };

        var (alle, laufwerke) = (gelesen.Feld("Laufwerke").Liste().Count(), Laufwerke(s));
        var system = laufwerke.FirstOrDefault(IstSystem(s));
        var andere = laufwerke.Where(l => l != system).ToArray();
        JsonNode Unklar() => Offen("Laufwerke", "Freier Platz ist nicht lesbar");
        daten["System"] = new JsonObject { ["FreiProzent"] = system is null ? Unklar() : system.FreiProzent };
        var vollstaendig = !Verborgen("Laufwerke") && laufwerke.Count > 0 && laufwerke.Count == alle;
        daten["Andere"] = new JsonObject
        {
            ["Anzahl"] = vollstaendig ? andere.Length : Unklar(),
            ["FreiProzent"] = !vollstaendig ? Unklar() : andere.Length > 0 ? andere.Min(l => l.FreiProzent) : null,
        };
        if (Sekunden(s) is { } sekunden) daten["Uhr"] = new JsonObject { ["AbweichungSekunden"] = sekunden, ["Betrag"] = Math.Abs((long)sekunden) };

        var dateien = Verborgen("Auslagerung") || gelesen.Feld("Auslagerung") is null ? null : Auslagerung(gelesen);
        daten["Auslagerungsdatei"] = new JsonObject
        {
            ["Fest"] = dateien is null ? Offen("Auslagerung", "Auslagerungsdatei ist nicht lesbar") : dateien.Length > 0 && dateien.All(d => d.Fest),
            ["HoechstProzent"] = dateien is { Length: > 0 } ? dateien.Max(d => d.Prozent) : null,
        };
        return s with { Daten = new Dictionary<string, JsonElement>(s.Daten) { [Bereich] = JsonSerializer.SerializeToElement(daten) } };
    }

    /// <summary>Was die Oberfläche zu einer Regel zeigt. Leer bei anderen Regeln und wenn kein System den Zustand kennt.</summary>
    public static Zustandsbild? Bild(Regel regel, IReadOnlyList<SystemDaten> systeme)
    {
        if (regel.Bereich != Bereich) return null;
        SystemDaten[] mit = [.. systeme.Where(s => s.Bereich(Bereich) is not null)];
        if (mit.Length == 0) return null;
        var pfad = regel.Pruefung!.Pfade[0];
        var (von, bis) = Zeitraum(mit);
        return new(von, bis,
            pfad is not (PfadSystem or PfadAndere) ? [] : [.. mit.SelectMany(s => Laufwerke(s).Where(l => IstSystem(s)(l) == (pfad == PfadSystem)))],
            pfad != PfadUhr ? [] : [.. mit.Select(s => (s.System, Sekunden: Sekunden(s))).Where(u => u.Sekunden is not null).Select(u => new Uhrzeile(u.System, u.Sekunden!.Value))]);
    }

    internal static (DateTime? Von, DateTime? Bis) Zeitraum(IEnumerable<SystemDaten> systeme)
    {
        DateTime[] zeiten = [.. systeme.Select(s => s.Bereich(Bereich) is { } z ? Ereignisse.Zeit(z, "GelesenAm") : null).OfType<DateTime>()];
        return zeiten.Length == 0 ? (null, null) : (zeiten.Min(), zeiten.Max());
    }

    /// <summary>Auf ganze GB gerundet: Windows meldet je nach Gerät etwas weniger, als eingebaut ist.</summary>
    internal static int? ArbeitsspeicherGB(SystemDaten s) => !s.Verborgen(Bereich, "ArbeitsspeicherMB") && Megabyte(s.Bereich(Bereich).Feld("ArbeitsspeicherMB")) is { } mb and > 0 ? (int)Math.Max(1, (mb + 512) / 1024) : null;

    private static Func<Laufwerkszeile, bool> IstSystem(SystemDaten s)
    {
        var buchstabe = s.Bereich(Bereich).Feld("Systemlaufwerk").Text();
        return l => l.Laufwerk.Equals(buchstabe, StringComparison.OrdinalIgnoreCase);
    }

    private static List<Laufwerkszeile> Laufwerke(SystemDaten s)
    {
        var zeilen = new List<Laufwerkszeile>();
        foreach (var l in s.Bereich(Bereich).Feld("Laufwerke").Liste())
            if (l.Feld("Buchstabe") is { ValueKind: JsonValueKind.String } b && b.GetString() is { Length: > 0 } name && Megabyte(l.Feld("GroesseMB")) is { } groesse and > 0 && Megabyte(l.Feld("FreiMB")) is { } frei && frei <= groesse)
                zeilen.Add(new(s.System, name, groesse, frei, (int)(frei * 100 / groesse)));
        return zeilen;
    }

    private static int? Sekunden(SystemDaten s) => !s.Verborgen(Bereich, "Uhr") && s.Bereich(Bereich).Feld("Uhr").Feld("AbweichungSekunden") is { ValueKind: JsonValueKind.Number } z && z.TryGetInt32(out var n) ? n : null;

    /// <summary>Leer, wenn eine Datei keine brauchbaren Zahlen hat: Dann gilt keine als geprüft.</summary>
    private static (bool Fest, int Prozent)[]? Auslagerung(JsonElement daten)
    {
        var dateien = new List<(bool, int)>();
        foreach (var d in daten.Feld("Auslagerung").Liste())
        {
            if (d.Feld("Fest") is not { ValueKind: JsonValueKind.True or JsonValueKind.False } fest || Megabyte(d.Feld("GroesseMB")) is not ({ } groesse and > 0) || Megabyte(d.Feld("HoechstMB")) is not { } hoechst) return null;
            dateien.Add((fest.GetBoolean(), (int)Math.Min(100, (hoechst * 100 + groesse - 1) / groesse)));
        }
        return [.. dateien];
    }

    private static long? Megabyte(JsonElement? e) => e is { ValueKind: JsonValueKind.Number } z && z.TryGetInt64(out var n) && n is >= 0 and <= HoechstensMB ? n : null;
}
