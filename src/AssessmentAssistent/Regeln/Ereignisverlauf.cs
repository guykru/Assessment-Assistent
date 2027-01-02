using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using static AssessmentAssistent.Regeln.Ereignisse;

namespace AssessmentAssistent.Regeln;

/// <summary>Was der Sammler an einem Abend über die Ereignisse eines Systems schrieb.</summary>
/// <param name="Beginn">Wann er las. Als Text sortierbar.</param>
public sealed record Abend(string Beginn, JsonElement Daten);

public sealed record Lesezeit(DateTime Von, DateTime Bis);

/// <param name="Von">Erster Abend, der mitzählt.</param>
public sealed record Abendspanne(int Abende, DateOnly Von, DateOnly Bis)
{
    public string Text => $"aus {Abende} Abenden, {Von.ToString(Von.Year == Bis.Year ? "dd.MM." : "dd.MM.yyyy", CultureInfo.InvariantCulture)} bis {Bis.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}";
}

/// <summary>
/// Zählt die Ereignisse mehrerer Abende zusammen. Heraus kommt dieselbe Form wie aus einem ZIP, damit Regeln und Berichte nichts davon wissen müssen.
/// Nichts zählt doppelt: Deckt mehr als ein Abend dieselbe Stunde ab, gilt die höchste Zahl. Im Zweifel ist die Summe zu tief, nie zu hoch.
/// </summary>
public static class Ereignisverlauf
{
    public const int HoechstensTage = 30;
    public static readonly IReadOnlyList<int> Zeitraeume = [7, 14, 30];
    private const int HoechstensZeitpunkte = 20;
    private const string Stundenformat = "yyyy-MM-dd'T'HH", Zeitformat = "yyyy-MM-dd'T'HH:mm:ss", Abgeschnitten = "Abgeschnitten";
    private static readonly HashSet<string> Zaehlfelder = ["Anzahl", "AnzahlBenutzer", "MaxMillisekunden", "Erste", "Letzte", "Zeitpunkte", "JeStunde"];

    /// <summary>Der Anfang des Zeitraums, auf die volle Stunde: Sonst ragte ein Lauf zur selben Uhrzeit mit ein paar Minuten hinein.</summary>
    public static DateTime Ab(DateTime neuster, int tage) => Stunde(neuster).AddHours(1).AddDays(-tage);

    /// <summary>Ein Protokoll an einem Abend. Ohne Lesezeit, wenn es leer oder nicht lesbar war.</summary>
    /// <param name="Spanne">Wie weit der Abend zurückreichen kann. Dasselbe wie die Lesezeit, wenn sie bekannt ist.</param>
    /// <param name="Beginn">Ab wann der Sammler suchte. Das gilt für Gruppen, zu denen er das erste Ereignis nicht nennt (vor 1.8).</param>
    /// <param name="Genau">Zu jedem Ereignis ist die Stunde bekannt. Ein Sammler vor 1.29 nennt nur die letzten 20 Zeitpunkte.</param>
    private sealed record Teil(JsonElement Daten, JsonElement Stand, Lesezeit? Zeit, Lesezeit Spanne, DateTime Beginn, bool Genau, bool SeitStart);

    private sealed class Zaehler(JsonObject kopf)
    {
        public JsonObject Kopf { get; } = kopf;
        public SortedDictionary<DateTime, int> Stunden { get; } = [];
        public Dictionary<DateTime, int> Zeitpunkte { get; } = [];
        public SortedDictionary<DateTime, int> Ohne { get; } = []; // Anzahl je Tag, deren Stunde der Sammler nicht nannte
        public int OhneTag { get; set; }
        public int Benutzer { get; set; }
        public int Millisekunden { get; set; }
        public DateTime? Erste { get; set; }
        public DateTime? Letzte { get; set; }
    }

