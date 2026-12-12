# SPDX-License-Identifier: GPL-3.0-only

<#
.SYNOPSIS
Run the installed HKX3 extension smoke suite on stock Windows Blender.
.DESCRIPTION
Run from an x64 Visual Studio developer PowerShell with the .NET 10 SDK installed.
The required archive is the same packaged ZIP used by the Linux smoke suite.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Archive,
    [string]$Blender = $(if ($env:HKX3_BLENDER) { $env:HKX3_BLENDER } else { 'blender.exe' })
)

$ErrorActionPreference = 'Stop'

function Invoke-Checked([string]$Application, [string[]]$Arguments) {
    & $Application @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Application exited with status $LASTEXITCODE."
    }
}

$archivePath = (Resolve-Path -LiteralPath $Archive).ProviderPath
$blenderPath = (Get-Command -Name $Blender -CommandType Application).Source
$dotnetPath = (Get-Command -Name dotnet.exe -CommandType Application).Source
if (!(Get-Command -Name cl.exe -CommandType Application -ErrorAction SilentlyContinue)) {
    throw 'Run this smoke test in an x64 Visual Studio developer PowerShell so it can compile the ABI test DLL.'
}
if ($env:VSCMD_ARG_TGT_ARCH -and $env:VSCMD_ARG_TGT_ARCH -ne 'x64') {
    throw 'The ABI test DLL requires the x64 Visual Studio compiler target.'
}

$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).ProviderPath
$userDirectory = [Environment]::GetFolderPath('UserProfile')
$tempDirectory = [IO.Path]::GetTempPath()
if ([IO.Path]::GetPathRoot($tempDirectory) -ne [IO.Path]::GetPathRoot($userDirectory)) {
    $tempDirectory = $userDirectory
}
$run = Join-Path $tempDirectory ('hkx3-smoke-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $run | Out-Null
$resourceVariables = @('BLENDER_USER_CONFIG', 'BLENDER_USER_SCRIPTS', 'BLENDER_USER_EXTENSIONS',
                       'BLENDER_USER_DATAFILES', 'BLENDER_USER_RESOURCES', 'ALSOFT_DRIVERS')
$previous = @{}
foreach ($name in $resourceVariables) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}

Push-Location -LiteralPath $repository
try {
    foreach ($name in $resourceVariables) {
        [Environment]::SetEnvironmentVariable($name, $null, 'Process')
    }
    $env:BLENDER_USER_RESOURCES = Join-Path $run 'blender'
    $env:ALSOFT_DRIVERS = 'null'

    Invoke-Checked $blenderPath @('--factory-startup', '--offline-mode', '--command', 'extension', 'validate', $archivePath)
    Copy-Item -LiteralPath (Join-Path $repository 'HKX3.Tests\Fixtures\skeleton.xml') -Destination $run
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ragdoll.xml') -Destination $run
    $xmlToHkx = Join-Path $repository 'HKX3.Tools\xml-to-hkx'
    $hkxToXml = Join-Path $repository 'HKX3.Tools\hkx-to-xml'
    $converter = Join-Path $run 'converter'
    $skeletonXml = Join-Path $run 'skeleton.xml'
    $skeletonHkx = Join-Path $run 'skeleton.hkx'
    $ragdollXml = Join-Path $run 'ragdoll.xml'
    $dotnetArguments = @('--configuration', 'Release', '--no-launch-profile', '--artifacts-path', $converter, '--', '--sidecar')
    Invoke-Checked $dotnetPath (@('run', '--project', $xmlToHkx) + $dotnetArguments + @($skeletonXml))
    Invoke-Checked $dotnetPath (@('run', '--project', $hkxToXml) + $dotnetArguments + @($skeletonHkx))
    Invoke-Checked $dotnetPath (@('run', '--project', $xmlToHkx) + $dotnetArguments + @($ragdollXml))

    $testScript = Join-Path $PSScriptRoot 'test_installed_extension.py'
    Invoke-Checked $blenderPath @('--background', '--factory-startup', '--offline-mode', '--disable-autoexec',
                                  '--python-exit-code', '1', '--python', $testScript, '--', $archivePath, $skeletonHkx, $run)
}
finally {
    Pop-Location
    foreach ($name in $resourceVariables) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process')
    }
    Remove-Item -LiteralPath $run -Recurse -Force
}
