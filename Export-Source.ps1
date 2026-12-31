#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$review = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'PUBLICATION.md')
if ($review -notcontains '- [x] 公開名と商標の確認を完了') {
    Write-Warning '公開名と商標が未確認です。外部公開前に PUBLICATION.md の名称・商標の確認手順を実施してください。'
}
$names = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SOURCE-FILES.txt')
$seen = @{}
$files = foreach ($name in $names) {
    if ($seen.ContainsKey($name) -or $name -notmatch '^([\w.-]+/)*[\w.-]+$' -or
        $name.Split('/') -match '^(\.+|Release|Updates|backup|local|icons|artifacts|obj|bin|\.git)$' -or
        ($name -notin 'LICENSE','UpdatePublic.key','.github/workflows/ci.yml','docs/media/banner.png','docs/media/launch.gif','docs/media/launch.mp4','docs/media/admin.gif','docs/media/admin.mp4','docs/media/open-with.gif','docs/media/open-with.mp4','docs/media/register.gif','docs/media/register.mp4' -and $name -notmatch '\.(cs|csproj|cmd|resx|xaml|ps1|md|txt|html|css|ico|gitignore|editorconfig)$|/LICENSE$')) {
        throw "Invalid source entry: $name"
    }
    $seen[$name] = $true
    $path = $PSScriptRoot
    foreach ($part in $name.Split('/')) {
        $path = Join-Path $path $part
        if ((Get-Item -Force -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Refusing linked path: $name"
        }
    }
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing: $name" }
    if ($name -notmatch '\.(ico|key|png|gif|mp4)$' -and (Select-String -LiteralPath $path -Quiet -Pattern '[A-Z]:[\\/]Users[\\/]|-----BEGIN (?:\w+ )?PRIVATE KEY-----')) {
        throw "Check for local paths or signing material in $name"
    }
    [pscustomobject]@{ Source=$path; Name=$name }
}
$folder = Join-Path $PSScriptRoot 'artifacts'
if (!(Test-Path -LiteralPath $folder)) { New-Item -ItemType Directory -Path $folder | Out-Null }
if ((Get-Item -LiteralPath $folder).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Invalid artifacts directory' }
$properties = ([xml](Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'QoLster.csproj'))).Project.PropertyGroup
$product = $properties.Product | Where-Object { $_ }
if (!$product -or $product.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) { throw 'Invalid product name' }
$version = $properties.Version | Where-Object { $_ }
if ($version -notmatch '^\d+\.\d+\.\d+(-(beta|rc)\.[1-9]\d*)?$') { throw 'Invalid version' }
$target = Join-Path $folder ("$product-{0}-source-review-{1}.zip" -f $version,(Get-Date -Format yyyyMMdd-HHmmssfff))
$archive = [IO.Compression.ZipFile]::Open($target, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in $files) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.Source,$file.Name) | Out-Null
    }
} finally { $archive.Dispose() }
Write-Output $target