    /// <param name="abende">Mindestens einer.</param>
    public static JsonElement Zusammen(IReadOnlyList<Abend> abende, DateTime ab, int tage)
    {
        Abend[] laeufe = [.. abende.OrderByDescending(a => a.Beginn, StringComparer.Ordinal)];
        JsonElement[] neuste = [.. laeufe.Select(a => a.Daten)];
        var namen = neuste.SelectMany(d => Liste(d, "Protokolle")).Select(p => Text(p, "Name")).Distinct().ToArray();
        HashSet<string> weg = [];
        // Auch was zu keinem genannten Protokoll gehört, darf nicht still verschwinden
        var teile = namen.Concat(neuste.SelectMany(d => Liste(d, "Gruppen").Concat(Liste(d, "Weitere"))).Select(g => Text(g, "Protokoll"))).Distinct().ToDictionary(n => n, n => Zaehlende(laeufe, n, ab, weg));

        var ergebnis = new JsonObject
        {
            ["TageGewaehlt"] = tage, ["Von"] = Als(ab), ["Bis"] = Kopie(neuste[0], "Bis"), ["LetzterStart"] = Kopie(neuste[0], "LetzterStart"),
            ["Abende"] = Texte(laeufe.Where(a => Bis(a) > ab).Select(a => Als(Bis(a)))),
            ["Ueberschnitten"] = Texte(weg),
            ["Starts"] = Zeiten(neuste.Select(d => Zeit(d, "LetzterStart")).OfType<DateTime>().Where(t => t >= ab)),
            ["DoppelteStunden"] = Texte(neuste.SelectMany(d => Liste(d, "DoppelteStunden")).Where(z => z.ValueKind == JsonValueKind.String).Select(z => z.GetString()!)),
            ["Protokolle"] = new JsonArray([.. namen.Select(n => Protokoll(n, teile[n]))]),
            ["Quellen"] = new JsonArray([.. Quellen(neuste, teile)]),
            ["Gruppen"] = new JsonArray([.. Gruppen("Gruppen", teile, ab)]),
            ["Weitere"] = new JsonArray([.. Gruppen("Weitere", teile, ab)]),
            ["Richtlinienlaeufe"] = Laeufe(neuste, ab),
            ["Addins"] = Kopie(neuste[0], "Addins") ?? new JsonArray(),
        };
        return JsonSerializer.SerializeToElement(ergebnis);
    }

    /// <summary>Wann gelesen wurde, nach dem Protokoll, das am weitesten reicht.</summary>
    public static IReadOnlyList<Lesezeit> Gelesen(Abend a) => Liste(a.Daten, "Protokolle")
        .Select(p => Lesezeiten(p) is { Count: > 0 } z ? z : Zeitraum(a.Daten, p, DateTime.MinValue, Bis(a)) is { } eine ? [eine] : [])
        .MaxBy(z => z.Sum(x => (x.Bis - x.Von).TotalHours)) ?? [];

    /// <summary>Über welche Abende die Zahlen dieser Systeme gehen. Leer, solange es nur einer ist.</summary>
    public static Abendspanne? Spanne(IEnumerable<SystemDaten> systeme)
    {
        DateOnly[] tage = [.. systeme.Where(s => s.Daten.ContainsKey(Ereignisse.Bereich)).SelectMany(s => Abende(s.Daten[Ereignisse.Bereich])).Select(DateOnly.FromDateTime).Distinct().Order()];
        return tage.Length < 2 ? null : new(tage.Length, tage[0], tage[^1]);
    }

    /// <summary>Die Abende, aus denen zusammengezählt wurde. Leer bei einem einzelnen ZIP.</summary>
    public static IReadOnlyList<DateTime> Abende(JsonElement daten) => Zeitliste(daten, "Abende");

    /// <summary>Abende, die ganz oder teilweise nicht mitzählen, weil ein älterer Sammler zu wenig nannte, um Doppeltes zu erkennen.</summary>
    internal static IReadOnlyList<DateTime> Ueberschnitten(JsonElement daten) => Zeitliste(daten, "Ueberschnitten");

    private static IReadOnlyList<DateTime> Zeitliste(JsonElement daten, string feld) => [.. Liste(daten, feld).Where(z => z.ValueKind == JsonValueKind.String && z.TryGetDateTime(out _)).Select(z => z.GetDateTime())];

    internal static IReadOnlyList<Lesezeit> Lesezeiten(JsonElement protokoll) =>
        [.. Liste(protokoll, "Lesezeiten").Select(z => Zeit(z, "Von") is { } von && Zeit(z, "Bis") is { } bis && bis > von ? new Lesezeit(von, bis) : null).OfType<Lesezeit>()];

