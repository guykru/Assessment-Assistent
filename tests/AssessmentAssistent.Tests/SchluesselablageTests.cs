using System.Net;
using System.Net.Http.Json;
using System.Text;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Tests;

public sealed class SchluesselablageTests
{
    private const string Schluessel = NachgestellteKi.Schluessel;

    [Theory]
    [InlineData("")]
    [InlineData("kurz")]
    [InlineData("sk-ant-mit Abstand 12345678901234")]
    [InlineData("sk-ant-1234567890123456789\"; delete-keychain")]
    [InlineData("sk-ant-1234567890123456789\nzweite")]
    [InlineData(null)]
    public async Task Unzulaessige_Zeichen(string? eingabe)
    {
        using var app = new AppFactory();
        var antwort = await app.Client().PutAsJsonAsync("/api/ki/schluessel", new { schluessel = eingabe });
        Assert.Equal(HttpStatusCode.BadRequest, antwort.StatusCode);
        var text = await antwort.Content.ReadAsStringAsync();
        Assert.Contains("Das ist kein Schl", text);
        if (eingabe is { Length: > 0 }) Assert.DoesNotContain(eingabe.Split(' ', '"', '\n')[^1], text);
        Assert.Null(app.KiAblage.Wert);
    }

    [Fact]
    public void Im_Container_liegt_der_Schluessel_in_einer_Datei()
    {
        var ordner = Directory.CreateTempSubdirectory("aa-secret-");
        try
        {
            var datei = Path.Combine(ordner.FullName, "ki_schluessel");
            var ablage = new Dateiablage(datei, Schluesselart.Ki);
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
        using var app = new AppFactory { KiAblage = new() { Aenderbar = false } };
        Assert.Equal(HttpStatusCode.Conflict, (await app.Client().PutAsJsonAsync("/api/ki/schluessel", new { schluessel = Schluessel })).StatusCode);
    }

    [Fact]
    public void Nur_ein_Schluessel_von_Anthropic()
    {
        Assert.Equal(Schluessel, Schluesselart.Ki.Geprueft($" {Schluessel}\n"));
        foreach (var falsch in new[] { "github_pat_ERFUNDEN1234567890", "sk-ant-kurz", "sk-ant-mit Abstand 12345678901234", Schluessel + "\"", null })
            Assert.StartsWith("Das ist kein Schlüssel von Anthropic.", Assert.Throws<Abgelehnt>(() => Schluesselart.Ki.Geprueft(falsch)).Message);
    }

    /// <summary>Läuft nur unter Windows und auf dem Mac, dort mit der echten Ablage des Systems. Siehe pakete.yml.</summary>
    [Fact]
    public void Ablage_des_Systems_speichert_und_liest()
    {
        var art = Schluesselart.Ki;
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS()) return;
        var ordner = Directory.CreateTempSubdirectory("aa-ablage-");
        try
        {
            ISchluesselablage ablage = OperatingSystem.IsWindows() ? new Windowsablage(ordner.FullName, art) : new Schluesselbund("ch.flexunite.assessment-assistent.test", art);
            ablage.Entfernen();
            Assert.False(ablage.Vorhanden);
            Assert.Null(ablage.Lesen());
            ablage.Speichern("sk-ant-erster_Wert-12345678");
            ablage.Speichern(Schluessel);
            Assert.True(ablage.Vorhanden);
            Assert.Equal(Schluessel, ablage.Lesen());
            foreach (var datei in ordner.GetFiles()) Assert.DoesNotContain(Schluessel, File.ReadAllText(datei.FullName, Encoding.Latin1));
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
