# Alles, was der Sammler aufrufen darf. Was hier fehlt, lässt den Test «Nur erlaubte Befehle» scheitern.
@{
    # Lesen vom System
    Lesend          = @()

    # Rechnen, Formen und Anzeigen ohne Wirkung auf das System
    Hilfen          = @('Set-StrictMode', 'Write-Host')

    # Wirkung nach aussen: nur in den genannten Funktionen
    NurIn           = @{}

    # Berechnete Aufrufe (& $x): Funktion und Variable
    Berechnet       = @{}

    # .NET: Typen, die als [Typ] oder mit New-Object vorkommen dürfen
    Typen           = @('ValidateSet', 'ValidateRange', 'string', 'string[]', 'int', 'switch')

    # .NET: Methoden, die auf Objekten aufgerufen werden dürfen
    Methoden        = @()
}
