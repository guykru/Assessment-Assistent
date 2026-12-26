using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Tests;

public sealed class SchluesselablageTests
{
    private const string Schluessel = NachgestelltesGitHub.Schluessel;

    [Fact]
    public async Task Schluessel_steht_nirgends()
    {
        var github = new NachgestelltesGitHub { Status = HttpStatusCode.Unauthorized };
        using var app = new AppFactory { GitHub = github };
        var client = app.Client();
        Assert.False((await client.GetFromJsonAsync<JsonElement>("/api/updates")).GetProperty("schluesselVorhanden").GetBoolean());

        var texte = new StringBuilder();
        foreach (var antwort in new[]
        {
            await client.PutAsJsonAsync("/api/updates/schluessel", new { schluessel = $"  {Schluessel}\n" }), // Leerzeichen vom Kopieren stören nicht
            await client.PostAsync("/api/updates/suchen", null),
            await client.GetAsync("/api/updates"),
        }) texte.AppendLine(await antwort.Content.ReadAsStringAsync());
        Assert.Equal(Schluessel, app.Ablage.Wert);
        Assert.Contains("ungültig oder abgelaufen", texte.ToString());
        Assert.Contains("\"schluesselVorhanden\":true", texte.ToString());

        foreach (var datei in Directory.GetFiles(app.Ordner, "*", SearchOption.AllDirectories))
        {
            using var s = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var r = new StreamReader(s, Encoding.Latin1);
            texte.AppendLine(r.ReadToEnd());
        }
        Assert.DoesNotContain(Schluessel, texte.ToString());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/updates/schluessel")).StatusCode);
        Assert.Null(app.Ablage.Wert);
    }

    [Theory]
    [InlineData("")]
    [InlineData("kurz")]
    [InlineData("github_pat_mit Abstand")]
    [InlineData("github_pat_\"; delete-keychain")]
    [InlineData("github_pat_zeile\nzweite")]
    [InlineData(null)]
    public async Task Unzulaessige_Zeichen(string? eingabe)
    {
        using var app = new AppFactory();
        var antwort = await app.Client().PutAsJsonAsync("/api/updates/schluessel", new { schluessel = eingabe });
        Assert.Equal(HttpStatusCode.BadRequest, antwort.StatusCode);
        var text = await antwort.Content.ReadAsStringAsync();
        Assert.Contains("Das ist kein Leseschl", text);
        if (eingabe is { Length: > 0 }) Assert.DoesNotContain(eingabe.Split(' ', '"', '\n')[^1], text);
        Assert.Null(app.Ablage.Wert);
    }

    [Fact]
    public void Im_Container_liegt_der_Schluessel_in_einer_Datei()
    {
        var ordner = Directory.CreateTempSubdirectory("aa-secret-");
        try
        {
            var datei = Path.Combine(ordner.FullName, "github_schluessel");
            var ablage = new Dateiablage(datei, Schluesselart.GitHub);
            Assert.False(ablage.Vorhanden);
            Assert.Null(ablage.Lesen());
            File.WriteAllText(datei, Schluessel + "\n");
            Assert.True(ablage.Vorhanden);
            Assert.Equal(Schluessel, ablage.Lesen());
            Assert.False(ablage.Aenderbar);
            File.WriteAllText(datei, "mehrere\nZeilen");
            Assert.Contains("nicht lesbar", Assert.Throws<Abgelehnt>(() => ablage.Lesen()).Message);
        }
        finally { ordner.Delete(recursive: true); }
    }

    [Fact]
    public async Task Im_Container_nicht_aenderbar()
    {
        using var app = new AppFactory { Ablage = new() { Aenderbar = false } };
        Assert.Equal(HttpStatusCode.Conflict, (await app.Client().PutAsJsonAsync("/api/updates/schluessel", new { schluessel = Schluessel })).StatusCode);
    }

    [Fact]
    public void Jeder_Dienst_nimmt_nur_seinen_Schluessel()
    {
        Assert.Equal(NachgestellteKi.Schluessel, Schluesselart.Ki.Geprueft($" {NachgestellteKi.Schluessel}\n"));
        foreach (var falsch in new[] { Schluessel, "sk-ant-kurz", "sk-ant-mit Abstand 12345678901234", NachgestellteKi.Schluessel + "\"", null })
            Assert.StartsWith("Das ist kein Schlüssel von Anthropic.", Assert.Throws<Abgelehnt>(() => Schluesselart.Ki.Geprueft(falsch)).Message);
        Assert.False(Schluesselart.GitHub.Gueltig(NachgestellteKi.Schluessel));
    }

    /// <summary>Läuft nur unter Windows und auf dem Mac, dort mit der echten Ablage des Systems. Siehe pakete.yml.</summary>
    [Theory]
    [InlineData("github", "github_pat_erster_Wert_1", Schluessel)]
    [InlineData("ki", "sk-ant-erster_Wert-12345678", NachgestellteKi.Schluessel)]
    public void Ablage_des_Systems_speichert_und_liest(string name, string erster, string wert)
    {
        var art = name == "ki" ? Schluesselart.Ki : Schluesselart.GitHub;
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS()) return;
        var ordner = Directory.CreateTempSubdirectory("aa-ablage-");
        try
        {
            ISchluesselablage ablage = OperatingSystem.IsWindows() ? new Windowsablage(ordner.FullName, art) : new Schluesselbund("ch.flexunite.assessment-assistent.test", art);
            ablage.Entfernen();
            Assert.False(ablage.Vorhanden);
            Assert.Null(ablage.Lesen());
            ablage.Speichern(erster);
            ablage.Speichern(wert);
            Assert.True(ablage.Vorhanden);
            Assert.Equal(wert, ablage.Lesen());
            foreach (var datei in ordner.GetFiles()) Assert.DoesNotContain(wert, File.ReadAllText(datei.FullName, Encoding.Latin1));
            if (OperatingSystem.IsWindows())
            {
                File.WriteAllText(ordner.GetFiles().Single().FullName, "beschädigt");
                Assert.Contains("nicht lesbar", Assert.Throws<Abgelehnt>(() => ablage.Lesen()).Message);
            }
            ablage.Entfernen();
            Assert.False(ablage.Vorhanden);
        }
        finally { ordner.Delete(recursive: true); }
    }
}
