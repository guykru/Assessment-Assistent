using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text.Json;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Updates;

/// <summary>Woher Updates kommen und was zu dieser Installation passt.</summary>
/// <param name="Dateiname">Name der Datei für dieses System, zu einer Version.</param>
/// <param name="Vertraute">Öffentliche Schlüssel, siehe Vertrauen.</param>
public sealed record Updatequelle(string Installiert, Func<string, string> Dateiname, IReadOnlyCollection<string> Vertraute)
{
    public Uri Api { get; init; } = new("https://api.github.com/");

    public static Updatequelle Eigene(Umgebung umgebung)
    {
        var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        return new(Programm.Version, version => $"AssessmentAssistent-{version}" + (
            OperatingSystem.IsWindows() ? ".msi"
            : OperatingSystem.IsMacOS() ? $"-mac-{arch}.zip"
            : $"-docker-{(arch == "x64" ? "amd64" : arch)}.tar.gz"), Vertrauen.Eingebaut);
    }
}

public sealed record Release(string Version, string Notizen, DateTime Veroeffentlicht, long Groesse, Uri Datei, Uri Signatur);

/// <summary>Liest die Releases des privaten Repositorys. Der Schlüssel geht nur an die Schnittstelle von GitHub, nie an das Ziel einer Weiterleitung.</summary>
public sealed class GitHubReleases(HttpClient http)
{
    private const long GroessteDatei = 1_000_000_000;
    private static readonly TimeSpan Geduld = TimeSpan.FromSeconds(60);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private sealed record GhDatei(string Name, Uri Url, long Size);
    private sealed record GhRelease(string TagName, string? Body, DateTime? PublishedAt, GhDatei[] Assets);

    /// <summary>Folgt Weiterleitungen selbst. Der HttpClient darf es nicht, siehe Program.cs.</summary>
    public static HttpClient NeuerClient() => new(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(20) }) { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>Gibt null zurück, wenn es nichts Neueres gibt.</summary>
    public async Task<Release?> Neueste(Updatequelle quelle, string schluessel, CancellationToken ct)
    {
        using var inhalt = new MemoryStream();
        await Laden(quelle, new(quelle.Api, "repos/guykru/Assessment-Assistent/releases/latest"), "application/vnd.github+json", schluessel, inhalt, 5_000_000, ct);
        GhRelease r;
        try { r = JsonSerializer.Deserialize<GhRelease>(inhalt.ToArray(), Json)!; }
        catch (JsonException) { throw Stoerung(); }

        var version = r?.TagName?.TrimStart('v') ?? "";
        if (r is null || !Versionen.IstNeuer(version, quelle.Installiert)) return null;
        var name = quelle.Dateiname(version);
        var datei = r.Assets?.FirstOrDefault(a => a.Name == name);
        var sig = r.Assets?.FirstOrDefault(a => a.Name == name + ".sig");
        if (datei is null || sig is null) throw new Abgelehnt(409, $"Version {version} enthält keine signierte Datei für dieses System.");
        return new(version, r.Body ?? "", r.PublishedAt ?? DateTime.UtcNow, datei.Size, datei.Url, sig.Url);
    }

    public Task Datei(Updatequelle quelle, Uri adresse, string schluessel, Stream ziel, CancellationToken ct) =>
        Laden(quelle, adresse, "application/octet-stream", schluessel, ziel, GroessteDatei, ct);

    private async Task Laden(Updatequelle quelle, Uri adresse, string art, string schluessel, Stream ziel, long hoechstens, CancellationToken ct)
    {
        using var antwort = await Fragen(quelle, adresse, art, schluessel, ct);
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
                if ((gelesen += n) > hoechstens) throw new Abgelehnt(409, "Die Datei ist zu gross. Das Update wird nicht installiert.");
                await ziel.WriteAsync(puffer.AsMemory(0, n), ct);
            }
        }
        catch (Exception e) when (e is IOException or HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new Abgelehnt(409, "Der Download ist abgebrochen. Bitte noch einmal versuchen.");
        }
    }

    private async Task<HttpResponseMessage> Fragen(Updatequelle quelle, Uri adresse, string art, string schluessel, CancellationToken ct)
    {
        for (var schritt = 0; schritt < 5; schritt++)
        {
            var anApi = quelle.Api.IsBaseOf(adresse);
            if (adresse.Scheme != Uri.UriSchemeHttps && !anApi) throw new Abgelehnt(409, "GitHub verweist auf eine unsichere Adresse. Das Update wird nicht geladen.");
            using var anfrage = new HttpRequestMessage(HttpMethod.Get, adresse);
            anfrage.Headers.UserAgent.ParseAdd("AssessmentAssistent");
            anfrage.Headers.Accept.ParseAdd(art);
            if (anApi) anfrage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", schluessel);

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
                    HttpStatusCode.Unauthorized => new Abgelehnt(409, "Der Leseschlüssel ist ungültig oder abgelaufen. Bitte einen neuen eintragen."),
                    HttpStatusCode.NotFound => new(409, "Kein Release gefunden, oder der Schlüssel hat keinen Zugriff auf das Repository."),
                    HttpStatusCode.Forbidden => new(409, "GitHub verweigert den Zugriff. Der Schlüssel braucht Leserecht auf «Contents»."),
                    _ => Stoerung(),
                };
            }
        }
        throw Stoerung();
    }

    private static Abgelehnt Stoerung() => new(409, "GitHub antwortet mit einem Fehler. Bitte später noch einmal versuchen.");
}
