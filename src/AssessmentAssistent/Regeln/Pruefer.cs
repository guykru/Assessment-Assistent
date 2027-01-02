using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AssessmentAssistent.Regeln;

public enum Status { Erfuellt, Abweichend, NichtPruefbar, NichtAnwendbar }

public sealed record Einzelergebnis(string System, Status Status, string Gelesen, string Grund, IReadOnlyList<string>? Einzelheiten = null)
{
    /// <summary>«Worker» oder «Server». Nur gesetzt, wenn eine Regel beide geprüft hat.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Rolle { get; init; }

    /// <summary>Name der Domäne oder Kennung des Mandanten, aus dem der Wert stammt. Leer bei allem anderen und bei Bewertungen von früher.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Verzeichnis { get; init; }
}

/// <summary>
/// Prüft eine Regel gegen die Daten eines Systems. Reine Logik ohne Uhr, Netz und Datenbank.
/// Im Zweifel «nicht prüfbar»: Ein falscher Befund beim Kunden ist schlimmer als eine sichtbare Lücke.
/// </summary>
public static partial class Pruefer
{
    /// <summary>So schreibt es der Sammler, siehe «Read-FSLogix» in sammler/Sammler.ps1.</summary>
    internal const string FslogixFehlt = "FSLogix nicht installiert";

    internal const string VoraussetzungOffen = "Voraussetzung nicht prüfbar: ", EinstellungNichtLesbar = "Einstellung war nicht lesbar", NichtGesetzt = "Einstellung ist nicht gesetzt";

    /// <summary>Was unter den Pfaden einer Bedingung steht. Mit Grund: Es ist keine Aussage möglich.</summary>
    private readonly record struct Fund(JsonElement? Wert, string? Grund);

    public static Einzelergebnis Pruefe(Regel regel, SystemDaten daten)
    {
        var pruefung = regel.Pruefung ?? throw new ArgumentException("Ereignisregeln prüft «Ereignisse»", nameof(regel));
        // Der Bereich der Regel kommt zuerst: Fehlt er ganz, sagt auch «nur_wenn» nichts Verlässliches.
        if (BereichFehlt(pruefung.Pfade[0], daten) is { } fehlt) return Ergebnis(Status.NichtPruefbar, "", fehlt);

        if (Voraussetzung(regel.NurWenn, daten) is var (zustand, hindernis)) return Ergebnis(zustand, "", hindernis);

        var (status, gelesen, warum) = Bewerte(pruefung, regel.Standardwert, daten);
        return Ergebnis(status, gelesen, warum) with { Einzelheiten = Einzelheiten(regel, daten) };

        Einzelergebnis Ergebnis(Status s, string wert, string grund) => new(daten.System, s, wert, grund);
    }

