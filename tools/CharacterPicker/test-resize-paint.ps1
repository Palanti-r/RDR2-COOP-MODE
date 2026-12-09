# Check the actual packaged WinForms controls on Windows PowerShell.
param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Join-Path ([IO.Path]::GetTempPath()) ("coop-resize-" + [Guid]::NewGuid().ToString("N"))

try {
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Package).Path, $root)
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $root 'RDR2-Coop/RDR2CoopCharacterPicker.exe')))
    $getStyle = [System.Windows.Forms.Control].GetMethod('GetStyle', [Reflection.BindingFlags]'Instance,NonPublic')
    $ink = [Drawing.Color]::FromArgb(33, 24, 19)
    foreach ($name in @('FrontierBanner', 'FrontierPaper', 'FrontierButton', 'FrontierPortrait')) {
        $type = $assembly.GetType($name, $true)
        if ($name -eq 'FrontierBanner') {
            $control = [Activator]::CreateInstance($type, [object[]]@('Resize test'))
        } else {
            $control = [Activator]::CreateInstance($type)
        }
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
            if ($name -eq 'FrontierBanner' -or $name -eq 'FrontierPaper') {
                $control.BackColor = $ink
                $fill = if ($name -eq 'FrontierBanner') { [Drawing.Color]::FromArgb(139, 34, 30) } else { [Drawing.Color]::FromArgb(235, 219, 184) }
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
} finally {
    if ([IO.Directory]::Exists($root)) { Remove-Item -LiteralPath $root -Recurse -Force }
}
