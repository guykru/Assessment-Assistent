using System.Globalization;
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
    /// <returns>Namen der neuen.</returns>
    internal static IReadOnlyList<string> Abgleichen(SqliteConnection v, bool nachholen = false)
    {
        var bisher = v.Lies("SELECT schluessel FROM applikation", r => r.GetString(0)).ToHashSet();
        var jetzt = new Dictionary<string, (Applikationsliste.Eintrag Eintrag, DateTime Am)>();
        foreach (var system in v.Lies("SELECT id FROM akte ORDER BY id", r => r.GetInt64(0)).SelectMany(id => Importe.Daten(v, id, Bereiche)))
            foreach (var e in Applikationsliste.Eintraege([system]))
            {
                var am = nachholen ? system.ImportiertVon("version") : DateTime.UtcNow;
                if (!jetzt.TryGetValue(e.Schluessel, out var da) || am < da.Am) jetzt[e.Schluessel] = (da.Eintrag ?? e, am);
            }
        foreach (var weg in bisher.Where(s => !jetzt.ContainsKey(s))) v.Fuehre("DELETE FROM applikation WHERE schluessel=$1", weg);
        var neu = jetzt.Where(j => !bisher.Contains(j.Key)).Select(j => j.Value).ToArray();
        foreach (var (e, am) in neu)
            v.Fuehre("INSERT INTO applikation(schluessel, name, hersteller, bekannt_seit) VALUES($1, $2, $3, $4)", e.Schluessel, e.Name, e.Hersteller, am.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return [.. neu.Select(n => n.Eintrag.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.InvariantCultureIgnoreCase)];
    }

    /// <summary>Seit wann jede Applikation bekannt ist, nach ihrem Schlüssel.</summary>
    public IReadOnlyDictionary<string, DateOnly> BekanntSeit() => db.Lesen(v =>
        v.Lies("SELECT schluessel, bekannt_seit FROM applikation", r => (r.GetString(0), DateOnly.ParseExact(r.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture))).ToDictionary(x => x.Item1, x => x.Item2));
}
