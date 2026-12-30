using System.Net;
using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Updates;

/// <param name="Fehlt">Meldung, wenn es die Datei nicht gibt.</param>
/// <param name="Folge">Was ein Abbruch bedeutet, als ganzer Satz.</param>
public sealed record Ladeauftrag(string Art, long Hoechstens, string Fehlt, string Folge);

/// <summary>Lädt eine Datei von GitHub, ohne Anmeldung und ohne eigene Angaben.</summary>
public sealed class GitHubLader(HttpClient http)
{
    private static readonly TimeSpan Geduld = TimeSpan.FromSeconds(60);

    /// <summary>Folgt Weiterleitungen selbst. Der HttpClient darf es nicht, siehe Program.cs.</summary>
    public static HttpClient NeuerClient() => new(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(20) }) { Timeout = Timeout.InfiniteTimeSpan };

    /// <param name="vertraut">Nur darunter genügt eine Adresse ohne «https».</param>
    public async Task Laden(Uri adresse, Uri vertraut, Ladeauftrag auftrag, Stream ziel, CancellationToken ct)
    {
        using var antwort = await Fragen(adresse, vertraut, auftrag, ct);
        try
        {
            await using var strom = await antwort.Content.ReadAsStreamAsync(ct);
            var puffer = new byte[81920];
            long gelesen = 0;
            while (true)
            {
                using var frist = CancellationTokenSource.CreateLinkedTokenSource(ct);
                frist.CancelAfter(Geduld);
                var n = await strom.ReadAsync(puffer, frist.Token);
                if (n == 0) return;
                if ((gelesen += n) > auftrag.Hoechstens) throw new Abgelehnt(409, $"Die Datei ist zu gross. {auftrag.Folge}");
                await ziel.WriteAsync(puffer.AsMemory(0, n), ct);
            }
        }
        catch (Exception e) when (e is IOException or HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new Abgelehnt(409, "Der Download ist abgebrochen. Bitte noch einmal versuchen.");
        }
    }

    private async Task<HttpResponseMessage> Fragen(Uri adresse, Uri vertraut, Ladeauftrag auftrag, CancellationToken ct)
    {
        for (var schritt = 0; schritt < 5; schritt++)
        {
            if (adresse.Scheme != Uri.UriSchemeHttps && !vertraut.IsBaseOf(adresse)) throw new Abgelehnt(409, $"GitHub verweist auf eine unsichere Adresse. {auftrag.Folge}");
            using var anfrage = new HttpRequestMessage(HttpMethod.Get, adresse);
            anfrage.Headers.UserAgent.ParseAdd("AssessmentAssistent");
            anfrage.Headers.Accept.ParseAdd(auftrag.Art);

            HttpResponseMessage antwort;
            using var frist = CancellationTokenSource.CreateLinkedTokenSource(ct);
            frist.CancelAfter(Geduld);
            try { antwort = await http.SendAsync(anfrage, HttpCompletionOption.ResponseHeadersRead, frist.Token); }
            catch (Exception e) when (e is HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested))
            {
                throw new Abgelehnt(409, "GitHub ist nicht erreichbar.");
            }
            if (antwort.IsSuccessStatusCode) return antwort;
            using (antwort)
            {
                if (antwort.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect
                    && antwort.Headers.Location is { } ziel)
                {
                    adresse = new(adresse, ziel);
                    continue;
                }
                throw antwort.StatusCode switch
                {
                    HttpStatusCode.NotFound => new Abgelehnt(409, auftrag.Fehlt),
                    // Ohne Anmeldung erlaubt GitHub je Internetanschluss 60 Anfragen pro Stunde
                    HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests => new(409, "GitHub nimmt im Moment keine weiteren Anfragen an. Bitte in einer Stunde noch einmal versuchen."),
                    _ => Stoerung(),
                };
            }
        }
        throw Stoerung();
    }

    internal static Abgelehnt Stoerung() => new(409, "GitHub antwortet mit einem Fehler. Bitte später noch einmal versuchen.");
}
