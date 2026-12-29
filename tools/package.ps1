# Makes the download for other people: one zip that runs on any 64-bit Windows 10 or 11, without installing .NET.
# Usage: powershell -File tools\package.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version
$artifacts = "$root\artifacts"
$folder = "$artifacts\Sofaside"
$zip = "$artifacts\Sofaside-$version.zip"

if (Test-Path $folder) { Remove-Item $folder -Recurse }
& "$PSScriptRoot\publish.ps1" -To $folder -WithDotNet
Copy-Item "$root\LICENSE", "$root\PRIVACY.md", "$root\THIRD-PARTY.md" $folder
Compress-Archive $folder $zip -Force
"{0}: {1:N0} MB" -f $zip, ((Get-Item $zip).Length / 1MB)
