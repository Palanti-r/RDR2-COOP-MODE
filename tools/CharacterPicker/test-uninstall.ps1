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
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $packageDir $picker)))
    $buildType = $assembly.GetType('ReleaseUpdate+MasterBuild', $true)
    $parse = $buildType.GetConstructor([Reflection.BindingFlags]'Instance,NonPublic', $null, [type[]]@([string]), $null)
    $commit = 'c' * 40
    $manifest = "1.0.2 $commit " + ('a' * 64)
    $build = $parse.Invoke([object[]]@("$manifest`n"))
    Check ($build.Version.ToString() -eq '1.0.2' -and $build.Commit -eq $commit) 'Master build selection failed.'
    foreach ($invalid in @("$manifest extra", $manifest.Substring(1), $manifest.Substring(0, $manifest.Length - 1), "$manifest`n$manifest")) {
        ExpectFailure { $parse.Invoke([object[]]@($invalid)) } 'Invalid GitHub master'
    }
    $select = [ReleaseUpdate].GetMethod('PackageChecksum', [Reflection.BindingFlags]'Static,NonPublic')
    $legacy = ('a' * 64) + '  RDR2-COOP.zip'
    $clean = ('b' * 64) + '  RDR2-COOP-Players.zip'
    $selection = [object[]]@($legacy, $null)
    Check (($select.Invoke($null, $selection) -eq ('a' * 64)) -and $selection[1] -eq 'RDR2-COOP.zip') 'Legacy update selection failed.'
    $selection = [object[]]@("$legacy`n$clean", $null)
    Check (($select.Invoke($null, $selection) -eq ('b' * 64)) -and $selection[1] -eq 'RDR2-COOP-Players.zip') 'Player ZIP was not preferred.'
    $selection = [object[]]@("$legacy`nbad  RDR2-COOP-Players.zip", $null)
    ExpectFailure { $select.Invoke($null, $selection) } 'checksum'
    foreach ($type in @('CoopInstaller', 'PlayableNpcDialog', 'LmlInstallPanel')) {
        Check (!$assembly.GetType($type)) "Obsolete installer still present: $type"
    }
    foreach ($resource in @('CoopPlayableCharacters.ymt', 'CoopLmlBeta11.zip')) {
        Check ($assembly.GetManifestResourceNames() -notcontains $resource) "Duplicate launcher resource: $resource"
    }
    ExpectFailure { [RDR2CoopUninstall]::Remove($game, $true) } 'RDR2.exe'
    Put "$game/RDR2.exe"
    Put "$game/other.asi" 'unrelated mod'
    Copy-Item -Path "$packageDir/*" -Destination $game -Recurse
    $loaderFiles = @('lml.ini', 'ModManager.Core.dll', 'ModManager.NativeInterop.dll', 'NLog.dll', 'vfs.asi')
    $profiles = 'lml/RDR2CoopPlayableCharacters'
    foreach ($file in $loaderFiles + @("$profiles/metapeds.ymt", "$profiles/install.xml", "scripts/RDR2Coop.ini")) {
        Check ((Get-Item -LiteralPath "$game/$file").Length -gt 0) "Missing or empty file: $file"
    }
    $diagnostics = $assembly.GetType('InstallationDiagnostics', $true)
    Put "$game/scripts/RDR2Coop.ini" "[Coop]`nRunServer=Yes`nPort=27460`nPassword=sensitive-fixture`n[Voice]`nPort=27460"
    $report = $diagnostics.GetMethod('Check').Invoke($null, [string[]]@("$game"))
    Check ($report.Findings.Path -contains 'Voice port conflict') 'Expected managed voice port conflict.'
    Check (($report.Findings.Message -join ' ') -notmatch 'sensitive-fixture') 'Diagnostic leaked a password.'
    Put "$game/scripts/RDR2Coop.ini" 'my settings'
    Check ([IO.File]::Exists("$game/RDR2Coop/RDR2Coop.dll")) 'Runtime not installed.'
    Check (![IO.File]::Exists((Join-Path $packageDir "$picker.config"))) 'Unexpected legacy launcher config.'
    Check (!(Test-Path -LiteralPath (Join-Path $packageDir 'RDR2CoopCharacterPicker.exe'))) 'Old launcher unexpectedly shipped.'
    Check (!(Test-Path -LiteralPath (Join-Path $packageDir 'RDR2CoopCharacterPicker.exe.config'))) 'Old launcher config unexpectedly shipped.'
    Check ([IO.File]::Exists("$game/RDR2Coop/Voice/RDR2CoopVoice.exe")) 'Voice helper not installed.'
    Check ([IO.File]::Exists("$game/RDR2Coop/Voice/mumble-server.exe")) 'Voice server not installed.'
    Check ([IO.File]::ReadAllText("$game/scripts/RDR2Coop.ini") -eq 'my settings') 'Install overwrote settings.'
    Check ([IO.File]::ReadAllText("$game/other.asi") -eq 'unrelated mod') 'Install changed unrelated file.'
    # Exercise the updater against the actual Windows package and embedded runtime.
    $zip = (Resolve-Path $Package).Path
    $sha = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    $version = [IO.File]::ReadAllText("$packageDir/VERSION.txt").Trim()
    $dll = "$game/RDR2Coop/RDR2Coop.dll"
    $stamp = [IO.File]::GetLastWriteTimeUtc("$game/RDR2Coop.asi")
    # Simulate upgrading a build that only embedded the table and loader.
    [IO.File]::Delete("$game/vfs.asi")
    Put "$game/NLog.dll" 'different version'
    ExpectFailure { [ReleaseUpdate]::Apply($game, $zip, $sha, $version) } 'NLog.dll'
    Check (![IO.File]::Exists("$game/vfs.asi")) 'Mixed incompatible LML files.'
    foreach ($file in $loaderFiles) { [IO.File]::Delete("$game/$file") }
    [IO.File]::Delete("$game/$profiles/install.xml")
    [IO.File]::Delete("$game/$profiles/metapeds.ymt")
    Put "$game/$picker" 'old launcher'
    Put $dll 'old version'
    [IO.File]::Delete("$game/RDR2Coop/Voice/RDR2CoopVoice.exe")
    $report = $diagnostics.GetMethod('Check').Invoke($null, [string[]]@("$game"))
    Check ($report.Findings.Path -contains 'RDR2Coop/Voice/RDR2CoopVoice.exe') 'Missing voice helper undetected.'
    ExpectFailure { [ReleaseUpdate]::Apply($game, $zip, 'bad', $version) } 'checksum'
    ExpectFailure { [ReleaseUpdate]::Apply($game, $zip, $sha, '0.0.0') } 'version'
    Check ([IO.File]::ReadAllText($dll) -eq 'old version') 'Failed verification changed files.'
    Check ([ReleaseUpdate]::Apply($game, $zip, $sha, $version).Contains('updated 10 files')) 'Wrong update count.'
    foreach ($file in @('metapeds.ymt', 'install.xml')) {
        Check ((Get-FileHash -LiteralPath "$game/$profiles/$file").Hash -eq (Get-FileHash -LiteralPath "$packageDir/$profiles/$file").Hash) "Update failed to add $file"
    }
    foreach ($file in $loaderFiles) {
        Check ((Get-FileHash -LiteralPath "$game/$file").Hash -eq (Get-FileHash -LiteralPath "$packageDir/$file").Hash) "Update failed to add $file"
    }
    Check ((Get-FileHash -LiteralPath "$game/$picker").Hash -eq (Get-FileHash -LiteralPath "$packageDir/$picker").Hash) 'Launcher update failed.'
    Check (![IO.File]::Exists("$game/$picker.config")) 'Update created a legacy launcher config.'
    Put "$game/lml.ini" 'custom LML'
    Put "$game/$profiles/metapeds.ymt" 'custom'
    Check ([IO.File]::GetLastWriteTimeUtc("$game/RDR2Coop.asi") -eq $stamp) 'Rewrote identical files.'
    Check ([IO.File]::ReadAllText("$game/scripts/RDR2Coop.ini") -eq 'my settings') 'Update changed settings.'
    Check ([ReleaseUpdate]::Apply($game, $zip, $sha, $version).Contains('updated 0 files')) 'Update was not idempotent.'
    Check ([IO.File]::ReadAllText("$game/$profiles/metapeds.ymt") -eq 'custom') 'Update overwrote custom profiles.'
    Check ([IO.File]::ReadAllText("$game/lml.ini") -eq 'custom LML') 'Update changed LML preferences.'
    $backup = Get-ChildItem -LiteralPath "$game/RDR2Coop/backup" -Directory -Filter 'update-*' | Select-Object -First 1
    Check ([IO.File]::ReadAllText((Join-Path $backup.FullName 'previous/RDR2Coop/RDR2Coop.dll')) -eq 'old version') 'Missing rollback copy.'
    [IO.Directory]::Move("$game/scripts", "$root/saved-scripts")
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
