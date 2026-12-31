using System.Globalization;
using System.Text.Json;

namespace AssessmentAssistent.Regeln;

/// <summary>«Direkt» führt zu «wahrscheinlich beteiligt». «Indirekt» steht dabei, reicht allein aber nicht. «Offen» und «Keiner» sagen, was nicht erkennbar ist oder fehlt.</summary>
public enum Hinweisart { Direkt, Indirekt, Offen, Keiner }

public sealed record Hinweis(Hinweisart Art, string Text);

/// <summary>Ein Add-in mit mindestens einem direkten Hinweis. Beteiligt, nie bewiesen.</summary>
public sealed record Verdacht(string Name, string Datei, string Version, string Hersteller, IReadOnlyList<Hinweis> Hinweise);

public sealed record Workerzeile(string System, int Abstuerze, string Addin, string Office, string Windows);

/// <param name="Offen">Hinweise, die zu keinem Verdächtigen gehören.</param>
/// <param name="VergleichAddin">Das Add-in, dessen Version der Vergleich zeigt. Leer, wenn keines auffällt.</param>
/// <param name="OhneVergleich">Warum kein Vergleich möglich ist. Sonst leer.</param>
public sealed record Eingrenzungsbild(string Programm, IReadOnlyList<Verdacht> Verdaechtige, IReadOnlyList<Hinweis> Offen, IReadOnlyList<Workerzeile> Vergleich,
    string VergleichAddin, string OhneVergleich, IReadOnlyList<string> Schritte);

/// <summary>Grenzt ein, warum Outlook abstürzt. Reine Logik: Sie sammelt Hinweise und nennt nie eine bewiesene Ursache.</summary>
public static class Eingrenzung
{
    private const string Outlookdatei = "OUTLOOK.EXE", AbsturzQuelle = "Application Error", AddinQuelle = "Outlook", Fehlt = "fehlt", Dotnet = "mscoree.dll", DotnetCode = "0xE0434352";
    /// <summary>Erfahrungswert fleXunite: So viele Tage nach einer Installation gilt ein erster Absturz als auffällig nah.</summary>
    private const int TageNachInstallation = 7;
    private const int HoechstensModule = 3, HoechstensUnterschiede = 4;
    private static readonly string[] Windowsmodule = ["ntdll.dll", "kernel32.dll", "kernelbase.dll"];
    private static readonly StringComparer Egal = StringComparer.OrdinalIgnoreCase;

    private sealed record Absturz(string Modul, string Code, string ModulVersion, int Anzahl, DateTime? Erster, DateTime[] Zeitpunkte);
    private sealed record Eintrag(string ProgId, string Name, string Datei, string Grund, int Anzahl);
    private sealed record Programm(string Version, string Hersteller, DateOnly? Am);

    /// <summary>Was ein Worker zu Outlook sagt.</summary>
    private sealed record Stand(SystemDaten Quelle, Absturz[] Abstuerze, Eintrag[] Geladen, Eintrag[] Abgeschaltet, (string Datei, string Version, string Hersteller)[] Dateien, Programm[] Programme,
        string Office, string Windows, DateTime? LiestAb, bool GeladenUnlesbar, int AbgeschaltetUnlesbar)
    {
        public string Name => Quelle.System;
        public int Anzahl => Summe(Abstuerze.Select(a => a.Anzahl));
        public DateTime? Erster => Abstuerze.Min(a => a.Erster);
    }

    /// <summary>Ein Add-in über alle Worker. Schreiben mehrere Add-ins dieselbe Datei, sind sie von aussen nicht zu unterscheiden.</summary>
    private sealed record Addin(string Name, string Datei, string[] ProgIds);

