# Makes the installer for other people: one file to double-click, with everything inside.
# Usage: powershell -File tools\setup.ps1
# -Test makes one under another name, which can be tried next to an installed Alcove.
param([switch]$Test)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version
$artifacts = "$root\artifacts"
$name = if ($Test) { 'Alcove-Setup-Test' } else { "Alcove-Setup-$version" }
$work = "$artifacts\setup"

function Build-Setup([string]$To, [string[]]$More) {
    $options = '/nologo', '/target:winexe', '/platform:x64', '/optimize+', "/out:$To",
        "/win32icon:$root\src\Alcove.App\alcove.ico", "/win32manifest:$PSScriptRoot\setup\Setup.manifest",
        '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll', '/r:Microsoft.CSharp.dll'
    if ($Test) { $options += '/define:TEST' }
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" $options $More "$PSScriptRoot\setup\Setup.cs"
    if ($LASTEXITCODE -ne 0) { throw "Couldn't build $To." }
}

if (Test-Path $work) { Remove-Item $work -Recurse }
& "$PSScriptRoot\publish.ps1" -To "$work\Alcove" -WithDotNet
Copy-Item "$root\LICENSE", "$root\PRIVACY.md", "$root\THIRD-PARTY.md" "$work\Alcove"
Build-Setup "$work\Alcove\Uninstall.exe"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory("$work\Alcove", "$work\alcove.zip")
Build-Setup "$artifacts\$name.exe" "/resource:$work\alcove.zip,alcove.zip"
Remove-Item $work -Recurse
"{0}: {1:N0} MB" -f "$artifacts\$name.exe", ((Get-Item "$artifacts\$name.exe").Length / 1MB)
