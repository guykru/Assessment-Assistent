using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Start;
using AssessmentAssistent.Updates;

namespace AssessmentAssistent.Tests;

/// <summary>Startet die App im Test mit einem eigenen, leeren Datenordner, den sie am Ende wieder löscht.</summary>
public sealed class AppFactory : WebApplicationFactory<Program>
{
    /// <summary>Lässt sich vorgeben, um einen Neustart nachzustellen. Bleibt dann bis zum Schluss des Tests liegen.</summary>
    public string Ordner { get; init; } = Path.Combine(Path.GetTempPath(), "aa-test-" + Guid.NewGuid().ToString("N"));
    public bool OrdnerBehalten { get; init; }

    /// <summary>Ohne Angabe gelten die mitgelieferten Regeln.</summary>
    public string? Regelordner { get; init; }

    public string? Listenordner { get; init; }

    /// <summary>Stellt den Container nach. Ohne Angabe gilt das eigene Gerät.</summary>
    public Umgebung? Umgebung { get; init; }

    /// <summary>Alles rund um Updates ist nachgestellt, damit kein Test GitHub fragt oder etwas installiert.</summary>
    public NachgestelltesGitHub GitHub { get; init; } = new();
    public string Installiert { get; init; } = "0.2.0";
    public NachgestellteKi Ki { get; init; } = new();
    public SchluesselImSpeicher KiAblage { get; init; } = new();
    public NachgestellterInstallierer Installierer { get; } = new();

    /// <summary>Ein Browser, den die App schon kennt.</summary>
    public HttpClient Client()
    {
        var c = ClientOhneZugang();
        c.DefaultRequestHeaders.Add("Cookie", $"{Zugang.Cookiename}={Services.GetRequiredService<Zugang>().Cookiewert}");
        c.DefaultRequestHeaders.Add(Zugang.Seitenkopf, Services.GetRequiredService<Zugang>().Seitenwert);
        return c;
    }

    public HttpClient ClientOhneZugang() => CreateClient();

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("Datenordner", Ordner).UseSetting("Regelordner", Regelordner).UseSetting("Listenordner", Listenordner)
            .ConfigureTestServices(s =>
            {
                if (Umgebung is not null) s.AddSingleton(Umgebung);
                s.AddSingleton(GitHub.Quelle(Installiert)).AddSingleton<IInstallierer>(Installierer)
                    .AddKeyedSingleton<ISchluesselablage>(Schluesselart.Ki.Name, KiAblage)
                    .AddSingleton<IKiDienst>(new KiDienst(new HttpClient(Ki, disposeHandler: false), KiAblage, KiDienst.Adresse))
                    .AddSingleton(new GitHubLader(new HttpClient(GitHub, disposeHandler: false)));
            });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        // Unter Windows lässt sich die Datei erst löschen oder ersetzen, wenn auch der Vorrat an Verbindungen zu ist
        var datei = Path.Combine(Ordner, "akten.db");
        if (disposing && File.Exists(datei)) TestDatenbank.SchliesseVerbindungen(new Datenbank(datei));
        if (disposing && !OrdnerBehalten && Directory.Exists(Ordner)) Directory.Delete(Ordner, recursive: true);
    }
}
