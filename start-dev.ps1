# Starts the .NET API (https://localhost:5002) and Angular dev server (http://127.0.0.1:4200)
# as detached background processes. Logs are written to .dev-logs/.
$root = Split-Path -Parent $MyInvocation.MyCommand.Definition
$backendDir = Join-Path $root 'backend\Pos.Api'
$frontendDir = Join-Path $root 'frontend'
$logDir = Join-Path $root '.dev-logs'

$startBackend = $true
$startFrontend = $true
foreach ($port in 5002, 4200) {
    $listeners = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue
    if ($listeners) {
        Write-Host "Port $port is already in use by PID $($listeners[0].OwningProcess) - skipping that server."
        if ($port -eq 5002) { $startBackend = $false } else { $startFrontend = $false }
    }
}

New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'

$backend = $null
if ($startBackend) {
    $backend = Start-Process -FilePath 'dotnet' -ArgumentList 'run --no-launch-profile' `
        -WorkingDirectory $backendDir -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $logDir 'backend.log') `
        -RedirectStandardError (Join-Path $logDir 'backend.err')
}

$frontend = $null
if ($startFrontend) {
    $frontend = Start-Process -FilePath 'node' `
        -ArgumentList 'node_modules/@angular/cli/bin/ng.js serve --host 127.0.0.1 --port 4200' `
        -WorkingDirectory $frontendDir -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $logDir 'frontend.log') `
        -RedirectStandardError (Join-Path $logDir 'frontend.err')
}

Write-Host "Backend PID: $($backend.Id)  |  Frontend PID: $($frontend.Id)"
Write-Host "API:      https://localhost:5002/health"
Write-Host "Frontend: http://127.0.0.1:4200"
Write-Host "Logs:     $logDir"
