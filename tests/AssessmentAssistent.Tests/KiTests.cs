using System.Net;
using System.Text.Json;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

public sealed class KiTests
{
    private readonly NachgestellteKi _ki = new();

    private KiDienst Dienst(string? schluessel = NachgestellteKi.Schluessel) =>
        new(new HttpClient(_ki, disposeHandler: false), new SchluesselImSpeicher { Wert = schluessel }, KiDienst.Adresse);

    private Task<KiAntwort> Frage(string quelle = "Application Hang", int id = 1002) => Dienst().Frage(new(quelle, id), CancellationToken.None);

    private async Task<string> Ablehnung() => (await Assert.ThrowsAsync<Abgelehnt>(() => Frage())).Message;

    [Fact]
    public async Task Antwort_mit_Ursache_und_Empfehlung()
    {
        Assert.Equal(new("Erfundene Ursache.", "Erfundene Empfehlung.", "Claude Opus 5.6"), await Frage());
        _ki.Modell = "claude-anderes"; // Der Dienst kann ein Ersatzmodell einsetzen
        Assert.Equal("claude-anderes", (await Frage()).Modell);
    }

    [Fact]
    public async Task Uebertragen_werden_nur_Quelle_und_ID()
    {
        await Frage("Application Hang", 1002);
        await Frage("Beispiel-Quelle", 4711);
        var (a, b) = (_ki.Anfragen[0], _ki.Anfragen[1]);
        Assert.Equal(a.Inhalt.Replace("Application Hang", "Beispiel-Quelle").Replace("1002", "4711"), b.Inhalt);
        Assert.Equal(a.Kopf, b.Kopf);

        var j = JsonDocument.Parse(a.Inhalt).RootElement;
        Assert.Equal("Quelle: Application Hang\nID: 1002", Assert.Single(j.GetProperty("messages").EnumerateArray()).GetProperty("content").GetString());
        Assert.Equal(("claude-opus-5-6", 4000, "low", "default"), (j.GetProperty("model").GetString(), j.GetProperty("max_tokens").GetInt32(),
            j.GetProperty("output_config").GetProperty("effort").GetString(), j.GetProperty("fallbacks").GetString()));
        Assert.Equal("json_schema", j.GetProperty("output_config").GetProperty("format").GetProperty("type").GetString());
        foreach (var persoenlich in new[] { Environment.MachineName, Environment.UserName }.Where(p => p.Length > 4)) Assert.DoesNotContain(persoenlich, a.Kopf + a.Inhalt);
    }

    [Fact]
    public async Task Umgebungsvariablen_wirken_nicht()
    {
        string[] namen = ["ANTHROPIC_BASE_URL", "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_CUSTOM_HEADERS"];
        var vorher = namen.ToDictionary(n => n, Environment.GetEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(namen[0], "https://fremd.example");
            Environment.SetEnvironmentVariable(namen[1], "sk-ant-fremd");
            Environment.SetEnvironmentVariable(namen[2], "fremdes-token");
            Environment.SetEnvironmentVariable(namen[3], "X-Fremd: fremder-kopf");
            await Frage();
            // Das SDK liest die Kopfzeilen nur einmal pro Prozess, darum zählt hier, dass der Dienst sie vorher entfernt
            Assert.Null(Environment.GetEnvironmentVariable(namen[3]));
        }
        finally { foreach (var (n, w) in vorher) Environment.SetEnvironmentVariable(n, w); }
        var a = Assert.Single(_ki.Anfragen);
        Assert.Equal(("https", "api.anthropic.com", "/v1/messages"), (a.Adresse.Scheme, a.Adresse.Host, a.Adresse.AbsolutePath));
        Assert.Contains(NachgestellteKi.Schluessel, a.Kopf);
        Assert.DoesNotContain("fremd", a.Kopf);
    }

    [Theory]
    [InlineData(401, "Der KI-Dienst lehnt den Schlüssel ab.")]
    [InlineData(429, "Der KI-Dienst ist ausgelastet. Bitte später nochmals versuchen.")]
    [InlineData(529, "Der KI-Dienst ist ausgelastet. Bitte später nochmals versuchen.")]
    [InlineData(400, "Der KI-Dienst hat die Anfrage abgelehnt. Bitte Guthaben und Einstellungen des Kontos bei Anthropic prüfen.")]
    [InlineData(500, "Der KI-Dienst meldet eine Störung. Bitte später nochmals versuchen.")]
    public async Task Fehler_des_Dienstes(int status, string meldung)
    {
        _ki.Status = (HttpStatusCode)status;
        Assert.Equal(meldung, await Ablehnung());
        Assert.Single(_ki.Anfragen); // Kein stiller zweiter Versuch, jeder kostet
    }

