using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Regeln;

/// <param name="Millisekunden">Dauer des Aufbaus der Verbindung. Leer, wenn der Port zu ist oder die Zahl nicht brauchbar ist.</param>
public sealed record Portstand(int Port, bool Erreichbar, decimal? Millisekunden);

public enum Zielstand { Erreichbar, NichtErreichbar, NichtGeprueft }

/// <param name="Grund">Warum es keine Messung gibt.</param>
public sealed record Verbindungsziel(string Art, string Name, string Standort, string Grund, IReadOnlyList<Portstand> Ports, Zielstand Stand)
{
    /// <summary>Der langsamste offene Port.</summary>
    public decimal? Millisekunden => Ports.Max(p => p.Millisekunden);
}

/// <summary>
/// Rechnet aus den Messungen eines Workers die Zahlen, die Regeln vergleichen. Ein nicht geprüftes Ziel ist eine Lücke, nie ein Befund.
/// </summary>
public static class Verbindungen
{
    public const string Bereich = "verbindung";
    internal const string PfadDauer = "verbindung/Profil/Millisekunden";
    internal const string Controller = "Controller", Domaene = "Domaene", Profil = "Profil";
    /// <summary>So schreibt es der Sammler, siehe «Get-Zieladresse» in sammler/Sammler.ps1.</summary>
    internal const string NameFehlt = "Name nicht gefunden";
    internal const string KeineController = "Auf dem Worker sind keine Delivery Controller eingetragen";

    public static SystemDaten Ergaenze(SystemDaten s)
    {
        if (s.Bereich(Bereich) is not { ValueKind: JsonValueKind.Object } gelesen) return s;
        var daten = JsonNode.Parse(gelesen.GetRawText())!.AsObject();
        var ziele = Ziele(s);

        var controller = ziele.Where(z => z.Art == Controller).ToArray();
        var erreichbar = controller.Count(z => z.Stand == Zielstand.Erreichbar);
        daten[Controller] = new JsonObject
        {
            ["Erreichbar"] = controller.Length == 0 ? Offen(KeineController) : erreichbar == 0 && Luecke(controller) is { } l ? Offen(l) : erreichbar,
            ["Zu"] = Zu(controller), ["Geschlossen"] = Namen(controller),
        };

        var dc = ziele.Where(z => z.Art == Domaene).ToArray();
        var (hier, dort) = (gelesen.Feld("Standort").Text(), dc.Select(z => z.Standort).FirstOrDefault() ?? "");
        daten[Domaene] = new JsonObject
        {
            ["Zu"] = dc.Length == 0 ? Offen("Der Domänencontroller wurde nicht geprüft") : Luecke(dc) is { } offen ? Offen(offen) : dc.Sum(z => z.Stand == Zielstand.NichtErreichbar ? Math.Max(1, z.Ports.Count(p => !p.Erreichbar)) : 0), // Ohne Namen im DNS gibt es keine Ports
            ["Geschlossen"] = Namen(dc),
            ["GleicherStandort"] = hier.Length == 0 || dort.Length == 0 ? Offen("Windows nennt den Standort nicht") : hier.Equals(dort, StringComparison.OrdinalIgnoreCase),
            ["Standort"] = Liste(dc.Where(z => z.Standort.Length > 0).Select(z => $"{z.Name}, Standort {z.Standort}")),
        };

        var profile = ziele.Where(z => z.Art == Profil).ToArray();
        var dauer = profile.Max(z => z.Millisekunden);
        daten[Profil] = new JsonObject
        {
            ["Anzahl"] = profile.Length, ["Zu"] = Zu(profile), ["Geschlossen"] = Namen(profile),
            // Abgerundet: Ab 5 ms heisst 5,0 und mehr
            ["Millisekunden"] = dauer is { } ms ? (int)Math.Floor(ms) : Offen(Luecke(profile) ?? "Die Profilfreigabe ist nicht erreichbar"),
            ["Langsamste"] = Liste(profile.Where(z => z.Millisekunden is { } m && m == dauer).Select(z => $"{z.Name}, Port 445")),
        };
        return s with { Daten = new Dictionary<string, JsonElement>(s.Daten) { [Bereich] = JsonSerializer.SerializeToElement(daten) } };
    }

    /// <summary>Alle Ziele mit Namen, in der Reihenfolge des Sammlers.</summary>
    internal static IReadOnlyList<Verbindungsziel> Ziele(SystemDaten s)
    {
        var ziele = new List<Verbindungsziel>();
        foreach (var z in s.Bereich(Bereich).Feld("Ziele").Liste())
        {
            if (z.Text("Art") is not (Controller or Domaene or Profil) || z.Text("Name") is not { Length: > 0 } name) continue;
            var ports = z.Feld("Ports").Liste().Select(Port).OfType<Portstand>().ToArray();
            ziele.Add(new(z.Text("Art"), name, z.Text("Standort"), z.Text("Grund"), ports,
                ports.Length == 0 ? Zielstand.NichtGeprueft : ports.All(p => p.Erreichbar) ? Zielstand.Erreichbar : Zielstand.NichtErreichbar));
        }
        // Kennt das DNS andere Namen, aber diesen nicht, erreicht ihn auch der Worker nicht. Sonst fehlt vielleicht nur das DNS.
        if (!ziele.Any(z => z.Ports.Count > 0 && !IPAddress.TryParse(z.Name, out _))) return ziele;
        return [.. ziele.Select(z => z.Stand == Zielstand.NichtGeprueft && z.Grund == NameFehlt ? z with { Stand = Zielstand.NichtErreichbar } : z)];
    }

