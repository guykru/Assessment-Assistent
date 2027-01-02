# Alles, was der Sammler aufrufen darf. Was hier fehlt, lässt den Test «Nur erlaubte Befehle» scheitern.
@{
    # Lesen vom System
    Lesend          = @('Get-MpPreference', 'Get-MpComputerStatus', 'Get-CimInstance', 'Test-Path', 'Get-Item', 'Get-ItemProperty', 'Get-ChildItem', 'Get-WinEvent', 'Get-Date', 'Get-ScheduledTask', 'Get-AppxPackage', 'Get-GPO', 'Get-GPRegistryValue', 'Get-FileHash',
        'Get-ExecutionPolicy', 'Get-Content', 'whoami', 'Get-SmbServerConfiguration', 'Get-SmbClientConfiguration', 'Get-NetFirewallProfile', 'Get-ScheduledTaskInfo', 'Get-Acl')

    # Rechnen, Formen und Anzeigen ohne Wirkung auf das System
    Hilfen          = @('Set-StrictMode', 'Write-Host', 'ForEach-Object', 'Where-Object', 'Select-Object', 'Sort-Object', 'Join-Path', 'Split-Path',
        'Import-Module', 'ConvertTo-Json', 'ConvertFrom-Json', 'Read-Host', 'Add-Type')

    # Wirkung nach aussen: nur in den genannten Funktionen
    NurIn           = @{
        'New-Item'         = @('New-Arbeitsordner')
        'Set-Content'      = @('Write-Datei', 'Write-Paket', 'Write-Zeitplan')
        'Remove-Item'      = @('Remove-Arbeitsordner', 'Remove-Zeitplandatei', 'Write-Zeitplan')
        'Copy-Item'        = @('Write-Zeitplan')
        'Start-Process'    = @('Start-AlsAdministrator', 'Open-Zielordner')
        'Compress-Archive' = @('Write-Paket')
        # Zeitplan: nur die eigene Aufgabe, nur auf Klick (Entscheid von Guy, 01.01.2027)
        'New-ScheduledTaskAction' = @('Set-Aufgabe'); 'New-ScheduledTaskTrigger' = @('Set-Aufgabe'); 'New-ScheduledTaskPrincipal' = @('Set-Aufgabe'); 'New-ScheduledTaskSettingsSet' = @('Set-Aufgabe')
        'Register-ScheduledTask' = @('Set-Aufgabe'); 'Unregister-ScheduledTask' = @('Remove-Aufgabe'); 'Start-ScheduledTask' = @('Start-Aufgabe')
        # Nur GET an den Delivery Controller im Netz des Kunden
        'Invoke-WebRequest' = @('Get-CitrixSeite')
        'Start-Sleep'      = @('Get-CitrixSeite', 'Read-Ziele', 'Read-Vorab')
        # Liest ein anderes System: schickt dieses Skript dorthin, wo es nur im Speicher läuft
        'Invoke-Command'   = @('Start-Ziel')
        'New-PSSessionOption' = @('Start-Ziel')
        'Receive-Job'      = @('Receive-Ziel')
        'Stop-Job'         = @('Stop-Ziel')
        'Remove-Job'       = @('Stop-Ziel')
        # Fragt DNS, ob ein Name im Netz des Kunden liegt
        'Resolve-DnsName'  = @('Get-Adressen')
        # Nur Modus «Entra ID»: anmelden, lesen mit GET, abmelden
        'Connect-MgGraph'  = @('Connect-Mandant')
        'Get-MgContext'    = @('Connect-Mandant')
        'Invoke-MgGraphRequest' = @('Get-Graph')
        'Disconnect-MgGraph' = @('Disconnect-Mandant')
        # Liest den freien Platz einer Freigabe ohne besondere Rechte
        'New-Object'       = @('Get-Freigabeplatz', 'Find-Eintraege', 'Measure-Verbindung')
    }

    # Berechnete Aufrufe (& $x): Funktion und Variable
    Berechnet       = @{ 'Send-Fortschritt' = '$script:Melder'; 'Read-Protokoll' = '$Aktion'; 'Invoke-Bereich' = '$Aktion'; 'Invoke-Adteil' = '$Aktion'; 'Invoke-Entrateil' = '$Aktion' }

    # .NET: Typen, die als [Typ] oder mit New-Object vorkommen dürfen
    Typen           = @('ValidateSet', 'ValidateRange', 'string', 'string[]', 'int', 'switch', 'regex', 'bool', 'byte', 'byte[]', 'uint16', 'uint32', 'uint64',
        'long', 'datetime', 'cultureinfo', 'array', 'ordered', 'hashtable', 'scriptblock', 'xml', 'char',
        # nur für das Fenster
        'Windows.Markup.XamlReader', 'Windows.Media.Imaging.BitmapImage', 'Windows.Media.Imaging.BitmapFrame', 'Windows.Threading.DispatcherPriority', 'Action',
        'IO.MemoryStream', 'Convert',
        # nur für den freien Platz der Freigabe
        'Scripting.FileSystemObject')

    # .NET: Typen, die nur in der genannten Funktion vorkommen dürfen
    TypenNurIn      = @{ 'Net.IPAddress' = @('Measure-Verbindung'); 'Net.Sockets.TcpClient' = @('Measure-Verbindung'); 'Diagnostics.Stopwatch' = @('Measure-Verbindung'); 'Math' = @('Measure-Verbindung')
        'Net.WebRequest' = @('Set-Direktverbindung'); 'Net.ServicePointManager' = @('Set-Direktverbindung'); 'Text.Encoding' = @('Get-CitrixSeite')
        'Security.Principal.WindowsIdentity' = @('Get-EigeneSid'); 'Security.Principal.SecurityIdentifier' = @('Test-Konto', 'Get-Kontosid'); 'Security.Principal.NTAccount' = @('Test-Konto', 'Get-Kontosid')
        # Sucht ein Konto im Verzeichnis, nur lesend
        'adsisearcher' = @('Find-Verzeichniskonto'); 'System.DirectoryServices.DirectorySearcher' = @('Find-Eintraege'); 'adsi' = @('Find-Eintraege', 'Get-Verzeichniswurzel', 'Get-Verzeichniszeit') }

    # .NET: Methoden, die auf Objekten aufgerufen werden dürfen
    Methoden        = @('StartsWith', 'EndsWith', 'FindOne', 'FindAll', '[datetime]::FromFileTimeUtc', 'ToFileTimeUtc', 'Translate', 'GetDrive', 'ConnectAsync', 'Wait', '[Diagnostics.Stopwatch]::StartNew', '[Math]::Round', '[Security.Principal.WindowsIdentity]::GetCurrent', '[regex]::Escape', '[regex]::Matches', 'ContainsKey', 'ToString', 'Contains',
        'ToArray', 'GetString', 'ToUniversalTime', 'ToLocalTime',
        'ToUpper', 'ToLower', 'PadLeft', 'Trim', 'TrimEnd', 'AddDays', 'Substring',
        # nur für das Fenster
        '[Windows.Markup.XamlReader]::Parse', '[Windows.Media.Imaging.BitmapImage]::new', '[Windows.Media.Imaging.BitmapFrame]::Create', '[IO.MemoryStream]::new', '[Convert]::FromBase64String',
        'BeginInit', 'EndInit', 'FindName', 'ShowDialog', 'Close', 'Clear', 'Add', 'Invoke', 'Add_Click', 'Add_Checked', 'Add_Unchecked', 'Add_TextChanged', 'Add_LostFocus', 'Add_Closing')
}
