using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AssessmentAssistent.Tests;

public sealed class SammlerpaketTests : IDisposable
{
    private readonly AppFactory _app = new();
    private readonly HttpClient _c;

    public SammlerpaketTests() => _c = _app.Client();
    public void Dispose() => _app.Dispose();

    private static byte[] Original(string name)
    {
        var ordner = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(ordner.FullName, "AssessmentAssistent.slnx"))) ordner = ordner.Parent!;
        return File.ReadAllBytes(Path.Combine(ordner.FullName, "sammler", name));
    }

    private async Task<Dictionary<string, byte[]>> Paket()
    {
        var antwort = await _c.GetAsync("/api/sammler/paket");
        Assert.Equal("application/zip", antwort.Content.Headers.ContentType!.MediaType);
        using var zip = new ZipArchive(await antwort.Content.ReadAsStreamAsync());
        return zip.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var s = e.Open();
            using var m = new MemoryStream();
            s.CopyTo(m);
            return m.ToArray();
        });
    }

    private Task<JsonElement> Angaben() => _c.GetFromJsonAsync<JsonElement>("/api/sammler");
    private Task<HttpResponseMessage> Waehle(string art) => _c.PutAsJsonAsync("/api/einstellungen/signatur", new { signatur = art });

    [Fact]
    public async Task Pruefsumme_gehoert_zum_Skript_im_Paket_und_im_Repository()
    {
        var (angaben, paket) = (await Angaben(), await Paket());
        Assert.Equal(Original("Sammler.ps1"), paket["Sammler.ps1"]);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(paket["Sammler.ps1"])), angaben.GetProperty("sha256").GetString());
        Assert.Equal("Unsigniert", angaben.GetProperty("signatur").GetString());
        Assert.Contains($"$script:Version = '{angaben.GetProperty("version").GetString()}'", Encoding.UTF8.GetString(paket["Sammler.ps1"]));
    }

    [Fact]
    public async Task Unsigniertes_Paket()
    {
        var paket = await Paket();
        Assert.Equal(["LIESMICH.txt", "Sammler-starten.cmd", "Sammler.ps1"], paket.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("-ExecutionPolicy Bypass", Encoding.ASCII.GetString(paket["Sammler-starten.cmd"]));
    }

    [Fact]
    public async Task Kunde_signiert_selbst()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await Waehle("KundeSigniert")).StatusCode);
        Assert.Equal("KundeSigniert", (await Angaben()).GetProperty("signatur").GetString());
        var paket = await Paket();
        Assert.Equal(["LIESMICH.txt", "SIGNIEREN.txt", "Sammler-starten.cmd", "Sammler.ps1"], paket.Keys.Order(StringComparer.Ordinal));
        var start = Encoding.ASCII.GetString(paket["Sammler-starten.cmd"]);
        Assert.DoesNotContain("Bypass", start);
        Assert.DoesNotContain("-ExecutionPolicy", start);
        Assert.Contains("Sammler.ps1", start);
        Assert.Equal(Original("Sammler.ps1"), paket["Sammler.ps1"]);
    }

    [Theory]
    [InlineData("Zertifikat", "Das Zertifikat von fleXunite ist noch nicht beschafft.")]
    [InlineData("Irgendwas", "Diese Signatur gibt es nicht.")]
    [InlineData("1", "Diese Signatur gibt es nicht.")]
    [InlineData(null, "Diese Signatur gibt es nicht.")]
    public async Task Andere_Signaturen_werden_abgelehnt(string? art, string meldung)
    {
        var antwort = await Waehle(art!);
        Assert.Equal(HttpStatusCode.BadRequest, antwort.StatusCode);
        Assert.Equal(meldung, (await antwort.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString());
        Assert.Equal("Unsigniert", (await Angaben()).GetProperty("signatur").GetString());
    }

    /// <summary>cmd.exe liest Umlaute je nach Codepage falsch, und beide brauchen Zeilenenden von Windows.</summary>
    [Fact]
    public async Task Dateien_passen_zu_Windows()
    {
        await Waehle("KundeSigniert");
        foreach (var (name, inhalt) in await Paket())
        {
            var text = Encoding.UTF8.GetString(inhalt);
            Assert.Equal(text.Count(z => z == '\n'), text.Split("\r\n").Length - 1);
            if (name.EndsWith(".cmd", StringComparison.Ordinal)) Assert.All(inhalt, b => Assert.InRange(b, 1, 127));
            else Assert.True(inhalt.AsSpan().StartsWith(Encoding.UTF8.Preamble), name);
        }
    }
}
