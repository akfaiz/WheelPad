# Builds WheelPad into .\dist
$ErrorActionPreference = 'Stop'; $r = $PSScriptRoot
dotnet test "$r\tests\WheelPad.Core.Tests" --nologo -v q; if ($LASTEXITCODE) { throw 'tests failed' }
dotnet publish "$r\src\WheelPad.App" -c Release -r win-x64 --self-contained false -o "$r\dist" --nologo -v q; if ($LASTEXITCODE) { throw 'app build failed' }
dotnet publish "$r\src\WheelPad.PadHost" -c Release -r win-x64 --self-contained false -o "$r\dist\PadHost" --nologo -v q; if ($LASTEXITCODE) { throw 'host build failed' }
