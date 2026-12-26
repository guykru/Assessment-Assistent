using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Ki;

/// <summary>Fragt Claude von Anthropic. Adresse und Schlüssel sind fest gesetzt, Umgebungsvariablen des SDK wirken nicht.</summary>
public sealed class KiDienst(HttpClient http, ISchluesselablage ablage, Uri adresse) : IKiDienst
{
    public static readonly Uri Adresse = new("https://api.anthropic.com");
    private const string Modell = "claude-opus-5-6", Modellname = "Claude Opus 5.6";

    private const string Anweisung = """
        Du hilfst einem erfahrenen Administrator von Citrix- und Microsoft-Umgebungen. Er nennt dir Quelle und ID eines Eintrags aus dem Ereignisprotokoll von Windows, mehr ist nicht bekannt.
        Nenne die wahrscheinlichste Ursache und eine Empfehlung, was er als Nächstes prüfen soll. Je höchstens zwei kurze Sätze.
        Schreibe Deutsch mit Schweizer Rechtschreibung (ss statt ß, «» als Anführungszeichen), ohne Formatierung.
        Benenne Unsicherheit. Kennst du das Ereignis nicht, sag das bei der Ursache und empfiehl, den Text des Eintrags und den Hersteller der Quelle beizuziehen. Erfinde nichts.
        Keine Links. Keine Befehle, die etwas ändern.
        """;

    private static readonly Dictionary<string, JsonElement> Schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>("""
        {"type":"object","properties":{"ursache":{"type":"string"},"empfehlung":{"type":"string"}},"required":["ursache","empfehlung"],"additionalProperties":false}
        """)!;

    /// <summary>Folgt keiner Weiterleitung, damit der Schlüssel nirgends sonst hingeht. Die Frist setzt das SDK.</summary>
    public static HttpClient NeuerClient() => new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };

    public async Task<KiAntwort> Frage(EreignisId ereignis, CancellationToken ct)
    {
        var schluessel = ablage.Lesen() ?? throw new Abgelehnt(409, "Bitte zuerst den Schlüssel für die KI-Hinweise eintragen.");
        // Fremde Kopfzeilen lassen sich im SDK nicht abwählen, sie könnten sogar einen anderen Schlüssel mitgeben.
        Environment.SetEnvironmentVariable("ANTHROPIC_CUSTOM_HEADERS", null);
        var client = new AnthropicClient { ApiKey = schluessel, BaseUrl = adresse.ToString(), HttpClient = http, Timeout = TimeSpan.FromSeconds(60), MaxRetries = 0 };
        BetaMessage antwort;
        try
        {
            antwort = await client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = Modell,
                MaxTokens = 4000,
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                OutputConfig = new BetaOutputConfig { Effort = Effort.Low, Format = new BetaJsonOutputFormat { Schema = Schema } },
                System = Anweisung,
                Messages = [new BetaUserMessageParam { Content = $"Quelle: {ereignis.Quelle}\nID: {ereignis.Id}" }],
            }, ct);
        }
        // Die Meldungen des SDK bleiben hier: Sie könnten Teile der Anfrage enthalten.
        catch (AnthropicApiException e) { throw Fehler((int)e.StatusCode); }
        catch (AnthropicInvalidDataException) { throw Unbrauchbar(); }
        catch (Exception e) when (e is AnthropicException or HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new Abgelehnt(409, "Der KI-Dienst ist nicht erreichbar.");
        }
        return Lies(antwort);
    }

    private static KiAntwort Lies(BetaMessage antwort)
    {
        try
        {
            // Abgelehnt, abgeschnitten oder nicht im Schema: Dann ist auch ein vorhandener Text nicht brauchbar.
            if (antwort.StopReason?.Raw() != "end_turn") throw Unbrauchbar();
            var text = antwort.Content.Select(b => b.Value).OfType<BetaTextBlock>().LastOrDefault()?.Text;
            var inhalt = JsonSerializer.Deserialize<Dictionary<string, string>>(text ?? "");
            var (ursache, empfehlung) = (inhalt?.GetValueOrDefault("ursache")?.Trim(), inhalt?.GetValueOrDefault("empfehlung")?.Trim());
            if (string.IsNullOrEmpty(ursache) || string.IsNullOrEmpty(empfehlung)) throw Unbrauchbar();
            var modell = antwort.Model.Raw();
            return new(ursache, empfehlung, modell == Modell ? Modellname : modell);
        }
        catch (Exception e) when (e is JsonException or AnthropicInvalidDataException) { throw Unbrauchbar(); }
    }

    private static Abgelehnt Unbrauchbar() => new(409, "Der KI-Dienst hat keinen brauchbaren Hinweis geliefert.");

    private static Abgelehnt Fehler(int status) => new(409, status switch
    {
        401 => "Der KI-Dienst lehnt den Schlüssel ab.",
        429 or 529 => "Der KI-Dienst ist ausgelastet. Bitte später nochmals versuchen.",
        >= 400 and < 500 => "Der KI-Dienst hat die Anfrage abgelehnt. Bitte Guthaben und Einstellungen des Kontos bei Anthropic prüfen.",
        _ => "Der KI-Dienst meldet eine Störung. Bitte später nochmals versuchen.",
    });
}
