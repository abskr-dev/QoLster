#requires -Version 7.0
param(
    [switch]$Apply,
    [string]$CurrentVersion,
    [ValidateSet('true','false','both')][string]$Signed = 'both'
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath "$PSScriptRoot/QoLster.csproj" -PathType Leaf)) { throw 'Missing project' }
$root = $PSScriptRoot
foreach ($part in '.', 'bin', 'Release', 'win-x64') {
    $root = [IO.Path]::GetFullPath((Join-Path $root $part))
    if (!(Test-Path -LiteralPath $root -PathType Container)) { return }
    if ((Get-Item -LiteralPath $root -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Refusing linked directory: $root"
    }
}

function Get-BuildFiles($folder, $kind, $version) {
    $allowed = @('QoLster.exe')
    if ($kind -in 'publish','lite') { $allowed += 'QoLster.update.json','QoLster.update.sig' }
    if ($kind -eq 'publish') { $allowed += 'QoLster.dll' }
    $dir = Get-Item -LiteralPath $folder -Force
    if (!$dir.PSIsContainer -or $dir.Parent.FullName -ne $root -or
        ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) { return }
    $files = @(Get-ChildItem -LiteralPath $folder -Force)
    if ($files.Count -ne $allowed.Count) { return }
    foreach ($file in $files) {
        if ($file.PSIsContainer -or $file.LinkType -or $file.Name -cnotin $allowed -or
            ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) { return }
    }
    $exe = Get-Item -LiteralPath "$folder/QoLster.exe"
    if ($exe.VersionInfo.ProductVersion -ceq $version) { $files }
}

$builds = foreach ($dir in Get-ChildItem -LiteralPath $root -Directory -Force) {
    if ($dir.Name -cnotmatch '^(publish|lite|local|local-lite)-(\d+\.\d+\.\d+(?:-(?:beta|rc)\.[1-9]\d*)?)$') { continue }
    $kind, $version = $Matches[1], $Matches[2]
    if ($Signed -ne 'both' -and ($Signed -eq 'true') -ne ($kind -in 'publish','lite')) { continue }
    $order = $version -as [semver]
    if (!$order -or !(Get-BuildFiles $dir.FullName $kind $version)) {
        Write-Output "Protected: $($dir.Name)" | Out-Host
        continue
    }
    [pscustomobject]@{ Kind=$kind; Version=$version; Order=$order; Path=$dir.FullName }
}
$count = 0
foreach ($group in ($builds | Group-Object Kind)) {
    foreach ($build in ($group.Group | Sort-Object Order -Descending | Select-Object -Skip 2)) {
        if ($build.Version -eq $CurrentVersion) { continue }
        $files = @(Get-BuildFiles $build.Path $build.Kind $build.Version)
        if (!$files.Count) { continue }
        if ($Apply) {
            # Remove the executable first. A running copy must keep its supporting files.
            Remove-Item -LiteralPath "$($build.Path)/QoLster.exe"
            foreach ($file in $files) {
                if ($file.Name -ne 'QoLster.exe') { Remove-Item -LiteralPath $file.FullName }
            }
            [IO.Directory]::Delete($build.Path, $false)
            Write-Output "Removed: $($build.Path)"
        } else { Write-Output "Would remove: $($build.Path)" }
        $count++
    }
}
Write-Output "Build cleanup: $count (apply=$Apply)"
