# Run in Windows PowerShell 5.1, the same .NET Framework host used by the picker.
param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ("coop-uninstall-" + [Guid]::NewGuid().ToString("N"))
$game = Join-Path $root "RDR2 & friends' test"
$outside = Join-Path $root 'outside'
$picker = 'RDR2-COOP.exe'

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
    [void][Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $packageDir $picker)))
    # The loose copy is for manual installs; the launcher must not depend on it.
    $packageIni = Join-Path $packageDir 'scripts/RDR2Coop.ini'
    $expectedIni = [Convert]::ToBase64String([IO.File]::ReadAllBytes($packageIni))
    [IO.File]::Delete($packageIni)
    $fresh = Join-Path $root 'Fresh Game'
    Put "$fresh/RDR2.exe"
    [void][CoopInstaller]::Install($packageDir, $fresh)
    Check ([Convert]::ToBase64String([IO.File]::ReadAllBytes("$fresh/scripts/RDR2Coop.ini")) -eq $expectedIni) 'Fresh install did not write the embedded default INI.'

    $loaderFiles = @('lml.ini', 'ModManager.Core.dll', 'ModManager.NativeInterop.dll', 'NLog.dll', 'vfs.asi')
    foreach ($file in $loaderFiles) {
        $expected = (Get-FileHash -LiteralPath "$packageDir/$file").Hash
        Check ((Get-FileHash -LiteralPath "$fresh/$file").Hash -eq $expected) "LML file missing or changed: $file"
    }
    Put "$fresh/lml.ini" 'my LML preferences'
    Put "$fresh/NLog.dll" 'different version'
    [void][CoopInstaller]::Install($packageDir, $fresh)
    Check ([IO.File]::ReadAllText("$fresh/NLog.dll") -eq 'different version') 'Repair overwrote a shared DLL.'
    [IO.File]::Delete("$fresh/vfs.asi")
    ExpectFailure { [CoopInstaller]::Install($packageDir, $fresh) } 'NLog.dll'
    Check (![IO.File]::Exists("$fresh/vfs.asi")) 'Mixed incompatible LML files.'
    [IO.File]::Delete("$fresh/NLog.dll")
    [void][CoopInstaller]::Install($packageDir, $fresh)
    Check ([IO.File]::ReadAllText("$fresh/lml.ini") -eq 'my LML preferences') 'Repair overwrote LML preferences.'
    Check ([IO.File]::Exists("$fresh/vfs.asi")) 'Repair did not restore LML.'

    $profiles = 'lml/RDR2CoopPlayableCharacters'
    foreach ($file in @('metapeds.ymt', 'install.xml')) {
        $expected = (Get-FileHash -LiteralPath "$packageDir/$profiles/$file").Hash
        Check ((Get-FileHash -LiteralPath "$fresh/$profiles/$file").Hash -eq $expected) "Missing or changed profile file: $file"
    }
    Put "$fresh/$profiles/metapeds.ymt" 'custom'
    [void][CoopInstaller]::Install($packageDir, $fresh)
    Check ([IO.File]::ReadAllText("$fresh/$profiles/metapeds.ymt") -eq 'custom') 'Repair overwrote custom profiles.'

    ExpectFailure { [CoopInstaller]::Install($packageDir, $game) } 'RDR2.exe'
    ExpectFailure { [RDR2CoopUninstall]::Remove($game, $true) } 'RDR2.exe'
    Put "$game/RDR2.exe"
    Put "$game/scripts/RDR2Coop.ini" 'my settings'
    Put "$game/other.asi" 'unrelated mod'
    Put "$game/RDR2Coop.asi" 'conflicting loader'
    ExpectFailure { [CoopInstaller]::Install($packageDir, $game) } 'Different co-op file'
    Check (!(Test-Path -LiteralPath "$game/$picker")) 'Conflict must be found before installation.'
    [IO.File]::Delete("$game/RDR2Coop.asi")
    [void][CoopInstaller]::Install($packageDir, $game)
    Check ([IO.File]::Exists("$game/RDR2Coop/RDR2Coop.dll")) 'Runtime not installed.'
    Check ([IO.File]::Exists((Join-Path $packageDir "$picker.config"))) 'Renamed launcher config missing.'
    Check (!(Test-Path -LiteralPath (Join-Path $packageDir 'RDR2CoopCharacterPicker.exe'))) 'Old launcher unexpectedly shipped.'
    Check (!(Test-Path -LiteralPath (Join-Path $packageDir 'RDR2CoopCharacterPicker.exe.config'))) 'Old launcher config unexpectedly shipped.'
    Check ([IO.File]::Exists("$game/RDR2Coop/Voice/RDR2CoopVoice.exe")) 'Voice helper not installed.'
    Check ([IO.File]::Exists("$game/RDR2Coop/Voice/mumble-server.exe")) 'Voice server not installed.'
    Check ([IO.File]::ReadAllText("$game/scripts/RDR2Coop.ini") -eq 'my settings') 'Install overwrote settings.'
    Check ([IO.File]::ReadAllText("$game/other.asi") -eq 'unrelated mod') 'Install changed unrelated file.'
    Check (([CoopInstaller]::Install($packageDir, $game)).Contains('Installed 0 files')) 'Retry was not idempotent.'
    # Exercise the updater against the actual Windows package and embedded runtime.
    $zip = (Resolve-Path $Package).Path
    $sha = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    $version = [IO.File]::ReadAllText("$packageDir/VERSION.txt").Trim()
    $dll = "$game/RDR2Coop/RDR2Coop.dll"
    $stamp = [IO.File]::GetLastWriteTimeUtc("$game/RDR2Coop.asi")
    # Simulate upgrading a build that only embedded the table and loader.
    foreach ($file in $loaderFiles) { [IO.File]::Delete("$game/$file") }
    [IO.File]::Delete("$game/$profiles/install.xml")
    [IO.File]::Delete("$game/$profiles/metapeds.ymt")
    Put $dll 'old version'
    [IO.File]::Delete("$game/RDR2Coop/Voice/RDR2CoopVoice.exe")
    ExpectFailure { [ReleaseUpdate]::Apply($game, $zip, 'bad', $version) } 'checksum'
    ExpectFailure { [ReleaseUpdate]::Apply($game, $zip, $sha, '0.0.0') } 'version'
    Check ([IO.File]::ReadAllText($dll) -eq 'old version') 'Failed verification changed files.'
    Check ([ReleaseUpdate]::Apply($game, $zip, $sha, $version).Contains('updated 9 files')) 'Wrong update count.'
    foreach ($file in @('metapeds.ymt', 'install.xml')) {
        Check ((Get-FileHash -LiteralPath "$game/$profiles/$file").Hash -eq (Get-FileHash -LiteralPath "$packageDir/$profiles/$file").Hash) "Update failed to add $file"
    }
    foreach ($file in $loaderFiles) {
        Check ((Get-FileHash -LiteralPath "$game/$file").Hash -eq (Get-FileHash -LiteralPath "$packageDir/$file").Hash) "Update failed to add $file"
    }
    Put "$game/lml.ini" 'custom LML'
    Put "$game/$profiles/metapeds.ymt" 'custom'
    Check ([IO.File]::GetLastWriteTimeUtc("$game/RDR2Coop.asi") -eq $stamp) 'Rewrote identical files.'
    Check ([IO.File]::ReadAllText("$game/scripts/RDR2Coop.ini") -eq 'my settings') 'Update changed settings.'
    Check ([ReleaseUpdate]::Apply($game, $zip, $sha, $version).Contains('updated 0 files')) 'Update was not idempotent.'
    Check ([IO.File]::ReadAllText("$game/$profiles/metapeds.ymt") -eq 'custom') 'Update overwrote custom profiles.'
    Check ([IO.File]::ReadAllText("$game/lml.ini") -eq 'custom LML') 'Update changed LML preferences.'
    $backup = Get-ChildItem -LiteralPath "$game/RDR2Coop/backup" -Directory -Filter 'update-*' | Select-Object -First 1
    Check ([IO.File]::ReadAllText((Join-Path $backup.FullName 'previous/RDR2Coop/RDR2Coop.dll')) -eq 'old version') 'Missing rollback copy.'
    [IO.File]::Delete("$game/scripts/RDR2Coop.ini")
    Put "$game/RDR2Coop/RDR2Coop.ini" 'my higher-priority settings'
    Check (([CoopInstaller]::Install($packageDir, $game)).Contains('Installed 0 files')) 'Repair ignored the active runtime INI.'
    Check ([IO.File]::ReadAllText("$game/RDR2Coop/RDR2Coop.ini") -eq 'my higher-priority settings') 'Repair overwrote the active runtime INI.'
    Check (!(Test-Path -LiteralPath "$game/scripts/RDR2Coop.ini")) 'Repair created a shadow INI.'
    [IO.File]::Delete("$game/RDR2Coop/RDR2Coop.ini")
    [void][CoopInstaller]::Install($packageDir, $game)
    Check ([Convert]::ToBase64String([IO.File]::ReadAllBytes("$game/scripts/RDR2Coop.ini")) -eq $expectedIni) 'Repair did not restore the embedded default INI.'
    [IO.File]::Delete("$game/scripts/RDR2Coop.ini")
    [IO.Directory]::Delete("$game/scripts")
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
    $remove = @('RDR2CoopCharacterPicker.exe', 'RDR2CoopCharacterPicker.exe.config',
        'scripts/RDR2Coop.ini', 'scripts/RDR2Coop.character', 'scripts/RDR2Coop.dll',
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
    foreach ($name in $keep + $loaderFiles + @('dinput8.dll', 'ScriptHookRDR2.dll')) {
        Check ([IO.File]::Exists((Join-Path $game $name))) "Default uninstall removed $name"
    }

    Copy-Item -LiteralPath "$packageDir/$picker" -Destination $game
    Put "$game/ScriptHookRDR2.dll" 'different version'
    $result = [RDR2CoopUninstall]::Remove($game, $true)
    Check (![IO.File]::Exists("$game/vfs.asi")) 'Matching shared LML loader was left behind.'
    Check ([IO.File]::ReadAllText("$game/lml.ini") -eq 'custom LML') 'Removed custom LML settings.'
    Check (![IO.File]::Exists("$game/dinput8.dll")) 'Matching shared loader was left behind.'
    Check ([IO.File]::ReadAllText("$game/ScriptHookRDR2.dll") -eq 'different version') 'Removed a different loader.'
    Check ($result.Contains('ScriptHookRDR2.dll')) 'Did not report the different loader.'
    Check (([RDR2CoopUninstall]::Remove($game, $true)).Contains('No installed co-op files')) 'Retry was not idempotent.'
    Write-Output 'Windows uninstall checks passed.'
} finally {
    if ([IO.Directory]::Exists($root)) { Remove-Item -LiteralPath $root -Recurse -Force }
}
