using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class KontrollauftragTests : IAsyncLifetime
{
    private readonly AppFactory _app = new();
    private HttpClient _c = null!;
    private long _id;

    public async Task DisposeAsync() => await _app.DisposeAsync();

    private static object Defender(bool aus) => new { Zustand = new { RealTimeProtectionEnabled = !aus, AMRunningMode = "Normal" } };

    private static object Ereignis(int tage) => new
    {
        TageGewaehlt = tage, LetzterStart = "2026-11-24T03:10:00", Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-11-03T08:00:00", TageGelesen = tage } },
        Quellen = new[] { new { Quelle = "Citrix Desktop Service", Protokoll = "Application", Ids = new[] { 1022 }, Gelesen = true, Grund = "" } },
        Gruppen = new[] { new { Quelle = "Citrix Desktop Service", Id = 1022, Stufe = "Fehler", Anzahl = 14, Zeitpunkte = new[] { "2026-12-26T07:12:00" } } }, Weitere = Array.Empty<object>(),
    };

    public async Task InitializeAsync()
    {
        _c = _app.Client();
        _id = (await (await _c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        await Importiere(new ZipBauer().Format(3).Modus("Verwaltungsserver")
            .Rolle("Worker").Bereich("CTX-W001", "defender", Defender(true)).Bereich("CTX-W001", "version", new { }).Bereich("CTX-W002", "defender", Defender(false)).Bereich("CTX-W003", "ereignis", Ereignis(21))
            .Rolle("Server").Bereich("Bad Name", "defender", Defender(true)).Rolle("Verwaltungsserver").Bereich("SRV-V01", "ad", new { }));
        await Importiere(new ZipBauer().Modus("EntraId").Bereich("Mandant", "entra", new { Sicherheitsstandards = false, Richtlinien = Array.Empty<object>() }));
    }

    private async Task Importiere(ZipBauer zip) => (await _c.PostAsync($"/api/akten/{_id}/import", new ByteArrayContent(zip.Bauen()))).EnsureSuccessStatusCode();

    /// <summary>Hakt alles ab ausser der Kontrolle.</summary>
    private async Task Behebe(string regel)
    {
        var pfad = $"/api/akten/{_id}/anleitungen/{regel}";
        foreach (var s in (await _c.GetFromJsonAsync<JsonElement>(pfad)).GetProperty("anleitung").GetProperty("schritte").EnumerateArray())
            (await _c.PutAsJsonAsync($"{pfad}/schritte/{s.GetProperty("id").GetString()}", new { erledigt = true })).EnsureSuccessStatusCode();
    }

    private async Task<JsonElement[]> Auftraege() => [.. (await _c.GetFromJsonAsync<JsonElement>($"/api/akten/{_id}/kontrolle")).EnumerateArray()];
    private static string Kurz(JsonElement a) => string.Join("; ", a.GetProperty("systeme").EnumerateArray().Select(s => $"{s.GetProperty("name")} {s.GetProperty("rolle")}: {string.Join(",", s.GetProperty("bereiche").EnumerateArray())}"));

    [Fact]
    public async Task Ohne_wartende_Befunde_kein_Auftrag()
    {
        Assert.Empty(await Auftraege());
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync($"/api/akten/{_id}/kontrolle/Verwaltungsserver/auftrag")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync("/api/akten/99/kontrolle")).StatusCode);
    }

    [Fact]
    public async Task Nennt_nur_was_die_Kontrolle_braucht()
    {
        await Behebe("DEF-001");
        var a = Assert.Single(await Auftraege());
        Assert.Equal(("Verwaltungsserver", 1, 14, 5), (a.GetProperty("modus").GetString(), a.GetProperty("befunde").GetInt32(), a.GetProperty("tage").GetInt32(), a.GetProperty("gesamt").GetInt32()));
        Assert.Equal("CTX-W001 Worker: defender", Kurz(a));
        Assert.Equal("Bad Name", Assert.Single(a.GetProperty("ohne").EnumerateArray()).GetString());

        await Behebe("EVT-050");
        a = Assert.Single(await Auftraege());
        Assert.Equal((2, 21), (a.GetProperty("befunde").GetInt32(), a.GetProperty("tage").GetInt32()));
        Assert.Equal("CTX-W001 Worker: defender; CTX-W003 Worker: ereignis", Kurz(a)); // Von W003 kennt die Akte keine Version
    }

    [Fact]
    public async Task Entra_ID_bekommt_einen_eigenen_Auftrag()
    {
        await Behebe("DEF-001");
        var entra = (await _c.GetFromJsonAsync<JsonElement>($"/api/akten/{_id}/befunde")).GetProperty("befunde").EnumerateArray()
            .First(b => b.GetProperty("regel").GetProperty("id").GetString()!.StartsWith("ENT-", StringComparison.Ordinal) && b.GetProperty("status").GetString() == "Abweichend").GetProperty("regel").GetProperty("id").GetString()!;
        await Behebe(entra);
        var a = await Auftraege();
        Assert.Equal(["Verwaltungsserver", "EntraId"], a.Select(x => x.GetProperty("modus").GetString()));
        Assert.Equal("Mandant EntraId: entra", Kurz(a[1]));
    }

    /// <summary>Dieselbe Datei liest der Test des Sammlers. Ändert sich hier etwas, muss auch er es verstehen.</summary>
    [Fact]
    public void Datei_ist_die_aus_dem_Vertrag_mit_dem_Sammler()
    {
        var ordner = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(ordner, "AssessmentAssistent.slnx"))) ordner = Path.GetDirectoryName(ordner)!;
        var auftrag = new Kontrollauftrag("Verwaltungsserver", 1, 14, 9, [new("CTX-W001", "Worker", ["defender", "version"]), new("MGMT-01", "Verwaltungsserver", ["ad"])], []);
        Assert.Equal(File.ReadAllText(Path.Combine(ordner, "sammler", "tests", "kontrolle.json")).ReplaceLineEndings("\n").Trim(),
            System.Text.Encoding.UTF8.GetString(auftrag.AlsDatei(new(2027, 1, 5))).ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Datei_nennt_den_Kunden_nicht_und_liegt_im_Paket()
    {
        await Behebe("DEF-001");
        var text = await _c.GetStringAsync($"/api/akten/{_id}/kontrolle/Verwaltungsserver/auftrag");
        Assert.DoesNotContain("Muster", text, StringComparison.OrdinalIgnoreCase);
        var a = JsonDocument.Parse(text).RootElement;
        Assert.Equal(["Format", "Erstellt", "Modus", "Tage", "Systeme"], a.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["Name", "Rolle", "Bereiche"], a.GetProperty("Systeme")[0].EnumerateObject().Select(p => p.Name));
        using var zip = new ZipArchive(await _c.GetStreamAsync($"/api/akten/{_id}/kontrolle/Verwaltungsserver/paket"));
        Assert.Equal(["Sammler.ps1", "Sammler-starten.cmd", "LIESMICH.txt", "kontrolle.json"], zip.Entries.Select(e => e.FullName));
    }

    [Fact]
    public async Task Entfernte_Kontrolle_nennt_ihre_Systeme_wieder()
    {
        await Behebe("DEF-001");
        var vorher = Kurz(Assert.Single(await Auftraege()));
        await Importiere(new ZipBauer().Format(4).Modus("Verwaltungsserver").Beginn(DateTime.Now.AddMinutes(5).ToString("s")).Rolle("Worker").Bereich("CTX-W001", "defender", Defender(false)));
        var importe = (await _c.GetFromJsonAsync<JsonElement>($"/api/akten/{_id}/importe")).EnumerateArray().ToArray();
        (await _c.DeleteAsync($"/api/akten/{_id}/importe/{importe.Max(i => i.GetProperty("id").GetInt64())}")).EnsureSuccessStatusCode();
        Assert.Contains("CTX-W001 Worker: defender", Kurz(Assert.Single(await Auftraege())), StringComparison.Ordinal);
        Assert.Equal(vorher, Kurz(Assert.Single(await Auftraege())));
    }

    /// <summary>Lief die Kontrolle überall, kennt die Akte ohne sie wieder den Befund von vorher.</summary>
    [Fact]
    public async Task Entfernte_Kontrolle_aller_Systeme_bringt_Befund_und_Auftrag_zurueck()
    {
        await Behebe("DEF-001");
        var vorher = Kurz(Assert.Single(await Auftraege()));
        await Importiere(new ZipBauer().Format(4).Modus("Verwaltungsserver").Beginn(DateTime.Now.AddMinutes(5).ToString("s"))
            .Rolle("Worker").Bereich("CTX-W001", "defender", Defender(false)).Rolle("Server").Bereich("Bad Name", "defender", Defender(false)));
        Assert.Empty(await Auftraege());
        var importe = (await _c.GetFromJsonAsync<JsonElement>($"/api/akten/{_id}/importe")).EnumerateArray().ToArray();
        (await _c.DeleteAsync($"/api/akten/{_id}/importe/{importe.Max(i => i.GetProperty("id").GetInt64())}")).EnsureSuccessStatusCode();
        Assert.Equal(vorher, Kurz(Assert.Single(await Auftraege())));
    }

    [Fact]
    public async Task Nach_der_Kontrolle_wartet_nichts_mehr()
    {
        await Behebe("DEF-001");
        var beginn = DateTime.Now.AddMinutes(5).ToString("s");
        var antwort = await _c.PostAsync($"/api/akten/{_id}/import", new ByteArrayContent(new ZipBauer().Format(4).Modus("Verwaltungsserver").Beginn(beginn)
            .Rolle("Worker").Bereich("CTX-W001", "defender", Defender(false)).Rolle("Server").Bereich("Bad Name", "defender", Defender(false)).Bauen()));
        Assert.Equal(2, (await antwort.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("bereiche").GetInt32());
        Assert.Empty(await Auftraege());
    }
}
