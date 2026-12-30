using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;

namespace AssessmentAssistent.Demo;

/// <summary>Erfundene Kunden aus dem Ordner «demo» neben dem Programm. Für Active Directory, Defender und FSLogix gelten die bestätigten Regeln, für den Rest erfundene Beispiele.</summary>
public static class DemoDaten
{
    private sealed record Bereich(JsonObject? Daten, string Status = Bereichsstand.Gelesen, string Grund = "", string[]? NichtLesbar = null);
    private sealed record Zip(string Modus, string Beginn, string[] Systeme, Dictionary<string, Bereich> Bereiche,
        Dictionary<string, Dictionary<string, JsonObject>>? Anders = null, string? Rolle = null);
    private sealed record Kunde(string Name, Zip[] Zips, Dictionary<string, string>? Akzeptiert = null, bool VorschlagWaehlen = false, bool Abschliessen = false,
        Hinweis[]? KiHinweise = null);
    private sealed record Hinweis(string Quelle, int Id, string Ursache, string Empfehlung, bool Uebernommen = false);

    private static readonly string Ordner = Path.Combine(Start.Programm.Ordner, "demo");
    private static readonly Lazy<Regelsatz> Satz = new(() =>
    {
        var beispiele = RegelLader.Laden(Path.Combine(Ordner, "regeln"));
        Regelsatz[] teile = [beispiele, .. new[] { "ad", "defender", "entra", "fslogix" }.Select(b => RegelLader.Laden(Path.Combine(Start.Programm.Ordner, "regeln", b)))];
        var listen = Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen"));
        return beispiele with { HoheRollen = listen.Rollennamen, Listen = listen, Programme = Programmgrundlage.Aus(Produkte.Laden(Ordner), File.ReadAllBytes(Path.Combine(Ordner, "sicherheitsliste.json"))), Regeln = [.. teile.SelectMany(t => t.Regeln).OrderBy(r => r.Id, StringComparer.Ordinal)], Fehler = [.. teile.SelectMany(t => t.Fehler)] };
    });

    public static Regelsatz Regeln() => Satz.Value;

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

            var ergebnisse = bewertungen.Bewerten(id, Regeln()).Ergebnisse;
            foreach (var (regelId, weil) in kunde.Akzeptiert ?? []) bearbeitungen.Akzeptieren(id, regelId, weil);
            if (kunde.VorschlagWaehlen)
                bearbeitungen.Waehlen(id, [.. Bewerter.Vorschlag(ergebnisse, (kunde.Akzeptiert ?? []).Keys.ToHashSet()).Select(e => e.Regel.Id)]);
            if (kunde.KiHinweise is { } hinweise)
                demo.Schreiben(v =>
                {
                    foreach (var h in hinweise) KiHinweise.Speichern(v, id, new(h.Quelle, h.Id), new(h.Ursache, h.Empfehlung, "Erfundenes Beispiel"));
                    foreach (var h in hinweise.Where(h => h.Uebernommen)) v.Fuehre("UPDATE ki_hinweis SET uebernommen=1 WHERE akte_id=$1 AND quelle=$2 AND ereignis_id=$3", id, h.Quelle, h.Id);
                    return v.Fuehre("UPDATE akte SET ki_erlaubt=1 WHERE id=$1", id);
                });
            if (kunde.Abschliessen) akten.SetzeStand(id, Aktenstand.Abgeschlossen);
        }
    }

    private static MemoryStream Baue(Zip zip)
    {
        var bereiche = new List<object>();
        var dateien = new Dictionary<string, string>
        {
            ["sammler.json"] = JsonSerializer.Serialize(new { Format = zip.Rolle is null ? 1 : 2, Version = "Demo", zip.Modus, zip.Beginn, Ende = zip.Beginn, Administrator = true, Tage = 14 }),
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
