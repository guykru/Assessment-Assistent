namespace AssessmentAssistent.Updates;

/// <summary>Zählt laufende Schreibzugriffe. Vor dem Neustart für ein Update wartet die App, bis keiner mehr läuft, und nimmt keinen neuen an.</summary>
public sealed class Schreibsperre
{
    private readonly Lock _sperre = new();
    private int _laufend;
    private bool _zu;

    /// <summary>Gibt null zurück, wenn die App gerade aktualisiert wird.</summary>
    public IDisposable? Betreten()
    {
        lock (_sperre)
        {
            if (_zu) return null;
            _laufend++;
            return new Zugriff(this);
        }
    }

    public async Task Schliessen(TimeSpan hoechstens)
    {
        lock (_sperre) _zu = true;
        var ende = DateTime.UtcNow + hoechstens;
        while (true)
        {
            lock (_sperre)
            {
                if (_laufend == 0) return;
                if (DateTime.UtcNow > ende)
                {
                    _zu = false;
                    throw new Abgelehnt(409, "Ein Import läuft noch. Bitte das Update danach noch einmal starten.");
                }
            }
            await Task.Delay(50);
        }
    }

    public void Oeffnen()
    {
        lock (_sperre) _zu = false;
    }

    private sealed class Zugriff(Schreibsperre s) : IDisposable
    {
        private int _fertig;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _fertig, 1) == 0) lock (s._sperre) s._laufend--;
        }
    }
}

public sealed class Schreibwache(RequestDelegate weiter, Schreibsperre sperre)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        var a = ctx.Request;
        if (HttpMethods.IsGet(a.Method) || HttpMethods.IsHead(a.Method) || a.Path.StartsWithSegments("/api/updates") || a.Path.StartsWithSegments("/api/beenden"))
        {
            await weiter(ctx);
            return;
        }
        using var zugriff = sperre.Betreten() ?? throw new Abgelehnt(503, "Die App wird gerade aktualisiert.");
        await weiter(ctx);
    }
}
