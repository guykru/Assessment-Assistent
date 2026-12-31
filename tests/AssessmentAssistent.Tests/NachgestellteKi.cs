using System.Net;
using System.Text;
using System.Text.Json;

namespace AssessmentAssistent.Tests;

/// <summary>Antwortet wie der KI-Dienst und merkt sich jede Anfrage.</summary>
public sealed class NachgestellteKi : HttpMessageHandler
{
    public const string Schluessel = "sk-ant-api03-ERFUNDEN-abc_123456789";
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public string Text { get; set; } = """{"ursache":"Erfundene Ursache.","empfehlung":"Erfundene Empfehlung."}""";
    public string Ende { get; set; } = "end_turn";
    public string Modell { get; set; } = "claude-opus-5-6";
    /// <summary>Statt einer Antwort des Dienstes, etwa die Anmeldeseite eines Proxys.</summary>
    public string? Roh { get; set; }
    public bool KeinNetz { get; set; }
    public Func<Task>? BeimFragen { get; set; }
    public List<(Uri Adresse, string Kopf, string Inhalt)> Anfragen { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
    {
        var inhalt = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
        lock (Anfragen) Anfragen.Add((anfrage.RequestUri!, anfrage.Headers.ToString(), inhalt));
        if (BeimFragen is { } warte) await warte();
        if (KeinNetz) throw new HttpRequestException("kein Netz");
        object antwort = Status == HttpStatusCode.OK
            ? new
            {
                id = "msg_1", type = "message", role = "assistant", model = Modell, stop_reason = Ende, stop_sequence = (string?)null,
                content = new object[] { new { type = "thinking", thinking = "", signature = "x" }, new { type = "text", text = Text } },
                usage = new { input_tokens = 1, output_tokens = 1 },
            }
            : new { type = "error", error = new { type = "erfunden", message = "Meldung mit " + Schluessel } };
        return new(Status) { Content = new StringContent(Roh ?? JsonSerializer.Serialize(antwort), Encoding.UTF8, "application/json") };
    }
}
