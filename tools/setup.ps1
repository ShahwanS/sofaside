# Makes the installer for other people: one file to double-click, with everything inside.
# Usage: powershell -File tools\setup.ps1
# -Test makes one under another name, which can be tried next to an installed Sofaside.
param([switch]$Test)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version
$artifacts = "$root\artifacts"
$name = if ($Test) { 'Sofaside-Setup-Test' } else { "Sofaside-Setup-$version" }
$work = "$artifacts\setup"

function Build-Setup([string]$To, [string[]]$More) {
    $options = '/nologo', '/target:winexe', '/platform:x64', '/optimize+', "/out:$To",
        "/win32icon:$root\src\Sofaside.App\sofaside.ico", "/win32manifest:$PSScriptRoot\setup\Setup.manifest",
        '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll', '/r:Microsoft.CSharp.dll',
        '/r:Microsoft.VisualBasic.dll'
    if ($Test) { $options += '/define:TEST' }
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" $options $More "$PSScriptRoot\setup\*.cs"
    if ($LASTEXITCODE -ne 0) { throw "Couldn't build $To." }
}

if (Test-Path $work) { Remove-Item $work -Recurse }
& "$PSScriptRoot\publish.ps1" -To "$work\Sofaside" -WithDotNet
Copy-Item "$root\LICENSE", "$root\PRIVACY.md", "$root\THIRD-PARTY.md" "$work\Sofaside"
Build-Setup "$work\Sofaside\Uninstall.exe"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory("$work\Sofaside", "$work\sofaside.zip")
Build-Setup "$artifacts\$name.exe" "/resource:$work\sofaside.zip,sofaside.zip"
Remove-Item $work -Recurse
"{0}: {1:N0} MB" -f "$artifacts\$name.exe", ((Get-Item "$artifacts\$name.exe").Length / 1MB)
