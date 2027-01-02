using System.Text.Json;
using System.Text.Json.Nodes;

namespace AssessmentAssistent.Regeln;

/// <summary>
/// Wertet bedingten Zugriff und Rollen aus Entra ID aus und legt das Ergebnis als Bereich «mandant» neben die gelesenen Daten.
/// Reine Logik. Im Zweifel «Offen» mit Grund, nie «Ja» oder «Nein»: Eine Richtlinie mit Vorbehalt kann genügen oder nicht.
/// </summary>
public static class Mandant
{
    public const string Bereich = "mandant", Einstellungen = "entra", Rollen = "entra-rollen", Anwendungen = "entra-anwendungen";
    internal const string PfadGeheimnisse = Bereich + "/Geheimnisse/", PfadZertifikate = Bereich + "/LangeZertifikate/";
    /// <summary>So lange dürfen Zertifikate von Anwendungen laut Microsoft höchstens gelten.</summary>
    private const int HoechstensTage = 180;
    private const string GlobalerAdministrator = "62e90394-69f5-4237-9190-012177145e10";

    /// <summary>Ab dieser Zahl steht der Befund fest, auch wenn einzelne Angaben fehlen. Gleich wie in ENT-006 bis ENT-009 und ENT-016.</summary>
    private const int VieleAdmins = 5, GenugCloudAdmins = 2, Eines = 1;

