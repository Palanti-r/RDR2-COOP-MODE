# Check the actual packaged WinForms controls on Windows PowerShell.
param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Join-Path ([IO.Path]::GetTempPath()) ("coop-resize-" + [Guid]::NewGuid().ToString("N"))

try {
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Package).Path, $root)
    # Exercise CLR startup in a separate process, without PowerShell's runtime config.
    $exe = Join-Path $root 'RDR2-Coop/RDR2-COOP.exe'
    if (Test-Path -LiteralPath "$exe.config") { throw 'Unexpected launcher sidecar' }
    $process = Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -PassThru
    try {
        for ($i = 0; $i -lt 100; $i++) {
            $process.Refresh()
            if ($process.HasExited) { throw "Launcher exited during startup: $($process.ExitCode)" }
            if ($process.MainWindowHandle -ne 0) { break }
            Start-Sleep -Milliseconds 150
        }
        if ($process.MainWindowHandle -eq 0) { throw 'Launcher did not open a window' }
        Write-Output 'Standalone launcher opened without an exe.config file.'
    } finally {
        if (!$process.HasExited) {
            [void]$process.CloseMainWindow()
            if (!$process.WaitForExit(5000)) { $process.Kill(); $process.WaitForExit() }
        }
        $process.Dispose()
    }
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $root 'RDR2-Coop/RDR2-COOP.exe')))
    if (!(Test-Path (Join-Path $root 'RDR2-Coop/RDR2Coop/Peer/RDR2CoopPeer.exe'))) { throw 'Missing peer transport' }
    $factory = $assembly.GetType('ActionError').GetMethod('Create', [Reflection.BindingFlags]'Static,NonPublic')
    $cause = [IO.IOException]::new('UDP 27460 is in use')
    $errorWindow = $factory.Invoke($null, @('Create room', 'Connection failed R2-AAAAAAAAAAAAAAAAAAAAAA', [Exception]::new('password=private', $cause), $null))
    try {
        $errorWindow.Show()
        [Windows.Forms.Application]::DoEvents()
        $details = $errorWindow.Controls.Find('ErrorDetails', $true)[0]
        if (!$details.ReadOnly -or $details.Text -notmatch 'UDP 27460' -or $details.Text -match 'password=private|R2-AAAA') {
            throw 'Unexpected error details or missing redaction'
        }
        if ($env:GITHUB_ACTIONS -eq 'true') {
            $errorWindow.Controls.Find('CopyError', $true)[0].PerformClick()
            $copied = [Windows.Forms.Clipboard]::GetText()
            if ($copied -notmatch 'Stop the other server' -or $copied -notmatch 'UDP 27460' -or $copied -match 'password=private|R2-AAAA') {
                throw 'Expected safe, actionable error report on clipboard'
            }
        }
    } finally { $errorWindow.Dispose() }
    $iniPath = Join-Path $root 'temporary.ini'
    $ticket = [RDR2Coop.Net.PeerSession]::Start($iniPath, $true, ('A' * 32))
    try {
        $roomSettings = [RDR2Coop.Net.Ini]::Parse("[Coop]`nServer=saved")
        [RDR2Coop.Net.PeerSession]::Apply($iniPath, $roomSettings)
        if ($roomSettings.Get('Coop', 'Server', '') -ne '127.0.0.1') { throw 'Room settings unreadable' }
    } finally { $ticket.Dispose() }
    if (Test-Path "$iniPath.peer") { throw 'Room settings left behind' }
    $getStyle = [System.Windows.Forms.Control].GetMethod('GetStyle', [Reflection.BindingFlags]'Instance,NonPublic')
    $ink = [Drawing.Color]::FromArgb(33, 24, 19)
    foreach ($name in @('FrontierCard', 'FrontierPaper', 'FrontierButton', 'FrontierToggle')) {
        $type = $assembly.GetType($name, $true)
        $control = [Activator]::CreateInstance($type)
        try {
            foreach ($flag in @('UserPaint', 'AllPaintingInWmPaint', 'OptimizedDoubleBuffer', 'ResizeRedraw')) {
                $style = [Enum]::Parse([System.Windows.Forms.ControlStyles], $flag)
                if (!$getStyle.Invoke($control, [object[]]@($style))) {
                    throw "$name is missing $flag"
                }
            }

            # Check fresh painting at small, expanded and contracted client sizes.
            # The style checks above guard the invalidation behavior; these bitmap
            # checks guard the rounded shape, not live desktop drag rendering.
            if ($name -eq 'FrontierCard' -or $name -eq 'FrontierPaper') {
                $control.BackColor = $ink
                $fill = [Drawing.Color]::FromArgb(46, 33, 26)
                if ($name -eq 'FrontierCard') { $control.BackColor = $fill; $control.Parent = [Windows.Forms.Panel]::new(); $control.Parent.BackColor = $ink }
                foreach ($width in @(200, 800, 320)) {
                    $control.Size = [Drawing.Size]::new($width, 112)
                    $bitmap = [Drawing.Bitmap]::new($width, 112)
                    try {
                        $control.DrawToBitmap($bitmap, [Drawing.Rectangle]::new(0, 0, $width, 112))
                        if ($bitmap.GetPixel(0, 0).ToArgb() -ne $ink.ToArgb()) {
                            throw "$name did not paint its outer corner at width $width"
                        }
                        if ($bitmap.GetPixel(100, 2).ToArgb() -ne $fill.ToArgb()) {
                            throw "$name did not paint its upper edge at width $width"
                        }
                        if ($width -gt 200 -and $bitmap.GetPixel(198, 2).ToArgb() -ne $fill.ToArgb()) {
                            throw "$name did not fill the former corner position at width $width"
                        }
                    } finally { $bitmap.Dispose() }
                }
            }
        } finally { $control.Dispose() }
    }
    Write-Output 'Windows rounded-control paint checks passed.'

    $ensure = $assembly.GetType('InstallationDiagnostics', $true).GetMethod('EnsureActiveIni')
    $fixture = Join-Path $root 'settings-test'
    [void][IO.Directory]::CreateDirectory((Join-Path $fixture 'RDR2Coop'))
    $rejected = $false
    try { [void]$ensure.Invoke($null, @([string]$fixture)) } catch { $rejected = $_.Exception.GetBaseException() -is [IO.IOException] }
    if (!$rejected -or (Get-ChildItem $fixture -Recurse -Filter '*.ini')) { throw 'Wrote settings outside a game directory' }
    [IO.File]::WriteAllText((Join-Path $fixture 'RDR2.exe'), 'fixture')
    $created = $ensure.Invoke($null, @([string]$fixture))
    if ($created -ne [IO.Path]::GetFullPath((Join-Path $fixture 'RDR2Coop/scripts/RDR2Coop.ini')) -or
        [IO.File]::ReadAllText($created) -notmatch '\[Coop\]') { throw 'Missing default settings' }
    [IO.File]::WriteAllText($created, 'keep me')
    if ($ensure.Invoke($null, @([string]$fixture)) -ne $created -or [IO.File]::ReadAllText($created) -ne 'keep me') {
        throw 'Overwrote existing settings'
    }
    # Reuse a single bitmap so a stale thumb or old caption cannot hide behind
    # a fresh background when the check state and label change.
    $toggle = [Activator]::CreateInstance($assembly.GetType('FrontierToggle', $true))
    $bitmap = [Drawing.Bitmap]::new(360, 48)
    try {
        $toggle.AutoSize = $false
        $toggle.Size = $bitmap.Size
        $toggle.BackColor = $ink
        $toggle.Text = 'Old caption spanning most of this row'
        $scale = $toggle.DeviceDpi / 96.0
        foreach ($on in @($false, $true, $false)) {
            $toggle.Checked = $on
            $toggle.DrawToBitmap($bitmap, $toggle.ClientRectangle)
            $x = if ($on) { 29 } else { 11 }
            $thumb = $bitmap.GetPixel(1 + [int]($x * $scale), 24)
            $other = $bitmap.GetPixel(1 + [int]((40 - $x) * $scale), 24)
            if ($thumb.R -lt 235 -or $other.R -gt 180) { throw 'Stale or missing toggle thumb' }
        }
        $toggle.Text = 'On'
        $toggle.DrawToBitmap($bitmap, $toggle.ClientRectangle)
        for ($x = [int](100 * $scale); $x -lt 350; $x++) {
            for ($y = 6; $y -lt 42; $y++) {
                if ($bitmap.GetPixel($x, $y).ToArgb() -ne $ink.ToArgb()) { throw 'Old toggle caption still visible' }
            }
        }
    } finally { $bitmap.Dispose(); $toggle.Dispose() }

    function Assert-SelectedTabColor($button) {
        $bmp = [Drawing.Bitmap]::new($button.Width, $button.Height)
        try {
            $button.DrawToBitmap($bmp, $button.ClientRectangle)
            if ($bmp.GetPixel(9, [int]($button.Height / 2)).ToArgb() -ne [Drawing.Color]::FromArgb(139,34,30).ToArgb()) {
                throw "Missing red fill on $($button.Name)"
            }
        } finally { $bmp.Dispose() }
    }

    # Exercise selection and layout on the tabs in the actual packaged launcher.
    $pickerType = $assembly.GetType('CharacterPicker', $true)
    $picker = [Activator]::CreateInstance($pickerType)
    try {
        $fields = [Reflection.BindingFlags]'Instance,NonPublic'
        $tabs = $pickerType.GetField('_tabs', $fields).GetValue($picker)
        $help = $tabs.GetType().GetField('_help', $fields).GetValue($tabs)
        $pages = @($tabs.GetType().GetField('_buttons', $fields).GetValue($tabs).Keys)
        foreach ($title in @('Connection', 'VPS server', 'Room registries', 'Diagnostics', 'Network', 'Key bindings', 'Visuals', 'Gameplay', 'Convenience', 'Games')) {
            if ($pages.Text -notcontains $title) { throw "Missing page $title" }
        }
        if ($pages.Text -contains 'General' -or $pages.Text -contains 'Coop') { throw 'General settings page still visible.' }
        if ($pages.Text -contains 'God Mode / Debug' -or $pages.Text -contains 'Advanced') { throw 'Developer controls still visible.' }
        $settings = $pickerType.GetField('_settings', $fields).GetValue($picker)
        $networkRows = 0
        foreach ($page in $settings) {
            $options = $page.GetType().GetField('_settings', $fields).GetValue($page)
            foreach ($option in $options) {
                if ($option.Key -eq 'DebugMode') { throw 'Retired Debug Mode is still visible.' }
                if ($option.Key -eq 'NetworkDebug') {
                    if ($page.Text -ne 'Network' -or $option.Section -ne 'Net') { throw 'Network Debug is misplaced.' }
                    $networkRows++
                }
            }
        }
        if ($networkRows -ne 1) { throw "Expected one Network Debug control, found $networkRows." }
        $picker.Show()
        $registryPage = $pickerType.GetField('_registries', $fields).GetValue($picker)
        $registryPage.LoadSettings([RDR2Coop.Net.Ini]::Parse("[Coop]`nListServer="))
        $registryList = $registryPage.GetType().GetField('_list', $fields).GetValue($registryPage)
        $registryStatus = $registryPage.GetType().GetField('_status', $fields).GetValue($registryPage)
        if ($registryList.Items.Count -ne 1 -or $registryList.Items[0].ToString() -ne 'Default registry' -or
            $registryStatus.Text.Contains('192.144.12.248')) { throw 'Default registry must hide its address' }
        $connection = $pickerType.GetField('_connection', $fields).GetValue($picker)
        $tabs.SelectedTab = $connection
        $wasEnabled = $connection.Enabled
        $connection.Enabled = $true
        $direct = $connection.Controls.Find('DirectIpTab', $true)[0]
        $online = $connection.Controls.Find('OnlineTab', $true)[0]
        $gameTest = $connection.Controls.Find('TestConnection', $true)[0]
        $voiceTest = $connection.Controls.Find('TestVoice', $true)[0]
        if (!$gameTest.Visible -or !$voiceTest.Visible) { throw 'Missing Direct IP test buttons' }
        $address = $connection.GetType().GetField('_guestServer', $fields).GetValue($connection)
        $globe = $picker.Controls.Find('LanguagePicker', $true)[0]
        if (!$globe.Visible -or !$globe.Image -or $globe.Parent -ne $tabs.LanguageSlot -or
            $globe.ContextMenuStrip.Items.Count -ne 10) { throw 'Language control missing from left menu' }
        $lamp = $connection.Controls.Find('GameLight', $true)[0]
        $voiceLamp = $connection.Controls.Find('VoiceLight', $true)[0]
        $debugLine = $connection.Controls.Find('ConnectionDebug', $true)[0]
        if (!$lamp.Visible -or !$voiceLamp.Visible -or !$debugLine.Visible) { throw 'Connection summary missing' }
        $savedAddress = $address.Text
        $address.Text = '192.0.2.7'
        $globe.ContextMenuStrip.Items[1].PerformClick()
        if ($online.Text -eq 'Online Co-op' -or $lamp.Text -like '*Not tested*') { throw 'Language did not switch' }
        $globe.ContextMenuStrip.Items[0].PerformClick()
        if (!$direct.Active -or $connection.Online.Visible) { throw 'Expected Direct IP by default' }
        if ($online.Text -ne 'Online Co-op') { throw 'Unexpected online tab title' }
        Assert-SelectedTabColor $direct
        $keyMethod = $connection.Online.GetType().GetMethod('RoomKey')
        if ($keyMethod.Invoke($null, @(([string]('A' * 22)), 'TEST')) -ne '1I4D1qDYEMeHtNNRfqUCRg') { throw 'Room password derivation failed' }
        $online.PerformClick()
        if (!$online.Active -or !$connection.Online.Visible -or $address.Visible) { throw 'Online page did not open' }
        if (!$gameTest.Visible -or !$voiceTest.Visible) { throw 'Missing Online Co-op test buttons' }
        Assert-SelectedTabColor $online
        $connection.PeerStatus('Connected', 'WebRTC DIRECT', $false)
        $connection.PeerStatus('Failed', 'Mumble ERR', $true)
        if ($lamp.Text -notlike '*Connected*' -or $lamp.ForeColor -ne [Drawing.Color]::FromArgb(158, 218, 158) -or
            $voiceLamp.ForeColor -ne [Drawing.Color]::FromArgb(255, 149, 128) -or $debugLine.Text -notlike '*Mumble ERR*') {
            throw 'Game and voice results must be independent'
        }
        $direct.PerformClick()
        if ($lamp.Text -notlike '*Not tested*' -or $debugLine.Text -like '*Mumble ERR*') { throw 'Stale connection state' }
        if (!$direct.Active -or $connection.Online.Visible -or $address.Text -ne '192.0.2.7') { throw 'Direct IP profile lost' }
        $online.PerformClick()
        $page = $connection.Online
        # No production signaling or installed game is needed for room lifecycle tests.
        $pageType = $page.GetType()
        $publish = $pageType.GetField('publish', $fields).GetValue($page)
        $listing = $pageType.GetMethod('Listing', $fields)
        if ($publish.Checked -or $listing.Invoke($page, @($true, 'token', '')) -ne '-') { throw 'Room must start private' }
        $publish.Checked = $true
        if ($listing.Invoke($page, @($true, 'token', '')) -ne 'token 0 RnJpZW5kcw' -or
            $listing.Invoke($page, @($true, 'token', 'secret')) -ne 'token 1 RnJpZW5kcw' -or
            $listing.Invoke($page, @($false, 'token', '')) -ne '-') { throw 'Unexpected public listing metadata' }
        $pageType.GetField('hosting', $fields).SetValue($page, $true)
        $pageType.GetMethod('SetRunning', $fields).Invoke($page, @($true))
        $ticket = [RDR2Coop.Net.PeerSession]::Start($iniPath, $true, ('A' * 32))
        $pageType.GetField('session', $fields).SetValue($page, $ticket)
        $pageType.GetMethod('WatchHostGame', $fields).Invoke($page, @([string]$root))
        if (!$page.Running) { throw 'Room closed while waiting for game startup' }
        $dummy = Join-Path $root 'RDR2.exe'
        Copy-Item "$env:SystemRoot\System32\PING.EXE" $dummy
        $gameProcess = Start-Process $dummy -ArgumentList '-n 30 127.0.0.1' -WindowStyle Hidden -PassThru
        try {
            $checkGame = $pageType.GetMethod('CheckHostGame', $fields)
            $checkGame.Invoke($page, $null)
            if (!$page.Running -or !$pageType.GetField('game', $fields).GetValue($page)) { throw 'Host game not tracked' }
        } finally {
            if (!$gameProcess.HasExited) { $gameProcess.Kill() }
            $gameProcess.WaitForExit()
            $gameProcess.Dispose()
        }
        $checkGame.Invoke($page, $null)
        if ($page.Running -or $publish.Checked -or (Test-Path "$iniPath.peer")) { throw 'Game exit left a live host session' }
        $browseLine = $page.GetType().GetMethod('BrowseLine', $fields)
        $roomBox = $page.GetType().GetField('rooms', $fields).GetValue($page)
        $inviteBox = $page.GetType().GetField('invite', $fields).GetValue($page)
        $browseLine.Invoke($page, @('room AAAAAAAAAAAAAAAAAAAAAA 1 true VGVzdA'))
        $browseLine.Invoke($page, @('udp 203.0.113.42 27460 14 1 4 false U1VQRVJURVNU'))
        if ($roomBox.Rows.Count -ne 2) { throw 'Expected both room types' }
        $hostSecret = $pageType.GetField('hostPassword', $fields).GetValue($page)
        $hostSecret.Text = 'host-only'
        if ($roomBox.SelectedRows.Count) { throw 'Auto-selected a public room' }
        $roomBox.CurrentCell = $roomBox.Rows[0].Cells[0]
        if ($inviteBox.Text -ne 'R2-AAAAAAAAAAAAAAAAAAAAAA') { throw 'Missing P2P invite' }
        $roomBox.CurrentCell = $roomBox.Rows[1].Cells[0]
        if ($inviteBox.Text -or $roomBox.Rows[1].Cells[0].Value -ne 'SUPERTEST') { throw 'UDP selection kept P2P invite' }
        $page.GetType().GetField('passwordBox', $fields).GetValue($page).Text = 'fixture-password'
        $page.GetType().GetField('join', $fields).GetValue($page).PerformClick()
        if ($hostSecret.Text -ne 'host-only') { throw 'Guest selection modified host password' }
        $hostSecret.Clear()
        $guest = $connection.Read()
        if (!$direct.Active -or $guest.Hosting -or $guest.GuestPreferHost -or $guest.GuestServer -ne '203.0.113.42' -or
            $guest.GuestPort -ne '27460' -or $guest.GuestPassword -ne 'fixture-password') { throw 'Wrong UDP guest profile' }
        $address.Text = $savedAddress
        $connection.Enabled = $wasEnabled
        $mode = $connection.GetType().GetField('_mode', $fields).GetValue($connection)
        $vps = $connection.RemotePage
        $remote = $connection.GetType().GetField('_remote', $fields).GetValue($connection)
        $local = $connection.GetType().GetField('_localGroup', $fields).GetValue($connection)
        $mode.SelectedIndex = 0
        $tabs.SelectedTab = $vps
        [System.Windows.Forms.Application]::DoEvents()
        if (!$remote.Visible -or $local.Visible) { throw 'VPS controls missing.' }
        $voiceService = $connection.GetType().GetField('_voiceService', $fields).GetValue($connection)
        $voiceService.SelectedIndex = 1
        $remoteHints = @($remote.Controls.Find('GroupHint', $true))
        $directHints = @($connection.Controls.Find('GroupHint', $true))
        if ($remoteHints.Count -ne 3 -or $directHints.Count -ne 8) { throw 'Missing connection group hints' }
        foreach ($hint in ($directHints + $remoteHints)) {
            $trigger = $hint.Parent.Parent.Controls['BlockHelp']
            if (!$trigger -or $trigger.Text -ne '?' -or !$trigger.TabStop -or $trigger.AccessibleDescription -ne $hint.Text) {
                throw "Missing or stale block help for $($hint.Parent.Parent.Text)"
            }
            if (!$hint.Text.Trim() -or $hint.Parent.Parent -isnot [Windows.Forms.GroupBox]) { throw 'Invalid group hint' }
        }
        $remoteFields = @($remoteHints | ForEach-Object { $_.Parent.Controls })
        if ($remoteFields | Where-Object { $_ -is [Windows.Forms.CheckBox] }) { throw 'Obsolete VPS checkbox.' }
        $rows = @($remoteFields | Where-Object { $_.GetType().Name -eq 'ServerButtons' })
        if ($rows.Count -ne 3) { throw 'Missing server button rows.' }
        foreach ($width in @(960, 1440, 1000)) {
            $picker.ClientSize = [Drawing.Size]::new($width, 720)
            [System.Windows.Forms.Application]::DoEvents()
            foreach ($hint in $remoteHints) {
                if ($hint.Right -gt $hint.Parent.ClientSize.Width -or $hint.Height -lt $hint.GetPreferredSize([Drawing.Size]::new($hint.Width,0)).Height) {
                    throw "Clipped hint at width $width"
                }
            }
            foreach ($row in $rows) {
                foreach ($button in $row.Controls) {
                    $caption = [System.Windows.Forms.TextRenderer]::MeasureText($button.Text, $button.Font)
                    if ($button.Width -lt ($caption.Width + 26) -or $button.Right -gt $row.Width -or $button.Bottom -gt $row.Height) {
                        throw "Clipped server button $($button.Text) at width $width, button $($button.Bounds), row $($row.Size)"
                    }
                }
            }
        }
        $tabs.SelectedTab = $connection
        $mode.SelectedIndex = 2
        [System.Windows.Forms.Application]::DoEvents()
        if ($remote.Visible -or !$local.Visible) { throw 'Launcher mode should expose local hosting only.' }
        $mode.SelectedIndex = 1
        if ($remote.Visible -or $local.Visible) { throw 'In-game hosting should hide both server panels.' }
        $mode.SelectedIndex = 0
        $photo = $picker.Controls.Find('FrontierPhoto', $true)[0]
        if (!$photo) { throw 'Launcher photo missing' }
        $wallet = $photo.Controls.Find('WalletSelector', $true)[0]
        $address = $wallet.Controls.Find('WalletAddress', $true)[0]
        $copy = $wallet.Controls.Find('CopyWallet', $true)[0]
        if ($address -isnot [Windows.Forms.Label]) { throw 'Wallet address must be read only' }
        $token = $wallet.Controls.Find('WalletToken', $true)[0]
        $networkTitle = $wallet.Controls.Find('WalletNetwork', $true)[0]
        if ($token.Text -cne 'USDT' -or $wallet.GetColumnSpan($address) -ne 4) { throw 'Wallet table layout mismatch' }
        $destinations = [ordered]@{
            TRC20 = 'TKBvgSCEGkzz2gKz5qzsD9uVWWkjJxZh3b'
            ARB = '0x09d2ea30da9d1430e570fd16341a726bf5609cba'
            TON = 'UQDYZK_DrJV12PpKsAZUjaeZ0EscVaTvC-vf4MUIEv7bRoHc'
            ETH = '0x09d2ea30da9d1430e570fd16341a726bf5609cba'
        }
        $picker.ClientSize = [Drawing.Size]::new(1420, 870)
        # Hover changes the fill only. Check both the animation and reduced-motion paths.
        $fadeTimer = $wallet.GetType().GetField('fade', $fields).GetValue($wallet)
        $hoverOption = $wallet.Controls.Find('WalletARB', $true)[0]
        $original = $hoverOption.Fill
        foreach ($eventName in @('OnMouseEnter','OnMouseLeave')) {
            $hoverOption.GetType().GetMethod($eventName, $fields).Invoke($hoverOption, @([EventArgs]::Empty))
            $deadline = [DateTime]::UtcNow.AddSeconds(2)
            while ($fadeTimer.Enabled -and [DateTime]::UtcNow -lt $deadline) {
                [Windows.Forms.Application]::DoEvents()
                Start-Sleep -Milliseconds 15
            }
            if ($fadeTimer.Enabled -or ($hoverOption.Fill.Equals($original) -ne ($eventName -eq 'OnMouseLeave'))) {
                throw "Wallet transition did not settle on $eventName"
            }
            if (($address.Text -replace '\s','') -cne $destinations['TRC20']) { throw 'Hover changed wallet destination' }
        }
        foreach ($network in $destinations.Keys) {
            $option = $wallet.Controls.Find("Wallet$network", $true)[0]
            $option.PerformClick()
            [System.Windows.Forms.Application]::DoEvents()
            if ($networkTitle.Text -cne $option.AccessibleName) { throw "Wallet network mismatch $network" }
            if (($address.Text -replace '\s','') -cne $destinations[$network]) { throw "Address mismatch $network" }
            $bitmap = [Drawing.Bitmap]::new($photo.Width, $photo.Height)
            try {
                $photo.DrawToBitmap($bitmap, $photo.ClientRectangle)
                $bitmap.Save((Join-Path $env:RUNNER_TEMP "wallet-$network.png"), [Drawing.Imaging.ImageFormat]::Png)
            } finally { $bitmap.Dispose() }
            if ($env:GITHUB_ACTIONS -eq 'true') {
                $copy.PerformClick()
                if ([Windows.Forms.Clipboard]::GetText() -cne $destinations[$network]) { throw "Clipboard mismatch $network" }
            }
        }
        foreach ($width in @(960, 1190, 1260, 1440, 1200)) {
            $picker.ClientSize = [Drawing.Size]::new($width, 720)
            foreach ($page in $pages) {
                $tabs.SelectedTab = $page
                [System.Windows.Forms.Application]::DoEvents()
                $side = $photo.GetType().GetProperty('QrSide', $fields).GetValue($photo)
                if ($wallet.Bottom -ne ($photo.Height - 10) -or $wallet.Right -gt $photo.Width) { throw 'Wallet clipped' }
                if (!$photo.Visible -or $photo.Width -lt 230 -or $side -lt 128 -or $side -gt $photo.Width -or
                    $photo.Top -ne 0 -or $photo.Right -ne $picker.ClientSize.Width -or
                    $photo.Height -ne $picker.ClientSize.Height -or $tabs.Parent.Parent.Right -ne $photo.Left -or
                    ($tabs.Parent.Parent.Width -lt 960 -and !$tabs.Parent.Parent.HorizontalScroll.Visible) -or
                    $tabs.Parent.Width -lt 960) {
                    throw "Invalid photo on $($page.Text), requested $width client $($picker.ClientSize) photo $($photo.Bounds) grid $($tabs.Parent.Bounds) QR $side"
                }
                if ($page.Text -eq 'Diagnostics') {
                    $detailButtons = @('InstallationTab', 'RecentLogsTab', 'NetworkLogTab') | ForEach-Object {
                        $page.Controls.Find($_, $true)[0]
                    }
                    $detailViews = @('_files', '_logs', '_networkLog') | ForEach-Object {
                        $page.GetType().GetField($_, $fields).GetValue($page)
                    }
                    foreach ($index in @(1, 2, 0)) {
                        $button = $detailButtons[$index]
                        $button.PerformClick()
                        [System.Windows.Forms.Application]::DoEvents()
                        Assert-SelectedTabColor $button
                        $detailHelp = $page.Controls.Find('DetailHelp', $true)[0]
                        if (!$detailHelp.Visible -or !$detailHelp.AccessibleDescription -or
                            $detailHelp.AccessibleName -ne ($button.Text + ' help') -or
                            !$detailHelp.Parent.ClientRectangle.Contains($detailHelp.Bounds)) { throw "Invalid help for $($button.Name)" }
                        for ($i = 0; $i -lt 3; $i++) {
                            $tab = $detailButtons[$i]
                            $view = $detailViews[$i]
                            if (!$tab.Visible -or !$tab.Parent.ClientRectangle.Contains($tab.Bounds) -or
                                $tab.Active -ne ($i -eq $index) -or $view.Visible -ne ($i -eq $index)) {
                                throw "Wrong diagnostic tab or content at width $width for $($tab.Name)"
                            }
                            if ($i -gt 0 -and (!$view.ReadOnly -or $view.BorderStyle -ne 'None' -or
                                $view.BackColor.ToArgb() -ne [Drawing.Color]::FromArgb(46,33,26).ToArgb())) {
                                throw "Unexpected log viewer style on $($tab.Name)"
                            }
                        }
                    }
                }
                $isConnection = $page -eq $connection
                foreach ($button in @($gameTest, $voiceTest)) {
                    if ($button.Visible -ne $isConnection) { throw "Unexpected test button visibility on $($page.Text)" }
                    if ($isConnection -and ($button.Width -le 0 -or $button.Height -le 0 -or
                        !$button.Parent.ClientRectangle.Contains($button.Bounds))) { throw "Clipped test button $($button.Name)" }
                }
                if ($isConnection -and $gameTest.Bounds.IntersectsWith($voiceTest.Bounds)) { throw 'Overlapping test buttons' }
                if (!$page.Visible -or !$help.Visible -or !$help.Text.Trim() -or $help.Text -ne $page.HelpText) {
                    throw "Missing or stale help on $($page.Text)"
                }
                $pageHelp = $tabs.Controls.Find('PageHelp', $true)[0]
                if (!$pageHelp.Visible -or $pageHelp.AccessibleDescription -ne $page.HelpText -or
                    !$pageHelp.Parent.ClientRectangle.Contains($pageHelp.Bounds)) { throw "Invalid page help on $($page.Text)" }
                $labelBounds = $help.RectangleToScreen($help.ClientRectangle)
                $pageBounds = $page.RectangleToScreen($page.ClientRectangle)
                $needed = $help.GetPreferredSize([Drawing.Size]::new($help.Width, 0))
                if ($labelBounds.Bottom -gt $pageBounds.Top -or $help.Height -lt $needed.Height -or
                    $pageBounds.Height -le 0 -or $labelBounds.Right -gt $pageBounds.Right) {
                    throw "Help overlaps or clips on $($page.Text) at width $width"
                }
            }
        }
        Write-Output "Verified help on $($pages.Count) tabs at five requested window widths."
    } finally { $picker.Dispose() }
} finally {
    if ([IO.Directory]::Exists($root)) { Remove-Item -LiteralPath $root -Recurse -Force }
}
