using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Tests;

/// <summary>Startet die App im Test mit einem eigenen, leeren Datenordner, den sie am Ende wieder löscht.</summary>
public sealed class AppFactory : WebApplicationFactory<Program>
{
    /// <summary>Lässt sich vorgeben, um einen Neustart nachzustellen. Bleibt dann bis zum Schluss des Tests liegen.</summary>
    public string Ordner { get; init; } = Path.Combine(Path.GetTempPath(), "aa-test-" + Guid.NewGuid().ToString("N"));
    public bool OrdnerBehalten { get; init; }

    /// <summary>Ohne Angabe gelten die mitgelieferten Regeln.</summary>
    public string? Regelordner { get; init; }

    /// <summary>Stellt den Container nach. Ohne Angabe gilt das eigene Gerät.</summary>
    public Umgebung? Umgebung { get; init; }

    public HttpClient Client() => CreateClient();

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("Datenordner", Ordner).UseSetting("Regelordner", Regelordner)
            .ConfigureTestServices(s => { if (Umgebung is not null) s.AddSingleton(Umgebung); });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && !OrdnerBehalten && Directory.Exists(Ordner)) Directory.Delete(Ordner, recursive: true);
    }
}
