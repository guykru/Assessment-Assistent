# Alles, was der Sammler aufrufen darf. Was hier fehlt, lässt den Test «Nur erlaubte Befehle» scheitern.
@{
    # Lesen vom System
    Lesend          = @('Get-MpPreference', 'Get-MpComputerStatus', 'Get-CimInstance', 'Test-Path', 'Get-Item', 'Get-ItemProperty', 'Get-ChildItem')

    # Rechnen, Formen und Anzeigen ohne Wirkung auf das System
    Hilfen          = @('Set-StrictMode', 'Write-Host', 'ForEach-Object', 'Where-Object')

    # Wirkung nach aussen: nur in den genannten Funktionen
    NurIn           = @{}

    # Berechnete Aufrufe (& $x): Funktion und Variable
    Berechnet       = @{}

    # .NET: Typen, die als [Typ] oder mit New-Object vorkommen dürfen
    Typen           = @('ValidateSet', 'ValidateRange', 'string', 'string[]', 'int', 'switch', 'regex', 'bool', 'byte', 'byte[]', 'uint16', 'uint32', 'uint64',
        'long', 'datetime', 'array', 'ordered')

    # .NET: Methoden, die auf Objekten aufgerufen werden dürfen
    Methoden        = @('[regex]::Escape', '[regex]::Matches', 'ContainsKey', 'ToString')
}