    private static Portstand? Port(JsonElement p) =>
        p.Feld("Port") is { ValueKind: JsonValueKind.Number } nr && nr.TryGetInt32(out var port) && p.Feld("Erreichbar") is { ValueKind: JsonValueKind.True or JsonValueKind.False } offen
            ? new(port, offen.GetBoolean(), offen.GetBoolean() && p.Feld("Millisekunden") is { ValueKind: JsonValueKind.Number } m && m.TryGetDecimal(out var ms) && ms is >= 0 and < 100_000 ? ms : null) : null;

    private static JsonNode Zu(Verbindungsziel[] ziele)
    {
        var zu = ziele.Count(z => z.Stand == Zielstand.NichtErreichbar);
        return zu == 0 && Luecke(ziele) is { } grund ? Offen(grund) : zu;
    }

    private static string? Luecke(IEnumerable<Verbindungsziel> ziele) =>
        ziele.FirstOrDefault(z => z.Stand == Zielstand.NichtGeprueft) is { } z ? $"{z.Name}: {(z.Grund.Length > 0 ? z.Grund : "nicht geprüft")}" : null;

    private static JsonArray Namen(IEnumerable<Verbindungsziel> ziele) => Liste(ziele.Where(z => z.Stand == Zielstand.NichtErreichbar)
        .SelectMany(z => z.Ports.Count == 0 ? [$"{z.Name}, {z.Grund}"] : z.Ports.Where(p => !p.Erreichbar).Select(p => $"{z.Name}, Port {p.Port}{Dienst(p.Port)}")));

    private static string Dienst(int port) => port switch { 88 => " (Kerberos)", 389 => " (LDAP)", 3268 => " (globaler Katalog)", _ => "" };
    private static JsonArray Liste(IEnumerable<string> texte) => new([.. texte.Select(t => JsonValue.Create(t))]);
    private static JsonObject Offen(string grund) => new() { ["Offen"] = grund };
}

/// <param name="Systeme">Worker mit dem Ereignis, denen beim Lesen auch die Verbindung fehlte.</param>
public sealed record Verbindungshinweis(string RegelId, string Titel, IReadOnlyList<string> Systeme);

/// <summary>
/// Verbindet Ereignisse zur Registrierung und zur Domäne mit Verbindungen, die beim Lesen fehlten. Ein Moment, kein Verlauf: beteiligt, nie bewiesen.
/// Welche Regeln zusammengehören, zeigen Ereignis und Pfad, nicht die Kennung.
/// </summary>
public static class Verbindungsbezuege
{
    private static readonly (EreignisId[] Ereignisse, string Teil)[] Paare =
    [
        ([.. new[] { 1001, 1002, 1017, 1022 }.Select(n => new EreignisId("Citrix Desktop Service", n))], Verbindungen.Controller),
        ([new("NETLOGON", 5719), .. new[] { 1006, 1053, 1129 }.Select(n => new EreignisId("Microsoft-Windows-GroupPolicy", n))], Verbindungen.Domaene),
    ];

    public static IReadOnlyList<Ergebnis> Verbinde(IReadOnlyList<Ergebnis> alle)
    {
        Ergebnis[] fehlend = [.. alle.Where(e => e.Status == Status.Abweichend && e.Regel.Bereich == Verbindungen.Bereich)];
        if (fehlend.Length == 0) return alle;
        var bezuege = alle.Where(e => e is { Status: Status.Abweichend, Regel: { Ereignis: not null, NurServer: false } }).ToDictionary(e => e.Regel, e =>
        {
            var teile = Paare.Where(p => p.Ereignisse.Intersect(e.Regel.Ereignis!.Ereignisse).Any()).Select(p => $"{Verbindungen.Bereich}/{p.Teil}/").ToArray();
            var mit = (e.Vorkommen ?? []).Select(v => v.System).ToHashSet();
            return fehlend.Where(f => teile.Any(f.Regel.Pruefung!.Pfade[0].StartsWith) && !f.Regel.Pruefung.Pfade[0].EndsWith("Standort", StringComparison.Ordinal))
                .Select(f => new Verbindungshinweis(f.Regel.Id, f.Regel.Titel, [.. f.Einzeln.Where(x => x.Status == Status.Abweichend && mit.Contains(x.System)).Select(x => x.System)]))
                .Where(h => h.Systeme.Count > 0).ToArray();
        });
        return [.. alle.Select(e => bezuege.TryGetValue(e.Regel, out var hier) && hier.Length > 0 ? e with { Verbindungsbezug = hier }
            : bezuege.Where(b => b.Value.Any(h => h.RegelId == e.Regel.Id)).Select(b => new Verweis(b.Key.Id, b.Key.Titel)).ToArray() is { Length: > 0 } bei ? e with { ZustandBei = bei } : e)];
    }
}
