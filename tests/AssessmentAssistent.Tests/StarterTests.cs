using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using AssessmentAssistent.Start;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AssessmentAssistent.Tests;

public sealed class StarterTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-start-").FullName;
    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    /// <summary>Spielt die Lagen der Reihe nach ab, die letzte gilt weiter.</summary>
    private sealed class Nachgestellt(params Startlage[] lagen) : ISystemzugriff
    {
        private int _naechste;
        public List<string> Ablauf { get; } = [];
        public Startlage Pruefe() => lagen[Math.Min(_naechste++, lagen.Length - 1)];
        public Action? BeimStart { get; init; }
        public void StarteDienst() { Ablauf.Add("dienst"); BeimStart?.Invoke(); }
        public void BeendeAndere() => Ablauf.Add("beenden");
        public void WarteAufEnde() => Ablauf.Add("warten");
        public void OeffneBrowser(string adresse) => Ablauf.Add(adresse);
    }

    private int Starte(Nachgestellt system, bool temporaer = false) => new Starter(system, _ordner, TimeSpan.FromMilliseconds(150), temporaer).Ausfuehren();

    private int Beende(Nachgestellt system) => new Starter(system, _ordner, TimeSpan.FromMilliseconds(150)).Beenden();

    private string Fehlerseite(Nachgestellt system)
    {
        var seite = Path.Combine(_ordner, "start-fehler.html");
        Assert.Equal(seite, system.Ablauf[^1]);
        return WebUtility.HtmlDecode(File.ReadAllText(seite));
    }

    [Fact]
    public void Freier_Port_startet_den_Dienst_und_oeffnet_den_Browser()
    {
        var system = new Nachgestellt(Startlage.Frei, Startlage.Frei, Startlage.EigeneApp);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["dienst", "http://127.0.0.1:5090"], system.Ablauf);
    }

    [Fact]
    public void Laufende_App_oeffnet_nur_den_Browser()
    {
        var system = new Nachgestellt(Startlage.EigeneApp);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["http://127.0.0.1:5090"], system.Ablauf);
    }

    [Fact]
    public void Andere_Version_wird_zuerst_beendet()
    {
        var system = new Nachgestellt(Startlage.AndereVersion, Startlage.AndereVersion, Startlage.Frei, Startlage.EigeneApp);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["beenden", "dienst", "http://127.0.0.1:5090"], system.Ablauf);
    }

    [Fact]
    public void Andere_Version_laesst_sich_nicht_beenden()
    {
        var system = new Nachgestellt(Startlage.AndereVersion);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["beenden", "http://127.0.0.1:5090"], system.Ablauf);
    }

    [Fact]
    public void App_aus_dem_temporaeren_Ordner_wird_ersetzt()
    {
        var system = new Nachgestellt(Startlage.Temporaer, Startlage.Temporaer, Startlage.Frei, Startlage.EigeneApp);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["beenden", "dienst", "http://127.0.0.1:5090"], system.Ablauf);
    }

    /// <summary>Sonst ersetzte sich die App bei jedem Klick auf das Symbol selbst.</summary>
    [Fact]
    public void Aus_dem_temporaeren_Ordner_gestartet_bleibt_die_App_dort()
    {
        var system = new Nachgestellt(Startlage.Temporaer);
        Assert.Equal(0, Starte(system, temporaer: true));
        Assert.Equal(["http://127.0.0.1:5090"], system.Ablauf);
        system = new Nachgestellt(Startlage.Frei, Startlage.Temporaer);
        Assert.Equal(0, Starte(system, temporaer: true));
        Assert.Equal(["dienst", "http://127.0.0.1:5090"], system.Ablauf);
    }

    [Fact]
    public void Fremdes_Programm_auf_dem_Port()
    {
        var system = new Nachgestellt(Startlage.FremdesProgramm);
        Assert.Equal(1, Starte(system));
        Assert.Contains("Port 5090 ist durch ein anderes Programm belegt.", Fehlerseite(system));
        Assert.DoesNotContain("dienst", system.Ablauf);
    }

    [Fact]
    public void Dienst_kommt_nicht_hoch()
    {
        var system = new Nachgestellt(Startlage.Frei);
        Assert.Equal(1, Starte(system));
        Assert.Contains(Path.Combine(_ordner, "app.log"), Fehlerseite(system));
    }

    [Fact]
    public void Beenden_wartet_bis_der_Port_frei_ist()
    {
        var system = new Nachgestellt(Startlage.EigeneApp, Startlage.EigeneApp, Startlage.Frei);
        Assert.Equal(0, Beende(system));
        Assert.Equal(["beenden", "warten"], system.Ablauf);
    }

    [Theory]
    [InlineData(Startlage.Frei)]
    [InlineData(Startlage.FremdesProgramm)]
    public void Beenden_ohne_laufende_App(Startlage lage)
    {
        var system = new Nachgestellt(lage);
        Assert.Equal(0, Beende(system));
        Assert.Empty(system.Ablauf);
    }

    [Fact]
    public void App_laesst_sich_nicht_beenden() => Assert.Equal(1, Beende(new Nachgestellt(Startlage.EigeneApp)));

    [Fact]
    public void Seiten_und_Regeln_liegen_neben_dem_Programm_oder_im_Mac_Paket()
    {
        var programm = Directory.CreateDirectory(Path.Combine(_ordner, "Contents", "MacOS")).FullName;
        Assert.Equal(programm, Programm.FindeOrdner(programm));
        var ressourcen = Directory.CreateDirectory(Path.Combine(_ordner, "Contents", "Resources")).FullName;
        Directory.CreateDirectory(Path.Combine(ressourcen, "wwwroot"));
        Assert.Equal(ressourcen, Programm.FindeOrdner(programm));
    }

    [Fact]
    public void Grund_des_Dienstes_steht_auf_der_Seite()
    {
        File.WriteAllText(Path.Combine(_ordner, Starter.Grunddatei), "Alter Grund");
        var system = new Nachgestellt(Startlage.Frei) { BeimStart = () => File.WriteAllText(Path.Combine(_ordner, Starter.Grunddatei), "Neuer Grund") };
        Assert.Equal(1, new Starter(system, _ordner, TimeSpan.FromMinutes(1)).Ausfuehren()); // wartet nicht bis zum Schluss
        Assert.Contains("Neuer Grund", Fehlerseite(system));
    }

    [Fact]
    public async Task Lage_am_echten_Port()
    {
        using var port = new TcpListener(IPAddress.Loopback, 0);
        port.Start();
        var nummer = ((IPEndPoint)port.LocalEndpoint).Port;
        port.Stop();
        var system = new Systemzugriff(_ordner, nummer);
        Assert.Equal(Startlage.Frei, system.Pruefe());

        Assert.Equal(Startlage.EigeneApp, await LageBei($$"""{"app":"assessment-assistent","version":"{{Programm.Version}}"}"""));
        Assert.Equal(Startlage.Temporaer, await LageBei($$"""{"app":"assessment-assistent","version":"{{Programm.Version}}","temporaer":true}"""));
        Assert.Equal(Startlage.AndereVersion, await LageBei("""{"app":"assessment-assistent","version":"99.0.0"}"""));
        Assert.Equal(Startlage.FremdesProgramm, await LageBei("""{"app":"anderes"}"""));
        Assert.Equal(Startlage.FremdesProgramm, await LageBei("[]"));
        Assert.Equal(Startlage.FremdesProgramm, await LageBei("<html>"));

        async Task<Startlage> LageBei(string antwort)
        {
            using var server = new TcpListener(IPAddress.Loopback, nummer);
            server.Start();
            var bedienen = Task.Run(async () =>
            {
                using var c = await server.AcceptTcpClientAsync();
                var strom = c.GetStream();
                _ = await strom.ReadAsync(new byte[4096]);
                await strom.WriteAsync(System.Text.Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {antwort.Length}\r\nConnection: close\r\n\r\n{antwort}"));
            });
            var lage = await Task.Run(system.Pruefe);
            await bedienen;
            return lage;
        }
    }

    [Fact]
    public void Stummes_Programm_auf_dem_Port()
    {
        using var stumm = new TcpListener(IPAddress.Loopback, 0);
        stumm.Start();
        Assert.Equal(Startlage.FremdesProgramm, new Systemzugriff(_ordner, ((IPEndPoint)stumm.LocalEndpoint).Port).Pruefe());
    }

    [Fact]
    public async Task Zustand_nennt_App_und_Version()
    {
        using var app = new AppFactory();
        var j = await app.Client().GetFromJsonAsync<JsonElement>("/api/zustand");
        Assert.Equal("assessment-assistent", j.GetProperty("app").GetString());
        Assert.Matches(@"^\d+\.\d+\.\d+$", j.GetProperty("version").GetString()!);
    }

    [Fact]
    public async Task Beenden_stoppt_die_App()
    {
        using var app = new AppFactory();
        var client = app.Client();
        var leben = app.Services.GetRequiredService<IHostApplicationLifetime>();
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsync("/api/beenden", null)).StatusCode);
        Assert.True(leben.ApplicationStopping.WaitHandle.WaitOne(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Beenden_von_fremder_Seite_wird_abgelehnt()
    {
        using var app = new AppFactory();
        var client = app.Client();
        var r = new HttpRequestMessage(HttpMethod.Post, "/api/beenden");
        r.Headers.Add("Origin", "https://boese.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(r)).StatusCode);
        Assert.False(app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);
    }

    [Fact]
    public void Protokoll_nennt_Fehler_ohne_fremde_Inhalte()
    {
        using var protokoll = new Protokoll(_ordner);
        var log = protokoll.CreateLogger("Test");
        log.LogInformation("Unwichtig");
        log.LogError(new InvalidOperationException("CTX-GEHEIM"), "Etwas ging schief");
        log.LogError(new IOException("Datenträger voll"), "Schreiben");
        var text = File.ReadAllText(Path.Combine(_ordner, "app.log"));
        Assert.Contains("Etwas ging schief", text);
        Assert.Contains("InvalidOperationException", text);
        Assert.Contains("Datenträger voll", text);
        Assert.DoesNotContain("CTX-GEHEIM", text);
        Assert.DoesNotContain("Unwichtig", text);
    }

    [Fact]
    public void Protokoll_bleibt_unter_einem_Megabyte()
    {
        using var protokoll = new Protokoll(_ordner);
        var log = protokoll.CreateLogger("Test");
        for (var i = 0; i < 300; i++) log.LogError("{Text}", new string('x', 10_000));
        Assert.InRange(Directory.GetFiles(_ordner, "app*.log").Sum(f => new FileInfo(f).Length), 1, 1_048_576);
    }
}
