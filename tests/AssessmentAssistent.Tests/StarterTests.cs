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
        public Startlage Pruefe()
        {
            if (Ablauf.Contains("dienst")) Ablauf.Add("Port beim Start des Dienstes belegt");
            return PruefeDienst();
        }
        public Startlage PruefeDienst() => lagen[Math.Min(_naechste++, lagen.Length - 1)];
        public Action? BeimStart { get; init; }
        public void StarteDienst() { Ablauf.Add("dienst"); BeimStart?.Invoke(); }
        public void BeendeAndere() => Ablauf.Add("beenden");
        public void WarteAufEnde() => Ablauf.Add("warten");
        public void OeffneBrowser(string adresse) => Ablauf.Add(adresse);
    }

    /// <summary>Diese Datei meldet den Browser an.</summary>
    private string Oeffnen => Path.Combine(_ordner, "oeffnen.html");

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
        Assert.Equal(["dienst", Oeffnen], system.Ablauf);
    }

    [Fact]
    public void Laufende_App_oeffnet_nur_den_Browser()
    {
        var system = new Nachgestellt(Startlage.EigeneApp);
        Assert.Equal(0, Starte(system));
        Assert.Equal([Oeffnen], system.Ablauf);
    }

    [Fact]
    public void Andere_Version_wird_zuerst_beendet()
    {
        var system = new Nachgestellt(Startlage.AndereVersion, Startlage.AndereVersion, Startlage.Frei, Startlage.EigeneApp);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["beenden", "dienst", Oeffnen], system.Ablauf);
    }

    [Fact]
    public void Andere_Version_laesst_sich_nicht_beenden()
    {
        var system = new Nachgestellt(Startlage.AndereVersion);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["beenden", "http://127.0.0.1:5090"], system.Ablauf); // ohne Code, sie fragt selbst danach
    }

    /// <summary>Auf Geräten mit mehreren Benutzern könnte ein fremdes Programm die Startseite vortäuschen.</summary>
    [Fact]
    public void Ohne_Nachweis_oeffnet_sich_nur_der_Hinweis()
    {
        var system = new Nachgestellt(Startlage.OhneNachweis);
        Assert.Equal(1, Starte(system));
        Assert.Contains("sich aber nicht ausweist", Fehlerseite(system));
        Assert.Equal(["beenden"], system.Ablauf[..^1]);
        system = new Nachgestellt(Startlage.OhneNachweis, Startlage.Frei, Startlage.EigeneApp); // 0.1.4 lässt sich beenden
        Assert.Equal(0, Starte(system));
        Assert.Equal(["beenden", "dienst", Oeffnen], system.Ablauf);
    }

    /// <summary>Der Container hat einen eigenen Code und kann sich dem Starter nicht ausweisen. Ob es der eigene ist, weiss nur der Benutzer.</summary>
    [Fact]
    public void Container_auf_dem_Port()
    {
        var system = new Nachgestellt(Startlage.Container);
        Assert.Equal(1, Starte(system));
        Assert.Contains("öffnen Sie im Browser http://127.0.0.1:5090", Fehlerseite(system));
        Assert.Single(system.Ablauf);
    }

    [Fact]
    public void App_eines_anderen_Benutzers()
    {
        var system = new Nachgestellt(Startlage.FremderBenutzer);
        Assert.Equal(1, Starte(system));
        Assert.Contains("Die App läuft schon unter einem anderen Benutzer dieses Geräts", Fehlerseite(system));
        Assert.Single(system.Ablauf);
    }

    [Fact]
    public void Code_steht_in_der_Datei_und_nicht_in_der_Adresse()
    {
        Starte(new Nachgestellt(Startlage.EigeneApp));
        var seite = File.ReadAllText(Oeffnen);
        Assert.Contains("action=\"http://127.0.0.1:5090/api/zugang\"", seite);
        Assert.Contains($"value=\"{new Zugang(_ordner).Code}\"", seite);
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Oeffnen));
    }

    [Fact]
    public void App_aus_dem_temporaeren_Ordner_wird_ersetzt()
    {
        var system = new Nachgestellt(Startlage.Temporaer, Startlage.Temporaer, Startlage.Frei, Startlage.EigeneApp);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["beenden", "dienst", Oeffnen], system.Ablauf);
    }

    /// <summary>Sonst ersetzte sich die App bei jedem Klick auf das Symbol selbst.</summary>
    [Fact]
    public void Aus_dem_temporaeren_Ordner_gestartet_bleibt_die_App_dort()
    {
        var system = new Nachgestellt(Startlage.Temporaer);
        Assert.Equal(0, Starte(system, temporaer: true));
        Assert.Equal([Oeffnen], system.Ablauf);
        system = new Nachgestellt(Startlage.Frei, Startlage.Temporaer);
        Assert.Equal(0, Starte(system, temporaer: true));
        Assert.Equal(["dienst", Oeffnen], system.Ablauf);
    }

    [Fact]
    public void Fremdes_Programm_auf_dem_Port()
    {
        var system = new Nachgestellt(Startlage.FremdesProgramm);
        Assert.Equal(1, Starte(system));
        Assert.Contains("Port 5090 ist durch ein anderes Programm belegt.", Fehlerseite(system));
        Assert.DoesNotContain("dienst", system.Ablauf);
    }

    /// <summary>Nach einem Update beendet sich die alte App, während der neue Starter sie fragt. Die Verbindung bricht dann ab.</summary>
    [Fact]
    public void App_die_sich_gerade_beendet_gilt_nicht_als_fremd()
    {
        var system = new Nachgestellt(Startlage.FremdesProgramm, Startlage.Frei, Startlage.EigeneApp);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["dienst", Oeffnen], system.Ablauf);
        system = new Nachgestellt(Startlage.FremdesProgramm, Startlage.AndereVersion, Startlage.Frei, Startlage.EigeneApp);
        Assert.Equal(0, Starte(system));
        Assert.Equal(["beenden", "dienst", Oeffnen], system.Ablauf);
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

    /// <summary>Sonst ersetzte das Setup von Windows Dateien, die noch in Gebrauch sind.</summary>
    [Fact]
    public void Beenden_wartet_auch_wenn_die_App_schon_am_Enden_ist()
    {
        var system = new Nachgestellt(Startlage.FremdesProgramm, Startlage.EigeneApp, Startlage.Frei);
        Assert.Equal(0, Beende(system));
        Assert.Equal(["beenden", "warten"], system.Ablauf);
    }

    [Theory]
    [InlineData(Startlage.Frei)]
    [InlineData(Startlage.FremdesProgramm)]
    [InlineData(Startlage.FremderBenutzer)]
    [InlineData(Startlage.Container)]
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

        var eigene = $$"""{"app":"assessment-assistent","version":"{{Programm.Version}}","nachweis":"RICHTIG"}""";
        Assert.Equal(Startlage.EigeneApp, await LageBei(eigene));
        Assert.Equal(Startlage.Temporaer, await LageBei(eigene.Replace("}", ",\"temporaer\":true}")));
        Assert.Equal(Startlage.AndereVersion, await LageBei("""{"app":"assessment-assistent","version":"99.0.0","nachweis":"RICHTIG"}"""));
        // Die 0.1.4 kennt den Nachweis noch nicht
        Assert.Equal(Startlage.OhneNachweis, await LageBei($$"""{"app":"assessment-assistent","version":"{{Programm.Version}}"}"""));
        foreach (var version in new[] { Programm.Version, "99.0.0" })
            Assert.Equal(Startlage.FremderBenutzer, await LageBei($$"""{"app":"assessment-assistent","version":"{{version}}","nachweis":"falsch"}"""));
        Assert.Equal(Startlage.Container, await LageBei(eigene.Replace("RICHTIG", "falsch").Replace("}", ",\"imContainer\":true}")));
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
                var puffer = new byte[4096];
                var frage = System.Text.Encoding.ASCII.GetString(puffer, 0, await strom.ReadAsync(puffer));
                antwort = antwort.Replace("RICHTIG", new Zugang(_ordner).Nachweis(System.Text.RegularExpressions.Regex.Match(frage, "anfrage=([0-9A-Fa-f]+) ").Groups[1].Value));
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

    /// <summary>Sonst fände der eben gestartete Dienst den Port ab und zu vom Starter besetzt und bräche ab.</summary>
    [Fact]
    public void Warten_auf_den_Dienst_belegt_den_Port_nicht()
    {
        // Unterhalb der Ports, die das Betriebssystem selbst vergibt: Eine Verbindung dorthin trifft sonst selten sich selbst.
        var nummer = Enumerable.Range(21000, 200).First(p => Belegt(p) is null);
        var system = new Systemzugriff(_ordner, nummer);
        Assert.Equal(Startlage.Frei, system.PruefeDienst());
        using var ende = new CancellationTokenSource();
        var warten = Task.Run(() => { while (!ende.IsCancellationRequested) system.PruefeDienst(); });
        var fehler = Enumerable.Range(0, 2000).Select(_ => Belegt(nummer)).FirstOrDefault(e => e is not null);
        ende.Cancel();
        warten.Wait(TimeSpan.FromSeconds(10));
        Assert.Null(fehler);

        static SocketException? Belegt(int port)
        {
            try { using var l = new TcpListener(IPAddress.Loopback, port); l.Start(); return null; }
            catch (SocketException e) { return e; }
        }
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
