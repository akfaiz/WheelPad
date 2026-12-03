param([string]$Root,[string]$Sid,[string]$Dir)
$exe="$Root\dist\PadHost\WheelPad.PadHost.exe"
function Mark($m){ "$(Get-Date -Format HH:mm:ss.fff) $m" | Out-File "$Dir\marks.log" -Append -Encoding utf8 }
Add-Type -Namespace N -Name P -MemberDefinition '[DllImport("ntdll.dll")] public static extern int NtSuspendProcess(System.IntPtr h);'
function Hid { $l=Select-String "$Dir\guard.log" -Pattern 'host=(\d+)$' | Select-Object -Last 1; [int]$l.Matches[0].Groups[1].Value }
function WaitFile($f){ $t=(Get-Date).AddSeconds(40); while(-not (Test-Path "$Dir\$f") -and (Get-Date) -lt $t){ Start-Sleep -Milliseconds 100 }; Test-Path "$Dir\$f" }
try { $p=Start-Process $exe -ArgumentList "guard $Sid `"$Dir`"" -PassThru
  if(WaitFile 'go-kill'){ Mark 'ACTION kill host'; Stop-Process -Id (Hid) -Force }
  if(WaitFile 'go-freeze'){ Mark 'ACTION freeze host'; $h=Get-Process -Id (Hid); $null=[N.P]::NtSuspendProcess($h.Handle) }
  $null=WaitFile 'go-end'
  $null=$p.WaitForExit(8000); Mark "guard ended by itself: $($p.HasExited)"
} catch { Mark "ERROR $_" } finally { Get-Process WheelPad.PadHost -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Process $exe -ArgumentList "sweep `"$Dir`"" -Wait; Mark 'CLEANUP done' }
