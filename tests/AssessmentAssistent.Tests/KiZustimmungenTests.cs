using System.Net;
using System.Net.Http.Json;
using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Tests;

public sealed class KiZustimmungenTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly KiZustimmungen _z;
    private readonly long _id;

    public KiZustimmungenTests()
    {
        _z = new(_test.Db);
        _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;
    }

    public void Dispose() => _test.Dispose();

    private Akte Akte => new Aktenablage(_test.Db).Hole(_id);

    [Fact]
    public void Beide_in_einem_Schritt()
    {
        _z.Setze(_id, true, true);
        Assert.True(Akte is { KiErlaubt: true, KiAnalyseErlaubt: true, KiErlaubtAm: not null, KiAnalyseErlaubtAm: not null });
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Jede_gilt_fuer_sich(bool hinweis, bool analyse)
    {
        _z.Setze(_id, hinweis, analyse);
        Assert.Equal((hinweis, analyse, hinweis, analyse), (Akte.KiErlaubt, Akte.KiAnalyseErlaubt, Akte.KiErlaubtAm is not null, Akte.KiAnalyseErlaubtAm is not null));
    }

    [Fact]
    public void Unveraenderte_behaelt_ihr_Datum()
    {
        _z.Setze(_id, true, false);
        var frueher = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        _test.Db.Schreiben(v => v.Fuehre("UPDATE akte SET ki_erlaubt_am=$1 WHERE id=$2", frueher.AlsText(), _id));
        _z.Setze(_id, true, true);
        Assert.Equal(frueher, Akte.KiErlaubtAm);
        Assert.NotNull(Akte.KiAnalyseErlaubtAm);
    }

    [Fact]
    public void Widerruf_loescht_das_Datum()
    {
        _z.Setze(_id, true, true);
        _z.Setze(_id, true, false);
        Assert.True(Akte is { KiErlaubt: true, KiErlaubtAm: not null, KiAnalyseErlaubt: false, KiAnalyseErlaubtAm: null });
    }

    [Fact]
    public void Abgeschlossene_Akte_nimmt_nur_Widerruf()
    {
        _z.Setze(_id, true, false);
        new Aktenablage(_test.Db).SetzeStand(_id, Aktenstand.Abgeschlossen);
        Assert.Equal((409, "Die Akte ist abgeschlossen."), Ablehnung(() => _z.Setze(_id, false, true)));
        Assert.True(Akte is { KiErlaubt: true, KiAnalyseErlaubt: false }); // Auch der Widerruf darin gilt nicht
        _z.Setze(_id, false, false);
        Assert.False(Akte.KiErlaubt);
    }

    private static (int, string) Ablehnung(Action tun)
    {
        var e = Assert.Throws<Abgelehnt>(tun);
        return (e.Status, e.Message);
    }

    [Fact]
    public async Task Endpunkt()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" });
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync("/api/akten/1/ki-zustimmungen", new { hinweis = false, analyse = true })).StatusCode);
        var akte = (await c.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/akten/1/kopf")).GetProperty("akte");
        Assert.Equal((false, true), (akte.GetProperty("kiErlaubt").GetBoolean(), akte.GetProperty("kiAnalyseErlaubt").GetBoolean()));
        Assert.Equal(HttpStatusCode.NotFound, (await c.PutAsJsonAsync("/api/akten/99/ki-zustimmungen", new { hinweis = true, analyse = true })).StatusCode);
    }
}