    /// <summary>Anzahl je Stunde der Ortszeit. Leer, wenn der Sammler sie nicht nennt oder sie nicht zur Anzahl passt.</summary>
    internal static IReadOnlyDictionary<DateTime, int>? JeStunde(JsonElement gruppe)
    {
        if (Feld(gruppe, "JeStunde") is not { ValueKind: JsonValueKind.Object } o) return null;
        var stunden = new Dictionary<DateTime, int>();
        foreach (var p in o.EnumerateObject())
        {
            if (!DateTime.TryParseExact(p.Name, Stundenformat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var h) || h.Year is < 1980 or >= 9000
                || p.Value.ValueKind != JsonValueKind.Number || !p.Value.TryGetInt32(out var n) || n <= 0) return null;
            stunden[h] = n;
        }
        return Summe(stunden.Values) == Zahl(gruppe, "Anzahl") ? stunden : null;
    }

    internal static DateTime Stunde(DateTime zeit) => zeit.Date.AddHours(zeit.Hour);

    /// <summary>Anzahl je Tag. Fehlt etwas an der Summe, nannte der Sammler dazu keinen Tag.</summary>
    internal static IReadOnlyDictionary<DateOnly, int> JeTag(JsonElement gruppe)
    {
        if (Feld(gruppe, "JeTag") is not { ValueKind: JsonValueKind.Object } o)
            return (JeStunde(gruppe) ?? Zeitpunkte(gruppe).GroupBy(Stunde).ToDictionary(h => h.Key, h => h.Count())).GroupBy(h => DateOnly.FromDateTime(h.Key)).ToDictionary(t => t.Key, t => Summe(t.Select(h => h.Value)));
        var tage = new Dictionary<DateOnly, int>();
        foreach (var p in o.EnumerateObject())
            if (DateOnly.TryParseExact(p.Name, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tag) && p.Value.TryGetInt32(out var n)) tage[tag] = n;
        return tage;
    }

    // ---------- Auswählen ----------

    /// <summary>Neuste zuerst. Ein Abend ohne genaue Stunden fällt weg, wenn ein neuerer dieselbe Zeit abdeckt: Was davon doppelt ist, liesse sich nicht sagen.</summary>
    private static List<Teil> Zaehlende(Abend[] neuste, string protokoll, DateTime ab, HashSet<string> weg)
    {
        var teile = new List<Teil>();
        foreach (var a in neuste)
        {
            var d = a.Daten;
            var stand = Liste(d, "Protokolle").FirstOrDefault(p => Text(p, "Name") == protokoll);
            JsonElement[] gruppen = [.. Liste(d, "Gruppen").Concat(Liste(d, "Weitere")).Where(g => Text(g, "Protokoll") == protokoll && Zahl(g, "Anzahl") > 0)];
            var bis = Bis(a);
            if (bis <= ab || (stand.ValueKind == JsonValueKind.Undefined && gruppen.Length == 0)) continue;
            var zeit = Zeitraum(d, stand, ab, bis);
            var genau = gruppen.All(g => Genau(g) is not null);
            var beginn = Zeit(d, "Von") is { } von && von < bis ? von : bis.AddDays(-Math.Clamp(Zahl(d, "TageGewaehlt"), 1, HoechstensTage));
            var spanne = zeit ?? new(beginn, bis);
            if (!genau && teile.Any(t => Ueberschneidet(t.Spanne, spanne))) { weg.Add(Als(bis)); continue; }
            teile.Add(new(d, stand, zeit, spanne, beginn, genau, SeitStart(stand, d)));
        }
        return teile;
    }

    private static DateTime Bis(Abend a) => Zeit(a.Daten, "Bis") ?? DateTime.Parse(a.Beginn, CultureInfo.InvariantCulture);

    private static bool Ueberschneidet(Lesezeit a, Lesezeit b) => a.Von < b.Bis && b.Von < a.Bis;

    private static Lesezeit? Zeitraum(JsonElement daten, JsonElement protokoll, DateTime ab, DateTime bis)
    {
        if (!Wahr(protokoll, "Lesbar") || Zeit(protokoll, "AeltesterEintrag") is not { } von) return null;
        // Was vor dem Start steht, stammt dann aus dem Abbild. Der Sammler rundet die Tage auf Zehntel
        DateTime? gelesen = Feld(protokoll, "TageGelesen") is { ValueKind: JsonValueKind.Number } t && t.GetDouble() is >= 0 and < 1000 and var tage ? bis.AddDays(-tage - 0.05) : null;
        foreach (var z in new[] { Zeit(daten, "Von"), Wahr(protokoll, "SeitStart") ? Zeit(daten, "LetzterStart") : null, gelesen, ab }) if (z > von) von = z.Value;
        return von < bis ? new(von, bis) : null;
    }