    public static Eingrenzungsbild? Outlook(IReadOnlyList<SystemDaten> worker)
    {
        Stand[] alle = [.. worker.Where(s => s.Daten.ContainsKey(Ereignisse.Bereich)).Select(Lies).OrderByDescending(s => s.Anzahl).ThenBy(s => s.Name, StringComparer.Ordinal)];
        Stand[] mit = [.. alle.Where(s => s.Anzahl > 0)];
        if (mit.Length == 0) return null;
        var genug = Ereignisse.LangeGenug([new(AbsturzQuelle, 1000)], [.. alle.Where(s => s.Anzahl == 0).Select(s => s.Quelle)]);
        Stand[] ohne = [.. alle.Where(s => genug.Contains(s.Quelle))];
        var ohneVergleich = ohne.Length > 0 ? "" : mit.Length == alle.Length ? "Kein Worker ohne Abstürze" : "Worker ohne Abstürze sind zu kurz gelesen";

        var addins = Addins(alle);
        var gesamt = Summe(mit.Select(s => s.Anzahl));
        var verdaechtig = addins.Select(a => (Addin: a, Treffer: AbstuerzeVon(a, mit), Abgeschaltet: Abschaltungen(a, alle, "Absturz")))
            .Where(x => x.Treffer.Length > 0 || x.Abgeschaltet > 0)
            .OrderByDescending(x => Summe(x.Treffer.Select(t => t.Anzahl))).ThenByDescending(x => x.Abgeschaltet).ThenBy(x => x.Addin.Name, StringComparer.Ordinal).ToArray();
        Verdacht[] verdacht = [.. verdaechtig.Select(x => new Verdacht(x.Addin.Name, x.Addin.Datei, Haeufigste(mit.Select(s => Version(x.Addin, s))), Haeufigste(mit.Concat(ohne).Select(s => Hersteller(x.Addin, s))),
            [.. Direkte(x.Treffer, x.Abgeschaltet, gesamt), .. Texte(VersionNurMitAbstuerzen(x.Addin, mit, ohne), Installation(x.Addin, mit))]))];

        var uebrige = addins.Except(verdaechtig.Select(x => x.Addin)).ToArray();
        var unterschiede = uebrige.Select(a => (Addin: a, Text: Unterschied(a, mit, ohne))).Where(x => x.Text is not null).ToArray();
        string?[] indirekt = [.. unterschiede.Select(x => x.Text), .. uebrige.Select(a => Installation(a, mit) is { } t ? $"«{a.Name}»: {t}" : null),
            NurMitAbstuerzen("Office", s => s.Office, mit, ohne), NurMitAbstuerzen("Windows", s => s.Windows, mit, ohne)];
        Hinweis[] offen = [.. Module(mit, alle, addins, gesamt, verdacht.Length == 0), .. AusDotnet(mit), .. Unklar(uebrige, mit, alle, verdacht.Length == 0), .. Texte([.. indirekt.Where(t => t is not null).Take(HoechstensUnterschiede)])];

        var imVergleich = verdaechtig.Length > 0 ? verdaechtig[0].Addin : unterschiede.Length > 0 ? unterschiede[0].Addin : null;
        return new(Outlookdatei, verdacht, offen, ohneVergleich.Length > 0 ? [] : [.. mit.Concat(ohne).Select(s => new Workerzeile(s.Name, s.Anzahl, imVergleich is null ? "" : Anzeige(imVergleich, s), s.Office, s.Windows))],
            imVergleich?.Name ?? "", ohneVergleich, Schritte([.. verdaechtig.Select(x => x.Addin)], imVergleich, mit, ohne));
    }

    // ---------- Hinweise ----------

    private static IEnumerable<Hinweis> Direkte(Absturz[] treffer, int abgeschaltet, int gesamt)
    {
        var anzahl = Summe(treffer.Select(t => t.Anzahl));
        if (anzahl > 0)
        {
            var code = treffer.Where(t => t.Code.Length > 0).GroupBy(t => t.Code, Egal).OrderByDescending(g => Summe(g.Select(t => t.Anzahl))).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault()?.Key;
            yield return new(Hinweisart.Direkt, $"{Anteil(anzahl, gesamt)} die Datei dieses Add-ins{(code is null ? "" : $", Code {code}{Bedeutung(code)}")}.");
        }
        if (abgeschaltet > 0) yield return new(Hinweisart.Direkt, $"Outlook hat das Add-in {abgeschaltet}-mal abgeschaltet, Grund: Absturz.");
    }

    private static string Bedeutung(string code) => code.ToUpperInvariant() switch { "0XC0000005" => " (Speicherzugriffsfehler)", "0XC0000374" => " (beschädigter Speicher)", _ => "" };

    private static string Anteil(int anzahl, int gesamt) => $"{anzahl} von {gesamt} {(gesamt == 1 ? "Absturz" : "Abstürzen")} {(anzahl == 1 ? "nennt" : "nennen")}";

