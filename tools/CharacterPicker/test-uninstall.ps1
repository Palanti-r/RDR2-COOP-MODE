# Run in Windows PowerShell 5.1, the same .NET Framework host used by the picker.
param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ("coop-uninstall-" + [Guid]::NewGuid().ToString("N"))
$game = Join-Path $root "RDR2 & friends' test"
$outside = Join-Path $root 'outside'
$picker = 'RDR2CoopCharacterPicker.exe'

function Put([string]$path, [string]$value = 'fixture') {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
    [IO.File]::WriteAllText($path, $value)
}
function Check([bool]$ok, [string]$message) {
    if (!$ok) { throw $message }
}
function ExpectFailure([scriptblock]$action, [string]$reason) {
    try { & $action } catch {
        if ($_.Exception.GetBaseException().Message -like "*$reason*") { return }
        throw
    }
    throw "Expected an error containing '$reason'."
}

try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Package).Path, $root)
    $packageDir = Join-Path $root 'RDR2-Coop'
    [void][IO.Directory]::CreateDirectory($game)
    foreach ($name in @($picker, "$picker.config", 'RDR2Coop.asi', 'RDR2Coop', 'dinput8.dll', 'ScriptHookRDR2.dll')) {
        Copy-Item -LiteralPath (Join-Path $packageDir $name) -Destination $game -Recurse
    }
    # Loading exactly as the worker does permits removing the installed copy itself.
    [void][Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $game $picker)))
    ExpectFailure { [RDR2CoopUninstall]::Remove($game, $true) } 'RDR2.exe'
    Put "$game/RDR2.exe"
    Put "$game/RDR2Coop/backup/hostworld-joined.txt"
    ExpectFailure { [RDR2CoopUninstall]::Remove($game, $false) } 'recovery'
    Check ([IO.File]::Exists("$game/RDR2Coop.asi")) 'Recovery must be checked before removing the loader.'
    [IO.File]::Delete("$game/RDR2Coop/backup/hostworld-joined.txt")

    Put "$outside/RDR2Coop.ini" 'outside'
    [void](New-Item -ItemType Junction -Path "$game/scripts" -Target $outside)
    try {
        ExpectFailure { [RDR2CoopUninstall]::Remove($game, $true) } 'junction'
        Check ([IO.File]::ReadAllText("$outside/RDR2Coop.ini") -eq 'outside') 'Followed a junction.'
    } finally { [IO.Directory]::Delete("$game/scripts") }

    $keep = @('RDR2.exe', 'other.asi', 'RDR2Coop/backup/saves-test/SRDR30000', 'RDR2Coop/local.txt',
        'scripts/other.ini', 'lml/OtherMod/install.xml', 'lml/RDR2CoopPlayableCharacters/metapeds.ymt.old.coop-backup')
    $remove = @('scripts/RDR2Coop.ini', 'scripts/RDR2Coop.character', 'scripts/RDR2Coop.dll',
        'scripts/RDR2Coop.Network.log.previous', 'scripts/RDR2Coop.debug-status', 'RDR2Coop.Debug_20250101_000000_123.log',
        'lml/RDR2CoopPlayableCharacters/metapeds.ymt', 'lml/RDR2CoopPlayableCharacters/install.xml')
    foreach ($name in $keep + $remove) { Put (Join-Path $game $name) }
    $lock = [IO.File]::Open("$game/scripts/RDR2Coop.character", 'Open', 'Read', 'None')
    try {
        ExpectFailure { [RDR2CoopUninstall]::Remove($game, $false) } 'RDR2Coop.character'
        Check ([IO.File]::Exists("$game/$picker")) 'Partial uninstall removed the picker needed to retry.'
    } finally { $lock.Dispose() }

    [RDR2CoopUninstall]::Remove($game, $false)
    foreach ($name in $remove + @($picker, "$picker.config", 'RDR2Coop.asi')) {
        Check (!(Test-Path -LiteralPath (Join-Path $game $name))) "Uninstall left $name"
    }
    foreach ($file in (Get-ChildItem -LiteralPath "$packageDir/RDR2Coop" -File -Recurse)) {
        $relative = $file.FullName.Substring($packageDir.Length + 1)
        if (!$relative.StartsWith('RDR2Coop\backup\', [StringComparison]::OrdinalIgnoreCase)) {
            Check (!(Test-Path -LiteralPath (Join-Path $game $relative))) "Uninstall left runtime file $relative"
        }
    }
    foreach ($name in $keep + @('dinput8.dll', 'ScriptHookRDR2.dll')) {
        Check ([IO.File]::Exists((Join-Path $game $name))) "Default uninstall removed $name"
    }

    Copy-Item -LiteralPath "$packageDir/$picker" -Destination $game
    Put "$game/ScriptHookRDR2.dll" 'different version'
    $result = [RDR2CoopUninstall]::Remove($game, $true)
    Check (![IO.File]::Exists("$game/dinput8.dll")) 'Matching shared loader was left behind.'
    Check ([IO.File]::ReadAllText("$game/ScriptHookRDR2.dll") -eq 'different version') 'Removed a different loader.'
    Check ($result.Contains('ScriptHookRDR2.dll')) 'Did not report the different loader.'
    Check (([RDR2CoopUninstall]::Remove($game, $true)).Contains('No installed co-op files')) 'Retry was not idempotent.'
    Write-Output 'Windows uninstall checks passed.'
} finally {
    if ([IO.Directory]::Exists($root)) { Remove-Item -LiteralPath $root -Recurse -Force }
}
