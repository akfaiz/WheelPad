# Claude Code hook. Asks the user before a shell command that looks like it runs the driver or the wheel.
# It reads only the command text, so it can miss indirect runs. If it cannot read the command, it asks.
$ErrorActionPreference = 'Stop'
function Ask($why) {
  @{ hookSpecificOutput = @{ hookEventName = 'PreToolUse'; permissionDecision = 'ask'; permissionDecisionReason = $why } } | ConvertTo-Json -Compress
  exit 0
}
try {
  $c = [string]([Console]::In.ReadToEnd() | ConvertFrom-Json).tool_input.command
  $c = $c -replace '\\', '/'
  $rules = [ordered]@{
    'This looks like it runs PadHost, which can install a driver.' = 'WheelPad\.PadHost(\.exe|\.dll)\b|dotnet\s+run\b[^;&|\n]*PadHost'
    'This looks like it starts the controller.' = '(?<![\w-])--start(?![\w-])'
    'This looks like it runs WheelPad with the real wheel.' = 'WheelPad\.exe(?![^;&|\n]*--sim(?![\w-]))|dotnet\s+run\b[^;&|\n]*WheelPad\.App(?![^;&|\n]*--sim(?![\w-]))'
    'This looks like it runs a test program from spike.' = '[\w-]+-elevated\.ps1|(PadTest|LatencyTest|FailsafeTest|WheelRead|ButtonProbe|ForceInfo)(\.exe|\.dll)\b|dotnet\s+run\b[^;&|\n]*(spike|PadTest|LatencyTest|FailsafeTest|WheelRead|ButtonProbe|ForceInfo)|spike/[^\s;&|]*\.exe\b|cd\s+[^;&|\n]*spike[^\n]*dotnet\s+run'
  }
  foreach ($r in $rules.GetEnumerator()) { if ($c -match $r.Value) { Ask "$($r.Key) CLAUDE.md says to ask before each run." } }
} catch { Ask "The hardware check could not read this command: $($_.Exception.Message)" }
exit 0