    /// <summary>Leer, wenn der Bereich fehlt oder keine Kennung nennt.</summary>
    internal static string? Kennung(IReadOnlyDictionary<string, JsonElement> daten) =>
        daten.TryGetValue(Einstellungen, out var e) && e.ValueKind == JsonValueKind.Object && e.TryGetProperty("MandantId", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() is { Length: > 0 } kennung ? kennung : null;

    /// <param name="hoheRechte">Rollen mit hohen Rechten: Kennung und Name.</param>
    public static SystemDaten Ergaenze(SystemDaten mandant, IReadOnlyDictionary<string, string> hoheRechte)
    {
        var ergebnis = new JsonObject();
        Zugriff(ergebnis, mandant, hoheRechte);
        Inhaber(ergebnis, mandant, hoheRechte);
        Zugangsdaten(ergebnis, mandant);
        return mandant with
        {
            Bereiche = new Dictionary<string, Bereichsstand>(mandant.Bereiche) { [Bereich] = new(Bereichsstand.Gelesen, "", []) },
            Daten = new Dictionary<string, JsonElement>(mandant.Daten) { [Bereich] = JsonSerializer.SerializeToElement(ergebnis) },
        };
    }

    /// <summary>Das Ergebnis hängt davon ab, welche Rollen als Rollen mit hohen Rechten gelten.</summary>
    public static bool NutztRollen(Regel regel) => regel.Pruefung?.Pfade[0].Split('/') is [Bereich, "MfaAdministratoren" or "ResistentAdministratoren" or "Synchronisiert" or "Gaeste" or "Anwendungen" or "Dauerhaft", ..];

    /// <summary>Solche Regeln nennen Ausnahmen von Richtlinien statt Konten, auch wenn sie erfüllt sind.</summary>
    public static bool NenntAusnahmen(Regel regel) => regel.Einzelheiten?.EndsWith("/Ausnahmen", StringComparison.Ordinal) == true;

    private static JsonObject Offen(string grund) => new() { ["Offen"] = grund };
    private static JsonArray Liste(IEnumerable<string> texte) => new([.. texte.Select(t => (JsonNode)t)]);
    private static string Zahl(int n, string eins, string viele) => n == 1 ? $"1 {eins}" : $"{n} {viele}";

    // ---- Bedingter Zugriff ----

    private const string NichtAlleProgramme = "nicht für alle Programme";

    private sealed record Richtlinie(JsonElement E)
    {
        public string Name => $"Richtlinie «{Text(E, "Name")}»";
        public bool Aktiv => Ist("enabled");
        public bool NurBericht => Ist("enabledForReportingButNotEnforced");
        public bool Alle => Schalter(E, "Alle") == true;
        public bool FuerEinzelne => Anzahl("Benutzer") + Anzahl("Gruppen") > 0;
        public string[] Rollen => Texte("Rollen");
        public string[] OhneRollen => Texte("OhneRollen");
        public string[] Programme => Texte("Programme");
        public bool Mehrstufig => Verlangt.Contains("mfa", StringComparer.OrdinalIgnoreCase) || Staerke;
        public bool Sperrt => Verlangt.Contains("block", StringComparer.OrdinalIgnoreCase);
        public bool FuerGeraetecode => Texte("Verfahren").Contains("deviceCodeFlow", StringComparer.OrdinalIgnoreCase);
        public bool FuerUebertragung => Texte("Verfahren").Contains("authenticationTransfer", StringComparer.OrdinalIgnoreCase);
        public bool AlleProgramme => Hat("all") || (Hat("browser") && Hat("mobileAppsAndDesktopClients"));
        public bool FuerEinzelneVerfahren => Texte("Verfahren").Length > 0;

        /// <summary>Lässt nur Verfahren zu, die sich nicht abfischen lassen. Leer, wenn die Richtlinie eine Stärke verlangt, deren Verfahren nicht gelesen sind.</summary>
        public bool? Resistent => Schalter(E, "Resistent") ?? (Staerke ? null : false);
        private string[] Verlangt => Texte("Verlangt");
        private bool Staerke => Schalter(E, "Staerke") == true;
        private bool Ist(string zustand) => Text(E, "Zustand").Equals(zustand, StringComparison.OrdinalIgnoreCase);
        public bool Hat(string programm) => Programme.Contains(programm, StringComparer.OrdinalIgnoreCase);
        private string[] Texte(string feld) => [.. Elemente(E, feld).Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)];
        private int Anzahl(string feld) => E.TryGetProperty(feld, out var w) && w.ValueKind == JsonValueKind.Number && w.TryGetInt32(out var n) ? n : 0;

        /// <summary>Was die Richtlinie auf einen Teil der Anmeldungen einschränkt.</summary>
        public IEnumerable<string> Vorbehalte
        {
            get
            {
                if (Schalter(E, "AlleAnwendungen") != true) yield return "nicht für alle Anwendungen";
                if (Anzahl("OhneAnwendungen") is > 0 and var n) yield return Zahl(n, "Anwendung", "Anwendungen") + " ausgenommen";
                if (Texte("Bedingungen") is { Length: > 0 } b) yield return $"gilt nur eingeschränkt ({string.Join(", ", b)})";
            }
        }

        public IEnumerable<string> VorbehalteMehrstufig
        {
            get
            {
                foreach (var v in Vorbehalte) yield return v;
                if (!AlleProgramme) yield return NichtAlleProgramme;
                if (FuerEinzelneVerfahren) yield return "nur für einzelne Arten der Anmeldung";
                if (Verlangt.Length + (Staerke ? 1 : 0) > 1 && !Text(E, "Verknuepfung").Equals("AND", StringComparison.OrdinalIgnoreCase))
                    yield return "lässt statt der mehrstufigen Anmeldung auch eine andere Vorgabe zu";
            }
        }

        public IEnumerable<string> VorbehalteResistent => Resistent is null ? VorbehalteMehrstufig.Append("die Verfahren ihrer Authentifizierungsstärke sind nicht gelesen") : VorbehalteMehrstufig;

        public bool OhneGruppen => Anzahl("OhneGruppen") > 0;
        public string OffeneGruppen => $"{Name}: nimmt {Zahl(Anzahl("OhneGruppen"), "Gruppe", "Gruppen")} aus. Ihre Mitglieder liest der Sammler nicht";

        public string? Ausnahmen
        {
            get
            {
                List<string> teile = [];
                if (Anzahl("OhneBenutzer") is > 0 and var b) teile.Add($"{b} Benutzer");
                if (Anzahl("OhneGruppen") is > 0 and var g) teile.Add(Zahl(g, "Gruppe", "Gruppen"));
                if (OhneRollen.Length is > 0 and var r) teile.Add(Zahl(r, "Rolle", "Rollen"));
                if (Schalter(E, "OhneGaeste") == true) teile.Add("Gäste");
                return teile.Count == 0 ? null : $"{Name}: ohne {string.Join(", ", teile)}";
            }
        }
    }

