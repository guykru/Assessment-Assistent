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

    // ---------- Analyse und Nachfrage ----------

    private const string Gut = """
        {"zusammenfassung":"Am ehesten Add-in A.","ursachen":[{"titel":"Add-in A stürzt ab","dafuer":[{"text":"Alle nennen Modul A.","angaben":[2,99,2]}],"dagegen":[{"text":"Nichts.","angaben":[99]}],"pruefen":"Auf Worker 1 abschalten, siehe https://fremd.example/x.","bedeutung":"Dann liegt es daran."}],"fehlt":["Speicherabbild"]}
        """;
    private static readonly Angabe[] Zwei = [new(1, "Befund: Outlook stürzt ab."), new(2, "4-mal: Modul Modul A.")];
    private static readonly Analyse Erste = new([new("Add-in A", [new("Weil.", [2])], [], "Abschalten.", "Dann ja.")], ["Speicherabbild"]);

    /// <summary>Alle Texte einer Anfrage, samt der Anweisung.</summary>
    private static string[] Texte(string inhalt)
    {
        var j = JsonDocument.Parse(inhalt).RootElement;
        return [j.GetProperty("system").GetString()!, .. j.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("content").GetString()!)];
    }

    [Fact]
    public async Task Eine_Analyse_mit_Belegen()
    {
        _ki.Text = Gut;
        var a = await Dienst().Analysiere(Zwei, CancellationToken.None);
        Assert.Equal("Claude Opus 5.6", a.Modell);
        var u = Assert.Single(a.Analyse.Ursachen);
        Assert.Equal([2], Assert.Single(u.Dafuer).Angaben);
        Assert.Empty(Assert.Single(u.Dagegen).Angaben); // Nummer 99 gibt es nicht
        Assert.Equal("Auf Worker 1 abschalten, siehe [Link entfernt]", u.Pruefen);
        Assert.Equal(["Speicherabbild"], a.Analyse.Fehlt);
        Assert.Equal("Am ehesten Add-in A.", a.Analyse.Zusammenfassung);

        var gesendet = Assert.Single(_ki.Anfragen).Inhalt;
        var j = JsonDocument.Parse(gesendet).RootElement;
        Assert.Equal(("claude-opus-5-6", 16000, "medium", "default"), (j.GetProperty("model").GetString(), j.GetProperty("max_tokens").GetInt32(), j.GetProperty("output_config").GetProperty("effort").GetString(), j.GetProperty("fallbacks").GetString()));
        Assert.Equal("1. Befund: Outlook stürzt ab.\n2. 4-mal: Modul Modul A.", Texte(gesendet)[1]);
        Assert.All(Texte(gesendet), t => Assert.Contains(t, KiDienst.Uebertragungstext(Zwei)));
    }

    [Fact]
    public async Task Eine_Nachfrage_wiederholt_den_Verlauf_ohne_Denkbloecke()
    {
        _ki.Text = """{"antwort":"Ja, www.fremd.example hilft.","angaben":[1,7]}""";
        Fragerunde[] verlauf = [new("Erste Frage?", "Erste Antwort.", [1])];
        var a = await Dienst().Frage(Zwei, Erste, verlauf, "Zweite Frage?", CancellationToken.None);
        Assert.Equal(("Ja, [Link entfernt] hilft.", "Claude Opus 5.6"), (a.Antwort, a.Modell));
        Assert.Equal([1], a.Angaben);

        var gesendet = Assert.Single(_ki.Anfragen).Inhalt;
        var rollen = JsonDocument.Parse(gesendet).RootElement.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("role").GetString());
        Assert.Equal(["user", "assistant", "user", "assistant", "user"], rollen);
        var texte = Texte(gesendet);
        Assert.Contains("Add-in A", texte[2]);
        Assert.Equal(("Erste Frage?", "Zweite Frage?"), (texte[3], texte[5]));
        Assert.Contains("Erste Antwort.", texte[4]);
        Assert.DoesNotContain("thinking", gesendet);
        Assert.All(texte, t => Assert.Contains(t, KiDienst.Uebertragungstext(Zwei, Erste, verlauf, "Zweite Frage?")));
    }

    [Fact]
    public async Task Hoechstens_drei_Ursachen_oder_nur_was_fehlt()
    {
        const string eine = """{"titel":"T","dafuer":[],"dagegen":[],"pruefen":"P","bedeutung":"B"}""";
        _ki.Text = $$"""{"ursachen":[{{eine}},{{eine}},{{eine}},{{eine}}],"fehlt":[]}""";
        Assert.Equal(3, (await Dienst().Analysiere(Zwei, CancellationToken.None)).Analyse.Ursachen.Count);
        _ki.Text = """{"ursachen":[],"fehlt":["Zeitpunkte"]}""";
        Assert.Empty((await Dienst().Analysiere(Zwei, CancellationToken.None)).Analyse.Ursachen);
    }

    [Theory]
    [InlineData("schema_enforcement_failed", Gut)]
    [InlineData("end_turn", "{")]
    [InlineData("end_turn", "null")]
    [InlineData("end_turn", """{"ursachen":[],"fehlt":[]}""")]
    [InlineData("end_turn", """{"ursachen":[{"titel":" ","dafuer":[],"dagegen":[],"pruefen":"P","bedeutung":"B"}],"fehlt":["x"]}""")]
    [InlineData("end_turn", """{"ursachen":[{"titel":"T"}],"fehlt":["x"]}""")]
    [InlineData("end_turn", """{"ursachen":[null],"fehlt":["x"]}""")]
    public async Task Unbrauchbare_Analyse(string ende, string text)
    {
        (_ki.Ende, _ki.Text) = (ende, text);
        Assert.Equal("Der KI-Dienst hat keine brauchbare Analyse geliefert.", (await Assert.ThrowsAsync<Abgelehnt>(() => Dienst().Analysiere(Zwei, CancellationToken.None))).Message);
    }

    [Theory]
    [InlineData("refusal", "Der KI-Dienst hat die Antwort aus Sicherheitsgründen verweigert. Nochmals senden hilft kaum.")]
    [InlineData("max_tokens", "Die Antwort der KI war zu lang und brach ab. Bitte nochmals versuchen.")]
    [InlineData("model_context_window_exceeded", "Die Antwort der KI war zu lang und brach ab. Bitte nochmals versuchen.")]
    public async Task Der_Grund_steht_in_der_Meldung(string ende, string meldung)
    {
        (_ki.Ende, _ki.Text) = (ende, Gut);
        Assert.Equal(meldung, (await Assert.ThrowsAsync<Abgelehnt>(() => Dienst().Analysiere(Zwei, CancellationToken.None))).Message);
        Assert.Equal(meldung, (await Assert.ThrowsAsync<Abgelehnt>(() => Dienst().Frage(Zwei, Erste, [], "F", CancellationToken.None))).Message);
        Assert.Equal(meldung, await Ablehnung());
    }

    [Theory]
    [InlineData("<html>Anmeldung am Proxy</html>")]
    [InlineData("")]
    [InlineData("{\"id\":")]
    public async Task Eine_fremde_Antwort_nennt_den_Proxy(string roh)
    {
        _ki.Roh = roh;
        Assert.Equal("Die Antwort liess sich nicht lesen. Vielleicht greift ein Proxy im Netz ein.", (await Assert.ThrowsAsync<Abgelehnt>(() => Dienst().Analysiere(Zwei, CancellationToken.None))).Message);
    }

    [Theory]
    [InlineData("Ein Add-in-Fehler, siehe Restart-Manager und Stop-Code.", "Ein Add-in-Fehler, siehe Restart-Manager und Stop-Code.")]
    [InlineData("Führe aus: Remove-Item C:\\Windows -Recurse; reg add HKLM\\X /v Y. Dann prüfen.", "Führe aus: [Befehl entfernt]; [Befehl entfernt]. Dann prüfen.")]
    [InlineData("Mit sfc /scannow prüfen", "Mit [Befehl entfernt]")]
    [InlineData("Restart-Service Spooler", "[Befehl entfernt]")]
    [InlineData("Zu 80 % sicher liegt es daran.", "[Prozentangabe entfernt] liegt es daran.")]
    [InlineData("Mit 70-prozentiger Wahrscheinlichkeit der Treiber.", "[Prozentangabe entfernt] der Treiber.")]
    [InlineData("Wahrscheinlichkeit: 90%", "[Prozentangabe entfernt]")]
    [InlineData("Der Speicher war zu 95 % belegt.", "Der Speicher war zu 95 % belegt.")]
    [InlineData("Siehe boese.example/pfad, mailto:a@b.example und javascript:alert(1)", "Siehe [Link entfernt] [Link entfernt] und [Link entfernt]")]
    public async Task Befehle_Prozentangaben_und_Links_fallen_weg(string von, string erwartet)
    {
        _ki.Text = JsonSerializer.Serialize(new { antwort = von, angaben = Array.Empty<int>() });
        Assert.Equal(erwartet, (await Dienst().Frage(Zwei, Erste, [], "F", CancellationToken.None)).Antwort);
    }

    [Fact]
    public async Task Lange_Texte_werden_gekuerzt()
    {
        var lang = new string('x', 4000);
        var beleg = new { text = lang, angaben = new[] { 1 } };
        _ki.Text = JsonSerializer.Serialize(new { zusammenfassung = lang, ursachen = new[] { new { titel = lang, dafuer = Enumerable.Repeat(beleg, 9), dagegen = new[] { beleg }, pruefen = lang, bedeutung = lang } }, fehlt = new[] { lang } });
        var a = (await Dienst().Analysiere(Zwei, CancellationToken.None)).Analyse;
        var u = a.Ursachen[0];
        Assert.Equal((400, 200, 4, 600, 600, 600, 300), (a.Zusammenfassung.Length, u.Titel.Length, u.Dafuer.Count, u.Dafuer[0].Text.Length, u.Pruefen.Length, u.Bedeutung.Length, a.Fehlt[0].Length));
        Assert.EndsWith("x …", u.Pruefen);
        Assert.True(KiDienst.Stimmig(a, Zwei));
    }

    [Theory]
    [InlineData("claude-opus-5-6", "Claude Opus 5.6")]
    [InlineData("claude-opus-4-8", "Claude Opus 4.8")]
    [InlineData("claude-sonnet-5", "Claude Sonnet 5")]
    [InlineData("claude-haiku-4-5-20251001", "Claude Haiku 4.5")]
    [InlineData("etwas-anderes", "etwas-anderes")]
    public async Task Das_Modell_hat_einen_lesbaren_Namen(string kennung, string name)
    {
        (_ki.Text, _ki.Modell) = (Gut, kennung);
        Assert.Equal(name, (await Dienst().Analysiere(Zwei, CancellationToken.None)).Modell);
    }

    [Theory]
    [InlineData("""{"antwort":" ","angaben":[]}""")]
    [InlineData("""{"antwort":"Ja"}""")]
    public async Task Unbrauchbare_Antwort_auf_eine_Nachfrage(string text)
    {
        _ki.Text = text;
        Assert.Equal("Der KI-Dienst hat keine brauchbare Antwort geliefert.", (await Assert.ThrowsAsync<Abgelehnt>(() => Dienst().Frage(Zwei, Erste, [], "F", CancellationToken.None))).Message);
    }

    [Fact]
    public async Task Auch_beim_Hinweis_steht_alles_im_Uebertragungstext()
    {
        await Frage("Application Hang", 1002);
        Assert.All(Texte(_ki.Anfragen[0].Inhalt), t => Assert.Contains(t, KiDienst.Uebertragungstext(new EreignisId("Application Hang", 1002))));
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
