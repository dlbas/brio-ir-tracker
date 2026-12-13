[CmdletBinding()]
param(
    [switch]$WithInstaller,
    [switch]$Test,
    [switch]$Lint,
    [string]$Formatter = 'clang-format'
)

$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    [string[]]$sources = (Get-ChildItem src -Filter *.cs).FullName
    [string[]]$tests = (Get-ChildItem tests -Filter *.cs).FullName
    if ($Lint) {
        & $Formatter --dry-run --Werror @sources @tests
        if ($LASTEXITCODE) { throw 'Formatting check failed.' }
    }
    $flags = @('/nologo', '/platform:x64', '/optimize+', '/warn:4', '/warnaserror+',
               '/r:System.Runtime.dll', '/r:System.Collections.dll')
    foreach ($name in 'Media','Foundation','Graphics','Devices','Storage','System') {
        $flags += "/r:$env:WINDIR\System32\WinMetadata\Windows.$name.winmd"
    }
    if ($WithInstaller) {
        $dll = 'obs-virtualcam-module64.dll'
        $module = "vendor\$dll"
        $expected = 'CD6585BC6BAF4189CA77D8E57E8B18482F31FCCEF1CF7722159CD179DFCA9311'
        if (!(Test-Path $module)) { throw "Missing $module. See README for the OBS 33.0.3 download." }
        if ((Get-FileHash $module).Hash -ne $expected) { throw 'Unexpected OBS module SHA-256.' }
        $flags += "/resource:$module,$dll"
    }
    New-Item bin -ItemType Directory -Force | Out-Null
    & $compiler @flags /target:winexe /out:bin\BrioVideo.exe @sources
    if ($LASTEXITCODE) { throw 'Application build failed.' }
    Write-Host 'Built bin\BrioVideo.exe'
    if ($Test) {
        & $compiler @flags /target:exe /main:Checks /out:bin\Checks.exe @sources @tests
        if ($LASTEXITCODE) { throw 'Test build failed.' }
        & .\bin\Checks.exe
        if ($LASTEXITCODE) { throw 'Tests failed.' }
    }
} finally {
    Pop-Location
}
