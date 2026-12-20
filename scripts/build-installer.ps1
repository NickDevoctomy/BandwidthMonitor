<#
.SYNOPSIS
    Publishes the service and the tray app and packages them as artifacts\installer\BandwidthMonitor-<version>-x64.msi.
.DESCRIPTION
    The service, the tray app and the MSI all get the same version, VersionPrefix.<revision>.
    Without -Revision, publishing the service works out the revision (Directory.Build.targets: what a "*" wildcard
    gives) and the other steps take the number it wrote. With -Revision, every step uses that number.

    Each step writes its full output to artifacts\logs. If a step fails, its errors are repeated in the failure message.
.PARAMETER Revision
    The revision to build, instead of the wildcard's. CI passes its run number.
.EXAMPLE
    .\scripts\build-installer.ps1
#>
[CmdletBinding()]
param(
    [ValidateRange(0, 65534)]
    [int] $Revision
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'artifacts\logs'
New-Item -ItemType Directory -Force $logs | Out-Null

function Invoke-DotNet([string] $Step, [string[]] $Arguments) {
    $log = Join-Path $logs "$Step.log"
    $errorLog = Join-Path $logs "$Step.errors.log"
    Remove-Item $log, $errorLog -ErrorAction Ignore

    # MSBuild writes these files itself, so they are complete whatever happens to the console output.
    & dotnet @Arguments "-flp1:LogFile=$log;Verbosity=normal" "-flp2:LogFile=$errorLog;ErrorsOnly" | Out-Host
    if ($LASTEXITCODE -ne 0) {
        $errors = if (Test-Path $errorLog) { Get-Content $errorLog -Raw }
        throw "'dotnet $Arguments' failed with exit code $LASTEXITCODE.`n$errors`nFull log: $log"
    }
}

$publishService = @('publish', "$root\src\BandwidthMonitor.Service", '-p:PublishProfile=win-x64')
if ($PSBoundParameters.ContainsKey('Revision')) {
    Invoke-DotNet 'publish-service' ($publishService + "-p:BuildRevision=$Revision")
}
else {
    Invoke-DotNet 'publish-service' $publishService
    $Revision = [int] (Get-Content (Join-Path $root 'artifacts\build-revision.txt') -Raw).Trim()
}

Invoke-DotNet 'publish-tray' @('publish', "$root\src\BandwidthMonitor", '-p:PublishProfile=win-x64', "-p:BuildRevision=$Revision")

# Always rebuild: after a failed validation, an incremental build would reuse the rejected .msi and report success.
Invoke-DotNet 'installer' @('build', "$root\installer\BandwidthMonitor.Installer.wixproj", '-c', 'Release', '-t:Rebuild', "-p:BuildRevision=$Revision")
