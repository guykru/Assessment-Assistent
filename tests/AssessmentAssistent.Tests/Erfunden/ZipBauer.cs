using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AssessmentAssistent.Tests.Erfunden;

/// <summary>Baut ZIP-Dateien im Format des Sammlers, Version 1 oder 2. Alle Namen und Werte sind erfunden.</summary>
public sealed class ZipBauer
{
    private readonly List<object> _bereiche = [];
    private readonly Dictionary<string, string> _dateien = [];
    private readonly HashSet<string> _ohneSumme = [], _nurSumme = [], _verfaelscht = [];
    private string _modus = "Worker", _beginn = "2026-12-26T09:00:00";
    private string? _rolle;
    private int _format = 1;
    private bool _bom, _rueckstrich;

    public ZipBauer Modus(string m) { _modus = m; return this; }
    public ZipBauer Format(int f) { _format = f; return this; }
    /// <summary>Format 2: Rolle der folgenden Systeme.</summary>
    public ZipBauer Rolle(string? r) { _rolle = r; return this; }
    public ZipBauer Beginn(string b) { _beginn = b; return this; }
    /// <summary>Wie Set-Content -Encoding UTF8 unter PowerShell 5.1.</summary>
    public ZipBauer MitBom() { _bom = true; return this; }
    /// <summary>Wie Compress-Archive unter PowerShell 5.1.</summary>
    public ZipBauer MitRueckstrich() { _rueckstrich = true; return this; }
    public ZipBauer Datei(string pfad, string inhalt) { _dateien[pfad] = inhalt; return this; }
    public ZipBauer OhneSumme(string pfad) { _ohneSumme.Add(pfad); return this; }
    public ZipBauer NurSumme(string pfad) { _nurSumme.Add(pfad); return this; }
    /// <summary>Ändert ein Byte, nachdem die Prüfsumme berechnet ist.</summary>
    public ZipBauer Verfaelscht(string pfad) { _verfaelscht.Add(pfad); return this; }

    public ZipBauer Bereich(string system, string bereich, object? daten, string status = "gelesen", string grund = "", params string[] nichtLesbar)
    {
        _bereiche.Add(new { System = system, Bereich = bereich, Status = status, Grund = grund, NichtLesbar = nichtLesbar, Rolle = _rolle });
        if (daten is not null) Datei($"systeme/{system}/{bereich}.json", daten as string ?? JsonSerializer.Serialize(daten));
        return this;
    }

    public byte[] Bauen()
    {
        _dateien.TryAdd("sammler.json", JsonSerializer.Serialize(new { Format = _format, Version = "1.0", Modus = _modus, Beginn = _beginn, Ende = _beginn, Administrator = true, Tage = 14 }));
        _dateien.TryAdd("bereiche.json", JsonSerializer.Serialize(_bereiche));
        _dateien.TryAdd("protokoll.txt", "Erfunden");

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var summen = new StringBuilder();
            foreach (var (pfad, text) in _dateien)
            {
                byte[] inhalt = [.. _bom ? Encoding.UTF8.Preamble : [], .. Encoding.UTF8.GetBytes(text)];
                if (!_ohneSumme.Contains(pfad)) summen.Append(Convert.ToHexString(SHA256.HashData(inhalt))).Append("  ").Append(pfad).Append("\r\n");
                if (_verfaelscht.Contains(pfad)) inhalt[^1] ^= 1;
                Schreibe(zip, pfad, inhalt);
            }
            foreach (var pfad in _nurSumme) summen.Append(new string('0', 64)).Append("  ").Append(pfad).Append("\r\n");
            Schreibe(zip, "pruefsummen.txt", [.. _bom ? Encoding.UTF8.Preamble : [], .. Encoding.UTF8.GetBytes(summen.ToString())]);
        }
        return ms.ToArray();
    }

    private void Schreibe(ZipArchive zip, string pfad, byte[] inhalt)
    {
        var eintrag = zip.CreateEntry(_rueckstrich ? pfad.Replace('/', '\\') : pfad);
        // Feste Zeit: Sonst unterscheiden sich zwei gleiche ZIP, wenn dazwischen eine Sekundengrenze liegt.
        eintrag.LastWriteTime = new(2026, 12, 26, 9, 0, 0, TimeSpan.Zero);
        using var s = eintrag.Open();
        s.Write(inhalt);
    }
}
