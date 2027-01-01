using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Regeln;

/// <param name="Pruefen">Womit anfangen. Leer, wenn der Code allein nichts sagt.</param>
public sealed record Ursachenzeile(string Name, int Anzahl, DateTime? Letztes, string Pruefen);

/// <param name="AnteilProzent">Leer, wenn die Zahl der Anmeldungen fehlt oder zu klein ist.</param>
public sealed record Gruppenfehler(string Name, int Gescheitert, double? AnteilProzent, string Haeufigste);

/// <param name="Gesamt">Gescheiterte und gelungene zusammen. Leer, wenn die Zahl der Anmeldungen fehlt.</param>
/// <param name="Abgebrochen">Vom Benutzer abgebrochen, zählt nicht als gescheitert.</param>
/// <param name="OhnePlatz">Keine freie Maschine oder keine Lizenz.</param>
public sealed record Fehlerbild(DateTime? Von, DateTime? Bis, int Gescheitert, int? Gesamt, double? AnteilProzent, bool Auffaellig, int Abgebrochen, int OhnePlatz,
    IReadOnlyList<Ursachenzeile> Ursachen, IReadOnlyList<Gruppenfehler> Gruppen);

/// <summary>Gescheiterte Verbindungen aus den Tagessummen von Citrix. Karte, Bericht und Regeln rechnen damit gleich.</summary>
public static class Verbindungsfehler
{
    public const string Bereich = "citrix";
    /// <summary>Beides Erfahrungswerte fleXunite. Die Grenze der Regel CTX-001 steht in der Regeldatei, ein Test hält sie gleich.</summary>
    public const int AuffaelligProzent = 5, Mindestens = 100;
    public const string Quelle = "https://docs.citrix.com/en-us/citrix-virtual-apps-desktops/2503/director/failure_reasons_troubleshooting.html";
    public static readonly DateOnly StandDerQuelle = new(2027, 1, 1);
    internal const string ZuWenige = "Weniger als 100 Verbindungen gezählt, das genügt nicht für einen Anteil";
    private const string Gruppe = "Maschinen der Gruppe: eingeschaltet, registriert, nicht im Wartungsmodus", Vda = "Registrierung des VDA beim Delivery Controller", Netz = "Netzwerk und Firewall zwischen Endgerät und VDA", Lizenz = "Lizenzserver erreichbar, genug Lizenzen frei";
    private const int KeinFehler = 1, Abbruch = 26, Hoechstens = 10_000_000;

    /// <summary>Codes des Monitor Service in einfachen Worten, 26 bis 30 laut developer-docs.citrix.com, «Monitor Service enums». Gleicher Text wird zusammengezählt.</summary>
    private static readonly Dictionary<int, (string Name, string Pruefen)> Texte = new()
    {
        [0] = ("Ursache unbekannt", ""), [7] = ("Ursache unbekannt", ""),
        [2] = ("VDA nahm die Sitzung nicht an", Vda), [19] = ("VDA nahm die Sitzung nicht an", Vda), [20] = ("VDA nahm die Sitzung nicht an", Vda),
        [3] = ("Maschine meldete sich nach dem Start nicht rechtzeitig", Vda),
        [4] = ("Endgerät verband sich nicht rechtzeitig", Netz),
        [5] = ("Keine Lizenz erhalten", Lizenz), [11] = ("Funktion ist nicht lizenziert", "Umfang der Lizenz"),
        [6] = ("Ticket für den Start war ungültig", "Verbindung noch einmal starten, Zugriff auf die Gruppe"),
        [8] = ("Start scheiterte am Delivery Controller", "Dienst «Citrix Broker Service»"),
        [9] = ("Maschine oder Gruppe im Wartungsmodus", "Wartungsmodus in Studio"),
        [10] = ("Anwendung ist ausgeschaltet", "Anwendung in Studio"),
        [12] = ("Keine freie Maschine", Gruppe), [100] = ("Keine freie Maschine", Gruppe),
        [13] = ("Höchstzahl der Sitzungen erreicht", "Lastgrenzen und Anzahl Maschinen"),
        [14] = ("Protokoll ist nicht erlaubt", "Zugriffsregel der Gruppe"),
        [15] = ("Desktop oder Anwendung nicht verfügbar", "Veröffentlichung und Wartungsmodus"),
        [16] = ("Wiederverbinden nicht möglich", "Übernahme aktiver Sitzungen"), [17] = ("Wiederverbinden nicht möglich", "Übernahme aktiver Sitzungen"),
        [18] = ("Maschine liess sich nicht einschalten", "Verbindung zum Hypervisor"),
        [21] = ("Höchstzahl der Anwendung erreicht", "Grenzen der Anwendung in Studio"), [22] = ("Höchstzahl der Anwendung erreicht", "Grenzen der Anwendung in Studio"), [24] = ("Höchstzahl der Anwendung erreicht", "Grenzen der Anwendung in Studio"), [25] = ("Höchstzahl der Anwendung erreicht", "Grenzen der Anwendung in Studio"),
        [23] = ("Delivery Controller erreichte den VDA nicht", "Netzwerk zwischen Delivery Controller und VDA"),
        [27] = ("Netzwerk unterbrach den Aufbau", Netz), [28] = ("Netzwerk unterbrach den Aufbau", Netz), [29] = ("Netzwerk unterbrach den Aufbau", Netz),
        [30] = ("Start wurde abgebrochen", ""),
        [101] = ("Maschine funktioniert nicht", Vda),
    };
    private static readonly HashSet<int> Platz = [5, 11, 12, 100];

