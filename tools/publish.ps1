# Builds Shelf and its hours helper into one folder that can be run or copied as it is.
# Usage: powershell -File tools\publish.ps1 -To E:\Somewhere\Shelf
param([Parameter(Mandatory)][string]$To)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot

# Windows locks the files of a running program, and the helper always runs. Shelf starts it again when it opens.
New-Item -ItemType Directory -Force $To | Out-Null
$folder = (Resolve-Path $To).Path.TrimEnd('\') + '\'
$running = Get-Process Shelf, Shelf.Tracker -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($folder, 'OrdinalIgnoreCase') }
if ($running.Name -contains 'Shelf') { throw "Close Shelf first: it is running from $To." }
if ($running) {
    [Threading.EventWaitHandle]::OpenExisting('Shelf.HoursHelper.Stop').Set() | Out-Null
    $running | Wait-Process -Timeout 15
}

foreach ($project in 'Shelf.App', 'Shelf.Tracker') {
    # ReadyToRun compiles ahead of time, which is what makes the first window appear quickly.
    dotnet publish "$root\src\$project" --configuration Release --runtime win-x64 --no-self-contained `
        -p:PublishReadyToRun=true -p:DebugType=none -p:SatelliteResourceLanguages=en --output $To -v quiet -nologo
    if ($LASTEXITCODE -ne 0) { throw "Couldn't publish $project." }
}
