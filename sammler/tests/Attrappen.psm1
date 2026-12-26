# Ersatz für die Befehle von Windows und Hilfen für die Tests. Alle Namen, SIDs und Werte sind erfunden.
# Als Modul geladen, damit alles auch bei Constrained Language Mode voll läuft.
$script:fehler = 0; $script:anzahl = 0

function Pruefe([string]$Name, $Bedingung) {
    $script:anzahl++
    if ($Bedingung) { Microsoft.PowerShell.Utility\Write-Host "ok      $Name" }
    else { $script:fehler++; Microsoft.PowerShell.Utility\Write-Host "FEHLER  $Name" -ForegroundColor Red }
}
function Get-Pruefstand { @{ Anzahl = $script:anzahl; Fehler = $script:fehler } }

# --- Prüfungen am Quelltext des Sammlers ---

function Read-Quelltext([string]$Text) {
    $tok = $null; $err = $null
    $ast = [Management.Automation.Language.Parser]::ParseInput($Text, [ref]$tok, [ref]$err)
    @{ Ast = $ast; Token = $tok; Syntaxfehler = @($err) }
}
function Find-Ast($Ast, [string]$Art) { @($Ast.FindAll({ $args[0].GetType().Name -eq $Art }.GetNewClosure(), $true)) }
function Get-Funktion($Knoten) {
    while ($Knoten) {
        if ($Knoten -is [Management.Automation.Language.FunctionDefinitionAst]) { return $Knoten.Name }
        $Knoten = $Knoten.Parent
    }
    ''
}

# Jede Prüfung liefert die Verstösse als Text. Leer heisst bestanden.
function Get-FremdeBefehle($Quelltext, $Liste) {
    $eigene = (Find-Ast $Quelltext.Ast 'FunctionDefinitionAst').Name
    foreach ($c in Find-Ast $Quelltext.Ast 'CommandAst') {
        $name = $c.GetCommandName(); $in = Get-Funktion $c
        if (-not $name) {
            if ("$($c.CommandElements[0].Extent.Text)" -ne $Liste.Berechnet[$in]) { "berechnet in «$in»: $($c.Extent.Text)" }
        }
        elseif ($Liste.NurIn.ContainsKey($name)) { if ($Liste.NurIn[$name] -notcontains $in) { "$name in «$in»" } }
        elseif (($Liste.Lesend + $Liste.Hilfen + $eigene) -notcontains $name) { $name }
    }
    foreach ($r in Find-Ast $Quelltext.Ast 'FileRedirectionAst') { "Umleitung in Datei: $($r.Extent.Text)" }
}
function Get-FremdeTypen($Quelltext, $Liste) {
    foreach ($art in 'TypeExpressionAst', 'TypeConstraintAst', 'AttributeAst') {
        foreach ($t in Find-Ast $Quelltext.Ast $art) { if ($Liste.Typen -notcontains $t.TypeName.FullName) { $t.TypeName.FullName } }
    }
    foreach ($c in Find-Ast $Quelltext.Ast 'CommandAst') {
        if ($c.GetCommandName() -eq 'New-Object' -and $Liste.Typen -notcontains "$($c.CommandElements[-1].Extent.Text)") { $c.Extent.Text }
        if ($c.GetCommandName() -eq 'Add-Type' -and $c.Extent.Text -notmatch '^Add-Type -AssemblyName \w+(, \w+)*$') { $c.Extent.Text }
    }
    foreach ($m in Find-Ast $Quelltext.Ast 'InvokeMemberExpressionAst') {
        $statisch = $m.Static
        $name = "$($m.Member.Extent.Text)"
        if ($statisch) { $name = "$($m.Expression.Extent.Text)::$name" }
        if ($Liste.Methoden -notcontains $name) { $name }
    }
}
function Get-NeueSyntax($Quelltext) {
    $Quelltext.Token | Where-Object { $_.Kind -in 'QuestionMark', 'QuestionQuestion', 'QuestionQuestionEquals', 'QuestionDot', 'QuestionLBracket', 'AndAnd', 'OrOr' } | ForEach-Object { "Zeile $($_.Extent.StartLineNumber): $($_.Text)" }
    foreach ($c in Find-Ast $Quelltext.Ast 'CommandAst') { if ($c.GetCommandName() -eq 'ForEach-Object' -and $c.Extent.Text -match '\s-Parallel\b') { $c.Extent.Text } }
}
function Get-Unbenutzt($Quelltext, $Liste) {
    $benutzt = @(Find-Ast $Quelltext.Ast 'CommandAst' | ForEach-Object { $_.GetCommandName() })
    @($Liste.Lesend) + @($Liste.Hilfen) + @($Liste.NurIn.Keys) | Where-Object { $benutzt -notcontains $_ }
}
function Get-Schreibweise([string]$Datei) {
    $b = [IO.File]::ReadAllBytes($Datei); $t = [Text.Encoding]::UTF8.GetString($b)
    if ($b[0] -ne 0xEF -or $b[1] -ne 0xBB -or $b[2] -ne 0xBF) { 'BOM fehlt' }
    if ($t -match '(?<!\r)\n') { 'einzelnes LF' }
}

# --- Attrappen für Windows ---

$env:COMPUTERNAME = 'CTX-W001'; $env:USERNAME = 'erika.muster'; $env:USERDNSDOMAIN = 'geheim.test'; $env:USERDOMAIN = 'GEHEIMDOM'

function New-Objekt([hashtable]$Werte) { [pscustomobject]$Werte }
function New-Fehler([string]$Id, [string]$Kategorie, $Ausnahme) { New-Object System.Management.Automation.ErrorRecord($Ausnahme, $Id, $Kategorie, $null) }
function New-Ausnahme([string]$Text, [int]$Code) { [Runtime.InteropServices.COMException]::new($Text, $Code) }

Export-ModuleMember -Function *