    private static void Zugriff(JsonObject ergebnis, SystemDaten mandant, IReadOnlyDictionary<string, string> hoheRechte)
    {
        var grund = Pruefer.BereichFehlt(Einstellungen, mandant);
        var e = grund is null ? mandant.Daten[Einstellungen] : default;
        var warum = grund ?? (mandant.Bereiche[Einstellungen].Grund is { Length: > 0 } g ? g : "Angabe war nicht lesbar");
        var standards = grund is null ? Schalter(e, "Sicherheitsstandards") : null;
        Richtlinie[]? alle = grund is null && e.TryGetProperty("Richtlinien", out var liste) && liste.ValueKind != JsonValueKind.Null
            ? [.. Elemente(e, "Richtlinien").Where(x => x.ValueKind == JsonValueKind.Object).Select(x => new Richtlinie(x))] : null;

        Setze("Grundschutz", _ => true, aktive => aktive.Length > 0 ? ("Ja", []) : ("Nein", []));
        Setze("MfaAdministratoren", r => r.Mehrstufig, aktive => Administratoren(aktive, hoheRechte, r => r.VorbehalteMehrstufig));
        Setze("ResistentAdministratoren", r => r.Mehrstufig && r.Resistent != false, aktive => Administratoren(aktive, hoheRechte, r => r.VorbehalteResistent));
        Setze("MfaAlle", r => r.Mehrstufig, MehrstufigFuerAlle);
        Setze("VeraltetGesperrt", SperrtVeraltete, VeralteteGesperrt);
        Setze("GeraetecodeGesperrt", r => r.Sperrt && r.FuerGeraetecode, aktive => Sperre(aktive, r => r.Vorbehalte.Concat(r.AlleProgramme ? [] : [NichtAlleProgramme]), gruppenErlaubt: true));
        Setze("UebertragungGesperrt", r => r.Sperrt && r.FuerUebertragung, aktive => Sperre(aktive, r => r.Vorbehalte.Concat(r.AlleProgramme ? [] : [NichtAlleProgramme])));
        ergebnis["Umstellung"] = grund is not null ? Offen(warum) : Text(e, "Umstellung").ToLowerInvariant() switch
        {
            "migrationcomplete" => "Abgeschlossen", "migrationinprogress" => "Läuft", "premigration" => "Nicht begonnen",
            _ => Offen("Der Stand der Umstellung der Anmeldeverfahren war nicht lesbar"),
        };
        ergebnis["SmsOderAnruf"] = SmsOderAnruf(e, grund is null, warum);
        Rechte(ergebnis, e, grund is null, warum);

        void Setze(string feld, Func<Richtlinie, bool> passt, Func<Richtlinie[], (JsonNode Wert, IEnumerable<string> Ausnahmen)> urteil)
        {
            if (standards == true)
            {
                ergebnis[feld] = feld switch
                {
                    "MfaAlle" => Eintrag("Ja", ["Sicherheitsstandards: Von gewöhnlichen Benutzern verlangt Microsoft die mehrstufige Anmeldung nur bei Bedarf"]),
                    "GeraetecodeGesperrt" => Eintrag(Offen("Die Sicherheitsstandards sperren den Gerätecode laut Microsoft sicher in Mandanten, die seit dem 01.07.2026 entstanden sind. Bei älteren ist es nicht eindeutig"), []),
                    "UebertragungGesperrt" => Eintrag(Offen("Ob die Sicherheitsstandards die Übertragung der Anmeldung sperren, nennt Microsoft nicht"), []),
                    "ResistentAdministratoren" => Eintrag("Nein", []),
                    _ => Eintrag("Ja", []),
                };
                return;
            }
            if (alle is null) { ergebnis[feld] = Eintrag(Offen(warum), []); return; }
            var (wert, ausnahmen) = urteil([.. alle.Where(r => r.Aktiv && passt(r))]);
            var nein = wert is JsonValue v && v.GetValue<string>() == "Nein";
            if (nein) ausnahmen = ausnahmen.Concat(alle.Where(r => r.NurBericht && passt(r)).Select(r => $"{r.Name}: nur Berichtsmodus"));
            ergebnis[feld] = Eintrag(nein && standards is null ? Offen("Die Sicherheitsstandards waren nicht lesbar") : wert, ausnahmen);
        }

        static JsonObject Eintrag(JsonNode wert, IEnumerable<string> ausnahmen) => new() { ["Wert"] = wert, ["Ausnahmen"] = Liste(ausnahmen.Distinct()) };
    }

