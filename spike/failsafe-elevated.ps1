# Runs as administrator. Fixed list of failures; marks the time of each one.
param([string]$Root, [string]$Sid)
$dir = "$Root\spike\failsafe"; $exe = "$Root\dist\PadHost\WheelPad.PadHost.exe"
function Mark($m) { "$(Get-Date -Format HH:mm:ss.fff) $m" | Out-File "$dir\marks.log" -Append -Encoding utf8 }
Add-Type -Namespace N -Name P -MemberDefinition '[DllImport("ntdll.dll")] public static extern int NtSuspendProcess(System.IntPtr h);'
function Ids { $l = Select-String "$dir\guard.log" -Pattern 'GUARD pid=(\d+) host=(\d+)' | Select-Object -Last 1; $l.Matches[0].Groups[1,2].Value | ForEach-Object { [int]$_ } }
function ReadyCount { if (-not (Test-Path "$dir\host.log")) { return 0 }; @(Select-String "$dir\host.log" -Pattern 'READY' -ErrorAction SilentlyContinue).Count }
function Start-Pad { $n = ReadyCount; $p = Start-Process $exe -ArgumentList "guard $Sid `"$dir`"" -PassThru; $t = (Get-Date).AddSeconds(40); while ((ReadyCount) -le $n -and (Get-Date) -lt $t) { Start-Sleep -Milliseconds 100 }; if ((ReadyCount) -le $n) { throw 'host not ready' }; $p }
function Wait-Ready($n) { $t = (Get-Date).AddSeconds(30); while ((ReadyCount) -le $n -and (Get-Date) -lt $t) { Start-Sleep -Milliseconds 50 }; (ReadyCount) -gt $n }
function End-Pad { $g, $h = Ids; Stop-Process -Id $g -Force -ErrorAction SilentlyContinue; Start-Sleep 5 }
try {
  if ((Get-FileHash "$Root\dist\PadHost\HIDMaestro.Core.dll").Hash -ne 'AD4CA788F37A29CC4EF23E4D43E71F7352712CF7593AFEEE69580C2EAD6072B0') { throw 'hash mismatch' }
  Mark 'SCENARIO app freeze, app crash, normal stop'; $p = Start-Pad
  if (-not $p.WaitForExit(40000)) { Mark 'guard still running' } else { Mark "guard exit $($p.ExitCode)" }; Start-Sleep 2
  Mark 'SCENARIO kill host, must restart'; $p = Start-Pad; Start-Sleep 4; $g, $h = Ids; $n = ReadyCount; Mark 'ACTION kill host'; Stop-Process -Id $h -Force; Mark "restarted: $(Wait-Ready $n)"; Start-Sleep 3; Mark "same guard still running: $(-not $p.HasExited)"; Mark 'ACTION end'; End-Pad
  Mark 'SCENARIO kill guard'; $p = Start-Pad; Start-Sleep 4; $g, $h = Ids; Mark 'ACTION kill guard'; Stop-Process -Id $g -Force; Start-Sleep 5; Mark "host still running: $([bool](Get-Process -Id $h -ErrorAction SilentlyContinue))"
  Mark 'SCENARIO freeze host, must restart'; $p = Start-Pad; Start-Sleep 4; $g, $h = Ids; $hp = Get-Process -Id $h; $n = ReadyCount; Mark 'ACTION freeze host'; $null = [N.P]::NtSuspendProcess($hp.Handle); Mark "restarted: $(Wait-Ready $n)"; Start-Sleep 3; Mark 'ACTION end'; End-Pad
  Mark 'SCENARIO keeps failing, must give up after 3 restarts'; $p = Start-Pad; for ($k = 1; $k -le 4; $k++) { Start-Sleep 3; $g, $h = Ids; $n = ReadyCount; Mark "ACTION kill host $k"; Stop-Process -Id $h -Force; if ($k -le 3) { Mark "restarted: $(Wait-Ready $n)" } }; $null = $p.WaitForExit(20000); Mark "gave up: $($p.HasExited) exit $(if ($p.HasExited) { $p.ExitCode })"; Start-Sleep 2
  Mark 'SCENARIO second guard, must refuse'; $p = Start-Pad; Start-Sleep 2; $n = ReadyCount; $q = Start-Process $exe -ArgumentList "guard $Sid `"$dir`"" -PassThru; $null = $q.WaitForExit(15000); Mark "second guard exit $(if ($q.HasExited) { $q.ExitCode } else { 'still running' }), new hosts: $((ReadyCount) - $n)"; Mark 'ACTION end'; End-Pad
  Mark 'SCENARIO kill both'; $p = Start-Pad; Start-Sleep 4; $g, $h = Ids; Mark 'ACTION kill both'; Stop-Process -Id $g, $h -Force; Start-Sleep 4
  Mark 'ACTION sweep on next start'; Start-Process $exe -ArgumentList "sweep `"$dir`"" -Wait; Start-Sleep 2
  Mark 'ALL DONE'
} catch { Mark "ERROR $_" } finally {
  Get-Process WheelPad.PadHost -ErrorAction SilentlyContinue | Stop-Process -Force
  Start-Process $exe -ArgumentList "sweep `"$dir`"" -Wait
  Mark 'CLEANUP done'
}
