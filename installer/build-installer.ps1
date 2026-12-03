# Builds WheelPad and its installer. Result: installer\out\WheelPad-Setup-<version>.msi
param([string]$Version, [switch]$SkipTests)
$ErrorActionPreference = 'Stop'; $r = Split-Path $PSScriptRoot
if (-not $Version) { $Version = ([xml](Get-Content "$r\Directory.Build.props" -Raw)).Project.PropertyGroup.Version }
function Check($what) { if ($LASTEXITCODE) { throw "$what failed" } }
if (-not $SkipTests) { dotnet test "$r\tests\WheelPad.Core.Tests" --nologo -v q; Check 'tests' }
if (Test-Path "$r\publish") { Remove-Item "$r\publish" -Recurse -Force }
dotnet publish "$r\src\WheelPad.App" -c Release -r win-x64 --self-contained true -o "$r\publish" "-p:Version=$Version" --nologo -v q; Check 'app'
if (Test-Path "$r\publish-host") { Remove-Item "$r\publish-host" -Recurse -Force }
dotnet publish "$r\src\WheelPad.PadHost" -c Release -r win-x64 --self-contained true -o "$r\publish-host" "-p:Version=$Version" --nologo -v q; Check 'controller program'
# Share one copy of .NET: add only the files the app does not have. Stop if a shared file differs.
foreach ($f in Get-ChildItem "$r\publish-host" -Recurse -File) {
  $to = Join-Path "$r\publish" $f.FullName.Substring("$r\publish-host\".Length)
  if (Test-Path $to) { if ((Get-FileHash $to).Hash -ne (Get-FileHash $f.FullName).Hash -and $f.Extension -ne '.pdb') { throw "$($f.Name) differs between the two programs" } }
  else { New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null; Copy-Item $f.FullName $to }
}
Remove-Item "$r\publish-host" -Recurse -Force
# Debugging tools, not needed to run
Get-ChildItem "$r\publish" -File | Where-Object { $_.Name -match '^(createdump\.exe|mscordaccore.*\.dll|mscordbi\.dll|Microsoft\.DiaSymReader\.Native.*\.dll)$' } | Remove-Item
New-Item -ItemType Directory -Force "$r\publish\HIDMaestro" | Out-Null
Copy-Item "$r\lib\HIDMaestro\uninstall\HIDMaestroUninstall.exe", "$r\lib\HIDMaestro\LICENSE", "$r\lib\HIDMaestro\THIRD-PARTY-NOTICES.txt" "$r\publish\HIDMaestro"
Copy-Item "$r\README.md" "$r\publish"
New-Item -ItemType Directory -Force "$r\publish\docs" | Out-Null; Copy-Item "$r\docs\screenshot.png" "$r\publish\docs"; New-Item -ItemType Directory -Force "$r\publish\assets" | Out-Null; Copy-Item "$r\assets\wheelpad.png" "$r\publish\assets"
dotnet build "$r\installer\WheelPad.Installer.wixproj" -c Release -o "$r\installer\out" "-p:Version=$Version" --nologo -v q; Check 'installer'
Move-Item "$r\installer\out\en-US\WheelPad-Setup-$Version.msi" "$r\installer\out" -Force
