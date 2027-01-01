using System.Text.Json.Serialization;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Anleitungen;

/// <summary>In dieser Reihenfolge stehen die Schritte in der App.</summary>
public enum Phase { Vorbereiten, Ursache, Beheben, Pruefen }

public enum Befehlsart { Liest, Aendert }

/// <summary>Was bei welchem Ergebnis folgt.</summary>
/// <param name="Weiter">Kennung eines Schritts derselben Anleitung, zu dem ein Klick springt.</param>
public sealed record Folge(string Wenn, string Dann, string? Weiter);

/// <summary>Angabe, die der Berater eintippt. Die App speichert sie nicht.</summary>
public sealed record Eingabe(string Name, string Text);

/// <summary>Wo der Berater eine Einstellung ändert. Es zählt, woher ihr Wert kommt.</summary>
public enum Wegart { Gruppenrichtlinie, Intune, Lokal }

/// <summary>Ein Weg zur selben Änderung. Nennt der Hersteller einen nicht, fehlt er.</summary>
/// <param name="Rueckweg">Leer, wenn der Rückweg des Schritts gilt.</param>
public sealed record Weg(Wegart Name, IReadOnlyList<string> Punkte, string? Befehl, Befehlsart? Art, string? Rueckweg);

/// <param name="Id">Bleibt über Versionen gleich: Daran hängen die Häkchen in den Akten.</param>
/// <param name="Punkte">Einzelne Handgriffe, in dieser Reihenfolge.</param>
/// <param name="Rueckweg">«keiner», wenn sich der Schritt nicht rückgängig machen lässt.</param>
/// <param name="Wege">Leer, wenn es nur einen gibt. Sonst stehen Handgriffe und Befehl dort.</param>
/// <param name="NurFuer">«worker», «server» oder leer für beide.</param>
public sealed record Anleitungsschritt(string Id, Phase Phase, string Titel, string? Text, IReadOnlyList<string> Punkte, string? Befehl, Befehlsart? Art, IReadOnlyList<Eingabe> Eingaben,
    string? Erwartet, IReadOnlyList<Folge> Folgen, string? Risiko, string? Rueckweg, IReadOnlyList<Weg> Wege, [property: JsonIgnore] string? NurFuer)
{
    /// <summary>Der letzte Schritt jeder Anleitung. Er steht in keiner Datei und ist kein Häkchen: Ihn zeigt erst das neue Lesen.</summary>
    public const string Kontrolle = "kontrolle";
}

public sealed record Anleitungsquelle(string Adresse, DateOnly Stand);

/// <summary>Führt vom Befund zur Lösung. Gilt sofort auch für Bewertungen von früher.</summary>
/// <param name="Hersteller">Wer hilft, wenn nichts davon hilft.</param>
public sealed record Anleitung(string Id, [property: JsonIgnore] IReadOnlyList<string> Regeln, string? Einleitung, string Hersteller, IReadOnlyList<Anleitungsschritt> Schritte, IReadOnlyList<Anleitungsquelle> Quellen)
{
    /// <summary>Die Texte sprechen vom Worker. Beide Wörter beugen sich gleich.</summary>
    public Anleitung Fuer(bool server)
    {
        var eigene = Schritte.Where(s => s.NurFuer is null || s.NurFuer == (server ? AnleitungLader.Server : AnleitungLader.Worker));
        if (!server) return this with { Schritte = [.. eigene] };
        return this with
        {
            Einleitung = Text(Einleitung),
            Schritte = [.. eigene.Select(s => s with
            {
                Titel = Text(s.Titel)!, Text = Text(s.Text), Punkte = [.. s.Punkte.Select(p => Text(p)!)], Eingaben = [.. s.Eingaben.Select(e => e with { Text = Text(e.Text)! })],
                Erwartet = Text(s.Erwartet), Folgen = [.. s.Folgen.Select(f => f with { Wenn = Text(f.Wenn)!, Dann = Text(f.Dann)! })], Risiko = Text(s.Risiko), Rueckweg = Text(s.Rueckweg),
                Wege = [.. s.Wege.Select(w => w with { Punkte = [.. w.Punkte.Select(p => Text(p)!)], Rueckweg = Text(w.Rueckweg) })],
            })],
        };

        static string? Text(string? t) => t?.Replace("Worker", "Server", StringComparison.Ordinal);
    }
}

public sealed record Anleitungssatz(IReadOnlyList<Anleitung> Alle)
{
    /// <summary>In der Fassung für Worker oder für gewöhnliche Server. Die genaue Kennung geht vor einem Muster wie «PRG-*».</summary>
    public Anleitung? Zu(Regel regel) => (Alle.FirstOrDefault(a => a.Regeln.Contains(regel.Id)) ?? Alle.FirstOrDefault(a => a.Regeln.Any(r => r.Contains('*') && Muster.Passt(r, regel.Id))))?.Fuer(regel.NurServer);

    /// <summary>Anleitungen, deren Stand der Quelle länger als die Warnfrist zurückliegt.</summary>
    public IReadOnlyList<string> Veraltet(DateOnly heute, int warnfristTage) =>
        [.. Alle.Where(a => a.Quellen.Any(q => heute.DayNumber - q.Stand.DayNumber > warnfristTage)).Select(a => $"Anleitung {a.Id}")];
}