    /// <summary>Module, die zu keinem Add-in führen.</summary>
    private static IEnumerable<Hinweis> Module(Stand[] mit, Stand[] alle, Addin[] addins, int gesamt, bool ursacheOffen) => mit.SelectMany(s => s.Abstuerze)
        .Where(a => !addins.Any(x => Egal.Equals(x.Datei, a.Modul)))
        .GroupBy(a => a.Modul, Egal).Select(g => (Modul: g.Key, Anzahl: Summe(g.Select(a => a.Anzahl)))).OrderByDescending(g => g.Anzahl).ThenBy(g => g.Modul, StringComparer.Ordinal).Take(HoechstensModule)
        .Select(g =>
        {
            var menge = g.Anzahl == gesamt && gesamt > 1 ? "Alle Abstürze nennen" : Anteil(g.Anzahl, gesamt);
            return new Hinweis(Hinweisart.Offen, g.Modul.Length == 0 ? $"{menge} kein Modul."
                : Windowsmodule.Contains(g.Modul, Egal) ? $"{menge} {g.Modul}. Das gehört zu Windows und {(ursacheOffen ? "ist laut Microsoft oft nur das Opfer eines anderen Moduls" : "zeigt die Ursache oft nicht")}."
                : Egal.Equals(g.Modul, Dotnet) ? $"{menge} {g.Modul}. Darüber laufen Add-ins mit .NET, welches es war, bleibt offen."
                : $"{menge} {g.Modul}. {OhneAddin(alle, addins)}");
        });

    /// <summary>Ohne Dateinamen lässt sich nicht sagen, dass eine Datei zu keinem Add-in gehört.</summary>
    private static string OhneAddin(Stand[] alle, Addin[] addins)
    {
        var geladen = alle.SelectMany(s => s.Geladen).ToLookup(e => e.ProgId, Egal);
        var ohne = geladen.Count(g => g.All(e => e.Datei.Length == 0));
        return ohne == 0 ? "Zu dieser Datei ist kein Add-in protokolliert."
            : ohne == geladen.Count ? "Die Dateinamen der Add-ins fehlen, deshalb bleibt offen, ob sie zu einem gehört. Mit Sammler 1.11 oder neuer neu lesen."
            : $"Zu dieser Datei ist kein Add-in protokolliert, bei {ohne} {(ohne == 1 ? "Add-in" : "Add-ins")} fehlt aber der Dateiname.";
    }

