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

/// <summary>Liest die Releases des öffentlichen Repositorys, ohne Anmeldung. Ob eine Datei echt ist, entscheidet allein ihre Signatur.</summary>
public sealed class GitHubReleases(GitHubLader lader)
{
    private const long GroessteDatei = 1_000_000_000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private sealed record GhDatei(string Name, Uri Url, long Size);
    private sealed record GhRelease(string TagName, string? Body, DateTime? PublishedAt, GhDatei[] Assets);

    /// <summary>Gibt null zurück, wenn es nichts Neueres gibt.</summary>
    public async Task<Release?> Neueste(Updatequelle quelle, CancellationToken ct)
    {
        using var inhalt = new MemoryStream();
        await Laden(quelle, new(quelle.Api, "repos/guykru/Assessment-Assistent/releases/latest"), "application/vnd.github+json", inhalt, 5_000_000, ct);
        GhRelease r;
        try { r = JsonSerializer.Deserialize<GhRelease>(inhalt.ToArray(), Json)!; }
        catch (JsonException) { throw GitHubLader.Stoerung(); }

        var version = r?.TagName?.TrimStart('v') ?? "";
        if (r is null || !Versionen.IstNeuer(version, quelle.Installiert)) return null;
        var name = quelle.Dateiname(version);
        var datei = r.Assets?.FirstOrDefault(a => a.Name == name);
        var sig = r.Assets?.FirstOrDefault(a => a.Name == name + ".sig");
        if (datei is null || sig is null) throw new Abgelehnt(409, $"Version {version} enthält keine signierte Datei für dieses System.");
        return new(version, r.Body ?? "", r.PublishedAt ?? DateTime.UtcNow, datei.Size, datei.Url, sig.Url);
    }

    public Task Datei(Updatequelle quelle, Uri adresse, Stream ziel, CancellationToken ct) =>
        Laden(quelle, adresse, "application/octet-stream", ziel, GroessteDatei, ct);

    private Task Laden(Updatequelle quelle, Uri adresse, string art, Stream ziel, long hoechstens, CancellationToken ct) =>
        lader.Laden(adresse, quelle.Api, new(art, hoechstens, "Kein Release gefunden.", "Das Update wird nicht installiert."), ziel, ct);
}
