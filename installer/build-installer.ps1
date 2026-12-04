# Builds WheelPad and its installer. Result: installer\out\WheelPad-Setup-<version>.msi
param([string]$Version, [switch]$SkipTests)
$ErrorActionPreference = 'Stop'; $r = Split-Path $PSScriptRoot
if (-not $Version) { $Version = ([xml](Get-Content "$r\Directory.Build.props" -Raw)).Project.PropertyGroup.Version }
function Check($what) { if ($LASTEXITCODE) { throw "$what failed" } }
if (-not $SkipTests) { dotnet test "$r\tests\WheelPad.Core.Tests" --nologo -v q; Check 'tests' }
if (Test-Path "$r\publish") { Remove-Item "$r\publish" -Recurse -Force }
# Only .NET itself is trimmed, see Directory.Build.targets. Each program trims it differently, so the controller program has its own folder.
$trim = '-p:PublishTrimmed=true', '-p:TrimMode=partial'
dotnet publish "$r\src\WheelPad.App" -c Release -r win-x64 --self-contained true @trim -o "$r\publish" "-p:Version=$Version" --nologo -v q; Check 'app'
dotnet publish "$r\src\WheelPad.PadHost" -c Release -r win-x64 --self-contained true @trim -o "$r\publish\PadHost" "-p:Version=$Version" --nologo -v q; Check 'controller program'
# HIDMaestro must be the exact file the spike scripts check.
if ((Get-FileHash "$r\publish\PadHost\HIDMaestro.Core.dll").Hash -ne (Get-FileHash "$r\lib\HIDMaestro\HIDMaestro.Core.dll").Hash) { throw 'HIDMaestro.Core.dll was changed by the build' }
# Debugging tools, not needed to run
Get-ChildItem "$r\publish", "$r\publish\PadHost" -File | Where-Object { $_.Name -match '^(createdump\.exe|mscordaccore.*\.dll|mscordbi\.dll|Microsoft\.DiaSymReader\.Native.*\.dll)$' } | Remove-Item
New-Item -ItemType Directory -Force "$r\publish\HIDMaestro" | Out-Null
Copy-Item "$r\lib\HIDMaestro\uninstall\HIDMaestroUninstall.exe", "$r\lib\HIDMaestro\LICENSE", "$r\lib\HIDMaestro\THIRD-PARTY-NOTICES.txt" "$r\publish\HIDMaestro"
Copy-Item "$r\README.md", "$r\LICENSE" "$r\publish"
New-Item -ItemType Directory -Force "$r\publish\docs" | Out-Null; Copy-Item "$r\docs\screenshot.png" "$r\publish\docs"; New-Item -ItemType Directory -Force "$r\publish\assets" | Out-Null; Copy-Item "$r\assets\wheelpad.png" "$r\publish\assets"
dotnet build "$r\installer\WheelPad.Installer.wixproj" -c Release -o "$r\installer\out" "-p:Version=$Version" --nologo -v q; Check 'installer'
Move-Item "$r\installer\out\en-US\WheelPad-Setup-$Version.msi" "$r\installer\out" -Force