    private static string[]? Einzelheiten(Regel regel, SystemDaten daten)
    {
        if (regel.Einzelheiten is not { } pfad || Suche([pfad], daten).Wert is not { } wert) return null;
        // PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert.
        string[] texte = [.. (wert.ValueKind == JsonValueKind.Array ? wert.EnumerateArray() : Enumerable.Repeat(wert, 1))
            .Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!)];
        return texte.Length == 0 ? null : texte;
    }

    /// <summary>Leer, wenn alle Voraussetzungen zutreffen. Sonst, warum die Regel keine Aussage macht.</summary>
    internal static (Status Status, string Grund)? Voraussetzung(IReadOnlyList<Bedingung> nurWenn, SystemDaten daten)
    {
        var alle = nurWenn.Select(b => Bewerte(b, b.Standardwert, daten)).ToArray();
        // Trifft eine sicher nicht zu, spielt eine Lücke bei den anderen keine Rolle. Ohne FSLogix gilt auch keine Einstellung davon
        if (alle.Any(v => v.Status == Status.Abweichend || v.Grund == FslogixFehlt)) return (Status.NichtAnwendbar, "Voraussetzung trifft nicht zu");
        var offen = alle.Where(v => v.Status == Status.NichtPruefbar).ToArray();
        return offen.Length == 0 ? null : (Status.NichtPruefbar, VoraussetzungOffen + offen[0].Grund);
    }

    private static (Status Status, string Gelesen, string Grund) Bewerte(Bedingung b, string? standard, SystemDaten daten)
    {
        var fund = Suche(b.Pfade, daten);
        if (fund.Grund is { } grund) return (Status.NichtPruefbar, "", grund);
        if (fund.Wert is { } unklar && Finde(unklar, ["Offen"]) is { ValueKind: JsonValueKind.String } offen) return (Status.NichtPruefbar, "", offen.GetString()!);
        if (fund.Wert is { } wert) return Vergleiche(b, wert, Anzeige(wert));
        if (b.Vergleich is Vergleich.Fehlt or Vergleich.FehltMuster or Vergleich.NurMuster) return (Status.Erfuellt, "nicht gesetzt", "");
        if (b.Vergleich == Vergleich.EnthaeltMuster) return (Status.Abweichend, "nicht gesetzt", "");
        if (standard is null) return (Status.NichtPruefbar, "nicht gesetzt", NichtGesetzt);
        return Vergleiche(b, JsonSerializer.SerializeToElement(standard), $"nicht gesetzt, Standard {standard}");
    }

    internal static string? BereichFehlt(string pfad, SystemDaten daten)
    {
        var name = pfad.Split('/')[0];
        if (!daten.Bereiche.TryGetValue(name, out var stand)) return $"Bereich {name} wurde nicht gelesen";
        if (stand.Status is Bereichsstand.Gelesen or Bereichsstand.Teilweise && daten.Daten.ContainsKey(name)) return null;
        return stand.Grund.Length > 0 ? stand.Grund : $"Bereich {name} wurde nicht gelesen";
    }

    private static Fund Suche(IReadOnlyList<string> pfade, SystemDaten daten)
    {
        string? luecke = null;
        foreach (var pfad in pfade)
        {
            if (BereichFehlt(pfad, daten) is { } fehlt) return new(null, fehlt);
            var teile = pfad.Split('/');
            var stand = daten.Bereiche[teile[0]];
            var schritte = teile[1..];
            // Ein verborgener Pfad mit Vorrang lässt keine Aussage zu, auch wenn ein späterer Pfad einen Wert hat.
            if (stand.NichtLesbar.Any(n => BeginntMit(schritte, n.Split('/')))) return new(null, NichtLesbar(stand, schritte));
            if (Finde(daten.Daten[teile[0]], schritte) is { } wert) return new(wert, null);
            if (stand.Status == Bereichsstand.Teilweise)
                luecke ??= stand.Grund.Length > 0 ? stand.Grund : "Bereich wurde nur teilweise gelesen";
        }
        return new(null, luecke);
    }

    /// <summary>Der Sammler nennt den Grund je Bereich. Gehört zu jeder Einstellung genau ein Satz, steht nur der passende da.</summary>
    internal static string NichtLesbar(Bereichsstand stand, string[] schritte)
    {
        const string kurz = EinstellungNichtLesbar;
        if (stand.Grund.Length == 0) return kurz;
        var saetze = stand.Grund.Split(". ");
        var nr = stand.NichtLesbar.ToList().FindIndex(n => BeginntMit(schritte, n.Split('/')));
        return $"{kurz}. {(nr >= 0 && saetze.Length == stand.NichtLesbar.Count ? saetze[nr] : stand.Grund)}";
    }

    private static bool BeginntMit(string[] schritte, string[] anfang) =>
        anfang.Length <= schritte.Length && anfang.Zip(schritte).All(p => p.First.Equals(p.Second, StringComparison.OrdinalIgnoreCase));

    private static JsonElement? Finde(JsonElement element, string[] schritte)
    {
        foreach (var schritt in schritte)
        {
            if (element.ValueKind != JsonValueKind.Object) return null;
            var treffer = element.EnumerateObject().Where(p => p.Name.Equals(schritt, StringComparison.OrdinalIgnoreCase)).Take(1).ToArray();
            if (treffer.Length == 0) return null;
            element = treffer[0].Value;
        }
        return element.ValueKind == JsonValueKind.Null ? null : element;
    }

    private static (Status, string, string) Vergleiche(Bedingung b, JsonElement wert, string gelesen)
    {
        // PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert.
        JsonElement[] liste = wert.ValueKind == JsonValueKind.Array ? [.. wert.EnumerateArray()] : [wert];
        if (b.Vergleich == Vergleich.Anzahl) return Urteil(AnzahlPasst(liste.Length, b.Sollwerte[0]));
        if (liste.Any(e => e.ValueKind is JsonValueKind.Object or JsonValueKind.Array)) return Unklar();

        if (b.Vergleich == Vergleich.Enthaelt) return Urteil(b.Sollwerte.All(s => liste.Any(e => Gleich(e, s))));
        if (b.Vergleich == Vergleich.EnthaeltMuster) return Urteil(b.Sollwerte.All(s => liste.Any(e => Passt([s], Text(e)))));
        if (b.Vergleich == Vergleich.Fehlt && b.Sollwerte.Count == 0) return Urteil(false);
        if (b.Vergleich is Vergleich.Fehlt or Vergleich.FehltMuster or Vergleich.NurMuster)
        {
            var treffer = Unerwuenscht(b, liste);
            return treffer.Length == 0 ? Urteil(true) : (Status.Abweichend, string.Join(", ", treffer), "");
        }

        if (liste.Length != 1) return Unklar();
        if (b.Vergleich == Vergleich.Gleich) return Urteil(b.Sollwerte.Any(s => Gleich(liste[0], s)));
        if (Ordnung(liste[0], b.Sollwerte[0]) is not { } ordnung) return Unklar();
        return Urteil(b.Vergleich == Vergleich.Mindestens ? ordnung >= 0 : ordnung <= 0);

        (Status, string, string) Urteil(bool erfuellt) => (erfuellt ? Status.Erfuellt : Status.Abweichend, gelesen, "");
        (Status, string, string) Unklar() => (Status.NichtPruefbar, gelesen, "Wert ist nicht vergleichbar");
    }

    /// <summary>Welche Einträge einer Liste die Regel beanstandet.</summary>
    internal static string[] Unerwuenscht(Bedingung b, IEnumerable<JsonElement> liste)
    {
        return [.. liste.Where(e => b.Vergleich == Vergleich.Fehlt ? b.Sollwerte.Any(s => Gleich(e, s))
            : !Passt(b.Ausser ?? [], Text(e)) && Passt(b.Sollwerte, Text(e)) == (b.Vergleich == Vergleich.FehltMuster)).Select(Text)];
    }

    /// <summary>Der umgekehrte Schrägstrich steht für sich selbst, nicht als Fluchtzeichen.</summary>
    private static bool Passt(IReadOnlyList<string> muster, string text) => muster.Any(m => Auswertungen.Muster.Passt(m.Replace("\\", "\\\\"), text));

    private static bool Gleich(JsonElement wert, string soll)
    {
        if (Zahlen(wert, soll) is var (a, b)) return a == b;
        var text = Text(wert);
        return text.Equals(soll, StringComparison.OrdinalIgnoreCase)
            || (Ganzzahl(text, out var x) && Ganzzahl(soll, out var y) && x == y);
    }

    private static int? Ordnung(JsonElement wert, string soll)
    {
        if (Zahlen(wert, soll) is var (a, b)) return a.CompareTo(b);
        if (!Version().IsMatch(Text(wert)) || !Version().IsMatch(soll)) return null;
        BigInteger[] links = Abschnitte(Text(wert)), rechts = Abschnitte(soll);
        for (var i = 0; i < Math.Max(links.Length, rechts.Length); i++)
        {
            var c = links.ElementAtOrDefault(i).CompareTo(rechts.ElementAtOrDefault(i));
            if (c != 0) return c;
        }
        return 0;
    }

    /// <summary>Nur echte Zahlen aus dem JSON. Text wie «2.10» kann eine Version sein und wird nicht als Dezimalzahl gelesen.</summary>
    private static (decimal, decimal)? Zahlen(JsonElement wert, string soll) =>
        wert.ValueKind == JsonValueKind.Number && wert.TryGetDecimal(out var a)
        && decimal.TryParse(soll, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var b)
            ? (a, b) : null;

    private static bool AnzahlPasst(int anzahl, string vorgabe)
    {
        var grenze = int.Parse(vorgabe.TrimStart('<', '>', '='), CultureInfo.InvariantCulture);
        return vorgabe[0] switch { '<' => anzahl <= grenze, '>' => anzahl >= grenze, _ => anzahl == grenze };
    }

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+)*\z")]
    private static partial Regex Version();

    private static BigInteger[] Abschnitte(string version) =>
        [.. version.Split('.').Select(t => BigInteger.Parse(t, CultureInfo.InvariantCulture))];

    private static bool Ganzzahl(string text, out BigInteger zahl) =>
        BigInteger.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out zahl);

    private static string Text(JsonElement e) => e.ValueKind == JsonValueKind.String ? e.GetString()! : e.GetRawText();

    private static string Anzeige(JsonElement wert) => wert.ValueKind switch
    {
        JsonValueKind.Array when wert.GetArrayLength() == 0 => "leer",
        JsonValueKind.Array => string.Join(", ", wert.EnumerateArray().Select(Text)),
        JsonValueKind.String when wert.GetString()!.Length == 0 => "leer",
        _ => Text(wert),
    };
}
