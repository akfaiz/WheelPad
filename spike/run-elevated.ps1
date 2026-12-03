# Runs as administrator: restore point first, then the virtual pad host. Stops if the restore point fails.
param([string]$Root, [int]$Seconds = 120, [switch]$SkipRestorePoint)
$log = Join-Path $Root 'spike\setup.log'
function Log($m) { "$(Get-Date -Format HH:mm:ss) $m" | Out-File $log -Append -Encoding utf8 }
try {
  "" | Out-File $log -Encoding utf8
  $want = 'AD4CA788F37A29CC4EF23E4D43E71F7352712CF7593AFEEE69580C2EAD6072B0'
  foreach ($f in @("$Root\lib\HIDMaestro\HIDMaestro.Core.dll", "$Root\spike\PadTest\out\HIDMaestro.Core.dll")) {
    if ((Get-FileHash $f -Algorithm SHA256).Hash -ne $want) { Log "ERROR hash mismatch $f"; exit 2 }
  }
  Log 'hash ok'
  if (-not $SkipRestorePoint) {
    $before = @(Get-ComputerRestorePoint -ErrorAction SilentlyContinue).Count
    Checkpoint-Computer -Description 'Before WheelPad HIDMaestro' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop -WarningVariable w -WarningAction SilentlyContinue
    if ($w) { Log "WARN $w" }
    $rp = @(Get-ComputerRestorePoint -ErrorAction Stop) | Sort-Object SequenceNumber | Select-Object -Last 1
    $t = if ($rp) { $rp.ConvertToDateTime($rp.CreationTime) } else { [datetime]::MinValue }
    Log "latest restore point: '$($rp.Description)' $t (count $before -> $(@(Get-ComputerRestorePoint).Count))"
    if (((Get-Date) - $t).TotalHours -gt 24) { Log 'ERROR no restore point from the last 24 hours, stopping'; exit 3 }
  }
  Log 'starting host'
  & "$Root\spike\PadTest\out\PadTest.exe" host "$Root\spike\host.log" $Seconds
  Log "host exit $LASTEXITCODE"
} catch { Log "ERROR $_"; exit 1 }
