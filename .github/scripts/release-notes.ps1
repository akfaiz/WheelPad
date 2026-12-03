# Writes the release notes for a version, from the commit messages since the release before it.
param([Parameter(Mandatory)][version]$Version, [string]$Notes = 'release-notes.md')
$ErrorActionPreference = 'Stop'; $PSNativeCommandUseErrorActionPreference = $true
$root = Resolve-Path "$PSScriptRoot/../.."
$last = git -C $root tag --list 'v*' | Where-Object { $_ -match '^v\d+\.\d+\.\d+$' } | ForEach-Object { [version]$_.Substring(1) } | Where-Object { $_ -lt $Version } | Sort-Object | Select-Object -Last 1
$range = $last ? "v$last..HEAD" : 'HEAD'

$breaking = @(); $added = @(); $fixed = @()
$log = (git -C $root log --no-merges --format='%s%x1f%b%x1e' $range) -join "`n"
foreach ($c in $log.Split([char]0x1e)) {
  $subject, $body = $c.Trim().Split([char]0x1f, 2)
  if ($subject -notmatch '^(?<type>[a-z]+)(\([^)]*\))?(?<bang>!)?:\s*(?<text>.+)$') { continue }
  $type = $Matches.type; $line = "- $($Matches.text)"
  if ($Matches.bang -or $body -cmatch '(?m)^BREAKING[ -]CHANGE:') { $breaking += $line }
  elseif ($type -eq 'feat') { $added += $line }
  elseif ($type -in 'fix', 'perf') { $fixed += $line }
}

$text = @()
if ($breaking) { $text += '## Breaking', '', $breaking, '' }
if ($added) { $text += '## New', '', $added, '' }
if ($fixed) { $text += '## Fixed', '', $fixed, '' }
$text += 'The setup file is not signed, so Windows may show a warning. The wheel can move by itself: read "Stay safe" in the README first.'
$text | ForEach-Object { $_ } | Set-Content $Notes
