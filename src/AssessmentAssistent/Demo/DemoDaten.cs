using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Anleitungen;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Demo;

/// <summary>Erfundene Kunden aus dem Ordner «demo» neben dem Programm. Für Active Directory, Defender, FSLogix und den Zustand gelten die bestätigten Regeln, für den Rest erfundene Beispiele.</summary>
public static class DemoDaten
{
    private sealed record Bereich(JsonObject? Daten, string Status = Bereichsstand.Gelesen, string Grund = "", string[]? NichtLesbar = null);
    private sealed record Zip(string Modus, string Beginn, string[] Systeme, Dictionary<string, Bereich> Bereiche,
        Dictionary<string, Dictionary<string, JsonObject>>? Anders = null, string? Rolle = null, string? Version = null);
    private sealed record Kunde(string Name, Zip[] Zips, Dictionary<string, string>? Akzeptiert = null, bool VorschlagWaehlen = false, bool Abschliessen = false,
        Hinweis[]? KiHinweise = null, Beispielanalyse? KiAnalyse = null);
    private sealed record Hinweis(string Quelle, int Id, string Ursache, string Empfehlung, bool Uebernommen = false);
    private sealed record Beispielanalyse(string RegelId, Analyse Analyse, string Frage, string Antwort, int[] Angaben);

    /// <summary>Antwortet mit dem erfundenen Beispiel und überträgt nichts.</summary>
    private sealed class Beispieldienst(Beispielanalyse b) : IKiDienst, ISchluesselablage
    {
        public bool Aenderbar => false;
        public bool Vorhanden => true;
        public string? Lesen() => null;
        public void Speichern(string schluessel) => throw new NotSupportedException();
        public void Entfernen() => throw new NotSupportedException();
        public Task<KiAntwort> Frage(EreignisId ereignis, CancellationToken ct) => throw new NotSupportedException();
        public Task<Analyseantwort> Analysiere(IReadOnlyList<Angabe> angaben, CancellationToken ct) => Task.FromResult(new Analyseantwort(b.Analyse, Beispiel));
        public Task<Frageantwort> Frage(IReadOnlyList<Angabe> angaben, Analyse analyse, IReadOnlyList<Fragerunde> verlauf, string frage, CancellationToken ct) => Task.FromResult(new Frageantwort(b.Antwort, b.Angaben, Beispiel));
    }

    private const string Beispiel = "Erfundenes Beispiel";

