#requires -Version 7.0
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    dotnet build QoLster.csproj -c Debug
    if ($LASTEXITCODE) { throw 'Debug build failed' }
    $temp = (New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid()))).FullName
    @'
version: 4
groups:
- {id: g1, name: テスト, expanded: false}
- {id: g2, name: 子, parent_id: g1}
items:
- {key: 勤怠, keyword: kintai, group_id: g1, target: 'https://example.com/#1'}
- {key: '001', keyword: '', target: 'C:\test.xlsx'}
- {key: 'yes', target: 'local/報告.pdf', order: 1}
'@ | Set-Content -LiteralPath (Join-Path $temp 'links.yaml')
    'hotkey_alt: true','auto_check_updates: false' | Set-Content -LiteralPath (Join-Path $temp 'settings.yaml')
    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = Join-Path $PSScriptRoot 'bin/Debug/net10.0-windows/QoLster.exe'
    $start.UseShellExecute = $false
    $start.WindowStyle = 'Hidden'
    $start.Arguments = '--test'
    $start.Environment['QOLSTER_TEST_DIR'] = $temp
    $start.Environment.Remove('QOLSTER_PREVIEW') | Out-Null
    $proc = [Diagnostics.Process]::Start($start)
    if (!$proc.WaitForExit(60000)) {
        $proc.Kill()
        throw "UI test timed out. See $temp"
    }
    $result = (Get-Content -LiteralPath (Join-Path $temp 'result.txt') -Raw).Trim()
    if ($proc.ExitCode -ne 0 -or $result -ne 'OK') { throw "Test failed in $temp. $result" }
    Write-Output 'UI and data tests passed.'
} finally {
    Pop-Location
}
