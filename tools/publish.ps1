# Builds Alcove and its hours helper into one folder that can be run or copied as it is.
# Usage: powershell -File tools\publish.ps1 -To E:\Somewhere\Alcove
# With -WithDotNet it also runs on a PC without .NET, and is much larger.
param([Parameter(Mandatory)][string]$To, [switch]$WithDotNet)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot

# Windows locks the files of a running program, and the helper always runs. It starts again at the end.
New-Item -ItemType Directory -Force $To | Out-Null
$folder = (Resolve-Path $To).Path.TrimEnd('\') + '\'
$running = Get-Process Alcove, Alcove.Tracker -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($folder, 'OrdinalIgnoreCase') }
if ($running.Name -contains 'Alcove') { throw "Close Alcove first: it is running from $To." }
if ($running) {
    $helper = (Get-CimInstance Win32_Process -Filter "ProcessId = $($running[0].Id)").CommandLine
    [Threading.EventWaitHandle]::OpenExisting('Alcove.HoursHelper.Stop').Set() | Out-Null
    $running | Wait-Process -Timeout 15
}

foreach ($project in 'Alcove.App', 'Alcove.Tracker') {
    # ReadyToRun compiles ahead of time, which is what makes the first window appear quickly.
    dotnet publish "$root\src\$project" --configuration Release --runtime win-x64 `
        --self-contained $WithDotNet.IsPresent.ToString().ToLower() `
        -p:PublishReadyToRun=true -p:DebugType=none -p:SatelliteResourceLanguages=en --output $To -v quiet -nologo
    if ($LASTEXITCODE -ne 0) { throw "Couldn't publish $project." }
}

if ($helper -match '^"?(?<program>.+?\.exe)"?\s*(?<options>.*)$') {
    if ($Matches.options) { Start-Process $Matches.program $Matches.options } else { Start-Process $Matches.program }
}
