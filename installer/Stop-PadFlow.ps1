param([Parameter(Mandatory)][string] $InstallDir)

$ErrorActionPreference = 'Stop'
$installedExe = Join-Path $InstallDir 'app\PadFlow.exe'
$sessionId = (Get-Process -Id $PID).SessionId
$processes = Get-Process -Name PadFlow -ErrorAction SilentlyContinue |
    Where-Object { $_.SessionId -eq $sessionId -and $_.Path -eq $installedExe }
if (!$processes) { exit 0 }

$userSid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$shutdown = $null
if ([Threading.EventWaitHandle]::TryOpenExisting("Local\PadFlow.Shutdown.$userSid", [ref]$shutdown)) {
    try {
        [void]$shutdown.Set()
        foreach ($app in $processes) { [void]$app.WaitForExit(3000) }
    } finally {
        $shutdown.Dispose()
    }
}

foreach ($app in $processes) {
    if (!$app.HasExited) {
        $app.Kill()
        if (!$app.WaitForExit(5000)) { throw 'PadFlow did not exit.' }
    }
}