    private static readonly string Ordner = Path.Combine(Start.Programm.Ordner, "demo");
    private static readonly Lazy<Regelsatz> Satz = new(() =>
    {
        var beispiele = RegelLader.Laden(Path.Combine(Ordner, "regeln"));
        Regelsatz[] teile = [beispiele, .. new[] { "ad", "defender", "entra", "fslogix", "zustand", "verbindung", "absicherung", "citrix" }.Select(b => RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "regeln", b)))];
        var listen = Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen"));
        return beispiele with { HoheRollen = listen.Rollennamen, Listen = listen, Programme = Programmgrundlage.Aus(Produkte.Laden(Ordner), File.ReadAllBytes(Path.Combine(Ordner, "sicherheitsliste.json"))), Regeln = [.. teile.SelectMany(t => t.Regeln).OrderBy(r => r.Id, StringComparer.Ordinal)], Fehler = [.. teile.SelectMany(t => t.Fehler)] };
    });

    private static readonly Lazy<Anleitungssatz> Wege = new(() => AnleitungLader.Laden(Path.Combine(Ordner, "anleitungen")));

    public static Regelsatz Regeln() => Satz.Value;

    /// <summary>Für die bestätigten Regeln gelten auch in der Demo die mitgelieferten Anleitungen.</summary>
    public static Anleitungssatz Anleitungen(Anleitungssatz mitgeliefert) => new([.. Wege.Value.Alle, .. mitgeliefert.Alle]);

    /// <summary>Legt die Kunden an. Die Daten nehmen denselben Weg wie ein echtes ZIP.</summary>
    public static void Fuellen(Datenbank demo)
    {
        var (akten, importe, bewertungen, bearbeitungen) = (new Aktenablage(demo), new Importe(demo), new Bewertungen(demo), new Bearbeitungen(demo));
        foreach (var datei in Directory.GetFiles(Path.Combine(Ordner, "daten"), "*.json").Order(StringComparer.Ordinal))
        {
            var kunde = JsonSerializer.Deserialize<Kunde>(File.ReadAllText(datei))!;
            var id = akten.Anlegen(kunde.Name).Id;
            foreach (var zip in kunde.Zips) importe.Importieren(id, SammlerZip.Lesen(Baue(zip)), ersetzen: false);
            if (akten.Hole(id).Stand == Aktenstand.ImportOffen) continue;

            bewertungen.Bewerten(id, Regeln());
            foreach (var (regelId, weil) in kunde.Akzeptiert ?? []) bearbeitungen.Akzeptieren(id, regelId, weil);
            if (kunde.VorschlagWaehlen)
                bearbeitungen.Waehlen(id, Aufgaben.Vorschlag(Aufgaben.Aus(bearbeitungen.Befunde(id), Regeln().Listen!.Aufgaben)));
            if (kunde.KiHinweise is { } hinweise)
                demo.Schreiben(v =>
                {
                    foreach (var h in hinweise) KiHinweise.Speichern(v, id, new(h.Quelle, h.Id), new(h.Ursache, h.Empfehlung, Beispiel));
                    foreach (var h in hinweise.Where(h => h.Uebernommen)) v.Fuehre("UPDATE ki_hinweis SET uebernommen=1 WHERE akte_id=$1 AND quelle=$2 AND ereignis_id=$3", id, h.Quelle, h.Id);
                    return v.Fuehre("UPDATE akte SET ki_erlaubt=1, ki_erlaubt_am=$1 WHERE id=$2", DateTime.UtcNow.AlsText(), id);
                });
            if (kunde.KiAnalyse is { } analyse) Analysiere(demo, id, analyse);
            if (kunde.Abschliessen) akten.SetzeStand(id, Aktenstand.Abgeschlossen);
        }
        demo.Schreiben(v => { KiUebertragungen.UebernimmHinweise(v); return 0; });
    }

    /// <summary>Nimmt denselben Weg wie eine echte Analyse, nur ohne Dienst. So stimmen Angaben, Ersatznamen und die Liste der Übertragungen.</summary>
    private static void Analysiere(Datenbank demo, long id, Beispielanalyse b)
    {
        var (dienst, ohneFreigabe) = (new Beispieldienst(b), new HashSet<string>());
        var bekannt = BekannteNamen.Lade(Path.Combine(Start.Programm.Ordner, "listen"), Regeln().Ereignisquellen);
        var ki = new KiAnalysen(demo, Regeln(), new(bekannt), dienst, new(), dienst) { FuelltDemo = true };
        new KiZustimmungen(demo).Setze(id, new Aktenablage(demo).Hole(id).KiErlaubt, true);
        ki.Analysiere(id, b.RegelId, ohneFreigabe, ki.Vorschau(id, b.RegelId, ohneFreigabe).Pruefsumme, null).GetAwaiter().GetResult();
        var nr = ki.Hole(id, b.RegelId)!.Id;
        ki.Frage(id, nr, b.Frage, ki.Fragevorschau(id, nr, b.Frage).Pruefsumme).GetAwaiter().GetResult();
        ki.Uebernehmen(id, nr, true);
    }

    private static MemoryStream Baue(Zip zip)
    {
        var bereiche = new List<object>();
        var dateien = new Dictionary<string, string>
        {
            ["sammler.json"] = JsonSerializer.Serialize(new { Format = zip.Rolle is null ? 1 : 2, Version = zip.Version ?? (zip.Bereiche.ContainsKey(Verbindungsfehler.Bereich) ? "1.23" : zip.Bereiche.ContainsKey(Absicherung.Bereich) || zip.Bereiche.ContainsKey(Mandant.Anwendungen) ? "1.22" : "1.12"), zip.Modus, zip.Beginn, Ende = zip.Beginn, Administrator = true, Tage = 14 }),
        };
        foreach (var system in zip.Systeme)
            foreach (var (name, b) in zip.Bereiche)
            {
                bereiche.Add(new { System = system, Bereich = name, b.Status, b.Grund, NichtLesbar = b.NichtLesbar ?? [], zip.Rolle });
                if (b.Daten is null) continue;
                var daten = b.Daten.DeepClone().AsObject();
                if (zip.Anders?.GetValueOrDefault(system)?.GetValueOrDefault(name) is { } anders)
                    foreach (var (feld, wert) in anders) daten[feld] = wert?.DeepClone();
                dateien[SammlerZip.DatenPfad(system, name)] = daten.ToJsonString();
            }
        dateien["bereiche.json"] = JsonSerializer.Serialize(bereiche);
        dateien["pruefsummen.txt"] = string.Concat(dateien.Select(d => $"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(d.Value)))}  {d.Key}\r\n"));

        var strom = new MemoryStream();
        using (var archiv = new ZipArchive(strom, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (pfad, inhalt) in dateien)
            {
                using var s = archiv.CreateEntry(pfad).Open();
                s.Write(Encoding.UTF8.GetBytes(inhalt));
            }
        strom.Position = 0;
        return strom;
    }
}
