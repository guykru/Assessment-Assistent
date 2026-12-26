using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Tests;

public sealed class UmgebungTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-umgebung-").FullName;
    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    [Fact]
    public void Ohne_Marke_nur_vom_eigenen_Geraet()
    {
        var u = Umgebung.Lesen(_ordner);
        Assert.False(u.ImContainer);
        Assert.Equal(new IPEndPoint(IPAddress.Loopback, 5090), u.Lauscht);
        Assert.Equal("wal", u.Journal);
    }

    [Fact]
    public void Marke_neben_dem_Programm()
    {
        File.WriteAllText(Path.Combine(_ordner, "im-container"), "");
        var u = Umgebung.Lesen(_ordner);
        Assert.True(u.ImContainer);
        Assert.Equal(new IPEndPoint(IPAddress.Any, 8080), u.Lauscht);
        Assert.Equal("truncate", u.Journal);
    }

    [Theory]
    [InlineData("wal")]
    [InlineData("truncate")]
    public void Journal_gilt_auch_fuer_eine_vorhandene_Datei(string journal)
    {
        var datei = Path.Combine(_ordner, "akten.db");
        foreach (var j in new[] { "wal", "truncate", journal })
        {
            var db = new Datenbank(datei) { Journal = j };
            db.Anlegen();
            using (var v = db.Oeffnen()) Assert.Equal(j, v.Lies("PRAGMA journal_mode", r => r.GetString(0)).Single());
            TestDatenbank.SchliesseVerbindungen(db);
        }
    }

    [Fact]
    public async Task Beenden_im_Container()
    {
        using var app = new AppFactory { Umgebung = new(ImContainer: true) };
        var client = app.Client();
        Assert.True((await client.GetFromJsonAsync<JsonElement>("/api/zustand")).GetProperty("imContainer").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/beenden", null)).StatusCode);
    }
}
