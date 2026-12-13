param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;

public static class PackagedLauncherIcon
{
    [DllImport("user32.dll", EntryPoint = "PrivateExtractIconsW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint Extract(string path, int index, int width, int height,
        out IntPtr icon, out uint id, uint count, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    private static Bitmap Read(string path, int size)
    {
        IntPtr handle;
        uint id;
        if (Extract(path, 0, size, size, out handle, out id, 1, 0) != 1 || handle == IntPtr.Zero)
            throw new InvalidOperationException("Windows could not extract the icon from " + path);
        try
        {
            using (var icon = Icon.FromHandle(handle)) return icon.ToBitmap();
        }
        finally { DestroyIcon(handle); }
    }

    public static void Verify(string exe, string source, int size)
    {
        using (var actual = Read(exe, size))
        using (var expected = Read(source, size))
        {
            if (actual.Width != size || actual.Height != size || expected.Size != actual.Size)
                throw new InvalidOperationException("Unexpected icon size: " + size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (actual.GetPixel(x, y).ToArgb() != expected.GetPixel(x, y).ToArgb())
                        throw new InvalidOperationException("Packaged icon differs at size " + size);
        }
    }
}
'@

$exe = Join-Path ([IO.Path]::GetTempPath()) ("coop-icon-" + [Guid]::NewGuid().ToString("N") + ".exe")
$source = Join-Path $PSScriptRoot 'Launcher.ico'
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $Package).Path)
try {
    foreach ($item in $zip.Entries) {
        if ($item.FullName -match '(^|[\\/])assets[\\/]') {
            throw "Development assets found in player ZIP: $($item.FullName)"
        }
    }
    $entry = $zip.GetEntry('RDR2-Coop/RDR2-COOP.exe')
    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $exe)
    foreach ($size in @(16, 20, 24, 32, 40, 48, 64, 96, 128, 256)) {
        [PackagedLauncherIcon]::Verify($exe, $source, $size)
    }
    # WinForms loads the same artwork from the executable for its title bar.
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe))
    foreach ($name in $assembly.GetManifestResourceNames()) {
        if ($name -match '(^|[.\\/])(assets|CoopPortrait)[.\\/]') {
            throw "Development asset embedded in launcher: $name"
        }
    }
    $stream = $assembly.GetManifestResourceStream('Launcher.ico')
    if (!$stream) { throw 'Launcher window icon resource missing' }
    try {
        $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
        if ($hash -ne (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash) {
            throw 'Launcher window icon differs from the checked-in icon'
        }
    } finally { $stream.Dispose() }
    Write-Output 'Verified packaged native and WinForms launcher icons (16 to 256 pixels).'
} finally {
    $zip.Dispose()
    [IO.File]::Delete($exe)
}