    /// <summary>
    /// Ausnahmen zählen für jeden Teil einzeln, zum Beispiel für jede Rolle. Nur eine Richtlinie ohne Ausnahme, die denselben Teil abdeckt, schliesst die Lücken der anderen.
    /// </summary>
    private static IEnumerable<string> AusnahmenVon(Richtlinie[] gueltige, IEnumerable<string> teile, Func<Richtlinie, string, bool> deckt) =>
        teile.Select(t => gueltige.Where(r => deckt(r, t)).ToArray()).Where(g => g.All(r => r.Ausnahmen is not null)).SelectMany(g => g.Select(r => r.Ausnahmen!));

    /// <summary>
    /// «Ja» mit den Ausnahmen. Nehmen alle Richtlinien eines Teils ganze Gruppen aus, bleibt es offen: Darin können zwei Notfallkonten stehen oder die halbe Firma.
    /// </summary>
    /// <param name="gruppenErlaubt">Beim Gerätecode sind Ausnahmen für einzelne Geräte vorgesehen.</param>
    private static (JsonNode, IEnumerable<string>) Ja(Richtlinie[] gueltige, IReadOnlyCollection<string> teile, Func<Richtlinie, string, bool> deckt, bool gruppenErlaubt = false)
    {
        string[] offen = gruppenErlaubt ? [] : [.. teile.Select(t => gueltige.Where(r => deckt(r, t)).ToArray()).Where(g => g.All(r => r.OhneGruppen))
            .SelectMany(g => g.Select(r => r.OffeneGruppen)).Distinct()];
        return offen.Length > 0 ? (Offen(string.Join("; ", offen)), []) : ("Ja", AusnahmenVon(gueltige, teile, deckt));
    }

    private static JsonObject Vorbehalt(IEnumerable<(Richtlinie R, IEnumerable<string> Vorbehalte)> richtlinien) =>
        Offen(string.Join("; ", richtlinien.Select(x => $"{x.R.Name}: {string.Join(", ", x.Vorbehalte.Concat(x.R.Alle ? [] : ["gilt nur für einzelne Benutzer oder Gruppen"]))}")));

    /// <summary>Richtlinien nur für Rollen oder nur für Gäste erfassen sicher nicht alle Benutzer und lassen darum nichts offen.</summary>
    private static (JsonNode, IEnumerable<string>) Sperre(Richtlinie[] aktive, Func<Richtlinie, IEnumerable<string>> vorbehalte, bool gruppenErlaubt = false)
    {
        Richtlinie[] voll = [.. aktive.Where(r => r.Alle && !vorbehalte(r).Any())];
        if (voll.Length > 0) return Ja(voll, ["alles"], (_, _) => true, gruppenErlaubt);
        Richtlinie[] unklar = [.. aktive.Where(r => r.Alle || r.FuerEinzelne)];
        return unklar.Length > 0 ? (Vorbehalt(unklar.Select(r => (r, vorbehalte(r)))), []) : ("Nein", []);
    }

    private static (JsonNode, IEnumerable<string>) MehrstufigFuerAlle(Richtlinie[] aktive) => Sperre(aktive, r => r.VorbehalteMehrstufig);

