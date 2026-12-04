# Writes the release notes: the text under this version in CHANGELOG.md. Stops if there is none.
param([Parameter(Mandatory)][version]$Version, [string]$Notes = 'release-notes.md', [string]$Changelog = "$PSScriptRoot/../../CHANGELOG.md")
$ErrorActionPreference = 'Stop'
$heading = '^##\s+\[?' + [regex]::Escape("$Version") + '\]?(\s+-\s+\d{4}-\d{2}-\d{2})?\s*$'
$found = $false; $text = @()
foreach ($line in Get-Content $Changelog) {
  if ($line -match '^##\s') { if ($found) { break }; $found = $line -match $heading; continue }
  if ($found -and $line -match '^\[[^\]]+\]:\s') { break } # the links at the bottom
  if ($found) { $text += $line }
}
if (-not $found) { throw "CHANGELOG.md has no heading for $Version. Add one like: ## [$Version] - 2026-12-31" }
if (-not ($text -match '^\s*[-*]\s+\S')) { throw "CHANGELOG.md has no changes under $Version" }
($text -join "`n").Trim(), '', 'The setup file is not signed, so Windows may show a warning. The wheel can move by itself: read "Stay safe" in the README first.' | Set-Content $Notes
