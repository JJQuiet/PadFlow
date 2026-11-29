param([Parameter(Mandatory)][string] $InstallDir)

$ErrorActionPreference = 'Stop'
try {
    $userSid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $shutdown = $null
    if ([Threading.EventWaitHandle]::TryOpenExisting("Local\PadFlow.Shutdown.$userSid", [ref]$shutdown)) {
        try { [void]$shutdown.Set() } finally { $shutdown.Dispose() }
        Start-Sleep -Milliseconds 900
    }
    # Old releases can lack the shutdown event. Stop the current user's PadFlow
    # processes so Windows releases the executable before NSIS writes the new one.
    $running = @(Get-Process -Name PadFlow -ErrorAction SilentlyContinue)
    foreach ($process in $running) {
        Stop-Process -Id $process.Id -Force -ErrorAction Stop
        $process.WaitForExit(5000) | Out-Null
    }
    if (Get-Process -Name PadFlow -ErrorAction SilentlyContinue) { exit 23 }
    exit 0
} catch {
    exit 23
}