    private static (JsonNode, IEnumerable<string>) Administratoren(Richtlinie[] aktive, IReadOnlyDictionary<string, string> hoheRechte, Func<Richtlinie, IEnumerable<string>> vorbehalte)
    {
        if (hoheRechte.Count == 0) return (Offen("Die Liste der Rollen mit hohen Rechten fehlt"), []);
        Richtlinie[] voll = [.. aktive.Where(r => (r.Alle || r.Rollen.Length > 0) && !vorbehalte(r).Any())];
        static bool Erfasst(Richtlinie r, string rolle) =>
            (r.Alle || r.Rollen.Contains(rolle, StringComparer.OrdinalIgnoreCase)) && !r.OhneRollen.Contains(rolle, StringComparer.OrdinalIgnoreCase);
        var erfasst = hoheRechte.Keys.Where(k => voll.Any(r => Erfasst(r, k))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] fehlt = [.. hoheRechte.Where(r => !erfasst.Contains(r.Key)).Select(r => r.Value).Order(StringComparer.Ordinal)];
        if (fehlt.Length == 0) return Ja(voll, [.. hoheRechte.Keys], Erfasst);

        Richtlinie[] unklar = [.. aktive.Except(voll).Where(r => r.Alle || r.FuerEinzelne || r.Rollen.Any(k => hoheRechte.ContainsKey(k) && !erfasst.Contains(k)))];
        if (unklar.Length > 0)
            return (Offen(string.Join("; ", unklar.Select(r => $"{r.Name}: {(vorbehalte(r).Any() ? string.Join(", ", vorbehalte(r)) : "gilt nur für einzelne Benutzer oder Gruppen")}"))), []);
        return ("Nein", fehlt.Length == hoheRechte.Count ? [] : ["Nicht erfasst: " + string.Join(", ", fehlt)]);
    }

    private static readonly string[] Veraltet = ["exchangeActiveSync", "other"];

    /// <summary>Eine Sperre für alle Programme zählt nur ohne Einschränkung. Sperren nach Ort oder Risiko haben einen anderen Zweck.</summary>
    private static bool SperrtVeraltete(Richtlinie r) =>
        r.Sperrt && !r.FuerEinzelneVerfahren && (Veraltet.Any(r.Hat) || (r.Hat("all") && r.Alle && !r.Vorbehalte.Any()));

    private static (JsonNode, IEnumerable<string>) VeralteteGesperrt(Richtlinie[] aktive)
    {
        Richtlinie[] voll = [.. aktive.Where(r => r.Alle && !r.Vorbehalte.Any())];
        static bool SperrtProgramm(Richtlinie r, string programm) => r.Hat(programm) || r.Hat("all");
        if (Veraltet.All(v => voll.Any(r => SperrtProgramm(r, v)))) return Ja(voll, Veraltet, SperrtProgramm);
        return Sperre(aktive, r => r.Vorbehalte.Concat(Veraltet.All(r.Hat) ? [] : ["sperrt nur einen Teil der veralteten Verfahren"]));
    }

    private static JsonNode SmsOderAnruf(JsonElement e, bool gelesen, string warum)
    {
        if (!gelesen) return Offen(warum);
        var (sms, anruf) = (Schalter(e, "Sms"), Schalter(e, "Anruf"));
        if (sms == true || anruf == true) return "Ja";
        if (sms is null || anruf is null) return Offen(warum);
        return Text(e, "Umstellung").ToLowerInvariant() switch
        {
            "migrationcomplete" => "Nein",
            "premigration" or "migrationinprogress" => Offen("Die Umstellung der Anmeldeverfahren ist im Mandanten nicht abgeschlossen. Ältere Einstellungen können SMS und Anruf noch erlauben"),
            _ => Offen("Der Stand der Umstellung der Anmeldeverfahren war nicht lesbar. Ältere Einstellungen können SMS und Anruf noch erlauben"),
        };
    }

    // ---- Rechte von Benutzern und Gästen, in Worten statt mit den Kennungen von Microsoft ----

