using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AssessmentAssistent.Tests;

/// <summary>Startet die App im Test mit einem eigenen, leeren Datenordner.</summary>
public sealed class AppFactory : WebApplicationFactory<Program>
{
    public string Ordner { get; } = Path.Combine(Path.GetTempPath(), "aa-test-" + Guid.NewGuid().ToString("N"));

    public HttpClient Client() => CreateClient();

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseSetting("Datenordner", Ordner);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(Ordner)) Directory.Delete(Ordner, recursive: true);
    }
}
