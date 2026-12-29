# Gives everyone who has Sofaside the version in Directory.Build.props. Raise that number first.
# Only the zip goes to the public repository. The code stays in the private one.
# Usage: powershell -File tools\release.ps1 -Notes "What is new"
param([Parameter(Mandatory)][string]$Notes)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$downloads = 'ShahwanS/sofaside-downloads'
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version

if (git -C $root status --porcelain) { throw 'Commit your changes first, so the release matches the code.' }
dotnet test "$root\Sofaside.slnx" -nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Not every test passes.' }
& "$PSScriptRoot\package.ps1"
gh release create "v$version" "$root\artifacts\Sofaside-$version.zip" --repo $downloads --title "Sofaside $version" `
    --notes $Notes
if ($LASTEXITCODE -ne 0) { throw "Couldn't release $version." }