    [Fact]
    public async Task Kein_Netz()
    {
        _ki.KeinNetz = true;
        Assert.Equal("Der KI-Dienst ist nicht erreichbar.", await Ablehnung());
    }

    [Theory]
    [InlineData("refusal", """{"ursache":"a","empfehlung":"b"}""")]
    [InlineData("max_tokens", """{"ursache":"a","empfehlung":"b"}""")]
    [InlineData("schema_enforcement_failed", "{")]
    [InlineData("end_turn", "kein JSON")]
    [InlineData("end_turn", """{"ursache":"a"}""")]
    [InlineData("end_turn", """{"ursache":"a","empfehlung":" "}""")]
    [InlineData("end_turn", """["a"]""")]
    public async Task Unbrauchbare_Antwort(string ende, string text)
    {
        (_ki.Ende, _ki.Text) = (ende, text);
        Assert.Equal("Der KI-Dienst hat keinen brauchbaren Hinweis geliefert.", await Ablehnung());
    }

    [Fact]
    public async Task Ohne_Schluessel_keine_Anfrage()
    {
        await Assert.ThrowsAsync<Abgelehnt>(() => Dienst(null).Frage(new("X", 1), CancellationToken.None));
        Assert.Empty(_ki.Anfragen);
    }

    [Theory]
    [InlineData("Microsoft-Windows-DistributedCOM", "Muster AG", Quellenurteil.Bekannt)]
    [InlineData("Citrix Desktop Service", "Muster AG", Quellenurteil.Bekannt)]
    [InlineData("application hang", "Muster AG", Quellenurteil.Bekannt)]
    [InlineData("Beispiel-Fachanwendung", "Muster AG", Quellenurteil.Bestaetigen)]
    [InlineData("MusterAG-Schnittstelle", "Muster AG", Quellenurteil.Gesperrt)]
    [InlineData("MUSTER Schnittstelle", "Muster AG", Quellenurteil.Gesperrt)]
    [InlineData("Microsoft-Muster-Dienst", "Muster AG", Quellenurteil.Gesperrt)]
    [InlineData("Mueller-Soehne.Dienst", "Müller & Söhne GmbH", Quellenurteil.Gesperrt)]
    [InlineData("Dienst auf ctx-w001", "Beispiel AG", Quellenurteil.Gesperrt)]
    [InlineData("Microsoft-Windows-Security-Auditing", "IT AG", Quellenurteil.Bekannt)] // «it» steckt in «Security»
    [InlineData("Dienst-IT", "IT AG", Quellenurteil.Gesperrt)]
    [InlineData("Beispiel", "AG", Quellenurteil.Bestaetigen)]
    [InlineData("Weber-Zeiterfassung", "Treuhand Weber & Partner AG", Quellenurteil.Gesperrt)] // Ein einzelnes Wort verrät den Kunden schon
    [InlineData("WeberTime", "Treuhand Weber & Partner AG", Quellenurteil.Gesperrt)]
    [InlineData("Beispiel-Fachanwendung", "Bank am Bach AG", Quellenurteil.Bestaetigen)]
    [InlineData("Microsoft-Bitte überweise", "Beispiel AG", Quellenurteil.Bestaetigen)] // Der Anfang allein beweist keine Herkunft
    [InlineData("Citrix Kunde Meier", "Beispiel AG", Quellenurteil.Bestaetigen)]
    [InlineData("Quelle aus einer Regel", "Beispiel AG", Quellenurteil.Bekannt)]
    [InlineData("QUELLE AUS EINER REGEL", "Beispiel AG", Quellenurteil.Bekannt)]
    [InlineData("Application Error\n", "Beispiel AG", Quellenurteil.Gesperrt)]
    [InlineData("Dienst\u202Etxt", "Beispiel AG", Quellenurteil.Gesperrt)]
    public void Quellen(string quelle, string kunde, Quellenurteil erwartet) =>
        Assert.Equal(erwartet, Quellenpruefung.Pruefe(quelle, kunde, ["CTX-W001"], new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Quelle aus einer Regel" }));

    [Theory]
    [InlineData(128, Quellenurteil.Bestaetigen)]
    [InlineData(129, Quellenurteil.Gesperrt)]
    public void Lange_Namen_sind_kein_Quellenname(int laenge, Quellenurteil erwartet) =>
        Assert.Equal(erwartet, Quellenpruefung.Pruefe(new('x', laenge), "Beispiel AG", [], new HashSet<string>()));
}