    /// <summary>Ohne Angabe je Stunde genügen die Zeitpunkte, solange der Sammler alle nannte.</summary>
    private static IReadOnlyDictionary<DateTime, int>? Genau(JsonElement g) =>
        JeStunde(g) ?? (Zeitpunkte(g) is { } z && z.Length == Zahl(g, "Anzahl") ? z.GroupBy(Stunde).ToDictionary(h => h.Key, h => h.Count()) : null);

    // ---------- Zusammenzählen ----------

    private static JsonObject Protokoll(string name, List<Teil> teile)
    {
        var zeiten = Vereint(teile.Select(t => t.Zeit));
        var kurz = teile.Select(t => Text(t.Stand, "Grund")).FirstOrDefault(g => g.StartsWith(Gekuerzt, StringComparison.Ordinal));
        var lesbar = teile.Any(t => Wahr(t.Stand, "Lesbar"));
        return new()
        {
            ["Name"] = name, ["Lesbar"] = lesbar, ["Grund"] = kurz ?? (lesbar ? "" : teile.Select(t => Text(t.Stand, "Grund")).FirstOrDefault() ?? "Im gewählten Zeitraum nicht gelesen"),
            ["AeltesterEintrag"] = zeiten.Count > 0 ? Als(zeiten[0].Von) : null, ["TageGelesen"] = zeiten.Count > 0 ? Tage(zeiten) : null,
            ["SeitStart"] = zeiten.Count > 0 && teile.First(t => t.Zeit is not null).SeitStart, // Der neuste Stand gilt
            ["VorStart"] = teile.Select(t => Zahl(t.Stand, "VorStart")).DefaultIfEmpty().Max(),
            ["Lesezeiten"] = new JsonArray([.. zeiten.Select(z => new JsonObject { ["Von"] = Als(z.Von), ["Bis"] = Als(z.Bis) })]),
        };
    }

    private static double Tage(IEnumerable<Lesezeit> zeiten) => Math.Round(zeiten.Sum(z => (z.Bis - z.Von).TotalDays), 1); // Zehntel wie im Sammler

    private static List<Lesezeit> Vereint(IEnumerable<Lesezeit?> zeiten)
    {
        var vereint = new List<Lesezeit>();
        foreach (var z in zeiten.OfType<Lesezeit>().OrderBy(z => z.Von))
        {
            if (vereint.Count > 0 && z.Von <= vereint[^1].Bis) { if (z.Bis > vereint[^1].Bis) vereint[^1] = vereint[^1] with { Bis = z.Bis }; }
            else vereint.Add(z);
        }
        return vereint;
    }

    private static IEnumerable<JsonObject> Quellen(JsonElement[] neuste, Dictionary<string, List<Teil>> teile)
    {
        static string Schluessel(JsonElement q) => $"{Text(q, "Quelle").ToUpperInvariant()}|{Text(q, "Protokoll")}|{string.Join(',', Liste(q, "Ids").Select(i => i.GetRawText()))}";
        foreach (var q in neuste.SelectMany(d => Liste(d, "Quellen")).DistinctBy(Schluessel))
        {
            var alle = teile.GetValueOrDefault(Text(q, "Protokoll"), []).Select(t => (Teil: t, Quelle: Liste(t.Daten, "Quellen").Where(x => Schluessel(x) == Schluessel(q)).Select(x => (JsonElement?)x).FirstOrDefault()))
                .Where(x => x.Quelle is not null).Select(x => (x.Teil, Quelle: x.Quelle!.Value, Gelesen: Wahr(x.Quelle.Value, "Gelesen"), Grund: Text(x.Quelle.Value, "Grund"))).ToArray();
            var gelesen = alle.Any(x => x.Gelesen);
            // Gab es die Quelle an einem Abend nicht, konnte sie auch nichts melden
            var zeiten = Vereint(alle.Where(x => x.Gelesen || NichtVorhanden.Contains(x.Grund)).Select(x => x.Teil.Zeit));
            var aus = JsonObject.Create(q)!;
            aus["Gelesen"] = gelesen;
            aus["Grund"] = gelesen ? alle.Where(x => x.Gelesen).Select(x => x.Grund).FirstOrDefault(g => g.StartsWith(Abgeschnitten, StringComparison.Ordinal)) ?? alle.Where(x => x.Gelesen).Select(x => x.Grund).FirstOrDefault(g => g.Length > 0) ?? ""
                : alle.Select(x => x.Grund).FirstOrDefault(g => g.Length > 0 && !NichtVorhanden.Contains(g)) ?? alle.Select(x => x.Grund).FirstOrDefault() ?? "Im gewählten Zeitraum nicht gelesen";
            if (gelesen) aus["TageGelesen"] = Tage(zeiten);
            if (gelesen && alle[0] is { Gelesen: false } letzte && !NichtVorhanden.Contains(letzte.Grund)) aus["ZuletztNichtGelesen"] = letzte.Grund;
            yield return aus;
        }
    }

