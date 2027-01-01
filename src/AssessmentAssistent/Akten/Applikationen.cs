using System.Globalization;
using System.Text.Json;
using AssessmentAssistent.Import;
using AssessmentAssistent.Sicherheit;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <summary>Die lokale Datenbank der bekannten Applikationen. Sie nennt keinen Kunden und verlässt das Gerät nicht.</summary>
public sealed class Applikationen(Datenbank db)
{
    /// <summary>Mehr braucht es nicht, um Programme zu erkennen und zu prüfen.</summary>
    internal static readonly string[] Bereiche = ["version", "teams-edge"];

    /// <summary>
    /// Nimmt auf, was in den Akten neu ist, und entfernt, was in keiner mehr vorkommt: Ein Name kann selbst einen Kunden verraten.
    /// Gehört in denselben Schreibschritt wie die Änderung an den Akten.
    /// </summary>
    /// <param name="nachholen">Für Akten aus der Zeit vor dieser Liste zählt der Tag ihres Imports.</param>
    /// <param name="produkte">Damit eine andere Schreibweise eines bekannten Produkts nicht als neu gilt: Die Seite zeigt beide als eine Zeile.</param>
    /// <returns>Namen der neuen, wie die Seite sie zeigt.</returns>
    internal static IReadOnlyList<string> Abgleichen(SqliteConnection v, IReadOnlyList<Produkt>? produkte = null, bool nachholen = false)
    {
        var vorher = v.Lies("SELECT schluessel, name, hersteller FROM applikation", r => new Applikationsliste.Eintrag(r.GetString(0), r.GetString(1), r.GetString(2)));
        var bisher = vorher.Select(e => e.Schluessel).ToHashSet();
        var jetzt = new Dictionary<string, (Applikationsliste.Eintrag Eintrag, DateTime Am)>();
        foreach (var system in v.Lies("SELECT id FROM akte ORDER BY id", r => r.GetInt64(0)).SelectMany(id => Lesbar(() => Importe.Daten(v, id, Bereiche))))
            foreach (var e in Lesbar<Applikationsliste.Eintrag>(() => [.. Applikationsliste.Eintraege([system])]))
            {
                var am = nachholen ? system.ImportiertVon("version") : DateTime.UtcNow;
                if (!jetzt.TryGetValue(e.Schluessel, out var da) || am < da.Am) jetzt[e.Schluessel] = (da.Eintrag ?? e, am);
            }
        foreach (var weg in bisher.Where(s => !jetzt.ContainsKey(s))) v.Fuehre("DELETE FROM applikation WHERE schluessel=$1", weg);
        var neu = jetzt.Where(j => !bisher.Contains(j.Key)).Select(j => j.Value).ToArray();
        foreach (var (e, am) in neu)
            v.Fuehre("INSERT INTO applikation(schluessel, name, hersteller, bekannt_seit) VALUES($1, $2, $3, $4)", e.Schluessel, e.Name, e.Hersteller, am.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        var bekannt = vorher.Select(e => Applikationsliste.Anzeige(e, produkte ?? []).ProduktId).ToHashSet();
        return [.. neu.Select(n => Applikationsliste.Anzeige(n.Eintrag, produkte ?? [])).Where(n => n.ProduktId is null || !bekannt.Contains(n.ProduktId)).Select(n => n.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.InvariantCultureIgnoreCase)];
    }

    /// <summary>Beschädigte Daten eines Systems sollen weder den Start noch einen anderen Import verhindern.</summary>
    private static IReadOnlyList<T> Lesbar<T>(Func<IReadOnlyList<T>> lies)
    {
        try { return lies(); }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return []; }
    }

    /// <summary>Seit wann jede Applikation bekannt ist, nach ihrem Schlüssel.</summary>
    public IReadOnlyDictionary<string, DateOnly> BekanntSeit() => db.Lesen(v =>
        v.Lies("SELECT schluessel, bekannt_seit FROM applikation", r => (r.GetString(0), DateOnly.ParseExact(r.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture))).ToDictionary(x => x.Item1, x => x.Item2));
}
