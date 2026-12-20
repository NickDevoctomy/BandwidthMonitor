<#
.SYNOPSIS
    Builds src\BandwidthMonitor\Assets\BandwidthMonitor.ico from BandwidthMonitor.svg in the same folder.
.DESCRIPTION
    Needs ImageMagick 7 (magick.exe) on PATH. Renders the SVG once at 1024 px, scales it down to each icon size with a
    Lanczos filter, and packs the sizes into one .ico. Run it after changing the SVG and commit both files: the build
    uses the .ico as it is and doesn't need ImageMagick.
.EXAMPLE
    .\scripts\build-icon.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$assets = Join-Path $root 'src\BandwidthMonitor\Assets'
$svg = Join-Path $assets 'BandwidthMonitor.svg'
$ico = Join-Path $assets 'BandwidthMonitor.ico'
$sizes = 256, 64, 48, 40, 32, 24, 20, 16

if (-not (Get-Command magick -ErrorAction SilentlyContinue)) {
    throw 'ImageMagick 7 (magick.exe) is not on PATH.'
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) "BandwidthMonitor-icon-$PID"
New-Item -ItemType Directory -Force $work | Out-Null
try {
    function Invoke-Magick([string[]] $Arguments) {
        $output = & magick @Arguments 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "'magick $Arguments' failed with exit code $LASTEXITCODE.`n$($output -join "`n")"
        }
    }

    # The SVG is 256 px at 96 dpi, so 384 dpi renders it at 1024 px.
    $master = Join-Path $work 'master.png'
    Invoke-Magick @('-background', 'none', '-density', '384', $svg, '-resize', '1024x1024', $master)

    $frames = foreach ($size in $sizes) {
        $frame = Join-Path $work "$size.png"
        Invoke-Magick @($master, '-filter', 'Lanczos', '-resize', "${size}x${size}", $frame)
        $frame
    }

    Invoke-Magick ($frames + $ico)
    Write-Host "Wrote $ico ($($sizes -join ', ') px)"
}
finally {
    Remove-Item -Recurse -Force $work -ErrorAction Ignore
}