    private static IEnumerable<JsonObject> Gruppen(string feld, Dictionary<string, List<Teil>> teile, DateTime ab)
    {
        foreach (var (protokoll, liste) in teile)
        {
            var gruppen = new Dictionary<string, Zaehler>();
            Lesezeit[] ungenau = [.. liste.Where(t => !t.Genau).Select(t => t.Spanne)];
            foreach (var t in liste)
            {
                // Diese Stunden zählt schon ein Abend, von dem nur die Summe bekannt ist
                bool Frei(DateTime zeit) => zeit >= ab && (!t.Genau || !ungenau.Any(u => Stunde(u.Von) <= Stunde(zeit) && zeit < u.Bis));
                foreach (var g in Liste(t.Daten, feld).Where(g => Text(g, "Protokoll") == protokoll && Zahl(g, "Anzahl") > 0).GroupBy(Schluessel))
                    Zaehle(gruppen.TryGetValue(g.Key, out var z) ? z : gruppen[g.Key] = new(Kopf(g.First())), [.. g], t.Beginn, Frei);
            }
            foreach (var z in gruppen.Values) if (Fertig(z) is { } fertig) yield return fertig;
        }
    }

    /// <summary>Alles ausser den Zählern macht eine Gruppe aus, auch Felder, die ein späterer Sammler dazunimmt.</summary>
    private static string Schluessel(JsonElement g) => string.Join('\n', g.EnumerateObject().Where(p => !Zaehlfelder.Contains(p.Name)).OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => $"{p.Name}={p.Value.GetRawText()}"));

    private static JsonObject Kopf(JsonElement g)
    {
        var kopf = JsonObject.Create(g)!;
        foreach (var f in Zaehlfelder) kopf.Remove(f);
        return kopf;
    }

    private static void Zaehle(Zaehler z, JsonElement[] gruppen, DateTime beginn, Func<DateTime, bool> frei)
    {
        var stunden = new Dictionary<DateTime, int>();
        foreach (var g in gruppen)
        {
            var bekannt = Genau(g);
            DateTime[] punkte = [.. Zeitpunkte(g).Where(frei)];
            foreach (var (h, n) in bekannt ?? punkte.GroupBy(Stunde).ToDictionary(x => x.Key, x => x.Count())) if (frei(h)) stunden[h] = Summe([stunden.GetValueOrDefault(h), n]);
            // Nur die Summe ist bekannt. Reicht sie vor den Zeitraum zurück, zählt bloss, was sicher darin liegt. «Ab» ist die volle Stunde, darum eine Stunde Nachsicht
            if (bekannt is null)
            {
                var (erste, letzte) = (Zeit(g, "Erste"), Zeit(g, "Letzte"));
                var ganz = erste is { } von ? frei(von) : frei(beginn.AddHours(1));
                var rest = ganz ? Zahl(g, "Anzahl") - punkte.Length : punkte.Length == 0 && letzte is { } sicher && frei(sicher) ? 1 : 0;
                if (rest > 0 && letzte is { } am && (rest == 1 || am.Date == erste?.Date)) z.Ohne[am.Date] = Summe([z.Ohne.GetValueOrDefault(am.Date), rest]);
                else if (rest > 0) z.OhneTag = Summe([z.OhneTag, rest]);
            }
            foreach (var p in punkte.GroupBy(p => p)) z.Zeitpunkte[p.Key] = Math.Max(z.Zeitpunkte.GetValueOrDefault(p.Key), p.Count());
            z.Benutzer = Math.Max(z.Benutzer, Zahl(g, "AnzahlBenutzer"));
            z.Millisekunden = Math.Max(z.Millisekunden, Zahl(g, "MaxMillisekunden"));
            if (Zeit(g, "Erste") is { } e && frei(e) && !(e > z.Erste)) z.Erste = e;
            if (Zeit(g, "Letzte") is { } l && frei(l) && !(l < z.Letzte)) z.Letzte = l;
        }
        foreach (var (h, n) in stunden) z.Stunden[h] = Math.Max(z.Stunden.GetValueOrDefault(h), n);
    }

    private static JsonObject? Fertig(Zaehler z)
    {
        var anzahl = Summe([.. z.Stunden.Values, .. z.Ohne.Values, z.OhneTag]);
        if (anzahl == 0) return null;
        var aus = z.Kopf;
        aus["Anzahl"] = anzahl;
        aus["AnzahlBenutzer"] = z.Benutzer;
        aus["MaxMillisekunden"] = z.Millisekunden;
        var erste = z.Erste;
        if (z.Stunden.Count > 0 && z.Stunden.First().Key is var h && !(erste < h.AddHours(1))) erste = z.Zeitpunkte.Keys.Where(t => Stunde(t) == h).DefaultIfEmpty(h).Min();
        aus["Erste"] = erste is { } e ? Als(e) : null;
        aus["Letzte"] = z.Letzte is { } l ? Als(l) : null;
        aus["Zeitpunkte"] = Zeiten(z.Zeitpunkte.OrderByDescending(p => p.Key).SelectMany(p => Enumerable.Repeat(p.Key, p.Value)).Take(HoechstensZeitpunkte));
        aus["JeStunde"] = Zahlen(z.Stunden.Select(x => (x.Key.ToString(Stundenformat, CultureInfo.InvariantCulture), x.Value)));
        aus["JeTag"] = Zahlen(z.Stunden.Select(x => (Tag: x.Key.Date, x.Value)).Concat(z.Ohne.Select(x => (Tag: x.Key, x.Value))).GroupBy(x => x.Tag).OrderBy(x => x.Key)
            .Select(x => (x.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Summe(x.Select(y => y.Value)))));
        return aus;
    }

    private static JsonObject Laeufe(JsonElement[] neuste, DateTime ab)
    {
        JsonElement[] gelesen = [.. neuste.Select(d => Feld(d, "Richtlinienlaeufe")).OfType<JsonElement>().Where(l => Wahr(l, "Gelesen"))];
        DateTime[] beginn = [.. gelesen.Select(l => Zeit(l, "AeltesterEintrag")).OfType<DateTime>()];
        return new()
        {
            ["Gelesen"] = gelesen.Length > 0, ["Grund"] = gelesen.Length > 0 ? "" : neuste.Select(d => Feld(d, "Richtlinienlaeufe") is { } l ? Text(l, "Grund") : "").First(),
            ["AeltesterEintrag"] = beginn.Length > 0 ? Als(beginn.Min() is var b && b > ab ? b : ab) : null,
            ["Zeitpunkte"] = Zeiten(gelesen.SelectMany(l => Zeitpunkte(l)).Where(z => z >= ab).Distinct().OrderDescending()),
        };
    }

    // ---------- Schreiben ----------

    private static string Als(DateTime zeit) => zeit.ToString(Zeitformat, CultureInfo.InvariantCulture);
    private static JsonArray Zeiten(IEnumerable<DateTime> zeiten) => new([.. zeiten.Select(z => (JsonNode)Als(z))]);
    private static JsonArray Texte(IEnumerable<string> texte) => new([.. texte.Distinct().Select(t => (JsonNode)t)]);
    private static JsonObject Zahlen(IEnumerable<(string Name, int Wert)> zahlen) => new(zahlen.Select(z => KeyValuePair.Create(z.Name, (JsonNode?)z.Wert)));
    private static JsonNode? Kopie(JsonElement e, string feld) => Feld(e, feld) is { } f ? f.ValueKind == JsonValueKind.Array ? JsonArray.Create(f) : JsonNode.Parse(f.GetRawText()) : null;
}
