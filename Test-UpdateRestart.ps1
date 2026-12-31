param([string]$From, [string]$To)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
if (Get-Process QoLster -ErrorAction SilentlyContinue) { throw 'Launcher is running. Test skipped.' }
$root = (New-Item -Type Directory -Path (Join-Path $env:TEMP ('qolster-restart-' + [guid]::NewGuid().ToString('N')))).FullName
$stage = Join-Path $root ('.qolster-stage-' + [guid]::NewGuid().ToString('N'))
$exe = Join-Path $root 'QoLster.exe'
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path -LiteralPath $From).Path,$root)
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path -LiteralPath $To).Path,$stage)
'hotkey_key: X','hotkey_alt: true','auto_check_updates: false' | Set-Content (Join-Path $root 'settings.yaml')
$old = Start-Process -FilePath (Get-Process -Id $PID).Path -ArgumentList '-NoProfile','-Command','Start-Sleep -Milliseconds 750' -WindowStyle Hidden -PassThru
$worker = Start-Process -FilePath (Join-Path $stage 'QoLster.exe') -WorkingDirectory $stage -ArgumentList '--apply-update',$old.Id,3 -WindowStyle Hidden -PassThru
try {
    if (!$worker.WaitForExit(45000)) { $worker.Refresh(); throw "Updater timeout: $($worker.MainWindowTitle)" }
    Start-Sleep -Seconds 3
    $child = Get-Process QoLster -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
    if (!$child -or $child.HasExited -or !$child.Responding) { throw 'No responsive restarted process' }
    $expected=(Get-Content (Join-Path $root 'QoLster.update.json') -Raw | ConvertFrom-Json).Version
    if ((Get-Item $exe).VersionInfo.ProductVersion -ne $expected) { throw 'Version mismatch' }
    if (Test-Path -LiteralPath $stage) { throw 'Staging cleanup failed' }
    if (!(Get-ChildItem (Join-Path $root 'backup') -Filter 'QoLster-*.zip')) { throw 'Backup missing' }
    "PASS: $From -> $To, PID $($child.Id), backup, restart, ready signal and cleanup"
} finally {
    Get-Process QoLster -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe -or $_.Path -eq (Join-Path $stage 'QoLster.exe') } | Stop-Process
}