    /// <summary>Ein Fehler von .NET im selben Augenblick zeigt, dass im Prozess .NET-Code lief. Outlook selbst braucht dafür ein Add-in.</summary>
    private static IEnumerable<Hinweis> AusDotnet(Stand[] mit)
    {
        const string Folge = "In Outlook lief also .NET-Code, etwa ein Add-in. Welches, bleibt offen.";
        string Von(int anzahl, int bekannt) => $"Bei {anzahl} von {bekannt} {(bekannt == 1 ? "Absturz" : "Abstürzen")}";
        var gemeldet = mit.Select(s => Ereignisse.Dotnetfehler(s.Quelle, Outlookdatei, [.. s.Abstuerze.SelectMany(a => a.Zeitpunkte)])).Where(d => d.Anzahl > 0).ToArray();
        if (gemeldet.Length > 0)
        {
            var arten = string.Join(", ", gemeldet.SelectMany(d => d.Fehler.Split(", ", StringSplitOptions.RemoveEmptyEntries)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Take(HoechstensModule));
            // Der Sammler nennt je Eintrag höchstens die letzten 20 Zeitpunkte
            int bekannt = mit.Sum(s => s.Abstuerze.Sum(a => a.Zeitpunkte.Length)), n = Summe(gemeldet.Select(d => d.Anzahl));
            yield return new(Hinweisart.Offen, $"{(bekannt > 1 && bekannt < Summe(mit.Select(s => s.Anzahl)) ? $"Bei {n} von den letzten {bekannt} Abstürzen" : Von(n, bekannt))} meldete .NET innert 1 Minute einen Fehler{(arten.Length > 0 ? $" ({arten})" : "")}. {Folge}");
        }
        else if (Summe(mit.SelectMany(s => s.Abstuerze).Where(a => Egal.Equals(a.Code, DotnetCode)).Select(a => a.Anzahl)) is > 0 and var mitCode)
            yield return new(Hinweisart.Offen, $"{Von(mitCode, Summe(mit.Select(s => s.Anzahl)))} steht der Code {DotnetCode} für einen Fehler in .NET. {Folge}");
    }

    /// <summary>Was Outlook selbst zu seinen Add-ins sagt, oder dass es nichts sagt.</summary>
    private static IEnumerable<Hinweis> Unklar(Addin[] uebrige, Stand[] mit, Stand[] alle, bool ursacheOffen)
    {
        if (mit.All(s => s.Geladen.Length == 0)) yield return new(Hinweisart.Offen, mit.Any(s => s.GeladenUnlesbar) ? "Outlook hat seine Add-ins gemeldet, der Text war aber nicht lesbar." : "Add-ins nicht protokolliert: Auf den Workern mit Abstürzen hat Outlook keine Add-ins gemeldet.");
        var unklar = uebrige.Select(a => (a.Name, Anzahl: Abschaltungen(a, alle, "nicht eingeordnet") + Abschaltungen(a, alle, ""))).Where(x => x.Anzahl > 0).OrderByDescending(x => x.Anzahl).ThenBy(x => x.Name, StringComparer.Ordinal).ToArray();
        foreach (var (name, anzahl) in unklar.Take(HoechstensModule)) yield return new(Hinweisart.Offen, $"Outlook hat «{name}» {anzahl}-mal abgeschaltet. Ob wegen eines Absturzes, ist nicht erkennbar.");
        var unlesbar = Summe(alle.Select(s => s.AbgeschaltetUnlesbar));
        if (unlesbar > 0) yield return new(Hinweisart.Offen, $"Outlook hat {unlesbar}-mal ein Add-in abgeschaltet. Welches und warum, ist nicht erkennbar.");
        if (ursacheOffen && unklar.Length == 0 && unlesbar == 0 && mit.All(s => Ereignisse.IstGelesen(new(AddinQuelle, 59), s.Quelle))) yield return new(Hinweisart.Keiner, "Outlook hat kein Add-in wegen eines Absturzes abgeschaltet.");
    }

    private static IEnumerable<Hinweis> Texte(params string?[] texte) => texte.OfType<string>().Select(t => new Hinweis(Hinweisart.Indirekt, t));

    /// <summary>Gilt nur, wenn jeder Worker mit Abstürzen das Add-in hat und seine Version auf keinem ohne Abstürze vorkommt.</summary>
    private static string? VersionNurMitAbstuerzen(Addin a, Stand[] mit, Stand[] ohne)
    {
        if (Verteilung(a, mit, ohne) is not { } v) return null;
        if (v.Ohne.Length == 0) return "Das Add-in lädt nur auf den Workern mit Abstürzen.";
        return v.Mit.Contains("") ? null : $"Nur die Worker mit Version {string.Join(" oder ", v.Mit)} stürzen ab. Die mit {string.Join(" oder ", v.Ohne)} nicht.";
    }

    private static string? Unterschied(Addin a, Stand[] mit, Stand[] ohne)
    {
        if (Verteilung(a, mit, ohne) is not { } v) return null;
        if (v.Ohne.Length == 0) return $"Ein Unterschied: «{a.Name}» lädt nur auf den Workern mit Abstürzen.";
        return v.Mit.Contains("") ? null : $"Ein Unterschied: «{a.Name}» läuft nur auf den Workern mit Abstürzen in Version {string.Join(" oder ", v.Mit)}.";
    }

    /// <summary>Versionen auf den Workern mit und ohne Abstürze. Null, wenn sie sich überschneiden oder ein Worker nichts dazu sagt.</summary>
    private static (string[] Mit, string[] Ohne)? Verteilung(Addin a, Stand[] mit, Stand[] ohne)
    {
        if (ohne.Length == 0 || !mit.All(s => Hat(a, s)) || ohne.Any(s => s.Geladen.Length == 0)) return null;
        string[] V(IEnumerable<Stand> staende) => [.. staende.Where(s => Hat(a, s)).Select(s => Version(a, s)).Distinct(Egal).Order(StringComparer.Ordinal)];
        var (vMit, vOhne) = (V(mit), V(ohne));
        if (vOhne.Contains("") || vMit.Any(m => vOhne.Any(o => GleicheVersion(m, o)))) return null;
        return (vMit, vOhne);
    }

    private static string? NurMitAbstuerzen(string was, Func<Stand, string> wert, Stand[] mit, Stand[] ohne)
    {
        if (ohne.Length == 0 || mit.Concat(ohne).Any(s => wert(s).Length == 0)) return null;
        string[] versionen = [.. mit.Select(wert).Distinct(Egal).Order(StringComparer.Ordinal)];
        return versionen.Length != 1 || ohne.Any(s => Egal.Equals(wert(s), versionen[0])) ? null : $"Ein Unterschied: {was} {versionen[0]} läuft nur auf den Workern mit Abstürzen.";
    }

    /// <summary>Reicht das Protokoll nicht bis zur Installation zurück, ist der erste gelesene Absturz vielleicht nicht der erste.</summary>
    private static string? Installation(Addin a, Stand[] mit)
    {
        var erster = mit.Where(s => s.Erster is not null).OrderBy(s => s.Erster).ThenBy(s => s.Name, StringComparer.Ordinal).FirstOrDefault();
        if (erster is null || !Hat(a, erster) || erster.LiestAb is not { } ab || Version(a, erster) is not { Length: > 0 } version || Hersteller(a, erster) is not { Length: > 0 } hersteller) return null;
        var tag = DateOnly.FromDateTime(erster.Erster!.Value);
        var am = erster.Programme.Where(p => Egal.Equals(p.Hersteller, hersteller) && GleicheVersion(p.Version, version)).Max(p => p.Am);
        return am is { } d && d >= DateOnly.FromDateTime(ab) && d <= tag && tag.DayNumber - d.DayNumber <= TageNachInstallation
            ? string.Create(CultureInfo.InvariantCulture, $"Version {version} kam am {d:dd.MM.yyyy}, der erste Absturz am {tag:dd.MM.yyyy}.") : null;
    }

    private static string[] Schritte(Addin[] verdaechtig, Addin? auffaellig, Stand[] mit, Stand[] ohne)
    {
        if (verdaechtig.Length == 0)
        {
            const string sicher = "Outlook im abgesicherten Modus starten, dort laden keine Add-ins.";
            return [.. auffaellig is null ? new[] { sicher } : [$"«{auffaellig.Name}» auf einem Worker abschalten und beobachten.", "Ohne Besserung: " + sicher],
                "Stürzt es auch so ab, liegt es nicht an einem Add-in: Office reparieren oder aktualisieren.", "Bleibt es offen: Speicherabbild erstellen."];
        }
        var ersatz = VersionNurMitAbstuerzen(verdaechtig[0], mit, ohne) is null ? [] : ohne.Select(s => Version(verdaechtig[0], s)).Where(v => v.Length > 0).Distinct(Egal).ToArray();
        return
        [
            verdaechtig.Length == 1 ? "Add-in auf einem Worker abschalten und beobachten, ob Outlook weiter abstürzt."
                : $"Add-ins einzeln auf einem Worker abschalten, zuerst «{verdaechtig[0].Name}», und beobachten, ob Outlook weiter abstürzt.",
            ersatz.Length == 1 && verdaechtig.Length == 1 ? $"Hören die Abstürze auf: auf {ersatz[0]} zurück oder beim Hersteller eine neuere Version holen." : "Hören die Abstürze auf: beim Hersteller eine neuere Version holen.",
            "Sonst Office aktualisieren und das nächste Add-in prüfen.", "Bleibt es offen: Speicherabbild für den Hersteller erstellen.",
        ];
    }

    // ---------- Add-ins ----------

    private static Addin[] Addins(Stand[] alle)
    {
        var eintraege = alle.SelectMany(s => s.Geladen.Concat(s.Abgeschaltet)).Where(e => e.ProgId.Length > 0).ToArray();
        return [.. eintraege.GroupBy(e => e.ProgId, Egal)
            .Select(g => (ProgId: g.Key, Name: Haeufigste(g.Select(e => e.Name)) is { Length: > 0 } n ? n : g.Key, Datei: Haeufigste(g.Select(e => e.Datei).Where(IstEigene))))
            .GroupBy(a => a.Datei.Length > 0 ? a.Datei : "\n" + a.ProgId, Egal)
            .Select(g => new Addin(string.Join(", ", g.Select(a => a.Name).Distinct(Egal).Order(StringComparer.Ordinal).Take(3)), g.First().Datei, [.. g.Select(a => a.ProgId)]))
            .OrderBy(a => a.Name, StringComparer.Ordinal)];
    }

    /// <summary>Add-ins mit .NET melden oft die Datei von Windows, die sie lädt.</summary>
    private static bool IstEigene(string datei) => datei.Length > 0 && !Egal.Equals(datei, Dotnet) && !Windowsmodule.Contains(datei, Egal);

    private static bool Hat(Addin a, Stand s) => s.Geladen.Concat(s.Abgeschaltet).Any(e => a.ProgIds.Contains(e.ProgId, Egal)) || AbstuerzeVon(a, [s]).Length > 0;
    private static Absturz[] AbstuerzeVon(Addin a, Stand[] staende) => a.Datei.Length == 0 ? [] : [.. staende.SelectMany(s => s.Abstuerze).Where(x => Egal.Equals(x.Modul, a.Datei))];
    private static int Abschaltungen(Addin a, Stand[] alle, string grund) => Summe(alle.SelectMany(s => s.Abgeschaltet).Where(e => a.ProgIds.Contains(e.ProgId, Egal) && e.Grund == grund).Select(e => e.Anzahl));

    private static string Version(Addin a, Stand s) => a.Datei.Length == 0 ? ""
        : Haeufigste(s.Dateien.Where(d => Egal.Equals(d.Datei, a.Datei)).Select(d => d.Version)) is { Length: > 0 } v ? v : Haeufigste(AbstuerzeVon(a, [s]).Select(x => x.ModulVersion));
    private static string Hersteller(Addin a, Stand s) => a.Datei.Length == 0 ? "" : Haeufigste(s.Dateien.Where(d => Egal.Equals(d.Datei, a.Datei)).Select(d => d.Hersteller));
    private static string Anzeige(Addin a, Stand s) => Hat(a, s) ? Version(a, s) : s.Geladen.Length > 0 ? Fehlt : "";

    /// <summary>3.1.0 und 3.1.0.0 sind dieselbe Version.</summary>
    private static bool GleicheVersion(string a, string b)
    {
        static string Kurz(string v) { while (v.EndsWith(".0", StringComparison.Ordinal)) v = v[..^2]; return v; }
        return Kurz(a) == Kurz(b);
    }

    private static string Haeufigste(IEnumerable<string> werte) => werte.Where(w => w.Length > 0).GroupBy(w => w, Egal).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault()?.Key ?? "";

    private static int Summe(IEnumerable<int> zahlen) => Ereignisse.Summe(zahlen);

    // ---------- Lesen ----------

    private static Stand Lies(SystemDaten s)
    {
        var daten = s.Daten[Ereignisse.Bereich];
        JsonElement[] gruppen = [.. Ereignisse.Liste(daten, "Gruppen").Where(g => Zahl(g, "Anzahl") > 0)];
        IEnumerable<JsonElement> Von(string quelle, int id) => gruppen.Where(g => Egal.Equals(Text(g, "Quelle"), quelle) && Zahl(g, "Id") == id);
        // Ohne ProgID war der Text der Meldung nicht lesbar
        var (geladen, abgeschaltet) = (Eintraege(45), Eintraege(59));
        Eintrag[] Eintraege(int id) => [.. Von(AddinQuelle, id).Select(g => new Eintrag(Text(g, "Programm"), Text(g, "Name"), Text(g, "Datei"), Text(g, "Grund"), Zahl(g, "Anzahl")))];
        var version = s.Daten.TryGetValue("version", out var v) ? v : default;
        string Aus(string bereich, string feld) => Ereignisse.Feld(version, bereich) is { } b ? Text(b, feld) : "";
        var build = Aus("Windows", "Build");
        var tage = Ereignisse.Liste(daten, "Protokolle").Where(p => Text(p, "Name") == "Application").Select(Ereignisse.Tage).FirstOrDefault();
        return new(s,
            [.. Von(AbsturzQuelle, 1000).Where(g => Egal.Equals(Text(g, "Programm"), Outlookdatei)).Select(g => new Absturz(Text(g, "Modul"), Text(g, "Code"), Text(g, "ModulVersion"), Zahl(g, "Anzahl"), Ereignisse.Zeit(g, "Erste"), Ereignisse.Zeitpunkte(g)))],
            [.. geladen.Where(e => e.ProgId.Length > 0)], [.. abgeschaltet.Where(e => e.ProgId.Length > 0)],
            [.. Ereignisse.Liste(daten, "Addins").Select(a => (Text(a, "Datei"), Text(a, "Version"), Text(a, "Hersteller")))],
            [.. Ereignisse.Liste(version, "Programme").Select(p => new Programm(Text(p, "Version"), Text(p, "Hersteller"), DateOnly.TryParseExact(Text(p, "InstalliertAm"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var am) ? am : null))],
            Aus("Office", "VersionToReport"), build.StartsWith("10.0.", StringComparison.Ordinal) ? build[5..] : build,
            Ereignisse.Zeit(daten, "Bis") is { } bis && tage is >= 0 and < 400 ? bis.AddDays(-tage.Value) : null,
            geladen.Any(e => e.ProgId.Length == 0), Summe(abgeschaltet.Where(e => e.ProgId.Length == 0).Select(e => e.Anzahl)));
    }

    private static string Text(JsonElement e, string feld) => Ereignisse.Text(e, feld);
    private static int Zahl(JsonElement e, string feld) => Ereignisse.Zahl(e, feld);
}