    public static SystemDaten Ergaenze(SystemDaten s)
    {
        if (s.Bereich(Bereich) is not { ValueKind: JsonValueKind.Object } gelesen) return s;
        var (daten, stand, bild) = (JsonNode.Parse(gelesen.GetRawText())!.AsObject(), s.Bereiche[Bereich], Bild(gelesen));
        string Grund(string teil) => stand.NichtLesbar.Contains(teil) ? Pruefer.NichtLesbar(stand, [.. teil.Split('/')]) : Umgebungsbild.AlterSammler;
        static JsonObject Offen(string grund) => new() { ["Offen"] = grund };
        daten["Fehler"] = bild is null ? new JsonObject { ["AnteilProzent"] = Offen(Grund("Verbindungen")), ["OhnePlatz"] = Offen(Grund("Verbindungen")) } : new JsonObject
        {
            ["AnteilProzent"] = bild.AnteilProzent is { } anteil ? anteil : Offen(bild.Gesamt is null ? Grund("Verbindungen/Anmeldungen") : ZuWenige),
            ["OhnePlatz"] = bild.OhnePlatz,
            ["Ursachen"] = Namen(bild.Ursachen),
            ["OhnePlatzGruppen"] = new JsonArray([.. Gruppen(gelesen).Where(g => g.Fehler.Any(f => Platz.Contains(f.Code))).Select(g => JsonValue.Create(g.Name))]),
        };
        return s with { Daten = new Dictionary<string, JsonElement>(s.Daten) { [Bereich] = JsonSerializer.SerializeToElement(daten) } };

        static JsonArray Namen(IEnumerable<Ursachenzeile> liste) => new([.. liste.Select(u => JsonValue.Create(u.Name))]);
    }

    /// <summary>Leer, wenn der Sammler die Zahlen nicht liefern konnte.</summary>
    public static Fehlerbild? Bild(JsonElement citrix)
    {
        if (citrix.Feld("Verbindungen") is not { ValueKind: JsonValueKind.Object } v) return null;
        var gruppen = Gruppen(citrix);
        var fehler = gruppen.SelectMany(g => g.Fehler).ToArray();
        var gescheitert = Summe(fehler);
        int? gesamt = Zahl(v.Feld("Anmeldungen")) is { } n ? n + gescheitert : null;
        var anteil = Anteil(gescheitert, gesamt);
        return new(Zeit(v, "Von"), Zeit(v, "Bis"), gescheitert, gesamt, anteil, anteil > AuffaelligProzent, fehler.Where(f => f.Code == Abbruch).Sum(f => f.Anzahl), fehler.Where(f => Platz.Contains(f.Code)).Sum(f => f.Anzahl),
            [.. Ursachen(fehler)],
            [.. gruppen.Select(g => (g.Name, Anzahl: Summe(g.Fehler), g)).Where(x => x.Anzahl > 0).OrderByDescending(x => x.Anzahl).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Select(x => new Gruppenfehler(x.Name, x.Anzahl, x.g.Anmeldungen is { } a ? Anteil(x.Anzahl, a + x.Anzahl) : null, Ursachen(x.g.Fehler).First().Name))]);
    }

    private static IEnumerable<Ursachenzeile> Ursachen(IEnumerable<Fehler> fehler) => fehler.Where(Zaehlt).Select(f => (f, Text: Texte.GetValueOrDefault(f.Code, ($"Ursache mit Code {f.Code}", "")))).GroupBy(x => x.Text)
        .Select(g => new Ursachenzeile(g.Key.Item1, g.Sum(x => x.f.Anzahl), g.Max(x => x.f.Letztes), g.Key.Item2)).OrderByDescending(u => u.Anzahl).ThenBy(u => u.Name, StringComparer.Ordinal);

    private sealed record Fehler(int Code, int Anzahl, DateTime? Letztes);

    /// <summary>Persönliche Arbeitsplätze heissen oft wie ihre Benutzer. Der Sammler nennt sie nicht, und eine gelöschte Gruppe könnte eine solche sein.</summary>
    private static (string Name, int? Anmeldungen, Fehler[] Fehler)[] Gruppen(JsonElement citrix) => [.. citrix.Feld("Verbindungen").Feld("Gruppen").Liste().Select(g =>
        (g.Text("Gruppe") is { Length: > 0 } n ? n : g.Text("Art") == "Persönlich" ? "Persönliche Arbeitsplätze" : "Ohne Zuordnung", Zahl(g.Feld("Anmeldungen")),
        g.Feld("Fehler").Liste().Select(f => (Code: Zahl(f.Feld("Code")), Anzahl: Zahl(f.Feld("Anzahl")), f)).Where(f => f is { Code: not null, Anzahl: > 0 }).Select(f => new Fehler(f.Code!.Value, f.Anzahl!.Value, Zeit(f.f, "Letztes"))).ToArray()))];

    private static bool Zaehlt(Fehler f) => f.Code is not (KeinFehler or Abbruch);
    private static int Summe(IEnumerable<Fehler> fehler) => fehler.Where(Zaehlt).Sum(f => f.Anzahl);
    /// <summary>Aufgerundet, damit «5 %» nie über der Grenze von 5 % liegt.</summary>
    private static double? Anteil(int gescheitert, int? gesamt) => gesamt >= Mindestens ? Math.Ceiling(1000m * gescheitert / gesamt.Value) / 10 is var z ? (double)z : null : null;
    /// <summary>Mehr Verbindungen hat keine Umgebung. So läuft auch keine Summe über.</summary>
    private static int? Zahl(JsonElement? e) => e is { ValueKind: JsonValueKind.Number } z && z.TryGetDouble(out var d) && d is >= 0 and <= Hoechstens ? (int)d : null;
    private static DateTime? Zeit(JsonElement e, string feld) => DateTime.TryParse(e.Text(feld), CultureInfo.InvariantCulture, DateTimeStyles.None, out var z) ? z : null;
}
