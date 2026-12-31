using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;

namespace AssessmentAssistent.Start;

public sealed class Systemzugriff(string datenordner, int port = Programm.Port) : ISystemzugriff
{
    private readonly Zugang _zugang = new(datenordner);

    // Kein Proxy: Die Anfrage bleibt auf dem Gerät.
    private readonly HttpClient _http = new(new SocketsHttpHandler { UseProxy = false }) { BaseAddress = new($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(3) };

    // Zuerst belegen statt verbinden: Windows meldet einen freien Port erst nach etwa zwei Sekunden.
    public Startlage Pruefe() => PortFrei() ? Startlage.Frei : Frage(Startlage.FremdesProgramm);

    public Startlage PruefeDienst() => Frage(Startlage.Frei);

    private Startlage Frage(Startlage ohneVerbindung)
    {
        try
        {
            var anfrage = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            using var antwort = _http.Send(new HttpRequestMessage(HttpMethod.Get, "/api/zustand?anfrage=" + anfrage));
            using var strom = antwort.Content.ReadAsStream();
            using var json = JsonDocument.Parse(strom);
            if (Text(json, "app") != Programm.Kennung) return Startlage.FremdesProgramm;
            if (Wahr(json, "imContainer")) return Startlage.Container;
            // Bis 0.1.4 gab es den Nachweis nicht. Eine solche App wird ersetzt, sonst stünden ihre Akten weiter jedem Benutzer offen.
            if (Text(json, "nachweis") is not { } nachweis) return Startlage.OhneNachweis;
            if (!Zugang.Gleich(nachweis, _zugang.Nachweis(anfrage))) return Startlage.FremderBenutzer;
            return Text(json, "version") != Programm.Version ? Startlage.AndereVersion : Wahr(json, "temporaer") ? Startlage.Temporaer : Startlage.EigeneApp;
        }
        catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.ConnectionError)
        {
            return ohneVerbindung;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            return Startlage.FremdesProgramm;
        }
    }

    private static string? Text(JsonDocument json, string name) =>
        json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty(name, out var wert) && wert.ValueKind == JsonValueKind.String
            ? wert.GetString() : null;

    private static bool Wahr(JsonDocument json, string name) => json.RootElement.TryGetProperty(name, out var wert) && wert.ValueKind == JsonValueKind.True;

    private bool PortFrei()
    {
        try
        {
            using var probe = new TcpListener(IPAddress.Loopback, port);
            probe.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    public void StarteDienst() => Process.Start(new ProcessStartInfo(
        Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "AssessmentAssistent.exe" : "AssessmentAssistent"), "dienst")
    {
        // Nicht im Programmordner: Windows könnte ihn sonst bei einem Update nicht ersetzen.
        WorkingDirectory = datenordner,
        CreateNoWindow = true,
    })?.Dispose();

    public void BeendeAndere()
    {
        try { _http.Send(new HttpRequestMessage(HttpMethod.Post, "/api/beenden") { Headers = { { Zugang.Kopfzeile, _zugang.Beendewert } } }).Dispose(); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { }
    }

    /// <summary>Der Port ist etwas früher frei als die Programmdatei. Das Setup kann sie erst danach ersetzen.</summary>
    public void WarteAufEnde()
    {
        using var ich = Process.GetCurrentProcess();
        var ende = DateTime.UtcNow.AddSeconds(10);
        foreach (var anderer in Process.GetProcessesByName(ich.ProcessName))
            using (anderer)
                if (anderer.Id != ich.Id && anderer.SessionId == ich.SessionId && ende > DateTime.UtcNow) anderer.WaitForExit(ende - DateTime.UtcNow);
    }

    public void OeffneBrowser(string adresse)
    {
        try { Process.Start(new ProcessStartInfo(adresse) { UseShellExecute = true })?.Dispose(); }
        catch (Win32Exception) { } // Kein Browser eingerichtet: Die App läuft trotzdem
    }
}