    private static readonly Dictionary<string, string> Einladende = new(StringComparer.OrdinalIgnoreCase)
    {
        ["none"] = "Niemand", ["adminsAndGuestInviters"] = "Nur Administratoren und Gasteinladende",
        ["adminsGuestInvitersAndAllMembers"] = "Mitglieder und Administratoren", ["everyone"] = "Alle, auch Gäste",
    };

    private static readonly Dictionary<string, string> Gastrollen = new(StringComparer.OrdinalIgnoreCase)
    {
        ["a0b1b346-4d3e-4e8b-98f8-753987be4970"] = "Gleich wie Mitglieder", ["10dae51f-b6af-4016-8d66-8c2a99b929b3"] = "Eingeschränkt",
        ["2af84b1e-32c8-42b7-82bc-daa82404023b"] = "Nur eigene Angaben",
    };

    private const string EigeneZustimmung = "ManagePermissionGrantsForSelf.";

    private static void Rechte(JsonObject ergebnis, JsonElement e, bool gelesen, string warum)
    {
        foreach (var feld in new[] { "AppsRegistrieren", "MandantenErstellen" })
            ergebnis[feld] = gelesen && Schalter(e, feld) is { } erlaubt ? erlaubt ? "Ja" : "Nein" : Offen(warum);
        ergebnis["Einladen"] = InWorten("Einladen", Einladende);
        ergebnis["Gastrolle"] = InWorten("Gastrolle", Gastrollen);
        ergebnis["Zustimmung"] = gelesen && e.TryGetProperty("Zustimmung", out var z) && z.ValueKind != JsonValueKind.Null ? Zustimmung() : Offen(warum);

        JsonNode InWorten(string feld, Dictionary<string, string> worte) => !gelesen || Text(e, feld) is not { Length: > 0 } wert ? Offen(warum)
            : worte.TryGetValue(wert, out var wort) ? wort : Offen("Microsoft liefert einen Wert, den die App nicht kennt");

        string Zustimmung()
        {
            string[] eigene = [.. Elemente(e, "Zustimmung").Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)
                .Where(x => x.StartsWith(EigeneZustimmung, StringComparison.OrdinalIgnoreCase)).Select(x => x[EigeneZustimmung.Length..].ToLowerInvariant())];
            return eigene.Length == 0 ? "Nicht erlaubt" : eigene.Contains("microsoft-user-default-legacy") ? "Jede Anwendung"
                : eigene.All(x => x == "microsoft-user-default-low") ? "Nur geprüfte Herausgeber"
                : eigene.All(x => x == "microsoft-user-default-recommended") ? "Von Microsoft verwaltet" : "Eigene Richtlinie";
        }
    }

    // ---- Anwendungen ----

    /// <summary>Anwendungen mit gültigem Geheimnis oder einem Zertifikat, das zu lange gilt. Fehlt das freiwillige Recht, bleibt beides offen.</summary>
    private static void Zugangsdaten(JsonObject ergebnis, SystemDaten mandant)
    {
        var fehlt = Pruefer.BereichFehlt(Anwendungen, mandant);
        JsonElement[] alle = fehlt is null ? [.. Elemente(mandant.Daten[Anwendungen], "Anwendungen").Where(a => a.ValueKind == JsonValueKind.Object)] : [];
        static int Zahlwert(JsonElement a, string feld) => a.TryGetProperty(feld, out var w) && w.ValueKind == JsonValueKind.Number && w.TryGetInt32(out var n) ? n : 0;
        Setze("Geheimnisse", a => Zahlwert(a, "Geheimnisse") > 0, a => Text(a, "Name"));
        Setze("LangeZertifikate", a => Zahlwert(a, "ZertifikatTage") > HoechstensTage, a => $"{Text(a, "Name")}, {Zahlwert(a, "ZertifikatTage")} Tage");

        void Setze(string feld, Func<JsonElement, bool> zaehlt, Func<JsonElement, string> name)
        {
            // Zwei Anwendungen dürfen gleich heissen. Gezählt wird jede.
            string[] namen = [.. alle.Where(zaehlt).Select(name).Order(StringComparer.OrdinalIgnoreCase)];
            ergebnis[feld] = new JsonObject { ["Anzahl"] = fehlt is null ? namen.Length : Offen(fehlt), ["Namen"] = Liste(namen) };
        }
    }

    // ---- Rollen ----

    private sealed record Zuweisung(string Rolle, string Art, string Name, bool? Aktiv, bool? Gast, bool? Synchronisiert, bool? Abrufbar);

    private static void Inhaber(JsonObject ergebnis, SystemDaten mandant, IReadOnlyDictionary<string, string> hoheRechte)
    {
        var fehlt = Pruefer.BereichFehlt(Rollen, mandant);
        var e = fehlt is null ? mandant.Daten[Rollen] : default;
        Zuweisung[] hohe = fehlt is not null ? [] : [.. Elemente(e, "Zuweisungen")
            .Where(z => z.ValueKind == JsonValueKind.Object && Schalter(z, "Mandantweit") == true && hoheRechte.ContainsKey(Text(z, "Rolle")))
            .Select(z => new Zuweisung(Text(z, "Rolle"), Text(z, "Art"), Text(z, "Name"), Schalter(z, "Aktiv"), Schalter(z, "Gast"), Schalter(z, "Synchronisiert"), Schalter(z, "Abrufbar")))];
        Zuweisung[] globale = [.. hohe.Where(z => z.Rolle == GlobalerAdministrator)];
        // Jeder Mandant hat mindestens einen. Fehlt er, ist auch «keine Gäste» keine Aussage. Eine Anwendung allein kann es nicht sein.
        var keiner = globale.All(z => z.Art == "Anwendung");

        Setze("GlobaleAdmins", globale, _ => true, VieleAdmins);
        // Eine abrufbare Rolle hilft in der Störung nicht: Notfallkonten brauchen sie dauerhaft
        Setze("CloudAdmins", globale, z => Und(z.Aktiv, !z.Synchronisiert, !z.Gast, !z.Abrufbar), GenugCloudAdmins, ohneAbrufbare: true);
        Setze("Synchronisiert", hohe, z => z.Synchronisiert, Eines);
        Setze("Gaeste", hohe, z => z.Gast, Eines);
        Setze("Anwendungen", hohe, _ => true, Eines, art: "Anwendung");

        Dauerhafte();

        // Notfallkonten brauchen die Rolle dauerhaft. Welche Konten dafür gedacht sind, weiss die App nicht: Bis zu zwei nur in der Cloud zählen nicht.
        void Dauerhafte()
        {
            Zuweisung[] konten = [.. hohe.Where(z => z.Art == "Benutzer" && z.Abrufbar == false)];
            var cloud = konten.Where(z => z.Rolle == GlobalerAdministrator).ToLookup(z => Und(z.Aktiv, !z.Synchronisiert, !z.Gast), z => z.Name);
            string[] Verschieden(IEnumerable<string> namen) => [.. namen.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
            string[] notfall = Verschieden(cloud[true]), unklar = Verschieden(cloud[null]);
            string[] uebrige = Verschieden(konten.Select(z => z.Name).Except(notfall.Concat(unklar), StringComparer.OrdinalIgnoreCase));
            var zuviel = Math.Max(0, notfall.Length - GenugCloudAdmins);
            var anzahl = uebrige.Length + zuviel;
            // Ohne die abrufbaren Rollen ist offen, ob eine feste Zuweisung nur gerade abgerufen ist
            var abrufbareFehlen = fehlt is null && Schalter(e, "AbrufbareGelesen") != true;
            var gruppen = hohe.Where(z => z.Art == "Gruppe" && z.Abrufbar != true).Select(z => z.Name).Distinct().Count();
            var ohneAngaben = unklar.Length + hohe.Where(z => z.Art is not ("Gruppe" or "Anwendung") && (z.Art != "Benutzer" || z.Abrufbar is null)).Select(z => z.Name).Distinct().Count();
            List<string> luecken = [];
            if (ohneAngaben > 0) luecken.Add($"{Zahl(ohneAngaben, "Konto", "Konten")} ohne lesbare Angaben");
            if (gruppen > 0) luecken.Add($"Die Rolle hat auch {Zahl(gruppen, "Gruppe", "Gruppen")}. Ihre Mitglieder liest der Sammler nicht");
            JsonNode wert = fehlt is not null ? Offen(fehlt)
                : abrufbareFehlen ? Offen("Abrufbare Rollen (Privileged Identity Management) waren nicht lesbar")
                : anzahl > 0 ? anzahl
                : keiner ? Offen("Microsoft lieferte keinen globalen Administrator, das kann nicht stimmen")
                : luecken.Count > 0 ? Offen($"0 gelesen. {string.Join(". ", luecken)}") : 0;
            ergebnis["Dauerhaft"] = new JsonObject { ["Anzahl"] = wert, ["Namen"] = Liste(zuviel > 0 ? Verschieden(uebrige.Concat(notfall)) : uebrige) };
        }

        void Setze(string feld, Zuweisung[] aus, Func<Zuweisung, bool?> zaehlt, int stehtFest, bool ohneAbrufbare = false, string art = "Benutzer")
        {
            var konten = aus.Where(z => z.Art == art).ToLookup(zaehlt);
            string[] namen = [.. konten[true].Select(z => z.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
            List<string> luecken = [];
            if (konten[null].Select(z => z.Name).Distinct().Count() is > 0 and var unklar) luecken.Add($"{Zahl(unklar, "Konto", "Konten")} ohne lesbare Angaben");
            if (aus.Where(z => z.Art is not ("Benutzer" or "Gruppe" or "Anwendung")).Select(z => z.Name).Distinct().Count() is > 0 and var fremd) luecken.Add($"{Zahl(fremd, "Eintrag", "Einträge")} ohne lesbare Art");
            if (aus.Where(z => z.Art == "Gruppe").Select(z => z.Name).Distinct().Count() is > 0 and var gruppen)
                luecken.Add($"Die Rolle hat auch {Zahl(gruppen, "Gruppe", "Gruppen")}. Ihre Mitglieder liest der Sammler nicht");
            if (fehlt is null && !ohneAbrufbare && Schalter(e, "AbrufbareGelesen") != true) luecken.Add("Abrufbare Rollen (Privileged Identity Management) waren nicht lesbar");
            JsonNode anzahl = fehlt is not null ? Offen(fehlt)
                : keiner && namen.Length < stehtFest ? Offen("Microsoft lieferte keinen globalen Administrator, das kann nicht stimmen")
                : luecken.Count == 0 || namen.Length >= stehtFest ? namen.Length : Offen($"{namen.Length} gelesen. {string.Join(". ", luecken)}");
            ergebnis[feld] = new JsonObject { ["Anzahl"] = anzahl, ["Namen"] = Liste(namen) };
        }
    }

    /// <summary>«Nein» schlägt «unbekannt»: Ein Gast ist auch dann kein eigenes Konto, wenn der Rest fehlt.</summary>
    private static bool? Und(params bool?[] werte) => werte.Contains(false) ? false : werte.Contains(null) ? null : true;

    // ---- Lesen ----

    private static string Text(JsonElement e, string feld) => e.TryGetProperty(feld, out var w) && w.ValueKind == JsonValueKind.String ? w.GetString()! : "";
    private static bool? Schalter(JsonElement e, string feld) => e.TryGetProperty(feld, out var w) && w.ValueKind is JsonValueKind.True or JsonValueKind.False ? w.GetBoolean() : null;

    /// <summary>PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert.</summary>
    private static IEnumerable<JsonElement> Elemente(JsonElement e, string feld) => !e.TryGetProperty(feld, out var w) || w.ValueKind == JsonValueKind.Null ? []
        : w.ValueKind == JsonValueKind.Array ? w.EnumerateArray() : Enumerable.Repeat(w, 1);
}
